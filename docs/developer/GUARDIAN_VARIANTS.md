# Guardian variants

The Guardian robots on foot used to be one machine in two strengths. Since #4373–#4376 there are five more kinds, after
drawings by Justus: a plain robot carries the sword **or** the laser, a rare one at the giant ship wrecks has a jetpack, the
core of the finale has a guard, and some space stations have harmless training robots. Since #4447 the jetpack robot is called
the Boarding Guardian, and since #4448 a sentry, the Archive Guardian, stands at the old places of the Scout and Pioneer Service. This document says what each does and
where it lives in the code. The boss machines are a different topic: [GUARDIAN_GIANTS.md](GUARDIAN_GIANTS.md).

## 1. At a glance

| Key (`data/enemies.json`) | Where | Health | Damage per second / reach | What decides it |
|---|---|---|---|---|
| `guardian_robot` | planets, guardian bays, camps | 30 | 6 / touch | every plain robot that is not a shooter |
| `guardian_laser` | the same places | 30 | 3 / 10 blocks | a third of the plain robots, by the robot's id |
| `guardian_jetpack` | giant ship wrecks (planet and space) | 45 | 4.5 / 12 blocks | 15 % of the spawns within 24 blocks of a wreck, 25 % of the walking releases of a giant wreck's bay; one at a time |
| `core_guard` | the Guardian core | 100 | 4.5 / 10 blocks | four posts, hostile machines on |
| `archive_guard` | SPS labs, guide-tower ruins, Earth's server halls | 80 (elite 100) | 4.5 (elite 6) / 10 blocks | one post per place, planet machines on; elite where they come as hunters |
| `training_guardian` | training rooms of inhabited stations | 150 | 0 / 12 blocks | one per `training` marker |
| `legionary` | planets, where the machines come as hunters | 75 | 11 / 5 blocks (melee) | a quarter of the surface spawner's hunters, by the machine's id (#4449) |
| `scan_drone_commander` | planets | 75 | 3 / 16 blocks | an eighth of the scan-drone spawns, with three scan drones, room and no other one near (#4449) |
| `space_drone_commander` | space, ambient drone flights | 120 | 7.5 / ship weapons | about one flight in five: never the first from a place, a quiet one or a sector with drones shot down (#4449) |

Since #4674 the robots on the ground — the hunter (9), the tank spider (its burst: 45) and the kinds above, the drones not —
do half again the damage they first did, everywhere. In **Hard Survival** the same robots, the guardian giant
and the Guardian train's roof cannons do another 1.5 times as much
(`hardSurvivalDamage` in the data, asked at every hit, see [HARD_SURVIVAL.md](HARD_SURVIVAL.md)); the two scan drones carry a
1 there on purpose. At a ship wreck the surface spawner's machines still do 1.5 times their damage, in every mode.

The numbers are data (`EnemyCatalog.Defaults()` holds the same table; `EnemyCodexTests` compares both). The chances are
constants in `GameServerGuardianVariants.cs`.

**On the wire.** `NetCombatEntity` got two additive fields: `Variant` (the enemy key, only for the kinds above that the
entity kind does not already say) and `Pose` (`GuardianPose`: normal, flying, training, powered down). An older client
ignores both and draws the robot it knows, so the protocol version did not change. The entity kind stays what the rest of
the code asks for: `Creature` for the robots, `AlienMonster` (the strong machine) for the core's guard.

## 2. Sword or laser (#4373)

`NewGuardianRobot` builds every plain robot — planet spawns, bay releases, shuttle camps. `CarriesGuardianLaser(id)` is a
stable hash of the id, so a robot keeps its weapon for life. The shooter uses the machines' own hunt with two differences:

- **Range and sight.** A machine whose `AttackRange` is longer than a touch does its damage along a clear line of sight only.
- **Distance.** `TryShooterGoal` lets it walk up to 6 blocks, hold there, and step back when the target is closer than 3.5.

Loot, health and kill credit are the sword robot's.

## 3. The jetpack robot — the Boarding Guardian (#4374, #4447)

Its name in the game is the **Boarding Guardian** ("Enterwächter", Justus' name for it, #4447: it turns up only at the giant
wrecks). The data key stays `guardian_jetpack` and so does every identifier in the code — saves and Codex progress keep it.

`JetpackTurnAtGiantWreck` (planet) and `JetpackTurnAtGiantDerelict` (aboard) decide from a stable hash of the world and the
spawn's ordinal. It takes an ordinary slot of the machine cap.

It walks until it hunts; then it hovers two blocks over the ground and circles its target on the scan-drone's ring
(`StrafeRingPoint`, the tight ring inside a wreck). It clears three blocks, a wall of four holds it — the scan-drone's rule, so a base
that keeps drones out keeps it out as well. Under a ceiling too low to fly it stays on its feet. Its height is eased
(`JetpackClimbSpeed`), and it lands when it loses its target.

## 4. The guard of the core (#4375)

`CoreGuardSystem` (a subsystem behind `ICoreGuardHost`, [ADR 0019](adr/0019-gameserver-subsystems.md))
ticks on the world that holds the core chamber and nowhere else.

- **Posts.** Two in the chamber's far corners, two on the ground beside the mouth of the shaft. A guard takes its post when a
  player on foot is within 48 blocks (seen from above).
- **Keeping a post.** `CombatEntity.Post` is the anchor: a guard fights whoever comes within 14 blocks (7 in height) of the
  post and walks back otherwise. A machine with a post is outside the world's machine cap and never despawns for distance.
- **The gate.** `RefusesHack` holds the breach while a guard really stands in the chamber — it looks at living entities, not
  at a count of beaten posts. With hostile machines off, in Creative, or with a post walled up there is no guard and no gate:
  **the finale can always be finished.**
- **Beaten is beaten.** A guard that is gone while a player is within 64 blocks is booked in `StoryState.CoreGuardsDefeated`
  (additive in the save); one that was only unloaded comes back. Starting the story over clears the set.
- The win removes the guards with the world's other machines.

## 4a. The Archive Guardian (#4448)

`ArchiveGuardSystem` (behind `IArchiveGuardHost`, host side in `GameServerArchiveGuard.cs`) puts one sentry at each old place of
the Scout and Pioneer Service on the active world: every SPS lab, every guide-tower ruin ([SPS_TOWERS.md](SPS_TOWERS.md)) and the
server halls of the headquarters on Earth (`earth_sps_hq_servers`). It is the core's guard in look and post logic, weaker
(the hunter's hull and a third, the shooter's half of the hunter's damage), and it locks nothing.

- **Where the post stands.** Searched once per world load, ring by ring from the middle of the place, on its own ground: a
  tower's yard (its footprint and 10 blocks round it, the feet within 3 rows of the seat), a lab's compound near its middle (8
  rings, the floor row or close to it), the halls' level 1 by the consoles' plaza (16 rings). A tower's post keeps **20
  blocks** (seen from above) from its relay console and its capsule tank — the steps of the story *The Sky-Light* and *The
  Sleeper* — so the sentry's reach of 14 never covers them; a tower without such a spot gets no sentry. The labs and the halls
  hold nothing the story needs.
- **Awake.** A sentry takes its post while a player on foot is within 48 blocks of it (the core guard's range) and goes off
  duty, unharmed and unbooked, once nobody is within 96. Like every guard it is outside the machine cap and never despawns
  for distance (`CombatEntity.Post`).
- **Strength.** Its elite tier stands where the planet machines come as hunters (Frequent, Extreme, the frontier's danger).
- **Beaten is beaten.** One whose hull was brought to zero is booked in `WorldMetadata.ArchiveGuardsDefeated`
  (`tower|lab|hall:<location>:<x>:<z>`, additive in the save) and never comes back. One that is taken away unharmed — the
  win over the Guardian clears every loaded world's machines, deep water strands a machine — is no defeat, whoever stood
  near: the post is manned again.
- **When.** Only with the planet machines on (`PlanetEnemiesActive`: never on a peaceful world, never in Creative/Sandbox).
  Nothing here touches world generation — the places are the ones the world already stores — so old worlds get their
  sentries too.

## 4b. The commanders and the legionary (#4449)

Three kinds after ideas of Justus, all in `GameServerGuardianCommanders.cs`. None has state of its own: the size of a group and
every roll are worked out where the group or the machine is made. When a commander falls the others fight on — there is no
leader link, no flight and no aura.

- **Commander space drone.** `SpawnAmbientDrones` replaces the old ambient drone loop. `CommanderLeadsFlight` is a stable roll of
  the place, the flight's number and the world. The first flight from a place is always the ordinary patrol, the quiet
  flight (every fourth, #741) stays quiet, and a sector with drones shot down since it re-armed gets none (a cleared sector
  stays clear); a quarter of the other flights (`CommanderFlightShare`) roll a commander — about one flight in five. Its flight holds the commander and the space-enemy level plus two drones (`CommanderFlightSize`: Rare 4,
  Normal 5, Frequent 6, Extreme 7 — never more than the finale's eight); drones shot down still stay down until the sector
  re-arms, the commander counting as one of them. All are patrols (`NewGuardianPatrol`), so the truce of a Guardian ship (#4436)
  holds for them. The commander has three times the drone's hull, one and a half times its damage, the drone's notice range and
  a lower top speed (`CommanderProfile`). The finale's gauntlet and the escort cruiser's called drones name `space_drone`
  themselves and never bring a commander. Its hull is its own: see [GUARDIAN_SHIPS.md](GUARDIAN_SHIPS.md) §4.
- **Commander scan drone.** When the planet spawner places a scan drone, `ScanCommanderTurn` asks whether it comes as a
  commander: no commander scan drone may be within the machines' leash (150 blocks) of that player, and the stable roll of
  the world's spawn ordinal must fall in the eighth (`ScanCommanderShare`). `LeadScanDroneGroup` then makes the placed drone
  the commander (it keeps its id) and puts up to three scan drones round it, four blocks off, each only where the scan
  drone's own spot rules allow. The group comes as one: the commander takes the slot the spawner had free, its drones may
  stand over the machine cap (a world with one player on Normal has a cap of two — a group that had to fit under it would
  never come), and the spawner waits, as at any cap, until the world is back under it. Only where the planet machines are on.
- **Legionary.** `NewSurfaceMachine` wraps the spawner's `NewPlanetMachine`: a hunter whose id rolls the spear
  (`CarriesGuardianSpear`, a quarter) becomes a legionary — the hunter's body, a quarter more health and about a quarter more damage, and a reach of
  5 blocks. That is still melee: `TryShooterGoal` lets every machine up to `MeleeRules.MeleeReach` walk straight in, so the
  legionary does not keep a shooter's distance. Hunters come from the surface spawner only where the machines are tougher
  (Frequent, Extreme, the frontier's danger), and only there; a derelict's bay, a hunter site's guard and the giant's robots
  stay as they are. It drops the hunter's loot, the hunter's hacking chip now and then, and the **Guardian spear** in about
  one of twelve (`EnemyCatalog.LegionarySpearChance`, a rare drop of `data/enemies.json`).

**On the wire** all three are named by `NetCombatEntity.Variant` (`GuardianVariantOf`), which serves the space and the planet
lists alike. The entity kind stays the plain one (`Drone`, `ScanDrone`, `AlienMonster`), so an older client draws the plain
machine.

## 5. The training robots (#4376)

`TrainingGuardianSystem` (behind `ITrainingGuardianHost`) puts one robot on each `training` marker of an inhabited station
while somebody is aboard. It is no enemy:

- It is **not in the world's machine list**. Sentries, blast cubes, fire, the Crystal Net, companions and every other system
  that fights machines never see it; only a player's own hit reaches it (`OnHit`). The client gets it in the same list message
  with `Hostile` false, so compass, thermal vision and damage warnings ignore it without a special case.
- A hit rouses the robot and every other one within 12 blocks, so the whole room answers (#4378): they side-step and shoot back
  until 20 seconds after the last hit — a shot is a picture and a sound, no damage.
- A side-step goes one block out and back, with a rest of 1.25 seconds at each end. The rest is longer than the client's
  one-second limit for "it stood still", otherwise it is drawn as a slow walk. Sides with another free cell behind them come
  first, so a robot does not walk up to a wall.
- Its hull lasts for at least three hits of the strongest weapon.
- At zero it powers down for 8 seconds (`GuardianPose.PoweredDown`; aiming skips it), is whole again and trains on. No loot, no story or
  mission credit, no fight clock, in every game mode.

The rooms and their kits are data (`tools/gen_station_training_room.py`), for worlds of terrain generation 55 and later — see
[LIVELY_PLACES.md](LIVELY_PLACES.md) §8 and [WORLD_GENERATION.md](WORLD_GENERATION.md) §70.

## 6. How they look (client)

`WorldEntities.Guardians.cs` dresses the one robot body the game has. `GuardianSkin` says per kind: plating, colour of the
eyes and stripes, and which parts it wears — antenna, visor slits, jetpack, crown, gold trim, the target on the back. All of it
is built from simple meshes and the existing textures; the pale plating is the robot's own texture, brightened at run time.
The plates of every machine — colours included — live in `EnemyTextures.cs` since #4902, one shared material and one texture key
per machine and surface, so players can paint them ([CREATOR_SUITE.md](CREATOR_SUITE.md) §2). A new variant adds its key to
`EnemyTextureKeys.Looks` (or to `LookOf`, when it wears another's plates) and its colours to `EnemyTextures.PaintOf`.

- The **sword** and the **laser** are the items a player can own (`guardian_sword`, `guardian_laser`), from the same gear
  builder, so a robot carries what its wreck could have held. Since #4502 the player's Guardian gear glows blue in the
  data; `GiveItem` hands the robot (and the legionary's spear, and the codex portraits) the model with its lights turned
  red (`EscortGuardLook.RedParts`: every blue-dominant `energy` part takes its brightest channel as red), so the core's
  machines stay red. Their shots keep their own `GuardianShotColor`.
- The **rifle** of the others is one model in three colourings that follow the plating: white and red, turquoise and red
  (lighter since #4447, with light turquoise trim — the Boarding Guardian's plates were near grey in a dark wreck), gold and
  red (the core's guard and the Archive Guardian).
- The **Archive Guardian** (#4448) is the core's guard without the three prongs: the crown's band and its jewel, the gold trim,
  the gold rifle, the same height, no horns.
- The **legionary** (#4449, `WorldEntities.Commanders.cs`) is the hunter without its forearm blades: two golden horns on the
  helmet, a visor, the Guardian spear in its right hand (the item a player can own, from the gear builder), and its claw swipe
  starts a little further off. The **commander scan drone** is the scan drone in dark grey, two fifths bigger, with a big red
  eye, a red iris and pupil, and two long wings with red edges and tips instead of the side fins. The **commander space
  drone** flies its block hull (the server sends it); its target frame and the space scanner name it by `Variant`, its Codex
  portrait builds the hull from the layout (`NpcHullLook.PortraitDesign`).
- `TickGuardian` and `PoseGuardian` aim the gun at the target, light the jetpack while the pose is flying, and hang the head
  of a powered-down one.
- The Codex portraits build the same bodies by key.

## 7. Codex

`Codex → Enemies` is built from the definitions. New with these kinds: a group "Space stations" (`"where": "station"`) and the
reach of a kind that shoots (`ui.wiki.enemies.range`). A first meeting counts as for every other kind; a training robot is met
within 9 blocks.

## 8. Adding a kind

1. An entry in `data/enemies.json` and the same one, in the same order, in `EnemyCatalog.Defaults()`, with its three texts.
2. Where it comes from: the robots' spawn seam (`NewGuardianRobot`) or a system of its own when it has state.
3. `GuardianVariantOf` on the server when the client cannot tell it by the entity kind, and a `GuardianSkin` on the client.

## 9. Tests

`GuardianDamageModeTests` (#4674: the damage in each game mode), `GuardianVariantTests` (share and stability of the weapons, reach and distance, a wall in the way, walls of three and four, low
roofs, no jetpack away from a giant wreck, posts, the gate, a restart, hostile machines off), `TrainingGuardianTests` (kits and
gate, posts with headroom, a hit that does not hurt, the neighbour that joins in, down and up again without loot, a visitor left alone),
`TrainingGuardianMotionTests` (what the client draws: steps and rests in turn), `ArchiveGuardTests` (a sentry at a tower ruin, a
lab and the server halls only once a player comes near, the tower's post clear of its console and tank, off duty unwatched,
beaten for good across a restart, none with the planet machines off or in Creative, holding the post),
`GuardianCommanderTests` (#4449: the commander's share and flight size, its hull among the drones' hulls, the truce, no
commander in the gauntlet, the commander hull no ship, the scan commander's group and its room rule, the legionary's share and
stats, walking in, the spear's drop), `EnemyCodexTests`, `MarkerSilhouettesTests`.
