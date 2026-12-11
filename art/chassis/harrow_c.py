"""Harrow variant C, "low line": the wide, low hulk.

The stats made literal ("low and wide: hard to rock"): a carapace wider than it is tall that tapers to its ends,
shoulders merged into it, short thick arms with oversized gun forearms hung from the ends. Short legs set far apart.
The cockpit is a slit in the brow of the carapace. The lowest and widest of the four: it reads as a moving bunker.
"""
from mechkit import prims

from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = True
BEVEL = 0.0
RIG_OVERRIDES = {
    "L1": 2.85, "L2": 3.0, "HipWidth": 2.3,
    "TorsoBaseY": 0.8, "TorsoY": 0.6,
    "ShoulderOffset": [3.9, 1.7, 0.0], "ElbowOffset": [0.35, -1.9, 0.2],
    "HeadOffset": [0.0, 2.6, -1.9],
    "Mounts": {0: [0.0, 0.3, -2.3], 1: [0.0, 0.3, -2.3], 2: [0.0, 4.35, 1.3], 3: [-2.2, 1.1, -2.2], 4: [2.2, 1.1, -2.2]},
}


def build(rig):
    kit.plantigrade_legs(rig, thigh=(2.1, 2.2), knee=(1.7, 1.8), shin_top=(1.6, 1.7), shin_bottom=(2.2, 2.6), foot_width=2.6)
    kit.pelvis(rig, width=5.0, depth=2.4)
    put, P = kit.put, prims.profile_x

    # The carapace: one centre section and two side sections that taper toward the arms.
    outline = [(-2.0, 0.2), (1.6, 0.0), (2.5, 0.9), (2.5, 2.1), (1.5, 3.35), (-1.5, 3.6), (-2.3, 2.6)]
    put(rig, "Torso", "Torso", "centre", P(outline, 3.0, "centre", chamfer=0.16))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.8, 0.45), (1.5, 0.3), (2.3, 1.0), (2.3, 2.0), (1.3, 3.0), (-1.4, 3.2), (-2.1, 2.4)],
                                   2.5, "side", chamfer=0.16), x=2.7)
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.3), (0.5, -0.35), (0.35, 0.2), (-0.5, 0.3)], 2.0, "canopy", chamfer=0.06))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__centre")))

    # The carapace ends in the shoulders; short arms, huge forearms.
    kit.both(rig, "ShoulderL", "ArmLeft", "shoulder",
             lambda: P([(-1.7, -0.6), (1.6, -0.7), (2.0, 0.2), (1.2, 1.25), (-1.3, 1.4), (-1.9, 0.6)], 1.7, "shoulder", chamfer=0.14),
             at=(-0.15, 0, 0.2))
    kit.both(rig, "ShoulderL", "ArmLeft", "upper_arm",
             lambda: prims.tapered_box((1.5, 1.6), (1.3, 1.4), 1.4, "upper", chamfer=0.1), at=(-0.3, 0.1, -1.9))
    kit.both(rig, "ElbowL", "ArmLeft", "forearm",
             lambda: P([(-1.1, -1.0), (2.2, -0.85), (2.5, 0.2), (2.0, 1.1), (-0.8, 1.1), (-1.3, 0.2)], 1.9, "forearm", chamfer=0.13))
    kit.cannon(rig, "R", (0.0, 2.3, 0.3), calibre=0.46, length=4.2)
    kit.heavy_laser(rig, "L", (0.0, 2.3, 0.3))
    kit.rack(rig, (0.0, -1.3, 4.35), tilt=0.3, size=(3.2, 2.0, 1.3))
    kit.chest_guns(rig, (-2.2, 2.2, 1.1), (2.2, 2.2, 1.1))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})
