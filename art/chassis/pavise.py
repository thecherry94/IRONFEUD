"""Pavise, heavy: a walker pod (the "prow" variant Philipp kept from Harrow's first gate; a chassis of its own since
2026-12-12). A long fuselage carried forward of the hips on reverse-knee legs, its front a thick sloped glacis with a
glazed top; a gun turret on its back; a weapon pod on a trunnion either side instead of arms; the rack on the rear
deck. Blockout: grey masses only."""
from mechkit import prims

import weapons
from chassis import harrow_kit as kit
from chassis.bascinet_kit import upright as bk_upright

MODEL = "Pavise"
ENVELOPE = False
BEVEL = 0.0


def build(rig):
    kit.digitigrade_legs(rig, bone=(1.0, 1.1))
    kit.pelvis(rig, width=4.9, depth=2.6)
    put, P = kit.put, prims.profile_x

    # The fuselage: centre spine and a side sponson either side, all running forward into the prow.
    put(rig, "Torso", "Torso", "spine",
        P([(-3.0, 0.3), (1.0, -0.35), (4.3, 0.35), (4.7, 1.25), (3.3, 2.5), (-1.2, 2.95), (-3.3, 2.2)], 2.3, "spine", chamfer=0.14))
    kit.pair_on_centre(rig, "Torso", "sponson",
                       lambda s: P([(-2.7, 0.45), (0.9, -0.1), (3.5, 0.45), (3.9, 1.2), (2.6, 2.1), (-1.3, 2.45), (-2.9, 1.9)],
                                   1.55, "sponson", chamfer=0.14), x=1.9)
    put(rig, "Head", "Cockpit", "canopy", prims.loft([(-0.9, 1.5, 0.7, 0.05, 0.6), (0.0, 1.6, 0.8, 0.0, 0.6), (0.9, 1.1, 0.45, -0.2, 0.6)], "canopy"), paint="glass")
    rig.allow_clip.add(frozenset(("Head__Cockpit__canopy", "Torso__Torso__spine")))

    # Weapon pods on trunnions: the "arms".
    kit.both(rig, "ShoulderL", "ArmLeft", "trunnion", lambda: prims.drum(0.8, 1.3, 16, "trunnion"), at=(-0.2, 0, 0))
    kit.both(rig, "ElbowL", "ArmLeft", "pod",
             lambda: P([(-1.9, -0.85), (1.7, -0.85), (2.1, -0.1), (1.7, 0.95), (-1.6, 0.95), (-2.1, 0.1)], 1.5, "pod", chamfer=0.13))
    # A turret ring on the back for the main gun, and a glazed nose: the canopy wraps the top of the prow.
    put(rig, "Torso", "Torso", "turret", bk_upright(prims.drum(1.0, 0.9, 14, "turret")), at=(0, -0.4, 3.3))
    put(rig, "Torso", "Torso", "turret_ring", bk_upright(prims.drum(1.2, 0.3, 14, "ring")), at=(0, -0.4, 2.9), paint="metal")
    weapons.attach(rig)
    kit.allow(rig, "turret", "spine")
    kit.allow(rig, "turret_ring", "spine")
    kit.allow(rig, "turret", "turret_ring")
