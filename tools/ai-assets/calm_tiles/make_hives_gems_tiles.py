# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""#4267 (no API call, no cost): the block tiles of the hives & gems package, drawn by rule.

    fan               eight frames of a three-blade rotor behind a guard, in a metal frame. Frame 0 is fan.bytes, the
                      frames 1..7 are fan__anim.bytes (#1957). One blade step is 120 degrees / 8 frames, so the loop
                      closes without a jump. A picture of a whole object: it sits on the block's front only.
    beehive           a hollow log hive: the game's own bark (wood_log) with two bands of plaited fibre, a flight hole
                      and a landing board. The bands run across the whole tile, so the four sides meet at the corners.
    beehive_full      the same hive with comb in the flight hole and honey running over the board.
    face_beehive_top  the lid: end grain with growth rings inside a ring of bark.
    quartz_ore        the game's own stone with white angular crystals seated in it (a darker rim, a lighter glint).
    lapis_ore         the game's own stone with deep-blue lenses and golden specks.
    quartz_block      white stone with faint grey veins — no motif, wraps on every side (a shaped block may show any part).
    lapis_block       deep-blue stone with lighter clouds, pale veins and golden specks — no motif, wraps.

Every pattern is computed on a torus, so each surface tile repeats without a seam. The ore deposits and the gem blocks
come from a fixed seed: the same script gives the same tiles.

    uv run --project tools/ai-assets --with numpy python tools/ai-assets/calm_tiles/make_hives_gems_tiles.py [--only KEY] [--bundle]

Without --bundle it prints the numbers (mean colour, share of ore, seam ratio) and writes the sheets
out/calm_tiles/sheets/hives_gems_*.png; with it, also client/Assets/Resources/textures/<key>.bytes (raw 64 x 64 RGBA32,
rows bottom-up) and a .meta for every new file.
"""
from __future__ import annotations

import argparse
import math
import uuid

import numpy as np
from make_sheet import seam_ratio
from PIL import Image
from tilelib import SHEETS, TEXTURES, TILE, luma, repeat, scale, sheet

SS = 4  # supersampling of the drawn shapes (the fan, the crystals)


# ---------------------------------------------------------------- helpers
def rgb(hex_colour: int) -> np.ndarray:
    return np.array([(hex_colour >> 16) & 255, (hex_colour >> 8) & 255, hex_colour & 255], dtype=np.float64)


def read_tile(key: str) -> np.ndarray:
    """A bundled tile as a float RGB array, rows top-down."""
    raw = (TEXTURES / f"{key}.bytes").read_bytes()
    img = Image.frombytes("RGBA", (TILE, TILE), raw[: TILE * TILE * 4]).transpose(Image.FLIP_TOP_BOTTOM).convert("RGB")
    return np.asarray(img, dtype=np.float64)


def to_bytes(tile: np.ndarray) -> bytes:
    """Raw RGBA32, rows bottom-up, fully opaque."""
    img = Image.fromarray(np.clip(np.rint(tile), 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    return img.transpose(Image.FLIP_TOP_BOTTOM).tobytes()


def to_image(tile: np.ndarray) -> Image.Image:
    return Image.fromarray(np.clip(np.rint(tile), 0, 255).astype(np.uint8), "RGB")


def write_asset(name: str, payload: bytes) -> None:
    path = TEXTURES / f"{name}.bytes"
    path.write_bytes(payload)
    meta = TEXTURES / f"{name}.bytes.meta"
    if not meta.exists():
        meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n", encoding="utf-8", newline="\n")
    print("bundled", path.name, len(payload), "bytes")


def torus_noise(rng: np.random.Generator, waves: int, max_freq: int) -> np.ndarray:
    """A smooth field in -1..1 that wraps: a sum of cosines with whole-number frequencies per tile."""
    ys, xs = np.mgrid[0:TILE, 0:TILE].astype(np.float64)
    field = np.zeros((TILE, TILE))
    total = 0.0
    for _ in range(waves):
        fx, fy = int(rng.integers(-max_freq, max_freq + 1)), int(rng.integers(-max_freq, max_freq + 1))
        if fx == 0 and fy == 0:
            continue
        weight = 1.0 / math.hypot(fx, fy)
        field += weight * np.cos(2 * math.pi * (fx * xs + fy * ys) / TILE + rng.uniform(0, 2 * math.pi))
        total += weight
    return field / max(total, 1e-9) * 2.2


def lerp(a: np.ndarray, b: np.ndarray, t) -> np.ndarray:
    t = np.clip(np.asarray(t, dtype=np.float64), 0.0, 1.0)[..., None]
    return a * (1.0 - t) + b * t


def dilate(mask: np.ndarray) -> np.ndarray:
    """The mask grown by one pixel in the four directions, wrapping."""
    out = mask.copy()
    for axis in (0, 1):
        for shift in (-1, 1):
            out |= np.roll(mask, shift, axis=axis)
    return out


def downsample(big: np.ndarray) -> np.ndarray:
    h = big.shape[0] // SS
    return big.reshape(h, SS, h, SS, -1).mean(axis=(1, 3))


# ---------------------------------------------------------------- fan
FAN_FRAMES = 8
FAN_BLADES = 3
CENTRE = TILE / 2.0


def fan_frame(index: int, housing: np.ndarray) -> np.ndarray:
    size = TILE * SS
    ys, xs = (np.mgrid[0:size, 0:size].astype(np.float64) + 0.5) / SS
    dx, dy = xs - CENTRE, ys - CENTRE
    radius = np.hypot(dx, dy)
    angle = np.degrees(np.arctan2(dy, dx))

    # The plate: the housing colour with a light edge above and left, a dark edge below and right, four bolts.
    plate = np.empty((size, size, 3))
    plate[:] = housing
    plate[(ys < 2) | (xs < 2)] = housing * 1.18
    plate[(ys >= TILE - 2) | (xs >= TILE - 2)] = housing * 0.72
    for bx in (6.0, TILE - 6.0):
        for by in (6.0, TILE - 6.0):
            d = np.hypot(xs - bx, ys - by)
            plate[d < 2.4] = housing * 0.55
            plate[np.hypot(xs - bx + 0.7, ys - by + 0.7) < 0.9] = housing * 1.3

    img = plate
    opening = 27.0
    well = radius < opening
    img[well] = lerp(rgb(0x14171C), rgb(0x23272E), radius / opening)[well]
    img[(radius >= opening) & (radius < opening + 1.6)] = housing * 0.5       # the shadowed lip of the opening
    img[(radius >= opening + 1.6) & (radius < opening + 2.6)] = housing * 1.22  # its lit rim

    # The rotor: swept blades, lighter on the leading edge. One step of the loop is a third of a turn / frames.
    turn = index * (360.0 / FAN_BLADES / FAN_FRAMES)
    hub, tip = 5.0, 24.0
    span = np.clip((radius - hub) / (tip - hub), 0.0, 1.0)
    sweep = 38.0 * span
    half_width = 17.0 + 13.0 * span
    period = 360.0 / FAN_BLADES
    local = (angle - turn - sweep) % period
    across = (local - (period / 2.0 - half_width)) / (2.0 * half_width)
    blade = (radius > hub - 0.5) & (radius < tip) & (across >= 0.0) & (across <= 1.0)
    shade = lerp(rgb(0xE2E6EB), rgb(0x8A919B), across)
    shade = shade * (0.86 + 0.14 * span[..., None])
    img[blade] = shade[blade]
    img[radius < hub] = rgb(0x6C727B)
    img[np.hypot(dx + 1.2, dy + 1.2) < 1.5] = rgb(0xB9BEC6)

    # The guard stands still: two rings and a cross of thin bars in front of the rotor.
    guard = np.zeros((size, size), dtype=bool)
    for ring in (12.0, 20.0):
        guard |= np.abs(radius - ring) < 0.55
    guard |= ((np.abs(dx) < 0.6) | (np.abs(dy) < 0.6)) & (radius < opening)
    guard &= radius < opening
    img[guard] = lerp(img, np.broadcast_to(rgb(0x3B4049), img.shape), 0.85)[guard]
    return downsample(img)


def make_fan() -> list[np.ndarray]:
    housing = read_tile("face_industrial_side").reshape(-1, 3).mean(axis=0)
    return [fan_frame(i, housing) for i in range(FAN_FRAMES)]


# ---------------------------------------------------------------- hive
def hive_side(full: bool) -> np.ndarray:
    bark = read_tile("wood_log")
    tile = bark.copy()
    ys, xs = np.mgrid[0:TILE, 0:TILE]

    # Two bands of plaited fibre round the log, each with a shadow line under it.
    straw, straw_dark = rgb(0xC9A55C), rgb(0x8F7038)
    for top in (8, 50):
        for y in range(top, top + 4):
            twist = ((xs[y] + (y - top) * 2) % 8) < 2
            tile[y] = np.where(twist[:, None], straw_dark, straw * (1.06 if y == top else 1.0))
        tile[top + 4] = bark[top + 4] * 0.6

    # The flight hole and the landing board under it.
    hx, hy, rx, ry = 31.5, 33.5, 8.0, 5.5
    ellipse = ((xs - hx) / rx) ** 2 + ((ys - hy) / ry) ** 2
    hole = ellipse <= 1.0
    rim = (ellipse > 1.0) & (ellipse <= 1.45)
    tile[rim] = bark[rim] * 0.55
    tile[hole] = lerp(rgb(0x0E0906), rgb(0x2A1B0F), (ys - (hy - ry)) / (2 * ry))[hole]
    board = (xs >= 20) & (xs <= 43) & (ys >= 40) & (ys <= 42)
    tile[board] = rgb(0xB98A4E)
    tile[(xs >= 20) & (xs <= 43) & (ys == 40)] = rgb(0xD9AE6E)
    tile[(xs >= 20) & (xs <= 43) & (ys == 43)] = bark[43, 20:44] * 0.55

    if full:
        honey, honey_light, honey_dark = rgb(0xF0AE1C), rgb(0xFFD970), rgb(0xB5740E)
        comb = hole & (ys >= hy - 1)
        cell = (((xs + (ys % 4 >= 2) * 2) % 4) == 0) | ((ys % 2) == 1) & (((xs + ys) % 4) == 2)
        tile[comb] = honey
        tile[comb & cell] = honey_dark
        tile[(xs >= 22) & (xs <= 41) & (ys == 40)] = honey_light   # a film of honey on the board
        for x0, length in ((25, 9), (32, 14), (38, 6)):
            for y in range(41, 41 + length):
                wide = 3 if y >= 41 + length - 3 else 2
                tile[y, x0 : x0 + wide] = honey
                tile[y, x0] = honey_light
                tile[y, x0 + wide - 1] = honey_dark
            tile[41 + length, x0 : x0 + 2] = honey_dark
    return tile


def hive_top() -> np.ndarray:
    bark = read_tile("wood_log").reshape(-1, 3).mean(axis=0)
    ys, xs = np.mgrid[0:TILE, 0:TILE].astype(np.float64)
    # A square log end: the distance to the border counts the growth rings, so the picture meets the four bark sides.
    edge = np.minimum(np.minimum(xs, TILE - 1 - xs), np.minimum(ys, TILE - 1 - ys))
    wobble = 1.2 * np.sin(xs * 0.37) * np.sin(ys * 0.29)
    ring = ((edge + wobble) % 5.0) < 1.2
    wood, wood_ring = rgb(0xC09A62), rgb(0x94703F)
    tile = np.where(ring[..., None], wood_ring, wood)
    tile = tile * (0.94 + 0.08 * (edge / (TILE / 2.0)))[..., None]
    tile[edge < 4] = bark * 0.92
    tile[(edge >= 4) & (edge < 5)] = bark * 0.6
    heart = np.hypot(xs - 31.5, ys - 31.5) < 2.6
    tile[heart] = rgb(0x7C5A30)
    return tile


# ---------------------------------------------------------------- ores
def crystal_mask(rng: np.random.Generator, count: int) -> tuple[np.ndarray, np.ndarray]:
    """Angular crystals on the torus: (coverage 0..1 per pixel, which side of its long axis a pixel lies on)."""
    size = TILE * SS
    ys, xs = (np.mgrid[0:size, 0:size].astype(np.float64) + 0.5) / SS
    cover = np.zeros((size, size), dtype=bool)
    side = np.zeros((size, size))
    centres = []
    while len(centres) < count:
        if centres and rng.random() < 0.5:   # some stand in little clusters
            base = centres[int(rng.integers(len(centres)))]
            cx, cy = base[0] + rng.uniform(-6, 6), base[1] + rng.uniform(-6, 6)
        else:
            cx, cy = rng.uniform(0, TILE), rng.uniform(0, TILE)
        centres.append((cx % TILE, cy % TILE))
    for cx, cy in centres:
        length, width = rng.uniform(3.4, 6.2), rng.uniform(1.6, 2.6)
        turn = rng.uniform(0, math.pi)
        dx = (xs - cx + TILE / 2) % TILE - TILE / 2
        dy = (ys - cy + TILE / 2) % TILE - TILE / 2
        u = dx * math.cos(turn) + dy * math.sin(turn)
        v = -dx * math.sin(turn) + dy * math.cos(turn)
        # A long hexagon: flat sides along the axis, a point at each end.
        inside = (np.abs(v) <= width) & (np.abs(u) + np.abs(v) * (length - width * 1.4) / width <= length)
        cover |= inside
        side = np.where(inside, np.sign(v) * 0.5 + 0.5, side)
    shape = (TILE, SS, TILE, SS)
    return cover.reshape(shape).mean(axis=(1, 3)), side.reshape(shape).mean(axis=(1, 3))


def make_quartz_ore() -> tuple[np.ndarray, float]:
    rng = np.random.default_rng(42670)
    stone = read_tile("stone")
    cover, side = crystal_mask(rng, 26)
    solid = cover > 0.5
    tile = stone.copy()
    rim = dilate(solid) & ~solid
    tile[rim] = stone[rim] * 0.6
    body = lerp(rgb(0xD6D2C8), rgb(0xF5F3EE), side)
    tile[solid] = body[solid]
    glint = solid & ~np.roll(solid, 1, axis=0) & ~np.roll(solid, 1, axis=1)   # the upper-left corners
    tile[glint] = rgb(0xFFFFFF)
    return tile, float(solid.mean())


def make_lapis_ore() -> tuple[np.ndarray, float]:
    rng = np.random.default_rng(42671)
    stone = read_tile("stone")
    ys, xs = np.mgrid[0:TILE, 0:TILE].astype(np.float64)
    solid = np.zeros((TILE, TILE), dtype=bool)
    for _ in range(15):
        cx, cy = rng.uniform(0, TILE), rng.uniform(0, TILE)
        for _ in range(int(rng.integers(2, 4))):   # a lens is two or three overlapping drops
            ox, oy, r = cx + rng.uniform(-3.5, 3.5), cy + rng.uniform(-2, 2), rng.uniform(2.4, 4.2)
            dx = (xs - ox + TILE / 2) % TILE - TILE / 2
            dy = (ys - oy + TILE / 2) % TILE - TILE / 2
            solid |= (dx / r) ** 2 + (dy / (r * 0.75)) ** 2 <= 1.0
    tile = stone.copy()
    rim = dilate(solid) & ~solid
    tile[rim] = stone[rim] * 0.58
    clouds = torus_noise(rng, 14, 6)
    body = np.where((clouds > 0.25)[..., None], rgb(0x3661C6), np.where((clouds < -0.3)[..., None], rgb(0x1C378A), rgb(0x2549AA)))
    tile[solid] = body[solid]
    glint = solid & ~np.roll(solid, 1, axis=0) & ~np.roll(solid, 1, axis=1)
    tile[glint] = rgb(0x7C9DF0)
    inner = solid & np.roll(solid, 1, axis=0) & np.roll(solid, -1, axis=0) & np.roll(solid, 1, axis=1) & np.roll(solid, -1, axis=1)
    specks = inner & (rng.random((TILE, TILE)) < 0.07)
    tile[specks] = rgb(0xE6BE50)
    return tile, float(solid.mean())


# ---------------------------------------------------------------- gem blocks
def make_quartz_block() -> np.ndarray:
    rng = np.random.default_rng(42672)
    clouds = torus_noise(rng, 16, 4)
    veins = torus_noise(rng, 12, 3)
    tile = lerp(rgb(0xE6E4DC), rgb(0xF6F5F0), clouds * 0.5 + 0.5)
    vein = np.clip(1.0 - np.abs(veins) / 0.05, 0.0, 1.0)
    return lerp(tile, np.broadcast_to(rgb(0xC6C3BA), tile.shape), vein * 0.55)


def make_lapis_block() -> np.ndarray:
    rng = np.random.default_rng(42673)
    clouds = torus_noise(rng, 18, 5)
    veins = torus_noise(rng, 10, 3)
    low = lerp(rgb(0x1B3687), rgb(0x2649AA), clouds + 1.0)
    tile = np.where((clouds > 0)[..., None], lerp(rgb(0x2649AA), rgb(0x3A68CE), clouds), low)
    vein = np.clip(1.0 - np.abs(veins) / 0.028, 0.0, 1.0)
    tile = lerp(tile, np.broadcast_to(rgb(0xBFCBE8), tile.shape), vein * 0.5)
    specks = rng.random((TILE, TILE)) < 0.012
    specks |= np.roll(specks, 1, axis=1) & (rng.random((TILE, TILE)) < 0.4)
    tile[specks] = rgb(0xE2B94C)
    return tile


# ---------------------------------------------------------------- main
def report(key: str, tile: np.ndarray, extra: str = "") -> None:
    mean = tile.reshape(-1, 3).mean(axis=0)
    colour = (int(round(mean[0])) << 16) | (int(round(mean[1])) << 8) | int(round(mean[2]))
    print(f"{key:18s} mean #{colour:06X} = {colour:8d}  contrast {luma(tile).std():.3f}  seam {seam_ratio(luma(tile)):.2f}  {extra}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--only", help="comma-separated keys")
    parser.add_argument("--bundle", action="store_true", help="write the .bytes into client/Assets/Resources/textures")
    args = parser.parse_args()
    only = set(args.only.split(",")) if args.only else None

    quartz_ore, quartz_share = make_quartz_ore()
    lapis_ore, lapis_share = make_lapis_ore()
    fan = make_fan()
    tiles: dict[str, tuple[np.ndarray, str]] = {
        "beehive": (hive_side(False), ""),
        "beehive_full": (hive_side(True), ""),
        "face_beehive_top": (hive_top(), ""),
        "quartz_ore": (quartz_ore, f"ore share {quartz_share:.2f}"),
        "lapis_ore": (lapis_ore, f"ore share {lapis_share:.2f}"),
        "quartz_block": (make_quartz_block(), ""),
        "lapis_block": (make_lapis_block(), ""),
    }
    rows = []
    for key, (tile, extra) in tiles.items():
        if only and key not in only:
            continue
        report(key, tile, extra)
        rows.append((key, [scale(to_image(tile), 4), scale(repeat(to_image(tile), 3), 2)]))
        if args.bundle:
            write_asset(key, to_bytes(tile))
    if not only or "fan" in only:
        report("fan", fan[0], f"{len(fan)} frames")
        strip = Image.new("RGB", (TILE * 4 * len(fan), TILE * 4))
        for i, frame in enumerate(fan):
            strip.paste(scale(to_image(frame), 4), (i * TILE * 4, 0))
        rows.append(("fan", [scale(to_image(fan[0]), 4), strip]))
        if args.bundle:
            write_asset("fan", to_bytes(fan[0]))
            write_asset("fan__anim", b"".join(to_bytes(frame) for frame in fan[1:]))
    if rows:
        sheet(rows, ["x4", "laid / frames"], SHEETS / "hives_gems.png", "Hives & gems (#4267): drawn by rule")


if __name__ == "__main__":
    main()
