#!/bin/bash
# layers.sh <out.png> <columns> <width of each> names...: cut out layers of characters/ on grey, side by side. a+b+c puts several over each other
FF="${FFMPEG:-ffmpeg}"
D="$(cd "$(dirname "$0")" && pwd)/characters"
out="$1"; cols="$2"; w="$3"; shift 3; args=(); f=""; l=""; lay=""; i=0; k=0
for group in "$@"; do
  first=1; for n in ${group//+/ }; do
    args+=(-i "$(cygpath -m "$D/$n.png")")
    if [ "$first" = 1 ]; then s=$("$FF" -hide_banner -i "$(cygpath -m "$D/$n.png")" 2>&1 | grep -oE "[0-9]{3,4}x[0-9]{3,4}" | head -1); W=${s%x*}; H=${s#*x}; h=$((w*H/W)); f="${f}color=c=${BG:-0x5a6478}:s=${W}x${H}[g$k];[g$k][$i:v]overlay=format=auto[o$i];"; first=; else f="${f}[o$((i-1))][$i:v]overlay=format=auto[o$i];"; fi
    i=$((i+1))
  done
  f="${f}[o$((i-1))]format=rgb24,scale=$w:${HH:-$h}:flags=area[a$k];"; l="$l[a$k]"; lay="$lay|$(( (k%cols)*w ))_$(( (k/cols)*${HH:-$h} ))"; k=$((k+1))
done
if [ $k = 1 ]; then "$FF" -v error -y "${args[@]}" -filter_complex "${f%;}" -map "[a0]" -frames:v 1 "$out"; else "$FF" -v error -y "${args[@]}" -filter_complex "${f}${l}xstack=inputs=$k:layout=${lay:1}:fill=black" -frames:v 1 "$out"; fi
