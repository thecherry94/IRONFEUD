"""Armour plating: turns a solid mass into separate thick plates with seams between them, over the mass as inner body.

This is the look the genre's 3D models share: every body block is one big chamfered form, cut into a few panels, the
dark structure showing in the gaps. A blockout mass already is the big form; panelise() does the cutting.
"""
import bmesh
import bpy
from mathutils import Vector

from .finish import _apply_modifier

AXES = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}


def panelise(mass, gap=0.05, thickness=0.08, cuts=(), min_width=0.12, name=None, inward=False):
    """Returns a new object of armour plates covering `mass` (which is left untouched as the inner body).

    Each face of the mass becomes one plate, pulled in from the face's edges by gap/2 (so a seam of `gap` separates
    neighbours) and standing `thickness` proud of the surface. `cuts` are extra panel lines: (axis, coordinate) planes
    in the mass's own space that split every face they cross. Faces narrower than `min_width` get no plate: the inner
    body shows there (slivers, small corner triangles).
    """
    bm = bmesh.new()
    bm.from_mesh(mass.data)
    for axis, at in cuts:
        normal = AXES[axis]
        bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), dist=1e-5, plane_co=normal * at,
                               plane_no=normal)
    # A face's width: twice the area over the perimeter is its inradius for regular shapes, and close enough here.
    narrow = [f for f in bm.faces if 4.0 * f.calc_area() / max(1e-9, f.calc_perimeter()) - gap < min_width]
    if narrow:
        bmesh.ops.delete(bm, geom=narrow, context="FACES")
    keep = set(bm.faces)
    rims = bmesh.ops.inset_individual(bm, faces=list(bm.faces), thickness=gap / 2, use_even_offset=True)["faces"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context="FACES")
    dead = [f for f in bm.faces if f.calc_area() < 1e-4]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    mesh = bpy.data.meshes.new(name or mass.name + "_plates")
    bm.to_mesh(mesh)
    bm.free()
    plates = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.scene.collection.objects.link(plates)
    plates.matrix_world = mass.matrix_world.copy()
    mod = plates.modifiers.new("plate", "SOLIDIFY")
    mod.thickness = thickness
    # Outward from the mass's surface, or (inward) down into it: the plates' outer faces then lie where the mass's
    # surface was, so plating a blockout does not make it any bigger (the caller shrinks the mass by the thickness).
    mod.offset = -1.0 if inward else 1.0
    mod.use_even_offset = True
    mod.use_rim = True
    _apply_modifier(plates, mod)
    return plates
