"""Brigandine, roster blockout: a gun platform. A narrow tower of a torso with a crossbar at the top; a twin-barrel gun
housing turns on a drum at each end of the bar, the guns at the very top of the machine; a small cupola on the bar; long
stilt legs set wide in an A. Sources: the gun-arm platforms."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Brigandine"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 1.95, "TorsoBaseY": 0.5, "TorsoY": 0.6,
    "HeadOffset": [0.0, 3.55, -0.3], "ShoulderOffset": [3.0, 2.55, 0.0], "ElbowOffset": [0.85, 0.0, -0.2],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "LeftArm", 4: "RightArm"},
    "Mounts": {0: [0.0, 0.42, -1.5], 4: [0.0, -0.45, -1.5], 1: [0.0, 0.42, -1.5], 3: [0.0, -0.45, -1.5], 2: [-1.6, 3.45, 0.45]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: stilts. Slender box-beam thigh and shin, small joints, a splash guard, a wide splayed pad of a foot.
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(0.62, 1.2, 12, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.chamfer_box((0.75, 0.85, l1 - 0.8), 0.1, "thigh"), at=(0, 0, -l1 / 2))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.5, 1.05, 12, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.chamfer_box((0.65, 0.75, l2 - 0.75), 0.1, "shin"), at=(0, 0, -l2 / 2))
    both(rig, "KneeL", "LegLeft", "splash_guard", lambda: P([(0.38, -0.5), (0.75, -0.9), (0.7, -l2 * 0.6), (0.38, -l2 * 0.55)], 0.95, "guard", chamfer=0.05))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.45, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "pad", lambda: P([(-heel, -h), (toe - 0.3, -h), (toe - 0.3, -h + 0.3), (0.4, -0.1), (-0.4, -0.1), (-heel, -h + 0.3)], 1.0, "pad", chamfer=0.07))
    for n, x, a in (("out", -0.6, 0.45), ("in", 0.6, -0.45)):
        both(rig, "AnkleL", "LegLeft", "toe_" + n, lambda: P([(0.2, -0.3), (toe * 0.85, -h), (toe * 0.85 + 0.25, -h), (toe * 0.85 + 0.25, -h + 0.22), (0.4, -0.05)], 0.45, "toe", chamfer=0.05),
             at=(x * 0.3, 0, 0), rot=(0, 0, a))
    put(rig, "Pelvis", "None", "pelvis", prims.chamfer_box((1.3, 1.5, 1.3), 0.16, "pelvis"), at=(0, 0, 0.1))
    put(rig, "Pelvis", "None", "outrigger", prims.chamfer_box((3.4, 0.9, 0.7), 0.14, "outrigger"), at=(0, 0, -0.15), paint="metal")
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.7, reach + 0.6, 14, "ring")), at=(0, 0, reach / 2))

    # Torso: a tower and a crossbar.
    put(rig, "Torso", "Torso", "centre", prims.tapered_box((1.7, 1.8), (2.1, 2.0), 2.5, "tower", top_offset=(0, 0.1), chamfer=0.14), at=(0, 0, -0.1))
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "bar", prims.chamfer_box((2.3, 1.5, 1.35), 0.16, "bar"), at=(sx * 1.55, 0.05, sh.z))
    put(rig, "Torso", "Torso", "cupola_ring", rk.upright(prims.drum(0.75, 0.5, 12, "ring")), at=(0, 0.3, sh.z + 0.8), paint="metal")
    put(rig, "Head", "Cockpit", "cupola", rk.upright(prims.drum(0.6, 0.6, 12, "cupola")), at=(0, 0, 0.0))
    put(rig, "Head", "Cockpit", "canopy", P([(0.35, -0.12), (0.68, -0.08), (0.62, 0.2), (0.35, 0.22)], 0.85, "slit", chamfer=0.03), paint="glass")
    # Gun arms: a drum at each end of the bar, a tall housing for two guns one over the other.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        sx = -1.0 if side == "L" else 1.0
        put(rig, "Shoulder" + side, section, "trunnion", prims.drum(0.85, 0.9, 14, "trunnion"), at=(sx * 0.1, 0, 0), paint="metal")
        put(rig, "Elbow" + side, section, "gun_housing", P([(-1.5, -0.85), (1.3, -0.9), (1.6, -0.3), (1.6, 0.35), (1.3, 0.9), (-1.2, 0.9), (-1.7, 0.2)], 1.05, "housing", chamfer=0.12))
        rig.asymmetric.update({"trunnion", "gun_housing"})
    rk.allow_all(rig, ("canopy", "cupola"), ("cupola", "cupola_ring"), ("bar", "centre"), ("cupola_ring", "centre"), ("cupola_ring", "bar"), ("outrigger", "pelvis"),
                 ("toe_", "pad"), ("toe_", "toe_"), ("hip_drum", "outrigger"))
    weapons.attach(rig)
