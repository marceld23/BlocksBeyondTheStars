# Web client (Unity WebGL) — feasibility decision

Status: feasible and locally proven for hosted WebGL · 2026-06-29
(2026-06-29 update: the WebGL client now joins a hosted authoritative server through browser WebSockets, uses a
JSON `NetCodec` envelope for WebGL/AOT, loads `StreamingAssets/data` through the generated manifest cache, and
renders authoritative chunks locally against a Docker PostgreSQL-backed server.)

## Decision

A browser client is **feasible with constraints** and should ship as a reduced-quality hosted "Lite" profile.
The basic hosted gameplay lane now works locally: the WebGL player uses a browser WebSocket client transport to
talk to the same authoritative .NET server that desktop clients use. The remaining work is production hardening:
asset size, memory, longer browser soak tests, and official release-channel deployment.

## Why the architecture already supports it

- **Transport abstraction.** `IServerTransport` / `IClientTransport` decouple game logic from the
  wire. Native clients use `LiteNetLibTransport` (UDP); browsers use `BrowserWebSocketClientTransport` against
  `WebSocketServerTransport`.
- **Protocol edge adaptation.** Native clients keep the MessagePack `NetCodec` payloads. Browser clients use a
  tagged JSON `NetCodec` envelope at the WebSocket edge so Unity WebGL/IL2CPP does not depend on MessagePack
  contractless runtime formatter generation.
- **Composite transport.** `CompositeServerTransport` runs UDP + WebSocket together on the gameplay
  port, giving one connection space for mixed native/browser play.
- **Server is authoritative.** The browser client decides nothing, so no client-type-specific trust
  rules are needed.

## What is implemented now

- `WebSocketServerTransport` (browser-compatible, same protocol) + tests.
- `CompositeServerTransport` (UDP + WS).
- Server config `EnableWebSocket` / `WebSocketBindAddress`.
- `BrowserWebSocketClientTransport` for Unity WebGL, backed by `client/Assets/Plugins/BbsWebSocket.jslib`.
- WebSocket bridge support for `ArrayBuffer`, typed-array views, strings, and `Blob` frames, fixing the
  `FileReader.readAsArrayBuffer` crash when the browser receives a non-Blob frame.
- JSON `NetCodec` envelope for browser WebSocket clients, with server-side conversion from the native
  MessagePack send path.
- Server web portal in the API: `/portal` landing page, `/play` browser-client placeholder.
- **Native client distribution from the server** (the "download the client from the host" goal): a
  Velopack installer + auto-update feed (`scripts/publish-client-installer.ps1`), served at `/download`
  (Setup.exe) and `/updates` (feed), with an in-app `ClientUpdater`. See `SELF_HOSTING.md` §9.
- **WebGL build lane:** `BuildScript.BuildWebGL()` can produce a browser player folder. Startup handles
  WebGL's HTTP-backed StreamingAssets by caching the JSON content locally before the shared content loader runs,
  and preserves the shared/networking/client metadata that reflection-based JSON loading needs under IL2CPP. The
  WebGL shell logs the cached `StreamingAssets/data` file count and loaded content counts.
- **Hosted server/database lane:** SQLite remains the default for local/native worlds; PostgreSQL is opt-in for
  hosted realms and has a real Docker-backed smoke test path.

## Browser smoke diagnosis (2026-06-29)

The first hosted-browser smoke loaded the Unity payload and all `StreamingAssets/data` JSON successfully: the
captured HAR had no failed requests, and the manifest plus every listed content file returned 200/304. The
"empty world" screenshot was not an asset-load failure. It came from the old native gameplay path running inside
a browser: Singleplayer/Host tried to find a bundled native server under the HTTP-backed
`Application.streamingAssetsPath`, and Join/boot still constructed the default LiteNetLib UDP client.

The local fix is now verified: WebGL joins through `BrowserWebSocketClientTransport`, the server speaks
WebSockets with a browser JSON envelope, and authoritative chunks render in the browser against a real .NET
server using PostgreSQL. Provider-specific deployment wiring is intentionally left for a separate follow-up.

## Key files

- `src/BlocksBeyondTheStars.Networking/Transport/WebSocketServerTransport.cs`
- `src/BlocksBeyondTheStars.Networking/Transport/CompositeServerTransport.cs`
- `client/Assets/BlocksBeyondTheStars/Scripts/BrowserWebSocketClientTransport.cs`
- `client/Assets/Plugins/BbsWebSocket.jslib`
- `src/BlocksBeyondTheStars.Networking/NetCodec.cs`
- Server API portal (`/portal`, `/play`, `/download`, `/updates`).

