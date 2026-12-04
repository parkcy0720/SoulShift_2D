"""Render the #706 slow-motion and UI cues as original mono PCM audio."""

import csv
import hashlib
import html
import json
import math
import re
import struct
import wave
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5


ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "Assets/_Project/Audio"
DESTINATION = AUDIO / "Resources/SoulSfx"
RATE = 44100


def note(time, start, frequency, decay, gain):
    elapsed = time - start
    if elapsed <= 0:
        return 0.0
    angle = math.tau * frequency * elapsed
    envelope = min(1, elapsed / .008) * math.exp(-elapsed / decay)
    return gain * envelope * (math.sin(angle) + .22 * math.sin(2.75 * angle))


def player_slow(time):
    # Falling pitch with an increasingly distant second harmonic.
    phase = math.tau * (52 * time + 182 * .28 * (1 - math.exp(-time / .28)))
    tail = math.exp(-time / .52) * min(1, time / .06)
    return .85 * tail * (math.sin(phase) + .24 * math.exp(-time) * math.sin(phase * 2))


def boss_slow(time):
    return (note(time, 0, 72, .20, .8) + note(time, .11, 196, .50, .43)
            + note(time, .24, 293.66, .42, .26) + note(time, .43, 392, .38, .19))


def story_skip(time):
    return note(time, 0, 784, .045, .6) + note(time, .055, 523.25, .085, .52)


def chest_claim(time):
    return (note(time, 0, 523.25, .16, .55) + note(time, .08, 659.25, .18, .60)
            + note(time, .16, 783.99, .19, .57) + note(time, .25, 1046.50, .16, .32))


def skill_reroll(time):
    return (note(time, 0, 370, .035, .40) + note(time, .048, 494, .035, .46)
            + note(time, .103, 698.46, .06, .51) + note(time, .176, 1174.66, .083, .40))


CUES = {
    "death.slow_player": ("플레이어 사망 슬로우", "presentation", 2.0, .34, player_slow),
    "death.slow_boss": ("보스 처치 슬로우", "presentation", 2.0, .34, boss_slow),
    "ui.story_skip": ("스토리 스킵", "ui", .29, .22, story_skip),
    "ui.chest_claim": ("상자 보상 수령", "ui", .68, .28, chest_claim),
    "ui.skill_reroll": ("스킬 리롤", "ui", .44, .24, skill_reroll),
}


def render(cue_id, label, family, duration, peak_limit, synth):
    frame_count = round(duration * RATE)
    samples = [synth(frame / RATE) for frame in range(frame_count)]
    mean = sum(samples) / frame_count
    samples = [(sample - mean) * min(1, frame / (.008 * RATE), (frame_count - 1 - frame) / (.08 * RATE))
               for frame, sample in enumerate(samples)]
    scale = peak_limit / max(map(abs, samples))
    pcm = [round(sample * scale * 32767) for sample in samples]
    path = DESTINATION / f"{cue_id}.wav"
    with wave.open(str(path), "wb") as output:
        output.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        output.writeframes(struct.pack(f"<{frame_count}h", *pcm))

    meta = path.with_suffix(".wav.meta")
    if not meta.exists():
        template = (DESTINATION / "death.slow.wav.meta").read_text(encoding="utf-8")
        guid = uuid5(NAMESPACE_URL, f"soulshift/issue706/{cue_id}").hex
        meta.write_text(re.sub(r"(?m)^guid: .*", f"guid: {guid}", template), encoding="utf-8")

    return {
        "id": cue_id, "label": label, "family": family, "seconds": duration,
        "pitch": 0, "stages": 1, "status": "#706 연동·청취 확인 대기",
        "path": path.relative_to(ROOT).as_posix(),
        "source": "SOUL SHIFT 자체 제작 — 절차적 합성",
        "timbre_revision": "issue706-v1",
        "rms_dbfs": round(20 * math.log10(math.sqrt(sum(sample * sample for sample in pcm) / frame_count) / 32767), 2),
        "peak_dbfs": round(20 * math.log10(max(map(abs, pcm)) / 32767), 2),
        "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
    }


def main():
    manifest = AUDIO / "sfx_manifest.json"
    rows = {row["id"]: row for row in json.loads(manifest.read_text(encoding="utf-8-sig"))}
    for cue_id, cue in CUES.items():
        rows[cue_id] = render(cue_id, *cue)
    manifest.write_text(json.dumps(list(rows.values()), ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    csv_path = AUDIO / "sfx_manifest.csv"
    with csv_path.open(encoding="utf-8-sig", newline="") as table:
        columns = next(csv.reader(table))
    with csv_path.open("w", encoding="utf-8-sig", newline="") as table:
        writer = csv.DictWriter(table, fieldnames=columns, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows.values())

    preview = AUDIO / "preview.html"
    page = preview.read_text(encoding="utf-8")
    page = re.sub(r"\d+종</h1>", f"{len(rows)}종</h1>", page)
    body = "\n".join(
        f'<tr><td>{html.escape(row["label"])}</td><td>{html.escape(row["id"])}</td>'
        f'<td>{html.escape(row["status"])}</td><td><button data-cue="{html.escape(row["id"])}">듣기</button></td></tr>'
        for row in rows.values()
    )
    preview.write_text(re.sub(r"<tbody>.*?</tbody>", lambda _: f"<tbody>{body}</tbody>", page, flags=re.S), encoding="utf-8")


if __name__ == "__main__":
    main()
