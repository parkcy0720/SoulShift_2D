"""Read-only checks for delivered Hunter art. Run after the Unity builder/capture."""
from pathlib import Path
import hashlib
import json
from PIL import Image, ImageStat

DOC = Path(__file__).resolve().parent
ROOT = DOC.parents[1]
ART = ROOT / 'Assets/_Project/Art/Map'
result = {'result': 'PASS', 'maps': {}}
for kind, expected in [('Lava', 386), ('Platform', 280)]:
    folder = ART / f'Hunter_Final_{kind}_v1'
    pngs = list(folder.rglob('*.png'))
    assert len(pngs) == expected, (kind, len(pngs))
    assert all(p.with_name(p.name + '.meta').exists() for p in pngs)
    result['maps'][kind] = {'pngs': len(pngs)}
    for suffix in ['UnityOverview', 'Unity640']:
        capture = DOC / 'Previews' / f'Hunter_{kind}_{suffix}.png'
        expected_size = (1792, 1008) if suffix == 'UnityOverview' else (640, 360)
        with Image.open(capture) as im:
            assert im.size == expected_size
            assert sum(ImageStat.Stat(im.convert('RGB')).stddev) > 10

with Image.open(ART / 'Hunter_Final_Lava_v1/Samples/HunterLava_RiftSample_548.png') as im:
    alpha = im.convert('RGBA').getchannel('A')
    coverage = alpha.histogram()[255] / (im.width * im.height)
    assert abs(coverage - .18) < .002, coverage
    result['lavaMoltenCoverage'] = coverage
with Image.open(ART / 'Hunter_Final_Lava_v1/Materials/HunterLava_Bank_128.png') as im:
    mean = ImageStat.Stat(im.convert('RGB')).mean
    assert min(mean) > 60, mean
    result['pebbleMaterialMeanRGB'] = mean

unity = json.loads((DOC / 'Reports/unity-validation.json').read_text(encoding='utf-8-sig'))
assert unity['result'] == 'PASS'
snapshot = DOC / 'Reports/preexisting-file-hashes.json'
if snapshot.exists():
    hashes = json.loads(snapshot.read_text(encoding='utf-8-sig'))
    assert all(hashlib.sha256((ROOT / path).read_bytes()).hexdigest() == digest for path, digest in hashes.items())
    result['preexistingModifiedFilesPreserved'] = len(hashes)
guids = DOC / 'Reports/first-build-guids.json'
if guids.exists():
    original = json.loads(guids.read_text(encoding='utf-8-sig'))
    # Original record keys are relative to the Map art folder.
    for path, guid in original.items():
        text = (ART / path.replace('\\', '/')).read_text(encoding='utf-8-sig')
        assert 'guid: ' + guid in text, path
    result['originalGuidsPreserved'] = len(original)
(DOC / 'Reports/revision-validation.json').write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