## Constraints (browser vs native)

| Area | Note |
|---|---|
| Networking | No raw UDP in browsers → WebSocket (done). WebRTC optional later. |
| Performance | Fewer chunks, lower view distance, simpler effects → a **Lite** profile. |
| Load time | WebGL download + warmup; compressed asset bundles + a loading screen. Since #1167 (2026-08-22) the first visit is ≈ 40 MB (`.data` ≈ 25 MB Brotli) — the 164 MB music library streams on demand from `StreamingAssets/music/` instead of being baked into the player data. |
| Memory | Tighter heap; cap loaded chunks. |
| Input | Mouse+keyboard on desktop browsers (Chrome/Edge first); pointer-lock needed. |
| Mobile | Out of scope initially. |

## WebGPU first, WebGL 2 as the fallback (2026-10, #2390)

Since Unity 6.6 the WebGPU graphics API is a supported (no longer experimental) web backend, and the build
lists it **first**, with WebGL 2 as the automatic fallback — `BuildScript.ConfigureWebGLPlayer` sets the
list on every build (`BBS_WEBGL_API=webgl2` pins the old API for an A/B build). Unity tries WebGPU and silently
takes WebGL 2 when the browser has no WebGPU, when the page is not a secure context (plain `http://` over a LAN IP
or `file://` — `http://localhost` *is* secure), or when the device is on Unity's compatibility list. The player logs
`[Graphics] WebGPU …` or `[Graphics] OpenGLES3 …` at start, so a browser console says which one it got. See
[ADR 0015](adr/0015-unity-6-6-supported-releases-and-webgpu-first.md) for why it is on for everyone.

The engine's own fallback covers only a browser **without** an adapter. A browser that hands out an adapter and
then fails to create the device (a blocklisted or half-supported GPU, a headless shell without the DXC
libraries) left the engine on a null device and the page stuck at the loading bar — so the WebGL template
(`client/Assets/WebGLTemplates/BlocksBeyondTheStars/index.html`) probes `requestAdapter()` + `requestDevice()`
before it loads the engine and hides `navigator.gpu` on any failure, which makes the engine start on WebGL 2.
The console says which path was taken (`[BBS] graphics: …`); `?bbsGpu=webgl2` on the URL forces WebGL 2 for
an A/B check without a rebuild.

## Shader size on WebGL 2: what a look costs before the first world (2026-12, #4622)

A shader variant reaches the graphics card of a WebGL 2 tab as GLSL, which the browser translates again and hands to the
driver's compiler (on Windows Direct3D's, through ANGLE). For a world shader that takes seconds, it grows faster than the
shader does, and it happens before the first world of a browser profile (`ShaderPrewarm`); later starts read the browser's
own cache. WebGPU is not affected.

Measured program by program in v2026.12.25 (headless Chromium on Windows): the block shader and the water shader took 6–11 s
for each of their four variants (1–1.4 s before the look package), and the ground tufts, which no browser preset draws, a third
of the whole warm-up.

**A part that is switched off by a uniform is translated all the same.** The look package added its Medium and High parts that
way, and the first start went from 46 s to 141 s although a browser offers Potato and Low only. Four rules keep it down:

1. **A switch the browser never turns on is declared through `BBTS_DESKTOP_SWITCH`** (`Shaders/DesktopSwitch.hlsl`): a plain
   uniform everywhere, a constant 0 on WebGL 2, so its part is dropped there. It is meant for globals that are 0 in every
   browser tab. `WebGl2ShaderSizeTests` holds the list and the gates behind it. The desktop
   and WebGPU shaders do not change. What the blocks, the water, the models, the far land, the sky and the clouds draw from Medium up takes
   `BBTS_FINE_SWITCH` from the same file: the constant is there for Low and Potato on the desktop too ([LOOK.md](LOOK.md) §4) and for
   WebGPU. On the desktop that is a keyword; `PlainBlocksShaderStripper` takes it out of a browser build, so it adds no variant there.
   What only High ever sets takes `BBTS_HIGH_SWITCH`: a constant 0 in both kinds of tab as well.
2. **The warm-up holds only what the browser draws with** (`ShaderPrewarm`, the `WebGl2…` tables): two shadow states instead of
   six, no fog keywords (the URP passes have none), the cheap flame. A variant that is missing there is translated in the middle of
   the game, so a new shadow or quality state of the browser belongs in those tables.
