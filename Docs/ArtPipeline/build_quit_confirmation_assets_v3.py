"""종료 확인 창: 기존 SoulUI 팔레트, 320x180 미리보기와 분리 PNG."""
from pathlib import Path
import hashlib
import json
import zipfile
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Project/Resources/UI/QuitConfirmation'
REPORT = ROOT / 'reports/QuitConfirmation_v3'
FONT = ROOT / 'Assets/_Project/Art/UI/Fonts/Galmuri9.ttf'
ART = ROOT / 'Assets/_Project/Art/UI/GameScreens'
OUT.mkdir(parents=True, exist_ok=True)
REPORT.mkdir(parents=True, exist_ok=True)
INK = '#04070d'
METAL = '#344654'
LIGHT = '#718b96'
CYAN = '#86edee'
TEAL = '#207786'
AMBER = '#e4b079'


def polygon(w, h, inset=0, cut=4):
    l=t=inset
    r,b=w-1-inset,h-1-inset
    return [(l+cut,t),(r-cut,t),(r,t+cut),(r,b-cut),
            (r-cut,b),(l+cut,b),(l,b-cut),(l,t+cut)]


def panel(size):
    w,h=size
    im=Image.new('RGBA', size)
    d=ImageDraw.Draw(im)
    for inset, color in [(0,INK),(1,METAL),(2,LIGHT),(3,'#172b37'),(4,'#08111c')]:
        d.polygon(polygon(w,h,inset, max(1,4-inset)),fill=color)
    d.line((10,5,w-11,5),fill=TEAL)
    d.line((10,h-6,w-11,h-6),fill='#153c4c')
    for x,y in [(5,5),(w-6,5),(5,h-6),(w-6,h-6)]:
        d.rectangle((x,y,x+1,y+1),fill=CYAN)
    return im


def button(state):
    im=Image.new('RGBA',(64,20))
    d=ImageDraw.Draw(im)
    accent=CYAN if state=='selected' else AMBER if state=='pressed' else LIGHT
    for inset,color in [(0,INK),(1,accent),(2,'#193b48' if state=='selected' else '#15202c'),(3,'#08131f')]:
        d.polygon(polygon(64,20,inset,max(1,3-inset)),fill=color)
    d.line((8,4,55,4),fill=TEAL if state=='selected' else '#263d4c')
    if state=='selected':
        d.polygon([(4,9),(6,7),(8,9),(6,11)],fill=CYAN)
        d.polygon([(55,9),(57,7),(59,9),(57,11)],fill=CYAN)
    return im


def text_image(text,size,color):
    font=ImageFont.truetype(str(FONT),size)
    box=font.getbbox(text)
    mask=Image.new('L',(box[2]-box[0],box[3]-box[1]))
    ImageDraw.Draw(mask).text((-box[0],-box[1]),text,font=font,fill=255)
    mask=mask.point(lambda v:255 if v>=128 else 0)
    im=Image.new('RGBA',mask.size,color)
    im.putalpha(mask)
    return im


