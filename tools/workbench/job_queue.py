"""One queue for everything that must not run twice at the same time on one development machine (Windows).

  uv run --no-project python tools/workbench/job_queue.py heavy    <who> -- <command ...>   dotnet test --no-build, Unity, the game
  uv run --no-project python tools/workbench/job_queue.py pictures <who> -- <command ...>   preview pictures (chosen by itself)
  uv run --no-project python tools/workbench/job_queue.py light    <who> -- <command ...>   dotnet build, compile checks without Unity
  uv run --no-project python tools/workbench/job_queue.py calc     <who> -- <command ...>   long calculations on one core
  uv run --no-project python tools/workbench/job_queue.py who                               who holds a lane, who waits
  uv run --no-project python tools/workbench/job_queue.py tests <1|2|3>                     how many plain test runs may run at once
  uv run --no-project python tools/workbench/job_queue.py builds <1|2>                      how many plain builds may run at once

Each lane runs one job at a time, first come, first served; the four lanes run beside each other. So there is one test run at a time,
but a picture run may go on beside it. Two jobs that start Unity never run at once, whatever their lane. Heavy jobs and picture runs
also wait while somebody else has Unity or the game open: people come before the queue.

With "tests 2" or "tests 3" (for the whole machine, until "tests 1") a second and a third plain test run may go on beside the first,
while enough memory is free. Unity, a player build, the game and a whole suite ("dotnet test" without --filter) still have the heavy lane
for themselves.

"builds 2" opens a second place of the light lane in the same way, for "dotnet build" and the client compile check only. Two jobs that
work in the same checkout never run at once, and the second place stays closed while Unity, a player build or the game has the heavy lane.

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
THIRD = "heavy3"
MORE_TESTS_NEED_GB = 10  # free memory; a test run with many servers takes several GB
ALONE = "heavy_alone"  # held by Unity, a player build or the game from the moment it has the lane: no test run may slip in beside it
SECOND_BUILD = "light2"  # the second place of the light lane, for plain builds only
SECOND_BUILD_NEEDS_GB = 6
PLACES = {"heavy": (SECOND, THIRD, ALONE), "light": (SECOND_BUILD,)}
WINDOWS = ("unity.exe", "blocksbeyondthestars.exe")
HOME = pathlib.Path(os.environ.get("BBTS_QUEUE_DIR") or pathlib.Path(os.environ.get("LOCALAPPDATA", pathlib.Path.home())) / "bbts-workbench" / "queue")
GIT_BASH = pathlib.Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "Git" / "usr" / "bin" / "bash.exe"

PLAIN_TEST = re.compile(r"\bdotnet(\.exe)?\s+test\b", re.IGNORECASE)
WHOLE_SUITE = re.compile(r"\bdotnet(\.exe)?\s+test\b(?![^\n;]*--filter)", re.IGNORECASE)  # a test run without a filter
PLAIN_BUILD = re.compile(r"\bdotnet(\.exe)?\s+build\b|client_compile_check", re.IGNORECASE)
BORROWED = re.compile(r"--reference[\s=]+\S+", re.IGNORECASE)  # a checkout a job only reads
ABSOLUTE = re.compile(r"[A-Za-z]:[\\/][^\s\"';|&]+")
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
    """A run of chosen tests. A whole suite is none: it has the lane for itself."""
    text = full_text(command)
    return bool(PLAIN_TEST.search(text)) and not any(other.search(text) for other in (WHOLE_SUITE, UNITY, GAME))


def is_plain_build(command):
    text = full_text(command)
    return bool(PLAIN_BUILD.search(text)) and not any(other.search(text) for other in (PLAIN_TEST, UNITY, GAME))


def checkout(path):
    """The checkout a path belongs to, or None."""
    path = pathlib.Path(os.path.abspath(path))
    return next((folder for folder in (path, *path.parents) if (folder / ".git").exists()), None)


def folders_of(command):
    """The checkouts a job works in. Two builds in the same one would break each other's files. The main checkout only counts when no
    worktree is named: workers start their jobs from there."""
    named = ABSOLUTE.findall(BORROWED.sub(" ", full_text(command)))
    found = {folder for folder in map(checkout, [os.getcwd(), *named]) if folder}
    worktrees = {folder for folder in found if (folder / ".git").is_file()}
    return {os.path.normcase(folder) for folder in worktrees or found}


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


def draw_ticket(lane, who, mark, when=None, where=""):
    """Puts a job at the end of a row. trial.py uses it too: its picture runs share one worktree and wait for it in the row "trial"."""
    (HOME / "tickets").mkdir(parents=True, exist_ok=True)
    ticket = HOME / "tickets" / f"{lane}_{int((when or time.time()) * 1000)}_{os.getpid()}_{mark}"
    ticket.write_text(who + where, encoding="utf-8")
    return ticket


def ahead(ticket):
    return [other for other in waiting(ticket.name.split("_")[0]) if other.name < ticket.name]


def came(ticket):
    """When a ticket was drawn; the names of two lanes cannot be compared."""
    return int(ticket.name.split("_")[1])


def held(name):
    """Whether somebody holds this lock right now."""
    with open(HOME / f"{name}.lock", "a+") as file:
        if not try_lock(file):
            return True
        unlock(file)
        return False


def second_line(file):
    """The checkouts a ticket or a running job names; empty when it names none (or has just ended)."""
    try:
        lines = file.read_text(encoding="utf-8").splitlines()
    except OSError:
        return set()
    return set(lines[1].split("|")) if len(lines) > 1 else set()


def tests_at_once():
    """1, 2 or 3. The switch is a file; an older copy of this script only looks whether it is there and then knows two places."""
    try:
        text = (HOME / "two_tests").read_text(encoding="utf-8").strip()
    except OSError:
        return 1
    return int(text) if text in ("2", "3") else 2


def two_builds():
    return (HOME / "two_builds").exists()


def free_memory_gb():
    class Status(ctypes.Structure):
        _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [(name, ctypes.c_ulonglong) for name in (
            "total", "free", "total_page", "free_page", "total_virtual", "free_virtual", "free_extended")]

    status = Status(length=ctypes.sizeof(Status))
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status))
    return status.free / 2**30


def take_place(lane, ticket, plain_test, files):
    """The place a job may start in now, or None. A plain test may take a further place of the heavy lane as soon as no job of this
    kind of ticket is ahead of it (the tickets of an older copy of this script carry no mark: they only know the first place)."""
    before = ahead(ticket)
    if lane == "pictures" and any(other.name.endswith("_unity") and came(other) < came(ticket) for other in waiting("heavy")):
        return None  # a player build or Unity tests have waited for Unity for longer: one picture run after the other held them up for good
    if lane == "heavy" and held("unity"):  # who needs Unity waits for it without keeping the tests from running
        if ticket.name.endswith("_unity"):
            return None
        before = [other for other in before if not other.name.endswith("_unity")]
    if not before and try_lock(files[lane]):
        return lane
    may_share = plain_test and not held(ALONE) and not any(other.name.endswith(("_test", "_alone", "_unity")) for other in before)
    if may_share and tests_at_once() > 1 and free_memory_gb() >= MORE_TESTS_NEED_GB:
        return next((place for place in (SECOND, THIRD)[:tests_at_once() - 1] if try_lock(files[place])), None)
    return None


def heavy_lane_belongs_to_one():
    """Unity, a player build or the game runs: such a job holds every place of the heavy lane (an older copy of this script: the first
    two). While it only waits for the last tests to end it writes no line, and builds may go on: that wait can take 15 minutes."""
    return (held(ALONE) or (held(SECOND) and holder(SECOND) == "free")) and holder("heavy") != "free"


def take_build_place(ticket, plain_build, folders, files):
    """The same for the light lane. Never two jobs in one checkout; a job that waits for its own checkout holds nobody up. A job of an
    older copy of this script does not say where it works: nothing starts beside it."""
    before, busy = ahead(ticket), set()
    for place in ("light", SECOND_BUILD):
        if held(place):
            works_in = second_line(HOME / f"{place}.txt")
            if not works_in:
                return None
            busy |= works_in
    if folders & busy or any(folders & second_line(other) for other in before):
        return None
    before = [other for other in before if not second_line(other) & busy]
    if not before and try_lock(files["light"]):
        return "light"
    may_share = plain_build and folders and two_builds() and not any(other.name.endswith("_build") for other in before)
    if may_share and not heavy_lane_belongs_to_one() and free_memory_gb() >= SECOND_BUILD_NEEDS_GB and try_lock(files[SECOND_BUILD]):
        return SECOND_BUILD
    return None


def running_programs():
    """The names of all running programs, asked from Windows directly: on a busy machine the program tasklist took two minutes."""
    class Entry(ctypes.Structure):
        _fields_ = [("size", ctypes.c_ulong), ("usage", ctypes.c_ulong), ("pid", ctypes.c_ulong), ("heap", ctypes.c_size_t), ("module", ctypes.c_ulong),
                    ("threads", ctypes.c_ulong), ("parent", ctypes.c_ulong), ("priority", ctypes.c_long), ("flags", ctypes.c_ulong), ("name", ctypes.c_wchar * 260)]

    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.CreateToolhelp32Snapshot.restype = ctypes.c_void_p
    for function in (kernel.Process32FirstW, kernel.Process32NextW):
        function.argtypes = [ctypes.c_void_p, ctypes.POINTER(Entry)]
    kernel.CloseHandle.argtypes = [ctypes.c_void_p]
    snapshot = kernel.CreateToolhelp32Snapshot(2, 0)  # TH32CS_SNAPPROCESS
    if snapshot in (None, ctypes.c_void_p(-1).value):
        raise ctypes.WinError(ctypes.get_last_error())
    entry, names = Entry(size=ctypes.sizeof(Entry)), set()
    try:
        more = kernel.Process32FirstW(snapshot, ctypes.byref(entry))
        while more:
            names.add(entry.name.lower())
            more = kernel.Process32NextW(snapshot, ctypes.byref(entry))
    finally:
        kernel.CloseHandle(snapshot)
    return names


def open_windows():
    """Unity or the game, whoever started it."""
    running = running_programs()
    return [name for name in WINDOWS if name in running]


def unity_belongs_to_the_queue():
    return held("unity")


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
    lines = file.read_text(encoding="utf-8").splitlines() if file.exists() else []
    return lines[0] if lines else "free"


def runs_now(place):
    """A job that was killed leaves its line behind; the lock tells whether somebody is really there."""
    return holder(place) if held(place) else "free"


def show():
    for lane in LANES:
        print(f"{lane:9} {runs_now(lane)}")
        for number, (place, name) in enumerate(((SECOND, "second"), (THIRD, "third")), start=2):
            if lane == "heavy" and (tests_at_once() >= number or runs_now(place) != "free"):
                print(f"{'':9} {runs_now(place)}  ({name} test run)")
        if lane == "light" and (two_builds() or runs_now(SECOND_BUILD) != "free"):
            print(f"{'':9} {runs_now(SECOND_BUILD)}  (second build)")
        for ticket in waiting(lane) + (waiting("trial") if lane == "pictures" else []):
            print(f"{'':9}   waits since {time.strftime('%H:%M', time.localtime(came(ticket) / 1000))}: {ticket.read_text(encoding='utf-8').splitlines()[0]}")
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
    folders = folders_of(command) if lane == "light" else set()
    mark = "unity" if lane == "heavy" and starts_unity else "test" if plain_test else "build" if lane == "light" and is_plain_build(command) else "alone"
    where = "\n" + "|".join(sorted(folders)) if folders else ""
    ticket = draw_ticket(lane, who, mark, start, where)
    names = [lane, *PLACES.get(lane, ())]
    with contextlib.ExitStack() as opened:
        files = {name: opened.enter_context(open(HOME / f"{name}.lock", "a+")) for name in names}
        held_here = []

        def take():
            return take_build_place(ticket, mark == "build", folders, files) if lane == "light" else take_place(lane, ticket, plain_test, files)

        try:
            while not (place := take()):
                remind(f"{who} waits for: {holder(lane)}")
                time.sleep(1.5)
            held_here.append(place)
            with one_unity(who, starts_unity, remind):
                for other in (ALONE, SECOND, THIRD) if lane == "heavy" and not plain_test else ():  # Unity, a build or the game: nothing beside it
                    while not try_lock(files[other]):
                        remind(f"{who} waits for: {holder(other)}")
                        time.sleep(1.5)
                    held_here.append(other)
                    (HOME / f"{other}.txt").write_text("free", encoding="utf-8")  # not the line of a killed job: heavy_lane_belongs_to_one reads it
                if lane in ("heavy", "pictures"):
                    wait_for_people(who, starts_unity, remind)
                (HOME / f"{place}.txt").write_text(f"{who} since {time.strftime('%H:%M:%S')}: {' '.join(command)[:140]}".replace("\n", " ") + where, encoding="utf-8")
                ticket.unlink(missing_ok=True)  # only now: whoever looks finds the job either in the row or at its place
                say(f"{who} runs (waited {int(time.time() - start)} s)")
                return subprocess.run(command, check=False).returncode
        finally:
            ticket.unlink(missing_ok=True)
            for name in held_here:
                (HOME / f"{name}.txt").write_text("free", encoding="utf-8")
                unlock(files[name])

def main(arguments):
    HOME.mkdir(parents=True, exist_ok=True)
    if arguments == ["who"]:
        return show()
    if len(arguments) == 2 and arguments[1] in {"tests": ("1", "2", "3"), "builds": ("1", "2")}.get(arguments[0], ()):
        switch = HOME / f"two_{arguments[0]}"
        if arguments[1] == "1":
            switch.unlink(missing_ok=True)
        else:
            switch.write_text(arguments[1], encoding="utf-8")
        print(f"plain {'test runs' if arguments[0] == 'tests' else 'builds'} at once: {arguments[1]}")
        return 0
    if len(arguments) < 4 or arguments[0] not in LANES or arguments[2] != "--":
        print(__doc__)
        return 2
    return run(arguments[0], arguments[1], arguments[3:])


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
