# Advanced graphics — how it works + roadmap

Status: implemented (foundation + several phases) — see TODO.md for live Done/Open status. How the game's look itself
is built — light, materials, water, sky, space — is in [LOOK.md](LOOK.md).

This doc covers the renderer's advanced-look features: what has shipped, how it works, and the research
roadmap for the polish milestones still ahead. The historical "Built-in RP, no URP" framing of the
original plan is obsolete — **URP is the shipping pipeline** (see `URP_MIGRATION.md`), the project
renders in **linear colour space**, and the hand-written shaders are all dual-pipeline.

## What has shipped

- **URP migration** (2026-06-10): real soft sun shadows (terrain + models + creatures + enemies, cast +
  receive), a URP Volume post stack (ACES / bloom / vignette / grade — built in `UrpScenePost`, rendering
  on the gameplay camera since PR #50 enabled `renderPostProcessing` there), URP SSAO, the diegetic visor
  as a render-graph blit pass, per-system sun tint, and per-preset shadow cost. Details in
  `URP_MIGRATION.md`.
- **SSAO resolution per preset** (#374, #4369): High full, Medium half, Low/Potato/browser none. Since URP 17.7 the SSAO
  reads its settings only from the volume stack; the values on the renderer assets' features do nothing. Shared values:
  `client/Assets/DefaultVolumeProfile.asset`: radius 0.22 m and the interleaved-gradient pattern, whose regular dots the
  blur evens out; the blue noise left grainy smudges on light furniture and flickered. The pattern reaches farther than the
  noise did, so over the noise's 0.3 m corners came out half as dark again; over 0.22 m they are as before, outdoors and in caves.
  `calmcorners=off` brings the noise back for a comparison. `SsaoResolution.cs` puts a copy with downsampling on into the scene's global
  volume and switches it with the renderer the preset selects (`ClientSettings.ApplyCameraLook`).
- **Post stack + emissive** (Phase 1): bloom + ACES tonemap + vignette + SSAO (preset-gated) plus
  emissive blocks (ores / crystals / lava / lights / glowing flora glow via the atlas vertex-alpha + a
  `BlockAtlas` emission term), a suit headlamp and ship lights. Per-system / biome colour grading is
  driven from `Sky.SetGrade` → `UrpScenePost.ApplyGrade`.
- **Normal mapping** (Phase 1.5, blocks): a normal atlas derived **procedurally** (Sobel on the colour
  atlas luminance, no bundled assets) + per-face tangents in the chunk mesher + tangent-space lighting in
  `BlockAtlas` (sun, specular, Fresnel and headlamp all use the per-pixel normal).
- **Depth + opaque textures** on (the gate for fog / water-depth / SSR-class effects), per-preset.
- **Cinematic post polish:** screen-space lens flare (Medium+), a teal-orange `ShadowsMidtonesHighlights`
  baseline grade, flight-only motion blur (High+), and AlphaToMask MSAA edge AA on grass/leaves.
- **Depth-aware water + refraction** (Phase 3, URP path): on Medium and High `BlockAtlasTransparent.shader` reads the
  scene's depth and colour: the bed is bent by the ripples and swallowed with every metre of water, a thin line of foam
  marks the shore and whatever breaks the surface, and the surface mirrors sky, clouds and shore. How the water looks
  and which function holds what: [LOOK.md](LOOK.md) §11.
- **Linear colour space** (2026-06-12, see `PROFESSIONAL_LOOK_IMPLEMENTATION.md`).
- **Organic look pass** (2026-07-01, PR #192): per-vertex ambient occlusion + texture-scale cavity AO +
  beveled convex edges (chunk mesher + `BlockAtlas`; where a chamfer strip ends against a covering neighbour a cap
  triangle closes the cut, #4358, `ChunkMesher.BevelCaps.cs`); **GPU-instanced ground-detail scatter** (grass tufts on
  open ground, distance-culled, preset-gated; the pebbles were dropped in #3120 — see the ground-detail rules below);
  **3D mesh flora** (leafy flora as leaning 3-plane
  rosettes, solid flora like cactus/crystal/mushroom as real shapes); sparse **ship-hull greeble** plating on
  exposed hull faces (since #4764 the flat panels are only on Potato and trains; ships and the standard vehicles carry raised plates and engine
  bells, [LOOK.md](LOOK.md) § 28). All client presentation only — server data unchanged.
- **Atmosphere package** (2026-10, #2408, Unity 6.6 + WebGPU first — ADR 0015): one shared haze for every world-space
  shader (`AtmosphereCommon.hlsl`: distance veil + **height fog** that lies in the low ground, warmed toward the sun;
  creatures, ships, particles and clouds no longer cut out of the fog; in clear air over far land the veil thickens
  evenly up to the horizon and ends in the colour the sky dome has there, `Sky.PublishAir` and `BbtsHorizon`); **cloud
  shadows** on the direct-sun term (wind-scrolled baked noise); **eye adaptation** driving the post exposure from a
  chunk-data light probe (`AtmosphereProbe`); **breathing torch light**; **wind sway** of leaves, grass and flora (no
  mesher change — the foliage flag and the tint mode decide, the shadow and depth passes follow); **wet ground and snow
  caps** from the weather (`_Sc_Surface`); weather drops as one **particle system** driven by `SetParticles` with ground
  splashes; **shooting stars** and the **planet limb** (`PlanetLimb.shader`) from orbit; **underwater** haze, caustics
  and bubbles; **light-shaft cards** at cave mouths and canopy gaps; **lava, crystals and glowing flora light their
  surroundings** quietly (ADR 0016); fake **SSS** for foliage and **soft particles**. Everything is preset-gated and has
  its own switch under *Atmosphere effects* (#2404); nothing flashes faster than 3/s.
- **Water after the atmosphere package** (2026-10-09, #2410): the screen-space water hazes its *own* colour before it
  composites the refracted bed — the bed and every SSR hit arrive hazed already, so the old final pass veiled the
  shallows twice (#2411); the height fog counts half on a water surface, because the probe's mist floor *is* the water
  (`BbtsHazeAmountScaled`, #2412); how much of the sky the surface mirrors goes by the angle, from about 3 % looking straight
  down to 80 % at the flattest view (up to 95 % far out) (`BbtsWaterMirror`; the tiers without scene depth take their sheen by the same
  rule); `_Sc_SeaLevel` (from the far-terrain world info) keeps wet ground and snow caps off the seabed (#2414); the
  weather surface measures its exposure past the mesher's shade floor (`BBTS_SHADE_FLOOR` = `SkylightRules.ShadeFloor`
  0.55), so a roofed floor gets no snow cap and no wet gloss (#3164 — it got 55 % of both); the far-terrain sea takes
  the world's water tint and the rainbow bands from the same globals and its body, light and mirror from the same
  functions as the near water (`LookSurface.hlsl`) — vertex alpha 0.5 marks it (#2415); the IMGUI underwater wash thins
  to ~15 % while the shader-side underwater haze is active (#2416).
- **The snow cap, calmer** (2026-12-11, #4348): the cap used to paint one flat, nearly white colour over every material and
  took the whole light on it — under an orange star a snowed roof reached 2.7 times white in the sun and more than 1 in the
  shade, so it glared, shadows vanished and concrete, stone and mud looked the same. Now it covers at most 70 % of a face,
  the block's own brightness shades the snow (0.55 on black … 1 on white), and `BbtsSnowLight` limits the **light** on a
  snowed face — unchanged up to 0.9, never above 1.8, half its hue gone — for sun, sky, lamps and the headlamp alike, not
  the finished colour (that would make the materials equal again). What a block emits itself is left alone. Every shader that
  calls `BbtsWeatherSurface` hands the cover it returns to the limit (blocks, grass carpet, clumps, meadow flowers, plants).
  The numbers live in `SnowCapLook` (`Client.Core`); `SnowCapLookTests` pins the shader to them. All presets and the browser.
  When the cap lies is one rule too (`SnowCapLook.Target`): snowfall builds it, frost keeps it, warm air thaws it, a winter
  festival adds its own only in frost (#4349).
- **Precipitation stops at thin ceilings** (2026-12-11, #4350): `WeatherFx3D` checked only where a drop ended up after the
  frame, and a meteor streak moves 2 to 5 m per frame, so it jumped over a roof one block thick. `WeatherDropPath`
  (`Client.Core`, on `VoxelRay`) checks every cell of the way; splashes sit on the point the drop met.
- **Ressaw, the milky liquid** (2026-11, #3335): the still liquid of the buried G.D.S. ruins is a see-through block that
  meshes like water (`TraitWater`: inset surface, per-corner light on top, faces only toward air — the basin walls behind
  it keep their faces), but every face carries shader mode **7** in `TEXCOORD2.x` (`ChunkMesher.Ressaw.cs`; water uses
  1–4, the gas sea 5, the dense gas 6). `BlockAtlasTransparent` draws mode 7 in the tile's own milky white with its glow
  (the vertex emission lifts it past 1 for the bloom; the surface a little brighter than the sides) under a slow shimmer —
  never in the world's water tint, no waves, foam, refraction or reflection — and milky: about half see-through where the
  view crosses a thin layer, nearly opaque where it runs deep through the liquid (one depth sample, Medium+; a fixed
  alpha on Potato/Low and in the Built-in pass). The light it casts is the block data's (`lightColor`, surface cells
  only). With the head in it, `WeatherFx` draws a milky lilac-white veil with one layer of drifting churn noise instead
  of the blue wash, and `Sky.Mist` closes the underwater fog in to 7 m in a milky murk that ignores the world's water
  colour and the night (it glows). Which liquid looks like what is `LiquidLook` (Client.Core, `RessawLookTests`).
- **The sky under water** (2026-11, #4089): the underwater murk is a per-fragment haze, so it only ever covered
  geometry. Wherever no chunk is streamed — the floor of a deep trench (a near column reaches 3 chunks below the
  player, a far submerged column at most 6 chunks below the waterline, by design), or the water surface right above a
  diver deeper than the near column — the empty pixels showed the sky colour and the starfield (a full sphere, below
  the horizon too). Now the camera-centred **atmosphere dome** (`Atmosphere.shader`, URP pass; already drawn on every
  empty pixel of a planet sky, on every tier) lays the murk over the open sky **per view direction**: a ray that heads
  up crosses `depth / dir.y` metres of water before it leaves through the surface and is hazed like a surface at that
  distance (the same linear `_Sc_Fog` range); a flat or downward ray never reaches the surface and is fully hidden. The
  colour is `BbtsHazeColor` at the murk's far edge — what fully hazed terrain fades into — so walls and empty water meet
  without a seam. The dome draws after the sun disc and the sun rays, so it covers them too. What it cannot cover fades
  with `Sky.UnderwaterSkyCover(dirY)` from C#: the starfield (out with the dive), the moons (they write depth; gone once
  more than half the murk lies over their direction), the cloud deck and the ring band (half-way up the sky), the aurora
  (its ribbon's direction) and the shooting stars (none while the sky overhead is more than half murk). Sky.Mist
  publishes `_Sc_UnderwaterSky` (x = strength, y = the camera's depth below the surface); the rule is
  `UnderwaterView.SkyCover`/`SkyVeilAmount` (Client.Core, `UnderwaterSkyVeilTests`). It is **off under every space sky**
  — the flight view, a station (digging "down" there keeps the stars), an airless body, on foot in space — and above
  water the dome draws exactly as before. Cost: one global and a few ALU in a pass that already ran. The water surface itself has a
  look of its own from below, without mirrored sky and without SSR (`BbtsWaterBelow`, [LOOK.md](LOOK.md) §11, #4718).
- **Mist, wisps and the cloud band** (2026-11, #3270–#3272; the haze code moved to `Sky.Mist.cs`, the rules to
  `MistLook` in Client.Core, tested headless in `MistLookTests`):
  - *Mist amount:* the height fog's strength is the world's `WorldEnvironment.MistAmount` (the server's per-world mist
    profile, #3269 — the air density is already in it) × the time of day × the weather; the client's hardcoded biome
    switch `Sky.MistFor` and its own air-density factor are gone. Floor and falloff are unchanged (`MistLook.FogFloor`,
    `MistLook.Falloff`). In clear air the mist hides at most 55–90 % of what lies in it, the mistiest worlds most
    (`_Sc_AirSky.z`), and on Medium and High the metres around the eye stay free of it (`Sky.PublishClearAir`).
  - *Wisps (#3271):* `BbtsHazeTerms` multiplies the mist density at the Simpson mid and end points by a wisp factor
    (`BbtsWispAt`, 0 in a gap … 2 in a bank, ~1 on average) from the noise texture's green and blue channels — two
    rank-equalised, independent sheets (`CloudNoiseSheet.BakeEven`; red stays the #2394 cloud-shadow sheet), drifting
    downwind (`_Sc_MistWisp.zw`), sheared a little with height and slowly morphing into each other (`_Sc_MistCam.yz`). The
    camera point's factor is computed on the CPU from the same bytes (`_Sc_MistCam.x`), so the wisps cost two LOD-0
    samples per pixel, only where the mist has density. Strength = the world's `MistWispiness` × the "Fog wisps" switch;
    0 is the #2406 blanket exactly. All presets incl. Potato and the browser. Vertex stages (particles, decals hazed per
    vertex) take the smooth averages instead (`BBTS_HAZE_NOISE`, no texture fetch in a vertex shader).
  - *Mist colour:* `_Sc_MistColor` — the world's `MistColor` lit by `MistLook.LitMist` (daylight with a quarter of the
    sky's own light and a touch of the star's hue; a dark blue-grey at night, never black, never glowing). A world without
    its own colour (−1) keeps the haze colour exactly (alpha 0). A festival's fog tint (#3004) now colours the mist.
  - *Cloud band (#3272, shader part):* a third term between `CloudBaseY` and `CloudTopY` — a trapezoid profile (soft
    edges a quarter of the band) integrated analytically along the ray (`BbtsBandIntegral`), holes from the green sheet at
    a 96-block tile drifting with the cloud shadows (about `cover` of the area is cloud), cover =
    `CloudBandRules.Cover(weather, intensity, cloud density)` × the "Cloud fog" switch, eased over ~20 s. The first 6 m in
    front of the camera never count and the extinction is 0.04–0.07/m, so inside a closed cloud ~15 m stay readable and
    ~40 m fade out (`MistLook.BandAmount`). Gated off underground (`AtmosphereProbe.UndergroundFactor`), aboard and under
    water (`_Sc_MistCam.w`). Standing in the band, the camera background turns to the cloud colour and the sun disc and
    rays dim. One more sample, only for rays that cross the band. `Sky.CloudBandCover01`, `MistStrength01` and
    `MistColorLit` publish the state for the mist cards and the cloud deck.
  - *Colour mixing:* `BbtsHaze(wp, skylight, heightScale)` returns amount and colour from one evaluation (veil in the sky
    colour, mist in its colour, band in the lit cloud colour, mixed by their weights); the block, water, far-terrain and
    particle shaders and `BbtsApplyHaze` use it. `BbtsHazeColor` still works for shaders that ask separately (a noise-free,
    ALU-only estimate of the weights).
  - *Weather colour (#3270):* fog (the world's own mist colour since #3634 — `MistLook.FogColour`, the neutral grey only
    on a world without one), a gale's or sandstorm's grit (the ground's colour), an ion storm (blue) and
    storms (ash, acid, white-out, rain grey) tint the sky — and with it the distance haze, the camera background and the
    legacy fog — and the mist toward their colour by intensity, keeping the sky's brightness (`MistLook.WeatherTint` /
    `ApplyTint`); ground fog tints only the mist. `WeatherFx3D` used to write these colours into `RenderSettings.fog`,
    which no project shader reads; that path is gone. `Sky.MirrorLegacyFog` is now the only writer of Unity's fog: a
    linear copy of the distance haze for the few materials still on Unity's `Unlit/Color` / `Unlit/Transparent` (geyser
    cubes, lava falls, mining sparks, unlit creature parts, ship FX), so they still fade with the landscape.
  - The cloud-shadow sheet now drifts downwind (its offset was added with the wrong sign, so it moved against the wind
    the grit and the leaves follow).
- **Wind sway by cutout code** (2026-10-13, #2519/#2520): `TEXCOORD2.x` of the opaque chunk mesh is a *cutout code*,
  not a flag — every code above 0.5 is alpha-clipped, and `BbtsBlockSway` (`AtmosphereCommon.hlsl`, called by the
  forward, shadow and depth passes alike) reads how the vertex moves: **1** a tree-crown shell face sways as one rigid
  piece (the offset depends on the world position only, so a crown's leaf cubes never tear apart — they used to bend
  per cube from the tile's `v`, which opened slits between stacked crown cubes); **2** a rigid cutout prop — the torch
  and lantern (lit or the Crystal Net's unlit twins; since #2683 also their wall and ceiling forms, drawn from
  `LightMountGeometry` cards with brackets and chains) — never sways and skips the leaf back-light; **3** a cross-billboard
  plant bends from its root; **4** an aquatic plant — a cross plant the water surrounds (the mesher's `WetProp` rule,
  the one that draws its cell's water; #4707: also a plant inside a dense bed of water plants) — bends like 3. Plants and solid flora are scaled by
  `BbtsSwayShelter(skylight)` = `smoothstep(0.55, 0.9)`: the mesher's shade floor gives every cell up to six blocks
  under cover 0.55, so plants in caves, indoors and under a thick canopy stand still while open ground keeps the
  calm-day breathing. Each plant carries ONE skylight value on all its vertices — solid flora too, because it is always
  meshed as one shaped form (`AddShapedBlock`, one skylight per block), never through the cube-face path; keep it that
  way, or its faces would drift apart (an EditMode test pins it; leaving solid flora unscaled instead would set cave
  caps and spore pods swaying underground). Crown faces carry a skylight per face (the air each face looks into), so
  crowns are deliberately not scaled — scaling them would move a leaf cube's top but not its underside. Aquatic plants are not scaled either: the skylight counts the water above as cover, and under
  water the sway reads as current (Marcel: caves and indoors stand still, kelp and seagrass keep swaying — a plant in a
  flooded cave sways too). The ChunkMesher constants `LeafCodeCrown/Rigid/Plant/Aquatic` are the source of the codes
  (pinned by `ChunkMesherCutoutCodeEditModeTests`). The torch
  and lantern tiles got their alpha mask the same day (`tools/ai-assets/bake_prop_alpha.py`; `BlockTileAlphaTests`
  holds every billboard tile to a real share of transparent pixels).
- **Cutout cubes** (2026-11-01, #3085): the energy fence is a SOLID cube whose tile is the side of a fence segment —
  rails along the top and bottom edge, cyan beams across, see-through gaps between them (cut per row by
  `tools/ai-assets/bake_fence_alpha.py`, so the gaps line up with the neighbour's). It left the alpha-blended submesh
  (it was drawn like a force field, the whole block a 48 % curtain) for the opaque one with cutout code **2** on all six
  faces: the gaps are clipped, so there is no sorting, the rails stay solid metal and the shadow has the gaps too. The
  mesher trait `TraitCutoutCube` (`ChunkMesher.IsCutoutCubeKey`) makes it behave like a crown shell everywhere else: it
  never seals a neighbour's face (the ground under it stays drawn), lets placed light through, casts no AO, gets no bevel
  or parallax, and culls only against its own kind, so a row of fences is one plane of rails and beams per side. It keeps
  its collider. Top and bottom wear `face_energy_fence_top` (the emitter rail); a drop packet clips the gaps too
  (`ChunkMesher.CubeCutoutCode`). The old pylon picture lives on as the block's own inventory icon
  (`Resources/icons/block_<key>.png`, `BlockCubeIcon.OwnIcon`), which wins over the tile and the cube icon everywhere.
- **Cozy package** (2026-10, epic #2802; rules in [ART_BIBLE.md](ART_BIBLE.md) §6a):
  - *Fixes first:* the menu's ColorAdjustments contrast sits at +3 (#2803); in the world the game look adds 6 to
    contrast and saturation over the biome's grade, and the look slider its own share (`UrpScenePost.ApplyGradeNow`).
    Placed-light colours go sRGB → linear at the per-vertex bake: `ChunkMesher.DisplayLight` splits a lit cell into hue
    and level, linearises the hue through a 256-entry table and scales it back to the luminance the shader got before (≤
    1.5×), so the flood's per-channel reach — what the lamps were tuned with — is untouched and a torch lights amber
    instead of pale yellow (#2804).
  - *Home grade:* `GameBootstrap.AtHome` (aboard and not on a spacewalk, or under a roof inside your own base's air)
    drives `Sky._homeBlend` (~1.5 s), which `UrpScenePost.SetCozyContext` folds into the one global volume: the biome
    tint/saturation/contrast fade out, `WhiteBalance` warms, `LiftGammaGain` lifts the shadows, the
    `ShadowsMidtonesHighlights` cool lean turns warm (both warm shifts at half strength by day, in full in the evening),
    the mood LUT drops to a quarter (#2813). The cabin fill gets a colour, `_Sc_IndoorColor` — barely warm white by day,
    amber in the evening (`Sky.CabinEvening`: the planet's sun when landed, the real clock in the space ship-interior
    world), and the evening fill is a fifth brighter so the cabin does not sink with the outdoor night (#2814/#2815). In
    a parked ship's cabin the fill keeps about two fifths and the sky's light under the roof a quarter, so the lamps do
    the lighting ([LOOK.md](LOOK.md) §15). Since #3265 the transparent shader reads the skylight too and adds the fill
    only where the sky does not reach, so the lake outside the window stays untouched.
  - *Cosiness slider* (`ClientSettings.Cosiness`, default 0.5, #2820): multiplied by `Sky.CozyPlaceTarget` (home 1, lit
    camp 0.8, gentle worlds 0.6, harsh 0.3–0.4, storms half, a hostile within 24 m or Valuma's unease 0); softens
    contrast and lifts shadows from 0 %, warms from 15 %, and from 50 % lowers the bloom threshold a little and lifts
    the block light (`_Sc_CozyLight`, ≤ 1.3). Under the open sky only 35 % of the softness and the warmth reach the
    picture: the sunlight itself is golden there and the shade cool. Exposure-compensated — never darker. All of it is
    grading baked into URP's LUT, so it costs nothing on WebGL/Potato.
  - *Motion:* glowing flora breathes (`BbtsGlowBreath`, ~6 s, a smooth spatial phase so a forest breathes as a slow
    wave; off with Reduce flashes, #2822); sheltered plants get a ~1 cm indoor draught instead of standing frozen
    (`BbtsDraught`, #2819).
  - *Rest in bed* (#2823): `UrpScenePost.SetRest` warms, dims (−0.6 EV) and closes the vignette in a little.
  - *Menu blur* fades over ~0.25 s by walking the gaussian start/end in from far away (the radius cannot reach 0, #2810).
- **High details** (2026-11, epic #3066) — the High preset is **desktop-class**: these extras run only on High on a
  desktop client (`HighDetails.Active` = High and not WebGL/mobile, `ClientSettings.FarViewLightDevice`), each behind its
  own switch in *Settings → Graphics → Details (High)* (`ClientSettings.HighDetails.cs`, `UiSettings.HighDetails.cs`,
  #3061). The browser keeps the plain High look. Every technique is still one WebGL 2 allows (fragment shaders,
  instancing, camera renders, meshes — ADR 0015 §3 unchanged); High simply may cost more than a browser tab can afford.
  No new shader keywords: each branch is a uniform branch on a global (`_Sc_Relief`, `_Sc_RoomProbe.w`, …). The capture
  tool's `-highDetails Off|All` (with `-preset High`) gives the before/after on one build;
  `scripts/clip-manifests/high-details-check.json` holds the scenes.
  - *Shadows* (#3054, no switch): 4 cascades (the asset's 4-split ≈ 10/30/70/150 m) out to 150 m, and the sun's
    soft-shadow quality High (`Sky.HighDetails.cs`; the shaders' plain `_SHADOWS_SOFT` branches on it at runtime).
    Every other preset keeps 2 cascades and its distance (`ClientSettings.ApplyShadowTier`).
  - *Parallax occlusion mapping* (#3055): `BlockTextureAtlas.Height.cs` builds an R8 height atlas next to the normal
    atlas (desktop only; per-tile luminance, 3×3 blur, normalised so the brightest texel is the face), bound as
    `_HeightTex` through `BindNormals`. The per-face relief — `BlockDefinition.Relief` or `BlockRelief.Default`
    (Client.Core: brick 1.0, rock/ore 0.8, metal 0.5, everything else flat) — rides in the packed `Normal.w` at
    114/127 (`ChunkMeshData.ReliefScale`; w > 0.95 is what a mesh with 3-component normals reads, kept flat).
    `BbtsReliefUv` marches 12 fixed layers + one secant step in tangent space (≈ 4 cm × relief deep), clamps inside the
    atlas cell and fades out from 12 to 24 m; explicit-gradient samples only (WebGPU). Cube faces only — shaped
    blocks, painted, cutout, flora and see-through faces stay flat. The mesher's tangent now follows the 90° UV
    rotation of natural top faces (the parallax shift and the normal-map light point the way the texture does), and
    the normal atlas wraps its neighbour lookups inside each tile (#3065 — it used to take every tile's border relief
    from the neighbouring texture).
  - *Grass carpet and flowers* (#3056): the mesher records every open-topped plain-cube `grass`/`alien_grass`/`mycelium`
    top (`ChunkMeshData.GrassTops` + `GrassLight`, on every preset, so switching needs no remesh); `GrassShells` draws
    an instanced stack of 10 shells (0–0.22 m) per top within 16 m — strands cut from a hash (14 per block edge), colour
    from the very atlas texel the strand grows out of (variant tile and turn mirrored by `MeadowField`, so texture packs
    work), the block shader's lighting for an upward face (sun + shadow map, skylight, placed block light, headlamp,
    haze, wind, wet/snow — snow presses the carpet down), flattening and thinning over the last 8 m. *Flat per-cell
    values* (#4367): what is the same across a cell's layer (tile, skylight, turn, seed, block light, fade) reaches the
    fragment with `nointerpolation`. The seed is multiplied by 613 and hashed per pixel; interpolated, its last bits
    differed from pixel to pixel and frame to frame, so every strand was drawn anew and the carpet flickered under a
    standing camera. Any shader that hashes a per-instance value in the fragment needs the same. *Against the crawl*
    (#3078 — the first playtest called the carpet "wuselig"): no strand gets thinner than about a pixel (the minimum
    radius comes from `fwidth` of the cell UV — the cut itself jumps at each strand cell's border); with MSAA (High: 4×)
    the forward pass turns a one-pixel ramp across the strand edge into alpha-to-coverage, and without MSAA it keeps the
    hard cut (URP raises `_AlphaToMaskAvailable` only for MSAA targets; alpha-to-coverage on a single-sample target
    differs between GPUs); the depth pass always cuts at the coverage's 50 % line; and the shells sway only with the
    plants' slow wave at 0.15 of their reach (`BbtsShellSway` — the 2.9 rad/s flutter term made a 22 cm carpet jitter).
    Where one looks along the carpet instead of down on it the stack lies flat (`BBTS_SHELL_STAND`), because its level
    layers show as rows of dashes from the side. Flowers: one plain-grass top in nine (a hash of the canonical cell),
    out to 28 m, in the world's floral palette (`FloraTints.For` of four floral species), denser in spring, few in
    autumn, none in winter, growing in and sinking out instead of popping; the sprite is painted at runtime
    (`FlowerSprite`). Never shadow casters. #3063 alongside: the T0 tufts (`ScatterLit`, Medium+) now receive the sun
    shadow and have a DepthOnly pass. **Instancing variants:** every instanced shader here (`ScatterLit`, `GrassShell`,
    `MeadowFlower`) is drawn with a material made at runtime, so with *Instancing Variants: Strip Unused* the build
    dropped their `INSTANCING_ON` variants and `Graphics.DrawMeshInstanced` drew nothing — the T0 tufts and pebbles had
    been invisible in player builds, and the first carpet capture showed 1661 instances and no blade.
    `GraphicsSettings.asset` keeps them now (`m_InstancingStripping: 2`, pinned by `RuntimeShaderInclusionTests`).
  - *T0 ground-detail rules* (#3118–#3121, after a tester's six reports on v2026.11.2, the first build that drew the
    layer): `GroundScatterRules` (Client.Core) — tufts only on `grass`/`dirt`/`mud` (the pebbles on sand, snow, stone
    and basalt read as untextured boxes and are gone), only where the cell above sees the sky straight up (mesher
    skylight exactly 1; the 0.55 shade floor reached six blocks under any roof, so shallow tunnels grew them), and never
    on a **built cell**. Built = a non-air cell with a stored delta (player build, settlement stamp, weather snow):
    `ChunkData` keeps a sparse edited set, `ServerWorld` marks it from `LoadChunkEdits` and on every persisted
    `SetBlock`, the chunk stream carries it as `ChunkDataMessage.EditRuns` ((start, length) runs over the local indices,
    additive), `ClientWorld` restores it and marks every live `BlockChanged`. Each tuft carries its cell's skylight and
    placed block light (`ChunkMeshData.ScatterLight` → per-instance `_ScatterLight`) and `ScatterLit` shades it with the
    meadow's `BbtsMeadowShade` (night floor, torches, headlamp), so it no longer goes black beside a lit block at night.
    The tuft mesh is five tapered blades. *Settings → Graphics → Ground details* (`ClientSettings.GroundDetails`) drives
    `GroundScatter.Enabled`.
  - *Room reflections* (#3057): `RoomBounds` (Client.Core) flood-fills the open cells from the camera (≤ 4096 cells, ≤
    40 per axis, a parked ship's hull counts as wall) — a closed cabin or base room yields its box, an open door yields
    nothing. `RoomReflections` renders the room with a realtime `ReflectionProbe` (128² HDR, a face per frame, into the
    back of two cubes, so a face never samples the texture it is drawn into) on entering, after block edits and every 4
    s, and publishes `_Sc_RoomCube/_Sc_RoomProbe/_Sc_RoomMin/_Sc_RoomMax`. `BlockAtlas` box-projects it (roughness →
    mip) and blends it in as the environment colour inside the room without the skylight gate; the ship's furniture
    (`LitColor`, `_Room`) is lit by it and takes a new picture over from the last within a second (`_Sc_RoomCubeLast`,
    `_Sc_RoomFresh`), and the panes mirror it. On every tier the same script publishes the box of the nearest parked
    ship (`_Sc_CabinMin/_Sc_CabinMax`, `BbtsCabin`), which the cabin's light, its clear panes and the sunbeams' dust go
    by. #3064: `steel_wall`, `steel_floor`, `metal_panel`, `iron_block` and the module panels got gloss/metal in
    `blocks.json`.
  - *Decals* (#3058): voxel-face scorch marks and craters — see [VFX.md](VFX.md) § Decals.
  - *Far view "Maximum"* (#3059): a 2048-block step (`FarViewRange.Effective` caps it at 1024 below desktop High, the
    stored choice stays); the server serves far build tiles out to 2368 m and tells the client its range in
    `FarTerrainWorldInfo.MaxTileRangeBlocks` (an older server reads 0 = the legacy 1344).
  - *Volumetric sun light* (#3060): a fragment raymarch, no compute — `VolumetricSunLight` enqueues
    `VolumetricLightPass` (Render Graph, after transparents, so water and glass do not wipe a beam) on the world
    cameras. At half resolution 24 fixed steps march to min(scene depth, shadow distance), sampling the raw sun shadow
    map × cloud shade, outdoors two taps 0.4 m apart from the ray across the light, so a narrow gap between leaves gives
    a soft glow instead of a scratch of light; the density is the haze's own (`_Sc_Fog` base + `BbtsMistDensity` height
    fog) plus a little dust aboard, at home and under a roof or canopy (`VolumetricLightPolicy`), which ends at the
    walls and windows of the room or cabin the eye is in. A beam ends at the sea's surface; before the open sky and on
    the sea the haze scatters only 35 % of its light, so no stripes lie over the clouds; Henyey-Greenstein phase toward
    the sun; a depth-aware blur and an **additive** upsample (`Blend One One`) — it can only add light, never darken
    (the June attempt's colour round-trip darkened the frame). Off at night, in space or on airless worlds, under water,
    with a menu open; the light-shaft cards stand down while it runs. The suit headlamps ride the same march (#3232, see
    below); torches, lanterns and lava are the baked flood-fill light (ADR 0003) and cast no beams.
  - *Headlamp shadows* (#3233): no shadow map — `LampVolume` keeps a 64³ R8 3D texture of the blocks around the camera
    (`LampOccupancy` in Client.Core: wrap-addressed by world cell, the window snaps in 8-cell steps and refills only the
    slab that came in, one 16³ brick re-read per frame; the opacity per block id comes from the mesher's trait table,
    `ChunkMesher.LampOcclusion.cs`). The lit shaders march from the surface toward each lamp (≤ 32 jittered taps,
    ~0.7 m apart) and dim it by what they cross. Own switch; only while a lamp is lit.
  - *Real-time indirect light* (#4361, 2026-12-12): Unity's Surface Cache GI (compute shaders, Unity 6.7) traces the
    sky light through openings, the sun's bounce and the glow of blocks. The only High detail that needs compute
    shaders and a renderer of its own, and for now the Windows client's alone — see
    *Real-time indirect light* below and [ADR 0023](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md).
- **The game look** (#3927–#3942, epic #4612): golden sunlight against cool, deep shade, moonlit nights, a sky gradient
  with a warm and a cool side, a tilted sun arc, models in the real sun, a stronger outdoor bloom, glowing haze and
  depth of field in play (High only since #4885); the calm tile set, soft block edges, joints and materials; grass clumps, plants as bodies with
  a baked far picture, micro-block crowns with crown forms; fur, feathers and gloss on creatures, rounded avatars and
  tools; textured debris, clouds as lit heaps, water with a depth and a mirror; devices as forms inside their cube, ship
  cabins lit by their lamps; stepped far terrain with trees and mountain ranges behind it; a nebula per star system;
  previews in the editors that show what the world shows; and, from world generation 48 on, the colour harmony, grouped
  flora and the promised red and blue suns. The player moves its style from realistic to candy with the look slider
  (`GameLook.Style`). How each part works, its files, its tiers and what a frame costs: [LOOK.md](LOOK.md); the
  decisions: [ADR 0024](adr/0024-look-package-and-look-slider.md); the tier rule:
  [ADR 0021](adr/0021-graphics-tiers-desktop-high-potato-browser.md). The browser offers only Potato and Low since #3946.

### The suit headlamp (#3229–#3234)

One shared include, `Headlamp.hlsl`, lights every lit shader (`BlockAtlas` both pipelines, `BlockAtlasTransparent`,
`LitColor`, `VertexColorOpaque`, the meadow's `MeadowLight`, the `Particle` shader's `_LampLit` motes and the
volumetric march); `Headlamp.cs` sets its globals, `HeadlampRules` (Client.Core) holds the Unity-free rules.

- **Beam:** an LED profile — a hotspot (16° half angle, a 7° core), a faint reflector ring just inside its edge and a
  soft spill out to 42° at 28 % — instead of a linear cosine ramp across the whole screen. #4368 widened it (it was
  12° / 5° / 34° at 20 %): on a wall 8 m off the visibly lit half angle goes from about 23° to 32° by calculation.
- **Falloff:** windowed inverse square, `saturate(1 − (d/r)⁴)² / (d² + r₀²)` with r = 40 m and a 4 m source radius;
  intensity 80 in a calm, slightly cool LED white (70 until #4368). History: 22 → 30 in #3965 (a little too dim); the #4330 cave
  report (r 30 → 40, r₀ 1.6 → 4, intensity 30 → 70): rock at 18 m got barely more than the dark floor — now ~2.7× as
  much light there, the same at 3 m, half at 1 m (less glare). The old `(1 − d/26)²` made 10 m only 2.2× darker than 1 m.
- **Shading:** Lambert plus the block shader's stable GGX glint with each face's own gloss; water mirrors the lamps in
  its SSR (`BbtsHeadlampMirror`).
- **Origin:** first person 13 cm right / 8 cm above the eye on the helmet, aimed at the point 9 m ahead of the eye;
  third person the lamp cube on the avatar's helmet. Published in `PlayerController.LateUpdate`, after the camera moved.
- **Air:** the flat cone mesh is gone. The motes' `Beam` mode (`AmbientMotes`) puts near-black dust around the visor
  where no other motes drift; the beam lights it. On High the volumetric march adds the lamps' in-scattering with a
  half-even phase (looking along your own beam is backscatter, so it stays faint in clear air). The own beam
  (#4330 cave report — in a big cave the air in front of the visor outshone the wall 18 m away ~11×, a white blob):
  its share of the air fades in over the first `HeadlampRules.OwnBeamNearFade` 2.5 m from the lamp, and under a cave
  ceiling, a roof or a canopy it scatters in only `OwnBeamShelterDustShare` 12 % of the shelter dust (0.003 of 0.025
  per metre; `_Sc_VolLampOwn`). Haze (fog, rain, a sandstorm), the room dust aboard and the water keep their full
  density; the other players' beams keep the whole dust, so they still show from the side.
- **Water (#3697/#3698):** under water the beam runs in the water itself. `VolumetricLightPolicy.LampTargetFor` returns
  the medium `VolumetricDust.Water` (air or not, haze switch aside — the murk ignores it too); `VolumetricSunLight` eases
  `_Sc_VolLamp.w` to 0.05 per metre and ends the march at the water's view + 4 m (`Sky.UnderwaterReach`), at most the
  lamp's 40 m reach; the march adds
  that density to the air's, swallows the beam along the way (`VOL_WATER_EXTINCTION` 0.12/m — gone after ~10 m) and tints
  it 60 % toward the murk colour (`_Sc_FogSky`: blue-green water, the red fluid red, Ressaw milky). On every preset the
  motes' `Water` mode puts dim marine snow around the visor under water (never the planet's outdoor motes), which the
  lamps light — the cone without the raymarch.
- **Eyes:** `HeadlampRules.AdaptedBrightness` lets the eye adaptation count a lit lamp as light — a dark cave earns
  much less of the +EV boost, so the dark around the beam reads darker; the shaders' ambient floor is unchanged. Since
  the #4330 cave report only by how near the beam meets a block (`HeadlampRules.LampAdaptation`;
  `AtmosphereProbe` walks `VoxelRay` from the lamp along its axis, 15 m, with each probe): 0.35 up to 4 m, easing to
  0.08 at 15 m or nothing — a lamp lost in a big cave leaves the eyes the whole underground cap, "Visibility in the
  dark" included.
- **Scattered light (#4359), every tier and the browser:** the spot the own beam lights sends a share of that light
  back, so a cave is no longer black beside the beam. `HeadlampScatter` walks `VoxelRay` from the lamp along its axis
  (40 m, every frame, after the lamp was published) and puts a small light 0.6 m off the lit face;
  `BbtsLampBounce` in `Headlamp.hlsl` adds it to the own beam's diffuse term: it sends into the face's half space,
  falls with the square of the distance (1.5 m softening radius) and ends at 20 m. Its strength relative to the beam is
  `HeadlampRules.ScatterStrength`: `ScatterShare` 0.16 (0.10 until #4368) × d² / (d² + r₀²), eased to 0 at the lamp's reach — the light on
  the spot falls with 1 / (d² + r₀²) while the lit patch grows with d². The spot follows the beam over 0.12 s. It casts
  no shadow, and the other players' lamps have none.
- **Other players (#3234):** the `GearLook.LampLit` bit of the presence's gear mask together with `Lamp` (switched on
  and worn; a bit, not a field, so the presence stays under the compression threshold; without `Lamp` it means light stones,
  which have no beam, #4917) re-sends the presence on a toggle; the
  client uploads the nearest four lit lamps within 48 m as `_Sc_RLamp*` arrays from each avatar's helmet along its head.

### Caves, tunnels and nights are dark (#3265)

A dug tunnel lit like tree shade along its whole length, and the eye adaptation brightening every dark scene ×1.78, made
a cave about as bright as noon. Caves and moonless nights are now dark — never pitch black (silhouettes stay readable) —
and the suit lamp, torches and glowing cave flora are what lights them. Expected (scene-linear vs. noon on open ground,
top face, sun-like star): a cave without light ≈ 6–7 % by day and ≈ 5 % at night (was ~100 % / 21 %), an open moonless
night ≈ 18 % (was 28 %). The shares are calculated for the plain light; the game look makes sunlit ground brighter by
day and gives the open night a cool fill of its own ([LOOK.md](LOOK.md) §1), and leaves the terms below as they are.

- **Mesher skylight** (`ChunkMesher.Skylight.cs` → `SkylightField` / `SkylightRules` in Client.Core, tested headless in
  `SkylightFieldTests`): open overhead → 1, except at the bottom of a one-block-wide well (≥ 6 of the 8 neighbours are
  walls at the cell's height: a 1×1 shaft, a narrow trench) — `WellLight` by the lowest wall above the cell: 1 block → 1,
  3 → 0.55, ≥ 8 → 0.25 (a one-block hole stays lit). Covered → max(the 5×5 kernel's open share, the shade floor
  0.55 × max(thin cover × depth fade, near opening)). *Thin cover* counts the light-stopping blocks between the cell and
  its column top (the block-light flood's rule — leaves, plants, glass, water, slim props and cutout cubes do not count):
  0–1 → 1, 2 → 0.5, ≥ 3 → 0, times the #1608 depth fade (full to 6 deep, gone at 14), so a crown or a one-block roof
  keeps 0.55 exactly as before. *Near opening* = the nearest column open at the cell's own height — the kernel's rings,
  then the 8 compass directions at 3–7 blocks — ≤ 2 → 1, linear to 0 at 8, times that opening's own skylight (the tunnel
  at the foot of a deep shaft is never brighter than the shaft's floor). The column window grew to 16 + 2 × 10 (the
  probes plus the opening's kernel); per-cell values are cached per build. Every skylight consumer keyed on ≥ 0.55
  (wet surfaces, snow caps, sway shelter, ground scatter, plant glow, height fog) reads exactly as before.
- **Sky ambient** (`BbtsSkyAmbient` in `AtmosphereCommon.hlsl`): `lerp(0.32, 0.78, sky) − 0.30 · saturate(1 − sky/0.55)` —
  unchanged from the shade floor up, 0.02 instead of 0.32 at sky 0, so a cave no longer follows the sun (noon vs. night
  differs only by the small `light` share). Used by `BlockAtlas` (URP; the Built-in pass repeats the formula), the
  meadow (`MeadowLight.hlsl`) and the Built-in `ScatterLit`; `Reports20261103WiringTests` pins all four. The flat
  `+ 0.05` is the global `_Sc_DarkFloor` (`BbtsDarkFloor`, default 0.045; unset reads as the default).
- **Water and glass** (`BlockAtlasTransparent`) get the mesher skylight (`TEXCOORD5`): their light is
  `sun × BbtsSkyLightScale(sky)` (the ramp normalised to the open sky: 1 / 0.73 / 0.03) plus the interior fill on
  sky-occluded panes; the night fill (`BbtsNightFill`) is gated by the skylight, the dark floor added below it, the sky
  reflection and the sun glint darkened by it, and the haze gets the real value. The body of open water has a light rule
  of its own (`BbtsWaterLit`, [LOOK.md](LOOK.md) §11).
- **Haze underground:** `BbtsHazeAmountScaled` × `lerp(saturate(sky·2), 1, camera exposure)` (not under water) — a long
  tunnel's far end no longer sinks into a bright sky-coloured veil.
- **Eye adaptation** (`EyeAdaptationRules`, Client.Core): the dark's boost (up to +0.9 EV) is capped at +0.35 EV
  underground — `AtmosphereProbe.UndergroundFactor`: at least three sky-stopping blocks over the head (rock, not leaves,
  glass or water; `ChunkMesher.StopsSky`) — and above ground eases from +0.2 EV at night to the old +0.9 EV by day, so a
  forest floor or a house at noon keeps its look (`ExposedToSky` is false under any tree crown, so it is not the signal;
  the models' light and the cosy damping key on `UndergroundFactor` too); toward the dark at 0.07 EV/s (~5 s to the cap), toward the
  light still 2.5 EV/s. `HeadlampRules.AdaptedBrightness` still counts a lit lamp as light (by how near its beam hits,
  see the headlamp section). The `[Atmosphere]` capture
  log line carries `adaptEv` and `modelLight`.
- **Models** (`LitColor`: creatures, avatars, doors, held items): key light, floor and fill × `_Sc_ModelLight`
  (`DarkLightRules.ModelLight`, set per camera in `Sky.OnBeginCamera` — previews and the menu keep 1): the world light's
  luma from 0.12 (moonless night) to 1 (noon), sinking toward 0.15 while the camera is underground, lifted by an interior
  fill. The glow pattern, the headlamps and the FX lights stay on top, so a hostile in the dark stays visible.
  On Medium and High on the desktop the figure's own place decides instead of the camera's ([LOOK.md](LOOK.md) §25).
- **Cosy grade:** the place factor of `Sky.CozyPlaceTarget` × `lerp(0.3, 1, camera exposure)` unless fixtures light the
  spot (`LampLight > 0.3`) — a dark cave gets no shadow lift, a lit camp in a cave stays cosy. Home is unchanged.
- **Own base:** a room of the player's own base (`AtHome`, not aboard) gets a gentle interior fill of 0.3
  (`DarkLightRules.HomeBaseFill`, `Sky.Dark.cs`), so a dug home without lamps is dim-cosy, not cave-dark. The distance
  haze still fades with the cabin fill only.
- **"Visibility in the dark"** (`ClientSettings.DarkVisibility`, 0–100 % in steps of 25, default 0): the dark floor
  0.045 → 0.15, the underground adaptation cap +0.35 → +0.7 EV and the models' dark value 0.12 → 0.4. The Brightness
  slider and the eye-adaptation switch stay as they were.
- **VEGA** (server): the lamp and torch hints count a player as underground from 3 light-stopping blocks overhead
  (was 6 blocks of anything; leaves, plants, water and glass no longer count — `GameServer.CoversFromSky`).
- The open night keeps `Sky`'s floor of 0.35; its colour is the moon's (`Sky.MoonLight`), and ground under the open sky
  gets the cool fill `BbtsNightFill` on top, gated by the skylight, so caves and tunnels do not see it. Measure the open
  night with the clip recorder before changing either.
- **Night sight** (#3414: the bio lab's preparation, a lit Ressaw lamp worn) lifts the dark again for its wearer only:
  `BioSenses.NightSight` (eased 0..1) is a `Sky` input like the lightning flash, and `NightSightRules` (Client.Core,
  `NightSightRulesTests`) give the raised light level (`LightDay` → 0.74 brightness, so the world light, the models'
  light and the ambient follow), the raised day of the sky, camera background, haze, legacy fog, mist, cloud band and
  clouds (`SeenDay` 0.65, applied before the weather tint), a cave fill on sky-less faces (`CaveFill` 0.8) and a star
  boost (×1.35). The time of day and the sun stay, so stars and moons stay; the eye adaptation counts it as light
  (`AdaptedLight`). `NightSightWiringTests` pin the wiring. Details: [BIO_LAB.md](BIO_LAB.md) §16.

### Automatic preset calibration (#1423, #3279–#3283)

A **new install** on every platform starts with `ClientSettings.PresetAuto` on: desktop on Medium, the browser and
tablets on Low. A preset picked by hand in Settings → Graphics clears the flag for good. Existing installs load the flag
as off, so their saved preset never moves. The rules are Unity-free in Client.Core (`QualityCalibration`, tested in
`QualityCalibrationTests`); three places feed them:

- **Session start** (`AutoQualityCalibrator.SessionStart`, in `AppShell.Awake` before the first `Apply`): **Medium →
  High**, and only on a **world measurement** taken at Medium on the same GPU (`ClientSettings.AutoWorld*`). The menu
  backdrop is a space scene without terrain, SSAO on ground, shadow cascades or grass, so it cannot vouch for High. (Since
  #3705 it is the corvette before a real "varied" world, simpler on Potato/Low — see
  [CLIENT_SHELL_AND_ASSETS.md](CLIENT_SHELL_AND_ASSETS.md) § "Menu backdrop and first impressions".)
  The same measurement decides **with how many pixels Medium is drawn** (#4887, below).
- **Shell sample** (`AutoQualityCalibrator`, 6 s warm-up + 15 s over studio logo, title and main menu; the first-start film only counts as warm-up, and the verdict falls in the menu, the save select or the multiplayer screen): one
  notch per session — down when the wall-clock median is over 40 ms, up **at most to Medium** when there is headroom.
  A step down from High remembers the GPU (`AutoHighRejectedGpu`); High is not tried on it again.
- **World** (`WorldPerfWatch`, after `WorldReady` + 12 s, never during a cutscene, the space view, loading or an
  unfocused window): one 20 s sample per session, kept only for the next start. A slow world **never changes a
  setting** by itself. Instead, a 30 s window with a median over 40 ms shows the `ui.perf.slow_hint` toast once per
  session — for hand-picked and auto presets alike, unless Potato and a view distance of 2 leave nothing to lower. A slow
  sample taken on battery is not kept: plugged in, the same laptop may be fast enough.

**Headroom.** With GPU time, the GPU p90 × the preset's cost factor has to fit 80 % of the 16.7 ms budget, and the
wall-clock median has to stay at or under 20 ms (a CPU that already misses 50 fps gains nothing). The GPU time comes
from `FrameTimingManager` (`GpuFrameTime`; Player Settings → Frame Timing Stats is on). Without GPU time — the browser,
or an API without timer queries — the VSync-capped wall-clock p90 has to stay under 18 ms. A software renderer
(Microsoft Basic Render Driver, llvmpipe, softpipe, SwiftShader) and a laptop on battery never step up.

**The High cost factor** (`QualityCalibration.HighGpuCostFactor = 2.7`, #3283, #4887). PerfProbe on 2026-12-31, reference
laptop (Ryzen 9 PRO 7940HS, RTX 2000 Ada Laptop GPU, Direct3D 12), seed 424242, 1600 × 900, view distance 8, a quiet
machine, both presets with the same build:

| GPU p50 / p90 | idle | walk | open ground (`-perfOutdoor`) |
|---|---|---|---|
| Medium | 6.26 / 6.50 ms | 6.71 / 8.06 ms | 9.46 / 9.75 ms |
| High | 14.45 / 14.91 ms | 16.59 / 21.61 ms | 21.80 / 22.42 ms |
| High ÷ Medium (p90) | 2.29 | 2.68 | 2.30 |

The factor lies at the top end of these ratios, because walking is what the world sample mostly sees. With it a step up needs
a GPU p90 of at most 4.9 ms in the world sample at Medium. The reference laptop reads 6.5–9.8 ms there and stays on Medium; a
GPU about 1.7 times as fast gets High. (This build still had the shader version that was dropped afterwards, see the section on
the lighter Medium. It saved 0.3 ms on this card, so without it the ratios are a little lower and the factor keeps a margin.)
Only this step uses the factor: the menu's step to Medium compares with 1.0, and the browser has no GPU time and does not offer
High. The world sample is kept with the GPU's name but without the version of the game that took it, so the first start after an
update that made Medium dearer still judges by the cheaper sample.

*Before the lighter Medium* (2026-12-25, the same laptop, seed and window) the GPU p90 was 9.1 / 16.2 / 14.5 ms on Medium and
18.6 / 32.8 / 33.2 ms on High (idle / walk / open ground), 2.05, 2.02 and 2.30 times as much, and the factor was 2.2. ⚠ That run
was noted with view distance 12, but until 2026-12-31 the probe cut `-perfVd` down to 8 without a word. Whether it saw 8 or 12
chunks is not known, so do not compare its times with the table above.

*The first measurement, which gave 2.0:* PerfProbe on 2026-11-06, the same laptop and seed, view distance 8, 30 s idle +
30 s walk, quiet machine. ⚠ Until #3954 (2026-11-23) the probe did not skip the prologue cinematic, which has held the
camera on a fresh world since the cutscene director came (2026-10-12) — so these numbers were most likely taken during the
prologue's camera flight, not in the player's view:

| Preset | VSync | idle: fps · GPU p50 / p90 | walk: fps · GPU p50 / p90 |
|---|---|---|---|
| Medium | on | 60 · 8.2 / 8.7 ms | 58 · 10.4 / 14.8 ms |
| Medium | off | 70 · 10.6 / 15.2 ms | 61 · 12.7 / 14.8 ms |
| High | off | 42 · 21.8 / 25.2 ms | 43 · 20.5 / 22.8 ms |
| High | on | 38 · 22.7 / 26.0 ms | 37 · 22.0 / 23.7 ms |

High cost 1.5–3.0 × the GPU p90 of Medium in the same spot (about 1.6 while walking, up to 3.0 in the settled idle
view). The main thread stayed at a 6–7 ms median on both, so the step was GPU work. The laptop stayed on Medium: its world
sample read "median 16.7 ms, p90 18.6 ms, GPU p90 16.1 ms — no room for High", matching its 37–43 fps on High. The menu
itself cost 5.2 ms of GPU p90 at Medium. Measure on a quiet machine: a second game rendering at the same time (a parallel
clip capture) doubled `gpuFrameTime` in a first run.

PerfProbe (`-perfProbe -perfPreset <name>`) writes the GPU p50/p90 next to the wall-clock numbers and switches
`PresetAuto` off for its run, so a re-measurement only needs the same command line on a quiet machine.

**What Medium could save** is measured with `-perfOutdoor 15 -perfSweep medium -perfSweepRounds 3`; the list of its parts is in
[CLIENT_TESTING.md](CLIENT_TESTING.md). These are switches of the probe; the preset itself is unchanged. `fineblocks` (the short shaders
of Low) is an upper limit, it takes the whole finer look away.

### One table for what a preset draws, and a lighter Medium (#4884–#4888)

Medium is what a new desktop install starts on, so it has to run on weaker graphics cards too. On a Radeon 780M (a processor's
built-in graphics, 1920 × 1080, view distance 8) it did not: about 50 ms of GPU time a frame, 20 fps, where Low needs 17 ms. Medium got
lighter in two steps; **High, Low, Potato and the browser draw what they drew before.**

Measured on that card on 2026-12-31, both Mediums under the same conditions: PerfProbe, seed 424242, 1920 × 1080, view distance 8, a quiet machine,
the whole 3D resolution. "Now" is the build with this change, still with the shader version that was dropped afterwards (see below):

| GPU p50 / p90, Radeon 780M | idle | walk | open ground |
|---|---|---|---|
| Medium before | 34.8 / 41.0 ms | 53.2 / 81.1 ms | 48.3 / 50.4 ms |
| Medium now | 25.1 / 27.3 ms | 29.7 / 36.8 ms | 31.9 / 35.0 ms |

What is left there, from a sweep of that build (three rounds, outdoors): the near crowns cost 7.6 ms, their tufts 1.0 ms, and 75 % of the 3D
resolution (step 2) saves another 7.8 ms, where the prediction below says 8.1 ms.

**1. The numbers** that a measurement moves are one Unity-free table, `GraphicsTierRules` in Client.Core: change them there and nowhere
else (`GraphicsTierRulesTests` pins the other presets).

| | Medium before | Medium now | High |
|---|---|---|---|
| samples per pixel while drawing (SMAA runs after it) | 2 | 1; with SMAA switched off 2 | 4 |
| reach of the sun's shadows | 70 m | 50 m | 150 m on a desktop |
| depth of field in play | yes | no | yes |
| blur pass of *Soft distance* (the softer far textures stay) | yes | no | yes |
| near crowns as clusters / with a shadow of their own shape | 24 m / 22.5 m | 18 m / 12 m | 48 m / 28 m |
| leaf tufts behind them: end / budget | 48 m / 8000 | 40 m / 5000 | none |
| all balls of light together | 4 screens | 2.5 screens | 8 screens |

The samples and the reach are applied by one helper for `Apply()` and `ApplyCameraLook()`: the SMAA row of the settings calls only
the second, and nobody may be left without any edge smoothing. The samples belong to the pipeline, SMAA to each camera. So on Medium
a camera that draws to the screen has no smoothing unless it is given SMAA: `ApplyCameraLook()` does it for the world's camera, in
the main menu for the backdrop's; the build editors take nothing of the preset's look but the smoothing (`SmoothEdges`, which leaves High's four
samples alone). `GraphicsTierRulesTests` lists every script that makes a camera. One that draws into a texture has the texture's samples.

**Not a step: a shader version of its own.** Medium draws with High's shaders and zeros in the globals of High's parts; a version of the
blocks, the water and the models without those parts was built and measured on 2026-12-31 (three rounds outdoors, view distance 8), and it
made the picture 0.30 ms *slower* on the Radeon 780M (0.08 to 0.46 ms; 1920 × 1080) and 0.31 ms faster on the RTX 2000 Ada (0.27 to 0.34 ms;
1600 × 900). It was dropped (#4886), because the card it was meant for gained nothing and it cost a keyword, more shader variants
and a rule for every new switch of High.

**2. Fewer 3D pixels on a slow card** (`QualityCalibration.MediumScale`). Only at the start of a session, only from a world
measurement on Medium on the same graphics card, and only while the game chose the preset and the player left the *3D resolution* alone:

- GPU p90 over 25 ms (without a GPU time: a median over 35 ms, so a frame rate held at 30 is not slow) → the largest of 100, 85, 75 and 65 % that is predicted at 22 ms or less,
  else 65 %. The prediction is `gpu × (0.42 + 0.58 × pixels)`: on the 780M half the pixels saved 14.1 of 48.9 ms.
- Later one step up again when that is predicted at 20 ms or less, so it does not swing. Without a GPU time never: VSync holds the
  median at the display's rate, which says nothing about the room there is. Such a machine stays where a slow measurement put it
  until the player moves the row.
- A measurement from before the lighter Medium has no scale in the settings file (`AutoWorldScale` 0) and changes nothing: that Medium
  cost more. The first world after the update measures anew.
- A slow frame with a GPU p90 under 20 ms is the processor's, and fewer pixels would not help.
- The interface always keeps the screen's resolution. FSR sharpens the picture. The settings row shows "100 % (automatic: 75 %)"; the first
  step there, or any preset picked by hand, ends the automatic for good or until Medium is automatic again. A measurement with fewer
  pixels never counts toward High, and the preset itself is still never lowered by a slow world.

### Fog banks in the air (#3273)

The haze is mixed into the surface a pixel hits, so on its own it can never hang a bank of mist in front of the open sky.
`MistCards` adds a few large, soft, camera-facing cards over the valleys — the rule of the package is *a few large cards,
never many small particles* (Valheim's thousands of fog particles are a known frame-rate sink; its mods replace them with
a few ground-mist planes).

- **Placement:** a pool of cards 6–20 m wide (height 32–50 % of the width) in a ring 15–70 m around the camera, at
  `AtmosphereProbe.FogFloor` + 1–4 m. A spot holds mist only where the highest ground under the card's footprint (five
  column scans) lies at most 3 m above the fog floor — never on a hill, a ridge or a tree crown, never inside the ground
  or a parked hull (`LandedShipCovers`). Over open water a card keeps only 12 % of its opacity (`MistCards.OverWater`),
  where a single bank would stand out as a blot. Cards drift with the smoothed wind (0.25 + 2.2 × wind m/s), live
  45–100 s, fade in and out over 6 s, breathe a little in width, and their two noise offsets evolve; a card that leaves
  the ring, outlives its life or is walked into dissolves and comes back elsewhere.
- **Fades:** per card toward the far edge of the ring (the last 15 m) and while the camera would stand in it; per pixel
  in the shader nothing within 2 m of the camera, fully there from 10 m (`MistCardRules.PixelNearFade`) — never "in your
  face" —, thinning out over the last metre above the low ground (`_Sc_MistFloor`) and gone in clear air beyond 5–14 %
  of the far view, where the air itself is the mist. Soft particles from Medium (`_Sc_ScreenFx` × `_Sc_SoftParticles`, 2
  m).
- **Look:** count and opacity from `Sky.MistStrength01` (the world's mist × time of day × weather — dawn, dusk and fog
  weather strongest): nothing below 0.1, the whole budget from 0.55, a card's peak alpha 0.15–0.55. The colour is the
  height fog's own lit mist colour, read in the shader from the shared include (`BbtsHazeMix(wp, (0,1,0))`), so a card
  is the mist the land behind it sinks into; toward a low sun it takes at most 12 % of the sun's warmth and grows
  thinner (`CardMist`). The card itself sits inside the haze (`BbtsHaze`). The shape is not baked: a soft ellipse whose
  rim the tileable noise bites into (`MistNoise` in Client.Core → `MistNoiseTexture`, 128² RG, mip-mapped; the fine
  octave is sampled at twice the tiling, so the wrapped offsets never show a seam).
- **Gate:** only under the open sky — the probe's eased camera exposure × (1 − underground); never aboard, on a station,
  on a spacewalk, above the atmosphere line, in the flight view or under water.
- **Budget:** Potato 0 · Low 4 · Medium 10 · High 20, the browser (and other light devices) none
  (`MistCardRules.Budget`), behind *Settings → Atmosphere effects → Fog banks* (`ClientSettings.FogBanks`). On top a cap
  on the screen area all cards in front of the camera cover (Low 0.6, Medium 1.0, High 1.4 screens): the largest (=
  nearest) card dissolves first. All cards are ONE dynamic mesh written far to near every frame (one draw call, correct
  blending order), `MistCard.shader` (URP only, always-included).

### The sea of clouds and the dome clouds at altitude (#3272)

The haze shader's cloud band is what you stand in between the world's `CloudBaseY` and `CloudTopY`; two client pieces
complete it from the outside.

- **Sea of clouds** (`CloudSea`, Medium+ on a desktop, *Cloud fog* switch): a flat disc (a centre vertex and 40 rings ×
  64 segments, radii growing as (k/40)^1.6, 90 % of the far plane wide, 300–2000 blocks) follows the camera in XZ at
  `CloudTopY`. `CloudSea.shader` cuts the cloud out of world-fixed noise — the coarse octave drifts with the wind, the
  fine one (three times the tiling) evolves on its own, both wrapped at one tile — with the threshold from the weather's
  cover (`Sky.CloudBandCover01`, the same `CloudBandRules.Cover` the band uses): nothing on a clear day, holes with
  clouds, nearly closed in rain (`CloudSeaRules.Threshold/Opacity`). A third sample toward the sun gives the billows a lit
  and a shaded side; the colour is the band's own lit colour (`_Sc_CloudBandColor`), so the cloud you climb out of is the
  cloud below (the C# side's cloud-colour tint stands in while no band colour is set). The rim fades out, the distance
  haze takes it into the horizon, and with the depth texture it melts into the mountain flanks that pierce it (8 m).
  Visible only from above: it fades in from 1 m under the top to fully there 6 m above it
  (`CloudSeaRules.DeckVisibility`); inside the band the band term is the cloud. Never in space, on a station, aboard or
  underground. The class is not called `CloudDeck`: that name is the dome clouds' drift (#3202).
- **Dome clouds** (`Clouds`): the low cumulus and stratus fade out while the camera climbs through the band
  (`CloudSeaRules.DomeLowFade`: all below the base, none above the top), so they no longer hover overhead while you stand
  in a cloud or look down on the sea; the high cirrus stay. Only by height — on a world without a band nothing changes.

### Distance softness on worlds with air (#3461, #3462)

The haze only blends colour; the far field kept its full pixel sharpness, so point-filtered textures flickered and showed
mip bands at distance, and the seam to the coarse far terrain stayed visible. Two parts soften the far part of the haze —
both **barely noticeable** on purpose, both only where the world has air. The gate is the server's
`AtmosphereDensity > 0`, not "the haze is on": the crystal world keeps a haze but has no air and stays as sharp as the
moons, asteroids and the void. The rules are `DistanceSoftLook` (Client.Core, headless-tested). `Sky.Mist.cs`
`ApplyDistanceSoft` turns them into two globals, `_Sc_DistSoft` and `_Sc_DistSoftRange` (layout in the
`AtmosphereCommon.hlsl` header). They are zeroed by `ClearMist`, faded out indoors and under water, and empty for
preview cameras (their `_Sc_Fog` is off).

- **One switch (#3480, Lyxette "I want my far view back"):** *Soft distance* (`ClientSettings.DistanceSoftness`)
  governs both parts — `Sky.TextureSoftEnabled` is the stored switch (every preset; the browser has no row and keeps the
  default), `Sky.DistanceSoftEnabled` the same switch gated to the blur's presets. Before, the texture softening rode on
  *Distance haze* alone and stayed on with *Soft distance* off.
- **Clear-weather range (#3481):** both parts run on the world's clear-weather haze range, not the weather-shortened
  one: `DistanceSoftLook.ClearHaze(FarHaze.BaseFar(chunk edge, far view, air), chunk edge, persistent mist, air)` —
  the storm, the night, fog weather, a festival, sand and ash storms and the dawn haze still pull `_Sc_Fog` in, but no
  longer drag the softening close (a storm used to put a building at middle distance at the band's full strength). The
  blur band begins at `DistanceSoftLook.BlurBandStart` = max(40 % of the clear range, the streamed-chunk edge): real
  blocks are never blurred, only the far terrain; with the far view off the haze ends at the chunk edge and nothing is
  blurred. `_Sc_DistSoftRange` = (texture ramp start, end, blur band end).

- **Texture softening (#3461, every preset, the browser too, rides on *Distance haze*):**
  - `BlockAtlas.shader` fades a texel toward its tile's average colour along the clear-weather haze
    (`BbtsDistSoftTexture`: strength × the linear term from `_Sc_DistSoftRange.x` to `.y`). The strength is 0.25 in
    thin air and 0.35 in thick air, reached at the clear haze end.
  - The average is one explicit-LOD tap of the atlas's mip with exactly one texel per tile: mip 6 of the 64-px tiles,
    or mip 5 under Potato's global mip limit, which halves runtime textures. Sky sends that mip in `_Sc_DistSoft.w`.
  - A cutout tile's black holes are divided out (mean / alpha).
  - The alpha is never touched, and the normal map and the parallax fade by the same share.
  - It is deliberately **not** a mip bias: with point filtering that only moves the hard mip bands closer, and the
    cutout leaves would lose coverage (distant trees thinning out).
  - Silhouettes stay crisp, so a village or a creature far away is as easy to spot as before.
- **Soft distance (#3462, High on a desktop client — Medium had it until #4885 —, own switch *Soft distance*, `ClientSettings.DistanceSoftness`):**
  - `DistanceSoftView` enqueues `DistanceSoftPass` on the world cameras at `BeforeRenderingPostProcessing`, after the
    transparents and the heat shimmer and before bloom, while `Sky.DistanceBlur01 > 0`.
  - The passes:
    1. the camera colour to quarter resolution (four depth-aware taps per 4×4 block), with the scene's distance in alpha;
    2. a depth-aware, separable 7-tap gaussian;
    3. a depth-aware upsample blended over the camera colour with
       `blend × smoothstep(band start, band end, distance)` (`_Sc_DistSoft.z`, `_Sc_DistSoftRange.z`).
  - The blend is 0.4 (thin air) to 0.5 (thick air). The band starts at 40 % of the clear-weather haze range, never inside
    the streamed chunks (#3481), and is full at the clear haze end.
  - The sky stays sharp:
    - far-plane pixels (open sky, the sun, stars, aurora, rings, clouds against the sky) get weight 0;
    - the moons and planets of the surface sky (`SkyBodyPhase`, opaque with `ZWrite On` at 60–460 m, inside the band)
      write stencil bit 64, and the composite binds the camera depth-stencil read-only and skips them;
    - a pixel without a neighbour at a similar distance (a thin silhouette against the sky) stays sharp;
    - the downsample is depth-aware over its 2×2 pixels (only those at the nearest surface's distance count), so the sky's
      colour never bleeds into a ridgeline texel.
  - Transparents stay sharp: the depth texture is copied after the transparents (`m_CopyDepthMode: 1`), so moving the pass
    before them would force a depth prepass. Instead the particles (`Particle`, `ParticleAlpha`: rain, snow, sparks, dust)
    and the world-space labels (`WorldText`) write the same stencil bit 64 — their pixels read the depth of the hills
    behind them and would otherwise be blurred with those hills. Smoke (`ParticleSmoke`) is soft anyway and does not.
  - It is off with *Reduced effects*, with the haze off, in the flight view, indoors and under water, and it fades out
    underground (`AtmosphereProbe.UndergroundFactor` — not the camera's open-sky exposure, which is 0 under any tree
    crown and would switch it off for a player looking out of a forest).
  - It never runs in the browser: the WebGPU render-texture pitfalls and the frame budget. `DistanceSoft.shader` is
    always-included and in `ShaderPrewarm` (desktop), so it still compiles for WebGL.
  - Cost: measured with PerfProbe (High, 1080p, `-perfFeature softdist=off` for the A/B): at half resolution about 0.9 ms
    GPU, consistently — over the ~0.5 ms budget. Quarter resolution plus a cheap eye-depth early out in the composite (the
    near and middle ground never reach the world-position maths) brought it inside run-to-run noise (on − off −0.35 /
    +0.45 ms over two pairs).
  - Fallback if a graphics API ever makes the stencil route unreliable: move the surface-sky body materials to a queue
    after the opaque depth copy (2501). They then read as far plane, but they would drop out of the water reflections,
    which reflect via the opaque copy.

### The sky sits behind the landscape (#1582, #4059, #4060)

Everything in the surface sky is a mesh at a finite distance, but the far view draws terrain to 1024 m (2048 m on High):
whatever lay beyond such a mesh was painted over by it. Two cures, one rule — **terrain at any distance covers the sky**:

- **The domes** (stars, nebula, atmosphere; #1582): the vertex shader puts them ON the far plane (`z = w × 1e-6`
  reversed, `w × (1 − 1e-6)` OpenGL), queue `Geometry+499`, ZWrite Off — drawn only where nothing else was.
- **The sky bodies, their ring discs and the planet's own ring band** (2026-11-27 — the ring "jutted up from the middle
  of the landscape", a setting moon stood in front of the hills): they need depth among themselves (a moon before its
  planet, a disc before and behind its sphere), so `SkyDepth.hlsl` squeezes their depth into a thin band just IN FRONT
  of the far plane instead: `2e-6 × (1 + 460 / distance)` depth units from it, the ring band at the nearest layer
  (`8e-6`). With the 0.1 near plane all terrain nearer than ~2200 m (farClip 2688) / ~1270 m (1408) / ~720 m (the
  browser's 768) is in front of the band — always beyond the far view's reach — and the domes (1e-6) stay behind it;
  24-bit depth still separates a moon's front from its back by ~9 steps. Switched by the material float `_SkyDepth`
  (`SkyBodyPhase`, `PlanetRing`; 0 = real depth for the space view and the cockpit hologram), set every frame like
  `_DayLight` (a set-once material switch did not reach WebGPU, #2843). The ring band and the bodies' ring discs draw at
  queue 2500 (after the domes, before water and clouds, inside the opaque copy, so they also show in water reflections).
- **The dome clouds** (`Clouds`, `Cloud.shader`) sit in the band's nearest layer too (`_SkyDepth` 2), in the transparent
  queue: the far land reaches further out than their cards stand, and no cloud may hang before a far hill.
- **The mountain ranges at the horizon** (`FarRanges`, [LOOK.md](LOOK.md) §20) stand a hair before that layer
  (`8.8e-6`): behind all land, in front of every cloud and moon. They draw at queue 2498, after the land and before the
  stars and the dome, and write depth.
- The **sun disc** needs neither: it draws before all opaque geometry (`Background+10`, ZTest Always). The sun rays,
  shooting stars (20–70° up) and the aurora (really 130 m+ up in the air) keep real depth on purpose.

### Real-time indirect light (#4361, ADR 0023)

On the **High** preset the **Windows** client traces the light that does not come straight from the sun: sky light
through a cave mouth or a window, the sun's bounce in the colour of what it hits, the glow of lava, crystals and lamps.
It is Unity's Surface Cache GI (Unity 6.7, compute shaders), one of the *Details (High)* switches
(`ClientSettings.HighIndirectLight`, on by default). [ADR 0023](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md)
holds the decision and the tier rule.

| Tier | What it gets |
| --- | --- |
| **High, Windows client** | the traced light, with its own switch; off = the classic picture |
| **High, Linux and macOS client** | the classic picture (the build does not carry the technique yet) |
| **Medium, Low, Potato** | unchanged: baked block light and flat fills |
| **Browser** | unchanged; Unity's compute shaders do not exist for WebGPU or WebGL |

- **The gate.** `IndirectLight.Supported` = desktop class, compute shaders and a build that carries Unity's renderer
  feature; `IndirectLight.Active` adds the High preset and the player's switch (`HighDetails.Configure`). Where it is
  not supported the switch does not show and nothing in `IndirectLight*.cs` runs.
- **The renderer.** `IndirectLightBuild` (editor scripts) copies the High renderer, adds
  `SurfaceCacheGIRendererFeature` and appends it to the URP asset before a Windows build, and removes it again after
  the build — it is not committed. The gameplay camera selects it while the light is on (`IndirectLight.RendererFor`
  from `ClientSettings.ApplyCameraLook`); every other camera keeps the classic renderer, the clip recorder's clone
  camera included (a camera on the lit renderer gets a light cache of its own). The feature is found by its type name,
  which exists only on targets Unity supports, so the client compiles everywhere.
- **The guard** (`IndirectLight.Guard.cs`; the decisions in `Client.Core/IndirectLightGuard.cs`). Unity's scene tracking
  switches itself off in a player after 64 frames in which nobody asked it for changes, and the next frame that uses the
  light then throws in `SurfaceCacheWorldAdapter.UpdateMeshRenderers`, every frame, so nothing is drawn any more. The
  feature is therefore released after 32 frames that did not use the light and built anew by the first one that does.
  - *Used* means that the gameplay camera really draws with it. A camera that begins and draws nothing does not count
    (`Draws`): an empty culling mask (`CutsceneStage` blinds the world camera that way for the length of a synthetic
    stage), nothing to draw into, another renderer. Until #4671 these frames counted, so a stage of more than 64 frames
    broke the light the moment the world came back.
  - *When it fails all the same,* the logged exception is recognised by its stack, and the next frame builds the light
    anew. Three failures within a minute switch the session to the classic light, the way the player's switch does; the
    next world tries again.
  - *The crash report* carries what the guard knew under `indirectLight`: `idleFrames` (before the failing frame),
    `longestIdleFrames`, `blindFrames` (begun, nothing drawn), `framesSinceBuilt`, `renewals`, `secondsInSession`,
    `failures`, `givenUp`. A small `framesSinceBuilt` means that a fresh light failed: then the cause is another one.
- **The rays' scene** (`IndirectLight.RayScene.cs`): chunk renderers within 96 m of the camera carry rendering layer
  bit 8 (`SweepNear`, 8 m of slack so a chunk does not flicker in and out), the sun carries it too. A chunk mesh
  for the rays keeps raw vertex and index buffers and only the sub-meshes it has faces for
  (`ChunkMesher.ToMeshes(worldChunk: true)` → `IndirectLight.LayOut`), with the glowing faces moved into a sub-mesh
  of their own on a twin of the block material that Unity treats as emissive. Switching the light re-meshes the loaded
  chunks through the look's mesh key (`GameBootstrap.LookTier.cs`).
- **What the rays know of a surface.** They render each material's `Meta` pass, which has no per-vertex data. Two
  32×32 tables, one texel per atlas tile, stand in for it: `_Sc_IndirectTileGlow` (how strongly the block glows,
  `ChunkMesher.EmissionOf`) and `_Sc_IndirectTileTint` (#4363: the colour this world gives a plant or its bark,
  `ChunkMesher.WorldTintModeOf` + `GameBootstrap.WorldTintOf`, republished in `RebuildFloraTints`). A new table bumps
  `_Sc_IndirectTileVersion` on the block materials, because Unity re-renders a material's colours only when the
  material changes.
- **The sun.** The game keeps its sun lamp shining all night and darkens the night in the block shader. Unity's light
  would take the lamp at its word — a sun shining up from under the ground. `IndirectLight.MatchSun` sets the lamp's
  bounce to 0 below the horizon and to the level the block shader gives the sun above it.
- **The block shader** (`IndirectLight.hlsl`, the `_SCREEN_SPACE_IRRADIANCE` variant of `BlockAtlas.shader`): with
  `_Sc_IndirectLight.x` = 1 the sky ambient and the indoor fill make way for the traced light (all but a share, see
  *The shade* below), and the baked block
  light keeps 35 % (`_Sc_IndirectLight.y`) — glowing blocks light their surroundings through the rays then. The sun,
  its shadows, the lamps, the cool night fill and the dark floor stay. Unity reads surface normals from a
  `DepthNormals` pass, so the opaque world shaders have one (`BbtsFlatNormal`: the face normal from screen-space
  derivatives); `IndirectLightShaderStripper` removes those passes from every build without the light. URP then fills
  the camera's depth texture from that prepass too, so an opaque shader without the pass is missing from it while the
  light is on (ambient occlusion, light shafts, soft distance and water depth read it): the fur shells
  (`CreatureCoat`, a few centimetres over a body that is in it) and the sky bodies have none on purpose; a new opaque
  world shader needs one.
- **The shade (#4371).** The traced light alone left shaded places far darker than the fills it replaced. It counts how
  much sky a spot really sees (a wall half at most, a forest floor under closed crowns about a tenth — leaves are solid
  for the rays), its sky is `RenderSettings.ambientLight` (about 0.61 at noon, against the fill's 0.69 on every open
  face), the dark block textures bounce little of the sun (hit colours 0.05–0.14), and the mesher's edge shade darkened
  a corner that the traced light had already darkened. Calculated at noon against the classic picture: a wall in open
  shade 54 %, the foot of a cliff 32 %, a forest floor 23 %, a room in a base by day 36 %; sunlit ground 95 %. So the
  two fills keep a share under the traced light (`IndirectLightRules.ClassicFillShare` 0.3 → `_Sc_IndirectLight.z`; the
  fill follows the baked skylight, so caves and tunnels stay dark), and the traced light gets only part of the edge
  shade (`EdgeShadeSpare` 0.5 → `.w`: `lerp(faceAo, 1, 0.5)` in place of `faceAo`). With both: wall 82 %, cliff foot
  60 %, forest floor 50 %, room 60 %. Under the open sky the share rises with the sun to 0.45 (`OpenDayFillShare`;
  `IndirectLightRules.OpenDay`, handed over by `Sky` every frame through `IndirectLight.SetOpenDay`), because the game
  look's sun is stronger there too; at night, in the evening, underground and where an indoor fill lights the room it
  stays at 0.3. Unity's own light keeps its strength. The eye adaptation works from block data, not from the picture;
  aboard a ship or a station it counts the indoor fill only by the share that is left
  (`IndirectLightRules.InteriorFillShare`, `AtmosphereProbe`). The maintainer chose the values in a test build that
  switched between both states. By day the rays' sky and the traced light of open shade take the hue of the look's shade
  (`IndirectLight.Look.cs`, [LOOK.md](LOOK.md) §1).
- **A parked ship's cabin** gets none of the traced light (`BbtsCabin` in `BlockAtlas.shader`): the rays do not know the
  hull and would light the cabin like open ground.
- **Fixed values:** reach 96 m, light volume 128 m with 4 cascades at Unity's *High* quality, baked block light share
  0.35 (0.72 at night on natural ground, except for melt's light), melt 4 times and, after sunset and while the player is
  under rock, crystals and glowing plants 2.5 times as strong to the rays as their faces look, but not on worlds whose ground
  is crystal (`IndirectLightRules.RayGain`, `GlowDay`, in `_Sc_IndirectTileGlow`), classic fill share 0.3 (0.45 on an open day), edge shade spare 0.5.
- **Limits.** Only block faces (the chunk meshes) read the traced light. Plant bodies, grass, creatures, players and
  particles keep their classic light and neither shade nor bounce the rays; water and glass let the rays through;
  terrain beyond 96 m does neither; rainbow, palette and bred plants, dyed blocks and painted hulls show the rays
  their tile as painted; the seasons' tint and the glowing plants' day fade do not reach the rays.
- **Cost.** About +4 ms a frame on the reference laptop (High, window 3840×2224, render scale 0.6; final build of
  2026-12-13, one run each: walking 20.9 → 25.2 ms, outdoors 20.8 → 24.9 ms). The Unity 6.6 build ran High at 22.1
  and 21.2 ms there, so against the game before this change the light costs about 3 ms.
  Measure with the built-in probe: `-perfProbe -perfPreset High` against the same run with
  `-perfFeature indirectlight` (switches only this detail off). `BBS_INDIRECT_LIGHT=0` builds a Windows player
  without the technique.

## Design rationale worth keeping

- **Why URP.** TAA, SSR, a maintained post stack, Forward+ many-lights and Shader Graph are first-class
  in URP and awkward in Built-in RP; URP is where Unity's investment goes. The cost (porting the hand
  shaders, re-verifying the always-included list, re-testing presets) was paid; the maps and shader math
  port directly so nothing was wasted.
- **Stay stylized, not photoreal.** Audience is a father-son game — readable and "schick" over photoreal.
  Every effect is **preset-gated** (Potato/Low/Medium/High via `ClientSettings`) and must stay fine on a
  mid-range PC.
- **Procedural-first asset rule.** Derive normal/height/variant maps from the existing colour tiles
  (e.g. Sobel height→normal) before reaching for AI-gen or hand-authored maps. The voxel world's simple
  silhouettes mean surface-detail fakes (normal/parallax/shells) buy a lot of look for little cost.
- **No real URP lights for placed lights.** Real lights would leak through walls and cap the count; coloured block light
  stays a baked voxel flood-fill (TEXCOORD3) with directional shading on top. It is baked **per corner**, not per face:
  each vertex averages the open cells meeting at that corner (fluid tops since #1701, opaque faces since #2881, devices,
  terrain forms and the bevelled edges as well), so neighbouring faces agree along their shared edge and a lit floor or
  wall reads as one surface instead of a grid of block-sized tiles. In the shaders every world surface sends the baked
  light through one function, `BbtsLampLight` (`AtmosphereCommon.hlsl`): the lamp's own colour to the end of its reach,
  a fall-off at night under the open sky, a shoulder close to the lamp ([LOOK.md](LOOK.md) §21). Because a lamp lights
  up to eight cells into the neighbouring chunks, a block edit re-meshes every chunk its light can reach (#2951): a lamp
  placed, mined or recoloured, or a cell turned from light-stopping to open (or back) inside a lamp's reach, dirties the
  chunks around it by `ClientWorld.LightReachThrough` (the steps the light can still travel from that cell) via
  `LightReach.ChunksTouched`; a stored chunk with lamps also refreshes its edge and corner neighbours. Before, only the
  edited chunk rebuilt and a pool of light stopped dead at the next chunk border.

## Roadmap (research, not yet implemented)

Ordered by impact ÷ effort. These are the next polish milestones; each is preset-gated.

- **Shell texturing beyond grass:** the grass carpet shipped with the High details (#3056); fur on furred creatures
  shipped as geometry with the game look ([LOOK.md](LOOK.md) §7); short turf on mossy rocks / flora is still open.
- **Parallax on shaped blocks:** POM shipped for cube faces (#3055); ramps, domes and cones need UVs that follow
  their tangents first.
- **Beams from torches and lava:** the volumetric march carries the sun (#3060) and the suit lamps (#3232); placed light
  would need the FX lights as point sources in it.
- **Translucency / fake SSS:** shipped for leaves and plants (atmosphere package) and, on Medium and High, for ice and
  crystal blocks as a drawn depth ([LOOK.md](LOOK.md) §4); still open for thin fauna membranes.
- **Reflections:** room probes shipped (#3057); SSR for wet floors / hull is deferred (risky full-screen pass, low ROI).
- **Decals:** scorch marks and craters shipped (#3058); scanner pings are still open.
- **Triplanar mapping** for sloped/carved faces — unblocked now that non-axis geometry exists (shaped
  blocks incl. ramps/domes/cones, mesh flora).

## Key files

- `client/Assets/BlocksBeyondTheStars/Shaders/AtmosphereCommon.hlsl` — what every world shader shares: the light rules
  (sun, shade, night, lamps), the haze, the horizon's colours, sway, wetness and snow.
- `client/Assets/BlocksBeyondTheStars/Shaders/BlockAtlas.shader` — lit block shader (normals, sun, lamps,
  emission, foliage AlphaToMask).
- `client/Assets/BlocksBeyondTheStars/Shaders/BlockAtlasTransparent.shader` — depth-aware water + refraction +
  glass + falling water's strands (`BbtsWaterFall`); the surfaces themselves (water, mirrored sky, lava, frost, the tile mask) in
  `Shaders/LookSurface.hlsl`, shared with `FarTerrain.shader` and `BlockAtlas.shader`.
- `client/Assets/BlocksBeyondTheStars/Scripts/UrpScenePost.cs` — bloom / tonemap / vignette / grade /
  lens-flare / SMH / motion blur.
- `client/Assets/BlocksBeyondTheStars/Scripts/Sky.cs` — sun, sky colour, per-system grade; its parts: `Sky.Look.cs`
  (shade and clear air), `Sky.StarLight.cs` (gold, moon, cold worlds), `Sky.Mist.cs` (haze and mist), `Sky.GlowHaze.cs`
  (glowing haze, lava mist), `Sky.Space.cs`, `Sky.Windows.cs`, `Sky.Dark.cs`.
- The game look ([LOOK.md](LOOK.md) names the files of each part): `GameLook.cs` (the fixed values), `GameLook.Style.cs`
  (the look slider), `GameLook.Tiers.cs`; `Clouds.Heap.cs`, `FarRanges.cs`, `GlowHalos.cs`, `ModelGloss.cs`,
  `CreatureShade.cs`, `HeldItemMerge.cs`, `NebulaField.cs`, `EngineFlameCore.cs`, `ShipNavLights.cs`; in Client.Core
  `FarTerrain/FarPatchBuilder.Terraces.cs`, `.Trees.cs`, `.Caps.cs`, `FarCap.cs`, `FarTerrainSource.Stems.cs`.
- `client/Assets/BlocksBeyondTheStars/Scripts/BlockTextureAtlas.cs` — procedural colour + normal atlas (the
  code-painted tiles' base colours and per-block looks in `BlockTextureAtlas.CodeTiles.cs`, the tops of natural ground
  in `BlockTextureAtlas.GroundTops.cs`).
- `client/Assets/BlocksBeyondTheStars/Scripts/ClientSettings.cs` — preset gating of every effect.
- High details (#3066): `HighDetails.cs` (the gate), `ClientSettings.HighDetails.cs`, `BlockTextureAtlas.Height.cs`,
  `ChunkMesher.HighDetails.cs`, `GrassShells*.cs` + `MeadowAssets.cs` + `GrassShell`/`MeadowFlower` shaders,
  `RoomReflections.cs`, `FxDecals*.cs` + `Decal.shader`, `VolumetricSunLight.cs` + `VolumetricLightPass.cs` +
  `VolumetricLight.shader`, `LampVolume.cs` + `ChunkMesher.LampOcclusion.cs`; Unity-free logic in Client.Core:
  `BlockRelief`, `RoomBounds`, `MeadowField`, `FlowerSprite`, `DecalFaces`, `VoxelRay`, `DecalPatterns`,
  `VolumetricLightPolicy`, `LampOccupancy`.
- Suit headlamp (#3229–#3234, scattered light #4359): `Shaders/Headlamp.hlsl`, `Headlamp.cs`, `HeadlampScatter.cs`,
  `PlayerController.Gear.cs`, `PlayerAvatar.Lamp.cs`, `RemotePlayers.Lamps.cs`; Client.Core `HeadlampRules`.
- Real-time indirect light (#4361, ADR 0023): `IndirectLight.cs`, `IndirectLight.RayScene.cs`, `IndirectLight.Guard.cs`,
  `ChunkMesher.RayScene.cs`, `Shaders/IndirectLight.hlsl`, the `DepthNormals` and `Meta` passes of `BlockAtlas.shader`;
  editor scripts `IndirectLightBuild.cs`, `IndirectLightShaderStripper.cs`.
- The dark (#3265): `ChunkMesher.Skylight.cs`, `Sky.Dark.cs`, `AtmosphereProbe.cs`, `AtmosphereCommon.hlsl`
  (`BbtsSkyAmbient`, `BbtsDarkFloor`, `BbtsSkyLightScale`); Client.Core `SkylightRules`, `SkylightField`,
  `EyeAdaptationRules`, `DarkLightRules`.
- Night sight (#3414): `BioSenses.cs` (the eased input), `Sky.cs`, `Sky.Dark.cs`, `Sky.Mist.cs`, `Starfield.cs`,
  `Clouds.cs`, `CloudSea.cs`, `AtmosphereProbe.cs`; Client.Core `NightSightRules`.
- Preset calibration (#3279–#3283): `AutoQualityCalibrator.cs`, `WorldPerfWatch.cs`, `GpuFrameTime.cs`,
  `ClientSettings.AutoQuality.cs`, `PerfProbe.cs`; Client.Core `QualityCalibration`.

- Fog banks and the sea of clouds (#3272/#3273): `MistCards.cs` + `MistCard.shader`, `CloudSea.cs` + `CloudSea.shader`,
  `MistNoiseTexture.cs`, the dome fade in `Clouds.cs`; Client.Core `MistCardRules`, `CloudSeaRules`, `MistNoise`.
- Distance softness (#3461/#3462): `Sky.Mist.cs` (`ApplyDistanceSoft`), `AtmosphereCommon.hlsl` (`_Sc_DistSoft`,
  `BbtsDistSoftTexture`), `BlockAtlas.shader`, `DistanceSoftView.cs` + `DistanceSoftPass.cs` + `DistanceSoft.shader`, the
  stencil bit in `SkyBodyPhase.shader`; Client.Core `DistanceSoftLook`.
- The sky's depth behind the land: `Shaders/SkyDepth.hlsl` (moons, rings, dome clouds), `Atmosphere.shader` (the domes,
  the ranges).

## Open questions

- **Map authoring:** procedural-derive (Sobel etc.) vs AI-gen vs hand for normal/height/strand maps —
  procedural-derive first.
- **Atlas vs texture arrays:** extend the single atlas with normal+height pages, or move to texture
  arrays (cleaner, needs a mesher change).
- **Perf budget per preset:** define target FPS + which effects each preset enables, on what reference
  hardware.
- **Scope vs the father-son audience:** how far toward photoreal before it stops being friendly/readable?
