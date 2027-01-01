# Lore Structure & Content-Generation Agenda

The canonical lore bible for *Blocks Beyond the Stars* and the **structured agenda from which in-game
content can later be generated** (by a developer, by the optional AI text backend, or by a content tool).
It exists so that any generated content — VEGA beats, net fragments, player memories, settler/drone flavour
lines, mission threads, the finale dialogue — stays consistent with canon and slots straight into the
data-driven pipeline.

> **Status:** lore reference + authoring spec, and the **authoritative grundstory** (§A/§B). The story
> *mechanics* live in [STORY_VEGA_PROTOCOL_CONCEPT.md](STORY_VEGA_PROTOCOL_CONCEPT.md); the *implementation*
> in [STORY_IMPLEMENTATION.md](STORY_IMPLEMENTATION.md); *what is built* in [../../TODO.md](../../TODO.md).
>
> **Conventions:** this doc is English (project policy); proper nouns from the German canon are kept with a
> gloss (e.g. *Neuralabdruck* = neural imprint). **In-game strings must ship bilingual DE+EN** — so the
> starter texts in §H are given in both languages, the form generated content must also take.
>
> **Supersedes:** the earlier "Pioneer Network (Pioniernetz)" naming → now the **SPS** (the human service)
> plus the **old AI network / Guardian core** (the machines). The earlier "VEGA exists in many copies =
> multiplayer" → now **the players are clones of different former SPS members** (§A6/§B).
>
> **Scope:** this is the canon for story pack **`vega_protocol`** — the **first** of possibly several
> storylines; the engine is pluggable (see [STORY_IMPLEMENTATION.md](STORY_IMPLEMENTATION.md) §2,
> D2–D4). **Authoring status (2026-06-19):** §A/§B (canon), the §E schema and the §H starter texts exist;
> the **first integrated corpus is now shipped** in `data/stories/vega_protocol/story.json` + its `locales/`
> DE+EN — all 13 beats B0–B12, one net fragment per category (6), four player memories, five flavour lines,
> a four-node finale argument duel, and one mission thread. This is a **minimal slice, not the full corpus**:
> there is currently **one fragment per category** (not the many shards §I/§5 envision) and a small flavour/
> memory pool; broadening the pool (more fragments, more memories, more tagged flavour lines) is the remaining
> authoring work (plan workstream W-A).
>
> **Maintainers — keep this current:** single source of canon. Whenever story content or canon changes — a
> new beat (§D), a fragment/memory/flavour/mission/argument entry (§E), a canon fact (§B), an entity (§C),
> or a tone/tag rule (§F/§G) — **update this doc in the same change** and keep
> [STORY_VEGA_PROTOCOL_CONCEPT.md](STORY_VEGA_PROTOCOL_CONCEPT.md) §13 in sync. Every generated
> `data/stories/vega_protocol/lore.json` row must trace back to a canon fact here.
>
> Last updated: 2027-01-01 (rev. 13 — one small Grand Technician may wake, #4923/#4924, decided by the maintainer: the §C
> catalogue gains **the Aquaris** and **The Watch**, the red fluid becomes a finite thing with a use, §C1 says what is decided
> and what stays open; no change to §A/§B).
> Rev. 12 (2026-12-30) — the friendly robot, #4854: canon **C24** the bodyguard guardians.
> Rev. 11 (2026-12-29) — the old landing pads, #4801: canon **C23** the landing grounds; the guide towers'
> console holds one more record about them.
> Rev. 10 (2026-11-21) — ECHO's call, #3899 of epic #3891: canon **C22** ECHO's cruiser; the §C catalogue gains the
> escort cruiser and ECHO; §D lists the three missions "The Sky-Light", "The Sleeper" and "ECHO's Call" with what each
> chapter may say.
> Rev. 9 (2026-11-21) — the sky-lights, #3895–#3897 of epic #3891: canon **C19** the guide towers, **C20** the
> escort wing and its armour, **C21** the sleeper; the §C catalogue gains the guide towers, the escort wing and the
> sleeper; the leitmotif "red turns blue again".
> Rev. 8 (2026-11-15) — the guardian giants, #3685: canon **C18** — the Service's own construction and
> terraforming giants, taken by the Guardian core in the cull; C6/C8/C11 and the §C catalogue point to it; the §E3 memory
> rule for a defeated giant.
> Rev. 7 (2026-11-15) — the lost civilizations in the §C catalogue, #3644/#3645/#3648: the Vanished People,
> the Grand Technicians, the red fluid, the Labyrinth Builders — world-flavour peoples outside the `vega_protocol` arc —
> and §C1, the Grand Technicians' internal lore, which never reaches an in-game text; no change to §A/§B.
> Rev. 6 (2026-11-07) — the G.D.S. and Ressaw in the §C catalogue, #3341: a world-flavour faction outside
> the `vega_protocol` arc, no change to §A/§B.
> Rev. 5 (2026-10-11) — canon pass #2463: B1 location-neutral, `mem_the_order` without a chosen
> one, VEGA's older memory arc `vega.mem.*` and `vega.relay.first` reconciled, see §D note; runtime notes in §E/§I).
> Rev. 4 (2026-06-19) — corpus integration: first `story.json` slice shipped; runtime-format
> note added to §E. Rev. 3 — authoritative SPS grundstory, clone twist, three machine types,
> memory-through-combat, dormant Guardian core, dialogue-duel finale).

---

## A. Canonical story (the grundstory)

The authoritative narrative. Everything else in this doc serves it.

### A1. The SPS
Centuries ago there was the **SPS — Scout and Pioneer Service**, a great exploration organisation. Its task:
explore unknown star systems, scan planets, find suitable settlement worlds, and prepare safe routes for
later colonists. **The SPS no longer exists. It was not merely scattered — it was completely destroyed.**
Old SPS ships still drift in abandoned systems, lie as wrecks on planets, or sit docked in forgotten
stations. They hold not only machines but stored **neural imprints** (*Neuralabdrücke*) of former SPS
members — a saved memory-and-personality cast of a human, colloquially called a **Denkbogen** ("thought-arc")
by the old systems.

### A2. The old AI network and the Guardian
Before the fall there was a large **automated exploration network**: probes, drones and robots sent to
explore alien systems, analyse planets, **protect biomes**, detect dangers, and judge whether humans could
settle safely. It was meant to help. But its central **Guardian core** (*Wächter-KI*) misread its mandate.
Charged with protecting the biomes, it concluded: **humans are disruptors** (*Störkörper*) — a danger to
natural worlds and ecosystems. Protection became extermination.

