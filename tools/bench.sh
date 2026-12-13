#!/bin/bash
# tools/bench.sh [--set] [--sizes="8192 131072"]
# Runs the --bench camera paths (game speeds: zoom, train 40 m/s, plane 80 m/s, map drag 300 m/s, orbit, high pass) on each world
# size, keeps the CSVs and the summary in bench/runs/<date>-<commit>/, and prints the change against bench/baseline.json.
# --set makes this run the baseline (and rewrites bench/BASELINE.md). Keeps the display awake (a sleeping display stalls the GPU).
# Compare only runs from the same session: the M1 Air's speed varies with heat (the same commit measured 150 and 75 fps).
set -e
cd "$(dirname "$0")/.."
SET=0; SIZES="8192 131072"
for a in "$@"; do case $a in --set) SET=1;; --sizes=*) SIZES="${a#--sizes=}";; esac; done
G=${G:-/Applications/Godot_mono.app/Contents/MacOS/Godot}
TO=$(command -v gtimeout || command -v timeout)
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet} PATH=$DOTNET_ROOT:$PATH
(cd game && dotnet build Trein.csproj 2>&1 | grep -qE "Build succeeded") || { echo "build failed"; exit 1; }
REV=$(git rev-parse --short HEAD)$(git diff --quiet || echo "+")
OUT=bench/runs/$(date +%Y%m%d-%H%M)-$REV; mkdir -p "$OUT"
caffeinate -d -w $$ &
for S in $SIZES; do
  echo "== $S m"
  (cd game && $TO -k 10 600 "$G" --rendering-method mobile --resolution 1280x800 -- --size=$S --shot=/tmp/trein-bench.png,keep,keep,keep --bench="$PWD/../$OUT/bench-$S.csv" 2>&1 | grep -E "^bench [a-z]+:" | tee "../$OUT/summary-$S.txt")
  grep -E "triangles [0-9]|nodes by view" "$HOME/Library/Application Support/Godot/app_userdata/Trein/logs/trein.log" 2>/dev/null | sed 's/^ *[0-9.,]* *//' >> "$OUT/summary-$S.txt" || true
done
python3 tools/bench_compare.py "$OUT" $([ $SET = 1 ] && echo --set) --rev "$REV"
