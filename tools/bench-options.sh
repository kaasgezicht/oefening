#!/bin/bash
# tools/bench-options.sh [seconds per measurement, default 1.5]
# What each choice of Settings → Speed saves (ms a picture), at four places of the busy game, with the choice off, on, off, on. One command, about
# 15 minutes a renderer; don't use the machine meanwhile. Works on the Mac (from the repo) and on the Steam Deck (from ~/trein, tools/deck-build.sh
# puts it there): the second run is with the other renderer, for the light effects and FSR 2.
# ONLY=village,Water: one place and the choices with that word. RENDERERS=mobile: one renderer.
# Writes bench/options-<machine>-<renderer>.md; the presets in core/Settings.cs are set from those tables.
cd "$(dirname "$0")"; SECS=${1:-1.5}; HOST=$(uname -s)-$(uname -m)
if [ -x ./trein.x86_64 ]; then RUN=(./trein.x86_64); OUT=$PWD/bench
else
  cd ../game; G=${G:-/Applications/Godot_mono.app/Contents/MacOS/Godot}; export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet} PATH=${DOTNET_ROOT:-$HOME/.dotnet}:$PATH; OUT=$(cd .. && pwd)/bench
  dotnet build Trein.csproj 2>&1 | grep -q "Build succeeded" || { echo "build failed"; exit 1; }; RUN=("$G")
fi
mkdir -p "$OUT"; OK=0
for R in ${RENDERERS:-mobile forward_plus}; do
  F="$OUT/options-$HOST-$R.md"; rm -f "$F"
  "${RUN[@]}" --rendering-method $R --resolution ${RES:-1280x800} -- --size=${SIZE:-8192} --seed=7 --shot=/tmp/trein-options.png,keep,keep,keep "--bench-options=$F,$SECS${ONLY:+,$ONLY}" 2>&1 | grep -aE --line-buffered "^options|SCRIPT ERROR|Exception"
  if [ -s "$F" ]; then cat "$F"; else echo "no table for $R"; OK=1; fi
done
exit $OK
