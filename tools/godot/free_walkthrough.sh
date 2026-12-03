#!/usr/bin/env bash
# 用法：bash tools/godot/free_walkthrough.sh [截圖目錄]
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
project="$repo/src/Voyage.Godot"
godot="${GODOT_BIN:-godot}"
version="$("$godot" --version)"
[[ "$version" == 4.7.2.*mono* ]] || { printf '需要 Godot 4.7.2 .NET；目前為 %s\n' "$version" >&2; exit 2; }
dotnet build "$project/Voyage.Godot.csproj"
"$godot" --headless --path "$project" --build-solutions --quit
args=(--path "$project" --script "$repo/tools/godot/free_walkthrough.gd")
if (( $# )); then
  screenshot_dir="$(realpath -m "$1")"
  mkdir -p "$screenshot_dir"
  args+=(-- "--screenshots=$screenshot_dir")
else
  args=(--headless "${args[@]}")
fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
timeout 115s "$godot" "${args[@]}" | tee "$log"
grep -Fxq 'FREE_WALKTHROUGH_OK' "$log"
if [[ -n "${screenshot_dir:-}" ]]; then
  for screenshot in 01-月港 02-航行 02b-海上換貨 03-大員 04-船傳商情; do test -s "$screenshot_dir/$screenshot.png"; done
fi
