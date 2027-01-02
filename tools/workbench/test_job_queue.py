"""Tests of job_queue.py: uv run --no-project python tools/workbench/test_job_queue.py  (about 20 seconds, starts only small Python jobs).

The jobs run in the lanes "light" and "calc", so the test does not wait for an open Unity or game window, and in a queue folder of its own,
so it never touches the real queue.
"""
import os
import pathlib
import subprocess
import sys
import tempfile
import time
import unittest
import unittest.mock

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import job_queue

JOB = "import sys,time; f=open(sys.argv[1],'a'); f.write(sys.argv[2]+' in\\n'); f.flush(); time.sleep(float(sys.argv[3])); f.write(sys.argv[2]+' out\\n')"


class Lanes(unittest.TestCase):
    def test_a_job_goes_to_the_lane_it_belongs_to(self):
        self.assertEqual("pictures", job_queue.lane_of("heavy", ["pwsh", "-File", "tools/workbench/preview/preview.ps1", "-What", "ships"]))
        self.assertEqual("calc", job_queue.lane_of("heavy", ["dotnet", "run", "--project", "src/Tools", "--", "filmset", "check"]))
        self.assertEqual("heavy", job_queue.lane_of("heavy", ["dotnet", "test", "--filter", "filmset"]))
        self.assertEqual("light", job_queue.lane_of("light", ["dotnet", "test"]))

    def test_only_a_plain_test_run_may_share_the_heavy_lane(self):
        self.assertTrue(job_queue.is_plain_test(["dotnet", "test", "tests/x", "--no-build", "--filter", "FullyQualifiedName~A|FullyQualifiedName~B"]))
        self.assertFalse(job_queue.is_plain_test(["dotnet", "test", "tests/x", "--no-build"]), "a whole suite runs alone")
        self.assertFalse(job_queue.is_plain_test(["Unity.exe", "-batchmode", "-runTests"]))
        self.assertFalse(job_queue.is_plain_test(["artifacts/BlocksBeyondTheStars.exe", "-perfProbe"]))
        with tempfile.TemporaryDirectory() as folder:
            script = pathlib.Path(folder) / "run.ps1"
            script.write_text("dotnet test tests/x --no-build --filter A\n", encoding="utf-8")
            self.assertTrue(job_queue.is_plain_test(["pwsh", "-File", str(script)]))
            script.write_text("dotnet test tests/x --no-build --filter A\ndotnet test tests/y --no-build\n", encoding="utf-8")
            self.assertFalse(job_queue.is_plain_test(["pwsh", "-File", str(script)]))
            script.write_text("dotnet test tests/x --no-build --filter A\n./scripts/build-client.ps1\n", encoding="utf-8")
            self.assertFalse(job_queue.is_plain_test(["pwsh", "-File", str(script)]))

    def test_a_script_counts_by_what_it_starts(self):
        with tempfile.TemporaryDirectory() as folder:
            script = pathlib.Path(folder) / "bake.sh"
            script.write_text("dotnet build src/Tools\ndotnet run --no-build -- filmset bake\n", encoding="utf-8")
            self.assertEqual("heavy", job_queue.lane_of("heavy", ["bash", str(script)]))
            script.write_text("dotnet run --no-build -- filmset bake\n", encoding="utf-8")
            self.assertEqual("calc", job_queue.lane_of("heavy", ["bash", str(script)]))


class PictureRuns(unittest.TestCase):
    """trial.py: one worktree for all picture runs. On 2026-12-29 a run waited two and a half hours because later ones got in first."""

    def test_they_go_in_the_order_they_came_and_who_shows_them(self):
        folder = self.enterContext(tempfile.TemporaryDirectory())
        self.enterContext(unittest.mock.patch.object(job_queue, "HOME", pathlib.Path(folder)))
        first = job_queue.draw_ticket("trial", "ruins", "trial", when=1000)
        second = job_queue.draw_ticket("trial", "cities", "trial", when=2000)
        self.assertEqual(([], [first]), (job_queue.ahead(first), job_queue.ahead(second)))
        with unittest.mock.patch("builtins.print") as shown:
            job_queue.show()
        lines = [str(call.args[0]) for call in shown.call_args_list]
        self.assertEqual(["ruins", "cities"], [line.rsplit(": ", 1)[1] for line in lines if "waits since" in line])
        first.unlink()
        self.assertEqual([], job_queue.ahead(second))


