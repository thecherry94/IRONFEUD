"""Barbican redesign, variant G, "battery": a gun carriage. A wide hull whose two side torsos stand higher than the
centre, the cockpit turret in the dip between them; each arm is a tall gun housing on a trunnion carrying two weapons
one above the other (siege cannon over a laser on the right, heavy laser over a laser on the left). The hull steps
down through a waist to hips with housings. Truss legs with claw feet."""
from mechkit import prims

import weapons
from chassis import barbican_kit as bk
from chassis import harrow_kit as kit

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.85, "L2": 2.95, "HipWidth": 2.5, "TorsoBaseY": 1.0, "TorsoY": 0.9,
    "HeadOffset": [0.0, 3.6, -1.9], "ShoulderOffset": [5.1, 2.6, 0.0], "ElbowOffset": [1.05, 0.0, -0.3],
    "MountAt": {0: "RightArm", 3: "RightArm", 1: "LeftArm", 2: "LeftArm", 5: "Centre", 4: "Rack"},
    "Mounts": {0: [0.0, 0.75, -2.5], 3: [0.0, -0.75, -2.5], 1: [0.0, 0.7, -2.5], 2: [0.0, -0.75, -2.5], 5: [0.0, 1.1, -3.25], 4: [0.0, 3.57, 1.6]},
}


def build(rig):
    put, P = kit.put, prims.profile_x
    bk.legs_truss(rig)
    for sx in (-1, 1):
        put(rig, "Pelvis", "None", "hip_housing_" + ("l" if sx < 0 else "r"), prims.chamfer_box((1.9, 2.4, 1.0), 0.2, "housing"), at=(sx * 2.4, 0, 1.3))
    put(rig, "Pelvis", "None", "groin", P([(1.0, -1.2), (1.5, -0.9), (1.55, 1.0), (1.05, 1.2)], 1.8, "groin", chamfer=0.1))
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((2.8, 2.6), (4.4, 3.4), 1.5, "waist", chamfer=0.18), at=(0, 0, -0.9))
    put(rig, "Torso", "Torso", "centre",
        P([(-2.6, 0.5), (2.4, 0.5), (3.2, 1.3), (3.0, 2.6), (2.0, 3.2), (-2.2, 3.3), (-3.0, 2.2)], 3.4, "centre", chamfer=0.2))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-2.4, 0.8), (2.2, 0.8), (2.8, 1.5), (2.6, 3.5), (1.8, 4.1), (-2.0, 4.2), (-2.7, 3.1)], 2.7, "side",
                                   chamfer=0.2), x=3.0)
    put(rig, "Head", "Cockpit", "turret", P([(-1.0, -0.4), (0.8, -0.4), (1.2, 0.0), (0.85, 0.6), (-0.8, 0.7), (-1.1, 0.3)], 2.0, "turret", chamfer=0.1))
    put(rig, "Head", "Cockpit", "canopy", P([(0.75, -0.1), (1.25, 0.03), (0.95, 0.48), (0.72, 0.45)], 1.5, "canopy", chamfer=0.04), paint="glass")
    for a, b in (("canopy", "turret"), ("turret", "centre"), ("turret", "side"), ("waist", "centre"), ("waist", "side")):
        kit.allow(rig, a, b)

    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        sx = -1.0 if side == "L" else 1.0
        put(rig, "Shoulder" + side, section, "trunnion", prims.drum(1.25, 1.7, 16, "trunnion"), at=(-sx * 0.3, 0, 0), paint="metal")
        put(rig, "Elbow" + side, section, "gun_housing",
            P([(-1.9, -1.5), (2.2, -1.5), (2.6, -0.6), (2.6, 0.7), (2.2, 1.6), (-1.7, 1.6), (-2.3, 0.2)], 1.7, "housing", chamfer=0.18))
        rig.asymmetric.update({"trunnion", "gun_housing"})
    weapons.attach(rig)
