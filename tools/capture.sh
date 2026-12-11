#!/usr/bin/env bash
# In-engine captures of a chassis for review: a still of the line-up and stills of the gait parade.
#   tools/capture.sh <name> [--lineup-index N] [--parade-lane N] [-- extra game args]   -> art/out/captures/<name>/
#   tools/capture.sh compare <a> <b>                                                   -> art/out/captures/<a>_vs_<b>.jpg
# Defaults frame Harrow (line-up index 4, parade lane 1). Rebuilds the solution first: Godot runs the last build.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$ROOT/art/out/captures"
cd "$ROOT"

if [ "${1:-}" = "compare" ]; then
  a="$OUT/$2"; b="$OUT/$3"
  tmp="$(mktemp -d)"
  montage -font DejaVu-Sans -pointsize 20 -label "$2" "$a/lineup.png" -label "$3" "$b/lineup.png" \
          -tile 2x1 -geometry 1280x720+4+4 -background '#202225' -fill white "$tmp/top.png"
  magick "$tmp/top.png" "$a/parade.jpg" "$b/parade.jpg" -background '#202225' -gravity center -append -quality 88 "$OUT/$2_vs_$3.jpg"
  rm -rf "$tmp"
  echo "$OUT/$2_vs_$3.jpg"
  exit 0
fi

name="${1:?usage: capture.sh <name> [--lineup-index N] [--parade-lane N] [-- game args] | capture.sh compare <a> <b>}"; shift
lineup=4; lane=1; extra=()
while [ $# -gt 0 ]; do
  case "$1" in
    --lineup-index) lineup="$2"; shift 2 ;;
    --parade-lane) lane="$2"; shift 2 ;;
    --) shift; extra=("$@"); break ;;
    *) echo "unknown option $1" >&2; exit 1 ;;
  esac
done

dotnet build IRONFEUD.sln 2>&1 | grep -E "error|Error\(s\)" | grep -v " 0 Error" && exit 1
dir="$OUT/$name"; tmp="$dir/frames"
rm -rf "$dir"; mkdir -p "$tmp"

shot() { # shot <frames> <game args...>: records, leaves the frames in $tmp
  local frames="$1"; shift
  rm -f "$tmp"/*
  godot --path . --resolution 1280x720 --fixed-fps 30 --write-movie "$tmp/f.png" --quit-after "$frames" -- "$@" "${extra[@]}" \
    > "$dir/godot.log" 2>&1 || true
  if grep -E "^(ERROR|SCRIPT ERROR)" "$dir/godot.log" | grep -v "ObjectDB instances" | head -5 | grep . ; then echo "capture: errors in $dir/godot.log" >&2; fi
}

# Line-up: one still once the mechs have settled.
shot 60 --lineup --select="$lineup" --camera=orbit --orbit=0.6,1.3,30   # orbit = heading, angle from vertical, distance
cp "$(ls "$tmp"/f*.png | tail -1)" "$dir/lineup.png"

# Close-ups for judging surfaces: front and rear three-quarter.
shot 45 --lineup --select="$lineup" --camera=orbit --orbit=0.6,1.25,14
cp "$(ls "$tmp"/f*.png | tail -1)" "$dir/close-front.png"
shot 45 --lineup --select="$lineup" --camera=orbit --orbit=3.9,1.2,14
cp "$(ls "$tmp"/f*.png | tail -1)" "$dir/close-rear.png"

# Parade: the cycle ramps from a stand to top speed over 12 s; eight stills from 2 s to 16 s.
shot 480 --parade --map=flat --select="$lane" --camera=orbit --orbit=0.9,1.3,30
stills=()
for i in 1 2 3 4 5 6 7 8; do
  f=$(printf "$tmp/f%08d.png" $((i * 60 - 1)))
  [ -f "$f" ] && stills+=("$f")
done
montage "${stills[@]}" -tile 4x2 -geometry 640x360+3+3 -background '#202225' -quality 88 "$dir/parade.jpg"
rm -rf "$tmp"
grep -E "^model |WARNING: model" "$dir/godot.log" || true
echo "$dir/lineup.png"
echo "$dir/parade.jpg"
