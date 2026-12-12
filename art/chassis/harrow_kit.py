"""Shared pieces of the Harrow gate-1 silhouette variants: placement helpers, thick plantigrade legs, weapon masses.

Blockout rules: grey masses only (chamfered, tapered, profiled), no plates or greebles. Weapon masses are named
wpn_* and sit on the loadout's hardpoints, so the silhouette shows the real armament.
"""
import math

from mathutils import Vector

from mechkit import armour, finish, masks, prims


def put(rig, joint, section, name, obj, at=(0, 0, 0), rot=(0, 0, 0), paint=None):
    """Places an object in a joint's frame and registers it as a part. Machinery (drums, rings) and weapon masses
    are bare metal unless told otherwise; everything else is base paint."""
    if paint is None and (name.startswith("wpn_") or name.endswith(("_drum", "_ring", "_ball")) or name in ("trunnion",)):
        paint = "metal"
    if paint:
        masks.paint(obj, paint)
    obj.location = at
    obj.rotation_euler = rot
    return rig.part(joint, section, name, obj, space="local")


def both(rig, joint, section, name, make, at=(0, 0, 0), rot=(0, 0, 0), paint=None):
    """A left-side part and its right-side twin. `joint` is the left joint ('KneeL'), `section` e.g. 'LegLeft'."""
    left = put(rig, joint, section, name, make(), at, rot, paint)
    return left, finish.mirror_x(rig, left)


def plated(rig, joint, section, name, mass, at=(0, 0, 0), rot=(0, 0, 0), paint="base", cuts=(), gap=0.05, thickness=0.08,
           mirror=False):
    """An armoured mass: the mass itself becomes the dark inner body (<name>_core) and its faces become separate
    plates (plate_<name>) with seams between them. `cuts` add panel lines, in the mass's own space (see
    armour.panelise). With mirror=True (left joints) the right-side twins are made too."""
    mass.location = at
    mass.rotation_euler = rot
    import bpy
    bpy.context.view_layer.update()
    plates = armour.panelise(mass, gap=gap, thickness=thickness, cuts=cuts)
    masks.paint(mass, "metal")
    mass["finish"] = "plain"  # hidden under the plates except in the seams
    masks.paint(plates, paint)
    core = rig.part(joint, section, name + "_core", mass, space="local")
    skin = rig.part(joint, section, "plate_" + name, plates, space="local")
    if mirror:
        finish.mirror_x(rig, core)
        finish.mirror_x(rig, skin)
    return core, skin


def allow(rig, a, b):
    """Lets every part whose name contains `a` overlap every part whose name contains `b` (see Rig.allow_clip)."""
    for x in rig.parts:
        for y in rig.parts:
            if x is not y and a in x.name and b in y.name:
                rig.allow_clip.add(frozenset((x.name, y.name)))


def pair_on_centre(rig, joint, name, make, x, at_yz=(0, 0), rot=(0, 0, 0), sections=("TorsoLeft", "TorsoRight")):
    """The same mass on both sides of a centre joint (torso side blocks): left at -x, right at +x."""
    put(rig, joint, sections[0], name, make(-1), (-x, at_yz[0], at_yz[1]), rot)
    put(rig, joint, sections[1], name, make(+1), (x, at_yz[0], at_yz[1]), rot)


def barrel(radius, length, name, segments=14):
    """A gun barrel along +Y from the origin."""
    b = prims.drum(radius, length, segments, name)
    b.data.transform(__import__("mathutils").Matrix.Rotation(math.pi / 2, 4, "Z"))
    b.data.transform(__import__("mathutils").Matrix.Translation((0, length / 2, 0)))
    return b


