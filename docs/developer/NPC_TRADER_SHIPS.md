# Peaceful NPC trader ships — how it works

Status: implemented (see [../../TODO.md](../../TODO.md) for live Done/Open status). Last updated 2026-10-15 (#2603,
planet-side arrivals).

## Overview

Ambient civilian trader traffic makes space feel **alive**: peaceful NPC ships warp in, cruise the system,
dock at a station or land on a planet, and their pilot then appears as a merchant you can trade with — for credits
(barter until v2026.12.3; credits since — see [ECONOMY.md](ECONOMY.md)). Traders
are invulnerable scenery, transient (no DB), and multiple can be active at once. Ship types are picked from
the content registry, so new ships are included automatically.

## How it works

**The key constraint — per-launch-body instancing.** A space-flight scene is an instance keyed by the body
the player launched from (`"space:" + locationId`). Entity visibility, voxel structures and remote-ship
designs are broadcast only to players *in that instance*, and instances are created lazily on first
`EnterSpace` and dropped when the last player leaves. So traders are simulated **only inside flight instances
that currently have players** — never a galaxy-wide background sim. (Two players "in the same system" but
launched from different bodies are in different instances and won't share a trader.)

**Traffic per system.** A deterministic `TrafficFor(systemId)` buckets each system into None / Rare / Often
from seed + system id (stations lean busier). This drives a per-instance spawn scheduler with a concurrent
cap (Rare ≤1, Often ≤3) and arrival cadence (~25–70 s Often, ~90–240 s Rare).

**Ship-type choice (future-proof).** Picks any non-starter type from `GameContent.Ships`, weighted by cargo
capacity so haulers dominate. New ship types in `data/ships.json` appear in trader traffic with no code change,
except wreck-only ships and ships with an [open cockpit](OPEN_COCKPIT_SHIPS.md).

**Lifecycle** (`GameServerSpaceTraders.cs`): warp **in** at the system edge → **cruise** toward a station or
through the inner system → **dock** (station) or **land** (planet) or warp **out**.

**A landing is seen (#3824).** A player wrote twice that they could not see where traders land: a trader with a
landing destination flew to a random point 40–100 units around the scene centre and left with the warp flash of a ship
that jumps away. Now `SpawnTrader` aims it at its body (`AimTraderAtBody` → `TraderApproachPoint`): the point on the
body's landing shell (`SystemBodyLayout.LandApproachDistance` — radius + keep-out + half the land band, where a
player's autopilot stops) on the side the trader comes from. There `TryLandTraderOnBody` reserves the pad as before and
`BeginTraderDescent` puts the trader into the phase `Descending`: it holds its pose for `TraderDescentSeconds` (5 s),
every pilot in the flight gets `SpaceWarpFx { Style = "descent", Subject = <pose id>, Body = <body id>, Seconds }` and
the line `srv.trader.descending` ("Trader … is landing on …"), then it leaves the scene without a flash. A trader that
finds no pad passes through and warps out as before.

*Where a body is in the scene.* The flight scene is laid out by the client (`SpaceView.Scene.cs`): the launch body
hangs at a fixed spot, the other planets at their scaled system coordinates, moons step outward from their planet and
overlapping bodies are nudged apart. The numbers both sides need live in `SystemBodyLayout` (Shared): `HomeX/Y/Z`,
`HomeDiameterFactor`, `OrbitDiameter`, `KeepOutMargin`, `LandBand`. `TraderBodyInScene` is exact for the launch body —
the one a trader prefers — and an estimate for the others (a planet's raw scaled position, a moon at its first orbit
slot). That is enough to fly to: the dive itself is drawn by the client at the body it really shows. Launched from a
moon, both sides place its planet with `SystemBodyLayout.HomeParentPosition` (#3919: its true direction, at its first
moon slot and never closer than its keep-out shell + `LaunchColumnClearance` to the launch column — the star map's
21.6 units put the climb's end inside the shell) and its sibling moons a slot above the launch moon (`NextMoonOrbit`);
the client's relax pass (`SeparateXZ`) also holds every other body clear of the launch column, and moons and rocks clear
of the star's ball (#4725, `StarPlace`; a planet moves by 15 units at most for it).

*The dive on the client* (`SpaceView.TraderDescent.cs`, numbers in `Client.Core/NpcDescentPath`): the ship named by
`Subject` is taken off its server pose and flown from where it is drawn to the surface point under it — slow off the
mark, fast at the end (`PositionAt`), shrinking to 12 % (`ScaleAt`; at the scene's compact scale a hull that kept its
size would sit ON the planet), nose down. In an atmosphere it glows in the body's own air colour with plasma streaming
back (`HeatAt`, the colours of the player's own entry), over an airless body its engines flare; `reentry_roar` /
`engine_thrust` play at the ship. At 97 % it is hidden, and its avatar is dropped as soon as the server's pose is gone
(no 2 s grace). A client that cannot find the ship or the body plays the plain flash; an older client sees the trader
hold for five seconds and vanish.

**Rendered with zero new flight-view code.** A trader is **never** a `CombatEntity` (so it can't be locked,
shot, damaged, and never harms anyone). It rides the existing **remote-ship** path: a synthetic
`NetSpacePlayer` pose (`npc:<id>`) plus a `"ship_remote"` `SpaceShipDesign` built by `BuildNpcShipStructure`
(reusing the real player-ship voxel pipeline), so it shows the actual in-game hull of its type.

**Pilot → merchant (station).** On docking, the pilot is registered as a visiting trader at that station;
boarding the station spawns it as a vendor beside the trade post, with the trade theme drawn for its visit (#2630,
[NPC_ROUTINES.md](NPC_ROUTINES.md)), so the station's market works against it — as a counter of its own with a fresh
visitor purse for the visit and, on about every second visit, a blueprint on offer ([ECONOMY.md](ECONOMY.md)). It
lingers 420–720 s (`TraderDwellMin`/`TraderDwellMax`; the expiry is checked when the station's NPCs spawn).

**Pilot → merchant (planet landing).** A trader heading inward **lands on a planet/moon if a dry pad is free**:
it **reserves the pad** (so players are never assigned it), plays `ShipTransitFx` descent, parks its real
voxel ship on the pad via `LandedShipState`, and stands its pilot in front as a merchant of the theme drawn for its
landing (#2630; `MarketAvailable`/`VendorThemeAt` extended to the landed pilot, 4-block reach) — a market place of
its own per landing, like the docked visitor above. A `_landedTraders` registry
(keyed by body) is the source of truth and re-materializes the parked ship + pilot on world load / per-world
tick, so it survives the body world unloading. One landed trader per body at a time. Reuses
`LandedShipState`/`ShipTransitFx`/`NpcList` for the hull, pilot and descent/launch animation.

**Landed stay + hold (#1904).** A landed trader rolls a dwell of 600–900 s (`TraderLandDwellMin`/`Max`). When it
runs out, `TickLandedTraders` does **not** lift off while any player on the body (not in space, not an observer)
is within `TraderStayNearRadius` (32 blocks) of the pilot or the parked hull — the tick stamps
`LastPlayerNearAt` every time someone is near, and an expired trader departs only once that lies
`TraderLeaveGraceSeconds` (30 s) back. Trading needs the pilot within 4 blocks, so a trade is never cut off.
There is deliberately **no hard cap**: a held trader blocks only its own pad and its body's single trader slot
(`PickLandableBody` / `TryLandTraderOnBody` skip that body, other traders land elsewhere). Bodies nobody is on
— or whose world is not loaded (a pilot who hyperjumped in occupies it from orbit) — are cleaned up by
`SweepExpiredLandedTraders` the moment the dwell ends, hull included (#1680); a last known position never pins a
trader.

**Planet-map marker (#1904).** While a trader's hull stands on the active body, `BuildPlanetPois` appends a live
`NetPoi` of type `trader_ship` at the pilot, named with `poi.trader_ship` ("Trader ship {0}") in the receiver's
language. It is derived from `_landedTraders` on every build — never revealed, never persisted. The client's
`WorldMap.PoiLook` draws it as scales (`map_trader`) in trade gold (drawn after the pads, with a name label). The rocket
(`map_ship`) is the player's own ship alone, on map, legend, compass and flight radar (`MapSymbols`, #4667). The
HUD compass shows a matching blip, and the thermal optic lists it like any POI.

**Map refresh on land + lift-off (#1904).** Setting down (`MaterializeLandedTraderHere` from the per-world tick)
and lifting off (`DepartLandedTrader`) both call `BroadcastLandedTraderMapChange` → `BroadcastLandingPads` +
`BroadcastPlanetPois`, so players already on the body see the pad taken/free and the marker appear/vanish
(before, the pad list stayed a stale world-entry snapshot — the #1020 class of bug). A world (re)load does not
broadcast: the arriving player's world-entry snapshot already carries both lists.

**Planet-side arrivals (#2603).** The flight-instance traffic above only exists while somebody flies, so a player who
stays on the ground never saw a trader arrive. `TickPlanetTraders` (Guard-registered per world, before
`TickLandedTraders`) looks every 5 s at each occupied, loaded, non-void **planet or moon** with a joined player on it
(not in space, not observing) and no trader parked or approaching, gated on the long-defined
`GameRules.NeutralNpcShips` (default on; this is its first reader — the space traffic does not consult it):

| | |
|---|---|
| Gap (`PlanetTraderGap`) | **Often** 900–1500 s, **Rare** 1800–2700 s — each × 0.75 while a base owner is on the body; **None** 2700–3600 s, but only for a body with a present player's base (without one: never) |
| Schedule | RAM only, per body: a first sighting arms 0.3–0.6 × the gap; every roll (gap, the coin, the dwell) is seeded `StableHash("<world seed>:ptrader:<body>:<arrival count>")` |
| Pad | the free pad (not `PadOccupiedByOther`, not `Wet`, not `Molten`) **nearest a present player's base core**, else nearest a player there — so `npc.call.trader`'s "we're parked near your base" is true (K12). No free dry pad → no arrival this window |
| Approach | `RegisterLandedTrader(t, body, pad, touchdownAt = now + 20 s, rng)` reserves the pad at once; toast `@srv.trader.approaching` to the players on the body; `MaterializeLandedTraderHere` (both overloads) returns early while `uptime < TouchdownAt` (no hull, no pilot, no trade, no map marker); `ArrivalFxPending` |
| Touchdown | the existing `ShipTransitFx` descent + hull + pilot; toast `@srv.trader.landed:<name>`; `NpcRadioOnTraderLanded` — the base owners' radio hail, or VEGA's `vega.news.trader` relay without a radio (same system). The stay (600–900 s) counts from the touchdown |
| AI | `trader_hail` is asked for at the decision (one request per language of the body's base owners; the 20 s approach covers the latency) and used for the radio call when cached (tokens `{place}` required, `{trader}`, `{player}`), else the authored `npc.call.trader` |

The shared pieces were split out of the flight path without changing it: `CoinTrader(rng)` (ship type, pilot name,
hull tint — the same draw order as before) and `RegisterLandedTrader` (look, pad, stay); a trader landing from the flight
scene still sets down at once (`TouchdownAt` = now). The pilot does not walk to the base — the travelling-merchant
visitor (#2602, [VILLAGE_LIFE.md](VILLAGE_LIFE.md)) covers that. A flight-scene landing (`TryLandTraderOnBody`) takes
its pad by the same rule (`NearestFreeDryPad`, K12): nearest a present owner's base core, else — nobody watched it come
in, its only "near" claim is the hail — nearest the base core of any joined owner (the hail reaches them up in space
too), else nearest a player on the body, else the lowest free dry pad; no free dry pad → it does not land. A pad somebody
built over is never free for it (#3146), and one built over during the approach is given up at touchdown. The
active world is irrelevant there (it runs while a space instance ticks): presence is `PlayersOnBodySurface(bodyId)`,
distances wrap at that body's own circumference.

**An approach is not a landing.** Until `TouchdownAt` the record only reserves the pad: `TouchedDownTraderHere()` is the
one read for "a trader stands here" — the villagers' `trader` chatter topic (`LandedTraderNear`) and VEGA's
`trader_near` tip (which also needs the pilot to stand, `PilotNpcId != 0`) ignore a trader still on its approach.
(The base-guest roll keeps reading the raw registry: a trader on its way in already makes a merchant guest pointless.)

**Warp FX for bystanders.** Hyperspace warp-in/out had no third-person VFX (`HyperspaceWarp` is a local
full-screen overlay only). A new `SpaceWarpFx` message (tag 150) drives a localized cyan-white burst in the
flight view so other players **see** arrivals and departures.

## Design decisions (locked)

- **Wares → the counters of `data/market.json`** — a trader's pilot is a vendor of one of the
  `VisitingTraderThemes` (traders, miners, researchers, settlers, arms, medics, blocks; drawn per visit, #2630), so it
  sells and buys what that theme's counter does (the same counter a settlement or station vendor of that theme has),
  for credits ([ECONOMY.md](ECONOMY.md)). Each visit is a market place of its own with the visitor purse. (Until
  v2026.12.3 the pilot bartered the `marketTheme` recipes of `data/recipes.json`.)
- **Stay → long, and never under a customer (#1904)** — landed 10–15 min, docked 7–12 min; an expired landed
  trader waits while players are near, with no hard cap.
- **Persistence → transient** — in-memory only, respawn per session like UFOs/asteroids; no DB schema change.
- **Hostility → invulnerable** — peaceful scenery, not targetable, can't be damaged.
- **Traffic source → deterministic-from-seed** for v1; an authored `StarSystem` field could be added later.

## Key files / classes

- Server: `GameServerSpaceTraders.cs` (controller, scheduler, lifecycle, `TrafficFor`, `BuildNpcShipStructure`);
  `GameServerTraderPads.cs` (#3175: the pad pick with the Market base pads on Allies/Everyone, the 250-block reach of the
  communal fallback, the logged decision, VEGA's once-per-base reason, the far-pad toasts/hail/relay; #4192: a free
  landing field of a city's spaceport near a present player comes after a Market base pad and before a communal pad —
  [CITY_SERVICES.md](CITY_SERVICES.md) §4).
  Pad reservation + planet trade wired into `GameServerSpace.cs` / `GameServerSettlements.cs` /
  `MarketAvailable` / `VendorThemeAt`; the visitor's market place (key and purse per visit) in
  `GameServerMarketPlaces.cs`.
- Networking: `SpaceWarpFx` (tag 150), registered in `NetCodec`; traders otherwise reuse `SpaceShipDesign`
  (`Kind="ship_remote"`), `NetSpacePlayer` (carrying the pilot's name, so flight-view nameplates label traders),
  `LandedShipState`, `ShipTransitFx`, `NpcList`, `LandingPadList` and `PlanetPoiList` (`trader_ship` POI).
- Client: `SpaceView.DrainWarpFx` (`SpaceView.Combat.cs`, plays the warp flashes `GameBootstrap.PendingWarpFx` queues);
  landing/launch reuses `ShipTransitView` — since #3177 the parked hull itself flies (a stand-in down, the adopted hull
  up, the own ship's beats without the camera; the ghost is the fallback); the map marker is `WorldMap.PoiLook("trader_ship")` and the compass blip
  `HudUi.TryGetLandedTrader`.
- #3824: `GameServerTraderDescent.cs` (the body's spot in the scene, the approach point, the descent hand-off and its
  test hooks), `SpaceView.TraderDescent.cs`, `Client.Core/NpcDescentPath.cs`; tests `TraderDescentTests` (the launch
  body's spot, a spot for every other body, the approach point, the dive message and the missing flash) and
  `NpcDescentTests` (the path, the scale, the glow, the shared scene numbers, the wiring).
- Tests: `SpaceTraderTests`, `LandedTraderStayTests` (stay ranges, hold + grace, map marker + re-broadcast),
  `PlanetTraderArrivalTests` (#2603: gaps per traffic, the nearest free dry pad, the reserved approach, touchdown FX +
  toast + hail, one per body, no players / rule off, the flight scene still lands at once — on the pad nearest the base,
  an approach is no chatter topic and no VEGA tip, the AI hail), `TraderPadChoiceTests` (#3175: Market base pads on Allies,
  VEGA's reasons, the reach, the far toast and relay).

## Known remaining gaps / deferred

- Needs a Unity client build + lib sync.
- Some ship layouts are parametric boxes (no custom voxel layout), so those NPC ships look like the same
  boxes player ships do until more `data/ship_layouts/*.json` exist.
- A stock of the visiting trader's own (instead of a settlement theme's counter) is a polish layer.
- A docked (station) trader has no near-player hold: its dwell only decides whether its merchant is spawned when
  the station's NPCs are (re)populated, and a merchant already standing there stays until that happens again.
