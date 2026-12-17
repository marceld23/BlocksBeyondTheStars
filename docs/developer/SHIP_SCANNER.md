# The ship scanner — readouts, planet overview, tiers, life pods and anomalies

Epic #2243 (parts #2237–#2241), branch `feat/space-scanner-wormholes`, 2026-10-04. The same epic carries the
wormholes ([WORMHOLES.md](WORMHOLES.md)) and three fixes (#2233, #2235, #2236). Status: implemented (see
[../../TODO.md](../../TODO.md) for the live Done/Open status). No terrain-generation bump and no protocol bump: the
wire changes are additive fields plus one new message (`WormholeTransitIntent`, id 285, see WORMHOLES.md).

## 1. Goal

Every ship can look at things in space. The scanner is the last slot of the flight hotbar (next to the laser and
the tractor beam); the player points the nose at something and holds fire. What it reads depends on the target:

| Target | Readout |
|---|---|
| planet / moon | the **overview card**: air, temperature, gravity, weather, water, lava, plants, animals, machines, terrain, structures, frontier and a danger level — and, from tier 2, the ore report |
| asteroid, station, wreck, life pod, bandit, Guardian machine | a sentence plus a few traits in the HUD scan panel (a wreck lists its contents, a machine its threat) |
| anomaly | knowledge + a field record (only the scanner reads it — the old "fly close" path is gone) |
| wormhole | where it leads (the pair becomes known, see WORMHOLES.md) |

The scanner has four **tiers**; the cockpit is tier 1, the `planet_scanner` module ("Deep scanner") tier 2,
the `quantum_scanner` tier 3 and the `guardian_scanner` built into the two Guardian ships tier 4 (§5a). Each tier
scans faster, reaches further and reads more.

## 2. Design rules

- **The server is the truth.** The client only picks a target and shows a charge; on completion it sends the
  existing `ScanEntityIntent` (space objects) or `PlanetScanRequest` (bodies). The server checks range, scannable
  kind and a per-target cooldown, then awards knowledge and answers. A modded client can't scan across the system.
- **Data-driven tiers.** Range, scan time and tier are module **stats** (`scanner_strength`, `scanner_range`,
  `scan_time` in `data/ship_modules.json`); `ShipScannerRules.For(modules, lookup)` picks the strongest. A new
  tier is a new module row, no code.
- **Upgrades replace, never stack.** `ShipModuleDefinition.Replaces` (data, e.g. `quantum_scanner` →
  `["planet_scanner"]`, also `ai_core_mk3` → `["ai_core_mk2"]`): building the new module salvages the old one
  (50 % back, like a manual removal) and the build is refused with `srv.module.superseded` if the newer one is
  already fitted. The rule lives in the module build path, not in the scanner.
- **Knowledge once.** Every first reading goes through the player's `Scanned` ledger: space objects
  `KnowledgeSpaceObject = 3`, a body's first overview `KnowledgeBodyOverview = 2` (ledger key `body:<id>`), a
  wormhole `KnowledgeWormhole = 8`, an anomaly through its own key (`AnomalyScanKey`).
- **Kid-friendly, readable.** Danger is a level word (`calm` → `dangerous`), never a number; every row has an icon.

## 3. Server

