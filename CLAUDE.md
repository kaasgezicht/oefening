# Trein — working notes for Claude (read every session; keep this file short)

## What we are doing
Porting the web train game (`trein.html`, `js/`, `buildings/`; frozen, bug fixes only) to Godot 4.7.2 .NET/C#. **Target: Steam Deck**
(Linux x86_64, 1280×800, `tools/deck-build.sh [deck@ip]`); development on the user's MacBook M1 (`tools/mac-play.sh`). The Pixel/Android
is on hold (since 12 Dec 2026; CI still builds the APK).
Style: cute, cartoon, soft — not low poly. **`trein-godot-plan.md` is the source of truth**: read its Steps and Checklist
before starting; update the checklist and add a short log entry with every commit.
- The web code is the behaviour reference: `grep -n` for the function you are porting (e.g. `addTwin` in js/build.js) and
  read only that range. `trein-handoff.md` (~2900 lines, web history) is never read whole: grep it for a topic.

## Rules
- Branch `claude/trein-village-growth-texture-lhhj3b`; `git push -u origin claude/trein-village-growth-texture-lhhj3b`. No PR unless asked.
- Commit messages end with the two trailer lines from the session's attribution note. No model names in code, commits or files.
- The user prefers clarifying questions before long code; when they say "continue", do the next unchecked item of the plan.
- Report briefly: what was done, what was tested, numbers that matter (triangles, ms), what is left.

## Reuse first (saves tokens and bake time)
Before writing anything new, check what can be extended:
- Web models: every model of the web version can be imported (`node tools/export-models.js`, then `WebModels.Get/Place/Building`);
  add a system's builders to the exporter rather than remodelling. Names: `game/webmodels/index.json`.
- Models: `art/lib/kit.py` (box, cyl, sphere, tube, join, bake), `art/models/station.py` (B, rod, beam, Face/walls, block, gable,
  roof, arch, door, chimney, lamp, lantern, bench, planter, basket, board, clock, canopy), `platform.py` (piece, ramp),
  `island.py` (island pieces, shelter), `footbridge.py` (span). Variants are parameters (`station.build(grand=True)`), not copies.
- Code: an existing scenario in `Main.cs` (`--build=<kind>`) or self-test block is the template for a new one.

## Models: read `art/ART.md` first
Shape in the mesh, surface detail in `model.gdshader` (material number in the vertex alpha). Budgets are a **density per m² of
footprint** (one-off ≤ 350, repeated ≤ 300, line pieces ≤ 200), not a fixed count; hard limit ≤ 1.2 M triangles in view on the
phone (the Deck has more headroom; keep the budgets). Always `python3 art/build.py <model> --count` before baking. Why, numbers and helper defaults: `art/ART.md`.

## Lessons (cost real tokens and bake time — don't repeat)
- The first station was 1.35 M triangles, then 270k raw: all the detail was geometry. The causes were in shared helpers, not the
  model: `box` beveled every edge in 3 steps (now 1 below 1 m, 2 above); `cyl` put rounded ends on 2 cm rods (none below
  r 0.08 now); `tube` ignored `verts` and made 16 sides × 12 rings per point (now `verts` sides, `res` rings); `tile_row` used 6
  strips per tile with 2-step bevels; the valance was hundreds of separate pieces (now one zigzag plate). Same model after: 67k.
- Check helpers for hidden costs (default bevel steps, curve resolution) before blaming or rewriting a model.
- Never iterate on a model by full bakes (5–13 min each): use `--count`, then one bake.
- Don't start from scratch when an approved design exists in code: the web version's shaders/models are the reference
  (`native/shaders/kit.gdshader` has the house-kit materials ported text for text).
- After a context summary, read `CLAUDE.md` and the plan, not whole source files; grep for what is needed.
- To check a shader input, render it as false colours (one wide shot), don't hunt with camera angles; revert after.
- Scripted edits: never append a `// comment` to a line that has code after the insertion point (it comments the rest out; happened 4×).
- Flicker = same-plane overlaps or sub-pixel steps: run `build.py <model> --zfight` before baking; never model roof courses.

