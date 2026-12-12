"""The rig a chassis is modelled against: joint empties from art/rigdata, poses, and part registration.

Frames. The game (Godot) is +Y up, forward -Z, left -X; Blender is +Z up, forward +Y, left -X. A Godot vector
(x, y, z) is the Blender vector (x, -z, y). The same mapping holds inside every joint's local frame, so a thigh that
hangs along Godot -Y hangs along Blender -Z. Everything is in true metres at the chassis' size.

A part is a rigid mesh that follows exactly one joint. Its object transform is identity under that joint (the mesh
data is in the joint's frame), and its name is <Joint>__<Section>__<name>[__wreck]: the contract the game parses
(src/IronFeud.Logic/Mech/PartName.cs).
"""
import json
import os

import bpy
from mathutils import Matrix, Quaternion, Vector

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RIGDATA = os.path.join(ART, "rigdata")
SECTIONS = ("Torso", "TorsoLeft", "TorsoRight", "ArmLeft", "ArmRight", "LegLeft", "LegRight", "Cockpit", "None")
IDENTITY = Matrix.Identity(4)


def to_blender(v):
    """A Godot vector as a Blender vector."""
    return Vector((v[0], -v[2], v[1]))


def to_godot(v):
    return Vector((v[0], v[2], -v[1]))


def quat_to_blender(q):
    """A Godot quaternion [x, y, z, w] as a Blender quaternion."""
    return Quaternion((q[3], q[0], -q[2], q[1]))


