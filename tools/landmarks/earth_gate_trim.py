"""The hand list of the Brandenburg Gate (#4815): data/structure_trims/earth_brandenburg_gate.json.

The rule cuts a roof edge only where the space below it is closed or open to the outside, so a cornice that stands out over pillars would
be cut in patches. This script lays the two cornices as whole rings of ramps with a corner ramp at each corner, and masks the chariot.

    uv run --no-project python tools/landmarks/earth_gate_trim.py
"""

from __future__ import annotations

import json

import shapecode as sc
import templatefile as tf

KEY = "earth_brandenburg_gate"
CHARIOT = [24, 24, 1, 37, 33, 9]
RINGS = ((22, 10, 1, 51, 11), (19, 7, 0, 54, 12))  # row, x0, z0, x1, z1


def ring(y: int, x0: int, z0: int, x1: int, z1: int):
    """The cells of a rectangle's rim with the form that falls away from its middle."""
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            dx, dz = (x == x0) - (x == x1), (z == z0) - (z == z1)  # the way in
            if dx and dz:
                yield x, y, z, sc.pack(sc.CORNER_RAMP, {(1, 1): 0, (-1, 1): 1, (-1, -1): 2, (1, -1): 3}[dx, dz])
            elif dx or dz:
                yield x, y, z, sc.ramp(dx, dz)


def main() -> None:
    template, _ = tf.load(KEY)
    blocks, markers = tf.decode(template)
    near = {(m["x"] + dx, m["y"] + dy, m["z"] + dz) for m in markers for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1)}
    cells = []
    for x, y, z, code in (c for r in RINGS for c in ring(*r)):
        look = blocks.get((x, y, z))
        if look is None or look[4] or look[5] or (x, y + 1, z) in blocks or (x, y, z) in near:
            raise SystemExit(f"{(x, y, z)} is no free edge of the cornice")
        cells.append({"x": x, "y": y, "z": z, "expect": look[1], "form": sc.shape_of(code), "yaw": sc.yaw_of(code)})
    rows = ",\n".join("    " + json.dumps(c) for c in cells)
    masks = json.dumps([CHARIOT] + [[r[1], r[0], r[2], r[3], r[0], r[4]] for r in RINGS])
    out = tf.DATA / "structure_trims" / f"{KEY}.json"
    out.write_text(f'{{\n  "masks": {masks},\n  "cells": [\n{rows}\n  ]\n}}\n', encoding="utf-8", newline="\n")
    print(f"{out.name}: {len(cells)} cells")


if __name__ == "__main__":
    main()