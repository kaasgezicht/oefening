#!/bin/zsh
# tools/mac-play.sh — play Trein in a window on the Mac with the developer tools (F4 bar, F2 mark a problem → reports/,
# F5/F9 quick save/load, F6 pause, F7/F8 speed). Extra arguments go to the game, e.g. --report=reports/<folder>, --load=<slot>.
set -e
cd "${0:A:h}/../game"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
G=/Applications/Godot_mono.app/Contents/MacOS/Godot
out=$(dotnet build Trein.csproj 2>&1); echo "$out" | grep -E " error |Build succeeded" | sort -u
[[ "$out" == *"Build succeeded"* ]] || exit 1
# models imported before their automatic levels were turned on (project.godot): imported again
{ find models -name '*.glb.import' -exec grep -ls 'generate_lods=false' {} + || true; } | xargs rm -f
$G --headless --import >/dev/null 2>&1 || true
exec $G --path . -- "$@"
