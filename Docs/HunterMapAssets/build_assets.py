"""Package image_gen source pixels for Unity; no hand-drawn replacement art.

Only fixed-grid slicing, alpha cleanup, nearest resampling, limited-palette
material conversion and mirrored connected-field extraction are performed.
Run from any directory using Python with Pillow.
"""
from pathlib import Path
import hashlib
import json
import uuid
from PIL import Image, ImageOps

DOC = Path(__file__).resolve().parent
ROOT = DOC.parents[1]
SOURCE = DOC / 'Source'
ART = ROOT / 'Assets/_Project/Art/Map'
PLATFORM = [
    ('tree_a', 160, 'bottom'), ('tree_b', 160, 'bottom'),
    ('crescent_arch', 128, 'bottom'), ('eye_shrine', 144, 'bottom'),
    ('stump', 48, 'bottom'), ('eye_stone', 40, 'bottom'),
    ('fern', 40, 'bottom'), ('rubble', 48, 'bottom'),
    ('leaves', 40, 'center'), ('paving_arc', 96, 'center'),
    ('root', 64, 'bottom'), ('column', 40, 'bottom'),
    ('plate_dormant', 40, 'center'), ('plate_active', 40, 'center'),
    ('track_three', 112, 'center'), ('moss', 40, 'center'),
]
LAVA = [
    ('furnace', 80, 'bottom'), ('cage', 96, 'bottom'),
    ('scythe_pillar', 48, 'bottom'), ('boundary_rock_a', 40, 'bottom'),
    ('boundary_rock_b', 40, 'bottom'), ('slag_boulder', 64, 'bottom'),
    ('slag_stone', 32, 'bottom'), ('chain', 48, 'center'),
    ('charred_stump', 48, 'bottom'), ('charred_log', 64, 'bottom'),
    ('dry_shrub', 40, 'bottom'), ('brazier', 48, 'bottom'),
    ('coal', 40, 'center'), ('slate_a', 64, 'center'),
    ('slate_b', 64, 'center'), ('roots', 56, 'bottom'),
]


def meta(path, folder=False):
    target = Path(str(path) + '.meta')
    if target.exists():
        return
    rel = path.relative_to(ROOT).as_posix()
    guid = uuid.uuid5(uuid.NAMESPACE_URL, 'soulshift-hunter-assets-v1/' + rel).hex
    text = 'fileFormatVersion: 2\nguid: ' + guid + '\n'
    if folder:
        text += 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n'
    elif path.suffix == '.png':
        text += ('TextureImporter:\n  externalObjects: {}\n  serializedVersion: 13\n'
                 '  textureType: 8\n  spriteMode: 1\n  spritePixelsToUnits: 32\n'
                 '  alignment: 9\n  spritePivot: {x: 0.5, y: 0.5}\n'
                 '  alphaIsTransparency: 1\n  mipmaps:\n    enableMipMap: 0\n'
                 '  textureSettings:\n    filterMode: 0\n    wrapU: 1\n    wrapV: 1\n'
                 '  nPOTScale: 0\n  maxTextureSize: 2048\n')
    else:
        text += 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n'
    target.write_text(text, encoding='utf-8')


def connected_field(source, target, label, logical_size, colors):
    material = Image.open(source).convert('RGB').resize((logical_size, logical_size), Image.Resampling.NEAREST)
    material = material.quantize(colors=colors, method=Image.Quantize.MEDIANCUT).convert('RGB')
    size = logical_size * 2
    field = Image.new('RGB', (size, size))
    field.paste(material, (0, 0))
    field.paste(ImageOps.mirror(material), (logical_size, 0))
    field.paste(ImageOps.flip(material), (0, logical_size))
    field.paste(ImageOps.flip(ImageOps.mirror(material)), (logical_size, logical_size))
    (SOURCE / (label + '_Field.png')).parent.mkdir(parents=True, exist_ok=True)
    field.save(SOURCE / (label + '_Field.png'))
    target.mkdir(parents=True, exist_ok=True)
    n = size // 32
    for y in range(n):
        for x in range(n):
            field.crop((x * 32, y * 32, x * 32 + 32, y * 32 + 32)).save(target / f'{label}_{y:02d}_{x:02d}.png')
    # Verify exported tiles reconstruct the source field exactly, and wrap edges agree.
    rebuilt = Image.new('RGB', field.size)
    for y in range(n):
        for x in range(n):
            with Image.open(target / f'{label}_{y:02d}_{x:02d}.png') as tile:
                assert tile.size == (32, 32)
                rebuilt.paste(tile, (x * 32, y * 32))
    assert rebuilt.tobytes() == field.tobytes()
    assert field.crop((0, 0, 1, size)).tobytes() == field.crop((size - 1, 0, size, size)).tobytes()
    assert field.crop((0, 0, size, 1)).tobytes() == field.crop((0, size - 1, size, size)).tobytes()
    return {'tile_count': n * n, 'grid': [n, n], 'reconstruction_exact': True, 'wrap_edges_exact': True, 'palette_count': len(field.getcolors(size * size))}


