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
  if [[ -e "$png" ]]; then printf '截圖目標已存在，請換檔名：%s\n' "$png" >&2; exit 2; fi
  args+=(-- "--screenshot=$png")
else
  args=(--headless "${args[@]}")
fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
timeout 90s "$godot" "${args[@]}" | tee "$log"
grep -Fxq 'WALKTHROUGH_OK 7/7' "$log" || { echo '未收到七階段走查完成訊號' >&2; exit 1; }
if [[ -n "${png:-}" ]]; then test -s "$png"; fi
