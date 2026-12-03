#!/usr/bin/env bash
# 用法：bash tools/godot/walkthrough.sh [輸出 PNG 路徑]
# 無參數時驗證無畫面的真實 GUI 事件；有 PNG 路徑時必須能開視窗。
# 可用 DEMO_SCENARIO=ordinary DEMO_SEED=1626 指定第一局。
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
project="$repo/src/Voyage.Godot"
godot="${GODOT_BIN:-godot}"
version="$("$godot" --version)"
if [[ "$version" != 4.7.2.*mono* ]]; then
  printf '需要 Godot 4.7.2 .NET；目前為 %s\n' "$version" >&2
  exit 2
fi
printf '%s\n' '走查準備：建置 C#' >&2
timeout --kill-after=15s 150s dotnet build "$project/Voyage.Godot.csproj"
printf '%s\n' '走查準備：Godot 匯入與建置' >&2
timeout --kill-after=15s 120s "$godot" --headless --path "$project" --build-solutions --quit
args=(--path "$project" --script "$repo/tools/godot/walkthrough.gd")
user_args=()
[[ -z "${DEMO_SCENARIO:-}" ]] || user_args+=("--demo-scenario=$DEMO_SCENARIO")
[[ -z "${DEMO_SEED:-}" ]] || user_args+=("--demo-seed=$DEMO_SEED")
if (( $# )); then
  png="$(realpath -m "$1")"
  mkdir -p "$(dirname "$png")"
  settlement="${png%.*}-結算.png"
  if [[ -e "$png" || -e "$settlement" ]]; then printf '截圖目標已存在，請換檔名：%s\n' "$png" >&2; exit 2; fi
  user_args+=("--screenshot=$png" "--settlement=$settlement")
else
  args=(--headless "${args[@]}")
fi
if (( ${#user_args[@]} )); then args+=(-- "${user_args[@]}"); fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
timeout --kill-after=15s 90s "$godot" "${args[@]}" | tee "$log"
grep -Fxq 'WALKTHROUGH_OK 2/2 + restart' "$log" || { echo '未收到兩條航線與重玩的走查完成訊號' >&2; exit 1; }
if [[ -n "${png:-}" ]]; then test -s "$png" && test -s "$settlement"; fi
