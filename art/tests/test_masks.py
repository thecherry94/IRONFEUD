import os
import tempfile
import unittest

import bpy
from mathutils import Vector

from mechkit import blockout, export, finish, masks, prims
from mechkit import rig as rigmod

FIXTURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures", "blocks_rig.json")


def colours(obj):
    """(vertex position, (r, g, b)) per face corner."""
    mesh = obj.data
    attr = mesh.color_attributes[masks.ATTRIBUTE]
    return [(mesh.vertices[loop.vertex_index].co.copy(), tuple(attr.data[i].color[:3])) for i, loop in enumerate(mesh.loops)]


class Masks(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_edges_wear_and_face_interiors_do_not(self):
        box = prims.chamfer_box((2.0, 2.0, 2.0), 0.0, "b")
        finish.finish(box, bevel=0.02, wear_inset=0.06)
        masks.bake(box)
        cs = colours(box)
        edge = [g for co, (r, g, b) in cs if max(abs(co.x), abs(co.y), abs(co.z)) > 0.97 and sorted(map(abs, co))[1] > 0.97]
        inner = [g for co, (r, g, b) in cs if sorted(map(abs, co))[1] < 0.95]
        self.assertTrue(edge and inner, "the finish should leave both edge and inset vertices")
        self.assertGreater(min(edge), 0.8)
        self.assertLess(max(inner), 0.1)

    def test_regions(self):
        for region, value in (("metal", 0.0), ("glass", 0.25), ("base", 0.5), ("pattern", 1.0)):
            box = prims.chamfer_box((1, 1, 1), 0.1, region)
            masks.paint(box, region)
            finish.finish(box)
            masks.bake(box)
            self.assertTrue(all(abs(r - value) < 1e-4 for _, (r, g, b) in colours(box)), region)
        plain = prims.chamfer_box((1, 1, 1), 0.1, "plain")
        finish.finish(plain)
        masks.bake(plain)
        self.assertAlmostEqual(colours(plain)[0][1][0], 0.5, places=4)  # unpainted parts are base armour
        with self.assertRaises(ValueError):
            masks.paint(plain, "chrome")

    def test_inside_corners_are_cavities(self):
        # An L-shaped block: the inside corner is a cavity, the outside corners are not.
        ell = prims.profile_x([(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)], 1.0, "ell")
        finish.finish(ell, bevel=0.0)
        masks.bake(ell)
        cs = colours(ell)
        inside = [b for co, (r, g, b) in cs if abs(co.y - 1.0) < 1e-3 and abs(co.z - 1.0) < 1e-3]
        outside = [b for co, (r, g, b) in cs if abs(co.y - 2.0) < 1e-3 and abs(co.z) < 1e-3]
        self.assertTrue(inside and outside)
        self.assertLess(max(inside), 0.5)
        self.assertGreater(min(outside), 0.9)

    def test_masks_survive_the_export(self):
        rig = rigmod.load("Harrow", path=FIXTURE)
        blockout.build_blocks(rig)
        for p in rig.parts:
            if p.name == "Torso__Torso__centre":
                masks.paint(p, "pattern")
            finish.finish(p, wear_inset=0.05)
            masks.bake(p)
        path = os.path.join(tempfile.mkdtemp(), "m.glb")
        export.write_glb(rig, path)
        rigmod.reset_scene()
        bpy.ops.import_scene.gltf(filepath=path)
        mesh = bpy.data.objects["Torso__Torso__centre"].data
        self.assertGreaterEqual(len(mesh.color_attributes), 1)
        attr = mesh.color_attributes[0]
        reds = [d.color[0] for d in attr.data]
        self.assertGreater(min(reds), 0.9)
        other = bpy.data.objects["Pelvis__None__pelvis"].data.color_attributes[0]
        self.assertTrue(all(0.3 < d.color[0] < 0.7 for d in other.data))
        greens = [d.color[1] for d in attr.data]
        self.assertGreater(max(greens), 0.8)
        self.assertLess(min(greens), 0.2)
