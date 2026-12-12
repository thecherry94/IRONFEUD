"""Bascinet, medium: the "jumper" (picked at gate 1, 2026-12-12), built around its jump jets.

Long open legs under a short V-shaped torso: wide, high shoulder yokes carrying two tall jet nacelles that stand
above everything, a narrow waist, a small head sunk forward between the nacelles. Slim strut arms with small claws,
the guns slung under the forearms. It reads as fast and airborne. Every component is its own design: nothing here is
another chassis' part at a different size. Proportions live in MechChassis.BascinetBody.
"""
import math

from mechkit import greebles, masks, prims

import weapons
from chassis import bascinet_kit as bk
from chassis import harrow_kit as kit

MODEL = "Bascinet"
ENVELOPE = True
BEVEL = 0.012
BEVEL_SEGMENTS = 1


NACELLE_X = 1.8


def build(rig):
    put, plated, both, P = kit.put, kit.plated, kit.both, prims.profile_x
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length

    # Legs: the open landing gear, with a fairing over the thigh beams, a shin guard and a knee disc in the pattern colour.
    bk.legs_strut(rig, pelvis=False)
    both(rig, "HipL", "LegLeft", "plate_thigh",
         lambda: P([(0.28, -l1 + 0.85), (0.5, -l1 + 1.05), (0.58, -1.0), (0.28, -0.8)], 1.25, "fairing", chamfer=0.05))
    both(rig, "KneeL", "LegLeft", "plate_shin",
         lambda: P([(0.18, -0.95), (0.66, -1.1), (0.62, -l2 + 0.95), (0.18, -l2 + 0.75)], 0.95, "guard", chamfer=0.05))
    both(rig, "KneeL", "LegLeft", "knee_disc", lambda: prims.drum(0.6, 0.12, 12, "disc"), at=(-0.71, 0, 0), paint="pattern")
    kit.allow(rig, "plate_thigh", "plate_shin")
    kit.allow(rig, "hip_drum", "pelvis")

    # Pelvis: a narrow keel between the hips, and the twist ring up into the torso.
    plated(rig, "Pelvis", "None", "pelvis",
           P([(-0.85, -0.25), (0.6, -0.55), (0.95, 0.1), (0.55, 0.55), (-0.7, 0.55), (-1.0, 0.2)], 1.52, "keel", chamfer=0.1), cuts=[("x", 0.0)])
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", bk.upright(prims.drum(0.72, reach + 0.6, 16, "ring")), at=(0, 0, reach / 2))

    # The chest: a V from the front, three armoured blocks.
    plated(rig, "Torso", "Torso", "centre",
           P([(-0.9, 0.02), (0.8, 0.02), (1.5, 0.9), (1.55, 1.75), (0.9, 2.35), (-1.0, 2.45), (-1.35, 1.6)], 1.5, "centre", chamfer=0.12),
           cuts=[("z", 1.05), ("x", 0.0)])
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        plated(rig, "Torso", section, "side",
               P([(-0.9, 0.75), (0.8, 0.6), (1.35, 1.25), (1.25, 2.0), (0.7, 2.4), (-1.0, 2.5), (-1.3, 1.7)], 1.45, "side", chamfer=0.12),
               at=(sx * 1.48, 0, 0), cuts=[("z", 1.52)])
    put(rig, "Head", "Cockpit", "helmet", P([(-0.6, -0.3), (0.6, -0.32), (0.85, 0.0), (0.5, 0.42), (-0.5, 0.5)], 1.05, "helmet", chamfer=0.07))
    put(rig, "Head", "Cockpit", "canopy", P([(0.45, -0.1), (0.9, 0.0), (0.62, 0.36), (0.42, 0.33)], 0.85, "canopy", chamfer=0.03), paint="glass")
    kit.allow(rig, "canopy", "helmet")
    kit.allow(rig, "helmet", "centre")

    # Shoulder yokes and the nacelles behind them: fixed to the torso, the top of the silhouette. Each nacelle is a
    # dark jet tube inside a shell (the shell goes with the side torso's armour), an intake lip and a nozzle.
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section, n in ((-1, "TorsoLeft", "l"), (1, "TorsoRight", "r")):
        plated(rig, "Torso", section, "yoke", prims.chamfer_box((1.3, 1.5, 0.8), 0.14, "yoke"), at=(sx * (abs(sh.x) - 0.25), sh.y - 0.1, sh.z + 0.57))
        x, y, z, tilt, length = sx * NACELLE_X, -1.2, 2.45, -0.15, 2.5
        put(rig, "Torso", section, f"nacelle_{n}_core", bk.upright(prims.drum(0.56, length, 12, "tube")), at=(x, y, z), rot=(tilt, 0, 0), paint="metal")
        put(rig, "Torso", section, f"plate_nacelle_{n}", bk.upright(prims.drum(0.72, length - 0.5, 12, "shell")), at=(x, y, z), rot=(tilt, 0, 0))
        up = (0, -math.sin(tilt), math.cos(tilt))  # the nacelle's axis in the torso frame
        put(rig, "Torso", section, f"nacelle_{n}_band", bk.upright(prims.drum(0.78, 0.34, 12, "band")),
            at=(x, y + up[1] * 0.75, z + up[2] * 0.75), rot=(tilt, 0, 0), paint="pattern")
        put(rig, "Torso", section, f"nacelle_{n}_lip", bk.upright(prims.drum(0.8, 0.16, 12, "lip")),
            at=(x, y + up[1] * (length / 2 - 0.2), z + up[2] * (length / 2 - 0.2)), rot=(tilt, 0, 0), paint="metal")
        put(rig, "Torso", section, f"nacelle_{n}_nozzle", bk.upright(prims.drum(0.46, 0.5, 10, "nozzle")),
            at=(x, y - up[1] * (length / 2 + 0.15), z - up[2] * (length / 2 + 0.15)), rot=(tilt, 0, 0), paint="metal")
        for part in ("core", "band", "lip", "nozzle"):
            rig.asymmetric.add(f"nacelle_{n}_{part}")
        rig.asymmetric.add(f"plate_nacelle_{n}")
        for a in (f"nacelle_{n}", f"plate_nacelle_{n}"):
            kit.allow(rig, a, "side")
            kit.allow(rig, a, "yoke")
            kit.allow(rig, a, f"nacelle_{n}")
        kit.allow(rig, "shoulder_ball", "yoke")

    arms(rig)
    weapons.attach(rig)
    detail(rig)


