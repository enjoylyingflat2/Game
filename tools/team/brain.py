# -*- coding: utf-8 -*-
"""Neon 當大腦的迴圈：每一輪 Neon 讀任務書、收件匣與現有成果，決定派誰做什麼；
工具照它的決定派 Opus／Codex／Neon 分身去做，把結果存檔，再進下一輪。
Neon 回 done 就停。D:\\Game\\logs_team\\STOP 存在也會停。
用法：python brain.py [最多幾輪，預設 20]
"""
import json
import re
import sys
import time
from pathlib import Path

import team

DESIGN = team.ROOT / "docs" / "設計_1204"
REC = DESIGN / "大腦紀錄"
STOP = team.LOG / "STOP"
AGENTS = {"opus", "codex", "neon"}

PLAN_RULES = r"""
你的最後一則回覆必須以一個 ```json 區塊結尾，格式如下（只能有這一個 json 區塊）：
```json
{
  "thinking": "這一輪你怎麼判斷（繁中，幾句話）",
  "inbox": "收件匣裡的建議，你採納或不採納哪些、理由",
  "tasks": [
    {"id": "英數短名", "agent": "opus 或 codex 或 neon", "output": "docs/設計_1204/檔名.md",
     "prompt": "給助手的完整指示：要讀哪些檔、要做什麼、要寫成什麼樣（助手看不到這個對話）"}
  ],
  "done": false,
  "for_owner": "給主人看的一兩句進度"
}
```
規則：
- 一輪最多 3 個任務；不需要派工的輪可以給空陣列。
- output 一律放在 docs/設計_1204/ 底下；寫最終文件時，助手的回覆就是完整文件本文。
- 要更新既有文件就指定同一個檔名，並在 prompt 叫助手先讀舊版。
- 全部文件與「總結.md」都完成、你也滿意了，done 才設 true。
"""


def snapshot():
    files = sorted(p for p in DESIGN.rglob("*.md") if REC not in p.parents)
    rows = [f"- {p.relative_to(team.ROOT).as_posix()}（{len(p.read_text(encoding='utf-8'))} 字）" for p in files]
    recs = sorted(REC.glob("第*輪.md"))
    last = recs[-1].read_text(encoding="utf-8")[-6000:] if recs else "（這是第一輪）"
    reviews = team.ROOT / "research" / "steam_reviews" / "摘要.md"
    rv = reviews.read_text(encoding="utf-8") if reviews.exists() else "（評論資料還在下載）"
    return "\n".join(rows), last, rv


def brain_prompt(n):
    files, last, rv = snapshot()
    return (f"這是第 {n} 輪。請先完整讀 D:\\Game\\docs\\設計_1204\\任務書.md 與 收件匣.md。\n\n"
            f"目前 docs/設計_1204 底下的文件：\n{files or '（還沒有）'}\n\n"
            f"Steam 評論原始資料的狀態：\n{rv[-1500:]}\n\n"
            f"上一輪紀錄（節錄）：\n{last}\n\n"
            "需要時打開文件看內容，判斷品質夠不夠、還缺什麼，再決定這一輪派誰做什麼。"
            "你是大腦：要真的看過助手的成果，不好就要求重做或自己指出問題。\n" + PLAN_RULES)


def parse_plan(text):
    m = re.findall(r"```json\s*(\{.*?\})\s*```", text, re.S)
    if not m:
        raise ValueError("找不到 json 區塊")
    plan = json.loads(m[-1])
    tasks = []
    for t in plan.get("tasks", [])[:3]:
        if t.get("agent") not in AGENTS:
            raise ValueError(f"不認得的助手 {t.get('agent')}")
        out = (team.ROOT / t["output"]).resolve()
        if DESIGN.resolve() not in out.parents or REC.resolve() in out.parents:
            raise ValueError(f"輸出位置不對 {t['output']}")
        tasks.append((re.sub(r"[^A-Za-z0-9_-]", "", t.get("id", "task"))[:30] or "task", t["agent"], t["prompt"], out))
    return plan, tasks


def think(n):
    """請 Neon 出這一輪的計畫；Neon 兩次失敗就由 Opus 暫代這一輪大腦。"""
    for who in ("neon", "neon", "opus"):
        tmp = REC / f"第{n:02d}輪_原文.md"
        ok = team.run(f"B{n:02d}_{who}_大腦", who, brain_prompt(n), tmp, min_chars=200, tries=1)
        if not ok:
            continue
        try:
            plan, tasks = parse_plan(tmp.read_text(encoding="utf-8"))
            return who, plan, tasks
        except (ValueError, json.JSONDecodeError) as e:
            print("計畫格式錯誤", e, flush=True)
    return None, None, None


def main():
    rounds = int(sys.argv[1]) if len(sys.argv) > 1 else 20
    REC.mkdir(parents=True, exist_ok=True)
    start = len(list(REC.glob("第*輪.md"))) + 1
    for n in range(start, start + rounds):
        if STOP.exists():
            print("看到 STOP，停止", flush=True)
            break
        who, plan, tasks = think(n)
        if plan is None:
            (REC / f"第{n:02d}輪.md").write_text(f"# 第 {n} 輪\n\n大腦這一輪沒有產出可用的計畫，10 分鐘後重試。\n", encoding="utf-8")
            time.sleep(600)
            continue
        results = team.parallel([(f"T{n:02d}_{tid}", ag, pr, out) for tid, ag, pr, out in tasks]) if tasks else {}
        lines = [f"# 第 {n} 輪（大腦：{who}）", "", f"**給主人**：{plan.get('for_owner', '')}", "",
                 f"**判斷**：{plan.get('thinking', '')}", "", f"**收件匣**：{plan.get('inbox', '')}", "",
                 "| 任務 | 助手 | 產出 | 結果 |", "|---|---|---|---|"]
        for tid, ag, _, out in tasks:
            ok = results.get(f"T{n:02d}_{tid}")
            lines.append(f"| {tid} | {ag} | {out.relative_to(team.ROOT).as_posix()} | {'完成' if ok else '失敗'} |")
        (REC / f"第{n:02d}輪.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
        print(f"第 {n} 輪結束：{plan.get('for_owner', '')}", flush=True)
        if plan.get("done"):
            (team.LOG / "BRAIN_DONE").write_text(str(n), encoding="utf-8")
            print("大腦宣告完成", flush=True)
            break
    (team.LOG / "BRAIN_STOPPED").write_text(time.strftime("%Y-%m-%d %H:%M"), encoding="utf-8")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
