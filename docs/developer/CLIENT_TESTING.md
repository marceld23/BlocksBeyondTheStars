# Client Testing — testing the Unity client against the real game server

**Status:** implemented 2026-06-20. How the Unity client is tested, why it is split the way it is, and how
to run each tier. Contributor rules are in [../../AGENTS.md](../../AGENTS.md); the build pipeline is in
[DEVELOPER.md](DEVELOPER.md).

## The idea

The golden rule (see AGENTS.md) is that the **.NET server is authoritative** and the **client only renders
what the server reports**. So the most valuable client test asks: *given the real server, does the client
correctly send intents and apply the authoritative replies?* We test that against the **real `GameServer`** —
not a mock — at three tiers, fastest first.

| Tier | Suite | What runs | Needs Unity? | Needs server exe? |
|---|---|---|---|---|
| 1 | `ClientCore` | Real `NetworkClient` ↔ real in-process `GameServer` over a `LoopbackLink` | no | no |
| 1.5 | `UnityEdit` | Unity EditMode unit tests (ClientWorld, mesh packing, shader/asset rules, the main-menu golden, the panel and view registries) | yes (Editor) | no |
| 2 | `UnityPlay` | Real `NetworkClient` ↔ the **published** server exe over loopback UDP | yes (Editor) | yes |
| — | `Dotnet` | The existing .NET server/shared xUnit suite | no | no |

## The `Client.Core` split

To make Tier 1 possible, the **Unity-free** client logic lives in its own assembly:

```
src/BlocksBeyondTheStars.Client.Core/   netstandard2.1 — NetworkClient, ClientWorld
```

- It targets `netstandard2.1` (like `Shared`/`WorldGeneration`/`Networking`), so the **exact same**
  `NetworkClient` + `ClientWorld` run inside the Unity player *and* inside `dotnet test`.
- It must stay **Unity-free** (no `UnityEngine` reference). `NetworkClient` speaks Shared's `Vector3f`; the
  Unity layer adds `UnityEngine.Vector3` overloads via
  [`NetworkClientUnityExtensions`](../../client/Assets/BlocksBeyondTheStars/Scripts/NetworkClientUnityExtensions.cs)
  so existing call-sites (PlayerController, SpaceView, …) compile unchanged.
- Unity consumes it as a **precompiled DLL**, exactly like the other shared libs. Two places must list it
  (miss either and the player build fails `CS0246`, while the Editor still compiles — a classic trap):
  1. `client/Assets/BlocksBeyondTheStars/BlocksBeyondTheStars.Client.asmdef` → `precompiledReferences`.
  2. `scripts/sync-client-libs.ps1` → the `$projects` list (so the DLL is published into `Plugins/`).

Unity-**coupled** code (meshers producing `Mesh`, MonoBehaviours, views) stays in the client asmdef and is
only reachable from the Unity tiers (1.5 / 2).

## Tier 1 — headless client ↔ server (`ClientCore`)

`tests/BlocksBeyondTheStars.Client.Tests/` (net10.0, xUnit). It references `Client.Core` **and** the real
`GameServer`, and wires them through one `LoopbackLink` — no Unity, no sockets, same authoritative logic as
the shipping game.

[`ClientServerHarness`](../../tests/BlocksBeyondTheStars.Client.Tests/ClientServerHarness.cs) does the wiring:
a real `GameServer` on a `LoopbackServerTransport` and a real `NetworkClient` on a `LoopbackClientTransport`
sharing the link. `Tick()` advances the server one tick and drains the client inbox; `PumpUntil(condition)`
loops until the client has received what you assert on. The client's authoritative state (join, chunks, block
changes, inventory, craft results, rejections) is captured into public fields, plus a `ClientWorld` view fed
from the captured chunk/block messages.

These are the bulk of the value and run in `dotnet test`. All test classes carry `[Trait("Suite","ClientCore")]`.

