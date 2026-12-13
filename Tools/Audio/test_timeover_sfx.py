"""Numeric/format/provenance acceptance checks for the two original #685 cues."""
import csv
import hashlib
import json
import unittest
import wave
import numpy as np
import build_timeover_sfx as synth


class TimeOverSfxTests(unittest.TestCase):
    def test_format_duration_silence_edges(self):
        for cue, (_, duration, _, _) in synth.CUES.items():
            with self.subTest(cue=cue):
                with wave.open(str(synth.DEST / (cue + '.wav')), 'rb') as clip:
                    self.assertEqual((clip.getnchannels(), clip.getsampwidth(), clip.getframerate()), (1, 2, 44100))
                    self.assertEqual(clip.getnframes(), round(duration * 44100))
                    pcm = np.frombuffer(clip.readframes(clip.getnframes()), dtype='<i2')
                self.assertEqual((int(pcm[0]), int(pcm[-1])), (0, 0))

    def test_generator_is_reproducible(self):
        for cue in synth.CUES:
            self.assertTrue(np.array_equal(synth.render_samples(cue), synth.render_samples(cue)))

    def test_peak_rms_and_spectrum(self):
        for cue in synth.CUES:
            pcm = synth.render_samples(cue).astype(float) / 32768
            self.assertTrue(np.isfinite(pcm).all())
            self.assertLessEqual(np.max(np.abs(pcm)), synth.CUES[cue][3] + 1 / 32768)
            self.assertGreater(np.sqrt(np.mean(pcm * pcm)), .04)
            self.assertLess(np.sqrt(np.mean(pcm * pcm)), .11)
            self.assertLess(synth.measure(synth.DEST / (cue + '.wav'))['energy_above_4khz'], .15)

    def test_csv_json_and_audio_hashes_agree(self):
        rows = json.loads((synth.AUDIO / 'sfx_manifest.json').read_text(encoding='utf-8-sig'))
        with (synth.AUDIO / 'sfx_manifest.csv').open(encoding='utf-8-sig', newline='') as table:
            csv_rows = {r['id']: r for r in csv.DictReader(table)}
        for cue in synth.CUES:
            row = next(r for r in rows if r['id'] == cue)
            self.assertEqual(sum(r['id'] == cue for r in rows), 1)
            digest = hashlib.sha256((synth.DEST / (cue + '.wav')).read_bytes()).hexdigest()
            self.assertEqual(row['sha256'], digest)
            self.assertEqual(csv_rows[cue]['sha256'], digest)
            self.assertIn('자체 제작', row['source'])


if __name__ == '__main__':
    unittest.main()
