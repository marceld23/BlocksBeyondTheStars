# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the city services (terrain generation 51, #4201): the spaceport, the supermarket and the third settlement kits.

Why: a rolled settlement was small (a city: 16 buildings in the middle, three of them houses) and a city offered nothing
a town did not. A world of generation 51 plans bigger settlements with real streets of houses, and every city holds two
services of its own:

  spaceport    an apron of 59 x 40 with six landing fields of 17 x 17 (three by two, lanes of two columns between and
               around them). Each field: a hazard border, a light set into every corner and a cross in the city's colour
               round a light in the middle. A `landing_field` marker stands over every field's middle — the server reads
               the fields from them (GameServerCityPads.cs). Posts with lanterns on the rim, green lights at the gate. The
               planner seats it in a corner of the city before anything else grows (SettlementPlanBuilder.Spaceport.cs).
  supermarket  a hall of 16 x 12 behind an awning: a glass front, a till with the grocer's counter, shelves, lights set
               into the ceiling and a row of machines along the back wall. Three variants with three, four or five of the
               machines (vending machine and parcel station in every one). No `room` marker: the hall is furnished here,
               the room furnisher keeps out.

Kits: `<tier>_grown_3` / `<tier>_grid_3` (minTerrainGeneration 51) — the lively kits' entries with a bigger box
(`extent`), more lots (`modulesMin` / `modulesMax`) and the houses' draw weight raised, so a settlement is mostly homes.
The city kits add the two services; the planner takes exactly one module of each service function
(SettlementPlanner.PickModules). The `_2` kits get `maxTerrainGeneration` 50.

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    python tools/gen_city_services_modules.py
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from merge_structure import _load  # noqa: E402
import gen_lively_settlement_modules as lively  # noqa: E402
from gen_lively_settlement_modules import BENCH, KITS, POOL, POST, POT, SLAB, compact_body, dump_lf, entry, upsert  # noqa: E402
from settlement_module_shapes import Module  # noqa: E402

GENERATION = 51
FAMILY = "settlement_city_services"
TABLE = 14 << 2

# A cube with a front keeps the face its front looks out of in the descriptor's up-face field (CubeFacing.Pack):
# 2 = +X, 3 = -X, 4 = +Z, 5 = -Z. Turning a module turns it.
FRONT_NEG_X = 3 << 8
FRONT_NEG_Z = 5 << 8

# What each tier grows to: the box side, the lot target and the factor on the houses' draw weight (measured with the real
# planner over 300 seeds per kit — medians of 5 / 10 / 18 / 36 buildings, 2 / 5 / 7 / 20 of them houses).
SIZES = {
    "hamlet": (48, 5, 8, 3),
    "village": (72, 12, 17, 4),
    "town": (96, 20, 28, 4),
    "city": (128, 36, 48, 4),
}

# The machines of a supermarket variant, in the order they stand along the back wall, and the columns they stand in.
MACHINES = (
    ("vending_machine", "return_machine", "parcel_station"),
    ("vending_machine", "poster_machine", "arcade_machine", "parcel_station"),
    ("vending_machine", "return_machine", "poster_machine", "arcade_machine", "parcel_station"),
)
MACHINE_COLUMNS = {3: (5, 7, 9), 4: (3, 5, 9, 11), 5: (3, 5, 7, 9, 11)}


# ------------------------------------------------------------------ the supermarket

