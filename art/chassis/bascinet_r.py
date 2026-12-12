"""Bascinet, roster blockout: a slim athletic humanoid. A visor helmet with a snout on a V-shaped chest over a narrow
waist; two arms with hands, the long gun carried in the right; a jump pack with two raked fins; slim legs with a
thruster bulge in each calf. Sources: the jump-capable humanoid mediums that carry a rifle."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Bascinet"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 1.15, "TorsoBaseY": 0.55, "TorsoY": 0.55,
    "HeadOffset": [0.0, 3.3, -0.3], "ShoulderOffset": [2.15, 2.45, 0.0], "ElbowOffset": [0.25, -1.9, -0.1],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "ChestLeft", 4: "ChestRight"},
    "Mounts": {0: [0.0, -0.57, -0.47], 1: [0.0, 0.5, -0.9], 2: [0.0, 3.15, 1.6], 3: [-0.75, 1.9, -1.0], 4: [0.6, 0.7, -0.75]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: athletic. A tapering thigh, a ball knee under a pad, a calf with a thruster bulge behind, a wedge foot.
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(0.6, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.loft([(0.3, 1.0, 1.1, 0, 0.7), (1.0, 1.15, 1.3, 0.05, 0.7), (l1 - 0.5, 0.75, 0.8, 0, 0.7)], "thigh"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "knee_ball", lambda: prims.ball(0.48, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_pad", lambda: P([(0.3, -0.5), (0.7, -0.3), (0.72, 0.3), (0.3, 0.55)], 0.8, "pad", chamfer=0.06))
    both(rig, "KneeL", "LegLeft", "calf", lambda: prims.loft([(0.4, 0.8, 0.85, 0, 0.7), (1.2, 1.0, 1.5, -0.25, 0.7), (l2 - 0.2, 0.65, 0.7, 0, 0.7)], "calf"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "calf_nozzle", lambda: rk.upright(prims.drum(0.3, 0.4, 8, "nozzle")), at=(0, -0.62, -2.2), paint="metal")
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.42, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "foot", lambda: P([(-heel + 0.3, -h), (toe, -h), (toe, -h + 0.2), (0.4, -0.05), (-0.3, -0.05)], 1.1, "foot", chamfer=0.07))
    both(rig, "AnkleL", "LegLeft", "heel_spur", lambda: P([(-0.2, -0.25), (-heel, -h), (-heel + 0.35, -h), (0.1, -0.15)], 0.5, "spur", chamfer=0.05), paint="metal")
    put(rig, "Pelvis", "None", "pelvis", prims.loft([(-0.8, 1.2, 0.9, 0.05, 0.5), (0, 1.7, 1.1, 0.05, 0.5), (0.8, 1.1, 0.9, 0, 0.5)], "pelvis"))
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.6, reach + 0.6, 14, "ring")), at=(0, 0, reach / 2))

    # Torso: a narrow waist opening into a V chest.
    put(rig, "Torso", "Torso", "waist", prims.loft([(-0.3, 1.3, 1.1, 0, 0.5), (0.9, 1.6, 1.3, 0, 0.5)], "waist"), rot=rk.UP)
    put(rig, "Torso", "Torso", "centre", prims.loft([(0.8, 1.9, 1.5, 0, 0.4), (1.8, 3.4, 2.1, -0.15, 0.35), (2.6, 3.8, 2.0, -0.1, 0.3), (3.0, 2.6, 1.5, 0, 0.3)], "chest"), rot=rk.UP)
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "pauldron", P([(-0.7, -0.2), (0.7, -0.2), (0.8, 0.3), (0.3, 0.75), (-0.5, 0.75), (-0.8, 0.3)], 1.1, "pauldron", chamfer=0.1),
            at=(sx * (abs(sh.x) + 0.15), sh.y, sh.z + 0.35))
    # Jump pack: a box on the back with two fins raked up and out.
    put(rig, "Torso", "Torso", "jump_pack", prims.chamfer_box((2.0, 1.0, 1.9), 0.16, "pack"), at=(0, -1.35, 2.0))
    for n, sx in (("l", -1), ("r", 1)):
        put(rig, "Torso", "Torso", "fin_" + n, P([(-0.5, 0.0), (0.4, 0.0), (-0.3, 2.3), (-0.9, 2.3)], 0.22, "fin", chamfer=0.05), at=(sx * 0.95, -1.5, 2.3), rot=(0, sx * 0.4, 0))
        rig.asymmetric.add("fin_" + n)
    # The helmet: a rounded skull running forward into a snout, a visor band across it.
    put(rig, "Head", "Cockpit", "helmet", prims.loft([(-0.65, 0.9, 0.9, 0, 0.7), (0.1, 1.15, 1.05, 0, 0.7), (0.7, 0.75, 0.6, -0.08, 0.7), (1.15, 0.3, 0.28, -0.16, 0.8)], "helmet"))
    put(rig, "Head", "Cockpit", "canopy", P([(0.1, 0.08), (0.72, 0.0), (0.7, 0.22), (0.1, 0.32)], 1.2, "visor", chamfer=0.03), paint="glass")
    # Arms: slim, with hands.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        e = rig.child_offset("Shoulder" + side, "Elbow" + side)
        drop = abs(e.z)
        put(rig, "Shoulder" + side, section, "shoulder_ball", prims.ball(0.55, "shoulder"), paint="metal")
        put(rig, "Shoulder" + side, section, "upper_arm", prims.loft([(0.3, 0.75, 0.8, 0, 0.7), (drop - 0.35, 0.6, 0.65, 0, 0.7)], "upper"), at=(e.x, e.y, 0), rot=rk.DOWN)
        put(rig, "Elbow" + side, section, "elbow_ball", prims.ball(0.42, "elbow"), paint="metal")
        put(rig, "Elbow" + side, section, "forearm", prims.loft([(0.2, 0.7, 0.7, 0, 0.6), (1.0, 0.9, 0.85, 0, 0.6), (1.9, 0.6, 0.6, 0, 0.6)], "forearm"))
        put(rig, "Elbow" + side, section, "hand", prims.chamfer_box((0.6, 0.6, 0.7), 0.1, "hand"), at=(0, 2.15, -0.05), paint="metal")
        rig.asymmetric.update({"shoulder_ball", "upper_arm", "elbow_ball", "forearm", "hand"})
    rk.allow_all(rig, ("canopy", "helmet"), ("helmet", "centre"), ("waist", "centre"), ("pauldron", "centre"), ("jump_pack", "centre"), ("fin", "jump_pack"))
    weapons.attach(rig)
