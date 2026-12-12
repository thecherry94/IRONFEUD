"""Barbican gate-1 variant A, "bastion": a slab-sided hull wider than it is tall on column legs. The cockpit is a
slit under a brow plate in the hull front; each arm is a box casemate hanging from a trunnion at the hull's end, the
lasers inside it. The siege cannon is built into the hull itself, low in the right side torso behind a mantlet, like a
tank destroyer's gun. Nothing sticks up but the rack. It reads as a wall that walks."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.8, "L2": 2.9, "HipWidth": 2.7, "TorsoBaseY": 0.7, "TorsoY": 0.6,
    "HeadOffset": [0.0, 2.6, -2.75], "ShoulderOffset": [5.0, 2.9, 0.0], "ElbowOffset": [0.6, -1.6, 0.0],
    # Cannon in the hull (low, right side torso); both lasers in the right casemate; heavy and small laser in the left.
    "MountAt": {0: "ChestRight", 2: "RightArm", 3: "RightArm"},
    "Mounts": {0: [2.75, 1.15, -2.75], 2: [0.0, 0.5, -2.7], 3: [0.0, -0.5, -2.7], 1: [0.0, 0.35, -2.7], 5: [0.0, -0.7, -2.7], 4: [-2.2, 4.72, 0.6]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_column(rig)
    put(rig, "Torso", "Torso", "centre",
        P([(-2.2, 0.0), (2.0, 0.0), (2.9, 1.2), (2.9, 3.4), (2.2, 4.4), (-1.9, 4.6), (-2.6, 3.2)], 3.0, "centre", chamfer=0.2))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-2.0, 0.4), (1.8, 0.4), (2.6, 1.4), (2.6, 3.3), (1.9, 4.2), (-1.8, 4.4), (-2.4, 3.1)], 2.9, "side",
                                   chamfer=0.2), x=2.75)
    put(rig, "Torso", "Torso", "brow", prims.chamfer_box((3.4, 0.9, 0.4), 0.1, "brow"), at=(0, 2.75, 3.05))
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.25), (0.4, -0.2), (0.3, 0.2), (-0.3, 0.25)], 2.4, "canopy", chamfer=0.05), paint="glass")
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "canopy", "brow")
    put(rig, "Torso", "TorsoRight", "mantlet", prims.chamfer_box((1.9, 1.1, 1.7), 0.18, "mantlet"), at=(2.75, 2.25, 1.15))
    rig.asymmetric.add("mantlet")

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        sx = -1.0 if side == "L" else 1.0
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        put(rig, "Shoulder" + side, section, "trunnion", prims.drum(1.1, 1.4, 14, "trunnion"), at=(-sx * 0.2, 0, 0), paint="metal")
        put(rig, "Shoulder" + side, section, "hanger", prims.chamfer_box((1.3, 1.6, abs(e.z)), 0.14, "hanger"), at=(e.x, 0, e.z / 2))
        put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(0.8, 1.9, 12, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "casemate", prims.chamfer_box((2.2, 3.4, 2.5), 0.2, "casemate"), at=(0, 1.0, -0.1))
        rig.asymmetric.update({"trunnion", "hanger", "elbow_drum", "casemate"})
    weapons.attach(rig)
