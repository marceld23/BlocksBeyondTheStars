# Surface forms (2026-12)

Ten seamless pictures of pure **form** (bright = high) for the ground, rock, bark and wood up close on the desktop client's
Medium and High presets. Colour never comes from them: it stays with the block and the world.

| Layer | File | What |
| --- | --- | --- |
| 0 | `form_sand` | wind ripples |
| 1 | `form_earth` | crumbly clods, a few stones |
| 2 | `form_rock` | broken plates with cracks |
| 3 | `form_layered_rock` | layers of a cliff, running left to right |
| 4 | `form_coarse_rock` | blunt humps, hollows, pores |
| 5 | `form_snow` | wind-packed drifts with a thin crust |
| 6 | `form_ice` | nearly flat, hairline cracks, shallow dimples |
| 7 | `form_crystal` | large flat facets with bevelled edges (calculated) |
| 8 | `form_bark` | ridges running bottom to top |
| 9 | `form_wood` | grain running left to right, small knots |

**Format** (`client/SurfaceForms/form_*.bytes`): 512 x 512 bytes, no header, **bottom row first**, 0 = lowest, 255 = highest,
a patch of 2 x 2 m that wraps on both axes. How high a form stands is a number of the game, not of the picture; the mean
differs per form.

**Where they ship.** The files live outside `client/Assets/` on purpose: as a `Resources` asset they would be part of the data
file every browser visitor downloads. `scripts/sync-client-libs.{ps1,sh}` copy them to the git-ignored
`client/Assets/StreamingAssets/surface_forms/`, and `BuildScript` removes that folder from a WebGL build, which never reads it.

## Steps

Run from the repository root.

1. `uv run --project tools/ai-assets python tools/ai-assets/surface_forms/gen_surface_forms.py --dry-run` shows the prompts;
   without `--dry-run` it **costs money** and is not reproducible. The raw pictures go to
   `tools/ai-assets/out/surface_forms/raw/` (git-ignored); one that exists is never made again. The set used eleven calls of
   `gpt-image-2.6-sunburst` at quality `medium`; two crystal pictures were not used.
2. `uv run --project tools/ai-assets --with numpy --with scipy python tools/ai-assets/surface_forms/build_surface_forms.py`
   (free) makes the shipped files from the raw pictures. `--sheets <folder>` also writes a picture of every form, tiled
   4 x 4 and lit, for looking at it. The printed numbers: `seam` the border step in ordinary steps, `steep faces` how the
   steepest faces are shared between both directions, `slow patches` how much of the height is large light and dark areas.

The committed `.bytes` are the source of truth: without the raw pictures only `--only crystal` can be built again.
`SurfaceFormFilesTests` pins the ten files (size, wrap, slopes, range).

What the pictures needed: the model's borders do not quite fit; its grain is about one level, which is a rough surface once a
slope is read from it; and one bright plate or dark hole shows the repetition from afar, so the slow patches are eased.
Sand, snow and layered rock keep more steep faces on one side than on the other: that is the lee side of a ripple or
the lip of a layer, not painted light. The mean slope of a form that wraps is zero.
