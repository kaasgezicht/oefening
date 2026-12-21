# Trein in Godot — port plan (started 4 Dec 2026)

User, 4 Dec 2026: "Just port the entire game to Godot. Make sure it runs well, looks excellent, doesn't look so glitchy as it does now.
I want good looking models, the same quality of water. Rewrite stuff if it's necessary if it has a benefit. For now assume the
performance target of the Pixel 9a. The aesthetic can be cute and cartoonist but NOT low poly."
Answers: **everything at once** (port all features before the user tests); models **made in Blender from Python scripts**;
**C# + background threads**; **web version frozen** (bug fixes only), **new save format** (no import of web saves).

This file is the source of truth for the port. With every commit: update "Next up" and add one line to `trein-godot-log.md`. The web game (`trein.html`, `js/`,
`buildings/`) stays as it is; its code and `trein-handoff.md` are the reference for behaviour.


## Next up (in order; update with every commit, one line each)
1. **Commit the uncommitted work** (19–21 Dec: free building, town badges, lighting presets, cut fixes, test split; fishing: click a boat
   to take the helm, upgrades at the quay, sonar). Blocker: self-test `cuttings` fails (cells > 11.5 m from track lowered up to 4.9 m:
   log the worst cell — nearest track, H0, H, mask; suspects another carve path). Also `farms` alone needs fire/heli/airstrip in `needs`;
   check reports 20261219-003926 (stripes) and -004148 (buried track). Full `--selftest`, then one commit.
2. **User checks on the Mac** (`tools/mac-play.sh`, F2 to mark): click a boat → helm; fishing round trip; upgrades sheet; sonar look
   (point size, colours, pulse speed). Fix what is marked.
3. **Token-saving tools** (19 Dec handover, rest): `tools/check.sh <sections>` (build + selftest, FAIL lines only); `--shot` ~960 px +
   `tools/look.sh <png> [x,y,r]` (crop/shrink); `tools/index.sh` → `docs/index.txt` (file, class, method, line) to grep before reading.
4. **Lighting tuning**: measure each part with `bench.sh --opt`, then set `Settings.LightPreset` (High 26–34 fps, Ultra 15–18 on M1).
5. **Big worlds**: W2b prop hitches · W6 streamed water · W7 villages/fields/coast/wildlife per region · W8 128 km bench on Mac + Deck.
6. Then: Roads (D) · Mines + coal/iron/steel goods (G) · shell (map, exploration mode, fleet) · CI screenshot sheet.
   Fishing later: shoals on the sonar, depth readout, more to do with the sonar (user: "add stuff later").

## Open by area (☐ not started, ◐ partly; full history of each area: `trein-godot-log.md` → Checklist detail)
Done areas (✔/◐, see the detail): foundations, jobs/clock, world gen, sky + weather, water, trains, stations, villages, store/stats,
goods (farms, sawmill), air, coast, fishing (click a boat, upgrades, sonar), rescue, fires, settings, Mac controls, Deck pad controls, music + ambience.
- Pipeline: preview sheet in CI ☐; Blender train models ☐ (later); exporter: road vehicles, harbour cranes, mine props, valve gear ☐
- Camera: cameras for vehicles other than trains ☐
- World: streamed 8 m detail beyond the 2048 grid → big-world steps W6–W8 below ◐
- Terrain: fields painted ☐, painted roads ☐, crag shapes ☐, fine patches (track, culverts) ☐
- Vegetation: grass pressed by vehicles ☐
- Track: parallel track ☐; retaining walls at station banks ☐
- Villages: lamp light pools on the ground (LampMap) ☐, daily-life scenes (gardeners, postman, children, inn crowd) ☐, roads between villages ☐
- Roads ☐: planner, road building, bridges; buses, lorries, Unimog (rail Unimog, excavator)
- Mines ☐: complexes, steam drill, underground mine game (tunnels, carts, cave-ins, pumps, finds)
- Shell ◐: exploration mode ☐, map (3D + painted 2D) ☐, fleet ☐, facts ☐, UI layout editor ☐
- QA ◐: self-test in CI ✔; screenshot sheet of fixed views in CI ☐
- Phone (on hold): performance on the Pixel 9a never measured ☐