| File | What |
|---|---|
| `Shared/Definitions/ShipScannerRules.cs` | `ShipScannerSpec` (tier, range, scan time, module key) and `For(...)`; `Cockpit` is the fallback (1 / 150 / 1.2 s) |
| `GameServer/GameServerShipScanner.cs` | `ShipScanner(ship)`, `TakeShipScanTurn` (per player+target, 0.3 s), `IsScannableSpaceObject`, `ScanNewSpaceObject` (pod / station / machine / bandit readouts), `ScannedIdsIn`, `BuildBodyOverview(body, planet, tier)` — its gravity row reads `WorldGravityOf` (`GameServerBodySize.cs`, #2697), the value the loaded world uses |
| `GameServer/GameServerScanning.cs` `ScanSpaceEntity` | kind check → range (`ui.scan.out_of_range`) → cooldown (`ui.scan.recharging`) → wreck / wormhole / anomaly / other |
| `GameServer/GameServerPlanetScan.cs` | no module requirement any more; rows + danger for every tier, ores from tier 2, rare ores and data caches from tier 3; bodies of the current system only |

`SpaceState.ScannedIds` tells the client which entities of the instance this player has already read (so a
rescanned pod says "known", a known wormhole names its twin). The overview travels as `NetOverviewRow[]`
(`Topic`, `ValueKey`, `Level`, `DetailKey`, `Extra`) inside the existing planet-scan answer; everything is a locale
key, so the card renders in the player's language.

**Missions.** The asteroid survey and the `relay_survey` chain scan space objects; they were uncompletable while
only wrecks/anomalies were scannable and are completable again. `relay_survey_1` is `firstOnly` (#2238).

## 4. Client

| File | What |
|---|---|
| `SpaceView.Combat.cs` | the hotbar (`RebuildSystems`) always ends with the scanner (`Kind "scanner"`, icon from `CurrentScanner().ModuleKey`); the old fallback laser is gone |
| `SpaceScanner.cs` | targeting (entities + landable bodies in range; 12° auto-aim cone with auto-aim on, 4° off; with nothing on the nose, a scannable object held by the flight target lock is taken without aiming, #2277 — the nose always wins over the lock), lock stickiness while charging (#2247), hold progress, the lock HUD (the shared `SpaceTargetFrame` of `SpaceTargetHud.cs`, #2283: corner brackets, an empty ring track from the lock on, the filling ring, name + distance in instrument km + the "Hold {fire}: scan" line), `ChargeFx`, `CompleteScan`, the early-release line and VEGA hints. The frame, its label and the effects sit on the drawn model (`ScanDrawWorld` → `SpaceTargeting.ScanAnchorFor`: model, else voxel hull, else the server position) and the frame is drawn in `LateUpdate` after the camera's shake (`DrawPendingScanLock`, #3922); range checks and the choice of target stay on the server positions |
| `PlanetOverviewCard.cs` | the right-side card for EVERY ship readout (#2247): a planet's rows with `ov_*` icons and level colours, or an object's readout (sentence, traits, threat, knowledge); a refusal shows as a short notice; auto-fades after 18 s (6 s for a notice) |
| `ScanReadoutText.cs` | the readout's words (title + description from the structured payload) — shared by the card and the hand scanner's HUD panel |
| `HudUi.Scan.cs` | the hand scanner's panel (bottom left) — hidden in the space view and never fed a ship readout (`Game.LastScanFromShip`) |
| `CraftingTechShipUI.Map.cs` | the planet-scan button for every ship (`AddPlanetScanSection`, also in the Ship tab); the report (`AddPlanetScanReport`) reads from `Game.PlanetOverviews` |
| `GameBootstrap.cs`, `GameBootstrap.Knowledge.cs` | `PlanetOverviews` cache, `OpenOverviewOnNextPlanetScan`, `SpaceSystemPingUntil` (declared in the core file); routing a piloting `ScanResult` to the card, the knowledge toast and the first-card VEGA line (the scan handlers in `.Knowledge`) |

**Making the hold discoverable (#2247).** The first playtest scanned and "saw no result": the trigger was tapped, not
held, so nothing reached the server — and the bottom-left HUD panel kept showing the last *surface* scan (its
"scanner in hand" test read the frozen on-foot hotbar) under VEGA's objective chip. Since then: the lock shows an empty
ring and *Hold LMB: scan* (pad RB, touch FIRE) until the ring runs; letting go early shows *Keep holding until the ring
is full* for 2.5 s and VEGA says it once (`vega.hint.ship_scan_hold`, client flag `ShipScanHoldHintShown`); the "every
ship has a scanner" tip runs on the first flight whatever system is selected; the first planet card gets
`vega.hint.planet_card` once; and the on-foot controls line is hidden in the space view (it ran under the flight
overlay's own line).

**Tier 3 system sweep.** With the Quantum scanner and no target under the nose, holding fire charges a ping
(8 s cooldown): a wide pulse, and for 60 s the radar pins every scannable object of the system at its rim
(`Game.SpaceSystemPingUntil`). It is a client presentation of data the client already has; nothing is revealed that
the instance did not already send.

**Effects and sounds.** The charge fans four beams from the nose to the target's corners, sweeps a holo plane and
pulls motes back; completion runs `FxScanWave` over the target, a flash and a short FX light. The colour comes from
the module's data-driven `fx` look (cockpit cyan, Deep scanner teal `#4dffc8`, Quantum gold `#ffe08a`); remote
players see the scan through the existing ship-FX relay (`FxActionKinds.Scan`). Sounds: `ship_scan_lock`,
`ship_scan_charge`, `ship_scan_complete`, `ship_scan_hostile`, `planet_scan_overview` (ElevenLabs, see
[SOUND_DESIGN.md](SOUND_DESIGN.md)). Icons: `item_ship_scanner`, `item_quantum_scanner`, `item_sensor_lens`,
`item_quantum_sensor` (OpenAI via `tools/ai-assets/gen_item_icons.py`) and the overview row icons `ov_*`
(procedural, `tools/ai-assets/gen_hud_icons.py`).

## 5. Tiers and content

| Tier | Module | Stats (strength / range / time) | Unlock | Component |
|---|---|---|---|---|
| 1 | `cockpit` | 1 / 150 / 1.2 s | every ship | — |
| 2 | `planet_scanner` (now "Deep scanner") | 2 / 300 / 0.8 s | blueprint `planet_scanner` | `sensor_lens` (workshop) |
| 3 | `quantum_scanner` | 3 / 500 / 0.5 s | blueprint `quantum_scanner` (needs `planet_scanner` + `radar_array`, 120 knowledge) | `quantum_sensor` (workshop) |
| 4 | `guardian_scanner` ("Guardian scanner") | 4 / 600 / 0.4 s | built into the Guardian drone and the Guardian UFO only (`builtIn`, replaces tiers 2 and 3) | — |

Ranges are flight-frame units (the same frame as the instance entity positions). Old saves keep a fitted
`planet_scanner`; it simply became tier 2.

## 5a. The Guardian scanner — structures and settlements (tier 4, #4437)

Tier 4 reads everything tier 3 does and adds **what stands on a body**. It still reaches the bodies of the current star
system only, and it still never loads a world: it reads what the body's first load pinned in the save.

- **The planet scan** (`GameServerPlanetScanSites.cs`, `AddPlanetSites`). A body somebody has been on has its structures
  pinned — the placement records (`WorldMetadata.Placements`, one per instance, `Placed` false for "no spot here") and the
  rolled counts (`WorldMetadata.StructureCounts`). `StructureScanRules.Visited` is "the body has either". The report then
  carries `SitesKnown = true`, `SitesVisited` and `Sites` — one `NetPlanetSite { Kind, Count }` per shown kind with the
  number of placed records, in the order of the data file. A body nobody has been on reads `SitesVisited = false` and the
  card says "Nobody has been here yet" instead of rows. Below tier 4 the three fields stay at their defaults.
- **Shown and hidden are data** (`data/scan_structures.json`, `Shared/Definitions/StructureScanRules.cs`, on
  `GameContent.StructureScan`). `shown` lists what stands in the open (settlements, cities, ruins, wilderness huts, pioneer
  outposts, factories, bandit camps, SPS labs, guide towers, monuments, giant buildings, the sites of a lost civilization,
  intercity stations and abandoned stations, the ship wreck, giant ship wrecks, fallen Guardian giants); `hidden` lists
  what the player is meant to find (vaults, chests, data cubes, the Guardian core, buried G.D.S. ruins, text tablets, the
  one-of-a-kind sites and the Sounder sites) and the rail line's track. An entry ending in `:` is a prefix (`civ:`,
  `unique:`, `sounder:`) and reads as the word before it. Two kinds come from the settlement record: `city` (its template
  starts with `city:`) and `ruin` (pinned as ruined). A kind in neither list is hidden.
  `StructureScanRulesTests` reads every placement-record call of the server's source and fails while a kind is undecided,
  and while the file names a kind the server never places. Hunter camps write no placement record, so the scan never sees
  them.
- **Words.** `ui.overview.sites.<kind>_one` / `_many` (`{n}`), the game's singular/plural pair; `ui.overview.sites`,
  `ui.overview.sites_unvisited`, `ui.overview.sites_none`, `ui.overview.tier_4`. `PlanetSiteText` (Client.Core) words the
  block for the overview card and the Map tab report.
- **The landing chooser.** `LandingPadList.Sites` (`NetLandingSite { Kind, Name, X, Z }`) lists the kinds of the file's
  `landingMap` (settlements and cities) of a visited body of the pilot's own system — only when the pilot's ship scans with
  tier 4, only on the chooser's request (`HandleRequestLandingPads`). Name and position come from the record: a city's
  plaza (a metropolis) or the middle of its grid, else the middle of a recorded footprint, else the record's origin.
  `LandMapSiteMarkers` draws a small framed settlement icon (lavender, a city gold) with the name under it, before the pads
  so a pad lies on top; it is a plain panel, never a button — information, not a landing target.

To show a new kind: add it to `shown` (in the place it should be listed), add its two count keys in `en.json` and
`de.json`; to keep it out, add it to `hidden`.

## 6. Life pods and anomalies (#2241)

Both used to render as the generic red placeholder cube. They now have their own models, built in
`SpaceView.Encounters.cs`:

- **Life pod** (`EscapePodView`): a small capsule with orange bands, a porthole with a waving figure, an antenna and
  a blinking beacon (`pod_beacon` loop). When the server removes it (rescue on fly-close), `OnEntityGone` plays a
  short tractor effect and `pod_rescue`.
- **Anomaly** (`AnomalyView`): a soap-bubble shell (`FxShell` with a property block) with glitching `Unlit/Color`
  cubes orbiting it and a calm hum (`anomaly_hum`); a completed scan calls `React()` — a ripple, `anomaly_react`,
  then a calmer state.

Both are static encounters (never interpolated), show on the radar (pod orange, anomaly a teal blip that shifts
colour) pinned at the rim, and on the system chart as markers and waypoint targets. VEGA mentions once that an anomaly
needs the scanner (`vega.hint.anomaly_scan`).

**Anomaly ≠ wormhole (#2588).** A player took the bubble for a wormhole and pressed E at it — nothing happened, and
nothing said why. So:

- **Named by kind, never "???".** The server spawns an anomaly with an empty `Name` (it used to be `"???"` — what an
  unknown wormhole's destination reads) and its scan readout carries `Display = "anomaly"`, which every client
  localizes through `ui.scan.subject.anomaly`. The client never shows an anomaly's entity name either: the radar rim
  (`SpaceEncounterLabel.Rim`), the chart marker, the lock frame (`TargetName`) and the scan card title
  (`ScanReadoutText.Title`) all label it by kind — so an older server that still sends `"???"` reads right too.
- **Approach / E explains it.** `AnomalyHint` (Client.Core) decides, `SpaceView.Encounters.cs` (`UpdateNearAnomaly`,
  `SayAnomalyHintOnInteract`) shows it as the HUD toast: flying within 28 flight units (twice the pod's rescue range)
  of an anomaly says `ui.space.anomaly_hint` ("An anomaly — not a wormhole. Pick the scanner and hold fire on it.")
  while it is unscanned, `ui.space.anomaly_read` once this pilot has read it (`SpaceState.ScannedIds`, or a scan sent
  this flight). Every approach speaks — the ship has to fall back beyond 40 units first, so circling on the edge does
  not repeat it — and E pressed with nothing else to dock, land on or fly through says it again; no two lines within
  4 s. Presentation only: the anomaly itself stays scan-only.

## 7. Tests

- `ShipScannerTests` — tier selection, reach per tier, anomaly knowledge once, readouts for pods / stations /
  machines / raiders, no scanning of drops and no hammering one target, the overview per tier (and without loading
  another body's world), the Quantum scanner replacing the Deep scanner, the content wiring.
- `PlanetScannerTests.Scan_WithoutTheModule_GivesTheOverview_ButNoResources` — tier 1 gets rows, no ores.
- `UniqueSiteTests.AnAnomaly_IsNamedByItsKind_NeverQuestionMarks` and `AnomalyHintTests` (Client.Tests) — #2588: no
  "???" name, the radar label by kind, the approach / E line with its range, rearm and cooldown.
- `NetCodecTests` — the golden message list (285).
- `GuardianScannerTests` (#4437) — tier 4 counts the shown kinds of a visited body and none of the hidden, the home body
  matches its pinned records, an unvisited body says so (and stays unloaded), tiers 1–3 get no structure block and the
  rest of a tier-4 report equals the tier-3 one, the pad list carries the settlements and cities only with tier 4, never
  for an unvisited body or another star system. `StructureScanRulesTests` — every placeable kind decided, no stale entry,
  the hiding places hidden, the words in English and German. `PlanetSiteTextTests` (Client.Tests) — the block's lines.

## 8. Adding things

- **A new tier:** add a module with `scanner_strength` above the last tier's, range, time, an `fx` look and
  `replaces` the previous tier; a blueprint and an icon, and `ui.overview.tier_<n>` (the card clamps the tier word to
  the highest it knows, `PlanetOverviewCard.BuildPlanet`). Server and client pick the rest up from the stats; what a
  tier reads beyond the stats is code (`>= 2` resources, `>= 3` secrets, `>= StructureScanRules.Tier` structures).
- **A new structure kind on a planet:** decide it in `data/scan_structures.json` (§5a) — the test fails until you do.
- **A new overview topic:** add a row in `BuildBodyOverview`, the locale keys `ui.overview.topic.<t>` /
  `ui.overview.<t>.<value>` and an icon — `PlanetOverviewCard.TopicIcon` maps a few topics to existing HUD icons
  (air, temperature, water, structures, frontier) and the rest to `ov_<t>`; a missing icon leaves the row without one.
