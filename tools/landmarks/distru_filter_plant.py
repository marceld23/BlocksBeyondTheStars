"""DISTRU Filter Plant: the DISTRU-Corporation's air and water cleaning plant on Toxica-Maxima (#4446).

A fenced yard of dark concrete; through the yellow gantry with the company name you come in. On the left the low control
building — grey walls, a window band, a hazard foot — with its door to the front; inside, consoles along the back wall
and a ladder shaft up to the fenced roof. Across the yard lie three settling basins, the water in them going from dark
green to clear: the first one holds what comes in, the last one what goes out. Behind them, in a row, stand five tall
scrubber towers with yellow rings and wide intake funnels on top (red lights on the funnels' rims); a pipe on posts joins
their feet, and a thick pipe from each tower bends down into the ground. Lamps on posts light the yard.

Four workers (`npc look=distru_worker job=distru_worker`): two in the control building, one between the basins, one at a
tower's foot. Intact, protected, a fixed landmark of every Toxica-Maxima from terrain generation 56 on.

    uv run --no-project python tools/landmarks/distru_filter_plant.py
    uv run --no-project python tools/landmarks/preview.py distru_filter_plant --cut y=2
"""
from __future__ import annotations

from _distru import (
    DARK,
    FLOOR,
    GLASS,
    GREY_LIGHT,
    PANEL,
    PIPE,
    PIPE_TRIM,
    RAIL,
    SLAB,
    STEEL_WALL,
    TRIM,
    WALL,
    crew,
    distru_design,
    hazard,
    pipe,
    post_lamp,
    sign,
)
from _earth import fence_rail, ladder_shaft, ring_lights
from geom import Design, Mat

W, L = 124, 90                        # the yard (x, z)
BX0, BX1, BZ0, BZ1 = 6, 35, 6, 25     # the control building's outer walls
ROOF = 11                             # the control building's roof row
TOWER_Z = 72                          # the scrubber towers' row (centres)
TOWERS = ((16, 60), (38, 66), (60, 72), (82, 66), (104, 60))  # (x, top row)
TOWER_R = 6
HEADER_Z = 58                         # the pipe on posts along the towers' feet
BASINS = (                            # x0, x1 and what the water looks like
    (12, 38, Mat("concrete", tint=0x3D5A1E)),
    (48, 74, Mat("concrete", tint=0x6F8F3A)),
    (84, 110, Mat("glass", tint=0x7FD4E8)),
)
BASIN_Z0, BASIN_Z1 = 32, 52
CONCRETE = Mat("concrete", tint=GREY_LIGHT)


def rect_edge(x0: int, z0: int, x1: int, z1: int, y: int) -> set[tuple[int, int, int]]:
    """The cells round the edge of the rectangle x0..x1 by z0..z1 on row y."""
    return {(x, y, z) for x in range(x0, x1 + 1) for z in (z0, z1)} | {(x, y, z) for x in (x0, x1) for z in range(z0, z1 + 1)}


def yard(d: Design) -> None:
    """The slab, the fence with a gate on every side, the gantry with the company sign, lamps on posts."""
    d.box(0, 0, 0, W - 1, 0, L - 1, SLAB)
    gaps = {(x, 0) for x in range(50, 74)} | {(x, L - 1) for x in range(56, 68)}
    gaps |= {(0, z) for z in range(40, 48)} | {(W - 1, z) for z in range(40, 48)}
    fence_rail(d, {c for c in rect_edge(0, 0, W - 1, L - 1, 1) if (c[0], c[2]) not in gaps}, RAIL)
    d.fill({(x, 0, z) for x in range(50, 74) for z in range(4)}, hazard)
    panel = sign(d, "DISTRU", 62, 14, 2, max_width=40, scale=1)
    xs = sorted({c[0] for c in panel})
    for x in (xs[0], xs[0] + 1, xs[-1] - 1, xs[-1]):                 # the gantry's legs
        d.box(x, 1, 2, x, 13, 2, TRIM)
        d.put(x, 1, 2, DARK)
    for x, z in ((48, 6), (76, 6), (44, 28), (80, 28), (8, 40), (116, 40), (44, 56), (80, 56), (30, 86), (94, 86)):
        post_lamp(d, x, z)


