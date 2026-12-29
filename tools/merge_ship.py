# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Merge a ship-type export bundle (from the in-game ship editor) into the game data.

The editor writes a bundle to <persistentDataPath>/ship_exports/<key>/{ship.json, layout.json}. This
tool folds that bundle into the repo's data so the designed ship becomes a real, craftable ship that
the server stamps with its true shape:

  - data/ships.json              -> the ShipDefinition entry (with a "layout" reference + derived modules)
  - data/ship_layouts/<key>.json -> the voxel layout
  - data/locales/{en,de}.json    -> placeholder ship.<key>.name / .desc (only if missing)
  - data/ship_trims/<key>.json   -> removed: it belongs to the replaced layout, and the editor saves a shipped ship with
                                    its trim already in the cells (docs/developer/SHIP_TRIMS.md)

Plain stdlib JSON (no deps). The dev reviews the resulting diff and commits it.

Usage:
    python tools/merge_ship.py <path-to-export-bundle-dir>
"""
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
DATA = REPO / "data"

# Station palette ids -> ship module keys.
MODULE_FOR = {
    "cockpit": "cockpit", "reactor": "reactor", "life_support": "life_support",
    "workshop": "workshop", "medbay": "medbay", "quarters": "quarters", "cargo": "cargo_hold_basic",
}


def _load(p):
    return json.loads(Path(p).read_text(encoding="utf-8"))


def _dump(p, obj):
    Path(p).write_text(json.dumps(obj, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def _norm_cell(c):
    """Normalise one layout cell, carrying the optional per-voxel modifiers (dye/glow colour + packed
    shape+orientation) when present so authored tinted/shaped/oriented cells survive the merge."""
    cell = {"x": c["x"], "y": c["y"], "z": c["z"], "kind": c.get("kind", "block"), "id": c.get("id", "")}
    for fld in ("tint", "glow", "shape"):
        if c.get(fld):
            cell[fld] = c[fld]
    return cell


def main():
    if len(sys.argv) != 2:
        sys.exit("usage: python tools/merge_ship.py <export-bundle-dir>")

    bundle = Path(sys.argv[1])
    ship = _load(bundle / "ship.json")
    layout = _load(bundle / "layout.json")

    key = (ship.get("key") or "").strip()
    if not key:
        sys.exit("ship.json has no key.")
    if not layout.get("cells"):
        sys.exit("layout.json has no cells.")

    ships_path = DATA / "ships.json"
    ships = _load(ships_path)
    existing = next((s for s in ships if s.get("key") == key), None)

    entry = merged_entry(key, ship, layout, existing)

    # 1. ships.json — replace the existing entry in place (keeps the file order), else append.
    if existing is not None:
        ships[ships.index(existing)] = entry
    else:
        ships.append(entry)
    _dump(ships_path, ships)

    # 2. layout file (normalised to the ShipLayout schema).
    (DATA / "ship_layouts").mkdir(exist_ok=True)
    norm = {
        "width": layout.get("width", 0),
        "height": layout.get("height", 0),
        "length": layout.get("length", 0),
        "cells": [
            _norm_cell(c)
            for c in layout["cells"]
        ],
    }
    _dump(DATA / "ship_layouts" / f"{key}.json", norm)

    trim = DATA / "ship_trims" / f"{key}.json"
    if trim.exists():
        trim.unlink()
        print(f"Removed {trim.relative_to(REPO).as_posix()} (and its line in StreamingAssetsCache.cs must go): it was made for "
              "the replaced layout. For a plain hull, write a new one with tools/ships/gen_ship_trims.py.")

    # 3. locale placeholders (only if absent, so existing translations are kept).
    for loc in ("en", "de"):
        lp = DATA / "locales" / f"{loc}.json"
        d = _load(lp)
        d.setdefault(f"ship.{key}.name", ship.get("name") or key)
        d.setdefault(f"ship.{key}.desc", ship.get("description") or "A custom ship.")
        _dump(lp, d)

    print(f"Merged ship '{key}': {len(layout['cells'])} cells, modules={entry['startModules']}.")
    print("Re-run the server / rebuild the client to pick it up.")


def start_modules(ship, layout, existing):
    """The ship's start modules, in order: what the editor exported (a loaded built-in carries its
    definition's list, #1399), then whatever the existing entry already had, then the modules derived
    from the placed station tiles. Deriving alone dropped reactor / life support / weapons — they have no
    station tile — every time a shipped ship was re-merged."""
    modules = []

    def add(m):
        if m and m not in modules:
            modules.append(m)

    for m in ship.get("startModules") or []:
        add(m)
    for m in (existing or {}).get("startModules") or []:
        add(m)
    for c in layout.get("cells") or []:
        add(MODULE_FOR.get(c.get("id")))
    return modules


def merged_entry(key, ship, layout, existing):
    """The ships.json entry for a bundle. Starts from the existing entry (if any) so fields the editor does
    not know about survive a re-merge, then overwrites what the bundle defines."""
    entry = dict(existing or {})
    entry.update({
        "key": key,
        "nameKey": f"ship.{key}.name",
        "descriptionKey": f"ship.{key}.desc",
        "baseHull": ship.get("baseHull", 100),
        "baseShield": ship.get("baseShield", 0),
        "flightSpeed": ship.get("flightSpeed", 1.0),
        "handling": ship.get("handling", 1.0),
        "interiorWidth": layout.get("width", 5),
        "interiorLength": layout.get("length", 7),
        "height": layout.get("height", 4),
        "startModules": start_modules(ship, layout, existing),
        "layout": key,
    })
    if ship.get("requiredBlueprint"):
        entry["requiredBlueprint"] = ship["requiredBlueprint"]
    if ship.get("craftCost"):
        entry["craftCost"] = [
            {"item": c["item"], "count": c["count"]}
            for c in ship["craftCost"] if c.get("item") and c.get("count")
        ]
    return entry


if __name__ == "__main__":
    main()
