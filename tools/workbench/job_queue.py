"""One queue for everything that must not run twice at the same time on one development machine (Windows).

  uv run --no-project python tools/workbench/job_queue.py heavy    <who> -- <command ...>   dotnet test --no-build, Unity, the game
  uv run --no-project python tools/workbench/job_queue.py pictures <who> -- <command ...>   preview pictures (chosen by itself)
  uv run --no-project python tools/workbench/job_queue.py light    <who> -- <command ...>   dotnet build, compile checks without Unity
  uv run --no-project python tools/workbench/job_queue.py calc     <who> -- <command ...>   long calculations on one core
  uv run --no-project python tools/workbench/job_queue.py who                               who holds a lane, who waits
  uv run --no-project python tools/workbench/job_queue.py tests <1|2>                       how many plain test runs may run at once

Each lane runs one job at a time, first come, first served; the four lanes run beside each other. So there is one test run at a time,
but a picture run may go on beside it. Two jobs that start Unity never run at once, whatever their lane. Heavy jobs and picture runs
also wait while somebody else has Unity or the game open: people come before the queue.

With "tests 2" (for the whole machine, until "tests 1") a second plain test run may go on beside the first, while enough memory is
free. Unity, a player build and the game still have the heavy lane for themselves.

All worktrees of the machine share the queue: its files are in %LOCALAPPDATA%/bbts-workbench/queue (BBTS_QUEUE_DIR overrides it).
The locks are Windows file locks and end with the process that holds them, so a crash never blocks anybody.
"""
import contextlib
import ctypes
import msvcrt
import os
import pathlib
import re
import subprocess
import sys
import time

LANES = ("heavy", "pictures", "light", "calc")
SECOND = "heavy2"  # the second place of the heavy lane, for plain test runs only
SECOND_NEEDS_GB = 10  # free memory; a test run with many servers takes several GB
WINDOWS = ("unity.exe", "blocksbeyondthestars.exe")
HOME = pathlib.Path(os.environ.get("BBTS_QUEUE_DIR") or pathlib.Path(os.environ.get("LOCALAPPDATA", pathlib.Path.home())) / "bbts-workbench" / "queue")
GIT_BASH = pathlib.Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "Git" / "usr" / "bin" / "bash.exe"

PLAIN_TEST = re.compile(r"\bdotnet(\.exe)?\s+test\b", re.IGNORECASE)
UNITY = re.compile(r"unity\.exe|build-client|preview\.ps1|unity_edit_tests|UnityEdit|UnityPlay", re.IGNORECASE)
GAME = re.compile(r"blocksbeyondthestars\.exe|-perfProbe", re.IGNORECASE)
PICTURES = re.compile(r"preview\.ps1", re.IGNORECASE)
CALCULATION = re.compile(r"\bfilmset\b", re.IGNORECASE)
NOT_ONLY_CALCULATION = re.compile(r"dotnet (test|build|format)|unity|preview\.ps1|build-client|pwsh|compile_check", re.IGNORECASE)


def say(text):
    print(f"[queue {time.strftime('%H:%M:%S')}] {text}", flush=True)


def full_text(command):
    """The command line together with the text of the scripts it starts: what a job does decides its lane, not only its name."""
    text = " ".join(command)
    for part in command:
        if part.endswith((".sh", ".ps1")) and not PICTURES.search(part) and os.path.isfile(part):
            text += "\n" + pathlib.Path(part).read_text(encoding="utf-8", errors="replace")
    return text


def lane_of(asked, command):
    """The lane a job really belongs to. Only 'heavy' is corrected: a job never moves into the heavy lane by itself."""
    if asked != "heavy":
        return asked
    if PICTURES.search(" ".join(command)):
        return "pictures"
    text = full_text(command)
    return "calc" if CALCULATION.search(text) and not NOT_ONLY_CALCULATION.search(text) else "heavy"


def is_plain_test(command):
    text = full_text(command)
    return bool(PLAIN_TEST.search(text)) and not UNITY.search(text) and not GAME.search(text)


def try_lock(file):
    try:
        file.seek(0)
        msvcrt.locking(file.fileno(), msvcrt.LK_NBLCK, 1)
        return True
    except OSError:
        return False


def unlock(file):
    file.seek(0)
    msvcrt.locking(file.fileno(), msvcrt.LK_UNLCK, 1)


def alive(pid):
    kernel = ctypes.windll.kernel32
    handle = kernel.OpenProcess(0x1000, False, pid)
    if not handle:
        return False
    code = ctypes.c_ulong()
    kernel.GetExitCodeProcess(handle, ctypes.byref(code))
    kernel.CloseHandle(handle)
    return code.value == 259  # STILL_ACTIVE


def waiting(lane):
    """The tickets of a lane, oldest first. A ticket ends with its process."""
    tickets = []
    for file in sorted((HOME / "tickets").glob(f"{lane}_*")):
        if alive(int(file.name.split("_")[2])):
            tickets.append(file)
        else:
            file.unlink(missing_ok=True)
    return tickets


def ahead(ticket):
    return [other for other in waiting(ticket.name.split("_")[0]) if other.name < ticket.name]


def two_tests():
    return (HOME / "two_tests").exists()


def free_memory_gb():
    class Status(ctypes.Structure):
        _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [(name, ctypes.c_ulonglong) for name in (
            "total", "free", "total_page", "free_page", "total_virtual", "free_virtual", "free_extended")]

    status = Status(length=ctypes.sizeof(Status))
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status))
    return status.free / 2**30


