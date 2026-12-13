"""SOUL SHIFT boss pattern warning / hit sounds (#566, #372). Python 3 + NumPy only. DRAFT sounds.

Same rules as build_sfx.py: no recordings, downloaded samples, pretrained audio models or third-party audio.
Pure procedural synthesis, reproducible seed per cue (SHA-256 of the cue ID), 44.1 kHz mono PCM16.

build_sfx.py rebuilds the original 107 cues and rewrites the whole manifest, which would drop the two
#427 stack sounds that are not part of it. So the boss clips live in this separate script: it writes only
its own WAV/.meta files and appends/replaces ONLY its own rows in sfx_manifest.csv / sfx_manifest.json.

Run from any directory:
    python Tools/Audio/build_boss_sfx.py                        # leap landing (#554) cues only: the two this script still owns
    python Tools/Audio/build_boss_sfx.py --only boss.charge_hit  # any other cue IDs, listed explicitly
The 14 other boss warning sounds were replaced by dedicated clips (#579). Rebuilding them here would turn them back
into drafts, so --only refuses those IDs unless --include-replaced-warnings is passed.
All of these are first-draft sounds that still need a real listening pass (see Audio/README_SFX.md).
"""
import argparse
from pathlib import Path
import csv
import hashlib
import json
import re
import sys
import wave
import numpy as np

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Project/Audio'
DEST = AUDIO / 'Resources/SoulSfx'
RATE = 44100
REVISION = 'boss-sfx-draft-v1'
SOURCE = 'SOUL SHIFT 자체 제작 — 절차적 합성 초안 (외부 샘플·녹음·모델 미사용, 청취 확인 필요)'


# ── 합성 도구 ──────────────────────────────────────────────
def rng_for(cue_id):
    seed = int.from_bytes(hashlib.sha256(cue_id.encode()).digest()[:8], 'little')
    return np.random.default_rng(seed)


def noise(rng, n, lo=60, hi=3000):
    """대역 제한 잡음(표준편차 1)."""
    freqs = np.fft.rfftfreq(n, 1 / RATE)
    spectrum = np.fft.rfft(rng.standard_normal(n))
    shape = (1 / (1 + (freqs / hi) ** 6)) * (1 - 1 / (1 + (freqs / lo) ** 4))
    y = np.fft.irfft(spectrum * shape, n)
    return y / max(np.std(y), 1e-9)


def sweep(t, f0, f1, curve=1.0):
    """f0→f1로 움직이는 사인(곡선 curve: 1=선형, <1=빨리 도달)."""
    dur = t[-1] if t[-1] > 0 else 1
    x = np.clip(t / dur, 0, 1) ** curve
    f = f0 + (f1 - f0) * x
    return np.sin(2 * np.pi * np.cumsum(f) / RATE)


def adsr(t, attack, decay):
    return (1 - np.exp(-t / max(attack, 1e-4))) * np.exp(-t / max(decay, 1e-3))


def at(t, onset):
    """onset 이후의 시간(이전은 0)과 활성 마스크."""
    return np.maximum(0, t - onset), (t >= onset)


def saturate(x, drive):
    return np.tanh(x * drive) / np.tanh(drive)


def clink(t, onset, base, decay=.12, amp=1.0):
    """금속 사슬 부딪힘: 비정수배 공명."""
    u, on = at(t, onset)
    y = sum(np.sin(2 * np.pi * base * r * u) * np.exp(-u / (decay / (1 + .8 * k))) / (1 + k) for k, r in enumerate((1, 2.76, 5.4, 8.9)))
    return amp * y * on * (1 - np.exp(-u / .0008))


def thump(t, onset, f0, f1, decay=.14, amp=1.0):
    """저음 쿵: 피치가 빠르게 떨어지는 사인."""
    u, on = at(t, onset)
    f = f1 + (f0 - f1) * np.exp(-u / .045)
    return amp * np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-u / decay) * on * (1 - np.exp(-u / .002))


