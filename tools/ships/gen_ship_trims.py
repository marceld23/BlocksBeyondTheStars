"""Writes the hull trims (#4762, #4764, #4765): data/ship_trims/<key>.json, one file per ship.

    uv run --no-project python tools/ships/gen_ship_trims.py            writes every trim
    uv run --no-project python tools/ships/gen_ship_trims.py scout      only this one
    uv run --no-project python tools/ships/gen_ship_trims.py --check    changes nothing, fails when a file is out of date
    uv run --no-project python tools/ships/gen_ship_trims.py --map      prints where each ship has room for small parts

A trim is laid over the unchanged layout when a hull is built (docs/developer/SHIP_TRIMS.md). It holds

    forms   sloped roof and belly edges with their corners, half thick wings, sloped lookouts, gun barrels
    dye     a dark line round the belly, one accent stripe along the roof edge of each side
    block   the rim of the floor is hull again where a station's room pad would show under the wall
    parts   a few small parts (vents, pipes, an antenna, running lights) in cells that are empty today, and the pieces that
            join a gun or a lamp to the hull where the thin forms leave a gap

Most of it follows from rules, so a changed layout only needs this script to run again. What the rules cannot know is in
SHIPS below: the accent colour, a square roof edge, the parts, and the hand corrections.

Rules a trim keeps, checked here and by the tests: no cell outside the ship's present extent; no change to a station, a
doorway, the floor round a doorway, or a side that closes the cabin; the same on the left and the right wherever the hull
is; parts only on a flat hull plate, away from glass, nozzles, lamps and the way in; nothing hangs free in the air.
"""

from __future__ import annotations

import itertools
import json
import sys
from pathlib import Path

DATA = Path(__file__).resolve().parents[2] / "data"

# Form indexes (BlockShape).
SLAB, RAMP, LOW_RAMP = 1, 5, 12
CORNER, INNER_CORNER = 246, 245
VENT, BARREL, MUZZLE, ANTENNA, PIPE, LAMP = 244, 243, 242, 241, 240, 239

UP, DOWN, RIGHT, LEFT, FRONT, BACK = (0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)
SIDES = (UP, DOWN, RIGHT, LEFT, FRONT, BACK)  # in the order of the game's up faces (ShapeCode.FaceDirection)

HULL = "iron_wall"
GLASS = {"glass", "glass_clear"}
NAV_LAMPS = {"light_red", "light_green"}
BELLY = 0x5A646F  # the dark line round the belly, the same on every ship

STATION_BLOCKS = {"medbay": "heal_tank", "cockpit": "data_cache", "workshop": "workbench", "quarters": "bed", "cargo": "crate",
                  "console": "data_cache"}
ROOM_PADS = {"medbay": "medbay_panel", "cockpit": "lab_panel", "console": "lab_panel", "cargo": "cargo_floor",
             "workshop": "engine_panel", "quarters": "metal_panel"}
ELEMENTS = {"light": "light_white", "headlight": "light_white", "engine": "engine_nozzle"}
DOORS = {"hatch", "door_slide", "door_hinge", "door_energy"}


def add(p, d, n=1):
    return (p[0] + d[0] * n, p[1] + d[1] * n, p[2] + d[2] * n)


def neg(d):
    return (-d[0], -d[1], -d[2])


# ---------------------------------------------------------------------------------------------------------------- the hulls


