# World Generation — Seed → Galaxy → Planet → Surface

> Status: **Implemented.** The whole universe — every system, body, planet surface, biome, fluid,
> plant and creature — is derived deterministically from a single 64-bit world seed. Almost nothing
> is stored: server and every client regenerate identical worlds from the seed alone; only player
> deltas (placed/broken blocks, bases) persist.

This is the *how it all fits together* reference for procedural generation. For the fluid routing
internals see [FLUID_ROUTING.md](FLUID_ROUTING.md); for torus topology see [WORLD_WRAP.md](WORLD_WRAP.md);
for the system-flight layer see [MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md).

---

## 1. The one rule: everything hangs off the seed

A world has a single `long` seed (`WorldMetadata.Seed`). Every decision below is a **hash of that
seed plus some coordinates/indices**, never a running random stream. Two consequences:

- **Determinism** — same seed ⇒ byte-identical universe on every machine, with no stored world state.
- **Independence** — each layer hashes with its own salt, so adding a moon to planet 3 changes
  *nothing* about wrecks, stations, or the terrain of planet 1. Existing universes stay stable when
  content is added.

The primitives live in [`DeterministicRandom.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/DeterministicRandom.cs)
(xorshift64 PRNG, not platform `System.Random`) and [`Noise.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/Noise.cs)
(`Hash`, value noise, and torus-periodic FBM).

```
SEED
 └─ Galaxy ──> Star systems ──> Celestial bodies ──> PlanetType
                                                       └─ (on entry) World surface:
                                                          Terrain → Biomes → Water/Rivers → Flora → Fauna
```

---

## 2. Galaxy → system → body

Built by [`UniverseGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/UniverseGenerator.cs) (the retype
and guarantee passes); the per-system layout — header and name, planets, moons, twin sizing, asteroids, stations,
wreck, in that draw order — is `UniverseGenerator.Systems.cs`, the start-system guarantees `UniverseGenerator.StartSystem.cs`.
The data shapes are in [`Galaxy.cs`](../../src/BlocksBeyondTheStars.Shared/World/Galaxy.cs).

- **36 star systems** in a new world (`WorldDescription.NewWorldStarSystemCount`, #3997; the class default stays 12
  for older configs and tests), each with a random 2D star-map position. The launcher's Universe-size tiers send
  24 / 36 / 48 / 64 (Small / Normal / Large / Huge) with the normal planets and moons per system, and every new world
  charts its star map per player ([HIDDEN_STAR_MAP.md](HIDDEN_STAR_MAP.md)). Older worlds keep their 6 / 12 / 20 / 32
  tiers (#1615) or their "Growing" galaxy (#1123, soft cap 48). The CLI clamps `--systems` to 1..64. The galaxy is
  metadata only — a system costs nothing until a player is in it.
- Per system: **2–6 planets**, each with **0–3 moons**, plus **2–3 landable asteroids** and (rarely)
  **1–3 space stations**.
- Each asteroid rolls one of five **families** (#515) — `asteroid` (stony), `asteroid_metallic`,
  `asteroid_icy`, `asteroid_carbon`, `asteroid_crystal` — weighted by each family's `spawnWeight`, so
  adding one is a pure `planets.json` change. They are all `selectable: false` (never a system planet)
  and all recognised by `WorldConstants.IsAsteroidType`, which is what maps them to the Asteroid size
  class. The draw uses its own hash, so it never shifts a system's stations or wrecks.
- Each body gets a **deterministic orbit position** (polar coordinates around the star: first planet
  ~670 units out, +520 per planet ± jitter; moons 90 + m·55 around their planet) and an **orbit
  period** (planets 6–40 in-game days, moons 0.4–2.5, ~20 % retrograde). The orbit period is a
  purely visual phase driver — it never disturbs landing, travel distance or pad reservations. The distance from the star sets
  how bright a world's day is drawn (`SunDistance`, #4720, [LOOK.md](LOOK.md) §1); no rule of the game reads it.
  Positions are not saved: they come from `UniverseGenerator.BaseOrbit` and `OrbitStep` at every start, so a new number moves the
  bodies of every existing world. That was done once, on purpose (#4757, 2026-12-28): the first orbit went from 420 to 670,
  because the star as a ball (#4725) filled more than half of the view from there. What moved with it: `SunDistance.Near`/`Far` (no
  day got brighter or darker), the star-circling bodies of `data/systems` and the orbit of a story pack's system. What a player
  built in space is stored in the flight scene of the body they took off from and stays beside that one, but no longer beside another planet.
  Where a planet came to stand on such a station, `StationShell` moves the station sideways out of the planet's keep-out shell
  when it is loaded, once.
- **System archetypes (#546, worlds created ≥ 0.9.2):** when `WorldDescription.SystemVariance` is on,
  each system rolls a character class in
  [`SystemArchetypes.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/SystemArchetypes.cs)
  (own `Hash01` salt 500; 501/502 serve the size-bias and twin-orbit draws) that shapes the counts
  above: **Standard** (30, exactly the legacy rolls), **Lone Giant** (12: 1 size-biased planet,
  4–8 moons), **Swarm** (12: 6–9 small planets, ≤1 moon), **Belt** (10: 5–8 asteroids), **Hub**
  (10: stations guaranteed), **Desolate** (12: 1–2 planets, nothing else), **Pirate Haven**
  (8: no stations, wrecks doubled), **Twin Worlds** (6: two like-sized planets on close orbits).
  System 0 (home) never rolls Desolate/Pirate Haven. Runtime consumers resolve the archetype from the seed — nothing
  is persisted. **The start system is home too (#3436):** the start body is the first planet of the start type, so a
  world can start outside sys0 in a rolled Desolate/Pirate Haven; its *inhabitants* (trader traffic, the bandit-ship
  flag, ambient drones/UFOs, the bump's `spaceHostility`) then follow `SystemArchetypes.ForStartSystem` (a re-draw
  from the home table, any safe roll unchanged) via `GameServer.SystemArchetypeOf`. Its *layout* keeps the rolled
  archetype (`RolledSystemArchetypeOf`): bodies, the injected start station, debris fields and themes, and the
  once-stamped bandit camps (a changed count would leave guardless huts). `SystemVariance` **defaults to false** on `WorldDescription` (old saves regenerate
  unchanged) and to **true** on `ServerConfig`'s creation-time description (new worlds get it).
- **Per-body size bias (#549):** archetypes set `CelestialBody.SizeBias` ∈ [-1, 1], which
  `WorldConstants.CircumferenceFor(key, class, bias)` maps onto an extended band (planets
  4000–16000 instead of 5000–12000). Bias 0 is bit-identical to the unbiased size — that invariant
  protects every existing save's terrain. The bias applies on top of the generation's base size (the
  classic id hash, or from generation 26 the seeded one — §43; `BiasToward` inverts either, so twins stay
  twins). The client never recomputes a size: the server sends each body's circumference
  (`NetBody.Circumference`, #2691) and the orbit spheres, sky bodies and pad-map bakes read it through
  `BodySize.CircumferenceOf`; `NetBody.SizeBias` only feeds the classic fallback for an older server.
- **Asteroid belts (#683, worlds created with `WorldDescription.AsteroidBelts`):** the system's
  landable asteroids share 1–2 **orbit annuli** instead of scattering across the whole disc (which
  regularly parked them inside a planet's orbit lane). The outer belt always sits one orbit step
  beyond the outermost planet; big systems (5+ planets, 4+ asteroids) may roll a second, inner belt
  into a ≥620-unit gap between two planet orbits. Members occupy evenly spaced angular slots with a
  small wobble (radial jitter ±60), so the flight view's clear-gap guarantee holds by construction.
  Geometry uses the `Hash01` **8xx salt series** and never the body rng. Like `SystemVariance`, the
  flag **defaults to false** (old saves keep the legacy `DiscPoint` scatter byte-identically) and to
  **true** on `ServerConfig`'s creation-time description; `--belts off` is the escape hatch
  (mirrors `--variance`). At runtime every asteroid body also carries a **mineable rock cluster** at its flight-view
  position (server: `AddBeltRockClusters`, shared transform `SystemBodyLayout.FlightViewScale`),
  and launching *from* an asteroid spawns a dense 9-rock local field instead of the classic trio.
  The flight chart draws grouped members as one translucent belt band (`ui.map.belt`) instead of
  stacked per-body orbit rings — and so does the travel screen's small system chart (#2745,
  `Client.Core/SystemOrreryLayout`, the same grouping on the star map's bodies; where it spreads orbits that lie too close
  to read, a belt keeps its width and moves as one band, `OrbitSpacing`, #4726).

- **Wormholes (#2242):** after the galaxy is built, [`WormholePlacer.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/WormholePlacer.cs)
  links a few procedural systems in two-way pairs (world option `Wormholes`, default *Rare* = one pair per 12
  systems). It only reads the finished systems and uses its own `"wormhole:"` salt, so it never shifts a system,
  body or lane; the story's finale system is never a candidate, and nothing is persisted. See
  [WORMHOLES.md](WORMHOLES.md).

A `CelestialBody` stores only Id, Name, `Kind` (Planet/Moon/AsteroidField/SpaceStation/Wreck), a
**`PlanetType` key**, and orbit data. The body's *content* is generated only when a player enters it.

Each layer uses a distinct hash salt (e.g. `Noise.Hash(seed, systemIndex, 1, 1)` per system, separate
calls for angle/radius/period) precisely so unrelated bodies don't shift when one is added.

### Naming (#678)

Names are **display-only** (everything keys on the body `Id`) and come from a naming-only rng stream
(salt 700 per system) in [`NameGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/NameGenerator.cs):

- **Systems** roll one of several registries: coined proper names (~55 %, "Tharion"), catalog
  designations (~25 %, "HX-113"), two-part region names (~15 %, "Ember Veil", "Korveth's Reach") and —
  in archetype-varied space — rare archetype-flavored names (~5 %; pirate space sounds menacing, hubs
  busy). Names are deduped galaxy-wide.
- **Planets** carry designations — Roman numerals ("Tharion II"), exoplanet letters in catalog systems
  ("HX-113 b") — except **landmark worlds**, which get a coined proper name flavored by their planet
  type (ice sounds cold, lava harsh): ringed planets, the Lone Giant, Twin Worlds (one stem, two
  endings), the Hub capital, and the start planet (proper-named post-hoc by the server via
  `EnsureStartPlanetProperName`, mirroring the ring guarantee).
- **Moons** of designation planets are lettered ("Tharion II-a"); moons of landmark worlds get short
  coined names of their own.
- **Asteroid fields and wrecks** are single coined words ("Skarrak"); stations stay attributive
  ("<planet> Station") except a Hub's first station, which is a coined port ("Port Halvek"). No English
  kind words live inside generated names anymore — the client pairs names with localized kind labels.
- A blocklist guard rejects coined words containing EN/DE profanity substrings.

⚠ The legacy `MakeName` draws are still **burned in place** on the body rng: its three draws sit in
front of every planet-count/type draw, so removing them would regenerate every existing universe.
`GalaxyLayoutRegressionTests` pins the exact pre-rework layout for fixed seeds — it must never break.
The retroactive rename is safe because names were never persisted or used as keys.

---

## 3. The PlanetType: the master control sheet

The `PlanetType` key on a body points at a definition in `data/planets.json`
(schema: [`PlanetType.cs`](../../src/BlocksBeyondTheStars.Shared/Definitions/PlanetType.cs)). It is the
single source of truth for nearly everything about a world:

| Group | Fields | Drives |
|---|---|---|
| **Atmosphere** | `Atmosphere` (breathable/toxic/none), `OxygenExtractability`, `AtmosphereDensity`, `AtmosphereHeight`, `SpaceSky` | O₂ drain, haze/fog, whether water is possible, "in space" line |
| **Terrain** | `BaseHeight`, `Amplitude`, `TerrainScale`, `TerrainStyle`, `FloatingIslands`, `Cratered` | Shape & ruggedness |
| **Blocks** | `SurfaceBlock`, `SubSurfaceBlock`, `DeepBlock`, `SurfaceDepth`, `Ores`, `CaveThreshold` | Material layers, ore veins, caves |
| **Weather** | `DayLengthSeconds`, `StormChance`, `BaseTemperature`, `Weather`, `CloudColor`, `CloudDensity`, `Mist`, `MistColor` | Day length, storm bias, clouds, valley mist (§9 "Mist profile") |
| **Fluids** | `WaterAbundance`, `LavaAbundance` | Sea level & sea type |
| **Life** | `Biomes`, `FloraTheme`, `FloraDensity`, `TreeDensity`, `CreatureAbundance` | Which biomes/plants/creatures |
| **Selection** | `SpawnWeight`, `Selectable`, `Exotic`, `Void` | How often it appears as a random planet |

**Type selection** (`UniverseGenerator.PickPlanetType`) is a weighted random pick over all
`Selectable` types by `SpawnWeight`, with `Exotic` types scaled by the world's `ExoticWorlds`
frequency (Off → 0, Normal → ×1, Frequent → ×2.5).

### Size

Size is a `WorldSizeClass` derived from Kind + type
([`WorldConstants.cs`](../../src/BlocksBeyondTheStars.Shared/World/WorldConstants.cs)), which sets a
**circumference** band (hashed from the body id, rounded to 16-block chunks):

| Class | Circumference (blocks) |
|---|---|
| Asteroid | 800–1600 |
| Moon | 2500–4000 |
| Planet | 5000–12000 |

Where in the band a body lands depends on the save's terrain generation (§43): from generation 26 the
mixed hash of the body id **salted with the world seed** picks it (`CircumferenceFor(key, class, bias,
seed, generation)`), so the planets of a system differ and two worlds differ; an older save keeps the
classic `h·31+c` of the id alone, which gave every planet of a standard system the same size. The server
sizes every body through `GameServer.WorldCircumferenceOf` and sends the value with the star map
(`NetBody.Circumference`); the client's views read it through `BodySize.CircumferenceOf` instead of
recomputing it.

Circumference controls the east-west wrap distance, chunk count, the day/night terminator, gravity
band, and the live-creature cap (bigger world → more fauna). Worlds are a **torus** (both X and Z
wrap) so circumnavigation is seamless in every direction — see [WORLD_WRAP.md](WORLD_WRAP.md).

Gravity, sky hue, cloud tint and flora hue are each seeded **per world** (from `LocationId ^ Seed`
with per-feature salts — from generation 26 the sky, cloud, flora-base and "auto" water families and the gravity
from the mixed hash, §43) so two same-type worlds still look distinct — see
[`GameServerWeather.cs`](../../src/BlocksBeyondTheStars.GameServer/GameServerWeather.cs) and, for gravity,
[`BodyGravity.cs`](../../src/BlocksBeyondTheStars.Shared/World/BodyGravity.cs).

---

## 4. Terrain — how variety happens

Surface height is computed per column in
[`WorldGenerator.SurfaceHeight`](../../src/BlocksBeyondTheStars.WorldGeneration/WorldGenerator.cs).

**The base form** (#3977): a world's raw height, its sea level and fluid, and its biome pick are the three answers of
its *terrain base form*, chosen once per world — **rolled** (everything below), **cratered** (§4 e) or **map** (terrain
from a planet map, `terrainMap`, #3978). See [MAP_PLANETS.md](MAP_PLANETS.md). Landmark overlays, valleys, site grades
and the caches sit on top of whichever form the world has.

Variety stacks from five mechanisms; from generation 59 a sixth one, the **landscape character** (§76), decides how a
world composes them — how much of it is calm or wild, how large its regions are, and whether one biome dominates:

**a) Eight terrain archetypes** (`ArchetypeOffset`, explicit landform shapes since #576):

| Archetype | Shape |
|---|---|
| Flats | `h·A·0.18` |
| Rolling plains | `h·A·0.55` |
| Hills | `h·A·1.00` |
| Mountains | lightly ridged, `·A·1.9` |
| Canyons | strongly ridged, `·A·1.3` |
| Plateau decks (#576) | height quantised into terrace decks (`step = max(5, A·0.5)`) |
| Extreme peaks (#576) | sharpened ridged crests up to `·A·3.4` — the far tail of relief |
| Rift gorges (#576) | gentle swell gashed by deep ridged canyons (to `−A·3.0`) |

**b) Regional blend** (`BlendedArchetypeOffset`) — the heart of *within-world* variety. Each world
seed-picks **2–8** of the archetypes (from a rotated start index); a **broad field** (`TerrainScale × 6`,
3 octaves) selects a point in that subset per position and **smoothstep-blends the two nearest
archetypes' computed offsets** (offset-space, since decks/gorges cannot blend as parameters). So one
region reads flat, the next hilly, the next as terraced mesa country or a ridged mountain range.

**c) Per-world drama** (`DramaFor`) — a seeded **0.9–1.5×** multiplier on the whole relief, so the
same planet type rolls gentle on one world and jagged on the next. A **~6 % tail rolls 1.9–2.6×**
(#576): the rare outlier world whose relief reads genuinely extreme. A world with a landscape character (§76) takes its
calm and wild relief from the character instead.

**d) Landmark landforms** (#477/#577/#578) — sparse discrete features on a deterministic hotspot-cell
grid, at most **one per column** (precedence volcano > massif > table mountain > rift): volcano cones
with molten craters (on every non-cratered body since #1631 — a lava core — and lifted into **volcanic islands** where the centre lies under a sea), rare **massifs** (+120–220, ridged flanks, snow/ice summits), flat-topped
**table mountains** (radius 40–120, near-vertical walls) on dry rocky-reading worlds, and **rift
chasms** (50–130 deep, fjord-flooded below sea level). `SurfaceHeight` clamps everything at **Y 288** — a
generator safety cap, **not** an atmosphere guarantee: most planet types draw their atmosphere line
(`atmosphereHeight`, 100–280; only skylands 320 and the gas giant 420 sit higher) below it, so a massif summit can
rise into space. That is intended (#2276, "a summit at the edge of space"): instead of clamping peaks, the game makes
the float above the line readable (toast with the controls, a one-time VEGA hint, a ZERO-G badge) and survivable (the
suit sinks gently with no vertical input, and the way back below the line carries a fall grace until the first
landing — see `GameServer.UpdateAboveAtmosphere`).

Two read-only queries serve the client's world effects (`WorldGenerator.VolcanoCraters.cs`, see
[VFX.md](VFX.md) "Smoke, geyser vents and volcano craters"): `VolcanoCratersNear` (#3277) lists every crater within a
radius — centre in the asking point's frame, crater radius, rim height, lava-pool top — for the crater smoke, which the
client reads from its far-terrain generator; `VentsAreVolcanic` / `VentsVolcanicFor` (#3275) say whether the world's
geyser vents throw ash (lava or the volcanic tag, or a dry world whose vents come only from its volcanoes) or water.

**e) Overriding shapes** — `TerrainStyle` (mesa, **tablelands**, dunes, **badlands**, spires,
**karst**, flats… — the bold three are #579; generation-1 worlds roll 1–3 styles from a per-type
`terrainStyles` pool and lay them out as regions, with seven more styles — §12.1), `Cratered` (flat
regolith + impact craters for airless
bodies), and `FloatingIslands`. A cratered body skips (c) and (d) entirely and instead rolls a
**`CraterProfile`** from its own body seed (#518): crater density, basin width, depth (5–12 blocks),
rim height and how rolling the regolith between craters is — so one rock is a pounded ruin and the
next a near-smooth pebble. Landable asteroids and airless moons share this path.

Terrain noise is **torus-periodic FBM** (4 octaves); the cave and ore fields are single-octave torus
value noise whose thresholds are **quantile-calibrated per world** against the field's measured
distribution (#472) — so data thresholds keep their meaning and everything stays seamless across both
wrap seams. Carved cave cells below the per-world **lava table** (~64–128 deep) fill with molten rock
in **coherent molten regions only** (#580): a coarse pocket field leaves ~40 % of the deep caverns
open, so the deep kilometre stays explorable.

Below the surface: surface/sub-surface layers (`SurfaceDepth`, default 4) → deep block → per-world
mantle → an unmineable bedrock foundation at 256–2048 blocks down (with a 6-block lava/basalt band
above it so digging out the bottom is impossible). The server's vertical build band reaches
**Y −2100** (#580), so even the deepest foundation is reachable — "dig to the bedrock" works on every
world. Ore veins (3D noise × rarity × per-world richness) and caves (3D noise, if `CaveThreshold > 0`)
are carved into the crust; ore density ramps up to **+60 % over the first ~600 blocks down** (#580),
so the descent pays. Shallow starter veins (`minDepth ≤ 8`: iron/copper/silicate class) spend their
budget on **two field scales** (#1024): half on the coarse 9-block field (big "mother lode" strikes
worth prospecting for) and half on a fine 4.5-block sprinkle field (small veins that turn up
regularly while digging) — one smooth coarse field alone concentrated a vein's whole budget into few
giant deposits, making *which* ore a player found a lottery. Deep rarities stay single-field: a rare
strike should be a find.

---

## 5. Biomes — distribution

Two steps, both in [`WorldGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/WorldGenerator.cs)
(`ResolveBiomes`, `BiomeIndex`):

1. **How many** — a planet type lists a *pool* of biomes; each world activates a seed-derived
   **2..pool** of them. A single-biome type yields exactly one.
2. **Where** — a **low-frequency noise field** (`FbmTorus`, scale **360**, 3 octaves, seed `^ 0x0B10E`) blended with
   the column's normalised **altitude** (#476: 60 % field, 40 % altitude between the world's 2nd and 98th height
   percentile) maps each column to a biome index — so a planet's biome list reads bottom-to-top, entry 0 in the lowlands,
   the last on the peaks. Hot zones (Titas) and the sand sea are region fields cut at a measured quantile on top. From
   generation 59 the scale, the altitude share and each biome's share of the world are rolled per world (§76); before that
   the field is cut into equal parts, and the largest biome of a world covers about 50–67 % of it.

> A **map world** (#3978, [MAP_PLANETS.md](MAP_PLANETS.md)) skips both steps: it keeps its whole biome list in order and
> takes each column's biome from the map's class.
>
> **No climate model.** There is no moisture field and no latitude (the torus has no poles): the biome list is a band
> sequence of one field plus altitude, so entry *i* only borders *i − 1* and *i + 1*. The large scale (360, ~7.5× the
> default `TerrainScale` of 48) makes each biome a big contiguous region so per-biome systems (weather) cover a
> meaningful area. From generation 40 (§55) the altitude share reads the **natural** height: river valleys and site
> grades never move a biome border.

Each resolved biome carries its own surface/sub-surface blocks, a **flora theme**, and flora/tree
density multipliers (a multiplier of 0 ⇒ a treeless biome). There are **11 flora themes** (temperate,
tropical, savanna, desert, swamp, tundra, alpine, fungal, alien, crystal, ashen), each defining
preferred climate tags, density multipliers and which tree archetypes it allows.

---

## 6. Flora & trees

Derived per **body** (#478: the roster seed is the world seed salted with the location id, so two
worlds of the same planet type grow different species) by
[`FloraGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/FloraGenerator.cs) and
[`TreeGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/TreeGenerator.cs):

- **Catalogue:** the fixed flora archetypes (`FloraCatalog.All`, 68 entries since generation 29: the wild species of
  every wave, the four tree fruit shapes, the Fifi berries, the lantern fruit and the three crops at the tail; since then
  the pumpkin, the marigold and Soaniri's five authored singing plants, §51 — 75). A later
  wave is appended before the crops with a `MinGeneration`, so every older species keeps its roster id and an older
  world never gains the newcomers (§45, §46). From generation 29 the world's glow level decides how many glowing
  species the surface grows (§46). The order is persisted identity — a species' index is its roster id (`"fl" + i`),
  the index of its RNG stream and the form bits a bred plant stores in a save — so `FloraCatalogOrderTests` pins it
  exactly: a new wave adds its keys to `ExpectedOrder` (before the three crops) in the same change. Lookups by key
  (`FloraCatalog.Find` and the `Is…` helpers) read one index built once from the table (#2893).
- **World roster:** each archetype is activated with `ActivationChance(preferred, tags)` — **85 %** when
  its climate tags match the world's preferred tags, **40 %** otherwise. Up to generation 3 the preferred
  tags are the planet theme's alone; from **generation 4** (#1715, `BiomeThemeRosterGeneration`) they are
  the union of the planet theme and every biome theme in the type's pool, so a `varied` world's swamp and
  desert biomes draw from a pool their own themes shaped (the planet-only roll thinned it to 40 % and
  `PickWeight` could not add back what was never activated). Each active species gets a procedurally
  coined **name** and is **toxic with 30 % probability**. `EnsureCoverage` then force-activates a
  minimum so no used surface and no sea ever goes bare. The roster seed is
  `WorldGenerator.RosterSeedFor(seed, locationId)` — one function shared by worldgen and the server's
  scan lookups (#1722).
- **Per biome:** `FloraForSurface` only draws from active species whose host surface matches the
  biome's surface block, weighted by theme (preferred species count 4:1). In practice **a handful of
  species per biome** (typically ~3–7 land plants on that biome's ground block) plus aquatic species
  in water. Which species stands where is chosen by a low-frequency patch field (scale 18), so plants
  cluster in coherent patches rather than per-cell salt. From **generation 28** (#2833, §45) 40 % of the columns pick
  per column instead, so several species stand side by side inside a patch.
- **Density:** `baseDensity × biome.FloraMul × theme.DensityMul × VegetationRichness` (0.45–2.2,
  coupled to the same forest mask the trees use), capped at 0.95 so some bare ground always remains.

**Trees:** exactly **one tree species per world** (its own name + toxicity), growing in up to **5 form
archetypes** (Broadleaf / Conifer / Palm / Jungle / Dead) — whichever the biome theme allows. Trees
cluster via a forest mask (`TerrainScale × 2`): dense grove >0.62 → 9× local density, fringe 2×, open
land 0.15×; from **generation 62** the fringe and the open land gather theirs in groups and the groves have clearings (§81).
Fungal/crystal themes grow no trees (giant mushrooms instead).

All plant life on a world is re-tinted to one seeded **flora base hue** (green-dominant, with rarer
brown/pink/violet/amber exotics).

---

## 7. Fauna

Derived per **body** (#478, same location-id salt as flora) by
[`CreatureGenerator.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/CreatureGenerator.cs) (the roster passes;
the species roll is `CreatureGenerator.Species.cs`, the body plans `.BodyPlans.cs`, the giants `.Giants.cs`, the
Schuppenhund `.Hound.cs`); spawned live by `GameServerCreatures.cs` and its `GameServerCreature*.cs` partials.

- **Species per world** from `CreatureAbundance`: `none` → 0, `few` → **5**, `many` → **9** (airless
  bodies → 0). The first 3 / 6 indices keep their exact pre-#640 rolls (each species draws its own
  sub-seed), so worlds created before the bump keep their known species and simply gain new ones.
- **Diversity guarantee (#640):** after the rolls, only the *appended* slots may be re-drawn into
  missing niches — priority ground (Land) → flier (Air) → aquatic (Water/Amphibian, water worlds
  only) — so no living world is all-cave or all-sea.
- **No fixed catalogue** — each species is *composed* from traits: a **habitat** (Land/Water/Lava/
  Air/Cave/Amphibian), weighted by what the planet allows (water needs `WaterAbundance > 0.15` or a
  wet biome; lava only on lava/basalt worlds; cave only if `CaveThreshold > 0`); an **activity cycle**
  (diurnal 40 / nocturnal 30 / crepuscular 20 / cathemeral 10); a **temperament** biased
  non-hostile (passive 42 / skittish 30 / territorial 16 / aggressive 9 / pack-hunter 3 — only the
  last two are hostile). Stats (size 0.6–2.2, HP, speed, damage), morphology (legs, eyes, horns,
  tentacles, bioluminescence…), locomotion style and drops are all rolled from the species seed.
- **Body plans (#637/#638):** drawn *after* every legacy roll (the same discipline as the locomotion
  style, so pre-plan worlds keep their species identity), a species may swap its architecture:
  **Medusa** (25 % of Air/Water species) — translucent pulsing bell, 6–10 rim tentacles, drifting,
  usually glowing, never hostile, per-species hover altitude 3–12; **Titan** (18 % of Land species) —
  size 3.5–6, pillar legs, neck (≥2 segments reads giraffe) or trunk, horns worn as tusks, HP ×3.5,
  drops 3–6, dangerous when provoked but never a pack-hunter; **Arachnid** (#2009, generation 10 —
  1 in 12 standard Land species, rolled LAST in `MakeSpecies` so older rosters are untouched) — size
  3.0–3.6 (about the speeder hull) on eight legs in four rows, cephalothorax + abdomen, a head that is a
  box (50 %) or one of four apex-up pyramids (`CreatureHeadShape`: Pyramid / Spire / Frustum / Ziggurat),
  2/4/6/8 eyes, fangs on most, a hide from chitin / plated / spined / banded / shaggy / mottled, HP ×2.5,
  speed 2–4, the gait re-rolled for the body, solitary unless a pack hunter; temperament, activity and
  colours stay the normal roll, and a hunting or territorial one **lies in wait** (`ArachnidRules.Lurks`).
  Everything else stays **Standard**.
- **Fins:** legless water and amphibian bodies almost always carry pectoral, caudal and dorsal fins
  (a legged water species sometimes does; a medusa never). Like the voice seed, this is **derived
  rather than drawn** — `CreatureMotion.FinsFor` folds the species' own seed, so it consumes no RNG
  and existing worlds keep their species bit-for-bit. Because the derivation reads only persisted
  fields, a companion snapshot saved before fins existed is lifted on load. See
  [CREATURE_RIG.md](CREATURE_RIG.md).
- **Social species (#639):** each species rolls a `SocialGroupSize` (1 = solitary): titan herds 2–4,
  schooling water species 3–5, some flocks of fliers 2–4, occasional grazer pairs/trios. The spawner
  places the whole group together (4–12 blocks apart, each member habitat-gated and cap-counted), and
  roaming members drift gently toward nearby kin so groups stay loosely together.
- **Big herds + the begging trait (#2018, generation 12):** two draws appended AFTER the arachnid draw
  (`CreatureGenerator.ApplyBigHerds`) and only on a generation-12 world, so older rosters stay bit for bit.
  Peaceful standard-plan Land species only: a **passive** one begs with **30 %** (`CreatureSpecies.BegsForFood`)
  and then always lives in a herd of **8–12**; the other passive ones and the skittish ones roll a herd of
  **6–9** with **20 %**. A rolled skittish species never begs: the generator sets the flag on passive species
  only (`HerdRules.BegsForFood` = flag ∧ Land ∧ (Passive ∨ Skittish) ∧ not a giant — the skittish branch is for
  authored shy beggars such as the dog and the cat, #3973). Because a "few" world holds about a dozen animals in total, a herd is **cheap for the population
  model**: members of a species with a group ≥ 6 count **one per three** toward the world cap and the species
  share (`HerdRules.WeightedCount`, read by the spawner AND the crowding prune — the two must agree or the prune
  sheds the herd the spawner just placed); the hard cap of 64 stays a real body count; a big-herd species
  spawns again only once none of its wild members is alive (one herd at a time). The spawner clamps a group
  at 12 (was 5) and tries a second spot per member. Every constant lives in `HerdRules`; the behaviour itself
  is `GameServerFoodBegging.cs` (a beggar within 10 blocks of a player holding food — a consumable that restores
  hunger and does not poison — seeks a point that travels around the player on one of two rings, hops on a
  beat, leaves when the food is stowed or after 25 s, and rushes / squabbles over / eats a piece thrown with the
  Feed action). Authored species may set `begsForFood` in `data/creatures.json`.
- **Per biome:** on multi-biome worlds each species gets a **biome affinity** (`rng.Next(biomeCount)`,
  or −1 = anywhere) — an index into the planet **type's** biome pool (`planet.Biomes`); an authored species takes the
  first pool entry whose surface it names. Spawning prefers biome natives, then falls back to any species — roughly
  **one-plus native species per biome** plus the biome-agnostic ones. The native pass asks in the same numbering
  (#3575): `BiomePoolIndexAt` translates the world's own biome at the spot (a world takes 2 … pool of the pool and
  shuffles them) back to its pool index, and `CreatureBehaviour.NativeHere` takes a species there when it is agnostic,
  native to that biome, or native to a biome this world does not carry (`PoolBiomesOnWorld` — it then belongs nowhere in
  particular). Before #3575 the spawner compared the affinity with the world's own index: on a measured 300 bodies per
  type only 30 % of the species were native in their own biome, 55 % in another and 15 % nowhere. A biome with fewer than
  **two** eligible species skips the native pass outright (`CreatureBehaviour.BiomePassStarved`, #1325) —
  otherwise every spawn in that region was its single native, and a base there drowned in one species.
  **Climate zones (#3973):** a record may name `floraThemes` (temperate, tropical, savanna, desert, tundra, alpine, … — the
  flora theme of a biome, its own or else the type's) beside `biomeSurfaces`; `CreatureBiomes` is the one rule: a record that
  names zones is native to the first pool biome of the zone it lists FIRST (#4017 — the rabbit's `["temperate", "tundra"]`
  makes it a native of Earth's temperate meadows; before, the affinity was the first pool biome the record named at all,
  which on Earth was the tundra of biome 0, so in temperate Europe the natives-first pass always picked one of the five other
  natives and rabbits were all but missing); when the type has no biome of that zone the next listed zone decides, and
  without any the first pool biome whose surface the record names (a surface-only record — Leni — keeps exactly the old
  affinity; `EarthFaunaZonesTests` compares every record × every type and only the Earth rabbit moves). A `biomeExclusive`
  species spawns only on its surface or in a biome of its zones (`OnOwnGround`; the spawner looks up the zone at the spot
  through `BiomePoolIndexAt`). An unknown zone is a load error.
  Natives are tinted ~45 % toward their biome's anchor hue, so region A's fauna reads green-ish and
  region B's violet-ish on the same world. A type with a `faunaPalette` (#3448, Soaniri) overrides both rolled
  colours afterwards with its own entries (§51).
- **Fixed species of a home world (#3973, the animals of Earth):** an authored record may name the planet types it lives on
  (`homes`) instead of being listed in each type's `authoredCreatures`. `GameContent.AuthoredCreaturesFor` — the list every
  roster caller passes to `GenerateRoster` — is the type's own list, then every record whose `homes` names the type, in the
  order of `data/creatures.json`; the roster appends them like any authored species (its own key-salted sub-seed), so no
  rolled species moves and no other type's roster changes. A home naming a type the content does not have is a load warning
  (`WarnAuthoredCreatureHomes`), not an error. Such a species carries a localized name (`nameKey` → `creature.<key>.name`,
  `CreatureNames`; its `Name` is the English text as the language-neutral fallback), its own recorded voice and fixed coats
  ([CREATURE_RIG.md](CREATURE_RIG.md) "The animals of Earth"). The twelve animals of `sol_earth`: dog, cat, rabbit, cow,
  sheep, monkey, elephant (#3973); chicken (a ground bird, temperate), parrot (tropical), eagle (alpine) (#3974); dolphin and
  whale (#3975) — the sea animals name no climate zone and live in any sea, kept apart by their water depth band, and only in
  the sea (`seaOnly`, #4017, below). Every land animal of Earth is `biomeExclusive`: the cat keeps to the temperate zone and
  the savanna (#4017 — before, the second spawn pass filled it into the Sahara, the rain forests and the tundra). Cows,
  sheep and chickens live wild as well as in the pens on purpose. `EarthFaunaSpawnTests` stands a player on the real
  `sol_earth` at eight places (temperate France, the Kenyan savanna, the Amazon, the Himalaya, the Siberian tundra, the
  Sahara, the mid-Atlantic, the Caribbean) and checks every animal it meets against its zones and its sea.
- **Earth species elsewhere (#3976, generation 49, §64):** a record may say that people keep it (`pet: true` — the dog, the
  cat; `pen: "<item>"` — the cow `milk`, the sheep `wool`, the chicken `egg`) and that it lives wild away from home
  (`wildElsewhere: <chance>` — the dog and the cat, 0.15). A stray joins the roster of a habitable world that is not one of
  its homes by the world's own salted roll, last of all (`StrayAnimals`, the `strays` argument of `GenerateRoster`, which
  every roster caller passes as `GameContent.StrayAnimalRecords`); the kept species come in beside the roster
  (`KeptAnimals`). All three fields are record-only (`AuthoredSpeciesMapping.RecordOnly`).
- **The school club animals (#4122, generation 50, §65):** five more stray records — the Fünfbeinpferd, the Glitzerpferd,
  the Hai-Schwein, the Kuh-Alien and the Verrücktes Huhn — with `minGeneration` 50 (which `StrayAnimals` and `KeptAnimals`
  now honour) and `worldLooks` (their own colours on every world); never on a type with a designed roster.

**Live spawning:** a dynamic world cap (scaled by circumference × abundance × √players; a lush big
world reaches ~25–45, backstopped by a safety ceiling of 64 — #470; the tick's fill gate and cadence read
the clamped value too, #1717, or a world modelling above 64 spun in the fast fill forever), ring placement 18–45 blocks out
(two rotors: the ring slot advances on every attempt, the species on success; the player who gets the next
spawn rotates on the wild count, #1720), habitat gates (water animals only in
water columns — the water and lava probes read **real blocks first** and the generator only for unloaded
columns, so a pool the player built hosts a school and a drained pond does not, and every herd member
runs the same probe from its own spot, #1718; **water depth band**, #3975: a water species may name `minWaterDepth` /
`maxWaterDepth` — `WaterDepthBand` seats it only in a column whose depth lies in the band (the whale in water at least 12
deep, the leviathan's deep sea; the dolphin in the coastal 3–16), and a swimmer with a lower bound never steps into shallower
water than that bound while the step gets shallower (equal or deeper water stays open, so it is never trapped); without a band
the classic `MinSwimDepth` rule holds exactly; **sea animals**, #4017: a water species may say `seaOnly` (the dolphin, the
whale — species `SeaOnly`, server-only) and is then seated only in a column the world's sea covers
(`WorldGenerator.IsSeaColumn`: water sea, ground below the sea level — the generator's own line between the sea and the water
above it, since a pond, a lake or a river always lies on ground above the sea level; on a map world that is the map's ocean),
never in an upland pond, a lake or a river — three dolphins swam in a lake in Hesse before; a depression of a map below
0 m that the generator fills with sea water counts as sea; cave animals only in caves — the cave-floor and shoreline
probes never load a chunk, #1719; titans additionally need a 3×3 level-ground clearance),
despawn beyond 70 blocks (titans and arachnids 110 — a landmark animal must not evaporate mid-approach). **No
monoculture (#1325):** each species may hold at most a **share** of the live cap — 40 %, never below 3,
never below cap ÷ roster size — a herd counts its members against it and spawns partially (as against
the world cap), and a species OVER its share (the cap shrank, an older save) sheds its farthest members
that are out of sight of every player (> 40 blocks) until it is back at the share. Every placement —
the ring leader and each herd member — runs the one reject list `SpawnSpotClear`: habitat, the parked-ship
volume (**body-aware** for large species: the hull margin grows by `Size × 0.5`, #1320), body cells (#855),
titan flatness, the large-body volume (#750), a founded base's **sealed rooms** (`InSealedBaseRoom`,
the cached air fill — #1314: nothing spawns inside a room the player has made airtight) and its **walled
areas** (`InWalledBaseArea`, `GameServerBaseWalls.cs` — #1315): an outside-in flood from the boundary of
the base's reach box (at least 97×97, grown with the build up to 385×385, #1862) at the candidate's feet level
through passable cells; whatever it never reaches is fenced in, roof or no roof. Cached per (base, level) and
**time-sliced** (#3209, `GameServerBaseWallsJobs.cs`): the query that starts a fill works the whole fill of the smallest
box at once (so an ordinary base answers on the spot), `TickBaseWallFills` moves the rest of a big one within 2 ms per
tick (at least 4096 cells), and until it is done the level answers from its last finished fill — a level that never
finished one reads open, and so does every cell outside the last finished fill's box (a box that grew is open in its
new strip until the refill is done). The budget is the full 8 cells per column up to the cap (≈1.19M cells at 385×385; the old
600k cap starved boxes past reach ~136); running fills share a 16 MB scratch cap, finished levels a 32 MB cache cap.
Fail-open on unloaded columns, shut doors and closed energy fence gates count as walls; fliers and cave dwellers stay
ungated — except that a flier neither spawns nor stays over a closed yard of a base that uses energy fences (#3148,
`InFencedBaseYard` in `GameServerFences.cs`: the fence guards the air above it), hostile machines are out of scope. Independent of that fill, no land animal (nor an amphibian ashore) spawns **on a block a player
placed** (#2521, `OnPlayerBuiltFloor`: the cell under the feet — plus the feet cell when a slab fills it — has an
`owner_id <> 0` edit; one indexed lookup, the one `PlayerBuiltPocket` uses). Only solid, non-fluid, non-flora,
non-prop cells are asked about, and a body standing in fluid is on no floor: a cell's owner **sticks** (the upsert
keeps the last player editor when the server rewrites the cell), so water that flowed back into a dug channel or a
plant that regrew still carries a player's name. And because the enclosure is only asked at spawn time,
a throttled sweep (`GameServerBaseIntruders.cs`, every 3 s per world) despawns a wild **land** animal standing on
player floor, in a sealed room or in a walled area (an amphibian only on player floor; water, lava, air and cave life
never — a fish in a deep moat reads as walled in) — never a pet, a clone, a giant, the shapeshifter, or an animal that is
provoked, hunting, begging/called, held in stasis or the target of anyone's taming session — but only while no player is looking at it: within the
player's streaming radius, inside a ±70° cone around the yaw and with a sightline that only real walls block
(glass, shaped forms, props and fluids see through); closer than 3 blocks always counts as seen.
**Towns are not pastures (#3453, `GameServerCreatureTownRules.cs`).** The *town zone* is every intact settlement's box
and every lodge's footprint, grown by `TownWildMargin` = 4 blocks on each side and reaching from 4 under the foundation
row to 4 over the box top (the 48-block plinth under a town is not part of it); ruins and the intercity line stay wild.
`SpawnSpotClear` rejects a land animal, an amphibian ashore and a cave dweller in the zone — before, the land spawn's
"highest solid block" put whole herds on the roofs — while a flier may spawn over the town but not under one of its
roofs (the air above it up to the box top must be open). `StepBlocked` treats a wild ground animal's step into the zone,
or one column deeper into it, as a wall, so it steers round and turns away at the edge like at a cliff (#651); depth
counts whole columns to the zone's nearest side, so an animal already inside may always step out or along and is never
trapped. Hostiles stop at the edge too — a town is safe ground, the margin keeps a lunge off the lanes. The intruder
sweep removes a wild ground animal that has stayed in the zone for `TownStayGraceSeconds` (30 s,
`CombatEntity.InTownSince`) while nobody looks. Exempt: companions (a player's pet, a tamer's pet — the only animal a
settlement keeps — the robot, Rudolpho, the story Soundi), giants, clones, the Sreekmakra, the Sounders' fauna, an
animal begging, called or trotting off after a meal, and the target of a taming session. A world without settlements or
lodges leaves every check at its first line. Only
**awake, hostile** creatures deal damage — sleepers never attack — and the day/night cycle gates
which species are awake. Bite + aggro ranges grow gently with species size past 2 (bite capped at
the player's own 6-block attack reach).

**Spawning on loaded ground (#2960, `GameServerFaunaSeed.cs`).** Every rule of `SpawnSpotClear` reads real blocks, and
an unloaded chunk reads as air. Two things keep the spawner from judging air it has not loaded:

- **The spawner loads the ground it judges.** Before probing, every placement (the ring leader and each herd member)
  loads the chunks of its column's surface band (`LoadSpawnGround`). That is one chunk, two at a chunk border. During
  play they are already loaded. Cave spots keep their own probe, which does not load chunks (#1719).
- **The first batch after a join or a landing waits.** It used to run inline in the join and landing handlers, before
  the first streaming pass. Now those handlers only mark it as due (`QueueFaunaSeed`). The creature tick places it once
  the surface chunks of every spawn-ring slot are loaded, or after 6 s at the latest (`TickFaunaSeeds`). This runs
  before the tick's early return for "everybody is aboard", so a player still in the cockpit arrives to a living world.
  By then the walls of a yard have usually streamed in too, so the walled-yard fill sees them.

Before #2960, this first batch put land animals on a paved spaceport after every load. The floor rule saw no floor, and
the feet fell back to the generator surface, which is exactly the top of the paving. During play the ring was loaded,
so nothing came back.

**Motion classes (#1331–#1334):** every species moves in one of five mechanical classes,
**derived from the traits it already has** (`CreatureMotion.ClassOf` — no generator roll, so
pre-existing worlds keep their species bit-for-bit): **Swimmer** (water species), **Flier** (winged
air species), **Hoverer** (air medusae, gas sacs, drifters — and the odd floating land grazer),
**Crawler** (legless, slitherers, and anything with ≥ 6 legs), **Walker** (everything else with
legs). Amphibians are Swimmers while their feet are in water and Walkers/Crawlers ashore (one cell
of hysteresis). Habitat still decides WHERE a species lives and spawns; the class decides HOW its
Y is resolved each tick (`GameServer.ResolveVertical`, state in `CombatEntity.Vert`):

- **Walkers and crawlers run under gravity** — `20 × GravityFactor`, the player's constant — via the
  pure `VerticalMotion` state machine (Shared). A dug-away floor or a step down is a real fall. A
  **walker jumps** a one-block ledge exactly like the player (`√(2gh)`, h = 1.25 blocks, higher on
  light worlds), launching *before* it steps over so the body never clips the lip; a **crawler
  hauls itself up** in place at 2.5 blocks/s and never leaves the ground; **giants** (titan plan or
  Size ≥ 2) step one block and never jump either. Two blocks is a wall for all of them; drops of up
  to 3 (walkers) / 2 (crawlers) / 1 (giants) are taken. Hopper-style walkers hop for real on their
  vertical-life beat (the controller's stride pulse rides the same wave, #654); a startled **ground
  bird** (winged land walker) bounds in long flat arcs under 0.4 g. An airborne creature that never
  finds ground is snapped to its probe after 2 s — the never-stuck guarantee.
- **Fliers** cruise at their hover band over the **real** ground (a player roof counts), swooping on
  their wave; when the controller pauses or sleep begins and there is something standable within
  reach (canopy tops count, canopy interiors do not) they **land and perch** — and sleep on the
  ground — then take off again when the pause ends, on any hunt/flee intent (a skittish bird flushes
  when the player nears), or when hurt. A perched bird whose branch is removed falls and re-launches.
- **Hoverers** never land and never sink: the buoyant band eases at 2 blocks/s (a gas sac visibly lags
  the terrain), asleep they simply hold altitude.
- **Air fliers and hoverers over water (#1697, #2552)** measure their band from what they would come down
  onto (`RestSurfaceYAt`): over a pond that is the water's surface, never its bed — also when the reference
  cell under the band lies among the plants on the floor (a kelp bed is under water, not ground), in the sand
  of the floor or in the rock under it, as long as that water is **open to the sky** (nothing solid right on
  its top and no rock between it and the column's natural surface — a flooded cave keeps the cave rules of
  #1711/#1854). `AirRestSurfaceYAt` adds the body's own cell: an air animal whose body is in a pond's water or
  floor rides up over the surface even when its reference cell lies in a cave below, where the probe would
  otherwise hold its depth. Air spawns (leader and herd) are placed at that band (`AirSpawnY`), no longer at
  the generator surface + 4, which over a pond was inside the water.
- **Swimmers** porpoise their local water column as before. A body plan whose whole body stays under water
  (`BodyPlanProfile.Submerged`, the whale #3975 — drawn from its position up) ends its band its body height under the surface
  (`WaterColumnY`'s clearance), so a twenty-block whale does not ride out of the sea; every other swimmer's band is unchanged.

The wire carries the class and vertical state as additive `NetCreature` fields (`Motion`,
`Airborne`, `Perched`, `VertVel`); since #2664/#2665 the client draws the arcs from interpolated snapshots
(7.5 Hz near the player, with the server's velocity as the curve tangent — [ENTITY_MOTION.md](ENTITY_MOTION.md))
and animates per class (wings beat only in the air, perched wings fold, legs tuck mid-jump, a
landing squash, crawler undulation). The scan readout lists the class as a species trait.

**Terrain-aware roaming (#648, extended by #650–#654):** creatures have no colliders, so movement
is gated per step (`CreatureBehaviour.TerrainStepBlocked`, keyed on the motion class since #1331,
the same discard mechanic as the ship hull and energy fences): ground movers take the rises/drops
above and never enter water deeper than 1 cell (amphibians excepted); water species never step out
of their water body; fliers and hoverers are unaffected. A plant standing in water — kelp, seagrass,
coral, anything `flora_*` with water above it or above the rest of its stalk — counts as water for the
depth (`IsWaterOrSubmergedPlant`, #2553): a cell holds one block, so a stalk deletes the water in its cell
and a planted pond floor used to read as dry ground. (Bodies keep this rule of their own: the bed rule of the shared
`WetCell`, #4707, decides only breathing, swimming and the drawn water.) The same predicate feeds the floor probes, so a fish
swims in among the plants, and a land spawn with water on its feet is refused (`HabitatSuitable`). Where that run
of water and plants ends at a chunk that is not streamed in — a coral in the top cell of its chunk, the sea above it not
loaded yet — the cell above reads as air; the generator's water surface answers for the part the real blocks cannot
(`WaterDepthAtFeet`, #4224: the spawner used to put elephants on the bed of Earth's Caribbean). Ground heights come from **real blocks**
(#650 — a nearest-standable-cell probe via `GetBlockIfLoaded`, generator fallback for unloaded
columns; a cave dweller with no cell near its depth holds that depth), so fauna honours player
walls, dug pits and built floors; a creature's OWN column probe is species-aware (#1320): a large land
body needs its whole collision height of headroom (a two-cell hollow under a floor is not "standable"
for a titan) and looks ±24 cells for real ground before trusting the noise surface (the ±6 window fell
back to the pre-excavation height and floated animals over fresh pits). A streamed-in column that holds no
support anywhere in those 24 cells is an **open drop** (#2846): the probe answers the window's far end, so the body
falls and probes on next tick, and a step towards it reads as a cliff edge — a pit dug deeper than the window used
to hand back the noise surface, and a sleeping animal floated where the island it slept on had been (capped 192
cells under the noise surface; unloaded columns keep the fallback). A perched flier whose ground went that way takes
wing. **Sleepers** rest in place but
re-validate their body every tick (#1320 — a wall or floor built through a sleeping herd used to leave
the bodies embedded until dawn): an embedded sleeper is roused and stepped aside to the nearest clear
spot within 6 blocks (same level first), or despawns when boxed in on every side. A blocked step first
**probes alternative headings** (±35°/±70°/±110°, #651; a detour never starts a climb) and only
re-rolls when boxed in — contour/wall following with the never-stuck property intact. Social species
run the full boids trio (#639/#651): cohesion, separation, and heading alignment for schoolers.
**Personal space between all animals** (#2753): every ground-bound wild animal (walkers, crawlers, land
hoverers — not fliers, air hoverers, swimmers, companions or giants) keeps 0.8 × the two bodies' footprint
radii (`CreatureFootprint.Radius`, measured from what `CreatureBuilder` draws per body plan, times the
individual's size factor) from every other one, of any species. Awake animals are nudged on their step before
the barrier checks (standing ones too, and an awake animal next to a sleeper takes the whole push; a roamer
whose step the nudge cancels re-rolls its heading); overlapping sleepers shuffle apart at 0.4 blocks/s without
waking — only the later one in the list yields; the spawner refuses a spot inside another animal's footprint
(full radii), and a herd's member rings (golden-angle bearings at 4/6.5/9/11.5 blocks from the leader) grow with
a big body until the innermost ring in use clears that spacing (`HerdRingScale`), so a titan herd still spawns whole.
Herd and begging-ring separation use the same footprint (never below 1.5 blocks).
Hurting a creature (or a skittish bolt) **startles** same-species kin within 12 blocks for 4 s (#653): non-retaliators flee the nearest player, retaliators charge, and fleeing prey jinks off
the straight escape ray.

---

## 8. Water, rivers & seas

Three cooperating systems (full detail in [FLUID_ROUTING.md](FLUID_ROUTING.md)):

**a) Sea level & fluid type** (`ResolveSeaFluid`): a world with an atmosphere (and `WaterAbundance ≠ 0`)
gets a **water sea**; a dry **volcanic** (basalt) or **airless** world gets a **lava sea**; otherwise
it is dry. The level sits *below* `BaseHeight` so only genuine low ground floods —
`level = BaseHeight + (abundance − 0.95)·Amplitude` for water — and higher abundance raises it.

**b) Upland ponds:** an FBM mask plus a slope gate (only on ground with slope ≤ 4) carves shallow
0–5-block pools above sea level, filled flush to the surface so they sit level, not as exposed bowls.

**c) Rivers — routed downhill, not noise bands:**
- [`RiverNetwork.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/RiverNetwork.cs) solves drainage on
  a coarse 8-block grid: a **Priority-Flood** depression fill from the ocean builds a drainage tree
  plus fill-and-spill lakes; deterministic upland **sources** (count ∝ abundance × area) each walk
  downhill accumulating flow; a cell becomes a **channel** at flow ≥ 2 (water) / ≥ 1 (lava); a drop
  of > 4 blocks flags a **waterfall**.
- [`RiverField.cs`](../../src/BlocksBeyondTheStars.WorldGeneration/RiverField.cs) rasterises those
  channels to block resolution: width grows with flow (headwater brooks 1 wide, trunks up to 7 water /
  9 lava), estuaries flare toward the sea, waterfalls get explicit fall columns.

Per column the precedence is **pond > river > sea**. On lava worlds the *same* machinery routes lava
(sparser, wider, shallower), tagged for shader animation. Submerged columns also grow aquatic flora
(kelp/seagrass/coral on the bed, lily pads on the surface).

**Live flow (`GameServerFluids.cs`):** a server-authoritative cellular automaton stepping every 0.125 s
(`FluidInterval`, ~8 Hz since #2449 — a seven-cell spread takes about a second) with a per-step budget — cells
flow down, else spread sideways with a decaying level; sources are untracked and bottomless (since #2515 only
*endless* water is a source — see the water model below), flowing cells persist their level (#657). **Lava moves on every fourth step only** (`LavaStepEvery`; #1316 — one cell per
0.5 s, a readability decision: fast lava kills before you can react); the water↔lava quench (#1284) fires on
wake and never waits for the cadence. A placed source wakes its six neighbours (#2448), so water dropped into
a resting pond makes it grow. Every fluid structure — levels, falling flags, the woken and parked sets, the
persisted rows — is keyed by the **canonical** cell (`FluidCell`, #2447): the automaton walks neighbours as
`pos ± 1`, and without that, one cell at the X seam had two spellings, a flowing cell read under the wrong one
passed for a source, and water placed on both sides of x = 0 (where every first spawn lies) flooded without end.
Fire (`GameServerFire.cs`) keys its burn timers, hop counts, woken set and `fire_cell` rows the same way (`FireCell`,
#2747) — a flame spreading across the seam no longer outlives a stamp-out under the canonical spelling, nor burns under
two keys once re-lit; a row saved under a raw spelling moves to the canonical cell at load, in one transaction (a cell
with a row under each spelling keeps the shorter burn and the higher hop count).

**The water model (#2515, [ADR 0017](adr/0017-water-classes-finite-still-water-and-bounded-falls.md)).** Two rules bound
every flow and give water a sea level:

- **A fall keeps its level** (water and lava): a falling cell carries the level of the cell above it instead of refilling
  to full, so no flow travels more than about seven cells from the source that feeds it — however many steps, shafts and
  cave floors lie below. Before, every step down re-armed a fresh spread and one wake at a sea–cave contact flooded
  15 000–31 000 cells.
- **Only endless water is a source.** `WorldGenerator.WaterKindAt` names what the generator put into a cell: everything
  at or below the sea level (`BelowSeaLevel` — the sea and the ground water under it), a routed river reach, a river
  waterfall column, a waterfall band, an underground river reach, or `Still` water. Endless are all but `Still`, plus the
  cells a player placed (marked in the `fluid_source` table; a one-time migration marked the water players placed before
  the marks existed) and lava. Generated falls are **confined**: they fall but never spread, and water poured from one
  into a dug-out foot stays confined like a `water_spout` column.
- **Still water above the sea level is finite** (`GameServerFluidSettle.cs`). It never spreads as a flow and feeds none.
  A woken body with an open side **settles**: layer by layer from the top, its cells move into the lowest air reachable
  through cells no higher than the layer (communicating vessels, a sill holds), and a layer that reaches the open surface
  of lower endless water, more than 8 blocks of runoff past the body, or more room than 4 096 explored cells seeps away.
  The plan moves one cell per step and opening (24 at most) — a breached pond drains slowly and visibly, its outlet
  pours a short stream into the gap, and the plan is renewed every second, so plugging the gap stops the drain. A body
  over 2 048 cells is a reservoir (endless, still bounded by the fall rule), and so is any body that meets a reservoir
  cell. Only open cells count toward the exploration cap. At most two plans run per fluid step, a body found at rest is
  planned at most about once a second (its wakes are deferred, not dropped), a cell that met a running settle is retried
  when it ends, and a settle never touches a chunk that is not resident. Planning a body at the cap costs 8–14 ms warm
  (the first plan of a session more: JIT, and any terrain the reach has to generate); a pond of a few hundred cells well
  under 3 ms. Placed-source marks load on first use, so a station (void) world has them too.
- **Saves heal.** `LoadFluidState` wakes every stored flowing cell; under the fall rule an old flood's long tongues lose
  their feed and recede.
- **Doors are walls to fluids** (#2561). A door is an entity standing in an air cell, so every fluid path used to treat a
  doorway as open. Now each cell a door fills — its width × the three-high opening, open or shut, any kind — is closed to
  water and lava: `FluidCanEnter` (flow, fall, spout, drain stream), the settle's body and reach, and a running settle's
  fills. The cells sit in a per-world set (`LoadedWorld.FluidDoorCells`) rebuilt only when the door registry changes, so
  the hot check stays one hash lookup. Fluid an older save left in a doorway is removed when the step wakes it (a rebuild
  wakes the resident ones); taking a door down wakes the fluid beside its opening.

**Water in a cell that holds something else (`WetCell`, #1902, #4075, #4707, #4708).** A cell holds one block, so a plant, a
ladder or a stair in the pond deletes the water of its cell. `WetCell` says when such a cell counts as under water, for
everything that must agree on it: the server's breathing and toxic water (`GameServerWetCells.cs`), the client's `WaterProbe`
(wash, muffle, swimming) and the mesher's `WaterCells`.

1. **Any non-full block** (plant, torch and lantern lit or unlit, ladder, furniture lamp, light switch, every non-cube form) is
   wet with water straight above it or on at least two of its four sides, or when the non-full cell straight above it is wet
   (the stalk rule, at most 16 cells up).
2. **A plant that grows in water** (`FloraCatalog.GrowsInWater`: the `Aquatic` species and the finger coral) is also wet when at
   most one of its four sides is air and one side is water, or a plant of that set the water reaches by the same rule — a walk
   of at most 8 plants (`WetCell.MaxBedSteps`) on one level. The stalk rule takes this answer too. Water below never counts.
   A side in a chunk the client does not hold is taken as water, so no box shows at the edge of the loaded chunks.

The mesher draws the water volume of every wet cell: plants and slim props (`WetProp`), forms and lamps (`WetForm`, the volume
4 mm inside the cell so it never lies in the plane of the form's own faces). Water that has air, a dry plant or a dry form above
it ends a little below the cell's top (`MeshBuild.IsWaterSurface`), water blocks and wet cells alike, so the surface under a jetty
is one plane with the pond. Doors (the trapdoor's plate) are left out, and
crates and machines are no non-full blocks. An edit in or beside a bed re-meshes as far as one that changes water
(`WaterSurface.EditReachesWater`). Walking machines and animals keep rules of their own (`MachineWaterDepth`,
`IsWaterOrSubmergedPlant`).

**A water plant that is taken out leaves water** (`LeftByPlant`): when the still water of its pond or sea alone makes its cell wet,
picking it or digging away its ground puts still water into the cell. That water carries no source mark; the generator's column
says whether it is the pond's finite water or the endless sea, and it is woken once like the edge of any hole. Next to nothing but
flowing water, in a fall, a doorway or a ship the cell turns to air and the automaton decides. So does a cell that only the bed
rule makes wet and that has an open side, or a hole below that leads on: below the sea level it would be an endless source at the
dry end of a bed that holds the sea back. The Blast Cube, which leaves water standing, keeps the rule; the terrain blaster takes
the water out of its crater, and its plants leave air. A picked plant comes back into water only in the topmost cell of the water
(`FloraCatalog.RegrowsInWater`), the finger coral at any depth; under more water no regrow is scheduled.

**Granular blocks (`GameServerGranular.cs`, #1319):** `"granular": true` in `blocks.json` (sand, ash, snow)
marks loose material that settles when its support goes — **instant** through air (one `SetBlock` pair,
two `BlockChanged`, no falling entity, nothing mid-fall to save), **one cell per 0.25 s step** through
water/lava, replacing the fluid like a placed block does (#851) — sand dropped on lava eats it cell by cell.
Only mutations wake a cell: mining, placing, the terrain blaster, a doused fire, a retracting fluid, and
the cascade above a vacated cell. **Generated terrain is never scanned**, so dune overhangs stand until
touched and the determinism audits are untouched; the active set is transient across restarts. A carved
form stays (a built thing), dye/glow/paint travel with the fall, ship interiors are neither entered nor
disturbed, and a block waits while a player stands in its landing cell.

---

## 9. Weather — episodes on a ladder, plus events

Day/night and weather are server-authoritative. The scheduling model itself lives in
[`WeatherModel.cs`](../../src/BlocksBeyondTheStars.GameServer/WeatherModel.cs) as pure, testable code;
[`GameServerWeather.cs`](../../src/BlocksBeyondTheStars.GameServer/GameServerWeather.cs) drives it and
builds the per-player environment, and
[`GameServerWeatherEvents.cs`](../../src/BlocksBeyondTheStars.GameServer/GameServerWeatherEvents.cs)
holds what the weather does to the world.

### Two layers

1. **The ladder** — `clear(0) → clouds(1) → rain(2) → storm(3)`, carrying an explicit
   `WeatherDef.Severity`. This is the **only** thing the per-biome offset, the fronts and altitude shift.
2. **Events** — `drizzle`, `fog`, `ground_fog`, `gale`, `blizzard`, `heatwave`, `acid_rain`,
   `ion_storm`, `meteor_shower`, `ember_fall`, `spore_bloom`. An event carries severity −1, overrides
   the reported state for its episode, and never enters the ladder arithmetic.

The split is load-bearing: `BiomeWeatherAt` clamps `severity + offset` into the ladder, so if events
shared that array, adding one would silently rebalance every biome's weather.

### Episodes

Each episode rolls its own **state, peak intensity, duration and precipitation form**. Intensity is an
**envelope** (smoothstep attack → plateau → smoothstep decay) around that peak, so weather swells and
fades rather than snapping on, and no two storms are equally strong. Episode length comes from the
state's band scaled by a **per-world volatility**, so one world is a fickle squall-machine and the next
broods for minutes.

Transitions are biased by the planet's `StormChance`, by **afternoon convection**, by a **dawn** window
that favours fog, and by a slow **seasonal** sine over the shared `SystemTimeDays` clock. Per-planet
tuning lives in `planets.json`: `weatherVolatility`, `seasonAmplitude` and `weatherEvents` (per-event
weight multipliers; `0` rules one out). Since #3995 the seasonal sine runs on the body's year (its period is the year of
its season profile — `seasons`, `seasonRoll`, `hemispheres`, see PLANET_VIEW_AND_WEATHER.md §2a).

### Modes are bands, not freezes

A planet's authored `weather` value sets the world's ladder band rather than pinning it:

| Data value | Effect |
|---|---|
| `dynamic` | full ladder 0..3 |
| `overcast` | ladder **floor** 1 — never truly clear, but can still build into rain and storms |
| `clear` | ladder **ceiling** 0 — no rain ramp, but events (gale, fog, heatwave …) still run |
| airless body | ceiling 0 **and** only vacuum-safe events (ion storm, meteor shower) |
| void world (ship/station) | genuinely fixed — no sky at all |

### Space and position

`BiomeWeatherAt(pos)` resolves a position's severity as
`ladder + biomeOffset(−1..+2) + frontBoost(x) + altitudeBoost(y)`, clamped into the world's band:

- **Fronts** are weather cells drifting along the world's east–west wrap; where one passes, the ladder
  reads 1–2 steps wetter, so a storm visibly arrives and moves on.
- **Altitude**: above the world's summit line (`MistProfiles.SummitLineY`: the base of its type-relief cloud band,
  #3269, or the planet's base height + amplitude on a world without one) the weather reads one step
  wetter — summits sit in cloud and snow while the valley stays clear.
- The per-biome offset now **rotates slowly** over the shared clock, so the wet biome isn't wet forever.

Environment is sent **per player, for their position**, not as one world broadcast.

### Temperature and precipitation

- **Temperature** = planet base + per-world variation (±14 °C) + the state's own delta **scaled by how
  far the episode has swelled** + a day/night swing (±6 °C with air, ±16 °C airless) + the altitude
  lapse and the underground blend. The swing follows the local sun at the position (#4849), for the landing pads'
  weather too, and for the snow on the ground: it settles by the sun of each player and thaws by the sun of each drift
  (`GameServerSeasonSnow`, decided per 16 x 16 blocks), both at the reference altitude.
- **Precipitation form**: events carry their own (`acid`, `meteor`, `spores`, `dust`, `ash`); ladder
  rain resolves by climate — a dry sand world (sand surface and `waterAbundance` ≤ 0.3, `auto` counting as wet;
  `WeatherProjection.IsDrySandWorld`, #3212 — the sandy island seas rain) → `sandstorm`, ≥55 °C → `ash`, ≤−15 °C → `hail`, ≤2 °C →
  `snow`, ≤5 °C → `sleet`, else the episode's own roll of `rain` or `drizzle`.

### Mist profile (#3269)

Every world with air has its own mist. [`MistProfiles.For`](../../src/BlocksBeyondTheStars.Shared/World/MistProfile.cs)
(seed, location, type, air density) is a pure function like `AtmosphereTints`; each value draws from the
mixed hash with its own salt, so neighbouring bodies and two worlds of one type differ.

| Value | Rule |
|---|---|
| `Amount` 0..1 | the type's `mist` (`planets.json`, default 0.45) ± 0.15 per world, × the air factor 0.5..1.2 |
| `ColorRgb` | 40 % of worlds white or light grey (cool or warm), 60 % a clear tint from the type's `MistFamily` palette (read from traits: toxic, exotic, ice, volcanic, lush, arid, else pastel); always luma ≥ 0.74, saturation ≤ 0.45; a type's `mistColor` overrides it (Toxica-Maxima) |
| `Wispiness` 0..1 | per-world roll 0.15..1, a little higher on volatile and wind-carved worlds |
| `FogFrequency` 0.35..2.2 | multiplier on the `fog` / `ground_fog` event weights, skewed toward the mist amount |
| `CloudBaseY`..`CloudTopY` | +0..12 blocks above the world's measured relief — the upper tenth of the land + 4 and at least 26 above the median ground (`WorldGenerator.SurfaceAltitudes`, the calibration's height sample) — 14..34 blocks thick with the cloud cover |
| `Floor` 0..1 | the share of the mist that never burns off — the type's `mistFloor` (the gas giant: 0.75; every other type none); the client keeps the haze at least `Amount × Floor`, swelling between 65 % and 100 % of it over ~4 min (`MistLook.PersistentMist`), and pulls the distance haze in toward a quarter of the view (`PersistentFar`). Gas worlds get mist in their own family (amber, rose, lilac, teal — never white) and no cloud band. |

The band is placed against the **measured** relief on purpose (#3272): the type's base height and amplitude
miss a world's real heights by up to ~16 blocks (styles and drama rolls scale the amplitude), so a band on the
type's cloud line lay on the ground of flat worlds and every rain put the whole swamp into a cloud. Views
without a generator (and the weather's summit line, `MistProfiles.SummitLineY`, which the pad weather and the
orbit map share) use the type's relief with a larger clearance instead: the classic cloud line, at least 42
above the base height.

Airless, space-sky and void worlds get none, gas worlds no band (and types without cloud cover no band). The
server computes the profile once per world load (`InitWeather`), sends it in the additive
`WorldEnvironment` fields `MistAmount` / `MistColor` / `MistWispiness` / `CloudBaseY` / `CloudTopY` / `MistFloor`, and
feeds `FogFrequency` into the `WeatherContext` of the world and of its ambient body sim. Nothing is
saved, so it needs no save-version bump.

### Determinism

The weather RNG is seeded from `LocationId ^ Seed` — like `AtmosphereDensity`, `SkyHue`, `CloudTint`
and gravity. Seeding it from the save seed alone (as it was before #900) meant every world in a save
ran the same stream in lockstep and a restart replayed it verbatim.

---

## 10. Per-chunk generation order

When a chunk is generated (`WorldGenerator.Generate(planet, coord)`):

1. Void worlds (ships/stations) → empty chunk and return.
2. Resolve per-world constants: planet seed, biomes, deep/bedrock blocks, cave threshold, ore
   richness, mantle depth, flora multiplier (all seeded).
3. Resolve fluids: sea level + type, pond mask, river field (memoised per world).
4. Per column: surface height → water carve (pond/river/sea precedence) → freeze pass (#494: below
   the snow line a water column's top 1–4 cells become solid ice — frozen through to the seabed in
   the deep cold, so cold worlds get walkable frozen seas you can mine into) → biome index →
   optional floating islands / crater floors → vertical fill (air/fluid, bedrock, floor band, caves,
   surface/deep blocks, ore veins, rare data caches) → surface or aquatic flora (kept below any ice
   sheet; nothing grows in a frozen-through column).
5. Feature stamps with cross-chunk margins: trees, giant mushrooms, geysers, and set-dressing
   (boulders, crystal shards, dead logs, monoliths, stone circles); from generation 36 the rune shrines last
   (§52 — the passes before them keep their anchors out of a shrine).
6. Landing-pad flattening where a pad is reserved.

Every step is a pure function of `(seed, planetKey, coordinates)` — no persistent world storage, so
server and clients build the same chunk independently.

In code (#2892) `Generate` (`WorldGenerator.Columns.cs`) is a short sequence of named stages, all but the
column profile in `WorldGenerator.ChunkFill.cs`: `ResolveFillContext` (steps 2–3, the per-chunk `FillContext`)
→ `BuildColumnContext` → per column `ColumnProfileFor` (the cached `ComputeColumn`), `CollectSealSpans`,
`FillColumnCells` (the y-loop of step 4) and `PlantColumnFlora` → `StampChunkPasses` (steps 5–6).
`FillColumnCells` stays one method by decision (#2929): its body runs for every cell, and per-cell helpers measured
5–7 % slower generation. Reopen the split only for a new claim that must go inside the y-loop, or a JIT measurement of
the method near the #1740 cliff.

## 11. Terrain wonders (#698–#709, 2026-08-03)

Three stacked waves on top of §4's mechanisms — same determinism rules (pure functions of the seed,
hotspot-cell landmarks, quantile-calibrated consumers):

**Wave 1 — signature scars (class-B reshape).**
- *Mega-rift* (#698): ~3 % of solid-air worlds carry one meandering canyon girdling the entire planet
  (`MegaRiftOffset` — a great-circle path periodic in X, not a hotspot cell).
- *Complex craters* (#699): per-body `CraterProfile` rolls central peaks + terraced walls; hotspot
  crater chains + trig-free ejecta-ray repaint (`CraterChainCarve`, `CraterRayAt`).
- *Terrain grain* (#700): per-world direction for dunes/mountain chains via `GrainFbm` — integer
  stretch + period-normalised shear. ⚠ The latitude period is NOT exactly circumference/2 (chunk
  rounding), so shear must couple in units of the target axis's period or the seam tears.
- *Exotic accents* (#701): hex basalt column fields, travertine terraces (salt repaint + 1-deep deck
  pools), penitente blade-ice fields, Voronoi salt polygons.
- *Ring calderas + whole-planet escarpments* (#702); *style×archetype hybrid* (#703): a rolled
  20–40 % of most styled worlds fades into the archetype blend (identity styles flats/spires exempt).

**Continents (#704, NEW WORLDS ONLY).** `WorldDescription.TerrainContinents` (default true for new
configs, false on load) gates a bimodal platform/basin offset under everything on large planets
(circ ≥ 8000, ~50 % per-body roll, ocean type excluded, lava/ashen → basalt continents in lava
oceans). The sea percentile targets the basin share, so oceans settle at the shelf. The flag reaches
client preview bakes via `JoinAccepted.TerrainContinents`.

**Wave 2 — overhangs (#705–#707).** `GetExtraBands` generalises the floating-island band: up to 6
extra bands per column (island tiers/ponds/waterfalls, arch bars, sea-stack + hoodoo caps, cenote
lips), filled by the y-loop's band switch (`FillColumnCells`). Multi-tier skylands (1–3 layers +
stalactites, endless rim waterfalls), cenotes (sheer shafts; caves open into the walls for free),
underground mega-caverns (`TryGetCavernSpan`, water/lava lakes, crystal-studded floors).

**Wave 3 — the tunnel carver (#708/#709).** `TunnelSpans` rebuilds a seeded worm polyline per
hotspot cell (xorshift, capsule y-spans per column) — noodle tunnels, wider lava tubes on volcano
worlds, skylight shafts, and real cave MOUTHS (tunnels may break the surface — nothing roots on the carved cell, §71). River waterfall
columns incise a plunge-pool slot; ≤ −8 °C worlds grow crevasse fields.

---

## 12. Terrain generation 1 — the landscape-variety package (#1644–#1649, 2026-09)

Six parts, one worktree, merged in order. Part 1 (#1644) is the **invisible** foundation; every visible
change from part 2 on gates on the world's generation number and reaches **new worlds only**.

**The switch — `WorldDescription.TerrainGeneration` (int).** 0 = every world created before the package
(the classic generators; the load-safe default, like `TerrainContinents`); 1 = the 2026-09 package.
`ServerConfig`'s creation-time description carries `WorldDescription.CurrentTerrainGeneration`; the CLI
`--terrain-generation N` is the escape hatch (0 = classic). The launcher ALWAYS sends it
(`WorldCreationOptions.TerrainGeneration`, the one non-default-only exception in `ToArgs`): it pins the
new world to the generation the client bakes its previews with, so a server whose default moved on still
creates the world the previews show; the world-options structures page lists it read-only under "Galaxy
& terrain". The server applies it via `WorldGenerator.SetTerrainGeneration` before any height query and
hands it to the client in `JoinAccepted.TerrainGeneration`, so the minimap / sky-body / space-view
preview bakes use the same generation. One integer instead of one bool per wave: a later wave is a
single `>=` compare.

**Terrain tags — `PlanetType.TerrainTags` → `TerrainTag` flags.** The generator no longer gates any
landform family on a planet-type KEY or on the style string: `volcanic` (lava rivers, basalt column
fields, volcanic vents, basalt continents in a lava ocean), `salt` (salt polygons), `buttes` (table
mountains + arches), `hoodoos`, `crystal` (shard props) reproduce the former `lava` / `ashen` /
`salt_flats` / `savanna` / `varied` exceptions and style lists exactly (`planets.json` carries the tags;
`TerrainTagsAndGenerationTests` proves the equivalence for all types). `wind`, `wetland`, `glacial`,
`inselbergs` are reserved for the later parts. A new data-only type opts into any family by tag.

**The landmark table — `LandmarkKinds`.** One row per landform family: `(name, active-gate,
offset delegate, optional paint delegate)`. `WonderFor` resolves the active rows once per world into
`WonderProfile.ActiveLandmarks` / `ActivePaints`; `SurfaceHeightUncached` loops the offsets (table
order = precedence, first non-zero overlay wins — exactly the former if-chain) and `ComputeColumn` runs
the paints after the classic ones. Adding a family = one row + its `Has*` / `*Offset` methods in a
partial file; the height and column code never change. A row that needs the raw relief of its own column calls
`RawSurfaceHeight(planet, w, x, z)` as usual. While `SurfaceHeightUncached` resolves a column, that column's raw
height sits in a thread-static slot (`t_rawColumn`, #2759), so the rows — the ria and the coast families above all —
do not evaluate the relief a second time. That second evaluation was about 40 % of a column's height on a ria world.
The slot is bit-identical because the raw relief is a pure function of the world mode, the profile and the column.

**The prop table — `PropKinds`.** The set-dressing stamp is table-driven the same way: `(name, salt,
hash row, chance, material, shape)`, tried in table order per column, first hit wins (monolith >
stone circle > boulder > crystal shard > dead tree, same salts as before). Adding a prop = one row +
one shape method.
- A later wave appends its gated rows at the END of the table (a row whose gate is closed never rolls, and an appended
  row never takes a column from an older one): the generation-5 scrap and gaming rows, `ore-outcrop` (generation 13),
  `arch-rubble` (generation 21) and `wild-hive` (generation 53, §68) — the order is pinned by
  `LandscapeLandmarksTests.Gen5PropRows_AppendAfterEveryOlderRow_AndGateByTagAndGeneration`.

**The file layout.** `WorldGenerator.cs` is split into partials by seam — `.Relief` (archetypes, styles,
drama, grain, continents, the regional blend), `.Landmarks`, `.Overhangs`, `.Underground`, `.Craters`,
`.Calibration`, `.Fluids`, `.Columns` (Generate + the per-column profile), `.ChunkFill` (the fill stages
Generate calls — the per-chunk context, the y-loop `FillColumnCells`, the column flora, the chunk passes; #2892),
`.Stamps`, `.Biomes`, `.Flora`. Pure moves; the core file keeps the constructor, the mode setters, the per-world
profile and `SurfaceHeight`.

### 12.1 Part 2 — relief variety (#1645, generation ≥ 1)

Everything below reads `w.Generation >= 1`; a generation-0 world takes the classic value at every step
(single type style, the type's `TerrainScale`, no multipliers, no regimes), so the eight classic golden
groups stay byte-identical while three new groups (`varied-gen1`, `desert-gen1`, `highland-gen1`) pin the
generation-1 relief.

**Style pools, regionally mixed — `PlanetType.TerrainStyles`.** A styled type lists a pool
(desert `[dunes, badlands, flats, downs]`, highland `[mountains, fjordlands, canyons]`, ocean
`[flats, archipelago]`, tundra `[hills, downs, drumlins]`, …; 16 types carry one). `WonderFor` rolls 1–3
of them per body (25 % / 45 % / 30 %, seeded Fisher–Yates like the biome subset) into
`WonderProfile.Styles`. `StyleOffset` partitions the surface with a broad field (`Scale × 8`) into
contiguous style regions — 70 % of each region is one pure style, the 30 % boundary band smoothstep-blends
the two neighbours' OFFSETS (the archetype blend's method; decks and spires cannot be blended as
parameters). The #703 hybrid fade stays on top and runs on every multi-style world; identity styles
(`flats`, `spires`) stay pure only as the sole pick. An empty pool keeps the single `TerrainStyle`.

**Per-world scale — `WonderProfile.Scale`.** `TerrainScale × 0.75–1.35`, one roll per body. Every relief
field (base swell, styles, archetypes, the hybrid and region fields) reads `w.Scale`; the biome, forest
and pond masks keep `planet.TerrainScale` so flora patch sizes do not move.

**Biome relief — `Biome.ReliefMul`.** Multiplies the style/archetype relief (never the baseline or a
landmark) under a biome: mud 0.35, sand 0.8, stone/granite 1.3–1.5 in `planets.json`. Read through the
biome REGION field alone (`ReliefMulAt`, the same FBM `BiomeIndex` spreads, without its altitude share),
so relief cannot feed back into its own multiplier; a ±10 % band around each region boundary lerps the
two multipliers. `WonderProfile.ReliefMuls` is null (no extra sample) when no resolved biome differs from 1.

**New styles** (cases in `StyledHeightOffset`): `archipelago` (flats + one island dome per 120-block
hotspot cell, 60 % of cells, r 25–60), `fjordlands` (mountains with deep broad troughs that flood into
fjords), `downs` (very smooth at `Scale × 2.5`), `shattered` (2–3 straight rifts per 900-block cell at
fixed angles, 2.2 × amplitude deep), `terraces` (mesa quantisation, fine step, no roll), `drumlins`
(rounded whalebacks along the grain), `glacial` (broad U-troughs along the grain). `KnownTerrainStyles`
lists every style name; a test checks every pooled name against it.

**Archetype pool 8 → 11.** `ArchetypePoolFor(w)` returns 11 from generation 1 — `moorland` (flats with
pans the pond mask fills), `knob-and-kettle` (dense domes and pits), `coastal cliffs` (a relief step
where the swell crosses zero). The subset roll depends on the pool size, so it stays 8 on generation 0.

**Baseline regimes** (`WorldGenerator.Regimes.cs`, part of the baseline like the escarpment): `tilted`
(~8 %, a latitude sine of 20–40 blocks — one hemisphere high, one low), `stepped` (~3 %, a second
escarpment at its own latitude → three storeys; the first escarpment is forced on), `equatorial ridge`
(~3 %, a 30–60-block wall 24–44 wide girdling the planet along X, meandering like the mega-rift).
Never on sky, void or cratered worlds.

### 12.2 Part 3 — landmark families, overhang bands, underground finds (#1646, generation ≥ 1)

`WorldGenerator.LandmarksGen1.cs`. Every family is a hotspot-cell feature on the #477 recipe and gates on a
profile flag that `WonderFor` only sets on generation-1 worlds, so the classic table order and every
generation-0 world are untouched. The new rows are appended after `mega-rift` in footprint order (largest
first): `shield-volcano` (r 200–400, h 20–40, a 6-deep summit bowl for part 4's lava lake; volcanic tag or a
quarter of volcano worlds), `impact-basin` (r 120–250, 20–35 deep, raised rim; floods where it dips under the
sea), `glacial-trough` (U-valley 25–45 deep whose floor slopes to one end; `glacial` tag or ≤ −5 °C),
`yardangs` (grain-aligned rock ridges 6–12 tall inside a round field; `wind`), `drumlin-field` (rounded
whalebacks; `glacial`, unless the world rolled the drumlins style), `inselberg` (granite dome r 60–150,
h 40–90 with a granite paint delegate; `inselbergs`), `star-dunes` (pyramidal dune 15–30 tall with 3–5 arms;
`wind` + sand), `mud-volcanoes` (fields of 3–6-tall cones on wet volcano worlds), `sinkhole-chain` (3–5
sheer shafts along a line; cenote worlds), `maar` (bowl r 20–40, 8–14 deep with a low rim; the lake is part
4), `mushroom-rock` (a 5–8 stem under a wide cap band; buttes worlds), `glacier-tongue` (paint only: ice on
one flank sector of a cold massif). Tags in `planets.json`: `inselbergs` on rocky/savanna/desert/tablelands,
`wind` on desert/tablelands/badlands/salt_flats, `glacial` on ice/tundra.

**Bands** (`GetExtraBands`, `MaxColumnBands` 6 → 8): a natural bridge over a rift (1–2 rolled points per
gorge, a 3-thick deck at the pre-rift rim ground, `TryGetRiftGeometry` repeats the rift's rolls so the classic
`RiftOffset` stays byte-identical), a wave-cut coastal ledge (a 2-thick band just above the waterline on a
shallow-water column next to ground 4+ above the sea, half of all such coasts by mask), ice cornices (a
2-thick lip at crest level on a column 3 from a crest that stands 6+ higher, inside sparse regions of the
coldest worlds), and the mushroom-rock cap.

**Underground:** crystal geodes (hollow spheres r 6–14, 30–80 below base, crystal shell 1.6 thick, the
interior air — `TryGetGeodeSpan` in the column profile, filled before caves and tunnels), aquifer caverns (on
wet generation-1 worlds seven of eight mega-caverns hold a lake that fills most of the bowl), sediment strata
(inside a 420-block region mask the upper crust between the topsoil and 48 deep carries tilted granite bands,
2 of every 7 cells; ores keep their cells; sandstone replaces granite once part 4 ships the block).

### 12.3 Part 4 — new blocks, water / lava bodies, surface paints (#1647, generation ≥ 1)

**Blocks.** `moss_stone`, `tar`, `bone`, `sandstone`, `scree` (category terrain, each with a material item that
places it, EN/DE names + descriptions, the other locales via `translate_locale.py`, AI-generated 64-px tiles
bundled as `client/Assets/Resources/textures/<key>.bytes`, listed in NOTICES). `moss_stone`, `sandstone`,
`scree`, `bone` join the curated dye/shape set (`GameContent.TintableDefaults`) like granite; the editors list
every placeable block by category, so all five appear in the structure and ship editors without a code
change. Numeric block ids are assigned alphabetically at content load, so adding a block shifts every later
id: saves remap through the persisted block palette, and the worldgen goldens now hash block KEYS instead
of raw ids (`WorldGenerationGoldenTests.HashChunk`) — the classic groups' terrain is unchanged, only their
pin values moved. Sediment strata (§12.2) use sandstone now that the block exists.

**Bodies — `WorldGenerator.FluidsGen1.cs`, `TryGetGen1Water`.** ONE function decides the generation-1
bodies for a surface column no classic body (sea, pond, crater, river, travertine pool, cenote pool) claims;
the column phase fills what it returns and the helper queries (`TryGetRawWaterColumn` → `TryGetWaterSurface`
/ `IsSurfaceWater`, `TryGetLavaSurface`, the new `SurfaceGen1WaterDepth` the tree / prop stamps read) call
the same function, so they agree by construction (`LandscapeFluidsPaintsTests` samples thousands of columns
on four world types). Fixed order, first hit wins: marsh sheets (`wetland` tag, water ≥ 0.4: inside a broad
marsh region on slope ≤ 2, a 9-block mask alternates 1-deep water with mud — the reed host), oases (dry
sand worlds: a 6–14-radius pond 1–3 deep per 900-block cell, a grass ring, palms — `OasisPalmFringeAt`
makes `StampTrees` grow dense palms there), hot springs (wet volcano worlds: 1–3 pools r 2–4 with a basalt
crust), caldera lakes (the ring caldera's interior to 60 % of its basin; lava on dry volcanic worlds),
shield-volcano summit lakes (lava, or water where there is no lava block), maar lakes, playas (salt-painted
desert flats, the wettest tenth a film of water), tarns (the glacial trough's deep end). From generation 63 on the lakes in
a landform's hollow end at their rim, and the flush bodies lie as low as the ground beside them (section 82.1). Lava rivers already
route on every `volcanic` type since #1644 (a probe test now proves it).

**Paints — `Gen1SurfacePaint`,** on plain dry land after the beach paint and before the snow line: marsh
mud, oasis grass ring, hot-spring crust, playa salt; then scree where the surface slope exceeds 6 and bare
deep rock above 10 (`SurfaceSlope`, four memoised neighbours), ash fall on the skirt from a volcano's cone
foot to 1.5 radii (dithered), dry riverbeds on dry worlds (a ridged channel mask → scree on rock ground,
sand elsewhere — the type's `sandBlock`, plain sand by default; Mars's red sand, #4018), deck banding on mesa / tablelands / terraces worlds (every third 6-block deck sandstone,
every other third granite), soil patches in grass biomes, moss stone on the rock of temperate wet worlds.

### 12.4 Part 5 — props, micro-ruins, tree kinds, giant flora (#1648, generation ≥ 1)

`WorldGenerator.StampsGen1.cs`. **Prop rows.** `PropKind` gained an optional per-world `Gate`, a fixed
`MaterialKey` and a `SecondaryKey`; the classic five rows keep their salts, order and material rule, the 16
generation-1 rows are appended (table order = precedence) and gate on the generation plus a theme / tag /
climate rule: fallen logs (wooded worlds), termite mounds (savanna theme), cairns (≤ 5 °C), bone piles and
**rib cages** (dry worlds; the rib cage is 7 across and raises the set-dressing scan margin 6 → 8 — a column
7–8 away never wrote into the chunk before, so classic output is unchanged), ice boulders (≤ −5 °C), lava
spatter (`volcanic`), coral outcrops (wet worlds, on the dry strip within 2 above the waterline), crystal
clusters (`crystal`), meteorites (airless bodies, iron ore), tar pools (dry `buttes` / `wind` flats), and the
micro-ruins — wall fragment, buried pillar (ancient brick), crashed probe (iron wall + glass), abandoned
mining rig (machine block + pipe), lone rune stone — each rolling a data cache 30–50 % of the time.
(From generation 36 the lone rune stone's row is off wherever shrines can appear — its gate `PropLoneRuneStone` closes —
and the rune stones stand in shrine ruins instead, §52; a type that can never raise a shrine keeps its lone stones.)
Rows fill air only, never carve (one exception: a wild hive may take the cell of one small wild plant, §68). `PropActiveForTest` / `PropRollForTest` expose gate + roll.

**Trees.** `TreeKind` gained Baobab (2×2 trunk, flat crown), Mangrove (stilt roots; falls back to a
broadleaf where no water lies within 4 — `NearWater`), Bamboo (a grove of 3–6 stems 8–12 tall), Saguaro (a
green column with arms, built from the leaf block; allowed on sand like palms), Willow (a broad crown
dripping strands), MushroomTree (mushroom stem + cap), CrystalTree (crystal shaft + cross). A theme lists
them in `TreesGen1`; `Theme.PaletteFor(generation)` hands generation-0 worlds the classic `Trees`, so their
woods never change. Palettes: temperate + willow; tropical + mangrove, bamboo; savanna + baobab; desert +
saguaro; swamp + willow, mangrove; alien + mushroom tree, crystal tree. Every kind stays inside the stamp
envelope (|dx|, |dz| ≤ 4, height ≤ 18 — `BuildTreeForTest`).

**Giant flora.** `GiantFloraKinds` is the host-block table the giant-mushroom recipe generalises to:
giant fern on mud (log stem, a fan of leaf fronds), giant crystal on crystal ground, giant cactus on sand
(leaf block, two arms) — each with its own salt and density; `StampGiantFloraGen1` runs after the classic
mushroom stamp, which is untouched.

### 12.5 Part 6 — eight planet types, six monuments, structures on rugged ground (#1649)

**Planet types (data only, `planets.json` + locales + name flavours):** `red_desert` (badlands / dunes /
terraces, `buttes hoodoos wind inselbergs`, sandstone sub-surface), `boreal` (conifer woods, bogs, drumlins,
`glacial`), `archipelago` (water 0.9, `archipelago` style, mangrove shores, `wetland`), `glacier` (ice,
`glacial` style, −45 °C, exotic), `meadowlands` (chalk downs, temperate meadows), `ashen_ocean` (basalt
world with a lava ocean 0.9 + `volcanic` → basalt continents in a lava sea — possible since the `volcanic`
tag replaced the lava/ashen key check in part 1; exotic), `dust_bowl` (dry flats with a scree biome, dead
trees, `wind buttes`), `frozen_ocean` (water 0.9 at −40 °C → a walkable ice sea with rocky islands).
Spawn weights 4–7 so the classic types keep dominating; `NameGenerator.PlanetFlavors` borrows each type's
nearest classic flavour; `WorldMetadata.BodyPlanetTypes` (#468) pins every body's type, so old saves never
re-roll into the new types — and `PlanetType.MinTerrainGeneration` (`"minTerrainGeneration": 1` on the
eight) keeps them out of the classic weighted roll altogether, so `UniverseGenerator` produces the same
layout (ids, body counts, names, every rng draw) for every description as before
(`GalaxyLayoutRegressionTests`). On a generation-1 description `ApplyGenerationTypes` then retypes ~18 %
of the planets and moons outside the start system into the new types, deterministically per body, never
the galaxy's first breathable planet (the server's start-body rule): the start world and its neighbourhood
stay as they were, the new kinds are found further out. A retyped body keeps its classic-flavoured name. The content cross-check test walks every type: blocks, ores, biome blocks,
styles, tags, theme, EN/DE name + description.

**Monuments.** `MonumentGenerator.ArchetypesGen1` = the classic five + `bridge` (abutment piers, a
corbelled 9–13 span with parapets, the deck partly fallen), `watchtower` (4×4 hollow tower 10–14 tall,
doorway, arrow slits, jagged top), `tomb` (stepped mound with a walk-in chamber and a rune sarcophagus),
`ziggurat` (three tiers, a stair ramp, a shrine on top), `colossus` (a seated 12-tall figure, one arm and
often the head fallen), `aqueduct` (tall piers, an arcade, a walled channel, one bay collapsed). The
server draws a generation-1 world's monuments from the larger pool (`_meta.Description.TerrainGeneration
>= 1`); generation-0 worlds keep the classic five in the same order. The two-anchor bridge placement of
the plan was not built: the bridge stands as a free monument over whatever it lands on.

**Structures on rugged ground.** The guaranteed placement search of #586 (best-fit rings, slope / shelf /
stilt seats) already carries generation-1 relief: the part-6 tests start fresh generation-1 highland,
red-desert and glacier worlds and assert every stamp the rolls requested stands. No placement code changed.

The landscape-variety package is complete with this part; release steps are in the runbook (whats-new
export before the tag, non-technical changelog, devblog draft, tell ahmdkaml, the pending VPS world
re-create covers the wave — generation 1 reaches new worlds only).

---

## 13. Terrain generation 3 — the landform completion package (in progress)

Where generation 1 gave the surface its variety, generation 3 fills the gaps a landform audit found: the
sea floor is designed instead of merely flooded, ice becomes a volume instead of a paint, rivers gain
morphology, and water can exist below the surface. `WorldDescription.CurrentTerrainGeneration` is **3**;
every visible change reads `w.Generation >= 3`, so generation 0, 1 and 2 worlds stay byte-identical and
the classic golden checksums never move.

**Two new terrain tags.** `karst` (jungle, karst, fungal, boreal) marks soluble rock: reaches that run
underground, dripstone, stone forests. `reef` (ocean, archipelago, jungle) marks warm shallow coasts: reef
relief, lagoons, atolls, blue holes. Like every tag since #1644 a family gates on the tag, never on a
planet-type key, so a data-only type can opt into any of them.

### 13.1 Part 1 — the foundation

**Underground river reaches.** `RiverField.Build` takes an optional `sunkRegion` predicate over coarse
cells. Where both ends of a stroke lie inside it the reach runs under a rock roof: the terrain surface is
untouched, and the water hangs a constant cover below it — so it still descends exactly as the ground
does and the network's downhill guarantee carries over. A stroke with one end inside ramps the cover over
its length, and the column where the roof closes (or last opens) keeps an open shaft: the swallow hole the
river vanishes into, and the spring it comes back out of. Each side of the channel gets a **bank** ledge,
solid up to the waterline and air above it — that is also what seals the water sideways, so its lateral
neighbour at its own height is rock rather than air (generated water is a bottomless source to the fluid
automaton, and an air neighbour is what it would flow into once a player wakes it).

`RiverColumn` carries `Underground`, `RoofY` and `Mouth` for this. Like the water surface, `RoofY` is the
CENTERLINE's value for the whole cross-section, so on a slope it can sit above a band column's own ground;
the column phase keeps a non-mouth carve under the surface.

**The worm carver is a table.** `TunnelSpans` loops a family registration table, so a later wave (ice caves
inside a glacier) adds a row instead of editing the carver. The classic worms stay row 0. The per-column
scratch grew from 6 to 10 spans because the generation-3 column phase appends passages of its own — but a
generation 0–2 world is still capped at six, because a column that used to drop its seventh span must keep
dropping it or its caves would move.

**Four structural extensions, each shipped with one real family** (`LandformGen3Tests` proves each by its
feature, not by a test hook):

- **Paint fill.** A landmark paint delegate may claim the column down to a `fillToY`
  (`ColumnProfile.PaintFillToY`): every solid cell from the surface to it becomes the paint block before
  ores, strata and data caches; caves, tunnels and caverns still carve through it. Reference: the
  generation-3 **glacier tongue** is ice six deep where generation 1 painted only the topsoil.
- **Sea-relative landmark rows.** A `LandmarkKind` flagged `SeaRelative` runs after every classic row and
  **never inside the calibration sample** (the #1631 sea-mount rule generalised via `_calibrating`), so the
  sea percentile it reads is never its own output. Contract: 0 on a dry world, 0 wherever the raw ground
  is not at least two below the sea, never lifting the result above one below the sea — the land/sea
  partition the calibration saw stays exactly that. Per-cell rolls are memoised in `_seaCells` and dropped
  with the column memos. Reference: **seamounts** (`WorldGenerator.SeaFloor.cs`) — a cone on the sea floor
  whose summit stays three below the surface; it adapts its height to the water above its centre, so the
  shallow classic seas get knolls and the deep seas of later parts get mountains. `ocean`-class worlds
  (water ≥ 0.6).
- **Material bands.** `BandKind.Ice` and `BandKind.Fluid` may stand INSIDE a column's water span; the
  y-loop writes them before the sea fill, so the sea stays below them (`ColumnProfile.MaterialBands`).
  Reference: **icebergs** — a faceted ice mass, seven eighths below the waterline, in water at least three
  deep on cold watery worlds (base temperature ≤ 2 °C); kelp never grows through a hull.
- **Sub-surface fluid spans + the cave shield.** `ColumnProfile.SubFluid` holds up to two fluid spans below
  the seabed, written after the mega-cavern and before the geode; `[ShieldLo, ShieldHi]` is never cave-carved
  and the classic worm spans are clipped out of it, so the pocket is sealed. Reference: the **underground
  river reaches** above, switched on for wet `karst` worlds: the column phase turns a sunk `RiverColumn`
  into one more tunnel span (clamped under the surface unless it is the mouth) plus the water on its floor;
  a bank column carries air only. The surface-water queries (`IsSurfaceWater`, `TryGetWaterSurface`,
  `SurfaceRiverDepth`) skip underground columns; `TryGetUndergroundRiver` is the one helper that reports
  them, with the column phase's own precedence (the sea, a pond or a crater owns the column outright and
  the passage does not exist there).

Golden groups `ocean-gen3`, `frozen_ocean-gen3`, `karst-gen3` pin the families; `highland-gen3` activates
none of them and must equal `highland-gen1` — the control that generation 3 without a family IS generation
1. A Slow-tier guard keeps a generation-3 chunk within 1.3× a generation-1 chunk (the client bakes up to
32 768 preview columns per map — on its main thread in the browser build, on worker threads on the desktop; no
generation-time budget existed before).


### 13.2 Part 2 — the rock landforms

Ten forms, every one a row or a case in a table that already existed. Each gates on a profile flag
`WonderFor` only sets from generation 3, and the rows are appended after part 1's, so no earlier
precedence moves.

**Landmark rows** (`WorldGenerator.RockGen3.cs`). *Slot canyons* are the crevasse frame at rock scale:
1–2 blocks of half-width, 18–35 deep, near-vertical walls and a single arc over their length, so the
walk through one turns. They need a dry wind- or butte-carved world. *Arêtes* are the same frame turned
upward — a 60–130-long crest 25–50 high with both flanks falling away at once, saw-toothed along its
length by a sample of the along-distance (never of the column, or the notches would pit the ridge
instead of crossing it). *Tooth rows* set 4–7 cones 20–30 apart in a line, each keeping its own summit.
Both need real relief: a mountain-styled world or one whose amplitude alone builds ridges.

**Paint rows.** *Desert pavement* is the stone the wind left when it took the sand: inside a broad
region mask, on ground of slope ≤ 1, scree with a dithered third of its cells bare stone. *Petrified
dunes* give the style below a sandstone skin twelve deep on the crests, so a cut face shows the
cross-bedding the style quantised into decks.

**Worm families** (`TunnelFamilies`). A *rock gate* is neither a landmark row nor a band — a row cannot
fire where the table mountain's own row already owns the column, and a band adds solid where the gate
needs air. It is what it looks like: one short horizontal capsule straight through the wall at the
height of its foot, riding the table's OWN hotspot cell so it only ever cuts a table that exists.
*Mountain halls* likewise ride the massif's cell and re-derive the massif's radius and height from the
same hash bits, then hollow a 3–5-segment room 5–9 wide at a third of the mountain's height, with one
mouth out through a flank and one shaft up past the summit. Both are anchored on the RAW ground under
their landform's centre (the family builder receives the centre; the classic worms ignore it and hang
off `BaseHeight` as they always did) — a table rises from wherever the swell put it, not from the base.

**Rainbow strata** (Bunte Berge) are the reference consumer of the **paint cycle**: a paint row may carry
a `Cycle` delegate (`LandmarkKind.Cycle`, `ColumnProfile.PaintCycle`), and the paint fill then lays its
blocks down in 3-thick bands parallel to the surface, top first — sandstone, granite, salt, basalt —
forty deep, inside a broad region of hoodoo-and-butte country. A cliff, a canyon wall and a mined shaft
all show the same stripes.

**Styles** (`StyledHeightOffset`). *Labyrinth* inverts the salt-pan Voronoi: the plate interiors rise
into walls and the narrow cell borders stay at the base, so the borders are the passages. *Stone
forest* is the karst case at a far finer pitch and a lower bar — hundreds of slender pinnacles with a
walkable floor between them instead of a handful of broad towers. *Petrified dunes* are the dune ridges
at a larger amplitude, quantised into 2-block decks.

**Styles are gated by generation, not only by data.** A style a later wave adds to an existing type's
pool would otherwise be rolled by the worlds created before it and move their relief, so `PickStyles`
filters the pool through `StyleMinGeneration` before the draw: an older world sees exactly the pool it
always saw. `desert`, `red_desert`, `tablelands` and `badlands` gained `labyrinth` (and the two deserts
`petrified-dunes`); `karst`, `jungle` and `fungal` gained `stone-forest`.

### 13.3 Part 3 — the caves

Two forms, both inside carves that already existed (`WorldGenerator.CavesGen3.cs`).

**Dripstone** (Tropfsteinhöhlen) is a per-column length pair, not a landmark: the column phase resolves once
how many cells hang from a carve span's roof (1–4 on ~8 % of columns) and how many rise from its floor
(1–3 on ~6 %), and only on a column that carries a worm tunnel or a mega-cavern on a world that drips
(`WonderProfile.Dripstone`: cave-bearing, air-bearing, water abundance ≥ 0.4 AND `karst` or `wetland`
tagged — jungle, karst, fungal, boreal, swamp, ocean, archipelago). The y-loop reads the pair at the span
ends in the tunnel branch and the cavern branch: a spike from the roof, a spike from the floor, never a
wall — a span takes dripstone only where both fit with an air cell between them and rock stands above the
roof (a span open to the sky is a cave mouth; a spike hanging from nothing is a floating block). The
lava-pocket rule keeps precedence below the lava table. An underground river's passage — the one tunnel
span inside the cave shield — never drips: its floor is water or a bank ledge, and its three cells of
headroom are the promise that the reach is passable. On
limestone country the block is `salt` (the white of the travertine repaint), elsewhere the deep rock.

**Karst cathedrals** (Höhlenkathedralen) are the mega-cavern's own height roll widened: `TryGetCavernSpan`
draws the half-height from 14–28 to 14–40 on a `karst`-tagged generation-3 world, so a hall can stand
80 tall at its centre. The lake rules read the same `ry`, so a taller hall holds a deeper lake in the same
proportion. No new gate — the tag and the generation decide.

The gate is deliberately narrower than "every wet world with caves": most planet types inherit the default
water abundance, and the `highland` control world (the generation-3 golden that must equal its
generation-1 twin because no family is active there) has to stay a world without dripstone.

### 13.4 Part 4 — volcanic and desert

Four forms (`WorldGenerator.VolcanicDesertGen3.cs`), every one a row in a table that already existed, and
all of them trig-free: a direction is a hash-drawn integer vector normalised by a square root, which every
libm rounds the same way, so the Windows and Linux goldens agree.

**Obsidian fields** (Obsidianfelder) are a paint alone: inside a ragged-edged region 40–90 across on
flat-ish ground of a dry volcanic world, obsidian three deep (the paint fill) with a dithered 15 % of
crystal glints on the surface — a stud, not a vein, so a glint's fill is the topsoil only.

**Lava flows** (Lavafelder) are three mechanisms on one geometry. `TryGetLavaFlow` walks the volcano cones
of the 3×3 hotspot cells around a column (a tongue may cross its cell's border) and, per cone, 2–3 tongues
of four bent segments each, starting at the cone's foot (the cone's own row owns the cells inside its
radius) and tapering from 8–16 wide to half that at the toe. The offset row lifts the ground 1–3 in a ropy
ridged field; the paint lays basalt three deep; and one cell in eight on the core is a 1-deep lava pocket
— a body of the generation-1 chain (`TryGetGen1Water`, appended after every generation-1 body), so every
surface-fluid query agrees with what the column fills. A pocket never sits over a cave mouth: generated
fluid is a bottomless source to the automaton, and a tunnel under the bed would drink lava forever
(`CaveMouthNear`). The same guard covers the frost ponds below.

**Barchans** (Sicheldünen) are an offset row on wind-and-sand worlds that did NOT roll the dune-sea styles
(their crests would swallow a crescent): a field 150–300 across on a 24–40 pitch grid, modular over the
torus, one pitch cell in eight left bare so the field breathes. Each dune is a dome 4–9 high and 10–16
across minus a smaller dome shifted downwind, which leaves the thick convex side upwind and the two horns
trailing downwind. The wind is the world's grain, the same one the dune crests march in.

**Frost polygons** (Polygonböden) reuse the salt-polygon Voronoi net — `SaltPolygonRidge` now calls a
shared `PolygonNet` that also reports the nearest plate's hash; the salt pans are byte-identical. On cold
(≤ −8 °C), wet, air-bearing ground that is not a salt pan, inside a broad region mask, the ridges stand
one block proud (an offset row) with a stone skin (a paint), and a fifth of the plates hold a 1-deep pond
(a body) that the classic freeze pass covers with ice. The `frozen_ocean` world qualifies, so its
generation-3 golden moved with this part.

### 13.5 Part 5 — wetlands and rivers

**River morphology** lives in `RiverField.Build` behind three parameters whose defaults are the classic
no-op (`sinuosity` 0, `distributaries` 0, `floodplainWidth` 0); `BuildRiverField` passes 1.0 / 4 / 6 on a
`RiverMorphology` world (a wet water world with land) and the defaults everywhere else, so every older
field is byte-identical. *Meanders*: a low-gradient surface stroke (≤ 1 block between its cell centres,
not sunk, not the sea outlet) bends into one S between the centres — the offset is perpendicular, zero at
both ends (consecutive strokes stay joined) and at the middle, at most what keeps the band inside the
drainage cell row — and the terrain is sampled at the OFFSET column, so the water still follows the
ground. A quarter of the bends leave an *oxbow*: a still crescent of 1-deep water two to four blocks beyond
the channel at the apex. *Deltas*: at every sea outlet 2–4 half-width strokes fan out ±27–45° (a hash-drawn
(6, ±k) unit vector, trig-free) for one or two cells with beds a single block deep. *Floodplains*: the dry
ground beside every surface reach (half the width beside a lone brook, the full six beside a reach that
gathered two brooks — `FlowAccum` counts SOURCES, and on a default world most rivers never merge) and
inside a delta fan, where it lies within two blocks of the water, is flagged; a river column never is. The
column phase paints the flag mud (`floodplain` row) and floods a third of it one deep (a body of the
generation-1 chain).

**Rias** are a sea-relative row: where a valley line of a ridged field crosses the shelf coast (raw ground
at most 6 above the sea), the ground drops in a V to 2–5 below the sea, ramping out at the head, so the sea
runs up the valley as a branching inlet. This is the one row that turns land into sea, and the part-1
partition test now says exactly that: a sea-relative row may drown coast land, never make new land, never
lower the sea floor. The soluble-rock belt of an underground-river world keeps its coast (with a coarse cell
of margin): a sunk reach carries the centerline's levels across its cross-section, and a V cut across it
would leave a bank with its water at the ground.

**Floating mats** are a material band (`BandKind.Mat`): one cell of mud at the water top of a pooled lake
column inside a 4–9-radius hotspot patch, written by the pre-scan before the sea fill. Nothing floats
physically — it reads as a bog island. `RiverField.TryGetPooled` exposes the pooled columns for it.

**Peat bogs** are a paint six deep (the new `peat` block — dark fibrous bog soil, texture generated, named in
all fourteen locales) across a broad region on flat ground of cool-to-cold wet wetland / glacial worlds
(boreal, tundra, swamp, ocean), with two fifths of the bog standing one deep in water. Reeds and lichen grow
on peat through `Species.LateHosts` — hosts a later generation added, deliberately NOT part of `Hosts`: the
roster's host-coverage rule reads `Hosts`, and a host that only exists on new worlds must never change which
species an older world activates (it did, in the first attempt, and moved the classic jungle golden). World
generation pools late hosts from generation 3; the server's regrow and the client's fertile-ground cue always
count them.

**Thermokarst** ponds reuse `PolygonNet` at a 46-block pitch: three plates in four of a region hold a pond
that is the plate's interior (so its outline is the Voronoi polygon), 2–4 deep (a body; the freeze pass ices
it), with a 1-high rim (an offset row) in the band just outside; the frost-polygon region is excluded so the
two cold patterns never stack.

**Flora follows a generation-3 paint.** `ColumnProfile.PaintedHost` is set when a landmark paint hits on a
generation-3 world, and the surface flora then reads the painted block as its host (like a beach): ember
blooms on a lava flow's basalt, lichen on a frost ridge's stone, reeds on peat. Never on an older world.

**A sunk reach hangs under the lowest ground of its cross-section.** Part 1 hung the passage a constant
cover under the CENTERLINE's terrain and let every band column carry those levels. On a karst world with
the stone-forest style a centerline on a pinnacle can have the floor forty blocks lower right beside it, and
the band's water would then sit above its neighbours' ground — an open hillside. The rasteriser now takes
the minimum terrain across the band and its bank ring for the roof and water levels, so every column of the
cross-section keeps its cover and its seal. Classic fields are untouched (no classic stroke is sunk).

### 13.6 Part 6 — the coast and the sea floor

Every family here is sea-relative (`WorldGenerator.CoastGen3.cs`): it needs the calibrated sea level, so it
runs as a sea-relative landmark row (last in precedence — a classic row always owns its column — and never
inside the calibration sample) or as a band / column feature resolved after calibration. Geometry is
trig-free throughout; a direction is one of eight unit vectors (the diagonal a compile-time constant) or a
hash-drawn integer vector normalised by a square root.

**The partition rule, final form.** Part 1 said a sea-relative row never changes the land/sea partition the
calibration saw. Part 5 allowed a ria to drown coast land; part 6 adds three rows that exist to make land
out of sea — a causeway islet, an atoll islet, an arch's stem — on an explicit allow-list
(`SeaRowMakesLandForTest`), and cuts that deepen the sea floor. What still holds for every row: no new land
outside the allow-list, a lifted sea column stops at one below the sea (a seamount at three), a lift only
where the sea owned the column, and no cut below the lava-table safety line (`BaseHeight − 150`).

**Sea arches** (Brandungstore): a cliff-top hotspot whose raw ground stands 6–22 above the sea with the sea
within twelve blocks in the direction of steepest descent. The *bar* is a `Cap` band 3–5 thick at the cliff
top running 9–14 blocks out over the water; the *stem* is a sea-relative row raising a 2.5-radius pillar from
the sea floor to the bar's underside. The cell roll (anchor, direction, length) is memoised in the sea-cell
memo like a seamount's.

**Blowholes** are a `geyser_vent` block on a cliff top (raw ground 5–20 above the sea, the sea within eight)
over a sealed water shaft — a second sub-surface fluid span (part 1's mechanism) from the sea line up to the
cell under the vent, shielded from the cave carver. The client's geyser VFX plays there; a shaft that is dug
into gushes, which is what a blowhole should do. `StampGeysers` places the vent by the hotspot, not the
density roll.

**Causeway islands** (Wattinseln — the honest name: a tidal island at permanent low tide) are a sea-relative
row: a shallow-sea hotspot with land within sixty blocks in the direction of steepest ascent grows an islet
12–30 across whose crown stands 2–4 above the sea, joined to the coast by a 2–3-wide sandbar at exactly one
below the sea — wadable, never dry.

**Lagoons and atolls** share `TryGetReefRing`: a ring 40–110 across on a warm `reef` world. In the shallows
(centre raw 2–12 below the sea) it is a *lagoon*: the rim raised or cut to one below the sea and painted
coral rock two deep, the interior a bowl deepening to 3–6 below, one or two passes (a 14° cone each) where
the rim stays what the floor was. In deep water (centre raw ≥ 12 below) it is an *atoll*: the same rim with
3–6 sand-dome islets 2–5 above the sea at hash-drawn bearings, the interior 8–15 below.

**Reef fields** (Korallenriffe as relief): inside a broad region mask, under shallow sea (2–14 below), the
floor rises in a ridged field by up to four but never above two below the sea, painted coral rock three
deep — and the seabed flora grows four times as dense on a coral-rock floor.

**Blue holes**: a shaft 8–18 across in the shallows, its floor 40–70 below the sea with near-vertical walls
(a quartic profile) and a lip ring raised to one below the sea around the mouth. **Submarine canyons**: from a
shelf hotspot down the steepest descent, 200–400 long, 40–80 wide, a V 30–60 deep, only ever under the sea.
**Trenches**: one great gash on a very wet world — 400–900 long, 40–70 wide, 60–120 below the surrounding
floor, only where the raw floor already lies twenty below the sea. All three respect the floor cap.

**Two new blocks** this part and the last: `peat` (part 5) and `coral_rock` (part 6), both with generated
textures (`tools/ai-assets`, bundled as raw RGBA) and names in all fourteen locales.

### 13.7 Part 7 — ice as a volume

Part 1 made the glacier tongue a paint six deep. Part 7 makes ice a VOLUME (`WorldGenerator.IceGen3.cs`).

**Glaciers** are a hotspot of their own (a massif is a find on one world in five; a glacier should not wait
for one): the tongue starts at the cell centre — its head — and runs down the steepest descent of the raw
ground (eight probes forty out, memoised per cell) for 150–400 blocks, 30–70 wide, 12–30 thick at the
crown in a lens across, ramped at the head and tapering to the snout. The offset row lifts the ground by
the ice thickness and the paint fills ice from the surface down to the old ground (part 1's paint fill),
so a cut face shows ice on rock. The tongue carries its own **crevasses** (the slits of a ridged field, a
few blocks deep) and becomes an **icefall** where the ground under it drops fifteen or more over sixteen
blocks: the ice breaks into three-block decks and the crevasses come three times as dense. **Moraines**
are the same row's other answer — a scree ridge 4–10 high along both flanks and across the snout.

**Glacier gates and ice caves** are two worm families riding the glacier's own hotspot cell: the gate is
one horizontal worm 3–5 in radius from just inside the snout 30–60 back into the ice at the old ground's
level; the caves are 3–5 segments along the tongue at half the ice thickness, radius 2–4. Their walls are
ice because the fill is ice. **Sheet caves** are a third family on ice-surface worlds (ice, glacier):
worms 4–6 segments long hanging 6–14 under the raw ground of their cell instead of off `BaseHeight`, so
they run through the crust. (The plan's meltwater sheet on the gate's floor and the river stroke out of it
are not implemented — the gate is dry.)

**Ice sheets and nunataks**: on the coldest glacial worlds (≤ −20 °C) a broad region mask caps the ground
with 10–25 of ice (an offset row plus the ice paint filling to the old ground). The massif and trough rows
precede it in the table, so a massif inside the region keeps its bare rock — the nunatak — as a matter of
row precedence alone. The cold ground patterns of parts 4 and 5 (frost polygons, thaw ponds) yield to any
ice cover (`IceCoveredAt`): their one-block heave would otherwise fire first and leave a pit in the sheet.

**Hanging valleys** ride the glacial trough's own hotspot cell and its rolled angle (the trough uses the
libm angle, so the two must share it): a side trough 80–160 long, 30–50 wide, a U 15–25 deep entering the
main trough at a right angle, shallower than the main trough's 25–45 so its floor hangs above the main
floor and ends at the trough wall.

**Icebergs** (part 1) now keep off a landing pad's footprint. The plan's `VoidBelow` probe for pads is
already there: the pad fill plugs caves under a pad to `PadFoundationDepth`; structures still do not read
the underground, which stays a known gap.

### 13.8 Part 8 — the three planet types

Every family above is gated on a tag or a temperature, never on a planet key, so a data-only type can opt
into any of them. Three new types give the new families a home where they are dense instead of a rare roll,
all with `minTerrainGeneration: 3` — the #1649 retype roll (`ApplyGenerationTypes`) already admits every
gated type whose generation the galaxy reaches, so a generation-3 galaxy retypes a share of its bodies into
them and a generation-1 galaxy never sees them (the galaxy layout stays byte-identical either way):

- **`coral_sea`** — a warm (27 °C), breathable world that is almost all shallow sea (water 0.95, `wetland`
  + `reef`, the archipelago style): reef fields, lagoons and atolls, blue holes, causeway islands, sea
  arches, meanders on the islands.
- **`icecap`** — a bitterly cold (−30 °C) glacial world (water 0.6, snow over ice, the glacial + mountains
  styles): the ice sheet with nunataks, glaciers with icefalls and moraines, ice caves and glacier gates,
  frost polygons and thaw ponds on the bare ground, icebergs off the frozen coast. Toxic air, exotic.
- **`river_lowlands`** — a mild (15 °C), breathable lowland (water 0.7, `wetland`, flats + downs): meanders
  and oxbows, deltas, floodplains, peat bogs, floating mats, rias on the coast.

Each has a name and a description in all fourteen locales (EN/DE by hand, the rest through
`tools/translate_locale.py`), a name flavour in `NameGenerator.PlanetFlavors`, and a golden group.

**What the plan asked for that this package leaves out**, for the record: the blowhole's client-side
VFX variant (the vent reuses the geyser effect as is), the meltwater sheet and river stroke out of a
glacier gate (the gate is dry), the `VoidBelow` probe for structures (pads already have a foundation),
and the `packed_ice` block (the glacier reads fine with the existing ice). The slot canyon, the arête,
the tooth row and the glacial trough still use the libm angle (`Math.Cos/Sin`, like the classic rift):
their goldens are Windows-pinned, as every trig-derived golden has been since #1503.

---

## 14. Generation 4 — the flora-roster wave, and the audit hygiene (#1715–#1724, 2026-09-09)

A read-through of the three generators (terrain, flora, fauna) against the July audit found seven of its
nine findings already fixed and left two, plus eight small ones of its own. All ten are in one package.

**Generation 4 (#1715).** `WorldDescription.CurrentTerrainGeneration` is **4**; the terrain of a
generation-4 world equals generation 3 — what changes is the flora roster's activation roll (§6): from
`BiomeThemeRosterGeneration` the preferred tags are the union of the planet theme and its biome themes.
`FloraGenerator.GenerateRoster` takes the generation; worldgen's `ResolveFlora` and the server's
`InitFlora` pass theirs. An older world keeps the planet-only roll and every species it ever grew; the
classic goldens do not move (they pin blocks, and a generation-0/1/3 roster is unchanged).

**One flora colour file (#1716).** The world's base hue — the block shader's fallback for a flora face
without a species tint, and the micro-fauna's tint — is `FloraTints.ForWorld(seed, locationId, generation)` next to the
per-species `FloraTints.For`; the server fills the environment message from it (same value as before, the
hash is the historical one; from generation 26 the mixed one, §43). The client mesher no longer puts a **farmed crop** into tint mode 1
(`TraitCultivated`): a crop carries no species tint, and the black tint fell through to the world hue —
violet berries on a violet world, the opposite of what the crop exclusion promised.

**Fauna spawner hygiene.** #1717 the fill gate and cadence read the clamped cap; #1718 the water/lava
probes read real blocks first (`TryGetFluidColumn`) and every herd member probes from its own spot;
#1719 the cave-floor and shoreline probes use no-load reads; #1720 the spawn-target round robin counts
the wild population.

**One truth each.** #1721 `FloraCatalog.Species.Solid` — the mesher derives its tall and solid sets from
the catalog (`TallKeys` / `SolidKeys`), and `FloraVarietyTests` holds `bake_leaf_alpha.py`'s `FOLIAGE`
list to it; #1722 `WorldGenerator.RosterSeedFor` — the one roster-seed formula, with a test that the
server's rosters equal the generators' output for it; #1723 `WonderFor`'s lock-free fast path holds key +
profile in one immutable slot; #1724 the column memos key on the **wrapped** column, guarded by a test that
every generation's landforms are identical across both seams (`SurfaceHeightAndChunks_AreTheSame_AcrossBothSeams`).

## 15. Generation 5 — the school club wave (#1756–#1765, 2026-09-11)

The third wave from the school club "Building Games with AI": the children's planets, creatures and plants.
`WorldDescription.CurrentTerrainGeneration` is **5** (`AuthoredContentGeneration`); the terrain of every older
type equals generation 4. Everything in the wave follows the four rules of the earlier waves — a new table row
gated on the generation, a new type gated by `minTerrainGeneration: 5`, append-only catalogs and enums, and
authored content as an overlay after the procedural roster — so every existing world is byte-identical (the
generation-0/1/3 goldens did not move; five `*-gen5` groups pin the wave).

**Four planet types** (`data/planets.json`, `minTerrainGeneration: 5`): `rainbow_sea` (Sophie: rainbow water,
islands afloat on the sea with kelp hanging from their keels, kelp forests, a seabed of sand), `flower_fields`
(Damian: flowers and nothing else, one authored creature), `scrapyard` (scrap, more ruins and factories, no
life, toxic air) and `gamer_hills` (Ben: karst caves, PC props, mountain-sized gaming gear). New optional
type fields, all no-ops by default: `seabedBlock` (every submerged sea column beyond the beach apron takes it,
`ColumnContext.SeabedId`), `underwaterForests` (kelp/seagrass stalks 8–12 tall in patches, `StampWaterFlora`),
`waterTint` (see below), `ruinsBias` / `factoriesBias` (multiply the per-body roll, caps unchanged),
`authoredCreatures` + `creatureAbundance: "authored"`, `buoyantIslands` (below).

**Islands afloat (#1757, Marcel's playtest 2026-09-11).** The first cut gave the rainbow planet SKY islands
(`floatingIslands`) and 44 % water; the children meant islands *swimming* on the water, and little land. A
`buoyantIslands` type floods 95–98 % of its terrain (`BuildCalibration`, its own quantile band — the land is
the islands, not the relief) and `GetExtraBands` adds one `BandKind.Afloat` band per mask blob
(`TryGetBuoyantIsland`): a deck 1–5 blocks above the sea level, a keel 2–9 below it, both a function of the
SEA LEVEL so every island floats at the same height; where the sea is too shallow the keel stops one cell
above the seabed (the island grounds on a shoal). The keel is written before the sea fill like the
generation-3 material bands (the biome's own ground, not the seabed sand the submerged column carries), the
deck in the above-water pass; `IslandTop`/`IslandBottom` see the band like a sky island, so the island flora
pass and the hanging kelp (#1759, now allowed to root into WATER below the keel) work unchanged. Generation
5 only: a generation-4 save of a buoyant type is byte-identical to before.

**Water colour (#1758).** `FluidTints.ForWorld(seed, locationId, planet, generation)` → (rgb, mode) is the water
counterpart of `FloraTints.ForWorld`: empty `waterTint` = the classic blue (mode 0, every existing world),
`"auto"` = a seeded blue-dominant palette pick (mode 1), `"rainbow"` = static bands by position (mode 2),
`"#rrggbb"` = fixed. The server ships `EnvironmentState.WaterTint/WaterTintMode`, `Sky.cs` sets
`_Sc_WaterTint/_Sc_WaterMode`, and the transparent shader's water branch (both subshaders) recolours by
luminance. The block `water` stays the single fluid id — the automaton, the creatures and worldgen never
learn about colour. Since Marcel's go on 2026-09-11 every type with a real water sea and an atmosphere
(25 of them, from `rocky` to `gamer_hills`; not the dry, lava or airless bodies) carries `"auto"`, and
`ForWorld` takes the SAVE's terrain generation: the colour is computed at runtime, not baked, so the gate is
what keeps a pre-generation-5 save blue. The palette stays blue-dominant (55 % classic blue, then teal, green,
yellow, violet, red). Rain follows the water (`WaterColours.cs`): the 3D drops of rain, drizzle and sleet, the
visor's beads, streaks and wet wash, and the underwater wash blend toward the world's colour (a rainbow world's
rain cycles through the hues); snow, hail, ash, sand, acid, meteors and spores keep their own look.

**Water view (#3699).** How far a diver sees is the reach at which the underwater murk closes in fully
(`Client.Core/UnderwaterView.FarFor`, read by `Sky.Mist`). By default the world's air stands in for the water's
clarity (about 12 m in the soupiest air … 23 m in the clearest); the optional type field `waterView` (metres, clamped to
4–64) names the water's own view instead — `ocean` and `rainbow_sea` see 30 m, so the Grand Technicians' sunken
ruins (CIVILIZATIONS.md) can be read from their tank. Ressaw and the red fluid keep their short 7 m. Purely visual
and client-side: existing worlds see further at once.

**Hanging flora (#1759).** `FloraCatalog.Species.Hanging` — the plant roots in the block ABOVE. The roster
activates `flora_hangkelp` on generation-5 worlds only (`MinGeneration`), worldgen places it at
`ColumnProfile.IslandBottom − 1` in patches, the server's `IsValidFloraHost` and regrow read the host above
for hanging ids, and the mesher's `AddCrossPlant` mirrors the rosette (root at the top, V flipped, skylight
from below, `TraitHangingFlora`).

**Species of a later wave (`MinGeneration`).** A catalog species appended for generation 5 draws its
roll like every other (the rng stream is untouched) but stays inactive on an older world, and it is never
the pick that covers a bare host there. The strict `floral` theme (`Theme.Strict`) activates only species
carrying its preferred tag (`FloraTag.Floral`, added to the five flower species — no older theme prefers
it, so no older roster moves) and covers only the surfaces the planet actually has.

**Authored species (#1763).** `data/creatures.json` → `GameContent.AuthoredCreatures`; a type names them in
`authoredCreatures`. `CreatureGenerator.GenerateRoster(planet, seed, generation, authored)` appends them after
the procedural slots on a generation-5 world as `au_<key>` (sub-seed salted with the key, the name's second
word coined per world: "Leni Tarak"). New `CreatureSpecies` traits: `BiomeSurfaces` + `BiomeExclusive` (a
hard rule against the ground under the animal's feet, real blocks first, the generator's biome surface where
no chunk is loaded — `OnExclusiveGround`), `Hide` (a named hide tile, `NetCreature.Hide`), `AngeredByMining`
and `GiftsWhenCalm`. Leni rides on `glacier`, `icecap`, `frozen_ocean` and `boreal`; the flowerling is the
flower fields' only species (`CreatureBodyPlan.Floral`: a petal ring around the head, a grin while calm, a
toothed maw while hostile — the view rebuilds the body on the hostility flip).

**Coat variants (#3972).** A record may list `coats`: `[{ "weight": 3, "bodyRgb": …, "bellyRgb": …, "pattern":
"Tabby", "patternRgb": …, "hide": "fur" }, …]` — the coats the species comes in (a cat: black, grey tabby, ginger
tabby, …). Empty on every record so far, which keeps the designed colours. Each animal carries its own `AnimalSeed`
(`CombatEntity`, from its entity id; a pen animal from its pen and place, a village or keeper's pet from its owner, a
companion from `TamedCreature.AnimalSeed`, which taming copies like the size); `CoatVariants.Pick` chooses its coat by
weight and `CoatVariants.MaskVariant` one of four mask layouts from the same seed. The server sends the picked coat's
colours on `ColorRgb`/`BellyRgb`, its hide on `Hide` and its pattern on `NetCreature.CoatPattern` / `CoatPatternRgb` /
`CoatMask` (additive fields; `NetCreature.AnimalSeed` too); the client's `CreatureLookResolver` wears it as sent. Pattern
names are the client's `CoatPattern` names, hide names the hide tiles (`CreatureLookNames`, shared, checked at content
load — an unknown name or a weight below 1 fails the load).

**The flowerling's rules (#1760, `GameServerFlowerling.cs`).** Every block break is reported to
`CreaturesOnBlockBroken`: a mining-angered species within 16 blocks WITH line of sight takes a 60 s grudge
(`ProvokeTimer`; the species is Territorial, so the provoked path hunts and bites with its own damage).
`TickCalmGifts` (1 Hz): a calm individual with a player within 3 blocks whose last break on this world is
older than 120 s spills berries ×1–2 (60 %) or a stone / log / iron / copper block, once per 45 s, and the
player is told (`srv.flowerling.gift`).

**Blocks and props.** 14 blocks (`scrap_pile`, `scrap_metal`, `broken_machine`, `rusted_panel` with a
`randomDrops` table — `WeightedDrop.Draw` hashes the cell and the seed, so a re-placed block never yields
twice; `gaming_pc/monitor/keyboard/mouse` placeable but never craftable; `paul_stem/leaf/petals` with fixed
colours outside the flora tint; `flora_sunblossom`, `flora_tulip`, `flora_hangkelp`). Eight prop rows at the
table's tail (`scrap-heap`, `wreck-hull`, `girder` on the scrap tag; the same three as `stray-*` on every
other solid-ground world at a fortieth of the density; `desk-setup`, `pc-heap`, `pc-tower` on the gaming tag).
The Paul flower is the `giant-paul` row of `GiantFloraKinds` (stem 6–10, four leaf slabs, a petal crown;
generation 5). The gaming landmarks are four `LandmarkKinds` rows in `WorldGenerator.SchoolWaveGen5.cs`
(`giant-monitor` slab 52–82 × 36–43, `giant-keyboard` plateau with key bumps, `giant-mouse` dome with a cable
ridge, `giant-pc` box 20–26 × 14–18 × 44–59 with a glass side panel and a glowing RGB strip), painted with the
gaming blocks down to the ground. Marcel's playtest (2026-09-11, "zu viel Natur … Gaming-PCs, und das oft")
moved the hotspot cells from 2 400 blocks at 60 % to **720 blocks at 90 %** — several of each family per
world — added the tower row and the house-sized `pc-tower` prop, and cut the type's flora to 0.03 / trees
to 0.0015. The atlas is **32 × 32** tiles (`AtlasBands.Cols/Rows` in `Client.Core`, mirrored by
`BlockTextureAtlas.Cols/Rows`); since #1952 only the first band belongs to blocks — block ids stay below
`GameContent.AtlasTileCapacity` (= `AtlasBands.BlockEnd`; 400 then, 512 since #4268), the rest holds extra,
animation and derived tiles.


## 16. Generation 6 — the new kinds wave (#1778–#1783, 2026-09-11)

Marcel's idea list after the fauna architecture analysis: rays under water and in the sky, fish that live in
the air, multi-headed, multi-winged and multi-finned bodies, and giant trees. Shipped as **terrain generation
6**; the terrain of every older type equals generation 5.

**The discipline.** Every roll of the wave sits at the END of `CreatureGenerator.MakeSpecies`
(`ApplyNewKinds`, after the body plans, the social roll, the voice seed, the fins derivation and the hover
altitude) and runs only when the save's generation is ≥ `WorldDescription.NewKindsGeneration` (6). A
generation-5 roster is therefore bit-for-bit the classic two-argument roster (`CreatureNewKindsTests`
serialises both). The diversity re-draw (`EnsureHabitatDiversity`) passes the generation through, so a
re-drawn niche slot rolls the wave too. Nothing is persisted: the roster is re-derived on every start, and a
companion snapshot carries the three counts (`CreatureSpecies.Clone`).

**Generation 10 — the arachnid (#2009).** The same discipline once more: the arachnid roll is the very last
draw of `MakeSpecies` (after `ApplyNewKinds`) and runs only when the save's generation is ≥
`WorldDescription.ArachnidGeneration` (10). Because nothing reads the RNG after it, a generation-10 roster
equals its generation-9 self field for field except in the slots that became arachnids
(`CreatureArachnidTests.TheWaveGatesOnGenerationTen…` serialises both). The plan resets what generation 6 may
already have rolled for the slot (a hydra's heads, a wing pair) and re-rolls the gait and the group size for
the new body. There is no terrain change in this wave, so a seed still lands on the planet type it did
before. The server's rules for the body — `CreatureBodyHeight` (Size × 0.8, three cells, instead of the upright
Size × 1.8), the titan's despawn leash, the Sreekmakra's disguise list, the lurk (`ArachnidRules.LurkRange` 6:
motionless until a player is that close, then provoked — a territorial one hunts like an aggressor for the
provoke window, a hunter starts its chase) — read the pure statics in `ArachnidRules`, as do the client and
the tests. `/arachnid` (admin) places the roster's arachnid near the player, rolling one into the roster first
(`CreatureGenerator.GenerateArachnid`) on a world that did not draw the plan.

**Roll order inside the wave.** Body first: a standard-plan Air or Water species becomes a **ray** with
20 % (`ApplyRayPlan`); a standard-plan Air species that stayed an air animal becomes an **air fish** with 25 %
(`ApplyAirFish`). Then the counts for whatever body came out: **heads** (standard ground bodies 92/6/2 for
1/2/3, titans 80/15/5 — the hydra; never a medusa, a ray or the flowerling), **wing pairs** (winged Air
72/20/8, winged ground gliders 90/10; never on a ray, whose wings are its body), then the fins are re-derived
for the body (`CreatureMotion.FinsFor`) and **fin pairs** rolled for the legless finned ones (60/30/10).

**The ray (#1778).** `CreatureBodyPlan.Ray`: legs 0, wings, no fins (the plan is excluded from `FinsFor`
like the medusa), no tentacles or gas sac, 1–2 segments, a tail, size 1.2–3, passive / skittish /
territorial (never a hunter), speed 1.2–2.6. In water: `LocoStyle` Drifter or Schooler, motion class
Swimmer, and `CreatureMotion.IsBottomDweller` → `WaterColumnY(bottom: true)` keeps it in a low band just
above the sea bed. In the air: `LocoStyle.Glider`, and the class **between hoverer and flier** —
`CreatureMotion.IsSkyGlider` → `MotionClass.Hoverer` (it never lands, never runs the perch state machine,
never folds anything up), but the hoverer branch eases at `SkyGliderEaseRate` (3.5 blocks/s instead of the
gas sac's 2) and the Glider profile's vertical amplitude gives it real swoops. The client
(`CreatureMotion.IsSkyGliderBody` from the wire fields) pitches a sky glider into its vertical motion and
banks it into turns like a flier; a water ray is the only swimmer that banks. Rig: `CreatureBuilder.BuildRay`
— a flat disc, each wing a chain of three panels along the span, a five-link whip tail, eyes on the top
surface, the species' horns as cephalic lobes; `CreatureAnimator.PoseRayWings` runs a travelling wave along
each side (root panel leads, each panel outboard lags 0.9 rad, 1.4 Hz in water / 1.8 Hz in the sky, wider on
the move), and the body's fish-weave is damped to a quarter.

**The air fish (#1779).** A fish that lives in the air like a bird — not a leaping fish: `ApplyAirFish`
sets legs 0, no wings, a tail, `LocoStyle.Glider`, and `CreatureMotion.IsAirFish` (Air ∧ legless ∧ neither
medusa nor ray) makes `FinsFor` true — safe for every older world because no older Air species is legless.
It is a sky glider too (hoverer class, glider ease, pitch and banking); the client sculls its fins in the air
(`PoseFins`: 2.2 Hz and three quarters of the water amplitude, never folded) and gives it the swimmer's body
weave (`RigDescription.Aquatic`). It spawns wherever an Air species spawns.

**Heads (#1780).** `CreatureSpecies.Heads` / `NetCreature.Heads` / `AuthoredCreature.Heads`. The standard
builder places the heads side by side at the body front, each with its own eyes, jaw and horns; the titan
builder grows one neck chain per head, fanned ±24° and offset across the shoulders (`_neckChain` collects
every segment, so the graze gesture still bends every neck). `RigDescription.Heads[]` / `Jaws[]`; the animator
breathes and gestures each head on its own phase (the others a beat behind the first), only the first head
carries the gaze (the others follow a third of it and glance about on their own), and a vocalisation opens
one jaw at a time — the heads take turns (`_jawOpenHead`).

**Wing pairs (#1781).** `WingPairs`; `AddWings(pairs, zSpan)` spreads the pairs along the torso like the leg
rows (each a little narrower and shorter toward the rear), `WingRig.Row/Rows`; `PoseWings` lags each row (two
pairs π apart like a dragonfly's, three a rear-to-front wave) and beats 30 % faster per extra pair (the
insect read). The perch fold already loops every wing.

**Fin pairs (#1782).** `FinPairs`; the fins are a typed rig now (`FinRig { Pivot, Kind, Side, Row }` —
Pectoral / Caudal / Dorsal) instead of an index-typed array. Pairs sit along the flanks between the head and
the hips, shrinking toward the rear, sculling with a 0.8 rad lag per row; a three-paired body carries a second,
smaller dorsal toward the tail.

**Giant trees (#1783).** `WorldGenerator.GiantTrees.cs`, a pass of its own called after the giant flora in
`Generate`'s chunk passes (`StampChunkPasses`) on a generation-6 world with trees. NOT a `TreeKind`: `StampTrees`
is bounded by its 4-cell margin and the 18-cell `MaxStampRise` every stacked chunk relies on for its skip test; the
giant pass has its own `GiantTreeMargin = 16` and `GiantTreeRise = 64`. Per column: a `Noise.Value01` roll against
`GiantTreeDensity = 0.0007` rejects 99.93 % of the margin columns before anything else runs (the #1527
first-reject), then the forest mask must exceed 0.62 (landmarks of the deep woods only — about one tree per
38×38 inside a wood), the biome must grow trees, the theme's palette decides the shape (`GiantShapeFor`:
conifer → giant conifer, jungle → giant jungle tree, broadleaf → giant broadleaf; desert / ashen / fungal /
crystal / floral grow none), then the tree line, the sea, ponds / rivers / beaches and the earthy-ground rule
exactly as for ordinary trees. Size 3–5 (the sum of two noise reads, bell-shaped), the trunk rounds from it
(3×3 to 5×5), and the footprint's surfaces may not step more than 4 — the trunk roots from the LOWEST of
them, overwriting, so it grows out of the slope instead of floating. Shapes: broadleaf 21–35 high, 4–6
radial branches at 55–76 % height each ending in a leaf ball, a domed hollow crown radius 8–13; conifer
27–45 high, a hollow cone of tiers (every third layer full) radius 7–11 tapering to a spike, short branches in
the lower tiers; jungle 30–50 high on buttress roots, 5–6 long high branches, a wide flat hollow canopy radius
9–15. Branches and leaves only fill air; the crown is a shell (`GiantCrownShell`) so the grove floor keeps its
light and the mesher does not carry thousands of hidden cubes. Own blocks `giant_log` (drops two `wood_log`)
and `giant_leaves` (foliage, one of the `TreeFoliage` crown keys: the mesher's leaf cutout, the per-world leaf hue,
the flier canopy rule, the walk-through rule — no collider since #2184, so the player walks through every crown
while the `giant_log` trunk and branches stay solid — the settlement vegetation clear, the leaf-alpha bake) and an own species
`TreeGenerator.GenerateGiant` (`tr1`, own salt) the scanner reaches through `TreeSpeciesForBlock`, which is a
per-block map now. Tests: `GiantTreeTests`.

**Watch items.** Structures still never look at stamps (a settlement may sit under a giant crown — the same
class as the open "structures never read caves" item); a felled giant is a few hundred logs.

## 17. Generation 7 — the city world (#1793, 2026-09-12)

Justus's idea from an F1 report: a rare lava desert with ONE gigantic city, cool inside its walls, guarded by
friendly machines of the "G.D.S." — letters nobody in the game explains. Everything about the planet is data;
the city is a new composer; the guardians are settlement NPCs with a look of their own.

**The type.** `gds_desert` in `data/planets.json`: `minTerrainGeneration 7`, `exotic`, `spawnWeight 1` (about
one planet in three or four galaxies; the exotic-worlds slider scales it), `terrainTags volcanic/buttes/wind`,
sand over sandstone, `waterAbundance 0` + `lavaAbundance 0.35` (a lava sea and the volcanic lava rivers), no
flora, no fauna, breathable but 55 °C. `ruinsBias`/`factoriesBias 0`. Two new fields: `cityWorld: "gds"`
routes the settlement stamp to the composer; `npcOutfits` (RRGGBB list) dresses every civilian from the
planet's wardrobe instead of the trade palette (`PlanetType.NpcOutfitRgb`, parsed at content load).
`CurrentTerrainGeneration` is 7 (`CityWorldsGeneration`); older galaxies never roll the type.

**The composer** (`WorldGeneration/CityGenerator.cs`). A 7×7 grid of 32×32 modules with 4-wide streets =
256 blocks a side, returned as ONE `SettlementStructure` (tier `metropolis`) so the ordinary stamper does the
carve, the shelf seat, the markers, the doors, the boards and the residents. Module roles by grid position
(`RoleAt`): the centre is the landing plaza (steel paving, eight lamp posts, four guard posts around the pad),
the inner ring holds two markets (vendors, the mission board, glass-canopied stalls), the hall (14-wide, a red
crown) and gardens, every third outer module is a garden (grass, an 8×8 pool, six trees, ferns), the corners
are 14-tall watch towers, the rest is housing (3×3 plots on the settlement generator's stride, one to three
storeys, `StampBuilding` reused). Walls are `iron_wall` tinted per cell — purple (`0x3A1F5C`) or red
(`0x8A1C24`) per house — the perimeter wall is purple with a red band and four gates on the axis streets, with
guard posts inside and ON the footprint rim outside the gates. Open zones (the pad ring, the wreck crash site
at pad 0 − 56/+56) are handed in as rectangles the composer leaves as paved ground; a module they intersect
becomes an open square. Deterministic from the body seed.

**The stamp** (`GameServerCityPlaces.StampCityWorld`). A city world skips the hospitality roll entirely:
one settlement, centred on landing pad 0, `GroundY` = the pad's ground, seat `shelf`, pinned as settlement 0
with template `city:gds`; `CommitSettlements` (phases B–D, shared with the roll) does the rest. The footprint
is kept on `LoadedWorld.CityFootprint`. Since #3980 this is "the G.D.S. world has one **city place** at pad 0"
(`GdsCityPlace`): a `CityPlace` (centre as a given seat, theme `gds`, the settlement seed, grid 7, the pad ring and the
crash site as open zones) stamped through `StampCityPlaces`, the one path for every composed G.D.S.-style city — several
places per world, each under its own settlement index, are possible. Earth's nine metropolises (#3983) are city places too,
laid out on the land and stored as overlays ([MAP_PLANETS.md](MAP_PLANETS.md) §8). `CityGenerator.Generate`
takes the place's theme (its rng lane `city:<theme>`) and its layout (the grid), the defaults composing exactly as before
([STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §4).

**Cool rooms** (`TemperatureSystem.InCityShelter`). Inside the footprint AND `RoofedAt` → the effective
temperature is `CityComfortC` = 22 °C. Streets, gardens and the plaza stay desert-hot. No climate physics.

**Lit rooms** (#1808). `StampBuilding` takes an optional `ceilingLight`: a light block set INTO the deck above
every storey — the centre cell of a room up to nine wide, a quarter-point 2×2 grid over a wider one
(`CeilingLightCells`). Set into the deck rather than hung under it, the roof stays a solid cover for
`RoofedAt` and nothing pokes into the walkway. The city passes the warm strip light for every house, shop and
the hall; the towers get a light in the roof over the shaft and one in each outer wall at both red bands.
`CityGenerator.Set` drops the tint of a cell it overwrites with a non-tint block, so a light in a purple deck
is not purple. Ordinary settlements pass nothing and are unchanged.

**The G.D.S.** Marker `guard_post` → NPC role `guardian`: always a machine, chassis `0x3A1F5C`, plating
`0x4B2A78`, legs `0x2C1746`, `NetNpc.Look = "gds_guard"` (additive), `GuardianLeash` 14 blocks so they walk a
beat; the client draws a red stripe band on the chest and the abdomen and swaps the pupils for self-lit red
(`PlayerAvatar.SetGuardianLook`). They never fight — there is no faction model, by design. `dialogs.json`
gained `planetTypes`; the two G.D.S. dialogues are offered on `gds_desert` only and come first in the file so
they win over the generic settler line. The LLM greeting persona for guardians is one fixed voice that never
explains the letters. VEGA: `vega.hint.world.gds` on landing; name syllables share the desert flavour;
ambience uses the desert track.

**Tests.** `CityWorldTests`: the type is data-complete and gen-7-gated; the composer is deterministic, keeps
the open zones clear, stands the wall and opens the gate, places every role and enough markers; a server on
the type stamps exactly one metropolis around pad 0, spawns guardians in the look and civilians in the
wardrobe, shelters a settler at home but not a guard on the plaza, and serves the G.D.S. lines — and a jungle
world does none of it.

**Watch items.** Hand-authored modules (`settlement_templates.json` with `planetTypes` + a role) are the
intended next step and are not wired yet; bandit camps and monuments still place by their own rules and may
seat near the walls; the wreck stamps into its open square as before.

## 18. Modular structure kits (#1871–#1878, 2026-09-13)

Stations, villages and cities can be composed from **kits** — sets of editor modules that dock (stations) or fill the
plots and districts (settlements, cities); the contract, the composer and the pins are documented in
[STATION_SETTLEMENT_EDITOR.md §3c](STATION_SETTLEMENT_EDITOR.md). What matters for world generation:

- **Selection.** A fresh station or settlement draws from ONE joint random table of the tier's complete templates
  (non-`pinOnly`) and kits, weighted (`StationTemplateUse` / `SettlementTemplateUse` = Off keeps the procedural
  generator only). The draw uses a lane of its own (`RngFor(instSeed, "kitpick")`, `roll` for stations after the legacy
  roll), so the per-instance stream that decides `ruined` and the island wish is the same at the stamp and on replay.
- **Pins.** Stations: `WorldMetadata.StationTemplates[id] = "kit:<key>"` + `StationKits[id]` (module, origin, turns).
  Settlements / the city: `StructurePlacementRecord.Kit`, `KitLayout` (the grid), `Composition` (module per slot),
  `Modules = 2`. A replay never consults the kit or the pool order again; a pinned module that vanished falls back to
  a procedural building with a warning (never remove a shipped module — the #1115 rule).
- **Legacy.** Records with `Modules ≤ 1` and pre-record worlds replay exactly as before; a record with `Modules = 1`
  and no composition freezes its current picks on the first load after #1872 — with the historical module roll its
  blocks were stamped with (`legacyModuleRoll`, #2690), while a fresh composition records the mixed roll.
- **Far tiles (#1871).** `LoadEditColumnTops` pins the SQLite join order (`CROSS JOIN`) and tile builds are paced by
  `FarTerrainSystem.ServeFarTiles` (4 ms per tick) — a built-up world no longer stalls the tick after a join.

### 18.1 Settlements and cities from modules (#1884–#1891, 2026-09-14)

- **Selection = the template share (#1888).** A fresh settlement tosses a coin at `SettlementTemplateUse.Probability()`
  on its `kitpick` lane: heads → a complete template of the tier by weight, tails → a kit by weight
  (`GameServer.PickTemplateOrKit`; a tier without kits takes a template, one without templates a kit). Stations use the
  legacy coin `legacyHit` the same way. Pin-only templates and kits never enter the tables.
- **Modular kits (#1886).** `hamlet/village/town/city_modular_1/2`: plot stride 10, building 8, storeys 1 / 1 / 2 / 3,
  modules only; market and notice house required, tavern (village and up) and workshop (town and up) required, houses
  weighted. `city_gds_modular_1` fills every non-plaza district of the G.D.S. map. The `*_default_1` kits of #1876 are
  pin-only.
- **Materials (#1885).** Block cells may name `@wall @accent @roof @floor @path`; `SettlementGenerator.Generate` resolves
  them with `ModuleMaterials.ForSettlement(tier, surface, alien)` — the same object its procedural buildings read their
  wall, accent and path from — `FromTemplate` with the placement's surface, `CityGenerator` with `ForCity`.
- **Inhabitants.** Kit assignment only takes modules whose `Style` matches the settlement's inhabitant roll; replays
  read the pinned composition and never re-check.
- **Revision 1 grids.** `SettlementLayoutSpec` serializes a seventh field `Revision` for fresh kit layouts: the central
  plaza only stamps when its 3 × 3 is clear of buildings and the doorside garden patches never land inside a building
  (both draws are consumed either way). Six-field layouts (#1876 records) replay unchanged.
- **Furnishing.** `FurnishAuthoredRooms` treats the gap of an interior doorway (a door marker with floor on both sides) as
  wall for the flood and reserves floor cells at the edge of a stairwell. Entrances at a template's edge are unaffected.

## 19. Generation 8 — lava pads (2026-09)

`WorldDescription.CurrentTerrainGeneration` is **8**. Worlds of an older generation keep their terrain and their landing
pads bit for bit; generation 8 changes where and how pads meet lava and adds the Titas and Valuma planet types (sections
below).

**Lava pads (`LavaPadsGeneration = 8`, "landed in the lava", 2026-09-15).** Before, the pad dry test sampled five points
(centre + four rim points) against `IsSurfaceWater || IsSurfaceLava`, and `IsSurfaceLava` only knew volcano craters and a
lava *sea*; lava rivers, caldera / shield lakes and gen-3 flows counted as dry. A wet lava pad never got an islet
(`SeaIsWater`), so `FlattenLandingPads` sheared a radius-8 air cylinder into the melt — dormant generated lava stands as
walls until the first mined block wakes it. A probe over twelve `ashen_ocean` seeds found 1–10 of 12–16 pads per world in
lava.

- **Dry test (`LandingPadSearch.FootprintWetGen8`).** Thirteen samples (centre, 4 rim, 4 diagonal rim, 4 half-way) against water
  (`IsSurfaceWater`, `SurfaceGen1WaterDepth`) and every lava body (`TryGetLavaSurface`).
- **Decision (`DecidePad`).** A pad still over lava after the nudge (`FootprintLava`: any sample, highest melt top)
  becomes a **lava islet** at `max(lavaTop + IsletRise, ground median)`, whatever the depth — never a shaft.
- **Shape (`LandingPadFlatten.Molten`).** The plateau/slope islet of #1620, but basalt through and through (a granular
  beach sinks into woken lava), filling lava cells as well as sea/water, and without flora tufts. The far-terrain pad
  packing carries `2` in the islet slot for a lava islet (older peers read it as an islet).
- **Older saves.** Pads are re-derived, never persisted, so their positions stay. A pad over lava is flagged
  `LandingPad.Molten` (all generations): `PadRank` 3 (after seabed), an explicit `TryClaimPad` is refused with
  `srv.land.pad_lava` while a non-lava pad is free, `RestoreLandingPad` releases it on load when a better pad is free —
  `PlaceLandedShip` then parks the ship there and `LeaveMoltenPad` moves a player saved aboard or over the old footprint to
  the new heal tank. `NetLandingPad.Lava` (appended) paints the chooser marker orange-red with a "lava!" caption; VEGA
  has a `lava_pad` hint for the case where every other pad was taken.
- Tests: `LandingPadTests.LavaWorld_NewWorlds_RaiseABasaltIsletOverLava_NeverAShaftInIt`,
  `LavaWorld_AnOldSave_KeepsItsPads_ButRefusesAndLeavesTheLavaOnes`, `PadPreference_ALavaPadRanksBelowEveryOtherKind`.

## 20. Generation 8 — Titas (2026-09, Justus' player report)

A frozen planet that exists **at most once per galaxy**: ten blocks of snow over yellow sulfur stone, toxic yellow water
under five blocks of ice, volcanic hot zones, leafless dead forests, abandoned SPS research stations and very many planet
machines. The type (`titas`, `minTerrainGeneration` 8, exotic, spawn weight 1) is data; every behaviour sits behind a
`PlanetType` field that defaults to its classic no-op and is read on generation-8 worlds only
(`WorldDescription.ExtremePlanetsGeneration`), so every other type stays bit-identical (the goldens did not move).

- **Once per galaxy + fixed name.** `PlanetType.OncePerGalaxy`: `UniverseGenerator.ApplyGenerationTypes` keeps the first
  roll of such a type on a planet of the ORIGINAL systems (the retype pass already skips the start system); any other roll
  — a second body, a moon, a system a growing galaxy appended — re-picks from the table without once-types, with the same
  hash, so the draw stays deterministic. `PlanetType.FixedName`: `UniverseGenerator.ApplyFixedNames` (server, after the
  per-save type pins) renames the body "Titas" with `RenameWithMoons`. `planet.titas.name` is "Titas" in all 14 locales.
- **Snow blanket (`SnowCoverDepth` 10).** `ComputeColumn` replaces the altitude snow/ice pass: a dry column that is not a
  beach and not hot takes the surface block (snow) for `ColumnProfile.CoverDepth` cells, then the biome's sub-surface
  (sulfur stone — a generation-1 scree/soil paint under the blanket is reset to it); `EffSurfaceDepth` grows by the
  blanket. The y-loop writes `depth < coverDepth ? surface : sub` (`coverDepth` 1 = the classic top cell). Submerged
  beds show the rock. No ice ground.
- **Fixed ice sheet (`IceSheetDepth` 5).** `WorldCalibration.FixedIceSheet`; `IceSheetThickness` returns
  `min(5, depth)` (0 in a hot zone) — the one function the column fill and every water query share, so
  `SurfaceIceThickness`, `TryGetWaterSurface` (liquid top = sea − 5) and `IsSurfaceWater` (a ≥ 3 sheet is land) agree.
- **Hot zones (`HotZoneShare` 0.15, `Biome.HotZone`, `Biome.Temperature` 100).** Calibration step 7 samples a broad region
  field (`HotZoneField`, FBM scale 150) on the height grid and keeps the `1 − share` quantile as `HotThreshold`; the
  resolved hot biome index and the cool indices are stored. `BiomeIndex` returns the hot biome where the field is at or
  above the threshold and spreads the classic altitude mix over the cool biomes elsewhere (`ClassicBiomeIndex`). A hot
  column never snows or freezes; its upland ponds hold **lava** (`ComputeColumn`, and the fluid queries:
  `TryGetRawWaterColumn`/`IsSurfaceWater` skip them, `TryGetLavaSurface` reports them). `IsHotZoneAt` is public — the
  server's temperature reads +100 °C there.
- **Dead forests (`DeadForests`).** `StampTrees` forces `TreeKind.Dead`, ignores the tree line and the ground rule (snow,
  rock and beach carry snags) and skips hot zones. The `ashen` theme keeps the density low.
- **Water life (`MaxAquaticSpecies` 1).** `CreatureGenerator.CapAquaticSpecies` re-draws every water/amphibian species
  past the cap as a land species from a salted seed.
- **Structure whitelist (`RestrictStructures`, `AllowedStructures` = `sps_labs`, `net_fragments`).** Worldgen props that
  someone built (monolith, stone circle, wall fragment, buried pillar) are off; the server stamps no settlement, ruin,
  bandit camp, monument, factory, wreck, vault, data cube, chest or unique site (`UniqueSiteBodyId` skips restricted
  types), only net fragments and the SPS labs.
- **SPS research stations (`SpsLabGenerator`, `GameServerSpsLabs`).** 3–6 per world, placed like bandit camps (placement
  records `spslab`, voxels once, instances re-derived): a 33×33 compound — the lab (consoles, a `factory_terminal` with a
  `data_terminal` marker → the lore site `sps_lab`, 3 texts), a store room, sometimes a generator shed; rusted walls with
  holes, a concrete ship pad with red corner lamps and a helicopter pad with its "H". `sps_cache` loot: circuit boards,
  energy cells, cables, rusted panels, data fragments, rarely an access code. Inside a roofed module (`InSpsLab`): no air
  and −90 °C. A machine spawning for a player within 96 blocks of a lab appears 20–32 blocks around it. An Archive
  Guardian (#4448) keeps a post near the compound's middle — runtime state, not generation ([GUARDIAN_VARIANTS.md](GUARDIAN_VARIANTS.md) §4a).
  **Dry land under the open sky (#2696).** The frozen sea's ice sheet (≥ 3 thick) reads as land to the classic wet gate
  (`IsSurfaceWater` — a ship may land on it), so the search used to seat many labs on the seabed under the ice: the pad
  lay under ice and water, `RoofedAt` saw a roof (no air, −90 °C on the open pad) and the compound was hard to reach.
  The lab search now passes `SeekSeat` a `seatOk` test (`SpsLabSeatOpen`), asked of ring 1's
  first-fit hit and of every would-be winner of the ranked rings: a ground seat only (flat / slope / shelf — never
  stilts, lava or island), the floor at or above the sea level (the ice top), no water, ice or lava on any footprint
  sample or open column (`SpsLabGenerator.OpenColumns`: both pads and the cell before each doorway), no band over an
  open column, and every open column's natural ground within the stamper's carve (`SettlementClearHeight`, shared with
  `StampSettlementBlocks`). A body with too few such sites gets fewer labs (the instance records a skip and the stamp
  report warns) instead of a sunken one; across Titas seeds 70–100 every rolled lab still found a site (134 of 134).
  Only new placements ask: a pinned `spslab` record keeps its lab where it stands, so old saves don't move. From terrain
  generation 27 every structure search counts sea ice as wet (#2738, §44), so the same failure is gone for the other
  kinds too; the lab keeps its own, stricter test (open columns, no stilts) on top.
- **Machines (`EnemyDensity` 2.5).** `PlanetEnemyCap` × 2.5 (Normal: 5 per player).
- **Survival (server).** `ExposureMinutesCold` 40 / `ExposureMinutesHot` 30 replace the suit-energy drain with an
  exposure meter (`PlayerState.Exposure`, `PlayerStateUpdate.Exposure/ExposureActive/ExposureHot`, HUD row "Cold / Heat
  protection"): fills outside (half speed under a roof or in a lab), drains in base air, near a campfire or deep
  underground (60 s from full), resets aboard ship or station. Liners ×1.25/×1.5/×2, hazard tier Light ×1.5 / Hard ×0.75,
  Off exempt. At full: rising damage (0.5 HP/s + 0.1 per second, ≤ 3) and no regeneration; death lines
  `srv.death.froze` / `srv.death.burned`. VEGA warns at 50/75/90 % (`vega.sys.exposure_*`). **Toxic water**
  (`WaterDamagePerSecond` 2): feet or head in water for more than 3 s hurts and stops regeneration
  (`srv.death.toxic_water`, `vega.hint.toxic_water`); the ice on top is safe.
- New block `sulfur_stone` (drops stone + a 1-in-5 sulfur ore, texture via the OpenAI script).
- Tests: `TitasWorldTests` (data, once per galaxy + name, snow blanket, ice sheet, hot zones + lava ponds, dead trees +
  water-life cap, generation gate), `TitasSurvivalTests` (meter pace, liners/tier, full-meter damage, toxic water, labs +
  machine cap), `SpsLabPlacementTests` (open columns roofless in every layout, every lab of four formerly sunken worlds
  on dry ground with nothing over its open columns, a pinned record under the ice keeps its lab), golden `titas-gen8`.

## 21. Generation 8 — Valuma and the Sreekmakra (2026-09, Justus' player report)

A rare (spawn weight 1, not unique), peaceful-looking world of wide flat grass plains with one shapeshifter hidden among
its animals. Justus' text was cut at 1500 characters; this is the known part (the rest is to be asked).

- **Terrain (`CalmTerrain`).** `WorldGenerator.CalmTerrain(planet)` (generation 8 only) switches off volcanoes
  (`HasVolcanoes`), massifs and rifts (`HasMassifs`), the escarpment (`HasEscarpment`) and every regime
  (`RegimeGround` → no tilt, steps or equator ridge). The row itself is `flats`/`downs`, amplitude 6, scale 72, very few
  trees (0.004), flowers and grass.
- **Fauna (`PeacefulFauna`).** `CreatureGenerator.MakePeaceful` turns every ROLLED species passive or skittish with no
  bite (roster `many`); authored species are appended after it, so the Sreekmakra keeps its own temper.
- **Structures.** `RestrictStructures` with only `net_fragments`: no settlements, ruins, camps, wrecks, vaults, cubes,
  chests, unique sites, and no built worldgen props (see §20).
- **The Sreekmakra (`data/creatures.json` `sreekmakra`, `GameServerSreekmakra`).** One per world of a type that lists it
  (`SreekmakraState` on the loaded world): it never spawns through `TrySpawnCreatureNear`; `TickSreekmakra` (1 Hz) places
  it 40–60 blocks from a player on foot, disguised as a rolled land species (no titans), with 3× that animal's health and
  its own drop (crystal ×4). Every 150–240 s while nobody is within 24 blocks it takes another shape (`TakeShape` resets
  health, temper and locomotion). A player killing an animal of the shape it wears, or hitting it, becomes its target
  (`OnCreatureKilled` — called from the player, sentry and fire kill paths — and `OnSreekmakraHit`): it hunts in that
  shape (`MoveCreatures` aggressor, the shape's speed ×1.5, bite = the shape's or 4.5, ×1.5) until the player leaves or
  it dies. At zero health the disguise breaks (`RevealSreekmakra`: true form, 90 HP, bite 7 ×1.5); defeating the true
  form writes the Codex entry `creature:au_sreekmakra` for everyone within 64 blocks, counts `defeat:sreekmakra`
  (achievement `sreekmakra`) and sets `WorldMetadata.SreekmakraBackAt` three in-game days ahead. With planet enemies off
  it only reveals itself, flees for 25 s and vanishes for a day. It cannot be tamed; hostile-scan missions ignore it.
  **Scanner:** a scan of its current species while it is the nearest such animal within 24 blocks reads
  `ui.scan.threat.anomaly` (+ trait `ui.scan.disguise`). **Client:** `CreatureView` rebuilds body and voice when a
  creature's `SpeciesId` changes, with a puff.
- **Mood.** `TickValumaMood`: time on the world (aboard the landed ship too, reset on any other location) — at 20 minutes
  `vega.sys.valuma_watching`, at 35 the player's environment is forced to fog (`SendEnvironment`) and
  `PlayerStateUpdate.Uneasy` darkens and ducks the music (`ClientMusic.DuckFor`).
- Tests: `ValumaWorldTests` (data, calm gates over 24 seeds + the generation gate, peaceful roster), `SreekmakraTests`
  (disguise + one individual + shape change, grudge + anomaly, reveal + defeat + Codex + achievement + return time,
  peaceful flight, mood), golden `valuma-gen8`.

## 22. Pinned landing pads (#1989, 2026-09-23)

Finding a body's landing pads is a search, not a formula: `LandingPadSearch` walks rings of
candidate columns around each planned pad (up to `PadSearchBudget` / `PadSearchBudgetOcean` blocks out,
step 3) and asks two questions per candidate — `FootprintWet` (13 samples) and `FootprintSpread`
(9 columns). A planet plans 8–16 pads, so a body costs tens of thousands of terrain-column queries. Measured
on the boot timings (§ `[boot]` lines, #1988): **2.7 s on a meadow world, 7.9 s on a dune world**, paid on
*every* load, because the result only ever lived in `_padCache` (memory, cleared with the galaxy).

`WorldMetadata.BodyLandingPads` now writes the answer down: `bodyId → "index,x,z,y,radius,depth,flags;…"`,
filled the first time a body's pads are computed and read back on every later load (2–3 ms). The pads of a
body are deterministic, so the pinned values are exactly what the search would find again — but pinning is
also the safer half of the change, the same argument `BodyPlanetTypes` (#468) makes for planet types: the
old code carried the comment *"pads are not persisted — the rule that re-derives them is the only thing
holding them in place"*, so any later change to the pad rules could have moved the ground out from under a
parked ship or a base built beside the pad. A save written before this pins on its next load; a malformed
entry is ignored and re-searched.

**The count follows the pin (#4494).** `PadCountFor` — the count the landing claim, the star map's "pads free"
figure and the NPC traders validate against — returns the size of the body's known pad set (`_padCache`, else
the pin) and only rolls (size class × 2, floored at `MaxPlayers` on a full-size planet) for a body whose pads
were never searched. Before, it rolled on every call with the *current* cap, so a world whose pads were pinned
while hosting (cap 12) and continued alone (cap 1) said 8 pads over its 12 — pads 9–12 refused in the chooser,
the automatic claim without its dry-ground and lava checks — and the reverse advertised pads that do not exist.

Note when reading boot timings on a **city** world: the pad search also warms the generator's column caches,
so removing it moves some cost into the `structures` pass that stamps the city. The gain is real but smaller
there than on an ordinary world (`PadTest` meadowlands: ready 12.7 s → 6.7 s).

**The first search got faster too (#3068, 2026-11-01).** A new world still paid 15–19 s for "landing pads" on its first
boot. Measured on seed 12345 (start planet 11 200 blocks round, 12 pads, 14.8 s): **6.7 s** for the routed river network —
the first water test of pad 0 builds it lazily, and its coarse grid is 700 × 350 = 245 000 `SurfaceHeight` samples on one
thread —, **2 s** for rasterising the river field, and **~5 s** for the ring search itself (about 14 600 candidates per pad).
Three changes, none of which moves a pad:

- The river grid is sampled on `WorldGenerator.SetBuildWorkers` extra threads (`ParallelWork.For`, one generator sibling in
  the world mode per thread, a generator is never shared; `RiverNetwork.SampleRow` + `Build(sampledHeights:)`): 6.7 s →
  ~1 s. The server sets every core but one (at most `ChunkGenWorkersCeiling`) unless it runs without background threads
  (`ChunkGenWorkers` 0 — the in-browser singleplayer keeps the serial path).
- One ring search remembers each footprint column's water, band and height answer (`GameServer.PadColumnMemo`, a byte /
  int grid over the search window). The generator's own column memo is capped at 262 144 entries and clears itself whole.
- `IsSurfaceWater` asks the pond once (the river answer is 0 on a pond column anyway).

Proof that nothing moved: a dump of every pad of eight fresh worlds (ocean, lava, karst, frozen ocean, archipelago, desert,
two varied) was byte-identical before and after; `PadSearchSpeedTests` keep the pieces honest (the batch runner, the
parallel grid against the serial network, the whole river field with and without build workers, the memo across the seam).

Searching the pads themselves side by side was tried and dropped. **A trap when measuring this on a laptop:** an all-core
burst (the parallel river grid) lowers the clock for the single-threaded work that follows — the serial pad search right
after it took 6.8 s, after a 10 s pause 4.1 s, with the same 583 000 uncached height evaluations. Compare runs with the
same burst before them, or pause between the phases. The net result on that laptop: 14.8 s → ~10 s; a cooled server keeps
the whole 5–6 s of the river grid.

**Ahead of time (#4789).** The search is a class of its own, `LandingPadSearch`: it reads a generator and writes nothing, so any thread may run
it, one slice at a time. While a pilot heads for a body, `BodyPreparation` runs calibration, rivers and this search in the background; the
pads are the same as from a search in one go (`LandingPadSearchTests`). See [ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md#loading-a-world-while-the-pilot-is-on-the-way).

**One search per process (#4300, 2026-12).** The pins and `_padCache` only help the same save and the same server; a test
process starts hundreds of servers on fresh saves, many on the same seed and start planet, and each one searched the same
pads again (0.3–3 s). `ComputeLandingPadsShared` (`GameServerPadResults.cs`) keeps the searched pads per `GameContent`
object (a `ConditionalWeakTable`, so another content object never shares and nothing keeps one alive) under a key that holds
**every input of the search**: world seed, location id, planet key plus a digest of the planet definition as it stands,
celestial kind, circumference, airless-moon cratering, `ServerConfig.MaxPlayers` (the pad-count floor) and the generator's
`GlobalSettings` (what `SharesGlobalSettingsWith` compares). Rules for anyone touching the search: a new input of
`ComputeLandingPadsUncached` (a config value, a server field, a world option) **must go into `PadSearchKey`**, or the cache
hands out another world's pads; only computed results are stored, never pinned ones; every caller gets fresh `LandingPad`
copies. A type whose place list names pads (#3981) is not cached (decided, not searched). Players see no change — a game
process creates its world once. `SharedPadResultsTests` prove the sharing and its boundaries.

**The structure search is bounded too (#4299, 2026-12).** On a wet start world the first ring of
`SeekSeat` fails its wet test and the wider rings measured every candidate in full — up to 100 sample
columns, each with a lava, an ice and a water test, and the water test on a sealed pond is a flood fill over up to 4 096
columns (`PondLevelAt`). The first ring now runs its three pure gates cheapest first (spread, band/void, wet). The wider
rings use `EvaluateFootprintBounded` (`GameServerSeatBound.cs`): heights first (spread, median and maximum exact), then the
wet tests sample by sample, stopping once the candidate provably cannot beat the best seat so far under `Consider`'s
ranking (tier, then score — the counts only grow, the spread is final). A candidate that may still win is measured in
full, so the winner, its seat and every random draw stay the same. **If you change `Consider`'s ranking, change
`CannotWin` with it.** Proof: `CurrentGenerationPlacementGoldenTests` (generation 53, three wet start worlds) and the
older placement goldens hold, and the save tables of six fresh worlds were identical before and after.

That bound needs a best seat to compare with, and a kind that refuses whole seat styles never had one where every
candidate was of a refused style: on a frozen ocean a buried landmark (dry flat or sloped ground only) measured 760
candidates in full and then walked the terminal sweep, 10–20 s of one world's creation (#4307). A kind's style rule is
therefore a parameter of the search, `allowedSeats` (`SeatStyles`), not part of its `seatOk` test: the search refuses
a seat of another style before it asks `seatOk`, and `StyleRuledOut` stops measuring a candidate whose style is already
out — a lava sample makes a lava seat, a wet sample stilts (or lava), and a dry candidate's spread fixes flat, slope or
shelf. The terminal sweep uses the same bounded evaluation. `seatOk` is for what the search cannot see (a lab's open
sky, a tower's atmosphere line, a wreck's shallow water). **A new kind with a style rule passes `allowedSeats`; if you
change how `Classify` names a seat, change `DryStyleOf`/`StyleRuledOut` with it.**

## 23. A structure is stamped once (#1990, 2026-09-24)

A vault, a monument, a ruin and a bandit camp have always been written into the world exactly once, guarded by
`FeatureStamped(...)` — "the same deterministic rolls re-derive the entrances, but no blocks are written, so a
mined vault stays mined". **Settlements, cities and factories did not follow that rule**: `CommitSettlements`
(and the factory commit) called `StampSettlementBlocks` on every server start, so every load re-wrote the whole
structure — 405 332 cells for a 256×256 city — and a wall a player had mined stood there again afterwards.

`StructureBlocksFeature(origin, groundY)` closes the gap with the same mechanism: the voxels are written on the
first stamp and the instance's origin column is recorded in `WorldMetadata.StampedFeatures`
(`<body>|structblocks:<x>:<y>:<z>`). Later loads skip the write and leave the buildings as the players left
them. The mark is set **after** the transaction commits, so a crash mid-stamp re-stamps rather than half-marking.
A save that has the structure but not the mark — every world made before this — stamps once more and is marked
from then on, so nothing needs migrating.

That one extra stamp is why a hash pick the generator changes must stay pinned for structures that already stand.
The greenhouse crop (#2689) is the example: the historical pick (`crop:{tier}:{seed}:{plot}` through the raw
`StableHash`, modulo the crop count) gave 62 % of the multi-greenhouse settlements a single crop and never three, so a
settlement composed now plants with the mixed `StableHashing.Index` pick and its placement record says so
(`StructurePlacementRecord.HashRevision = 1`). Every record from before the field — and the legacy re-derive of a
pre-record world — is revision 0 and keeps the historical pick (`GameServer.UsesLegacyCrops` → the generator's
`legacyCrops`), so a re-stamp writes back the crops the players saw and the layout re-derived for markers and residents
matches the ground. A never-visited body of an old save has no record yet and gets the mixed pick.

Marcel's decision (2026-09-24), asked because it changes the game and not just the clock: **no self-repair, for
all structures.** What the players do to a building stays done.

The structure is still *generated* on every load — the markers it carries are what the door registry, the NPC
roster and the mission board are built from. That costs ~20 ms for a whole city; what the `settlements` boot
pass really spends its seconds on is hanging the doors and populating the place, both of which read world
blocks and pull the footprint's chunks into memory. Measured on a real city save (`Glutweite`, interleaved
runs of the same copy): ready **7.1 s / 12.9 s** before, **4.2 s / 5.2 s** after.

## 24. A structure measures its own doors (#1994, 2026-09-24)

The sentence above — "what the `settlements` boot pass really spends its seconds on is hanging the doors" —
turned out to be one line of the log:

```
[boot]   ·   npcs (18 ms)
[boot]   ·   doors (4810 ms)
[boot]   · settlements (4885 ms)
```

`RegisterDoors` called `MakeDoor` for each of a city's 232 doorways, and `MakeDoor` ran `DoorProbe.Measure`
against the **world**: a handful of `GetBlock` calls per door, each one loading (and on a first visit
generating) the chunk it lands in, until the city's whole 256×256 footprint was resident — at boot, before
anybody had walked a step.

The structure that was just generated already holds those blocks. `RecordAuthoredDoor` now runs the very same
`DoorProbe.Measure` over the **layout**, while it is in hand, and stores the result per world cell
(`LoadedWorld.SettlementDoorFits`: wall axis, gap width, gap centre). `RegisterDoors` builds the door straight
from that record and reads no world block at all. The axis still comes from the generator where it recorded
one (#1986); the layout only supplies what it did not say. Ship doors, station doors and player-built doors
keep the world/structure probe they had, and a marker without a record (an older stamp) falls back to it.

`CityWorldTests.EveryCityDoor_IsTheDoorTheStampedBlocksWouldGive` pins the equivalence: for every one of the
city's doorways, the door that was hung is exactly the door the stamped blocks produce — same wall, same
width, same centre to three decimals.

Measured on the same city save as §23: `doors` **4810 ms → 20 ms**, the `settlements` pass **4885 ms → 104 ms**,
the whole `structures` pass **4902 ms → 295 ms**, and the boot **5.3 s → 2.9 s**.

## 25. Generation 9 — the sand sea and the giants (#2000, #1998–#2002, 2026-09-24)

**The sand-sea planet class.** `sand_sea` (`minTerrainGeneration: 9`) carries two new `PlanetType` fields —
`SandSeaShare` (0.5) and `SandSeaDepth` (24) — and one biome flag, `Biome.SandSea`. Every other type leaves them at
their no-op, and nothing reads them below generation 9, so no older world moves.

- **The region.** A torus FBM field (`SandSeaField`, ~260-block basins) whose top `SandSeaShare` quantile is sea. The
  threshold is measured once per world from the field alone (`SandSeaThreshold`, kept on the wonder profile), so the
  relief may read it before the calibration exists — the same mechanism as the Titas hot zone, without its circularity.
- **The relief.** Inside the region `SandSeaBlend` eases the land's relief into broad dunes (`SandDunes`: long crests
  plus a cross-ripple, 0–6 blocks) over a narrow band at the edge. Outside it the type's own styles — dunes, mountains,
  canyons, mesas, flats, badlands — and its tags (buttes, inselbergs, volcanic) lay out the rock country as usual.
- **Never flooded.** Once the sea level is known (never inside the calibration sample), `SandSeaRaise` lifts a sea
  column that sits at or under the waterline onto a dune floor three blocks above it.
- **The biome.** The calibration records the sea biome and the dry ones (`SandBiome`, `DryBiomes`, `SandCeiling`);
  `BiomeIndex` gives the sea biome to a column inside the region whose surface is at most `SandCeiling` (the dune floor
  plus ten) — a butte or an inselberg rising out of the sea is a **rock island**. `ResolveBiomes` always keeps the sea
  biome on a sand-sea world, whichever others the per-world roll picked.
- **The column.** A sea column's topsoil is `SandSeaDepth` blocks of sand, and its cave shield covers the same band
  (plus three) — the classic caves and the tunnel carver skip it, and a mega-cavern reaching into it is dropped. So
  nothing ever opens under the sea, and the sandworm's buried body is never seen through a hole.
- `IsSandSeaAt(planet, x, z)` answers for the server: the worm's habitat, where a vibration carries, where a thumper
  is heard.

**The giants** live outside the procedural roster (`CreatureGenerator.GenerateColossus` / `GenerateSandworm`, species
ids `gi_colossus` / `gi_sandworm`) and never touch world generation; `GiantRules` decides which worlds host them —
the colossus on a very flat type with gravity ≤ 0.70 and a one-in-three roll, sandworms on every sand-sea world. See
`GameServerGiants` and the TODO entry for the behaviour.

## 26. Generation 11 — cave flora, the rainbow glow class, cold flora (#2013, 2026-09-25)

Everything in this wave is gated on `WorldDescription.CaveFloraGeneration` (11); an older world keeps its plants.

**The habitat class.** `FloraCatalog.Species` gained `Habitat` (`Surface` / `Cave` / `Both`), `CaveHosts` (the rock a
species roots on underground — kept apart from `Hosts` so the surface pools and the surface coverage rule never see
it), `Rainbow` (every plant its own colour) and `Light` (the fraction of its colour a plant casts as block light).
The four new species (`flora_cavecap`, `flora_glowmoss`, `flora_glowthread` hanging, `flora_prismbloom` rainbow) are
appended after `flora_hangkelp` with `MinGeneration` 11; the surface fungi became `Both`.

**Rosters.** `FloraGenerator` keeps a plant world's caves planted (`EnsureCaveCoverage`: one cave-only species at
least, the rainbow class always). A barren or airless world with caves rolls `BarrenCaveFloraChance` (0.5) from its
own seed and then carries a cave-only roster from the same per-species streams. Cave-only species and the rainbow
class never count as (or become) the species that keeps a SURFACE host planted (`SurfaceCover`).

**The cave pass** (`WorldGenerator.CaveFloraGen11.cs`) runs per chunk after the column loop, reading the finished
chunk — the y-loop (`FillColumnCells` in `WorldGenerator.ChunkFill.cs`, one of the largest methods, #1740) is
untouched:

- a **floor** is an air cell whose cell below is a cave host, at least `CaveFloraMinDepth` (6) under the column's
  ground top; a **ceiling** is an air cell whose cell above is a cave host with open air below (hanging species);
- two low-frequency fields per column: a patch field scaling the density (×2 / 1.2 / 0.6 / 0.15 — grottoes and bare
  stretches, ~11 % of floor cells on average at `CaveFloorDensity` 0.12, ceilings at 0.05) and a pick field choosing
  the species of a patch (weights: cave-only 3, surface fungi 2, rainbow 2); barren worlds grow at half density;
- the chunk's bottom layer takes no floor plant and its top layer no hanging one (their host sits in the next chunk).

**Rainbow clusters on the surface** use the same pass: dry columns whose cell above the ground is still air after the
surface flora, on a rainbow host, not on frozen ground, inside a rare cluster field (> 0.74) at 35 % fill.

**Cold flora.** `SurfaceFloraColdFactor`: a Cold-tagged species keeps `max(classic, 0.6 × adapted)`, the adapted fade
running from −30 °C to −45 °C; everything else keeps the classic +4 … −8 °C fade. `FrozenFloraHost`: altitude snow /
ice (and a snow blanket) host their own pool, so a snow cap grows frost flowers instead of fading grass plants.

**Client.** The mesher colours a rainbow plant with `FloraTints.RainbowAt(x, y, z)` (canonical cell, vivid hue) and the
light index registers the glowers with `Light` > 0 (`ClientWorld.SetCellLightResolver`) at this world's species colour
or the cell's rainbow colour, scaled by `Light` — a dim start level is a short reach in the flood fill. The classic
glowers keep their self-glow only.

## 27. Generation 13 — the toxic worlds (#2024–#2032, 2026-09-26)

A rare, exotic **planet class** whose worlds **roll their traits**, so no two are alike. Everything is gated on
`WorldDescription.ToxicWorldsGeneration` (13); every new `PlanetType` field defaults to its classic no-op, so an older
world — Titas included — is bit for bit what it was.

**The type.** `toxic_world` (`minTerrainGeneration: 13`, `exotic`, `spawnWeight: 2`): ash / sulphur stone / mud / scree
badlands with hoodoos and buttes, a sickly haze, acid rain ×3, unbreathable air with an almost useless oxygen extractor
(`oxygenExtractability` 0.1), **no surface flora, trees or fauna**, a thin topsoil (`surfaceDepth` 2) and **every ore
vein from ≤ 8 blocks down**, the rare tier-2 veins first. A vein with `minDepth ≤ 8` runs in the "shallow" mode of
`SelectOre` (scale 0.30 instead of 0.15, cap 8 % instead of 5 %, coarse + fine veins) and the first vein that hits wins,
so the rare ores are both close to the surface and about twice as dense as the same vein fifty blocks down. Like every
gated type it reaches a galaxy only through `ApplyGenerationTypes` (≈ 18 % of the planets **and moons** outside the start
system); weight 2 of a pool of ≈ 84 is about half a world per galaxy (measured over 200 galaxies: one weight point ≈
0.24 worlds per galaxy, 61 % of gated worlds are moons). "Exotic worlds: Off" removes it.

**The traits — `WorldTraits.For(planet, rosterSeed, generation)`** (WorldGeneration, next to `RosterSeedFor`). One
function, every consumer — the wonder profile (outcrops), the creature roster (cave fauna), the server (air and water
damage, the water tint, VEGA's scan) — with the roster seed, so they can never disagree (the #1722 discipline). One
`System.Random` per trait salted `"trait:<name>"` + the type key: a chance ≤ 0 never hits, ≥ 1 always does on any
generation (Titas' water keeps working at generation 8 without a roll), anything between rolls per world on generation
13 only. Nothing is persisted — the chances are generator constants from now on.

| Field | toxic_world | Trait / consumer |
|---|---|---|
| `CorrosiveAirChance` + `AirDamagePerSecond` | 0.4 · 0.2 HP/s | `CorrosiveAir` → `GameServer.TickCorrosiveAir` |
| `WaterDamageChance` (default 1.0) + `WaterDamagePerSecond` | 0.8 · 2 HP/s | `ToxicWater` → `TickToxicWater`, `FluidTints.ForWorld(…, toxicWater)` |
| `CaveFaunaChance` | 0.18 | `CaveFauna` → `CreatureGenerator` (1–2 `forcedHabitat: Cave` species on an otherwise empty roster), `WorldCreatureCap` base 4 |
| `CaveFloraChance` (default null = `BarrenCaveFloraChance` 0.5) | 0.18 | `FloraGenerator.BarrenCavesGrow` |
| `OreOutcropChance` | 0.18 | `OreOutcrops` → `WonderProfile.OreOutcrops` → prop row `ore-outcrop` |
| `SettlementsBias` (default 1.0) | 0.1 | × the settlement λ |
| `RuinedSettlementsOnly` | true | every settlement ruined (the complete-template path skipped, the instance stream kept), no bandit camps |
| `ruinsBias` · `factoriesBias` (existing) | 0.62 · 0.78 | ≈ 11 % / ≈ 10 % of the worlds get one |

**Ore outcrops** (`WorldGenerator.ToxicWorldsGen13.cs`): the `ore-outcrop` row is appended at the end of the prop table
(so every older row keeps its precedence) and gated on the profile flag; its shape stamps a 1–4 cell clump of one of the
type's `RareTier` veins, picked per clump from the column hash, each side cell seated on its own column. Its material key
is only the row's guard. Note that the wonder profile is memoised **across generator instances** on the 8-tuple key — a
test that flips a chance must use a fresh body id.

**The server** (`GameServerToxicWorlds.cs`): `ActiveTraits` caches the world's traits on the `WorldManager` entry.
Corrosive air takes `AirDamagePerSecond × HazardSeverityFactor × (1 − CorrosionResistance)` outdoors; the shelter is the
vitals tick's `lifeSupport` (ship, station, base zone, sealed room) or being under water; off in EVA, above the
atmosphere, in Creative mode and at hazard tier Off. `CorrosionResistance` is a new item stat (best carried piece, cap
0.8): the suit liners carry 0.25 / 0.45 / 0.65. **The DISTRU protective suit (#4446,
`GameServerDistruSuit.cs`):** all four pieces worn (`SuitEquipment.DistruSuitComplete`) on a world whose atmosphere is
`toxic` (`PlanetType.IsToxicAir`, not a void world, not under a space sky), outdoors, out of the water, not in EVA and below
the atmosphere line, the suit's filter makes the air breathable: oxygen refills at the breathable-world rate, corrosive air
stops (it counts as sheltered), the HUD names the source (`LifeSupportSource` 6, `ui.hud.distru_air`) and VEGA explains it
once (`vega.hint.distru_suit`). Natural healing stays the breathable-air privilege; toxic water still burns. The toxic-water tick now reads the trait and — the #2028 fix — respects
Creative mode and hazard tier Off and scales with the tier, like every other environmental hazard. On landing VEGA reports
the world's rolled hazards once **per world** (`vega.hint.toxic_scan_{both,air,water,calm}`, once-flag
`toxic:<location>:<scan>`), and the music maps `toxic_world` to the `planet_toxic` tracks.

## 28. Generation 14 — the fruit trees (#2038–#2042, 2026-09-26)

About a third of the leafy trees hang **fruit under their crowns**. Everything is gated on
`WorldDescription.FruitTreesGeneration` (14): the four fruit species are catalog entries with that `MinGeneration`
(inactive on every older roster), the stamp asks the generation first, and the colour lives in the fruit cell's tint
modifier — so an older world keeps its trees, its roster and its chunks bit for bit.

**The species.** `flora_fruit_round`, `flora_fruit_long`, `flora_fruit_grape`, `flora_fruit_banana` — appended to
`FloraCatalog.All` before the crops with `Fruit: true`, `Hanging: true` and the three foliage blocks as hosts. A fruit
never grows on its own: it is never pooled on a surface, never covers one, is never the island-underside hanger, and its
foliage hosts do not flag the leaves as `FloraHost` (a leaf is no ground to plant on). The roster gives each shape a
coined name and its activation (85 % on-theme / 40 % off — round: lush/cold, long: dry/lush, grape: lush/wetland, banana:
tropical) but **not its own toxic roll**: `FloraGenerator.GenerateRoster` overrides the fruit species' flag with the
world's `TreeSpecies.Toxic` (from the same `RosterSeedFor` seed the server names the tree with), so a tree and its fruit
are one identity and the tree's flag — a scan label until now — finally means something.

**The rules** (`FruitRules`, pure functions of the roster seed): `BearsFruit(kind)` — broadleaf, conifer, palm, jungle,
baobab, mangrove, willow (dead snags, bamboo, saguaros, mushroom and crystal trees bear none); `ShapeFor(seed, kind,
activeFruitKeys)` — one of the world's active shapes per kind, so all broadleafs of a world carry the same shape and its
palms another; `TintFor(seed, kind)` — one colour per kind and world (any hue, saturation 0.45–0.85, value 0.85–1.0);
`TreeBearsFruit(hash)` — 35 % of the trees; `PickFruitCells(leaves, cells, hash)` — 2–5 cells under the crown's LOWEST
leaves (a leaf with nothing of the tree beneath it), spread along the crown.

**The stamp** (`WorldGenerator.FruitTreesGen14.cs`, called from `StampTrees`): a fruit-bearing tree gets a
`FruitRecorder` wrapped around its `set` callback, which records the builder's whole cell sequence — clipped or not — so
a tree straddling a chunk edge picks the same fruit cells from every chunk; `HangFruit` then writes only the cells this
chunk owns, into air only, and only under a leaf the chunk can see was really written (a crown pressed into a slope grows
no fruit under rock; a leaf in the chunk above is trusted). Each fruit cell gets the kind's colour as its tint modifier
(`ChunkData.SetModifier`), which the chunk message already carries and the mesher already renders as a dyed
cross-billboard (tint mode 3, hanging from the block above via `TraitHangingFlora`). The builders and their salts are
untouched; the fruit stays inside the crown's footprint, so the 4-cell margin and `MaxStampRise` are what they were.

**The server.** `BreakBlockAt` reads the cell's tint before clearing it and hands it to `ScheduleFloraRegrow`, whose
queue tuple and persisted row (`flora_regrow.tint`, SQLite + PostgreSQL, default 0) carry it; a fruit regrows after
120 s (`FruitRules.RegrowSeconds`, small flora 30 s) with `SetBlock(pos, block, tint)` and `BlockChanged.Tint`. The
toxic swap became a rule: a toxic species' drop `x` becomes `toxic_x` when that item exists (berries as before, the four
fruits now); the detoxifier washes each toxic fruit (`wash_fruit_*`). A tree grown from a sapling (`TryGrowTree`) hangs
fruit of the broadleaf kind through the same rules (`HangFruitOnGrownTree`). `pine_needles` and `palm_frond` are mapped
to the tree species now, so a conifer's needles and a palm's fronds scan as the tree; a fruit scans as flora with the
species name and the inherited Toxic / Edible. Settlements clear fruit with the tree (`SettlementVegetationIds`).
Begging herds need nothing new: a fruit is a consumable that restores hunger.

**Content.** Blocks `flora_fruit_*` (hand-harvested, one fruit each), items `fruit_round` / `fruit_long` /
`fruit_grape` / `fruit_banana` (hunger 20–26, a little health) and `toxic_fruit_*` (health −16…−20), tiles + icons
AI-generated (`gen_textures.py`, `gen_item_icons.py`), the tiles alpha-baked (`bake_leaf_alpha.py`). Tests:
`FruitTreeTests`.

## 29. Generation 15 — Toxica-Maxima (#2062–#2071, 2026-09-27, Justus' idea)

A **once-per-galaxy toxic landmark**, the poisoned sibling of Titas: everything is gated on
`WorldDescription.ToxicaMaximaGeneration` (15); every new `PlanetType` field defaults to its classic no-op, so an older
world — the toxic class of §27 included — is bit for bit what it was.

**The type.** `toxica_maxima` (`minTerrainGeneration 15`, `exotic`, `spawnWeight 1`, `oncePerGalaxy`, `fixedName
"Toxica-Maxima"`): the §20 mechanics keep it to at most one PLANET per galaxy, in the original systems, never the start
system, never the first breathable world — and not guaranteed (about one galaxy in ten). 18 °C; toxic air with
`corrosiveAirChance 1.0` (a chance ≥ 1 is "always", no roll, §27) and `waterDamageChance 1.0`; hills and downs with
`spires` and `stone-forest` regions and `hoodoos`, so the needles carry the type's veins inside (ore depth is measured
from the raised top); `caveThreshold 0.5` (the maximum carve share) and `waterAbundance 0.35` (cenotes and sinkholes
need > 0.3); `settlementsBias 0`, `ruinedSettlementsOnly` (no bandit camps), ruins as usual.

**Tainted ground (#2066).** The surface, sub-surface, deep block and the four ores are new blocks —
`tainted_soil` / `tainted_subsoil` / `tainted_stone` / `tainted_{iron,copper,titanium,diamond}_ore` — with the clean
twins' hardness and tool tier; each drops an item of its own key (which therefore shows the block's tile). Every vein
starts within 4 blocks (the shallow mode of §27), the tainted diamond first; `carbon`, `silicate` and `sulfur_ore` stay
clean, so the wash loop closes on site. The per-world mantle rock (basalt / deepslate / granite) stays clean below the
contamination by decision. `PlanetType.DeadTreeBlock` (`tainted_log`) is the wood `StampTrees` hands `BuildDead` on a
generation-15 world; Titas keeps its logs.

**The Decontaminator (#2067).** `CraftingStation.Decontaminator` (appended to the enum), block `decontaminator`, a ship
module and a blueprint after the detoxifier; `clean_<ore>` / `clean_stone` / `clean_soil` / `clean_subsoil` /
`clean_wood` / `wash_meat` are `2 tainted + 1 carbon → 2 clean`. The four `factory_clean_*` recipes (6 → 4, no carbon)
carry `factoryPool: false` (`RecipeDefinition.FactoryPool`): they never enter a seeded roster; a type lists them in
`PlanetType.FactoryRecipes` and every factory of the type offers exactly those (the classic draws still run, so the
placement lanes keep their seeds; `ResolveFactoryRoster` knows them, so a pinned roster survives).

**Weather (#2063, #2064).** `PlanetType.SkyColor` replaces the seeded `SkyHue` when set (the client already reads
`WorldEnvironment.SkyColor`; `Sky.cs` now washes a storm sky toward a grey that keeps 35 % of the world's hue).
`weather: "stormy"` sets `WeatherSim.LadderFloor` to the storm, so `ClampSeverity` never leaves it; the events still
roll from `weatherEvents` (`fog` / `drizzle` / `ion_storm` / `meteor_shower` are zeroed on the type). `PlanetType.Precipitation`
("acid") is what `PrecipitationFor` returns for the ladder rain and the two wet events, before the climate has its say.
The acid damage of `ApplyWeatherToPlayer` is keyed on the PRECIPITATION now (`acid`), not on the `acid_rain` state, so
the permanent storm burns like acid rain (the client draws lightning and plays thunder for acid too). The new event
`toxic_storm` (Violent, 0.7–1.0, wind 0.75–1.0, acid) is gated `ctx.Toxic ? 0.6 : 0` in `EventWeight`, so every world
class with unbreathable air gets it, rarer than acid rain, and a type raises it in data (`toxic_world` 1.0 default,
Toxica-Maxima 2.0). `/setweather` (#2065) forces `WeatherSim.Force` now instead of writing a dead field. Since
2026-11-22 it forces with `everywhere: true`: the state is `WeatherSim.Pinned`, which `GameServerAmbientWeather`
(`EpisodeOf`, the system weather message) treats like a fixed weather — no biome, front or cloud-line shift — so the
weather holds at every position of the world, at full strength for `WeatherSim.PinnedHoldSeconds` (five minutes),
reaches the clients at once, and then the world's own weather runs on. Before, a forced `rain` turned to `clouds` in
every biome that sits a step drier. The test seam `SetWeatherForTest` still shifts like the world.

**Contaminated fauna + eye colour (#2069).** `CreatureSpecies.EyeRgb` (0 = classic) is rolled by `ApplyEyeColour` as
the FINAL draw of `MakeSpecies` on a generation-15 world (60 % classic, else amber / blue / black / violet / red — a
hunter leans red, a glower violet); `AuthoredCreature.EyeRgb` may name it. `PlanetType.ContaminatedFauna` +
`EyeColor` → `MakeContaminated`, a post-pass beside `MakePeaceful`: Aggressive (every fourth PackHunter), a bite of 2–7
where the plan rolled none, Cathemeral (a sleeping hunter is no hunter), the type's eyes, `toxic_meat` where the drop was
food. The wire carries `NetCreature.EyeRgb` / `NetCompanion.EyeRgb` (additive, no protocol bump), `CreatureSpecies.Clone` copies
it, `CreatureBuilder` paints the iris self-lit. The scan reads `ui.scan.threat.contaminated` on such a world.

**Factories (#2070).** `PlanetType.FactoryCount` [min, max] replaces the 0 / 1 / 2 roll with the same first draw; the
world option still scales it, never past max; the first hall asks `SeekSeat` for the near ring
(`nearDistance` 80). `InFactoryAir` (the hall's box under a roof, the `InCityShelter` shape) is life support on EVERY
world: source 4 on the wire, "factory life support" in the HUD, corrosive air and acid rain stop under it,
`BreathableAirAt` counts it.

Tests: `ToxicaMaximaWorldTests` (data, once per galaxy, tainted columns and shallow ores, tainted snags, caves,
contaminated roster, eye colours per generation), `ToxicaMaximaServerTests` (storm floor + acid, sky colour, factory
count + air, decontaminator station + recipes, scan, VEGA, `/setweather`), golden `toxica_maxima-gen15`,
`MaterialEconomyTests` reference chains for the factory washes.

**Later:** from terrain generation 56 a Toxica-Maxima also carries the DISTRU-Corporation's two plants as its fixed
landmarks, staffed by crews in yellow suits (§73.2, #4446).

## 30. Generation 16 — the bipeds, favourite foods and Mini-Michi-Paul (#2080–#2084, 2026-09-27, Paul and Ben's idea)

The school club's Paul and Ben wanted a knee-high, yellow, big-headed little two-legger with two arms that walks in a
swarm, begs for food and is tamed with bananas. Everything is gated on `WorldDescription.BipedGeneration` (16); every
new roll is appended after every older roll and every new field defaults to its classic no-op, so an older world keeps
its roster and its trees bit for bit.

**The biped plan (#2081).** `CreatureBodyPlan.Biped`, rolled as the LAST draw of `MakeSpecies` (after the generation-15
eye colour) for a standard-plan Land species with `BipedRules.BipedChance` (0.16). `ApplyBipedPlan` overrides what the
body demands — 2 legs, `Arms` 2, `HeadRatio` 1.3–2.0, one head, no wings / tentacles / gas sac / neck / trunk, size
0.4–1.3 — and re-rolls what depends on it: the temper is always **peaceful** (passive 70 % / skittish 30 %, no bite,
decision 2026-09-27), the gait, and the group: a passive biped begs with `BipedRules.BeggingChance` (0.5) and then lives
in a herd of 8–12; every other biped in a group of 4–8. Hides lean to the new smooth `skin` tile. The server measures the
body height from the same shares the client builds with (`BipedRules.HeightFor` = legs 0.30 + torso 0.34 + head
0.26 × ratio, all × size), so a knee-high biped is a one-cell body. A hurt biped startles its whole herd for 10 s within
24 blocks (the classic startle: 4 s, 12 blocks) and the herd ignores food for the cooldown ("the herd runs away",
decision 2026-09-27). `/biped` (admin) summons up to six of the roster's begging biped — or rolls one into the roster
(`CreatureGenerator.GenerateBiped`).

**Favourite food (#2082).** `AssignFavouriteFoods`, a post-pass of `GenerateRoster` (after the authored species), gives
every begging species that has none a `FavouriteFood`: one of `FruitRules.CleanFruitItems` — the clean fruit items the
type's tree palettes bear on this world (a toxic tree species bears toxic fruit, so it offers none) — or `berries` when
the world bears none. The pick is folded from the voice seed, no RNG draw. A beggar smells its favourite from 13 blocks
(other food 10). **Feed-taming:** when the winner of a squabble eats its species' favourite, the meal counts toward the
thrower, per herd (`PlayerSession.FavouriteMeals`, keyed location + species — a squabble's winner is random, and two
bananas must not land on two different animals); at `HerdRules.FeedsToTameFor` (2) the animal that ate the last one
becomes the thrower's companion through `CompleteTame` (queued, `ResolvePendingFeedTames` runs before the next creature
loop). After a favourite squabble the herd's cooldown is 5 s instead of 60, so the second banana follows the first.

**Guaranteed fruit + Mini-Michi-Paul (#2084).** `PlanetType.GuaranteedFruit` (a fruit block key): on a generation-16 world
of the type the species is always active (`FloraGenerator`) and `FruitRules.ShapeFor(..., guaranteed)` hangs it on every
fruit-bearing palm and jungle tree; the other kinds keep their roll. The five tropical types (`jungle`, `karst`,
`archipelago`, `coral_sea`, `rainbow_sea`) guarantee `flora_fruit_banana` and host the authored `mini_michi_paul`
(`data/creatures.json`): Biped, size 0.5, head ratio 1.8, two big eyes, yellow `skin`, passive, herd of 10, begs, loves
`fruit_banana`, two bananas tame one. Two new authored fields make that possible: `MinGeneration` (the record joins only
worlds of that generation — an older jungle world has no bananas and no biped body) and `FixedName` (its name is exactly
"Mini-Michi-Paul", no coined second word). A toxic banana is refused (it is not food for creatures); the detoxifier
washes it (`wash_fruit_banana`).

**Voice (#2083).** A biped draws its call from its own gibberish pool (`creature_call_gibber`, `_high`, `_chatter`,
`_grumble` — "meins, meins!" chatter, not a word) instead of its habitat pool, one sample per phrase (each sample already
is the double call), without the harsh effects; a client that lacks the samples keeps the habitat pool. The scan reads
`ui.scan.voice.gibber`, `ui.scan.body.biped`, `ui.scan.favourite|<item>` (the client names the item) and
`ui.scan.behaviour.feed_tame`.

Tests: `CreatureBipedTests` (generation gate bit for bit, the plan's rules, favourite foods from the world's fruit, the
pure rules, the voice pool, the guaranteed fruit, Mini-Michi-Paul's record and hosts), `BipedServerTests` (two bananas
tame one, another food and a toxic banana do not count, the herd runs, scan + wire, `/biped`).

## 31. Generation 16 — the Fifi plant (#2085–#2090, 2026-09-27, Sophie's idea)

**Sophie's plant from the school club**: as tall as a tree, a green trunk, a crown of yellow leaves, pink blossoms that
glow and light up their surroundings, and berries that always grow back. It stands **in groups, everywhere** there is
plant life. Gated on `WorldDescription.FifiPlantGeneration` (16, shared with the bipeds of §30): the berry species carries that
`MinGeneration`, the stamp asks the generation first, so every older world keeps its terrain, roster and chunks bit for bit.

**Authored flora.** Like Leni, the flowerling and Lena's Paul flower (§15) the Fifi plant is authored — the same name,
colours and edible berries on every world. The berries are the first catalog species with `FloraCatalog.Species.Authored`:
never in a world roster (`FloraGenerator` skips it like a crop, the index still advances, so no older roster id moves),
so no coined name and no toxic roll — the harvest's toxic swap can never touch it; no world tint (`FloraCatalog.KeepsOwnColour`,
the crops' exemption in the mesher and the tint map); no greenhouse (`CultivatedKeys` stays the crops). It is `Fruit` +
`Hanging` with the host `fifi_leaf`: it regrows after `FruitRules.RegrowSeconds` (120 s) under an intact leaf, but it is
no TREE fruit shape (`FruitKeys()` leaves authored fruit out). `FifiPlant` (Shared) names the four blocks once.

**The blocks.** `fifi_stem` (terrain, green), `fifi_leaf` (flora, yellow — cutout foliage like a tree crown, listed in
`ChunkMesher.IsFoliageBlock`, `TextureTiles.AlphaModeOf`, `merge_texture.py` and `bake_leaf_alpha.py`, but no flora block,
so never re-tinted), `fifi_blossom` (flora, pink, `emission` 0.9 and `lightColor` — a real light source through the #2036
path), `flora_fifi_berries` (drops two normal `berries`). The three parts are placeable items; a placed blossom is a lamp.

**The rules** (`FifiPlantRules`, pure functions of the planet seed). *Groves:* the world is cut into 48-block cells
(X wraps at the circumference, Z at the latitude period; a cell cut short by the seam holds a grove only where the whole
ring fits); 35 % of the cells hold one grove of 3–6 plants on a ring 5–8 blocks around a hashed centre, a big grove
sometimes with one more in the middle, trunks at least 5 apart. The ring is an integer table sorted by exact integer
comparisons — no trigonometry, so every platform plants the same cells. Every member lies inside its own cell, so
`IsGroveMember` is a pure function of the column. *Shape* (`ShapeFor(hash, size)`, relative to the root cell): a straight
trunk into the crown's centre, a rounded, slightly flat crown of radius 2 or 3 (a bell size factor, total height 7–11),
5–8 blossoms on the crown's top and sides (always one on the very top, never on the underside), 3–6 berries in the air
cells under the lowest leaves (the fruit trees' `PickFruitCells` with a larger count).

**The stamp** (`WorldGenerator.FifiPlantsGen16.cs`, after the giant trees): every world with plant life
(`FloraDensity` and the world's flora factor above zero, not airless, not void) whose biomes or beach offer a host —
grass, dirt, mud, peat, alien grass, mycelium, sand, snow. Per root column: grove membership, the surface, then no sea,
pond, river, generation-1 water or sand sea, not inside the deep woods (forest mask above 0.62, so trunks do not collide
with tree crowns), and a host ground (the beach block on a dry beach). Sophie chose "everywhere", so the tree line and the
cold-flora fade do not apply. The trunk overwrites, leaves / blossoms / berries fill air only, and a berry is written only
under a leaf the chunk really holds. Margin 3 (the widest crown), rise 12 — inside `MaxStampRise`. About one plant per
2 000–4 000 columns on a green world, a grove every 80–100 blocks.

**Server.** Harvest and regrow run through the ordinary flora path (`_fruitIds` gives the 120 s). The scan reads every
part as the edible "Fifi plant" (`ui.scan.subject.fifi_plant`) and counts it as one discovery (`flora:fifi_plant`).
Settlements clear Fifi plants from their box like trees (`SettlementVegetationIds`).

Tests: `FifiPlantTests` (catalog + roster, blocks + light, groves + seams, shape, stamp across chunk edges and nothing on
generation 15, harvest + 120 s regrow + no regrow without the leaf, scan), goldens `meadowlands-gen16` and `desert-gen16`
(seeds whose sampled chunks hold a grove).

## 32. Generation 17 — Arena Nigra and the hunting worms (#2073–#2079, 2026-09-27, Theo's idea)

A **once-per-galaxy black-sand landmark**, the third of the fixed-name planets after Titas and Toxica-Maxima, and four
things the whole game inherits from it. Everything is gated on `WorldDescription.ArenaNigraGeneration` (17); every new
field defaults to its classic no-op and the worms' new manners are rolled from the generation, so an older sand-sea world
keeps its terrain, its roster and its worm bit for bit.

**The type (#2078).** `arena_nigra` (`minTerrainGeneration 17`, `exotic`, `spawnWeight 1`, `oncePerGalaxy`, `fixedName
"Arena Nigra"` — Latin for black sand): the §20 mechanics keep it to at most one PLANET per galaxy, never the start system,
not guaranteed (about one galaxy in ten). Breathable air at 58 °C (the suit drains, then hurts); `precipitation: "ash"`
(a type may pin the ladder rain's form since #2063 — here every storm falls black); `skyColor` a deep red and
`cloudColor` near black (the cloud contrast rule of `CloudTint` separates colours only within ~64 RGB units, so black on red
passes untouched); `terrainStyles` dunes / spires / canyons / badlands with the tags volcanic / hoodoos / inselbergs / wind
(obsidian fields and lava flows from the volcanic tag, needles from the styles and the hoodoos, rock islands from the
inselbergs); `surfaceBlock black_sand` over `basalt`; `sandSeaShare 0.65` and `sandSeaDepth 24` (§25 — the sea biome
names `black_sand`); `waterAbundance 0` with `lavaAbundance 0.35`, so **lava is the sea fluid** (`ResolveSeaFluid`, §5:
the flood fraction 0.30 × 0.35 fills the lowest tenth of the raw terrain — the rift floors and basins — and `SandSeaRaise`
lifts every sea column above it, exactly as it does above water); no flora, `creatureAbundance few`, `settlementsBias 0`,
few ruins and factories; seven rare veins (obsidian as a vein block like crystal, iron, copper, sulfur, carbon, nickel,
tungsten deep). `sandwormCount 3` (below), `authoredCreatures: ["ignivermis"]` (below). Glue: `planet.arena_nigra.*`,
`vega.hint.world.arena_nigra`, the lava pool in `MusicLibrary`, `amb_black_dunes` in `ClientAudio.BiomeBed`, the volcanic
grade in `Sky.GradeFor` / `UrpScenePost`, a black cloud shell from the type's near-black `cloudColor` (the orbit view
reads it through `OrbitLook`, `Client.Core`, since #2170).

**Black sand and the sea's own sand (#2074).** `black_sand` is a granular terrain block like `sand` (no tool, drops
itself, the tile is its icon). The sand sea never cared which block its biome named — but the worm's hearing did:
`VibratesSand` accepted a vibration only over the literal block key `sand`. It now compares the block under the source with
`GiantRules.SeaSandBlock(planet)` — the surface block of the biome flagged `sandSea`, `sand` where no biome says — and the
thumper's "heard / on rock" VEGA line uses the same rule. On the client `WeaponFx.Dust` takes a tint and `SandwormView`
reads the atlas average colour of the block the worm breaks through, so a black sea throws black dust (a classic sea stays
tan).

**Authored giants (#2075).** `AuthoredCreature` has carried the giant traits since #2003; `InitGiants` now reads them:
`CreatureGenerator.GenerateAuthoredGiant(planet, rosterSeed, authored, kind)` builds the first authored record with the
matching giant body plan exactly as the roster would (`AuthoredSpeciesMapping.ToSpecies`, sub-seed salted with the key; `Size` =
`giantHeight / 10` for a giant) and it takes the slot the roll would have filled — the Ignivermis (`au_ignivermis`: red
back, black belly, ember glow, hearing 1.3, 55 blocks, 3800 HP, `swallowsCreatures`) is the worm of every Arena Nigra.
`GenerateRoster` skips giant body plans, so the spawner never rolls it as an animal. `PlanetType.SandwormCount` (0 = the
classic circumference rule) is honoured by `GiantRules.SandwormCount(planet, circumference, generation)` on generation-17
worlds — three worms on Arena Nigra.

**The hunting worms (#2076).** Two halves, both server-side. (a) `TickCreatureSteps` (run from `TickGiants` while a worm is
live): every wild creature's walk is tracked (`GiantWorldState.CreatureSteps`), and a creature moving faster than
`GiantRules.CreatureStepSpeed` (0.8 blocks/s — a grazer's amble, well under a player's sneak, is heard) sends a `Step`
pulse every `StepSpacing` blocks through `EmitVibration`, which applies the usual sea-sand rule; companions, clones and the
giants make no such sound. (b) `SwallowCreaturesNear` beside `SwallowThumpersNear` in the strike: when the species has
`SwallowsCreatures`, every ordinary creature within the strike radius (and eight blocks in height) is removed without a
kill, a `WorldFx { Kind = "swallow" }` marks its spot (the client throws sand and plays `sandworm_swallow`) and one or two
`creature_meat` drop as a loot-lifetime packet (`SpillToGround`, `GiantRules.SwallowMeat`). Companions, pets, clones and
giants are never eaten. `CreatureSpecies.SwallowsCreatures` is rolled as `GiantRules.RolledWormsHunt(generation)` — true
from generation 17, from the generation and not the rng, so no rolled trait moves — and an authored worm names it.

**Sound devices as vibration sources (#2077).** `VibrationSource.Horn` (reach 160, weight 1.2) and `Siren` (220, 1.5) are
appended after `Thumper`. A chime or a horn pulses once per sounding — the rising edge in `ApplyCrystalActuator` — and a
wailing alarm siren pulses every two seconds while its loop plays (`TickSoundDevicePulses`, on the cell's `NextBeat`); the
source is the cell under the device, so a device on rock is silent to the worm like every other source. Nothing changes
for the Crystal Net's own sounds.

Tests: `ArenaNigraWorldTests` (data, once per galaxy, the black sea over lava with nothing carved under it and no flora,
the authored worm and the roster, the worm count, the hunting roll, the rules), `ArenaNigraServerTests` (the authored worm
in the slots and never in the spawner, black sand heard and stone not, an animal's walk heard and a breach swallowing it
with meat left and a pet spared, horn / siren / rock), golden `arena_nigra-gen17`.

## 33. Generation 18 — oil pockets and the fluid pump (#2104/#2106, 2026-09-27, Justus' idea)

**A new raw material that is a liquid but not a fluid.** Justus asked for oil; Marcel's rules: it lies **underground**,
**only on living worlds**, in **pockets of its own beside the caves** (no cave ever floods), and a **hand tool** harvests
liquids. The engine's two fluids are bottomless sources to the automaton (§5: a mined water or lava cell refills, and a
pocket with a tunnel under its bed would pour into it forever), so oil is deliberately **not** a third automaton fluid:
`BlockDefinition.Liquid` (`"liquid": true`, `"solid": false`, `"mineable": false`, `"flammable": true`) marks a **still
liquid** — you sink into it and cannot breathe in it (`HeadUnderwater`, the client's `WaterProbe`), the aim ray passes
through it like water unless the pump asks for it (`FluidAim.Liquid`), the chunk mesher meshes it like a fluid
(`TraitFluid`, no collider), the terrain scanner counts it as valuable — but it never flows, a pumped cell stays air,
and `IsFluid` (water/lava) is untouched. A **finite deposit.** Gated on `WorldDescription.OilGeneration` (18) through
`WonderProfile.OilPockets`, which no older world sets, so every generation ≤ 17 chunk is bit-identical.

**Living worlds (`PlanetType.HasLife`).** Air of any kind, `floraDensity > 0`, `creatureAbundance != "none"`, not void —
derived from the fields, never from a key (jungle, meadowlands, swamp, … yes; toxic_world, crystal, gds_desert, the void
worlds no). `HasOilPockets` additionally excludes cratered bodies.

**The pocket (`WorldGenerator.OilPocketsGen18.cs`).** A hotspot ellipsoid (`TryGetHotspot`, cell 600, chance 0.25, salt
`0x01A5EED`): rx 6–14, ry 3–7 by design — but generations 18–21 read ry from hash bits the chance roll had already
zeroed, so their pockets never exceed ry 3.99 (at most four cells of oil); generation 22 fixes it (§39) — centre
**40–120 below `BaseHeight`**, a **1.6-thick shell of `tar`** around **`oil`**
cells. It is claimed in the column's y-loop **right after the geode branch and before the tunnels and blob caves**
(`FillColumnCells`, `ChunkFill.cs`), so the carvers never open it; a column that only grazes the ellipsoid is all
shell (the geode's trick, #1646). The shell is clamped to `seabedY − 4` and the oil to two cells below that, so a
valley never opens the top. The mega-cavern and the sub-surface river spans run earlier and win where they overlap —
that exposes still oil in a cavern wall (a find, not a flood). `ColumnProfile.OilHere/OilLo/OilHi/OilInLo/OilInHi` carry
the spans; `ColumnContext.OilWorld` + the two block ids are resolved once per chunk. Tests scan for a pocket through
`TryGetOilPocketSpanForTest`.

**The pump (`fluid_pump`, gadget, `GameServerGadgets.UseFluidPump`).** Right-click a liquid cell: oil (the cell stays
air), or water / lava (the automaton refills them, exactly as when a tier-3 drill mines them). The pull goes through
`BreakBlockCore` — the drop, the fluid wake and the sand above behave as for any mined block; ship, settlement, station
and other players' base cells are refused; a miss costs neither energy nor cooldown. Blueprint `fluid_pump` (Tools, after
`titanium_drill`), workshop recipe. The refinery turns oil into `polymer` (3 per cell, out-yielding the carbon+sulfur
road) — the product chain continues in #2107.

Tests: `OilPocketsWorldTests` (data, the life rule, a sealed tar-rimmed pocket under the ground of a living world, no oil
on generation 17 or on dead worlds), `GadgetTests` (the pump pulls oil and leaves air, harvests water, refuses rock for
free), golden `jungle-gen18`.

**The worm body plan (#2109, `WorldDescription.WormGeneration` = 18).** Marcel's finding on a sand sea: "the sandworms
have legs" — the giant is fine, but `PickLegs` never gave a Land species 0 legs, and `PickLocoStyle` let a long body
(3–4 segments) roll the `Slitherer` style anyway, so every small "worm" walked with a wobble. On a generation-18 world
(`CreatureGenerator.MakeSpecies`): the legged slitherer roll is gone (the `BodySegments >= 3` weight is skipped — same
draw count, different weights, so nothing moves below 18), and a standard Land species the biped draw left standard
rolls `WormRules.WormChance` (0.15) **as the very last draw** to become `CreatureBodyPlan.Worm` (`ApplyWormPlan`: legs
0, arms 0, 6–12 links, the slither style, a slow pace, knee- to hip-high, antennae for horns, a small group). Rosters of
every older generation are bit for bit unchanged (`CreatureWormTests`). The client draws the chain as the tail rig
(`CREATURE_RIG.md`, Worm).

**The sea giant (#2111, `WorldDescription.LeviathanGeneration` = 18).** Justus asked for "the largest form of water life";
Marcel's decision: the sea giant first, on the sandworm's mover, and it hunts. Nothing in the chunk pipeline changes — the
leviathan is a query over the water the world was born with. `WorldGenerator.DeepSeaGen18.cs`: a column is **deep sea**
(`IsDeepSeaAt`, `TryGetDeepSea`) when `TryGetWaterSurface` reports at least `GiantRules.LeviathanMinDepth` (12) blocks of
liquid water over the bed — enough to hide a body that cruises at girth × 1.4 + 2 below the surface; a world **hosts** the
giant (`HostsDeepSea`, measured once per type on a 48-block grid) when at least `LeviathanMinDeepShare` (3 %) of its
columns are. The data gate is `GiantRules.AllowsLeviathan`: generation 18, `waterAbundance ≥ 0.6`, `baseTemperature > 0`
(no breach through an ice sheet), fauna that admits giants — oceans, coral seas, archipelagos, rainbow seas, river
lowlands; never the sand sea (0.15) and never an older save. `CreatureGenerator.GenerateLeviathan` (id `gi_leviathan`)
rolls it outside the roster like every giant. On the server every sandworm rule that asked "is this the sea, where is its
surface, how deep am I hidden" now goes through `InMedium` / `SurfaceYOf` / `HiddenY` keyed on the giant's kind
(`GameServerGiants`): the same spawn, path, hearing (`VibratesWater`: the first block under the source, within two cells, is
water — a pier, a raft and the shore are silent; `GiantRules.CarriesThroughWater` says which sources the water carries: a
swimmer, a boat, the fish's steps, a hard landing, a blast — not mining, not a thumper), the same strike, plus
`StrikeBoatsNear` (hull damage twice the strike, a parked boat too). Effects: `sea_breach` / `sea_strike` / `sea_dive` /
`wake`. Tests: `LeviathanServerTests`, `GiantRulesTests`.

## 34. Generation 18 — the gas giant and the sky giant (#2112, 2026-09-27, Justus' "where are the gases?")

**A world class with no solid surface.** Marcel's decisions: cold (−120 °C) **and** toxic; the `LoneGiant` system's planet
becomes a gas giant on generation-18 galaxies plus an outermost-orbit roll; sky cities carry a breathable pocket; rings on
about three in five; the sky giant is passive — a spectacle. The class is one data row (`gas_giant`, `minTerrainGeneration`
18, `spawnWeight` 0) and one new type field, `seaFluid: "gas"` (`PlanetType.IsGasWorld`), plus `floatingIslands`.

- **The gas sea.** A third sea fluid next to water and lava: the `gas` block — a still liquid like oil (#2106: `liquid`,
  not `solid`, not `mineable`, **no drops**, so the pump refuses it), meshed by the client like water (`TraitWater`: the
  inset surface, corner light) but shaded as a haze of its own (#2128): every gas face carries mode 5 in TEXCOORD2
  (`TraitGas`), and `BlockAtlasTransparent` draws a world-space, domain-warped noise field in the gas tile's darkest /
  average / brightest tones (`BlockTextureAtlas.PublishGasPalette` → `_Sc_GasLo/Mid/Hi`) that the gale drags along, with
  two or three wisp layers sampled under the surface along the view ray, paling and thickening towards the horizon,
  only lightly dimmed by island shadows (a crisp block-stepped shadow on a fog bank read as a floor) and thinning softly
  where something breaks the surface — no tile grid, no waves, foam, reflection or deep-water blue. The calibration takes a gas branch before the water
  one: `SeaLevel = MaxHeight + GasSeaRise` (6), so the gas floods the **whole heightfield** and nothing of it ever shows —
  every column is a sea column, there are no ponds, rivers, beaches or ice (`waterAbundance` 0), and `SeaIsGas` answers
  for the far terrain (`FarSurface.Gas`), the minimap, the pads and the server. The contact rule (`GameServerGasGiant`):
  `GasContactDpsAt` — the feet cell or the cell under them is gas → `GasContactDps` (30, twice lava, **no armour**), dense
  gas → `DenseGasContactDps` (45), death line `srv.death.gas`; an animal that falls in burns the same way (`BurnDpsFor`);
  a giant never does.
- **The dense gas (#2134).** Under the gas there used to be the type's ordinary stone heightfield (with ores and data
  caches), and a player sinking into the see-through gas looked straight onto its rock faces. Now `FillColumnCells`
  decides a gas world's whole column below the sea surface in one place, before the bands and the sea fill: light `gas`
  down to `DenseGasTop` = `SeaLevel − GasSeaDepth` (8), a flat line; under it the **`gas_dense`** block (a still liquid like
  the gas, no drops) all the way to the bedrock floor, which stays where it was (`FloorDepth` under the old heightfield —
  the void rescue still finds ground). No rock, ore or cache is generated under the gas any more; a deck's column keeps
  its gas only down to the dense line. The client meshes the dense gas on the gas path (`TraitWater` + `TraitGas` +
  `TraitDenseGas`), but it also faces the light gas above it — that top face is the "floor" of the gas sea — with mode 6
  in TEXCOORD2: `BlockAtlasTransparent` draws the gas palette darkened and pulled towards violet, a warp that itself
  moves (so the body wells up and folds in place instead of drifting past), nearly opaque, with three noise fields (cheaper
  than the sea's haze); the Built-in fallback draws its darkened tile (the gas tile × 0.34, alpha 0.92 — no asset of its
  own). With the eye in the gas, `WeatherFx` draws an amber gas wash instead of the water blue; in the dense gas a dark,
  near-opaque wash with two layers of a procedural tileable noise drifting against each other. The swimmer sinks there
  (3.5 blocks/s idle, Jump only climbs 1.2 blocks/s, strokes × 0.4), and the climb-out assist counts the still liquids
  (by the `liquid` flag) like water, so gas over the head is no longer "open air" and gas ahead is no bank to mount.
  **Deliberately ungated:** the change applies
  to every gas giant (generation ≥ 18), like #2128 — only natural cells under the gas change, which nobody can reach alive;
  player deltas are kept as always. The `gas_giant-gen18` golden was re-pinned.
- **The islands.** The classic floating-island tiers (`FloatingIslandTier`, 1–3 tiers from `BaseHeight + 28`) over a
  low, flat heightfield (`baseHeight` 40, `amplitude` 6): tier 0 hangs just over the gas, the lower stalactites dip into it.
  They are **bare rock** (#2128): `GetExtraBands` skips the meadow pool (`IslandPond`) and the rim waterfall (`Waterfall`)
  on a gas world — both are water on every other floating-island world, and hung curtains of water from the island rims
  into the −120 °C gas. The islands are the only ground: the roster is **all fliers** (`GenerateRoster` re-rolls every non-Air slot with a
  salted seed on a gas world — the type is gated, so no older roster moves), and a settlement seats **only on an island**
  (`GameServerSettlements`: `wantIsland` is forced, the guaranteed search returns false instead of a ground seat — a
  build too big for an island has no spot).
- **The animals and the machines keep out of the gas (#2583, #2586).** For the creature probes the gas is neither ground
  nor water, so every hover band used to be measured from the heightfield buried under it: the fliers hung in the gas and
  burned (91 of 102 spawns within a second, the spawner refilling for good). On a gas world an airborne animal's band
  is measured from the gas surface at the least (`LiftOutOfGasSea`: `SeaLevel + 1` — a body already in the gas rises
  out), a spawn measures from the real top of its column above the gas — an island of any tier, a deck, a build — or
  from the gas surface (`GasColumnAirRestY`), `SpawnSpotClear` rejects every spot where `GasContactDpsAt` burns, a
  flier never perches on or drops into the gas (one that is in it pops straight up to its band), and nothing that walks
  steps from dry footing into it (`StepsIntoGasSea`, companions included). The same hole held for the **planet machines, a lone robber and a
  base's scouts (#2586)** — placed from the generator surface, the machines burned one after another on the same spot:
  their placement probes from the real column top (`GroundProbeRefY`), a walking robot or a robber with no island or
  deck under it is not placed (`FeetInGasSeaAt`, also in `BanditColumnRejected`), a walking robot treats the gas as a
  wall (`WalkerStepsIntoGasSea`, its walk and a shock-glove push), and a scan-drone crosses open gas at its hover over
  the surface (`GasSurfaceFloorFor`, as it crosses a lake). A structure's legacy ground seat (`FootprintWet`) counts the
  whole gas sea as wet. The sky giant keeps its own altitude.
- **The decks.** Every landing pad of a gas world is a **metal deck** (`LandingPad.Deck`, `LandingPadFlatten.Deck`, flag
  32 in the pinned pads, code 3 on the far-terrain wire): `DecidePad` seats it at `SeaLevel + IsletRise` like an ocean
  islet, and `FlattenLandingPads` builds a platform instead of a mound — a `steel_floor` top over three blocks of
  `metal_panel`, gas again below, no beach slope, an `energy_fence` rail around the plateau rim with a `light_white` every
  seventh post, no flora.
- **The sky cities.** `InSkyCityAir`: on a gas world every inhabited settlement on an island holds a pocket of air over its
  footprint (a 6-block margin, 12 blocks over its roofs; an abandoned one has lost it) — life-support source 5,
  `ui.hud.city_air`. The base-air idea for a place nobody founded.
- **The galaxy.** `UniverseGenerator.ApplyGasGiants` runs after the generic gen-1 retype: for every system but the start
  system, the lone giant's planet (`SystemArchetypes.ForIndex`) becomes the gas giant, any other system's **outermost**
  planet rolls one in `GasGiantOuterOrbitChance` (40/256), both ring in `GasGiantRingChance` (154/256) if they had no ring;
  the first breathable planet and a once-per-galaxy landmark are spared, moons keep their types. The generic roll never
  picks the type (weight 0). A description below generation 18 keeps every body's type (`GalaxyLayoutRegressionTests`
  pins generation 0).
- **The sky giant** (`CreatureBodyPlan.SkyGiant`, `GiantRules.HostsSkyGiant`, `CreatureGenerator.GenerateSkyGiant`, id
  `gi_sky_giant`): a 40–80 block passive sailer rolled outside the roster. `TrySpawnSkyGiant` puts it on a **lane** 120–200
  blocks from a player — a ring of 70–130 blocks around a centre, 42–70 over the gas — and `TickSkyGiant` runs it round
  the ring at the species' pace while the centre wanders to a new spot every two minutes; it bobs, calls every half minute
  (`WorldFx` `skycall`, the clip `sky_giant_call`), never lands and never strikes; a hit only makes it climb for twenty
  seconds. It is hit along a **trail** of its own recent positions (`GiantRuntime.Trail`, a capsule per span,
  `SkyGiantAimPoint`), which is also how the client draws it (`SkyGiantView`: the head's local track, follow-the-leader).
  Achievement `sky_giant`, `/giant sky`.
- **Glue per key:** `Sky.GradeFor`, `UrpScenePost` (the ice mood), `SpaceView` (the `gas` tile is the whole face of the
  sphere; the amber storm shell), `WorldMinimap`, `MusicLibrary` (toxic), `ClientAudio` (`amb_gas_giant`),
  `GameServerShipAi` (`vega.hint.world.gas_giant`), test lists (`TerrainTagsAndGenerationTests`, `ToxicaMaximaWorldTests`).

Tests: `GasGiantWorldTests` (the data, the flooded heightfield with islands above, the galaxy placement, the all-flying
roster, the sky giant's rules), `GasGiantServerTests` (the deck, the contact rule, the city air, the sky giant, the
animals, machines and robbers kept out of the gas), golden `gas_giant-gen18`.

## 35. Generation 19 — the intercity monorail (#2125, 2026-09-28, Justus' idea, Marcel's rules)

**A working train line between two towns.** Marcel's decision on Justus' "abandoned train stations": no tickets, no ID
cards, no vending machines — if a world has at least two towns, then with a certain probability (60 %) one line connects
two of them, and it works: a station at each end (considered when the towns are generated), pylons along the route, a
clear corridor, and a public train you can ride whenever it is there and waiting.

- **The gate.** `WorldDescription.IntercityRailGeneration` = 19 (`CurrentTerrainGeneration` 18 → 19). Nothing in the chunk
  pipeline changes — the line is a server-side stamp after the settlements — so every chunk of every generation stays
  bit-identical and no golden moves; the gate only keeps a line from ever growing into a world created before it.
- **Eligible towns and the roll.** Inhabited settlements of tier `town` or `city` on the ground (not villages, hamlets,
  ruins or sky-island towns); at least two, then the `intercity` chance (0.6, `data/structure_types.json`; a set
  `ServerConfig.IntercityRailChance` overrides it, #3517) on a lane of its own
  (`seed ^ StableHash("intercity:" + body)`), so no other stream moves. The city world has one composed city, a restricted
  type (Titas, Valuma) stamps no settlements, a gas giant's towns stand on islands, an airless body has none — no line.
- **The pair and the route.** Closest pair first (wrap-aware centre distance, at most six tries); the stations face each
  other on the dominant axis; the route's free part (lead to lead) must be 16–960 blocks. Pylon tops follow the generator's
  surface (`SurfaceHeight`, water surface + ice, lava + 3) two blocks over the highest ground of their spans, limited to a
  1-in-4 grade from both stations; a pylon taller than 36 or in lava, more than 4000 cells of cut terrain, or a station or
  span on another settlement, a pad or the wreck site fails the pair deterministically. Planning reads no chunk.
- **Reserved, pinned, stamped once.** `StampIntercityRail` runs directly after `StampSettlement`, so every later stamper
  (ruins, bandit camps, factories, monuments via their reserved lists; vaults, data cubes, chests, unique sites via
  `OverlapsAnySettlement`) keeps clear of the stations and the route. The decision is pinned in the placement records
  (`rail_line`/0 with the pylon tops, `rail_station`/0,1), the voxels are written once (feature `intercityrail`).

The stations, the corridor carve, protection, the public train and the map markers are described in
[MONORAIL.md](MONORAIL.md) §"The intercity line". Tests: `IntercityRailTests`.

## 36. Generation 20 — the abandoned monorail stations (#2166, 2026-10-02, Justus' idea)

**The ruin of an old station on some worlds.** Justus' original "abandoned train stations", built a generation after the
working line: a fallen station hall out in the open country — the working station's ground plan with a caved-in roof,
dark lamps and edges, a derelict wagon on the track bed, the dead line beyond, salvage and station notices. Marcel's rail
rules hold (no tickets, no ID cards, no vending machines).

- **The gate.** `WorldDescription.RailRuinGeneration` = 20 (`CurrentTerrainGeneration` 19 → 20). Like the intercity line it
  is a server-side stamp, so every chunk of every generation stays bit-identical and no golden moves; the gate only keeps
  a ruin from ever growing into a world created before it.
- **Which worlds and the roll.** Not void, not a gas world, not airless, no structure whitelist. At most one per world:
  the `rail_ruin` chance (0.35, `data/structure_types.json`; a set `ServerConfig.RailRuinChance` overrides it, #3517) times
  the structures-frequency factor (clamped to 0..2), rolled once with
  `LaneRoll(seed, "railruin:" + body)` — its own lane, so no other stream moves.
- **Reserved, pinned, stamped once.** `StampRailRuins` runs directly after `StampRuins` and keeps clear of the pads, the
  wreck site, every settlement, the intercity line and the ruins of the same load (`LoadedWorld.RuinFootprints`); every
  later stamper keeps clear of it (bandit camps, factories, monuments via `AppendRailRuinReservations`; the wreck, vaults,
  data cubes, chests and unique sites via `OverlapsAnySettlement`). The decision is pinned in the placement records
  (`rail_ruin`/0, `Template` = `heading=N`, a skip when the roll says no), the voxels are written once (feature
  `railruins`) and, like every ruin, are not protected.

The hall, the wagon, the dead line, the salvage and the station notices are described in [MONORAIL.md](MONORAIL.md)
§"Abandoned stations". Tests: `RailRuinTests`.

## 37. Pre-built circuits and crystal vaults (#2260, 2026-10-04)

Structure templates may carry **Crystal Net devices with settings** (`TemplateCell.Mode` / `Config` / `Label`); the
station and settlement generators and every composer turn them into `crystal` markers (`TemplateDevices.Marker`,
data `mode|config|label`) that `TemplateTransform.QuarterTurn` carries along. When a settlement is stamped its markers
are queued and registered as **world circuits** after the net has loaded; a station registers them when it is
stamped. A world circuit's owner is `@world`, it has a budget of its own (8 networks, 8 sensors) and a cell over it
stays a plain block. Shipped: a light switch (ON) in every station arrival hall, the lamp switch of the iron flat.

**Crystal vaults.** One in three **fresh** buried vaults (chosen by a hash of the vault's position, never from the
vault loop's random stream, so every other vault's loot rolls stay as they were) gets a bonus niche behind its north
wall: a two-high phase-block door, an AND logic block above it pointing down, two hidden switches in the west and
east walls whose glowing wires run along the top of the walls to the gate, and a lamp on each wire that shows which
switch is ON. Both ON — the door opens. The blocks are written once with the vault (#467, flag `crystalvault:x:z`);
the niche's loot has a generator of its own and is re-derived on every entry like the vault's. Opening it counts as
*Safecracker* for everyone in the chamber. A vault stamped before crystal vaults existed stays as it was.

## 38. Generation 21 — the spectacle package (#2331: #2332–#2343, 2026-10-05)

Marcel's ask: really far-out terrain on top of the landform families — crossing arches, stone bridges, fossils
surfacing from the ground, giant overhangs, cave entrances you fly into, impossible table mountains, thin towers with
an island on top. `WorldDescription.CurrentTerrainGeneration` is **21** (`SpectacleGeneration`); every family is a
row in a table that already existed, gated on a profile flag `WonderFor` sets from generation 21 only, so every
classic / gen-1 / gen-3 golden group stays byte-identical. All families gate on **tags** (`arches`, `pillars`,
`portals`, `fossil` joined `TerrainTag`), never on a key; `PlanetType.SpectacleDensity` (1 = a find, 4 = the
landscape) scales a family's cell chance up and its pitch down (`SpectacleCell`). Each family's cluster rolls are a
pure function of the cell hash, memoised in a `CellCache<T>` (the #712 lesson of the worm cache).

### 38.1 The infrastructure

- **Band material and the crown (#2332).** `ColumnBand.Material` and two kinds: `Rock` (solid of the material, the
  deep block when Air — bars, decks, visors, ribs) and `Crown` (the biome's surface and sub-surface on top of the
  material — pillar crowns and balconies). Both are written before the sea fill like the material bands, so a bar
  through a bay stands in the water. `MaxColumnBands` 10 → 16 (scratch only). The generation-21 kinds live in
  `AppendGen21Bands` (`NoInlining`, the #1740 rule) behind `AppendGen3Bands`. A crown wears the biome of ITS height
  (`ColumnProfile.CrownSurface/CrownSub`: alpine meadow, snow or ice on a crown 90 up — and a pond up there freezes),
  not its foot's. From generation 21 every island / crown band grows its own flora (older worlds plant the highest
  band only). `WonderProfile.BandMaterial` = sandstone on butte / wind country, basalt on volcanic, ice in the deep
  cold, else the deep block.
- **The far view sees bands (#2333).** `WorldGenerator.TryGetHighestBand` / `HighestBandTopInSquare`; the server's
  `FarColumnBand(surfaceY, seaLevel, bandTopY)` stretches a far column's streaming band up to the highest band top — sky
  islands are seen from afar now too. The minimap stays height-only on purpose.
- **Floating bands are slabs in the far view, not mountains (#3958–#3960).** #2333 first made the highest band's top the
  far sample's top, and the far height field then drew every sky island as a mountain down to the ground.
  `FarTerrainSource.Sample(x, z, detail, floats, out count)` now reads all of the column's bands (`GetExtraBands`, sorted
  by bottom): a band whose bottom lies within `AttachGap` (3) of the column's top rests on it (a crown on its pillar, an
  afloat island, an iceberg) and raises the height field as before; a band with a wider gap goes into the column's
  `FarFloat`s (up to `MaxFloats`, touching bands merged), followed by its waterfalls. `FarPatchBuilder.Floats.cs` draws
  each float of a point the patch owns (the half-open grid, so a shared point is drawn once) after the height field: a
  block slab one far cell wide — top face in the band's surface colour, bottom face and the side spans the neighbour's
  slabs do not cover in its side block (the deep block, a bar's rock, ice) — or, for a waterfall, a curtain half a cell
  wide of four water-flagged faces the shader tints like the far sea. A build from the server's far tiles that stands
  over a slab (its top above the slab's bottom) raises that slab instead of the height field (#3960); a build floating
  free in the air still shows as a raised column (the far tile carries only its top). The shapes carry their own discard
  radius (`FarPatchGeometry.FloatInnerRadius`, written to TEXCOORD0.x by `FarTerrainView.ToMesh`): on the far level the
  near level's whole reach, so a coarse 32-block slab never stands beside the fine 8-block one in the levels' 96-block
  overlap ring. No wire or save change; the `FarTerrain` shader is unchanged (both faces drawn, the column mask applies).
  Tests: `FarTerrainFloatTests`.
- **Pads and structures read bands and voids (#2334).** `WorldGenerator.Placement.cs`: `ColumnHasBandAbove`,
  `ColumnHasVoidBelow` (mega-caverns, tunnels, daylight halls within a depth), `FootprintClear` (centre + corners).
  The pad search (`LandingPadSearch`) skips covered columns (`FootprintCovered`); `SeekSeat`
  rejects a footprint under a band or over a void shallower than `StructureFoundationDepth` (10) in every ring. Both
  probes answer nothing below generation 21, so pinned pads and frozen placements never move — and the last resort
  stays what it was: `FlattenLandingPads` shears everything above a pad. This closes the 09-09 audit's open item
  (structures never read the underground) for the new worlds.
- **Stamps on band tops (#2335).** `WorldGenerator.BandTopsGen21.cs`: after the ground stamps, every crown / island
  band top on a generation-21 world rolls trees (the biome's palette through the shared `BuildTreeOfKind`, three times
  the ground density, the rim rule: the trunk's four neighbours stand on the same deck within one cell), boulders, a
  rare-ore clump (types with rare veins) and a data cache (~one per crown of 600 columns) — own salts, air only.

### 38.2 The forms

- **Pillar islands (#2336, `WorldGenerator.PillarsGen21.cs`, tag `pillars`).** One cell (pitch 900, 35 %) grows
  1–3 islands (up to 12 on a dense type): one stem (60 %) or two (40 %), r 4–10, 40–90 tall, sheer (`pow 0.2`),
  every stem of a cluster topping out level (anchored to the raw ground under the cell centre); 0–3 balconies per
  stem (half-disc `Crown` bands r stem + 3–7, 2–4 thick, each on its own bearing, a seep waterfall off one in five
  on wet worlds); a crown r 8–24 (an oval over two stems), 6–14 thick, a lens with stalactite tapers under its rim,
  a meadow pond (`IslandPond`) in 60 % on wet worlds spilling an endless `Waterfall` band down the rolled side, 15 %
  two-storey (a `Rock` stem and a smaller crown on the crown). The climber stops under a balcony; the rope gun pulls
  over its edge — the pillar is a climbing puzzle by construction.
- **Arch lands (#2337, `WorldGenerator.ArchesGen21.cs`, tag `arches`).** One cell (pitch 1400, 40 %) grows 3–7
  arcs (spans 20–70, bearings from the eight) crossing in plan at different heights, or (25 %) an arch ROW of 2–4
  arcs end to end sharing their abutments; 20 % of arcs carry a second deck on the same pillars; one arc in some
  clusters has fallen (pillars only, `scree` paint and the `arch-rubble` prop row between them). An arc is a tube
  around a parabola: abutment pillars (the row's offset, level with the bar's top) and one `Rock` band per arc that
  covers a column — the underside rising from the pillar tops to the apex, the thickness three at the apex growing to
  6–8 at the abutments. The classic single arch (#706) keeps its place.
- **Bridge mesas and the impossible tables (#2338, `WorldGenerator.MesasGen21.cs`).** `mesa-cluster`: 2–4 tables of
  ONE height joined by `Rock` decks 5–9 wide, 3–6 thick at rim height, one deck in three broken (rubble below). The
  classic table's own cell rolls a variant from a re-hash (three of eight plain): **Visor** (the cap reaches 8–20 past
  the wall as a 4–7-thick band following the cap's swell), **Ring** (the ground is the core alone, the outer third a
  band over air), **TwoStorey**, **Tilted** (3–8° along a bearing) and **Holed** (2–4 rock gates); `TableMountainOffset`
  takes the profile for it. A quarter of the big tables carry an **abri** (#2339): a worm family along the wall foot.
- **Wave rocks (#2339, `WorldGenerator.OverhangsGen21.cs`).** An oriented ridge (half-length 30–65, rise 12–25) with
  a gentle back and a sheer front; past the front a `Rock` band 6–10 out, 3–5 thick, drooping to its lip, air below.
- **Cave portals and daylight halls (#2340, `WorldGenerator.HallsGen21.cs`, tag `portals` or `karst`).** Portals
  are a worm family riding the massif cell: a mouth of radius 7–9 at the flank's foot climbing into the mountain hall.
  A **daylight hall** has a cell of its own (pitch 1700): an ellipsoid whose floor lies 40–90 under the raw ground and
  whose top 6–12 OVER it, so the roof breaks open where the terrain is at or below the centre's ground. Under the
  skylight the column phase moves the surface DOWN to the hall floor (`ComputeColumn` at its first line): flora,
  trees and props (`DaylightHallFloorAt`) grow on the floor, a lake fills the lowest 40 % of the bowl on three in five,
  the floor is never flooded by the sea line (a sealed bowl), and no river, beach or seabed paint reaches it; the
  roofed rim is written as a mega-cavern span. A walk-in worm (`hall-portals`) cuts from outside down to the floor.
- **Fossils (#2341).** Three **monument archetypes** (`MonumentGenerator.ArchetypesGen21`, built from `bone`, no
  runes): `fossil_sauropod` (a 36-long skeleton on its side, ribs curving to the ground, neck, skull, tail, legs),
  `fossil_skull` (a hollow dome 11 across with eye sockets and a mouth you walk into), `fossil_serpent` (a spine
  winding over the ground for fifty blocks). A generation-21 world draws its monuments from that pool; scanning
  `bone` AT a fossil pays like reading runes (`GameServerScanning`, `ui.scan.monument.fossil_*`), a bone pile
  elsewhere is a material. `WorldGenerator.FossilsGen21.cs` (tag `fossil`): the **fossil ridge** row — a spine
  mound with a bone line painted two deep down its crest, a skull dome painted bone four deep, ribs as `Rock` bands
  of bone standing as a vault over the spine (one cell in seven is a **giant**: skull r 15–25, spine 120–200, ribs
  20–40 tall); and the **bone stratum** — one bone layer in every third period of the sediment strata.
- **Four planet types (#2342, `minTerrainGeneration` 21, `spectacleDensity` 4, `guaranteedOnce`):** `arch_lands`
  (Bogenland: arches, bridge mesas, table variants, abris, wave rocks, rainbow strata), `pillar_world` (Säulenwelt:
  pillar islands in groups, halls as karst country, fog), `hollow_world` (Hohlwelt: portals, daylight halls, mountain
  halls, cave flora), `bone_desert` (Knochenwüste: bone strata, fossil ridges and giants, fossil monuments, dead
  forests, salt pans). Names and descriptions in all fourteen locales; name flavours borrow their kin's.
- **Findability (#2343).** `UniverseGenerator`: a generation-21 description retypes 64/256 (25 %) of the eligible
  bodies instead of 46/256, and `ApplyGuaranteedTypes` (after the gas giants) gives every `GuaranteedOnce` type the
  retype pass missed to the eligible planet with the smallest hash of the original systems — never the start system,
  the first breathable planet, a landmark body or the gas giant. The larger share comes with a keep rule
  (`FirstPlanetOfEachType`): the first planet of every type the classic roll produced is never retyped and never taken
  for a guarantee, so "the first planet of the start type" — the server's start pick — stays the body the classic
  layout rolled instead of being wiped from one galaxy in four (the server would then force the start type onto the
  galaxy's first planet). The gas giant pass predates the rule and still takes its lone-giant and outer-orbit bodies.
  An older description keeps 18 %, no guarantee and no keep rule. From generation 43 the civilizations' guarantees
  (an ocean world for the Grand Technicians) run right after this pass by the same rules (§58).

Tests: `Spectacle*Tests` (one class per family, each proving the form by its defining property over seeds, absent
below generation 21), golden groups `arch_lands-gen21`, `pillar_world-gen21`, `hollow_world-gen21`,
`bone_desert-gen21`, `desert-gen21`, `karst-gen21`. Known limits: a tree under a crown can run its trunk into a
crown that hangs within 18 of the ground (rare); bone has no second use yet (a fertiliser mechanic would give the
bone-meal recipe a point); the hall's skylight follows the cell centre's ground, so a hall under a hill is mostly a
sinkhole with overhanging rims.


## 39. Generation 22 — oil you can find (#2377: #2370–#2375, 2026-10-07)

**Why.** Oil (§33) is the only source of lubricant, and lubricant gates the jump generator, the drill tier, the speeder,
the fabricator and the clone tank. Measured with the real generator: a living world of the default size carries 7–21
pockets (mean ≈ 13; 50 hotspot cells × 0.25), their tops lie ≈ 75 blocks under the surface (median), the nearest pocket
is ≈ 600 blocks away — and the terrain scanner reached 20 blocks. Nothing on the surface pointed at a pocket. Gated on
`WorldDescription.OilSeepGeneration` (22) through `WonderProfile.OilFullHeight` / `OilSeeps`; every older chunk is
bit-identical (golden `jungle-gen22` equals `jungle-gen18` at the sample columns).

- **The half-height (#2370).** `TryGetHotspot` keeps a cell when `(h & 0xFFFF) < 0x4000`, so bits 14 and 15 of a pocket's
  hash are always clear — and ry read bits 8–15. From generation 22 `OilHalfHeightByte` reads bits 56–63 (the pocket's
  bit budget: 0–15 chance, 16–25 rx, 26–32 depth, 33–35 the seep, 36–55 the hotspot offset, 56–63 ry). Oil per pocket
  ≈ 465 → ≈ 975, the tallest column 4 → 10; the tar shell stays sealed (the inner ellipsoid is the outer shrunk by the
  shell on both axes, which keeps every oil cell's axis neighbours inside the outer span).
- **The seeps (#2371, `WorldGenerator.OilSeepsGen22.cs`).** A pocket seeps when `(h >> 33) & 7 < 3` — three in eight.
  Columns within 1.5 of the pocket's centre carry a **tar chimney** from the shell's top to the ground; columns within
  3.2 carry a two-cell **tar patch** at the ground; the centre and its four axis neighbours wear an **oil puddle** as the
  ground cell where no water stands over it (`waterTop <= seabedY`). `TryGetOilPocketSpan` returns the seep span with the
  pocket span (`ColumnProfile.OilSeepLo/OilPuddle`), and the y-loop claims it right after the pocket branch — before the
  topsoil, the tunnels and the caves, so the trail runs unbroken; the mega-cavern, the sub-surface rivers and the geode
  still win. Tar, never oil or air, in the chimney: oil cannot be breathed in and an open shaft is a fall trap. The
  column flora skips a seep column; `OilSeepNear` (the keep-clear radius 4.7) keeps trees, giant trees, giant flora,
  giant mushrooms, Fifi plants, geysers and the set dressing off the patch; `FootprintTouchesOilSeep` (inside
  `FootprintClear`) keeps settlement buildings off it. A landing pad still wins (it is flattened last).
- **The oil echo's query (#2372).** `FindOilPocketsNear` walks the hotspot cells round a point (a cell's middle answers
  for its pocket through `TryGetHotspot`) and returns every pocket within the radius, nearest first, with the generated
  oil span of its centre column — a handful of hash evaluations, no chunk. The server's terrain scanner (`AddOilEcho`)
  asks it for 800 blocks, checks the live world at the pocket's heart (centre + four columns 3 off) so a pumped pocket
  falls silent, and sends the top oil cell in `OreScanResult.OilX/Y/Z` plus a ping.
- **The gas giant (#2375).** It counts as living, so `HasOilPockets` was true — but its gas sea fills the column before
  the oil branch, so not one oil cell was ever written. `SurveyResources` and `CarriesOilPockets` now exclude gas worlds,
  and `OilSeeps` is never set on one.

Tests: `OilSeepsWorldTests` (the half-height on both sides of the gate, generation 21 = generation 18 pocket for pocket,
three in eight seeps, an unbroken chimney with a puddle and nothing growing on it, no seep below 22, the echo query
against the pocket function, the gas giant), `OilEchoTests` (the scan finds the nearest pocket, a pocket pumped dry at
its heart falls silent, the real scan pings, no echo on a dead world, the bio-lubricant recipe), golden `jungle-gen22`.

## 40. Generation 23 — a gas giant in almost every system (#2437, 2026-10-09)

Justus flew his whole 12-system galaxy and reported "no gas planet anywhere". He was almost right: generations 18–22
placed a giant in every Lone Giant system and on the outermost orbit of any other system with a 40/256 roll — about one
system in four, and his seed had rolled no Lone Giant and a single outer-orbit hit, hidden in the unnamed catalogue
system he skipped. About 4 % of galaxies had none at all.

`WorldDescription.CurrentTerrainGeneration` became **23** (`GasGiantPerSystemGeneration`). `UniverseGenerator.ApplyGasGiants`
keeps the old roll for a description below 23 (the galaxy is re-derived from the seed on every start, so a saved world's
pinned generation keeps its planets), and from 23 on:

- the start system never changes — and neither does **the planet the server picks as the start**: the first planet of the
  configured start type anywhere in the galaxy (`GameServer.LoadWorld`), often an outermost orbit. The server hands that
  type to the generator (`UniverseGenerator(seed, description, content, startPlanetType)`, from the persisted
  `WorldMetadata.DefaultPlanetType`, so every load re-derives the same galaxy) and `ApplyGasGiants` finds the pick before
  its first roll and never retypes it. Without this, the first CI run of the package had seed 7 / `rocky` start on a
  different world (`SuitGearTests`' hard-coded positions) and eleven of forty default seeds lose their start planet;
- a Lone Giant keeps its giant exactly as before;
- every other system with at least `GasGiantMinPlanetsPerSystem` (2) planets puts a giant on its **outermost orbit** with
  `GasGiantOuterOrbitChancePerSystem` = 218/256 ≈ 85 %;
- a system with at least `GasGiantSecondMinPlanets` (4) planets additionally rolls its **second-outermost orbit** with
  `GasGiantSecondOrbitChance` = 90/256 ≈ 35 %;
- the galaxy's first breathable planet and the once-per-galaxy landmarks are never retyped (`MakeGasGiant` skips them);
- rings as before (`GasGiantRingChance`, about three in five).

The new rolls read their own hash salts (`Noise.Hash(seed ^ 0x6A5, si, 3|4, 0x2437)`), so the ring draw of a giant that
would have rolled under the old rule is unchanged. `GasGiantPerSystemTests` pins the structure (only the two outer orbits,
a second giant only from four planets, one-planet systems untouched, ≥ 70 % of eligible systems with a giant) and that a
generation-22 description still obeys the old rule. The system chart paints a gas giant in its own amber and half again
as big as the other dots (`SystemMapWidget.GasGiantColor` / `DotScale`), visited or not.

## 41. Generation 24 — sealed water (#2516, 2026-10-13)

The water model of #2515 (§8, [ADR 0017](adr/0017-water-classes-finite-still-water-and-bounded-falls.md)) makes still water
above the sea line finite and bounds every flow. What it cannot do is close a side the generator left open: a cave carved
beside the sea, a pond filled to each column's own ground (a stepped surface that stands above its lower neighbours), a
river cross-section flat at the centreline's height above a low bank, a pond on a one-block spike. In a generation-23 world
those are thousands of cells near every spawn (on the tester's seed: 2 044 sea cells touching cave air and 1 613 pond cells
with air beside them within 256 blocks), all dormant until a player touches them — then a pond drains or a cave fills.

`WaterSealGeneration` is **24** (the current generation is 27 since §44). From this generation:

- **Caves keep clear of water.** The chunk fill reads the four neighbouring columns' fluid spans (`seabed + 1 .. water
  top`, memoised column profiles) and carves no blob-cave or worm-tunnel cell at those heights; a tunnel never opens the
  bed under a column's own fluid. Lava counts as fluid here too.
- **One flat level per pond** (`WorldGenerator.WaterSealGen24.cs`). The 4-connected pond-mask columns form one pond; its
  level is the lowest ground among the columns that touch it (`PondLevelAt`, memoised for the whole component). A pond
  column holds water to that level when its ground stands at most `PondMaxBank` (2) above it — it is dug out to a bed at
  least one below the level — and stays dry land otherwise; a pond whose rim dips to the sea line is no pond. A component
  over `PondComponentCap` (4 096 columns) keeps the classic per-column fill — every column of it reaches the cap, so the
  verdict does not depend on which column asked, and a search that meets a column an earlier search of the same
  component memoised takes over that verdict at once (no huge component is walked again column by column).
  `SurfacePondDepth`, `TryGetWaterSurface` and the hot-pond lava query
  answer from the same rule (`TryGetSurfacePond`). One sample (meadowlands, seed 7, 257 × 257 columns): 2 408 → 595 pond
  water cells — ponds are flatter and smaller.
- **The level costs a search.** A query inside the pond mask walks the whole component, up to the cap; each column it
  examines cost about 19 µs before #2759. Only neighbouring columns share the memo. Chunks and pad footprints are dense
  queries and cheap; scattered queries are not. The planet-map bake asked once per map pixel, and a generation-26
  landing map took 2–14 s (#2758). Previews therefore read `SurfaceSummary.Pond` (`MapPondAt`) and never
  `SurfacePondDepth`. That flag applies every pond gate short of the level: a superset of the real ponds, and the exact
  answer below generation 24. `PlanetMapPondTests` holds a bake to zero searches. Server queries stay exact; the
  raw-height slot (see "The landmark table" above) and one surface lookup per examined column make them about 1.5×
  faster.
- **No spike ponds.** The pond gate also requires every direct neighbour within two blocks of the column's ground
  (`PondFitsItsNeighbours`) — the ±2 slope sample could not see a one-block spike.
- **Rivers no higher than their banks.** A flowing reach's water drops to the lower of its two bank columns
  (`RiverField.Build(bankClamp: true)`, for water and lava rivers); no lips are raised. Pooled lakes and the along-flow
  steps of a reach are unchanged (the automaton treats river water as endless, and the fall rule bounds a step's spill).

`WaterSealGenerationTests` scans sample windows of three worlds (the tester's seed among them) for generated water with air
beside or below it — zero outside river columns and generated falls on generation 24, and the same scan finds the leaks on
generation 23 — checks that every pond holds one level, and pins `WaterKindAt`. New goldens: `varied-gen24`,
`meadowlands-gen24`, `river_lowlands-gen24`; every older group is unchanged.

## 42. Generation 25 — the wilderness folk (#2639, 2026-10)

`WildernessFolkGeneration` is **25** (the current generation is 27 since §44). Nothing in the chunk pipeline changed —
every chunk of every generation is bit-identical. The generation only gates two server-side features to new saves:

- **Lodges** — `StampLodges` runs in the boot stage "structures" right after the bandit camps: a small hut in the open land
  (`LodgeGenerator`, WorldGeneration, 13 × 13 × 9) with one or two residents and a yard per profession (a crop plot, a
  quarry face of the planet's own tier-1 ores, a woodpile with two grove trees, a drying frame). Placement records
  `lodge/i`, the camp seat policy, voxels once (`FeatureStamped("lodges")`), at most 6 per body, kept 40 blocks clear of
  settlements and camps; monuments and factories reserve them in turn. A protected box like a village (house + yard).
- **Wanderers** — transient named travellers met in the open; no world data besides the players' memory of them.

Mechanics, numbers and the NPC side: [WILDERNESS_FOLK.md](WILDERNESS_FOLK.md). New save data is additive only
(`WorldMetadata.NpcRefills`, the miners' refill registry) — no save-version bump.

## 43. Generation 26 — the hash-variety package (#2694, 2026-10)

`HashVarietyGeneration` is **26** (the current generation is 27 since §44). Choices that read a poorly mixed hash
read `StableHashing` (#2686: FNV-1a through a SplitMix64 finaliser) instead — for new saves only: a world of generation 25
or older keeps every value bit for bit, because its terrain, pads and stored edits are derived from them. Nothing in the
chunk pipeline reads the generation for this: the chunk goldens pass their circumference explicitly and do not move.

- **Body sizes (#2691).** `WorldConstants.CircumferenceFor(key, class, bias)` hashed the body id alone with `h·31+c`.
  Consecutive ids differ only in the last character, so `sys0-p0` … `sys0-p3` all came out 11 760 blocks — every
  planet of a standard system within one chunk of the others (100 % of the systems) — and every world had the same
  sizes per system index. `CircumferenceFor(key, class, bias, seed, generation)` is the world's size: from generation
  26 the base size is `StableHashing.Index` of the id mixed with the seed (its own salt) over the class band, the
  archetype bias (#549) applies on top exactly as before, and the result is rounded to whole chunks; below 26 it is
  the classic function. `BiasToward(…, seed, generation)` is its inverse, so `UniverseGenerator` still sizes the second
  twin like the first. On the server every path goes through `GameServer.WorldCircumferenceOf` (`GameServerBodySize.cs`):
  `LoadWorld`, the pad chooser and its weather, the ambient weather of unloaded bodies, a station's stored edits, the
  trader landings — and `ToNetBody`, which sends the value as **`NetBody.Circumference`** (an additive contractless field,
  no protocol bump). The client's views (orbit spheres and their map bakes, sky discs, the world map's weather layer,
  the landing-pad map) read it through `BodySize.CircumferenceOf` (Client.Core) and never recompute it; an older server
  sends 0 and the client falls back to the classic size that server uses. An older *client* on a generation-26 world
  sizes the orbit and sky views of other bodies with the classic numbers — cosmetic only: the walkable world always
  takes its circumference from the server (`WorldEnvironment` / `FarTerrainWorldInfo`). A view whose body is missing
  from the star map and is the world the player is on (the home body of the flight view, the pad map of the current
  world) takes the server's own value from the environment message instead of the classic formula.
- **Start planet floor (#2691, lead decision 2026-10-16).** The classic hash gave every planet of system 0 11 760 blocks;
  seeded sizes draw from the whole 5 000–12 000 band, and a world's settlement, structure and fauna density scale with
  its size (`sizeFactor = circ / 8000`), so the start world would have lost about 28 % of that density on average
  and about 57 % at the low end — and the tutorial's mission-board lesson needs a
  village. `UniverseGenerator.EnsureStartPlanetSize` (the server calls it in `BuildGalaxy` right after it picks the start
  body, next to the start ring and proper name, so every load re-derives it) leaves a start planet of at least
  `WorldConstants.StartPlanetMinCircumference` (9 600) alone and otherwise sets its size bias so it lands on
  `StartPlanetCircumferenceFor(id, seed)` — a seeded draw from 9 600–12 000 in whole chunks. Start worlds still differ;
  a twin start planet takes its twin along. Generation 25 and older: a no-op.
- **Colour families (#2692).** The per-world sky hue and cloud jitter (`AtmosphereTints`), the flora base hue
  (`FloraTints.ForWorld`) and the "auto" water colour (`FluidTints.ForWorld`) hashed `h·31+c` of the location id XOR the
  low seed word, so neighbouring bodies ("sys0-p1", "sys0-p2") picked the same palette family 83–85 % of the time
  (two independent draws: sky ≈ 18 %, flora ≈ 18 %, water ≈ 35 % — half the water palette is the classic blue). From
  generation 26 each pick reads a 32-bit word of the mixed hash of (location, seed) with its own salt
  (`AtmosphereTints.MixedWord`); palettes, weights, jitter and the cloud's contrast push are unchanged. The generation
  is a required argument of all four functions: the server passes the save's (`InitWeather`), the client the one the
  join told it (`OrbitLook.For(…, Game.TerrainGeneration)`; the planet-map bake already passed it to `FluidTints`).
  The per-species flora colours are not part of this wave.
- **Gravity (#2697).** A body's gravity multiplier (planets 0.8–1.6 g, moons 0.55–0.85 g, asteroids 0.35–0.55 g; it
  drives jump height, walk speed, the jetpack, fall damage and the colossus gate) read the low 16 bits of `h·31+c` of the
  body id XOR the low seed word. Consecutive ids move those bits by one, so every planet of a system had practically the
  same gravity (differences below 0.001 g). `BodyGravity.FactorFor(id, class, seed, generation)` is now the one formula:
  from generation 26 the mixed hash of the id salted with the world seed (its own salt) picks within the same class band,
  so the planets of a system spread over the band and differ between worlds; below 26 it is the classic roll, bit for
  bit. The server derives it in one place (`GameServer.WorldGravityOf`, `GameServerBodySize.cs`) for the loaded world's
  environment and the ship scanner's overview card, which therefore shows the gravity you land in; the client takes it
  from `WorldEnvironment.GravityFactor` and never recomputes it (no client change).
- **Settlement trade and quest givers (#2698).** A settlement's trade (`SettlementTradeFor`: what its vendors sell) and
  its board's quest giver (the quartermaster's coined name) came from the settlement NAME alone — about 45 names per tier,
  so "Karth Village" sold the same goods and had the same quartermaster in every world and on every body. From generation
  26 both come from the settlement's body-aware place key (body, name and world seed, [VILLAGE_LIFE.md](VILLAGE_LIFE.md)
  "Place keys and board rolls"), and so do the further vendors' trades; below 26 every value is the classic one. Details
  in VILLAGE_LIFE.md.

**Bit-frozen from the first release.** A generation-26 save derives its terrain from the seeded circumference and
re-stamps its settlements with the mixed picks, so `StableHashing`'s outputs and every generation-26 roll built on them
can never change again (like `StableHash`): `StableHashingTests.Outputs_AreBitFrozen` / `MixedCropPick_IsBitFrozen` pin
known answers, `HashVarietyWorldsTests.NewGeneration_SizesAndColours_AreBitFrozen` pins single sizes and colours and a
hash over a whole generation-26 galaxy, `BodyGravityTests.NewGeneration_Gravity_IsBitFrozen` single gravities and
`SettlementTradeAndGiverTests.NewGeneration_TradeAndGiver_AreBitFrozen` trades and quest-giver names. A different roll
needs a new function and a new generation. The classic values are pinned the same way (`BodyGravityTests` checks every
generation below 26 against the pre-change formula; `SettlementTradeAndGiverTests` does so for trades, vendor themes and
names) — and the same two suites show the spread: no two planets of a system share their gravity and every quarter of
the planet band is used; two namesakes on two bodies or in two worlds differ in trade about three times in four and
practically always in their quest giver; one settlement's quartermaster, board jobs, vendors and chain giver agree in
both generations, and a held chain keeps its giver's name.

`HashVarietyWorldsTests` pins the classic sizes and tints (single values and a hash over a whole generation-25
galaxy with archetypes) and shows the new spread: under 5 % of the systems keep all planets within one chunk, the
same system index differs between seeds, lone giants, swarms and twins keep their identity, the start planet is never
below the floor yet varies between seeds, neighbouring bodies share a colour family about as often as chance. `BodySizeClientTests` runs the real client against the real server (object
and encoded wire): every star-map body carries the server's size, the world you land on has it, and the orbit look the
client paints for a body is the sky the server ships there.

## 44. Generation 27 — sea ice is wet, world-seeded stations (#2738, #2739, #2756, 2026-10)

`WorldDescription.CurrentTerrainGeneration` is **27** (`SeaIceWetGeneration`, `WorldSeededStationsGeneration`). Nothing in
the chunk pipeline changed — every chunk of every generation is bit-identical; the generation gates two server-side changes
to new saves.

- **Sea ice counts as wet for structure placement (#2738).** `WorldGenerator.IsSurfaceWater` deliberately reads a thick
  sheet (≥ `LandableIceSheet`, 3 blocks) or a body frozen through as land — a ship may land on a frozen sea, and the
  landing pads, which anchor every structure search, keep that rule. The structure searches used the same query: ring 1's
  first-fit gate (`FootprintWet`) let a frozen sea pass and seated the build at `SurfaceHeight` — the seabed, under the
  ice — and the ranked rings (`EvaluateFootprint`) read the liquid surface under a sheet (a stilts deck inside the ice)
  and a body frozen through as dry seabed. A sweep over six seeds each of ice, tundra, glacier, frozen_ocean, icecap and
  boreal found structures seated below the ice on 26 of the 36 generation-26 worlds (settlements, bandit camps, lodges,
  pioneer outposts, factories, rail ruins, a unique site). From generation 27 (`GameServer.SeaIceIsWet`) both read any
  iced column as water: `FootprintWet` rejects it and `EvaluateFootprint` counts it as a wet sample whose surface is the
  ice top (`WorldGenerator.TryGetIceSurface`, a pure read next to `SurfaceIceThickness`). Dry land therefore wins, and a
  footprint that has to go onto the ice is a stilts seat with its deck one above the highest ice top: over liquid water the
  piles run through the sheet to the seabed, over a body frozen through they only bridge the gap above the ice (the sheet
  carries the deck and is never dug out for a foundation). The slope/shelf apron leaves iced columns alone, the unique
  sites (their centre column) and the loot chests skip them, and a chest's terminal fallback rests on the ice. This covers
  every kind seated by `TryPlaceSettlement` / `SeekSeat` — settlements, bandit camps, factories,
  lodges, pioneer outposts, monuments, ruins, rail ruins and the SPS labs (which keep their stricter `seatOk` test of §20);
  an intercity station over a frozen sea is now classified as stilts. The candidates are drawn before the gates, so a
  world whose candidate footprints touch no ice places exactly as before — note that even a warm world can freeze a pond
  high in its mountains (on ocean/71 a shelf seat over one became a stilts seat above its ice); a generation-26 world keeps
  every placement bit for bit (and a pinned placement record never moves anyway). The buried vaults stay underground by
  design.
- **The starter wreck leaves the water and the ice (#2756, same gate).** The crash site sits at a fixed offset from pad 0
  (`WreckAnchorFor`) at `SurfaceHeight` — under a sea the seabed, so on a frozen world the first goal of a new game could
  lie under the ice (frozen_ocean/4, glacier/6). From generation 27, when the anchor's footprint is wet (`FootprintWet`:
  water, sea ice or lava), `DryWreckSite` walks a grid around it (8-block steps, up to 96 blocks, nearest first by
  squared distance — integers only, so every platform picks the same spot) and takes the first dry footprint clear of the
  pads and every structure stamped before the wreck (`WreckSiteReservations` + `OverlapsAnySettlement`: those all
  reserved the anchor, not the new spot). Without one the wreck stays at the anchor and rests on the surface — the ice
  top, or the water line on open water (a swamp's wreck in reach of no dry land floats there) — in the usual half-buried
  pose; lava or a gas sea keep the classic seat. The pinned `wreck` record carries that height: from generation 27 a
  reload takes its `GroundY` instead of re-reading the seabed. Generation 26 and older, and every pinned record from
  them, stay bit for bit.
- **World-seeded station quartermasters and vendors (#2739).** The station twin of §43's settlement change: a station's
  quartermaster (`StationGiverNameFor`) and its extra vendors' trades (`StationVendorThemeFor`) came from the station id
  alone, and station ids repeat in every world (`sys0-st`, `sys0-st-local`, `pstation:<owner>:<n>`) — every world met the
  same quartermaster with the same vendors at "the same" station. From generation 27 both come from `StableHashing` of the
  id salted with the world seed (their own salts); the first vendor stays "traders", the station's identity. A chain
  step's default giver at a station (`ChainGiverFallbackName`) was coined from the place key `station_<n>` — a second name
  for the quartermaster; from 27 it is the quartermaster. Save keys never change. Details in
  [VILLAGE_LIFE.md](VILLAGE_LIFE.md) "Stations".

**Bit-frozen.** `StationTradeAndGiverTests.NewGeneration_QuartermasterAndVendors_AreBitFrozen` pins generation-27 names and
trades (they name people players know), `OldGeneration_QuartermasterAndVendors_ComeFromTheIdAlone_BitForBit` every
generation below against the pre-change coinage, and `FrozenSeaPlacementTests.Generation26_KeepsItsPlacements_BitForBit`
four sunken generation-26 seats and `Generation26_KeepsItsWreck_BitForBit` a sunken generation-26 wreck.
`FrozenSeaPlacementTests` also shows four formerly sunken frozen worlds seating nothing below the sea level or the ice at
generation 27 (every rolled structure placed, dry seats on ice-free columns, stilts decks above the ice and the water, the
starter wreck on dry land or on the ice — `FreshFrozenWorld_TheStarterWreckLiesOnDryLandOrOnTheIce` too) and two warm
worlds (coral_sea/1, swamp/67) placing everything but the wreck identically at 26 and 27; `StationTradeAndGiverTests` the spread
(the same station in two worlds practically always has its own quartermaster, extra vendors use every trade evenly) and,
on a boarded station at 26 and 27, one quartermaster name on the NPC and every board job — and from 27 on the chain
fallback too.

## 45. Generation 28 — the mixed meadows (#2833, 2026-10-19)

`WorldDescription.CurrentTerrainGeneration` is **28** (`MixedFloraGeneration`). A meadow used to be one plant: the patch
field of §6 picks ONE species per patch, and the pools held only a handful of species per host. Generation 28 widens the
pools and mixes the pick; every older generation keeps its chunks and its rosters bit for bit.

- **Twelve more wild species.** `flora_berrybush` (red berries), `flora_blossombush` (pink blossoms), `flora_featherbush`
  (feathery plumes, tall), `flora_droopbush` (a weeping wetland shrub, tall), `flora_needlebush` (a spiky dry-land shrub),
  `flora_frostberry` (pale berries on snow and ice), `flora_clover`, `flora_daisy`, `flora_thistle` (tall),
  `flora_herb` (a mint-like herb), `flora_foxtail` (tall grass with seed heads) and `flora_lupine` (tall flower spikes) —
  all side-view cross billboards (never `Solid`), hosted on the classic surfaces (grass, dirt, mud, sand, salt, snow, ice,
  alien grass) and tagged like their climate (Lush, Floral, Tropical, Wetland, Dry, Cold). They are appended to
  `FloraCatalog.All` after the Fifi berries and before the crops with `MinGeneration` 28: their activation roll is drawn
  on every world (the per-species stream never moves), but they stay inactive below generation 28, and no new host
  enters `EnsureCoverage`'s host set, so an older roster is unchanged. The two berry species drop `berries` (swapped for
  `toxic_berries` on a world whose species rolled toxic, like every wild berry), the rest plant fiber; the flowering and
  berry species carry `accent` (#2834). The client needs nothing per species: the mesher derives its tall and cube sets
  from the catalog, the per-world tint covers every `flora_*` key, and `bake_leaf_alpha.py` lists them as rooted plants on
  black (`FloraVarietyTests` holds its `FOLIAGE` list to the catalog). Adding the blocks raised the save version to 5.
- **The mixed pick.** `FloraForSurface` keeps the theme-weighted distribution and the patch field (`seed + 9101`,
  scale 18). From generation 28 a column whose hash `Noise.Value01(seed + 9102, x, 13, z)` falls below
  `WorldGenerator.MixedFloraShare` (0.4) replaces the patch value with its own uniform hash (`seed + 9103`) — the same
  weighted distribution, read per column. Both are stateless hashes of the wrapped column, so no random stream shifts;
  below generation 28 neither is read. The patches still decide 60 % of the columns, so a glade keeps its dominant plant
  with other species mixed in. On meadowlands seed 7 (32 × 32 columns at (160, 96)) the share of neighbouring plants of
  different species rises from 14 % (generation 27) to 76 %, and the species in the area from 7 to 16 — about 18 % / 9
  of that comes from the wider pools alone (`MixedFloraShare` 0), the rest from the per-column pick.
- **The bio lab's form.** The catalog outgrew the 64 indices `FloraForm` packed into six bits per part. A bred plant's
  body and crown index now carry a seventh bit at bits 18 and 19 of the glow channel (bits 20–22 stay free, 23 is the
  marker); an index below 64 leaves both clear, so every form packed before decodes exactly as it did.

**Tests.** `FloraMixedMeadowsTests` (the wave's catalog place and blocks, inactive at 27 and each species active
somewhere at 28, the roster identity across generations, coverage at 28, and the mix: at least two species in every
chunk of the sample area), `BioRulesTests` (a form round trip past index 63, a pre-widening form decodes unchanged) and
the golden `meadowlands-gen28` (equal to `meadowlands-gen24` but for the two planted surface chunks).

## 46. Generation 29 — tree variety and the glow level (#2848–#2859, 2026-10-20)

`WorldDescription.CurrentTerrainGeneration` is **29** (`TreeVarietyGeneration`, mirrored as
`FloraThemes.TreeVarietyGeneration`). An analysis of generation 28 (16 worlds × 40 surface samples per planet type)
found: 1–4 tree shapes and at most 2–3 crown textures per world, jungle trees at 0.2–0.4 % of the jungle planet's trees,
deserts at 82–100 % dead snags, mushroom and crystal trees never grown, glowing plants on 94–100 % of all worlds (lava
70 %, deserts 41–48 % of the surface flora) and the Fifi plant on every soft-ground world. Every rule below sits behind
generation 29; older generations keep their chunks, rosters and random streams bit for bit (`WorldGenerationGoldenTests`).

**Trees** (`WorldGenerator.TreesGen29.cs`, the shared switch in `WorldGenerator.Stamps.cs`, the band tops of §38 too):

- **A fair, weighted pick (#2848).** `PickTreeKind` cut the 2-octave grove value into equal slices, but that value is a
  bell around 0.5 (≈ Normal(0.5, 0.117): 92 % between 0.3 and 0.7), so the first and last kind of a 3–5-entry palette
  almost never led a grove. `FlattenGrove` maps the value through a measured CDF table (pure arithmetic, mirrored around
  0.5) to a uniform share, and the theme's `TreesGen29` palette gives every kind a weight (`Theme.WeightedPaletteFor`).
- **Mixed woods (#2852).** `MixedWoodsShare` (0.30) of the trees, chosen by a stateless column hash, take a different kind
  of the same weighted palette by a second hash; the lead kind still rules the grove.
- **Ten new shapes (#2853)** — Birch, Oak, Column, Umbrella, Blossom, TreeFern, Bottle, Spiral, Ball, Lantern — appended to
  `TreeKind`, each a small builder inside the stamp margins (|dx|, |dz| ≤ 4, ≤ 18 above ground). The Lantern kind joins
  a leafy palette (weight `LanternTreeWeight` 2) only on a luminous world and always hangs 3–6 `flora_lantern_fruit`
  (an authored fruit species like the Fifi berries: same colour and edible drop everywhere, light from `data/blocks.json`).
- **Shape variety (#2854).** From generation 29 the classic kinds build through variant builders driven by a per-tree
  hash (`TreeShapeSalt`): broadleaf crowns of several blobs with stubs and a lean, uneven conifer tiers and twin tops,
  jungle buttress roots and a second canopy, varied willows, baobabs and palms. The classic builders are untouched.
- **Slots (#2851, #2850).** A kind is built from its slot blocks (`TreeSlotKeysFor`): `tree_leaves` (broadleaf, oak,
  jungle, ball), `tree_leaves_b` (willow, mangrove, umbrella, birch, bottle), `tree_leaves_c` (baobab, bamboo, column,
  tree fern, spiral, lantern), `blossom_leaves` (blossom), `wood_log_b` (the pale bark of birch and bottle — both on slot
  B, so trunk and crown name one species) and `saguaro` (the cactus body — also the giant cactus of the generation-1 giant
  flora table, from generation 29). `TreeGenerator.GenerateSlot` coins a NAME per slot (ids `tr2`…`tr5`, own salts;
  `tr0`/`tr1` unchanged) and the server maps `TreeGenerator.SlotBlockKeys(slot)` to it for the slots
  `TreeGenerator.SlotsGrownOn` says the world can grow (its palettes; the saguaro wherever sand lies). The TOXICITY of
  every slot is the common tree's (`tr0`): the fruit of every kind follows `tr0` (`FloraGenerator`), and most kinds stand
  on the common `wood_log`, which keeps `tr0`'s name — leaves, trunk and fruit of one tree never disagree on "edible".
  The saguaro drops plant fiber. Since #2958 the pale bark and the leaf slots drop items of their own (`wood_log_b`,
  `tree_leaves_b`, `tree_leaves_c`, `blossom_leaves`) in the item groups `logs` / `leaves` — a recipe ingredient that
  names a group takes any member (`GameContent.ItemGroups`); the giant trunk still drops `wood_log`. Saplings still grow the
  classic broadleaf. The woodcutter's work box is 9 × 9 columns now (crowns reach four cells), and every builder keeps
  its wood face-connected (diagonal steps get their corner cell).
- **Grounds and densities (#2849).** The classic grounds stay; on top, the alien kinds (spiral, mushroom tree, crystal
  tree, broadleaf/dead of an alien palette, lantern) root on `alien_grass`, the mushroom tree on `mycelium`, the crystal
  tree on `crystal`/`stone`. `Theme.TreeMulFor` gives the fungal theme 0.5 and the crystal theme 0.15 (0 before). The
  crystal tree glows, so it grows only on worlds whose glow level is at least Low (`EffectiveTreePalette`).
- **Fruit.** `FruitRules.BearsFruit` adds oak, birch, ball, bottle and umbrella; the fruit hangs under the kind's own slot
  crown (`FloraCatalog`'s fruit hosts list the new leaf slots).

**The glow level (#2857, `GlowRules`).** One roll per world from the roster seed: **40 % None, 30 % Low, 20 % Normal, 10 %
Luminous**; themes that prefer `FloraTag.Glow` (crystal, ashen) never roll None. It governs the SURFACE only:

- `FloraGenerator.GenerateRoster`: a glowing surface species (`IsSurfaceGlower`) rolls 0.85 only when the preferred tags
  contain Glow (its other tags — the glow vine's `Lush`, the glow cap's `Fungal` — no longer make it a signature plant),
  else 0.40; then `ApplyGlowLevel`: None activates none, Low exactly one (a stateless pick among
  `GlowCandidatesFor(planet)`, the glowers with a host on the planet's surfaces), Luminous all candidates. The roll is
  still drawn, so no species' stream moves. Coverage on None/Low never forces a glowing species (a host only a glower
  could cover stays bare) and no longer counts hanging species as cover.
- `FloraForSurface` weighs a glowing species 1 (Luminous: 4) instead of the theme's signature weight.
- The prism bloom stays forced-active for the caves; its surface clusters (§26) grow only on Normal and Luminous worlds
  (Luminous: threshold 0.70 instead of 0.74).
- Side effect: the glow cap and the spore pod grow on the surface AND in caves under one roster flag, so a None/Low world
  loses them underground too; glow moss, glow threads, prism blooms and cave caps keep every cave lit.
- Settlements keep their planters (a basalt village's ember blooms, an alien village's crystal flowers) on every level.

**The Fifi plant (#2859).** `FifiPlantRules.GrowsOnWorld` (roster seed + planet key, `WorldShare` 1/3) decides per world
whether `FifiGroundFor` grows the plant at all; where it grows, it grows exactly as in §31.

**Client side (every world, old saves included).** Leaf slots get three different looks from one pool
(`FloraLooks.TextureKeysForGroup`), bark gets looks, the pale bark a light colour band (`FloraTints.ForWood(…, key)`),
tinted crowns and trunks drift gently per grove (`TreeTintJitter`, ±6° hue, ±10 % value on a ~26-block field), plant
self-glow fades to a quarter in daylight (`BbtsPlantGlowDaylight`), the frost flower no longer glows, and classic glowing
plants cast light in their world colour (`PlantGlowLight`). `wood_log_b` has end grain: the derived atlas band starts at
984 now (`AtlasBands.DerivedStart`).

**Blocks and saves.** Six blocks (`tree_leaves_b`, `tree_leaves_c`, `blossom_leaves`, `wood_log_b`, `saguaro`,
`flora_lantern_fruit`) shift the block ids → save version 6. **Tests:** `TreeVarietyTests` (fair shares, mixed share,
margins and determinism of every builder, slot blocks, saguaro by generation, mushroom/crystal trees on corrupted and
fungal worlds, lantern trees only when luminous, slot species), `GlowLevelTests`, `FifiWorldShareTests`,
`TreeTintJitterTests`, `PlantGlowLightTintTests`, and the goldens `meadowlands-gen29`, `jungle-gen29`, `desert-gen29`.

## 47. Generation 30 — several fruits per world, and the sapling kinds (#2976–#2980, 2026-10-27)

**Several fruits (#2976, behind `WorldDescription.MultiFruitGeneration` = 30).** Up to generation 29 a world rolled one
fruit shape per tree KIND (`FruitRules.ShapeFor`) and one colour per kind (`TintFor`), and a roster could activate a
single fruit shape or none. From generation 30:

- `FloraGenerator.EnsureSeveralFruits` switches on inactive tree fruit shapes, starting at a seeded shape and walking the
  catalog order, until a world with trees has `FloraGenerator.MinActiveFruitShapes` (3) of the four. The activation rolls
  are drawn as before, so no other species' stream moves; every other roster entry is unchanged.
- `FruitRules.FruitForTree` is the one entry point world generation (`FruitRecorderFor`) and the server (a sapling's tree)
  share. Below 30 it returns the kind's roll; from 30 a fruit-bearing tree picks its fruit from the world's active shapes
  by a second mix of its tree hash (palms and jungle trees of a world with a guaranteed fruit keep bearing it), and the
  colour is `TintForShape(rosterSeed, shape)` — one colour per fruit and world.
- `FruitRules.CleanFruitItems` lists every active clean fruit when any fruit-bearing kind grows on the world.
- Which trees bear fruit at all (`TreeBearsFruit`, 35 %) and where it hangs (`PickFruitCells`) are unchanged.

**The sapling kinds (#2977–#2980).** `SaplingCatalog` (Shared) lists the plantable saplings — block, item, the
`SaplingShape` they grow, the blocks of the tree, the fruit it always bears, the growing time. `SaplingTrees`
(WorldGeneration) is the pure shape of each tree relative to the sapling cell: the classic broadleaf (unchanged), a
conifer (5–6 logs, needle rings, a tip), a palm (5–6 logs, four drooping fronds and four short diagonals), the Fifi
plant's own smaller shape (`FifiPlantRules.ShapeFor` at size 0.8, blossoms and berries included) and the young giant (a
2×2 trunk 9–11 high under an ellipsoid crown; `Mirrors` lets the server grow it into the first quarter around the sapling
that has ground and room). `GameServerSaplings` grows them: the trunk needs free cells (and ground at height 0 for the
giant's foot), crown and blossoms fill air only, then the fruit — the Fifi plant's own berry cells, a fruit-tree
sapling's fruit (3–5, `TintForShape`, on every world), or for the classic sapling what the world's broadleaf bears
(`FruitForTree`). Where saplings come from is data: `pine_needles`, `fifi_leaf` and `giant_leaves` drop their own
sapling (`randomDrops`), and hand recipes make the fir and the four fruit-tree saplings. Seven blocks → save version 7.
Older worlds keep their wild fruit as it was; the saplings work on every world.

**Tests:** `SaplingKindsTests` (catalog, recipes, drops, shapes, every kind grown on the real server, the giant's
quarter, the roster top-up and the unchanged generation-29 roster, `FruitForTree` per generation, `TintForShape`,
`CleanFruitItems`).

## 48. Generation 31 — the start system carries the jump ores (#2988, 2026-10-28)

**Why.** Lyxette's report: "Blei? Woher, wenn ich es nicht abbauen kann?" The way out of the start system is the jump
generator, its reactor fuel needs **lead and uranium**, and only a handful of planet types grow them (lead: rocky, swamp,
fungal, badlands). A start system without one of them, and without a miners' vendor, left the player stuck.

**Per-vein generation gate.** `OreVein.MinTerrainGeneration` (data: `"minTerrainGeneration"` on an ore entry) keeps a vein
out of older worlds: `BuildOreSlots` skips it and `SurveyResources` does not report it. Every vein's noise seed follows its
place in the list (`seed + 100 + i * 31`), so a gated vein goes at the **end** of its list and the others keep their seeds.
From generation 31 `asteroid_metallic` carries a lead vein this way.
- Generation 53 (§68): thirty types carry the `quartz_ore` / `lapis_ore` veins this way. A gated vein must stay tool
  tier 1: the toxic outcrops and the band tops pick among the rare-tier veins without asking the generation, and the
  lodges' rock faces (`GameServer.Tier1OresOf`, `LodgeSource.Tier1Ores`) list only the veins that grow at the world's
  generation.

**`UniverseGenerator.EnsureStartSystemJumpOres` (behind `WorldDescription.StartSystemJumpOresGeneration` = 31).** Called by
the server right after it picks the start body and before it pins the body types (#468), and only while the start body
is not pinned yet (a fresh world). While a jump ore (`JumpOres`: `lead_ore`, `uranium_ore`) grows on no body of the start
system at this generation, one other body — a planet, moon or asteroid field that is not visited, carries no jump ore
yet and is no landmark, guaranteed type, city world or gas giant — takes the ordinary type of its own family (planet
types for planets and moons, asteroid types for asteroid fields) that carries the most missing ores (then the highest
spawn weight, then the key). The body whose type covers the most wins; a seed hash breaks a tie. The new type never is
the start type (the start body lacks the ore), so the start pick of the next load is the same body. The pins keep the
result. Older generations keep every type.

**Every world, old ones too:** lead ore can always be bought — for credits at the ship's trade console and from the
miners (`data/market.json`). Until v2026.12.3 this was a themeless barter deal `market_iron_to_lead` at every vendor and
the console (#2987; credits since — see [ECONOMY.md](ECONOMY.md)).

**Tests:** `StartSystemJumpOresTests` (80 seeds: both ores in every start system, the start stays put, idempotent; an
older generation unchanged; the metallic asteroids' gated lead vein; a fresh server pins the retyped system).

## 49. Generation 33 — KuBa-W, the school club's asteroid (#3306: #3307–#3313, #3330, 2026-11-07, Jafar's idea)

Jafar from the school club designed a world like the earlier landmarks: a small asteroid with breathable air, a greenish
sky, hills and flat land, animals, and two giant stone monuments — one spelling **"KuBa West Trier"** (the school), one the
**initials of everyone in the club** (every child, then the two leads). Marcel added a third, **"JuMaVe-Games"** (#3330),
and asked for them to be **huge**. `WorldDescription.KubaWGeneration` is **33**;
every rule below is gated on it, so every older galaxy, body and chunk is bit for bit what it was (no golden moved).

**The type (#3307).** `asteroid_kuba_w` — the key starts with `asteroid`, so `WorldConstants.IsAsteroidType` gives it the
asteroid size class (circumference 800–1600, gravity 0.35–0.55 g, the asteroid wrap). It is the first asteroid type with
`atmosphere: breathable`, no `spaceSky`, no `cratered`, flora (`temperate` with a `floral` biome) and fauna
(`creatureAbundance: many` — on a body this small that is ~7–13 live animals), a fixed pale-green `skyColor`, hills /
downs / flats at amplitude 10, **no trees** (nothing tall between a pad and its tablet), little water (0.2, no sea) and no
meteor showers. `restrictStructures` keeps only the story's net fragments: no settlement, ruin, camp, wreck, factory,
vault, random monument or worldgen relic prop. `spawnWeight 0` and `selectable: false`, so neither the asteroid family
draw nor the planet roll ever picks it. Glue: VEGA's arrival line (`vega.hint.world.kuba_w` — every other asteroid family
shares the "rock in the void" line), a green flight-view look (`SpaceView.Models.PlanetLook`), name "KuBa-W" in all 14
locales. `LandableAsteroidTests` treats a guaranteed asteroid as no family (families stay airless, cratered, lifeless).

**Exactly once per galaxy (#3308).** `UniverseGenerator.ApplyGuaranteedAsteroids` runs after the planet passes: every
asteroid type with `guaranteedOnce` open at the description's generation takes the asteroid field of the ORIGINAL systems
outside `sys0` with the smallest hash of its own salt (`sys0`'s asteroids only when no other system has one). It ignores
the "Exotic worlds" slider and has no per-type slider (Marcel: guaranteed, no slider). Appended systems of a growing
galaxy are never candidates, so growth does not move it; the server pins the type (#468) like every body, and the gen-31
start-system jump-ore pass skips spawn-weight-0 types, so it never overwrites it. `ApplyFixedNames` now renames asteroid
fields as well as planets — KuBa-W is the only asteroid type with a `fixedName`.

**Two pads (#3309).** `PlanetType.LandingPadCount` replaces `PadCountFor`'s seeded size-class roll (and the per-player
floor) when set: KuBa-W has pad 0 at the home touchdown and pad 1 half a world away.

**The text tablets (#3310).** `PlanetType.TextMonuments` lists `{ key, pad, lines, accentFrom }`;
`TextMonumentGenerator` spells the lines in `MonumentFont` — a 5×7 pixel font **with lowercase** ("KuBa"; the arcade's
`BitmapFont` is uppercase-only and lives in `Client.Core`, out of the generator's reach) — at **3×3 blocks per font
pixel** (a letter 15 wide, 21 tall): a basalt slab 3 thick with a 3-block border, concrete letters one block proud, the
accent run (the leads' M V) in `gold_block`, a front step under the text with a lamp every 8 blocks. The letters themselves
do not glow: every glowing cell is a light source on the client, and thousands of them would cost small hardware dearly.
The three tablets, all 93 wide: `KuBa` / `West` / `Trier` (81 tall) and `Ju` / `Ma` / `Ve` / `Games` (108 tall) at pad 0,
`BDJJL` / `MNNPS` / `T MV` (81 tall) at pad 1. **Why so near and at most five letters a line:** the browser's fog closes
at four chunks (64 blocks) around the player and the far view draws builds only as 4×4-block height blobs
(`FarTerrainOverlay`), so a text is readable only while the whole tablet is inside that radius — one line "KuBa West
Trier" at this size would be ~270 blocks wide. **Streaming the height (#3310):** a far column streams only its surface band
(the terrain's top ±1 chunk) and a near one 2–3 chunks above the player, so an 80–110-block tablet would be cut off;
`StreamColumnSpan` lifts every chunk column a tablet stands in to the tablet's top (`TextMonumentTopChunk`).
`GameServerTextMonuments.StampTextMonuments` (first in the structures pass, whatever the structure options say) seats each
tablet in front of its pad: four cardinal bearings (starting at a per-body hash) × distances 40 / 44 / 48 / 52, a seat
whose far corner would leave a 64-block radius of the pad dropped (the nearest distance is always allowed — at 93 wide it
is the only one); a second tablet at the same pad (#3330) never takes a bearing an earlier one uses, prefers the opposite
side and keeps a 6-block gap to every tablet; the score adds the ground spread, a wet share and the
**view lift** — sight lines from eye height at the pad's rim to the foot of the text (left end, middle, right end) sampled
over the heightfield, and the plinth rises by what would block them. The stamp then clears the meadow between the pad's
rim and the face of everything taller than one block (`ClearTextMonumentView` — KuBa-W's giant flowers hid the bottom lines
from a player on the pad in the first capture; small flowers stay). The tablet's frame: `x` to the right of a reader
looking from the pad (`(Fz, −Fx)`), `z` away from the reader, so the face looks at the pad. Stamped once (plinth from each
column's ground, air written only where the world holds something), recorded as
`textmonument@<key>:<fx>:<fz>:<x>:<y>:<z>` in `StampedFeatures`, re-derived from the record on every later load.

**Indestructible (#3311).** `IsTextMonumentProtected` (the footprint from 24 below the foot to the top) joins mining,
`IsBreakProtected` (area burst, crystal drill and laser), fire, the bridge and piston cells, blueprint stamping, the NPC
miners and gatherers, the guardian reward crate's seat, construction sites and hand placement (rule `monument`, token
`@srv.protect.monument`) — for admins too, like the Guardian core.

**Scan + Codex (#3312).** A block scan whose aimed cell (or, from an older client, the player's spot) is at a tablet reads
`monument_<key>` with `ui.scan.monument.<key>`, pays a relic's knowledge and lands in the Codex like every first scan
(ledger `monument:<body>:<key>`).

**The exotic slider (#3313, found on the way).** `FrequencyExtensions.ExoticWeight` is now the one place the slider scales
an exotic weight (`UniverseGenerator` and the world-options page's `PlanetTypeMix` share it). Up to generation 32 it is
`Math.Round(w × factor)`, which made "Very rare" remove the weight-1 landmarks and "Frequent" lift them only to 2; from 33 it
rounds away from zero and keeps at least 1 unless the slider is Off. At Normal both give the spawn weight, so a default
galaxy rolls the same.

**Tests:** `KubaWTests` (the type and its locales, the initials, exactly one per galaxy at sizes 6 / 12 / 32 and with
exotic Off, growth, none below 33, never a planet; the exotic weights; the tablet sizes and a read-back of the face
through the font; on a real server two pads, all three tablets read back from the world blocks (pad 1 sits on the X
seam), the face toward the pad, the home pad's two tablets on opposite sides, every corner inside the view radius, no solid
block on the sight lines, the top chunk streamed, protection, scan, reload from the record), golden
`asteroid_kuba_w-gen33`, `PlanetTypeMixTests` (weight-1 landmark per slider step), `PlacementRuleOrderTests`.

## 50. Generation 34 — the Schuppenhund on the dry worlds (#3325–#3328, epic #3329, 2026-11-07)

**Why.** A school club idea by Jafar: "Neues Tier — Schuppenhund (gefährlich) — 10 hp pro … — bellt", drawn as a
four-legged dog covered in scales (the head too), with two upright ears, a mouth full of teeth, three claws on every
foot and a dark tail sticking straight back. Marcel's decisions: very dangerous, ears, teeth, random colours, the name
"Schuppenhund" in every language, it lives alone, drops meat, only on the dry worlds — and a **class**, not one animal.

**The class: `CreatureBodyPlan.Hound`** (appended to the enum; every number in `HoundRules`). New species traits with
classic defaults, so no older species, companion snapshot or wire message changes: `EarStyle` (None / Pointed / Tall /
Swept), `SnoutLength` (the muzzle's depth as a share of the head depth), `HasClaws`, `HasTeeth`, and the chunk bite
`BiteDamage` + `BiteInterval` (`CreatureReach.BitesInChunks`). `AuthoredCreature` carries them too, so a worksheet hound
is a data entry. `ApplyHoundPlan` sets the fixed class traits (4 legs, chest + hindquarters, tail, ears, teeth, claws, two
eyes, Aggressive, group 1, Prowler, 10 HP a bite, 60–80 HP, meat ×3) and rolls what the class varies (size 1.0–1.6, speed
3.0–3.6, bite interval 1.3–1.7 s, ear style, muzzle 0.45–0.8, the scale hide from `HoundRules.Hides`).

**Where it lives.** `PlanetType.ScaleHoundChance` (data) on the dry types that carry fauna: desert 0.6, savanna 0.5,
salt_flats 0.5, tablelands 0.6, badlands 0.7, red_desert 0.6, dust_bowl 0.6, sand_sea 0.4, arch_lands 0.6, bone_desert
0.8. Not the landmark worlds (arena_nigra, titas), not the ashen/toxic classes, and not the default start type `varied`.

**The roll (`WorldDescription.ScaleHoundGeneration` = 34; 33 is the KuBa-W asteroid of the same day, #3306).** `GenerateRoster` appends, after every rolled and authored
slot and before the favourite-food pass, ONE hound (`HoundRules.SpeciesId` = `hd_schuppenhund`) when
`CreatureGenerator.HostsScaleHound` — the roster seed salted `"scale-hound"`, its own `System.Random` — falls below the
type's chance. `GenerateScaleHound` rolls the looks from its own sub-seed (`"scale-hound:species"`): body and belly colour
(`PickColor`), activity (the normal 40/30/20/10), the plan, the eye colour (the gen-15 roll — a hunter leans red), and the
voice seed. No RNG of any other species is touched, so every older species of a generation-34 world is the one generation 33
rolled (pinned by `HoundGenerationTests.TheHound_IsAppendedLast_SoNoOtherSpeciesMoves`).

**Its voice** is the `CanineCalls` pool (`creature_call_bark`, `_bark_deep`, `_bark_rough`) instead of its habitat pool —
every hound barks, in one to three barks; the scan reads `ui.scan.voice.bark`.

**On the server** (`GameServerHounds.cs`): bites in chunks (10 once per interval, within reach and in sight, nothing in
between; `PlanetEnemies` Off switches it off like every bite); notices prey from 12 blocks; within 7 blocks it charges
(×1.15 — still below the player's walk of 6: 3.6 × 1.4 Prowler burst × 1.15 ≈ 5.8); the spawner keeps one wild hound
about at a time; the scan adds `ui.scan.body.hound`; VEGA warns once per session within 24 blocks; `/hound` (admin,
`summon_hound`) places the roster's hound — or this world's rolled one — 14–22 blocks from the admin.

**Tests:** `HoundGenerationTests` (no hound before 33 or on a type without the chance, at most one, the chance holds,
appended last, the class traits, per-world looks and determinism, top speed below the walk, it barks, the muzzle's head
reach, a worksheet hound, no older species bites in chunks) and `HoundServerTests` (10 per interval and nothing between,
planet enemies off, one at a time, scan + wire, `/hound` + VEGA).

## 50. Generation 35 — the buried G.D.S. ruins and every underground structure (#3333, #3334, with #3336, #3338, #3342; 2026-11-07)

**Why.** Justus' player report "Alte Städte" (2026-11-01): old metal cities under the ground, purple and red, flooded with
the glowing white liquid **Ressaw** ("Wasser" backwards). The G.D.S. already had a city on the surface (§17, generation 7);
these are its buried, flooded predecessors — and the reason its guardians say "Go. Don't dig." Marcel's decisions: procedural,
behind the "underground" flag (#3333), on G.D.S. worlds always and rarely elsewhere, **new worlds only** — and the flag is never a
dead end: every kit or whole template an author marks "Underground" in the editor is stamped under some planet too.

**The gate.** `WorldDescription.AncientRuinsGeneration` = 35 = `CurrentTerrainGeneration`. A world created before it never gets
an underground structure. Nothing in the chunk pipeline changes — it is a server stamp — so every chunk of every generation
stays bit-identical; the gate only keeps them out of older worlds. Off as well: void bodies, gas worlds, `PlaceRuins = false`, and
a type with a structure whitelist unless it names `gds_ruins`.

**Two slots (`GameServerAncientRuins.cs`, `GameServerAncientRuinSources.cs`).**
- The **city slot** (record index 1): a planet whose type has a `cityWorld` (`gds_desert`) always carries ONE G.D.S. ruin under its
  city, drawn by weight from the G.D.S. ruin kits only.
- The **roll slot** (record index 0): EVERY eligible planet — the city world too — carries one underground structure when
  `StableHashing.Unit("gds_ruin:roll:" + body, worldSeed)` falls below `AncientRuinChance` (0.04) × the world's **Vaults**
  option factor (Off ⇒ none, Frequent ⇒ ×1.7): about one planet in 25, a pure hash, so the same body of the same world always
  answers the same. Its candidates are the union of the underground kits (`GameContent.UndergroundKitsFor(packs, planetType)`:
  city AND settlement kinds) and the underground whole templates (`GameContent.UndergroundTemplatesFor(packs, planetType)`),
  in pool order (kits, then templates), drawn by `weight` on the lane `underground:<slot>:pick:<body>`.

**The rule: which structures are G.D.S. ruins.** A CITY kit whose key starts with `ruin_gds` (`AncientRuinGenerator.IsGdsRuinKit`)
goes through the ruin pass below. Everything else — an author's underground settlement or city kit, an underground whole
template, a copy of the shipped kit under a new key — is **enclosed as built** (`AncientRuinGenerator.Enclose`): composed exactly
as on the surface (a city kit by `CityGenerator`, a settlement kit by `SettlementGenerator` with `SettlementLayoutSpec.FromKit`
and the kit's tier, a whole template by `SettlementGenerator.FromTemplate`, material tokens resolved for the planet's surface),
set into a box with a walkway of `EnclosureMargin` = 4 cells on every side and one free row above, a stone floor wherever the
structure has none, and a plain stone entrance tube with a ladder and a warm light in the walkway's corner (shaft at (1, 1)).
No ruin pass runs: every block, tint, shape and marker stays as authored. Its markers work as on the surface where it makes
sense underground: **doors** are hung (measured on the layout, like a settlement's, #1994), **containers** (`loot`, `chest`,
`data_terminal`, `relic_cache`) become loot once ever (structure kind `underground`), pre-built **Crystal Net** devices join
the net. **Markers of living things are not spawned** — residents, vendors, boards, guards and profession posts: an underground
structure is a find, like a ruined settlement on the surface, not a village. It is unprotected (mineable) like the ruins.

**The kit and its modules.** `ruin_gds_1` in `data/structure_kits.json`: `kind city`, `underground: true`, `planetTypes []`
(any world), a 3 × 3 grid of 24 × 24 districts with 4-wide streets (**88 blocks a side**), structure height 12, district map
`RMT / HGR / TMR`. Ten modules `gds_ruin_*` (two per role) in `data/settlement_templates.json`, generated by
`tools/gen_ancient_ruin_modules.py` (rerun it after editing; it upserts by key and writes LF), every one with
`kit: ruin_gds_1` AND `underground: true`, so the surface pools never offer them (the G.D.S. city on the surface draws only
its own `city_gds_modular_1`): the **flooded hall** (`city_garden`, the heart: a hall whose floor is one pool, or an open
square with a pool, a broken statue and kiosks), the **pump hall** (`city_hall`: a pool under a pipe ring and four pumps,
galleries, a vat), the **labs** (`city_market`: glass vats of Ressaw, benches, a burst vat), the **housing** (`city_housing`:
emptied G.D.S. flats, one fallen in) and the **collapsed corridors** (`city_tower`). Their conventions: Ressaw authored at
y = 0 is a pool the stamper sinks into a basin; Ressaw above the floor only inside a closed glass vat; `ressaw_block` set into
walls; `loot` markers for the crates; no living markers. They stay editable in the structure editor (Village editor, a city
district of kit `ruin_gds_1`, the Underground toggle on).

**The G.D.S. composition (`WorldGeneration/AncientRuinGenerator.cs`, `AncientRuinBuilder*.cs`).** `CityGenerator.Generate` with
`CityLayoutSpec.FromKit(kit)` and the kit's modules (no open zones), then the ruin pass — every random choice a stateless hash of
the slot seed (`StableHashing.Mixed("underground:<slot>:" + body, worldSeed)`), a lane and the cell, so no pass moves another:

- *Abandoned:* no marker survives except the crates — no residents, vendors, boards, guard posts, doors, rooms, no pad.
- *Broken:* in 22 % of the 2 × 2 column patches everything above a cut of 2–6 rows falls; 45 % of the windows are smashed;
  70 % of the lights are dead (`strip_light_warm_off`). Nothing that holds Ressaw (a vat's glass, a pool's rim), no ladder and
  no shaped piece breaks in the window and light pass. Three to five collapse spots away from the entrance: the first two are
  **sinkholes** (the floor gave way into the flooded undercroft), the others fallen roofs with rubble (scrap, rusted panels,
  rock).
- *Glowing walls (#3336):* 1.2 % of the exposed eye-level wall cells (rows 1–3) become `ressaw_block`, at least six.
- *The entrance tube:* a 3 × 3 purple column with red bands on an interior street crossing, the ladder in its middle from the
  floor to the ceiling, a doorway onto the crossing's free lane with a red light over it; nothing collapses within four
  blocks of it.
- *The flood (#3338):* every Ressaw cell at floor level (a module's pool, a sinkhole) sinks into a basin of still Ressaw
  `BasinDepth` = 3 rows under the floor — the "lower level", flooded up to the floor line, always below the entrance landing.
  A handful of `ressaw_crystal_ore` cells (one per twelve basin columns, 3–8) lie in the stone under the basins, reachable only
  by diving — with the Ressaw diving suit.
- *The crates:* the `loot` / `chest` markers that still stand on dry floor, ground floor first, then nearest the entrance, topped
  up to at least four on the street around the tube. Each cell gets a `crate` block and the container `gds_cache:<n>` (#3341
  rolls the loot; crates 0–3 hold the diving-suit pieces, so the suit always lies on dry floor near the way in).
- *The remains (#3342):* 5 % of the free corner cells over solid floor (never at a crate, the entrance or beside a staircase),
  at most 24: an empty diving helmet (43 %), a broken guardian head (43 %) or a skull (14 % — the rarest), a plain cube with
  its front (`CubeFacing.Pack`) turned into the room.

**The seat.** *Under the city:* the hatch goes into the city street crossing nearest the city centre that is clear of the
landing pad and the crash site, and the ruin is placed so that one of its own interior crossings lies right under it (the one
keeping the ruin nearest the centre) — the ruin lies inside the city footprint. *In the open land* (the roll slot, and a city
slot whose world has no stamped city): a deterministic ring of spots 160–400 blocks from pad 0 inside the latitude band, clear
of every pad, the wreck site, settlements, rail ruins, lodges, the fallen ruins, monuments, bandit camps, factories, SPS labs
and the other underground slot, whose entrance (a G.D.S. ruin's interior street crossings in hash order, an enclosed structure's
walkway corner) stands on dry ground (no water, lava or sea ice); a body less than four footprints around carries none. *Depth:* the ceiling shell sits
`AncientRuinCover` = 8 rows under the LOWEST surface over the footprint (sampled every four columns and along the rims) and
under the city street.

**The stamp (`GameServerAncientRuinStamp.cs`)**, in one repo transaction, once: every cell of the box from the floor row to the
row under the ceiling (air included — that is the carve), the basins with the ore in their floor, a **deepslate shell**
wherever the cut meets air, a liquid, loose (granular) ground or anything not solid — the ceiling row, the four walls, the
basin sides, under any floor cell that does not hold — so no water, lava or sand runs in and nothing opens to the sky; then
the shaft: the tube's ring through the ceiling row and the ladder up through the rock (its sides sealed the same way). At the
top a **vent tower** (open land: a 3 × 3 purple chimney with a red band, five high, its walls reaching down to the ground on a
slope, a doorway on the side with the lowest ground in front, a red roof and `light_red` on top — plain iron with a warm light
for an enclosed structure) or the **sealed hatch** (the city: a glass pane over the ladder in a ring of red plates, flush with
the street, so the city's machines walk over it).

**Once (#1990, #586).** One placement record per slot (`kind underground`, index = slot) pins the source in `Template`
(`gds`, `city`, `settlement:<tier>` or `template:<key>`), the kit, the grid (`KitLayout`: a city or a settlement spec), the
composition, the origin, the floor row and the seat `hatch|vent:<i>:<j>:<entranceY>`; the stamped-feature key
`underground:<slot>` says the blocks are in. A later load re-composes from the record (crates and loot are idempotent through
`GeneratedLoot`, doors are re-hung) and writes nothing — a mined structure stays mined; a pinned template that was removed
since leaves its blocks and no runtime state. A world without the record that already holds edits at load gets a pinned skip: no ruin is ever carved
under a base after the fact. `OverlapsAnySettlement` includes the ruin, so the vaults, data cubes, chests and unique sites
stamped after it keep clear of it.

**VEGA.** `vega.hint.gds_ruin` within 24 blocks of a G.D.S. vent tower, `vega.hint.underground` within 24 of an enclosed
structure's tower, `vega.hint.gds_hatch` within 8 of the city hatch (the ship lands in the city, so the hatch is found on
foot) — once per player, from the 1 Hz advisor pass, never aboard.

**Admin: `/tp ancient` (#3392) and `/ressaw` (#3421).** `/tp ancient` stands the admin beside the top of a shaft on the body
they are on. `/ressaw` (verb `goto_ancient`, cheat-gated like `goto_core`; `GameServerAncientRuinsAdmin.cs`) drops them
**inside** a G.D.S. ruin, on a dry floor cell beside crate 0 (the diving suit; ring search up to three cells, the crate's row
first) — on the current body when it has one, else on a body **predicted from the seed alone**, without loading a world. The
prediction is the stamp's own code, factored out so the two cannot drift: `StructuresRestricted` (the boot's whitelist rule),
`AncientRuinSlotsFor` (eligibility + the city slot + the roll — `StampAncientRuins` reads it too), `UndergroundPick` (the
weighted source draw — `PickUndergroundSource` reads it too; only a G.D.S. ruin kit counts) and, for the roll slot,
`AncientRuinFitsOpenLand` (the open-land seat's size check, on `WorldCircumferenceOf(body)`). Excluded besides: non-surface
bodies, the Guardian core, systems hidden from the admin, and a slot whose placement record in the save's metadata is already
a pinned skip (a landing found no room — so `/ressaw` never loops back to it). Candidates are sorted with the admin's body
first, then their system, then by star-map distance (`MapX`/`MapY`), then by body id; `/ressaw n` takes the n-th and
`/ressaw list` names them (body, system, city or vent). The trip is `HandleTravel` with `adminBypass` (no jump drive) and
`adminTeleport` (booked silently, #2493), then a snap through `StreamFootingNow` + the `RespawnNotice` channel. What the seed
cannot see — the seat's dry-ground search, a world built on before its first load — shows on arrival as `srv.ancient.seat_failed`.

**Cost.** Measured on a `gds_desert` world (seed 20261107): the box is 88 × 13 × 88 = 100 672 cells, the basins about 2 000,
the shell and the shaft a few thousand more (only where the natural cell does not hold). The first boot of the body takes
**+0.4–0.7 s** (2.7 s → 3.1–3.4 s warm; 72 more chunks resident, 674 → 746) and the save grows by about **5.4 MB**
(16.1 → 21.5 MB — a third of the city's own stamp). Every later load: no block write, one composition (~5 ms, ~200 KB
transient). At runtime: the site record (a few hundred bytes) and one distance check per player per second for the hint. A
planet without a ruin pays one hash. An enclosed structure costs its box: (w + 8) × (h + 1) × (l + 8) cells, once.

**Tests.** `AncientRuinsTests`: the kit and its modules are underground and never reach the surface pools, and the surface
G.D.S. city never composes a ruin district; the composer is deterministic, fills every district with a ruin module and replays
its pins; at least four crates on dry floor, ground floor first; basins flooded to the floor line with 3–8 ore cells right
under them, at least six Ressaw blocks, a ladder from floor to ceiling and an open doorway; props in corners as plain cubes,
the skull the rarest over 40 ruins; the roll is rare (2.5–5.5 % over 4 000 bodies), deterministic and off with the Vaults
option; a generation-34 world never gets one; the city world always does — under the city, sealed (no open cell touches
outside air, liquid or loose ground except at the entrance), flooded with ore, crates in their containers, abandoned, stamped
once (a mined wall stays mined after a restart); a jungle world's forced ruin sits under a vent tower away from the pads and
VEGA points it out; an authored underground whole template is stamped as built (its tint, every wall, its door hung, its
loot spawned, nobody home, sealed, a plain tower, VEGA's own line) and an authored underground settlement kit is composed
like on the surface (its pinned composition and grid, every composed block in place, sealed, its doors hung, no residents).
`AncientRuinAdminTests` (#3421): `/ressaw` is refused without cheats; a generation-34 world answers that it has none; on the
city world the admin lands inside the ruin's box on dry floor beside the suit crate; `/ressaw list` names the candidates
nearest first, and bad numbers get the usage or range answer; across bodies the admin lands on the predicted body, inside its
ruin; and (Slow, three seeds) every visited body's stamp matches the prediction — a record for every predicted slot, a G.D.S.
ruin wherever it was placed, none where nothing was predicted.

**Watch items.** Underground structures have no planet-map POI; the G.D.S. pools assume Ressaw is still
(#3335 — only what a broken Ressaw block lets out flows, a bounded leak, #3433; the generated pools never do); an enclosed structure's living markers are ignored on purpose (above) — if authors want an inhabited underground
place one day, that is a decision, not a fix.
## 51. Soaniri, the Sounder home world (#3358, #3367 — the Sounders story pack, 2026-11-07)

**Why.** The Sounders' song ends at home: Soaniri, the one world of the detuned Ornemis system that the pack reveals per
player once they learn the Song of Return (#3357; story and chapters in [STORY_SOUNDERS.md](STORY_SOUNDERS.md)). The world
had to sing — its plants, its crystals and its tower — and to carry the three places of chapters 7 and 8: the village of the
last Sounders, the ruins of the old ones and the Choir Tower.

**The type (`sounder_world`, no terrain-generation gate).** Nothing in it moves another world, so no generation was bumped:
every new behaviour sits behind a field only this type sets (`SingingMeadows`, `MonumentCount`, the `monuments` kind of
`AllowedStructures`), and the new flora are authored species that join no roster. `selectable: false` + `spawnWeight: 0`
keep it out of the planet roll, the generation retype pass and the asteroid families; it reaches a galaxy only as the body
`ornemis-world` of the pack system (`GameServerStoryPacks.Systems`, the system's `planetType`). `fixedName` "Soaniri"
(`planet.sounder_world.name`). Rolling `downs`/`hills` (amplitude 12, calm terrain: no volcanoes, massifs or rifts), mild
(18 °C), breathable, gentle weather (drizzle, fog, little wind, no meteors), a lavender sky, small lakes (waterAbundance 0.15 —
at 0.3 a seed could drown the pad's whole neighbourhood, and too little for a tinted sea), no machines (`enemyDensity` 0), peaceful rolled fauna plus the four
authored Sounder creatures (`soundi`, `soundrak`, `quali`, `soundeling`, #3359 — the Soundrak hostile from the start, #3424,
[CREATURE_RIG.md](CREATURE_RIG.md) § "The bodies of Soaniri"). Three biomes, all chime moss but one:
**chime meadows** (chime moss over soil), **crystal slopes** (chime moss over stone, relief ×1.4) and the **reed marsh**
(mud). Shallow `obsidian` and `resonance_crystal` veins. `restrictStructures` with only `monuments` (on a save of any generation — the pack reaches old galaxies too): no towns, bandits,
lodges, factories, wrecks, vaults, chests or unique sites — but 4–6 rune monuments (`monumentCount`, drawn after the classic
roll from its own hash, so the rng stream is the classic one).

**The blocks.** `chime_moss` (terrain, palette `crystal` — the rune stones glow violet on it), `carved_obsidian` (building,
also a workshop recipe from obsidian), `resonance_crystal` (ore, casts a soft teal light, `usable`: the use key sings one
tone — a hash of its cell — or, on the Choir Tower, its pipe's tone). The singing plants `chime_reed`, `bell_bloom`,
`bell_bloom_open`, `harp_vine`, `echo_flower` are **authored `FloraCatalog` species without the `flora_` prefix** (the pack's
texture names): `FloraCatalog.IsPlantKey` (every `flora_*` key or any catalog species) replaces the prefix test in the mesher's
plant traits, the texture alpha rule (`TextureTiles.AlphaModeOf` → cutout), `WetCell`, the texture catalog and the walk-through
props (`WalkThroughBlocks.IsProp`, #3422 — with the bare prefix test the client's out-of-world guard read a chime reed in the
body's cell as "stuck in a block" and snapped the player back to the spot before it), so they draw as cross billboards (the
chime reed tall, the harp vine hanging), never take the world's flora hue and have no collider (`solid: false`). They are inserted before the crops in the catalog (authored: no roster id moves); `FloraCatalogOrderTests`
and the leaf-alpha bake list carry them.

**Light blue and light green (#3423, Justus 2026-11-08).** Purely visual — no block id, no generation and no save change. The
`chime_moss` tile is light green with aqua clumps, the singing plants have light-green stalks and leaves and light-blue bells,
tips, strands and throats (recoloured from the generated tiles by `tools/ai-assets/recolour_soaniri.py`, deterministic; their
`color` in `data/blocks.json` follows), the resonance crystal stays light blue. Two planet fields carry the rest:
`floraPalette` (`PlanetType.FloraPalette`, `"#rrggbb"` entries — Soaniri's six light greens) replaces the any-hue roll of the
wild plants' per-world colours (`FloraTints.For(seed, location, key, planet)`: a species picks one entry by the classic hash,
saturation ±12 % and brightness ±8 % jittered, the hue kept) and the world's base flora hue (`FloraTints.ForWorld(…, planet)`);
every caller passes the world's type — the client's mesher tints, plant lights, meadow flowers, far-terrain wash, orbit look
and map baker, the server's world hue and bio samples. Greens only, because the block shader turns an accent species'
blossoms by about 120° from its tint (`FloraAccent.hlsl`): from a light green that lands on light blue, from a light blue on
pink. `evergreenFlora` (`PlanetType.EvergreenFlora`) keeps the plants' colours all year: the seasons still run (warmth,
growth, the HUD), but `SeasonLook.TargetFor` sends no autumn turn to amber and red and no winter paling for such a type. A
type without the fields is unchanged. The rune stones and ancient bricks keep the moss's `crystal` biome palette.

**The rolled animals too (#3448, Marcel 2026-11-09).** `faunaPalette` (`PlanetType.FaunaPalette`, the mirror of
`floraPalette` — Soaniri's five light blues and aquas and three mints, every one well lighter than the moss) dresses the
five ROLLED species of the "few" roster: one post-pass in `CreatureGenerator.GenerateRoster` after every rolled pass and
before the authored records join (`FaunaTints.Dress`) gives each a body of one entry (saturation ±12 %, brightness ±8 %
jittered, the hue kept — `FloraTints.Jittered`) and a belly of another entry that is at least 0.04 lighter in luma, else
the body lightened 45 % toward white (`FaunaTints.CoatFor`). The pick is a hash of the species' own voice seed, so no RNG
draw is added: every other type rolls bit-identically, and the authored four (the Soundi included) keep their designed
colours. A species the admin commands `/biped` and `/arachnid` roll into the roster at runtime is dressed the same way
(`FaunaTints.Dress` on that one species; `/hound`'s Schuppenhund keeps its scales — Soaniri rolls no hound). Rosters are
not saved, so an existing Soaniri recolours on its next load; a tamed pet and a bio sample keep the
colours they were taken with. `faunaTheme: "cold"` dresses them in warm coats and soft skins instead of the crystal world's
derived crystal and armour hides. On the client the world's look carries the palette (`FaunaThemes.Look.Palette`, the HOME
world's for a pet or a clone): `CreatureCoat.PatternRgb` then gives no bold black or white marks and puts a shifted mark on a
palette hue, and the micro-fauna take their colours from it (`MicroFaunaView.TintFor`, without the planet's hue rotation).

**The singing meadows (`WorldGenerator.SingingMeadows*.cs`, `PlanetType.SingingMeadows`).** One chunk pass before the pads
are flattened. The zone of a column comes from its resolved biome (mud → marsh, moss over stone → slope, other moss →
meadow). Per surface column, on its own host and in patches (an FBM field, scale 14): meadows grow bell blooms 5 : chime reeds
4 : echo flowers 1 (16 %), slopes reeds 3 : blooms 2 : echo 1 (6 %), the marsh dense chime reeds (32 %); a slope column without
a plant now and then pushes up a lone resonance-crystal shard. Anchor props, written like the set dressing (anchors within 3
columns of the chunk, air cells — and a singing plant — only, so a vine never hangs from another vine): **obsidian outcrops**
(radius 1–2, 3–6 high, every column on its own ground, two in three with a crystal cap; slopes 1 %, meadows 0.25 % of the
columns) and **harp arches** (two obsidian pillars two cells either side of the anchor, a lintel 4–5 above it, harp vines
hanging under the lintel, half with a crystal on top; slopes 0.4 %, meadows 0.12 %; a steep anchor builds nothing). Every
salt is `0x3358_0A0x`. `WorldGenerator.SingingZoneAt` exposes the zone (the server's site search prefers one per site).

**The three sites (placement in `GameServerSounderWorld*.cs`; geometry in the WorldGeneration builder `SoaniriBuilder*.cs`
with `SounderSiteLayout`, #3522).** Stamped first in the structures stage, on the
`sounder_world` type only, like the unique sites: placement record `sounder:<key>` (index 0), the blocks written once inside a
repo transaction, every later load re-derives only the transient part from the record. The search weighs 90 seeded spots in
the site's distance band from the home pad (a second round three times as far out only when the first found no dry spot):
dry under the centre and eight rim samples, clear of every pad and earlier site, scored by the spread of 13 ground samples
plus 25 off the preferred zone; the floor is the median sample and `SoaniriBuilder.LevelDisc` fills up to it and clears the hills and
meadow props above. The monuments reserve the three footprints (`AppendSounderWorldReservations`); the world map lists them
(`poi.mirun`, `poi.ornasa`, `poi.choir_tower`); each is a pack site (`RegisterPackSite("sounders", <key>, …)`, the markers
`pack_site:mirun` / `pack_site:ornasa` / `pack_site:choir_tower`).

- **Mirun** (48–110 blocks out, prefers the marsh, radius 15): a moss plaza with a ring path of ancient brick, the bell post
  (carved obsidian, four `chime` blocks under its arms, a crystal on top) with bell blooms and an echo flower beside it, six
  5×5 huts of brick and reed planks on a ring (doors toward the plaza, a chime on every roof), three paper lanterns and a
  fringe of chime reeds. Every load spawns six Sounder villagers (`ServerNpc.Look = "sounder"`, settlement `mirun`, soft
  Sounder names) outside their doors and **the Eldest** (`CharacterId = "eldest"`) by the bell post. They are dressed like
  every Sounder NPC (`DressAsSounder`, #3449 — they used to keep a settler's human skin, outfit and size): a skin and a sash
  from `SounderRules.LookFor`, the Sounder's scale from `SizeFor`, all keyed by the name (the Eldest by its character id);
  the Eldest is the tallest (`SounderRules.MaxSize`).
- **Ornasa** (140–240 out, prefers the meadows, radius 22): broken obsidian paving, a broken outer wall, an amphitheatre with
  eight broken rune pillars (they sing their words) and a crystal on a plinth, and six slots on a ring 16 out: three ruined
  halls (two with a relic cache) and three **sealed sound chambers** (5×5×4 carved obsidian, a two-high sealed doorway toward
  the amphitheatre with a crystal above it, a relic cache inside). `OrnasaChambers`, `OrnasaChamberAtSeal(cell)`,
  `IsOrnasaChamberOpen(i)` and `OpenOrnasaChamber(session, i, byBlaster)` (seal → air; `chamber:opened` when the blaster did
  it) are the items pack's hooks; chamber 2 belongs to the **bell-bloom trail** — five bell blooms on an arc from the
  amphitheatre's edge to its door.
- **The Choir Tower** (220–330 out, prefers the slopes): a **barren ring** of radius 24 (the moss turned to scree, its plants
  gone — the old hunger), a carved-obsidian base, a round tower 24 high (walls 3.2–4.5 from the axis, crystal bands at 8 and
  16, a doorway in the south, a spiral of one step per level around a central column), and on top a platform of radius 7 with
  a rim and the **eight pipes** 5 out, pipe *i* = tone *i* clockwise from north (`SounderSiteLayout.ChoirPipeBase`), the low
  tones the tall pipes (3, 3, 2, 2, 1, 1, 0, 0 obsidian cells under a crystal, so every crystal is within a pillar's reach). The
  pipe bases are the melody site `choir_tower` (`RegisterMelodySite`, every load) and the pack site sits on the platform.

**The singing plants as puzzle helpers (#3367, `GameServerSingingPlants.cs`).** `HearSingingPlants(session, tone,
instrument)` takes every tone a player plays on a Sounder world (the melody bar's free play and every struck resonance
crystal): an **echo flower** within 8 blocks sings the last ≤ 8 tones back in the Sounder voice once the player was quiet for
1.2 s (`NoteSequence`, source `echo_flower`); a **phrase of the Song of Return** (`SoundersIds.SongOfReturnParts` in the note
alphabet) opens the bell blooms in hearing — the wild ones close again after 45 s, the trail opens one bloom per phrase, in
order, when the player stands near the next one, and stays open; its last bloom opens chamber 2, raises `melody:solved` with
`bloom_trail` and VEGA says `vega.sys.bloom_trail`. The trail's state is its blocks (a picked bloom counts as open). Wrong notes
do nothing. **Client:** `SingingPlantChorus` (Client.Core) + `SingingPlantsView` hum the nearest three plants (different kinds
first) within 10 blocks on three pooled loops (`plant_chime_reed_loop`, `plant_bell_bloom_loop`, `plant_harp_vine_loop`) and
silence every plant within 24 blocks of a Soundrak; `AnomalyView` draws a faint drifting Quali bell over every space anomaly
once the player's pack reached chapter 5 (`SoundersPackProgress.QualiShimmer`, from the Journal's `StoryPackStates`).

**Tests:** `SoaniriWorldTests` (the type and its locales, never rolled in 60 huge galaxies, the blocks and plants as
billboard flora, every plant on its host and outcrops + arches present, the pass identical in any chunk order, no other type
grows a singing plant, the zones), `SoaniriSitesTests` (the three sites apart and clear of the pads, the eight pipes as the
melody site in compass order + the pack sites, the villagers and the Eldest, three sealed chambers and the closed trail, 4–6
monuments clear of the sites, stamped once — a reload keeps an edit and re-registers everything — and the same places for
the same seed, nothing on another world), `SingingPlantsTests` (the phrases, the echo, wild blooms open and close, the trail in
order to its chamber, the blaster's chamber once, crystals and pipes as instruments), `SingingPlantChorusTests` (Client.Core:
the budget, the fade, the Soundrak's silence, the shimmer's chapter gate), `SoaniriWalkThroughTests` (#3422: every plant a
walk-through prop; a walk through a band of singing plants and across the seam both ways keeps every reported position and
never probes a cell the out-of-world guard would read as stuck), `SoaniriPaletteTests` (#3423: the creatures, moss, plant
tiles and wild-flora colours in the blue/green band, the bodies readable on the moss, a type without a palette unchanged),
golden `sounder_world-gen34`.

## 52. Generation 36 — the rune shrines (#3416, 2026-11-08, Justus' F1 reports)

**Why.** Two player reports from Justus (2026-11-08): the Sounders' shrine step could not be answered "the way VEGA
says" because the rune stones stood alone on the hills, one by one, while the story speaks of a shrine of eight. Marcel: the
rune stones should not come as single stones but with a small ruin around them, shrine-like.

**The gate.** `WorldDescription.RuneShrineGeneration` = 36 = `CurrentTerrainGeneration`. It is a chunk pass, so a world of
generation 35 or older keeps its lone stones and every chunk bit for bit (no golden moved). From 36 the generation-1
`rune-stone` prop row is off wherever shrines can appear (its gate `PropLoneRuneStone` closes; the row stays in the table so
the precedence of every older generation is unchanged) and the shrines take its place. Worlds: the lone stone's own rule
(`PropRuins`: solid ground, air, not cratered); a type with a structure whitelist only when it keeps its rune relics
(`monuments` — `RuneShrinesAllowedOn`: Soaniri yes; Titas, Valuma and KuBa-W no — those keep their **lone** stones, the row
stays on for them); not on a world whose cells cannot hold a shrine and its margin.

**Where (`WorldGenerator.RuneShrinesGen36.cs`).** The world is cut into cells of about `RuneShrineCellSize` = 112 blocks (X
wraps with the circumference, Z with the latitude period; 54 × 27 cells on a 6000 world). A cell rolls a shrine with
`RuneShrineChance` = 0.8 and tries up to `RuneShrineSpotTries` = 4 seeded spots, each at least `RuneShrineMargin` = 22
blocks from the cell's edges, until the ground holds one: 17 samples (the centre, the eight ring spots, the eight rim
pillars) within a relief of `RuneShrineMaxRelief` = 5, every sample dry (no sea, pond, river, generation-1 lake, oil seep,
lava sea or volcano crater), no band over and no cavern, hall or tunnel under the centre and four rim points
(`ColumnHasBandAbove` / `ColumnHasVoidBelow`), and clear of every landing pad's levelled ground by a few blocks. The floor is
the median sample. A cell's site is memoised per generator (dropped with the column memos on a mode change). Because the
margin covers the shrine plus the widest guarded reach, a column only ever asks its own cell.

**The ruin.** In the shrine's own frame (turned by a seeded quarter turn): a **floor** disc of ancient brick (dx² + dz² ≤ 30,
eleven across) at the floor row — brick fill from a lower column's ground up to it, a higher column's hill cut away above
it, 14 % of the cells worn (the ground shows through), caves right under it plugged three deep; clear air up to six over the
floor (three over a cut column's ground). An **altar** — one ancient brick on the floor in the middle. The **ring**: eight
spots at radius 4 (4 and 4.24 out, one per 45° sector); a rune stone is two or, 35 % of the time, three tall. Half the
shrines are **complete** (all eight); the others keep three to six stones and a brick stump on half of the empty spots.
Eight **rim pillars** of brick between the ring's bearings, 5.4 out, 60 % standing, one to four tall; half the shrines have
an **arch** over the way in (the two gate pillars four tall, a lintel five up — broken half the time: one pillar two tall
and only the left end of the lintel). **Loose bricks** on 5 % of the free floor (never in the way in) and a **data cache**
beside the altar in 40 % of the shrines. Rune stone and brick wear their column's biome look like everywhere
(`BiomePalettes`); there is no glow (the lone stones had none either — glow is the monuments' server stamp).

**Why a complete shrine is a singing shrine.** The Sounders' ring rule (`MelodySiteGeometry.FindRing`, used by
`GameServerMelodyPuzzles.Sites.cs`) wants an ancient brick (or a Song Spindle) in the centre and exactly one rune-stone
column in each 45° sector 1.9–5.8 blocks out, from one row under the centre to three above, all within 1.5 of the same
distance. The altar is the brick; the ring is 4 / 4.24 out; every other block within 5.8 is brick, never a rune stone, so no
sector holds two. Striking a stone of a complete shrine registers a `ring` melody site and the s2 / s6 steps start there like
at a ring the player built. A partial shrine is never a ring (a sector is empty) — the player may put the missing stones
back. Its stones still sing, and three or more of them call an Echo.

**The other passes keep out.** Each pass that anchors something with a spread asks `RuneShrineClaims(planet, x, z, reach)`
before it builds and skips an anchor whose spread reaches a shrine's floor: trees (crown 4), giant mushrooms (cap 4), the
generation-1 giant flora (3), the giant trees (16 — the widest, it sets the margin), the Fifi plants (3), geysers (0), the
set dressing (8) and Soaniri's singing props (3). So no trunk is cut by the shrine's clear air and no crown floats; plants
and props of the ground itself are cleared inside the floor. The shrine pass runs after all of them and before the pads are
levelled (a shrine keeps clear of the pads anyway).

**Numbers.** Measured over ten normal types (meadowlands, savanna, desert, jungle, varied, tundra, rocky, swamp, boreal,
badlands) × two seeds within 600 blocks of the pad: **one shrine per ~23 000 columns** (one every ~150 blocks), **49 %
complete**, the nearest complete one **36–226 blocks** from the pad. Steep alpine worlds (`highland`) get few (one per
~300 000 columns). The lone stone it replaces was one per ~8 300 dry columns but a single stone; a shrine holds ~6.2 on
average, so there are about twice as many rune stones per area as before, in a third as many places. Cost: a cell's site is
built once per generator (17 height samples, the water probes on 17, the band / void probes on 5, up to four spots —
about 0.6 ms); a chunk asks the cells of its four corner columns and returns at once when no floor reaches it.

**The server's seam.** `WorldGenerator.RuneShrinesNear(planet, x, z, radius)` lists the shrines near a column (nearest first)
and `TryFindNearestRuneShrine(planet, x, z, radius, accept, out shrine)` walks the cells ring by ring and stops as soon as no
farther ring can hold a nearer one. `GameServer.NearestRuneShrine(Vector3f from, int maxDistance = 480)`
(`GameServerRuneShrines.cs`) returns the **altar** of the nearest complete shrine of the active world that no settlement, rail
line, lodge, buried ruin or monument was stamped over, or null. It is seed arithmetic (no chunk is loaded; a stone mined since
is not noticed). The story can point its shrine steps at it.

**Tests.** `RuneShrineGenerationTests` (generation 36 turns the lone stone off and an older world has no shrine; Titas and
Valuma keep their lone stones at generation 36 and raise no shrine; a normal planet holds no rune stone outside its shrines
over 13 × 13 sampled chunk columns; a complete
shrine has its altar, floor and eight stones and `FindRing` from the altar finds exactly those; a partial one keeps three to
six and is no ring; every shrine on a meadow, a jungle, a desert and a tundra stands on solid ground with nothing but itself
up to twenty over its floor; the same for a seed and from either side of a chunk edge; clear of a pad; the guard; the rate
and the nearest complete one within 400 blocks of the pad on nine worlds in ten), `RuneShrineServerTests`
(`NearestRuneShrine` finds an altar in a ring, striking a stone there in chapter 2 starts the shrine's echo game; none on a
generation-35 world), golden `meadowlands-shrine-gen36` (a 5472 body: at the default circumference every golden sample chunk
lies in the margin band between shrine cells).

**Watch items.** The server's structure stamps (settlements, cities, monuments, unique sites, the Sounder sites) do not avoid
the shrines: they level their own footprint, so a shrine half under one keeps its other half (`NearestRuneShrine` skips a
shrine under a settlement, rail, lodge, buried ruin or monument). A shrine's stone scans as material, like a lone stone, and
`RuneSiteKind` calls it `lone`.

## 53. Generation 37 — the landmarks (#3483: #3484–#3500, 2026-11-11, the school club's giant buildings)

**Why.** The school club handed in a list of giant buildings — a leaning tower, a Roman city gate, a mine, a statue of the
Soundi, a burger restaurant shaped like a hamburger — most of which should stand only as ruins that never look the same
twice. This generation builds the framework; the buildings follow as content.

**The gate.** `WorldDescription.LandmarkGeneration` = 37 = `CurrentTerrainGeneration`. A server-side stamp like the rail
ruins and the buried ruins: every chunk of every generation stays bit-identical and no golden moves; the gate only keeps a
landmark out of a world created before it.

**What it adds to the pipeline.** One line in the structures stage, `StampLandmarks`, after everything that stands on the
ground and before the buried ruins: at most ONE authored giant per planet (a hash roll, about every third), never on an
asteroid, an airless, gas or void world; on a type with a structure whitelist only landmarks that name the type (Soaniri
lists `landmarks`). The template is authored in the structure editor, stored in a compact body, turned by a quarter turn
and — for a ruin — run through one shared ruin pass with the instance's seed. One placement record, one stamp; above the
ground row no foundation plate, below it only blocks and cavity cells, every cavity sealed.

Everything else — the template fields, the compact body, the ruin pass step by step, chests and loot tables, sound
emitters, dens, discovery, the streaming lift and the far silhouette, authoring — is in [LANDMARKS.md](LANDMARKS.md).

**Tests.** `LandmarkTemplateTests`, `StructureRuinerTests`, `LandmarkStampTests`, `LandmarkWorldTests`, `LandmarkClientTests`.

## 54. Generation 38 — one structure pipeline (#3510: #3511–#3524, 2026-11-12)

**Why.** About 35 kinds of built structures reached a world in at least five different ways — five ways to remember what
stands, a keep-clear check that missed half the kinds, eleven decay passes, seven seat searches — and only four families
could be opened in the editor. This generation makes the new-world half of that consistent; the whole story is in
[STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md).

**The gate.** `WorldDescription.StructurePipelineGeneration` = 38 = `CurrentTerrainGeneration`. Server-side only: every
chunk of every generation stays bit-identical and no chunk golden moves. Below 38 every stamper, every keep-clear check and
every decay pass runs the old code byte for byte (`StructureGeneratorGoldenTests`, `StructurePlacementGoldenTests`,
`StructureWriterGoldenTests` pin it).

**What a generation-38 world gets.**
- One footprint registry (`StructureFootprints`) every stamper registers with and every keep-clear check asks — vaults,
  cubes, chests and unique sites no longer land in a camp, a factory, a monument or a ruin.
- The fallen settlements, the monuments' erosion, the buried G.D.S. ruin's decay and the SPS labs run the shared
  `StructureRuiner` (settle included — no floating storeys).
- Settlement templates may turn and may stand as ruins (a turned template records `turns=` on every path, the legacy
  re-derive of settlements switched on after a first visit included); chest / sound / den marker settings work in
  settlement and station templates; station templates resolve material tokens; generator entries (`source`) sit in the pools
  next to authored templates — built from their seed and parameters alone (a settlement or city entry is purely procedural,
  `station_kit` is no entry; a metropolis entry is the `city` source only).
- A station pinned to a complete template replays that template even when its template coin says no (older worlds keep the
  old replay, which stamped the procedural interior over it on the next session — changing it would change their stations).
- Planet and space wrecks are the real ship layout (repairable, `hull` ruin profile) instead of a box. A space wreck pins
  its design and its layout fingerprint (`SpaceWreckLayouts`); a changed layout drifts as that design's box. The planet
  wreck records its hull's extent, and later loads reserve that box as the crash site instead of a fresh pick. A wreck new
  since #4767 also wears its ship's trim, marked in its record (`trim=1`, `SpaceWreckTrims`); the blocks of the wreck, its
  decay and its loot are drawn as before, so the terrain generation did not change ([SHIP_TRIMS.md](SHIP_TRIMS.md)).
- The SPS lab's lab module stands as built (keep cells), roof and walls whole.
- Fresh procedural settlements are recorded as `procedural`; only a generation-38 world reads that marker back, and no
  template may be keyed `procedural`, `kit:…` or `source:…` (the loader drops one).

**A stamper stops on its way (#4789).** A world somebody flies down to is loaded in steps while the others play on, and one
step may not hold the server for longer than about 100 ms. So whatever searches a seat or writes blocks takes a
`WorldLoadPace` and returns `IEnumerable<string>`: it asks `pace.Due` wherever it can stop and yields there what it is at.
A load at once walks the same code with a pace that is never due, so both ways give the same world. Rules for a new one:
- Its progress lives in its own locals, in the run or in the `LoadedWorld`, never in a field of `GameServer`: another world may
  be loaded between two pieces.
- It never yields inside `RunInTransaction` (one piece, one transaction) or while it walks a list the running tick may change.
- The mark that something stands is set after the last piece.
- A function that is called outside a load (an admin command) is run through with `Finish(…, WorldLoadPace.Whole)`.

`WorldLoadRunTests` compares both ways, cut at every place a step can stop.

What changed for **every** world (not gated, bug fixes): counts per kind, a settlement's tier and verdict and the wreck
design are written down on the next load and read back from then on; the guardian-core chamber is written once (an older
save, whose every load wrote it, keeps what stands — the chamber's chunk already holds its edits); chests no longer
duplicate on a reload; a nudged data cube stays; standalone ruins, monuments, text tablets, chests, data cubes and the
guardian core have placement records (backfilled on the first load of an older save, `StructureBookkeepingTests.OldSave`).

**Tests.** `StructureGoldens*` (generators, placement, writers), `StructureSourceTests*`, `StructureBookkeepingTests*`,
`StructureRuinerTests*`, `StructureDecayTests*`, `TemplatePipelineTests`, `TemplatePipelineEntryTests`,
`TemplatePipelineWorldTests*`, `StationTemplatePinTests`, `StructureTypeRulesTests`, `StructureFootprintTests`,
`UserShipTests`, `WreckLayoutGenerationTests`, `WreckLayoutStampTests`, `SpaceWreckLayoutTests`.

## 55. Generation 40 — the geography package (#3555: #3556–#3573, 2026-11-13)

Three additive steps that let the land and what stands on it fit together. `WorldDescription.GeographyGeneration = 40`
(`CurrentTerrainGeneration`); every change reads it, so every older world generates and places byte-identically.

**The surface height in three stages** (`WorldGenerator.GeographyGen40.cs`). `NaturalSurfaceHeight` is what every older
generation answers (the raw relief, one landmark overlay, the sea rows, the sand-sea raise). From generation 40
`SurfaceHeight` lays two stages over it — the **valley** stage and the **site-grade** stage — and memoises the result
(`_stagedCache`, cleared with the other column memos). What must not see the later stages reads the natural one:

| Reads the natural stage | Why |
|---|---|
| the calibration sample | the sea level is a percentile of the natural ground (no valley turns land into sea) |
| the river routing and rasterisation (`BuildRiverField`, `SampleRiverGrid`) | the valleys are cut toward the routed water — the routing cannot depend on them (a thread-static `t_naturalOnly` scope guards the build) |
| `SummarizeSurface` (orbit sphere, sky bodies, landing map, weather map) | a bake for a body in the sky must never build that body's river field |
| the biome pick (`BiomeIndex` reads the natural height whenever it is given the column's own surface; `BiomeIndexAt` and the other public biome queries read it directly) | valleys and grades never move a biome border, and asking another body's biome never builds its river field |

**River valleys** (#3557–#3559, `RiverValleys.cs`). `RiverField.Build` keeps the EDGE columns of every surface reach (a
river column with a 4-neighbour that is not one) as samples — position, water surface, class — bucketed by 16-block cell,
plus a mask of the cells any sample can reach. The class comes from the reach: a brook (one or two wide), a river that has
gathered flow, a trunk, a lake. Per sample the allowed height is `water + rise(distance)`; within the reach's inner 70 % the
ground is cut down to it, over the outer 30 % the cut fades out; the deepest cut is capped per class (a river through a
massif widens its gorge, it does not carve the mountain away). The lowest answer over every sample in reach wins.

| Class | Reach | Flat floor | Slope beyond | Deepest cut |
|---|---|---|---|---|
| Brook | 10 | 1 | 1 : 1 | 10 |
| Gathered | 22 | 3 | 1 : 2 | 20 |
| Trunk | 36 | 6 | 1 : 3 | 28 |
| Lake | 18 | 3 | 1 : 2 | 12 |

`PlanetType.valleyStrength` (default 1, 0 = none) scales the reach, the floor and the cut; lava rivers take half of it
(`ValleyStrengthPercent`); `river_lowlands` carries 1.25. The rules that keep the water where it is: a river column keeps
its own height (its carve is the field's), a column beside a surface river column never sinks below that river's water
(`KeepWaterSealed`, the generation-24 seal by construction), and land never sinks into the sea (`KeepAboveSea`).
Underground (karst) reaches record no samples. Floodplains and lake shores are still flagged by the rasteriser against the
natural ground — beside a trunk they lie within the six-block floor anyway.

**Distance layers** (#3561). The same build runs two multi-source breadth-first passes over the network's 16-block grid:
blocks to the nearest fresh water (a stamped surface river or lake) and to the nearest sea cell (`RiverGeography`).
`FreshWaterDistance`, `CoastDistance` (both `RiverGeography.None` on a world without routed rivers) and `AltitudeQuantile`
(the calibration's sorted heights) are what the site search asks.

**Site search with a map** (#3563–#3564, `GameServerGeography.cs`). Each kind in `data/structure_types.json` carries a `site`
object — `water` / `coast` (distance bands in blocks), `prominence` (`high` / `low`, the centre against a ring 48 blocks out),
`relief` (`flat` / `rugged`, the spread over a ring 16 blocks out), `altitude` (a band of height quantiles), `ground`
(biome surface blocks), `weights`. The guaranteed search draws its first ring exactly as before (all draws up front, so an
older world tries them in draw order and is untouched) and on a generation-40 world tries them best-first by the weighted
score; every hard check, the wider rings and the placement guarantee are unchanged. Shipped preferences: settlements by
fresh water on low to middle, flat, earthy ground; lodges by water or the coast, low; bandit camps in a rugged hollow away
from water; monuments on a hilltop; outposts on high ground; factories flat at middle height; landmarks flat with some
prominence; ruins, rail ruins and SPS labs neutral.

**Sites reserve their ground** (#3567–#3571, `SiteFlat.cs`). A fresh stamp seated `flat`, `slope` or `shelf` of a kind with a
`grade` (`radius`, `maxCut`, `maxFill` in `structure_types.json`) reserves its footprint before it writes
(`ReserveSiteGround`): the box joins the world's `SiteFlats`, the generator levels the box to the structure's floor and
grades the land within the radius toward it (several grades blend by weight), held within the cut and fill limits — where
the land is steeper, the stamper's skirt and cut (kept as the safety net) finish the job, and only the stepped apron is
gone. Pads win over a grade, a river column keeps its carve, a column beside a river never sinks below its water, a sea
column is never raised. Trees, giant flora, props, Fifi plants and singing props skip anchors near a box (the
`RuneShrineClaims` check every pass already asks), rune shrines do not seat beside one, and the cells eight deep under a
box are plugged after the stamps (`PlugSiteFoundations`, the pad rule). The resident chunks the grade reaches are dropped
when a site is added, so they regenerate graded.

- **When.** Only during the boot's `structures` stage of a body that had no block edit at load (`WithSiteGround`); an
  admin placing a landmark in a live world reserves nothing. A site already in the list is never added twice.
- **Pinned.** The list is written to `WorldMetadata.BodySites` (`minX,minZ,width,length,floorY,radius,maxCut,maxFill;…`)
  while it grows and read back in the landing-pad stage of every later load, before any chunk generates — never
  re-derived, so a changed template or rule cannot move the ground under a town.
- **Who.** Settlements (a ruined one with the ruin's grade), ruins, bandit camps, lodges, outposts, SPS labs, monuments,
  factories, the rail ruin, landmarks seated on the ground (a span across water reserves none) and the city world (its
  whole footprint at the pad's level with a ring half as wide again; the pads inside keep their own levelling). Not: the
  wreck, vaults, tablets, Sounder sites, unique sites, intercity stations, anything stilted, molten, on an island or buried.
- **The client.** `FarTerrainWorldInfo.Sites` carries the list (packed ints, additive); `FarWorldGenerator` applies it, so the
  far view meets the real chunks around a town.

**The site's own ground** (#3565). `StampSettlementBlocks` builds the foundation, the skirt and the shelf fill from the
biome under the footprint's centre (`FoundationGround`) instead of the first pool biome — every stamper that goes through it
(settlements, the city, ruins, camps, lodges, outposts, factories, labs, the rail ruin, intercity stations). Monuments and
landmarks keep the first pool biome: their material is part of the build that their replay re-derives from the record.

**Developer view** (#3566). `dotnet run --project src/BlocksBeyondTheStars.Tools -- layers <seed> <planetType>
[--circumference N] [--generation N] [--body id] [--start] [--step N] [--out dir]` writes the height, water, valley depth, fresh-water
and coast distance and biome layers of a body as PNG images (`TerrainLayerExport`, a minimal PNG writer, no dependency).

**Tests.** `RiverValleyTests` (only lowers, the seal beside every river column, never into the sea, both seams and a fresh
generator, older generations and a dry world unchanged, lava at half, the map reads the natural ground and builds no field,
biome borders, the distance layers, the Slow-tier cost guard 40 vs 39), `SiteGradeTests` (level box, limits, no steps, the
seam, pads win, the sea is never raised, no tree or hole in the box, older worlds ignore sites, the pin text),
`SiteGroundServerTests` (a fresh world reserves and pins, the reload reads the same list and the same ground, an older world
reserves nothing, the city, the landmarks, the search prefers what a kind likes), `FarTerrainSiteTests` (the client's far
terrain equals the server's over sites and valleys), `StructureTypeRulesTests` (the objects merge and validate), golden groups
`river_lowlands-gen40`, `highland-gen40`, `jungle-gen40`.

## 56. Generation 41 — the grown settlements (#3602: #3583–#3601, 2026-11-14)

Villages, towns and the G.D.S. metropolis used to have a rectangular ground plan: the stamper cleared, floored and skirted
every column of the settlement's box, a path frame ran round its edge, every kit module sat centred on an even grid with
its door facing −Z, the market stood in the grid's corner and everything stood on one plane. Generation 41
(`WorldDescription.GrownSettlementsGeneration`) adds settlements that look grown and keeps the planned-looking ones.
Server-side stamps only — every chunk of every older generation stays bit-identical, every settlement that stands replays
unchanged.

**Kits and the mix** (#3583, #3598). `StructureKit.MinTerrainGeneration` gates a kit for fresh draws
(`KitsFor(..., generation)`); a pinned replay finds it by key as before. New fields: `Layout` (`""` = the classic plot grid,
`grid` = grown grid, `grown` = road first), `Forms`, `MainStreet`, `Spacing`, `Extent`, `Flat`, and for city kits `Grown`
and `SuburbKit`. `tools/gen_grown_settlement_modules.py` adds `<tier>_grown_1` (weight 8) and `<tier>_grid_1` (weight 4)
next to the two classic modular kits (2 + 2): a fresh settlement is about 50 % grown, 25 % grown grid, 25 % classic.

**The plan** (#3584). A planned kit produces a `SettlementPlan`: the lots (module, function, corner, floor row, quarter
turns, size after turning) and a column map (`Unclaimed`, `Yard`, `Footpath`, `Lane`, `MainRoad`, `Plaza`, `LotColumn`,
`Green` plus a floor row per column), the plaza's centre and the form. `Serialize` writes
`plan|rev|layout|form|w|l|px|pz|lots|columns` (columns deflated + base64) into `StructurePlacementRecord.Plan`; a replay
bakes it (`SettlementPlanBaker`) and never plans again — no terrain read, no growth, no pool lookup beyond the pinned keys
(a missing module leaves its lot an empty yard, warned).

**The planners** (`SettlementPlanner`, `SettlementPlanBuilder.*`). Modules are picked from the kit (required first, then
weighted draws to a tier count; only the settlement's style and inhabitants — `IsAlien(seed)`) and sorted by
`StructureRoles.Ring` (market, notice house, tavern → houses and workshops → fields, gardens, pens, greenhouse, stable,
quarry). The skeleton: *grown grid* (#3586) — lanes along one axis with strides 18–23, cross lanes 22–31, the middle lane
the main lane to both edges, the plaza at the centre; *road first* (#3587) — `street` (one bending main road, side lanes),
`green` (the road splits round an elongated green that is the meeting place), `round` (a round plaza, a ring lane, one way
in), `cluster` (wandering, forking lanes), `cross` (two main roads crossing at the plaza), `bank` (a road a quarter in from
the side the nearest fresh water lies on; houses kept to the land side; without water a street village). Growth places
each module on the best free frontage of a road column: turned so its door (or `entrance` marker, #3585) faces the road
(`TurnsBetween`, `TemplateTransform.RotateY`), set back 2 to max(2, `Spacing`) columns (so a door's lane — the doorway and
two rows in front of it — lies on its own footpath, never on a road that may climb right there), a footpath from the door
to the road that touches no other way, a one-column gap to everything. The score wants the plaza for ring 0, a middle distance for ring 1, the edge for
ring 2 (plus a seed hash; the grown grid thins its edge; the bank village penalises the water side). Full frontages grow a
new lane (road first); a lane grown later stops before any building or footpath. A few 5 × 5 squares (a well or a bed)
fill gaps near the plaza.

**Heights** (#3590). With ground (`SettlementPlanRequest.Ground`, the site's surface heights), the road columns take the
lower envelope of the ground along the road network (no road column more than one block above a neighbouring one), are
clamped to ±`MaxRise / 2` (3) round the level plaza / green and shifted to start at 0 (`GroundBase` = the world row of
floor 0); every lot takes the height of the road column in front of its door, its footpath and yard with it. Flat kits,
stilts, lava and island seats plan on one level. Half steps: a lane or main-road column one block below a neighbour (and
none lower) carries a stone slab; NPCs read it as a full block, so every step they take stays one block.

**Site first** (#3589). A fresh planned settlement seats an empty box of the kit's extent (`SettlementStructure.Empty`)
with the guaranteed search, samples the ground of the site it found, reads the box side the nearest fresh water lies
beyond (`FreshWaterDistance` at four probes), plans, pins, reserves its ground and stamps. The instance stream still draws
the ruin verdict and the island wish.

**The mask** (#3588, #3591). A baked plan carries `SettlementStructure.ColumnFloors` (−1 = unclaimed). The stamper
(`StampPlannedBlocks`, seats `flat` / `slope` / `shelf`) clears, floors and skirts only claimed columns at their own floor
(the skirt in the biome's sub-surface, down to the natural ground, at most 48); the vegetation carve follows the claimed
columns plus the crown margin. The order is the ground of every claimed column first, then the vegetation carve, then the
structure's cells (`StampPlannedGround`, `CarvePlannedVegetation`, `StampPlannedCells`) — as in the classic stamper: the
carve removes every `wood_log`, and the village modules' roofs, ridges, posts and fences are `wood_log`, so a carve after
the cells left the planned villages roofless (#3605;
`GrownSettlementServerTests.PlannedVillage_KeepsEveryBuiltBlock_LogRoofsIncluded`). Every other kind that goes through the
stamper passes no map. Reserved
ground: one site per lot (with its yard, radius 3) and one per road stretch (same-height rectangles of road, footpath,
plaza and green merged greedily, radius 2), the kind's cut and fill limits (`ReservePlanGround`, `AddSiteFlats`).
`SiteIndex` buckets the world's sites into 32-block cells (box plus reach, both seams wrapped) so `TryGradeTarget`,
`TrySiteBoxAt` and `SiteClaims` only look at nearby sites — in list order, so every generation computes what the scan
computed.

**Rules by column** (#3592–#3594). `IntactSettlementAt` protects a planned settlement's claimed columns from their own
floor down (48), `AboveSettlementFloor` reads the column's floor, an unclaimed corner is free ground. The creature town
zone is the claimed columns grown by `TownWildMargin` with a breadth-first depth map (`TownDepthMap`). A ruin fills the
columns under raised floors with kept support before the shared ruin pass (one built lot spared) and removes it after.
`road_exit` markers (data `side=0..3`) dock the intercity station at the exit on its side, at the exit's height; the
`plaza` marker is the festival's square.

**Farms** (#3595–#3597). Functions `field`, `garden`, `pen` (`StructureRoles`, ring 2); modules `village_/town_field_1/2`
(12 × 8, crop rows on dirt with a path between), `…_garden_1/2` (6 × 6), `…_pen_1/2` (9 × 9, closed fence, the product
crate set into the −Z fence, an `entrance` marker above it, a trough, a lean-to), human and alien. The baker marks fields
(`field`, `w=…;l=…`), pens (`pen`, the inner area) and every crate of a pen (`pen_box`). The server
(`GameServerSettlementFarms.cs`, `GameServerPenAnimals.cs`) gives field crops `FieldRegrowSeconds` (240) instead of 30,
keeps two or three animals of a passive land species of the world in every pen (owner `pen:<x>:<z>`, exempt from the town
rule, put back in when they wander out) and lays one product every 180 s into the pen's crate, up to 12: `egg` (winged or
two-legged), `milk` (size ≥ 1.1), `wool` — from generation 49 a pen may keep a cow, a sheep or a chicken instead, which
lays its record's item (§64). Recipes: `fried_egg` and `pancake` (campfire), `rug_wool`, `bed_wool`; the grocer
sells eggs and milk.

**The city that grew** (#3599, `CityGrowth`). A city kit with `grown` (`city_gds_grown_1`, weight 6 against the classic 2):
the district map's `.` leaves a district to the land (`Role.None`); `CityLayoutSpec` gains a margin (`Shift` + `SuburbDepth`)
round the core and shifts every row whose distance from the middle row is odd by half a district (T junctions); streets
only where districts are, the band above the middle row and the gate roads in steel; the wall along the outline of the
districts grown by a street, open where a gate road crosses, a 3 × 3 tower on every outer corner; west / east gates on the
middle band, north / south on the street of the top / bottom row nearest the middle. Outside every gate whose 36 × 36 box
stays clear of the city a suburb is planned (`city_gds_suburb_1`, a straight street on the gate road, flat, human), baked
and merged into the city's one structure (so its houses are climate-controlled too); the suburb plans are pinned in the
city record's `Plan` (one per gate, `~`-joined). Every landing pad inside the larger footprint stays open ground. The spec
serializes a sixth field `grown:<suburb kit>`; five-field specs replay unchanged. The buried G.D.S. ruin keeps its composer.

**Editor** (#3600). The kit panel's *Layout* stepper swaps the plot-grid rows for the planned layout's rows (main street,
setback, extent, flat, forms); a city kit's district map is a clickable letter grid with the grown switch and the suburb
kit; the module function is a pick list; the `entrance` marker is in the palette; the `settlement` source previews a
planned kit on `relief` flat / slope / hills in a `form` of choice (`SettlementPlanBaker.Bake(..., plinths: true)` gives the
terraces their plinths on the editor's flat ground).

**Tests.** `SettlementPlannerTests` (deterministic and pinned losslessly, services present, no overlap, every lot's
frontage reaches the plaza over one road net, walkable steps of at most one and the rise cap, flat ground, the bank
village, every form, the bake carries the map / plaza / services / exits, farm markers, a ruin keeps its floors),
`GrownSettlementServerTests` (a fresh world pins and replays its plans, the box is protected only where claimed, the town
zone follows the claimed columns, a pen keeps its animals and lays into its crate, the field clock, the grown G.D.S. city
with its suburbs, an older world never draws a planned kit, a planned village keeps every built block — its log roofs
included).

## 57. Generation 42 — the giant ship wrecks (#3625: #3605–#3624, 2026-11-14)

**Why.** Huge authored spaceships — a carrier, a cruise liner, a battleship, a terraforming ark and an alien crystal
squid, up to 256 blocks a side — that nobody can build: they turn up only as wrecks, crashed on a planet or drifting in
space, a little different in every world.

**The gate.** `WorldDescription.GiantWrecksGeneration` = 42 = `CurrentTerrainGeneration`. A server-side stamp like the
landmarks: every chunk of every generation stays bit-identical and no golden moves; the gate only keeps a planet wreck out
of a world created before it. (The wrecks in space are a galaxy pass after the derelict stations and reach older saves
too.)

**What it adds to the pipeline.** One line in the structures stage, `StampGiantWrecks`, right after the landmarks: at
most one wreck per planet (a hash roll, chance 0.05 — about every 20th — × the structures frequency × the world option
*Giant ship wrecks*); never on a gas or void world or the finale body, but airless bodies and asteroids may carry one when
they are at least four footprints around; on a type with a structure whitelist only when it names `giant_wrecks`. The ship
is turned by a quarter turn and run through ruin revision 3 with the profile `crash` (its keel buried below the ground
row, what falls lies as scrap — crystal for the alien ship —, plants only with air, water frozen without it), seated by the
guaranteed search clear of pads, the crash site and the landmark (or partly in shallow water), pinned in one record and
written once as one structure overlay. It is open to mining; its chests fill once.

Everything else — the template, the toolkit, revision 3 step by step, discovery, the space wrecks, the client and the
editor — is in [GIANT_SHIPS.md](GIANT_SHIPS.md).

**Tests.** `GiantShipRulesTests`, `GiantShipTemplateTests`, `StructureRuinerCrashTests`, `GiantShipGeneratorTests`,
`GiantWreckPlanetTests`, `GiantWreckWorldTests`, `GiantWreckPlacerTests`, `GiantDerelictTests`.

## 58. Generation 43 — the lost civilizations (#3649: #3638–#3648, 2026-11-15)

**Why.** Peoples whose ruins exist only where they lived — one body, bodies of one kind, the bodies of one system — defined
as data, so the next people needs no C#. The first two: **the Vanished People and the Grand Technicians** (their sunken
ruins on one ocean world per galaxy) and **the Labyrinth Builders** (maze ruins on up to three toxic or airless bodies).

**The gate.** `WorldDescription.CivilizationsGeneration` = 43 = `CurrentTerrainGeneration` (save version 16 for the 15 new
blocks). A server-side stamp stored as structure overlays like the landmarks: every chunk of every older generation stays
bit-identical and no chunk golden moves; a generation-42 world gets no homes, no guarantee and no stage.

**What it adds.**
- **Homes, pinned.** The first time a generation-43 world starts, `CivilizationHomes.Pick` (WorldGeneration) chooses each
  framework civilization's home bodies — a pure function of the seed over the galaxy's **fixed** systems, so a growing
  frontier never moves one — and the server pins them in `WorldMetadata.CivilizationHomes` (an empty list = none in this
  galaxy). Never a type that keeps only its own structures, never a body another civilization took.
- **The ocean guarantee** (`UniverseGenerator.Civilizations.cs`, after `ApplyGuaranteedTypes` and by its rules, #2343
  above): a galaxy whose original systems hold no planet of a civilization's `guarantee.planetTypes` — the Grand
  Technicians name `ocean` — gets one: the eligible planet with the smallest hash (outside the start system, not the first
  breathable planet, not a type's first planet, never a landmark type, another guaranteed type, the gas giant or a world that
  keeps only its own structures) is retyped. A type the player switched off is never forced in; appended frontier systems
  are never looked at.
- **One boot line**, `StampCivilizations`, in the structures stage right after the Sounder world and before the settlements:
  on a home body untouched at load the civilization's sites (per pool a count from the seed, a weighted pick, a quarter turn,
  the seat — the guaranteed search on land, the sea floor under water, a basin dug where the sea is too shallow), pinned one
  record per site and written once as one overlay; every later load replays the records. On a home body the landmark and
  the giant wreck are suppressed; settlements, camps and the rest stay and keep clear of the sites.
- **Under water**: sunken sites are written in a water mode (water, never air, below the sea; no seals) except their air
  pockets, which stay air and refill a diver's tank.

Everything else — the civilization file, the tags, the templates, the stage step by step, the underwater seat and writer,
discovery, Codex, VEGA, rumours and adding a civilization — is in [CIVILIZATIONS.md](CIVILIZATIONS.md); the pipeline view in
[STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §4.

**Tests.** `CivilizationFrameworkTests`, `CivilizationStampTests`, `CivilizationWorldTests`, `LegacyCivilizationTagsTests`,
`MazeRuinSourceTests`, `SaveCompatibilityTests`; Client.Tests `CivilizationClientTests`.

## 59. Generation 44 — the fallen guardian giants (#3680, epic #3676, 2026-11-15, Justus' idea)

**Why.** Huge block-built hunter robots — the Guardian's, 14 blocks tall — lying in the landscape, fallen long ago. Most of
them are dead for good; about one in four can still wake when a player comes near, stand up and fight as a boss (the boss
logic is its own part of #3676; this section is the stamp).

**The gate.** `WorldDescription.GuardianGiantsGeneration` = 44 = `CurrentTerrainGeneration`. A server-side stamp of ordinary
block edits: every chunk of every older generation stays bit-identical, no chunk golden moves, no block was added (no save
version bump); a generation-43 world never grows a giant.

**What it adds to the pipeline.** One line in the structures stage, `StampGuardianGiants` (`GameServerGuardianGiantStamp.cs`),
right after the giant wrecks and before the buried ruins, so every surface structure stands already and the buried and
scattered kinds after it keep clear of the giants:
- **The rule** — `guardian_giant` in `data/structure_types.json`: `chance` 0.34 for a first giant (× the structures
  frequency; `ServerConfig.GuardianGiantChance` overrides it), `thresholds` [0.3] for a second one on a body that has the
  first, `cap` 2 — about every third body carries one, about one in ten two. Conditions `notVoid`, `notGas`, `notAsteroid`,
  `notCityWorld` (an airless rocky body may carry one); on a type with a structure whitelist only when it names
  `guardian_giants`; never the finale body; the host's switch `ServerConfig.PlaceGuardianGiants`.
- **The decisions** — `GuardianGiantSites` (WorldGeneration): the count, each giant's quarter turn, body seed (its rusted
  plates), seat-search seed and whether it can wake (`GuardianGiantRules.WakeShare`, a quarter) — each a hash of the world
  seed, the body and the giant's index on a lane of its own.
- **The seat** — the guaranteed search with the footprint registry and the kind's `keepClearFrom`: 40 from the pads, 30
  from the crash site and the wreck, 60 from towns, bandit camps, huts and outposts, 24 from fallen towns, factories,
  landmarks, giant wrecks and civilization sites, 48 from the other giant. Only a `flat` seat (dry, the ground spread at
  most 4, never water, ice or lava, no arch above and no hall below); ranked flat-first in the first ring. A giant without a
  seat records a skip.
- **The bed** — the seat reserves its ground (grade radius 6, cut and fill 6, §55): the bed is level at the seat's ground
  row and no tree grows into it.
- **The body** — `GuardianGiantBuilder` writes `GuardianGiantBody.Lying(seed, lit: false, facing)` around the anchor, which
  stands two rows over the bed (`AnchorAboveGround` = −`LyingBottom`): the back sinks one row into the ground, the arms, legs
  and head rest on it. Where the ground under a column dips anyway, it is filled (at most 4 deep) so nothing floats; a short
  plant left on top is cleared. Ordinary blocks (`metal_panel`, `rusted_panel`, `steel_wall`, `titanium_block`,
  `light_red_off`), mineable and unprotected.
- **The records** — a placement record per giant (kind `guardian_giant`, the bed's corner, floor and size, the pin
  `facing`/`seed`/`wake`/`ax`/`ay`/`az`) and a `GuardianGiantRecord` in `WorldMetadata.GuardianGiants` (`<location>#<index>`:
  the anchor, the facing, the seed, `CanWake`, state `dormant`, the corpse = the resting place) — what the boss logic reads
  and keeps. The body is written once (stamped feature `guardian_giant:<index>`); every later load registers the footprint
  and writes nothing — what players mine stays mined and the record's state is the boss logic's.

The editor shows the body as the source `guardian_giant` (parameter `turns`). Pipeline view:
[STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §4.

**Tests.** `GuardianGiantStampTests` (the rule, the seeded decisions, the stamp on a real server: record, cells, bed, margins,
determinism, the replay), `StructureSourceTests.GuardianGiant`, `StructureTypeRulesTests`, `StructureSourceTests`.

## 60. Generation 45 — the abandoned beds (2026-11-15, Justus' "Komische alte Betten")

**Why.** The beds in a giant wreck looked like the old one-cell bed (the ship templates place a plain `bed` cube), and they
worked: E set the home spawn (planet wrecks), the rest heal ran beside them, and a ruin's bed in the block-edit store (a fallen
settlement) counted for a base built around it — a ruin drew settlers. Marcel: a bed in a ruin must not draw settlers.

**The gate.** `WorldDescription.AbandonedBedsGeneration` = 45 = `CurrentTerrainGeneration`; save version 17 for the new block.
Every older world builds its ruins and wrecks exactly as before — no chunk golden, no structure golden, no giant wreck pin or
base hash moves (a boarded space wreck of an older save would otherwise stay away, GIANT_SHIPS.md §6).

**What it adds.** One block, `bed_abandoned` (`FurnitureShapes.AbandonedBedKey`): the bed's faces (every slot names the
`bed` tile over the bed's own region, so a texture pack's bed dresses both), category `building` (never a founding machine),
not airtight, no item — mined, it yields a plain `bed`, both halves at once like the bed. Every bed rule goes by the `bed`
block id (home spawn, rest heal, base index, founding, station crew and NPC bed search, settlement residents), so none sees
it. `AbandonedBeds` (WorldGeneration) turns a structure's beds into it where it is built:

- the giant wrecks, on a planet and in space (`GiantShipGenerator.BuildPlanet` / `BuildSpace`, `abandonBeds`), after the ruin
  pass and before the markers settle: two one-cell beds in a row become one two-cell bed, a lone one gets its foot on a free
  floor cell beside it (+Z first; never a kept cell, never within one column of a marker, below the ground row only into the
  hull's cavity) or stays a head alone. The markers come out exactly as without the pass. The space build cache keys it.
- every ruined structure the settlement stamp writes (`StampSettlementBlocks` with `Ruined`: the fallen settlements among the
  villages, the standalone ruins, the abandoned monorail station, the SPS labs): two-cell beds keep their halves, a one-cell bed is joined with the one beside it
  along its yaw axis or becomes a head alone — it never grows into a free cell (a cramped room kept the short bed because
  the long one did not fit, and the cell may be a door lane).
- the buried G.D.S. ruins (`AncientRuinGenerator.Compose`), the same rule.

Not touched: the crash-site wrecks (`WreckGenerator`, claimable and repairable into a ship, so their quarters stay a working
`bed` — two cells on a planet, the one-cell form in space, [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §6), the
derelict stations (no beds), the landmarks and civilization sites (their templates carry no bed — an author who wants one
in a ruin writes `bed_abandoned`).

**Tests.** `AbandonedBedTests`, `SaveCompatibilityTests`.

## 61. Generation 46 — the lively places (2026-11-20)

**Why.** Settlements of one tier looked alike (in a classic village more than half the houses shared one shell), nothing
stood in the streets, the lamps were two glowing blocks that cast no light, and a station was a station. The full
picture — including everything that is behaviour and therefore not tied to a generation — is in
[LIVELY_PLACES.md](LIVELY_PLACES.md).

**The gate.** `WorldDescription.LivelyPlacesGeneration` = 46 = `CurrentTerrainGeneration`; the save version stays 17 (no
block was added). The planner and the baker know no generation: a new plan gets `SettlementPlan.RevisionFor(generation)`
— revision 2 from generation 46 — and the pinned plan text carries it, so a settlement of an older world, and a suburb of
a grown city (`CityGrowth.Wall` keeps revision 1 on purpose), bake exactly as before.

**What a new world generates differently.**

- **Kits.** The planned kits `<tier>_grown_2` / `<tier>_grid_2` (`minTerrainGeneration` 46) are the only settlement kits
  a new world draws; the sixteen older ones carry `maxTerrainGeneration` 45 (`StructureKit.DrawnAt`). A hand-made
  village or town template becomes the centre of a planned settlement instead of being the whole settlement.
- **Modules.** 124 new shells and eight landmark kinds (`tools/gen_lively_settlement_modules.py`), two to three variants
  per function, human and alien, stored compact and expanded at load (`TemplateBody.Expand`).
- **The plan.** About half the lots mirrored along X; the place's colour and dressing level pinned in the plan's options
  part (`|c=<hex>;d=<n>`); at most one landmark.
- **The bake.** Lanterns on posts, stalls and benches on the plaza, a fire or a well, props at the facades, awnings in
  the place's colour, dyed roofs and accents, a seeded wall material — and the markers (`lamp`, `bench`, `well`, `stall`,
  `fire`, `sign`, `chimney`, `child`) the server and the client read.
- **Names.** Coined from forty roots with an ending by landmark, form or tier (`GameServerSettlementNames.cs`).
- **Residents.** A bed with a `child` marker houses a child, on top of the residents.
- **Stations.** A kit station composed for the first time gets a purpose (trade, mining, research) and a colour, both
  pinned in its `StationKitRecord`; `StationKitComposer.PaintBand` dyes the band. A station that exists already keeps
  neither.

**What moves in an older world: nothing that is generated.** Its settlements, kits, names, residents and stations are
drawn as before; the pinned villager names of generations 25 and 26 are unchanged (the last plain resident of a town is
its night watch now — a job given after every draw).

**Tests.** `LivelyPlacesFoundationTests`, `LivelySettlementBakeTests`, `LivelyModuleContentTests`, `StationPurposeTests`,
`ChildVillagerTests`, `VillagePersonMemoryTests`.

## 62. Generation 47 — the sky-lights: the SPS guide towers (#3893, 2026-11-21)

**Why.** The Scout and Pioneer Service raised a guide tower on every prepared settlement world; none stands whole. The
ruins are the stage of VEGA's missions around the towers, so a save must hold at least one. The whole picture — template,
build, record, how to find one — is in [SPS_TOWERS.md](SPS_TOWERS.md).

**The gate.** `WorldDescription.SkyLightsGeneration` = 47 = `CurrentTerrainGeneration`. Only the guide towers hang on it:
the terrain, every other structure kind, the settlements and the stations of a generation-47 world are those of
generation 46. The save version rises to 18 in the same package for another reason (new blocks shift the block ids).

**What a new world generates differently.** One line of the structures boot stage, `StampSpsTowers`, right after the
guardian giants and before the buried ruins:

- **Where.** A body untouched at load that carries an inhabited settlement; with air; never void, gas, an asteroid, the
  finale body or a framework civilization's home; a type with a structure whitelist only when it names `sps_towers`. The
  host's `ServerConfig.PlaceSpsTowers` and the world option `WorldDescription.SpsTowers` (CLI `--sps-towers`) switch it.
- **How often.** `sps_tower` in `data/structure_types.json`: chance 0.18 × the structures frequency × the world option
  (about every fifth to sixth inhabited world), one per body at most — **and the first eligible body a save stamps carries
  one whatever the roll says** (`WorldMetadata.SpsTowerGuaranteeSpent`).
- **The seat.** The guaranteed search with the footprint registry: 60 blocks from a settlement's footprint, 24 from the
  pads, clear of the landmark, the wrecks and the giants, the landmark's site and grade — and only where the tower's top
  stays 8 rows below the atmosphere line. `PlanetType.AtmosphereHeight` is an absolute world row (100–280, most worlds
  190–240) that terrain may rise above, so the check is the seat's, per spot; the tallest ruin stands 95 rows above its
  seat, the lowest 40, and a ruin that fits nowhere under a low sky gives way to a lower one.
- **Stored** like a giant wreck: a placement record (`sps_tower`), one structure overlay (`sps_tower:<index>`), a protected
  footprint — plus a `SpsTowerRecord` in `WorldMetadata.SpsTowers` with the cells of the relay console, the emergency
  lamps and the guard post's capsule tank.

**What moves in an older world: nothing.** A world below generation 47 never asks; a body of a generation-47 world that
was visited before the feature records a skip. Because the tower is stamped before the buried ruins, the vaults, the cubes
and the chests, those keep clear of its footprint on a new world, exactly as they keep clear of a landmark.

**Tests.** `SpsTowerTemplateTests`, `SpsTowerStampTests`.

## 63. Generation 48 — colour harmony, grouped flora, the promised red and blue suns (2026-11-22)

**Why.** A world rolled its sky, cloud deck, valley mist, water tint and plant hues as five independent picks, so the
colours of a world met by chance, and many worlds looked alike. Plants stood evenly spread instead of in groups with
clearings. And the dealt star blocks (#3123/#3124) made every fourth sun bluish and every fourth orange to red, but
promised neither a real red nor a real blue sun. All three came with the game look ([LOOK.md](LOOK.md) §2).

**The gate.** `WorldDescription.ColourHarmonyGeneration`, `GroupedFloraGeneration` and `RareStarsGeneration` are all
48 = `CurrentTerrainGeneration`. The save version stays 18 (no block changes).

**What a new world generates differently.**

- **Colours** (`Shared/World/WorldHarmony.cs`, `WorldPalettes.cs`): the sky is the anchor. Tree crowns take one hue per
  world in a fixed relation to the sky's (neighbour, a third of the circle, or the opposite); every other species takes
  a hue from the world's scheme (`Triad`, `Monochrome`, `Rainbow`); the world's mood (`WorldMood`: balanced, vivid,
  pastel, earthy, gloomy) sets the saturation and brightness bands — gloomy also dims and greys the sky, darkens the
  cloud deck and turns the mist almost grey. The planet kind comes from the type's data (`MistProfiles.FamilyOf`: cold,
  hot/volcanic, toxic, exotic, lush, dry, general) and brings its own sky anchors and chances for moods and schemes. A
  type may pin its mood (`PlanetType.ColourMood`, `colourMood` in `data/planets.json`; `arena_nigra` is `gloomy`).
  Tinted clouds sit beside the sky's hue (`AtmosphereTints.Harmonised`, the old keep-apart rule applied after), tinted
  mist on the other side, clean water follows the sky inside a sea-green-to-indigo arc so it is never mistaken for poison
  water. Authored skies with their clouds, fixed mists, fixed palettes, fixed and rainbow water, poison water, wood,
  white clouds and white mist stay as authored; void types (ship cabins, station decks) get no harmony. Wired through
  `AtmosphereTints.SkyRgb` / `CloudRgb`, `MistProfiles.For`, `FluidTints.ForWorld`, `FloraTints.For` / `ForWorld`,
  `PlantGlowLight.PackedFor`; the server's `GameServerWeather.cs` (mist) and `GameServerBio.cs` (cloned plants) and the
  client's planet map, flight view and landing cover read the same functions with the world's generation.
  `JoinAccepted.LocationId` and `WorldReset.LocationId` (appended, an older server leaves them empty) tell the client
  the id the plant colours are keyed on.
- **Grouped flora** (`WorldGenerator.FloraGroupsGen48.cs`; `WorldGenerator.Flora.cs` split out `PickSurfaceSpecies`,
  `RawFloraDensity`, `FloraDensityCap`; the three surface callers in `WorldGenerator.ChunkFill.cs` — ground, island
  tops, band tops — call `GroupedSurfaceFlora`). Fields of a few blocks hold at most one group; its chance follows a
  clearing pattern (rare in a clearing, likely in dense growth); a group is a frayed disc of a few blocks' radius with
  a raised density, a ring around it takes what the cap cuts off inside, the free ground gets less, so the amount of
  plants per world stays about the same. Most columns of a group grow the group's species (from the pool of their own
  ground, with the same theme weights). The beach and cold factors apply on top as before. A hash of the seed and the
  wrapped column, no trigonometry, no allocation per column. Later passes (leaf litter, fruit, driftwood, scrap,
  boulders) fill only empty cells, so single cells of those move too. The grass tufts on landing-pad islands
  (`WorldGenerator.cs`) are not grouped. Very densely planted types (flower fields) change little: their groups sit at
  the cap.
- **Suns** (`Shared/World/StarColors.cs`, the generation-aware `ForSystem` overload, `PromisedSuns`, `RareShare`): one red and one
  blue sun among the systems the galaxy starts with, never the start system; a small chance of a further red or blue
  sun in every other system except the start system; ordinary suns from white to orange otherwise. Details in
  [MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md).

**What moves in an older world: nothing.** Below generation 48 every colour, every plant and every star is computed by
the old code paths bit for bit (the harmony functions return the old colour when the generation is older; the flora
groups are not called).

**Tests.** `WorldHarmonyTests`, `FloraGroupsTests`, `StarColorsTests`, `HyperspaceChartServerTests`, and the adjusted
`SoaniriPaletteTests`, `FloraTests`, `MistProfileServerTests`, `SpsTowerTemplateTests`.

## 64. Generation 49 — dogs and cats on other worlds, Earth species as pets and pen animals (#3976, 2026-11-24)

**Why.** The animals of Earth (§7, #3973–#3975) lived on `sol_earth` only. A village elsewhere kept one of its own
world's peaceful animals as a pet and in its pens — never a dog or a cat, never a cow giving milk. And a dog or a cat
never turned up wild on another green world.

**The gate.** `WorldDescription.EarthSpeciesGeneration` = 49 = `CurrentTerrainGeneration`. Server-side and roster only:
no chunk changes, the save version stays.

**The data** (`data/creatures.json`, validated at load — `GameContent.ValidatePeopleAnimal`):

| Field | Meaning | Records |
| --- | --- | --- |
| `pet: true` | a person may keep it as a pet | dog, cat |
| `pen: "<item>"` | a pen may keep it and lays this item (a known item) | cow `milk`, sheep `wool`, chicken `egg` |
| `wildElsewhere: <0..1>` | the chance a habitable world that is not one of its homes hosts it wild | dog, cat: 0.15 |

A pet or pen species must be a peaceful (passive or skittish) land animal. All three are record-only: the roster and the
server decide with them where the record joins; the species never carries them.

**Strays** (`WorldGeneration/StrayAnimals.cs`). A world takes strays when it has air to breathe, plants and animals
(`PlanetType.HasLife`) and ground (no gas giant). A record joins when the world is not one of its homes, it finds ground of
its own there (an exclusive species needs a biome of its climate zones — the dog's and, since #4017, the cat's temperate and
savanna; before, the cat was at home anywhere, so a world of generation 49 without either zone that rolled a wild cat no
longer hosts one — the roster is derived, never stored, and the cat stays in the species table there as a kept pet) and
the world's own roll is below its chance: the roster seed salted with the planet type and
`stray:<key>`, so no generator of any other species is touched. The stray is appended after every rolled and authored
species and the Schuppenhund (`GenerateRoster`'s `strays` argument; the server's one roster formula, `RosterFor`, passes
`GameContent.StrayAnimalRecords`, so the live world and the ship's overview scan agree). It is built like every authored
species of the world (`CreatureGenerator.MakeAuthored`, the key-salted sub-seed) and keeps its coats, voices and name. It
is a wild land animal like any other, so the town zone (§7, #3453) keeps it out of the settlements. Measured over 60 seeds
of every habitable type: about 15 % of the worlds each (`EarthSpeciesElsewhereTests`).

**Kept animals** (`WorldGeneration/KeptAnimals.cs`, server `GameServerKeptAnimals.cs`). On a world of generation 49 with air
to breathe every kept record is kept; on a home world of a record (Earth) that record whatever the generation; never in a
void. The species is the roster's own instance when the roster holds it (Earth, a world with wild dogs), else the record
built for this world (`MakeAuthored`, the same species a stray there would be). The server registers such a species in the
world's species table (`SpeciesById`, the movement profiles), not in the roster: every creature message carries its traits
to the client, but it never spawns wild and does not call from afar (the distant-fauna roster is the roster — a village dog
barks beside its person, not in the wilderness).

- **The mix** (`KeptAnimals.PoolFor`, a stable hash of the person's or the pen's own key and the world seed, no draw from any
  shared generator): on a home world every pet is a kept pet and every pen animal a kept pen animal — Earth's households
  keep dogs and cats, its pens cows, sheep and chickens. Elsewhere half of the households and half of the pens take a kept
  species and half the world's own candidates; a world without a candidate of its own takes the kept species every time.
  Without kept species the pick is exactly the old one.
- **Size.** A kept pet comes at its own size (a dog is no puppy) and a kept pen animal too; every other pet keeps × 0.6
  (household) or × 0.8 (tamer), every other pen animal × 0.8. `PetScaleFor` still caps every pet at what a house allows.
- **Products.** A pen of a kept species lays its record's item (`KeptAnimals.PenProductOf`); every other pen keeps the shape
  rule (`PenProductOf`: winged or two-legged → egg, size ≥ 1.1 → milk, else wool).

**What moves in an older world: nothing.** Below generation 49 (away from a home world) `StrayAnimals.AppendTo` returns at
its first line and `KeptAnimals.For` returns `KeptAnimals.None`, whose pools hand back the world's own candidates unchanged.

**Tests.** `EarthSpeciesElsewhereTests` (records, validation, older rosters unchanged, the strays' share and place, the kept
species, Earth, the mix) and `EarthSpeciesElsewhereServerTests` (a pet dog or cat on the wire, no Earth pet on a
generation-48 world, a pen of cows, sheep or chickens and its product, no stray in a town).

## 65. Generation 50 — the school club animals (#4122–#4127, epic #4128, 2026-12-01)

**Why.** Two school club drawing sheets: Jafar's *Fünfbeinpferd* (a peaceful five-legged horse, "only on green planets like
Earth") and Ben's sheet with the *Hai-Schwein* (a pig with two shark fins), the *Kuh-Alien* (a spotted cow with antennae),
*das glitzernde Pferd* (a horse among yellow stars) and *das verrückte Huhn* (a colourful chicken). Marcel's decisions:
fixed species like the Schuppenhund (§50) — a fixed name in every language, a fixed body, random colours per world, placed
on a fitting world by chance — and the shark pig bites.

**The gate.** `WorldDescription.SchoolClubAnimalsGeneration` = 50 = `CurrentTerrainGeneration`. Server-side and roster only:
no chunk changes, the save version stays.

**Data, not code paths.** Five records in `data/creatures.json`, on the generation-49 stray path (§64) instead of one
generator per animal as the Schuppenhund had:

| Record | Body | Where (`floraThemes`, exclusive) | `wildElsewhere` | Special |
| --- | --- | --- | --- | --- |
| `fuenfbeinpferd` | `Horse`, 5 legs | temperate | 0.5 | peaceful grazer herd, drops plant fibre |
| `glitzerpferd` | `Horse`, 4 legs, `glows`, `sparkles` | temperate, floral | 0.15 | `giftsWhenCalm` with `giftItem: crystal` |
| `hai_schwein` | Standard, `snoutStyle: Pig`, `dorsalFins: 2` | swamp, tropical, temperate (Amphibian) | 0.4 | territorial, `guardRange` 4, bites 6 per 1.5 s |
| `kuh_alien` | Standard (the cow), `antennae: 2`, a spot coat | temperate, savanna, floral | 0.4 | `pen: milk` |
| `verruecktes_huhn` | Standard (the chicken) | temperate, savanna, tropical | 0.4 | `locoStyle: Crazy`, `pen: egg` |

Every record has `fixedName` (the name as the children wrote it), `minGeneration` 50 and `worldLooks`.

**What changed in the stray and pen rules** (each gated, so a generation-49 world keeps its roster, pets and pens):
- `StrayAnimals.Hosts` takes the world's generation and honours the record's `minGeneration` (it ignored it before — a new
  record would have joined every generation-49 world).
- A type with a designed roster (`creatureAbundance: "authored"` — Earth, the flower world) takes no stray of a record with
  `minGeneration` 50 or later (`StrayAnimals.HasDesignedRoster`): no five-legged horse among Earth's cows. The dog and the
  cat keep their generation-49 rule there.
- `KeptAnimals.KeptOn` honours `minGeneration` too, and never keeps a generation-50 record on a designed-roster type: the
  Kuh-Alien and the Verrücktes Huhn reach the pens of generation-50 worlds with air, never Earth's.

**World looks** (`AuthoredSpeciesMapping.ApplyWorldLooks`). A `worldLooks` record's body, belly and coat-pattern colours come
from its sub-seed salted `"world-looks"` (its own `System.Random`, no other roll moves): the rolled species' colour pick
(`CreatureGenerator.PickColor`), the belly the body lightened by 45 %, a pattern colour pushed apart from the body when the
two would not read; on a type with a fauna palette (#3448) the palette's coat. The coats keep their patterns, weights and
hides — the form is the record's, the colours the world's.

**New species traits** (defaults on every older species; on the wire as additive `NetCreature` fields, no protocol bump):
`SnoutStyle` (`None`/`Pig`), `DorsalFins` (0–2), `Antennae` (0–4), `Sparkles`; server-only `GuardRange` and `GiftItem`. The
`Horse` body plan is appended to `CreatureBodyPlan` (profile: a box torso). The client draws them in
`CreatureBuilder.Horse.cs`, `CreatureBuilder.SchoolClub.cs` and `CreatureSparkles.cs` (`CREATURE_RIG.md`).

**Behaviour** (`GameServerSchoolClubAnimals.cs`):
- *Guards its spot* (`GuardRange`): a player of the world closer than the range provokes an awake, wild individual for
  `GuardGrudgeSeconds` (6 s); the provoked path chases and bites in chunks with the record's bite, and it lets go once the
  player has walked off. Planet enemies off, a calmed, frozen or tamed animal: no provoke, no bite.
- *Its own gift* (`GiftItem`): the flowerling's calm-gift rule hands over the record's item, at most once every five
  minutes per animal (`ItemGiftCooldownSeconds`; the flowerling's berries keep 45 s), and the player reads
  `srv.creature.sparkle_gift`.
- *The chunk bite on the wire* (`NetCreature.BitesInChunks`): the client lunges exactly on the server's bite for any species
  that bites in chunks (`CreatureReach.LungesOnHit(plan, flag)`), not only for the Schuppenhund's and the Soundrak's plans —
  the Hai-Schwein bites on the standard body.
- *The crazy gait* (`LocomotionStyle.Crazy`, shared `LocomotionController`): short roam segments, each a circle either way,
  a sprint at the burst speed or a hard zigzag (`CrazyMoveOf`, a pure function of the actor's seed and segment counter); the
  walker turns its vertical beat into a flapping hop now and then (`GameServerCreatureFlight`).
- *The scan*: `ui.scan.body.five_legs`, `.sparkles`, `.guards_spot`, `.antennae`, `.crazy`.

**Voices.** The records name recorded calls (`AnimalCalls`): the new `animal_horse_neigh`, `animal_horse_snort`,
`animal_sparkle_chime`, `animal_pig_grunt`, `animal_pig_squeal` (`tools/audio/earth_animal_calls.py`, two takes each), the
cow's moo for the Kuh-Alien and the chicken's cluck and crow for the Verrücktes Huhn.

**Tests.** `SchoolClubAnimalsTests` (the records, nothing before generation 50, generation 50 changes only the roster's
tail, each animal's share of the worlds it finds ground on, no designed-roster world hosts or pens them, the pens from 50
only, world looks, the traits, the crazy gait) and `SchoolClubAnimalsServerTests` (the guarded spot bites close up, not
from afar and never with planet enemies off; the scan; the wire; the crystal gift).

## 66. Generation 51 — the city services: bigger settlements, a spaceport and a supermarket (#4189–#4201, 2026-12-03)

**Why.** A rolled settlement was small — a city came to about sixteen buildings in the middle of its box, three of them
houses — and a city offered nothing a town did not. Marcel's decisions: bigger settlements in new worlds only; a
spaceport with six landing fields and a supermarket with three to five machines in every city and in no smaller tier.

**The gate.** `WorldDescription.CityServicesGeneration` = 51 = `CurrentTerrainGeneration`. Server-side stamps only: no
chunk of any generation changes, and a settlement that already stands replays its pinned plan. The save version goes to
24 for a different reason — the five machine blocks shift the numeric block ids.

**What is drawn.** The third planned kits `<tier>_grown_3` / `<tier>_grid_3` (`minTerrainGeneration` 51): box sides of
48 / 72 / 96 / 128 for hamlet / village / town / city (the `_2` kits: `maxTerrainGeneration` 50), more lots and the
houses' draw weight raised — medians of 5 / 10 / 18 / 36 buildings over 300 seeds per kit. The resident caps are
unchanged. About one draw in twenty still takes an outgrown kit (`KitsFromBeforeShare`), so a new world holds the odd
old-style city without the two services.

**The city's two services.** A city kit names a spaceport module and three supermarket variants. They are not weighted
draws: the planner takes exactly one of each service function. The spaceport — an apron of 59 × 40 — is seated in a
corner of the box right after the road skeleton, with a lane along its two inner sides and a gate lane to the network;
its six `landing_field` markers become public landing fields on the server.

Everything else — the planner's step, the fields on the server, the supermarket and the five machines — is in
[CITY_SERVICES.md](CITY_SERVICES.md).

**Tests.** `CityServicesPlanTests`, `CityLandingFieldTests`, `CityServicesWorldTests`.

## 67. Generation 52 — the city buildings: town hall, clock tower, pharmacy, tuning garage, the Blocks Restaurant (#4207–#4223, 2026-12-04)

**Why.** Children's sketches — a town hall with a mayor, a clock tower, a pharmacy, a restaurant in the shape of a bag
of fries — and Marcel's tuning garage. Marcel's decisions: only in cities and Earth's metropolises, every building a
random draw, new worlds only.

**The gate.** `WorldDescription.CityBuildingsGeneration` = 52 = `CurrentTerrainGeneration`. Server-side stamps only: no
chunk of any generation changes, and a settlement that already stands replays its pinned plan. The save version goes to
25 for a different reason — two new machine blocks (`tuning_console`, `order_kiosk`) shift the numeric block ids.

**What is drawn.** The fourth city kits `city_grown_4` / `city_grid_4` (`minTerrainGeneration` 52; the third city kits:
`maxTerrainGeneration` 51): the third kits with four more entries — `town_hall`, `clock_tower`, `pharmacy`, `garage` —
each `min` 0, `max` 1, at a weight that puts each into about six cities out of ten. The planner keeps at most one of
each and removes a picked garage when no spaceport was seated. Hamlets, villages and towns draw their third kits as
before; the rare draw of an outgrown kit now also reaches the third city kits.

**The landmark.** `blocks_restaurant` (`minTerrainGeneration` 52) joins the rolled landmarks beside `blocks_king`. The
generation gate runs before the weighted pick, so an older world picks among exactly the candidates it always had.

**Earth's metropolises.** A metropolis of a generation-52 world composes from the kit `city_earth_2` — `city_earth_1`
plus three districts as random draws (civic square, pharmacy, tuning garage); an older world keeps `city_earth_1`, also
for a city it stamps only now (`GameServer.EarthCityKitFor`).

Everything else — the modules, the keepers, the running clock, the garage's trade, the restaurant — is in
[CITY_BUILDINGS.md](CITY_BUILDINGS.md).

**Tests.** `CityBuildingsPlanTests` (with the generation-51 plan fingerprints), `CityBuildingsModuleTests`,
`CityPostsTests`, `BlocksRestaurantLandmarkTests`, `EarthCityBuildingsTests`.

## 68. Generation 53 — the hives and gems (#4267–#4276, 2026-12-05)

**Why.** Bees, honey and two gems: a hive to find where flowers and trees grow, the honey inside it, and quartz and
lapis lazuli to dig for — new content that ties into the existing loops (mining, crafting, the market).

**The gate.** `WorldDescription.HivesAndGemsGeneration` = 53 = `CurrentTerrainGeneration`. A world of an older generation
keeps every block it had: the hive row's gate is closed below 53 and the veins are skipped by `OreVein.GrowsAt`. The
save version goes to 27 for a different reason — the seven new blocks shift the numeric block ids.

**What is drawn — the wild hives (#4272).** One prop row, `wild-hive`, appended at the END of the set-dressing table
(`WorldGenerator.WildHivesGen53.cs`), so every older row keeps every column it ever won. The roll is the table's
stateless per-column hash (chance 0.0008); the site rules only ever turn a rolled column down:

- **Gate** (`PropWildHives`): generation 53, solid ground (no void, no floating islands), not a cratered type, and a
  living world (`PlanetType.HasLife`: air, plant life, animals — which also rules out every airless body). An airless
  moon of a living type (the generator's cratered world mode) carries none either.
- **Lush enough:** the column's shape hash keeps a share `min(1, floraDensity / 0.10)` of the rolled columns, so a sparse
  world (rocky, 0.03) keeps about 30 % of them.
- **Living ground:** the column's own memoised profile (the block the column pass actually laid, after every paint)
  must be grass, alien grass, dirt or mud, dry (no water over it, no beach, no oil seep), at the height the prop pass
  stands on (a daylight hall's floor is skipped) and below the tree line.
- **Trees or flowers:** trees stand near (the forest mask above the woods' fringe value 0.52, in a biome that grows
  trees, on a world with trees) — or the world's active surface flora holds a flowering species (`FloraTag.Floral`).
- **The stamp:** one `beehive_full` on the ground. The cell is air, or it holds ONE small wild plant of the surface
  flora pass, which the hive takes the place of — otherwise a flower world, whose ground is mostly covered, would carry
  the fewest hives. A small wild plant (`IsWildSmallPlant`) is a catalog species that grows on the surface and is not a
  water plant, not hanging, not a crop, not authored (the Fifi plant's berries), not a tree fruit, not a rainbow cluster
  plant and not one of the solid cube forms (cactus, crystal, caps). Every such plant is exactly one cell: the flora pass
  writes one cell per column, and a `FloraHeight.Tall` plant is only a taller billboard in that cell — there is no
  two-cell plant to cut in half. Trunks, crowns, giant flora, the Fifi plants, crops, props, structures, settlements and
  landmarks are not catalog species of that kind, so they keep their cell and the column stays without a hive. Writing
  over the plant leaves nothing behind: no generation-time index refers to a generated flora cell (the server's flora
  regrow is runtime state, started only when a player breaks a plant), so a hive in a plant's cell is just a block.

Measured on three seeds (7, 11, 23), 144 chunk columns each, per chunk of dry living ground (the ground the site rules
accept):

| Type | Hives | Per chunk column | Per chunk of dry living ground | One hive per |
|---|---|---|---|---|
| meadowlands | 27 (11 / 8 / 8) | 0.062 | 0.172 | 5.8 |
| flower fields | 31 (12 / 11 / 8) | 0.072 | 0.176 | 5.7 |
| jungle | 20 (4 / 4 / 12) | 0.046 | 0.178 | 5.6 |
| varied | 2 (0 / 0 / 2) | 0.005 | 0.048 | 20.9 |

The lush types land at about one hive per six chunks of living ground, the flower planet with the meadows. The varied
world has little dry living ground (6–20 chunks' worth in 144 chunk columns — rock, sand, snow and water make up the
rest), so its two hives are a small sample. None on generation 52, generation 40, asteroids, airless moons, cratered
moons and the crystal world.

**What is drawn — the quartz and lapis veins (#4274).** No code: `data/planets.json` appends `quartz_ore` (rarity 0.04,
from depth 6) and `lapis_ore` (rarity 0.02, from depth 22) at the END of thirty types' ore lists with
`"minTerrainGeneration": 53` (the generation-31 lead precedent, §48). Both ores are tool tier 1 and drop their gem
directly. Being tier 1 keeps them out of the rare-tier picks that the toxic outcrops (`OutcropOre`) and the band tops
make without asking the generation. The planet scan, the scanner, VEGA's hints, the auto drill, the NPC miner and the map
colour follow the vein list by themselves. The lodges' rock faces (`GameServer.Tier1OresOf` and the structure source
`LodgeSource.Tier1Ores`) list a vein only when it grows at the world's generation, so a lodge that an older world stamps
on a body visited only now shows no gem, and its profession weights keep the ore count they had. The crater floors
(`CraterFloorMetals`) and `HistoricalBlockSets` stay as they are.

Measured on one generation-53 rocky world (twelve chunk columns, depth 1–96 under the surface): quartz 0.86 % and lapis
0.15 % of the solid cells; all ores together 10.2 %.

**The village beekeeper (#4273).** Settlement plan revision 3 (`SettlementPlan.ApiaryRevision`) is the revision of
terrain generation 53; an older world keeps planning and baking its settlements with the revision it had. On a world
where bees live — breathable air, plant life (the planet's `floraDensity` above 0 and the world's flora not switched
off) and **good honey** (`HoneyInsects.For(...).Toxic` is false: a village does not sell what makes its customers ill) —
about every second village, town and city gets an apiary (`SettlementPlanner.WantsApiary`: `ApiaryChance` 0.5 from a
hash of the plan's seed, never the planner's stream, so no other draw of the plan moves; never a hamlet). The plan
carries it as `;a=1` in its options part. `SettlementPlanBaker.Apiary` then sets two or three `beehive_full` in a row
on yard ground beside a field and a `beekeeper` marker next to them; a place without a fitting spot goes without.
Stations, suburbs and the editor preview never ask. The hives are blocks of the settlement's layout like its houses and
protected the same way. Details in [LIVELY_PLACES.md](LIVELY_PLACES.md) §2.4 and [NPC_ROUTINES.md](NPC_ROUTINES.md) §11.

**The Dignarkdinner (#4275).** Ben from the school club's blue crystal being is one authored record in
`data/creatures.json` (`minGeneration` 53, `wildElsewhere` 0.3, zones crystal, alpine, tundra and desert): on a world of
generation 53 or later it joins the roster of about three worlds in ten that have such a zone (`StrayAnimals.Hosts`).
It never strays onto a world with a designed roster, and — the first hostile stray — never onto a peaceful world
(`StrayAnimals.HuntsOnAPeacefulWorld`). The server keeps at most `CrystalBipedRules.MaxWildAtOnce` (2) wild ones alive
at a time. Body, numbers and rig in [CREATURE_RIG.md](CREATURE_RIG.md).

**Tests.** `WildHivesTests` (the row is last; the gate; the measured density on four lush types and three seeds, every
hive on living ground; the same chunks with and without the hive stamp — the `WildHivesOffForTest` seam — differ only in
hives, each standing where the plain world has air or a one-cell small wild plant with nothing standing on it, never a
trunk, crown or prop; none on generation 52, older worlds, asteroids, airless and cratered bodies; deterministic), `GemVeinsTests`
(gated at the end of their lists and never rare tier; both gems inside their depth bands on a generation-53 rocky
world; neither, and no survey entry, on generation 52; the gate moves nothing — a generation-52 world generates block
for block the same chunks with the shipped content and with a copy from which every generation-53 vein was removed; the
lodge source and a server's lodge ores on generation 52 and 53), `LandscapeLandmarksTests` (the prop row order),
`BeekeeperTests` (the revision per generation, the chance, no hamlet, the baked row and marker, no bees without air or
with poisonous honey) and `DignarkdinnerTests` / `DignarkdinnerServerTests` (the record, where it strays, never on a
peaceful world, the cap of two).

## 69. Generation 54 — the cosy rooms (#4341, 2026-12-11)

**Why.** The rooms of generated houses, taverns, halls and stations held a bed, a table and chair, crates, a plant and a
torch on the floor — the same few pieces since the furnisher was written. The new furniture (the cushion, the four lamps,
the bitmap forms armchair, sofa ends, stool, shelf, bookcase and planter box) makes a room look lived in, and a new
world should show it without the player building it first.

**The gate.** `WorldDescription.CosyRoomsGeneration` = 54. The furnisher has a **level**
(`RoomFurnisher.Palette.Level`): `RoomFurnisher.LevelFor(generation)` gives `ClassicLevel` (1) below 54 and `CosyLevel`
(2) from 54; `PaletteFor(style, content, level, colour)` builds the palette, and level 1 is exactly the palette of
before. Every caller that furnishes a room asks the world's generation:

- `SettlementGenerator.Generate` (its `terrainGeneration`) and `SettlementGenerator.FromTemplate` (the new
  `TemplateStamp.TerrainGeneration`, which the server's structure source fills from the world);
- planned settlements through the plan: **plan revision 4** (`SettlementPlan.CosyRevision`, `RevisionFor` 54+ → 4) bakes
  cosy rooms, revision 3 and older bake level 1 — the revision is pinned in the plan text, so an older world's plans
  keep their rooms. A city's suburbs take the city's level (`CityGrowth.Suburbs`' `furnishingLevel`);
- `CityGenerator.Generate` (its `terrainGeneration`);
- `StationKitComposer.Compose` / `ComposeExplained` / `Replay` (their `terrainGeneration`): a kit station is stamped
  again every session, so the server passes the save's generation each time, never the current one.

A ruin is always level 1. The ancient ruins and the city source entry pass no generation and stay level 1; so does the
clean-up of stale kit furniture, which only runs for old records. The save version does not move for this — no block
was added by it.

**What is placed.** A level-2 room is first furnished by the unchanged level-1 walk — the same pieces on the same cells
from the same draws of the caller's random stream, so everything the caller draws afterwards is unchanged — and that
result is then dressed (`RoomFurnisher.Cosy.cs`, `RoomFurnisher.CosyRoom.cs`, `RoomFurnisher.CosyExtras.cs`):

| Room (role) | Level 2 |
|---|---|
| House, Upper, Cabin | the floor light becomes a **table lamp** on the room's table (a **floor lamp** on its cell where the room has no table), one cushioned **armchair** with its back to a wall, a dyed **carpet** (a rug sheet, up to 3 × 3) in the middle |
| Tavern, Lounge (canteen, bar) | the floor light becomes a **floor lamp**, a cushioned **sofa** along a wall (left end, benches, right end; two to four cells), up to two **stools** at the counter facing it |
| Hall, Market, Board (office) | the floor light becomes a **floor lamp**, a **bookcase** and a **planter box** at a wall |
| Storage | up to two wall **shelves** on free wall cells, on top of the crates — every level-1 crate stays where it stands |
| Medbay, Workshop | unchanged |

The rules: a lamp only **replaces** the room's light, so a room has as many lights as at level 1 — none where the
ceiling lights it (`CeilingLit`: cities and kit stations), and an alien room keeps its crystal-lit glow (the alien
palette has no lamps). Carpet and cushions take the settlement's colour (`ModuleMaterials.AccentTint`, a station's
purpose colour), else a warm tone of the style (`RoomFurnisher.WarmToneOf`). Shelves, bookcase, planter and stools are
planks in a village, mahogany in a town, the table material elsewhere. Every piece stands upright with an explicit yaw
(its back — the form's local +Z — to the wall, the cell in front of it free); the reserved cells (the resident's spot,
the door lanes, the ladder corner) stay free; the extras never fill more than half the floor (the carpet does not
count). Decoration never changes a world system: every crate (and the loot in it) stands exactly where level 1 puts it.
The extras draw from a random stream of their own, seeded from the level-1 result's positions and forms (never
block ids). No generated piece is a crafting station, a screen, a fridge or an item frame; generated lamps are stamped
lit and outside the Crystal Net, like every lamp stamped into a room.

**Ways, walls and fixtures.** A level-2 piece that blocks the way (armchair, bookcase, planter, shelf, a whole sofa run,
a stool) is only placed when `MayBlock` (`RoomFurnisher.CosyWays.cs`) allows it:

- *The floor stays in one piece.* A flood fill over the room's walkable cells (nothing solid at foot height — a rug, a
  torch and a floor lamp are walked over or through) runs before and after the piece: any two cells that were connected
  must still be connected, so door lanes, reserved cells and the far end of a narrow room stay reachable.
- *A level-1 piece people use* (bed, crate, chair, terminal, workbench, forge) keeps at least one free cell beside it.
- *A kept cell stays as level 1 left it* (`keepAsIs`): the column the resident's fallback spot is put on when the module
  has no marker for its role (`residentSpot` in `StampModule`, the template's centre in `FromTemplate`) takes no piece,
  no carpet and no table lamp, so the marker sits on the floor as at generation 53.

What stands beside a room is classified (`RoomFurnisher.CosySurroundings.cs`, `BesideFrom`): a **wall** is a solid plain
cube of category building, terrain or ore; a **fixture** is anything a player or a resident uses or walks on (machines,
doors, flora, usable and trading blocks, ladders, stairs and ramp or bed forms); everything else — a slab, a counter
form, a lamp — is neither. A piece backs only onto a real wall, and the cells in front of a fixture (at floor height and
one above) take no blocking piece, so nothing stands in front of an authored chest, device, ladder or bar. Authored
modules, whole templates and kit stations pass their surroundings; the procedural `StampBuilding` rooms pass none (their
shell is real walls, and door row and ladder are reserved already). Level 1 reads none of this.

**Cost.** A few more formed cells per room — the same on every graphics tier and in the browser; nothing new is drawn
per frame.

**Tests.** `RoomFurnisherGoldenTests` pins level 1 for every role, room shape and style, and the settlements, planned
settlements, cities, templates and kit stations of a generation-53 world — all taken before the change and never to be
re-pinned. `CosyRoomsGenerationTests`: the gate constants; level 2 is deterministic and draws the caller's stream exactly
as level 1; reserved cells free and the light count unchanged; every level-1 piece kept but the light, and every crate on
exactly its level-1 cell; every piece a real block with a valid upright form and no new crafting station; backs to the wall; the sofa's
armrests at its outer ends and every back on the wall side, checked on the voxels the game draws (the bitmap turned
by a restatement of the client mesher's `BlockShapeGeometry.Yaw`, whose source the test pins); stools facing the counter; homes, halls and store rooms dressed as above; the colour; a
generation-54 settlement, plan (revision 4), template, city and kit station cosy (the station replays as composed) and
none of a generation-53 world or a ruin; and, on a server (slow tier), a fresh world's villages stamped with their cosy
pieces, the lamps lit and none of them a device of the Crystal Net, and the residents seated — some on the new
armchairs, sofa ends and stools. `CosyRoomsGenerationTests.Ways*.cs`: no cosy piece cuts a way through a room (every
palette, role, room and seed, plus narrow rooms); a generation-54 settlement, plan, template, city and kit station
keeps every way that is open in its generation-53 twin and has the same marker cells; every backed piece of every
settlement template leans on a real wall and none stands beside an authored fixture; the resident's fallback spot sits
where it sits at generation 53.

## 70. Generation 55 — the training room (#4376, 2026-12-13)

**What.** Some inhabited space stations have a training room with harmless white-and-red Guardians
([GUARDIAN_VARIANTS.md](GUARDIAN_VARIANTS.md) §5). Nothing on a planet changes: terrain, settlements and rooms of a
generation-55 world are those of generation 54.

**The gate.** `WorldDescription.TrainingRoomGeneration` = 55 = `CurrentTerrainGeneration`. It lives in the data alone: the
twelve kits `station_<tier>_<purpose>_2` (`tools/gen_station_training_room.py`) carry `minTerrainGeneration` 55, so the kit
draw of an older world never sees them and composes what it always did. A station that was composed already replays its
pinned rooms. The twins weigh half of the first kits: about every third station of medium size and up has the room.

**No save or protocol bump.** No block was added; the robots are runtime state.

**Tests.** `TrainingGuardianTests` (the twins carry the gate and the room; the robots themselves), `StationPurposeKitTests`
(the kits per tier and purpose, the rooms' rules).

## 71. Nothing roots over a cave mouth (#4402, every generation, 2026-12-15)

**What.** A worm tunnel (wave 3, #708) may open a column's surface cell — a cave mouth cut into a hillside. The surface
flora (`PlantColumnFlora`) and the root passes — ordinary trees, giant mushrooms, the generation-1 giant flora, the giant
trees, the Fifi plants and the set-dressing props (the wild hive among them, a stone circle's pillars, a geyser vent) —
placed their plant on the column's surface height, which knows nothing of the carve. So reeds, glowcaps, ferns and a giant fern's trunk stood one cell over the
mouth, in the air (a player report on a generation-25 world; a fern patch on a generation-55 world).

**How.** `TunnelOpensGround` (`WorldGenerator.TunnelMouths.cs`) answers from the column profile alone whether the tunnel
carver opens a ground cell — the decision `FillColumnCells` makes: the claims the fill makes ahead of the carver (gas,
world floor, cavern, sub-surface fluid, geode, oil) keep the cell, `TunnelSpanAt` decides (the span test with the
generation-24 seal, now shared by the fill and the probe, so the two cannot drift apart), and a span's dripstone keeps the
cell. The answer does not depend on the chunk, so a tree rooted in the neighbouring chunk is judged the same from either
side, and the streaming's tall-flora top runs the same giant-tree site test as the stamp. A cheap necessary condition
comes first (the column's raw worm spans or an underground river's passage must reach the cell), so the stamps' margin
scans read no extra column profiles away from a mouth. The probe's per-planet constants (sea level, lava table, world
floor) belong to the world mode: `InvalidateColumnCaches` drops them with the column memos, so a chunk-pool worker that
switches to another body of the same planet type never judges a mouth with the old body's context.

Only what roots on the carved cell itself asks. A multi-cell prop rooted on solid ground beside the mouth is §72 (#4415);
a tree's canopy may still reach over a mouth.

**No gate.** Every generation (decided in #4402): a plant over air was never intended, and only the plants and props at a
cave mouth change — none of the pinned chunk goldens moved. On an existing world the floating plants are gone once the
chunk is generated again; a stored player edit there stays as it is.

**Tests.** `TunnelMouthFloraTests`: both reported sites regenerated from their seeds — no standing plant and no trunk over
air, a cave mouth is in the box, and the probe and the fill agree on every dry column's ground cell; on the generator alone,
the same agreement around the first cave mouths of generation 0, 3, 24 and current worlds. `WorldGenColumnCacheTests`:
a world-mode change drops the probes.

## 72. Props rest on their ground (#4415, every generation, 2026-12-15)

**What.** Set-dressing props (`StampSetDressing`, #1644) left single cells hanging in the air on uneven ground,
for four reasons:

- The older shapes placed their side cells at the root column's height: the boulder, the coral outcrop, the meteorite,
  the cairn, the termite mound, the bone pile, the rib cage's spine, the buried pillar, the crashed probe, the mining rig,
  the arch rubble, and the data caches of the monolith, the wall fragment, the rune stone and the scrap heap. Over a lower
  neighbour on a slope, or a neighbour whose ground cell a tunnel carved (§71), the cell hung.
- The chunk early-out (#1527) skipped a prop in every chunk below its root's ground. A shape that seats a cell on its own
  column's ground (the wreck hull, the girder, the scrap heap, the PC heap, the fallen log, …) reaches lower on a slope,
  so the low cell in the chunk under the root was never written, and the cell stacked on it in the chunk above hung. The
  same prop looked different depending on where a chunk boundary ran.
- The PC heap's keyboards lay at fixed heights (root + 3 and root + 2), even on a one-tall stack or a lower one.
- A seated cell over a cave mouth hung over the carve.

**How.** `PropStamp.Foot(x, z)` asks whether a cell at the prop's foot rests on its column's own ground: the ground there
is not lower than the root's, and no tunnel opened the cell under it. `PropStamp.SetFoot` places a side cell only then (the
root's own column always); cells stacked on a side cell (the crashed probe's cache, the mining rig's pipe stub, the rib
cage's arch top over its two ribs) follow it. `PropOverCaveMouth` keeps every prop cell out of a column whose ground cell a
tunnel opened. The early-out runs a prop in the chunks up to `MaxStampRise` under its root's ground too. The PC heap's
keyboards lie on top of their own stacks. All of it is chunk-independent, so a prop on a chunk edge is cut the same from
either side. By design, the rib cage's arch top and the dead tree's stub branch still hold a cell from the side.

**No gate.** Every generation (decided in #4415, like §71): on an existing world the props change once a chunk is generated
again — the hanging cells are gone, a seated prop's missing low cells at a chunk edge appear, a keyboard moves onto its
stack. A stored player edit stays as it is. Eight chunk goldens (generations 1–40) and the `edits` of seven structure
placement goldens were re-pinned for it; the structure records, features, stations and loot did not move.

**Tests.** `PropFootingTests`: the generator reports every cell its props write (`PropCellWrittenForTest`), and on ten
sample worlds (generations 0, 25 and 55) each one rests on a block — the rib cage's arch top and the dead tree's branch
excepted. Without the fix it fails on eight of them.

## 73. Generation 56 — the wreck signs and the DISTRU power plants (#4444–#4446, 2026-12-18)

**The gate.** `WorldDescription.WreckSignsGeneration` = 56 = `CurrentTerrainGeneration`. Three things hang on it, and
none of them touches terrain: a generation-56 world's ground, settlements and stations are those of generation 55.

### 73.1 Failing lamps and alien slime in the ship wrecks (#4444, #4445)

A wreck of a generation-56 world shows that it has lain there a long time (`WreckSigns`, WorldGeneration):

- **Failing lamps (#4444).** About every sixth lamp the ruin kills (`WreckSigns.FailingLampShare` = 1/6) becomes its
  failing twin instead of its `_off` twin: `light_white_flicker`, `light_red_flicker`, `light_green_flicker`,
  `strip_light_warm_flicker`, `strip_light_cyan_flicker` (`Shared/Definitions/FailingLamps.cs`). A failing lamp is a dead
  lamp in every respect (category `building`, the `_off` twin's hardness and tool, the lit lamp's item as its drop, no
  Crystal Net device) but for a constant dim block light — `lightColor` a third of the lit lamp's, the fixtures' full
  reach so the natural-emitter switch leaves it on — and a glow of its own (`emission` 0.35 / 0.3). The stutter is the
  client's alone: the mesher marks the lamp's faces with tint mode 8 and `FailingLamp.hlsl` blinks the glow now and then
  (at most three brightness changes a second, steady with "Reduce flashes" or the flicker switch off). The light field
  itself never flickers. The ruin draws it as a ruin option (`RuinOptions.FailingLampShare`) on its own noise lane (0x40),
  read only when the share is above 0, so every other draw of the pass is unchanged. It applies to the giant wrecks on a
  planet (`GiantShipGenerator.BuildPlanet`, the giant openings) and in space (`BuildSpace`), and to the small layout
  wrecks (`WreckGenerator.GenerateFromLayout`, planet and space). The ship decay of a giant space wreck treats a failing
  lamp like a dead one: one its emergency light reaches burns again, fully lit (a red lamp, a warm strip) — never failing.
- **Alien slime (#4445).** After the ruin pass and after the markers settled, `WreckSigns.LaySlime` lays patches of
  `alien_slime` on the floors of a giant wreck: every alien ship (the squid), about every second human one
  (`HumanSlimeChance`, its own roll from the wreck's seed); a human one aims for 28–48 cells, an alien one for 110–160
  (`HumanSlimeMin`/`AlienSlimeMin` + spread), in patches of 3–8 cells grown over the floor. A patch cell is air with air
  above it, inside the hull (a block higher up in its column), above the ground row, never a kept or cavity cell, on a
  plain solid floor cube (no door, hatch, ladder, stair, bed, container, console or lamp) with a block beside it at the same
  height (a wall or a corner), and never within a cell of a marker (chests, sounds, entrances, the doorways as authored and
  as settled, in space the boarding arrival) — from one row below to two rows above it. Slime lies as a 1/16 `Sheet`
  (the rug's form), so it never closes a walkway, and works in space as on a planet. It has its own seed
  (`slime:giant:<setting>:<key>` mixed with the instance seed), so it never shares a pattern with the ruin.

**What stays.** Both are gated by the caller on the world's terrain generation (`WreckSigns.Applies`): the server's giant
wreck builds (`GameServerGiantWrecks`, `GameServerGiantDerelictBuilds` — whose build cache key gains `|signs`), its small
wrecks (`GameServerWrecks.Layout`, `GameServerSpaceWrecks`) and the relic source (`RelicSources`). A world of generation 55
or older passes false and builds bit-identical wrecks: the existing goldens and the giant wreck pins
(`GiantShipGeneratorTests.Wrecks_MatchThePins`) are untouched. The ruin revision (3) and the ship decay revision (1) stay
too: a world's generation never changes, so a stored pin (`key|fingerprint|r3|d1|b<base hash>`) is always rebuilt with the
same signs it was built with, and its base hash matches. The escort cruiser's fresh wreck (#3902) gets no signs: it was shot
a moment ago. The box wrecks (generation < 38) are untouched.

**Save version 29.** The six new blocks shift the block ids (`WorldMetadata.CurrentSaveVersion` 28 → 29, its row in
`SaveCompatibilityTests`). Three slime make two polymer at the workshop (`polymer_slime`); the slime is a `gel` carrier in
the bio lab.

**Tests.** `WreckSignsTests`: an older world's wrecks carry no failing lamp and no slime; with the signs a cell differs from
the old wreck only where a dead lamp fails instead or slime lies on air (markers and entrance unchanged); the failing share
sits around a sixth in the giant and the small wrecks; an emergency lamp is never a failing one; slime on about every second
human wreck and every alien one, more on the alien; never on a forbidden floor or beside a marker; deterministic, with the
generation-56 goldens pinned; the blocks' drops, light and recipe.

### 73.2 The DISTRU power plants on Toxica-Maxima (#4446)

Nobody settled Toxica-Maxima, but the DISTRU-Corporation runs two giant plants there that are meant to get the poison out
of the planet. They are authored landmarks (`tools/landmarks/distru_*.py`, shared pieces in `_distru.py`; existing blocks
only, DISTRU yellow `#f2c81e` as the trim) and the planet type's **fixed landmarks** (`toxica_maxima.fixedLandmarks`,
[LANDMARKS.md](LANDMARKS.md) §4 and §7):

- `distru_reactor_plant` (record 0): a fenced yard; the reactor hall with a four-wide sliding gate under the company sign,
  the DISTRU counter beside the gate, the reactor vessel, a stair to the balcony and the glazed control room; from its back
  door the pipe bridge to a platform between two cooling towers you can walk into, a ladder shaft back down; four tanks on
  a pipe, a striped chimney. Five crew and the counter's keeper.
- `distru_filter_plant` (record 1): a sign gantry, the control building (a ladder shaft to its fenced roof), three settling
  basins (dark green, lighter green, clear), five scrubber towers with intake funnels, a pipe on posts along their feet and
  a thick pipe from each bending into the ground. Four crew.

**The gate.** Both templates carry `minTerrainGeneration` 56 and name only `toxica_maxima` in `planetTypes`. The server
takes a type's fixed list through `FixedLandmarksHere` (`GameServerLandmarkGate.cs`), which drops every fixed template
younger than the world's pipeline generation. A Toxica-Maxima of generation 55 or older therefore has no fixed list and
rolls its one landmark exactly as before — the two plants are also removed from its candidate pool by
`RemoveYoungerLandmarks` before the weighted pick — so its records, landmark, factories and terrain stay bit-identical
(the terrain golden `toxica_maxima-gen15` is untouched; the server stamps are pinned by `DistruPlantsTests`). A
generation-56 Toxica-Maxima never rolls a landmark: it carries the two plants, each on its own seat, kept clear of the
factories (stamped before them) and of each other by the footprint registry. Intact (`ruin: never`) and protected.

**The crews.** The plants' `npc` markers carry `look=distru_worker;job=distru_worker;name=npc.role.distru_worker`; the
landmark resident code (`GameServerLandmarkResidents.DressLandmarkResident`) now applies `name`, `look` and `job` to an
`npc` marker's resident as to a `vendor`'s, without touching the random stream. The look rides in the existing
`NetNpc.Look` (no wire change): the client builds the figure all in DISTRU yellow and puts on the boxes of
`Client.Core/DistruWorkerLook` — hood, glass eye strip, black mask with cheek tubes, a hose into the black backpack, black
boots (`PlayerAvatar.DistruWorker.cs`; no light, no render texture, nothing per frame). The job matches the
`distru_worker` dialog of `data/dialogs.json` (what DISTRU does, the storm, the suit, where the counter is, the boots). The
reactor hall's `vendor` marker (`theme=distru`) keeps the counter of `data/market.json`: carbon (the filter and wash
material), polymer, lubricant, medpacks, air tanks, suit liners and now and then a decontaminator, every lot `exclusive` —
and the counter's own blueprint list
(`MarketCounter.BlueprintKeys`, new): `distru_suit` and `atom_blaster`, one on offer every day in turn from a start fixed by
the place ([ECONOMY.md](ECONOMY.md)). The counter buys nothing: tainted ore has no market value, and giving it one would
move the other traders' everyday sought goods.

**Not here.** The plant halls have no breathable air of their own — factory air (`InFactoryAir`) is a rule of the factory
halls, and a landmark has no air system; the suit's own supply works as everywhere on the planet.

**Tests.** `DistruPlantsTests`: the templates (gate, fixed list and order, intact and protected, names in English and German,
cell budgets, doors, crews and the counter's keeper), the counter and the crew's talk as data, a generation-55
Toxica-Maxima against a world booted from content without the plants (the same records, landmark and factories, no plant,
no crew), and a generation-56 Toxica-Maxima per seed (both plants under records 0 and 1 on different seats, no footprint
collision with the factories or each other, the residents' look, job and nameplate, the counter's theme, the blueprints in
turn). `DistruWorkerLookTests` (client): the look id, colours and boxes and the Unity wiring.

## 74. Generation 57 — the police station (#4480, 2026-12-19)

**Why.** Marcel's decision: settlers who still believe in the SPS and want to found it again keep a police station in
some cities. They wear the old Guardian armour with blue lights and carry one Guardian weapon. A police station stands
in about half of the cities, never in a village; new worlds only.

**The gate.** `WorldDescription.PoliceStationGeneration` = 57 = `CurrentTerrainGeneration`. Server-side stamps only: no
chunk of any generation changes, and a settlement that already stands replays its pinned plan. No new block, so the
save version stays where it was.

**What is drawn.** The fifth city kits `city_grown_5` / `city_grid_5` (`minTerrainGeneration` 57; the fourth city kits:
`maxTerrainGeneration` 56): the fourth kits with two more entries — `city_police_1` and `city_police_1_alien`, function
`police`, each `min` 0, `max` 1, weight 2. The planner keeps at most one (`police` is a city building, so
`OneOfEachCityBuilding` covers it). Hamlets, villages and towns draw their third kits as before; the rare draw of an
outgrown kit now also reaches the fourth city kits.

**Earth's metropolises.** A metropolis of a generation-57 world composes from the kit `city_earth_3` — `city_earth_2`
plus the police district `earth_police_1` as a random draw; generation 52..56 keeps `city_earth_2`, older worlds
`city_earth_1` (`GameServer.EarthCityKitFor`). The district draws read a lane keyed by the kit, so a generation-57
Earth draws its districts afresh — the cities of older worlds are untouched.

The module, the officer and the counter are in [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §10.

**Tests.** `PoliceStationTests`, `CityBuildingsPlanTests` (the fifth kits beside the fourth), `EarthCityBuildingsTests`
(the kit by generation, a generation-57 Earth), `CityPostsTests`, `CosyRoomsGenerationTests` (the generation pin).

## 75. Generation 58 — the Guardian line and the old SPS garage (#4504, #4505, 2026-12-20)

**Why.** Justus' reports of 2026-12-20: the Guardians run a long dark train of their own between two far-apart stations
(#4505–#4507), and old SPS garages hold the plan for a Guardian speeder (#4504). Both are new world features, so they
appear in new worlds only.

**The gate.** `WorldDescription.GuardianRailGeneration` = 58;
`WorldDescription.SpsGarageGeneration` is the same number. Server-side stamps only: no chunk of any generation changes,
and no new block, so the save version stays where it was.

**The Guardian line.** About every second new world with air (never a void, gas or city world) decides once whether it
gets a Guardian line: its own lane `guardianrail:<location>`, chance 0.5, structure type `guardian_rail`
(`data/structure_types.json`). Two 80 × 13 × 9 Guardian stations (tier `guardian_station`, POI `guardian_station`):
station A on the rings 160 / 220 / 300 around the pad × 6 bearings, station B 260–520 blocks further (4 tries), both at
least 120 blocks from the pad and clear of the other lines' halls; the route between them must be clear too. The line is
pinned as intercity index 90 (station template `heading=N;guardian`) with a wide corridor (±2.5 across, 6.1 up) for the
five-wide wagons and their roof turrets. It replays from its record; a world that rolled none or found no room records
a skip. Older worlds never grow one. The Guardian train itself is not saved — the server makes it when it is missing.
Details: [GUARDIAN_TRAIN.md](GUARDIAN_TRAIN.md).

**The old SPS garage.** A rolled landmark `sps_garage` (`minTerrainGeneration` 58, weight 4 — four times an ordinary
landmark, so about one planet with air in ten has one; every other landmark gets a little rarer there). Its back-room
chest always holds the Guardian speeder plan. Details: [LANDMARKS.md](LANDMARKS.md), [VEHICLE_WORKSHOP.md](VEHICLE_WORKSHOP.md).

**Tests.** `GuardianTrainTests` (a generation-58 world rolls a line with two stations; an older one never does),
`SpsGarageLandmarkTests`, `CosyRoomsGenerationTests` (the generation pin), `CurrentGenerationPlacementGoldenTests`.

## 76. Generation 59 — the landscape character (#4548: #4549–#4558, 2026-12-23)

**Why.** Every world of a type used to be composed the same way: about four biome regions per lap, the largest biome at
50–67 %, the relief and the large landforms spread evenly. Measured over 112 worlds, no world was mostly one plain and
none was half mountains. The character changes the **composition**, never the ingredients: no new blocks, landforms or
biomes, and nothing about events, animals or density.

**The gate.** `WorldDescription.LandscapeCharacterGeneration` = 59. Every chunk of every older
generation stays bit-identical (compared over 76 types × 5 generations × 2 seeds while it was built, and pinned by the
goldens). No new block: the save version stays where it was.

**The roll** (`LandscapeCharacter.For`, #4549) is a pure function of world seed, body, type and generation, so the server,
the client's generators and the star map agree without generating anything:

| Level | Share | Compositions (`LandscapeKind`, data key) |
|---|---|---|
| Calm | 30 % | `wide_plain` · `lone_mountains` · `gentle_country` |
| Average | 50 % | `colourful_mix` (the classic layout) · `broad_regions` · `scattered_patches` |
| Exciting | 20 % | `two_halves` · `great_mountains` · `torn_country` |

- The **start planet always rolls an average one**. It is therefore part of the ground: `WorldGenerator.SetStartBody` is a
  galaxy-global setting like the terrain generation, every per-world cache key carries it (`WorldVariant`), and the client
  gets it with the join (`JoinAccepted.TerrainStartBody`) and the world info (`FarTerrainWorldInfo.StartBody`, #4550). In
  Unity, `GameBootstrap.Terrain` (`TerrainSettings`) hands all of these settings to the map and globe bakes.
- **A type keeps its identity** (#4555). `landscapes` in `data/planets.json` lists the compositions a type may roll — a
  highland names no plain, a salt flat no high mountains — and `landscapeReliefMin` / `landscapeReliefMax` limit the relief.
  A type without an exciting composition rolls lone mountains there, or an average world. No list = no character: the gas
  giant, the sky and rainbow-sea worlds, corrupted worlds (all with islands overhead or afloat), the authored worlds and the
  solar system. Airless moons keep their craters.
- **Frozen.** The shares, the order of the kinds and a type's list decide the ground of existing worlds. Changing any of
  them needs a new terrain generation.

**The layout** (`WorldGenerator.LandscapeGen59.cs`, `LandscapeLayout` on the wonder profile) resolves the roll into numbers:

- **Biome shares** (#4551). Dominating compositions give one biome 70–90 %, the others roll uneven shares, none below 4 %.
  The mix of region field and altitude is measured in the calibration (step 9) and cut at the quantiles of the shares, so a
  rolled 80 % is 80 % on the ground, within a few percent. Only a biome with the type's own surface block may cover more than 60 %. Large regions
  use a longer wavelength (up to 1900 blocks) **and** less altitude in the mix; with the classic 40 % every hill cuts them up.
- **Calm and wild land** (#4552). The relief is `calm + (wild − calm) · weight`. The weight comes from the position alone:
  the top share of a broad field, one warped ellipse (the lone range), or a wave once around the globe (the two halves) —
  all torus-periodic, without trigonometry, so every platform computes the same bits. Wild land mixes the world's own relief with
  the mountain or canyon shape at an amplitude of 18–30, so even a plain's range is a range.
- **Large landforms** (#4553). `LandformChance` scales the per-cell chance of table mountains, massifs, rifts, inselbergs,
  impact basins, glacial troughs and arches (0–0.6 calm, 0.7–1.4 average, 1.2–2.2 exciting). **Every query of a family must
  use it** — a hanging valley, a rock gate or a mountain hall rides its landform's cell. Volcanoes and calderas keep theirs.
- **Rivers.** Two halves and great mountains spring 50–60 % of the usual rivers: all of them would cross the plain.

**Measured** (median, 128 worlds of 8 types): the largest connected plain is 50 % of a wide plain against 2 % of a colourful
mix; rugged or steep ground is 3 % of a wide plain, 8 % with a lone range, 17 % of a colourful mix, 26 % of two halves,
about 50 % of great mountains and torn country; a biome border comes every 900 blocks in broad regions instead of every 300.
**Cost:** a column costs the same as before. Setting a world up takes 3–6 ms for the layout; on two halves and great mountains
the longer rivers bring the whole set-up to about 1.1–1.8 s on a desktop (single-threaded), where generation-58 worlds take
0.4–2.2 s.

**Shown before landing** (#4556). `NetBody.Landscape` carries the kind; the map's detail pane and the landing map name it, the
overview card shows it as its terrain row (`landscape.<key>.name`, all 14 languages). 0 = none: older worlds show nothing new.

**Tests.** `LandscapeCharacterTests` (the split, the start planet, the lists, the shares on the ground, calm against wild,
seams, landform frequency, the caches), `LandscapeServerTests` (the running server, the overview card),
`LandscapePreviewTests` (planet map and far view against the server's ground), `WorldGenerationGoldenTests` (three
generation-59 groups), `CosyRoomsGenerationTests` (the generation pin).

## 77. Generation 60 — the restaurant (#4592, 2026-12-23)

**Why.** New dishes and drinks (#4589, #4590) get a place that serves them: a restaurant with a waiter (#4593). It stands in
about half of the cities, never in a town, a village or a hamlet; new worlds only.

**The gate.** `WorldDescription.RestaurantGeneration` = 60. Server-side stamps only: no chunk of
any generation changes, and a settlement that already stands replays its pinned plan.

**What is drawn.** The sixth city kits `city_grown_6` / `city_grid_6` (`minTerrainGeneration` 60, since §78
`maxTerrainGeneration` 60; the fifth city kits: `maxTerrainGeneration` 59): the fifth kits with two more entries — `city_restaurant_1` and `city_restaurant_1_alien`,
function `restaurant`, each `min` 0, `max` 1, weight 2. The planner keeps at most one (`OneOfEachCityBuilding`). Hamlets,
villages and towns draw their third kits as before; the rare draw of an outgrown kit now also reaches the fifth city kits.

**Earth's metropolises.** A metropolis of a generation-60 world composes from the kit `city_earth_4` — `city_earth_3` plus
the restaurant district `earth_restaurant_1` as a random draw; generation 57..59 keeps `city_earth_3`
(`GameServer.EarthCityKitFor`).

The module, the waiter and the counter are in [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §11.

**Tests.** `RestaurantTests`, `RestaurantGenerationPinTests` (generation 59 bit for bit as before), `CityBuildingsPlanTests`,
`EarthCityBuildingsTests`, `CityPostsTests`, `CosyRoomsGenerationTests` (the generation pin).

## 78. Generation 61 — the implant shop (#4619, 2026-12-24)

**Why.** The tier I cyber parts get a place that sells them and puts them in: a small shop with a cyborg trader. It stands in
about half of the cities, never in a town, a village or a hamlet; new worlds only.

**The gate.** `WorldDescription.ImplantShopGeneration` = 61. Server-side stamps only: no chunk of
any generation changes, and a settlement that already stands replays its pinned plan. No new block, so no save-version change.

**What is drawn.** The seventh city kits `city_grown_7` / `city_grid_7` (`minTerrainGeneration` 61; the sixth city kits:
`maxTerrainGeneration` 60): the sixth kits with two more entries — `city_implant_shop_1` and `city_implant_shop_1_alien`,
function `implant_shop`, each `min` 0, `max` 1, weight 2. The planner keeps at most one (`OneOfEachCityBuilding`). Hamlets,
villages and towns draw their third kits as before; the rare draw of an outgrown kit now also reaches the sixth city kits.

**Earth's metropolises.** A metropolis of a generation-61 world composes from the kit `city_earth_5` — `city_earth_4` plus
the implant shop's district `earth_implant_shop_1` as a random draw; generation 60 keeps `city_earth_4`
(`GameServer.EarthCityKitFor`).

The module, the trader and the counter are in [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §12.

**Tests.** `ImplantShopTests`, `ImplantShopGenerationPinTests` (generation 60 bit for bit as before), `CityBuildingsPlanTests`,
`EarthCityBuildingsTests`, `CityPostsTests`, `CosyRoomsGenerationTests` (the generation pin).

## 79. Generation 62 — the growth forms: crystal groups, ball plants, thick tufts, corals and vines (2026-12-25)

**Why.** Every plant of the ground was a small thing in one cell, so the foreground of a world stayed empty. Six new wild plants
are whole bundles, up to 1.7 blocks long: the **crystal group** (`flora_prismcluster`), the **ball plant** (`flora_orbcluster`) and
the **thick grass tuft** (`flora_bigtuft`) are the hearts of the plant groups; the **finger coral** (`flora_fingercoral`), the
**ledge vine** (`flora_ledgevine`) and the **blossom vine** (`flora_blossomvine`) have places of their own (below). New worlds only.

**The gate.** `WorldDescription.GrowthFormsGeneration` = 62 = `CurrentTerrainGeneration`. Below it no bundle stands anywhere, on no
planet of the save, and every chunk is bit for bit what it was. Six new blocks shift the block ids → **save version 31**.

**One block = one bundle.** No multi-cell plant, no shape code, no colour of its own on the voxel. `GrowthForms`
(`src/BlocksBeyondTheStars.Shared/World/GrowthForms.cs`) holds what server, world generation and client must agree on: which blocks
they are, how tall the bundle in a cell is — one of four steps from the cell's canonical position (crystal group 0.95–1.45, ball plant
0.6–1.1, tuft 0.7–1.1, coral 0.5–1.1 blocks) —, which of them hang (`Hangs`: the height is then the length drawn downward from the top
of the cell; ledge vine always 1.0, so that cells below each other join, blossom vine 0.9–1.7), that the crystal group and the coral are
minerals, and how long each takes to come back. The client builds one mesh per step; nothing is sent.

**The species.** Six `FloraCatalog` rows with `Growth: true`, appended before the crops. The flag keeps them out of the ordinary
scatter and out of the surface coverage rule (`FloraGenerator`): only their own pass plants them. They have a coined name per world like
every wild plant; they roll toxic like the others, but the crystal group and the coral never do. In the roster of a world whose
type the table does not name, or of an older world, they are not active.

**Where they stand — `WorldGenerator.GrowthGen62.cs`, called after the singing meadows and before the rune shrines.**

1. *The heart of a group.* The groups lie in the cells of generation 48 (§63), gathered in stands (§80). A cell that holds a group gets a
   heart with the chance `hearts`; its form is rolled from the shares of the planet type.
2. *The place.* The heart may leave the middle of its group by 3 or 6 blocks (`search`) for the place it likes best (`places`): bare
   rock, the foot of a wall of two blocks, a shore, the edge of lava, the foot of a tree, open ground.
3. *The bundles.* They fill the cells round that place from the middle outwards (at most two blocks away), some thick tufts at the rim.
   A bundle needs dry ground its catalog row names, at most one block higher or lower than the heart. Rune shrines, reserved sites,
   geysers, blowholes, tar, sand seas and cave mouths are kept clear; the landing pads clear their ground after the pass.
4. *The payment.* A hectare must give about as much as before, so the small plants of the group make room: `GrowthRules.Settle` plants a
   bundle only when the group's small plants can pay for its fibre, and then takes away those that bring fibre, berries and crystals
   closest to even. `smallPlantsKept` of them always stay, and so does a plant that gives something of its own (the bellflower's blue
   blossom, the gas bloom's gland, on a world without crystal groups also a plant that gives a crystal). A crystal group asks for no payment (it stands where nothing grows); on its
   worlds the other hearts give up a crystal plant, and `crystalColumns` says how many of the loose crystal columns stay standing.
   Vines hang where no small plant stands either, so every heart of their worlds gives up some more fibre and berries for them
   (`vineFibre`, `vineBerries`: the average per heart). The coral's salt is new and is paid by nobody.

A heart is a pure function of the seed and the group cell (`BuildGrowthHeart`), worked out once and remembered; every chunk it reaches
writes its own part. The chunk only answers whether a cell is free: air, or one of the pass's own list of small wild plants (not
`IsWildSmallPlant`, which belongs to the wild hives). Two hearts in one column: the higher rank has it, in every chunk.

**The three with places of their own.** They are drawn apart from the hearts' shares, each from the seed and the world position alone:

- *Finger coral* (`WorldGenerator.CoralGen62.cs`): the heart of a group becomes a coral group for its share when it finds the edge of the
  sea or of lava within `search` — no river bank — and never stands higher than the column that leans on the water. A group whose middle
  lies on open sea floor under at least two blocks of water is a **reef** with the chance `seabed`: two to four corals, written into the
  water; nothing makes room, because no small plant stands there.
- *Ledge vine* (`WorldGenerator.LedgeVineGen62.cs`): the world is laid out in **stretches of 22 columns** in both directions, wrapped
  round the world and never in line with the chunks. A stretch's hash says whether it has a curtain, how wide it is (`min`–`max`) and
  where it begins; its last column stays free, so no two curtains join. A column of a curtain asks its neighbour's `ColumnProfile`: ground three blocks and more above its own (and above the
  water), or a band of rock (an island, a crown). The strand hangs from the top of that wall, one to four cells, and ends at least one
  block above the ground. A band that is thinner than three blocks and an overhang that closes on the wall leave one cell. A cave mouth
  in the wall ends the strand, and strands of two walls that would meet in one column are not both hung. Shrines, reserved sites and landing pads are left out. No block is read that another chunk owns, so a
  curtain across a chunk's edge goes on behind it.
- *Blossom vine* (`WorldGenerator.BlossomVineGen62.cs`): the technique of the tree fruit — a second recorder keeps the tree's whole
  cell sequence, and only air under a leaf that was really written gets a strand, three blocks and more above the ground. Blossom,
  willow, jungle and umbrella trees only; the crown itself stays bit for bit as it was. Giant trees, the trees on bands and those
  the player grows bear none. Only leaves high enough over the ground are picked from, and in a thick wood twice as many, because
  neighbouring crowns take most of the places. The strands are hung after every other pass that grows something, so they keep no leaf of a later tree
  away.

**The table — `data/growth.json`** (`GrowthTable`, checked by `GameContent.Validate`). `forms`: bundles per heart, rim, search, places.
`worlds`: the shares per planet type — of the hearts for the first three (together at most 1), of their own places for the others,
and `seabed`. A type that is not named grows none — airless and void worlds, asteroids, the Sol system, ice
worlds, the crystal worlds (a later step) and the worlds with a look of their own. **Frozen once released:** a change moves the plants
of every generation-62 world, so later tuning needs a new generation.

**A world made without plants** (the option `FloraDensity` off, `WorldGenerator.PlantsOn`). The vines and the corals stay away, and ball
plants and tufts find no small plant to pay for them. The crystal groups stay: they stand for the loose crystals the pass has taken.
No lone great tree is an eye-catcher there (§80); the far view hears of it by `FarTerrainWorldInfo.NoPlants` and draws no trees.

**The rules around them.** One hit of the bare hand takes a bundle; the same block grows back — the plants after 30 s, the blossom vine
after two minutes, the crystal group and the coral after ten (`GrowthForms.RegrowSeconds`), whatever the weather, and a copy bred in the
lab as slowly. A coral also grows back into the water that ran into its cell. When the ground is dug away a wild plant vanishes as ever,
a crystal group drops its crystal. The scanner calls the crystal group inert, the ore scanner shows it, and wilderness gatherers leave
the two minerals alone. None burns, and none lights its surroundings (their soft glow at night is the client's, LOOK.md); the
blossom vine is a flower for the hives.

**What holds a vine — `GameServerGrowthRoots.cs`.** `FloraCatalog.Clings` marks a plant that roots in the block **beside** it. Any solid
block on one of its four sides holds it, by the rule of a wall torch (`PropShapes.HoldsLight`), so a vine never holds another and
cutting one cell drops no other. The prop-support hook asks the four neighbours of a lost block; a cut cell whose last hold goes does
not come back. The blossom vine roots in the block above it, like the other hanging plants.

**Planted by the player.** An item per form with `placesBlock` and a hand recipe that costs about what picking the plant gives
(`crystal_seed`, `orb_seed`, `tuft_seed`, `ledgevine_cutting`, `coral_fragment`, `blossomvine_cutting`). The crystal seed grew the small
`flora_crystal` before; planted ones stay. The forms may stand on any solid block as decoration (`FloraMayStand`); they grow back only
where their catalog row lets them, a pot and a hydro tray included, and VEGA says so once (`vega.hint.plant_stays_picked`). A bred copy
always stands on soil, whatever its parent held on to.

**Cost.** All six together, generation 61 against 62 on eight planet types (desktop, Release): 0–0.15 ms more per surface chunk where
neighbouring chunks share their hearts and columns, 0–1.2 ms more for a lone one.

**Tests.** `GrowthFormsTests` (heights, blocks, table, rules of a heart), `GrowthWorldTests` (fibre, berries and crystal per hectare,
generation 61 against 62, on several worlds; 15–20 crystal groups a hectare of savanna; the same heart whichever chunk asks first; the
ground, the water and the trees stay what they were), `GrowthPlacesTests` (what holds a ledge vine, how wide a curtain is and that no
chunk's edge cuts it; corals at the sea, on its floor and beside lava; strands per tree), `GrowthServerTests` (picking, growing back,
digging, scanning, gatherers, bred copies), `GrowthGardenTests` (planting all six, decoration, refusals, what holds a vine).

## 80. Generation 62 — stands: things gather, open ground between, and eye-catchers (2026-12-25)

**Why.** Every plant, boulder, crystal and dead tree was rolled on its own, column by column. Each roll was right, and the sum was an
even scatter: no view, no thicket, nothing to walk to. Now one mask says where the land is full and where it is open. The terrain
itself (mountains, plains, rivers, seas, climate, forests) does not change, and neither does the amount of things: what a hectare
gives to pick stays about the same.

**The gate.** The same as §79, `WorldDescription.GrowthFormsGeneration` = 62; no number was raised for it. Every chunk of generation 61
and older stays bit for bit. No new block, nothing in the save, and on the wire one additive flag (`FarTerrainWorldInfo.NoPlants`, §79).

**The mask — `WorldGenerator.LandGroupsGen62.cs`.** `LandStandAt(seed, x, z)` is 0 on open ground and 1 in the thick of a stand: one
octave of the wrapped noise, cut symmetrically round its middle, so its mean is one half (`LandStandMean`) on every world. A stand is
about 27 blocks wide, and so is the open ground between two. Calm landscapes (§76) have larger stands, exciting ones smaller ones; the
share stays. `LandStandFactor(open)` turns it into a factor on a chance: `open` on open ground, more inside, 1 on average. **Everything
that gathers asks this one mask**, so plants, stones and crystals stand together.

**The small plants.** They keep the group cells of generation 48 (§63), with three differences:

- Whether a cell holds a group is a roll against the mask (`LandCellOpenChance` … `LandCellStandChance`): nearly always in a stand,
  hardly ever on open ground. The groups are larger (radius 2.4 to 4.8 blocks) and close up in the core of a stand.
- *Water.* A cell beside open water holds a group with at least `LandShoreChance`, whatever the mask says: a shore is green. The strip
  behind it, about 15 columns from the water, gets `LandBehindShoreShare` of its chance and so pays for the shore. Ice, lava, water
  more than three blocks up or down and marshes do not count. Only the rolls that water could decide look at the land, the ring that
  settles most of them first; the answer is remembered per cell.
- *A fourth zone.* Besides open ground, ring and inside there is the **gap**, the ground between the groups of one stand. The density of
  each zone is `LandZoneFactor`, balanced with the measured `LandZoneShare` so that the mean factor is 1; what the density cap cuts off
  in a full zone goes to the next one (`StandFloraDensity`). Whoever changes the mask or the size of the groups must measure the shares
  anew: the harvest hangs on them.

**Set dressing and giant plants — `WorldGenerator.PropGroupsGen62.cs`.** The natural rows of the prop table (boulder, ice boulder, lava
spatter, cairn, crystal shard, crystal cluster, dead tree, fallen log, termite mound, bone pile) and the giant flora carry a `PropStand`:

- Their chance is multiplied with `LandStandFactor(PropOpenShare)`: a quarter on open ground, up to 1.75 times in the thick.
- A rolled place **leans** on the best spot within four blocks: stones and bones lie at the foot of a wall or below a drop, crystals stand
  at a rock edge or on bare rock, trunks one step off a wall, a cairn on the highest spot around.
- In the thick a boulder becomes a group, one large stone with two or three small ones, and a crystal shard a few shards leaning
  together. Fewer rolled places pay for that (`StoneGroupShare`, `ShardGroupShare`): the number of stones stays, the large ones hold
  more blocks. Every column of a group is filled up from its own ground, so nothing hangs.
- **Trunks, logs, mounds and giant plants stand in company.** In the thick about one of three rolled places is kept (`TrunkGroupShare`,
  `GiantGroupShare`) and gets two or three of its kind round it, 3 to 7 blocks away, giant plants 5 to 7 (`CompanyOffset`). On open ground
  single ones stay. A companion is a plant or a trunk of its own: it asks for its own ground, leans on its own and takes its shape from its
  own column. It does not ask whether the first one found ground, so a chunk works out only those that can reach it, and the number per
  hectare stays. Two giant plants never stand within three blocks of each other on both axes (`GiantRoom`; the one with the lower hash
  falls away), so the arms of two cacti never touch. They leave an eye-catcher's foot free.
- *The number per world* (`PropWorldShare`). None of these rows lies on a sand sea; the land round it bears their share, so such a world
  has as many as before. The giant cacti alone still stand on it, hardly any other ground of that world is sand. And a prop now takes the
  cell of a small plant instead of vanishing behind it. On lush worlds that hid up to a fifth of them, so the chance is lower there. The
  rule ends at a plant chance of 0.55 (`PropPlantsMost`): on the flower fields (0.73) it took a sixth of the boulders and a quarter of
  the crystal, now they keep all their boulders and 88 % of the crystal (424 hectares).

*Measured*, generation 61 → 62. Clumping of one kind alone, its neighbours within 12 blocks over those of an even scatter on the same
ground; in brackets the number per hectare. 90 to 340 hectares a type; the scarce things still swing by a tenth to a fifth:

| Type | boulders | dead trees and logs | giant plants |
|---|---|---|---|
| savanna | 1.2 → 6.6 (9.6 → 9.4) | 1.2 → 5.0 (12.5 → 12.5) | 1.0 → 3.1 (7.1 → 7.4) |
| desert | 1.1 → 5.8 (11.4 → 10.8) | 1.0 → 3.1 (23.2 → 23.2) | 1.0 → 2.3 (10.2 → 10.7) |
| red desert | 1.0 → 5.4 (11.7 → 10.8) | 1.1 → 3.1 (23.3 → 23.6) | 1.0 → 2.3 (7.3 → 7.1) |
| boreal | 1.3 → 7.5 (8.3 → 7.8) | 1.2 → 5.9 (10.2 → 9.2) | 1.0 → 1.5 (7.1 → 6.6) |
| jungle | 1.1 → 7.8 (6.8 → 6.2) | 1.1 → 5.5 (9.5 → 9.1) | 1.0 → 1.6 (15.4 → 15.6) |
| crystal | 1.0 → 5.1 (11.7 → 10.9) | – | 1.0 → 1.9 (33.5 → 32.0) |

The giant ferns of a jungle's and a boreal world's mud stand so close anyway that a group hardly shows. A chunk column pays 0.02 to 0.05 ms
more for the companions, once for all the chunks above each other.

Finds and made things (monolith, stone circle, ruins, probe, rib cage, scrap) keep their even scatter: `PropStand.None`. A place is a
pure function of the seed and the position, worked out once per chunk column with everything that can reach into it, and remembered.

**Eye-catchers — `WorldGenerator.EyeCatchersGen62.cs`, `EyeCatcherShapes.cs`.** A grid of cells about 156 blocks wide holds at most one
each. How many of them do depends on the landscape: 95 % on a wide plain, 50 % among great mountains, which catch the eye themselves. Of
twelve places in the cell the one that is seen from farthest away is taken: raised over its surroundings, open, beside a stand. A place in a
hollow is never taken (`EyeHollow`), so in broken country more cells stay empty.

- **A lone great tree** — an ordinary giant tree with a place of its own (`LoneTreeAt`), so the trunk's site test and the streaming know
  it without a second rule. The far view draws it too (`LoneGreatTreesIn`).
- **A tor** — a weathered rock, rather on a hill, 5 to 9 blocks high, with a few loose stones at its foot.
- **A crystal group** 4 to 6 blocks high, only on worlds that had loose crystals up to generation 61 (`CrystalPropsFor`).

Dry and firm ground only: no water, tar, sand sea, geyser, blowhole or cave mouth, and nothing a tree or a Fifi plant would grow into; the
giant mushrooms and the giant plants keep away from it by themselves (`EyeCatcherClaims`). A rune shrine, a landing pad or a reserved site
on the chosen place **empties the cell**, so a settlement that reserves its ground later moves no eye-catcher elsewhere; the one exception
is a site whose grade opens or closes a hollow or a pond right under a place. There are none on authored, mapped and city worlds, on types with a structure
whitelist, on the scrap and the gaming planet, and in space.

**Cost.** All of generation 62 (§79 and this section) against 61, averaged over 31 planet types on one desktop thread, Release: 2.5 → 2.7 ms
per surface chunk in a field of neighbours, as streaming asks for them; the difference of a single type (−0.6 to +0.7 ms, once +1.9 that
two repeats did not show) is mostly the measurement's own swing. A lone chunk far from the last one costs more, 4.6 → 6.5 ms, because the
stands, props and eye-catchers that can reach into it are worked out for it alone. Not measured in the browser.

**Tests.** `LandGroupsTests` (mean and seams of the mask, the zones' shares, things gather and are as many as before, trunks alone and giant
plants alone stand in groups and no two giant plants in each other, the rolls of single rows, the places of the eye-catchers, pads and reserved sites, the same chunk whichever is asked first), `GrowthWorldTests` (what a
hectare gives; what may differ from generation 61), `PropFootingTests` (no cell of a prop hangs), `WorldGenerationGoldenTests`.

## 81. Generation 62 — the tree stands: groups, clearings, open shores, palms (2026-12-25)

`WorldGenerator.TreeStandsGen62.cs`. Up to generation 61 a wood's fringe — almost a third of the land — held a tree every five to seven
blocks, so nobody saw farther than a stone's throw on a savanna. From generation 62 on **the same number of trees gathers**. The great
woods, the crowns, the kinds and their mix, the tree line and the amount of wood stay; only the factor on a column's tree chance is new:

| Where (forest mask) | up to generation 61 | from generation 62 on |
|---|---|---|
| wood (> 0.62) | 9 | 9, and 0 in a **clearing** (about 7 % of a wood) |
| fringe (> 0.52) | 2 | 9 in a **stand** (about a quarter of the fringe), 0.04 between them |
| open land | 0.15 | 9 in a **small group** (one per cell of 46 blocks), 0.03 between them |
| shore of a pond | as the land behind it | 0.15 on the **open stretches** |

No column ever gets more than the 9 of a wood, so no place is denser than one was before.

- **Stands** use the noise that also gathers the plants and boulders of the land (`StandNoise`, the noise behind `LandStandAt`), with a
  threshold of their own (`TreeStandEdge`), so the plants' stands can be tuned without moving a tree. A second, broad noise
  (`TreeStandSpread`) lets some stands merge and leaves others without trees: that opens longer views than an even spread would.
- **Groups and clearings** lie on a jittered grid whose cells go round the world on both axes (`TreePatches`). A cell rolls four middles
  for its group and takes the one deepest in a stand, so the groups stand with the bushes and hardly any place is without a tree
  within 32 blocks. The edge of a patch wanders by up to 40 % of its radius; none is a disc.
- **A jungle stays closed.** A type with a tree density of 0.04 and more keeps its open land as it was, and its fringe keeps 0.3
  between the stands.
- **Open shores** (`OpenShoreAt`): the land within about 13 blocks of the pond mask, and the steep dry ground inside the mask that has a
  pond within about six blocks (`PondNear` looks for the water), where the coast mask lets the water lie open. That is 45–70 % of the
  banks; the trees on the rest frame the water. Rivers and the sea keep their trees.
- **Oases:** the ring of palms (#1647) asked for one palm in twelve columns, but only the columns that had already passed the desert's
  thin forest roll got that far, so most oases stood bare. From 62 on the ring is asked first, and its grass carries a palm whatever
  the desert is made of. Worlds of dead snags (the bone desert) and treeless ones keep their bare oases.

**The order in `StampTrees`.** The column's roll comes first, against the densest wood there is, before any mask is read; that drops
almost every column on every generation and changes no outcome. `TreeFactorAt` takes the factor the roll would need and leaves the shore
out when it could not change the answer. `GrowthTreeAt` (§79) asks the same function, so the plants there still know where a tree
stands. The blossom vines (§79) count a group as a wood: its crowns touch as they do there.

**For the far picture** — `TreeFactorFor(planet, x, z, woodsOnly)`: the factor of a column on every generation. With `woodsOnly` it
answers the measured mean of the wood, the fringe or the open land (`WoodMean`, `FringeMean`, `OpenMean`), for cells too large to show
a stand.

**Measured** (generation 61 against 62). The mean factor over the dry land of whole worlds moves by −2.5 to +1.1 % on 18 types with
ponds, the jungle included; single windows of 384 blocks differ by up to 10 %. A free view of 45 degrees over 64 blocks, on the real
ground: savanna 27 → 41 % of the places (67 % if there were no trees at all), meadowlands 51 → 66 % (82 %), river lowlands 13 → 49 %,
jungle 9 → 12 %. Places on growing ground without a tree in 32 blocks: savanna 1.9 %, meadowlands 1.8 %. The rule
costs no time that shows: against the old one on generation 62 a surface chunk differs by less than the noise of the machine
(about 0.1 ms among neighbouring chunks when it is idle).

**Frozen once released:** a change moves the trees of every generation-62 world. After a change to the noise, the ponds or the forest
mask of this generation, measure `TreeStandEdge` and the three means again.

**Tests.** `TreeStandsTests` (the old rule below 62, no column above a wood, the share of clearings, trees per hectare within 5 % and
the far means, both seams, a chunk is the same whoever asks first, free views on savanna and meadow and a closed jungle, open shores,
palms at the oases of a new world only).

## 82. Generation 63 — the town life (epic #4688, 2026-12-26)

`WorldDescription.TownLifeGeneration`. Two changes in the chunks and one in the settlements; every chunk of every older generation stays
bit-identical, and a settlement that stands keeps its plan.

### 82.1 Crater lakes end at their rim (#4672)

`WorldGenerator.RimLakesGen63.cs`. Four kinds of lake lie in the hollow of a landform: the caldera lake, the summit lake of a shield
volcano, the maar lake and the tarn of a glacial trough. Up to generation 62 such a lake took its **level** from the raw ground at
the landform's centre and its **outline** from a fixed share of the radius. On a slope, and at every caldera's foot, the water stood
like a wall over lower dry ground: 105 of 170 maar lakes and all caldera lakes of a two-seed sweep over every planet type, up to 81
blocks high.

**The rule.** A lake is a closed shape (`RimLakeShape`: a disc out to the crest, or the trough's rectangle).

- Its **level** is the lowest ground among *all* columns that touch the shape from outside, but never above the landform's own design
  level. A river beside or inside the shape counts with its water, a river mouth with its bed.
- Every column **inside** whose ground lies below the level is water up to it. So the neighbour of a water column is water of the
  same level or ground at least that high — no wall is possible, whatever the terrain does.
- A lake is **left out** when it is nowhere two blocks deep, when its rim reaches down to the sea, when an earlier kind already holds
  the hollow, or when a crater, a daylight hall or an underground river's mouth opens in it.

**Ownership.** The lake owns its columns: no pond, small body, sea fill, travertine, cenote or beach there; a river reach at or below
the level drowns in it, and an underground reach keeps its roof three blocks under the bed (`UndergroundRoofLimit`).

**Ground before the grades.** The rim is read from the valley stage, *without* the site grades. A town that grows therefore never
moves a lake; `GradedHeight` ends with `KeepRimLakeSealed`, which keeps a shore column at the water's level or above. The other way
round this makes a rule for the code: nothing under `BuildRimLake` may ask `SurfaceHeight`. A graded height asks for the lake, so that
would never end. `RimLakeBlocked` therefore looks at the volcanoes through `VolcanoConesFrom` (centre and crater radius), not through
`VolcanoCratersNear`, which reads the height of each crater's rim.

**Cost.** One lake is resolved once per world and process (`RimLakeBook`, a `WorldDataCache`), 0.6–2 ms each, whichever column asks
first; after that a column pays four hotspot lookups. Chunk generation stayed within the noise of the measurement.

**Who asks.** `TryGetRimLake` is the public question. From generation 63 on `IsSurfaceWater` counts these lakes, so settlements,
landmarks, pads and landing treat them as water (below 63 it never did, and an older world's plans must not move).
`GameServerSpace.DecidePad` puts a pad in the middle of a wide lake on an islet over the *lake's* level. The far terrain
(`FarTerrainSource.GroundSample`) draws the lake at its level on both detail levels, ice where it freezes. The planet map asks inside
its natural-only scope, where no river may be routed, and gets a lake from a sparse look at the natural rim (`BuildMapRimLake`):
right in place and size, possibly a few blocks off in level.

**The smaller waters.** Marshes, hot springs, playas, thaw and frost ponds and ponds too wide for one level
(`PondComponentCap`) used to stand level with each column's *own* ground, a step over a lower neighbour (up to 25 blocks at a spring
on a slope). At generation 63 they go down to the lowest of the four grounds beside them (`LowestGroundBeside`) and are left out on a
ledge. Rivers keep following their slope, with their falls.

**Oases.** An oasis is a dug pond, so it has one level: the lowest ground round its *whole* pond, found like a lake's rim
(`RimLakeKind.Oasis`) from the ground before the grades. A site grade keeps its shore too, and `IsSurfaceWater` counts it from
generation 63 on, so no town is planned into one.

Map worlds (Earth, Titan) carry no ring calderas, so no caldera lakes; their maars follow the same rule. Tests: `RimLakesTests`.

### 82.2 Every living world has oil (#4685)

`WorldGenerator.OilGuaranteeGen63.cs`. The pockets (section 33) are rolled per 600-block cell with a chance of one in four. A big
world always gets some, a small one may roll none: 128 of 6,278 living bodies in twelve sample galaxies, all of them
moons, had no oil at all. The planet scanner said "oil" by *type* anyway.

**The added pocket.** `WonderProfile.OilGuarantee` (generation 63, the living worlds with pockets). `BuildOilFind` walks the pockets
the cells rolled and looks at the natural ground over each, with 24 blocks in reserve for valleys and grades, and at the great
caverns, which are cut first. The first sealed one ends the search. When there is none, exactly **one** pocket is added:

- radius, half-height, depth and seep come from a hash of the world by the same rule as every pocket;
- its place is the first of 256 fixed tries on dry land, deep enough to be sealed, clear of great caverns, daylight halls and craters,
  and 400 blocks (on very small worlds a quarter of the latitude period) from the first landing pad's planned place;
- if no try fits, the best one is taken and the pocket is lowered under its ground. So there is always one.

`TryGetOilHotspot` answers a column with the added pocket first, then with its cell's own. Blocks, seep, "keep clear" tests and the
oil echo all go through it. A world that rolled its own pockets is not changed.

**The honest scan.** `HoldsOilPocket` tells whether *this* world has oil, for worlds of every generation.
`SurveyResources(…, circumference)` asks it on a sibling generator in the body's own mode, so the active world's caches stay untouched.
From generation 63 on the rule alone answers. For an older world it costs one calibration (about 50 ms once, cached per world and shared
with a later landing) and a few natural heights — no chunk, no river. Without a circumference the survey still answers by type
(`GameServerBaseYield` reads only the veins). The wiki's oil line describes the *type* and stays as it is. Tests: `OilGuaranteeTests`.

### 82.3 Children, the school, the scrapyard and the fire station (#4681–#4684)

**Why.** Children were rare: only a few house modules had a child's bed, so most places had none. Now every settlement
that has houses gets families, and towns and cities get a place for the children to go to. Two more buildings give the cities
new faces. Server-side stamps only: no chunk changes through them, no new block, no save or protocol change.

**The families (#4681).** No draw decides about them. When a settlement stands on paper, `FamilyHouses.Settle` swaps some of its
ordinary houses for their **family twin**: a house module of the same style and footprint with the same front door and one or two
children's beds, the one closest in height. So no lot moves, no street changes and no building becomes rarer. Which houses it
takes is a hash of the seed. Where a school stands in the plan it takes the houses nearest to the school first, and only the beds in
houses within 40 blocks of it count while there is such a house left (`FamilyHouses.NearSchool`): a child goes to school only
if it lives within 56 blocks of its classroom ([NPC_ROUTINES.md](NPC_ROUTINES.md) §6b). It swaps until the settlement has:

| Tier | Family houses, at least | Children's beds, at least |
|---|---|---|
| hamlet | 1 | 1 |
| village | 1 | 2 |
| town | 1 | 3, with a school 6 |
| city | 2 | 3, with a school 6 |

The grown kits do it in the plan (`SettlementPlanRequest.Families`, which the server sets from generation 63 on), the plot grids in
`SettlementGenerator.Generate`. Villages and hamlets therefore keep their kits `village_*_3` and `hamlet_*_3`. With few houses the numbers are
smaller: a town with two houses has two families. A place without a modular house has no family: about one hamlet in fifteen (a market
and workshops only), the hamlets that are one hand-built template, and the classic plans (the corporation's city).

**The buildings (#4682–#4684).** The functions `school`, `scrapyard` and `fire_station` (`StructureRoles.TownLifeBuildings`), at most
one each per settlement. The kits `city_grown_8` / `city_grid_8` and `town_grown_4` / `town_grid_4` (`minTerrainGeneration` 63)
are the seventh city and the third town kits plus these entries; those carry `maxTerrainGeneration` 62. The city kits hold the
city school, the fire station and both scrapyards, the town kits the town school only.

**Extra buildings, not draws.** An older city building is a weighted draw, so every new one made the others rarer. These three do not
take part in the draws. `SettlementPlanner.PickExtras` rolls once per function on a lane of its own, `plan:extra:<function>`,
and **the weight of an entry is its chance in per cent**; the entries of one function share the roll. What it picks comes on top of the
planned buildings. An entry that is `required` (or has a `min`) needs no roll. The builder places the spaceport and the supermarket first, then the extras — they are wide —, then all others. The
frontage of a grown settlement is full, so there three plain houses stay away for each extra (`MakeRoomFor`, never below six houses); a
grid has room to spare. A roll that finds no lot is dropped.

Measured over 400 seeds per kit with the real planner:

| | `city_grown_8` | `city_grid_8` | `town_grown_4` | `town_grid_4` |
|---|---|---|---|---|
| school | 63 % | 63 % | 43 % | 43 % |
| fire station | 55 % | 55 % | – | – |
| scrapyard (either) | 51 % | 50 % | – | – |
| houses, on average (before) | 13.6 (18.2) | 18.7 (18.7) | 6.8 (7.3) | 7.4 (7.4) |

No other building stands in more than two of a hundred settlements fewer than in the kits before; the older city buildings and services
change by at most one point.

**Earth's metropolises.** A metropolis of a generation-63 world composes from the kit `city_earth_6` (`GameServer.EarthCityKitFor`):
`city_earth_5` with children's beds in the town houses beside the notice house and the inn — every metropolis has both
(`earth_notice_house_2`, `earth_inn_2`) — plus the random districts `earth_school_1`, `earth_scrapyard_1` and `earth_fire_station_1`, at
most one each. These are weighted draws as before, so the older random districts have higher weights in this kit: the new ones take the
places of ordinary high-rises.

The modules, their markers and the numbers are in [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §13–§15, the children in
[LIVELY_PLACES.md](LIVELY_PLACES.md) §6. `tools/gen_town_life_modules.py` writes modules and kits.

**Tests.** `TownLifeModuleTests`, `TownLifePlanTests` (the shares and the children's beds per kit), `TownLifeWorldTests` (a real world
and a real Earth), `TownLifeGenerationPinTests` (generation 62 bit for bit), `CityBuildingsPlanTests`, `EarthCityBuildingsTests`.

## 83. Generation 64 — refined structures (#4806–#4822)

`WorldDescription.RefinedStructuresGeneration`. Built structures get finer shapes and ruins break differently. Terrain, chunks of
generation 63 and older, and every structure of an older world stay bit-identical.

**Finer structures.** Each generator lays a look over its finished, unchanged plan: cut roof edges, stepped roofs as slopes,
awnings, canopies, bands and small parts outside. Rooms, ways, doors, markers, loot and random draws are those of generation 63.
Planned settlements take plan revision 5; landmark, civilization and guide-tower records pin `look=1`. How it works, the profiles
and the hand lists: [STRUCTURE_LOOK.md](STRUCTURE_LOOK.md).

**Big bites.** Fallen buildings run the ruin pass at revision 4 (`StructureRuiner.BiteRevision`, `StructureRuiner.Bites.cs`,
`.Heaps.cs`, `.Ways.cs`) for the profiles `masonry`, `underground` and `lattice`. It takes about as much as revision 1's erosion
would, but breaks it out as a few connected bites with a ragged outline; the rest stands whole.

- A thin strip left over a bite and a tooth at its edge fall with it; shafts through roofs and floors are cut clean; panes break
  window by window.
- What fell lies in larger heaps (at most one per stretch of 7 × 7 columns), never in a narrow way, on a road or beside a marker,
  ladder or stair.
- The way to every marker upstairs is spared, and nothing is left hanging.
- A labyrinth keeps its lowest eight rows whole and gets no heaps, so its walls cannot be climbed.
- Wrecks, abandoned stations and The Long Quiet are untouched.

`StructureDecay.RevisionFor`, `LandmarkGenerator.RuinRevisionFor` and `SpsTowerGenerator.RuinRevisionFor` pick the revision; a
placement record pins its own. A test that compares generations 63 and 64 on a ruin must give both the same decay
(`StructureRuiner.Swap`).

**Mining shaped blocks (all worlds, not tied to the generation).** A form the world placed — the slope of a roof, a pillar of a
ruin — gives the plain block when mined, so it counts and stacks as material. A cell a player has worked on keeps its form, and a
prop's stamped form (bed, ladder, lamp mount) drops plain as before (`DroppedForm`, `GameServerHullFurniture.cs`).
