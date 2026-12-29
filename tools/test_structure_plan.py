"""Tests of the plain-plan checks (#4820): uv run --no-project python tools/test_structure_plan.py  (a second, no .NET, no network).

What the game's own check says is played here (`structure_plan.run_check` replaced); that it finds the look is tested in C#
(`WornLookTests`).
"""
import contextlib
import io
import json
import pathlib
import sys
import tempfile
import unittest
from unittest import mock

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import merge_structure
import pull_submissions
import structure_plan


def block(x, y, z, key="stone", **more):
    return dict({"x": x, "y": y, "z": z, "kind": "block", "id": key}, **more)


def hut(**changed):
    """A 3 x 2 x 1 wall; `changed` names other blocks by place, e.g. x1y1="glass" (None = nothing there)."""
    cells = [block(x, y, 0, changed.get(f"x{x}y{y}", "stone")) for y in range(2) for x in range(3)]
    return [c for c in cells if c["id"]]


LIST = {"masks": [[0, 0, 0, 0, 0, 0]], "cells": [{"x": 1, "y": 1, "z": 0, "expect": "stone", "form": 5}, {"x": 2, "y": 1, "z": 0, "form": 3}]}


class Cells(unittest.TestCase):
    def test_a_compact_template_is_opened(self):
        t = {"palette": [{"kind": "block", "id": "stone", "tint": 7}, {"kind": "cavity", "id": ""}], "rows": ["1,2:0.2.0 4.1.1"],
             "cells": [{"x": 0, "y": 0, "z": 0, "kind": "marker", "id": "bed"}]}
        got = sorted((c["x"], c["y"], c["z"], c["kind"], c["id"]) for c in structure_plan.cells_of(t))
        self.assertEqual([(0, 0, 0, "marker", "bed"), (0, 1, 2, "block", "stone"), (1, 1, 2, "block", "stone"), (4, 1, 2, "cavity", "")], got)

    def test_the_last_block_of_a_place_counts_and_a_door_is_a_marker(self):
        got = structure_plan.cells_of({"cells": [block(0, 0, 0), block(0, 0, 0, "glass"), block(1, 0, 0, "door_slide")]})
        self.assertEqual([("block", "glass"), ("marker", "door_slide")], [(c["kind"], c["id"]) for c in got])


class HandList(unittest.TestCase):
    def check(self, new, old=None, trim=LIST):
        return structure_plan.misfits(trim, {"cells": old or hut()}, dict({"width": 3, "height": 2, "length": 1}, cells=new))

    def test_it_fits_while_its_cells_hold_their_blocks(self):
        self.assertEqual(([], [], []), self.check(hut()))
        self.assertEqual(([], [], []), self.check(hut(x1y0="glass")))  # changed elsewhere

    def test_another_block_does_not_fit(self):
        cells, boxes, _ = self.check(hut(x1y1="glass", x2y1=None))
        self.assertEqual(([((1, 1), "glass"), ((2, 1), "air")], []), ([((c["x"], c["y"]), now) for c, now in cells], boxes))

    def test_a_token_that_was_there_before_fits(self):
        self.assertEqual([], self.check(hut(x1y1="@wall"), hut(x1y1="@wall"))[0])

    def test_a_free_cell_must_be_free(self):
        trim = {"cells": [{"x": 0, "y": 1, "z": 0, "expect": "air", "form": 5, "block": "stone"}]}
        self.assertEqual([], self.check(hut(x0y1=None), hut(x0y1=None), trim)[0])
        self.assertEqual(1, len(self.check(hut(), hut(x0y1=None), trim)[0]))

    def test_a_smaller_building_leaves_cells_and_boxes_outside(self):
        new = {"width": 1, "height": 1, "length": 1, "cells": [block(0, 0, 0)]}
        cells, boxes, _ = structure_plan.misfits(dict(LIST, masks=[[0, 0, 0, 2, 0, 0]]), {"cells": hut()}, new)
        self.assertEqual((["outside the building"] * 2, 1), ([now for _, now in cells], len(boxes)))

    def test_what_changed_under_the_list_is_noted(self):
        new = hut(x0y0="glass")
        next(c for c in new if (c["x"], c["y"]) == (1, 1))["shape"] = 9
        self.assertEqual(2, len(self.check(new)[2]))

    def test_the_file_format_of_the_shipped_lists(self):
        with tempfile.TemporaryDirectory() as folder:
            for name in ("lively_village_depot_1", "earth_brandenburg_gate", "blocks_king"):
                source = structure_plan.trim_path(structure_plan.REPO / "data", name)
                out = pathlib.Path(folder) / "list.json"
                structure_plan.dump_trim(out, json.loads(source.read_text(encoding="utf-8")))
                self.assertEqual(source.read_bytes(), out.read_bytes(), name)


