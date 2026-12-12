"""Bascinet gate-1 variant D, "gunner": the arms are the guns. Each gun housing turns on a shoulder drum at chest
height and runs straight forward: no elbow, no hands. A compact box torso with a low turret head; the weight is in
the lower legs, whose flared calves hold the jump jets. It reads as a mobile gun mount."""
from mechkit import prims

import weapons
from chassis import bascinet_kit as bk
from chassis import harrow_kit as kit

MODEL = "Bascinet"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.9, "L2": 3.15, "HipWidth": 1.6, "TorsoBaseY": 0.6, "TorsoY": 0.5,
    "HeadOffset": [0.0, 2.75, -0.35], "ShoulderOffset": [2.3, 1.55, 0.0], "ElbowOffset": [0.75, 0.0, -0.2],
    "Mounts": {0: [0.0, 0.0, -1.5], 1: [0.0, 0.0, -1.5], 2: [0.0, 2.9, 1.0], 3: [-0.75, 0.75, -1.5], 4: [0.75, 0.75, -1.5]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs(rig, thigh=(1.4, 1.5), knee=(1.2, 0.9), shin_top=(1.3, 1.1), shin_bottom=(1.9, 2.2), foot_width=2.1, hip_radius=0.8)
    put(rig, "Torso", "Torso", "centre",
        P([(-1.3, -0.2), (1.2, -0.2), (1.55, 0.6), (1.5, 1.9), (1.0, 2.5), (-1.1, 2.5), (-1.5, 1.7)], 1.6, "centre", chamfer=0.12))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.2, 0.2), (1.1, 0.2), (1.4, 0.7), (1.35, 1.8), (0.9, 2.3), (-1.0, 2.3), (-1.4, 1.6)], 1.0, "side",
                                   chamfer=0.12), x=1.25)
    # A low turret head: wider than tall, glazed across the front.
    put(rig, "Head", "Cockpit", "turret", P([(-0.9, -0.3), (0.7, -0.3), (1.05, 0.0), (0.75, 0.5), (-0.7, 0.6), (-1.0, 0.3)], 1.9, "turret", chamfer=0.1))
    put(rig, "Head", "Cockpit", "canopy", P([(0.68, -0.05), (1.1, 0.03), (0.86, 0.4), (0.66, 0.38)], 1.5, "canopy", chamfer=0.03), paint="glass")
    kit.allow(rig, "canopy", "turret")
    kit.allow(rig, "turret", "centre")

    # Gun arms: a trunnion drum at the shoulder, the housing straight out of it.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        sx = -1.0 if side == "L" else 1.0
        put(rig, "Shoulder" + side, section, "trunnion", prims.drum(0.9, 1.36, 16, "trunnion"), at=(sx * 0.08, 0, 0))
        put(rig, "Elbow" + side, section, "gun_housing",
            P([(-1.3, -0.7), (1.4, -0.6), (1.7, 0.0), (1.4, 0.75), (-1.1, 0.8), (-1.5, 0.2)], 1.25, "housing", chamfer=0.12))
        rig.asymmetric.update({"trunnion", "gun_housing"})
    weapons.attach(rig)
