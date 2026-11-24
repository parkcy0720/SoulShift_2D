"""SOUL SHIFT original procedural sound design. Python 3 + NumPy only.

No recordings, downloaded samples, pretrained audio models or third-party audio.
Reproducible seed per cue; 44.1 kHz mono PCM16; headroom and spectral checks.
Run from any directory: python Tools/Audio/build_sfx.py
"""
from pathlib import Path
import csv
import hashlib
import json
import wave
import html
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/_Project/Audio/Resources/SoulSfx'
RATE = 44100
CUES = []


def cue(key, label, family, seconds=.45, pitch=180, stages=1, status='연결 대기'):
    CUES.append(dict(id=key, label=label, family=family, seconds=seconds,
                     pitch=pitch, stages=stages, status=status))


for key, label, family, dur, pitch in [
    ('ui.move','UI 이동','wood',.14,260),
    ('ui.confirm','UI 확인·시작','chime',.32,330),
    ('ui.cancel','UI 취소·뒤로','wood',.25,180),
    ('ui.pause','일시정지','air',.32,150),
    ('ui.resume','재개','air',.32,220),
    ('result.game_over','게임 오버','dark',1.7,110),
    ('result.clear','클리어','chime',2.2,220),
    ('item.coin','코인 획득','chime',.23,420),
    ('item.potion','물약 획득·회복','water',.38,240),
    ('skill.acquire','새 스킬 획득','chime',.65,280),
    ('skill.level_up','스킬 레벨업','chime',.65,350),
    ('skill.replace','스킬 교체','air',.5,240),
    ('skill.loss_crack','스킬 상실 균열','stone',.32,180),
    ('skill.loss_shatter','스킬 상실 파쇄','glass',.6,260),
    ('skill.coin_reward','후보 소진 코인 보상','chime',.55,390),
    ('player.possess','영혼→육체 빙의','air',.65,190),
    ('player.transfer','육체→육체 빙의','air',.55,230),
    ('player.leave','자발 이탈·영혼 전환','dark',.6,170),
    ('player.collapse','붕괴·육체 소멸','stone',.8,100),
    ('player.hurt','플레이어 피격','wood',.25,120),
    ('player.death','육체 사망','dark',.8,85),
    ('player.soul_expire','영혼 시간 만료','dark',.9,120),
    ('warning.collapse','붕괴 임박','pulse',.65,120),
    ('warning.soul','영혼 시간 임박','pulse',.65,200),
    ('status.stun','기절 적용','wood',.3,160),
    ('status.slow','둔화 적용','ice',.35,240),
    ('status.knockback','밀쳐내기 적용','air',.3,140),
    ('attack.soul','영혼 공격','air',.25,300),
    ('attack.knight','기사 검 휘두르기','metal',.25,190),
    ('attack.mage','마법사 투사체 발사','water',.3,280),
    ('attack.assassin','암살자 표창 투척','air',.2,350),
    ('attack.golem','골렘 지면 공격','stone',.45,85),
    ('impact.magic','마법 명중','water',.23,220),
    ('impact.slash','검 베기 명중','metal',.2,170),
    ('impact.pierce','찌르기·표창 명중','wood',.18,260),
    ('impact.heavy','중량 공격 명중','stone',.38,75),
    ('impact.soul','영혼 공격 명중','air',.28,240),
    ('impact.finish','적 처치 타격','stone',.33,110),
    ('enemy.death','일반 적 사망','dark',.4,150),
    ('mob.attack','잡몹 공격','wood',.2,230),
    ('mob.hurt','잡몹 피격','wood',.16,180),
    ('mob.death','잡몹 사망','stone',.25,160),
    ('boss.warden.arrival','집행관 등장','dark',1.7,65),
    ('boss.inspector.arrival','감찰관 등장','metal',1.5,105),
    ('boss.hunter.arrival','사냥꾼 등장','dark',1.8,85),
    ('boss.warden.attack','집행관 기본 공격','stone',.6,70),
    ('boss.inspector.attack','감찰관 기본 공격','metal',.4,155),
    ('boss.hunter.attack','사냥꾼 기본 공격','air',.42,170),
    ('boss.hurt','보스 피격','stone',.3,90),
    ('boss.death','보스 사망','dark',1.6,60),
    ('boss.reward','보스 처치 보상','chime',.85,240),
    ('boss.warning','보스 패턴 예고','pulse',.65,130),
    ('boss.charge','보스 돌진 시작','air',.7,95),
    ('boss.charge_hit','보스 돌진 충돌','stone',.6,65),
    ('boss.radial','보스 방사형 투사체','metal',.7,210),
    ('boss.shockwave','보스 범위 충격파','stone',.9,55),
    ('cinematic.rumble','등장 컷씬 지면 진동','dark',2.0,50),
    ('cinematic.alarm','적 놀람','wood',.25,280),
    ('cinematic.flee','적 무리 도주','wood',1.0,160),
    ('cinematic.portal','보스 포탈 열림','air',1.8,100),
    ('cinematic.field','보스 필드 확장','air',1.8,75),
    ('warning.boss_timer','보스 제한시간 임박','pulse',.7,155),
    ('step.body','육체 발걸음','wood',.16,110),
    ('step.enemy','적 발걸음','wood',.16,140),
    ('step.boss','보스 발걸음','stone',.34,65),
    ('ambient.wind','숲 바람','air',8.0,65),
    ('ambient.leaves','숲 나뭇잎','leaf',6.0,180),
]:
    cue(key,label,family,dur,pitch)

