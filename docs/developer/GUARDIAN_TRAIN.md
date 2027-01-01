# The Guardian train (#4505–#4507, terrain generation 58)

Justus' idea: the Guardians run a long, dark train of their own between two far-apart stations. The fight starts inside
the standing train; when its guards are beaten it departs, and a player with a jetpack chases it, shoots down its roof
cannons and breaks its head. It is built on the monorail (see [MONORAIL.md](MONORAIL.md)) — the line is an intercity line
under its own index, the train an ordinary `ServerTrain` — and on the Guardian robots ([GUARDIAN_VARIANTS.md](GUARDIAN_VARIANTS.md)).
Player-facing text: `docs/user/USER_MANUAL.md` § "Monorail hover train", *The Guardian train*.

## Shared

- `GuardianTrainRules` (`Shared/Definitions`) holds every number: the wagon items (`guardian_head`, `guardian_wagon`,
  `guardian_cannon_wagon`, each with a `_broken` twin), the train's composition (a head and ten wagons, a cannon wagon
  at positions 1, 4, 7 and 10), the grid width (5 cells: a 3-wide walkway between walls, rider half width 1.2), the line
  (index 90, chance 0.5, the partner station 260–520 blocks away, 120 blocks clear of the pad), the fight aboard (guards
  wake within 40 blocks, an Archive Guardian at wagons 5 and 10, reset after 90 s with nobody near, cooldown 20 minutes
  after a defeat), the station guards (four robots and an Archive Guardian per station, waking within 72 blocks, back
  120 s after they fall), the chase (speed setting 1 = 8 blocks/s, the chase box, cannon 80 hull / every 2.5 s / 4 damage
  / reach 28, head 400 hull, blackout 1.2 s), the phases on the wire and the part ids (`<train>:cannon:<wagon>`,
  `<train>:head`).
- `GuardianWagonLayout` authors the 5×5×6 voxel grids: obsidian walls with glass side panes, a steel floor, a metal-panel
  roof with red lamps; the head has a closed front with red eyes, a console and a crest; a cannon wagon carries its
  turret on the roof (y 5–6, a red muzzle). The broken forms swap in scrap metal and dark lamps.
  `RailWagonLayout.Cells`/`WallSkin` dispatch to it; `WidthOf`/`GridOriginOf` and `RailRules.HalfWidthOf`,
  `RiderHalfWidthOf`, `ClampLocal(local, item)`, `OutsideWagon(local, item)` measure every wagon by its own width — the
  server clamps and the client's wagon boxes use the same calls.
- `StructureTypeRules.GuardianRail` (`guardian_rail`, `data/structure_types.json`): from generation 58, chance 0.5, on
  worlds with air that are not void, gas or the city world.

## Wire

`NetRailLine.Style` ("guardian" draws the line red), `NetTrain.Kind` ("guardian") and `NetTrain.Chasers` (the players
chasing it) are contractless-additive. `GuardianTrainStatus` (codec 380, `Networking/Messages/GuardianTrainMessages.cs`):
train id, phase, blackout seconds, cannons left. The parts travel in the planet enemy list with their variant
(`guardian_train_cannon`, `guardian_train_head`); a cannon's shot is `WorldFx` "guardian_cannon" (`Item` = the cannon id).
The boss bar uses source `guardian_train`: health = the head's hull, shield = the share of cannons still firing.

## Generation (`GameServerGuardianRail.cs`, `GuardianStationGenerator`)

- `StampIntercityRail` asks `GuardianRailPlan` after the ordinary lines. A world with a record replays it (`placed`) or
  keeps its skip; a world without one decides once on its own lane (`"guardianrail:" + location`): the roll, then station A
  on rings 160/220/300 around the pad × 6 bearings, station B 260–520 blocks further (4 tries), both spots clear of the pad,
  of the other lines' halls and their keep-clear boxes, the route between them clear. The plan is pinned like a given
  route (`PinIntercityPlan`, station template `heading=N;guardian`), so the intercity builder stamps, protects, replays
  and runs it; `ReplayFurtherIntercityLines` leaves index 90 alone. An older world never grows one.
- The station is an 80×13×9 hall (`GuardianStationGenerator`, tier `guardian_station`): dark walls, red lamps, the
  track at v 6, the stop in the middle, posts for the guards (`guardian_post` ×4, `archive_post`). Its POI is
  `guardian_station` (map: a red ◆). The corridor is wide (±2.5 across, 6.1 up) so the five-wide wagons and their
  turrets fit.

## Server (`GuardianTrainSystem`, ADR 0019)

The state lives in `GuardianTrainSystem` (+ `.Chase.cs`, `.Stations.cs`) behind `IGuardianTrainHost`;
`GameServerGuardianTrain.cs` is the facade and the host implementation, with one-line hooks in the rail code
(`TickTrains`, `HandleEnterTrain`, `HandleFramedMove`, the bounce in `RunTrain`, `SaveRails`, the lists), in
`ResolveAttack`, the beam lookup and `LandHit`.

