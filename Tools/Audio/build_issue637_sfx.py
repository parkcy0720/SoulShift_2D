"""SOUL SHIFT #637 추가 효과음 6종. Python 3 + NumPy, 외부 음원·샘플·녹음·생성 모델 없음.

만드는 것(자기 WAV·.meta·manifest 행만 갱신하고 나머지는 보존한다):
  shop.open / shop.hover / shop.purchase  — 상점 열기·커서 올림·구매 [27-26]
  map.lava_sizzle                         — 용암 치이익 [27-21]
  map.plate_step                          — 발판 밟기 [26]
  death.slow                              — 사망 슬로우 [27-22]

재생성: python Tools/Audio/build_issue637_sfx.py [--only ID ...]
같은 ID는 같은 시드(SHA-256)라 항상 같은 파일이 나온다.
"""
from pathlib import Path
import argparse
import csv
import hashlib
import html
import json
import re
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Project/Audio'
DEST = AUDIO / 'Resources/SoulSfx'
RATE = 44100
REVISION = 'issue637-v1'
SOURCE = 'SOUL SHIFT 자체 제작 — Codex 절차적 합성 (외부 샘플·녹음·모델 미사용)'
STATUS = '#637 이벤트 연결 / 청취 확인 대기'

# id: (라벨, family, 길이(초), 목표 RMS, 목표 Peak)
CUES = {
    'shop.open': ('상점 열기', 'shop', .42, .070, .32),
    'shop.hover': ('상점 상품 커서 올림', 'shop', .10, .050, .24),
    'shop.purchase': ('상점 구매', 'shop', .62, .080, .36),
    'map.lava_sizzle': ('용암 치이익', 'map_hazard', .80, .056, .32),
    'map.plate_step': ('발판 밟기', 'map_effect', .46, .080, .36),
    'death.slow': ('사망 슬로우', 'presentation', 1.15, .075, .40),
}


def rng_for(cue_id):
    return np.random.default_rng(int.from_bytes(hashlib.sha256((REVISION + cue_id).encode()).digest()[:8], 'little'))


def noise(rng, count, low, high):
    freq = np.fft.rfftfreq(count, 1 / RATE)
    filt = 1 / (1 + (freq / high) ** 8)
    filt *= 1 - 1 / (1 + (freq / low) ** 8)
    y = np.fft.irfft(np.fft.rfft(rng.standard_normal(count)) * filt, count)
    return y / max(float(np.sqrt(np.mean(y * y))), 1e-9)


def lowpass(y, cutoff, order=4):
    freq = np.fft.rfftfreq(len(y), 1 / RATE)
    return np.fft.irfft(np.fft.rfft(y) / (1 + (freq / cutoff) ** (2 * order)), len(y))


def tone(t, at, freq, gain=1.0, decay=.12, attack=.004, partials=((1, 1.0),)):
    """at 시각에 시작하는 감쇠 음. partials는 (배수, 상대 음량)."""
    u = np.maximum(0, t - at)
    env = (t >= at) * (1 - np.exp(-u / attack)) * np.exp(-u / decay)
    return sum(env * gain * g * np.sin(2 * np.pi * freq * m * u) for m, g in partials)


