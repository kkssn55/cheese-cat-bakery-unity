#!/usr/bin/env bash
set -euo pipefail
mapfile -t paths < <(find build/StandaloneLinux64 -type f -name 'CheeseCatBakery.x86_64')
test "${#paths[@]}" -eq 1
player="${paths[0]}"
chmod +x "$player"
for size in 640x360 852x393; do
    export BAKERY_FRAMES="$PWD/player-check/$size"
    mkdir -p "$BAKERY_FRAMES"
    log="$BAKERY_FRAMES/player.log"
    status=0
    LIBGL_ALWAYS_SOFTWARE=1 timeout 360s xvfb-run -a -s "-screen 0 1440x900x24" \
        "$player" -force-glcore -screen-fullscreen 0 -screen-width "${size%x*}" -screen-height "${size#*x}" \
        -logFile "$log" -bakery-check || status=$?
    # Only show test lines and runtime diagnostics. The raw log is not uploaded.
    grep -E '^(Bakery (view|complete|check failed)|[A-Za-z]+Exception:|Shader error|Error:)' "$log" || true
    test "$status" -eq 0
    grep -q "^Bakery complete ${size%x*} shots 12 " "$log"
    python3 - "$size" <<'PY'
import os
from pathlib import Path
import struct
import sys

folder = Path(os.environ['BAKERY_FRAMES'])
expected = tuple(map(int, sys.argv[1].split('x')))
shots = sorted(folder.glob('*.png'))
if len(shots) != 12 or [s.name[:2] for s in shots] != [f'{n:02}' for n in range(1, 13)]:
    raise ValueError('Missing game screen')
for shot in shots:
    if struct.unpack_from('>II', shot.read_bytes(), 16) != expected:
        raise ValueError(f'Unexpected resolution for {shot}')
if expected[0] == 852 and not list((folder/'motion').glob('*.jpg')):
    raise ValueError('Missing motion review')
PY
done