# Every skill has a distinct cast and impact/activation-resolution cue.
SKILLS = [
    ('knight.orbiting_swords','유령 검진','metal',210,3),
    ('knight.sword_wave','검기 파동','air',170,1),
    ('knight.falling_swords','낙검의 비','metal',140,3),
    ('knight.indomitable_will','불굴의 의지','metal',150,1),
    ('knight.battle_roar','전장의 포효','dark',115,2),
    ('mage.chain_lightning','연쇄 번개','electric',190,3),
    ('mage.wandering_embers','떠도는 불씨','fire',130,2),
    ('mage.frost_field','서리 지대','ice',290,2),
    ('mage.heal_veil','회복 장막','water',320,3),
    ('mage.mind_control','정신 지배','dark',210,2),
    ('assassin.fan_daggers','사방 비수','metal',280,4),
    ('assassin.shadow_pursuit','그림자 추격','air',145,3),
    ('assassin.death_mark','죽음의 표식','dark',180,2),
    ('assassin.dead_footsteps','망자의 발걸음','air',125,2),
    ('assassin.shadow_dash','그림자 질주','air',230,1),
    ('golem.earth_pulse','대지의 맥동','stone',65,2),
    ('golem.seismic_dive','진동 강하','stone',80,1),
    ('golem.boulder_throw','거석 투척','stone',100,2),
    ('golem.thorn_armor','가시 갑주','metal',160,2),
    ('golem.boulder_rampage','거석 폭주','stone',55,4),
]
for key,label,family,pitch,stages in SKILLS:
    cue('skill.'+key, label+' 발동', family,.7,pitch,stages)
    cue('skill.'+key+'.impact', label+' 명중·효과',family,.42,pitch*.8)

# Light, articulate revision: shorter attacks and clear upper harmonics rather than muffled low notes.
for c in CUES:
    if c['id'].startswith(('ambient.', 'step.')): continue
    c['pitch'] *= {'metal':2.1,'wood':1.8,'chime':1.6,'water':1.8,'ice':1.7,
                   'glass':1.7,'air':1.7,'electric':2.0,'fire':1.6,'stone':1.4,'dark':1.3,'pulse':2.2}.get(c['family'],1)
    if c['id'] in ('ui.move','ui.cancel'):
        c['family']='pluck'; c['pitch']=740 if c['id']=='ui.move' else 520
    if c['id'] in ('ui.confirm','skill.acquire','skill.level_up','result.clear','item.coin'):
        c['stages']=2 if c['id'] in ('ui.confirm','item.coin') else 3

BASIC_ATTACKS = {
    'attack.knight': (.14, 'light_blade', 800),
    'attack.mage': (.17, 'light_magic', 920),
    'attack.assassin': (.10, 'light_throw', 1300),
    'attack.golem': (.16, 'light_pebble', 280),
    'attack.soul': (.17, 'light_wisp', 1100),
}
for c in CUES:
    if c['id'] in BASIC_ATTACKS:
        c['seconds'], c['family'], c['pitch'] = BASIC_ATTACKS[c['id']]
        c['stages'] = 1

# #371: existing 12 skills whose cues were hard to hear or too alike. Measured from the v3 WAVs:
# golem cues kept 60-77% of their energy under 200 Hz (A-weighted level 3-7 dB below the rest),
# and fire/air/dark cues of embers, shadow pursuit and death mark correlated 0.97-0.99.
# Values are the final pitch in Hz (the activation cue; the impact cue is 0.8x), after the family multiplier above.
SKILL_CLARITY = {
    'skill.golem.earth_pulse': ('stone', 300, 2),
    'skill.golem.seismic_dive': ('dark', 380, 1),
    'skill.golem.boulder_throw': ('stone', 460, 2),
    'skill.assassin.shadow_pursuit': ('leaf', 200, 3),
    'skill.assassin.death_mark': ('pluck', 800, 2),
}
# Single-hit impact cues that stayed 4-6 dB (A-weighted) below the rest; only the impact pitch changes.
SKILL_IMPACT_PITCH = {
    'skill.knight.falling_swords.impact': 800,
    'skill.assassin.fan_daggers.impact': 500,
    'skill.golem.earth_pulse.impact': 560,
    'skill.golem.boulder_throw.impact': 860,
}
for c in CUES:
    is_impact = c['id'].endswith('.impact')
    base = c['id'][:-len('.impact')] if is_impact else c['id']
    if base in SKILL_CLARITY:
        c['family'], pitch, stages = SKILL_CLARITY[base]
        c['pitch'] = pitch * (.8 if is_impact else 1)
        if not is_impact: c['stages'] = stages
        c['revision'] = 'skill-clarity-v4'
    if c['id'] in SKILL_IMPACT_PITCH:
        c['pitch'] = SKILL_IMPACT_PITCH[c['id']]
        c['revision'] = 'skill-clarity-v4'

