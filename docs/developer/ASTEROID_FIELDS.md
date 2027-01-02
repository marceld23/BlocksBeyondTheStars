# Asteroid fields and mining rocks in space

Issues #4921 (mining in space is worth it) and #4922 (one real asteroid field per star system), 2027-01-01.

## 1. A rock (#4921)

A rock of the flight space is a `CombatEntity` (kind `Asteroid`) and a `SpaceStructure` (kind `asteroid`) of the same id.
`RockBody` ties the two together: the hull and the blocks wear down in step, whatever takes them.

| | Radius up to 3 | Radius above 3 |
|---|---|---|
| Hull (`AsteroidRocks.Hull`) | its block count, at least 8 (as always) | `9·r² + 18·r`, the surface |
| Loot (`AsteroidRocks.Loot`) | as always | grows with the hull |
| Pays | once, at the end | in up to four parts, at the crater |
| Starter laser (14 damage / 0.6 s) | as always | radius 5: 13.8 s, radius 7: 24.6 s, radius 10: 46.8 s |
| Asteroid breaker (90 on a rock / 1.5 s) | | radius 7: 10.5 s |

- **Breaker:** the module stat `weapon_rock_damage` replaces `weapon_damage` against a rock. Ships and wrecks take the old 25.
- **Where a shot lands:** `RockAim` (Shared) — the first block on the nose line; a nose that points past the rock (aim help)
  aims at its middle. The server measures the range to that surface and bites the crater there; the client ends its beam
  there. `RockAim.Crater` takes the nearest blocks to the hit, so the crater grows.
- **In reach?** The flight view asks that for every rock in every frame. `RockAim.Distance` answers from the rock's box for all
  that are out of range and looks at blocks only for the few at its edge.
- **One message per hit:** `StructureBlockChanged.MoreX/Y/Z` carries the further blocks. `NetworkClient` turns it back into
  one event per block.
- **Mined is mined:** ore that a rock pays counts for missions, achievements and story steps (`CreditSpaceMining`), and so
  does a block mined by hand (`OnRockHandMined`).
- **Wrecks and debris** are no rocks. They keep their hull per block and wear down from the outside.

A rock from a **recipe** (`RockRecipe`, every rock of a field) holds its loot in its blocks: shooting pays the ores of the
blocks the crater took, drilling gives the block's own drop, so both together bring exactly what is in it. Plain stone burns
away in the laser. A quarter without ore (about one in six) pays with the next one.

`RockShape.Build` makes the blocks: a few lumps grown together, a third of the ore (and all titanium) in the core, the rest in
veins from the middle to the surface. It runs on server and client and uses whole numbers only. **Whoever changes what it
builds raises `RockShape.Version`**: an older client refuses a recipe of another version, so the capability word has to change
with it, and mined rocks of a save become whole.

## 2. The field (#4922)

**What it is made of** (`AsteroidFieldRules`, Shared): 90 rocks. Per 45: radius 2–7 in the numbers 12, 12, 9, 6, 4, 2; 22
stony, 13 metallic, 5 carbon, 3 crystal, 2 ice (ice has next to no use). The metallic rocks share exactly 30 titanium ores per
45 by their hull: 60 a field, 30 plates, for laser and drill together. The first six rocks are small and near the middle.
A rock depends on the field's seed and its number only; a shorter field is the beginning of a longer one.

**Where it lies** (`AsteroidFieldPlanner`, WorldGeneration): around the system's asteroid with the most free room, 240 × 400
flight units and 45 up and down, along X or Z, whichever is freer. No body moves. Columns above and below the star, planets,
moons (where the flight view draws them), stations, wrecks, debris fields and wormholes stay free; between two rocks are at
least 25 units. A rock that finds no room in 120 tries is left out. A system without an asteroid gets its field about 250
units beside a planet (key `sys:<system id>`). The school club's asteroid (`asteroid_kuba_w`) is never chosen.

**Which systems:** every rolled one. Not the Guardian's, not a system a story has locked, and not Sol or any other
hand-made one: those keep the bodies they were drawn with.

**In flight** (`AsteroidFieldSystem` behind `IAsteroidFieldHost`, ADR 0019): every flight of the system gets a copy of the
rocks at the same place, because a flight's origin is the body it started from. `RockBody` is shared by the copies, so a rock
pays once. What one pilot mines is mirrored to the system's other flights. What came into the system later (a player's station,
derelicts, giant wrecks) never moves the field, which is laid out around generated bodies only: the rocks that would stand in
its way (14 units of room around a station) are left out of the next flight. A flight that starts at the field's own asteroid has no rocks but the
field's; the three near a planet's launch stay.

