# Multi-world & system flight — how it works

Status: implemented (see TODO.md for live Done/Open status) · 2026-06-19

## Overview

In multiplayer, players can stand on **different planets** — and even be in **different star
systems** — at the same time. Within a system you fly **between planets manually and land on any of
them**; between systems you hyperjump. This combines two originally separate ideas: per-player worlds
(the multi-world core) and system-scale flight (the layer on top). The full P1–P7 design is shipped.

## How it works

- **Many worlds resident at once.** A `WorldManager` holds a `Dictionary<locationId, LoadedWorld>`
  (`_loaded`) plus an `Active` cursor. Each `LoadedWorld` bundles a `ServerWorld` plus its per-world
  runtime systems (creatures, enemies, flora, fluids, containers, structures, weather/time, wreck).
  Worlds load on demand, in one of two ways over the same list of steps (`GameServerWorldLoad.cs`): `LoadWorld` builds a
  world at once, `WorldLoadSystem` builds it a few milliseconds per tick while a pilot dives into it. A world under
  construction is not resident yet: `CreateLoading` makes it, `Adopt` puts it into the dictionary when its last step is done,
  `DropLoading` throws it away. A world is dropped (`Unload`) when its last player leaves (the caller checks
  `OccupiedLocations()` first). Whatever still sits idle, such as a world loaded for a dive that was called off, goes after 300 s, and
  at most two wait for that. So memory scales with *occupied* locations, not the whole universe.
