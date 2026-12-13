from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from math import ceil
import json
here=Path(__file__).resolve().parent
root=here.parents[1]
glyphs=json.loads((root/'reports/StoryScene_Prototype_20261117/native/font.json').read_text(encoding='utf-8'))
font=ImageFont.truetype(str(root/'Assets/_Project/Art/UI/Fonts/Galmuri9.ttf'),10)
for ch in 'SKIP 스킵':
    width=max(1,ceil(font.getlength(ch)),font.getbbox(ch)[2])
    image=Image.new('1',(width,12),0)
    ImageDraw.Draw(image).text((0,-1),ch,font=font,fill=1)
    glyphs[ch]={'w':width,'h':12,'advance':width,'bits':''.join('1' if image.getpixel((x,y)) else '0' for y in range(12) for x in range(width))}
(here/'font.json').write_text(json.dumps(glyphs,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