def supermarket(variant, alien):
    """A hall 16 wide and 12 deep behind a paved strip of two under an awning. The door (two wide, three high) is in the
    middle of the front; an `entrance` marker on the -Z edge names the road side."""
    w, depth, front, top = 16, 12, 2, 5
    z0, z1 = front, front + depth - 1
    m = Module(w, top + 6, front + depth)
    corner = "@accent" if alien else "@wall"

    m.fill(0, 0, z0, w - 1, 0, z1, "@floor")
    for y in range(1, top):
        for x in range(w):
            for z in range(z0, z1 + 1):
                if x in (0, w - 1) or z in (z0, z1):
                    is_corner = x in (0, w - 1) and z in (z0, z1)
                    m.block(x, y, z, corner if is_corner else ("@roof" if y == top - 1 else "@wall"))  # a band in the city's colour
    m.fill(0, top, z0, w - 1, top, z1, "@wall")
    for x in range(w):
        for z in range(z0, z1 + 1):
            if (x in (0, w - 1) or z in (z0, z1)) and (x + z) % 2 == 0:
                m.block(x, top + 1, z, corner)

    # The front: the doorway, a glass front left and right of it, lights over the door.
    for x in (7, 8):
        for y in (1, 2, 3):
            m.air(x, y, z0)
    for x in list(range(2, 6)) + list(range(10, 14)):
        for y in (1, 2, 3):
            m.block(x, y, z0, "glass")
    for x in (6, 7, 8, 9):
        m.block(x, top - 1, z0, "strip_light_warm")
    for x in (0, w - 1):
        for z in (z0 + 3, z0 + 4, z0 + 7, z0 + 8):
            for y in (2, 3):
                m.block(x, y, z, "glass")

    # The strip before the door: paved, under an awning in the city's colour, two benches and a flower pot beside the lane.
    for z in range(front):
        for x in range(w):
            m.block(x, 0, z, "@path")
            m.block(x, top - 1, z, "@roof", shape=SLAB)
    for x in (0, w - 1):
        for y in (1, 2, 3):
            m.block(x, y, 0, "@accent", shape=POST)
    m.block(2, 1, 1, "wood_planks", shape=BENCH | 0)
    m.block(3, 1, 1, "wood_planks", shape=BENCH | 0)
    m.block(12, 1, 1, "flower_pot", shape=POT)

    # Lights set into the ceiling.
    for x, z in ((4, z0 + 3), (11, z0 + 3), (7, z0 + 6), (4, z0 + 8), (11, z0 + 8)):
        m.block(x, top, z, "strip_light_warm")

    # The till, right of the door: the grocer's counter between two tables, the grocer behind it.
    m.block(11, 1, z0 + 2, "wood_planks_light", shape=TABLE)
    m.block(11, 1, z0 + 3, "shop_counter", shape=FRONT_NEG_X)
    m.block(11, 1, z0 + 4, "wood_planks_light", shape=TABLE)
    m.marker(12, 1, z0 + 3, lively.POSTS["shop"])

    # The shelves: three gondolas (a base, a board on it, a pot at each end); the aisle from the door to the machines stays
    # open (x 6..8), and so does the row in front of the machines.
    for xs, z in (((2, 3, 4, 5), z0 + 4), ((2, 3, 4, 5), z0 + 7), ((10, 11, 12, 13), z0 + 7)):
        for x in xs:
            m.block(x, 1, z, "wood_planks_light")
            m.block(x, 2, z, "flower_pot" if x in (xs[0], xs[-1]) else "wood_planks", shape=POT if x in (xs[0], xs[-1]) else SLAB)

    # The machines along the back wall, their fronts to the door.
    machines = MACHINES[variant]
    for block, x in zip(machines, MACHINE_COLUMNS[len(machines)]):
        m.block(x, 1, z1 - 1, block, shape=FRONT_NEG_Z)

    # On the roof: a mast with a lantern (the shop is found at night).
    for y in (top + 1, top + 2, top + 3):
        m.block(2, y, z0 + 2, "@accent", shape=POST)
    m.block(2, top + 4, z0 + 2, "lantern")

    m.marker(7, 1, z0, "door_slide")
    m.marker(7, 1, 0, "entrance")
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ the spaceport

FIELD = 17
FIELD_X = (2, 21, 40)
FIELD_Z = (2, 21)
PORT_W, PORT_L = 59, 40


