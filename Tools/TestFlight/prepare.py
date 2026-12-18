#!/usr/bin/env python3
"""Prepare the approved Unity export for a device archive. No signing inputs here."""
from datetime import datetime, timezone
from pathlib import Path
import hashlib
import json
import plistlib
import shutil
import struct
import sys
import zipfile

BUNDLE = 'com.studioashbell.cheesecatbakery'
ZIP_SHA = '7861f1d9f51f32b63b6a9b1e5cdac32db0f6f355cf41c7ee5836286dc23645d5'
ICON_SHA = 'f3409fd7e1cbe69febd054376b303d52c6a30e5ba8b2d137c49ca2d43433c4c1'


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def prepare(artifact, output):
    require(hashlib.sha256(artifact.read_bytes()).hexdigest() == ZIP_SHA, 'Xcode ZIP differs from CI 39')
    with zipfile.ZipFile(artifact) as z:
        require(all(x.filename.startswith('CheeseCatBakery/') and '..' not in Path(x.filename).parts
                    and x.external_attr >> 28 != 10 for x in z.infolist()), 'Unexpected archive path')
        z.extractall(output)
    project = output / 'CheeseCatBakery'
    pbx = (project / 'Unity-iPhone.xcodeproj/project.pbxproj').read_text()
    require('PRODUCT_BUNDLE_IDENTIFIER = ' + BUNDLE + ';' in pbx, 'Wrong app ID')
    plist = project / 'Info.plist'
    data = plistlib.loads(plist.read_bytes())
    require(data['CFBundleShortVersionString'] == '0.1.0', 'Unexpected marketing version')
    require(data['CFBundleIdentifier'] == '${PRODUCT_BUNDLE_IDENTIFIER}', 'Unexpected identifier override')
    # The Unity export uses build 0. Use the existing UTC build-number convention.
    data['CFBundleVersion'] = datetime.now(timezone.utc).strftime('%Y%m%d%H%M')
    # This offline slice retains the existing bakery iOS app's encryption setting.
    require(data.get('ITSAppUsesNonExemptEncryption', False) is False, 'Encryption declaration changed')
    data['ITSAppUsesNonExemptEncryption'] = False
    plist.write_bytes(plistlib.dumps(data))
    (output/'build-number').write_text(data['CFBundleVersion']+'\n')

    # Xcode generates device variants from the original opaque, single-size iOS art.
    icon = Path(__file__).with_name('AppIcon-1024.png')
    raw = icon.read_bytes()
    require(hashlib.sha256(raw).hexdigest() == ICON_SHA and
            struct.unpack('>IIBB', raw[16:26]) == (1024, 1024, 8, 2), 'Check the original RGB icon')
    slot = project / 'Unity-iPhone/Images.xcassets/AppIcon.appiconset'
    existing = json.loads((slot/'Contents.json').read_text())['images']
    for item in existing:
        path = slot/item['filename']
        require(path.parent == slot and path.suffix == '.png', 'Unexpected icon name')
        path.unlink()
    shutil.copyfile(icon, slot/icon.name)
    desc = {'images': [{'filename': icon.name, 'idiom': 'universal', 'platform': 'ios', 'size': '1024x1024'}],
            'info': {'version': 1, 'author': 'xcode'}}
    (slot/'Contents.json').write_text(json.dumps(desc, indent=2)+'\n')
    for host, arch in [('arm64','arm64'), ('x86_64','x64')]:
        root = project / 'Il2CppOutputProject/IL2CPP/build' / ('deploy_'+host)
        for path in (root/'il2cpp', root/'bee_backend'/('mac-'+arch)/'bee_backend'):
            path.chmod(0o755)
    print('Prepared', BUNDLE, data['CFBundleShortVersionString'], data['CFBundleVersion'])


if __name__ == '__main__':
    prepare(Path(sys.argv[1]), Path(sys.argv[2]))
