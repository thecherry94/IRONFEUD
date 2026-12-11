"""Harrow variant D, "gun shoulder": the lopsided heavy.

An upright humanoid built around its cannon: the right arm is all gun, carried high from an oversized shoulder
housing, with the barrel reaching far past the chest. The left arm is an ordinary arm with a fist and the laser on
its forearm; the missile rack rides the left shoulder to balance the outline. The cockpit sits left of centre, away
from the gun. One feature pushed hard, everything else restrained: it reads as a walking field gun.
"""
from mechkit import prims

from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 3.1, "L2": 3.25, "HipWidth": 2.05,
    "TorsoBaseY": 0.75, "TorsoY": 0.6,
    "ShoulderOffset": [3.35, 2.75, 0.0], "ElbowOffset": [0.5, -2.1, 0.0],
    "HeadOffset": [-0.95, 3.05, -1.35],
    "Mounts": {0: [0.0, 1.9, -2.0], 1: [0.0, 0.5, -2.1], 2: [-2.1, 4.35, 0.6], 3: [-1.6, 0.9, -1.85], 4: [1.6, 0.9, -1.85]},
}


def build(rig):
    kit.plantigrade_legs(rig, thigh=(1.8, 1.9), shin_bottom=(1.8, 2.2))
    kit.pelvis(rig, width=4.4)
    put, P = kit.put, prims.profile_x

    put(rig, "Torso", "Torso", "centre",
        P([(-1.5, 0.0), (1.4, 0.0), (1.9, 1.2), (1.7, 2.7), (0.8, 3.6), (-1.2, 3.6), (-1.8, 2.5)], 2.5, "centre", chamfer=0.14))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.35, 0.35), (1.15, 0.35), (1.6, 1.3), (1.45, 2.7), (0.5, 3.3), (-1.2, 3.3), (-1.6, 2.3)],
                                   1.6, "side", chamfer=0.14), x=2.05)
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.35), (0.6, -0.3), (0.35, 0.35), (-0.5, 0.5)], 1.3, "canopy", chamfer=0.06))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__centre")))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__TorsoLeft__side")))

    # Left: an ordinary arm with a fist. Right: a gun mount. Each side is its own design, so nothing here is mirrored.
    put(rig, "ShoulderL", "ArmLeft", "shoulder",
        P([(-1.2, -0.8), (1.1, -0.8), (1.35, 0.2), (0.9, 1.0), (-0.9, 1.0), (-1.35, 0.2)], 1.7, "shoulder", chamfer=0.13), at=(-0.35, 0, 0))
    put(rig, "ShoulderL", "ArmLeft", "upper_arm", prims.tapered_box((1.15, 1.3), (1.05, 1.2), 1.6, "upper", chamfer=0.1), at=(-0.45, 0, -2.1))
    put(rig, "ElbowL", "ArmLeft", "forearm",
        P([(-0.8, -0.7), (1.9, -0.6), (2.0, 0.3), (1.6, 0.9), (-0.6, 0.9), (-0.9, 0.2)], 1.4, "forearm", chamfer=0.12))
    put(rig, "ElbowL", "ArmLeft", "fist", prims.chamfer_box((1.2, 1.1, 1.2), 0.18, "fist"), at=(0, 2.5, -0.05))

    put(rig, "ShoulderR", "ArmRight", "shoulder",
        P([(-2.0, -1.1), (1.7, -1.1), (2.3, 0.1), (1.6, 1.55), (-1.5, 1.7), (-2.3, 0.5)], 2.5, "shoulder", chamfer=0.16), at=(0.55, 0, 0.25))
    put(rig, "ShoulderR", "ArmRight", "upper_arm", prims.tapered_box((1.5, 1.7), (1.4, 1.6), 1.2, "upper", chamfer=0.1), at=(0.5, 0, -1.9))
    put(rig, "ElbowR", "ArmRight", "forearm",
        P([(-1.6, 0.6), (2.6, 0.75), (2.9, 1.6), (2.4, 2.75), (-1.2, 2.75), (-1.9, 1.6)], 1.7, "forearm", chamfer=0.14))
    put(rig, "ElbowR", "ArmRight", "cradle", prims.tapered_box((1.2, 1.4), (1.5, 1.9), 0.9, "cradle", chamfer=0.1), at=(0, 0.3, -0.2))
    for n in ("shoulder", "upper_arm", "forearm", "fist"):
        rig.asymmetric.add(n)

    kit.cannon(rig, "R", (0.0, 2.9, 1.9), calibre=0.5, length=5.4)
    kit.heavy_laser(rig, "L", (0.0, 1.0, 1.25))
    kit.rack(rig, (-2.1, -0.6, 4.35), section="TorsoLeft", tilt=0.35, size=(2.3, 2.1, 1.4))
    kit.chest_guns(rig, (-1.6, 1.85, 0.9), (1.6, 1.85, 0.9))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})
