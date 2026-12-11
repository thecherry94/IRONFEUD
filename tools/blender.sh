#!/usr/bin/env bash
# Runs the pinned Blender (official 5.2 LTS build) for the mech pipeline; refuses any other build.
# IRONFEUD_BLENDER overrides the binary; IRONFEUD_BLENDER_NOCHECK=1 skips the environment check (inside loops).
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BLENDER="${IRONFEUD_BLENDER:-/mnt/HDD/hobbies/tools/blender-5.2-lts/blender}"
if [ ! -x "$BLENDER" ]; then
  echo "blender.sh: no Blender at '$BLENDER'. Install the official Blender 5.2 LTS build from blender.org there, or set IRONFEUD_BLENDER." >&2
  exit 2
fi
if [ "${IRONFEUD_BLENDER_NOCHECK:-0}" != "1" ]; then
  if ! out="$("$BLENDER" --background --factory-startup --python-exit-code 1 --python "$ROOT/art/check_env.py" 2>&1)"; then
    echo "blender.sh: '$BLENDER' is not usable: $(echo "$out" | grep -m1 'ENV FAIL' || echo "$out" | tail -1)" >&2
    exit 2
  fi
fi
exec "$BLENDER" "$@"
