# Trein Bench (native)

A Godot 4.7.2 (C#) app that runs the Trein benchmark world natively, so its speed can be compared with the web version's
"Would Godot help?" check (Settings → Experimental) on the same device.

- **Download (phone):** https://github.com/kaasgezicht/oefening/releases/download/bench-latest/trein-bench.apk
  (Android asks to allow installing from the browser once.) After that, the app's "Check for update" button gets newer builds.
- **Builds:** `.github/workflows/native-bench.yml` builds the APK on every push that changes `native/` and replaces the
  files on the `bench-latest` release (`trein-bench.apk`, `version.txt` = build number).
- **Signing:** `bench.keystore` (password `treinbench`) is committed on purpose: every build must be signed with the same key,
  or Android refuses to install it over the previous one. This app is never published, so the key protects nothing.
- **Build by hand:** Godot 4.7.2 .NET + export templates, .NET 9 SDK, Android SDK (build-tools 35, platform 35), JDK 17+;
  set the SDK and JDK paths in the editor settings, then
  `GODOT_ANDROID_KEYSTORE_RELEASE_PATH=$PWD/bench.keystore GODOT_ANDROID_KEYSTORE_RELEASE_USER=treinbench GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=treinbench godot --headless --export-release Android build/trein-bench.apk`.
- C# on Android is still marked experimental by Godot (it needs .NET 9 for Android).
- **Data and shaders come from the web version**: `node tools/export-bench-world.js` (world, ~10 min) and `node tools/export-bench-shaders.js` (building and object materials). The CPU tasks (`CpuTasks.cs`) mirror `js/cputasks.js`; both must print the same checksums.
- **Local checks**: `godot --headless -- --selftest` (prints the report and `SELFTEST OK`), `xvfb-run godot --rendering-driver opengl3 -- --shot=<place>,<file.png>[,godot]` (a picture of a place).
