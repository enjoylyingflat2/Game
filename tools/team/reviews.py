# -*- coding: utf-8 -*-
"""抓 Steam 公開評論，只留心得型長評，給大腦團隊分析用。
用法：python reviews.py
輸出：D:\\Game\\research\\steam_reviews\\<遊戲>.jsonl 與 摘要.md
只存評論內容與公開統計，不存評論者帳號。
"""
import json
import time
import urllib.parse
import urllib.request
from pathlib import Path

OUT = Path(r"D:\Game\research\steam_reviews")
GAMES = {
    "大航海時代IV_HD": 1424800,
    "風帆紀元": 2161440,
    "大航海時代_起源": 1574360,
    "Marque_and_Reprisal": 4516500,
    "Ile_dOr": 3561770,
    "Port_Royale_4": 1024650,
    "Sunless_Sea": 304650,
    "Sid_Meiers_Pirates": 3920,
    "Horizons_Gate": 1224290,
    "Winds_of_Trade": 576260,
    "Windward": 326410,
    "Rise_of_Venice": 227020,
}
LANGS = ["tchinese", "schinese", "japanese", "english"]
MIN_CJK = 200      # 中日文至少 200 字
MIN_EN = 700       # 英文至少 700 字元
MAX_PAGES = 60     # 每語言最多 60 頁 × 100 則


def fetch(appid, lang, cursor):
    """被 Steam 擋（429 或轉址回首頁）就等 10 分鐘再試，最多 12 次。"""
    for wait in range(12):
        try:
            return _fetch(appid, lang, cursor)
        except Exception as e:
            print("blocked, wait 600s:", appid, lang, e, flush=True)
            time.sleep(600)
    raise RuntimeError("still blocked")


def _fetch(appid, lang, cursor):
    q = urllib.parse.urlencode({"json": 1, "filter": "all", "language": lang, "review_type": "all",
                                "purchase_type": "all", "num_per_page": 100, "cursor": cursor})
    req = urllib.request.Request(f"https://store.steampowered.com/appreviews/{appid}?{q}",
                                 headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def long_enough(text, lang):
    t = text.strip()
    return len(t) >= (MIN_EN if lang == "english" else MIN_CJK)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    for name, appid in GAMES.items():
        if (OUT / f"{name}.jsonl").exists() and (OUT / f"{name}.jsonl").stat().st_size > 0:
            print(name, "already done", flush=True)
            continue
        kept, seen_total = [], 0
        for lang in LANGS:
            cursor, seen = "*", set()
            for _ in range(MAX_PAGES):
                try:
                    d = fetch(appid, lang, cursor)
                except Exception as e:  # 網路錯誤就換下一個語言
                    print(name, lang, "error", e, flush=True)
                    break
                revs = d.get("reviews", [])
                if not revs:
                    break
                for r in revs:
                    rid = r["recommendationid"]
                    if rid in seen:
                        continue
                    seen.add(rid)
                    seen_total += 1
                    if not long_enough(r.get("review", ""), lang):
                        continue
                    a = r.get("author", {})
                    kept.append({
                        "game": name, "appid": appid, "lang": lang, "id": rid,
                        "recommended": r.get("voted_up"),
                        "hours_total": round(a.get("playtime_forever", 0) / 60, 1),
                        "hours_at_review": round(a.get("playtime_at_review", 0) / 60, 1),
                        "helpful": r.get("votes_up", 0), "funny": r.get("votes_funny", 0),
                        "date": time.strftime("%Y-%m-%d", time.gmtime(r.get("timestamp_created", 0))),
                        "chars": len(r.get("review", "")), "text": r.get("review", "").strip(),
                    })
                nc = d.get("cursor")
                if not nc or nc == cursor:
                    break
                cursor = nc
                time.sleep(2.5)
        kept.sort(key=lambda x: (x["helpful"], x["hours_total"]), reverse=True)
        with open(OUT / f"{name}.jsonl", "w", encoding="utf-8") as f:
            for k in kept:
                f.write(json.dumps(k, ensure_ascii=False) + "\n")
        pos = sum(1 for k in kept if k["recommended"])
        rows.append((name, appid, seen_total, len(kept), pos, len(kept) - pos))
        print(name, seen_total, "->", len(kept), flush=True)
    with open(OUT / "摘要.md", "w", encoding="utf-8") as f:
        f.write("# Steam 心得型評論（原始資料）\n\n")
        f.write(f"抓取日 {time.strftime('%Y-%m-%d')}。語言：繁中、簡中、日文、英文。只留中日文 {MIN_CJK} 字以上、英文 {MIN_EN} 字元以上的長評；"
                "長不等於有內容，分析時仍要剔除情緒性發言。每行一則 JSON，依「有幫助」票數排序。"
                "連結格式：https://store.steampowered.com/app/<appid>/ ，評論編號在 id 欄。\n\n")
        f.write("| 遊戲 | App ID | 掃過的評論 | 留下的長評 | 推薦 | 不推薦 |\n|---|---:|---:|---:|---:|---:|\n")
        for r in rows:
            f.write("| %s | %d | %d | %d | %d | %d |\n" % r)
    print("done", flush=True)


if __name__ == "__main__":
    main()
