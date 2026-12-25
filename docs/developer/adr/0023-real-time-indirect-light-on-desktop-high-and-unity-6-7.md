# ADR 0023 — Real-time indirect light on desktop High (Unity's Surface Cache GI), and the move to Unity 6.7

- **Status:** Accepted
- **Date:** 2026-12-12 (decided by the maintainer after judging a test build the same day)
- **Context source:** [#4361](https://github.com/marceld23/BlocksBeyondTheStars/issues/4361) (the light),
  [#4360](https://github.com/marceld23/BlocksBeyondTheStars/issues/4360) (the engine move),
  [#4362](https://github.com/marceld23/BlocksBeyondTheStars/issues/4362) (its cost),
  [#4363](https://github.com/marceld23/BlocksBeyondTheStars/issues/4363) (plants in their world colour),
  [#4359](https://github.com/marceld23/BlocksBeyondTheStars/issues/4359) (the suit lamp's scattered light);
  ADR 0003 (custom unlit shaders, baked block light), ADR 0015 (Unity's Supported cadence, what WebGL 2 forbids),
  ADR 0016 (natural emitters), ADR 0021 (graphics tiers).

## Context

The game lights its blocks itself: the sun and its shadow map, a flood-filled block light baked into the chunk meshes,
and flat fills for everything else — a sky ambient scaled by the baked skylight, an indoor fill, a night floor (ADR
0003, ADR 0016). Nothing bounces. Sunlight that falls through a cave mouth or a window lights the spot it hits and
nothing beyond it; a room is as bright as its fill says, whatever its walls are made of; the glow of lava or of a
crystal reaches as far as the baked light and has no shadow.

Moving the game to another engine for its lighting was weighed and rejected: the goal is *blocks with first-rate
light*, and the authoritative .NET server, the browser build and the whole client hang on Unity.

Unity 6.7 (6000.7, URP 17.7) ships **Surface Cache GI**: a URP renderer feature that traces diffuse indirect light in
real time with compute shaders — no hardware ray tracing needed — and hands it to the forward pass as a screen-space
irradiance texture. Its compute shaders exist for Direct3D, Vulkan, Metal and the consoles, not for WebGPU or WebGL,
and Unity fails a build whose URP asset carries the feature for a target that does not support it.

A test build on 2026-12-12 put it under the block world. The maintainer judged the picture (caves, rooms, a forest by
day and night) and approved it. On the reference laptop (High, window 3840×2224, render scale 0.6) a frame took about
5 ms longer with the light than without (20.0 → 25.0 ms standing, the same walking and outdoors). The final build
measured about 4 ms (walking 20.9 → 25.2 ms, outdoors 20.8 → 24.9 ms); High without the light is about a
millisecond faster on Unity 6.7 than it was on 6.6 (22.1 and 21.2 ms), and Potato is not slower (7.6 against
9.0 ms walking).

## Decision

1. **The client moves to Unity 6000.7.0f1 with URP 17.7** — the Supported cadence of ADR 0015 §1. GameCI publishes
   the 6000.7 editor images in its generation 4 only, so the workflows pin `containerRegistryImageVersion: 4`.
2. **Real-time indirect light is one of the "Details (High)" extras: desktop High only, on by default, with its own
   switch.** Medium, Low, Potato and the browser keep the baked light and the flat fills exactly as they are. With the
   switch off, High is the classic picture too.
3. **Compute-shader techniques are allowed on desktop High, and only there.** This is the exception ADR 0021 opened
   in ADR 0015 §3, now used for the first time for a technique the browser cannot even compile. The rule that comes
   with it: such a technique may not be in a build for a target that cannot run it, and may not cost the other tiers
   anything — not a shader variant, not a pass, not a byte of download.
4. **For now the light is built into the Windows player only** — the one platform it was measured and seen on. The
   Linux and macOS players and the browser build do not carry it; there the switch does not show. Linux follows once
   it has been checked on a Linux machine.
5. **Its values are fixed, not settings** — the ones of the approved test build: the rays reach 96 m from the camera;
   Unity's light volume is 128 m with 4 cascades at its *High* quality; while the light is on, 35 % of the baked block
   light stays (glowing blocks light their surroundings through the rays then); below the horizon the sun sends no
   bounce and the cool night fill stays. *Changed 2026-12-25 with the look:* at night 72 % of the baked light stays on natural
   ground, except for melt's, because crystals and glowing plants are small and few and the rays alone lit no ground around
   them (a white or a blue lamp there keeps as much; house walls and snow stay at 35 %); melt shines four times and, after
   sunset and while the player is under rock, crystals and glowing plants 2.5 times as strong into the rays as their faces
   look — not on worlds whose ground is crystal (`IndirectLightRules.MeltRayGain`, `NaturalRayGain`).
6. **What the game's own maths can do goes to every tier instead.** The suit lamp's scattered light (#4359) is a few
   lines in the lamp shader and one block walk a frame, so it runs on every preset and in the browser.

## How it sits in the game

- **A renderer of its own, made at build time.** The light needs a URP renderer that carries Unity's feature. It is
  not committed: `IndirectLightBuild` (editor scripts) copies the High renderer, adds the feature and appends it to
  the URP asset before a build that carries the light, and removes it again afterwards. So it cannot drift from the
  High renderer, a build for another target never contains it, and Unity strips the light's shader variants and
  resources from every build that does not carry it. `IndirectLightShaderStripper` removes the game's own
  `DepthNormals` passes from those builds as well. `BBS_INDIRECT_LIGHT=0` builds a Windows player without the light.
- **Found by name at run time.** Unity's feature type exists only where Unity supports the technique.
  `IndirectLight.cs` looks it up in the URP asset by its type name and references only the volume override, which
  exists everywhere — so the client compiles for every target. `IndirectLight.Supported` is: a desktop-class client,
  compute shaders, and a build that carries the feature.
- **Only the gameplay camera uses it** (`IndirectLight.RendererFor`). Every camera on that renderer would get a light
  cache of its own; the menu, the previews and the recorder's clone camera stay on the classic renderer.
- **The light is released while unused.** In a player Unity's scene tracking switches itself off when nobody asks it
  for changes for 64 frames, and the next lit frame then throws on every frame. The feature therefore never sits
  idle: it is torn down while the gameplay camera does not use it and rebuilt in the first frame that does.
- **The rays' scene is the block world near the camera plus the sun.** Chunk renderers within 96 m carry the rays'
  rendering layer; each chunk mesh keeps raw buffers and one sub-mesh per material, with the glowing faces in a
  sub-mesh of their own on a twin of the block material that Unity treats as emissive. The rays read a surface from
  its material alone, so what the mesher writes per vertex is published per atlas tile as well: how strongly a block
  glows, and the colour a world gives its plants and bark (#4363).
- **Switching it re-meshes the loaded chunks**, because the mesh layout differs (`GameBootstrap.LookTier.cs`).
- **The block shader takes the traced light in place of its flat fills** (`IndirectLight.hlsl`,
  `_SCREEN_SPACE_IRRADIANCE` in `BlockAtlas.shader`): the sky ambient, the indoor fill and 65 % of the baked block
  light make way for it; the sun, its shadows, the lamps and the dark floor stay. Since #4371 the two fills keep
  30 % under the traced light, and the traced light gets half of the mesher's edge shade: alone it left shaded
  places — a forest floor most of all — far darker than they had been.
- **The shade keeps the look's cool hue** (`IndirectLight.Look.cs`). The rays take their sky from the render settings' ambient
  colour, which is the haze's: orange in the evening. For the frame of the gameplay camera alone it goes part of the way
  (`IndirectLightRules.ShadeHueMost`) to the hue of the look's open shade at the same brightness, and the block shader leans the
  traced light of open shade part of the way (`ShadeLean`) to that hue by day. Under roofs, in caves, near melt and at night the light stays as traced
  ([LOOK.md](../LOOK.md) §1).

## Consequences

- **Cost.** About 4 ms a frame on the reference laptop at High (about 3 ms against the Unity 6.6 build), mostly on
  the graphics card; the frame-time numbers and what was tried to lower them are in #4362. `-perfFeature
  indirectlight` measures High without it. The automatic preset calibration is unchanged: it steps down from High
  as before when High is too slow.
- **Known limits of the picture.** Only block faces read the traced light. Plant bodies, grass, creatures, players
  and particles are not in the rays' scene: they keep their classic light and neither shade nor bounce the rays.
  Water and glass let the rays through. Terrain beyond 96 m neither shades nor bounces. A plant whose every cell
  rolls its own colour, a dyed block and a painted hull show the rays their tile as painted. The seasons' tint and
  the glowing plants' day fade do not reach the rays. The suit lamp's scattered light casts no shadow.
- **Mesh buffers.** While the light is on, chunk meshes keep raw graphics buffers. The project default
  (*Default Mesh Buffer Target*) is switched to Raw only for the build that carries the light; the committed default
  stays as it was. Static batching, which the feature refuses, is off for the desktop players (the game builds its
  world in code and never used it).
- **Editor play mode runs without the light** unless a developer adds the renderer by hand
  (`BlocksBeyondTheStars → Indirect light`) — and removes it again before committing
  ([DEVELOPER.md](../DEVELOPER.md)).
- **An engine upgrade can switch it off silently.** The feature is found by name. If a later Unity renames or
  removes it, `Supported` turns false, the switch disappears and High shows the classic picture — nothing breaks, but
  nothing warns either. The client logs `indirectLight=` with the High details at start; check that line after every
  editor upgrade.
- **Every Unity upgrade is still a full re-import** of `client/Library` (ADR 0015); the maintainer's checkout
  rebuilds its Library once after this merge, and a machine needs the 6000.7.0f1 editor.
- ADR 0015 §1 names the new pin; ADR 0015 §3 and ADR 0021 point here for the compute exception.