LEGACY = {
    'ui.move':'UI/GameScreens/SoulSFX_UI_Move_v1.wav',
    'ui.confirm':'UI/GameScreens/SoulSFX_UI_Confirm_v1.wav',
    'ui.cancel':'UI/GameScreens/SoulSFX_UI_Cancel_v1.wav',
    'result.game_over':'UI/GameScreens/SoulSFX_GameOver_v1.wav',
    'result.clear':'UI/GameScreens/SoulSFX_Clear_v1.wav',
    'item.coin':'Skills/SoulSFX_CoinPickup_v1.wav',
    'item.potion':'Skills/SoulSFX_PotionPickup_v1.wav',
    'skill.loss_crack':'Skills/SkillLossCrack.wav',
    'skill.loss_shatter':'Skills/SkillLossShatter.wav',
}


def filtered_noise(rng,n,cutoff,low=45):
    freqs=np.fft.rfftfreq(n,1/RATE)
    spectrum=np.fft.rfft(rng.standard_normal(n))
    shape=(1/(1+(freqs/cutoff)**6))*(freqs/np.maximum(freqs+low,1))
    y=np.fft.irfft(spectrum*shape,n)
    return y/max(np.std(y),1e-9)


# 합성용 난수 시드는 cue ID의 SHA-256으로 만든다. ID를 바꿔도 이미 보관된 WAV 바이트가 변하지 않도록,
# 이름이 바뀐 cue는 예전 ID로 시드를 고정한다. (#284: dead_mans_steps -> dead_footsteps)
SEED_ID_ALIASES = {
    'skill.assassin.dead_footsteps': 'skill.assassin.dead_mans_steps',
    'skill.assassin.dead_footsteps.impact': 'skill.assassin.dead_mans_steps.impact',
}


BOSS_ARRIVALS = {'boss.warden.arrival', 'boss.inspector.arrival', 'boss.hunter.arrival'}

HUNTER_PATTERNS = {
    'chain_charge': ('연속 돌진', 2.95), 'soul_absorb': ('영혼 흡수', 3.45),
    'spiral_barrage': ('나선 탄막', 3.35), 'shadow_clone': ('분신 소환', .95),
    'soul_bomb': ('영혼 폭탄', 5.65),
}
for pattern, (label, seconds) in HUNTER_PATTERNS.items():
    cue('boss.'+pattern, '사냥꾼 '+label+' 실행', 'hunter_impact', seconds, 110)
    cue('boss.warning.'+pattern, '사냥꾼 '+label+' 예고', 'hunter_warning', .75, 260)


def synth_hunter_pattern(c):
    """외부 샘플 없는 속삭임 질감·저음·왜곡. 실제 음성은 사용하지 않는다."""
    n=round(RATE*c['seconds']);t=np.arange(n)/RATE
    rng=np.random.default_rng(int.from_bytes(hashlib.sha256(('hunter-rift-v2/'+c['id']).encode()).digest()[:8],'little'))
    breath=filtered_noise(rng,n,3200,low=650)
    rumble=filtered_noise(rng,n,350,low=45)
    name=c['id'].split('.')[-1];index=list(HUNTER_PATTERNS).index(name)
    def slash(at,gain=1,decay=.15):
        u=np.maximum(0,t-at);env=(t>=at)*(1-np.exp(-u/.004))*np.exp(-u/decay)
        return gain*env*(.19*breath+.2*np.sin(2*np.pi*(420*u+700*.04*(1-np.exp(-u/.04))))+.16*np.sin(2*np.pi*82*u))
    def whisper(at,duration,gain=1):
        u=np.maximum(0,t-at);env=(t>=at)*np.minimum(1,u/.05)*np.clip((duration-u)/.15,0,1)
        return gain*env*(.095*breath*(.55+.45*np.sin(2*np.pi*13*u)**2)+.045*np.sin(2*np.pi*173*u)+.09*rumble)
    if c['family']=='hunter_warning':
        y=whisper(0,.7,.7)+slash(.04,.35,.11)+slash(.23,.18,.1)
        y+=.035*np.sin(2*np.pi*(240+index*45)*t)*np.exp(-t/.23)
        rms,peak=.035,.27
    else:
        if name=='chain_charge':
            y=sum(slash(at,1,.2)+whisper(at,.45,.7) for at in [0,1.1,2.2])
        elif name=='soul_absorb':
            y=slash(0,.7,.26)+whisper(.02,3.05,1.3)*(1+.18*np.sin(2*np.pi*2.5*t))
            y+=.1*np.sin(2*np.pi*(63*t+1.5*np.sin(2*np.pi*.8*t)))*np.minimum(1,t/.2)*np.clip((3.3-t)/.3,0,1)
        elif name=='spiral_barrage':
            y=whisper(0,3.0,.65)+sum(slash(i*.12,.45,.075) for i in range(24))
        elif name=='shadow_clone':
            y=slash(0,.85,.19)+slash(.04,.65,.22)+whisper(0,.72,1)
        else:
            # PatternActivated는 소환 후 추격 시작. 현행 기본 fuse=5초의 폭발 시각이다.
            y=slash(0,.55,.15)+whisper(.1,4.9,.5)
            for at in [3.9,4.2,4.45,4.65,4.82]:y+=slash(at,.32,.06)
            u=np.maximum(0,t-5)
            y+=slash(5,1.6,.21)+(t>=5)*(.4*np.sin(2*np.pi*57*u)+.25*rumble)*np.exp(-u/.22)
        rms,peak=.075,.42
    # 짧은 반사음. 모든 반사는 원본 파형의 복사로 피드백 발산을 피한다.
    dry=y.copy()
    for delay,gain in [(.041,.18),(.089,.1)]:
        k=round(delay*RATE)
        if k<n:y[k:]+=dry[:-k]*gain
    freq=np.fft.rfftfreq(n,1/RATE);y=np.fft.irfft(np.fft.rfft(y)/(1+(freq/4300)**10),n);y-=y.mean()
    k=round(.025*RATE);y[-k:]*=np.cos(np.linspace(0,np.pi/2,k))**2
    y*=min(rms/max(np.sqrt(np.mean(y*y)),1e-9),peak/max(np.max(np.abs(y)),1e-9));y[0]=y[-1]=0
    return y


