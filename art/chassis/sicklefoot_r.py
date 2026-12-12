"""Sicklefoot, roster blockout: an armless bird-legged scout. A long low fuselage that tapers into a tail boom, carried
level between thin bird legs mounted on its flanks; a bubble canopy on top at the front; a chin gun under the nose;
a stub wing either side with a weapon pod at its tip; the rocket pod on its back. Sources: the armless bird-legged
scouts."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Sicklefoot"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 1.15,
    "HeadOffset": [0.0, 0.95, -1.5], "ShoulderOffset": [1.55, 0.35, -0.3], "ElbowOffset": [0.45, -0.1, -0.1],
    "MountAt": {0: "RightArm", 1: "Centre", 2: "Rack", 3: "LeftArm", 4: "ChestRight"},
    "Mounts": {0: [0.0, 0.0, -0.75], 3: [0.0, 0.0, -0.75], 1: [0.0, -0.35, -2.2], 2: [0.0, 1.22, 1.3], 4: [0.55, 0.3, -2.75]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "HockL").length
    l3 = rig.child_offset("HockL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: thin bird legs. A short muscular thigh, a long thin shin, a thinner foot bone, three toes.
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(0.5, 0.7, 12, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.loft([(0.2, 0.6, 0.9, 0, 0.6), (0.7, 0.7, 1.1, 0, 0.6), (l1 - 0.2, 0.4, 0.5, 0, 0.6)], "thigh"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "knee_ball", lambda: prims.ball(0.3, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.chamfer_box((0.32, 0.38, l2 - 0.3), 0.05, "shin"), at=(0, 0, -l2 / 2))
    both(rig, "HockL", "LegLeft", "hock_ball", lambda: prims.ball(0.26, "hock"), paint="metal")
    both(rig, "HockL", "LegLeft", "foot_bone", lambda: prims.chamfer_box((0.26, 0.3, l3 - 0.25), 0.04, "bone"), at=(0, 0, -l3 / 2))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.24, "ankle"), paint="metal")
    for n, a in (("mid", 0.0), ("out", 0.6), ("in", -0.6)):
        both(rig, "AnkleL", "LegLeft", "toe_" + n, lambda: P([(0.05, -0.12), (toe, -h), (toe + 0.15, -h), (toe + 0.15, -h + 0.12), (0.15, 0.1)], 0.22, "toe", chamfer=0.03), rot=(0, 0, a))
    both(rig, "AnkleL", "LegLeft", "back_claw", lambda: prims.chamfer_box((0.2, heel + 0.3, 0.14), 0.03, "claw"), at=(0, -(heel + 0.3) / 2, -h + 0.07), paint="metal")
    hip = abs(rig.child_offset("Pelvis", "LegRootL").x)
    put(rig, "Pelvis", "None", "hip_beam", prims.chamfer_box((2 * hip - 0.3, 0.7, 0.6), 0.1, "beam"), at=(0, 0, 0), paint="metal")
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.5, reach + 0.5, 12, "ring")), at=(0, 0, reach / 2))

    # The fuselage: one hull from the tail boom to the nose.
    put(rig, "Torso", "Torso", "centre",
        prims.loft([(-3.3, 0.25, 0.3, 0.75, 0.8), (-2.2, 0.5, 0.6, 0.65, 0.7), (-1.1, 1.5, 1.3, 0.4, 0.45), (0.5, 2.0, 1.55, 0.3, 0.4), (1.9, 1.7, 1.2, 0.25, 0.45),
                    (2.9, 0.8, 0.6, 0.15, 0.6)], "fuselage"))
    put(rig, "Torso", "Torso", "tail_fin", P([(-3.4, 0.7), (-2.5, 0.7), (-3.0, 1.7), (-3.5, 1.7)], 0.12, "fin", chamfer=0.03))
    put(rig, "Torso", "Torso", "chin_mount", prims.chamfer_box((0.7, 0.9, 0.45), 0.08, "chin"), at=(0, 1.9, -0.45), paint="metal")
    put(rig, "Head", "Cockpit", "canopy", prims.ball(0.6, "bubble"), paint="glass")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "wing", P([(-0.6, -0.1), (0.7, -0.1), (0.5, 0.12), (-0.5, 0.12)], 1.2, "wing", chamfer=0.03), at=(sx * 1.25, 0.3, 0.35))
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        put(rig, "Shoulder" + side, section, "pivot", prims.ball(0.3, "pivot"), paint="metal")
        put(rig, "Elbow" + side, section, "pod", kit.barrel(0.36, 1.5, "pod", segments=10), at=(0, -0.6, 0))
        put(rig, "Elbow" + side, section, "pod_link", prims.chamfer_box((0.6, 0.35, 0.3), 0.05, "link"), at=(-0.2 if side == "R" else 0.2, 0.0, 0.05), paint="metal")
        rig.asymmetric.update({"pivot", "pod", "pod_link"})
    rk.allow_all(rig, ("canopy", "centre"), ("wing", "centre"), ("pivot", "wing"), ("pod_link", "pivot"), ("pod_link", "wing"), ("toe_", "toe_"), ("toe_", "back_claw"),
                 ("hip_drum", "hip_beam"), ("tail_fin", "centre"), ("chin_mount", "centre"), ("hip_beam", "centre"))
    weapons.attach(rig)
