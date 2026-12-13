"""SOUL SHIFT original environment-attack sounds. Python3 + NumPy, no external audio.

Writes only six hazard cues and their manifest rows; preserves all other clips/metadata.
"""
from pathlib import Path
import csv
import html
import hashlib
import json
import re
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Project/Audio'
DEST = AUDIO / 'Resources/SoulSfx'
RATE = 44100
REVISION = 'hazard-vfx-v2'
SOURCE = 'SOUL SHIFT 자체 제작 — Codex 절차적 합성 (외부 샘플·녹음·음원 모델 미사용)'
PATTERNS = {'furnace': ('화로 불꽃', .65, .68), 'watch_beam': ('감시 광선', .75, .38), 'soul_rift': ('영혼 균열', .75, .65)}


def noise(rng, count, low, high):
    freq = np.fft.rfftfreq(count, 1 / RATE)
    filt = 1 / (1 + (freq / high) ** 8)
    filt *= 1 - 1 / (1 + (freq / low) ** 8)
    y = np.fft.irfft(np.fft.rfft(rng.standard_normal(count)) * filt, count)
    return y / max(float(np.sqrt(np.mean(y * y))), 1e-9)


def synth(cue_id, seconds, warning):
    n = round(seconds * RATE); t = np.arange(n) / RATE
    rng = np.random.default_rng(int.from_bytes(hashlib.sha256((REVISION + cue_id).encode()).digest()[:8], 'little'))
    air = noise(rng, n, 450, 3200); low = noise(rng, n, 55, 450)
    def hit(at, freq=85, gain=1, decay=.12):
        u = np.maximum(0, t - at)
        return (t >= at) * (1 - np.exp(-u / .003)) * np.exp(-u / decay) * gain * (.18 * air + .24 * np.sin(2 * np.pi * freq * u))
    name = cue_id.split('.')[-1]
    if warning:
        if name == 'furnace':
            y = hit(.01, 170, .45, .06) + hit(.21, 230, .28, .08) + .045 * air * np.sin(np.pi * t / seconds) ** 2
        elif name == 'watch_beam':
            y = sum(hit(at, freq, .3, .12) for at, freq in [(.01, 410), (.19, 620), (.37, 930)])
            y += .025 * air * np.sin(np.pi * t / seconds) ** 2
        else:
            y = .07 * low * np.sin(np.pi * t / seconds) ** 2 + .045 * air * (.5 + .5 * np.sin(2 * np.pi * 11 * t)) * np.exp(-t / .35)
            y += hit(.02, 125, .4, .16)
        rms, peak = .037, .27
    else:
        if name == 'furnace':
            y = hit(0, 68, 1.2, .16) + .12 * air * (1 - np.exp(-t / .007)) * np.exp(-t / .19)
            y += sum(hit(at, 190 + i * 110, .2, .035) for i, at in enumerate([.04, .09, .15, .24]))
        elif name == 'watch_beam':
            y = hit(0, 240, 1, .085)
            y += (.08 * air + .09 * np.sin(2 * np.pi * (580 * t + 32 * np.sin(2 * np.pi * 5 * t)))) * np.exp(-t / .10)
            y += .055 * np.sin(2 * np.pi * 967 * t) * np.exp(-t / .12)
        else:
            y = hit(0, 58, 1.15, .18) + hit(.022, 110, .45, .08) + hit(.057, 175, .3, .055)
            y += (.09 * low + .06 * air * (.6 + .4 * np.sin(2 * np.pi * 17 * t))) * np.exp(-t / .22)
        rms, peak = .075, .42
    dry = y.copy()
    for delay, gain in [(.039, .12), (.081, .065)]:
        k = round(delay * RATE)
        if k < n: y[k:] += dry[:-k] * gain
    freq = np.fft.rfftfreq(n, 1 / RATE)
    y = np.fft.irfft(np.fft.rfft(y) / (1 + (freq / 4200) ** 10), n)
    y -= y.mean(); k = round(.025 * RATE); y[-k:] *= np.cos(np.linspace(0, np.pi / 2, k)) ** 2
    y *= min(rms / max(np.sqrt(np.mean(y * y)), 1e-9), peak / max(abs(y).max(), 1e-9))
    y[0] = y[-1] = 0
    return y


def main():
    rows = json.loads((AUDIO / 'sfx_manifest.json').read_text(encoding='utf-8-sig'))
    existing = {row['id']: row for row in rows}
    template = (DEST / 'boss.warning.wav.meta').read_text(encoding='utf-8-sig')
    for name, (label, warn_seconds, active_seconds) in PATTERNS.items():
        for warning, seconds in [(True, warn_seconds), (False, active_seconds)]:
            cue_id = ('hazard.warning.' if warning else 'hazard.') + name
            y = synth(cue_id, seconds, warning)
            energy = abs(np.fft.rfft(y)) ** 2; freq = np.fft.rfftfreq(len(y), 1 / RATE)
            high = float(energy[freq > 4000].sum() / max(energy.sum(), 1e-12))
            assert np.isfinite(y).all() and .01 < abs(y).max() < .43 and high < .15, cue_id
            path = DEST / (cue_id + '.wav')
            with wave.open(str(path), 'wb') as f:
                f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(np.round(y * 32767).astype('<i2').tobytes())
            meta = Path(str(path) + '.meta')
            if not meta.exists():
                guid = hashlib.md5(('SoulShiftHazardV2/' + cue_id).encode()).hexdigest()
                meta.write_text(re.sub(r'guid: [a-f0-9]+', 'guid: ' + guid, template, count=1), encoding='utf-8')
            existing[cue_id] = dict(id=cue_id, label=label + (' 예고' if warning else ' 발동'), family='hazard_warning' if warning else 'hazard_impact', seconds=seconds, pitch=0, stages=1,
                status='환경 공격 이벤트 연결 / 청취 확인 대기', path=str(path.relative_to(ROOT)).replace('\\', '/'), source=SOURCE, timbre_revision=REVISION,
                rms_dbfs=round(float(20 * np.log10(np.sqrt(np.mean(y * y)))), 2), peak_dbfs=round(float(20 * np.log10(abs(y).max())), 2), energy_above_4khz=round(high, 8), sha256=hashlib.sha256(path.read_bytes()).hexdigest())
    rows = list(existing.values())
    (AUDIO / 'sfx_manifest.json').write_text(json.dumps(rows, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    with (AUDIO / 'sfx_manifest.csv').open('w', encoding='utf-8-sig', newline='') as f:
        writer = csv.DictWriter(f, fieldnames=rows[0].keys()); writer.writeheader(); writer.writerows(rows)
    preview = AUDIO / 'preview.html'
    if preview.exists():
        page = preview.read_text(encoding='utf-8')
        table = '\n'.join('<tr><td>'+html.escape(r['label'])+'</td><td>'+html.escape(r['id'])+'</td><td>'+html.escape(r['status'])+'</td><td><button data-cue="'+html.escape(r['id'])+'">듣기</button></td></tr>' for r in rows)
        page = re.sub(r'<tbody>.*?</tbody>', '<tbody>'+table+'</tbody>', page, flags=re.S)
        page = re.sub(r'\d+종</h1>', str(len(rows))+'종</h1>', page)
        preview.write_text(page, encoding='utf-8')
    print('6 hazard cues built; all other manifest rows preserved; peak/spectrum/finite checks PASS')


if __name__ == '__main__': main()
