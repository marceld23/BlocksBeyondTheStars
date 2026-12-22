# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the M27 UI icon set (approved batch) via OpenAI images — transparent cyan line icons.

One API call per icon; resumable (existing out/icons/<id>.png are skipped) and tolerant of single
failures. Chosen icons are moved into client/Assets/Resources/icons and logged in NOTICES.md.

Usage:
    uv run gen_icons.py
    uv run gen_icons.py --dry-run
"""
from __future__ import annotations

import argparse
import base64
import os
import sys
import time
from io import BytesIO
from pathlib import Path

from dotenv import load_dotenv

OUT = Path("out/icons")

# The image model. gpt-image-1-mini (every icon of this set up to 2026-11) is retired; gen_item_icons.py moved to
# gpt-image-2.6-sunburst on 2026-12-01 and this set follows (#4471). Override with --model.
MODEL = "gpt-image-2.6-sunburst"
STYLE = ("thin clean glowing cyan lines on a fully transparent background, centered, simple, "
         "flat, sci-fi HUD style, no text, no words, no letters")

ICONS = [
    ("sys_engines", "a rocket engine thruster nozzle with exhaust"),
    ("sys_shields", "a protective shield"),
    ("sys_life", "a heart symbol"),
    ("sys_comms", "an antenna broadcasting radio signal waves"),
    ("sys_nav", "a navigation compass"),
    ("btn_singleplayer", "a planet globe with latitude lines"),
    ("btn_join", "two connected person figures forming a network"),
    ("btn_host", "a server rack with stacked units"),
    ("btn_settings", "a settings gear cog"),
    ("btn_credits", "a five pointed star"),
    ("btn_exit", "a power on off button symbol"),
    ("info_mode", "a 3d cube box"),
    ("info_multiplayer", "a hexagon with three connected dot nodes"),
    ("info_procedural", "a planet with an orbit ring"),
    # Category icons for the Crafting / Tech / Ship menu redesign.
    ("cat_all", "a four square grid of items"),
    ("cat_tools", "a wrench and a screwdriver crossed"),
    ("cat_weapons", "a laser pistol"),
    ("cat_suit", "a space helmet"),
    ("cat_medicine", "a medical cross inside a circle"),
    ("cat_samples", "one short wide laboratory test tube tilted diagonally, filling the whole frame, bold thick lines, half filled with liquid with two big bubbles"),
    ("cat_components", "a microchip circuit board"),
    ("cat_blocks", "a stack of three cubes"),
    ("cat_machines", "a cog wheel with a small lightning bolt at its centre"),
    ("cat_modules", "a hexagonal ship module segment"),
    ("cat_fleet", "two small spaceships side by side"),
    ("cat_buildship", "a rocket with a plus sign"),
    ("cat_tech", "a tech tree of connected nodes"),
    # Semantic icons for the inventory / map / missions / space tabs.
    ("cat_inventory", "a backpack"),
    ("cat_cargo", "a cargo crate box"),
    ("cat_planet", "a ringed planet"),
    ("cat_mission", "a clipboard with a checklist"),
    ("cat_target", "a crosshair target reticle"),
    # World-map marker icons (uGUI icon pass — replace the unicode glyph markers).
    ("map_player", "an upward pointing navigation arrowhead chevron"),
    ("map_ship", "a small spaceship seen from above"),
    ("map_waypoint", "a map waypoint flag on a pin"),
    ("map_beacon", "a radio beacon tower emitting signal arcs"),
    ("map_pad", "a circular landing pad ring with a center dot"),
    ("map_settlement", "a small village hut with a chimney"),
    ("map_ruin", "a broken cracked stone house ruin"),
    ("map_wreck", "a crashed broken spaceship with a bent wing"),
    ("map_station", "an orbital space station hub with a ring"),
    # VEGA ship-AI avatar chip for the companion panel.
    ("icon_vega", "a friendly artificial intelligence core, one glowing ring eye in a rounded housing"),
    # UI layout overhaul (#3662): fixed icon meanings for the menu template, settings categories and editor cards.
    ("btn_back", "a left pointing arrow"),
    ("btn_delete", "a trash bin with a lid"),
    ("btn_continue", "a play triangle inside a circle"),
    ("btn_multiplayer", "three person figures standing together"),
    ("btn_editors", "a pencil crossed with a ruler"),
    ("btn_close", "an X cross mark"),
    ("btn_pause", "two vertical pause bars"),
    ("btn_new", "a plus sign inside a circle"),
    ("btn_dice", "a six sided dice cube showing dots"),
    ("ed_texture", "a paint palette with a brush"),
    ("ed_shape", "a wedge shaped slope block in 3d"),
    ("set_graphics", "a computer monitor showing a mountain landscape"),
    ("set_display", "a screen with four corner brackets of a heads up display"),
    ("set_audio", "a loudspeaker with sound waves"),
    ("set_controls", "a computer keyboard"),
    ("set_pad", "a game controller gamepad"),
    ("set_voice", "a microphone"),
    ("set_access", "a person figure with open arms inside a circle"),
    ("set_language", "a globe with a speech bubble"),
    # Editor shell (#3688): the header actions every editor shares. btn_redo is btn_undo mirrored (no prompt of its own).
    ("btn_save", "a floppy disk save symbol"),
    ("btn_load", "an open folder"),
    ("btn_undo", "a curved arrow that turns back to the left, the undo symbol"),
    ("btn_submit", "a paper plane flying"),
    # In-game postbox (#4471): the feedback dialog's "My reports" tab. Admin mode cue (#4473): the HUD pill.
    ("btn_postbox", "a closed envelope letter"),
    ("hud_invisible", "an eye crossed out by one diagonal slash line"),
]


def main() -> None:
    ap = argparse.ArgumentParser(description="Generate the M27 UI icon set (approved batch).")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--only", default="", help="comma-separated icon ids to generate (default: all)")
    ap.add_argument("--model", default=MODEL, help=f"image model (default {MODEL})")
    args = ap.parse_args()
    if args.only:
        wanted = {x.strip() for x in args.only.split(",") if x.strip()}
        ICONS[:] = [icon for icon in ICONS if icon[0] in wanted]

    print(f"[icons] {len(ICONS)} icons")
    if args.dry_run:
        for i, (sid, desc) in enumerate(ICONS, 1):
            print(f"  {i:2d}. {sid:20s} {desc}")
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
    total = len(ICONS)

    for i, (sid, desc) in enumerate(ICONS, 1):
        out = OUT / f"{sid}.png"
        if out.exists() and out.stat().st_size > 0:
            skipped += 1
            print(f"[{i}/{total}] {sid}: skip (exists)")
            continue

        prompt = f"minimal flat UI line icon of {desc}, {STYLE}"
        ok = False
        for attempt in (1, 2):
            try:
                resp = client.images.generate(
                    model=args.model, prompt=prompt, size="1024x1024",
                    quality="low", n=1, background="transparent")
                raw = base64.b64decode(resp.data[0].b64_json)
                img = Image.open(BytesIO(raw)).convert("RGBA").resize((128, 128), Image.LANCZOS)
                img.save(out)
                done += 1
                ok = True
                print(f"[{i}/{total}] {sid}: ok ({out.stat().st_size} bytes)")
                break
            except Exception as exc:  # noqa: BLE001
                print(f"[{i}/{total}] {sid}: attempt {attempt} failed: {exc}")
                time.sleep(2)

        if not ok:
            failed += 1
            fails.append(sid)

    print(f"\n[icons] done. generated={done} skipped={skipped} failed={failed} of {total}")
    if fails:
        print("[icons] failed: " + ", ".join(fails))


if __name__ == "__main__":
    main()