3. **No instanced shader without need.** WebGL 2 keeps the instances in a uniform array of a fixed size, so the engine
   builds an instanced variant once per size: 17 programs for one variant. The tufts and the meadow start at Medium or on the desktop and are not warmed in a
   browser.
4. **It runs on the loading screen, one variant per frame**, so the bar moves and the tab keeps answering.

To see what a start costs, open the page with `?bbsGpu=webgl2` in a fresh browser profile and read `[LaunchTiming]` in the
console: `shaders=…(n here, m while waiting: … ms)`. Measured in one go on 2026-12-25 (headless Chromium, Windows laptop, AMD
780M, ANGLE on Direct3D 11, one run each):

| Shader warm-up | v2026.12.24 | v2026.12.25 | with these rules |
|---|---|---|---|
| WebGL 2, first start | 32.1 s | 73.7 s | 4.3 s |
| WebGL 2, second start | not measured | 5.0 s (another day) | 0.6 s |
| WebGPU, first start | 47 ms (another day) | 42 ms | 36 ms |

The absolute times vary a lot with the load on the machine (the issue's own run gave 46 s and 141 s for the first two), so compare builds in one
sitting only. The first variant of the block and the water shader is translated in the menu already and is not in these numbers.

## Memory at the start, and why tablets get a larger first block (2026-12, #4577, #4578)

The build starts with 256 MiB of wasm memory (`webGLInitialMemorySize`) and grows in steps of 20 % up to 2048 MiB. It
never shrinks, and the garbage collector of a web build runs only **between** frames: whatever one frame allocates adds up.

- **Growing is the weak spot of a 32-bit browser** (Chrome on tablets with little memory). Chrome tries to reserve address
  space up to the maximum and settles for less when that is not free in one piece. Without a reservation each step needs a
  second, larger block next to the old one. On a Galaxy Tab A8 no step was granted at all: the page stopped with
  `[BBS-Heap] peak=256MB`.
- **Phones and tablets start with 640 MiB** (then 512, 384 and the built-in 256 when the browser refuses). The page template
  raises the number in the module's memory section before the engine instantiates it (`bbsReserveHeap`); there is no second
  build and desktop browsers are not touched. Unused memory of the block costs address space, not RAM.
- `?bbsHeap=<MiB>` sets the start size by hand on any device, `?bbsHeap=0` keeps the built-in one. The console says
  `[BBS-Heap] start=640MB`, and the "not enough free memory" panel shows start and peak on the device itself.
- **The content load is one frame** (`ContentLoader.LoadFromDirectory`), so it parses the data files from their bytes. As
  text it allocated 204 MiB in a 32-bit process, from the bytes 85 (v2026.12.24 data). Do not read a data file with
  `File.ReadAllText` there; `ContentLoaderBytesTests` guards it.
- **The menu backdrop follows right after it** and paints the block atlas. `BuildNormalAtlas` therefore works in the textures'
  own memory instead of two managed 16 MB copies, and `LoadContentForStartup` asks for a collection in between.
- Measured with a browser that grants nothing beyond the first block (December 2026, a 64-bit desktop browser posing as the
  tablet): the menu stays inside 512 MiB. One singleplayer world stayed inside 640, another grew to 739. Without a limit the
  heap of a desktop browser peaks at 531 MiB in the menu (v2026.12.24: 637).
- Still large in one frame: the world start of the in-tab server (about 320 MiB). Online worlds have no server in the tab.

**Checking a build in a browser without clicking:** `scripts/webgl-browser-check.py` serves a local
(uncompressed, `BBS_WEBGL_FAST_LOCAL=1`) build, opens it in Playwright's Chromium and keeps the console and a
screenshot every five seconds. Playwright's headless shell has no DXC libraries, so it exercises the WebGL 2
fallback; `--channel chromium` (the full browser in new-headless mode) runs WebGPU. Both were run for #2390 on
2026-10-09: WebGPU reached the menu and a singleplayer world, the shell fell back cleanly and reached the menu.
The system's own Chrome/Edge cannot be driven here (an enterprise policy hands every launch to the running
instance), which is why the check uses Playwright's own browser.

What WebGPU changes for the code:

