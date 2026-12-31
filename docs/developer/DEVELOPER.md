# Developer Guide — Building & Verifying the Game

How to build **Blocks Beyond the Stars** from source, how to tell whether a build is
actually fresh, and the known build pitfalls that compile fine but silently break in the
built player. Contributor rules (language, architecture, conventions) live in
[AGENTS.md](../../AGENTS.md); current project status lives in [TODO.md](../../TODO.md).

## Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.x | builds the server, shared libs, tests and tools (all projects target `net10.0` / `netstandard2.1`) |
| Unity Editor | 6.7 (6000.7.x, see `client/ProjectSettings/ProjectVersion.txt`) | required only for the client build; the Windows scripts find it via `scripts/resolve-unity.ps1` (Hub default `C:\Program Files\Unity\Hub\Editor\<version>`, per-user `%USERPROFILE%\Unity\Editors\<version>`, or `$env:UNITY_EDITOR_PATH`); Linux looks in `/opt/Unity/Hub/Editor/*/Editor/Unity`. Unity 6.4+ are *Supported* releases patched only until the next one ships, so the pin moves with Unity's cadence |
| Windows | 10/11 | for the Windows client build; the dedicated server also publishes for Linux |
| Linux | any modern distro | for the Linux client build and/or server hosting |
| PowerShell | 7+ | for the Windows `scripts/*.ps1` build scripts |
| Bash | 4+ | for the Linux `scripts/*.sh` build scripts |

## Server, tests, tools (.NET)

```powershell
dotnet build BlocksBeyondTheStars.sln                       # build everything
dotnet test                                                 # run all xUnit tests
dotnet run --project src/BlocksBeyondTheStars.GameServer    # local dedicated server (UDP 31415)
dotnet run --project src/BlocksBeyondTheStars.Api           # admin UI (http://127.0.0.1:31416)
```

## Running the tests

```powershell
dotnet test                                # all .NET xUnit suites (server/shared + headless client<->server)
./scripts/run-tests.ps1                     # selectable runner — default: fast .NET suites only (Windows)
./scripts/run-tests.ps1 -Suites All         # + the Unity Editor suites (EditMode + PlayMode-vs-real-server)
./scripts/run-tests.ps1 -Suites ClientCore  # just the headless client<->server integration tests
./scripts/run-tests.ps1 -Coverage           # .NET suites with a coverage report (TestResults/)
```

```bash
./scripts/run-tests.sh                      # selectable runner — .NET suites only (Linux)
./scripts/run-tests.sh --suites All         # both .NET suites (Dotnet + ClientCore)
./scripts/run-tests.sh --suites ClientCore  # just the headless client<->server integration tests
```

