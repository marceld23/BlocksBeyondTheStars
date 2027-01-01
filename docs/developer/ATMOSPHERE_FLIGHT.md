# Flying over planets — how it works

A pilot can fly the ship down through the clouds into the world of a planet, moon or asteroid, fly over the land there,
set down on open ground or on a landing pad, take off by hand and climb back into orbit. There is no loading screen on any
of these ways. This is the one place that describes it for developers; the reasons are in
[ADR 0025](adr/0025-flying-over-planets-in-the-real-world.md), the player's side is in the
[user manual](../user/USER_MANUAL.md#flying-over-a-planet).

The idea in three sentences: the ship flies **in the body's real block world**, not in a second scene. The server decides
where the pilot is (in space, in the air, on the ground), the client flies the ship and reports its pose. Everything that
takes time — calculating a body, building its world, drawing its land — begins before the pilot arrives and hides behind
the glow and the clouds of the dive.

- [Who does what](#who-does-what)
- [States](#states)
- [The rule for every feature: `OffGround`](#the-rule-for-every-feature-offground)
- [The intent gate and its three lists](#the-intent-gate-and-its-three-lists)
- [The ways, step by step](#the-ways-step-by-step)
- [Messages](#messages)
- [Numbers](#numbers)
- [Loading a world while the pilot is on the way](#loading-a-world-while-the-pilot-is-on-the-way)
- [The land under the ship](#the-land-under-the-ship)
- [Flying: the ship cannot crash](#flying-the-ship-cannot-crash)
- [Clouds, sky and how the air feels](#clouds-sky-and-how-the-air-feels)
- [Landing anywhere](#landing-anywhere)
- [The map from the air](#the-map-from-the-air)
- [What is measured, and what is not](#what-is-measured-and-what-is-not)
- [Known limits](#known-limits)
- [When you add something](#when-you-add-something)

## Who does what

**Shared** (rules both sides follow): `AtmosphereFlightRules`, `LandingSpotRules`, `LandingGearLayout`, `FreeLandingSpot`,
`ChunkKeepRules`, `AirDensity`.

**Server** (each `*System` in the form of [ADR 0019](adr/0019-gameserver-subsystems.md)):

| Class | Role | Facade |
|---|---|---|
| `AtmosphereFlightSystem` | the flight itself: dive, lift-off, poses, climb, end | `GameServerAtmosphereFlight.cs`, `GameServerAtmosphereEntry.cs` |
| `LandingSpotSystem` | the landing ring, "land here", the search for a place, the legs | `GameServerLandingSpots.cs`, `GameServerLandingGear.cs`, `GameServerParkedHeight.cs` |
| — | a pad reserved from the air; what the ring asks about pads (`LandingSpotSystem.Pads.cs`) | `GameServerPadApproach.cs` |
| `AirMapSystem` | the map uncovered from the air, places seen and visited | `GameServerAirMap.cs` |
| `BodyPrewarmSystem` | calculates a body ahead of time (`BodyPreparation`, `LandingPadSearch`) | `GameServerBodyPrewarm.cs` |
| `WorldLoadSystem` | builds a world in steps (`WorldLoadRun`), drops idle worlds | `GameServerWorldPrepare.cs`; the steps: `GameServerWorldLoad.cs` |
| `UnfinishedBodySystem` | takes back a first load that was cut off | `GameServerUnfinishedBodies.cs` |
| — | arriving on a body: entering its world, booking the landing | `GameServerBodyArrival.cs` |
| — | which chunks a pilot gets | `GameServerFlyerStream.cs`, `FarTerrainSystem.Tops.cs` |

**Client**: the pure logic is in `Client.Core/AirFlight` and has tests, the Unity side draws and listens.

| Class | Role |
|---|---|
| `AtmosphereFlight` (`.Camera`, `.Landing`, `.Start`) | the own ship in the air: owns the player's frame, reads the pilot, moves ship and camera, sends the pose |
| `DiveRing`, `ClimbRing`, `RingWidget`, `PressRing` | the ring that fills while the pilot pushes on, for the dive and for the climb |
| `StartQuestion`, `SelfStart`, `LiftOffRun`, `DarkMoment` | the question at the cockpit and the lift-off into the air |
| `OrbitPoint` | where a ship comes out in space: over the place it climbed from |
| `AtmosphereEntry`, `AirRouteRun`, `EntryReadiness`, `EntryCloudBank` | the four ways between space, air and ground: glow, clouds, waiting, opening |
| `FarLandApproach`, `FarUnderlayView`, `FarSightView`, `FarBend` | the land ahead, the ground under a fast ship, the horizon |
| `FlightHud`, `LandingRingView`, `TouchControlsUi.Air.cs`, `InputMap.Air.cs` | display and controls |
| `FlyingShipView`, `FlyingShipHull`, `FlyingShipDesigns`, `FlyingShipTracks` | the ships of the others |
| `LandingGearView`, `LandingGearPlan`, `LandingLight` | legs, ramp, ladder, the light under the ship |
| `AirRumble`, `AirFeel`, `AirShake`, `EngineTremble` | how the air is felt: picture, sound, gamepad |
| `AirborneClientState` (`Game.Air`) | what the server said; only the message handlers write it |

## States

| State | Where | Values | Written by |
|---|---|---|---|
| Flight phase | server, `PlayerSession.Flight.Phase` (`PlayerSessionFlight`) | `None`, `Entering`, `Airborne` | `AtmosphereFlightSystem` and `EnterBodyWorld`, nobody else |
| In space | server, the space instance | in / not in | `EnterSpace`, `LeaveSpace` |
| The ship's place | server, `PlayerSession.Claim` (`PadClaim`) | pad, base pad, free spot, none | `HoldPad`, `HoldBasePad`, `HoldFreeSpot`, `HoldNoPad` |
| Held spot, reserved pad, ring, search | server, `PlayerSession.Flight` | kept 90 s, then free again | `LandingSpotSystem`, `GameServerPadApproach.cs` |
| Flies, for the client | `Game.Airborne` | copy of the last `AirborneState` | the message handler; the client never calls itself airborne |
| Which way runs | client, `AtmosphereEntry` | `AirRoute`: `SpaceToAir`, `AirToSpace`, `PadToAir`, `AirToGround` | `AtmosphereEntry` |

The ways between the phases:

```
None (in space)        --Enter-->               Entering
Entering               --CancelEntry-->         None (still in space)
Entering               --EnterBodyWorld-->      Airborne
None (parked, aboard)  --LiftOff-->             Airborne
Airborne               --LandFromAir-->         None (parked)
Airborne               --Climb, map travel-->   None (in space)
Airborne               --EndAtmosphereFlight(parkShip: true)-->  None (parked at the own place)
```

**There is one way out of the air:** `EndAtmosphereFlight(session, reason, parkShip)`. A death, an admin's move, a
disconnect and a world change all go through it, before their normal code runs. With `parkShip` the ship stands at the
pilot's own place again (or on a free pad) and the pilot is aboard; the first time on a body this counts as the first landing.

In the air `PlayerState.Position` **is the ship's pose**: X and Z are the middle of the ship's design box, Y is the underside
of the hull, yaw 0 looks along +Z, a positive pitch points the nose down. No ship of the pilot is placed in the world, but
`AboardShip` stays true.

Saved with the player: `LandingFreeSpot` (where a ship stands on open ground), `InAirFlight` (was flying when saved),
`BodyNotBooked` (came here by a dive, a jump or a wormhole and has yet to land),
`AirSeenCells` and `PlaceSightings` (the map). A save with `InAirFlight` never puts anybody into the sky: the next join wakes
the player aboard the parked ship (`AirFlightOnLoad`).

## The rule for every feature: `OffGround`

A player in the air is in the world of a body, at a position high over the ground, aboard a ship that is not placed. So the
question "is this player in space?" is no longer the same as "is this player not on the ground?".

| Question | Means | Use it for |
|---|---|---|
| `OffGround(player)` | flies over a planet **or** is in space | every rule about people on the ground |
| `IsAirborne(player)` | flies over a planet | the flight itself |
| `InSpace(player)` | is in a space instance, nothing else | rules about space |

**A rule about people on the ground asks `OffGround`.** This includes loops over the players of a world: whoever is in the
list may be flying 200 blocks above it. `AboardShip` is no substitute, and a small distance is none either, because a
landing ship comes close. `IServerHost` offers both questions, so a `*System` class can ask them too.

What asks `OffGround`:

| Group | Rules |
|---|---|
| Creatures and enemies | animals and herds, machines, bandits, guards, hunter camps, giants, Guardian trains, Sreekmakra: they neither see nor hit a pilot, and a pilot keeps none of them awake |
| People | villagers, passengers, wanderers, musicians, robots, conversations, incidents, base guests and visitors, landed traders |
| Hands and tools | using blocks, light switches, item frames, rope gun, medkit, beam weapons, throwing food, picking things up, taming, melody puzzles |
| Places one stands at | beds, seats, healing tanks, bio lab, research, workshops, implant shop, ship's mission board |
| Moving people | teleporter, admin placing, "back to my ship", knockback, safe spawn, rescue from the void, the crossing to the other side |
| Own animals | companions leave the world when their owner takes off and come back with the landing |
| Finding things on foot | bases of others, guide towers, giants, codex entries, crystal hints; from the air a place is only seen |
| Together with others | the figure others see, player combat, trading, docking, an ally's discount |
| Sensors | doors, crystal sensors, beam pads, train brakes, "somebody is near" |
| Story and tutorial | "on foot", "near", the lessons about bases, nights and landings |

What keeps `InSpace`, and why:

| Group | Why |
|---|---|
| Travel and jumps (`HandleTravelIntent`, `BeginTransit`, `AdvanceTransit`, `HyperjumpToSystem`) | they have their own way out of the flight |
| Which picture an effect gets, who hears a sound (`GameServerActionFx`, notes, shots, fireworks, falling trees) | a pilot low over a place may see and hear it; nothing happens to them |
| Hints, leads and markers (`GameServerStoryLeads`, `GameServerStoryHelp`, `MarkerSystem`, the lists of pads) | they point to a place, which helps from the air too |
| Who sees ships start and land, giants move, animals move | a pilot does |
| Real questions about space (spacewalk, escort cruiser, floating wrecks, "fly out" steps, the Guardian core) | they mean space |
| Handlers the intent gate closes anyway (falling, walking, planet scan) | never reached in the air |

## The intent gate and its three lists

`Dispatch` asks `AirborneAllows` before any handler runs for a pilot in the air. Every intent is in one of three lists
(`GameServerIntentGates.cs`):

| List | What the pilot notices | What is in it |
|---|---|---|
| **Goes through** — `AirborneMayHandle` | it works | the flight's own messages, travel and hyperjump, markers and notes, crew and alliances, chat and voice, settings and looks, reading requests, the suit lamp, the off-switches of what was still on (seat, jetpack, glider, rope), declining an invitation, and what the held pause lets through except companions, items and melody notes |
| **"Land first."** — everything that is in neither of the other two | the line `srv.flight.land_first`, at most every 2 s (`LandFirstLineSeconds`) | everything that needs hands or feet at a place |
| **Refused without a word** — `AirborneDropsQuietly` | nothing | what a client sends by itself or late: the traffic of the space scene, reports of the on-foot scene, a second dive or lift-off |

`AirborneGateTests` pins all three lists for every intent the server handles. **A new intent makes that test fail until
somebody has decided** where it belongs. A handler behind the gate needs no check of its own.

`MoveIntent` goes through as a sign of life only; its position is ignored in the air. The held pause of a singleplayer world lets
two flight messages pass, `CancelEntryIntent` and `EntryCoverClosedIntent`, because both only note something for the next tick.

## The ways, step by step

"One batch" means: sent within one server tick, in this order. The order is certain, the frame is not — a client may read half
of a batch in one frame and the rest later.

### Diving in

1. `FarLandApproach` sees a body ahead of the nose (`AheadUnits` 400, `AheadDegrees` 40) and sends `AtmosphereApproachIntent`,
   again every 5 s. The server begins to calculate the body; the client begins to build its land.
2. The pilot flies at the body and pushes on: the ring is there at once, and `PressRing` fills in 2 s. The push that brought the ship
   here counts after one second more, a new one at once. The nose may be up to 40° off (`DiveRing.MaxNoseAngle`). The ring is off during the landing steps of
   the tutorial. The window with the landing pads offers the same way down as a button (`DiveRing.WayDown`,
   `LandingPadChooser.FlyDown.cs`), by the same rules but without the push. Only a body with air says "dive in"
   (`AirRumble.ThicknessOf`).
3. Full: `EnterAtmosphereIntent`, and the glow begins at once. The server checks `DiveProblem`, sets `Entering` and starts the world
   load. While `Entering` the ship in space takes no damage, does not shoot and reports no moves.
4. The clouds close; the client says so with `EntryCoverClosedIntent`. If the word never comes, the server goes on after
   `CoverWaitSeconds` (14 s).
5. World ready **and** clouds closed: `EnterBodyWorld`, one batch — `AtmosphereEntryState` (Switching), `SpaceClosed`, `WorldReset`
   with `Airborne` only when the client stood in another world, `AirborneState`, the lists of the world, `SeenFromAirData`.
6. The clouds thin once the land is finished far enough for the speed (`EntryReadiness`). The ship arrives `EntryBelowCeiling` (40)
   below the ceiling with `EntrySpeed` (30), at most 60° from the equator.

Nothing is booked yet. A body the pilot only flies over does not count as visited (`Flight.BodyNotBooked`); missions, story and
achievements come with the first landing.

Pulling back for 0.3 s while the glow runs turns the ship round (`CancelEntryIntent`). A dive also ends by itself, back to
orbit with a line: a world that makes no progress for `EntryStallSeconds` (60), and on the client no word from the server for 65 s.
After 20 s in the clouds VEGA says why it takes so long.

### Flying

The client sends `FlightPoseIntent` ten times a second, twice while hovering, also behind a menu or the map. The server takes a
pose or corrects it: too far for the time since the last one, and `AirborneState` with source `Correction` puts the ship back, at
most every 0.5 s. The height is held between `MinOverGround` and `OverCeiling`. Every rise of `Game.Air.PoseSerial` means: take this
pose now.

`Sequence` in the pose counts on for the whole connection, not per flight; the server drops an older number and a pose of another
world.

Everybody in the world gets `FlyingShips` ten times a second. They see the real ships with the pilot's name.

### Landing on open ground

1. Below 60 blocks and slower than 20 the server sends `LandingSpotState`: the free pad under the ship, else the best place within
   16 blocks, or the reason why there is none. `LandingRingView` draws the outline of the hull there, each state with a shape of its own (`LandingRingLook`).
2. **E** and the line about it ask one rule (`AtmosphereFlight.Wanted`): the chosen pad, else the place under the ring, else — without a
   ring, or where only a deck can be stood on — the nearest pad in sight. For the place under the ring it sends `LandHereIntent`. A good place is held for the pilot and answered with `LandingGuide`; else `LandingSpotSystem` searches
   up to 200 blocks around over several ticks, and after 10 s without a result it leads to the nearest free landing pad. When the place
   is a pad, the server reserves it and names it in the answer (`LandingGuideKinds.Pad`); the client goes on as in the next section.
3. The ship flies there by itself (`LandingRun` talks to the server, `LandingApproach` flies) and renews the hold every 30 s. Steering, Esc or the pad's B button gives the ship back.
4. In the last pose the client claims the landing film (`TransitionDirector.ClaimAirTouchdown`) and sends the intent again with
   `TouchDown`. From here on it cannot be cancelled. The server checks the place once more; if it was lost, the answer is
   the next place and the reason.
5. `LandFromAir`, one batch: `AirborneState` (ended), `LandedShipState` with legs and ramp, the lists of the ground, the
   touchdown snap. The client plays the last part of the usual landing film (`BeginAirTouchdown`); others see the usual landing.

People and empty vehicles under the ship are set to its edge.

### Landing on a pad from the air

As above, with `PadApproachIntent` and `PadReservation` instead: *Reserve* keeps a landing pad or a base pad for the pilot
for 90 s and is renewed every 30 s, *TouchDown* lands, *Cancel* frees it. A pad that is taken, locked or full comes back with the
reason, and the pilot flies on.

**The height on a pad** (`HullFloorY`, for old pads, base pads, city fields and landing decks alike): a player's ship stands on its
legs, one block (`LandingSpotRules.StrutClearance`) over the ground, with a ramp of two steps. The reservation, the landing film of the
others and the parked ship all use this one height; `PadSurfaceY` is only the ground. The ship stands flat on the pad instead when

- the pilot's client does not know the flight (`SupportsAtmosphereFlight`): it neither draws nor walks a ramp, and two blocks are too
  high to step;
- the raised hull would lie in more blocks than the flat one, such as a roof or a beam over the pad;
- nobody could walk out of the raised hull (`LandingGearLayout.WalksOut`): no door, or no room for the ramp.

The height comes only from the hull and the blocks around it, so every placement gives the same one. When it does change (an older
save, another client, a new roof), whoever is in the ship comes along: `OnTheSameDeck` for the owner who joins, `PushPeopleFromUnderShip`
for the others. The ships of travelling traders and other NPCs stand flat and have no gear.

### Taking off by hand

The cockpit offers three answers when the world allows flying (`Game.CanFlyOverPlanets` and `CanDiveInto`), else only the two
about orbit and the map. "Fly yourself" sends `LiftOffIntent`. The server checks `LiftOffProblem`, sends a guest home, ends what the
player was doing (`EndGroundDoings`) and answers with `AirborneState` (source `LiftOff`), then removes the parked ship. The client
builds its flying ship before the parked one goes, so nothing blinks. A short dark moment (`DarkMoment`) hides the cut from the seat to behind the ship. The ship rises to
40 blocks in 4.5 s; any steering from 2.8 s on takes over, else the pilot gets it at the top. The old place stays reserved,
as after any launch.

### Climbing into orbit

From 10 blocks below the ceiling (`ClimbBand`) the same ring as for the dive appears. Full: the clouds close (0.6 s),
then `ClimbToOrbitIntent`. The server ends the flight and opens the space scene over the same point of the globe
(`SpaceState` with `SkipLaunch` and `FromAir`); `OrbitPoint` sets the ship 30 to 50 blocks above that point, by its size, with the
planet behind it. It accepts a climb from 6 blocks below that band, since poses may be late. No
answer for 8 s: the clouds open again and the flight goes on.

Travel by the map and a hyperjump work from the air as well: `BeginTransit` ends the flight first, then the usual journey runs.

### When something else ends the flight

| What | What happens |
|---|---|
| Death, `/kill`, admin teleport, observer mode | the ship is parked at the pilot's own place, else on a free pad; then the normal code runs. A salvage capsule lies there, not in the sky |
| Disconnect, crash, server restart | `InAirFlight` stays in the save; the next join wakes the player aboard the parked ship, also when that had to go to another pad |
| Travel, hyperjump | the flight ends, the journey begins |
| Pause in singleplayer | ship, clocks, clouds and waits stand still; everything in the flight counts `Game.WorldDeltaTime` |

## Messages

Definitions: `AtmosphereFlightMessages.cs` and `WorldPrepareMessages.cs`; registered in `NetCodec.Later.cs`. Id 404 is the guided path's ([GUIDED_PATH.md](GUIDED_PATH.md)).

| Id | Message | From | Purpose |
|---|---|---|---|
| 386 | `EnterAtmosphereIntent` | client | dive into this body at this point |
| 387 | `CancelEntryIntent` | client | turn back while the dive still loads |
| 388 | `LiftOffIntent` | client | take off by hand |
| 389 | `FlightPoseIntent` | client | the pose, unreliable |
| 390 | `LandHereIntent` | client | hold a place, or touch down on it |
| 391 | `PadApproachIntent` | client | reserve a pad, touch down, cancel (`PadApproachKinds`) |
| 392 | `ClimbToOrbitIntent` | client | the clouds are closed, up into space |
| 393 | `AtmosphereEntryState` | server | how the dive stands (`EntryPhases`: Loading, Switching, Cancelled, Refused) |
| 394 | `AirborneState` | server | flies or not, the pose, why (`AirborneSources`: Dive, LiftOff, Correction, Ended) |
| 395 | `FlyingShips` | server | all ships in the air over this body |
| 396 | `LandingSpotState` | server | the ring: place, `LandingGrades`, reason |
| 397 | `LandingGuide` | server | where to fly now (`LandingGuideKinds`: Spot, Pad, None) |
| 398 | `PadReservation` | server | the pad is yours, or why not |
| 399 | `SeenFromAirData` | server | the map from the air: the whole of it, or what is new |
| 400 | `AtmosphereApproachIntent` | client | this body lies ahead |
| 401 | `BodyLandInfo` | server | pads and land of a body the player is not in yet |
| 402 | `WorldLoadProgress` | server | how far the load is |
| 403 | `EntryCoverClosedIntent` | client | the clouds are closed, switch now |

Existing messages gained fields: `WorldReset.Airborne`, `SpaceState.FromAir`, `LandedShipState.GearLegs` / `GearCells` / `GearLadder`,
the map marks `unknown` and `place` in `NetPoi.Type`, the admin state `AdminPlayerStates.Airborne`.

**Old clients, old servers, worlds without space flight.** `Protocol.Version` stays 15. A client that knows the flight says so with
the word `ClientFeatures.AtmosphereFlight1` (`atmosflight1`). `JoinAccepted.AtmosphereFlightSupported` is true when the server knows
the messages **and** the world's rule `FreeSpaceFlight` is on. The client asks `Game.CanFlyOverPlanets` before it offers anything. The
server ignores the flight intents of a client without the word (`OnFlight<T>`), sends it none of the messages 393 to 402, and shows it
another pilot's start and landing the way it knows them. Its own ship stands flat on a pad; other players' ships stand higher there and it
draws neither their legs nor their ramp, so it gets into them only with a jetpack until it is updated. Without the rule there
is no dive ring and the cockpit offers orbit
and the map only.

## Numbers

All in `AtmosphereFlightRules` unless another class is named. Heights are blocks over the ground, speeds are blocks per second.

| What | Value | Name |
|---|---|---|
| Top speed is slow below / fast from | 30 / 60 | `SlowBelow`, `FastFrom` |
| Small body (circumference) and its top speed | below 2,000 / 25 | `SmallBodyCircumference`, `SmallBodyMaxSpeed` |
| Ceiling | atmosphere line or highest land + 60 | `Ceiling`, `CeilingMargin` |
| Lowest height | 3, not checked within 48 of the own place | `MinOverGround`, `FloorFreeRange` |
| Allowed way of all poses together | speed × 1.5 × time + 24; at most 5 s of it are saved up | `PoseSpeedFactor`, `PoseSlack`, `PoseMaxSeconds` |
| Landing ring shows | below 60, slower than 20, 4 × a second | `RingHeight`, `RingSpeed`, `RingHz` |
| Distance allowed at touchdown | 24 to a spot, 48 to a pad, 160 above | `SpotTouchdownRange`, `PadTouchdownRange`, `TouchdownHeight` |
| A held place, a reserved pad | 90 s, renewed every 30 s | `ReservationSeconds`, `ReservationRenewSeconds` |
| Map uncovered around the ship | 128 at 60 blocks and lower, 384 from 250 on, once a second | `SeeRadius`, `SeeHz` |
| The ship's own speed counts | 0.8 to 1.2 | `ShipFactor` |
| Orbit after a climb | 10 to 50 over the body's radius | `OrbitShellMin`, `OrbitShellMax` |

**Per graphics level** (`LimitsFor(FlightTier, smallBody)`). A slower machine flies lower and slower, so that the land keeps up. The
server always checks with the desktop's limits.

| | High | Medium | Low | Potato | Browser, phone, tablet |
|---|---|---|---|---|---|
| Cruise height from 60 up to | 250 | 250 | 200 | 200 | 120 |
| Top speed with boost, high / low | 100 / 40 | 100 / 40 | 80 / 40 | 80 / 40 | 45 / 25 |
| Cards of the cloud bank (`EntryCloudBank.CardsFor`) | 40 | 24 | 16 | 8 | 12 |

Without boost a ship flies at 65 % of the top speed (`AtmosphereFlightModel.CruiseShare`).

## Loading a world while the pilot is on the way

A world is ready in pieces, so that nobody else on the server waits for it.

**1. Calculating a body** (`BodyPreparation`): calibration, rivers and the search for the landing pads. It reads the content and its own
generator and touches nothing of the server, so any thread may run a slice. With worker threads one background thread below normal
priority does it, one body at a time. It comes up to normal priority while somebody waits for that body (a pad list, a world load or
`FinishNow`), because a slice at low priority can hold the waiting side for seconds on a busy two-core PC.
Without worker threads — the browser runs the server in the picture's thread — the tick runs slices within `PrepareBudgets`. A pilot
who heads for a body starts it; so does the pad list. The results are the same as without preparation, bit for bit.

**2. Building the world** (`GameServerWorldLoad.cs`): there is **one list of steps**, `WorldLoadSteps`, and two drivers. `LoadWorld`
runs the whole list at once (server start, landing by the list, join, respawn). `WorldLoadSystem` runs it a few milliseconds per tick
while everybody else plays on: 10 ms with worker threads, without them 6 ms, or 30 ms when somebody waits, or a share of
`ServerConfig.ChunkStreamBudgetMs` where that is set. A long step gives the tick back on its way: it gets a `WorldLoadPace`, yields
wherever it can stop, and goes on from there in a later tick. No piece should take longer than about 100 ms; the first design of a
city after a server start is the known exception (up to half a second).

Rules for a step:

- The active world cursor stands on the loading world only **while the step runs**.
- Whatever must live from one step to the next belongs into `LoadedWorld`, never into a field of the server: other worlds tick
  between two steps.
- Nobody sees the world before its last step (`WorldManager.Adopt`). When a step throws, the half world is dropped.
- **A new pass of world loading is a new step in the list**, never a call beside it. A pass that can take long stops on its way; the
  rules for that are in [WORLD_GENERATION.md](WORLD_GENERATION.md), "A stamper stops on its way".

One load runs at a time. A second dive waits and is told so (`srv.flight.busy`).

**3. Dropping worlds.** A world goes when its last player leaves, as ever. One that nobody came to — the dive was called off — goes after
300 s, and at most two wait for that (`IdleUnloadSeconds`, `MaxIdleWorlds`).

**A first load that was cut off.** The first load of a body writes to the save while it runs. So the save keeps an open record
(`WorldMetadata.UnfinishedBodies`) until the load is through. A record found at the next start means the load was cut off, and
`UnfinishedBodySystem` takes back what it had written: the body is built from the beginning, as if nobody had come near. A step that
throws is cleaned up at once; when the save refuses even that, the record stays open and the next visit does it first.

The log names every load: `[world] '…' step '…' … ms, until '…'` for a piece above 100 ms (`SlowStepMs`; the last name is where it
stopped) and `[world] '…' ready after … s`.

## The land under the ship

**Chunks.** Around a walker, chunks are kept by their distance in space. A pilot at 200 blocks would get air that way. In the air the
distance is measured **on the map** (`ChunkKeepRules`), and each column sends its *ground layer* first — land, water, islands, tall trees,
and whatever somebody built there, to its top (`GameServerFlyerStream.cs`, `FarTerrainSystem.TryBuiltTop`). Up to 48 blocks
(`LowFlightBlocks`) a pilot gets the ground layer and the chunks around the ship as on foot, up to 160 (`HighFlightBlocks`) the ground
layer and the ship's level behind it, above that the far land shows the ground alone. The order looks 2.5 s ahead. A chosen landing
place streams first.

Client and server use the same class. The client keeps one chunk more (`ClientSlack`) and widens its measure **before** it asks to dive
or take off (`ChunkMeasure`, `World.Measure`), so no chunk is missing that the server believes to be there.

**Far land.** `FarLandApproach` builds the land of the body ahead in a second `FarTerrainView` that stands by, hidden. It changes places
with the visible one when the pilot arrives. Where far land is not finished yet, `FarUnderlayView` draws the planet's map as
ground, on every graphics level.

**Horizon.** From the air the far land sinks behind a horizon (`FarBend`, shader `FarBend.hlsl`), blended in between 30 and 90 blocks
of height. Only the picture bends; positions do not. **A mark, name or sign for something far away goes through
`FarSightView.Bent(position)`** before it is projected, or it floats over the horizon.

There are three answers to "how far": `Game.FarSightNow` (finished land; drives the bend, the speed limit and the end of the dive),
`FarLandEndNow` (with the underlay; the edge of the picture) and `HazeSightNow` (where the haze closes). On foot all three are the same.
A pilot sees at least 512 blocks (`AirSight.LeastFarView`), whatever the setting says.

**Round the world.** The scene never wraps. Farther out than two laps and 8,192 blocks (`LapShift`) the ship and everything around it move
back by whole laps, which nobody can see.

## Flying: the ship cannot crash

`AtmosphereFlightModel` moves the ship where its nose points and lets it hover when nobody touches anything. `FlightHeights` measures the
ground ahead (3.5 s of flight, natural land from the seed, built things from chunks and far tiles, great trees, parked ships) and
`AirAvoidance` answers three questions: how fast to climb now, how fast to fly so that the climb is done in time, and how far the ship may
move at all. The last one is the guarantee: the ship stops in front of a wall rather than touch it. Unknown ground counts 24 blocks higher.

Nothing hurts in the air. The ship holds oxygen and suit energy (`HoldVitalsInFlight`); weather, cold, hunger and enemies do not
reach the pilot. The boost needs no charge there.

`RunFrame()` of `AtmosphereFlight` writes the player's position, yaw and vertical speed every frame, because `PlayerController` does
not run. Everything that asks where the player is — land, map, sky, sound — so goes with the ship.

## Clouds, sky and how the air feels

**One cover for four ways.** `AtmosphereEntry` owns the glow and the clouds of a dive, a climb, a lift-off and a landing; `AirRouteRun`
is the clock (`AirStage`: Glow, Closing, Waiting, Thinning, Handover, Returning). The clouds are real cards around the ship, not a picture
over the screen: the ship stays in sight. While `Entry.OwnsWorldChange` is true no loading screen comes up. How this fits the older
landing and lift-off films is in [SEAMLESS_TRANSITIONS.md](SEAMLESS_TRANSITIONS.md).

**Sky.** `AirSkyRules` turns the world's sky into the black of space with one number, over the last 50 blocks below the top.

**How thick the air is** is one number per body, `AirDensity.Of`: 0 without air, the planet type's own value, else 0.2 to 0.8
from the seed. The server's fog, the far land and the client use the same function, so the client knows it for every body of the star map.
Everything felt follows it (`AirFeel`):

| | Thin air | Thick air |
|---|---|---|
| Glow of a dive | 2 s | 7 s |
| Landing film in space | 3.2 s | 5.5 s |
| Shaking in the dive | light | strong, more in a storm |

Bad weather shakes a flying ship too: storm, blizzard, gale and toxic storm fully, ion storm 0.7, acid rain and ember fall 0.35, rain
0.2. The hull sways by at most 3°, with a single bump at most every 5 s. **The shake never touches the pose, speed or course.** The player's
settings for camera motion, screen shake, flashes and vibration all apply; the pad side is in
[INPUT_AND_CONTROLLER.md](INPUT_AND_CONTROLLER.md#rumble-2746).

## Landing anywhere

`LandingSpotRules` judges the ground from blocks, and `LandingSpotSystem.Checks.cs` adds what belongs to somebody.

| Verdict (`LandingGrades`) | When |
|---|---|
| Good | the ground under the hull differs by at most 1 block |
| Legs | by at most 3 (`MaxStep`); the legs level it out |
| No | everything else, with a reason |

Reasons (`LandingRefusal`, texts `srv.flight.reason.*`): uneven, water, lava, a tree, a rock, a thin roof over a cave, no ground, a
building, a railway, a landing pad, another ship, something built, a stranger's base, a city, people, the poles, a world where only
landing pads work, nowhere near. Own base ground is allowed.

On a gas world (`PlanetType.IsGasWorld`) no open place counts (`LandingModes.DecksOnly`): a ship lands on the landing pads there and
nowhere else. People under the ship turn the ring red, but they do not stop a landing that has begun.

**Order of the ring:** the free pad under the ship; else the place under the ship; else the one shown last, while it is good and within 16
blocks; else the best around; else a free pad within 16 blocks; else the reason. That keeps the ring still.

**Pads come first** (`LandingSpotSystem.Pads.cs`). Open ground is never good closer than 4 blocks to a pad, and the box of a settlement
counts as one building, with its landing fields in it. So the check of open ground alone would refuse a pilot right over a free pad and
lead the ship out of the city. A ship over a pad, or closer than 4 blocks to it, therefore means the pad: old pads, base pads and
city fields alike. "Land here" follows the same order as the ring.

- A pad counts when `LandingProblem` has nothing against it, the hull touches no other ship, nothing stands where a long hull sticks out over the
  square, and (for the ring only) nobody stands on it. If the one under the ship is no good, the next free one within 16 blocks is taken.
- If none is free, the ring shows why (`RefusalOf`: a taken pad is "too close to another ship"), and the answer to "land here" leads
  somewhere else with the full text (`srv.land.pad_taken`, `srv.basepad.locked`, `srv.land.pad_built_over`).
- A city field may be used by a pilot within 48 blocks of it (`FliesOverField`) who has not been to the city yet. The list of pads and the
  land chooser still offer a spaceport only after a visit.

**Search:** at most 150 places ranked and 3 checked per tick, within 6 ms; near ones in steps of 2 blocks, far ones in steps of 8.

**Legs and ramp** (`LandingGearLayout`): four legs, six from 14 blocks of length on; a ramp from the rear hatch or a side door, up to 3 wide
and 8 long, else a ladder of up to 32. Off open ground a leg reaches at most 4 blocks down: a ship longer than its pad has none over a
drop. No snow settles under a parked ship. They are no blocks and are not saved: the server works them out when the ship is
placed and again 1 s after a change of the hull. Nobody can build into them (`IsGearCell`). What places blocks by itself asks
`GearKeepsFree`, which also covers two cells of headroom over each step: growing trees and plants, water and lava, falling sand,
snow, fire, workers, building sites. A tree or a picked plant waits until the ship is gone. Anything new that places blocks
by itself asks it too.

**A parked ship stays where it stands.** After a load it moves only when something is in its hull, there is no solid ground within 9
blocks, lava lies under it, another ship or a building site is in its room, or a landing pad is in its place. It then goes to the best
place within 200 blocks, else to a pad, and the owner is told (`srv.flight.spot_moved`, `srv.flight.spot_gone_pad`).

## The map from the air

| Cell of the planet map | Stored in | Drawn |
|---|---|---|
| never seen | — | dark |
| seen from the air | `PlayerState.AirSeenCells` | bright |
| walked | `PlayerState.ExploredCells` | sharp |

Once a second `AirMapSystem` uncovers a circle around the ship and notes the places in it (`PlayerState.PlaceSightings`: 1 seen, 2 been
there). A place that was only seen is a question mark without a name (`unknown`); after coming within 48 blocks on foot it has its name
(`place`). Seeing pays nothing and finds nothing: discovery, codex and missions stay with the code for people on foot.

**Towns, factories, vaults and stations a player has not been to are on no map** — not on the planet map, in the compass, in the thermal
view or on a station's board. A guide tower whose light burns still shows everybody the settlements of its world, and the three places of the
Sounders are always shown. Which kinds of buildings count is in `data/scan_structures.json`.

The planet map can be moved and zoomed: `PlanetMapViewport` holds the arithmetic, `PlanetMapView` the picture. In the air it opens with
the ship in the middle.

## What is measured, and what is not

Measured on one loaded laptop, single runs, server only. Take them as orders of size.

| What | Result |
|---|---|
| World load without preparation | ocean 5.1 s (pads 2.9, settlements 1.4), varied moon 3.8 s, varied planet 2.7 s, crystal moon 0.4 s |
| Start world without worker threads, cold / prepared (two seeds) | 16.9 and 17.2 s / 4.1 and 3.4 s |
| Six smaller bodies, cold / prepared | 0.9–2.6 s / 0.6–1.3 s |
| Judging one landing place | 0.02–0.06 ms (median) |
| One answer for the ring | 0.04–0.17 ms |
| One tick of a search | 0.4–8.7 ms (median, by world) |
| A whole search at once (a parked ship that must move; it reads at most 16 chunks, `AtOnceChunks`), 16 places each, median / worst | varied 68 / 121 ms, ocean 53 / 186 ms, highland 45 / 109 ms, jungle 52 / 135 ms, skylands 21 / 45 ms |

**Not measured:** frame times and graphics card on any level, the browser, phones and tablets, a Raspberry Pi as server, several pilots at
once, the fixed Earth.

## Known limits

- The server knows heights, not obstacles: a changed client could fly through a tower. It gains nothing by it.
- Ships do not steer round each other.
- Other pilots' ships have no engine sound, and a pilot whose ship nobody saw parked gets a hull in the plain colour.
- While the landing light is on, the suit lamps of other players on that client share its colour and shape.
- Clouds (`Cloud.shader`) do not bend with the horizon.
- A parked ship that must move finds open ground a little less often than a flying one, because its search stops after 16 chunks
  (55 of 80 places in a test instead of 65); otherwise it goes to a pad.
- Water that was held back by the legs or the ramp does not start to flow by itself when the ship leaves, as with a hull.
- `arena_nigra` has slightly different ground on the two sides of the north–south seam.

## When you add something

| You add | Do this |
|---|---|
| a rule about people on the ground | ask `OffGround`, also inside a loop over the players of a world |
| an intent | put it into one of the three lists; `AirborneGateTests` asks for it |
| a way to end a life, a session or a stay in a world | call `EndAtmosphereFlight` before anything reads the position |
| a pass of world loading | a step in `WorldLoadSteps`; state between steps into `LoadedWorld` |
| a kind of building that shows on the map | `data/scan_structures.json`, and ask `MapShows` before naming it |
| a mark, name or sign for something far away | project `FarSightView.Bent(position)` |
| a shader global | `ShaderGlobalsKeeper` (sorted), else it is lost when the film landscape is drawn |
| a shake that lasts | `FxCamera.Hold` and `PadRumble.Hold` every frame, never `AddTrauma` per frame |
| a new canvas | `checkedTypes` in `RigCanvasCleanupGuardTests` |
| a clock in the flight | `Game.WorldDeltaTime`, so it stands still in a pause |
| a key in a text of the flight | a touch name in `AirTouchLabels` if it differs from the one on foot |

**Tests.** Server: `AtmosphereFlight*Tests`, `AirborneGateTests`, `AirborneWorldTests`, `LiftOffAndClimbTests`, `FlyingShipsTests`,
`FreeLandingTests`, `LandingOverPadsTests`, `LandingSpotRulesTests`, `LandingGear*Tests`, `AirMapTests`, `FlyerStreamingTests`, `BodyPrewarmTests`,
`WorldLoad*Tests`. Client: the folder `Client.Tests/AirFlight`; the `*WiringTests` there read the Unity sources, because CI does not build
the Unity client. `FlightArena` and `LandingBench` (`Tests/Helpers`) set up a pilot in the air and a ground to land on.
