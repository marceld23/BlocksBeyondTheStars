# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the implant shop (terrain generation 61, #4619): a city building, the seventh city kits and Earth's implant shop
district.

A city of a new world may hold a small shop where a cyborg trader sells cyber parts and where a player can have body parts
changed on the spot:

  implant shop  (function implant_shop) a one-storey shop behind a paved strip: display windows either side of the door and on
                the raised front a big robot eye — a dark metal ring, a cyan iris, a white pupil. Inside, a counter of plain
                planks with the `cyborg_trader` marker behind it, glass cases along the right wall and a cushioned armchair
                under a lamp for whoever gets a new part (a real seat). A partition closes off the back room with the bed. No
                new block, nothing that works: the server ties the change of body parts to the trader's post, not to a block.

Like the other city buildings it carries no `room` marker (it is furnished here) and no `npc` marker (the trader is its one
resident), an `entrance` marker on its -Z edge and the front door within three rows of it; the baker hangs the door sign
`fn=implant_shop` there. A human and an `_alien` variant (the alien one keeps the city's crystal corners).

Kits: `city_grown_7` / `city_grid_7` (minTerrainGeneration 61) — the sixth city kits exactly as
tools/gen_city_restaurant_modules.py writes them, plus the implant shop as a random draw (min 0, max 1) with the weight below.
The sixth city kits get `maxTerrainGeneration` 60. Towns, villages and hamlets are untouched: only a city has an implant shop.

Earth: the district `earth_implant_shop_1` (role city_housing: the shop at the street, two town houses behind it) and the kit
`city_earth_5` (minTerrainGeneration 61) — `city_earth_4` as the restaurant tool writes it plus the implant shop district as a
random draw. The server composes a metropolis of a generation-61 world from it (GameServer.EarthCityKitFor).

Appends / replaces by key only. Deterministic: running it again rewrites the same entries.

Usage:
    uv run --no-project python tools/gen_city_implant_shop_modules.py
"""
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_city_buildings_modules as buildings
import gen_city_restaurant_modules as restaurants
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

GENERATION = 61
FAMILY = "settlement_city_implant_shop"
FUNCTION = "implant_shop"
KEEPER = "cyborg_trader"

# The shop's draw weight in the seventh city kits (one entry per style, at most one module per city). Measured with the real
# planner over 160 cities per kit (ImplantShopTests) for a share of about half of the cities.
WEIGHT = 2

# The shop district's draw weight in `city_earth_5` (at most one, not required).
EARTH_WEIGHT = 2

# The cushioned armchair (BlockShape.Armchair = 255); yaw 0 = its backrest toward +Z, so whoever sits looks at the street.
# A form above 63 keeps its two high bits at 30..31 of the signed 32-bit descriptor (ShapeCode.Pack).
ARMCHAIR = (((255 >> 6) << 30) | ((255 & 0x3F) << 2)) - (1 << 32)

# The robot eye on the raised front, row by row from the top: M the metal ring, C the cyan iris, W the white pupil.
EYE = (".MMM.", "MCCCM", "MCWCM", "MCCCM", ".MMM.")
EYE_BLOCKS = {"M": "metal_panel", "C": "strip_light_cyan", "W": "light_white"}


def front(m, z0, top, alien):
    """The street side: the door between display windows, a slab roof over the strip, the raised front with the robot eye,
    and a toothed parapet round the rest of the roof."""
    w = m.w
    buildings.doorway(m, 5, z0)
    buildings.glass(m, [(x, y, z0) for x in (1, 2, 3, 8, 9) for y in (1, 2, 3)])
    for x in range(w):
        m.block(x, top - 1, 0, "@roof", shape=SLAB)
    for x in (1, w - 2):
        m.block(x, 1, 0, "flower_pot", shape=POT)

    left = (w - len(EYE[0])) // 2
    for i, row in enumerate(EYE):
        y = top + len(EYE) - i
        for x in range(1, w - 1):
            column = x - left
            sign = row[column] if 0 <= column < len(row) else "."
            m.block(x, y, z0, EYE_BLOCKS.get(sign, "@roof" if i == 0 else "@wall"))
    z1 = m.l - 1
    for x in range(w):
        for z in range(z0, z1 + 1):
            if (x in (0, w - 1) or z == z1) and (x + z) % 2 == 0:
                m.block(x, top + 1, z, buildings.corner_of(alien))
    for y in (top + 1, top + 2):
        m.block(2, y, z1 - 2, "@accent", shape=POST)  # an aerial with a light on its tip
    m.block(2, top + 3, z1 - 2, "strip_light_cyan")


def shop(m, z0):
    """The counter left of the aisle with the trader behind it, glass cases and the armchair right of it."""
    for x in (1, 2, 3):
        m.block(x, 1, z0 + 3, "wood_planks_light", shape=TABLE)
    m.block(1, 2, z0 + 3, "table_lamp")
    m.marker(2, 1, z0 + 4, KEEPER)
    right = m.w - 2
    for z in (z0 + 1, z0 + 2):
        m.block(right, 1, z, "aluminium_block")
        m.block(right, 2, z, "glass")  # a glass case on a metal foot
    m.block(right, 1, z0 + 3, "floor_lamp")
    m.block(right, 1, z0 + 4, "cushion", shape=ARMCHAIR)
    m.block(1, 1, z0 + 1, "flower_pot", shape=POT)


def back_room(m, z0, z1, top):
    """The trader's room behind a partition whose doorway lines up with the front door: bed, table, lamp, crate, plant."""
    pz = z0 + 5
    for x in range(1, m.w - 1):
        for y in range(1, top):
            if x not in (5, 6) or y == top - 1:
                m.block(x, y, pz, "@wall")
    m.marker(5, 1, pz, "door_slide")
    buildings.bed(m, (m.w - 2, 1, z1 - 1), (m.w - 3, 1, z1 - 1))
    m.block(1, 1, z1 - 1, "wood_planks", shape=TABLE)
    m.block(1, 2, z1 - 1, "table_lamp")
    m.block(2, 1, z1 - 1, "wood_crate")
    m.block(3, 1, z1 - 1, "flower_pot", shape=POT)


def implant_shop(alien):
    """Eleven wide, nine deep behind a paved strip of one; one storey (floor 0, roof deck 5). The shop (z 2..5) in front, the
    back room (z 7..8) behind the partition (z 6)."""
    w, strip, depth, top = 11, 1, 9, 5
    z0, z1 = strip, strip + depth - 1
    m = Module(w, top + 6, strip + depth)
    buildings.path_strip(m, strip)
    buildings.deck(m, 0, w - 1, z0, z1, 0, "steel_floor")
    buildings.walls(m, 0, w - 1, z0, z1, 1, top - 1, alien, band=top - 1)
    buildings.deck(m, 0, w - 1, z0, z1, top, "@wall")
    front(m, z0, top, alien)
    buildings.glass(m, [(x, 2, z) for x in (0, w - 1) for z in (3, 4, 8)])
    shop(m, z0)
    back_room(m, z0, z1, top)
    for x, z in ((3, 3), (8, 3), (3, 7), (8, 7)):
        m.block(x, top, z, "strip_light_warm")

    m.marker(5, 1, z0, "door_slide")
    m.marker(5, 1, 0, "entrance")
    m.h = m.height_used()
    return m


def module_entries():
    out = []
    for suffix, alien in (("", False), ("_alien", True)):
        prefix = "Alien " if alien else ""
        m = implant_shop(alien)
        e = buildings.building_entry("city_implant_shop_1" + suffix, prefix + "City Implant Shop", FUNCTION, m, alien)
        e["kit"] = FAMILY
        e["minTerrainGeneration"] = GENERATION
        out.append(e)
    return out


def seventh_kits(all_kits, have):
    """The seventh city kits: the sixth ones as their own tool writes them, with the implant shop as one more draw."""
    out = []
    for kit in restaurants.sixth_kits(all_kits, have):
        layout = kit["key"].split("_")[1]
        kit = copy.deepcopy(kit)
        kit["key"] = f"city_{layout}_7"
        kit["name"] = f"City {'Grown' if layout == 'grown' else 'Grown Grid'} 7 (implant shop)"
        kit["minTerrainGeneration"] = GENERATION
        kit["entries"] += [entry("city_implant_shop_1", weight=WEIGHT), entry("city_implant_shop_1_alien", weight=WEIGHT)]
        out.append(kit)
    return out


def implant_shop_district():
    """The implant shop at the street with two town houses behind it, as the restaurant's district lays them."""
    m = earth.district()
    earth.paste_building(m, implant_shop(False), 11, 3, sign_fn=FUNCTION)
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


def earth_implant_shop_kit():
    """`city_earth_5`: `city_earth_4` plus the implant shop district as a random draw — named only by the server, for a
    metropolis of a world of terrain generation 61 or later; its own draw lane (`kitslots:city_earth_5:<seed>`)."""
    kit = restaurants.earth_restaurant_kit()
    kit["key"] = "city_earth_5"
    kit["name"] = "Earth City 5 (implant shop)"
    kit["minTerrainGeneration"] = GENERATION
    kit["entries"].append(earth.entry("earth_implant_shop_1", weight=EARTH_WEIGHT))
    return kit


def main():
    pool = _load(POOL)
    for m in module_entries():
        upsert(pool, m)
        print(f"{m['key']}: {m['width']}x{m['height']}x{m['length']}, {len(m['rows'])} rows, {len(m['cells'])} markers")
    d = earth.module_entry("earth_implant_shop_1", "Earth Implant Shop 1", "city_housing", implant_shop_district())
    # A free district draw of an older world's procedural city never takes it (CityGenerator: a module's
    # minTerrainGeneration gates the free draw); the kit city_earth_5 places it by key from generation 61.
    d = {k2: v for k, v in d.items() for k2, v in ([(k, v), ("minTerrainGeneration", GENERATION)] if k == "weight" else [(k, v)])}
    upsert(pool, d)
    print(f"{d['key']}: {d['width']}x{d['height']}x{d['length']}, {len(d['rows'])} rows, {len(d['cells'])} markers")
    dump_lf(POOL, pool)

    have = {t["key"] for t in pool}
    all_kits = _load(KITS)
    new = seventh_kits(all_kits, have)
    for kit in all_kits:
        # The sixth city kits end at generation 60: a world of the implant shop draws their successors.
        if kit.get("key") in ("city_grown_6", "city_grid_6"):
            kit["maxTerrainGeneration"] = GENERATION - 1
    for kit in new + [earth_implant_shop_kit()]:
        # A later tool may have ended this kit (tools/gen_town_life_modules.py: the seventh city kits at generation 62).
        ended = next((k.get("maxTerrainGeneration") for k in all_kits if k.get("key") == kit["key"]), None)
        if ended is not None:
            kit["maxTerrainGeneration"] = ended
        upsert(all_kits, kit)
        print(f"{kit['key']}: {kit['kind']} {kit['tier']}, {len(kit['entries'])} entries")
    dump_lf(KITS, all_kits)


if __name__ == "__main__":
    main()
