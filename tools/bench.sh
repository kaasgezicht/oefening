#!/bin/bash
# tools/bench.sh [--set] [--quick] [--sizes="8192 131072"] [--renderer=mobile|forward_plus] [--quality=low|medium|high|ultra]
#                [--opt=Name=value ...] [--name=<label>] [--busy] [--stalls]
# Runs the --bench camera paths (game speeds: zoom, train 40 m/s, plane 80 m/s, map drag 300 m/s, orbit, high pass) on each world
# size, keeps the CSVs and the summary in bench/runs/<date>-<commit>[-<name>]/, and prints the change against bench/baseline.json.
#   --quick         only the 8 km world
#   --renderer      the renderer (default mobile; the High/Ultra lighting needs forward_plus)
#   --quality       a quality preset for the run (not saved); --opt=Name=value sets one setting (e.g. --opt=VolFog=false)
#   --busy          first the busy game (--build=busy: 40 trains, 60 km, grown villages, boats out): ms and garbage per system standing
#                   still (paused, 1x, 8x), flying and riding along, into busy.txt (about a minute; no baseline)
#   --stalls        first the single slow frames on the same flights (--stalls: every system's slowest frame, the garbage collector's pauses,
#                   models waited for, how near plants and houses were missing), into stalls.txt (about two minutes; no baseline)
#   --set           make this run the baseline (rewrites bench/BASELINE.md; only for the default renderer and settings)
# The same world every run (seed 7). Runs that hang on exit are stopped once their CSV has stopped growing; leftover test runs
# (--bench, --selftest, --shot) are stopped first, since they skew the numbers. The lighting the game really used is printed.
# Compare only runs from the same session: the M1 Air's speed varies with heat (the same commit measured 150 and 75 fps).
set -e
cd "$(dirname "$0")/.."
SET=0; BUSY=0; STALLS=0; SIZES="8192 131072"; RENDERER=mobile; NAME=""; GARGS=()
for a in "$@"; do case $a in
  --set) SET=1;; --busy) BUSY=1;; --stalls) STALLS=1;; --quick) SIZES="8192";; --sizes=*) SIZES="${a#--sizes=}";;
  --renderer=*) RENDERER="${a#--renderer=}";; --name=*) NAME="-${a#--name=}";;
  --quality=*) GARGS+=("$a");; --opt=*) GARGS+=("--set=${a#--opt=}");;
  *) echo "unknown option $a"; exit 2;;
esac; done
CUSTOM=0; [ ${#GARGS[@]} -gt 0 ] || [ "$RENDERER" != mobile ] && CUSTOM=1
[ $SET = 1 ] && [ $CUSTOM = 1 ] && { echo "--set only for the default renderer and settings"; exit 2; }
G=${G:-/Applications/Godot_mono.app/Contents/MacOS/Godot}
LOG="$HOME/Library/Application Support/Godot/app_userdata/Trein/logs/trein.log"
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet} PATH=$DOTNET_ROOT:$PATH
(cd game && dotnet build Trein.csproj 2>&1 | grep -qE "Build succeeded") || { echo "build failed"; exit 1; }
pkill -9 -f "Godot.*-- .*--(bench|selftest|shot)" 2>/dev/null && echo "(stopped leftover test runs)" || true
REV=$(git rev-parse --short HEAD)$(git diff --quiet || echo "+")
OUT=bench/runs/$(date +%Y%m%d-%H%M)-$REV$NAME; mkdir -p "$OUT"
caffeinate -d -w $$ &
if [ $BUSY = 1 ]; then
  echo "== busy game (8192 m)"
  (cd game && exec "$G" --rendering-method $RENDERER --resolution 1280x800 -- --size=8192 --seed=7 "${GARGS[@]}" --shot=/tmp/trein-bench.png,keep,keep,keep --build=busy --measure > "$PWD/../$OUT/out-busy.txt" 2>&1) &
  P=$!; T0=$(date +%s); while kill -0 $P 2>/dev/null && [ $(( $(date +%s) - T0 )) -lt 240 ]; do sleep 2; done; kill -9 $P 2>/dev/null || true; wait $P 2>/dev/null || true
  grep -aE "^measure " "$OUT/out-busy.txt" | tee "$OUT/busy.txt" | cut -c1-240 || true
fi
if [ $STALLS = 1 ]; then
  echo "== slow frames (8192 m)"
  (cd game && exec "$G" --rendering-method $RENDERER --resolution 1280x800 -- --size=8192 --seed=7 "${GARGS[@]}" --shot=/tmp/trein-bench.png,keep,keep,keep --stalls > "$PWD/../$OUT/out-stalls.txt" 2>&1) &
  P=$!; T0=$(date +%s); while kill -0 $P 2>/dev/null && [ $(( $(date +%s) - T0 )) -lt 240 ]; do sleep 2; done; kill -9 $P 2>/dev/null || true; wait $P 2>/dev/null || true
  grep -aE "^stalls " "$OUT/out-stalls.txt" | tee "$OUT/stalls.txt" | cut -c1-240 || true
fi
for S in $SIZES; do
  echo "== $S m ${GARGS[*]} ($RENDERER)"
  CSV="$PWD/$OUT/bench-$S.csv"
  (cd game && exec "$G" --rendering-method $RENDERER --resolution 1280x800 -- --size=$S --seed=7 "${GARGS[@]}" \
     --shot=/tmp/trein-bench.png,keep,keep,keep --bench="$CSV" > "$PWD/../$OUT/out-$S.txt" 2>&1) &
  P=$!; T0=$(date +%s)
  while kill -0 $P 2>/dev/null; do
    if [ -f "$CSV" ] && [ $(( $(date +%s) - $(stat -f %m "$CSV") )) -gt 30 ]; then kill -9 $P 2>/dev/null; echo "(stopped: it hung after the run)"; break; fi
    [ $(( $(date +%s) - T0 )) -gt 1200 ] && { kill -9 $P 2>/dev/null; echo "(stopped: over 20 min)"; break; }
    sleep 3
  done
  wait $P 2>/dev/null || true
  grep -aE "^bench [a-z]+:" "$OUT/out-$S.txt" | grep -v "|" > "$OUT/summary-$S.txt" || true
  grep -aE "lighting: F\+" "$LOG" | head -1 | sed 's/^ *[0-9.,]* *//' | tee -a "$OUT/summary-$S.txt" || true
  grep -aE "triangles [0-9]|nodes by view" "$LOG" 2>/dev/null | sed 's/^ *[0-9.,]* *//' >> "$OUT/summary-$S.txt" || true
done
python3 tools/bench_compare.py "$OUT" $([ $SET = 1 ] && echo --set) $([ $CUSTOM = 1 ] && echo --nobase) --rev "$REV"
