"""Writes the hand lists of the giants a rule cannot refine (#4818): data/structure_trims/<key>.json.

    uv run --no-project python tools/landmarks/structure_trims.py                      writes every list
    uv run --no-project python tools/landmarks/structure_trims.py eifelnyde            only this one
    uv run --no-project python tools/landmarks/structure_trims.py --check              changes nothing, fails when a file is out of date

The landmark templates stay as they are: a list is laid over the finished building in worlds of refined structures, after
the ruin pass, and only where its block still stands. What each building gets:

- the opera's sails: every tile takes the form closest to the exact curve of their script;
- the pyramids: a corner stone that falls to both faces where the casing had a little pyramid; the steps are the likeness;
- Eifelnyde: chamfered corner stones up its four stepped edges, a round roof on the lantern at the top;
- the leaning tower, the black gate, the Portasseum: round walls and bands without teeth, shoulders on the arches;
- the statues: pedestal, star terrace and robe. Faces, hands and what they hold stay as they are;
- the two television towers: their round shafts.
"""
from __future__ import annotations

import math
import sys

import earth_pyramid
import earth_shell_hall
import earth_statue
import leaning_tower as tower
import porta_nigra as gate
import portasseum as arena
import shapecode as sc
import singer_statue
from _trimlist import (
    DOWN,
    EAST,
    FLAT,
    NORTH,
    SOUTH,
    UP,
    WEST,
    Body,
    Cell,
    Cut,
    path,
    text,
)

OFF = {"off": True}
RUIN = {"profile": "ruin"}
STONES = ("travertine", "sandstone", "blackened_sandstone", "stone")


def upright(a: Cell, b: Cell) -> bool:
    return a in FLAT and b in FLAT


def hanging(a: Cell, b: Cell) -> bool:
    return DOWN in (a, b)


def opera() -> tuple[dict, Body]:
    b = Body("earth_sydney_opera", ("travertine",), also_closed=("granite",))
    shells = [s for group in earth_shell_hall.sails() for s in group]
    b.fit(b.full, lambda x, y, z: any(s.inside(x, y, z) for s in shells), margin=-0.44)
    return OFF, b


def pyramid(key: str, half: int) -> tuple[dict, Body]:
    small = sc.pack(sc.PYRAMID)
    b = Body(key, ("travertine", "granite"), only=lambda look: look.get("shape") == small)
    cx, cz = half, half + earth_pyramid.MARGIN
    for x, y, z in b.solid:
        b.cuts[(x, y, z)] = Cut("corner", UP, WEST if x < cx else EAST, SOUTH if z < cz else NORTH)
    return OFF, b


def eifelnyde() -> tuple[dict, Body]:
    b = Body("eifelnyde", ("travertine", "sandstone", "bronze_block"), above=-1)
    for y in range(60):
        lo, hi = y // 2, 140 - y // 2
        b.corners([(x, y, z) for x in (lo, hi) for z in (lo, hi)])
    b.steps([p for p in b.full if p[1] >= 60 + 168 + 5], reach=6)
    return OFF, b


def leaning_tower() -> tuple[dict, Body]:
    """The drum behind the arcades and all that stands out from it; the stair inside stays."""
    b = Body("leaning_tower", STONES, ways=1)
    span: dict[int, tuple[int, int]] = {}
    for x, y, _ in b.solid:
        lo, hi = span.get(y, (x, x))
        span[y] = min(lo, x), max(hi, x)
    outer = [p for p in b.full if math.hypot(p[0] - sum(span[p[1]]) / 2, p[2] - tower.C) >= tower.R_CORE - 1]
    b.steps(outer, reach=9, pairs=upright)
    return RUIN, b


def porta_nigra() -> tuple[dict, Body]:
    """The round fronts of its towers and the arches of its passages. The bands and the windows stay: with
    the broken edges of the ruin there is no room for more."""
    b = Body("porta_nigra", STONES, ways=1)
    z = gate.APSE_Z + 1                                  # normalized: the half columns stand one row before the wall
    centres = [gate.apse_centre(t) + 1 for t in (gate.WEST, gate.EAST)]
    front = {p for p in b.full if p[2] < z and any(-0.8 < math.hypot(p[0] - c, p[2] - z) - gate.APSE_R < 1.7 for c in centres)}
    b.steps(front, reach=9, pairs=upright)
    b.drop_short(4)
    b.steps([p for p in b.full - front if p[1] < gate.F[1]], reach=5, pairs=hanging, both=True, alone=True)
    return {"profile": "fallen_giant"}, b


def portasseum() -> tuple[dict, Body]:
    """The four cornices run round instead of toothed. Its arches are flat heads of two and three blocks: nothing to cut."""
    b = Body("portasseum", STONES, ways=1)
    rows = [arena.G + y for y in arena.CORNICES]
    b.steps([p for p in b.full if p[1] in rows and arena.DMAP.get((p[0], p[2]), 99.0) < 0], reach=40, pairs=upright, alone=True)
    return {"profile": "fallen_giant"}, b