**A test here that awaits real I/O belongs in `[Collection(RealTimeSensitiveCollection.Name)]`** — the suite's own
[sequential collection](../../tests/BlocksBeyondTheStars.Client.Tests/RealTimeSensitiveCollection.cs). Nearly every
test of this suite is synchronous (the loopback link needs no socket), so the rule rarely applies; it does for
`PlaytestInboxEndToEndTests`, which talks to the report inbox started in-process. In the parallel phase an `await` that
really yields resumes only when xunit's queue has drained, and the test is billed for what is left of the run: 123.7 s
for a handful of loopback requests, which tripped the 120 s duration check of the PR gate on a pull request that did not
touch the test (#4180). Not the `Slow` trait — the test is quick. The mechanism in full is in
[SERVER_TESTING.md](SERVER_TESTING.md) § "CI rules that will bite you".

Reusable fakes live in `tests/BlocksBeyondTheStars.Client.Tests/Helpers/` — today
[`RecordingClientTransport`](../../tests/BlocksBeyondTheStars.Client.Tests/Helpers/RecordingClientTransport.cs): a
client-side `IClientTransport` whose `Sent` holds every decoded message the `NetworkClient` sent, `Deliver(message)`
feeds it a server message, `DeliverRaw(bytes)` hands it raw wire bytes no message encodes to (an unknown tag, an empty
packet), `Disconnects` counts hang-ups. Do not copy it into a test class — the server suite's
`SharedTestHelperGuardTests` scans this project too.

The game content comes from [`TestContent`](../../tests/BlocksBeyondTheStars.Client.Tests/Helpers/TestContent.cs)
(#4295), the twin of the server suite's helper: `TestContent.Shared` is loaded once per test process and only read;
a test that changes the content (a `GameContent` setter, a write to a definition) takes `TestContent.Fresh()`. A
tripwire fails a test that changed the shared copy, and the server suite's `ContentLoadGuardTests` fails on a direct
`ContentLoader.LoadFromDirectory(…)` here too — details in [SERVER_TESTING.md](SERVER_TESTING.md) § "Fixtures & helpers".

Some tests here are **source guards**: the Unity scripts cannot be compiled into this suite (they need `UnityEngine`),
so a guard reads a script's text and asserts that a wiring is there. A large client class is split into partial files
(`HudUi.cs` + `HudUi.<Widget>.cs`, `CraftingTechShipUI.cs` + `CraftingTechShipUI.<Part>.cs`, `SpaceView.cs` +
`SpaceView.<Concern>.cs`, `PlayerController.cs` + `PlayerController.<Concern>.cs`, `GameBootstrap.cs` +
`GameBootstrap.<Concern>.cs`, `UiMainMenu.cs` + `UiMainMenu.Cards.cs`, `UiOfficialWorlds*.cs`), so a guard over such a class reads
all of its files, not one by name: `ClientTestPaths.ScriptParts("HudUi")` returns `HudUi.cs` and every `HudUi.*.cs`
part in a stable order, and `ScriptPartsText("HudUi")` joins them into one text — the guard then keeps finding a member
whichever part it moves to (`SeamWiringTests`, `RumbleMixerTests`; `CraftDetailLayoutTests` reads every
`CraftingTechShipUI*.cs`, `AuditLowLeftoversTests` the menu and its overlay). `ClientTestPaths.PlayerControllerSources()`
also appends the controller's sibling components `PlayerCapture.cs`, `PlayerVehicleDrive.cs` and `PlayerTrainRider.cs`,
so a `DoesNotContain` guard still covers the code that moved into them. A guard on one `GameBootstrap` concern reads
that concern's file by name (`GameBootstrap.Entities.cs`, `GameBootstrap.Menus.cs`, …), and `VendorTradeWiringTests`
pins the exact set of `GameBootstrap*.cs` files, so a renamed or added part cannot slip past its scan.

## Tier 1.5 — Unity EditMode (`UnityEdit`)

`client/Assets/Tests/EditMode/`. Headless in-Editor unit tests for **Unity-runtime-safe** logic — `ClientWorld`
round-trips run inside the Editor/Mono. (Code that calls `Object.Destroy` cannot run here — `Destroy` is illegal
in edit mode — so the full atlas build test lives in PlayMode below. `BlockAtlasLooksGoldenEditModeTests` builds the
atlas in EditMode anyway, with the per-tile `Destroy` errors ignored, to pin the code-painted block tiles by checksum,
#2906 — see [DEVELOPER.md § Adding or removing a block](DEVELOPER.md#adding-or-removing-a-block).)

Four EditMode suites pin the client's code-built structure (#2910, #2913, #2914):

- **`MainMenuHierarchyEditModeTests`** builds the main menu (`UiMainMenu.Build`) and compares a dump of the whole canvas
  hierarchy — every GameObject in sibling order with its components, rect, texts and colours — with
  `client/Assets/Tests/EditMode/MainMenuHierarchy.golden.txt`; its wiring tests click the real buttons. A deliberate
  menu change fails it: re-bake by copying the `MainMenuHierarchy.actual.txt` the failing test writes (its path is in
  the failure message) over the golden. The dump covers the native branch only, shows locale keys instead of texts and
  masks the version. The golden was captured **without the menu-button and system-check icons** (their textures did
  not load in the Editor, so `UiKit.AddIcon` added nothing): once they load, re-bake it deliberately and check that the
  diff is only the new icon images.
- **`UiPanelEditModeTests`** opens the `UiPanel` pilots without a `Game` (sort order, pad focus, overlay count) and pins
  `ClientContext`'s register/unregister rules; **`RigViewsEditModeTests`** pins `RigViews` (null while unset, the
  registered view, null again once that view is destroyed). See [UI_PANELS.md](UI_PANELS.md#tests).
- **`MenuScreenShapeEditModeTests`** measures menus on screens that are not 16:9: it builds a canvas, switches it to world
  space with its scaler off (otherwise the Editor's game view sets its size) and resizes it to 1920 × 1080, 1200, 1280,
  1440 and to 2520 × 1080. A dim covers the screen, a grown panel and a docked footer keep their distance to the bottom,
  at 16:9 nothing differs from the plain layout, and the main menu, the settings and *My worlds* reach down to the bottom
  on every shape. Its part in the PR checks is the source guard `MenuScreenShapeTests` (Client.Tests): no client script
  builds a backdrop with a fixed 1920 × 1080 rect. The rules are in
  [UI_LAYOUT.md § Screens that are not 16:9](UI_LAYOUT.md#screens-that-are-not-169).

The **chunk mesher** is pinned by checksums (#1528, #4298). `ChunkMesherGoldenEditModeTests` meshes a synthetic world
on the Editor's default tier; `ChunkMesherTierGoldenEditModeTests` meshes that world and the hand-placed
`ChunkMesherFeatureWorld` (vents, spires, palms, vines, bred plants, pots, shapes, painted designs, device and terrain
forms, gas, Ressaw, hull paint) on **Potato, Low, Medium and High** as a desktop client, and pins two FNV-1a hashes per
scene and tier: every mesh stream, and the records the near drawers and the streamer read (crown and plant cells,
grass, scrub, relief runs, connectivity, collider hash). `FeatureScenes_ReachTheRareSections` keeps the feature world
honest (each rare cell kind is still reached), and `ChunkMesherPresetSnapshotEditModeTests` switches the preset in the
middle of a build to prove the cells read only the build's snapshot of it (#4304). A refactor of the mesher must
reproduce every pin; a change of the look re-pins on purpose (the failing test prints the whole table). The hashes
follow the block ids, so adding or removing a block re-pins them too. `ChunkMesherTimingEditModeTests` is an
**explicit** (not run by default), non-asserting A/B timing loop: run it by its full name, with a temporary copy of
the old method renamed `BuildGeometryReference` in the client scripts, to compare a change against the code before it.

This tier is also where **asset-level** rules are checked, because they need the `AssetDatabase`:
`ShaderSrpBatcherEditModeTests` asserts that the project's shaders compile and that every per-material property
is declared inside `CBUFFER_START(UnityPerMaterial)`, which is what makes a shader SRP-Batcher-compatible
(#573). ⚠️ One caveat worth knowing before adding more graphics assertions: the runner passes `-nographics`, and
Unity's own compatibility API can only answer for a SubShader it has actually **compiled** — headless it reports
`Not initialized ()` for every URP SubShader, URP's own `Lit` included. That test therefore canaries on `Lit`
and skips itself rather than fail on a blind probe; the source-level check next to it needs no graphics device
and is the one that holds in CI. Run the suite from the Editor's Test Runner window for the real verdict.

## Tier 2 — Unity PlayMode (`UnityPlay`)

`client/Assets/Tests/PlayMode/`. Six test classes:
- **The shipping path** — a `[UnityTest]` coroutine launches the **published** dedicated server
  (`LocalServerLauncher`, the same code Singleplayer uses) as a child process on loopback UDP, waits for the
  server's own ready line (`LocalServerLauncher.Ready`, up to 60 s — never a fixed sleep, a fresh world takes ~8 s
  to boot, #2923), then drives a real `NetworkClient` through connect → join → first chunks. Skipped if the
  server has not been published into `StreamingAssets/server/`. Deliberately smoke-level (slow; needs the
  Editor + the exe).
- **The real `BlockTextureAtlas` build** from the synced content (runs in PlayMode because the atlas builder
  calls `Object.Destroy`). Skipped if `StreamingAssets/data` is missing.
- **`InputFocusGuardPlayModeTests`** — a focused input field whose canvas is switched off must be released without
  the uGUI caret exception (it needs real frames and caret blinks).
- **`UiPanelPlayModeTests`** — destroying a `UiPanel` takes its scene-root canvas along (the rig-teardown leak,
  #2303/#2925); PlayMode because `OnDestroy` does not run in edit mode. See [UI_PANELS.md](UI_PANELS.md#tests).
- **`RigCanvasCleanupPlayModeTests`** — the same for the rig's prompts and screens that are not `UiPanel`s
  (`LaunchPrompt`, `VendorChoicePrompt`, `RespawnPrompt`, `DeathFx`, `TouchControlsUi`, `VendorTradeUI`, the star chart,
  the Tab menu's dialogs, …, #2936). Its PR-CI twin is the Client.Tests source guard `RigCanvasCleanupGuardTests`:
  every canvas a component of the rig (`WorldRig.Build` and what it adds) assigns from `UiKit.Create…Canvas` must be
  kept in a field and destroyed in that component's teardown (`OnDestroy`, or an `OnDisable` that closes it — the
  surface map's way).
- **`PlayerBodyTeardownPlayModeTests`** — no player body outlives its world: after a train ride the body hangs on the rig
  again, and `WorldRig.TearDown` takes it wherever it hangs (#4756). Its PR-CI twin is a source guard in
  `TrainRiderWalkTests`.
- **`SpaceEntityAssetsPlayModeTests`** — a space entity's model (and another pilot's placeholder hull) takes the
  Materials and 64×64 block tiles `ModelKit` made for it along when it despawns, counted with
  `Resources.FindObjectsOfTypeAll`; a part flung off an exploding hostile keeps its look until it is gone too (#2938).
  The models are built between `ModelKit.BeginOwned`/`EndOwned`, which hands every part that wears them a
  `ModelAssetLease`; the last lease to go destroys them. Its PR-CI twin is the Client.Tests source guard
  `SpaceEntityAssetGuardTests` (every kit asset is recorded, both spawn builders run in an owned scope, no entity
  builder caches a kit material in a field).

The PlayMode assembly must NOT be Editor-only (`includePlatforms: []`), otherwise Unity classifies it as an
EditMode assembly and the tests run in the wrong mode (and `UnityPlay` finds nothing).

## Booting the whole rig: `-perfProbe`

No tier boots the whole in-game rig (`WorldRig` + `GameBootstrap` + `PlayerController` against a running server, frame
after frame). The built player's **`-perfProbe`** mode (`PerfProbe.cs`) does: it starts a fixed-seed singleplayer
world, skips the prologue and every other scene the cutscene director plays (`CutsceneDirector.SkipForTooling`, #3954 —
before that fix every probe run measured the prologue's camera flight), idles, walks a scripted path, writes frame-time/GC numbers (`perf_baseline_*.json` + `.txt`) and quits with exit
code 0 — 1 when the world does not start. A change to the rig wiring is checked with a PerfProbe run before and after:
both exit 0, `Player.log` shows no exception, and the numbers stay comparable.

What a run reports (#4044), besides the frame times, the GPU time and the main and render thread per phase:

- **Fill** — the time from entering the world until the streamed view has settled (the world is ready, no chunk waits
  for a build, none is in flight, none arrived for 1.5 s), the largest mesh backlog on the way, and the time until the
  far view has every patch.
- **Chunk work per phase** — the mesher's build time per chunk on its thread (median, p90, the longest, and how many
  cores that kept busy), the main thread's chunk pass per frame with its two parts (the copy a dispatch makes, the
  uploads), the detail pass (tufts, meadow, clumps, plant bodies, crown clusters and their tufts), the receive path (a chunk payload's
  decode and its handler) and the largest backlog. The pipeline feeds these counters on every platform
  (`Client.Core/ChunkWorkStats.cs`); they cost a stopwatch read per chunk.
- **The screen** — resolution, refresh rate, render scale, MSAA and the rendering threading mode, without which a GPU
  time says little. The reference laptop renders 3840 × 2400; a 1080p display has less than a quarter of those pixels.

Three switches make the runs of different machines comparable:

- `-perfSize 1920x1080` opens the run's window with that many pixels (`ProbeWindow`; at most as large as the display). Without it the size comes
  from the player's settings file; the game ignores Unity's `-screen-width`. The settings file is put back at the end of the run.
- `-perfVd <1-16>` sets the view distance in chunks (a browser run's `perfVd=` ends at 8). Until 2026-12-31 the desktop switch ended at 8 too and
  said nothing, so an older run noted with more may have been taken at 8.
- `-force-device-index 1` is Unity's own switch and starts the game on the second graphics card of a computer that has two (0 is the first
  one). So a laptop can also measure what its built-in graphics can do. The log names the card in its `[Graphics]` line; check it before
  you trust a number.

The idle phase stands where the player spawns — aboard the starter ship, so it measures a cabin — and the walk phase
hovers 30 m up while fresh chunks stream in, so its GPU time swings from run to run. `-perfOutdoor <seconds>` adds a
third phase that stands the player on open ground near the spawn (`PerfProbe.Outdoor.cs` looks for the nearest column of
land with free air around it): the still outdoor picture to compare. Its log line names the spot — check it before a
series depends on it.

`-perfAt x,y,z,yaw,pitch` puts the outdoor phase, and the sweep after it, at a place of your choice (`PerfProbe.Spot.cs`): the
block the feet stand in, the view in degrees (0 = north, 90 = east) and how far it looks up. It waits until the land there is meshed and
holds the view until the run ends. `Player.log` warns when the player came to rest somewhere else, and says what the crowns there cost
to build. Use it when the thing you measure does not stand beside the spawn, a giant tree for example.

Every phase has a line `crowns:` in the report (`CrownWorkStats`; `crowns` in the JSON file): the crown clusters a frame submitted, the
tufts of the middle distance in reach and in view, the ranges they had at that moment, and how long building tufts held the main
thread (all of it, the longest one chunk took in a frame, the longest frame). Compare the cluster count of two runs before
you compare their times: another number means another place or another wood.

`-perfFeature "a=off,b=…"` switches single cost-bearing parts off for one run, so a sweep at a fixed preset and view
distance itemises a preset's cost; the tokens are listed in `PerfProbe.Features.cs`. Two of them compare a rule of the
chunk pipeline with the one before it in the same build (`meshbudget=frame`, `loadbudget=off`), and
`instances=arrays` does the same for the near drawers' instance data (#4046 part b: arrays handed over each frame
instead of buffers on the graphics card). With `-perfOutdoor` a run from the buffers also compares one frame drawn
from them with one drawn from the arrays, in numbers, beside the difference of two frames drawn the same way
(`PerfProbe.Instances.cs`; two `[PerfProbe] Instance …` lines in `Player.log`). The probe's world `PerfProbe` is kept
in `singleplayer-saves/`: a run that finds it continues where the last one stood, so remove it before a run that is to
be compared with another. Graphics Jobs are a
setting of the built player, not a switch: `BBS_GRAPHICS_JOBS=1` before `scripts/build-client.ps1` builds a player with
them for such a comparison (never set by the release scripts; the player's log names the mode it runs in).

`-perfSweep [list]` itemises the preset in **one** run: after the outdoor phase the probe takes the parts of the picture away
one at a time, each between two samples of the full picture (`PerfProbe.Sweep.cs`; the phases are named `sweep:base` and
`sweep:<part>`). What a part costs is the mean of its two neighbours minus its own sample.

- **The list** names the parts, separated by commas; a dot joins parts that are switched off together
  (`-perfSweep msaa,crowns,msaa.crowns`). `medium` stands for the parts Medium spends its time on (`SweepPlan.MediumList`) and can be
  mixed with others (`medium,post`). Without a list every part of the preset is measured, which takes longer than a game day. A
  part the preset does not have is logged and skipped. With a list every part is switched off and on once before the first
  sample, so that no pipeline is built inside one.
- **Rounds**: `-perfSweepRounds <1-5>` measures the list several times, every second round backwards, so a slow drift of the
  machine cancels out. Count about 10 s per part and round. Three rounds are meant to tell 0.15 ms from nothing.
- **The scene is held** while the sweep runs (`PerfProbe.SweepScene.cs`): clear weather, one hour of the day, `godmode` for the
  player. The phases before it are not, so compare a part with the `sweep:base` samples and never with `outdoor`. When the player
  is more than 4 m from the spot, the last sample is marked `(invalid)` and the sweep ends there. An aborted run leaves
  `godmode` on in the probe's world; the next sweep notices.
- **The cost table** closes the report in the log, the text file and the JSON file (`sweepCosts`): per part the GPU saving, its
  smallest and largest round, and what the main thread saves. `within noise` means less than 0.15 ms, or rounds that do not
  agree on the sign. A negative number says that the picture without the part is dearer.

The parts of the look with a switch in `LookProbe` are in the list, together with half the pixels (`halfpixels`), the 3D resolution a slow
graphics card gets, with its sharpening pass (`scale075`), the two kinds of edge smoothing (`msaa`, `smaa`), a shorter shadow distance
(`shadow50`), post-processing and the "Details (High)" extras. Some parts only one preset has. On Medium that is `crownmid` (the tufts of the
crowns) and `fineblocks` (Low's short shaders instead of the ones Medium shares with High). On High it is `dof`, `softdist` (the blur of the far haze) and `shadow50`. `msaa` is
left out where the picture has one sample anyway: on Medium with SMAA on. Missing are the parts that are built into meshes and
figures, or read when a thing is made (`bevel`, `giantboughs`, `animals`, `felt`, `hand`, `cabin`, `critters`, `sleepers`, `faces`, `fargroves`), and three
that the sweep's scene does not show: `cabinlamps` and `cabinstrips` light nothing outdoors, `weatherbits` has nothing to draw in the clear
weather the sweep holds. For all of them compare two runs, one of them with `-lookOff <part,part>`; for the cabin lamps look at the idle
phase, which stands aboard the ship. No option holds bad weather, so two runs tell the cost of `weatherbits` only if the same weather falls
in both. The probe reads that switch before the world starts, names the parts in the log and in the file name, and
leaves them out of a sweep. (Until December 2026 only the clip recorder read it: two probe runs with and without `-lookOff` were the
same run twice.) Read `Player.log` for exceptions before trusting a sweep: a GPU time of 0.00 means that nothing was drawn, and such
a sample does not count into the table.

For the split of a thread's time, build a Development player (`BBS_DEV_BUILD=1` before `scripts/build-client.ps1`; never
set by the release scripts) and add `-perfProfile <file>`: the probe writes a Unity Profiler capture of its idle and
walk phases. Two editor tools read it headless — `ProfilerTimeReport.Run` (#4044: every profiler sample by name, self
and total time in ms per frame, for the main and the render thread, per phase) and `ProfilerCaptureReport.Run` (#1537:
managed allocations by scope and call stack):

```powershell
$env:BBS_PROFILE_RAW = "<file>.raw"; $env:BBS_PROFILE_OUT = "<report>.txt"; $env:BBS_PROFILE_PHASES = "idle:10,gap:2.5,walk:15"
Unity.exe -batchmode -nographics -projectPath client -executeMethod BlocksBeyondTheStars.Client.EditorTools.ProfilerTimeReport.Run -quit
```

The Editor keeps only the last 2000 frames of a capture, so keep the phases short (`-perfIdle 10 -perfWalk 15`); the
phases are laid out from the capture's end backwards for the same reason. A Development player is slower than a release
player — use it for the split, and a release player for the numbers. Measure on a quiet machine: a Unity build or a
test run next to the probe distorts every number, and the probe gives up when the bundled server starts too slowly.

## Running the tests

Use the selectable runner `scripts/run-tests.ps1`. The default runs **only the fast .NET suites**; the Unity
suites are opt-in, so you choose whether they ride along.

```powershell
./scripts/run-tests.ps1                          # Dotnet + ClientCore (default, no Unity)
./scripts/run-tests.ps1 -Suites All              # everything, including the Unity Editor suites
./scripts/run-tests.ps1 -Suites ClientCore       # just the headless client<->server tests
./scripts/run-tests.ps1 -Suites Dotnet,UnityEdit # server suite + Unity EditMode
./scripts/run-tests.ps1 -Coverage                # the .NET suites with a coverage report
```

`-Suites` accepts any of `Dotnet`, `ClientCore`, `UnityEdit`, `UnityPlay`, `All`. The Unity suites need
`Unity.exe` (found by `scripts/resolve-unity.ps1` from `ProjectVersion.txt`; pass `-UnityPath` to override); the runner first syncs the
shared libs/content, and for `UnityPlay` also publishes the bundled server. Unity results (NUnit XML) and logs
land under `TestResults/`.

You can still run a single suite directly: `dotnet test tests/BlocksBeyondTheStars.Client.Tests`.

## Look checks without a playtest

Rendering changes (shaders, lighting, post, weather) have no assertion to fail, so they are checked by
**capturing the same world twice** — before and after, same seed, Low and High — with the built player's
clip recorder (`-captureClip`). A clip pins time of day, weather and where the player stands (cave, under
water, forest, shore, ridge), so dawn mist, a rain shower or a lava cave can be requested on purpose
instead of hoping the spawn rolls them. The manifest fields and a frames-only recipe are documented in
[docs/screenshots/README.md](../screenshots/README.md#video-clips--captureclip--and-look-checks-without-a-playtest);
the standing set of look-check scenes is `scripts/clip-manifests/atmosphere-check.json`.

Two rules learned the hard way (#2405): **never run a capture set while a Unity or IL2CPP build or the test
suite is running** — a starved client lifts its spawn freeze before any chunk has streamed and every pose falls
back to the spawn over the far-terrain mesh (the log says `cells loaded=0`); and **count `Shader error` lines in
`client/build.log` after every build** — a broken include still ends in `build: Succeeded`, with every shader that
includes it rendering its fallback.

The browser build has its own check: `scripts/webgl-browser-check.py` loads a local WebGL build in Playwright's
Chromium (WebGL 2 in the headless shell, WebGPU with `--channel chromium`) and records the console and screenshots —
see [WEBCLIENT_FEASIBILITY.md](WEBCLIENT_FEASIBILITY.md#webgpu-first-webgl-2-as-the-fallback-2026-10-2390).

## Notes & caveats

- **Unity batch exit codes are unreliable** (the Editor can relaunch a child process), so the runner waits for
  Unity to exit and parses the NUnit `<test-run>` result file for the authoritative pass/fail counts.
- The Unity test assemblies are gated by `UNITY_INCLUDE_TESTS` / Editor platform, so they never enter the
  player build.
- `com.unity.test-framework` is pinned in `client/Packages/manifest.json`; adjust the version if your Editor
  resolves a different one.
- **CI runs Tier 1 on every pull request.** [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)
  builds and runs the two headless suites (`Dotnet` + `ClientCore`) on `ubuntu-latest` with **no Unity
  license needed**, and fails the build on any warning (`-warnaserror`). The Unity tiers (`UnityEdit` /
  `UnityPlay`) stay **local-only** — they need the Editor — so run `./scripts/run-tests.ps1 -Suites All`
  yourself before a client-affecting change. See [DEVELOPER.md](DEVELOPER.md#continuous-integration-pull-requests).
