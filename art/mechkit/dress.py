"""Dresses a blockout by rule, so a reshaped chassis gets its armour, damage parts and marking spots without anyone
placing them by hand (the designs are provisional and will be reworked).

From the grey masses a chassis script registers:

- every painted mass becomes a dark inner body (<name>_core) under separate armour plates (plate_<name>);
- every bare-metal part is frame (<name>_frame, unless its name already says so): it stays when its section is lost;
- wreck parts: a stump at each shoulder, severed cable bundles on the biggest block of every side torso, arm root,
  thigh and shin, a burnt twin for the cockpit glass;
- a unit-number spot on the outer face of the biggest block of each side torso.

Names follow the game's rule for what a lost section keeps (SectionVisibility.Structural).
"""
import math
import re

import bpy
from mathutils import Vector

from . import armour, greebles, masks, prims

STRUCTURAL = ("_core", "_drum", "_ball", "_neck", "_ring", "_frame")
PART = re.compile(r"^([A-Za-z]+)__([A-Za-z]+)__([a-z0-9_]+?)(__wreck)?$")
MIN_PLATED = 0.7     # a mass needs a side this long (m) to be worth plating
THICKNESS = 0.07     # plate thickness (m); the plates sit inside the blockout's outline


def _outward(obj):
    """Faces out again: a boolean cut can leave a mesh inside out."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.faces and bm.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def _shrink(obj, by):
    """Pulls a mass's surface in along its normals: it becomes the inner body under plates that keep its old outline.
    Returns False, leaving the mass alone, where that would turn it inside out (thin lips left by a joint cut)."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)  # a boolean cut can leave them facing in
    bm.normal_update()
    before = bm.calc_volume(signed=True)
    for v in bm.verts:
        v.co -= v.normal * by
    bm.normal_update()
    after = bm.calc_volume(signed=True)
    ok = before > 0 and after > 0.35 * before
    if ok:
        bm.to_mesh(obj.data)
        obj.data.update()
    bm.free()
    return ok


def _bounds(obj):
    cs = [Vector(c) for c in obj.bound_box]
    return (Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs))),
            Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs))))


def _rename(rig, obj, new_short, also=()):
    """Renames a registered part, keeping the allow-clip and asymmetric lists in step. `also` are further part names
    (short) that inherit the old part's entries (the plates of a mass)."""
    m = PART.match(obj.name)
    joint, section, old_short = m.group(1), m.group(2), m.group(3)
    old_full = obj.name
    obj.name = f"{joint}__{section}__{new_short}"
    obj.data.name = obj.name
    heirs = [obj.name] + [f"{joint}__{section}__{a}" for a in also]
    for pair in list(rig.allow_clip):
        if old_full in pair:
            other = next(iter(pair - {old_full}), old_full)
            rig.allow_clip.discard(pair)
            for h in heirs:
                rig.allow_clip.add(frozenset((h, other)))
    if old_short in rig.asymmetric:
        rig.asymmetric.update({new_short, *also})
    return heirs


ROUND = ("ball", "drum", "trunnion", "pivot", "knuckle")
MOVING = ("Hip", "Knee", "Hock", "Ankle", "Shoulder", "Elbow")


def _is_round(name):
    return any(k in name for k in ROUND)