class Hull:
    """A ship as the server builds it before the trim: its blocks, its stations and its doorways."""

    def __init__(self, width, height, length):
        self.w, self.h, self.l = width, height, length
        self.cells, self.stations, self.doors = {}, {}, []

    def finish(self, room_pads=True):
        self.pads = {}
        for (x, y, z), kind in self.stations.items():
            if not room_pads or (x, y - 1, z) in self.stations or kind not in ROOM_PADS:
                continue
            for p in itertools.product((x - 1, x, x + 1), (y - 1,), (z - 1, z, z + 1)):
                if p in self.cells and p not in self.stations:
                    self.pads[p] = ROOM_PADS[kind]
        xs, ys, zs = zip(*self.cells)
        self.low, self.high = (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))
        self.openings = {q for d in self.doors for q in self._opening(d)}
        self.outside = self._flood()
        return self

    def in_box(self, p):
        return 0 <= p[0] < self.w and 0 <= p[1] <= self.h and 0 <= p[2] < self.l

    def in_extent(self, p):
        return all(self.low[i] <= p[i] <= self.high[i] for i in range(3))

    def mirror(self, p):
        return (self.w - 1 - p[0], p[1], p[2])

    def _opening(self, door):
        along = RIGHT if door[2] == 0 or any(add(door, RIGHT, n) in self.cells for n in (-2, -1, 1, 2)) else FRONT
        for sign in (1, -1):
            for n in range(4):
                p = add(door, along, n * sign)
                if p in self.cells:
                    break
                yield from (add(p, UP, y) for y in range(3) if add(p, UP, y) not in self.cells)

    def _flood(self):
        low, high = add(self.low, (-1, -1, -1)), add(self.high, (1, 1, 1))
        seen, todo = {low}, [low]
        while todo:
            p = todo.pop()
            for q in (add(p, d) for d in SIDES):
                if q not in seen and q not in self.cells and q not in self.openings and all(low[i] <= q[i] <= high[i] for i in range(3)):
                    seen.add(q)
                    todo.append(q)
        return seen

    def open_sides(self, p):
        return [d for d in SIDES if add(p, d) in self.outside]


def load(key):
    if key == "starter":
        return starter()
    ship = next(s for s in json.loads((DATA / "ships.json").read_text(encoding="utf-8")) if s["key"] == key)
    layout = json.loads((DATA / "ship_layouts" / f"{ship['layout']}.json").read_text(encoding="utf-8"))
    hull = Hull(layout["width"], layout["height"], layout["length"])
    for c in layout["cells"]:
        p, block = (c["x"], c["y"], c["z"]), c["id"]
        if c.get("kind") == "station":
            hull.stations[p] = block
            hull.cells[p] = STATION_BLOCKS.get(block, HULL)
        elif block in DOORS:
            if block != "hatch":
                hull.doors.append(p)
        else:
            hull.cells[p] = ELEMENTS.get(block, block)
    columns = {(c["x"], c["z"]) for c in layout["cells"] if c["y"] in (0, hull.h)}
    for x, z in itertools.product(range(hull.w), range(hull.l)):
        if (x, z) in columns:
            hull.cells.setdefault((x, 0, z), HULL)
    return hull.finish(layout.get("roomAccents", True))


def starter():
    """The box ship, as GameServerSpaceStructure.cs builds it from the starter's 5 x 7 cabin of height 4."""
    hull = Hull(5, 5, 7)
    hull.h = 4  # its box counts one row more than a layout's
    for x, y, z in itertools.product(range(5), range(5), range(7)):
        if x in (0, 4) or y in (0, 4) or z in (0, 6):
            door = z == 0 and 1 <= x <= 3 and 1 <= y <= 3
            window = y == 2 and ((z == 6 and 0 < x < 4) or (x in (0, 4) and 0 < z < 6))
            if not door:
                hull.cells[(x, y, z)] = ("glass_clear" if z == 6 else "glass") if window else HULL
    for z in (1, 3, 5):
        hull.cells[(2, 4, z)] = "data_cache"
        hull.cells[(0, 3, z)] = hull.cells[(4, 3, z)] = "strip_light_cyan"
    for x, z, station in ((1, 4, "medbay"), (2, 5, "cockpit"), (3, 3, "workshop"), (1, 3, "cargo"), (3, 4, "quarters"), (3, 5, "console")):
        hull.stations[(x, 1, z)] = station
        hull.cells[(x, 1, z)] = STATION_BLOCKS[station]
    for side, wing, tip, lamp in ((0, -1, -2, "light_red"), (4, 5, 6, "light_green")):
        for x, z in itertools.product((wing, tip), (2, 3, 4)):
            hull.cells[(x, 2, z)] = HULL
        hull.cells[(side, 1, -1)] = "engine_nozzle"
        hull.cells[(tip, 2, 3)] = lamp
    hull.cells[(2, 5, 4)] = hull.cells[(2, 5, 5)] = "glass_clear"
    hull.doors.append((2, 1, 0))
    return hull.finish()


