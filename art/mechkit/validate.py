"""Hard checks on a built chassis. Everything measurable is asserted here; a failure fails the build.

Checks: name, identity, joint_has_parts, mount_anchor, piston_anchor, degenerate, loose, normals, symmetry, triangles, z_fight, connected, clip,
envelope (when an envelope is given), hit_fit (when thresholds are given).
"""
import re
from dataclasses import dataclass

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from . import rig as rigmod

PART = re.compile(r"^([A-Za-z]+)__(" + "|".join(rigmod.SECTIONS) + r")__([a-z0-9_]+?)(__wreck)?$")
SYMMETRY_TOLERANCE = 0.05  # metres between a left part's mirrored bounds and its right twin's
PISTON_REACH = 0.08  # a ram end may stand this far off the part it is bolted to
EMPTY_JOINTS = {"LegRootL", "LegRootR"}  # joints that carry no parts by design


@dataclass
class Failure:
    check: str
    detail: str


def _bm(obj, world=False):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    if world:
        bm.transform(obj.matrix_world)
    return bm


def _local_bounds(obj):
    cs = [Vector(c) for c in obj.bound_box]
    return (Vector((min(c.x for c in cs), min(c.y for c in cs), min(c.z for c in cs))),
            Vector((max(c.x for c in cs), max(c.y for c in cs), max(c.z for c in cs))))


def _world_bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    return (Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
            Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))))


def measure(rig):
    """Class-envelope measures of the standing model, in metres (legs_share is a fraction of the height)."""
    # Weapon masses (wpn_*) and antennas are not the chassis: barrels, racks and whips would make every envelope a
    # statement about guns and aerials.
    body = [p for p in rig.parts if "__wpn_" not in p.name and "__antenna" not in p.name and not p.name.endswith("__wreck")]
    lo, hi = _world_bounds(body)
    hip = rig.joints["HipL"].matrix_world.translation.z
    stance = abs(rig.joints["AnkleL"].matrix_world.translation.x - rig.joints["AnkleR"].matrix_world.translation.x)
    return {"height": hi.z, "width": hi.x - lo.x, "depth": hi.y - lo.y, "stance": stance, "legs_share": hip / hi.z}


GROWTH = 0.12  # metres a standing overlap may deepen in a pose before it counts as clipping


def _trees(parts):
    """Per part, in the current pose: (BVH, world bounds, sample points: its vertices and face centres)."""
    out = {}
    for p in parts:
        bm = _bm(p, world=True)
        points = [v.co.copy() for v in bm.verts] + [f.calc_center_median() for f in bm.faces]
        out[p.name] = (BVHTree.FromBMesh(bm, epsilon=0.0), _world_bounds([p]), points)
        bm.free()
    return out


def _boxes_apart(a, b):
    return any(a[0][i] > b[1][i] or b[0][i] > a[1][i] for i in range(3))


# Odd directions: rays along axes graze box faces and edges. Three of them, because one ray through an edge between
# two triangles can count that crossing twice and call an outside point inside.
_RAYS = [Vector(d).normalized() for d in ((0.5377, 0.3181, 0.7807), (-0.6113, 0.7421, -0.2749), (0.2233, -0.8651, -0.4491))]


def _inside(point, tree):
    """Whether a point lies inside the closed mesh behind `tree`: a ray from it crosses the surface an odd number of
    times (majority of three rays). The sign of the nearest face's normal is not enough: near an edge it reports
    points outside as inside."""
    votes = 0
    for ray in _RAYS:
        crossings, origin = 0, point
        for _ in range(24):
            loc, _, _, _ = tree.ray_cast(origin, ray)
            if loc is None:
                break
            crossings += 1
            origin = loc + ray * 1e-4
        votes += crossings % 2
    return votes >= 2


def _depth(points, tree, bounds):
    """How far the deepest of the points lies inside the closed mesh behind `tree` (0 if none is inside)."""
    lo, hi = bounds
    deepest = 0.0
    for p in points:
        if not (lo.x <= p.x <= hi.x and lo.y <= p.y <= hi.y and lo.z <= p.z <= hi.z):
            continue
        loc, _, _, dist = tree.find_nearest(p)
        if loc is not None and dist > deepest and _inside(p, tree):
            deepest = dist
    return deepest


