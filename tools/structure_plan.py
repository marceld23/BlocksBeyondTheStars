# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""The plain plan of a building, for the tools that adopt one (#4820; used by pull_submissions.py and merge_structure.py).

A structure template holds the plain plan, and new worlds lay the look of refined structures (cut edges, slopes, sills, small
parts) over it when they build. Two things follow for a building that comes out of an editor:

* **Its cells must be the plan.** Somebody may send a copy of the finished building, with the look in it; merged as it is, the
  look would be laid on itself. `look_in` asks the game's own code (`BlocksBeyondTheStars.Tools plain-structure`), which knows
  the look of every shipped template cell by cell, and can write the plain building back.
* **A hand list must still fit.** `data/structure_trims/<key>.json` names cells of the template by place. `misfits` tells which of
  them no longer hold the block they were written for.

Tests: uv run --no-project python tools/test_structure_plan.py
"""
import json
import subprocess
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
FREE = "air"  # what a list's `expect` says for a cell that must be free
DOORS = ("door_slide", "door_hinge", "door_energy")
CHECK = "dotnet run --project src/BlocksBeyondTheStars.Tools -c Release -- plain-structure"


def cells_of(template):
    """Every cell of a template or layout as a dict: the compact rows opened, one block per place (the world keeps the last one
    listed), a door listed as a block as the marker the editor makes of it."""
    cells = {}

    def put(cell):
        if (cell.get("kind") or "block") == "block" and cell.get("id") in DOORS:
            cell = dict(cell, kind="marker")
        cells[(cell.get("x", 0), cell.get("y", 0), cell.get("z", 0), cell.get("kind") == "marker")] = cell

    palette = template.get("palette") or []
    for row in template.get("rows") or []:
        head, _, body = row.partition(":")
        y, z = (int(v) for v in head.split(","))
        for run in body.split():
            x, count, entry = (int(v) for v in run.split("."))
            for i in range(count):
                put(dict(palette[entry], x=x + i, y=y, z=z))
    for cell in template.get("cells") or []:
        if isinstance(cell, dict):
            put(cell)
    return list(cells.values())


# ---------------------------------------------------------------- the look in a building


def run_check(bundle, data, based_on, out):
    """Runs the game's check; its JSON line as a dict. Raises OSError or ValueError when it cannot be run."""
    command = CHECK.split() + [str(bundle), "--data", str(data)]
    command += ["--based-on", based_on] if based_on else []
    command += ["--out", str(out)] if out else []
    done = subprocess.run(command, check=False, cwd=REPO, capture_output=True, text=True, encoding="utf-8", errors="replace")
    lines = [line for line in done.stdout.splitlines() if line.startswith("{")]
    if done.returncode or not lines:
        said = (done.stderr or done.stdout).strip().splitlines()
        raise ValueError(said[-1].strip() if said else f"exit code {done.returncode}")
    return json.loads(lines[-1])


def look_in(bundle, template, data=None, based_on="", out=None):
    """Whether the building in an export bundle wears the look of a shipped one. `state`: `none`, `worn` (the plain building is
    in `out`), `unclear` (a part of the look) or `unchecked` (the game's code could not be asked; `why`). A building without a
    single shaped block needs no check: every look has some."""
    if not any(c.get("shape") for c in cells_of(template) if (c.get("kind") or "block") == "block"):
        return {"state": "none"}
    data = Path(data) if data and (Path(data) / "blocks.json").exists() else REPO / "data"
    try:
        return run_check(Path(bundle).resolve(), data, based_on, Path(out).resolve() if out else None)
    except (OSError, ValueError) as error:
        return {"state": "unchecked", "why": str(error)}


def look_note(look, bundle):
    """What `look_in` found, as one line for the person at the tool; "" when there is nothing to say."""
    counts = f"{look.get('found')} of its {look.get('lookCells')} look cells"
    if look["state"] == "worn":
        own = look.get("ownChanges") or 0
        return (f"wears the look of new worlds over the shipped '{look['template']}' ({counts}); taken out again, "
                + (f"{own} change(s) of the author's own kept" if own else "nothing else is changed"))
    if look["state"] == "unclear":
        return (f"holds a part of the look of new worlds over the shipped '{look['template']}' ({counts}); left as it is: compare "
                "the two in the editor and remove by hand what is not the author's")
    if look["state"] == "unchecked":
        return f"has shaped blocks and could not be checked for the look of new worlds ({look.get('why')}); run: {CHECK} \"{bundle}\""
    return ""


# ---------------------------------------------------------------- the hand list


def trim_path(data, key):
    return Path(data) / "structure_trims" / f"{key}.json"


def _blocks(template):
    """{place: (block key, form)} of a template; everything else is free."""
    return {(c.get("x", 0), c.get("y", 0), c.get("z", 0)): (c.get("id") or "", c.get("shape") or 0)
            for c in cells_of(template or {}) if (c.get("kind") or "block") == "block"}


def _inside(place, size):
    return all(0 <= v < s for v, s in zip(place, size))


def _fits(expect, now, was):
    """`expect` empty = any block; without the old template that is all there is to go by."""
    return now in (expect, was) or (not expect and was is None and now != FREE)


def misfits(trim, old, new):
    """Holds a hand list against the template it will lie on. Returns (cells, boxes, notes): the listed cells that no longer hold
    the block they were written for, each with what stands there now, the boxes outside the new template, and what else changed under
    the list. A cell fits when its block is still the old template's, or the one the list expects."""
    before, after = _blocks(old), _blocks(new)
    size = tuple(new.get(side) or 0 for side in ("width", "height", "length"))
    cells, boxes, notes = [], [], []
    for cell in trim.get("cells") or []:
        place = (cell.get("x", 0), cell.get("y", 0), cell.get("z", 0))
        now = after.get(place, (FREE, 0))
        was = before.get(place, (FREE, 0)) if old else None
        if not _inside(place, size):
            cells.append((cell, "outside the building"))
        elif not _fits(cell.get("expect"), now[0], was[0] if was else None):
            cells.append((cell, now[0]))
        elif was is not None and now[1] != was[1]:
            notes.append(f"{place}: the author gave this block a form of its own; the list's form goes over it")
    for box in trim.get("masks") or []:
        low, high = box[:3], box[3:]
        if not _inside(low, size) or not _inside(high, size):
            boxes.append(box)
        elif old and any(before.get(p) != after.get(p) for p in set(before) | set(after) if all(a <= v <= b for a, v, b in zip(low, p, high))):
            notes.append(f"box {box}: cells changed in it; the look still leaves the whole box alone")
    return cells, boxes, notes


def without(trim, cells, boxes):
    """The list without the given misfits; None when nothing is left of it."""
    gone = [cell for cell, _ in cells]
    kept = dict(trim)
    if "cells" in kept:
        kept["cells"] = [c for c in kept["cells"] if c not in gone]
    if "masks" in kept:
        kept["masks"] = [b for b in kept["masks"] if b not in boxes]
    kept = {field: value for field, value in kept.items() if value not in ([], "", False)}
    return kept or None


def dump_trim(path, trim):
    """Writes a hand list the way the files are kept: one cell per line, LF."""
    parts = []
    for field, value in trim.items():
        if field == "cells":
            value = "[\n    " + ",\n    ".join(json.dumps(c) for c in value) + "\n  ]"
        else:
            value = json.dumps(value)
        parts.append(f'  "{field}": {value}')
    Path(path).write_text("{\n" + ",\n".join(parts) + "\n}\n", encoding="utf-8", newline="\n")