**Other ships:** traders and patrols are lifted over the field (60 units, a smooth ramp of 90 before its edge) and come down
only to dock or land. A hostile that hunts comes in, but is pushed out of the rocks.

**Autopilot:** `RockCourse` (Client.Core) takes the next rock within 60 units that the straight course meets and goes round it like
round the star (`StarApproach.Course`); sent into a rock it stops beside it. One rock at a time, asked again every frame.
`RockCourseTests` flies it through real fields. Wreckage and hulls are not avoided.

**Star map:** `NetBody.InAsteroidField` marks the one asteroid; `BodyKindWord` calls it "Asteroid field" and every other
landable rock "Asteroid".

**World option:** `WorldDescription.AsteroidFields` (`Frequency`): Off 0, VeryRare 30, Rare 60, Normal 90, Frequent 120 rocks.
CLI `--asteroid-fields`, a slider on the "Hand-designed structures" page, and a row among the live world rules
(`SetWorldRulesIntent.AsteroidFields`). A change counts from the next flight on.

## 3. What is saved

`WorldMetadata.AsteroidFieldRocks`: only rocks somebody has mined, as `RockWear` — the recipe, one bit per block that is gone
(Base64, `"*"` = all), the time of the last hit (UTC), and ores shot loose but not paid yet. A rock is whole again two hours
of real time after it was last mined, checked every 5 s of play; not while a ship or a suit is within 70 units (a parked ship
counts, a pilot who has left the flight does not). What is left of a rock beside a new station stays until the flight is over.
While a flight is under way in the system only this check (`Regrow`) brings a rock back, in all its flights at once; when the
system's last flight ends, its `RockBody`s are forgotten, so the next flight meets rocks that pay again. The list is written
with every save and when a flight ends.

- An **older save** has no such list and reads the option's default: it gains its fields.
- An **older server** on a newer save ignores the list and drops it at its next save: the fields are gone there, and back on
  the newer server every rock is whole. Nothing else is lost.

No new block, no protocol or save version.

## 4. What travels

A client that announces `rocks1` (`ClientFeatures.Rocks1`, set by `GameBootstrap` through `NetworkClient.KeepsRocks`) gets

- every rock once, and then only those whose hull or place changed (`SpaceState.RocksKept`, `RocksGone`);
- a rock as its recipe and the blocks gone from it (`SpaceShipDesign.Rock`, `RockGone`).

`NetworkClientRocks.cs` puts both back together, so the views see complete states and designs. An older client gets every rock
in every state, block by block, as before.

Measured by `AsteroidFieldTests.AFullField_TravelsOnce_AndCostsTheServerLittle` (it prints the numbers):

| 90 rocks | Desktop (MessagePack) | Browser (JSON) | Client without `rocks1` |
|---|---|---|---|
| Entering: the state | 3.6 KB | 25.8 KB | the same |
| Entering: all designs, once | 31.3 KB | 47.6 KB | 50.8 KB (desktop) |
| Every repeated state | 0.7 KB | 1.5 KB | 3.7 KB / 26.0 KB |
| One crater, at most | 0.4 KB | | one message per block |

One server tick with two pilots in the field took 0.6 ms on the development machine (the test allows 5 ms).

## 5. Near and far

`RockViewRules` (Client.Core): within 80 (Potato), 95 (Low), 120 (Medium) or 150 (High) units a rock is drawn with its
blocks, in the browser at most 95. Beyond that a field's rock is a coarse skin (`HullSilhouette`, one cell for 2³ blocks) up
to 460 units, so the field is seen as a whole; on Potato only the bigger rocks have one. A rock of up to radius 7 is one mesh
(`OneChunkCorner`), so one draw call and one collider.

Counted by `RockClientTests.AFullField_StaysSmall_OnEveryPreset`, from the middle of a field (the far skins from the real
builder, the near rocks by their visible faces):

| Preset | Rocks with blocks | Coarse skins | Not drawn | Meshes | Triangles |
|---|---|---|---|---|---|
| Potato | 11 (4 076 triangles) | 28 (7 624) | 51 | 39 | 11 700 |
| Low, browser | 20 (8 180) | 70 (10 652) | 0 | 90 | 18 832 |
| Medium | 30 (10 832) | 60 (9 676) | 0 | 90 | 20 508 |
| High | 48 (22 364) | 42 (6 012) | 0 | 90 | 28 376 |

One mesh is one object and one draw call per material pass.

Frame times were not measured.

## 6. Tests

`AsteroidFieldRulesTests`, `AsteroidFieldTests`, `SpaceRockMiningTests` (server), `RockClientTests`, `RockCourseTests` (client).
