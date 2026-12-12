"""Builds one chassis:  tools/blender.sh --background --python art/build.py -- <chassis> [options]

  --variant X     use art/chassis/<chassis>_<X>.py (gate-1 silhouette variants)
  --pose NAME     leave the scene in this pose (default stand)
  --review        write review sheets to art/out/<chassis>[_<variant>]/
  --export        write assets/mechs/<chassis>.glb
  --tile PATH     write only the line-up silhouette tile (used by review for the other chassis)
  --keep-blend    save art/out/<chassis>[_<variant>]/<chassis>.blend to look at in Blender

Weapon models:  ... art/build.py -- weapon [all | <id> ...]   ->  assets/weapons/<id>.glb

Exit codes: 0 ok, 1 error, 3 validation failed.
"""
import argparse
import importlib
import os
import sys
import time
import traceback

ART = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(ART)
sys.path.insert(0, ART)


def main(argv):
    import bpy
    from mechkit import blockout, export, finish, masks, review, rig as rigmod, validate

    if argv and argv[0] == "weapon":
        import weapons
        ids = sorted(weapons.specs()) if argv[1:] in ([], ["all"]) else argv[1:]
        for wid in ids:
            path = weapons.export(wid, os.path.join(ROOT, "assets", "weapons", wid + ".glb"))
            print(f"EXPORT {os.path.relpath(path, ROOT)} ({os.path.getsize(path) // 1024} KiB)")
        return 0

    p = argparse.ArgumentParser(prog="build.py")
    p.add_argument("chassis")
    p.add_argument("--variant")
    p.add_argument("--pose", default="stand")
    p.add_argument("--review", action="store_true")
    p.add_argument("--export", action="store_true")
    p.add_argument("--keep-blend", action="store_true")
    p.add_argument("--tile", help="write only this chassis' line-up silhouette tile to this path")
    p.add_argument("--no-validate", action="store_true")
    p.add_argument("--no-dress", action="store_true", help="leave the grey masses as they are (no plates, wreck parts or markings)")
    p.add_argument("--blockout", action="store_true", help="with --export: export even though validation fails (a rough blockout for the engine line-up)")
    p.add_argument("--silhouette", help="write the standing front and side silhouette grids to this JSON file (see art/roster.py)")
    a = p.parse_args(argv)

    t0 = time.time()
    tag = a.chassis + (f"_{a.variant}" if a.variant else "")
    if os.path.exists(os.path.join(ART, "chassis", tag + ".py")):
        module = importlib.import_module(f"chassis.{tag}")
    elif os.path.exists(os.path.join(ART, "rigdata", a.chassis + ".json")) and not a.variant:
        # Not modelled yet: the block stand-in from its rig data.
        module = type("Blocks", (), {"MODEL": a.chassis, "build": staticmethod(blockout.build_blocks)})
    else:
        raise SystemExit(f"no chassis script art/chassis/{tag}.py and no rig data for '{a.chassis}'")
    out = os.path.join(ART, "out", tag)

    rigmod.reset_scene()
    rig = rigmod.load(module.MODEL, getattr(module, "RIG_OVERRIDES", None))
    module.build(rig)
    # A chassis (not a gate variant) is dressed by rule unless its script does its own: plates over every mass, frame
    # names, wreck parts and number spots (mechkit/dress.py).
    if not a.variant and getattr(module, "DRESS", True) and hasattr(module, "MODEL") and not a.no_dress:
        from mechkit import dress
        dress.apply(rig, seed=sum(map(ord, a.chassis)))
    for part in rig.parts:
        # A part may ask for a plain finish (inner bodies under armour plates: no bevel, no wear inset).
        if part.get("finish") == "done":  # weapon models arrive finished
            continue
        plain = part.get("finish") == "plain"
        finish.finish(part, bevel=0.0 if plain else getattr(module, "BEVEL", 0.015),
                      wear_inset=0.0 if plain else getattr(module, "WEAR_INSET", 0.05),
                      bevel_segments=getattr(module, "BEVEL_SEGMENTS", 2))
        masks.bake(part)
    print(f"BUILD {tag}: {len(rig.parts)} parts in {time.time() - t0:.1f} s")

    if a.tile:
        review.lineup_tile(rig, a.tile)
        return 0
    if a.silhouette:
        import json
        with open(a.silhouette, "w", encoding="utf-8") as f:
            json.dump({"name": tag, "front": validate.silhouette(rig, "front"), "side": validate.silhouette(rig, "side")}, f)
        return 0
    if a.no_validate:
        return 0

    t1 = time.time()
    # A designed chassis (ENVELOPE = True in its script) must fit its class envelope; block stand-ins are exempt.
    envelope = None
    if getattr(module, "ENVELOPE", False):
        import json
        with open(os.path.join(ART, "envelopes.json"), encoding="utf-8") as f:
            envelope = json.load(f)[rig.data["class"]]
    failures = validate.run(rig, envelope=envelope)
    for f in failures:
        print(f"VALIDATE FAIL {f.check}: {f.detail}")
    fit = validate.hit_fit(rig)
    m = validate.measure(rig)
    print(f"MEASURE height {m['height']:.2f} width {m['width']:.2f} depth {m['depth']:.2f} stance {m['stance']:.2f} "
          f"legs {m['legs_share']:.0%}")
    print("HIT FIT " + " | ".join(f"{v}: covered {x['covered']:.0%}, spill {x['spill']:.0%}" for v, x in fit.items()))
    if not failures:
        print(f"VALIDATE OK in {time.time() - t1:.1f} s")

    if a.export and failures and a.blockout:
        print(f"EXPORT as a blockout despite {len(failures)} validation failure(s)")
    if a.export and (not failures or a.blockout):
        if a.variant:
            raise SystemExit("--export is for the chassis itself, not a variant")
        path = export.write_glb(rig, os.path.join(ROOT, "assets", "mechs", a.chassis + ".glb"))
        print(f"EXPORT {os.path.relpath(path, ROOT)} ({os.path.getsize(path) // 1024} KiB)")
        from mechkit import hitdata
        hit = hitdata.write(rig, os.path.join(ART, "hitdata", a.chassis + ".json"))
        print(f"HITDATA art/hitdata/{a.chassis}.json ({len(hit['boxes'])} boxes)")
    if a.review:
        t2 = time.time()
        roster = sorted(f[:-5] for f in os.listdir(os.path.join(ART, "rigdata")) if f.endswith(".json") and f != "weapons.json")
        files = review.sheets(rig, out, others=roster)
        print(f"REVIEW {os.path.relpath(out, ROOT)}/ ({', '.join(sorted(files))}) in {time.time() - t2:.1f} s")
    rig.apply_pose(a.pose)
    if a.keep_blend:
        os.makedirs(out, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, a.chassis + ".blend"))
    return 3 if failures else 0  # a failed build still gets its review sheets: they show what is wrong


if __name__ == "__main__":
    code = 1
    try:
        code = main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    except SystemExit as e:
        code = e.code if isinstance(e.code, int) else 1
        if not isinstance(e.code, int) and e.code:
            print(e.code)
    except Exception:
        traceback.print_exc()
    sys.stdout.flush()
    os._exit(code)