def synth(cue_id, seconds):
    n = round(seconds * RATE)
    t = np.arange(n) / RATE
    rng = rng_for(cue_id)
    bell = ((1, 1.0), (2.76, .35), (5.4, .12))  # 비정수배 배음(맑은 금속·유리 느낌)

    if cue_id == 'shop.open':
        # 문고리 "딸깍" + 상승하는 두 음(D5→A5): 가볍게 열리는 느낌
        click = noise(rng, n, 900, 3200) * np.exp(-t / .012) * .22
        y = click + tone(t, 0, 310, .5, .035)
        y += tone(t, .07, 587.3, .36, .17, partials=bell)
        y += tone(t, .17, 880.0, .30, .20, partials=bell)
    elif cue_id == 'shop.hover':
        # 아주 짧고 높은 "틱": 자주 들리므로 작고 짧게(이동음 ui.move보다 높고 짧다)
        y = tone(t, 0, 1318.5, 1.0, .022, .002, partials=((1, 1.0), (2.76, .25)))
        y += noise(rng, n, 1500, 3600) * np.exp(-t / .006) * .10
    elif cue_id == 'shop.purchase':
        # 동전 두 번 "찰랑" + 낮은 확인 화음. 코인 획득음(0.23초)보다 길고 풍부하다
        coin = ((1, 1.0), (2.0, .45), (2.76, .30))
        y = tone(t, 0, 1174.7, .55, .13, .003, coin) + tone(t, .075, 1568.0, .55, .16, .003, coin)
        y += noise(rng, n, 1800, 3600) * (np.exp(-t / .02) + .7 * np.exp(-np.maximum(0, t - .075) / .02) * (t >= .075)) * .05
        y += tone(t, .16, 523.25, .38, .26, partials=((1, 1.0), (2.0, .3))) + tone(t, .16, 784.0, .30, .26, partials=((1, 1.0), (2.0, .25)))
    elif cue_id == 'map.lava_sizzle':
        # 뜨거운 곳에 닿는 "치이익": 대역 제한 잡음 + 불규칙 탁탁거림 + 낮은 기포
        body = np.minimum(1, t / .02) * np.where(t < .30, 1.0, np.exp(-(t - .30) / .20)) * (.82 + .18 * np.sin(2 * np.pi * 19 * t))
        hiss = noise(rng, n, 1100, 3700) * body
        crackle = np.zeros(n)
        for at in np.sort(rng.uniform(.01, .62, 22)):
            crackle += tone(t, at, rng.uniform(900, 2300), rng.uniform(.25, .7), .007, .0008)
        y = .28 * hiss + .18 * crackle
        y += tone(t, 0, 96, .30, .10, .006)
        for at, f in [(.11, 330), (.27, 270), (.42, 210)]:  # 보글거리는 기포
            y += tone(t, at, f, .10, .035, .004) * (1 + 0 * t)
    elif cue_id == 'map.plate_step':
        # "딸깍" 눌리는 돌판 + 낮은 쿵 + "어이쿠!" 하고 올라가는 경고음
        click = noise(rng, n, 700, 3000) * np.exp(-t / .014) * .30
        y = click + tone(t, 0, 138, .75, .075, .003) + tone(t, .055, 92, .45, .10, .004)
        slide_start, slide_len = .09, .10
        u = np.clip(t - slide_start, 0, None)
        freq = 620 + (1040 - 620) * np.clip(u / slide_len, 0, 1)
        phase = 2 * np.pi * np.cumsum(freq) / RATE
        gate = (t >= slide_start) * (1 - np.exp(-u / .004)) * np.exp(-u / .17)
        y += .42 * gate * (np.sin(phase) + .30 * np.sin(2 * phase))
        y += .20 * tone(t, .27, 1040, 1.0, .09, .004, ((1, 1.0), (2, .25)))  # 짧은 메아리
    elif cue_id == 'death.slow':
        # 시간이 늘어지는 느낌: 낮은 쿵 + 음높이가 내려가는 테이프 정지 음 + 점점 닫히는 필터
        thump = tone(t, 0, 66, 1.0, .20, .004) + noise(rng, n, 50, 420) * np.exp(-t / .13) * .30
        freq = 64 + 360 * np.exp(-t / .55)
        phase = 2 * np.pi * np.cumsum(freq) / RATE
        wob = .72 + .28 * np.sin(2 * np.pi * np.cumsum(14 * np.exp(-t / .45) + 2.2) / RATE)
        sweep = np.exp(-t / .55) * (1 - np.exp(-t / .03)) * wob * (np.sin(phase) + .35 * np.sin(2 * phase) + .12 * np.sin(3 * phase))
        raw = thump + .42 * sweep + noise(rng, n, 200, 2400) * .05 * np.exp(-t / .30)
        w = np.clip(t / seconds, 0, 1)  # 필터를 3단계로 닫는다
        y = (1 - np.clip(w * 2, 0, 1)) * lowpass(raw, 2600) + np.clip(w * 2, 0, 1) * lowpass(raw, 900)
        y = (1 - np.clip(w * 2 - 1, 0, 1)) * y + np.clip(w * 2 - 1, 0, 1) * lowpass(raw, 380)
    else:
        raise KeyError(cue_id)

    dry = y.copy()
    for delay, gain in [(.027, .10), (.061, .05)]:  # 아주 짧은 반사
        k = round(delay * RATE)
        if k < n:
            y[k:] += dry[:-k] * gain
    y = lowpass(y, 4200, 5)
    y -= y.mean()
    fade = round(min(.04, seconds * .25) * RATE)
    y[-fade:] *= np.cos(np.linspace(0, np.pi / 2, fade)) ** 2
    _, _, _, rms, peak = CUES[cue_id]
    y *= min(rms / max(float(np.sqrt(np.mean(y * y))), 1e-9), peak / max(float(abs(y).max()), 1e-9))
    y[0] = y[-1] = 0
    return y


