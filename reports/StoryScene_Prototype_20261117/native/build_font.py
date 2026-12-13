from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from math import ceil
import json, subprocess

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
NODE='C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/bin/node.exe'
raw=subprocess.check_output([NODE,'-e',"console.log(JSON.stringify(require('./engine.js').SCENES))"],cwd=HERE)
scenes=json.loads(raw.decode('utf-8'))
characters=set(' ?/0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.-…')
for scene in scenes:
    characters.update(scene['label'])
    characters.update(scene['title'])
    for speaker,line in scene['lines']:
        characters.update(speaker);characters.update(line)
font=ImageFont.truetype(str(ROOT/'Assets/_Project/Art/UI/Fonts/Galmuri9.ttf'),10)
glyphs={}
for character in sorted(characters):
    width=max(1,ceil(font.getlength(character)),font.getbbox(character)[2])
    glyph=Image.new('1',(width,12),0)
    draw=ImageDraw.Draw(glyph)
    draw.text((0,-1),character,font=font,fill=1,stroke_width=0)
    glyphs[character]={'w':width,'h':12,'advance':width,'bits':''.join('1' if glyph.getpixel((x,y)) else '0' for y in range(12) for x in range(width))}
(HERE/'font.json').write_text(json.dumps(glyphs,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
print(json.dumps({'glyphs':len(glyphs),'font':'Galmuri9','size':10,'alpha':'binary bitmap; no antialias'}))
