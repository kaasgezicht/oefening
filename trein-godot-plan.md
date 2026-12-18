# Trein in Godot — port plan (started 4 Dec 2026)

User, 4 Dec 2026: "Just port the entire game to Godot. Make sure it runs well, looks excellent, doesn't look so glitchy as it does now.
I want good looking models, the same quality of water. Rewrite stuff if it's necessary if it has a benefit. For now assume the
performance target of the Pixel 9a. The aesthetic can be cute and cartoonist but NOT low poly."
Answers: **everything at once** (port all features before the user tests); models **made in Blender from Python scripts**;
**C# + background threads**; **web version frozen** (bug fixes only), **new save format** (no import of web saves).

This file is the source of truth for the port. Update the checklist with every commit. The web game (`trein.html`, `js/`,
`buildings/`) stays as it is; its code and `trein-handoff.md` are the reference for behaviour.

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

## Checklist (✔ done, ◐ partly, ☐ not started)
### Foundations
- ◐ Project skeleton ✔, CI (models → C# → APK → self-test → picture → release `game-latest`) ✔, update button ✔, settings ✔,
  logging ✔; save/load (JSON per slot, autosave every 3 min and when the app goes to the background) ✔, bug report (copy +
  Downloads + screenshot) ✔, main menu over a small island ✔, new game (presets, seed, size, island size, every world setting
  in folding sections, land picture) ✔, settings with low/medium/high/ultra presets ✔ (ultra: best lighting on the Forward+ renderer after a restart), performance line with copy button ✔
- ◐ Blender pipeline: helpers (bevelled boxes, sheets, tubes, scalloped tile rows, AO bake to vertex colour with edge subdivision,
  LODs, GLB export, Cycles preview) ✔; cottage ✔ (88k, over budget), broad-leaved tree, spruce, pine, birch, bush, boulder ✔ (`checks/port-cottage.png`); preview sheet in CI ☐
- ✔ Jobs (worker threads, results back on the main thread; results of a replaced scene dropped); game clock: fixed 0.1 s
  steps, speed pause/1/2/4/8×, day clock speed, days, season ✔
- ◐ Camera: orbit/pan/pinch/twist ✔; follow camera ✔ (trains), cab camera ✔ (trains), other vehicle cameras ☐; UI: top bar (menu, clock, speed) + sheets ✔; performance on the
  Pixel 9a never measured with the port ☐; phone UI check done (5 Dec), fixes ✔ (scale, back, safe area, wrapping; build bar one tools row + one options row + 2-line hint + fold handle; 48 dp buttons; text 16/14; clock pill) — measuring on the Pixel: the user's screenshot of the perf line ☐
### World
- ◐ World generation (gen.js: islands/mountains/erosion/rivers/lakes/streams/maps/vegetation, seeds) on a worker thread ✔;
  grid capped at 2048 cells (no streamed 8 m detail for 16–32 km) ☐, world cache ✔
- ◐ Terrain rendering: chunks + LOD, full-resolution normal map, splat shader (grass/rock bands/sand/snow/river beds/earthworks) ✔;
  fields ☐, painted roads ☐, crag shapes ☐, fine patches (track, culverts) ☐
- ◐ Water: lakes, rivers, streams, sea with swell ✔ — the web shader ported (wave-sum ripples on a flow map, turquoise → deep body
  lit with shadows, sky reflection by Fresnel, Beckmann glint, shore lace foam by distance to the waterline, rapids, falls,
  whitecaps, see-through shallows); FFT wind waves (the web's Tessendorf/JONSWAP, 3 cascades 96/24/6 m at 64², stepped in C# on a worker at 30 Hz into texture arrays; slopes, choppy displacement of the sea near the camera, whitecaps from the foam memory, light through crests) ✔ (`checks/port-water-vs-web.png`); water colour against the web's (sky haze) ☐, ice in winter (lakes freeze by the weather's ice: pale, mirror-like, cracked, no waves) ✔ (`checks/port-ice.png`), bioluminescent algae ☐, screen-space reflections ☐
- ◐ Sky ✔ (the web FS_SKY: gradient, haze, sun glow + disc, moon with phase and seas, stars), sun/moon path and atmosphere colours
  by season ✔ (`checks/port-sky-times.png`); cumulus clouds (Blender model, stretched copies drifting with the wind, coverage
  grows/shrinks them smoothly) ✔ (`checks/port-clouds.png`); weather (E1, 12 Dec: weather.js states wandering by season, rain/snow particles, mist/rain fog, overcast + storm sky, cloud cover, wind on the waves, lightning bolts + flash, thunder late by distance, wet ground/snow cover/ice values, rainbow timing, saved; Settings → Weather) ✔ (`checks/port-weather.png`); cloud shadows (the clouds drawn into a 512² map along the sun twice a second; ground, trees, houses darken under it) ✔, overcast deck ☐, rainbow (sky shader, 40–42° round the antisolar point) ✔; seasons (E2, 12 Dec): grass colour by season, autumn leaf litter, spring flowers, wet ground, snow cover in patches (terrain), broad-leaved trees golden/red in autumn and bare in winter, snow on roofs, ledges and branches (model, web kit, web obj shaders; globals `season`/`weather` in project.godot) ✔ (`checks/port-seasons.png`); winter light (snow looks lilac under the blue sky) ☐
- ◐ Vegetation: five kinds of tree/bush + boulders placed from the generator, per-tree leaf colour shift, wind sway ✔; seasons ✔,
  tall grass (E3, 12 Dec: grass.js tiles, density by verges/woodland edges/meadows, near/far tufts, season and snow height, wind bend; Settings → Tall grass) ✔ (`checks/port-grass.png`), pressed by vehicles ☐, spring flowers (terrain) ✔
- ◐ Wildlife (E3, 12 Dec): deer (stags), wild boar, foxes, rabbits in the woods and at their edges, crow flocks over the woods landing on meadows; graze, wander, flee from trains (wild.js; models exported as wild_*) ✔ (`checks/port-wildlife.png`); seagulls, whales, dolphins, fish ✔ (coast), farm animals on pastures (with farms) ☐
### Railway
- ◐ Track building: track model (arcs, biarcs, profiles, bridge/tunnel spans) ✔, earthworks (cuttings, embankments, tunnel
  holes) ✔, track meshes (ballast, earth shoulders, rails, sleepers, simple viaduct, tunnel lining, stone portals) ✔, plants
  cleared off the bed ✔; build tool: Pieces (5 curves, slope, length, new line, S-curve join to a nearby ring), Draw (finger
  stroke → constant-radius pieces, joins the ring it ends on), junctions (split a piece, branch off), Remove, Undo, see-through
  ghost (green/amber/red, bridges/tunnels shaded), gold end rings ✔ (`checks/port-build.png`); Route (A* planner on a
  worker thread: tap start and end, Scenic/Direct/Tunnels/Surface, the ghost follows the planned heights, Stop/Clear) ✔; bridge
  styles (stone/brick arch, steel truss, plate girder, concrete, timber trestle; piers skip track below) ✔
  (`checks/port-bridges.png`), switch/turnout meshes ✔ (`checks/port-signals.png`), parallel track ☐
- ◐ Stations: small Victorian station (Blender model after the web design), platform pieces that follow the track with end
  ramps, Station tool (tap the track, drag the see-through station along the line, ⇅ other side, platform 44–172 m, checks for
  water, slopes, other stations and track), track levelled under the platform, ground levelled under it, saved, undo ✔
  (`checks/port-station.png`); grand station (clock tower, island platform with shelter, footbridge), second track with its own
  platform (+ Second track) ✔ (`checks/port-grand.png`); signals, points, routing ✔ (`checks/port-signals.png`; red/green
  from occupancy comes with trains)
- ◐ Trains (6 Dec, B2): the web's class 01 steam loco + tender + coaches (imported models, wheels and rods turn, lamps at dusk),
  running on the track with the web physics (pull, grades, curves, air, brakes), automatic driver (line speed, stops at every
  station for 30 s, waits at red signals, turns back at the buffers), blocks and signal lamps from occupancy, steam plume,
  Trains sheet (new train here, coaches, follow camera, driver on/off, speed, take off), saved ✔ (`checks/port-trains.png`);
  (6 Dec, B3–B5) tap a train → card; cab view + manual throttle/brake/reverse/whistle ✔; orders, routing at the points, timetable ✔;
  passengers + fares, produce/mail wagons loading and paid ✔; add/take off vehicles, sell ✔; money (cash, loans, interest, costs) ✔;
  procedural sounds (chuff, whistle, rail joints) ✔; track wear + repair + sparks (setting, off by default) ✔; Blender train models ☐ (later)
### Villages and economy
- ◐ Villages (9 Dec, C1): sites, plans (cluster/street/green/hill), streets, church + inn on the square, houses (web kit:
  cottage, shop, farmhouse, church, inn) on levelled plots, names, passengers from the village to its station, growth from
  people carried (building sites → houses, hamlet → village → town), tap a name for the village, saved ✔ (`checks/port-village.png`);
  (12 Dec, C2) people: strollers on the street graph (home at night), passengers walking to the station, in through the building,
  waiting on the platform (up to 30, as many as wait), stepping onto the train, those who get off walking home; the web's toy
  figures with arm/leg swing (kind 22 in web_obj), far figure beyond 80 m; street lamps (every 20 m, round the square) lit at night;
  the web shaders now get sun direction, season and night lights (uL/uSeason/uMisc were never set) ✔ (`checks/port-people.png`);
  gardens and fences come with the kit plots ✔; lamp light pools on the ground (LampMap) ☐, daily-life scenes (gardeners, sweepers,
  postman, children, inn crowd) ☐, roads between villages ☐
- ◐ Store + statistics + messages (12 Dec, the user chose them before the industries): books per train, aircraft, boat and the company (this year / last year / in all, a sample a minute, saved), Statistics sheet with tables and touchable line graphs, Store (Beaver, helicopter, CL-415 with turning 3D previews; flying them needs owning them), Messages (the toasts' log) ✔ (`checks/port-store-stats.png`); store items for road vehicles, the 01 loco, the drill ☐
- ◐ Goods: fields round every village (six crops with the web's season colours, fenced pastures with cows, sheep and horses), Farming and Sawmill village upgrades (farmstead + grain tower, water mill + log piles on levelled plots), goods by the web's rules (produce near a farm, grain by its tower, timber by the mill, mail by villages; rates per cargo; produce and grain only taken by villages, timber by villages without a mill) ✔ (`checks/port-farm.png`); the mill's own brook, grain arm and log crane at the station, tractors ☐; mines, factories, harbour freight, upgrades ☐
- ☐ Roads: country road planner, road building, bridges; buses, lorries, Unimog (rail Unimog, excavator)
### Air and sea
- ◐ Air (F4a, 12 Dec): the Staggerwing (plane.js flight model: lift/stall, drag, moments, assists, coordinated rudder, three-wheel ground contact, crash rules, under-a-bridge bonus; the web's model with its parts at the exported hinges, webmodels/parts.json); Menu → Fly the Staggerwing (on the flattest field near the view, or in the air); gamepad/keys/sliders; chase/cockpit/free camera ✔ (`checks/port-plane.png`); airstrips (village sheet → Build an airstrip, €60.000: best spot within 1 km, ground graded to the runway line, runway with numbers, threshold bars, windsock; the plane starts on the nearest one) + cargo flights (stop on a strip: 8 crates load; stop on another: paid €200/km, +25 % for a smooth touchdown) ✔ (`checks/port-airstrip.png`), placing by hand ☐, compass ☐, jetties ☐, DHC-2 Beaver ✔ (F4c: beaver.js float contact — buoyancy, planing, hump drag, water rudders, keels on land, amphibious wheels; Menu → Fly the Beaver, starts on open water; `checks/port-beaver.png`), jetties ☐, helicopter ✔ (F4d: heli.js flight — collective holding height with the assists, tilt by the stick, pedals, banked turns; feathering/flapping blades, fenestron, castering nose wheel, sliding door; on a helipad by the nearest airstrip or a field; `checks/port-heli.png`), rescue missions + winch ✔ (F4e: rescue.js — hiker on a slope, capsized boat with two in the water, supply crate to a ring; winch with a pendulum hook, catches by itself; paid on the helipad / in the ring; cancel with the web's endings; Missions board on the card; Z/X or the D-pad; `checks/port-rescue.png`), CL-415 + forest fires ✔ (F4f: canadair.js + fire.js — the water bomber on its hull and wingtip floats, scooping at 100–180 km/h, dropping a curtain; fires on a 16 m grid driven by strength and forest lost, spreading downwind, knocked back by water, burnt forest loses its trees; paid by the forest saved; Menu → Fly the CL-415 against a forest fire; `checks/port-fire.png`); lift-off speed feels high (216 km/h in the check, web says ~110): to try ☐
- ◐ Coast (F1, 12 Dec: coast.js + sea.js): lighthouses on the headlands with turning beams at night, fishing harbours (quay, moored boats riding the swell) at coastal villages, seagulls, whales (surface, blow, dive, breach), dolphin pods, fish schools with leaping fish ✔ (`checks/port-coast.png`); fishing boats at work (F2, 12 Dec: fishing.js — grounds with gulls, moor → out → fish → haul → back along A* sea routes, buoyancy at ten hull points) and your own boat (village sheet → Take a fishing boat out; throttle/helm sliders, keys, gamepad stick; nets fill over a shoal, 600 kg hold, sell at any quay; chase/bridge/free camera) ✔ (`checks/port-boat.png`); hanging gear pendulums, deck lights on the water, fishermen on the quay ☐, freight harbour + colliers (F3, after goods) ☐, wrecks ✔ (wrecks.js: one per 2 km² square of sea, sailing ship/steamer/trawler half buried, fishing grounds over them at a better price), bioluminescent algae ☐
### Mines
- ☐ Mine complexes, steam drill, underground mine game (tunnels, carts, cave-ins, water/pumps, finds)
### Game shell
- ☐ Main menu, new game (all world settings), saves, exploration mode, map (3D and painted 2D), store, stats/graphs, fleet,
  facts, music (classical: Chopin, CC0 Musopen ✔) + sounds (CC0/PD recordings: ambience mixed by place and weather, thunder, gulls, steam whistle ✔; `game/audio/SOURCES.md`), settings/quality presets, pad controls, UI layout editor, text size
- ◐ Mac controls: edge panning, trackpad twist turns (native hook), keyboard (Esc steps back, WASD/QE/RF camera, 1–5/Enter/⌘Z building, B/T/Tab/Space), click a train = follow; plane keys ease in/out (sliders gone), yaw damped. Still: retaining walls at station banks
- ☐ QA: self-test in CI (generate world, run simulation, save/load, invariants), screenshot sheet of fixed views in CI

## Phone UI check (5 Dec 2026)
Pixel 9a simulated at half size (1212×540 and 540×1212, `--uiscale=1.32` = 2.64 density at half size). Sheets (menu, settings,
new game, load) work in both orientations: they fit, scroll, and the big rows are 48 dp. Problems, by how much they hurt:
1. ✔ (5 Dec) **Back gesture does nothing** (`Main.cs` only logs it). Android users expect it to close a sheet, then leave build mode,
   then open the menu.
2. ✔ (5 Dec) **Portrait top bar overflows**: now one speed button that steps through the speeds below 640 dp; toast fits the screen.
   Also fixed then (seen on the phone): long button labels did not wrap, so sheets were wider than a portrait screen; sheets now
   follow the screen when it turns, and an over-wide sheet is logged.
3. **Build bar covers ~45 % of a landscape screen** (4 rows: hint, tools, curves, options). Build is done in landscape, so the
   track you are placing is often under the bar.
4. ✔ (5 Dec) **No safe area**: the bar sits 8 dp from the edge, under the camera hole and rounded corners in landscape.
5. ◐ (5 Dec: small buttons 44 dp) **Small targets**: Close, the speed buttons and the arrows are 40–44 dp (below 48); slider grab areas are 34 dp.
6. **Small text**: body 15, small 13 at 100 % (Android body text is 16). Text size slider exists (70–180 %) and helps.
7. "Day 1 · 15:30" is an outlined label straight on the 3D view: readable on sky, poor on bright snow/sand.
Fixes (one session, before trains, because every later tool adds buttons): back gesture; safe-area margins; top bar = Menu,
Build, clock, one speed button that cycles (long press = pause); build bar as one row of tools + one row of options for the
chosen tool, the hint as a one-line strip at the top, and a collapse handle; 48 dp minimum for every button; body 16 / small
14; toast width = min(560 dp, screen − 32 dp); a pill behind the clock. Check with the same screenshots (`checks/port-ui-*.png`)
and a self-test that no control of the HUD lies outside the safe area in either orientation.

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

## Remaining port plan (5 Dec 2026)
**Models are imported from the web version** (agreed 5 Dec): `tools/export-models.js` runs the web game headless and saves every model
its code builds (obj list, rolling stock/planes, the building kit at its 4 levels of detail) to `game/webmodels/*.wm` (not committed;
CI makes them); `render/WebModels.cs` loads them with the web shaders (`web_kit`, `web_obj`, `web_veh`). New Blender models only for
what is looked at most (trains, houses), later. Still to add to the exporter as their systems are ported: road vehicles (roadveh.js),
wildlife (wild.js), sea life (sea.js), harbour cranes (harbor.js), fishing boats, rescue gear, mine props; the valve gear (moving
part types 4–9) of the steam locos.
Order and size in sessions (one session ≈ one context window). Each step ends playable on the phone and adds self-test checks
plus one `--build=<kind>` scenario picture. Web references in brackets (lines).
- **A. Phone UI fixes** (above) — 1 session.
- **B. Trains** (train.js 846, parts of meshes.js/objshaders.js, core.js running loop) — 4–5 sessions:
  1. Blender: one steam tank loco, one small diesel, two coaches, three wagons (open, covered, tank); kit helpers only;
     ≤ 300 tri/m² footprint, LODs.
  2. Running: train state on (seg, t, dir), consist spacing, speed/brake physics with grade and curves, Next() at points,
     derailment never (stop at ends); blocks red/green from occupancy (`SetAspects`), trains wait at red.
  3. Orders: a train's list of stations (DistTo already done), dwell, reverse at termini; depot/buy a train from the
     Build bar; sell. Follow and cab cameras.
  4. Passengers: per-station waiting counts from nearby houses (simple until villages come), boarding, fares → money.
  5. Track wear + repair, sparks, steam/smoke particles, sounds of the train.
- **C. Villages and economy** (life.js 1384, buildings/kit 372 + farm 242 + others, gen.js village seeds) — 5–6 sessions:
  house kit as Blender models (variants by parameter), village placement and growth on a worker thread, gardens/fences,
  church; people walking to stations; farms, sawmill, factory and the goods chains on wagons; money, loans, store, stats
  sheet with graphs, notifications.
- **D. Roads** (roadveh.js 532, road parts of build.js) — 3 sessions: road planner (reuse the A* planner), painted road on the
  splat + earthworks, bridges by reusing bridge styles; buses and lorries on orders; Unimog/rail Unimog later.
- **E. Living world** (render.js 994 weather/seasons, wildlife in life.js) — 3 sessions: weather states + rain/snow particles,
  overcast deck and cloud shadows; seasons on land and trees; tall grass/flowers; wildlife (deer, birds, gulls, fish); music
  and ambient sound.
- **F. Sea and air** (buildings/harbourworks 343, plane.js 393) — 4 sessions: harbours and boats, shipping; airstrip and one
  plane first, then the helicopter missions and the water bomber.
- **G. Mines** — 2–3 sessions: mine complexes on the surface (goods), then the underground mine game.
- **H. Shell and QA** — 2–3 sessions: map (painted 2D, then 3D), exploration mode, facts, pad controls, UI layout editor;
  streamed detail for 16–32 km worlds; CI screenshot sheet; a full performance pass on a real Pixel 9a (frame time,
  triangles, draw calls with the performance line).
Total ≈ 25 sessions. Open questions for the user: which trains first (steam or diesel); whether villages (C) should come
before roads (D) as listed; the flicker the user sees (where?).

## Log
- 4 Dec 2026: plan written; Blender 5.2.5 as a Python module confirmed working in the container.
- 4 Dec 2026: art pipeline proof — cottage built in code (taller walls, scalloped clay tiles in 13 courses per side, porch, leaning
  chimney), AO baked into vertex colours (long edges split to 0.4 m first so big walls don't smear grey). 238k / 83k / 24k triangles
  for the three detail levels: the nearest level is too heavy for a whole village; trim it when the game draws real villages.
- 4 Dec 2026: palette is now written as on screen (sRGB) and converted to linear for Blender/glTF; tree canopy = clusters fused by voxel
  remesh, a fine crinkle, a smooth vertex-colour gradient (dark below, light on top) × baked AO. 67k / 20k / 4.7k triangles.
- 4 Dec 2026: game/ skeleton: models load from the GLBs (own detail levels; Godot's import LODs and compression off), `Props` draws
  copies as MultiMeshes per 64 m cell with the detail level chosen per copy by distance (8 % margin), orbit camera, sun/sky/fog,
  update button. MultiMeshes always carry instance colours: without them the GL renderer read the custom data as vertex colour.
- 4 Dec 2026: spruce (tiers of drooping, scalloped skirts), Scots pine, birch (white bark with marks), bush and boulder in the same soft
  style; all placed from the generator's lists (44k plants and rocks on a 4 km world). Ground normals now come from one full-resolution
  normal map (same shading at every mesh detail level, no stripes on far slopes); the rock layers fade where they would shimmer.
  Screenshots (local and CI) now use the real Mobile renderer on software Vulkan (lavapipe): the GL renderer drew shaded sides black.
- 4 Dec 2026: water = the web version's FS_WATER in Godot (no screen texture read: cheaper on the phone); the glint is done in
  light() so it is shadowed; a half-float ground-height texture gives the depth everywhere; `checks/port-world-1.png`.
- 4 Dec 2026: sky + day/night = the web's sunState()/R.atmos() table and FS_SKY as a Godot sky shader; the sky's light is only
  re-gathered when the clock moves a game minute. Ripples fade per wave by the pixel's footprint (no moiré on the far sea).
- 4 Dec 2026: railway part 1 — track.js ported as TrackGeo/TrackNet (same arcs, profiles and bridge/tunnel classification);
  laying track carves the ground from the untouched heights (cuttings, embankments, tunnel holes), repaints gravel and earth on
  the terrain and clears trees and rocks. Each segment's near and far meshes are built on worker threads. `--track` lays a demo
  line for the screenshot check (`checks/port-track.png`).
- 4 Dec 2026: track close-ups fixed: the bed looked sky-blue because METALLIC written from a variable turned the whole surface
  into a mirror on software Vulkan (track shader no longer writes METALLIC). The bed, sleepers and rails cast no shadows (they
  shaded themselves, and it is cheaper); viaducts and portals are a separate mesh that does. Stone tunnel portals with voussoir
  ring and coping; earth shoulders under the ballast; the flat strip under the track is a full ground cell wider and 0.35 m
  lower so the coarse ground never pokes through. `--shot=...,t<f>` looks at the laid track. Known: viaduct pier feet on steep
  ground show a stray wedge; coarse ground (8 m cells) still needs a fine patch along the track on bigger worlds.
- 4 Dec 2026: step 1 (foundations and shell), first part: GameClock, saves (`Saves`, `SaveData`: the world is generated again
  from its settings, the track and clock are restored), the main menu over a small island, New game with the land picture
  (`WorldGen.Preview`, ~30 ms for 128²), Load (two taps to delete), Settings (quality presets; drawing values by hand make it
  "custom"), the in-game menu, Report a problem, the performance line. New games and loads replace the whole scene
  (`Main.Next`, `Jobs.Epoch`), so nothing of the old world lingers. Self-test now checks the clock, a save/load round trip of a
  laid line, the land picture, the presets and every sheet; `--save=`/`--load=` picture a game before and after loading (same
  picture). `checks/port-menus.png`. Known: tiny far clouds show as dotted strings at the horizon.
- 4 Dec 2026: world cache (`WorldCache`): the generated world is kept compressed in user://cache (newest 3), keyed by the
  world settings and the build's module id (so a changed generator never reads an old file); 4 km world: generate 1.25 s,
  read 19 ms. The menu's island is not cached. Not kept: erosion flow/deposit, normals, gorges, bays (unused after generation;
  add them to the file if a later system needs them).
- 4 Dec 2026: debug log (`Log`): every line is written straight to user://logs/trein.log (flushed, so it survives a crash),
  Godot's own messages and errors come in through a `Logger`, and the previous run's log is kept as trein-prev.log. A
  "running" marker (cleared when the app closes or goes to the background) shows at the next start that the last run crashed:
  a "Trein stopped" sheet then comes up before anything 3D is drawn, with buttons to copy or save that log and to continue on
  low quality. Breadcrumbs for each world part, and a heartbeat after a world appears (each of the first 6 frames, then each
  second for 20 s: frame time, draws, triangles, memory, props, nodes). A "Debug log" sheet sits in both menus. A phone crash
  just after the world appeared: the likely cause, the water texture as 32-bit floats with filtering (Mali cannot filter those),
  is now half floats.
- 5 Dec 2026: phone crash on an 8 km world (log from the Pixel 9a: the menu ran, the game died on its second frame with
  26 000 nodes). Each 64 m cell had its own MultiMesh per model and level: 16 000 cells × models. Now the coarsest level of all
  cells in a 512 m block is one MultiMesh per model (8 km: 26 000 → 1 150 nodes, 1 250 → 330 draws); rocks and bushes end at
  350× their radius (they are below a pixel further away); the detail levels switch at about 120 / 50 / 20 pixels tall instead
  of 3× further (props 12 M → 4.5 M triangles in the start view, the picture nearly the same). The log now lists the triangles
  per model and level after a world appears. `--size=8192` runs the checks/pictures on a full-size world.
- 5 Dec 2026: step 2 part 1, the build tool (`BuildTool`, `Planner`, `Ghost`, build bar in `Ui.Build.cs`): Pieces, Draw,
  Junction, Remove, Undo as in the web version; taps go to the tool, one finger still turns the camera (Draw: one finger draws,
  two move the camera); the camera glides along with the piece being built. Self-test: pieces (straight, 22.5° curve at a
  given grade), a drawn S-curve that joins another line's end, a junction split and branch, undo back to the start. Fixed on
  the way: a ground chunk rebuilt twice quickly could keep the older mesh (the track then stood on a wall beside its bed);
  chunk rebuilds now carry a version and stale results are dropped. Note: the web defaults allow 100 % grades and 20 m curves
  (toy settings); kept as they were.
- 5 Dec 2026: step 2 part 2, Route mode (`Route.cs`, port of route.js): A* over 16 m steps with the web version's costs for
  earth, bridges and tunnels and the same ladder of easier tries when nothing is found; runs on a worker thread with a
  progress line and Stop; the plan's heights follow the search's chosen heights. Self-test: a route ~1 km off the line's end
  is found and ends on the target; `--build=route` picture added.
- 5 Dec 2026: step 2 part 3, bridge styles: the web version's six (stone arch, brick arch, steel through truss, plate girder,
  concrete box girder, timber trestle) with their own shader materials (riveted steel, brick courses, shuttered concrete, timber
  grain); a "Bridge:" button in the build bar chooses the style for new track (and restyles the plan on screen). Piers and
  trestle bents are left out where another track runs below. `--build=bridges` builds one of each side by side.
- 5 Dec 2026: step 2 part 4, stations (part A): `Stations.cs` (the station frame, walking along the track across joints, fitting
  the platform onto the track, levelling the track under it with ramps, the ground under the platform and building, checks),
  `StationView` (building + 4.1 m platform pieces + end ramps, detail levels by distance, the see-through ghost), the Station
  tool. Models: `art/models/station.py` (the small station) and `platform.py`. The first build of the station was 1.35 M
  triangles (slate courses of single tiles, bevels everywhere); slates are now long slabs per course, small parts have one-step
  bevels and thin rods none, and big models bake their shading every metre (`BAKE_EDGE`). Self-test: station built, platform
  level, kept through a split of its piece, platform across a joint, undo.
- 5 Dec 2026: stations (part B), built from the existing parts to keep the work small: the grand station is the small station's
  script with a clock tower and a hall added (`station.build(grand=True)`, model `stationT`); the island platform pieces
  (`island.py`, plat4/plat5) are the platform piece with a second edge; the shelter reuses the wall, roof, window and bench parts;
  the footbridge (`footbridge.py`) is one function for both spans (footbr to the island, footbrB on to the second track's
  platform); the island ends reuse the platform ramps turned round. `StationsTown.cs` ports addTwin: the second track is the exact
  offset of the line 7.2 m out (same heading, curvature k/(1−k·o)) over the platform plus 24 m each way, its ends left free for
  switches, with a twin station (no building) on its outer side. Station tool: Grand toggle (platform at least 60 m), + Second
  track for the nearest grand station. Self-test: the second platform lies 7.20 m across, opposite, facing out.
- 5 Dec 2026: detail moved from triangles into the shader. Models carry a material number in the vertex colour's alpha
  (`kit.MATS`); `model.gdshader` draws brick, slate, stone, wood, clay tile, paving, iron, glass and plaster from the model-space
  position with bumps (after the web house-kit shaders; patterns melt into their average with distance). The geometry costs were
  in the shared helpers: box bevels in 3 steps, rounded ends on thin rods, tubes with 16 sides × 12 rings per point, tile rows of
  6 strips, a valance of hundreds of pieces, and the shading bake splitting every edge to 0.4 m. Now (nearest level): station
  134k → 78k, grand 169k → 103k, platform piece ~4k → 0.4–3k, shelter 25k → 13k, footbridge 14k → 4k, cottage 238k → 88k
  (≈ 2 250 triangles per m², the station ≈ 320: target ≈ 12k in the villages step). Big bakes take 1–2.5 min instead of 6–13. `art/build.py --count` prints triangles
  per colour without baking. `CLAUDE.md` holds the working rules and these lessons.
- 5 Dec 2026: model budgets are now a density per m² of footprint (`art/ART.md`: one-off buildings ≤ 350, repeated ≤ 300,
  line pieces ≤ 200; hard limit 1.2 M in view), with the reasons for drawing surface detail in the shader.
- 5 Dec 2026: the surface patterns are now pre-computed (`art/textures.py` → `game/textures/surfaces.png`, a texture array, one
  seamless layer per material): the model shader does one lookup instead of noise maths per pixel; same look, cheapest option.
- 5 Dec 2026: signals and points (`rail/Signals.cs`, after js/network.js): junction trunk/branches, points per junction node
  (saved, undo), trailing through sets them, signals cut the track into blocks, distance-to-station map for routing. Build bar
  Signals tool: tap the track = signal, a signal = take it away, a junction = throw the points. `signal` model 520 triangles;
  lit lens red/green; a yellow arrow shows where the points lead. Self-test checks points, blocks, routing distance, undo.
- 5 Dec 2026: turnouts: at each junction the inner rails' first 6 m are switch blades (SignalView), the one not set pulled 12 cm
  open; the through track carries long timbers under the diverging one until they are 2.8 m apart, and no other piece lays
  sleepers there; a lever box beside the trunk leans towards the set track. Signal lamps 15 cm with a glow that keeps its size
  on screen (35–1600 m), so red/green reads from afar. Self-test: one through and one diverging track, two blades drawn.
- 5 Dec 2026: phone UI check at Pixel 9a size in both orientations (`checks/port-ui-landscape.png`, `port-ui-portrait.png`):
  sheets fine; back gesture unused, portrait top bar overflows, build bar too tall in landscape, no safe area, some targets
  < 48 dp. Plan for the rest of the port written (steps A–H, ≈ 25 sessions).
- 5 Dec 2026: web models imported: `tools/export-models.js` (headless web game → 460 models, 3.4 M triangles, 70 MB gzip, generated
  in CI, not committed), `render/WebModels.cs` (loader, packed vertices, winding swapped, glass on its own surface, kit levels of
  detail by distance with dithered fade), shaders `web_kit`/`web_obj` (copied from the benchmark app) and `web_veh` (new: wheels and
  coupling rods turn with INSTANCE_CUSTOM.x). Scenario `--build=webmodels` (`checks/port-webmodels.png`); self-test loads cottage
  85k/62k/13k/2k, loco01 25k, a tree.
- 5 Dec 2026: ultra quality with best lighting (asked by the user: Forward+, all of soft shadows, bounced light, sun rays/mist,
  reflections). Godot picks the renderer at start, so the setting writes `user://override.cfg` (project.godot
  `application/config/project_settings_override`) and offers "Restart now". With Forward+: SDFGI + SSIL (bounced light), SSAO,
  volumetric fog lit by the sun with forward scattering (shafts), SSR on glossy surfaces and screen-space reflections in the water
  (`water_ssr.gdshader`, the water body moved to `water.gdshaderinc`), PCSS soft shadows with 4 cascades to 700 m on an 8k atlas,
  FSR 2 (temporal AA), 256 px sky light, stronger glow. Other qualities switch all of it off. `--quality=<preset>` for one run.
  Haze thinned to 0.0007 after the first try washed the colours out (`checks/port-ultra.png`: high above, ultra below).
- 5 Dec 2026: phone report: the main menu was cut off left and right in portrait (an unwrapped "Continue — Autosave …" label set
  the sheet's width). Button and switch labels wrap now (not the top bar's), quality buttons flow onto two lines, sheets resize
  when the screen turns, the top bar has one stepping speed button on narrow screens, the toast fits (`checks/port-ui-portrait.png`).
- 5 Dec 2026: phone report 2: the whole interface was drawn about twice too big on the Pixel 9a (the top bar ran off the screen,
  "20 m" wrapped letter by letter, the perf line covered the view). The scale came from the dpi Android reports; it is now checked
  against the screen (dpi far off → short side / 410) and capped so the short side is always ≥ 340 units wide; the log says dpi,
  density, text size and screen. Value labels ("20 m", "Platform 88 m") never wrap and stay with their − / + buttons; fps and the
  perf line are one clipped line. Back gesture: closes the sheet, else leaves building, else opens the menu (quit_on_go_back off).
  Safe-area margins for the top bar; small buttons 44 dp. Checked at a forced 3× scale in both orientations
  (`checks/port-ui-*.png`); self-test: back closes the menu, scale fits the screen.
  Performance: the perf line counted shadow passes in its triangles; it now shows the picture and the shadows apart. Far blocks
  were most of the picture (3.2 M at the start view of the test world): rocks and bushes now end at 200× their radius (2.35 M).
  Far levels of trees, bushes and rocks re-made lighter (trees 80–124 triangles instead of 180–267, bush 82 instead of 206, rock 44
  instead of 136; same look at that distance): the start view is now 1.44 M (from 3.2 M). Still to measure on the phone itself.
- 6 Dec 2026: trains, step B2 (the user chose trains first, the web's models for now, steam first). `rail/Trains.cs` ports
  js/train.js (advance, place on two pivots, step) and the running half of js/network.js (occupancy per block, scan ahead,
  sigAhead, autoDrive) on the clock's 0.1 s ticks; `render/TrainView.cs` draws loco01/tender01/coaches between ticks, sets the
  wheel distance, lamps and window people, and a GPU-particle steam plume; signals relight from the trains every 0.5 s.
  Top bar: Trains (portrait shows the time only). Self-test: a train runs to 43 km/h, stops 30 s at a station, turns back at the
  end; a second train waits at a red signal and goes when the block clears; vehicles stand on the rails; save/load.
- 6 Dec 2026: interface section 1 and trains B3–B5 in one go. UI: build bar folds (▾) to the tools row, options for a tool in
  one row, hint at most 2 lines; small buttons 48 dp; text 16 (small 14); a pill behind the clock; a money pill under the bar
  (tap: cash, loan, today/yesterday, latest, borrow/repay). Trains: tap a train → card (status, aboard, load, next stop,
  earned; Follow, Cab, Driver on/off with throttle/brake/direction/whistle, Orders, Vehicles, Sell). `core/Money.cs` (the web's
  Money: track/station/train costs, half back, auto-borrow, 5 % interest a day-share), `core/Sfx.cs` (procedural chuff,
  whistle, clack). Trains: orders (only the ticked stations), points set toward the destination (no train within 14 m),
  timetable departures on whole multiples of N minutes, passengers (0.12/s per station, 48 seats a coach, web fare formula),
  produce/mail wagons (20 t, €120 per t·km), wear (setting) slows to 40/15 km/h, repair from the Trains sheet; sparks when
  braking hard or on worn track. Self-test: 22 new checks (fares, goods, orders, timetable, vehicles, loans, train paid,
  wear, save, tap pick, cab, back) — SELFTEST OK. `checks/port-trains.png` shows the card.
- 9 Dec 2026: villages, step C1 (the user chose: sites, streets, imported houses, names, passengers from houses, growth from
  transport; houses built visibly). `world/Villages.cs` ports life.js's layout and growth (sites, the four plans, layWay,
  newLane, growHouse, fitsRect, updateGrowth, addGrowth, levels) on the worker thread after the land (≈100 ms for 3 villages);
  plots are levelled in H and H0 so track earthworks keep them; track over a plot (or its cutting/embankment) takes the house
  down. `render/VillageView.cs`: kit buildings with LODs, building sites site0/1/2, cobbled street ribbons (pulled toward the
  eye, no z-fight), names. Stations take passengers at the village's rate (0.05/s × people × (1 + 0.9 level), up to 16 + 12
  level); every passenger on or off gives 0.5 growth. Saved as a log of what grew, replayed on the laid-out village.
  Self-test: 9 village checks (count, level/dry/apart plots, names, drawn, tap, station rate, growth from trains, building
  sites → houses → level, save/replay) — SELFTEST OK. Note: the 4 km check world has 8 m cells, so plots are coarse there.
- 12 Dec 2026: the user's Mac (M1) set up for the port: .NET 9, Godot 4.7.2 .NET, export templates, JDK 17, Android SDK
  (platform-tools, build-tools 35/36, android-35/36), bpy 5.2.5 (Python 3.13); all 22 Blender models bake in 5 min on the M1;
  self-test 7.6 s (SELFTEST OK); scenario pictures on Metal; `tools/mac-run.sh` builds the signed APK (same key as CI, the
  phone's version code) and installs it. Fix: web model files are case-safe (`farmHouse` and `farmhouse` collided on the
  case-insensitive Mac disk; an uppercase letter is now `+` + lowercase in both the exporter and `WebModels.FileOf`), with a
  self-test check. The user: make everything work on the Mac first, the Pixel later; next is C2, village life.
- 12 Dec 2026: C2, village life (the user chose it). `world/People.cs` ports updateWalkers/newWalker/pickStrollTarget/vgraph/vpath:
  the street graph joins way ends to the nearest segment, the square to its middle and leftover pieces closest-first (Beekhuizen
  had 7 pieces, one 84 m off); Dijkstra paths. Station crowds follow `Trains.Waiting` (new event `Trains.Stopped`: off/on);
  `render/PeopleView.cs` (one MultiMesh per figure, interpolated between steps). Lamps: `Villages.Lamps` (worked out from the
  ways, not saved), drawn in VillageView. Fix: WebModels.Sync sets uL/uSeason/uMisc from the sky (windows/lamps never lit, always
  summer before). Scenario `--build=people` (`--time=` for dusk/night). Self-test: 5 people checks (lamps off plots, path
  along ways, strollers + platform crowd, boarding/getting off, home at night) — SELFTEST OK (7.6 s on the M1).
- 12 Dec 2026: developer tools for the Mac (the user asked: play on the Mac, save, click a place with a problem). `ui/DevTools.cs`
  (only outside the APK): F1 bar (fps, camera, point under the mouse), F2 mark a problem → `reports/<time>-<note>/` (note.md with
  the point and what is near it — houses, stations, track pieces, villages, water —, shot.png with a red ring, clean.png,
  save.json, mark.json), F5/F9 quick save/load, F6 pause, F7/F8 speed; `tools/mac-play.sh --report=<dir>` reopens it with a ring
  on the spot. Flicker check: `--flicker=<dir>` (views round a scenario) + `tools/flicker.py`; found and fixed shimmer of distant
  water (ripples now fade before ~11 px). The station models' `--zfight` overlaps (stationT 260, shelter 46) face into walls.
  Self-test: dev report check — SELFTEST OK. Installed on the Pixel 9a with `tools/mac-run.sh` (runs, no errors in the log).
- 12 Dec 2026: water (the user: as nice as the web's). `--build=water|sea` close-ups showed bugs beyond style: a grid of dashed
  foam lines over deep sea (the bottom slope came from screen derivatives of the bilinear height texture and spiked at every
  texel edge: now from four samples half a cell apart) and a flat mirror beyond the ripples (their lost slope variance now
  roughens Fresnel and glint). `render/Waves.cs` ports the web's FFT waves (same seed and spectrum; wind 6.5 m/s as the web's
  fair weather). Self-test: waves stepping — SELFTEST OK. Left: colours (our sky is clearer/bluer than the web's haze), river
  facets on coarse cells.
- 12 Dec 2026: the user chose the living world next and asked for real royalty-free sounds and music. Sources checked for
  CC0/public domain only (archive.org metadata, Commons API licence fields): Musopen's Chopin (16 pieces: waltzes/mazurkas by
  day, nocturnes/preludes at night, "Raindrop" in rain), OpenGameArt park ambiences, Commons rain/thunder/forest/storm/beach/
  stream/gulls/steam whistle (`game/audio/SOURCES.md`); `tools/audio/process.py` cuts them into seamless loops and one-shots
  (ffmpeg + oggenc). `core/Audio.cs` mixes them; `world/Weather.cs` + `render/WeatherView.cs` port weather.js (E1).
  Self-test: rain, storm lightning, weather save, sounds following it — SELFTEST OK. Audio 48 MB in the APK.
- 12 Dec 2026: **the target is now the Steam Deck** (the user: forget the Pixel for now; MacBook M1 for development).
  `tools/deck-build.sh` exports the Linux x86_64 build from the Mac (11 s; 168 MB with .NET bundled) and, given `deck@<ip>`,
  rsyncs it to ~/trein and starts it (add it to Steam as a non-Steam game for Game mode). UI scale on the Deck 1.25 (SteamDeck=1
  or a 1280×800 screen); toasts moved to the top (they covered the cards). Still to do for the Deck: gamepad controls (plan H,
  now more important: Steam Input maps the trackpads/touchscreen meanwhile), a Deck quality preset and a measured frame time.
- 12 Dec 2026: farmland and the first industries (Farms.cs, FarmView.cs): fields from the seed, farm and sawmill upgrades on the village sheet, goods supply and acceptance by place. The 8 km world is wet and hilly: sites need 2000 tries (wet = standing water, presence > 0.5); sand and the coast are refused.
- 12 Dec 2026: big worlds W1–W2. `--bench` (with `--size=8192 --shot=x.png,keep,keep,keep --bench=<csv>`): 8 km world on the M1, vsync off: zoom 138 fps avg / 1 % low 24 / worst 291 ms; fly 179 / 22 / 172 ms; orbit 120 / 30 / 72 ms; high 161 / 73 / 18 ms. The hitches are our C# per-frame work (100–290 ms when the camera reaches new ground), not shader compiles. W2: the ground with earthworks lives in `Grid` pages (64², made on demand, H0/H/masks); T.H is now only the coarse generated map; carving resets only the pages with earthworks and those under the track.
- 12 Dec 2026: W2b. Per-frame profiler (core/Prof.cs, a scope in every _Process; the bench CSV names the top three per frame). The hitches were tall grass: up to 40 tiles made per frame on the main thread, and the whole cache cleared at 2600 tiles. Tiles now come from the workers and only far ones are dropped: 1 % low 22–30 → 66–77 fps, worst frame 291 → 22 ms. Left: props 2 ms a frame, peaks of 8 ms. The Beaver self-test faces open water before its take-off run (it was a coin toss).
- 12 Dec 2026: W4–W5. TerrainDetail.cs: the fine ground (4 m) = the coarse map read bicubically + band-limited detail noise scaled by slope and mountains (none on water and shores), only where the coarse cells are over 8 m; up to 8 m the fine grid is the coarse map itself (bicubic upsampling alone changed village layouts enough to break the people checks). TerrainView is now CDLOD: a quadtree of 32×32-quad nodes, heights per node in a texture-array layer made on workers (near nodes from the grid with earthworks, far from the height function), morph to the parent grid at the end of each range, skirts, exact bounds per node; `world_origin` global for the floating origin. Bench 8 km: zoom 142 / 74 fps (avg / 1 % low), fly 178 / 74, orbit 122 / 62, high 167 / 76; ground 0.08 ms a frame.
- 12 Dec 2026: W3 floating origin. The camera steps in world coordinates and then sits at world − Origin.Shift; rebased in 1024 m steps; the world and props nodes and the build ghost follow; `Cam.World`, `Cam.Unproject`, `Cam.Behind`, `Cam.RayFrom` convert; every shader that builds a world position adds `world_origin`. Terrain node grids now sit on the fine cells' centres (on corners, the bilinear average rounded the levelled plots and the ground came through the streets). 32 km world tried: terrain 28 s, villages laid out 48 s, plants 6 s, 2.3 M props, 2.1 GB, ~2.8 M triangles: props and villages must stream (W6, W7). Bench 8 km: 1 % low 73–76 fps everywhere, worst frame 22 ms.
- 12 Dec 2026: W6 plants. world/Vegetation.cs makes the trees, bushes and rocks per 256 m tile (the web's rules, a lattice anchored to the world, a random stream per tile; no more 170 000-tree cap, so big worlds keep the density); Props streams tiles in view on the workers and drops far ones; one keep rule (track, holes, plots, runways, fields, farm and sawmill sites, harbours, lighthouses, burnt cells) so a tile made again looks the same; the forest map is the tree chance per coarse cell. Fires and wildlife use the tiles and the forest map; world cache v2 (no plant lists). Bench 8 km: 1 % low 76–93 fps, worst 25 ms.
- 12 Dec 2026: W7 start. Village sites are chosen on the coarse map with a spatial grid (sampling the fine ground made fine pages all over the world): 32 km villages 48 s → 1.9 s (layout 29 ms a village). Fine pages work out the roughness on the coarse cells (≈10× faster). Plants refill faster while close tiles are missing (a jump). 32 km world now: terrain 20 s, villages 2 s, wildlife 2 s, coast 12 s (next), 1.5 GB.
- 12 Dec 2026: W7b. Coast places (lighthouses, harbours, wrecks, sea life) are chosen on the coarse map: 32 km coast 12 s → 0.3 s; a 32 km world loads in 27 s (terrain 20 s), 1.3 GB. Next: houses in a spatial index (layout, fits and levelling scanned every house in the world), layouts on workers and only near the camera.
- 12 Dec 2026: W7c. Villages and houses in spatial indexes (VillagesNear, HousesNear): plots, fits, levelling, Blocks (every plant and grass tuft), NearSegs, Nearest and farm checks no longer scan the world; TrackChanged only looks where the carve changed the ground. First 128 km world: loads in 43 s (terrain 22 s, villages 4 s, fishing 9 s), 1.7 GB, runs (`checks/port-world128.png`). Found: villages scale with the width (256 at 128 km, 1 per 64 km²; 8 km has 1 per 4 km²), fields capped at 254 for the world, lakes and rivers blocky on the 64 m coarse map, ~4 M triangles at the start view. Next: villages by area with layouts made near the camera on workers, the village view streamed, fields per village, fine water.
- 12 Dec 2026: W7d. Worlds over 8 km get villages by area (as many per km² as 8 km: 4096 at 128 km; small worlds keep their count). Big worlds (over 64 villages) lay a village out when the camera comes within 4 km: on a worker, in a private Villages instance with a snapshot of the houses near it and its plot levelling held back, then committed on the main thread (houses indexed, plots levelled, its fields and herds made, plants and grass cleared off it); the villages round the start are laid out while the world loads; saved villages with a history are laid out on load. VillageView draws only villages within 5 km and redraws only those. Fishing grounds are placed on the coarse map. Water on big worlds trusts the depth buffer near the camera (the coarse ground drew shallow squares over the fine shore).
- 13 Dec 2026: W7e. The bench now ends with triangles per view (hide each, compare) and nodes per view. At 128 km: CoastView held 41 868 nodes (a building per boat and wreck everywhere) and drew 12 M triangles (one MultiMesh with all 1 785 quays); fences were one MultiMesh for every pasture (4 M). Now boats, wrecks and quays are made within 2–4 km and freed beyond, gulls far away are skipped before any trig, fences are a MultiMesh per pasture ending at 900 m. Plants and villages round the start are made after the start view is chosen (Settle). Last measured 128 km bench (before the quay and fence fix): zoom 46 fps / 1 % low 14, fly 22 / 4: not yet good; next bench pending. Note: GPU runs on the Mac stall when the display sleeps (CAMetalLayer nextDrawable blocks); a timeout kill then crashes Godot on exit. Not a game bug.
- 13 Dec 2026: W7f. The bench flew 80 % of the world in 20 s (5 km/s at 128 km): replaced by speeds the game has, the same on every size: zoom, train (40 m/s, close), plane (80 m/s, 300 m), map drag (300 m/s at 250 m), orbit, high pass. Fixed main-thread costs found at 128 km: plant LOD in ~2 ms slices a frame, plant tiles added in 1.5 ms slices, farm fields added per batch (not rebuilt), animals only near, far harbour boats wait, field index (FieldAt scanned every field), the village layout job also makes the ground round it (field placement made fine pages on the main thread, 50 ms), the view takes one new village a round, coast models loaded up front (first use loaded from disk, 60 ms), page trimming capped (19 ms), terrain nodes only updated when changed (12–17 ms), low-latency GC (a 1 s blocking collection). Bench, realistic speeds (avg / 1 % low fps, M1, vsync off): 8 km zoom 76/10, train 82/27, plane 83/40, drag 90/47, orbit 65/29, high 85/51; 128 km zoom 55/23, train 78/31, plane 47/26, drag 63/21, orbit 51/21, high 51/24. The 8 km averages are about half of the afternoon's (140–180): a regression or the fanless M1 throttling after an hour of runs; to measure again cool. 128 km triangles: plants 3.9 M (dense uncapped forests), clouds 0.7–0.9 M.
- 13 Dec 2026: checked: the afternoon's commit (36b4c28) now also benches at 75 fps zoom (150 then), so the lower averages are the Mac (heat / load), not a regression; compare benches only within one session. The low-latency GC removed the 1 s stall (8 km worst frame 41 ms).
- 13 Dec 2026: the user's reports: walls nearest the camera and the Staggerwing's right side were culled (the web draws double-sided: render.js disables CULL_FACE; its meshes have mixed winding) → web_kit and web_veh cull_disabled, normals turned to the viewer; village names had no depth test and no range → depth-tested, end at 2.5 km with a fade. `--cam=yaw,pitch,dist[,house|plane]` places the camera after a scenario. Benchmark baseline in bench/BASELINE.md (tools/bench.sh; --set). F3: the sound chooser (ui/SoundChooser.cs) plays candidate loops (tools/audio/candidates.py, Commons CC0/PD) in their situation; Choose copies one over amb/<loop>.ogg and notes it in audio/choices.json. Fixed: plant LOD arrays sized when plants come before their slice.
- 13 Dec 2026: fixed: a new game from the menu did not load (the origin's static event kept the old scene's handler, which touched its freed props: unsubscribed in _ExitTree). Trackpad camera: two-finger scroll pans, pinch zooms, ⌥ + scroll turns and tilts, ⇧ + scroll zooms. Route tool: tapping the middle of a line starts a branch there (a junction, as in Branch mode). `--play=rail[,sheet]` plays route, stations, trains, branch through the tools (Main.Play.cs); open: the branch climbs 7.4 % right after the junction, a job's Clamp(min > max), train 2 stuck running to its first stop. `--newgame[=n]` presses New game once the menu world is up.
- 13 Dec 2026: New game offers 32/64/128 km and a "Vast lands (128 km)" preset. Steam Deck controls (ui/Pad.cs): sticks pan/turn, triggers zoom, A clicks at a crosshair, X places, Y undoes / trains, B back, Start menu, View build, LB/RB speed; sheets take the focus; self-test check. Volumetric clouds (shaders/clouds.gdshader): a raymarched layer at 1.3–1.8 km from a rank-normalised weather map (coverage = sky share) and 3D detail noise, sun-ward self-shadow, steps growing with distance, drawn after the water, faded near the camera and thinned in the map view (full when flying); ground shadows from the same map round the camera on a worker; steps by quality (12/18/28/40); old puffs as the simple option. 8 km bench with them: faster than the baseline (the puffs drew 0.9 M triangles). Deck build: tools/deck-build.sh → game/build/trein-deck.tar.gz (candidates excluded).
- 13 Dec 2026: the sea's soft sheen that kept re-forming (since the first build) was the three analytic swell waves' slopes in the sky reflection: the swell still lifts the surface (boats ride it) but touches the shading only lightly, fading with distance; frame-to-frame change halved. `--frames=<dir>,n,every` saves a frame series; `--waterdebug=nofft|noswell`. Still to do for water: the web's colour (darker slate-blue, objshaders.js:326), waves lit by their own normals (ours lights the body flat), rivers.
- 19 Dec 2026: Mac controls (the user's list). Edge panning (after real mouse motion in the window only: at (0,0) in headless runs it slid the camera through the self-test), trackpad twist via an AppKit event monitor (`core/MacGestures.cs`; Godot has no rotate gesture), keys (`ui/Ui.Keys.cs`; camera keys in CameraRig), a clicked/Tabbed train is followed (interpolated: no judder) until panned or its card closed. Plane: the old sliders kept the last key value (controls latched): removed, keys ease in 0.4 s and back; yaw: with the assists rudder ×0.6, coordinator 2.5→1.0, yaw damping 0.18→1.6 (self-test: 8 swings → 1). Stations: up to 25 m across the footprint (was 8), banks as wide as needed, bare earth on them; walls not done (4 m ground cells cannot hold a vertical step). `--seed=N` for the self-test (the preset's world is random: route/plane checks differ per world); `--build=hillstation`.
