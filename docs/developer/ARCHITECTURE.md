# Architecture — Blocks Beyond the Stars

> **Status: living architecture overview.** Last reviewed 2026-06-19, verified against the
> actual source (not just other docs). This is the high-level map; for the current Done/Open
> status see [../../TODO.md](../../TODO.md), and for the hard contributor rules see
> [../../AGENTS.md](../../AGENTS.md). Deep dives are linked from each section.

## High-level overview

Blocks Beyond the Stars is a block-based 3D space crafting game built as **two cooperating
runtimes** that share code:

- **The Unity 6 client (`client/`) is presentation and input.** It renders the voxel world,
  the ship, space, the UI and audio, and turns the player's actions into *intents*.
- **The .NET 10 server (`src/`) is the truth of the game world.** It owns the world, players,
  ships, inventory, crafting, combat, travel and persistence. It validates every intent and
  replies with authoritative *state*. No Unity runtime ever runs on the server.

This is the **golden rule** (see [../../AGENTS.md](../../AGENTS.md)): the client never decides
outcomes. The same model powers singleplayer (a child-process server on `127.0.0.1`),
LAN/self-hosting and multiplayer with one code path, and makes anti-cheat correct by
construction.

## Solution & projects

The .NET solution `BlocksBeyondTheStars.sln` holds twelve projects under `src/` plus two
xUnit test projects. `Shared`, `WorldGeneration` and `Networking` target **`netstandard2.1`** so
the *same compiled code* runs both inside Unity and on the server, and so does the Unity-free
client logic in `Client.Core`; `GameServer` and `Persistence` build a second `netstandard2.1`
flavour that the browser (WebGL) client runs as its in-process singleplayer server. Everything
else targets **`net10.0`** (the Windows launcher `net10.0-windows`).

| Project | Target | Role |
|---|---|---|
| `BlocksBeyondTheStars.Shared` | `netstandard2.1` | Data models, data-driven definitions, geometry, localization, protocol DTOs, game rules, story engine. Depends on nothing in the solution. |
| `BlocksBeyondTheStars.WorldGeneration` | `netstandard2.1` | Seed-deterministic chunk/galaxy/flora/settlement/creature generation. |
| `BlocksBeyondTheStars.Networking` | `netstandard2.1` | Transport abstraction + concrete transports, message classes, `NetCodec` registry. Refs LiteNetLib + MessagePack; WebGL uses a JSON envelope at the WebSocket edge. |
| `BlocksBeyondTheStars.Persistence` | `net10.0` + `netstandard2.1` | `IWorldRepository` + SQLite/PostgreSQL implementations, savegame paths/snapshots. Refs Microsoft.Data.Sqlite + Npgsql (`net10.0` only; the `netstandard2.1` flavour keeps the abstraction, the snapshots and the managed `MemoryWorldRepository`). |
| `BlocksBeyondTheStars.GameServer` | `net10.0` (Exe) + `netstandard2.1` | Authoritative tick loop + console host; the `netstandard2.1` library (without `Program.cs`) is the browser build's in-process server. |
| `BlocksBeyondTheStars.Client.Core` | `netstandard2.1` | Unity-free client logic (`NetworkClient` + its dispatch table, `ClientWorld`, interpolators, …), shared by the Unity player and the headless client tests. See [CLIENT_TESTING.md](CLIENT_TESTING.md). |
| `BlocksBeyondTheStars.Api` | `net10.0` (Web) | ASP.NET Core minimal-API admin/portal/distribution. |
| `BlocksBeyondTheStars.WorldHost` | `net10.0` (Web) | Hosted-worlds control plane: accounts, world registry, wake-on-demand and join tokens for one container per world, the public portal. See [HOSTED_WORLDS.md](HOSTED_WORLDS.md). |
| `BlocksBeyondTheStars.ReportHost` | `net10.0` (Web) | The bug-report inbox for F1 feedback and crash reports. See [REPORT_HOST.md](REPORT_HOST.md). |
| `BlocksBeyondTheStars.Tools` | `net10.0` (Exe) | Backup/export/debug CLI. |
| `BlocksBeyondTheStars.Launcher` | `net10.0-windows` | WinForms + Velopack instant-splash launcher that starts the Unity exe. |
| `BlocksBeyondTheStars.Launcher.Console` | `net10.0` (Exe) | Cross-platform console launcher for Linux (SkiaSharp splash, Velopack). See [LINUX_PORT.md](LINUX_PORT.md). |
| `tests/BlocksBeyondTheStars.Tests` | `net10.0` | xUnit tests across all server-side projects. |
| `tests/BlocksBeyondTheStars.Client.Tests` | `net10.0` | Headless client ↔ server tests: the real `NetworkClient` against the real in-process `GameServer`. |

**Dependency direction (no cycles)** — verified from the `.csproj` `ProjectReference`s:

```
                 Shared  ◄───────────────────────────────────────────────┐
                  ▲  ▲  ▲                                                  │
                  │  │  └──────────────┐                                   │
   WorldGeneration│  │ Networking      │ Persistence                      │
                  ▲  ▲                 ▲                                   │
                  │  │                 │                                   │
                  └──┴───── GameServer ┴───────────────                    │
                                  ▲                                        │
                                  │ (tests only)                          │
            Api ──► Shared, Persistence                                    │
            Tools ──► Shared, Persistence, WorldGeneration ───────────────┘
            Client.Core ──► Shared, Networking, WorldGeneration
            WorldHost, ReportHost ──► Shared
            Launcher ──► (no solution refs; Velopack only)
            Launcher.Console ──► (no solution refs; Velopack + SkiaSharp)
```

