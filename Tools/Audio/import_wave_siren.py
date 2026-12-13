"""Import the user-selected Pixabay Alarm into wave.siren; never synthesize or download it.

Usage: python Tools/Audio/import_wave_siren.py --source "path/to/8footdino_on_scratch-alarm-301729.mp3"
Requires Python 3, NumPy and FFmpeg on PATH. The original MP3 stays outside the repository.
"""
from pathlib import Path
import argparse
import csv
import hashlib
import io
import json
import re
import subprocess
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / 'Assets/_Project/Audio'
DEST = AUDIO / 'Resources/SoulSfx/wave.siren.wav'
RATE, SAMPLES = 44100, 132300
SOURCE_SHA256 = '55fea092422ce8967f74f0cbb0252a080ccb694139cf03a8ecdb1562dc797f5e'
SOURCE_URL = 'https://pixabay.com/sound-effects/film-special-effects-alarm-301729/'
LICENSE_URL = 'https://pixabay.com/service/license-summary/'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_text(path, text, bom=False):
    path.write_bytes((b'\xef\xbb\xbf' if bom else b'') + text.replace('\r\n', '\n').replace('\n', '\r\n').encode('utf-8'))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, required=True)
    args = parser.parse_args()
    if sha(args.source) != SOURCE_SHA256:
        raise SystemExit('Source SHA-256 differs from the user-provided MP3; use the documented original.')
    before = {p: sha(p) for p in AUDIO.rglob('*.wav') if p != DEST}
    decoded = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(args.source),
                              '-t', '3', '-ac', '1', '-ar', str(RATE),
                              '-f', 'f64le', 'pipe:1'], check=True, capture_output=True)
    y = np.frombuffer(decoded.stdout, dtype='<f8').copy()
    if len(y) != SAMPLES or not np.isfinite(y).all() or np.max(np.abs(y)) <= 0:
        raise SystemExit('Expected exactly 3 seconds of finite, non-silent audio.')
    # Preserve the chosen timbre; only downmix, trim, remove DC, fade edges and adjust gain.
    y -= y.mean()
    front, tail = int(.015 * RATE), int(.08 * RATE)
    y[:front] *= np.sin(np.linspace(0, np.pi / 2, front)) ** 2
    y[-tail:] *= np.cos(np.linspace(0, np.pi / 2, tail)) ** 2
    y *= min(.09 / np.sqrt(np.mean(y * y)), .42 / np.max(np.abs(y)))
    y[0] = y[-1] = 0
    pcm = np.round(y * 32767).astype('<i2')
    DEST.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(DEST), 'wb') as out:
        out.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
        out.writeframes(pcm.tobytes())
    meta = DEST.with_suffix('.wav.meta')
    if not meta.exists():
        template = (DEST.parent / 'warning.soul.wav.meta').read_text(encoding='utf-8')
        guid = hashlib.md5(b'SoulSfx.external.wave.siren.301729').hexdigest()
        write_text(meta, re.sub(r'guid: \w+', 'guid: ' + guid, template, count=1))
    actual = pcm.astype(np.float64) / 32768
    peak, rms = float(np.max(np.abs(actual))), float(np.sqrt(np.mean(actual * actual)))
    spectrum = np.abs(np.fft.rfft(actual)) ** 2
    high = float(spectrum[np.fft.rfftfreq(SAMPLES, 1 / RATE) > 4000].sum() / spectrum.sum())
    assert peak <= .42 and np.isfinite(actual).all()
    row = dict(id='wave.siren', label='웨이브 경고 사이렌', family='external_alarm', seconds=3.0,
               pitch=0, stages=1, status='현재 기능에 연결', path=str(DEST.relative_to(ROOT)).replace('\\', '/'),
               source='Alarm — 8footdino_on_scratch / Pixabay Content License; ' + SOURCE_URL +
                      ' license: ' + LICENSE_URL + ' original SHA-256: ' + SOURCE_SHA256,
               timbre_revision='pixabay-301729-trim-v1', rms_dbfs=round(20 * np.log10(rms), 2),
               peak_dbfs=round(20 * np.log10(peak), 2), energy_above_4khz=round(high, 8), sha256=sha(DEST))
    manifest_path = AUDIO / 'sfx_manifest.json'
    rows = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
    rows = [r for r in rows if r['id'] != row['id']] + [row]
    write_text(manifest_path, json.dumps(rows, ensure_ascii=False, indent=2) + '\n')
    csv_text = io.StringIO(newline='')
    writer = csv.DictWriter(csv_text, fieldnames=list(rows[0]), lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
    write_text(AUDIO / 'sfx_manifest.csv', csv_text.getvalue(), bom=True)
    assert all(sha(p) == digest for p, digest in before.items()), 'Existing WAV bytes changed'
    print(json.dumps(dict(row=row, peak=peak, rms=rms, existing_wavs_unchanged=len(before),
                          ffmpeg=subprocess.check_output(['ffmpeg', '-version'], text=True).splitlines()[0]),
                     ensure_ascii=True, indent=2))


if __name__ == '__main__':
    main()
