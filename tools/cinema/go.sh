#!/bin/bash
# go.sh <quality> [quick|build]: model, light and bundles. Quality 0.3 takes about a minute in all, 2.25 three to six.
# With - in place of the quality only the bundles are made again.
here="$(cd "$(dirname "$0")" && pwd)"; q="${1:-0.3}"; how="${2:-quick}"
errors="$(cd "$here/builder" && dotnet build -c Release -v q -nologo 2>&1 | grep -E " error " | sort -u | sed 's/\[[A-Z]:.*//' | head -20)"
[ -n "$errors" ] && { echo "$errors"; exit 1; }
if [ "$q" != "-" ]; then (cd "$here/builder" && dotnet bin/Release/net10.0/PalaceBuilder.dll bake "$q") > "$here/bake.log" 2>&1 || { tail -5 "$here/bake.log"; exit 1; }; grep -E "meshes|light|baked" "$here/bake.log"; fi
[ "$how" = build ] && m=Palace.Build || m=Palace.Quick
WAIT=600 "$here/unity.sh" $m 12 | grep -v "PALACE \(textures\|light\|prefab\|pictures\)"
grep -q "^PALACE built" "$here/unity.log"