## Big worlds, up to 128 × 128 km (agreed 12 Dec 2026)
The user's goal: worlds up to 128 km square, no less detail than now, no loading while playing (one progress bar when a world is
made is fine), no frame drops while zooming or flying. One system for every size; goods only coal, iron and wood.
Today: one grid in memory (8 km = 1024² at 8 m, 12 km = 2048² at 6 m), everything generated at once, whole-world textures.
128 km at 4 m would be 32768² (~40 GB), so:
- **Two levels.** A *coarse map* of the whole world (≤ 2048², so 64 m cells at 128 km, 4 m at 8 km): today's generator unchanged
  (shape, coast, erosion, lakes, rivers, streams, maps) plus the sites of villages and industries. *Detail tiles* (256 m, 4 m cells)
  made on worker threads around the camera: the coarse height (bicubic) + detail noise for what the coarse grid can't hold (scaled
  by relief and mountain mask), rivers and streams carved from their polylines, the player's earthworks from a sparse edit layer.
  Where the coarse cells are already ≤ 4 m the tile is just the coarse map, so small worlds look as they do now.
- **Terrain API.** Everything reads the ground through `Terrain` (SampleH, SampleWater, maps, normals) and writes through an edit
  layer (track bed, levelled plots, runways); nothing indexes the big arrays directly any more.
- **Floating origin.** The world node is shifted so the camera stays near 0 (rebased in whole 1024 m steps, so positions stay exact);
  shaders get `origin` as a global for anything they compute from world position (noise, clouds, waves).
- **Streaming views.** Terrain as a clipmap (nested rings, each a texture of height, normal and maps filled in strips as the camera
  moves); trees, bushes, rocks per detail tile into the existing prop cells; grass already follows the camera; water per tile (sea as
  a plane at sea level); villages, fields, coast life and wildlife made per region when the camera comes near and dropped far away
  (their state saved only when changed by the player: stations, growth).
- **Budgets.** Work per frame capped (tile jobs on workers, at most ~2 ms of main-thread uploads a frame); the `--bench` run
  (zoom 15 m ↔ 6 km, a low fast flight, an orbit, a high pass; avg fps, 1 % low, frames over 20/33 ms) gates every step.
Steps: W1 benchmark + baseline ✔ · W2 terrain API and edit layer ✔ (world/Grid.cs) · W2b fix today's hitches ◐ (grass ✔, props ☐) · W3 floating origin ✔ · W4 coarse + detail height, tile cache ✔ (TerrainDetail.cs) ·
W5 terrain renderer ✔ (CDLOD instead of clipmap rings: no overlaps to flicker) · W6 streamed props, grass, water ◐ (plants ✔, grass ✔, water ☐) · W7 streamed villages, fields, coast, wildlife; counts per area ☐ ·
W8 128 km preset, bench at 128 km on the Mac and the Deck ☐. Then goods: mines (coal, iron), steelworks, freight harbour, wood workshops.


## Layout
- `game/` — the Godot 4.7.2 .NET project (C#, net9.0). Android first (Pixel 9a), Linux (Steam Deck) later from the same project.
- `art/` — Blender model scripts (`art/models/*.py`, shared helpers in `art/lib/`), run with Blender as a Python module
  (`pip install bpy==5.2.5`, Python 3.13): `python art/build.py` writes `game/models/*.glb` (+ a preview sheet in `art/out/`).
  Models are built in code: bevels, subdivision, smooth shading, UVs, **baked ambient occlusion in vertex colours** (cheap and
  soft on a phone), stylised materials (palette + a few shared tiling textures). Every model has 2–3 detail levels made by the
  same script (decimate/simpler variant), and a fixed scale (1 unit = 1 m).
- `.github/workflows/game.yml` — on every push touching `game/` or `art/`: build the models, build C#, export the APK, self-test,
  publish to release `game-latest` (`trein.apk`, `version.txt`); the in-game "Check for update" button installs it (same as the
  benchmark app: same signing key approach, package `nl.kaasgezicht.trein`).
- `native/` stays as the benchmark app.

## Architecture
- **Simulation** in plain C# classes (no Godot nodes): `World` (terrain, water, rivers, biomes), `Network` (track graph, signals,
  routing), `Trains`, `Villages` (growth, houses, people, goods), `Roads` + `Vehicles`, `Economy`, `Air` (airstrips, planes),
  `Sea` (harbours, boats, ships, wrecks), `Mines`, `Weather`, `Wildlife`, `Missions`. Fixed-step update at 10 Hz game time with
  interpolation for drawing; deterministic from the seed; saved as one versioned binary/JSON file.
- **Threads**: world generation, terrain chunk meshes, tree/vegetation placement, route finding (trains, buses, road planner),
  village growth planning and building placement all run as background jobs (`Jobs` queue on a few worker threads, results
  applied on the main thread). The frame never waits for them.
