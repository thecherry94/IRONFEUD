"""Harrow, heavy: the "gun shoulder" (picked at gate 1, 2026-12-11).

An upright humanoid built around its cannon: the right arm is all gun, carried high from an oversized shoulder
housing, with the barrel reaching far past the chest. The left arm is an ordinary arm with a fist and the laser on
its forearm; the missile rack rides the left shoulder to balance the outline. The cockpit sits left of centre, away
from the gun. One feature pushed hard, everything else restrained: it reads as a walking field gun.

Still the gate-1 blockout (grey masses, weapon masses named wpn_*); plates and detail come in stage 2. Proportions
live in MechChassis.HarrowBody.
"""
from mathutils import Vector

from mechkit import prims

from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = True
BEVEL = 0.0


def build(rig):
    kit.plantigrade_legs(rig, thigh=(1.8, 1.9), shin_bottom=(1.8, 2.2))
    kit.pelvis(rig, width=4.4)
    put, P = kit.put, prims.profile_x

    put(rig, "Torso", "Torso", "centre",
        P([(-1.5, 0.0), (1.4, 0.0), (1.9, 1.2), (1.7, 2.7), (0.8, 3.6), (-1.2, 3.6), (-1.8, 2.5)], 2.5, "centre", chamfer=0.14))
    kit.pair_on_centre(rig, "Torso", "side",
                       lambda s: P([(-1.35, 0.35), (1.15, 0.35), (1.6, 1.3), (1.45, 2.7), (0.5, 3.3), (-1.2, 3.3), (-1.6, 2.3)],
                                   1.6, "side", chamfer=0.14), x=2.05)
    # The waist: the torso's underside steps down onto the twist ring instead of ending in a flat plate above it.
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((1.9, 2.4), (3.4, 3.1), 0.45, "waist", chamfer=0.1), at=(0, -0.05, -0.4))
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.35), (0.6, -0.3), (0.35, 0.35), (-0.5, 0.5)], 1.3, "canopy", chamfer=0.06), paint="glass")
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__centre")))
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__TorsoLeft__side")))
    # A knee cap rides the shin and slides over the end of the thigh as the knee folds.
    for side, leg in (("L", "LegLeft"), ("R", "LegRight")):
        rig.allow_clip.add(frozenset((f"Hip{side}__{leg}__thigh", f"Knee{side}__{leg}__knee_cap")))

    # Left: an ordinary arm with a fist. Right: a gun mount. Each side is its own design, so nothing here is mirrored.
    put(rig, "ShoulderL", "ArmLeft", "shoulder",
        P([(-1.2, -0.8), (1.1, -0.8), (1.35, 0.2), (0.9, 1.0), (-0.9, 1.0), (-1.35, 0.2)], 1.7, "shoulder", chamfer=0.13), at=(-0.35, 0, 0))
    put(rig, "ShoulderL", "ArmLeft", "upper_arm", prims.tapered_box((1.15, 1.3), (1.05, 1.2), 1.6, "upper", chamfer=0.1), at=(-0.45, 0, -2.1))
    put(rig, "ElbowL", "ArmLeft", "forearm",
        P([(-0.8, -0.7), (1.9, -0.6), (2.0, 0.3), (1.6, 0.9), (-0.6, 0.9), (-0.9, 0.2)], 1.3, "forearm", chamfer=0.12), at=(-0.45, 0, 0))
    put(rig, "ElbowL", "ArmLeft", "fist", prims.chamfer_box((1.2, 1.1, 1.2), 0.18, "fist"), at=(-0.45, 2.5, -0.05))

    put(rig, "ShoulderR", "ArmRight", "shoulder",
        P([(-2.0, -1.1), (1.7, -1.1), (2.3, 0.1), (1.6, 1.55), (-1.5, 1.7), (-2.3, 0.5)], 2.5, "shoulder", chamfer=0.16), at=(0.55, 0, 0.25), paint="pattern")
    put(rig, "ShoulderR", "ArmRight", "upper_arm", prims.tapered_box((1.5, 1.7), (1.4, 1.6), 1.2, "upper", chamfer=0.1), at=(0.5, 0, -1.9))
    put(rig, "ElbowR", "ArmRight", "forearm",
        P([(-1.6, 0.6), (2.6, 0.75), (2.9, 1.6), (2.4, 2.75), (-1.2, 2.75), (-1.9, 1.6)], 1.6, "forearm", chamfer=0.14), at=(0.5, 0, 0))
    put(rig, "ElbowR", "ArmRight", "cradle", prims.tapered_box((1.1, 1.4), (1.4, 1.9), 0.9, "cradle", chamfer=0.1), at=(0.5, 0.3, -0.2))
    for n in ("shoulder", "upper_arm", "forearm", "fist"):
        rig.asymmetric.add(n)

    # Weapons sit on the chassis' mounts (MechChassis.HarrowBody): the game fires from there.
    kit.cannon(rig, "R", tuple(rig.mounts[0].location + Vector((0, 0.9, 0))), calibre=0.5, length=5.4)
    kit.heavy_laser(rig, "L", tuple(rig.mounts[1].location + Vector((0, -1.1, 0.75))))
    kit.rack(rig, (-2.1, -0.6, 4.35), section="TorsoLeft", tilt=0.35, size=(2.3, 2.1, 1.4), mount_dx=0.5)
    kit.chest_guns(rig, tuple(rig.mounts[3].location), tuple(rig.mounts[4].location))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})
