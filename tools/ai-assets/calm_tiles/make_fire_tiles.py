# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""The tiles of the burning things (#4519, #4521), drawn by rule from the game's own tiles — no model call, fixed seeds.

A fire cell used to be a cube wearing one flame picture. The flames are drawn by the flame view now (FlameView.cs, the
BlockFlame shader); what burns stays visible under them, and that needs four tiles:

    fire_embers          a bed of embers, laid on the ground under the flames of a burning plant: a ragged round patch of
                         charred ash with glowing coals, the rest transparent (a cut-out);
    fire_charred         a charred block with glowing cracks, for a solid block that burns: the ash tile darkened to
                         charcoal, a net of cracks in it that glow where a slow field of heat is high. Wraps;
    fire_charred_leaves  a charred crown: the leaf tile's own cut-out, burnt thinner, charcoal with glowing leaf edges;
    torch_stick          the torch without its painted flame: the stick and its charred head, the head glowing. The flame
                         view stands the real flame on it. Only the world's chunks wear it — the torch in the hand, in a
                         ship and in the icons keeps its classic tile.

Written to client/Assets/Resources/textures/<key>.bytes (raw 64x64 RGBA32, bottom-up). The glow of all four comes from
the block shader: it adds the tile's own colour times the cell's emission, so the bright cracks and coals shine and the
charcoal stays dark.

    uv run --project tools/ai-assets python tools/ai-assets/calm_tiles/make_fire_tiles.py [--dry-run]
