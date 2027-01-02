# Developer documentation — index

Engineering and design documentation for **Blocks Beyond the Stars**. Player-facing operation lives in
[../user/USER_MANUAL.md](../user/USER_MANUAL.md); the live Done/Open status is [../../TODO.md](../../TODO.md);
the hard contributor rules are in [../../AGENTS.md](../../AGENTS.md); the project strategy
(vision · mission · roadmap) is in [../strategy/](../strategy/vision.md).

These are *how it works* / *why it is built this way* references — not pre-implementation checklists (status
belongs in TODO.md). Each doc states its own status near the top. Last reorganised 2026-06-19; index
refreshed 2026-10-23.

## Start here

- [ARCHITECTURE.md](ARCHITECTURE.md) — the system overview: client (presentation) vs server (truth), the
  solution & project graph, runtime, networking, persistence, and a where-to-find-what map. **Read this first.**
- [DEVELOPER.md](DEVELOPER.md) — build, test and build-verification guide (the `build-client.ps1`/`build-client.sh`
  pipeline, freshness checks, "works in the Editor, broken in the build" pitfalls), plus the recipes for adding a
  block, adding a server option, extracting a GameServer subsystem and adding an in-world panel.
- [LINUX_PORT.md](LINUX_PORT.md) — how the Linux port works: cross-platform changes, the console launcher,
  bash build scripts, CI/CD and known limitations.
- [MACOS_BUILD.md](MACOS_BUILD.md) — the experimental macOS build: `StandaloneOSX` cross-built on Linux (Mono),
  the CI job pair, the artifact execute-bit fix, and running an unsigned/un-notarized `.app`.
- [CLIENT_TESTING.md](CLIENT_TESTING.md) — how the Unity client is tested against the **real** game server
  (the `Client.Core` split, the three test tiers, the selectable `run-tests.ps1` runner).
- [SERVER_TESTING.md](SERVER_TESTING.md) — **writing tests** for the server/shared .NET suite: exemplar
  tests to copy from, the content/locale fixtures and shared test fakes, what "meaningful" assertions look like,
  and the CI traps (analyzers, the code-health ratchet). Start here for a first test contribution (open tasks
  carry the `good first issue` label).
- [SELF_HOSTING.md](SELF_HOSTING.md) — run and host a dedicated server, config keys, the web portal & updates.
- [WINDOWS_FIREWALL.md](WINDOWS_FIREWALL.md) — when Windows Firewall asks, which sockets the game binds so it does not, and the host screen's one-time allow rule.
- [HOSTED_WORLDS.md](HOSTED_WORLDS.md) — the hosted-worlds ("Official Worlds") service: control plane
  (WorldHost), one container per world, routing, portal and operations.
- [TRANSLATION_GUIDE.md](TRANSLATION_GUIDE.md) — contributing a translation: locale files, coverage
  tooling, the 45 % settings-picker gate, and the machine-first-pass workflow.

## World & worldgen

- [WORLD_GENERATION.md](WORLD_GENERATION.md) — the full procedural pipeline: seed → galaxy → system →
  body → PlanetType → terrain/biomes/water/flora/fauna, and how variety and determinism are achieved.
- [MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md) — multiple resident worlds, per-player
  location, system-scale flight and hyperjumps.
- [STATION_AS_LOCATION.md](STATION_AS_LOCATION.md) — ships and space stations as first-class "void" worlds
  entered via real world transitions.
- [SEAMLESS_TRANSITIONS.md](SEAMLESS_TRANSITIONS.md) — the cinematic, cut-free landing, lift-off and docking: the
  transition cover (clouds, glare, hangar doors) as the seam, the arrival gate, the touchdown and lift-off cinematics.
- [ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md) — flying over planets: diving in, landing anywhere, climbing out, loading a
  world in steps, the map from the air, and the rule every feature must know (`OffGround`).
- [WORLD_WRAP.md](WORLD_WRAP.md) — torus world topology (both axes wrap; periodic noise).
- [MAP_PLANETS.md](MAP_PLANETS.md) — the terrain base forms (rolled, cratered, map) and terrain from a planet map: the
  `.bbmap` format, the integer sampling, the height curve, the seam blend and the `tools/planet_maps` builder.
- [FLUID_ROUTING.md](FLUID_ROUTING.md) — rivers, waterfalls and lava: one fluid-agnostic routing
  network (downhill-into-sinks, animated surfaces, lavafalls + embers).

