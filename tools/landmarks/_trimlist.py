"""The machinery behind `structure_trims.py` (#4818): a finished landmark template as a body whose outer edges can be cut,
and the hand list (`data/structure_trims/<key>.json`) the cuts are written to.

A cut never opens anything. A block takes a form only where the sides that are cut off look outside, and every other side
of it touches a full block — the rule of the game's own look (`WorldGeneration/Look/LookField.cs`), mirrored here:

- outside: a free cell from which at least three of the six straight ways lead out of the box, or that sees the sky (a
  builder that names the outer face itself may ask for one way: a niche between half columns, the air under a cornice);
- closed: a plain cube of a wall material (a pane, a torch, a ladder, a shaped piece beside a block keeps it square);
- nothing within `ring` cells of a marker, on a kept cell, or in the rows a visitor walks along (`above`).

Which edges are cut is asked in one of two ways:

- `Body.steps(...)`: an edge that is one tooth of a stepped line — a round wall in plan, the head of an arch, a robe. The
  next step has to follow within `reach` cells on both sides, so a true corner (a tower's, a slab's) stays square;
- `Body.fit(...)`: the script knows the true surface: each block takes the form that lies closest to it.
"""
from __future__ import annotations

import itertools
import json
from collections.abc import Callable, Iterable
from pathlib import Path

import shapecode as sc
import templatefile

Cell = tuple[int, int, int]
SIDES: tuple[Cell, ...] = ((0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1))
UP, DOWN, EAST, WEST, NORTH, SOUTH = SIDES
FLAT = (EAST, WEST, NORTH, SOUTH)
AROUND = tuple(d for d in itertools.product((-1, 0, 1), repeat=3) if any(d))
TRIMS = templatefile.DATA / "structure_trims"
CHUNK = 16
SAMPLES = [(i + 0.5) / 6 - 0.5 for i in range(6)]
LAMPS = ("light_", "strip_light_")          # lamps that are full cubes


def add(p: Cell, d: Cell, n: int = 1) -> Cell:
    return p[0] + d[0] * n, p[1] + d[1] * n, p[2] + d[2] * n


def neg(d: Cell) -> Cell:
    return -d[0], -d[1], -d[2]


def across(a: Cell, b: Cell) -> bool:
    """Whether two sides stand at right angles."""
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] == 0


# --- the forms --------------------------------------------------------------------------------------------------------
def _turned(shape: int, keeps: Callable[[int, int, int], bool], by_up: bool = False) -> dict:
    """Every turn of a form by the corners of the cell it keeps (and its up side, for a form that looks the same twice)."""
    out: dict = {}
    for up in range(6):
        for yaw in range(4):
            m = sc.matrix(yaw, up)
            kept = frozenset(tuple(sum(m[r][k] * c[k] for k in range(3)) for r in range(3))
                             for c in itertools.product((-1, 1), repeat=3) if keeps(*c))
            out.setdefault((up, kept) if by_up else kept, (shape, yaw, up))
    return out


_RAMPS = _turned(sc.RAMP, lambda x, y, z: y < 0 or z > 0)
_CORNERS = _turned(sc.CORNER_RAMP, lambda x, y, z: y < 0 or (x > 0 and z > 0))
_INNER = _turned(sc.INNER_CORNER_RAMP, lambda x, y, z: y < 0 or x > 0 or z > 0, by_up=True)


def _kept(cut: Callable[[Callable[[Cell], bool]], bool]) -> frozenset:
    def on(corner: Cell) -> Callable[[Cell], bool]:
        return lambda side: corner[0] * side[0] + corner[1] * side[1] + corner[2] * side[2] > 0
    return frozenset(c for c in itertools.product((-1, 1), repeat=3) if not cut(on(c)))


def ramp(a: Cell, b: Cell) -> tuple[int, int, int]:
    """(form, yaw, up) of the ramp whose slope looks out of the sides a and b."""
    return _RAMPS[_kept(lambda on: on(a) and on(b))]


def corner(flat: Cell, a: Cell, b: Cell) -> tuple[int, int, int]:
    """The outside corner that falls from `flat` to a and to b."""
    return _CORNERS[_kept(lambda on: on(flat) and (on(a) or on(b)))]


