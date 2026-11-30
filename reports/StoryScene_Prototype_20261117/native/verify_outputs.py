from pathlib import Path
from PIL import Image
import json,zipfile,re

OUT=Path(__file__).resolve().parent.parent
html=(OUT/'StoryPreview.html').read_text(encoding='utf-8')
assert html.count('<canvas ')==1
assert re.search(r'width="320" height="180"',html)
assert '__ENGINE__' not in html and '__ASSETS__' not in html
assert 'radial-gradient' not in html and 'fillText(' not in html
assert 'ctx.scale(' not in html and 'ctx.rotate(' not in html
count=0
preview=OUT/'Preview_StoryEnding_Revised_320'
assert len(list(preview.glob('*motion.gif')))==16
assert len(list(preview.glob('*_320.png')))==16
for path in preview.glob('*motion.gif'):
    with Image.open(path) as image:
        assert image.size==(320,180)
        for n in range(image.n_frames):
            image.seek(n);image.load();count+=1
for path in preview.glob('*_320.png'):
    with Image.open(path) as image:assert image.size==(320,180)
data=json.loads((OUT/'StoryScenes.json').read_text(encoding='utf-8'))
assert len(data['scenes'])==16 and data['scenes'][-1]['id']=='soul_retribution'
assert len([c for c in data['scenes'] if c['chapter']=='엔딩'])==5
assert 'id="skip"' in html
palette={tuple(bytes.fromhex(c[1:])) for c in data['palette']}
for path in preview.glob('*_320.png'):
    with Image.open(path) as image:
        colors=set(image.convert('RGB').getdata())
        assert colors<=palette
before=OUT/'Preview_StoryComplete_320'
for index in range(1,12):
    old=next(before.glob(f'{index:02d}_*_320.png'))
    new=preview/old.name
    with Image.open(old) as a, Image.open(new) as b:assert a.convert('RGBA').tobytes()==b.convert('RGBA').tobytes()
with zipfile.ZipFile(OUT/'SoulShift_CompleteStory_320.zip') as archive:
    assert archive.testzip() is None
    assert archive.read('StoryPreview.html')==(OUT/'StoryPreview.html').read_bytes()
    files=len(archive.namelist())
with zipfile.ZipFile(OUT/'Ending_Revised_320.zip') as archive:assert archive.testzip() is None
print(json.dumps({'singleCanvas':[320,180],'scenes':16,'endingCuts':5,'gifFramesDecoded':count,'paletteOnly':True,'first11PixelsUnchanged':True,'zipFiles':files,'zipIntegrity':'PASS','zipHTMLMatchesCurrent':True,'browserLive':'NOT_RUN_FOR_REVISION'}))
