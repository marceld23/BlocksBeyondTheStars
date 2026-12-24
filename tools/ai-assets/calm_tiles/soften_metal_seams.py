#!/usr/bin/env python3
# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Lifts the dark seam lines drawn into the metal wall and floor tiles (#4604); panels, rivets and highlights stay.

A house wall of these tiles read as wire mesh from a few blocks away: every tile carried nearly black joints of its own on
top of the joint the shader draws between two blocks. A pixel darker than the panel around it keeps a third of the
difference and takes the panel's colour. By rule, no model call.

The tiles are read from the commit before the change, so the script gives the same result however often it runs:

    uv run --no-project --with pillow --with numpy python tools/ai-assets/calm_tiles/soften_metal_seams.py [--check]
"""
from __future__ import annotations

import argparse
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

REPO = Path(__file__).resolve().parents[3]
FOLDER = "client/Assets/Resources/textures"
TILES = ("iron_wall", "steel_wall", "steel_floor")
BEFORE = "f6d8d60af"
SIZE = 64
KNEE, KEEP = 0.86, 0.34  # below 86 % of the panel around it, only a third of the extra darkness stays


def panel_of(channel: np.ndarray) -> np.ndarray:
    """The median around every pixel, with the tile repeated so that it wraps: the panel without its lines."""
    tiled = Image.fromarray(np.tile(channel, (3, 3)).astype(np.uint8)).filter(ImageFilter.MedianFilter(11))
    return np.asarray(tiled).astype(float)[SIZE : 2 * SIZE, SIZE : 2 * SIZE]


def soften(raw: bytes) -> bytes:
    tile = np.frombuffer(raw, np.uint8).reshape(SIZE, SIZE, 4).astype(float)
    light = tile[..., :3].mean(axis=2)
    share = light / panel_of(light).clip(1)
    seam = share < KNEE
    lifted = np.where(seam, KNEE - (KNEE - share) * KEEP, share)
    panel = np.stack([panel_of(tile[..., c]) for c in range(3)], axis=2)
    out = tile.copy()
    out[..., :3] = np.where(seam[..., None], panel * lifted[..., None], tile[..., :3]).clip(0, 255)
    return out.round().astype(np.uint8).tobytes()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="only compare the committed tiles with the result")
    check = parser.parse_args().check
    wrong = 0
    for name in TILES:
        path = f"{FOLDER}/{name}.bytes"
        before = subprocess.run(["git", "show", f"{BEFORE}:{path}"], cwd=REPO, check=True, capture_output=True).stdout
        tile = soften(before)
        if check:
            same = (REPO / path).read_bytes() == tile
            wrong += not same
            print(name, "same" if same else "DIFFERS")
        else:
            (REPO / path).write_bytes(tile)
            print(name, "written")
    return 1 if wrong else 0


if __name__ == "__main__":
    raise SystemExit(main())
