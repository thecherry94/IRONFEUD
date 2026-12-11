"""Small parts that give a big machine its scale: vents, bolts, lamps, antennas, rails, and the pistons at its joints.

Each returns new mesh object(s) at the origin, already marked with their paint region; place them and register them
with Rig.part like any other part (they must touch the hull: see validate's "connected" check). Flat things face +Y:
x is their width, z their height, y their depth off the surface.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

from . import masks
from . import rig as rigmod


def _box(bm, size, at=(0, 0, 0), rot=None):
    made = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    m = Matrix.Translation(at) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    bmesh.ops.transform(bm, verts=made, matrix=m)
    return made


def _cylinder(bm, radius, length, segments, at=(0, 0, 0), axis="y"):
    made = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=length)["verts"]
    rot = {"z": Matrix.Identity(4), "y": Matrix.Rotation(math.pi / 2, 4, "X"), "x": Matrix.Rotation(math.pi / 2, 4, "Y")}[axis]
    bmesh.ops.transform(bm, verts=made, matrix=Matrix.Translation(at) @ rot)
    return made


def _object(name, bm, paint):
    mesh = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    masks.paint(obj, paint)
    obj["finish"] = "plain"  # too small for bevels and wear insets
    return obj


def vent(width, height, slats=5, depth=0.12, name="vent"):
    """A louvred vent: a frame, a dark back and angled slats."""
    bm = bmesh.new()
    t = min(0.07, width / 8, height / 6)
    _box(bm, (width, depth * 0.3, height), (0, -depth * 0.35, 0))                 # back
    for sx in (-1, 1):
        _box(bm, (t, depth, height), (sx * (width - t) / 2, 0, 0))                # side bars
    for sz in (-1, 1):
        _box(bm, (width, depth, t), (0, 0, sz * (height - t) / 2))                # top and bottom bars
    tilt = Matrix.Rotation(math.radians(35), 4, "X")
    span = height - 2 * t
    for i in range(slats):
        z = -span / 2 + span * (i + 0.5) / slats
        _box(bm, (width - 2 * t, depth * 0.7, span / slats * 0.35), (0, depth * 0.1, z), tilt)
    obj = _object(name, bm, "metal")
    # Fit the declared size exactly (tilted slats would otherwise poke past the frame).
    cs = [v.co for v in obj.data.vertices]
    for v in obj.data.vertices:
        v.co.y = max(-depth / 2, min(depth / 2, v.co.y))
    return obj


def bolt_row(count, spacing, radius=0.04, name="bolts"):
    """A row of bolt heads along X."""
    bm = bmesh.new()
    for i in range(count):
        _cylinder(bm, radius, radius * 0.8, 6, at=((i - (count - 1) / 2) * spacing, 0, 0))
    return _object(name, bm, "metal")


def lamp(radius, name="lamp"):
    """A lamp: a metal rim and a glass lens. Returns (rim, lens)."""
    bm = bmesh.new()
    _cylinder(bm, radius, radius * 0.6, 12)
    rim = _object(name + "_rim", bm, "metal")
    bm = bmesh.new()
    _cylinder(bm, radius * 0.75, radius * 0.3, 12, at=(0, radius * 0.25, 0))
    lens = _object(name + "_lens", bm, "glass")
    return rim, lens


def antenna(height, name="antenna"):
    """A whip antenna on a short base, standing along +Z from the origin."""
    bm = bmesh.new()
    _cylinder(bm, 0.07, 0.25, 8, at=(0, 0, 0.125), axis="z")
    _cylinder(bm, 0.02, height - 0.25, 5, at=(0, 0, 0.25 + (height - 0.25) / 2), axis="z")
    return _object(name, bm, "metal")


def rail(length, standoff=0.12, name="rail"):
    """A grab rail along X, standing `standoff` off the surface on two posts (crew scale: it makes the hull big)."""
    bm = bmesh.new()
    r = 0.03
    _cylinder(bm, r, length, 6, at=(0, standoff - r, 0), axis="x")
    for sx in (-1, 1):
        _cylinder(bm, r, standoff, 6, at=(sx * (length / 2 - 0.08), (standoff - r) / 2, 0), axis="y")
    return _object(name, bm, "metal")


def decal(rig, name, joint, at, normal, size, up=(0, 0, 1)):
    """A spot for a painted marking (the unit number): an exported anchor, no mesh. `at` and `normal` (pointing out of
    the surface) are in the joint's frame; `size` is the marking's height in metres. The anchor's +Y is the normal and
    its +Z the marking's up, so the game can project the marking onto whatever surface is there."""
    y = Vector(normal).normalized()
    z = Vector(up) - Vector(up).dot(y) * y
    z = z.normalized() if z.length > 1e-4 else Vector((0, 1, 0))
    x = y.cross(z)
    e = bpy.data.objects.new(f"Decal__{name}", None)
    e.empty_display_type = "SINGLE_ARROW"
    bpy.context.scene.collection.objects.link(e)
    e.parent = rig.joints[joint]
    e.matrix_parent_inverse = Matrix.Identity(4)
    basis = Matrix((x, y, z)).transposed().to_4x4()
    e.matrix_basis = Matrix.Translation(at) @ basis @ Matrix.Scale(size, 4)
    rig.extras.append(e)
    return e


