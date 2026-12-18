"""Writes the two Guardian ship layouts (#4433, #4434) and the commander drone's hull (#4449).

    uv run --no-project python tools/ships/guardian_hulls.py

    data/ship_layouts/ship_guardian_drone.json             3 x 5 x 5 blocks, a pod on each flank
    data/ship_layouts/ship_guardian_ufo.json               a rounded 7 x 7 cabin, a rim 9 wide, a dome
    data/ship_layouts/ship_guardian_drone_commander.json   a closed 5 x 5 x 6 body, wings 17 wide, one huge eye

The commander's hull is an enemy's hull only: no ship in data/ships.json names it (GuardianShips.DroneCommanderHull), so
no player can find, buy, claim or be granted it. It needs no door, no stations and no room to stand in.

Both hulls are made of existing blocks only (dyed metal panels and steel floor, glass, red lamps, cable trays, engine
nozzles), so no block is added and the save version stays. The hulls are written by this script instead of the ship
editor so that a change to a hull is a change to a few lines here; the files it writes load in the ship editor like any
other layout.

Layout coordinates (see ShipLayout / ShipCellBlocks): x across, y up (0 = the floor row, `height` = the roof row),
z along (0 = the rear wall with the door). `width` x `length` is the box the hull's floor and roof stand in; cells
outside it (pods, the rim, the dome) are exterior attachments.

A wreck's ruin pass, the repair mask and the flight hull all read these files. A changed layout gets another
fingerprint: a wreck that already stands keeps its blocks but can no longer be repaired (the server logs why), so
change a shipped hull only for a good reason.
"""

from __future__ import annotations

import json
from pathlib import Path

HULL = 0x4A4F58  # dark Guardian steel
TRIM = 0xC8322A  # the Guardian machines' red (the hunter shuttle's band)
FLOOR = 0x2E3238  # the deck, darker still
COMMANDER = 0x2A2D33  # the commander's plating: clearly darker than the drone's steel
COMMANDER_DARK = 0x1C1E22  # its belly and wing roots
IRIS = 0x6A1612  # the dark red ring between the commander's glowing eye rim and its pupil

OUT = Path(__file__).resolve().parents[2] / "data" / "ship_layouts"


class Hull:
    """Cells keyed by position; a later cell on the same spot replaces the earlier one."""

    def __init__(self, width: int, height: int, length: int) -> None:
        self.width, self.height, self.length = width, height, length
        self.cells: dict[tuple[int, int, int], dict] = {}

    def block(self, x: int, y: int, z: int, block: str, tint: int = 0) -> None:
        cell = {"x": x, "y": y, "z": z, "kind": "block", "id": block}
        if tint:
            cell["tint"] = tint
        self.cells[(x, y, z)] = cell

    def station(self, x: int, y: int, z: int, station: str) -> None:
        self.cells[(x, y, z)] = {"x": x, "y": y, "z": z, "kind": "station", "id": station}

    def door(self, x: int, y: int, z: int) -> None:
        self.cells[(x, y, z)] = {"x": x, "y": y, "z": z, "kind": "element", "id": "door_slide"}

    def clear(self, x: int, y: int, z: int) -> None:
        self.cells.pop((x, y, z), None)

    def write(self, name: str) -> None:
        cells = [self.cells[k] for k in sorted(self.cells)]
        # roomAccents off: these hulls author their own deck (ShipLayout.RoomAccents).
        doc = {"width": self.width, "height": self.height, "length": self.length, "roomAccents": False, "cells": cells}
        path = OUT / f"{name}.json"
        path.write_text(json.dumps(doc, indent=1) + "\n", encoding="utf-8", newline="\n")
        print(f"{path.name}: {len(cells)} cells")


