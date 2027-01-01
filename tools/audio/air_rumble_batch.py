# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""The four clips of a ship shaken by the air (#4804): the loop of a dive, the loop of a rattling hull, two bumps.

The raw takes are ElevenLabs renders (``tools/ai-assets/gen_sound.py``); every prompt is recorded in ``RAW``. A loop is then
finished here: the generator's rumble lies below 300 Hz, which a small speaker does not play, so the dive loop gets a rush of air
made of filtered noise, and the rattle loses its hiss. Everything is done on the whole loop at once (a filter in the frequency
domain wraps round), so the seam stays as good as the generator made it.

Usage (repository root, ffmpeg on PATH):
    uv run --no-project --with numpy python tools/audio/air_rumble_batch.py --raw <dir> [--generate]
    python tools/audio/level_clips.py --apply --only entry_rumble_loop,hull_rattle_loop,air_bump,air_bump_2
"""
from __future__ import annotations

import argparse
import subprocess
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "client" / "Assets" / "Resources" / "audio"
RATE = 44100

# name: (seconds, influence, loop, prompt). The loops use eleven_text_to_sound_v2, the bumps eleven_text_to_sound_v3.
RAW: dict[str, tuple[float, float, bool, str]] = {
    "entry_raw": (6, 0.6, True, "roaring rush of air around a capsule falling through the atmosphere, heard from inside the cabin, "
                                "broad steady mid-range wind roar with a low rumble below it, constant level, no gusts, no booms, "
                                "no alarm, no beeps, no music, no voice, seamless loop"),
    "rattle_raw": (5, 0.6, True, "steady buzzing vibration of a small metal cabin shaking in turbulence, cupboards and fittings "
                                 "chattering evenly, constant, no bangs, no pauses, no music, no voice, seamless loop"),
    "bump_raw": (0.9, 0.5, False, "a single round low thud, an airplane cabin dropping into an air pocket, soft and full with a "
                                  "short wobble of the fittings, close and clear, no explosion, no crash, no voice, no music"),
    "bump_2_raw": (0.8, 0.5, False, "one short dull jolt felt inside a small spaceship in turbulence, a round low bump with a short "
                                    "clatter of loose panels, no explosion, no crash, no voice, no music"),
}


def generate(raw: Path) -> None:
    for name, (seconds, influence, loop, prompt) in RAW.items():
        cmd = ["uv", "run", "gen_sound.py", "--prompt", prompt, "--duration", str(seconds), "--influence", str(influence),
               "--out", str(raw / f"{name}.mp3")]
        subprocess.run(cmd + (["--loop"] if loop else []), check=True, cwd=ROOT / "tools" / "ai-assets")


def load(path: Path) -> np.ndarray:
    data = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                          capture_output=True, check=True).stdout
    return np.frombuffer(data, np.float32).astype(np.float64)


def save(name: str, x: np.ndarray, peak: float = 0.8) -> None:
    x = x / np.max(np.abs(x)) * peak
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-c:a", "libmp3lame",
                    "-b:a", "128k", "-id3v2_version", "0", str(AUDIO / f"{name}.mp3")], input=x.astype(np.float32).tobytes(), check=True)


def shaped(x: np.ndarray, gain) -> np.ndarray:
    """A filter that wraps round the loop: gain(f) for every frequency."""
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    return np.fft.irfft(np.fft.rfft(x) * gain(np.maximum(f, 1.0)), len(x))


def band(low: float, high: float, slope: float):
    """A soft band pass whose top falls by ``slope`` powers of the frequency above ``low``."""
    return lambda f: (1 / np.sqrt(1 + (low / f) ** 4)) * (1 / np.sqrt(1 + (f / high) ** 4)) * np.maximum(1.0, f / low) ** -slope


def rms(x: np.ndarray) -> float:
    return float(np.sqrt(np.mean(x * x)))


def quiet_seam(x: np.ndarray) -> np.ndarray:
    """Turns the loop so that its seam lies in the quietest 12 ms: the encoder's small error at the ends is then not heard."""
    window = np.zeros(len(x))
    window[:int(0.012 * RATE)] = 1
    energy = np.fft.irfft(np.fft.rfft(x * x) * np.conj(np.fft.rfft(window)), len(x))
    return np.roll(x, -(int(np.argmin(energy)) + int(0.006 * RATE)))


def dive_loop(raw: Path) -> np.ndarray:
    low = load(raw / "entry_raw.mp3")
    air = shaped(np.random.default_rng(4804).standard_normal(len(low)), band(250, 2600, 0.8))
    t = np.arange(len(low)) / len(low) * 2 * np.pi
    air *= 1 + 0.12 * np.sin(3 * t) + 0.08 * np.sin(7 * t + 1)  # whole swings per loop: the seam does not show
    return low / rms(low) + 0.6 * air / rms(air)


def rattle_loop(raw: Path) -> np.ndarray:
    x = shaped(load(raw / "rattle_raw.mp3"), band(300, 900, 1.2))
    return np.tanh(1.2 * x / rms(x) / 2)  # no single clatter stands out


def bump(raw: Path, name: str) -> np.ndarray:
    x = load(raw / f"{name}.mp3")
    start = max(0, int(np.argmax(np.abs(x) > 0.05 * np.max(np.abs(x)))) - int(0.004 * RATE))
    x = x[start:start + int(0.65 * RATE)].copy()
    fade_in, fade_out = int(0.003 * RATE), int(0.15 * RATE)
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out) ** 2
    return x


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--raw", required=True, help="folder of the raw takes")
    ap.add_argument("--generate", action="store_true", help="make the raw takes first (ElevenLabs, costs credits)")
    args = ap.parse_args()
    raw = Path(args.raw).resolve()
    if args.generate:
        generate(raw)
    save("entry_rumble_loop", quiet_seam(dive_loop(raw)))
    save("hull_rattle_loop", quiet_seam(rattle_loop(raw)))
    save("air_bump", bump(raw, "bump_raw"))
    save("air_bump_2", bump(raw, "bump_2_raw"))


if __name__ == "__main__":
    main()
