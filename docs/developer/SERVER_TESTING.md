# Server testing — writing your first test for the .NET suite

> **Status: contributor guide.** Written 2026-08-04 after contributor feedback on issue #571
> ("I don't have enough context to write meaningful tests"). [CLIENT_TESTING.md](CLIENT_TESTING.md)
> covers how the Unity client is tested; **this doc covers the server/shared suite**
> (`tests/BlocksBeyondTheStars.Tests`) — where things are, which existing tests to copy from,
> and what "meaningful" means for the kinds of code you'll be testing.

## The one-minute version

```powershell
dotnet test -c Release --filter Category!=Slow   # the whole fast tier — ~30 min on a 16-thread box, prefer a targeted --filter; CI runs it on 12 shards
dotnet test                                      # everything, incl. ~70 Slow tests (soaks, heavy world generation)
./scripts/test-coverage.ps1 -Open                # full coverage report (slow, ~30 min)
```

Add a file to `tests/BlocksBeyondTheStars.Tests/`, name it `<Thing>Tests.cs`, use plain xUnit
`[Fact]`/`[Theory]`. No registration needed anywhere — CI shards test classes across runners
automatically ([`scripts/partition-tests.py`](../../scripts/partition-tests.py)), so a new class
just gets picked up.

## Three exemplars to copy from

Most of the 220+ test files are integration-style tests around a full `GameServer` — **don't
start there**. These three show the ladder, simplest first:

