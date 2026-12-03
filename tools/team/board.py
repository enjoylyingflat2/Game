# -*- coding: utf-8 -*-
"""單頁看板：http://127.0.0.1:8777 同時看所有 AI 在做什麼。只在本機開。"""
import json
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

LOG = Path(r"D:\Game\logs_team")
DOC = Path(r"D:\Game\docs\討論_1202")
PAGE = """<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><title>三方討論看板</title><style>
body{margin:0;font:14px "Microsoft JhengHei",sans-serif;background:#111820;color:#dde6ee;height:100vh;display:flex;flex-direction:column}
header{padding:8px 14px;background:#1b2732;display:flex;gap:10px;flex-wrap:wrap;align-items:center}
header b{font-size:16px}.t{padding:3px 9px;border-radius:12px;background:#2a3947;cursor:pointer}.t.run{background:#1d5c8f}.t.ok{background:#1f6b45}.t.bad{background:#8a2f2f}
main{flex:1;display:grid;grid-template-columns:repeat(3,1fr);gap:6px;padding:6px;min-height:0}
section{display:flex;flex-direction:column;background:#0b1117;border-radius:6px;min-height:0}
h2{margin:0;padding:7px 10px;font-size:14px;background:#1b2732;border-radius:6px 6px 0 0}
pre{flex:1;overflow:auto;margin:0;padding:10px;white-space:pre-wrap;word-break:break-word;font:13px/1.6 "Microsoft JhengHei",monospace}
dialog{width:80%;height:85%;background:#111820;color:#dde6ee;border:1px solid #456}dialog pre{height:92%}
</style><header><b>三方討論看板</b><span id="f"></span></header><main id="m"></main>
<dialog id="d"><button onclick="d.close()">關閉</button><pre id="dt"></pre></dialog><script>
const N={neon:"Neon（Gemini 4 Neon high）",opus:"Opus（Claude Opus 5.5 high）",codex:"Codex（GPT-6.2-Sol high）"};
for(const k in N){const s=document.createElement("section");s.innerHTML="<h2 id=h_"+k+">"+N[k]+"</h2><pre id=p_"+k+"></pre>";m.append(s)}
async function show(n){dt.textContent=await (await fetch("/doc?"+encodeURIComponent(n))).text();d.showModal()}
async function go(){try{const j=await (await fetch("/data")).json();
f.innerHTML="";for(const t of j.tasks){const e=document.createElement("span");e.className="t "+(t.state=="執行中"?"run":t.state=="完成"?"ok":"bad");
e.textContent=t.task+" "+t.state+(t.chars?" "+t.chars+" 字":"")+" "+t.mins+" 分";if(t.state=="完成")e.onclick=()=>show(t.file);f.append(e)}
for(const k in N){const c=j.cur[k];if(!c)continue;document.getElementById("h_"+k).textContent=N[k]+"　"+c.task+"　"+c.state;
const p=document.getElementById("p_"+k),b=p.scrollHeight-p.scrollTop-p.clientHeight<60;if(p.textContent!=c.text){p.textContent=c.text;if(b)p.scrollTop=p.scrollHeight}}}catch(e){}}
go();setInterval(go,2000)</script></html>"""


class H(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send(self, body, kind):
        b = body.encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", kind + "; charset=utf-8")
        self.send_header("Content-Length", str(len(b)))
        self.end_headers()
        self.wfile.write(b)

    def do_GET(self):
        if self.path == "/data":
            tasks, cur = [], {}
            for f in sorted(LOG.glob("*.status.json"), key=lambda x: x.stat().st_mtime):
                try:
                    s = json.loads(f.read_text(encoding="utf-8"))
                except (ValueError, OSError):
                    continue
                task = f.name.replace(".status.json", "")
                mins = int(((s.get("end") or time.time()) - s["start"]) / 60)
                tasks.append(dict(task=task, state=s["state"], chars=s.get("chars"), mins=mins, file=Path(s["out"]).name))
                lf = LOG / f"{task}.log"
                old = cur.get(s["agent"])
                if not old or s["start"] > old["start"]:
                    text = lf.read_text(encoding="utf-8", errors="replace")[-15000:] if lf.exists() else ""
                    cur[s["agent"]] = dict(task=task, state=s["state"], text=text, start=s["start"])
            self.send(json.dumps(dict(tasks=tasks, cur=cur), ensure_ascii=False), "application/json")
        elif self.path.startswith("/doc?"):
            from urllib.parse import unquote
            p = DOC / Path(unquote(self.path[5:])).name
            self.send(p.read_text(encoding="utf-8") if p.exists() else "還沒有", "text/plain")
        else:
            self.send(PAGE, "text/html")


ThreadingHTTPServer(("127.0.0.1", 8777), H).serve_forever()
