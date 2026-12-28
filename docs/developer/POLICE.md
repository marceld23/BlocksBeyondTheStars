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
- **The officer's answer about a robber still at large** (`RobberAtLargeKey`, #4734), to both "a job?" and "where is he?":
  near this officer's city `r_busy` / `r_where`; from another city of this world `r_other_city` (the marker is on this
  map); from another world `r_other_world` (no marker here); no spot for the hideout right now `r_hidden`.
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

## 3. Tests

`ShockCuffsTests` (knock-down, get-up, arrest only while lying, camp bounty credit, animals/machines unaffected, wire
pose) and `PoliceMissionTests` (offer only with a police station, deterministic ids, placement away from players, arrest
completes while a fight does not, return after 60 s, credits on turn-in, one at a time, persistence across a restart).
`PoliceTalkTests` has the officer's talk, with the answers for a job from another city, another world and without a hideout.
Test seams: `SetPoliceStationsForTest`, `WantedRobberForTest`, `PoliceHideoutForTest`, `PoliceMissionTextForTest`,
`IsKnockedDownForTest`, `WirePoseForTest`.