def penetration(a, b):
    """How deep two parts cut into each other in the current pose, in metres: the deepest vertex or face centre of
    either inside the other."""
    trees = _trees([a, b])
    (ta, ba, pa), (tb, bb, pb) = trees[a.name], trees[b.name]
    if _boxes_apart(ba, bb):
        return 0.0
    return max(_depth(pa, tb, bb), _depth(pb, ta, ba))


def _intersections(parts, trees=None):
    """Names of part pairs on different joints whose surfaces intersect in the current pose."""
    trees = trees or _trees(parts)
    hits = set()
    for i, a in enumerate(parts):
        for b in parts[i + 1:]:
            if a.parent is b.parent:
                continue
            (ta, ba, _), (tb, bb, _) = trees[a.name], trees[b.name]
            if _boxes_apart(ba, bb):
                continue
            if ta.overlap(tb):
                hits.add(frozenset((a.name, b.name)))
    return hits


def floating(rig, gap=0.03):
    """Groups of parts that touch nothing else while standing: a torso hanging over its hips, a plate in mid-air.

    Two parts are joined when their surfaces intersect, or come within `gap`, or one lies inside the other's bounds.
    Returns the part names of every group except the largest (the machine itself).
    """
    rig.apply_pose("stand")
    parts = [p for p in rig.parts if not p.name.endswith("__wreck")]
    trees = _trees(parts)
    grown = {}
    for p in parts:
        bm = _bm(p, world=True)
        centre = sum((v.co for v in bm.verts), Vector()) / max(1, len(bm.verts))
        for v in bm.verts:  # a slightly inflated copy, so parts that merely touch count as joined
            d = v.co - centre
            v.co += d.normalized() * gap if d.length > 1e-9 else d
        grown[p.name] = BVHTree.FromBMesh(bm, epsilon=0.0)
        bm.free()
    parent = {p.name: p.name for p in parts}

    def find(n):
        while parent[n] != n:
            parent[n] = parent[parent[n]]
            n = parent[n]
        return n

    def inside(a, b):
        return all(b[0][i] - gap <= a[0][i] and a[1][i] <= b[1][i] + gap for i in range(3))

    for i, a in enumerate(parts):
        for b in parts[i + 1:]:
            ba, bb = trees[a.name][1], trees[b.name][1]
            if any(ba[0][k] - gap > bb[1][k] or bb[0][k] - gap > ba[1][k] for k in range(3)):
                continue
            if inside(ba, bb) or inside(bb, ba) or grown[a.name].overlap(grown[b.name]):
                parent[find(a.name)] = find(b.name)
    groups = {}
    for p in parts:
        groups.setdefault(find(p.name), []).append(p.name)
    ordered = sorted(groups.values(), key=len, reverse=True)
    return ordered[1:]


def z_fighting(parts, tolerance=0.003):
    """Pairs of parts with faces lying in the same plane, facing the same way, one over the other: the renderer cannot
    decide which is in front and the surface flickers. Returns [(name, name)]. Faces back to back are hidden and fine."""
    trees = _trees(parts)
    faces = {}
    for p in parts:
        bm = _bm(p, world=True)
        faces[p.name] = [(f.calc_center_median(), f.normal.copy()) for f in bm.faces if f.calc_area() > 2e-3]
        bm.free()
    found = []
    for i, a in enumerate(parts):
        for b in parts[i + 1:]:
            if _boxes_apart(trees[a.name][1], trees[b.name][1]):
                continue
            hit = False
            for x, y in ((a, b), (b, a)):
                tree = trees[y.name][0]
                for centre, normal in faces[x.name]:
                    loc, other, _, dist = tree.find_nearest(centre, tolerance)
                    if loc is not None and other.dot(normal) > 0.995:
                        hit = True
                        break
                if hit:
                    break
            if hit:
                found.append((a.name, b.name))
    return found