def inner(flat: Cell, a: Cell, b: Cell) -> tuple[int, int, int]:
    """The inside corner between the ramp (flat, b) on its side a and the ramp (flat, a) on its side b."""
    return _INNER[(SIDES.index(flat), _kept(lambda on: on(flat) and on(a) and on(b)))]


class Cut:
    """One cut: the edges it takes off a cube (pairs of sides) and the form that does it."""

    def __init__(self, kind: str, *sides: Cell) -> None:
        self.kind, self.sides = kind, sides
        self.form = {"ramp": ramp, "corner": corner, "inner": inner}[kind](*sides)
        flat, *low = sides
        self.edges = {frozenset((flat, s)) for s in low} if kind != "inner" else set()

    def keeps(self, p: tuple[float, float, float]) -> bool:
        """Whether a point (-0.5 .. 0.5 from the cell's middle) lies inside the form."""
        flat, *low = (p[0] * s[0] + p[1] * s[1] + p[2] * s[2] for s in self.sides)
        over = [flat + v > 0 for v in low]
        return not (all(over) if self.kind == "inner" else any(over))


# --- the body ---------------------------------------------------------------------------------------------------------
class Body:
    """A landmark template as it stands, and the cuts made to it so far."""

    def __init__(self, key: str, walls: Iterable[str], also_closed: Iterable[str] = (), above: int = 3, ring: int = 2,
                 door_ring: int = 3, only: Callable[[dict], bool] | None = None, ways: int = 3) -> None:
        self.template, _ = templatefile.load(key)
        if only is not None:                # a giant of millions of cells: read just the ones this list is about
            wanted = {str(i) for i, e in enumerate(self.template["palette"]) if only(e)}
            rows = (row.partition(":") for row in self.template["rows"])
            self.template["rows"] = [f"{at}:{' '.join(r for r in runs.split() if r.rsplit('.', 1)[1] in wanted)}" for at, _, runs in rows]
        self.key, self.ways = key, ways
        self.w, self.h, self.l = (int(self.template[k]) for k in ("width", "height", "length"))
        self.ground = int(self.template.get("groundRow", 0) or 0)
        self.cells, self.markers = templatefile.decode(self.template)
        self.walls = frozenset(walls)
        self.closed = self.walls | frozenset(also_closed)
        self.lowest = self.ground + above + 1
        self.cuts: dict[Cell, Cut] = {}
        self.alone: set[Cell] = set()       # cuts that need no other beside them: an arch's shoulders, a long band's steps
        self._out: dict[Cell, bool] = {}
        self._guarded = set()
        for m in self.markers:
            r = door_ring if m.get("id") == "entrance" or str(m.get("id", "")).startswith("door") else ring
            at = [int(m.get(k, 0)) for k in "xyz"]
            self._guarded.update(itertools.product(*(range(v - r, v + r + 1) for v in at)))
        self.solid = {p for p, v in self.cells.items() if v[0] == "block"}
        self.full = {p for p in self.solid if self.cells[p][4] == 0
                     and (self.cells[p][1] in self.closed or self.cells[p][1].startswith(LAMPS))}

    def inside_box(self, p: Cell) -> bool:
        return 0 <= p[0] < self.w and 0 <= p[1] < self.h and 0 <= p[2] < self.l

    def outside(self, p: Cell) -> bool:
        """Whether a cell is free and looks out of the box, by `ways` of its six straight ways (the sky counts for three)."""
        if p in self.solid:
            return False
        if p[1] < self.ground:
            return False
        if not self.inside_box(p):
            return True
        known = self._out.get(p)
        if known is None:
            ways = 0
            for side in SIDES:
                q = add(p, side)
                while self.inside_box(q) and q not in self.solid:
                    q = add(q, side)
                if not self.inside_box(q) and side != DOWN:
                    ways += 3 if side == UP else 1
                if ways >= self.ways:
                    break
            known = self._out[p] = ways >= self.ways
        return known

    def open_sides(self, p: Cell, thin: bool = False) -> list[Cell] | None:
        """The sides of a block that look outside; None when it may not be cut at all, or stands thin between two open sides
        and `thin` does not allow that."""
        look = self.cells.get(p)
        if look is None or p not in self.full or look[1] not in self.walls or look[5] or p[1] < self.lowest or p in self._guarded:
            return None
        out = []
        for side in SIDES:
            q = add(p, side)
            if self.outside(q):
                out.append(side)
            elif q not in self.full and q[1] >= self.ground:
                return None
        return out if thin or not any(neg(s) in out for s in out) else None

    # --- which edges --------------------------------------------------------------------------------------------------
    def _step(self, p: Cell, face: Cell, along: Cell, reach: int) -> str:
        """What a walk from p over its side `face` toward `along` meets first: a step up ("up"), the far edge ("end") or
        neither within `reach` cells ("flat")."""
        for k in range(1, reach + 1):
            q = add(p, along, k)
            if q not in self.solid:
                return "end"
            if add(q, face) in self.solid:
                return "up"
        return "flat"

    def is_step(self, p: Cell, a: Cell, b: Cell, reach: int, both: bool = False) -> bool:
        """Whether the edge of p between its open sides a and b is one tooth of a stepped line; `both`: with a next tooth
        on either side of it, as in the head of an arch."""
        one, two = self._step(p, a, neg(b), reach), self._step(p, b, neg(a), reach)
        return one == two == "up" if both else "up" in (one, two) and "flat" not in (one, two)

    def steps(self, cells: Iterable[Cell], reach: int = 6, pairs: Callable[[Cell, Cell], bool] | None = None,
              both: bool = False, alone: bool = False) -> None:
        """Cuts every edge of these cells that is one tooth of a stepped line; `pairs` says which kinds of edge (two
        sides) may be cut at all. A plate one cell thick may be cut too, as long as the ramp keeps the two sides it falls from. Only
        ramps, an upright edge first: corner forms on a round wall would stand out as teeth."""
        for p in sorted(set(cells) - self.cuts.keys()):
            sides = self.open_sides(p, thin=True)
            if sides is None or len(sides) < 2:
                continue
            found = [(a, b) for a, b in itertools.combinations(sides, 2)
                     if across(a, b) and neg(a) not in sides and neg(b) not in sides and (pairs is None or pairs(a, b)) and self.is_step(p, a, b, reach, both)]
            if found:
                if alone:
                    self.alone.add(p)
                self.cuts[p] = Cut("ramp", *min(found, key=lambda e: not set(e) <= set(FLAT)))

    def drop_short(self, rows: int) -> None:
        """An upright cut lower than this many rows stays square: a fold wants a line, not a notch."""
        seen: set[Cell] = set()
        for p in sorted(p for p, c in self.cuts.items() if set(c.sides) <= set(FLAT)):
            run = [p]
            while p not in seen and (up := add(run[-1], UP)) in self.cuts and self.cuts[up].form == self.cuts[p].form:
                run.append(up)
            if p not in seen and len(run) < rows:
                for q in run:
                    del self.cuts[q]
            seen.update(run)

    def rim(self, cells: Iterable[Cell], flat: Cell, thin: bool = False) -> None:
        """Cuts the edge between `flat` and every open side across it: the rim of a slab (UP), the foot of a cornice (DOWN).
        `thin`: a band one row high too, which looks out above and below."""
        for p in sorted(set(cells) - self.cuts.keys()):
            sides = self.open_sides(p, thin=True) or []
            low = [s for s in sides if across(s, flat)]
            if flat in sides and (len(low) == 1 or (len(low) == 2 and across(*low))):
                self.cuts[p] = Cut("ramp" if len(low) == 1 else "corner", flat, *low)

    def corners(self, cells: Iterable[Cell]) -> None:
        """Chamfers the upright edge of these corner stones, a true corner or not."""
        for p in cells:
            low = [s for s in self.open_sides(p) or [] if s in FLAT]
            if len(low) == 2 and across(*low):
                self.cuts[p] = Cut("ramp", *low)

    def fit(self, cells: Iterable[Cell], inside: Callable[[float, float, float], bool], margin: float = 0.06, reach: int = 16) -> None:
        """Gives every one of these cells the form closest to the true body `inside` (a point's coordinates, a cell's
        middle at whole numbers); it stays a cube unless a form is better by `margin` of the cell (below zero: it may be
        that much worse, for the calm of a whole field of steps)."""
        points = list(itertools.product(SAMPLES, repeat=3))
        for p in sorted(set(cells) - self.cuts.keys()):
            sides = self.open_sides(p)
            if sides is None or len(sides) < 2:
                continue
            true = [inside(p[0] + q[0], p[1] + q[1], p[2] + q[2]) for q in points]
            best, wrong = None, true.count(False) - margin * len(points)
            for cut in self._choices([(a, b) for a, b in itertools.combinations(sides, 2) if across(a, b) and self.is_step(p, a, b, reach)]):
                miss = sum(cut.keeps(q) != t for q, t in zip(points, true))
                if miss < wrong:
                    best, wrong = cut, miss
            if best is not None:
                self.cuts[p] = best

    @staticmethod
    def _choices(edges: list[tuple[Cell, Cell]]) -> list[Cut]:
        """Every form that cuts some of these edges."""
        pairs = [(e, f, next(s for s in e if s in f)) for e, f in itertools.combinations(edges, 2)]
        return [Cut("ramp", *e) for e in edges] + [Cut("corner", s, *(q for q in SIDES if q != s and q in e + f)) for e, f, s in pairs]

    # --- finishing ---------------------------------------------------------------------------------------------------
    def join(self) -> None:
        """An inside corner where two cuts meet round a block that shows only the side both fall from."""
        found = {}
        for p in sorted({add(q, s) for q in self.cuts for s in SIDES} - self.cuts.keys()):
            sides = self.open_sides(p)
            if sides is None or len(sides) != 1:
                continue
            flat = sides[0]
            for a, b in itertools.combinations([s for s in SIDES if across(s, flat)], 2):
                if across(a, b) and self._has(add(p, a), flat, b) and self._has(add(p, b), flat, a):
                    found[p] = Cut("inner", flat, a, b)
        self.cuts.update(found)

    def _has(self, p: Cell, a: Cell, b: Cell) -> bool:
        return p in self.cuts and frozenset((a, b)) in self.cuts[p].edges

    def drop_lonely(self) -> None:
        """A ramp stays a cube when no other cut lies beside it and at most one round it, edges and corners included."""
        while lonely := [p for p, c in self.cuts.items() if c.kind == "ramp" and p not in self.alone
                         and not any(add(p, s) in self.cuts for s in SIDES)
                         and sum(add(p, s) in self.cuts for s in AROUND) < 2]:
            for p in lonely:
                del self.cuts[p]

    def densest(self) -> int:
        """The most listed cells in one chunk of the building, whichever way it is turned."""
        most = 0
        for flip_x, flip_z in itertools.product((False, True), repeat=2):
            count: dict[Cell, int] = {}
            for x, y, z in self.cuts:
                x, z = self.w - 1 - x if flip_x else x, self.l - 1 - z if flip_z else z
                at = (x // CHUNK, y // CHUNK, z // CHUNK)
                count[at] = count.get(at, 0) + 1
            most = max(most, *count.values(), 0)
        return most

    def entries(self) -> list[dict]:
        listed = [{"x": p[0], "y": p[1], "z": p[2], "expect": self.cells[p][1], "form": f, "yaw": yaw, "up": up}
                  for p, (f, yaw, up) in ((p, c.form) for p, c in self.cuts.items())]
        listed = [{k: v for k, v in e.items() if v != 0 or k in "xyz"} for e in listed]
        return sorted(listed, key=lambda e: (e["y"], e["z"], e["x"]))


def text(header: dict, entries: list[dict]) -> str:
    """The file: its settings a line each, then one cell a line."""
    lines = [f"  {json.dumps(k)}: {json.dumps(v)}" for k, v in header.items()]
    if entries:
        rows = ",\n".join("    " + json.dumps(e, separators=(",", ":")) for e in entries)
        lines.append(f'  "cells": [\n{rows}\n  ]')
    return "{\n" + ",\n".join(lines) + "\n}\n"


def path(key: str) -> Path:
    return TRIMS / f"{key}.json"
