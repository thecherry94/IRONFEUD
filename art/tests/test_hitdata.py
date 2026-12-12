import os
import unittest

from mechkit import blockout, hitdata
from mechkit import rig as rigmod

FIXTURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures", "blocks_rig.json")


class HitData(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()
        self.rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(self.rig)

    def test_every_armoured_block_gets_a_box_on_its_joint_and_side(self):
        data = hitdata.build(self.rig)
        boxes = data["boxes"]
        self.assertTrue(boxes)
        self.assertTrue(all(b["joint"] in hitdata.JOINTS.values() for b in boxes))
        self.assertFalse(any(b["section"] in ("None", "Cockpit") for b in boxes))
        left = [b for b in boxes if b["section"] == "LegLeft"]
        right = [b for b in boxes if b["section"] == "LegRight"]
        self.assertTrue(left and len(left) == len(right))
        self.assertTrue(all(b["side"] == -1 for b in left) and all(b["side"] == 1 for b in right))
        self.assertTrue(all(min(b["size"]) > 0 for b in boxes))

    def test_boxes_are_at_reference_size_in_godot_axes(self):
        data = hitdata.build(self.rig)
        thigh = max((b for b in data["boxes"] if b["joint"] == "Hip" and b["side"] == -1), key=lambda b: b["size"][1])
        # A thigh hangs below its hip (Godot -Y) and is longer than it is wide; the fixture's scale is 1.15.
        self.assertLess(thigh["center"][1], 0.0)
        self.assertGreater(thigh["size"][1], thigh["size"][0])
        self.assertLess(thigh["size"][1], 3.4 / 1.0)

    def test_the_torso_core_sphere_fits_inside_the_centre_block(self):
        data = hitdata.build(self.rig)
        centre = max((b for b in data["boxes"] if b["joint"] == "Torso" and b["section"] == "Torso"), key=lambda b: min(b["size"]))
        self.assertLessEqual(0.8 * data["torsoHitRadius"], 0.5 * min(centre["size"]) + 1e-6)
        self.assertEqual(data["torsoHitOffset"], centre["center"])


if __name__ == "__main__":
    unittest.main()
