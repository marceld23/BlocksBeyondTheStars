# Refined structures: slopes, finer edges and small parts over an unchanged plan

Houses, sites, stations, ruins and giant buildings are planned in full cubes. In a new world a **look** is laid over the
finished building as the generator's last step (#4806–#4822): roof edges become slopes, stepped roofs become smooth, and
small parts stand outside. The plan stays the truth for everything that counts cells — markers, loot, doors, beds, posts,
lots and footprints — and no shipped template, kit or module is edited. The ships do the same with their
[trims](SHIP_TRIMS.md).

The server is the truth: the forms are part of the world's cells, so every graphics level and the browser get the same
building.

## When it applies

`WorldDescription.RefinedStructuresGeneration` is **terrain generation 64**; `StructureLook.For(generation)` is the one
question. Older worlds stay bit for bit, also on bodies nobody has visited yet. The number asked is the generation the save
was **made** with, never the generation a map world's pipeline is lifted to.

| What | How it remembers |
|---|---|
| planned settlements | the plan revision: `SettlementPlan.RefinedRevision` = 5 (`IsRefined`); the plan reads as revision 4 |
| landmarks, civilization sites, guide towers | the record's pin `look=1`; a record without it is built plain for ever |
| everything else (stations, camps, lodges, outposts, factories, labs, rail halls, monuments, story places) | the save's generation decides, at every rebuild |

The look adds no block, no form, no message and no save field of its own beyond these.

## The engine

`src/BlocksBeyondTheStars.WorldGeneration/Look/`:

1. **Plan** (`StructureLook.Plan`) reads the **intact** building. It is pure: no random stream, every free choice is a hash
   of the structure's seed and the cell.
2. **Lay** (`LookPlan.Lay`) sets a planned cell only where the block is still the planned one, the cell is still free where a
   part goes, and the neighbours that close it still stand. A ruin uses `LayRuin`.

A grid may hold several buildings. Each is a `LookRegion` with its own profile, seed, limits and hand list, and what lies
outside is decided over the whole grid, so two houses wall to wall stay closed to each other.

Most generators call `StructureLook.Dress` or `Plan`/`Lay` themselves, so the server, the editor's preview, the generator
sources and the tests see the same building. Builders that write cell by cell (vaults, the core chamber, the unique sites,
Soaniri) write into a `StructureLookSink` and call `Finish`.

### Where a form may go

- A free cell is **outside** when the box's edge is reached through air in at least three of the six directions, or it sees
  the sky.
- A block takes a form only when every side that does not face outside touches a full cube (or the rock below the floor).
  No room is opened, and only a full cube holds air. With `HollowRoofs`, a sealed hollow of at most 160 cells under a roof
  counts as full. The lower face of an upper edge may look into open covered air (a porch, an open hall), never into a room
  behind a door.
- The lowest `KeepRows` rows above a column's floor (3) stay as they are, and so do the rings round markers and doors, kept
  cells, air pockets and cells that already have a form.
- Only blocks a player can shape take a form; logs, glass, loose ground (sand, grass, snow …), ores, pictures, runes and
  carved stone do not. `ExtraBlocks` and `NeverBlocks` of a profile change that.
- A cell is added only in a column the structure owns (`LookGround.Owns`); otherwise the stamp would never write it.
- Edges are calm: a run is cut when it is long enough (`LongRun` 8, `ShortRun` 3 with good ends, 3 for houses), so no lone
  slope is left.

### Limits and the minimum

A profile has `MaxCells`, `MaxAdded` and `MaxPerChunk` (256 cells of the look in 16 × 16 × 16). Over a limit the engine
drops whole kinds, in this order: small parts, second bands, sills, battlement slabs and copings, upright edges, under
sides. Roof edges, awnings and list cells stay. It never drops a building below its `MinCells`; a house below it (30) gets
a second band of plates. A whole settlement has an overall limit on top (`LookProfiles.Whole`: hamlet and village 600
cells / 250 added, town 1,000 / 800, city 2,000 / 1,800), which grows when a plan has more lots than that tier was meant
for.

## Profiles

A `LookProfile` says what one family of buildings gets; the default changes nothing. One family per file
(`Look/LookProfiles.<Family>.cs`).

