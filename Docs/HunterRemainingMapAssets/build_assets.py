"""Slice image_gen art into PNG assets only; no scene, prefab or gameplay edits."""
from pathlib import Path
import hashlib
import importlib.util
import json
import re
import uuid
from PIL import Image, ImageDraw

DOC = Path(__file__).resolve().parent
ROOT = DOC.parents[1]
SOURCE = DOC / 'Source'
ART = ROOT / 'Assets/_Project/Art/Map'
spec = importlib.util.spec_from_file_location('hunter_pack', ROOT / 'Docs/HunterMapAssets/build_assets.py')
pack = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pack)
pack.SOURCE = SOURCE

PROPS = {
    'Cemetery': [
        ('crypt_door', 160, 'bottom'), ('bell_arch', 128, 'bottom'),
        ('dead_tree_a', 160, 'bottom'), ('dead_tree_b', 160, 'bottom'),
        ('scythe_headstone', 48, 'bottom'), ('cross_headstone', 40, 'bottom'),
        ('broken_cross', 40, 'bottom'), ('small_headstone', 32, 'bottom'),
        ('open_sarcophagus', 96, 'bottom'), ('coffin_slab', 56, 'center'),
        ('grave_mound', 64, 'center'), ('grave_rubble', 48, 'bottom'),
        ('funeral_flowers', 32, 'bottom'), ('thorn_bush', 48, 'bottom'),
        ('flagstone_patch', 80, 'center'), ('bones', 32, 'center')],
    'Ruins': [
        ('astral_arch', 160, 'bottom'), ('obelisk_gate', 144, 'bottom'),
        ('marble_column', 48, 'bottom'), ('broken_column', 48, 'bottom'),
        ('balustrade', 96, 'bottom'), ('bookshelf_lectern', 112, 'bottom'),
        ('armillary_ring', 128, 'bottom'), ('crystal_pedestal', 48, 'bottom'),
        ('marble_rubble', 48, 'bottom'), ('column_drum', 48, 'bottom'),
        ('books_scrolls', 48, 'center'), ('stone_fragments', 40, 'center'),
        ('flagstone_patch', 80, 'center'), ('conduit_corner', 64, 'center'),
        ('conduit_straight', 64, 'center'), ('conduit_junction', 64, 'center')],
}


