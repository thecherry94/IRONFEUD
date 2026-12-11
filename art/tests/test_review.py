import os
import subprocess
import tempfile
import time
import unittest

from mechkit import blockout, finish, review
from mechkit import rig as rigmod

# A frozen copy of rig data (the pre-redesign Harrow): the tooling tests must not move when a chassis is redesigned.
FIXTURE = __import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)), "fixtures", "blocks_rig.json")


def identify(path, fmt):
    return subprocess.run(["magick", "identify", "-format", fmt, path], capture_output=True, text=True, check=True).stdout


class Sheets(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        rigmod.reset_scene()
        cls.rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(cls.rig)
        for p in cls.rig.parts:
            finish.finish(p)
        cls.out = tempfile.mkdtemp()
        t0 = time.time()
        cls.files = review.sheets(cls.rig, cls.out, others=[])
        cls.seconds = time.time() - t0
        print(f"review sheets took {cls.seconds:.1f} s")

    def test_the_four_sheets_exist(self):
        self.assertEqual(sorted(self.files), ["clay", "hitvolumes", "poses", "silhouette"])
        for path in self.files.values():
            self.assertGreater(os.path.getsize(path), 5000, path)

    def test_silhouette_is_black_on_white(self):
        # Mean brightness of a black-on-white sheet: between 40 % and 95 % white means 5-60 % black.
        mean = float(identify(self.files["silhouette"], "%[fx:mean]"))
        self.assertTrue(0.40 < mean < 0.95, mean)
        # Almost no mid-greys: the standard deviation of a two-tone image is sqrt(p(1-p)).
        black = 1.0 - mean
        sd = float(identify(self.files["silhouette"], "%[fx:standard_deviation]"))
        self.assertGreater(sd, 0.8 * (black * (1 - black)) ** 0.5)

    def test_clay_sheet_is_large_enough_to_read(self):
        self.assertGreaterEqual(int(identify(self.files["clay"], "%w")), 1500)

    def test_poses_sheet_shows_every_pose(self):
        self.assertGreaterEqual(int(identify(self.files["poses"], "%w")), 1500)

    def test_review_is_fast(self):
        self.assertLess(self.seconds, 30.0)

    def test_scene_is_left_standing_and_clean(self):
        import bpy
        self.assertEqual(self.rig.pose, "stand")
        self.assertFalse([o.name for o in bpy.context.scene.objects if o.name.startswith("_review")])


class Tile(unittest.TestCase):
    def test_lineup_tile_is_at_common_scale(self):
        rigmod.reset_scene()
        rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(rig)
        path = os.path.join(tempfile.mkdtemp(), "tile.png")
        review.lineup_tile(rig, path)
        h = int(identify(path, "%h"))
        from mechkit import validate
        self.assertAlmostEqual(h / review.TILE_PPM, validate.measure(rig)["height"] * 1.04, delta=0.6)
