"""Original SoulShift procedural audio, no third-party samples. Only adds 5 new cues."""
from pathlib import Path
import json,csv,hashlib,wave,re,html
import numpy as np
ROOT=Path(__file__).resolve().parents[2];AUDIO=ROOT/'Assets/_Project/Audio';DEST=AUDIO/'Resources/SoulSfx';RATE=44100
CUES=[('leap_land','도약 착지 지면 충격',.6,92,'stone'),('input_reversal','입력 반전 발동',.45,175,'inversion'),('map_raise','사냥꾼 낫 들기',.7,100,'whisper'),('map_flash','맵 전환 섬광',.3,330,'flash'),('map_spread','맵 확산 왜곡',1.5,76,'whisper')]
def synth(key,seconds,pitch,family):
 n=round(seconds*RATE);t=np.arange(n)/RATE;rng=np.random.default_rng(int(hashlib.sha256(key.encode()).hexdigest()[:8],16));freq=np.fft.rfftfreq(n,1/RATE)
 noise=rng.standard_normal(n);spectrum=np.fft.rfft(noise)*np.exp(-(freq/2200)**6)*(1-np.exp(-(freq/65)**4));noise=np.fft.irfft(spectrum,n);noise/=max(np.std(noise),1e-8)
 if family=='stone':env=np.exp(-t/.14)*(1-np.exp(-t/.003));y=(np.sin(2*np.pi*(pitch*t+2*(1-np.exp(-20*t))))*.7+noise*.45)*env
 elif family=='flash':env=np.exp(-t/.065)*(1-np.exp(-t/.002));y=(np.sin(2*np.pi*(pitch*t+12*t*t))*.4+noise*.7)*env
 elif family=='inversion':env=np.sin(np.pi*t/seconds)**.8;y=(np.sin(2*np.pi*(pitch*t+45*t*t))+np.sin(2*np.pi*(pitch*1.49*t-20*t*t))*.3+noise*.22)*env
 else:
  env=np.sin(np.pi*t/seconds)**1.2;low=np.sin(2*np.pi*(pitch*t+8*t*t));y=(low*.6+noise*(.25+.15*np.sin(2*np.pi*7*t)))*env
 fade=round(RATE*.008);y[:fade]*=np.linspace(0,1,fade);y[-fade:]*=np.linspace(1,0,fade);y*=.36/max(abs(y).max(),1e-9);return y
def main():
 rows=json.loads((AUDIO/'sfx_manifest.json').read_text(encoding='utf-8'));index={r['id']:i for i,r in enumerate(rows)};new=[]
 for suffix,label,seconds,pitch,family in CUES:
  seed='boss.action.'+suffix;key='boss.leap_landing' if suffix=='leap_land' else seed;y=synth(seed,seconds,pitch,family);p=DEST/(key+'.wav')
  with wave.open(str(p),'wb') as w:w.setparams((1,2,RATE,0,'NONE','not compressed'));w.writeframes(np.round(y*32767).astype('<i2').tobytes())
  meta=Path(str(p)+'.meta')
  if not meta.exists():
   template=(DEST/'attack.soul.wav.meta').read_text(encoding='utf-8');template=re.sub(r'guid: \w+','guid: '+hashlib.md5(('SoulShift.AddedBossActions.v1.'+seed).encode()).hexdigest(),template,count=1);meta.write_text(template,encoding='utf-8')
  power=abs(np.fft.rfft(y))**2;freq=np.fft.rfftfreq(len(y),1/RATE);high=float(power[freq>4000].sum()/power.sum());assert high<.15
  row=dict(id=key,label=label,family=family,seconds=seconds,pitch=pitch,stages=1,status='A 연출 연결 (#574 도약 착지 실행음, 기존 슬롯 교체)' if suffix=='leap_land' else 'A 연출 연결',path=p.relative_to(ROOT).as_posix(),source='SOUL SHIFT 자체 제작 — Codex 절차적 합성 (외부 샘플·녹음·모델 미사용)',timbre_revision='boss-added-actions-v1',rms_dbfs=round(float(20*np.log10(np.sqrt(np.mean(y*y)))),2),peak_dbfs=round(float(20*np.log10(abs(y).max())),2),energy_above_4khz=round(high,8),sha256=hashlib.sha256(p.read_bytes()).hexdigest())
  if key in index:rows[index[key]]=row
  else:rows.append(row)
  new.append(row)
 (AUDIO/'sfx_manifest.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
 with (AUDIO/'sfx_manifest.csv').open('w',encoding='utf-8-sig',newline='') as f:
  writer=csv.DictWriter(f,fieldnames=list(dict.fromkeys(k for r in rows for k in r)));writer.writeheader();writer.writerows(rows)
 p=AUDIO/'preview.html';s=p.read_text(encoding='utf-8')
 for row in new:
  if 'data-cue="'+row['id']+'"' in s:continue
  entry='<tr><td>'+html.escape(row['label'])+'</td><td>'+row['id']+'</td><td>'+html.escape(row['status'])+'</td><td><button data-cue="'+row['id']+'">듣기</button></td></tr>'
  s=s.replace('</tbody>',entry+'</tbody>')
 p.write_text(s,encoding='utf-8');print('Added 5 original cues; all existing WAV files untouched.')
if __name__=='__main__':main()
