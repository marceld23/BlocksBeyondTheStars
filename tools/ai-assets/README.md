# AI asset tools (text → sound / image)

Two small [uv](https://docs.astral.sh/uv/) Python tools that turn a **text description** into a
game asset with AI:

- **`gen_sound.py`** — text → **sound effect** via the **ElevenLabs** text-to-sound-effects API.
- **`gen_music.py`** — text (or a composition plan) → **background-music track** via the **ElevenLabs**
  Music API (#1175); one track per run, instrumental forced, `--make-plan` is free.
- **`gen_image.py`** — text → **image / texture** via the **OpenAI** image API (`gpt-image-1-mini`
  is the cheapest model; the smallest API output is 1024×1024, which we downscale locally).

These produce real assets to replace the game's procedural placeholders (block textures, UI icons,
SFX). Every bundled asset must be recorded in the repo's `NOTICES.md`.

## ⚠️ Generation is non-deterministic — never blindly rebuild existing assets

Generating an image or sound **from a prompt is not reproducible**. The same prompt produces a
**different** result on every run: the OpenAI image API (`client.images.generate`) and the
ElevenLabs sound API take **no seed** — re-running does not recreate an approved asset, it invents
a new one.

**Consequence:** the committed files under `client/Assets/…` (and `data/…`) are the **only** source
of truth. They cannot be "regenerated if missing" — a regenerated file looks/sounds different.

**The trap with the batch generators** (`gen_textures.py`, `gen_icons.py`, `gen_item_icons.py`,
`gen_batch.py`, `gen_creatures.py`, …): they iterate over a built-in list and write into `out/`,
then an `--install` step copies that whole folder into the client. They are *resumable* — they skip
files that already exist **in `out/`** — but `out/` is git-ignored, so it is **empty on a fresh
clone**. Running a batch there regenerates **everything from scratch**, and `--install` would then
**overwrite every already-approved asset** with brand-new random versions.

**Rule when adding ONE new resource:**

1. Generate **only** the new file — prefer the single-file tools (`gen_image.py` / `gen_sound.py`)
   with an explicit `--out`, which touch nothing else.
2. If you must use a batch script, first make sure the existing approved assets are present in `out/`
   (so the resumable skip protects them), or restrict the run to the new key only.
3. `--install` / copy **only the new file** into the client — never blanket-copy `out/` over the
   committed assets.
4. Verify `git status` / `git diff` afterwards: the only changed binaries should be the new
   resource. Any unexpected modified texture/icon/sound means an old asset was regenerated — revert it.

## Cost discipline (important)

- Each tool generates **one file per run** — never a batch. This keeps every paid request visible.
- **Approval before spending:** when Claude wants to generate assets, it will propose the exact
  command(s) and the **estimated cost per file** and wait for your go-ahead, so you can gauge the
  spend before any API call is made. Run them yourself, or approve Claude running them one at a time.
- Keys live only in a local, git-ignored `.env` — they are never committed.

## Setup

```powershell
cd tools/ai-assets
uv sync                      # creates .venv and installs deps from pyproject.toml
Copy-Item .env.example .env  # then paste your keys into .env
```

`.env`:

```
OPENAI_API_KEY=sk-...
ELEVENLABS_API_KEY=...
```

## Usage

Cheap small **texture** (32px pixel-art, downscaled from a 1024 low-quality render ≈ $0.005):

```powershell
uv run gen_image.py --prompt "seamless 32px stone block texture, top-down, grey, pixel art" `
    --out out/stone.png --downscale 32 --nearest
```

A UI **icon** (256px, smooth):

```powershell
uv run gen_image.py --prompt "minimal flat icon of an oxygen tank, single colour, transparent bg" `
    --out out/icon_oxygen.png --downscale 256
```

A short **sound effect**:

```powershell
uv run gen_sound.py --prompt "short mechanical mining drill hitting rock" --out out/mine.mp3 --duration 1.0
```

### `gen_image.py` options

| flag | default | notes |
|---|---|---|
| `--prompt` | (required) | text description |
| `--out` | (required) | output PNG path |
| `--model` | `gpt-image-1-mini` | cheapest model; `gpt-image-2` is the flagship |
| `--quality` | `low` | `low` / `medium` / `high` (cost rises ~5–25×) |
| `--size` | `1024x1024` | `1024x1024` / `1024x1536` / `1536x1024` (non-square ≈ 1.5× cost) |
| `--downscale` | `0` | resize result to N×N px (e.g. 32, 64, 256); 0 keeps full size |
| `--nearest` | off | crisp nearest-neighbour downscale (pixel-art); default is smooth |

Approximate cost is printed before the call (verify at <https://openai.com/api/pricing>).
`gpt-image-1-mini` / `low` / `1024×1024` ≈ **$0.005** per image.

### `gen_sound.py` options

| flag | default | notes |
|---|---|---|
| `--prompt` | (required) | text description of the sound |
| `--out` | (required) | output `.mp3` path |
| `--duration` | `0` | seconds (0.5–30); 0 lets the model choose — keep SFX short |
| `--influence` | `0.3` | `prompt_influence` 0..1 |
| `--loop` | off | seamless loop (`eleven_text_to_sound_v2`) |
| `--model` | `eleven_text_to_sound_v2` | |
| `--format` | `mp3_44100_128` | `output_format` |

ElevenLabs bills sound effects in **credits** (≈ per second of audio) — check your plan.

### `gen_music.py` options (#1175)

| flag | default | notes |
|---|---|---|
| `--prompt` | — | text description of the track; instrumental is forced (one of `--prompt` / `--plan` / `--make-plan`) |
| `--plan` | — | a composition-plan JSON (sections + styles + durations) to render; accepts `--seed` |
| `--make-plan PROMPT` | — | only create a plan from PROMPT and write it to `--plan-out` — **free**, no audio |
| `--out` | (required for audio) | output `.mp3` path |
| `--length` | `0` | seconds (3–600); 0 lets the model choose |
| `--seed` | — | plan mode only (the API rejects a seed with a prompt); seed siblings of one plan form a coherent family |
| `--model` | `music_v1` | |
| `--format` | `mp3_44100_128` | `output_format`; `mp3_44100_192` needs the Creator tier |

Music generation bills **credits per generated second** — listen to a trial track before a batch. The
background-music library lives in `client/Music/` (see `docs/developer/MUSIC_TRACKS.md` for every
track's prompt and its pool).

## Notes

- **Surface forms** (`surface_forms/`): ten seamless height pictures of 2 x 2 m for the near relief of the desktop client on
  Medium and High. `gen_surface_forms.py` is the paid step, `build_surface_forms.py` the free one that writes
  `client/SurfaceForms/form_*.bytes` — see [surface_forms/README.md](surface_forms/README.md).
- Outputs default under `out/` (git-ignored). Move chosen assets into the game (`data/…` or the
  Unity client) deliberately, and log each in `NOTICES.md` with its source + licence/terms.
- The tools never run on import and make **no** network calls unless you invoke them with a prompt.
- **Flora billboard tiles** (#2772/#2773): every non-solid `flora_*` block renders as a cutout cross billboard that roots
  at the tile's bottom row, so a new plant tile is **one plant in side view on pure black** (`ON_BLACK` in
  `gen_textures.py`), not a top-down field of plants on a ground. Pipeline: `uv run gen_textures.py --only <key>` →
  `uv run bundle_textures.py --from-out --only <key>` → add the key to `DARK_GROUND` and `ROOTED` in
  `bake_leaf_alpha.py` → `uv run --no-project --with "pillow>=13" python bake_leaf_alpha.py --key <key>`. The bake cuts the
  black, drops specks and lowers the plant onto the bottom edge; `BlockTileAlphaTests` checks the result. A tile that
  shows one object on a flat *lighter* ground goes into `GROUND_KEY` instead (the darkness cut would invert it). The
  bake's previews land in `out/baked/`, never over the generated images in `out/textures/`.
- **Bio lab symbols** (#3718): `uv run gen_bio_icons.py` makes the whole set — 20 pictograms from the image API (one
  per theme; bold filled white ink, cropped to the ink and centred, so they fill their box alike at 16 px) and 14
  marks drawn with Pillow (substance groups, reactions, the hexagon plate; `--marks-only` needs no API key).
  `--install` copies them to `client/Assets/Resources/icons/bio_*.png` and writes the `.meta` files; `--sheet <png>`
  writes a contact sheet. An existing `out/bio-icons/<id>.png` is kept — delete it to re-roll one icon. Which icon
  stands for what is decided in `Client.Core/BioSymbols.cs`, and a test checks that every name it uses is a file.
- **Energy fence tile** (#3085): the side of a fence segment — rails along the top and bottom edge, cyan beams across, all
  running off the left and right edges — drawn as a rigid cutout cube. Pipeline: `uv run gen_textures.py --only
  energy_fence` → `uv run bundle_textures.py --from-out --only energy_fence` → `uv run --no-project --with "pillow>=13"
  python bake_fence_alpha.py` (cuts the dark glow between the beams per row; `--preview <dir>` writes a PNG).
  `BlockTileAlphaTests` checks rails, beams and the seam. The old pylon picture is the block's own inventory icon
  (`client/Assets/Resources/icons/block_energy_fence.png`).
- **Song Disc icons** (#3363, the Sounders story pack): only `item_song_disc` is generated (`uv run gen_item_icons.py --only
  song_disc`, then copy that ONE file into `client/Assets/Resources/icons/`). The nine named discs are colour variants of
  it — `uv run --no-project --with "pillow>=13" python recolour_song_discs.py [--preview sheet.png]` turns the disc's teal
  glow into each disc's colour (deterministic, no model) and writes `item_song_disc_<name>.png` next to it. A new disc
  (the crossing disc of #3912 was the ninth) is one row in `DISCS` and `--only <name>`, so the other discs' files stay
  untouched.
- **Capsule tank tiles** (#3912): only the sealed `capsule_tank` is generated (`uv run gen_textures.py --only capsule_tank`
  → `uv run bundle_textures.py --from-out --only capsule_tank`). Its opened twin is made from it —
  `uv run --no-project --with "pillow>=13" python open_capsule_tank.py [--preview sheet.png]` turns the frosted window
  into a dark hollow and switches the warning light off (deterministic, no model), so both tiles show the same frame.
  The `sound_block` tile is turned into pure greys by a `POST_PROCESS` step of `gen_textures.py`: its colour is the glow
  the server stamps on each voxel.
- **The figures' cloth** (#4777): `avatar_cloth_body` and `avatar_cloth_arm` are drawn by numbers, no model:
  `uv run --no-project python draw_avatar_cloth.py` (`--check` compares the committed files). Greys only, because the figure's colour
  is multiplied in; the seams must stay few and long, or a shirt reads as a wall.
- **The Sounder world's singing plants** (#3358/#3363: `chime_reed`, `bell_bloom`, `bell_bloom_open`, `harp_vine`,
  `echo_flower`) follow the flora billboard pipeline above although their keys carry no `flora_` prefix: they are listed
  in `FOLIAGE`, `DARK_GROUND` and (all but the hanging harp vine) `ROOTED` of `bake_leaf_alpha.py`.
- **Creature coat tiles** (#2863/#2867): `gen_coat_tiles.py --set patterns|horns [--only k1,k2] [--dry-run]` generates the
  coat pattern masks (`pattern_<name>`: two-tone images turned into seamless binary masks, white = mark) and the horn
  tiles (`horn_<name>`: grey, image y along the horn). The full-size generations stay in `out/creatures/raw/`, so
  `--process-only` re-runs the post-processing for free; `--reroll --only <k>` sets a rejected image aside (at most three
  times per key). Bundle with `uv run bundle_textures.py --creatures --only pattern_<name> horn_<name>`;
  `CreatureCoatTilesTests` checks the result.
- **Seams** (#2860): every `creature_*` tile repeats on its part, so it must wrap without a visible line. `heal_seams.py
  --report` prints each tile's seam ratio (the step across the wrap over the ordinary neighbour step; ≤ 1.3 is required);
  `heal_seams.py --hides` heals the hide tiles above it in place (period alignment for lattices + Moisan's periodic
  decomposition, originals kept in `out/creatures/pre_heal/`), and `heal_seams.py <file>` heals any `.bytes`/PNG tile.
