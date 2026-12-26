# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the town life of terrain generation 63 (#4681-#4684): family houses, the school, the scrapyard, the fire station,
the eighth city kits, the fourth town kits and Earth's districts for them.

Family houses (#4681): the ordinary houses of the lively places with children's beds in them — each child's bed is a two-cell
  bed with a `child` marker beside it (SettlementPlanBaker.ChildMarker: whoever sleeps there is a child). Every one has the
  footprint, the front door and the height of the house it is a twin of, because the planner SWAPS standing houses for them
  (FamilyHouses in the world generation): no lot moves and no building becomes rarer. No kit names them.

School (#4682, function `school`): a cheerful yellow house of two storeys with a band of bright colours, a bell beside the
  door and a fenced yard with a sandpit, a climbing tower with a slide, a bench and a tree. In the classroom two rows of four
  desks face the board: a dark panel with chalk-white lines. Markers: `teacher` beside the board, eight `pupil` (the free cell
  behind each desk's chair — the chair is the only one next to that cell) and four `schoolyard`. The teacher sleeps upstairs
  between the books. `city_school_1` and, two columns smaller and with a smaller yard, `town_school_1`.

Scrapyard (#4683, function `scrapyard`): `city_scrapyard_1` is a fenced yard with the wreck of a small ship, heaps of scrap,
  stacks of old wheels and a crane, and beside it the house of the scrap dealer (`scrap_dealer`), who stands behind a counter
  in the open front. `city_scrapyard_2` is the yard alone: no keeper, no bed, no door and so no door sign. The blocks a player
  can sell (scrap heaps, scrap metal, rusted plates) are few on purpose; the big shapes are plain metal, tinted like rust.

Fire station (#4684, function `fire_station`): the hall behind a gate four wide with a red fire engine in it — a cab with
  windows, two blue lights that do not flash, a ladder on top, hovering over the floor —, a hose tower, a bell, and the room of the
  `firefighter` with the bed. A red and white front with a flame over the gate.

All of them follow the other city buildings: furnished here (no `room` marker), no `npc` marker (the keeper is the one
resident), an `entrance` marker on the -Z edge, the front door within three rows of it. Human and `_alien` variants. No new
block and none that works.

Kits: `city_grown_8` / `city_grid_8` and `town_grown_4` / `town_grid_4` (minTerrainGeneration 63) are the seventh city and the
third town kits plus the new entries; those end at generation 62. The entries of these three functions are no weighted draws:
their weight is the chance in PER CENT that a settlement has the building, on top of its other buildings
(SettlementPlanner.PickExtras) — so nothing older becomes rarer. Hamlets and villages keep their kits: their families come from
the swap.

Earth: `city_earth_6` is `city_earth_5` with children's beds in the houses beside the notice house and the inn — every
  metropolis has both (`earth_notice_house_2`, `earth_inn_2`) — plus the random districts `earth_school_1`,
  `earth_scrapyard_1` and `earth_fire_station_1`, at most one each.

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    uv run --no-project python tools/gen_town_life_modules.py
"""
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_city_buildings_modules as buildings
import gen_earth_city_modules as earth
import gen_lively_settlement_modules as lively
import settlement_module_shapes as shapes
from gen_lively_settlement_modules import (
    BENCH,
    CYLINDER,
    FENCE,
    KITS,
    POOL,
    POST,
    POT,
    SLAB,
    dump_lf,
    upsert,
)
from merge_structure import _load
from settlement_module_shapes import CHAIR, STAIRS, TABLE, Module

GENERATION = 63
FAMILY = "settlement_town_life"

# The chance in per cent that a settlement of the kit has the building (SettlementPlanner.PickExtras). Measured with the real
# planner (TownLifePlanTests): nearly every building that is picked also finds its lot.
SCHOOL_CITY, SCHOOL_TOWN = 60, 38
FIRE_STATION = 52
SCRAPYARD_HOUSE, SCRAPYARD_YARD = 35, 18

# The draw weights of the random districts in `city_earth_6` (at most one each), and the raised weights of the older ones: a
# metropolis has only so many districts, so they make room among the ordinary high-rises and not among each other.
EARTH_WEIGHTS = {"earth_school_1": 5, "earth_scrapyard_1": 2, "earth_fire_station_1": 4}
EARTH_OLDER_WEIGHTS = {"earth_pharmacy_1": 4, "earth_police_1": 4, "earth_restaurant_1": 4, "earth_implant_shop_1": 4, "earth_garage_1": 3}

RAMP = 5 << 2
BEAM = 11 << 2
DOME = 3 << 2

# Up-faces (ShapeCode, bits 8..10): which side of the cell a form's top points to.
UP_EAST, UP_BACK = 2 << 8, 4 << 8
UP_DOWN = 1 << 8  # the form hangs from the top of its cell
HOVER_GLOW = 0x1E6E80


def high_form(index, yaw):
    """A form above 63 keeps its two high bits at 30..31 of the signed 32-bit descriptor (ShapeCode.Pack)."""
    return (((index >> 6) << 30) | ((index & 0x3F) << 2) | yaw) - (1 << 32)


ARMCHAIR, SHELF, BOOKCASE, COUNTER, STOOL = 255, 251, 250, 249, 252

RED, YELLOW, GREEN, BLUE, ORANGE = 0xE0463C, 0xF6C945, 0x58B368, 0x4A8FE0, 0xF28C38
SCHOOL_WALL = 0xF7D68A
BOARD_GREEN = 0x24503C
ENGINE_RED = 0xD01C1C
RUST = 0xA8623A
BRIGHT = (RED, YELLOW, GREEN, BLUE, ORANGE)


# ------------------------------------------------------------------ the family houses (#4681)

def child_bed(m, head, foot, marker):
    """A child's bed (both cells, `head` first) and the marker that says so on a free cell beside its head."""
    buildings.bed(m, head, foot)
    m.marker(*marker, "child")


def family_village_house(variant, alien):
    """The village cottage (0), the house with a porch (1) or the small square house of the older kits (2) with a child's bed."""
    if variant == 2:
        m = shapes.village_module("house", 0, alien)
        child_bed(m, (6, 1, 1), (6, 1, 2), (5, 1, 1))
        return m
    m = lively.village_module("house", variant, alien)
    if variant == 0:
        lively.child_bed(m, 3)
    else:
        child_bed(m, (6, 1, 3), (5, 1, 3), (6, 1, 4))
    return m


def family_town_house(variant, alien, storeys=2, body=None):
    """A town house (roof garden 0, tanks 1, or the tall one) whose upper storey holds children's beds: one in the first, two
    in the second and in the tall one."""
    m = body or lively.town_module("house", variant, alien, storeys=storeys)
    if storeys >= 3:
        # The top storey: the stairs come up along the east wall, so the beds stand along the west one.
        child_bed(m, (1, 9, 1), (1, 9, 2), (2, 9, 1))
        child_bed(m, (1, 9, 6), (1, 9, 5), (2, 9, 6))
    elif variant == 0:
        child_bed(m, (6, 5, 1), (5, 5, 1), (6, 5, 2))
    else:
        # The room behind the partition (x 5..6) is the children's: no `room` marker, it is furnished here.
        for key in [k for k, c in m.cells.items() if c.get("kind") == "marker" and c["id"] == "room" and k == (6, 5, 5)]:
            del m.cells[key]
        child_bed(m, (6, 5, 6), (5, 5, 6), (5, 5, 5))
        child_bed(m, (6, 5, 3), (6, 5, 4), (5, 5, 3))
        m.block(6, 5, 5, "table_lamp")
    return m


# ------------------------------------------------------------------ the school (#4682)

def classroom(m, w):
    """The board on the west wall, the teacher beside it, two rows of four desks. A desk is a table, a chair behind it (its
    back away from the board) and the `pupil` marker in the free cell behind the chair."""
    first = w - 9 if w < 14 else 4
    for z in range(2, 9):
        for y in (2, 3):
            m.block(1, y, z, "concrete", tint=BOARD_GREEN)
    for y, z in ((3, 3), (3, 4), (2, 3), (3, 7), (2, 7), (2, 6)):
        m.block(2, y, z, "quartz_block", shape=high_form(SHELF, 1))  # two thin white lines per cell: writing on the board
    m.block(1, 1, 8, "wood_planks_light", shape=TABLE)  # the teacher's desk under the board
    m.block(1, 1, 7, "wood_planks_light", shape=TABLE)
    m.marker(2, 1, 5, "teacher")
    for x in (first, first + 3):
        for z in (2, 4, 6, 8):
            m.block(x, 1, z, "wood_planks_light", shape=TABLE)
            m.block(x + 1, 1, z, "wood_planks", shape=CHAIR | 3, tint=BRIGHT[(x + z // 2) % len(BRIGHT)])
            m.marker(x + 2, 1, z, "pupil")
    for x in range(3, 6):
        m.block(x, 1, 9, "wood_planks_light", shape=high_form(BOOKCASE, 0))


def school_stairs(m, w):
    """The flight along the back wall (z 9) going up toward -X, its hole in the deck and the rail beside it."""
    for i, x in enumerate((w - 3, w - 4, w - 5)):
        m.block(x, 1 + i, 9, "@wall", shape=STAIRS | 1)
        for y in range(1, 1 + i):
            m.block(x, y, 9, "@wall")
        m.air(x, 4, 9)
        m.block(x, 5, 8, "@accent", shape=FENCE | 0)


def teachers_flat(m, w):
    """Upstairs: the teacher's bed, a table and a reading corner between shelves of books."""
    buildings.bed(m, (1, 5, 9), (2, 5, 9))
    m.block(3, 5, 9, "wood_planks_light", shape=TABLE)
    m.block(3, 6, 9, "table_lamp")
    for z in range(3, 7):
        m.block(1, 5, z, "wood_planks", shape=high_form(BOOKCASE, 1))
        m.block(1, 6, z, "wood_planks", shape=high_form(BOOKCASE, 1))
    for x in range(w - 6, w - 2):
        m.block(x, 5, 2, "wood_planks", shape=high_form(BOOKCASE, 2))
    m.block(w - 2, 5, 9, "wood_planks", shape=high_form(BOOKCASE, 0))
    m.block(w - 2, 5, 4, "cushion", shape=high_form(ARMCHAIR, 3), tint=GREEN)
    m.block(w - 2, 5, 5, "floor_lamp")
    m.block(4, 5, 4, "wood_planks_light", shape=TABLE)
    m.block(5, 5, 4, "wood_planks", shape=CHAIR | 3, tint=BLUE)


def school_house(m, w, alien):
    """The house: walls in a warm yellow, a band of bright colours between the storeys, big windows, a gable roof."""
    z0, z1 = 1, 10
    buildings.deck(m, 0, w - 1, z0, z1, 0, "@floor")
    buildings.walls(m, 0, w - 1, z0, z1, 1, 7, alien)
    for (x, y, z), c in list(m.cells.items()):
        if c.get("id") == "@wall" and y > 0:
            m.block(x, y, z, "concrete", tint=SCHOOL_WALL)
    buildings.deck(m, 0, w - 1, z0, z1, 4, "@floor")
    for x in range(w):
        for z in range(z0, z1 + 1):
            if x in (0, w - 1) or z in (z0, z1):
                m.block(x, 4, z, "concrete", tint=BRIGHT[(x + z) % len(BRIGHT)])
    buildings.deck(m, 0, w - 1, z0, z1, 8, "@wall", band=True)
    for i in range(5):
        m.fill(0, 9 + i, z0 + i, w - 1, 9 + i, z1 - i, "@roof")

    door = w - 4
    buildings.doorway(m, door, z0)
    m.marker(door, 1, z0, "door_slide")
    m.marker(door, 1, 0, "entrance")
    front = [x for x in range(3, door - 1) if x % 4 != 2]
    buildings.glass(m, [(x, y, z0) for x in front for y in (2, 3)])
    buildings.glass(m, [(x, y, z1) for x in range(3, w - 6) for y in (2, 3)])
    buildings.glass(m, [(x, 6, z) for x in range(2, w - 2) if x % 3 != 1 for z in (z0, z1)])
    buildings.glass(m, [(w - 1, y, z) for z in (3, 8) for y in (2, 3)] + [(0, 6, z) for z in (8, 9)])

    # The side door to the yard, and the bell under its own little roof beside the front door.
    buildings.doorway(m, w - 1, 5, along_x=False)
    m.marker(w - 1, 1, 5, "door_slide")
    for x in range(door - 1, door + 3):
        m.block(x, 4, 0, "@roof", shape=SLAB)
    m.block(door - 1, 3, 0, "brass_block", shape=DOME)
    for x, z in ((4, 4), (w - 5, 4), (4, 7), (w - 5, 7)):
        m.block(x, 4, z, "strip_light_warm")
    for x in (4, w - 4):
        m.block(x, 8, 5, "strip_light_warm")
    for z in (2, 3):
        m.block(w - 2, 1, z, "wood_planks", shape=high_form(BOOKCASE, 3))


def schoolyard(m, x0):
    """The fenced yard beside the house (from column `x0` to the module's edge): grass, a sandpit, a climbing tower with a
    ladder and a slide, a bench, a tree and four places to play."""
    last, back = m.w - 1, m.l - 1
    for x in range(x0, m.w):
        for z in range(m.l):
            m.block(x, 0, z, "grass")
            if z in (0, back) or x == last:
                m.block(x, 1, z, "wood_planks", shape=FENCE | (1 if x == last and z not in (0, back) else 0), tint=BRIGHT[(x + z) % len(BRIGHT)])
    for x in (x0, x0 + 1):
        for z in (5, 6):
            m.block(x, 0, z, "@path")
    for x in range(x0 + 3, x0 + 6):
        for z in range(1, 4):
            m.block(x, 0, z, "sand")
    m.block(x0 + 5, 1, 1, "sand", shape=DOME)  # a sand cake

    tower = last - 1
    m.block(tower, 1, 8, "wood_planks", tint=BLUE)
    m.block(tower, 2, 8, "wood_planks", tint=RED)
    for y in (1, 2):
        m.block(tower - 1, y, 8, "ladder")
    m.block(tower, 3, 8, "wood_planks", shape=FENCE | 0, tint=YELLOW)
    m.block(tower, 1, 7, "wood_planks", tint=YELLOW)
    m.block(tower, 2, 7, "metal_panel", shape=RAMP | 0, tint=YELLOW)
    m.block(tower, 1, 6, "metal_panel", shape=RAMP | 0, tint=YELLOW)

    for z in (2, 3):
        m.block(x0, 1, z, "wood_planks", shape=BENCH | 1, tint=GREEN)
    for y in range(1, 4):
        m.block(x0 + 1, y, 8, "wood_log")
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            m.block(x0 + 1 + dx, 4, 8 + dz, "tree_leaves")
    m.block(x0 + 1, 5, 8, "tree_leaves")
    for x, z in ((x0 + 4, 2), (x0 + 2, 4), (tower - 2, 8), (tower - 1, 5)):
        m.marker(x, 1, z, "schoolyard")


def school(alien, city):
    """City: a house of 14 x 10 with a yard of 8 beside it. Town: 12 x 10 with a yard of 7. Both behind a paved strip."""
    w, yard = (14, 8) if city else (12, 7)
    m = Module(w + yard, 15, 11)
    for x in range(w):
        m.block(x, 0, 0, "@path")
    school_house(m, w, alien)
    school_stairs(m, w)
    classroom(m, w)
    teachers_flat(m, w)
    schoolyard(m, w)
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the scrapyard (#4683)

def wheel(m, x, z, high=1, lying=True):
    for y in range(1, high + 1):
        m.block(x, y, z, "blackened_sandstone", shape=CYLINDER if lying else CYLINDER | UP_EAST)


def ship_wreck(m, x, z):
    """The wreck of a small ship, five long and three wide: a dented hull with holes, the cockpit's glass, one wing torn off,
    the engine beside it. Plain metal tinted like rust."""
    for dz in range(5):
        for dx in range(3):
            if (dx, dz) not in ((2, 3), (0, 4)):
                m.block(x + dx, 1, z + dz, "metal_panel", tint=RUST if (dx + dz) % 3 else 0)
    for dx, dz in ((0, 1), (1, 1), (1, 2), (1, 3), (2, 2), (0, 3)):
        m.block(x + dx, 2, z + dz, "metal_panel", tint=0 if (dx + dz) % 3 else RUST)
    m.block(x + 1, 2, z, "glass")
    m.block(x, 2, z, "metal_panel", shape=RAMP | 0, tint=RUST)
    m.block(x + 2, 2, z, "metal_panel", shape=RAMP | 0)
    m.block(x + 1, 3, z + 3, "metal_panel", shape=RAMP | 2, tint=ENGINE_RED)  # the tail fin still shows the old paint
    m.block(x + 1, 1, z + 5, "engine_panel", shape=CYLINDER | UP_BACK)
    m.block(x + 3, 1, z + 2, "metal_panel", shape=SLAB, tint=RUST)
    m.block(x + 4, 1, z + 2, "metal_panel", shape=RAMP | 3, tint=RUST)


def crane(m, x, z):
    """A crane: a mast with an arm toward -X, a hook with a magnet hanging from it."""
    for y in range(1, 8):
        m.block(x, y, z, "metal_panel", shape=POST, tint=YELLOW)
    for dx in range(5):
        m.block(x - dx, 8, z, "metal_panel", shape=BEAM | 1, tint=YELLOW)
    m.block(x + 1, 8, z, "concrete")  # the counterweight
    m.block(x - 4, 7, z, "metal_panel", shape=POST)
    m.block(x - 4, 6, z, "metal_panel", shape=CYLINDER, tint=0x606468)
    m.block(x - 4, 5, z, "scrap_metal")  # what it has just picked up


def scrap_heaps(m, x, z):
    """Two heaps: six scrap piles, four pieces of scrap metal and four rusted plates in all."""
    for dx, dz, y, block in ((0, 0, 1, "scrap_pile"), (1, 0, 1, "scrap_pile"), (0, 1, 1, "scrap_pile"), (1, 1, 1, "scrap_metal"), (1, 0, 2, "rusted_panel"),
                             (4, 0, 1, "scrap_pile"), (5, 0, 1, "scrap_pile"), (5, 1, 1, "scrap_pile"), (4, 1, 1, "scrap_metal"), (5, 0, 2, "scrap_metal")):
        m.block(x + dx, y, z + dz, block)
    m.block(x, 2, z, "rusted_panel", shape=RAMP | 1)
    m.block(x + 5, 2, z + 1, "rusted_panel", shape=SLAB)
    m.block(x + 4, 2, z, "rusted_panel", shape=RAMP | 3)


def scrap_ground(m, x0, x1, gate):
    """The yard's ground (worn earth and paving) and its fence of rusty rails; `gate` columns stay open at the road."""
    back = m.l - 1
    for x in range(x0, x1 + 1):
        for z in range(m.l):
            m.block(x, 0, z, "@path" if x in gate or (x * 5 + z * 3) % 7 == 0 else "dirt")
            rail = z in (0, back) or x in (x0, x1)
            if rail and not (z == 0 and x in gate):
                along_z = x in (x0, x1) and z not in (0, back)
                m.block(x, 1, z, "metal_panel", shape=FENCE | (1 if along_z else 0), tint=RUST)
    for x in (gate[0] - 1, gate[-1] + 1):
        for y in (1, 2):
            m.block(x, y, 0, "metal_panel", tint=RUST)
        m.block(x, 3, 0, "lantern")


def scrap_house(m, alien):
    """The dealer's house, nine wide and ten deep behind the strip: the door, beside it the counter in the open front with the
    dealer behind it, a shelf of old parts, and the back room with the bed. On the roof a big old cogwheel."""
    w, z0, z1, top = 9, 1, 10, 5
    for x in range(w):
        m.block(x, 0, 0, "@path")
    buildings.deck(m, 0, w - 1, z0, z1, 0, "concrete")
    buildings.walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    for i, (x, y, z) in enumerate(((0, 1, 3), (0, 2, 3), (0, 1, 4), (1, 3, z1), (4, 1, z1), (5, 1, z1), (5, 2, z1))):
        m.block(x, y, z, "metal_panel", tint=RUST if i % 2 == 0 else 0)  # patched walls
    buildings.deck(m, 0, w - 1, z0, z1, top, "@roof")
    buildings.doorway(m, 1, z0)
    m.marker(1, 1, z0, "door_slide")
    m.marker(1, 1, 0, "entrance")
    for x in (4, 5, 6, 7):
        m.block(x, 1, z0, "wood_planks", shape=high_form(COUNTER, 0))
        m.air(x, 2, z0)
        m.air(x, 3, z0)
        m.block(x, 4, 0, "@roof", shape=SLAB)
    m.marker(5, 1, 2, "scrap_dealer")
    buildings.glass(m, [(0, 2, 8), (3, 2, z1), (6, 2, z1)])

    pz = 6
    for x in range(1, w - 1):
        for y in range(1, top):
            if x not in (1, 2) or y == top - 1:
                m.block(x, y, pz, "@wall")
    m.marker(1, 1, pz, "door_slide")
    for z, block in ((2, "wood_crate"), (3, "metal_panel"), (4, "wood_crate")):
        m.block(7, 1, z, block)
    m.block(7, 2, 3, "blackened_sandstone", shape=CYLINDER | UP_EAST)
    m.block(7, 2, 4, "crate")
    wheel(m, 4, 5, 2)
    buildings.bed(m, (7, 1, 9), (6, 1, 9))
    m.block(5, 1, 9, "wood_planks", shape=TABLE)
    m.block(5, 2, 9, "table_lamp")
    m.block(7, 1, 7, "wood_crate")
    m.block(4, 1, 9, "wood_planks", shape=CHAIR | 1)
    for x, z in ((3, 3), (6, 4), (4, 8)):
        m.block(x, top, z, "strip_light_warm")

    # The cogwheel on the roof, seen from the street.
    for dx, dy in ((0, 0), (1, 0), (2, 0), (0, 2), (1, 2), (2, 2), (0, 1), (2, 1), (1, -1), (1, 3), (-1, 1), (3, 1)):
        m.block(3 + dx, top + 2 + dy, z0, "metal_panel", tint=RUST)
    m.block(4, top + 3, z0, "strip_light_warm")


def scrapyard(alien, house):
    """With the house: 22 x 12, the house in the first nine columns, the yard beside it. The yard alone: 14 x 12."""
    off = 9 if house else 0
    m = Module(off + (13 if house else 14), 12, 12)
    x0, x1 = off, m.w - 1
    gate = (x0 + 5, x0 + 6, x0 + 7)
    scrap_ground(m, x0, x1, gate)
    if house:
        for x in range(9):
            m.block(x, 0, 11, "dirt")
        scrap_house(m, alien)
    else:
        m.marker(gate[1], 1, 0, "entrance")
        for x in (gate[0] - 1, gate[-1] + 1):
            m.block(x, 3, 0, "metal_panel", tint=RUST)
        for x in range(gate[0] - 1, gate[-1] + 2):
            m.block(x, 4, 0, "metal_panel", tint=RUST)  # an arch over the gate
        m.block(gate[1], 5, 0, "blackened_sandstone", shape=CYLINDER | UP_BACK)  # with an old wheel on it
    ship_wreck(m, x0 + 1, 2)
    scrap_heaps(m, x0 + 5, 9)
    crane(m, x1 - 1, 5)
    wheel(m, x1 - 1, 1, 3)
    wheel(m, x1 - 2, 1, 2)
    wheel(m, x1 - 1, 2, 1)
    wheel(m, x0 + 1, 10, 2)
    wheel(m, x0 + 2, 10, 1, lying=False)
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the fire station (#4684)

FLAME = (
    "..O..",
    ".OO..",
    ".OYO.",
    "OYYYO",
    ".OYO.",
)


def fire_engine(m, x, z):
    """A fire engine, three wide and seven long, its front toward -Z: the cab with windows on three sides, a white stripe, two
    blue lights on the roof (steady), hose drums at the back and a ladder lying on top. No wheels: like everything one can
    ride here it hovers, half a block over the floor (the trains' height), with a line of cyan light along both sides. The light
    is dyed dark: at full strength it would turn the whole hall turquoise."""
    for dz in range(7):
        for dx in range(3):
            side = dx != 1
            if side and 1 <= dz <= 5:
                m.block(x + dx, 1, z + dz, "strip_light_cyan", shape=SLAB | UP_DOWN, tint=HOVER_GLOW)
            else:
                m.block(x + dx, 1, z + dz, "metal_panel", shape=SLAB | UP_DOWN, tint=0 if dz == 0 else ENGINE_RED)
            if dz == 0 or (dz == 1 and side):
                m.block(x + dx, 2, z + dz, "glass")
            elif side and 3 <= dz <= 5:
                m.block(x + dx, 2, z + dz, "quartz_block")
            else:
                m.block(x + dx, 2, z + dz, "metal_panel", tint=ENGINE_RED)
    for dx in range(3):
        m.block(x + dx, 3, z, "metal_panel", shape=SLAB, tint=ENGINE_RED)
    for dx in (0, 2):
        m.block(x + dx, 3, z + 1, "light_blue")
    m.block(x + 1, 3, z + 1, "metal_panel", shape=SLAB, tint=ENGINE_RED)
    for dz in range(2, 7):
        m.block(x + 1, 3, z + dz, "aluminium_block", shape=FENCE | UP_BACK)  # a fence on its back: two rails and rungs


def fire_front(m, w, z0, top):
    """The street side: red with white posts and a white row, the flame on the raised front over the gate, the bell."""
    for x in range(w):
        for y in range(1, top + 1):
            cell = m.cells.get((x, y, z0))
            if cell is None or cell.get("kind") != "block" or cell["id"] == "glass":
                continue
            white = x in (0, 2, 7, 10, w - 1) or y == top
            m.block(x, y, z0, "quartz_block" if white else "concrete", tint=0 if white else ENGINE_RED)
    for x in range(1, 9):
        for y in range(top + 1, top + 7):
            m.block(x, y, z0, "concrete", tint=ENGINE_RED)
    for x in (1, 8):
        for y in range(top + 1, top + 7):
            m.block(x, y, z0, "quartz_block")
    for i, row in enumerate(FLAME):
        for j, c in enumerate(row):
            if c != ".":
                m.block(2 + j, top + 5 - i, z0, "concrete", tint=ORANGE if c == "O" else YELLOW)
    for x in range(1, 9):
        m.block(x, top, 0, "@roof", shape=SLAB)
    m.block(8, top - 1, 0, "@accent", shape=POST)
    m.block(8, top - 2, 0, "brass_block", shape=DOME)


def hose_tower(m, x0, x1, z0, z1, top, alien):
    """The hose tower on the back corner of the roof: red and white rows, an open row with the hoses hanging in it, a roof."""
    for y in range(top + 1, top + 8):
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                corner = x in (x0, x1) and z in (z0, z1)
                if not (x in (x0, x1) or z in (z0, z1)):
                    continue
                if corner:
                    m.block(x, y, z, buildings.corner_of(alien))
                elif y < top + 5:
                    white = (y - top) % 2 == 0
                    m.block(x, y, z, "quartz_block" if white else "concrete", tint=0 if white else ENGINE_RED)
    for y in (top + 5, top + 6, top + 7):
        m.block(x0 + 1, y, z0 + 1, "cushion", shape=POST, tint=0xE8D9B0)
        m.block(x1 - 1, y, z1 - 1, "cushion", shape=POST, tint=RED)
    m.fill(x0, top + 8, z0, x1, top + 8, z1, "@roof")
    m.block(x0 + 1, top + 9, z0 + 1, "light_red")


def fire_quarters(m, x0, x1, z1, top):
    """The firefighter's room beside the hall: the bed, a table with chairs, lockers, a plant."""
    buildings.bed(m, (x1, 1, 3), (x1, 1, 4))
    m.block(x1, 1, 2, "wood_planks", shape=TABLE)
    m.block(x1, 2, 2, "table_lamp")
    m.block(x0 + 2, 1, 8, "wood_planks_light", shape=TABLE)
    m.block(x0 + 1, 1, 8, "wood_planks", shape=CHAIR | 1, tint=RED)
    m.block(x0 + 3, 1, 8, "wood_planks", shape=CHAIR | 3, tint=RED)
    for x in range(x0, x1):
        for y in (1, 2):
            m.block(x, y, z1 - 1, "metal_panel", tint=ENGINE_RED if (x + y) % 2 == 0 else 0)  # lockers
    m.block(x1, 1, z1 - 1, "flower_pot", shape=POT)


def fire_station(alien):
    """Seventeen wide, twelve deep behind a paved strip: the hall (x 1..9) with the engine behind a gate four wide, the
    quarters (x 11..15) beside it, the hose tower on the back corner."""
    w, z0, z1, top = 17, 1, 12, 5
    m = Module(w, 16, 13)
    buildings.path_strip(m, 1)
    buildings.deck(m, 0, w - 1, z0, z1, 0, "concrete")
    buildings.walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    buildings.deck(m, 0, w - 1, z0, z1, top, "@wall", band=True)
    buildings.doorway(m, 3, z0, width=4)
    buildings.glass(m, [(x, y, z0) for x in (12, 13, 14) for y in (2, 3)])
    buildings.glass(m, [(0, y, z) for z in (4, 5, 8, 9) for y in (2, 3)] + [(w - 1, 2, z) for z in (6, 7, 9)])
    fire_front(m, w, z0, top)
    m.marker(3, 1, z0, "door_slide")
    m.marker(3, 1, 0, "entrance")

    for z in range(z0 + 1, z1):
        for y in range(1, top):
            if z not in (5, 6) or y == top - 1:
                m.block(10, y, z, "@wall")
    m.marker(10, 1, 5, "door_slide")

    fire_engine(m, 3, 4)
    m.marker(7, 1, 4, "firefighter")
    for z in (8, 9):
        m.block(9, 1, z, "wood_planks", shape=high_form(BOOKCASE, 3), tint=RED)
        m.block(9, 2, z, "cushion", shape=CYLINDER | UP_EAST, tint=0xE8D9B0)  # rolled hoses
    m.block(9, 1, 10, "metal_panel", shape=CYLINDER, tint=ENGINE_RED)  # a hydrant
    m.block(9, 2, 10, "metal_panel", shape=DOME, tint=ENGINE_RED)
    for z in (4, 5):
        m.block(1, 1, z, "wood_crate")
    fire_quarters(m, 11, 15, z1, top)
    for x, z in ((2, 3), (7, 3), (2, 8), (7, 8), (13, 4), (13, 9)):
        m.block(x, top, z, "strip_light_warm")
    hose_tower(m, 13, 16, 9, 12, top, alien)
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ entries

HOUSES = (
    # key, name, tier, builder(alien)
    ("village_family_house_1", "Village Family House 1", "village", lambda a: family_village_house(0, a)),
    ("village_family_house_2", "Village Family House 2", "village", lambda a: family_village_house(1, a)),
    ("village_family_house_3", "Village Family House 3", "village", lambda a: family_village_house(2, a)),
    ("town_family_house_1", "Town Family House 1", "town", lambda a: family_town_house(0, a)),
    ("town_family_house_2", "Town Family House 2", "town", lambda a: family_town_house(1, a)),
    ("city_tall_family_house_1", "City Tall Family House 1", "city", lambda a: family_town_house(1, a, storeys=3)),
)

BUILDINGS = (
    # key, name, tier, function, builder(alien)
    ("city_school_1", "City School", "city", "school", lambda a: school(a, city=True)),
    ("town_school_1", "Town School", "town", "school", lambda a: school(a, city=False)),
    ("city_scrapyard_1", "City Scrapyard with the Dealer's House", "city", "scrapyard", lambda a: scrapyard(a, house=True)),
    ("city_scrapyard_2", "City Scrapyard", "city", "scrapyard", lambda a: scrapyard(a, house=False)),
    ("city_fire_station_1", "City Fire Station", "city", "fire_station", fire_station),
)


def module_entries():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        for key, name, tier, builder in HOUSES:
            out.append(lively.module_entry(key + suffix, prefix + name, tier, "house", builder(alien), alien))
        for key, name, tier, function, builder in BUILDINGS:
            out.append(lively.module_entry(key + suffix, prefix + name, tier, function, builder(alien), alien))
    for e in out:
        e["kit"] = FAMILY
        e["minTerrainGeneration"] = GENERATION
    return out


def successor(all_kits, before, key, name, chances):
    """The kit `key`: the kit `before` of the generations until 62 plus the new buildings with their chances."""
    kit = copy.deepcopy(next(k for k in all_kits if k.get("key") == before))
    kit.pop("maxTerrainGeneration", None)
    kit["key"] = key
    kit["name"] = name
    kit["minTerrainGeneration"] = GENERATION
    for module, chance in chances:
        kit["entries"] += lively.pair(module, weight=chance)
    return kit


def new_kits(all_kits):
    out = []
    for layout, title in (("grown", "Grown"), ("grid", "Grown Grid")):
        out.append(successor(all_kits, f"city_{layout}_7", f"city_{layout}_8", f"City {title} 8 (town life)", (
            ("city_school_1", SCHOOL_CITY),
            ("city_fire_station_1", FIRE_STATION),
            ("city_scrapyard_1", SCRAPYARD_HOUSE),
            ("city_scrapyard_2", SCRAPYARD_YARD),
        )))
        out.append(successor(all_kits, f"town_{layout}_3", f"town_{layout}_4", f"Town {title} 4 (town life)", (("town_school_1", SCHOOL_TOWN),)))
    return out


# ------------------------------------------------------------------ Earth

def earth_family_house(variant, storeys):
    """The town house of the metropolises with children's beds."""
    return family_town_house(variant, False, storeys, body=earth.town_house("house", variant, storeys=storeys))


def neighbours(m, lamps):
    """Two family houses at the back of a district, lamps and trees — as the other city buildings' districts have them."""
    m.paste(earth_family_house(0, 3), 2, 0, 22)
    m.paste(earth_family_house(1, 2), 22, 0, 22)
    for x, z in lamps:
        earth.lamp(m, x, z)


def school_district():
    m = earth.district()
    earth.paste_building(m, school(False, city=True), 5, 3, sign_fn="school")
    neighbours(m, ((1, 1), (30, 1), (1, 30), (30, 30), (16, 21)))
    earth.planter(m, 12, 16, 19, 19, "flora_flower")
    earth.tree(m, 2, 9)
    earth.tree(m, 29, 9)
    for x in (8, 23):
        earth.bench(m, x, 17, 0)
    m.marker(16, 1, 24, "npc")
    return m


def scrapyard_district():
    m = earth.district()
    earth.paste_building(m, scrapyard(False, house=True), 5, 3, sign_fn="scrapyard")
    neighbours(m, ((1, 1), (30, 1), (1, 30), (30, 30), (16, 21)))
    for x, z in ((12, 25), (13, 25), (12, 26), (18, 27)):
        m.block(x, 1, z, "transport_crate")
    earth.tree(m, 2, 10)
    earth.tree(m, 29, 19)
    m.marker(16, 1, 18, "npc")
    return m


def fire_station_district():
    m = earth.district()
    earth.paste_building(m, fire_station(False), 7, 3, sign_fn="fire_station")
    neighbours(m, ((1, 1), (30, 1), (1, 30), (30, 30), (16, 21)))
    earth.tree(m, 3, 8)
    earth.tree(m, 28, 8)
    for x in (8, 23):
        earth.bench(m, x, 19, 0)
    m.marker(16, 1, 18, "npc")
    return m


def family_service(function):
    """The notice house or the inn of a metropolis with children's beds in the town houses beside it."""
    m = earth.service(function)
    for n, (x, z) in enumerate(((2, 22), (22, 22)) if function == "board" else ((22, 22),)):
        for key in [k for k in m.cells if x <= k[0] < x + 8 and z <= k[2] < z + 8]:
            del m.cells[key]
        m.paste(earth_family_house(n, 3), x, 0, z)
    return m


EARTH_DISTRICTS = (
    # key, name, role, builder. The roles as for the older districts: the one that suits and has room in nearly every city.
    ("earth_notice_house_2", "Earth Notice House 2 (families)", "city_hall", lambda: family_service("board")),
    ("earth_inn_2", "Earth Inn 2 (families)", "city_hall", lambda: family_service("tavern")),
    ("earth_school_1", "Earth School 1", "city_housing", school_district),
    ("earth_scrapyard_1", "Earth Scrapyard 1", "city_tower", scrapyard_district),
    ("earth_fire_station_1", "Earth Fire Station 1", "city_housing", fire_station_district),
)


def earth_modules():
    out = []
    for key, name, role, builder in EARTH_DISTRICTS:
        d = earth.module_entry(key, name, role, builder())
        # A free district draw of an older world's procedural city never takes it; the kit names it by key.
        out.append({k2: v for k, v in d.items() for k2, v in ([(k, v), ("minTerrainGeneration", GENERATION)] if k == "weight" else [(k, v)])})
    return out


def earth_kit(all_kits):
    """`city_earth_6`: `city_earth_5` with children's beds in the houses beside the notice house and the inn, which every
    metropolis has, plus the three random districts — named only by the server, for a metropolis of a world of terrain
    generation 63 or later."""
    kit = copy.deepcopy(next(k for k in all_kits if k.get("key") == "city_earth_5"))
    kit["key"] = "city_earth_6"
    kit["name"] = "Earth City 6 (town life)"
    kit["minTerrainGeneration"] = GENERATION
    for e in kit["entries"]:
        e["module"] = {"earth_notice_house_1": "earth_notice_house_2", "earth_inn_1": "earth_inn_2"}.get(e["module"], e["module"])
        e["weight"] = EARTH_OLDER_WEIGHTS.get(e["module"], e["weight"])
    kit["entries"] += [earth.entry(key, weight=weight) for key, weight in EARTH_WEIGHTS.items()]
    return kit


def main():
    pool = _load(POOL)
    for m in module_entries() + earth_modules():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    dump_lf(POOL, pool)

    all_kits = _load(KITS)
    new = new_kits(all_kits) + [earth_kit(all_kits)]
    for kit in all_kits:
        # The kits before end at generation 62: a world of the town life draws their successors.
        if kit.get("key") in ("city_grown_7", "city_grid_7", "town_grown_3", "town_grid_3"):
            kit["maxTerrainGeneration"] = GENERATION - 1
    for kit in new:
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)


if __name__ == "__main__":
    main()
