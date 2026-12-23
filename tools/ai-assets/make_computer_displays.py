# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Draws the four displays of the holo computer (#4583): the block tiles holo_computer, _lava, _paint and _gpt.

Each is one 64 x 64 picture that the device form shows whole on its glowing screen. They are drawn by rule (no model, no
cost), pixel by pixel with a small pixel font, so the two names stay readable at this size:

    holo_computer        the title "Blocks Beyond the Stars" over a planet and stars
    holo_computer_lava   a jump game: stepping stones over lava, a small figure in mid-jump, hearts (no text)
    holo_computer_paint  a painting program: tools and colours at the side, a landscape on the canvas (no text)
    holo_computer_gpt    a chat with "Space GPT": the name, a small robot, speech bubbles

Dark glass with cyan light, like the ship's cockpit. Raw 64 x 64 RGBA, rows bottom-up, like every tile.

    uv run --project tools/ai-assets python tools/ai-assets/make_computer_displays.py [--no-bundle]
"""
from __future__ import annotations

import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
DEST = HERE.parents[1] / "client" / "Assets" / "Resources" / "textures"
OUT = HERE / "out" / "computer_displays"
SIZE = 64

NIGHT, DEEP, CYAN, PALE, ORANGE = (8, 14, 34), (14, 28, 58), (70, 214, 240), (214, 244, 255), (255, 158, 56)

FONT = {
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110", "E": "111100110100111",
    "G": "011100101101011", "H": "101101111101101", "K": "101101110101101", "L": "100100100100111", "N": "110101101101101",
    "O": "010101101101010", "P": "110101110100100", "R": "110101110101101", "S": "011100010001110", "T": "111010010010010",
    "Y": "101101010010010",
}


def text(d: ImageDraw.ImageDraw, x: int, y: int, word: str, colour, scale: int = 1) -> None:
    for letter in word:
        for i, bit in enumerate(FONT[letter]):
            if bit == "1":
                px, py = x + (i % 3) * scale, y + (i // 3) * scale
                d.rectangle((px, py, px + scale - 1, py + scale - 1), fill=colour)
        x += 4 * scale


def width(word: str, scale: int) -> int:
    return (4 * len(word) - 1) * scale


def centred(d: ImageDraw.ImageDraw, y: int, word: str, colour, scale: int) -> None:
    text(d, (SIZE - width(word, scale)) // 2, y, word, colour, scale)


def screen(top, bottom) -> tuple[Image.Image, ImageDraw.ImageDraw]:
    """A display's ground: a soft vertical blend."""
    img = Image.new("RGB", (SIZE, SIZE))
    d = ImageDraw.Draw(img)
    for y in range(SIZE):
        t = y / (SIZE - 1)
        d.line((0, y, SIZE - 1, y), fill=tuple(round(a + (b - a) * t) for a, b in zip(top, bottom)))
    return img, d


def frame(d: ImageDraw.ImageDraw, colour=CYAN) -> None:
    """The hologram's edge: a thin line with open corners."""
    for a, b in (((4, 0), (59, 0)), ((4, 63), (59, 63)), ((0, 4), (0, 59)), ((63, 4), (63, 59))):
        d.line((*a, *b), fill=colour)


def title() -> Image.Image:
    img, d = screen(NIGHT, DEEP)
    rng = random.Random(4583)
    for _ in range(26):
        d.point((rng.randrange(2, 62), rng.randrange(2, 62)), fill=rng.choice((PALE, (120, 160, 210), CYAN)))
    d.ellipse((40, 44, 72, 76), fill=(34, 92, 140))
    d.ellipse((43, 47, 66, 70), fill=(48, 124, 170))
    centred(d, 6, "BLOCKS", PALE, 2)
    centred(d, 19, "BEYOND", CYAN, 2)
    centred(d, 32, "THE", PALE, 1)
    centred(d, 40, "STARS", ORANGE, 2)
    d.rectangle((8, 55, 13, 60), fill=ORANGE)                     # three small blocks at the foot
    d.rectangle((15, 55, 20, 60), fill=CYAN)
    d.rectangle((22, 55, 27, 60), fill=(120, 210, 110))
    frame(d)
    return img