"""
import math
import random
import sys
from pathlib import Path

from PIL import Image

TILE = 64
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
TILES = REPO / "client" / "Assets" / "Resources" / "textures"
OUT = REPO / "tools" / "ai-assets" / "out" / "calm_tiles" / "built"

# The row of the torch tile (0 = the top of the picture) where its charred head begins: everything above it is the
# painted flame. LightMountGeometry.TorchFlameV names the same line for the flame view (1 - row / 64).
TORCH_HEAD_ROW = 25
TORCH_HEAD_ROWS = 5

COAL_DARK = (96, 16, 6)
COAL_HOT = (255, 112, 22)
COAL_WHITE = (255, 206, 96)


def load(key):
    return Image.frombytes("RGBA", (TILE, TILE), (TILES / f"{key}.bytes").read_bytes()).transpose(Image.FLIP_TOP_BOTTOM)


def luma(rgb):
    return (rgb[0] * 299 + rgb[1] * 587 + rgb[2] * 114) / 1000.0


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def scale(rgb, r, g, b):
    return (int(min(255, rgb[0] * r)), int(min(255, rgb[1] * g)), int(min(255, rgb[2] * b)))


def wrap_noise(cells, seed, octaves=3):
    """Value noise over the tile that wraps at its border: `cells` lattice cells across, each octave twice as fine."""
    grids = []
    for o in range(octaves):
        n = cells << o
        rng = random.Random(seed * 7919 + o * 104729)
        grids.append((n, [[rng.random() for _ in range(n)] for _ in range(n)]))
    field = [[0.0] * TILE for _ in range(TILE)]
    for y in range(TILE):
        for x in range(TILE):
            total, norm, amp = 0.0, 0.0, 1.0
            for n, grid in grids:
                fx, fy = x / TILE * n, y / TILE * n
                x0, y0 = int(fx) % n, int(fy) % n
                x1, y1 = (x0 + 1) % n, (y0 + 1) % n
                tx, ty = fx - int(fx), fy - int(fy)
                tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
                top = grid[y0][x0] + (grid[y0][x1] - grid[y0][x0]) * tx
                bottom = grid[y1][x0] + (grid[y1][x1] - grid[y1][x0]) * tx
                total += (top + (bottom - top) * ty) * amp
                norm += amp
                amp *= 0.5
            field[y][x] = total / norm
    return field


def coal(heat):
    """The colour of a coal by its heat 0..1: dark red, orange, a pale yellow heart."""
    if heat < 0.6:
        return mix(COAL_DARK, COAL_HOT, heat / 0.6)
    return mix(COAL_HOT, COAL_WHITE, (heat - 0.6) / 0.4)


def charred_block():
    """Charcoal with a net of glowing cracks. The cracks are the borders of wrapping Voronoi cells."""
    ash = load("ash").load()
    rng = random.Random(4519)
    seeds = [(rng.uniform(0, TILE), rng.uniform(0, TILE)) for _ in range(11)]
    heat = wrap_noise(3, 45191, octaves=2)
    grain = wrap_noise(8, 45192, octaves=2)
    out = Image.new("RGBA", (TILE, TILE))
    op = out.load()
    glowing = 0
    for y in range(TILE):
        for x in range(TILE):
            near = sorted(
                math.hypot(min(abs(x + 0.5 - sx), TILE - abs(x + 0.5 - sx)), min(abs(y + 0.5 - sy), TILE - abs(y + 0.5 - sy)))
                for sx, sy in seeds)
            edge = near[1] - near[0]  # 0 on a border between two cells
            base = scale(ash[x, y][:3], 0.40, 0.35, 0.33)
            base = scale(base, 0.8 + 0.4 * grain[y][x], 0.8 + 0.4 * grain[y][x], 0.8 + 0.4 * grain[y][x])
            h = max(0.0, min(1.0, (heat[y][x] - 0.20) / 0.40))  # the slow field: cold cracks stay dark
            line = max(0.0, 1.0 - edge / 1.7)                   # the crack itself, under two pixels wide
            halo = max(0.0, 1.0 - edge / 4.5) * 0.35 * h        # its glow on the charcoal beside it
            rgb = mix(base, coal(h * (0.55 + 0.45 * line)), line * (0.25 + 0.75 * h))
            rgb = mix(rgb, COAL_DARK, halo)
            op[x, y] = rgb + (255,)
            if line > 0.5 and h > 0.5:
                glowing += 1
    print(f"fire_charred: {glowing} of {TILE * TILE} pixels glow")
    assert 150 <= glowing <= 900, "the cracks should glow, and the block should stay charcoal"
    return out


def ember_bed():
    """A ragged round patch of ash and coals; transparent outside."""
    ash = load("ash").load()
    rim = wrap_noise(4, 45193, octaves=2)
    coals = wrap_noise(7, 45194, octaves=2)
    out = Image.new("RGBA", (TILE, TILE))
    op = out.load()
    kept, glowing, inside_rgb = 0, 0, []
    cx = cy = TILE / 2.0
    for y in range(TILE):
        for x in range(TILE):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            dist = math.hypot(dx, dy)
            # The outline: a radius that wobbles round the patch (the noise is read on a ring, so it closes).
            a = math.atan2(dy, dx)
            ring_x = int((math.cos(a) * 0.5 + 0.5) * (TILE - 1))
            ring_y = int((math.sin(a) * 0.5 + 0.5) * (TILE - 1))
            radius = 24.0 + (rim[ring_y][ring_x] - 0.5) * 11.0
            if dist > radius:
                continue
            depth = (radius - dist) / radius                      # 0 at the rim, 1 in the middle
            base = scale(ash[x, y][:3], 0.52, 0.47, 0.45)
            heat = (coals[y][x] - 0.50) / 0.30 + 0.35 * depth     # hotter toward the middle
            heat *= min(1.0, (radius - dist) / 3.0)               # a charred rim, three pixels wide, without glow
            rgb = mix(base, coal(min(1.0, heat)), min(1.0, max(0.0, heat) * 1.6)) if heat > 0.05 else base
            op[x, y] = rgb + (255,)
            inside_rgb.append(rgb)
            kept += 1
            if heat > 0.5:
                glowing += 1
    fill = tuple(sum(c[i] for c in inside_rgb) // len(inside_rgb) for i in range(3))  # no dark fringe under filtering
    for y in range(TILE):
        for x in range(TILE):
            if op[x, y][3] == 0:
                op[x, y] = fill + (0,)
    print(f"fire_embers: {kept} of {TILE * TILE} pixels kept, {glowing} of them glow")
    assert kept >= TILE * TILE // 4 and TILE * TILE - kept >= TILE * TILE // 4, "a patch, not a full tile"
    assert glowing >= kept // 8, "a bed of embers needs coals"
    return out


def charred_leaves():
    """The leaf tile's cut-out, burnt thinner: charcoal leaves whose edges glow."""
    leaves = load("tree_leaves").load()
    holes = wrap_noise(6, 45195, octaves=2)
    sparks = wrap_noise(9, 45196, octaves=2)
    solid = [[leaves[x, y][3] >= 128 and holes[y][x] > 0.36 for x in range(TILE)] for y in range(TILE)]
    out = Image.new("RGBA", (TILE, TILE))
    op = out.load()
    kept = glowing = 0
    for y in range(TILE):
        for x in range(TILE):
            if not solid[y][x]:
                op[x, y] = (38, 30, 27, 0)  # the charcoal's colour under the cut
                continue
            lum = luma(leaves[x, y][:3]) / 255.0
            rgb = mix((24, 19, 17), (70, 58, 52), lum)
            edge = any(not solid[(y + dy) % TILE][(x + dx) % TILE] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            s = sparks[y][x]
            if edge and s > 0.42:
                rgb = coal(min(1.0, (s - 0.42) / 0.36))
                glowing += 1
            elif s > 0.74:
                rgb = coal(0.3)
                glowing += 1
            op[x, y] = rgb + (255,)
            kept += 1
    print(f"fire_charred_leaves: {kept} of {TILE * TILE} pixels kept, {glowing} of them glow")
    assert TILE * TILE * 3 // 10 <= kept <= TILE * TILE * 8 // 10, "a crown you can see through, and still a crown"
    assert glowing >= kept // 12, "the leaf edges should glow"
    return out


def torch_stick():
    """The torch without its painted flame; the charred head glows."""
    torch = load("torch")
    px = torch.load()

    def row(y):
        cells = [px[x, y] for x in range(TILE) if px[x, y][3] >= 128]
        return len(cells), (sum(luma(c[:3]) for c in cells) / len(cells) if cells else 0.0)

    # The head is the dark band under the flame: the first dark row below the bright ones.
    head = next(y for y in range(8, TILE) if row(y)[0] > 0 and row(y)[1] < 80)
    assert head == TORCH_HEAD_ROW, f"the torch tile's head moved to row {head}: update LightMountGeometry.TorchFlameV"
    stick = [px[x, y][:3] for y in range(head + TORCH_HEAD_ROWS, TILE) for x in range(TILE) if px[x, y][3] >= 128]
    fill = tuple(sum(c[i] for c in stick) // len(stick) for i in range(3))
    out = Image.new("RGBA", (TILE, TILE))
    op = out.load()
    kept = 0
    for y in range(TILE):
        for x in range(TILE):
            r, g, b, a = px[x, y]
            if y < head or a < 128:
                op[x, y] = fill + (0,)
                continue
            rgb = (r, g, b)
            if y < head + TORCH_HEAD_ROWS:
                rgb = mix(rgb, COAL_HOT, 0.6 - 0.1 * (y - head))  # the head glows, most at its top
            op[x, y] = rgb + (255,)
            kept += 1
    print(f"torch_stick: {kept} of {TILE * TILE} pixels kept, the flame above row {head} cut")
    assert kept >= TILE * TILE // 20, "the stick itself was cut away"
    return out


def main():
    tiles = {
        "fire_charred": charred_block(),
        "fire_embers": ember_bed(),
        "fire_charred_leaves": charred_leaves(),
        "torch_stick": torch_stick(),
    }
    OUT.mkdir(parents=True, exist_ok=True)
    for key, image in tiles.items():
        image.save(OUT / f"{key}.png")
        if "--dry-run" not in sys.argv:
            (TILES / f"{key}.bytes").write_bytes(image.transpose(Image.FLIP_TOP_BOTTOM).tobytes())
            print("  written to", TILES / f"{key}.bytes")


if __name__ == "__main__":
    main()