def arms(rig):
    """Strut arms, echoing the legs: a ball at the shoulder, an upper arm of two rods under a narrow guard, an elbow
    drum, a rail of a forearm the gun hangs under, and a two-pronged claw."""
    put, P = kit.put, prims.profile_x
    for side, section, sx in (("L", "ArmLeft", -1.0), ("R", "ArmRight", 1.0)):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(0.58, "shoulder"))
        for n, y in (("a", -0.2), ("b", 0.2)):
            put(rig, "Shoulder" + side, section, f"upper_rod_{n}", bk.upright(prims.drum(0.13, drop - 0.8, 8, "rod")),
                at=(e.x, e.y + y, -drop / 2 - 0.05), paint="metal")
        put(rig, "Shoulder" + side, section, "plate_upper_arm", prims.tapered_box((0.2, 0.75), (0.24, 0.85), drop - 0.75, "guard", chamfer=0.05),
            at=(e.x + sx * 0.2, e.y, -drop + 0.28))
        put(rig, "Elbow" + side, section, "elbow_drum", prims.drum(0.4, 0.7, 12, "elbow"))
        put(rig, "Elbow" + side, section, "forearm_rail", prims.chamfer_box((0.5, 1.8, 0.34), 0.07, "rail"), at=(0, 1.2, 0.02), paint="metal")
        put(rig, "Elbow" + side, section, "plate_forearm",
            P([(0.25, -0.2), (1.95, -0.14), (2.05, 0.2), (1.7, 0.42), (0.25, 0.36)], 0.16, "guard", chamfer=0.04), at=(sx * 0.33, 0, 0.02))
        put(rig, "Elbow" + side, section, "gun_hanger", prims.chamfer_box((0.3, 0.6, 0.55), 0.05, "hanger"), at=(0, 1.0, -0.33), paint="metal")
        for n, x in (("a", -0.17), ("b", 0.17)):
            put(rig, "Elbow" + side, section, f"claw_{n}",
                P([(2.0, -0.12), (2.75, -0.2), (2.8, -0.05), (2.3, 0.2), (2.0, 0.18)], 0.14, "claw", chamfer=0.03), at=(x, 0, 0.02), paint="metal")
        for n in ("shoulder_ball", "upper_rod_a", "upper_rod_b", "plate_upper_arm", "elbow_drum", "forearm_rail", "plate_forearm", "claw_a", "claw_b", "gun_hanger"):
            rig.asymmetric.add(n)
    kit.allow(rig, "upper_rod", "shoulder_ball")
    kit.allow(rig, "upper_rod", "elbow_drum")
    kit.allow(rig, "plate_upper_arm", "elbow_drum")