def burst(rng, t, onset, decay, lo, hi, amp=1.0):
    u, on = at(t, onset)
    return amp * noise(rng, len(t), lo, hi) * np.exp(-u / decay) * on * (1 - np.exp(-u / .0015))


def whisper(rng, t, lo=700, hi=1900, rate=5.5, amp=1.0):
    """속삭임: 포먼트 대역 잡음에 느린 떨림."""
    return amp * noise(rng, len(t), lo, hi) * (.55 + .45 * np.sin(2 * np.pi * rate * t + 1.3)) ** 2


def swell(t, dur, power=2.0):
    return np.clip(t / dur, 0, 1) ** power


# ── 예고음 15종(낮은 경고음, 사냥꾼 계열은 왜곡·속삭임·저음) ──────────────
def w_chain_charge(rng, t):       # 사냥꾼: 낮아지다 솟는 왜곡 저음
    return saturate(sweep(t, 70, 150, .8), 3) * swell(t, t[-1], 1.2) * .8 + whisper(rng, t, 600, 1600, 7) * .25 * swell(t, t[-1])

def w_soul_absorb(rng, t):        # 사냥꾼: 빨려드는 하강 + 속삭임
    return saturate(sweep(t, 240, 62, .7), 2.5) * (.4 + .6 * swell(t, t[-1], 1.5)) * .7 + whisper(rng, t, 500, 1700, 4.5) * .45 * swell(t, t[-1], 1.0)

def w_spiral_barrage(rng, t):     # 사냥꾼: 도는 떨림 저음
    y = saturate(np.sin(2 * np.pi * 88 * t), 3) * (.55 + .45 * np.sin(2 * np.pi * 9 * t)) * .8
    return y * swell(t, t[-1], .7) + whisper(rng, t, 800, 2000, 9) * .3

def w_shadow_clone(rng, t):       # 사냥꾼: 어긋난 두 저음(맥놀이) + 거꾸로 부푸는 잡음
    y = (np.sin(2 * np.pi * 82 * t) + np.sin(2 * np.pi * 87.5 * t) + .4 * np.sin(2 * np.pi * 164 * t)) * .45
    return saturate(y, 2.2) * swell(t, t[-1], .9) + whisper(rng, t, 400, 1400, 3) * .4 * swell(t, t[-1], 2.2)

def w_soul_bomb(rng, t):          # 사냥꾼: 빨라지는 심장박동 + 속삭임
    y = 0
    for i, o in enumerate((0, .22, .42, .58, .72, .84)):
        y = y + thump(t, o, 85, 48, .09, .7 + .06 * i)
    return saturate(y, 1.8) + whisper(rng, t, 600, 1800, 6) * .3 * swell(t, t[-1], 1.4)

def w_chain_pull(rng, t):         # 집행관: 빨라지는 사슬 당김
    y = 0
    for i, o in enumerate((0, .1, .19, .27, .34, .4)):
        y = y + clink(t, o, 430 + 25 * i, .09, .5 + .08 * i)
    return y + thump(t, 0, 78, 52, .25, .6)

def w_chain_sweep(rng, t):        # 집행관: 휘두르는 바람 + 끝의 사슬 소리
    air = noise(rng, len(t), 300, 1400) * np.sin(np.pi * np.clip(t / (t[-1] * .75), 0, 1)) ** 2
    return air * .8 + clink(t, t[-1] * .62, 380, .14, .6) + thump(t, 0, 70, 50, .3, .35)

def w_ground_slam(rng, t):        # 집행관: 올라가는 진동 + 무거운 맥박
    rumble = sweep(t, 42, 78, 1.0) * swell(t, t[-1], 1.3) * .9
    return saturate(rumble, 2) + thump(t, t[-1] * .5, 70, 45, .16, .5) + thump(t, t[-1] * .75, 74, 46, .18, .7)

def w_chain_fence(rng, t):        # 집행관: 네 번 걸리는 사슬 + 낮은 울림
    y = 0
    for i, o in enumerate((0, .13, .26, .39)):
        y = y + clink(t, o, 320 + 40 * i, .15, .55)
    return y + np.sin(2 * np.pi * 92 * t) * swell(t, t[-1], .8) * .35

