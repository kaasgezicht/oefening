#!/bin/bash
# Installs the newest build of Trein, once; after that the game updates itself (main menu, or Menu → More → Check for update).
#   curl -fsSL https://github.com/kaasgezicht/oefening/releases/download/game-latest/install.sh | bash
# Steam Deck / Linux: ~/trein (Desktop mode; then in Steam: Add a Non-Steam Game → Trein). Mac: ~/Applications/Trein.app.
# Saves and settings are kept somewhere else and are not touched.
set -e
B=${TREIN_URL:-https://github.com/kaasgezicht/oefening/releases/download/game-latest}
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
case "$(uname -s)" in
Darwin)
  D="$HOME/Applications"; mkdir -p "$D"; echo "Fetching Trein for the Mac…"; curl -fL --progress-bar -o "$T/t.zip" "$B/trein-mac.zip"
  ditto -xk "$T/t.zip" "$T"; test -x "$T/Trein.app/Contents/MacOS/Trein"
  rm -rf "$D/Trein.app.old"; [ -e "$D/Trein.app" ] && mv "$D/Trein.app" "$D/Trein.app.old"; mv "$T/Trein.app" "$D/"; rm -rf "$D/Trein.app.old"
  echo "Installed: $D/Trein.app"; [ -n "$TREIN_QUIET" ] || open "$D/Trein.app" ;;
Linux)
  [ "$(uname -m)" = x86_64 ] || { echo "Only for x86_64."; exit 1; }
  D="$HOME/trein"; echo "Fetching Trein for the Steam Deck…"; curl -fL --progress-bar -o "$T/t.tgz" "$B/trein-linux.tar.gz"
  mkdir -p "$T/new" "$D"; tar -xzf "$T/t.tgz" -C "$T/new"; test -s "$T/new/trein.pck"; rm -rf "$D/.update"; cp -a --remove-destination "$T/new/." "$D/"; chmod +x "$D/trein.x86_64"
  A="$HOME/.local/share/applications"; mkdir -p "$A"; printf '[Desktop Entry]\nType=Application\nName=Trein\nExec="%s"\nPath=%s\nCategories=Game;\n' "$D/trein.x86_64" "$D" > "$A/trein.desktop"
  echo "Installed: $D/trein.x86_64. For Game mode: Steam → Games → Add a Non-Steam Game → Trein." ;;
*) echo "Only for the Mac and Linux."; exit 1 ;;
esac