def spaceport(alien):
    """The apron: six landing fields (three along x, two along z), lanes of two columns between and around them. The gate
    is the middle of the -Z side (an `entrance` marker there); a `landing_field` marker stands over every field's middle."""
    m = Module(PORT_W, 6, PORT_L)
    m.fill(0, 0, 0, PORT_W - 1, 0, PORT_L - 1, "concrete")
    for fx in FIELD_X:
        for fz in FIELD_Z:
            x1, z1 = fx + FIELD - 1, fz + FIELD - 1
            cx, cz = fx + FIELD // 2, fz + FIELD // 2
            m.fill(fx, 0, fz, x1, 0, z1, "steel_floor")
            for x in range(fx, x1 + 1):
                for z in range(fz, z1 + 1):
                    if x in (fx, x1) or z in (fz, z1):
                        m.block(x, 0, z, "strip_light_cyan" if x in (fx, x1) and z in (fz, z1) else "cargo_floor")
            for d in (-2, -1, 1, 2):
                m.block(cx + d, 0, cz, "@roof")
                m.block(cx, 0, cz + d, "@roof")
            m.block(cx, 0, cz, "strip_light_warm")
            m.marker(cx, 1, cz, "landing_field")

    def post(x, z, light):
        for y in (1, 2, 3):
            m.block(x, y, z, "@accent", shape=POST)
        m.block(x, 4, z, light)

    for x, z in ((0, 0), (PORT_W - 1, 0), (0, PORT_L - 1), (PORT_W - 1, PORT_L - 1), (19, PORT_L - 1), (39, PORT_L - 1)):
        post(x, z, "lantern")
    post(27, 0, "light_green")  # the gate: the lane comes in between these two
    post(32, 0, "light_green")
    m.marker(29, 1, 0, "entrance")
    m.h = m.height_used()
    return m


# ------------------------------------------------------------------ entries

def service_entry(key, name, function, m, alien):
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


def service_modules():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        out.append(service_entry(f"city_spaceport_1{suffix}", f"{prefix}City Spaceport", "spaceport", spaceport(alien), alien))
        for v in range(3):
            out.append(service_entry(f"city_supermarket_{v + 1}{suffix}", f"{prefix}City Supermarket {v + 1} ({len(MACHINES[v])} machines)",
                                     "supermarket", supermarket(v, alien), alien))
    return out


def is_house(module_key):
    return "_house_" in module_key


def kits(have):
    forms = {
        "hamlet": ["street", "cluster", "round", "bank"],
        "village": ["street", "green", "round", "cluster", "cross", "bank"],
        "town": ["street", "green", "cluster", "cross", "bank"],
        "city": ["street", "cluster", "cross", "bank"],
    }
    out = []
    for tier, (extent, lots_min, lots_max, houses) in SIZES.items():
        for layout, weight in (("grown", 8), ("grid", 5)):
            entries = [dict(e) for e in lively.lively_entries(tier, have)]
            for e in entries:
                if is_house(e["module"]):
                    e["weight"] *= houses
            if tier == "city":
                for key in ("city_spaceport_1", "city_supermarket_1", "city_supermarket_2", "city_supermarket_3"):
                    entries += [entry(key), entry(key + "_alien")]
            missing = [e["module"] for e in entries if e["module"] not in have]
            if missing:
                raise SystemExit(f"{tier}: kit entries name modules that do not exist: {missing}")
            kit = {
                "key": f"{tier}_{layout}_3",
                "name": f"{tier.capitalize()} {'Grown' if layout == 'grown' else 'Grown Grid'} 3 (city services)",
                "kind": "settlement",
                "tier": tier,
                "pack": "default",
                "weight": weight,
                "minTerrainGeneration": GENERATION,
                "layout": layout,
                "extent": extent,
                "modulesMin": lots_min,
                "modulesMax": lots_max,
                "entries": entries,
            }
            if layout == "grown":
                kit["forms"] = forms[tier]
            out.append(kit)
    return out


def main():
    pool = _load(POOL)
    for m in service_modules():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    dump_lf(POOL, pool)

    have = {t["key"] for t in pool}
    all_kits = _load(KITS)
    new = kits(have)
    capped = 0
    for kit in all_kits:
        # The lively kits end at generation 50: a world of the city services draws their successors.
        if kit["key"].endswith("_2") and kit.get("minTerrainGeneration") == lively.GENERATION and kit.get("kind") == "settlement" \
                and kit.get("maxTerrainGeneration") != GENERATION - 1:
            kit["maxTerrainGeneration"] = GENERATION - 1
            capped += 1
    for kit in new:
        # The generation a later tool ended this kit at (gen_city_buildings_modules.py: the city kits at 51) survives a rerun.
        ended = next((k.get("maxTerrainGeneration") for k in all_kits if k.get("key") == kit["key"]), None)
        if ended is not None:
            kit["maxTerrainGeneration"] = ended
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, box {kit['extent']}, {kit['modulesMin']}-{kit['modulesMax']} lots, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)
    print(f"{capped} lively kit(s) now end at generation {GENERATION - 1}.")


if __name__ == "__main__":
    main()