class Programs(unittest.TestCase):
    def test_windows_names_the_running_programs_at_once(self):
        start = time.time()
        running = job_queue.running_programs()
        self.assertIn(pathlib.Path(sys.executable).name.lower(), running)
        self.assertGreater(len(running), 10)
        self.assertLess(time.time() - start, 2)


class SecondTestRun(unittest.TestCase):
    """Who may start in the heavy lane while others hold it; nothing is started here."""

    def setUp(self):
        folder = self.enterContext(tempfile.TemporaryDirectory())
        self.enterContext(unittest.mock.patch.object(job_queue, "HOME", pathlib.Path(folder)))
        self.enterContext(unittest.mock.patch.object(job_queue, "free_memory_gb", lambda: 32))
        (job_queue.HOME / "tickets").mkdir()
        self.count = 0

    def comes(self, mark):
        """A job takes a ticket; returns what asks for its place."""
        self.count += 1
        ticket = job_queue.HOME / "tickets" / f"heavy_{self.count}_{os.getpid()}{mark}"
        ticket.touch()
        files = {name: self.enterContext(open(job_queue.HOME / f"{name}.lock", "a+")) for name in ("heavy", job_queue.SECOND, job_queue.THIRD)}

        def ask():
            place = job_queue.take_place("heavy", ticket, mark == "_test", files)
            if place:
                ticket.unlink()
            return place
        return ask

    def test_one_test_run_at_a_time_is_the_rule(self):
        first, second = self.comes("_test"), self.comes("_test")
        self.assertEqual(["heavy", None], [first(), second()])

    def test_as_many_as_somebody_has_allowed_and_not_one_more(self):
        for allowed, places in (("2", ["heavy", job_queue.SECOND, None]), ("3", [job_queue.THIRD, None])):
            job_queue.main(["tests", allowed])
            self.assertEqual(places, [ask() for ask in [self.comes("_test") for _ in places]])
            for ticket in (job_queue.HOME / "tickets").iterdir():
                ticket.unlink()  # the one that found no place goes home
        job_queue.main(["tests", "1"])
        self.assertEqual(1, job_queue.tests_at_once())

    def test_no_second_one_without_enough_memory(self):
        job_queue.main(["tests", "2"])
        self.enterContext(unittest.mock.patch.object(job_queue, "free_memory_gb", lambda: job_queue.MORE_TESTS_NEED_GB - 1))
        first, second = self.comes("_test"), self.comes("_test")
        self.assertEqual(["heavy", None], [first(), second()])

    def test_unity_never_takes_the_second_place_and_nobody_overtakes_it(self):
        job_queue.main(["tests", "2"])
        first, unity, late = self.comes("_test"), self.comes("_alone"), self.comes("_test")
        self.assertEqual(["heavy", None, None], [first(), unity(), late()])

    def test_a_ticket_of_an_older_copy_holds_only_the_first_place(self):
        job_queue.main(["tests", "2"])
        old, new = self.comes(""), self.comes("_test")
        self.assertEqual(job_queue.SECOND, new())
        self.assertEqual("heavy", old())

    def test_who_waits_for_unity_does_not_keep_the_tests_from_running(self):
        with open(job_queue.HOME / "unity.lock", "a+") as pictures:
            self.assertTrue(job_queue.try_lock(pictures))
            unity, late = self.comes("_unity"), self.comes("_test")
            self.assertEqual([None, "heavy"], [unity(), late()])
            job_queue.unlock(pictures)
        job_queue.main(["tests", "2"])
        later = self.comes("_test")
        self.assertEqual([None, None], [unity(), later()])  # its turn comes when the running test ends; nobody overtakes it any more


