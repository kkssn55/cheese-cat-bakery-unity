#!/usr/bin/env bash
set -euo pipefail
mapfile -t paths < <(find build/StandaloneLinux64 -type f -name 'CheeseCatBakery.x86_64')
test "${#paths[@]}" -eq 1
player="${paths[0]}"
# GameCI exports the binary under the container's UID. Elevate only the mode change.
if [[ ! -x "$player" ]]; then
    sudo chmod +x "$player"
fi
test -x "$player"
# Verify the exported files independently of the in-game acceptance checks.
readonly compact=640x360 wide=852x393 tablet=1024x768 small=667x375 views=12

# Screens of the open shop in the log as base64, to look at and to commit under docs/renders/bakery.
# Also after a failed check, when they are needed most.
show_shop() {
    local shot size
    for shot in player-check/{"$compact","$wide","$tablet","$small"}/continuous/*.jpg player-check/{"$wide","$tablet"}/bakery/*.jpg; do
        [[ -f "$shot" ]] || continue
        size="${shot#player-check/}"
        base64 -w 6000 "$shot" | sed "s|^|SHOPJPG ${size%%/*} $(basename "$shot") |"
    done
}
trap show_shop EXIT
export BAKERY_BOOKS="$PWD/Tools/CoreTests/Fixtures"
for size in "$compact" "$wide"; do
    export BAKERY_FRAMES="$PWD/player-check/$size"
    mkdir -p "$BAKERY_FRAMES"
    log="$BAKERY_FRAMES/player.log"
    status=0
    # The wide software render also encodes every frame of the 24 s walk.
    limit=360s
    if [[ "$size" == "$wide" ]]; then limit=540s; fi
    LIBGL_ALWAYS_SOFTWARE=1 timeout "$limit" xvfb-run -a -s "-screen 0 1440x900x24" \
        "$player" -force-glcore -screen-fullscreen 0 -screen-width "${size%x*}" -screen-height "${size#*x}" \
        -logFile "$log" -bakery-check || status=$?
    # Only show test lines and runtime diagnostics. The raw log is not uploaded.
    grep -E '^(Bakery (traffic|feet|store|village|line|view|opening|gauge|rail|cell|texture|sequence|day|measurements|lesson|lessons|queue|invest|bubble|framing|motion|complete|check failed)|[A-Za-z]+Exception:|Shader error|Error:)' "$log" || true
    test "$status" -eq 0
    grep -q "^Bakery traffic ${size%x*} arrival=[1-9].* departure=[1-9]" "$log"
    test "$(grep -c "^Bakery village ${size%x*} cat=" "$log")" -eq 6
    grep -q "^Bakery feet ${size%x*} routes=146 paws=292 maxSlip=" "$log"
    grep -q "^Bakery store ${size%x*} complete shots=42 visits=5 sales=62 profit=33 " "$log"
    grep -q "^Bakery store ${size%x*} growth shots=13 v1=61 v5=5225 shipped=[1-9]" "$log"
    grep -q "^Bakery opening ${size%x*} guest=0 " "$log"
    for sample in 06-oven fan-ready heat-warning; do
        grep -q "^Bakery gauge ${size%x*} $sample " "$log"
        # Issue #4: the fill is yellow until the tray is over-baked; 5,500 ms is 0.917T.
        for cell in yellow grey green; do
            grep -q "^Bakery cell ${size%x*} $sample $cell " "$log"
        done
        for cell in grey green; do
            grep -q "^Bakery texture ${size%x*} $sample $cell " "$log"
        done
    done
    # Red appears only on a burnt tray, sampled separately without the cell split.
    grep -q "^Bakery gauge ${size%x*} oven-burnt " "$log"
    grep -q "^Bakery day ${size%x*} " "$log"
    grep -q "^Bakery measurements ${size%x*} " "$log"
    # Issue #14: the onboarding pass after the regular day.
    grep -q "^Bakery lesson pot ${size%x*} .* shown start=" "$log"
    grep -q "^Bakery lesson pot-play ${size%x*} " "$log"
    grep -q "^Bakery lessons ${size%x*} shots=11 " "$log"
    # Issue #14: the second and third guests in line, before the onboarding pass.
    for sample in queue-2 queue-3 queue-oven queue-advance; do
        grep -q "^Bakery queue shot ${size%x*} $sample " "$log"
    done
    grep -q "^Bakery queue ${size%x*} complete shots=4 " "$log"
    # Issue #14: a bread bought on the settlement card and served in the next round, after the
    # onboarding pass.
    for sample in invest-receipt invest-shelf invest-bought invest-settled invest-order invest-serve; do
        grep -q "^Bakery invest shot ${size%x*} $sample " "$log"
    done
    grep -q "^Bakery invest shot ${size%x*} invest-serve .* picture=.* shown=" "$log"
    grep -q "^Bakery invest ${size%x*} complete shots=6 bought=Melon " "$log"
    # Issue #14: the bread picture in the guest's order bubble, for each of the six breads a guest can
    # order: there, whole, standing out from the paper and nowhere outside its box (the frame with the
    # picture against the same frame without it).
    for sample in cheese croissant cake melon baguette donut; do
        grep -q "^Bakery bubble shot ${size%x*} bubble-$sample words=.* picture=.* shown=.* strength=.* outline=.* gaps=.* spill=0\$" "$log"
    done
    grep -q "^Bakery bubble ${size%x*} complete shots=6 seen=.* minStrength=.* minOutline=" "$log"
    # Issue #4 section 8: the props keep clear of every edge of the safe area on the first screen and
    # in the shop, and the wave and the walk are signed off on joints that move (21 rows of the
    # joint-angle table, then the summary with the foot slip).
    for sample in 01-welcome 02-order 06-oven; do
        grep -q "^Bakery framing ${size%x*} $sample props=6 top=" "$log"
    done
    test "$(grep -c "^Bakery motion wave ${size%x*} t=" "$log")" -eq 21
    grep -q "^Bakery motion ${size%x*} complete elbow=.* turns=.* slip=.* stills=3 " "$log"
    grep -q "^Bakery complete ${size%x*} shots $views " "$log"
    python3 - "$size" "$wide" "$views" <<'PY'
import os
from pathlib import Path
import struct
import sys

folder = Path(os.environ['BAKERY_FRAMES'])
expected = tuple(map(int, sys.argv[1].split('x')))
views = int(sys.argv[3])
service = sorted((folder/'bakery').glob('*.png'))
if [path.name[:2] for path in service] != [f'{index:02}' for index in range(1, 43)]:
    raise ValueError('Missing bakery screen')
returns = sorted((folder/'continuous').glob('return-*.png'))
if [path.stem for path in returns] != ['return-capped', 'return-equipped', 'return-floor',
                                      'return-funds', 'return-haggle', 'return-line', 'return-mission', 'return-next',
                                      'return-off', 'return-ready', 'return-summary']:
    raise ValueError('Missing return or mission screen')
growth = sorted((folder/'continuous').glob('growth-*.png'))
if [path.stem for path in growth] != ['growth-confirm', 'growth-delivery', 'growth-dispatch',
                                    'growth-duty', 'growth-floor', 'growth-goal', 'growth-loaf', 'growth-plan',
                                    'growth-return', 'growth-street', 'growth-team', 'growth-transfer', 'growth-wait']:
    raise ValueError('Missing expansion, staff, branch or save migration screen')
preparation = sorted((folder/'continuous').glob('prep-*.png'))
if [path.stem for path in preparation] != ['prep-all', 'prep-board', 'prep-book', 'prep-choice',
                                            'prep-expanded', 'prep-pickup', 'prep-ready', 'prep-reserved']:
    raise ValueError('Missing recipe preparation screen')
village = sorted((folder/'continuous').glob('village-*.png'))
if [path.stem for path in village] != ['village-bridge', 'village-entry', 'village-first', 'village-fountain',
                                       'village-hello', 'village-pair', 'village-park', 'village-walk']:
    raise ValueError('Missing village, station or park screen')
for screen in service + returns + growth + preparation + village:
    data = screen.read_bytes()
    if not data.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', data, 16) != expected:
        raise ValueError(f'Invalid bakery frame {screen.name}')
if expected == (852, 393):
    walk = sorted((folder/'village').glob('walk-*.jpg'))
    if [p.stem for p in walk] != [f'walk-{i:03}' for i in range(576)]:
        raise ValueError('Missing village camera frames')
    if walk[62].read_bytes() == walk[348].read_bytes():
        raise ValueError('Station and park camera views are identical')
shots = sorted(folder.glob('*.png'))
if [s.name[:2] for s in shots] != [f'{n:02}' for n in range(1, views + 1)]:
    raise ValueError('Missing game screen')
details = [folder / 'detail' / f'{name}.png' for name in
           ('fan-ready', 'heat-warning', 'oven-burnt', 'round-receipt',
            'serve-Cheese', 'serve-Croissant', 'serve-Cake')]
for shot in shots + details:
    data = shot.read_bytes()
    if not data.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', data, 16) != expected:
        raise ValueError(f'Invalid player PNG or resolution: {shot}')

# The first order uses the same 30 Hz simulation and two fan strokes at both widths.
# Lossless, native-resolution crops are additional to the full-screen evidence.
# The tray now stays in until it is taken out in the perfect window (issue #4), so
# the frame count comes from the player's own log rather than a fixed 90.
log_lines = (folder/'player.log').read_text(errors='replace').splitlines()
logged, = (int(line.split('frames=')[1]) for line in log_lines if line.startswith('Bakery sequence '))
sequence = sorted((folder/'oven').glob('*.png'))
if logged < 90 or [f.name[:6] for f in sequence] != [f'f{n:04}-' for n in range(logged)]:
    raise ValueError('Incomplete oven sequence')
times = [int(f.stem[6:]) for f in sequence]
if times != sorted(set(times)) or not {733, 3733, 5500}.issubset(times) or not 6000 <= times[-1] <= 6300:
    raise ValueError('Unexpected oven times')
for shot in sequence:
    png = shot.read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != (164,55):
        raise ValueError(f'Invalid oven crop: {shot}')
print(f'Bakery oven sequence {sys.argv[1]} count={len(times)} from={times[0]} to={times[-1]}')

reviews = [folder / 'docs' / 'renders' / f'shop-{name}.jpg' for name in ('welcome', 'open', 'baking', 'settle')]
if sys.argv[1] != sys.argv[2]:
    reviews.append(folder / 'fan-ready.jpg')
for review in reviews:
    data = review.read_bytes()
    sof = data.find(b'\xff\xc0')  # EncodeToJPG writes a baseline JPEG, height before width.
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid player JPEG or resolution: {review}')

# Issue #14 onboarding: eleven lossless shots, their review JPEGs and the share card.
lessons = ['lesson-01-profile', 'lesson-02-order', 'lesson-03-oven', 'lesson-04-assist', 'lesson-05-serve',
           'lesson-06-payday', 'lesson-07-receipt', 'lesson-08-pot', 'lesson-09-decor', 'lesson-10-share',
           'lesson-11-free']
if sorted(p.stem for p in (folder/'lessons').glob('lesson-*.png')) != lessons:
    raise ValueError('Missing onboarding shot')
for name in lessons:
    png = (folder/'lessons'/f'{name}.png').read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != expected:
        raise ValueError(f'Invalid onboarding PNG: {name}')
    data = (folder/'docs'/'renders'/'onboarding'/f'{name}.jpg').read_bytes()
    sof = data.find(b'\xff\xc0')
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid onboarding JPEG: {name}')
# Issue #14 waiting line: four lossless shots and their review JPEGs.
queue = ['queue-2', 'queue-3', 'queue-oven', 'queue-advance']
if sorted(p.stem for p in (folder/'queue').glob('queue-*.png')) != sorted(queue):
    raise ValueError('Missing waiting-line shot')
for name in queue:
    png = (folder/'queue'/f'{name}.png').read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != expected:
        raise ValueError(f'Invalid waiting-line PNG: {name}')
    data = (folder/'docs'/'renders'/'queue'/f'{name}.jpg').read_bytes()
    sof = data.find(b'\xff\xc0')
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid waiting-line JPEG: {name}')
print(f'Bakery queue files {sys.argv[1]} shots={len(queue)}')
# Issue #14 investments: six lossless shots and their review JPEGs.
invest = ['invest-receipt', 'invest-shelf', 'invest-bought', 'invest-settled', 'invest-order', 'invest-serve']
if sorted(p.stem for p in (folder/'invest').glob('invest-*.png')) != sorted(invest):
    raise ValueError('Missing investment shot')
for name in invest:
    png = (folder/'invest'/f'{name}.png').read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != expected:
        raise ValueError(f'Invalid investment PNG: {name}')
    data = (folder/'docs'/'renders'/'invest'/f'{name}.jpg').read_bytes()
    sof = data.find(b'\xff\xc0')
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid investment JPEG: {name}')
print(f'Bakery invest files {sys.argv[1]} shots={len(invest)}')
# Issue #14 order bubble: six lossless shots, their review JPEGs and a lossless close-up of each bubble.
bubble = [f'bubble-{name}' for name in ('cheese', 'croissant', 'cake', 'melon', 'baguette', 'donut')]
if sorted(p.stem for p in (folder/'bubble').glob('bubble-*.png')) != sorted(bubble):
    raise ValueError('Missing order bubble shot')
for name in bubble:
    png = (folder/'bubble'/f'{name}.png').read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != expected:
        raise ValueError(f'Invalid order bubble PNG: {name}')
    data = (folder/'docs'/'renders'/'bubble'/f'{name}.jpg').read_bytes()
    sof = data.find(b'\xff\xc0')
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid order bubble JPEG: {name}')
    close = (folder/'docs'/'renders'/'bubble'/f'{name}-close.png').read_bytes()
    size = struct.unpack_from('>II', close, 16)
    # The bubble is 182 by 64 units of the canvas, with four pixels of the room on every side.
    if not close.startswith(b'\x89PNG\r\n\x1a\n') or not (150 <= size[0] <= 210 and 55 <= size[1] <= 80):
        raise ValueError(f'Invalid order bubble close-up: {name} {size}')
print(f'Bakery bubble files {sys.argv[1]} shots={len(bubble)}')

# Issue #4 section 8: the motion sign-off's stills, four directions side by side, and at the wide
# width the 3 s film of the wave from two angles.
def jpeg(path, size):
    data = path.read_bytes()
    sof = data.find(b'\xff\xc0')
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != size[::-1]):
        raise ValueError(f'Invalid motion JPEG: {path}')
for name in ('wave-bent', 'wave-open', 'walk-stride'):
    jpeg(folder/'docs'/'renders'/'motion'/f'{name}.jpg', (1200, 300))
wave = sorted(path.name for path in (folder/'motion-wave').glob('*.jpg'))
if wave != ([f'w{n:03}.jpg' for n in range(60)] if sys.argv[1] == sys.argv[2] else []):
    raise ValueError('Unexpected wave film frames')
for name in wave:
    jpeg(folder/'motion-wave'/name, (600, 300))
print(f'Bakery motion files {sys.argv[1]} stills=3 film={len(wave)}')

card = (folder/'lessons'/'first-shift.png').read_bytes()
if not card.startswith(b'\x89PNG\r\n\x1a\n') or not 200 <= struct.unpack_from('>I', card, 16)[0] <= expected[0]:
    raise ValueError('Invalid share card')
print(f'Bakery onboarding {sys.argv[1]} shots={len(lessons)} card={struct.unpack_from(">II", card, 16)}')

if sys.argv[1] == sys.argv[2]:
    lines = (folder/'player.log').read_text(errors='replace').splitlines()
    frame_count, = (int(line.split()[-1]) for line in lines if line.startswith('Bakery complete '))
    frames = sorted(path.name for path in (folder/'motion').glob('*.jpg'))
    if frame_count == 0 or frames != [f'f{n:04}.jpg' for n in range(frame_count)]:
        raise ValueError('Missing motion review frames')
PY
done
# The open shop on an iPad and on the smallest iPhone: every control, page and word again.
# A failure at one size still lets the other run, so one job shows everything there is to fix.
failed=0
for size in "$tablet" "$small"; do
    export BAKERY_FRAMES="$PWD/player-check/$size"
    mkdir -p "$BAKERY_FRAMES"
    log="$BAKERY_FRAMES/player.log"
    status=0
    LIBGL_ALWAYS_SOFTWARE=1 timeout 360s xvfb-run -a -s "-screen 0 1440x900x24" \
        "$player" -force-glcore -screen-fullscreen 0 -screen-width "${size%x*}" -screen-height "${size#*x}" \
        -logFile "$log" -bakery-check || status=$?
    grep -E '^(Bakery (traffic|store|village|line|complete|check failed)|[A-Za-z]+Exception:|Shader error|Error:)' "$log" || true
    if [[ "$status" -ne 0 ]]; then failed=1; continue; fi
    grep -q "^Bakery store ${size%x*} complete shots=42 visits=5 sales=62 profit=33 " "$log"
    grep -q "^Bakery store ${size%x*} growth shots=13 v1=61 v5=5225 shipped=[1-9]" "$log"
    test "$(find "$BAKERY_FRAMES/bakery" -name '*.png' | wc -l)" -eq 42
    test "$(find "$BAKERY_FRAMES/continuous" -name 'return-*.png' -o -name 'growth-*.png' | wc -l)" -eq 24
    test "$(find "$BAKERY_FRAMES/continuous" -name 'prep-*.png' | wc -l)" -eq 8
    test "$(find "$BAKERY_FRAMES/continuous" -name 'village-*.png' | wc -l)" -eq 8
    test "$(grep -c "^Bakery village ${size%x*} cat=" "$log")" -eq 6
    if [[ "$size" == "$tablet" ]]; then
        test "$(find "$BAKERY_FRAMES/village" -name 'walk-*.jpg' | wc -l)" -eq 120
    fi
done
test "$failed" -eq 0

# The review JPEGs of the waiting line, in the log as base64, so they can be committed to
# docs/renders/queue without downloading the artifact.
for size in "$compact" "$wide"; do
    for shot in player-check/"$size"/docs/renders/queue/*.jpg; do
        base64 -w 0 "$shot" | fold -w 6000 | sed "s|^|QUEUEJPG $size $(basename "$shot") |"
    done
done

# The review JPEGs of the investment pass, in the log as base64, to commit under docs/renders. The
# day's settlement card and the onboarding's last card show the new investment button, so they follow.
for size in "$compact" "$wide"; do
    renders="player-check/$size/docs/renders"
    for shot in "$renders"/invest/*.jpg "$renders"/shop-settle.jpg "$renders"/onboarding/lesson-11-free.jpg; do
        base64 -w 6000 "$shot" | sed "s|^|INVESTJPG $size ${shot#"$renders"/} |"
    done
done

# Issue #14 order bubble: the six orders and their close-ups, and every other review picture that
# shows an order bubble (the waiting line and the investment pass are already above; of the lessons,
# the second to the fourth), in the log as base64, to commit under docs/renders.
for size in "$compact" "$wide"; do
    renders="player-check/$size/docs/renders"
    for shot in "$renders"/bubble/*.jpg "$renders"/bubble/*-close.png "$renders"/onboarding/lesson-0[234]-*.jpg; do
        base64 -w 6000 "$shot" | sed "s|^|BUBBLEIMG $size ${shot#"$renders"/} |"
    done
done

# Issue #4 section 8: the first screen, the oven and the settlement at both widths, the motion
# stills and the wave film, in the log as base64, to commit under docs/renders.
for size in "$compact" "$wide"; do
    renders="player-check/$size/docs/renders"
    for shot in "$renders"/shop-welcome.jpg "$renders"/shop-open.jpg "$renders"/shop-baking.jpg "$renders"/shop-settle.jpg; do
        base64 -w 6000 "$shot" | sed "s|^|MOTIONJPG $size ${shot#"$renders"/} |"
    done
done
# The studio views do not depend on the window, so one width is enough.
for shot in player-check/"$wide"/docs/renders/motion/*.jpg; do
    base64 -w 6000 "$shot" | sed "s|^|MOTIONJPG $wide motion/$(basename "$shot") |"
done
for shot in player-check/"$wide"/motion-wave/*.jpg; do
    base64 -w 6000 "$shot" | sed "s|^|WAVEJPG $(basename "$shot") |"
done

# Town P1 (docs/town-camera-p1.md): the top view, the camera boundary and the fog beyond the
# island, in the same player at the same two widths. The shop runs above are untouched.
readonly town_views=8
for size in "$compact" "$wide"; do
    export TOWN_FRAMES="$PWD/player-check/town-$size"
    mkdir -p "$TOWN_FRAMES"
    log="$TOWN_FRAMES/player.log"
    status=0
    LIBGL_ALWAYS_SOFTWARE=1 timeout 360s xvfb-run -a -s "-screen 0 1440x900x24" \
        "$player" -force-glcore -screen-fullscreen 0 -screen-width "${size%x*}" -screen-height "${size#*x}" \
        -logFile "$log" -town-check || status=$?
    grep -E '^(Town (view|measurements|complete|check failed)|[A-Za-z]+Exception:|Shader error|Error:)' "$log" || true
    test "$status" -eq 0
    for shot in 01-home 02-zoom-out 03-zoom-in 04-edge-pull 05-edge-rest 06-top-rest 07-night-home 08-night-edge; do
        grep -q "^Town view ${size%x*} $shot " "$log"
    done
    # The middle of the town is never fogged, and no shot has fog on a clear pixel or a hard step in the fog.
    test "$(grep -c "^Town view ${size%x*} .* changed=0 steps=0 " "$log")" -eq "$town_views"
    grep -q "^Town view ${size%x*} 01-home .* clear=100.0% " "$log"
    grep -q "^Town view ${size%x*} 05-edge-rest .* over=0.000 " "$log"
    grep -q "^Town measurements ${size%x*} pieces=161 " "$log"
    grep -q "^Town complete ${size%x*} shots $town_views\$" "$log"
    python3 - "$size" "$town_views" <<'PY'
import os
from pathlib import Path
import struct
import sys

folder = Path(os.environ['TOWN_FRAMES'])
expected = tuple(map(int, sys.argv[1].split('x')))
shots = sorted((folder/'town').glob('*.png'))
if [s.name[:2] for s in shots] != [f'{n:02}' for n in range(1, int(sys.argv[2]) + 1)]:
    raise ValueError('Missing town screen')
for shot in shots:
    png = shot.read_bytes()
    if not png.startswith(b'\x89PNG\r\n\x1a\n') or struct.unpack_from('>II', png, 16) != expected:
        raise ValueError(f'Invalid town PNG or resolution: {shot}')
    data = (folder/'docs'/'renders'/'town'/f'town-{shot.stem}.jpg').read_bytes()
    sof = data.find(b'\xff\xc0')  # EncodeToJPG writes a baseline JPEG, height before width.
    if (not data.startswith(b'\xff\xd8') or not data.endswith(b'\xff\xd9') or sof < 0
            or struct.unpack_from('>HH', data, sof+5) != expected[::-1]):
        raise ValueError(f'Invalid town JPEG or resolution: {shot.stem}')
print(f'Town files {sys.argv[1]} shots={len(shots)}')
PY
done
# Checklist 4-8: the frame-time tour (-town-pace) runs to its end in the same player: three zooms,
# each as played, with the full meshes and without the fog pass. These times are software
# rendering on the CI machine. They are not a device measurement and pass nothing.
pace="$PWD/player-check/town-pace"
mkdir -p "$pace"
status=0
LIBGL_ALWAYS_SOFTWARE=1 timeout 360s xvfb-run -a -s "-screen 0 1440x900x24" \
    "$player" -force-glcore -screen-fullscreen 0 -screen-width "${wide%x*}" -screen-height "${wide#*x}" \
    -logFile "$pace/player.log" -town-pace-once || status=$?
grep -E '^(Town pace|[A-Za-z]+Exception:|Shader error|Error:)' "$pace/player.log" || true
test "$status" -eq 0
test "$(grep -c "^Town pace $wide zoom=" "$pace/player.log")" -eq 9
for zoom in 0.80 1.00 2.60; do
    grep -q "^Town pace $wide zoom=$zoom meshes=lighter fog=on " "$pace/player.log"
    grep -q "^Town pace $wide zoom=$zoom meshes=full fog=on town-triangles=1163713 lighter-pieces=0 " "$pace/player.log"
    grep -q "^Town pace $wide zoom=$zoom meshes=lighter fog=off " "$pace/player.log"
done
grep -q "^Town pace complete $wide stretches 9 " "$pace/player.log"

# The town review JPEGs in the log as base64, to commit under docs/renders/town.
for size in "$compact" "$wide"; do
    for shot in player-check/town-"$size"/docs/renders/town/*.jpg; do
        base64 -w 6000 "$shot" | sed "s|^|TOWNJPG $size $(basename "$shot") |"
    done
done
