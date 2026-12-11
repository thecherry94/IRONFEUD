"""The "prow" walker pod: a gate-1 Harrow variant Philipp wants kept for a NEW chassis ("B is also very good design.
Keep it for a new one."). Builds against Harrow rig data with overrides until that chassis exists.

A long fuselage carried forward of the hips on reverse-knee legs, its front a thick sloped glacis (the heavy front),
the cockpit a slit at the top of the prow. No arms as such: a weapon pod on a trunnion either side carries the cannon
and the laser, and the missile rack sits on the rear deck. Low, long and nose-heavy: it reads as a gun platform that
leans into its target.

This plan breaks the heavy envelope on purpose (walker pods are leggy and low); if it is picked, the envelope gets a
walker-pod row. It also changes the leg layout, so it needs the largest gait re-fit of the four.
"""
from mechkit import prims

from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "LegsFrom": "Sicklefoot", "L1": 2.9, "L2": 2.9, "L3": 2.3, "HipWidth": 2.3, "AnkleHeight": 0.8, "ToeLength": 2.5, "HeelLength": 1.1,
    "TorsoBaseY": 0.7, "TorsoY": 0.55,
    "ShoulderOffset": [3.05, 1.35, -0.6], "ElbowOffset": [0.75, -0.25, 0.0],
    "HeadOffset": [0.0, 2.25, -3.0],
    "Mounts": {0: [0.0, 0.1, -2.0], 1: [0.0, 0.1, -2.0], 2: [0.0, 3.3, 2.0], 3: [-1.3, 0.75, -4.2], 4: [1.3, 0.75, -4.2]},
}


def build(rig):
    kit.digitigrade_legs(rig)
    kit.pelvis(rig, width=4.9, depth=2.6)
    put, P = kit.put, prims.profile_x

    # The fuselage: centre spine and a side sponson either side, all running forward into the prow.
    put(rig, "Torso", "Torso", "spine",
        P([(-3.0, 0.3), (1.0, -0.35), (4.3, 0.35), (4.7, 1.25), (3.3, 2.5), (-1.2, 2.95), (-3.3, 2.2)], 2.3, "spine", chamfer=0.14))
    kit.pair_on_centre(rig, "Torso", "sponson",
                       lambda s: P([(-2.7, 0.45), (0.9, -0.1), (3.5, 0.45), (3.9, 1.2), (2.6, 2.1), (-1.3, 2.45), (-2.9, 1.9)],
                                   1.55, "sponson", chamfer=0.14), x=1.9)
    put(rig, "Head", "Cockpit", "canopy", P([(-0.7, -0.3), (0.75, -0.45), (0.5, 0.15), (-0.6, 0.35)], 1.5, "canopy", chamfer=0.06))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__spine")))

    # Weapon pods on trunnions: the "arms".
    kit.both(rig, "ShoulderL", "ArmLeft", "trunnion", lambda: prims.drum(0.8, 1.3, 16, "trunnion"), at=(-0.2, 0, 0))
    kit.both(rig, "ElbowL", "ArmLeft", "pod",
             lambda: P([(-1.9, -0.85), (1.7, -0.85), (2.1, -0.1), (1.7, 0.95), (-1.6, 0.95), (-2.1, 0.1)], 1.5, "pod", chamfer=0.13))
    kit.cannon(rig, "R", (0.0, 2.0, 0.1), length=5.0)
    kit.heavy_laser(rig, "L", (0.0, 2.0, 0.1))
    kit.rack(rig, (0.0, -2.0, 3.3), tilt=0.45, size=(2.8, 2.2, 1.5))
    kit.chest_guns(rig, (-1.3, 4.2, 0.75), (1.3, 4.2, 0.75))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})
