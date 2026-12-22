#!/bin/bash
# tools/check.sh [section,section…] [--preset=green --size=4096 …]: builds and runs the self-test (all of it without sections);
# prints the failures and the verdict only. The whole log: game/.godot/check.log. Exit 0 only when everything is OK.
cd "$(dirname "$0")/../game" || exit 1
[ -f ~/trein-tc/env.sh ] && . ~/trein-tc/env.sh
G=${G:-/Applications/Godot_mono.app/Contents/MacOS/Godot}; T=timeout; command -v gtimeout >/dev/null && T=gtimeout
SEC=""; case "$1" in --*|"") ;; *) SEC="=$1"; shift;; esac
L=${CHECK_LOG:-.godot/check.log}
B=$(dotnet build Trein.csproj 2>&1); echo "$B" | grep -q "Build succeeded" || { echo "$B" | grep -E " error " | sort -u | head -20; echo "BUILD FAILED"; exit 1; }
$T -k 5 "${LIMIT:-170}" "$G" --headless -- --selftest$SEC "$@" > "$L" 2>&1
grep -E '^FAIL|SELFTEST|SCRIPT ERROR|SHADER ERROR|Unhandled' "$L" | cut -c1-700
grep -q 'SELFTEST OK' "$L" && ! grep -qE 'SCRIPT ERROR|SHADER ERROR|Unhandled' "$L"
