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
        self.assertTrue(job_queue.is_plain_test(["dotnet", "test", "tests/x", "--no-build"]))
        self.assertFalse(job_queue.is_plain_test(["Unity.exe", "-batchmode", "-runTests"]))
        self.assertFalse(job_queue.is_plain_test(["artifacts/BlocksBeyondTheStars.exe", "-perfProbe"]))
        with tempfile.TemporaryDirectory() as folder:
            script = pathlib.Path(folder) / "run.ps1"
            script.write_text("dotnet test tests/x --no-build\n", encoding="utf-8")
            self.assertTrue(job_queue.is_plain_test(["pwsh", "-File", str(script)]))
            script.write_text("dotnet test tests/x --no-build\n./scripts/build-client.ps1\n", encoding="utf-8")
            self.assertFalse(job_queue.is_plain_test(["pwsh", "-File", str(script)]))

    def test_a_script_counts_by_what_it_starts(self):
        with tempfile.TemporaryDirectory() as folder:
            script = pathlib.Path(folder) / "bake.sh"
            script.write_text("dotnet build src/Tools\ndotnet run --no-build -- filmset bake\n", encoding="utf-8")
            self.assertEqual("heavy", job_queue.lane_of("heavy", ["bash", str(script)]))
            script.write_text("dotnet run --no-build -- filmset bake\n", encoding="utf-8")
            self.assertEqual("calc", job_queue.lane_of("heavy", ["bash", str(script)]))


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
        files = {name: self.enterContext(open(job_queue.HOME / f"{name}.lock", "a+")) for name in ("heavy", job_queue.SECOND)}

        def ask():
            place = job_queue.take_place("heavy", ticket, mark == "_test", files)
            if place:
                ticket.unlink()
            return place
        return ask

    def test_one_test_run_at_a_time_is_the_rule(self):
        first, second = self.comes("_test"), self.comes("_test")
        self.assertEqual(["heavy", None], [first(), second()])

    def test_two_when_somebody_has_allowed_it_and_never_three(self):
        job_queue.main(["tests", "2"])
        runs = [self.comes("_test") for _ in range(3)]
        self.assertEqual(["heavy", job_queue.SECOND, None], [ask() for ask in runs])
        job_queue.main(["tests", "1"])
        self.assertFalse(job_queue.two_tests())

    def test_no_second_one_without_enough_memory(self):
        job_queue.main(["tests", "2"])
        job_queue.free_memory_gb = lambda: job_queue.SECOND_NEEDS_GB - 1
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


if __name__ == "__main__":
    unittest.main()