def w_chain_march(rng, t):        # 집행관: 박자 있는 발구름 + 사슬
    y = 0
    for i, o in enumerate((0, .17, .34, .51)):
        y = y + thump(t, o, 82, 54, .1, .8) + clink(t, o + .05, 300, .09, .3)
    return y

def w_leap_landing(rng, t):       # 집행관: 웅크리는 저음 + 솟구치는 바람 + 낙하 직전 하강음
    air = noise(rng, len(t), 250, 1500) * np.sin(np.pi * np.clip(t / t[-1], 0, 1)) ** 2
    return air * .55 + sweep(t, 70, 190, .6) * swell(t, t[-1] * .6, 1.2) * np.exp(-np.maximum(0, t - t[-1] * .6) / .08) * .7 + thump(t, 0, 66, 46, .2, .45)

def w_tracking_beam(rng, t):      # 감찰관: 떨리며 오르는 충전음
    vib = 1 + .02 * np.sin(2 * np.pi * 11 * t)
    return sweep(t, 260, 780, .9) * vib * swell(t, t[-1], 1.0) * .6 + np.sin(2 * np.pi * 130 * t) * .3 * swell(t, t[-1], .6)

def w_watcher_eyes(rng, t):       # 감찰관: 깜빡이는 두 번 울림(살짝 어긋남)
    y = 0
    for o, f in ((0, 392), (.2, 415)):
        u, on = at(t, o)
        y = y + (np.sin(2 * np.pi * f * u) + .5 * np.sin(2 * np.pi * f * 2.01 * u)) * adsr(u, .01, .09) * on
    return y * .6 + np.sin(2 * np.pi * 98 * t) * swell(t, t[-1], .5) * .35

def w_teleport(rng, t):           # 감찰관: 급강하 + 흔들리는 잡음
    flutter = .6 + .4 * np.sin(2 * np.pi * 24 * t)
    return sweep(t, 900, 140, .6) * .5 * np.exp(-t / (t[-1] * .8)) + noise(rng, len(t), 500, 2500) * flutter * .35 * np.exp(-t / (t[-1] * .6))

def w_homing_barrage(rng, t):     # 감찰관: 빨라지는 똑딱임
    y = 0; o = 0.0; gap = .14
    while o < t[-1] * .85:
        u, on = at(t, o)
        y = y + np.sin(2 * np.pi * 540 * u) * np.exp(-u / .03) * on * .6
        o += gap; gap *= .82
    return y + np.sin(2 * np.pi * 110 * t) * swell(t, t[-1], .7) * .35

def w_prism_cross(rng, t):        # 감찰관: 넷으로 갈라지며 오르는 화음
    y = 0
    for k, f in enumerate((220, 277, 330, 415)):
        y = y + np.sin(2 * np.pi * f * t) * swell(t - k * .06, t[-1] - k * .06, 1.2) * (.55 - .06 * k)
    return y * (1 + .1 * np.sin(2 * np.pi * 7 * t)) + np.sin(2 * np.pi * 110 * t) * .3 * swell(t, t[-1], .8)


# ── 타격음 16종(섬광 + 폭발, 짧게) ──────────────────────────
def hit(rng, t, boom=(70, 45), boom_decay=.16, boom_amp=1.0, flash=(.012, 1200, 3200, .7),
        ring=None, crackle=0.0, drag=None):
    """flash=(감쇠, 대역 하한, 상한, 크기) 섬광 잡음, ring=(기본음, 감쇠, 크기, 'metal'|'glass'|'tone')."""
    y = thump(t, 0, boom[0], boom[1], boom_decay, boom_amp)
    y = y + burst(rng, t, 0, flash[0], flash[1], flash[2], flash[3])
    if ring:
        f, d, a, kind = ring
        ratios = {'metal': (1, 2.76, 5.4), 'glass': (1, 2.0, 3.01), 'tone': (1, 1.5, 2.0)}[kind]
        y = y + sum(np.sin(2 * np.pi * f * r * t) * np.exp(-t / (d / (1 + .6 * k))) / (1 + k) for k, r in enumerate(ratios)) * a * (1 - np.exp(-t / .001))
    if crackle:
        y = y + burst(rng, t, .03, .09, 1500, 3000, crackle) * (rng.random(len(t)) > .8)
    if drag:
        y = y + noise(rng, len(t), 200, 1300) * np.exp(-t / drag) * .4
    return y

