# Living NPCs — residents, routines, pathfinding, jobs

Epic #1851 (issues #1865–#1869). Every settlement NPC, station crew member and base resident used to stand on one
point with a 1.6-block leash. They now live a day: work, an evening seat, a bed at night, a route between them,
and — at a player's base — a job. This page is the map of that code.

## 1. Local time (`GameServerWeather.cs`)

`LocalDayFraction(pos)` mirrors the client's `GameBootstrap.LocalTimeOfDay`: the world clock plus
`X / Circumference`. A void world (station deck, ship cabin) has no longitude — the world clock is the local clock.
`IsNightAt` / `IsDawnOrDuskAt` use the client's sunrise/sunset (0.25 / 0.75). Everything that reacts to night asks
the position: creature activity (`SpeciesActive(species, pos)`), VEGA's night tips, the NPC routine, and since #4849 the
temperature (`CurrentTemperature(weather, pos)`; on a spacewalk the position is no longitude, `SunDayFraction` takes the
world clock there).

Two things set a world's clock: `/settime` and the slept-through night (#4848, §6a), both through `MoveLocalClock`. The
shared system clock and the played seconds never jump, so nothing that runs on them does.

Test seams: `LocalDayFractionForTest(x)`, `SetLocalDayFractionForTest(fraction, x)` — pin the local clock at the
place under test instead of the world clock.

## 2. Base index (`GameServerBaseIndex.cs`)

One cached `BaseIndex` per base: bed heads, seats (chair/bench shapes), trading posts, mission boards, crates, workbenches,
forges, crops, hydro trays, saplings, sentry posts.

- **Read from the block-edit store**, not the voxels: `IWorldRepository.ListBlockEditsMatching(planet, box, blocks,
  shapeIndices, limit)` (Sqlite, PostgreSQL, Memory). Every indexed thing was placed by a player, so one filtered query
  replaces a voxel scan of up to 385 × 65 × 385 cells. The box is the base's `BaseWallReach` (±48 … ±192, the walls box
  itself) × ±32 — #3210: it was capped at ±96, so a bed or post between 96 and 192 blocks out stood inside the walled yard
  but was never indexed. The store query is no wider than the one `BaseWallReach` already makes over the same box.
- **Inside only** (`BaseCellInside`): the 17³ core zone; or, beside the thing on its floor level, the walled yard
  (`InWalledBaseArea`); or, from the air above it, a sealed base room (`InSealedBaseRoom`) or a closed room
  (`InClosedRoom`: a 6-connected flood that stops at walls, the roof and every door, ≤ 4096 cells, ≤ 24 blocks).
- **Never a village's own** (#2728): the store also holds the settlement stamps' cells (written without an owner), so a
  base whose zone took a village in used to count the huts' beds (residents for beds the villagers sleep in, an early
  "base full"), their posts as jobs and their machines toward the founding. `ClassifyBaseIndexCell`, `BaseMachinesInside`
  and `CountBaseMachines` skip every cell `IsSettlementProtected` guards — an intact settlement's box, a lodge, the
  intercity line — except what a player built there (#2727, `IsPlayerBuiltInSettlement`: not a layout cell, above the
  foundation row, a player's edit row — the store cannot tell a placement from a paint stroke, so `HandlePaintBlock` writes
  a stroke on a settlement-protected block without the painter as editor). Asked before the bulkhead rule, so a village bed
  that counted before stops counting.
- A bed counts once: the head (or a legacy one-cell bed), never the foot.
- **A leak never evicts a resident** (#2653, the bulkhead rule): whatever counted as inside once keeps counting while the
  same block stands at that cell within the base's reach (`BaseIndex.StickyInside`, cell → block, carried from rebuild to
  rebuild). A hole in a bedroom wall takes the room's air, not its sleeper. RAM only; the residents' saved beds and posts
  (§3) seed it on a base's first rebuild of a run (`StickyAnyBlock`: whatever indexed block stands there), so a leak that
  happened while the server was down evicts nobody either.
- **Provisional while unloaded.** The walled-yard and closed-room tests read only loaded chunks — an unloaded room reads as
  open. `BaseIndex.BuiltLoaded` records whether the core's chunk and the chunks of the residents' saved beds and posts were
  loaded at the build (`BaseAreaLoaded`); a dedicated server scans its bases before anybody walked there. An index built
  without them is provisional (§3 keeps the jobs it cannot judge) and is rebuilt as soon as the area is loaded — a chunk
  load changes no block, so nothing else would mark it dirty — together with the walled-yard fill (`MarkBaseWallsDirty`).
- **The yard can answer late** (#3209): the walled-yard fill of a big base runs over several ticks, and a level that
  never finished a fill reads open meanwhile — so a bed in the open yard of a level nobody asked about before may miss
  one rebuild. A finished fill that changed the yard marks the index dirty, so the next scan counts it; what counted
  before keeps counting meanwhile (the bulkhead rule above), and a refill answers from the last finished fill — open
  outside that fill's box (a box that just grew is open in its new strip, never walled). A build that read a level whose
  refill was still running (`BaseCellInside(…, out settled)`) counts by it for now but writes nothing of it into
  `StickyInside`, and is rebuilt after the next finished fill of the base (`BaseIndex.WallsPending`): only a settled
  answer may become durable.
- Dirty on any `BlockSet` within the base's reach (`MarkBaseIndexDirty`) and when the reach grows (`GrowBaseWallReach` —
  the block-set event fires first and measured against the old box), rebuilt lazily by the base-life scan, dropped with
  the base (`ForgetBaseIndex`). RAM only.

## 3. Residents (`GameServerBaseLife.cs`)

- `_baseResidents[baseId]` = slots with their NPC ids on the base's world. Desired count =
  `min(32, 1 + beds)` once the first settler earned the base (`BaseResidentCap`: five until #2775 raised it to the city
  tier of `GameServerSettlementResidents.ResidentCap` — a player with 24 beds wanted as many residents as beds); a
  founded base keeps its settler (slot 0 is saved with the plan, so a machine mined or a reload never sends it away).