def pedestal(b: Body, floor: int, feet: int) -> None:
    """A square pedestal between its terrace and the figure's feet: the upper edge of its foot, the lower edge of what
    stands out above."""
    body = [p for p in b.full if floor + 1 < p[1] < feet]
    b.rim(body, UP)
    b.rim(body, DOWN, thin=True)
    b.join()


def new_york() -> tuple[dict, Body]:
    b = Body("earth_new_york_statue", ("travertine", "granite", "stone", "verdigris_copper"), also_closed=("concrete", "iron_block"), above=-1)
    feet = earth_statue.PED_TOP + 1
    b.steps([p for p in b.full if p[1] <= earth_statue.STAR_H and b.cells[p][1] == "stone"], pairs=upright)
    pedestal(b, earth_statue.STAR_H, feet)
    return OFF, b


def singer() -> tuple[dict, Body]:
    b = Body("singer_statue", ("travertine",), above=-1)
    feet = singer_statue.PED_TOP + 1
    b.steps([p for p in b.full if p[1] <= singer_statue.STAR_H], pairs=upright)
    pedestal(b, singer_statue.STAR_H, feet)
    b.steps([p for p in b.full if feet <= p[1] < feet + singer_statue.WAIST_Y - 2 and b.cells[p][2] != singer_statue.SASH], pairs=upright)
    b.drop_short(3)
    return OFF, b


def rio() -> tuple[dict, Body]:
    b = Body("earth_rio_statue", ("travertine",), above=-1, ways=1)
    c, (_, top) = earth_statue.RIO_C, earth_statue.RIO_PED
    b.rim([p for p in b.full if p[1] == top], UP)
    b.join()
    figure = [p for p in b.full if p[1] > top and abs(p[0] - c) < 13]
    b.steps([p for p in b.full if top < p[1] <= top + 23], pairs=hanging)
    b.steps([p for p in figure if p[1] <= top + 20], pairs=upright)
    b.drop_short(3)
    return OFF, b


def soundi() -> tuple[dict, Body]:
    """Only the foot of the pedestal: the figure is all face and fur, and crystals sit in every third block of the cornice."""
    b = Body("soundi_statue", ("carved_obsidian", "obsidian"), also_closed=("travertine", "resonance_crystal"), above=-1)
    b.rim([p for p in b.full if p[1] == 1], UP)
    b.join()
    return OFF, b

def berlin() -> tuple[dict, Body]:
    """Its round shaft; the sphere is metal and glass and stays."""
    b = Body("earth_berlin_tv_tower", ("concrete",), ways=2)
    b.steps(b.full, reach=9, pairs=upright)
    return OFF, b


def toronto() -> tuple[dict, Body]:
    """Its round shaft over the three legs; the legs are fins that thin out row by row and stay."""
    b = Body("earth_toronto_tower", ("concrete", "iron_block"), also_closed=("steel_floor",), ways=2)
    b.steps([p for p in b.full if p[1] > 140], reach=9, pairs=upright)
    b.drop_short(3)
    return OFF, b


BUILDERS = {
    "earth_sydney_opera": opera,
    "earth_pyramid_great": lambda: pyramid("earth_pyramid_great", 115),
    "earth_pyramid_second": lambda: pyramid("earth_pyramid_second", 107),
    "earth_pyramid_third": lambda: pyramid("earth_pyramid_third", 52),
    "eifelnyde": eifelnyde,
    "leaning_tower": leaning_tower,
    "porta_nigra": porta_nigra,
    "portasseum": portasseum,
    "earth_new_york_statue": new_york,
    "earth_rio_statue": rio,
    "singer_statue": singer,
    "soundi_statue": soundi,
    "earth_berlin_tv_tower": berlin,
    "earth_toronto_tower": toronto,
}


def main(args: list[str]) -> int:
    check = "--check" in args
    keys = [a for a in args if not a.startswith("--")] or list(BUILDERS)
    stale = 0
    for key in keys:
        header, body = BUILDERS[key]()
        body.drop_lonely()
        entries = body.entries()
        new = text(header, entries)
        file = path(key)
        old = file.read_text(encoding="utf-8") if file.exists() else ""
        kinds: dict[str, int] = {}
        for c in body.cuts.values():
            kinds[c.kind] = kinds.get(c.kind, 0) + 1
        print(f"{key}: {len(entries)} cells {kinds}, at most {body.densest()} in a chunk, {len(new):,} bytes"
              + ("" if new == old else " - OUT OF DATE" if check else " - written"), flush=True)
        stale += new != old
        if not check and new != old:
            file.write_text(new, encoding="utf-8", newline="\n")
    return 1 if check and stale else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