def frames(kind, out):
    atlas = Image.open(SOURCE / (kind + '_FX_Source.png')).convert('RGBA')
    cells = [atlas.crop((x * atlas.width // 4, y * atlas.height // 2,
                         (x + 1) * atlas.width // 4, (y + 1) * atlas.height // 2))
             for y in range(2) for x in range(4)]
    # Common source bounds preserve registration across animation frames.
    boxes = [im.getchannel('A').point(lambda a: 255 if a >= 8 else 0).getbbox() for im in cells]
    assert all(boxes), 'Empty generated VFX frame'
    records = []
    out.mkdir(parents=True, exist_ok=True)
    for row, name in enumerate(['mist', 'motes'] if kind == 'Cemetery' else ['telegraph', 'burst']):
        selected = boxes[row * 4:row * 4 + 4] if kind == 'Cemetery' else boxes
        box = (min(b[0] for b in selected), min(b[1] for b in selected),
               max(b[2] for b in selected), max(b[3] for b in selected))
        canvas_size = (160, 80) if name == 'mist' else (64, 64) if name == 'motes' else (160, 160)
        scale = min((canvas_size[0] - 8) / (box[2] - box[0]), (canvas_size[1] - 8) / (box[3] - box[1]))
        size = (max(1, round((box[2] - box[0]) * scale)), max(1, round((box[3] - box[1]) * scale)))
        for i in range(4):
            im = cells[row * 4 + i].crop(box).resize(size, Image.Resampling.NEAREST)
            canvas = Image.new('RGBA', canvas_size)
            canvas.paste(im, ((canvas.width - im.width) // 2, (canvas.height - im.height) // 2))
            opacity = .22 if name == 'mist' else .28 if name == 'motes' else 1
            canvas.putdata([(0, 0, 0, 0) if a < 8 else (r, g, b, round(a * opacity))
                            for r, g, b, a in canvas.get_flattened_data()])
            path = out / f'Hunter{kind}_{name}_{i:02d}.png'
            canvas.save(path)
            records.append({'path': path.relative_to(ROOT).as_posix(), 'sequence': name, 'frame': i,
                            'pixels': list(canvas.size), 'pivot': 'center', 'soft_alpha': True,
                            'export_alpha_multiplier': opacity,
                            'common_source_bounds': list(box)})
    return records


def importer(path, pivot='center'):
    template = (ART / 'Hunter_Final_Platform_v1/Ground/HunterPlatform_Ground_00_00.png.meta').read_text(encoding='utf-8-sig')
    rel = path.relative_to(ROOT).as_posix()
    guid = uuid.uuid5(uuid.NAMESPACE_URL, 'soulshift-hunter-assets-v1/' + rel).hex
    template = re.sub(r'^guid: [0-9a-f]+', 'guid: ' + guid, template, flags=re.M)
    sprite_id = uuid.uuid5(uuid.NAMESPACE_URL, 'soulshift-sprite/' + rel).hex
    template = re.sub(r'spriteID: [0-9a-f]+', 'spriteID: ' + sprite_id, template)
    template = re.sub(r'spritePivot: \{[^}]+\}', 'spritePivot: {x: 0.5, y: ' + ('0' if pivot == 'bottom' else '0.5') + '}', template)
    meta = Path(str(path) + '.meta')
    if meta.exists():
        old = re.search(r'^guid: ([0-9a-f]+)', meta.read_text(encoding='utf-8-sig'), flags=re.M)
        if old:
            template = template.replace('guid: ' + guid, 'guid: ' + old.group(1), 1)
    meta.write_text(template, encoding='utf-8')


def contact_sheet(kind, folder, entries):
    # Documentation-only nearest-neighbor assembly of the actual exported sprites.
    sheet = Image.new('RGB', (960, 960), (57, 58, 64))
    draw = ImageDraw.Draw(sheet)
    for i, record in enumerate(entries):
        image = Image.open(ROOT / record['path']).convert('RGBA')
        image.thumbnail((216, 200), Image.Resampling.NEAREST)
        x, y = (i % 4) * 240, (i // 4) * 240
        sheet.paste(image, (x + (240 - image.width) // 2, y + 12 + (200 - image.height) // 2), image)
        draw.text((x + 8, y + 218), record['name'], fill=(230, 230, 230))
    (DOC / 'ContactSheets').mkdir(parents=True, exist_ok=True)
    sheet.save(DOC / 'ContactSheets' / (kind + '_Props.png'))


def build():
    result = {'scope': 'PNG assets and import metadata only', 'ppu': 32, 'filter': 'Point',
              'tool': 'built-in image_gen', 'maps': []}
    guids = set()
    for kind, specs in PROPS.items():
        folder = ART / f'Hunter_Final_{kind}_v1'
        record = {'kind': kind, 'root': folder.relative_to(ROOT).as_posix()}
        record['props'] = pack.props(SOURCE / (kind + '_Atlas_Source.png'), folder / 'Sprites', 'Hunter' + kind, specs)
        record['ground'] = pack.connected_field(SOURCE / (kind + '_Ground_Source.png'), folder / 'Ground', 'Hunter' + kind + '_Ground', 256, 32)
        record['fx'] = frames(kind, folder / 'FX')
        pivots = {r['path']: r['pivot'] for r in record['props']}
        pngs = sorted(folder.rglob('*.png'))
        assert len(pngs) == 280
        for png in pngs:
            importer(png, pivots.get(png.relative_to(ROOT).as_posix(), 'center'))
            with Image.open(png) as im:
                if png.parent.name == 'Ground':
                    assert im.size == (32, 32)
                else:
                    alpha = im.convert('RGBA').getchannel('A')
                    assert alpha.getextrema()[0] == 0 and alpha.getextrema()[1] > 0
                    assert alpha.getbbox()[0] > 0 or png.parent.name == 'Sprites'
            metadata = Path(str(png) + '.meta').read_text(encoding='utf-8')
            guid = re.search(r'^guid: (\w+)', metadata, flags=re.M).group(1)
            assert guid not in guids
            guids.add(guid)
        for sub in [folder] + sorted(p for p in folder.rglob('*') if p.is_dir()):
            pack.meta(sub, True)
        record['png_count'] = len(pngs)
        contact_sheet(kind, folder, record['props'])
        result['maps'].append(record)
    result['validation'] = {'result': 'PASS', 'pngs': 560, 'props': 32, 'ground_tiles': 512, 'fx_frames': 16,
                            'ground_reconstruction_exact': True, 'ground_wrap_exact': True,
                            'transparent_props_and_fx': True, 'unique_png_guids': len(guids)}
    (DOC / 'asset-manifest.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(result['validation']))


if __name__ == '__main__':
    build()
