# Random mini events ("incidents") — how it works

Status: implemented (epic #4169, issues #4152–#4168; the two alien visitors: epic #4406, issues #4407–#4412). Last
updated 2026-12-15. Live Done/Open status: [../../TODO.md](../../TODO.md). The idea comes from the school club
"Building Games with AI"; the two visitors were designed by Ms Krämer's English class.

## Overview

Now and then something small happens to a player: the ship's drive fails and must be restarted, a crash-landed ship of
the Tumblis needs a few materials, a young animal has lost its herd. An **incident** is a short, self-contained,
**optional** mission. It comes at random — but never while the player is in danger, in a staged moment, in the basic
training or in the middle of a story. Nothing an incident does can hurt, be lost or run against a clock the player
feels.

Sixteen incidents ship; all of them are data rows in `data/incidents.json` plus one handler each.

| Key | Where | What happens | Reward |
|---|---|---|---|
| `ship_fault` | flight | the main drive fails; the Start Sequence minigame restarts it | 2 knowledge; the Start Sequence joins the DataQubes |
| `lost_cargo` | flight | a trader's three crates drift nearby; collect them and bring them back | a finder's reward, 2 knowledge |
| `trader_breakdown` | flight | a trader needs one energy cell | a few materials, 2 knowledge |
| `stowaway` | flight | a young animal hid in the cargo hold; it hops out at the next landing | 3 knowledge on its home world |
| `tumbli_crash` | planet | the Tumblis' pod crash-landed; bring them two or three materials | a present, 3 knowledge |
| `sps_probe` | planet | a survey probe of the old Service; repair it and read its record | 4 knowledge, a record |
| `bottle_post` | planet | a bottle at the shore holds a map to a chest | the chest, 2 knowledge |
| `unknown_signal` | planet | tune in with the Signal Tuner and find a cache | the cache, 2 knowledge |
| `lost_young` | planet | a young animal follows the player back to its herd | 3 knowledge |
| `ml11_visit` | planet | **rare:** ML11, a small visitor from Banana Planet, is hungry; bring it fruit this world grows | banana saplings and a small present, 3 knowledge |
| `zorby_hide` | planet | **rare:** Zorby from Zorbon plays hide-and-seek in three rounds: fast, flying, invisible | a small present, 3 knowledge |
| `kite_tree` | village | a child's kite is stuck in a tree top | a small present, 1 knowledge, standing |
| `starfall` | village | a night of shooting stars: the village gathers | a small present, 1 knowledge |
| `vega_hiccup` | any | VEGA has the hiccups | 1 knowledge |
| `base_glitch` | base | a glitch in the base core; Circuit Weaver fixes it | 2 knowledge |
| `lost_luggage` | station | a traveller lost a suitcase aboard the station | a small present, 1 knowledge |

## Rules every incident follows

- **Shared, one per place.** A place is a planet or moon, a flight, a station or the inside of the own ship. A place
  holds one open incident, and everyone who is there sees it and may act. Rewards are paid per player, once.
- **Not saved, not in the Missions tab.** An incident lives in RAM. It ends when its lifetime runs out, when it is
  done, or when nobody is at its place any more — and closing the game ends it too. Every hand-over is all-at-once,
  so nothing a player gave is ever lost.
- **How it shows:** a VEGA line (with buttons where the player may choose), a marker on the map and the compass, and
  one row under "Show all objectives" at the lowest rank of the chip order (it is on the chip only when nothing else
  is).
- **No new input.** Objects are found by walking up to them, persons are talked to with E, choices are VEGA's buttons
  or a dialogue's answers.
- **Small rewards:** 1–4 knowledge points and a few existing materials. A per-player counter per incident is kept
  (`PlayerState.StepProgress["incident:<key>"]`), and the game event `incident:done` (argument: the key) is raised, so a
  story pack or an achievement can build on it.
- **Objects are not blocks.** What an incident puts on a planet (the pod, the probe, the bottle, the kite) is a voxel
  object on the path the parked NPC trader ships use — never stamped into the world, never saved, gone with the
  incident. No new block was added.

## The director

`GameServerIncidents.cs` owns the open incidents, the schedule and the handler table.

**Schedule (per player).** The first roll comes 480–720 s after the join. When a roll is due:

1. The world rule is Off, or the player is in Creative mode → a full interval later.
2. The quiet check fails → again in 45 s.
3. Otherwise the definitions whose `where` fits the player's situation are tried in weighted random order (a key that
   started for this player is not picked again for two full intervals) until one handler's `TryStart` succeeds. A
   place that already holds an incident starts nothing.
