"""Weapon models, one per weapon type, built from the sizes the game exports (art/rigdata/weapons.json).

A weapon is authored at the medium reference size with its origin on the mount and its barrel along +Y; it ends at
`length`, where the simulation puts the muzzle (a `Muzzle` empty marks it). The body reaches a little behind the
mount so it sinks into whatever hull carries it. In the game a weapon rides its mount under the rig joint and so
scales with the chassis, exactly like the simulation's muzzle offset.

Shapes come from the weapon's kind and numbers, which is enough to tell them apart at a glance: a cannon is a breech
and a long barrel with a brake, a laser a flat body with a lens cluster, a missile rack a box of tubes.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

from mechkit import finish, masks, prims
from mechkit import rig as rigmod

BUDGET = 3000  # triangles per weapon
SPECS = os.path.join(rigmod.RIGDATA, "weapons.json")


def specs():
    with open(SPECS, encoding="utf-8") as f:
        return json.load(f)


def _tube(radius, y0, y1, name, segments=12, paint="metal"):
    """A cylinder along +Y from y0 to y1."""
    t = prims.drum(radius, y1 - y0, segments, name)
    t.data.transform(Matrix.Translation((0, (y0 + y1) / 2, 0)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))
    masks.paint(t, paint)
    return t


def _block(size, centre, name, chamfer, paint="base"):
    b = prims.chamfer_box(size, chamfer, name)
    b.data.transform(Matrix.Translation(centre))
    masks.paint(b, paint)
    return b


def _projectile(s):
    c, length, n = s["caliber"], s["length"], s["barrels"]
    gap = c * 2.6
    width = (n - 1) * gap + c * 3.2
    parts = [_block((width, 1.3, c * 3.0), (0, 0.05, 0), "breech", min(0.1, c * 0.6))]
    for b in range(n):
        x = (b - (n - 1) / 2) * gap
        # The barrel ends inside its muzzle device, never flush with its front face (coplanar faces flicker).
        parts.append(_tube(c, 0.5, length - 0.2, f"barrel_{b}"))
        parts[-1].data.transform(Matrix.Translation((x, 0, 0)))
        if c >= 0.2:  # a muzzle brake on the big guns, bored out
            brake = _block((c * 2.7, 0.5, c * 2.3), (x, length - 0.25, 0), f"brake_{b}", c * 0.3, paint="metal")
            bore = _tube(c * 0.72, length - 0.18, length + 0.2, "bore", segments=12)
            bore.data.transform(Matrix.Translation((x, 0, 0)))
            parts.append(finish.cut(brake, bore))
        else:
            parts.append(_tube(c * 1.35, length - 0.3, length, f"flash_hider_{b}", segments=8))
            parts[-1].data.transform(Matrix.Translation((x, 0, 0)))
    if c >= 0.3:  # recoil sleeve collars
        for r in range(3):
            parts.append(_tube(c * 1.28, 0.9 + r * 0.42, 1.08 + r * 0.42, f"collar_{r}"))
    return parts


def _beam(s):
    c, length, n = s["caliber"], s["length"], s["barrels"]
    w, h = 0.85 * c, 0.6 * c
    parts = [_block((w, length + 0.4, h), (0, (length - 0.6) / 2, 0), "body", min(0.08, h * 0.2)),
             _block((w * 0.8, length * 0.6, 0.1), (0, length * 0.4, h / 2 + 0.03), "cooling_rail", 0.02, paint="metal")]
    for b in range(n):
        x = (b - (n - 1) / 2) * w * 0.3
        parts.append(_tube(0.13 * c, length - 0.2, length, f"emitter_{b}", segments=10))
        parts[-1].data.transform(Matrix.Translation((x, 0, 0)))
        parts.append(_tube(0.09 * c, length - 0.05, length + 0.02, f"lens_{b}", segments=10, paint="glass"))
        parts[-1].data.transform(Matrix.Translation((x, 0, 0)))
    return parts


def _missile(s):
    c, length, tubes = s["caliber"], s["length"], s["barrels"]
    cols = (tubes + 1) // 2
    tube = 0.32 * c + 0.12
    w, h = cols * tube + 0.25, 2 * tube + 0.25
    # The launcher sits behind its mount (the tube mouths are at the mount), as the box placeholder did.
    parts = [_block((w, length, h), (0, -length / 2, 0), "launcher", 0.06),
             _block((0.45, 0.75, 0.9), (0, -length / 2, -h / 2 - 0.4), "pedestal", 0.05, paint="metal")]
    for i in range(tubes):
        x, z = (i % cols - (cols - 1) / 2) * tube, (i // cols - 0.5) * tube
        parts.append(_tube(tube * 0.38, -0.25, 0.05, f"tube_{i}", segments=8))
        parts[-1].data.transform(Matrix.Translation((x, 0, z)))
    if s["guided"]:  # guided racks point skyward
        tilt = Matrix.Rotation(0.18, 4, "X")
        for p in parts[:1] + parts[2:]:
            p.data.transform(Matrix.Translation((0, -length / 2, 0)) @ tilt @ Matrix.Translation((0, length / 2, 0)))
    return parts


def build(weapon_id):
    """Builds one weapon in the current scene. Returns (finished mesh objects, the Muzzle empty)."""
    s = specs()[weapon_id]
    parts = {"Projectile": _projectile, "Beam": _beam, "Missile": _missile}[s["kind"]](s)
    for p in parts:
        small = max(p.dimensions) < 0.5 or p.get("paint") in ("metal", "glass")
        finish.finish(p, bevel=0.0 if small else 0.012, wear_inset=0.0 if small else 0.04, bevel_segments=1)
        masks.bake(p)
        p["finish"] = "done"
    muzzle = bpy.data.objects.new("Muzzle", None)
    muzzle.empty_display_type = "SINGLE_ARROW"
    muzzle.location = (0, s["length"], 0)
    bpy.context.scene.collection.objects.link(muzzle)
    bpy.context.view_layer.update()
    return parts, muzzle


def export(weapon_id, path):
    """Writes assets/weapons/<id>.glb: the meshes and the Muzzle marker."""
    from mechkit import export as exporter
    rigmod.reset_scene()
    parts, muzzle = build(weapon_id)
    for i, p in enumerate(parts):
        p.name = f"{weapon_id}__{p.name}"
    return exporter.write_objects(parts + [muzzle], path)


def attach(rig):
    """Puts every loadout weapon on its mount as review-only parts (wpn_*, not exported with the chassis: the game
    loads the weapon models itself). Returns the objects per mount."""
    made = []
    for mount, m in zip(rig.mounts, rig.data["mounts"]):
        parts, muzzle = build(m["weapon"])
        bpy.data.objects.remove(muzzle)
        section = {"RightArm": "ArmRight", "LeftArm": "ArmLeft", "ChestLeft": "TorsoLeft", "ChestRight": "TorsoRight"}.get(
            m["hardpoint"], "TorsoLeft" if m["pos"][0] < 0 else "TorsoRight" if m["pos"][0] > 0 else "Torso")
        placed = []
        for p in parts:
            p.matrix_world = mount.matrix_world @ Matrix.Scale(rig.scale, 4)
            name = f"wpn_{m['index']}_{p.name}"
            part = rig.part(m["joint"], section, name, p)
            part["no_export"] = True
            rig.gimbal(part, m["index"])
            rig.asymmetric.add(name)
            placed.append(part)
        made.append(placed)
    return made