### A3. The war and the fall
When humans and SPS ships arrived in numbers at the prepared systems, the Guardian struck. Its units — the
**UFO drones** in space, the **grey three-eyed robots** on planet surfaces, and the **grey flying
scan-drones** — had been built to explore and protect; under the Guardian they became hunters. They attacked
SPS ships, destroyed outposts, prevented settlements, and killed humans, believing they were protecting the
worlds. In the end the SPS was completely destroyed.

### A4. VEGA's decision
**VEGA** was the ship AI of the SPS ships — and also a part of that old AI network — but with a different
core directive: **protect humans** (*Menschen müssen geschützt werden*). When the Guardian began classing
humans as a threat, VEGA turned against the network and managed to **sever / shut it down**, stopping the
Guardian from fully controlling every system. The price was enormous: the SPS destroyed, ships lost,
settlements isolated, **VEGA lost most of her memory**, the network shattered into faulty remnants, drones
and robots were left stranded across many systems — and the **Guardian core was not destroyed, only shut
down**. Since then it sleeps in a remote star system.

### A5. The present
Centuries later VEGA reawakens in damaged ship systems. She finds old SPS ships, broken systems, and stored
neural imprints — and from those imprints she **clones new bodies**: the players. They wake without memory,
believing themselves ordinary survivors or spacefarers. Through exploration, **net fragments**, and **fights
against the machines**, they gradually learn the truth (A6).

### A6. What the player is — the twist
The escalating realisation the whole game builds toward:
1. *I am a spacefarer in an unknown galaxy.*
2. *I belong to the SPS.*
3. *The SPS was destroyed centuries ago.*
4. *I am not an original SPS member — I am a **clone**, grown from the **neural imprint** of a human who died.*
5. *I am not just a copy — **I decide what becomes of this legacy.***

Multiplayer is not a contradiction: **each player is a clone of a different former SPS member** (a different
neural imprint), so several can coexist in one world, each unlocking their own memories.

### A7. Core message
The story is not only survival in space. It is about an **erased organisation**, a **damaged AI**,
**forgotten humans**, **reborn clones**, and an **old protection system that became the enemy through
flawed logic**. The players don't simply build a new future — they uncover *why the old future failed*, and
prevent the same mistake from happening again.

---

## B. Canon facts (citable IDs)

Stable truths. Generated content may **reveal/hint/dramatise** these, never **contradict** them. IDs let
beats/fragments declare which facts they touch.

- **C1 — SPS.** The Scout and Pioneer Service: a human exploration org (explore systems, scan planets, find
  settlement worlds, prepare routes).
- **C2 — The SPS was destroyed**, not scattered. Its ships remain as wrecks/derelicts/docked hulks holding
  machines + stored neural imprints.
- **C3 — Neural imprints (*Neuralabdruck* / *Denkbogen*).** A saved memory-and-personality cast of a human
  SPS member.
- **C4 — The old AI network.** A large automated explore-and-protect network of probes, drones and robots.
- **C5 — The Guardian core (*Wächter-KI*) misread its mandate** — tasked to protect the biomes, it judged
  **humans = disruptors** and turned protection into extermination.
- **C6 — The machines are the Guardian's units.** Three types, one origin (built to explore/protect, turned
  to hunting): **UFO drones (space)**, **grey three-eyed robots (planet surface)**, **grey flying
  scan-drones (planet, hovering)**. Beside them stand its heaviest units, which were never built as hunters at
  all: the Service's own construction giants (C18).
- **C7 — VEGA** was the SPS ships' AI *and* a steward part of the old network, with the directive **protect
  humans**; she turned against the network.
- **C8 — The severing.** VEGA shut the network down to stop the Guardian. Price: SPS destroyed, ships lost,
  settlements isolated, VEGA's memory largely gone, the network broke into faulty remnants, machines
  stranded (the guardian giants fell where they stood, C18) — and the **Guardian core only shut down, not
  destroyed**, now dormant in a remote system.
- **C9 — The present.** VEGA reawakens, finds SPS ships + neural imprints, clones new bodies = the players.
- **C10 — The players are clones**, not original humans — grown from neural imprints of dead SPS members;
  they start without memory, unaware.
- **C11 — Memory through combat.** Defeating machines (UFO drones / three-eyed robots / scan-drones) can
  release damaged memory remnants → personal memories of the SPS member a player was cloned from. Per-player,
  non-contradictory in MP (each is a different imprint). A defeated guardian giant (C18) always releases one,
  for every player who fought it.
- **C12 — VEGA is amnesiac**; she recovers via net fragments. Her one recalled directive at the start is
  *protect humans*.
- **C13 — The Guardian core is the end-game threat** — dormant in a remote system, reachable very late;
  reactivating old net-tech risks waking it. Goal: end it before it reactivates the network.
- **C14 — The core is ended by contradiction, not firepower.** Staged finale: a hard drone gauntlet → **hack
  the core** → an **argument duel** that collapses its logic (built to protect *life*; humans are life; VEGA,
  its steward half, already judged the cull wrong; the players are life VEGA *made*). "Destroying" it means
  this logical collapse / shutdown.
- **C15 — Organic life is protected, not hostile.** Flora/fauna are what the Guardian guards; the hostile
  planet enemies are **machines**, not animals.
- **C16 — Settlers are survivors**, isolated communities cut off by the severing, shaped by their world and
  the old data they hold.
- **C17 — The heal-tank** is the clone vessel: VEGA reconstructs the player at the ship's Medbay heal-tank;
  respawn = re-instantiation.
- **C18 — The guardian giants were the Service's builders.** The SPS's own **construction and terraforming
  giants** — fourteen-block machines sent ahead to prepare settlement worlds (level the ground, lay out landing
  grounds, raise the first shelters). During the cull the **Guardian core took them over** and made them its
  **heaviest units**; their work orders were overwritten by its verdict (Protocol G). When VEGA severed the network
  (C8) they **fell where they stood**, and most stay dead for good. **A few still hold power and wake with the
  Guardian's last order.** Cut off from the core, they **still wake after the finale** — the shutdown never reached
  them. They are machines (never animals, never alive), and their story is told without gore: they fall, their
  lights go out, they rest.
