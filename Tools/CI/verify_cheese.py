"""Match the review tables to the actual GLB, without third-party Python packages."""
from collections import Counter
import json
import math
import re
import struct

from verify_project import ROOT, require


def verify(data, text):
    magic, version, length, size, kind = struct.unpack_from('<4sIII4s', data)
    require((magic, version, length, kind) == (b'glTF', 2, len(data), b'JSON'), 'Cheese GLB not hydrated')
    glb = json.loads(data[20:20 + size])
    binary = memoryview(data)[28 + size:]

    def read(index):
        a = glb['accessors'][index]
        view = glb['bufferViews'][a['bufferView']]
        offset = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        item = struct.Struct('<' + {'SCALAR': '1', 'VEC4': '4'}[a['type']] +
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
    require(len(indices) == len(joints) == 27, 'Expected 27 documented joints')
    coverage = Counter()
    vertices = 0
    for mesh in glb['meshes']:
        for part in mesh['primitives']:
            attrs = part['attributes']
            ids = read(attrs['JOINTS_0'])
            weights = read(attrs['WEIGHTS_0'])
            require(len(ids) == len(weights) == glb['accessors'][attrs['POSITION']]['count'], mesh['name'])
            vertices += len(ids)
            for bones, amounts in zip(ids, weights):
                require(max(bones) < len(indices) and min(amounts) >= 0 and
                        abs(sum(amounts) - 1) < 1e-6, 'Bad skin weights')
                coverage.update({i for i, w in zip(bones, amounts) if w > 1e-5})
    require(vertices == 18667, 'Check vertex count in cheese-rig.md')
    for i, node in enumerate(indices):
        expected = [str(i), nodes[node]['name'], parents[node], str(coverage[i])]
        require(coverage[i] and joints[i][:4] == expected and joints[i][4], 'Joint table mismatch ' + str(i))

    require(len(glb['animations']) == len(clips) == 8, 'Expected 8 documented clips')
    total = 0
    keys = 0
    for clip, (start, name, span, count, repeats, notes) in zip(glb['animations'], clips):
        timeline = {sampler['input'] for sampler in clip['samplers']}
        require(len(timeline) == 1, 'Check shared timestamps for ' + name)
        frames = [value for value, in read(timeline.pop())]
        require(clip['name'] == name and notes and frames[0] == 0 and
                all(x < y for x, y in zip(frames, frames[1:])) and len(frames) == int(count)
                and math.isclose(frames[-1], float(span), abs_tol=1e-6), 'Clip mismatch ' + name)
        require(math.isclose(total, float(start), abs_tol=1e-6) and int(repeats) > 0, 'Start time ' + name)
        total += float(span) * int(repeats)
        keys += len(frames)
    require(keys == 290 and round(total * 30) == 966, 'Review film timing changed')
    print(f'Cheese rig matched {len(joints)} joints, {vertices} vertices, {len(clips)} clips, {keys} keys, {total:.1f}s')


if __name__ == '__main__':
    verify((ROOT / 'Assets/Models/Atelier/Cheese.glb').read_bytes(),
           (ROOT / 'docs/cheese-rig.md').read_text(encoding='utf-8'))
    film = ROOT / 'docs/renders/cheese-motion.mp4'
    with film.open('rb') as stream:
        require(stream.read(8)[4:] == b'ftyp', 'MP4 missing or not hydrated')