H = {
    'boss.chain_charge_hit': (.42, dict(boom=(62, 40), boom_decay=.2, flash=(.02, 400, 1800, .8), crackle=.2)),
    'boss.radial_hit': (.25, dict(boom=(150, 100), boom_decay=.05, boom_amp=.4, flash=(.01, 1500, 3400, .5), ring=(520, .09, .5, 'metal'))),
    'boss.shockwave_hit': (.55, dict(boom=(55, 34), boom_decay=.3, boom_amp=1.2, flash=(.03, 200, 1200, .6))),
    'boss.soul_absorb_hit': (.28, dict(boom=(105, 70), boom_decay=.09, boom_amp=.55, flash=(.03, 500, 1700, .45), drag=.1)),
    'boss.spiral_barrage_hit': (.2, dict(boom=(190, 120), boom_decay=.04, boom_amp=.45, flash=(.008, 1600, 3300, .7), ring=(330, .06, .3, 'tone'))),
    'boss.shadow_clone_hit': (.32, dict(boom=(110, 70), boom_decay=.09, boom_amp=.5, flash=(.012, 1000, 3200, .6), drag=.12, ring=(210, .1, .3, 'tone'))),
    'boss.soul_bomb_hit': (.6, dict(boom=(60, 34), boom_decay=.32, boom_amp=1.2, flash=(.04, 300, 2600, .9), crackle=.35)),
    'boss.chain_pull_hit': (.36, dict(boom=(95, 60), boom_decay=.1, boom_amp=.7, flash=(.012, 1200, 3000, .5), ring=(400, .16, .6, 'metal'))),
    'boss.chain_sweep_hit': (.32, dict(boom=(110, 70), boom_decay=.08, boom_amp=.5, flash=(.02, 900, 3200, .7), ring=(360, .12, .5, 'metal'), drag=.1)),
    'boss.ground_slam_hit': (.55, dict(boom=(58, 36), boom_decay=.28, boom_amp=1.2, flash=(.025, 250, 1500, .7), crackle=.15)),
    'boss.leap_landing_hit': (.5, dict(boom=(62, 38), boom_decay=.24, boom_amp=1.1, flash=(.022, 250, 1700, .75), crackle=.2, ring=(280, .1, .3, 'metal'))),
    'boss.chain_march_hit': (.36, dict(boom=(76, 48), boom_decay=.14, boom_amp=1.0, flash=(.015, 300, 1500, .5), ring=(300, .08, .25, 'metal'))),
    'boss.tracking_beam_hit': (.26, dict(boom=(120, 90), boom_decay=.06, boom_amp=.4, flash=(.06, 1500, 3300, .7), ring=(620, .12, .35, 'tone'), crackle=.3)),
    'boss.watcher_eyes_hit': (.22, dict(boom=(160, 110), boom_decay=.04, boom_amp=.35, flash=(.008, 1800, 3400, .5), ring=(700, .1, .45, 'glass'))),
    'boss.teleport_hit': (.3, dict(boom=(100, 62), boom_decay=.08, boom_amp=.6, flash=(.015, 1300, 3300, .8), drag=.08)),
    'boss.homing_barrage_hit': (.22, dict(boom=(170, 100), boom_decay=.05, boom_amp=.4, flash=(.012, 900, 2800, .6), crackle=.3)),
    'boss.prism_cross_hit': (.38, dict(boom=(90, 60), boom_decay=.1, boom_amp=.5, flash=(.015, 1500, 3400, .6), ring=(540, .2, .55, 'glass'))),
}

