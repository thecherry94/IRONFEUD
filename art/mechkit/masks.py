"""Paint masks in vertex colours: what the game's paint shader (src/Mech/mech_paint.gdshader) reads instead of textures.

Per face corner, attribute "Col":
  R  region: 0 bare metal (frame, joints, weapons), 0.25 glass, 0.5 base paint, 1 pattern paint. One value per part.
  G  edge wear: 1 on convex edges, 0 inside faces. finish() insets big faces so there are vertices to carry the 0.
  B  cavity: 1 in the open, toward 0 in inside corners, where grime collects and light does not reach.
"""
import math

import bmesh

ATTRIBUTE = "Col"
REGIONS = {"metal": 0.0, "glass": 0.25, "base": 0.5, "pattern": 1.0}
WORN_AT = math.radians(9)     # a convex edge this sharp or sharper is fully worn (a bevel splits 90 into ~10-40 degree steps)
CAVITY_AT = math.radians(80)  # an inside corner this sharp is a full cavity


def paint(obj, region):
    """Says what a part is made of or painted with. Unpainted parts are base armour."""
    if region not in REGIONS:
        raise ValueError(f"unknown paint region '{region}'; one of {sorted(REGIONS)}")
    obj["paint"] = region
    return obj


def bake(obj):
    """Writes the masks into the part's vertex colours. Run after finish()."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    wear, cavity = {}, {}
    for v in bm.verts:
        convex = concave = 0.0
        for e in v.link_edges:
            if len(e.link_faces) != 2:
                continue
            angle = e.calc_face_angle(0.0)
            if e.is_convex:
                convex = max(convex, angle)
            else:
                concave = max(concave, angle)
        wear[v.index] = min(1.0, convex / WORN_AT)
        cavity[v.index] = 1.0 - min(1.0, concave / CAVITY_AT)
    bm.free()
    region = REGIONS[obj.get("paint", "base")]
    old = mesh.color_attributes.get(ATTRIBUTE)
    if old is not None:
        mesh.color_attributes.remove(old)
    attr = mesh.color_attributes.new(name=ATTRIBUTE, type="FLOAT_COLOR", domain="CORNER")
    for i, loop in enumerate(mesh.loops):
        attr.data[i].color = (region, wear[loop.vertex_index], cavity[loop.vertex_index], 1.0)
    mesh.color_attributes.active_color = attr
    mesh.color_attributes.render_color_index = list(mesh.color_attributes).index(attr)
    return obj
