"""Barbican gate-1 variant C, "hammerhead": a wide beam carried across truss legs. The hull is a horizontal bar with
the cockpit in a prow that pushes forward from its middle; there are no arms: a gun pod turns on a drum at each end
of the beam, carrying the siege cannon and the heavy laser at shoulder height. The two lasers sit under the prow as a
chin battery and the small laser on its roof. From the front it is a T. It reads as a gun battery on legs."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.75, "L2": 2.85, "HipWidth": 2.4, "TorsoBaseY": 0.8, "TorsoY": 1.1,
    "HeadOffset": [0.0, 2.45, -3.45], "ShoulderOffset": [5.45, 2.4, 0.0], "ElbowOffset": [0.95, 0.0, -0.3],
    # Cannon and heavy laser in the end pods (high); both lasers under the prow, the small laser on its roof; the
    # rack on the left beam.
    "MountAt": {2: "Centre", 3: "Centre", 5: "Centre"},
    "Mounts": {0: [0.0, 0.0, -2.75], 1: [0.0, 0.0, -2.75], 2: [-0.8, 1.5, -3.5], 3: [0.8, 1.5, -3.5], 5: [0.0, 3.45, -2.3], 4: [-3.2, 3.72, 0.6]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_truss(rig)
    put(rig, "Torso", "Torso", "spine", prims.chamfer_box((2.6, 2.6, 1.6), 0.2, "spine"), at=(0, 0, 0.65))
    put(rig, "Torso", "Torso", "centre",
        P([(-1.7, 1.0), (1.9, 1.0), (3.6, 1.7), (3.8, 2.45), (2.5, 3.4), (-1.5, 3.6), (-2.1, 2.4)], 3.2, "centre", chamfer=0.2))
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "beam", prims.chamfer_box((3.3, 3.2, 2.3), 0.25, "beam"), at=(sx * 3.15, -0.1, 2.4))
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.25), (0.4, -0.2), (0.25, 0.22), (-0.3, 0.28)], 2.0, "canopy", chamfer=0.05), paint="glass")
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "spine", "centre")

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        sx = -1.0 if side == "L" else 1.0
        put(rig, "Shoulder" + side, section, "trunnion", prims.drum(1.3, 1.5, 16, "trunnion"), at=(-sx * 0.3, 0, 0), paint="metal")
        put(rig, "Elbow" + side, section, "pod",
            P([(-2.0, -1.3), (2.3, -1.1), (2.75, 0.0), (2.3, 1.2), (-1.8, 1.3), (-2.4, 0.2)], 1.6, "pod", chamfer=0.18))
        rig.asymmetric.update({"trunnion", "pod"})
    weapons.attach(rig)