W = {  # id: (길이 초, 합성 함수)
    'boss.warning.chain_charge': (.7, w_chain_charge),
    'boss.warning.soul_absorb': (.8, w_soul_absorb),
    'boss.warning.spiral_barrage': (.7, w_spiral_barrage),
    'boss.warning.shadow_clone': (.7, w_shadow_clone),
    'boss.warning.soul_bomb': (.95, w_soul_bomb),
    'boss.warning.chain_pull': (.55, w_chain_pull),
    'boss.warning.chain_sweep': (.6, w_chain_sweep),
    'boss.warning.ground_slam': (.8, w_ground_slam),
    'boss.warning.chain_fence': (.6, w_chain_fence),
    'boss.warning.chain_march': (.7, w_chain_march),
    'boss.warning.leap_landing': (.75, w_leap_landing),
    'boss.warning.tracking_beam': (.65, w_tracking_beam),
    'boss.warning.watcher_eyes': (.6, w_watcher_eyes),
    'boss.warning.teleport': (.45, w_teleport),
    'boss.warning.homing_barrage': (.7, w_homing_barrage),
    'boss.warning.prism_cross': (.75, w_prism_cross),
}

LABELS = {
    'chain_charge': '쇠사슬 돌진', 'soul_absorb': '영혼 흡수', 'spiral_barrage': '나선 탄막', 'shadow_clone': '그림자 분신',
    'soul_bomb': '영혼 폭탄', 'chain_pull': '사슬 당김', 'chain_sweep': '사슬 휩쓸기', 'ground_slam': '내려찍기',
    'chain_fence': '사슬 울타리', 'chain_march': '사슬 행진', 'leap_landing': '도약 착지', 'tracking_beam': '추적 광선', 'watcher_eyes': '감시자의 눈',
    'teleport': '순간이동', 'homing_barrage': '유도 탄막', 'prism_cross': '프리즘 십자', 'radial': '방사형', 'shockwave': '충격파',
}


