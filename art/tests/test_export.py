import os
import re
import tempfile
import unittest

import bpy
from mathutils import Vector

from mechkit import blockout, export
from mechkit import rig as rigmod

# A frozen copy of rig data (the pre-redesign Harrow): the tooling tests must not move when a chassis is redesigned.
FIXTURE = __import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)), "fixtures", "blocks_rig.json")

NAME = re.compile(
    r"^(Joint__[A-Za-z]+|Mount__\d+|[A-Za-z]+__(Torso|TorsoLeft|TorsoRight|ArmLeft|ArmRight|LegLeft|LegRight|Cockpit|None)__[a-z0-9_]+)$")


class ExportBlocks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        rigmod.reset_scene()
        rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(rig)
        cls.elbow = rig.joints["ElbowL"].matrix_world.translation.copy()
        cls.mount0 = rig.mounts[0].matrix_world.translation.copy()
        cls.parts = sorted(p.name for p in rig.parts)
        cls.path = os.path.join(tempfile.mkdtemp(), "harrow.glb")
        export.write_glb(rig, cls.path)
        rigmod.reset_scene()
        bpy.ops.import_scene.gltf(filepath=cls.path)
        cls.objects = {o.name: o for o in bpy.data.objects}

    def test_file_is_written(self):
        self.assertGreater(os.path.getsize(self.path), 1000)

    def test_every_object_follows_the_naming_contract(self):
        for name in self.objects:
            self.assertRegex(name, NAME)

    def test_every_part_survives(self):
        got = sorted(n for n in self.objects if not n.startswith(("Joint__", "Mount__")))
        self.assertEqual(got, self.parts)
        self.assertGreaterEqual(len(got), 14)

    def test_every_section_has_a_block(self):
        sections = {n.split("__")[1] for n in self.objects if not n.startswith(("Joint__", "Mount__"))}
        for s in ("Torso", "TorsoLeft", "TorsoRight", "ArmLeft", "ArmRight", "LegLeft", "LegRight", "Cockpit"):
            self.assertIn(s, sections)

    def test_axis_round_trip_within_a_millimetre(self):
        got = self.objects["Joint__ElbowL"].matrix_world.translation
        self.assertLess((got - self.elbow).length, 1e-3)

    def test_mount_sits_on_its_anchor_and_carries_its_weapon(self):
        m = self.objects["Mount__0"]
        self.assertLess((m.matrix_world.translation - self.mount0).length, 1e-3)
        self.assertEqual(m["hardpoint"], "RightArm")
        self.assertEqual(m["weapon"], "heavy_cannon")

    def test_parts_have_identity_transforms(self):
        for name, o in self.objects.items():
            if name.startswith(("Joint__", "Mount__")):
                continue
            self.assertLess(o.matrix_local.translation.length, 1e-4, name)
            self.assertIsNotNone(o.parent, name)
            self.assertTrue(o.parent.name.startswith("Joint__"), name)