INSPECTOR_PATTERNS = {
    'tracking_beam': ('추적 광선', 3.05), 'watcher_eyes': ('감시안 소환', 2.8),
    'teleport': ('순간이동', 1.95), 'homing_barrage': ('유도탄 살포', 1.45),
    'prism_cross': ('교차 광선', 1.25),
}
for pattern, (label, seconds) in INSPECTOR_PATTERNS.items():
    cue('boss.'+pattern, '감찰관 '+label+' 실행', 'inspector_impact', seconds, 240)
    cue('boss.warning.'+pattern, '감찰관 '+label+' 예고', 'inspector_warning', .65, 320)


def synth_inspector_pattern(c):
    """렌즈·마력 공명 자체 합성. 연결은 기존 ID를 유지하며 단계 시각은 현재 기본값용이다."""
    n=round(RATE*c['seconds']);t=np.arange(n)/RATE
    rng=np.random.default_rng(int.from_bytes(hashlib.sha256(('inspector-lens-v2/'+c['id']).encode()).digest()[:8],'little'))
    noise=filtered_noise(rng,n,3100,low=450);name=c['id'].split('.')[-1];i=list(INSPECTOR_PATTERNS).index(name)
    def lens(at,base,gain=1,decay=.16):
        u=np.maximum(0,t-at)
        return (t>=at)*gain*(.35*np.sin(2*np.pi*base*u)+.2*np.sin(2*np.pi*base*1.57*u)+.1*np.sin(2*np.pi*base*2.43*u))*np.exp(-u/decay)
    def beam(at,duration,gain=1):
        u=np.maximum(0,t-at);env=(t>=at)*(1-np.exp(-u/.009))*np.minimum(1,np.maximum(0,(duration-u)/.06))
        return gain*env*(.15*noise+.12*np.sin(2*np.pi*(250*u+16*np.sin(2*np.pi*7*u)))+.06*np.sin(2*np.pi*793*u))
    if c['family']=='inspector_warning':
        base=[370,285,440,330,520][i];y=lens(.01,base,.5)+lens(.16,base*1.22,.27);rms,peak=.032,.26
    else:
        if name=='tracking_beam':
            y=.04*noise*np.clip(t/2.1,0,1)*(t<2.1)+lens(1.6,560,.55,.12)+beam(2.1,.9)+lens(2.1,210,.55,.2)
        elif name=='watcher_eyes':
            y=sum(lens(at,f,.65,.19) for at,f in [(0,270),(.09,430),(.18,680)])+.06*noise*np.exp(-t/.12)
            for at in [1.2,2.2]: y+=lens(at,730,.6,.14)+beam(at,.12,.55)
        elif name=='teleport':
            y=beam(.0,.26,.5)+lens(.02,240,.7)+lens(1.0,470,.8,.19)+beam(1.0,.18,.45)+lens(1.6,160,.9,.14)+beam(1.6,.18,.8)
        elif name=='homing_barrage':
            y=.06*noise*np.clip(t/.8,0,1)*(t<.8)+sum(lens(.8,f,.45,.14) for f in [290,390,520,690])+beam(.8,.14,.5)
        else:
            y=beam(0,1.2,.85)*(1+.22*np.sin(2*np.pi*4*t))+lens(0,420,.65,.22)+lens(.28,660,.3,.18)
        rms,peak=.065,.42
    y*=1-np.exp(-t/.003);freq=np.fft.rfftfreq(n,1/RATE);y=np.fft.irfft(np.fft.rfft(y)/(1+(freq/4200)**10),n);y-=y.mean()
    k=round(.025*RATE);y[-k:]*=np.cos(np.linspace(0,np.pi/2,k))**2
    y*=min(rms/max(np.sqrt(np.mean(y*y)),1e-9),peak/max(np.max(np.abs(y)),1e-9));y[0]=y[-1]=0
    return y

# #566: 이미 존재하는 패턴 ID용 전용 클립만 준비한다. 재생 연결은 B 소유다.
WARDEN_PATTERNS = {
    'chain_pull': ('사슬 당기기', .72), 'chain_sweep': ('사슬 회전', .85),
    'ground_slam': ('내리찍기', .9), 'chain_fence': ('창살 가두기', .8),
    'chain_march': ('철쇄 진군', 1.4),
}
for pattern, (label, seconds) in WARDEN_PATTERNS.items():
    cue('boss.' + pattern, '집행관 ' + label + ' 실행', 'warden_impact', seconds, 90)
    cue('boss.warning.' + pattern, '집행관 ' + label + ' 예고', 'warden_warning', .7, 180)