def plantigrade_legs(rig, thigh=(1.9, 2.0), knee=(1.45, 1.0), shin_top=(1.35, 1.0), shin_bottom=(1.8, 1.75), foot_width=2.3,
                     hip_radius=0.95, hip_length=None):
    """Massive legs: a thigh as thick as an arm housing, a shin that flares toward the ankle, a slab foot.

    Every joint carries something round about its axis (hip and knee drums, an ankle ball), and the armoured segments
    stop short of the joints: a segment that reaches past a joint cuts into its neighbour as soon as the joint turns
    (the shin went through the foot in the first version).
    """
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]

    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(hip_radius, hip_length or thigh[0] + 1.0, 12, "hip"))  # long enough to socket into the pelvis
    # Thigh: from under the hip drum to 0.65 m above the knee joint; both taper toward the knee and keep to its front, so the leg can fold
    # without the calf driving into the back of the thigh.
    plated(rig, "HipL", "LegLeft", "thigh", prims.tapered_box(knee, thigh, l1 - 0.95, "thigh", top_offset=(0, -0.3), chamfer=0.14),
           at=(0, 0.35, -l1 + 0.65), cuts=[("z", (l1 - 0.95) * 0.55)], mirror=True)
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.74, knee[0] + 0.35, 12, "knee"))
    both(rig, "KneeL", "LegLeft", "knee_cap",
         lambda: prims.profile_x([(0.45, -0.75), (1.0, -0.5), (1.12, 0.25), (0.75, 0.7), (0.45, 0.55)], knee[0] * 0.8, "cap", chamfer=0.07),
         paint="pattern")
    # Shin: from 0.55 m under the knee joint to 1.05 m above the ankle, then a neck down onto the ankle ball.
    plated(rig, "KneeL", "LegLeft", "shin", prims.tapered_box(shin_bottom, shin_top, l2 - 1.6, "shin", top_offset=(0, 0.4), chamfer=0.14),
           at=(0, 0, -l2 + 1.05), cuts=[("z", (l2 - 1.6) * 0.4)], mirror=True)
    both(rig, "KneeL", "LegLeft", "ankle_neck", lambda: prims.tapered_box((0.9, 0.9), (1.2, 1.25), 0.9, "neck", chamfer=0.08),
         at=(0, 0, -l2 + 0.3), paint="metal")
    both(rig, "AnkleL", "LegLeft", "ankle_ball", lambda: prims.ball(0.62, "ankle"), paint="metal")
    # Foot: its top sits below the ankle ball, so the shin clears it however the foot pitches and rolls.
    plated(rig, "AnkleL", "LegLeft", "foot",
           prims.profile_x([(-heel, -h), (toe, -h), (toe, -h + 0.32), (toe - 0.7, -h + 0.5), (0.6, -0.28), (-0.4, -0.28),
                            (-heel, -h + 0.34)], foot_width, "foot", chamfer=0.08), cuts=[("y", 0.6)], mirror=True)


def pelvis(rig, width, depth=2.2, height=1.5):
    plated(rig, "Pelvis", "None", "pelvis",
           prims.profile_x([(-depth / 2, -0.3), (depth / 2 - 0.3, -0.75), (depth / 2, 0.1), (depth / 2 - 0.3, height - 0.75),
                            (-depth / 2 + 0.2, height - 0.75), (-depth / 2, 0.3)], width, "pelvis", chamfer=0.12),
           cuts=[("x", 0.0)])
    # The twist ring must reach from the pelvis into the torso's underside: a ring that stops short reads as a torso
    # floating over its hips.
    reach = rig.child_offset("TorsoBase", "Torso").z
    ring = prims.drum(0.95, reach + 0.7, 20, "ring")
    put(rig, "TorsoBase", "None", "twist_ring", ring, at=(0, 0, reach / 2), rot=(0, math.pi / 2, 0))


def cannon(rig, side, at, calibre=0.42, length=4.6):
    """The heavy cannon: a breech block, a long thick barrel and a muzzle brake, along the forearm."""
    joint, section = "Elbow" + side, "ArmRight" if side == "R" else "ArmLeft"
    x, y, z = at
    put(rig, joint, section, "wpn_cannon_breech", prims.chamfer_box((1.0, 1.6, 1.0), 0.1, "breech"), (x, y - 0.2, z))
    put(rig, joint, section, "wpn_cannon_barrel", barrel(calibre, length, "barrel"), (x, y + 0.4, z))
    put(rig, joint, section, "wpn_cannon_brake", prims.chamfer_box((1.05, 0.7, 0.95), 0.1, "brake"), (x, y + 0.4 + length - 0.2, z))
    for n in ("wpn_cannon_breech", "wpn_cannon_barrel", "wpn_cannon_brake"):
        rig.asymmetric.add(n)


