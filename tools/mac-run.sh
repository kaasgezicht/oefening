#!/bin/zsh
# tools/mac-run.sh — build Trein on the Mac (M1) and install it on the phone connected by USB.
# Usage: tools/mac-run.sh [--selftest] [--no-install]
# Signs with game/trein.keystore (same key as CI, so it installs over the CI build and keeps the saves). The version code is the
# one installed on the phone (Android refuses a lower one; the same one reinstalls fine), so a later CI build still updates it.
set -e
cd "${0:A:h}/../game"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:/opt/homebrew/share/android-commandlinetools/platform-tools:$PATH
export JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home
G=/Applications/Godot_mono.app/Contents/MacOS/Godot
[[ -s models/cottage.glb && -s webmodels/cottage@0.wm ]] || { echo "models missing: see CLAUDE.md (Mac)"; exit 1; }
out=$(dotnet build Trein.csproj 2>&1); echo "$out" | grep -E " error |Build succeeded" | sort -u
[[ "$out" == *"Build succeeded"* ]] || exit 1
../tools/stale-imports.sh
$G --headless --import 2>&1 | grep -E "ERROR" | head -5 || true
if [[ "$1" == "--selftest" ]]; then
  gtimeout 300 $G --headless -- --selftest 2>&1 | grep -E "^FAIL|SELFTEST"; shift
fi
code=$(adb shell dumpsys package nl.kaasgezicht.trein 2>/dev/null | grep -m1 -o "versionCode=[0-9]*" | cut -d= -f2)
code=${code:-1}
cp export_presets.cfg ${TMPDIR:-/tmp}/trein-presets.$$
trap 'mv ${TMPDIR:-/tmp}/trein-presets.$$ export_presets.cfg' EXIT
sed -i '' "s/^version\/code=.*/version\/code=$code/; s/^version\/name=.*/version\/name=\"$code-mac\"/" export_presets.cfg
mkdir -p build; rm -f build/trein.apk
GODOT_ANDROID_KEYSTORE_RELEASE_PATH=$PWD/trein.keystore GODOT_ANDROID_KEYSTORE_RELEASE_USER=treinbench \
GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=treinbench \
  $G --headless --export-release "Android" build/trein.apk 2>&1 | grep -E "ERROR|error:" | head -10 || true
[[ -s build/trein.apk ]] || { echo "export failed"; exit 1; }
ls -la build/trein.apk | awk '{print "apk", $5/1048576 " MB"}'
[[ "$1" == "--no-install" ]] && exit 0
adb install -r build/trein.apk | tail -1
adb shell monkey -p nl.kaasgezicht.trein -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
echo "started on $(adb shell getprop ro.product.model)"