def synth_warden_pattern(c):
    """외부 소스 없는 금속·사슬·암석 합성. 예고는 작고 명확하게, 실행은 강하게."""
    n = round(RATE * c['seconds']); t = np.arange(n) / RATE
    rng = np.random.default_rng(int.from_bytes(hashlib.sha256(('warden-vfx-v2/' + c['id']).encode()).digest()[:8], 'little'))
    noise = filtered_noise(rng, n, 3200, low=160)
    name = c['id'].split('.')[-1]
    index = list(WARDEN_PATTERNS).index(name)
    y = np.zeros(n)
    def metal(onset, gain=1, base=175, decay=.12):
        u = np.maximum(0, t-onset)
        return (t>=onset)*gain*sum(a*np.sin(2*np.pi*base*r*u)*np.exp(-u/(decay/(1+j*.4)))
            for j,(r,a) in enumerate([(1,.4),(1.73,.25),(3.19,.15),(5.47,.08)]))
    def hit(onset, gain=1):
        u = np.maximum(0,t-onset)
        return (t>=onset)*gain*(.45*np.sin(2*np.pi*(60*u+45*.035*(1-np.exp(-u/.035))))*np.exp(-u/.13)
            + .24*noise*np.exp(-u/.045) + .12*np.sin(2*np.pi*211*u)*np.exp(-u/.075))
    if c['family']=='warden_warning':
        base = [190,145,110,245,165][index]
        y = metal(.025,.35,base,.13)+metal(.17,.24,base*1.12,.09)
        y += .045*noise*(1-np.exp(-t/.025))*np.exp(-t/.2)
        target_rms, peak = .035,.27
    else:
        if name=='chain_pull':
            y = hit(.008,.65) + .19*noise*np.exp(-((t-.12)/.11)**2)
            for at in [.035,.085,.15,.23]: y += metal(at,.25,330,.07)
        elif name=='chain_sweep':
            y = .22*noise*np.exp(-((t-.22)/.17)**2) + metal(.09,.3,155,.2)
            y += metal(.32,.3,270,.17)+hit(.24,.35)
        elif name=='ground_slam':
            y = hit(.008,1.1)+metal(.018,.35,104,.17)
            for at in [.08,.14,.23,.34]: y += .12*noise*np.exp(-np.maximum(0,t-at)/.025)*(t>=at)
        elif name=='chain_fence':
            for at in [.015,.075,.14,.22]: y += metal(at,.4,180+at*400,.1)
            y += hit(.24,.65)+metal(.26,.5,290,.13)
        else:
            # 현재 0.25초 간격 5회 충격용. 발동 간격이 바뀌면 B와 단발 클립 연결을 협의한다.
            for at in [0,.25,.5,.75,1.0]: y += hit(at,.8)+metal(at,.22,140,.08)
        target_rms, peak = .075,.42
    y *= 1-np.exp(-t/.002)
    freq=np.fft.rfftfreq(n,1/RATE)
    y=np.fft.irfft(np.fft.rfft(y)/(1+(freq/4200)**10),n); y-=y.mean()
    k=round(.025*RATE); y[-k:]*=np.cos(np.linspace(0,np.pi/2,k))**2
    y*=min(target_rms/max(np.sqrt(np.mean(y*y)),1e-9),peak/max(np.max(np.abs(y)),1e-9))
    y[0]=y[-1]=0
    return y


