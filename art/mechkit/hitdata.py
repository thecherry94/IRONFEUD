"""Hit volumes derived from the model, so a reshaped chassis is hit where it is seen without anyone typing boxes in.

For every armoured part: its bounding box in the frame of the joint it follows (the game's BodyBox). The section
spheres the game also keeps (centres the AI aims at) shrink to cores inside the biggest block of each section. Written
to art/hitdata/<chassis>.json at reference size in Godot axes and compiled into the logic library (HitData.cs).

Left out: parts without a section (pelvis, twist ring: shots pass, as before), the cockpit's parts (the cockpit stays
a tiny sphere, deliberately hard to hit), weapon models, antennas, wreck parts, and anything small.
"""
import json
import re

from mathutils import Vector

JOINTS = {"Torso": "Torso", "Head": "Head", "Shoulder": "Shoulder", "Elbow": "Elbow", "Hip": "Hip", "Knee": "Knee", "Hock": "Hock",
          "Ankle": "Ankle"}
SMALL = 0.45       # true metres: a part whose largest side is below this gets no box
PART = re.compile(r"^([A-Za-z]+?)([LR]?)__([A-Za-z]+)__([a-z0-9_]+?)(__wreck)?$")


def _bounds(obj):
    cs = [Vector(c) for c in obj.bound_box]
    return (Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs))),
            Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs))))


def _godot(v):
    return [round(v.x, 3), round(v.z, 3), round(-v.y, 3)]


def _inside(a, b, slack=0.04):
    """Box a lies inside box b (given as (lo, hi))."""
    return all(a[0][i] >= b[0][i] - slack and a[1][i] <= b[1][i] + slack for i in range(3))


def build(rig):
    """The hit data of a built rig as a dict (see the module text)."""
    s = rig.scale
    groups = {}
    canopy = None
    for p in rig.parts:
        m = PART.match(p.name)
        if not m or m.group(5):
            continue
        joint, side, section, name = m.group(1), m.group(2), m.group(3), m.group(4)
        lo, hi = _bounds(p)
        if section == "Cockpit":
            if name.startswith("canopy") and (canopy is None or (hi - lo).length > (canopy[2] - canopy[1]).length):
                canopy = (joint, lo, hi)
            continue
        if joint not in JOINTS or section == "None" or name.startswith("wpn_") or "antenna" in name or max(hi - lo) < SMALL:
            continue
        groups.setdefault((joint, side, section), []).append((lo, hi, name))
    boxes = []
    for (joint, side, section), items in sorted(groups.items()):
        items.sort(key=lambda b: -(b[1] - b[0]).x * (b[1] - b[0]).y * (b[1] - b[0]).z)
        kept = []
        for lo, hi, name in items:
            if any(_inside((lo, hi), k) for k in kept):
                continue  # a plate or detail on a block that already has its box
            kept.append((lo, hi))
            boxes.append({"joint": JOINTS[joint], "side": {"L": -1, "R": 1}.get(side, 0), "section": section, "part": name,
                          "center": _godot((lo + hi) / 2 / s), "size": [round(abs(c), 3) for c in _godot((hi - lo) / s)]})

    def biggest(joint, section):
        best = None
        for b in boxes:
            if b["joint"] == joint and b["section"] == section:
                if best is None or min(b["size"]) > min(best["size"]):
                    best = b
        return best

    data = {"model": rig.model, "boxes": boxes}
    centre = biggest("Torso", "Torso")
    if centre:
        # The game puts the centre sphere (0.8 r) at this offset and a side sphere (0.6 r) 0.6 r either side of it.
        data["torsoHitOffset"] = centre["center"]
        data["torsoHitRadius"] = round(0.5 * min(centre["size"]) / 0.8, 3)
    arm = biggest("Elbow", "ArmLeft") or biggest("Shoulder", "ArmLeft")
    if arm and arm["joint"] == "Elbow":
        data["armHitOffset"] = [0.0, arm["center"][1], arm["center"][2]]
        data["armHitRadius"] = round(0.45 * min(arm["size"]), 3)
    leg = biggest("Knee", "LegLeft") or biggest("Hip", "LegLeft")
    if leg:
        data["legsHitRadius"] = round(0.45 * min(leg["size"]) / 0.6, 3)  # the game's leg sphere is 0.6 of this
    if canopy:
        joint, lo, hi = canopy
        at = (lo + hi) / 2
        if joint != "Head":  # a windscreen fixed to the hull: express it from the head joint, which the cockpit sphere rides
            at = rig.joints["Head"].matrix_world.inverted() @ (rig.joints[joint].matrix_world @ at)
        data["cockpitHitOffset"] = _godot(at / s)
    return data


def write(rig, path):
    data = build(rig)
    with open(path, "w", encoding="utf-8") as f:
        f.write("{\n")
        keys = [k for k in data if k != "boxes"]
        for k in keys:
            f.write(f' "{k}": {json.dumps(data[k])},\n')
        f.write(' "boxes": [\n')
        f.write(",\n".join("  " + json.dumps(b) for b in data["boxes"]))
        f.write("\n ]\n}\n")
    return data
