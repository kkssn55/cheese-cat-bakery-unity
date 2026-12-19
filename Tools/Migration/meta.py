"""Create *missing* .meta files only. Never replace GUIDs edited by Unity."""
from hashlib import sha256
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GLTFAST = '715df9372183c47e389bb6e19fbc3b52'  # glTFast 6.18.0/Editor/Scripts/GltfImporter.cs.meta


def guid(path):
    return sha256(('CheeseCatBakery/' + path.as_posix()).encode()).hexdigest()[:32]


def metadata(path):
    key = guid(path.relative_to(ROOT))
    head = 'fileFormatVersion: 2\nguid: ' + key + '\n'
    extra = ''
    if path.is_dir():
        head += 'folderAsset: yes\n'
        importer = 'DefaultImporter'
    elif path.suffix == '.png':
        importer = 'TextureImporter'
        extra = '''  internalIDToNameTable: []
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 1
  spriteMeshType: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 65
    overridden: 0
'''
    elif path.suffix == '.jpg':
        # Model paints (Assets/Art/Town): repeated, with mip levels, compressed per platform.
        importer = 'TextureImporter'
        extra = '''  internalIDToNameTable: []
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  spriteMode: 0
  alphaUsage: 0
  alphaIsTransparency: 0
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    overridden: 0
'''
    elif path.suffix == '.ttf':
        importer = 'TrueTypeFontImporter'
        extra = '''  serializedVersion: 4
  fontSize: 24
  characterSpacing: 0
  characterPadding: 1
  includeFontData: 1
  fontNames:
  - Jua
  fallbackFontReferences: []
  characterSet: 1
  fontRenderingMode: 0
  ascentCalculationMode: 1
'''
    elif path.suffix == '.glb':
        importer = 'ScriptedImporter'
        extra = '  internalIDToNameTable: []\n  serializedVersion: 2\n'
        extra += '  script: {fileID: 11500000, guid: ' + GLTFAST + ', type: 3}\n'
    elif path.suffix == '.mm':
        # Native code under Assets/Plugins/iOS: built into the iOS player only.
        importer = 'PluginImporter'
        extra = '''  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any: 
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  - first:
      iPhone: iOS
    second:
      enabled: 1
      settings:
        AddToEmbeddedBinaries: false
'''
    elif path.suffix == '.cs':
        importer = 'MonoImporter'
        extra = '  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n'
    else:
        importer = {'.json': 'TextScriptImporter', '.txt': 'TextScriptImporter', '.bytes': 'TextScriptImporter',
                    '.shader': 'ShaderImporter', '.asmdef': 'AssemblyDefinitionImporter',
                    '.unity': 'DefaultImporter'}[path.suffix]
    return (head + importer + ':\n  externalObjects: {}\n' + extra +
            '  userData:\n  assetBundleName:\n  assetBundleVariant:\n')


if __name__ == '__main__':
    count = 0
    for item in sorted((ROOT / 'Assets').rglob('*')):
        dest = Path(str(item) + '.meta')
        if item.suffix == '.meta' or dest.exists() or item.name.startswith('.'):
            continue
        if item.is_dir() and not any(f.is_file() for f in item.rglob('*')):
            continue
        dest.write_text(metadata(item), encoding='utf-8', newline='\n')
        count += 1
    print('New .meta files', count)
