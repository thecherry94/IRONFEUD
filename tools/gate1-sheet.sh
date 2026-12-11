#!/usr/bin/env bash
# Composes the gate-1 comparison sheet of a chassis' silhouette variants from their review sheets:
#   tools/gate1-sheet.sh harrow "a=A  trooper: ..." "b=B  prow: ..."   -> art/out/<chassis>_gate1.jpg
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
chassis="$1"; shift
cd "$ROOT/art/out"
T=$(mktemp -d); rows=()
for spec in "$@"; do
  v="${spec%%=*}"; title="${spec#*=}"; d="${chassis}_$v"
  magick "$d/clay.jpg" -crop 652x640+0+6 +repage "$T/f.png"      # front
  magick "$d/clay.jpg" -crop 652x640+652+6 +repage "$T/s.png"    # side
  magick "$d/clay.jpg" -crop 652x640+0+681 +repage "$T/q.png"    # three-quarter
  magick "$d/lineup.png" -resize x380 -bordercolor white -border 0x14 "$T/l.png"   # the roster at common scale
  magick "$T/f.png" "$T/s.png" "$T/q.png" +append "$T/row.png"
  magick "$T/row.png" "$T/l.png" -background white -gravity center -append -gravity northwest -font DejaVu-Sans-Bold \
         -pointsize 34 -fill '#c0392b' -annotate +20+14 "$title" "$T/v_$v.png"
  rows+=("$T/v_$v.png")
done
magick "${rows[@]}" -background '#888' -splice 0x6 -append -quality 86 "${chassis}_gate1.jpg"
rm -rf "$T"
echo "$ROOT/art/out/${chassis}_gate1.jpg"
