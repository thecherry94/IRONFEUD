import unittest

import bpy
from mathutils import Matrix, Vector

from mechkit import rig as rigmod

# A frozen copy of rig data (the pre-redesign Harrow): the tooling tests must not move when a chassis is redesigned.
FIXTURE = __import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)), "fixtures", "blocks_rig.json")


def near(a, b, tol=1e-4):
    return (Vector(a) - Vector(b)).length <= tol


class AxisConvention(unittest.TestCase):
    def test_godot_forward_is_blender_plus_y(self):
        self.assertTrue(near(rigmod.to_blender((0, 0, -1)), (0, 1, 0)))

    def test_godot_left_stays_minus_x_and_up_becomes_z(self):
        self.assertTrue(near(rigmod.to_blender((-1, 0, 0)), (-1, 0, 0)))
        self.assertTrue(near(rigmod.to_blender((0, 1, 0)), (0, 0, 1)))

    def test_round_trip(self):
        v = (1.5, -2.0, 0.25)
        self.assertTrue(near(rigmod.to_godot(rigmod.to_blender(v)), v))


class LoadHarrow(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()
        self.rig = rigmod.load("Harrow", path=FIXTURE)

    def test_every_joint_has_an_empty(self):
        names = {j["name"] for j in self.rig.data["joints"]}
        self.assertEqual(names, set(self.rig.joints))
        self.assertEqual(self.rig.joints["KneeL"].name, "Joint__KneeL")
        self.assertIs(self.rig.joints["KneeL"].parent, self.rig.joints["HipL"])

    def test_knee_hangs_one_thigh_below_the_hip(self):
        hip = self.rig.joints["HipL"].matrix_world.translation
        knee = self.rig.joints["KneeL"].matrix_world.translation
        ankle = self.rig.joints["AnkleL"].matrix_world.translation
        # HarrowBody: L1 2.95, L2 3.05 at scale 1.15
        self.assertAlmostEqual((hip - knee).length, 2.95 * self.rig.data["scale"], places=2)
        self.assertAlmostEqual((knee - ankle).length, 3.05 * self.rig.data["scale"], places=2)
        self.assertGreater(hip.z, knee.z)  # up is +Z in Blender

    def test_left_side_is_minus_x(self):
        self.assertLess(self.rig.joints["ElbowL"].matrix_world.translation.x, -1.0)
        self.assertGreater(self.rig.joints["ElbowR"].matrix_world.translation.x, 1.0)

    def test_pose_round_trip(self):
        before = {n: o.matrix_world.copy() for n, o in self.rig.joints.items()}
        self.rig.apply_pose("twist_l")
        moved = (self.rig.joints["ElbowL"].matrix_world.translation - before["ElbowL"].translation).length
        self.assertGreater(moved, 0.5)
        self.rig.apply_pose("stand")
        for n, o in self.rig.joints.items():
            self.assertTrue(near(o.matrix_world.translation, before[n].translation), n)

    def test_world_part_keeps_its_place_and_gets_an_identity_transform(self):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-3.0, 0.5, 9.0))
        cube = bpy.context.active_object
        part = self.rig.part("Torso", "TorsoLeft", "block", cube)
        self.assertEqual(part.name, "Torso__TorsoLeft__block")
        self.assertIs(part.parent, self.rig.joints["Torso"])
        self.assertTrue(near(part.matrix_local.translation, (0, 0, 0)))
        self.assertTrue(near(part.matrix_local.to_euler(), (0, 0, 0)))
        centre = part.matrix_world @ (sum((Vector(c) for c in part.bound_box), Vector()) / 8)
        self.assertTrue(near(centre, (-3.0, 0.5, 9.0), 1e-3))

    def test_local_part_is_placed_in_the_joint_frame(self):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, -1.0))
        cube = bpy.context.active_object
        part = self.rig.part("KneeL", "LegLeft", "shin", cube, space="local", wreck=True)
        self.assertEqual(part.name, "KneeL__LegLeft__shin__wreck")
        knee = self.rig.joints["KneeL"].matrix_world
        centre = part.matrix_world @ (sum((Vector(c) for c in part.bound_box), Vector()) / 8)
        self.assertTrue(near(centre, knee @ Vector((0, 0, -1.0)), 1e-3))

    def test_local_converts_a_godot_world_point(self):
        knee_godot = self.rig.data["poses"]["stand"]["joints"]["KneeL"]["pos"]
        self.assertTrue(near(self.rig.local("KneeL", knee_godot), (0, 0, 0), 1e-3))

    def test_unknown_joint_or_section_is_refused(self):
        bpy.ops.mesh.primitive_cube_add()
        cube = bpy.context.active_object
        with self.assertRaises(ValueError):
            self.rig.part("Wing", "Torso", "x", cube)
        with self.assertRaises(ValueError):
            self.rig.part("Torso", "Wing", "x", cube)


class LoadSicklefoot(unittest.TestCase):
    def test_digitigrade_has_a_hock(self):
        rigmod.reset_scene()
        rig = rigmod.load("Sicklefoot")
        self.assertIs(rig.joints["AnkleL"].parent, rig.joints["HockL"])


