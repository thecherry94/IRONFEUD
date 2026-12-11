import os
import unittest

import bmesh
import bpy
from mathutils import Vector

from mechkit import greebles
from mechkit import rig as rigmod

FIXTURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures", "blocks_rig.json")


def dims(obj):
    cs = [Vector(c) for c in obj.bound_box]
    return Vector((max(c.x for c in cs) - min(c.x for c in cs), max(c.y for c in cs) - min(c.y for c in cs),
                   max(c.z for c in cs) - min(c.z for c in cs)))


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def closed(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    ok = bm.calc_volume(signed=True) > 0 and all(len(e.link_faces) == 2 for e in bm.edges)
    bm.free()
    return ok


class Greebles(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_vent_is_a_frame_with_slats_facing_plus_y(self):
        v = greebles.vent(1.2, 0.8, slats=5, depth=0.12)
        d = dims(v)
        self.assertAlmostEqual(d.x, 1.2, places=3)
        self.assertAlmostEqual(d.z, 0.8, places=3)
        self.assertAlmostEqual(d.y, 0.12, places=3)
        self.assertEqual(v.get("paint"), "metal")
        self.assertLess(tris(v), 400)
        self.assertTrue(closed(v))

    def test_bolt_row(self):
        b = greebles.bolt_row(6, 0.3, radius=0.04)
        d = dims(b)
        self.assertAlmostEqual(d.x, 5 * 0.3 + 0.08, delta=0.02)
        self.assertLess(tris(b), 6 * 40)

    def test_lamp_is_glass_in_a_metal_rim(self):
        rim, lens = greebles.lamp(0.2)
        self.assertEqual(rim.get("paint"), "metal")
        self.assertEqual(lens.get("paint"), "glass")
        self.assertLess(dims(lens).x, dims(rim).x)

    def test_antenna_stands_up(self):
        a = greebles.antenna(2.0)
        self.assertAlmostEqual(dims(a).z, 2.0, delta=0.01)
        self.assertLess(dims(a).x, 0.2)

    def test_rail_runs_along_x_on_two_posts(self):
        r = greebles.rail(1.5, standoff=0.12)
        d = dims(r)
        self.assertAlmostEqual(d.x, 1.5, delta=0.05)
        self.assertAlmostEqual(d.y, 0.12, delta=0.04)

    def test_cables_leave_the_surface_and_hang_down(self):
        c = greebles.cables(5, 1.2, 0.8, seed=3, paint="pattern")
        cs = [Vector(v) for v in c.bound_box]
        self.assertLess(min(v.y for v in cs), 0.0)        # rooted in the surface
        self.assertGreater(max(v.y for v in cs), 0.15)    # standing off it
        self.assertLess(min(v.z for v in cs), -0.6)       # hanging
        self.assertGreater(min(v.z for v in cs), -1.6)
        self.assertLess(dims(c).x, 1.6)
        self.assertTrue(closed(c))
        self.assertLess(tris(c), 5 * 60)
        again = greebles.cables(5, 1.2, 0.8, seed=3)
        self.assertEqual(len(again.data.vertices), len(c.data.vertices))
        self.assertAlmostEqual(again.data.vertices[7].co.z, c.data.vertices[7].co.z, places=6)  # same seed, same bundle

    def test_decal_anchor_faces_out_of_the_surface_upright(self):
        rigmod.reset_scene()
        rig = rigmod.load("Harrow", path=FIXTURE)
        e = greebles.decal(rig, "shoulder_l", "Torso", (-3.0, 0.2, 3.0), (-1, 0, 0.3), 0.8)
        self.assertEqual(e.name, "Decal__shoulder_l")
        self.assertIs(e.parent, rig.joints["Torso"])
        self.assertIn(e, rig.extras)
        m = e.matrix_basis
        out, up = (m.to_3x3() @ Vector((0, 1, 0))), (m.to_3x3() @ Vector((0, 0, 1)))
        self.assertAlmostEqual(out.length, 0.8, places=4)          # the size rides the scale
        self.assertGreater(out.normalized().dot(Vector((-1, 0, 0.3)).normalized()), 0.999)
        self.assertGreater(up.z, 0.0)
        self.assertAlmostEqual(up.dot(out), 0.0, places=4)
        self.assertAlmostEqual(m.translation.x, -3.0, places=5)

    def test_piston_adds_two_named_anchor_empties(self):
        rig = rigmod.load("Harrow", path=FIXTURE)
        a, b = greebles.piston(rig, "knee_l", "HipL", (0.0, 0.5, -1.5), "KneeL", (0.0, 0.4, -1.0), outer_radius=0.14, rod_radius=0.08)
        self.assertEqual((a.name, b.name), ("Piston__knee_l__A", "Piston__knee_l__B"))
        self.assertIs(a.parent, rig.joints["HipL"])
        self.assertIs(b.parent, rig.joints["KneeL"])
        self.assertAlmostEqual(a["outer_radius"], 0.14)
        self.assertGreater(a["outer_length"], 0.3)
        self.assertIn(a, rig.extras)
        self.assertIn(b, rig.extras)