class SecondBuild(unittest.TestCase):
    """Who may compile while another job compiles; nothing is started here."""

    def setUp(self):
        folder = self.enterContext(tempfile.TemporaryDirectory())
        self.enterContext(unittest.mock.patch.object(job_queue, "HOME", pathlib.Path(folder)))
        self.enterContext(unittest.mock.patch.object(job_queue, "free_memory_gb", lambda: 32))
        (job_queue.HOME / "tickets").mkdir()
        job_queue.main(["builds", "2"])
        self.count = 0

    def comes(self, folder, mark="_build"):
        self.count += 1
        ticket = job_queue.HOME / "tickets" / f"light_{self.count}_{os.getpid()}{mark}"
        ticket.write_text(f"job{self.count}" + (f"\n{folder}" if folder else ""), encoding="utf-8")
        files = {name: self.enterContext(open(job_queue.HOME / f"{name}.lock", "a+")) for name in ("light", job_queue.SECOND_BUILD)}

        def ask():
            place = job_queue.take_build_place(ticket, mark == "_build", {folder} if folder else set(), files)
            if place:
                (job_queue.HOME / f"{place}.txt").write_text(ticket.read_text(encoding="utf-8"), encoding="utf-8")
                ticket.unlink()
            return place
        return ask

    def test_two_when_allowed_and_never_three(self):
        builds = [self.comes(folder) for folder in "abc"]
        self.assertEqual(["light", job_queue.SECOND_BUILD, None], [ask() for ask in builds])

    def test_one_is_the_rule(self):
        job_queue.main(["builds", "1"])
        first, second = self.comes("a"), self.comes("b")
        self.assertEqual(["light", None], [first(), second()])

    def test_never_two_in_one_checkout_and_the_waiting_one_holds_nobody_up(self):
        first, same, other = self.comes("a"), self.comes("a"), self.comes("b")
        self.assertEqual(["light", None, job_queue.SECOND_BUILD], [first(), same(), other()])

    def test_two_of_one_checkout_start_in_the_order_they_came(self):
        first, same = self.comes("a"), self.comes("a")
        self.assertIsNone(same())
        self.assertEqual("light", first())

    def test_only_builds_take_the_second_place(self):
        first, style, build = self.comes("a"), self.comes("b", "_alone"), self.comes("c")
        self.assertEqual(["light", None, job_queue.SECOND_BUILD], [first(), style(), build()])

    def test_nothing_starts_beside_a_job_that_does_not_say_where_it_works(self):
        old, new = self.comes("", ""), self.comes("a")
        self.assertEqual(["light", None], [old(), new()])

    def test_not_beside_unity_or_the_game_and_not_without_memory(self):
        first, second = self.comes("a"), self.comes("b")
        self.assertEqual("light", first())
        with open(job_queue.HOME / f"{job_queue.SECOND}.lock", "a+") as player:
            self.assertTrue(job_queue.try_lock(player))
            (job_queue.HOME / "heavy.txt").write_text("player since 12:00:00: build-client.ps1", encoding="utf-8")
            self.assertIsNone(second())
            job_queue.unlock(player)
        with unittest.mock.patch.object(job_queue, "free_memory_gb", lambda: job_queue.SECOND_BUILD_NEEDS_GB - 1):
            self.assertIsNone(second())
        self.assertEqual(job_queue.SECOND_BUILD, second())

    def test_beside_unity_that_still_waits_for_the_last_tests(self):
        first, second = self.comes("a"), self.comes("b")
        self.assertEqual("light", first())
        with open(job_queue.HOME / f"{job_queue.ALONE}.lock", "a+") as waits:
            self.assertTrue(job_queue.try_lock(waits))
            (job_queue.HOME / "heavy.txt").write_text("free", encoding="utf-8")
            self.assertEqual(job_queue.SECOND_BUILD, second())

    def test_a_build_is_told_from_other_light_jobs(self):
        self.assertTrue(job_queue.is_plain_build(["dotnet", "build", "tests/x"]))
        self.assertTrue(job_queue.is_plain_build(["uv", "run", "python", "tools/workbench/client_compile_check.py", "--reference", "C:/x"]))
        self.assertFalse(job_queue.is_plain_build(["dotnet", "format", "x.slnf"]))
        self.assertFalse(job_queue.is_plain_build(["pwsh", "-Command", "dotnet build x; dotnet test x"]))

    def test_the_checkout_comes_from_the_folder_and_the_paths_but_not_from_a_borrowed_one(self):
        root = pathlib.Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()
        for name in ("main", "one", "two"):
            (root / name / "tests").mkdir(parents=True)
        (root / "main" / ".git").mkdir()
        (root / "one" / ".git").touch()
        (root / "two" / ".git").touch()

        def works_in(start, *command):
            with unittest.mock.patch.object(job_queue.os, "getcwd", lambda: str(root / start)):
                return {pathlib.Path(folder).name for folder in job_queue.folders_of(list(command))}
        self.assertEqual({"one"}, works_in("one/tests", "dotnet", "build", "tests/x"))
        self.assertEqual({"two"}, works_in("main", "dotnet", "build", f"{root / 'two'}/tests/x"))
        self.assertEqual({"one"}, works_in("one", "python", "check.py", "--reference", str(root / "two")))
        self.assertEqual({"one", "two"}, works_in("one", "pwsh", "-Command", f"cd '{root / 'two'}'; dotnet build x"))
        self.assertEqual({"main"}, works_in("main", "dotnet", "build", "x"))


