"""Brigandine, roster blockout (second take: the tower and crossbar was "way too blocky"): a gun platform with round
forms. A barrel of a torso; a round housing at each shoulder with a gun arm turning on it, each arm one long shroud
carrying two guns one over the other at the top of the machine; a domed head with a visor band and a sensor fin behind
it; rounded legs with flared shins on splayed feet. Sources: the gun-arm platforms."""
import math

from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis import roster_kit as rk

MODEL = "Brigandine"
ENVELOPE = False
BEVEL = 0.0
RIG_OVERRIDES = {
    "HipWidth": 1.55, "TorsoBaseY": 0.55, "TorsoY": 0.55,
    "HeadOffset": [0.0, 3.25, -0.55], "ShoulderOffset": [2.75, 2.35, 0.0], "ElbowOffset": [0.5, 0.0, -0.3],
    "MountAt": {0: "RightArm", 1: "LeftArm", 2: "Rack", 3: "LeftArm", 4: "RightArm"},
    "Mounts": {0: [0.0, 0.4, -1.35], 4: [0.0, -0.42, -1.35], 1: [0.0, 0.4, -1.35], 3: [0.0, -0.42, -1.35], 2: [0.0, 2.6, 1.15]},
}


def build(rig):
    put, both, P = rk.put, rk.both, rk.P
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    # Legs: round. A tapering thigh, a ball knee, a shin that flares to a skirt over the ankle, a pad with two splayed toes.
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(0.7, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.loft([(0.35, 1.1, 1.2, 0, 0.8), (1.1, 1.25, 1.4, 0.05, 0.8), (l1 - 0.4, 0.85, 0.9, 0, 0.8)], "thigh"), rot=rk.DOWN)
    both(rig, "KneeL", "LegLeft", "knee_ball", lambda: prims.ball(0.52, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.loft([(0.35, 0.85, 0.9, 0, 0.8), (l2 * 0.5, 1.0, 1.1, 0.05, 0.8), (l2 - 0.25, 1.5, 1.6, 0.05, 0.7)], "shin"), rot=rk.DOWN)
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.45, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "pad", lambda: prims.loft([(-heel, 0.9, 0.3, -h + 0.15, 0.5), (0.0, 1.3, 0.5, -h + 0.25, 0.5), (toe * 0.6, 1.0, 0.3, -h + 0.15, 0.5)], "pad"))
    for n, x, a in (("out", -0.2, 0.4), ("in", 0.2, -0.4)):
        both(rig, "AnkleL", "LegLeft", "toe_" + n, lambda: prims.loft([(0.3, 0.45, 0.35, -h + 0.18, 0.6), (toe + 0.1, 0.4, 0.22, -h + 0.11, 0.6)], "toe"), at=(x, 0, 0), rot=(0, 0, a))
    put(rig, "Pelvis", "None", "pelvis", prims.loft([(-0.9, 1.7, 1.0, 0.1, 0.7), (0, 2.2, 1.3, 0.1, 0.7), (0.9, 1.5, 1.0, 0.05, 0.7)], "pelvis"))
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", rk.upright(prims.drum(0.8, reach + 0.6, 16, "ring")), at=(0, 0, reach / 2))

    # Torso: a barrel, a round housing at each shoulder.
    put(rig, "Torso", "Torso", "centre", prims.loft([(-0.2, 2.1, 1.9, 0, 0.7), (1.0, 3.1, 2.6, -0.1, 0.65), (2.2, 3.5, 2.7, -0.1, 0.6), (2.95, 2.6, 2.0, 0.0, 0.6)], "barrel"), rot=rk.UP)
    sh = rig.child_offset("Torso", "ShoulderL")
    for sx, section in ((-1, "TorsoLeft"), (1, "TorsoRight")):
        put(rig, "Torso", section, "shoulder_housing", prims.drum(1.0, 1.5, 16, "housing"), at=(sx * (abs(sh.x) - 0.75), sh.y, sh.z))
    # Head: a dome with a visor band, a sensor fin behind it.
    put(rig, "Head", "Cockpit", "dome", prims.loft([(-0.7, 0.9, 0.6, 0.05, 1.0), (0.0, 1.4, 1.0, 0.1, 1.0), (0.6, 1.1, 0.7, 0.0, 1.0)], "dome"))
    put(rig, "Head", "Cockpit", "canopy", prims.loft([(0.15, 1.3, 0.3, 0.12, 0.8), (0.68, 0.95, 0.26, 0.03, 0.8)], "visor"), paint="glass")
    put(rig, "Torso", "Torso", "sensor_fin", P([(-1.2, 2.9), (-0.5, 2.9), (-0.8, 4.2), (-1.3, 4.2)], 0.16, "fin", chamfer=0.04), at=(0.9, 0, 0))
    # Gun arms: a ball on the housing, one long rounded shroud for two guns.
    for side, section in (("L", "ArmLeft"), ("R", "ArmRight")):
        put(rig, "Shoulder" + side, section, "trunnion", prims.ball(0.75, "trunnion"), paint="metal")
        put(rig, "Elbow" + side, section, "gun_shroud", prims.loft([(-1.7, 0.8, 1.2, 0, 0.75), (-0.6, 1.0, 1.7, 0, 0.7), (0.6, 1.0, 1.7, 0, 0.7), (1.4, 0.8, 1.4, 0, 0.75)], "shroud"))
        rig.asymmetric.update({"trunnion", "gun_shroud"})
    rig.asymmetric.add("sensor_fin")
    rk.allow_all(rig, ("canopy", "dome"), ("dome", "centre"), ("shoulder_housing", "centre"), ("trunnion", "shoulder_housing"), ("trunnion", "gun_shroud"),
                 ("toe_", "pad"), ("toe_", "toe_"), ("sensor_fin", "centre"), ("hip_ball", "pelvis"))
    weapons.attach(rig)
