"""Preview pictures of the CURRENT, uncommitted state of this worktree, taken in a worktree of their own, without a window.

  uv run --no-project python tools/workbench/preview/trial.py <who> <preview.ps1 arguments> [+ <arguments of a second run> ...]
  uv run --no-project python tools/workbench/preview/trial.py my-look -What ships -Only scout,courier + -What npc
  uv run --no-project python tools/workbench/preview/trial.py my-film -What intro -Only 17-24 -Aspects 16:9

This worktree is only read. Before the run the preview worktree goes to its commit, and its changed and new files are mirrored there (only
what differs, so Unity imports little). -Sync is added by itself when the commit or something outside client/ changed. One trial at a time
(file lock), so workers with different worktrees take turns; the Unity run waits in the shared queue by itself (BBTS_QUEUE names another copy of job_queue.py).
Pictures and contact sheets: artifacts/previews/<who>/ of the main checkout (git-ignored).

The preview worktree is <main checkout>-preview beside the main checkout (BBTS_PREVIEW_WORKTREE overrides it). It belongs to this tool:
whatever is changed there by hand may be overwritten.
"""
import filecmp
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import time

HERE = pathlib.Path(__file__).resolve().parent
SOURCE = HERE.parents[2]
sys.path.insert(0, str(HERE.parent))
import job_queue

STATE_HOME = pathlib.Path(os.environ["LOCALAPPDATA"]) / "bbts-workbench"


def git(repo, *args):
    return subprocess.run(["git", "--no-optional-locks", "-C", str(repo), "-c", "core.quotepath=off", *args], check=True, capture_output=True,
                          text=True, encoding="utf-8").stdout.splitlines()


MAIN = pathlib.Path(git(SOURCE, "rev-parse", "--path-format=absolute", "--git-common-dir")[0]).parent
PREVIEW = pathlib.Path(os.environ.get("BBTS_PREVIEW_WORKTREE") or MAIN.with_name(MAIN.name + "-preview"))
STATE = STATE_HOME / "mirror.json"


def say(text):
    print(f"[trial {time.strftime('%H:%M:%S')}] {text}", flush=True)


def ready():
    """The preview worktree exists; otherwise says what to do."""
    if not PREVIEW.exists():
        print(f"There is no preview worktree yet. Create it once (its first Unity import takes a while):\n"
              f"  git worktree add --detach {PREVIEW.as_posix()} {git(SOURCE, 'rev-parse', 'HEAD')[0]}\n"
              f"Copying client/Library from a worktree that has one saves most of the import.")
        return False
    return True


def take_back(files):
    """Files of an earlier trial go back to the commit of the preview worktree; those it does not have are deleted."""
    known = set(git(PREVIEW, "ls-files"))
    back = [f for f in files if f in known]
    if back:
        subprocess.run(["git", "-C", str(PREVIEW), "checkout", "-q", "HEAD", "--pathspec-from-file=-"], check=True, input="\n".join(back),
                       text=True, encoding="utf-8")
    for f in set(files) - known:
        (PREVIEW / f).unlink(missing_ok=True)


def same_commit(state):
    """The preview worktree goes to the commit of this one, whoever took the last trial."""
    head = git(SOURCE, "rev-parse", "HEAD")[0]
    if git(PREVIEW, "rev-parse", "HEAD")[0] == head:
        return state
    take_back(state["files"])
    subprocess.run(["git", "-C", str(PREVIEW), "checkout", "-q", "--detach", head], check=True)
    say(f"preview worktree now on {head[:9]}")
    state = {"files": [], "sync": True}
    STATE.write_text(json.dumps(state), encoding="utf-8")
    return state


def mirror():
    """Brings the preview worktree to the state of this one; returns True when something outside client/ changed since the last sync."""
    state = same_commit(json.loads(STATE.read_text(encoding="utf-8")) if STATE.exists() else {"files": [], "sync": True})
    want = set(git(SOURCE, "diff", "--name-only", "--diff-filter=AMT", "HEAD")) | set(git(SOURCE, "ls-files", "-o", "--exclude-standard"))
    want = {f for f in want if "ZzPreviewTool" not in f and not f.startswith("tools/workbench/")}
    gone = set(git(SOURCE, "diff", "--name-only", "--diff-filter=D", "HEAD"))
    changed = []
    for f in sorted(want):
        a, b = SOURCE / f, PREVIEW / f
        if not a.exists():
            continue
        if not b.exists() or not filecmp.cmp(a, b, shallow=False):
            b.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(a, b)
            changed.append(f)
    for f in sorted(gone):
        if (PREVIEW / f).exists():
            (PREVIEW / f).unlink()
            changed.append(f)
    old = sorted(set(state["files"]) - want - gone)  # taken back here since the last trial
    take_back(old)
    changed += old
    sync = state["sync"] or any(not f.startswith("client/Assets/") for f in changed)
    STATE.write_text(json.dumps({"files": sorted(want | gone), "sync": sync}), encoding="utf-8")
    say(f"mirrored: {len(changed)} of {len(want) + len(gone)} files differed, sync {'yes' if sync else 'no'}")
    return sync


def synced():
    state = json.loads(STATE.read_text(encoding="utf-8"))
    state["sync"] = False
    STATE.write_text(json.dumps(state), encoding="utf-8")


def take(who, runs):
    out = MAIN / "artifacts" / "previews" / who
    code, sync = 0, mirror()
    for arguments in runs:
        command = ["pwsh", "-NoProfile", "-File", str(HERE / "preview.ps1"), "-Repo", str(PREVIEW), "-Out", str(out), *arguments]
        if sync and "-Sync" not in arguments:
            command.append("-Sync")
        result = subprocess.run(command, check=False).returncode
        say(f"{' '.join(arguments)}: exit {result}, pictures in {out}")
        if result == 0 and sync:
            sync = False
            synced()
        code = code or result
    return code


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        return 2
    who = re.sub(r"[^\w-]", "_", sys.argv[1])
    runs = [[]]
    for a in sys.argv[2:]:
        if a == "+":
            runs.append([])
        else:
            runs[-1].append(a)
    if not ready():
        return 3
    STATE_HOME.mkdir(parents=True, exist_ok=True)
    ticket, remind = job_queue.draw_ticket("trial", who, "trial"), job_queue.Reminder()  # first come, first served; "job_queue.py who" shows the row
    try:
        with open(STATE_HOME / "trial.lock", "a+") as lock:
            while job_queue.ahead(ticket) or not job_queue.try_lock(lock):
                remind(f"{who} waits for another trial, {len(job_queue.ahead(ticket))} before it in the row")
                time.sleep(2)
            ticket.unlink(missing_ok=True)
            try:
                return take(who, runs)
            finally:
                job_queue.unlock(lock)
    finally:
        ticket.unlink(missing_ok=True)


if __name__ == "__main__":
    sys.exit(main())