`Shared` is the universal leaf. `WorldGeneration`, `Persistence` and `Networking` each depend
only on `Shared`. `GameServer` composes all four. The Unity client consumes the
`netstandard2.1` DLLs (`Shared`, `WorldGeneration`, `Networking`, `Client.Core`, and the
library flavours of `Persistence` + `GameServer`, which `scripts/sync-client-libs.ps1` copies into
`Plugins/`) — keeping those projects netstandard-clean is mandatory (records/`init` work there via
the `IsExternalInit` polyfill in `Shared/Compatibility`).

## Server runtime

`GameServer` is one `sealed partial class`: the core in `GameServer.cs` plus more than 200
`GameServer*.cs` feature partials. A feature slice with state of its own lives in a top-level
**subsystem class** instead (`CrewSystem`, `BioLabSystem`, `EquipmentSystem`, `MarkerSystem`,
`JournalSystem`, `TemperatureSystem`, `TutorialSystem`, `VehicleSystem`, `NpcWorkSystem`, … — the
`*System.cs` files of the project): it reaches the server only through its own host interface on
top of the shared `IServerHost`, its old `GameServerX.cs` file shrank to a facade that keeps every
name the other partials, the dispatch table, the tick schedule and the tests call (including the
`*ForTest` seams), and `GameServer.Systems.cs` holds them and builds them near the end of the
constructor (`ConstructSystems`, right before the tick schedules). The shape and the recipe are in
[ADR 0019](adr/0019-gameserver-subsystems.md) and
[DEVELOPER.md § Extracting a GameServer subsystem](DEVELOPER.md#extracting-a-gameserver-subsystem).
It is **single-threaded and tick-driven** by design (`GameServer.Run` / `GameServer.Tick`).

- **Host** — `GameServer/Program.cs` loads `config/server.json` (with `BBS_*` environment and CLI
  overrides such as the client's `--port/--saves/--data/--usercontent`; every option is one row of
  `ServerConfigOptions.All`), loads data-driven content, opens the configured repository, builds
  the transport, then `Start()` + `Run()`. `Ctrl-C` only *requests* a stop; the run loop drains and
  saves on the tick thread so a save never races a live tick.
- **Tick loop** — `Run()` sleeps to a configured `TickRate`. Each `Tick(dt)` polls the
  transport, ticks each *occupied* world with an "active world cursor" set (environment, fauna,
  enemies, presence, fluids, fire, …), and periodically autosaves. A "ship cursor" + "world
  cursor" select the player currently being served, so per-player ship/world state resolves
  through forwarding properties. **The order of the guarded tick systems is one table**,
  `GameServerTickSchedule.cs`, in four phases: `Held` (a paused world — only moderation,
  maintenance, the hosted lifecycle and spectator streaming run), `PreWorld`, `PerWorld` (once per
  occupied world, with the cursor set) and `PostWorld`, each an ordered list of named steps. The
  step names are the tick-timing and tick-fault bucket names, so they stay stable; a new system is
  one entry at the position it should run (`TickScheduleTests` pins the anchors, not the full order).
- **A cooldown the client paces needs a slack on the server** — the client lets an action through once its own
  cooldown has run out and shows it; the server reads intents once per tick (15 a second by default) and its clock
  moves once per tick, so two actions sent one cooldown apart can be read up to a tick closer together. Checked
  exactly, the second is dropped although the player saw it. So the server accepts an action a little early and counts
  the next cooldown from the time the action was DUE (`Math.Max(now, readyAt) + cooldown`), which keeps the rate over
  time at one per cooldown: a hand weapon's swing (`MeleeRules.WeaponJitterToleranceSeconds`, `WeaponSwingDue`,
  `NextWeaponSwingAt`, #4526), the held beam (`BeamWeaponRules.JitterToleranceSeconds`), the Guardian speeder's laser
  (`VehicleWeaponRules.CooldownSlack`, #4523) and the pulse of a shaping gadget over there
  (`OtherSideRules.ShapeJitterToleranceSeconds`). The bare hand has the slack too but counts from the punch
  (`MeleeRules.FistJitterToleranceSeconds`, #2280). A new cooldown of this kind takes the same two lines.
- **Sessions** — `PlayerSession` holds a connection's player and its core flags; the RAM-only
  bookkeeping of the subsystems is grouped into components (`session.Story`, `session.Npc`,
  `session.Streaming`, `session.Hazards`, … — one `PlayerSession<Group>.cs` each), never persisted.
- **Admin commands** — `GameServerAdminCommands.cs`: one table of verbs (`AdminCommandTable`), each
  behind one of three gates checked in order: the role (world admin, fleet admin, or a base owner
  asking `/basewalls`), then the fleet admin for `/spectate` and `/goto`, then the world's cheat
  rule for the cheat commands. A new command is one table line (plus a method when its body is more
  than one call) and its verb and gate in `AdminCommandGateTests`, which pins every verb's gate.
- **Block placement** — `GameServerPlacement.cs`: `HandlePlace` resolves the intent, then walks the
  ordered, named `PlacementRules`; the first rule that refuses wins and sends the one
  `ActionRejected` "place", so a refused placement costs nothing. Only then is the item paid for and
  the effect steps (cell writes, flora, block-kind hooks, Crystal Net and rail graph, broadcast,
  devices) run in a fixed order. `PlacementRuleOrderTests` pins the rule order. The first two rules are the
  build-height band and the reach (#3199): no rule may read the world before them, because reading a far cell
  loads or generates its chunk — mining (`HandleMine`) checks the reach right after the height guard for the same
  reason.
- **Networking** — `Networking/Transport/` defines `IServerTransport`/`IClientTransport`
  carrying raw `NetCodec`-encoded payloads; events fire during `Poll()` so the server stays
  single-threaded. Concrete transports: `LiteNetLibTransport` (UDP, native clients),
  `WebSocketServerTransport` (browser clients, same gameplay port), `LoopbackTransport`
  (in-process), and `CompositeServerTransport` (runs UDP + WebSocket together). UDP is the
  default; WebSocket is opt-in (`EnableWebSocket`). Browser clients use the JSON `NetCodec`
  envelope at this edge; native clients keep MessagePack.
- **Persistence** — `IWorldRepository` behind `WorldRepositoryFactory`. SQLite
  (`SqliteWorldRepository`, WAL mode, `synchronous=NORMAL`) is the portable default for local,
  singleplayer and self-hosted worlds; PostgreSQL (`PostgreSqlWorldRepository`) is an opt-in hosted
  backend selected by `databaseProvider` / `BBS_DATABASE_PROVIDER=postgresql` plus a connection string.
  The two share one abstract base, `SqlWorldRepository` (#4296, partial files by area, on
  `DbConnection`/`DbCommand`): every statement both dialects accept is written once there with `@`
  parameters, behind a few dialect hooks (binary parameter, inserted id, upsert-or-ignore, flush, backup
  writer); each backend keeps its schema creation, its backups (SQLite `VACUUM INTO`, PostgreSQL a JSON
  table dump), closing, and — SQLite — prepared commands for the hot paths (`SetBlock`, `LoadChunkEdits`,
  the fluid/fire/sound cells, the far-tile column query) as overrides of the plain base versions. The
  browser's `MemoryWorldRepository` stands apart (netstandard2.1, no SQL). Both backends store world
  metadata, **only player block-edit deltas** (`block_edit`, keyed by planet+xyz with
  tint/glow/shape), player/ship JSON blobs, containers, doors, beacons, beams, bases,
  alliances, story state, space structures + their per-cell edits, location statuses and
  player/admin missions. `RunInTransaction` batches bursty writes into one commit; autosave +
  backups via `CreateBackup`. See [SELF_HOSTING.md](SELF_HOSTING.md).
- **WorldGen** — `WorldGeneration/WorldGenerator.cs` (+ its `WorldGenerator.*.cs` partials, one per
  seam: relief, landmarks, overhangs, underground, craters, calibration, fluids, columns, stamps, biomes,
  flora — #1644; regimes + the generation-1 relief rolls — #1645; the chunk fill stages that
  `Generate` calls, in `WorldGenerator.ChunkFill.cs` — #2892) is **seed-deterministic**: given a seed,
  `PlanetType` and `ChunkCoord` it always yields the same blocks, so the procedural baseline is
  never stored. `UniverseGenerator` builds the galaxy of systems/bodies from the seed; flora,
  settlements, stations, creatures, wrecks and landing-pad flattening are all deterministic
  too. World circumference varies per body (asteroid/moon/planet) and drives noise + longitude
  wrap. See [MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md).
- **Chunk residency** — `ServerWorld` caches chunks; `GetBlock`/`SetBlock` load or generate on demand, while the
  `…IfLoaded` reads (base walls and air, NPC paths, drones, fluids, the Crystal Net, drills) never load and read an
  unloaded chunk as air/unknown. What is resident is decided in three places:
  - *Streaming* (`StreamChunks`): each player gets a disc of view distance + 1 chunks; within
    `nearColumnRadiusChunks` (default 4, Chebyshev) the full vertical column streams (3 chunks down,
    `nearColumnChunksUp` = 3 up), farther out only the band around the terrain surface (`FarColumnBand`). That near
    column is the guaranteed radius of every loaded-only reader (#3208). Tall things lift a column's span to their top:
    text tablets, landmarks and wrecks (`WithStructureTop`) and, since #3859, tall flora — giant and ordinary trees
    (`GameServerFloraStream`, from `WorldGenerator.TallFloraTopInSquare`, capped by the sent-set sphere) — so a tree in
    the distance is not cut off flat.
  - *Sweep* (`SweepFarChunks`, every 10 s per occupied world): evicts every chunk farther than the widest view + 4
    from all players on the body (wrapped 3D chunk distance), and prunes each session's sent-set by its own distance.
  - *Anchors* (`GameServerChunkAnchors.cs`, #3211): while at least one player is on the body, the chunks holding Crystal
    Net cells and lift shafts, then the chunks with player edits inside each base's reach (read once per base with
    `ListPlayerEditedChunks`, then kept current from the players' edits — `GameServerChunkAnchorsBases.cs`; nearest the
    core first), stay resident wherever they are — up to `maxAnchoredChunks` per world,
    whole networks smallest first. Recomputed at the sweep's pace; missing ones load a few per tick. A body nobody is on
    loads and ticks nothing (machines catch up on return, `GameServerCrystalCatchUp.cs`).
  Knobs and costs: [SELF_HOSTING.md](SELF_HOSTING.md).
- **API** — `Api/Program.cs` is a minimal ASP.NET Core app over a server install dir, bound to
  localhost/LAN by default. `X-Admin-Password` gate on `/api/*`. Routes: `/` + `/api/*` admin
  dashboard (status/config/backups/logs/missions/content-pack), `/portal` landing page,
  `/download` (newest `*Setup.exe`, range-resumable), `/play` (future WebGL), `/updates`
  (Velopack auto-update feed). See [SELF_HOSTING.md](SELF_HOSTING.md).

## Client runtime

The Unity client lives in `client/Assets/BlocksBeyondTheStars/`. Key wiring (all under
`Scripts/`; the Unity-free logic underneath — `NetworkClient`, `ClientWorld`, the interpolators — is
the `Client.Core` assembly, see [CLIENT_TESTING.md](CLIENT_TESTING.md)):

- **`AppShell.cs`** — front-end state machine (splash → menu → settings → save-select →
  loading → in-game); owns `ClientSettings` + `Localizer` and the `LocalServerLauncher`.
- **`WorldRig.cs`** — code-only scene builder that constructs the in-game rig: server link +
  `GameBootstrap`, first-person player, HUD, post FX, views; tears down on return to menu.
  The views other components look up (HUD, VEGA's panel, cutscene director, doors, …) are registered
  in `GameBootstrap.Views` (`RigViews`, one entry per view, null until the view exists and again once
  it is destroyed); components reach them through `Game.Views.X`, not static singletons. The modal
  in-world panels register themselves in `GameBootstrap.Context` when WorldRig sets their `Game`
  (see [UI_PANELS.md](UI_PANELS.md)). The only `Instance` singletons left are the services
  `ClientAudio`, `FxKit`, `ScreenLabelLayer` and `UrpScenePost` (the latter also lives in the menu
  shell).
- **`GameBootstrap.cs`** — creates the `NetworkClient`, loads `GameContent` from
  StreamingAssets, builds the procedural `BlockTextureAtlas`, and subscribes to all server
  events. It is a partial class: `GameBootstrap.cs` keeps the shared fields, `Start`, `Update`,
  `OnWorldReset` and `OnDestroy`, and each concern is a `GameBootstrap.<Concern>.cs` file (chunk
  streaming, player state, environment, stations, structures, entities, space, knowledge, story,
  messages, menus, plus the chunk pipeline). `Start` subscribes through the `Wire*()` methods
  (`WireSession` and `WireContent` in the core file, `WireChunkStreaming`, `WirePlayerState`, … in
  the concern files) in a fixed order before it connects; `Update` polls the network, advances the
  clocks and ends with `TickSkyScan`, `TickConnect`, `TickChunkStreaming` and `DrawChunkDetail`, in that order. It also
  holds the rig's two registries, `Context` (`ClientContext`, the modal panels) and `Views`
  (`RigViews`, the other views). The story state is the Unity-free `StoryClientState` in Client.Core
  (#2933: the story progress, the Story Log, the Journal's stories, objectives and badge, the VEGA
  log; tested in `Client.Tests/StoryClientStateTests`), like `BioClientState` for the bio lab:
  `GameBootstrap.Story.cs` holds one as a field initializer, forwards its members under their old
  names and passes the content to each handler. Five more slices follow the same shape (#4320, each tested in
  `Client.Tests/<Name>Tests`): `PlayerClientState` (`GameBootstrap.PlayerState.cs`: vitals, inventory, blueprints,
  the pickup feed and the research toasts), `KnowledgeClientState` (`.Knowledge.cs`: star map, markers, scans),
  `SpaceClientState` (`.Space.cs`: the flight state, the ship designs, the queued warp flashes),
  `EntityClientState` (`.Entities.cs`: enemies, creatures, NPCs) and `StructureClientState` (`.Structures.cs`:
  containers, beacons, lifts, bases, speeders, rails, the ride). What touches the rest of the client (the status
  line, views, sound, `Vector3` poses) stays in the partial. Two extractions were dropped by decision (#2929): the station
  affordances stay a partial (two short handlers whose events have no subscriber), and so does the
  chunk pipeline (Unity-bound, reads host state throughout, WorldRig sets its `FarView` before
  `Start`, and the player and the far terrain query it from their own updates).
- **`PlayerController.cs`** — the first-person controller (walk, look, mine and place as intents).
  `PlayerController.cs` keeps the wiring, the shared body state, `Update` (the on-foot key polls) and
  the spawn gate; each concern (movement, footing, climbing, rope, glider, aim, placement, interaction,
  stations, combat, gear, scanner, rest, view) is a `PlayerController.<Concern>.cs` partial. Driving a
  speeder or boat (`PlayerVehicleDrive`) and riding the monorail (`PlayerTrainRider`) are sibling
  components the controller adds in `Awake` and calls at the old call sites; the screenshot/clip pose
  search (`PlayerCapture`) is added on first use through `PlayerController.Capture`, so normal play
  never creates it. The existing movement gear stays in partials, not components, by decision (#2929): its
  testable rules already live in Client.Core (`RopeRig`, `ClimbGrip`, `ClimbProbe`, `BodyStamina`, `SprintState`) and Shared
  (`SuitEquipment`) with tests, and the step order inside `Move()` (pull-up, rope before wall climb,
  the glide-refusal latch, the fall-start reset, then jetpack and glider) is behaviour. A *new* ability with state of
  its own starts as a sibling class like `PlayerVehicleDrive` instead (#4319, guarded by the client class-state
  ratchet; see [DEVELOPER.md](DEVELOPER.md) § "Starting a new client feature as its own class"). The glider's state
  (the wing, the fall's start height, the refusal latch) is such a class, `PlayerGlide`, and so are the boots that jump
  (`PlayerGravBoots`, [GAME_FEEL.md](GAME_FEEL.md) §1.1); the steps stay in `Move()`. The rocket hang glider (#4919) is
  `RocketFlight` beside them, with its rule in Client.Core (`RocketGlide`).
- **Walking on where the ground has not arrived** (#4911) — `StandInGround` in Client.Core is the rule, `PlayerStandIn` its
  client side, one instance for the walk, the frame behind a menu and the speeder. There is no barrier and no full stop, by
  decision: one must be able to walk round a whole world.
  - *Missing* means the chunk under the feet never had its collision (`GameBootstrap.GroundKnownAt`), not "is not ready this
    moment"; a chunk being rebuilt keeps its old collision. A chunk whose blocks are here is read by its blocks.
  - On the surface the floor is the natural land from the seed (`FarTerrainSource.StandHeight`, wrapped at the seam); below it,
    or without a map of the land, the height is kept. The closed top of the chunk below a missing one is no ground.
  - `Begin` opens the movement frame (it answers what `isGrounded` is for, and puts the body onto a chunk that has arrived),
    `Limit` closes it, last before `CharacterController.Move`: it slows the walk and ends a fall exactly on the floor at any
    frame rate. What it let through is `Share`: a glide takes it out of the body's real speed (`GlideMomentum`) before it looks
    for a wall, or it would nearly stop low over missing ground. Water, ladders, walls, the rope's winch, flight, trains, zero-g and a deck or lift under the feet switch it off.
  - **`PlayerStandIn.LandingIsReal`** is false for a touch-down on the stand-in floor and for the first one on real ground after
    it. Everything a landing does to the player (fall damage, a bounce) asks it. While `Missing`, the
    rescue from solid blocks does not fire and no place is remembered as safe ground.
  - Off a bridge or a roof that may go on in the missing chunk, the body is let down to the land at 6 blocks/s and put back up
    when the chunk shows that it does.
  - The server is not told, and its rescue from solid rock (`TickVoidRescue`) must not take a carried body for a sealed-in one.
    `GroundArrival` (one per session) holds it back at a place the client itself reported while a chunk round the body was not
    sent or went out less than 10 s ago ("sent" is not "has its collision"), and for a body that still walks through the rock
    after that — for 30 s at most. A body that stands still is freed after 30 s whatever the chunks say; one the server put
    there (a respawn, a beam) and one that falls (`IsFalling`, more than 8 blocks/s) at once.
- **The per-frame `Update` methods** (#4297) of `PlayerController`, `SpaceView` (`UpdateCruise` at the helm),
  `CreatureView` and `AppShell` read top to bottom as a list of named private steps in the same file — same order,
  same early returns, no new components. A step that may end the frame returns `bool` (true = the frame ends) or a
  small enum (`StepTrain`'s `TrainStep`); the caller keeps the `return`. Frame order is behaviour (#2929): which mode
  owns the frame, which key wins, and the fixed points before the first early return stay where they were. The
  decisions inside those steps live in Client.Core with tests: `SpawnSettleGate` (the spawn settle/reveal gate),
  `ControlFreeze` (the UI that freezes the controls), `PadListWait` (the pad chooser's 8 s + 22 s), `SpaceKeepOut`
  (the sphere shells and the station search, shared by the helm and the spacewalk), `CruiseInteractRules.VisitFlags`,
  `WhatsNewAutoOpen`, `InGameCancel` (the in-game Esc priority) and `LocalServerLaunchWatch`. Two parts stay inline on
  purpose: the middle of `CreatureView.Update` (motion, alert, attack and shape change interleave per creature) and
  the in-game bail-outs and focus latches of `AppShell.Update`.
- **Voxels** — `ChunkMesher.cs` builds per-chunk meshes with face culling, opaque/transparent
  submeshes, per-voxel tint/glow flood-fill (TEXCOORD3) and non-cube block shapes, plus a
  separate collision mesh. Its build loop (`BuildGeometry`) keeps the hot core — the per-cell attributes, cross
  plants, crown cells and the cube faces — and hands the rare cell kinds (bred plants, ladders, solid plants, shaped
  blocks, device and terrain forms, spires, vents) to static methods in `ChunkMesher.CellKinds.cs` and its feature
  partials; what the cells share (light, ambient occlusion, the water rules, the preset snapshot read once per build —
  #4298, #4304) is a reused per-thread context (`ChunkMesher.BuildContext.cs`, with the Unity-free `OccluderWindow`,
  `FaceCorners` and `WaterCells` in `Client.Core`). EditMode checksums pin its output on every tier
  ([CLIENT_TESTING.md](CLIENT_TESTING.md)). `BlockTextureAtlas.cs` paints a 32×32-tile atlas (+ derived normal
  map) entirely in code (the per-block looks are the `CodeTiles` table in
  `BlockTextureAtlas.CodeTiles.cs`; how the slots are shared out between block ids, extra tiles,
  animation strips and derived tiles is `AtlasBands` in `Client.Core`); `ClientWorld` (`Client.Core`)
  caches received chunks read-only.
- **Threads** — the desktop client keeps the heavy chunk work off the main thread; the browser build has
  no C# threads, so every item below has an inline path with a millisecond budget per frame there
  (`GameBootstrap.ChunkPipeline.cs`, #1819), chosen at run time, not by `#if`.
  - *Chunk geometry*: the mesher builds on the thread pool. How many builds are **in flight** follows the
    machine's logical processors (`ChunkBuildBudget` in Client.Core, #4045: four to eight) — not a count per
    frame, which tied the throughput to the frame rate. The main thread only copies the chunk and its
    neighbourhood for a dispatch and uploads the finished mesh, both within a time budget per frame; the
    upload budget grows with the frame time (3 ms at 60 fps, 5 ms at 30 fps, at most 8 ms). Behind the
    loading veil (`WorldReady` false) nobody sees a frame, so more builds are in flight (up to twelve) and
    the budgets are wide (10 ms of uploads) — the veil lifts when the view around the player is meshed.
  - *Collider cooks* (`Physics.BakeMesh`) run on the thread pool, and only for chunks within collider range. A rebuild with the
    same collision geometry lets the running cook go on (`ColliderHandover` in Client.Core, #4911).
  - *Far terrain*: one to three sampling threads by the machine (`FarPatchWorkers`, #4048), each with a
    generator of its own; the mesh of a sampled patch is built on the main thread within a frame budget.
  - *Planet map bakes* and the hull silhouettes of other ships run as tasks.
  - *The detail pass* (`GameBootstrap.Detail.cs`, #4046) is main-thread work by nature — it hands instanced
    draws to the engine — so it is kept small instead: one walk per frame over the chunks that carry tufts,
    meadow, grass clumps, plant bodies or crown clusters, and only chunks inside a drawer's reach call it.
    None of the five drawers has an `Update()` of its own. What was left was the hand-over itself (about
    2.6 ms per frame on High with 130 chunks in reach): every instanced call copied its matrices and
    per-instance values to the engine. On the desktop that data now stays on the graphics card (#4046 part b,
    `GpuInstances.cs`, `Shaders/GpuInstances.hlsl`): a batch uploads it once per chunk build into a structured
    buffer and a frame names the buffer (`Graphics.RenderMeshPrimitives`, the shaders' procedural instancing
    variant), which halves the pass. The arrays stay as the fallback. Skipping chunks outside the camera's
    view was measured and dropped — 4 % — because crowns and plants beside the player still cast into the view.
  - *The far view's column mask* is rebuilt four times a second on the main thread (the browser's only one);
    it remembers each column's sampled surface instead of asking the generator again (#4052).
  - The singleplayer server is a process of its own with two to four chunk-generation threads
    (`BundledServerWorkers`, #3581).

  Where the time goes is measured, not assumed: PerfProbe reports the build time per chunk, the main
  thread's chunk and detail pass, the receive path and the fill time ([CLIENT_TESTING.md](CLIENT_TESTING.md)).
  One thing was measured and left alone (#4047): decoding and storing a chunk payload costs the main
  thread about 0.2 ms per frame while a view streams in, of which the envelope's decode is a tenth — not
  worth a second thread on the receive path and its ordering rule (a block edit must not overtake the
  chunk it patches). And one rule for code that runs per column or per chunk: a lookup with a cached hit
  path must not capture its parameters in a lambda in the same method — the compiler builds the object
  that holds a captured parameter at the method's start, so the hit path allocates too. The world
  generator's calibration lookup did (28 000 allocations a second on the client's main thread, #4052);
  its miss path is a method of its own now, and `FarTerrainAllocationTests` pins "a warm sample allocates
  nothing".
- **UI** — **uGUI / Canvas-based** (a procedural sci-fi toolkit in `UiKit.cs`, not raw IMGUI):
  `HudUi`, `UiMainMenu`, `UiSettings`, `UiSaveSelect`, `UiLoading`, the in-game editors,
  `CraftingTechShipUI`, `ChatUi`, `ScreenLabelLayer` (nameplates). The big screens are partial
  classes split by concern: `HudUi.cs` composes the HUD and each widget is a `HudUi.<Widget>.cs`
  file (hotbar, vitals, compass, toasts, scan panel, …; the toast's timing and box
  rules are the pure `HudToastPolicy` and `StatusToastLayout` in Client.Core). The existing widgets stay partials by decision (#2929): when a HUD rule needs a test,
  extract the *rule* into a pure class (like `HudToastPolicy`, `DamageFeedback` or `HitDirection`
  in Client.Core); widget classes are reopened only when a second consumer needs a widget as an
  object. A *new* widget with state of its own no longer joins `HudUi` as one more partial: it starts as a class of
  its own (#4319, the client class-state ratchet). `CraftingTechShipUI.cs` is the screen's shell with one
  `CraftingTechShipUI.<Part>.cs` file per tab or page plus the shared `.Recipes`, `.Stations` and
  `.Scaffolding` parts. `ChatUi.cs` holds the chat history, the network events and the slash commands;
  `ChatUi.Lane.cs` is the compact lane of incoming lines at the left edge and `ChatUi.Window.cs` /
  `.WindowView.cs` the big centred window the chat opens into (#3264) — its place among VEGA, the HUD columns
  and the on-screen keyboard is the pure `ChatWindowLayout` and its history slicing `ChatScrollback`, both in
  Client.Core. `UiMainMenu.Build` is a short orchestrator over a private `Builder` with one
  `Build*` method per block of the menu, called in draw order — the order is behaviour (the boot
  stagger, raycasts and gamepad focus follow the hierarchy), pinned by
  `MainMenuHierarchyEditModeTests`; the native Official-worlds tab of the Multiplayer screen (`UiMultiplayer`,
  `ShellPhase.Multiplayer`, #3665) is the partial class `UiOfficialWorlds` (`UiOfficialWorlds.cs` + `.Rules`, `.Account`,
  `.Worlds`, `.Views`). Every menu screen follows the menu template of [UI_LAYOUT.md](UI_LAYOUT.md). New screens
  use the shared builders instead of copying them: `UiKit`
  (`AddScrollViewport`, `MeasureHeight`, `AddCenteredPanel`, `AddStretchChild`, `Tr`), and for the
  free-fly editor scenes the static `EditorSceneKit` / `EditorPaletteKit` (camera, floor, cell picking,
  right panel, palette panel, `Slug`, …); the form and tool-look editors share the `LayerCanvasEditor`
  base; modal in-world panels derive from `UiPanel` and are looked up through `GameBootstrap.Context`
  (see [UI_PANELS.md](UI_PANELS.md)), the rig's other views through `GameBootstrap.Views`. See
  [UI_AND_RENDER_CONCEPT.md](UI_AND_RENDER_CONCEPT.md).
- **`SpaceView.cs`** — the free-flight space scene and the **"ship as a place" model**: the own
  ship is a client-side voxel grid you can pilot, EVA, walk and rebuild; parked ships render via
  `LandedShipView` (not part of the world block grid). `SpaceView.cs` keeps the enter/exit and
  per-frame shell; the rest is split into `SpaceView.<Concern>.cs` partials (`Flight`, `Docking`,
  `Combat`, `Eva`, `Scene`, `Hud`, `LandMap`, `Models`, …). Five concerns with state of their own are sibling
  classes instead (#4321): `SpaceFlightAudio` (the flight sounds), `SpaceEngineFx` (flame, trail, boost look),
  `SpaceEscortCruisers` (the escort cruisers and their model — drawn by `EscortCruiserHullView` —, also the Codex portrait), `SpaceScanner` (the ship
  scanner) and `SpaceTargetLock` (the flight target lock). Each holds a back-reference to the view, is created on
  first use and is called at the statement where the view called its old partial — none has an `Update` of its
  own, so the frame order is unchanged. See [STATION_AS_LOCATION.md](STATION_AS_LOCATION.md).
- **Presence & A/V** — `RemotePlayers.cs` interpolates other players (`RemoteEntityInterpolator`);
  `CreatureView.cs`, `NpcView.cs` and `WorldEntities.cs` draw animals, NPCs, machines and bandits from buffered
  server-clock snapshots along Hermite curves (`MotionInterpolator`, see [ENTITY_MOTION.md](ENTITY_MOTION.md));
  `ClientAudio.cs`/`ClientMusic.cs` route SFX + context music.
- **Rendering** — **URP with custom unlit shaders** in `Shaders/` (`BlockAtlas[.Transparent]`,
  `Starfield`, `Nebula`, `Atmosphere`, `SkyBodyPhase`, `HeatHaze`, `Visor`, post-process
  passes). The block shaders bypass the standard light loop; the URP asset has the opaque +
  depth textures enabled for screen-space effects. See [UI_AND_RENDER_CONCEPT.md](UI_AND_RENDER_CONCEPT.md)
  and [ADVANCED_GRAPHICS.md](ADVANCED_GRAPHICS.md).
- **Hosting (Option A)** — `LocalServerLauncher.cs` starts the bundled server exe from
  `StreamingAssets/server/` as a child process, with the same CLI args used in dedicated hosting:
  bound to loopback (`--bind 127.0.0.1`) for one player, to every interface for a hosted world
  ([WINDOWS_FIREWALL.md](WINDOWS_FIREWALL.md)). Singleplayer and multiplayer run the *exact same*
  authoritative server.

For the client packaging/shell + asset pipeline see
[CLIENT_SHELL_AND_ASSETS.md](CLIENT_SHELL_AND_ASSETS.md) and [DEVELOPER.md](DEVELOPER.md).

## Shared data model & data-driven content

Content is **data-driven** (rule 3 in AGENTS.md): blocks, items, recipes, blueprints, ships,
ship modules, planets, missions and station/settlement templates live in `data/*.json`, not in
logic. `Shared/Content/ContentLoader.cs` loads + validates them into `GameContent`; adding
content should not require touching game logic. `GameContent.cs` holds the registry (block ids,
lookups, the locale tables and the setters the loader fills); the cross-reference checks are in
`GameContent.Validation.cs`, the station/settlement template pools, kits and weighted picks in
`StructureCatalog.cs` and the craft-depth graph behind the craft-list order in `CraftingGraph.cs`
(`GameContent` keeps forwarding members for both). User-authored structure templates dropped under
a `usercontent/` dir by the in-game editors are merged into the pools automatically.

In-game text is **never hardcoded**: it uses localization keys resolved against
`data/locales/*.json` (`Shared/Localization`, English fallback per missing key). `en.json` +
`de.json` are the mandatory pair every new key must land in; the twelve community languages (`fr`,
`es`, `it`, `pt`, `pl`, `tr`, `nl`, `ru`, `uk`, `ja`, `ko`, `zh`) are translated incrementally and may
trail the pair by the newest keys, which read in English until they are translated (see
[TRANSLATION_GUIDE.md](TRANSLATION_GUIDE.md)). All docs/code comments are English.

## Networking protocol (intents → state)

`Networking/NetCodec.cs` is a stable **tag↔type registry**. Native payloads are a one-byte
message-type tag followed by a MessagePack *contractless* body (no serialization attributes,
compact wire format). Browser WebSocket payloads use a reserved JSON envelope tag whose body
contains the same registered message tag plus JSON. Ids are append-only and never reused; a
message class that isn't `Register()`'d silently fails to send.

- **Client → server = intents** (tags 1+): `JoinRequest`, `MoveIntent`, `MineBlockIntent`,
  `PlaceBlockIntent`, `CraftIntent`, `DockRequestIntent`, `TravelIntent`, `FireWeaponIntent`, …
- **Server → client = state** (tags 50+): `JoinAccepted`, `ChunkDataMessage`, `BlockChanged`,
  `InventoryUpdate`, `PlayerStateUpdate`, `CraftResult`, `ActionRejected`, …

`GameServer.OnPayload` decodes, rejects gameplay intents before join, sets the world+ship
cursor to the sender, and dispatches inside a try/catch so one bad handler can't take down the
single-threaded tick. `Dispatch` runs the observer, pause and guest gates, then looks the intent's
exact type up in one registry — `GameServerDispatch.cs`, one `On<T>` line per handled intent; the
client mirrors it in `Client.Core/NetworkClientDispatch.cs` (server message → typed event). A new
message is one `On<T>` line there; `IntentDispatchRegistryTests` / `ClientDispatchRegistryTests` pin
the number of handled types, check that each is a `NetCodec`-registered, sealed message, and that
every registered message is handled by exactly one side (apart from voice and `JoinRequest`, which
`OnPayload` answers before dispatch).
**World = seed + parameters + deltas**: clients receive generated chunks
plus persisted edits, never the full natural world.

**The world stream has a channel of its own** (#1534, protocol v5): chunks and block changes travel beside everything
else, so a journey's first ground can arrive before the `WorldReset` that announces its world, and the last ground of the
world just left after it. Each such message carries its world's number, and `Client.Core/WorldStreamOrder.cs` sorts them.
The number belongs to the *place*: on a journey A → B → A early ground of the second visit looks like a leftover of the
first (#4670 — it was thrown away, the server had it booked as sent, and a square hole stayed beside the landing pad). So
both are parked, and the stream's own order decides: the first message of B proves that everything parked before it is a
leftover; whatever is parked later waits for its announcement. Pieces are handed on in the order the server sent them,
so an old piece never replaces a newer one. The buffer holds 512 messages (oldest out first). Entities, doors and the
other per-world lists travel on the same channel as the `WorldReset` and need none of this; a far-terrain tile of another
world is dropped, because the client asks for it again.

## Multi-world & instancing

`WorldManager` + `LoadedWorld` let several voxel worlds be resident at once — one per occupied
celestial body — each with isolated runtime state (fauna, enemies, NPCs, flora, fluids, fire,
containers, stamped structures, landing pads). The tick iterates *occupied* worlds with an
active-world cursor; with a single player it collapses to one world and behaves like a flat
tick. Space "instances" are keyed by location and tick separately (`TickSpace`). See
[MULTIWORLD_AND_SYSTEM_FLIGHT.md](MULTIWORLD_AND_SYSTEM_FLIGHT.md).

## Self-hosting & multiplayer topology

One binary serves every topology:

- **Singleplayer** — client spawns the bundled server on `127.0.0.1` via
  `LocalServerLauncher`; stops it on exit.
- **LAN / dedicated** — run `BlocksBeyondTheStars.GameServer` directly (Windows, Linux x64,
  Linux ARM64 — no rendering/physics on the server). Optional WebSocket
  gateway on the gameplay port for browser clients. `BlocksBeyondTheStars.Api` provides admin +
  the client download/update feed.

Details: [SELF_HOSTING.md](SELF_HOSTING.md). Browser/WebGL feasibility:
[WEBCLIENT_FEASIBILITY.md](WEBCLIENT_FEASIBILITY.md).

## AI backend (optional)

`ai-backend/` is a **separate, optional** Python LLM service for mission generation and NPC/
ship flavour text. The C# server stays authoritative: `IAiMissionProvider` selects
`HttpAiMissionProvider` only when `AiLevel != Off`, otherwise a deterministic template/null
provider — so the game runs fully offline. Whatever the service returns is validated + clamped
by the server. See [AI_MISSION_BACKEND.md](AI_MISSION_BACKEND.md) and
[../../ai-backend/README.md](../../ai-backend/README.md).

## Key invariants / golden rules

1. **Server authoritative; client = presentation + intents.** Never make the client decide
   resources, inventory, crafting, ship, oxygen, damage, blueprints or travel.
2. **World = seed + parameters + deltas.** Persist only player changes, never natural blocks.
3. **Data-driven content** in `data/*.json`; adding content shouldn't touch logic.
4. **Keep `Shared`/`WorldGeneration` netstandard2.1-clean** so Unity can consume them.
5. **Atomic saves** (temp-then-swap), autosave + rotating backups, low CPU/RAM/disk for Pi.
6. **Single-threaded, tick-driven server**; handlers must not crash the tick.
7. **Append-only `NetCodec` ids**; new message classes must be `Register()`'d.
8. **Docs/comments English; in-game text localized** via locale keys (`en`+`de` mandatory).

## Where to find what

| Path | Contents |
|---|---|
| `src/BlocksBeyondTheStars.Shared/` | Models, definitions, geometry, localization, story engine, game rules |
| `src/BlocksBeyondTheStars.WorldGeneration/` | Deterministic world/galaxy/flora/settlement/creature gen |
| `src/BlocksBeyondTheStars.Networking/` | Transports, `Messages/<Domain>Messages.cs`, `NetCodec` |
| `src/BlocksBeyondTheStars.Persistence/` | `IWorldRepository`, SQLite repo, save paths |
| `src/BlocksBeyondTheStars.GameServer/` | `GameServer*` partials (core + facades), `*System` subsystem classes (`GameServer.Systems.cs`, `IServerHost.cs`), `PlayerSession*` components, tick schedule, host (`Program.cs`) |
| `src/BlocksBeyondTheStars.Api/` | Admin UI, portal, download/update feed |
| `src/BlocksBeyondTheStars.WorldHost/` | Hosted-worlds control plane (accounts, world registry, portal) |
| `src/BlocksBeyondTheStars.ReportHost/` | Bug-report inbox (F1 feedback, crash reports) |
| `src/BlocksBeyondTheStars.Tools/` | Backup/export/debug CLI |
| `src/BlocksBeyondTheStars.Launcher/` | Instant-splash Velopack launcher (Windows) |
| `src/BlocksBeyondTheStars.Launcher.Console/` | Console launcher (Linux) |
| `src/BlocksBeyondTheStars.Client.Core/` | Unity-free client logic (`NetworkClient` + `NetworkClientDispatch`, `ClientWorld`, interpolators, …) |
| `client/Assets/BlocksBeyondTheStars/Scripts/` | Unity client (`AppShell`, `WorldRig`, `GameBootstrap`, `PlayerController`, `ChunkMesher`, `HudUi`, `SpaceView`, `UiPanel`, `LocalServerLauncher`, …); a large class is split into `Class.Part.cs` partial files |
| `client/Assets/BlocksBeyondTheStars/Shaders/` | URP custom shaders |
| `data/` + `data/locales/` | Data-driven content + localization |
| `ai-backend/` | Optional Python LLM service |
| `tests/BlocksBeyondTheStars.Tests/` | xUnit tests |
| `tests/BlocksBeyondTheStars.Client.Tests/` | Headless client ↔ server tests |
| `docs/` | This file + the detail docs linked above |
| `scripts/` | `build-client.ps1` + publish scripts |
| `../TODO.md` · `../AGENTS.md` | Status (single source of truth) · contributor rules |
