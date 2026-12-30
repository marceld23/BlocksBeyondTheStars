# Hard Survival, the fallen (#3765) and the bare fist (#4621)

A young player's wish: *"an apocalypse mode with extremely many machines … oxygen and hunger run down slowly, and a
death means you can look at the world but nothing else; in multiplayer the others can bring you back."* Hard Survival is
the **fourth mode** of the new-world screen. This note says what the mode is made of and how the death rule works.
(Oxygen and hunger ran down slowly until 2026-12; since #4835 they run at the normal rate.)

## The modes are one table of rules

`WorldModes` (`Shared/Configuration/WorldModes.cs`) is the one place that says which modes exist, which of them the
new-world screen offers and in which order (`Offered`: Sandbox, Adventure, Explorer, Hard Survival; Creative is still
known, but no card any more) and which rules each sets (`Apply`). The new-world screen (`WorldCreationOptions.ForMode`, on
top of the player's world options), `/gamemode`, the save's sidecar and the world list all read it.

**Adventure** (#4834) is Explorer with `GameRules.HungerHurts` off (`--hunger-harm false`): the food bar stays and runs
down, but an empty stomach costs no health. The client hears it as `ServerRules.Hunger` = `Harmless` and asks one place,
`HungerView.EmptyStomachHurts` (Client.Core): the bar then never blinks or beeps, and no damage is called starving. On the
server VEGA's hunger tips give way to one line that says so (`vega.hint.hunger_harmless`), and the tutorial's lesson about
the bars has a variant (`world:hunger_harmless`).

**Hard Survival** sets:

| Rule | Value | Server switch |
|---|---|---|
| Alien enemies (planets) | Extreme | `--planet-enemies Extreme` |
| Bandits | Extreme | `--bandits Extreme` |
| Enemies in space | Frequent (Extreme stays Extreme) | `--space-npcs Frequent` |
| Space combat, ship weapons | on where they were off (PvE, NpcsOnly) | `--space-combat PvE --ship-weapons NpcsOnly` |
| Environmental hazards | Hard | `--hazards Hard` |
| Oxygen consumption, hunger | Normal | none, it is the default |
| Death | **Revive** | `--death-penalty Revive` |

`/gamemode hard` (also `überlebenskampf`) sets the same rules on a running world (`GameServerWorldMode.cs`). Leaving the
mode puts a level that still stands at Hard Survival's value back to normal; one that an admin changed stays, and so does
space combat. A Hard Survival world from before keeps the rules in its save.

**Machines come back sooner** (#4835, `GameServerEnemies.cs`), only while `HardPacing` holds — the mode is on and the world
was created with the new pace (`WorldMetadata.PacingVersion`):

| | Explorer, and every older world | Hard Survival in a new world |
|---|---|---|
| A free slot is refilled after | 20–45 s | 10–20 s |
| Pause after a destroyed machine | 10 s | 5 s |

The number of machines at once is the same, and after the Guardian's defeat `RemnantPaceFactor` slows both down.

There is **no stored mode**. As with the others the mode is read back from the rules (`WorldModes.Of`): a world whose rules
carry `DeathPenalty.Revive` is Hard Survival — in the server (`CurrentWorldMode`), in the save's sidecar
(`WorldSaveSummary.ModeOf` → `"hard"`) and in the world list (`SavedWorld.ModeKeyOf` → `ui.save.mode_hard`). Sandbox
wins over it (nothing dies in a sandbox).

`DeathPenalty.Revive` is **appended** to the enum, so stored values keep their meaning, and it needs no new row in the
server's option table (`--death-penalty` takes every enum name). The world-options page keeps its four steps
None … Hard; only the mode sets Revive (`WorldCreationOptions.ReviveOnDeath` replaces the step when it is set).

On top of the rules the mode makes **every Guardian machine on the ground but the scan drones hit 1.5 times as hard** (#4674). The factor is data:
`hardSurvivalDamage` of each enemy in `data/enemies.json` (`EnemyDefinition.HardSurvivalDamage`, 1 when left out).

| Enemies | Factor |
|---|---|
| Guardian robot (sword, laser), Boarding Guardian, hunter, legionary, tank spider, core guard, Archive Guardian | 1.5 |
| Guardian giant | 1.5, on each of its blows (`GuardianGiantRules`): the leap 33 instead of 22 |
| The Guardian train's roof cannons | the Guardian robot's (they have no entry in the file): 6 per shot instead of 4 |
| Scan drone and its commander | **1, written into the file**: they are weak on purpose for young players, in every mode |
| Everything in space (it hits the ship's hull, not the player), the training robots, robbers, wildlife | 1; the server does not read a value for them |

The server multiplies at every hit (`ModeDamageFactor`, `GameServerModeDamage.cs`), before the armour, and never when it builds
the machine — so `/gamemode` counts at once for the machines that already stand there. A robot companion takes the plain
damage. The Codex shows the mode's numbers (`EnemyCodexText.Entry`, `hardSurvival`).

Not part of the mode, although the issue's first table listed them: *Aggressive creatures* (the rule has no reader
anywhere in the game) and *Frontier danger* (it has no launch switch; an admin can switch it on in the world rules).

## Machines and robbers when the rules change on a running world (#4668)

`/gamemode sandbox` and the world rules can turn the machines (`PlanetEnemiesActive`) or the robbers (`BanditsActive`) off
while some are standing around. `HostileStandDownSystem` (ADR 0019; glue in `GameServerHostileStandDown.cs`) handles that
moment. It compares the rules with the last tick of each loaded world, so every world of the server follows, and the next
`PlanetEnemyList` tells every client.

| Who | Turned off | Turned on again |
|---|---|---|
| Machines that roam, drones, tank spiders | go | arrive at a fresh world's quick start |
| Guards with a post (core, archives, stations), the train's machines, bay robots | their own systems take them away; no defeat is booked | their own systems post them again |
| An awake guardian giant | walks home and lies down | may wake again |
| Lone robbers | go; a hold-up ends as "fled", nothing is lost | come by the ordinary rolls |
| Guards of a robbers' camp | go; the camp does not count as cleared | are back, unless the camp was cleared |
| A robber a held mission needs (police job, camp bounty or chain step) | stays, calm (`CombatEntity.CalmForMission`, not hostile), so the mission can be finished | is hostile again |
| Robot companions, pets, training robots, police officers | unchanged | unchanged |

Machines and robbers are never saved, so a Sandbox world is loaded without any.

The client asks one question before it plays an attack, on foot and in flight: `HostileActivity` (`Client.Core`), read from
the `ServerRules` it was sent. `WorldEntities` (machines, robbers), `CreatureView` (animals) and `SpaceView.Combat` (ships)
use it; without a yes there is no lunge, no bite, no laser bolt and no attack sound. `ServerRules.GameMode` is the mode of
the receiving player, so `ServerRules.FootHostiles` says "Off" while the world itself is Sandbox: a player with
`/mode Player survival` there is not attacked on foot, but still hunted in space.

A calm mission robber stays calm when he is hit (`OnBanditAttacked`), and neither a sentry post nor a robot companion shoots
at him (`NearestSentryTarget`): he is the player's to catch or beat. Tests: `HostileStandDownTests`, `HostileActivityTests`,
`AdminWorldModeTests`.

## The fallen

Rules: `Shared/Definitions/FallenRules.cs`. Server: `GameServerFallen.cs`. Client: `FallenView.cs`, the banner's rule
in `Client.Core/FallenBanner.cs`.

**Falling.** `RespawnPlayer` first fills the salvage capsule as for Normal and Hard — the things stay at the place of
death — and then asks `FallInsteadOfRespawn`. It answers yes for a death **on foot on a world** under the Revive rule.
A death in flight, on a spacewalk, inside a ship or on a station, and a defeat by another player (#2972), respawn as
everywhere: there is no place a team-mate could walk to, or nothing to punish.

**Watching.** The fallen player

- cannot be hurt and is ignored by every hostile (`GodMode` — a session flag, never saved),
- flies (`Fly`), and the client flies the admins' observer camera, because the server reports
  `PlayerStateUpdate.Spectating` for them,
- is invisible to the other players (the presence's `Stealthed`),
- may send only what `FallenMayHandle` lets through: moving the camera, chat, the far view and the star map, a call
  for an admin — and the wish to start again.

It is deliberately **not** the admins' observer mode (`ObserverSystem`): that one gives up the parked ship and the
landing pad, hides the player from every list, logs as staff and may remove blocks. `session.Spectating` stays false
for the fallen; only the client is told the same thing.

A light pulses every two seconds at the place somebody fell (`WorldFx` kind `signal_ping`, sent to the players on that
body), and everybody is told in the chat line that `{player}` has fallen.

**The ways back.**

| Situation | What happens |
|---|---|
| Another player uses a **medkit** within its radius (6 blocks) of the place of death | The fallen player stands up there with the medkit's health (45), full oxygen and at least 30 hunger. `MedkitWouldHeal` counts a fallen player in reach, so a medkit used only to revive is not refused as "everybody is healthy". |
| Nobody else is standing (singleplayer, or the others have left) | After `FallenRules.AloneSeconds` (60) the player may start again at the ship. |
| **Everybody** has fallen (two or more) | All of them may start again at once; the permission stays once given, so the first one standing again does not lock the others out. |

A restart is always the player's **own intent** — the death screen's `RespawnChoiceIntent`, sent by the banner when
the Interact control is pressed — and `RestartFallenAtShip` checks it again. The server tick never moves a player; it
only works out who may restart and tells the client when the answer changes kind (`RespawnOptions.Fallen`,
`RestartInSeconds`: -1 wait for the team, a positive count, 0 now). The client counts a positive number down itself.
The wake-up at the ship after watching is no second death: `RespawnNotice.Died` is false, so there is no second death
flash and no "you have died" gate.

**Leaving and crashing.** Nothing of the state is saved. A fallen player who leaves is put back at the ship, alive,
before the save (`FallenOnLeave`, a leave step) — leaving is no way to stand up where one fell, and nobody may come
back hanging in the air. For a save written while its player watched and never saw the leave (a crash), the player
carries the milestone `fallen:pending`; `LoadJoiningPlayer` undoes it the same way.

## The bare fist on hard material (#4621)

Justus' second wish for the mode: *"you should be able to hit hard material, but it should hurt you — not much, but the
more cracks, the more damage."* Everywhere else a block that asks for a drill refuses a swing without one. In Hard
Survival a player who has lost every tool still gets wood and stone.

Rules: `Shared/Definitions/BareFistRules.cs`. Server: `GameServerBareFist.cs`, asked by `HandleMine` where the tool rule
is asked — after every protection check, so nothing protected gives way to it.

| Rule | Value |
|---|---|
| Where | A world whose death rule is `Revive`. A player whom nothing can hurt (god mode, a Creative override) pays nothing |
| With what | Nothing in the hand, or a thing that is no tool (a block, food). A weapon, a scanner or a gadget keeps the refusal |
| Which blocks | Blocks that ask for a drill of tier 0 or 1 — what the wooden pickaxe breaks. Titanium-class blocks (tier 2 and 3) keep asking for their drill |
| Effort per hit | 0.4 (wooden pickaxe 0.6, basic drill 1.0): stone takes 16 hits |
| Rhythm | One hit every **0.55 s** on a block it covers (`HardHitSeconds`, #4673): stone takes about 9 s, with the wooden pickaxe 3 s. Soft blocks keep 0.22 s, in every mode |
| Price per hit | 0.5 health on an untouched block, up to 2.0 on the hit that breaks it — a log costs about 6 health, a stone about 21 |
| Floor | A hit that would leave less than 10 health is refused (`srv.mine.fist_too_hurt`); it never kills |

Armour takes nothing off (it is one's own fist), and the body's own healing waits as after any hit. The first such hit of a
session is explained once (`srv.mine.fist_hint`, `PlayerSessionHazards.FistHintTold`). The cracks, the red flash and the
flinch are the ones the client shows for any hit; there is no new message on the wire. While the button is held, the client
keeps hitting by the same rule (`PlayerController.FistKeepsHitting`, from the `DeathPenalty` in `ServerRules`) and stops at
12 health, so it never piles up refusals; a single click is still sent. Every hit — held or clicked — waits for the rhythm
(`PlayerController.SendMineHit`), so quick clicking is no faster, and the hand swings once per hit. Like the rhythm of the
tools it is kept by the client: the server has no clock for mining hits and counts the effort and the price of each one. The fist works on the blocks of a
world only, not on an asteroid or a wreck during a spacewalk.

## Wire

No new message. `RespawnOptions` gained three additive fields (`Fallen`, `FallenAgain`, `RestartInSeconds`); an older
client shows its ordinary choice screen, whose answer the server refuses until a restart is allowed.

## Tests

`FallenTests` (server: falling, the capsule, the gate, the medkit there and only there, alone after a minute,
everybody fallen, leaving, the crash marker, the mode in the sidecar), `HardSurvivalWiringTests` (client: the banner's
rule, the world list, the mode cards' launch options, the wiring), `HardSurvivalPaceTests` (server: the refills in new and old worlds), `WorldModesTests` and `AdminWorldModeTests` (the table, every switch), `BareFistTests` (server: the mode, the tier limit, the
growing price, the floor, a tool in the hand,
the rhythm against the wooden pickaxe's), `GuardianDamageModeTests` (server: the robots' damage in each mode, the scan drone's, a switch on a running world), and one test each
in `TankSpiderTests` (the burst), `GuardianGiantServerTests` (the blows) and `GuardianTrainTests` (the guards, the roof cannons).

## Open

Never seen in the running game: the banner's place on the screen, the four narrower mode cards in every language,
whether Extreme machines plus Extreme bandits is fun or only loud. The fallen do not show in the player list as
fallen, and the place of death has no marker on the map — the pulsing light and the chat line carry it.
