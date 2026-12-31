# Art Bible — Blocks Beyond the Stars

Status: **normative.** The single style reference for any visual work (blocks, ships, planets, UI,
effects). Written from code truth — constants are quoted with their source so this document stays
verifiable. Related: [PROFESSIONAL_LOOK_GAP_ANALYSIS.md](PROFESSIONAL_LOOK_GAP_ANALYSIS.md),
[ADVANCED_GRAPHICS.md](ADVANCED_GRAPHICS.md), [UI_AND_RENDER_CONCEPT.md](UI_AND_RENDER_CONCEPT.md).

## 1. Art direction in one sentence

> **A colorful block-based space exploration game with modular starships, readable voxel worlds,
> cinematic sci-fi lighting, glowing technology, atmospheric planets and clean holographic UI.**

Stylized voxel sci-fi: **blocky stays, cheap doesn't.** Readable and friendly over photoreal
(father-son audience); "schick" through light, materials, atmosphere and feedback — and geometric detail only
inside a block's cell (rule 1).

## 2. Hard style rules

1. **Block-based forms.** Large shapes are voxels; detail comes from texture (seams, rivets,
   grain), per-block PBR params (gloss/metal/emission) and the Sobel-derived normal atlas. Small geometry stays
   **inside a block's cell** and never changes what the block is (collision, mining, data): the game look of 2026-11-22
   adds plant bodies, micro-block crowns, grass clumps, fur and feathers on the desktop presets that can carry them, and
   devices drawn as forms inside their cube ([LOOK.md](LOOK.md)).
2. **No photorealism, no cheap pixel look.** 64×64 tiles, point-filtered, in the **calm style**: soft forms with a
   deliberately weak pattern, while the light draws the rest — relief, fine grain, a rounded edge where a block ends and
   a soft crease where it meets the next ([LOOK.md](LOOK.md) §3–§4). Creases are strongest on natural ground, faint on
   worked material and absent on ice and crystal. Materials differ by gloss, not by busier tiles: metal and polished
   stone mirror sky and ground, soil and grass stay matt. Tiles the atlas paints in code (`BlockTextureAtlas.PaintTile`)
   and animated tiles are calmed toward their mean colour so they sit with the redrawn set. A tile that becomes a piece
   of a larger built object shows no whole object and no seam per block; a tile used on a formed device keeps its
   pattern on the micro-cube raster (one eighth of a block = 8 texels) or has no motif — a picture of a whole object
   belongs only on a whole face.
   The desktop on Medium and High adds a **surface form** up close: ten seamless height pictures of 2 x 2 m
   (`client/SurfaceForms/form_*.bytes`, made by `tools/ai-assets/surface_forms`) that carry form only — ripples, plates,
   drifts, facets, grain. Large calm shapes first; no colour, no painted light, no spot that shows the repetition.
