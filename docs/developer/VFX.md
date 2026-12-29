# Visual effects (VFX) — how weapons, scanners, mining, gadgets and flight effects are built

Status: **implemented** (VFX overhaul, epic #2159: #2151–#2158, 2026-10-01). Normative style rules stay in
[ART_BIBLE.md](ART_BIBLE.md); this doc explains the effect system and catalogues what each effect looks like.

## Goals and constraints

- **Clean sci-fi, kid-friendly.** Readable at a glance, glowing technology, no gore.
  - Defeated creatures break apart into sparkles.
  - Robots fall to parts.
  - Bandits beam away; they are never killed on screen (see [PARENTS.md](../user/PARENTS.md)).
- **Every device has its own look**, chosen by data, not by code that guesses from item keys.
- **WebGL2 and small hardware.** The browser build runs on WebGPU where the browser has it (#2390), but
  WebGL2 stays the automatic fallback, so every effect must still work there:
  - Not available: VFX Graph (needs compute), geometry shaders, DBuffer decals, Forward+.
  - One exception, outside the effects: the real-time indirect light of desktop High uses compute shaders, in a
    Windows build of its own ([ADR 0023](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md)). No
    effect may depend on it.
  - Everything is Shuriken `ParticleSystem`s, meshes and hand-written shaders.
  - Particle budgets scale per quality preset.
  - WebGPU adds its own rule: no texture *samples* (implicit derivatives) inside loops with a data-dependent
    exit — use texel loads there (the water SSR march does).
- **No URP additional lights.** They stay off by design ([ADR 0003](adr/0003-urp-custom-unlit-shaders-baked-lighting.md)).
  - Glow comes from HDR colour plus bloom.
  - "Light" on the surroundings comes from shader-global **FX lights** (below).
- **Potato/Low run LDR without bloom.** Every effect must also read as a bright core plus a soft additive halo.
- **Server authority.** Every effect is render-only.
  - The client draws *intent* effects (muzzle, beam, crack progress) at once.
  - It draws *outcome* effects (a gadget's heal or blast, a defeat) on the server's message.

## Architecture

All effect code lives in `client/Assets/BlocksBeyondTheStars/Scripts`.

| Part | What it does |
|---|---|
| `FxKit` | The toolkit on the world root (added first in `WorldRig`). See the list below. |
| `FxLights` | Up to 8 shader-global point lights: one-shot flashes, lights that track a moving point, persistent ones attached to a transform. Each frame it uploads the most relevant (intensity × radius ÷ camera distance) as `_Sc_FxLightPos/_Sc_FxLightCol/_Sc_FxLightCount`. Slots: 8; Low 4; Potato 2. |
| `FxLightBridge` | Mirrors an existing Unity `Light` (beam pad, emergency lamp, landing-engine glow, data cube, glowing creature) into an FX light. Those lights rendered nothing before. |
| `FxScanWave` | The scan wave: `_Sc_ScanWave/_Sc_ScanWaveCol/_Sc_ScanWaveParams`. It is an expanding band (sharp lead edge, soft trail, faint lines) that BlockAtlas, LitColor and VertexColorOpaque draw from their own world position. No full-screen pass, no depth texture. |
| `FxCamera` | Trauma-based camera shake (Eiserloh: trauma², rotation-only Perlin noise), weapon kick (a spring) and FOV punch. Sampled by `PlayerController` on foot and `SpaceView` in flight. Scaled by *Screen shake*, silenced by *Camera motion*. Frame-rate independent and bounded (#2562): the kick is `CameraKickSpring` (Client.Core, unit-tested), stepped with the exact closed-form solution of the damped spring, so a slow frame cannot make it oscillate and grow (the old Euler step did below ~15 FPS); its constants reproduce the old 60 FPS curve. Kick, velocity, trauma and FOV punch are clamped, and a non-finite input is ignored or resets the spring. **A shake that lasts is held, not added (#4804):** `FxCamera.Hold(level)` every frame; the stronger of the held level and the fading trauma shows. Trauma fades by 1.1 a second, so `AddTrauma(x * dt)` with x below that shows nothing. |
| `FxLook` | Unity view of the data-driven `fx` look of an item or ship module, resolved by `FxStyleResolver` (Client.Core, unit-tested). The resolver falls back to key heuristics for content without `fx`. |
| `FxShots` | On-foot weapon personalities, projectiles, slash ribbons, muzzle flashes, impacts, electric arcs. |
| `FxGadgets` | Hand scan, terrain scan, weather scan, translator, medkit, stasis, blaster, pump, teleport column, holo boxes. |
| `FxDefeat` | Hit flash (a `_HitFlash` property block on LitColor/VertexColorOpaque, a `_Color` override on Unlit parts), break-apart, beam-out. |
| `MiningFx` | Crack overlay, chips from the struck face in the block's own colours (sampled from the atlas tile), 2×2×2 break, pickup gem, place pop. |
| `OreScanView` | Terrain-scan finds as holographic ghost cubes through rock, popping in as the wave reaches them. |
| `SpaceFx`, `FxShield`, `FxSpaceDust` | Ship weapons, hostile bolts, explosions, asteroid break-up, engine plumes, tractor cone, warp zip, scan pulses and planet-scanner sweep; the shield bubble; the space dust. |
| `FxRemote` | Draws other players' actions (`ActionFx`) and every confirmed gadget outcome. |

What `FxKit` provides:

- **Shared emitters.** One world-space `ParticleSystem` per particle kind, fed only through `Emit(EmitParams)`, so there is no GameObject churn. The kinds are `Sparks` (stretched, gravity), `Motes`, `Glow` (flash cards), `Dust`, `Smoke` (textured, sun-lit, eroding puffs since #3274), `Plume` (big, long-lived column puffs without a speed limit, #3277), `Spray` (alpha streaks under gravity: water droplets, #3275), `Debris` and `DebrisFloat` (lit mesh cubes), `Firework` and `FireworkTrail` (#4105: additive stars with drag and light gravity, the second with light trails).
- **A material cache** keyed by shader + style (+ colour).
- **Pooled renderers** for beams (LineRenderer + `FxBeam`), rings, shells and holo cubes.
- **One tween list** that animates all of them.
- **Density control:** `Scaled(n)` (preset × Reduced effects), `FlashScale` (Reduce flashes) and `Rich` (optional extra layers).

### Shaders

All of these are URP SubShaders. The FX shaders fall back to `Particle`/`ParticleAlpha`/`VertexColorOpaque` on the Built-in RP. Each one is listed in `GraphicsSettings` "Always Included" and in `BuildScript.RuntimeShaders`, and is warmed in `ShaderPrewarm`.

| Shader | Use |
|---|---|
| `FxCommon.hlsl` | FX light + scan-wave globals and functions, value noise. Included by BlockAtlas, LitColor, VertexColorOpaque, SkyBodyPhase, FxDebris, FxBeam, FxShell, FxTunnel, FxCrack, FxOutline. |
| `FxBeam` | Layered beam: white core, coloured glow, two procedural noises, optional pulse rings. Used for LineRenderers (Tile mode: uv.x in world units) and for the slash ribbons (`_Tint`). |
| `FxRing` | Flat ring / shockwave / scan ring on a quad. |
| `FxShell` | Fresnel sphere: scan shells, shield hex bubble with up to 8 hit ripples (`_FxHits` array via a property block), re-entry plasma. `_Soft` turns the rim into a soft column of light (the heal tank). |
| `FxHolo` | Hologram cube. A `SRPDefaultUnlit` pass with `ZTest Greater` draws the x-ray glow behind terrain; a `UniversalForward` pass draws the bright edges in view. Queue `Transparent+50`. |
| `FxDebris` | Lit vertex-colour mesh particles (chips, rubble, robot parts). |
| `FxCrack` | Procedural Voronoi crack overlay with mining-beam heat. |
| `FxOutline` | The selection frame on the aimed block (#2556). One 12-ribbon mesh; the vertex shader spreads each edge camera-facing to its width, never thinner than `_MinPixels` on screen (counted at 1080p), with round corner joints and a view-ray depth pull against z-fighting. Premultiplied alpha (`Blend One OneMinusSrcAlpha`): a bright HDR blue core on a thin deep-blue backing, readable at night and on snow. Shimmer: breathing, a data packet running along each edge, an occasional dimmed cell; `_Shimmer` 0 freezes it. Queue `Transparent+40`. No shader fallback — `MiningFx` falls back to the primitive-cube frame on `Unlit/Color`. |
| `FxSpaceDust` | Camera-wrapped dust quads stretched along velocity, one draw call. |
| `FxTunnel` | The hyperjump tunnel streaks. |
| `Wormhole` | The wormhole rift (#2242): a jagged tear with a hot inner edge and a halo; on Medium+ (`_Sc_ScreenFx`) it bends the scene behind it via `SampleSceneColor`. See [WORMHOLES.md](WORMHOLES.md). |
| `BlockFlame` | The flame cards of fire, campfire, torch and lantern (#4518): a teardrop drawn per pixel with noise scrolling up through it, built into a camera-facing card in the vertex stage; one keyword of its own (`BBTS_FLAME_LITE`, both paths warmed). See "Flames" below. |
| `ParticleSmoke` | The `Smoke` and `Plume` puffs (#3274): a procedural puff atlas, a fake sphere normal lit by the sun, alpha erosion over the lifetime. See "Smoke, geyser vents and volcano craters" below. |

Edits to existing shaders:

- `Particle`: `_Intensity` (HDR).
- BlockAtlas / LitColor / VertexColorOpaque: FX lights, scan wave and `_HitFlash` (models).
- `SkyBodyPhase`: the `_Sc_BodyScan*` planet-scanner sweep and resource dots.

**Rule:** the `_Sc_*` globals and the property-block-only values (`_HitFlash`, `_FxHits`) stay **outside**
`UnityPerMaterial` (#573). Inside it, the SRP Batcher would serve each material a stale copy.

## Data: the `fx` look

Tools (`data/items.json`, in the `tool` object) and ship modules (`data/ship_modules.json`, next to `stats`) carry:

```json
"fx": { "style": "rail", "color": "#8ce6ff", "color2": "#ffffff", "charge": 0.12, "size": 1, "speed": 0 }
```

Fields:

- `style`: one of `FxStyles`.
- `color`: primary colour, sRGB.
- `color2`: core / hot colour.
- `charge`: cosmetic charge-up time in seconds.
- `size`: scale factor.
- `speed`: projectile speed; 0 = the style's default.

`FxContentTests` guard that every weapon, drill, scanner and gadget, and every module with `weapon_damage`, has a known style and parseable colours. A new weapon with an existing style needs **no code**. A new *style* needs:

- an entry in `FxStyles`;
- a case in `FxShots` / `SpaceFx` / `FxGadgets`.

Styles in use:

| Group | Styles |
|---|---|
| On-foot weapons | `slug`, `rail`, `laser`, `plasma`, `slash`, `vibro`, `plasma_blade`, `fist`, `shock_push`, `energy_fist`, `energy_arrow` (#4185: the energy bow, `FxEnergyArrow`) |
| Drills | `drill`, `drill_hot`, `drill_crystal`, `mining_beam` |
| Scanners | `scan`, `scan_pro` |
| Gadgets | `blueprint`, `heal_pulse`, `stasis`, `blast`, `pump`, `terrain_scan`, `translate`, `weather_scan`, `generic`, `rope` (#2317: `RopeFx` — the line stays while the rope holds), `firework` (#4105: the Signal Pistol, `FxFirework`) |
| Ship | `twin_pulse`, `plasma_bolt`, `heavy_beam`, `drill_beam`, `tractor`, `planet_scan`, `shield`, `warp` |

## Effect catalogue

### On foot — weapons (`FxShots`)

Shots leave the **real barrel**: the viewmodel's foremost part (`HeldItem.MuzzleOf`), or the avatar's hand in third person. They used to start at the screen centre.

| Style | Look |
|---|---|
| `slug` (scrap pistol) | Brass muzzle star; a chunky glowing slug (a stream of glow cards) with a short trail; "clonk" sparks and dust. |
| `rail` (gauss) | A short charge: motes converge, the glow grows. Then an instant thin rail beam leaves expanding rings along its path; FOV punch. |
| `laser` | Layered red beam (core, glow, flowing noise), impact glow + cooling hot spot; FX-light flashes. |
| `plasma` | Wobbling violet plasma ball with an ember trail, lighting the walls as it flies (tracked FX light); splash ring on impact. |
| `slash` / `vibro` / `plasma_blade` / `fist` | 110° slash ribbons. Steel with a glint; jittering blue with electric arcs; glowing pink with an afterimage and FX light; a faint whoosh. |
| `shock_push` (shock gloves, #2278) | No ribbon — a blow. The palms glow through the 0.12 s wind-up (`fx.charge`, own push only), then a cyan ring of pushed air (`FxKit.Ring`, normal = view) leaves between the palms and runs forward, a second fainter one behind it (rich quality), a cone of air motes, a small flash + FX light, camera kick 0.6. A hit adds a small ring at the target and a dust puff at its feet. |
| `energy_fist` (energy gloves, #2278) | A gold glow at the jabbing fist with two small `ElectricArcs` round the knuckles (rich quality), camera kick 0.4; a hit throws `Impact` sparks, three arcs and a flash. |
| `energy_arrow` (energy bow, #4185) | `FxEnergyArrow`: a small flash and a ring of light opening round the arrow's path where the string lets go (camera kick 0.8 for the own shot), then a slim arrow of light — one pooled `FxBeam` line as the shaft, its tail fading out, a glowing head and a thin trail of motes (rich quality only: Potato and reduced effects fly it without the trail) — flying the gentle arc of an arrow (`ArrowFlight`, the hunters' curve) at 60 blocks a second and lighting what it passes (one tracked FX light). It lands in a soft burst of light and a ring; an arrow that reaches nothing fades in the air. No scorch mark — the bow sets nothing alight. **The arrow's size follows the draw** (`BowPose.ArrowSize`: 0.7 for a tap, 1.2 for a full draw, through `FxLook.Sized`). |

The gloves start at the spot their blow peaks — between the palms, or in front of the jabbing fist (`Viewmodel.TryMuzzle`,
`PlayerAvatar.TryMuzzle`) — and use only existing builders, so there is no new shader.

The energy bow's arrow leaves from the head of the arrow lying on the drawn string (`HeldItem.MuzzleOf` asks the bow's
`EnergyBowString`), in both views. The string itself and the arrow on it are part of the held model, not of the shot —
see [HELD_ITEMS.md](HELD_ITEMS.md) §8. Another player's arrow is delayed by the moment that figure's own draw takes
(`FxRemote.RemoteBowShot`, the hunters' `AvatarGestures.BowReleaseSeconds`), so it leaves when the string lets go.

**The daze** (#2278): while the server's `Staggered` flag is set on a creature or a planet enemy, `FxShots.Daze` draws three
or four little gold stars circling over the head of a creature or bandit, or a fizz of cyan sparks over a robot (a few
glow cards re-emitted per frame, no renderer of its own). `glove_stagger` plays once as it starts.

Hits:

- The server's hull drop flashes the creature or robot white with a small squash (`FxDefeat.HitFlash`).
- Player damage adds camera trauma.
- #2518: the HUD feeds the 15 Hz health stream through `DamageFeedback` (Client.Core). The first drop after a quiet
  spell fires at once and opens a 0.5 s window; damage inside it fires as one effect when it closes, and a single drop
  of ≥ 5 % of max health breaks through. Every part scales with the share of max health, no fixed minimums: the red
  edge vignette (square root of the share, so chip damage still shows), the visor glitch, the full-screen red flash
  (only from 5 %) and the camera trauma, which damage can build up to 0.3 at most (`FxCamera.AddDamageTrauma`; trauma
  something else added is never lowered). Before, every update re-fired the full effect with fixed minimums, so a
  scan drone's 2 HP/s aura held the screen red and stacked the shake to its maximum.
- #2564: a red marker on a ring around the crosshair (96×12 px, 2.2 s, fading over the last 0.8 s) points at the
  attacker. Every blow a creature, machine, bandit or giant lands records the attacker on the server's `PlayerSession`
  (its `Sync` component; `NoteHitFrom`, `GameServerHitSource.cs`): entity id, the spot the blow came from (a giant's
  stomp or strike spot) and a sequence number that moves on with every blow. The hit already marks the state dirty,
  so the `PlayerStateUpdate` at the end of the same tick carries `LastHitFromX/Y/Z`, `LastHitEntityId` and
  `LastHitSeq`. On the client,
  `HitSourceTracker` (Client.Core, `GameBootstrap.LastHit`) treats a changed, non-zero sequence as a fresh blow. When a
  damage pulse fires with a blow less than 1 s old, the marker takes the attacker's live position while its entity is
  in view (else the reported spot; giants always use the reported spot) and follows it while it moves. Without one
  (lava, hunger, an older server) it falls back to the nearest hostile within 24 blocks. `HitDirection.Classify` turns
  the offset into the angle around the view axis and an above/below class (more than 2.5 blocks AND steeper than
  30°), which shows as a `UiKit.TriangleSprite` chevron just outside the bar, counter-turned to point straight up or
  down on screen.
- #2564: the attacker blinks soft red (`FxDefeat.AttackerBlink`: two sin² pulses over 0.5 s through a `_Color`
  property block, one fainter pulse with Reduce flashes) at most every 1.1 s while the server keeps naming it
  (`CreatureView`, `WorldEntities`).
- #2565: a creature's lunge and attack call fire within `CreatureReach.BiteRange(speciesSize)` (Shared), the same reach
  the server bites with (4 blocks, plus 0.5 per species size step past 2). `NetCreature.SpeciesSize` carries the species
  size, because `Size` includes the individual's cosmetic ±30 %. A creature the server just named as the attacker
  lunges too. Before, the client used a fixed 3 blocks, so a flier biting from 3–5 blocks away was silent and still.

### Defeat (kid-friendly)

- **Creatures:** the server sends `CreatureDefeated` (it used to be indistinguishable from a despawn). The jointed cube parts come loose, tumble, shrink and pop into sparkles, with a soft puff. A despawn just goes, silently.
- **Robots** (`PlanetEnemyDefeated`): fall to parts with sparks and little bolts.
- **Bandits:** beam out in a rising teleport column.

### Mining (`MiningFx`)

- **Selection frame** (#2556): `FxOutline` on `PlayerController.AimOutlineCell` (voxel, parked-ship cell, or a water/lava cell when the held item would act on it). Hologram blue (`UiKit.Cyan`), lerped towards orange with the mining fraction via `_Color`; `_Shimmer` is 0 under *Reduce flashes* or *Reduced effects*. One mesh, one material, written only when a value changes. On a desktop from Medium up it steps back to 40 % while E acts on a station one merely stands beside and the aimed cell belongs to the ship (`MiningFx.FrameShare`).
- **Crack:** `FxCrack` spreads with `MiningProgress.Fraction` and wobbles on every hit. Under the mining beam it glows red→white-hot.
- **Per tick, from the struck face**, in the block's colours:
  - basic drill: dust and grit;
  - titanium: hot orange sparks;
  - diamond: cyan glitter;
  - mining beam: a continuous `FxBeam` from the tool tip plus an FX light.
- **Break:** a glow flash, 8 tumbling 2×2×2 cubes, a dust puff. Only the first 6 breaks per frame get the full effect, so a terrain blast does not spawn hundreds.
- **Pickup:** the mined resource pops up as a glowing gem, curves into the player with a chime, then the HUD tile flies to the hotbar.
- **Place:** a springy holo frame and motes.
- **Sounds:** the break sound follows the material (`ClientAudio.MineCue`); every counted hit plays `drill_impact`.
- **EVA:** asteroid and hull cells chip and break in space too.

### Scanners and gadgets (`FxGadgets`, `OreScanView`)

| Device | Look |
|---|---|
| Hand / advanced scanner | Light fan to the target, holographic bracket box with a scan plane sweeping down, data motes streaming back, short local scan wave (advanced: faster, extra ring). |
| Terrain scanner | Scan wave over the terrain (20 blocks at 14 blocks/s), ground ring, faint shell. Ores appear as ghost cubes through rock exactly as the wave reaches them, tinted by ore type. |
| Weather scanner | Probe beam into the sky, widening sky ring. |
| Creature translator | Sound-wave rings travelling to the creature, glyph motes back. |
| Medkit | Green ground ring and a rising sparkle helix. |
| Stasis projector | Cyan shockwave, shell, snow motes. |
| Terrain blaster | White flash, fireball glow, ground shockwave, sphere front, smoke, sparks, FX light, distance-scaled trauma. |
| Fluid pump | A vortex sucked into the nozzle. |
| Beam pad / teleport | Light pillar with rising rings. |
| Binoculars | Range readout in the reticle. |

Gadget outcomes play on the server's confirmation (`ActionFx.Outcome`). A refused use only shows the device's short charge glow.

### Crystal Net world effects (#2251)

Server-sent `WorldFx` kinds, played by `CreatureView.PlayWorldFx` with the shared `WeaponFx` helpers. Small and
friendly: no camera shake, and their `Radius` is always 0 — on the client a `WorldFx` radius is the reach of a blast
that throws players clear, so a device effect must never carry one.

| Kind | When | Look |
|---|---|---|
| `phase_shimmer` | a phase block opens / closes | violet sparks and a pulse ring |
| `field_flicker` | a force field switches | cyan sparks and a short flash |
| `piston_puff` | a piston pushes | a dust puff (bigger when it moved blocks) |
| `motor_sparks` | a bridge motor lays / takes up a plank | a few amber sparks |
| `signal_ping` | a signal receiver picks up its sender | a cyan pulse ring |
| `dice_win` | the dice block passes a pulse | golden sparks and a flash |
| `laser` | the drill laser cuts a cell (#2108) | a beam from the device down to the cell (here `Radius` is the depth; only `stomp`, `strike`, `sea_strike` and the tank spider's `tank_burst` are blasts that throw players) |

The **display faces** (#2263) are no effect but floating labels (`ScreenLabelLayer`, from `CrystalNetView`), and the
lift platform is a meshed object (`LiftView`).

### The Signal Pistol's firework (#4104–#4108)

Style `firework` (`FxFirework`), played from the server's confirmed outcome — an `ActionFx` whose `Seed` the server rolled,
so every client draws the same burst. `FireworkShow` (Client.Core, unit-tested) turns the seed into the pattern, the
colours, the star count per density and every star's direction, speed and colour; `FxFirework` turns that into particles.

- **Launch:** a gold muzzle flash, a grey puff and a few sparks; the rocket climbs in `FlareGunRules.FlightSeconds`
  (30 blocks/s) along From → To with a slight sideways wobble — a gold glow card each frame as its head, an ember trail
  of `Sparks` (90/s at density 1, frame-rate independent), a smoke wisp now and then (rich quality) and a tracked FX light
  that lights its way. The shooter's own rocket leaves the viewmodel's muzzle (with the gun's recoil snap and a camera
  kick), another player's their avatar's hand, a village's its square.
- **Burst** (`ActionFx.Hit` = open sky): a white-hot core and a soft halo (glow cards, × `FlashScale`), a coloured FX
  light (radius 55, so the land below lights up in the burst's colour), then the stars on the new `Firework` emitter:
  additive, stretched along the velocity, a strong drag (1.9) and light gravity (0.3) — the stars fly out, slow within a
  second and sink, a streak at first and a dot at the end — burning white-hot and cooling to a warmer, dimmer tint. The
  chrysanthemum and the willow use `FireworkTrail` (the same stars with the Trails module) where `FxKit.FireworkTrails`
  (desktop Medium+, not Reduced effects, never WebGL — the trails are CPU meshes).
- **Patterns:** peony (even golden-angle sphere), chrysanthemum (with trails), ring (tilted 20–72° at random), willow (slow
  gold stars that drift down for 3 s), crackle (its stars end in six waves of silver glitter cards where the drag has
  left them, with the crackle cue), two-tone (a slow inner shell in the second colour inside a fast outer one).
- **Colours:** 1–3 distinct picks from twelve vivid hues; the willow burns gold, the crackle's glitter is silver.
- **Day:** with the sun up the burst also leaves 14 soft coloured `Smoke` puffs (the hues washed with grey) so it reads
  against a bright sky; at night it is light only.
- **Pop** (a roof stopped the rocket): a small flash, 26 sparks, a short FX light and the boom high and quiet.
- **Tiers:** the stars follow `FxKit.Density` (≈ 170 High, 150 Medium, 100 Low, 60 Potato, halved by Reduced effects);
  Potato skips the glitter stage and the day smoke; Low and Potato have no bloom, so a star reads as its bright dot; the
  browser never draws trails. No camera shake (only the shooter's own small kick). More than six live bursts halve the
  stars of a new one and drop its trails.
- **Culling:** an ally far off gets the effect message for the signal (the ping and VEGA's line carry it) but draws
  nothing beyond `FlareGunRules.AudienceRadius` + 64 blocks.

### The tank spider's burst (#3096)

The one `WorldFx` blast outside `CreatureView`: kind `tank_burst` is played by `WorldEntities.OnWorldFx`
(`WorldEntities.TankSpider.cs`, subscribed to `NetworkClient.WorldFxReceived` directly). At the tank's height an amber
glow card (smaller with *Reduce flashes*) and an FX light, 26 amber/yellow sparks, a grey puff of 12 smoke cards, the
`tank_spider_burst` pop and a shake that fades out by 25 blocks; the local player inside its `Radius` (3.5, a sphere)
whom no wall shelters from the tank (the server's sightline rule) is pushed away (`TankSpiderRules.KnockSpeed`/`KnockLift`,
less toward the edge). No decal — nothing in the world is marked or broken. Before it, the warning is on the model: the
tank grows by half, its bands blink amber → white ever faster (only brighten with *Reduce flashes*) through a
`MaterialPropertyBlock` on the bands, the body sinks and trembles, and the valve puffs steam every 0.1 s. A spider shot
before it bursts breaks apart like every machine (`FxDefeat.BreakApart`) with a small puff and a quiet pop.

### Flight (`SpaceView` + `SpaceFx`)

- **Weapons:**
  - `twin_pulse`: alternating wing pulses.
  - `plasma_bolt`: bolts with flight time.
  - `heavy_beam`: charge, then a thick beam with a muzzle ring.
  - `drill_beam`: pulse rings running into the rock.
  - Mining shots read amber.
- **Hostile fire:** red bolts. Where they land, the **shield bubble** (`FxShield`) flares with a hex ripple, tinted by the shield level. With the shield down the **hull** sparks. When the shield breaks, the bubble shatters.
- **Damage:** below 50 % hull the ship smokes. Hostiles flash on hits.
- **Destruction:**
  - Hostiles explode: flash, fireball glows, shockwave ring, their cube parts tumbling away, light, distance-scaled trauma and sound.
  - Asteroids break up into floating rock chunks with ore glints.
- **Engines** (placement fixed in #2162):
  - The plumes sit on the hull's real engines. An engine is a group of touching `engine_nozzle`/`ship_engine` blocks with open space behind them (−Z).
    - `ShipExhausts` (Client.Core, unit-tested) groups the blocks into engines. `ShipMeshBuilder.ExhaustPoints` turns them into ship-local points.
    - An engine block with a shape is a gun's barrel or muzzle, not an engine: it has no plume, no light and no hum (`HullDetails.IsEngine`).
    - Each engine gets one plume in the middle of its **bell** (#4763, [LOOK.md](LOOK.md) § 28): the largest full rectangle of its open rear faces (max 6, biggest first). The plume grows with the engine: a 2×2 engine block flames twice as wide as a single nozzle.
  - The server stamps the stock ships' engines as `engine_nozzle`: a ship layout's `engine` element and the starter box ship's two rear corner nozzles. Before #2162 they were plain `carbon`, the client found no engine, and the one centred plume sat on the rear door.
  - A hull with no engine block (a bare custom build) flames from its lower rear corners, never from the middle of the stern, where the boarding door is.
  - A world-space glow trail streams from the engines.
  - An engine FX light sits between the engines and follows the throttle.
  - Other players' ships get the same per-engine plumes in flight (from their design). So does their landing or launch seen from the surface (`ShipTransitView`). Hostile cruisers and bandit ships have plumes too.
  - A throttle surge punches the FOV.
- **Rear hatch and doors in space** (#2587, #2607):
  - The rear hatch is capped by its CLOSED door (#3159, `ShipHatchDoor`: the energy door's slide panels, seams and
    jamb posts from `DoorGeometry`, no field — hidden on a spacewalk), and the glowing tail cube marks it on a spacewalk
    only. The transition cinematics' hulls (touchdown stand-in, lifting-off hull) fly with render-only copies of the
    ship's real doors (`DoorView.CloneDoorsWithin`, own meshes — the hull is torn down with `DestroyWithMeshes`), the
    real ones hidden until the stand-in touches down. With no real door there, `DoorView.ShipDoorsFor` asks
    `ShipHatch.ShowsPlannedDoor` (Client.Core): `ShipHatchDoor` shuts the hatch on a trader's hull (its doors are no
    entities), while the world's door list has not come yet, and when the doors left it less than 5 seconds ago; else the
    owner took the hatch out or walled it up (#4669) and the hull flies without a door. `ShipHatch` (Client.Core, unit-tested) places both: on the server's hatch cells
    (`SpaceShipDesign.HatchX/Y/Z` — the doorways of the design's own doors that look out into space, one panel per
    doorway, turned for a side wall; with `HatchKnown` an empty list means no panel), else — an older server — by a
    guess that only reads cells inside the design
    box and only takes air ENCLOSED in the stern plane (a flood from the plane's edge), so leaves and blocks around the
    hull can no longer grow the panel past it. The doors the owner built count as wall for the guess. The tail cube
    sits on the chosen wall plane under the hatch.
  - Doors built into a ship or a player station (`DoorX…`) are drawn closed: a closed **energy** door as its jamb
    posts in the rim colour plus the field (`SpaceDoors.ShowsFieldInSpace`; on the ground the field shows only while
    open), every other kind as its grey closed panels. The spacewalk's door preview shows the field for an energy door
    too.
- **Speed and lighting:** `FxSpaceDust` turns velocity into streaks. Flight motion blur finally follows speed (`UrpScenePost.SetMotion` had no caller). The hull is lit from the system's star (`Sky.SpaceSunDir`).
- **Engines and boost** (`SpaceEngineFx.cs`): the flame, trail, engine light, throttle FOV punch, engine sound and THR readout follow the thrust the helm really applied this frame (`HelmThrottle`, #3920 — zero behind a menu, the full thrust under the autopilot), never the raw stick. The boost (#3925) blends in by `BoostLook` (Client.Core, 0.15 s in, 0.4 s out): a hot orange flame matching the boost gauge with more, bigger and faster particles, an orange brighter engine light, a doubled trail, speed lines in the dust (`FxSpaceDust.FlightBoost`, max-combined with the warp's), a burst of motes and a glow at the nozzles on ignition, FOV +8°/+6° with a small trauma shake through `FxCamera`, and a gently pulsing gauge. The extra particles follow `BoostLook.ParticleShare` (none on Potato, which also skips the ignition burst); Reduce flashes drops the ignition glow and the pulse.
- **Hyperjump** (`HyperspaceWarp`): an `FxTunnel` around the camera, the dust stretched into star lines, FOV punch at the flash; the 2D overlay remains as a faint wash.
- **Traders** warp in and out as stretched light zips.
- **Landing and launch:** the landing descent builds a re-entry plasma sheath (scaled by the body's atmosphere). Launch sends cloud wisps rushing past.
- **Planet scanner:** a pulse from the ship and a beam to the body. A band then sweeps the globe pole to pole, and the found resources glow as seeded points on it.
- **Ship scanner** (#2237, [SHIP_SCANNER.md](SHIP_SCANNER.md)): corner brackets snap onto the target and a ring fills while fire is held. The charge fans four beams from the nose to the target's corners, sweeps a holo plane over it and pulls motes back. Completion runs a scan wave over the target with a flash and a short FX light. The colour is the scanner module's `fx` look (cockpit cyan, Deep scanner teal, Quantum gold). The Quantum scanner's system sweep is a wide pulse from the ship.
- **Life pods and anomalies** (#2241): a pod blinks its beacon and its passenger waves; a rescue plays a short tractor pull. An anomaly is a soap-bubble shell with glitching cubes orbiting it, which ripples and calms when scanned.
- **Wormholes** (#2242): the `Wormhole` shader rift with arcs, motes and an FX light. Flying through runs `WormholeTransitFx` — a crack spreading over the screen, the rush, then an arrival flash. Other players see a burst at the rift (`SpaceWarpFx.Style = "wormhole"`).

### Atmosphere (#2408)

The atmosphere package's world effects ride on the same kit and the same rules (see `ADVANCED_GRAPHICS.md` for
the shader side):

- **Weather drops** (`WeatherFx3D`): one particle system fed through `SetParticles` with the simulation paused —
  the class still integrates every drop itself (open-sky columns, roofs, the hull), the system only draws them:
  velocity-stretched streaks for rain, sleet, acid and sand, round flakes for snow, hail, ash and spores. A drop
  that meets the ground within 14 m leaves a `Dust` splash (every fourth hit; none for the dry forms). Since #3203
  everything rides the world's wind direction (the grass sway's direction) — falling weather with its old strength
  (`WindGrit.FallDrive`: slant + 12 × wind²), the grit with the wind applied once (`WindGrit.Drive`) — the pool scales
  with `FxKit.Density`, spawns are checked per cell for open sky and kept inside the drops' sphere, and the effect eases
  in and out instead of popping (a capture snap settles it). The blown grit of a gale (`dust`) and a
  sandstorm is thin streaks (`WindGrit.Shape`: width from the thin axis, length from the long one) in the ground's
  average atlas colour or white spindrift on frozen worlds (`WindGrit.LookFor`), varied per grain, faded in, at the
  pool edge and near the camera, and multiplied by the `_Sc_Light` block light so it does not glow at night
  (`WeatherFx3D.Grit.cs`); it spawns through the air upwind and skims along the ground instead of dying on it.
  Spores rise: they start 4 to 8 m below the eye, or on top of the ground where that is higher (`SporeRise`, Client.Core).
- **Weather drops with forms** (`WeatherBits`, `WeatherBit.shader`; desktop, Medium and High): the same pool — the same
  number of drops at the same places and speeds — drawn with a form each. Low, Potato and the browser keep the streaks and
  dots above, in looks and in cost.
  - *What each kind is* (`WeatherBitRules.LookFor`, Client.Core): snow = three six-armed flakes and a clump of small ones; hail =
    cut ice grains with a glint; ash = crumbs of dull grey and black char, whose edge glows in thin patches close by, two in five of
    them warm dots far away; spores = a
    small ball with a rough skin and short hairs; rain, drizzle, sleet, acid, meteors = a slim line with a bright round head and
    a tail that runs out, half to two thirds as wide as the old bar and about twice as long; grit = of twenty grains seven stones
    (splinters of ice as spindrift), eight fine lines, five wide faint wisps.
  - *The forms* are cells of one sheet (`WeatherForms`, 4 × 4 cells, 512², light and dark only — the colour stays the weather's or
    the world's). It is drawn once per run on another thread, some tens of milliseconds; until it is there the plain look draws.
  - *The shader* places the corners of every card itself: flakes turn and rock, lines lie along their velocity. It tells one drop
    from another by its pool slot, which travels in the particle's age (`WeatherBitRules.SlotAge`). A form smaller than about
    14 pixels goes over into a soft dot. A line's card is never narrower than 2.6 pixels, and a line thinner than one pixel gets
    fainter; a grain of blown grit is never smaller than 5 pixels. Close by a line is never wider than `Slim` times its distance
    (about 15 pixels at 1080 lines), so no drop becomes a broad bar. Right in front of the eye nothing is drawn
    (`NearFrom`, `NearTo`); for a line its nearest point counts, because the tail of a drop that has fallen past still hangs there.
  - *Light:* the world's light, the lamps and crystals of the place (LOOK.md §25), headlamps and flashes, once per corner. Water,
    snow and hail never get darker than `Night` (0.85): the plain drops take no light at all, and a night's rain should stay as
    visible as it was. Blown grit follows the world's light down, as the plain grit does. Ash, spores and meteors shine by
    themselves, as they always did.
  - *Sway:* flakes swing across and along the wind and hang at each turn (`WeatherBitRules.Sway`); on average they go nowhere.
  - *Splashes:* as many as before, now five droplets thrown up and a ring that runs outward. On water the ring has its full
    strength; on land it is faint (0.35) and shows only where something lies right below it. One particle system of its own (48 at
    most), two cards a splash.
  - *Reduced effects* thins the pool and drops the splashes as before; *Reduce flashes* takes the sparkle of the facets to 0.35.
  - `weatherbits=off` (`-lookOff`, `PerfProbe`) brings the plain look back on every tier. The Player.log line
    `[Weather3D] precipitation …` ends with `forms` or `dots and bars`.
- **Cloud deck** (`Clouds`): the drift is accumulated per world step and the look eases toward the weather over
  ~10 s (`CloudDeck`, Client.Core, #3202) — the old `world time × wind` placement jumped whenever the wind changed.
- **Shooting stars** (`ShootingStars`): a stretched particle on the night dome every 45–110 s (2–5 s in a meteor
  shower), and very rarely a slow blinking "distant ship". Off by day, in space, aboard a station.
- **Light-shaft cards** (`LightShafts`): Cloud-shader quads hanging along the sun direction from openings the chunk
  scan finds (open-sky columns at the camera's height with roofed neighbours), with `Motes` dust drifting in them.
  Only while the camera is in the shade and the sun is up; High 12 cards, Medium 6, Low none.
- **Bubbles** (`AtmosphereProbe`): `Motes` rising past the visor while submerged; the caustics and the water haze
  are shader-side (`AtmosphereCommon.hlsl`, `Sky.ApplyFog`). The older IMGUI wash in `WeatherFx` thins to ~15 % while
  that haze is active (`Sky.UnderwaterFog`, #2416) and keeps its 34 % with the effect off. All three ask the rendering
  camera's own cell (`WeatherFx.Camera`, wired in `WorldRig`): the wash used to ask the body's head point, so a swimmer
  floating at the surface — or a third-person camera above the water — saw the whole screen blue (#3923). The same on
  every tier: the wash is one full-screen IMGUI quad.
- **Soft particles** (#2403): `Particle` / `ParticleAlpha` fade within 0.5 m of the depth behind them on Medium+
  (`_Sc_ScreenFx` × `_Sc_SoftParticles`). `ParticleSmoke` (#3274) fades over 0.5 m or 0.6 × the puff's half size,
  whichever is more, so a 15 m volcano puff never cuts a hard line into the slope.

### Ambient motes and campfires (cozy package: #2808, #2818, #2821)

- **Ambient motes** (`AmbientParticles`, one additive `ParticleSystem` that follows the camera's position). The rules
  live in `AmbientMotes` (Client.Core, unit-tested): `ModeFor` picks the mode, `StyleFor` the look.
  - *Outdoor*: the planet's own motes, only in the open air — never in space, a station, an airless sky, aboard, in a
    cave or under a roof. The roof test is `GameBootstrap.ExposedToSky`, except that a column holding only flora
    (leaves, giant mushroom caps) counts as open air, so pollen still drifts under a forest canopy.
  - *Look per planet type*, else per flora theme: embers (lava, rising), frost (ice and tundra worlds, settling), ash
    (ashen), toxic green (toxic worlds), pollen (tropical), golden meadow pollen (temperate), gold-and-pink petals
    (flower fields), seeds (savanna), sand / rust dust / salt / black sand (the deserts), crystal glints, marsh motes
    (swamp), slow rising soft-violet **spores** (fungal), eerie teal-violet (corrupted). Plain dust only on rocky
    and highland worlds. Each style has two colours (each mote a random mix), a rate, a steady rise or fall
    (`velocityOverLifetime`), a size and a lifetime.
  - *Lamplight* (#2818): at home (`GameBootstrap.AtHome`: aboard, or under a roof in the own base's air) a few very
    slow, tiny amber-cream motes drift near the fixtures within 9 blocks (full-reach lights only, not the faint
    natural emitters), born in free air mostly below the lamp. Stepping home fades the outdoor motes out within a
    second. Off under Reduced effects.
  - Rates follow `FxKit.Density` live (outdoor 15/s, lamplight 2.5/s at density 1): the preset and Reduced effects
    apply without a restart.
- **Campfires** (`CampfireFx`, #2821): every lit `campfire` (never `campfire_off`) within 24 blocks sends up slow
  ember sparks (`FxKit` `Motes`, ~2.4/s) and a thin, soft smoke column (`Smoke`, ~1.6/s, alpha ≈ 0.2). Density-scaled,
  thinned with distance, at most 6 fires (Low 3, Potato 2). Sparks and smoke die before the ceiling: their lifetime
  follows the free headroom over the fire (a block right on top stops both). The smoke leans with the wind under open
  sky; since #3274 the smoke shader dims it with the world's light at night, and the colour only warms a little after
  dark (the fire's glow). No particle system or material of its own.
- **Finding lamps and fires** (`NearbyLights`): no grid walk. The world's light-source index
  (`ClientWorld.LightSourcesNear`, only the chunk buckets in reach) plus the lamps of the parked ships, which are
  objects outside the world grid (`LandedShipView`) — a ship's lamp list (`ShipMeshBuilder.LightSources`) is built once
  per hull change. A lit campfire is a light, a cold one is not, so the index finds exactly the burning ones.

### Flames: fire, campfire, torch and lantern (#4517–#4522)

A burning cell used to be a see-through cube wearing one still flame picture on all six faces, and the torch, the
lantern and the campfire had their flame painted into their tile. Now the flame is drawn per pixel on a card that
turns to the eye, and what burns stays visible under it.

- **What burns stays visible — the server says what it is.** When a block catches fire the server stamps the fuel's
  kind into the fire cell (`FireFuel`, `GameServerFire.Ignite`): *ground* (a plant, a rug, oil — anything that never
  fills its cell), *crown* (tree leaves, needles, fronds) or *block* (a saguaro, a mushroom cap, the tainted log; living
  tree trunks and planks do not burn). The stamp sits in the cell's **shape descriptor**, in the orientation bits of a
  descriptor whose form is 0 — a plain cube for every reader of forms, so collision, sight lines and the form mesher
  see nothing new. It travels where the shape already
  travels (`BlockChanged.Shape`, the chunk data, the saved block edits): no new message, no new block, no protocol or
  save version. A cell that burns down to ash or is put out gets shape 0 again. A fire without a stamp (an old save)
  burns as *ground*.
- **Under the flames** (`ChunkMesher.Fire.cs`). *Ground*: a ragged bed of embers (`fire_embers`, cut out, turned by the
  cell's hash) a hair above the top face of the block below; nothing where no block carries it. *Crown*: the cell's
  shell in charred leaves (`fire_charred_leaves`, a rigid cut-out). *Block*: the cube in charcoal with glowing cracks
  (`fire_charred`). Crown and block go through the ordinary cube path with a few values replaced, so they get its face
  culling, light and ambient occlusion; a charred body draws no face toward a burning neighbour whose body covers it.
  All three glow with the torch's flicker (tint mode 7). A lit **torch** wears its stick without the painted flame
  (`torch_stick`); the **lantern** keeps its tile (the glass stays, the flame stands in it) and so does the
  **campfire**. The four tiles are no blocks: `LookFlames` gives them slots in the atlas's extras band the way
  `LookSod` does for the geyser's hole. Their names are `FlameRules.Tiles`, which the band's room guard counts
  (`AtlasSlotAllocatorTests.ShippedFaceTiles_FitTheExtrasBand`); `ChunkMesherFireEditModeTests` (Unity EditMode) pins
  what the mesher draws for each fuel kind and that nothing changes without the flame look.
- **Where the classic look stays.** `GameLook.FlameLook` holds one bit per thing (fire, torch, lantern, campfire); the
  flame view draws a card for a set bit and the mesher leaves the painted flame out for exactly those. A bit is clear —
  and the thing looks as before — when the flame shader does not run on the client, and when a **player painted the
  thing's tile** (the local pack or the world's texture layer wins for `fire`, `torch`, `lantern` or `campfire`): a
  fire somebody drew themselves is shown as drawn. The mesher gets the bits only for the streamed world chunks, so a
  ship (parked or flown), a held block, an icon and the previews keep the classic look. A change of the bits re-meshes
  the loaded chunks (`GameLook.MeshTierKey`).
- **The flame view** (`FlameView`). Every 0.2 s it asks the world's light-source index
  (`ClientWorld.LightSourcesNear`; a fire, a lit campfire, a lit torch and a lit lantern are all lights, an unlit one
  is not) for the lights within 44 blocks of the player, keeps the nearest up to the preset's budget, and hands them
  to the `FlameTracker`: a flame that appears within 24 blocks grows in over 0.35 s, one whose cell stopped burning
  shrinks out over 0.3 s. All cards are **one dynamic mesh, one draw call**; it is written again only when the set
  changed or the player moved 1.5 blocks (the order far to near). Each vertex carries the flame's foot, the card's
  corner and size, a seed, the two times, how far the card is pushed toward the eye (in front of a charred body) and
  the lick's rise and cycle; the vertex colour is the dye of a dyed torch or lantern. The flame clock is world time,
  so the flames hold behind the pause menu.
- **The shader** (`BlockFlame`). The vertex stage opens the card: upright, turned about the vertical to the eye,
  leaning back toward it when seen from above. The pixel stage draws a teardrop — wide low down, a point at the top, a
  soft rounded foot — and scrolls a tileable noise (`MistNoiseTexture`, two octaves) **up** through it; the noise
  counts for little at the foot and for much at the tip, so the tip tears into tongues that rise and break off, and a
  third, slow read sways the tip. Colour follows the heat: a pale yellow core, orange, a dark red fringe. On an HDR
  preset the core goes well above white (tone mapping and bloom make it glow); on an LDR preset the same ramp stays in
  range. A dyed flame runs from the dark dye through the dye to a pale core. Nothing is drawn within a quarter block
  of the eye (standing in a fire does not blind), the card melts into the surface behind it from Medium (soft
  particles), and the shared haze takes a far flame. Premultiplied alpha, no depth write. `BBTS_FLAME_LITE` is the
  cheap path: one noise read per pixel instead of three (no fine octave, the sway a sine).
  The shape's formulas stand a second time in plain code (`FlameShape`, Client.Core) so the headless suite can check
  them; `FlameShapeTests` fails when one side changes without the other.
- **What goes with a spreading fire** (`FireFx`, #4520). Sparks (`Motes`) and dark smoke (`Smoke`) rise from the
  burning cells within 28 blocks — a fixed amount for the whole fire, not per cell: the preset caps how many cells
  count, each spark or puff starts at a cell picked at random, so a burning forest smokes all over at the cost of a
  few campfires. Nothing rises through a block. One flickering `FxLights` light sits on the nearest burning cell,
  stronger for a bigger fire (not on Potato: there the fire's block light is all). A cell that stops burning gets a last puff: sparks and soot where it burned down to ash,
  pale steam where water or rain put it out (at most 6 puffs a second). The crackle is the existing `fire_crackle`
  bed. **Not built:** heat shimmer over a fire, and new sounds.

| Preset | Flames (nearest first) | Cards per big flame | Rising licks | Shader path | Cells that count for sparks and smoke |
|---|---|---|---|---|---|
| High (desktop) | 512 | 2 | 2 | full, HDR | 10 |
| Medium (desktop) | 320 | 2 | 1 | full, HDR | 8 |
| Low (desktop) | 160 | 1 | 0 | full, HDR | 4 |
| Potato (desktop) | 64 | 1 | 0 | lite, LDR | 2 |
| Browser, Low | 96 | 1 | 0 | lite, LDR | 4 |
| Browser, Potato | 48 | 1 | 0 | lite, LDR | 2 |

A torch and a lantern are one small card on every preset; "big flame" is a burning cell or a campfire. A burning cell
beyond the budget keeps its glowing ember bed, crown or block and only goes without the card. The numbers are
`FlameRules` (Client.Core) and `FireFx.EmitterCap`; `FlameRulesTests` pins the table. **The cost of the flames in a
browser tab has not been measured** — the browser values are the reduced path chosen without a measuring round.

### Smoke, geyser vents and volcano craters (fog & smoke package: #3274–#3277)

- **The smoke look** (`ParticleSmoke` shader, `FxKit.Smoke.cs`, #3274). The cheap stylised recipe — the AAA six-way
  lighting needs VFX Graph and simulated flipbooks, which the browser cannot run:
  - *Shape*: a procedural 128² atlas of 2×2 billowy puffs (`SmokePuffs`, Client.Core, tested headless): A = density,
    G = the billows (high on each lobe's dome, low in the creases), R = an erosion noise. Baked once per process, linear,
    mipmapped. Each particle picks a tile and a mirror from its stable random, starts at a random angle and turns slowly
    (`EmitParams.rotation` / `angularVelocity` in `FxKit.Emit`).
  - *Light*: a fake sphere normal from the vertex's offset to the particle centre plus the view axis, so it is right
    whatever the particle's rotation. Wrap lighting from `_Sc_SunDir`: a bright sun side, a darker far side tinted 30 %
    toward the sky's hue, a thin silver lining with the sun behind the puff. The sun's hue is `_Sc_Light` normalised (it
    turns warm at sunset because the Sky warms the light there); the level is `_Sc_ModelLight` (#3265), so smoke darkens
    at night and in caves like every model. With no sun to speak of (night) the direction fades to an even dim light.
  - *Erosion*: alpha × saturate((density × (0.55 + 0.45 × noise) − threshold) / 0.22), the threshold rising from −0.2
    to 0.75 over the lifetime — the edges fray and holes open instead of the whole puff fading evenly.
  - *Colour over life*: young puffs a little warm, old ones a little cool; the haze per vertex (`BbtsHaze`); soft
    particles (above); a near fade within ~2 m so a puff drifting through the camera never fills the view.
  - *Vertex streams* (`FxKit.SmokeStreams`, order = layout): POSITION, COLOR, TEXCOORD0 = (uv, `AgePercent`,
    `StableRandomX`), TEXCOORD1.xyz = `Center`. The `Smoke` and `Plume` emitters sort by distance. Without the shader
    (a stripped build) both fall back to the old soft dot on `ParticleAlpha`. The Built-in RP fallback pass keeps the atlas
    and the erosion, unlit.
  - Every `Smoke` user benefits without a change (defeat puff, blaster, impacts, the tank spider's valve, ship smoke,
    contrails); the campfire's own night darkening was dropped because the shader now does it.
- **Geyser vents** (`GeyserView`, `GeyserView.Emit.cs`, #3275/#3276). The vents come from the world's **marker
  index** (`ClientWorld.AddMarkerBlocks` / `MarkersNear`, `ClientWorld.Markers.cs`): a per-chunk bucket of the
  registered blocks' cells, filled when a chunk is stored, kept in step by block changes, dropped with the chunk, measured
  the short way round both seams — like the light-source index. Refreshed twice a second; no grid walk (the old view read
  ~2 000 cells every 0.75 s and saw vents only within 7 blocks).
  - *Steady steam* within 96 blocks (`VentRules.SteamRange`): 4 soft puffs a second at density 1, thinned to 30 % at
    the edge (bigger puffs far away), leaning with the wind under open sky, dying before a roof (the headroom over the
    vent, up to 10 cells; a smothered vent stays quiet). It calms while the vent erupts. Beside a
    vent the ambience plays the `vent_hiss` bed, under fire and lava, over water (`ClientAudio.QuietBed`).
  - *Out of the opening*: every puff, droplet and ember is born over a raster cell of the hole this vent shows
    (`VentForm.InHole`, the variant from the same cell hash the mesher uses; [LOOK.md](LOOK.md), the geyser's opening),
    so nothing starts inside a stone of the rim. Only the start is that narrow; the column widens above it.
  - *Eruptions* within 48 blocks (`VentRules.EruptionRange`) and with at least 4 free cells overhead, at random:
    `VentSchedule` (Client.Core, tested) cuts the world time into 24 s slots, each holding one eruption at a hashed
    offset in its first 16 s with a hashed strength (0.4..1, big ones rarer) — so 8–40 s apart, deterministic per vent
    cell, O(1) for any clock, and a long frame or clock jump fires at most one fresh eruption (never a backlog). One
    clock: the world time (#3276 mixed `Time.time` with it). An eruption lasts 1.2–3.6 s with the strength: billowing
    `Smoke` puffs thrown up at 7–15 m/s that the emitter's speed limit drags to a drift while they swell; a water geyser
    adds white `Spray` droplets arcing back (gone at the vent's height again), a volcanic vent dark ash, `Sparks` embers
    and a short warm glow (`FxKit.Flash` + `FxLights.Flash`, dimmed by Reduce flashes). Throw speeds stay under
    √(2·g·headroom). The existing `geyser_erupt` sound plays at the vent (louder with the strength).
  - *Look*: volcanic or water from the world's traits — `WorldGenerator.VentsVolcanicFor` (lava or the volcanic tag,
    or a dry world whose vents come from its volcanoes), not a list of planet keys. The steam is white with 15 % of the
    world's mist colour (`VentRules.MistTint`, `SteamTint`; −1 = white), never darker than 0.72 per channel.
  - *Budget*: at most 3 / 5 / 8 / 12 vents (Potato → High), nearest first; everything density-scaled through the shared
    emitters — no GameObject, particle system or material of its own (the old view leaked two materials and spawned 16
    primitive cubes per eruption, #3276).
- **Volcano craters smoke** (`VolcanoSmokeView`, #3277). `WorldGenerator.VolcanoCratersNear` answers every crater
  within a radius (centre in the asking point's frame, crater radius, rim height, lava-pool top) from the volcano
  hotspot grid; the client asks the far terrain's main-thread generator (`FarTerrainView.MainThreadSource`, configured
  exactly like the server's), so no network data. Every 3 s or 32 blocks walked, craters within the far-view range
  (160 blocks without far terrain, 400 at most). Over each a steady column of big `Plume` puffs (6–10 m, 14–20 s,
  ~1.4/s at density 1) rises out of the pool at ~3 m/s; one shared force on the `Plume` emitter (`FxKit.SetPlumeForce`)
  bends the column with the wind the higher it climbs and lets the lift fade as it cools. Dark ash on volcanic worlds,
  a lighter grey steam (mist-tinted) elsewhere. 1 / 2 / 3 / 4 craters (Potato → High). Off in the flight view; the
  haze fades far columns like the land under them.

### Multiplayer (#2158)

The client mirrors its own tool actions as a cosmetic **`FxIntent`** (tag 278):

- fields: kind = `FxActionKinds` shot / melee / mine / scan / gadget / place, item key, from/to, hit;
- rate-limited on the client (0.1 s);
- sent in the sender's frame: the scene on a world, the flight-instance frame in space.

The server (`GameServerActionFx`) validates it cheaply:

- a 12/s token bucket;
- the key must be known;
- finite floats;
- `From` within 6 blocks of the sender and `To` within 64, measured across the seam (space: 24 / 128);
- then relays it as **`ActionFx`** (tag 279) to the *other* players in the same world within 96 blocks (space: the same flight instance, 160).

A melee `ActionFx` (#2279) also moves the remote avatar: `PlayerAvatar.Swing()` for blades, tools and fists,
`PlayerAvatar.Punch(push)` for the gloves (the energy gloves alternate left and right per avatar — no sync needed), and
plays the swing cue in 3D where the other player stands (plus the hit cue at the target). Before #2279 nobody saw
or heard another player's melee attack at all.

Successful gadget uses broadcast `ActionFx` with `Outcome = true` to everyone in range, including the user. Creature kills broadcast **`CreatureDefeated`** (tag 280) before the list drops the creature.

Two kinds are the **server's alone** (`FxActionKinds.IsValid` refuses them from a client), like the ship's `Roll`: a
held-beam weapon's `WeaponBeam` (#3898 — one per resolved beam tick, along the line the server validated, to the others
near) and `WeaponBeamEnd` (the beam is over; to the others and, when the server ended it, to the shooter).
`BeamWeaponView` draws them as one `HeldBeamLine` per beaming player — see [HELD_ITEMS.md](HELD_ITEMS.md) §7. `FxRemote`
ignores both kinds, as an older client does.

**No protocol bump:** the messages are cosmetic, and an older peer's `NetCodec.Decode` returns null for an unknown tag (`UnknownOrMalformedExtendedFrames_AreDropped`).

### Decals: scorch marks and craters (#3058, High on desktop)

Only on the High preset of a desktop client (`HighDetails.Decals`, the *Scorch marks and craters* switch). The browser
and the lower presets never create one.

- **Voxel-face decals, not depth projection.** A mark is a small mesh laid on the visible faces of the solid cells in
  its box: one quad per exposed cube face, lifted a few millimetres, pulled in at convex edges by the mesher's bevel,
  UVs projected into the mark's own plane. So a mark never lands on a creature or a player (they are not cells), never
  slides, and needs neither the depth texture nor a stencil. `DecalFaces` (Client.Core) picks the faces: angle to the
  mark's direction, radius across its plane, depth off it; a crater only marks faces that see a point above its centre,
  so a cave ceiling or the far side of a pillar stays clean. Shaped blocks, glass, liquids, lava and flora are skipped
  (`FxDecals.Classify`).
- **Sources.** `FxDecals.Shot` at the moment a shot's impact plays (`FxShots`, terrain hits only — the local player
  knows the exact face). Other players' shots arrive as from/to only: `VoxelRay` (an exact voxel DDA) finds the surface,
  accepted within 0.3 m of `to`, and moves the beam's end onto it. `FxDecals.Crater` for the terrain blaster
  (`FxGadgets.Blast`, 4 m, embers), creature stomp/strike/dive/swallow (`CreatureView.PlayWorldFx`, cracked ring) and a
  destroyed speeder (`SpeederView`, 2.5 m, embers).
- **Look.** A procedural 256² atlas (`DecalPatterns`, Client.Core): scorch, dent with a crack star, cracked quake ring,
  burnt crater; R = soot, G = embers. `Decal.shader` multiplies the soot in (`Blend DstColor Zero` — the surface keeps its
  own lighting) and adds the embers in a second material (`One One`, HDR, so bloom picks them up), queue `Geometry+400`,
  `Offset -1,-1`, faded toward the haze in the distance.
- **Life.** At most 64 marks, the oldest recycled; a repeat hit on the same spot renews it. 45 s, then a 15 s fade
  (craters 90 s). A block change in a mark's box rebuilds it after 80 ms — a blaster crater scorches the freshly carved
  faces, a small mark follows its surface when the block is mined. A world reset or hyperjump clears all; hidden in the
  flight view.

## Budgets

| Preset | Particle density | FX lights | Notes |
|---|---|---|---|
| Potato | 0.35 | 2 | LDR, no bloom |
| Low | 0.6 | 4 | LDR on WebGL |
| Medium | 0.85 | 8 | |
| High | 1.0 | 8 | |

*Reduced effects* halves the density and drops the optional layers (`FxKit.Rich`).

The weather's drops: 280 at most, times the density and the weather's own strength, on every preset. With forms (Medium and High)
they are one draw call and four vertices a drop as before, plus a second draw call while splashes are alive (48 at most, eight
vertices each). One moment each at 1920 × 1080, the cards cover this much of the picture (dots and bars before): snow 0.3 % (0.8), rain 1.9 % (1.6),
a thunderstorm 4.0 % (3.4), meteors 5.9 % (4.9), a sandstorm 6.2 % (2.8, its wisps are wide and faint).

Emitter caps per kind are in `FxKit.BaseBudget`. Full breaks are limited to 6 per frame. The space dust is 900 quads at High, scaled down with density.
The ambient motes (15/s outdoors, 2.5/s lamplight, 160 at most) and the campfires (6 fires; Low 3, Potato 2) scale
with the same density. So do the geyser vents (12 vents; Medium 8, Low 5, Potato 3) and the volcano craters (4; Medium 3,
Low 2, Potato 1); the `Smoke` cap is 240 (#3275: + the vents), `Plume` 140, `Spray` 240. The firework stars (#4105):
`Firework` 720 (four big bursts at once at High), `FireworkTrail` 360; a burst draws about 170 stars at High, 150 at
Medium, 100 at Low and 60 on Potato, half of that while more than six bursts are alive.
The flames (#4518) are one draw call whatever their number: 512 at High, 320 at Medium, 160 at Low, 64 on Potato, 96 and
48 in the browser; a spreading fire's sparks and smoke count 10 / 8 / 4 / 2 burning cells — the table under "Flames".

## Accessibility

- **Screen shake** (0–100 %, default 70 %) scales all trauma and kicks. *Camera motion* off silences them. Both sit
  in the Comfort section since #2518 (they were under Controls; the settings keys did not change).
- **Reduce flashes** follows XAG 118 / WCAG 2.3.1. It clamps the full-screen flashes: damage, death, ship destroyed, the hyperjump flash, the photo shutter, the flight hit flash and the big explosion and blast flashes.
  Since #2807 also the storm lightning: the screen wash peaks at 0.15 instead of 0.6, the bolt streak at half
  brightness, and `WeatherFx.LightningFlash` is published already damped (× 0.25), so the Sky's terrain flare follows
  without a switch of its own. The hull emergency light (`ShipDamageView`, below 25 % hull) glows steadily instead of
  pulsing, and every flickering FX light (`FxLights` `flicker`: the emergency lamp, the engine light, the wormhole) holds
  steady. Nothing in the effects pulses faster than 3 Hz anyway (the emergency pulse is 0.8 Hz).
- **Flames** (#4518): a flame moves, it does not flash — its height breathes by a few percent at about 1.4 and 2.2 Hz.
  *Reduced effects* draws every flame as one card without rising licks and halves a fire's sparks and smoke; *Reduce
  flashes* holds the fire's light steady (it is an `FxLights` `flicker` light).
- **Mute alarms** (#2052) silences the Crystal Net sirens and, since #2807, the ship's `hull_alarm` beep.
- **Reduced effects** is now exposed in the settings (Comfort section).
- Colour is never the only signal. Shield vs hull also differs in shape: hex ripple vs sparks.

## Gotchas

- **New shader:**
  - add the `.meta` GUID to `GraphicsSettings` Always-Included **and** `BuildScript.RuntimeShaders`; `RuntimeShaderInclusionTests` catches missed literals;
  - keep all `Properties` inside one identical `UnityPerMaterial` cbuffer (`ShaderSrpBatcherEditModeTests`);
  - never put `_Sc_*` globals there.
- **Linear colour space:** authored colours go through `FxKit.Lin` / `ShaderColor.Srgb` before reaching a material or a particle/mesh stream.
- **A `MaterialPropertyBlock`** takes that renderer out of SRP batching. It is fine for the few short-lived effect renderers, but don't put one on terrain.
- **`FxHolo` x-ray pass** relies on the terrain's depth being written. It sits in `Transparent+50`, never in the Background queue, which is why the old `SunGlow` ore markers were hidden (#2151).
- **Positions:**
  - On a world, effect positions are scene positions; network positions go through `GameBootstrap.ScenePos`.
  - In the flight view, entity positions are local to the `SpaceScene` root; convert with `_root.transform.TransformPoint`.
- **No real lights** for effects. Use `FxLights` or `FxLightBridge`.
- **Cloning the view camera** (photos, clips): `Camera.CopyFrom` copies the Camera only, not URP's
  `UniversalAdditionalCameraData` — the clone renders without the post stack and without the opaque texture the
  heat-haze quad reads. Call `UrpCameraClone.Sync(source, clone, settings.RendererIndex)` after `CopyFrom` (the clip
  recorder's `ClipFrameWriter`, #2405, and the photo camera `CameraTool`, #2809, in the browser and when the view camera
  drew nothing) and add the clone to `Sky.WorldCameras` so it gets the haze. On the desktop a photo is a copy of the
  player's own frame (`CameraFrameGrab`), taken before URP's sharpening upscaler: with the player's own 3D resolution
  below 100 % it is a little softer than the screen.
