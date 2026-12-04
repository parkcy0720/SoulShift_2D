"""#685 original time-over jump/slam synthesis. Python 3 + NumPy; no downloads/models.
Run: python Tools/Audio/build_timeover_sfx.py [--verify-only]
Only the two named WAVs and their manifest rows are generated. All other WAV hashes are checked.
"""
import argparse
import csv
import hashlib
import io
import json
import math
import re
import wave
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Project/Audio'
DEST = AUDIO / 'Resources/SoulSfx'
RATE = 44100
REVISION = 'timeover-jump-slam-v1'
CUES = {'boss.timeover_jump': ('시간 종료 보스 도약', .9, .075, .36),
        'boss.timeover_slam': ('시간 종료 보스 착지 충격', 1.25, .095, .42)}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_text(path, text, bom=None):
    if bom is None:
        bom = path.exists() and path.read_bytes().startswith(b'\xef\xbb\xbf')
    path.write_bytes((b'\xef\xbb\xbf' if bom else b'') + text.replace('\r\n', '\n').replace('\n', '\r\n').encode('utf-8'))


def noise(n, seed, low, high):
    rng = np.random.Generator(np.random.PCG64(seed))
    frequencies = np.fft.rfftfreq(n, 1 / RATE)
    spectrum = np.fft.rfft(rng.normal(size=n))
    spectrum *= np.clip((frequencies - low) / 80, 0, 1) * np.clip((high - frequencies) / 200, 0, 1)
    y = np.fft.irfft(spectrum, n)
    return y / max(np.sqrt(np.mean(y * y)), 1e-12)


def render_samples(cue):
    _, seconds, target_rms, peak_limit = CUES[cue]
    n = round(seconds * RATE)
    t = np.arange(n) / RATE
    if cue.endswith('jump'):
        air = noise(n, 68501, 140, 2600)
        rise = np.sin(np.pi * np.clip(t / .7, 0, 1)) ** .8
        dive = np.clip((t - .70) / .035, 0, 1) * np.clip((.86 - t) / .03, 0, 1)
        launch = np.sin(math.tau * (90 * t + 70 * .035 * (1 - np.exp(-t / .035)))) * np.exp(-t / .09)
        chirp = np.sin(math.tau * (150 * t + 170 * t * t))
        y = .20 * air * (rise * .65 + dive) + .45 * launch + .07 * chirp * rise
    else:
        stone = noise(n, 68502, 90, 1800)
        rumble = noise(n, 68503, 35, 420)
        phase = math.tau * (48 * t + 34 * .035 * (1 - np.exp(-t / .035)))
        y = (.7 * np.sin(phase) * np.exp(-t / .25)
             + .3 * np.sin(math.tau * 126 * t) * np.exp(-t / .11)
             + .18 * np.sin(math.tau * 217 * t) * np.exp(-t / .18)
             + .28 * stone * np.exp(-t / .055) + .10 * rumble * np.exp(-t / .34))
    y -= np.mean(y)
    y *= np.minimum(1, t / .008) * np.minimum(1, (seconds - 1 / RATE - t) / .08)
    y *= min(target_rms / np.sqrt(np.mean(y * y)), peak_limit / np.max(np.abs(y)))
    y[0] = y[-1] = 0
    return np.rint(y * 32767).astype('<i2')


def measure(path):
    with wave.open(str(path), 'rb') as clip:
        assert (clip.getnchannels(), clip.getsampwidth(), clip.getframerate()) == (1, 2, RATE)
        pcm = np.frombuffer(clip.readframes(clip.getnframes()), dtype='<i2')
    y = pcm.astype(float) / 32768
    peak, rms = float(np.max(np.abs(y))), float(np.sqrt(np.mean(y * y)))
    spectrum = np.abs(np.fft.rfft(y)) ** 2
    high = float(spectrum[np.fft.rfftfreq(len(y), 1 / RATE) > 4000].sum() / spectrum.sum())
    assert pcm[0] == pcm[-1] == 0 and 0 < rms and peak <= .42001 and high < .15
    return dict(seconds=len(pcm) / RATE, rms_dbfs=round(20 * np.log10(rms), 2),
                peak_dbfs=round(20 * np.log10(peak), 2), energy_above_4khz=round(high, 8), sha256=sha(path))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--verify-only', action='store_true')
    args = parser.parse_args()
    before = {p: sha(p) for p in AUDIO.rglob('*.wav') if p.stem not in CUES}
    manifest = AUDIO / 'sfx_manifest.json'
    rows = json.loads(manifest.read_text(encoding='utf-8-sig'))
    reports = []
    for cue, (label, duration, _, _) in CUES.items():
        path = DEST / (cue + '.wav')
        if not args.verify_only:
            with wave.open(str(path), 'wb') as output:
                output.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
                output.writeframes(render_samples(cue).tobytes())
            meta = path.with_suffix('.wav.meta')
            if not meta.exists():
                template = (DEST / 'death.slow.wav.meta').read_text(encoding='utf-8')
                write_text(meta, re.sub(r'(?m)^guid: .*', 'guid: ' + uuid5(NAMESPACE_URL, 'soulshift/685/' + cue).hex, template))
        measured = measure(path)
        assert measured['seconds'] == duration
        row = dict(id=cue, label=label, family='timeover_presentation', seconds=duration,
                   pitch=0, stages=3 if cue.endswith('jump') else 2,
                   status='#685 기존 훅 자동 연결; 직접 청취·게임 확인 대기', path=path.relative_to(ROOT).as_posix(),
                   source='SOUL SHIFT 자체 제작 — 박채연/Codex 절차 합성; 외부 샘플·녹음·생성형 오디오 미사용',
                   timbre_revision=REVISION, **{k:v for k,v in measured.items() if k != 'seconds'})
        if args.verify_only:
            old = next(r for r in rows if r['id'] == cue)
            assert old['sha256'] == measured['sha256']
            assert path.read_bytes()[44:] == render_samples(cue).tobytes(), 'Generator no longer reproduces WAV'
        else:
            index = next((i for i,r in enumerate(rows) if r['id'] == cue), len(rows))
            if index == len(rows): rows.append(row)
            else: rows[index] = row
        reports.append(row)
    if not args.verify_only:
        write_text(manifest, json.dumps(rows, ensure_ascii=False, indent=2) + '\n')
        csv_path = AUDIO / 'sfx_manifest.csv'
        with csv_path.open(encoding='utf-8-sig', newline='') as table:
            columns = next(csv.reader(table))
        table = io.StringIO(newline='')
        writer = csv.DictWriter(table, fieldnames=columns, lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)
        write_text(csv_path, table.getvalue())
    assert all(sha(p) == digest for p,digest in before.items()), 'An existing WAV changed'
    print(json.dumps(dict(clips=reports, existing_wavs_unchanged=len(before)), ensure_ascii=True, indent=2))


if __name__ == '__main__':
    main()