## Client & rendering

- [CLIENT_COMPLETION.md](CLIENT_COMPLETION.md) — how the client is wired (AppShell/WorldRig, mesher/atlas,
  hosting model, SpaceView, presence, audio).
- [CLIENT_SHELL_AND_ASSETS.md](CLIENT_SHELL_AND_ASSETS.md) — branding, splash, menu, settings and asset strategy.
- [UI_LAYOUT.md](UI_LAYOUT.md) — where windows go: the menu template (header, button tiers, icon meanings) and the HUD zone plan.
- [INPUT_AND_CONTROLLER.md](INPUT_AND_CONTROLLER.md) — the input abstraction (`IInputSource`): keyboard/mouse,
  gamepad (bindings + glyphs), on-screen touch controls and WebGL text entry.
- [GAME_FEEL.md](GAME_FEEL.md) — the feel pass: walk curve, coyote time and jump buffer, step smoothing, arcade ship
  flight with bank, sound takes / interface set / musical accents / tension music, tooltips, drag and drop, the emote
  wheel and its two messages, body states, blinking faces, contact shadows; what is not done.
- [URP_MIGRATION.md](URP_MIGRATION.md) — the URP rendering setup (custom unlit voxel shaders, post, shadows).
- [ADVANCED_GRAPHICS.md](ADVANCED_GRAPHICS.md) — graphics: what shipped + the remaining roadmap.
- [LOOK.md](LOOK.md) — the game's look (2026-11-22): light and sky, colour harmony and world generation 48, calm tiles,
  soft blocks, grass clumps, plants as bodies and their baked far picture, micro-block crowns, fur and feathers, rounded
  figures and tools, textured debris, billowy clouds, clear shallows, devices as forms inside their cube, ship station
  decor, the cabin light limit, the editors' previews and the cockpit in first person (#4676) — per part what each graphics tier gets, the files, the limits.
- [UI_AND_RENDER_CONCEPT.md](UI_AND_RENDER_CONCEPT.md) — UI + render concept, done vs. open.
- [UI_PANELS.md](UI_PANELS.md) — the UiPanel base for modal in-world panels + the ClientContext panel registry, and
  the RigViews registry for the rig's other views.