def cables(count, length, spread, seed=0, paint="metal", name="cables"):
    """A bundle of severed cables: they leave the surface (the x-z plane at the origin, facing +Y) within `spread`
    metres across, and hang down -Z up to `length`, each a little different. For wreck parts: what shows once the
    armour over them is gone."""
    import random
    rnd = random.Random(seed)
    bm = bmesh.new()
    sides = 5
    for _ in range(count):
        x, z = (rnd.random() - 0.5) * spread, (rnd.random() - 0.5) * 0.4 * spread
        out, drop, radius = 0.15 + 0.25 * rnd.random(), length * (0.4 + 0.6 * rnd.random()), 0.035 + 0.02 * rnd.random()
        sway = Vector(((rnd.random() - 0.5) * 0.5, (rnd.random() - 0.3) * 0.4, 0))
        path = [Vector((x, -0.08, z)), Vector((x, out, z)), Vector((x, out + 0.06, z - 0.5 * drop)) + 0.4 * sway,
                Vector((x, out, z - drop)) + sway]
        rings = []
        for i, p in enumerate(path):
            tangent = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            side = tangent.cross(Vector((1, 0, 0)))
            side = side.normalized() if side.length > 1e-3 else Vector((0, 0, 1))
            up = side.cross(tangent).normalized()
            rings.append([bm.verts.new(p + radius * (math.cos(a) * side + math.sin(a) * up))
                          for a in (2 * math.pi * k / sides for k in range(sides))])
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    return _object(name, bm, paint)


def piston(rig, name, joint_a, at_a, joint_b, at_b, outer_radius=0.14, rod_radius=0.08):
    """A hydraulic ram between two joints. It has no mesh here: the two anchors are exported and the game stretches a
    cylinder and a rod between them every frame (MechRig.AddPiston), so the ram follows the motion. Positions are in
    each joint's frame."""
    ends = []
    for end, joint, at in (("A", joint_a, at_a), ("B", joint_b, at_b)):
        e = bpy.data.objects.new(f"Piston__{name}__{end}", None)
        e.empty_display_type = "SPHERE"
        e.empty_display_size = outer_radius
        bpy.context.scene.collection.objects.link(e)
        e.parent = rig.joints[joint]
        e.matrix_parent_inverse = rigmod.IDENTITY
        e.location = at
        ends.append(e)
    bpy.context.view_layer.update()
    span = (ends[0].matrix_world.translation - ends[1].matrix_world.translation).length
    for e in ends:
        e["outer_radius"] = outer_radius
        e["rod_radius"] = rod_radius
        e["outer_length"] = span * 0.6
        rig.extras.append(e)
    return ends[0], ends[1]
