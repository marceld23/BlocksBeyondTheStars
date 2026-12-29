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
uv run --no-project python tools/workbench/job_queue.py heavy <who> -- dotnet test tests/BlocksBeyondTheStars.Tests -c Release --filter "FullyQualifiedName~ShipTrim"
uv run --no-project python tools/workbench/job_queue.py who
```

| Lane | For | Waits for an open Unity or game window |
|---|---|---|
| `heavy` | `dotnet build` and `dotnet test`, Unity tests, the player build, the game | yes |
| `pictures` | preview pictures; `preview.ps1` goes there by itself | yes |
| `light` | compile checks without Unity | no |
| `calc` | long calculations on one core, for example `filmset` | no |

- One job per lane, first come, first served. The lanes run beside each other, so pictures can be taken during a test run.
- Never two test runs at once, and never two jobs that start Unity, whatever their lane.
- The locks end with their process. A crash or a killed job never blocks the queue.
- The queue looks into the scripts it starts: a script that calls `filmset` and `dotnet build` is a heavy job.
- `preview.ps1` (and so `trial.py`) starts the `job_queue.py` of its own worktree. When all workers shall use one newer copy, name it for the
  session: `$env:BBTS_QUEUE = '<worktree>/tools/workbench/job_queue.py'`.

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

1. **One job, one worktree.** Nobody works in the main checkout.
2. **Analyse first**, in the code and the data, not in the documents alone. Have somebody else try to refute the result before building on it.
3. **Pictures of the state before** the change, with the same tool that takes the later ones.
4. **Build** in tasks that own their files. Shared files get small, separate edits; everybody reads a file again right before editing it.
5. **Tests that fail without the change**, a few classes per run, always through the queue.
6. **Review by somebody who did not build it**, then corrections, then pictures of the state after.
7. **Look at every picture** from every side. A calculation does not see a floating lamp.
8. **Before the pull request:** the checks in [AGENTS.md](../../AGENTS.md), the Unity EditMode goldens, a local player build, and a person who plays it.

A brief for a worker names: the goal and what is out of scope, the files it owns, the files others own, the queue label, the pictures that
exist already, the tests it must run and the form of its report (what was done, files, numbers, tests, what nobody has seen yet).
