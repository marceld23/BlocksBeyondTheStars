# Micro-fauna — the small life of a world

Butterflies over a meadow, a cloud of gnats at a pond, a crab on the beach, a school of reef fish that parts when you
swim into it, a lantern fish in the dark of a cave lake. The micro-fauna ("Kleinstlebewesen") is purely cosmetic and
purely client-side: nothing is simulated on the server, nothing is saved, nothing is synced between players, and no
critter ever attacks. The one thing the server knows is the list of kind keys, so a scan can be validated.

This document says where the rules live, how a world gets its small life, how the water is stocked, and how to add a
kind. Issues: #4146 (diving), #4147 (habitats), #4148 (land kinds), #4149 (water kinds), #4150 (rules into Client.Core),
#4271 (the honey insects).

## Where the code is

| What | Where |
| --- | --- |
| The 57 kinds: key, motion, hours, size, speed, palette, body build | `src/BlocksBeyondTheStars.Client.Core/MicroFauna/MicroFaunaKinds.cs` |
| Habitat of a planet type, richness, the land and cave rosters | `…/MicroFauna/MicroFaunaRules.cs` |
| The water rosters by zone, depth and light | `…/MicroFauna/MicroFaunaWater.cs` |
| The honey insects: the world's kind, the hive insects' counts and cap | `…/MicroFauna/MicroFaunaHoney.cs` (the world's pick: `src/BlocksBeyondTheStars.Shared/World/HoneyInsects.cs`) |
| The column probes: a crawler's floor, a bed walker's floor, the zone of a water cell | `…/MicroFauna/FaunaColumns.cs` |
| The keys the server validates a scan against | `src/BlocksBeyondTheStars.Shared/Content/MicroFaunaCatalog.cs` |
| The view: population, spawning, motion, rendering | `client/Assets/BlocksBeyondTheStars/Scripts/MicroFaunaView.cs` and its `Spawning`, `Motion`, `Water` and `Hives` parts |
| The bodies of boxes and plates (Low, Potato, browser) | `…/Scripts/CritterBodies.cs` and its `Land` and `Sea` parts, `Shaders/CritterBody.shader` |
| The fine forms (desktop Medium and High): the forms, the modelling table, one critter's pose, the balls of light | `…/Scripts/CritterFineBodies.cs` and its `Air`, `Land`, `Animals`, `Sea` and `Lights` parts, `CritterFineForm.cs`, `CritterFineBody.cs`, `CritterGlows.cs`, `Shaders/CritterFine.shader` |
| Their rules: a world's wings, the depth of a tint, the gait, the lamps | `src/BlocksBeyondTheStars.Client.Core/MicroFauna/CritterLook.cs`, `CritterGait.cs` |
| The sprite atlas for the six lights (and the fallback) | `…/Scripts/MicroFauna.cs` (`MicroFaunaAtlas`, 8 × 8 tiles) |

Everything in `Client.Core` is Unity-free and pinned by `tests/BlocksBeyondTheStars.Client.Tests/MicroFaunaRulesTests.cs`,
`MicroFaunaWaterTests.cs`, `MicroFaunaHoneyTests.cs`, `CritterLookTests.cs` and `CritterGaitTests.cs`, which the PR checks run
(`CritterFineWiringTests.cs` holds the fine forms and their shader together). The Unity side holds no rule of its own: it asks for a roster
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

This is what Low, Potato and the browser draw; the next section is about desktop Medium and High. 51 of the 57 kinds
are **bodies**: a handful of boxes and plates in three tones of the kind's palette pick on this world — form without
colour (`CritterBodies`, 25 build types). Wings, tails and threads move in the vertex shader from the time and a phase
per critter; one material serves all. The six **lights** — firefly, glow-worm, wisp, spore drifter, ember mite, glow
plankton — stay glowing sprites. A glowing kind that is a body (prism wing, cinder fly, ember snail, shard hopper,
glimmer worm, glow jelly, the lantern fish's lure) carries its glow in its colours.

So a new kind needs **no texture**. The 27 kinds of #4148/#4149 have no sprite; their atlas tile is the painted
fallback, which shows only if the body shader is missing from a build. The two honey insects of #4271 have one, made by
rule (`tools/ai-assets/calm_tiles/make_honey_insect_sprites.py`, no model): the honey orb a greyscale ball with a bright
core, the giant bee a copy of the bee's sprite.

## The fine forms (desktop Medium and High)

The same 57 kinds, in the same number, size and hues and with the same behaviour, but modelled: rounded bodies with a head,
eyes, feelers and jointed legs, drawn wings, scaled fish with ray fins, a snail with a wound shell. The six lights are small
things with a lamp in them instead of glowing sprites. Which form a critter gets is decided when it appears
(`MicroFaunaView.Dress`); after a change of preset the view starts over, so the two forms never stand side by side.

**Form without colour.** `CritterFineForm` is the table a form is modelled on: bodies through rings, wings and fins from an outline,
legs, feelers, beads for eyes. A point holds shares of five tones (main, light, dark, pale, glow), never a colour. A form is modelled once
per kind and design and kept; a new critter copies it in its own tones. The sprites' tints were thinned with white, which looks like
chalk on a lit body: `CritterTones.Deepen` takes most of it out again and keeps the hue. What is drawn on a skin (wing markings, scales, a
beetle's seam, cracks, fuzz, facets) is light and dark over that tone, made in the shader from where the point lies; there is no
texture.

**Wings by world.** Four outlines and four drawings make 16 designs. Every kind with such wings wears three of them on a world, always the same
three, no two of one outline or one drawing (`CritterWings.Pick`, from the body's id).

**Movement.** `MicroFaunaView` moves the critter as on every other preset. `CritterFineBody` reads the way it goes and holds it
accordingly (`CritterGait`): legs step by the ground covered and stand when it stands, a flier leans into its curves, butterflies,
dragonflies and rays glide now and then, a hopper stretches in the leap and gives as it lands. Stride, wing hold and lamp go to the shader as
32 bits in the renderer's user value (`MeshRenderer.SetShaderUserValue`), so all critters keep one material and one batch.

**The lights.** Each has its own rhythm (`CritterLamp.Level`): the firefly flashes and rests, the wisp breathes, the ember mite flickers.
With **Reduce flashes** on they burn steadily. The soft light round them is the ball of lit air the plants and crystals have
([LOOK.md](LOOK.md) §21), very thin close by, stronger and with a point in its middle from afar, a quarter as strong by day. All balls
of a frame are one mesh and one draw (`CritterGlows`). It needs the player's *soft particles*; without them the lamp in
the body is all there is.

**Known limits.** The glass wings are a fixed raster of pixels and not blended; the raster can show close by without edge smoothing.
They are missing from the depth pass on purpose. A glow-worm's thread comes in eight lengths, and what is too long ends in the rock.

## The honey insects

Every world has one **honey insect** (#4271): a winged **bee**, a wingless **honey orb** (a small faceted ball of light
with a band round its middle) or a **giant bee**, in one of six colours (a body colour and an accent: a bee's stripes,
the orb's band), with honey that is good to eat or poisonous. Shared's `HoneyInsects.For(worldSeed, locationId,
planetKey)` decides all three from the world's seed and the body's id; Earth always has the classic yellow bee. The
server asks the same function what a full hive gives (`honey` or `toxic_honey`) and the client asks it what to draw —
no message carries the answer. The client passes the join's world seed, the body's location id and its planet type.

**In the meadows.** `MicroFaunaRules.SurfaceKinds(…, honeyKind)` puts the world's honey insect into every place of the
bee: the same weights, the same place in the list, the same per-world hosting roll (`MicroFaunaHoney.HostingKind` — the
honey orb and the giant bee draw no random number of their own). Nothing else on any roster moves, and a world whose
insect is the bee keeps its roster exactly. Neither of the two new kinds stands on a roster by itself. The honey insect
wears the world's honey colour instead of its kind's palette — the classic bee as well, which now takes its stripes from
the accent. One exception: on a world whose type has a designed fauna palette (Soaniri, #3448) that palette wins, in the
meadow and round a hive, so the honey insect keeps the world's blues and mints and wears no accent.

**Round a hive.** The view finds the blocks `beehive` and `beehive_full` through the world's marker index
(`ClientWorld.AddMarkerBlocks` — beside the geyser vents, which register the same way) twice a second. Every hive within
28 blocks of the player gets insects of the world's kind: three round a full hive, two round an empty one, nearest hive
first, at most 12 in all (6 with **Reduced effects**; `MicroFaunaHoney.Plan`). They circle their hive on a small
wobbling orbit, never leave it, and go when the hive is taken, falls below its share or is left behind. By night, in
the rain and in frost they stay in, like the bee; under water and on a lifeless world there are none. They are ordinary
critters of the pool — they can be scanned, they never attack — and they come out of the micro-fauna's ceiling: the
roaming population's target shrinks by their number (`MicroFaunaHoney.RegularTarget`), so the whole never grows past it.

**Sound.** A soft buzz plays near a hive and a soft hum near a `fan` block (`hive_buzz`, `fan_hum`). Both are the
quietest block beds of `ClientAudio`'s ambient scan (7 × 5 × 7 cells round the player, twice a second): they play only
when no fire, lava, geyser vent, water or energy fence is in range, and stop with the next scan once the block is gone.

## Graphics tiers

The same kinds live on every tier and in the browser, in the same numbers. Desktop Medium and High draw the fine forms, Low,
Potato and the browser the bodies of boxes and the six sprites; `critters=off` draws the latter everywhere
(`CritterFineBodies.Off`, read when a critter appears). The cost is capped
independently of the kinds: at most 150 critters alive, a target of 64 times the habitat's richness round the player,
three spawns a frame. The **Reduced effects** setting thins the target to 42 % (and halves the ceiling). The hive
insects come out of the same ceiling: at most 12 of them, 6 with reduced effects. A body has between 80 and about 340
vertices and no texture. A fine form has 184 to 833, 440 on the mean (448 triangles), so a full meadow of 80 critters is about 36,000
triangles; it is one draw per critter as before, and one more for all balls of light together (counted, not measured in play).

## Adding a kind

1. Append a `CritterSpec` to `MicroFaunaKinds` (a free atlas tile, the motion, the build — reuse one, or add a
   `CritterBuild` and its method in `CritterBodies`). The fine form: a method in the fitting part of `CritterFineBodies` and
   its case in `Shape`, `ShapeLand` or `ShapeSea` (a light: in `Lamp`, with its lamp in `CritterLamp.Of`). The body is about one unit long
   and looks along +Z; a walker's feet lie 0.14 under its middle.
2. Add the key to `MicroFaunaCatalog.Keys`.
3. Put it on at least one roster in `MicroFaunaRules` or `MicroFaunaWater` (the two honey insects are the exception:
   they live wherever the bee lives, on the worlds whose honey insect they are).
4. Add `ui.scan.subject.<key>` to `data/locales/en.json` and `de.json` — and to the twelve community languages.
5. Run `dotnet test tests/BlocksBeyondTheStars.Client.Tests --filter FullyQualifiedName~MicroFauna` — the tests fail for
   a kind that is missing from the catalogue, lives nowhere, has no body while it is no light, or shares a tile — and
   the Unity build.
