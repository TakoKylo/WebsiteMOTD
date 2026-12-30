#!/bin/bash
# unity.sh <Palace.Quick|Palace.Build>: the bundle, from what the builder wrote. Quick takes about 10 s, Build is the best compression, for what goes out (15 s, a few minutes the first time). Shows what matters of the log.
here="$(cd "$(dirname "$0")" && pwd)"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$here/unity.ps1")" "$1" > /dev/null
for i in $(seq 1 ${WAIT:-100}); do sleep 1; grep -qE "^PALACE (built|FAILED)|Aborting batchmode|Scripts have compiler errors|threw exception|Exiting batchmode" "$here/unity.log" 2>/dev/null && break; done
grep -E "^PALACE|error CS|Shader error|Shader warning|xception|Aborting" "$here/unity.log" | sort -u | head -${2:-20}
