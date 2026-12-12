"""Barbican gate-1 variant D, "ape": all shoulders and arms on short heavy legs. The chest rises to a hump either side
of a small sunk head; the arms hang from ball shoulders far below the hips' height, each ending in a gauntlet of a
forearm as big as a leg: the siege cannon in the right one, the heavy and small lasers in the left, all carried low at
hip height. The two lasers sit high on the shoulder humps. It reads as something that will hit you."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.75, "L2": 2.75, "HipWidth": 2.5, "TorsoBaseY": 0.8, "TorsoY": 0.6,
    "HeadOffset": [0.0, 3.3, -2.3], "ShoulderOffset": [5.0, 4.2, -0.3], "ElbowOffset": [0.5, -3.6, -0.5],
    "Mounts": {0: [0.0, 0.0, -3.55], 1: [0.0, 0.4, -3.55], 5: [0.0, -0.55, -3.55], 2: [-2.8, 5.05, -1.2], 3: [2.8, 5.05, -1.2], 4: [0.9, 5.02, 1.2]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_bow(rig)
    put(rig, "Torso", "Torso", "centre",
        P([(-1.8, 0.0), (1.6, 0.0), (2.6, 1.5), (2.7, 3.2), (1.6, 4.3), (-1.6, 4.6), (-2.4, 3.4)], 3.0, "centre", chamfer=0.2))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.7, 0.8), (1.5, 0.6), (2.3, 1.8), (2.3, 3.6), (1.4, 4.7), (-1.5, 5.0), (-2.2, 3.8)], 2.6, "side",
                                   chamfer=0.2), x=2.8)
    put(rig, "Head", "Cockpit", "helmet", P([(-0.8, -0.4), (0.7, -0.45), (1.05, 0.0), (0.7, 0.6), (-0.6, 0.7)], 1.7, "helmet", chamfer=0.1))
    put(rig, "Head", "Cockpit", "canopy", P([(0.6, -0.15), (1.1, 0.0), (0.8, 0.48), (0.58, 0.44)], 1.3, "canopy", chamfer=0.04), paint="glass")
    kit.allow(rig, "canopy", "helmet")
    kit.allow(rig, "helmet", "centre")

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(1.55, "shoulder"))
        put(rig, "Shoulder" + side, section, "upper_arm",
            prims.tapered_box((1.5, 1.6), (1.9, 2.0), drop - 1.9, "upper", top_offset=(-e.x * 0.6, -e.y * 0.6), chamfer=0.16),
            at=(e.x, e.y, e.z + 0.8))
        put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(1.0, 2.1, 14, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "gauntlet",
            P([(-0.6, -1.3), (3.1, -1.2), (3.5, 0.0), (3.0, 1.3), (-0.6, 1.2)], 2.3, "gauntlet", chamfer=0.2))
        put(rig, "Elbow" + side, section, "knuckles", prims.chamfer_box((2.5, 0.5, 1.5), 0.12, "knuckles"), at=(0, 3.0, 0.0), paint="metal")
        rig.asymmetric.update({"shoulder_ball", "upper_arm", "elbow_drum", "gauntlet", "knuckles"})
    weapons.attach(rig)
