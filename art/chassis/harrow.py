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
BEVEL = 0.012


def build(rig):
    kit.plantigrade_legs(rig, thigh=(1.8, 1.9), shin_bottom=(1.8, 2.2))
    kit.pelvis(rig, width=4.4)
    put, plated, P = kit.put, kit.plated, prims.profile_x

    # The chest: three armoured blocks, the damage model made visible (centre torso, a side torso either side).
    plated(rig, "Torso", "Torso", "centre",
           P([(-1.5, 0.0), (1.4, 0.0), (1.9, 1.2), (1.7, 2.7), (0.8, 3.6), (-1.2, 3.6), (-1.8, 2.5)], 2.5, "centre", chamfer=0.14),
           cuts=[("x", -0.55), ("x", 0.55), ("z", 1.25)])
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        plated(rig, "Torso", section, "side",
               P([(-1.35, 0.35), (1.15, 0.35), (1.6, 1.3), (1.45, 2.7), (0.5, 3.3), (-1.2, 3.3), (-1.6, 2.3)], 1.6, "side", chamfer=0.14),
               at=(sx * 2.05, 0, 0), cuts=[("z", 1.3), ("y", -0.2)])
    # The waist: the torso's underside steps down onto the twist ring instead of ending in a flat plate above it.
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((1.9, 2.4), (3.4, 3.1), 0.45, "waist", chamfer=0.1), at=(0, -0.05, -0.4),
        paint="metal")
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.35), (0.6, -0.3), (0.35, 0.35), (-0.5, 0.5)], 1.3, "canopy", chamfer=0.06), paint="glass")

    # Left: an ordinary arm with a fist. Right: a gun mount. Each side is its own design, so nothing here is mirrored.
    plated(rig, "ShoulderL", "ArmLeft", "shoulder",
           P([(-1.2, -0.8), (1.1, -0.8), (1.35, 0.2), (0.9, 1.0), (-0.9, 1.0), (-1.35, 0.2)], 1.7, "shoulder", chamfer=0.13), at=(-0.35, 0, 0))
    plated(rig, "ShoulderL", "ArmLeft", "upper_arm", prims.tapered_box((1.15, 1.3), (1.05, 1.2), 1.6, "upper", chamfer=0.1), at=(-0.45, 0, -2.1))
    plated(rig, "ElbowL", "ArmLeft", "forearm",
           P([(-0.8, -0.7), (1.9, -0.6), (2.0, 0.3), (1.6, 0.9), (-0.6, 0.9), (-0.9, 0.2)], 1.3, "forearm", chamfer=0.12), at=(-0.45, 0, 0),
           cuts=[("y", 0.6)])
    put(rig, "ElbowL", "ArmLeft", "fist", prims.chamfer_box((1.2, 1.1, 1.2), 0.18, "fist"), at=(-0.45, 2.5, -0.05), paint="metal")

    plated(rig, "ShoulderR", "ArmRight", "shoulder",
           P([(-2.0, -1.1), (1.7, -1.1), (2.3, 0.1), (1.6, 1.45), (-1.5, 1.6), (-2.3, 0.5)], 2.5, "shoulder", chamfer=0.16), at=(0.55, 0, 0.2),
           paint="pattern", cuts=[("x", 0.0), ("y", 0.0)])
    plated(rig, "ShoulderR", "ArmRight", "upper_arm", prims.tapered_box((1.3, 1.6), (1.25, 1.5), 1.2, "upper", chamfer=0.1), at=(0.7, 0, -1.9))
    plated(rig, "ElbowR", "ArmRight", "forearm",
           P([(-1.6, 0.6), (2.6, 0.75), (2.9, 1.6), (2.4, 2.75), (-1.2, 2.75), (-1.9, 1.6)], 1.6, "forearm", chamfer=0.14), at=(0.5, 0, 0),
           cuts=[("y", 0.4), ("y", 1.7)])
    put(rig, "ElbowR", "ArmRight", "cradle", prims.tapered_box((1.1, 1.4), (1.4, 1.9), 0.9, "cradle", chamfer=0.1), at=(0.5, 0.3, -0.2),
        paint="metal")
    for n in ("shoulder", "upper_arm", "forearm"):
        rig.asymmetric.update({n + "_core", "plate_" + n})
    rig.asymmetric.add("fist")

    # Weapons sit on the chassis' mounts (MechChassis.HarrowBody): the game fires from there.
    kit.cannon(rig, "R", tuple(rig.mounts[0].location + Vector((0, 0.9, 0))), calibre=0.5, length=5.4)
    kit.heavy_laser(rig, "L", tuple(rig.mounts[1].location + Vector((0, -1.1, 0.75))))
    kit.rack(rig, (-2.1, -0.6, 4.35), section="TorsoLeft", tilt=0.35, size=(2.3, 2.1, 1.4), mount_dx=0.5)
    kit.chest_guns(rig, tuple(rig.mounts[3].location), tuple(rig.mounts[4].location))
    rig.asymmetric.update({"wpn_rack", "wpn_rack_mount", "wpn_chest_laser", "wpn_chest_mg_a", "wpn_chest_mg_b"})

    # Designed overlaps that grow as the joints move: the canopy is sunk into the chest and nods with the aim; a knee
    # cap rides the shin and slides over the end of the thigh.
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "canopy", "side")
    kit.allow(rig, "knee_cap", "thigh")
