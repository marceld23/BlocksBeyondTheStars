"""Blocks Restaurant: a restaurant shaped like one giant bag of fries (#4216), Blocks King's rival.

An idea and a sketch of the school club. The bag is a carton that flares out as it rises — narrow at the foot, wider at
the top, stepped outward every few rows — painted in teal-and-white stripes with a white lip round its open top. Out of
the opening stands a bundle of giant golden fries, square sticks of clearly different heights (the tallest in the middle).
On the front a navy label carries BLOCKS / RESTAURANT in glowing golden letters, lit by a row of torches, and above the
door a smiling fry with eyes and little arms waves, a block relief. The colours are the bag's own — teal, white, navy and
gold, no real chain's (no red bag, no arches, no "M").

Inside, at ground level, the closed order room behind the sliding front door: a counter of plain blocks with the keeper
behind it (`vendor theme=fries;inside=1` — the closed-room check reaches 24 blocks and 4096 cells, so the room is small),
two tables with benches and two guests, and three order kiosks in a row beside the door with their fronts to the room (a
kiosk sells the keeper's menu without the keeper). A hinged door at the back leads into the dining hall that wraps round
the order room (one more guest there); a spiral stair climbs to the gallery and the top hall, whose ceiling is the bed of
fries. Tables, benches and lanterns on every floor; no working block anywhere — only the kiosks sell, as they should.

Intact (`ruin: never`), protected, only on inhabited worlds with air, from terrain generation 52.
"""
from __future__ import annotations

import blockfont
import shapecode as sc
import solids
from geom import Design, Mat, Mix

CX, CZ = 40, 30                     # the bag's centre column
BAG_TOP = 46                        # the top row of the bag's lip
LIP = 2                             # the white lip: the top two rows
FLOOR2, FLOOR3 = 10, 24             # the floor rows of the gallery and of the top hall
BED0, BED1 = 42, 44                 # the bed of fries: the top hall's ceiling, the fries stand on it
PANEL0, PANEL1 = 26, 44             # the navy label on the front (rows)

TEAL, WHITE, NAVY = 0x17A398, 0xF4F7F5, 0x1D2B57
GOLD, GOLD_LIGHT, GOLD_DARK, CRISP = 0xF2C230, 0xF7D560, 0xE0A82A, 0xC98A1C
WOOD = "wood_planks_light"          # floors
FURNITURE = "wood_planks"           # tables and benches

FRONT_POS_Z = sc.UP_PZ << 8         # a cube with a front: its front looks out of +Z (CubeFacing.Pack)


def hx(y: int) -> int:
    """The bag's half-width (along x) at row y: one wider every four rows."""
    return 25 + y // 4


def hz(y: int) -> int:
    """The bag's half-depth (along z) at row y: one deeper every six rows."""
    return 15 + y // 6


def front_z(y: int) -> int:
    """The z of the front face's outer course at row y (the front looks toward -z)."""
    return CZ - hz(y)


def is_wall(x: int, y: int, z: int) -> bool:
    dx, dz = abs(x - CX), abs(z - CZ)
    return dx <= hx(y) and dz <= hz(y) and (dx >= hx(y) - 1 or dz >= hz(y) - 1)


def wall_cells(y: int) -> set[tuple[int, int, int]]:
    out = set()
    for x in range(CX - hx(y), CX + hx(y) + 1):
        for z in range(CZ - hz(y), CZ + hz(y) + 1):
            if is_wall(x, y, z):
                out.add((x, y, z))
    return out


def inside(y: int, margin: int = 2) -> set[tuple[int, int, int]]:
    """The cells of row y inside the walls (`margin` = the wall thickness)."""
    return {(x, y, z) for x in range(CX - hx(y) + margin, CX + hx(y) - margin + 1)
            for z in range(CZ - hz(y) + margin, CZ + hz(y) - margin + 1)}


