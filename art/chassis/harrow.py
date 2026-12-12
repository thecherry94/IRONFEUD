"""Harrow, heavy: the "gun shoulder" (picked at gate 1, 2026-12-11).

An upright humanoid built around its cannon: the right arm is all gun, carried high from an oversized shoulder
housing, with the barrel reaching far past the chest. The left arm is an ordinary arm with a fist and the laser on
its forearm; the missile rack rides the left shoulder to balance the outline. The cockpit sits left of centre, away
from the gun. One feature pushed hard, everything else restrained: it reads as a walking field gun.

Still the gate-1 blockout (grey masses, weapon masses named wpn_*); plates and detail come in stage 2. Proportions
live in MechChassis.HarrowBody.
"""
import math

from mathutils import Vector

from mechkit import greebles, masks, prims

import weapons
from chassis import harrow_kit as kit

MODEL = "Harrow"
ENVELOPE = True
BEVEL = 0.014
BEVEL_SEGMENTS = 1  # a single 45 degree bevel per edge: 71 parts must fit 80,000 triangles


def build(rig):
    kit.plantigrade_legs(rig, thigh=(1.8, 1.9))
    kit.pelvis(rig, width=1.7)  # between the hips, not over them: a thigh must be free to swing up
    put, plated, P = kit.put, kit.plated, prims.profile_x

    # The chest: three armoured blocks, the damage model made visible (centre torso, a side torso either side).
    plated(rig, "Torso", "Torso", "centre",
           P([(-1.5, 0.0), (1.4, 0.0), (1.9, 1.2), (1.7, 2.7), (0.8, 3.6), (-1.2, 3.6), (-1.8, 2.5)], 2.5, "centre", chamfer=0.14),
           cuts=[("x", -0.55), ("x", 0.55), ("z", 1.25)])
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        plated(rig, "Torso", section, "side",
               P([(-1.35, 0.35), (1.15, 0.35), (1.6, 1.3), (1.45, 2.7), (0.5, 3.3), (-1.2, 3.3), (-1.6, 2.3)], 1.6, "side", chamfer=0.14),
               at=(sx * 2.17, 0, 0), cuts=[("z", 1.3), ("y", -0.2)])
    # The waist: the torso's underside steps down onto the twist ring instead of ending in a flat plate above it.
    put(rig, "Torso", "Torso", "waist", prims.tapered_box((1.9, 2.4), (3.4, 3.1), 0.45, "waist", chamfer=0.1), at=(0, -0.05, -0.4),
        paint="metal")
    put(rig, "Head", "Cockpit", "canopy", P([(-0.5, -0.35), (0.6, -0.3), (0.35, 0.35), (-0.5, 0.5)], 1.3, "canopy", chamfer=0.06), paint="glass")

    # Shoulders. The big angular housings are part of the torso and do not move: the arm hangs from a plain ball joint
    # under the housing (the ball's top is socketed into it), so aim, arm yaw and the springs turn only the ball and the arm. (A housing
    # that rode the arm swept into the torso side; a faceted ball that could turn looked like a medicine ball.)
    # Each housing's underside rises toward the back, so the upper arm can swing back under it when the arm aims down.
    # The gun-side housing is the signature: large, in the pattern colour, its front raked back so the gun can rise.
    # Left: an ordinary arm with a fist. Right: the gun arm. Each side is its own design, so nothing is mirrored.
    sh = rig.child_offset("Torso", "ShoulderL")
    plated(rig, "Torso", "TorsoLeft", "pauldron",
           P([(-0.6, 0.05), (0.75, 0.05), (0.6, 0.55), (0.1, 1.15), (-1.0, 1.2), (-1.5, 0.7), (-1.4, 0.35)], 1.75, "pauldron", chamfer=0.13),
           at=(sh.x - 0.1, sh.y, sh.z), cuts=[("y", -0.4)])
    put(rig, "ShoulderL", "ArmLeft", "shoulder_ball", prims.ball(0.7, "shoulder"))
    plated(rig, "ShoulderL", "ArmLeft", "upper_arm", prims.tapered_box((1.0, 1.1), (0.4, 0.4), 1.22, "upper", chamfer=0.06), at=(-0.4, 0, -1.9))
    put(rig, "ElbowL", "ArmLeft", "elbow_drum", prims.drum(0.55, 1.35, 12, "elbow"), at=(-0.45, 0, 0))
    plated(rig, "ElbowL", "ArmLeft", "forearm",
           P([(0.35, -0.65), (1.9, -0.6), (2.0, 0.3), (1.6, 0.85), (0.35, 0.85)], 1.3, "forearm", chamfer=0.12), at=(-0.45, 0, 0),
           cuts=[("y", 1.1)])
    put(rig, "ElbowL", "ArmLeft", "fist", prims.chamfer_box((1.2, 1.1, 1.2), 0.18, "fist"), at=(-0.45, 2.5, -0.05), paint="metal")

    plated(rig, "Torso", "TorsoRight", "gun_pauldron",
           P([(-0.8, 0.0), (0.6, 0.0), (0.3, 0.85), (-0.3, 1.7), (-1.6, 1.8), (-2.4, 1.05), (-2.2, 0.5)], 2.6, "pauldron", chamfer=0.16),
           at=(-sh.x + 0.25, sh.y, sh.z), paint="pattern", cuts=[("x", 0.0), ("y", -1.0)])
    put(rig, "ShoulderR", "ArmRight", "shoulder_ball", prims.ball(0.85, "shoulder"))
    plated(rig, "ShoulderR", "ArmRight", "upper_arm", prims.tapered_box((1.05, 1.15), (0.44, 0.44), 1.13, "upper", chamfer=0.06), at=(0.5, 0, -1.95))
    put(rig, "ElbowR", "ArmRight", "elbow_drum", prims.drum(0.62, 1.5, 12, "elbow"), at=(0.5, 0, 0))
    # The gun cradle rises from the elbow in front of the shoulder and carries the gun housing high.
    put(rig, "ElbowR", "ArmRight", "cradle", P([(0.3, -0.5), (1.5, -0.4), (2.3, 0.9), (2.3, 1.2), (1.2, 1.2), (0.3, 0.4)], 1.2, "cradle", chamfer=0.1),
        at=(0.5, 0, 0), paint="metal")
    plated(rig, "ElbowR", "ArmRight", "forearm",
           P([(1.4, 1.1), (3.0, 1.1), (3.2, 1.75), (2.8, 2.4), (1.4, 2.4)], 1.5, "forearm", chamfer=0.14), at=(0.5, 0, 0),
           cuts=[("y", 2.1)])
    for n in ("upper_arm", "forearm"):
        rig.asymmetric.update({n + "_core", "plate_" + n})
    rig.asymmetric.update({"fist", "cradle", "elbow_drum", "shoulder_ball"})

    # The loadout's weapon models on their mounts (MechChassis.HarrowBody), for review and validation only: the game
    # attaches the same models itself (assets/weapons).
    weapons.attach(rig)

    detail(rig)

    # Designed overlaps that grow as the joints move: the canopy is sunk into the chest and nods with the aim; a knee
    # cap rides the shin and slides over the end of the thigh.
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "canopy", "side")
    kit.allow(rig, "knee_cap", "thigh")


