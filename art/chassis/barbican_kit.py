"""Masses for the Barbican's gate-1 silhouette variants (the assault: about 12.5 m tall and wider than that, the wall).
Blockout only. Every variant has its own legs, feet, joints, arms and pelvis: nothing here is another chassis' part,
and no two variants share a leg.

Frames: the thigh hangs from the hip joint along -Z to the knee, the shin from the knee to the ankle; +Y is forward.
The ground is at z = -h in the ankle's frame. Every joint carries something round; segments stop short of joints.
"""
import math

from mechkit import prims

from chassis import harrow_kit as kit
from chassis.bascinet_kit import upright

put, both, P = kit.put, kit.both, prims.profile_x


def dims(rig):
    foot = rig.data["foot"]
    return (rig.child_offset("HipL", "KneeL").length, rig.child_offset("KneeL", "AnkleL").length, foot["toe"], foot["heel"],
            foot["ankleHeight"])


def twist_ring(rig, radius):
    reach = rig.child_offset("TorsoBase", "Torso").z
    put(rig, "TorsoBase", "None", "twist_ring", upright(prims.drum(radius, reach + 0.8, 18, "ring")), at=(0, 0, reach / 2))


def legs_column(rig):
    """A: columns. A round thigh under a hanging skirt plate, a boxed knee, a square shin behind a three-sided shield,
    and a round pad of a foot with toe blocks."""
    l1, l2, toe, heel, h = dims(rig)
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(1.2, 2.3, 14, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: upright(prims.drum(1.05, l1 - 1.6, 10, "thigh")), at=(0, 0, -l1 / 2))
    both(rig, "HipL", "LegLeft", "skirt",
         lambda: P([(-1.15, -2.2), (1.2, -2.45), (1.4, -0.3), (0.7, 0.75), (-0.8, 0.75), (-1.3, -0.4)], 0.36, "skirt", chamfer=0.1),
         at=(-1.2, 0.05, 0))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.95, 2.35, 14, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_box", lambda: prims.chamfer_box((1.9, 0.8, 1.5), 0.14, "kneebox"), at=(0, 0.95, 0))
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.chamfer_box((1.5, 1.5, l2 - 1.5), 0.12, "shin"), at=(0, 0, -l2 / 2))
    both(rig, "KneeL", "LegLeft", "shield_front", lambda: prims.chamfer_box((2.4, 0.36, l2 - 1.9), 0.1, "shield"), at=(0, 0.92, -l2 / 2 - 0.25))
    for n, x in (("out", -1.1), ("in", 1.1)):
        both(rig, "KneeL", "LegLeft", "shield_" + n, lambda: prims.chamfer_box((0.36, 1.7, l2 - 2.3), 0.1, "shield"), at=(x, 0.1, -l2 / 2 - 0.3))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.9, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "pad", lambda: upright(prims.drum(1.9, 0.72, 8, "pad")), at=(0, 0.2, -h + 0.41))
    for n, x in (("a", -1.05), ("b", 0.0), ("c", 1.05)):
        both(rig, "AnkleL", "LegLeft", "toe_" + n, lambda: prims.chamfer_box((0.85, 1.3, 0.62), 0.12, "toe"), at=(x, toe - 0.66, -h + 0.31))
    both(rig, "AnkleL", "LegLeft", "heel", lambda: prims.chamfer_box((1.7, 1.0, 0.62), 0.12, "heel"), at=(0, -heel + 0.5, -h + 0.31))
    put(rig, "Pelvis", "None", "pelvis", prims.chamfer_box((3.4, 2.7, 1.9), 0.2, "pelvis"), at=(0, 0, 0.1))
    twist_ring(rig, 1.35)


def legs_slab(rig):
    """B: slabs. A ball hip, a thigh that is a wide flat plate, a ball knee under a cap, a shin that narrows toward the
    ankle (wide at the knee), and a long sled of a foot with an upturned toe."""
    l1, l2, toe, heel, h = dims(rig)
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(1.1, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.chamfer_box((2.4, 0.95, l1 - 1.5), 0.16, "thigh"), at=(0, 0.1, -l1 / 2))
    both(rig, "KneeL", "LegLeft", "knee_ball", lambda: prims.ball(0.92, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_cap", lambda: P([(0.45, -0.85), (1.2, -0.45), (1.28, 0.5), (0.7, 0.95), (0.45, 0.6)], 1.7, "cap", chamfer=0.1))
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.tapered_box((1.0, 1.1), (2.3, 1.6), l2 - 1.35, "shin", chamfer=0.14), at=(0, 0, -l2 + 0.6))
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.75, "ankle"), paint="metal")
    both(rig, "AnkleL", "LegLeft", "sled",
         lambda: P([(-heel, -h), (toe - 0.7, -h), (toe, -h + 0.75), (toe - 0.35, -h + 1.0), (toe - 1.3, -h + 0.52), (-heel + 0.3, -h + 0.58),
                    (-heel, -h + 0.3)], 1.9, "sled", chamfer=0.1))
    put(rig, "Pelvis", "None", "pelvis", upright(prims.drum(1.7, 1.5, 10, "pelvis")), at=(0, 0, 0.1))
    twist_ring(rig, 1.2)