- **No synchronous GPU reads.** `Texture2D.ReadPixels`, `ScreenCapture.CaptureScreenshotAsTexture` and
  `GetPixels` on a render target are not available; WebGL 2 in turn has no `AsyncGPUReadback`. Every read goes
  through `GpuReadback` (photo item, chat and F1/F2 screenshots, the texture editor's icon reads), which takes the
  synchronous path where allowed and an async request on WebGPU — the result then lands a frame or two later, so
  callers are coroutines/callbacks. The capture tools (`ScreenshotDirector`, `ClipFrameWriter`) are desktop-only
  and keep `ReadPixels`; `-clipReadbackCheck` writes one frame through the async path to compare.
- **Shaders:** no texture *samples* (implicit derivatives) inside loops with a data-dependent exit — the water SSR
  march uses `LoadSceneDepth` / `LoadSceneColor`. Barriers only in uniform control flow (no compute here).
  Everything that WebGL 2 forbids still applies, because it remains the fallback (no VFX Graph, no compute, no
  DBuffer decals, no Forward+).
- **Readback of the swap chain** for the visor composite and the HUD glow works as before (render-graph passes).

## Remaining hardening

- A validated Unity WebGL Lite profile + asset bundling/shrinking. The build method exists and local play works,
  but the full asset/runtime profile is still too large for a polished public browser launch.
- ~~The in-game UWB wiki/arcade browser content is lost under WebGL.~~ **Resolved (2026-06-26):** the
  "Stream D" refactor replaced the embedded browser. The Wiki is now native uGUI (`WikiUI.cs`) and the
  Arcade runs an engine-free C# `MinigameHost` (`Client.Core/Minigames`) rendering Canvas2D→Texture2D→
  RawImage (`MinigameHostUI.cs`). No UWB/CEF plugin remains and `BBS_UWB` is undefined, so both screens
  are already WebGL-compatible — this is no longer a blocker (and it also unblocked the Linux build).
- ~~A `WebSocketClientTransport` for Unity WebGL.~~ **Resolved (2026-06-29):** browser builds now use
  `BrowserWebSocketClientTransport` + `BbsWebSocket.jslib`.
- ~~MessagePack `ContractlessResolver` does not survive IL2CPP AOT.~~ **Resolved for WebGL transport
  (2026-06-29):** browser WebSocket clients use the JSON `NetCodec` envelope; native UDP remains MessagePack.
- ~~~177 MB of `Resources` would have to be downloaded/streamed — shrink + bundle first.~~ **Largely resolved
  (2026-08-22, #1167):** the 40-track Suno library (164 MB of it) moved out of `Resources/` to
  `client/Music/` → `StreamingAssets/music/` and is streamed on demand by `ClientMusic`; the WebGL `.data`
  shrank 193 → ≈ 25 MB (Brotli), first visit ≈ 208 → ≈ 40 MB. Remaining: SFX import quality (119 clips at
  100 %), native `Content-Encoding: br` instead of the JS decompressor — see `MUSIC_TRACKS.md` / TODO.md.
- Serving the built WebGL files from `/play` + version negotiation so the served client matches the
  server.
- Longer production browser soak on the official hosting target.

## In-browser singleplayer (added 2026-07-15)

The "multiplayer-only" constraint below is lifted: WebGL now ALSO runs the real authoritative
server **in-process**. `GameServer` + `Persistence` are multi-target (`netstandard2.1` library
flavors synced into `client/Assets/Plugins`); `BrowserLocalServer` pumps `GameServer.Tick()` from
Unity's Update loop over the in-memory `LoopbackTransport` (the harness model from
`ClientServerHarness`, shipped). Persistence is the managed `MemoryWorldRepository` — no native
SQLite — whose whole world state round-trips as a gzip'd JSON snapshot blob: saved to
`persistentDataPath` (IndexedDB, `BbsFileSync.jslib` syncfs via the shared `WebGlStorage` helper)
every 2 min/on tab-hide/on exit, and synced to **Glitch Cloud Save** through the WorldHost relay for
logged-in glitch.fun players (guests stay local-only). **Deployment storage migration (#1177):** Unity
scopes `persistentDataPath` to the page URL path and glitch.fun serves every release from a new content
path, so a new deployment starts with an empty folder under the same `/idbfs` mount. At boot
`PreviousDeploymentStorage` (Client.Core, unit-tested) adopts the newest sibling copy of the world blob
(+ `cloud.meta.json`) and of `client_settings.json` (+ token backup) — never overwriting, never
deleting — so guests keep their world across releases; the menu tells glitch.fun players that a Glitch
login keeps it across updates and devices (#1178). **"New world…" (#1181):** the WebGL menu's reset
(confirmation modal) runs `BrowserLocalServer.ResetLocalWorld()` — deletes the blob, arms the
`world.reset` marker (`BrowserWorldReset`, Client.Core, unit-tested), syncs IDBFS and boots a fresh world;
while the marker is pending, `LoadLocalBlob` skips the deployment adoption and `GlitchCloudSaves.FetchLatest`
skips the cloud copy (the fresh world's first upload replaces it), and `PersistBlob` clears the marker once
the new world is on disk. **A cloud world from a newer build (#2223):** the boot's fetch records the cloud
version before the world is started; when the start refuses it as saved by a newer version of the game, the
menu says so and `GlitchCloudSaves.ForgetFetched` takes the record back
(`CloudSaveVersions.SyncedAfterBoot`, Client.Core, unit-tested) — otherwise the next start would boot the
older local world and upload it over the newer one. AI level is forced Off in-browser (template texts — the LLM backend is
internal-only). Menu: the WebGL main menu grew a Singleplayer button (+ "New world…"). Perf note: initial worldgen
runs synchronously behind the loading screen; chunk generation is on-demand thereafter.

**Entry points and the player name (#1321, #1322):** the portal landing page and My Worlds link
`/play/?singleplayer=1&player_name=<name>&lang=<code>` (a GET form with a remembered name), so the solo path
needs neither an account nor a hosted world. The name matters because it IS the player id (`LoadPlayer(name)`,
every owner field) and there is no rename: a deep-linked `player_name` is persisted to the settings; a
`?singleplayer=1` start with no name anywhere first peeks at the blob it is about to restore (local, or the
newer Glitch cloud copy) — `MemoryWorldSnapshotPeek.SolePlayerId` (Persistence, unit-tested, streams the JSON
instead of deserializing the world) — and adopts that player when the world has exactly one, otherwise the
menu opens a one-time "What is your name?" modal (`AppShell.BrowserNamePromptPending`). The menu's name field
prefills from the same peek when the settings hold no name. On a bare `/play/` (no `server_host`, no glitch
`install_id`) Singleplayer leads and the Play button is not built at all — it could only dial 127.0.0.1.

**The menu before the game data (#2185–#2187).** The browser menu is up before `StreamingAssetsCache` has fetched
`StreamingAssets/data` and `LoadLocalizer` has parsed it: the bootstrap localizer (#831) localizes the shell from
the two locale tables alone. The cache is stamped with `Application.version`, so the first visit after every
release fetches the whole set again — 56 files, ~20 MB of JSON (2026-10). Three rules keep that window harmless:
- **Something always clears the screen.** `Launcher.unity` holds no camera, and the backdrop's camera
  (`MenuBackground`) needs the content. `ShellClearCamera` (created by `AppShell.Awake`) paints the frame black
  while no other camera renders to the screen; without it every shell canvas left ghost images (#2185).
- **Browser singleplayer waits for the content.** `BootBrowserSingleplayer` holds behind the loading screen until
  `ContentReady`; the loading screen meanwhile shows "Loading game data… n/56" with the download as its bar. A
  failed download hands over to the content-error overlay and its Retry. Started without content, the in-process
  `GameServer` used to throw and the player saw "could not be started in this browser" (#2186).
- **The data travels compressed.** Caddy's `encode zstd gzip` on the WorldHost site
  (`deploy/worldhost/docker-compose.yml`) shrinks the JSON ~10–35× on the wire. Caddy's default type list leaves the
  Unity build files alone: they are Brotli-packed already (`*.unityweb`) and go out as `application/octet-stream`.
  A self-hosted portal without Caddy should compress `/play/StreamingAssets/` itself (#2187).
- **The planet maps are not part of it (#3979).** `data/maps/*.bbmap` (a few megabytes nobody needs before the Sol
  system appears) ships in StreamingAssets but stays out of the manifest; a map is fetched when a world of a map planet
  needs it, and the in-process server, the far terrain, the biome looks and the planet bakes wait for it —
  [MAP_PLANETS.md](MAP_PLANETS.md) §6.

## Bottom line

Treat the browser client as a **hosted Lite** path, not a replacement for the native desktop build. The largest
unknowns are no longer basic networking or IL2CPP serialization; they are production browser polish: download
size, memory limits, longer play sessions, deployment versioning. Multiplayer is hosted/server-side; since
2026-07-15 singleplayer additionally runs fully in-browser (see above).