def clipping(rig):
    """Clipping in motion, as (pose, pair, metres deeper or None), checked in every solver pose:

    - a pair that is clear while standing and intersects in a pose (None);
    - a pair that overlaps while standing by design (a drum in its socket, a shin over its ankle) and cuts more than
      GROWTH deeper in a pose. Standing overlap alone is the author's choice and shows in the clay sheet.
    """
    was = rig.pose
    rig.apply_pose("stand")
    parts = [p for p in rig.parts if not p.name.endswith("__wreck")]
    trees = _trees(parts)
    standing = _intersections(parts, trees)
    by_name = {p.name: p for p in parts}

    def depth(pair, trees):
        a, b = sorted(pair)
        return max(_depth(trees[a][2], trees[b][0], trees[b][1]), _depth(trees[b][2], trees[a][0], trees[a][1]))

    at_rest = {pair: depth(pair, trees) for pair in standing if pair not in rig.allow_clip}
    found = []
    for pose in rig.data["poses"]:
        if pose == "stand":
            continue
        rig.apply_pose(pose)
        trees = _trees(parts)
        now = _intersections(parts, trees)
        for pair in sorted(now - standing - rig.allow_clip, key=sorted):
            found.append((pose, pair, None))
        for pair in sorted(at_rest, key=sorted):
            a, b = sorted(pair)
            if _boxes_apart(trees[a][1], trees[b][1]):
                continue
            deeper = depth(pair, trees) - at_rest[pair]
            if deeper > GROWTH:
                found.append((pose, pair, deeper))
    rig.apply_pose(was or "stand")
    return found


def hit_fit(rig, step=0.1):
    """How well the hit volumes fit the model, seen from the front and the side (orthographic, standing).

    covered: share of the model's silhouette that lies behind a hit volume (a shot at the visible mech registers).
    spill:   share of the hit volumes' silhouette with no model behind it (a shot that misses the mech still hits).
    """
    rig.apply_pose("stand")
    bm = bmesh.new()
    for p in rig.parts:
        if p.name.endswith("__wreck"):
            continue
        part = _bm(p, world=True)
        tmp = bpy.data.meshes.new("tmp")
        part.to_mesh(tmp)
        part.free()
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    tree = BVHTree.FromBMesh(bm)
    bm.free()
    pose = rig.data["poses"]["stand"]
    spheres = [(rigmod.to_blender(s["center"]), s["radius"]) for s in pose["spheres"]]
    boxes = []
    for b in pose["boxes"]:
        rot = rigmod.quat_to_blender(b["rot"]).to_matrix()
        half = rigmod.to_blender(b["half"])
        boxes.append((rigmod.to_blender(b["center"]), rot.inverted(), Vector((abs(half.x), abs(half.y), abs(half.z)))))

    lo, hi = _world_bounds(rig.parts)
    for c, r in spheres:
        lo = Vector((min(lo.x, c.x - r), min(lo.y, c.y - r), min(lo.z, c.z - r)))
        hi = Vector((max(hi.x, c.x + r), max(hi.y, c.y + r), max(hi.z, c.z + r)))

    def in_volume(origin, direction):
        for c, r in spheres:
            oc = origin - c
            perp = oc - oc.dot(direction) * direction
            if perp.length_squared <= r * r:
                return True
        for c, inv, half in boxes:
            o, d = inv @ (origin - c), inv @ direction
            near, far = -1e9, 1e9
            ok = True
            for i in range(3):
                if abs(d[i]) < 1e-9:
                    if abs(o[i]) > half[i]:
                        ok = False
                        break
                    continue
                t0, t1 = (-half[i] - o[i]) / d[i], (half[i] - o[i]) / d[i]
                near, far = max(near, min(t0, t1)), min(far, max(t0, t1))
            if ok and near <= far:
                return True
        return False

    out = {}
    for view, axis in (("front", 1), ("side", 0)):
        u = 0 if axis == 1 else 1
        direction = Vector((0, -1, 0)) if axis == 1 else Vector((1, 0, 0))
        model = volume = both = 0
        a = lo[u]
        while a <= hi[u]:
            z = lo.z
            while z <= hi.z:
                origin = Vector((0, 0, z))
                origin[u] = a
                origin[axis] = 500.0 if axis == 1 else -500.0
                m = tree.ray_cast(origin, direction)[0] is not None
                v = in_volume(origin, direction)
                model += m
                volume += v
                both += m and v
                z += step
            a += step
        out[view] = {"covered": both / model if model else 0.0, "spill": (volume - both) / volume if volume else 0.0}
    return out


