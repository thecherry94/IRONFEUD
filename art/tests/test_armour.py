import unittest

import bmesh
from mathutils import Vector

from mechkit import armour, prims
from mechkit import rig as rigmod


def islands(obj):
    """Number of disconnected pieces in a mesh."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    seen, count = set(), 0
    for v in bm.verts:
        if v.index in seen:
            continue
        count += 1
        stack = [v]
        while stack:
            u = stack.pop()
            if u.index in seen:
                continue
            seen.add(u.index)
            stack.extend(e.other_vert(u) for e in u.link_edges)
    bm.free()
    return count


def dims(obj):
    cs = [Vector(c) for c in obj.bound_box]
    return Vector((max(c.x for c in cs) - min(c.x for c in cs), max(c.y for c in cs) - min(c.y for c in cs),
                   max(c.z for c in cs) - min(c.z for c in cs)))


class Panelise(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_every_face_of_a_box_becomes_a_plate_standing_proud(self):
        mass = prims.chamfer_box((2.0, 2.0, 2.0), 0.0, "mass")
        plates = armour.panelise(mass, gap=0.06, thickness=0.1)
        self.assertEqual(islands(plates), 6)
        d = dims(plates)
        for axis in range(3):
            self.assertAlmostEqual(d[axis], 2.2, delta=0.01)  # 2 m plus a plate thickness either side
        bm = bmesh.new()
        bm.from_mesh(plates.data)
        self.assertGreater(bm.calc_volume(signed=True), 0)
        # The seams: no plate reaches the box's edges.
        self.assertTrue(all(sorted(map(abs, v.co))[1] < 1.0 - 0.02 for v in bm.verts))
        bm.free()

    def test_the_mass_is_left_alone_as_the_inner_body(self):
        mass = prims.chamfer_box((2.0, 1.0, 3.0), 0.1, "mass")
        before = [v.co.copy() for v in mass.data.vertices]
        armour.panelise(mass)
        self.assertEqual(before, [v.co.copy() for v in mass.data.vertices])

    def test_cuts_divide_big_faces_into_panels(self):
        mass = prims.chamfer_box((2.0, 2.0, 2.0), 0.0, "mass")
        plates = armour.panelise(mass, gap=0.06, thickness=0.1, cuts=[("z", 0.0)])
        self.assertEqual(islands(plates), 10)  # the four sides are halved; top and bottom are not

    def test_slivers_get_no_plate(self):
        mass = prims.chamfer_box((2.0, 2.0, 2.0), 0.05, "mass")  # 7 cm chamfer strips
        plates = armour.panelise(mass, gap=0.05, thickness=0.08, min_width=0.12)
        self.assertEqual(islands(plates), 6)

    def test_wide_chamfers_are_plated(self):
        mass = prims.chamfer_box((2.0, 2.0, 2.0), 0.3, "mass")  # 42 cm chamfer faces
        plates = armour.panelise(mass, gap=0.05, thickness=0.08, min_width=0.12)
        self.assertEqual(islands(plates), 26)  # 6 faces, 12 chamfers and the 8 corner triangles