def props(source, out, prefix, specs):
    atlas = Image.open(source).convert('RGBA')
    out.mkdir(parents=True, exist_ok=True)
    result = []
    for i, (name, width, pivot) in enumerate(specs):
        x, y = i % 4, i // 4
        cell = atlas.crop((x * atlas.width // 4, y * atlas.height // 4,
                           (x + 1) * atlas.width // 4, (y + 1) * atlas.height // 4))
        alpha = cell.getchannel('A').point(lambda a: 255 if a >= 160 else 0)
        box = alpha.getbbox()
        if box is None:
            raise ValueError('Empty prop: ' + name)
        # Tight source art bounds; binary silhouette, no opaque matte/background.
        cell.putalpha(alpha)
        cell = cell.crop(box)
        height = max(1, round(cell.height * width / cell.width))
        cell = cell.resize((width, height), Image.Resampling.NEAREST)
        path = out / (prefix + '_' + name + '.png')
        cell.save(path)
        assert cell.getchannel('A').getextrema() == (0, 255)
        result.append({'name': name, 'path': path.relative_to(ROOT).as_posix(), 'pixels': [width, height], 'pivot': pivot, 'source_cell': i})
    return result


def fx(out):
    atlas = Image.open(SOURCE / 'Platform_FX_Source.png').convert('RGBA')
    out.mkdir(parents=True, exist_ok=True)
    result = []
    for row, name in enumerate(['halo', 'wisp']):
        cells = [atlas.crop((i * atlas.width // 4, row * atlas.height // 2,
                             (i + 1) * atlas.width // 4, (row + 1) * atlas.height // 2)) for i in range(4)]
        # Use one common crop per sequence. Independent tight crops would make animation jump.
        boxes = [c.getchannel('A').point(lambda a: 255 if a >= 12 else 0).getbbox() for c in cells]
        if any(b is None for b in boxes):
            raise ValueError('Empty FX frame')
        union = (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))
        scale = min(60 / (union[2] - union[0]), 60 / (union[3] - union[1]))
        w, h = round((union[2] - union[0]) * scale), round((union[3] - union[1]) * scale)
        for i, cell in enumerate(cells):
            sprite = cell.crop(union).resize((w, h), Image.Resampling.NEAREST)
            canvas = Image.new('RGBA', (64, 64))
            canvas.paste(sprite, ((64 - w) // 2, (64 - h) // 2))
            # Preserve meaningful soft alpha; discard imperceptible <8/255 source fringe noise.
            pixels = [(0, 0, 0, 0) if a < 8 else (r, g, b, a) for r, g, b, a in canvas.get_flattened_data()]
            canvas.putdata(pixels)
            path = out / f'HunterPlatform_{name}_{i:02d}.png'
            canvas.save(path)
            result.append({'name': name, 'frame': i, 'path': path.relative_to(ROOT).as_posix(), 'pixels': [64, 64], 'pivot': 'center' if row == 0 else 'bottom', 'alpha': 'source soft alpha preserved', 'shared_crop': list(union)})
    return result


def build():
    manifest = {'ppu': 32, 'filter': 'Point', 'tool': 'built-in image_gen', 'maps': []}
    for kind, specs in [('Lava', LAVA), ('Platform', PLATFORM)]:
        out = ART / ('Hunter_Final_' + kind + '_v1')
        prefix = 'Hunter' + kind
        record = {'kind': kind, 'root': out.relative_to(ROOT).as_posix()}
        record['props'] = props(SOURCE / (kind + '_Atlas_Source.png'), out / 'Sprites', prefix, specs)
        record['ground'] = connected_field(SOURCE / (kind + '_Ground_Source.png'), out / 'Ground', prefix + '_Ground', 256, 32)
        if kind == 'Lava':
            (out / 'Materials').mkdir(parents=True, exist_ok=True)
            record['molten'] = connected_field(SOURCE / 'Lava_Molten_Source.png', out / 'Molten', prefix + '_Molten', 128, 16)
            for name, colors in [('Molten', 16), ('Bank', 16)]:
                image = Image.open(SOURCE / ('Lava_' + name + '_Source.png')).convert('RGB').resize((128, 128), Image.Resampling.NEAREST)
                image = image.quantize(colors=colors, method=Image.Quantize.MEDIANCUT).convert('RGB')
                image.save(out / 'Materials' / ('HunterLava_' + name + '_128.png'))
        else:
            record['fx'] = fx(out / 'FX')
        for folder in [out] + sorted(p for p in out.rglob('*') if p.is_dir()):
            meta(folder, True)
        for path in sorted(out.rglob('*.png')):
            meta(path)
        record['exported_png_count'] = len(list(out.rglob('*.png')))
        manifest['maps'].append(record)
    for name in ['HunterMapArt.cs', 'Editor/HunterMapAssetBuilder.cs']:
        path = ROOT / 'Assets/_Project/Scripts/Core/HunterMapAssets' / name
        if path.exists():
            meta(path)
    script_root = ROOT / 'Assets/_Project/Scripts/Core/HunterMapAssets'
    if script_root.exists():
        for folder in [script_root] + [p for p in script_root.rglob('*') if p.is_dir()]:
            meta(folder, True)
    (DOC / 'asset-manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({r['kind']: r['exported_png_count'] for r in manifest['maps']}))


if __name__ == '__main__':
    build()
