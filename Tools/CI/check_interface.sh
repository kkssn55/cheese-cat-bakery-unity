#!/usr/bin/env bash
# Run the exact CI binary with isolated saves. Produce the reference half of the iOS comparison.
set -euo pipefail
root="${1:?Directory containing the exported Linux player}"
out="${2:?New directory for the verified UI gallery}"
mapfile -t players < <(find "$root" -type f -name CheeseCatBakery.x86_64)
test "${#players[@]}" = 1
player="${players[0]}"
[[ -x "$player" ]] || chmod +x "$player"
export BAKERY_BOOKS="$PWD/Tools/CoreTests/Fixtures"
export BAKERY_FRAMES
BAKERY_FRAMES="$(mktemp -d)"
export LIBGL_ALWAYS_SOFTWARE=1
trap 'tail -n 28 "$BAKERY_FRAMES/player.log" || true; cat "$BAKERY_FRAMES/error.txt" || true' ERR
timeout --kill-after=10s 1800s xvfb-run -a -s "-screen 0 1920x1080x24" "$player" \
    -force-glcore -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
    -logFile "$BAKERY_FRAMES/player.log" -bakery-check -bakery-ui-check
grep -q '^Bakery complete 1920 shots 12 film 0$' "$BAKERY_FRAMES/player.log"
python3 Tools/CI/ui_review.py "$BAKERY_FRAMES" "$out"