def heavy_laser(rig, side, at):
    """The heavy laser: a fat emitter tube with a lens collar, short and wide."""
    joint, section = "Elbow" + side, "ArmRight" if side == "R" else "ArmLeft"
    x, y, z = at
    put(rig, joint, section, "wpn_laser_body", prims.chamfer_box((1.1, 1.8, 1.1), 0.12, "body"), (x, y, z))
    put(rig, joint, section, "wpn_laser_tube", barrel(0.4, 1.6, "tube"), (x, y + 0.7, z))
    put(rig, joint, section, "wpn_laser_collar", barrel(0.55, 0.35, "collar"), (x, y + 2.15, z))
    for n in ("wpn_laser_body", "wpn_laser_tube", "wpn_laser_collar"):
        rig.asymmetric.add(n)


def rack(rig, at, section="Torso", tilt=0.35, size=(2.6, 2.2, 1.5), mount_dx=0.0):
    """The arc-missile rack: a launcher box tilted skyward."""
    put(rig, "Torso", section, "wpn_rack", prims.chamfer_box(size, 0.12, "rack"), at, rot=(tilt, 0, 0))
    put(rig, "Torso", section, "wpn_rack_mount", prims.chamfer_box((size[0] * 0.35, 0.9, 0.9), 0.08, "mount"),
        (at[0] + mount_dx, at[1] + 0.1, at[2] - size[2] * 0.6))


def chest_guns(rig, left, right):
    """Chest laser (left) and machine gun (right) as short muzzles at their mounts."""
    # The barrels start inside the chest and end at the mount: a muzzle hanging in front of the hull is a floating part.
    back = 1.0
    put(rig, "Torso", "TorsoLeft", "wpn_chest_laser", barrel(0.24, back + 0.25, "claser"), (left[0], left[1] - back, left[2]))
    put(rig, "Torso", "TorsoRight", "wpn_chest_mg_a", barrel(0.1, back + 0.4, "mg"), (right[0] - 0.14, right[1] - back, right[2]))
    put(rig, "Torso", "TorsoRight", "wpn_chest_mg_b", barrel(0.1, back + 0.4, "mg"), (right[0] + 0.14, right[1] - back, right[2]))


def digitigrade_legs(rig, thigh=(1.8, 2.1), shin=(1.3, 1.5), bone=(1.1, 1.2), foot_width=2.4):
    """Reverse-knee legs: a heavy thigh raked forward, a shin running back to the hock, a foot bone down to a wide toe pad."""
    l1 = rig.child_offset("HipL", "KneeL").length
    l2 = rig.child_offset("KneeL", "HockL").length
    l3 = rig.child_offset("HockL", "AnkleL").length
    foot = rig.data["foot"]
    toe, heel, h = foot["toe"], foot["heel"], foot["ankleHeight"]
    both(rig, "HipL", "LegLeft", "hip_drum", lambda: prims.drum(1.05, thigh[0] + 0.5, 16, "hip"))
    both(rig, "HipL", "LegLeft", "thigh",
         lambda: prims.tapered_box((thigh[0] * 0.8, thigh[1] * 0.75), thigh, l1 - 0.1, "thigh", top_offset=(0, -0.15), chamfer=0.14),
         at=(0, 0, -l1 + 0.05))
    both(rig, "KneeL", "LegLeft", "knee_drum", lambda: prims.drum(0.75, thigh[0] * 0.8 + 0.3, 14, "knee"))
    both(rig, "KneeL", "LegLeft", "shin",
         lambda: prims.tapered_box((shin[0] * 0.85, shin[1] * 0.8), shin, l2 - 0.2, "shin", chamfer=0.12), at=(0, 0, -l2 + 0.1))
    both(rig, "HockL", "LegLeft", "hock_drum", lambda: prims.drum(0.6, shin[0] + 0.25, 14, "hock"))
    both(rig, "HockL", "LegLeft", "foot_bone",
         lambda: prims.tapered_box((bone[0] * 1.25, bone[1] * 1.3), bone, l3 - 0.15, "bone", chamfer=0.1), at=(0, 0, -l3 + 0.1))
    both(rig, "AnkleL", "LegLeft", "toe_pad",
         lambda: prims.profile_x([(-heel, -h), (toe, -h), (toe, -h + 0.3), (toe - 0.9, -h + 0.75), (0.5, 0.25), (-0.6, 0.25),
                                  (-heel, -h + 0.45)], foot_width, "pad", chamfer=0.09))