def drone() -> Hull:
    """The Guardian drone: the smallest hull the game's rules allow.

    Inside there is one column of three stations on the front wall and two cells to stand on. Three stations need three
    rows, a ship door needs two free cells behind it (three rows high, #211), and the figure needs one cell of width.

        side (x = 1)            top (y = 1)
        y4  # L C # #           x0  # # # # #
        y3  D . . F #           x1  D . . M #
        y2  D . . K #           x2  # # # # #
        y1  D . . M #
        y0  # c c # #           D door  M medbay  K cockpit  F cargo  L lamp  C/c cable tray
            z0 ........ z4
    """
    h = Hull(3, 4, 5)
    for x in range(3):
        for z in range(5):
            h.block(x, 0, z, "steel_floor", FLOOR)
            h.block(x, 4, z, "metal_panel", HULL)
    for z in range(5):
        for y in (1, 2, 3):
            for x in (0, 2):
                h.block(x, y, z, "metal_panel", TRIM if y == 2 else HULL)
    for y in (1, 2, 3):
        h.block(1, y, 4, "metal_panel", HULL)  # the front wall behind the stations

    # The way in: a doorway one cell wide and three rows high in the rear wall.
    h.door(1, 1, 0)

    # The stations, stacked on the front wall. The medbay is the lowest: a rescued pilot comes to on the floor beside it.
    h.station(1, 1, 3, "medbay")
    h.station(1, 2, 3, "cockpit")
    h.station(1, 3, 3, "cargo")

    # Cables under the deck plates and in the ceiling, a red lamp over the door end of the cabin.
    h.block(1, 0, 1, "cable_tray")
    h.block(1, 0, 2, "cable_tray")
    h.block(1, 4, 2, "cable_tray")
    h.block(1, 4, 1, "light_red")

    # A window at eye level on each flank, the red eye in the bow.
    h.block(0, 2, 2, "glass")
    h.block(2, 2, 2, "glass")
    h.block(1, 2, 4, "light_red")

    # The pods: one block out on each flank at deck height, an engine at the rear end of each.
    for x in (-1, 3):
        for z in (1, 2, 3):
            h.block(x, 1, z, "metal_panel", HULL)
        h.block(x, 1, 0, "engine")
    return h


def ufo() -> Hull:
    """The Guardian UFO: a rounded cabin 7 x 7 (inside 5 x 5 without its corners), a rim 9 wide at half height, a dome.

    The rim is cut away behind the door, so the three rows outside the doorway stay free (#211); an engine sits on each
    side of that notch. The rim also ends before the stern wall: its plane (z = 0) is the door frame alone, which is what
    the client's hatch finder takes for the stern (`ShipHatch`, a mostly filled face) - with the rim's two tips in it the
    plane read as too sparse and the hatch door of the landing cinematic stood one cell inside the hull.
    """
    h = Hull(7, 4, 7)
    centre = 3

    def in_cabin(x: int, z: int) -> bool:
        return 0 <= x <= 6 and 0 <= z <= 6 and (x, z) not in {(0, 0), (0, 6), (6, 0), (6, 6)}

    def inside(x: int, z: int) -> bool:
        return 1 <= x <= 5 and 1 <= z <= 5 and (x, z) not in {(1, 1), (1, 5), (5, 1), (5, 5)}

    for x in range(7):
        for z in range(7):
            if not in_cabin(x, z):
                continue
            h.block(x, 0, z, "steel_floor", FLOOR)
            h.block(x, 4, z, "metal_panel", HULL)
            if not inside(x, z):
                for y in (1, 2, 3):
                    h.block(x, y, z, "metal_panel", HULL)

    # The rim at half height: every cell of the 9 x 9 octagon around the cabin that is not cabin.
    for x in range(-1, 8):
        for z in range(-1, 8):
            dx, dz = abs(x - centre), abs(z - centre)
            if dx + dz <= 6 and not in_cabin(x, z) and (z != 0 or 0 < x < 6):
                h.block(x, 2, z, "metal_panel", TRIM)

    # The door: three cells wide, three rows high, in the rear wall. The rim is notched behind it.
    for x in (2, 3, 4):
        for y in (1, 2, 3):
            h.clear(x, y, 0)
        h.clear(x, 2, -1)
    h.door(3, 1, 0)
    h.block(1, 2, -1, "engine")
    h.block(5, 2, -1, "engine")

    # Red lamps on the rim: left, right and at the bow.
    h.block(-1, 2, centre, "light_red")
    h.block(7, 2, centre, "light_red")
    h.block(centre, 2, 7, "light_red")

    # The bow screen above the rim, a glass ceiling under the dome, the dome with its beacon.
    for x in (2, 3, 4):
        h.block(x, 3, 6, "glass_clear")
        for z in (2, 3, 4):
            h.block(x, 4, z, "glass_clear")
            h.block(x, 5, z, "glass")
    h.block(centre, 5, centre, "light_red")

    # Cables: a run down the middle of the deck and two in the ceiling.
    for z in (2, 3, 4):
        h.block(centre, 0, z, "cable_tray")
        h.block(1, 4, z, "cable_tray")
        h.block(5, 4, z, "cable_tray")

    # The stations stand on the deck along the walls; the three columns behind the door stay free.
    h.station(centre, 1, 5, "cockpit")
    h.station(1, 1, 4, "medbay")
    h.station(5, 1, 4, "workshop")
    h.station(1, 1, 2, "quarters")
    h.station(5, 1, 2, "cargo")
    return h


