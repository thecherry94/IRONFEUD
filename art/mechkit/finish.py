"""Finishing a part for the game: boolean cuts, a micro-bevel, cleanup, triangles, weighted normals, mirroring.

The micro-bevel with face-weighted normals is what makes a hard-surface part catch light on its edges while its big
faces stay flat. Bevels after booleans leave slivers, so cleanup runs before and after.
"""
import math

import bmesh
import bpy

from . import rig as rigmod

SHARP = math.radians(30)  # edges sharper than this get the bevel


def _clean(bm):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
    dead = [f for f in bm.faces if f.calc_area() < 1e-9]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")


def _apply_modifier(obj, modifier):
    """Applies the object's modifiers by replacing its mesh with the evaluated one (works headless)."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    new = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph), preserve_all_data_layers=True, depsgraph=depsgraph)
    old = obj.data
    obj.modifiers.remove(modifier)
    obj.data = new
    new.name = old.name
    bpy.data.meshes.remove(old)


def cut(obj, cutter):
    """Subtracts `cutter` from `obj` (vents, bores, slots) and deletes the cutter. Both in the same space."""
    mod = obj.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter
    _apply_modifier(obj, mod)
    bpy.data.objects.remove(cutter)
    return obj


def finish(obj, bevel=0.015, wear_inset=0.0, bevel_segments=2):
    """Micro-bevel on sharp edges, cleanup, triangulate, face-weighted normals. Run once per part.

    wear_inset > 0 insets every face big enough by that width, which gives the paint masks (masks.bake) vertices
    inside the faces: edge wear can then fade from the edge instead of covering the whole face.
    """
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    _clean(bm)
    if bevel > 0:
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > SHARP]
        if edges:
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type="OFFSET", segments=bevel_segments, profile=0.7, affect="EDGES",
                            clamp_overlap=True)
        _clean(bm)
    if wear_inset > 0:
        big = [f for f in bm.faces if f.calc_area() > (5 * wear_inset) ** 2 and min(e.calc_length() for e in f.edges) > 2.5 * wear_inset]
        if big:
            bmesh.ops.inset_individual(bm, faces=big, thickness=wear_inset, use_even_offset=True)
        _clean(bm)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    _clean(bm)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mod = obj.modifiers.new("weighted_normals", "WEIGHTED_NORMAL")
    mod.mode = "FACE_AREA"
    mod.weight = 100
    mod.keep_sharp = False
    _apply_modifier(obj, mod)
    return obj


def mirror_x(rig, part):
    """The right-side twin of a left-side part: same mesh mirrored in the joint's frame, on the matching R joint."""
    joint, section, name = part.name.split("__")[:3]
    wreck = part.name.endswith("__wreck")
    if not joint.endswith("L"):
        raise ValueError(f"mirror_x wants a part on a left joint, got '{part.name}'")
    twin_joint = joint[:-1] + "R"
    twin_section = section.replace("Left", "Right")
    mesh = part.data.copy()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    for v in bm.verts:
        v.co.x = -v.co.x
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    if mesh.has_custom_normals:
        normals = [(-cn.vector.x, cn.vector.y, cn.vector.z) for cn in part.data.corner_normals]
        # reverse_faces reverses each face's loop order; rebuild the normals in the new order.
        fixed = [None] * len(mesh.loops)
        for src, dst in zip(part.data.polygons, mesh.polygons):
            src_loops = list(src.loop_indices)
            dst_loops = list(dst.loop_indices)
            by_vert = {part.data.loops[i].vertex_index: normals[i] for i in src_loops}
            for i in dst_loops:
                fixed[i] = by_vert[mesh.loops[i].vertex_index]
        mesh.normals_split_custom_set(fixed)
    obj = bpy.data.objects.new("twin", mesh)
    for key in ("paint", "finish"):
        if key in part:
            obj[key] = part[key]
    bpy.context.scene.collection.objects.link(obj)
    return rig.part(twin_joint, twin_section, name, obj, wreck=wreck, space="local")
