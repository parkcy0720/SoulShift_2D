"""SoulShift skill-clarity-v5: original procedural synthesis, no external audio.

Only replaces existing 20 skill cast/effect pairs, retaining exact sample counts,
sample rate, paths and metas. Other manifest rows and WAVs are preserved.
Usage: python Tools/Audio/build_enemy_skill_sfx.py [knight|mage|assassin|golem]
"""
from pathlib import Path
import csv, hashlib, json, sys, wave
import numpy as np
ROOT=Path(__file__).resolve().parents[2]
RATE=44100
PRESETS={
 'orbiting_swords':(620,.20,.14), 'sword_wave':(430,.12,.38),
 'falling_swords':(780,.18,.23), 'indomitable_will':(340,.35,.12), 'battle_roar':(125,.12,.65),
 'chain_lightning':(1150,.12,.68), 'wandering_embers':(240,.15,.64),
 'frost_field':(1320,.10,.25), 'heal_veil':(660,.12,.08), 'mind_control':(185,.23,.18),
 'fan_daggers':(940,.08,.38), 'shadow_pursuit':(310,.16,.40), 'death_mark':(480,.22,.20),
 'dead_footsteps':(220,.16,.30), 'shadow_dash':(360,.08,.58),
 'earth_pulse':(105,.36,.52), 'seismic_dive':(78,.42,.60), 'boulder_throw':(155,.30,.53),
 'thorn_armor':(280,.24,.34), 'boulder_rampage':(92,.35,.63)}
def synth(key,n,rate):
    parts=key.split('.'); body,name=parts[1:3]; impact=parts[-1]=='impact'
    f,decay,grit=PRESETS[name]; rng=np.random.default_rng(int(hashlib.sha256(key.encode()).hexdigest()[:8],16))
    t=np.arange(n)/rate; noise=rng.standard_normal(n)
    freq=np.fft.rfftfreq(n,1/rate); spectrum=np.fft.rfft(noise)
    cutoff=2600 if body in ('knight','assassin') else 2100 if body=='mage' else 1500
    spectrum*=np.exp(-(freq/cutoff)**6)*(1-np.exp(-(freq/85)**4));noise=np.fft.irfft(spectrum,n)
    noise/=max(np.std(noise),1e-6)
    if impact:f*=.78;decay*=.72
    phase=2*np.pi*(f*t+f*.18*(1-np.exp(-t*18))/18)
    tone=np.sin(phase)+.32*np.sin(phase*1.51)+.16*np.sin(phase*2.31)
    if name=='heal_veil':tone=np.sin(phase)+.35*np.sin(phase*1.25)+.25*np.sin(phase*1.5)
    if name=='chain_lightning':noise*=.6+.4*np.sin(2*np.pi*43*t)**2
    if name in ('shadow_pursuit','mind_control'):tone*=.75+.25*np.sin(2*np.pi*17*t)
    if name in ('earth_pulse','seismic_dive','boulder_rampage'):
        tone+=.55*np.sin(2*np.pi*(62*t+2*(1-np.exp(-t*20))))
    env=(1-np.exp(-t/0.003))*np.exp(-t/decay)
    y=(tone*(1-grit)+noise*grit)*env
    # Short initial transient communicates release/impact; never a long ambient loop.
    y+=noise*(.28 if impact else .14)*np.exp(-t/.022)
    fade=min(round(rate*.007),n//4);y[:fade]*=np.linspace(0,1,fade);y[-fade:]*=np.linspace(1,0,fade)
    y*= (.36 if impact else .30)/max(np.max(np.abs(y)),1e-9)
    assert np.isfinite(y).all();return y
def main():
    group=sys.argv[1] if len(sys.argv)>1 else None
    manifest_path=ROOT/'Assets/_Project/Audio/sfx_manifest.json';rows=json.loads(manifest_path.read_text(encoding='utf-8'))
    changed=[]
    for row in rows:
        key=row['id'];parts=key.split('.')
        if len(parts)<3 or parts[0]!='skill' or parts[1] not in ('knight','mage','assassin','golem') or parts[2] not in PRESETS:continue
        if group and parts[1]!=group:continue
        path=ROOT/row['path'];meta=Path(str(path)+'.meta');before=meta.read_bytes()
        with wave.open(str(path),'rb') as w:params=w.getparams();n=w.getnframes();rate=w.getframerate()
        assert params.nchannels==1 and params.sampwidth==2 and rate==RATE
        y=synth(key,n,rate)
        with wave.open(str(path),'wb') as w:w.setparams(params);w.writeframes(np.round(y*32767).astype('<i2').tobytes())
        assert meta.read_bytes()==before
        power=np.abs(np.fft.rfft(y))**2;freq=np.fft.rfftfreq(n,1/rate);high=float(power[freq>4000].sum()/power.sum());assert high<.15
        row.update(timbre_revision='skill-clarity-v5',source='SOUL SHIFT 자체 제작 — Codex 절차적 합성 (외부 샘플·녹음·모델 미사용)',rms_dbfs=round(float(20*np.log10(np.sqrt(np.mean(y*y)))),2),peak_dbfs=round(float(20*np.log10(np.max(np.abs(y)))),2),energy_above_4khz=round(high,8),sha256=hashlib.sha256(path.read_bytes()).hexdigest())
        changed.append(key)
    manifest_path.write_text(json.dumps(rows,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    with manifest_path.with_suffix('.csv').open('w',encoding='utf-8-sig',newline='') as f:
        writer=csv.DictWriter(f,fieldnames=list(dict.fromkeys(k for r in rows for k in r)));writer.writeheader();writer.writerows(rows)
    print('Rebuilt',len(changed),'cues; sample counts/metas retained:',','.join(changed))
if __name__=='__main__':main()