1. **Pure logic, no fixtures** — [`NameGeneratorTests.cs`](../../tests/BlocksBeyondTheStars.Tests/NameGeneratorTests.cs).
   Asserts determinism (same seed → same output) and *shape* properties ("two capitalised
   words") over a seed range. This is the pattern for `Vector3i`, `ChunkCoord`, noise,
   `Localizer`, `FrequencyExtensions`, `ServerPresets`, `MissionValidator`.
2. **Needs game content** — [`BlockShapeTests.cs`](../../tests/BlocksBeyondTheStars.Tests/BlockShapeTests.cs).
   Loads the real data-driven content once in the constructor and uses a Guid-named temp dir
   with `IDisposable` cleanup.
3. **Full server** — [`GameServerIntegrationTests.cs`](../../tests/BlocksBeyondTheStars.Tests/GameServerIntegrationTests.cs).
   Constructs a real `GameServer` with a loopback transport and a SQLite repo. Only needed
   when the behaviour under test *is* the server loop (ticks, intents, persistence).

The two web services have their own top rung — **the real app over HTTP**:
[`WorldHostHttpTests.cs`](../../tests/BlocksBeyondTheStars.Tests/WorldHostHttpTests.cs) and
[`ReportHostHttpTests.cs`](../../tests/BlocksBeyondTheStars.Tests/ReportHostHttpTests.cs) start the app the container
runs (`WorldHostApp.Create` / `ReportHostApp.Create`) in-process on a loopback port, once per class through an
`IClassFixture`, and sit in `RealTimeSensitiveCollection` (see "CI rules" below). Both route tables are pinned
(`WorldHostHttpTests`; `ReportHostRouteTableTests` for the ReportHost), so a new route also adds its line there.

## Fixtures & helpers you would otherwise not find

- **`TestPaths.DataDir()`** ([TestPaths.cs](../../tests/BlocksBeyondTheStars.Tests/TestPaths.cs))
  walks up from the test output directory to the repo's `data/` folder — so tests run against
  the *real* shipped content from any build output location.
- **`TestContent.Shared`** ([Helpers/TestContent.cs](../../tests/BlocksBeyondTheStars.Tests/Helpers/TestContent.cs))
  is the game content of `data/`, loaded once per test process (#4295). The standard opener is:

  ```csharp
  private readonly GameContent _content = TestContent.Shared;
  ```

  `GameContent` is the loaded form of `data/*.json` (blocks, items, recipes, planets …); most
  validators and generators take it as a parameter, and loading the real thing is both easier
  and more honest than mocking it. One load parses about 18 MB of JSON (0.5–1 s); the suite used to load it
  about 5,000 times per run. **Read the shared copy, never change it.** A test that changes the content — calls a
  `GameContent` setter (`SetLandmarks`, `SetStories`, `RegisterPlanetMap` …), writes a definition's property
  (`content.GetPlanet("x")!.Gravity = …`) or edits one of its lists — takes its own copy with **`TestContent.Fresh()`**.
  A tripwire guards the shared copy: every access compares the table sizes, every 20th access (and
  `TestContentEndOfRunTests` at the end of the run) a checksum over every definition table; a mismatch fails with the
  tables that changed and the test classes that took the copy last — switch the culprit to `Fresh()`. The on-demand
  planet maps, the lazy category/market-value caches and the locale tables are not checked: they fill while tests
  read. `ContentLoadGuardTests` fails on a direct `ContentLoader.LoadFromDirectory(…)` in either test project; a test of
  the loader itself (a user content folder, the warning callbacks, an eager locale, a modified copy of `data/`) goes on
  its allow-list. The client suite has a twin helper of the same name.
- **`TestLocales.Load("en" | "de")`** ([TestLocales.cs](../../tests/BlocksBeyondTheStars.Tests/TestLocales.cs))
  reads the real locale tables — use it to assert a feature's keys exist in **both** languages
  (a missing key renders as literal `[some.key]` in game instead of failing loudly).
- **Temp state**: `Path.Combine(Path.GetTempPath(), "bbts_<topic>_" + Guid.NewGuid().ToString("N"))`
  plus `IDisposable` cleanup — never share paths between tests; the suite runs 4-way parallel.
- **The shared fakes below live in [`tests/BlocksBeyondTheStars.Tests/Helpers/`](../../tests/BlocksBeyondTheStars.Tests/Helpers/)** —
  [`RecordingTransport`](../../tests/BlocksBeyondTheStars.Tests/Helpers/RecordingTransport.cs) (the server-side
  transport fake: hand it to a `GameServer` and read `Sent` — every message the server sent, decoded, with its
  connection, `int.MinValue` for a broadcast; `OnSend` hooks a send mid-tick, `Disconnected` lists the connections
  the server dropped) with its queries in
  [`RecordingTransportExtensions`](../../tests/BlocksBeyondTheStars.Tests/Helpers/RecordingTransportExtensions.cs)
  (`To<T>(player)`, `Messages()`, `Texts()`/`TextsTo(player)`, `LineKeys(player)`, `Lines(player[, key])`,
  `PackLines(player, pack)`, `Plays(player[, pack])`, `PackPlays`, `Play`, `Offers`/`OfferArgs`, `FollowUps`, `Order`);
  [`CapturingLogger`](../../tests/BlocksBeyondTheStars.Tests/Helpers/CapturingLogger.cs) (`Infos`/`Warnings`/`Errors`,
  prefixed `Lines`, `Count(line)`); [`FakeLauncher`](../../tests/BlocksBeyondTheStars.Tests/Helpers/FakeLauncher.cs)
  (the WorldHost's `IInstanceLauncher`: `StartCount`, `Running`, `Removed`, `FailStart`);
  [`FakeNpcLines`](../../tests/BlocksBeyondTheStars.Tests/Helpers/FakeNpcLines.cs) (an `IAiMissionProvider` that
  answers `GenerateNpcLines` from a lambda, counts `Calls`, keeps `Requests`, optionally blocks on a gate);
  [`StubHttpHandler`](../../tests/BlocksBeyondTheStars.Tests/Helpers/StubHttpHandler.cs) (one canned HTTP answer,
  records `Url` and `RequestBody`); [`WorldProbe`](../../tests/BlocksBeyondTheStars.Tests/Helpers/WorldProbe.cs)
  (`At(x, y, z)` / `Surface(x, z)` over cached generated chunks);
  [`DrivenTransport`](../../tests/BlocksBeyondTheStars.Tests/Helpers/DrivenTransport.cs) (the transport the protocol
  and server-hardening suites drive by hand: `Connect`/`Disconnect`, `Receive(message)`, `ReceiveRaw(bytes)` for
  malformed payloads, and `Sent` like `RecordingTransport` — #2781). **Rule:** a test class never declares its own
  `RecordingTransport`, `CapturingLogger`, `FakeLauncher`, `FakeLines`/`LinesProvider`, `StubHandler`, `Probe` or
  `DrivenTransport` — `SharedTestHelperGuardTests` fails on a class of those names in either test project (#2792,
  #2885, #2781). Need more?
  Add the member to the shared class when a second test could want it; put a one-off query into a
  `file static class` of extension methods at the bottom of your test file (see `Leaks()` in `BaseAirLeakTests`).
  `Helpers/` holds fakes only, never a test class (`scripts/partition-tests.py` and
  `scripts/lane-test-filter.py` discover test classes in the project root only). Fixtures bound to one unit under test (the `Grid` builders of
  the door, water and climb tests) stay nested — they are not copies.
- **`SettlementTestWorlds`** ([SettlementTestWorlds.cs](../../tests/BlocksBeyondTheStars.Tests/SettlementTestWorlds.cs))
  boots settlement-only servers: settlements and landing pads exactly as on a full world, without the
  structures stamped after them (rail, ruins, camps, factories …), which only read the settlement list.
  Use it for sweeps over many seeds (#2456); a sweep of independent boots can also split its seeds over
  `Parallel.Invoke` workers, each with its own `GameContent` (see `SettlementRuinSkewTests`).
- **`new ServerConfig { … }.Lean()`** ([Helpers/LeanServerConfig.cs](../../tests/BlocksBeyondTheStars.Tests/Helpers/LeanServerConfig.cs),
  #4300) builds a lean test world: every structure switch (each `Place…` bool of `ServerConfig` but `PlaceStarterShip`)
  off, so a server start costs the landing-pad search and little else — a full start spends 0.3–18 s stamping
  settlements, wrecks, ruins, camps, rail and landmarks. Keep the ones a test needs by name:
  `.Lean(nameof(ServerConfig.PlaceSettlements))`. Use it in a test that needs no structure; never in one that asserts
  something about a structure or what lives in one (a vendor, a chest, a mission giver) — there the lean world can make
  an `Assert.Empty` or a "not found" pass for the wrong reason.
- **`repo.AsOlderPaceWorld(config)`** ([Helpers/OlderPaceWorld.cs](../../tests/BlocksBeyondTheStars.Tests/Helpers/OlderPaceWorld.cs),
  #4831) makes the empty save a world from before the new pace: the story's authored thresholds, no wait before "The
  Guardian". Without it a test's world is a new one. Machines and missions count for the story only once somebody has started
  it: a test without a player says `server.BeginStoryForTest()` (#4830).
- **The festivals' clock is pinned.** Every `GameServer` a test builds reads the festival calendar (#3001) at
  [`TestFestivalClock.QuietDay`](../../tests/BlocksBeyondTheStars.Tests/TestFestivalClock.cs) — a day with no festival, set
  once by a module initializer through `GameServer.FestivalClockDefaultForTest` — so the suite never depends on the real date
  (on a festival day the calendar would start a festival pack for every joining player, take the chip and spawn pumpkins).
  A festival test pins its own date with `server.SetFestivalClockForTest(…)`, picks a festival through
  `Metadata.RulesOverride.FestivalPick` or sets `ServerConfig.FestivalsOverride`; `FestivalCalendarTests` guards that the
  quiet day stays quiet. The client suite's `ClientServerHarness` passes `FestivalsOverride = "off"` for the same reason.
- **`*ForTest` seams.** Tests reach server internals through members named `…ForTest` on `GameServer`
  (`AdvanceUptimeForTest`, `BaseAirForTest`, …); the test project also sees `internal` members
  (`InternalsVisibleTo`), so a seam may be `internal`. A feature that moved into a subsystem class
  ([ADR 0019](adr/0019-gameserver-subsystems.md)) keeps its seams on `GameServer` as one-line facades that delegate
  to the system — call `server.XForTest(…)` as before; there is no system instance to reach for. The table-driven parts
  of the server have read-only seams their pinning tests use: `HandledIntentTypesForTest`
  (`IntentDispatchRegistryTests`), `TickScheduleNamesForTest` (`TickScheduleTests`), `PlacementRuleNamesForTest`
  (`PlacementRuleOrderTests`) and `AdminCommandTableForTest` (`AdminCommandGateTests`). Adding an intent, a placement
  rule or an admin verb therefore also updates what that test pins (the intent count, the rule order, the verb's gate).

## What "meaningful" means here (the tautology trap)

A lot of the untested surface is small pure functions whose *constants are the implementation* —
e.g. `FrequencyExtensions.Probability(Rare) == 0.15`. A test that just restates the switch arm
mirrors the code and verifies nothing. **Assert the invariants instead** — the properties that
must survive any future retuning of the numbers:

| Target kind | Meaningful assertions |
|---|---|
| Factor tables (`FrequencyExtensions`) | `Off` is exactly `0` where "off must mean off"; values are **monotone** in enum order; the enum's default level maps to `1.0` for factors documented as "existing worlds unchanged" |
| Primitive types (`Vector3i`, `ChunkCoord`) | equality ↔ hash-code consistency, roundtrips (pack/unpack, parse/format), arithmetic identities |
| Lookup tables (`ServerPresets`, locale keys) | case-insensitivity, unknown name → `null` (not throw), every advertised `Names` entry resolves |
| Validators (`MissionValidator`) | each documented error case produces a problem; a known-good definition produces **zero** problems |
| `Localizer` | active-locale hit, English fallback, unknown key → `[key]` wrap, empty key → empty string |
| Noise / RNG / generators | same seed → same output; output range; seam continuity at the world wrap (see [WORLD_WRAP.md](WORLD_WRAP.md)); **never compare trig-derived floats or golden-hash them** — `sin`/`cos` differ between Windows and Linux libm and the hash will pass locally and fail in CI. Hash integers, or assert structural properties |

If you can't tell which invariants are intended: the XML doc comment on the type is the public
authority on behaviour (see the note on internal specs below), and asking on the issue is
always fine — pointing at an undocumented spot is itself a useful contribution.

## Where behaviour is specified

- The **XML doc comments** on the types themselves — these are kept as the public source of
  truth for intended behaviour.
- The [docs/developer/ index](README.md) has a deep-dive per area (worldgen →
  [WORLD_GENERATION.md](WORLD_GENERATION.md), topology → [WORLD_WRAP.md](WORLD_WRAP.md), …).
- Some comments cite `anf_*.md` files ("technical requirements"). Those are the project's
  **internal German design specs from before open-sourcing; they are not in the public repo.**
  Treat the English summary in the doc comment as the authoritative statement of intent — and
  if a comment leans on such a citation without summarising the rule, that's a doc bug worth
  reporting (or fixing in your PR).

## CI rules that will bite you

CI treats **warnings as errors** (Roslyn + Meziantou + VS.Threading analyzers). The recurring
first-PR traps:

- Async test methods need an `Async` suffix (**VSTHRD200**).
- Don't `await` a `TaskCompletionSource.Task` in tests (**VSTHRD003**) — use a `SemaphoreSlim`.
- **A test that never returns turns its job red and is named** (#3792). Every `dotnet test` of the workflows runs
  with `--blame-hang --blame-hang-timeout 15m --blame-hang-dump-type none`: once **no** test has started or
  finished for 15 minutes the run aborts, the step fails, and the job log says *"The test running when the crash
  occurred:"* followed by the test's name (a `Sequence_*.xml` with the order of the run is uploaded beside the
  `.trx` files). It is an inactivity timer — a long shard is fine, and so is a test that is merely billed for
  queue time. The jobs also have a `timeout-minutes` (shards 45, lanes 30, the store gate 150) for a hang outside
  a test. Before this a hanging shard ran until someone cancelled it, and a cancelled job leaves no log at all.
  To see it locally: `dotnet test … --filter <your test> --blame-hang --blame-hang-timeout 20s
  --blame-hang-dump-type none`.
- **A shard that crawls ends by itself and says why** (#3797). The hang detection above does not see a test
  host that still finishes a test now and then — and that is what happened twice on 2026-11-18: 36–40 minutes
  in the Test step, no reaction to a cancel for five minutes, and a job cancelled from outside (by hand or by
  `timeout-minutes`) leaves **no log and no artifact**. So the Test step of `tests.yml` runs
  [`scripts/ci-test-watchdog.sh`](../../scripts/ci-test-watchdog.sh) beside `dotnet test`:
  - every minute one line — `[watchdog 07:00] test host: 5120 MB, 380% CPU | runner memory: used …, available …,
    swap used … | load …`. Read the trend: memory climbing towards the runner's 16 GB with swap in use means the
    shard's tests hold too much at once; CPU near 0 % with idle load means the threads wait on each other.
  - after 25 minutes: the busiest processes, the **managed stacks of the test host** (`dotnet-stack`), then it
    stops the host. `dotnet test` fails by itself, names the tests that were running and writes the `.trx` of
    what had finished; log and artifacts survive. Look for many threads in the same `Monitor.Enter` / lock
    frame (a shared static cache, see below), or in `Wait`/`Result` (sync over async).
  - The script refuses to run outside GitHub Actions: it stops every test host on the machine.
- **Stop your server — a forgotten `Stop()` no longer costs the suite its memory, but it is still yours to
  call** (#3799). A server starts two chunk-generation threads on its first streaming pass, each with its own
  generator (20–45 MB). Until 2026-11-18 a server that a test dropped without `Stop()` stayed alive **whole**:
  the threads held the pool, the pool its finished jobs, a job its world, and the world's block events the
  server. About half of the suite does that; the watchdog's first run showed 118 such threads after 1101 tests
  and a test host growing by 1.5–2 GB a minute — that was the crawl. Now the threads see only their queues
  (`ChunkGenerationPool.Crew`), so a dropped server is collected, and the pool's guard ends its threads
  (`ChunkGenerationPoolTests.ADroppedServer_IsCollected_AndItsWorkerThreadsEnd`). That test also fails when
  something else starts to hold a dropped server — a static list, a timer, an event of a longer-lived object;
  if you add one of those to the server, release it in `Shutdown()` **and** make sure it does not hold the
  server. Still call `server.Stop()` in a `finally` or `Dispose()`: it saves, closes the transport and frees
  the threads at once instead of at the next collection.
- Any test not marked `[Trait("Category", "Slow")]` must finish **well under 120 s** — the PR
  gate ([`scripts/check-test-durations.py`](../../scripts/check-test-durations.py)) fails on it.
  Use the `Slow` trait for soak/heavy-worldgen tests; they still run on every push to `main`.
- Don't rely on `dotnet test -v minimal` output to check for warnings — it hides them. Do a
  clean `dotnet build -warnaserror` (see AGENTS.md "Local verification after changes").
- The suite pins `maxParallelThreads: 4` ([xunit.runner.json](../../tests/BlocksBeyondTheStars.Tests/xunit.runner.json))
  — heavy worldgen tests funnel through shared caches; don't "fix" a slow local run by raising it.
- **A test that does real I/O belongs in `[Collection(RealTimeSensitiveCollection.Name)]`.** With
  `maxParallelThreads` set, xunit serves the whole assembly from one FIFO queue and posts every
  collection into it up front, so an `await` that actually yields (an HTTP round trip, a socket
  read, a real-time server loop) has its continuation queued *behind every collection that has not
  started yet*. It resumes when the queue drains — near the end of the shard — and the test is
  billed for the wait, even though nothing is stuck and the runner stayed busy the whole time.
  That is how a 1 ms loopback request came to be measured as 134 s and failed the duration
  guardrail (#1362). The
  [collection](../../tests/BlocksBeyondTheStars.Tests/RealTimeSensitiveCollection.cs) is declared
  `DisableParallelization`, so its classes run in the runner's sequential phase where the queue is
  empty; it costs a few seconds of serial window. Marking such a test `Slow` instead would hide
  the symptom and drop the coverage from every PR.
  - **The wait can also fail the test, and a longer timeout is no cure** (#4177). When the other side of the
    awaited step runs a clock of its own, that clock runs out while the test sits in the queue. The browser
    gateway drops a connection that has not sent its first message within the handshake window; the gateway's
    socket tests set that window to ten minutes as load-proofing, were marked `Slow`, and one of them still
    failed on `main` four times within a week — in its first send, with "Broken pipe" — whenever its class started
    early in a shard that then ran for more than ten minutes (609 s billed in the failed attempt, 267 s in the
    green re-run of the same commit; the test's own work takes a few seconds). The four classes are in the
    collection now and run on every pull request again.
  - **Wrap the first awaited step of such a test in `RealTimeSensitiveCollection.NoQueueWaitAsync(...)`.** It
    measures only the time between the end of the step and the test's next line, and fails above 10 s with a
    message that names the collection — so a class that leaves the collection says so, instead of failing
    somewhere else minutes later.
  - **Queue wait is not load for the shard packer** (#4178). A trx bills the wait to the test, and
    `partition-tests.py weights` takes it for seconds of work: four classes once stood for 1,857 of the Slow
    tier's 3,781 weighted seconds without using a CPU, the packer handed their shards that much less real work,
    and those were the three shortest shards of every full-tier run (7:34 against 13:28 for the longest). When a
    class shows minutes for a test you know to be quick, fix the test before you refresh the weights.
  - **The client suite has the same queue and its own collection of the same name** (#4180,
    [CLIENT_TESTING.md](CLIENT_TESTING.md) § Tier 1). The two test projects do not reference each other, so the
    guard helpers exist only here.
- **A test that sets or reads the `BBS_*` server variables belongs in
  `[Collection(ServerConfigEnvironmentCollection.Name)]`.** Environment variables are process-wide: the config tests
  set them for a moment, and anything that loads `ServerConfig` from the environment — `ApplyEnvironment`, every
  `AdminService.LoadConfig` — reads them, so a reader in another collection picked up a value now and then (#2923).
  The collection orders its members one after another; a guard test
  ([ServerConfigEnvironmentCollection.cs](../../tests/BlocksBeyondTheStars.Tests/ServerConfigEnvironmentCollection.cs))
  fails for a class that touches them from outside it.
- **A test that is slow only next to other tests may be starving on a shared world-gen cache.**
  `WorldGenerator` keeps its per-world derived data (calibration, river field …) in process-wide
  caches. When such a cache builds — or merely looks up — under one static lock, a test that creates
  world after world holds that lock almost continuously, and `Monitor` is not fair: every other world
  in the test host stalls on its per-column lookups. That was the PR gate's shard 7 tripping the 120 s
  guard on a different test each run (#2455) — server tests measured 106–166 s next to
  `OilSeepsWorldTests` and `SettlementStampTests`; locally the same four classes went from 375 s to
  166 s once the caches stopped building under their lock. A new shared cache goes through
  `WorldDataCache<T>` (the lock only guards the bookkeeping; a missing entry is built outside it, once
  per key) plus an instance `WorldSlot<T>` for the lock-free hit
  ([WorldGenerator.SharedCaches.cs](../../src/BlocksBeyondTheStars.WorldGeneration/WorldGenerator.SharedCaches.cs)).
- **Landing pads are searched once per content object and key** (#4300): a second server built on the same
  `GameContent` with the same seed, start body, `MaxPlayers` and world settings takes the first one's pads instead of
  searching. A test that times or counts the pad search (pond-level searches, river-field builds during "landing pads")
  must load its own content or call `GameServer.ForgetSharedPadResultsForTest(content)` first. Changing a planet
  definition on a content object is safe (it is part of the key); other content changes need their own content object
  anyway. Details: [WORLD_GENERATION.md](WORLD_GENERATION.md) § 22.
- **Open every SQLite connection with `Pooling=False`, and never call `SqliteConnection.ClearAllPools()` in
  production code.** `ClearAllPools()` clears the pools of the *whole process*: a pooled connection that
  another test class is just opening can lose its native handle to it — an `ObjectDisposedException:
  'SQLitePCL.sqlite3'` on the first statement after `Open()` (#2768; 126 failures in 43 342 pooled opens
  beside a clearing thread, none unpooled). Our connections live long anyway (the world repository, the
  WorldHost registry and the report store keep one open) or are one-shot reads, so a pool gains nothing,
  and disposing an unpooled connection releases its file by itself.
  [`SqlitePoolingGuardTests`](../../tests/BlocksBeyondTheStars.Tests/SqlitePoolingGuardTests.cs) enforces both
  rules for `src/` and this test project. The older `ClearAllPools()` calls in test cleanups have nothing
  left to clear and no longer need copying.
- **A test that skips ticks must not depend on a wall-clock budget.** `AdvanceUptimeForTest` moves the clock
  without running the ticks in between — and those ticks are what guarantees time-sliced work (an air fill,
  for example) its progress. A result asked for right after it is only as far as the budget of *one* call
  got on this runner. On a busy CI runner that was not far enough: the tutorial's sealed-room step failed
  at random (#2769, the same class as #2662). Either drive the real ticks, use a seam that runs the work to
  the end (`BaseAirForTest`), or give the server a budget that never binds (`AirTickBudgetMsForTest`) when
  the code under test must start the work itself. The same holds for the ticks a test *does* run: a result
  read right after a world change must not hinge on how far the budget got. Since #2870 the query that starts
  an air refill works a fixed minimum of it (an ordinary room is answered at once on any runner). To check a
  test against a busy runner, run it once more with a zero budget (`AirTickBudgetMsForTest = 0`) — the
  deterministic stand-in for a starved clock; that is how #2870's one stale tick was reproduced locally.
- **Methods and files may not grow past the code-health baseline (#2896).**
  [`CodeHealthRatchetTests`](../../tests/BlocksBeyondTheStars.Tests/CodeHealthRatchetTests.cs) parses every `*.cs`
  under `src/` and `client/Assets/BlocksBeyondTheStars/Scripts/` with Roslyn (syntax only, a second or two) and
  counts per file the methods, constructors and operators longer than **60 lines** and whether the file is longer
  than **1000 lines**. The committed baseline
  [`Fixtures/code_health_baseline.json`](../../tests/BlocksBeyondTheStars.Tests/Fixtures/code_health_baseline.json)
  holds those counts, one line per file. The gate fails when a file's long-method count *grows* or a file newly
  crosses 1000 lines — split the method or the file instead of growing it. A file that is already over 1000 lines
  may keep growing (its `lines` value is informational). When counts *shrink*, the gate passes and prints the
  rebase command, so the PR that split a method records it. Rebase (a shrink, or a reviewed exception such as a
  refactor that moves a long method into a new file) with
  `BBS_CODE_HEALTH_REBASE=1 dotnet test tests/BlocksBeyondTheStars.Tests/BlocksBeyondTheStars.Tests.csproj --filter FullyQualifiedName~CodeHealthRatchetTests.SourceTree_DoesNotGrowPastTheBaseline`
  (PowerShell: `$env:BBS_CODE_HEALTH_REBASE=1; dotnet test …same arguments…; Remove-Item Env:BBS_CODE_HEALTH_REBASE`);
  the run rewrites the file and fails once on purpose, the next run passes. Rebase from a clean tree (no untracked
  `.cs` files under the scan roots — they would be baked in), never hand-edit the baseline, and resolve a merge
  conflict in it by taking either side and rerunning the rebase. Blind spots: client scripts are parsed with the
  desktop player's symbols (`UNITY_STANDALONE`, `UNITY_STANDALONE_WIN`, `UNITY_64`, `UNITY_2020_2_OR_NEWER`,
  `BBS_VOICE`), so code behind `#if UNITY_EDITOR` or `#if UNITY_WEBGL && !UNITY_EDITOR` is not measured; `src/` is
  parsed with no symbols (the `#if NET…` sites measure their netstandard branch); local functions, lambdas and
  accessors count toward their method or not at all, so a top-level-statement `Program.cs` shows no long methods;
  `client/Assets/BlocksBeyondTheStars/Editor`, `client/Assets/Tests` and the git-ignored `*.Generated.cs` files are
  not scanned. A parse error fails the gate too: if the compiler accepts newer C# than the parser knows, raise
  `Microsoft.CodeAnalysis.CSharp` in the test project to the SDK's Roslyn version.
- **`GameServer` may not gain state (#4294).** The same class holds a second gate,
  `GameServer_DoesNotGainStatePastTheBaseline`
  ([CodeHealthRatchetTests.GameServerState.cs](../../tests/BlocksBeyondTheStars.Tests/CodeHealthRatchetTests.GameServerState.cs)):
  it counts the instance fields, field-like events and auto-properties declared directly in `partial class GameServer`
  over every `src/BlocksBeyondTheStars.GameServer/GameServer*.cs` (`GameServer.Systems.cs` exempt; `const`, `static` and
  nested types not counted) and fails when the **total** rises above the one number in
  [`Fixtures/gameserver_state_baseline.json`](../../tests/BlocksBeyondTheStars.Tests/Fixtures/gameserver_state_baseline.json).
  A new feature keeps its state in a subsystem class behind `IServerHost`
  ([DEVELOPER.md § Starting a new feature as a subsystem](DEVELOPER.md#starting-a-new-feature-as-a-subsystem)). It
  shrinks and rebases like the code-health baseline, with the same `BBS_CODE_HEALTH_REBASE` variable and its own filter
  (`FullyQualifiedName~CodeHealthRatchetTests.GameServer_DoesNotGainStatePastTheBaseline`) — the test prints both
  commands.
- **The big client classes may not gain state (#4319).** A third gate,
  `ClientClasses_DoNotGainStatePastTheBaseline`
  ([CodeHealthRatchetTests.ClientClassState.cs](../../tests/BlocksBeyondTheStars.Tests/CodeHealthRatchetTests.ClientClassState.cs)),
  counts the same kinds of members per top-level class under `client/Assets/BlocksBeyondTheStars/Scripts`, summed over
  its partial files, and lists every class above 60 in
  [`Fixtures/client_class_state_baseline.json`](../../tests/BlocksBeyondTheStars.Tests/Fixtures/client_class_state_baseline.json).
  It fails when a listed class grows or another class newly crosses 60 (`ClientSettings` and `RigViews` exempt). Routes
  for new state: [DEVELOPER.md § Starting a new client feature as its own class](DEVELOPER.md#starting-a-new-client-feature-as-its-own-class).
  Rebase filter: `FullyQualifiedName~CodeHealthRatchetTests.ClientClasses_DoNotGainStatePastTheBaseline`.
  `--filter FullyQualifiedName~CodeHealthRatchetTests` runs all three gates and the counters' own tests.

## Joins built by hand need the content fingerprint (#2222)

The server refuses a join whose content fingerprint is missing or different. A test that builds a `JoinRequest`
itself must set `ContentFingerprint = TestJoin.Fingerprint` (or the fingerprint of the content its server uses);
`ContentFingerprintTests.EveryJoinATestBuildsByHand_NamesAFingerprint` names every line that does not. A test that
changes the block set fails `SaveCompatibilityTests.ChangedBlockSet_NeedsANewSaveVersion` — see DEVELOPER.md
§ "Adding or removing a block".

## PostgreSQL tests and the repository contract (#4296)

The PostgreSQL tests — `PostgreSqlRepositoryTests`, the `PostgreSql_*` cases of `PlayerReportPersistenceTests` and
`StructureOverlayTests`, and the `postgres` rows of `RepositoryContractTests` — run only with
`BBS_POSTGRES_TEST_CONNECTION_STRING` set; without it they return at once, so an ordinary run needs no database.
Locally, against a throwaway container:

```powershell
docker run --rm -d --name bbs-pg -e POSTGRES_PASSWORD=<pw> -p 55432:5432 postgres:16-alpine
$env:BBS_POSTGRES_TEST_CONNECTION_STRING = 'Host=localhost;Port=55432;Username=postgres;Password=<pw>;Database=postgres'
$env:BBS_POSTGRES_TESTS_REQUIRED = '1'
dotnet test tests/BlocksBeyondTheStars.Tests -c Release --filter "FullyQualifiedName~.PostgreSqlRepositoryTests.|FullyQualifiedName~.RepositoryContractTests."
docker stop bbs-pg
```

`BBS_POSTGRES_TESTS_REQUIRED=1` turns a missing connection string or a server that does not answer into a failure
instead of a silent return; the CI job "PostgreSQL tests" (`postgres-tests` in `ci.yml`) sets both variables against
a `postgres:16-alpine` service container, and `Tests passed` requires it. A new PostgreSQL test reads the connection
string through `PostgresTestDatabase.ConnectionStringOrSkip()` (`Helpers/PostgresTestDatabase.cs`, which also drops the
test's schema) and returns when it gets null — never through `Environment.GetEnvironmentVariable` directly, or the
switch cannot reach it.

`RepositoryContractTests` is the one place that runs every area of `IWorldRepository` on all three repositories —
Memory (reopened through its snapshot blob), SQLite and PostgreSQL — writing, reopening the save and reading back.
The two SQL repositories share their statements in `SqlWorldRepository`; a new repository method gets its round trip
there, so it is proven on both dialects in the same PR.
