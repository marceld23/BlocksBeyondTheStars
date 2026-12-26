# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Step 2 (free): turns the raw grey pictures into the shipped surface forms, client/SurfaceForms/form_*.bytes.

A form is raw height: 512 x 512 bytes, no header, BOTTOM row first, 0 = lowest, 255 = highest, a patch of 2 x 2 m that
wraps on both axes. What the calculation does to a picture, in this order:
  wrap     the model's borders fit almost: the rest of the step is taken out over the whole picture, and only where that
           is not enough the border fades into a copy shifted by half
  denoise  the model's grain goes (a bilateral filter: a flat stays flat, an edge stays an edge), because the client
           reads SLOPES and a grain of one level is a rough surface there
  slopes   the steepest faces are eased and the height is solved again from the slopes: a cliff of one texel aliases
  level    the slow light and dark patches are eased, so no single spot shows the repetition from afar
  range    the full range with soft ends (a hard clip would leave flat plateaus)
Crystal is calculated without a picture: flat, slightly tilted faces with bevelled edges.

    uv run --project tools/ai-assets --with numpy --with scipy python tools/ai-assets/surface_forms/build_surface_forms.py \
        [--only sand,ice] [--out client/SurfaceForms] [--sheets <folder>]
"""
from __future__ import annotations

import argparse
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, grey_closing, median_filter

REPO = Path(__file__).resolve().parents[3]
RAW = REPO / "tools" / "ai-assets" / "out" / "surface_forms" / "raw"
DEST = REPO / "client" / "SurfaceForms"
SIZE = 512
FADE_ABOVE = 1.6  # a border step this much larger than an ordinary step between two texels is still seen


@dataclass(frozen=True)
class Recipe:
    """How far a form is eased. grain: size of the grain in levels; steep: slope limit in levels per texel; level: share
    of the slow patches that goes; reach: their size in texels; plates: they end at edges (whole plates of rock);
    passes: how often the grain is filtered; cracks: hairlines are kept apart from that filter (ice); knots: share of the deep round holes that is filled (wood)."""
    grain: float = 0.0
    passes: int = 1
    cracks: bool = False
    knots: float = 0.0
    steep: float = 0.0
    level: float = 0.0
    reach: float = 28.0
    plates: bool = False


# The order is the order of the layers in the client.
FORMS: dict[str, Recipe] = {
    "sand": Recipe(grain=3, steep=26, level=.35),
    "earth": Recipe(grain=2, steep=30, level=.5),
    "rock": Recipe(grain=3, steep=24, level=.75, reach=31, plates=True),
    "layered_rock": Recipe(grain=3, steep=26, level=.5, reach=9, plates=True),
    "coarse_rock": Recipe(grain=3, steep=18, level=.6),
    "snow": Recipe(grain=6, passes=2, steep=12, level=.4),
    "ice": Recipe(grain=7, passes=4, cracks=True, steep=14, level=.65, reach=20),
    "crystal": Recipe(),
    "bark": Recipe(grain=2, steep=28, level=.55),
    "wood": Recipe(grain=4, knots=.75, steep=22, level=.35, reach=16),
}


def seam(h: np.ndarray) -> float:
    """The larger of the two border steps, measured in ordinary steps between two texels (1 = no seam)."""
    return max(float(np.abs(h.take(0, a) - h.take(-1, a)).mean() / np.abs(np.diff(h, axis=a)).mean()) for a in (0, 1))


def frequencies() -> tuple[np.ndarray, np.ndarray]:
    q = np.arange(SIZE) * 2 * np.pi / SIZE
    return np.meshgrid(q, q)


def solve(divergence: np.ndarray) -> np.ndarray:
    """The wrapping height whose Laplacian is this field (mean zero)."""
    qx, qy = frequencies()
    d = 2 * np.cos(qx) + 2 * np.cos(qy) - 4
    d[0, 0] = 1
    s = np.fft.fft2(divergence) / d
    s[0, 0] = 0
    return np.real(np.fft.ifft2(s))


def periodic(h: np.ndarray) -> np.ndarray:
    """Periodic plus smooth decomposition (Moisan): takes the step between opposite borders out as one smooth field."""
    v = np.zeros_like(h)
    # The step a surface would make there anyway (the mean of its two neighbours) stays, or the border would be flat.
    down = h[0] - h[-1] - ((h[-1] - h[-2]) + (h[1] - h[0])) / 2
    right = h[:, 0] - h[:, -1] - ((h[:, -1] - h[:, -2]) + (h[:, 1] - h[:, 0])) / 2
    v[0] -= down
    v[-1] += down
    v[:, 0] -= right
    v[:, -1] += right
    return h - solve(v)


def fade_borders(h: np.ndarray, band: float = .16) -> np.ndarray:
    """Near the border only: into a copy shifted by half. Divided by the root of the squares, so the band is not flatter."""
    for ax in (1, 0):
        x = np.abs((np.arange(SIZE) + .5) / SIZE - .5) * 2
        w = np.clip((x - (1 - band)) / band, 0, 1)
        w = w * w * (3 - 2 * w)
        w = w[None] if ax else w[:, None]
        h = (h * (1 - w) + np.roll(h, SIZE // 2, ax) * w) / np.sqrt((1 - w) ** 2 + w ** 2)
    return h


def denoise(h: np.ndarray, grain: float, radius: int = 3) -> np.ndarray:
    total = np.zeros_like(h)
    weight = np.zeros_like(h)
    for dy in range(-radius, radius + 1):
        for dx in range(-radius, radius + 1):
            s = np.roll(h, (dy, dx), (0, 1))
            w = np.exp(-(dx * dx + dy * dy) / (2 * 1.6 ** 2) - ((s - h) / grain) ** 2 / 2)
            total += w * s
            weight += w
    return total / weight


def split_cracks(h: np.ndarray, width: int = 9, ground: float = 9) -> tuple[np.ndarray, np.ndarray]:
    """The surface without its hairlines, and the depth of the hairlines: a filter strong enough for smooth ice would
    break them into dashes."""
    filled = grey_closing(h, size=(width, width), mode="wrap")
    depth = np.clip(filled - h - ground, 0, None)
    return gaussian_filter(np.where(depth > 0, filled, h), 1.2, mode="wrap"), gaussian_filter(depth, .7, mode="wrap")


def ease_slopes(h: np.ndarray, limit: float) -> np.ndarray:
    """No face steeper than the limit, all others as they are; the height is solved again from the slopes."""
    for _ in range(4):  # eased slopes no longer fit together exactly: solving brings a part of a cliff back
        gx = np.roll(h, -1, 1) - h
        gy = np.roll(h, -1, 0) - h
        k = 1 / (1 + (np.hypot(gx, gy) / limit) ** 4) ** .25
        gx, gy = gx * k, gy * k
        h = solve(gx - np.roll(gx, 1, 1) + gy - np.roll(gy, 1, 0))
    return h


def level(h: np.ndarray, r: Recipe) -> np.ndarray:
    """Takes a share of the slow patches out. Rock: whole plates move (a median keeps their edges), nothing is domed."""
    if r.plates:
        slow = gaussian_filter(median_filter(h, size=int(r.reach) * 2 + 1, mode="wrap"), 2, mode="wrap")
    else:
        slow = gaussian_filter(h, r.reach, mode="wrap")
    return h - r.level * (slow - slow.mean())


def fill_knots(h: np.ndarray, share: float, length: int = 45) -> np.ndarray:
    """The dark eyes of the knots show the repetition first. A groove of the grain is longer than the window along the
    grain and stays, a hole is shorter and is filled."""
    hole = grey_closing(h, size=(1, length), mode="wrap") - h
    deep = np.clip(hole - np.percentile(hole, 97), 0, None)
    return h + share * gaussian_filter(deep, 1.5, mode="wrap")


def full_range(h: np.ndarray, knee: float = .05) -> np.ndarray:
    """0..255, the lowest and highest hundredth pressed together smoothly instead of cut off."""
    lo, hi = np.percentile(h, [1, 99])
    x = knee + (h - lo) / (hi - lo) * (1 - 2 * knee)
    x = np.where(x < knee, knee * np.exp(np.minimum(x - knee, 0) / knee), x)
    x = np.where(x > 1 - knee, 1 - knee * np.exp(-np.maximum(x - 1 + knee, 0) / knee), x)
    return (x - x.min()) / (x.max() - x.min()) * 255


def scatter(rng: np.random.Generator, count: int, apart: float) -> np.ndarray:
    """Points in the unit square, none closer to another than this (measured round the border)."""
    points: list[np.ndarray] = []
    while len(points) < count:
        q = rng.random(2)
        if all(np.hypot(*((q - p + .5) % 1 - .5)) > apart for p in points):
            points.append(q)
    return np.array(points)


def crystal(count: int = 17, seed: int = 38, fine: int = 2) -> np.ndarray:
    """Low blunt crystals grown together: each is a pyramid of six or seven flat sides, cut off by a slightly tilted
    face, and the higher one wins. So every part is a plane and every meeting of two is a straight edge."""
    rng = np.random.default_rng(seed)
    n = SIZE * fine
    g = (np.arange(n) + .5) / n
    x, y = np.meshgrid(g, g)
    best = np.full((n, n), -9.0)
    for p in scatter(rng, count, .19):
        dx, dy = (x - p[0] + .5) % 1 - .5, (y - p[1] + .5) % 1 - .5
        sides = int(rng.integers(6, 8))
        turn = (np.arange(sides) + rng.uniform(-.22, .22, sides)) * 2 * np.pi / sides + rng.uniform(0, 6.28)
        reach = rng.uniform(.9, 1.15, sides)
        side = np.max([(dx * np.cos(t) + dy * np.sin(t)) * r for t, r in zip(turn, reach)], axis=0)
        tilt, way = rng.uniform(.3, .5), rng.uniform(0, 2 * np.pi)
        top = rng.uniform(-.04, .04) + (dx * np.cos(way) + dy * np.sin(way)) * tilt
        best = np.maximum(best, np.minimum(top, .33 - side * 2.2 + rng.uniform(-.03, .03)))
    h = best.reshape(SIZE, fine, SIZE, fine).mean((1, 3))
    return gaussian_filter(h, 1.0, mode="wrap")  # an edge two texels wide instead of a cut


def build(key: str) -> np.ndarray:
    """One form as float heights 0..255, top row first (as a picture is)."""
    if key == "crystal":
        h = crystal()
        return (h - h.min()) / (h.max() - h.min()) * 255  # no soft ends: they would bend the highest and lowest faces
    r = FORMS[key]
    h = np.asarray(Image.open(RAW / f"{key}.png").convert("L").convert("F").resize((SIZE, SIZE), Image.BOX), np.float64)
    h = periodic(h - h.mean())
    if seam(h) > FADE_ABOVE:
        h = periodic(fade_borders(h))
    h, cracks = split_cracks(h) if r.cracks else (h, 0.0)
    for _ in range(r.passes):
        h = denoise(h, r.grain)
    h = h - cracks
    if r.knots > 0:
        h = fill_knots(h, r.knots)
    h = ease_slopes(h, r.steep)
    return full_range(level(h, r))


def report(key: str, h: np.ndarray) -> str:
    sx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    sy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    m = np.hypot(sx, sy)
    steep = m > np.percentile(m, 95)
    slow = gaussian_filter(h, SIZE / 16, mode="wrap").std() / h.std()
    return (f"{key:13s} seam {seam(h):.2f} mean {h.mean():5.1f} slope median {np.median(m):5.2f} p95 {np.percentile(m, 95):5.1f} "
            f"max {m.max():5.1f} steep faces right/left {(sx[steep] > 0).mean():.2f} down/up {(sy[steep] > 0).mean():.2f} "
            f"slow patches {slow:.2f}")


def lit(h: np.ndarray, metres: float = .04) -> np.ndarray:
    """The form under one low sun, for looking at it (not for the game)."""
    s = metres / 255 * SIZE / 2
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2 * s
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2 * s
    n = 1 / np.sqrt(1 + dx * dx + dy * dy)
    light = np.clip((dx * .55 + dy * .5 + .67) * n, 0, 1)
    return (np.clip(light * 170 + (h - h.mean()) * .12, 0, 255)).astype(np.uint8)


def write_sheet(key: str, h: np.ndarray, folder: Path) -> None:
    """Left the height, right lit; above 4 x 4 (does it repeat?), below one patch with the border through the middle."""
    folder.mkdir(parents=True, exist_ok=True)
    s = Image.new("L", (2050, 1560))
    for i, img in enumerate((h.astype(np.uint8), lit(h))):
        s.paste(Image.fromarray(np.tile(img, (4, 4))).resize((1020, 1020), Image.BOX), (i * 1030, 0))
        s.paste(Image.fromarray(np.roll(img, (SIZE // 2, SIZE // 2), (0, 1))), (i * 1030, 1030))
        s.paste(Image.fromarray(img).resize((500, 500), Image.LANCZOS), (i * 1030 + 520, 1030))
    s.save(folder / f"form_{key}.png")


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", default=None, help="comma-separated forms (default: all ten)")
    ap.add_argument("--out", type=Path, default=DEST)
    ap.add_argument("--sheets", type=Path, default=None, help="also write a picture of every form for looking at it")
    args = ap.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    for key in args.only.split(",") if args.only else FORMS:
        h = np.round(build(key))
        (args.out / f"form_{key}.bytes").write_bytes(h[::-1].astype(np.uint8).tobytes())
        if args.sheets:
            write_sheet(key, h, args.sheets)
        print(report(key, h))


if __name__ == "__main__":
    main()
