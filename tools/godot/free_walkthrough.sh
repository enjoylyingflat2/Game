#!/usr/bin/env bash
# 用法：bash tools/godot/free_walkthrough.sh [截圖目錄]
set -euo pipefail
repo="$(cd "$(dirname "$0")/../.." && pwd)"
project="$repo/src/Voyage.Godot"
godot="${GODOT_BIN:-godot}"
version="$("$godot" --version)"
[[ "$version" == 4.7.2.*mono* ]] || { printf '需要 Godot 4.7.2 .NET；目前為 %s\n' "$version" >&2; exit 2; }
printf '%s\n' '走查準備：建置 C#' >&2
timeout --kill-after=15s 150s dotnet build "$project/Voyage.Godot.csproj"
printf '%s\n' '走查準備：Godot 匯入與建置' >&2
timeout --kill-after=15s 120s "$godot" --headless --path "$project" --build-solutions --quit
args=(--path "$project" --script "$repo/tools/godot/free_walkthrough.gd")
if (( $# )); then
  screenshot_dir="$(realpath -m "$1")"
  mkdir -p "$screenshot_dir"
  args+=(-- --voyage-seed=1628 "--screenshots=$screenshot_dir")
else
  args=(--headless "${args[@]}" -- --voyage-seed=1628)
fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
timeout --kill-after=15s 170s "$godot" "${args[@]}" 2>&1 | tee "$log"
if grep -E "(ERROR):.*(focus_entered|tree_exited)|^SCRIPT ERROR:" "$log"; then
  printf '走查出現選單訊號或腳本錯誤。\n' >&2
  exit 1
fi
grep -Fxq 'YUEGANG_LANDING_OK' "$log"
grep -Fxq 'YUEGANG_INDOOR_OK' "$log"
grep -Fxq 'TAYOUAN_LANDING_OK' "$log"
grep -Eq '^FREE_BERTH_NOTE_(EMPTY|MARK [a-z]+)$' "$log"
grep -Fxq 'YUEGANG_ARRIVAL_OK' "$log"
grep -Fxq 'FREE_OFFER_PICK_OK' "$log"
grep -Fxq 'FREE_CHART_INTERACTIONS_OK' "$log"
grep -Fxq 'FREE_AMBIENT_CONTINUES_OK' "$log"
grep -Fxq 'FREE_SUPPLY_PLAN_OK' "$log"
for port in nagasaki hoian; do
  grep -Fxq "FREE_EXTRA_PORT_ART_OK $port" "$log"
done
grep -Fxq 'FREE_CARGO_ART_OK GoodSelector' "$log"
grep -Fxq 'FREE_CARGO_ART_OK ReportGoodSelector' "$log"
grep -Fxq 'FREE_WALKTHROUGH_OK' "$log"
grep -Eq '^FREE_OFFER_HANDOVER tayouan silk cost=[0-9]+ paid=[0-9]+$' "$log"
grep -Eq '^FREE_OFFER_HANDOVER manila sugar cost=[0-9]+ paid=[0-9]+$' "$log"
if [[ -n "${screenshot_dir:-}" ]]; then
  grep -Fxq 'FREE_CHART_VIEWPORT 1280x720 EDGES_OK' "$log"
  grep -Fxq 'FREE_CHART_VIEWPORT 1280x800 EDGES_OK' "$log"
  for screenshot in 海圖-1280x720 海圖-1280x800 00-月港水彩入口 00b-海圖船名 01b-月港酒館 01c-八種水彩貨圖 01-月港 02-航行 02b-海上換貨 03-大員 04-船傳商情 05-生絲船單-出發 05-生絲船單-交貨 06-蔗糖船單-出發 06-蔗糖船單-交貨 07-回到月港 08-長崎 09-會安; do test -s "$screenshot_dir/$screenshot.png"; done
fi

# Save walkthrough gets a fresh user profile; don't touch normal saves even if called locally.
resume_home="$(mktemp -d)"
trap 'rm -f "$log"; rm -rf -- "$resume_home"' EXIT
save_args=(--path "$project" --script "$repo/tools/godot/free_save_walkthrough.gd")
if (( ! $# )); then save_args=(--headless "${save_args[@]}"); fi
XDG_DATA_HOME="$resume_home/data" XDG_CONFIG_HOME="$resume_home/config" VOYAGE_TEST_SETTINGS=isolated-userdata \
  timeout 45s "$godot" "${save_args[@]}" -- --voyage-seed=1628 2>&1 | tee "$log"
grep -Eq '^FREE_SAVE_RESUME_OK ' "$log"