def synth_boss_arrival(c):
    """보스별 등장 질감. 외부 녹음·샘플 없이 기존 길이와 PCM 규격을 유지한다."""
    n = round(RATE * c['seconds'])
    t = np.arange(n) / RATE
    rng = np.random.default_rng(int.from_bytes(hashlib.sha256(('boss-arrival-v5/' + c['id']).encode()).digest()[:8], 'little'))
    attack = (1 - np.exp(-t / .005))
    if c['id'] == 'boss.warden.arrival':
        # 무거운 철판과 짧게 부딪히는 사슬. 작은 스피커에서도 남는 중역을 함께 둔다.
        y = sum(g * np.sin(2*np.pi*f*t) * np.exp(-t/d)
                for f,g,d in [(76,.25,.38),(156,.22,.3),(283,.18,.22),(571,.13,.18),(1031,.08,.12)])
        y += .13 * filtered_noise(rng,n,2400,low=140) * np.exp(-t/.065)
        for onset in [.075,.15,.245]:
            u = np.maximum(0,t-onset)
            y += (t>=onset)*.085*(np.sin(2*np.pi*810*u)+.45*np.sin(2*np.pi*1327*u))*np.exp(-u/.045)
    elif c['id'] == 'boss.inspector.arrival':
        # 렌즈가 열리며 모이는 마력 공명. 짧은 상승음 뒤에 비정수배 공명이 남는다.
        phase = 2*np.pi*(310*t + 200*.22*(t-.22*(1-np.exp(-t/.22))))
        y = .18*np.sin(phase)*np.exp(-t/.22)
        y += sum(g*np.sin(2*np.pi*f*t)*(1+.14*np.sin(2*np.pi*6*t))*np.exp(-t/d)
                 for f,g,d in [(440,.19,.38),(703,.13,.3),(1171,.075,.2)])
        y += .055*filtered_noise(rng,n,3100,low=800)*np.exp(-t/.08)
    else:
        # 실제 음성 대신 대역 제한 잡음·포먼트 변조로 속삭임 같은 질감을 만든다.
        breath = filtered_noise(rng,n,2400,low=470)
        whisper = breath*(.5+.5*np.sin(2*np.pi*31*t+.9*np.sin(2*np.pi*4*t)))
        whisper *= np.exp(-t/.48)*(1-np.exp(-t/.022))
        falling = 2*np.pi*(88*t+95*.16*(1-np.exp(-t/.16)))
        y = .19*np.sin(falling+1.1*np.sin(2*np.pi*7*t)*np.exp(-t/.45))*np.exp(-t/.42)
        y += .11*np.sin(2*np.pi*263*t+2*np.sin(2*np.pi*3.7*t))*np.exp(-t/.23)
        y += .08*whisper + .065*filtered_noise(rng,n,1900,low=150)*np.exp(-t/.045)
    y *= attack
    dry = y.copy()
    for seconds,gain in [(.043,.12),(.089,.055),(.151,.025)]:
        delay = round(seconds*RATE)
        y[delay:] += dry[:-delay]*gain
    freq = np.fft.rfftfreq(n,1/RATE)
    y = np.fft.irfft(np.fft.rfft(y)/(1+(freq/4700)**10),n)
    y -= y.mean()
    front,tail = round(.005*RATE),round(.025*RATE)
    y[:front] *= np.sin(np.linspace(0,np.pi/2,front))**2
    y[-tail:] *= np.cos(np.linspace(0,np.pi/2,tail))**2
    y *= min(.07/max(np.sqrt(np.mean(y*y)),1e-9),.42/max(np.max(np.abs(y)),1e-9))
    y[0] = y[-1] = 0
    return y