def legs_truss(rig):
    """C: trusses. A thigh of two heavy beams and a cross brace, a large knee drum, an I-beam shin (two flanges and a
    web), and a claw: four toes spread in an X."""
    l1, l2, toe, heel, h = dims(rig)
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(1.0, 2.1, 14, "hip"), paint="metal")
    for n, y in (("front", 0.6), ("rear", -0.6)):
        both(rig, "HipL", "LegLeft", "thigh_" + n, lambda: prims.chamfer_box((1.35, 0.5, l1 - 1.1), 0.1, "beam"), at=(0, y, -l1 / 2))
    both(rig, "HipL", "LegLeft", "thigh_brace", lambda: prims.chamfer_box((1.2, 1.5, 0.45), 0.08, "brace"), at=(0, 0, -l1 / 2), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(1.1, 1.95, 16, "knee"), paint="metal")
    for n, y in (("front", 0.62), ("rear", -0.62)):
        both(rig, "KneeL", "LegLeft", "flange_" + n, lambda: prims.chamfer_box((1.7, 0.36, l2 - 1.5), 0.08, "flange"), at=(0, y, -l2 / 2 - 0.1))
    both(rig, "KneeL", "LegLeft", "web", lambda: prims.chamfer_box((0.42, 1.3, l2 - 1.2), 0.06, "web"), at=(0, 0, -l2 / 2), paint="metal")
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.82, "ankle"), paint="metal")
    reach = 0.8 * toe
    for n, angle in (("fo", 0.5), ("fi", -0.5), ("ro", math.pi - 0.6), ("ri", math.pi + 0.6)):
        both(rig, "AnkleL", "LegLeft", "claw_" + n,
             lambda: P([(0.45, -0.6), (reach - 0.5, -h), (reach, -h), (reach, -h + 0.42), (0.75, 0.1), (0.45, 0.1)], 0.7, "claw", chamfer=0.08),
             rot=(0, 0, angle))
    put(rig, "Pelvis", "None", "pelvis", prims.chamfer_box((2.9, 2.1, 2.1), 0.2, "pelvis"), at=(0, 0, 0.15))
    twist_ring(rig, 1.1)


def legs_bow(rig):
    """D: short and heavy. A big ball hip, a thigh that swells toward it, a knee drum under a pointed pad, a plain
    block shin, and a cloven foot: two thick toes side by side."""
    l1, l2, toe, heel, h = dims(rig)
    both(rig, "HipL", "LegLeft", "hip_ball", lambda: prims.ball(1.25, "hip"), paint="metal")
    both(rig, "HipL", "LegLeft", "thigh", lambda: prims.tapered_box((1.3, 1.4), (2.1, 2.2), l1 - 1.95, "thigh", chamfer=0.16), at=(0, 0, -l1 + 1.2))
    both(rig, "HipL", "LegLeft", "thigh_neck", lambda: prims.chamfer_box((0.9, 0.8, 0.7), 0.08, "neck"), at=(0, 0, -l1 + 0.95), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.86, 1.75, 14, "knee"), paint="metal")
    both(rig, "KneeL", "LegLeft", "knee_spike", lambda: P([(0.45, -0.75), (1.55, 0.0), (0.6, 1.0), (0.45, 0.6)], 1.2, "spike", chamfer=0.08))
    both(rig, "KneeL", "LegLeft", "shin", lambda: prims.chamfer_box((1.55, 1.35, l2 - 1.85), 0.14, "shin"), at=(0, 0, -l2 / 2 - 0.3))
    both(rig, "KneeL", "LegLeft", "shin_neck", lambda: prims.chamfer_box((0.9, 0.8, 0.6), 0.08, "neck"), at=(0, 0, -1.0), paint="metal")
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.8, "ankle"), paint="metal")
    for n, x in (("out", -0.66), ("in", 0.66)):
        both(rig, "AnkleL", "LegLeft", "hoof_" + n,
             lambda: P([(-heel, -h), (toe, -h), (toe, -h + 0.5), (toe - 1.5, -h + 0.92), (-heel + 0.25, -h + 0.8), (-heel, -h + 0.4)], 1.05, "hoof",
                       chamfer=0.1), at=(x, 0, 0))
    put(rig, "Pelvis", "None", "pelvis", P([(-1.2, -0.5), (1.0, -0.9), (1.5, 0.2), (0.9, 1.0), (-1.0, 1.0), (-1.5, 0.2)], 2.9, "pelvis", chamfer=0.16))
    twist_ring(rig, 1.3)