class Overrides(unittest.TestCase):
    """Gate-1 variants may change proportions in Blender only (standing pose only)."""

    def setUp(self):
        rigmod.reset_scene()
        self.base = rigmod.load("Harrow", path=FIXTURE)
        self.knee = self.base.joints["KneeL"].matrix_world.translation.copy()
        self.hip = self.base.joints["HipL"].matrix_world.translation.copy()
        self.ankle = self.base.joints["AnkleL"].matrix_world.translation.copy()
        self.shoulder = self.base.joints["ShoulderL"].matrix_world.translation.copy()
        rigmod.reset_scene()

    def test_longer_thigh_raises_the_hips_and_keeps_the_feet_down(self):
        l1 = (self.hip - self.knee).length
        rig = rigmod.load("Harrow", path=FIXTURE, overrides={"L1": l1 + 1.0})
        hip, knee, ankle = (rig.joints[n].matrix_world.translation for n in ("HipL", "KneeL", "AnkleL"))
        self.assertAlmostEqual((hip - knee).length, l1 + 1.0, places=3)
        self.assertAlmostEqual(ankle.z, self.ankle.z, places=2)
        self.assertGreater(hip.z, self.hip.z + 0.5)

    def test_only_the_standing_pose_remains(self):
        rig = rigmod.load("Harrow", path=FIXTURE, overrides={"HipWidth": 2.5})
        self.assertEqual(list(rig.data["poses"]), ["stand"])
        self.assertAlmostEqual(rig.joints["HipL"].matrix_world.translation.x, -2.5, delta=0.15)
        self.assertAlmostEqual(rig.joints["HipR"].matrix_world.translation.x, 2.5, delta=0.15)

    def test_shoulders_move_symmetrically(self):
        rig = rigmod.load("Harrow", path=FIXTURE, overrides={"ShoulderOffset": [4.0, 2.5, 0.0]})
        left, right = rig.joints["ShoulderL"].matrix_world.translation, rig.joints["ShoulderR"].matrix_world.translation
        self.assertLess(left.x, self.shoulder.x - 0.5)
        self.assertAlmostEqual(left.x, -right.x, delta=0.2)
        self.assertGreater(left.z, self.shoulder.z + 0.3)

    def test_mount_override(self):
        rig = rigmod.load("Harrow", path=FIXTURE, overrides={"Mounts": {2: [0.0, 3.0, 1.0]}})
        self.assertTrue(near(rig.mounts[2].location, rigmod.to_blender((0.0, 3.0, 1.0))))

    def test_a_gimballed_part_pivots_about_its_mount_in_a_pose_and_rests_while_standing(self):
        import math
        rigmod.reset_scene()
        rig = rigmod.load("Harrow", path=FIXTURE)
        mount = rig.mounts[3]  # the chest laser, on the torso
        mesh = bpy.data.meshes.new("barrel")
        base, tip = mount.location.copy(), mount.location + Vector((0, 2.0, 0))  # 2 m ahead: Godot -Z is Blender +Y
        mesh.from_pydata([base, tip, base + Vector((0.1, 0, 0))], [], [(0, 1, 2)])
        obj = bpy.data.objects.new("barrel", mesh)
        bpy.context.scene.collection.objects.link(obj)
        part = rig.part("Torso", "TorsoLeft", "wpn_test", obj, space="local")
        rig.gimbal(part, 3)
        turns = [[0, 0, 0, 1]] * len(rig.mounts)
        turns[3] = [math.sin(0.15), 0, 0, math.cos(0.15)]  # 0.3 rad up, in Godot axes
        rig.data["poses"]["aim_up"]["gimbals"] = turns
        rig.apply_pose("aim_up")
        torso = rig.joints["Torso"].matrix_world.inverted()
        self.assertTrue(near(torso @ part.matrix_world @ base, base), "the mount end moved")
        raised = torso @ part.matrix_world @ tip
        self.assertTrue(near(raised, base + Vector((0, 2.0 * math.cos(0.3), 2.0 * math.sin(0.3)))), str(raised))
        rig.apply_pose("twist_l")  # a pose without gimbals in the data: at rest
        self.assertTrue(near(torso.inverted() @ torso @ part.matrix_basis @ tip, tip))
        rig.data["poses"]["stand"]["gimbals"] = turns
        rig.apply_pose("stand")
        self.assertTrue(near(part.matrix_basis @ tip, tip), "standing is the modelling pose: weapons at rest")

    def test_digitigrade_legs_borrowed_from_another_chassis(self):
        rig = rigmod.load("Harrow", path=FIXTURE, overrides={"LegsFrom": "Sicklefoot", "L1": 2.6, "L2": 2.8, "L3": 2.2})
        self.assertIn("HockL", rig.joints)
        self.assertIs(rig.joints["AnkleL"].parent, rig.joints["HockL"])
        self.assertEqual(rig.data["legs"], "digitigrade")
        knee, hock = rig.joints["KneeL"].matrix_world.translation, rig.joints["HockL"].matrix_world.translation
        self.assertAlmostEqual((knee - hock).length, 2.8, places=3)
        self.assertAlmostEqual(rig.joints["AnkleL"].matrix_world.translation.z, rig.data["foot"]["ankleHeight"], places=2)

    def test_unknown_override_is_refused(self):
        with self.assertRaises(ValueError):
            rigmod.load("Harrow", path=FIXTURE, overrides={"Wingspan": 3.0})
