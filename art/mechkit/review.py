"""Review sheets: what a person (or Claude) looks at to judge a build. Workbench renders, composed with ImageMagick.

  silhouette.png  black on white: four views, the same at 64 px, and the roster line-up at common scale
  clay.jpg        matcap + cavity, six views: shape only
  poses.jpg       every solver pose, three-quarter view: clipping and how the shape moves
  hitvolumes.jpg  the hit spheres and cover boxes over the model, with the fit numbers

Renders are orthographic and framed from the standing bounding box. Everything temporary is named _review*.
"""
import os
import subprocess
import sys
import tempfile

import bmesh
import bpy
from mathutils import Matrix, Vector

from . import rig as rigmod
from . import validate

TILE_PPM = 16  # pixels per metre of a line-up tile: every chassis at the same scale
VIEWS = {
    "front": Vector((0, -1, 0)),
    "side": Vector((1, 0, 0)),
    "back": Vector((0, 1, 0)),
    "three-quarter": Vector((0.6, -0.7, -0.35)).normalized(),
    "rear three-quarter": Vector((-0.6, 0.7, -0.35)).normalized(),
    "top": Vector((0, 0, -1)),
}
SECTION_COLOURS = {
    "Torso": (0.9, 0.2, 0.2, 1), "TorsoLeft": (0.95, 0.55, 0.1, 1), "TorsoRight": (0.95, 0.8, 0.1, 1),
    "ArmLeft": (0.2, 0.6, 0.95, 1), "ArmRight": (0.2, 0.85, 0.85, 1),
    "LegLeft": (0.3, 0.8, 0.3, 1), "LegRight": (0.6, 0.85, 0.2, 1), "Cockpit": (0.9, 0.2, 0.9, 1),
}


def _magick(*args):
    subprocess.run(["magick", *args], check=True)


def _montage(*args):
    subprocess.run(["montage", *args], check=True)


def _bounds(rig, margin=0.0):
    lo, hi = validate._world_bounds([p for p in rig.parts if not p.name.endswith("__wreck")])
    lo.z = min(lo.z, 0.0)
    pad = Vector((1, 1, 1)) * margin
    return lo - pad, hi + pad


