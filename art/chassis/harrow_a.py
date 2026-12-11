"""Harrow variant A, "trooper": the upright humanoid heavy.

Mass high and wide: a three-block chest under two big shoulder housings, no neck, the cockpit a slit sunk into the
upper glacis. Gun forearms hang clear of the body: the heavy cannon right, the heavy laser left. Thick legs at about
half the height, shins flaring into slab feet. Symmetrical and square: it reads as a wall that walks.
"""
from mechkit import prims

from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = True
BEVEL = 0.0  # blockout: chamfers only
RIG_OVERRIDES = {
    "L1": 3.1, "L2": 3.2, "HipWidth": 2.15,
    "TorsoBaseY": 0.75, "TorsoY": 0.6,
    "ShoulderOffset": [3.65, 2.75, 0.1], "ElbowOffset": [0.55, -2.3, 0.0],
    "HeadOffset": [0.0, 2.85, -1.55],
    "Mounts": {0: [0.0, 0.45, -2.2], 1: [0.0, 0.45, -2.2], 2: [-1.6, 4.3, 1.0], 3: [-1.75, 0.9, -1.95], 4: [1.75, 0.9, -1.95]},
}


def build(rig):
    kit.plantigrade_legs(rig)
    kit.pelvis(rig, width=4.6)

    # Chest: a centre block with a sloped glacis and a side torso either side, stepped back and a little lower.
    put, P = kit.put, prims.profile_x
    put(rig, "Torso", "Torso", "centre",
        P([(-1.6, 0.0), (1.5, 0.0), (2.1, 1.1), (1.9, 2.5), (0.9, 3.5), (-1.3, 3.5), (-1.9, 2.4)], 2.7, "centre", chamfer=0.14))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.4, 0.35), (1.2, 0.35), (1.75, 1.3), (1.55, 2.6), (0.5, 3.2), (-1.25, 3.2), (-1.65, 2.2)],
                                   1.75, "side", chamfer=0.14), x=2.2)
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.35), (0.55, -0.3), (0.3, 0.3), (-0.5, 0.45)], 1.5, "canopy", chamfer=0.06))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__centre")))

    # Shoulders are housings, the widest thing on the machine; the arms hang clear below them.
    kit.both(rig, "ShoulderL", "ArmLeft", "shoulder",
             lambda: P([(-1.5, -0.9), (1.3, -0.9), (1.6, 0.2), (1.1, 1.25), (-1.1, 1.25), (-1.6, 0.3)], 2.2, "shoulder", chamfer=0.14),
             at=(-0.2, 0, 0.0))
    kit.both(rig, "ShoulderL", "ArmLeft", "upper_arm",
             lambda: prims.tapered_box((1.25, 1.4), (1.1, 1.3), 1.7, "upper", chamfer=0.1), at=(-0.5, 0, -2.3))
    kit.both(rig, "ElbowL", "ArmLeft", "forearm",
             lambda: P([(-0.9, -0.75), (2.1, -0.6), (2.3, 0.3), (1.9, 1.05), (-0.6, 1.05), (-1.0, 0.3)], 1.6, "forearm", chamfer=0.12))

    kit.cannon(rig, "R", (0.0, 2.2, 0.45))
    kit.heavy_laser(rig, "L", (0.0, 2.2, 0.45))
    kit.rack(rig, (-1.6, -1.0, 4.3), section="TorsoLeft")
    kit.chest_guns(rig, (-1.75, 1.95, 0.9), (1.75, 1.95, 0.9))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})