# ------------------------------------------------------------------------------------------------------- forms and their turn

CUBE = list(itertools.product((0, 1), repeat=3))
CORNERS = {  # the corners of the cell each smooth form keeps, as BlockShapeGeometry.cs builds it
    RAMP: [p for p in CUBE if p not in ((0, 1, 0), (1, 1, 0))],
    CORNER: [p for p in CUBE if p[1] == 0 or p == (1, 1, 1)],
    INNER_CORNER: [p for p in CUBE if p != (0, 1, 0)],
}


def turned(p, yaw, up):
    x, y, z = (v - 0.5 for v in p)
    for _ in range(yaw):
        x, z = -z, x
    x, y, z = ((x, y, z), (x, -y, -z), (y, -x, z), (-y, x, z), (x, -z, y), (x, z, -y))[up]
    return (round(x + 0.5), round(y + 0.5), round(z + 0.5))


def on_side(p, d):
    axis = next(i for i in range(3) if d[i])
    return p[axis] == (1 if d[axis] > 0 else 0)


def turn_for(form, cut):
    """The yaw and up face that take exactly the corners `cut` out of the cell."""
    want = {p for p in CUBE if p not in cut}
    return next((yaw, up) for up in range(6) for yaw in range(4) if {turned(p, yaw, up) for p in CORNERS[form]} == want)


def slope(a, b):
    """A ramp whose slope looks out of the sides a and b."""
    return (RAMP, *turn_for(RAMP, {p for p in CUBE if on_side(p, a) and on_side(p, b)}))


def outer_corner(flat, a, b):
    return (CORNER, *turn_for(CORNER, {p for p in CUBE if on_side(p, flat) and (on_side(p, a) or on_side(p, b))}))


def inner_corner(flat, a, b):
    return (INNER_CORNER, *turn_for(INNER_CORNER, {p for p in CUBE if on_side(p, flat) and on_side(p, a) and on_side(p, b)}))


# ------------------------------------------------------------------------------------------------------------------ the rules


def level_floor(hull):
    """The floor cells round the way in: the sill and the step stay full blocks."""
    ways_in = [p for p in hull.openings if any(add(p, d) in hull.outside for d in SIDES)]
    return {(x + dx, 0, z + dz) for x, _, z in ways_in for dx in (-1, 0, 1) for dz in (-1, 0, 1)}


def edge_forms(hull, square_roof):
    """Slopes on the free roof and belly edges, corner forms where two of them meet."""
    keep, forms = level_floor(hull), {}

    def free(p):
        return hull.cells.get(p) == HULL and hull.in_box(p) and p[1] in (0, hull.h) and p not in hull.stations and p not in keep \
            and not (square_roof and p[1] == hull.h)

    def cabin_sides(p):
        return [d for d in SIDES if add(p, d) in hull.stations or (add(p, d) not in hull.cells and add(p, d) not in hull.outside)]

    for p in filter(free, hull.cells):
        level = [d for d in hull.open_sides(p) if d[1]]
        around = [d for d in hull.open_sides(p) if not d[1]]
        if len(level) != 1 or any(d != neg(level[0]) for d in cabin_sides(p)):
            continue  # only the side away from the slope is a full plate: nothing else may close the cabin
        if len(around) == 1:
            forms[p] = slope(level[0], around[0])
        elif len(around) == 2 and around[0] != neg(around[1]):
            forms[p] = outer_corner(level[0], *around)

    edges = dict(forms)
    for p in filter(free, hull.cells):
        open_sides = hull.open_sides(p)
        if len(open_sides) != 1 or not open_sides[0][1]:
            continue
        for a, b in itertools.product((RIGHT, LEFT), (FRONT, BACK)):
            if add(p, a) in edges and add(p, b) in edges and add(add(p, a), b) in hull.outside:
                forms[p] = inner_corner(open_sides[0], a, b)
    return forms


