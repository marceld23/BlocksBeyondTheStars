# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the police station (terrain generation 57, #4480): a city building, the fifth city kits and Earth's police
district.

Why: Justus wished for police officers in the settlements — settlers who still believe in the old SPS (the Scout and
Pioneer Service is gone, docs/developer/LORE_STRUCTURE.md) and want to found it again. They wear the escort wing's old
Guardian armour with blue lights, carry one Guardian weapon and sell a little police gear from the station's counter.

  police station  (function police) a one-storey station behind a paved strip: the door between two windows with two blue
                  lights right above it and a light bar of blue and white on the raised front; inside the front office a
                  counter of plain planks with the `police_officer` marker behind it and gear shelves; behind a partition
                  a holding cell with iron bars (posts of iron_block) and a sliding door, and the officer's back room with
                  the bed. No new block.

Like the other city buildings it carries no `room` marker (it is furnished here) and no `npc` marker (the officer is its
one resident), an `entrance` marker on its -Z edge and the front door within three rows of it; the baker hangs the door
sign `fn=police` there. A human and an `_alien` variant (the alien one keeps the city's crystal corners).

Kits: `city_grown_5` / `city_grid_5` (minTerrainGeneration 57) — the fourth city kits exactly as
tools/gen_city_buildings_modules.py writes them, plus the police station as a random draw (min 0, max 1) with the weight
below. The fourth city kits get `maxTerrainGeneration` 56. Towns, villages and hamlets are untouched: a village never has a
police station.

Earth: the district `earth_police_1` (role city_housing: the station at the street, two town houses behind it) and the kit
`city_earth_3` (minTerrainGeneration 57) — `city_earth_2` as tools/gen_earth_city_modules.py writes it plus the police
district as a random draw. The server composes a metropolis of a generation-57 world from it (GameServer.EarthCityKitFor).

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    uv run --no-project python tools/gen_city_police_modules.py
"""
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_city_buildings_modules as buildings
import gen_earth_city_modules as earth
from gen_lively_settlement_modules import (
    KITS,
    POOL,
    POST,
    POT,
    SLAB,
    dump_lf,
    entry,
    upsert,
)
from merge_structure import _load
from settlement_module_shapes import TABLE, Module

GENERATION = 57
FAMILY = "settlement_city_police"
FUNCTION = "police"
KEEPER = "police_officer"

# The police station's draw weight in the fifth city kits (one entry per style, at most one module per city). Measured with
# the real planner over 160 cities per kit (PoliceStationTests) for a share of about half of the cities: the station is
# meant to stand in some cities, not in every one.
WEIGHT = 2

# The police district's draw weight in `city_earth_3` (at most one, not required).
EARTH_WEIGHT = 2

BLUE = "light_blue"
WHITE = "light_white"
BARS = "iron_block"


def police_station(alien):
    """Thirteen wide, ten deep behind a paved strip; one storey (floor 0, roof deck 5) and a raised front over the deck. The
    front office (z 2..5) in front of a partition at z 6 with two doorways — the cell's (x 4..5, behind bars) and the back
    room's (x 9..10); the cell (x 1..5) and the back room (x 7..11) side by side behind it, a wall between them at x 6."""
    w, front, depth, top = 13, 1, 10, 5
    z0, z1 = front, front + depth - 1
    m = Module(w, top + 5, front + depth)
    buildings.path_strip(m, front)
    buildings.deck(m, 0, w - 1, z0, z1, 0, "@floor")
    buildings.walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    buildings.deck(m, 0, w - 1, z0, z1, top, "@wall")

    # The front: the door (x 5..6) with two blue lights right above it, a window either side, side and back windows.
    buildings.doorway(m, 5, z0)
    for x in (5, 6):
        m.block(x, top - 1, z0, BLUE)
    buildings.glass(m, [(x, y, z0) for x in (2, 3, 9, 10) for y in (2, 3)])
    buildings.glass(m, [(x, 2, z) for x in (0, w - 1) for z in (3, 4)])
    buildings.glass(m, [(x, 2, z1) for x in (9, 10)])
    buildings.glass(m, [(0, 3, z0 + 7)])  # the cell's small window, high in the wall

    # The raised front over the deck (rows 6..8) with a light bar of blue and white across its middle.
    for x in range(w):
        for y in range(top + 1, top + 4):
            m.block(x, y, z0, "@roof" if y == top + 3 else "@wall")
    for i, x in enumerate(range(3, w - 3)):
        m.block(x, top + 2, z0, BLUE if i % 2 == 0 else WHITE)
    for x in range(w):
        for z in range(z0 + 1, z1 + 1):
            if (x in (0, w - 1) or z == z1) and (x + z) % 2 == 0:
                m.block(x, top + 1, z, buildings.corner_of(alien))  # a toothed parapet round the rest of the roof
    for x in (1, w - 2):
        m.block(x, 1, 0, "flower_pot", shape=POT)

    # The partition (z 6): a wall with the back room's doorway (x 9..10); the cell's front (x 1..5) is bars with a doorway
    # (x 4..5). The lintel row is wall all along.
    pz = z0 + 5
    for x in range(1, w - 1):
        for y in range(1, top):
            if y == top - 1:
                m.block(x, y, pz, "@wall")
            elif x <= 3:
                m.block(x, y, pz, BARS, shape=POST)
            elif x not in (4, 5, 9, 10):
                m.block(x, y, pz, "@wall")
    m.marker(4, 1, pz, "door_slide")
    m.marker(9, 1, pz, "door_slide")
    for z in range(pz + 1, z1):
        for y in range(1, top):
            m.block(6, y, z, "@wall")  # the wall between the cell and the back room

    # The front office: the counter right of the aisle (plain planks), the officer behind it, gear shelves along the left
    # wall (metal cabinets with crates and plates on them), lights in the ceiling. The lanes of the front door and of
    # the back-room door (x 9..10) stay free, so the counter is two planks long.
    for x in (7, 8):
        m.block(x, 1, z0 + 3, "wood_planks_light", shape=TABLE)
    m.marker(8, 1, z0 + 4, KEEPER)
    for z in (z0 + 1, z0 + 2, z0 + 3):
        m.block(1, 1, z, "metal_panel")
        m.block(1, 2, z, "crate" if z % 2 == 0 else "steel_floor", shape=0 if z % 2 == 0 else SLAB)
    m.block(w - 2, 1, z0 + 1, "flower_pot", shape=POT)
    for x, z in ((3, z0 + 2), (9, z0 + 2)):
        m.block(x, top, z, "strip_light_warm")

    # The cell: a plank bench along its back wall, a light. No bed — the keeper's bed is the back room's.
    for x in (1, 2, 3):
        m.block(x, 1, z1 - 1, "wood_planks", shape=SLAB)
    m.block(3, top, z0 + 7, "strip_light_warm")

    # The back room: the officer's bed along the east wall, a table, a crate, a plant, a light.
    buildings.bed(m, (w - 2, 1, z1 - 1), (w - 2, 1, z1 - 2))
    m.block(7, 1, z1 - 1, "wood_planks", shape=TABLE)
    m.block(8, 1, z1 - 1, "wood_crate")
    m.block(7, 1, z0 + 6, "flower_pot", shape=POT)
    m.block(9, top, z0 + 7, "strip_light_warm")

    m.marker(5, 1, z0, "door_slide")
    m.marker(5, 1, 0, "entrance")
    m.h = m.height_used()
    return m


def module_entries():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        m = police_station(alien)
        e = buildings.building_entry("city_police_1" + suffix, prefix + "City Police Station", FUNCTION, m, alien)
        e["kit"] = FAMILY
        e["minTerrainGeneration"] = GENERATION
        out.append(e)
    return out


def fifth_kits(all_kits, have):
    """The fifth city kits: the fourth ones as their own tool writes them, with the police station as one more draw."""
    out = []
    for kit in buildings.fourth_kits(all_kits, have):
        layout = kit["key"].split("_")[1]
        kit = copy.deepcopy(kit)
        kit["key"] = f"city_{layout}_5"
        kit["name"] = f"City {'Grown' if layout == 'grown' else 'Grown Grid'} 5 (police station)"
        kit["minTerrainGeneration"] = GENERATION
        kit["entries"] += [entry("city_police_1", weight=WEIGHT), entry("city_police_1_alien", weight=WEIGHT)]
        out.append(kit)
    return out


def police_district():
    """The police station at the street (its light bar toward it) with two town houses behind it, as the pharmacy's
    district lays them."""
    m = earth.district()
    earth.paste_building(m, police_station(False), 10, 3, sign_fn=FUNCTION)
    for n, (x, z) in enumerate(((2, 22), (22, 22))):
        m.paste(earth.town_house("house", n % 2, storeys=3), x, 0, z)
    for x, z, yaw in ((6, 17, 0), (25, 17, 0)):
        earth.bench(m, x, z, yaw)
    earth.planter(m, 12, 16, 19, 19, "flora_flower")
    for x, z in ((1, 1), (30, 1), (1, 30), (30, 30), (16, 21)):
        earth.lamp(m, x, z)
    earth.tree(m, 5, 5)
    earth.tree(m, 26, 5)
    m.marker(16, 1, 15, "npc")
    return m


def earth_police_kit():
    """`city_earth_3`: `city_earth_2` plus the police district as a random draw — named only by the server, for a metropolis
    of a world of terrain generation 57 or later; its own draw lane (`kitslots:city_earth_3:<seed>`)."""
    kit = earth.earth_buildings_kit()
    kit["key"] = "city_earth_3"
    kit["name"] = "Earth City 3 (police station)"
    kit["minTerrainGeneration"] = GENERATION
    kit["entries"].append(earth.entry("earth_police_1", weight=EARTH_WEIGHT))
    return kit


def main():
    pool = _load(POOL)
    for m in module_entries():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    d = earth.module_entry("earth_police_1", "Earth Police Station 1", "city_housing", police_district())
    # A free district draw of an older world's procedural city never takes it (CityGenerator: a module's
    # minTerrainGeneration gates the free draw); the kit city_earth_3 places it by key from generation 57.
    d = {k2: v for k, v in d.items() for k2, v in ([(k, v), ("minTerrainGeneration", GENERATION)] if k == "weight" else [(k, v)])}
    upsert(pool, d)
    print(f"{d['key']}: {d['width']}x{d['height']}x{d['length']}, {len(d['rows'])} rows, {len(d['cells'])} markers")
    dump_lf(POOL, pool)

    have = {t["key"] for t in pool}
    all_kits = _load(KITS)
    new = fifth_kits(all_kits, have)
    for kit in all_kits:
        # The fourth city kits end at generation 56: a world of the police station draws their successors.
        if kit.get("key") in ("city_grown_4", "city_grid_4"):
            kit["maxTerrainGeneration"] = GENERATION - 1
    for kit in new + [earth_police_kit()]:
        # The generation a later tool ended this kit at (gen_city_restaurant_modules.py: the fifth kits at 59) survives a rerun.
        ended = next((k.get("maxTerrainGeneration") for k in all_kits if k.get("key") == kit["key"]), None)
        if ended is not None:
            kit["maxTerrainGeneration"] = ended
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)


if __name__ == "__main__":
    main()