def clear_joints(rig):
    """Carves a round clearance about every moving joint out of whatever reaches into it.

    A limb segment that runs right up to a joint cuts into its neighbour as soon as the joint turns. Around each hip,
    knee, hock, ankle, shoulder and elbow there is a ball of space that belongs to the joint's own round part (its
    ball, drum or trunnion); every other part on that joint and on the joint above it gives way to that ball. The
    radius is the round part's, so the cut ends sit flush on it.
    """
    from . import finish
    rig.apply_pose("stand")
    for base in MOVING:
        for side in ("L", "R"):
            jname = base + side
            joint = rig.joints.get(jname)
            if joint is None:
                continue
            mine = [p for p in rig.parts if p.parent is joint and not p.name.endswith("__wreck")]
            radius = 0.0
            for p in mine:
                m = PART.match(p.name)
                if m and _is_round(m.group(3)):
                    lo, hi = _bounds(p)
                    dims = sorted(hi - lo)
                    if abs((lo + hi).length) < 0.6 * dims[1]:  # it sits on the joint, not somewhere along the bone
                        radius = max(radius, 0.5 * dims[1])
            if radius <= 0.0:
                continue
            above = joint.parent
            while above is not None and not any(p.parent is above for p in rig.parts):
                above = above.parent  # leg roots carry nothing: the pelvis is the part-bearing joint above a hip
            centre = joint.matrix_world.translation
            for p in list(rig.parts):
                m = PART.match(p.name)
                if not m or m.group(4) or (p.parent is not joint and p.parent is not above):
                    continue
                name = m.group(3)
                if _is_round(name) or name.startswith("wpn_") or p.get("finish") == "done" or p.get("paint") == "glass":
                    continue
                lo, hi = _bounds(p)
                local = p.matrix_world.inverted() @ centre
                reach = radius * 0.97
                if any(local[i] < lo[i] - reach or local[i] > hi[i] + reach for i in range(3)):
                    continue  # nowhere near the joint
                # World-aligned: the left and the right limb come out alike to within a facet (the symmetry check allows
                # for that). A cutter turned exactly like the joint's own ball left faces coincident with it.
                cutter = prims.ball(reach, "clear", subdivisions=2)  # the same facets as the joints' own balls
                cutter.matrix_world.translation = centre
                bpy.context.view_layer.update()
                before = len(p.data.polygons)
                finish.cut(p, cutter)
                _outward(p)
                if len(p.data.polygons) == 0:
                    raise ValueError(f"'{p.name}' lies entirely inside the joint ball of {jname}: nothing is left of it")


def plates(rig):
    """Painted masses get plates; bare metal is marked as frame."""
    for obj in list(rig.parts):
        m = PART.match(obj.name)
        if not m or m.group(4):
            continue
        joint, section, name = m.group(1), m.group(2), m.group(3)
        paint = obj.get("paint", "base")
        if name.startswith(("wpn_", "plate_")) or obj.get("finish") == "done" or "antenna" in name or paint == "glass":
            continue
        if paint == "metal":
            if not name.endswith(STRUCTURAL):
                _rename(rig, obj, name + "_frame")
            continue
        if name.endswith(STRUCTURAL) or section == "Cockpit":
            continue
        lo, hi = _bounds(obj)
        if max(hi - lo) < MIN_PLATED or min(hi - lo) < 6 * THICKNESS:
            continue  # too small, or too thin to hold an inner body under plates
        skin = armour.panelise(obj, gap=0.05, thickness=THICKNESS, inward=True)
        if skin is None or len(skin.data.polygons) == 0 or not _shrink(obj, THICKNESS):
            if skin is not None:
                bpy.data.objects.remove(skin)
            continue  # stays a plain painted mass
        from mathutils import Matrix
        skin.matrix_world = Matrix.Identity(4)  # its mesh is already in the joint's frame, like the mass it covers
        masks.paint(skin, paint)
        heirs = _rename(rig, obj, name + "_core", also=("plate_" + name,))
        masks.paint(obj, "metal")
        obj["finish"] = "plain"
        rig.part(joint, section, "plate_" + name, skin, space="local")
        rig.allow_clip.add(frozenset(heirs[:2]))


def _biggest(rig, joint, section):
    best = None
    for obj in rig.parts:
        m = PART.match(obj.name)
        if not m or m.group(4) or m.group(1) != joint or m.group(2) != section or m.group(3).startswith(("wpn_", "plate_")):
            continue
        lo, hi = _bounds(obj)
        size = min(hi - lo)
        if best is None or size > best[0]:
            best = (size, lo, hi)
    return best


