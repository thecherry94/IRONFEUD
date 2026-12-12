import unittest

import bmesh
import bpy
from mathutils import Vector

from mechkit import finish, prims
from mechkit import rig as rigmod

# A frozen copy of rig data (the pre-redesign Harrow): the tooling tests must not move when a chassis is redesigned.
FIXTURE = __import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)), "fixtures", "blocks_rig.json")


def dims(obj):
    xs = [Vector(c) for c in obj.bound_box]
    return Vector((max(v.x for v in xs) - min(v.x for v in xs), max(v.y for v in xs) - min(v.y for v in xs),
                   max(v.z for v in xs) - min(v.z for v in xs)))


def zero_area_faces(obj):
    return sum(1 for p in obj.data.polygons if p.area < 1e-9)


class Prims(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_chamfer_box_fills_its_size_and_has_cut_corners(self):
        box = prims.chamfer_box((2.0, 1.0, 3.0), 0.2, "b")
        self.assertLess((dims(box) - Vector((2.0, 1.0, 3.0))).length, 1e-5)
        self.assertGreater(len(box.data.polygons), 6)  # the chamfers are faces
        # No vertex is left on a corner of the bounding box.
        corner = Vector((1.0, 0.5, 1.5))
        self.assertTrue(all((Vector((abs(v.co.x), abs(v.co.y), abs(v.co.z))) - corner).length > 0.1 for v in box.data.vertices))

    def test_plate_has_its_thickness_along_y(self):
        plate = prims.plate([(0, 0), (2, 0), (2, 1), (0.5, 1.5), (0, 1)], 0.15, "p")
        d = dims(plate)
        self.assertAlmostEqual(d.y, 0.15, places=5)
        self.assertAlmostEqual(d.x, 2.0, places=5)
        self.assertAlmostEqual(d.z, 1.5, places=5)
        bm = bmesh.new()
        bm.from_mesh(plate.data)
        self.assertGreater(bm.calc_volume(signed=True), 0)  # closed, facing out
        bm.free()

    def test_drum_lies_along_x(self):
        drum = prims.drum(0.5, 2.0, 16, "d")
        d = dims(drum)
        self.assertAlmostEqual(d.x, 2.0, places=5)
        self.assertAlmostEqual(d.z, 1.0, places=2)


class Finish(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_finish_triangulates_and_bevels(self):
        box = prims.chamfer_box((2.0, 2.0, 2.0), 0.0, "b")
        before = len(box.data.polygons)
        finish.finish(box, bevel=0.02)
        self.assertTrue(all(len(p.vertices) == 3 for p in box.data.polygons))
        self.assertGreater(len(box.data.polygons), before * 2)
        self.assertLess((dims(box) - Vector((2.0, 2.0, 2.0))).length, 1e-4)  # a bevel never grows the part

    def test_finish_keeps_big_faces_flat(self):
        box = prims.chamfer_box((2.0, 2.0, 2.0), 0.0, "b")
        finish.finish(box, bevel=0.02)
        mesh = box.data
        flat = 0
        for p in mesh.polygons:
            if p.area < 0.5:
                continue
            for li in p.loop_indices:
                self.assertGreater(mesh.corner_normals[li].vector.dot(p.normal), 0.999)
                flat += 1
        self.assertGreater(flat, 0)

    def test_finish_leaves_no_zero_area_faces_after_a_boolean_cut(self):
        box = prims.chamfer_box((2.0, 2.0, 2.0), 0.1, "b")
        slot = prims.chamfer_box((0.3, 3.0, 0.3), 0.0, "slot")
        finish.cut(box, slot)
        self.assertNotIn("slot", bpy.data.objects)
        finish.finish(box, bevel=0.015)
        self.assertEqual(zero_area_faces(box), 0)
        self.assertGreater(len(box.data.polygons), 40)

    def test_mirror_x_makes_the_right_side_twin(self):
        rig = rigmod.load("Harrow", path=FIXTURE)
        left = prims.chamfer_box((0.5, 0.5, 1.0), 0.05, "cap")
        left.location = (0.3, 0.0, -0.5)
        part = rig.part("KneeL", "LegLeft", "cap", left, space="local")
        twin = finish.mirror_x(rig, part)
        self.assertEqual(twin.name, "KneeR__LegRight__cap")
        self.assertIs(twin.parent, rig.joints["KneeR"])
        a = part.matrix_world @ Vector(part.bound_box[0])
        xs = [(twin.matrix_world @ Vector(c)).x for c in twin.bound_box]
        self.assertAlmostEqual(max(xs), -min((part.matrix_world @ Vector(c)).x for c in part.bound_box), places=3)
        bm = bmesh.new()
        bm.from_mesh(twin.data)
        self.assertGreater(bm.calc_volume(signed=True), 0)  # mirrored without turning inside out
        bm.free()


class MorePrims(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def volume(self, obj):
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        v = bm.calc_volume(signed=True)
        bm.free()
        return v

    def test_tapered_box_narrows_to_its_top_and_can_lean(self):
        t = prims.tapered_box((2.0, 3.0), (1.0, 1.5), 4.0, "t", top_offset=(0.0, 0.5), chamfer=0.1)
        d = dims(t)
        self.assertAlmostEqual(d.z, 4.0, places=4)
        self.assertAlmostEqual(d.x, 2.0, delta=0.1)  # a chamfer trims the slanted corners a little
        zs = [v.co.z for v in t.data.vertices]
        top = [v.co for v in t.data.vertices if v.co.z > max(zs) - 0.2]
        self.assertLess(max(c.x for c in top) - min(c.x for c in top), 1.1)
        self.assertGreater(sum(c.y for c in top) / len(top), 0.3)  # leans forward
        self.assertGreater(self.volume(t), 0)
        self.assertAlmostEqual(min(zs), 0.0, places=5)  # sits on its base

    def test_profile_x_extrudes_a_side_view_across_the_width(self):
        p = prims.profile_x([(0, 0), (2, 0), (2, 1), (1, 2), (0, 1)], 3.0, "p", chamfer=0.1)
        d = dims(p)
        self.assertAlmostEqual(d.x, 3.0, places=4)
        self.assertAlmostEqual(d.y, 2.0, places=4)
        self.assertAlmostEqual(d.z, 2.0, delta=0.1)  # the chamfer trims the peak
        self.assertGreater(self.volume(p), 0)

    def test_profile_x_can_taper_across_the_width(self):
        p = prims.profile_x([(0, 0), (2, 0), (2, 2), (0, 2)], 3.0, "p", taper=0.5)
        outer = [v.co for v in p.data.vertices if abs(v.co.x) > 1.4]
        self.assertLess(max(c.z for c in outer) - min(c.z for c in outer), 1.01)  # the ends are half as tall

    def test_loft_skins_a_closed_hull_over_its_stations(self):
        hull = prims.loft([(-2.0, 1.0, 0.8, 0.0, 1.0), (0.0, 3.0, 2.0, 0.5, 0.4), (2.5, 1.2, 1.0, 0.2, 0.8, 0.3)], "hull", segments=12)
        bm = bmesh.new()
        bm.from_mesh(hull.data)
        self.assertTrue(all(e.is_manifold for e in bm.edges))
        self.assertGreater(bm.calc_volume(signed=True), 0.0)  # closed, and not inside out
        xs = [v.co.x for v in bm.verts]
        ys = [v.co.y for v in bm.verts]
        zs = [v.co.z for v in bm.verts]
        bm.free()
        self.assertAlmostEqual(min(ys), -2.0, places=5)
        self.assertAlmostEqual(max(ys), 2.5, places=5)
        self.assertLess(max(xs), 1.5 + 1e-5)       # the widest station is 3 across
        self.assertGreater(max(xs), 1.2)           # and a boxy station fills most of its width
        self.assertGreater(max(zs), 1.2)           # raised by its z
        with self.assertRaises(ValueError):
            prims.loft([(0, 1, 1, 0, 1)], "one")

    def test_ball_is_round(self):
        b = prims.ball(0.5, "b")
        d = dims(b)
        for axis in range(3):
            self.assertAlmostEqual(d[axis], 1.0, delta=0.08)
        self.assertGreater(self.volume(b), 0.4)