def lava() -> Image.Image:
    img, d = screen((38, 16, 44), (96, 30, 30))
    d.rectangle((1, 48, 62, 62), fill=(232, 88, 24))
    for x in range(1, 63):
        crest = 47 + (0, 1, 1, 0, -1, -1)[x // 3 % 6]
        d.line((x, crest, x, crest + 2), fill=(255, 196, 64))
    for x, y in ((9, 55), (24, 58), (38, 54), (52, 57), (16, 60), (46, 60)):
        d.rectangle((x, y, x + 3, y + 1), fill=(255, 150, 44))
    for x, y, w in ((3, 38, 14), (25, 32, 12), (46, 24, 14)):     # the stepping stones
        d.rectangle((x, y, x + w, y + 5), fill=(120, 126, 142))
        d.line((x, y, x + w, y), fill=(178, 186, 202))
        d.line((x, y + 5, x + w, y + 5), fill=(74, 78, 92))
    d.rectangle((19, 16, 23, 20), fill=(255, 214, 170))           # the figure in mid-jump
    d.rectangle((18, 21, 24, 27), fill=CYAN)
    d.line((15, 19, 17, 22), fill=(255, 214, 170))
    d.line((25, 22, 27, 19), fill=(255, 214, 170))
    d.line((18, 28, 15, 30), fill=(60, 80, 150), width=2)
    d.line((24, 28, 27, 29), fill=(60, 80, 150), width=2)
    d.rectangle((52, 14, 53, 23), fill=PALE)                      # the flag on the last stone
    d.polygon(((54, 14), (60, 17), (54, 20)), fill=(120, 220, 110))
    for i in range(3):                                            # three hearts
        x = 5 + i * 9
        d.rectangle((x, 5, x + 1, 7), fill=(255, 84, 104))
        d.rectangle((x + 4, 5, x + 5, 7), fill=(255, 84, 104))
        d.rectangle((x, 6, x + 5, 8), fill=(255, 84, 104))
        d.rectangle((x + 1, 9, x + 4, 9), fill=(255, 84, 104))
        d.rectangle((x + 2, 10, x + 3, 10), fill=(255, 84, 104))
    frame(d, ORANGE)
    return img


def paint() -> Image.Image:
    img, d = screen(DEEP, NIGHT)
    for i, colour in enumerate(((240, 84, 84), (255, 170, 60), (250, 224, 90), (110, 206, 110), (84, 170, 240), (176, 116, 224))):
        d.rectangle((4, 5 + i * 9, 10, 11 + i * 9), fill=colour)
    d.rectangle((3, 40, 11, 48), outline=PALE)                    # the chosen colour
    d.rectangle((15, 5, 59, 50), fill=(250, 248, 240))            # the canvas
    d.rectangle((15, 5, 59, 30), fill=(150, 212, 246))
    d.ellipse((46, 8, 55, 17), fill=(255, 206, 70))
    d.polygon(((18, 34), (30, 16), (42, 34)), fill=(142, 120, 190))
    d.polygon(((34, 34), (45, 21), (57, 34)), fill=(112, 96, 168))
    d.rectangle((15, 31, 59, 50), fill=(118, 200, 104))
    d.ellipse((36, 38, 55, 46), fill=(84, 160, 232))
    d.rectangle((23, 34, 25, 42), fill=(140, 92, 56))
    d.ellipse((18, 25, 30, 36), fill=(66, 150, 76))
    d.line((57, 58, 47, 48), fill=(196, 138, 74), width=2)        # the brush
    d.rectangle((45, 45, 48, 48), fill=(240, 84, 84))
    for i in range(3):                                            # brush sizes
        d.ellipse((18 + i * 9, 57 - i, 20 + i * 11, 59 + i), fill=PALE)
    frame(d)
    return img


def gpt() -> Image.Image:
    img, d = screen((10, 30, 40), NIGHT)
    text(d, 4, 4, "SPACE", PALE, 2)
    text(d, 4, 16, "GPT", (108, 236, 190), 2)
    d.rectangle((47, 5, 59, 16), fill=(190, 206, 222))            # a small robot
    d.rectangle((49, 8, 57, 13), fill=NIGHT)
    d.rectangle((50, 9, 51, 11), fill=CYAN)
    d.rectangle((55, 9, 56, 11), fill=CYAN)
    d.line((53, 1, 53, 4), fill=(190, 206, 222))
    d.point((53, 1), fill=ORANGE)
    d.rounded_rectangle((20, 29, 59, 38), 2, fill=(46, 96, 168))  # the question
    d.line((24, 32, 52, 32), fill=PALE)
    d.line((24, 35, 44, 35), fill=PALE)
    d.rounded_rectangle((4, 41, 46, 53), 2, fill=(28, 74, 78))    # the answer
    d.line((8, 44, 40, 44), fill=(160, 244, 214))
    d.line((8, 47, 42, 47), fill=(160, 244, 214))
    d.line((8, 50, 30, 50), fill=(160, 244, 214))
    d.rectangle((4, 56, 59, 60), outline=(70, 130, 150))          # the input line with its cursor
    d.line((7, 58, 9, 58), fill=PALE)
    frame(d, (108, 236, 190))
    return img


DISPLAYS = {"holo_computer": title, "holo_computer_lava": lava, "holo_computer_paint": paint, "holo_computer_gpt": gpt}


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    for key, draw in DISPLAYS.items():
        img = draw()
        img.save(OUT / f"{key}.png")
        if "--no-bundle" not in sys.argv:
            data = img.convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM).tobytes()
            assert len(data) == SIZE * SIZE * 4
            (DEST / f"{key}.bytes").write_bytes(data)
            print("bundled", key)


if __name__ == "__main__":
    main()