def label(im,text,y,size=9,color='#d5e5e8',center=None):
    glyph=text_image(text,size,color)
    cx=im.width//2 if center is None else center
    im.alpha_composite(glyph,(cx-glyph.width//2,y))


def save(im,name,border=(0,0,0,0)):
    path=OUT/(name+'.png')
    im.save(path)
    guid=hashlib.md5(('SoulShift/RuntimeQuit/'+name+'.png').encode()).hexdigest()
    path.with_suffix('.png.meta').write_text(f'''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
  isReadable: 0
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  maxTextureSize: 2048
  textureCompression: 0
  spriteMode: 1
  spriteMeshType: 1
  spritePixelsToUnits: 32
  spritePivot: {{x: 0.5, y: 0.5}}
  spriteBorder: {{x: {border[0]}, y: {border[1]}, z: {border[2]}, w: {border[3]}}}
  alphaIsTransparency: 1
  textureType: 8
  userData:
  assetBundleName:
  assetBundleVariant:
''',encoding='utf-8')


save(panel((32,32)),'SoulUI_QuitPanel_9Slice_v3',(8,8,8,8))
save(panel((180,80)),'SoulUI_QuitPanel_Full_v3')
for state in ['normal','selected','pressed']:
    save(button(state),f'SoulUI_QuitButton_{state.title()}_9Slice_v3',(10,6,10,6))
for key,text,size,color in [('Question','게임을 종료하시겠습니까?',9,'#e3edf0'),
                            ('Yes','종료',9,AMBER),('No','취소',9,CYAN),

                            ('Title','QUIT GAME',7,LIGHT)]:
    save(text_image(text,size,color),f'SoulUI_QuitLabel_{key}_v3')

dialog=panel((180,80))
label(dialog,'QUIT GAME',10,7,LIGHT)
label(dialog,'게임을 종료하시겠습니까?',28,9,'#e3edf0')
for x,text,selected in [(18,'종료',False),(98,'취소',True)]:
    dialog.alpha_composite(button('selected' if selected else 'normal'),(x,48))
    label(dialog,text,54,9,CYAN if selected else AMBER,x+32)
save(dialog,'SoulUI_QuitDialog_Preview_v3')

# 실제 타이틀 에셋으로만 합성하고, 모든 확대는 정수 Point 배율을 쓴다.
background=Image.open(ART/'SoulUI_TitleBackground_v1.png').convert('RGBA').resize((320,180),Image.Resampling.NEAREST)
logo=Image.open(ART/'SoulShift_Logo_2D.png').convert('RGBA').resize((168,56),Image.Resampling.NEAREST)
background.alpha_composite(logo,(76,20))
for y,title in [(92,'START'),(112,'SETTINGS'),(132,'QUIT')]:
    menu=button('normal').resize((88,15),Image.Resampling.NEAREST)
    background.alpha_composite(menu,(116,y))
    label(background,title,y+4,7,'#c4d4d9')
background.alpha_composite(Image.new('RGBA',(320,180),(3,8,17,176)))
background.alpha_composite(dialog,(70,50))
background.save(REPORT/'QuitConfirmation_320.png')
background.resize((1280,720),Image.Resampling.NEAREST).save(REPORT/'QuitConfirmation_Preview.png')
dialog.resize((720,320),Image.Resampling.NEAREST).save(REPORT/'QuitDialog_Detail.png')
manifest={'virtualResolution':[320,180],'dialogRect':[70,50,180,80],
          'yesRect':[88,98,64,20],'noRect':[168,98,64,20],
          'defaultSelection':'취소','question':'게임을 종료하시겠습니까?',
          'flow':'QUIT → 확인 창 / 종료 → 게임 종료 / 취소·Escape → 타이틀 복귀',
          'filter':'Point / integer scaling','panelBorder':[8,8,8,8],
          'buttonBorder':[10,6,10,6],'status':'GameScreenController QUIT 연결'}
(REPORT/'Layout.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
(REPORT/'README_KO.md').write_text('''# 종료 확인 창 시안

QUIT → 확인 창 → 종료를 누를 때만 종료. 취소 또는 Escape는 타이틀로 복귀.
기본 선택은 취소. 문구: 게임을 종료하시겠습니까?

- 320×180 기준, 확대는 정수 Nearest-Neighbor.
- GameScreenController의 기존 QUIT에서 실행됩니다. 취소를 기본 선택으로 둡니다.
- 패널과 버튼은 글자 없는 9-slice PNG, 문구는 별도 투명 PNG입니다.
- Point 필터·무압축·mipmap 끔 설정의 Unity 메타를 포함합니다.
- 테두리: 패널 8px, 버튼 좌우 10px·상하 6px.
- 배경은 현재 타이틀 에셋을 사용한 배치 미리보기입니다.
''',encoding='utf-8')
with zipfile.ZipFile(REPORT/'SoulUI_QuitConfirmation_v3.zip','w',zipfile.ZIP_DEFLATED) as z:
    for path in sorted(OUT.glob('*')): z.write(path,'Assets/'+path.name)
    for name in ['QuitConfirmation_320.png','QuitConfirmation_Preview.png','Layout.json','README_KO.md']:
        z.write(REPORT/name,name)
print(f'Created {len(list(OUT.glob("*.png")))} sprites; preview: {REPORT}')