## Commands (`SP` = this session's scratchpad; the toolchain lives in `$SP/tc` and must be reinstalled in a new container)
```
export DOTNET_ROOT=$SP/tc/dotnet PATH=$SP/tc/dotnet:$PATH
G=$SP/tc/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64
cd game && dotnet build Trein.csproj 2>&1 | grep -E " error |Build succeeded" | sort -u
timeout 300 $G --headless -- --selftest 2>&1 | grep -E "^FAIL|SELFTEST"          # must print SELFTEST OK; the world is random: --seed=N to compare
$G --headless --import                                                         # after new/changed .glb
VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json timeout 500 xvfb-run -a -s "-screen 0 1280x720x24" $G \
  --rendering-driver vulkan --rendering-method mobile --resolution 1100x700 -- --uiscale=1.3 --build=<kind> --shot=<png>,<yaw|keep>,<pitch>,<dist>
# ultra lighting: --rendering-method forward_plus ... -- --quality=ultra (slow on the software GPU: run it in the background)
python3 art/build.py <model ...> --samples 16      # from the repo root; build only the models you changed
```
**Mac (M1, the user's machine; Pixel 9a on USB)** — installed: .NET 9 (`~/.dotnet`), Godot 4.7.2 .NET (`/Applications/Godot_mono.app`),
export templates (`~/Library/Application Support/Godot/export_templates/4.7.2.stable.mono`), JDK 17 (`brew openjdk@17`), Android SDK
(`/opt/homebrew/share/android-commandlinetools`: platform-tools, build-tools 35/36, android-35/36; set in the editor settings),
bpy 5.2.5 in `~/.local/trein-bpy` (Python 3.13), `gtimeout` (coreutils). Models are not committed: bake `game/models` with
`~/.local/trein-bpy/bin/python art/build.py --nopreview`; `game/webmodels`: `node tools/export-models.js` (node + playwright installed, ~1 min). macOS disks ignore case: web model files
are case-safe (`farmHouse` → `farm+house.wm`, `WebModels.FileOf`).
```
tools/mac-play.sh [--report=reports/<dir>] [--load=<slot>]   # play in a window with dev tools: F1 bar, F2 mark a problem → reports/<dir>, F3 sound chooser
                                                # (note.md, shot.png with a red ring, save.json, mark.json); --mark=<note> after --build makes one
tools/deck-build.sh [deck@<ip>]                 # Steam Deck build (game/build/linux, trein-deck.tar.gz); with an address: rsync + start
tools/bench.sh [--set]                          # benchmark at game speeds (8 + 128 km) vs bench/BASELINE.md; run after every feature
tools/mac-run.sh [--selftest] [--no-install]   # C# build, import, (self-test), signed APK with the phone's version code, install + start
G=/Applications/Godot_mono.app/Contents/MacOS/Godot; export DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH   # then the commands above (gtimeout)
$G --rendering-method mobile --resolution 1100x700 -- --build=<kind> --shot=<png>,<yaw|keep>,<pitch>,<dist>  # real GPU: fast pictures
adb logcat -d 'godot:*' '*:S' | tail -40      # phone log (quote it in zsh)
~/.local/trein-bpy/bin/python tools/flicker.py <dir>   # after --build=<kind> --flicker=<dir> --shot=x.png: z-fight/speckle map per view
~/.local/trein-bpy/bin/python -c "from PIL import Image ..."     # PIL for combined pictures; Mac log: ~/Library/Application Support/Godot/app_userdata/Trein/logs
```
Scenario kinds: pieces, draw, junction, signals, route, bridges, station, hillstation, grand, webmodels, trains, village, people, water, sea, grass, wild, harbour, lighthouse, whale, boat, plane, airstrip, beaver, heli, rescue, fire, farm (`--site=sawmill`) (`--time=20.6` dusk, `--season=autumn|winter`, `--weather=rain|snow|storm|mist`). Log: `~/.local/share/godot/app_userdata/Trein/logs/trein.log`.
CI (`.github/workflows/game.yml`) builds models → C# → APK → self-test → release `game-latest` on every push.

## Habits that keep sessions cheap
- Read ranges (`sed -n a,bp`, `grep -n`), not whole big files; don't re-read what is already known.
- Filter build/test/scenario output with grep; never dump full Godot or Blender logs.
- Long jobs (Blender bakes of big buildings take 5–13 min) run in the background while C# work continues.
- Check model previews as one combined image (PIL) rather than one image each; one scenario screenshot per feature.
- Every feature gets a self-test check in `Main.cs` and, if visual, a `--build=<kind>` scenario + `checks/port-<name>.png`.

## Code map (game/src)
`Main.cs` (boot, self-test, scenarios, save/load) · `rail/Track.cs` (TrackGeo, Seg/TNode/Station) · `rail/Network.cs` (TrackNet:
add/split/remove/undo/carve) · `rail/Stations.cs`, `StationsTown.cs` (frames, checks, levelling, second track) · `rail/Route.cs`, `rail/Planner.cs`
`rail/Signals.cs` (points, signals, blocks, distance maps) · `rail/Trains.cs` (running, auto driver, orders, passengers, goods, wear) · `render/TrainView.cs` · `core/Money.cs` · `core/Sfx.cs` · `ui/Ui.Trains.cs` (train card, cab, orders, vehicles, money) · `render/TrackView.cs` (track meshes, bridges) · `render/WebModels.cs` (imported web models) · `render/StationView.cs`, `SignalView.cs` · `ui/BuildTool.cs` + `ui/Ui.Build.cs` ·
`world/GameWorld.cs` · `world/Villages.cs` + `render/VillageView.cs` (village layout, growth, houses, streets, lamps) · `world/People.cs` + `render/PeopleView.cs` (walkers, station crowds) · `world/Weather.cs` + `render/WeatherView.cs` · `render/GrassView.cs` · `world/Wildlife.cs` + `render/WildView.cs` · `world/Coast.cs` + `render/CoastView.cs` (lighthouses, harbours, gulls, sea life) · `world/Fishing.cs` + `ui/Ui.Boat.cs` · `world/Plane.cs` + `render/PlaneView.cs` + `ui/Ui.Plane.cs` · `world/Air.cs` + `render/AirView.cs` (airstrips, cargo) · `world/Rescue.cs` + `render/RescueView.cs` · `world/Fires.cs` + `render/FireView.cs` · `core/Ledger.cs`, `core/Store.cs`, `ui/Ui.Stats.cs` (books, store, statistics, messages) · `world/Farms.cs` + `render/FarmView.cs` (fields, animals, farms, sawmills, goods supply) · `core/Audio.cs` (music, ambience; files in `game/audio`, sources in its SOURCES.md, made by `tools/audio/process.py`). Station frame: x along the track, y up, z away from it (building side +z); Blender (x,y,z) → Godot (x,z,−y).
