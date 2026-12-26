# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Step 1 (PAID): generates the raw grey pictures of the surface forms with the OpenAI image API.

They go to tools/ai-assets/out/surface_forms/raw/ (git-ignored), never into the game; build_surface_forms.py turns them
into the shipped files. A picture that exists is never generated again (no second bill, nothing overwritten). Image
generation costs money and is not reproducible; no build and no test runs this.

Run from the repository root (the key is read from tools/ai-assets/.env):
    uv run --project tools/ai-assets python tools/ai-assets/surface_forms/gen_surface_forms.py \
        --only sand,rock [--model gpt-image-2.6-sunburst] [--quality medium] [--dry-run]
"""
from __future__ import annotations

import argparse
import base64
import os
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
RAW = REPO / "tools" / "ai-assets" / "out" / "surface_forms" / "raw"

STYLE = (
    "A greyscale height map for a stylised 3D game, seen exactly from straight above: white is the highest "
    "point, black the lowest, every grey a height in between. Only height, no lighting, no shadows, no "
    "highlights, no colour, no outlines, no text. Clean, softly sculpted shapes with crisp but slightly "
    "rounded edges, as if modelled by hand, large calm forms first and a little fine detail on them, no "
    "photographic noise. The surface fills the whole picture edge to edge, evenly all over, without a centre, "
    "a frame or one form that stands out. A seamless tileable texture whose left and right and whose top and "
    "bottom edges fit together. The picture shows an area of two by two metres. The surface is ")

# The prompts of the shipped pictures (2026-12-25), word for word.
FORMS: dict[str, str] = {
    "sand": (
        "dry desert sand: broad, gently winding wind ripples of uneven spacing that fork and fade out into "
        "smooth patches, with a very few small half-buried pebbles"),
    "earth": (
        "dry garden earth: soft low humps with crumbly clods from the size of a thumb to the size of a fist, "
        "dark gaps between the clods, a few small rounded stones, some smoother trodden places in between"),
    "rock": (
        "natural rock: large, flat, irregular chipped plates at slightly different heights with bevelled "
        "broken edges, some thin branching cracks between them and a few small chips"),
    "layered_rock": (
        "the side of a cliff of layered sandstone, seen straight from the front: horizontal layers of uneven "
        "thickness that run through from the left to the right edge, each standing out a little more or less "
        "than the next, with worn rounded lips, thin shadow-free grooves between them and a few short vertical"
        " breaks"),
    "coarse_rock": (
        "massive volcanic rock: broad, shallow, rounded hollows and blunt humps like hammered stone, some "
        "larger chipped flat faces with soft edges, a few small pores in groups, hardly any cracks"),
    "snow": (
        "wind-packed snow: very soft, low overlapping drifts with a delicate thin crust that breaks off in a "
        "few curved, shallow steps, otherwise smooth"),
    "ice": (
        "the surface of thick natural ice: almost flat and very smooth, crossed by a few long, thin, gently "
        "curved cracks that branch, two or three very low pressure ridges and some shallow, wide melted "
        "dimples"),
    "bark": (
        "the bark of an old tree, seen straight from the front: long vertical ridges that split and join "
        "again, with deep narrow furrows between them, each ridge broken across into long plates, all ridges "
        "running from the bottom edge to the top edge"),
    "wood": (
        "a planed wooden surface without any joints between boards, with the grain running horizontally from "
        "the left to the right edge: long, gently wavy raised and sunken fibres of different widths, two or "
        "three small knots around which the fibres bend, very low relief"),
}

# Tried and not used: the crystal is calculated (build_surface_forms.py), because no picture had truly flat facets.
# Only generated when named with --only.
TRIED: dict[str, str] = {
    "crystal_unused_small_facets": (
        "a crust of crystal: tightly packed, low, angular facets of different sizes, each one a flat tilted "
        "plane with straight sharp ridges between them, a few long prisms lying among them"),
    "crystal_unused_large_facets": (
        "a calm crust of crystal: a few very large, broad, flat facets, each about half a metre to one metre "
        "wide, tilted only slightly against each other, that meet in long straight ridges and shallow bevelled"
        " steps; only here and there a small facet; within one facet the height changes evenly from one side "
        "to the other"),
}


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", default=None, help="comma-separated forms (default: the nine that ship)")
    ap.add_argument("--model", default="gpt-image-2.6-sunburst")
    ap.add_argument("--quality", default="medium")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    prompts = {**FORMS, **TRIED}
    keys = [k.strip() for k in args.only.split(",")] if args.only else list(FORMS)
    unknown = [k for k in keys if k not in prompts]
    if unknown:
        sys.exit("unknown form: " + ", ".join(unknown))
    missing = [k for k in keys if not (RAW / f"{k}.png").exists()]
    print(f"[forms] {len(missing)} to generate, {len(keys) - len(missing)} exist, model {args.model}, quality {args.quality}")
    if args.dry_run:
        for k in missing:
            print(f"  {k}: {STYLE}{prompts[k]}.")
        return
    if not missing:
        return

    from dotenv import load_dotenv
    load_dotenv(REPO / "tools" / "ai-assets" / ".env")
    key = os.environ.get("OPENAI_API_KEY")
    if not key:
        sys.exit("OPENAI_API_KEY is not set.")

    from openai import OpenAI
    client = OpenAI(api_key=key)
    RAW.mkdir(parents=True, exist_ok=True)
    for k in missing:
        resp = client.images.generate(model=args.model, prompt=f"{STYLE}{prompts[k]}.", size="1024x1024",
                                      quality=args.quality, n=1, background="opaque")
        (RAW / f"{k}.png").write_bytes(base64.b64decode(resp.data[0].b64_json))
        usage = getattr(resp, "usage", None)
        print(f"  {k}: ok" + (f", tokens {usage.input_tokens}+{usage.output_tokens}" if usage else ""))


if __name__ == "__main__":
    main()