def drone_commander() -> Hull:
    """The commander space drone (#4449, after Justus' idea): darker than the drone, long wings, one huge round red eye.

    An enemy's hull only - a closed body (nobody boards it), no door, no stations. The wings span 17 blocks against the
    drone's 5; the eye fills the whole bow: a glowing rim, a dark red iris, a glowing pupil.

        front (z = 6)          top (y = 2)
        y4  . L L L .          x  -6 .......... 0 .. 4 .......... 10
        y3  L i i i L          z4       W W [ body ] W W
        y2  L i P i L          z3   W W W W [ body ] W W W W
        y1  L i i i L          z2 L W W W W [ body ] W W W W L
        y0  . L L L .          z1   W W W W [ body ] W W W W
                               z0       W W [ body ] W W
        L lamp  i iris  P pupil  W wing (its front edge red)
    """
    h = Hull(5, 4, 6)
    for x in range(5):
        for y in range(5):
            for z in range(6):
                if x in (0, 4) or y in (0, 4) or z in (0, 5):
                    h.block(x, y, z, "metal_panel", COMMANDER_DARK if y == 0 else COMMANDER)

    # The eye: a disc as wide and high as the bow, standing in front of it.
    for x in range(5):
        for y in range(5):
            ring = max(abs(x - 2), abs(y - 2))
            if ring == 2 and abs(x - 2) == 2 and abs(y - 2) == 2:
                continue  # the corners stay off - a round eye, not a square one
            if ring == 1:
                h.block(x, y, 6, "metal_panel", IRIS)
            else:
                h.block(x, y, 6, "light_red")

    # The wings at mid height, narrowing toward the tips; the front edge of each column is red, a red lamp on each tip.
    spans = ((1, 0, 4), (2, 0, 4), (3, 1, 3), (4, 1, 3), (5, 1, 2), (6, 1, 2))
    for out, z0, z1 in spans:
        for x in (-out, 4 + out):
            for z in range(z0, z1 + 1):
                if out == 6 and z == z1:
                    h.block(x, 2, z, "light_red")
                elif z == z1:
                    h.block(x, 2, z, "metal_panel", TRIM)
                else:
                    h.block(x, 2, z, "metal_panel", COMMANDER_DARK if out <= 2 else COMMANDER)

    # A dorsal fin over the rear half.
    for z in (1, 2, 3):
        h.block(2, 5, z, "metal_panel", COMMANDER)
    for z in (1, 2):
        h.block(2, 6, z, "metal_panel", COMMANDER)

    # Four engines: two under the tail, one behind each wing root.
    for x in (1, 3):
        h.block(x, 1, -1, "engine")
    for x in (-1, 5):
        h.block(x, 2, -1, "engine")
    return h


def main() -> None:
    drone().write("ship_guardian_drone")
    ufo().write("ship_guardian_ufo")
    drone_commander().write("ship_guardian_drone_commander")


if __name__ == "__main__":
    main()
