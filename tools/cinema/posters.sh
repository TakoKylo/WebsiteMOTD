#!/bin/bash
# posters.sh <out.png> <columns> <width of each> names...: some posters on their own ("save-me"), painted anew, side by side
FF="${FFMPEG:-ffmpeg}"
out="$(cygpath -m "$(realpath -m "$1")")"; cd "$(dirname "$0")" || exit 1; cols="$2"; w="$3"; shift 3; names=(); for n in "$@"; do names+=("${n//-/ }"); done
[ -z "$OLD" ] && { (cd builder && dotnet run -c Release -- posters "${names[@]}" 2>&1 | grep -vE "^$|done after"); }
h=$((w*1494/1008)); args=(); f=""; l=""; lay=""; i=0; for n in "$@"; do args+=(-i out/posters/$n.png); f="$f[$i:v]format=rgb24,scale=$w:$h:flags=area[a$i];"; l="$l[a$i]"; lay="$lay|$(( (i%cols)*w ))_$(( (i/cols)*h ))"; i=$((i+1)); done
if [ $i = 1 ]; then "$FF" -v error -y "${args[@]}" -filter_complex "${f%;}" -map "[a0]" -frames:v 1 "$out"; else "$FF" -v error -y "${args[@]}" -filter_complex "${f}${l}xstack=inputs=$i:layout=${lay:1}:fill=black" -frames:v 1 "$out"; fi