def detail(rig):
    """Machinery and scale cues, the markings' spots, and what shows once a section is shot away."""
    put, P = kit.put, prims.profile_x
    back = (0, 0, math.pi)
    sh = rig.child_offset("Torso", "ShoulderL")
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length

    # A ram down each calf, behind the blade, with a lug at each end.
    kit.both(rig, "KneeL", "LegLeft", "ram_lug", lambda: prims.drum(0.14, 0.44, 8, "lug"), at=(0, -0.92, -1.5), paint="metal")
    kit.both(rig, "AnkleL", "LegLeft", "heel_lug", lambda: prims.drum(0.14, 0.6, 8, "lug"), at=(0, -0.62, -0.2), paint="metal")
    for side in ("L", "R"):
        # From the tip of the shin fin down to a lug on the heel spur.
        greebles.piston(rig, f"calf_{side.lower()}", "Knee" + side, (0, -0.92, -1.5), "Ankle" + side, (0, -0.62, -0.2), 0.1, 0.06)

    # A vent low on the back of the centre torso, a lamp on each side of the chest, an antenna on the left yoke, a
    # brow over the canopy.
    put(rig, "Torso", "Torso", "vent", greebles.vent(1.0, 0.8, slats=5, depth=0.16), at=(0, -1.18, 1.1), rot=back)
    for n, sx, section in (("l", -1, "TorsoLeft"), ("r", 1, "TorsoRight")):
        rim, lens = greebles.lamp(0.14)
        put(rig, "Torso", section, f"lamp_{n}_rim", rim, at=(sx * 1.7, 1.3, 1.75))
        put(rig, "Torso", section, f"lamp_{n}_lens", lens, at=(sx * 1.7, 1.3, 1.75))
        rig.asymmetric.update({f"lamp_{n}_rim", f"lamp_{n}_lens"})
    put(rig, "Torso", "TorsoLeft", "antenna", greebles.antenna(1.9), at=(-(abs(sh.x) - 0.5), 0.45, sh.z + 1.03))
    put(rig, "Head", "Cockpit", "brow", prims.chamfer_box((0.95, 0.5, 0.1), 0.03, "brow"), at=(0, 0.5, 0.42), rot=(-0.35, 0, 0), paint="metal")
    kit.allow(rig, "brow", "helmet")
    kit.allow(rig, "brow", "canopy")
    rig.asymmetric.update({"antenna", "vent"})

    # Unit numbers on the outer faces of the nacelles.
    for n, sx in (("l", -1), ("r", 1)):
        greebles.decal(rig, f"nacelle_{n}", "Torso", (sx * (NACELLE_X + 0.74), -1.27, 2.4), (sx, 0, 0), 0.7)

    # What shows on a wreck: arm stumps, severed cables on every wound, the canopy shot out.
    def wires(joint, section, name, at, rot, count, length, spread, seed):
        for k, paint in enumerate(("pattern", "metal")):
            bundle = greebles.cables(count - k, length, spread, seed=seed * 2 + k, paint=paint)
            bundle.location, bundle.rotation_euler = at, rot
            rig.part(joint, section, f"{name}_{'ab'[k]}", bundle, wreck=True, space="local")
            rig.asymmetric.add(f"{name}_{'ab'[k]}")

    for side, sx, arm, torso, leg in (("l", -1, "ArmLeft", "TorsoLeft", "LegLeft"), ("r", 1, "ArmRight", "TorsoRight", "LegRight")):
        outward = (0, 0, -sx * math.pi / 2)
        stump = prims.drum(0.42, 0.5, 10, "stump")
        masks.paint(stump, "metal")
        stump["finish"] = "plain"
        stump.location = (sx * (abs(sh.x) - 0.2), sh.y, sh.z)
        rig.part("Torso", arm, f"stump_{side}", stump, wreck=True, space="local")
        wires("Torso", arm, f"wires_arm_{side}", (sx * (abs(sh.x) + 0.05), sh.y, sh.z + 0.1), outward, 4, 0.9, 0.5, 61 + sx)
        wires("Torso", torso, f"wires_front_{side}", (sx * 1.48, 1.25, 2.0), (0, 0, 0), 5, 1.1, 1.0, 71 + sx)
        wires("Torso", torso, f"wires_flank_{side}", (sx * 2.2, 0.0, 1.9), outward, 4, 1.0, 1.2, 81 + sx)
        wires("Hip" + side.upper(), leg, "wires_thigh", (0, 0.28, -1.2), (0, 0, 0), 3, 0.8, 0.9, 91 + sx)
        wires("Knee" + side.upper(), leg, "wires_shin", (0, 0.35, -1.1), (0, 0, 0), 3, 0.7, 0.6, 101 + sx)
    shell = P([(0.45, -0.1), (0.9, 0.0), (0.62, 0.36), (0.42, 0.33)], 0.85, "canopy", chamfer=0.03)
    masks.paint(shell, "metal")
    shell["finish"] = "plain"
    rig.part("Head", "Cockpit", "canopy", shell, wreck=True, space="local")