def measure(y):
    energy = abs(np.fft.rfft(y)) ** 2
    freq = np.fft.rfftfreq(len(y), 1 / RATE)
    high = float(energy[freq > 4000].sum() / max(float(energy.sum()), 1e-12))
    return float(np.sqrt(np.mean(y * y))), float(abs(y).max()), high


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--only', nargs='*', help='만들 ID. 비우면 6개 모두.')
    args = parser.parse_args()
    ids = args.only or list(CUES)
    unknown = [i for i in ids if i not in CUES]
    if unknown:
        raise SystemExit('알 수 없는 ID: ' + ', '.join(unknown))

    rows = json.loads((AUDIO / 'sfx_manifest.json').read_text(encoding='utf-8-sig'))
    existing = {row['id']: row for row in rows}
    template = (DEST / 'hazard.furnace.wav.meta').read_text(encoding='utf-8-sig')
    for cue_id in ids:
        label, family, seconds, _, _ = CUES[cue_id]
        y = synth(cue_id, seconds)
        rms, peak, high = measure(y)
        assert np.isfinite(y).all() and .01 < peak <= .42 and high < .15 and rms > .005, (cue_id, rms, peak, high)
        path = DEST / (cue_id + '.wav')
        with wave.open(str(path), 'wb') as f:
            f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
            f.writeframes(np.round(y * 32767).astype('<i2').tobytes())
        meta = Path(str(path) + '.meta')
        if not meta.exists():
            guid = hashlib.md5(('SoulShiftIssue637/' + cue_id).encode()).hexdigest()
            meta.write_text(re.sub(r'guid: [a-f0-9]+', 'guid: ' + guid, template, count=1), encoding='utf-8')
        # 이미 있는 행이면 자리를 유지한 채 값만 바꾼다.
        existing[cue_id] = dict(
            id=cue_id, label=label, family=family, seconds=seconds, pitch=0, stages=1, status=STATUS,
            path=str(path.relative_to(ROOT)).replace('\\', '/'), source=SOURCE, timbre_revision=REVISION,
            rms_dbfs=round(20 * np.log10(rms), 2), peak_dbfs=round(20 * np.log10(peak), 2),
            energy_above_4khz=round(high, 8), sha256=hashlib.sha256(path.read_bytes()).hexdigest())
        print(f'{cue_id:18s} {seconds:.2f}s rms {20 * np.log10(rms):6.1f} dBFS peak {20 * np.log10(peak):6.1f} dBFS >4kHz {high:.4f}')

    rows = list(existing.values())
    (AUDIO / 'sfx_manifest.json').write_text(json.dumps(rows, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    with (AUDIO / 'sfx_manifest.csv').open('w', encoding='utf-8-sig', newline='') as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator='\n')
        writer.writeheader(); writer.writerows(rows)
    preview = AUDIO / 'preview.html'
    if preview.exists():
        page = preview.read_text(encoding='utf-8')
        table = '\n'.join('<tr><td>' + html.escape(r['label']) + '</td><td>' + html.escape(r['id']) + '</td><td>'
                          + html.escape(r['status']) + '</td><td><button data-cue="' + html.escape(r['id']) + '">듣기</button></td></tr>' for r in rows)
        page = re.sub(r'<tbody>.*?</tbody>', lambda _: '<tbody>' + table + '</tbody>', page, flags=re.S)
        page = re.sub(r'\d+종</h1>', str(len(rows)) + '종</h1>', page)
        preview.write_text(page, encoding='utf-8')
    print(f'{len(ids)}개 생성. 다른 manifest 행과 WAV는 보존했다(총 {len(rows)}행).')


if __name__ == '__main__':
    main()