- **The train** is never saved. The system's tick makes it when the line has none and no cooldown runs
  (`GiantBackAt["<loc>|guardian_train"]`): halted at stop 0 (no halt timer — it waits for its guards), facing the other
  station, on autopilot at speed setting 2. Its guards and parts are a
  per-world list of the system (`Here`), merged into the enemy list and the attack lookups.
- **Waiting** (#4506). A player within half the train's length + 40 blocks wakes the guards: one per wagon after the head
  (sword or laser robots; Archive Guardians at wagons 5 and 10), walking inside their wagons (clamped to the 3-wide
  walkway) and striking riders within reach. With nobody near for 90 s they are cleared and come back on the next visit.
  When the last falls the train **departs** (autopilot, speed setting 2) and runs as a shuttle between the stations.
- **The chase** (#4507). Boarding the running train (`TryBoard`) needs worn thrust (`WearsThrust`: the jetpack or the rocket hang glider) — without it the server says so
  and VEGA explains. A chaser rides wagon 0's frame (`Chasers`), placed at `ChaseStart` beside the head and clamped
  into the chase box (±10 across, −3…+12 up, from the train's tail − 8 to 10 ahead of the head); their suit energy is
  refilled every tick. The train runs by hand at 8 blocks/s, so it carries on to the line's ends. The roof cannons (one
  per unbroken cannon wagon) fire at the nearest chaser in reach (in Hard Survival 1.5 times the damage, #4674); a cannon at zero burns its wagon out (the item gains
  `_broken`). The head refuses every blow while a cannon stands. At a line end the bounce calls `OnTurned`: the facing
  flips and the arc moves by the train's span, so the head leads again, and a `GuardianTrainStatus` with a 1.2 s
  blackout covers the snap. The head at zero: the train halts for good (broken head), every chaser and the striker get
  the loot crate (guardian plates 4, data fragments 3, crystals 8, carbon 10; on rings 3/5/8 around the head, else the
  backpack, else spilled) and the achievement `guardian_train` (counter `defeat:guardian_train`), and the cooldown
  starts. A chase without chasers falls back to the shuttle; a train with nobody near for 90 s is removed and a fresh
  one is made (after the cooldown, if it was beaten).
- **The stations** (#4506): the posts' guards are ordinary planet machines (four robots and an Archive Guardian per
  station), woken within 72 blocks, back 120 s after they fall, stood down when the machines are switched off.
- **Admin: `/tp guardianstation [n]`** (#4515, `AppendGuardianStationTargets` in `GameServerGuardianRail.cs`): the two
  stations in line order, so 1 is the one the train waits at, named like the map's marker. The spot is the platform cell
  beside the stop (`GuardianStationGenerator.ArrivalV`), laid by the generator and protected — free to stand on whatever
  the ground around the hall looks like. The words `guardiantrain`, `wächterbahnhof` and `wächterzug` resolve to it too.

## Client

- `TrainView` draws the Guardian wagons dark (tint 0.22/0.22/0.26) from their 5-wide grids (`GridOriginOf`), measures
  each wagon box by its item, and snaps the drawing when the facing flips (the turn round).
- `PlayerTrainRider` clamps per wagon item; a chaser (`NetTrain.Chasers` holds the local player) flies freely with the
  jetpack (or the rocket hang glider's rocket; its wing stays folded there) in wagon 0's frame and is held in the same chase box (`GuardianTrainRules.ClampChase`); F lets go with the plain
  exit. The head's E opens no cab panel.
- `GuardianTrainView` (added in `WorldRig` beside the train view): pins the parts' points to the drawn wagons every frame
  (the analytic aim then finds the turret where it is drawn), draws the cannons' red shots and a burst when a part
  falls, and blacks out a chaser's screen for the turn. `WorldEntities` builds no robot model for the parts.
- `RailView` draws the Guardian line red, `StationBoardView` gives it no departure boards, the map shows its stations.

## Tests

`GuardianTrainTests` (rules, layout and clamps; the station's markers; generation 58 rolls a line with two stations
and the red style, generation 57 records none; waiting, the guards, the boarding clamp and the departure; the chase —
the jetpack refusal, the shielded head, the defeat with its crate, achievement and cooldown; the turn with its
blackout; the admin teleport to both stations) and `GuardianTrainWiringTests` (Client.Tests: the Unity wiring as source text, the chase box).

## Not in this package (honest scope)

The chase turns only at the line's ends (not at the stations), the cannons' shots always hit a chaser in reach (no
dodging), the parts have no codex entries, and the wildlife wagon box still measures every wagon by the passenger width.
