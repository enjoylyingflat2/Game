# -*- coding: utf-8 -*-
"""三家 AI 的執行工具：讀題目、並行跑、把結果存檔、把過程寫進 log 給看板看。
用法：
  python team.py round1 | round2 | history | report | all
"""
import json
import os
import shutil
import subprocess
import sys
import threading
import time
from pathlib import Path

ROOT = Path(r"D:\Game")
DOC = ROOT / "docs" / "討論_1202"
LOG = ROOT / "logs_team"
CODEX = os.path.join(os.environ["APPDATA"], "npm", "codex.cmd")
AGY = os.path.join(os.environ["LOCALAPPDATA"], "agy", "bin", "agy.exe")
CLAUDE = os.path.join(os.environ["USERPROFILE"], ".local", "bin", "claude.exe")
READ_DIRS = [d for d in (r"D:\UW4_GAME", r"D:\UW4", r"D:\Game\research") if os.path.isdir(d)]
TIMEOUT = 60 * 60
NAMES = {"neon": "Neon", "opus": "Opus", "codex": "Codex"}
LOG.mkdir(exist_ok=True)


def status(task, **kw):
    f = LOG / f"{task}.status.json"
    d = json.loads(f.read_text(encoding="utf-8")) if f.exists() else {}
    d.update(kw)
    f.write_text(json.dumps(d, ensure_ascii=False), encoding="utf-8")


API_BUDGET_USD = "3"
_api_key = None


def api_key():
    """Max 額度用完時才用：解開 set_api_key.bat 加密存的金鑰，只放進子程序環境。"""
    global _api_key
    if _api_key is None:
        f = Path(os.environ["USERPROFILE"]) / ".voyage" / "api_key.txt"
        if not f.exists():
            _api_key = ""
        else:
            ps = ("$s=Get-Content '%s'|ConvertTo-SecureString;"
                  "[Console]::Out.Write((New-Object System.Net.NetworkCredential('', $s)).Password)" % f)
            r = subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, text=True)
            _api_key = r.stdout.strip()
    return _api_key


def command(agent, prompt, out):
    if agent in ("opus", "opus_api"):
        cmd = [CLAUDE, "-p", prompt, "--model", "claude-opus-5-5", "--effort", "high",
               "--output-format", "stream-json", "--verbose",
               "--tools", "Read,Grep,Glob,WebSearch,WebFetch",
               "--allowedTools", "Read,Grep,Glob,WebSearch,WebFetch", "--add-dir", *READ_DIRS]
        if agent == "opus_api":
            cmd[2:2] = ["--bare", "--max-budget-usd", API_BUDGET_USD]
    elif agent == "codex":
        cmd = [CODEX, "exec", "--skip-git-repo-check", "-s", "read-only", "-m", "gpt-6.2-sol",
               "-c", "model_reasoning_effort=high", "-c", "web_search=live", "--json",
               "-o", str(out) + ".tmp", prompt]
    else:
        allow = json.dumps({"permissions": {"allow": ["read_file(*)", "read_url(*)"], "deny": ["command(*)", "mcp(*)", "write_file(*)"]}})
        prompt = "這次不要用終端機指令（run_command）和任何 MCP 工具，也不用開子代理，讀檔、找檔、搜尋、上網請用內建工具。" + chr(10) + prompt
        cmd = [AGY, "-p", prompt, "--model", "gemini-4-neon-high", "--settings", allow,
               "--output-format", "stream-json"]
        for d in [str(ROOT), *READ_DIRS]:
            cmd += ["--add-dir", d]
    return cmd


