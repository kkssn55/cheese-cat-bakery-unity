"""Match the review tables to the actual GLB, without third-party Python packages."""
from collections import Counter, defaultdict
import json
import math
import re
import struct

from verify_project import ROOT, require

JOINTS = 27
VERTICES = 18_667
CLIPS = 8
KEY_TIMES = 290
WEIGHT_EPSILON = 1e-5
TOLERANCE = 1e-6
FILM_SECONDS = 32.2
FILM_FPS = 60
FILM_FRAMES = 1932
FILM_SIZE = (1280, 720)
SEAM_DIGITS = 5
MAX_NORMAL_DEGREES = 2


def verify_film(data):
    # Inspect the single constant-rate H.264 track exported by this project.
    def child(view, target):
        while len(view) >= 8:
            n, kind = struct.unpack_from('>I4s', view)
            require(8 <= n <= len(view), 'Invalid MP4 box size')
            if kind == target:
                return view[8:n]
            view = view[n:]
        raise ValueError(f'Missing MP4 box {target!r}')

    root = memoryview(data)
    child(root, b'ftyp')
    require(len(child(root, b'mdat')) > 0, 'Empty film')
    track = child(child(root, b'moov'), b'trak')
    media = child(track, b'mdia')
    require(child(media, b'hdlr')[8:12] == b'vide', 'Expected a video track')
    width, height = struct.unpack_from('>II', child(track, b'tkhd')[-8:])
    require((width >> 16, height >> 16) == FILM_SIZE, 'Unexpected width or height')
    timeline = child(media, b'mdhd')
    require(timeline[0] == 0, 'Unsupported media header version')
    scale, ticks = struct.unpack_from('>II', timeline, 12)
    samples = child(child(media, b'minf'), b'stbl')
    count, frames, step = struct.unpack_from('>III', child(samples, b'stts'), 4)
    require(count == 1 and step > 0 and step * FILM_FPS == scale and
            frames == FILM_FRAMES and frames * step == ticks, 'Unexpected MP4 rate or timing')
    print(f'Cheese render {FILM_SIZE} {frames} frames at {FILM_FPS} fps')


def seam_errors(groups):
    bad = 0
    for normals in groups.values():
        if len(normals) <= 1:
            continue
        direction = tuple(sum(axis) for axis in zip(*normals))
        for n in normals:
            denom = math.hypot(*direction) * math.hypot(*n)
            dot = sum(a * b for a, b in zip(direction, n))
            if not (denom > 0 and dot >= denom * math.cos(math.radians(MAX_NORMAL_DEGREES))):
                bad += 1
    return bad


def verify(data, text):
    magic, version, length, size, kind = struct.unpack_from('<4sIII4s', data)
    require((magic, version, length, kind) == (b'glTF', 2, len(data), b'JSON'), 'Cheese GLB not hydrated')
    glb = json.loads(data[20:20 + size])
    binary = memoryview(data)[28 + size:]

    def read(index):
        a = glb['accessors'][index]
        view = glb['bufferViews'][a['bufferView']]
        offset = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        item = struct.Struct('<' + {'SCALAR': '1', 'VEC3': '3', 'VEC4': '4'}[a['type']] +
                             {5121: 'B', 5123: 'H', 5126: 'f'}[a['componentType']])
        stride = view.get('byteStride', item.size)
        return [item.unpack_from(binary, offset + i * stride) for i in range(a['count'])]

    tables = [[cell.strip().strip('`') for cell in line.split('|')[1:-1]]
              for line in text.splitlines() if re.match(r'^\| \d', line)]
    joints = [row for row in tables if len(row) == 5]
    clips = [row for row in tables if len(row) == 6]
    nodes = glb['nodes']
    parents = {child: node['name'] for node in nodes for child in node.get('children', [])}
    indices = glb['skins'][0]['joints']
    require(len(indices) == len(joints) == JOINTS, f'Expected {JOINTS} documented joints')
    coverage = Counter()
    groups = defaultdict(list)
    vertices = 0
    for mesh in glb['meshes']:
        for part in mesh['primitives']:
            attrs = part['attributes']
            ids = read(attrs['JOINTS_0'])
            weights = read(attrs['WEIGHTS_0'])
            require(len(ids) == len(weights) == glb['accessors'][attrs['POSITION']]['count'], mesh['name'])
            if mesh['name'] in ('Cheese', 'Mittens'):
                for pos, normal in zip(read(attrs['POSITION']), read(attrs['NORMAL'])):
                    groups[tuple(round(v, SEAM_DIGITS) for v in pos)].append(normal)
            vertices += len(ids)
            for bones, amounts in zip(ids, weights):
                require(max(bones) < len(indices) and min(amounts) >= 0 and
                        abs(sum(amounts) - 1) < TOLERANCE, 'Bad skin weights')
                coverage.update({i for i, w in zip(bones, amounts) if w > WEIGHT_EPSILON})
    require(groups and seam_errors(groups) == 0, 'Split normals on coat or forepaws')
    require(vertices == VERTICES, 'Check vertex count in cheese-rig.md')
    for i, node in enumerate(indices):
        expected = [str(i), nodes[node]['name'], parents[node], str(coverage[i])]
        require(coverage[i] and joints[i][:4] == expected and joints[i][4], 'Joint table mismatch ' + str(i))

    require(len(glb['animations']) == len(clips) == CLIPS, f'Expected {CLIPS} documented clips')
    total = 0
    keys = 0
    for clip, (start, name, span, count, repeats, notes) in zip(glb['animations'], clips):
        timeline = {sampler['input'] for sampler in clip['samplers']}
        require(len(timeline) == 1, 'Check shared timestamps for ' + name)
        frames = [value for value, in read(timeline.pop())]
        require(clip['name'] == name and notes and frames[0] == 0 and
                all(x < y for x, y in zip(frames, frames[1:])) and len(frames) == int(count)
                and math.isclose(frames[-1], float(span), abs_tol=TOLERANCE), 'Clip mismatch ' + name)
        require(math.isclose(total, float(start), abs_tol=TOLERANCE) and int(repeats) > 0, 'Start time ' + name)
        total += float(span) * int(repeats)
        keys += len(frames)
    require(keys == KEY_TIMES and math.isclose(total, FILM_SECONDS, abs_tol=TOLERANCE)
            and round(total * FILM_FPS) == FILM_FRAMES, 'Review film timing changed')
    print(f'Cheese rig matched {len(joints)} joints, {vertices} vertices, {len(clips)} clips, {keys} keys, {total:.1f}s')


if __name__ == '__main__':
    verify((ROOT / 'Assets/Models/Atelier/Cheese.glb').read_bytes(),
           (ROOT / 'docs/cheese-rig.md').read_text(encoding='utf-8'))
    film = ROOT / 'docs/renders/cheese-motion.mp4'
    verify_film(film.read_bytes())
