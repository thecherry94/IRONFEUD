"""Bodkin, roster blockout (second take: the egg body was rejected as "an egg on two legs"): a hooded cab on tall bird
legs. A short, deep hull thrust forward of the hips with a wrap-around windscreen under a hood and a sensor ball under
its chin; mismatched arms on stub yokes: the right is one oversized gun, the left a thin arm with a claw; the rocket
pod on the roof, a thruster at the tail. Sources: the light walkers with a cab body and mismatched arms."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Bodkin"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 0.85,
    "HeadOffset": [0.0, 0.55, -1.85], "ShoulderOffset": [1.5, 1.3, -0.1], "ElbowOffset": [0.25, -0.9, 0.0],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "Centre", 4: "Centre"},
    "Mounts": {0: [0.0, -0.1, -0.5], 1: [0.0, 0.25, -0.7], 2: [0.0, 2.32, 0.5], 3: [-0.45, 0.62, -1.9], 4: [0.45, 0.62, -1.9]},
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
    put(rig, "Pelvis", "None", "hip_yoke", prims.loft([(-0.45, 2 * hip + 0.3, 0.6, 0, 0.5), (0.45, 2 * hip + 0.1, 0.5, 0, 0.5)], "yoke"), paint="metal")
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.42, reach + 0.9, 12, "ring")), at=(0, 0, reach / 2 + 0.2))

    # The cab: a short deep hull thrust forward, a hood over a wrap-around windscreen, a chin under it.
    put(rig, "Torso", "Torso", "centre",
        prims.loft([(-1.5, 1.0, 0.9, 1.35, 0.5), (-0.6, 1.9, 1.7, 1.3, 0.4), (0.5, 2.1, 1.9, 1.2, 0.35), (1.3, 1.8, 1.5, 1.05, 0.4), (2.0, 1.1, 0.8, 0.8, 0.5)], "cab"))
    put(rig, "Torso", "Torso", "hood", prims.loft([(0.3, 2.0, 0.3, 2.2, 0.4), (1.3, 1.7, 0.28, 1.9, 0.4), (2.1, 1.0, 0.2, 1.3, 0.5)], "hood"))
    put(rig, "Torso", "Cockpit", "canopy", prims.loft([(1.0, 1.75, 0.6, 1.7, 0.35), (1.6, 1.45, 0.55, 1.4, 0.4), (2.05, 0.95, 0.35, 1.05, 0.5)], "windscreen"), paint="glass")
    put(rig, "Torso", "Torso", "keel", prims.loft([(-0.9, 1.0, 0.7, 0.35, 0.5), (0.3, 1.2, 0.8, 0.35, 0.5), (1.2, 0.8, 0.5, 0.4, 0.5)], "keel"), paint="metal")
    put(rig, "Torso", "Torso", "stinger", kit.barrel(0.3, 1.0, "stinger", segments=10), at=(0, -2.2, 1.2), rot=(-0.2, 0, 0), paint="metal")
    put(rig, "Head", "Cockpit", "sensor_ball", prims.ball(0.32, "sensor"), paint="metal")
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "yoke", prims.chamfer_box((0.7, 0.8, 0.55), 0.08, "yoke"), at=(sx * (abs(sh.x) - 0.3), sh.y, sh.z))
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
    rk.allow_all(rig, ("canopy", "centre"), ("canopy", "hood"), ("hood", "centre"), ("keel", "centre"), ("stinger", "centre"), ("toe_", "toe_"), ("toe_", "dewclaw"),
                 ("hip_ball", "hip_yoke"), ("shoulder_ball", "yoke"), ("yoke", "centre"), ("sensor_ball", "centre"), ("sensor_ball", "keel"), ("twist_ring", "keel"))
    weapons.attach(rig)