def outside_forms(hull):
    """Wings, nav lamps and the glass that stands out of the hull."""
    forms = {}
    for p, block in hull.cells.items():
        beside = p[0] < 0 or p[0] >= hull.w
        if block == HULL and beside and p[1] < hull.h:
            forms[p] = (SLAB, 0, 0) if add(p, FRONT) in hull.cells else (LOW_RAMP, 2, 0)
        elif block in NAV_LAMPS:
            forms[p] = (SLAB, 0, 0)
        elif block in GLASS and p[1] > hull.h:
            front, back = add(p, FRONT) in hull.cells, add(p, BACK) in hull.cells
            forms[p] = slope(UP, BACK if front and not back else FRONT)
        elif block in GLASS and p[2] >= hull.l and add(p, FRONT) not in hull.cells:
            forms[p] = slope(DOWN if add(p, UP) in hull.cells else UP, FRONT)  # a nose of glass comes to an edge
    return forms


def same_on_both_sides(hull, forms):
    """Drops the form of a cell whose mirror image is there but could not get one."""
    return {p: f for p, f in forms.items() if hull.mirror(p) in forms or hull.cells.get(hull.mirror(p)) != hull.cells[p]}


def dyes(hull, forms, accent):
    belly = {p for p in hull.cells if p[1] == 0 and hull.in_box(p) and p not in hull.stations
             and (any(not d[1] for d in hull.open_sides(p)) or p in forms)}
    stripe = {p for p, block in hull.cells.items() if block == HULL and p[1] == hull.h and hull.in_box(p)
              and any(d in (LEFT, RIGHT) for d in hull.open_sides(p))}
    return {**{p: BELLY for p in belly}, **{p: accent for p in stripe}}


# ------------------------------------------------------------------------------------------------------------- the small parts


def part_room(hull, forms):
    """Where a small part may go: {cell: [the up faces it may stand on]}."""
    way_in = {(x + dx, y, z - dz) for x, _, z in hull.openings if z == 0 for dx in (-1, 0, 1) for y in range(hull.h + 1) for dz in (1, 2)}
    avoid = GLASS | NAV_LAMPS | {"engine_nozzle", "light_white"}
    room = {}
    for p in hull.outside:
        if not hull.in_extent(p) or p in way_in or p[1] == 0 or any(hull.cells.get(add(p, d)) in avoid for d in SIDES):
            continue
        plume = any(block == "engine_nozzle" and (x, y, z) not in forms and abs(x - p[0]) < 2 and abs(y - p[1]) < 2 and p[2] <= z
                    for (x, y, z), block in hull.cells.items())
        faces = [i for i, d in enumerate(SIDES) if hull.cells.get(add(p, neg(d))) == HULL and add(p, neg(d)) not in forms]
        if faces and not plume:
            room[p] = faces
    return room


def parts_of(hull, forms, wanted, key):
    room, parts = part_room(hull, forms), {}
    for form, p, yaw, up, both in wanted:
        places = [(p, up)]
        if both:
            places.append((hull.mirror(p), {2: 3, 3: 2}.get(up, up)))
        for q, face in places:
            if face not in room.get(q, ()) or q in parts:
                sys.exit(f"{key}: no room for part {form} at {q} on face {face} (room: {room.get(q)})")
            parts[q] = (form, yaw, face)
    return parts


def row(form, x, y, z, length, up, both=True):
    """Parts one behind the other, fore and aft."""
    return [(form, (x, y, z + n), 1, up, both) for n in range(length)]


# -------------------------------------------------------------------------------------------------------------- the eight ships
# accent: the stripe. square_roof: the roof edge stays as it is. guns: the cells of each barrel from the hull to the mouth.
# more: hand corrections, laid over the rules. more_accent: cells that take the stripe's colour too.
# joins: {cell: form} on empty cells, the pieces between the hull and a gun or a lamp that would hang free. parts: (form, cell, yaw, up face, also on the other side).
# Up faces: 0 on the roof, 3 on the left wall (-x), 2 on the right one, 4 in front, 5 at the stern. Yaw 1 runs fore and aft.

