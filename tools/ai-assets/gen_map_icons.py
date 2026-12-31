# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Regenerate the world-map marker icons (issue #592) as BOLD FILLED WHITE pictograms.

The original `gen_icons.py` map set used the shared "thin glowing cyan lines" style — measured
ink coverage was 1–10 %, which is unreadable at the 24–44 px marker sizes, and the cyan ink
multiplied against `Image.color` tints, destroying the marker colour coding (red pads rendered
grey, amber waypoints rendered green).

This script generates the map set in a bold solid-silhouette style and then **post-processes
every opaque pixel to pure white** (alpha preserved), so a uGUI tint renders exactly the marker
colour no matter what hue the model produced. Resumable like gen_icons.py (existing
out/map-icons/<id>.png are skipped); `--install` copies the results into the client Resources.

Usage (from tools/ai-assets, where .env lives):
    uv run gen_map_icons.py
    uv run gen_map_icons.py --dry-run
    uv run gen_map_icons.py --install [--dest <path-to-client/Assets/Resources/icons>]
    uv run gen_map_icons.py --drawn [--dest ...]     # the markers drawn in code (no key, no model, deterministic)
"""
from __future__ import annotations

import argparse
import base64
import os
import shutil
import sys
import time
from io import BytesIO
from pathlib import Path

from dotenv import load_dotenv

OUT = Path("out/map-icons")
DEFAULT_DEST = Path(__file__).resolve().parents[2] / "client" / "Assets" / "Resources" / "icons"

# Bold-silhouette style: the marker must survive a 24 px draw over noisy terrain, so we ask for
# thick filled shapes, not line art. Colour is irrelevant — post-processing forces white ink.
STYLE = ("bold solid filled flat pictogram, thick heavy silhouette shapes, high ink coverage, "
         "white on a fully transparent background, centered, minimal detail, sci-fi map marker "
         "style, no thin lines, no outline-only shapes, no text, no words, no letters")

ICONS = [
    ("map_player", "an upward pointing navigation arrowhead chevron"),
    ("map_ship", "a small spaceship seen from above"),
    ("map_waypoint", "a map waypoint flag on a pin"),
    ("map_beacon", "a radio beacon tower emitting signal arcs"),
    ("map_pad", "a circular landing pad ring with a center dot"),
    ("map_settlement", "a small village hut with a chimney"),
    ("map_ruin", "a broken cracked stone house ruin"),
    ("map_wreck", "a crashed broken spaceship with a bent wing"),
    ("map_station", "an orbital space station hub with a ring"),
    # New (#592): the player-founded base marker — referenced by WorldMap since the Grundstein
    # feature but the icon never existed, so bases fell back to the ⌂ text glyph.
    ("map_base", "a house on a foundation slab with a flag"),
    # Player map markers (#1217): the 8-icon safe set for named markers. Same bold white style.
    ("map_mark_flag", "a rectangular flag on a short pole"),
    ("map_mark_home", "a simple house with a pitched roof"),
    ("map_mark_ore", "a mining pickaxe crossed over a rock chunk"),
    ("map_mark_danger", "a warning triangle with an exclamation mark"),
    ("map_mark_water", "a large water droplet above two waves"),
    ("map_mark_star", "a five pointed star"),
    ("map_mark_heart", "a heart symbol"),
    ("map_mark_question", "a bold question mark in a circle"),
    # Wilderness folk (#2647): a lodge — a small inhabited hut out in the open land, not a village.
    ("map_lodge", "a small log cabin hut with a pitched roof and a tall pine tree beside it"),
]


SIZE = 128
SS = 4  # supersampling of the drawn markers


def draw_trader():
    """A pair of scales (#4667): a trader's ship on the map and the compass. Bold enough for the compass' 16 px, and nothing
    like the rocket, which stands for the player's own ship alone."""
    from PIL import Image, ImageDraw

    img = Image.new("RGBA", (SIZE * SS, SIZE * SS), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)
    ink = (255, 255, 255, 255)

    def box(x0, y0, x1, y1, r):
        d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], r * SS, fill=ink)

    box(58, 14, 70, 108, 5)     # the post
    box(34, 102, 94, 116, 6)    # the foot
    box(14, 26, 114, 38, 6)     # the beam
    d.ellipse([52 * SS, 8 * SS, 76 * SS, 32 * SS], fill=ink)
    for cx in (28, 100):        # a pan on each side: two strings and a half round bowl
        for end in (cx - 20, cx + 20):
            d.line([(cx * SS, 32 * SS), (end * SS, 66 * SS)], fill=ink, width=6 * SS)
        d.pieslice([(cx - 24) * SS, 42 * SS, (cx + 24) * SS, 90 * SS], 0, 180, fill=ink)
    return img.resize((SIZE, SIZE), Image.LANCZOS)


