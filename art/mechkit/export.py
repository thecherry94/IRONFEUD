"""glTF export in the game's frame: joint markers, parts and mount empties, nothing else."""
import os

import bpy


def write_glb(rig, path):
    """Writes the rig's joints, parts and mounts as one .glb (+Y up, so Godot reads forward as -Z)."""
    rig.apply_pose("stand")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for obj in bpy.context.scene.objects:
        obj.select_set(False)
    for obj in list(rig.joints.values()) + rig.mounts + rig.extras + rig.parts:
        obj.hide_set(False)
        obj.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_extras=True,
        export_animations=False,
        export_cameras=False,
        export_lights=False,
        export_materials="NONE",          # the game paints every part with one shader from the vertex-colour masks
        export_vertex_color="ACTIVE",
        export_all_vertex_colors=False,
        export_active_vertex_color_when_no_material=True,
        export_normals=True,
        export_tangents=False,
    )
    return path