SHIPS = {
    "starter": {"accent": 0xE08A2E, "parts": [
        (VENT, (1, 5, 1), 0, 0, True), *row(PIPE, 1, 5, 2, 2, 0), (ANTENNA, (2, 5, 2), 0, 0, False), *row(LAMP, -1, 1, 1, 1, 3)]},
    "scout": {"accent": 0x2FA6A0, "parts": [
        (VENT, (-1, 3, 1), 0, 3, True), *row(PIPE, -1, 1, 2, 2, 3), (LAMP, (0, 3, 5), 0, 4, True)],
        "joins": {(-1, 2, 1): (SLAB, 0, 0), (5, 2, 1): (SLAB, 0, 0)}},
    "corvette": {"accent": 0xB8402F, "guns": [[(0, 2, 7)], [(5, 2, 7)]], "parts": [
        (VENT, (2, 5, 3), 0, 0, True), *row(PIPE, 1, 5, 2, 2, 0), (ANTENNA, (1, 5, 5), 0, 0, True), *row(LAMP, -1, 1, 1, 1, 3)]},
    "courier": {"accent": 0xD9A62B, "parts": [
        (VENT, (1, 5, 5), 0, 0, True), *row(PIPE, 1, 5, 2, 2, 0), (ANTENNA, (2, 5, 5), 0, 0, False), (LAMP, (0, 1, 9), 0, 4, True)],
        "joins": {(-1, 2, 2): (SLAB, 0, 0), (5, 2, 2): (SLAB, 0, 0)}},
    "hauler": {"accent": 0xD97A1E, "parts": [
        (VENT, (1, 5, 1), 0, 0, True), (VENT, (1, 5, 7), 0, 0, True), (ANTENNA, (3, 5, 1), 0, 0, False), *row(LAMP, -1, 1, 6, 1, 3)],
        # The cargo on the roof: one straight dark block, held by three flat clamps on each side.
        "more": {(x, 5, z): (SLAB, 0, 0) for x in (2, 4) for z in (2, 4, 6)}, "more_accent": [(x, 5, z) for x in (2, 4) for z in (2, 4, 6)]},
    "thunderbolt": {"accent": 0x2E6FC9, "guns": [[(2, 2, 11), (2, 2, 12)], [(-1, 2, 4), (-1, 2, 5)], [(9, 2, 4), (9, 2, 5)]],
                    "parts": [
        (VENT, (2, 5, 2), 0, 0, True), (VENT, (2, 5, 5), 0, 0, True), *row(PIPE, 3, 5, 1, 3, 0), (ANTENNA, (4, 5, 6), 0, 0, False),
        *row(PIPE, 0, 3, 8, 2, 3), (VENT, (0, 3, -1), 0, 5, True), *row(LAMP, -1, 1, 1, 1, 3)]},
    "deathblock": {"accent": 0x9E2230, "square_roof": True, "guns": [[(0, 2, 4), (0, 2, 5)], [(10, 2, 4), (10, 2, 5)]], "parts": [
        *row(PIPE, 2, 5, 2, 3, 0), (VENT, (4, 5, 2), 0, 0, True), (VENT, (4, 5, 5), 0, 0, True), (ANTENNA, (0, 5, 8), 0, 0, True),
        *row(LAMP, -1, 3, 8, 1, 3), *row(PIPE, -1, 1, 8, 2, 3), (VENT, (0, 1, 2), 0, 3, True), (VENT, (2, 4, -1), 0, 5, True)],
        "joins": {(0, 2, 3): slope(LEFT, BACK), (10, 2, 3): slope(RIGHT, BACK)}},
    "hammerhead": {"accent": 0x2C7FA8, "parts": [
        (VENT, (3, 5, 2), 0, 0, True), (VENT, (3, 5, 4), 0, 0, True), *row(PIPE, 5, 5, 1, 3, 0), (ANTENNA, (1, 5, 1), 0, 0, True),
        (VENT, (6, 5, 7), 0, 0, True), (VENT, (3, 5, 12), 0, 0, True), *row(PIPE, 4, 3, 7, 2, 3), (VENT, (1, 3, -1), 0, 5, True),
        (LAMP, (1, 3, 15), 0, 4, True)]},
}