def synth(c):
    if c['family'] in ('hunter_impact', 'hunter_warning'):
        c['revision'] = 'hunter-rift-v2'
        return synth_hunter_pattern(c)
    if c['family'] in ('inspector_impact', 'inspector_warning'):
        c['revision'] = 'inspector-lens-v2'
        return synth_inspector_pattern(c)
    if c['family'] in ('warden_impact', 'warden_warning'):
        c['revision'] = 'warden-pattern-v2'
        return synth_warden_pattern(c)
    if c['id'] in BOSS_ARRIVALS:
        c['revision'] = 'boss-arrival-v5'
        return synth_boss_arrival(c)
    n=round(RATE*c['seconds']); t=np.arange(n)/RATE
    seed_id=SEED_ID_ALIASES.get(c['id'],c['id'])
    seed=int.from_bytes(hashlib.sha256(seed_id.encode()).digest()[:8],'little')
    rng=np.random.default_rng(seed); f=c['pitch']; family=c['family']
    if c['id'] in BASIC_ATTACKS:
        # Purpose-made short gestures, not the generic resonant instrument used by skills.
        air=filtered_noise(rng,n,2700,low=550)
        if family=='light_blade':
            env=(1-np.exp(-t/.004))*np.exp(-t/.022)
            y=air*env+.025*np.sin(2*np.pi*1750*t)*np.exp(-t/.013)
        elif family=='light_magic':
            phase=2*np.pi*(440*t+480*.025*(1-np.exp(-t/.025)))
            env=(1-np.exp(-t/.003))*np.exp(-t/.027)
            y=(.6*np.sin(phase)+.09*np.sin(1.5*phase)+.22*air)*env
        elif family=='light_throw':
            env=(1-np.exp(-t/.002))*np.exp(-t/.011)
            y=air*env+.04*np.sin(2*np.pi*1200*t)*np.exp(-t/.007)
        elif family=='light_pebble':
            grit=filtered_noise(rng,n,1900,low=300)
            env=(1-np.exp(-t/.002))*np.exp(-t/.019)
            y=(.65*grit+.22*np.sin(2*np.pi*280*t)*np.exp(-t/.014))*env
            u=np.maximum(0,t-.017)
            y+=.16*grit*(1-np.exp(-u/.002))*np.exp(-u/.012)*(t>=.017)
        else:
            phase=2*np.pi*(700*t+400*.035*(1-np.exp(-t/.035)))
            env=(1-np.exp(-t/.006))*np.exp(-t/.034)
            y=(.24*np.sin(phase)+.09*np.sin(2*phase)+.55*air)*env
        # Dry, light attacks: no bass bed or reverb tail. Keep comfortable headroom.
        freq=np.fft.rfftfreq(n,1/RATE)
        y=np.fft.irfft(np.fft.rfft(y)/(1+(freq/4800)**10),n)
        front=min(round(.002*RATE),n//4); tail=min(round(.015*RATE),n//4)
        y[:front]*=np.sin(np.linspace(0,np.pi/2,front))**2
        y[-tail:]*=np.cos(np.linspace(0,np.pi/2,tail))**2
        y*=min(.055/max(np.sqrt(np.mean(y*y)),1e-9),.30/max(np.max(np.abs(y)),1e-9))
        y[0]=y[-1]=0
        return y
    y=np.zeros(n); stages=c['stages']
    ambient=c['id'].startswith(('ambient.','step.'))
    attack=.012 if ambient else (.0035 if family in ('wood','metal','stone','pluck','chime') else .008)
    for j in range(stages):
        onset=j*min(.11,c['seconds']/(stages+1)); u=np.maximum(0,t-onset)
        active=(t>=onset)
        env=(1-np.exp(-u/attack))*np.exp(-u/max(.035,(c['seconds']-onset)/(4 if ambient else 6)))*active
        pitch=f*([1,1.25,1.5,2][j%4] if family in ('chime','pluck') else 1+.12*j)
        if family in ('chime','pluck','water','ice','glass'):
            ratios=[1,2,3,4.02] if family in ('chime','pluck') else [1,1.5,2,3.01]
            tone=sum(np.sin(2*np.pi*pitch*r*u)*np.exp(-u*(2+k*5)) /(1+k*1.7)
                     for k,r in enumerate(ratios))
            noise=filtered_noise(rng,n,2400)
            layer=.65*tone+.035*noise*np.exp(-u*35)
        elif family in ('stone','wood','metal'):
            ratios=[1,1.42,2.18,3.13] if family=='metal' else [1,1.63,2.47]
            tone=sum(np.sin(2*np.pi*pitch*r*u)*np.exp(-u*k*9)/(1+k*2)
                     for k,r in enumerate(ratios))
            noise=filtered_noise(rng,n,3400 if family=='metal' else 1900)
            tick=np.sin(2*np.pi*(1500 if family=='metal' else 950)*u)*np.exp(-u*70)
            layer=.25*tone+.22*noise*np.exp(-u*22)+.18*tick
        elif family=='pulse':
            layer=np.sin(2*np.pi*f*t)*(np.sin(2*np.pi*3*t)**8)
        else:
            noise=filtered_noise(rng,n,{'electric':3400,'fire':2100,'leaf':1200}.get(family,650 if ambient else 2400))
            tone=np.sin(2*np.pi*(f*t+f*.13*c['seconds']*(1-np.exp(-t/c['seconds']))))
            modulation=1+.18*np.sin(2*np.pi*(14 if family=='electric' else 3.7)*t)
            layer=noise*.22*modulation+tone*(.22 if family=='dark' else .09)
        y+=layer*env
    # A small diffuse tail, never a hard click or a bright square/saw wave.
    dry=y.copy()
    for delay,gain in ((.035,.07),(.067,.035),(.101,.018)):
        d=int(delay*RATE)
        if d<n:y[d:]+=dry[:-d]*gain
    freq=np.fft.rfftfreq(n,1/RATE)
    cutoff=2400 if ambient else 6500
    # Gentle presence control, keeping the lively attack instead of cutting the whole upper range.
    presence=1-.28*np.exp(-.5*((freq-3400)/650)**2)
    y=np.fft.irfft(np.fft.rfft(y)*presence/(1+(freq/cutoff)**10),n)
    y-=y.mean()
    fade=min(int(.018*RATE),n//4)
    front=min(int((.012 if ambient else .0025)*RATE),n//4)
    y[:front]*=np.sin(np.linspace(0,np.pi/2,front))**2
    y[-fade:]*=np.cos(np.linspace(0,np.pi/2,fade))**2
    rms=np.sqrt(np.mean(y*y)); peak=np.max(np.abs(y))
    target=.075 if c['id'].startswith(('ui.','item.','step.')) else .09
    y*=min(target/max(rms,1e-9),.42/max(peak,1e-9))
    y[0]=y[-1]=0
    return y


def write_wav(path,y):
    path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),'wb') as out:
        out.setparams((1,2,RATE,0,'NONE','not compressed'))
        out.writeframes(np.round(y*32767).astype('<i2').tobytes())


def main(only=None):
    DEST.mkdir(parents=True,exist_ok=True)
    manifest=[]
    previous_path=DEST.parent.parent/'sfx_manifest.json'
    previous=json.loads(previous_path.read_text(encoding='utf-8')) if previous_path.exists() else []
    previous_by_id={r['id']:r for r in previous}
    for c in CUES:
        if only and c['id'] not in only:
            continue
        prior=previous_by_id.get(c['id'])
        if prior and prior.get('timbre_revision')=='skill-clarity-v5':
            path=ROOT/prior['path']
            if path.exists() and hashlib.sha256(path.read_bytes()).hexdigest()==prior['sha256']:
                manifest.append(prior); continue
        # 신규 스킬 7종도 #284 후속에서 ReportSound로 연결했다. 기능이 아직 없는 음원이 생기면 여기에 ID 조각을 적는다.
        planned = ()
        c['status'] = '음원 준비 / 기능 구현 후 연결' if any(p in c['id'] for p in planned) else '현재 기능에 연결'
        if c['family'] in ('warden_impact', 'warden_warning', 'inspector_impact', 'inspector_warning', 'hunter_impact', 'hunter_warning'):
            c['status'] = '전용 클립 준비 / B 연결 확인 대기'
        y=synth(c); path=DEST/(c['id']+'.wav');write_wav(path,y)
        if c['id'] in LEGACY:write_wav(ROOT/'Assets/_Project/Audio'/LEGACY[c['id']],y)
        # Stable GUIDs and PCM import. Existing legacy .meta/GUIDs stay intact.
        meta=Path(str(path)+'.meta')
        if not meta.exists():
            template=(ROOT/'Assets/_Project/Audio/UI/GameScreens/SoulSFX_UI_Move_v1.wav.meta').read_text()
            import re
            guid=hashlib.md5(('SoulSfx.v2.'+c['id']).encode()).hexdigest()
            template=re.sub(r'guid: \w+', 'guid: '+guid,template,count=1)
            template=template.replace('normalize: 1','normalize: 0').replace('compressionFormat: 1','compressionFormat: 0')
            meta.write_text('\n'.join(line.rstrip() for line in template.splitlines())+'\n',encoding='utf-8')
        power=np.abs(np.fft.rfft(y))**2; freq=np.fft.rfftfreq(len(y),1/RATE)
        high=float(power[freq>4000].sum()/max(power.sum(),1e-15))
        assert high<.15 and np.max(np.abs(y))<.43 and np.isfinite(y).all(),c['id']
        manifest.append({**{k:v for k,v in c.items() if k!='revision'},'path':str(path.relative_to(ROOT)).replace('\\','/'),
            'source':'SOUL SHIFT 자체 제작 — Codex 절차적 합성 (외부 샘플·녹음·모델 미사용)',
            'timbre_revision':'basic-light-v4' if c['id'] in BASIC_ATTACKS else c.get('revision','light-crisp-v3'),
            'rms_dbfs':round(float(20*np.log10(np.sqrt(np.mean(y*y)))),2),
            'peak_dbfs':round(float(20*np.log10(np.max(np.abs(y)))),2),
            'energy_above_4khz':round(high,8),'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
    # 다른 생성기(#427/#566)의 클립 행도 전체 재생성에서 유지한다.
    if (DEST.parent.parent/'sfx_manifest.json').exists():
        existing = json.loads((DEST.parent.parent/'sfx_manifest.json').read_text(encoding='utf-8'))
        replacements = {row['id']: row for row in manifest}
        manifest = [replacements.pop(row['id'],row) for row in existing] + list(replacements.values())
    (DEST.parent.parent/'sfx_manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    with (DEST.parent.parent/'sfx_manifest.csv').open('w',encoding='utf-8-sig',newline='') as out:
        writer=csv.DictWriter(out,fieldnames=manifest[0].keys());writer.writeheader();writer.writerows(manifest)
    rows='\n'.join('<tr><td>'+html.escape(c['label'])+'</td><td>'+html.escape(c['id'])+'</td><td>'+c['status']+'</td><td><button data-cue="'+c['id']+'">듣기</button></td></tr>' for c in manifest)
    preview='''<!doctype html><html lang="ko"><meta charset="utf-8"><title>SOUL SHIFT 효과음 미리듣기</title>
<style>body{font:15px system-ui;background:#172022;color:#dbe6df;max-width:1100px;margin:40px auto;padding:0 20px}header{position:sticky;top:0;background:#172022;padding:12px 0}h1{font-size:26px}input{padding:10px;width:65%}table{border-collapse:collapse;width:100%;margin-top:20px}td,th{border-bottom:1px solid #40504b;text-align:left;padding:10px}button{padding:7px 16px;cursor:pointer}audio{width:100%;margin-top:10px}small{color:#b9c9c0}</style>
<header><h1>SOUL SHIFT · 기본 공격 가벼운 v4 · 107종</h1><p>출처: 프로젝트 자체 제작 / Codex 절차적 합성. 외부 샘플·녹음·음원 생성 모델 미사용.</p>
<p>UI·결과·아이템·빙의·전투·스킬·보스·환경음. 한 번에 한 소리만 재생합니다. 게임 속 최종 음량과는 다릅니다.</p>
<input id="search" placeholder="이름 또는 ID 검색"><p id="now">듣기 버튼을 누르세요.</p><audio id="player" controls></audio></header>
<table><thead><tr><th>용도</th><th>음원 ID</th><th>연결 상태</th><th>미리듣기</th></tr></thead><tbody>'''+rows+'''</tbody></table>
<script>const player=document.querySelector('#player');player.volume=.55;document.querySelectorAll('button[data-cue]').forEach(b=>b.onclick=()=>{player.src='Resources/SoulSfx/'+b.dataset.cue+'.wav?v=skill-clarity-v5';document.querySelector('#now').textContent=b.closest('tr').cells[0].textContent;player.play()});const search=document.querySelector('#search');function filter(){document.querySelectorAll('tbody tr').forEach(r=>r.hidden=!r.textContent.toLowerCase().includes(search.value.toLowerCase()))}search.oninput=filter;search.value='skill.';filter();</script></html>'''
    if not only or any(c['id'] in only for c in CUES if c['family'] in ('warden_impact', 'warden_warning', 'inspector_impact', 'inspector_warning')):
        preview = preview.replace('107종', str(len(manifest))+'종')
        (DEST.parent.parent/'preview.html').write_text(preview,encoding='utf-8')
    print(f'{len(only) if only else len(manifest)} original cues built; spectral/peak checks PASS')


if __name__=='__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--only', nargs='+', choices=[c['id'] for c in CUES], help='지정한 ID만 WAV와 목록에서 갱신한다.')
    main(set(parser.parse_args().only or []))
