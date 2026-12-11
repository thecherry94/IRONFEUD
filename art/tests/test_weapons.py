"""Weapon models (plan Task 13): written first, not implemented yet. Remove the skip when art/weapons/__init__.py exists
(specs, build, export, attach, BUDGET)."""
import unittest

raise unittest.SkipTest("weapon models: plan Task 13 in progress, art/weapons is not implemented yet")

import os
import tempfile
import unittest

import bpy
from mathutils import Vector

import weapons
from mechkit import rig as rigmod


def bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    return (Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
            Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))))


class WeaponModels(unittest.TestCase):
    def setUp(self):
        rigmod.reset_scene()

    def test_every_weapon_in_the_game_has_a_model_within_budget(self):
        for wid, spec in weapons.specs().items():
            rigmod.reset_scene()
            parts, muzzle = weapons.build(wid)
            self.assertTrue(parts, wid)
            tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons)
            self.assertLessEqual(tris, weapons.BUDGET, f"{wid}: {tris} triangles")
            # The muzzle is where the simulation fires from: `length` ahead of the mount, along +Y.
            self.assertAlmostEqual(muzzle.location.y, spec["length"], places=4, msg=wid)
            self.assertEqual(muzzle.name, "Muzzle")
            lo, hi = bounds(parts)
            self.assertLessEqual(hi.y, spec["length"] + 0.25, wid)
            self.assertLess(lo.y, -0.3, f"{wid}: a model reaches back into the hull behind its mount")

    def test_weapons_are_told_apart_by_shape(self):
        sizes = {}
        for wid in ("heavy_cannon", "cannon", "machine_gun", "heavy_laser", "laser", "arc_missiles"):
            rigmod.reset_scene()
            parts, _ = weapons.build(wid)
            lo, hi = bounds(parts)
            sizes[wid] = hi - lo
        self.assertGreater(sizes["heavy_cannon"].y, sizes["cannon"].y)
        self.assertGreater(sizes["heavy_cannon"].x, sizes["machine_gun"].x * 1.5)
        self.assertGreater(sizes["heavy_laser"].x, sizes["laser"].x)
        self.assertGreater(sizes["arc_missiles"].x, sizes["arc_missiles"].y * 0.8)  # a rack is a box, not a barrel

    def test_export_writes_meshes_and_a_muzzle(self):
        path = os.path.join(tempfile.mkdtemp(), "w.glb")
        weapons.export("heavy_cannon", path)
        rigmod.reset_scene()
        bpy.ops.import_scene.gltf(filepath=path)
        names = [o.name for o in bpy.data.objects]
        self.assertIn("Muzzle", names)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        self.assertTrue(meshes)
        self.assertTrue(all(len(o.data.color_attributes) >= 1 for o in meshes))

    def test_attach_puts_each_loadout_weapon_on_its_mount_for_review(self):
        rig = rigmod.load("Harrow")
        made = weapons.attach(rig)
        self.assertEqual(len(made), len(rig.data["mounts"]))
        for objs, mount in zip(made, rig.mounts):
            self.assertTrue(all("__wpn_" in o.name and o.get("no_export") for o in objs))
            lo, hi = bounds(objs)
            centre = (lo + hi) / 2
            self.assertLess((centre - mount.matrix_world.translation).length, 4.5)
