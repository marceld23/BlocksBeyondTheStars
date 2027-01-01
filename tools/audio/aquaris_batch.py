# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""The clips of the grav boots (#4918) and of the Aquaris things and their maker (#4924, #4928): eleven clips.

The raw takes are ElevenLabs renders (``tools/ai-assets/gen_sound.py``), two rolls per prompt; every prompt is recorded in ``RAW``.
The generator follows a short noise well and a course badly (no roll of the waking grew or rose, no roll of the humming had three
notes), and most of its thumps lie below 150 Hz, which a small speaker does not play. So the clips are put together here from the
takes: its hum, its stones and its thumps, moved in pitch and placed in time, with a few soft tones made of sines. The Aquaris
tones are notes of G major pentatonic, the key of the generated waking hum. The noise is seeded: the same takes give the same
clips.

Usage (repository root, ffmpeg on PATH):
    uv run --no-project --with numpy python tools/audio/aquaris_batch.py --raw <dir> [--generate]
    python tools/audio/level_clips.py --apply --only <the ids it prints>
"""
from __future__ import annotations

import argparse
import subprocess
from pathlib import Path

import numpy as np

from air_rumble_batch import RATE, ROOT, band, load, quiet_seam, rms, save, shaped

CALM = "friendly video game sound, close and clear, not scary, no voice, no music"


# Written at the level of their class straight away: the loop is then not encoded a second time (that hurts its seam), and the bounce
# stays a little under the jump. Every other clip is written at 0.8 and levelled.
PEAK = {"aquaris_cone_hum": 0.55, "grav_bounce": 0.6}

# name: (seconds, loop, prompt). Influence 0.5; the loop uses eleven_text_to_sound_v2, the rest eleven_text_to_sound_v3.
RAW: dict[str, tuple[float, bool, str]] = {
    "grav_jump": (0.8, False, "one soft springy magnetic thump of hover boots pushing off the ground, a round low thud with a quick rising "
                              f"elastic hum, {CALM}"),
    "grav_bounce": (0.7, False, "one very soft low magnetic bounce of hover boots landing on a cushion of air, a round dull bump with a short "
                                f"falling elastic hum, {CALM}"),
    "aquaris_gather": (0.9, False, "a handful of small smooth stones gliding through the air and gathering quickly into a ring, a few light dry "
                                   f"stone clicks one after another ending in one soft click, {CALM}"),
    "aquaris_click": (0.5, False, f"one single light click of two small smooth stones touching, short and dry, {CALM}"),
    "aquaris_ring_shot": (0.6, False, "one short warm pulse of energy shot from a small floating stone, a dry stone knock with a round soft glowing "
                                      f"zap, no explosion, {CALM}"),
    "aquaris_triangle_shot": (1.0, False, "three big floating stones firing together, a deep warm stone knock with a full round low energy pulse that "
                                          f"rings out softly, no explosion, {CALM}"),
    "aquaris_cone_hum": (4.0, True, "calm steady hum of a ring of smooth stones turning in the air, soft even stone-on-stone grinding with a warm "
                                    "low magnetic hum, constant level, no knocks, no pauses, no voice, no music, seamless loop"),
    "aquaris_wake": (9.0, False, "a gentle ancient stone being wakes up: it starts almost silent with a low warm hum that slowly grows, then small "
                                 "stones lift off the ground one after another, each with a soft stone click and a soft glowing bell-like tone a "
                                 "little higher than the one before, and it ends on one warm full friendly chord, wonder, peaceful, not scary, no "
                                 "voice, no drums"),
    "aquaris_tones": (2.2, False, "a friendly being made of stone hums a short greeting, a warm hollow wordless hum of three rising notes like "
                                  "blowing over a stone flute, a soft stone click at the start, kind and calm, not scary, no words"),
    "aquaris_tones_2": (2.2, False, "a friendly being made of stone hums a curious question, a warm hollow wordless hum that falls and then rises at "
                                    "the end like blowing over a stone flute, two soft stone clicks, kind and calm, not scary, no words"),
    "aquaris_tones_3": (2.2, False, "a friendly being made of stone hums contentedly, a warm hollow low wordless hum of two long notes that settle "
                                    "gently like blowing over a stone flute, one soft stone click, kind and calm, not scary, no words"),
}


def generate(raw: Path) -> None:
    for name, (seconds, loop, prompt) in RAW.items():
        for roll in ("a", "b"):
            out = raw / f"{name}_{roll}.mp3"
            if out.exists():
                continue  # a take is paid for once
            cmd = ["uv", "run", "gen_sound.py", "--prompt", prompt, "--duration", str(seconds), "--influence", "0.5", "--out", str(out)]
            subprocess.run(cmd + (["--loop"] if loop else []), check=True, cwd=ROOT / "tools" / "ai-assets")


def seconds_of(n: float) -> int:
    return round(n * RATE)


def unit(x: np.ndarray) -> np.ndarray:
    return x / np.max(np.abs(x))


def faded(x: np.ndarray, fade_in: float, fade_out: float) -> np.ndarray:
    x = x.copy()
    a, b = min(len(x), seconds_of(fade_in)), min(len(x), seconds_of(fade_out))
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b) ** 2
    return x


def sound_of(raw: Path, name: str, longest: float) -> np.ndarray:
    """A take from the moment its sound starts, at most ``longest`` seconds, peak 1."""
    x = load(raw / f"{name}.mp3")
    start = max(0, int(np.argmax(np.abs(x) > 0.05 * np.max(np.abs(x)))) - seconds_of(0.003))
    return unit(faded(x[start:start + seconds_of(longest)], 0.002, longest / 3))


def pitched(x: np.ndarray, ratio: float) -> np.ndarray:
    """Plays faster (ratio above 1: higher and shorter) or slower."""
    return np.interp(np.arange(0, len(x) - 1, ratio), np.arange(len(x)), x)


def convolved(x: np.ndarray, kernel: np.ndarray) -> np.ndarray:
    """np.convolve by way of the spectrum: seconds instead of minutes for a whole clip."""
    n = len(x) + len(kernel) - 1
    size = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(kernel, size), size)[:n]


def lifted(x: np.ndarray) -> np.ndarray:
    """Takes weight from the deep end and gives it to 200-1500 Hz, so that a small speaker plays the thump too."""
    strip = np.concatenate([x, np.zeros(RATE)])  # the filter wraps round: what falls off the front lands in the silence
    y = shaped(strip, lambda f: np.clip(f / 200, 0.05, 2.5) / np.sqrt(1 + (f / 3000) ** 4))[:len(x)]
    return unit(faded(y, 0.002, 0.05))


def glide(start: float, end: float, length: float, decay: float, wobble: float = 0.0) -> np.ndarray:
    """A soft tone that slides from one pitch to another and dies away; ``wobble`` is the spring in it (share of the pitch)."""
    t = np.arange(seconds_of(length)) / RATE
    pitch = start * (end / start) ** np.minimum(1, t / (length * 0.7)) * (1 + wobble * np.sin(2 * np.pi * 13 * t) * np.exp(-t * 6))
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    tone = np.sin(phase) + 0.35 * np.sin(2 * phase) + 0.12 * np.sin(3 * phase)
    return faded(unit(tone * np.exp(-t / decay)), 0.012, length / 3)


def bell(pitch: float, length: float, decay: float) -> np.ndarray:
    """A warm round chime without a hard edge."""
    t = np.arange(seconds_of(length)) / RATE
    tone = np.sin(2 * np.pi * pitch * t) * np.exp(-t / decay)
    tone += 0.30 * np.sin(2 * np.pi * 2 * pitch * t) * np.exp(-t / decay * 1.8)
    tone += 0.10 * np.sin(2 * np.pi * 3.01 * pitch * t) * np.exp(-t / decay * 3)
    return faded(tone, 0.02, length / 3)


def mixed(length: float, *parts: tuple[float, float, np.ndarray]) -> np.ndarray:
    """Places every (start in seconds, loudness, sound) on one strip of ``length`` seconds."""
    strip = np.zeros(seconds_of(length))
    for start, gain, sound in parts:
        at = seconds_of(start)
        sound = sound[:len(strip) - at]
        strip[at:at + len(sound)] += gain * sound
    return strip


def stone(raw: Path, ratio: float) -> np.ndarray:
    """One click of two stones. The generated click is thin and bright (6 kHz); played slower it is a stone of some size."""
    return unit(pitched(sound_of(raw, "aquaris_click_b", 0.16), ratio))


def cone_hum(raw: Path) -> np.ndarray:
    hum = load(raw / "aquaris_cone_hum_b.mp3")
    n = len(hum)
    t = np.arange(n) / n
    grind = shaped(np.random.default_rng(4928).standard_normal(n), band(350, 1300, 0.9))
    grind *= 1 + 0.35 * np.sin(2 * np.pi * 12 * t) + 0.15 * np.sin(2 * np.pi * 20 * t + 1)  # whole swings per loop: no seam
    warm = sum(g * np.sin(2 * np.pi * round(f * n / RATE) * t) for f, g in ((196.0, 1.0), (294.0, 0.5), (392.0, 0.3)))
    warm *= 1 + 0.12 * np.sin(2 * np.pi * 3 * t)
    return 0.6 * hum / rms(hum) + 0.45 * grind / rms(grind) + 0.5 * warm / rms(warm)


SCALE = [196.0, 220.0, 246.9, 293.7, 329.6, 392.0, 440.0, 493.9, 587.3, 659.3, 784.0]  # G major pentatonic


def level_hum(x: np.ndarray) -> np.ndarray:
    """The generated hum without its own swell, so that it can be given another one."""
    window = np.hanning(seconds_of(0.4))
    energy = convolved(x * x, window / window.sum())[len(window) // 2:][:len(x)]
    return x / np.sqrt(np.maximum(energy, 0) + 1e-9)


def wake(raw: Path) -> np.ndarray:
    """1.2 s in which only the eye changes, then a stone every 0.56 s, a note higher each time, then the chord (9 s)."""
    length, first, step = 9.0, 1.2, 0.56
    take = level_hum(load(raw / "aquaris_wake_a.mp3")[seconds_of(0.4):seconds_of(6.4)])
    lap = seconds_of(1.0)
    ramp = np.sin(np.linspace(0, np.pi / 2, lap))
    hum = np.concatenate([take[:-lap], take[-lap:] * ramp[::-1] + take[:lap] * ramp, take[lap:]])[:seconds_of(length)]
    grow = np.interp(np.arange(len(hum)) / RATE, [0, 0.4, 4, 7.4, 8.1, 9], [0, 0.12, 0.45, 0.9, 0.8, 0]) ** 1.3
    parts = [(0.0, 0.30, hum * grow)]
    for i, pitch in enumerate(SCALE):
        at = first + i * step
        parts.append((at, 0.10 + 0.008 * i, stone(raw, 0.42 + 0.03 * i)))
        parts.append((at + 0.03, 0.16 + 0.012 * i, bell(pitch, 1.6, 0.55)))
    end = first + len(SCALE) * step
    parts += [(end + 0.03 * i, 0.20, bell(p, length - end - 0.1, 0.8)) for i, p in enumerate((196.0, 293.7, 392.0, 493.9))]
    return faded(mixed(length, *parts), 0.05, 0.5)


def voice(raw: Path, length: float, start: float, end: float) -> np.ndarray:
    """One hummed note of the stone being: the steady part of a generated hum (214.7 Hz), as long as needed, sliding in pitch."""
    steady = level_hum(load(raw / "aquaris_tones_b.mp3"))[seconds_of(0.92):seconds_of(1.42)]
    period = RATE / 214.7
    turn = round(round(0.3 * RATE / period) * period)  # whole periods, so that the joined pieces stay in step
    lap = seconds_of(0.06)
    ramp = np.linspace(0, 1, lap)
    source = steady[:turn + lap].copy()
    while len(source) < seconds_of(length * 1.7):
        source[-lap:] = source[-lap:] * ramp[::-1] + steady[:lap] * ramp
        source = np.concatenate([source, steady[lap:turn + lap]])
    t = np.arange(seconds_of(length)) / RATE
    pitch = np.interp(t, [0, length * 0.25, length * 0.75, length], [start, start, end, end]) * (1 + 0.006 * np.sin(2 * np.pi * 4.5 * t))
    note = np.interp(np.cumsum(pitch / 214.7), np.arange(len(source)), source)
    return faded(unit(note), 0.07, min(0.25, length / 2))


def phrase(raw: Path, length: float, notes: list[tuple[float, float, float, float]], stones: list[float]) -> np.ndarray:
    parts = [(at, 0.5, voice(raw, long, start, end)) for at, long, start, end in notes]
    parts += [(at, 0.22, stone(raw, 0.42 + 0.06 * i)) for i, at in enumerate(stones)]
    dry = mixed(length, *parts)
    t = np.arange(seconds_of(0.3)) / RATE
    room = np.random.default_rng(4924).standard_normal(len(t)) * np.exp(-t / 0.07)
    wet = convolved(dry, room)[:len(dry)]
    return faded(dry + 0.25 * wet * rms(dry) / rms(wet), 0.003, 0.15)  # a small hollow room: he is made of stone


def build(raw: Path) -> dict[str, np.ndarray]:
    return {
        "grav_jump": mixed(0.55, (0, 0.8, lifted(sound_of(raw, "grav_jump_b", 0.5))), (0.01, 0.55, glide(150, 330, 0.5, 0.22, 0.10))),
        "grav_bounce": mixed(0.42, (0, 0.8, lifted(sound_of(raw, "grav_bounce_a", 0.3))), (0.01, 0.5, glide(220, 120, 0.4, 0.16, 0.06))),
        "aquaris_gather": faded(mixed(0.62, (0, 1.0, pitched(sound_of(raw, "aquaris_gather_b", 0.42), 0.72))), 0.002, 0.12),
        "aquaris_click": stone(raw, 0.55),
        "aquaris_ring_shot": mixed(0.45, (0, 0.8, lifted(sound_of(raw, "aquaris_ring_shot_a", 0.42))), (0, 0.35, stone(raw, 0.5)),
                                   (0.005, 0.5, glide(587, 294, 0.4, 0.12))),
        "aquaris_triangle_shot": mixed(0.9, (0, 0.8, lifted(sound_of(raw, "aquaris_triangle_shot_a", 0.7))),
                                       *[(0.05 * i, 0.35, stone(raw, 0.42 - 0.05 * i)) for i in range(3)],
                                       *[(0.05 * i, 0.3, glide(p, p * 0.75, 0.8, 0.24)) for i, p in enumerate((392.0, 293.7, 196.0))]),
        "aquaris_cone_hum": quiet_seam(cone_hum(raw)),
        "aquaris_wake": wake(raw),
        # a greeting that rises, a question that falls and asks, a contented hum that settles
        "aquaris_tones": phrase(raw, 2.0, [(0.12, 0.42, 196.0, 196.0), (0.50, 0.42, 246.9, 246.9), (0.88, 0.95, 288.0, 293.7)], [0.0]),
        "aquaris_tones_2": phrase(raw, 1.8, [(0.20, 0.55, 246.9, 220.0), (0.78, 0.85, 220.0, 329.6)], [0.0, 0.11]),
        "aquaris_tones_3": phrase(raw, 2.2, [(0.12, 0.80, 246.9, 246.9), (0.88, 1.20, 200.0, 196.0)], [0.0]),
    }


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--raw", required=True, help="folder of the raw takes")
    ap.add_argument("--generate", action="store_true", help="make the missing raw takes first (ElevenLabs, costs credits)")
    args = ap.parse_args()
    raw = Path(args.raw).resolve()
    if args.generate:
        generate(raw)
    clips = build(raw)
    for name, sound in clips.items():
        save(name, sound, PEAK.get(name, 0.8))
    print(",".join(clips))


if __name__ == "__main__":
    main()
