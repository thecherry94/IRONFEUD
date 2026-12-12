import unittest

import bmesh
import bpy
from mathutils import Matrix, Vector

from mechkit import blockout, finish, prims, validate
from mechkit import rig as rigmod

# A frozen copy of rig data (the pre-redesign Harrow): the tooling tests must not move when a chassis is redesigned.
FIXTURE = __import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)), "fixtures", "blocks_rig.json")


def checks(failures):
    return sorted({f.check for f in failures})


class Validate(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()
        self.rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(self.rig)
        for p in self.rig.parts:
            finish.finish(p)

    def part(self, name):
        return next(p for p in self.rig.parts if p.name == name)

    def test_clean_block_model_passes(self):
        failures = validate.run(self.rig)
        self.assertEqual([], [f"{f.check}: {f.detail}" for f in failures])

    def test_unparsable_name(self):
        self.part("Torso__Torso__centre").name = "Bogus"
        self.assertEqual(checks(validate.run(self.rig)), ["name"])

    def test_stray_mesh_is_a_name_failure(self):
        prims.chamfer_box((1, 1, 1), 0.1, "stray")
        self.assertEqual(checks(validate.run(self.rig)), ["name"])

    def test_moved_part(self):
        self.part("Torso__Torso__centre").location.z += 0.1
        self.assertEqual(checks(validate.run(self.rig)), ["identity"])

    def test_joint_without_parts(self):
        for p in [p for p in self.rig.parts if p.name.startswith("KneeL__")]:
            self.rig.parts.remove(p)
            bpy.data.objects.remove(p)
        got = checks(validate.run(self.rig))
        self.assertIn("joint_has_parts", got)
        self.assertNotIn("name", got)

    def test_shifted_mount(self):
        self.rig.mounts[0].location.x += 0.005
        self.assertEqual(checks(validate.run(self.rig)), ["mount_anchor"])

    def test_zero_area_face(self):
        mesh = self.part("Torso__Torso__centre").data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        v = bm.verts.new((0, 0, 5))
        a, b = bm.verts.new((0, 0, 5)), bm.verts.new((0, 0, 5))
        bm.faces.new((v, a, b))
        bm.to_mesh(mesh)
        bm.free()
        self.assertIn("degenerate", checks(validate.run(self.rig)))

    def test_loose_vertex(self):
        mesh = self.part("Torso__Torso__centre").data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bm.verts.new((0, 0, 1))
        bm.to_mesh(mesh)
        bm.free()
        self.assertEqual(checks(validate.run(self.rig)), ["loose"])

    def test_flipped_normals(self):
        mesh = self.part("Torso__Torso__centre").data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        self.assertEqual(checks(validate.run(self.rig)), ["normals"])

    def test_left_part_moved_without_its_twin(self):
        self.part("KneeL__LegLeft__shin").data.transform(Matrix.Translation((0.0, 0.2, 0.0)))
        self.assertEqual(checks(validate.run(self.rig)), ["symmetry"])

    def test_left_part_without_a_twin(self):
        box = prims.chamfer_box((0.3, 0.3, 0.3), 0.03, "lamp")
        box.location = (0, 0, -1.0)
        finish.finish(self.rig.part("KneeL", "LegLeft", "lamp", box, space="local"))
        self.assertEqual(checks(validate.run(self.rig)), ["symmetry"])
        self.rig.asymmetric.add("lamp")
        self.assertEqual(checks(validate.run(self.rig)), [])

    def test_triangle_budget(self):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=400, ring_count=260, radius=0.3, location=(0, 0, 0))
        self.rig.part("Head", "Cockpit", "ball", bpy.context.active_object, space="local")
        self.assertIn("triangles", checks(validate.run(self.rig)))
        self.assertNotIn("triangles", checks(validate.run(self.rig, budget=10_000_000)))

    def test_clipping_in_a_pose(self):
        # A block carried by the forearm, hanging 10 cm clear in front of the chest while standing. When the arms
        # pitch to their limits it swings into the centre torso.
        centre = self.part("Torso__Torso__centre")
        front = max((centre.matrix_world @ Vector(c)).y for c in centre.bound_box)
        shoulder = self.rig.joints["ShoulderL"].matrix_world.translation
        spike = prims.chamfer_box((0.3, 0.3, 0.3), 0.0, "spike")
        spike.location = (0.0, front + 0.1 + 0.15, shoulder.z - 1.0)
        finish.finish(self.rig.part("ElbowL", "ArmLeft", "spike", spike))
        self.rig.asymmetric.add("spike")
        got = validate.run(self.rig)
        self.assertIn("clip", checks(got))
        detail = " ".join(f.detail for f in got)
        self.assertIn("ElbowL__ArmLeft__spike x Torso__Torso__centre", detail)
        self.assertRegex(detail, "pose aim_(up|down)")
        self.rig.allow_clip.add(frozenset(("ElbowL__ArmLeft__spike", "Torso__Torso__centre")))
        after = " ".join(f.detail for f in validate.run(self.rig))
        self.assertNotIn("ElbowL__ArmLeft__spike x Torso__Torso__centre", after)

    def test_parts_that_touch_while_standing_must_not_cut_deeper_in_motion(self):
        # Philipp saw a shin cut through a foot while walking. The two already overlapped while standing, so the
        # "new intersections only" rule let it through. A block carried by the forearm that sits a little way into the chest
        # while standing and swings far into it when the arms pitch:
        centre = self.part("Torso__Torso__centre")
        front = max((centre.matrix_world @ Vector(c)).y for c in centre.bound_box)
        shoulder = self.rig.joints["ShoulderL"].matrix_world.translation
        block = prims.chamfer_box((0.5, 0.5, 0.5), 0.0, "tab")
        block.location = (0.0, front - 0.2 + 0.25, shoulder.z - 1.0)  # 20 cm in (the chest face leans a little)
        finish.finish(self.rig.part("ElbowL", "ArmLeft", "tab", block))
        self.rig.asymmetric.add("tab")
        got = [f for f in validate.run(self.rig) if "tab" in f.detail]
        self.assertTrue(got)
        self.assertEqual({f.check for f in got}, {"clip"})
        self.assertRegex(" ".join(f.detail for f in got), r"ElbowL__ArmLeft__tab x Torso__Torso__centre cut 0\.\d+ m deeper in pose aim_")

    def test_penetration_depth(self):
        a = prims.chamfer_box((1, 1, 1), 0.0, "a")
        b = prims.chamfer_box((1, 1, 1), 0.0, "b")
        b.location = (0.8, 0, 0)  # 20 cm into each other
        import bpy
        bpy.context.view_layer.update()
        self.assertAlmostEqual(validate.penetration(a, b), 0.2, delta=0.02)
        b.location = (1.5, 0, 0)
        bpy.context.view_layer.update()
        self.assertEqual(validate.penetration(a, b), 0.0)

    def test_coplanar_faces_that_would_z_fight(self):
        # Philipp saw the cannon's muzzle flicker: the barrel's end cap lay in the plane of the brake's front face.
        a = prims.chamfer_box((1, 1, 1), 0.0, "a")
        b = prims.chamfer_box((0.5, 0.5, 0.5), 0.0, "b")
        b.location = (0, 0, 0.25)  # both tops at z = 0.5
        import bpy
        bpy.context.view_layer.update()
        self.assertTrue(validate.z_fighting([a, b]))
        b.location = (0, 0, 0.26)  # 1 cm proud: no fight
        bpy.context.view_layer.update()
        self.assertFalse(validate.z_fighting([a, b]))
        b.location = (0, 0, -0.75)  # back to back (b's top against a's bottom): hidden, no fight
        bpy.context.view_layer.update()
        self.assertFalse(validate.z_fighting([a, b]))

    def test_z_fighting_fails_the_build(self):
        centre = self.part("Torso__Torso__centre")
        lo = min((Vector(c) for c in centre.bound_box), key=lambda c: c.y)
        hi = max((Vector(c) for c in centre.bound_box), key=lambda c: c.y)
        patch = prims.chamfer_box((0.6, 0.2, 0.6), 0.0, "patch")
        patch.location = (0.0, hi.y - 0.1, (lo.z + hi.z) / 2)  # its front face in the plane of the chest's front face
        self.rig.part("Torso", "Torso", "patch", patch, space="local")
        self.assertIn("z_fight", checks(validate.run(self.rig)))

    def test_floating_group_of_parts(self):
        # Philipp spotted a torso hanging 25 cm above its twist ring in the first blockout. Every part must touch the
        # rest of the machine while it stands.
        ring = self.part("TorsoBase__None__twist_ring")
        ring.data.transform(Matrix.Diagonal((1.0, 1.0, 0.2, 1.0)))  # squash the ring: the torso loses its support
        got = validate.run(self.rig)
        self.assertEqual(checks(got), ["connected"])
        self.assertIn("touch nothing else", got[0].detail)

    def test_envelope(self):
        m = validate.measure(self.rig)
        self.assertGreater(m["height"], 8.0)
        self.assertGreater(m["width"], 5.0)
        self.assertTrue(0.3 < m["legs_share"] < 0.7)
        ok = {k: [v * 0.9, v * 1.1] for k, v in m.items()}
        self.assertEqual(checks(validate.run(self.rig, envelope=ok)), [])
        ok["height"] = [1.0, 2.0]
        self.assertEqual(checks(validate.run(self.rig, envelope=ok)), ["envelope"])

    def test_a_ram_end_in_the_air_fails_and_one_on_a_part_passes(self):
        from mechkit import greebles
        knee = [p for p in self.rig.parts if p.parent is self.rig.joints["KneeL"]][0]
        on_part = knee.matrix_world @ knee.data.vertices[0].co
        local = self.rig.joints["KneeL"].matrix_world.inverted() @ on_part
        ankle = [p for p in self.rig.parts if p.parent is self.rig.joints["AnkleL"]][0]
        on_foot = self.rig.joints["AnkleL"].matrix_world.inverted() @ (ankle.matrix_world @ ankle.data.vertices[0].co)
        greebles.piston(self.rig, "good", "KneeL", tuple(local), "AnkleL", tuple(on_foot))
        self.assertNotIn("piston_anchor", checks(validate.run(self.rig)))
        greebles.piston(self.rig, "bad", "KneeL", (0, -3.0, -0.5), "AnkleL", tuple(on_foot))
        fails = [f for f in validate.run(self.rig) if f.check == "piston_anchor"]
        self.assertEqual(len(fails), 1)
        self.assertIn("Piston__bad__A", fails[0].detail)

    def test_silhouettes_are_height_normalised_grids_and_overlap_compares_them(self):
        front = validate.silhouette(self.rig, "front", rows=24)
        side = validate.silhouette(self.rig, "side", rows=24)
        self.assertEqual((len(front), len(front[0])), (24, 48))
        self.assertTrue(any(front[0]) and any(front[-1]), "the model should reach the top and bottom rows")
        self.assertEqual(validate.overlap(front, front), 1.0)
        self.assertLess(validate.overlap(front, side), 0.95)
        empty = [[0] * 48 for _ in range(24)]
        self.assertEqual(validate.overlap(front, empty), 0.0)
        # A biped seen from the front is symmetric about the middle column, give or take a cell.
        row = front[12]
        self.assertLess(abs(sum(row[:24]) - sum(row[24:])), 4)

    def test_hit_fit_reports_and_gates(self):
        fit = validate.hit_fit(self.rig)
        for view in ("front", "side"):
            self.assertTrue(0.0 < fit[view]["covered"] <= 1.0)
            self.assertTrue(0.0 <= fit[view]["spill"] < 1.0)
        self.assertEqual(checks(validate.run(self.rig, hit_thresholds={"covered": 0.0, "spill": 1.0})), [])
        self.assertEqual(checks(validate.run(self.rig, hit_thresholds={"covered": 0.999, "spill": 1.0})), ["hit_fit"])