- [PROFESSIONAL_LOOK_IMPLEMENTATION.md](PROFESSIONAL_LOOK_IMPLEMENTATION.md) — the professional-look pass (WP-1…16).
- [PROFESSIONAL_LOOK_GAP_ANALYSIS.md](PROFESSIONAL_LOOK_GAP_ANALYSIS.md) — gap analysis (closed vs. still open).
- [ART_BIBLE.md](ART_BIBLE.md) — **normative** visual style reference (palette, materials, room identity).
- [VFX.md](VFX.md) — the effect system (FxKit, FX lights, scan wave, data-driven `fx` looks) and the catalogue of
  weapon, mining, scanner, gadget, defeat and flight effects; budgets, accessibility, multiplayer relay (#2159).
- [PLANET_VIEW_AND_WEATHER.md](PLANET_VIEW_AND_WEATHER.md) — planets from orbit as the worlds you land on: the planet
  map bake (off the main thread), the atmosphere from data, server ambient weather + the `SystemWeather` snapshot, the
  shared per-position weather formula, cloud shells, landing/M-map weather layers and the time-of-day spin (#2179).

## Gameplay systems

- [SPACE_COMBAT_CONCEPT.md](SPACE_COMBAT_CONCEPT.md) — space-combat MVP concept + what has since landed.
- [CRAFTING_TECH_SHIP_UI.md](CRAFTING_TECH_SHIP_UI.md) — the crafting / tech / ship management screen.
- [CONTAINERS_AND_CARRIED_STORAGE.md](CONTAINERS_AND_CARRIED_STORAGE.md) — world containers (crates, capsules, drop
  packets) and items that carry items: the transport crate and the storage bag, their save-wide record store and the
  one-key-one-record duplication rules (#3098, #3099).
- [SHIP_REPAIR.md](SHIP_REPAIR.md) — own-ship repair (hull + EVA-carved cells).
- [BASES_AND_TELEPORTS.md](BASES_AND_TELEPORTS.md) — several bases per world, discovery of other players' bases, the planet
  scan's settlers, the lazy base/station yield store, the coordinates readout and the teleporter's places + the Quantum
  Teleporter (#2992–#2999).
- [BASE_LIFE_SUPPORT.md](BASE_LIFE_SUPPORT.md) — base and station air: the core zone and the shared air engine (one rule
  for bases and stations, every door a bulkhead, no size limit, vertical spans, time slicing, the emergency brake,
  unknown is not a leak, the leak named at its opening).
- [HIVES_AND_HONEY.md](HIVES_AND_HONEY.md) — beehives and honey (#4270–#4273): the empty and the full hive, the harvest
  that leaves the hive standing, the refill near flowers (day, no rain, no frost — or a sealed room) and its persisted
  gathering list, the world's honey insect and its poisonous twin, the base gardener and the placement hint, the
  insects round a hive, wild hives and the village beekeeper.
- [CREATOR_SUITE.md](CREATOR_SUITE.md) — what players make themselves: the texture editor and the three-layer
  texture source, world textures, animated tiles, the main-menu form editor and forms over several blocks,
  tool models as data and player tool looks, texture submissions (#1950).
- [POSTERS.md](POSTERS.md) — camera photos as posters: an entity of its own on a wall face (no block), the picture
  format (64 px per face, a palette of its own), the encoder, support loss, posters aboard the own ship, the world
  rule and moderation; wooden signs with a player's text as the board's second kind (#4249) and holo signs, the
  same sign in five glow colours (#4258); also the 64×64 paint designs (#4138).
- [VEHICLE_WORKSHOP.md](VEHICLE_WORKSHOP.md) — a speeder or boat built from blocks (#4260): the build box behind the
  workshop block, what may go into a vehicle, build/rebuild/reset (the blocks are used up and come back), the design
  code in the player record, the wire messages and the client's frame, window and mesh; also vehicle kinds with a look of
  their own and an armed vehicle (#4504, the Guardian speeder: its blue laser, the plan that teaches it, the SPS garage).
- [CUSTOM_SHAPES.md](CUSTOM_SHAPES.md) — player-designed block forms: the micro-voxel format, the per-save
  form registry, the box budget, and how forms are shared; also the texture slots of built-in forms (#1900) and of
  plain cubes — face tiles in the atlas's extras band and the stored front of a block that faces you (#2124).
- [HARD_SURVIVAL.md](HARD_SURVIVAL.md) — the world modes as one table of rules (`WorldModes`), Adventure (#4834), Hard
  Survival (#3765) with the death rule `Revive`, and the fallen — watching instead of respawning, the medkit at the place of death, the
  alone-timer, what is (not) saved. Also: what machines and robbers do when the rules change on a running world (#4668).
- [HELD_ITEMS.md](HELD_ITEMS.md) — the item in your hand: what each kind is built from, a block's own look (dye,
  form, design, #2776), the first-person suit hand and its grips (#2777), carrying in third person, and the holster /
  draw of a quick-bar switch (#2778).
- [CLIMBING.md](CLIMBING.md) — wall climbing (#2195): where the client-side climb sits in the movement chain, the
  pure `ClimbProbe` / `ClimbGrip` rules, the body stamina shared with running (`BodyStamina`, #3373), block `climb` data and climbing gear, the pull-up, and the pose on the wire.
- [CREATURE_RIG.md](CREATURE_RIG.md) — how a blocky animal is built and animated: the gait, jointed
  limbs, fins, foot planting on real blocks, and the distance LOD tiers.
- [MICRO_FAUNA.md](MICRO_FAUNA.md) — the small life of a world (#4146–#4150): the 57 client-only kinds, how a planet
  type's data gives it a habitat, rain / frost / season, the water's zones (surface, open water, bed; pond and sea; the
  dark), bodies instead of pictures, what each graphics tier gets, and how to add a kind.
- [AVATAR_RIG.md](AVATAR_RIG.md) — the humanoid figure every player, villager and bandit is (#3882–#3888): the rig's
  pivots (body, upper body, ankles), how parts are routed onto them, the walk curves, the joint blocks, machines'
  stiffness and the villagers' own pace.
- [ENTITY_MOTION.md](ENTITY_MOTION.md) — how animals, NPCs, machines and bandits move smoothly on screen (#2664–#2670):
  the per-tick server velocity, the 7.5 Hz creature motion stream, the server-clock sync, buffered Hermite
  interpolation, the animators' speed filter and the server rules that keep paths free of kinks.
- [CREATURE_TAMING.md](CREATURE_TAMING.md) — taming wild creatures into companions.
- [BIO_LAB.md](BIO_LAB.md) — the bio lab (#2212): species seeds and samples, derived substance and material
  profiles, the lab (analyse, mix, change tools and gear), status effects, cloning from samples, crosses and bred
  plants; the register and research blobs, the wire, limits, and how to add an effect or a lab material.
- [BIONICS_AND_CYBERWARE.md](BIONICS_AND_CYBERWARE.md) — bionics and cyberware (#4531): body parts as items with a
  `body` object, the six body places, the shared formulas and caps, where parts can be changed, the rule for duels, the
  page's Unity-free model, and how to add a part without code.
- [SHIP_SCANNER.md](SHIP_SCANNER.md) — the ship scanner (#2243): every ship's hold-to-scan slot in the flight
  hotbar, server-checked readouts for every space object, the planet overview card, the three data-driven tiers
  (cockpit · Deep · Quantum) with module replacement, and the life-pod and anomaly models.
- [FIXED_SYSTEMS.md](FIXED_SYSTEMS.md) — fixed star systems (#3969, #3970): a system's origin, `data/systems/<key>.json`,
  joining by growth, systems entered or story condition, the pinned map spot, the body profile (fixed size, gravity,
  drawn diameter) and Sol, our solar system.
- [HIDDEN_STAR_MAP.md](HIDDEN_STAR_MAP.md) — the hidden star map (#3997): the whole galaxy at creation (24/36/48/64
  systems), charted per player — neighbours on first entry, radar, wormhole scans, named story places, allies, relays,
  the never-stuck rule — the new-world defaults and where each hook sits.
- [WORMHOLES.md](WORMHOLES.md) — wormholes (#2242): seed-pure pair placement beyond the outer orbit, the story-system
  lock, the world option, the transit gates and pose, the scanner reading, and the rift shader and transit effect.
- [ASTEROID_FIELDS.md](ASTEROID_FIELDS.md) — mining rocks in space (#4921: hull, loot, crater, range) and the asteroid field
  every rolled system has (#4922: placement, recipes, what is saved, what travels, near and far view, measured costs)
- [DEBRIS_FIELDS.md](DEBRIS_FIELDS.md) — debris fields (#2351): seed-pure placement after the generator, the field in
  flight (marker, fragments, capsules), the once-per-galaxy salvage ledger shared with the space wreck, the shield taps,
  combat debris, raiders with real hulls, and the `data/space_salvage.json` data file. The hostiles' stats (drones, UFOs,
  cruisers, raiders, Guardian machines, robbers) are `data/enemies.json` (#2971) — see SPACE_COMBAT_CONCEPT.md.
- [DERELICT_STATIONS.md](DERELICT_STATIONS.md) — derelict stations (#2632–#2636): one broken old station guaranteed in
  every start system, rarely 1–3 elsewhere; the decay pass (sealed and breached rooms, doors, broken trading posts),
  vacuum, mining with the hull seen from space following, seed + deltas persistence, the old supply crates with their
  seeded logs, the guardian bay, and falling out into a real spacewalk; the giant ship wrecks in space that ride on it,
  and the single-cell updates every station structure now sends.
- [NPC_TRADER_SHIPS.md](NPC_TRADER_SHIPS.md) — peaceful ambient NPC trader traffic.
- [NPC_ROUTINES.md](NPC_ROUTINES.md) — living NPCs: base residents, the daily routine, pathfinding with doors,
  jobs with yield, and the station night.
- [WILDERNESS_FOLK.md](WILDERNESS_FOLK.md) — people outside the settlements (epic #2639, generation 25): lodges (a hut,
  its residents, the store crate), the shared work cycle and its four cores (gathering, mining with the refill registry,
  woodcutting with replanting, hunting — and animals that notice hunters), wanderers, and the client side.
- [VILLAGE_LIFE.md](VILLAGE_LIFE.md) — "the village lives" (epic #2589): the shared rules (data, AI two-mode lines,
  no sound jumble, no FOMO), the village festival (#2604) and the villagers' personal wishes (#2601).
- [LIVELY_PLACES.md](LIVELY_PLACES.md) — settlements and stations that are varied and alive (generation 46 for what a
  place is built from; every world for what happens there): plan revision 2 (mirrored lots, the place's colour, street
  furniture, landmarks), errand rounds and visible work, the longer evening, night watch, market day, children and
  household pets, sounds with hours and the place's sound bed, the place list for the client (banner, door signs, far
  silhouettes), and a space station's purpose, colour and announcements.
- [CITY_SERVICES.md](CITY_SERVICES.md) — what a city offers (epic #4201, generation 51): bigger settlements that are
  mostly homes, the spaceport the planner seats in a corner (apron road, gate lane), its six landing fields on the
  server (registry, storage, found per player, protection, the trader's field, the wire), the supermarket, and the five
  machines — vending, return and poster machine (trade by theme), the arcade machine (one game per machine) and the
  parcel station (a personal locker that opens at every station).
- [CITY_BUILDINGS.md](CITY_BUILDINGS.md) — four buildings a city may hold (epic #4223, generation 52): the town hall
  whose mayor opens the feedback form, the clock tower with four running dials (a place point of kind `Clock`), the
  pharmacy, and the tuning garage beside a spaceport where a ship module is fitted without its blueprint (shared rules,
  the server's checks, the screen) — the city posts that keep them, the fourth city kits, and the landmark Blocks
  Restaurant with fries, order kiosks and the keepers' banter with Blocks King; since generation 57 (#4480) the police
  station in about half of the cities, kept by a settler in the old SPS armour; since generation 60 (#4592) the restaurant
  in about half of the cities, with its waiter; since generation 61 (#4619) the implant shop in about half of the cities,
  with its cyborg trader; since generation 63 (#4682–#4684) the school with its teacher and its school
  day, the scrapyard with its dealer and the fire station with its firefighter.
- [POLICE.md](POLICE.md) — the shock cuffs that knock a robber down and arrest him (#4481) and the "Wanted:" police jobs
  on the board of a settlement with a police officer (#4482): the arrest rule, the wanted robber's hideout and return,
  what counts, the saved job.
- [ECONOMY.md](ECONOMY.md) — credits, vendors and moving rates (epic #4243): the wallet, what goods are worth (hand-set
  values and the tech tiers of crafted goods), counters (who sells and buys what), the price rules (day rate, stock,
  bulk), stock and purse per place with their recovery, why no loop prints money, blueprints for sale, credits between
  players and on missions, and how to tune it all in `data/market.json`.
- [INCIDENTS.md](INCIDENTS.md) — the random mini events (epic #4169): short optional missions that come at random but
  never while the player is busy — the director (schedule, quiet check, one per place, shared, not saved), what a handler
  uses (VEGA lines with buttons, markers, voxel objects, minigames, client effects), the sixteen incidents, the world
  rule and `/incident`, the Tumblis, a new friendly traveller people, and the two alien visitors ML11 and Zorby (#4406),
  who speak English only in every language of the game.
- [FESTIVALS.md](FESTIVALS.md) — the real-world calendar's festivals (epic #3000): `data/festivals.json` (fixed, weekday and
  dated windows), the order of authority (operator override → world rule → `/festival` pick → calendar), VEGA's greeting,
  the menu card, HUD chip and the client-side mood; fifty-two multicultural festivals with kid-friendly explanations.
- [MATTER_CONVERTER.md](MATTER_CONVERTER.md) — the Transmuter station: craft scarce ore from spare
  terrain (lossy `matter_dust` intermediate, no Tier-3 output).
- [CRYSTAL_NET.md](CRYSTAL_NET.md) — the Crystal Net (#2045): crystal conduits carrying a visible ON/OFF
  signal between switches, sensors, gates, lamps, doors, sound devices and machines (matter link, auto-drill,
  fabricator, caller, clone tank); the network index, the beats, caps, persistence, wire, and how to add a device.
  §17: Crystal Net 2 (#2251) — new ports and devices, six directions, deltas, pre-built world circuits, the net
  aboard the own ship, catch-up on return, hints, missions and achievements.
- [MOVING_BLOCKS.md](MOVING_BLOCKS.md) — phase blocks, trapdoors, bridge motors, pistons and lifts (#2264–#2266):
  twin swaps, step-wise block moves, the server-owned lift platform the client draws and rides, the kid rules.
- [MONORAIL.md](MONORAIL.md) — the monorail hover train (#2113): pylons and energy lines, authored wagons on the
  spline, riders walking inside the moving frame, the intercity line and the abandoned stations.
- [GUARDIAN_TRAIN.md](GUARDIAN_TRAIN.md) — the Guardian train (#4505–#4507, terrain generation 58): the Guardian line and
  its stations, the five-wide dark wagons, the fight aboard the standing train, the jetpack chase (roof cannons, the
  shielded head, the turn-round blackout), the loot crate, the cooldown and the station guards.
- [LANDMARKS.md](LANDMARKS.md) — landmarks (#3483): giant authored buildings, one per planet at most, derived into ruins by
  one shared ruin pass; the compact template body, marker settings and loot tables, the underground part, sound emitters,
  dens, the streaming lift and the far silhouette, authoring in the editor and by script.
- [GIANT_SHIPS.md](GIANT_SHIPS.md) — giant ships (#3625): huge authored spaceships (up to 256 a side) that nobody can
  build and that exist only as wrecks — the template and its checks, the ship toolkit, ruin revision 3 (`crash`, `hull`),
  the planet wrecks of generation 42, the wrecks in space (placement, ship-mode decay, derived storage, the design in parts
  and single-cell updates), the client's far skin and chunk meshes, the editor, the five ships and their sounds.
- [GUARDIAN_SHIPS.md](GUARDIAN_SHIPS.md) — Guardian ships (#4433–#4438): the Guardian drone and the Guardian UFO as two ship
  types that exist only as wrecks — the hulls and the script that writes them, the `wreck` object of a ship (world rule,
  fixed origin, claim price, caches, breach size), the pools they stay out of, and where the truce, the scanner and the
  repair in space are described, and how peaceful Guardian ships keep their distance (#4675); what the ship's AI sees in
  first person (#4676).
- [CIVILIZATIONS.md](CIVILIZATIONS.md) — lost civilizations (#3649, terrain generation 43): peoples defined as data whose
  ruins exist only on their home bodies — the civilization file and the `civilization` tag, homes pinned from the seed and
  the ocean guarantee, the stamp stage, underwater sites (the `seabed` seat, the water write mode, air pockets), `prop`
  markers, discovery, Codex, VEGA and rumours, the Grand Technicians and the Labyrinth Builders, adding a civilization.
- [SPS_TOWERS.md](SPS_TOWERS.md) — the SPS guide towers (#3893): the ruins of the Service's "sky-lights" on inhabited worlds
  (terrain generation 47) — a structure kind of its own on the landmark stack, at least one per save, its record
  (console, lamps, guard post) and how a ruin is built. Also the towers' life (#3895–#3897): the relay console's
  records, the hacking chip that turns the lamps blue and shows the world's places on the map, the capsule tank and the
  sleeper, and what a story pack can name (events, predicates, guide markers).
- [GUARDIAN_GIANTS.md](GUARDIAN_GIANTS.md) — guardian giants (#3676): fallen fourteen-block machines as block bodies, a few
  of which wake as a boss — the record and its states, the tick (found, stir, wake), the rise, the fight's moves and their
  timed blows, taking damage, lying down lit, the corpse and a loot crate per fighter, the status message, the map, VEGA's
  one seam, `/giant guardian` and `/tp giant`.
- [GUARDIAN_VARIANTS.md](GUARDIAN_VARIANTS.md) — the Guardian robots' variants (#4373–#4376): sword or laser, the rare
  jetpack robot at the giant ship wrecks, the guard of the finale's core with its posts and its gate, the harmless training
  robots of the space stations — their numbers, rules, looks and how to add another kind.
- [FACTORIES_RUINS_AND_CLAIMING.md](FACTORIES_RUINS_AND_CLAIMING.md) — factories with roster-limited
  production terminals, ruins/treasure chests, and access-code claiming.
- [VOICE_CHAT.md](VOICE_CHAT.md) — push-to-talk voice chat + the tiered radio reach (planet/system/galaxy).

## Story & content

- [STORY_IMPLEMENTATION.md](STORY_IMPLEMENTATION.md) — the story engine/mechanics (beats, triggers, finale), the game
  events and conditions, and the per-player runtime of the player story packs.
- [TUTORIAL_PACK.md](TUTORIAL_PACK.md) — how a player story pack (the tutorial, side stories) is written: manifest,
  chapter and step reference, key tokens, conditions, per-player state, the tutorial world rule, validation — and the
  shipped basic training: its content, teaching verbs and UI flags, gates, the hint hold, the migration of old
  onboarding state, older clients, how to add a chapter.
- [GUIDED_PATH.md](GUIDED_PATH.md) — the guided path: `data/guided_path.json`, where a new blueprint gets its place, gifts, orders, rewards and
  VEGA's projects, the one plan of parts for menu, screen and tips, the message, and how long each story step takes.
- [CUTSCENES.md](CUTSCENES.md) — data-driven cutscenes: the `cutscenes.json` format (tiers, shots, cameras, captions,
  options), the pack bindings, validation, the wire messages, the per-player seen ledger, pacing and SP/MP rules.
- [INTRO_FILM_SET.md](INTRO_FILM_SET.md) — the landscape of the start film (#4770): the baked piece of a world, how to bake and check
  it, its place, light and cameras, and the client stage that draws it.
- [STORY_PACK_AUTHORING.md](STORY_PACK_AUTHORING.md) — **writing a story pack** (a side story, a tutorial chapter) as
  data only: folder layout, kinds and scopes, the manifest, several storylines at once, conditions, events, cutscenes,
  texts and languages, the WebGL list, validation, what still needs C#, the limits of v1 — with the pilot side story
  `side_pilot` (a test pack) as the worked example.
- [STORY_VOCABULARY.md](STORY_VOCABULARY.md) — **generated** reference tables of everything a pack may name (events,
  condition forms, world predicates, camera types, anchors, caption styles, budgets …), rendered from the code constants
  and their doc comments; `StoryVocabularyDocTests` fails when it drifts.
- [STORY_VEGA_PROTOCOL_CONCEPT.md](STORY_VEGA_PROTOCOL_CONCEPT.md) — the story's design rationale.
- [STORY_SOUNDERS.md](STORY_SOUNDERS.md) — **The Sounders' Song**, the second story (a side pack next to VEGA): canon,
  the eight chapters, the note alphabet, the per-player milestones and where each mechanic lives.
- [OTHER_SIDE.md](OTHER_SIDE.md) — **the other side**: the same world as a player state — rune gates and the crossing
  disc, what a player may do over there (the allow-list), no needs and no harm, who sees whom, the Qualis and the
  Sounders at the gates, the `OtherSideState` message, and the sound layer (sound blocks) built on it.
- [LORE_STRUCTURE.md](LORE_STRUCTURE.md) — the lore bible + content schema.
- [MUSIC_TRACKS.md](MUSIC_TRACKS.md) — music track library reference.
- [SOUND_DESIGN.md](SOUND_DESIGN.md) — sound architecture + catalogue.
- [MINIGAMES_AND_WIKI.md](MINIGAMES_AND_WIKI.md) — in-game Wiki + data-cube Arcade via the embedded browser.

## Tooling & editors

- [SHIP_TYPE_EDITOR.md](SHIP_TYPE_EDITOR.md) — the in-game ship-type editor.
- [SHIP_TRIMS.md](SHIP_TRIMS.md) — the slopes, stripes and small parts of the ready-made ships: one data file per hull laid
  over the unchanged layout, for flying ships, wrecks, the menu and the editor (#4762).
- [OPEN_COCKPIT_SHIPS.md](OPEN_COCKPIT_SHIPS.md) — ships with an open cockpit (#4784): what the hull needs, where any ship's
  pilot arrives (#4782), and which rules differ without a cabin.
- [STATION_SETTLEMENT_EDITOR.md](STATION_SETTLEMENT_EDITOR.md) — the station/settlement structure editor.
- [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) — how every built structure gets into a world: sources, ruin pass,
  placement rules, footprints, records, generator entries, user ships, layout wrecks.
- [STRUCTURE_LOOK.md](STRUCTURE_LOOK.md) — refined structures (terrain generation 64): slopes, finer edges and small parts
  laid over unchanged buildings, profiles, hand lists, ruins and proofs (#4806).
- [EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md](EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md) —
  editor output → worldgen integration + dev/test labelling.
- [PLAYER_FEEDBACK.md](PLAYER_FEEDBACK.md) — the in-game F1/F2 feedback + crash-report pipeline.
- [REPORT_HOST.md](REPORT_HOST.md) — ReportHost, the bug-report inbox the feedback pipeline uploads to.
- [PLAYTEST_TASKS.md](PLAYTEST_TASKS.md) — the "Test Pilot" page: playtest tasks fetched from the report inbox
  (changeable without a release), steps the game recognises, the closing report, badges.
- [ADMIN_MODE.md](ADMIN_MODE.md) — the in-game admin view: players and positions, event log, direct chat, reports,
  invisible jump and follow.

## Forward-looking

- [AI_MISSION_BACKEND.md](AI_MISSION_BACKEND.md) — the optional, offline-safe LLM service (design + contract).
- [WEBCLIENT_FEASIBILITY.md](WEBCLIENT_FEASIBILITY.md) — browser/WebGL client feasibility and the hosted
  Lite lane (local WebSocket/PostgreSQL play works; production hardening/deployment remains).
- [AGE_RATING_CHECKLIST.md](AGE_RATING_CHECKLIST.md) — age-rating readiness (IARC / PEGI / USK / ESRB): the
  groundwork for the first storefront questionnaire (#1226).

## Architecture Decision Records

Numbered, append-only decisions in [adr/](adr/). New significant decisions get the next number; superseded
ones are marked, not deleted.

- [0001 — Authoritative .NET server, Unity client](adr/0001-authoritative-dotnet-server.md)
- [0002 — Build everything in code, no Unity scene authoring](adr/0002-build-everything-in-code.md)
- [0003 — URP with custom unlit shaders + baked flood-fill block light](adr/0003-urp-custom-unlit-shaders-baked-lighting.md)
- [0004 — Ships and stations as void worlds](adr/0004-ship-and-stations-as-void-worlds.md)
- [0005 — Bundled single-player runs the server as a child process](adr/0005-bundled-singleplayer-child-process-server.md)
- [0006 — Torus world topology](adr/0006-torus-world-topology.md)
- [0007 — Multi-world resident instancing](adr/0007-multi-world-resident-instancing.md)
- [0008 — Optional, offline-safe LLM backend](adr/0008-optional-offline-safe-llm-backend.md)
- [0009 — Embedded browser for the in-game Wiki + Arcade](adr/0009-embedded-browser-wiki-arcade.md) — *superseded (now native UI)*
- [0010 — Velopack distribution + self-host portal](adr/0010-velopack-distribution-and-self-host-portal.md)
- [0011 — CodeQL code scanning strategy](adr/0011-codeql-security-scanning-strategy.md)
- [0012 — CalVer date-based versioning](adr/0012-calver-date-based-versioning.md)
- [0013 — The Crystal Net: a binary, visible signal network without power](adr/0013-crystal-net-binary-visible-signal-network.md)
- [0014 — Moving blocks: twin swaps, step-wise bridges and pistons, server-owned lift platforms](adr/0014-moving-blocks-twins-and-server-owned-lifts.md)
- [0015 — Unity 6.6, the Supported-release cadence, and WebGPU first in the browser](adr/0015-unity-6-6-supported-releases-and-webgpu-first.md)
- [0016 — Lava, crystals and the glowing flora light their surroundings (quietly)](adr/0016-natural-emitters-light-their-surroundings.md)
- [0017 — Endless water by class, finite still water, and falls that keep their level](adr/0017-water-classes-finite-still-water-and-bounded-falls.md)
- [0018 — Every closed room breathes: one air engine for bases and stations, doors are bulkheads](adr/0018-every-closed-room-breathes-one-air-engine.md)
- [0019 — GameServer subsystems: top-level classes behind compiler-derived host interfaces](adr/0019-gameserver-subsystems.md)
- [0020 — Seasonal festivals: the calendar sets the default, nothing can be missed](adr/0020-seasonal-festivals-calendar-sets-defaults-no-fomo.md)
- [0021 — Graphics tiers: desktop High may go beyond the browser, Potato runs on slow devices, the browser stays](adr/0021-graphics-tiers-desktop-high-potato-browser.md)
- [0022 — Credits: one currency as a number on the player, one shared market per world, values from the tech tree](adr/0022-credits-one-currency-shared-market.md)
- [0023 — Real-time indirect light on desktop High (Unity's Surface Cache GI), and the move to Unity 6.7](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md)
- [0024 — The look package: deep light and shade, own colours per world, and a look slider](adr/0024-look-package-and-look-slider.md)
- [0025 — Flying over planets happens in the real world, and a ship lands where the pilot wants](adr/0025-flying-over-planets-in-the-real-world.md)
- [0026 — World modes as one table, a story that may wait once, and a next goal for everybody](adr/0026-world-modes-story-pace-and-the-next-goal.md)
- [0027 — The guided path sorts, gives and recommends, and never locks anything](adr/0027-guided-path-sort-give-never-lock.md)
