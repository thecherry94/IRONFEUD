"""Barbican gate-1 variant B, "carapace": a low sloped shell on slab legs. The hull is a faceted dome with a wide rim
that overhangs the hips; the cockpit is a slit in the glacis; the arms are short, set under the rim, each forearm a
round gun shroud for a laser. The siege cannon rides on top of the shell over the right shoulder, the highest thing on
it; the two lasers sit side by side under the glacis as a chin battery. It reads as armour first."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.7, "L2": 2.8, "HipWidth": 2.5, "TorsoBaseY": 0.7, "TorsoY": 0.5, "ToeLength": 3.0, "HeelLength": 1.7,
    "HeadOffset": [0.0, 1.75, -3.25], "ShoulderOffset": [4.6, 1.0, -0.8], "ElbowOffset": [0.7, -0.9, -0.3],
    # Cannon over the right shoulder on top of the shell; heavy laser in the left shroud, small laser in the right;
    # both lasers as a chin battery under the glacis; the rack on the rear deck, left.
    "MountAt": {0: "ChestRight", 5: "RightArm", 2: "Centre", 3: "Centre"},
    "Mounts": {0: [3.0, 4.35, -0.9], 1: [0.0, 0.0, -2.6], 5: [0.0, 0.0, -2.6], 2: [-0.8, 0.72, -3.55], 3: [0.8, 0.72, -3.55], 4: [-1.2, 4.97, 1.0]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_slab(rig)
    put(rig, "Torso", "Torso", "centre",
        P([(-3.2, 0.5), (3.0, 0.3), (3.7, 1.2), (2.6, 3.7), (1.0, 4.75), (-1.6, 4.75), (-3.1, 3.3)], 3.4, "centre", chamfer=0.25))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-3.0, 0.5), (2.8, 0.3), (3.4, 1.2), (2.3, 3.3), (0.8, 4.2), (-1.5, 4.2), (-2.9, 3.0)], 3.2, "side",
                                   chamfer=0.25, taper=0.7), x=3.2)
    put(rig, "Torso", "Torso", "rim", prims.chamfer_box((10.4, 7.0, 0.5), 0.2, "rim"), at=(0, 0.1, 0.72))
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.3), (0.4, -0.3), (0.25, 0.2), (-0.3, 0.3)], 2.2, "canopy", chamfer=0.05), paint="glass")
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "rim", "centre")
    kit.allow(rig, "rim", "side")
    put(rig, "Torso", "TorsoRight", "gun_cradle", prims.chamfer_box((1.7, 3.0, 1.3), 0.2, "cradle"), at=(3.0, -0.4, 3.85))
    rig.asymmetric.add("gun_cradle")
    kit.allow(rig, "gun_cradle", "side")

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(0.85, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "stub", prims.chamfer_box((0.9, 1.0, 1.0), 0.12, "stub"), at=(e.x / 2, e.y / 2, e.z / 2))
        put(rig, "Elbow" + side, section, "elbow_ball", prims.ball(0.75, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "shroud", kit.barrel(1.0, 2.5, "shroud", segments=12), at=(0, 0.1, 0))
        put(rig, "Elbow" + side, section, "collar", kit.barrel(1.15, 0.4, "collar", segments=12), at=(0, 1.9, 0))
        rig.asymmetric.update({"shoulder_ball", "stub", "elbow_ball", "shroud", "collar"})
    weapons.attach(rig)
