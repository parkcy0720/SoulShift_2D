"""Split generated source art; nearest-neighbor scale only, no replacement drawing.

Run with the bundled Python/Pillow runtime from the repository root.
"""
from pathlib import Path
from PIL import Image, ImageOps
import json
import shutil

ROOT = Path(__file__).resolve().parents[2]
DOC = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/_Project/Art/Map/Inspector_Observation_v1'
SOURCE = DOC / 'Source'
SPECS = [
    ('tree_a', 160), ('tree_b', 160), ('crescent_arch', 128), ('eye_shrine', 144),
    ('stump', 48), ('eye_stone', 40), ('fern', 40), ('rubble', 48),
    ('leaves', 40), ('paving_arc', 96), ('root', 64), ('column', 40),
    ('plate_dormant', 40), ('plate_active', 40), ('track_three', 112), ('moss', 40),
]


def build():
    atlas = Image.open(SOURCE / 'Inspector_Atlas_Source.png').convert('RGBA')
    props = OUT / 'Sprites'
    ground = OUT / 'Ground'
    props.mkdir(parents=True, exist_ok=True)
    ground.mkdir(parents=True, exist_ok=True)
    manifest = []
    for index, (name, width) in enumerate(SPECS):
        col, row = index % 4, index // 4
        cell = atlas.crop((col * atlas.width // 4, row * atlas.height // 4,
                           (col + 1) * atlas.width // 4, (row + 1) * atlas.height // 4))
        alpha = cell.getchannel('A').point(lambda a: 255 if a >= 160 else 0)
        cell.putalpha(alpha)
        box = alpha.getbbox()
        if box is None:
            raise ValueError(f'Empty atlas cell {index}: {name}')
        cell = cell.crop(box)
        height = max(1, round(cell.height * width / cell.width))
        cell = cell.resize((width, height), Image.Resampling.NEAREST)
        path = props / f'Inspector_{name}.png'
        cell.save(path)
        manifest.append({'name': name, 'size': [width, height], 'source_cell': index,
                         'pivot': 'bottom' if index < 8 or index in (10, 11) else 'center'})
    # A mirrored 2x2 field joins exact edge pixels without repainting the source.
    material = Image.open(SOURCE / 'Inspector_Ground_Source.png').convert('RGB')
    material = material.resize((256, 256), Image.Resampling.NEAREST)
    material = material.quantize(colors=28, method=Image.Quantize.MEDIANCUT).convert('RGB')
    field = Image.new('RGB', (512, 512))
    field.paste(material, (0, 0))
    field.paste(ImageOps.mirror(material), (256, 0))
    field.paste(ImageOps.flip(material), (0, 256))
    field.paste(ImageOps.flip(ImageOps.mirror(material)), (256, 256))
    field.save(SOURCE / 'Inspector_Ground_Field512.png')
    for y in range(16):
        for x in range(16):
            field.crop((x * 32, y * 32, x * 32 + 32, y * 32 + 32)).save(
                ground / f'Inspector_ground_{y:02d}_{x:02d}.png')
    (DOC / 'asset-manifest.json').write_text(json.dumps({
        'ppu': 32, 'filter': 'Point', 'source': 'built-in image_gen',
        'ground_grid': [16, 16], 'ground_tile': [32, 32], 'sprites': manifest,
        'processing': 'fixed 4x4 split, hard alpha threshold 160, nearest resize, 28-color ground quantization, mirrored field, contiguous tile extraction'
    }, ensure_ascii=False, indent=2), encoding='utf-8')
    print(f'Exported {len(manifest)} sprites and 256 connected ground tiles to {OUT}')


if __name__ == '__main__':
    build()
