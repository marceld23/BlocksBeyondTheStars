# Police — shock cuffs and police missions

Issues #4481 (shock cuffs) and #4482 (police missions), part of the police package that also brings the police station
building and its officer (#4480). The police are settlers in armour who still believe in the SPS and want to found it
again; their station stands in some modular cities (never in villages). This page is the map of the **arrest** and
**mission** code. The building, the officer NPC and the police shop are #4480's (`CityPosts.PoliceOfficer`, the `police`
theme in `data/market.json`, which sells the cuffs) — see [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §10.

Everything here is server-authoritative; the client only draws the lying robber and the arrest flash.

## 1. The arrest rule (data-driven)

A tool arrests when its `ToolProperties.Arrest` is true (`"arrest": true` in `data/items.json`; `ItemMods.Apply` copies
it like every tool field). Today only `shock_cuffs` has it. The numbers live in `ArrestRules`
(`BlocksBeyondTheStars.Shared/Definitions/ArrestRules.cs`).

`GameServerEnemies.AttackCombatEntity` hands a weapon hit on a non-creature to `TryCuffsHit`
(`GameServerShockCuffs.cs`) **before** the normal damage path. It takes over only when the tool arrests and the target is
a robber on foot in `_bandits` (`CombatEntity.IsRobberOnFoot`: `bandit` / `bandit_gunner`, lone robbers, camp guards and
wanted robbers alike). Everything else — animals, machines, giants — falls through to the ordinary hit: the cuffs do
1 damage and the usual `staggerSeconds` daze (1 s), never a knock-down.

| Robber state | A cuffs hit does |
|---|---|
| standing | **knock-down** for `ArrestRules.KnockDownSeconds` (2 s): `KnockedDownUntil` set, `StaggerUntil` raised to the same time so every existing daze gate freezes him (no move, no attack, no hold-up step), stagger immunity 1.5 s after he gets up. Counts as attacking him (`OnBanditAttacked`: a hold-up is refused). No damage. |
| lying (`IsKnockedDown`) | **arrest** (`ArrestRobber`) |

`ArrestRobber` removes the robber like a defeat but with no drop at all (not even goods he took earlier) and no
`OnBanditDefeated` loot path: it sends `WorldFx` kind `arrest` (sparks + blue flash on the client) and
`PlanetEnemyDefeated` (the bandit beam-out), then runs the defeat bookkeeping a kill would run — `OnBanditKilled` (a
camp counts down and can be cleared), `OnMissionDefeat` with the bandit target (camp and homestead bounties), scouts,
achievements, the game events `defeat:any` `bandit` and the new `arrest:any` (`bandit` or `wanted`) — and toasts
"Robber arrested!".

**Wire:** the knock-down rides the existing `NetCombatEntity.Pose` byte as `GuardianPose.KnockedDown` (= 4, set by
`PoseOnWire` for a downed robber), the arrest effect the existing `WorldFx` message. No new message, no new field — no
protocol bump. The client (`WorldEntities.Bandits.cs`) eases the robber's rig into a lying pose while the pose is
`KnockedDown` and shows the daze stars lower; `WorldEntities.Arrest.cs` plays the flash, sparks, electric arcs and the
reused `glove_shock_blast` sound.

## 2. Police missions

A settlement board offers a police mission when the settlement has a police station (a `police_officer` marker), the
world's **Bandits** option is on (`BanditsActive`), the player holds no other open police mission and the robber has a
hideout (`TryWantedHideout` finds a spot, #4734 — otherwise the job could never be done and would block every other one)
(`GameServerPoliceMissions.EnsurePoliceMission`, called from `EnsureSettlementWindow`).

- **Id and determinism** (`PoliceMissionIds`): `<placeKey>_police_<slot>_<nickname><r|g>` — the board's place key, a
  running number per board, the robber's nickname index (1–12, `mission.police.robber.<n>`) and `g` for a robber with a
  rifle. The offer is drawn from `BoardRng(boardKey, "police", slot)`, the reward from a second stream, so every player
  sees the same poster at the same board. The id alone rebuilds the poster, the hideout and the robber.
- **Definition:** one `Defeat` objective with the target `wanted_robber` (`ArrestRules.WantedTarget`) — nothing but an
  arrest of this mission's robber advances it, because no other code path passes that target. Rewards 2–3 titanium
  plates (+1 gold bar for the gunner). The giver is the settlement's police officer by name, else the board's
  quartermaster.
- **A bounty:** `IsBountyMissionId` includes police ids, so the definition is stored with `SaveMission` on accept
  (survives a restart even if the board changes) and the mission pays credits as a bounty (half the value of the item
  reward, `ECONOMY.md` § "Missions that pay credits").
- **Texts:** `BoardPostingText` puts the localized poster ("Wanted: {name}", the job with `{name}` and `{giver}`) on the
  board; the AI board-text request skips police missions. The client labels the objective via
  `ui.missions.defeattarget.wanted_robber`.
- **The officer's answer about a robber still at large** (`RobberAtLargeKey`, #4734): near this officer's city `r_busy` /
  `r_where`; from another city of this world `r_other_city` (the marker is on this map); from another world
  `r_other_world` (no marker here); no spot for the hideout right now `r_hidden`. "Where is he?" always gets that answer;
  "a job?" gets the swap instead of the last three where there is one.
- **The swap** (`GameServerPoliceSwap.cs`, #4742): who asks for a job while holding one from another city or world, or one
  without a hideout, is offered to hand it back for one of this station's — the second step of the talk (`police_officer`,
  node 1, consequence `policeswap`). No penalty. The new job is the one this station would offer anyway, with its normal
  reward; only for this station's own job without a hideout is it the next number whose robber has one (at most eight are
  tried). The job handed back is its station's next job again, the very same id. One swap per player, station and in-game
  day (milestone `police:swapped:<day>:<place>`; only today's are kept), so there is nothing to fish for.
- **Reporting:** a caught robber can be reported at any police officer (`CaughtPoliceMission`, #4742) or at any settlement
  board, once — the ordinary turn-in. After a restart on another world the job is known only from its id;
  `EnsurePoliceMissionDef` coins it again for the officer, with the same reward.
- **One at a time:** `HandleAcceptMission` refuses a second police mission with `@srv.police.one_at_a_time`.

### The wanted robber

`TickWantedRobbers` runs in the bandit tick:

- **Placement** (`TryPlaceWantedRobber`): for every holder on this surface with an open (active, not yet caught) police
  mission and no robber placed, a robber is created at the **hideout** — `ArrestRules.HideoutMargin` (22 blocks) outside
  the settlement's footprint, on a bearing seeded by the mission id, the first of eight bearings whose column a lone robber
  may stand on (`BanditColumnRejected`). Never within `SpawnClearance` (16 blocks) of a player; a failed try waits
  `RetrySeconds`. He is hostile from the start, keeps to the hideout like a camp guard (`CampGuardIntent`), carries no
  loot, and his `Name` is the English nickname (face seed); players read the nickname in their language.
- **Ownership:** `WantedMissionId` + `WantedHolderId` on the `CombatEntity`. He is removed quietly when the holder leaves
  the world, logs off or the mission is no longer open, and placed again when they come back — multiplayer-safe, each
  holder has their own robber.
- **Arrest:** `OnWantedRobberArrested` completes the holder's objective whoever cuffed him, saves the player, refreshes
  the mission list and markers and toasts "You caught …!". The holder turns the mission in at a board as usual.
- **Beaten in a fight** (or by a sentry, fire, …): `OnBanditKilled` → `OnWantedRobberGone` — the mission is not
  completed, the holder hears "… ran off!" and the robber is back at the hideout after `ReturnSeconds` (60 s). A player's
  win over him (`HitDefeated`) is no win at all: no achievement step, no `defeat:any`, no bounty objective, no loot.
  Fighting him is therefore never a way to finish the job, and never a farm.
- **Map:** `MarkerSystem` asks `AddPoliceMarkers` for a marker `police:<missionId>` at the hideout (danger icon, blue),
  labelled with the nickname, only for the holder and only on that world.

## 3. The police at night (#4741)

`PoliceNightSystem.cs` decides, `GameServerPoliceNight.cs` is its host; the walking is the night watch's
([LIVELY_PLACES.md](LIVELY_PLACES.md) §5). The round needs a station and a night watch (`PoliceWalksHere`); a metropolis has no
night watch, so nobody of the police walks there. Nothing is stored or stamped, so existing worlds have both.

- **The officer** walks on about five nights of seven, besides the two residents, with the lantern in the hand instead of
  the weapon. One draw per station and night; the night is numbered from noon to noon (`NightAt`), so nothing changes at
  midnight, and a night slept through (#4848) counts as one. The morning after, the officer sleeps until 0.34 of the day instead of the ordinary hour.
- **The counter is not left empty:** from the officer's evening to the morning, while a player with a caught robber stands within
  12 blocks of it, the officer comes back (or gets up) and walks on afterwards. The talk works anywhere on the round, too.
- **The repaired Guardian** stands in about one station of three (`HasGuardian`, a draw of its own per station). Data:
  `RepairedGuardian` in `Shared`. It is spawned after everybody else, with a generator of its own and ids from 1,000,000,
  so no name, look or hour of anybody else moves. Its place is the nearest free floor cell beside the officer that is not in
  a doorway, read from the stamped layout (`GuardianSpot`). By day it stands there, every night it walks. In a metropolis it
  stands there at night too, and leaves out the line about its round.
- **Beginning apart:** the police set out later than the residents, so the first stop of each is the one farthest from where
  everybody else is on the round at that moment (`PoliceRoundStart`).
- **It is no enemy.** An NPC in `_npcs`, never a combat entity: nothing can aim at it, no codex and no kill counts it, and it
  never fights. It says three lines in turn (`npc.police_guardian.line.1`–`3`) — repaired, the light is blue again. They do
  not say who made it an enemy ([LORE_STRUCTURE.md](LORE_STRUCTURE.md)).
- **The look** (`RepairedGuardianLook`, `Client.Core`): white body, navy legs, a chequered band, a badge, a light bar on the
  head and blue eyes. No enemy has a white body, squares or anything on its head, so it is told apart without colours.
- **No stop before a door:** `ClearRoundStop` moves a stop off a door (a settlement's or a player's) or out of a passage one
  block wide, or drops it; a door hung during the night is skipped (`GoToNextRoundStop`). This holds for the residents too.

## 4. Tests

`ShockCuffsTests` (knock-down, get-up, arrest only while lying, camp bounty credit, animals/machines unaffected, wire
pose) and `PoliceMissionTests` (offer only with a police station, deterministic ids, placement away from players, arrest
completes while a fight does not, return after 60 s, credits on turn-in, one at a time, persistence across a restart).
`PoliceTalkTests` has the officer's talk, with the answers for a job from another city, another world and without a hideout, the swap
and the report at another station. `PoliceNightTests` has the draw, the round, the doors, the repaired Guardian and a real city;
`RepairedGuardianLookTests` (client) the look.
Test seams: `SetPoliceStationsForTest`, `WantedRobberForTest`, `PoliceHideoutForTest`, `PoliceMissionTextForTest`,
`IsKnockedDownForTest`, `WirePoseForTest`.
