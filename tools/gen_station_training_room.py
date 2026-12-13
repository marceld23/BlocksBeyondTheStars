# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the station training room (#4376, docs/developer/LIVELY_PLACES.md §8) and the station kits that have one into
data/station_templates.json and data/structure_kits.json.

The room (`st_<tier>_training`, medium stations and up) is a passage like every purpose room: two door ports, the cross of
walkways behind them free (two cells wide each way). Training Guardians stand on its `training` markers — two in a medium
station, three in a bigger one —, a target hangs on the wall behind each of them, and crates give the player cover. No
`room` marker: the furnisher would put a table in the line of fire.

Each purpose kit (`station_<tier>_<purpose>_1`, tools/gen_station_purpose_modules.py) gets a twin with the room,
`station_<tier>_<purpose>_2`: the same entries plus the training room, at half the first kit's weight — so about every third
station composed from now on trains. The twins carry `minTerrainGeneration` 55: a station of an older world never draws one,
and a station that was composed already keeps its pinned rooms.

Deterministic: running it again rewrites the same entries (matched by key), everything else stays. Run it after
gen_station_purpose_modules.py, whose kits it copies.

Usage:
    python tools/gen_station_training_room.py
"""
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from gen_station_modules import CRATE, DECK, KITS, SLAB, STATIONS, entry, prefix, upsert
from gen_station_purpose_modules import (
    FREIGHT,
    PANEL,
    PURPOSE_NAMES,
    PURPOSES,
    WARM,
    compact,
    dump_lf,
    room,
)
from merge_structure import _load

TRAINING_GENERATION = 55  # WorldDescription.TrainingRoomGeneration
TIERS = ("medium", "large", "huge", "colossal")  # a small station has no room to spare
BULLSEYE = "light_red"


def target(m, x, z):
    """A target on the wall: a plate three wide and three high with a red light in the middle."""
    for dx in (-1, 0, 1):
        for y in (1, 2, 3):
            m.block(x + dx, y, z, BULLSEYE if dx == 0 and y == 2 else PANEL)


def training(tier):
    m = room(tier, "training", "Training Room", "room", ("x+", "x-"))
    w, l, cx, cz = m.w, m.l, m.cx, m.cz
    # The robots: one in each corner on the +X side, from the bigger stations on a third one across the room.
    posts = [(cx + 2, cz + 2, l - 1), (cx + 2, cz - 3, 0)]
    if w >= 11:
        posts.append((cx - 3, cz + 2, l - 1))
    for x, z, wall in posts:
        m.marker(x, 1, z, "training")
        target(m, x, wall)
    # Cover: a barrier on the near side with crates in its corner, a low one in front of it.
    m.put(1, 1, 1, CRATE)
    m.put(1, 2, 1, CRATE)
    m.put(1, 1, 2, FREIGHT)
    m.put(cx - 2, 1, 1, DECK, SLAB)
    if w < 11:
        m.put(1, 1, l - 2, CRATE)
        m.put(1, 2, l - 2, FREIGHT)
        m.put(1, 1, l - 3, DECK, SLAB)
    m.block(2, m.h - 1, cz, WARM)
    m.block(w - 3, m.h - 1, cz, WARM)
    return m


def module_entry(m):
    palette, rows, listed = compact(m)
    return {
        "key": m.key, "name": m.name, "tier": m.tier, "kind": "station", "pack": "default", "weight": 1,
        "kit": f"station_{m.tier}_{PURPOSES[0]}_2", "function": m.function,
        "width": m.w, "height": m.h, "length": m.l, "palette": palette, "rows": rows, "cells": listed,
    }


def training_kit(first, tier, purpose):
    k = copy.deepcopy(first)
    k["key"] = f"station_{tier}_{purpose}_2"
    k["name"] = f"{PURPOSE_NAMES[purpose]} Station ({tier}) 2"
    k["weight"] = 1
    k["minTerrainGeneration"] = TRAINING_GENERATION
    k["entries"].append(entry(f"{prefix(tier)}_training", required=True, maximum=1, weight=3))
    k["modulesMin"] += 1
    k["modulesMax"] += 1
    return k


def main():
    pool = _load(STATIONS)
    for tier in TIERS:
        e = module_entry(training(tier))
        upsert(pool, e)
        print(f"{e['key']}: {e['width']}x{e['height']}x{e['length']}, {len(e['rows'])} rows, {len(e['cells'])} listed cells")
    dump_lf(STATIONS, pool)

    kits = _load(KITS)
    for tier in TIERS:
        for purpose in PURPOSES:
            first = next(k for k in kits if k.get("key") == f"station_{tier}_{purpose}_1")
            k = training_kit(first, tier, purpose)
            upsert(kits, k)
            print(f"{k['key']}: {len(k['entries'])} entries, {k['modulesMin']}..{k['modulesMax']} modules")
    dump_lf(KITS, kits)


if __name__ == "__main__":
    main()
