#!/usr/bin/env bash
# Run from the directory of the extracted Linux release under xvfb-run.
set -euo pipefail
test -x ./Voyage
scratch=$(mktemp -d)
trace=$scratch/trace
touch "$trace"
pid=
cleanup() {
  if [[ -n $pid ]]; then kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; fi
  cat "$trace"
  rm -f "$trace"
  rm -rf "$scratch"
}
trap cleanup EXIT
env -u DOTNET_ROOT -u DOTNET_ROOT_X64 PATH=/usr/bin:/bin XDG_DATA_HOME="$scratch/data" \
  stdbuf -oL -eL ./Voyage --display-driver x11 --audio-driver Dummy --resolution 1280x720 --position 0,0 -- --export-input-trace --voyage-seed=1628 >"$trace" 2>&1 &
pid=$!
die() { echo "Exported mouse walkthrough: $*" >&2; exit 1; }
health() {
  kill -0 "$pid" 2>/dev/null || die 'Voyage exited'
  if grep -Eiq '(^[[:space:]]*(SCRIPT ERROR|ERROR):|focus_entered|tree_exited)' "$trace"; then
    die 'Godot reported an error'
  fi
}
offset=0
await_line() {
  local kind=$1 name=$2 found
  for ((i=0; i<150; i++)); do
    health
    found=$(tail -n "+$((offset + 1))" "$trace" | awk -v kind="$kind" -v name="$name" '$1 == kind && $2 == name { line=$0 } END { print line }')
    if [[ -n $found ]]; then printf '%s\n' "$found"; return; fi
    sleep .1
  done
  die "missing $kind $name after line $offset"
}
window=
for ((i=0; i<150; i++)); do
  health
  window=$(xdotool search --onlyvisible --pid "$pid" 2>/dev/null | head -n 1 || true)
  [[ -z $window ]] || break
  sleep .1
done
[[ -n $window ]] || die 'visible X11 window not found'
# Xvfb has no window manager; use X input focus, not EWMH window activation.
timeout 5s xdotool windowfocus --sync "$window" || die 'could not focus the X11 game window'
click() {
  local hit marker name x y geometry
  hit=$(await_line EXPORT_HIT "$1")
  read -r marker name x y <<<"$hit"
  [[ $x =~ ^[0-9]+([.][0-9]+)?$ && $y =~ ^[0-9]+([.][0-9]+)?$ ]] || die "invalid coordinates: $hit"
  x=${x%%.*}
  y=${y%%.*}
  geometry=$(xdotool getwindowgeometry --shell "$window")
  local width height
  width=$(sed -n 's/^WIDTH=//p' <<<"$geometry")
  height=$(sed -n 's/^HEIGHT=//p' <<<"$geometry")
  [[ $width =~ ^[0-9]+$ && $height =~ ^[0-9]+$ ]] || die "unexpected window geometry: $geometry"
  ((x > 0 && x < width && y > 0 && y < height)) || die "control outside viewport: $hit (window ${width}x${height})"
  offset=$(wc -l <"$trace")
  echo "X11_CLICK $name at $x,$y"
  xdotool mousemove --window "$window" "$x" "$y"
  sleep .08
  xdotool mousedown 1
  sleep .08
  xdotool mouseup 1
}
click Action0
# Some X11 drivers consume the first click while the newly mapped window settles.
# Only repeat once, and only if the first click neither opened FreeView nor reported an error.
for ((i=0; i<40; i++)); do
  health
  if grep -Fxq 'VOYAGE_FREE_READY' "$trace"; then break; fi
  sleep .1
done
if ! grep -Fxq 'VOYAGE_FREE_READY' "$trace"; then
  echo 'X11_TITLE_FOCUS_RETRY (no FreeView transition)'
  offset=0
  click Action0
fi
for ((i=0; i<150; i++)); do
  health
  grep -Fxq VOYAGE_SEA_ART_READY "$trace" && break
  sleep .1
done
grep -Fxq VOYAGE_SEA_ART_READY "$trace" || die 'release sea art did not load'
click DetailsToggle
click MarketTab
grep -Fxq 'VOYAGE_YUEGANG_ART_READY' "$trace" || die 'watercolor asset did not load in the export'
for pane in market report; do
  if [[ $pane == market ]]; then
    selector=GoodSelector
    choices=MarketChoice
  else
    click ReportsTab
    selector=ReportGoodSelector
    choices=ReportChoice
  fi
  seen=()
  for n in 1 2 3 4; do
    click "$selector"
    click "$choices$n"
    pick=$(await_line EXPORT_PICK "$pane")
    read -r marker id commodity extra <<<"$pick"
    [[ -n $commodity && -z $extra ]] || die "invalid pick: $pick"
    for prior in "${seen[@]}"; do
      [[ $commodity != "$prior" ]] || die "two different items returned $commodity"
    done
    seen+=("$commodity")
  done
done
sleep 1
health
echo EXPORTED_X11_MOUSE_WALKTHROUGH_OK
