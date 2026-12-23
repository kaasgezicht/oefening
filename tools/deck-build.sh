#!/bin/zsh
# tools/deck-build.sh — build Trein for the Steam Deck (Linux x86_64, .NET bundled) on the Mac, and optionally copy it over and start it.
# Usage: tools/deck-build.sh                 → game/build/linux/ + game/build/trein-deck.tar.gz
#        tools/deck-build.sh deck@<ip>       → also rsync to ~/trein on the Deck (Desktop mode, `passwd` + `sudo systemctl start sshd`
#                                              once) and start it there on the Deck's screen
# On the Deck: add ~/trein/trein.x86_64 to Steam as a non-Steam game to play it in Game mode.
set -e
cd "${0:A:h}/../game"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
G=/Applications/Godot_mono.app/Contents/MacOS/Godot
out=$(dotnet build Trein.csproj 2>&1); echo "$out" | grep -E " error |Build succeeded" | sort -u; [[ "$out" == *"Build succeeded"* ]] || exit 1
../tools/stale-imports.sh
$G --headless --import >/dev/null 2>&1 || true
rm -rf build/linux && mkdir -p build/linux
$G --headless --export-release "Linux" build/linux/trein.x86_64 2>&1 | grep -E "ERROR|error:" | grep -v EditorSettings | head -10 || true
[[ -s build/linux/trein.x86_64 && -s build/linux/trein.pck ]] || { echo "export failed"; exit 1; }
cp ../tools/bench-options.sh build/linux/   # one command on the Deck: ~/trein/bench-options.sh
tar -czf build/trein-deck.tar.gz -C build linux && ls -la build/trein-deck.tar.gz | awk '{print "deck build", $5/1048576 " MB"}'
if [[ -n "$1" ]]; then
  rsync -az --delete build/linux/ "$1":trein/
  ssh "$1" 'chmod +x ~/trein/trein.x86_64; pkill -f trein.x86_64 || true; cd ~/trein && DISPLAY=:0 nohup ./trein.x86_64 >/dev/null 2>&1 &'
  echo "started on $1"
fi
