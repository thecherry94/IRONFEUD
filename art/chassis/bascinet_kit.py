"""Shared masses for the Bascinet's gate-1 silhouette variants (a medium: about 10 m tall, a jumper with one hard-hitting
gun). Blockout only: grey masses that carry the outline; plates and detail come after the pick."""
import math

from mechkit import prims

from chassis import harrow_kit as kit

put = kit.put


def legs(rig, thigh=(1.5, 1.6), knee=(1.2, 0.9), shin_top=(1.15, 0.9), shin_bottom=(1.5, 1.5), foot_width=1.9, hip_radius=0.8,
         pelvis_width=None, pelvis_depth=2.0):
    kit.plantigrade_legs(rig, thigh=thigh, knee=knee, shin_top=shin_top, shin_bottom=shin_bottom, foot_width=foot_width,
                         hip_radius=hip_radius, hip_length=thigh[0] + 0.15)
    hip = abs(rig.child_offset("Pelvis", "LegRootL").x)
    kit.pelvis(rig, width=pelvis_width or max(1.2, 2 * hip - thigh[0] - 0.1), depth=pelvis_depth, height=1.4)


def arm(rig, side, upper=(0.85, 0.9), fore=(1.9, 1.0, 1.0), hand=False, ball=0.6, fore_at=(0.0, 0.0), name_fore="forearm"):
    """A shoulder ball, an upper arm down to the elbow drum, and a forearm block running forward from the elbow
    (fore = length, width, height; fore_at shifts it sideways and up in the elbow's frame). hand adds a fist."""
    section = "ArmLeft" if side == "L" else "ArmRight"
    sx = -1.0 if side == "L" else 1.0
    e = rig.child_offset("Shoulder" + side, "Elbow" + side)
    put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(ball, "shoulder"))
    drop = max(0.4, abs(e.z) - 0.25 - 0.5 * ball)
    put(rig, "Shoulder" + side, section, "upper_arm",
        prims.tapered_box((upper[0] * 0.9, upper[1] * 0.9), upper, drop, "upper", top_offset=(-e.x * 0.7, -e.y * 0.7), chamfer=0.08),
        at=(e.x, e.y, e.z + 0.25))
    put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(0.48, upper[0] + 0.3, 12, "elbow"))
    length, width, height = fore
    put(rig, "Elbow" + side, section, name_fore, prims.chamfer_box((width, length, height), 0.12, "forearm"),
        at=(sx * fore_at[0], 0.17 + length / 2, fore_at[1] + 0.013))
    if hand:
        put(rig, "Elbow" + side, section, "fist", prims.chamfer_box((0.9, 0.85, 0.9), 0.14, "fist"),
            at=(sx * fore_at[0], 0.15 + length + 0.35, fore_at[1]), paint="metal")
    for n in ("shoulder_ball", "upper_arm", "elbow_drum", name_fore, "fist"):
        rig.asymmetric.add(n)


def upright(obj):
    """Stands a drum (made along X) on its end, along Z."""
    from mathutils import Matrix
    obj.data.transform(Matrix.Rotation(math.pi / 2, 4, "Y"))
    return obj


def jet(rig, name, at, radius=0.45, length=1.6, section="Torso", tilt=0.0):
    """A jump jet: a casing with a nozzle under it."""
    put(rig, "Torso", section, name, upright(prims.drum(radius, length, 12, name)), at=at, rot=(tilt, 0, 0))
    put(rig, "Torso", section, name + "_nozzle", upright(prims.drum(radius * 0.8, 0.5, 10, name)),
        at=(at[0], at[1] - math.sin(tilt) * (length / 2 + 0.1), at[2] - length / 2 - 0.1), rot=(tilt, 0, 0), paint="metal")
    rig.asymmetric.update({name, name + "_nozzle"})


# ---------- Legs: one design per variant. Nothing here is Harrow's leg at another size. ----------
# Frames: the thigh hangs from the hip joint along -Z to the knee, the shin from the knee to the ankle; +Y is forward.
# The ground is at z = -h in the ankle's frame. Every joint carries something round; segments stop short of joints.

def _dims(rig):
    foot = rig.data["foot"]
    return (rig.child_offset("HipL", "KneeL").length, rig.child_offset("KneeL", "AnkleL").length, foot["toe"], foot["heel"],
            foot["ankleHeight"])


def _pelvis(rig, width, depth=2.0, height=1.4):
    kit.pelvis(rig, width=width, depth=depth, height=height)