def detail(rig):
    """Machinery and scale cues: rams at the leg joints, vents on the back, lamps, an antenna, rails, bolts, the
    canopy frame, and the stumps that show once an arm is shot off."""
    import math
    put = kit.put
    back = (0, 0, math.pi)
    shoulder = rig.child_offset("Torso", "ShoulderL")

    # Leg rams: behind the thigh from the hip to the knee joint, and up the calf.
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    for side in ("L", "R"):
        greebles.piston(rig, f"thigh_{side.lower()}", "Hip" + side, (0, -0.95, -0.5), "Knee" + side, (0, -0.55, -0.55), 0.16, 0.09)
        greebles.piston(rig, f"calf_{side.lower()}", "Knee" + side, (0, -0.45, -1.0), "Ankle" + side, (0, -0.95, -0.3), 0.13, 0.075)

    # Vents: two on the back of the centre torso, one on the back of each side torso.
    for sx in (-0.62, 0.62):
        put(rig, "Torso", "Torso", f"vent_{'l' if sx < 0 else 'r'}", greebles.vent(0.95, 1.0, slats=6, depth=0.18), at=(sx, -1.74, 1.25), rot=back)
    put(rig, "Torso", "TorsoLeft", "vent", greebles.vent(1.0, 0.7, slats=4, depth=0.18), at=(-1.95, -1.5, 1.05), rot=back)
    put(rig, "Torso", "TorsoRight", "vent", greebles.vent(1.0, 0.7, slats=4, depth=0.18), at=(1.95, -1.5, 1.05), rot=back)

    # The canopy frame: a brow and a sill around the glass.
    head = rig.child_offset("Torso", "Head")
    put(rig, "Head", "Cockpit", "brow", prims.chamfer_box((1.6, 0.9, 0.16), 0.04, "brow"), at=(0, 0.1, 0.5), rot=(-0.12, 0, 0), paint="metal")
    put(rig, "Head", "Cockpit", "sill", prims.chamfer_box((1.6, 0.5, 0.14), 0.04, "sill"), at=(0, 0.35, -0.38), paint="metal")
    kit.allow(rig, "brow", "centre")
    kit.allow(rig, "brow", "side")
    kit.allow(rig, "sill", "centre")
    kit.allow(rig, "sill", "side")

    # Lamps low on the right of the chest, an antenna behind the cockpit, a rail on each side torso.
    for i, x in enumerate((0.75, 1.15)):
        rim, lens = greebles.lamp(0.16)
        put(rig, "Torso", "Torso", f"lamp_{i}_rim", rim, at=(x, 1.62, 0.45))
        put(rig, "Torso", "Torso", f"lamp_{i}_lens", lens, at=(x, 1.62, 0.45))
    put(rig, "Torso", "Torso", "antenna", greebles.antenna(2.2), at=(0.9, -1.0, 3.62))
    # Rails on the lower front of the side torsos, clear of the arms' sweep.
    put(rig, "Torso", "TorsoLeft", "rail", greebles.rail(1.0, standoff=0.2), at=(-2.05, 1.4, 0.85), rot=(0.4, 0, 0))
    put(rig, "Torso", "TorsoRight", "rail", greebles.rail(1.0, standoff=0.2), at=(2.05, 1.4, 0.85), rot=(0.4, 0, 0))

    # Stumps: what is left at the shoulder when an arm is gone (shown by the game once the arm section is destroyed).
    for side, sx, section in (("l", -1, "ArmLeft"), ("r", 1, "ArmRight")):
        stump = prims.drum(0.6, 0.7, 10, "stump")
        masks.paint(stump, "metal")
        stump["finish"] = "plain"
        stump.location = (sx * (abs(shoulder.x) - 0.45), shoulder.y, shoulder.z)
        rig.part("Torso", section, f"stump_{side}", stump, wreck=True, space="local")
    # Unit numbers on the outer faces of the shoulder housings.
    greebles.decal(rig, "shoulder_l", "Torso", (-4.3, -0.35, 3.35), (-1, 0, 0), 0.75)
    greebles.decal(rig, "shoulder_r", "Torso", (4.88, -0.9, 3.65), (1, 0, 0), 1.1)

    # Severed cables: they show where a section has been shot away (wreck parts), some in the pattern colour.
    def wires(joint, section, name, at, rot, count, length, spread, seed):
        for k, paint in enumerate(("pattern", "metal")):
            bundle = greebles.cables(count - k, length, spread, seed=seed * 2 + k, paint=paint)
            bundle.location, bundle.rotation_euler = at, rot
            rig.part(joint, section, f"{name}_{'ab'[k]}", bundle, wreck=True, space="local")
            rig.asymmetric.add(f"{name}_{'ab'[k]}")  # torn at random: no two bundles alike

    for side, sx, arm, torso, leg in (("l", -1, "ArmLeft", "TorsoLeft", "LegLeft"), ("r", 1, "ArmRight", "TorsoRight", "LegRight")):
        outward = (0, 0, -sx * math.pi / 2)
        wires("Torso", arm, f"wires_arm_{side}", (sx * (abs(shoulder.x) + 0.3), shoulder.y, shoulder.z + 0.15), outward, 4, 1.2, 0.7, 11 + sx)
        wires("Torso", torso, f"wires_front_{side}", (sx * 2.17, 1.59, 2.5), (0, 0, 0), 5, 1.4, 1.2, 21 + sx)
        wires("Torso", torso, f"wires_flank_{side}", (sx * 2.97, 0.1, 2.3), outward, 4, 1.2, 1.6, 31 + sx)
        wires("Hip" + side.upper(), leg, "wires_thigh", (0, 0.99, -0.9), (0, 0, 0), 3, 0.9, 1.2, 41 + sx)
        wires("Knee" + side.upper(), leg, "wires_shin", (0, 0.9, -0.9), (0, 0, 0), 3, 0.8, 1.2, 51 + sx)

    # The canopy shot out: the same shape as a dark, glassless shell (it replaces the glass once the cockpit is lost).
    shell = prims.profile_x([(-0.5, -0.35), (0.6, -0.3), (0.35, 0.35), (-0.5, 0.5)], 1.3, "canopy", chamfer=0.06)
    masks.paint(shell, "metal")
    shell["finish"] = "plain"
    rig.part("Head", "Cockpit", "canopy", shell, wreck=True, space="local")
    rig.asymmetric.update({"lamp_0_rim", "lamp_0_lens", "lamp_1_rim", "lamp_1_lens", "antenna"})
