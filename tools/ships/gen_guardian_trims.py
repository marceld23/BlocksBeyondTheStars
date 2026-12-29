"""Writes the hull trims of the Guardian machines (#4766): data/ship_trims/<key>.json, the same files as gen_ship_trims.py.

    uv run --no-project python tools/ships/gen_guardian_trims.py            writes the three trims
    uv run --no-project python tools/ships/gen_guardian_trims.py --check    changes nothing, fails when a file is out of date
    uv run --no-project python tools/ships/gen_guardian_trims.py --map      prints where each hull has room for small parts

    guardian_drone                   the drone in space, and the ship a player can claim from its wreck
    guardian_ufo                     the UFO, the same
    ship_guardian_drone_commander    the commander's closed hull (a layout alone, no ship type)

The rules are those of the players' ships (gen_ship_trims.py). Two things differ. The Guardians keep every dye of their
layout: the dark steel, the red band, the red rim. So a trim here never colours a cell, and the lamps among the small parts
are red. And their hulls are metal panels and steel floor, which the rules read as plain hull.
"""

from __future__ import annotations

import json
import sys

import gen_ship_trims as rules
from gen_ship_trims import (
    ANTENNA,
    BACK,
    DATA,
    DOORS,
    DOWN,
    ELEMENTS,
    FRONT,
    HULL,
    LAMP,
    LEFT,
    PIPE,
    RIGHT,
    STATION_BLOCKS,
    UP,
    VENT,
    Hull,
    outer_corner,
    row,
    slope,
)

PLATING = {"metal_panel", "steel_floor"}
STEEL, COMMANDER = 0x4A4F58, 0x2A2D33  # the small parts are painted like the plate they stand on


def load(layout_key):
    layout = json.loads((DATA / "ship_layouts" / f"{layout_key}.json").read_text(encoding="utf-8"))
    hull = Hull(layout["width"], layout["height"], layout["length"])
    for c in layout["cells"]:
        p, block = (c["x"], c["y"], c["z"]), c["id"]
        if c["kind"] == "station":
            hull.stations[p] = block
            hull.cells[p] = STATION_BLOCKS.get(block, HULL)
        elif block in DOORS:
            hull.doors.append(p)
        else:
            hull.cells[p] = HULL if block in PLATING else ELEMENTS.get(block, block)
    return hull.finish(room_pads=False)


def both(hull, forms):
    """The forms and their mirror images; each value is a function of the direction that looks away from the middle."""
    out = {}
    for p, form in forms.items():
        out[p] = form(LEFT)
        out[hull.mirror(p)] = form(RIGHT)
    return out


def drone(hull):
    """Sloped roof and belly edges. The pods and the flanks stay flat: a hull this small has no other place for its plates."""
    return rules.edge_forms(hull, False)


def ufo(hull):
    """The steps of the rim become straight diagonals: an eight sided disc. The dome and the roof slope down to it."""
    rim = {(x, 2, z): lambda side: slope(side, FRONT) for x, z in ((-1, 5), (0, 6), (1, 7))}
    rim[(-1, 2, 1)] = lambda side: slope(side, BACK)
    dome = {(2, 5, 3): lambda side: slope(UP, side), (2, 5, 4): lambda side: outer_corner(UP, side, FRONT),
            (2, 5, 2): lambda side: outer_corner(UP, side, BACK)}
    return {**rules.edge_forms(hull, False), **both(hull, {**rim, **dome}), (3, 5, 4): slope(UP, FRONT), (3, 5, 2): slope(UP, BACK)}


def commander(hull):
    """Thin wings with a sharp front edge, a swept fin, a rounder eye."""
    eye = {(0, 1, 6): lambda side: slope(side, DOWN), (1, 0, 6): lambda side: slope(side, DOWN),
           (0, 3, 6): lambda side: slope(side, UP), (1, 4, 6): lambda side: slope(side, UP)}
    fin = {(2, 5, 3): slope(UP, FRONT), (2, 6, 2): slope(UP, FRONT)}
    return {**rules.edge_forms(hull, False), **rules.outside_forms(hull), **both(hull, eye), **fin}


# parts: (form, cell, yaw, up face, also on the other side), as in gen_ship_trims.py.
HULLS = {
    "guardian_drone": ("ship_guardian_drone", drone, STEEL, [
        (VENT, (-1, 3, 0), 0, 3, True), (PIPE, (-1, 2, 1), 1, 3, True), (LAMP, (-1, 1, 4), 1, 3, True)]),
    "guardian_ufo": ("ship_guardian_ufo", ufo, STEEL, [
        *row(PIPE, -1, 3, 4, 2, 3), (VENT, (0, 3, 0), 0, 5, True), (LAMP, (2, 1, 7), 0, 4, True)]),
    "ship_guardian_drone_commander": ("ship_guardian_drone_commander", commander, COMMANDER, [
        (VENT, (1, 5, 1), 0, 0, True), *row(PIPE, 1, 5, 2, 2, 0), (ANTENNA, (2, 5, 4), 0, 0, False), (VENT, (1, 3, -1), 0, 5, True),
        *row(LAMP, -1, 3, 5, 1, 3), *row(LAMP, -1, 1, 5, 1, 3)]),
}


def build(key):
    layout, shape, paint, wanted = HULLS[key]
    hull = load(layout)
    forms = rules.same_on_both_sides(hull, shape(hull))
    parts = rules.parts_of(hull, forms, wanted, key)
    cells = [cell_of(p, forms[p]) for p in sorted(forms, key=lambda c: (c[1], c[2], c[0]))]
    for p, form in sorted(parts.items(), key=lambda c: (c[0][1], c[0][2], c[0][0])):
        look = {"block": "light_red"} if form[0] == LAMP else {"block": HULL, "tint": paint}
        cells.append({**cell_of(p, form), **look, "part": True})
    return hull, forms, parts, cells


def cell_of(p, form):
    return {"x": p[0], "y": p[1], "z": p[2], "form": form[0], **{k: v for k, v in (("yaw", form[1]), ("up", form[2])) if v}}


def main():
    flags, stale = set(sys.argv[1:]), []
    for key in HULLS:
        hull, forms, parts, cells = build(key)
        path, text = DATA / "ship_trims" / f"{key}.json", rules.text_of(cells)
        if "--map" in flags:
            rules.print_map(key, hull, forms, parts)
        elif "--check" in flags:
            if not path.exists() or path.read_text(encoding="utf-8") != text:
                stale.append(key)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"{key}: {len(cells)} cells, {len(forms)} forms, {len(parts)} parts")
    if stale:
        sys.exit("out of date: " + ", ".join(stale))


if __name__ == "__main__":
    main()
