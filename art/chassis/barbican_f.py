"""Barbican redesign, variant F, "hunch": a forward-leaning hulk. The chest is a prow thrust out over the hips with
the cockpit slit low in its face and a reactor hump on its back; square shoulder blocks sit level with the hump and the
arms hang long from under them, ending in gun pods at hip height. The siege cannon is built into the right side torso,
high beside the cockpit; both lasers sit under the prow. Short heavy legs with cloven feet."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.8, "L2": 2.8, "HipWidth": 2.7, "TorsoBaseY": 1.0, "TorsoY": 0.8,
    "HeadOffset": [0.0, 2.2, -3.7], "ShoulderOffset": [5.0, 2.7, -0.2], "ElbowOffset": [0.4, -3.0, -0.5],
    "MountAt": {0: "ChestRight", 1: "LeftArm", 5: "RightArm", 2: "Centre", 3: "Centre", 4: "Rack"},
    "Mounts": {0: [2.75, 3.0, -3.0], 1: [0.0, 0.0, -3.1], 5: [0.0, 0.0, -3.1], 2: [-0.8, 0.75, -2.9], 3: [0.8, 0.75, -2.9], 4: [0.9, 5.47, 2.2]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_bow(rig)
    for sx in (-1, 1):
        put(rig, "Pelvis", "None", "hip_housing_" + ("l" if sx < 0 else "r"), prims.tapered_box((2.6, 2.8), (1.8, 2.2), 1.0, "housing", chamfer=0.2),
            at=(sx * 2.6, 0, 0.75))
    put(rig, "Pelvis", "None", "groin", P([(1.3, -1.5), (1.95, -1.1), (2.0, 0.8), (1.4, 1.0)], 2.0, "groin", chamfer=0.1))
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((3.0, 2.8), (4.2, 3.6), 1.5, "waist", top_offset=(0, 0.3), chamfer=0.18), at=(0, 0, -1.0))
    put(rig, "Torso", "Torso", "centre",
        P([(-2.4, 0.4), (1.6, 0.2), (3.6, 1.4), (3.9, 2.6), (2.6, 3.6), (-1.2, 4.2), (-2.6, 3.0)], 3.0, "centre", chamfer=0.2))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-2.2, 0.8), (1.4, 0.6), (3.0, 1.6), (3.2, 2.8), (2.0, 3.8), (-1.0, 4.5), (-2.4, 3.4)], 2.7, "side",
                                   chamfer=0.2), x=2.75)
    put(rig, "Torso", "Torso", "hump", prims.tapered_box((3.6, 2.6), (2.8, 1.8), 1.3, "hump", chamfer=0.2), at=(0, -1.3, 4.05))
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.3), (0.35, -0.25), (0.2, 0.25), (-0.3, 0.3)], 1.9, "canopy", chamfer=0.05), paint="glass")
    put(rig, "Torso", "Torso", "brow", prims.chamfer_box((2.6, 0.9, 0.35), 0.1, "brow"), at=(0, 3.45, 2.75))
    put(rig, "Torso", "TorsoRight", "mantlet", prims.chamfer_box((1.9, 1.3, 1.7), 0.2, "mantlet"), at=(2.75, 2.7, 3.0))
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "shoulder_block", prims.chamfer_box((2.6, 3.4, 2.1), 0.25, "block"), at=(sx * (abs(sh.x) + 0.1), sh.y, sh.z + 1.3))
    for a, b in (("canopy", "centre"), ("canopy", "brow"), ("waist", "centre"), ("waist", "side"), ("hump", "centre"), ("hump", "side"),
                 ("mantlet", "side"), ("brow", "centre")):
        kit.allow(rig, a, b)

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_drum", prims.drum(1.0, 1.8, 14, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "upper_arm",
            prims.tapered_box((1.2, 1.3), (1.5, 1.7), drop - 1.5, "upper", top_offset=(-e.x * 0.6, -e.y * 0.6), chamfer=0.14), at=(e.x, e.y, e.z + 0.7))
        put(rig, "Elbow" + side, section, "elbow_ball", prims.ball(0.95, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "gun_pod",
            P([(0.1, -1.0), (2.9, -0.9), (3.15, -0.1), (2.9, 0.95), (0.1, 1.05), (-0.5, 0.2)], 2.0, "pod", chamfer=0.18))
        rig.asymmetric.update({"shoulder_drum", "upper_arm", "elbow_ball", "gun_pod"})
    rig.asymmetric.update({"mantlet"})
    weapons.attach(rig)