- **Rendering** (Godot Mobile renderer on Android, Forward+ on desktop): terrain as clipmap-style chunk LODs with a splat shader
  (grass/rock/sand/snow/fields/roads painted from masks, triplanar on cliffs, no faceting), custom water shader (depth colour,
  shore foam, waves on the sea, reflections of the sky, refraction tint), sky + clouds shader, one directional light with
  cascaded shadows, distance fog, light bloom; instanced MultiMesh for trees/houses/props with per-instance colour/variation;
  wind sway in the vertex shader. No dithered "glitchy" LOD popping: LOD by Godot visibility ranges with fade (hysteresis).
- **UI**: Godot Control nodes, phone-first layout (big touch targets), same menus as the web version (build, trains, fleet, map,
  store, stats, settings, saves), gamepad support.
- **Input/camera**: touch orbit/pan/pinch like the web version, follow cameras for vehicles, chase/cockpit cameras for planes.

## Performance budget (Pixel 9a, Mali-G715, 1080×2424)
- 60 fps target where possible, never below 30; render the 3D at ~0.6–0.7 of the screen (FSR 1 upscale), UI at full resolution.
- GPU ≤ 14 ms: ≤ 1.2 M triangles in view, ≤ 400 draw calls (MultiMesh per mesh per region), shadows 2 cascades / 2048,
  no screen-space effects on the phone (AO is baked into models; terrain AO from the height map).
- CPU main thread ≤ 6 ms: simulation 10 Hz, interpolation per frame, everything heavy on workers.
- Memory ≤ 1.5 GB.

## Art direction
Cute, cartoon, soft — **not low poly**: rounded bevelled edges, curved roofs and soft silhouettes, chunky proportions (slightly
large roofs/windows/doors), saturated but warm palette, baked AO, gentle rim light, smooth-shaded trees with clustered round
canopies, glossy stylised water. Buildings follow the web game's approved designs (cottage, tavern, farmhouse, shop, church,
Victorian stations, farm with grain tower, sawmill, harbour works, factories, lighthouse, mine), vehicles the user's reference
models (steam locos + coaches, DB01, Opel Blitz lorry, double-decker bus, Unimog, Staggerwing, DHC-2 Beaver, coast-guard
helicopter, CL-415, trawler, collier).

## Steps (agreed 4 Dec 2026)
Each step ends with something playable or testable on the phone. Steps 1–3 first (then it is a real train game with saves);
4–8 may be reordered by what the user wants most.
1. **Foundations and shell** — game clock (fixed 10 Hz step, time speed, pause), save/load (new format, autosave), main menu,
   new game with presets and every world setting (+ 2D preview), settings + quality presets, bug report button, stronger
   self-test (scripted scenarios), performance overlay (frame time, draw calls, triangles; copy button) for the Pixel 9a.
2. **Railway complete** — build tool (pieces, draw, route, ghost + confirm, undo), junctions, parallel track, bridge styles,
   fine ground patch along the track, viaduct pier fix; stations (small/grand, platforms, footbridge, extension); signals, routing.
3. **Trains** — Blender locos, coaches and wagons; running on the track with physics; follow + cab cameras; orders/timetables;
   passengers and goods loading; track wear + repair, sparks.
4. **Villages and economy** — the house kit as Blender models; village growth; people walking; farms, sawmill, factories and
   goods chains; money, loans, store, statistics, notifications.
5. **Roads and road vehicles** — country road planner, road building with bridges/tunnels; buses, lorries, Unimog + rail
   Unimog; fleet and route planner.
6. **Living world** — weather (rain/snow/fog/storm), cloud shadows, overcast deck, seasons on land and trees, more species,
   tall grass and flowers, wildlife and sea life, lake ice, algae, god rays, sounds and music.
7. **Sea and air** — harbours, fishing boats + AI, shipping/colliers, wrecks, lighthouses, coastal villages; airstrips and
   airport, Staggerwing, Beaver + jetties, helicopter + missions, CL-415 + fires.
8. **Mines, rest of the shell, polish** — mine complexes and the underground mine game; 3D + painted map, exploration mode,
   facts, controller, UI layout editor, text size; large worlds 16–32 km with streamed detail; full test + performance pass on
   the Pixel 9a.


## Log, checklist detail, phone UI check, old port order
In `trein-godot-log.md` (append one line per commit; grep it, never read it whole).
