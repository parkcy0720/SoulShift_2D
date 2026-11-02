"""Encode Unity-rendered frame sequences; does not redraw or modify game sprite assets."""
from pathlib import Path
import hashlib
import json
import sys
from PIL import Image

root = Path(sys.argv[1]).resolve()
preview = root / "Previews"
preview.mkdir(parents=True, exist_ok=True)
results = []
for form in ("knight", "mage", "assassin", "golem"):
    paths = sorted((root / "Frames" / form).glob("frame_*.png"))
    if len(paths) != 64:
        raise RuntimeError(f"{form}: expected 64 frames, got {len(paths)}")
    frames = [Image.open(path).convert("RGB") for path in paths]
    if any(frame.size != (960, 320) for frame in frames):
        raise RuntimeError(f"{form}: unexpected frame dimensions")
    signatures = {hashlib.sha256(frame.tobytes()).hexdigest() for frame in frames}
    if len(signatures) < 16:
        raise RuntimeError(f"{form}: sequence does not contain enough distinct moving frames")
    # One palette for the whole animation prevents color shimmer between frames.
    palette_source = Image.new("RGB", (960, 320 * 16))
    for row, frame in enumerate(frames[::4]):
        palette_source.paste(frame, (0, row * 320))
    palette = palette_source.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
    encoded = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
    target = preview / f"{form}_skills.gif"
    encoded[0].save(target, save_all=True, append_images=encoded[1:], duration=[60, 60, 60, 70] * 16,
                    loop=0, optimize=False, disposal=2)
    frames[24].save(preview / f"{form}_skills_still.png")
    with Image.open(target) as gif:
        duration = 0
        for index in range(gif.n_frames):
            gif.seek(index)
            duration += gif.info.get("duration", 0)
        gif_frames = gif.n_frames
        if gif_frames < 32 or gif_frames > 64 or duration != 4000:
            raise RuntimeError(f"{form}: GIF frame count / duration incorrect")
    results.append({"form": form, "source_frames": 64, "gif_frames": gif_frames, "duration_ms": 4000, "distinct_frames": len(signatures),
                    "width": 960, "height": 320, "bytes": target.stat().st_size})
    print(f"GIF_PASS {form}: {gif_frames} encoded frames / 64 samples, 4 sec, {target.stat().st_size} bytes")
    for frame in frames:
        frame.close()
(preview / "preview-validation.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