def reset_scene():
    """An empty scene with nothing in it: no default cube, camera or light."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def side_section(prefix, joint):
    """'Leg' + joint 'KneeL' -> 'LegLeft'."""
    return prefix + ("Left" if joint.endswith("L") else "Right")


class Rig:
    def __init__(self, data, stand=None):
        self.data = data
        self._stand = stand  # joint world matrices of an overridden standing pose (gate-1 variants)
        self.model = data["model"]
        self.scale = data["scale"]
        self.joints = {}
        self.mounts = []
        self.parts = []
        # Other empties to export: piston anchors, decal anchors.
        self.extras = []
        # Pairs of part names (frozensets) that are allowed to intersect: a drum inside its socket.
        self.allow_clip = set()
        # Part names that exist on the left only, by design (the symmetry check skips them).
        self.asymmetric = set()
        # Weapon parts that pivot on their mount in a pose, as (part, mount index): see gimbal().
        self.gimballed = []
        self.pose = None
        self._collection = bpy.context.scene.collection
        for j in data["joints"]:
            empty = bpy.data.objects.new("Joint__" + j["name"], None)
            empty.empty_display_type = "ARROWS"
            empty.empty_display_size = 0.4
            self._collection.objects.link(empty)
            if j["parent"]:
                empty.parent = self.joints[j["parent"]]
                empty.matrix_parent_inverse = IDENTITY
            self.joints[j["name"]] = empty
        self.apply_pose("stand")
        for m in data["mounts"]:
            empty = bpy.data.objects.new(f"Mount__{m['index']}", None)
            empty.empty_display_type = "SINGLE_ARROW"
            empty.empty_display_size = 0.8
            self._collection.objects.link(empty)
            empty.parent = self.joints[m["joint"]]
            empty.matrix_parent_inverse = IDENTITY
            empty.location = to_blender(m["pos"])  # mount positions are local to their joint
            empty["hardpoint"] = m["hardpoint"]
            empty["weapon"] = m["weapon"]
            self.mounts.append(empty)
        bpy.context.view_layer.update()

    def joint_world(self, pose, name):
        if self._stand is not None and pose == "stand":
            return self._stand[name].copy()
        t = self.data["poses"][pose]["joints"][name]
        return Matrix.Translation(to_blender(t["pos"])) @ quat_to_blender(t["rot"]).to_matrix().to_4x4()

    def apply_pose(self, name):
        """Moves every joint (and so every part) to a named pose from the solver."""
        world = {j["name"]: self.joint_world(name, j["name"]) for j in self.data["joints"]}
        for j in self.data["joints"]:
            obj = self.joints[j["name"]]
            parent = world[j["parent"]] if j["parent"] else IDENTITY
            obj.matrix_basis = parent.inverted() @ world[j["name"]]
        # Weapons pivot on their mounts to hold the aim line, as in the game (WeaponGimbal). The standing pose is the
        # modelling pose: weapons stay at rest there, so parts keep an identity transform.
        turns = self.data["poses"].get(name, {}).get("gimbals") if name != "stand" else None
        for part, index in self.gimballed:
            at = Matrix.Translation(self.mounts[index].location)
            turn = quat_to_blender(turns[index]).to_matrix().to_4x4() if turns else IDENTITY
            part.matrix_basis = at @ turn @ at.inverted()
        self.pose = name
        bpy.context.view_layer.update()

    def gimbal(self, part, mount_index):
        """Makes a registered part pivot about a mount with the pose's gimbal rotation (a weapon model on its mount)."""
        self.gimballed.append((part, mount_index))

    def local(self, joint, godot_world_point):
        """A stand-pose world point (Godot axes) in that joint's local frame (Blender axes)."""
        return self.joint_world("stand", joint).inverted() @ to_blender(godot_world_point)

    def child_offset(self, joint, child):
        """Where a child joint sits in its parent's frame: the rest offset, the same in every pose."""
        return (self.joint_world("stand", joint).inverted() @ self.joint_world("stand", child)).translation

    def part(self, joint, section, name, obj, wreck=False, space="world"):
        """Registers a mesh object as a part of a joint.

        space="world": the object is where it should be in the current pose; it keeps that place.
        space="local": the object's coordinates are already in the joint's frame.
        Either way the transform is baked into the mesh and the object ends with an identity transform under the joint.
        """
        if joint not in self.joints:
            raise ValueError(f"unknown joint '{joint}' for part '{name}'")
        if section not in SECTIONS:
            raise ValueError(f"unknown section '{section}' for part '{name}'")
        if obj.type != "MESH":
            raise ValueError(f"part '{name}' is a {obj.type}, not a mesh")
        target = self.joints[joint]
        bpy.context.view_layer.update()
        bake = obj.matrix_world.copy() if space == "local" else target.matrix_world.inverted() @ obj.matrix_world
        obj.data.transform(bake)
        obj.data.update()
        obj.parent = target
        obj.matrix_parent_inverse = IDENTITY
        obj.matrix_basis = IDENTITY
        obj.name = f"{joint}__{section}__{name}" + ("__wreck" if wreck else "")
        obj.data.name = obj.name
        self.parts.append(obj)
        bpy.context.view_layer.update()
        return obj


HARDPOINT_JOINTS = {"RightArm": "ElbowR", "LeftArm": "ElbowL", "Rack": "Torso", "ChestLeft": "Torso", "ChestRight": "Torso", "Centre": "Torso"}
OVERRIDES = ("L1", "L2", "L3", "HipWidth", "HipRootY", "TorsoBaseY", "TorsoY", "HeadOffset", "ShoulderOffset", "ElbowOffset",
             "ToeLength", "HeelLength", "AnkleHeight", "Mounts", "MountAt", "LegsFrom")


def _read(model, path=None):
    with open(path or os.path.join(RIGDATA, model.lower() + ".json"), encoding="utf-8") as f:
        return json.load(f)


def _locals(data):
    """Each joint's standing transform in its parent's frame."""
    world = {}
    for j in data["joints"]:
        t = data["poses"]["stand"]["joints"][j["name"]]
        world[j["name"]] = Matrix.Translation(to_blender(t["pos"])) @ quat_to_blender(t["rot"]).to_matrix().to_4x4()
    return {j["name"]: (world[j["parent"]].inverted() @ world[j["name"]] if j["parent"] else world[j["name"]]) for j in data["joints"]}