| Profile | Used by | What it does |
|---|---|---|
| `Village` | houses of hamlets and villages, also those built from code | smooth gables, hips and sheds, awnings, cut thin rims, pointed tips; walls of the planet's own ground take a form too |
| `Town` | planned town houses | a cut rim (about one house in three keeps a plain one with a coping), bands, canopies, dark base, four variants of roof parts |
| `City`, `CityHouse`, `DistrictHouse`, `CityWall` | cities, the G.D.S. and Earth's metropolises | every house of a district is its own region with its own budget; the wall and its towers are one more; high houses stay calm |
| `Station` | inhabited stations | cut roof and belly edges; `StationTrim` gives domes, masts, dishes and hoppers their forms and sets pipes and vents |
| `Wild` | bandit camp, lodge, pioneer outpost | canopies; `WildLooks` adds the lodge's gable, the pointed palisade and the outpost's roof rim |
| `Industry` | factory, SPS laboratory | cut roof edges, dark base; the factory's chimneys, pipes and fans are a list in `FactoryGenerator` |
| `Rail`, `RailRuin`, `GuardianHall` | monorail halls, abandoned stations, Guardian stations | `RailHallLook` sets the forms by place; nothing is ever set over the track bed |
| `Ruin`, `Maze` | ancient ruins and fallen buildings; labyrinths | broken edges and rubble; a labyrinth also never gets a new way up |
| `Monument`, `Fossil` | monuments | small scale: no kept rows, broken edges |
| `Landmark`, `Works`, `FallenGiant`, `GuideTower` | landmarks, civilization sites, guide towers | roof, under and upright edges; `Works` adds parts and a dark base; `GuideTower` turns struts into beams |
| `Story` | vaults, core chamber, shrine, observatory, the Sounder sites | the builders set most forms themselves (`StoryForms`) when their sink is wrapped |

Some code-built sites grow with the look: the factory's box is 11 rows high instead of 8 (chimneys), the outpost's 8
instead of 6. Code that needs a height takes the structure's `Height`.

Not refined: derelict stations, wrecks (giant wrecks and ships have their own trims), text monuments, hunter camps and the
fallen Guardian giants.

## Hand lists and masks

`data/structure_trims/<template key>.json` says what the rules must leave alone on one template and sets the cells no rule
can find (the curve of a dome, a round tower). `ContentLoader` reads the folder, `GameContent.GetStructureTrim(key)` hands
a list out and `GameContent.Validate` names every entry that does not fit. All fields are optional:

```json
{ "profile": "", "off": false, "joints": ["+x"], "masks": [[0, 0, 0, 3, 3, 3]],
  "cells": [ { "x": 1, "y": 5, "z": 0, "expect": "bricks", "form": 5, "yaw": 0, "up": 0, "block": null, "tint": null } ] }
```

| Field | Meaning |
|---|---|
| `profile` | a profile of `LookProfiles.Names` instead of the kind's own |
| `off` | no rules at all, also no broken edges; only `cells` |
| `joints` | box sides (`+x`, `-z` …) where another part joins: nothing is cut toward them |
| `masks` | boxes `[x0, y0, z0, x1, y1, z1]`, inclusive, no rule touches (a clock dial, a flag) |
| `cells[].x/y/z` | the cell, in the coordinates of the **unturned** template |
| `cells[].expect` | the block that must stand there, else the entry is skipped; empty = any; `air` = a free cell (an added part, needs `block` and `form`) |
| `cells[].form/yaw/up` | the `BlockShape`, its quarter turn and the face its top points to; form 0 = plain cube |
| `cells[].block/tint` | another block or dye; `null` keeps the cell's |

At most 6,000 cells per list, 400 KB per file and 1.5 MB for all files (`StructureTrimContentTests`). **A new file must
also be named in `FallbackManifest`** (`client/…/Scripts/StreamingAssetsCache.cs`, in alphabetical order), or the browser
build does not load it and the client test `StoryUiFixesClientTests` fails. A generator that knows a place itself covers it
in code (`LookMask.Cover`), and the station composer gathers the lists of its modules (`LookMask.Merge`).

The lists of the fourteen giants that rules cannot refine (pyramids, Eifelnyde, the opera, statues, round towers …) are
**computed**, not typed:

```bash
uv run --no-project python tools/landmarks/structure_trims.py            # writes all of them
uv run --no-project python tools/landmarks/structure_trims.py eifelnyde  # one
uv run --no-project python tools/landmarks/structure_trims.py --check    # changes nothing, fails when a file is out of date
```

Run it again after changing one of those templates. They add no cell.

## Ruins