class _Stage:
    """A camera, a white world and Workbench settings on the scene; restores what it touched."""

    def __init__(self, rig):
        self.rig = rig
        self.scene = bpy.context.scene
        cam_data = bpy.data.cameras.new("_review_cam")
        cam_data.type = "ORTHO"
        cam_data.clip_start, cam_data.clip_end = 1.0, 2000.0
        self.cam = bpy.data.objects.new("_review_cam", cam_data)
        self.scene.collection.objects.link(self.cam)
        self.scene.camera = self.cam
        self.world = bpy.data.worlds.new("_review_world")
        self.old_world = self.scene.world
        self.scene.world = self.world
        r = self.scene.render
        r.engine = "BLENDER_WORKBENCH"
        r.image_settings.file_format = "PNG"
        r.film_transparent = False
        self.scene.view_settings.view_transform = "Standard"
        self.scene.display.render_aa = "5"
        self.hidden = [p for p in rig.parts if p.name.endswith("__wreck")]
        for p in self.hidden:
            p.hide_render = True
        self.temp = []

    def close(self):
        for p in self.hidden:
            p.hide_render = False
        for o in self.temp:
            bpy.data.objects.remove(o)
        cam = self.cam.data
        bpy.data.objects.remove(self.cam)
        bpy.data.cameras.remove(cam)
        self.scene.world = self.old_world
        bpy.data.worlds.remove(self.world)
        self.rig.apply_pose("stand")

    def frame(self, lo, hi, direction, ppm):
        """Points the camera along `direction` at the box and sizes the image at `ppm` pixels per metre."""
        centre = (lo + hi) / 2
        rot = direction.to_track_quat("-Z", "Y")
        right, up = rot @ Vector((1, 0, 0)), rot @ Vector((0, 1, 0))
        corners = [Vector((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
        w = max(abs((c - centre).dot(right)) for c in corners) * 2 * 1.04
        h = max(abs((c - centre).dot(up)) for c in corners) * 2 * 1.04
        self.cam.matrix_world = Matrix.Translation(centre - direction * 500.0) @ rot.to_matrix().to_4x4()
        self.cam.data.ortho_scale = max(w, h)
        r = self.scene.render
        r.resolution_x, r.resolution_y = max(8, round(w * ppm)), max(8, round(h * ppm))
        r.resolution_percentage = 100

    def look(self, mode):
        sh = self.scene.display.shading
        sh.show_shadows = False
        sh.show_xray = False
        sh.show_specular_highlight = False
        sh.show_object_outline = False
        self.scene.render.film_transparent = False
        if mode == "silhouette":
            sh.light, sh.color_type, sh.single_color = "FLAT", "SINGLE", (0, 0, 0)
            sh.show_cavity = False
            self.world.color = (1, 1, 1)
        elif mode == "clay":
            sh.light, sh.color_type, sh.single_color = "MATCAP", "SINGLE", (0.72, 0.72, 0.72)
            sh.show_cavity, sh.cavity_type = True, "BOTH"
            sh.cavity_ridge_factor, sh.cavity_valley_factor = 1.2, 1.5
            sh.curvature_ridge_factor, sh.curvature_valley_factor = 1.0, 1.2
            sh.show_object_outline = True
            sh.object_outline_color = (0.05, 0.05, 0.05)
            self.world.color = (0.93, 0.94, 0.95)
        elif mode == "volumes":
            sh.light, sh.color_type = "FLAT", "OBJECT"
            sh.show_cavity = False
            self.scene.render.film_transparent = True

    def render(self, path):
        self.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        return path


def _volume_objects(stage, rig):
    """Temporary spheres and boxes for the standing pose's hit volumes."""
    pose = rig.data["poses"]["stand"]
    made = []
    for s in pose["spheres"]:
        mesh = bpy.data.meshes.new("_review_sphere")
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=s["radius"])
        bm.to_mesh(mesh)
        bm.free()
        o = bpy.data.objects.new("_review_sphere", mesh)
        o.location = rigmod.to_blender(s["center"])
        o.color = SECTION_COLOURS[s["section"]]
        made.append(o)
    for b in pose["boxes"]:
        mesh = bpy.data.meshes.new("_review_box")
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=2.0)
        half = rigmod.to_blender(b["half"])
        for v in bm.verts:
            v.co = Vector((v.co.x * abs(half.x), v.co.y * abs(half.y), v.co.z * abs(half.z)))
        bm.to_mesh(mesh)
        bm.free()
        o = bpy.data.objects.new("_review_box", mesh)
        o.matrix_world = Matrix.Translation(rigmod.to_blender(b["center"])) @ rigmod.quat_to_blender(b["rot"]).to_matrix().to_4x4()
        o.color = SECTION_COLOURS[b["section"]]
        made.append(o)
    for o in made:
        stage.scene.collection.objects.link(o)
        o.hide_render = True
        stage.temp.append(o)
    return made


def lineup_tile(rig, path):
    """A front silhouette at TILE_PPM pixels per metre, ground at the bottom edge: one tile of the roster line-up."""
    stage = _Stage(rig)
    try:
        lo, hi = _bounds(rig)
        stage.look("silhouette")
        stage.frame(lo, hi, VIEWS["front"], TILE_PPM)
        stage.render(path)
    finally:
        stage.close()
    return path


def _other_tile(name, cache):
    """The line-up tile of another chassis, built in a separate Blender (cached until its inputs change)."""
    art = rigmod.ART
    path = os.path.join(cache, name + ".png")
    sources = [os.path.join(rigmod.RIGDATA, name + ".json"), os.path.join(art, "chassis", name + ".py"),
               os.path.join(art, "mechkit", "blockout.py"), os.path.abspath(__file__)]
    newest = max(os.path.getmtime(s) for s in sources if os.path.exists(s))
    if not os.path.exists(path) or os.path.getmtime(path) < newest:
        os.makedirs(cache, exist_ok=True)
        subprocess.run([bpy.app.binary_path, "--background", "--python", os.path.join(art, "build.py"), "--", name,
                        "--tile", path, "--no-validate"], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    return path


def sheets(rig, out_dir, others=()):
    """Writes the four sheets into out_dir and returns {name: path}. `others` are chassis names for the line-up."""
    os.makedirs(out_dir, exist_ok=True)
    tmp = tempfile.mkdtemp(prefix="review_")
    t = lambda name: os.path.join(tmp, name + ".png")
    # The silhouette stays a lossless two-tone PNG; the shaded sheets are JPEGs (a tenth of the size, as readable).
    out = {"silhouette": os.path.join(out_dir, "silhouette.png")}
    out.update({k: os.path.join(out_dir, k + ".jpg") for k in ("clay", "poses", "hitvolumes")})
    jpeg = ["-quality", "88"]
    label = ["-font", "DejaVu-Sans", "-pointsize", "16"]
    stage = _Stage(rig)
    try:
        rig.apply_pose("stand")
        lo, hi = _bounds(rig)
        size = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z)

        # --- silhouette: four views at 256 px, the same at 64 px, the roster at common scale
        stage.look("silhouette")
        four = ["front", "side", "back", "three-quarter"]
        for v in four:
            stage.frame(lo, hi, VIEWS[v], 256 / size)
            stage.render(t("sil_" + v))
        stage.frame(lo, hi, VIEWS["front"], TILE_PPM)
        stage.render(t("tile_self"))
        _montage(*[t("sil_" + v) for v in four], "-tile", "4x1", "-geometry", "+24+12", "-gravity", "south",
                 "-background", "white", t("row_big"))
        _magick(t("row_big"), "-resize", "25%", "-threshold", "50%", t("row_small"))
        tiles = [t("tile_self")]
        if others:
            cache = os.path.join(rigmod.ART, "out", "_lineup")
            tiles = [t("tile_self") if o.lower() == rig.model.lower() else _other_tile(o.lower(), cache) for o in others]
            if t("tile_self") not in tiles:
                tiles.append(t("tile_self"))
        _montage(*tiles, "-tile", f"{len(tiles)}x1", "-geometry", "+16+8", "-gravity", "south", "-background", "white",
                 t("row_lineup"))
        _magick(t("row_lineup"), "-colorspace", "Gray", os.path.join(out_dir, "lineup.png"))  # the roster row on its own
        _magick(t("row_big"), t("row_small"), t("row_lineup"), "-background", "white", "-gravity", "center", "-append",
                "-colorspace", "Gray", out["silhouette"])

        # --- clay: six views
        stage.look("clay")
        for v, d in VIEWS.items():
            stage.frame(lo, hi, d, 600 / size)
            stage.render(t("clay_" + v))
        args = []
        for v in VIEWS:
            args += ["-label", v, t("clay_" + v)]
        _montage(*label, *args, "-tile", "3x2", "-geometry", "640x640+6+6", "-background", "#eeeff1", *jpeg, out["clay"])

        # --- hit volumes: the model in clay, the volumes flat-coloured over it at 45 %
        fit = validate.hit_fit(rig)
        volumes = _volume_objects(stage, rig)
        vlo, vhi = lo.copy(), hi.copy()
        for o in volumes:
            for c in o.bound_box:
                w = o.matrix_world @ Vector(c)
                vlo = Vector((min(vlo.x, w.x), min(vlo.y, w.y), min(vlo.z, w.z)))
                vhi = Vector((max(vhi.x, w.x), max(vhi.y, w.y), max(vhi.z, w.z)))
        vsize = max(vhi.x - vlo.x, vhi.y - vlo.y, vhi.z - vlo.z)
        args = []
        for v in ("front", "side"):
            stage.look("clay")
            stage.frame(vlo, vhi, VIEWS[v], 1000 / vsize)
            stage.render(t("hit_model_" + v))
            for p in rig.parts:
                p.hide_render = True
            for o in volumes:
                o.hide_render = False
            stage.look("volumes")
            stage.render(t("hit_vol_" + v))
            for p in rig.parts:
                p.hide_render = p.name.endswith("__wreck")
            for o in volumes:
                o.hide_render = True
            _magick(t("hit_model_" + v), "(", t("hit_vol_" + v), "-channel", "A", "-evaluate", "multiply", "0.45", "+channel", ")",
                    "-composite", t("hit_" + v))
            f = fit[v]
            args += ["-label", f"{v}: covered {f['covered']:.0%}, spill {f['spill']:.0%}", t("hit_" + v)]
        _montage(*label, *args, "-tile", "2x1", "-geometry", "+10+10", "-background", "#eeeff1", *jpeg, out["hitvolumes"])

        # --- poses: one framing for all, so the poses compare
        stage.look("clay")
        plo, phi = _bounds(rig, margin=0.12 * size)
        args = []
        for pose in rig.data["poses"]:
            rig.apply_pose(pose)
            stage.frame(plo, phi, VIEWS["three-quarter"], 300 / size)
            stage.render(t("pose_" + pose))
            args += ["-label", pose, t("pose_" + pose)]
        _montage(*label, *args, "-tile", "5x2", "-geometry", "+4+4", "-background", "#eeeff1", *jpeg, out["poses"])
    finally:
        stage.close()
    return out