def silhouette(rig, view, rows=48):
    """The standing model's outline as a grid of 0/1 rows (top row first), for comparing chassis with each other.

    Every chassis is scaled to the same height (`rows` cells) so the grid holds its proportions, not its size; the
    grid is 2 x rows cells wide with the model centred in it, feet on the bottom row. view: 'front' or 'side'.
    Antennas are left out (a whip is not a shape); weapons stay in: where a design carries its guns is part of it.
    """
    rig.apply_pose("stand")
    parts = [p for p in rig.parts if not p.name.endswith("__wreck") and "__antenna" not in p.name]
    bm = bmesh.new()
    for p in parts:
        part = _bm(p, world=True)
        tmp = bpy.data.meshes.new("tmp")
        part.to_mesh(tmp)
        part.free()
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    tree = BVHTree.FromBMesh(bm)
    bm.free()
    lo, hi = _world_bounds(parts)
    axis, u = (1, 0) if view == "front" else (0, 1)
    direction = Vector((0, -1, 0)) if view == "front" else Vector((1, 0, 0))
    cell = (hi.z - lo.z) / rows
    mid = (lo[u] + hi[u]) / 2
    grid = []
    for r in range(rows):
        z = hi.z - (r + 0.5) * cell
        row = []
        for c in range(2 * rows):
            origin = Vector((0, 0, z))
            origin[u] = mid + (c + 0.5 - rows) * cell
            origin[axis] = 500.0 if view == "front" else -500.0
            row.append(1 if tree.ray_cast(origin, direction)[0] is not None else 0)
        grid.append(row)
    return grid


def overlap(a, b):
    """How alike two silhouette grids are: shared cells over cells either covers (1 = identical, 0 = disjoint)."""
    both = either = 0
    for ra, rb in zip(a, b):
        for x, y in zip(ra, rb):
            both += x and y
            either += x or y
    return both / either if either else 1.0