4. The next roll: **Normal** 1800–2700 s, **Rare** 3600–5400 s.

**The quiet check** (`GameServerIncidentGate.cs`, `IncidentAllowed`) refuses while any of these holds:

| Group | Conditions |
|---|---|
| not playing | not joined, observing, the join's own placement, on the Other Side, dead |
| rules | the world rule is Off; the player is in Creative mode |
| danger | a fight in the last seconds or a waiting robber, a hostile nearby, falling, health or oxygen below 30 % |
| staging | a cutscene waits or was sent in the last 60 s; launch, landing or an automatic transit; the finale's system |
| learning | the basic training runs |
| story | less than 300 s since the player's last story progress (`NoteStoryProgress`: a pack step or chapter done, a story mission handed out, a beat revealed, and — through the game-event bus — missions taken or handed in, lore read, fragments found) |
| flight | a hostile in the flight, a bandit ship or hunter shuttle, a boss there or on its way, ECHO's call being followed, a spacewalk |
| place | anywhere that is not a real planet or moon, a station, a flight or the own ship (so never inside a derelict, a wreck or a vault) |

**A calm flight.** An incident may hold its flight (`HoldIncidentFlight`, the drive failure does): while it does,
`TickSpace` skips the bandit, hunter and boss ticks, and when the hold ends a pending arrival that is due sooner is
pushed to at least 60 s from then. A hold is refused when one of the three is already there or on its way.

**Ticking.** A handler's `Tick` runs once a second with its place's world active: from the per-world step
`TickIncidentsHere` for planets, stations and the ship's inside, from `TickSpace` for a flight. The post-world step
`TickIncidents` does the schedule, the lifetimes, "nobody is here any more" and the switching-off of client effects for
players who left.

**Cleanup.** When an incident ends, its handler's `End` runs first, then the generic cleanup removes everything the
incident listed: its NPCs, its voxel objects, its space entities, its container records, every client effect still on,
its minigame offers and its flight hold.

## What a handler uses

Handlers live in four files by place: `GameServerIncidentsFlight.cs`, `GameServerIncidentsPlanet.cs`,
`GameServerIncidentsVillage.cs`, `GameServerIncidentsHome.cs`. A handler is a set of delegates (`IncidentHandler`):
`TryStart` (build the scene, or return false when the place cannot host it — then nothing may be left behind), `Tick`,
`Choice` (a VEGA button or a dialogue answer), `Talk` (E on one of its NPCs), `MinigameDone`, `End`.

