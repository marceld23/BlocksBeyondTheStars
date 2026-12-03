# Micro-fauna — the small life of a world

Butterflies over a meadow, a cloud of gnats at a pond, a crab on the beach, a school of reef fish that parts when you
swim into it, a lantern fish in the dark of a cave lake. The micro-fauna ("Kleinstlebewesen") is purely cosmetic and
purely client-side: nothing is simulated on the server, nothing is saved, nothing is synced between players, and no
critter ever attacks. The one thing the server knows is the list of kind keys, so a scan can be validated.

This document says where the rules live, how a world gets its small life, how the water is stocked, and how to add a
kind. Issues: #4146 (diving), #4147 (habitats), #4148 (land kinds), #4149 (water kinds), #4150 (rules into Client.Core).

## Where the code is

| What | Where |
| --- | --- |
| The 55 kinds: key, motion, hours, size, speed, palette, body build | `src/BlocksBeyondTheStars.Client.Core/MicroFauna/MicroFaunaKinds.cs` |
| Habitat of a planet type, richness, the land and cave rosters | `…/MicroFauna/MicroFaunaRules.cs` |
| The water rosters by zone, depth and light | `…/MicroFauna/MicroFaunaWater.cs` |
| The column probes: a crawler's floor, a bed walker's floor, the zone of a water cell | `…/MicroFauna/FaunaColumns.cs` |
| The keys the server validates a scan against | `src/BlocksBeyondTheStars.Shared/Content/MicroFaunaCatalog.cs` |
| The view: population, spawning, motion, rendering | `client/Assets/BlocksBeyondTheStars/Scripts/MicroFaunaView.cs` and its `Spawning`, `Motion` and `Water` parts |
| The bodies of boxes and plates | `…/Scripts/CritterBodies.cs` and its `Land` and `Sea` parts, `Shaders/CritterBody.shader` |
| The sprite atlas for the six lights (and the fallback) | `…/Scripts/MicroFauna.cs` (`MicroFaunaAtlas`, 8 × 8 tiles) |

Everything in `Client.Core` is Unity-free and pinned by `tests/BlocksBeyondTheStars.Client.Tests/MicroFaunaRulesTests.cs`
and `MicroFaunaWaterTests.cs`, which the PR checks run. The Unity side holds no rule of its own: it asks for a roster
and picks from it.

## The habitat comes from the planet type's data

`MicroFaunaRules.HabitatOf(PlanetType)` reads the type's data, never its key, so a new planet type gets fitting small
life without a code change. Until #4147 the roster switched on the key and knew eleven of them; 47 of the 58 types with
a sky shared one generic list (butterflies on a glacier, on Mars, over Jupiter).

In this order:

1. `spaceSky` or `void`, or flora density 0 **and** creature abundance `none` → **None**. Nothing lives there: airless
   bodies, Mars, Venus, Titan, the toxic waste world, the scrapyard, the old city's desert.
