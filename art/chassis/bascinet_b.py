"""Bascinet gate-1 variant B, "jumper": built around its jump jets. Long legs under a short V-shaped torso: wide,
high shoulders carrying two big jet nacelles that stand above everything, a narrow waist, a small head sunk forward
between the nacelles. Slim limbs, the cannon slung under the right forearm. It reads as fast and airborne."""
from mechkit import prims

import weapons
from chassis import bascinet_kit as bk
from chassis import harrow_kit as kit

MODEL = "Bascinet"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 3.2, "L2": 3.3, "HipWidth": 1.45, "TorsoBaseY": 0.55, "TorsoY": 0.45,
    "HeadOffset": [0.0, 2.3, -1.05], "ShoulderOffset": [2.55, 1.95, -0.1], "ElbowOffset": [0.3, -1.9, -0.1],
    "Mounts": {0: [0.0, -0.62, -0.7], 1: [0.0, -0.55, -1.0], 2: [0.0, 2.8, 0.45], 3: [-0.95, 1.0, -1.42], 4: [0.95, 1.0, -1.42]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs(rig, thigh=(1.3, 1.45), knee=(1.05, 0.85), shin_top=(1.0, 0.85), shin_bottom=(1.35, 1.4), foot_width=1.7, hip_radius=0.72)
    # A V from the front: the outline tapers hard toward the waist.
    put(rig, "Torso", "Torso", "centre",
        P([(-0.9, -0.2), (0.8, -0.2), (1.5, 0.9), (1.55, 1.75), (0.9, 2.35), (-1.0, 2.45), (-1.35, 1.6)], 1.5, "centre", chamfer=0.12))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-0.9, 0.75), (0.8, 0.6), (1.35, 1.25), (1.25, 2.0), (0.7, 2.4), (-1.0, 2.5), (-1.3, 1.7)], 1.5, "side",
                                   chamfer=0.12), x=1.5)
    put(rig, "Head", "Cockpit", "helmet", P([(-0.6, -0.3), (0.6, -0.32), (0.85, 0.0), (0.5, 0.42), (-0.5, 0.5)], 1.05, "helmet", chamfer=0.07))
    put(rig, "Head", "Cockpit", "canopy", P([(0.45, -0.1), (0.9, 0.0), (0.62, 0.36), (0.42, 0.33)], 0.85, "canopy", chamfer=0.03), paint="glass")
    kit.allow(rig, "canopy", "helmet")
    kit.allow(rig, "helmet", "centre")

    # The nacelles: tall jet casings behind each shoulder, canted back, the top of the silhouette.
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section, n in ((-1, "TorsoLeft", "l"), (1, "TorsoRight", "r")):
        put(rig, "Torso", section, "yoke", prims.chamfer_box((1.3, 1.5, 0.8), 0.14, "yoke"), at=(sx * (abs(sh.x) - 0.25), sh.y - 0.1, sh.z + 0.35))
        bk.jet(rig, "nacelle_" + n, (sx * (abs(sh.x) - 0.35), -1.2, 2.2), radius=0.72, length=2.7, section=section, tilt=-0.15)
    bk.arm(rig, "L", upper=(0.7, 0.75), fore=(1.9, 0.8, 0.8), hand=True, ball=0.5)
    bk.arm(rig, "R", upper=(0.7, 0.75), fore=(1.9, 0.8, 0.8), hand=True, ball=0.5)
    weapons.attach(rig)
