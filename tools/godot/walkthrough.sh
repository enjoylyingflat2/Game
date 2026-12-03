#!/usr/bin/env bash
# 用法：bash tools/godot/walkthrough.sh [輸出 PNG 路徑]
# 無參數時驗證無畫面的真實 GUI 事件；有 PNG 路徑時必須能開視窗。
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
project="$repo/src/Voyage.Godot"
godot="${GODOT_BIN:-godot}"
version="$("$godot" --version)"
if [[ "$version" != 4.7.2.*mono* ]]; then
  printf '需要 Godot 4.7.2 .NET；目前為 %s\n' "$version" >&2
  exit 2
fi
dotnet build "$project/Voyage.Godot.csproj"
"$godot" --headless --path "$project" --build-solutions --quit
args=(--path "$project" --script "$repo/tools/godot/walkthrough.gd")
if (( $# )); then
  png="$(realpath -m "$1")"
  mkdir -p "$(dirname "$png")"
  settlement="${png%.*}-結算.png"
  if [[ -e "$png" || -e "$settlement" ]]; then printf '截圖目標已存在，請換檔名：%s\n' "$png" >&2; exit 2; fi
  args+=(-- "--screenshot=$png" "--settlement=$settlement")
else
  args=(--headless "${args[@]}")
fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
timeout 90s "$godot" "${args[@]}" | tee "$log"
grep -Fxq 'WALKTHROUGH_OK 2/2 + restart' "$log" || { echo '未收到兩條航線與重玩的走查完成訊號' >&2; exit 1; }
if [[ -n "${png:-}" ]]; then test -s "$png" && test -s "$settlement"; fi
