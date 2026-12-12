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