CI runs these suites **two-tiered** (`.github/workflows/ci.yml`): pull requests skip the statistical /
soak tests marked `[Trait("Category", "Slow")]` for a fast gate, while every push to `main` — and
`release.yml` before publishing — runs the complete suite. Reproduce the fast PR tier locally with
`dotnet test --filter "Category!=Slow"`. On top of the tiering, CI **shards the server suite across a
12-runner matrix** (#716; four → six in #1254, six → ten on 2026-10-09, ten → twelve on 2026-11-14): the suite is CPU-bound and already scales ~perfectly with cores in-process
(`xunit.runner.json` pins `maxParallelThreads: 4`, see #536), so the only way to go faster is more
runners. The matrix lives in the reusable `.github/workflows/tests.yml` (#1067), called by `ci.yml`
(PRs: fast tier + `-warnaserror` + duration guardrail; pushes to main: full tier) by `release.yml`
(the release gate: full tier, no `-warnaserror`) and by `glitch-only.yml` (the gate of an out-of-band store upload,
same settings; since 2026-12-31) — so all three run the identical build/filter/verify steps
and the release gate finishes in ~10 min instead of the 33–36 min a single runner took. Every test job has a time
limit and hang detection (#3792): a test that never returns fails its job within 15 minutes of silence and is named
in the log — see [SERVER_TESTING.md](SERVER_TESTING.md) § *CI rules that will bite you*.
`scripts/partition-tests.py` deterministically packs test classes onto shards with **tier-aware
weights** (`scripts/test-shard-weights.json` = fast-tier seconds, `test-shard-weights-slow.json` = the
`Slow` tests' seconds per class; `--tier fast|full` picks the sum that matches the run) and shard 1
cross-checks `--list-tests` output so every test provably runs on exactly one shard. Shard 1 also
carries `Client.Tests` and that cross-check, and the packer pre-loads it with that fixed cost so it
gets correspondingly less server work.

The weights **decay**, and silently: a class with no entry is guessed at 10 s, so a batch of new test
classes lets the packer keep reporting a perfectly balanced split it cannot deliver. That is exactly
what happened after the #1197 feature batch — one shard ran 804 tests / 1283 s while another ran
455 / 599 s, both "predicted" at ~850 s, and the PR gate's tail shard sat at ~7:40. Two guards now
keep it honest: every class weight carries a small floor (so near-zero classes are not *free* and
cannot all pile onto one shard), and shard 1's verify step fails the **PR** gate once more than 5 % of
the predicted load is guesswork (`--weight-drift-guard`; off for the release gate — a release must not
fail on bookkeeping). When it trips, or whenever shard durations drift apart, refresh the weights —
and **take each tier's numbers from a run of that tier**: a trx duration is wall clock under
`maxParallelThreads: 4`, so fast-tier seconds measured inside a full-tier run carry the contention of
the multi-minute `Slow` tests running alongside and mispredict the PR gate (measured out-of-sample:
1.53× spread from full-tier weights vs 1.01× from fast-tier weights). Download the
`test-results-shard-*` artifacts of a full-tier run **and** of a pull request, then pass the full run
first and the PR run second — last file wins per test, so the `Slow` classes keep their full-tier
numbers while every fast test is overwritten by the PR measurement:
`partition-tests.py weights --trx full/*/server.trx fast/*/server.trx --slow-list slow.txt --write`
(see the script header). `partition-tests.py show --shards 12 --tier fast` prints the resulting
assignment and per-shard load. Re-measure shard 1's extra load at the same time (`SHARD1_FIXED_COST`:
the `clientcore.trx` wall clock plus its extra build, × ~3.7) — it stayed at a 16 s guess while the
client suite grew to ~2 min, and shard 1 became the tail.
The drift guard has a blind spot: it prices every unweighted class at the 10 s guess, so it cannot see
that a new class is heavy. On 2026-11-24, 111 unweighted classes came to only 4.4 % of the predicted
load — under the budget — while one new `Slow` class among them (`EarthRailClearanceTests`) really
cost 245 s; the slowest shard ran 18 min on the PR gate and 19 on main, the fastest 10–11. So refresh
after every feature batch that adds heavy or `Slow` test classes, not only when the guard trips. The
`slow.txt` list needs no build: every test that appears in the full-tier trx files but in none of the
PR run's is a `Slow` one (the PR gate filters `Category!=Slow`).
The weights have a second blind spot (#4178): a trx bills a test for the time its continuation waits in
xunit's queue, and that reads as weight although no CPU does anything. Until 2026-12-03 four classes of
real-socket tests carried 1,857 of the Slow tier's 3,781 weighted seconds that way; their shards got that
much less real work and were the three shortest of every full-tier run (7:34, against 13:28 for the
longest). A quick test that shows minutes in a trx belongs in `RealTimeSensitiveCollection`, not in the
weight file — see [SERVER_TESTING.md](SERVER_TESTING.md) § *CI rules that will bite you*.

Balance buys back the *tail*, not the suite: at ~4100 fast-tier CPU-seconds even a perfect partition
still needed ~6 min over four runners, which is why #1254 widened the matrix to **six** — the repo is
public, so `ubuntu-latest` minutes are not billed and the only real cost of another shard is one more
copy of the ~100 s build. The suite kept growing: the fast tier stood at 2 549 predicted seconds in
August 2026, 9 128 in mid-September and **14 100 on 2026-10-07** (436 classes, +55 % in four weeks — every
server-starting test class adds 50–300 s). Six shards then carried ~2 350 s each: a 10–12 min tail on a
normal runner and 14–16 min on a slow one (GitHub-hosted runners vary by ~1.5× within a day — the same
shard built in 71 s and 100 s on two consecutive runs), where the per-test 120 s guardrail started tripping
on tests that were merely waiting in the xunit queue or the WorldGenerator lock convoy. So on 2026-10-09 the
matrix went to **ten**: ~1 400 s per shard, a 7–8 min tail, and shorter shards also shrink the waits the
guardrail misreads. Twelve would buy only one more minute; a PR run now launches 21 jobs in parallel
across its four workflows. The shard count lives in exactly one place, the `matrix.shard` list in
`tests.yml`; `strategy.job-total` feeds it to `partition-tests.py`, so the matrix and the packer cannot
disagree. Below ~5 min the lever is cheaper tests, not more runners.

**2026-11-14: twelve.** Terrain generations 40–42 (geography, grown settlements, giant wrecks) made every
world boot dearer, and the fast tier reached **~21 300 test-seconds** (the weights of 2026-11-10 still
said 15 300). On those stale weights ten shards ran 9–17.5 min: one carried 1 636 test-s, another 2 670,
and shard 1 had the Client.Tests suite (by then 3 682 tests, ~2 min) on top of a full share, because the
packer still credited it with 16 s. Refreshed weights, `SHARD1_FIXED_COST` 60 → 600 and twelve shards:
~1 800 test-s each, ≈ 8 min of tests plus ~2–3 min build. A PR run now launches about 23 jobs across its
workflows; with GitHub's concurrency limit a second PR running at the same time queues a few of them.

**2026-12-08: weights go stale in the other direction too.** The refactoring package (#4305) let the tests share one
copy of the game content and gave the tests that need no structures a lean world. The fast tier came down from
~27 900 test-seconds to **~19 100** although 86 test classes were added — but not evenly: some classes lost 150–220 s,
others gained 100–190 s. On the old weights the PR gate's shards ran 6:29–13:44 and the main run's 9:39–15:12; the
drift guard stayed silent, because it only counts classes without a weight. Priced with the measured seconds, the
refresh takes the fast tier from 918–2 285 test-s per shard (2.49×) to 1 645–1 656 (1.01×) and the full tier from
1 355–2 212 (1.63×) to 1 808–1 828 (1.01×). `SHARD1_FIXED_COST` went 600 → 800: Client.Tests has grown to 6 369
tests (2.4 min), and shard 1 also runs the lane-filter check. So refresh after a change that makes many tests
cheaper, not only after one that adds heavy ones. And do not expect the predicted 1.01× on the clock: the first two
real runs took 8:44–13:03 and 8:16–14:25 per shard (before 6:29–13:44). GitHub's runners differed by up to 1.7× within
one run (a build step of 1:58–3:16), and a slow runner stretches every test's seconds; divided by the build time of
the same runner, the test steps spread 1.27× and 1.29× (before 1.56×). A refresh lifts the short shards towards the
middle; the tail belongs to the runner.

**2026-12-31: the drift guard went red.** 96 of 1 188 test classes had no weight (78 of them from releases that had each
stayed below the budget), 5.2 % of the predicted load. The refresh took the Slow seconds from the last `main` run and
the fast seconds from two PR runs; the red run itself still measures every new class on the shards that did not stop at
the guard. Judged by the new seconds, the fast tier (~20 700 test-seconds) goes from 1 372–2 487 test-s per shard
(1.81×) to 1 864–1 874 (1.01×). `SHARD1_FIXED_COST` went 800 → 1100: Client.Tests has grown to 11 121 tests (4 min).

`run-tests.ps1` selects suites via `-Suites` (`Dotnet`, `ClientCore`, `UnityEdit`, `UnityPlay`, `All`); the
Unity suites are opt-in so they don't slow the common loop, and need `Unity.exe` (pass `-UnityPath` if not at
the path `scripts/resolve-unity.ps1` finds). The client is tested against the **real** server at three tiers — the design,
the `Client.Core` split, and the per-tier prerequisites are documented in
[CLIENT_TESTING.md](CLIENT_TESTING.md).

## Continuous integration (pull requests)

Every pull request (and every direct push to `main`) is gated by
[`.github/workflows/ci.yml`](../../.github/workflows/ci.yml). It runs on `ubuntu-latest` and is fast and
free — **no Unity, no license** — because it only exercises the two headless .NET suites:

```
tests/BlocksBeyondTheStars.Tests        # Dotnet  — server/shared xUnit
tests/BlocksBeyondTheStars.Client.Tests # ClientCore — real NetworkClient ↔ in-process GameServer
```

These are the same two suites `run-tests.ps1` / `run-tests.sh` run by default. Two deliberate choices:

- **It targets the test projects directly, not `BlocksBeyondTheStars.sln`.** The solution also contains the
  WinForms launcher (`net10.0-windows`), which cannot build on the Linux runner; building the test projects
  pulls in exactly their dependencies (server/shared/`Client.Core`/`Launcher.Console`) and nothing Windows-only.
- **Warnings fail the PR.** The build step runs with **`-warnaserror`**, so any compiler or analyzer warning
  breaks the check — even though the local build keeps `TreatWarningsAsErrors=false`
  ([Directory.Build.props](../../Directory.Build.props)) for a friction-free dev loop. The tree currently
  builds clean (0 warnings), so this only guards against regressions. The `.trx` results are uploaded as a
  run artifact for inspection.
- **Methods and files may not grow.** `CodeHealthRatchetTests` (in the server suite, so it also runs for
  client-only changes) fails when a file under `src/` or `client/Assets/BlocksBeyondTheStars/Scripts/` gains a
  method over 60 lines or newly crosses 1000 lines beyond its committed baseline — split instead of growing; the
  rebase command and the rules are in [SERVER_TESTING.md](SERVER_TESTING.md) § "CI rules that will bite you".
- **Docs-only changes skip the build — without blocking the PR.** A small `changes` job lists the PR's
  changed files (via the GitHub API) and sets `nondocs=true` if any file is not documentation (Markdown,
  `docs/**`, licences, issue/PR templates). If it is docs-only, the heavy `build-test` and `format` jobs are
  skipped via their `if:`. The workflow still **runs** (so the checks always report), and a *skipped* required
  job counts as a pass — so the gates stay green on a docs PR instead of stalling. Any code/content file makes
  it build for real; `data/**` counts as code (it feeds tests, e.g. the en/de locale-parity test and the
  `CommunityLocaleTests` guards for contributed locales such as `it.json`).
  (The detection is an explicit `case` match, not `dorny/paths-filter` — that action's `some`-glob semantics
  made a `**/*` + `!doc` list evaluate true for every diff, so docs PRs never actually skipped.)
- **Narrow lanes: a few kinds of PR run a handful of test classes instead of the matrix.** The same `changes`
  job names a `lane`. When the whole non-doc diff stays inside files that only a known set of test classes can
  observe, the matrix is skipped and the `lane-tests` job builds the server test project and runs just those
  classes:

  | Lane | The diff is nothing but | Runs | `format` |
  |---|---|---|---|
  | `whatsnew` | `data/whatsnew.json`, `data-online/whatsnew/*.json` (the two PRs of every release) | the classes of `scripts/lane-test-filter.py whatsnew` | skipped |
  | `client` | `client/**`, `src/BlocksBeyondTheStars.Client.Core/**`, `tests/BlocksBeyondTheStars.Client.Tests/**`, the code-health baseline | the classes of `scripts/lane-test-filter.py client`, and beside them the **whole** Client.Tests suite (`lane-client-tests`) | runs |

  The `client` lane rests on the project graph: the server test project does not reference `Client.Core`, so
  on such a PR its binary is the one `main` already tested, and a server test can only notice the diff by
  reading repository files. The lane therefore runs every server class that reads anything outside `data/` —
  the marker is each route to the repository root (`TestPaths.RepoRoot()` and its siblings, a walk of its own,
  a step to a parent folder). Three rules keep that true: `verify` fails when the project graph gains the
  reference; it fails when a marker-matching file declares no test of its own (a **helper**: the classes using
  it carry no marker) without being listed, with the reason, under `known_helpers` in the script; and a class
  that uses a static member of a marker-matching test class joins the lane by itself, transitively
  (`StoryPackValidationTests.Context` checks story packs against `client/Music` for a dozen classes), unless
  the member is listed under `harmless_members`. Images under
  `client/` still count as documentation, as before the lane. Unity is not built on this lane either — the
  local `build-client` run stays mandatory for `client/Assets/**` changes.

  Everything else — including a diff that mixes two of these groups, and a file renamed into or out of a
  lane's folder (a rename counts under both its paths) — is lane `full`. So is a translation PR (nothing but
  `data/locales/*.json`): it had a `locales` lane of its own until #4277, but the marker scan over the locale
  readers had grown to 124 classes, which no longer fit the job's 30-minute limit (the sharded matrix takes about
  11), and the lane skipped Client.Tests, dozens of whose classes read the locale tables. Each filter script is a marker scan
  over the test sources (the path fragment or call a reader normally writes) plus a hand list for consumers a
  scan cannot see, e.g. a class that reaches the files through a shared helper. Its `verify` mode runs first in
  the lane job **and** on shard 1 of every PR's matrix, so the PR that breaks a filter is the one that goes
  red, not the next PR that would have taken the lane. The lane jobs also fail on a lane they do not know and
  on a run that executed no test. A lane
  is only as good as the claim "nothing else reads these files": check it once by overwriting the lane's files
  with invalid content in a throw-away commit of a PR that runs the full matrix — every class that turns red
  belongs in the lane (a test that only reacts to a file appearing or vanishing needs the same with a file
  added and one removed). That was done for `whatsnew` (13 750 tests, the three failures all in
  `WhatsNewContentTests`) and deliberately not for `client`. An under-selected lane cannot reach a release (the push to `main` and the release
  gate run the whole suite), but it can redden `main` after the merge. To add a lane: one `case` arm and one
  value in `detect-doc-only.yml`, its filter in `lane-tests`, its `verify` in `tests.yml`, its name in the
  `Tests passed` fan-in.
- **PostgreSQL runs against a real database.** The SQLite and PostgreSQL repositories share one SQL base class
  (`SqlWorldRepository`, #4296), so a shared statement must hold on both dialects — but the matrix shards have no
  database, and there the PostgreSQL tests return without running. The `postgres-tests` job ("PostgreSQL
  tests") starts a throwaway `postgres:16-alpine` service container (with a `pg_isready` health check), builds
  the server test project and runs `PostgreSqlRepositoryTests`, `RepositoryContractTests` (one round trip per
  repository area on Memory, SQLite and PostgreSQL), `PlayerReportPersistenceTests` and `StructureOverlayTests`
  with `BBS_POSTGRES_TEST_CONNECTION_STRING` and `BBS_POSTGRES_TESTS_REQUIRED=1` — the second makes a missing
  connection string or a silent server fail every PostgreSQL test instead of passing it vacuously. It is gated
  like the matrix (skipped on docs-only PRs and on the narrow lanes) and `Tests passed` requires it wherever the
  matrix runs, so it gates merges without a change to the branch protection.

It is **safe as a required status check** via the `Tests passed` fan-in job: the build-test shards are a
matrix (names carry the shard index, so they can't serve as required checks themselves), and `Tests passed`
runs `if: always()` and accepts exactly one combination per lane — all shards and the PostgreSQL job green on
`full` (and on a push to `main`), every test job skipped on a docs-only PR, the lane's job(s) green with the
matrix and the PostgreSQL job skipped on a narrow lane — always with the `changes` helper itself green. So a docs-only PR is never left waiting on a missing
status, the usual failure mode of a plain `paths-ignore` skip, and no PR with a code or content change
passes without its tests having run. (Require
`Tests passed`, **not** the shard jobs or the `Detect code changes` helper.)

The **Unity** suites (`UnityEdit` / `UnityPlay`) are **not** in CI — they need the Editor and stay local/opt-in
(run them with `./scripts/run-tests.ps1 -Suites All` before a client-affecting change). The release build
([`release.yml`](../../.github/workflows/release.yml)) is a **separate** workflow that triggers only on tags;
it does not run tests, so the PR gate is where correctness is checked before merge.

> **Required status checks on `main`** (branch protection): `Tests passed`,
> `Format (dotnet format)`, `ruff (Python ai-backend)` and `actionlint (workflows)` — all four must pass
> before merge (CodeQL runs on PRs but is not a required check, contrary to what this doc used to
> claim — verified against the live branch protection 2026-08-04). The `Detect code changes` helper and the individual
> `Build + test (shard N/4)` matrix jobs are intentionally **not** required (only require jobs that always
> report under a stable name; `Tests passed` fans the matrix in). `strict` is off (no forced
> rebase) and `enforce_admins` is off (an owner can still `gh pr merge --admin` in an emergency).

### Other PR checks: format, lint, CodeQL

Beyond build+test, three more gates run on PRs:

- **`Format (dotnet format)`** — a second job in [`ci.yml`](../../.github/workflows/ci.yml) runs
  `dotnet format --verify-no-changes` against [`BlocksBeyondTheStars.CI.slnf`](../../BlocksBeyondTheStars.CI.slnf),
  a solution filter listing every project **except** the Windows-only launcher (so the set loads on Linux). It
  enforces `.editorconfig` style: indentation, `using` ordering, object-initializer line breaks, etc. **Line
  endings must be LF** — this only works because `.gitattributes` (`eol=lf`) and `.editorconfig`
  (`end_of_line = lf`) agree; a CRLF setting would fail it on every fresh checkout. Gated by the same `changes`
  job, so docs-only PRs skip it. Run `dotnet format BlocksBeyondTheStars.CI.slnf` to auto-fix before pushing.
- **[`lint.yml`](../../.github/workflows/lint.yml)** — the non-.NET languages: **ruff** for the Python
  `ai-backend`, and **actionlint** (ShellCheck disabled → pure workflow-syntax) for the workflow YAML.
- **[`codeql.yml`](../../.github/workflows/codeql.yml)** — GitHub CodeQL security + quality scanning for
  C#, Python and Actions. C# uses `build-mode: none` (buildless), so it needs no Unity
  and also covers the Unity client C# under `client/Assets/` that the .NET build never sees. Findings appear in
  **Security → Code scanning**. This is the *advanced setup* (a committed workflow) rather than the API default
  setup, because the workflow's `GITHUB_TOKEN` already has `security-events: write` (the API PUT needs a PAT).

The C# *compile/static-analysis* gate is the `-warnaserror` build (Roslyn + Meziantou + VS.Threading analyzers
as errors); `Format` adds pure style on top.

- **[`docker.yml`](../../.github/workflows/docker.yml)** — builds the optional dedicated-server Docker image
  (game server + admin/portal/download + the bundled, opt-in AI backend). It is a **reusable workflow**
  (`workflow_call`) that `release.yml` invokes so a tagged release also builds and pushes the image multi-arch
  (amd64+arm64) to **GHCR** (`:<version>` + `:latest`). It can also be run standalone from the Actions tab
  (`workflow_dispatch`) — build-validate by default, opt-in `push` to GHCR. Not triggered by `pull_request`.
  See [SELF_HOSTING.md §10](SELF_HOSTING.md#10-running-in-docker).
- **[`whatsnew-push.yml`](../../.github/workflows/whatsnew-push.yml)** — copies the "What's new?" feed
  (`data/whatsnew.json` + the twelve `data-online/whatsnew/<code>.json`) to the report inbox when it changes on
  `main` and every language file has the newest version; otherwise the run ends quietly. Manual runs take
  `force`. Not a status check. See [REPORT_HOST.md](REPORT_HOST.md) for the inbox side.

Run the equivalents locally before pushing (mirrors [AGENTS.md](../../AGENTS.md) §Local verification):

```powershell
dotnet format BlocksBeyondTheStars.CI.slnf --verify-no-changes                            # C# style/format
uvx ruff check ai-backend                                                                # Python (uv is a project dep)
```

**All of these are required status checks** on `main` (see the list above), so every PR must pass build+test,
format, the three lint jobs and CodeQL before it can merge.

> **Heads-up for Windows devs:** `dotnet format --verify-no-changes` reads the working-tree bytes, so if an
> old checkout still has CRLF in some files (from before `.gitattributes eol=lf` landed) it can report
> line-ending diffs locally that CI (a fresh LF checkout) never sees. Re-normalize once with
> `git add --renormalize . ; git checkout -- .` if that happens.

## Local verification after changes (mandatory)

Because the PR gate is **.NET-only** (see above), some classes of breakage are invisible to CI until a release
tag is cut. Run this chain locally after finishing a set of changes — before committing — so they are caught
early:

1. **Tests** — `dotnet test` for the affected suite(s) (`BlocksBeyondTheStars.Tests` for server/shared,
   `BlocksBeyondTheStars.Client.Tests` for client-core), all green.
2. **Warning check** — a clean rebuild and confirm **0 warnings / 0 errors**:

   ```powershell
   dotnet build src/BlocksBeyondTheStars.GameServer/BlocksBeyondTheStars.GameServer.csproj --no-incremental
   ```

   The analyzers are on and CI builds with `-warnaserror`, so a warning fails the PR even though the local
   build keeps `TreatWarningsAsErrors=false`. Don't trust `dotnet test -v minimal` — it hides warnings.
3. **Local Unity build when client code changed** — the Unity player is **never** built by PR CI; only
   [`release.yml`](../../.github/workflows/release.yml) builds it (on a tag / manual dispatch). So whenever a
   `client/Assets/**` file changed, run:

   ```powershell
   ./scripts/build-client.ps1        # Windows
   ```
   ```bash
   ./scripts/build-client.sh         # Linux (pass --unity-path /path/to/Unity)
   ```

   This catches Unity-only compile failures (the `CS0246` "works in the Editor, broken in the build" trap —
   see [Troubleshooting](#troubleshooting-works-in-the-editor-silently-broken-in-the-build)) **and** surfaces
   generated/synced files that must be committed (synced libs, `.meta` files). Confirm freshness via the
   `BlocksBeyondTheStars.Client.dll` timestamp (see [Verifying a build is actually fresh](#verifying-a-build-is-actually-fresh)).
   Pure server/shared/docs changes don't need this step.

## Working on a larger change: queue, preview pictures, quick checks

[tools/workbench](../../tools/workbench/README.md) holds what helps when a change is large or several workers share one machine: a queue so
that test runs and Unity runs never pile up, preview pictures of ships, vehicles and the intro film without opening a window, a compile check
of the client scripts and shaders without Unity, and a runner for single Unity EditMode tests. Its README also describes the way of working.

## Building the Windows client

One command produces a fully self-contained singleplayer/multiplayer client:

```powershell
./scripts/build-client.ps1
```

It runs these steps:

1. **Sync shared libs + content** (`scripts/sync-client-libs.ps1`) — `dotnet publish`es
   `BlocksBeyondTheStars.Shared`, `.WorldGeneration`, `.Networking` and `.Client.Core` (netstandard2.1) and the
   netstandard2.1 flavour of `.Persistence` and `.GameServer` (the browser build runs the real server
   in-process) with their NuGet dependencies (MessagePack, LiteNetLib, …) and copies the DLLs into
   `client/Assets/Plugins/`. On a checkout whose `Plugins/` has no `Velopack.dll` yet it then runs
   `scripts/sync-velopack-libs.ps1` once (the in-app updater's runtime). It also copies `data/*` (blocks, items, recipes, locales, …)
   into `client/Assets/StreamingAssets/data/`, and the background-music library `client/Music/*.mp3`
   into `client/Assets/StreamingAssets/music/` (kept outside `Assets/` and streamed on demand by
   `ClientMusic`, so the WebGL player data file no longer carries 164 MB of songs — #1167). The surface forms
   `client/SurfaceForms/*.bytes` go to `client/Assets/StreamingAssets/surface_forms/` the same way; `BuildScript` takes that
   folder out of a WebGL build again. The landscape of the start film, `client/FilmSet/*.bytes`, goes to
   `client/Assets/StreamingAssets/film_set/` in the same way ([INTRO_FILM_SET.md](INTRO_FILM_SET.md)).
2. **Bundle the singleplayer server** (`scripts/publish-local-server.ps1`) — publishes a
   self-contained, single-file `BlocksBeyondTheStars.GameServer` into
   `client/Assets/StreamingAssets/server/`. "Singleplayer" in the game launches this
   executable as a child process on `127.0.0.1` (see `LocalServerLauncher.cs`); it reuses
   `StreamingAssets/data` and writes saves to the user's persistent data path.
3. **Unity batch build** — runs the Unity Editor headless
   (`-batchmode -quit -nographics -executeMethod BlocksBeyondTheStars.Client.EditorTools.BuildScript.BuildWindows`)
   and writes the player to `client/Build/Windows/`. `BuildScript` also auto-generates the
   launcher scene, embeds the app icon, and force-includes the runtime shaders
   (`EnsureShadersIncluded`) on every build.
4. **Build the loading-splash launcher** — `dotnet publish`es
   `src/BlocksBeyondTheStars.Launcher` (a self-contained, single-file WinForms exe) and copies
   `BlocksBeyondTheStars.Launcher.exe` next to the player. It shows an instant "Loading…"
   splash to cover the black pre-engine startup gap, starts the Unity player, and hands off
   when the player window appears. It is the executable the Velopack installer launches
   (`publish-client-installer.ps1 --mainExe`).

Useful parameters:

```powershell
./scripts/build-client.ps1 -SkipPrereqs    # rebuild only the Unity player (client-only changes)
./scripts/build-client.ps1 -UnityPath "C:\...\6000.7.x\Editor\Unity.exe"   # override the auto-detected editor
./scripts/build-client.ps1 -Out Build/SomewhereElse
```

> **Important:** after changing anything under `src/` (Shared, WorldGeneration, Networking)
> or `data/`, run the **full** build *without* `-SkipPrereqs` — those changes reach the
> client only through the synced DLLs/content from step 1.

**The Windows build carries the real-time indirect light** (#4361,
[ADR 0023](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md)). `BuildScript` calls
`IndirectLightBuild.Prepare` before the player build and `Restore` after it: a copy of the High URP renderer with
Unity's Surface Cache GI feature is generated (`Assets/Settings/BlocksBeyondTheStarsURP_Renderer_IndirectLight.asset`,
git-ignored), appended to the URP asset, and removed again — the build leaves the project as it found it. The Linux,
macOS and WebGL builds never get that renderer (Unity fails a build that carries the feature for a target without
support, and the game's `DepthNormals` passes are stripped from them). Things to know:

- `BBS_INDIRECT_LIGHT=0` in the environment builds a Windows player **without** the light — a comparison build.
- The **Editor's play mode runs without it**: the High preset shows the classic picture and the switch is hidden. To
  see the light in the Editor, run *BlocksBeyondTheStars → Indirect light → Add to this project (do not commit)*; it
  also sets *Default Mesh Buffer Target* to Raw, which Unity's feature demands in the Editor. Run *Remove from this
  project* before you commit — the URP asset and `GraphicsSettings.asset` must not carry it.
- A build that was killed half-way may leave the renderer in the project; the next build removes it first.
- After an editor upgrade, check the player's log line `[HighDetails] … indirectLight=True` on High: the feature is
  found by its type name, so a rename in a later Unity switches the light off without an error.

**Playtest a chosen planet.** The create-world panel never lets you pick the planet you spawn on; the
server does (`--start-planet`). `scripts/make-test-world.ps1` runs the built client's bundled server once
with the launcher's own arguments plus that flag, lets it create the save, and stops it gracefully — the
world then sits in the Singleplayer picker like any other:

```powershell
./scripts/make-test-world.ps1 -Launch                                    # "Regenbogenplanet" on rainbow_sea, then start that client
./scripts/make-test-world.ps1 -Planet flower_fields,scrapyard,gamer_hills,glacier -Peaceful
./scripts/make-test-world.ps1 -Planet gamer_hills -World "Bens Welt" -Sandbox -Force
./scripts/make-test-world.ps1 -List                                      # planet keys the client knows
```

It prefers `client/Build/Windows`, then the installed game (`-Client <folder>` overrides), and writes to
that client's saves folder (portable marker honoured). The client must know the planet type — a
generation-5 planet needs a build that contains it — and so must the client that later OPENS the save:
an older client's server silently adopts another start planet and saves it (`-Launch` starts the right
one; recreate a spoiled world with `-Force`).

To package the built player locally as a Velopack installer/update feed, run
`scripts/publish-client-installer.ps1` after a successful `build-client.ps1` (it ships the launcher exe as
`--mainExe`). Add `-Msi` to also build the machine-wide WiX MSI (its ProductVersion major maxes out at 255,
so the script maps the CalVer year down for the MSI only: `2026.7.1` → `26.7.1`). Pass `-Version <version>`
for a real release;
without it the version is read from `PlayerSettings.bundleVersion` in `ProjectSettings.asset` (the version
source of truth — see [Releases & versioning](#releases-github-actions--versioning) below). For an actual
shipped release you normally do **not** run this by hand — push a tag and let CI do it.

## Building the Linux client

The Linux build uses the same Unity project but targets `StandaloneLinux64`:

```bash
./scripts/build-client.sh
```

It runs these steps, equivalent to the Windows build:

1. **Sync shared libs + content** (`scripts/sync-client-libs.sh`) — same as the .ps1 equivalent, publishes
   the netstandard2.1 libraries and copies `data/` into StreamingAssets.
2. **Bundle the singleplayer server** (`scripts/publish-local-server.sh`) — publishes the GameServer for
   `linux-x64` (self-contained single-file) into `client/Assets/StreamingAssets/server/`.
3. **Unity batch build** — runs the Unity Editor headless with
   `BuildScript.BuildLinux` and writes the player to `client/Build/Linux/`.
4. **Build the console launcher** — `dotnet publish`es
   `src/BlocksBeyondTheStars.Launcher.Console` (a self-contained, single-file console app using SkiaSharp)
   and copies it next to the player. It prints "Loading..." to the terminal, starts the Unity player as a
   child process, and forwards its exit code. Like the Windows launcher, it also runs Velopack
   lifecycle hooks for install/update/uninstall.

Useful parameters:

```bash
./scripts/build-client.sh --skip-prereqs          # rebuild only the Unity player
./scripts/build-client.sh --unity-path /opt/Unity/Hub/Editor/6000.7.0f1/Editor/Unity
./scripts/build-client.sh --out Build/Linux
```

> **Important:** after changing anything under `src/` (Shared, WorldGeneration, Networking)
> or `data/`, run the **full** build *without* `--skip-prereqs`.

For Velopack packaging on Linux (an AppImage — vpk makes no Linux portable zip), use `vpk` directly:

```bash
vpk pack --packId BlocksBeyondTheStars --packVersion <version> \
  --packDir client/Build/Linux \
  --mainExe BlocksBeyondTheStars.Launcher.Console \
  --channel linux \
  --outputDir artifacts/installer-linux
```

## Building the macOS client (experimental)

The macOS build uses the same Unity project, targets `StandaloneOSX`, and produces a `.app` bundle. The
Mono backend cross-compiles it, so it builds on Linux/Windows/macOS Editors alike — no Mac hardware
required. There is no one-command wrapper script yet; run the steps directly:

```bash
./scripts/sync-client-libs.sh
./scripts/sync-velopack-libs.sh
./scripts/publish-local-server.sh osx-x64     # bundles the osx-x64 singleplayer server
# Unity batch build with the macOS build method:
<Unity> -batchmode -quit -nographics -projectPath client \
  -buildMethod BlocksBeyondTheStars.Client.EditorTools.BuildScript.BuildMacOS \
  -buildOut client/Build/macOS
```

The result is **unsigned and un-notarized** — for the full picture (the CI job pair, the artifact
execute-bit fix, and how to run an unsigned `.app` past Gatekeeper) see [MACOS_BUILD.md](MACOS_BUILD.md).

### Build log, exit codes and duration

- The Unity log is written to **`client/build.log`**.
- **Do not trust Unity's exit code.** Unity may relaunch a child process to recompile, or
  retry on a licensing hiccup, so the initial process can return early (and with a
  null/non-zero code) even on success. The script therefore waits until no Unity process
  remains *and* the log contains a terminal marker (up to 25 minutes).
- The authoritative success signal in the log is **`BlocksBeyondTheStars build: Succeeded`**;
  a failed compile logs **`Scripts have compiler errors`** (this can still exit 0!).
- A full build typically takes a few minutes; first-time imports take longer.

## Verifying a build is actually fresh

The game `.exe` is **only the Unity launcher wrapper** — Unity reuses it, so its timestamp
stays old even after a successful rebuild. The real game code is in the managed assemblies:

```
client/Build/Windows/
├── BlocksBeyondTheStars.exe                  ← wrapper, timestamp NOT meaningful
├── UnityPlayer.dll                           ← Unity engine, rarely changes
└── BlocksBeyondTheStars_Data/
    ├── Managed/
    │   ├── BlocksBeyondTheStars.Client.dll          ← ★ check THIS timestamp
    │   ├── BlocksBeyondTheStars.Shared.dll          ← synced shared logic
    │   ├── BlocksBeyondTheStars.Networking.dll      ← synced networking
    │   └── BlocksBeyondTheStars.WorldGeneration.dll ← synced worldgen
    └── StreamingAssets/
        ├── data/                             ← JSON content + locales
        ├── music/                            ← Suno track library (from client/Music, streamed on demand)
        ├── surface_forms/                    ← height pictures of the near relief (from client/SurfaceForms, desktop only)
        ├── film_set/                         ← landscape of the start film (from client/FilmSet, desktop only)
        └── server/                           ← bundled singleplayer server
```

```powershell
Get-ChildItem client/Build/Windows/BlocksBeyondTheStars_Data/Managed/BlocksBeyondTheStars.*.dll |
    Select-Object Name, LastWriteTime
```

- **`BlocksBeyondTheStars.Client.dll`** holds all client scripts (compiled from the asmdef —
  there is **no** `Assembly-CSharp.dll`). If its timestamp is current, your client-code
  changes are in the build.
- For shared/networking/worldgen changes, also check the corresponding synced DLL — if it
  is old, the prereq sync didn't run (you probably built with `-SkipPrereqs`).
- **Symptom of a stale build:** a brand-new feature "does nothing" in the game although the
  code is correct and all tests pass.

## Releases (GitHub Actions) & versioning

Shipped releases are built in the cloud by [`.github/workflows/release.yml`](../../.github/workflows/release.yml),
not locally. Versions are **date-based (CalVer)**: `vYYYY.MM.N` — year, month, release counter within the
month (no leading zeros, never a fourth part; the result must stay valid 3-part SemVer2 because Velopack
parses it as strict SemVer). See [ADR 0012](adr/0012-calver-date-based-versioning.md) for the rationale
and constraints. Cut a release by pushing the tag:

```bash
git tag v2026.7.19 && git push origin v2026.7.19
```

The workflow builds for Windows, Linux **and** (experimentally) macOS in parallel jobs. A tiny **`version`**
job resolves and validates the release version **once** (from the git tag, or `0.1.0-dev` on a manual
dispatch); every build/package/docker job then reads `needs.version.outputs.version`, so the resolve logic
is not copy-pasted per platform and the `docker` job no longer waits ~13 min on the Windows build just to
learn the version. A `concurrency` group serializes overlapping release runs (without cancelling an in-flight
one — a half-published release is worse than a delayed one). Then:

1. **Build Unity player (Windows)** — GameCI (`game-ci/unity-builder`) in a Linux Docker image
   cross-builds the `StandaloneWindows64` player (Mono backend). It first runs the same prereqs as
   `build-client.ps1` (`sync-client-libs.ps1`, `sync-velopack-libs.ps1`, `publish-local-server.ps1 -Runtime win-x64`),
   caches `client/Library`, and frees runner disk space before the ~6 GB editor image pull.
2. **Build Unity player (Linux)** — same GameCI builder, targets `StandaloneLinux64`. Produces a
   native `BlocksBeyondTheStars.x86_64` player.
3. **Build Unity player (macOS, experimental)** — same GameCI builder, targets `StandaloneOSX` (the Mono
   backend cross-builds it on the Linux runner — no Mac hardware). Publishes the `osx-x64` bundled server
   first and produces a `.app` bundle. See [MACOS_BUILD.md](MACOS_BUILD.md).
4. **Package + release (Windows)** — builds the WinForms launcher, downloads the Windows player from job 1,
   and runs `publish-client-installer.ps1 -Msi` to produce three assets for the GitHub Release:
   **`…-win-Setup.exe`** (per-user, no admin), **`…-win.msi`** (machine-wide, for IT/MDM) and
   **`…-win-Portable.zip`**. The same three assets are mirrored to **itch.io** (see below).
5. **Package + release (Linux)** — builds the console launcher, downloads the Linux player from job 2,
   and packages it with Velopack (`vpk`) into an **AppImage** + **portable zip**, attached to the same
   GitHub Release.
6. **Package + release (macOS, experimental)** — downloads the `.app` from job 3, restores the artifact's
   stripped execute bits (entry binary + bundled server), and `zip`s the bundle into a **portable zip**
   (`…-osx-…-Portable.zip`). Unsigned/un-notarized; no Velopack. See [MACOS_BUILD.md](MACOS_BUILD.md).

The workflow triggers **only** on tag pushes and manual dispatch (never `pull_request`), so the Unity license
secrets (`UNITY_LICENSE`/`UNITY_EMAIL`/`UNITY_PASSWORD`) are never exposed — safe even with a public repo. A
manual *Run workflow* dispatch builds and packages a `0.1.0-dev` test artifact but does not publish a Release.

> **Note:** `publish-client-installer.ps1` deletes Unity's developer-only `*_DoNotShip` (Burst AOT debug
> symbols) and `*_BackUpThisFolder_ButDontShipItWithYourGame` (IL2CPP backup) folders from the player before
> packing, so they never end up inside the shipped installers. They are regenerated on the next Unity build.

### Mirroring releases to itch.io

After the GitHub Release is published, the same job pushes the three installers to the itch.io page
[`jumavegames/blocks-beyond-the-stars`](https://jumavegames.itch.io/blocks-beyond-the-stars) via
[butler](https://itch.io/docs/butler/) (`scripts/publish-itch.ps1`). Each artifact goes to its own channel,
stamped with the release version (`--userversion`):

| Artifact          | itch.io channel    |
| ----------------- | ------------------ |
| `…-win-Setup.exe` | `windows-setup`    |
| `…-win.msi`       | `windows-msi`      |
| `…-win-Portable.zip` | `windows-portable` |

Notes:

- The upload runs **after** the GitHub Release step, so a butler hiccup can never block the GitHub publish.
- butler authenticates with an itch.io API key stored as the **`BUTLER_API_KEY`** repository secret (Settings →
  Secrets and variables → Actions). It is **never** committed — generate one at itch.io → *Settings → API keys*.
- The script auto-downloads butler (win-x64) if it is not already on `PATH`, so it also works locally:
  `$env:BUTLER_API_KEY = '…'; ./scripts/publish-itch.ps1 -Version 2026.7.2` (run after `publish-client-installer.ps1`).
- The `windows` prefix in each channel name tags the upload as a Windows download on the itch.io page.

### The git tag is the single source of truth for the version

The tag (e.g. `v2026.7.2`) is the only place the version is set. It flows everywhere automatically:

- CI passes it to GameCI **`versioning: Custom`**, which sets `PlayerSettings.bundleVersion`. So in-game,
  `AppShell.Version` — now a property **`=> Application.version`** (no longer a hardcoded const) — shows the
  release version in the menu, loading and splash screens.
- The launcher gets `-p:Version`, and Velopack gets `--packVersion`, with the same value.
- `BuildScript` writes `version.txt` next to the player; a CI guard step **fails the build** if the baked
  version ≠ the tag, so the in-game version and the release can never silently drift.
- The committed `bundleVersion` is **`0.1.0-dev`** so local/dev builds are clearly marked.
- `Networking/Protocol.Version` (an `int`, wire-format compatibility) is **separate** and unrelated to the
  game version — do not conflate them.

When working on this pipeline, three non-obvious gotchas already cost a debugging cycle each:

- **GameCI always overrides `bundleVersion`** with its own versioning, beating anything the build method sets
  via a custom arg (`versioning: None` even bakes the literal string `"none"`). Drive it through
  `versioning: Custom` + `version:`; do not fight it.
- **Velopack requires `packVersion >= 0.0.1`** — that is why the dev value is `0.1.0-dev`, not `0.0.0-*`.
- **`gh workflow run` right after `git push`** can dispatch the *previous* commit (tag/branch HEAD hasn't
  propagated yet) — wait ~20 s and verify the run's `headSha`.

An **experimental** macOS **client** build is now produced too — a `StandaloneOSX` `.app` bundle shipped as a
portable zip. It is **unsigned and un-notarized** (a preview): no Apple code-signing/notarization, no
Velopack, Intel x64 only (Apple Silicon via Rosetta 2), and it has had limited hands-on testing. See
[MACOS_BUILD.md](MACOS_BUILD.md). The Linux **client** (an AppImage) is produced alongside the Windows
builds — see the release pipeline above and [LINUX_PORT.md](LINUX_PORT.md) for its execute-bit guard (#3451).
The .NET **server** also cross-builds (`publish-server.ps1` / `.sh`: win-x64/linux-x64/linux-arm64).

## Troubleshooting: works in the Editor, silently broken in the build

These pitfalls share one theme — *the code compiles and tests pass, but the built player
silently misbehaves*. Check them in this order:

1. **Stale build / stale synced DLLs** — see the section above. Rebuild without
   `-SkipPrereqs`.
2. **Shader got stripped.** All materials are created in code via
   `Shader.Find("BlocksBeyondTheStars/...")`; there are no `.mat` assets referencing the custom
   shaders, so Unity strips any shader not listed in
   `client/ProjectSettings/GraphicsSettings.asset` → `m_AlwaysIncludedShaders`.
   `Shader.Find` then returns `null` *only in the build*. When adding a new shader, take its
   GUID from the `.shader.meta` file and add `- {fileID: 4800000, guid: <GUID>, type: 3}`
   to the list (`BuildScript.EnsureShadersIncluded()` maintains the known runtime shaders).
   Classic symptom: effect works in the Editor, is missing/black in the `.exe`.
3. **Network message not registered.** Every new top-level message class (an `*Intent` or a
   server→client message) must be registered in `src/BlocksBeyondTheStars.Networking/NetCodec.cs`
   via `Register(<next free id>, typeof(NewMessage))` — ids are append-only, never reuse one.
   Forgetting this makes `NetCodec.Encode` throw at send time: the action simply "does
   nothing" in-game while unit tests (which call methods directly) still pass. New *fields*
   on registered classes and nested types need no registration. The message class itself lives
   in `src/BlocksBeyondTheStars.Networking/Messages/<Domain>Messages.cs` — one file per feature;
   there is no root `Messages.cs` any more.
4. **Unity layer used by name.** `LayerMask.NameToLayer("X")` returns **-1 in the batch
   build** for freshly added layers even though `TagManager.asset` has the name. Use the
   fixed layer **index** (`gameObject.layer = idx`, cull mask `1 << idx`), optionally trying
   the name first and falling back to the index.
5. **Block id beyond the atlas's block band.** `BlockTextureAtlas` (client) has `Cols × Rows`
   tile slots (32×32 = 1024, from `AtlasBands` in `Client.Core`), shared out in bands (#1952):
   one slot per block id below `AtlasBands.BlockEnd` (512 since #4268), then the official extra tiles, the
   animation strips and the derived tiles. A block id at or above `GameContent.AtlasTileCapacity`
   (= `BlockEnd`, held equal by `AtlasSlotAllocatorTests`) fails content validation, so the content
   is refused instead of drawing a grey tile; when adding many blocks, move the band boundaries. The
   derived tiles are handed out **downward** from the top slot — first the ground/flora variants
   (`BuildVariants`), then the per-face cap tiles (`BuildCapTiles`, e.g. the log's end grain). Each
   of those passes stops at the band's start rather than overwriting a slot below it, so a full
   band degrades to "no variants / one tile on all faces", never to a corrupted block.
6. **Duplicate `System.*` assemblies.** If Unity complains about a duplicate assembly after
   a lib sync, delete that DLL from `client/Assets/Plugins/` — Unity already ships its own
   copy.

**Where to look when debugging the built player:** the player log is at
`%USERPROFILE%\AppData\LocalLow\JuMaVe Games\Blocks Beyond the Stars\Player.log`.
The persistent-data root (settings, `singleplayer-saves/`, `usercontent/`, exports, spools, photos) is the
same folder — unless a `portable_data_dir.txt` next to the executable redirects it (#1285) or the game is
started with `-dataDir <path>`: every consumer goes through `AppPaths.Root`; the marker parsing lives Unity-free
in `Client.Core/PortableDataDir.cs` (`PortableDataDirTests`). Never use `Application.persistentDataPath`
directly in new client code. The same start options carry the bundled server's port (`port=` line in the
marker, `-hostPort <n>`): `Client.Core/LaunchOptions.cs` combines file and command line (the command line
wins, `LaunchOptionsTests`), `AppPaths.Launch` holds the result and `LocalServerLauncher.ConfiguredPort` is the
one port singleplayer, in-game hosting, the LAN address and the firewall check use. An installed copy gets
the options through its shortcut: both launchers forward their arguments to the player (`Launcher/GameArguments.cs`,
Velopack's `--veloapp-*` hook arguments excluded), and `ClientUpdater` hands them to the update restart.
Add a `Debug.Log` before the guard that might fail (e.g. log the layer index or whether
`Shader.Find` returned null) and rebuild.

## Troubleshooting: works in the build, broken in the Editor

The reverse of the section above. The game is tested as a release build, so a failure that only the Editor or a
development build shows can go unnoticed for a long time. Three kinds have turned up so far:

1. **A changed working directory.** As reported from macOS (#4390), the Editor answers
   `Directory.SetCurrentDirectory` during Play Mode with a fatal dialog and quits.
   `AppShell.PinWorkingDirectory()` therefore runs in player builds only.
2. **`??` and `?.` on a component lookup.** For a missing *built-in* component (`Canvas`, `Renderer`,
   `Rigidbody`, …) the Editor's `GetComponent` returns a placeholder object, not `null` — it is what raises
   `MissingComponentException`. C#'s `??` and `?.` take that placeholder for a real component; Unity's
   `== null` does not. A player build returns a real `null`, and so does the Editor for a component class of
   the client's own. Keep the result in a local and compare it with `== null` (#4393).
   `UnityComponentNullOperatorTests` reads the client scripts and fails on a new case.
3. **Render-graph validity checks.** They are compiled into the Editor and development builds only
   (`UNITY_ENABLE_CHECKS`; switched on in the URP global settings). One of them rejects an imported
   RenderTexture that has both a color and a depth-stencil format. The visor HUD texture is exactly that: the
   HUD camera renders into it and needs the depth buffer, because for a camera target without one URP logs a
   warning on every frame, in every build. Open: #4395.

## Why is a world taking so long to load? (`[boot]` timings)

Starting a world runs a fixed set of passes before the server opens its port — and the player waits for all
of them, because the client cannot join earlier. Since #1988 each pass reports itself:

```
[boot] 1/12 persistence (361 ms)
[boot] 2/12 galaxy (43 ms)
[boot] 3/12 registries (40 ms)
[boot] 4/12 weather (21 ms)
[boot] 5/12 flora (8 ms)
[boot] 6/12 containers (5 ms)
[boot] 7/12 landing pads (7947 ms)
[boot] 8/12 fluids (3 ms)
…
[boot] 11/12 structures (8355 ms)
[boot] 12/12 ready (16897 ms total)
```

Read them in the server log (`<save>/logs/server.log`, or the client's `Player.log`, which relays the
bundled server's stdout with a `[server]` prefix). The same lines drive the desktop loading bar: the
launcher parses `k/n` off stdout (`LoadingHandoffPolicy.TryParseBootStage`) and
`LoadingHandoffPolicy.Progress` moves the bar with the passes instead of the clock. Only the initial boot is
instrumented this way. The passes of a world are one list of steps, `WorldLoadSteps` in `GameServerWorldLoad.cs`: the boot and
a landing by the list run it in one go, a dive into a planet runs it a few milliseconds per tick (`WorldLoadSystem`). **A new pass is a
new step in that list**; what it keeps between two steps belongs into `LoadedWorld` (see
[ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md#loading-a-world-while-the-pilot-is-on-the-way)). A load in steps logs every piece
of a step above 100 ms, with the place where it stopped, and its end:

```
[world] 'sys1-p2' step 'settlements' 140 ms, until 'the seat of a bridge'
[world] 'sys1-p2' ready after 5.1 s.
```

To time a world without the client, run the server straight at a **copy** of the save
(`--saves <dir> --world <name> --data <repo>/data --port 31599`) and pipe `stop` into its stdin.

The `structures` pass runs a dozen stampers, so it reports each of them underneath itself (#1990) — anything
under a millisecond stays quiet:

```
[boot]   · settlements (4095 ms)
[boot]   · bandit camps (4 ms)
[boot]   · monuments (1 ms)
[boot] 11/12 structures (4111 ms)
```

**Start lines (#3260).** Every pass and step is also announced *before* it runs, with a stable id (the name
trimmed, lower-cased, spaces as `_` — `BootProgress.StageId`), and the final pass is announced before the
server waits for its formatters and opens the port:

```
[boot] > 7/12 landing_pads
[boot] 7/12 landing pads (7947 ms)
[boot] > 11/12 structures
[boot]   > settlements
[boot]   · settlements (4095 ms)
…
[boot] > 12/12 ready
[boot] 12/12 ready (16897 ms total)
```

The finish lines are unchanged (the bar, the measurements and older clients read only those; an older parser
rejects a start line because `>` is no number). The launcher keeps the id of the latest start line
(`LoadingHandoffPolicy.TryParseBootStart` → `LocalServerLauncher.BootStageId`), and the loading screen's status
row shows a grouped, kid-friendly message for it — `BootStageText` in Client.Core maps the ids onto
`ui.loading.stage.<group>` keys (galaxy, nature, landing_pads, creatures, settlements, residents, ruins,
treasure, world, ready), an unknown id reads "Preparing the world…", and a server that prints no start lines
keeps the old flavour line. **A new boot pass or step needs a row in that table** — `BootStageTextTests` scans
`GameServer*.cs` for `BootStage("…")`/`BootDetail("…")` and fails on an unmapped one. The browser's in-process
host is not wired: its boot runs synchronously inside one frame, so no status row could update anyway.

**Client side of the wait (#3261).** While the desktop loading screen waits for the bundled server it compiles
the world's shader variants a few per frame (`ShaderPrewarm.WarmUpSome`, ~6 ms per frame); `GameBootstrap`'s
`ShaderPrewarm.WarmUp` then only finishes what is left. The frame before the hand-off shows "Building the
world…", and the world's first frame logs where the client's own preparation went (illustrative numbers):

```
[LaunchTiming] rig=310ms atlas=0ms shaders=2ms(0 here, 107 while waiting: 2100ms) visor=40ms total=520ms
```

(`rig` = `WorldRig.Build`, `atlas` = `BlockTextureAtlas.Acquire` — normally already built for the menu
backdrop, `visor` = the visor HUD's render targets, `total` = `LaunchGame` to the world's first `Update`; the time after
"while waiting" is what the loading screen spent on the variants before that.)

A browser tab on WebGL 2 warms its variants on the loading screen too, and needs seconds for each on its first start — see
[WEBCLIENT_FEASIBILITY.md](WEBCLIENT_FEASIBILITY.md) § "Shader size on WebGL 2" before adding code to a world shader.

**Before the wait: the world picker (#3259).** The singleplayer world list is read off the main thread by
`WorldListCache` (Client.Core; `LocalServerLauncher.WorldList`): the shell starts the scan when the main menu
shows, with one `world.db` timestamp per world plus the sidecar (playtime, mode and — #4079 — seed; its save version, #4746, is read at an upload), and drops the
list when a world is created, played or left (a delete just removes its entry). `UiSaveSelect` opens at once and builds
its rows 25 per frame (`UiSaveSelect.WorldList.cs`); a list still being read shows a spinner and "Loading worlds…" after
150 ms, and *Create* stays disabled until it is there (the dice button *Random world* is gone since #4078 — a new
world's seed is random unless World options name one, `WorldSeedInput`). Measured before: 264 saves froze the
menu for 0.3 s on a warm file cache and 5.8 s on the first click after a game start.

Two things to know when reading the numbers: the **NetCodec warm-up** (7–8 s of MessagePack codegen) runs on
a background thread beside these passes since #1987, so its line reports a duration that overlaps them; and
a body's **landing pads** are searched once and then pinned in the save (#1989, see
[WORLD_GENERATION.md](WORLD_GENERATION.md) §22), so the first boot of a world pays for the search and every
later one does not.

A third, for a city world: composing the city itself is **~20 ms**, and since #1994 neither hanging its doors
nor populating it reads a world block either (both work off the layout), so the `settlements` line is ~100 ms
and the city's chunks stay unloaded until somebody walks there. If that line grows again, something started
asking the world for what the structure already knows — see [WORLD_GENERATION.md](WORLD_GENERATION.md) §24.

## Optional AI backend (development)

The optional LLM text service is **not** part of the client build — it is a separate
Python process the *game server* talks to. To run it during development:

```bash
cd ai-backend
uv run uvicorn app.main:app --host 127.0.0.1 --port 8077
```

Then set `aiLevel` (`Suggest` or `Auto`) in the server's `config/server.json`
(`aiBackendUrl` defaults to `http://127.0.0.1:8077`). Without it the game uses scripted
fallback text everywhere. Setup details: [SELF_HOSTING.md](SELF_HOSTING.md) §8; endpoints:
[ai-backend/README.md](../../ai-backend/README.md).

## Self-hosting / dedicated server packages

```powershell
./scripts/publish-server.ps1     # win-x64, linux-x64, linux-arm64
```

Produces self-contained single-file packages under `artifacts/` (no .NET runtime needed on
the host). On Linux/macOS use `scripts/publish-server.sh`. Operating the server is covered
in [SELF_HOSTING.md](SELF_HOSTING.md).

## Related documents

- [AGENTS.md](../../AGENTS.md) — contributor rules (English-only docs, localized in-game text,
  server-authoritative architecture, data-driven content)
- [TODO.md](../../TODO.md) — single Done/Open status doc
- [USER_MANUAL.md](../user/USER_MANUAL.md) — player-facing controls, mechanics and commands
- [SELF_HOSTING.md](SELF_HOSTING.md) — running a dedicated server

## Adding or removing a block

Block numeric ids are not stored in `data/blocks.json`: `GameContent.AssignBlockIds` numbers the blocks in ordinal
key order. **Every added or removed block shifts ids** — where the entry stands in the file does not matter. Three
mechanisms keep that safe; a change to the block set has to feed them:

1. **Saves** are remapped on their first open (`EnsureBlockPalette` in every repository): block edits, structure
   edits, flora regrowth, weather deposits, space structures and the hull of self-built ships. A backup
   (`backups/pre-remap_…`) is written first. Anything new that persists a *numeric* block id must join that remap —
   prefer block keys in new persisted data. A hull cell's block id is always the LAST colon field of its blob entry —
   since #4344 an entry may carry form, dye and glow before it (`x:y:z:shape[:tint[:glow]]:block`), and both remaps
   rewrite only that last field. Before v2026.10.4 (#2221) the hull was left out, so a hull built before a
   block-adding update kept the ids of its release and was later read with the wrong palette; a one-time pass
   (`HullRepairSystem`, run from `Start` via `GameServerHullRepair.cs`, #2751, marker `save|hull_repair_2751` in
   `StampedFeatures`) decodes such hulls through the
   frozen per-release block sets in `HistoricalBlockSets` and rewrites one only when every reading agrees (backup
   `backups/pre-hull-repair_…` first; an ambiguous hull is left alone and named in the log). On SQLite the
   palette that misread the hull is pinned when possible: a `pre-remap_…` copy whose save version is below 2 was last
   written by a build without the hull remap, so its `block_palette` (read read-only,
   `SqliteWorldRepository.ReadPreRemapBackups`) is exactly that palette — matched against the frozen sets, only the
   built-in release then varies. No such copy, a palette that matches no set, or copies that disagree fall back to
   the search over every pair (always so in the browser save, which keeps no copies). Guards against a hull that is
   only being rebuilt (mining any cell but the last is allowed): a world of terrain generation 21+ (created after
   v2026.10.4) skips the pass; a reading counts only with exactly one `ship_core` at keel level (the founding puts it
   at `0:0:0` and nothing is ever built below keel level — the x/z origin is re-normalised, so only the row is
   guaranteed); and weak evidence — a construction site, or a commissioned hull whose current reading already has its
   core at keel level and at most one helm — is repaired only with the pinned palette, never by the open search.
   That table is frozen — never add a release to it.
2. **The save version.** `WorldMetadata.CurrentSaveVersion` says which build wrote a save; an older build refuses a
   newer save instead of mapping unknown blocks to air. `SaveCompatibilityTests.ChangedBlockSet_NeedsANewSaveVersion`
   pins the block-set fingerprint per save version and fails when the block set changes: raise
   `CurrentSaveVersion`, note the step in its doc comment and add the row the failure message prints. (While a save
   version is unreleased, update its row instead of raising the version.)
3. **The join.** Client and server compare `GameContent.BlockFingerprint` (FNV-1a 64 over the block keys in id
   order). A different block set is refused with "This server runs a different version of the game" — no protocol
   bump is needed for a content-only change. `Protocol.Version` stays for wire-format changes.

Do not open a save a development build touched with an older released build, and do not join release-hosted worlds
with a development build that has another block set: released builds before v9 of the protocol have neither check.

One Unity-only check moves as well: the EditMode test `BlockAtlasLooksGoldenEditModeTests` (suite `UnityEdit`, which PR
CI does not run) pins checksums of the code-painted block tiles, and its "all blocks" checksum covers every block in the
content — so adding, removing, renaming or recolouring a block changes it. When the per-block pins still pass, that is
the cause: re-pin "all blocks" with the value the failure message prints.

## Adding a server option

Every `--switch` and `BBS_*` environment variable `ServerConfig` accepts is one row of `ServerConfigOptions.All` in
[`ServerConfigOptions.cs`](../../src/BlocksBeyondTheStars.Shared/Configuration/ServerConfigOptions.cs) (#2889): the
canonical switch and its aliases, the canonical variable and its fallbacks, one parser that sets the value (`Text`,
`Int`, `Bool`, `Flag`, … over a `ServerConfig` setter) and a one-line English help text. `ServerConfig.ApplyCommandLine`
and `ServerConfig.ApplyEnvironment` both walk that table, so a new option is one row — `Both(…)`, `Switch(…)` or
`Variable(…)` — plus the `ServerConfig` property it sets; there is no second switch or `if` chain to extend. The row
order is the order the variables are applied and logged: the rows with a variable come first, then the
command-line-only rows. `ServerConfigOptionsTests` pins the whole set (the row count, every switch spelling and the
variable order), so a new option also extends its pinned lists. Document an option operators need in
[SELF_HOSTING.md](SELF_HOSTING.md).

## Extracting a GameServer subsystem

`GameServer` is one partial class over `GameServer.cs` and more than 200 `GameServer*.cs` feature files. Since the
2026-10 code-health pass a feature slice with state of its own moves out into a top-level subsystem class; the shape and
the reasons are in [ADR 0019](adr/0019-gameserver-subsystems.md), and `CrewSystem.cs` / `GameServerCrews.cs` are the
worked example (a narrow host); `BioLabSystem.cs` and `ObserverSystem.cs` show wide ones. The steps for a partial
`GameServerX.cs`:

1. **Create `src/BlocksBeyondTheStars.GameServer/XSystem.cs` from `GameServerX.cs`:** same licence header and `using`s,
   and `internal sealed class XSystem` instead of `public sealed partial class GameServer`. Keep the member order and
   the 4-space member indentation, so `git blame -C` follows the lines. The system owns the partial's constants,
   fields, nested types and method bodies, verbatim.
2. **Let the compiler list the host.** Build. For every CS0103/CS0120 on a `GameServer` member, write the use as
   `_host.X` and add one line to `internal interface IXHost : IServerHost` at the top of `XSystem.cs`, plus one explicit
   one-line implementation on `GameServer` (`string IXHost.NameOf(string playerId) => NameOf(playerId);`). Members
   `IServerHost` already has (`Send`, `Reject`, `RaiseGameEvent`, `FindSessionByPlayerId`, `World`, `Uptime`, `Worlds`,
   `SendPlayerState`, `SendInventory`, `Sessions`, `Rules`, `InSpace`, `OffGround`, `BroadcastToWorld`, `WrapDistSq`,
   `ShipInteriorContains`) need no line. Fields become host properties (`_world` → `_host.World`). A static
   method that now calls `_host` loses `static`; a private static `GameServer` helper becomes `internal static` and is
   called as `GameServer.X`; a private nested type or constant becomes `internal` and is written `GameServer.X` (e.g.
   `EquipmentSystem` reads `GameServer.HotbarSlots`, `NpcWorkSystem` the nested `GameServer.ServerNpc`). An
   optional parameter the system never passes is left out of the host line; the implementation forwards to the server
   member, which supplies its own default.
3. **Constructor:** `(IXHost host[, GameContent content][, IWorldRepository repo][, IGameLogger log][, ServerConfig
   config])`, storing references only. Never call the host from the constructor and never cache what it returns — the
   worlds, the active world and the ship cursor do not exist yet when it runs, or change per call.
4. **Rewrite `GameServerX.cs` as the facade:** `public sealed partial class GameServer : IXHost` with a one-line facade
   (same name, signature and visibility) for every member that sibling partials, `GameServerDispatch.cs`, the tick
   schedule or the tests call, every `*ForTest` seam unchanged and delegating, and the explicit `IXHost`
   implementations. A seam whose body reads the system's private state moves into the system as an `internal` method
   and the public seam delegates to it. Inside an explicit implementation, call the server's member by its simple name;
   `((IXHost)this).X` would recurse.
5. **Register it in `GameServer.Systems.cs`:** add `private XSystem _xSystem = null!;` to the field block and
   `_xSystem = new XSystem(this, …);` to `ConstructSystems()`, each in alphabetical order (the pre-seeded `// slot:`
   lines of the 2026-10 pass are all filled now). Touch no other line there, and do not edit the `GameServer`
   constructor — it already calls `ConstructSystems()`, right before it builds the tick schedules, which must stay its
   last statements because a schedule entry may capture a system field. Two variants need no field: a one-shot pass
   without state is built where it runs (`HullRepairSystem`, built by `RepairLegacyShipHulls` in
   `GameServerHullRepair.cs`), and pure geometry without state becomes a static class (`ShipExtensionGeometry`, the
   server-side glue stays in `GameServerShipExtension.cs`); leave a comment line in both blocks so the next reader
   finds it.
6. **Check it is a pure move:** reject and log strings, tick `Guard` names, defaults and RNG seeds are unchanged; a field
   initializer that moved into the system now runs when `ConstructSystems` builds it, near the end of the constructor
   (name it in the change if it seeds an RNG or a cache); no test file changed, and the public `*ForTest` count is the
   same. Then run the feature's test classes, `dotnet build BlocksBeyondTheStars.sln --no-incremental -warnaserror`
   (0 warnings),
   `dotnet format BlocksBeyondTheStars.CI.slnf --verify-no-changes` and the code-health ratchet
   (`--filter FullyQualifiedName~CodeHealthRatchetTests`). A long method that moved into `XSystem.cs` is reported as
   growth there; when it is only the move, refresh the baseline with the rebase command the test prints.

A host with more than 20 members is allowed ("wide, shrink later" in ADR 0019) — list it in the change, and do not widen
`IServerHost` for one system: a member joins it only when at least three systems need it.

## Starting a new feature as a subsystem

A new server feature with state of its own does not start as a `GameServerX.cs` partial that is extracted later — it
starts as a subsystem ([ADR 0019](adr/0019-gameserver-subsystems.md), addendum 2026-12). A ratchet enforces it (#4294):
`CodeHealthRatchetTests.GameServer_DoesNotGainStatePastTheBaseline` counts the instance fields, field-like events and
auto-properties declared directly in `partial class GameServer` across all `GameServer*.cs` and fails when the total rises
above the one number in `tests/BlocksBeyondTheStars.Tests/Fixtures/gameserver_state_baseline.json`. `GameServer.Systems.cs`
(one field per system is the wanted route) is exempt; `const` and `static` members and nested types do not count, and a
field that moves from one partial to another changes nothing.

The worked example is the carried-contents store of transport crates and storage bags (#3098, #3099), born as a system:

1. **`src/BlocksBeyondTheStars.GameServer/XSystem.cs`** — `internal sealed class XSystem` with the feature's state and
   logic as `internal` members. `CarriedContentsSystem.cs` keeps the records dictionary (loaded on first use, because the
   repository is ready only once the server has started) and the store, unpack, bag-screen and refusal logic.
2. **The host:** take plain `IServerHost` when its members suffice (`Send`, `Reject`, `FindSessionByPlayerId`, `World`,
   `Sessions`, `Rules`, …) — `CarriedContentsSystem` needs nothing else. Only when the feature needs more, declare
   `internal interface IXHost : IServerHost` at the top of `XSystem.cs` with one line per extra member and implement it
   explicitly on `GameServer`, as in step 2 of the extraction above.
3. **Constructor:** `(IServerHost host[, GameContent content][, IWorldRepository repo][, IGameLogger log][, ServerConfig
   config])`, storing references only — `CarriedContentsSystem(IServerHost host, GameContent content, IWorldRepository
   repo)`. Never call the host from the constructor: the worlds do not exist yet.
4. **Register it in `GameServer.Systems.cs`:** one field (`private CarriedContentsSystem _carriedContentsSystem = null!;`)
   and one construction line in `ConstructSystems()` (`_carriedContentsSystem = new CarriedContentsSystem(this, _content,
   _repo);`), each in alphabetical order.
5. **The facade partial `GameServerX.cs` holds no state:** the one-line handlers the dispatch table calls
   (`HandleOpenBag(session, intent) => _carriedContentsSystem.HandleOpenBag(session, intent)`), the glue other partials
   need (`GameServerCarriedContents.cs` packs a mined crate through `_carriedContentsSystem.Store(…)` and unpacks a placed
   one), and the `*ForTest` seams, each delegating (`CarriedContentsForTest`, `CarriedRecordCountForTest`,
   `MoveBagItemForTest`).
6. **Tests** call the seams on `server` as for any feature (`CarriedContentsTests`).

If a change really must add state to `GameServer` itself (something the tick loop or the constructor needs before any
system exists), say why in the pull request and rebase the baseline in the same change with the command the failing test
prints — the same `BBS_CODE_HEALTH_REBASE` variable as the code-health ratchet. When a change moves state out of
`GameServer`, the test passes and prints the rebase command: record the lower number in the same pull request. The
ratchet stops state growth only — not line growth (the code-health ratchet does that) and not new `*ForTest` seams.

## Starting a new client feature as its own class

The client counterpart (#4319): the big client classes (`SpaceView`, `PlayerController`, `HudUi`, `GameBootstrap`,
`PlayerAvatar`, `CraftingTechShipUI`, …) grew as partial files past every file and method limit, so a new concern with
state of its own no longer joins them as one more partial. `CodeHealthRatchetTests.ClientClasses_DoNotGainStatePastTheBaseline`
counts, per top-level class under `client/Assets/BlocksBeyondTheStars/Scripts`, the instance fields, field-like events
and auto-properties of all its partial files together. Every class above **60** is listed with its count in
`tests/BlocksBeyondTheStars.Tests/Fixtures/client_class_state_baseline.json`; the gate fails when a listed class grows or
another class newly crosses 60. `const` and `static` members and nested types do not count; a member that moves between
partials of one class changes nothing. Exempt by design: `ClientSettings` (the flat data class `JsonUtility` persists — a
new setting is a new field) and `RigViews` (the registry of the rig's views).

This replaces, for **new** code, the #2929 rule that HUD widgets and the player's movement gear stay partial files: the
existing partials stay, a new widget or ability with state of its own starts as one of these instead —

- **Mirrored server state and its rules → a Unity-free class in `Client.Core`** with tests in `Client.Tests`.
  `StoryClientState`, `BioClientState` and the five slices of #4320 (`GameBootstrap.PlayerState.cs` and its siblings)
  show the shape: the class holds the state and one method per network message; the `GameBootstrap` partial keeps one
  field initializer, forwards the members under their old names, and keeps in the subscription what touches the rest of
  the client (the status line, views, sound).
- **Behaviour inside a view or the player → a sibling class with a back-reference**, called at the statement where the
  owner calls it today, never with an own `Update`: `PlayerVehicleDrive` and `PlayerTrainRider` on `PlayerController`,
  and the five `SpaceView` slices of #4321 (`SpaceFlightAudio`, `SpaceEngineFx`, `SpaceEscortCruisers`, `SpaceScanner`,
  `SpaceTargetLock`). The owner's members the slice reads become `internal`.
- **Something on screen of its own → a view or panel class** (`UiPanel` for the modal in-world panels, see the next
  section; a `RigViews` entry for a world view).

A pure rule with no state of its own (a HUD timing rule, a filter) goes into `Client.Core` as before (`HudToastPolicy`,
`DamageFeedback`). If a change really must add state to a listed class, say why in the pull request and rebase with the
command the failing test prints (the same `BBS_CODE_HEALTH_REBASE` variable). When a change moves state out, the test
passes and prints the rebase command: record the lower numbers in the same pull request.

## Adding an in-world panel

A modal panel that opens next to the player in a world (a device's dialog, a picker, a list) derives from `UiPanel`
([`UiPanel.cs`](../../client/Assets/BlocksBeyondTheStars/Scripts/UiPanel.cs), #2913) instead of hand-rolling the canvas,
the modal overlay, the menu-owner arbiter, the Esc guard and `L(key)`: give it a `CanvasName` and a
`CanvasSortingOrder`, pick one of the three shapes in [UI_PANELS.md](UI_PANELS.md) (build once and toggle; canvas once
with an overlay per open; build on open and destroy on close), and add it in `WorldRig.Build` with `x.Game = boot;`
right after its `AddComponent` — setting `Game` registers it in `GameBootstrap.Context`. Callers reach it as
`Game?.Context.Panel<XxxUi>()`; do not add a `static Instance`. A view of the rig that is not such a panel (an FX or
world-object view, a prompt) gets a typed entry in `RigViews.cs` instead, set in `WorldRig.Build` right after its
`AddComponent` (`boot.Views.X = x;`) and read as `Game.Views.X` (#2914). `UiPanelEditModeTests` and
`RigViewsEditModeTests` (suite `UnityEdit`) pin the base and both registries; as for every `client/Assets` change, build
the client locally, because PR CI never compiles it.