| Need | Helper | Notes |
|---|---|---|
| a VEGA line, with buttons | `IncidentSay`, `IncidentSayAll` | a `ShipAiLine` of kind 3; a button is a normal `ShipAiLine.Choices` entry and comes back as `StoryPackIntent { Action = "incident", PackId = <incident id>, ChapterId = <choice> }` |
| a map marker | `SetIncidentSite`, `ClearIncidentSite` | built per viewer; the label travels as text in the viewer's language (a short noun) |
| the objective row | `SetIncidentObjective` | source `ObjectiveSources.Incident` |
| a reward | `IncidentReward`, `IncidentRewardNearby` | once per player per incident |
| a minigame | `OpenIncidentMinigame` | the story-minigame window, context `incident:<id>`; Skip after two failed tries ([MINIGAMES_AND_WIKI.md](MINIGAMES_AND_WIKI.md)) |
| a client effect | `SetIncidentEffect` | `IncidentState` (tag 370): `ship_fault` (no thrust), `starfall` (more shooting stars) |
| an NPC and a talk | `IncidentNpc`, `IncidentDialog`, `IncidentDialogReply` | a guest NPC (never remembered, never saved); the dialogue is synthetic like a villager's wish |
| a voxel object | `PlaceIncidentObject`, `RemoveIncidentObject` | a `LandedShipState` with the owner `npc:incident:<id>:<name>`; standing in it never counts as "aboard" |
| a spot on the ground | `TryFindIncidentSpot`, `TryIncidentStandSpot` | dry, level, untouched ground away from bases, settlements, pads and hulls |
| a one-shot effect in the world | `VisitorPop`, `VisitorTravel`, `VisitorSound` | a `WorldFx` of a kind from `IncidentWire` (`visitor_pop`, `visitor_dash`, `visitor_fly`) or a `SoundFx`; an older client ignores an unknown kind |
| a calm flight, space entities | `HoldIncidentFlight`, `AddIncidentSpaceEntity` | see above |

## Notes per incident

**In flight** (`GameServerIncidentsFlight.cs`, `…Flight.Stowaway.cs`)

