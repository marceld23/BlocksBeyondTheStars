# Landmarks — giant authored buildings, derived into ruins

> Status: **framework implemented** (epic #3483, parts #3484–#3500, terrain generation 37); **the school club's
> eleven buildings** ship on top of it from terrain generation **39** (`WorldDescription.SchoolClubLandmarksGeneration`,
> save version 15) together with overlay storage (§4), ruin zones (§3), the span seat and fixed landmarks (§4) and
> settable protection (§5). The three small **samples** stay pin-only (`/landmark <key>`). Their generator scripts:
> `tools/landmarks/<key>.py`, run by `tools/gen_landmarks.py`; `tools/landmarks/preview.py <key>` renders a PNG. The
> **giant ship wrecks** (#3625, terrain generation 42) reuse this machinery — the compact body, the ruin pass (revision 3,
> §3), the stamp with overlay storage, chests, emitters, the lift and the silhouette — see [GIANT_SHIPS.md](GIANT_SHIPS.md).
> So do the **lost civilizations' sites** (#3649, terrain generation 43): landmark-style templates in
> `data/civilizations/<key>/`, stamped by their own stage with several sites per home body, their civilization's materials
> and ruin look, `prop` markers, the `seabed` seat and air pockets under water (§2, §3) — see
> [CIVILIZATIONS.md](CIVILIZATIONS.md). And the **SPS guide towers** (#3893, terrain generation 47): landmark-shaped ruins
> in `data/sps_towers/`, stamped by their own stage on inhabited worlds, always protected, with a record of their own and
> three markers the ruin pass keeps (`sps_console`, `sps_lamp`, `sps_tank`) — see [SPS_TOWERS.md](SPS_TOWERS.md).

A **landmark** is one giant building that stands on a planet on its own: a leaning tower, a city gate, a mine, a
statue. It is authored (and stays editable) in the structure editor, and most of them stand only as **ruins** that the
server derives from the intact design with the instance's seed — so the same tower never falls apart the same way
twice. This is the *how it fits together* reference; for the stamp chain around it see
[WORLD_GENERATION.md](WORLD_GENERATION.md), for the editor [STATION_SETTLEMENT_EDITOR.md](STATION_SETTLEMENT_EDITOR.md),
for the older ruins [FACTORIES_RUINS_AND_CLAIMING.md](FACTORIES_RUINS_AND_CLAIMING.md).

## 1. Why a kind of its own

Before the landmarks an authored template was a whole settlement (always intact and inhabited — a template without a
`vendor` marker even gets a fallback vendor), a plot or district module of a kit, a station module or an underground
structure. A single building on the surface had no stamper. And the game had five decay passes — the fallen
settlements, the monuments, the buried G.D.S. ruin, the abandoned rail station, the rune shrines — each wired into
its own generator; none could be called for an arbitrary structure.

## 2. The template

A landmark is a `StructureTemplate` with `landmark: true`, one file per landmark under `data/landmarks/<key>.json`
(the editor's own under `usercontent/landmark_templates/`). It never enters a settlement, module or underground pool,
and nothing else enters the landmark pool (`GameContent.Landmarks`, `LandmarksFor`) — a template flagged `giantShip` is
left out with a warning: it belongs in `data/giant_ships/` ([GIANT_SHIPS.md](GIANT_SHIPS.md)); so is one flagged `spsTower`
(`data/sps_towers/`, [SPS_TOWERS.md](SPS_TOWERS.md)), although a guide tower borrows the landmarks' name and Codex keys
(`landmark.<key>.name` / `.desc`) and their scan ledger, so the Codex lists it among them.

| field | meaning |
|---|---|
| `ruin` | `always` = run through the ruin pass; `never` / empty = as built |
| `ruinProfile` | `masonry` (walls and towers, the default), `lattice` (light erosion, whole spans fall; from ruin revision 2 a tall frame loses its top, a long one a section of its span — §3), `underground` (cave-ins) |
| `ruinStrength` | 0..1, 0 = the profile's own (0.5; lattice 0.4) |
| `requires` | `atmosphere`, `inhabited` (the body carries at least one inhabited settlement) |
| `groundRow` | the template row that lies on the ground; the rows below are carved into the rock |
| `protected` | worlds below generation 39: an inhabited landmark — read-only like a lodge, its posts staffed (ignored on a ruin) |
| `protection` | generation 39 (every whole template, not only landmarks): `auto` (default) = the kind's rule — a landmark is protected while intact, open as a ruin; `protected`; `open` (§5) |
| `ruinZones` | generation 39: `[{ "x0", "y0", "z0", "x1", "y1", "z1", "profile", "strength" }]` — boxes (template coordinates, inclusive) that decay with their own profile / strength (§3) |
| `seat` | generation 39: empty = the guaranteed search, `span` = across water or a valley, a bridge (§4); `seabed` (#3640) = on the sea floor with water over the top — **only a civilization template** may name it (`LandmarkRules.SeatSeabed`; a landmark that names it is dropped as an unknown seat), see [CIVILIZATIONS.md](CIVILIZATIONS.md) §5 |
| `minTerrainGeneration` | the oldest world generation that ROLLS it (the school club's landmarks: 39); 0 = every world. Records, fixed landmarks and `/landmark` do not ask |
| `nameKey` | the locale key of its display name (map, VEGA); empty = `name` |
| `planetTypes`, `pack`, `weight`, `pinOnly` | as for every template |

A landmark that is broken (an unknown word, a size above 256, an unknown block, a ground row outside the structure, a ruin
zone outside it or with an unknown profile, a span shorter than 12) is dropped at load with a warning — it never breaks the
load (`LandmarkRules.Problems`). A settlement or station template with an unknown `protection` word is reported and keeps
its kind's rule.

### The compact body (#3485)

One JSON object per cell costs about 120 bytes and an object in memory; a giant has 50 000 to 600 000 cells. A
template may therefore carry its plain cells — a block, a cavity or an air pocket (kind `air`, #3640, a civilization
template's; §3) with tint, glow, shape and the *keep* flag — as a
`palette` plus run-length `rows`, one string per (y, z) row: `"y,z:x.count.palette x.count.palette"`. Cells with
settings (markers, ports, Crystal Net devices) stay in `cells`. `TemplateBody` compacts, expands and — what the
readers use — walks the plain cells of either form without ever building cell objects. A hollow 256 × 128 × 256 hall
(600 000 cells) is under 1 MB.

The files are small, so they are loaded with the rest of the content and stay in memory in compact form; the dense
voxel grid exists only while a landmark is built.

### Marker settings (#3488)

A marker cell's `config` is its settings line, `key=value;key=value` (`MarkerSettings`). It travels as
`SettlementMarker.Data` through every offset and quarter turn.

| marker | settings |
|---|---|
| `chest` | `items=iron_plate:2-4,gold_ingot:1` (fixed; a range draws), `table=<key>` (a roll of `data/loot_tables.json`), both, or neither (the table `ruin_common`); `chance` (the chest exists at all); `block` (`wood_crate` / `crate`); `hidden=1` (a stone on top) |
| `vendor` | `theme` (its counter in `data/market.json`, see [ECONOMY.md](ECONOMY.md)), `inside=1` (sells only to a customer in its own closed room), `name` (a locale key for the nameplate) |
| `npc`, `vendor` | #4446: `look` (the resident's client look, `NetNpc.Look` — `distru_worker` = the DISTRU crews' closed yellow suit), `job` (the job its talk in `data/dialogs.json` is matched by), `name` (the nameplate's locale key; on an `npc` marker too). A marker without them leaves the resident as before; the settings never touch the resident's random stream |
| `sound` | `sound` (a bundled loop), `radius` (blocks), `volume` (0..1) |
| `den` | `species` (an authored creature key, or `native` = the planet's first peaceful species), `count`, `radius` |
| `guardian_giant` | `facing` (0–3, the lying body's facing in template coordinates: 0 = head toward −z, 1 −x, 2 +z, 3 +x), `wake` (1 = it can still wake; default 0 = never). #3986: a fallen guardian giant lying on the floor the marker stands on (like a chest) — see below |

**A fallen giant in a template (#3986).** The stamp writes the lying body of every `guardian_giant` marker of a landmark
(`GuardianGiantBuilder`, lights out) as the last part of the landmark's cell list — into its overlay, inside its box, so a
protected landmark protects the body too — and committing the landmark pins one `GuardianGiantRecord` per marker
(`GameServerLandmarkGiants.cs`; dormant, `CanWake` as the marker says) unless the record exists, so a record that went
missing comes back on the next load and an existing one keeps its state. The record index is 100 000 + the landmark
record's index × 16 + the marker's place (`LandmarkGiants.MaxPerLandmark`), clear of the structure stamp's and the admin's
giants; the body seed is the giant sites' hash of that index. From then on it is a giant like every other: the scanner, the
map marker (once found), the story and the boss logic read its record ([GUARDIAN_GIANTS.md](GUARDIAN_GIANTS.md)). The anchor
lies `GuardianGiantBuilder.AnchorAboveGround` rows over the marker's floor; a landmark's quarter turn turns +z to −x and a
giant's facing +z to +x, so the turned facing is the template's minus the turns, and the anchor moves by the turned cell's
corner (`LandmarkGiants.Of`, pure, pinned cell for cell by `SpsHeadquartersTests`). Only a landmark proper carries giants
(`LandmarkInstance.RecordIndex`); the other kinds on the landmark stack refuse the marker in their own template checks.

`data/loot_tables.json` holds named tables: rolls of weighted entries with count ranges and a chance. Every draw is a
hash of the chest's own cell, never the stamp's random stream — a chest's content does not depend on what was rolled
before it. The older marker kinds (`loot`, `chest` in a settlement, `relic_cache` …) keep their hard-coded rolls: their
streams are in saved worlds.

## 3. The ruin pass (#3487)

`LandmarkGenerator.Build(template, seed, turns, content, surface)` reads the body into a voxel grid, turns it by
quarter turns, resolves the material tokens (`@wall` … follow the planet) and — for a ruin — runs `StructureRuiner`.
Every choice is a stateless function of seed, lane and cell (hashes and value noise), so the same seed gives the same
ruin and no step moves another. A giant of millions of cells takes up to seconds, so a world loaded while others play builds it
with `LandmarkGenerator.BuildInSlices` (a giant wreck: `GiantShipGenerator.BuildPlanetInSlices`), which stops after every slab of
the grid; `Build` is the same code run through. The steps:

1. **Crumbled patches** — in coherent patches of columns (2-D value noise) everything above a cut height falls: a
   tower loses one flank of its top.
2. **Erosion** — bites out of the walls (3-D value noise, so a hole is a hole) plus a light speckle, both rising with
   height. The first course above the ground stays.
3. **Collapse spots** — ragged shafts through roofs and floors (masonry) or a ball cut out of the frame (lattice).
   *Breaks* (revision 2, lattice only) follow — see below.
4. **Openings** — glass is smashed; a light becomes its switched-off twin (`<key>_off`) or is gone.
5. **Cave-ins** (profile `underground`) — stretches of a tunnel or cavern fill with rock, never within five rows of
   the ground row: the way in stays open.
6. **Settle** — whatever no longer hangs together with the ground comes down (a flood fill through faces and edges,
   so a stepped arch and a diagonal lattice member hold).
7. **Rubble and overgrowth** on the ground where something fell.

What stays: cells the author marked **keep** are never touched and hold what hangs on them; ladders and shaped pieces
are never eroded but fall with the wall that carried them; rows at and below the ground row are anchored. A **mounted
light** (a torch or lantern carrying the #2683 wall / floor / ceiling descriptor, §7) is a shaped cell, so it is never
eroded either — but the settle keeps a cell while any neighbour stands, so after the pass `LandmarkLights.DropUnheld`
(#3626) removes every mounted light whose holding block is gone (neither a block that holds a light nor, below the ground
row, the planet's rock): a wall torch falls with its wall, as the server's support rule (#2532) pops it in the living
world. A template without mounted lights is ruined byte for byte as before. A marker's
cell is never filled, and a marker whose floor fell comes down with it and rests on what is left. A ruin keeps only
the markers a visitor finds — chests, the classic loot markers, sounds and dens (and a civilization's `prop` markers,
#3641, whose props are placed after the pass, a guide tower's `sps_console` / `sps_lamp` / `sps_tank`, #3893, whose
blocks are placed after the pass too, and a fallen `guardian_giant`, #3986, whose body the stamp lays on the floor that is
left); residents, vendors, doors, rooms and pre-built circuits are gone.

**Air pockets** (#3640, civilization templates only). A cell of kind `air` is a cavity that stays air even under water —
a diving bell a player can breathe in (the writer's water mode, [CIVILIZATIONS.md](CIVILIZATIONS.md) §5). The pass leaves it
alone: it is a cavity and `LandmarkGenerator` marks it a keep cell, so no cave-in fills it and no rubble lands in it, the
overgrowth never grows into it (`StructureRuiner.Settle.cs`), a ruin zone's window keeps it an air pocket
(`StructureRuiner.Zones.cs`), and a prop is never placed into it. The blocks around it are the author's to keep — a diving
bell's walls and lid are `keep` cells in the shipped dwelling. A template without air cells is ruined byte for byte as before.

`StructureRuiner.Revision` is pinned with every placement: a stamped ruin is re-derived on later loads for its
markers, so a change of the pass needs a new revision that old records do not take. Since #3515 the record's `rev` is
read back and handed to `LandmarkGenerator.Build(…, ruin, revision)` (a record without `rev` replays as 1, a revision
the build does not know as the newest it knows); `StructureRuiner.Run` dispatches on it. Revision 1 is the pass above,
pinned by `StructureRuinerGoldenTests` and the landmark goldens.

**Revision 2 — the lattice breaks (generation 39).** A lattice's collapse balls rarely cut a member loose — a frame hangs
together through every deck and brace — so a lattice tower or bridge came out of revision 1 almost whole (2–7 % of the
Eifelnyde tower, under 1 % of the bridge). Revision 2 adds, right after the collapse spots, the **breaks**
(StructureRuiner.Breaks.cs): one to three thin planes (two or three cells, gently leaning, their faces frayed over three
cells) cut clean through the frame, never through a kept cell and never at or below the ground row; the settle then brings
down what no longer hangs on anything. A **tall** frame (at least 1.5 times as high above the ground row as its longest
side) is cut horizontally at 25–65 % of its height — its top falls; a **long** one (its longest side at least 1.5 times
its height and three times its other side) loses a section, 20–45 % of an unsupported run long, cut out between two planes
across the long axis — a run is a stretch of slices with no block on the ground row and no kept block (a span between two
pylons), picked with a weight of its length squared, so the main span breaks far more often than a short side span. A
compact frame has no breaks. In revision 2 a lattice whose ground row lies above the template's bottom (a bridge) also lays
no rubble on the ground row where nothing of the frame lies right below (no stone hanging in the air over the river).
Masonry, underground and hull build exactly what revision 1 builds. A FRESH landmark takes revision 2 on a world of
generation 39 and revision 1 on an older one (`LandmarkGenerator.RuinRevisionFor`), so an older world's new landmarks —
and their records — stay as that world's build stamped them; a record keeps the revision it pins. The plain
`StructureRuiner.Run` without a revision runs revision 1.

**Shared with the other ruins (#3515).** `RuinOptions` change what a caller builds, every field defaulting to the pass
above: `Overgrowth` / `OvergrowthBlock`, a weighted `RubblePalette`, `ErodeShaped` (column cylinders, arch ramps),
`StrengthAt` per column (`RuinOptions.SpareBox` spares a plot), `ProtectRowsUpTo`, a fixed `LightOffBlock`,
`Substitutions` (weathering after the openings: stone → moss stone, panel → rusted panel, empty target = gone) and
`Scorch` (a block and/or tint, one chance next to a breach, one elsewhere). Each new step draws on a lane of its own, so
none moves another. The profile `hull` (a wreck) has no ground: no crumbled patches, no height grading, no rubble, no
flora — erosion bites and collapse balls breach it anywhere, and what stays is what hangs on a kept cell, a protected
row or the largest piece left. Landmarks refuse `hull` and `crash` (`LandmarkRules.Profiles`; `AllProfiles` lists all
five). The marker filter and seating live in `RuinMarkerRules`; `VoxelGrid.Over` / `CopyOf` / `CopyTo` run the pass over
another generator's block, tint and shape arrays, `KeepWhere` / `KeepBox` mark kept cells. `FreezeWater` (#3609, its own
step right after the scorch marks) turns every `water` cell into `ice` with its tint and glow, kept cells included.

**Revision 3 — the giant wrecks (#3609, terrain generation 42).** Revision 3 (`StructureRuiner.GiantRevision`, the newest
revision for wrecks; `StructureRuiner.Revision`, what a fresh landmark takes before generation 64, stays 2) changes only the profiles `hull`
and `crash` — a landmark profile builds exactly what revision 2 builds. `crash` is new: a giant ship wreck lying on a
planet, the hull decay anchored on its buried keel (the rows up to the ground row) and its kept cells, with a rubble
palette and overgrowth only where the body has air. At revision 3 neither profile erodes cell by cell: the holes are
noise-shaped collapse balls that scale with the hull and take a share of its blocks, small bites at the edges of the
breaches, and — for a long hull — breaks into two or three sections; glass goes in patches, every light is switched off,
scorch lies in patches (a soot tint on a metal hull, crystal on an alien one), and in space every piece of at least 400
touching blocks stays. Details in [GIANT_SHIPS.md](GIANT_SHIPS.md) §4 (`StructureRuiner.Giant.cs`,
`StructureRuiner.GiantDecay.cs`). A record of a revision newer than the build knows runs the newest one it knows.

**Revision 4 — big bites (#4822, terrain generation 64).** `masonry`, `underground` and `lattice` lose whole connected pieces
instead of single stones, and the rubble lies in a few heaps; `hull` and `crash` build what revision 3 builds. A fresh landmark
or guide tower of such a world takes revision 4 (`RuinRevisionFor`) and pins `look=1`: its finer edges are planned on the
intact building and laid after the pass. See [WORLD_GENERATION.md](WORLD_GENERATION.md) §83 and
[STRUCTURE_LOOK.md](STRUCTURE_LOOK.md).

**Ruin zones (the school club's landmarks).** A template's `ruinZones` give parts of one landmark their own decay (the
lattice tower on the masonry pyramid). `LandmarkGenerator` turns the boxes with the structure and calls
`StructureRuiner.RunZoned` (StructureRuiner.Zones.cs) at the landmark's revision (revision 2 breaks a lattice zone the way
it breaks a whole lattice — the Eifelnyde's slender upper shaft loses its top): every zone in order runs the decay steps (1–5,
the cave-ins included) on a window of the grid that is exactly its box — its own heights, patches and spots, as if it were
the whole structure — with its profile, its strength and the instance seed mixed with its index, every cell of an earlier
zone kept; then the cells of no zone run the decay steps over the whole grid with the template's profile and strength, all
zone cells kept (so they fall exactly as without zones); then ONE settle, rubble and overgrowth over the whole grid, with
only the author's keep cells (what fell in a zone counts for the rubble of its column). A template without zones never
takes this path — its ruin is byte-identical to before. The editor's ruin preview runs the same `Build`.

## 4. The stamp (#3486, #3490)

`StampLandmarks` is one line of the structures boot stage, after everything that stands on the ground and before the
buried ruins — so the vaults, cubes, chests and unique sites stamped later keep clear (`OverlapsAnySettlement`; on terrain
generation 38+ the footprint registry, #3514, which also replaces the landmark's own reserved list — see
[FACTORIES_RUINS_AND_CLAIMING.md](FACTORIES_RUINS_AND_CLAIMING.md)).

- **Gate.** `WorldDescription.LandmarkGeneration` = 37 (the framework); `SchoolClubLandmarksGeneration` = 39 =
  `CurrentTerrainGeneration` (overlay storage, the span seat, fixed landmarks, another candidate, settable protection;
  the school club's templates carry `minTerrainGeneration: 39`, so a gen-37/38 world never rolls them). A server-side
  stamp: no chunk of any generation changes.
- **Where never.** An asteroid, an airless, gas or void world, the finale body; with `PlaceLandmarks` off; on a type
  with a structure whitelist unless it names `landmarks` — and then only landmarks whose `planetTypes` name that type
  (Soaniri, #3500).
- **Roll.** `LandmarkRolls`: a hash of seed and body below the `landmark` chance of `data/structure_types.json` (0.34; a set
  `ServerConfig.LandmarkChance` overrides it, #3517) × the structures frequency — about every third planet.
- **Pick, turn, seed.** One of the planet's candidates by weight (only those the body is four footprints around), a
  quarter turn and the instance seed, each a hash of its own.
- **Seat.** The guaranteed placement search (#586) with every pad and structure reserved. A landmark that only stands
  on the ground may stand in water on its piers; one with an underground part needs a flat or sloped dry seat.
- **Generation 39** (`WorldDescription.SchoolClubLandmarksGeneration`, GameServerLandmarkSeats.cs):
  - *Another candidate.* A pick that finds no seat gives way to another one (a fresh hash per try, up to four tries);
    an older world keeps its one pick.
  - *The span seat* (`seat: span`, a bridge). The template's ground row is its **deck row** — the banks' level: its ends
    rest on the banks there, the rows below it (piers, pylon feet) hang into the gap. (The shipped bridge sets it just
    under its trusses, five below the road, so the whole span hangs in the air and its lattice breaks can drop a section;
    an embankment and a short stair at each end take the road down to the bank.) The search draws spots around pad 0 (2000
    per orientation, clear of every reserved box) and takes the first where, on three lines along the long axis, the outer
    eighth at each end is dry ground (no water, sea ice or lava) within `SpanBankTolerance` (4) of the deck row — the mean
    of the two outermost banks —, between the ends the ground nowhere rises more than that above the deck row and nothing
    is lava, and ONE unbroken gap — columns that are, on all three lines, water whose surface lies at least two below the
    deck row or ground at least `SpanGapDepth` (12) below it — runs at least `SpanGapLength` long (40 blocks, or a sixth of
    the long axis when that is more, or its middle third when that is less) with its middle in the middle third; the pylons
    may stand in the water on their piles. (Until this was relaxed the whole middle third had to be gap: the bridge seated in
    about one of four boots and never on the river or island worlds.) The plan's quarter turn is tried first, then one more (the
    long axis the other way); the record pins the turn that stood. Seat `span` in the record. The writer carries no plinth
    into the gap (only where a foot rests on a bank) and carries every pier that reaches the template's bottom row down to
    the bed or the valley floor (at most 48). No spot → no seat, and the body takes another candidate.
  - *Fixed landmarks* (`fixedLandmarks` of a planet type: template keys; Soaniri: the castle and the singer statue;
    Toxica-Maxima: the two DISTRU plants, #4446 — a fixed template whose `minTerrainGeneration` is above the world's is
    left out, `FixedLandmarksHere`).
    Every body of the type carries each of them, always, instead of a rolled one (the roll is off for that type; packs,
    planet types, conditions and `pinOnly` are not asked) — each its own record (index = its position in the list), seed
    and turn (hashes of its key and the body) and seat; the footprint registry keeps the second clear of the first and of
    the Sounder sites and monuments stamped before. A key the pool does not hold is reported at load and skipped; a type
    whose keys none resolve rolls as before. A fixed template should name its type in `planetTypes` (or be `pinOnly`) so
    no other planet rolls it. A body that already carries records but none for one of its fixed indices (a crash between
    two stamps, or a content update that added one) plans that one on its next load, its seat clear of every player-built
    cell (`StampMissingFixedLandmarks`).
- **Given landmarks** (#3980, `GameServerGivenPlaces.cs`). A body may carry landmarks at **given seats** — a template, the
  footprint's centre column and quarter turn, optionally the ground row (`GivenSeat`), handed in through
  `GivenLandmarkSource` — by default the `landmark` places and the `complex` members of the body type's place list (#3981,
  `data/places/<type>.json`: template, longitude, latitude, turn; Earth's three pyramids of Giza and the SPS headquarters;
  see [MAP_PLANETS.md](MAP_PLANETS.md) §7). No roll, no search, no `PlaceLandmarks` switch: they are
  stamped first in the structures stage (`StampGivenPlaces`), the ground under them graded to the site height (seat
  `given`, the landmark's grade; a complex's members all to the one row of the whole complex), so every rolled structure
  keeps clear of them. Each is an ordinary landmark record at index
  1000 + its position among the list's landmarks (`PlaceRules.ListedLandmarks`; seed hashed from its key and the body), replayed on every load even
  when the list no longer names it; the rolled landmark and the admin's stamps keep the indices below 1000. A list may name
  only `pinOnly` templates (checked at load; the place-only guard test also holds that every `earth_*` template is named by
  a place). A map world runs this path on a save of any generation (`MapWorldRules.PipelineGeneration`). See
  [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §4. **Landmarks in a city** (#3983): a `city` place's `landmarks` stand on
  squares inside the metropolis ([MAP_PLANETS.md](MAP_PLANETS.md) §8) — given landmarks too, at the square's centre, the
  city's floor and the square's turn, stamped right after the city under record `1500 + 10 × city + position` and replayed
  with the other given landmarks.
- **Guard posts** (#3983): an intact landmark's `guard_post` markers are staffed like the G.D.S. city's — a G.D.S. guardian
  (role `guardian`, `NetNpc.Look = "gds_guard"`, no routine, no bed) at each (the G.D.S. tower of New York).
- **Pinned.** One placement record (`landmark`, index 0): the template key, the seat, and `turns`, `rev`, `seed` in
  its layout field. A body that was visited before, a roll that said no and a failed seat all record a skip.
- **Written once** (feature `landmark:<index>`), in one transaction:
  - *above the ground row* the monument rule — no foundation plate; a column that carries something is cleared from
    the ground row to its top and seated on a plinth (a pile every fourth column in water);
  - *below it* only the template's blocks and its **cavity** cells carved to air; an empty cell keeps the planet's
    rock. Beside every cavity that touches air, a liquid or loose ground a stone seals it (the buried ruin's rule) — never
    in another landmark's box (#3986): the parts of a complex placed side by side (the SPS headquarters) join their
    tunnels at their edges, and whichever part was stamped first decided that cell;
  - a crate block in every chest marker's cell that exists by its chance;
  - *a sunken civilization site* (`seat: seabed`, #3640, `WriteSunkenLandmark`) is written in the **water mode** instead:
    every empty cell at and below the water top is water, never air, its cavities are flooded, no stone seals them — only
    its air pockets stay air ([CIVILIZATIONS.md](CIVILIZATIONS.md) §5).

### Overlay storage (terrain generation 39)

On a world created at `WorldDescription.SchoolClubLandmarksGeneration` (39) the record's pin also says
`storage=overlay`, and the cells above are not written as a block edit each (a giant is half a million to four million
cells — every carrying column is cleared from its ground row to its top, so most of them are air). The stamp runs the very
same cell list (`WriteLandmarkCells`, through an `IStructureCellSink`) into a collecting sink that reads through to the
world — so a seal stone or a hidden stone decides on exactly what the cell-by-cell stamp saw — and stores the result as
ONE blob per placed landmark: `Shared/World/StructureOverlay` (cells grouped by canonical chunk, runs of consecutive local
indices with one block / dye / glow / shape, LEB128 varints, raw deflate, a format byte), table `structure_overlay`
(planet, key = the feature key `landmark:<index>`) in the SQLite, PostgreSQL (and its backup dump) and in-memory
repositories (and the browser's snapshot blob). A 200 × 100 × 200 hollow hall (3.9 million cells) is 82 000 runs and a
10 KB blob; the samples are well under 2 KB.

- **Applied on load.** A world reads all overlays of its body once (`StructureOverlayIndex`, in stamp order) and
  `ServerWorld.Store` applies a chunk's overlay cells to the generated chunk BEFORE its block edits: a mined stone, a
  placed block, a dug tunnel are ordinary edits on top and win — in a chunk with an overlay an edit always writes its
  dye, glow and shape, zeros included, so a plain block put over a stair or a dyed stone stays plain after a reload
  (a generated chunk has neither under an edit, so elsewhere the zero writes are skipped as before). A cell counts as built exactly where it differs from the
  generated chunk — where the cell-by-cell stamp would have written a row. Chunks already resident when a landmark is
  stamped get the cells at once (with `BlockSet` / `ShapedBlockReplaced`) and are re-streamed to the players who hold
  them; a cell that already carried a block edit (an admin's stamp over a build) gets a row with the landmark's cell, as
  the cell-by-cell stamp overwrote it — on a fresh body there is none.
- **Fluids.** Applying cells wakes no fluid, and neither did the stamp's `SetBlock`s (fluids wake on a player's edit);
  the seal stones are part of the overlay, so a tunnel is as dry as before.
- **The rest is unchanged.** Chests, their `GeneratedLoot` keys, emitters, dens and residents are re-derived from the
  record. A body whose only stamp is an overlay counts as materialised (`HasAnyBlockEdits`). A content update that shifts
  the block ids remaps the overlays' cells with the edits (`EnsureBlockPalette`). An overlay stored before a crash cut the
  feature mark short is never stamped again. Records without `storage=overlay` — every world below generation 39 — keep
  the cell-by-cell stamp byte for byte (`LandmarkOverlayWorldTests` compares both paths chunk by chunk). One exception:
  an admin's `/landmark` of a template made for a newer generation (`minTerrainGeneration` above the world's — the school
  club's giants) is pinned `storage=overlay` on any world (`LandmarkPlan.ForceOverlay`), so it never writes millions of
  rows.
- **Giant wrecks** (#3610) go through the same writer into the same storage, always: one overlay per wreck under its
  feature key `giant_wreck:<index>`, on every world and for an admin's hand stamp too — never a block edit per cell
  ([GIANT_SHIPS.md](GIANT_SHIPS.md) §5).

Ruins are not protected: what players mine stays mined (from generation 39 unless the template says `protected`, §5).

## 5. In the living world

- **Chests** — a one-time `salvage` container in the crate's cell (`GeneratedLoot`), content as its settings say.
- **Sound emitters** (#3494) — the client is sent the world's emitters on entry (`LandmarkList`, tag 335) and plays
  the three loudest, one per sound, on pooled voices: silent at the radius, a smooth swell, full within 12 % of it
  (`SoundEmitterMix`).
- **Dens** (#3495) — while a player is within the den's radius + 48 it brings its pack up to the count, one animal a
  second, keeps them within the radius and out of the far-creature prune; an animal that was killed or tamed is
  replaced after five minutes. A den only houses a species the world's roster already has — it never adds one.
- **Discovery** (#3496) — on everyone's map (type `landmark`) when a player on foot comes within 80 blocks
  (112 or 140 with Eagle Eyes, #4540); VEGA
  points the first one out once per player; a scan of any of its blocks reads as the landmark and is worth a relic's
  knowledge once per body and landmark (ledger `landmark:<body>:<key>`, its own group in the Codex).
- **Inhabited landmarks** (#3499) — `protected` and not a ruin: the box, down through the plinth, is read-only through
  `IsSettlementBlock`; profession posts and `vendor` / `npc` markers are staffed on every load and keep their post.
  That is the rule of the worlds below generation 39.
- **Protection, settable (generation 39).** Every whole template — a settlement, a station, a landmark, an underground
  structure, a generator entry — names its `protection`: `auto` (default) keeps its kind's own rule (an inhabited
  settlement and a station protected, a ruin and an underground structure open; a landmark protected while **intact**),
  `protected` and `open` overrule it. A protected box rides on the structure's own entry in the footprint registry
  (`StructureFootprints.GuardBox`, so the keep-clear checks see the same boxes as before) — a landmark from the plinth's
  (or the piles') foot to its top, a settlement from 48 under its floor, an underground structure from its floor to the
  surface — and ONE query, `IsProtectedStructureCell`, sits beside the station check at every protection site: mining,
  the area burst and the drills, placing (rule `structure`), blueprints, the construction guard, multi-cell forms, the
  blaster and the pump, the Crystal Net's bridges and pistons, fire, the Guardian's reward, the sound chambers, the NPC
  miners and gatherers. A player is told `@srv.protect.structure`; an admin passes. `open` switches a kind's own check off
  for that one structure (a station's hull; an intact settlement's box for what PLAYERS do — mining, the blaster, the
  pump, `IsSettlementGuardedForPlayers` — while fire, the villagers' and wilderness folk's work and the hunter sites still
  keep out through `IsSettlementBlock`); the old per-kind checks stay for their kinds.
  Residents no longer depend on protection: every **intact** landmark staffs its post markers (an open burger restaurant
  still has its vendor), and VEGA calls only a landmark with residents a house. GameServerStructureProtection.cs.
- **Admin** — `/landmark list`, `/landmark <key>` (cheats on: stamps one six blocks in front of the admin under the
  next record index, with a fresh seed each time), `/tp landmark [n]`.

## 6. Seeing it: streaming and the far silhouette

- **Streaming (#3489).** A near chunk column streams three chunks above the player, a far one its surface chunk plus
  one. A column that carries a landmark streams up to the landmark's top *in that column*, capped by the player's
  chunk sphere (the sent-set prune radius minus one): a chunk beyond it would be dropped and sent again every pass.
  The stone text tablets keep their own uncapped lift.
- **Far silhouette (#3497).** Beyond the streamed chunks a build is a height blob per 8- or 32-block cell. The server
  sends a coarse model of each landmark with the list (`LandmarkSilhouette`: one cell per 4³ blocks from the ground
  row up, filled from three solid blocks, a palette of block ids and dyes). The client meshes its skin
  (`LandmarkSilhouetteMesh`), colours it from the block atlas and draws it with the far terrain's shader; vertices
  marked `TEXCOORD0.x < 0` are cut by a sphere around the player (`_Sc_LandmarkClip`) instead of the column mask, so
  the top of a tower above the streamed sphere stays drawn. The far tiles leave a landmark's cells out.
- **From the overlay (generation 39).** A landmark stored as a structure overlay takes both the column tops of the lift
  and its silhouette (`LandmarkSilhouette.FromCells`, the same model `Build` makes of a layout with these blocks) from
  its overlay's cells — crates and hidden stones included.
- **Giant wrecks** (#3610) ride along: the lift lifts their columns, their silhouettes and emitters go out in the same
  `LandmarkList` after the landmarks' (`NetLandmark.Kind` = `giant_wreck`), and the far tiles leave their cells out.

Known limits: the model comes from the pinned layout, so a landmark players dismantled still shows whole from afar;
with the far view off it is drawn up to 512 blocks and only as far as the camera's far plane reaches.

## 7. Authoring

- **In the editor** (village editor, *Use as → Landmark*): the room is 256 blocks a side; the form sets ruin, profile,
  strength, conditions, the ground row, the seat (on the ground / a span), the ruin zones (a list with corners, profile
  and strength, drawn as wire boxes, set by two clicks with the palette's *Ruin zone* tool — `StructureEditor.Zones.cs`)
  and the **protection** picker (auto / protected / open — in every *Use as* form of a whole structure, not only
  landmarks; it replaced the old "inhabited" toggle, and a loaded legacy `protected: true` reads as *protected*); the
  *Stamping* panel lists protection, seat and zones (`StampStepsDescriber`); **Show as a ruin** runs the server's own pass with a seed and
  shows the result (nothing can be edited or saved while it shows); the palette has the **keep** brush, the **cavity**
  brush, the **sound** and **den** markers and the **settings** tool. Save writes the compact file to the user-content
  folder — the local server offers it to the next new world — and `landmark_exports/<key>/landmark.json`.
- **Into the game:** `python tools/merge_structure.py <landmark_exports/<key>>` writes `data/landmarks/<key>.json`
  (defaults stripped, `pinOnly` of an existing file kept).
- **By script:** the toolkit in `tools/landmarks/` ([README](../../tools/landmarks/README.md)) — a `Design` with
  cylinders, rings, domes, cones, arches and arcades, trusses, cables, stairs, pyramids, tunnels and caves, block
  letters, statues, mirroring, leaning and the marker helpers — writes the same compact format; one script per landmark
  (`tools/landmarks/<key>.py`), all of them and the three samples by `tools/gen_landmarks.py`. `preview.py` renders a
  template to a PNG (front, side, top, isometric, cut-away sections) without Unity. A generated landmark opens in the
  editor like any other.
- **Lights hang on what holds them** (#3626, #3627). `Design.write()` runs `mount_lights()` (`tools/landmarks/lightmount.py`,
  a mirror of `PropShapes`): every torch and lantern (lit or `_off`) without a shape gets the #2683 mount descriptor of the
  block that holds it — a **torch** on a wall first (the side with open room in front wins, then the faces in
  `ShapeCode.WallFaces` order), else the floor, never the ceiling; a **lantern** on the ceiling, else the floor it stands
  on, else a wall. "Holds a light" is `PropShapes.HoldsLight` (solid, no liquid, no slim walk-through prop); below the ground
  row an empty cell that is no cavity and no marker counts as the planet's rock (never for a giant ship, which also drifts in
  space). A light nothing holds keeps descriptor 0 and is printed as a warning for its script to fix (so is one buried on
  all six sides, which is mounted but seen by nobody); a light that already has a shape stays as authored. The client draws a mounted torch leaning out of its
  wall on a plate instead of the upright rosette that stood in front of the wall. The three released samples are written
  without the pass (`light_mounts = False` in `tools/gen_landmarks.py`), byte for byte as they shipped
  (`LandmarkLightMountTests`: every light of every other shipped landmark is mounted, a torch on a wall first, and its
  holding cell holds a light; the stamped layout keeps every mount, turned with the landmark).
- **New blocks** for the content: `mine_track`, `mine_cart`, `dripstone`, `burger_bun`, `burger_patty`,
  `burger_cheese` (#3498, save version 14). A stalagmite is a `dripstone` cone; hanging, the same cone with its up
  face turned down. The school club package adds `travertine`, `blackened_sandstone`, `verdigris_copper`,
  `burger_lettuce`, `burger_tomato`, `burger_bun_sesame` (#3483, save version 15). Every building material is made at
  the workbench (`data/recipes.json`), the #3498 ones included; `dripstone` stays a found material without a recipe
  (`MaterialEconomyTests.LandmarkBuildingMaterials_AreMadeAtTheWorkbench_DripstoneIsFoundOnly`).
- **The school club's eleven** (terrain generation 39; `SchoolClubLandmarkTests`, `SchoolClubSoaniriLandmarkTests`):

  | key | where | state |
  |---|---|---|
  | `leaning_tower`, `porta_nigra`, `portasseum`, `golden_bird_gate` | rolled, air | ruin (masonry, tuned so ~20–30 % falls: strengths 0.8 / 0.75 / 0.9 with the fallen side's zones at 1.0 and 0.95 / 0.5 with zones for the gate body (0.9) and both pavilions (1.0) — the 104-row bird would otherwise grade the low parts' decay by its own height; the bird's kept chain stands) |
  | `old_mine` | rolled, air | ruin (underground: shaft, three tunnel levels, dripstone caverns) |
  | `eifelnyde` | rolled, air | ruin, zones: pyramid masonry, tower lattice — revision 2 breaks the upper shaft (its top falls, ~25 % of the tower); kept: only the pyramid's inner stairs and the legs' stairs to the first platform |
  | `suspension_bridge` | rolled, air, `seat: span` | ruin (lattice) — the ground row lies under the trusses, so revision 2 drops a section of the main span |
  | `soundi_statue` | rolled, air | intact, protected |
  | `soaniri_castle` | fixed on `sounder_world` | ruin (zones: keep, rest); dens of Soundis |
  | `singer_statue` | fixed on `sounder_world` | intact, protected; a choir loop, radius 120; since #3660 a light-blue four-armed Sounder in a robe (same 100 × 141 × 100 box — a body that already stamped the old copper figure keeps it, landmarks are written once) |
  | `blocks_king` | rolled, air + inhabited | intact, protected; burger keeper inside |

  Sizes stay within 256 a side; the largest overlay blob is in the tens of KB.
- **The Blocks Restaurant** (terrain generation 52, #4216; `BlocksRestaurantLandmarkTests`): `blocks_restaurant` — a
  giant bag of fries, rolled on worlds with air and an inhabited settlement like `blocks_king` (the same weight),
  intact and protected, with a fries keeper and three `order_kiosk` trade machines in a closed order room. Its
  `minTerrainGeneration` is 52, and the generation gate (`GameServer.RemoveYoungerLandmarks`) runs before the weighted
  pick, so an older world picks among exactly the candidates it always had. The keepers of the two restaurants tease
  each other's food. Details in [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §6.
- **The DISTRU plants** (terrain generation 56, #4446; `DistruPlantsTests`): `distru_reactor_plant` (132 × 112 × 130:
  a fenced yard, the reactor hall with the DISTRU counter beside its sliding gate, the reactor vessel, a stair to the
  balcony and the glazed control room, the pipe bridge from its back door to a platform between two walk-in cooling
  towers, a ladder shaft down, four tanks and a striped chimney) and `distru_filter_plant` (124 × 80 × 90: a sign
  gantry, the control building with a ladder shaft to its fenced roof, three settling basins from dark green to clear,
  five scrubber towers with intake funnels and pipes bending into the ground). Both are the **fixed** landmarks of
  `toxica_maxima` (reactor record 0, filter record 1), name only that type in `planetTypes`, and carry
  `minTerrainGeneration` 56: `GameServer.FixedLandmarksHere` drops a fixed template younger than the world's pipeline
  generation, so a Toxica-Maxima of generation 55 or older has no fixed list and rolls its one landmark exactly as
  before (the two templates are removed from its pool by the same gate). Intact, protected, lit; existing blocks only,
  DISTRU yellow `#f2c81e` as trim. Residents: five and four `npc` markers with `look=distru_worker;job=distru_worker`
  and one `vendor theme=distru` in the reactor hall (the counter's assortment and its own blueprint list — `distru_suit`
  and `atom_blaster`, one a day in turn — in [ECONOMY.md](ECONOMY.md)). The crews' talk is the `distru_worker` dialog.
  Scripts `tools/landmarks/distru_*.py`, shared pieces in `_distru.py`.
- **The old SPS garage** (terrain generation 58, #4504; `SpsGarageLandmarkTests`): `sps_garage` (34 × 14 × 32) — a
  concrete lot with blue bay lines and two burnt-out black speeder wrecks, a gunmetal hall with a blue band, "SPS" over
  the gate and dead lamps, and a back room behind a kept wall whose one `chest` marker holds
  `items=guardian_speeder_plan:1;table=sps_garage` (the plan always, plus the garage's own loot table). An ordinary
  rolled landmark, but with weight 4 (four times the others, so about one planet with air in ten has one — the plan
  should be found; every other landmark gets a little rarer, ~3.4 % → ~2.6 % of those planets), `requires: ["atmosphere"]`, a `masonry` ruin of strength 0.25, protected;
  `minTerrainGeneration` 58 (`WorldDescription.SpsGarageGeneration`), so older worlds draw exactly what they drew before.
  Taking the plan from the chest teaches the hidden `guardian_speeder` blueprint — see
  [VEHICLE_WORKSHOP.md](VEHICLE_WORKSHOP.md) § "Vehicle kinds of their own". Script `tools/landmarks/sps_garage.py`.
- **Earth's twelve** (#3982, the Sol package): `data/landmarks/earth_*.json` — in the top folder with an `earth_` prefix,
  because the content loader reads `data/landmarks/*.json` only (no subfolders). Every one is `pinOnly` (no world rolls
  it; Earth's location list places them), needs an atmosphere and has `landmark.<key>.name` / `.desc`. Earth's cities
  are inhabited, so the city landmarks are intact (`ruin: never`), lit and `protection: protected`; only the pyramids
  are ruins — masonry at a low strength, every passage lined with kept stone (its torches kept too, so they still burn)
  and one gentle ruin zone (strength 0.05) round the passages. Eight scripts (`tools/landmarks/earth_*.py`, shared
  helpers in `_earth.py`; `gen_landmarks.py <template key>` writes one of a script's templates):

  | key | script | size (w × h × l) | inside |
  |---|---|---|---|
  | `earth_eiffel_tower` | `earth_lattice_tower.py` | 101 × 247 × 101 | glass lift tube with a spiral stair to three platforms (glass floor ring on the first), cyan light bands, antenna crown |
  | `earth_tokyo_tower` | `earth_lattice_tower.py` | 65 × 201 × 65 | orange-and-white lattice, the same tube and stair to a two-storey main deck and a top deck |
  | `earth_berlin_tv_tower` | `earth_needle_tower.py` | 40 × 201 × 40 | spiral stair up the shaft into the sphere (viewing deck and cafe floor), banded needle |
  | `earth_toronto_tower` | `earth_needle_tower.py` | 45 × 250 × 45 | three legs, hexagonal core with a spiral stair to the pod (glass floor ring, restaurant deck) and the sky pod |
  | `earth_brandenburg_gate` | `earth_gate.py` | 62 × 34 × 13 | five passages, guardhouses, a ladder in the west pier to the roof; copper chariot on the attic |
  | `earth_pyramid_great` | `earth_pyramid.py` | 231 × 146 × 238 | ruin: entrance stair, passage, queen's chamber, ascending passage, grand gallery, king's chamber |
  | `earth_pyramid_second` | `earth_pyramid.py` | 215 × 137 × 222 | ruin: casing cap on top, passage to the burial chamber |
  | `earth_pyramid_third` | `earth_pyramid.py` | 105 × 62 × 112 | ruin: pink granite lower courses, antechamber, burial chamber |
  | `earth_london_clock_tower` | `earth_clock_tower.py` | 19 × 98 × 19 | four lit dials, spiral stair through three floors to the clock room and belfry, ladder to the lantern |
  | `earth_sydney_opera` | `earth_shell_hall.py` | 110 × 65 × 165 | podium with a grand stair, shell groups (concert hall with stage, organ and tiers; theatre; restaurant) |
  | `earth_new_york_statue` | `earth_statue.py` | 60 × 94 × 60 | star terrace, pedestal with a spiral stair into the robe, ladder up the pylon to the crown platform |
  | `earth_rio_statue` | `earth_statue.py` | 35 × 40 × 35 | viewing terrace, a small room in the pedestal (stands on a hilltop) |
  | `earth_gds_tower` | `earth_gds_tower.py` | 44 × 194 × 44 | G.D.S. red with purple bands and windows; lobby with `guard_post` markers, trader floor (four `vendor`s), ladder core to the roof deck |

  The G.D.S. tower's 14 `guard_post` markers are the G.D.S. city's guardian posts; a landmark staffs post markers like
  any intact landmark (§5). Earth's place list places them (`data/places/sol_earth.json`: the pyramids as
  landmark places, the city landmarks as the cities' `landmarks` keys, stamped with the cities later; [MAP_PLANETS.md](MAP_PLANETS.md)
  §7), and `PlaceListTests` guards it: every place-only template is named by a place, and none of them is in a pool.
- **The SPS headquarters in the Amazon** (#3986, the Sol package): five pin-only templates that stand side by side and
  join through corridors at their edges — `tools/landmarks/earth_sps_hq.py` (the shared frame, palette and pieces in
  `_sps_hq.py`, the underground parts in `_sps_hq_below.py`). Earth's place list places them as ONE `complex` place
  (`sps_hq`, records 1003–1007 — [MAP_PLANETS.md](MAP_PLANETS.md) §7): five given places with the **same ground row Y**
  (the median ground under all five footprints together) and no turn, at these low corners of one complex frame (x east,
  z north; a given seat names the centre = corner + (width / 2, length / 2)). The complex's anchor (5.0 S 65.0 W) is the
  frame's centre (180, 135), so each member's offset is its corner − (180, 135):

  | key | corner (x, z) | size (w × h × l) | ground row | state | joins |
  |---|---|---|---|---|---|
  | `earth_sps_hq_main` | (0, 0) | 160 × 61 × 120 | 23 | ruin (masonry 0.45; lobby and map room gentler zones) | hangar (east wall, ground floor), servers (basement tunnel, north edge) |
  | `earth_sps_hq_hangar` | (160, 0) | 200 × 59 × 120 | 1 | ruin (masonry 0.3; the fallen east half of the roof 0.85, the three ships 0.12) | main (west wall), hall (north wall) |
  | `earth_sps_hq_servers` | (0, 120) | 150 × 63 × 150 | 59 (the top) | ruin (underground: cave-ins, never on the stairs or the joints) | main (level 1, south), core (level 3, east) |
  | `earth_sps_hq_core` | (150, 175) | 41 × 63 × 37 | 59 (the top) | intact, protected | servers (west) |
  | `earth_sps_hq_hall` | (200, 120) | 96 × 58 × 40 | 11 (the cellar under it) | intact, protected | hangar (south wall); the great gate opens west |

  Inside: the main building's two-storey lobby (a tree grown through it, the reception under big blue SPS letters),
  offices on every floor, a kept spiral stair to the roof, the map room with a wall map of the Earth (one glowing dot
  where the headquarters stand) and a kept stair down to the basement tunnel; the hangar's three small SPS ships (the ship
  toolkit, holed and overgrown), gantries, cranes, fuel tanks and the open hangar door; three levels of huge ancient
  server racks (6 × 16 × 6, in groups of three) with cable trays, consoles and kept stairs, a sinkhole from the jungle
  floor; the round chamber of the first CORE (its dead core pillar, dark screens, one faint blue lamp); the great hall as
  Justus described it (#4465): its great metal gate (24 × 30) destroyed — a ragged breach through the lintel, the posts torn
  and bent, both wings fallen flat on the floor (slab plates, one slewed across the other) amid rubble — a fallen
  three-eyed guardian giant (`guardian_giant`, never wakes; wings and rubble keep clear of its body), the broken glass
  sphere on a round pedestal (16 across, three rows, the blue band on its rim, steps toward the gate), and behind it a kept
  stair down into a cellar: a corridor and four destroyed server rooms (racks toppled and torn open, a few green status
  lights, torn cable trays, rubble, a few blue lamps, one `ruin_rich` chest). The script draws the hall with its floor on
  row 1 and lifts it by `HALL_LIFT` rows so the cellar fits under it (its ground row in `PLACES` is 11); like every
  landmark the new hall reaches only worlds that stamp the headquarters for the first time — an Earth already stamped
  keeps its stored hall. The CORE chamber is a template of its own so that it can be protected while the server halls stay an open
  ruin. New blocks (save version 19): `server_rack`, `server_rack_lit`, `cable_tray`, `core_pillar`.

## 8. Key files

| Area | Files |
|---|---|
| Template, rules, settings, loot | `Shared/Definitions/StructureTemplate.cs`, `LandmarkRules.cs`, `MarkerSettings.cs`, `LootTable.cs`; `Shared/Content/TemplateBody.cs`, `StructureCatalog.cs`, `GameContent.Landmarks.cs`, `ContentLoader.cs` |
| Build and ruin | `WorldGeneration/LandmarkGenerator.cs`, `StructureRuiner*.cs`, `RuinOptions.cs`, `RuinMarkers.cs`, `VoxelGrid.cs`, `LandmarkSilhouette.cs`, `LandmarkLights.cs` (mounted lights fall with their holder) |
| Server | `GameServer/GameServerLandmarks.cs` (roll, pick, seat, record), `…LandmarkStamp.cs`, `…LandmarkGiants.cs` (fallen giants in a template, #3986; `WorldGeneration/LandmarkGiants.cs`), `…LandmarkLife.cs` (markers, chests), `…LandmarkWorld.cs` (emitters, dens, discovery, the client's list), `…LandmarkResidents.cs`, `…LandmarkStream.cs`, `…LandmarkAdmin.cs`, `…LandmarkOverlay.cs` (overlay storage), `ServerWorld.Overlays.cs`, `StructureOverlayIndex.cs`, `…LandmarkSeats.cs` (fixed landmarks, the span seat), `GameServerStructureProtection.cs` + `StructureFootprints.cs` (protection) |
| Overlay storage | `Shared/World/StructureOverlay.cs`, `StructureOverlayBuilder.cs`; `Persistence/*WorldRepository.Overlays.cs` (table `structure_overlay`) |
| Wire | `Networking/Messages/LandmarkMessages.cs` (tag 335) |
| Client | `Client.Core/Audio/SoundEmitterMix.cs`, `Client.Core/LandmarkSilhouetteMesh.cs`; `SoundEmitterView.cs`, `LandmarkSilhouetteView.cs`, `Shaders/FarTerrain.shader`, `WorldMap.cs`, `WikiUI.cs` |
| Editor | `StructureEditor.Landmark.cs`, `StructureEditor.Zones.cs`, `EditorMarkerPanel.cs`; `Client.Core/StampStepsDescriber.cs`, `StructureStampRules.cs` |
| Data and tools | `data/landmarks/*.json` (Earth's: `earth_*.json`), `data/loot_tables.json`, `tools/gen_landmarks.py`, `tools/landmarks/*.py` (`lightmount.py`: the light-mount pass; `_earth.py` + `earth_*.py`: Earth's landmarks), `tools/merge_structure.py` |
| Tests | `LandmarkTemplateTests`, `StructureRuinerTests` (+ `…GoldenTests`, `…OptionTests`, `…HullTests`, `…CrashTests` for revision 3), `LandmarkStampTests`, `LandmarkWorldTests`, `LandmarkClientTests`, `LandmarkOverlayWorldTests`, `StructureOverlayTests`, `StructureRuinerZoneTests`, `LandmarkSchoolClubTests` (span, fixed), `StructureProtectionTests`, `LandmarkLightMountTests`, `SpsHeadquartersTests` (the SPS headquarters, the giant marker) |