def legs_greaved(rig):
    """A: a soldier's armoured leg. A ball hip, a round thigh column under a cuisse plate, a knee guard, a slim shin
    inside a greave that flares below the knee, a calf bulge, and a boot with a toe cap."""
    l1, l2, toe, heel, h = _dims(rig)
    both, P = kit.both, prims.profile_x
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(0.78, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: upright(prims.drum(0.62, l1 - 1.0, 8, "thigh")), at=(0, 0, -l1 / 2))
    both(rig, "HipL", "LegLeft", "cuisse",
         lambda: P([(0.3, -l1 + 0.85), (0.8, -l1 + 1.05), (0.92, -1.0), (0.55, -0.55), (0.3, -0.7)], 1.3, "cuisse", chamfer=0.07))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.5, 1.2, 12, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_guard",
         lambda: P([(0.35, -0.6), (0.95, -0.35), (1.02, 0.3), (0.62, 0.72), (0.35, 0.5)], 1.05, "guard", chamfer=0.07))
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.tapered_box((0.7, 0.7), (0.85, 0.9), l2 - 0.85, "shin", chamfer=0.07),
         at=(0, 0, -l2 + 0.35))
    both(rig, "KneeL", "LegLeft", "greave",
         lambda: P([(0.25, -l2 + 0.85), (0.7, -l2 + 0.95), (1.0, -1.15), (0.8, -0.7), (0.25, -0.8)], 1.3, "greave", chamfer=0.08))
    both(rig, "KneeL", "LegLeft", "calf",
         lambda: P([(-0.25, -0.75), (-0.95, -1.25), (-0.85, -l2 * 0.62), (-0.25, -l2 + 0.95)], 1.05, "calf", chamfer=0.08))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.5, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "sole", lambda: P([(-heel, -h), (toe, -h), (toe, -h + 0.24), (-heel, -h + 0.24)], 1.75, "sole", chamfer=0.05))
    both(rig, "AnkleL", "LegLeft", "boot",
         lambda: P([(-heel + 0.15, -h + 0.2), (toe - 0.85, -h + 0.2), (toe - 1.05, -h + 0.58), (0.5, -0.25), (-0.5, -0.25),
                    (-heel + 0.3, -h + 0.55)], 1.4, "boot", chamfer=0.07))
    both(rig, "AnkleL", "LegLeft", "toe_cap", lambda: prims.chamfer_box((1.8, 0.85, 0.42), 0.1, "cap"), at=(0, toe - 0.43, -h + 0.4))
    _pelvis(rig, 1.5)


def legs_strut(rig, pelvis=True):
    """B: landing gear. A thigh of two bare beams with the ram between them, a blade shin with a fin behind it, and a
    splayed foot: two long toes and a heel spur. Light, open, made to take a landing. The frame parts end in _core:
    they are what is left of the leg when its armour is shot away."""
    l1, l2, toe, heel, h = _dims(rig)
    both, P = kit.both, prims.profile_x
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(0.58, 1.25, 12, "hip"), paint="metal")
    for n, x in (("a", -0.42), ("b", 0.42)):
        both(rig, "HipL", "LegLeft", f"thigh_{n}_core", lambda: prims.chamfer_box((0.3, 0.55, l1 - 0.7), 0.06, "beam"), at=(x, 0, -l1 / 2),
             paint="metal")
    both(rig, "HipL", "LegLeft", "ram_core", lambda: upright(prims.drum(0.2, l1 - 1.3, 8, "ram")), at=(0, -0.05, -l1 / 2 + 0.15), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.5, 1.3, 12, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin_core",
         lambda: P([(0.3, -0.4), (0.22, -l2 + 0.32), (-0.18, -l2 + 0.3), (-0.4, -l2 * 0.55), (-0.3, -0.4)], 0.5, "blade", chamfer=0.07),
         paint="metal")
    both(rig, "KneeL", "LegLeft", "shin_fin",
         lambda: P([(-0.3, -0.7), (-1.05, -1.3), (-0.95, -l2 * 0.5), (-0.35, -l2 * 0.72)], 0.32, "fin", chamfer=0.05))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.42, "ankle"), paint="metal")
    for n, x in (("out", -0.55), ("in", 0.5)):
        both(rig, "AnkleL", "LegLeft", f"toe_{n}_core",
             lambda: P([(0.1, -0.34), (toe - 0.25, -h), (toe, -h), (toe, -h + 0.2), (0.45, -0.08), (0.1, -0.1)], 0.48, "toe", chamfer=0.05),
             at=(x, 0, 0), paint="metal")
    both(rig, "AnkleL", "LegLeft", "heel_core",
         lambda: P([(0.2, -0.3), (-heel + 0.3, -h), (-heel, -h), (-heel, -h + 0.2), (0.0, 0.1), (0.2, 0.05)], 0.5, "spur", chamfer=0.05),
         paint="metal")
    if pelvis:
        _pelvis(rig, 1.3, depth=1.7, height=1.2)