2. `seaFluid: "gas"` → **Gas** (the gas giant and Sol's four).
3. Flora theme `tundra` or `alpine`, or a base temperature of −5 °C or less → **Cold**.
4. By flora theme: `desert` → **Arid**, `savanna` → **Savanna**, `tropical` → **Tropical** (or **Shore** with a water
   abundance of 0.9 or more), `swamp` → **Swamp**, `fungal` → **Fungal**, `crystal` → **Crystal**, `ashen` → **Ember**
   from 45 °C, else **Ashen**, `alien` → **Alien**, `floral` → **Floral**.
5. Without one of those themes: 60 °C or more → **Ember** (lava); water abundance 0.9 or more → **Shore**; flora
   density under 0.04 → **Barren** (the rocky world); else **Temperate**.

These are the inputs the creature hides use (`FaunaThemes.ThemeOf`) — but not the `faunaTheme` override, which dresses
animals and says nothing about the climate (Soaniri wears "cold" coats in a mild crystal world).

Each habitat has a richness (0 … 1.3, the factor on the target population) and a roster for day and night. On top:

- **Rain** grounds most fliers and brings out worms, snails and frogs.
- **Frost** — a local temperature under 0 °C — grounds the fliers too, hides a cold world's beetles and ants, and brings
  snow fleas and frostwings to a world that is not cold by nature. The temperature already carries the season, the
  night and the weather, so there is no rule per season for it.
- **A season accent** by day on temperate, floral and savanna worlds: more butterflies and drifting seeds in spring,
  grasshoppers and bees in summer, drifting seeds and spiders in autumn.
- **A signature kind** is hosted whatever the per-world roll says: the gas-bag on a gas world, the prism wing on a
  crystal world, the sporeling on a fungal world, the frost mite on a cold world, the crab on an ocean world.
- **Under a roof** (a cave, a tunnel): glow-worms on the ceiling, a cave moth, and the world's own floor crawler — a
  crystal beetle in a crystal world's cave, a sporeling in a fungal one.

### Each world has its own mix

`MicroFaunaView.RefreshPlanetSeed` seeds a generator from the body's stable id and rolls, per kind, whether this world
hosts it: 70 % of the land kinds, 75 % of the new water kinds; the six first water and cave kinds are on every world. A
roster is thinned to the hosted kinds unless that would empty it. The same seed gives the world its hue cast and the
wisp its colour.

**The order of the kind list is part of the contract.** The roll goes by a kind's place in the list. The 28 kinds of
before #4148 keep their places and their atlas tiles, and the newer kinds roll after everything else — so every existing
world kept the small life and the colours it had. Append new kinds; never insert or reorder.

## The water

Only the block `water` hosts life — not lava, oil, gas or Ressaw — and a lifeless world's water is empty.

**Finding it.** Every 1.1 s the view samples the water cells in a window round the player and keeps 48 of them, each
with the same chance (reservoir sampling). It used to keep the first 48 of a fixed scan order, which in open water put
every school 12–14 blocks to one side.

**Under water.** When the camera's cell is water, only the water spawns, with the water's own richness as the
population target, and the scan window reaches further down. Before #4146 the sky scan took the water over a diver's
head for a roof, the cave roster ran, and the sea was emptiest when the player dived into it. A cave with water in
reach puts a third of its spawns into the water too.

**Zones.** `FaunaColumns.ProbeWater` classes the cell a spawn lands in:

| | |
| --- | --- |
| **Surface** — the top water cell, air above | the pond strider runs ON the water (it swam inside it before) |
| **Open** — water above and below | schools, jellyfish, seahorses, rays |
| **Bed** — the cell over the ground | crabs, starfish and shrimps walk the floor |

A column of five or more water cells is a **sea**, less is a **pond** (no rays or jellyfish in a pond). Eight or more
cells under the surface, or a lid that is not air (the ice of a frozen ocean, the roof of a flooded tunnel), is
**dark**; so is a lake with a roof over it while the player has no open sky. In the dark the glowing kinds live at any
hour, and only there the lantern fish.

**By habitat.** Warm seas (ocean and tropical worlds) hold reef fish, seahorses, puffers, rays and jellyfish; cold seas
krill and few fish; swamps tadpoles, water beetles and eels; exotic worlds (crystal, fungal, alien) glowing jellies and
plankton by day too; an ashen world's rare water next to nothing.

**Behaviour.** A swimmer within 3 blocks of the player turns away and is 2.2 times as fast for the moment (the scanner
reaches 5 blocks, so a fleeing fish can still be scanned). Jellyfish rise with a stroke and sink slowly, and keep under
the surface. Bed walkers climb one block and step down two; the crab is built sideways, so it walks sideways, and it
walks the beach of an ocean world as well as the bed.

## Bodies, not pictures

49 of the 55 kinds are **bodies**: a handful of boxes and plates in three tones of the kind's palette pick on this
world — form without colour (`CritterBodies`, 24 build types). Wings, tails and threads move in the vertex shader from
the time and a phase per critter; one material serves all. The six **lights** — firefly, glow-worm, wisp, spore
drifter, ember mite, glow plankton — stay glowing sprites. A glowing kind that is a body (prism wing, cinder fly, ember
snail, shard hopper, glimmer worm, glow jelly, the lantern fish's lure) carries its glow in its colours.

So a new kind needs **no texture**. The 27 kinds of #4148/#4149 have no sprite; their atlas tile is the painted
fallback, which shows only if the body shader is missing from a build.

## Graphics tiers

The micro-fauna is the same on every tier and in the browser: the same kinds, bodies everywhere. The cost is capped
independently of the kinds: at most 150 critters alive, a target of 64 times the habitat's richness round the player,
three spawns a frame. The **Reduced effects** setting thins the target to 42 %. A body has between 80 and about 340
vertices and no texture.

## Adding a kind

1. Append a `CritterSpec` to `MicroFaunaKinds` (a free atlas tile, the motion, the build — reuse one, or add a
   `CritterBuild` and its method in `CritterBodies`).
2. Add the key to `MicroFaunaCatalog.Keys`.
3. Put it on at least one roster in `MicroFaunaRules` or `MicroFaunaWater`.
4. Add `ui.scan.subject.<key>` to `data/locales/en.json` and `de.json` — and to the twelve community languages.
5. Run `dotnet test tests/BlocksBeyondTheStars.Client.Tests --filter FullyQualifiedName~MicroFauna` — the tests fail for
   a kind that is missing from the catalogue, lives nowhere, has no body while it is no light, or shares a tile — and
   the Unity build.