class Order(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.log = pathlib.Path(self.folder.name) / "log.txt"
        self.environment = {**os.environ, "BBTS_QUEUE_DIR": str(pathlib.Path(self.folder.name) / "queue")}

    def tearDown(self):
        self.folder.cleanup()

    def start(self, lane, name, seconds):
        return subprocess.Popen([sys.executable, str(HERE / "job_queue.py"), lane, name, "--", sys.executable, "-c", JOB, str(self.log), name, str(seconds)],
                                env=self.environment, stdout=subprocess.DEVNULL)

    def lines(self):
        return self.log.read_text().split("\n")[:-1] if self.log.exists() else []

    def wait_for(self, line):
        end = time.time() + 20
        while line not in self.lines():
            self.assertLess(time.time(), end, f"'{line}' never came: {self.lines()}")
            time.sleep(0.05)

    def test_one_lane_runs_one_job_at_a_time_in_the_order_they_came(self):
        first = self.start("light", "a", 2.5)
        self.wait_for("a in")
        second = self.start("light", "b", 0.1)
        time.sleep(0.8)
        third = self.start("light", "c", 0.1)
        for job in (first, second, third):
            self.assertEqual(0, job.wait(30))
        self.assertEqual(["a in", "a out", "b in", "b out", "c in", "c out"], self.lines())

    def test_two_lanes_run_beside_each_other(self):
        slow = self.start("light", "slow", 4)
        self.wait_for("slow in")
        self.assertEqual(0, self.start("calc", "quick", 0.1).wait(20))
        self.assertNotIn("slow out", self.lines())
        self.assertEqual(0, slow.wait(20))

    def test_a_killed_job_frees_the_lane(self):
        lost = self.start("light", "lost", 3)
        self.wait_for("lost in")
        lost.kill()
        lost.wait()
        self.assertEqual(0, self.start("light", "next", 0.1).wait(20))
        self.assertIn("next out", self.lines())
        time.sleep(3)  # the killed job's own child ends by itself; the folder can be deleted after that

    def test_the_line_of_a_killed_job_is_not_shown_as_running(self):
        lost = self.start("light", "lost", 2)
        self.wait_for("lost in")
        shown = [sys.executable, str(HERE / "job_queue.py"), "who"]
        self.assertIn("lost since", subprocess.run(shown, env=self.environment, capture_output=True, text=True, check=True).stdout)
        lost.kill()
        lost.wait()
        self.assertNotIn("lost since", subprocess.run(shown, env=self.environment, capture_output=True, text=True, check=True).stdout)
        time.sleep(2)


if __name__ == "__main__":
    unittest.main()