def parse(agent, line, state):
    """回傳要寫進 log 的文字；最後答案放 state['final']。"""
    try:
        e = json.loads(line)
    except ValueError:
        return line.strip() + "\n" if line.strip() else ""
    if agent in ("opus", "opus_api"):
        if e.get("type") == "assistant":
            s = ""
            for c in e["message"].get("content", []):
                if c.get("type") == "text":
                    s += c["text"] + "\n"
                elif c.get("type") == "tool_use":
                    s += f"[工具] {c['name']} {json.dumps(c['input'], ensure_ascii=False)[:160]}\n"
            return s
        if e.get("type") == "result":
            state["final"] = e.get("result") or ""
            state["error"] = e.get("is_error")
            return f"[結束] {e.get('subtype')}\n"
    elif agent == "codex":
        it = e.get("item", {})
        if e.get("type") == "item.completed":
            if it.get("type") == "agent_message":
                state["final"] = it.get("text", "")
                return it.get("text", "") + "\n"
            return f"[{it.get('type')}] {str(it.get('command') or it.get('query') or it.get('text') or '')[:200]}\n"
        if e.get("type") in ("error", "turn.failed"):
            state["error"] = True
            return f"[錯誤] {line[:400]}\n"
    else:
        su = e.get("step_update", {})
        if e.get("event") == "step_update":
            if su.get("text_delta"):
                return su["text_delta"]
            t = su.get("step_type")
            if su.get("state") == "DONE" and t not in ("agent_response", None):
                return f"\n[工具] {t} {json.dumps(su.get('tool_call') or su.get('tool') or '', ensure_ascii=False)[:160]}\n"
        if e.get("event") == "result":
            r = e["result"]
            state["final"] = r.get("response", "")
            state["error"] = r.get("status") != "SUCCESS"
            return f"\n[結束] {r.get('status')}\n"
    return ""


def run(task, agent, prompt, out, min_chars=1500, tries=2):
    out = Path(out)
    base = agent
    for n in range(1, tries + 1):
        log = LOG / f"{task}.log"
        state = {}
        # Opus 第一次失敗（多半是 Max 額度用完）就改走 API 額度，每件設花費上限
        agent = "opus_api" if base == "opus" and n > 1 and api_key() else base
        env = dict(os.environ)
        if agent == "opus_api":
            env["ANTHROPIC_API_KEY"] = api_key()
        status(task, agent=base, via=agent, state="執行中", try_no=n, start=time.time(), out=str(out), end=None)
        with open(log, "w", encoding="utf-8") as lf:
            p = subprocess.Popen(command(agent, prompt, out), cwd=str(ROOT), stdin=subprocess.DEVNULL, env=env,
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                 encoding="utf-8", errors="replace")
            killer = threading.Timer(TIMEOUT, p.kill)
            killer.start()
            for line in p.stdout:
                s = parse(agent, line, state)
                if s:
                    lf.write(s)
                    lf.flush()
            p.wait()
            killer.cancel()
        tmp = Path(str(out) + ".tmp")
        text = state.get("final", "")
        if tmp.exists():
            text = tmp.read_text(encoding="utf-8") or text
            tmp.unlink()
        if len(text) >= min_chars and not state.get("error"):
            if out.exists():  # 覆蓋前留舊版，避免助手只交片段時蓋掉整份
                bak = out.parent / "舊版" / f"{out.stem}_{time.strftime('%m%d_%H%M%S')}{out.suffix}"
                bak.parent.mkdir(exist_ok=True)
                shutil.copy2(out, bak)
            out.write_text(text, encoding="utf-8")
            status(task, state="完成", chars=len(text), end=time.time())
            print(task, "完成", len(text), flush=True)
            return True
        status(task, state=f"失敗（第 {n} 次）", chars=len(text), end=time.time())
        print(task, "失敗", n, len(text), "exit", p.returncode, flush=True)
        time.sleep(5)
    return False


def parallel(jobs):
    ok = {}

    def go(j):
        ok[j[0]] = run(*j)
    ts = [threading.Thread(target=go, args=(j,)) for j in jobs]
    [t.start() for t in ts]
    [t.join() for t in ts]
    return ok


TAIL = ("你的最後一則回覆必須是完整的 Markdown 文件本文，我會直接存檔，所以不要寫「我已完成」之類的話，"
        "也不要只給摘要。不用改任何檔案。")