def run(rig, envelope=None, budget=80000, hit_thresholds=None):
    """All checks. Returns the failures (empty = valid)."""
    fails = []
    add = lambda check, detail: fails.append(Failure(check, detail))
    rig.apply_pose("stand")
    registered = {id(p) for p in rig.parts}

    named = []
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH":
            continue
        m = PART.match(obj.name)
        if id(obj) not in registered:
            add("name", f"mesh '{obj.name}' is in the scene but was never registered with rig.part")
        elif not m or m.group(1) not in rig.joints:
            add("name", f"'{obj.name}' is not <Joint>__<Section>__<name>[__wreck]")
        else:
            named.append((obj, m))

    for obj, m in named:
        joint = rig.joints[m.group(1)]
        identity = all(abs(obj.matrix_basis[i][j] - (1.0 if i == j else 0.0)) < 1e-6 for i in range(4) for j in range(4))
        if obj.parent is not joint or not identity:
            add("identity", f"'{obj.name}' must sit under Joint__{m.group(1)} with an identity transform")

    with_parts = {m.group(1) for _, m in named}
    for joint in rig.joints:
        if joint not in with_parts and joint not in EMPTY_JOINTS:
            add("joint_has_parts", f"joint {joint} has no parts")

    for empty, m in zip(rig.mounts, rig.data["mounts"]):
        if empty.parent is not rig.joints[m["joint"]] or (empty.location - rigmod.to_blender(m["pos"])).length > 1e-3:
            add("mount_anchor", f"{empty.name} is off its anchor on {m['joint']}")

    # A ram must be bolted to something: each end within a few centimetres of a part that follows the same joint
    # (Philipp: "The leg to foot hydraulics don't connect": both ends hung in the air beside the leg).
    rig.apply_pose("stand")
    for e in rig.extras:
        if not e.name.startswith("Piston__"):
            continue
        at = e.matrix_world.translation
        nearest = None
        for part in rig.parts:
            if part.parent is not e.parent or part.name.endswith("__wreck") or "__wpn_" in part.name:
                continue
            bm = _bm(part, world=True)
            hit = BVHTree.FromBMesh(bm, epsilon=0.0).find_nearest(at)
            bm.free()
            if hit[0] is not None and (nearest is None or hit[3] < nearest):
                nearest = hit[3]
        if nearest is None or nearest > PISTON_REACH:
            gap = "no part on that joint" if nearest is None else f"{nearest:.2f} m from the nearest part"
            add("piston_anchor", f"{e.name} hangs in the air on {e.parent.name}: {gap}")

    triangles = 0
    for obj, m in named:
        bm = _bm(obj)
        if any(f.calc_area() < 1e-9 for f in bm.faces):
            add("degenerate", f"'{obj.name}' has zero-area faces")
        if any(not v.link_faces for v in bm.verts) or any(not e.link_faces for e in bm.edges):
            add("loose", f"'{obj.name}' has loose vertices or edges")
        elif bm.faces and bm.calc_volume(signed=True) < 0:
            add("normals", f"'{obj.name}' is inside out")
        if not m.group(4):
            triangles += sum(len(f.verts) - 2 for f in bm.faces)
        bm.free()
    if triangles > budget:
        add("triangles", f"{triangles} triangles, budget {budget}")

    by_name = {obj.name: obj for obj, _ in named}
    for obj, m in named:
        joint, section, name = m.group(1), m.group(2), m.group(3)
        if not joint.endswith("L") or name in rig.asymmetric:
            continue
        twin = by_name.get(f"{joint[:-1]}R__{section.replace('Left', 'Right')}__{name}{m.group(4) or ''}")
        if twin is None:
            add("symmetry", f"'{obj.name}' has no right-side twin (rig.asymmetric lists the exceptions)")
            continue
        (alo, ahi), (blo, bhi) = _local_bounds(obj), _local_bounds(twin)
        mirrored_lo, mirrored_hi = Vector((-ahi.x, alo.y, alo.z)), Vector((-alo.x, ahi.y, ahi.z))
        # To within a few centimetres: parts cut by the dressing's joint clearances differ by a facet left to right.
        if (mirrored_lo - blo).length > SYMMETRY_TOLERANCE or (mirrored_hi - bhi).length > SYMMETRY_TOLERANCE:
            add("symmetry", f"'{obj.name}' and '{twin.name}' are not mirror images")

    if not fails:  # the geometric checks below assume well-formed parts
        for x, y in z_fighting([p for p in rig.parts if not p.name.endswith("__wreck")]):
            add("z_fight", f"{x} and {y} have faces in the same plane: they will flicker")
        for group in floating(rig):
            add("connected", f"{', '.join(sorted(group)[:4])}{' ...' if len(group) > 4 else ''} ({len(group)} parts) touch nothing else")
        for pose, pair, deeper in clipping(rig):
            what = "intersect" if deeper is None else f"cut {deeper:.2f} m deeper"
            add("clip", f"{' x '.join(sorted(pair))} {what} in pose {pose}")
        if envelope:
            got = measure(rig)
            for key, (lo, hi) in envelope.items():
                if key in got and not lo <= got[key] <= hi:
                    add("envelope", f"{key} {got[key]:.2f} outside [{lo:.2f}, {hi:.2f}]")
        if hit_thresholds:
            for view, fit in hit_fit(rig).items():
                if fit["covered"] < hit_thresholds["covered"]:
                    add("hit_fit", f"{view}: hit volumes cover {fit['covered']:.0%} of the model, need {hit_thresholds['covered']:.0%}")
                if fit["spill"] > hit_thresholds["spill"]:
                    add("hit_fit", f"{view}: {fit['spill']:.0%} of the hit volumes lie outside the model, limit {hit_thresholds['spill']:.0%}")
    return fails
