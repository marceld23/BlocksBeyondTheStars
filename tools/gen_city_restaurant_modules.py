# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the restaurant (terrain generation 60, #4592): a city building, the sixth city kits and Earth's restaurant
district.

A city of a new world may hold a restaurant where a waiter in a white shirt with a bow tie (#4593) serves the dishes of
#4589 and the drinks of #4590:

  restaurant  (function restaurant) a one-storey house behind a small paved terrace: two tables with chairs under a striped
              awning, lanterns either side of the path, wide display windows, and on the raised front a white plate between
              a fork and a knife. Inside the dining room: five tables with a lamp or a plant on them and nine chairs (real
              seats), a counter of plain planks with the `waiter` marker behind it and the open kitchen along the back wall
              (scenery: a fridge, a sink, cabinets, a dark hob under a hood — never the stove block, which cooks). A
              partition closes off the waiter's back room with the bed. No new block, nothing that works.

Like the other city buildings it carries no `room` marker (it is furnished here) and no `npc` marker (the waiter is its one
resident), an `entrance` marker on its -Z edge and the front door within three rows of it; the baker hangs the door sign
`fn=restaurant` there. A human and an `_alien` variant (the alien one keeps the city's crystal corners).

Kits: `city_grown_6` / `city_grid_6` (minTerrainGeneration 60) — the fifth city kits exactly as
tools/gen_city_police_modules.py writes them, plus the restaurant as a random draw (min 0, max 1) with the weight below.
The fifth city kits get `maxTerrainGeneration` 59. Towns, villages and hamlets are untouched: only a city has a restaurant.

Earth: the district `earth_restaurant_1` (role city_housing: the restaurant at the street, two town houses behind it) and
the kit `city_earth_4` (minTerrainGeneration 60) — `city_earth_3` as the police tool writes it plus the restaurant district
as a random draw. The server composes a metropolis of a generation-60 world from it (GameServer.EarthCityKitFor).

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    uv run --no-project python tools/gen_city_restaurant_modules.py
"""
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_city_buildings_modules as buildings
import gen_city_police_modules as police
import gen_earth_city_modules as earth
from gen_lively_settlement_modules import (
    KITS,
    POOL,
    POT,
    SLAB,
    dump_lf,
    entry,
    upsert,
)
from merge_structure import _load
from settlement_module_shapes import CHAIR, TABLE, Module

GENERATION = 60
FAMILY = "settlement_city_restaurant"
FUNCTION = "restaurant"
KEEPER = "waiter"

# The restaurant's draw weight in the sixth city kits (one entry per style, at most one module per city). Measured with the
# real planner over 160 cities per kit (RestaurantTests) for a share of about half of the cities.
WEIGHT = 2

# The restaurant district's draw weight in `city_earth_4` (at most one, not required).
EARTH_WEIGHT = 2

# A chair's yaw points from the table to the seat: the backrest stands on the far side, whoever sits looks at the table.
SEAT_WEST = CHAIR | 1
SEAT_EAST = CHAIR | 3


def table_for_two(m, x, z, top=None):
    """A table at (x, z) with a chair west and east of it, and something on it (a lamp or a plant)."""
    m.block(x, 1, z, "wood_planks", shape=TABLE)
    m.block(x - 1, 1, z, "wood_planks_light", shape=SEAT_WEST)
    m.block(x + 1, 1, z, "wood_planks_light", shape=SEAT_EAST)
    if top:
        m.block(x, 2, z, top, shape=POT if top == "flower_pot" else 0)


def front(m, z0, top, alien):
    """The street side: the door between display windows, the striped awning over the terrace, the raised front with the
    plate between a fork and a knife, and a toothed parapet round the rest of the roof."""
    w = m.w
    buildings.doorway(m, 6, z0)
    buildings.glass(m, [(x, y, z0) for x in (1, 2, 3, 4, 9, 10, 11, 12, 13) for y in (1, 2, 3)])
    for x in range(w):
        m.block(x, top - 1, z0 - 1, "@roof" if x % 2 == 0 else "travertine", shape=SLAB)

    for x in range(2, w - 2):
        for y in range(top + 1, top + 4):
            m.block(x, y, z0, "@roof" if y == top + 3 else "@wall")
    for x in (6, 7, 8):
        for y in range(top + 1, top + 4):
            m.block(x, y, z0, "light_white" if x == 7 or y == top + 2 else "strip_light_warm")  # the plate
    for x in (4, 10):
        for y in range(top + 1, top + 4):
            m.block(x, y, z0, "iron_block")  # the fork and the knife
    z1 = m.l - 1
    for x in range(w):
        for z in range(z0, z1 + 1):
            edge = x in (0, w - 1) or z == z1 or (z == z0 and x in (1, w - 2))
            if edge and (x + z) % 2 == 0:
                m.block(x, top + 1, z, buildings.corner_of(alien))


def kitchen(m, z0, z1, top):
    """The counter across the room with the waiter behind it, and the open kitchen along the back wall. Scenery only."""
    for x in range(1, 7):
        m.block(x, 1, z0 + 6, "wood_planks_mahogany", shape=TABLE)
    m.block(1, 2, z0 + 6, "flower_pot", shape=POT)
    m.block(6, 2, z0 + 6, "table_lamp")
    m.marker(4, 1, z0 + 7, KEEPER)

    back = z1 - 1
    m.block(1, 1, back, "fridge", shape=buildings.FRONT_NEG_Z)
    m.block(2, 1, back, "sink", shape=buildings.FRONT_NEG_Z)
    for x in (3, 4):
        m.block(x, 1, back, "metal_panel")
        m.block(x, 2, back, "blackened_sandstone", shape=SLAB)  # the hob
        m.block(x, top - 1, back, "metal_panel")  # the hood
    m.block(5, 1, back, "wood_planks_light")
    m.block(5, 2, back, "flower_pot", shape=POT)  # kitchen herbs
    m.block(6, 1, back, "wood_planks_light")
    m.block(6, 2, back, "crate")
    m.block(7, 1, back, "wood_crate")
    for y in range(top + 1, top + 4):
        m.block(3, y, back, "bricks")  # the chimney over the hood


def back_room(m, z0, z1, top):
    """The waiter's room behind a partition (z 8, its doorway x 10..11; x 8 toward the kitchen): bed, table, plant, crate."""
    pz = z0 + 6
    for x in range(8, m.w - 1):
        for y in range(1, top):
            if x not in (10, 11) or y == top - 1:
                m.block(x, y, pz, "@wall")
    for z in range(pz + 1, z1):
        for y in range(1, top):
            m.block(8, y, z, "@wall")
    m.marker(10, 1, pz, "door_slide")
    buildings.bed(m, (m.w - 2, 1, z1 - 1), (m.w - 2, 1, z1 - 2))
    m.block(9, 1, z1 - 1, "wood_planks", shape=TABLE)
    m.block(9, 2, z1 - 1, "table_lamp")
    m.block(9, 1, pz + 1, "wood_crate")
    m.block(m.w - 2, 1, pz + 1, "flower_pot", shape=POT)


def restaurant(alien):
    """Fifteen wide, eleven deep behind a terrace of two; one storey (floor 0, roof deck 5). The dining room (z 3..7) in
    front; behind the counter (z 8, x 1..6; the way round it at x 7) the open kitchen, right of it the back room."""
    w, terrace, depth, top = 15, 2, 11, 5
    z0, z1 = terrace, terrace + depth - 1
    m = Module(w, top + 5, terrace + depth)
    buildings.path_strip(m, terrace)
    buildings.deck(m, 0, w - 1, z0, z1, 0, "wood_planks")
    buildings.walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    buildings.deck(m, 0, w - 1, z0, z1, top, "@wall")
    front(m, z0, top, alien)
    buildings.glass(m, [(x, y, z) for x in (0, w - 1) for z in (4, 5, 6) for y in (2, 3)])
    buildings.glass(m, [(x, 3, z1) for x in (6, 11)])

    # The terrace: a table for two either side of the path, a lantern on a post beside each, plants at the ends.
    table_for_two(m, 2, z0 - 1)
    table_for_two(m, 12, z0 - 1)
    for x in (4, 9):
        buildings.lantern_post(m, x, z0 - 1)
    for x in (0, w - 1):
        m.block(x, 1, z0 - 1, "flower_pot", shape=POT)

    # The dining room: five tables; the aisle from the door (x 6..7) to the counter and the back room's lane stay free.
    for x, z, on in ((2, 4, "table_lamp"), (2, 6, "flower_pot"), (9, 4, "flower_pot"), (12, 4, "table_lamp")):
        table_for_two(m, x, z, on)
    m.block(13, 1, z0 + 4, "wood_planks", shape=TABLE)
    m.block(13, 2, z0 + 4, "table_lamp")
    m.block(12, 1, z0 + 4, "wood_planks_light", shape=SEAT_WEST)
    kitchen(m, z0, z1, top)
    back_room(m, z0, z1, top)
    for x, z in ((3, 5), (7, 5), (11, 5), (4, 9), (11, 10)):
        m.block(x, top, z, "strip_light_warm")

    m.marker(6, 1, z0, "door_slide")
    m.marker(6, 1, 0, "entrance")
    m.h = m.height_used()
    return m


def module_entries():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        m = restaurant(alien)
        e = buildings.building_entry("city_restaurant_1" + suffix, prefix + "City Restaurant", FUNCTION, m, alien)
        e["kit"] = FAMILY
        e["minTerrainGeneration"] = GENERATION
        out.append(e)
    return out


def sixth_kits(all_kits, have):
    """The sixth city kits: the fifth ones as their own tool writes them, with the restaurant as one more draw."""
    out = []
    for kit in police.fifth_kits(all_kits, have):
        layout = kit["key"].split("_")[1]
        kit = copy.deepcopy(kit)
        kit["key"] = f"city_{layout}_6"
        kit["name"] = f"City {'Grown' if layout == 'grown' else 'Grown Grid'} 6 (restaurant)"
        kit["minTerrainGeneration"] = GENERATION
        kit["entries"] += [entry("city_restaurant_1", weight=WEIGHT), entry("city_restaurant_1_alien", weight=WEIGHT)]
        out.append(kit)
    return out


def restaurant_district():
    """The restaurant at the street with two town houses behind it, as the pharmacy's and the police's districts lay them."""
    m = earth.district()
    earth.paste_building(m, restaurant(False), 9, 3, sign_fn=FUNCTION)
    for n, (x, z) in enumerate(((2, 22), (22, 22))):
        m.paste(earth.town_house("house", n % 2, storeys=3), x, 0, z)
    for x, z, yaw in ((5, 17, 0), (26, 17, 0)):
        earth.bench(m, x, z, yaw)
    earth.planter(m, 12, 18, 19, 20, "flora_flower")
    for x, z in ((1, 1), (30, 1), (1, 30), (30, 30), (16, 23)):
        earth.lamp(m, x, z)
    earth.tree(m, 4, 5)
    earth.tree(m, 27, 5)
    m.marker(16, 1, 17, "npc")
    return m


def earth_restaurant_kit():
    """`city_earth_4`: `city_earth_3` plus the restaurant district as a random draw — named only by the server, for a
    metropolis of a world of terrain generation 60 or later; its own draw lane (`kitslots:city_earth_4:<seed>`)."""
    kit = police.earth_police_kit()
    kit["key"] = "city_earth_4"
    kit["name"] = "Earth City 4 (restaurant)"
    kit["minTerrainGeneration"] = GENERATION
    kit["entries"].append(earth.entry("earth_restaurant_1", weight=EARTH_WEIGHT))
    return kit


def main():
    pool = _load(POOL)
    for m in module_entries():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    d = earth.module_entry("earth_restaurant_1", "Earth Restaurant 1", "city_housing", restaurant_district())
    # A free district draw of an older world's procedural city never takes it (CityGenerator: a module's
    # minTerrainGeneration gates the free draw); the kit city_earth_4 places it by key from generation 60.
    d = {k2: v for k, v in d.items() for k2, v in ([(k, v), ("minTerrainGeneration", GENERATION)] if k == "weight" else [(k, v)])}
    upsert(pool, d)
    print(f"{d['key']}: {d['width']}x{d['height']}x{d['length']}, {len(d['rows'])} rows, {len(d['cells'])} markers")
    dump_lf(POOL, pool)

    have = {t["key"] for t in pool}
    all_kits = _load(KITS)
    new = sixth_kits(all_kits, have)
    for kit in all_kits:
        # The fifth city kits end at generation 59: a world of the restaurant draws their successors.
        if kit.get("key") in ("city_grown_5", "city_grid_5"):
            kit["maxTerrainGeneration"] = GENERATION - 1
    for kit in new + [earth_restaurant_kit()]:
        # The generation a later tool ended this kit at (gen_city_implant_shop_modules.py: the sixth kits at 60) survives a rerun.
        ended = next((k.get("maxTerrainGeneration") for k in all_kits if k.get("key") == kit["key"]), None)
        if ended is not None:
            kit["maxTerrainGeneration"] = ended
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)


if __name__ == "__main__":
    main()
