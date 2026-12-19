# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the city buildings (terrain generation 52, #4223): four buildings from children's sketches and the fourth
city kits.

Why: a city of generation 51 has a spaceport and a supermarket, but its middle still looks like a big town. A city of
generation 52 may hold four buildings of its own — each a random draw of the kit, each at most once:

  town hall    (function town_hall, the "Buergerhaus") a dignified two-storey house under a gable roof with two crossed
               flags on the ridge (in the city's colour). The hall downstairs: a desk of plain blocks with the `mayor`
               marker behind it and benches before it; the mayor's flat upstairs with a bed (a staircase along the wall).
  clock tower  (function clock_tower) a slim tower 22 high: a small base with a door, a shaft with slit windows and a
               closed HEAD of exactly 5 x 5 x 5 just below a pointed roof. The `clock` marker stands in the head's middle
               cell; every outer face of the head is flat and solid, its middle 3 x 3 one plain light block (the dial
               plate) — the client draws a dial with hands 2.5 blocks out from the marker's cell centre on each of the
               four faces, so the tower looks the same from every side however a lot turns it. Nobody lives there.
  pharmacy     (function pharmacy) a small shop: display windows, a counter of plain blocks with the `pharmacist` marker
               behind it, shelves of pots, a green cross of light_green blocks on the raised front over the door, and a
               back room with the pharmacist's bed.
  garage       (function garage, the tuning garage) a workshop hall behind a gate four wide, a flat roof with a row of
               red, green, blue and white lights along its front edge, exactly one `tuning_console` against the back
               wall (its front to the room) with the `mechanic` marker beside it, tool shelves and tyre stacks of plain
               blocks, and a side room with the mechanic's bed. The planner drops it from a city without a seated
               spaceport.

None of the four carries a `room` marker: they are furnished here, the room furnisher keeps out (its pieces include
working blocks). A human and an `_alien` variant of each (the alien one keeps the city's crystal corners), as the
city services script does it.

Kits: `city_grown_4` / `city_grid_4` (minTerrainGeneration 52) — the `_3` city kits' entries without the town's old
clock landmark (the new tower replaces it in a city; a town keeps it), plus the four buildings as random draws (min 0,
max 1) with the weights below. The `_3` city kits get `maxTerrainGeneration` 51. Towns, villages and hamlets are
untouched.

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    uv run --no-project python tools/gen_city_buildings_modules.py
"""
import copy
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from merge_structure import _load  # noqa: E402
from gen_lively_settlement_modules import BED_FOOT, BED_HEAD, BENCH, CYLINDER, FENCE, KITS, POOL, POST, POT, SLAB, compact_body, \
    dump_lf, entry, upsert  # noqa: E402
from settlement_module_shapes import STAIRS, TABLE, Module  # noqa: E402

GENERATION = 52
FAMILY = "settlement_city_buildings"

# A cube with a front keeps the face its front looks out of in the descriptor's up-face field (CubeFacing.Pack):
# 2 = +X, 3 = -X, 4 = +Z, 5 = -Z. Turning a module turns it.
FRONT_NEG_Z = 5 << 8

# The dial plate in the middle of each face of the clock's head: a plain light block.
DIAL = "travertine"

# The roof lights of the tuning garage, in the order they repeat along the roof's front edge.
ROOF_LIGHTS = ("light_red", "light_green", "light_blue", "light_white")

# The draw weight of each building in the fourth city kits (one entry per style; the planner only ever sees the entries
# of the settlement's own style, so a city draws at most one module per function). Measured with the real planner over
# 300 cities per kit (CityBuildingsPlanTests) for a share of roughly 50-70 % of the cities each. The weights are whole
# numbers, so the fourth kits double every weight they copy from the third ones (the draws among those stay as they
# were) and give a building 3 — half a step between the old 1 (about 44 % of the cities) and 2 (about 66-74 %).
WEIGHT_SCALE = 2
WEIGHTS = {
    "town_hall": 3,
    "clock_tower": 3,
    "pharmacy": 3,
    "garage": 3,
}

# The old still clock landmark of a town: a city of the fourth kits gets the new clock tower instead.
OLD_CLOCK = "lively_town_landmark_clock"


def corner_of(alien):
    return "@accent" if alien else "@wall"


def walls(m, x0, x1, z0, z1, y0, y1, alien, band=None):
    """A ring of walls round x0..x1 / z0..z1 from y0 to y1; the corners in the city's corner material, the row `band` (if
    given) in the city's colour."""
    corner = corner_of(alien)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if x in (x0, x1) or z in (z0, z1):
                    is_corner = x in (x0, x1) and z in (z0, z1)
                    m.block(x, y, z, corner if is_corner else ("@roof" if y == band else "@wall"))


def deck(m, x0, x1, z0, z1, y, block, band=False):
    """A deck from x0..x1 / z0..z1 at y; with `band` its outer ring is in the city's colour."""
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            m.block(x, y, z, "@roof" if band and (x in (x0, x1) or z in (z0, z1)) else block)


def glass(m, cells):
    for x, y, z in cells:
        m.block(x, y, z, "glass")


def doorway(m, x, z, width=2, high=3, along_x=True):
    """Clears a doorway `width` wide and `high` tall whose lower column is (x, z) on the floor y = 1."""
    for k in range(width):
        for y in range(1, high + 1):
            m.air(x + k if along_x else x, y, z if along_x else z + k)


def shelf(m, x, z, top="flower_pot"):
    """A shelf: a cabinet of light planks with something on it."""
    m.block(x, 1, z, "wood_planks_light")
    m.block(x, 2, z, top, shape=POT if top == "flower_pot" else 0)


def bed(m, head, foot):
    """A two-cell bed: the head at `head`, the foot on `foot` (a neighbour; the yaw points from the head to the foot)."""
    (hx, hy, hz), (fx, _, fz) = head, foot
    yaw = {(0, 1): 0, (-1, 0): 1, (0, -1): 2, (1, 0): 3}[(fx - hx, fz - hz)]
    m.block(hx, hy, hz, "bed", shape=BED_HEAD | yaw)
    m.block(fx, hy, fz, "bed", shape=BED_FOOT | yaw)


def path_strip(m, depth):
    """The paved strip before the front, `depth` rows deep."""
    for z in range(depth):
        for x in range(m.w):
            m.block(x, 0, z, "@path")


def lantern_post(m, x, z, high=2):
    for y in range(1, high + 1):
        m.block(x, y, z, "@accent", shape=POST)
    m.block(x, high + 1, z, "lantern")


# ------------------------------------------------------------------ the town hall (the "Buergerhaus")

def town_hall(alien):
    """Twelve wide, ten deep behind a paved strip; two storeys (floor 0, deck 4, ceiling 8) under a gable roof whose ridge
    runs along the front, two crossed flags on the ridge. The door (two wide) in the middle of the front."""
    w, front, depth = 12, 1, 10
    z0, z1 = front, front + depth - 1
    m = Module(w, 18, front + depth)
    path_strip(m, front)
    deck(m, 0, w - 1, z0, z1, 0, "@floor")
    walls(m, 0, w - 1, z0, z1, 1, 3, alien)
    deck(m, 0, w - 1, z0, z1, 4, "@floor", band=True)
    walls(m, 0, w - 1, z0, z1, 5, 7, alien)
    deck(m, 0, w - 1, z0, z1, 8, "@wall", band=True)

    # Windows: downstairs one row, upstairs tall ones (two rows) — the front of a house of some standing.
    glass(m, [(x, 2, z0) for x in (2, 3, 8, 9)] + [(x, 2, z1) for x in (2, 3, 5, 6, 8, 9)])
    glass(m, [(x, y, z0) for x in (2, 3, 5, 6, 8, 9) for y in (5, 6)] + [(x, 6, z1) for x in (2, 3, 5, 6, 8, 9)])
    glass(m, [(x, y, z) for x in (0, w - 1) for z in (3, 4, 7, 8) for y in (2, 6)])

    # The gable roof: each row steps in by one from front and back up to a ridge two rows wide.
    for i, y in enumerate(range(9, 14)):
        m.fill(0, y, z0 + i, w - 1, y, z1 - i, "@roof")

    # Two crossed flags on the ridge: an X of two poles (seen from the front) and a cloth on each pole's top end.
    zf, base = z0 + 4, 14
    for k in range(3):
        m.block(4 + k, base + k, zf, "@accent")  # bottom left to top right
        m.block(6 - k, base + k, zf, "@accent")  # bottom right to top left
    for x in (7, 8):
        for y in (base + 1, base + 2):
            m.block(x, y, zf, "@roof")  # the cloth of the pole that ends top right
            m.block(x - 5, y, zf, "@roof")  # … and of the one that ends top left

    # The door in the middle of the front.
    doorway(m, 5, z0)
    m.marker(5, 1, z0, "door_slide")
    m.marker(5, 1, 0, "entrance")
    lantern_post(m, 1, 0)
    lantern_post(m, w - 2, 0)

    # A staircase along the west wall (x = 1): steps z 4..6 rising toward +Z, the cells under them walled in, holes in
    # the deck above, a rail upstairs on the hole's open side; the landing is (1, 5, 7).
    for i, z in enumerate((4, 5, 6)):
        m.block(1, 1 + i, z, "@wall", shape=STAIRS | 0)
        for y in range(1, 1 + i):
            m.block(1, y, z, "@wall")
        m.air(1, 4, z)
        m.block(2, 5, z, "@accent", shape=FENCE | 1)

    # The hall: the desk across the room (plain planks), the mayor behind it, benches before it facing it (their backs to
    # the door), plants, lights in the deck. The lane from the door (x 5..6) stays free.
    for x in (4, 5, 6, 7):
        m.block(x, 1, z0 + 5, "wood_planks_mahogany", shape=TABLE)
    m.marker(5, 1, z0 + 6, "mayor")
    for x in (2, 3, 8, 9):
        m.block(x, 1, z0 + 2, "wood_planks", shape=BENCH | 2)
    for x in (8, 9):
        m.block(x, 1, z0 + 3, "wood_planks", shape=BENCH | 2)
    for x, z in ((3, z1 - 1), (8, z1 - 1), (w - 2, z0 + 1)):
        m.block(x, 1, z, "flower_pot", shape=POT)
    for x, z in ((4, 4), (8, 4), (4, 8), (8, 8)):
        m.block(x, 4, z, "strip_light_warm")

    # Upstairs, the mayor's flat: a bed along the back wall, a table, a crate, a plant, lights in the ceiling.
    bed(m, (w - 2, 5, z1 - 1), (w - 3, 5, z1 - 1))
    m.block(w - 2, 5, z0 + 2, "wood_planks", shape=TABLE)
    m.block(w - 2, 5, z0 + 1, "flower_pot", shape=POT)
    m.block(4, 5, z1 - 1, "wood_crate")
    for x, z in ((5, 4), (8, 7)):
        m.block(x, 8, z, "strip_light_warm")

    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the clock tower

HEAD = 5            # the clock's head: a closed cube of HEAD x HEAD x HEAD
HEAD_Y = 13         # its lowest row
TOWER = 7           # the module's side


def clock_tower(alien):
    """A seven-by-seven lot: a paved ring, a base of 5 x 5 with the door, a shaft of 3 x 3 with slit windows, the head of
    5 x 5 x 5 (rows 13..17) with the `clock` marker in its middle cell (3, 15, 3), a pointed roof and a spire on top."""
    m = Module(TOWER, 24, TOWER)
    lo, hi = 1, TOWER - 2         # the base's and the head's walls (x and z)
    c = TOWER // 2                # the middle column
    m.fill(0, 0, 0, TOWER - 1, 0, TOWER - 1, "@path")
    deck(m, lo, hi, lo, hi, 0, "@floor")
    walls(m, lo, hi, lo, hi, 1, 4, alien, band=4)
    deck(m, lo, hi, lo, hi, 5, "@wall", band=True)
    glass(m, [(c, 2, hi), (lo, 2, c), (hi, 2, c)])  # slit windows in the base

    # The shaft: a ring of 3 x 3 (hollow in its middle), a slit in every face twice.
    walls(m, c - 1, c + 1, c - 1, c + 1, 6, HEAD_Y - 1, alien)
    glass(m, [(x, y, z) for y in (8, 9) for (x, z) in ((c, c - 1), (c, c + 1), (c - 1, c), (c + 1, c))])

    # The head: a closed cube; every face flat and solid, its middle 3 x 3 the dial plate; hollow inside.
    top = HEAD_Y + HEAD - 1
    for x in range(lo, hi + 1):
        for y in range(HEAD_Y, top + 1):
            for z in range(lo, hi + 1):
                face = x in (lo, hi) or z in (lo, hi) or y in (HEAD_Y, top)
                if not face:
                    continue
                dial = (x in (lo, hi) and lo < z < hi and HEAD_Y < y < top) or (z in (lo, hi) and lo < x < hi and HEAD_Y < y < top)
                m.block(x, y, z, DIAL if dial else ("@roof" if y == top else "@wall"))
    m.marker(c, HEAD_Y + HEAD // 2, c, "clock")

    # The pointed roof and the spire: narrower than the head, so nothing stands in front of a dial.
    m.fill(c - 1, top + 1, c - 1, c + 1, top + 1, c + 1, "@roof")
    m.block(c, top + 2, c, "@roof")
    for y in (top + 3, top + 4):
        m.block(c, y, c, "@accent", shape=POST)

    # The door at the foot (front wall z = 1), a lantern on a post either side of the path.
    doorway(m, c - 1, lo)
    m.marker(c - 1, 1, lo, "door_slide")
    m.marker(c - 1, 1, 0, "entrance")
    lantern_post(m, 0, 0)
    lantern_post(m, TOWER - 1, 0)

    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the pharmacy

def pharmacy(alien):
    """Twelve wide, nine deep behind a paved strip under an awning: the door in the middle of the front between two display
    windows, a raised front above the deck carrying the green cross. The shop in front, the back room with the bed
    behind a partition (z 6) whose doorway lines up with the front door."""
    w, front, depth, top = 12, 1, 9, 5
    z0, z1 = front, front + depth - 1
    m = Module(w, top + 7, front + depth)
    path_strip(m, front)
    deck(m, 0, w - 1, z0, z1, 0, "@floor")
    walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    deck(m, 0, w - 1, z0, z1, top, "@wall")

    # The front: the door (x 5..6), a display window either side, side windows.
    doorway(m, 5, z0)
    glass(m, [(x, y, z0) for x in (1, 2, 3, 8, 9, 10) for y in (1, 2, 3)])
    glass(m, [(x, 2, z) for x in (0, w - 1) for z in (3, 4, 7)])

    # The raised front over the deck (rows 6..10) with the green cross: two wide arms in a square of four.
    for x in range(w):
        for y in range(top + 1, top + 6):
            m.block(x, y, z0, "@roof" if y == top + 5 else "@wall")
    for x in (5, 6):
        for y in range(top + 1, top + 5):
            m.block(x, y, z0, "light_green")
    for x in (4, 7):
        for y in (top + 2, top + 3):
            m.block(x, y, z0, "light_green")
    for x in range(w):
        for z in range(z0 + 1, z1 + 1):
            if (x in (0, w - 1) or z == z1) and (x + z) % 2 == 0:
                m.block(x, top + 1, z, corner_of(alien))  # a toothed parapet round the rest of the roof

    # The awning over the strip.
    for x in range(w):
        m.block(x, top - 1, 0, "@roof", shape=SLAB)
    for x in (1, w - 2):
        m.block(x, 1, 0, "flower_pot", shape=POT)

    # The partition with its doorway (x 5..6) in line with the front door.
    for x in range(1, w - 1):
        for y in range(1, top):
            if x not in (5, 6) or y == top - 1:
                m.block(x, y, z0 + 5, "@wall")
    m.marker(5, 1, z0 + 5, "door_slide")

    # The shop: the counter left of the aisle (plain planks), the pharmacist behind it, shelves of pots along the right
    # wall and behind the counter, lights in the ceiling.
    for x in (2, 3, 4):
        m.block(x, 1, z0 + 3, "wood_planks_light", shape=TABLE)
    m.marker(3, 1, z0 + 4, "pharmacist")
    for z in (z0 + 1, z0 + 2, z0 + 3, z0 + 4):
        shelf(m, w - 2, z, "flower_pot" if z % 2 == 0 else "crate")
    shelf(m, 1, z0 + 4)
    for x, z in ((3, z0 + 2), (8, z0 + 2), (3, z1 - 1), (8, z1 - 1)):
        m.block(x, top, z, "strip_light_warm")

    # The back room: the pharmacist's bed, a table, a plant.
    bed(m, (w - 2, 1, z1 - 1), (w - 3, 1, z1 - 1))
    m.block(1, 1, z1 - 1, "wood_planks", shape=TABLE)
    m.block(2, 1, z1 - 1, "flower_pot", shape=POT)

    m.marker(5, 1, z0, "door_slide")
    m.marker(5, 1, 0, "entrance")
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the tuning garage

def garage(alien):
    """Fifteen wide, ten deep behind an apron of two: the hall (x 1..9) behind a gate four wide, the mechanic's side room
    (x 11..13) behind a partition, a flat roof with the coloured lights along its front edge."""
    w, front, depth, top = 15, 2, 10, 5
    z0, z1 = front, front + depth - 1
    m = Module(w, top + 3, front + depth)
    path_strip(m, front)
    deck(m, 0, w - 1, z0, z1, 0, "concrete")
    walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    deck(m, 0, w - 1, z0, z1, top, "@wall")

    # The gate: four wide, three tall (the server hangs one wide sliding door in it).
    doorway(m, 4, z0, width=4)
    m.marker(4, 1, z0, "door_slide")
    m.marker(4, 1, 0, "entrance")
    glass(m, [(x, y, z) for x in (0, w - 1) for z in (5, 6, 8, 9) for y in (2, 3)])
    glass(m, [(x, y, z1) for x in (2, 3, 7, 8, 12) for y in (2, 3)])

    # The partition (x = 10) to the side room, its doorway at z 8..9.
    for z in range(z0 + 1, z1):
        for y in range(1, top):
            if z not in (z0 + 6, z0 + 7) or y == top - 1:
                m.block(10, y, z, "@wall")
    m.marker(10, 1, z0 + 6, "door_slide")

    # The workshop: the tuning console against the back wall, its front to the room, the mechanic beside it; tool shelves
    # along the west wall, tyre stacks and parts crates on the east side; the bay before the gate stays open.
    m.block(5, 1, z1 - 1, "tuning_console", shape=FRONT_NEG_Z)
    m.marker(6, 1, z1 - 1, "mechanic")
    for z in range(z0 + 2, z0 + 8):
        m.block(1, 1, z, "metal_panel")
        m.block(1, 2, z, "crate" if z % 2 == 0 else "steel_floor", shape=0 if z % 2 == 0 else SLAB)
    for x, z, high in ((9, z0 + 1, 3), (9, z0 + 2, 2), (8, z0 + 4, 1)):
        for y in range(1, high + 1):
            m.block(x, y, z, "blackened_sandstone", shape=CYLINDER)  # a stack of tyres
    for x in (2, 3):
        m.block(x, 1, z1 - 1, "wood_crate")
    m.block(2, 2, z1 - 1, "crate")
    for x, z in ((3, z0 + 3), (7, z0 + 3), (3, z0 + 7), (7, z0 + 7), (12, z0 + 4)):
        m.block(x, top, z, "strip_light_warm")

    # The side room: the mechanic's bed, a crate, a plant.
    bed(m, (13, 1, z0 + 1), (13, 1, z0 + 2))
    m.block(11, 1, z0 + 1, "wood_crate")
    m.block(13, 1, z1 - 1, "flower_pot", shape=POT)

    # On the roof: the coloured lights along the front edge, a corner post at each end.
    for i, x in enumerate(range(1, w - 1)):
        m.block(x, top + 1, z0, ROOF_LIGHTS[i % len(ROOF_LIGHTS)])
    for x in (0, w - 1):
        m.block(x, top + 1, z0, corner_of(alien))
        m.block(x, top + 1, z1, corner_of(alien))

    # On the apron: a tyre stack beside the gate's lane.
    for y in (1, 2):
        m.block(12, y, 1, "blackened_sandstone", shape=CYLINDER)
    m.block(13, 1, 1, "blackened_sandstone", shape=CYLINDER)
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ entries

BUILDINGS = (
    # key, name, function, builder
    ("city_town_hall_1", "City Town Hall", "town_hall", town_hall),
    ("city_clock_tower_1", "City Clock Tower", "clock_tower", clock_tower),
    ("city_pharmacy_1", "City Pharmacy", "pharmacy", pharmacy),
    ("city_garage_1", "City Tuning Garage", "garage", garage),
)


def building_entry(key, name, function, m, alien):
    palette, rows, markers = compact_body(m)
    out = {
        "key": key,
        "name": name,
        "tier": "city",
        "kind": "settlement",
        "role": "",  # never a slot of the classic plot grid: the planned kits name these by key
        "kit": FAMILY,
        "function": function,
        "pack": "default",
        "weight": 1,
        "minTerrainGeneration": GENERATION,
        "width": m.w,
        "height": m.height_used(),
        "length": m.l,
        "palette": palette,
        "rows": rows,
        "cells": markers,
    }
    if alien:
        out["style"] = "alien"
    return out


def building_modules():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        for key, name, function, builder in BUILDINGS:
            out.append(building_entry(key + suffix, prefix + name, function, builder(alien), alien))
    return out


def fourth_kits(all_kits, have):
    """The fourth city kits: copies of the third ones without the old clock landmark, with the four buildings."""
    out = []
    for layout in ("grown", "grid"):
        third = next(k for k in all_kits if k.get("key") == f"city_{layout}_3")
        kit = copy.deepcopy(third)
        kit.pop("maxTerrainGeneration", None)
        kit["key"] = f"city_{layout}_4"
        kit["name"] = f"City {'Grown' if layout == 'grown' else 'Grown Grid'} 4 (city buildings)"
        kit["minTerrainGeneration"] = GENERATION
        kit["entries"] = [e for e in kit["entries"] if e["module"] != OLD_CLOCK]
        for e in kit["entries"]:
            e["weight"] = e.get("weight", 1) * WEIGHT_SCALE
        for key, _name, function, _builder in BUILDINGS:
            kit["entries"] += [entry(key, weight=WEIGHTS[function]), entry(key + "_alien", weight=WEIGHTS[function])]
        missing = [e["module"] for e in kit["entries"] if e["module"] not in have]
        if missing:
            raise SystemExit(f"{kit['key']}: kit entries name modules that do not exist: {missing}")
        out.append(kit)
    return out


def main():
    pool = _load(POOL)
    for m in building_modules():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    dump_lf(POOL, pool)

    have = {t["key"] for t in pool}
    all_kits = _load(KITS)
    new = fourth_kits(all_kits, have)
    for kit in all_kits:
        # The third city kits end at generation 51: a world of the city buildings draws their successors.
        if kit.get("key") in ("city_grown_3", "city_grid_3"):
            kit["maxTerrainGeneration"] = GENERATION - 1
    for kit in new:
        # The generation a later tool ended this kit at (gen_city_police_modules.py: the fourth kits at 56) survives a rerun.
        ended = next((k.get("maxTerrainGeneration") for k in all_kits if k.get("key") == kit["key"]), None)
        if ended is not None:
            kit["maxTerrainGeneration"] = ended
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, box {kit['extent']}, {kit['modulesMin']}-{kit['modulesMax']} lots, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)


if __name__ == "__main__":
    main()
