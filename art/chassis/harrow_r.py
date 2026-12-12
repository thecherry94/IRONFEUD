"""Harrow, roster blockout: an upright barrel-chested trooper, lopsided. A face head (two glazed eyes over a chin) on a
round-shouldered barrel chest; the right arm ends in the cannon, the left has a hand and carries the heavy laser; a
launcher on a cradle rides the left shoulder; straight pillar legs with flared shins. Sources: the upright heavies
with a shoulder launcher and an arm cannon."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Harrow"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 1.75, "TorsoBaseY": 0.8, "TorsoY": 0.7,
    "HeadOffset": [0.0, 3.75, -0.75], "ShoulderOffset": [3.5, 2.7, 0.0], "ElbowOffset": [0.35, -2.3, 0.1],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "Centre", 4: "ChestRight"},
    "Mounts": {0: [0.0, 0.0, -1.3], 1: [0.0, 0.75, -1.2], 2: [-3.3, 5.0, 0.7], 3: [0.0, 0.5, -1.85], 4: [1.3, 0.2, -1.6]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: pillars. A swelling thigh, a knee plate, a shin that flares to a bell at the ankle, a two-part boot.
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(0.95, 1.9, 14, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.loft([(0.5, 1.5, 1.5, 0, 0.5), (1.3, 1.8, 1.9, 0.1, 0.5), (l1 - 0.4, 1.3, 1.4, 0, 0.5)], "thigh"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.7, 1.6, 12, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_plate", lambda: prims.chamfer_box((1.5, 0.35, 1.3), 0.1, "plate"), at=(0, 0.85, 0.05))
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.loft([(0.3, 1.3, 1.3, 0, 0.4), (l2 * 0.55, 1.5, 1.7, 0.1, 0.4), (l2 - 0.3, 2.0, 2.1, 0.1, 0.35)], "shin"), rot=rk.DOWN)
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.6, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "boot", lambda: P([(-heel, -h), (toe - 0.9, -h), (toe - 0.9, -h + 0.55), (0.3, -0.2), (-0.5, -0.2), (-heel, -h + 0.5)], 1.9, "boot", chamfer=0.1))
    both(rig, "AnkleL", "LegLeft", "toe", lambda: P([(toe - 1.0, -h), (toe, -h), (toe, -h + 0.3), (toe - 1.0, -h + 0.5)], 2.1, "toe", chamfer=0.08))
    put(rig, "Pelvis", "None", "pelvis", prims.loft([(-1.1, 2.0, 1.2, 0.1, 0.4), (0, 2.5, 1.5, 0.1, 0.4), (1.2, 1.6, 1.3, 0.0, 0.4)], "pelvis"))
    put(rig, "Pelvis", "None", "codpiece", P([(1.0, -1.0), (1.55, -0.7), (1.6, 0.5), (1.0, 0.7)], 1.2, "cod", chamfer=0.08))
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(1.1, reach + 0.7, 16, "ring")), at=(0, 0, reach / 2))

    # A barrel chest: one swelling hull, a belly under it, round shoulder caps.
    put(rig, "Torso", "Torso", "belly", prims.loft([(-0.5, 2.6, 2.2, 0, 0.5), (0.6, 3.6, 2.8, -0.1, 0.5)], "belly"), rot=rk.UP)
    put(rig, "Torso", "Torso", "centre", prims.loft([(0.5, 3.8, 2.9, -0.1, 0.4), (1.7, 5.2, 3.6, -0.25, 0.4), (2.9, 5.4, 3.3, -0.15, 0.35), (3.6, 4.0, 2.4, 0.05, 0.35)], "chest"), rot=rk.UP)
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "shoulder_cap", prims.loft([(-1.3, 1.6, 1.2, 0, 0.7), (0, 2.3, 1.7, 0.1, 0.7), (1.3, 1.6, 1.2, 0, 0.7)], "cap"),
            at=(sx * (abs(sh.x) + 0.1), sh.y, sh.z + 0.75))
    put(rig, "Torso", "TorsoLeft", "launcher_cradle", prims.chamfer_box((2.0, 2.0, 0.9), 0.14, "cradle"), at=(-3.3, -0.4, 4.2))
    # The face: a head block with a brow, two eyes and a chin guard.
    put(rig, "Head", "Cockpit", "skullcap", prims.loft([(-0.9, 1.3, 1.1, 0, 0.5), (0.0, 1.7, 1.4, 0, 0.5), (0.8, 1.4, 1.1, -0.05, 0.5)], "head"))
    for n, x in (("l", -0.38), ("r", 0.38)):
        put(rig, "Head", "Cockpit", "canopy_" + n, P([(0.6, -0.12), (0.95, -0.05), (0.9, 0.3), (0.6, 0.33)], 0.5, "eye", chamfer=0.03), at=(x, 0, 0.05), paint="glass")
        rig.asymmetric.add("canopy_" + n)
    put(rig, "Head", "Cockpit", "chin", prims.chamfer_box((1.1, 0.5, 0.45), 0.08, "chin"), at=(0, 0.75, -0.45), paint="metal")
    # Arms: thick, forearms larger than upper arms. Right: the cannon's housing. Left: a hand.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(0.9, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "upper_arm", prims.loft([(0.5, 1.2, 1.2, 0, 0.6), (drop - 0.5, 1.0, 1.1, 0, 0.6)], "upper"), at=(e.x, e.y, 0), rot=rk.DOWN)
        put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(0.65, 1.4, 12, "elbow"), paint="metal")
    put(rig, "ElbowR", "ArmRight", "gun_housing", prims.loft([(0.2, 1.5, 1.5, 0, 0.3), (1.4, 1.9, 1.8, 0, 0.3), (2.6, 1.5, 1.5, 0, 0.3)], "housing"))
    put(rig, "ElbowL", "ArmLeft", "forearm", prims.loft([(0.2, 1.2, 1.2, 0, 0.5), (1.3, 1.5, 1.4, 0, 0.5), (2.3, 1.1, 1.1, 0, 0.5)], "forearm"))
    put(rig, "ElbowL", "ArmLeft", "fist", prims.chamfer_box((1.1, 0.9, 1.1), 0.16, "fist"), at=(0, 2.7, 0), paint="metal")
    rig.asymmetric.update({"shoulder_ball", "upper_arm", "elbow_drum", "gun_housing", "forearm", "fist", "launcher_cradle"})
    rk.allow_all(rig, ("canopy", "skullcap"), ("chin", "skullcap"), ("skullcap", "centre"), ("belly", "centre"), ("shoulder_cap", "centre"))
    weapons.attach(rig)