# ---------------------------------------------------------------- the bag
def stripe(x: int, y: int, z: int) -> Mat:
    """The bag's skin: teal-and-white stripes four cells wide on the outer course (across x on the front and back,
    across z on the sides), white on the inner course and on the lip."""
    dx, dz = abs(x - CX), abs(z - CZ)
    if y > BAG_TOP - LIP:
        return Mat("concrete", tint=WHITE)
    if dz == hz(y):
        return Mat("concrete", tint=TEAL if ((x - CX + 102) // 4) % 2 == 0 else WHITE)
    if dx == hx(y):
        return Mat("concrete", tint=TEAL if ((z - CZ + 102) // 4) % 2 == 0 else WHITE)
    return Mat("concrete", tint=WHITE)


def bag(d: Design) -> None:
    for y in range(1, BAG_TOP + 1):
        d.fill(wall_cells(y), stripe)
    # The ground floor: teal and white tiles; the walls' foot row is the bag's base.
    tiles = inside(0, margin=0)
    d.fill(tiles, lambda x, y, z: Mat("concrete", tint=TEAL if ((x // 3) + (z // 3)) % 2 == 0 else WHITE))
    d.fill(wall_cells(0), stripe)


def floors(d: Design) -> None:
    d.fill(inside(FLOOR2), Mat(WOOD))
    d.fill(inside(FLOOR3), Mat(WOOD))
    # The bed of fries: golden sticks lying side by side, the top hall's ceiling.
    for y in range(BED0, BED1 + 1):
        d.fill(inside(y), lambda x, y, z: Mat("concrete", tint=GOLD if ((z // 2) + y) % 2 == 0 else GOLD_LIGHT))


def fries(d: Design) -> list[tuple[int, int, int, int]]:
    """The bundle standing out of the opening: square 4 x 4 sticks on a loose grid (a few left out), tallest in the
    middle, each with a crisp tip. Returns (x, z, bottom, top) per stick."""
    sticks = []
    inner_x, inner_z = hx(BAG_TOP) - 2, hz(BAG_TOP) - 2
    for i, x0 in enumerate(range(CX - 31, CX + 30, 6)):
        for k, z0 in enumerate(range(CZ - 19, CZ + 18, 6)):
            if solids.hash01(i, k, 0, 41) < 0.22:
                continue  # a gap in the bundle
            x = x0 + (1 if solids.hash01(i, k, 1, 41) < 0.5 else 0)
            z = z0 + (1 if solids.hash01(i, k, 2, 41) < 0.5 else 0)
            if x + 3 > CX + inner_x or z + 3 > CZ + inner_z:
                x, z = x0, z0
            r = max(abs(x + 1.5 - CX) / inner_x, abs(z + 1.5 - CZ) / inner_z)
            jitter = round(8 * solids.hash01(i, k, 3, 41)) - 4
            top = BED1 + max(6, round(10 + 20 * (1 - r)) + jitter)
            for y in range(BED1 + 1, top + 1):
                for sx in range(4):
                    for sz in range(4):
                        edge = sx in (0, 3) or sz in (0, 3)
                        if not edge and y < top:
                            continue  # hollow: nobody sees the core
                        corner = sx in (0, 3) and sz in (0, 3)
                        tint = CRISP if y == top else GOLD_DARK if corner else GOLD
                        d.put(x + sx, y, z + sz, Mat("concrete", tint=tint))
            sticks.append((x, z, BED1 + 1, top))
    return sticks


# ---------------------------------------------------------------- openings
def windows(d: Design) -> None:
    glass = Mat("glass")
    rows = (range(3, 7), range(FLOOR2 + 3, FLOOR2 + 10), range(FLOOR3 + 4, FLOOR3 + 15))
    for ys in rows:
        for y in ys:
            cells = set()
            for z in range(CZ - 12, CZ + 13, 6):                      # the sides
                for zz in (z, z + 1):
                    cells |= {(CX + s * (hx(y) - k), y, zz) for s in (-1, 1) for k in (0, 1)}
            for x in range(CX - 24, CX + 25, 8):                      # the back
                for xx in (x, x + 1):
                    cells |= {(xx, y, CZ + hz(y) - k) for k in (0, 1)}
            d.fill(cells, glass, where="blocks")
    for y in range(FLOOR2 + 3, FLOOR2 + 10):                          # the gallery's front windows, beside the fry
        cells = {(CX + s * xx, y, front_z(y) + k) for s in (-1, 1) for xx in (15, 16, 22, 23) for k in (0, 1)}
        d.fill(cells, glass, where="blocks")
    for y in (2, 3):                                                  # the order room's front windows
        cells = {(CX + xx, y, front_z(y) + k) for xx in (-8, -7, -6, 7, 8, 9) for k in (0, 1)}
        d.fill(cells, glass, where="blocks")


def front_door(d: Design) -> None:
    """The front door (-z): three wide, four high through the bag's wall, a sliding door in its inner course."""
    z_out = front_z(1)
    for x in range(CX - 1, CX + 2):
        for y in range(1, 5):
            for z in (z_out, z_out + 1):
                d.clear(x, y, z)
    d.door(CX - 1, 1, z_out + 1, "slide")
    for x in range(CX - 1, CX + 2):                                   # a glass transom: the door closes three rows
        d.put(x, 4, z_out + 1, "glass")
    for x in range(CX - 2, CX + 3):                                   # a travertine path to the door
        for z in range(z_out - 3, z_out):
            d.put(x, 0, z, "travertine")


# ---------------------------------------------------------------- inside
def bench_table(d: Design, x: int, y: int, z: int) -> None:
    """A table two cells long (along x) with a bench on each long side, the backrests away from it."""
    for xx in (x, x + 1):
        d.put(xx, y, z, Mat(FURNITURE, shape=sc.pack("table")))
        d.put(xx, y, z - 1, Mat(FURNITURE, shape=sc.pack("bench", sc.yaw_toward(0, -1))))
        d.put(xx, y, z + 1, Mat(FURNITURE, shape=sc.pack("bench", sc.yaw_toward(0, 1))))


def order_room(d: Design) -> None:
    """The closed order room behind the front door: walls, a ceiling, the counter of plain blocks (open at its right end),
    the keeper behind it, two tables with guests, three order kiosks beside the door — and a door at the back into the
    dining hall. Small on purpose: the keeper sells only inside this room."""
    wall = Mat("concrete", tint=WHITE)
    z_front, z_back, z_counter = front_z(1) + 2, CZ + 1, CZ - 5
    for z in range(z_front, z_back + 1):
        for y in range(1, 5):
            for x in (CX - 11, CX + 11):
                d.put(x, y, z, wall)
    for x in range(CX - 11, CX + 12):
        for y in range(1, 5):
            d.put(x, y, z_back, wall)
        for z in range(z_front, z_back + 1):
            d.put(x, 5, z, wall)                                      # the ceiling
    for x in (CX - 1, CX):                                            # the door into the dining hall
        for y in range(1, 4):
            d.clear(x, y, z_back)
    d.door(CX - 1, 1, z_back, "hinge")
    for x in range(CX - 10, CX + 6):                                  # the counter: teal front, white top
        d.put(x, 1, z_counter, Mat("concrete", tint=TEAL))
    for x in range(CX - 8, CX - 3):                                   # behind it: the fryer wall (plain metal panels)
        d.put(x, 1, z_back - 1, "metal_panel")
        d.put(x, 2, z_back - 1, "metal_panel")
    d.vendor(CX, 1, z_counter + 2, "fries", inside=True)
    for x in (CX + 3, CX + 4, CX + 5):                                # three order kiosks, their fronts to the room
        d.put(x, 1, z_front, Mat("order_kiosk", shape=FRONT_POS_Z))
    bench_table(d, CX - 8, 1, z_front + 2)
    bench_table(d, CX - 8, 1, z_front + 6)
    bench_table(d, CX + 7, 1, z_front + 4)
    d.npc(CX - 6, 1, z_front + 2)
    d.npc(CX + 6, 1, z_front + 4)
    for x, z in ((CX - 6, z_front + 4), (CX + 7, z_front + 4), (CX, z_front + 5), (CX - 5, z_back - 2), (CX + 5, z_back - 2)):
        d.put(x, 4, z, "lantern")


def furnish(d: Design) -> None:
    """Tables, benches and lanterns in the dining hall round the order room, on the gallery and in the top hall; a third
    guest in the dining hall."""
    for x, z in ((-20, -10), (-20, -3), (-20, 4), (-20, 10), (-8, 7), (2, 9), (16, -10), (16, -4)):
        bench_table(d, CX + x, 1, CZ + z)
    d.npc(CX - 17, 1, CZ - 3)
    for x, z in ((-20, -10), (-20, -2), (-20, 6), (-9, -8), (-9, 2), (1, -8), (1, 2), (-4, 11), (10, -10), (22, -10)):
        bench_table(d, CX + x, FLOOR2 + 1, CZ + z)
    for x, z in ((-24, -12), (-24, 0), (-24, 12), (-12, -6), (-12, 6), (0, -6), (0, 6), (-4, 15), (12, -12), (24, -12)):
        bench_table(d, CX + x, FLOOR3 + 1, CZ + z)
    for y, xs, zs in ((FLOOR2 - 1, range(-20, 21, 10), (-11, 0, 11)), (FLOOR3 - 1, range(-24, 25, 12), (-12, 0, 12)),
                      (BED0 - 1, range(-24, 25, 12), (-14, 0, 14))):
        for x in xs:
            for z in zs:
                if not (abs(x - 16) <= 6 and abs(z - 7) <= 6) and not (abs(x) <= 12 and z < 2 and y < FLOOR2):
                    d.put(CX + x, y, CZ + z, "lantern")


def stair(d: Design) -> None:
    """A spiral stair in the back right corner from the ground floor through the gallery to the top hall."""
    sx, sz = CX + 16, CZ + 7
    d.spiral_stair(sx, sz, 1, FLOOR3, 1.5, 4.6, Mat(WOOD), steps_per_turn=16, newel=Mat("wood_log"))
    for x, z in solids.disc(sx, sz, 1.5):                             # the newel stops at the top hall's floor
        for y in range(FLOOR3 + 1, FLOOR3 + 4):
            d.clear(x, y, z)


# ---------------------------------------------------------------- the front: mascot and label
def mascot(d: Design) -> None:
    """A smiling fry above the door, a relief one cell in front of the wall: a golden body with a crisp top, two eyes,
    a smile, little arms raised with white gloves, legs and shoes."""
    gold, crisp, white, navy = (Mat("concrete", tint=t) for t in (GOLD, CRISP, WHITE, NAVY))
    art: dict[tuple[int, int], Mat] = {}
    for y in range(8, 23):
        for x in range(-4, 5):
            if y == 22 and abs(x) == 4:
                continue                                              # a rounded top
            art[(x, y)] = crisp if y >= 21 else gold
    for s in (-1, 1):
        for y in (16, 17, 18):                                        # the eyes: white, a navy pupil inside and low
            art[(3 * s, y)] = white
            art[(2 * s, y)] = navy if y < 18 else white
        art[(3 * s, 14)] = navy                                       # the smile's corners
        for x, y in ((5, 13), (6, 14), (7, 15)):                      # the arms, raised
            art[(x * s, y)] = navy
        art[(8 * s, 16)] = white                                      # the gloves
        art[(8 * s, 17)] = white
        art[(7 * s, 16)] = white
        art[(2 * s, 7)] = navy                                        # the legs
        art[(2 * s, 6)] = navy                                        # and the shoes
        art[(3 * s, 6)] = navy
    for x in range(-2, 3):
        art[(x, 13)] = navy                                           # the smile
    for (x, y), m in art.items():
        d.put(CX + x, y, front_z(y) - 1, m)


def label(d: Design) -> None:
    """The navy label on the front with a white rim, BLOCKS / RESTAURANT in glowing golden letters set into it, and a row
    of torches under it that lights it at night."""
    for y in range(PANEL0, PANEL1 + 1):
        z = front_z(y)
        edge = hx(y) - 1
        for x in range(CX - edge, CX + edge + 1):
            rim = y in (PANEL0, PANEL1) or abs(x - CX) == edge
            d.put(x, y, z, Mat("concrete", tint=WHITE if rim else NAVY))
    letters = Mat("concrete", tint=GOLD_LIGHT, glow=0xFFD24A)
    for word, base in (("BLOCKS", 37), ("RESTAURANT", 28)):
        width = blockfont.line_width(word)
        x0 = CX - width // 2
        for col, row in blockfont.ink(word):
            y = base + blockfont.HEIGHT - 1 - row
            d.put(x0 + col, y, front_z(y), letters)
    y = PANEL0 - 1
    for x in range(CX - 28, CX + 29, 7):
        d.put(x, y, front_z(y) - 1, "torch")


def build() -> Design:
    d = Design("blocks_restaurant", "Blocks Restaurant", nameKey="landmark.blocks_restaurant.name", minTerrainGeneration=52,
               ruin="never", protected=True, protection="protected", requires=["atmosphere", "inhabited"], weight=1)
    bag(d)
    floors(d)
    windows(d)
    front_door(d)
    order_room(d)
    furnish(d)
    stair(d)
    fries(d)
    mascot(d)
    label(d)
    d.normalize()
    return d


if __name__ == "__main__":
    build().write()