- `ship_fault` holds the flight, switches `IncidentEffects.ShipFault` on for the lead (the client zeroes thrust and
  strafe, drops the autopilot and plays `incident_drive_fault` / `incident_drive_restart`) and opens the Start Sequence
  at once; every 40 s VEGA offers it again with a button. While the drive is down `ShipFaultRefusesJump` refuses a
  hyperjump, a body jump (`TravelIntent`) and a wormhole passage with `@srv.incident.fault_no_jump`; a landing stays
  allowed and ends the incident. A played run pays the knowledge, a skip (VEGA's emergency start) does not — both add
  `start_sequence` to `PlayerState.UnlockedGames` the first time, because no data cube can give that game
  ([MINIGAMES_AND_WIKI.md](MINIGAMES_AND_WIKI.md)).
- `lost_cargo` and `trader_breakdown` share a **held trader**: an ordinary `NpcTrader` with `HeldByIncident`, which
  `MoveTraders` leaves alone. Its pose id is the incident's space waypoint (`Incident.SpaceWaypointId`, carried by every
  VEGA line of the incident but the thanks; the client resolves an `npc:` pose id since #4156). The crates are ordinary floating
  drops, so the tractor beam and flying through them work as always — but the incident's own drops are kept out of the
  flight's saved salvage (`FloatingDropsOf`). The hand-over (within 16 units) counts backpack and hold together.
- `stowaway`: the species is chosen when the player **launches** (the launch body's world is the active one then) —
  peaceful, a land walker, no giant — and remembered for 300 s; the incident may then start in that flight. At the
  landing (`travel:landed`) the animal appears next to the ship on its home world, at half size.

**On planets** (`GameServerIncidentsPlanet.cs` and its parts)

- `tumbli_crash`: the need set is one the world can grant — the same `requires` rule as a villager's wish
  (`WorldGrants`, shared with `GameServerWishes.cs`). The pod (`TumbliPodCells`) is a hollow 5 × 5 × 4 shape of
  existing dye-able blocks in 2 × 2 × 2 patches of eight colours, with a clear window and a white lamp. The hand-over
  takes backpack (and hold, when aboard), never worn gear. Ten seconds after it the pod lifts off (`ShipTransitFx`) and
  the incident completes.
- `sps_probe`: seven cells with a dark blue lamp that is swapped for the lit one on repair. The six records are read
  in order per player (the per-player counter) before one repeats. A record is a probe's measurement, nothing more:
  it never names the Service, the Guardian or a person — VEGA only says "a survey probe".
- `bottle_post` and `unknown_signal` end in an **ordinary treasure chest** (`SpawnStructureLoot`, revealed on the
  planet map): it is saved like every chest and simply stays when the incident ends first. The bottle lies on dry
  ground with open water on one of its four sides; both incidents pick the chest's spot before they start.
- `ml11_visit` (`…Planet.Ml11.cs`): ML11 stands 60–150 blocks away. Its need sets are all food a plant drops
  (`requires: "flora_drop"`, so a world without such a plant never hosts it); where bananas grow it asks for bananas.
  The hand-over is all at once (backpack, and hold when aboard). It pays the helper and everyone within 24 blocks, says
  goodbye 6 s later and leaves with a sparkle pop 9 s after that — no ship, no block.
- `zorby_hide` (`…Planet.Zorby.cs`): after "Let's play!" Zorby shows one power per round. Round 1 it dashes
  (`visitor_dash`), round 2 it flies (`visitor_fly`) — in both it is **out of the world while it moves** (the NPC is
  removed and put back at the new spot 14–24 blocks away; an NPC route faster than 0.9 blocks/s jams, so it never
  walks there) and then stands and waits. Round 3 it is invisible: no NPC at all, the marker stays where it vanished,
  and every 4 s a few green sparkles show the place, with a giggle at every second hint. Coming within 3.5 blocks —
  or, while it stands, talking to it — finds it. The third find pays once, to everyone within 24 blocks; then it says
  goodbye and flies off into the sky. A game nobody finishes ends with the incident's lifetime.

**Village and animals** (`GameServerIncidentsVillage.cs` and its parts)

- `lost_young`: the young one is an ordinary animal at half size (`SizeScale`) with marks on its `CombatEntity`
  (`IncidentYoung`, `IncidentHold` for its herd). While marked it cannot be hit, pushed or burnt
  (`ProtectedFromPlayers`), is never pruned, crowded out, hunted by villagers or swallowed by a sandworm, and its own
  movement intent comes first in the creature tick (`TryLostYoungIntent`, before the begging chain): it walks after
  the player who came within 6 blocks and waits when that player is more than 40 blocks away. It keeps to the wild
  animals' own barriers, so it stops at a cliff, deep water or a town edge. Any end clears the marks.
- `kite_tree`: the tree top is searched in loaded chunks 15–70 blocks from the plaza (a log at the generated surface
  whose foot no player placed, then up through the tree's own blocks). The kite is six tinted cells above it. The
  child is the village's own NPC and never part of the cleanup.
- `starfall`: a gathering on the festival's seating code with its own run key, no tune and no festival state; it
  refuses to start beside a festival or a calendar gathering and gives way to a village festival that starts later.

**Base and station** (`GameServerIncidentsHome.cs`)

- `base_glitch` changes nothing in the world. It ends quietly when the lead walks more than 10 blocks out of the
  zone before choosing.
- `lost_luggage` is the one incident that places a **block**: a `crate` with an empty container on a free floor cell
  of an NPC station (never a player-built, derelict or unguarded one). The cell's old block is restored in every
  ending — also when the station's world is already unloaded (through the repository) — and anything a player stashed
  in the crate is dropped there, never deleted. Because of this block, the server ends every open incident before it
  saves and stops (`EndIncidentsForShutdown`).

## World rule and admin command

- **World rule** `GameRules.Incidents` (`IncidentFrequency`: Off / Rare / Normal, default Normal in every preset and
  for old saves). Live-editable: the row "Incidents" in the in-game world rules (`SetWorldRulesIntent.Incidents`) and
  the launch option `--incidents off|rare|normal`. Switching it off stops new rolls; an incident already open runs to
  its end.
- **Admin command** `/incident` (role gate, like `/festival`): `/incident list` shows the open incidents and every
  key, `/incident start <key>` starts one at the admin's place (no schedule, no quiet check — the place must still
  fit and be free), `/incident stop` ends the one there.

## The Tumblis

The people of the crash landing (#4153; canon in [LORE_STRUCTURE.md](LORE_STRUCTURE.md)). On the wire a Tumbli is an
NPC with `Look = "tumbli"` (`IncidentWire.TumbliLook`), a `Size` of about 0.66–0.72, mint skin and two patchwork
colours. The client (`NpcView`, `TumbliLook` in Client.Core) builds the ordinary avatar without hair, paints one of
three faces (big round eyes, a smile, pale freckles — a 32 × 32 palette picture, transparent where the skin shows) and
gives it the big head of a child's proportions: a Tumbli stands about 1.5–1.65 blocks tall. An older client shows a
small plain NPC. A talk starts with one of three chirps (`tumbli_chirp_1…3`, [SOUND_DESIGN.md](SOUND_DESIGN.md) §44).

## The alien visitors: ML11 and Zorby

Two figures a school English class designed (#4406; canon in [LORE_STRUCTURE.md](LORE_STRUCTURE.md)): the class drew
aliens and picked two for the game. Each is **one single figure** that comes as a rare incident: weight 1, against 2–3
for the other planet incidents — about one roll in fifteen on a planet each, and a roll comes every 30–45 minutes
(world rule Normal).

**The look** (#4407). On the wire a visitor is an NPC with `Look = "ml11"` or `"zorby"` (`IncidentWire`), its size
(0.8 and 0.6) and its colours. The client builds the ordinary avatar and `PlayerAvatar.SetAlienVisitorLook` puts the
look on it from plain data in `AlienVisitorLook` (Client.Core): a painted 32 × 32 face, body paintings and extra boxes.
ML11 is green with three forehead spots, big slanted black eyes, a wide smile and two striped antennae with a ball; it
wears a grey spacesuit with purple bands, a chest panel, white three-finger gloves and dark boots. Zorby is bright
green all over, with a wide head that ends in a tip on each side, one short antenna, two huge round eyes and three
toes on each foot. Both get a child's big head. The figures are **built by hand from a description** of the worksheets:
the worksheets are in no file of the repository and went to no image generator. An older client shows a small plain
NPC.

**English only** (#4410). The two speak English to every player, whatever the game's language — that is what the
class wrote. The rule in code:

- A spoken line is resolved with the fixed locale `"en"` (`VisitorSpeech`), never with the player's.
- Its key carries the segment `.say.` (`incident.ml11_visit.say.*`, `incident.zorby_hide.say.*`) and holds the
  **same English text in all fourteen locale files**, so a translation pass (which fills only missing keys) leaves it
  alone. `IncidentPlanetVisitorsTests.TheSpokenLines_AreTheSameEnglishText_InEveryLocaleFile` guards it.
- What the player must understand comes from VEGA **in the player's language**: in a dialogue as a note after the
  English line (`VisitorSpeechWithNote`), elsewhere as an ordinary VEGA line. The answer buttons, the marker, the
  objective row and the role label under the name are localized as usual. The names stay `ML11`, `Zorby`, `Zorbon`.
- The server's generic lines in the player's language never come from them: a visitor is not greeted for in passing
  and not startled (`MayGreetInPassing`, `MayBeStartled` check `IncidentWire.IsAlienVisitorLook`), and the client
  plays no villager babble, reaction or idle murmur for it (`NpcView`, the `Mute` flag) — it has its own clips.

**Sound** (#4411). Eight clips, played by the server as `SoundFx`: `ml11_hello`, `ml11_thanks`, `ml11_bye`,
`zorby_hello`, `zorby_giggle`, `zorby_bye`, `visitor_pop`, `visitor_whoosh` ([SOUND_DESIGN.md](SOUND_DESIGN.md) §49).

**Effects** (`VisitorFx`, client). `visitor_pop`: sparkle motes, with a flash and a ground ring at full strength (a
weak one is the hint of the invisible round). `visitor_dash`: a glowing streak along the ground to the target.
`visitor_fly`: a small cube figure on an arc — or, when the target lies far above, a climb that shrinks away. None of
them shakes the camera or pushes anything.

## Key files

- Shared: `Definitions/IncidentDefinition.cs`, `Content/GameContent.Incidents.cs`, `Configuration/GameRules.cs`
  (`IncidentFrequency`), `Story/GameEventKeys.cs` (`incident:done`); data: `data/incidents.json`.
- Networking: `Messages/IncidentMessages.cs` (`IncidentState`, `IncidentEffects`, `IncidentWire`),
  `Messages/WorldRulesMessages.cs`, `Messages/VegaMessages.cs` (`ObjectiveSources.Incident`).
- GameServer: `GameServerIncidents.cs`, `GameServerIncidentGate.cs`, `GameServerIncidentHelpers.cs`,
  `GameServerIncidentWorld.cs`, `GameServerIncidentAdmin.cs`, `PlayerSessionIncidents.cs` and the four handler files
  (the visitors: `GameServerIncidentsPlanet.Visitors.cs`, `….Ml11.cs`, `….Zorby.cs`).
- Client.Core: `IncidentEffectsState.cs`, `TumbliLook.cs`, `AlienVisitorLook.cs`, `Minigames/StoryMinigameRules.cs`,
  `Minigames/Games/StartSequenceGame.cs` + `StartSequenceRun.cs`.
- Unity: `StoryMinigameUI.cs`, `GameBootstrap.SoundersItems.cs` (the effects), `SpaceView.Flight.cs` (no thrust),
  `ShootingStars.cs`, `NpcView.cs` (the Tumbli, the visitors), `PlayerAvatar.AlienVisitor.cs`, `VisitorFx.cs`,
  `CraftingTechShipUI.Character.cs` (the world-rule row), `ChatUi.cs`.
- Tests: `Incident*Tests` in `tests/BlocksBeyondTheStars.Tests` (fixture `IncidentTestWorld`), and
  `StartSequenceGameTests`, `StoryMinigameRulesTests`, `IncidentClientTests`, `TumbliLookTests`,
  `AlienVisitorLookTests` in the client suite.

## Adding an incident

1. A row in `data/incidents.json` (key, where, weight, lifetime, knowledge, reward, and the needs / gifts / goods the
   handler reads).
2. A handler in the group file of its place, registered in that file's `Register…Incidents`.
3. Its texts as `incident.<key>.*` in all fourteen locale tables. (A line one of the alien visitors **speaks** is a
   `.say.` key with the same English text in every table — see above.)
4. Tests on the `IncidentTestWorld` fixture: start it with `StartIncidentForTest(session, key)`.

## Known gaps / deferred

- An incident is not saved: closing the game ends it.
- The minigame's result is reported by the client and trusted, like an arcade run.
- An older client without VEGA buttons hears the plain line; an incident that needs an answer then runs out by itself.
- Aboard a station the marker shows on the compass; the world map does not draw void worlds, so the VEGA line and
  the traveller's hint name the place.
- A server crash in the middle of `lost_luggage` leaves an empty crate on that station (a clean stop does not).
- "Reachable on foot" for a chest, a probe or the pod means dry, untouched ground near the generated surface — no
  path search is run.
- The young animal is not exempt from taming, the rail brake or a boxed-in eviction; if it disappears that way the
  incident ends quietly.
- Open: a look at the pod, the probe, the bottle, the kite and the Tumblis in the running game (the maintainer's
  acceptance).
- Open: a look at ML11 and Zorby and their effects, and a listen to their eight clips, in the running game (the
  maintainer's acceptance). The spoken clips were checked by a local speech recogniser only.
- In the invisible round the marker shows where Zorby vanished, not where it hides; a player who walks away from the
  sparkles has only the lifetime as an end.
