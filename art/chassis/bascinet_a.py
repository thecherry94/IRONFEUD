"""Bascinet gate-1 variant A, "soldier": the balanced upright medium. A helmeted head on a three-block chest, square
pauldrons, a left arm with a fist, the cannon as the right forearm, a jump pack on the back. Nothing exaggerated:
the class's reference figure."""
from mechkit import prims

import weapons
from chassis import bascinet_kit as bk
from chassis import harrow_kit as kit

MODEL = "Bascinet"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 3.0, "L2": 3.1, "HipWidth": 1.55, "TorsoBaseY": 0.6, "TorsoY": 0.5,
    "HeadOffset": [0.0, 3.0, -0.3], "ShoulderOffset": [2.45, 2.2, 0.0], "ElbowOffset": [0.35, -2.0, -0.1],
    "Mounts": {0: [0.0, 0.0, -1.0], 1: [0.0, 0.62, -1.1], 2: [-1.2, 3.12, 0.7], 3: [-1.3, 0.9, -1.25], 4: [1.3, 0.9, -1.25]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_greaved(rig)
    put(rig, "Torso", "Torso", "centre",
        P([(-1.1, -0.2), (1.0, -0.2), (1.45, 0.9), (1.35, 2.1), (0.75, 2.75), (-1.0, 2.75), (-1.4, 1.9)], 1.7, "centre", chamfer=0.12))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.0, 0.15), (0.9, 0.15), (1.25, 1.0), (1.15, 2.0), (0.6, 2.5), (-0.9, 2.5), (-1.25, 1.8)], 1.1, "side",
                                   chamfer=0.12), x=1.35)
    put(rig, "Head", "Cockpit", "helmet",
        P([(-0.75, -0.35), (0.55, -0.35), (0.95, 0.05), (0.7, 0.62), (-0.5, 0.8), (-0.85, 0.4)], 1.25, "helmet", chamfer=0.08))
    put(rig, "Head", "Cockpit", "canopy", P([(0.5, -0.02), (1.0, 0.08), (0.8, 0.5), (0.5, 0.45)], 1.0, "canopy", chamfer=0.03), paint="glass")
    kit.allow(rig, "canopy", "helmet")
    kit.allow(rig, "helmet", "centre")

    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "pauldron", prims.chamfer_box((1.5, 1.7, 0.95), 0.16, "pauldron"), at=(sx * (abs(sh.x) + 0.15), sh.y, sh.z + 0.5))
    bk.arm(rig, "L", hand=True)
    bk.arm(rig, "R", fore=(1.5, 1.25, 1.2), name_fore="gun_housing")

    put(rig, "Torso", "Torso", "jetpack", prims.chamfer_box((2.3, 0.9, 1.9), 0.14, "jetpack"), at=(0, -1.75, 1.55))
    bk.jet(rig, "jet_l", (-0.65, -1.8, 0.75), length=0.9)
    bk.jet(rig, "jet_r", (0.65, -1.8, 0.75), length=0.9)
    weapons.attach(rig)