- **The scan (#2718):** `TickBaseLife` runs inside the per-world tick loop (one `Guard` per occupied world), with a
  per-world timer and round-robin cursor (`_nextBaseLifeAt` / `_baseLifeCursor`, keyed by location id): one base of a
  world every `BaseLifeScanInterval` (10 s), and at most one scan per server tick across all worlds
  (`_baseLifeScannedAt`) — a second world due in the same tick goes next tick. It used to run once after the loop and
  only ever saw the last-ticked world, so on a server with two occupied worlds the other world's bases never got
  residents.
- **Founding (#2677, `BaseEarnsFirstSettler`):** one bed inside the base (the index's `BedHeads`), or
  `BaseSettlerMachineCount` (3) machines inside it (`BaseMachinesInside`) — block category `machine`, the core excluded,
  beds included. The 17³ core zone is counted from the voxels (`CountBaseMachines`, as before); beyond it one block-edit
  store query over the index box (`BaseIndexEdits`, at most 256 rows, stopping at the third) finds the machines and
  judges each by the beds' inside rule (`BaseCellInside`) from the first free cell above it or beside it on its level
  (`MachineCellInside` — a machine is often stacked or under a shelf). Cached on the index (`FoundingMachines`) until its
  next rebuild; a founded base never asks. Since one bed founds a base, that bed brings two people (the founder and its
  own resident).
- **A player's own bed (#4744, `OwnBedSystem`):** setting the respawn point at a bed of an own or allied base claims it.
  The claim is the optional field `PlayerState.CustomSpawnBed` (the head cell as `"x,y,z"`, on `CustomSpawnBodyId`), so an
  old save has none until the bed is used again. `ClassifyBaseIndexCell` leaves a claimed bed out of `BedHeads` — with it
  go the count, the founding rule and the free beds. A claim is read from all stored players once, so it holds while its
  owner is offline. It ends when the respawn point moves (another bed, a heal tank, a crew bunk) or when the block is no bed
  any more (`OnFurnitureCellSet`). A friend's claim counts only while the alliance or the crew lasts (`RefreshBasesFor`
  recounts); after that it ends as soon as the base's owner or an ally uses the bed. A bed has one owner; a second player gets
  the respawn point only. The resident who slept there looks for a bed first and is not the one who moves out while somebody
  else sleeps rough (`NextToLeave`).
- **What a placed bed did (#2679, `OnBaseBedPlaced`, from the placement path):** a bed within the reach of a base its
  placer owns or is allied with — not aboard a parked ship, not on a station — rescans that base at once and tells the
  placer, resolved on the server in their language (two numbers do not fit one `@srv.*:arg` token):
  `srv.base.bed_counts` (residents n/32), `bed_founds` (the base had nobody; the first settlers move in),
  `bed_full` (1 + beds > 32), `bed_outside` / `bed_outside_no_settler` (not in the index; the second while nobody lives
  there). The core's readout shows the count too: `NetBase.Residents` / `ResidentCap` (the saved plan's size;
  `BroadcastBasesOn` when it changes), drawn by `HudUi.BaseAirPrompt` (`ui.base.residents`) only when the cap is sent.
- The founding settler's news (#2715) adds the bed rule: the radio call appends `npc.call.settler_beds`, the VEGA relay
  uses `vega.news.settler_first` (`{2}` = the cap); later residents keep `npc.call.settler` / `vega.news.settler`. A
  resident who moves out because their bed no longer counts is told to the owner (`@srv.base.resident_left:<name>`,
  `TellResidentMovedOut`; the founder never leaves).
- **Pinned identities (#2716).** Slot 0's seed and memory key are minted as `base-settler:<id>` / `base_<id>:settler`,
  slot *n*'s as `base-settler:<id>:<n>` / `base_<id>#<n>:settler` (`BaseResidentSeed`, `BaseResidentIdKey`). Base ids
  are load-order numbers (`LoadAllBases`, no ORDER BY): they shift after a restart once an older core is gone. So each
  plan record pins its person — `Seed` (look and name), `Key` (memory key) and `Face` (the client face seed of its first
  spawn, sent as `NetNpc.FaceVariant`) — when the resident moves in (`PinResidentIdentity`), and records from before
  the pin are pinned at load from that load's ids (`PinBaseResidentIdentities`, at the end of `LoadAllBases`). A
  resident who leaves — moved out for want of a bed, or swept with a dissolved base — goes to
  `WorldMetadata.RetiredBaseResidents` (base core-cell key, slot, seed, key, face; the newest 256, `RetireResident`):
  the same slot of the same base filling again (a rebuilt bed, a core put back on its cell) brings that person back,
  and a key a standing plan pins or a departed resident had is never minted again (`ResidentKeyTaken`) — the id part
  becomes `<id>~<n>`. A base dissolved before the pin existed left nothing to remember. A new plan goes into
  `_meta.BaseResidents` right after the pins, before the spawns, so every key reader of that first scan finds them.
  Every reader goes through the plan: `BaseResidentKey(base, slot)`, `BaseResidentKeyOf(npc)` (`NpcKeyForNpc`, the trade
  and board-mission memory), `IsOwnBaseResidentKey` (looked up, never parsed), the rename and the pre-#1262 migration.
  The key is the **person**; the relationship's `Role` follows the job.
- **Who lives here (#2717).** E at the own core sends `RequestBaseResidentsIntent` (NetCodec 302, served while paused);
  the server answers `BaseResidentList` (303): per plan record the name (the live NPC's, else the owner's memory),
  role key (`ResidentNameKey`), activity (`ResidentListActivityKey`: asleep in bed, the nameplate activity, else the
  routine phase), `Here`, compass direction (`DirectionKey`) and horizontal distance from the core, `HasBed`, `Founder`;
  plus the beds and the cap. `BaseResidentText` (Client.Core) words it; `BeaconLabelUi.OpenBase` shows it under the
  rename field, in a scroll list since #2775 (up to 32 people no longer fit the panel). No protocol bump: an older peer
  drops the unknown tags.
- **Beds and jobs belong to someone (#2656).** Who lives at a base is its *plan*, `WorldMetadata.BaseResidents[key]` —
  slot → bed head cell (`"x,y,z"`, empty = sleeps rough), job and the job's post cell (`Post`, `BaseJobPost`: the
  trading post, board, workbench, profession post, first crop or sentry post; empty for a guard on a walled round) — keyed
  by `BaseBoardKey` (the core cell, never the
  load-order base id). `UpdateBaseResidents` reads it, brings it in step and writes it back (`_repo.SaveMetadata`) only
  when it changed, so a reload or a return to the planet respawns the same people in the same beds at the same jobs.
  Additive JSON, no save bump; a dissolved base's entry is pruned by `SweepDissolvedBaseResidents`. Per scan:
  1. a resident whose bed is no longer in the index *lost it in this scan*;
  2. count unchanged (`min(32, 1 + beds)` once founded, players' own beds aside — a plan with slot 0 is founded). The surplus moves out: first a
     resident who lost the bed in this scan, else the bedless resident with the highest slot, never slot 0;
  3. whoever is missing moves in at the **lowest free slot** (look, name and memory follow from the slot — a rebuilt
     bed brings back the same person — and are pinned in the record from then on);
  4. `AssignBaseJobs`: a job stays with its resident while its post stands; a job nobody holds goes (priority order:
     vendor, quartermaster, professions, guard, gardener, craftsman) to the jobless resident with the lowest slot —
     a new post never takes anyone off their job. On a provisional index (§2) nobody gets a new job and a held job
     without a post cell (the guard's round) stays; a job with a post cell is judged as always — the cell is sticky
     while its block stands, so a missing post really went;
  5. `AssignBaseBeds`: beds stay with their sleeper; free beds go to the bedless — those who lost theirs in this scan
     first (remove + place between two scans keeps the sleeper), then the longest-bedless (`BedlessSince`), then by
     slot — each taking the best bed for its work spot (`BaseJobAnchor`, the ranking of §6a). A bed another NPC of the
     world holds is not free.
- `AssignBaseResidents` applies the plan in slot order: the job (`ApplyResidentJob`), the bed and a resting spot beside it
  (`BedSideSpot`) or near the core (`ResidentHomeNear`), the evening seat — kept while it stands inside the base, else
  the nearest free one within 10 of the resting spot — the work spot (`ResidentWorkSpot`) and the post markers
  (`RefreshBaseMarkers`).
- **The switch (#4901, `GameServerBaseResidentSwitch.cs`).** One per base, kept with the core's store
  (`BaseYieldStore.ResidentsOff`, false in every older save). Off: the scan ends after the index, the base's residents and its
  post markers go at once, and the saved plan stays untouched but counts nobody — `BaseResidentCount` is 0, so the yield has no
  helpers, the room of the owner's other bases on the world grows (#2996), and the readouts say so. On: the next scan reads the
  same plan, so the same people are back in their beds and jobs without a move-in call. The owner switches at the core screen:
  `YieldIntent.ActionResidents` + `ResidentsOn`, answered by a `BaseResidentList` (`CanSwitch`, `SwitchedOff`) and the
  `YieldStatus`. Tests: `BaseResidentSwitchTests`.

## 4. Posts at home (`GameServerBasePosts.cs`)

`WorldState.BaseMarkers` holds `(BaseId, "vendor"|"mission_board", pos)` for posts that have a resident with that job.
`NearBaseVendor` joins `MarketAvailable` and `VendorThemeAt`; `NearBaseMissionBoard` gates `home_<hash>_…`
missions (`IsBaseMission`, coined by `StockBoard` / `EnsureBaseWindow` with the core cell as the board key —
base ids are load order). Placing or mining a post rescans its base at once (`OnBasePostChanged`) and tells the
builder why a post is not staffed (`srv.base.post_*`, `BasePostStateText`); #3087: opening the Missions tab within
reach of a board block nobody staffs says the same (`HandleRequestMissions`).

- **A staffed base board is a mission board everywhere (#3090).** `AtAnyMissionBoard` counts it (and the own ship's
  board, #3087), so the jobs offered at "any" board — the stand-alone `supply_cables`, the `homestead_guard` chain — are
  offered and taken there. Board-surface chain steps and stand-alone board jobs are placed by `PlaceKeyFor`/`BoardPlaceKey`:
  the settlement or station the player is in, else the base board's place key (`BaseBoardPlace`, `home_<hash>`, the
  jobs' prefix without the underscore) or the ship board's (`shipboard_<hash>`); a dialogue or radio step keeps
  `CurrentPlaceKey`. A step taken at a base board is remembered by the base's quartermaster resident, one taken at the
  ship's board by nobody (`ChainStepTakenAtHomeBoard`).
- **The mission board in the own ship (#3087, `GameServerShipBoard.cs`).** No quartermaster: a `mission_board` cell of
  the player's own parked ship (landed, or the walkable interior in space; never while flying or visiting) takes and
  hands in jobs within `InteractionReach.MissionBoard` (4 m, the client's prompt reach too) and lists them while the
  player is aboard. Its jobs are keyed by the player id (`ShipBoardKey` → `shipboard_<hash>_<slot>`, deliveries only,
  `BoardSlotKind.ShipCargo`, no giver name; #3180: the radio orders' stories of `data/board_stories.json`, place `ship`,
  with `mission.ship.gather.*` as the fallback), travel with the player and are coined back on
  every world entry (`RebuildHeldShipBoardJobs`); no NPC memory, no turn-in radio call. A board built into a ship says
  so (`srv.ship.board_ready`), a trading or profession post says it is decoration there (`srv.ship.post_decor`,
  `NoteShipPost` from `NoteShipDecor`).

## 5. Pathfinding (`NpcGridPath.cs` in Shared, `GameServerNpcPathing.cs`)

- `NpcGridPath.Find`: A* over feet cells (standable = floor + two free cells), four horizontal moves with dy ∈
  {0, +1, −1, −2}, doors a little dearer, goal reached beside it; box ±64 × ±8, 5000 expansions (±48 / 3000 before #3207). Pure and
  unit-tested (`NpcGridPathTests`).
  - **Steps (#2678):** a one-block step up or down needs only its landing to be standable — what the walk checks too
    (`MoveNpcs` lifts the body the moment its centre crosses into the new column and sweeps only that column). The old
    rule wanted a third free cell above the *lower* step's column, so the usual player staircase — one-block steps in a
    three-high room, the ceiling hole open above the upper steps only — was a wall to every NPC. The capsule's edge
    brushes the hole's rim while crossing; that brief overlap is accepted. A drop of two still needs the column it walks
    out over to be open at its old height. Stairs and slabs are full blocks to stand on (`NpcFooting.Floor`).
  - **Base residents** (`npc.BaseId > 0`) search `BasePathLimitsFor` (#3210): a base stacks storeys — a bed 12 above the
    core was out of ±8 — and spans its walls reach (up to ±192, the index box). The box around the start reaches the far
    side of the index box from wherever the resident stands: horizontally the reach plus the start's distance from the
    core, vertically ±32 plus the start's height above or below the core — never less than the station's (96, 16). The
    box costs nothing by itself; the expansion budget bounds a search and grows with the reach, 8000 per 96 blocks
    (16 000 at the cap), one search per tick at most. Every other planet NPC keeps the default. **Ladders are out of
    scope** — residents take stairs; the manual says so.
- `SetNpcGoal` → `RequestNpcPath` queues the NPC; `TickNpcPaths` runs **one** search per tick on `GetBlockIfLoaded`
  reads. On a player station a node must be in a sealed pocket or a doorway (the crew never routes through vacuum).
- `NpcGridPath.Smooth` (#2669) pulls every level stretch of the route straight: from each kept waypoint to the farthest
  later cell of the same level a strip `SmoothHalfWidth` (0.45, the arrival radius) to each side reaches in a straight
  line — every cell it touches standable, both cells beside a grid corner, doors only passed along their own row or
  column. The first leg stays the move to the start cell's neighbour (the NPC stands anywhere in its own cell), and
  steps stay exactly the search's moves. A route that got stuck once is followed by a plain `Simplify` route (the safe fallback).
- `MoveNpcs` → `GoalStep`: follows waypoints (`Seek`, arrival radius 0.45, goal 0.4), re-routes after 4 s without
  progress, and after 3 failed routes calls `TeleportNpcToGoalIfUnseen`. Walkers skip NPC separation (no doorway
  shoving).
- **The unseen fallback (#2680):** a player within 24 blocks of the NPC or the goal stops the move only while they
  **could see** either (`PlayerSeesUnseenMove`): a voxel line from the eyes (feet + 1.5) to the chest (+0.9) or the head
  (+1.6) of the NPC and of the goal, sampled every 0.2 blocks on no-load reads. Facing does not matter. Only an opaque
  full block hides (`BlocksUnseenSight`); everything else is erred towards "seen" — air and unloaded chunks, the blocks
  the client draws see-through (`UnseenMoveSeeThroughKeys`, a mirror of `ChunkMesher.IsTransparentSlow`: glass,
  force fields, water, gas, fire, …), fluids, walk-through props and leaves, every shaped block (slab, stair, fence,
  furniture) and doorways (a door is air in the block grid, open or shut). So the player on the floor above or behind
  a wall no longer keeps a resident downstairs forever; the player in the same open room still does. Test seams:
  `PlayerSeesUnseenMoveForTest`, `NpcUnseenMovesForTest`.
- Doors: `TickDoors` adds walking NPCs to the slide/energy door targets; a walker blocked by a shut hinge/wood door
  calls `OpenDoorForNpc`, which sets `ServerDoor.NpcHeldUntil` — the door closes once that passed and nobody stands
  in the gap. A player's toggle clears the hold.
- `MarkNpcPathsDirty` drops routes next to a changed block.
- **Furniture is no floor, a rug is no wall** (`NpcFooting.cs` in Shared, `GameServerNpcFooting.cs`, #1895). The walk
  reads each colliding cell's form as well as its block. `NpcFootings.Of(key, descriptor)` returns one of four footings:
  - `NoFloor` — the table, chair, bench, bed-half, fence and pot forms on any material, the furniture and device keys
    in `NoFloorBlocks`, and a plate hung on a wall. A wall to the body, never under the feet.
  - `FloorPlate` — a sheet or panel lying on the floor. Walked through; carries the feet in its own cell.
  - `CeilingPlate` — a hung plate. Walked through.
  - `Floor` — everything else, slabs, stairs, the hydroponics tray, cores and pipes included.

  The route (`NpcStandableAt`, `Free`) and the stroll probe (`TryNpcGroundFeetYAt`) read without loading
  (`ServerWorld.GetShapeIfLoaded`). The movement sweep (`BlockedByWorld`) and `StandableSpot` use `NpcBodyBlockedAt`.
  Creatures, bandits and enemies keep `StandableAt`. `SeatApproach` tries the chair's sides after its front: the
  furnisher turns every backrest away from the table, so the front is the table. Tests: `NpcFootingTests`.

## 6. The routine (`GameServerNpcRoutine.cs`)

`TickNpcRoutine` (before the path search) looks at each `RoutineEnabled` NPC in a player's area of interest every
2 s. Phases by local time: night ≥ 0.78 or < 0.22, evening ≥ 0.68, else day. The guard inverts it (on duty evening
and night, asleep by day).

Those are a base resident's hours. A **villager** and a **kit station's crew member** keep their own
(`RoutineHoursOf`, the lively places): the evening begins between 0.62 and 0.66, the night between 0.80 and 0.86, the
morning between 0.20 and 0.24 — a stable draw per person, so a place sits together for a while and its streets empty one
by one. A child's evening and night begin earlier still (0.57 / 0.71). A village innkeeper works through the evening; a
town's night watch is on its round from the evening through the night and asleep until noon. By day a villager without
a post goes on errand rounds and a child plays — see [LIVELY_PLACES.md](LIVELY_PLACES.md) §4–§6 — or sits in school (§6b).
Now and then one of them has a cold and stays at home (§6c).

| Phase | Goal | On arrival |
|---|---|---|
| Day | `Work` (a post, bench, garden, patrol — or the spawn spot) | idle with the work leash |
| Evening | the spot in front of `Seat` | `SitDown` → `Pose = 1` |
| Night | the spot beside `Bed` | `LieDown` → `Pose = 2` (position mid-bed, facing foot → head) |
| Festival (#2604, §15) | the attendee's ring spot around the village square | stand still, face the square |
| NightRound (#4741, [POLICE.md](POLICE.md) §3) | the stops of the night watch's round (a police officer or a repaired Guardian) | stand a moment, then on |
| Sick (§6c) | the spot in front of a chair in its own room, or beside `Bed` | `Pose = 1` or `2`, until bedtime |

No seat / no bed → the resting spot, `ActivityKey = npc.activity.resting`. `StandUp` puts the NPC back on the
approach spot. Beds and seats come from the shared assignment (§6a); guardians and visiting traders keep
`RoutineEnabled = false`. A sleeper answers a talk with `npc.greet.sleepy`. While a player talks with an NPC (§16) its
routine and job wait — at most 60 s per talk.

## 6a. Beds that belong to someone (`GameServerNpcBeds.cs`, #2655)

One assignment for every NPC with a routine (Marcel 2026-10, epic #2649):

- **Keep what you have.** `ServerNpc.Bed` / `Seat` are the claims; they stay while the block stands. A bed built
  elsewhere never moves anybody. All writes go through `SetNpcBed` / `SetNpcSeat`.
- **Event-driven.** `OnFurnitureCellSet` is a `ServerWorld.BlockSet` subscriber (registered beside the other per-world
  caches in `WireWorldEvents`). Per world (`FurnitureLedger`, by location id) it keeps a claims map (canonical cell → NPC,
  rebuilt from the NPCs every routine pass and kept current by the setters) and a furniture *generation*. A claimed bed or
  seat that is gone is released at once (`ReleaseNpcBed`: bedless from now — `BedlessSince = uptime` — `FurnitureGen = 0`,
  and the phase is re-thought, so a sleeper gets up out of a broken bed); a bed head or seat that appears bumps the
  generation (a bed also `BedGeneration`).
- **Looking again.** `ServerNpc.FurnitureGen` replaced the one-shot `FurnitureScanned`: an NPC without a bed or a seat
  whose generation is older than the world's looks again (`RunFurnitureSearches`, from `TickNpcRoutine`): at most
  `FurnitureScansPerTick` (6) per tick, **longest-bedless first** (`BedlessSince`, then the id — spawn order). An NPC
  that never looked (`FurnitureGen == 0`, e.g. generated station crew) holds its phase check until it has. A villager,
  a lodge resident or kit crew spawns with its furniture and `MarkFurnitureLooked` (the current generation).
- **The best bed** (`BetterBed`): in the same room as the work spot (`AirRoomIdAt` of the air engine — the bed's room is
  the air above it; null = no preference), then the nearest to the work spot (dx² + dz² + 4·dy², across the seam), then
  the coordinates (Y, Z, X). The work spot is `Work` (or `Rest` without one; a kit resident's cabin `Rest`). The air
  engine numbers its rooms afresh with every fill it commits, and asking it may commit one: `BedsInRoomOf` reads the
  work spot's room before and after the candidates and reads the candidates again once when it changed in between, so
  all ids of one choice come from one air result.
- **Ledgers go with their world.** `PruneFurnitureLedgers` (every world's routine pass, every 5 s) drops the ledger of a
  world that is no longer loaded — it refers to that world's NPCs, and a long session boards station after station.
- **Where each looks.** Villagers and lodge residents: ±`FurnitureSearchReach` (8) around `Rest`, −2…+3 up/down, never
  inside a base's reach (that furniture is the base scan's). Kit station residents (`CabinBed`): ±`CabinFurnitureReach`
  (4) around their cabin spot. The crew of a generated or player-built station (#2657): **every bed head of the station**
  (`StationBedCandidates` — one block-edit store query per `BedGeneration` over the station's box, like the base index,
  unwrapped with `StationLocalWorld`, coordinates-sorted) that stands in a room
  with air (`StationCellHasAir`: blanket air on an NPC station, a sealed pocket on a player-built one); seats within 8 of
  `Rest`, in air. Post keepers spawn before the civilians, so they choose first. A free bed rejected only for want of
  air sets `FurnitureRetryAt` (5 s): a patched hull is no furniture change, and right after boarding the time-sliced
  air fill may not have committed yet. No persistence: the crew respawns
  deterministically on every boarding and every re-staffing (#1487) and finds the same beds. Base residents: §3.
- Test seams: `NpcFurnitureForTest`, `SetAirRoomIdForTest` (a stand-in for the air engine's room ids),
  `SpawnVillagerForTest(…, looksForFurniture: true)`, `StationBedQueriesForTest`, `FurnitureLedgerForTest`.

**A player in a bed (#4573, `GameServerBedRest.cs`).** Resting is the client's (#2823: the pillow view, the dim, getting up);
the server learns only the bed. `SetSeatedIntent { Lying, HasCell, X, Y, Z }` with `Active = false` — an older server reads
"stands up" — sets `PlayerState.RestPlace` (RAM) when a bed or bunk stands there (in the world or in a landed ship's hull),
is within `SeatReach` and nobody lies in it; every other message of that kind clears it. A refusal is silent.

- `PresenceOf` then reports the **middle of the bed**, the heading **foot → head** and empty hands, with the sign bit of the
  gear mask (`GearLook.LyingInBed`) — no new field. The player's own position never changes, so `LyingIn` ends the pose by
  itself once the player is no longer beside the bed (a respawn, a teleport, a vehicle, space).
- `BedPlace` (Shared) is the one answer to "where in the bed", for a sleeping NPC, for other players and for the own figure
  in the third-person view. On a one-cell bed or bunk the body lies back by 0.4, toward the foot.
- An NPC that arrives at its bed while a player lies in it rests beside it (`SeatWait`, like beside a taken seat) and lies
  down at a later routine check (`TakeFurnitureNowFree`).
- Client: `PlayerAvatar.LayInBed` places all three figures, and the sleeper in a train's berth. The figure is 2.09 blocks
  tall, longer than a bed, so it is **fitted to the bed when it is drawn** (#4733, `BedFigure` in Client.Core): its crown ends
  at the headboard (0.9 from the middle of the place; on a one-cell bed or a bunk that is the edge of the cell) and its soles
  inside the footboard. A grown-up is drawn at 0.89 of a full figure and lies 0.16 further down; a child only moves or shrinks
  as far as it has to. `SetLying(false)` gives the full size back. The server's place in the bed knows nothing of it.
  `RemotePlayers.ShowLying` drops the interpolation buffer on lying
  down and on getting up, so the figure does not slide across the room; `AnyLyingOn` feeds the "Someone is already sleeping
  here" check.

**Sleep until morning (#4848, `NightSkipSystem.cs`).** `SetSeatedIntent.UntilMorning` beside `Lying` is the player's wish; every
other message of that kind, and everything that ends `LyingIn`, takes it back. Per world and tick the system counts the wishes
against `GameRules.NightSkip` (`NightSkipRules.Needed`, switch `--night-skip`, live in the world rules) and the players on foot
there: joined in this world, not `OffGround`, not in a train or a speeder, not `Watching`, not on the other side, alive.

- **Night** is 0.77 to 0.25 local time at the bed, **morning** is 0.26 at the bed of whoever chose last and has night there. So
  the jump is always under half a day: `Sky.cs` glides to a new time on the short way and would otherwise run backwards.
- Everybody has to lie for 4 s before it happens (`FallAsleepSeconds`), so getting up still cancels. A wish made by day waits.
  It counts for the others meanwhile, but whoever has day at their own bed does not wake up with them: they read that the time
  moved on and keep their wish.
- Only the world clock moves (`MoveLocalClock`, as `/settime` does). Paused worlds do not tick it.
- `LoadedWorld.SkippedDays` sums up what was skipped (not saved, like the world clock itself). `LocalCalendarSeconds` = shared
  clock + that sum; only what numbers this world's own days reads it: the sick days (§6c) and the police's nights.
- The lines name several things, so the server sends them translated (`Localize`), not as `@srv.` tokens. They go to everybody
  on the world when the count changes, at most every 3 s.
- Client: E at a bed asks through `VendorChoicePrompt.TryOfferPair` (keyboard, pad and touch); `NightSkipChoice` (Client.Core)
  hides question and rule row for an older server.

**Keepers hold the counter (#2627).** A trading keeper (role `vendor` — the classic vendor, every trading profession,
a visiting pilot, the travelling merchant — or the `quartermaster`) at work stops strolling while a player stands within
`KeeperHoldRange` (4.5) of its spot: it walks back to the spot (`KeeperHoldSlack` 0.35) and stands there facing the
customer (`KeeperCustomer` in `GameServerVendorTrade.cs`, used by `MoveNpcs`). "At work" = idle (no goal, standing) in
the `Day` phase, or any time for an NPC without a routine (the visitors). The work leash (1.0) let a doctor drift ~1.4
blocks from his post while the player was trading. Evening, night, a walk and every non-trader are unchanged.

Wire (additive, contractless — no codec tag): `NetNpc.Pose`, `NetNpc.ActivityKey`, `NetNpc.Held`.

## 6b. The school day (`SchoolDaySystem.cs`, #4682)

In a settlement with a school the children go there in the morning. The school is nothing but markers of its module
([CITY_BUILDINGS.md](CITY_BUILDINGS.md) §13): `pupil` in the free cell behind every chair, `schoolyard` in the yard. No `pupil` marker, no
school day — so nothing changes for older worlds, for hamlets and villages.

The system is asked by `TickChildPlay` before a child plays, in the child's day phase only. Nothing is saved: who is at school follows from
the clock.

| Local time | What a child does |
|---|---|
| before 0.33 (eight o'clock) | sets out early enough for its way (its distance at 0.62 blocks a second), never before 0.25 (`npc.activity.to_school`) |
| 0.33–0.50 | sits on the chair in front of its place (`Pose = 1`, `npc.activity.in_class`); while somebody else sits there it stands behind it |
| 0.50 | gets up — spread over a few seconds — and runs out into the yard |
| afternoon | plays as before; about every third run to a spot goes to the yard |
| evening, festival | as before; `ClearErrand` lets go of the child (`SchoolDaySystem.Drop`) |

- **One child per place**, the front row first. A child that finds no free place plays.
- **Rain** sends no child home during school hours, and they walk to school in it.
- **Nobody gets stuck.** The way is the residents' route search (§5), and a new way starts only while at most two searches wait. After two failed
  routes the child gives up and plays from where it stands; it tries again after 12 s, with the next place, three times a morning at most. The
  unseen fallback never sets a child down at the school; a child that is still on its way at noon turns round where it is.
- **Who goes.** Up to six children live in a settlement with a school (`SchoolDaySystem.ChildCap`), in the children's beds nearest to it. One
  that lives more than 56 blocks away — the route search covers 64 each way — plays.

Tests: `SchoolDayTests`, and a real city in `TownLifePeopleTests`.

## 6c. Sick days (`SickDaySystem.cs`, `GameServerSickDay.cs`)

On each game day about one in twelve of a settlement's plain residents and children has a harmless cold (`Share`) and stays at home from the
morning to bedtime, with `npc.activity.sick` on the nameplate. At night it sleeps like everybody else; the next morning it is well. Nothing
follows from it: nobody catches it, there is no medicine and nothing for the player to do.

- **Who.** A child or a villager who goes on errands (`GoesOnErrands`: no post, no story face, no guest, no base resident, no station crew),
  no android, with a bed of its own. Without the bed it counts as well.
- **The draw** is made per person and local day through `StableHashing` — never `StableUnit`: that one gives neighbouring ids nearly the same
  number, and the whole place would fall ill together. Nothing is saved.
- **The day** is `floor(LocalCalendarSeconds in days of this world − local day fraction at the bed)`. Both run level, so the number stands still all
  day and steps at local midnight, also at one that was slept through (#4848). The market day would not do: it can turn at noon.
- **The place.** Half of the sick days (`ChairShare`) are spent on a chair: the nearest one within six blocks of the bed that stands in the world,
  in the same closed room, and is nobody else's evening seat or sick chair (`ServerNpc.SickSeat`; the evening seat stays what it was). No such
  chair: the bed. A chair that goes away — before the person sits or under it — means bed for the rest of the day (`LookAfter`, asked by the
  routine check every 2 s).
- **Unloaded is not gone.** The routine reaches two chunks further than the terrain streams, so the sick day of a place the player walks into
  begins before its rooms can be read. Somebody drawn for a chair then waits at its resting spot, and `LookAfter` lets it choose once the room
  is loaded (`RoomLoaded`); a chair in an unloaded chunk is left as it is.
- **What waits.** An ill child is missing at school. An ill person joins no festival or gathering, takes no train, visits no base, is not the
  child of a new kite event, and asks for no new wish (no "!"). A wish the player already holds, and the kite of a running event, can be handed
  over, in bed too.
- **Talking** gives one of `npc.sick.1`–`3` in turn, in bed as well — not the sleeper's line and not the ordinary dialogue.

Tests: `SickDayTests`, the ill child of `IncidentVillageKiteTests`, and the homes of a real city in `TownLifePeopleTests`. The shared test worlds
(`NpcLifeWorld`, `IncidentTestWorld`) switch it off with `SetSickShareForTest(0)`.

## 7. Jobs (`GameServerNpcJobs.cs`)

- **Gardener**: sites = crops, saplings, the air over trays, then (#3477) the owner's own crops, pumpkins and grown
  trees' fruit within 32 of the core (`BaseIndex.OwnerGarden`, see `BASES_AND_TELEPORTS.md` §6) — one per column, ≤ 24;
  20 s per site; a standing plant is harvested every 90 s per base through `BreakBlockCore` (no player; regrowth in the
  plant's colour) into the first crate that takes the drops (`NpcDepositToContainer` — consumables allowed, filters and
  wood-box slots respected), else into the core's yield store up to its cap; no crate and a full core leave it standing;
  saplings lose 30 s of growth time per visit; harvest toast (crate deposits only) at most every 10 min.
- **Craftsman**: at the bench every 300 s — forge + enough iron ore in a crate → what the workshop recipe makes of it (3 ore → 2 ingots, #4827); else 2 plant fibre.
- **Guard**: patrol = the standable yard cells within three wall cells of the outside (`ComputeGuardPatrol`, cached
  per index rebuild, ≤ 24 waypoints; a sentry post without walls gets a square round at radius 6). Every 2 s it
  looks for scouts of its base or a robber approaching within 40 of the core (24-block range, no line of sight —
  they stand right outside the wall); one warning per 5 min per base, respects "NPC calls off" — a ☎ radio call
  (`npc.call.guard_scouts`) when the owner's worn radio reaches the base, else through VEGA (`vega.news.guard`, §12);
  within 8 blocks it calls `BeginBanditLeave`. Fighting bandits are ignored.

## 8. Client (`NpcView.cs`, `PlayerAvatar.cs`, `HeldItem.cs`, `Sky.cs`, `HudUi.cs`)

- Pose 1: `SetSeated`, lowered 0.45 like a seated remote player; a small figure (a child) by its own size and moved to the
  front of the seat (`ChildFigure.SeatedDrop` / `SeatedForward`), and it stays square to its chair (`FaceTowards`). Pose 2: `SetLying`, root pitched onto its back with
  the head toward the headboard, lifted onto the mattress, a "z z z" above. No gestures while seated or asleep.
- **Pace and gait (#3887, #3882, #3886).** Every NPC walks the shared stroll (`NpcProfile`, cruise 0.7 blocks/s) at its
  own pace: `GameServer.NpcPaceFactor` draws 0.85–1.2 from the id and name its face is drawn from (a child × 1.15,
  androids and guardians the even 1.0), and `PaceProfile` applies it — never above the shared burst of 0.9, the pace the
  route stepping is tuned to (a guard at 1.07 wedged itself at a one-wide staircase's foot). The client needs no
  field for it — the figure's walk follows the speed it measures. The figure walks its own gait from the same look seed
  (`HumanGait.StyleFor`), and `SetMachine(nd.IsRobot)` makes androids and guardians stiffer — see
  [AVATAR_RIG.md](AVATAR_RIG.md).
- `Client.Core/PeopleTools.cs` is the one table of the `Held` hints and `NpcView.HoldPeopleTool` draws them (see
  [HELD_ITEMS.md](HELD_ITEMS.md)); the gesture cadence follows the hint.
- Nameplate: `Name · role · stage · activity`. The role word is the NPC's `NameKey`. **Nobody who cannot trade is called
  a trader** (#3768): only the vendor role trades, so `MakeNpc` labels the other people of a `traders`-themed place
  settlers (`GameServer.ThemeNameKey` — the theme still picks their clothes), and a station's crew without a shop is
  `npc.role.station_crew` ("Crew", `LabelStationCrew`). A profession or an authored character still names itself.
- `Sky.ApplyLighting`: on a boarded station the fill light, ambient and interior fill follow the station clock
  (floor 0.45, smoothed); emissive strip lights stay bright. `LocalTimeOfDay` drops the longitude aboard a station.
- `HudUi`: *"Talk to … (E)"* for the person E picks — the one under the crosshair (`NpcAim`, Client.Core: the aim ray
  against an upright body cylinder, nothing solid in front), else the nearest within `InteractionReach.Talk` (5 m, the
  server's reach) when nothing else nearby takes E (#3088, see §16).

## 8a. Where people look, and the faces they make (#4780, #4781)

The client decides both; the server only turns bodies (below) and says who is spoken to. The rules are free of Unity, in
`Client.Core/People`, and `VillageLooksTests` runs a village of thirty through them.

- **`PersonAttention`** says where one person looks. In this order (`PersonGazeTargets`): what it works on or aims at, a
  shot or a firework, the neighbour it chats with, the player it talks to, a player within 6 m, a slow look around. A
  player who only passes by gets a look of 1.5 to 3.5 s and then a break of 4 to 10 s; meanwhile the slow look around keeps
  22° off them, or it would read as one more stare. In a talk the look lasts 3 to 5 s
  between short glances aside. Of two who chat the one who listens looks at the other about 85 % of the time, the one who
  speaks about 60 %, and one of them spares the player a single look of 0.8 s. Androids and guards turn at an even 90°/s
  and never glance aside. All times come from the person's look seed, so a person is the same on every run.
- **Eyes, head, body.** The eyes jump, the head follows a tenth of a second later (220°/s at most), from 35° on the upper
  body goes along (20°, under a chest piece 8°, `HeadLimits`). The legs come last and belong to the server; while the body
  turns on the spot faster than 40°/s the feet take small steps (`TurnSteps`, `PlayerAvatar.TurnSteps.cs`). Somebody on a
  chair looks over the shoulder: as far round as 160° at the player it talks to, 110° at the neighbour it chats with (two on a
  bench sit at 90° to each other), and as far as head, upper body and eyes reach.
- **At most three people look at the player** (`PersonGazeBudget`): who talks to the player first, then who has just
  greeted them, then the nearest. A look that has begun is not taken away by somebody nearer. A wall between the two ends it
  (`SightLine`, asked twice a second). `VillageLooksTests` measures the real gaze of head and eyes, not only the rule. A Sounder's
  hidden human figure has no `NpcActing` and takes no place.
- **Bodies (server, `GameServerNpcTurn.cs`).** A talk, a greeting, a startle, a customer, a chat, a festival: the body turns at
  once (`FaceTowards`). For a player who only comes near it turns late (`NpcBodyTurn`: further round than 60° for 0.6 s),
  calmly (2.5 rad/s) and stops 20° short. Whoever strolls keeps facing the way it walks. Whoever sits on a chair keeps the
  chair's direction whatever happens (`NpcBodyTurn.SeatFacing`); the trader's pilot on his crate turns with everything.
- **Faces.** `NpcReactionRules` picks a face from the kind and the gesture of a message, then from the mark of the line, then
  from its punctuation (`ToneOf`: question, dots, an exclamation mark, plain; the same in every language, no word lists).
  `NpcMoodRules` gives the face that lasts, from the activity: playing people and the streamer smile, working people and pupils
  are focused, whoever serves customers has an open face, the ill are tired, and so is everybody late at night who has no duty.
  A new activity needs its face there (`PersonLifeTests` names the missing one). Startled people look surprised and then frown for a
  moment. **Nobody is ever afraid and nobody cries.** `PersonLife` puts it together: a stronger reaction ends a weaker one, at
  most three reactions start in a second (`PersonReactionBudget`; the one the player talks to never waits), and a lasting
  face changes at most every 10 s.
- **The dialogue window.** The head goes with the words: a nod, a tilt for a question, a slow shake for a no. The answer comes
  first, then the question behind the empty line. A refused trade makes the vendor shake the head.
- **Marked lines.** Where the punctuation says the wrong thing, `faces` in `data/village_life.json` names the face of a line by
  its locale key (`LineFaces` in Shared: the names of the moods, `no`, `sorry`). The server sends it as a number in
  `NpcGreeting.Face` and `NpcDialogState.Face`; 0 means the client reads the punctuation. A line without a mark is fine.
- **Unity side.** One `NpcActing` per villager holds the state and moves the figure; `NpcView.Life.cs` tells it what happens.
  Robbers (`WorldEntities.Bandits.cs`) and players (`EmoteFace`) only set a mood.

Tests: `PersonAttentionTests`, `PersonLifeTests`, `VillageLooksTests` (Client.Tests), `NpcBodyTurnTests`.

## 9. Kit station crew (`GameServerStationCrew.cs`, #1874)

A station composed from a kit (`BoardableStation.Kit != null`) spawns **one resident per `cabin` marker** instead of
the post keepers + filler crew: the posts (vendor, mission board, greenhouse, hangar, medbay, canteen/bar `lounge`) are
staffed by residents in marker order; the rest stroll the arrival hall by day. Each resident starts AT its post
(`Home = Work`), rests at its cabin spot (`Rest`), finds its own bed within `CabinFurnitureReach` (4) of it
(`CabinBed`, `SearchNpcFurniture`, §6a) and takes an evening seat from the pool of chairs and benches around the `lounge`
markers (`LoungeSeats`, round-robin). The routine (§6) then walks them post → lounge → bed. Path searches on void worlds
use `StationPathLimits (96, 16, 8000)` so a cabin two decks away is reachable. Test: `StationKitServerTests`.

## 10. Settlement residents per bed (`GameServerSettlementResidents.cs`, #1887)

`SpawnSettlementNpcs` calls `SpawnSettlementResidents` per inhabited settlement. The bed heads of the stamped layout
(`SettlementInstance.Layout`, local → world) are the residents, capped by `ResidentCap(tier)` (hamlet 6, village 10,
town 20, city 32, metropolis 80). Posts come from markers in the order vendor → `mission_board` → `greenhouse` →
`workshop` → `tavern`; resident *i* staffs post *i* (`Job` vendor / quartermaster / gardener / craftsman / innkeeper),
spawns at it (`Work`) and takes the free bed nearest to it (`Bed`, `MarkFurnitureLooked` — §6a: kept while it stands, a
broken one sends its sleeper looking within 8 of `Rest`). Residents without a post
take the remaining beds in scan order and spawn at the `npc` spot nearest to their bed. Evening seats: chairs within 8 of
a `tavern` marker (round-robin, from the layout), else the nearest chair within 6 of the bed. The vendor and quartermaster
are staffed even without a bed (`count = max(min(beds, cap), services)`); `guard_post` markers still spawn guardians
(robots, no routine). Tests: `SettlementResidentTests`, `SettlementNpcTests`.

## 11. Professions (`NpcProfessions` in Shared, `GameServerProfessions.cs`, 2026-09)

Eight professions from Justus' ideas, one table (`NpcProfessions.All`, append-only — its order is the staffing order):
**doctor** (theme `medics`), **grocer** (`grocer`, shop-only), **arms_dealer** (`arms`), **sage** (`sage`), **tamer**
(`tamer`, keeps a pet), **blockfarmer** (`blocks`, works outside) trade — Role `vendor` with their own `Job` + `Theme`,
so `NearVendor`, the trade-or-talk prompt, `VendorThemeAt` and the memory keys work unchanged; **streamer** and
**reporter** are settlers. Each row names the post marker (= job), the post block, the settlement building function and
the furnished room (`RoomFurnisher.RoomRole` name).

- **The beekeeper (#4273, terrain generation 53).** The tenth row: **beekeeper** (theme `honey`, holds `npc_basket`,
  activity `npc.activity.beekeeping`) trades like the others but works **in the open**: it has no post block
  (`HasPostBlock` false — a hive a player places at a base hires nobody; the base gardener tends the owner's hives) and
  no building (`HasBuilding` false: `Room` is empty; its `Function` `apiary` only names its place in a settlement's
  list of trades, `ui.role.apiary`). Code that walks the table for post blocks uses `NpcProfessions.WithPostBlock`
  (`BaseIndex`, `NpcFootings`), code that expects a building `WithBuilding`; `ByPostBlock("")` finds nobody. Its
  marker is set by the settlement plan's baker beside the village's hives (plan revision 3, [LIVELY_PLACES.md](LIVELY_PLACES.md)
  §2.4); `SpawnProfessionResidents` staffs it like every profession marker and, not `WorksOutside`, the beekeeper works
  standing at the apiary by day and takes the free bed nearest it at night (none left = bedless, like any keeper).
  Tests: `BeekeeperTests`.
- **Where they come from.** Settlements: profession buildings (`clinic, shop, armory, library, stable, quarry, studio,
  newsroom`, optional in every modular kit) carry the marker; `SpawnProfessionResidents` adds one resident per marker AFTER
  the bed-bound residents, each with its own seeded generator (`profession:<settlement>:<index>`), so settlements without
  these markers spawn exactly as before. Author templates / station templates: the marker in the editor palette; kit crew
  and generated station crew staff it (`ApplyProfession`, no `vendorIndex` step). Bases: `BaseIndex.ProfessionPosts` from
  the post blocks → jobs right after vendor/quartermaster; `RefreshBaseMarkers` adds one marker per staffed post. Player
  stations: `RegisterPlayerStationPlaceables` turns post blocks into markers (staffed in sealed rooms, §9 air rule).
- **Generated stations (2026-09, Marcel).** Every station kit offers six optional profession rooms (`st_<tier>_clinic`,
  `_shop`, `_armory`, `_library`, `_studio`, `_newsroom` — `tools/gen_station_modules.py`; no tamer, no blockfarmer in
  space): the shop room with the post block, the post marker and a counter, and behind a partition the keeper's own cabin.
  The extra cabin keeps posts ≤ cabins; `SpawnKitStationCrew` staffs profession posts before the settler posts (stable
  order, so a station without them keeps its crew). `StationKitComposer.TryPlace` docks a module with a `cabin` marker on
  the hall deck only (the crew cannot climb ladders). A profession room is furnished like its settlement building
  (`RoleFor` via `NpcProfessions.ByFunction`), the cabin behind it as a cabin. Pinned stations replay their composition.
- **The G.D.S. city (Glutweite).** Two housing-role districts `gds_services_1` (clinic, shop, armory) and `gds_services_2`
  (library, studio, newsroom) — town profession houses in the city's colours plus two flats — optional once each, weight
  3, so a fresh city practically always has all six; residents come from the shared settlement path. A pinned city keeps
  its districts.
- **Trade gates.** `NpcProfessions.IsTradeMarker` (settlement `NearTradeMarker`, `NearSpaceStationVendor`,
  `NearBaseVendor`), plus — #2626 — any vendor within `MarketStock.VendorReach` (6) of the player (`NearVendorNpc`).
  Vendors trade for credits (barter until v2026.12.3; credits since — see [ECONOMY.md](ECONOMY.md)): a market intent
  names its counter — the vendor's NPC id, a trade machine's theme, or neither for the ship's console — and
  `ResolveMarketPlace` (GameServerMarketPlaces.cs) keeps the barter's reach rules: the named vendor must stand within
  `VendorReach` (`VendorsInReach`, nearest first, so the vendor the client's trade screen is bound to counts even with
  another one a step closer); the grocer and a keeper that sells only inside serve only a customer in their closed room
  (`InSameClosedRoom`, `srv.craft.shop_only`); the console trades where the old themeless barter did
  (`MarketAvailable`). What a vendor sells and buys is its theme's counter in `data/market.json`; a lot with `rotation`
  N is in stock on every N-th in-game day (`MarketCounters.OfferedOnDay`). Prices, stock and purse are the market's —
  ECONOMY.md.
- **The trader discount (#3292, the flower set).** A worn piece's `traderDiscount` (items.json) adds up per player under
  `SuitEquipment.MaxTraderDiscount` (0.25). A player trades with the best of their own and every ally's
  (`AreAllied`: alliance or crew) within `GameServer.TraderDiscountAllyRange` (32) on the same world — never a sum
  (GameServerGearPerks.cs). The discount lowers what the player **pays** at a counter (`MarketMath.BuyPrice`; the quote
  carries the discounted `Price` beside the `FullPrice`) and never raises what a vendor pays. The client learns it from
  the `TraderDiscountInfo` push (tag 319, whole percent + the ally's name), which the per-world `TickTraderDiscounts`
  sends on change (1 Hz) and a market quote sends when it finds the client stale. That no counter can be bought from
  and sold back to at a gain, even at the full discount, is checked at load (`MarketCounters.Problems`) — ECONOMY.md
  § "Why no loop prints money". (Until v2026.12.3 `HandleCraft` priced a market recipe's inputs with
  `MarketPricing.Inputs`, and `GearSetsTests` held every pair of barter trades loss-making, #3293.)
- **The client's reach (#2626, `VendorReach` in Client.Core).** The "Trade" prompt and E's trade-or-talk pick the
  nearest vendor within `MarketStock.TradeReach` (4) — the server always accepts that. "Trade" binds the trade screen
  (`VendorTradeUI`) to that vendor (its NPC id): title "Name · Role", a header line `ui.vendor.theme.<theme>` (#2629),
  and the screen stays while the vendor is within `MarketStock.VendorReach` (6) — exactly the server's vendor reach —
  else "Step closer to … to trade" (`ui.vendor.step_closer`). The client knows no post positions, so it measures to the
  vendor alone. (The crafting menu's *Market* page lists no barter deals any more — only a button that opens the trade
  screen, #4235.)
- **Visitors bring their own goods (#2630).** A docked trader draws its theme per visit from `VisitingTraderThemes`
  (traders, miners, researchers, settlers, arms, medics, blocks — never the station shop's `traders`); a landed pilot the
  same per landing (any of them, no shop beside a pad). Each visit is a place of its own in the market ledger, with a
  fresh visitor purse and, on some visits, a blueprint on offer (ECONOMY.md). The travelling merchant at a base has
  theme `mixed` (`MarketStock.MixedTheme`): one lot from each of 4 counters, drawn per in-game day by a stable hash
  (`MarketCounters.MixedOffers`) — the same pick on both sides, no protocol change (`NetNpc.Theme` carries `mixed`) —
  and it buys like a general trader.
- **Dialogues.** `DialogDefinition.Job`: a job dialogue matches only that job; a profession NPC never takes a plain role
  dialogue. Consequences `photo` (the streamer poses — `npc.activity.posing` — and `NpcDialogState.Action = "photo"` makes
  the client take a HUD-free photo), `photo_never` (milestone `streamer:never`), `interview` (`Action = "interview"`, the
  client's `InterviewUi`; `session.Npc.PendingInterviewNpcId`), `news` (the closing line lists the place's latest
  articles), `treat` (#2628, the doctor's "Can you treat me?": full health, free, once per in-game day and player —
  milestone `doctor:treated:<day>`, only the latest kept, so it survives a reconnect; a second ask that day hears
  `dlg.doctor.r_treat_again`, a healthy patient `dlg.doctor.r_treat_healthy` and keeps the visit; `Action = "heal"` plays
  the heal sound).
- **Interviews.** `InterviewAnswerIntent` (tag 243) is accepted once, right after that reporter asked; free text ≤ 300,
  screened like chat (blocked → not stored, masked → stored masked); Safe chat mode takes only the four preset keys
  (`@news.preset.*`, localized per reader). Stored in `WorldMetadata.News[place]` (`s:<settlement>`, `b:<baseId>`,
  `w:<world>`), the latest 10.
- **Tick** (`TickProfessions`, per world, 1 Hz): a streamer greets each player within 8 blocks once per in-game day per place
  (`npc.streamer.ask`); a tamer on a planet keeps one pet — a passive/skittish land species of the roster, owned
  `npc:<id>` (exempt from `ReconcileCompanions`, follows its NPC in `MoveCompanion`, cannot be attacked), removed with its
  tamer. The blockfarmer's `Work` lies `QuarryDistance` (10) blocks beyond the settlement edge / base wall reach.
- **Client.** The tools (`npc_medkit`, `npc_basket`, `npc_book`, `npc_leash`, `npc_pickaxe`, `npc_camera`,
  `npc_microphone`) are rows of `PeopleTools`, see [HELD_ITEMS.md](HELD_ITEMS.md); `NpcView.FallbackGreeting` uses `npc.greet.<job>` from the NameKey.

## 12. The world greets back (#2593–#2597)

- **Passing greetings** (`GameServerNpcPassing.cs`, `TickPassingGreetings`, 1 Hz per world after `TickNpcs`). Per player on
  foot (not aboard, not in flight, not observing, not in a live conversation — §16's rule): the nearest NPC within 6 m with a
  clear line of sight that is awake, not walking (`Goal == null` — the patrolling guard never greets), not a guardian, not
  the streamer, not chatting with a neighbour and not talking with another player sends an `NpcGreeting` with
  `Kind = Passing` (`Welcome` for welcome back), `Gesture = Wave` and a
  fresh `GreetingId`; it then stands still and faces the player for 2.5 s (`ServerNpc.AttendUntil/AttendPos`, a branch
  in `MoveNpcs` after the pose block). Once per NPC and player per in-game day (`ServerNpc.GreetedDay`, keyed by
  `MarketDay`; a talk via E counts, an E-greeting within 25 s only marks the day); per player at most one every 4 s,
  8 s when more than 6 NPCs who could greet stand within 10 m (no chorus). Lines by stage, text server-localized:
  `npc.hello.stranger|known|trusted.1-3`, own base residents `npc.hello.resident.1-3` or `.<job>` (gardener, craftsman,
  guard, vendor, quartermaster). No hints or story threads are consumed (that is `EmitGreeting`'s), strangers gain
  nothing; `TryHelloStanding` (+1 per session for a villager already met, below 39) and `StampNpcSeen` follow. AI
  (known+ and residents only, never strangers): `passing_hello` / `resident_hello` / `welcome_back`, cache key
  `purpose|job|p<persona>|locale|stage` (welcome back adds the away bucket 1 / 2-6 / 7+ days); a cached variant is used, a
  miss shows the authored line and asks in the background — a passing bubble is never upgraded late. For an own resident the
  greeting also warms the `dialog_open` re-wording of the dialogue they would open next.
- **E-greeting by stage** (`EmitGreeting` → `StageGreetingText`): nothing cached → a known/trusted classic vendor or
  quartermaster says `npc.greet.vendor|quartermaster.known|trusted` with the name, an own resident a resident line; the
  story flavour line and the client's role line stay for everyone else. With AI on it is the instant line the AI line
  upgrades (same id).
- **Resident dialogues** (`DialogDefinition.Home`: `""` any, `own_base` = a resident of a base the talking player owns,
  `away` = never those; filtered in `PickDialog`). `settler_neighbours` is `away`; `resident_gardener_gift` (trusted, once,
  5 berries), `resident_gardener`, `resident_craftsman`, `resident_guard` (by job) and `resident_home` are `own_base`.
  `DialogDefinition.AiPrompt`: the node-0 prompt may be re-worded (`dialog_open`) when already cached — choices, responses
  and consequences stay authored, the panel is never swapped. `GameContent.Validate` rejects an unknown `home`.
- **Opening variants and "you again" (#4464, `GameServerDialogOpenings.cs`).** Node 0 of a dialogue may list
  `promptVariants` (more first-meeting openers besides `promptKey`) and `againPromptKeys` (openers for a player this very
  NPC remembers: an own memory entry with a logged talk, trade or mission — `HasMetNpc`, read before the talk records
  anything; the legacy shared floor and an entry a hello or the festival created do not count). `DialogOpeningKey` picks
  deterministically from `StableHashing.Index("dialog_open:" + npcKey, MarketDay, n)`: neighbours open differently, the
  same NPC keeps its line for the in-game day and may say another the next. `{player}` in a line becomes the player's
  name from the "known" stage on; a stranger is offered only lines without it (checked in the player's language; a last
  resort strips the token). With `aiPrompt` the chosen line is the AI's `Authored` input and part of the `dialog_open`
  cache subject (`<dialog>/<promptKey>`), so each line gets its own re-wordings. Every opener must fit node 0's replies.
  `settler_neighbours` has 8 openers and 6 again-lines (3 without the name). `DialogDefinition.OpeningProblems` (in
  `GameContent.Validate` and the story-pack validators) rejects the lists on a later node, empty entries and doubles.
- **Welcome back** (NPC): `NpcWelcomeBackDue` (known/trusted on the NPC's own entry, or an own resident; ≥ 18 h since
  `NpcRelationship.LastSeenUtc`; an empty stamp only stamps) is read BEFORE `StampNpcSeen` — in passing (kind `Welcome`,
  `npc.welcome.known|trusted|resident.1-2`) and on E (the welcome bubble alongside the dialogue, or instead of the
  E-greeting when no dialogue opens).
- **VEGA** (`GameServerVegaChatter.cs`, `TickVegaChatterFor` from `TickShipAi`'s 1 Hz pass): seeded on the session's first
  pass. *Welcome aboard* — the aboard flag going false → true after ≥ 600 s outside, at most every 1800 s, never after a
  respawn (`ResetVegaAboardWelcome` in `CompleteRespawn`/`RecoverToShip`): `vega.welcome.aboard.1-4`, kind 5. *Login* —
  `PlayerSession.Vega.PreviousSeenUtc` ≥ 18 h old → `vega.welcome.login.1-3` 15 s after the join, kind 1, once. *Praise*
  — `TryAward(…, praise: true)` from `Advance` queues the key (`SettleAchievements` passes false: retro-awards stay
  silent; the `story` category and the join placement are skipped); the first unlock opens a 2 s window, several keys →
  one `vega.praise.many` ({0} = count), one → `vega.praise.<category>` or `vega.praise.any.1-2` ({0} = the achievement's
  name); kind 5, ≥ 90 s between praise lines. All of them only while the tutorial pack's `banter` gate is not false,
  and held back (no cooldown spent) on a channel the player muted. Each pushes the next context tip back by 30 s. AI:
  `vega_welcome` (subject `aboard.day|night` / `login.<away bucket>`) and `vega_praise` (subject = category) — a cached
  variant as `ShipAiLine.Text` with the same kind, else the authored key; VEGA lines are never sent late.
- **Base news via VEGA** (`RelayBaseNewsViaVega` in `GameServerNpcRadio.cs` — the helper other systems call): when the
  radio call does not go out (no worn radio in reach, its cadence) the owner hears the news from VEGA instead. Gates:
  joined, not observing, "NPC calls" All (an `urgent` warning: anything but Off), a kind-1/5 line is held back while the
  hints are muted, and a per-key cooldown shared with the radio's `session.Npc.NpcCallCooldownUntil`. *Settler moved in*
  — only for a NEW resident (no memory entry yet; residents respawn on every world load and the call used to ring
  again): radio, else `vega.news.settler` ({0} name, {1} base, kind 3). *Trader landed* — radio, else for an owner in
  the same star system `vega.news.trader` ({0} body, kind 1). *Guard* — see §7 (`vega.news.guard`, kind 3, urgent). AI:
  `vega_news`, the authored line's `{0}`/`{1}` are required tokens.

### Startled by a weapon nearby (`GameServerNpcStartle.cs`, #3769)

NPCs cannot be hit, and a shot or swing that hits nothing reaches the server only as the player's cosmetic
`FxIntent`. `HandleFxIntent` hands a **shot** — or a **swing of a weapon** (`ToolKind.Weapon`; never the fist, a tool
or a block) — to `StartleNpcsNear` after its own checks (so only on foot on a surface, never in space):

- the nearest awake NPCs within `StartleRange` (12 blocks) of the shooter, at most `StartleMaxNpcs` (3) — never a
  guardian, a sleeper, one away on a visit, one in a talk with a player, or one hostile to the shooter;
- each calls out through `BroadcastNpcLine` to every player within 24 blocks: kind `NpcGreetingKinds.Alert` (the
  client's alert sound, through the voice budget) with the gesture `NpcGestures.HandsUp` (4 — an older client plays no
  gesture, the line still shows), and stands looking at the shooter for 3 s;
- the lines are `npc.startle.1…8` in all 14 languages, taking turns from bout to bout (`StartleLineKey`); `{0}` is
  the shooter's name (one line asks about "the bounty hunter {0}"). **Startled and funny, never afraid** — no cry for
  help, nobody runs;
- pace: one bout per shooter every 5 s, one call-out per NPC every 25 s.

Client: `NpcView.Gesture` → `PlayerAvatar.Startle` (both arms straight up, the stock mouth held wide —
`AvatarGestures.HandsUp`); every bubble sits on a framed plate sized to its wrapped text (`NpcBubbleFrame.Plate`,
`ScreenLabelLayer.SetBubbleText`); name tags stay plain. Tests: `NpcStartleTests`, `NpcStartleClientTests`.

## 13. Villagers talk to each other (`GameServerVillageLife.cs`, #2600)

- **Tick** (`TickVillageLife`, per world after `TickProfessions`): running conversations say their next line when it is
  due and are checked once a second; a scan for new ones runs every 3 s. A *place* is `NewsPlaceKey` — a settlement, a
  base, or the whole world for crew without a settlement (a station is ONE place).
- **Who.** Two people of one place, `RoutineEnabled`, awake (`Pose != 2`), not walking (`Goal == null`), not waiting
  for a seat, not posing, not greeting a passer-by (`AttendUntil`), not in a player's dialogue, not a guardian, rested
  (`ServerNpc.ChatRestUntil`, 90 s after their last talk), at most 3.5 m apart (|Δy| ≤ 2 — seated at one tavern table
  counts), with a player on foot (not observing) within 16 m of BOTH. Never at night (`RoutineNightStart/End` at the
  pair). One random fitting pair per place and scan, a coin flip for who starts.
- **No sound jumble.** One conversation per place at a time (two in a settlement of 30+ people), never one in earshot of
  another (48 m between them); after a talk the place rests 25–45 s, or 45–75 s when more than six people stand within
  15 m of the listener (a crowd — a station deck, a busy square); the last four topics of a place are skipped. Lines
  go out as `NpcGreeting` `Kind = Chatter`, no gesture — the client's voice budget ranks them below every greeting.
- **The talk.** 2–4 lines (`data/village_life.json` `chatter`), speaker A first, alternating every 3.6 s, sent by
  `BroadcastNpcLine` to every player on foot within 24 m of the speaker, each in their own language. While talking both
  stand still and face each other (`ServerNpc.TalkWith/TalkUntil`, a branch in `MoveNpcs` right after the pose block;
  somebody on a chair only turns the head, §8a). `NpcGreeting.To` names the other one, so the two look at each other on the
  client. It ends early when one of them falls asleep, walks off (a routine
  goal), is posing, is gone (a world reload) or a player talks to them (`HandleTalkToNpc` → `StopVillageChat`).
- **Topics** (`VillageChatterTopic`: `key`, `when` day|evening|any, `needs`, `weight`, `hint`, `lines`; vocabulary in
  `VillageChatterNeeds`, Shared). `needs`: `weather_wet|storm|snow|clear|fog` (`BiomeWeatherAt` at the pair — family +
  precipitation; a station has no sky), `trader` (a trader parked on this world within 400 m, `{trader}`), `camp_near`
  (an uncleared camp within 400 m, bandits active), `player_known` (a listener the first speaker knows, `{player}`),
  `festival_pending` (`FestivalPendingHero` — the hero this settlement's planned festival waits for, §15), `deed:<kind>` (a
  deed of the last 3 h of world playtime about this settlement or the whole world, not yet talked about here this
  run; `{player}` = its hero; weight ×5 while the hero listens). Placeholders: `{a}` `{b}` (the speakers), `{place}`
  (the village), plus what the need provides (`VillageChatterNeeds.TokensFor`). `GameContent.Validate` checks the
  structure; `VillageLifeContentTests` checks that every line resolves in en+de raw, has ≤ 56 characters, uses only its
  placeholders and names the fact (`{player}`/`{trader}`) it is about.
- **AI** (`chatter` on `/npc-lines`): at the start, for every language in earshot, a cached variant for the key
  `chatter|<topic>|p<voice A>|<locale>|p<voice B>` is used (filled with this conversation's names), a miss keeps the
  authored lines and asks once in the background (priority Chatter): both speakers (`{a}`/`{b}` tokens, `PersonaFor`
  of each one's memory key, role, job, robot), the topic hint, the situation (time of day, weather), the fact with tokens
  ("{player} chased the bandits out of their camp near the village"), the authored lines, LineCount = the authored count,
  MaxChars 56. Allowed tokens = the topic's, required = those of the authored lines. A language joining mid-talk gets a
  cached variant or the authored lines (no request).
- **`BroadcastNpcLine(npc, range, textFor, kind, gesture)`** — the shared "one bubble for everyone near" helper (also
  the festival's cheers): every joined player on foot within `range` of the NPC gets an `NpcGreeting` with the text
  `textFor(session)` returns for them (empty skips them), one fresh `GreetingId` shared by all receivers, the given kind
  and gesture. Returns the id (0 = nobody heard it).

## 14. Deed log and news (`GameServerVillageLife.cs`, #2599)

- **The log.** `WorldMetadata.Deeds[locationId]` = `DeedRecord{Id, Kind, PlayerId, PlayerName, Settlement, Arg, At}`,
  the latest 16 per world (additive JSON, no save bump; `At` = `CumulativePlaytimeSeconds`, at least 1; `Id` increases per
  world). `RecordDeed(kind, hero, settlement, arg)` (or by player id + name) writes and saves; an observer leaves no deed.
  Kinds (`DeedKinds`): `camp_cleared` — `OnBanditKilled(bandit, killer)`: the attacking player (`GameServerEnemies`), a
  sentry's base owner (`GameServerSentries`), fire → the nearest player on foot within 64 m (`GameServerBurning`); the
  deed's settlement is the nearest within 400 m of the camp, and every villager of the settlements within 400 m the hero
  already has an entry with gains `CampClearedStandingBonus` (+2). `giant` (Arg = colossus|sandworm|leviathan|sky_giant)
  and `sreekmakra` from their defeat hooks (the killer, else the nearest player within 64 m; the nearest settlement within
  400 m, else the whole world). `landing` — `RecordPlaceDiscovery` on a first landing (never the spawn world) on a world
  with an inhabited settlement, world-wide. `settlement_helped` (a "settlement needs" chain finished) and `festival`
  (the party started) are recorded by the festival (§15).
- **News.** `NewsDigest` (the reporter's `news` consequence, and since E13 the **innkeeper's**: dialogue
  `innkeeper_news`, job `innkeeper`, ahead of `settler_neighbours`) = `LatestNews`: the place's interviews
  (`WorldMetadata.News`, `NewsArticle.At` = playtime; articles from before have 0 and sort last) merged with the deeds of
  this world that concern the place (its settlement's or world-wide; crew without a settlement hear all), newest four
  first. A deed line is `news.deed.<kind>` ({0} hero, {1} the settlement or the world's name, {2} the thing —
  `news.thing.<giant>`, German in the accusative). Nothing to tell: `dlg.reporter.no_news` / `dlg.innkeeper.no_news`.
- **AI** (`news_deed`, priority News): the authored headline shows first; reading it asks for a re-wording in the
  teller's voice — key `news_deed|<kind>#<world>#<id>|p<voice>|<locale>|`, one line ≤ 140 characters, the template's
  `{0}/{1}/{2}` as `{player}/{place}/{thing}` (all required), the fact with tokens — and a later read uses it, filled in.

## 15. The village festival (`GameServerVillageFestival.cs`, #2604)

- **Planned.** `OnChainStepTurnedIn` → nothing feasible follows → `OnSettlementChainDone`: for the chain
  `settlement_needs` (the step's `AcceptedFrom` names the settlement) a `settlement_helped` deed, then
  `ScheduleFestival`: `WorldMetadata.Festivals["<locationId>|<settlement>"] = FestivalRecord{State pending|held, HeroId,
  HeroName, ScheduledAt, HeldAt}` (additive JSON, no save bump) — **once per settlement, ever**. A later helper (another
  player) finds the record and gets the thanks (`village.festival.thanks_again`) and the present at once, no second
  festival. The quartermaster (`Job == "quartermaster"`) answers the turn-in in person when within 20 m —
  `village.festival.planned`, `Kind = Addressed` (a direct reply), `Gesture = Cheer` — and VEGA says
  `vega.festival.planned` ({0} = the settlement, kind 3). Already there in the window → the party starts right away and
  the "planned" lines are skipped. While pending, `FestivalPendingHero(settlement)` names the hero (chatter, §13).
- **Start** (`TickVillageFestivals`, Guard-registered after `TickVillageLife`: the tune's notes every tick, a pass once a
  second per world). A pending festival starts when its hero is joined on this world, on foot, not observing, within
  64 m of the **square** and the local day there is in [0.60, 0.95) — it waits forever otherwise (no FOMO). The square
  (`FestivalAnchorFor`, computed once the hero is near, cached per run): the layout centre (`Min + Width/2, GroundY + 1,
  Min + Length/2` — where `SettlementGenerator.StampCentralFeature` paves the 3×3 plaza; the box centre for a settlement
  without a layout) when a ring fits there (≥ 4 of 8 standable spots at radius 3 with no wall between them and a point
  2 m from the middle — a kit grid with a closed centre puts a house there); else the `npc` marker nearest the centre,
  else the `mission_board` marker, else the centre anyway.
- **The party** (180 s, runtime only — `Held` is saved at the start, so a restart mid-party simply ends it). Attendees:
  the settlement's `RoutineEnabled` people (`BaseId == 0`, no guardian, not `VisitingAway`, no guest) within 64 m of the
  square, nearest first, at most 24. `SeatFestivalRing` sorts them by their angle around the square and gives each a ring
  spot — radius clamp(1.5 + 0.25·n, 3, 6), a little in/out/sideways when blocked, else where they stand.
  `ApplyRoutinePhase(npc, NpcPhase.Festival)` sends them there (`npc.activity.celebrating`); `RoutinePhaseFor` keeps
  answering `Festival` while the run lists them, and `MoveNpcs` (a branch before the chatter one) keeps an arrived
  attendee standing, facing the square. Attendees neither chat (`CanStartChatter`) nor greet passers-by
  (`MayGreetInPassing`). After the end the next routine check (≤ 2 s) returns everyone to their phase.
- **Cheers** every 5 s, ONE per festival (NO SOUND JUMBLE): a random attendee (one already in the ring while two or
  more are; never the same voice twice in a row) — `BroadcastNpcLine(…, 32 m, Kind = Cheer, Gesture = Cheer)`, the
  lines of `village_life.json` `festival.cheers` in order, `{player}` = the hero, per receiver language.
- **The tune** at the start and every 45 s: eight positional `SoundFx` notes `note_1_{0,2,4,7,4,2,4,7}` (the melody
  block's bell, synthesized by the client's `ProceduralAudio`), 0.35 s apart, at the square + 1.5 m, to every player of
  the world (not in space) within 64 m. No client change.
- **At the start, once:** the quartermaster's present (`festival.gift`: lanterns ×6, flower pots ×2, a gold ingot) via
  `GiveFestivalGift` — milestone `festival_gift:<key>`; a full bag sets `festival_gift_due:<key>` and says
  `village.festival.bag_full`, and the next E-talk to that quartermaster with room hands it over
  (`TryGiveOwedFestivalGift` at the top of `HandleTalkToNpc`, `village.festival.gift_later`, Kind Addressed). The
  thanks (`village.festival.thanks` + the item list on its own line) is a bubble (`Kind = Welcome`) within 20 m, else a
  chat message. Then `AddStanding(hero, NpcKeyForNpc(attendee), FestivalStandingBonus = 6)` per distinct attendee key,
  a `festival` deed, and 6 s later VEGA's `vega.festival.started` (so the quartermaster is heard first). No block is
  changed.
- **AI** (hosted worlds): when the festival is planned, `PrewarmFestivalLines` asks in the HERO's language for the
  cheers (`cheer`, key `cheer|<settle key>|p200|<locale>|`, LineCount = the authored count (6), ≤ 60 characters, one
  "villagers" speaker) and the quartermaster's thanks (`festival_thanks`, key
  `festival_thanks|<settle key>|p<qm voice>|<locale>|`, one line ≤ 110), priority Personal, `{player}` allowed and
  required, facts = the chain steps the hero finished there ("{player} brought the village iron ore", "{player} built
  new lights for the village" …, no numbers). At the start a cached variant is used (filled per receiver), else the
  authored lines; other languages use a cached variant if one exists. VEGA's lines stay authored.
- **Content.** `GameContent.Validate` checks the gift's items and counts and that the cheer keys are distinct and
  non-empty; `VillageFestivalTests` checks that every line resolves in en+de, the cheers stay ≤ 60 characters with only
  `{player}` and no digits.

## 16. Talking with a player — the conversation's life (`GameServerNpcDialogs.cs`, #2616)

- **Where it lives.** `PlayerSession.Npc.Conversation` (`NpcConversation`: the NPC **object**, the world's location id,
  the dialogue, the node, start and last-active time). It exists only while the client shows reply choices:
  `HandleTalkToNpc` and the wish offer open it (`StartNpcConversation`) for a step with choices; an end node, a node without
  choices, the client's leave, a new E-talk (which closes the old panel), walking away, a world change, the NPC leaving the
  world and a disconnect end it (`EndNpcConversation`). NPC ids restart at 1 on every world and every respawn — holding
  the object instead of the id is what stops a stale talk from applying world A's consequence to world B's NPC.
- **One validity rule** (`NpcConversationValid`), used by every reader — the choice, the sweep, the passing greeting's
  "in a conversation", `NpcInPlayerDialog` (village chatter, the visiting-neighbour pick): the player is joined, not in
  space, on the talk's world (the active one); the NPC is still in `_npcs` by reference and not `VisitingAway`; the
  distance (`WrapDistSq`, both seams) is at most talk reach 5 + 2 m. The talk reach itself (`HandleTalkToNpc`, the
  reporter's interview answer) wraps too (#2613: the home pad lies on X = 0).
- **The sweep.** `TickNpcConversations` (1 Hz per world, right after `TickNpcs`): a dead conversation ends and the client
  gets `NpcDialogState { End = true, Action = "close" }` (`NpcDialogState.ActionClose`) — only a client announcing
  `ClientFeatures.DialogClose1` (`dialogclose1`, `NetworkClient.ClosesDialogs`, set by the Unity client; local players
  have it): an older panel would pop open again to show it, so it keeps its old behaviour. A talk whose player left its world is ended by
  whichever world ticks (its own may no longer tick); the full rule runs on the talk's own world.
- **The leave.** `NpcDialogUi.Close()` sends `NpcDialogChoiceIntent { ChoiceIndex = -1 (Leave), NpcId }` while the panel
  still offered replies — every released server already dropped the dialogue on a negative index, so there is **no new
  intent and no codec tag**. `PausedMayHandle` lets only the leave through a singleplayer hold (Esc closes the panel as
  the pause menu opens); a real reply still waits. A choice or leave naming another NPC than the conversation's is a
  late one for an earlier panel and changes nothing (`NpcId` 0 = an older client: the current conversation). The
  server's close only hides the panel — no leave goes back.
- **The NPC while talking** (`HoldNpcForTalk`, renewed by the sweep in 2 s steps, so a talk that ends without a word lets
  go on its own): it stands still and faces the player (`AttendUntil/AttendPos`; `ServerNpc.TalkHoldUntil`, a branch in
  `MoveNpcs` before the festival one keeps a walk it was on waiting without counting as stuck), and `TickNpcRoutine` skips
  its phase check and job — for at most `NpcTalkHoldSeconds` (60 s) after the talk began. Then the routine may walk it on,
  and walking out of reach ends the talk. Chatter skips it (`AttendUntil`, `NpcInPlayerDialog`), it greets no passer-by.
- **A talk always answers (#2673).** `PickDialog` takes the first match in `data/dialogs.json` order, so the stage-free
  hellos (`vendor_hello`, `quartermaster_hello`: *What do you sell?* / *What kind of work?*, *Any news?* with
  `standing:1`, *Bye*) sit **after** the favours and the smalltalk (`known`/`trusted`) — a regular still gets those first,
  a stranger the hello. Every NPC the client asks "Trade or talk?" (role `vendor`: the classic post, station and visiting
  traders, the trading professions, the travelling merchant, lodge folk and wanderers) has a dialogue a stranger can open
  (`NpcDialogTests.EveryNpcOfferedTradeOrTalk_HasADialogueAStrangerCanOpen`). When none applies, `HandleTalkToNpc` greets
  with `EmitGreeting(explicitTalk: true)`: inside the 25 s greeting cooldown — which "Trade" (`NpcGreetIntent`) or the
  previous talk armed — it still sends the plain line (`SendPlainGreeting`: a cached AI line, the stage greeting or "" for
  the client's role line) with a new bubble id, but no story thread, treasure hint or AI request and no re-armed cooldown.
- **Never a silent E (#3089).** The client offers a talk within `InteractionReach.Talk` (5 m) — the same number as
  `NpcTalkRange` — and the server takes it with `NpcTalkLatencySlack` (0.75 m) for the position it heard last; beyond
  that it answers `srv.npc.talk_far`, and for an NPC that is gone (or away visiting) `srv.npc.talk_gone`.
- **The base's people (#3089, `GameServerResidentTalk.cs`).** Every base job has lines of its own: the two posts by role
  (`vendor_hello`, `quartermaster_hello`), the professions by job, `resident_guard`/`_gardener`/`_craftsman` and
  `resident_lumberjack`. A resident without a post in a base with a focus talks under the dialogue job
  `focus_<focus>` (`DialogJobOf`: `resident_focus_miner`, `_market`, `_radio`) — those entries sit before
  `resident_home` in `data/dialogs.json`, since the first match wins. The quartermaster's *Show me the jobs!*
  (`quartermaster_hello.c_jobs`, consequence `missions`) ends the talk with `NpcDialogState.ActionMissions`; the client's
  `NpcDialogUi` closes the panel after the line (or when the player closes it) and opens the Missions tab on the jobs on
  offer (`GameMenu.OpenMissionBoard`). Three replies at most: the panel shows no more.

## 16a. What E does — one pick for the key and the prompt (#3088)

`InteractResolver` (Client.Core) turns `InteractFacts` into one `InteractKind`. The player rig gathers the facts once per
on-foot frame (`PlayerController.InteractTarget.cs`: `PublishAimState`, `ResolveInteraction`), publishes the pick
(`GameBootstrap.Interaction`, `InteractNpcId`, `InteractionFrame`), and both E (`RunInteraction`) and the HUD's prompt line
(`HudUi.Interact.cs`: `OnFootPrompt`) act on it. The rule is **aimed beats nearby**: the person under the crosshair, then the
aimed blocks in E's old order (own beacon, own base core, base pad, station core, crate, Crystal Net device, bio lab, bed /
crew bunk / heal tank, seat, mission board — world or own-ship cell within 4 m), the ship station looked at and the hand
door looked at; then what stands near (beam pad, nearest hand door, data cube, factory terminal, net fragment, the ship
station within 3 m, a trader, the nearest person). A door, a data cube, a fragment and a factory carry their own world
label, so the prompt line stays empty for them (or says *Look at … to talk* when a person is near); the stash line adds
*E open crate* only while E's pick is the crate. Boarding an own speeder still comes first (its own E path) and its prompt
leads the line.

## 17. Out in the wild — lodge residents and wanderers (#2639)

People who live outside the settlements have their own page: [WILDERNESS_FOLK.md](WILDERNESS_FOLK.md). In terms of this
page: a **lodge resident** is a profession NPC (Role `vendor`, `Job` gatherer / miner / woodcutter / hunter, its own `Theme`)
with `RoutineEnabled` — day at the yard, evening on the bench by the campfire, night in its bed — whose job runs in
`TickNpcJob` through the generic work cycle `TickNpcWork` (`NpcWorkSystem.cs`; `ServerNpc.LodgeKey`, `WorkState`);
its `NewsPlaceKey` is `l:<lodge>`, its dialogues have home `lodge`, its person key `lodge:<world>:<x>:<z>#<slot>` follows the
villager standing rules. A **wanderer** runs the same work cycle without a routine and leaves like a base guest.

## Tests

`NpcPassingGreetingTests`, `NpcWelcomeBackTests`, `BaseNewsRelayTests`, `VegaChatterTests` (§12),
`VillageChatterTests`, `VillageLifeContentTests`, `VillageLifeAiTests` (§13), `DeedNewsTests` (§14), `VillageFestivalTests` (§15),
`NpcConversationLifecycleTests` and Client.Tests `NpcDialogLeaveTests` (§16), `BaseResidentTalkTests` (§4, §16: the
quartermaster's jobs, the talk reach, the focus and lumberjack lines, the base board's stand-alone job, the idle board's
hint), `ShipMissionBoardTests` (§4: the ship's board) and Client.Tests `InteractResolverTests`, `NpcAimTests`,
`InteractWiringTests` (§16a),
`NpcProfessionTests` (table, kits, settlement staffing, content, clinic/streamer/reporter/tamer at a base, Safe-mode
interview, shop room), `NpcGridPathTests`, `BaseResidentsTests`, `NpcBedAssignmentTests` and `StationCrewBedTests` (§6a,
§3, the bulkhead rule), `NpcRoutineTests`, `SickDayTests` (§6c), `NpcJobsTests`, the station-night case in
`PlayerStationReportsTests`, the village-bed case in `SettlementNpcTests` (Slow). The shared arena is `NpcLifeWorld`.
