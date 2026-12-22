#!/bin/bash
# tools/shot.sh <scene> <out.png> [yaw,pitch,dist] [options…]: a picture of a --build=<scene> at 1280×800 (Linux without a screen).
# The game is built and the old picture deleted first, and an error in the scene stops it at once: a picture that is there is a new one.
#   the camera: "keep" leaves a value as the scene set it (default keep,keep,keep) · RES=640x400 · LIMIT=105 seconds
#   e.g. tools/shot.sh routepeek /tmp/a.png keep,0.8,600 --ui --preset=green
cd "$(dirname "$0")/../game" || exit 1
. ~/trein-tc/env.sh
K=$1; P=$2; shift 2; C=keep,keep,keep; case "$1" in --*|"") ;; *) C=$1; shift;; esac
rm -f "$P"   # build first: else the picture shows the old code
B=$(dotnet build Trein.csproj 2>&1); echo "$B" | grep -q "Build succeeded" || { echo "$B" | grep -E " error " | sort -u | head -5 | cut -c1-250; echo "BUILD FAILED"; exit 1; }
L="$P.log"; : > "$L"
VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json setsid xvfb-run -a -s "-screen 0 1280x800x24" timeout -k 5 "${LIMIT:-105}" "$G" --rendering-driver vulkan --rendering-method mobile \
  --resolution "${RES:-1280x800}" -- --uiscale="${UISCALE:-1.3}" --build="$K" --shot="$P,$C" "$@" > "$L" 2>&1 &
PID=$!
while kill -0 $PID 2>/dev/null; do
  if grep -qE 'SCRIPT ERROR|SHADER ERROR|Unhandled|^ERROR: System\.' "$L"; then sleep 1; kill -- -$PID 2>/dev/null; echo "the scene failed:"; grep -m3 -A3 -E 'SCRIPT ERROR|SHADER ERROR|Unhandled|^ERROR: System\.' "$L" | cut -c1-300; exit 1; fi
  sleep 0.5
done
[ -s "$P" ] || { echo "no picture (time limit?), last lines:"; tail -3 "$L" | cut -c1-300; exit 1; }
echo "$P"