3. **Glass is milky/frosted, never clear** — base `(0.82, 0.91, 0.95)`, you can tell it's glass
   (`BlockTextureAtlas.BaseColor`, project rule). Frosted, not opaque: the transparent shader draws a plain pane at
   alpha 0.58 with a light white frost (+0.10 × light), so shapes behind it show through (#4041). By day it is teal and
   a little darker from outside, for there is a room behind it; at night a pane with a lamp behind it glows in the
   lamp's colour. Two deliberate exceptions: the rarer, blueprint-gated **`glass_clear`** (#1274) for cockpit canopies
   and observation domes, a faint look-through pane the transparent shader picks out by a `-1` in `TEXCOORD2.x`; and the
   panes of a **parked ship seen from inside**, which are clear, so the world outside is not a coloured fog
   ([LOOK.md](LOOK.md) §15). A dyed or painted pane keeps its own look.
4. **Everything is code-built.** No scene authoring, no prefabs, no Shader Graph; hand-written
   dual-pipeline shaders, force-included in GraphicsSettings.
5. **Linear color space** with sRGB-authored constants converted at the script→shader boundary via
   `ShaderColor.Srgb()` — never upload an authored colour raw, never wrap engine-managed colour
   properties (Light, RenderSettings, camera background, uGUI, URP colorFilter).
6. **Bilingual** (DE+EN) for every player-facing string; avionics abbreviations (SPD/THR/HDG) are
   the one sanctioned exception.
7. **Preset-gated effects.** Anything expensive scales over Potato/Low/Medium/High; comfort
   effects honour `ReducedEffects` (and `UiKit.ReducedMotion`), camera motion honours
   `CameraMotion`. Desktop High may go beyond what the browser can, Potato must run on slow devices, the browser build
   stays, and every visual feature names what High, Medium, Low/Potato and the browser get
   ([ADR 0021](adr/0021-graphics-tiers-desktop-high-potato-browser.md)).
8. **Bodies are jointed cubes.** Anything alive — the player avatar, remote players, NPCs, creatures — is built from
   cuboids on pivots and animated procedurally: limbs bend at a knee/elbow, feet are flat soles that stay level, soft
   parts (tails, tentacles, necks, trunks) are chains that lag the body. No skinned meshes, no imported clips, no
   Mecanim. Joints are cubes too — a sphere joint would read as a different material language. See
   [CREATURE_RIG.md](CREATURE_RIG.md). The cuboids have rounded edges near the camera (avatars and tools on every preset
   but Potato, creatures on desktop Medium/High) and show their plain cube farther out; fur and feathers are geometry on
   the standard build; armour, tools, scales, chitin and horn shine by their material on desktop Medium/High, fur, skin
   and cloth stay matt ([LOOK.md](LOOK.md) §7–§8). The medusa is a deliberate exception: a see-through bell over an
   opaque, glowing heart.

## 3. Color palette

UI system (`UiKit.cs`):

| Name | Value | Use |
|---|---|---|
| UI Cyan | `(0.40, 0.82, 1.00)` | primary accent, borders, highlights |
| Deep Navy panel | `(0.05, 0.12, 0.24, 0.80)` | translucent panel fill |
| Soft White text | `(0.86, 0.93, 1.00)` | body text |
| Success green | `UiKit.Ok` | craft ready, confirmations |
| Health red / Oxygen cyan / Energy amber / Hunger orange | vitals bars | semantic, never reused decoratively |
| Warning Orange | `(1, ~0.6, 0.2)` family | sparks, hazards, engine glow |
| Hazard Red | `(1, 0.12–0.2, 0.08–0.2)` | damage flash, emergency light |

World/tech accents: Engine Blue `(0.5–0.65, 0.85, 1)` (exhaust, energy doors, hatch beacon; near a white-hot core in
the engine itself), Alien Green (lab screens `(0.35, 1, 0.6)`), Crystal Purple `(0.8, 0.7, 1)` (crystal worlds),
Crystal Turquoise `(0.51, 0.74, 0.77)` (the light of the crystal block, the hue of its tile), Space Black
`(0.01, 0.01, 0.03)` (airless sky), Space Blue `(0.02, 0.03, 0.06)` (the void in flight — a deep blue, never black —
under a nebula in one of eight sets of hues per star system).

Light has its own colours ([LOOK.md](LOOK.md) §1), and **light and shade always differ in hue**:

| Light | Colour | Source |
|---|---|---|
| Sunlight | the star's light through a gold of `(1, 0.57, 0.26)` (linear) | `Sky.GoldenLight` |
| Open shade | the sky's own hue; its counter colour where star and sky share a hue; never led by green | `Sky.ShadeHue` |
| Moonlight | a cool blue, `(0.60, 1.00, 1.95)` at equal brightness (linear) | `Sky.MoonLight` |
| Snow and ice worlds | blue-white instead of gold, `(0.78, 1.00, 1.42)` (linear) | `Sky.ColdWorld` |
| Lamps | gold to the rim of their pool, never red | `BbtsLampHue` |
| Lava | orange at its foot, red above; black rock beside it blue-grey charcoal, never a black hole | [LOOK.md](LOOK.md) §22 |

## 4. Planet identity (data-driven)

Every planet type owns a mood — sky + fog follow the system **sun colour** (a red star tints its worlds; the star ramp
runs blue → blue-white → white → sun-like → yellow → orange → red-orange → red dwarf, its classes dealt per galaxy so
every four systems hold one cool, one warm and two calm stars (`StarColors`, #3123/#3124) — from generation 48 on one
promised red and one promised blue sun per galaxy, never the start system's, and ordinary suns otherwise
([MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md)) — folded 0.4 into the sky of a low sun; under a high
one 0.06 for a white to yellow star and 0.26 to 0.40 for an orange, red or blue one, `OwnSky.UnderStar`; the sky keeps the
world's own hue from the horizon to overhead, [LOOK.md](LOOK.md) §1), the grade comes
from `Sky.GradeFor` (tint × saturation × contrast), clouds from `planets.json` (`cloudColor`, `cloudDensity`), flora
from the per-world random hue (`FloraTints`, deterministic from seed + location + species). The clouds take the star's
hue from the light that falls on them, and the grade over the finished picture carries only a trace of it — 0.10 under a
high white to yellow star, up to 0.28 under a coloured or low one (`Sky.SetGrade`) —, or every shade and every blue sky
would turn into the star's colour. **From generation 48 the sky is the anchor of a world's colours** (`WorldHarmony`):
crowns, plant species, tinted clouds, tinted mist and clean water answer the sky's hue, and a mood per world (balanced,
vivid, pastel, earthy, gloomy) and a scheme drawn per planet kind set how strong and how varied they are
([LOOK.md](LOOK.md) §2):

| Biome | Grade tint | Sat | Contrast | Mood |
|---|---|---|---|---|
| jungle/forest | (0.98, 1.05, 0.96) | 1.12 | 1.05 | lush |
| desert | (1.07, 1.00, 0.90) | 0.95 | 1.12 | warm, dusty |
| ice/frozen | (0.94, 1.00, 1.09) | 0.90 | 1.06 | cold blue |
| lava/volcanic | (1.10, 0.95, 0.86) | 1.05 | 1.14 | hot orange |
| swamp | (0.97, 1.03, 0.95) | 0.85 | 1.03 | muted sickly |
| crystal | (1.04, 0.97, 1.09) | 1.10 | 1.05 | cool sparkle |

New planet types: add data (`planets.json`) + a `GradeFor` entry; never hardcode looks client-side.

**Flora looks and accents (#2832, #2834, 2026-10-19).** A planet's plants differ in shape too, not only in hue:

- **Looks.** An archetype may list extra tiles of the same plant in `data/blocks.json` (`"looks"`: `<block>_look<n>`).
  Every planet wears one of them per archetype (`FloraLooks`, from seed + location + block, like the colour). The
  client repaints the block's own atlas slot on a world change (`BlockTextureAtlas.SetLooks`), so no id, save or mesh
  changes; a texture pack or a world texture of the block itself wins over the look.
- **Accents.** The flora shader keeps a tile's luminance and swaps its hue for the species colour, which made every plant
  one colour. A block with `"accent": true` gives its blossoms, berries and caps a colour of their own:
  `FloraAccent.hlsl` finds the accent texels in the tile (bright, saturated, not green) and colours them from the
  species tint turned by a species-dependent hue. Each plant wears one of three related accents
  (`ChunkMesher.AccentCodeAt`, carried as the fraction of the cutout code in TEXCOORD2.x), so a meadow of one species
  is mixed.
- **Dyed blossoms (#4012, 2026-11-24).** A flower planted from a dyed flower seed (`dyedPlaces` in `data/items.json`)
  carries the dye in its cell and is drawn in the dye mode (3) with the accent pick 4 (`ChunkMesher.DyedBlossomCode`):
  `BbtsDyedBlossom` gives the accent texels the dye and leaves stem and leaves in the tile's own colours — no planet
  tint, no season. The plant body near the eye does the same (`PlantCell.DyedBlossom`: the tile's leaf colour as main,
  the dye as accent). The flower needs accent texels for it, so the dyed seed plants an `accent` species (the sunblossom).
- **Art rules for new flora tiles.** Billboards are one side-view plant on pure black (`ON_BLACK` in
  `gen_textures.py`), cut by the dark-ground bake and rooted on the bottom edge. Crowns are dense canopies edge to edge.
  Leaves are drawn green (the planet recolours them). Blossoms and berries are bright and saturated, so the accent
  finds them. Since 2026-11-22 every bundled tile is in the calm style; how a new or changed tile is brought into it is
  in [tools/ai-assets/calm_tiles/README.md](../../tools/ai-assets/calm_tiles/README.md).
- **Tree slots and the leaf pool (#2851, #2855, 2026-10-20).** From generation 29 a planet's tree kinds are built from
  three leaf slots (`tree_leaves`, `tree_leaves_b`, `tree_leaves_c`) that share ONE pool of crown tiles (24 leaf shapes +
  the two slot tiles); `FloraLooks.TextureKeysForGroup` gives the three slots three different tiles on every world, and
  `FloraTints` gives each its own colour. The blossom crown (`blossom_leaves`) keeps its painted colours (the accent
  shader turned blossoms green on some worlds). Trunks have looks too (`wood_log` five barks, the pale `wood_log_b`
  three): bark tiles are opaque, drawn in natural browns / whites (the bark tint keeps their luminance), and the bake
  leaves them alone. The client varies leaf and bark tints gently per grove (a low-frequency field), so one wood is not
  a set of copies.

**Biome looks (#3289, 2026-11-06).** The rune stone and the ancient brick take the colours of the biome they stand in —
per COLUMN, not per world, so one world shows several:

- **Data.** Every biome surface block names one of eight palettes (`"biomePalette"` in `data/blocks.json`: verdant,
  desert, frost, volcanic, marsh, rock, crystal, toxic — `BiomePalettes` in Shared, append-only); a block with
  `"biomeLooks": true` ships one tile per palette, `<block>_<palette>.bytes`. Validation rejects an unknown palette and a
  look key that is a block; content tests hold that every biome surface of every planet type has a palette and every look
  tile is bundled and opaque. A new surface block needs a `biomePalette`; a new look block needs its eight tiles.
- **Client.** The look tiles are texture-only keys (`BlockFaceTextures.TextureOnlyKeys`) in the atlas's extras band.
  `BiomeLookResolver` (Client.Core) asks a private, server-identical generator — the far terrain's setup
  (`FarWorldGenerator`) from `FarTerrainWorldInfo` — for `BiomeSurfaceKeyAt` of a column (one lock, a bounded column
  cache; mesh jobs call it from worker threads). The chunk mesher swaps the cell's own tile for the palette's
  (`ChunkMesher.BiomeLooks.cs`), cube and shape alike; ship and speeder meshes pass no lookup and keep the own tile, as do
  icons and the held block. A texture pack or world texture of the block itself wins over a look that was not repainted
  too (`BlockTextureAtlas.BiomeLooks.cs`). Chunks meshed before the world info arrived are meshed again.
- **Glow.** A glow-only cell of a look block keeps its tile's colours (it still shines and lights its surroundings); a
  dye still recolours it. The server stamps a monument's rune glow in the palette colour of its column
  (`GameServerMonumentGlow.cs`, `BiomePalettes.GlowOf`) at stamping time — once per world, so older worlds keep their
  glow; `MonumentGenerator` and its random draws are untouched, so layouts and re-derived bounds stay identical.
- **Art.** `tools/ai-assets/recolour_biome_looks.py` (deterministic, no model) recolours Screelit's notes in place —
  every note keeps its pixels' coverage, only its gradient changes — and tints the frame; the bricks are tinted toward the
  biome's stone and their moss becomes its growth.

## 5. Ship rooms (interior palette)

From the room-identity pass (`GameServerSpaceStructure.PaintStationAccents` + decor in
`StationDecorView`):

| Room | Floor accent | Light/decor |
|---|---|---|
| Medbay | `medbay_panel` (white/blue, medical cross) | pulsing translucent heal-tank on a base with collar and cap |
| Cockpit | `lab_panel` (cool tech blue) | desk with key decks and a tilted animated screen, facing the pilot + holo system map |
| Lab | `lab_panel` | green flickering terminal, facing the side you stand on |
| Ship console | `lab_panel` | cyan flickering terminal, facing the side you stand on |
| Cargo | `cargo_floor` (amber/black hazard stripes) | — |
| Workshop | `engine_panel` (dark + orange corners) | periodic spark bursts |
| Quarters | `metal_panel` (dark, calm) | warm-white ceiling lamp |
| Corridor/walls | `iron_wall` + `strip_light_cyan` rows | emissive cyan strips above the windows |
| Engines | `engine_nozzle`: on a ship a dark casing with one bell per engine (LOOK.md § 28), elsewhere the block with the glowing ring | idle glow even when landed |

Ceiling lamps (`PlaceInteriorLights`, #776/#2816): the rooms a crew **lives** in — quarters, medbay, workshop, cargo —
get a `light_white` dyed warm white (`FFD8A8`), the rooms it **works** in — cockpit, console — keep the plain cool
`light_white`. Warm light belongs to home and rest, cyan to interface and flight. Electric light glows steadily; only
flame-coloured light (torch, lantern, campfire) breathes. A strongly glowing face under a roof is capped in brightness
(the cabin light limit, [LOOK.md](LOOK.md) §15), so a lamp reads as a lamp, not as a white sheet. **A cabin is dark,
polished steel, and its lamps bring the warmth:** in a parked ship the flat fills step back, so there are pools of light
below the lamps and darker corners between them. The station decor's housing (desk, terminals) is light sheet metal in
riveted plates, not dark.

Ship/tech blocks keep **aligned seams** — they are excluded from the natural-block variant/rotation
system (`BlockTextureAtlas.VariantKeys` whitelist is natural blocks only).

## 6. Light & post

- ACES tonemapping (Neutral on an LDR buffer — WebGL Low and Potato), bloom threshold 0.9 / intensity 0.5 as the base —
  outdoors the threshold lies above white (1.15), so only what shines glows and not sunlit sand or snow, and the glow is
  1.3 times as strong and a little wider; aboard (the cosy "home" share) the base values hold (`GameLook.cs`,
  [LOOK.md](LOOK.md) §1) —, vignette 0.18 base (`UrpScenePost`; was 0.26 until #1457). Contrast: the neutral world sits
  at +9 on top of the biome contrast (3 in the base, 6 from the game look).
- By day light and shade lie far apart: open shade is about a quarter as bright as sunlit ground, and a cast shadow
  keeps out 90 % of the sun (`GameLook.ShadowStrength`). At night, before sunrise and in stations the contrast is
  gentler.
- All these values are the *Standard* setting of the look slider. The player may move the style from realistic to candy;
  a rule that follows it changes strength; it never picks a hue and never changes a shape ([LOOK.md](LOOK.md) §18).
- Emission is the sci-fi signature: lights, strips, lava veins, glow flora, ores, force fields,
  console screens — bloom catches them; **every important tech object carries one glowing detail.** Glowing
  plants and mushrooms breathe slowly (one breath every ~6 s, #2822); crystals, ores and machines stay steady.
- Authored light colours are sRGB like every other colour: the block light is converted to linear with its
  brightness kept (`ChunkMesher.DisplayLight`, #2804), so a torch lights amber and the cyan strip cyan.
- Dynamic vignette is reserved for meaning: blue pulse = low oxygen, red kick = damage, a soft close-in = resting
  in bed; chroma/grain bursts only for events (damaged visor, EMP) via `UrpScenePost.Burst`.
- Night is never pitch black (0.35 brightness floor since PR #65, plus a cool fill on ground under the open sky);
  interiors get the `_Sc_Indoor` fill.
- Effects never spawn Unity `Light`s (URP additional lights are off): a flash that should light the room goes through
  the shader-global **FX lights** (`FxLights`, max 8, preset-scaled), an existing light through `FxLightBridge`.
- Effect glow is HDR colour + bloom, but every effect must still read on Potato and WebGL Low, where the buffer is LDR: bloom
  runs on every preset, but on an LDR buffer only near-white pixels cross its threshold — so a bright core plus a soft
  additive halo, never bloom alone. Large full-screen flashes honour **Reduce flashes**; camera motion honours
  **Screen shake** + **Camera motion** ([VFX.md](VFX.md)).

## 6a. Cosiness and home (#2802)

Cosy comes from safety and softness, not from painting the world orange:

- **The home stands out.** Aboard your ship — or under a roof inside your own base's air — the grade blends over ~1.5 s
  into a warm **home grade** (`UrpScenePost`, `Sky` → `SetCozyContext`): the planet's tint, saturation and contrast fade
  out, the white balance warms, shadows lift a little and lose their cool lean, the biome mood LUT drops to a quarter.
  By day the warm shift is half as strong as in the evening: steel stays grey, and the lamps are what is warm. The cabin
  fill (`_Sc_IndoorColor`) is barely warm white `(1, 0.98, 0.95)` by day and amber `(1, 0.76, 0.5)` in the evening
  (the planet's local time when landed, the player's real clock in space). The ice world's chill and the lava world's
  orange come back as the hatch opens.
- **One slider, scaled by place.** *Cosiness* (0–100 %, default 50 %) softens contrast and lifts shadows first, then
  warms, then adds a little glow — multiplied by how cosy the place may get: home 1, a lit camp or village 0.8, gentle
  worlds 0.6, harsh worlds 0.3–0.4, storms half, and nothing while a hostile is close or Valuma watches. Outdoors only
  35 % of the softness and warmth reach the picture, so biomes keep their identity and sunlight stays gold against cool
  shade.
- **Never darker.** The warmer white balance is exposure-compensated; the one deliberate dimming is resting in bed.
- **Not on the slider:** vignette (reserved for meaning), film grain, chromatic aberration, lens distortion, depth of
  field. The play's depth of field is a part of the game look of its own (desktop Medium/High, off with *Reduced
  effects*; it blurs only what lies well behind the focus and never a look into the distance — [LOOK.md](LOOK.md) §1).

## 7. Feedback ("juice") rules

Every player action answers with **sound + motion + light** within ~0.1 s:
mining = crack tint → debris → final-hit flash → tile flies to the hotbar;
crafting/unlock = card pulse + floating label + fanfare; menus fade/rise in 0.14 s;
hotbar selection ticks; hits spark; low resources pulse. New features must wire into these
channels (`MiningFx`, `UrpScenePost`, `UiKit.TransitionIn`, `ClientAudio`/`ProceduralAudio`)
instead of inventing parallel ones. Effects are built from **`FxKit`** (shared emitters, cached materials, pooled
beams/rings/shells/holograms, density scaling) — never a per-spawn GameObject/Material — and a device's look comes
from its data-driven `fx` object (`data/items.json`, `data/ship_modules.json`); see [VFX.md](VFX.md). Defeat stays
kid-friendly: creatures break apart into sparkles, robots into parts, bandits beam away.

## 8. Quality checklist (every important object)

- [ ] clear silhouette (readable at a glance, also in the hotbar icon)
- [ ] at least two material zones (e.g. dark housing + bright band)
- [ ] one small glowing detail (emission feeds bloom)
- [ ] a function the design communicates (warning stripes mean hazard, cyan means interface)
- [ ] localized name (DE+EN), icon resolvable via `IconResolver`
- [ ] effects preset-gated / comfort-toggle aware (`FxKit.Scaled`, `FlashScale`, `FxCamera`)
- [ ] a tool/weapon/module carries an `fx` look with a known style
