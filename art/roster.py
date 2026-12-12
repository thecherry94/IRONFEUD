#!/usr/bin/env python3
"""How alike the chassis look: compares the standing silhouettes of every pair, front and side.

    python3 art/roster.py [name ...]        default: every chassis with rig data; a name may be chassis_variant

Each chassis is built in Blender (tools/blender.sh) and reduced to a front and a side silhouette at equal height;
the overlap of two silhouettes is shared area over combined area (1 = the same outline). A pair fails when its mean
overlap is above LIMIT: two designs that are the same shape at thumbnail size, whatever their details.
Philipp, 2026-12-12: "so you don't keep doing the same configurations over and over again".
"""
import json
import os
import subprocess
import sys
import tempfile

ART = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(ART)
LIMIT = 0.62


def overlap(a, b):
    both = either = 0
    for ra, rb in zip(a, b):
        for x, y in zip(ra, rb):
            both += x and y
            either += x or y
    return both / either if either else 1.0


def silhouettes(name, tmp):
    chassis, _, variant = name.partition("_")
    path = os.path.join(tmp, name + ".json")
    args = [os.path.join(ROOT, "tools", "blender.sh"), "--background", "--python", os.path.join(ART, "build.py"), "--", chassis]
    if variant:
        args += ["--variant", variant]
    subprocess.run(args + ["--silhouette", path], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def main(names):
    if not names:
        names = sorted(f[:-5] for f in os.listdir(os.path.join(ART, "rigdata")) if f.endswith(".json") and f != "weapons.json")
    with tempfile.TemporaryDirectory() as tmp:
        sil = {n: silhouettes(n, tmp) for n in names}
    width = max(len(n) for n in names) + 1
    print("mean of front and side overlap (front/side); limit %.2f" % LIMIT)
    print(" " * width + "".join(f"{n[:16]:>18}" for n in names[1:]))
    worst = []
    for i, a in enumerate(names[:-1]):
        cells = []
        for b in names[1:]:
            if names.index(b) <= i:
                cells.append(" " * 18)
                continue
            f, s = overlap(sil[a]["front"], sil[b]["front"]), overlap(sil[a]["side"], sil[b]["side"])
            mean = (f + s) / 2
            cells.append(f"{mean:.2f}{'!' if mean > LIMIT else ' '}({f:.2f}/{s:.2f})".rjust(18))
            if mean > LIMIT:
                worst.append((mean, a, b))
        print(f"{a:<{width}}" + "".join(cells))
    for mean, a, b in sorted(worst, reverse=True):
        print(f"TOO ALIKE: {a} and {b} overlap {mean:.2f}")
    return 1 if worst else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
