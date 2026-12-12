"""Bascinet gate-1 variant C, "brawler": a hunched barrel on short thick legs. No head: the cockpit is a slit in a
chest that thrusts forward over the hips. The torso is as wide as it is tall, the shoulders are part of it, and both
arms are heavy gun pods hanging low (no hands). The jets are two stubs under the back. It reads as a short-range
bruiser that jumps in."""
from mechkit import prims

import weapons
from chassis import bascinet_kit as bk
from chassis import harrow_kit as kit

MODEL = "Bascinet"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.65, "L2": 2.75, "HipWidth": 1.8, "TorsoBaseY": 0.6, "TorsoY": 0.5,
    "HeadOffset": [0.0, 1.75, -1.95], "ShoulderOffset": [2.95, 1.85, 0.1], "ElbowOffset": [0.25, -1.5, -0.2],
    "Mounts": {0: [0.0, 0.0, -1.3], 1: [0.0, 0.0, -1.3], 2: [0.0, 3.35, 0.9], 3: [-1.45, 0.6, -1.95], 4: [1.45, 0.6, -1.95]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs(rig, thigh=(1.75, 1.8), knee=(1.4, 1.0), shin_top=(1.3, 1.0), shin_bottom=(1.75, 1.7), foot_width=2.2, hip_radius=0.9)
    # One barrel in three sections, its top front pushed out over the hips.
    put(rig, "Torso", "Torso", "centre",
        P([(-1.4, -0.2), (1.3, -0.2), (2.1, 0.7), (2.25, 1.9), (1.5, 2.9), (-1.2, 3.05), (-1.8, 2.0)], 2.0, "centre", chamfer=0.16))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.3, 0.1), (1.2, 0.1), (1.9, 0.8), (2.0, 1.8), (1.3, 2.7), (-1.1, 2.85), (-1.7, 1.9)], 1.5, "side",
                                   chamfer=0.16), x=1.75)
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.28), (0.42, -0.2), (0.3, 0.25), (-0.3, 0.3)], 1.5, "canopy", chamfer=0.05), paint="glass")
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "canopy", "side")

    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "shoulder", prims.chamfer_box((1.3, 2.1, 1.5), 0.2, "shoulder"), at=(sx * (abs(sh.x) - 0.25), sh.y + 0.1, sh.z + 0.25))
    bk.arm(rig, "L", upper=(1.0, 1.1), fore=(2.3, 1.35, 1.5), ball=0.7, fore_at=(0.0, -0.15), name_fore="gun_pod")
    bk.arm(rig, "R", upper=(1.0, 1.1), fore=(2.3, 1.35, 1.5), ball=0.7, fore_at=(0.0, -0.15), name_fore="gun_pod")
    bk.jet(rig, "jet_l", (-1.1, -1.75, 0.7), radius=0.5, length=1.1)
    bk.jet(rig, "jet_r", (1.1, -1.75, 0.7), radius=0.5, length=1.1)
    weapons.attach(rig)