def take_place(lane, ticket, plain_test, files):
    """The place a job may start in now, or None. A plain test may take the second place of the heavy lane as soon as no job of this
    kind of ticket is ahead of it (the tickets of an older copy of this script carry no mark: they only know the first place)."""
    before = ahead(ticket)
    if not before and try_lock(files[lane]):
        return lane
    may_share = plain_test and two_tests() and not any(other.name.endswith(("_test", "_alone")) for other in before)
    if may_share and free_memory_gb() >= SECOND_NEEDS_GB and try_lock(files[SECOND]):
        return SECOND
    return None


def open_windows():
    """Unity or the game, whoever started it."""
    out = subprocess.run(["tasklist", "/fo", "csv", "/nh"], capture_output=True, text=True, errors="replace", check=False).stdout.lower()
    return [name for name in WINDOWS if f'"{name}"' in out]


def unity_belongs_to_the_queue():
    with open(HOME / "unity.lock", "a+") as file:
        if not try_lock(file):
            return True
        unlock(file)
        return False


class Reminder:
    """Says at most once a minute what a job waits for."""

    def __init__(self):
        self.last = 0.0

    def __call__(self, text):
        if time.time() - self.last > 60:
            self.last = time.time()
            say(text)


@contextlib.contextmanager
def one_unity(who, needed, remind):
    if not needed:
        yield
        return
    with open(HOME / "unity.lock", "a+") as file:
        while not try_lock(file):
            remind(f"{who} waits for the Unity of another lane")
            time.sleep(1.5)
        try:
            yield
        finally:
            unlock(file)


def wait_for_people(who, starts_unity, remind):
    """Waits until nobody's window is open, twice in a row: between two windows of one run there is a gap."""
    quiet = 0
    while quiet < 2:
        busy = open_windows()
        if not starts_unity and "unity.exe" in busy and unity_belongs_to_the_queue():
            busy.remove("unity.exe")
        if busy:
            quiet = 0
            remind(f"{who} waits for an open window: {', '.join(busy)}")
            time.sleep(5)
        else:
            quiet += 1
            if quiet < 2:
                time.sleep(6)


def holder(lane):
    file = HOME / f"{lane}.txt"
    return file.read_text(encoding="utf-8") if file.exists() else "free"


def show():
    for lane in LANES:
        print(f"{lane:9} {holder(lane)}")
        if lane == "heavy" and (two_tests() or holder(SECOND) != "free"):
            print(f"{'':9} {holder(SECOND)}  (second test run)")
        for ticket in waiting(lane):
            print(f"{'':9}   waits: {ticket.read_text(encoding='utf-8')}")
    print("open windows:", ", ".join(open_windows()) or "none")
    return 0


def run(asked, who, command):
    if command[0] == "bash":
        command[0] = str(GIT_BASH)  # a plain "bash" would be the Linux subsystem
    lane = lane_of(asked, command)
    if lane != asked:
        say(f"{who}: this run belongs to the lane '{lane}'")
    starts_unity = lane in ("heavy", "pictures") and bool(UNITY.search(full_text(command)))
    plain_test = lane == "heavy" and is_plain_test(command)
    remind, start = Reminder(), time.time()
    (HOME / "tickets").mkdir(parents=True, exist_ok=True)
    ticket = HOME / "tickets" / f"{lane}_{int(start * 1000)}_{os.getpid()}_{'test' if plain_test else 'alone'}"
    ticket.write_text(who, encoding="utf-8")
    with open(HOME / f"{lane}.lock", "a+") as first, open(HOME / f"{SECOND}.lock", "a+") as second:
        files = {lane: first, SECOND: second}
        held = []
        try:
            while not (place := take_place(lane, ticket, plain_test, files)):
                remind(f"{who} waits for: {holder(lane)}")
                time.sleep(1.5)
            held.append(place)
            while lane == "heavy" and not plain_test and SECOND not in held:  # Unity, a build or the game: nothing beside it
                if try_lock(second):
                    held.append(SECOND)
                else:
                    remind(f"{who} waits for: {holder(SECOND)}")
                    time.sleep(1.5)
            with one_unity(who, starts_unity, remind):
                if lane in ("heavy", "pictures"):
                    wait_for_people(who, starts_unity, remind)
                ticket.unlink(missing_ok=True)
                (HOME / f"{place}.txt").write_text(f"{who} since {time.strftime('%H:%M:%S')}: {' '.join(command)[:140]}", encoding="utf-8")
                say(f"{who} runs (waited {int(time.time() - start)} s)")
                return subprocess.run(command, check=False).returncode
        finally:
            ticket.unlink(missing_ok=True)
            for name in held:
                (HOME / f"{name}.txt").write_text("free", encoding="utf-8")
                unlock(files[name])


def main(arguments):
    HOME.mkdir(parents=True, exist_ok=True)
    if arguments == ["who"]:
        return show()
    if len(arguments) == 2 and arguments[0] == "tests" and arguments[1] in ("1", "2"):
        if arguments[1] == "2":
            (HOME / "two_tests").touch()
        else:
            (HOME / "two_tests").unlink(missing_ok=True)
        print(f"plain test runs at once: {arguments[1]}")
        return 0
    if len(arguments) < 4 or arguments[0] not in LANES or arguments[2] != "--":
        print(__doc__)
        return 2
    return run(arguments[0], arguments[1], arguments[3:])


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
