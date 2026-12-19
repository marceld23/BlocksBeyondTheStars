"""Shared pieces of the DISTRU-Corporation's two plants on Toxica-Maxima (#4446): the header both carry, the company's
colours, the hazard stripes, pipes on posts, post lamps, the company sign and the crew markers.

The plants are FIXED landmarks of the planet type `toxica_maxima` (data/planets.json `fixedLandmarks`) from terrain
generation 56 on: intact, protected, staffed. DISTRU yellow is the trim of every building; walls are grey concrete and
metal, floors steel. Existing blocks only. Not a landmark script itself (the leading underscore keeps
tools/gen_landmarks.py from running it).
"""
from __future__ import annotations

import itertools

import shapecode as sc
import solids
from geom import Design, Mat

Cell = tuple[int, int, int]

GENERATION = 56                     # WorldDescription.WreckSignsGeneration: older worlds keep their Toxica-Maxima
PLANET = "toxica_maxima"

YELLOW = 0xF2C81E                   # DISTRU yellow — the suit's yellow too (PlayerAvatar / NpcView)
YELLOW_DARK = 0xC79C12              # the fold yellow
BLACK = 0x1C1C1F                    # boots, masks, letters, the dark half of a hazard stripe
GREY = 0x8C9096                     # wall concrete
GREY_DARK = 0x5A5E63                # the yard's slab
GREY_LIGHT = 0xBFC3C7               # cooling towers, chimney
STEEL = 0x9AA3AB                    # tanks and vessels

WALL = Mat("concrete", tint=GREY)
SLAB = Mat("concrete", tint=GREY_DARK)
TRIM = Mat("concrete", tint=YELLOW)
TRIM_DARK = Mat("concrete", tint=YELLOW_DARK)
DARK = Mat("concrete", tint=BLACK)
FLOOR = Mat("steel_floor")
PANEL = Mat("metal_panel")
STEEL_WALL = Mat("steel_wall", tint=STEEL)
PIPE = Mat("iron_block", tint=0x7E868E)
PIPE_TRIM = Mat("iron_block", tint=YELLOW)
GLASS = Mat("glass")
RAIL = Mat("iron_block", tint=YELLOW)

CREW = "look=distru_worker;job=distru_worker;name=npc.role.distru_worker"
COUNTER = "theme=distru;look=distru_worker;name=npc.role.distru_vendor"


def distru_design(key: str, name: str) -> Design:
    """A design with the plants' header: intact and protected, fixed on Toxica-Maxima, from generation 56 on."""
    return Design(key, name, nameKey=f"landmark.{key}.name", minTerrainGeneration=GENERATION, ruin="never",
                  protected=True, protection="protected", requires=["atmosphere"], planetTypes=[PLANET], weight=1)


def hazard(x: int, y: int, z: int) -> Mat:
    """Diagonal yellow-and-black stripes two cells wide (the company's warning band)."""
    return TRIM if ((x + y + z) // 2) % 2 == 0 else DARK


def crew(d: Design, x: int, y: int, z: int) -> None:
    """A DISTRU worker standing at (x, y, z): the closed yellow suit, the crew's own talk."""
    d.npc(x, y, z, post="npc", config=CREW)


def counter_keeper(d: Design, x: int, y: int, z: int) -> None:
    """The DISTRU counter's keeper: sells the `distru` assortment of data/market.json, in the suit too."""
    d.npc(x, y, z, post="vendor", config=COUNTER)


def pipe(d: Design, points: list[Cell], r: float = 1.0, m=PIPE, collars: bool = True) -> set[Cell]:
    """A pipe of radius r through axis-aligned corner points (each leg along x, y or z), round elbows at the corners, a
    yellow collar every 8 cells. Fills empty cells only, so it never cuts the wall it runs into."""
    out: set[Cell] = set()
    for (x0, y0, z0), (x1, y1, z1) in itertools.pairwise(points):
        if y0 == y1 and z0 == z1:
            axis, a, b, s0, s1 = "x", y0, z0, x0, x1
        elif x0 == x1 and z0 == z1:
            axis, a, b, s0, s1 = "y", x0, z0, y0, y1
        elif x0 == x1 and y0 == y1:
            axis, a, b, s0, s1 = "z", x0, y0, z0, z1
        else:
            raise ValueError(f"a pipe leg must run along one axis: {(x0, y0, z0)} -> {(x1, y1, z1)}")
        out |= d.fill(solids.cylinder_along(axis, a, b, s0, s1, r), m, where="empty")
        if collars:
            for s in range(min(s0, s1), max(s0, s1) + 1)[4::8]:
                out |= d.fill(solids.cylinder_along(axis, a, b, s, s, r + 0.6), PIPE_TRIM, where="empty")
    for p in points[1:-1]:
        out |= d.sphere(p[0], p[1], p[2], r + 0.3, m, where="empty")
    return out


def post_lamp(d: Design, x: int, z: int, height: int = 5, lamp: str = "light_white") -> None:
    """A slim yellow post from row 1 to `height` with a lamp block on top — the yard is lit through the storm."""
    for y in range(1, height + 1):
        d.put(x, y, z, Mat("iron_block", tint=YELLOW), shape=sc.post())
    d.put(x, height + 1, z, lamp)


def sign(d: Design, word: str, cx: int, y: int, z: int, max_width: int, scale: int = 2) -> set[Cell]:
    """The company name in black letters on a yellow panel in the plane z, read from -z: the panel replaces whatever
    stood in its cells (a wall, or nothing for a free-standing gantry), from row `y` up; the letters are centred on column
    cx at the largest scale up to `scale` whose panel fits `max_width`. Returns the panel's cells."""
    while scale > 1 and Design.text_size(word, scale)[0] + 4 > max_width:
        scale -= 1
    w, h = Design.text_size(word, scale)
    x0 = cx - w // 2
    panel = {(x, yy, z) for x in range(x0 - 2, x0 + w + 2) for yy in range(y, y + h + 4)}
    d.fill(panel, TRIM)
    d.text(word, x0, y + 2, z, DARK, dir="+x", scale=scale)
    return panel
