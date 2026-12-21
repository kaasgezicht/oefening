# Trein — working notes for Claude (sent with every message: keep ≤ 5 KB; reference material goes in docs/dev.md)

## What we are doing
Porting the web train game (`trein.html`, `js/`, `buildings/`; frozen, bug fixes only) to Godot 4.7.2 .NET/C#. **Target: Steam Deck**
(Linux x86_64, 1280×800); development on the user's MacBook M1. Pixel/Android on hold (CI still builds the APK). Style: cute, cartoon, soft — not low poly.
- **`trein-godot-plan.md`** is the source of truth: its "Next up" list says what to do; "continue" = its first item. With every commit
  update "Next up" and append one line to `trein-godot-log.md` (history; grep it, never read it whole).
- **`docs/dev.md`**: all commands (Linux + Mac), Mac setup, scenario kinds, lessons in full. Read the section you need.
- Cloud session: setup runs by itself (SessionStart → `tools/cloud-setup.sh`); wait for `~/trein-tc/READY`, then `. ~/trein-tc/env.sh`.
- Web code is the behaviour reference: `grep -n` the function (e.g. `addTwin` in js/build.js), read only that range. `trein-handoff.md`: grep only.

## Rules
- Branch `claude/trein-village-growth-texture-lhhj3b`; `git push -u origin claude/trein-village-growth-texture-lhhj3b`. No PR unless asked.
- Commit messages end with the two trailer lines from the session's attribution note. No model names in code, commits or files.
- Clarifying questions before long code; open-ended asks ("tune X") → a short plan with options first.
- Report briefly: done, tested, numbers that matter (triangles, ms), what is left.
- Plan mode only for features spanning several files, not for questions.

## Session habits (each file read is paid again on every step)
- One or two items per session, commit, the user clears. End with a 3-line handover in "Next up" (done / open / next).
- Read ranges (`sed -n a,bp`, `grep -n`), never whole big files or full Godot/Blender logs; filter output with grep.
- Self-test: only the touched sections (`--selftest=a,b`, ~5 s each); the full run once before committing (fixed seed 39536).
- Every feature: a self-test check (`Main.Test.cs`) and, if visual, a `--build=<kind>` scenario (`Main.Scenes.cs`) + `checks/port-<name>.png`.
- Pictures: one wide shot per feature, combined images (PIL) for before/after; the user marks problems with F2 reports (`tools/mac-play.sh`).
- Benchmarks only through `tools/bench.sh` (after every feature); check that a run measured what was intended before comparing.
- Long jobs (Blender bakes 5–13 min, Ultra renders) run in the background.

## Reuse first
- Web models: `node tools/export-models.js`, then `WebModels.Get/Place/Building` (names: `game/webmodels/index.json`); extend the exporter, don't remodel.
- Blender: `art/lib/kit.py` (box, cyl, sphere, tube, join, bake), `art/models/station.py` (walls, roof, arch, door, lamp, bench, canopy…),
  `platform.py`, `island.py`, `footbridge.py`. Variants are parameters, not copies. Shaders: `native/shaders/kit.gdshader` = web house kit.
- Code: an existing `--build=<kind>` scenario or self-test block is the template for a new one.

## Models (read `art/ART.md` first)
Shape in the mesh, surface detail in `model.gdshader` (material number in vertex alpha). Budget per m² of footprint: one-off ≤ 350,
repeated ≤ 300, line pieces ≤ 200. Always `python3 art/build.py <model> --count` (and `--zfight`) before one bake; never iterate by bakes.

## Lessons (one line each; full story in docs/dev.md)
- Hidden costs sit in shared helpers (bevel steps, curve resolution): check them before blaming a model (station 1.35 M → 67k).
- Don't start from scratch when an approved design exists in code (web shaders/models).
- False-colour render to check a shader input; revert after. Flicker = same-plane overlaps: `--zfight`, never model roof courses.
- Scripted edits: never append a `// comment` to a line with code after the insertion point.
- zsh: unquoted `$var` is ONE argument — use `${=args}` or arrays. Godot ignores TERM: always `gtimeout -k 5 <s>`.
- Measure on data (e.g. 4 m ground cells, bilinear reach ~1.5 cells) before writing a check.

## Code map (game/src)
`Main.cs` (boot, save/load), `Main.Test.cs` (self-test sections), `Main.Scenes.cs` (scenarios) · `rail/`: Track.cs (TrackGeo, Seg/TNode/Station),
Network.cs (TrackNet add/split/remove/undo/carve), Stations.cs + StationsTown.cs, Route.cs, Planner.cs, Signals.cs, Trains.cs · `render/`: TrainView,
TrackView (track, bridges), WebModels, StationView, SignalView, VillageView, PeopleView, WeatherView, GrassView, WildView, CoastView, PlaneView,
AirView, RescueView, FireView, FarmView, TerrainView · `world/`: GameWorld, Grid, Villages, People, Weather, Wildlife, Coast, Fishing, Plane, Air,
Rescue, Fires, Farms · `core/`: Money, Sfx, Audio (files in `game/audio`, SOURCES.md, `tools/audio/process.py`), Ledger, Store, Settings, Sky3D,
CameraRig · `ui/`: Ui, Ui.Trains, Ui.Build + BuildTool, Ui.Boat, Ui.Plane, Ui.Stats, Ui.Keys, Pad, DevTools; core/MacGestures (trackpad).
Station frame: x along the track, y up, z away from it (building side +z). Blender (x,y,z) → Godot (x,z,−y).