class Folder(unittest.TestCase):
    """A data folder and a bundle of its own; nothing in the repository is written."""

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = pathlib.Path(folder.name)
        self.data, self.bundle = self.root / "data", self.root / "bundle"
        (self.data / "structure_trims").mkdir(parents=True)
        (self.data / "landmarks").mkdir()
        self.bundle.mkdir()
        self.write(self.data / "settlement_templates.json", [{"key": "hut", "legacyPool": True, "cells": hut()}])
        self.write(self.data / "structure_trims" / "hut.json", LIST)
        before = {name: getattr(merge_structure, name) for name in ("DATA", "POOL_FOR", "LANDMARK_DIR", "GIANT_SHIP_DIR", "CIVILIZATION_DIR", "KIT_PATH")}
        self.addCleanup(lambda: [setattr(merge_structure, name, value) for name, value in before.items()])

    @staticmethod
    def write(path, value):
        path.write_text(json.dumps(value), encoding="utf-8")

    @staticmethod
    def read(path):
        return json.loads(path.read_text(encoding="utf-8"))

    def export(self, cells, key="hut", based_on=""):
        self.write(self.bundle / "structure.json", {"key": key, "kind": "settlement", "basedOn": based_on})
        self.write(self.bundle / "layout.json", {"width": 3, "height": 2, "length": 1, "cells": cells})

    def merge(self, *more):
        """Runs the tool; what it printed and what it refused with ("" = merged)."""
        said, refused = io.StringIO(), ""
        with mock.patch.object(sys, "argv", ["merge_structure.py", str(self.bundle), "--data", str(self.data), *more]), contextlib.redirect_stdout(said):
            try:
                merge_structure.main()
            except SystemExit as stop:
                refused = str(stop.code)
        return said.getvalue(), refused

    def blocks(self, key="hut"):
        pool = self.read(self.data / "settlement_templates.json")
        return [c["id"] for t in pool if t["key"] == key for c in t["cells"]]

    @property
    def trim(self):
        return self.data / "structure_trims" / "hut.json"


class MergeAndList(Folder):
    def test_a_list_that_fits_stays(self):
        self.export(hut(x1y0="glass"))
        said, refused = self.merge()
        self.assertEqual("", refused)
        self.assertIn("kept the hand list", said)
        self.assertIn("glass", self.blocks())
        self.assertEqual(LIST, self.read(self.trim))

    def test_a_list_that_does_not_fit_stops_the_merge(self):
        self.export(hut(x1y1="glass"))
        said, refused = self.merge()
        self.assertIn("nothing was merged", refused)
        self.assertIn("1,1,0: expects stone, there is glass", said)
        self.assertNotIn("glass", self.blocks())
        self.assertEqual(LIST, self.read(self.trim))

    def test_keep_and_clean_say_what_happens_to_it(self):
        self.export(hut(x1y1="glass"))
        self.assertEqual("", self.merge("--list", "keep")[1])
        self.assertEqual(LIST, self.read(self.trim))
        self.write(self.data / "settlement_templates.json", [{"key": "hut", "cells": hut()}])
        self.assertEqual("", self.merge("--list", "clean")[1])
        self.assertEqual({"masks": LIST["masks"], "cells": LIST["cells"][1:]}, self.read(self.trim))
        self.assertIn("glass", self.blocks())

    def test_a_copy_under_a_new_key_is_told_of_the_list(self):
        self.export(hut(), key="hut_2", based_on="hut")
        said, refused = self.merge()
        self.assertEqual("", refused)
        self.assertIn("'hut_2' starts without one", said)

    def test_a_landmark_has_its_list_checked_too(self):
        wall = {"key": "hut", "landmark": True, "width": 3, "height": 2, "length": 1, "palette": [{"kind": "block", "id": "stone"}],
                "rows": ["0,0:0.3.0", "1,0:0.3.0"], "cells": []}
        self.write(self.data / "landmarks" / "hut.json", wall)
        self.write(self.bundle / "landmark.json", dict(wall, rows=["0,0:0.3.0", "1,0:0.2.0"]))
        said, refused = self.merge()
        self.assertIn("2,1,0: expects the old block, there is air", said)
        self.assertIn("nothing was merged", refused)
        self.assertEqual(wall, self.read(self.data / "landmarks" / "hut.json"))

    def test_a_generator_entry_has_no_cells_for_a_list(self):
        self.write(self.bundle / "entry.json", {"key": "hut", "kind": "settlement", "source": "monument"})
        self.assertIn("nothing was merged", self.merge()[1])
        self.assertEqual("", self.merge("--list", "clean")[1])
        self.assertFalse(self.trim.exists())

    def test_a_compact_entry_loses_its_old_rows(self):
        self.trim.unlink()
        self.write(self.data / "settlement_templates.json", [{"key": "hut", "palette": [{"kind": "block", "id": "dirt"}], "rows": ["0,0:0.3.0"], "cells": []}])
        self.export(hut())
        self.assertEqual("", self.merge()[1])
        entry = self.read(self.data / "settlement_templates.json")[0]
        self.assertFalse({"rows", "palette"} & set(entry))


