#!/bin/bash
# tools/stale-imports.sh: before "godot --import". Models imported before their automatic levels were turned on (game/project.godot) keep their old settings
# (*.glb.import, made by Godot, not in git); without that file Godot imports them again with the new ones. Used by every script that imports, and by CI.
cd "$(dirname "$0")/../game" || exit 1
[ -d models ] || exit 0
find models -name '*.glb.import' -exec grep -q 'generate_lods=false' {} \; -print -delete | wc -l | sed 's/^ */models to import again: /'
