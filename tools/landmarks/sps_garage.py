"""An old SPS garage (#4504): an abandoned parking lot of the Service where the plan of the Guardian speeder is still found.

A concrete lot with SPS-blue bay lines in front, two burnt-out black speeders standing in their bays, and behind them a
garage hall in the Service's gunmetal (the guide towers' palette) with a wide gate, SPS in blue letters over it and dead
blue lamps under the roof. Inside the hall, a wall with a doorway closes off the back room; there, on the floor, stands
the chest with the Guardian speeder plan (`items=guardian_speeder_plan:1`) and a roll of the garage's own loot table
(`table=sps_garage`). The back room and its doorway are kept, so the ruin pass never buries the chest.

A ruin (`ruin: always`, masonry, light), protected, only on worlds with air, weight 4 (four ordinary landmarks: about one
planet with air in ten has one, Marcel 2026-12-20 — the plan should be found), from terrain
generation 58 (`WorldDescription.SpsGarageGeneration`). No new block.
"""
from __future__ import annotations

from geom import Design, Mat

# The Service's palette (tools/landmarks/_sps_tower_parts.py): gunmetal walls, blue trim; the speeders' near-black.
GUNMETAL, PLATE, SPS_BLUE = 0x3C4652, 0x48515A, 0x3E6A8E
BAY_BLUE = 0x2F6FD6                 # the painted bay lines
SPEEDER_BLACK = 0x16181C            # the Guardian speeder's hull (VehicleVoxels.GuardianHullTint)
SCORCH = 0x2A2622                   # a burnt patch on the lot

LOT = Mat("concrete", tint=0x8A9096)
LINE = Mat("concrete", tint=BAY_BLUE)
BURNT = Mat("concrete", tint=SCORCH)
WALL = Mat("iron_block", tint=GUNMETAL)
TRIM = Mat("iron_block", tint=SPS_BLUE)
ROOF = Mat("iron_block", tint=PLATE)
FLOOR = Mat("concrete", tint=0x6E7378)
HULL = Mat("iron_block", tint=SPEEDER_BLACK)
LAMP_OFF = Mat("light_blue_off")
KEPT_WALL = Mat("iron_block", tint=GUNMETAL, keep=True)

W, L = 34, 32                       # the lot: x 0..33, z 0..31
HX0, HX1, HZ0, HZ1 = 3, 30, 14, 31  # the hall's outer walls
WALL_TOP = 12                       # the walls' top row; the roof lies on row 13
GATE_X0, GATE_X1, GATE_TOP = 10, 23, 5
BACK_Z = 25                         # the back room's front wall
CHEST = (16, 1, 28)


def lot(d: Design) -> None:
    """The concrete lot with four bays painted in blue in front of the hall, and a burnt patch."""
    d.box(0, 0, 0, W - 1, 0, L - 1, LOT)
    for x in (2, 8, 14, 20, 26, 32):            # the bay lines, running toward the hall
        d.box(x, 0, 1, x, 0, 11, LINE)
    d.box(2, 0, 11, 32, 0, 11, LINE)             # the line closing the bays at the back
    d.box(15, 0, 3, 19, 0, 8, BURNT)             # where one of them burnt out


def wrecked_speeder(d: Design, x0: int, z0: int, broken: bool) -> None:
    """A black speeder in its bay (the Guardian speeder's 3 x 2 x 5 hull, bow toward the hall): floor, rails, backrest
    and two dead blue headlights; `broken` = burnt out, one rail and a headlight gone."""
    d.box(x0, 1, z0, x0 + 2, 1, z0 + 4, HULL)                    # the chassis
    for z in range(z0 + 1, z0 + 4):
        d.put(x0, 2, z, HULL)
        if not (broken and z == z0 + 2):
            d.put(x0 + 2, 2, z, HULL)
    d.box(x0, 2, z0, x0 + 2, 2, z0, HULL)                        # the backrest
    d.put(x0, 2, z0 + 4, LAMP_OFF)                                 # the headlights at the bow
    if not broken:
        d.put(x0 + 2, 2, z0 + 4, LAMP_OFF)
    d.put(x0 + 1, 2, z0 + 4, Mat("iron_block", tint=PLATE))       # the laser's mount


def hall(d: Design) -> None:
    """The garage hall: gunmetal walls with a blue band, a flat roof, the gate in front, SPS over it, dead lamps."""
    d.box(HX0, 0, HZ0, HX1, 0, HZ1, FLOOR)
    for y in range(1, WALL_TOP + 1):
        d.shell(HX0, y, HZ0, HX1, y, HZ1, TRIM if y == 6 else WALL)
    d.box(HX0, WALL_TOP + 1, HZ0, HX1, WALL_TOP + 1, HZ1, ROOF)
    for x in range(GATE_X0, GATE_X1 + 1):                            # the wide gate (open, its door long gone)
        for y in range(1, GATE_TOP + 1):
            d.clear(x, y, HZ0)
    width, _ = Design.text_size("SPS")
    d.text("SPS", (HX0 + HX1 + 1 - width) // 2, 7, HZ0, TRIM.with_(tint=BAY_BLUE))
    for x in range(HX0 + 4, HX1 - 2, 6):                             # dead blue lamps under the roof
        for z in (HZ0 + 4, BACK_Z - 3):
            d.put(x, WALL_TOP, z, LAMP_OFF)
    for x in (HX0 + 1, HX1 - 1):                                      # tool racks along the side walls
        d.box(x, 1, HZ0 + 3, x, 3, HZ0 + 8, Mat("iron_wall"))


def back_room(d: Design) -> None:
    """The back room behind an inner wall with a doorway; kept whole, with the chest that holds the plan."""
    for y in range(1, WALL_TOP + 1):
        d.box(HX0 + 1, y, BACK_Z, HX1 - 1, y, BACK_Z, KEPT_WALL)
    for y in range(1, 4):                                              # the doorway, two wide, three high
        d.clear(16, y, BACK_Z)
        d.clear(17, y, BACK_Z)
    d.keep_box(HX0, 0, BACK_Z, HX1, WALL_TOP + 1, HZ1)               # the room's walls, floor and roof never erode
    d.put(HX0 + 2, 4, HZ1 - 1, LAMP_OFF)
    d.put(HX1 - 2, 4, HZ1 - 1, LAMP_OFF)
    d.box(HX0 + 2, 1, HZ1 - 1, HX0 + 4, 1, HZ1 - 1, Mat("wood_crate"))  # old supply crates
    d.chest(*CHEST, items="guardian_speeder_plan:1", table="sps_garage")


def build() -> Design:
    d = Design("sps_garage", "Old SPS Garage", nameKey="landmark.sps_garage.name", minTerrainGeneration=58,
               ruin="always", ruinProfile="masonry", ruinStrength=0.25, protection="protected", requires=["atmosphere"],
               weight=4)
    lot(d)
    wrecked_speeder(d, 4, 3, broken=False)
    wrecked_speeder(d, 22, 4, broken=True)
    hall(d)
    back_room(d)
    return d


if __name__ == "__main__":
    build().write()
