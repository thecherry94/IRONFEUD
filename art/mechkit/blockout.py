"""Plain blocks on every joint, sized from the rig data alone: the pipeline's stand-in model for any chassis."""
import bmesh
import bpy
from mathutils import Vector

from . import rig as rigmod


def box(name, lo, hi):
    """An axis-aligned box mesh object between two corners, at the origin of whatever frame it is used in."""
    lo, hi = Vector(lo), Vector(hi)
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    size = Vector((abs(hi.x - lo.x), abs(hi.y - lo.y), abs(hi.z - lo.z)))
    centre = (lo + hi) / 2
    for v in bm.verts:
        v.co = Vector((v.co.x * size.x, v.co.y * size.y, v.co.z * size.z)) + centre
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def _segment(rig, joint, child, section, name, thickness):
    """A box from a joint down to its child joint, in the joint's frame (segments hang along local -Z)."""
    end = rig.child_offset(joint, child)
    t = thickness / 2
    lo = Vector((min(0, end.x) - t, min(0, end.y) - t, min(0, end.z)))
    hi = Vector((max(0, end.x) + t, max(0, end.y) + t, max(0, end.z)))
    return rig.part(joint, section, name, box(name, lo, hi), space="local")


def build_blocks(rig):
    d = rig.data
    s = rig.scale
    digi = d["legs"] == "digitigrade"
    foot = d["foot"]
    hip_x = abs(rig.child_offset("Pelvis", "LegRootL").x)
    shoulder = rig.child_offset("Torso", "ShoulderL")
    head = rig.child_offset("Torso", "Head")
    thigh = rig.child_offset("HipL", "KneeL").length
    limb = 0.3 * thigh

    rig.part("Pelvis", "None", "pelvis", box("pelvis", (-hip_x, -0.6 * s, -0.5 * s), (hip_x, 0.6 * s, 0.5 * s)), space="local")
    # Every block must touch the rest (validate's "connected" check): the ring reaches up into the torso blocks.
    waist = rig.child_offset("TorsoBase", "Torso").z
    rig.part("TorsoBase", "None", "twist_ring", box("ring", (-0.7 * s, -0.7 * s, -0.15 * s), (0.7 * s, 0.7 * s, waist + 0.1 * s)), space="local")

    for side in ("L", "R"):
        leg = rigmod.side_section("Leg", side)
        _segment(rig, "Hip" + side, "Knee" + side, leg, "thigh", limb)
        if digi:
            _segment(rig, "Knee" + side, "Hock" + side, leg, "shin", 0.85 * limb)
            _segment(rig, "Hock" + side, "Ankle" + side, leg, "cannon_bone", 0.7 * limb)
        else:
            _segment(rig, "Knee" + side, "Ankle" + side, leg, "shin", 0.85 * limb)
        w = 0.3 * foot["toe"]
        rig.part("Ankle" + side, leg, "foot",
                 box("foot", (-w, -foot["heel"], -foot["ankleHeight"]), (w, foot["toe"], 0.1 * s)), space="local")

        arm = rigmod.side_section("Arm", side)
        _segment(rig, "Shoulder" + side, "Elbow" + side, arm, "upper_arm", 0.8 * limb)
        rig.part("Shoulder" + side, arm, "shoulder",
                 box("shoulder", (-0.9 * limb, -0.4 * limb, -0.4 * limb), (0.9 * limb, 0.4 * limb, 0.4 * limb)), space="local")
        reach = max((abs(m["pos"][2]) for m in d["mounts"] if m["joint"].startswith("Elbow")), default=1.6 * s)
        rig.part("Elbow" + side, arm, "forearm",
                 box("forearm", (-0.45 * limb, -0.4 * limb, -0.45 * limb), (0.45 * limb, reach, 0.45 * limb)), space="local")

    # The torso as the three blocks of the damage model: a centre and a side torso either side, up to the shoulders.
    inner = abs(shoulder.x) - 0.75 * limb  # clear of the arm block when the arms swing to their yaw limit
    centre = 0.45 * inner
    top = max(shoulder.z, 0.8 * s) + 0.4 * s
    depth = 0.9 * s
    rig.part("Torso", "Torso", "centre", box("centre", (-centre, -depth, -0.2 * s), (centre, depth, top)), space="local")
    rig.part("Torso", "TorsoLeft", "side", box("side_l", (-inner, -0.85 * depth, 0), (-centre, 0.85 * depth, top)), space="local")
    rig.part("Torso", "TorsoRight", "side", box("side_r", (centre, -0.85 * depth, 0), (inner, 0.85 * depth, top)), space="local")
    rig.part("Head", "Cockpit", "cockpit", box("cockpit", (-0.35 * s, -0.4 * s, -0.3 * s), (0.35 * s, 0.5 * s, 0.3 * s)), space="local")
    # A neck block from the chest to wherever this body carries its cockpit, so the cockpit never floats.
    lo = Vector((min(-0.3 * s, head.x - 0.3 * s), min(0.0, head.y - 0.2 * s), min(0.5 * s, head.z - 0.3 * s)))
    hi = Vector((max(0.3 * s, head.x + 0.3 * s), max(0.3 * s, head.y), max(top, head.z)))
    rig.part("Torso", "Torso", "neck", box("neck", lo, hi), space="local")
    rig.allow_clip.add(frozenset(("Head__Cockpit__cockpit", "Torso__Torso__neck")))
    # The cockpit block is sunk into the centre torso and nods with the aim: by design.
    rig.allow_clip.add(frozenset(("Head__Cockpit__cockpit", "Torso__Torso__centre")))
    return rig
