"""Hard-surface primitives. Each returns a new mesh object at the origin; place it, then hand it to Rig.part.

Kept deliberately small: a primitive is added when a chassis needs it, with a test.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector


def _object(name, bm):
    mesh = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def chamfer_box(size, chamfer, name):
    """A box of the given size (x, y, z), centred, with every edge cut at 45 degrees by `chamfer` (0 = plain box)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if chamfer > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=chamfer, offset_type="OFFSET", segments=1, affect="EDGES",
                        clamp_overlap=True)
    return _object(name, bm)


def plate(profile, thickness, name):
    """An armour plate: a polygon outline of (x, z) points extruded to `thickness` along Y, centred on Y."""
    bm = bmesh.new()
    verts = [bm.verts.new((x, -thickness / 2, z)) for x, z in profile]
    face = bm.faces.new(verts)
    extruded = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, verts=[e for e in extruded["geom"] if isinstance(e, bmesh.types.BMVert)], vec=(0, thickness, 0))
    return _object(name, bm)


def drum(radius, length, segments, name):
    """A cylinder lying along X, centred: a joint drum on a hinge axis."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=length)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"))
    return _object(name, bm)


def _chamfer(bm, chamfer):
    if chamfer > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=chamfer, offset_type="OFFSET", segments=1, affect="EDGES", clamp_overlap=True)


def tapered_box(bottom, top, height, name, top_offset=(0.0, 0.0), chamfer=0.0):
    """A block that changes size from its base to its top: bottom (x, y) and top (x, y) rectangles `height` apart.

    The base is centred on the origin at z = 0; the top rectangle is shifted by top_offset (x, y), so the block can
    lean. Shins that flare to the ankle, torsos that narrow to the waist, sloped housings.
    """
    bm = bmesh.new()
    (bx, by), (tx, ty), (ox, oy) = bottom, top, top_offset
    lower = [bm.verts.new((sx * bx / 2, sy * by / 2, 0.0)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    upper = [bm.verts.new((ox + sx * tx / 2, oy + sy * ty / 2, height)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    bm.faces.new(lower[::-1])
    bm.faces.new(upper)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
    _chamfer(bm, chamfer)
    return _object(name, bm)


def profile_x(profile, width, name, chamfer=0.0, taper=1.0):
    """A side-view outline of (y, z) points extruded across the width (along X), centred on X.

    taper < 1 shrinks the outline toward the two ends (about its own centre), for bodies that narrow to the sides.
    The workhorse for torsos, prows, feet and housings: draw the side silhouette, give it a width.
    """
    bm = bmesh.new()
    cy = sum(p[0] for p in profile) / len(profile)
    cz = sum(p[1] for p in profile) / len(profile)
    half = width / 2
    if taper == 1.0:
        rings = [(-half, 1.0), (half, 1.0)]
    else:
        rings = [(-half, taper), (-half * 0.55, 1.0), (half * 0.55, 1.0), (half, taper)]
    loops = [[bm.verts.new((x, cy + (y - cy) * k, cz + (z - cz) * k)) for y, z in profile] for x, k in rings]
    n = len(profile)
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1][::-1])
    for a, b in zip(loops, loops[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], b[i], b[j], a[j]))
    _chamfer(bm, chamfer)
    return _object(name, bm)


def ball(radius, name, subdivisions=2):
    """A ball joint: looks the same however the part it carries turns (ankles pitch, roll and yaw on rough ground)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
    return _object(name, bm)


def loft(stations, name, segments=12):
    """A hull skinned over cross-sections along Y: fuselages, noses, canopies, limbs that swell and taper.

    Each station is (y, width, height, z, roundness) or (y, width, height, z, roundness, x): a cross-section centred
    at (x, y, z) in the X-Z plane. roundness 1 is an ellipse, 0 nearly a rectangle with eased corners; values between
    give the cast-and-pressed shapes of real machines. Stations must run in increasing y. `segments` is the number
    of points around each ring (8 or more); the ends are capped flat.
    """
    if len(stations) < 2:
        raise ValueError("a loft needs at least two stations")
    bm = bmesh.new()
    rings = []
    for st in stations:
        y, w, h, z, roundness = st[:5]
        x = st[5] if len(st) > 5 else 0.0
        power = 2.0 / (2.0 + 6.0 * (1.0 - max(0.0, min(1.0, roundness))))  # superellipse: 1 = ellipse, toward 0.25 = boxy
        ring = []
        for k in range(segments):
            t = 2.0 * math.pi * (k + 0.5) / segments
            c, s = math.cos(t), math.sin(t)
            px = math.copysign(abs(c) ** power, c) * w / 2.0
            pz = math.copysign(abs(s) ** power, s) * h / 2.0
            ring.append(bm.verts.new((x + px, y, z + pz)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(segments):
            bm.faces.new((a[k], b[k], b[(k + 1) % segments], a[(k + 1) % segments]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    return _object(name, bm)
