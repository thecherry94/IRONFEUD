"""Barbican, assault: the "carapace" (picked at gate 1, 2026-12-12).

A low sloped shell on slab legs. The hull is a faceted dome with a wide rim that overhangs the hips; the cockpit is a
slit in the glacis; the arms are short, set under the rim, each forearm a round gun shroud for a laser. The siege
cannon rides in a cradle on top of the shell over the right shoulder, the highest thing on it; the two lasers sit side
by side under the glacis as a chin battery; the rack stands on the rear deck. It reads as armour first.

Every component is its own design: nothing here is another chassis' part at a different size. Proportions live in
MechChassis.BarbicanBody, the weapon layout in MechChassis.ApplyDesign.
"""
import math

from mechkit import greebles, masks, prims

import weapons
from chassis import harrow_kit as kit
from chassis.bascinet_kit import upright

MODEL = "Barbican"
ENVELOPE = True
BEVEL = 0.014
BEVEL_SEGMENTS = 1


def build(rig):
    put, plated, both, P = kit.put, kit.plated, kit.both, prims.profile_x
    foot = rig.data["foot"]
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]

    # Legs: slabs. A ball hip, a thigh that is a wide flat plate, a ball knee under a cap, a shin that narrows toward
    # the ankle, and a long sled of a foot with an upturned toe.
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(1.1, "hip"), paint="metal")
    plated(rig, "HipL", "LegLeft", "thigh", prims.chamfer_box((2.4, 0.95, l1 - 2.05), 0.16, "thigh"), at=(0, 0.1, -l1 / 2 + 0.1), cuts=[("x", 0.0)],
           mirror=True)
    both(rig, "KneeL", "LegLeft", "knee_ball", lambda: prims.ball(0.92, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_cap", lambda: P([(0.45, -0.85), (1.2, -0.45), (1.28, 0.5), (0.7, 0.95), (0.45, 0.6)], 1.7, "cap", chamfer=0.1),
         paint="pattern")
    plated(rig, "KneeL", "LegLeft", "shin", prims.tapered_box((1.0, 1.1), (2.1, 1.45), l2 - 1.7, "shin", chamfer=0.14), at=(0, 0, -l2 + 0.6),
           mirror=True)
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.75, "ankle"), paint="metal")
    plated(rig, "AnkleL", "LegLeft", "sled",
           P([(-heel, -h), (toe - 0.7, -h), (toe, -h + 0.75), (toe - 0.35, -h + 1.0), (toe - 1.3, -h + 0.52), (-heel + 0.3, -h + 0.58),
              (-heel, -h + 0.3)], 1.9, "sled", chamfer=0.1), cuts=[("y", 0.6)], mirror=True)
    # Necks: the armoured segments stop well short of the knee so it can fold; a narrow neck carries each to the ball.
    both(rig, "HipL", "LegLeft", "thigh_neck", lambda: prims.chamfer_box((1.0, 0.7, 0.7), 0.08, "neck"), at=(0, 0.1, -l1 + 0.95), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin_neck", lambda: prims.chamfer_box((0.9, 0.7, 0.6), 0.08, "neck"), at=(0, 0, -0.95), paint="metal")
    kit.allow(rig, "knee_cap", "thigh")
    kit.allow(rig, "knee_cap", "shin")

    # Pelvis: a round drum under the shell, and the twist ring up into it.
    put(rig, "Pelvis", "None", "pelvis_drum", upright(prims.drum(1.7, 1.5, 12, "pelvis")), at=(0, 0, 0.1), paint="metal")
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", upright(prims.drum(1.2, reach + 0.55, 18, "ring")), at=(0, 0, reach / 2))
    kit.allow(rig, "hip_ball", "pelvis_drum")
    kit.allow(rig, "thigh", "pelvis_drum")

    # The shell: three plated blocks under one outline, and the rim that overhangs everything below.
    plated(rig, "Torso", "Torso", "centre",
           P([(-3.2, 0.5), (3.0, 0.3), (3.7, 1.2), (2.6, 3.7), (1.0, 4.75), (-1.6, 4.75), (-3.1, 3.3)], 3.4, "centre", chamfer=0.25),
           cuts=[("x", 0.0), ("y", 0.2)])
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        plated(rig, "Torso", section, "side",
               P([(-3.0, 0.5), (2.8, 0.3), (3.4, 1.2), (2.3, 3.3), (0.8, 4.2), (-1.5, 4.2), (-2.9, 3.0)], 3.2, "side", chamfer=0.25, taper=0.7),
               at=(sx * 3.2, 0, 0), cuts=[("y", 0.2)])
    put(rig, "Torso", "Torso", "rim", prims.chamfer_box((9.5, 7.0, 0.46), 0.18, "rim"), at=(0, 0.1, 0.745), paint="metal")
    put(rig, "Head", "Cockpit", "canopy", P([(-0.3, -0.3), (0.4, -0.3), (0.25, 0.2), (-0.3, 0.3)], 2.2, "canopy", chamfer=0.05), paint="glass")
    kit.allow(rig, "canopy", "centre")
    kit.allow(rig, "rim", "centre")
    kit.allow(rig, "rim", "side")

    # The cannon's cradle on top of the shell, over the right shoulder.
    put(rig, "Torso", "TorsoRight", "gun_cradle", prims.chamfer_box((1.7, 3.0, 1.3), 0.2, "cradle"), at=(3.0, -0.4, 3.85), paint="pattern")
    rig.asymmetric.add("gun_cradle")
    kit.allow(rig, "gun_cradle", "side")

    # Arms: short, hanging from the edge of the rim, outboard of it so they can rise past it. A ball at the shoulder, a stub, a ball at the elbow, a round shroud with a collar.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(0.85, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "stub", prims.chamfer_box((0.9, 1.0, 1.0), 0.12, "stub"), at=(e.x / 2, e.y / 2, e.z / 2))
        put(rig, "Elbow" + side, section, "elbow_ball", prims.ball(0.75, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "shroud", kit.barrel(1.0, 2.5, "shroud", segments=12), at=(0, 0.1, 0))
        put(rig, "Elbow" + side, section, "collar", kit.barrel(1.15, 0.4, "collar", segments=12), at=(0, 1.9, 0), paint="pattern")
        rig.asymmetric.update({"shoulder_ball", "stub", "elbow_ball", "shroud", "collar"})
    kit.allow(rig, "shoulder_ball", "rim")
    kit.allow(rig, "stub", "rim")
    kit.allow(rig, "stub", "elbow_ball")
    kit.allow(rig, "stub", "shoulder_ball")

    weapons.attach(rig)
    detail(rig, l2, heel, h)


def detail(rig, l2, heel, h):
    """Machinery and scale cues, the markings' spots, and what shows once a section is shot away."""
    put, both, P = kit.put, kit.both, prims.profile_x
    back = (0, 0, math.pi)
    sh = rig.child_offset("Torso", "ShoulderL")

    # A ram behind each shin, from a lug on the shin to a lug on the sled's heel.
    both(rig, "KneeL", "LegLeft", "ram_lug", lambda: prims.drum(0.16, 0.6, 8, "lug"), at=(0, -0.72, -1.4), paint="metal")
    both(rig, "AnkleL", "LegLeft", "heel_lug", lambda: prims.drum(0.16, 0.7, 8, "lug"), at=(0, -heel + 0.6, -h + 0.6), paint="metal")
    for side in ("L", "R"):
        greebles.piston(rig, f"calf_{side.lower()}", "Knee" + side, (0, -0.72, -1.4), "Ankle" + side, (0, -heel + 0.6, -h + 0.6), 0.14, 0.08)

    # Vents across the rear of the shell, lamps under the front of the rim, an antenna on the rear deck, rails on
    # the glacis either side of the cockpit.
    for n, x in (("l", -1.0), ("r", 1.0)):
        put(rig, "Torso", "Torso", f"vent_{n}", greebles.vent(1.3, 1.0, slats=6, depth=0.2), at=(x * 0.85, -3.25, 1.6), rot=back)
        rig.asymmetric.add(f"vent_{n}")
    for n, sx, section in (("l", -1, "TorsoLeft"), ("r", 1, "TorsoRight")):
        rim, lens = greebles.lamp(0.2)
        put(rig, "Torso", section, f"lamp_{n}_rim", rim, at=(sx * 3.4, 3.6, 0.72))
        put(rig, "Torso", section, f"lamp_{n}_lens", lens, at=(sx * 3.4, 3.6, 0.72))
        put(rig, "Torso", section, f"rail_{n}", greebles.rail(1.4, standoff=0.22), at=(sx * 1.2, 2.72, 3.6), rot=(1.0, 0, 0))
        rig.asymmetric.update({f"lamp_{n}_rim", f"lamp_{n}_lens", f"rail_{n}"})
    put(rig, "Torso", "TorsoLeft", "antenna", greebles.antenna(2.4), at=(-3.2, -1.6, 4.1))
    rig.asymmetric.add("antenna")

    # Unit numbers on the flanks of the shell.
    for n, sx in (("l", -1), ("r", 1)):
        greebles.decal(rig, f"flank_{n}", "Torso", (sx * 4.75, -0.6, 2.2), (sx, 0, 0.45), 1.2)

    # What shows on a wreck: arm stumps, severed cables on every wound, the canopy shot out.
    def wires(joint, section, name, at, rot, count, length, spread, seed):
        for k, paint in enumerate(("pattern", "metal")):
            bundle = greebles.cables(count - k, length, spread, seed=seed * 2 + k, paint=paint)
            bundle.location, bundle.rotation_euler = at, rot
            rig.part(joint, section, f"{name}_{'ab'[k]}", bundle, wreck=True, space="local")
            rig.asymmetric.add(f"{name}_{'ab'[k]}")

    for side, sx, arm, torso, leg in (("l", -1, "ArmLeft", "TorsoLeft", "LegLeft"), ("r", 1, "ArmRight", "TorsoRight", "LegRight")):
        outward = (0, 0, -sx * math.pi / 2)
        stump = prims.drum(0.6, 0.6, 10, "stump")
        masks.paint(stump, "metal")
        stump["finish"] = "plain"
        stump.location = (sx * (abs(sh.x) - 0.3), sh.y, sh.z)
        rig.part("Torso", arm, f"stump_{side}", stump, wreck=True, space="local")
        wires("Torso", arm, f"wires_arm_{side}", (sx * (abs(sh.x) + 0.05), sh.y, sh.z + 0.1), outward, 5, 1.1, 0.7, 111 + sx)
        wires("Torso", torso, f"wires_front_{side}", (sx * 3.2, 2.3, 2.4), (0, 0, 0), 6, 1.5, 1.8, 121 + sx)
        wires("Torso", torso, f"wires_flank_{side}", (sx * 4.3, 0.0, 2.3), outward, 5, 1.4, 2.2, 131 + sx)
        wires("Hip" + side.upper(), leg, "wires_thigh", (0, 0.58, -1.0), (0, 0, 0), 4, 0.8, 1.6, 141 + sx)
        wires("Knee" + side.upper(), leg, "wires_shin", (0, 0.7, -1.0), (0, 0, 0), 3, 0.8, 1.0, 151 + sx)
    shell = P([(-0.3, -0.3), (0.4, -0.3), (0.25, 0.2), (-0.3, 0.3)], 2.2, "canopy", chamfer=0.05)
    masks.paint(shell, "metal")
    shell["finish"] = "plain"
    rig.part("Head", "Cockpit", "canopy", shell, wreck=True, space="local")
