"""Small helpers for the roster blockouts (2026-12-12). No shared body parts live here: every chassis builds its own
legs, arms, torso and head; this only holds orientation helpers for the lofted hull primitive."""
import math

from mechkit import prims

from chassis import harrow_kit as kit

put, both, P = kit.put, kit.both, prims.profile_x
DOWN = (-math.pi / 2, 0, 0)   # a loft's +Y run becomes -Z: limbs hanging from a joint (its z offset becomes +Y, forward)
UP = (math.pi / 2, 0, 0)      # a loft's +Y run becomes +Z: bodies standing on a joint (its z offset becomes -Y, back)


def upright(obj):
    from mathutils import Matrix
    obj.data.transform(Matrix.Rotation(math.pi / 2, 4, "Y"))
    return obj


def allow_all(rig, *pairs):
    for a, b in pairs:
        kit.allow(rig, a, b)