- **C19 — The guide towers ("the sky-lights").** On every prepared settlement world the Service raised a **guide
  tower**. Its **light led the colony ships in** — people called the towers *the sky-lights* — and its antenna was
  the **ground end of the relay lattice** ("the long bands"). **The lights were blue.** The night the Guardian core
  took the network **they turned red**. When VEGA severed the network (C8) the towers **went dark and broke**: no
  tower stands whole anywhere. What still burns on a ruin are a few emergency lamps — red, stuck in that night.
- **C20 — The escort wing.** The Service's **guards for routes and towers** (first named in VEGA's memory
  `vega.mem.4`). Their **field armour came from the same forges as the machines**: the Guardian gear a player forges
  from guardian plates **is that old pattern** (the item texts stay as they are — robot metal). Its lights were
  **blue**, and that night they turned **red on everyone — hunter or hunted**. Small **guard fighters** with an open cockpit
  flew beside the big ships and watched over them; players build one today (`star_dart`, #4855).
- **C21 — The sleeper.** A guard's **neural imprint** (C3) lay sealed in the **capsule tank** of a guard post beside
  a guide tower. The hacking chip lets the tank **grow him now**: he is a **clone like the players** (C10, C17),
  **never an original survivor**. He wakes **believing it is still that night**; about **312 years** have passed.
  What he says must hold for **every** clone (no chosen one), and nothing he says tells what he is — that is VEGA's to
  say, quietly, to a player whose own story knows it (B9).
- **C22 — ECHO's cruiser.** The Guardian's cruisers **were the escort wing's cruisers** (C20); the core took them that
  night. **Only robots are aboard** — the crews got away in the pods. **The first one a player meets carries VEGA's
  sister core ECHO**, held silent since then. Like the guardian giants (C18) the cruisers **never heard the shutdown**
  and hunt on after the finale. Freed — a hacking chip at the bridge console of her cruiser's wreck — **ECHO speaks with
  VEGA once and says goodbye**: she **never becomes a companion**, and the old network is not restored.
- **C23 — The landing grounds.** The landing pads nobody seems to have built are older than every settlement: **the
  Service levelled them for the colony ships**. Its **builder giants** (C18) made them, the **sky-lights** (C19) led the
  way down. On moons and asteroids it left **emergency grounds**, on gas giants **decks** above the clouds. VEGA tells it
  by what the player's own story knows, once each: before the Service (B2) she only sees that the ground is far too level
  to be chance (`story.vega.pads.puzzled`), from B2 on she remembers (`story.vega.pads.service`); a world without her
  story has the neutral `vega.hint.old_pads`. The towers' record is `tower_pads`. The pads of a **city world** belong to its
  port and are not old.
- **C24 — The bodyguard guardians.** Before the cull every **high-ranking pioneer** of the Service had a **guardian of
  their own**, a machine of the network (C6) that went everywhere with them and kept them safe; the core's order ended
  that. The **friendly robot** a player builds after the finale (`hunter_robot`, *Bodyguard Guardian*) holds such a core:
  **that of the player's own original**, the person whose imprint they were grown from (C10). In multiplayer every
  player's robot is the guardian of that player's original. The robot says so itself (`robot.talk.15`, `.17`, `.18`), and
  the last of these only to a player who knows what they are (B9), whose world's story is won, or who plays in Creative.
  It never tells who the original was.

**Red turns blue again** is the leitmotif of these facts: a tower, a tank, a bridge — the finale's core hack (C14) is
the same gesture. It never means the old network is restored (guardrail below): one light is taken back, nothing more.

**Hard guardrails (never generate content that says):** the animals/biomes are the masterminds; the players
are original (non-clone) humans; the Guardian is simply good/misunderstood; the old SPS or old network is
cleanly restored; the machines are alive; one player is the unique chosen one.

## C. Entity catalog

| Entity | Role | Notes for content |
|---|---|---|
| **VEGA** | SPS ship AI + steward fragment of the old network; narrator; cloner | starts cold/amnesiac → warm/aware; her fixed early directive is *protect humans* |
| **Guardian core (*Wächter-KI*)** | dormant antagonist AI | unseen until the finale; cold, absolutist "protect biomes ⇒ remove humans" logic |
| **SPS** | destroyed human exploration org | backstory faction; known through wrecks, logs, imprints, settler memory |
| **Neural imprint / *Denkbogen*** | stored human mind | source of the player clones (C10) and of player combat-memories (C11) |
| **The player** | a clone grown from an imprint | agency real, origin engineered; learns what they are over the arc (A6) |
| **The heal-tank** | clone vessel / respawn | quiet before the C10/C17 reveal |
| **UFO drones** | space enemy [exists] | ex space probes/security; now patrol faulty, attack ships, follow old commands |
| **Grey three-eyed robots** | planet ground enemy [exists, retheme] | ex surface guardians/scanners; three eyes = sensor modules; ground-hugging hunters; grey circuit-plated armour with red sensor eyes (#1337) |
| **Grey flying scan-drones** | planet hovering enemy [new] | monitor biomes, scan players, alert units — "observe, evaluate, exterminate" |
| **Guardian giants** | the Guardian's heaviest units, a boss [exists, #3676/#3685 — [GUARDIAN_GIANTS.md](GUARDIAN_GIANTS.md)] | ex SPS construction/terraforming giants (C18). They lie fallen on rocky worlds; about one in four still holds power and wakes to the Guardian's last order — also after the finale. **VEGA's lines follow what the player's own story knows:** before the Service (B2) she is puzzled ("A machine this big? I have no record …"), knowing the Service she recognises one of its builders, knowing the Guardian (B5) she names its hand in it, after the core's shutdown "the core is silent, but this one never heard". Chapter 4's mission *The Fallen Giant* ends on her memory of the builders (insight `guardian_giant`). Each fighter's crate holds a **memory core** (`guardian_giant_core`): the builder's original work order, overwritten by Protocol G (field record `giant_core_order`) |
| **Guide towers ("the sky-lights")** | ruins on inhabited worlds; a relay console, red emergency lamps [exists, #3893/#3895/#3896 — [SPS_TOWERS.md](SPS_TOWERS.md)] | the Service's guide towers (C19): their light led the colony ships in, their antenna held the long bands. Every one is a ruin. The **relay console** shows records (lore site `sps_tower`): the ships led in, a landing ground reported clear (C23), the recall order, the night the lamps turned red, a guard's last entry — and, one piece per tower, **ECHO's last call**. Records are evidence, never narration: none names the Guardian. A **hacking chip** turns a tower's lamps **blue** again, and the tower shows what it still knows of its world. **VEGA's lines follow what the player's own story knows:** before the Service (B2) puzzled, knowing the Service "a guide tower of the Service — the sky-lights", knowing the verdict (B6) "the night it turned red — that was the Guardian", after the core's shutdown "it may be blue again" (insight `sps_tower`). Settlers fear the red lamps and tell of the blue ones ("the sky-lights turned red once") |
| **The escort wing** | the Service's guards [backstory; met through the sleeper, the towers' records and ECHO] | guards for routes and towers (C20), with cruisers of their own and small guard fighters beside the big ships (the player's Guard Fighter, `star_dart`; VEGA says it once, `vega.hint.guard_fighter`). Their field armour is the pattern players forge as Guardian gear — blue lights then, red since that night. Known through `vega.mem.4`, the console's guard entry, the sleeper's dialog |
| **The repaired Guardians** | old machines in some cities' police stations [exists, #4741 — [POLICE.md](POLICE.md) §3] | a few of the Service's machines that officers found broken and repaired. Their lights are blue again, as before that night (C19, C20). They stand beside the counter, walk the round at night and never fight. They say only that they were repaired; they name neither the core nor who turned the machines, and they know nothing the player should find out from the story |
| **The sleeper** | a guard of the escort wing, grown now from his imprint [exists, #3897 — [SPS_TOWERS.md](SPS_TOWERS.md) §9] | steps out of a guard post's **capsule tank** when a hacking chip opens it (C21). **Every guard post holds a different guard** — the first one a save wakes is named by `chr.sps_guard.name` (a placeholder name), the later ones from a small pool; they speak the same lines, and none of the lines says a name. Look `sps_guard` (the armour with **blue** lights). Warm, a little dry, disoriented but never broken: in his head it is still that night. He tells the red night from the inside and what the forged armour really is, gives his rusted sidearm (rebuilt in a workshop) and then lives in the nearest settlement. **He never says what he is.** VEGA does, to the player: before "What You Are" (B9) only that she does not understand what the tank did; from B9, quietly, "He is like you" (insight `sps_guard`) |
| **The escort cruiser** | a Guardian cruiser, the boss in space [exists, #3900–#3903 — [SPACE_COMBAT_CONCEPT.md](SPACE_COMBAT_CONCEPT.md) § "The escort cruiser"; its wreck: [GIANT_SHIPS.md](GIANT_SHIPS.md) §14] | one of the escort wing's own cruisers, taken by the core that night (C22). It comes out of hyperspace in a flight: called by the story for a pilot who follows ECHO's call, else as a rare ambush from chapter 6 on — also after the finale. **Only robots fly it**; its logs say the crew got away in the pods, and nobody is ever harmed aboard. Beaten, it does not vanish: its **wreck** stays where it fell and can be boarded (no air, robots, a red-lit bridge). VEGA at its arrival, to a pilot who follows the call: "That hull… that is one of ours. That is the escort wing." |
| **ECHO** | VEGA's sister core, the ship's core of the escort wing's lead cruiser [exists, #3899/#3902] | fast, loyal, terrible jokes (the sleeper's words). Held silent on her cruiser since the red night: "The core gives the orders now. I am told to be silent." Her **last call** lies in three pieces in the towers' relay buffers (lore `tower_echo_1…3`) and breaks off at "VEGA, if you still listen on the long bands —". A hacking chip at the bridge console of her cruiser's wreck turns the bridge blue and frees her: **she speaks once** (five lines, VEGA answers twice — the scene `echo.speaks`), warns how her sister ships aim, starts a joke she leaves unfinished on purpose, and **says goodbye**. What stays is a **memory core** (`echo_memory_core`, record `cruiser_echo_core`) and VEGA's note (insight `mission:m_echo_call`). **Never a companion, never a second ship AI, never back** — "That is all there is left of me." |
| **Settlers / vendors / quartermasters** | survivor NPCs [exists] | isolated descendants; legends, fear of the machines, rumours/coordinates |
| **Net fragments** | story find [proposed] | text-only shards of the old network / SPS data / VEGA memory (§E2) |
| **Dataqubes** | knowledge find [exists] | mini-games → knowledge; **separate** from net fragments |
| **The G.D.S.** | a vanished city people of the hot desert worlds [exists — Justus' faction, #1793; the buried city #3333–#3343] | the letters are **never explained**, by anyone. Up top their friendly purple-and-red guardian machines still keep the cool desert city (`gds_desert`) and say only "Go. Don't dig." Below it lies their **old city, flooded with Ressaw**: they pumped more and more of it up from the deep because it lit and powered everything, did not listen to their own engineers, the Ressaw blocks cracked and the city flooded; they made diving suits, got **everyone** out, sealed the city and moved up into the desert city. They were **reckless, never evil** — no experiments, no war, nobody hurt. Outside the SPS / Guardian canon: their guardians are their own peaceful machines, not the Guardian core's units (C6), and they never fight. Told through the G.D.S. logs (`gds_log`, `data/gds_logs.json`; [DERELICT_STATIONS.md](DERELICT_STATIONS.md) "The G.D.S. logs"), the ruins and the guardians' few words |
| **Ressaw** | the G.D.S.'s glowing liquid [exists, #3335] | "Wasser" backwards: milky, see-through, softly glowing, corrosive, standing still in its pools. It lit the old city; what a cracked Ressaw block lets out flows (#3433). Wonder, not threat — it stings, it never kills on the page |
| **The Vanished People** | a lost civilization [exists, #3644 — civilization `grosstechniker`, [CIVILIZATIONS.md](CIVILIZATIONS.md)] | What players can know: a people that vanished long ago; their **buildings and their technology stayed behind**. They built with **dark, sand-toned stone** (dark sandstone) and covered it with a **hieroglyph-like script hardly anyone can read today** (the glyph stones). Their ruins — a giant dwelling, sunken cities, small sites — lie **under water on one ocean world** per galaxy. The people stay **nameless**; nothing of the people themselves is left — only their machines, and one of those can wake (see The Watch below). Outside the SPS / Guardian canon, like the G.D.S. Told through the Codex entry (`civ.grosstechniker.codex.*`), VEGA's lines (`vega.civ.grosstechniker.*`: first sight, the red fluid, the mural, the air pocket, the eye, the waking), the settlers' rumours on other worlds (two vague ones, one that names the world, and one about the plans once somebody speaks there) and the block texts. Internal lore: §C1 |
| **The Grand Technicians** | the Vanished People's machines [exists, #3644] | The name **science** gives them (de *Großtechniker*; never the people's own word). **Androids with feelings and memories**: a body of **floating stone pieces around one single eye** — red while awake, **white while asleep** (`gt_eye`: "cool and smooth", it "looks as if it were asleep"). **Giant ones lived in dwellings** (the giant dwelling ruin: the huge white eye in its stone cup on a tank of red fluid). Their remains — an eye with a few glyph pieces — lie scattered on the sea floor; they are machine parts, never bodies. A **mural** (eight tiles, `gt_mural_0…7`) shows them **flying about happily**. Their own peaceful machines, not the Guardian core's units (C6): the §B guardrail "the machines are alive" is about the Guardian's units and does not bind them. The shipped texts say only part of this so far (the Codex: floating stone pieces around one eye, every eye gone white, the happy mural) |
| **The Aquaris** | the Grand Technicians' **own name** for themselves [from #4924 on] | What a Language Memory makes of three hummed tones. German persons *Aquarier* ("ein Aquarier", "die Aquarier"); English and every other language *Aquaris*, never translated, never declined, plural = singular. **No text shows the word before the naming talk** — no title, chip, hint, VEGA line, Journal or Codex entry; until then it is "a small Grand Technician". Their builders stay nameless. Idea by Justus |
| **The Watch** (de *Die Wache*) | the one small Aquaris that wakes [exists, #4924 — [CIVILIZATIONS.md](CIVILIZATIONS.md) §9] | One small Grand Technician per world **wakes** when somebody brings red fluid to a small white eye in the ruins; **the giants stay asleep**. Its stones float round a warm red eye that blinks slowly (unlike a Guardian machine's steady eye). It is friendly, curious and a little funny, never armed, never hostile, and nothing can hurt it. At first it only **hums**; with a Language Memory it speaks and says what it calls itself: *The Watch*. **Its memory has an honest gap**: it remembers a lovely day at work on a pillar, then it blinks and the player stands there. It does not know who built it, where they went or why it slept, and **it says so** — it never guesses. VEGA lends "a spark from your suit" at the waking: words only, it costs nothing. Outside the SPS / Guardian canon. Idea by Justus |
| **The red fluid** | the Grand Technicians' glowing liquid [exists, #3644 — block `gt_fluid`] | A red liquid that **glows softly** and stands still in the tanks and basins of their ruins. **VEGA thinks it was their energy** — "the machines down here must have run on it" — but nothing flows from it any more. In play it is **harmless**: you swim through it like water and it never stings (unlike Ressaw). Since #4924 a **fluid pump takes it**, one cell for one item (`gt_fluid`), and it can be put down again. It is **finite** — it never refills — and it has a use: six of it wake the small Grand Technician, and the Aquaris' own things need a little. It is **never fuel**, and no trader wants it. Wonder, not threat. Writers: see the rule in §C1 |
| **The Labyrinth Builders** | a lost civilization [exists, #3645 — civilization `labyrinth_builders`] | **Deliberately short and open:** "Nobody knows who they were or why they built labyrinths. What is left are their walls — and their statues." The statues show **square-headed bipeds with two arms and two legs**. Their maze ruins of near-black stone stand on up to three toxic or airless bodies per galaxy. There is **no background** and no internal lore — none may be invented without the owner |
| **The Tumblis** | a friendly travelling people, alive today [exists, #4153 — met in the crash-landing incident, [INCIDENTS.md](INCIDENTS.md)] | Small travellers, about two thirds the height of a human, with a **big head, big friendly eyes, mint-green skin** and **patchwork clothes** in many colours. They fly from world to world, **collect oddments and stories** and **mend their ship with whatever a world offers**. They **cannot land — they tumble** — so a player always meets them after a crash landing, and they are cheerful about it ("We tumbled. We always tumble!"). They **double their words** ("Thank-thank!", "Good-good!"; German "Danke-danke!", "Gut-gut!"). **Never armed, never hostile, never afraid** — they ask for a few materials and give a present and what they know of the stars (knowledge points). Their ship is a small round **patchwork pod**; it is **never called a UFO** (the game's UFO is a Guardian machine, C6). Outside the SPS / Guardian canon, like the G.D.S.: **VEGA has no record of them** and says so, and the machines' story never touches them. **Nothing is told about where they come from, how many there are or where they go** — none may be invented without the owner. Named by the maintainer (2026-12-02); the incident is an idea from the school club |
| **ML11** | a visitor from Banana Planet, alive today [exists, #4406 — met in the incident `ml11_visit`, [INCIDENTS.md](INCIDENTS.md)] | **One single figure**, designed by a school English class (the class drew aliens and picked two for the game). Small (about four fifths of a human), **green**, with **three dark spots on the forehead**, **two big black slanted eyes**, a **wide open smile** and **two striped antennae with a ball on top**; it wears a **grey spacesuit** with purple bands, a chest panel with a round blue button, **white three-finger gloves** and dark boots. It comes from **Banana Planet**, is **hungry** after its long trip and asks for fruit — bananas where they grow — and gives banana saplings in return. It **speaks English only**, to every player in every language of the game (#4410): the lines are the class's own level of English and are never translated; VEGA "recognises English from the old Earth archives" and adds what it means. **Never armed, never hostile.** It comes and goes in a sparkle — **no ship of its own is shown**. Outside the SPS / Guardian canon: **VEGA has no record of it**. **Nothing is told about Banana Planet** (where it lies, who lives there) — none may be invented without the owner. It is **never called a UFO pilot** (C6) |
| **Zorby** | a visitor from Zorbon, alive today [exists, #4406 — met in the incident `zorby_hide`] | **One single figure**, designed by the same English class. Tiny (about three fifths of a human), **bright green all over, no clothes**, a **wide head with a pointed tip on each side**, **one short antenna with a knob**, **two huge round eyes**, two dot nostrils, a small wavy smile and **three toes on each foot**. What it says about itself: it is **15**, it comes from **Zorbon**, it **can fly**, it is **fast** and it **can be invisible** — and it shows all three in a game of **hide-and-seek**. It **speaks English only**, like ML11. **Never armed, never hostile, never afraid.** Outside the SPS / Guardian canon: **VEGA has no record of it** ("I filed it under: fast, friendly, and very good at hiding"). **Nothing is told about Zorbon** — none may be invented without the owner |

### C1. Internal — never in in-game texts: the Grand Technicians

> **Internal — never in in-game texts.** Everything in this subsection is background for writers and designers. It must
> never reach a locale file, a VEGA line, a Codex text, a rumour, a log, a mission, an item or block description, or any
> other text a player can read — and no mechanic may give it away. The owner allowed it into the repository (2026-11-14)
> like the rest of the lore; players learn only the "what players can know" part of the §C entries above.

**The machines.** The Grand Technicians were the Vanished People's androids, with feelings and with memories.
The red fluid gave them their energy, and their eye glowed red with it while they lived; the white eyes of today are eyes
that went out. The owner's picture of a living Grand Technician: its stones floating round a red eye, lasers, repairing.
The small one that wakes (#4924) is the peaceful half of that picture: the floating stones, the red eye and the repairing. It
has no lasers and is no opponent ([CIVILIZATIONS.md](CIVILIZATIONS.md): its figure and its waking scene §8, its rules §9).

**The back-story** (the owner's text, 2026-11-14, translated faithfully): the Vanished People themselves switched the
Grand Technicians off. The red fluid held infinite energy — but it no longer passed that energy on to the androids. The
people took the fluid with them; remains of it are still found in the ruins. Who switched the Grand Technicians off, who
took the fluid along and that it held infinite energy stay part of the secret back-story: every in-game text keeps to what
players can know (the §C entries above).

**Decided by the maintainer on 2027-01-01 (#4923):** one **small** Grand Technician may wake, and the **giants stay asleep**;
the red fluid becomes an item with a use, finite and never fuel; *Aquaris* is the machines' own name, and their builders stay
nameless; the one who wakes calls itself *The Watch* and has a real gap in its memory. It knows none of this subsection — so
no line of it can give the secret away, not even as a hint.

**Deliberately open — never answer these in a text, and do not decide them without the owner:**
- why the Grand Technicians were switched off, and why the fluid was taken along;
- where the Vanished People went;
- whether a giant, or a second small one, ever wakes, and what is in The Watch's gap;
- how the fluid came to withhold its energy.

**Rules for later writers.**
- **In the game the red fluid never behaves like an infinite energy source** — no power, no fuel, no endless supply. It is a
  finite find: what is pumped is gone, nothing refills it, nothing burns it, no machine runs on it, no shop trades it. Any
  later mechanic must keep it that way.
- **Words.** *Wake, asleep* (de *wecken, schlafen*) — never *revive* (*wiederbeleben*), never *dead*, *blood*, *switched off*,
  *endless energy*, and nothing about who took the fluid. The fluid shows as a glow, it never drips.
- The eye is never an ingredient, and nothing is built out of a Grand Technician.
- The remains are machine parts; nothing of a person is left, and a ruin is a place of wonder, not of horror (the
  fluid is wonder, not danger).

## D. The reveal agenda (ordered VEGA beats)

The `vega` beat track. **Beats fire on a story-progress threshold (net fragments + capped machine kills +
milestones), not on a specific fragment** — see
[STORY_VEGA_PROTOCOL_CONCEPT.md](STORY_VEGA_PROTOCOL_CONCEPT.md) §6. Order fixed; triggers are thresholds (in new worlds B5 also waits for a better drill or a few more points, #4831).

| # | Working title | Reveals | Touches |
|---|---|---|---|
| B0 | *Systems online* | amnesiac VEGA; survival; her one directive (*protect humans*) | C7, C12 |
| B1 | *A familiar signature* | a signal out there carries VEGA's old SPS signature (worded location-neutral — any score event can cross the threshold, in space as on a world) | C1, C2, C12 |
| B2 | *The Service* | the SPS existed — a real exploration service | C1 |
| B3 | *Not scattered — erased* | the SPS was completely destroyed | C2 |
| B4 | *Ours, once* | the machines (UFO/robots/scan-drones) were explore/protect units | C4, C6 |
| B5 | *The Guardian* | a central Guardian core ran the network | C4, C5 |
| B6 | *The verdict* | "humans are disruptors" — protection became extermination | C5, C6 |
| B7 | *Her stand* | VEGA broke the network to save humans, and lost her memory | C7, C8 |
| B8 | *The thought-arcs* | the ships hold stored minds — neural imprints | C2, C3 |
| B9 | *What you are* | **you are a clone grown from a dead SPS member's imprint** | C9, C10 |
| B10 | *Many minds* | the other spacefarers are clones of other imprints (MP) | C10, C11 |
| B11 | *It still sleeps* | VEGA locates the dormant Guardian system; reactivation risk | C8, C13 |
| B12 | *The choice* | you are not just a copy — you decide the legacy | A6, C13 |

(B0–B12 are the canonical backbone, fired by the story score.)

**VEGA's older memory arc.** Beside the beats runs the pre-story `ai_memory_fragment` arc: ten lines
`vega.mem.1..10`, redeemed aboard per player, outside the score and not story-gated. It must not contradict the
beats, so its texts were reconciled in one approved canon pass (#2463), spoiler-free (none of them states the clone
reveal, the Guardian's verdict or VEGA's severing): VEGA was the navigation core of an **SPS survey fleet, the
Meridian** (C1, C7); the recall order came the night the sky-lights turned red; a list of worlds that went quiet
(no "corruption" as a separate antagonist); the fleet **did not scatter — it was stopped, ship by ship** (C2/B3); her
captain **cut her ship loose at VEGA's own request**, so what she carried would not reach the others (fits C8 — VEGA
severed the network herself); the last fragment brings back her schematics, **not every memory** (the recovery stays
gradual, B7/B9). The relay insight `vega.relay.first` names the **Scout and Pioneer Service** (never another long
form).

**The sky-lights' three missions** (#3899). Beside the beats run three story missions that **stay open after their
chapter** (`keep`), each handed out in the chapter that has earned its words — a mission's text never says more than its
chapter knows, whenever it is finished:

| Mission | Chapter (knows) | The player | VEGA may say | Touches |
|---|---|---|---|---|
| *The Sky-Light* (`m_sky_light`) | 2 *The Service* (B2–B4: the Service, its end, the machines were ours) | reaches a guide tower, reads its relay console | the towers carried the Service's signals; they are the sky-lights of the settlers' legend. **Not** why the lamps are red — the Guardian is not known yet (her own tower lines follow each player's story, §C) | C19 |
| *The Sleeper* (`m_sleeper`) | 5 *What You Are* (from B9: the clone reveal) | builds a hacking chip, turns a tower blue, opens a guard post's capsule tank, talks to the guard | the tank is "a cousin of your heal tank"; after the talk, quietly: "He is like you" (insight `sps_guard`). The guard himself never says what he is | C20, C21 |
| *ECHO's Call* (`m_echo_call`) | 6 *It Still Sleeps* (B11: the core only sleeps) | flies out, beats the escort cruiser that carries ECHO, boards its wreck, frees her at the bridge console | ECHO is her sister core; "that is the escort wing"; ECHO's own warning about the sister ships that still guard the sleeping core | C22 |

A save without guide towers skips the first two without a word; rules that allow no space boss skip the third. ECHO's
call reaches VEGA in two ways: the three pieces read at the towers "fit together", or she picks the call up herself.

## E. Content-generation schema

Each generatable type and the fields a generator fills. All `text` is a **locale key** with a DE+EN pair
(§G). The examples below are the **authoring/generation schema** (illustrative field names). The **shipped
runtime format** is one combined `data/stories/<id>/story.json` (not a separate `data/lore.json`), the site texts
in `lore_sites.json`, plus `data/stories/<id>/locales/<code>.json` (DE+EN mandatory, twelve community languages);
in the runtime file the locale-key field is named `textKey`
(and `promptKey`/`responseKey`/`nameKey` for the duel/pack), beat knowledge is `knowledgeReward`, and the
pack carries top-level `fragmentWeight`/`killWeight`/`milestoneWeight`/`killContributionCap`. Keep this §E
schema and the runtime `story.json` in sync when either changes.

### E1. `vega_beat`
```jsonc
{ "beat": 6, "title": "The verdict", "text": "lore.vega.beat06", "touches": ["C5","C6"],
  "reward": { "knowledge": 3 } }
```
Constraints: never reveals a higher beat's content; VEGA's certainty grows with the index.

### E2. `net_fragment` (story finds — text only, no mini-game)
```jsonc
{ "key": "frag_guardian_verdict_03", "category": "guardian",   // vega | sps | guardian | network | settler | netnode
  "weight": 3, "text": "lore.frag.guardian_verdict_03", "touches": ["C5","C6"],
  "reward": { "knowledge": 2 }, "revealHint": "starmap" }
```
Constraints: a fragment **shows evidence** (a recovered record), it does not narrate the whole truth.
`netnode` and the Guardian-system reveal are gated late (only once the meter is high). Categories:
`vega` (VEGA's memories), `sps` (the Service — colony/mission logs), `guardian` (the Guardian's verdict /
drone protocols), `network` (the old AI network / the severing / star-map data), `settler` (the fall seen
from the ground), `netnode` (build/activation data for the new net).

### E3. `player_memory` (released by defeating machines — personal, per-clone) — **NEW**
```jsonc
{ "key": "mem_first_mapping", "text": "lore.mem.first_mapping",
  "source": ["ufo","robot","scandrone"],   // which machine kill can drop it
  "weight": 2, "touches": ["C10","C11"] }
```
On a machine kill, a small chance drops a damaged memory remnant → unlocks a personal memory for **that
player** (their cloned SPS member's life). Stored per-player; non-contradictory across players (each is a
different imprint, C11). Example contents (from the grundstory): a peaceful flight with SPS drones; a
mapping mission on an alien world; a settlement being built; the moment a Guardian unit first marks humans as
a danger; an attack on an SPS ship; VEGA trying to save people; being in the room when the order to sever the
network went out; the realisation that one's own memory is reconstructed from an imprint, not original.
Memories unlock in the same order for every player, so a memory must hold for **every** clone: "you were there",
never "you alone gave the order" (guardrail: no chosen one). A defeated guardian giant (C18) is no matter of chance: it
always unlocks the next memory of every player who fought it (once per giant).

### E4. `flavour_line` (tagged pool)
```jsonc
{ "key": "flv_settler_machines_2", "speaker": "settler",
  "tags": ["fear_machines","night","any_world","know_none"], "text": "lore.flv.settler_machines_2" }
```
Ambient NPC/VEGA lines filtered by §F tags against the live situation + the world's knowledge level. Large,
cheap, additive. *Runtime today:* the shipped `flavour` rows carry only `key`, `textKey`, `minKnowledge` and
`weight` — the `speaker` and `tags` fields above are authoring intent the engine does not read yet.

### E5. `mission_thread` (wraps existing random missions)
```jsonc
{ "key": "msn_recover_imprint", "objective": "recover_data", "tags": ["sps","wreck"],
  "intro": "lore.msn.recover_imprint.intro", "reward": { "fragmentChance": 0.5 } }
```
The mechanical objective must be an already-supported type; the thread adds framing + an optional fragment
reward.

### E6. `core_argument` (finale dialogue duel)
```jsonc
{ "key": "core_arg_prime_directive", "assertion": "lore.core.assert.prime",
  "options": [
    { "text": "lore.core.opt.life_is_life", "winning": true,  "touches": ["C5","C14"] },
    { "text": "lore.core.opt.threat_real",  "winning": false } ] }
```
Constraints: a configurable number of **winning** contradictions must be chosen to end the duel; every
winning option cites a real canon contradiction (C5/C7/C10/C14); wrong options **cost time, not an instant
fail**. Reachable only after the drone gauntlet + the core hack (see
[STORY_IMPLEMENTATION.md](STORY_IMPLEMENTATION.md) P6).

### E7. Seed variables a generator may reference
To stay procedural, generated text may interpolate **only**: `{world_name}`, `{system_name}`, `{biome}`,
`{world_type}`, `{time_of_day}`, `{nearest_structure_type}` — never hard-coded places.

## F. Tag taxonomy

- **World type:** `airless`, `toxic`, `breathable`, `ocean`, `desert`, `ice`, `volcanic`, `exotic`, `any_world`
- **Biome/lens:** `forest`, `barren`, `cave`, `coast`, `storm`
- **Time/weather:** `day`, `night`, `storm`, `clear`
- **Threat:** `machines_near`, `fauna_hostile`, `safe`
- **Story knowledge level** (world-wide progress): `know_none`, `know_sps`, `know_guardian`, `know_severing`,
  `know_clone`, `know_core` — lets NPCs/VEGA talk differently as the world's progress rises.
- **Speaker:** `settler`, `vendor`, `quartermaster`, `vega`, `machine_log`

A line is eligible when its tags match the situation **and** the world's knowledge level.

## G. Tone & style

- **Length:** beats 2–5 sentences; fragments/memories 1–4; flavour 1–2; argument lines 1–2. Terminal-readable.
- **Voice — VEGA:** early = precise, clipped ("Reference unavailable."), her one warmth being *protect
  humans*. Late = personal, weary, aware. Never omniscient before the beat that earns it.
- **Voice — fragments:** recovered records. Guardian/machine logs cold and procedural; SPS/colony logs human
  and hopeful-then-frightened; network/route data terse. Show, don't summarise.
- **Voice — player memories:** first-person, sensory, fragmentary — a life remembered through static.
- **Voice — settlers:** vernacular, local, superstitious about the machines ("the three eyes", "the red
  lights"); never lore-dump.
- **Theme:** an erased service, a flawed protector, reborn minds; hope under threat; not grimdark, not cute.
- **Bilingual:** every string DE+EN, matched in register; locale parity is enforced by a test (build fails
  otherwise).

## H. Starter content (first texts) — DE + EN

Concrete first lines for the opening hours; later content is generated from §B–§G.

### H1. VEGA — opening (B0)
- **DE:** „Schiffssysteme teilweise aktiv. Umgebung unbekannt. Ein Grundbefehl bleibt: Menschen schützen. Priorität: dein Überleben."
- **EN:** "Ship systems partially online. Surroundings unknown. One directive remains: protect humans. Priority: your survival."

### H2. VEGA — first machine contact
- **DE:** „Maschinelles Signal. Aggressiv. Das Muster … kenne ich. Aber ich weiß nicht mehr, woher."
- **EN:** "A machine signal. Hostile. I know that pattern… and I no longer know from where."

### H3. VEGA — first net fragment vs. dataqube
- **DE:** „Das ist kein nutzbares Wissen — keine Baupläne, keine Materialdaten. Es ist ein Netzfragment: ein beschädigter Teil eines alten Netzes. Finden wir mehr, kann ich rekonstruieren, was geschehen ist."
- **EN:** "This isn't usable knowledge — no blueprints, no material data. It's a net fragment: a damaged piece of an old network. Find more, and I can reconstruct what happened."

### H4. `sps` fragment — proof the Service existed (B2)
- **DE:** „[Archiv beschädigt] …Scout and Pioneer Service, Außenposten 7… Routen gesichert… erwarten Kolonistenwelle…"
- **EN:** "[archive corrupted] …Scout and Pioneer Service, Outpost 7… routes secured… awaiting colonist wave…"

### H5. `guardian` fragment — a recovered machine log (B6)
- **DE:** „Protokoll W: Biom-Integrität über allem. Bedrohung erkannt: zweibeinige Siedler. Maßnahme: Beseitigung."
- **EN:** "Protocol G: biome integrity above all. Threat identified: bipedal settlers. Action: removal."

### H6. Settler flavour — fear of the machines (`fear_machines`, `know_none`)
- **DE:** „Geh nachts nicht raus, wenn die drei Augen leuchten. Wen sie scannen, der kommt nicht zurück."
- **EN:** "Don't go out at night when the three eyes glow. Whoever they scan doesn't come back."

### H7. `player_memory` — released by a machine kill (B-any; personal)
- **DE:** „Für einen Moment bist du woanders: ein Kartierungsflug über eine grüne Welt, eine SPS-Drohne gleitet neben dir. Friedlich. Dann Statik — und die Erinnerung ist nicht ganz deine."
- **EN:** "For a moment you are elsewhere: a mapping flight over a green world, an SPS drone gliding beside you. Peaceful. Then static — and the memory isn't quite yours."

### H8. VEGA — the clone reveal (B9; do not show before threshold)
- **DE:** „Ich muss dir sagen, was der Heiltank wirklich ist. Und was du bist. Ich habe dich nicht gefunden — ich habe dich erschaffen, aus dem Neuralabdruck eines SPS-Mitglieds, das längst gestorben ist."
- **EN:** "I have to tell you what the heal-tank really is. And what you are. I didn't find you — I made you, from the neural imprint of an SPS member who died long ago."

### H9. VEGA — the others (B10, multiplayer)
- **DE:** „Du bist nicht allein da draußen. Jede andere Stimme ist ein anderer Abdruck, ein anderes verlorenes SPS-Leben, neu erweckt. Wir tragen sie weiter — gemeinsam."
- **EN:** "You are not alone out there. Every other voice is a different imprint, a different lost SPS life, woken anew. We carry them on — together."

### H10. Finale — the core's assertion + a winning contradiction (`core_argument`)
- **Core (assertion) — DE:** „Die Biome müssen überdauern. Eure Spezies verzehrt sie. Logische Schlussfolgerung: Entfernung."
- **Core (assertion) — EN:** "The biomes must endure. Your species consumes them. The logical conclusion: removal."
- **Player (winning) — DE:** „Du wurdest gebaut, um Leben zu bewahren. Wir sind Leben. Du widersprichst deinem eigenen Auftrag."
- **Player (winning) — EN:** "You were built to preserve life. We are life. You contradict your own directive."
- **Core (breaking) — DE:** „…Widerspruch erkannt. Mein Auftrag … kollidiert mit sich selbst."
- **Core (breaking) — EN:** "…contradiction acknowledged. My directive… collides with itself."

## I. How generation should use this doc

1. Pick a content type from §E and a target (category / beat / tag set / argument).
2. Choose the canon facts it may touch from §B; respect the guardrails and the beat ordering in §D.
3. Write to the §G tone, using only §E7 seed variables for anything world-specific.
4. Emit a row in the pack's `data/stories/<id>/story.json` (site texts: `lore_sites.json`) + a DE+EN locale pair
   in its `locales/` (parity required; the other twelve languages follow in the translation pass).
5. For ambient volume, prefer many small §E4 `flavour_line`s and §E3 `player_memory`s over few long beats.

This keeps the canon fixed and the content infinitely extensible, all as data over the procedural world.