def wreck(rig, seed=0):
    """Stumps, cable bundles and a burnt canopy: what shows once a section is gone."""
    def wires(joint, section, name, at, rot, count, length, spread, k):
        for i, paint in enumerate(("pattern", "metal")):
            bundle = greebles.cables(max(2, count - i), length, spread, seed=seed * 100 + k * 2 + i, paint=paint)
            bundle.location, bundle.rotation_euler = at, rot
            rig.part(joint, section, f"{name}_{'ab'[i]}", bundle, wreck=True, space="local")
            rig.asymmetric.add(f"{name}_{'ab'[i]}")

    k = 0
    for side, sx in (("L", -1), ("R", 1)):
        arm, torso, leg = ("ArmLeft", "TorsoLeft", "LegLeft") if side == "L" else ("ArmRight", "TorsoRight", "LegRight")
        outward = (0, 0, -sx * math.pi / 2)
        sh = rig.child_offset("Torso", "Shoulder" + side)
        root = _biggest(rig, "Shoulder" + side, arm)
        r = max(0.3, 0.5 * (root[0] if root else 0.8))
        stump = prims.drum(r, 0.5, 10, "stump")
        masks.paint(stump, "metal")
        stump["finish"] = "plain"
        stump.location = (sh.x - sx * 0.2, sh.y, sh.z)
        rig.part("Torso", arm, f"stump_{side.lower()}", stump, wreck=True, space="local")
        wires("Torso", arm, f"wires_arm_{side.lower()}", (sh.x, sh.y, sh.z + 0.1), outward, 4, 1.6 * r + 0.4, 1.2 * r, k); k += 1
        block = _biggest(rig, "Torso", torso)
        if block:
            _, lo, hi = block
            mid = (lo + hi) / 2
            span = hi - lo
            wires("Torso", torso, f"wires_front_{side.lower()}", (mid.x, hi.y, mid.z + 0.2 * span.z), (0, 0, 0), 5, 0.45 * span.z + 0.3, 0.6 * span.x, k); k += 1
            wires("Torso", torso, f"wires_flank_{side.lower()}", (hi.x if sx > 0 else lo.x, mid.y, mid.z + 0.2 * span.z), outward, 4, 0.4 * span.z + 0.3,
                  0.5 * span.y, k); k += 1
        for joint, name in (("Hip" + side, "wires_thigh"), ("Knee" + side, "wires_shin")):
            block = _biggest(rig, joint, leg)
            if block:
                _, lo, hi = block
                mid = (lo + hi) / 2
                span = hi - lo
                wires(joint, leg, name, (mid.x, hi.y, mid.z + 0.25 * span.z), (0, 0, 0), 3, 0.35 * span.z + 0.2, 0.7 * span.x, k); k += 1
    for obj in list(rig.parts):
        m = PART.match(obj.name)
        if m and not m.group(4) and m.group(2) == "Cockpit" and obj.get("paint") == "glass":
            twin = obj.copy()
            twin.data = obj.data.copy()
            bpy.context.scene.collection.objects.link(twin)
            masks.paint(twin, "metal")
            twin["finish"] = "plain"
            twin.parent = None
            rig.part(m.group(1), "Cockpit", m.group(3), twin, wreck=True, space="local")


def markings(rig):
    """A unit-number spot on the outer face of the biggest block of each side torso."""
    for side, sx, torso in (("l", -1, "TorsoLeft"), ("r", 1, "TorsoRight")):
        block = _biggest(rig, "Torso", torso)
        if not block:
            continue
        _, lo, hi = block
        mid = (lo + hi) / 2
        span = hi - lo
        size = max(0.45, min(1.2, 0.4 * min(span.y, span.z)))
        greebles.decal(rig, f"flank_{side}", "Torso", ((hi.x if sx > 0 else lo.x), mid.y, mid.z + 0.1 * span.z), (sx, 0, 0), size)


def apply(rig, seed=0):
    clear_joints(rig)
    markings(rig)
    wreck(rig, seed)
    plates(rig)