def gun_forms(hull, guns, key):
    forms = {}
    for gun in guns:
        for p in gun:
            if hull.cells.get(p) != "engine_nozzle":
                sys.exit(f"{key}: {p} is no gun cell")
            forms[p] = (MUZZLE if p == gun[-1] else BARREL, 0, 0)
    return forms


def joined(hull, forms, joins, parts, key):
    """The joining pieces: on free cells beside the hull, inside the ship's extent, away from the way in."""
    for p in joins:
        if p not in hull.outside or p in parts or not hull.in_extent(p) or p[2] < 0 or hull.mirror(p) not in joins \
                or not any(hull.cells.get(add(p, d)) == HULL and add(p, d) not in forms for d in SIDES):
            sys.exit(f"{key}: no room for a joining piece at {p}")
    return {**parts, **joins}


def build(key):
    spec, hull = SHIPS[key], load(key)
    forms = same_on_both_sides(hull, {**edge_forms(hull, spec.get("square_roof", False)), **outside_forms(hull)})
    forms.update(gun_forms(hull, spec.get("guns", ()), key))
    forms.update(spec.get("more", {}))
    colours = {**dyes(hull, forms, spec["accent"]), **{p: spec["accent"] for p in spec.get("more_accent", ())}}
    parts = joined(hull, forms, spec.get("joins", {}), parts_of(hull, forms, spec["parts"], key), key)
    cells = []
    for p in sorted(set(forms) | set(colours), key=lambda c: (c[1], c[2], c[0])):
        cell = {"x": p[0], "y": p[1], "z": p[2]}
        if p in forms:
            cell["form"], yaw, up = forms[p]
            cell.update({k: v for k, v in (("yaw", yaw), ("up", up)) if v})
        if p in hull.pads and p in colours:
            cell["block"] = HULL
        if p in colours:
            cell["tint"] = colours[p]
        cells.append(cell)
    for p, (form, yaw, up) in sorted(parts.items(), key=lambda c: (c[0][1], c[0][2], c[0][0])):
        cell = {"x": p[0], "y": p[1], "z": p[2], "form": form, **{k: v for k, v in (("yaw", yaw), ("up", up)) if v}}
        cells.append({**cell, "block": "light_white" if form == LAMP else HULL, "part": True})
    return hull, forms, parts, cells


def text_of(cells):
    rows = ",\n".join("    " + json.dumps(c) for c in cells)
    return '{\n  "cells": [\n' + rows + "\n  ]\n}\n"


def print_map(key, hull, forms, parts):
    room = part_room(hull, forms)
    print(f"== {key}: {len(hull.cells)} cells, {len(forms)} formed, {len(parts)} parts")
    for y in range(hull.low[1], hull.high[1] + 1):
        print(f"y={y}  x from {hull.low[0]}")
        for z in range(hull.high[2], hull.low[2] - 1, -1):
            row = ""
            for x in range(hull.low[0], hull.high[0] + 1):
                p = (x, y, z)
                row += ("P" if p in parts else "/" if p in forms else "S" if p in hull.stations else "g" if hull.cells.get(p) in GLASS
                        else "E" if hull.cells.get(p) == "engine_nozzle" else "#" if p in hull.cells
                        else str(room[p][0]) if p in room else ".")
            print(f"  {row}  z={z}")


def main():
    flags = {a for a in sys.argv[1:] if a.startswith("--")}
    names = [a for a in sys.argv[1:] if not a.startswith("--")] or list(SHIPS)
    stale = []
    for key in names:
        hull, forms, parts, cells = build(key)
        if "--map" in flags:
            print_map(key, hull, forms, parts)
            continue
        path, text = DATA / "ship_trims" / f"{key}.json", text_of(cells)
        if "--check" in flags:
            if not path.exists() or path.read_text(encoding="utf-8") != text:
                stale.append(key)
            continue
        path.parent.mkdir(exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")
        print(f"{key}: {len(cells)} cells, {len(forms)} forms, {len(parts)} parts")
    if stale:
        sys.exit("out of date: " + ", ".join(stale))


if __name__ == "__main__":
    main()