def control_building(d: Design) -> None:
    """The control building: walls with a window band and a hazard foot, a door to the front, consoles inside, lanterns
    under the ceiling, a ladder shaft up to the fenced roof."""
    d.shell(BX0, 1, BZ0, BX1, ROOF - 1, BZ1, PANEL)
    walls = d.block_cells("metal_panel")
    d.fill({c for c in walls if c[1] <= 2}, hazard, where="blocks")
    d.fill({c for c in walls if c[1] in (4, 5, 6) and (c[0] + c[2]) % 5 != 0}, GLASS, where="blocks")
    d.fill({c for c in walls if c[1] == ROOF - 1}, TRIM, where="blocks")
    d.box(BX0 + 1, 0, BZ0 + 1, BX1 - 1, 0, BZ1 - 1, FLOOR)
    d.box(BX0, ROOF, BZ0, BX1, ROOF, BZ1, WALL)
    fence_rail(d, rect_edge(BX0, BZ0, BX1, BZ1, ROOF + 1), RAIL)
    d.doorway(19, 1, BZ0, 2, 3, "x", "hinge")
    for x in range(14, BX1):                                          # consoles along the back wall
        d.put(x, 1, BZ1 - 1, Mat("lab_panel"))
    d.box(22, 1, 14, 26, 1, 15, Mat("lab_panel"))                     # the big desk in the middle
    for x, z in ((14, 12), (28, 12), (20, 20), (30, 20)):
        d.put(x, ROOF - 1, z, "lantern")
    ladder_shaft(d, 8, 10, floors=[1, ROOF + 1], opening="+z", walls=Mat("steel_wall"))
    for x, z in ((BX0 + 1, BZ1 - 1), (BX1 - 1, BZ1 - 1), (BX1 - 1, BZ0 + 1)):
        d.put(x, ROOF + 1, z, "lantern")
    for x in (17, 22):                                                # lamps beside the door, outside
        d.put(x, 4, BZ0, "light_white")


def basins(d: Design) -> None:
    """The three settling basins: a concrete rim two rows high, the water one row deep, darker in the first."""
    for x0, x1, water in BASINS:
        d.box(x0, 1, BASIN_Z0, x1, 1, BASIN_Z1, water)
        d.fill(rect_edge(x0, BASIN_Z0, x1, BASIN_Z1, 1) | rect_edge(x0, BASIN_Z0, x1, BASIN_Z1, 2), WALL)
        d.fill(rect_edge(x0, BASIN_Z0, x1, BASIN_Z1, 2), lambda x, y, z: TRIM if (x + z) % 4 < 2 else WALL)


def scrubber(d: Design, cx: int, top: int) -> None:
    """A scrubber tower: a concrete drum with yellow rings, an intake funnel on top (a dark floor one row under its rim,
    so it is a dip, not a pit), red lights round the rim, and a thick pipe out of its back bending down into the ground."""
    cz = TOWER_Z
    d.cylinder(cx, cz, 1, top, TOWER_R, CONCRETE, wall=1)
    for y in range(8, top - 2, 12):
        d.ring(cx, cz, y, y + 1, TOWER_R + 0.8, 1, TRIM)
    d.ring(cx, cz, 1, 2, TOWER_R + 0.8, 1, hazard)
    d.cone(cx, cz, top + 6, top + 1, TOWER_R + 3, STEEL_WALL, r1=TOWER_R, wall=1)  # upside down: open at the top
    d.disc(cx, cz, top + 5, TOWER_R + 2, DARK, where="empty")
    d.ring(cx, cz, top + 6, top + 6, TOWER_R + 3, 1, TRIM)
    ring_lights(d, cx, cz, top + 7, TOWER_R + 2.5, 4, block="light_red")
    back = cz + TOWER_R + 1
    pipe(d, [(cx, 14, back), (cx, 14, back + 6), (cx, 1, back + 6)], r=1.5)
    d.ring(cx, cz=back + 6, y0=1, y1=2, r=3, wall=1, m=PIPE_TRIM)


def header_pipe(d: Design) -> None:
    """The pipe on posts along the towers' feet (its underside on row 4: you walk beneath it) and a riser into each."""
    xs = [x for x, _ in TOWERS]
    pipe(d, [(xs[0] - 4, 5, HEADER_Z), (xs[-1] + 4, 5, HEADER_Z)])
    for x in range(xs[0] - 4, xs[-1] + 5, 8):
        d.box(x, 1, HEADER_Z, x, 3, HEADER_Z, PIPE)
    for x in xs:
        pipe(d, [(x, 5, HEADER_Z), (x, 5, TOWER_Z - TOWER_R - 1)], collars=False)


def workers(d: Design) -> None:
    crew(d, 16, 1, 18)                                                # in the control building
    crew(d, 29, 1, 11)
    crew(d, 43, 1, 42)                                                # between the basins
    crew(d, 63, 1, 62)                                                # at a tower's foot


def build() -> Design:
    d = distru_design("distru_filter_plant", "DISTRU Filter Plant")
    yard(d)
    control_building(d)
    basins(d)
    for cx, top in TOWERS:
        scrubber(d, cx, top)
    header_pipe(d)
    workers(d)
    return d


if __name__ == "__main__":
    build().write()
