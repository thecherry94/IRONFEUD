"""Hard-surface primitives. Each returns a new mesh object at the origin; place it, then hand it to Rig.part.

Kept deliberately small: a primitive is added when a chassis needs it, with a test.
"""
import math

import bmesh
import bpy
from mathutils import Vector


def _object(name, bm):
    mesh = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def chamfer_box(size, chamfer, name):
    """A box of the given size (x, y, z), centred, with every edge cut at 45 degrees by `chamfer` (0 = plain box)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if chamfer > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=chamfer, offset_type="OFFSET", segments=1, affect="EDGES",
                        clamp_overlap=True)
    return _object(name, bm)


def plate(profile, thickness, name):
    """An armour plate: a polygon outline of (x, z) points extruded to `thickness` along Y, centred on Y."""
    bm = bmesh.new()
    verts = [bm.verts.new((x, -thickness / 2, z)) for x, z in profile]
    face = bm.faces.new(verts)
    extruded = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, verts=[e for e in extruded["geom"] if isinstance(e, bmesh.types.BMVert)], vec=(0, thickness, 0))
    return _object(name, bm)


def drum(radius, length, segments, name):
    """A cylinder lying along X, centred: a joint drum on a hinge axis."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=length)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=__import__("mathutils").Matrix.Rotation(math.pi / 2, 3, "Y"))
    return _object(name, bm)