def r1_prompt():
    return (r"請完整讀 D:\Game\docs\討論_1202\題目.md，再讀裡面列的資料，然後獨立寫出你的完整提案，13 題全部回答。"
         r"這一輪看不到其他人的答案，不要去讀同資料夾的 R1、R2 檔。要具體，給公式、欄位、數字、網址；"
         r"不確定的標「推測」。長度 6000 到 10000 字。" + TAIL)


def round1(names=NAMES):
    return parallel([(f"R1_{a}", a, r1_prompt(), DOC / f"R1_{NAMES[a]}.md") for a in names])


def round2():
    def p(a):
        return (rf"你是 {NAMES[a]}。請讀 D:\Game\docs\討論_1202\題目.md，以及三份第一輪提案："
                r"同資料夾的 R1_Neon.md、R1_Opus.md、R1_Codex.md（其中一份是你自己的）。"
                r"寫出你的第二輪：13 題逐題寫（1）同意誰的哪一點、（2）反對誰的哪一點與理由、"
                r"（3）另外兩家有而你漏掉的、（4）你修正後的最終立場。"
                r"市場數字和價格若三家不一致，請自己上網查證並附網址。"
                r"最後加兩張表：「三家一致的事」和「還談不攏的事（各家立場、你的理由）」。"
                r"不要為了和氣而附和，也不要為反對而反對。長度 5000 到 9000 字。" + TAIL)
    return parallel([(f"R2_{a}", a, p(a), DOC / f"R2_{NAMES[a]}.md") for a in NAMES])


def history():
    p = (r"請讀 D:\Game\docs\現況.md、D:\Game\docs\審查 底下全部檔案、D:\Game\docs\討論 底下的檔案，"
         r"把過去的報告整理成一份：目前為止做過什麼、各家當時的意見（逐條標是誰說的）、採納了什麼、沒採納的和理由、"
         r"已知弱點、還沒回答的問題。資料沒寫的不要補。舊灰盒程式已移到 D:\待刪\Game_1201，會重做。"
         r"繁體中文、白話、用表格。" + TAIL)
    return run("H_opus", "opus", p, DOC / "過去報告整理.md", 800)


def report():
    p = (r"你是這次討論的主持人和之後的總指揮。請讀 D:\Game\docs\討論_1202 的 題目.md、過去報告整理.md、"
         r"R1_Neon.md、R1_Opus.md、R1_Codex.md、R2_Neon.md、R2_Opus.md、R2_Codex.md，寫一份給主人睡前看的完整報告。"
         r"結構：（一）一頁結論：我們要做什麼遊戲、為什麼有人買、第一步做什麼；"
         r"（二）13 題的定案，每題寫結論、關鍵數字或公式、理由、三家立場（一致／少數意見是誰、說什麼）；"
         r"（三）需要買的、需要主人做的事；（四）開工後前 15 個任務表；（五）要主人決定的題目，每題有選項和建議；"
         r"（六）三家仍然不同意的地方，忠實列出，不要抹平。"
         r"公平對待三家，自己的意見不要優先。來源標（R1 Opus）這樣。市場數字要附網址，三家數字不同就並列。"
         r"白話、表格多、讓不寫程式的人看得懂。長度 8000 到 14000 字。" + TAIL)
    return run("REPORT_neon", "neon", p, DOC / "完整報告.md", 4000)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    if what == "neon1":
        print(round1(["neon"]))
    elif what == "rest":
        if all(round2().values()):
            report()
        (LOG / "ALL_DONE").write_text("done", encoding="utf-8")
    elif what == "all":
        for f in LOG.glob("*"):
            if f.is_file():
                f.unlink()
        h = {}
        t = threading.Thread(target=lambda: h.update(ok=history()))
        t.start()
        r1 = round1()
        t.join()
        if all(r1.values()):
            r2 = round2()
            if all(r2.values()):
                report()
        (LOG / "ALL_DONE").write_text("done", encoding="utf-8")
    else:
        print({"round1": round1, "round2": round2, "history": history, "report": report}[what]())
        (LOG / "ALL_DONE").write_text(what, encoding="utf-8")
