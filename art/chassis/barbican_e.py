"""Barbican redesign, variant E, "warden": an upright brute. A chest that widens upward and steps down through a waist
into armoured hips; angular shoulder housings stacked over the arms; a small head sunk in a collar between them. The
siege cannon lies over the right shoulder, the rack stands on the left housing, the right forearm carries both lasers
and the left the heavy laser. Column legs with skirts and shields."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.9, "L2": 3.0, "HipWidth": 2.6, "TorsoBaseY": 1.0, "TorsoY": 0.9,
    "HeadOffset": [0.0, 4.0, -1.7], "ShoulderOffset": [4.9, 3.4, 0.0], "ElbowOffset": [0.5, -2.5, 0.1],
    "MountAt": {0: "ChestRight", 1: "LeftArm", 5: "LeftArm", 2: "RightArm", 3: "RightArm", 4: "Rack"},
    "Mounts": {0: [2.9, 5.0, -0.7], 1: [0.0, 0.1, -3.0], 5: [0.0, -0.85, -3.0], 2: [0.0, 0.45, -3.0], 3: [0.0, -0.45, -3.0], 4: [-5.0, 5.55, 0.9]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_column(rig)
    # Hips: housings over the hip joints, a groin plate and a tail plate, so the torso lands on something.
    for sx in (-1, 1):
        put(rig, "Pelvis", "None", "hip_housing_" + ("l" if sx < 0 else "r"), prims.chamfer_box((2.2, 2.6, 1.0), 0.2, "housing"), at=(sx * 2.5, 0, 1.25))
    put(rig, "Pelvis", "None", "groin", P([(1.2, -1.3), (1.75, -1.0), (1.8, 0.9), (1.3, 1.1)], 1.9, "groin", chamfer=0.1))
    put(rig, "Pelvis", "None", "tail", P([(-1.3, 1.1), (-1.8, 0.8), (-1.75, -0.7), (-1.3, -0.9)], 2.2, "tail", chamfer=0.1))
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((2.8, 2.6), (3.8, 3.2), 1.5, "waist", chamfer=0.16), at=(0, 0, -0.9))
    put(rig, "Torso", "Torso", "centre",
        P([(-2.0, 0.5), (2.0, 0.5), (2.9, 1.6), (2.7, 3.2), (1.8, 4.0), (-1.6, 4.1), (-2.3, 3.0)], 3.2, "centre", chamfer=0.2))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.8, 1.0), (1.8, 0.9), (2.5, 1.8), (2.3, 3.4), (1.5, 4.3), (-1.5, 4.4), (-2.1, 3.2)], 2.5, "side",
                                   chamfer=0.2), x=2.75)
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "housing", prims.tapered_box((3.0, 3.4), (2.0, 2.4), 1.5, "housing", top_offset=(-sx * 0.3, 0), chamfer=0.2),
            at=(sx * (abs(sh.x) + 0.1), sh.y, sh.z + 0.55))
        put(rig, "Torso", section, "collar", prims.chamfer_box((0.7, 2.2, 1.1), 0.14, "collar"), at=(sx * 1.25, 1.2, 4.5))
    put(rig, "Head", "Cockpit", "helmet", P([(-0.9, -0.5), (0.7, -0.5), (1.0, 0.0), (0.7, 0.55), (-0.7, 0.65)], 1.6, "helmet", chamfer=0.1))
    put(rig, "Head", "Cockpit", "canopy", P([(0.6, -0.15), (1.05, 0.0), (0.8, 0.42), (0.58, 0.4)], 1.2, "canopy", chamfer=0.04), paint="glass")
    put(rig, "Torso", "TorsoRight", "gun_cradle", prims.chamfer_box((1.6, 2.8, 1.2), 0.18, "cradle"), at=(2.9, 0.0, 4.6))
    for a, b in (("canopy", "helmet"), ("helmet", "centre"), ("helmet", "collar"), ("waist", "centre"), ("waist", "side")):
        kit.allow(rig, a, b)

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(1.0, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "upper_arm",
            prims.tapered_box((1.4, 1.5), (1.7, 1.8), drop - 1.4, "upper", top_offset=(-e.x * 0.6, 0), chamfer=0.14), at=(e.x, e.y, e.z + 0.6))
        put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(0.85, 1.9, 12, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "forearm",
            P([(0.2, -1.1), (2.9, -1.0), (3.05, 0.2), (2.6, 1.1), (0.2, 1.0)], 1.8, "forearm", chamfer=0.16))
        rig.asymmetric.update({"shoulder_ball", "upper_arm", "elbow_drum", "forearm"})
    rig.asymmetric.add("gun_cradle")
    weapons.attach(rig)