- **Weather outlives residency (#2173).** Every body of an occupied system carries an ambient `WeatherSim`
  (`GameServerAmbientWeather`): a loading world ADOPTS its body's sim instead of starting fresh, and an unloading
  world leaves it in the ambient table, where it keeps advancing at 1 Hz. So the weather seen from orbit is the
  weather you land in. See [PLANET_VIEW_AND_WEATHER.md](PLANET_VIEW_AND_WEATHER.md).
- **An Active cursor, not parallel execution.** GameServer reaches per-world state through forwarding
  members that all read `_worlds.Active.*` (e.g. `_world => _worlds.Active.World`, `_creatures`,
  `_fluidLevel`). The Tick loop walks `OccupiedLocations()` and calls `SetActiveWorld(locId)` before
  ticking each one, and incoming messages set the cursor to the sender's world first. So worlds are
  resident simultaneously but processed one-at-a-time via the cursor — not truly concurrent.
  Since #2235 this also holds for the two pieces that used to be server-wide: every `ServerWorld` owns its
  **`WorldGenerator`** (`ServerWorld.Generator`, cloned from the startup template; `GameServer._generator` reads
  the active world's, and a temporary `_bodyGeneratorOverride` serves other-body reads such as the planet
  overview or the ambient weather of a body nobody stands on), and the station staff check runs on
  `LoadedWorld.SinceStationStaffCheck`, so two loaded stations no longer share one timer.
- **Per-player location.** Each session carries a `CurrentLocationId`; mining/placing/streaming/
  presence all operate on the world resolved for that session (the cursor is pointed at it first).
  `WorldReset` is sent to the moving player only, never broadcast. `SwitchActiveWorld` still exists but
  is now only the startup/default-body helper (sets `_meta.ActiveLocationId` + loads it); per-player
  travel moves just that one player (`MoveSessionToBody` in `GameServerBodyArrival.cs`).
- **Three places a pilot can be.** On a body's ground, in a space instance, or in the air over a body: then the player is in the
  body's world like everybody there, but no ship of theirs is placed. Rules about people on the ground ask `OffGround`, not
  `InSpace`. See [ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md).
- **Per-player ship.** Ship state (cargo, modules, hull/shield) is per player. A player's ship is
  placed into their current world as a structure OBJECT at their own place — a landing pad, a base pad or a free spot on
  open ground (`PlayerSession.Claim`); each `LoadedWorld`
  keeps a `Dictionary<string, LandedShip> LandedShips` keyed by player id (there is no
  `WorldManager.ShipStamps` / ship cursor). Two players on one planet each get a separate ship at
  distinct start positions. Docking and trading share one range check (`PlayersTogether`, each with its own
  range): on foot the same world and the positions there, in flight the two players' poses in ONE flight space
  (ship, or suit on a spacewalk) — `State.Position` keeps the stale surface spot while flying — and one flying,
  one on foot never counts as together (#2711, #2720). Docking alone (`CanDockTogether`, request and accept alike)
  also counts a player who walks inside their own ship while it floats parked as out in that flight space, at the
  parked ship's pose (#2723) — so a pilot docks with a friend who already stepped inside, and two friends each
  walking their own floating ship dock too. Trading keeps the plain rule.
- **Walking inside the ship in space.** `EnterShipInterior` loads the pilot's own void world `shipint:<id>` with
  the ship structure placed in it and records the way back in `_inShipInterior` (the instance, the ship's parked pose,
  the body under the flight). While that record exists the hull floats **parked** for the other pilots and keeps the
  flight instance loaded (#2431). The record is session state: a disconnect forgets it (`ForgetShipInterior`, #2722 —
  it used to survive a rejoin, so walking out of the landed ship on the planet started a spacewalk and the planet air
  did not count), and a join drops anything a previous session left behind.
- **The docking visit (#2723, `GameServerShipVisits`).** Docking means a visit and nothing else (no shared cargo, no
  coupled flight). Ship interiors are per-owner worlds, but presence, doors and block broadcasts are per world, so a
  guest can share the host's `shipint:<host>`. `VisitShipIntent { HostId }` (NetCodec 304) is allowed while docked, in
  one flight instance, within `DockRange`, with the host's ship floating parked (host inside it or on a spacewalk —
  a host at the helm is refused and told a friend wants to come over). The visit parks the guest's ship exactly like
  stepping inside it (`ParkShipForWalkabout` — the guest keeps their OWN `_inShipInterior` record), places the host's
  hull in the host's world when the host is out on a spacewalk, and loads the guest at the host's heal tank with
  `WorldReset.ShipOwnerId = <host>` (empty in the own interior and everywhere else). Visits live in memory only
  (`_shipVisits`, guest → host; docking is 1:1, so one guest per host) — no save change, no protocol bump
  (`DockStatus.CanVisit` tells a client the server can do visits).
  - *From inside the own ship (#4897, `GameServerShipNeighbours`):* there is no flight view in there, so the client cannot
    see who is in range. The server looks once a second for every player inside their own floating ship and sends
    `ShipNeighbour` (id 405) when it changes: the docked partner, else the nearest pilot who is not docked, within `DockRange`;
    empty when there is none or the player left. `Ship` says `parked`, `flying` (at the helm) or `one_seat`. Client:
    `ShipNeighbourRules` decides what K does (dock, go over, ask), `PlayerInteractions.Neighbour.cs` does it. It is a hint
    only; `RequestDock` and `VisitShip` check everything again. An older client drops the message.
  - *Home:* `EnterShipIntent` (or the pause menu's `ReturnToShipIntent`) and walking out of the host's hull load the
    guest's own interior from that kept record; `ExitShipIntent` or a launch goes straight to the guest's own helm.
  - *Sent home before the host's ship moves:* the host takes the helm or launches (`ReturnToFlight`, `EnterSpace`),
    switches ships, leaves the flight (also by boarding a station or a derelict from a spacewalk), dies or quits, either
    side undocks (the host's U is "send home"), plus a 1 Hz check (host joined, still docked, ship parked in the guest's
    instance, same active ship). Stepping out through the airlock is no move — `EnterSpace(airlock: true)` keeps the
    guest aboard. A dying or quitting guest's visit is just forgotten — the respawn or the quit moves them. The host's
    "a friend wants to come over" line is throttled per guest.
  - *One hull per interior:* a `shipint:` world only ever holds its owner's ship, so the landing-pad occupancy check
    ignores everyone there (`PadOccupiedByOther`) — a guest holding the same pad index used to push the host's hull to
    another pad when the host came back in.
  - *Shared coordinates:* every ship interior uses the same coordinates, so a pose the client sent from the interior it
    just left passes the spawn gate. `MoveIntent.WorldId` (stamped by `NetworkClient` with the last JoinAccepted /
    WorldReset) lets the server drop poses from a world it already moved the player out of; for an older client a pose
    from outside the hull is ignored for a moment after any switch into a ship interior (`StaleShipInteriorPose`).
  - *Look only:* the dispatch refuses world edits from a guest (`@srv.visit.look_only` — the void around the hull
    included), ship stations refuse a guest, and `ShipLabAboard` ignores a guest's own lab module; travel and teleports
    ask the guest to go home first. The guest's air follows "inside a parked hull" like any visitor on a planet
    (`UpdateAboard` measures the host's hull), so an unsealed extension holds none.
- **Per-launch-body flight space.** The space instance is keyed by the **launch body's location id**
  (`"space:" + locationId`), not by system id. Players who launch from the same body share that flight
  space and see each other; the flight view still receives the whole system's bodies (`SendStarMap`) so
  you can fly toward and land on any of them. (A system-wide shared flight space is not yet the model.)
  Pilots of the system's OTHER instances reach a pilot only as a navigation target (#2737):
  `SpaceState.SystemPilots`, their poses converted into the receiver's frame with the star-map offset of the
  two anchor bodies × `SystemBodyLayout.FlightViewScale` — lockable and on the radar, never a ship in the
  scene (see SPACE_COMBAT_CONCEPT.md → *Target lock*).
- **Land anywhere in the system.** Bodies carry seeded positions (added to `CelestialBody` /
  `NetBody`). In flight the ship detects a body's approach zone and offers "Land on <body>": the pilot picks a pad on
  the landing map, and leaving space with a destination body id moves just that player to that body — no global reset. Or the
  pilot flies on into the body's sky and lands anywhere ([ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md)). Leaving
  without a destination returns you to where you launched.
- **Inter-system travel = hyperjump.** The star map + the `jump_generator` ship module drive system
  selection (`HyperjumpSystemIntent`, NetCodec 117 → `HyperjumpToSystem`); the jump moves the player's
  flight space to the target system (others stay put), arriving in flight anchored on the target's
  first landable body. The warp VFX (`HyperspaceWarp`, client) covers the transition; it is triggered
  by the client's `HyperjumpStarted` event. The flight chart's **Hyperspace tab** (`SpaceMap` +
  `GalaxyChartWidget`, #1603) draws every system at its `MapX/MapY` — stars only, in the server's
  per-system `StarColor` (#1604) — and offers the same `HyperjumpSystemIntent` from a selected star; the
  finale system is placed out past every other star (`GuardianFinaleMapPosition`, #1605) now that map
  positions are visible. Pure projection/name rules live in `Shared/World/GalaxyChartLayout.cs`.
  *Zoom and hosts* (#3129/#3130): `GalaxyChartLayout` also holds the zoom math — a `GalaxyChartView` (zoom × the fit
  scale, the map point in the middle), zoom about the cursor, pan, a clamp that pins zoom 1 to the fitted chart, the
  zoom limit from the closest star pair and the label de-overlap. The widget (`GalaxyChartWidget` + `.View.cs`) keeps its
  marks and only moves them; `EnableInteraction` turns on wheel/drag/click (uGUI handlers, so a parent scroll view never
  steals them) and the − / + / Centre / All buttons, and raises `StarClicked`. `GalaxyChartStars` builds the stars (name
  gate, own names, colours, party, lanes, known wormholes) for both hosts: the flight chart's Hyperspace tab and the
  travel screen's System | Hyperspace switch, where a star click selects that system like the sidebar. The place rows
  of both screens (own name, original name, colour mark) are `PlaceDetailRows` / `PlanetMarks` (#3131); the travel
  screen's "Set as destination" sets `SpaceWaypointId` before the launch (#3132).
  *Which colour a star has* (`Shared/World/StarColors.cs`, #3123/#3124): the classes are dealt per galaxy, not rolled
  per system — every block of four procedural systems (`sys0`–`sys3`, …) holds one cool star (blue / blue-white), one
  warm one (orange / red-orange / red dwarf) and two calm ones (white / sun-like / yellow) in a per-world shuffled order,
  each blended up to 35 % toward a neighbour of its own class. A star depends only on the world seed and its system
  index, so a frontier that grows keeps its colours; the Guardian finale and a location outside the galaxy take a hash
  pick on the same ramp. The star map, the planet sky (`InitWeather`) and the ship interior all call
  `GameServer.StarColorOf(system)`. Rolled from the name hash per system, one twelve-system galaxy in 400 had no blue or
  red star at all — a playtest explored all twelve and met only white and yellow suns.
  *Generation 48 and later* (`WorldDescription.RareStarsGeneration`, the generation-aware `StarColors.ForSystem` overload) replace
  the dealt blocks, because they still promised neither a real red nor a real blue sun: two of the systems the galaxy
  starts with (`WorldDescription.StarSystemCount`), other than the start system, are picked from the seed as the red and
  the blue sun (`StarColors.PromisedSuns`); every other system except the start system has a small chance
  (`StarColors.RareShare`) of a further red or blue one; all others are ordinary suns from white to orange. The start
  system — the light of a player's first hours — always has an ordinary sun. Older worlds keep the dealt blocks exactly.
  *The star's colour in flight and in the cabin:* a jump in flight sends no `WorldEnvironment` — the environment keeps
  describing the world last landed on — so the flight view (its star billboard, the lens flare and the light on the
  ship) reads the colour of the star map's current system (`FlightStar`, Client.Core, #3075). Walking inside the
  floating ship loads `shipint:<id>`, which is no galaxy body (it resolves to no system) and stays resident across jumps,
  so `TakeShipInteriorStar` sets its sun from the body under the flight each time someone steps in (#3076).
- **Pack star systems (#3357).** A story pack may add star systems of its own (`systems[]` in its `story.json`, the
  Sounders' detuned Ornemis): one landable body (`<id>-world`, the pack's planet type) appended to the galaxy the first
  time any player may see it, its map spot pinned in `WorldMetadata.StampedFeatures` (`packsystem|<id>|<x>|<y>`) and
  re-appended at the end of `BuildGalaxy` on every start, so old saves get it too and it never moves. It is **per player**:
  `SystemHiddenFor(session, systemId)` keeps it off the star map and refuses a hyperjump (`@srv.space.unknown_system`)
  or a travel to its body unless the pack is active for that player and its `visibleIf` holds — or they are in it or
  were (a crewmate who flew along with the pilot is never stranded). Otherwise normal jump rules apply (a jump
  generator or a lane). `edge` placement sits past the frontier on a bearing of its own, `inside` at the emptiest spot
  among the stars; only procedural `sys*` systems count for both, and the Guardian's spot ignores pack systems.
  Code: `GameServerStoryPacks.Systems.cs`; authors: [STORY_PACK_AUTHORING.md §16](STORY_PACK_AUTHORING.md#16-what-a-side-pack-brings-besides-chapters-3347-3357).
- **Fixed star systems (#3969, #3970).** A pack system is one case of a fixed system: `data/systems/<key>.json` (Sol)
  declares a star, bodies with fixed orbits, sizes, gravity and drawn diameters, and when it joins (after the galaxy's
  N-th growth, or a story condition); it is pinned as `fixedsystem|<id>|<x>|<y>`. Every system carries its
  `StarSystem.Origin`; the body profile (`BodyProfile`) sizes every body. See [FIXED_SYSTEMS.md](FIXED_SYSTEMS.md).
- **Wormholes (#2242)** are the second way between systems: a `WormholeTransitIntent` (NetCodec 285) moves just
  that player's flight space to the twin system, next to the other rift, like a hyperjump without the module —
  see [WORMHOLES.md](WORMHOLES.md).
- **Scoped presence.** A player only sees remote players / NPCs / creatures in the same world (or same
  flight space). This is enforced server-side: presence/entity broadcasts filter recipients on matching
  `CurrentLocationId` (see `GameServerPresence.cs`) rather than carrying a scope-id field on the wire.

## Key files & classes

- `WorldManager` / `LoadedWorld` / `LandedShip` (`src/BlocksBeyondTheStars.GameServer/WorldManager.cs`)
  — the resident-worlds dictionary + `Active` cursor (`CreateLoading` / `Adopt` / `SetActive` / `Unload`) and the
  per-player `LandedShips` map.
- `GameServerWorldLoad.cs` (the steps of a world load, `LoadWorld`), `WorldLoadSystem` (the same steps spread over ticks, idle
  worlds), `GameServerBodyArrival.cs` (entering a body's world, booking the landing).
- `GameServer.cs` — per-session `CurrentLocationId`, `SwitchActiveWorld` (startup default),
  `SetActiveWorld`, `OccupiedLocations`, and the per-occupied-world `Tick` loop; the systems it runs per world,
  in order, are the `PerWorld` phase of the tick schedule (`GameServerTickSchedule.cs`).
- The per-world subsystems: `GameServerCreatures / Enemies / Flora / Fluids / Settlements / Weather /
  Wrecks / ShipStructure` and `ContainerSystem` — each reads the active world (`_worlds.Active.*`; a
  `*System` class through its host's `World`).
- `GameServerSpaceCombat` / `SpaceView` (client) — the per-launch-body flight space.
- `GameServerShipInterior` (walking inside the floating ship, `shipint:<id>`) and `GameServerShipVisits` (the docking
  visit, #2723) with `GameServerDocking` (`CanDockTogether`).
- `Galaxy.cs` (`CelestialBody.SystemX/Y/Z`) + universe generation — seeded per-body system coordinates.
- Networking: `NetBody` (system coords), addressed `WorldReset`, presence scoping by `CurrentLocationId`
  (server-side filter), destination body id on `LeaveSpaceIntent`, `HyperjumpSystemIntent` (NetCodec 117).

## Design notes

- **The WorldManager indirection (P2) was the keystone.** It was landed as a pure
  behaviour-preserving seam — every `_world` access routed through `WorldFor(...)` while the manager
  still held a single world — so the later multi-world and per-ship changes were incremental and
  low-risk on top of it.
- **Memory** is bounded by unload + save when a world is empty; apart from the occupied locations at most two idle ones stay resident.
- **Save compatibility / determinism:** persistence was already location-scoped
  (`LoadChunkEdits(planet, chunk)`, `landing_zone`, `SetLocationStatus`), so the multi-world model
  needed only additive fields; per-location seeding stays `seed ^ StableHash(locationId)`.
- **No cross-world entity leakage** is enforced by the per-world Active cursor + `CurrentLocationId`
  recipient filtering + per-player `WorldReset`, with tests that a player in world A never receives
  world B's entities.

## Known gaps / deferred

- Cross-world chat stays **global**; local/system chat channels are a possible later add.
- Larger-fleet space combat (remote ships/players fully rendered in the flight view, cruisers/bosses)
  is tracked separately, not part of this plan.