WORN = {"state": "worn", "template": "hut", "lookCells": 4, "found": 4, "ownChanges": 1, "identicalTo": ""}


class TheLook(Folder):
    def checked(self, answer):
        """The game's check answers `answer` and writes the plain hut."""
        def run_check(bundle, data, based_on, out):
            self.asked = based_on
            if isinstance(answer, Exception):
                raise answer
            if answer["state"] == "worn" and out:
                self.write(out, {"width": 3, "height": 2, "length": 1, "cells": hut(x1y0="glass")})
            return dict(answer)
        return mock.patch.object(structure_plan, "run_check", run_check)

    def test_without_a_shaped_block_nothing_is_asked(self):
        with mock.patch.object(structure_plan, "run_check", side_effect=AssertionError):
            self.assertEqual({"state": "none"}, structure_plan.look_in(self.bundle, {"cells": hut()}))

    def test_a_finished_building_is_merged_plain(self):
        self.export([dict(c, shape=20) for c in hut(x1y0="glass")], based_on="hut")
        with self.checked(WORN):
            said, refused = self.merge()
        self.assertEqual(("", "hut"), (refused, self.asked))
        self.assertIn("1 change(s) of the author's own kept", said)
        cells = self.read(self.data / "settlement_templates.json")[0]["cells"]
        self.assertEqual(hut(x1y0="glass"), cells)

    def test_a_shipped_building_with_its_look_an_unclear_one_and_an_unchecked_one_stop(self):
        self.export([dict(c, shape=20) for c in hut()])
        before = self.read(self.data / "settlement_templates.json")
        for answer, words in ((dict(WORN, identicalTo="hut"), "nothing to merge"), (dict(WORN, state="unclear", found=1), "holds a part of the look"),
                              (FileNotFoundError("no dotnet"), "could not be checked")):
            with self.checked(answer):
                self.assertIn(words, self.merge()[1])
        self.assertEqual(before, self.read(self.data / "settlement_templates.json"))
        self.assertEqual("", self.merge("--as-is")[1])
        self.assertEqual([20] * 6, [c["shape"] for c in self.read(self.data / "settlement_templates.json")[0]["cells"]])

    def fetch(self, cells):
        files = {"structure.json": {"key": "my_hut", "kind": "settlement"}, "layout.json": {"width": 3, "height": 2, "length": 1, "cells": cells}}
        out = self.root / "out"
        with mock.patch.object(pull_submissions, "payload_of", lambda *_: {"files": files}):
            problem, notes = pull_submissions.fetch_creation("", "", {"id": "r1"}, {"key": "my_hut", "basedOn": "hut"}, "structure", out, {"stone", "glass"})
        self.assertIsNone(problem)
        target = out / "settlement_exports" / "my_hut"
        return target, "\n".join(notes), self.read(target / "submission.json")

    def test_a_submission_with_the_look_comes_back_plain(self):
        sent = [dict(c, shape=20) for c in hut()]
        with self.checked(WORN):
            target, notes, info = self.fetch(sent)
        self.assertIn("wears the look of new worlds over the shipped 'hut'", notes)
        self.assertEqual(hut(x1y0="glass"), self.read(target / "layout.json")["cells"])
        self.assertEqual(sent, self.read(target / "layout_as_submitted.json")["cells"])
        self.assertEqual(("worn", ""), (info["look"]["state"], info["identicalTo"]))
        with self.checked(dict(WORN, identicalTo="hut", ownChanges=0)):
            _, notes, info = self.fetch(sent)
        self.assertIn("IDENTICAL TO SHIPPED hut (its finished building", notes)
        self.assertEqual("hut", info["identicalTo"])

    def test_an_unclear_submission_is_left_as_it_is(self):
        sent = [dict(c, shape=20) for c in hut()]
        with self.checked(dict(WORN, state="unclear", found=1)):
            target, notes, info = self.fetch(sent)
        self.assertIn("LOOK: holds a part of the look", notes)
        self.assertEqual(sent, self.read(target / "layout.json")["cells"])
        self.assertFalse((target / "layout_as_submitted.json").exists())
        self.assertEqual("unclear", info["look"]["state"])


class Shipped(unittest.TestCase):
    def test_every_kind_of_shipped_template_is_known_as_itself(self):
        """Compact ones, ones that list a place twice and ones with a door block, as the editor sends them."""
        for kind, key in (("settlement", "lively_village_depot_1"), ("station", "pocket_waystation"), ("settlement", "walled_market")):
            template = next(t for t in pull_submissions.load_entries(structure_plan.REPO / "data" / f"{kind}_templates.json") if t["key"] == key)
            files = {"structure.json": {"kind": kind}, "layout.json": {"cells": structure_plan.cells_of(template)}}
            self.assertEqual(key, pull_submissions.twin_of(files, "structure"))


if __name__ == "__main__":
    unittest.main()