def draw_robot_camp():
    """A robot's head (#4667): the camp of a hunter shuttle. The danger sign in nearly the same red is a guardian giant."""
    from PIL import Image, ImageDraw

    img = Image.new("RGBA", (SIZE * SS, SIZE * SS), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)
    ink, gap = (255, 255, 255, 255), (255, 255, 255, 0)

    def box(x0, y0, x1, y1, r, fill=ink):
        d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], r * SS, fill=fill)

    def disc(cx, cy, r, fill=ink):
        d.ellipse([(cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS], fill=fill)

    disc(64, 15, 10)             # the aerial
    box(59, 15, 69, 40, 2)
    box(4, 58, 20, 90, 5)        # the ears
    box(108, 58, 124, 90, 5)
    box(18, 36, 110, 116, 14)    # the head
    disc(43, 66, 13, gap)        # two eyes and a mouth, cut out so that they stay at 14 px
    disc(85, 66, 13, gap)
    box(38, 90, 90, 101, 4, gap)
    return img.resize((SIZE, SIZE), Image.LANCZOS)


# The markers drawn in code: plain geometry, the same picture on every run.
def draw_board():
    """A notice board on two posts (#4894): a settlement's mission board. The note on it has lines cut out, so it reads at the
    compass' 15 px and is no house and no flag."""
    from PIL import Image, ImageDraw

    img = Image.new("RGBA", (SIZE * SS, SIZE * SS), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)

    def box(x0, y0, x1, y1, r, fill=(255, 255, 255, 255)):
        d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], r * SS, fill=fill)

    for x in (22, 94):          # the posts
        box(x, 12, x + 12, 118, 4)
    box(8, 22, 120, 88, 8)      # the board
    for y, end in ((35, 98), (51, 98), (67, 72)):  # what is written on it
        box(30, y, end, y + 7, 3, fill=(255, 255, 255, 0))
    return img.resize((SIZE, SIZE), Image.LANCZOS)


DRAWN = {"map_trader": draw_trader, "map_robot_camp": draw_robot_camp, "map_board": draw_board}


def write_drawn(dest: Path) -> None:
    for sid, draw in DRAWN.items():
        img = whiten(draw())
        img.save(dest / f"{sid}.png", optimize=True)
        print(f"[map-icons] drew {sid} (ink {coverage(img):.0%})")


def whiten(img):
    """Force every pixel to pure white ink, preserving alpha — guarantees tintability."""
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            a = px[x, y][3]
            px[x, y] = (255, 255, 255, a)
    return img


def coverage(img) -> float:
    """Fraction of pixels with alpha > 128 — the legibility metric from the #592 analysis."""
    data = img.getdata()
    opaque = sum(1 for p in data if p[3] > 128)
    return opaque / (img.width * img.height)


def main() -> None:
    ap = argparse.ArgumentParser(description="Generate the bold white world-map marker icons (#592).")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--install", action="store_true", help="copy results into the client Resources")
    ap.add_argument("--dest", type=Path, default=DEFAULT_DEST)
    ap.add_argument("--only", nargs="+", metavar="ID",
                    help="generate/install only these icon ids - adding ONE new marker on a fresh checkout "
                         "(out/ is empty there) must not re-roll the approved set")
    ap.add_argument("--drawn", action="store_true", help="only write the markers drawn in code into --dest")
    args = ap.parse_args()
    if args.drawn:
        write_drawn(args.dest)
        return

    icons = ICONS
    if args.only:
        known = {sid for sid, _ in ICONS}
        unknown = [sid for sid in args.only if sid not in known]
        if unknown:
            sys.exit(f"not in ICONS: {', '.join(unknown)} - add them to the manifest first")
        icons = [(sid, desc) for sid, desc in ICONS if sid in args.only]

    print(f"[map-icons] {len(icons)} icons")
    if args.dry_run:
        for i, (sid, desc) in enumerate(icons, 1):
            print(f"  {i:2d}. {sid:16s} {desc}")
        return

    load_dotenv()
    key = os.environ.get("OPENAI_API_KEY")
    if not key:
        sys.exit("OPENAI_API_KEY is not set.")

    from openai import OpenAI
    from PIL import Image

    client = OpenAI(api_key=key)
    OUT.mkdir(parents=True, exist_ok=True)

    done = skipped = failed = 0
    fails: list[str] = []
    total = len(icons)

    for i, (sid, desc) in enumerate(icons, 1):
        out = OUT / f"{sid}.png"
        if out.exists() and out.stat().st_size > 0:
            skipped += 1
            print(f"[{i}/{total}] {sid}: skip (exists)")
            continue

        prompt = f"{desc}, {STYLE}"
        ok = False
        for attempt in (1, 2):
            try:
                resp = client.images.generate(
                    model="gpt-image-1-mini", prompt=prompt, size="1024x1024",
                    quality="low", n=1, background="transparent")
                raw = base64.b64decode(resp.data[0].b64_json)
                img = Image.open(BytesIO(raw)).convert("RGBA").resize((128, 128), Image.LANCZOS)
                img = whiten(img)
                cov = coverage(img)
                img.save(out)
                done += 1
                ok = True
                print(f"[{i}/{total}] {sid}: ok ({out.stat().st_size} bytes, ink {cov:.0%})")
                if cov < 0.10:
                    print(f"[{i}/{total}] {sid}: WARNING ink coverage {cov:.0%} < 10% — "
                          "delete the file and re-run to retry")
                break
            except Exception as exc:  # noqa: BLE001
                print(f"[{i}/{total}] {sid}: attempt {attempt} failed: {exc}")
                time.sleep(2)

        if not ok:
            failed += 1
            fails.append(sid)

    print(f"\n[map-icons] done. generated={done} skipped={skipped} failed={failed} of {total}")
    if fails:
        print("[map-icons] failed: " + ", ".join(fails))

    if args.install and not fails:
        args.dest.mkdir(parents=True, exist_ok=True)
        for sid, _ in icons:
            src = OUT / f"{sid}.png"
            if src.exists():
                shutil.copy2(src, args.dest / f"{sid}.png")
                print(f"[map-icons] installed {sid}.png -> {args.dest}")  # ASCII: cp1252 consoles


if __name__ == "__main__":
    main()
