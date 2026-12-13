# Guardian variants

The Guardian robots on foot used to be one machine in two strengths. Since #4373–#4376 there are five more kinds, after
drawings by Justus: a plain robot carries the sword **or** the laser, a rare one at the giant ship wrecks has a jetpack, the
core of the finale has a guard, and some space stations have harmless training robots. This document says what each does and
where it lives in the code. The boss machines are a different topic: [GUARDIAN_GIANTS.md](GUARDIAN_GIANTS.md).

## 1. At a glance

| Key (`data/enemies.json`) | Where | Health | Damage per second / reach | What decides it |
|---|---|---|---|---|
| `guardian_robot` | planets, guardian bays, camps | 30 | 4 / touch | every plain robot that is not a shooter |
| `guardian_laser` | the same places | 30 | 2 / 10 blocks | a third of the plain robots, by the robot's id |
| `guardian_jetpack` | giant ship wrecks (planet and space) | 45 | 3 / 12 blocks | 15 % of the spawns within 24 blocks of a wreck, 25 % of the walking releases of a giant wreck's bay; one at a time |
| `core_guard` | the Guardian core | 100 | 3 / 10 blocks | four posts, hostile machines on |
| `training_guardian` | training rooms of inhabited stations | 150 | 0 / 12 blocks | one per `training` marker |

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

## 3. The jetpack robot (#4374)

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

- The **sword** and the **laser** are the items a player can own (`guardian_sword`, `guardian_laser`), from the same gear
  builder, so a robot carries what its wreck could have held.
- The **rifle** of the other three is one model in three colourings that follow the plating: white and red, dark turquoise
  and red, gold and red.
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

`GuardianVariantTests` (share and stability of the weapons, reach and distance, a wall in the way, walls of three and four, low
roofs, no jetpack away from a giant wreck, posts, the gate, a restart, hostile machines off), `TrainingGuardianTests` (kits and
gate, posts with headroom, a hit that does not hurt, the neighbour that joins in, down and up again without loot, a visitor left alone),
`TrainingGuardianMotionTests` (what the client draws: steps and rests in turn),
`EnemyCodexTests`, `MarkerSilhouettesTests`.
