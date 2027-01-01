# Workbench: a queue, windowless preview pictures and quick checks

Tools for larger changes on one Windows machine, above all when several workers (people or AI agents) edit at the same time.
Nothing here ships with the game and no pull request check runs it.

| File | What it does |
|---|---|
| `job_queue.py` | One queue for every heavy job of the machine, shared by all worktrees |
| `preview/trial.py` | Preview pictures of the current, uncommitted state, without a window |
| `preview/preview.ps1` | The picture run itself (a Unity batch run); `trial.py` calls it |
| `preview/sheets.py` | Contact sheets of a picture run |
| `preview/unity/` | The scripts Unity gets for a picture run and loses again afterwards |
| `client_compile_check.py` | Compiles `client/Assets` scripts without starting Unity; `--target web` or `windows` as the player does, not as the Editor does |
| `shader_check.py` | Compiles shader passes without starting Unity |
| `unity_edit_tests.ps1` | Unity EditMode tests with a filter, without a window |
| `locale_keys.py` | Puts finished texts into all 14 language files at once |
| `test_job_queue.py` | Tests of the queue |

You need Windows, [uv](https://docs.astral.sh/uv/), PowerShell 7 and the Unity editor of the project (`scripts/resolve-unity.ps1` finds it).

## The queue

```powershell
uv run --no-project python tools/workbench/job_queue.py light <who> -- dotnet build tests/BlocksBeyondTheStars.Tests -c Release -v q '-nodeReuse:false'
uv run --no-project python tools/workbench/job_queue.py heavy <who> -- dotnet test tests/BlocksBeyondTheStars.Tests -c Release --no-build --filter "FullyQualifiedName~ShipTrim"
uv run --no-project python tools/workbench/job_queue.py who
uv run --no-project python tools/workbench/job_queue.py tests 3     # two or three plain test runs at once, until "tests 1"
uv run --no-project python tools/workbench/job_queue.py builds 2    # two plain builds at once, until "builds 1"
```

| Lane | For | Waits for an open Unity or game window |
|---|---|---|
| `heavy` | `dotnet test --no-build`, Unity tests, the player build, the game | yes |
| `pictures` | preview pictures; `preview.ps1` goes there by itself | yes |
| `light` | compiling: `dotnet build`, compile checks without Unity | no |
| `calc` | long calculations on one core, for example `filmset` | no |

- One job per lane, first come, first served. The lanes run beside each other, so pictures can be taken during a test run.
- **Compile in `light`, test in `heavy` with `--no-build`.** The heavy lane is the bottleneck of a team: a build in it makes everybody wait for
  somebody else's tests. Always build first; `--no-build` tests whatever was built last.
- One test run at a time, and never two jobs that start Unity, whatever their lane.
- **When many builders queue for tests, `tests 2` or `tests 3` opens more places for plain test runs** (ask the owner of the machine first, for
  each number, and put it back with `tests 1` at the end). It pays because one run of the server suite uses four threads at most (`xunit.runner.json`); on 2026-12-29 a run held
  up twelve others while using less than one core. No further place opens while less than 10 GB of memory are free. Unity, the player build,
  the game and a whole suite (`dotnet test` without `--filter`) still get the lane alone. A test with a time limit that fails beside another
  run is run alone once before anybody looks for a bug.
- **Then compiling becomes the next bottleneck, and `builds 2` opens a second place in `light`** (ask the owner first here too, and end with
  `builds 1`). Measured on 2026-12-29 with eleven workers: a build took one minute and waited five to ten for its turn, while the machine used 8
  of its 16 cores. Only `dotnet build` and the client compile check take the second place. Two jobs that work in the same checkout never run at
  once; the queue reads the checkout from the folder a job starts in and from the full paths in its command, so start a job in the worktree it
  is about. The second place stays closed while Unity, a player build or the game runs, and below 6 GB of free memory. While such a
  job only waits for the last tests to end, builds go on: at first the place closed at once and stood empty for 15 minutes with seven builds waiting.
- A job that needs Unity waits in the queue until no other Unity runs, and tests pass it meanwhile. A picture run lets an older one of these jobs
  go first. Before, it took the heavy lane first and
  held up every test while it waited for the pictures.
- Changing the queue while it is in use: try the new version as a copy with `BBTS_QUEUE_DIR` set to an empty folder and short stand-in jobs
  (`python -c "…" dotnet test` counts as a test run). Jobs that already wait keep the old rules until they are through.
- Workers with older branches start the lead's copy of `job_queue.py` by its full path, for every lane. All copies share the queue, but an older
  one does not know the second places, and nothing is built beside a job of an older copy because it does not say where it works.
- One job per worker in the heavy lane. Do not rebuild a test project while an own run of it waits: the run would test something else, and a build
  during a run fails on locked files.
- One run, one filter with all your test classes, at most about five minutes. Write the output to a log file and read the log; never run
  something again only to see its output. Wide suites are for the end of a round, not for every worker.
- The locks end with their process. A crash or a killed job never blocks the queue.
- The queue looks into the scripts it starts: a script that calls `filmset` and `dotnet build` is a heavy job.
- `preview.ps1` (and so `trial.py`) starts the `job_queue.py` of its own worktree. When all workers shall use one newer copy, name it for the
  session: `$env:BBTS_QUEUE = '<worktree>/tools/workbench/job_queue.py'`.

## Commands on Windows with several workers

Measured on 2026-12-29 with seven workers on one machine. The processor was at 15 %, the disk idle, and still everything crawled: security
software checked every program start one after the other, about four per second for the whole machine.

| Start | Time |
|---|---|
| `cmd`, `git` directly | 0.2 s |
| `node` directly | 0.6 s |
| an empty Git Bash | 3.9 s |
| `node` through Git Bash | 10.3 s |
| one Git Bash call of a worker, on average | 77 s |

- So count program starts, not processor time. On such a machine use PowerShell 7 and its own commands (`Get-Content`, `Select-String`) or the
  file tools of the agent, not Git Bash, `grep`, `sed` or `.sh` scripts. One call that does five things beats five calls.
- Not every program is slow for the same reason: with 627 processes and Unity compiling shaders, `tasklist` took 125 s while an empty `cmd` took
  0.4 s. The queue asked it twice before every test run; it now asks Windows directly (2 s in all). In scripts use `Get-Process` instead.
- Hooks that start a program at every tool call of an agent cost the same again, for every worker. Switch off those nobody needs.
- If everything is slow, measure before blaming the load: time one empty start of each shell and look at the processor beside it.
- PowerShell cuts an unquoted `-name:value` in two. Quote such switches (`'-nodeReuse:false'`, `'-p:X=Y'`).
- Look at the exit code, not only at the count of errors: a build that never started also reports none.
- PowerShell reads typographic quotation marks as quotes. Put texts that contain them into a file, never into a command.
- To measure frame times, keep both kinds of work away: take the heavy lane and inside it the light one
  (`job_queue.py heavy <who> -- uv run --no-project python tools/workbench/job_queue.py light <who> -- <the run>`). A second game rendering beside it once doubled the measured GPU time.
- A laptop with two graphics cards measures a weak one too: `-force-device-index 1` starts the game on the second card. Read the card's name in the
  probe's report before believing a number.
- Tests read `data/` while they run. Merge nothing into a worktree and edit no data there while a test of it runs or waits: it would test a mixture.
- `client_compile_check.py --reference <worktree>` borrows the Unity files of a checkout in which Unity has compiled the client once, so a fresh
  worktree can be checked without opening Unity in it.

## Preview pictures

One worktree beside the main checkout belongs to the tool. Create it once:

```powershell
git worktree add --detach ../<main checkout>-preview
```

Then, from the worktree you work in:

```powershell
uv run --no-project python tools/workbench/preview/trial.py my-look -What ships -Only scout,courier + -What npc
```

| `-What` | Pictures |
|---|---|
| `ships` | every player ship from the bow, the stern, the side and below, and the menu scene; for an open cockpit also its pilot and the view from the seat |
| `npc` | drones, UFO, traders, pirates and the other ships one cannot fly |
| `giants` | the giant ships and the escort cruiser |
| `vehicles` | speeder, boat and Guardian speeder, with a driver, and the miniatures in the hand |
| `figures` | villagers and players in six poses, and a colour card that shows how a colour from the data arrives on a figure |
| `faces` | the twelve moods and the talking mouth on nine kinds of people, each as large as it is 1.5, 3 and 8 m away on a 1080-line screen |
| `buildings` | houses, streets, districts, stations, camps, monuments, ruins and every landmark on the ground of a planet: from eye height at 8, 15 and 30 m (large ones 30, 60 and 150 m) and from above; stations from outside and from where one arrives |
| `intro` | the intro film, one picture per second (`-Only 12-20`, `-Aspects 16:9,4:3,21:9`, `-Ending short`) |

**Several workers, one shared picture run.** Every change to another branch costs 7 to 14 minutes (libraries, import) before the first picture; the
pictures themselves take about ten a minute. On 2026-12-29 eight builders took their own runs one after the other: 160 minutes of runs, 100 of
them for the changes. So merge the finished branches into one, take all scenes in one run (`+` starts a second one on the same state for almost
nothing), and let everybody look at their own pictures in the common folder. Runs that wait go in the order they came, and `job_queue.py who`
shows them with the time they came. Before, the next one was whoever asked first when the place became free: one run waited two and a half hours
while eight others went past it, and nobody saw it. A `trial.py` from before that change does not stand in the row.

`-Quality` and `-Lang` choose the graphics level and the language. The pictures are drawn by the game's own classes, not by an imitation, and
land in `artifacts/previews/<who>/` of the main checkout together with contact sheets. No window opens, no save is touched. If a run is killed
from outside, `preview.ps1 -Clean` takes its leftovers away; the next run does it too.

A ship that is not in the game yet can be looked at too: put its `ships.json` entry and its `<layout>.json` into a folder, set the
environment variable `BBTS_PREVIEW_DRAFT` to that folder and take `-What ships -Only <key>`.

The scenes of `buildings` are pinned (`PreviewBuildingScenes.cs`): same seed, ground, place and camera on every run, so two runs can be laid side
by side. `-Only town_row,station_*` picks some, `-Only level=Low` takes the pictures on another graphics level, `-Generation 63` makes the
buildings of an older terrain generation. Every run also writes `counts.tsv`: vertices, triangles and collider triangles of each building on High,
Medium, Low and Potato, without the ground it stands on. The camera goes by the boxes in `buildings_boxes.tsv`, not by today's building; a new
scene takes its line from the `boxes.tsv` of its first run. All scenes: add `-Timeout 5400`.

Only your own buildings, plain and refined, from the worktree you work in (committed or not, that does not matter):

```powershell
uv run --no-project python tools/workbench/preview/trial.py my-before -What buildings -Only "lodge_*,factory" -Generation 63
uv run --no-project python tools/workbench/preview/trial.py my-after -What buildings -Only "lodge_*,factory" -Generation 64
uv run --no-project --with pillow python tools/workbench/preview/compare.py ../SpaceCraft/artifacts/previews/my-before ../SpaceCraft/artifacts/previews/my-after
```

`compare.py` puts both runs into one sheet (`compare*.jpg` in the second folder), a row before and a row after, and prints how the mesh counts
changed; scene names behind the two folders pick some. The preview worktree is shared: `trial.py` waits for the trial of another worker and then
brings the worktree to your commit by itself. Change the building, take only the second run again, compare again.

| Run | Time (with other work on the machine) |
|---|---|
| start of Unity, once per run | 1 to 2 minutes |
| the first run on another commit (libraries and import) | up to 10 minutes more |
| a scene with `level=High` in `-Only` | 6 to 40 seconds, 14 on average |
| a scene with the counts of all four levels | 26 seconds on average |
| all scenes, all levels | 55 minutes |

A new group is a `Preview<Name>.cs` beside the others plus a line in `PreviewEntry.cs` and in the `-What` list.

The intro's landscape is baked by `dotnet run --project src/BlocksBeyondTheStars.Tools -- filmset` (lane `calc`). The pictures of the README
and the store pages come from the running game instead: `scripts/capture-screenshots.ps1` and `scripts/capture-stills.ps1`.
Their switches and shot manifests are described in [docs/screenshots/README.md](../../docs/screenshots/README.md).

## The way of working

1. **One job, one worktree.** Nobody works in the main checkout. With several builders every one gets a worktree and a branch of its own, and one
   person, the lead, merges them.
2. **Analyse first**, in the code and the data, not in the documents alone. Have somebody else try to refute the result before building on it.
3. **Pictures of the state before** the change, with the same tool that takes the later ones.
4. **Build** in tasks that own their files. Shared files get small, separate edits; everybody reads a file again right before editing it.
   For more than a handful of tasks see "Many builders at once".
5. **Tests that fail without the change**, a few classes per run, always through the queue.
6. **Review by somebody who did not build it**, then corrections, then pictures of the state after.
7. **Look at every picture** from every side. A calculation does not see a floating lamp.
8. **Before the pull request:** the checks in [AGENTS.md](../../AGENTS.md), the Unity EditMode goldens, a local player build, and a person who plays it.

### Many builders at once

1. **A contract before the first builder.** One paper fixes names, messages, numbers, text keys and who owns which file. It is settled by
   somebody trying to break it, not by the first two builders who disagree.
2. **A small first wave by one hand:** the shared types, messages and empty classes everybody builds on. It must compile and be green before
   the others branch off.
3. **Waves by dependency.** A task starts as soon as what it needs is merged, not when the whole wave is done. About six builders at once are
   enough for one machine.
4. **Builders commit on their own branch** and do not merge, rebase, stash or push. The lead merges with `--no-ff`, builds after every merge and
   writes down what the reports ask of others, so that it reaches the next brief.
5. **Shared baselines, `TODO.md`, the changelog and the locale files belong to the lead** or to one named task. That is where branches collide.
6. **Start builders in a way that lets you talk to them and continue them.** A builder that cannot be reached can only be stopped, and its
   knowledge is gone. If one has to be replaced, its successor gets the same worktree and a note of what is finished, half done and open.
7. **A merge without a conflict proves nothing.** Two builders can change neighbouring lines that fit in Git and contradict each other in
   meaning: one widened a check to "not on the ground", the other ended the flight two lines below that check, and the merged command refused
   what both had tested. So after every merge the lead runs the own test classes of BOTH sides, and when one task swaps a rule in many
   places, looks through those places in every branch that was built beside it.
8. **A builder that stops without a report may have uncommitted work.** Look at `git status` of its worktree before starting anybody else there.
9. **Split a long job so that the shared lane is held only for the part that needs it.** Before a player build: the libraries, the bundled
   server and the tests go through their own lanes side by side, and only Unity itself (`build-client.ps1 -SkipPrereqs`) takes the lane alone.
   A test run of dozens of classes holds up everybody; several runs of a few minutes do not.
10. **Rules that turn out wrong are changed in the rules file at once,** and running builders are told. Seven people repeating a slow habit
    cost more than any single mistake.
11. **A new world generation is switched on last, and then everything runs once:** the whole server suite in a few filters side by side, and the
    tests marked `Slow`, which no pull request runs. The switch to refined structures turned twelve tests red. Ten compared a new building
    with an old one; two let the trains of Earth ride every line and found a true fault, a canopy that hung into their street.
12. **Time a slow step before speeding it up, and compare a fingerprint of the result.** 575 of 650 ms sat in one search over an empty floor. It
    takes 32 ms now, and the fingerprint proves that the ruin is the same.

### The brief

A brief for a worker names: the goal and what is out of scope, the files it owns, the files others own, the queue label, the pictures that
exist already, the tests it must run and the form of its report (what was done, files, numbers, tests, what nobody has seen yet).
