# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""#4271 (no API call, no cost): the micro-fauna sprites of the two new honey insects, made by rule.

    microfauna_honeyorb   a round ball with a soft edge and a bright core, in greyscale (form without colour: the
                          game tints it with the world's honey colour and draws it additively, as the orb glows).
    microfauna_giantbee   a byte-for-byte copy of microfauna_bee — the same picture; the giant bee's size comes from
                          its kind (Client.Core's MicroFaunaKinds), not from the sprite.

The micro-fauna has no atlas file: the client builds its atlas at runtime from these per-kind tiles (MicroFaunaAtlas,
tile 57 and 58 of the 8 x 8 grid). The kinds are drawn as small bodies (CritterBodies); a sprite only shows when the body
shader is missing from a build. No existing tile is read for anything but the bee copy, and none is written.

    uv run --no-project python tools/ai-assets/calm_tiles/make_honey_insect_sprites.py

Writes client/Assets/Resources/textures/<key>.bytes (raw 64 x 64 RGBA32, rows bottom-up) and a .meta for a new file.
Plain stdlib.
"""
from __future__ import annotations

import math
import uuid
from pathlib import Path

TILE = 64
REPO = Path(__file__).resolve().parents[3]
TEXTURES = REPO / "client" / "Assets" / "Resources" / "textures"

ORB_RADIUS = 20.0  # pixels from the tile's centre to the ball's rim
ORB_EDGE = 3.0     # the rim fades out over this many pixels
ORB_RIM = 0.72     # brightness at the rim; the core is 1.0


def orb_tile() -> bytes:
    """The honey orb: a greyscale ball, brightest in its core, with a soft rim. Symmetric, so the row order is moot."""
    centre = (TILE - 1) / 2.0
    out = bytearray()
    for y in range(TILE):
        for x in range(TILE):
            d = math.hypot(x - centre, y - centre)
            alpha = min(1.0, max(0.0, (ORB_RADIUS + ORB_EDGE / 2.0 - d) / ORB_EDGE))
            if alpha <= 0.0:
                out += bytes((0, 0, 0, 0))
                continue
            t = min(1.0, d / ORB_RADIUS)
            value = round(255 * (ORB_RIM + (1.0 - ORB_RIM) * (1.0 - t * t)))
            out += bytes((value, value, value, round(255 * alpha)))
    return bytes(out)


def write_asset(name: str, payload: bytes) -> None:
    assert len(payload) == TILE * TILE * 4, name
    (TEXTURES / f"{name}.bytes").write_bytes(payload)
    meta = TEXTURES / f"{name}.bytes.meta"
    if not meta.exists():
        meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n", encoding="utf-8", newline="\n")
    print(f"[honey] wrote {name}.bytes ({len(payload)} bytes)")


def main() -> None:
    write_asset("microfauna_honeyorb", orb_tile())
    write_asset("microfauna_giantbee", (TEXTURES / "microfauna_bee.bytes").read_bytes())


if __name__ == "__main__":
    main()