def legs_pillar(rig):
    """C: pillars. A block thigh under a hanging skirt plate, a knee drum as wide as the leg, a shin that widens all
    the way down, and a hoof: a thick slab with a bumper across the toe."""
    l1, l2, toe, heel, h = _dims(rig)
    both, P = kit.both, prims.profile_x
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(1.0, 1.9, 14, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.chamfer_box((1.75, 1.7, l1 - 1.5), 0.16, "thigh"), at=(0, 0.15, -l1 / 2 - 0.05))
    both(rig, "HipL", "LegLeft", "skirt",
         lambda: P([(-0.95, -2.1), (0.95, -2.3), (1.1, -0.2), (0.6, 0.55), (-0.7, 0.55), (-1.05, -0.3)], 0.32, "skirt", chamfer=0.08),
         at=(-1.05, 0.1, 0))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.88, 2.0, 14, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.tapered_box((2.0, 2.05), (1.5, 1.3), l2 - 1.3, "shin", chamfer=0.16),
         at=(0, 0, -l2 + 0.55))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.72, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "hoof",
         lambda: P([(-heel, -h), (toe, -h), (toe, -h + 0.5), (toe - 0.55, -h + 0.74), (-heel + 0.2, -h + 0.74), (-heel, -h + 0.42)], 2.3, "hoof",
                   chamfer=0.1))
    both(rig, "AnkleL", "LegLeft", "bumper", lambda: prims.chamfer_box((2.5, 0.4, 0.46), 0.08, "bumper"), at=(0, toe + 0.08, -h + 0.27),
         paint="metal")
    _pelvis(rig, 1.9, depth=2.4, height=1.6)


def legs_bell(rig):
    """D: jets in the calves. A slim thigh, then a calf that is a round jet casing with its nozzle at the back, a strut
    down the front of it, and a foot of separate pads: toe, heel and an outrigger either side."""
    l1, l2, toe, heel, h = _dims(rig)
    both, P = kit.both, prims.profile_x
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(0.7, 1.35, 12, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.tapered_box((0.8, 0.85), (1.15, 1.25), l1 - 1.25, "thigh", chamfer=0.09),
         at=(0, 0, -l1 + 0.6))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.58, 1.25, 12, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "calf_jet", lambda: upright(prims.drum(0.98, l2 - 1.55, 12, "calf")), at=(0, -0.3, -l2 / 2 - 0.2))
    both(rig, "KneeL", "LegLeft", "calf_nozzle", lambda: upright(prims.drum(0.62, 0.5, 10, "nozzle")), at=(0, -0.55, -l2 + 0.72),
         paint="metal")
    both(rig, "KneeL", "LegLeft", "shin_strut", lambda: prims.chamfer_box((0.62, 0.7, l2 - 0.6), 0.08, "strut"), at=(0, 0.4, -l2 / 2 - 0.05))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.5, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "foot_spine",
         lambda: P([(-heel + 0.5, -h + 0.33), (toe - 0.5, -h + 0.33), (0.45, -0.2), (-0.25, -0.2)], 0.62, "spine", chamfer=0.06))
    both(rig, "AnkleL", "LegLeft", "toe_pad", lambda: prims.chamfer_box((1.35, 1.15, 0.42), 0.08, "pad"), at=(0, toe - 0.58, -h + 0.21))
    both(rig, "AnkleL", "LegLeft", "heel_pad", lambda: prims.chamfer_box((1.15, 0.85, 0.42), 0.08, "pad"), at=(0, -heel + 0.43, -h + 0.21))
    for n, x in (("out", -0.85), ("in", 0.85)):
        both(rig, "AnkleL", "LegLeft", "outrigger_" + n,
             lambda: P([(-0.3, -0.3), (0.35, -h), (0.75, -h), (0.75, -h + 0.3), (0.3, -0.1), (-0.3, -0.05)], 0.5, "rigger", chamfer=0.05),
             at=(x, 0, 0), rot=(0, 0, math.pi / 2 if x < 0 else -math.pi / 2))
    _pelvis(rig, 1.6)
