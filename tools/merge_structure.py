# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Merge a structure export bundle (from the in-game Station / Town editor) into the game data.

The editor writes a bundle to <persistentDataPath>/<kind>_exports/<key>/{structure.json, layout.json}
where <kind> is "station" or "settlement". This tool folds that bundle into a hand-made template pool:

  - data/station_templates.json     -> the pool the station placer can roll from
  - data/settlement_templates.json  -> the pool the settlement placer can roll from

The kit panel (#1877) writes <kind>_exports/<kit key>/kit.json; a bundle holding one is folded into
data/structure_kits.json (replaced in place by key, else appended). A directory may hold both.

A LANDMARK (#3492, town editor, "Use as: Landmark") is one file: landmark_exports/<key>/landmark.json, the compact
template (a palette plus run-length rows). It is written to data/landmarks/<key>.json — one file per landmark, the
editor's defaults stripped; `pinOnly` of a file that already exists is kept (the editor does not know the field).

A GIANT SHIP (#3616, town editor, "Use as: Giant ship") is one file too: giant_ship_exports/<key>/giant_ship.json, the
compact template with `giantShip: true`. It is written to data/giant_ships/<key>.json — one line per file, the editor's
defaults stripped; `pinOnly` of a file that already exists is kept, and so are its `ruinZones` and `minTerrainGeneration`
when the bundle has none (the editor has no rows for them; a ship it loaded carries them through).

A CIVILIZATION TEMPLATE (#3646, a civilization's site or prop opened in the town editor's landmark form) is one file too:
civilization_exports/<key>/civilization.json, the compact template with `kind: civilization`, its `civilization`,
`civPool` and (a prop) `propPool`. It is written to data/civilizations/<civilization>/<key>.json — one line per file,
`landmark` and the editor's defaults stripped; the seat (`seabed`), the air pockets (palette and cell kind `air`) and the
prop markers (`prop` with `pool=` / `template=`) are kept as they are. `pinOnly` of a file that already exists is kept, and
so are its `ruinZones`, `minTerrainGeneration` and `requires` when the bundle has none.

A GENERATOR ENTRY (#3518, #3523, either editor, "Use as: Generator entry") is a template without cells — a structure
source, its parameters, weight, pack and planet types: <kind>_exports/<key>/entry.json, or
landmark_exports/<key>/entry.json for a landmark entry. It goes to the pool the editor saved it for —
data/station_templates.json, data/settlement_templates.json (an underground entry with `underground: true`) or
data/landmarks/<key>.json — replaced in place by key, else appended (a pool draws its entries after everything else
anyway), the editor's defaults stripped.

Each pool entry is { "key", "name", "tier", "cells": [ { x, y, z, kind, id }, ... ],
"width", "height", "length" }. World-gen reads the matching pool and, when non-empty, may pick a
hand-made template instead of the procedural generator (integration tracked in the plan).

THE PLAIN PLAN (#4820). The data keeps a building without the look new worlds lay over it. A bundle that wears the look of a
shipped building is recognised (tools/structure_plan.py, needs the .NET SDK) and merged plain; one that is nothing but a shipped
building with its look, or that holds only a part of it, is reported and not merged.

THE HAND LIST. A template may have one in data/structure_trims/<key>.json (cells formed by hand, boxes the look leaves alone). It
stays when every listed cell still holds its block; else the cells that do not fit are printed and nothing is written, until
`--list clean` (take them out of the list) or `--list keep` (leave the list as it is) says what to do.

Plain stdlib JSON (no deps). The dev reviews the resulting diff and commits it.

Usage:
    python tools/merge_structure.py <path-to-export-bundle-dir> [--data <data-dir>] [--as-is] [--list keep|clean]

`--data` merges into another data folder (a copy, for a dry run) instead of the repository's data/.
"""
import argparse
import json
import sys
import tempfile
from pathlib import Path

import structure_plan

REPO = Path(__file__).resolve().parents[1]
DATA = REPO / "data"

POOL_FOR = {
    "station": DATA / "station_templates.json",
    "settlement": DATA / "settlement_templates.json",
}


def _use_data(data_dir):
    """Points every pool and folder at another data folder (`--data`, e.g. a copy for a dry run)."""
    global DATA, POOL_FOR, LANDMARK_DIR, GIANT_SHIP_DIR, CIVILIZATION_DIR, KIT_PATH
    DATA = Path(data_dir).resolve()
    POOL_FOR = {"station": DATA / "station_templates.json", "settlement": DATA / "settlement_templates.json"}
    LANDMARK_DIR = DATA / "landmarks"
    GIANT_SHIP_DIR = DATA / "giant_ships"
    CIVILIZATION_DIR = DATA / "civilizations"
    KIT_PATH = DATA / "structure_kits.json"


def _where(path):
    """A path for the summary line: repository-relative when it lies in the repository."""
    try:
        return path.relative_to(REPO)
    except ValueError:
        return path


def _load(p):
    return json.loads(Path(p).read_text(encoding="utf-8"))


def _dump(p, obj):
    Path(p).write_text(json.dumps(obj, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description="Merge an editor export bundle into the game data.")
    parser.add_argument("bundle", help="the export bundle directory")
    parser.add_argument("--data", help="the data folder to merge into (default: the repository's data/)")
    parser.add_argument("--as-is", action="store_true",
                        help="merge the cells as they are, without looking for the look of new worlds in them")
    parser.add_argument("--list", choices=("keep", "clean"), dest="trim",
                        help="when the hand list in structure_trims/ no longer fits: keep it all the same, or clean out what does not fit")
    args = parser.parse_args()
    if args.data:
        _use_data(args.data)

    bundle = Path(args.bundle)
    files = {name: _load(bundle / name) for name in BUNDLE_FILES if (bundle / name).exists()}
    if not files or ("structure.json" in files and "layout.json" not in files):
        sys.exit(f"no structure.json with layout.json, kit.json, landmark.json, giant_ship.json, civilization.json or entry.json in {bundle}")

    # Everything that can refuse the bundle comes before the first write.
    if not args.as_is:
        take_out_look(bundle, files)
    lists = [change for change in (list_change(name, files, args.trim) for name in files) if change]

    for name, merge in (("landmark.json", merge_landmark), ("giant_ship.json", merge_giant_ship), ("civilization.json", merge_civilization),
                        ("kit.json", merge_kit), ("entry.json", merge_generator_entry)):
        if name in files:
            merge(files[name])
    if "structure.json" in files:
        merge_template(files["structure.json"], files["layout.json"])
    for path, trim in lists:
        if trim is None:
            path.unlink()
            print(f"removed the hand list {_where(path)}")
        else:
            structure_plan.dump_trim(path, trim)
            print(f"wrote the hand list {_where(path)}")


BUNDLE_FILES = ("landmark.json", "giant_ship.json", "civilization.json", "kit.json", "entry.json", "structure.json", "layout.json")


def take_out_look(bundle, files):
    """The data keeps the plain plan (#4820). A building that wears the look of new worlds is brought back to it in `files` (the
    bundle on disk stays as it is); one that is only a shipped building with its look, or that cannot be judged, stops the merge."""
    body = next((name for name in ("layout.json", "landmark.json", "civilization.json") if name in files), None)
    if body is None:
        return
    based_on = (files.get("structure.json") or {}).get("basedOn") or ""
    with tempfile.TemporaryDirectory() as folder:
        plain = Path(folder) / "plain.json"
        look = structure_plan.look_in(bundle, files[body], DATA, based_on, plain)
        if look["state"] == "none":
            return
        note = f"{bundle.name} {structure_plan.look_note(look, bundle)}"
        if look["state"] != "worn":
            sys.exit(note + "\nnothing was merged; --as-is merges the cells as they are")
        if look.get("identicalTo"):
            sys.exit(f"{bundle.name} is the shipped '{look['identicalTo']}' with the look of new worlds in it: there is nothing to merge")
        files[body] = _load(plain)
        print(note)


def shipped_template(name, key, civilization=""):
    """The template of `key` the merge of a bundle file will replace; None when it is new."""
    if name in ("landmark.json", "civilization.json"):
        path = LANDMARK_DIR / f"{key}.json" if name == "landmark.json" else CIVILIZATION_DIR / civilization / f"{key}.json"
        return _load(path) if path.exists() else None
    pool = POOL_FOR.get(civilization)
    return next((t for t in _load(pool) if t.get("key") == key), None) if pool and pool.exists() else None


def list_change(name, files, answer):
    """Holds the hand list of the template a bundle file replaces against the new one. A list that still fits stays (None); one that
    does not stops the merge, unless `answer` says to `keep` it or to `clean` it: then (path, the new list or None = remove)."""
    if name not in ("landmark.json", "civilization.json", "structure.json", "entry.json"):
        return None
    meta = files[name]
    key = meta.get("key") or ""
    path = structure_plan.trim_path(DATA, key)
    based_on = meta.get("basedOn") or ""
    if not path.exists():
        if based_on and based_on != key and structure_plan.trim_path(DATA, based_on).exists():
            print(f"note: '{based_on}', which '{key}' started from, has a hand list; '{key}' starts without one")
        return None
    entry_landmark = name == "entry.json" and entry_pool(meta) == "landmark"
    group = entry_pool(meta) if name == "entry.json" else (meta.get("civilization") or meta.get("kind") or "").strip()
    old = shipped_template("landmark.json" if entry_landmark else name, key, group)
    new = files["layout.json"] if name == "structure.json" else meta if name != "entry.json" else {}
    trim = _load(path)
    cells, boxes, notes = structure_plan.misfits(trim, old, new)
    for note in notes:
        print(f"note on {_where(path)}: {note}")
    if name != "entry.json" and not cells and not boxes:
        print(f"kept the hand list {_where(path)} ({len(trim.get('cells') or [])} cells, all fit)")
        return None
    print(f"{_where(path)} no longer fits:" if name != "entry.json" else f"{_where(path)}: a generator entry has no cells for a list")
    for cell, now in cells:
        print(f"  {cell.get('x', 0)},{cell.get('y', 0)},{cell.get('z', 0)}: expects {cell.get('expect') or 'the old block'}, there is {now}")
    for box in boxes:
        print(f"  box {box}: reaches past the building")
    if answer is None:
        sys.exit("nothing was merged; correct the list, or merge with --list clean (takes these out) or --list keep (leaves the list as it is)")
    if answer == "keep":
        return None
    return path, None if name == "entry.json" else structure_plan.without(trim, cells, boxes)


def merge_template(meta, layout):
    kind = meta.get("kind")
    if kind not in POOL_FOR:
        sys.exit(f"unknown structure kind '{kind}' (expected station or settlement)")

    pool_path = POOL_FOR[kind]
    pool = _load(pool_path) if pool_path.exists() else []

    existing = next((e for e in pool if e.get("key") == meta["key"]), None)
    entry = merged_entry(meta, layout, existing)

    # Replace the existing entry in place (keeps the pool order), else append.
    if existing is not None:
        pool[pool.index(existing)] = entry
    else:
        pool.append(entry)

    _dump(pool_path, pool)
    print(f"merged '{entry['key']}' ({len(entry['cells'])} cells) into {_where(pool_path)}")
    print("review the diff and commit.")

def merged_entry(meta, layout, existing):
    """The pool entry for a bundle. Starts from the existing entry (if any) so `legacyPool` (pinned replays,
    #1115 — never drop it) and any field the editor does not know about survive a re-merge; `planetTypes`
    comes from the bundle when the editor wrote it, else stays as it was (#1399)."""
    entry = dict(existing or {})
    entry.update({
        "key": meta["key"],
        "name": meta.get("name", meta["key"]),
        "tier": meta.get("tier", "medium"),
        "pack": meta.get("pack", "default") or "default",
        "weight": int(meta.get("weight", 1) or 1),
        "width": layout.get("width", 0),
        "height": layout.get("height", 0),
        "length": layout.get("length", 0),
        "cells": [_clean_cell(c) for c in layout.get("cells", [])],
    })
    for field in ("palette", "rows"):
        entry.pop(field, None)  # the cells above are all of it; a compact entry would keep its old building under them
    if "planetTypes" in meta:
        if meta["planetTypes"]:
            entry["planetTypes"] = list(meta["planetTypes"])
        else:
            entry.pop("planetTypes", None)  # the editor cleared the restriction on purpose
    # #1826: whole structure ("" / absent) or a building module with a role (house, market, city_housing …).
    if "role" in meta:
        if meta["role"]:
            entry["role"] = meta["role"]
        else:
            entry.pop("role", None)  # saved as a whole structure again
    # #1877: a kit module names its kit and its function; a whole structure carries neither.
    # #3333: `underground` (a whole settlement only the underground stamper seats) is kept when true, stripped when false;
    # a bundle from an editor that predates the flag leaves the pool's value alone.
    for field in ("kit", "function", "style", "underground"):
        if field in meta:
            if meta[field]:
                entry[field] = meta[field]
            else:
                entry.pop(field, None)
    # The school club's landmarks (terrain generation 39): `protection` (auto | protected | open) of a whole template — `auto`
    # (the default) is stripped; a bundle from an editor that predates the field leaves the pool's value alone.
    if "protection" in meta:
        _set_protection(entry, meta["protection"])
    return entry


def _set_protection(entry, value):
    """Writes a template's `protection` word into a data entry: `auto` / empty (the default, the rule of its kind) removes
    the field, `protected` / `open` set it."""
    if value and value != "auto":
        entry["protection"] = value
    else:
        entry.pop("protection", None)


def _clean_zone(zone):
    """A ruin zone as the data file keeps it: its corners always, the profile and strength only when set."""
    z = {k: int(zone.get(k, 0) or 0) for k in ("x0", "y0", "z0", "x1", "y1", "z1")}
    if zone.get("profile"):
        z["profile"] = zone["profile"]
    if zone.get("strength"):
        z["strength"] = zone["strength"]
    return z


def _clean_cell(cell):
    """A cell as the pool stores it: the editor writes every field, the pool keeps an empty port out (#1877)."""
    c = dict(cell)
    if not c.get("port"):
        c.pop("port", None)
    return c


LANDMARK_DIR = DATA / "landmarks"
LANDMARK_KEEP = ("key", "name", "landmark", "width", "height", "length", "palette", "rows", "cells")


def landmark_entry(landmark, existing):
    """The data-file shape of a landmark the editor saved: every field the editor left at its default is dropped (an
    empty ruin profile, weight 1, pack `default`, no conditions …), the cells and palette entries likewise; `pinOnly`
    — a field the editor does not write — survives from the file that is already there."""
    entry = {}
    for field, value in landmark.items():
        if field in LANDMARK_KEEP or value not in (None, "", 0, 0.0, False, []):
            entry[field] = value
    if entry.get("pack") == "default":
        entry.pop("pack")
    if entry.get("weight") == 1:
        entry.pop("weight")
    entry.pop("kind", None)  # the folder says it is a landmark
    entry["landmark"] = True
    entry["palette"] = [{k: v for k, v in p.items() if k in ("kind", "id") or v not in (None, "", 0, False)}
                        for p in landmark.get("palette", [])]
    entry["cells"] = [{k: v for k, v in c.items() if k in ("x", "y", "z", "kind", "id") or v not in (None, "", 0, False)}
                      for c in landmark.get("cells", [])]
    # Generation 39: `ruinZones` (boxes with their own profile and strength), `seat` (`span`) and `protection` — the
    # defaults (no zones, the guaranteed search, `auto`) are stripped by the loop above or here.
    if entry.get("ruinZones"):
        entry["ruinZones"] = [_clean_zone(z) for z in entry["ruinZones"]]
    _set_protection(entry, entry.get("protection"))
    if existing and existing.get("pinOnly"):
        entry["pinOnly"] = True
    # `minTerrainGeneration` (39 on the school club's landmarks: older worlds never roll them) is not an editor field either.
    if existing and existing.get("minTerrainGeneration") and "minTerrainGeneration" not in landmark:
        entry["minTerrainGeneration"] = existing["minTerrainGeneration"]
    return entry


def merge_landmark(landmark):
    if not landmark.get("key"):
        sys.exit("landmark.json has no key")
    LANDMARK_DIR.mkdir(parents=True, exist_ok=True)
    path = LANDMARK_DIR / f"{landmark['key']}.json"
    entry = landmark_entry(landmark, _load(path) if path.exists() else None)
    _dump_landmark(path, entry)
    print(f"merged landmark '{entry['key']}' ({len(entry['rows'])} rows, {len(entry['cells'])} cells with settings) "
          f"into {_where(path)}")


GIANT_SHIP_DIR = DATA / "giant_ships"
GIANT_SHIP_KEEP = ("key", "name", "giantShip", "width", "height", "length", "palette", "rows", "cells")


def giant_ship_entry(ship, existing):
    """The data-file shape of a giant ship the editor saved (#3616): `key`, `name`, `giantShip: true` first, then every
    field the editor set — weight 1, pack `default`, no planet types, no style, strength 0 and the like are dropped, `kind`
    too (the folder says it is a giant ship); palette entries and cells lose their default fields. `pinOnly` — a field the
    editor does not write — survives from the file that is already there, and so do its ruin zones and its minimum terrain
    generation when the bundle has none."""
    entry = {"key": ship["key"], "name": ship.get("name") or ship["key"], "giantShip": True}
    for field, value in ship.items():
        if field in entry or field == "kind":
            continue
        if field in GIANT_SHIP_KEEP or value not in (None, "", 0, 0.0, False, []):
            entry[field] = value
    if entry.get("pack") == "default":
        entry.pop("pack")
    if entry.get("weight") == 1:
        entry.pop("weight")
    entry["palette"] = [{k: v for k, v in p.items() if k in ("kind", "id") or v not in (None, "", 0, False)}
                        for p in ship.get("palette", [])]
    entry["cells"] = [{k: v for k, v in c.items() if k in ("x", "y", "z", "kind", "id") or v not in (None, "", 0, False)}
                      for c in ship.get("cells", [])]
    if entry.get("ruinZones"):
        entry["ruinZones"] = [_clean_zone(z) for z in entry["ruinZones"]]
    if existing:
        if existing.get("pinOnly"):
            entry["pinOnly"] = True
        for field in ("ruinZones", "minTerrainGeneration"):
            if existing.get(field) and not entry.get(field):
                entry[field] = existing[field]
    return entry


def merge_giant_ship(ship):
    if not ship.get("key"):
        sys.exit("giant_ship.json has no key")
    GIANT_SHIP_DIR.mkdir(parents=True, exist_ok=True)
    path = GIANT_SHIP_DIR / f"{ship['key']}.json"
    entry = giant_ship_entry(ship, _load(path) if path.exists() else None)
    _dump_landmark(path, entry)
    print(f"merged giant ship '{entry['key']}' ({len(entry['rows'])} rows, {len(entry['cells'])} cells with settings) "
          f"into {_where(path)}")


CIVILIZATION_DIR = DATA / "civilizations"
CIVILIZATION_KEEP = ("width", "height", "length", "palette", "rows", "cells")


def civilization_entry(template, existing):
    """The data-file shape of a civilization template the editor saved (#3646): `key`, `name`, `kind: civilization`,
    `civilization`, `civPool` (and a prop's `propPool`) first, then every field the editor set — pack `default`, no planet
    types or conditions, strength 0 and the like are dropped, `landmark` too (the folder says what it is); `weight`, the seat
    and the protection word stay as written (`auto` is dropped). Palette entries and cells lose their default fields; an air
    pocket keeps its kind `air`, a prop marker its settings. `pinOnly` — a field the editor does not write — survives from
    the file that is already there, and so do its ruin zones, minimum terrain generation and conditions when the bundle has
    none."""
    entry = {"key": template["key"], "name": template.get("name") or template["key"], "kind": "civilization",
             "civilization": template["civilization"], "civPool": template.get("civPool", "")}
    if template.get("propPool"):
        entry["propPool"] = template["propPool"]
    for field, value in template.items():
        if field in entry or field in ("kind", "landmark", "propPool", "protected"):
            continue
        if field in CIVILIZATION_KEEP or value not in (None, "", 0, 0.0, False, []):
            entry[field] = value
    if template.get("protected"):
        entry["protected"] = True  # the legacy flag, only when set (worlds below terrain generation 39 read it)
    if entry.get("pack") == "default":
        entry.pop("pack")
    entry["palette"] = [{k: v for k, v in p.items() if k in ("kind", "id") or v not in (None, "", 0, False)}
                        for p in template.get("palette", [])]
    entry["cells"] = [{k: v for k, v in c.items() if k in ("x", "y", "z", "kind", "id") or v not in (None, "", 0, False)}
                      for c in template.get("cells", [])]
    if entry.get("ruinZones"):
        entry["ruinZones"] = [_clean_zone(z) for z in entry["ruinZones"]]
    _set_protection(entry, entry.get("protection"))
    if existing:
        if existing.get("pinOnly"):
            entry["pinOnly"] = True
        for field in ("ruinZones", "minTerrainGeneration", "requires"):
            if existing.get(field) and not entry.get(field):
                entry[field] = existing[field]
    return entry


def merge_civilization(template):
    if not template.get("key"):
        sys.exit("civilization.json has no key")
    civ = (template.get("civilization") or "").strip()
    if not civ:
        sys.exit(f"civilization.json '{template['key']}' names no civilization")
    if not (CIVILIZATION_DIR / f"{civ}.json").exists():
        sys.exit(f"civilization.json '{template['key']}' names the civilization '{civ}', but there is no "
                 f"{_where(CIVILIZATION_DIR / (civ + '.json'))} (the loader reads a civilization's folder only with its file)")
    template = dict(template, civilization=civ)
    folder = CIVILIZATION_DIR / civ
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / f"{template['key']}.json"
    entry = civilization_entry(template, _load(path) if path.exists() else None)
    _dump_landmark(path, entry)
    print(f"merged civilization template '{entry['key']}' of '{civ}' ({len(entry.get('rows', []))} rows, "
          f"{len(entry['cells'])} cells with settings) into {_where(path)}")


def _dump_landmark(path, entry):
    with path.open("w", encoding="utf-8", newline="\n") as f:  # one line per file, LF: the rows are the bulk
        json.dump(entry, f, ensure_ascii=False, separators=(",", ":"))
        f.write("\n")


# What a generator entry never carries: its source builds it (no cells, rows or palette) and it is a whole structure (no
# module role, kit or function). A re-merge over an authored template of the same key drops them (#3518).
ENTRY_SHAPE_FIELDS = ("cells", "rows", "palette", "width", "height", "length", "groundRow", "role", "kit", "function",
                      "style")


def entry_pool(entry):
    """The pool a generator entry belongs to: `landmark` (a landmark entry), `station` or `settlement` (which also holds
    the underground entries, flagged)."""
    if entry.get("landmark") or entry.get("kind") == "landmark":
        return "landmark"
    return "station" if entry.get("kind") == "station" else "settlement"


def generator_entry(entry, existing):
    """The data-file shape of a generator entry the editor saved (#3518, #3523; EntryJson in StructureEditor.Entry.cs).

    The editor writes every field; the file keeps the ones set — no `pack: default`, no `weight: 1`, no empty planet
    types or parameters, `underground` only on an underground entry of the settlement pool. A landmark entry carries no
    tier and no kind (its folder says what it is) and `landmark: true`, like a landmark file. A field of the existing
    entry the editor does not write at all (`pinOnly`, a landmark's `requires` …) survives a re-merge — except the cells
    and module fields an entry must not have (the loader would drop the entry).
    """
    pool = entry_pool(entry)
    data = {"key": entry["key"], "name": entry.get("name") or entry["key"]}
    if pool != "landmark":
        data["tier"] = entry.get("tier") or "medium"
        data["kind"] = pool
    pack = entry.get("pack") or "default"
    if pack != "default":
        data["pack"] = pack
    weight = max(1, int(entry.get("weight", 1) or 1))
    if weight != 1:
        data["weight"] = weight
    if entry.get("planetTypes"):
        data["planetTypes"] = list(entry["planetTypes"])
    if pool == "settlement" and entry.get("underground"):
        data["underground"] = True
    if pool == "landmark":
        data["landmark"] = True
    data["source"] = entry["source"].strip()
    if entry.get("sourceParams"):
        data["sourceParams"] = entry["sourceParams"]
    # Generation 39: an entry's `protection` (any pool), a landmark entry's `seat` and ruin zones — written when set.
    _set_protection(data, entry.get("protection"))
    if pool == "landmark" and entry.get("seat"):
        data["seat"] = entry["seat"]
    if pool == "landmark" and entry.get("ruinZones"):
        data["ruinZones"] = [_clean_zone(z) for z in entry["ruinZones"]]
    for field, value in (existing or {}).items():
        if field not in entry and field not in data and field not in ENTRY_SHAPE_FIELDS:
            data[field] = value
    return data


def merge_generator_entry(entry):
    if not entry.get("key"):
        sys.exit("entry.json has no key")
    if not (entry.get("source") or "").strip():
        sys.exit(f"entry.json '{entry['key']}' names no source")

    pool = entry_pool(entry)
    if pool == "landmark":
        LANDMARK_DIR.mkdir(parents=True, exist_ok=True)
        path = LANDMARK_DIR / f"{entry['key']}.json"
        data = generator_entry(entry, _load(path) if path.exists() else None)
        _dump_landmark(path, data)
    else:
        path = POOL_FOR[pool]
        templates = _load(path) if path.exists() else []
        index = next((i for i, t in enumerate(templates) if t.get("key") == entry["key"]), None)
        data = generator_entry(entry, templates[index] if index is not None else None)
        if index is None:
            templates.append(data)
        else:
            templates[index] = data
        _dump(path, templates)
    where = "underground " if data.get("underground") else ""
    print(f"merged {where}generator entry '{data['key']}' (source '{data['source']}') into {_where(path)}")


KIT_PATH = DATA / "structure_kits.json"
KIT_ENTRY_DEFAULTS = {"min": 0, "max": 0, "required": False, "weight": 1, "rotate": True}


def kit_entry(kit):
    """The data-file shape of a kit the editor saved: the editor writes every field, the file keeps the ones set."""
    entry = {
        "key": kit["key"],
        "name": kit.get("name") or kit["key"],
        "kind": kit.get("kind") or "station",
        "tier": kit.get("tier") or "medium",
        "pack": kit.get("pack") or "default",
        "weight": int(kit.get("weight", 1) or 1),
    }
    for field, value in kit.items():
        if field in entry or field == "entries":
            continue
        if value in (None, "", 0, False, []):
            continue
        entry[field] = value
    entries = []
    for e in kit.get("entries", []):
        if not e.get("module"):
            continue
        row = {"module": e["module"]}
        for field, default in KIT_ENTRY_DEFAULTS.items():
            value = e.get(field, default)
            if field in ("min", "max", "weight") or value != default:
                row[field] = value
        entries.append(row)
    entry["entries"] = entries
    return entry


def merged_kit_entry(kit, existing):
    """The kit entry for a re-merge: the bundle's fields (defaults stripped, so `underground: false` removes the flag,
    #3333), plus every field of the existing entry the bundle does not carry at all — a field the editor does not write
    (`pinOnly`, or `underground` from an editor that predates it) survives, like `merged_entry` does for templates."""
    entry = kit_entry(kit)
    for field, value in (existing or {}).items():
        if field not in kit and field not in entry:
            entry[field] = value
    return entry


def merge_kit(kit):
    if not kit.get("key"):
        sys.exit("kit.json has no key")
    kits = _load(KIT_PATH) if KIT_PATH.exists() else []
    index = next((i for i, k in enumerate(kits) if k.get("key") == kit["key"]), None)
    entry = merged_kit_entry(kit, kits[index] if index is not None else None)
    if index is None:
        kits.append(entry)
    else:
        kits[index] = entry
    _dump(KIT_PATH, kits)
    print(f"merged kit '{entry['key']}' ({len(entry['entries'])} entries) into {_where(KIT_PATH)}")


if __name__ == "__main__":
    main()
