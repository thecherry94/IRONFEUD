#!/usr/bin/env bash
# Rebuilds chassis models and everything derived from them, in the order the pieces depend on each other:
#   tools/refit.sh [--blockout] [chassis ...]      default: every chassis with a build script
# 1. Blender: model -> assets/mechs/<c>.glb and its hit volumes -> art/hitdata/<c>.json
# 2. dotnet build (the hit volumes are compiled into the logic library)
# 3. rig data (art/rigdata/*.json: poses with the new hit volumes, for Blender's fit and clipping checks)
# 4. Godot import of the rebuilt models
# 5. Blender again: validation and the hit-fit numbers against the new rig data
# --blockout exports a model even though validation fails (rough blockouts).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
flags=()
if [ "${1:-}" = "--blockout" ]; then flags+=(--blockout); shift; fi
names=("$@")
if [ ${#names[@]} -eq 0 ]; then
  for f in art/rigdata/*.json; do n=$(basename "$f" .json); [ -f "art/chassis/$n.py" ] && names+=("$n"); done
fi
for n in "${names[@]}"; do
  tools/blender.sh --background --python art/build.py -- "$n" --export "${flags[@]}" 2>&1 | grep -E "^(EXPORT|HITDATA)|Traceback|Error" || true
done
dotnet build IRONFEUD.sln 2>&1 | grep -E " error |Build succeeded" | sort -u
IRONFEUD_RIGEXPORT=1 dotnet test tests/ --filter WriteRigData 2>&1 | grep -E "Passed!|Failed!" || true
godot --path . --headless --import 2>&1 | grep -E "^ERROR" | head -3 || true
for n in "${names[@]}"; do
  echo "== $n"
  tools/blender.sh --background --python art/build.py -- "$n" 2>&1 | grep -E "^(HIT FIT|MEASURE|VALIDATE OK)" || true
  echo "   validation failures: $(tools/blender.sh --background --python art/build.py -- "$n" 2>&1 | grep -c '^VALIDATE FAIL' || true)"
done