def finish(y, cue_id, kind, cutoff):
    """저역 통과·페이드·정규화. 4kHz 위 에너지가 15% 미만이 되도록 컷오프를 낮춘다."""
    n = len(y)
    for _ in range(8):
        freq = np.fft.rfftfreq(n, 1 / RATE)
        z = np.fft.irfft(np.fft.rfft(y) / (1 + (freq / cutoff) ** 10), n)
        power = np.abs(np.fft.rfft(z)) ** 2
        if power[freq > 4000].sum() / max(power.sum(), 1e-15) < .12:
            break
        cutoff *= .85
    z = z - z.mean()
    front = min(round(.002 * RATE), n // 4)
    tail = min(round(.03 * RATE), n // 4)
    z[:front] *= np.sin(np.linspace(0, np.pi / 2, front)) ** 2
    z[-tail:] *= np.cos(np.linspace(0, np.pi / 2, tail)) ** 2
    target = .10 if kind == 'warning' else .12   # 예고음은 일반 효과음(0.09)보다 조금 크게
    z *= min(target / max(np.sqrt(np.mean(z * z)), 1e-9), .42 / max(np.max(np.abs(z)), 1e-9))
    z[0] = z[-1] = 0
    return z


def synth(cue_id):
    if cue_id in W:
        seconds, fn = W[cue_id]
        n = round(RATE * seconds); t = np.arange(n) / RATE
        return finish(fn(rng_for(cue_id), t), cue_id, 'warning', 5200), seconds, 'warning'
    seconds, params = H[cue_id]
    n = round(RATE * seconds); t = np.arange(n) / RATE
    return finish(hit(rng_for(cue_id), t, **params), cue_id, 'hit', 6000), seconds, 'hit'


def label(cue_id, kind):
    key = cue_id.split('.')[-1]
    key = key[:-4] if key.endswith('_hit') else key
    return LABELS[key] + (' 타격음(초안)' if kind == 'hit' else ' 예고음(초안)')


def write_wav(path, y):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as out:
        out.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
        out.writeframes(np.round(y * 32767).astype('<i2').tobytes())


def ensure_meta(path, cue_id):
    meta = Path(str(path) + '.meta')
    if meta.exists():
        return
    template = (AUDIO / 'UI/GameScreens/SoulSFX_UI_Move_v1.wav.meta').read_text()
    guid = hashlib.md5(('SoulSfx.v2.' + cue_id).encode()).hexdigest()
    template = re.sub(r'guid: \w+', 'guid: ' + guid, template, count=1)
    template = template.replace('normalize: 1', 'normalize: 0').replace('compressionFormat: 1', 'compressionFormat: 0')
    meta.write_text('\n'.join(line.rstrip() for line in template.splitlines()) + '\n', encoding='utf-8')


LEAP_IDS = ['boss.warning.leap_landing', 'boss.leap_landing_hit']  # 이 스크립트가 아직 소유한 도약 착지(#554) 음원
REPLACED_WARNINGS = [i for i in W if i not in LEAP_IDS]  # #579 전용 클립으로 교체된 예고음


def select_ids(argv=None):
    parser = argparse.ArgumentParser(description='Build boss draft cues (default: leap landing only).')
    parser.add_argument('--only', nargs='+', metavar='ID', help='cue IDs to build instead of the default leap landing pair')
    parser.add_argument('--include-replaced-warnings', action='store_true',
                        help='allow rebuilding warning sounds that #579 replaced with dedicated clips (turns them back into drafts)')
    args = parser.parse_args(argv)
    ids = args.only if args.only else list(LEAP_IDS)
    unknown = [i for i in ids if i not in W and i not in H]
    if unknown:
        parser.error('unknown cue IDs: ' + ', '.join(unknown))
    replaced = [i for i in ids if i in REPLACED_WARNINGS]
    if replaced and not args.include_replaced_warnings:
        parser.error('these warning sounds were replaced by dedicated clips (#579) and would be overwritten with drafts: '
                     + ', '.join(replaced) + ' (pass --include-replaced-warnings to rebuild them anyway)')
    return ids


def main(argv=None):
    ids = select_ids(argv)
    rows = []
    for cue_id in ids:
        y, seconds, kind = synth(cue_id)
        assert np.isfinite(y).all() and np.max(np.abs(y)) < .43, cue_id
        power = np.abs(np.fft.rfft(y)) ** 2; freq = np.fft.rfftfreq(len(y), 1 / RATE)
        high = float(power[freq > 4000].sum() / max(power.sum(), 1e-15))
        assert high < .15, (cue_id, high)
        path = DEST / (cue_id + '.wav')
        write_wav(path, y); ensure_meta(path, cue_id)
        rows.append({'id': cue_id, 'label': label(cue_id, kind), 'family': 'boss_' + kind, 'seconds': seconds,
                     'pitch': 0, 'stages': 1, 'status': '현재 기능에 연결', 'path': str(path.relative_to(ROOT)).replace('\\', '/'),
                     'source': SOURCE, 'timbre_revision': REVISION,
                     'rms_dbfs': round(float(20 * np.log10(np.sqrt(np.mean(y * y)))), 2),
                     'peak_dbfs': round(float(20 * np.log10(np.max(np.abs(y)))), 2),
                     'energy_above_4khz': round(high, 8), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
    # 기존 행은 그대로 두고 이 스크립트가 만든 ID의 행만 교체·추가한다.
    csv_path = AUDIO / 'sfx_manifest.csv'
    with csv_path.open(encoding='utf-8-sig', newline='') as f:
        reader = csv.DictReader(f); fields = reader.fieldnames; old = [r for r in reader if r['id'] not in ids]
    with csv_path.open('w', encoding='utf-8-sig', newline='') as out:
        writer = csv.DictWriter(out, fieldnames=fields); writer.writeheader()
        writer.writerows(old); writer.writerows(rows)
    json_path = AUDIO / 'sfx_manifest.json'
    data = [r for r in json.loads(json_path.read_text(encoding='utf-8')) if r['id'] not in ids]
    for r in rows:
        data.append(dict(r))
    json_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'{len(rows)} boss cues built (draft); manifest rows now {len(old) + len(rows)}; spectral/peak checks PASS')


if __name__ == '__main__':
    main()
