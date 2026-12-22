#!/bin/bash
# tools/cloud-setup.sh — makes a fresh Linux container (a cloud session) ready to work on the Godot port:
#   apt packages for pictures (xvfb + lavapipe), .NET 9, Godot 4.7.2 .NET, the models (game/models/*.glb and game/webmodels/*.wm,
#   not in git: taken from the game-latest release, which CI refreshes on every push; built here only if that fails), the C# build
#   and Godot's import. Idempotent: a second run only redoes what is missing. Runs from the SessionStart hook in the background
#   (.claude/settings.json); log in ~/trein-tc/setup.log, ~/trein-tc/READY when done. Then: `. ~/trein-tc/env.sh` gives $G.
# Not here: export templates and the Android SDK (only the APK needs them; CI builds it).
set -o pipefail
R=$(cd "$(dirname "$0")/.." && pwd); TC=${TREIN_TC:-$HOME/trein-tc}; GV=4.7.2
REL=https://github.com/kaasgezicht/oefening/releases/download/game-latest
mkdir -p "$TC"; rm -f "$TC/READY" "$TC/FAILED"
step() { echo "== $(date +%T) $*"; }
fail() { echo "FAILED: $*"; echo "$*" > "$TC/FAILED"; exit 1; }

if [ "$(uname -s)" != Linux ]; then echo "cloud-setup: Linux only (on the Mac see docs/dev.md → Mac)"; exit 0; fi

if command -v apt-get >/dev/null; then
  SUDO=; [ "$(id -u)" = 0 ] || SUDO=sudo
  step "apt: unzip, xvfb, mesa (software Vulkan for pictures)"
  $SUDO apt-get update -qq >/dev/null 2>&1
  $SUDO apt-get install -y -qq unzip curl xvfb libgl1-mesa-dri mesa-vulkan-drivers libvulkan1 libfontconfig1 libxkbcommon0 >/dev/null 2>&1 \
    || echo "apt install failed: headless self-tests still work, pictures may not"
fi

if [ ! -x "$TC/dotnet/dotnet" ]; then
  step ".NET 9"
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$TC/dotnet-install.sh" || fail "download dotnet-install.sh"
  bash "$TC/dotnet-install.sh" --channel 9.0 --install-dir "$TC/dotnet" >/dev/null || fail ".NET install"
fi

GD=$TC/Godot_v${GV}-stable_mono_linux_x86_64; G=$GD/Godot_v${GV}-stable_mono_linux.x86_64
if [ ! -x "$G" ]; then
  step "Godot $GV .NET"
  curl -fsSL -o "$TC/g.zip" "https://github.com/godotengine/godot/releases/download/${GV}-stable/Godot_v${GV}-stable_mono_linux_x86_64.zip" || fail "download Godot"
  (cd "$TC" && unzip -q -o g.zip && rm g.zip) || fail "unzip Godot"
fi

cat > "$TC/env.sh" <<EOF
export DOTNET_ROOT=$TC/dotnet PATH=$TC/dotnet:\$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export G=$G
EOF
. "$TC/env.sh"

cd "$R"
if [ ! -s game/models/cottage.glb ] || [ ! -s game/webmodels/loco.wm ]; then
  step "models from the game-latest release"
  if curl -fsSL -o "$TC/assets.tgz" "$REL/game-assets.tar.gz" && tar -xzf "$TC/assets.tgz" -C game; then
    echo "models from $(cat game/assets-commit.txt 2>/dev/null || echo '?') (this checkout: $(git rev-parse --short HEAD))"
  else
    step "no release pack: building the models here (Blender module + headless browser; 15+ min)"
    pip install -q bpy==5.2.5 && python3 art/build.py --nopreview || echo "Blender models failed"
    { npm ci --no-audit --no-fund >/dev/null 2>&1 || npm install --no-audit --no-fund >/dev/null 2>&1; } \
      && npx playwright install --with-deps chromium >/dev/null 2>&1 && node tools/export-models.js >/dev/null || echo "web models failed"
  fi
fi
[ -s game/models/cottage.glb ] && [ -s game/webmodels/loco.wm ] || fail "models missing"

step "C# build"
cd "$R/game"
dotnet build Trein.csproj 2>&1 | grep -E " error |Build succeeded" | sort -u
[ "${PIPESTATUS[0]}" = 0 ] || fail "C# build"
step "Godot import (first time: a few minutes)"
# models imported before their automatic levels were turned on (project.godot): imported again
{ find models -name '*.glb.import' -exec grep -ls 'generate_lods=false' {} + || true; } | xargs rm -f
timeout 1200 "$G" --headless --import >/dev/null 2>&1
touch "$TC/READY"
step "ready: . $TC/env.sh; cd game; timeout 120 \$G --headless -- --selftest=building 2>&1 | grep -E '^FAIL|SELFTEST'"
