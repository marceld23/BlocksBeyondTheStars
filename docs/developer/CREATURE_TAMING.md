# Creature taming & companions — how it works

Status: implemented (see [../../TODO.md](../../TODO.md) for live Done/Open status). Last updated 2026-11-07 (companion
selection, the story Soundi, duel taming and pack defence).

## Overview

A player can **tame wild creatures** with a handheld **Creature Translator**. A tamed creature becomes a
named **companion** that lives on the planet it was tamed on, follows the player while they are on that world,
is saved per player, and is listed in a dedicated Companions menu tab. Taming difficulty scales with species
temperament and a hidden per-individual personality, so it's trial-and-error rather than a fixed recipe. A
first tame of a species pays research knowledge. Companions are passive, invulnerable followers.

## How it works

**Why a translator (fiction → mechanic).** "You can't tame what you can't understand." The translator decodes
the creature's current signal (mood + need) into readable text and lets the player pick a response — making
the device central rather than a re-skinned capture ball.

**The bonding ritual** (`GameServerTaming.cs`):
1. **Decode** — equip the `creature_translator` gadget, aim at a wild creature, use it. The server replies
   with the creature's **mood** + a fuzzy **need hint** (hungry/wary/curious/territorial/hostile) and the
   **bait category** it craves.
2. **Respond** — offer the bait it wants / calm it / approach slowly / give space. Correct responses raise a
   hidden **trust** meter; wrong ones lower it — skittish bolt, territorial/aggressive provoke, passive forgive.
   Raw food is a **weak bait** (#2530): without the crafted bait, `creature_meat` stands in for `meat_bait` and
   berries / raw fruit (`GameServer.RawBaitsFor`, never the toxic twins) for `forage_bait` / `nectar_lure`, but a raw
   bite counts half — the first one leaves the creature hungry on the same step (`TameAttempt.HalfFed`,
   `creature.tame.msg.weakbait`), the second completes it. Crafted bait is always consumed first.
3. **Repeat** until trust ≥ threshold → tamed → name prompt (the client opens it on `TameResult`, #3034) → the companion spawns.

**Difficulty + randomization.** Required trust and patience scale with **temperament** (Passive → Skittish →
Territorial → Aggressive → PackHunter), exotic habitat (Cave/Lava/Air), glow and size. A per-individual seed
(the well-mixed `StableHashing` hash of the entity id plus a salt, like the cosmetic size) randomises preferred
bait *within* the category, shyness, patience and the need of each step, so two same-species animals tame
differently. #2687: the old h·31 string hash moved in lock-step with the `e{n}` spawn counter, so these rolls
cycled with period three over consecutive animals and the craved bait rotated with the spawn order.

**Companions are new player-state, not saved wild creatures.** Wild fauna is transient (regenerated per visit,
seeded per world) and a species' roster slot (`sp0`) differs per world. So a companion stores a full
`SpeciesSnapshot` (traits + appearance) and is self-contained — it renders and behaves without any world's
roster. Stored as `PlayerState.TamedCreatures : List<TamedCreature>` in the player JSON blob (no DB schema
change — like `LandedBodies`/`KnownSystems`).

**One copy, one mapping per hop (#3971).** A trait travels record → species → copy → wire, and each hop is one place:
`AuthoredSpeciesMapping.ToSpecies` (WorldGeneration) builds a species from a `data/creatures.json` record;
`CreatureSpecies.Clone()` (Shared) is the only copy — the companion snapshot, a sampled register species, a cross's plan
and a story companion's look all use it (a memberwise copy plus deep collections, with the lifts of a pre-wave snapshot:
derived fins, at least one head / wing pair / fin pair, a classic head ratio); `CreatureWireMapping` (GameServer) writes
the species half of `NetCreature`, `NetFaunaSpecies` and `NetCompanion`, while the per-animal half (position, health,
motion, owner, the giant's phase) stays in `ToNetCreatureCore` / `WithGiantWire`. `CreatureSpeciesMappingTests` fails
with the property's name when a new `AuthoredCreature` property is neither read nor listed in
`AuthoredSpeciesMapping.RecordOnly`, when `Clone` misses a property or shares a collection, and when a new
`CreatureSpecies` property neither reaches `NetCreature` nor is listed in `CreatureWireMapping.ServerOnly`.

**The animal's own seed (#3972).** A companion keeps the wild animal's `AnimalSeed` (`TamedCreature.AnimalSeed`, copied
at taming like `SizeScale`, saved in the player blob and by `Snapshots.CloneTamed`), so a species with coat variants keeps
its coat for good; a companion saved before the field existed (0) derives one from its companion id on spawn.

**A pet keeps its home look (#2868).** The client dresses an animal by a planet hide theme and a per-world random
motif, and the server tells it per creature which world that look belongs to (`NetCreature.LookPlanet` = a planet
type key, `NetCreature.LookSeed` = `FaunaLooks.WorldLookSeed(world seed, "system · body")`). A rolled roster species
carries neither, so a wild animal wears the world it is on. The companion snapshot (`GameServer.SnapshotSpecies`) copies
`CreatureSpecies.LookPlanet`/`LookSeed` and stamps the taming world's values when they are empty — and since the
snapshot is the player JSON blob, the look survives save and load. The bio register stamps a sampled species the same
way, so a clone keeps the look of the world it was sampled on and a cross wears one parent's (picked by the cross
seed); a register entry or tamed clone from before the stamp is given its origin body's look when its species is built
(`GameServerFaunaLooks.cs`).

**Residence & lifecycle.** A companion is **home-planet resident**: present only when the owner is on its home
body, otherwise stored. On arrival/world-load it re-spawns near the player (`ReconcileCompanions`) with a
`Follow` behaviour (`CreatureBehaviour.FollowStep` — approach owner if far, idle-wander when close, snap if
stuck, never path into ships/bases); it despawns when the player leaves. The snap is the leash (#855,
`CompanionLeashRange` 24): a pet farther behind is re-placed beside its owner — except a **penned** one (#3257,
`LeashCompanion` in `GameServerFences.cs`): while an energy fence or a closed gate cuts the straight way from the pet
toward its owner (sampled up to 64 blocks from the pet, loaded cells only, cached 1 s per companion) it stays and
potters about in its pen. An NPC tamer's pet keeps the plain leash. Companions are invulnerable + harmless,
excluded from the wild cap/prune, and capped at 6 per world. Invulnerable means against players too (#2281): every
companion — the own, another player's, a tamer NPC's pet — is refused in `AttackCombatEntity`
(`ProtectedFromPlayers`, reply `srv.attack.companion`), and the client's crosshair pick and melee/auto-aim cone skip
any creature with an `OwnerId`. The shock gloves' push and daze (#2278, `GameServerKnockback`) check the same rule
again, so a pet is never shoved even by a future caller that skips the attack's own refusal.

**Knowledge reward.** A **first** tame of a species pays research `KnowledgePoints` (difficulty-scaled),
gated once per species by a `TamedSpecies` set (mirroring how scanning only pays new subjects via `Scanned`);
re-taming a known species gives only a small trickle, so progression can't be farmed.

**Recognition.** `NetCreature` carries `OwnerId`/`CustomName` (implicit `Tamed`); the client renders a
friendly green-cyan tint + a floating nameplate so companions are unmistakable vs. wild fauna.

**Name tag (#3035).** The item `name_tag` (hand recipe: polymer + crystal) names one of the player's own companions for good:
the client (`PlayerController.NameTag`) picks the creature on the view ray, opens the name popup and sends
`SetCompanionNameIntent { CompanionId = the creature's id, UseNameTag = true }` (additive); the server maps the creature to the
companion, takes one tag (not again for a companion that wears one), screens the name, and sets `TamedCreature.NameTag`
(saved via `Snapshots.CloneTamed`) → `CombatEntity.NameTag` → `NetCreature.NameTag`. `CreatureView` draws such a name as a
hologram: flickering cyan over a flat `FxRing` projector ring. A wild animal is refused (`creature.nametag.wild`). Every
companion plate hides while a scene hides the HUD (#3034), and names lose control characters like base names.

**Naming collision note.** The ship-AI VEGA already owns "companion panel" in the HUD, so creatures use the
"Begleiter / Companions" wording for the tab to avoid confusion.

## Networking

New messages (all `Register()`'d in `NetCodec`): `TameRespondIntent`, `TameProgress` (mood/need/trust),
`TameResult`, `CompanionList`, `SetCompanionNameIntent`, `ReleaseCompanionIntent`, `RequestCompanionsIntent`;
plus `OwnerId`/`CustomName` added to `NetCreature`. #3344 added `SetCompanionFollowIntent` (tag 327, in `PausedMayHandle`)
and the additive `NetCompanion.Following`/`Roams`/`Kind`; #3361 the additive `TameResult.SuggestedName`.

## Design decisions (locked)

1. **Residence → home-planet resident** (no cross-world creature streaming).
2. **Taming mechanic → translator-led bonding ritual** (decode → respond → hidden trust), not feed-with-chance
   or stasis-capture.
3. **Menu placement → dedicated "Begleiter/Companions" tab** (parallel to Alliances).
4. **Companion role → passive, invulnerable followers** (charm/decoration, zero combat risk).

## Key files / classes

- Server: `GameServerTaming.cs` (decode/respond, trust, difficulty+personality, success → create/persist +
  knowledge, spawn/despawn, follow tick, rename, release, `CompanionList`); hooks in `GameServerCreatures.cs`
  (exclude from wild cap), `GameServerCreatureWire.cs` (broadcast `OwnerId`) and `GameServerGadgets.cs` (route the translator).
- Shared: `Shared/State/TamedCreature.cs` (+ `SpeciesSnapshot`), `CreatureBehaviour.FollowStep`,
  `PlayerState.TamedCreatures` + `PlayerState.TamedSpecies`.
- Persistence: `PlayerSnapshot.TamedCreatures` / `TamedCreatureDto` + `StateMapper` (player JSON blob).
- Data: `creature_translator` gadget + 3 bait consumables (`forage_bait`/`meat_bait`/`nectar_lure`) +
  recipes + a knowledge-gated blueprint + bilingual locales + OpenAI-generated icons.
- Client: HudUi taming prompt (mood/need/trust + four response buttons). While a ritual runs it is a
  **HUD-level menu owner** (`GameBootstrap.SetHudMenuOwner`, #2530): the cursor is free and the controller paused like
  under NpcDialogUi, [1]–[4] answer, Esc / pad B stop, UiNav drives it on a pad — but the HUD stays up and the Tab
  menu may open over it (`GameBootstrap.ScreenMenuOpen` excludes HUD-level owners); the panel hides only then. Because it freezes the player, an attempt never
  ends silently: the server's `SweepTameAttempts` (every creature tick) ends one whose animal died, despawned, was
  tamed by someone else or is beyond 12 blocks and sends a failed `TameResult` ("gone"); the client also lets go on its
  own when the animal leaves its creature list or is beyond 16 blocks; `CraftingTechShipUI` Companions tab
  (roster/rename/release + "new companion" badge); `CreatureView`/`CreatureBuilder` friendly tint + nameplate.
- Tests: `CreatureTamingTests.cs` (9) — ritual by temperament, seed variance, persistence round-trip,
  home-body binding, per-world cap, first-tame-knowledge gate. Full suite 598/598.

## Companion payoff (#1210, 2026-08-22)

`GameServerCompanionPayoff.cs` — three roles on top of follow + machine ward, no new persistence, one additive
wire field (`NetCreature.Alerting`):
- **Fetch:** `TickDropPackets` pours a packet into a player's pool when it lies within their own reach OR within
  `CompanionFetchRadius` (3× `DropPickupRadius`) of one of THEIR present companions while the owner is within
  `CompanionLeashRange` of that pet (owner-only; no teleporting loot across the world). First fetch → VEGA
  `vega.hint.companion_fetch` once.
- **Alert + distract:** 1 Hz `TickCompanionPayoff` (Guard after `TickDropPackets`): a hostile (planet machine,
  non-leaving bandit, aggressive awake fauna) with `HasLineOfSight` to a companion within 20 → `ServerMessage
  "@srv.companion.alert:{name}"` to the owner (per-owner cooldown 30 s) + `CombatEntity.AlertUntil` (client amber
  "!" nameplate for 4 s + the `creature_companion_growl` take through the species timbre). Robbers in Approach/Demanding within
  6 of the mark's companion stall 8 s (`StallUntil`, repeat 30 s) — `MoveBandit` returns early. Bond ≥ 70 +
  companion within `CompanionWardRange`: `BanditWardedByCompanion` keeps the player off the ambush roll and sends
  an approaching robber away.
- **Produce:** every 600 s a present companion spills its species' `DropItem` at its feet (fetch picks it up; a
  penned pet stockpiles).
  Since #2201 the gift also puts one **sample** of the companion's species into the owner's sample case
  (`BioOnCompanionGift`) — the way to a sample without harming anything; see [BIO_LAB.md](BIO_LAB.md).
- Tests: `CompanionPayoffTests`.

**Feed & bond (#1225, `GameServerCompanionBond.cs`):** `FeedCompanionIntent` (NetCodec 228) spends any of the
three bait items for +5 Bond (cap 100), 60 s per-companion cooldown (the bait is the cost; the cooldown only
stops a double-click). Decay 1 per real day since `LastFedUtc`, floor `TamedCreature.BondFloor` = 40, applied
on join and before a feed — keyed on `LastFedUtc`, which the decay advances by the same whole days, so a day is
never charged twice. Tiers: 50 fetch radius ×1.5 (`CompanionFetchRadiusFor`), 70 the bandit ward (#1210), 90 a
scouting hint every 5 min through `TryEmitHint` — which for a companion can only ever reveal the wreck (it has
no NPC relationship memory, so the chest/legend branches never fire; bounded on purpose). `NetCompanion.CanFeed`
drives the Companions-tab button. Tests: `CompanionBondTests`.

## The Sreekmakra (#1926, 2026-09)

Valuma's shapeshifter is tamed through the ordinary ritual while it wears a shape (`SreekmakraTameable`: not revealed, not
fleeing), with the needs of that shape; `CompleteTame` hands it to `BondSreekmakra`, which stores a companion of the TRUE form
(`au_sreekmakra`), clears the world's shapeshifter state, sets `WorldMetadata.SreekmakraBackAt` (three in-game days), opens the
Codex entry and advances `tame:sreekmakra`. Taming an ordinary animal of the species it currently wears calls
`SreekmakraFollowsATame`: the shapeshifter leaves the herd and appears beside the player as a second companion (skipped when the
player already owns one; VEGA explains when the six slots are full). A revealed or fleeing one refuses
(`creature.tame.msg.sreekmakra`), as does a second one (`creature.tame.msg.sreekmakra_have`).

## Feed-taming (#2082, 2026-09, generation 16)

A begging species of a generation-16 world loves one food (`CreatureSpecies.FavouriteFood`, drawn from the fruit its world
grows — see WORLD_GENERATION §30). No translator: when the winner of a squabble eats a piece of its favourite that a player
threw with the Feed action, the meal counts toward that player — per herd (`PlayerSession.FavouriteMeals`, keyed location +
species), because a squabble's winner is whoever gets there first. At `HerdRules.FeedsToTameFor` meals (2 by default; an
authored species may set `feedsToTame`) the animal that ate the last one is tamed through `CompleteTame` with its own
message (`creature.tame.msg.fed`) — the companion cap, the first-tame knowledge, the name and the Companions tab are the
ritual's. The tame is queued and resolved before the next creature loop (`ResolvePendingFeedTames`), because the meal is
eaten inside that loop. VEGA explains it once (`vega.hint.favourite_food`); the scan names the favourite and says it tames.
After a favourite squabble the herd comes back after 5 s instead of the 60-s cooldown. Toxic food never counts. Mini-Michi-Paul
(Paul and Ben's biped) loves bananas: two bananas tame one. Tests: `BipedServerTests`.

**Shy beggars (#3973).** `HerdRules.BegsForFood` accepts a skittish species as well as a passive one (the flag is still
required, and the generator sets it on passive species only — a skittish beggar is always an authored record): it comes for
the food a player holds, circles and eats like a herd animal, and flees again once the food is stowed. The animals of Earth
use it: a dog loves raw meat (`creature_meat`), a cat milk, a monkey bananas — two meals from one player tame one. The dog
also `defendsItself` (`CreatureSpecies.DefendsItself`): it flees like a skittish animal, but a hit provokes it like a
territorial one (`CreatureBehaviour.RetaliatesWhenAttacked(species)` / `EffectiveTemperament(species, provoked)`), and it
bites in chunks while provoked. The scan, the taming panel and the companion list name a fixed species in the player's
language (`GameServerCreatureNames.cs`); a tamed animal keeps its coat through its `AnimalSeed`.

## The Feed key with a lamp: Soundelings carry lights (#3366, 2026-11-07)

Not a tame: a Soundeling (Soaniri's light-loving fluff ball) is never anybody's pet, but the Feed action reaches it. With a lamp
block item in the slot (`SoundelingRules.IsLightItem`: a "light" block that really lights — torch, lantern, every lamp) and an
awake Soundeling within `SoundelingRules.GiveRange` (6), `HandleThrowFood` hands the lamp over before any food rule
(`TryGiveLightToSoundeling`, `GameServerSoundelings.cs`): by day only, to one that carries nothing, and only when a dark free
cell lies within 12 blocks — otherwise the lamp stays with the player and the server says why (`srv.soundeling.sleeping`,
`srv.soundeling.busy`, `srv.soundeling.no_dark`). The client's Feed probe and HUD prompt (`ui.hud.give_light`) follow the same
rule (`PlayerController.FeedGivesLight`). What the Soundeling then does (it coos, thinks it over, carries the lamp to the dark
spot and places it as the giver's block — never in somebody else's base; curled up at night; hiding in the dark by day) is in
[CREATURE_RIG.md](CREATURE_RIG.md) § "The bodies of Soaniri". Tests: `SoundelingServerTests`.

## The bodyguard guardian, the friendly robot (#3295, 2026-11-06)

Players read *Bodyguard Guardian* / *Leibgarde-Wächter* since #4854 (before: *Hunter Robot*). The keys, the item id
`hunter_robot` and the species id kept their old names, and so did a robot a player had named.

The first companion that is not an animal. The finale's reward crate (#3294, `GameServerGuardianReward.cs`) holds a
`robot_core`; the workshop recipe `hunter_robot` (core + 8 titanium ore) makes the `hunter_robot` gadget item. Using it
(`HandleUseGadget` → `DeployRobot`, `GameServerRobotCompanion.cs`) adds a `TamedCreature` with `Kind = "robot"`,
`Roams = true`, `Bond = 100` and the fixed `RobotSpecies()` snapshot (species id `robot_hunter`,
`CreatureBodyPlan.Robot` — appended last, never rolled), then spawns it like any companion. Refused in space, on a void
world, aboard / in a ship interior and while the player already has a robot (the item is kept).

- **Roaming:** `CompanionLivesOn(tc, body)` replaces the old `HomeBodyId == body` test in `ReconcileCompanions` and
  `SpawnCompanionsForSession` — a roaming companion appears on every non-void world its owner is on; a knocked-out one
  nowhere. The robot never waits behind the six-pet cap.
- **Not an animal:** `ApplyBondDecay` skips it, `HandleFeedCompanion` refuses (`srv.robot.no_food`), `ScanSubject`
  answers `ui.scan.robot`, the bio sampler's `NearestLivingCreature` passes it by. "Release" is `PowerDownRobot`: the
  item comes back (refused with a full backpack).
- **Guarding** (`TickRobotCompanions`, per world at 2 Hz): the base sentry's target rules (`NearestSentryTarget` — hostile
  machines and creatures, bandits only once they fight; never players, NPCs, traders or companions) from its chest, the
  sentry's damage per shot, the sentry's cyan `SentryShot` tracer, kills through `KillBySentry` with the owner credited.
  Nothing on a world where planet enemies are off.
- **Knock-out:** only the fight the robot started hurts it — while it has shot within 3 s and its target is alive and
  within 8 blocks, it loses the target's `DamagePerSecond` inside its own pass (the enemy AI is unchanged; nothing else
  ever hurts a companion). Ten seconds without a fight heal it. At 0: `CreatureDefeated` (the client breaks it apart),
  the record is marked `KnockedOut`, and an owner-locked crate with the recipe's inputs (read from the recipe, so a data
  change follows) goes down where it fell — or, with no free spot there, through the reward crate's delivery pass in
  front of the owner with its one-minute backpack fallback. The record is removed in the same transaction that writes
  the crate.
- **Wire:** nothing new — `NetCreature.BodyPlan == "Robot"`; the client's `CreatureBuilder.Robot.cs` draws the hunter's
  armour on the biped rig with light-blue (#7FE8FF) lights, and `CreatureVoice` gives the plan its own three beeps
  (`creature_call_robot_*`). The Creatures tab shows "follows you everywhere" and *Switch off* for it.

Tests: `RobotCompanionTests`, `GuardianRewardTests`, `OwnerLockedCrateTests`.

⚠ Fixed with #3314: the persistence clone (`CloneTamed`, `Snapshots.cs`) did not copy `Kind`, `Roams` and `KnockedOut`, so
after a save and reload the robot was an ordinary home-world pet. `TamedCreatureSnapshotTests` round-trips a robot and
guards every public property of `TamedCreature` against the clone.

### The talking robot (#3394–#3396, 2026-11-07)

E at the own robot (`InteractKind.AimedCompanion`, picked right after a person in the aimed tier; `CompanionAim` in
Client.Core) sends `TalkToCompanionIntent` (id 332). `GameServerRobotChatter.cs` answers only for the sender's own robot —
switched on, on the sender's world, within `InteractionReach.CompanionTalk` + 1 block, not in space — with a 4 s cooldown.
The line is an ordinary `ShipAiLine` with `Speaker = "robot"` and the additive `SpeakerName` (its current name); VEGA's panel
names the speaker through `VegaSpeakerLabel` (Client.Core: the robot's name in #7FE8FF, "VEGA" in cyan otherwise).

- **Pools** — `RobotChatter` (Shared): `robot.talk.1..18` and the exchanges `robot.vega.<n>.q` (VEGA asks, no speaker) /
  `.a` (the robot answers). Lines 15–17 (#4524, an idea by Justus) tell that the robot's core once did the job of a
  bodyguard beside an SPS pioneer: the core remembers it, not the robot — its own first memory stays the player's face
  (line 10) — and "the old network's way of saying sorry" is the robot's own guess. Each pool plays a per-player shuffle
  without repeats until all were heard (a round never opens with the line the last one closed on); about one talk in three is an exchange (`RobotChatter.IsExchange`, seeded by the
  player id and the talk count). The progress is two persisted counters in `PlayerState.AchievementCounters`
  (`robot_talk_lines`, `robot_talk_exchanges`) — the Journey grid lists only its fixed counters, so they stay invisible.
- **Its own story first** (#4854) — `RobotStoryLines` (Shared) picks the own lines for both ways to hear them, by itself
  and "Tell me something!". Lines 15, 17 and 18 come first, in this order and once per player, before any exchange or
  recalled answer; a player who had heard other lines before hears them too. Then the shuffle goes on, and the round
  leaves out what was already told. Line 18 says whose guardian it was: that of the person whose imprint the player was
  grown from. It is left out everywhere until the player knows what they are (`KnowsOwnImprint`: VEGA's beat 9 heard and
  its scene shown, or the world's story won, or Creative), and is the next line as soon as they do. The memory is four
  more counters: `robot_talk_opening`, `robot_talk_round`, `robot_dialog_round` (one bit per line) and `robot_talk_last`.
- **Kinds** — a talk is Kind 2 (never muted); the ambient line (`TickRobotChatterFor`, in `TickShipAi`'s 1 Hz pass) is Kind 1,
  muted with VEGA's hints: first 5–10 min after a join, then every 10–20 min, only while the robot follows its owner on foot
  within 16 blocks and neither had a fight for 30 s. The client keeps the chatter out of the Journal badge, VEGA's tips log
  and the story flashback (`VegaSpeakerLabel.IsCompanionChatter`).

Tests: `RobotChatterTests`, `RobotChatterLocaleTests`, `RobotStoryLinesTests`, client `RobotTalkClientTests`.

### The robot conversation (#3405–#3408, 2026-11-08)

Justus, a day later: "…and that you can communicate with it! That does not work!" — the talk above only went one way, and
five of the robot's fourteen lines were questions the player could not answer. A client announcing `robottalk1`
(`ClientFeatures.RobotTalk1`, `NetworkClient.TalksWithRobot`, set by the Unity client) now gets a **conversation** for E at
the own robot instead of the single line (an older client keeps the single line). `GameServerRobotDialogs.cs`:

- **Wire** — nothing new: the NPC dialogue panel's `NpcDialogState` with the reserved `NpcId = NpcDialogState.RobotNpcId`
  (−7; no NPC has a negative id), and `NpcDialogChoiceIntent` comes back with it — `HandleNpcDialogChoice` routes it to
  `HandleRobotDialogChoice`. `NpcDialogUi` shows up to four replies (was three), names the robot in its light blue
  (`RobotTalkPanel`, Client.Core) and shows no speech bubble over a person for it.
- **Hub** — a greeting (`robotdialog.hello.1..4`, `{0}` = the player's name) and four replies: *How are you?*, *Tell me
  something!*, *Ask me something!* and *Follow me!* / *Wait here!*. Each answer is the conversation's closing line (Leave /
  E closes the panel); E again opens the next one (0.5 s cooldown).
- **How are you?** — `RobotDialogs.MoodCandidates(RobotMoodFacts)`: a fight within 30 s or the owner below 35 health is the
  only answer; otherwise every fitting mood (weapon — names it —, jetpack, night, violent weather, the world: cold / hot /
  toxic / gas giant / airless asteroid, the owner's pets within 12 blocks) plus the happy default, rotated by the persisted
  counter `robot_dialog_moods`.
- **Tell me something!** — the robot's own story lines of `RobotChatter` without its five questions
  (`RobotDialogs.TellLines`), in the order of `RobotStoryLines` (above); every third time (`robot_dialog_tells`) a
  remembered answer instead.
- **Ask me something!** — six questions (`robotdialog.ask.<q>.q`), each with three answers (`.a1..a3`), a reaction per answer
  (`.r1..r3`) and a recall line (`.m1..m3`). The next unanswered question in a per-player shuffled order is asked; the
  answer is stored as the milestone `robot:ans:<q>:<a>` (persisted); a question left unanswered (panel closed) comes again.
  Once all six were answered the robot recalls one of them (`robotdialog.ask.done` + the recall line, `robot_dialog_recalls`).
- **Follow me! / Wait here!** — `CombatEntity.WaitHere` (RAM only): `MoveCompanion` leaves a waiting robot where it stands
  (no leash catch-up) until *Follow me!*; a new arrival (another world, a rejoin) has it follow again. This is not the
  Companions tab's follow choice (for a roamer that means "along" vs "waits on board").
- **While talking** — the robot holds still (`CombatEntity.TalkHoldUntil`, renewed by the 1 Hz pass in
  `TickRobotChatterFor`), says nothing by itself, and the talk ends (the panel closes, `dialogclose1`) when the player walks
  more than talk reach + 3 blocks away, changes world, dies, goes to space, the robot fights (within 2 s) or is knocked
  out, or the player talks to a person.

Tests: `RobotDialogTests` (server), client `RobotTalkPanelTests`.

### Robot gear: a weapon and a jetpack (#3398/#3399, 2026-11-07)

Justus asked for "a jetpack or weapons that it uses — just NO armour". Holding a weapon (tool kind `weapon`) or the
`jetpack` item and aiming at the own robot turns E into `InteractKind.GiveCompanion` ("Give … to Robo",
`RobotGearView.GiftPiece`); it sends `GiveCompanionGearIntent { CompanionId, Slot }` (id 333). `GameServerRobotGear.cs`
moves one of the item from that hotbar slot onto `TamedCreature.GearWeapon` / `GearJetpack` (item keys, persisted through
`CloneTamed`); a piece the robot had comes back into the backpack. "Take back" in the Companions tab sends
`TakeCompanionGearIntent { CompanionId, Piece }` (id 334, served while the Tab menu holds a singleplayer world), refused with
`@inventory_full`. The power-down (`PackAwayAuthoredCompanion`) returns the gear with the robot item (all of it fits or
nothing moves), and `RobotPartItems(tc)` puts it into the knock-out crate. The shared rules are `RobotGear` (Shared): no
armour piece exists.

- **Weapon** — `RobotFires`: damage `max(sentry shot, 0.6 × weapon damage)`, reach = weapon range clamped 4–20
  (`NearestSentryTarget(muzzle, range)`; a melee weapon hits only what stands close — the robot does not chase), and the
  tracer's colour from the weapon's `fx.color` (`SentryShot.ColorRgb`, additive, 0 = the sentry cyan). The client draws the
  weapon's held model in the robot's right tool hand (`CreatureView.RobotGear.cs`, `HeldItem.Build`; fight gloves on both
  hands) from `NetCreature.GearWeapon`.
- **Jetpack** — `RobotJetpackStep`, called from `MoveCompanion` after the leash: when the owner is more than 2.5 blocks above
  it, the robot flies at 6 blocks/s to a free spot beside them (`RobotFlyTarget`: two rings of eight bearings, a spot with
  footing first while the owner stands, one block higher at a roof's edge), climbing first and then going straight or level —
  every step swept through `CreaturePathBlocked` and `EntityBlockedByShip`. It lands (gravity takes the last bit) when its
  owner stands again and it is on the spot (or within a block of it with footing of its own), or when it is boxed in. After
  such a landing it holds still beside its owner (`RobotPerched`) until they walk more than five blocks away — the
  companion's idle wander walked it straight off the ledge it had flown up to. For an owner in **grav boots** (#4918) who stands
  nowhere up there it waits a second (`OwnerOnlyJumps`, `RobotBootsPatience`), so it does not take off with every hop; for
  everybody else it starts at once. No fuel. `NetCreature.GearFlags` tells
  the client it wears a jetpack (a small pack behind the reactor) and when it flies (the thrust flame, legs tucked).

Tests: `RobotGearTests`, client `RobotGearClientTests`.

## Authored companions: the robot and Rudolpho (#3322, 2026-11-07)

`GameServerAuthoredCompanions.cs` holds the one path both authored companions share (`DeployAuthoredCompanion`,
`PackAwayAuthoredCompanion`, `IsAuthoredCompanion`): an item deploys a `TamedCreature` with a fixed, code-built species,
`Roams = true` and a fixed bond — one per player and kind, outside the six-pet cap, no bond decay, no food, no scan sample,
no bio sample; packing away gives the item back (refused with a full backpack). Only the robot fights — its guard tick is
keyed on the robot's species. `GameContent.IsCompanionOnlyBodyPlan` (Robot, Reindeer) rejects those plans for authored
wild creatures, and the roster generator never rolls them.

**Rudolpho** is door 24 of the Advent calendar ([FESTIVALS.md](FESTIVALS.md)): the `star_bell` gadget calls him
(`Kind = "reindeer"`, species id `reindeer_rudolpho`, `CreatureBodyPlan.Reindeer` appended after the robot because the
enum is saved as a number). The species is a warm brown coat with a pale belly, two pairs of eyes, glowing antler tips;
he is passive and never attacks. The client's `CreatureBuilder.Reindeer.cs` draws the deer body, the branching antlers and
the **red lantern nose** — an unlit red cube with a small warm-red point light that lights caves and nights around him.
"Send home" in the Creatures tab turns him back into the bell (`srv.reindeer.sent_home`).

Tests: `ReindeerCompanionTests` (one per player, persistence incl. `Kind`/`Roams`, roaming, send home, no food or bond
loss, never attacks, never rolled).

## Companion selection: who follows (#3344, 2026-11-07)

Several pets may follow; the player picks which (`GameServerCompanionSelection.cs`). Every record carries
`TamedCreature.Following` (default **true**, so a save from before behaves exactly as before) and a home spot
(`HasHomeSpot` + `HomeX/Y/Z` — set where the animal was tamed; a record from before gets the spot it stands on the first time
it stays home).

- **Planet pet, following:** as before. **Not following → stays home:** while the owner is on its world it is spawned at its
  home spot (`CompanionSpawnAnchor`), potters about within `CompanionHomeWanderRange` (8) blocks (`MoveHomeCompanion`, the
  ordinary `FollowStep` with home as the "owner") and is **leashed to home** (`CompanionHomeLeashRange` 16) instead of to its
  owner. It holds still while the owner is more than 96 blocks from home (no terrain reads far from every player). "Set home
  here" moves the home to the spot the owner stands on — only on the pet's own world, on foot (`srv.companion.home_away`
  otherwise; a travelling companion has none, `srv.companion.home_travels`).
- **Travelling companion (robot, Rudolpho, the Soundi), not following → on board:** `CompanionLivesOn` is false, so it is not
  spawned anywhere; one click in the tab brings it back beside its owner.
- **Payoffs:** fetch, the growl and the robber stall, the bandit ward, the machine ward (`WardedByCompanion`), scouting and
  the robot's guarding (it is not spawned) come only from followers (`CompanionFollowsOwner(entity)` = companion and not
  `StaysHome`); the at-home effects — the produce drop with its bio sample — keep working.
- **Caps unchanged:** six planet pets per world (a pet at home is one of them); a roaming companion (`CombatEntity.CompanionRoams`)
  takes no slot (`IsAuthoredEntity` covers every roaming entity now).
- **Live entity:** `StampCompanionSelection` puts `StaysHome`, `HomeSpot`, `CompanionRoams` and `CompanionKind` on the
  `CombatEntity` at spawn and again on every change.
- **Wire:** `SetCompanionFollowIntent { CompanionId, Following, All, SetHomeHere }` (tag 327). It is in `PausedMayHandle`:
  the Tab menu may hold a singleplayer world, and the intent only changes the sender's own companions. `NetCompanion` gains
  `Following`, `Roams` and `Kind` — the client stops inferring "travels" from the robot body plan (it still falls back to
  the plan for an older server). The answer is a refreshed `CompanionList` and a line (`srv.companion.follows`,
  `stays_home`, `on_board`, `all_follow`, `all_stay`, `home_set`).
- **Client:** the Companions tab (`CraftingTechShipUI.Companions.cs`) shows per row "Follows me / Stays home / On board", the
  toggle (Take along / Leave at home / Wait on board) and "Set home here", plus "Take all / Leave all" above the list. The
  row decisions are Unity-free in `Client.Core/Creatures/CompanionSelection.cs`. "On this world" lists the companions here
  and those waiting on board.
- **Persistence:** `Snapshots.CloneTamed` copies the new fields; `TamedCreatureSnapshotTests` sets every public settable
  property to a value that is NOT its default (a `true` default like `Following` included) and requires it back after the
  snapshot round trip and the JSON save — a field without its `CloneTamed` line fails there.

Tests: `CompanionSelectionTests` (home spawn, pottering and the home leash, the toggle and its first home spot, on board not
spawned, take all / leave all, payoffs only from followers, set home here, the cap, dispatch while paused, a restart),
`TamedCreatureSnapshotTests`, Client.Core `CompanionSelectionTests`.

## Story companions: the Soundi (#3361, 2026-11-07)

`GameServerStoryCompanions.cs`. A story grants a companion with
`GameServer.GrantStoryCompanion(PlayerSession session, string kind, string speciesId, string suggestedName)` — the Sounders
pack calls it after the sing duel with `("soundi", "soundi", "Muffin")`. It creates a `TamedCreature` with that `Kind`,
`Roams = true`, `Bond = 100`, named `suggestedName`, beside the player when they stand on a world, saves the player and sends
`TameResult { Success, CompanionId, CompanionName, SuggestedName, MessageKey = "creature.tame.msg.story" }` — the client's
name prompt opens with the suggestion filled in and the hint `ui.companion.name_prompt_suggested` ("how about Muffin?").
It returns the record, or null for a second companion of the same kind (one per player and kind) or the robot's/Rudolpho's
kind (those come from their items).

- **A story companion** is a record whose `Kind` is not an authored companion's (`IsStoryCompanion`). It travels like
  Rudolpho, stays outside the six-pet cap, keeps a fixed bond that never fades (`HasFixedBond`), is never released —
  "release" puts it on board (#3344) — and is nothing to bio-sample.
- **Species:** the authored record of `data/creatures.json` by key: this world's own animal when it lives here
  (`au_soundi` on Soaniri, snapshotted with this world's look), else the record built off-world through the roster generator
  on a stand-in of the type that hosts it (`AuthoredSpeciesOffWorld`), else a code-built stand-in (`StandInStorySpecies`:
  light blue fur, mint belly, no eyes, a bushy tail). The species id stays `au_<key>`, so the client draws the authored look.
- **Songs:** `TickStoryCompanions` (a world tick step) lets a Soundi sing now and then — a `SoundFx` `soundi_call_01` …
  `soundi_call_14` at its position, the first 20–40 s after it appears, then every 45–105 s (picked per companion and song).

Tests: `StoryCompanionTests` (the grant and the name prompt, one per player, roaming beside six pets, release → on board,
the song, a restart with kind, roaming and the full bond).

## Duel taming and pack defence: the wild Soundis (#3365, 2026-11-07)

`GameServerSoundiDuel.cs`; species flags `CreatureSpecies.DuelTame` and `PackDefender` (authored: `duelTame`,
`packDefender` in `data/creatures.json`); the rules and numbers in `CreatureBehaviour` (`TamesByDuel`, `DefendsKin`,
`DuelSurrenderShare` 0.2, `DuelWalkAwayRange` 24, `PackDefenceRange` 14, `PackDefenceSeconds` 20, the fight bite 2–5/s).

- **Duel taming:** the creature translator on a `DuelTame` animal starts a **duel** instead of the ritual
  (`StartCreatureDuel`): the animal is whole again, awake and provoked, and locked on the duelling player
  (`CombatEntity.FightTargetId`) — it hunts that player only (`ApplyFightLock`, called in `MoveCreatures` once the hunt range
  is known, forces an aggressor whatever the temperament and never tires of the chase) and bites that player only
  (`MayFight` in the bite loop). Its health never drops below the surrender line: the hit that reaches it ends the duel —
  the animal **gives up** (it never dies) and `CompleteTame` makes it a pet (#4025: a travelling one when its species has
  `travels` and it fits — see below; else a planet pet with `creature.tame.msg.duel`; the cap, the
  first-tame knowledge and the name prompt as ever). Another player's hit is no part of the duel (clamped, `srv.creature_duel.busy`);
  sentries and the bodyguard guardian never shoot an animal in a duel or a defending pack (`SentryMayShootCreature`). The duel ends when the player
  walks 24 blocks away or leaves the world (`walked_away`) or dies (`lost`, also from `RespawnPlayer`): the animal calms down,
  whole again, and can be challenged any time. Starting a duel calms the pack members that defended against the player.
- **Pack defence:** a hit on a `PackDefender` outside a duel turns it and every animal of its species within 14 blocks on
  that attacker for 20 s (gentle bite, provoked, awake), then `TickCreatureFights` calms them (`CalmFighter`: the own bite
  back, no target). The attacker hears `srv.creature_duel.pack` (at most every 10 s). A `DuelTame` animal never dies at a
  player's hand, outside a duel either — it stays at the surrender line. The hook is `OnCreatureDuelHit` in
  `AttackCombatEntity`, after the damage and before the ordinary startle/provoke path.

Tests: `CreatureDuelTests` (the translator starts a duel, one-on-one incl. the bite in a running world, surrender → planet pet
through the hook and through the real swing, walking away, dying, pack defence and calming, never dies outside a duel, a duel
calms the defending pack).

## Travelling pets: the duel-won Soundi comes along (#4025, 2026-11-25)

`GameServerTravellingPets.cs`; the species flag `CreatureSpecies.Travels` (authored `travels` in `data/creatures.json`, set on
the Soundi) and the record flag `TamedCreature.Travels` (persisted by `CloneTamed`). A school club report: a Soundi won on
Soaniri stayed behind when its tamer flew home.

- **What a travelling pet is:** a tamed animal (empty `Kind`, `Roams` false) with `Travels` set. While it **follows**,
  `CompanionLivesOn` lets it appear on every world but a void one (`TravelsAlongNow`) — never in space, on a station or inside
  the ship, like the story Soundi — and it steps out beside its owner after a landing (`SpawnCompanionsForSession`, the
  ordinary ground search of `CompanionSpotNear`). When it does **not follow** it is a planet pet again: it stays home at its
  home spot on `HomeBodyId` (`CompanionStaysHome`); `ApplyFollowChoice` takes it off a foreign world at once. It eats, its bond
  grows and fades, it can be bio-sampled and released like any pet (`CompanionRoams` stays false on its entity).
- **The cap:** a travelling pet takes a **pet slot on every world**. `PetSlotsUsedOn(player, body)` = the planet pets living
  on `body` + all travelling pets; every tame (`CompleteTame`, the Sreekmakra's follow) is refused at six. A travelling tame
  must also keep the fullest world within six (`MostPetSlotsUsed`, `TryMakeTraveller`); if not, the duel is still won and it
  stays a planet pet of this world (`srv.companion.travel_full`). The robot, Rudolpho and the story Soundi still take no slot.
- **Migration:** `PromoteTravellingPets` runs in `LoadJoiningPlayer` (both joins) and after a release: every planet pet of a
  travelling species (snapshot flag, or the authored record behind an `au_` id for records tamed before the flag) becomes a
  travelling pet, oldest `TamedAtUtc` first, while it fits; the rest stay home, nothing is lost, and a release that frees a
  slot brings the next one along (`srv.companion.travels_now`).
- **Lines and wire:** the tame line is `creature.tame.msg.duel_travels` (a duel) or `creature.tame.msg.travels` (any other
  tame); `NetCompanion.TravellingPet` (additive) lets the Companions tab write "travels with you · Home world: …" and "Comes
  along when you land" (`CompanionSelection.WhereKey` / `PresenceKey` in Client.Core).

Tests: `TravellingPetTests` (the data flag, tame → travels, a flight to another world with a planet pet left behind and the
stay-home choice, migration through a real save and reload, the slot on every world, the overflow that stays home and the
release that brings it along, oldest-first migration, the story Soundi untouched); `CompanionSelectionTests` (client rows).

## Known remaining gaps / deferred (P4)

- Needs a Unity client build.
- Riding (B4), companion mortality, a slow "study" knowledge trickle while accompanied, dye / accessories. (Feed/bond —
  B3 — shipped with #1225; a portable companion that travels with you — the bodyguard guardian — with #3295.)
