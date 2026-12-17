"""Check the pinned snapshot, Unity references and LFS pointers without an Editor."""
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import re
import struct
import verify_identity
import sys

ROOT = Path(__file__).resolve().parents[2]
ENGINE = '2022.3.62f1'
REVISION = '4af31df58517'
ROLES = {'image': 811, 'image-data': 9, 'model': 331, 'model-data': 2,
         'web-variant': 633, 'docs-reference': 895, 'art-source': 241,
         'visual-reference': 31, 'font-extra': 2}
IN_PROJECT = {'image', 'image-data', 'model', 'model-data', 'font-extra'}


def require(ok, context):
    if not ok:
        raise ValueError(str(context))


def verify_model(content, row, allow_pointer):
    if content.startswith(b'version https://git-lfs.github.com/spec/v1'):
        expected = ('version https://git-lfs.github.com/spec/v1\noid sha256:' +
                    row['sha256'] + '\nsize ' + row['bytes'] + '\n')
        require(allow_pointer and content == expected.encode(), row['target'] + ': invalid/unresolved LFS')
        return False
    magic, version, length, size, kind = struct.unpack_from('<4sIII4s', content)
    require((magic, version, length, kind) == (b'glTF', 2, len(content), b'JSON'), row['source'])
    require(len(content) == int(row['bytes']), row['source'])
    gltf = json.loads(content[20:20 + size])
    require(gltf.get('meshes') and gltf.get('scenes'), row['source'])
    for asset in gltf.get('buffers', []) + gltf.get('images', []):
        require('uri' not in asset or asset['uri'].startswith('data:'), 'External URI in ' + row['source'])
    require(not set(gltf.get('extensionsRequired', [])) &
            {'EXT_meshopt_compression', 'EXT_texture_webp'}, row['source'])
    return True


def verify_inventory(allow_pointer):
    manifest = ROOT / 'manifest'
    sources = [line for line in (manifest / 'files.txt').read_text(encoding='utf-8').splitlines()
               if line and not line.startswith('#')]
    with (manifest / 'migration.tsv').open(encoding='utf-8', newline='') as stream:
        rows = list(csv.DictReader(stream, delimiter='\t'))
    require(len(sources) == len(set(sources)) == 2953, 'Original source inventory changed')
    require([r['source'] for r in rows] == sources + ['www/assets/fonts/Jua-Regular.ttf',
                                                        'www/assets/fonts/OFL.txt'], 'Source list mismatch')
    require(sum(int(r['bytes']) for r in rows[:-2]) == 722872148, 'Unexpected original inventory size')
    require(Counter(r['role'] for r in rows) == ROLES, 'Migration role counts changed')
    targets, pointers = set(), 0
    for row in rows:
        require(re.fullmatch('[0-9a-f]{40}', row['git_blob']), row['source'])
        rel = row['target']
        if row['role'] not in IN_PROJECT:
            require(not rel, 'Reference-only asset entered the project')
            continue
        require(rel.startswith(('Assets/Art/Interface/', 'Assets/Models/', 'Assets/Fonts/')) and
                '..' not in Path(rel).parts, row['source'])
        require(rel.casefold() not in targets, 'Duplicate target ' + rel)
        targets.add(rel.casefold())
        content = (ROOT / rel).read_bytes()
        if row['role'] == 'model' and not verify_model(content, row, allow_pointer):
            pointers += 1
            continue
        require(hashlib.sha256(content).hexdigest() == row['sha256'], 'Content differs ' + rel)
        if row['role'] == 'image':
            require(content.startswith(b'\x89PNG\r\n\x1a\n'), rel)
            require(struct.unpack_from('>II', content, 16) == (int(row['width']), int(row['height'])), rel)
        elif row['role'].endswith('-data'):
            json.loads(content)
    require(len(targets) == 1155, 'Migration incomplete')
    print('Source paths', len(sources), 'Unity files', len(targets), 'LFS pointers', pointers)


def verify_metadata():
    by_guid = {}
    for path in (ROOT / 'Assets').rglob('*'):
        if path.name.startswith('.'):
            continue
        if path.suffix == '.meta':
            require(path.with_suffix('').exists(), 'Orphan ' + str(path))
            continue
        meta = Path(str(path) + '.meta').read_text(encoding='utf-8')
        found = re.search(r'^guid: ([0-9a-f]{32})$', meta, re.M)
        require(found and found[1] not in by_guid, 'Invalid or reused GUID ' + str(path))
        by_guid[found[1]] = path.relative_to(ROOT).as_posix()
    build = (ROOT / 'ProjectSettings/EditorBuildSettings.asset').read_text(encoding='utf-8')
    scenes = re.findall(r'- enabled: 1\s+path: ([^\n]+)\s+guid: (\w+)', build)
    require(scenes and scenes[0][0] == 'Assets/Scenes/Main.unity', 'Entry scene')
    for scene, guid in scenes:
        require(by_guid.get(guid) == scene, 'Build settings GUID mismatch')
        contents = (ROOT / scene).read_text(encoding='utf-8')
        for ref in re.findall(r'guid: ([a-f0-9]{32})', contents):
            require(ref in by_guid, 'Unresolved scene GUID ' + ref)
    print('Unique GUIDs', len(by_guid), 'enabled scenes', len(scenes))


def main():
    verify_identity.project(ROOT)
    version = (ROOT / 'ProjectSettings/ProjectVersion.txt').read_text(encoding='utf-8').splitlines()
    require(version == ['m_EditorVersion: ' + ENGINE,
                        f'm_EditorVersionWithRevision: {ENGINE} ({REVISION})'], 'Editor revision')
    deps = json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies']
    require(deps['com.unity.cloud.gltfast'] == '6.18.0' and deps['com.unity.test-framework'], 'Dependencies')
    verify_inventory('--allow-lfs-pointers' in sys.argv)
    verify_metadata()


if __name__ == '__main__':
    main()