A building that falls is planned intact and laid after the ruin pass, so it wears what is left of its look:

- `LayRuin` lays a planned cell only where its block and supports still stand. A cell that a list **adds** needs every block
  it touched in the intact building (or the ground); an added cell that touched only other added cells needs one of them.
  So lists fall with what carried them.
- **Broken edges and rubble** (`RuinCutter`): the form follows from what is left round a block. A step becomes one slope,
  the end of a wall falls away from it, the edge of a hole in a floor tapers, rubble leans on its wall. No block is removed,
  only made smaller. Markers, the ring round ways in, runes, kept cells and whatever carries a ladder, door, plant or lamp
  stay whole. No small parts.
- In a labyrinth `RuinClimb` forbids every cut that would open a way over a wall, at any jump height.
- A fallen building keeps its own profile and takes `RuinEdges`/`Rubble` from `Ruin` (`LookProfiles.Fallen`).

A generator entry that falls is built **plain** and `BuiltConverters` plans and lays round the fall; otherwise the slopes
would exist before the ruin pass, which never erodes a formed cell.

The ruin pass itself changes at the same generation: [big bites](WORLD_GENERATION.md#83-generation-64--refined-structures-48064822)
(revision 4) instead of single stones.

## What never changes, and the proof

Rooms, ways, doors, air, markers, loot and every random draw come out as without the look. `StructureLookProof`
(tests) holds the proofs:

| Proof | Says |
|---|---|
| `OnlyTheLookDiffers` | no block is gone or swapped; only forms, dyes and added cells |
| `WaysStay`, `DoorsStay`, `AirStays` | everything is reached as before, doors keep their frames, rooms hold air |
| `NothingHangs` (`buried:` for story places) | every added cell is carried |
| `NoLonelySlope`, `WithinLimits`, `TurnsAndMirrors` | calm edges, the profile's limits, the same look turned and mirrored |

`StructureLookProof.All(before, after, profile, minimum)` runs them for a standing building; a ruin takes
`OnlyTheLookDiffers` and `NothingHangs`. `StructureLookHookTests` checks every generator (generation 64 with emptied
profiles equals 63 cell by cell), `StructureLookModuleTests` every module. `LookProfiles.Swap` (thread static) stands in for
every profile in a test; reset it in a `finally`.

## Adding a new kind of building

1. Pick the family's profile, or add one in `LookProfiles.<Family>.cs` (and to `Names`/`ByName` if a list or a sink names it).
2. Call the look as the generator's **last** step. A new parameter is `int terrainGeneration = 0` (0 = plain), or
   `bool? look` where the generation already means something else. Never draw from the generator's random stream.
3. If it can fall: `Plan` before the ruin pass, `LayRuin` after it.
4. Pass the save's generation from the server. If a record rebuilds the structure, make sure the record says whether it was
   built with the look, or that the save's generation is enough.
5. Add the proofs as tests, on a building of `stone`, `ice` or `basalt` (walls of loose ground take no form in most
   profiles), and a preview scene.

## Looking at it

The preview tool's group `buildings` has pinned scenes of houses, stations, ruins and landmarks
([tools/workbench/README.md](../../tools/workbench/README.md)):

```powershell
uv run --no-project python tools/workbench/preview/trial.py my-before -What buildings -Only "lodge_*" -Generation 63
uv run --no-project python tools/workbench/preview/trial.py my-after -What buildings -Only "lodge_*" -Generation 64
uv run --no-project --with pillow python tools/workbench/preview/compare.py ../SpaceCraft/artifacts/previews/my-before ../SpaceCraft/artifacts/previews/my-after
```

`counts.tsv` of each run lists vertices and collider triangles per building and graphics level.

## Cost and limits

- Forms are world data. The same cells reach High, Medium, Low, Potato and the browser, so the limits are set for the
  weakest.
- The mesher draws no groove beside a form, leaves out hidden sides and joins equal collision faces
  ([CUSTOM_SHAPES.md](CUSTOM_SHAPES.md)). Many buildings cost about as much as before or less; small sites with added parts
  and some single buildings cost clearly more vertices and collider triangles. Frame times have not been measured.
- Planning costs generation time: composing a city takes tens to a few hundred milliseconds longer. A giant plans in one
  step and lays in one step, also while a body loads in slices.
- The far silhouettes sample blocks, not forms.
- Terrain generation 64 must be complete when it ships: a look added later needs a new generation, because standing
  structures are rebuilt from their records.