def _override(data, o):
    """A variant's proportions (true metres, Godot axes, the names MechChassis uses) applied to the standing pose.

    The joints keep their standing rotations and get new rest offsets; the pelvis is then lifted so the ankles sit at
    ankle height. Only the standing pose survives: the others belong to the real chassis and its solver.
    LegsFrom borrows another chassis' leg layout and standing leg angles (a digitigrade variant of a plantigrade body).
    """
    unknown = sorted(set(o) - set(OVERRIDES))
    if unknown:
        raise ValueError(f"unknown rig override(s) {unknown}; allowed: {OVERRIDES}")
    local = _locals(data)
    if "LegsFrom" in o:
        donor = _read(o["LegsFrom"])
        donor_local = _locals(donor)
        legs = [j for j in donor["joints"] if j["name"][:-1] in ("LegRoot", "Hip", "Knee", "Hock", "Ankle")]
        data["joints"] = [data["joints"][0]] + legs + [j for j in data["joints"][1:] if j["name"][:-1] not in ("LegRoot", "Hip", "Knee", "Hock", "Ankle")]
        root_l = local["LegRootL"].translation.copy()
        for j in legs:
            local[j["name"]] = donor_local[j["name"]].copy()
        for side, sign in (("L", 1), ("R", -1)):
            local["LegRoot" + side].translation = Vector((sign * root_l.x, root_l.y, root_l.z))
        data["legs"] = donor["legs"]
    digi = data["legs"] == "digitigrade"

    def set_offset(name, vec):
        local[name].translation = vec

    for side, sign in (("L", -1.0), ("R", 1.0)):
        root = local["LegRoot" + side].translation
        set_offset("LegRoot" + side, Vector((sign * o.get("HipWidth", abs(root.x)), root.y, o.get("HipRootY", root.z))))
        chain = ["Knee", "Hock", "Ankle"] if digi else ["Knee", "Ankle"]
        for joint, key in zip(chain, ("L1", "L2", "L3")):
            if key in o:
                set_offset(joint + side, Vector((0, 0, -o[key])))
        for joint, key in (("Shoulder", "ShoulderOffset"), ("Elbow", "ElbowOffset")):
            if key in o:
                x, y, z = o[key]
                set_offset(joint + side, to_blender((sign * x, y, z)))
    if "TorsoBaseY" in o:
        set_offset("TorsoBase", Vector((0, 0, o["TorsoBaseY"])))
    if "TorsoY" in o:
        set_offset("Torso", Vector((0, 0, o["TorsoY"])))
    if "HeadOffset" in o:
        set_offset("Head", to_blender(o["HeadOffset"]))

    for key, name in (("ToeLength", "toe"), ("HeelLength", "heel"), ("AnkleHeight", "ankleHeight")):
        if key in o:
            data["foot"][name] = o[key]
    for index, pos in o.get("Mounts", {}).items():
        data["mounts"][int(index)]["pos"] = list(pos)
    # A variant may carry a weapon elsewhere: on another hardpoint (the names of MechChassis' Hardpoint), which also
    # decides the joint it rides.
    for index, at in o.get("MountAt", {}).items():
        if at not in HARDPOINT_JOINTS:
            raise ValueError(f"unknown hardpoint '{at}'; one of {sorted(HARDPOINT_JOINTS)}")
        data["mounts"][int(index)]["hardpoint"] = at
        data["mounts"][int(index)]["joint"] = HARDPOINT_JOINTS[at]

    world = {}
    for j in data["joints"]:
        world[j["name"]] = (world[j["parent"]] @ local[j["name"]]) if j["parent"] else local[j["name"]].copy()
    lift = data["foot"]["ankleHeight"] - (world["AnkleL"].translation.z + world["AnkleR"].translation.z) / 2
    lifted = Matrix.Translation((0, 0, lift))
    stand = {name: lifted @ m for name, m in world.items()}
    data["poses"] = {"stand": {"joints": {}, "spheres": [], "boxes": []}}
    return stand


def load(model, overrides=None, path=None):
    """Builds the rig for a chassis ('Harrow') in the current scene, standing. `overrides` is for gate-1 variants;
    `path` reads a specific rig data file (the tests' frozen fixture) instead of art/rigdata."""
    data = _read(model, path)
    return Rig(data, _override(data, overrides) if overrides else None)
