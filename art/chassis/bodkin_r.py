"""Bodkin, roster blockout: an egg on tall bird legs. An upright ovoid body with one large round port in its front and
a thruster stinger at its tail; mismatched arms: the right is one oversized gun, the left a thin arm with a claw; the
rocket pod on its crown; tall thin legs. Sources: the egg-bodied lights with mismatched arms."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Bodkin"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 0.8,
    "HeadOffset": [0.0, 1.45, -1.2], "ShoulderOffset": [1.45, 1.5, 0.0], "ElbowOffset": [0.25, -0.9, 0.0],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "Centre", 4: "Centre"},
    "Mounts": {0: [0.0, -0.1, -0.5], 1: [0.0, 0.25, -0.7], 2: [0.0, 2.9, 0.35], 3: [-0.4, 0.4, -1.05], 4: [0.4, 0.4, -1.05]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "HockL").length
    l3 = rig.child_offset("HockL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: tall and thin. A drumstick thigh, a rod shin with a shin blade, a rod foot bone, two long toes and a dewclaw.
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(0.42, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.loft([(0.2, 0.7, 0.8, 0, 0.9), (0.6, 0.85, 1.0, 0, 0.9), (l1 - 0.15, 0.3, 0.35, 0, 0.9)], "thigh"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.24, 0.5, 10, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin", lambda: rk.upright(prims.drum(0.14, l2 - 0.2, 8, "shin")), at=(0, 0, -l2 / 2), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin_blade", lambda: P([(0.1, -0.3), (0.42, -0.5), (0.3, -l2 * 0.7), (0.1, -l2 * 0.65)], 0.16, "blade", chamfer=0.03))
    both(rig, "HockL", "LegLeft", "hock_drum", lambda: prims.drum(0.2, 0.42, 10, "hock"), paint="metal")
    both(rig, "HockL", "LegLeft", "foot_bone", lambda: rk.upright(prims.drum(0.11, l3 - 0.15, 8, "bone")), at=(0, 0, -l3 / 2), paint="metal")
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.2, "ankle"), paint="metal")
    for n, a in (("out", 0.35), ("in", -0.35)):
        both(rig, "AnkleL", "LegLeft", "toe_" + n, lambda: P([(0.03, -0.1), (toe + 0.2, -h), (toe + 0.4, -h), (toe + 0.4, -h + 0.1), (0.12, 0.08)], 0.18, "toe", chamfer=0.03), rot=(0, 0, a))
    both(rig, "AnkleL", "LegLeft", "dewclaw", lambda: prims.chamfer_box((0.16, heel + 0.25, 0.12), 0.03, "claw"), at=(0, -(heel + 0.25) / 2, -h + 0.06), paint="metal")
    hip = abs(rig.child_offset("Pelvis", "LegRootL").x)
    put(rig, "Pelvis", "None", "hip_yoke", prims.chamfer_box((2 * hip + 0.2, 0.6, 0.5), 0.1, "yoke"), at=(0, 0, 0), paint="metal")
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.4, reach + 0.5, 12, "ring")), at=(0, 0, reach / 2))

    # The egg.
    put(rig, "Torso", "Torso", "centre",
        prims.loft([(-0.1, 1.0, 1.0, 0, 1.0), (0.6, 2.0, 1.9, -0.05, 1.0), (1.5, 2.4, 2.3, -0.05, 1.0), (2.3, 2.0, 1.9, 0.0, 1.0), (2.85, 1.0, 0.9, 0.05, 1.0)], "egg"), rot=rk.UP)
    put(rig, "Torso", "Torso", "stinger", kit.barrel(0.3, 1.1, "stinger", segments=10), at=(0, -1.7, 0.75), rot=(-0.5, 0, 0), paint="metal")
    put(rig, "Head", "Cockpit", "port_rim", kit.barrel(0.62, 0.3, "rim", segments=14), at=(0, -0.2, 0), paint="metal")
    put(rig, "Head", "Cockpit", "canopy", kit.barrel(0.5, 0.2, "port", segments=14), at=(0, 0.0, 0), paint="glass")
    # Mismatched arms.
    put(rig, "ShoulderR", "ArmRight", "shoulder_ball", prims.ball(0.45, "shoulder"), paint="metal")
    e = rig.child_offset("ShoulderR", "ElbowR")
    put(rig, "ShoulderR", "ArmRight", "upper_arm", prims.chamfer_box((0.5, 0.55, abs(e.z)), 0.08, "upper"), at=(e.x, e.y, e.z / 2))
    put(rig, "ElbowR", "ArmRight", "gun_housing", prims.loft([(-0.9, 0.8, 0.8, 0, 0.4), (0.2, 1.1, 1.05, 0, 0.4), (1.3, 0.9, 0.85, 0, 0.4)], "housing"))
    put(rig, "ShoulderL", "ArmLeft", "shoulder_ball", prims.ball(0.32, "shoulder"), paint="metal")
    e = rig.child_offset("ShoulderL", "ElbowL")
    put(rig, "ShoulderL", "ArmLeft", "upper_rod", rk.upright(prims.drum(0.12, abs(e.z), 8, "rod")), at=(e.x, e.y, e.z / 2), paint="metal")
    put(rig, "ElbowL", "ArmLeft", "elbow_ball", prims.ball(0.22, "elbow"), paint="metal")
    put(rig, "ElbowL", "ArmLeft", "forearm_rod", kit.barrel(0.12, 1.2, "rod", segments=8), paint="metal")
    put(rig, "ElbowL", "ArmLeft", "claw", P([(1.1, -0.25), (1.7, -0.1), (1.7, 0.1), (1.1, 0.25)], 0.3, "claw", chamfer=0.04), paint="metal")
    rig.asymmetric.update({"shoulder_ball", "upper_arm", "gun_housing", "upper_rod", "elbow_ball", "forearm_rod", "claw", "stinger"})
    rk.allow_all(rig, ("canopy", "port_rim"), ("port_rim", "centre"), ("canopy", "centre"), ("stinger", "centre"), ("toe_", "toe_"), ("toe_", "dewclaw"),
                 ("hip_ball", "hip_yoke"), ("shoulder_ball", "centre"), ("hip_yoke", "centre"))
    weapons.attach(rig)
