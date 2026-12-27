#!/bin/bash
# tools/update-test.sh [old] [new]: the Update button with two real exported games on Linux: the old one fetches the new one from a server on this machine,
# restarts, and must then be the same to the byte. Without folders it exports both (build 5, and build 6 with one line of code and one shader changed; ~3 min).
# Needs the export templates (linux_release.x86_64) in ~/.local/share/godot/export_templates/4.7.2.stable.mono, xvfb, and $G (~/trein-tc/env.sh).
set -e
cd "$(dirname "$0")/../game"; W=$(mktemp -d); trap 'pkill -9 -f "^$W/play/trein" || true; kill $srv 2>/dev/null || true; rm -rf "$W"' EXIT
exp() { mkdir -p "$W/$1"; sed -i "s/Number = .*;/Number = $1;/" src/core/Build.cs; "$G" --headless --export-release Linux "$W/$1/trein.x86_64" >/dev/null 2>&1 || true; sed -i "s/Number = .*;/Number = 0;/" src/core/Build.cs; test -s "$W/$1/trein.pck"; }
A=$1 B=$2; if [ -z "$B" ]; then A=$W/5 B=$W/6; exp 5; cp shaders/mist.gdshader "$W/keep"; echo '// changed' >> shaders/mist.gdshader; exp 6 || true; cp "$W/keep" shaders/mist.gdshader; fi
"$B/trein.x86_64" --headless -- "--pack-update=$B,$W/rel,update-linux,6" | grep packed; echo 6 > "$W/rel/version.txt"
cp -r "$A" "$W/play"; echo mine > "$W/play/my-notes.txt"; python3 ../tools/update-server.py "$W/rel" 8123 > "$W/served" & srv=$!; sleep 1
XDG_DATA_HOME=$W/user xvfb-run -a -s "-screen 0 640x400x24" timeout 90 bash -c '"$0" --rendering-driver vulkan --rendering-method mobile --resolution 640x400 -- --update-url=http://127.0.0.1:8123 --update-now; for i in $(seq 60); do sleep 1; [ -e "$(dirname "$0")/.update" ] || break; done; pkill -9 -f "^$0"' "$W/play/trein.x86_64" > "$W/log" 2>&1 || true
grep -aE '^update:|put in place' "$W/log" || true
grep bin "$W/served" | awk '{s += $2} END {print "fetched", s / 1e6, "MB"}'
d=$(diff -rq "$W/play" "$B" || true); echo "$d" | grep -v my-notes.txt && { echo "UPDATE TEST FAILED"; exit 1; }; test -f "$W/play/my-notes.txt"; echo "UPDATE TEST OK"
