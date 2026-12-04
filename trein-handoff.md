# Trein handoff 134 (4 Dec 2026): v4.67.0 — the native benchmark app (Godot, APK built on GitHub). Before: 4.66.0 — "Would Godot help?" performance check. Before: 4.65.0 — the game tests itself: fast simulation, self-checks, the 🐞 bug report button, the testing routine. Before: 4.64.0 — mine from above + gameplay, mine button on tap, trains load until full, Unimog camera precision, freight harbour. Before: 4.63.0 — steam mining drill, underground mines. Before: 4.62.0 — wear sparks, track health tap, Unimog cab, bioluminescence. Before: 4.61.0 — Unimog front from the photos, rail maintenance Unimog, track wear. Before: 4.60.0 — Unimog, tree and bush species, tall grass. Before: 4.59.0 — water glitches (camera), winch, sky shake, wing cam, wildlife. Before: 4.58.0 — wrecks, compass, boat water, harbours offered, pad A. Before: 4.57.1 — step 9 part 2 (sea seam, slopes). Before: 4.57.0 — processing factories. Before: 4.56.0 — colliers (player-run). Before: 4.55.0 — the coal staithe unloads real trains. Before: 4.54.1 — boat gear swings (pendulums). Before: 4.54.0 — fishing boats remodelled (kit trawlers), real buoyancy on the drawn waves, boat lights, compass scaling, sea/engine/gull sounds. Before: 4.53.1 — panning holds the shadow layer. Before: 4.53.0 — painted map, smooth zoomed-out panning, taller mountains with crags, coal and iron mines. Before: 4.52.0 harbour machinery and collier in the house kit. Before: 4.51.0 harbour buildings in the house kit, Before: 4.50.0 harbour step 3, Before: 4.49.0 harbour step 2, Before: 4.48.0 harbour step 1, Before: 4.47 map view, island fix, Before: 4.46.0 fire mission bars, Before: 4.45.0 controller, landscape, fire look, Before: 4.44.2 step 9 part 1, Before: 4.44.1 forest fires only from a mission, Before: 4.44.0 Canadair CL-415 and forest fires, Before: 4.43.0 flying list, Before: 4.42.0 shadow cache, Before: 4.41 erosion + world-file match, Before: 4.40.0 house kit in a worker, Before that, 4.39.0: improvements 17, 29, 31, 32. Before that: 4.38.0 fishing, Before that: 4.37.0 helipads/winch/missions, 4.36.0 helicopter parts, 4.35.0 New game, 4.34.0 — rescue helicopter, lighthouse beams stop at hills, grass airstrip, focus/shadow fix when flying, streams, wildlife

The game is no longer one file (4.14.0): `trein.html` (markup) + `css/trein.css` + `js/*.js` + `buildings/*.js`, loaded as classic scripts in the order listed in trein.html. See "Files (4.14.0)" below.

## START HERE (restart brief, updated 14 Nov 2026)
**Project**: Trein, a toy train sim (WebGL2): `trein.html` + `css/` + `js/` + `buildings/`, hosted on GitHub Pages (https://kaasgezicht.github.io/oefening/trein.html). The user plays it on a Pixel 9a and a MacBook M1 Air.
- Repo `kaasgezicht/oefening`. Always work on, commit to and push to branch `claude/trein-village-growth-texture-lhhj3b` (`git push -u origin claude/trein-village-growth-texture-lhhj3b`; it continues from `claude/project-improvements-polish-enesc6`). No PR unless asked.
- End commit messages with these two lines, and put no model names in code or commits:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01XEFkHm1jcQJ6MRroWR8zg2
  ```
- After each change, push (GitHub Pages serves the branch the user set up) and send this file plus check pictures with SendUserFile. trein.html alone no longer runs without its js/ files.
- **Where we are (14 Nov)**: plan steps 1–6 are done (4.2.0–4.8.0). In between, on request: the benchmark world (4.4.0), no camera jumps on Build/Trains and reachable-only destinations (4.8.1), the new farm with the grain tower and loading arm (4.9.0), the DB class 01 118 with full valve gear as a second loco and the HEA-style grain hopper (4.10.0, reworked from close-up photos in 4.10.1). Next in the plan: **step 7 (footbridge)**, then water (8–10). See "Rolling stock and farm: reference" and "Findings and open questions (14 Nov)" below.
- **TESTING ROUTINE (4.65.0, do this for every change; the user should not have to find bugs)**:
  1. Before coding, write down what should be true afterwards (e.g. "the bus stops at both stops", "no boat on land") and, where it fits, add it as a check in `js/qa.js` (`QA.check`/`QA.world`) or a step in `tools/qa.js`.
  2. Run lint (`ESLINT=<scratchpad>/lintdeps/node_modules/.bin/eslint node tools/lint.js`), then `node tools/qa.js` (about 1 min: self-test of the checks, 20 game minutes of play at ~50× speed, save and load; report in `tools/out/qa-report.txt`, exit 1 on errors), then `timeout 2400 node tools/smoke.js`.
  3. Every finding is either fixed or explained as a false positive (then fix the check). Look at the pictures the tests flag, and at the new feature's own check pictures.
  4. Report in plain words: what was tested, what was found, what was fixed, what was not tested.
- **Bug reports from the user**: in the game, the 🐞 button (left edge, or F9) saves `trein-bug-YYYYMMDD-HHMM.json` with a screenshot the user can draw on, a note, the save, where they are, the last 60 s of input, the log, frame times and the self-check findings. When the user sends one: `node tools/bugload.js <file> [outdir]` prints the summary and puts the game back in that moment (same save, screen size, camera, driven vehicle/plane/boat/mine) and writes `sheet.png` (their picture | the game now).
- **Plan (revised 3 Dec 2026): `trein-pro-plan.md`**. No release; the game should just work really well. **Top priority: Claude finds bugs itself** (phase A: fast test mode, scenarios through real input, invariants, picture checks, a one-tap bug snapshot for the user), then P measure, C code, O optimise, G graphics, U interface. Items by number (A3, G2).
- **Current plan: `trein-plan.md`** (13 numbered steps, one per "continue"; the user refers to items by number, e.g. 3.4). Read it first. Phone results that shaped it: buildings cost half the frame on the Pixel 9a (Mali-G715); water banding/stripes are probably low-precision texture reads (no `precision highp sampler2D` in GLSL_HEAD).

### Latest (4.67.0, 4 Dec) — user: "Create a benchmark version of the world in Godot and build it as an APK in GitHub so we can measure the difference." Answers: drawing + CPU work; C#; same look + better lighting; "make it so the app can be updated with a button after each iteration".
- **The app** (`native/`, Godot 4.7.2 .NET, C#): `Main.cs` (buttons: Quick check, Full check, Look: web / Godot lighting, Next place, Copy results, Copy raw data, Check for update, Stop), `World.cs` (loads the exported world, builds terrain/water/track/instanced buildings and objects), `Bench.cs` (the check), `CpuTasks.cs`, `Updater.cs`, `shaders/*.gdshader`. README in `native/README.md`.
- **Install / update**: https://github.com/kaasgezicht/oefening/releases/download/bench-latest/trein-bench.apk ; the app's "Check for update" reads `version.txt` on the `bench-latest` release and opens the new APK (same signing key `native/bench.keystore`, so it installs over the old one).
- **CI**: `.github/workflows/native-bench.yml` on every push touching `native/`: build number into `Build.cs` + version code, `--build-solutions`, export, **self-test** (`godot --headless -- --selftest`, must print `SELFTEST OK`) and one software-rendered picture (`xvfb-run … --rendering-driver opengl3 -- --shot=0,shot0.png`, fails on any `SHADER ERROR`), then upload to the release. Check runs: `gh api repos/kaasgezicht/oefening/commits/<sha>/check-runs` (the Actions API is blocked here).
- **The world data** (`native/data/world.json` + `world.bin.gz`, 21.5 MB): `node tools/export-bench-world.js` (~10 min) builds the benchmark world in a software-rendered browser and records, for each of the 12 benchmark places, every instanced draw the web version makes (meshes read back from the GPU buffers, instance lists, the draw kind), plus terrain heights, water, the track mesh and the frame uniforms (sun, season, …). About 90 % of the web triangles; not exported: trains and other per-draw-matrix vehicles, grass texture/roads painted in the terrain shader, clouds, particles. Redo it after changing buildings/objects.
- **The shaders** (`native/shaders/kit.gdshader`, `obj.gdshader`): `node tools/export-bench-shaders.js` copies the web building materials (`buildings/kit.js` NOISE + MATS: bricks, stone, slates, timber, moss, bump from height) and the object/tree colour code (`js/objshaders.js`) text for text into Godot shaders (int literals → floats, `gN` as a varying), including the dithered cross-fade between building detail levels. Lighting is Godot's own. Terrain uses vertex colours (simpler than the web terrain shader: the report's GPU numbers favour Godot a little there).
- Fixes found with pictures: trees were white (colours come from the shader by kind/season, not the vertices); ground washed out (vertex colours are sRGB); the grand station was black because the two cross-fading detail levels shadowed each other → the fading-out copy casts no shadow; inward web normals turned to their triangle's side.
- **CPU tasks** (both apps, same code, same checksums): `js/cputasks.js` = `native/CpuTasks.cs` line for line — terrain (512² value noise + 12 erosion passes), routes (40 A* on 256², binary heap with insertion-order ties), walkers (3000 people, spatial grid, 200 steps). Only + − × ÷, floor, sqrt, abs on doubles and 32-bit hashes. Checksums: terrain 78829228.875 · routes "40 found, cost 519272, 1457979 expanded" · walkers "718 arrivals, 481667.174". Timings here: Node 63/332/206 ms, .NET 80/300/185 ms. In the web check after the simulation step; in the app as step 5.
- Not yet: Linux build for the Steam Deck (the preset exists), trains in the native world, the web terrain shader.

### Earlier (4.66.0, 4 Dec) — user: "Can you write a benchmark for the current version to check if we'd gain anything by moving to Godot from this version? I'll test it on my phone." Answers: quick + full; copy text + file; benchmark world. Context: the user wants the game to run great on the Pixel 9a and a Steam Deck, with nice lighting and quick updates; my advice was Godot 4 (Forward+ on the Deck, Mobile renderer on the phone, precomputed lighting for the static world, .pck updates through a launcher), decided by measurements first.
- **Settings → Experimental → "Would Godot help? Quick check (2–3 min)" / "Full check (6–8 min)"** (`js/nativecheck.js`, `NativeCheck.run(mode,opt)`). It rebuilds the benchmark world (timed; `Bench.enter(true)` skips the question), then:
  1. flies the camera through the benchmark places in the live loop (camera turning slowly), with `simStep`, `R.frame` and game parts (`PARTS`: Trains/Life/Weather/Tiles/Grass/RoadVeh/Sky/Goods updates, R.drawKit/drawTerrain/drawVeg/drawTrack/updateVegLists, buildKitMeshes, refreshGround) wrapped and timed per frame; frames over 50 ms are blamed on the part that took most of them;
  2. holds views still (`App.hold`): CPU time to issue a frame, GPU-paced frame time (fences) at 100/75/50 % render size → pixel cost vs fixed cost, "CPU / GPU / both" limited;
  3. draw-call cost (2000 tiny draws in an offscreen target, with and without program/VAO changes); 4. GPU arithmetic (GFLOPS) and blended fill rate;
  5. simulation cost (`Bench.step1`) per game second; 6. full only: 4 minutes of play, frames per 10 s (does the phone slow down when warm), battery.
- The report says in plain words what limits the game, how much faster the same picture could be natively (assumptions printed: native code 1.5–3× JavaScript per core, 0.5–2 µs per draw call, the same GPU work 80–100%), how many stutters there were and how many come from work a native version could put on another core. Buttons: Copy results, Save file (`trein-perf-YYYYMMDD-HHMM.json`, share sheet on the phone; frames compact, two small screenshots), Close, Back to my game.
- Tested headless (software GPU, so the numbers mean nothing there): quick and full runs complete, the file saves, going back restores the game and its settings, no errors, no self-check findings. The QA overlap check skips panels marked `data-over` (meant to lie over the game).
- Also: the QA message-spam check now counts repeats within a minute of real *and* game time (fast mode packed normal station stops into one real minute: a false warning). Check picture: `checks/nc66-result.png` (the result panel at phone size, from the headless run).
- Results: lint clean, `node tools/qa.js` 0 findings, smoke test passes.
- **Next**: the user runs it on the Pixel 9a (and later the Deck: same check in Chromium); the numbers decide whether a Godot test piece is worth it.

### Earlier (4.65.0, 4 Dec) — user: "What is an extremely important part of developing is making sure that Claude will be able to test it properly and spot bugs and issues so I don't have to do so much testing. A huge effort on my side was necessary to write down issues to tell Claude to fix it. That needs to be fixed." Plan phase A, steps A0, A3, A9, A10 ("Do it").
- **A0 fast simulation**: `js/bench.js` `simStep(dt,sdt,real)` is the whole per-frame update without drawing; the loop calls it with real=true. `js/qa.js` `Sim.run(sec,step,{until,every})` runs it many times per call (`App.hold=true` stops the rAF loop), `Sim.seed(n)` makes `Math.random` repeatable (mulberry32), `Sim.render()` draws one frame. About 50–70× real time on the 4 km test world.
- **A3 self-checks** (`QA` in js/qa.js, always on, cheap; `QA.deep` adds WebGL error checks): trains (NaN, derailed, auto train still >10 min, trains inside each other, wagon count), buses (NaN, off the map, driving through water off a deck, stuck), boats and ships on land, plane under the ground, drill inside rock, camera NaN, money (cash − loan − year's balance must stay constant, so every change of cash must be booked), stock negative/NaN, every `Log.err`, the same message more than 3 times a minute, interface (buttons off screen or on top of each other, every 5 s), world (`QA.world()`: houses on the track, track buried outside tunnels). Findings are kept once per kind with a count, place and time (`QA.text()`).
- **`tools/qa.js`** (`npm run qa`): boots the 4 km peaks world (seed 4242, phone size), first plants 8 bugs and checks each is caught, then builds a line with 2 stations and an automatic train, a bus line with 2 stops, and plays 20 game minutes fast, checking the train (km, stations), the bus (stops), the Staggerwing (flies), a fishing boat (sails) and the mine drill (moves, cuts); then save and load and compares. Writes `tools/out/qa-report.txt/.json` and `qa-railway.png`.
- **A9 bug report**: the 🐞 button (setting File → "Show the 🐞 button", on by default; F9 on a keyboard). The dialog shows the screenshot to draw on, a note box, "Save file" (share sheet on the phone, download elsewhere). `Snap` keeps the last 60 s of taps/keys/pad, the state every second, toasts; the file has all that plus the save, the device, frame times and the findings (~60 kB). `tools/bugload.js` loads it back (tested with a report made by tapping the button in the headless browser: Unimog restored in chase view, picture side by side).
- **Bugs the checks found in their first runs (fixed)**:
  - Bus drove through a stream at (915, 2402): small road bridges were straight but the road under them bent up to 3 m sideways, so the bus left the deck. `findBridges` now pulls the road points inside a bridge onto its straight line.
  - "You struck a seam" message repeated every few seconds while drilling the same seam: now once per ore kind per 45 s.
  - Fishing boats ran aground: the fishing ground lies past the map's edge so there was no sea route at all and the boat sailed straight over land; and Hoogveld's harbour lagoon is only 0.91 m deep at its mouth, below the 1 m the route asked for. Routes now clamp their ends to the map, and try deeper water first and then shallower (1.0, 0.4, 0.05 m). Checked on 5 seeds, 66 game minutes each, no grounding.
  - "Station: x getting off, y getting on" appeared for every train at every station (spam): now only for the train you have selected.
  - Demolition refund changed cash without booking it in the year's accounts: now booked.
  - One false alarm (the closed settings panel's Close button "off the screen") fixed in the check: panels slid away are skipped.
- **Results**: lint clean; `node tools/qa.js` passes with 0 findings (56 s); smoke test passes.
- Check pictures: `checks/qa65-railway.png` (the QA line after 20 game minutes), `checks/qa65-bug-dialog.png` (the 🐞 dialog with a drawn circle and a note), `checks/qa65-bugload.png` (left: the picture in the report; right: the game put back by bugload.js).
- **Next in phase A**: A1 camera sweep, A2 scenarios through real taps, A4 picture checks, A5 world matrix, A7 interface checks on more screens, A8 performance without GPU, A11 running it all with one command on each push.

### Earlier (4.64.0, 23 Nov) — user: "In the mine, have the mine shown from above, where the roof is transparent, as with isometric games, so you control the drill from above. Add more gameplay elements. 'Enter the mine' button doesn't go away anymore: only when the mine is clicked, gone after tapping elsewhere. Trains should wait until their cargo hold is full or the supply has been drained; after it drained once and regenerates, the train shouldn't keep waiting. The Unimog camera is extremely jittery in some camera modes (single precision). The coal and ore harbour is also for diamond, silver and gold: call it freight harbour." Answers: all four gameplay sets (hard rock & bits, cave-ins & supports, water & pumps, finds & caverns); carts on rails; freight harbour takes all ores; cut-away levels.
- **Mine from above** (`js/minegame.js` new, `js/mine.js`): 📷 View cycles from above (default) → behind → cab. From above: an isometric camera (`Mine.iso` yaw/pitch/dist: drag turns, pinch/wheel zooms 14–90 m) following the drill;
  everything over the drill's level + 3.3 m is cut away (`uCut` in the mine shader) and capped with a slice of the rock (`sliceTex`/`drawSlices`: a 128×128 texture of the density
  and material at that height, rebuilt when the rock changes): the material shows on it (sandstone/shale/granite by depth, coal dark with glints, iron rust, quartz white, the ore
  glinting), tunnels are holes in it with a dark rim, buried finds near the level glint on it. Soft overall light in that view. Water and cavern lakes are slices too.
- **Gameplay** (`minegame.js`): *hard rock & bits* (hardness per material: coal .7, sandstone 1, shale 1.3, iron 1.6, ore 1.9, granite 2.2, quartz lenses 4 (new material 4), rubble .5;
  cutting speed .55 m/s × bit / hardness, ¼ when blunt; wear per hardness cut; 🔧 at the lift: sharpen €2 000, steel €40 000 (×1.6, lasts 2.2×), diamond €120 000 (×2.6, 5×)).
  *Cave-ins*: cut tunnel is unsupported (the timber sets are no longer automatic): 🪵 sets a timber set + lantern behind the drill (€300); a cut more than 6 m from a set, after 60 s,
  may start creaking (by rock: coal and sandstone most, granite and quartz least), 15 s warning with dust, then a rubble heap (material 5, saved in `g.rubble`) fills the tunnel.
  *Water*: water pockets below FLOOR−9 (3D noise): cutting one adds a spring (`g.inflow`, max 3 m³/s); the water volume fills tunnel cells level by level from the bottom
  (`airJ` histogram of air per level); deeper than 0.4 m the drill slows, over 1.6 m the firebox is flooded (only backing out); ⛽ pump (€6 000) takes 0.8 m³/s while the water
  reaches it. *Caverns*: 2–3 per mine (ellipsoids, deterministic), one with a lake; breaking into one opens it (stalactites/stalagmites, €5 000). *Finds*: 7 per mine (ammonite,
  trilobite, fern, lamp, watch, strongbox €20 000, bone): cutting through one pays, 📜 lists them. *Carts*: the drill's hopper holds 40 units (ore no longer sold at once);
  🛤 lays rails behind the drill (€40/m) joined to the nearest rail; 2–5 carts run lift → face (rail end within 7 m of the drill) → fill (12 each) → lift: sold and into the
  mine station's stock; the drill also empties its hopper at the lift. The edge of the claim says so. HUD: hopper, bit, carts, rails, water, pump, roof warning.
  Saved per mine in `g` (bit, wear, hopper, rails, pumps, water, finds, caverns, rubble, recent cuts). Keys: T support, L rails, P pump; controller A rails, X support.
- **Mine button**: only after tapping the mine (its ⛏ label opens its panel, which now has "⛏ Enter the mine" and also shows the floating button; tapping the mine site
  itself shows it); any other tap in the world hides it (`Mine.tapWorld`, `Mine.hideBtn` in the camera tap chain and `Drive.tap`).
- **Trains loading**: a train at a mine, sawmill or farm crane waits while it has room and the supply lasts; the first time the supply runs dry during its stop it is marked
  (`tr._dry`) and no longer held, so supply trickling back does not keep it (cleared when it leaves).
- **Unimog camera jitter**: road vehicles are drawn camera-relative (`uRel`/`uVPr` in `VS_VEH`, `RoadVeh.mat` subtracts the camera position; `Cam.vpR` the view-projection
  without translation, all in double precision before rounding). Also the Unimog's cab view now sits at the driver's head (it was the Blitz's eye point, inside the bodywork).
- **Freight harbour**: renamed everywhere; colliers now pay by value (ore rate / coal-ish rate), show every ore they unload; the harbour panel accepts gold, silver, diamonds.
- Tests (headless): mine from above: gallery, tunnel with rails and carts running and selling, a turn, slopes, a spring + pump, a forced cave-in, a cavern with its lake,
  the bit panel; Unimog cab and chase views; smoke test.
- Not tested in play: the cave-in odds over a long session, the train hold rule with real trains at a mine (logic only), the freight harbour with real gold shipments.

### Earlier (4.63.0, 22 Nov) — user (with a picture of a brass steam crawler with a spiral drill in a timbered mine): "When the mines are there should be a button to enter the mine. This should be a different area separate of above ground. Add this vehicle to the game and add a gameplay feature where you can use this to mine coal, iron ore etc." Answers: dig your own tunnels; "you sell it and it gets added to the stock"; Store, simple (no fuel); "do the drill first now".
- **The drill** (`RVMesh.minedrill()`, `RVMesh.drillbit()`, `RVMesh.DRILL` in `js/roadveh.js`, real size, metres): plated crawler tracks round a toothed sprocket and an idler, road
  wheels, riveted frames and guards; a horizontal riveted boiler with bands, smokebox door bolts, a steam dome, whistle, the copper chimney with bands; a big pressure
  gauge (left) and a small one (right); pipes with valves; five cage lanterns (glowing); a glazed brass cab with a riveted roof, the driver with cap, levers, a gauge;
  the big riveted drum with collar rings and straps, a gear wheel on the right; the drill bit (separate, spins): five steps with three spiral flutes and a point.
  Store item `drill` (€400 000, Store preview).
- **Entering** (`js/mine.js`, `Mine`): near a mine you own (camera target within 650 m, not flying, not the map) the button **⛏ Enter the <village> mine**
  (`#mineBtn`, `Mine.tick`). Without the drill it opens the Store. Inside, `Mine.on` replaces `R.frame` in the loop (`bench.js`); the surface keeps running; all
  other UI is hidden (`body.inmine`), the mine UI `#mineUI`: ⬆ Leave the mine, 📷 Camera (behind / cab), ⬆ Slope up, ⬇ Slope down, the HUD, a stick. Drag turns
  the camera, wheel/pinch zooms; keys WASD/arrows, R/F slope, C camera, Esc leave; controller: LS steer, RT forward, LT back, LB/RB slope, B camera, Y leave.
- **The rock** (per mine, 128 × 48 × 128 m, 1 m lattice, Uint8 density, ≥128 rock): surface nets per 16 m chunk (`meshChunk`, normals from the density gradient), only
  chunks with air are meshed, dug chunks remeshed (`dirty`). Materials lazily (`matAt`, 255 = not yet): seams per column (`makeMat`: coal at FLOOR+2.2 (cuts the
  gallery walls), −8, −17 (and −12.5 in a coal mine, all ×1.6 thick there)); iron ore blobs (3D noise, more with depth, more in an iron mine); thin veins of the
  mine's own ore (gold/silver/diamond) below FLOOR−4. Rock colour by height (sandstone, shale, granite), coal black and glossy, iron rust, ore glinting (shader).
- **Digging** (`carve`): a horseshoe slab (±2 m, walls 2.6 m, arch r 2 → 4.6 m high) 1.4 m deep at the drill tip along the heading and the chosen slope (10° steps
  to ±30°); pushing into rock spins the drill and the machine creeps at 2 km/h (8.6 km/h in open tunnel); it turns on about a 7 m radius (a slow pivot when
  stopped) if its corners stay clear of rock; it settles on the floor under its middle and pitches with the floor under its ends. Timber sets every 3 m behind it in
  fresh tunnel, a lantern on every third. Sparks, rock bits and dust at the drill, steam from the chimney (point particles).
- **Ore**: each m³ of coal/iron gives 0.35 unit, the mine's ore 0.12; every whole unit is sold at once (coal €22, iron €34, gold €240, silver €150, diamond €420) and
  added to the Goods stock of the mine's station (cap 150), or counted in `m.dug` when it has none. "You struck a coal seam!" toasts. HUD: depth, speed, slope, what is
  being drilled, totals and money.
- **Light**: lanterns (the drill's five, the nine nearest hung ones, flickering), the drill's headlamp cone, daylight at the gallery mouth; dark fog.
- **Saving** (`fleet.mines`): per mine key the rock as 16 levels run-length coded, the dug frames and lanterns, the drill's place, the totals (a 100 m tunnel ≈ 18 kB).
- Tests (headless, seed 4242, the coal mine forced owned): button → enter (≈5.6 s in the slow headless browser), drive and drill 90 m, slope −20°, a curving tunnel,
  chase/cab views, leave; store preview; smoke test.
- Not done yet (next step as agreed): fuel/pressure, carts and a loading bay, sound, the mine's own surface entrance building animating; tunnels do not reach the surface.

### Earlier (4.62.0, 22 Nov) — user: "Trains driving over worn tracks should produce progressively more sparks on the rail while driving. When tapped it should also show a message: 'warning track health x percent'; when that message is tapped, explain what he needs to do to maintain the tracks and the consequences. The cab of the Unimog is still floating, fill up that space. Further increase the detail of the Unimog; the cab is still not like the pictures. Add a chance of realistic bioluminescent algae in the sea in the summer." Answers: tap = "only the track"; algae = "1 in 4 nights".
- **Sparks** (`Upkeep.sparks(tr,dt)`, called from `Trains.step`): from 25 % wear, at the wheels of every vehicle over a worn piece, rate (0.15+0.85·w²)·(0.4+|v|/15)·110 /s per
  vehicle (max 8 a step), thrown back along the rail; particle type 8 (white-hot → orange, falling), size 0.09 m; only within 700 m of the camera.
- **Track health** (`Upkeep.tapTrack(sx,sy)` from the tap chain in `camera.js` after buses/trains, and from `Drive.tap` when nothing else was hit; only with Track wear on):
  the nearest piece within max(4 m, 1.2 % of the camera distance): a bubble "⚠ Warning: track health x %" (green ✔ over 80 %, amber, red ≤ 50 % / "⛔ Broken track")
  with the speed limit; tapping it opens `Upkeep.explain()`: what wears the track, the network's average health and broken pieces, the consequences (60/40/20 km/h,
  sparks, closed line), and the steps (buy the rail Unimog, level crossing, Rail wheels, Repair track, the automatic upgrade); "Open the Store" when none owned.
  CSS `#trackHp`, `#trackHelp`.
- **Unimog cab and body** (`umFront`): compared side by side with the photos (`cmp_*`): the bonnet sides now come down to 1.28 m along bonnet and cab, cut round the
  front wheel (arch top 1.44 m), with the step from bonnet width to cab width, a black flared lip and a dark wheel well; under the door the black step box with two
  treads; the cab's floor tub over the frame (no more see-through gap under the cab). Grille 1.27–1.67 m with the star at 1.5; bumper raised (0.88–1.28) with headlamps,
  white marker plates at its ends; indicators wrapping round the corners; door seams where the real door is (behind the A-pillar to the B-pillar), vent window bar,
  window rubbers, door crease; windscreen rubber; spot lamps bigger with chrome rims on the bonnet's rear corners; a rounded black air intake; bed lowered to 1.4 m.
- **Bioluminescent algae** (`js/bio.js`, `FS_WATER` `uBioP`,`uBio[8]`; setting Sky → "Glowing algae in the sea on some summer nights", on): a bloom on 1 in 4 summer
  days (hash of `Weather.days` and the seed; `Bio.force` for tests, 2 = the whole coast). Patches ~400 m (noise moved per day) in sea water up to 45 m deep. Night (from
  ~20:36, full 22:00–3:36): blue-green light in the shore foam and swash (pulsing as waves break), whitecaps/crests, round pin-prick sparkles, and the disturbances
  `Bio.update` gathers within 900 m: boat bow waves and wakes (a moored boat a faint glow), colliers, surfacing whales, dolphins, jumping fish, a seaplane on the water.
  By day: rust-brown streaks in the patches (a red tide).
- Tests (headless): side-by-side photo comparisons; worn line at night with a train (sparks), tap bubble and help panel; bloom at a beach and the harbour at night, by day.
  Smoke test passed.
- Not done / to watch: the sparks give no light on the ground; the bloom only on sea-level water (not lakes); the Unimog is still low-poly next to the photos.

### Earlier (4.61.0, 22 Nov) — user (with 12 photos): "The proportions of the front are way off. Look at these reference pictures and make it EXACTLY like this. Make a separate version that can extend the railway wheels to drive over rails for maintenance as a separate vehicle. The maintenance vehicle should have an excavator on the back and should repair the tracks. Also introduce track wear and maintenance but turn it off by default." Answers: worn track = "limits + breakdowns"; the rail Unimog: "First you drive it to the right track itself and then click repair. The Unimog will then maintain the entire track by using the excavator to renew the ballast and also shows sparks of welding. It will do the entire track until it's done unless canceled. Later an upgrade in the store will allow the Unimog to automatically maintain the track"; look "orange, excavator arm"; road Unimog = "BD-ZT-26 + mesh guard".
- **Unimog rebuilt** (`js/roadveh.js` `UM`, `umFront()`, `unimog()`): proportions from the photos (424/U1000): grille face 1.0 m ahead of the front axle
  (`FR` 2.42), windscreen base just behind it (`C0` 1.38), bonnet almost flat (1.92 → 1.80 m), a tall black ribbed grille 1.12–1.66 m with the star ring at
  the top, a square cab from 1.38 m (door bottom above the wheels) to 2.78 m, door seams, side air intake on the bonnet, black bumper with square headlamps,
  implement plate, snorkel on the right, round spot lamps on the bonnet corners, tall mirrors; roof: rail with chrome horns and a beacon in front, work
  lamps and a beacon behind. From the restored one: the orange **mesh guard** over the headboard, side step and toolbox. Lettering moved onto the doors.
- **Rail maintenance Unimog** (type `unirail`, `RV.unirail`, `RVMesh.unirail()`; moving parts `railGear`, `bhSwing`/`bhBoom`/`bhStick`/`bhBucket` drawn by
  `RoadVeh.drawRail`; lettering BAANONDERHOUD): same front, flat chequer-plate deck with welding bottles and hydraulic tank, the operator's seat under a roof
  frame, backhoe on a swing post at the back with stabiliser legs, red/white stripes, flanged guide wheels front and back at the gauge (they lower).
  Store (€260 000, can buy more): delivered on the road by the level crossing nearest the camera. **Driving** it: over a level crossing or along track lying
  level with the ground (rail top within 1.3 m of the ground, not on a bridge/in a tunnel, within 2.5 m and 25°) the button **⬇ Rail wheels** lowers them
  (2 s, it slides onto the track); then the stick runs it forward/back on the rails (25 km/h), **⬆ Road wheels** lifts it off where the ground is level.
  **🔧 Repair track**: a job over every piece joined to the one it stands on (`Net.reachSegs`): Dijkstra over (piece, direction) with dead-end reversals and
  branch→trunk→other branch, nearest piece first; it travels at 25 km/h and works at 8 km/h; the backhoe swings out to the side and digs (21 s a side),
  ballast dust, welding sparks (particle type 8) at the rail ahead; the wear falls behind it and a finished piece is as new. Ends with a message, or
  **✖ Stop repair** (also in its panel). Trains stop short of it (`Upkeep.trainCheck`: `tr.redAt`, auto `vCap`, status "Waiting: track works ahead"); if a
  train waits for it 8 s it lifts off beside the track (3.6 m) and comes back when no train is near; a train parked on its way: after 25 s it goes round and
  puts down beyond; the pieces under that train are skipped (left worn) and named at the end. Saved with the vehicle (`u`: place, on rails, job).
  **Automatic track maintenance** (store upgrade €150 000, shown after the rail Unimog): an idle rail Unimog on the rails, not driven, checks every 20 s and
  starts a job over the pieces of its line with wear ≥ 0.35.
- **Track wear** (`js/upkeep.js`; Settings → Trains: **Track wear** off by default, **how fast** ×0.25–5): `s.wear` 0..1 per piece (saved with the track).
  Trains wear the pieces under their head and tail (a pass of a 150 t train ≈ 0.004 × rate) and it ages slowly (≈0.1 a game day). Limits: from 0.5 60 km/h,
  0.7 40, 0.85 20 (on the pieces under the train; ahead it brakes down to them); at 1 the piece breaks (`s.broken`, toast): no train enters it ("Line closed:
  broken track ahead"); a train on it may leave. Look: the wear rides in the track mesh material (ballast 0 + w·0.4, rails 2 + w·0.4; `FS_TRACK`: dirty,
  weedy ballast, rusty rails); the mesh is rebuilt when a piece crosses a tenth (at most every 4 s).
- Tests (headless): road Unimog from four sides; rail Unimog folded, on the rails, working (arm out, sparks); worn vs repaired track; logic: a train limited and
  stopped before a broken piece, rail wheels down, a two-piece job (one broken) done, a parked train (aside, round it, skipped piece), a train meeting it
  (stops, Unimog aside), automatic start after ~26 s on a worn piece, save/load on the rails with the job; the drive buttons clicked in order. Smoke test passed.
- Not done / to watch: no road routing for the automatic mode (it only works on the line it stands on); trains do not re-route round broken track; a
  manual train that made an emergency stop for it keeps its brake on (as at red signals); the Unimog's "exact" front is still the shared low-poly style.

### Earlier (4.60.0, 22 Nov) — user (with 5 photos of Unimogs): "Add the Mercedes Unimog and use the reference pictures. Also add more variety in trees. Add big oaks and different kinds of bushes and actual tall grass which responds to you driving through it. Scale the detail with quality levels and zoom levels." Answers: Unimog drivable off-road (bought in the store like lorries, carries goods); orange municipal livery only; tall grass in clearings/woodland edges, field edges/verges, meadows/pastures; trees "wide variety".
- **Unimog** (`js/roadveh.js` `RVMesh.unimog()`, `uwheel()`; spec `RV.unimog`, `off:true`): from the orange BD-ZT-26 photo: sloping bonnet, black grille with the star ring,
  portal axles, rounded cab with door seams and a driver in hi-vis, snorkel on the right, spot lamps, mirrors on arms, roof rack with amber beacons, work lamps
  and chrome horns, black flared arches and mud flaps, ribbed tipper bed with red/yellow chevron boards, front implement plate, wide lugged tyres on black rims.
  "GEMEENTE" + the town on the doors. Store item (`js/fleet.js`, €220 000) unlocks it; then the lorry draft offers Blitz or Unimog (`b.type='unimog'`, a goods
  vehicle: `Buses.restore` keeps the type). Driving (`driveStep`, `S.off`): ~80 km/h on the road, ~60 off it (lorry: 12), little off-road drag, climbs (slope ×0.4).
- **Tree and bush species** (`js/meshes.js` `VEG_SP`/`VEG_CLASS`, `treeMeshes()` sets 5–15; `js/gen.js` `diversifyVeg(T)`): oak, beech, lime, horse chestnut (candles in
  spring), willow (weeping, by water), poplar (columns); bushes hawthorn (blossom, red haws), elder (white heads), bramble, broom (yellow), holly (red berries).
  The generator's random sequence is untouched (no tree moved): `diversifyVeg` runs in `R.uploadVeg` once per world (only when there are 5 sets, so also on
  old saves) and re-sorts the broadleaves and bushes by place (a 260 m / 150 m patch has a leading species, so woods read as beech woods, oak woods) and by
  a hash of each position; then it adds big solitary oaks (17–26 m) in the open, one per 160 m square where it fits: not water/sea, not steep (≤8 m over 12 m),
  not in forest (≤2 trees in 90 m), not in villages, fields, roads, track, paths. Set 16 is now the rocks; `drawVeg`/`updateVegLists` use `VEG_CLASS[t]`.
  Seed 4242 (mostly sea, steep): 5 solitary oaks; a flatter map gets many more. Broom stays rare (needs dry ground).
- **Tall grass** (`js/grass.js`, new; drawn with `R.pObj`, `uKind` 23 in `VS_OBJ`/`FS_OBJ`): tufts of 12 bent blades with seed heads (6 blades far), 0.5–1.1 m.
  16 m tiles round the camera, each made once from a hash (same tufts every time, cached, ≤40 new tiles a frame). `Grass.dens()`: meadow patches in open land,
  verges next to roads/track/fields/plots, woodland edges (forest map 0.02–0.75), pastures (fields with `crop===2`, patchy); none on water, roads, track, crop
  fields, plots, slopes > 0.85, near the tree line. Detail: setting **Tall grass** (Quality tab, presets low 1 / medium 2 / high 3; touch default Low): radius
  48/80/125 m, share 0.4/0.65/1, thinned towards the edge; zooming in (narrow field of view) draws farther (×≤2.5); nothing when the camera is higher than the radius.
  The shader fades tufts by size at 70–100 % of the radius (no ring), shortens them in winter and under snow, sways them in the wind.
  **Interaction:** `uGrassT` (TU 23), 1024² RGBA8, 0.5 m a texel, repeating every 512 m (radius ≤ 240 m, so no aliasing): RG = push direction (strength = length),
  BA = time ×10. `Grass.update(dt)` (frame loop, `bench.js`) stamps road vehicles near the camera (body + 0.3 m, blades pushed forward and out to the sides) and
  an aircraft rolling on the ground; a texel pressed < 2.5 s ago keeps its time. The tufts lie down (1.4 rad) over 0.3 s, show their pale side (brighter), and get up
  over 3–26 s. A hovering helicopter below 28 m blows the grass outward (`uGrassW`, live).
- Tests (headless, seed 4242): species counts and showroom pictures; grass at a meadow, field edge, village (none on roads/plots), seasons; a Unimog pressing a
  trail that recovers; off-road driving to ~60 km/h. Pictures in `checks/4.60-*.png`.
- Not done / to watch: grass cost on phones (Low is the touch default: ~48 m); deer and people do not press grass; grass is not drawn in the shadow map (it
  receives shadows); the winter look of the grass in a live season change was not judged (the season blends slowly).

### Earlier (4.59.0, 22 Nov) — user: winch with controller, stars/clouds shake flying, wing-cam texture, "two water glitches still not fixed" (white dashed lines near the camera; a yellow square = seeing through the surface to the sandy bottom), more wildlife and whales
- **The water glitches: the camera, not the water.** Reproduced headlessly (4 km peaks, seed 4242, a low camera near the sea). Two causes:
  1. **The near plane** grew with height over the *ground* (`agl*0.12`): over the sea that is the sea floor 40 m down, so a camera a few
     metres over the water had a ~5 m near plane and cut the water away close by: the floor showed through a block at the bottom of the
     screen (the "yellow square"), the cut edge on the waves read as bright broken lines. Now the height is over the water surface
     (Sea.surf for the sea, sampleWater for lakes/rivers).
  2. **The camera went under the swell**: the ground rule kept it 1.5 m over the sea *floor* only; a crest higher than the camera put it
     under the surface (the water mesh is not drawn from below: the whole view showed the sandy floor). Now non-cab cameras stay 2.6 m over
     Sea.surf (1.2 m without swell). Cab views (cockpits, the boat's bridge) ride their craft and are left alone.
  Also fixed on the way: the water texture's map-rim column holds a level of −29.5 (dryWater writes H−3 where the rim's flag is 0), so the
  chunk vertices next to the rim averaged it in and the surface sagged into a trench along the edge (`wl()` in VS_WATER and the patch's
  texel loop now read the rim as sea level on sea maps); the chunk/near-patch split now uses one per-pixel test (`lakeAt(vP)` in FS_WATER,
  from the water texture) instead of each mesh's own interpolated weight; the open-sea rings get a skirt and no sideways displacement at
  their edges. New debug view: Settings › Experimental › Water debug view › "Water pieces" (chunks red, near patch green, rings blue).
  The 4.57.1 foam fix stays (that dashed line was real too). checks/water59_*.png.
- **Winch with a controller**: the winch itself worked (D-pad ▼/▲ held: tested with a fake gamepad, 4.5 m in 1.5 s), but (a) the cable
  only pays out once the door is open (2.2 s) and the door closed again if ▼ was let go — now one press latches it open (`Rescue.doorL`,
  closed by ▲ with the hook up); (b) the mission board stayed open after Accept, which kept the controller in menu mode (D-pad moving the
  highlight) — accepting while flying now closes it, with a toast how to lower the hook; (c) the catch needed the hook within 1.8 m: now
  3.2 m (2.6 m vertically); (d) once a person is hooked the winch reels in by itself. Tested: tap, hold 10 s → hiker hooked 20 m below,
  reeled in, aboard 1, board hidden.
- **Stars and clouds shook when flying**: the camera's matrices were Float32Arrays all the way; the view-projection (near 0.2 m, far 72 km,
  camera tens of km out) was inverted from its rounded single-precision copy, and the sky, clouds, mist and god-ray mask rebuild their rays
  from that inverse at the far plane minus the camera position. Now view, projection and their product are built in doubles (M4.mul/
  persp/lookAt/inv take an optional array type), and those four passes get `cam.invVPr` = the inverse of projection × rotation only (no
  translation): their shaders take a.xyz/a.w as the direction directly. Night and day skies checked (no change visible in a still frame).
- **Wing-camera texture glitch**: no depth of field any more in the wing, cockpit and front views (it was ×0.25): the plane spans 1–12 m
  from the camera there and its near parts got the half-resolution blur. Not reproduced for certain headlessly (the software renderer is
  too coarse): ask for a screenshot if it remains.
- **Wildlife**: per type groups now scale with the whole area (the factor was capped at 10: a 32 km world had a 13 km world's animals),
  bigger base counts (deer 14, boar 8, fox 10, rabbit 16 groups per 16 km² at 1×; slider default 2×), cap 500 groups per type, allowed
  from 70 m outside a village (was 140), a third of the deer at field edges. 8 km test: 506 deer, 245 boar, 80 foxes, 398 rabbits (was ~220
  deer). **Sea life** by deep-sea area: a whale per ~3 km² (8…120), a dolphin pod per 6 (5…60), a fish school per 2 (10…120); 8 km: 15
  whales, 8 pods, 23 schools (was 6/4/8 everywhere).

### Earlier (4.58.0, 21 Nov) — six user items (wrecks "mixed, and they hold fish"; harbours: "can't buy one anywhere")
- **Wrecks** (new buildings/wrecks.js + js/wrecks.js `Wrecks`): wreckSail (wooden ship, ribs, planking, fallen mast, cannon,
  anchor, ~4.9k tris), wreckSteam (riveted steamer broken amidships, boiler, funnel, ~2.5k), wreckTrawl (small fishing boat, laid on
  its side by the instance roll, ~0.7k). One per 2 km square that is ≥ 6/16 sea (≈ one per 4 km² of sea), own rng `seed*911+5`.
  Spot: shallow first (5–13 m: scanned on a 50 m grid; the water only shows the floor that deep — at 40 m they were invisible),
  else 6–70 m; flat, not near quays (350 m) or harbour sites (400 m). Kit types (static) with pitch/roll: the static kit packing now
  passes `h.pr` (Fish.pk) like the dynamic ones. Each wreck is a fishing ground appended to Fish.G (`wreck:true`, r 70, price ×1.3,
  `h:null` so the AI boats ignore them; saved ground indices unchanged). Wrecks.init runs from Fish.init.
- **Boat compass**: Fish.marks gives only the 4 nearest grounds, 3 nearest harbours, 2 nearest wrecks (⚓︎ gold). Compass.tick (all
  vehicles) now drops a marker that would overlap a nearer one (27 px), one per side off the tape; the destination always shows.
- **Water inside the boat**: FS_WATER discards water inside the waterline plan of the 4 nearest fishing boats (`uHole[4]` = x, z,
  cos/sin heading; `uHoleS` = 6.0 aft / 5.4 fwd, 1.75 half beam; square stern, rounded bow), set in R.waterU from R.boatHoles (once
  per frame, the driven boat first). Tested with the boat pinned 0.7 m low, pitched 0.12: without it the sea floods the aft deck; with
  it the deck is dry. The colliers are not included (their deck is high).
- **No mines on the 32 km map**: a fresh 32 km world (seed 4242) has 19 mines on 64 villages, so generation works. Most likely the
  stored world file was older (the world file is reused while the world settings match); WorldFile.FMT 2 (4.57) already forces one
  regeneration. Also: unbought mine sites now show on the map (grey ⛏️ "lode · buy the mine in <village>", legend "Mine site").
- **Coal & ore harbours not offered**: Port.find rejected almost every coastal town on the berth rule (4.5 m deep right at the quay;
  test world: 5517 rejections, 1 site for 8 towns). Now the berth needs water (≥ 0.6 m; ≥ 2 m further out) and open sea at the
  anchorage (60, −70) or (60, −110); building **dredges** the berth to 8 m (`Port.dredge`: x 25…95, y −1…−55, blended 15 m, only cells
  already under water). Search covers every village (was only fishing-harbour towns). Result: 8/8 and 15/16 towns get a site.
  Found on the way: **track changes erased earthworks** — App.trackChanged rebuilds the heights from the bare land in the changed
  region, which undid harbour levelling/dredging and airstrip grading (helipads too) near new track. New `App.reEarth(rc)` re-applies
  Air.grade and `Port.earth` (levelling + dredge, split out of build) for those in the region; a harbour is marked built before its
  own tracks are laid so they count. Owned harbours in old saves may get a different site (the search changed): none could be bought.
- **Pad A**: it dispatched at the 3D canvas centre while the crosshair is the window centre, and only to the canvas. Now Pad.ptr
  targets document.elementFromPoint at the crosshair (labels, buttons, map overlay, or the canvas), and sends a click on release to
  non-canvas elements. Tested: a 40 px element at the centre got pointerdown and click; the canvas got the tap at (450, 250).
- checks/wreck58.png (a steamer in 6 m of water), checks/boat58_water.png (with / without / with the cut).

### Earlier (4.57.1, 21 Nov) — step 9 part 2: the sea seam, and stations / quays / helipads on slopes
- **The dashed bright line on the sea: found and fixed.** It was shoreline foam drawn out at sea. The water shader refines the depth near
  the camera (< 400 m) from the depth buffer, but only where it agrees with the smooth terrain depth (`abs(db-depthT)<1+0.6·depthT`):
  an on/off switch, so along a sea-floor contour the depth jumped; `dsl` (bottom slope = screen derivative of depth) spiked there, so
  `dsh = depth/dsl` ("metres to the waterline") went near 0 and the foam term drew white dashes. Fix (FS_WATER): the refinement fades in
  by agreement (`ag = 1−smoothstep(1+0.6·d, 2+1.2·d, |db−depthT|)`), and `dsl` comes from `depthT` only. Reproduced headlessly
  (4 km peaks, seed 4242, 18:48, camera 4 m over the sea at x 1400 looking west into the sun): the line was there with the near 3D
  patch off and with one chunk LOD everywhere (so not those); gone after. Foam debug view (P.dbgWater 3) shows no foam at sea; shore
  shading unchanged. checks/seam571_before_after.png. (The earlier "1.4 km out" estimate was wrong: it is near the camera.)
- **Fishing quays** (Coast.init): a quay's ray could start out at sea, so three of seven quays in the test world stood in 3–6 m of water
  with no land behind. Now a candidate needs land 8 m behind the first sea point, and the root (local x −6) slides inland as far as
  the ground stays below sea+1.3 (≤ 14 m) so it meets the bank. Roots now sit 0.5–1 m under the deck. A village with no such shore
  gets no fishing harbour (test world: 6 instead of 7). Saved fishing boats: Fish.apply already drops the saved state when the
  harbour count differs (boats start moored).
- **Helipads** (Air.grade + Rescue.pad): the pad stood at a fixed spot (u −200, w −52) whose ground the runway grading may fill only
  6 m, so on steep side slopes it floated (test: 6 m and 28 m). Now grade() tries u −200…200 (w −52), takes the spot needing the
  least earthwork (slight preference for −200), stores `s.padU`, and levels a disc under it (r 13, blended out over 12 m more).
  Re-graded on load too, so existing pads move to their best spot. All six test pads now within 0.25 m (edge ≤ 1.8 m).
- **Stations on slopes**: measured 4 stations on 0.18 and 0.38 cross-slopes, both building sides: the bench is level (ground ~1 m below
  platform level across −12…+16 m) and the pictures look right. One real fault: a brook ran through the station yard → streams are
  now also cut at station yards (`R.stationRects`: ±(half+6) along, 18 m either side; not harbour stations) and at helipad discs
  (r 24), like at runways. `App.trackChanged` rebuilds the streams when the station list changes (signature of id/seg/t/len).
  checks/slope571_station.png, checks/slope571_quays_pads.png.
- Lighthouses measured fine. Not done: a committed tools/tour.js (the test scripts stay in the scratchpad).

### Earlier (4.57.0, 21 Nov) — processing factories (user: "Victorian set"; "tapping a mine shows where its ore goes"; "sometimes on another island")
- New buildings/factories.js (kit models, ground y 0, plot x ±24, z ±18; `KIT.FACT={hx:24,hz:18,slots:34}`): factGas (retort house,
  two gasholders in guide frames, purifier house, coal store, square chimney), factIron (blast furnace with lift tower, three riveted
  stoves, casting house, blowing-engine house, round chimney, bins, slag tip), factMint (classical stone, portico, flag, bullion yard),
  factDiamond (brick workshop, north-light cutting shop, chimneys, yard). 58–84k triangles at LOD 0. In KIT_TYPES (not KIT_DYN).
- `FACTORY` (core.js; not `FACTS`, that name is facts.js's list) = what each takes: gas ← coal; iron ← iron + coal; mint ← gold +
  silver; diamond ← diamonds. `FACT_BONUS` 1.6: ore delivered at a factory's own station pays 1.6× (Goods.deliver), and stamps
  `f.lastT` (chimneys smoke thick and dark for 15 min of game time, a thin wisp otherwise: Life.FACT_SMOKE points per type).
- World gen: `Life.placeFactories` right after the sawmills (own rng `seed*4409+71`, so nothing earlier moves). Counts by villages
  (gas nv/10, iron nv/14, mint nv/25, diamond nv/30, at least 1 each), interleaved, one per village, preferring big villages away from
  the same type. Site 120–500 m out: dry, off roads/tracks (also a saved game's own track: Track.segs sampled), ≤ 8 m fall, clear of
  houses/fields/industries/castles/farms, and **inland** (no sea within 220 m, then 110 m as a second pass: the shore is for the
  harbours; the first try blocked the only harbour site of the test world). Plot levelled (levelPlot 24×18, margin 10), trees cleared
  r 48, a lane to the village. Houses keep 62 m off (fitsRect), track building refuses r 26, harbour sites keep 45 m off.
- Stations: kind 'factory' in Life.inds()/indLabel/indIcon/sawSlots (two slots: k1 (0, +34), k2 (0, −34), along the plot's x;
  marked by `m.fact`, because 'iron' is both an ORE and a FACTORY key), Crane.ind, stInfo cargo, Net.destOf/arrived/stop rules,
  station grading width 12, the goods platform mesh (veh[10]). `Goods.factOf(k)/factTakes(k,t)`; accepts() says yes first for ore
  at a factory station (bulk coal/iron included). Bus stops can't take ore (lorries carry only mail/produce/grain/wood).
- Harbour (PortCoal) generalised to every ORE type: stock and the new **import stock `c.imp`** are objects by type; the shiploader
  pours proportionally; colliers carry any type (`Ships.load` sums). A collier unloading at a harbour pays the sea leg as before and
  puts the cargo into that harbour's `imp` (≤ 600 per type). **Gantry filling**: with nothing to unload, it fills hoppers in reach
  (`fillWork`/`canFill`: type in imp ≥ 1, not full, some factory takes it, not emptied on this visit `c.unl`, not carrying another
  origin's load) — phases fdown/fbite/fup/fout/fdrop/fopen/fup2, 4 units a grab, origin = the staithe (`w.from=key`, so `work()` never
  unloads it again and the factory pays by distance from the staithe). headOff stops the front-most hopper that needs work at x 28,
  draw-up brings later ones in (needs()). Tested: 50 imported → 20/20/10 in three empties, the loaded one emptied, train left.
- Save: villages[].pc is now {s: stock, m: import, h}; old {c,i,h} still read. Ship cargo saved as {type: t}. WorldFile.FMT 2 (the
  world file holds Life's generated state: old files regenerate once; importing an old file takes its settings and regenerates).
- Mine panel (IndUI.info): "Where it goes" — factories that take the ore, towns with a bank (gold/silver/diamonds), with km and the
  1.6× note; on another island (Coast.isleAt: land components from Coast.init, 0 on land worlds) it spells out harbour → collier →
  train. "🗺️ Show on the map" opens the map with `MapView.focus`: gold lines to factories/banks (dashed across the sea), blue to
  harbours, pulsing rings, a note at the top; cleared on close. Exploration: only places already seen. Factory panel explains what it
  takes/makes and the import route. Map legend: Factory (#e2794f), 🏭 icons.
- Checks (checks/): fac57_four.png (the four in a world), fac57_panel.png, fac57_map.png. Not verified on the phone: load time with
  four more kit models in the worker, smoke cost, the whole chain played by hand.

### Earlier (4.56.0, 21 Nov) — harbour step 4b part 2: colliers you run (user: "player-run like buses")
- New js/ships.js (`Ships`, `SHIP`: price €150,000, 400 t, 6.5 m/s, sea rate 40 per t·km): bought from a store card ("Collier",
  outside Store.ITEMS: no 3D preview, ⚓🚢 header; "Your colliers (n)" opens the panel). The panel (#shipPanel): pick a ship, tap
  built harbours to add/remove them in route order (≥ 2 to sail), show her, sell (half back).
- Sea paths: `Ships.sea()` grid of 64 m cells open where the middle and 4 points 40 m out are ≥ 6 m deep (inside the map); `path(a,b)`
  A* (8-neighbour, no corner cutting, binary heap) between the cells nearest the harbours' anchorages (local (60, −70)), then
  string-pulled by line of sight; cached per pair (cleared with the grid).
- States: sail (follow the path, 0.05 rad/s turn, slowing on the last leg) → wait (anchor; one ship per berth) → in (90 s sideways
  onto the berth at local (60, −6.5), bow west) → berth: first unload what she brought (2 t/s; sold there, paid by the distance from
  where it was loaded: until the factories take it) then load: PortCoal's shiploader pours into `Ships.at(s)` (the berthed, loading
  ship); she leaves when full or after 45 s with no stock → out (90 s back to the anchorage) → next leg.
- `Ships.ride`: heave/pitch/roll from Sea.surf at bow/stern/sides, smoothed (0.6/s). Drawn as portShip kit instances via
  Port.dynPut → Ships.dynPut (rot = heading, pitch/roll packed: model bow is +x, so pk(−roll, pitch)). The harbour no longer has a
  permanent collier at its berth. Map: dashed sea routes and ship dots (`Ships.mapDraw`). Saved in fleet.ships.
- Test (scratch shipT.js, 8 km seeds 777 and 39536, 3 harbour sites): 500 t stock → loads 400, sails 4-6 km, berths, sells, returns
  for the rest.

### Earlier (4.55.0, 21 Nov) — harbour step 4b part 1: trains feeding the coal siding (user chose: unload on the siding, wagon by wagon;
colliers player-run like buses (part 2); Victorian factory set next; then step 9, the CL-415 cockpit, performance)
- The coal siding is now 116 m (x 0..116, buffer at 117; older harbours' 56 m siding is lengthened in place: `Port.extendSiding`, the
  east node moved). The two yard warehouses (portWareA) moved inland to y 37 / 37.5 to clear it.
- A goods stop on it: the "<town> Coal Staithe" (`Port.freightSt`, st.portFreight, port key; t 66, len 100). It is a cargo stop
  (network.js / life.js treat portFreight like mine/sawmill/farm stops: passenger trains pass; no station mesh). Life.stop skips the
  generic goods exchange there (Goods.trainStop repacked each cargo into the front wagons: it moved coal out of the gantry's reach).
  Goods.accepts is now false for coal and iron everywhere: only the gantry delivers them, via Goods.deliver(..., force).
- The gantry travels: portGantry is KIT_DYN on wheeled bogies; the receiving hopper and the gantry's rails (y 11 and 29, x 5..41, with
  buffers) are the static portHopper. Its reach along the siding is x 8..34 (east of that it would hit the shiploader's legs).
- `PortCoal` works on real trains (Crane.update calls `PortCoal.holds(hold)`; Crane.what 'harbour'): the train stopped at the staithe
  (PortCoal.train: bulk hoppers by pose, site-local x) is held while a reachable hopper has ore; the cycle idle → out (gantry to the
  hopper 1.8 m/s, crab over the siding 2.2 m/s) → down → bite (≤ 4 units) → up → back over the receiving hopper → open (paid by
  distance from the mine like any delivery, added to Ledger, the unit goes into the harbour stock, max 600). Crane.stopAt → 
  `PortCoal.stopAt`: the head stops so the first loaded hopper stands at x 28 (≤ x 114); with nothing in reach but loaded hoppers
  further back the train draws up (`PortCoal.drawUp` sets tr.grainMove, the farm's mechanism) and stays held meanwhile.
- Stock runs the belt (coal lumps only while running) and the shiploader pours 1.2 units/s into the moored collier's holds
  (c.hold, cap PORT.shipCap 400). Saved per harbour town (villages[i].pc {c,i,h} → v.portCoal → PortCoal.st).
- Test (scratch staithe.js: an 80 m approach laid west, loco + 4 full coal hoppers on auto, logic stepped without rendering): stops
  with hoppers 1-2 under the gantry, empties them, draws up 25 m, empties 3-4, departs empty and reverses out: 80 units, €22,500.
- Next: part 2, the colliers (store, routes like buses, sea paths, loading here / unloading at the destination harbour).

### Earlier (4.54.1, 21 Nov) — the boats' hanging gear has physics (user: "loose lines, hanging stuff, the two hanging balls: inertia")
- Split out of the hulls into kit models that hang from their origin along −y: fishHangW (outrigger wire, pulley, stabiliser weight;
  2.3 m), fishHangB (gantry block on its wire; 0.8 m), fishTyre (rope and tyre fender; 0.78 m). Pivots: KIT.FISH_HANG (model frame,
  with rope length, damping, and side for tyres). All KIT_DYN.
- `Fish.hang(b,dt)`: Verlet point mass on a rigid rope per item, pivot = Fish.bp of the model point, moved linearly through the frame
  in 16 ms steps; damping acts on the motion relative to the pivot (0.25 / 0.35 / 1.6 per s) plus slight air drag (0.04 per s) on the
  absolute motion (damping on world velocity acted like a gale: tyres stood out 0.6-0.8 rad at speed); tyres are held 0.12 m outside
  the topsides with an inelastic contact (the push also moves xp, else it pumped them up to 1.5 rad); reset only when the mass is
  1.6 rope lengths from its last pivot. Within 700 m of the camera. `Fish.hangPut` puts each at its pivot, pitch = asin(−dz),
  roll = atan2(dx, −dy) of the rope direction in the boat's yaw frame.
- Pitch/roll packing widened to ±1.2 rad (`Fish.pk`, VS_KIT decode). Hard full-speed turn test (100 ms frames): weights ≤ 0.51 rad,
  blocks ≤ 0.8, tyres 0.12-0.32, all settling after.

### Earlier (4.54.0, 21 Nov) — the fishing boats (user, with three reference photos: "remodel the fishing boat, lights on/off, scale the compass,
the boat floats in the air or under water: real physics, engine/seagull/sea sounds without high pitches"; answers: mixed fleet, ~13 m, full
lights, buoyancy + wave forces)
- New buildings/fishboat.js: kit trawlers fishBoatA (weathered light blue under white, mat 11 rust), fishBoatB (clean navy, mat 0, white
  sheer stripe), fishBoatC (red under white); 13 m, bow −z, origin on the design waterline. Lofted hull (rows by height, raked stem,
  flare, transom, bilge), antifouling, boot top, rub rails, planked deck, bulwarks with stanchions, freeing ports and a capping rail;
  forward wheelhouse (windows: dark glass, frames, visor, roof rail, radar, searchlight, antennas, horn, life raft, nav light boards,
  exhaust, life rings), lattice ladder mast with crosstrees and back leg, outrigger booms in a V with stays and stabiliser weights,
  winch, net drum with green net, hold hatch, stern gantry with blocks, trawl doors on the quarters, fish boxes, buoys, drums, rope,
  bollards, tyres as fenders, bow pulpit, windlass, anchors. ~8-9k tris. fishBoatL: the lights alone (lit window interiors mat 2 over
  the dark glass, red/green side lights, masthead, stern, deck floodlights, gantry light; mat 3 glow).
- Pitch and roll for kit instances: VS_KIT decodes iB.y > 1.5 as 2 + pitchCode·2048 + rollCode (11 bits, −0.6..0.6 rad), applied
  before the yaw (pitch about model x: bow up +; roll about model z: starboard up +). Normal 0.5 elsewhere. Life.armInst puts o.pr.
- Boats are KIT_DYN kit instances from `Coast.dynPut` (rot = hd + π/2; fishBoatL added while `Fish.lightsOn(b)`); Coast.draw no longer
  draws boats (gulls and Fish's nets/fishermen stay). Coast.lights adds a floodlight (r 22 m) for the 3 nearest lit boats.
- `Sea.surf(x,z,t,out)`: the swell exactly as the water shader draws it (Gerstner: inverts the sideways shift in 3 steps, the depth
  fade, the 1.5-3 km camera fade); out = surface orbital velocity. The FFT wind waves (GPU only) are read back: `R.waveProbe`
  (render.js, after Waves.step) draws the hull points of up to 3 boats near the camera (`Fish.probePts`) through FS_WPROBE into a 32×1
  RGBA8 strip (16-bit packed height, the sea VS's waveD and depth fade) and reads it via a pixel-pack buffer + fence (no stall,
  1-2 frames late) into b.fft[i].
- `Fish.phys(b,dt,moored)` (BOATP): 10 hull points, each a saturating spring on its depth under swell + FFT (draft 1.2 m); heave /
  pitch / roll periods 2.8 / 2.6 / 4.6 s, damping 0.32 / 0.3 / 0.1; trim (bow up with speed), heel out in turns (0.03·yawRate·v),
  wave drift 0.55 × orbital velocity (not moored); 20 ms substeps; within 1.3 km of the camera. Test (4 km peaks, swell 3.5): hull
  within −5..+11 cm of the drawn surface at the middle. `Fish.bp(b,u,v,w)` = boat-frame point in the world (cameras, lights).
- Lights: 💡 button in the boat bar (b.lights; on by default when taken at night); AI boats light up when R.sun.night > 0.35.
- Bridge camera: just outside the wheelhouse front windows (the house is a solid block), moving with pitch and roll. Bow/stern
  distances for aground, nets and foam follow the 13 m hull (FISH.half 6.5).
- Compass: CSS size from the screen (height clamp(48px, min(7vh, 9vw), 96px), width clamp(240px, 52vw, 820px); landscape and flying
  variants), drawn in a 52 px frame scaled to the box at up to 3× pixel density.
- Sounds (`Sfx.sea`, from Fish.update): diesel chug (30-56 Hz sawtooth + sub, 140-400 Hz lowpass, pulsed at half the firing rate) for
  your boat or the nearest one under way within 240 m; the sea's wash (noise < 450 Hz, two slow swells) aboard or with the camera low
  near the sea; bow wash with speed (< 800 Hz); gulls (triangle 740-830 → ×0.68 Hz, 1.5 kHz lowpass, soft) near gulls by day.

### Earlier (4.53.1, 21 Nov) — zoomed-out panning, part 2 (user repeated: "mostly panning is unsmooth zoomed out; load detail after")
- The cached static shadow layer (land, wall, track, trees, buildings: R.shStFb) was redrawn whenever its snapped frustum moved (grid
  of a sixth of up to 1.5 km) or a nearby instance buffer was re-uploaded: zoomed out, 28 redraws in 40 panning frames (8 km test,
  scratch shpan.js). Now while `!Cam.calm(0.2)` the frame uses the frustum the layer was drawn with (R.shSt.vp, its texel size
  R.shSt.tex) and keeps the layer (`R.shHeld` short-circuits the "same" test; the look/season test still applies; not when the sun has
  moved: R.shSt.L). 0 redraws while panning, 1 after the view settles. Not in benchmark frames (R.benchStill).
- Life.kitInst0 re-picks building detail levels after max(4 m, 3 % of Cam.dist) of camera movement (was 4 m).

### Earlier (4.53.0, 21 Nov) — the user's batch with their 32 km save (seed 47784, peaks, landShare 0.97, bigMtnHeight 3000)
- **Map view is a painted 2D map** (user: "very slow and glitchy, can be simplified"). `MapView.paint()` paints T.N² once per world
  (per opening in exploration mode, unexplored land as mist): hill shading (light from the north-west), tint by height above the sea
  (green → upland → brown → rock, rock also on slopes > ~35°, snow above ~1.8-2.3 km), forests from T.data[k*4+3], roads from
  T.roadMask, water (sea below T.sea, lakes/rivers T.water[k*4+3]>0, level T.water[k*4]) by true depth (light 0 m → dark 60 m).
  `MapView.draw()` makes ONE affine world→screen mapping matched to the camera at the view centre (Cam.toScreen of the target and
  ±100 m along x and z) and uses it for the picture and every overlay (railways, routes, trains, places), so nothing drifts; earlier
  per-piece drawing showed seams. The main loop skips R.frame while the map is open (js/bench.js loop). `MapView.S` is that mapping.
- **Zoomed-out panning stutter** (user: "panning is really unsmooth when zoomed out ... load detail afterwards"). Measured on the
  user's world headless (scratch pan.js, CDP profiler): ~95 % of busy JS time while panning was texSubImage2D, frames up to 8.5 s:
  `R.updateRoadFine` rebuilt the 2048² fine road distance field over every road and uploaded it whenever the camera target moved
  600 m (zoomed out: almost every frame). Now: `Cam.calm(t)` (camera.js: the target's speed in view sizes per second < 0.06 for t s);
  the fine road field is rebuilt only when calm and Cam.dist < 2200, by a generator job (`R.roadFineGen`, ~4 ms a frame: roads in
  chunks, the water pass by 64 rows, the upload in 128-row bands) into a second texture (`F.back`) that is swapped in when complete.
  The 8 m ground window (Tiles.update) also waits for calm. Test helper: `R.benchFrame(t,'fin')` calls gl.finish after each pass.
- **Mountains** (user: "max height mountains look underwhelming; more detail with altitude"). Cause: in islands/peaks worlds
  coastShape multiplied all land, big mountains included, by 0.6 (the user's 3000 m → 1650 m peak measured). New hidden param
  `mtnGen` (def 2, legacy 1; saves without it load as 1, New game sets 2, so worlds with track keep their ground):
  peaks draw 80–100 % of the set height (same rng draws) capped at 1.6 × their base radius (no needles on small islands); the big
  mountains' share (BMh) is exempt from the 0.6; ridged crag noise (760 m base, 5 octaves) + fbm grows with height (nothing below
  ~450 m, ~±7 % of height on tops, max 240 m), added to BMh; rock mask from 1.1–2 km; thermal erosion lets rock stand steeper with
  height (talus + up to 22° from 700 to 2000 m); the 8 m tiles' relief is up to 3.2× rougher high up. 8 km test, seed 47784, 3000 m:
  highest point 2447 m above the sea (old shaping ~1650 m on the user's 32 km world).
- **Coal and iron mines** (same mine model): ORE.coal / ORE.iron (bulk:1). A quarter of the lodes become coal and a quarter iron by
  their own random stream (placements unchanged); an owned mine keeps its ore (save field `mt`; old saves: the old draw, m.oldType).
  `Goods.accepts(v,t,k)`: coal and iron only at a station with st.port in a town whose harbour is built. Their meshes come after
  the plane's: `R.oreIx[type]={load,stream,heap}` (gold/silver/diamond keep 22–30); R.planeMesh is sliced to the plane's parts.
  Goods tables, GOOD_IC, the village panel's "accepts" line and the mine texts know coal and iron. The harbour's gantry still runs
  its own loop (step 4b: real deliveries feed it).
- Harbour how-to (user asked): a harbour town with a site (Port.find; the user's world has six: Notendaal, Vinkeveld, Mosveld,
  Leeuwenrade, Paddeveld, Uilenburg) offers "Coal & ore harbour" in its village panel once it is a village (level 1) and 40
  passengers have travelled by train to or from it (€150,000 with money on).

### Earlier (4.52.0, 21 Nov) — harbour step 4a: the machinery and the collier at the houses' detail (user: "rivets, lattice detail and
painted machinery houses")
- Two new kit materials (buildings/kit.js MATS, both shaders): **25 riveted plate** (`K.M.rivet`: snap-head rivets 9.5 cm apart in rows
  4.5 cm in from every face edge, rivet columns across plate seams every 1.2 m on long faces, strake seams every 1 m on tall faces, a
  seam line, orange peel, per-plate tone, rust patches and streaks; all relief in the shader, so a girder face costs 2 triangles) and
  **26 corrugated iron** (`K.M.corr`: 7.6 cm waves across the wall / down the roof slope from world xz like brick 24, sheets 0.61 m,
  laps every 1.83 m, rust). Both are in the cavity-shading list.
- New buildings/harbourworks.js: `KIT.works(K, O)` writes models in the harbour's local frame (x, y inland, z up) relative to O
  (kit x = O.x − x, y = z, z = y − O.y; rot = heading + π). Toolkit: bx, ob (oriented box), bm, cy, qd, ic, flat bars, `lattice`
  (channel chords, verticals, double X lattice, gusset plates), `pgirder` (web, flanges, flange angles, stiffeners every 1.2 m),
  `tower` (laced column: corner angles, zigzag lacing on 4 faces, battens, cap and base plates with bolts), `rail` (handrail),
  `ladder` (with safety hoops), `window` (lit glass behind a painted frame with glazing bars and a sill), `door`, `house` (machinery
  house: timber sill, corrugated walls, cream corner flashings and eaves band, windows, door, corrugated roof along the long side with
  bargeboards, ridge roll, gutters, a louvred ventilator and a stove pipe).
- Models (tris LOD 0/0.5/1/2): portGantry 9k (laced legs on granite pedestals, plate girders with crab rails and end stops, lattice end
  girders, knee braces with gussets, tie rods with a turnbuckle, walkway and caged ladder; the riveted hopper with ribs, grate, coal,
  braced legs, feeder and tail pulley), portBelt 24k (lattice side trusses up the incline and along the quay, troughed and return
  idlers, the belt, walkway with rail, five braced trestle bents, the elevated head house, the tail steam-engine house with its
  chimney and drive shaft, the loader rails with buffers), portCrab 3k (end carriages with flanged wheels, plate cross girders, the
  winding house, the driver's cab hanging below, rope sheaves), portLoader 12k (bogies, laced portal legs, plate portal girders,
  lattice cross girders, deck with rails, machinery house, an A-frame with stays, the lattice boom with belt and walkway, tripper,
  counterweight, transfer hopper, three-section telescopic chute, boom lamp), portWagon 2k (planked red-oxide coal wagon: strapping,
  corner plates, side door, solebars, W-irons, spoked wheels, buffers, coupling, brake), portShip 13k / 4k (the collier: riveted hull
  in ~1.2 m plates with sheer, raked stem, counter stern, red bottom, white boot line; forecastle and poop, planked decks leaving the
  three hatches open, bulwarks with buff inner face and teak rail, coamings with coal in the holds and hatch boards stacked, masts
  with shrouds, ratlines, stays, topped derricks and a crow's nest, windlass, anchors, bitts, the white deckhouse with portholes, the
  teak wheelhouse with wings, dodgers, side lights, binnacle, the raked buff funnel with black top, bands, steam pipe and whistle,
  cowl vents, lifeboats on curved davits, the ensign). Masts moved to the ends (u −19.5 and +7) so the shiploader's boom clears them;
  the bow is west, the bridge and funnel aft (x 70–77).
- Moving kit models: `KIT_DYN` (js/objshaders.js: grainArm, portCrab, portLoader, portShip, portWagon) are skipped by Life.kitInst0
  and written every frame in Life.armInst from `Port.dynPut` (size-on-screen level like the rest; drawn in the dynamic shadow layer:
  render.js uses KIT_DYN.has(t)). The ship rides a small heave.
- Gone: `PortCoal.fixed` and the vehicle-shader crab, shiploader and wagons; the Ship_* blocks (ARCH filter). Still vehicle meshes:
  the grab (now head, arms, hinge beam and curved shells), its ropes, the coal on the belt and in the wagons. Pour particles come from
  the chute at y −8.
- tools/render_building.js renders port* models standalone (kit + station + harbour + harbourworks). Scratch: kitcount.js counts
  triangles per LOD; vp8/vp9 views. NOTE for tours: App.hold freezes Life.kitInst, so call `Life.kitInst(n=>new Float32Array(...))`
  after moving the camera or the moving models keep their old detail level.
- Next (step 4b): ships carrying cargo between harbours, coal and iron ore mines, trains feeding the freight siding (then the real
  wagons replace portWagon's shunting loop).

### Earlier (4.51.0, 21 Nov) — the harbour's buildings at the village houses' detail (user: "Victorian, textured brick and bump maps,
detailed shingles, not blocky")
- The hand-made architecture (PortArch, vehicle shader, flat colours) is gone. The harbour's buildings are now kit models drawn with
  the houses (Life's kit pass, LOD levels, fading, culling): new buildings/harbour.js with portWareA (3 storeys, 22×16: loading doors
  with iron straps under segmental arches, arched windows on every floor, hoist doors with a cathead beam, pulley and chain, stone
  bands, slate roof with bargeboards, cresting, chimney, round gable windows; ~75k tris at LOD 0), portWareB (2 storeys, 16×12, with
  the station's slate canopy over its doors), portShed (cast iron columns with capitals, spandrel arcs, lattice trusses, slate roof
  with cresting, a glazed lantern with a zinc cap, glazed gable screens with a valance; 156k / 34k / 13k / 2k), portQuay(L) (granite
  coping, ashlar courses, stone flags, fenders with iron bands, a waler, a bollard; L adds a ladder and a gas lamp), portPave (cobbles),
  portPier (brick, stone bands and cap), portStilt (timber piles, braces, cap beams). They use the station toolkit, now exposed as
  `KIT.stationKit(K)` and `KIT.SK` (colours, SLATE). `KIT.build` falls back to no plot for models without one.
- The harbour station is the game's grand kit station (`stTown` is true for `st.port`; no "grand station" banner for it): clock
  tower, platforms, footbridge, island platform. The passenger tracks are now 7.2 m apart (KIT.TWIN_G) at y 57 and 64.2.
- `Port.kitList(s)` (cached per site): 12 quay segments (every third with a ladder and lamp), cobbles over the yard, two portWareA and
  a portWareB, the shed over the tracks, piers (quay) and stilts (yard) where the ground is > 1.2 m below the deck; `Port.kitPut` feeds
  them into Life's kit buckets within 2.2 km. Port.mesh keeps the deck slab and the coal handling.
- Still blocks: the collier (step 4 will make it a kit model too); the coal machinery is the vehicle-shader iron of step 3.

### Earlier (4.50.0, 21 Nov) — coal & ore harbour, step 3 of 4: the coal handling moves
- `PortCoal.fixed` (into the site mesh): portal gantry (two side frames, legs at y 11 / 29, girders with crab rails, cross girders,
  braces, a ladder), receiving hopper (tapered bin on legs, grate, outlet onto the belt), conveyor galleries (incline x 23 → 40 at 18°,
  level to x 70; side trusses with posts and diagonals, belt, walkway, A-frame supports and portal trestles, tail and head housings),
  quay rails with red end stops. The blockout's Coal_* and Shiploader_* blocks are gone (ARCH filter); the ship is still blocks.
- Moving meshes (`PortCoal.meshes`, local frame: vertex = x, z, y; `PortCoal.mat` = the site frame + a local shift, optional vertical
  scale): crab, hoist ropes (unit length, scaled), grab bucket (+ its coal when full), coal lumps on the incline and on the level run
  (shifted by the belt phase, 1.6 m spacing, 1.5 m/s), the shiploader (bogies, legs, braces, deck, machinery house, tripper over the
  belt, boom truss, transfer hopper, chute, counterweight), coal wagons with a scaled load.
- `PortCoal.step` (from `Port.update(dt)`, only within 2.5 km, sped up with fast-forward): grab cycle down (3 s) → close → up → crab
  to the hopper → open (dust) → back; five grabs empty a wagon, which rolls out east while a full one rolls in from the west. The
  shiploader pours 25 s at a hatch (dust at the hatch), then travels at 0.6 m/s to the next (44 → 53 → 62 → 53 …). State `s.coal` is
  not saved (it is only motion).
- **Station stops**: `Port.stations` adds a station on the north passenger track (platform inland, side 1, len 56, `port:key`) and its
  twin on the south track (side −1); `Life` draws no station building for `st.port` and gives it the harbour's town (`Port.townOf`)
  even beyond 420 m, so it gets passengers and a road to the town (seen in the test). Existing harbours get their stations on load.

### Earlier (4.49.0, 21 Nov) — coal & ore harbour, step 2 of 4: architecture and real tracks
- `PortArch.build` (harbor.js) replaces the blocks of the quay, deck, platforms, station, shed and warehouses (`ARCH` name filter in
  `Port.mesh`; coal handling and the ship stay blocks until steps 3 and 4). Helpers in the site frame: box, quad, tri, beam (an oriented
  box between two points), arched window on a wall (dark pane, round head, stone sill), gable (ridge along x or y), cylinder, disc.
  - Deck: stone quay paving with a coping, paved yard with joints. Quay wall: stone courses down to 7 m, timber fenders every 4 m, three
    iron ladders, bollards every 10 m, lamp posts every 20 m.
  - Foundations where the ground or sea floor is > 1.2 m below the deck: brick piers with stone caps under the quay (y ≤ 20), timber
    stilt clusters with cross braces under the yard, beams between them.
  - Platforms with stone edges. Train shed: iron columns every 6 m, trusses with struts, roof slate low and glazed high with glazing
    bars, a raised lantern on the ridge, glazed gable screens with mullions over the open ends.
  - Station: two brick storeys, stone plinth / string course / cornice, round-arched windows front, back and ends, three arched doors
    to the platform, slate roof, four chimneys, clock tower (four faces with hands, cornice, pyramid spire, finial), glass canopy over
    the street door. Warehouses (3 sizes, 2 or 3 floors): brick on stone, timber loading doors to the yard, arched windows, a hoist beam,
    slate roofs with the ridge inland.
- Sites only on the open sea (user, after seeing the test site in a cove): `Port.find` flood-fills water ≥ 4 m deep from the map edge
  (`Port.ocean`); the berth and the water 40 m out must be in it, so lakes, closed basins and bays behind shallows are out. The
  test world's site moved from the cove at Meidoorn to an open coast in the north.
- Real track (`Port.tracks`): the two passenger tracks (x 0 → 120) and the freight siding (x 0 → 56) as straight segments at deck
  + 0.25 m, tagged `port:"x,z"` (made once; saved with the player's track). The player joins their free ends. The harbour station as a
  train stop (Track.stations) is not done yet: it needs the station logic to skip its own building; planned for step 3.

### Earlier (4.48.0, 21 Nov) — coal & ore harbour, step 1 of 4 (the user's DeepSeek brief "Victorian Coal Harbor & Railway Terminal")
- User's answers: no reference image (design from the text); unlocked at harbour towns and reserved when the world is made, may stand
  partly over the water on brick foundations / timber stilts; harbour before the factories step; coal and all ores.
- Plan: 1 sites + blockout (this), 2 architecture + real tracks (station, clock tower, train shed, warehouses, quay wall, fenders,
  bollards, piers/stilts; the two passenger tracks and the freight siding as real Track the player joins at x 0 / x 120), 3 moving coal
  handling (gantry crab, hopper, belt with scrolling surface, tripper, travelling shiploader, wagons emptied), 4 the collier + shipping
  between harbours + coal and iron mines. Then the factories step.
- New js/harbor.js: `PORT` is the dimension schedule (local frame: x along the quay 0..120, y inland 0..90, water −40..0, z up from the
  deck = sea + 3 m; every block `[name, x0, x1, y0, y1, z0, z1, zone, shape]`), the assumptions log is its header comment (one belt:
  18° incline, then level along the quay with a tripper on the shiploader; static gantry, crab across the siding; freight siding from
  the west; collier 2 m off the quay, hatches x 44/53/62, shiploader travel 44..62).
- `Port.find` (from Coast.update, once per world): per harbour town (towns of `Coast.H`) the best coast within 1.6 km where the berth is
  ≥ 4.5 m deep, the ground under the site ≤ deck + 6 m, the back (y ≥ 50) ≥ 70 % land and joined to the town over land, no first
  houses / mines / fishing harbours / lighthouses inside, sites ≥ 260 m apart; scored by ground to cut, foundations and distance. Test
  world 4 km seed 4242: 3 sites for 7 harbour towns (the first version put sites out on the water: fixed by the land rule).
- Upgrade `port` (Coal & ore harbour, €150 000, level 1, 40 transported) in `Life.UPG`, offered where a site exists; buying levels the
  ground above the deck (blend 10 m), removes houses and trees on the site, flies the camera there. Saved as `port` in the villages list;
  rebuilt after loading (`Port.update`). Town growth avoids sites (`Life.fitsRect` → `Port.blocks`). Map: 🏗️ symbol when built.
- Blockout mesh (`Port.mesh`): flat zone colours, shapes box / gable / gableY / ramp / hopper / cyl / portal / hull, foundation blocks
  every 10 m where the ground or sea floor is below the deck; drawn with culling off. checks/harbour-plan.png is the top-down plan
  (drawn from the schedule), harbour-iso*.png the four corner views and the top view.
- Fixed on the way: the offline cache list lacked coast.js, worldfile.js and tiles.js. A version pushed in between did not start
  (life.js read `PORT.cost` before harbor.js loaded): fixed within the hour; the smoke test now runs before every push, also for WIP.

### Earlier (4.47.0, 21 Nov) — step 2 of the 21 Nov list, plus the user's map requests
- **Island size bug**: `MainMenu.start` did not copy `islandGen` from the new-game settings, so a new world kept the value of the last
  loaded save; worlds whose save had no islandGen get the legacy 1 (fixed small islands that ignore the Island size slider). The user's
  32 km world (landShare 0.86 on the slider) has 3.8 % land and 15 small islands for that reason. The preview used islandGen 2, so the
  preview and the world differed. Fixed: islandGen is copied. **Existing worlds keep their layout** (a new game is needed for big islands).
- **Mines**: at least `MINE_GAP` 2 km apart (train.js), about one per 4 km²; the random sequence is unchanged so nothing else moves. User's
  world: 58 → 17 mines.
- **Map view**: the sea seen straight down was nearly black (and brown with the golden grade): the water shader now has a map colour mode
  (`uDbg` −10 while `MapView.on`: 4.47.1 at the user's request: no prettiness, the shade is the true depth on one even ramp, light at the shore to dark from 60 m; the surface at its own level). Places are collected first; any whose ring would
  touch a bigger one's becomes a dot in its kind's colour (all dots once more than 35 % overlap); bigger places are tested first.
  Colours per kind in `MapView.KEY`, shown in a foldable legend `#mapKey` (top left; folded on narrow screens). The bar is now small
  buttons: List (opens the vehicle list, closed by default; the big "Show the list" box is gone), Routes (shows the vehicle filter row
  `#mapTabs`; the button shows the chosen filter), Store, ✕.
- Tested on the user's save (32 km, seed 36106): blue sea, islands, dots when zoomed out, icons and names zoomed in; 4 km world in
  portrait with Routes, List and the legend open.

### Earlier (4.46.0, 21 Nov) — step 1 of the user's 21 Nov list (steps 2 and 3 below are still to do)
- **Fire mission** (fire.js): driven by two numbers per fire, shown as bars while flying (`#fireBars`, `Fires.bars`: 🔥 Fire, 🌲 Forest
  lost, time left at this strength): **H** strength (starts `FIRE.h0` 0.6, +`grow` 0.06/min, half once hit; a full load landing on the
  flames takes `drop` 0.5×eff off, eff = clamp(1.25 − h/200, 0.3, 1)) and **L** forest lost (+dt·H/(budget·0.9)). Budget = 7 min +
  flight distance from the mission's airfield at 100 km/h (27.8 m/s). Cells follow the numbers: ≈H×56 burn (the front spreads downwind,
  surplus cells nearest the last drop go out), L×180 burn out (oldest first). Out when H reaches 0 (pay €40 000 + €70 000 × (1−L)), lost
  when L reaches 1. Water on cells this load just put out still counts (it used to count as a miss). Saved: H, L, el, budget.
  Tested: untouched fire lost after 543 s of a 515 s budget; three aimed drops 2.5 min apart: 0.75 → 0.30 → 0.06 → out (37 % lost).
- CL-415: the turbine whine removed (only the propeller buzz); navigation lights moved outside the wingtip caps (they were inside);
  flaps (`flapL/flapR` parts, inboard of the ailerons, down 0.6 rad × flapPos).
- **Loading facts** (new js/facts.js): 100 facts (55 playing, 45 how it works), one every 10 s in random order under the loading bar
  (`#progFact`).
- trein-improve.md: item 34, the CL-415 cockpit view.
- **Still to do from this list:** step 3:
  processing factories per mine type, tapping a mine shows where its ore goes on the map, ore sometimes on another island than its
  factory (the harbour transfer station comes with the user's next prompt; do not build it yet).

### Earlier (4.45.0, 21 Nov) — the user's three asks: controller support everywhere, landscape without overlaps, a really good fire
(answers: dedicated mappings per mode with on-screen hints; GameSir X5 Lite, Xbox labels, digital triggers, presets + manual remap; all
four fire parts)
- **Controller (new js/pad.js, `Pad`)**: one reader; `Pad.vp` is a virtual pad in standard order after the user's remap
  (`localStorage 'trein.padmap'`, 17 entries) with digital triggers ramped to full over `P.padRamp` s (preset `digital`). PlanePad and
  `RoadVeh.padPoll` now read `Pad.vp`. Settings tab **Controller** (`TABS` 'pad'): type (Automatic from the pad's id / Xbox / GameSir /
  PlayStation / Nintendo: hint labels), hints on/off, camera speed, invert tilt, dead zone, trigger ramp, **Remap buttons…** (`#padRemap`:
  pick an action, press the button) and a show-hints button. `Pad.tick(dt)` runs in the main loop (bench.js).
  - Modes (`Pad.modeNow`): `ui` (a panel is open: `panelRoot` list, or the D-pad was pressed on the open screen), fly, drive, boat, map,
    build, trains, world. World/build/map/trains: LS pan (`camPan`), RS turn/tilt, LT/RT zoom, **A = a tap at the crosshair**
    (synthetic PointerEvents, id 77, at the screen centre; held A in building is a finger drag, so drawing track works), D-pad moves a
    highlight over the buttons on screen. World: Y build, X trains, View map, Menu main menu, LB sky sheet, RB speed. Build: X undo,
    Y place piece, LB/RB Track/Stations/Roads, B or Menu done. Map: LB/RB tabs, B close. Boat: LS steer, RT/LT ahead/astern, A nets,
    X sell, B camera, Y leave. Menus: D-pad/LS choose (spatial nearest in the direction, auto-repeat), A press (sliders and lists: left/
    right change them), B the panel's own close button, LB/RB settings tabs, RS scroll. A button pressed from the open screen returns
    to the camera (the highlight is remembered). Helicopter: D-pad down/up run the winch.
  - Hints: `#padHints` (top centre; bottom in fly/drive/boat), labels from the preset; `#padCross` crosshair; `.padfocus` highlight.
  - Gear: standing still counts as on the ground (A right after spawning retracted the gear into a belly landing).
  - Tested with a fake GameSir pad (navigator.getGamepads stub): pan 308 m, turn, RT zoom 420→82 m with the ramp, D-pad to Build + A,
    RB build tab, B done, settings RB tab + B close, remap A←3, flying A gear, LT brake 0.2→0.8 ramp. Not tried on the real pad.
- **Landscape** (`body.land` and `m-build`/`m-panel` classes set by `UILayout.apply`, every 0.4 s): build menu is a left side panel
  (48vw, scrolls, world visible on the right; main bar hidden), notifications max 2 and hidden while building or with a panel open,
  compass below the top row (flying/boat: bottom centre between the sticks, readout above it), winch buttons upper right, village /
  airfield / rescue / sky panels between the corner buttons and the bar. Audit script (scratchpad landT.js: 12 modes, overlap and
  off-screen check of every visible control): 0 overlaps at 915×412 and 740×360 except the build tabs under the info text at 740×360
  (panel moved down to 58 px for that).
- **Fire**: flame tongues are their own instanced shader (`Fires.drawFlames`, `VS_FLAME/FS_FLAME` in fire.js): per burning tree (from
  `Fires.treesAt`, up to 6 per cell, they catch one after another) plus low ground fire, noise-shaped licking tongues, white-yellow core
  to dark red tips, wind lean, soft at the ground, brighter at night; drawn after the particles. Sparks (type 5, small, rising
  downwind); the smoke plume (type 7) bigger, dark at the foot and paler higher, its foot lit orange by the flames; **charred trunks**
  (5-sided black tapered trunks with broken branch stubs, in the scorch mesh, from `Fires.char` recorded in `kill`, rebuilt on load);
  the scorch's vertices are nudged by a position hash (no 16 m grid lines); water hits: a steam burst per cell hit (`c.steam`) and a
  hiss (`Sfx.hiss`, louder near the camera).

### Earlier (4.44.2, 21 Nov) — improvement step 9, part 1 (mesh-glitch sweep)
- **Brooks over airstrips: fixed.** `R.cutStreams` splits every stream where it crosses a land runway (±len/2+14 m, ±w/2+4 m); the
  grading already raises the runway over it. Airstrip build and load set `Pending.streams` so the ribbons are rebuilt. Checked before /
  after on the 4 km test world (strip 3: a brook ran across the runway, now it stops at both edges).
- **Far sea: two ray passes ended too far.** The water writes no depth and past the map there is no sea floor, so the volumetric mist
  and clouds marched up to 3 km below the horizon, and the god-ray mask counted the far sea as sky. Now: sea level in `uMisc2.y`
  (UBO 129); mist/cloud rays end on the sea surface; the ray mask only counts empty depth above the horizon (`uInvVP`, `uRayCam`). Both
  are logical fixes, not seen in the test (mist was off and god rays are 0 by default in that world).
- **Not fixed: the thin bright line on the sea along the map edge** (seen at low angles toward the sun, ~1.4 km out; it is the
  "dashed seam"). Findings so far, so the next attempt need not repeat them: it vanishes with `Sea.amp()=0` and when the terrain pass
  is skipped (so the seabed shows through); it is NOT the swell displacement (faded to 0 at the edge: no change), not the swell slope or
  whitecaps in the shading, not the rim depth used for the swell, not SSR, bloom, DOF, clouds or god rays. The rim cells are H=40 in
  the data and Hr=0.5 drawn; the open-sea rings overlap the map's water by 2.5 cells. Next idea: read back the water alpha/colour there.
- The pale haze at the sea horizon toward a low sun is mostly the far sea reflecting the hazy horizon sky (expected); the vertical
  streaks in it are aliasing of the far water normals.
- Houses on slopes: measured all 108 houses of the test world (ground under a 5×5 grid of the plot): the plots differ up to 2.6 m,
  but the pictures show the houses seated (foundations cover it); nothing changed.
- Test tooling (scratchpad, not committed): a camera-tour script (views → pictures) and a page probe; worth turning into
  `tools/tour.js` when step 9 continues (stations, quays, helipads on slopes still to check).

### Earlier (4.44.1, 21 Nov) — forest fires only from a mission (user: "only appear when a forest fire mission is selected for now")
- No more random fires (the spawn timer in `Fires.update` and `Fires.next` are gone; buying the CL-415 no longer schedules one).
- With the CL-415 owned and no fire burning, every airfield/jetty panel offers "🔥 Forest fire mission" (`data-nf`): it calls
  `Fires.start(true, strip)` (a dense wood 2–7 km from that field, preferring one within ~2.5 km of water to scoop from; anywhere
  after 800 tries) and spawns the CL-415 there. While a fire burns, the panel lists it instead (as before). Tested: no fire in 50 game
  minutes without a mission; the mission started one 2.1 km away and the plane spawned.

### Earlier (4.44.0, 21 Nov) — the Canadair CL-415 water bomber and forest fires (user's 6 photos; answers: Québec livery, forest fires
that spread, automatic scooping + a Drop button)
- **Model** (new js/canadair.js, `canadairMeshes`, `CL_PARTS`, `PLC`): flying-boat hull from mono profiles (keel with a step at d 9.3,
  chine/deadrise, top, half-width; section `H(d,u)`: vee bottom u 0–0.14, superellipse above), red below/yellow above, red-white-red
  cheat line sweeping up at the tail, black anti-glare panel and window frames, windscreen + cockpit side windows + round cabin windows
  (glass part), cabin door, step, scoop-probe and drop-door outlines; straight wing on a raised centre section, red tips with black
  bands; nacelles riding on the wing (intake, exhausts); four-blade propellers (black, white tips, chrome spinner) and blur discs;
  wingtip floats on two pylons; fin with red top and black bands; high tailplane with red tips and finlets; "245" on the bow, "Québec"
  and the flag, C-GQBG/245 under the wings; antennas; two crew. Parts: body, glass, pilot, prop (drawn twice, opposite rotation),
  disc, noseG, mainL/R (fold into the hull), probe (comes down while scooping), rud, elev, ailL/R.
  - Fixed during testing: NaN normals (a power of a slightly negative number at the keel line and the leading edges, `surf`'s
    finite-difference step goes past 0) turned the whole plane into dark blocks through the bloom. Check new meshes for NaN in Node.
- **Flight**: Plane.step with `PLC` (100 m², 14 t + water, 3.55 MW, inertia ×70 of the Staggerwing); `Plane.K.keel` now selects the
  water code: `Beaver.contact` uses `pl.K` and scales its spring/drag constants by `K.hk` (4.6); spray points `K.spray`; float height
  `K.float0`. Spawns like the Beaver (jetty, strip end or open water). Mass includes `waterKg`.
- **Scooping/dropping** (`Canadair.update/drop`): on the water with wheels up at 100–180 km/h the probes come down and the tanks fill
  (6 137 L in 12 s, spray plume); 💧 Drop (button above Brake, or controller RB) empties them in 1.7 s as a falling white curtain
  (particle type 6) and calls `Fires.splash`. HUD shows the litres and "scooping".
- **Fires** (new js/fire.js): only once the CL-415 is owned (first one ~25 s after buying, then every 15–40 game minutes, not in winter
  or rain): starts in dense wood ≥ 300 m from villages and 500 m from airstrips. 16 m cells: flames grow, spread to neighbours with
  trees (faster downwind, slower in rain), burn out after 90 s (`Fires.kill` removes the trees from `R.vegB` and `T.veg`, a black
  scorch mesh is drawn). `Fires.splash` lands the water ahead of the plane by its height and knocks cells out (wet for 300 s); a full
  load from 100 m put out 7 of 19 cells in the test. Mission buttons in every airfield/jetty panel ("Forest fire above …"), a
  compass mark and a label while flying the CL-415. Put out (with at least one hit): `MissionDone` with pay €40 000 + €70 000 × the
  share of forest saved; if not fought it burns out on its own (toast, forest lost). Flames (particle type 5, glowing) and a dark
  smoke column (type 7), steam where it was hit, an orange glow at night (`Fires.lights`). Saved: fires in progress and every burnt
  cell (re-applied on load).
- Fixed after the first pictures: the float/hull spray used particle type 0 (grey smoke) for the Beaver too, now type 2 (white);
  the fire smoke was an opaque brown wall (lighter grey, translucent, fewer puffs now); fewer, smaller and less bright flames; the
  scorch had one random shade per 4 m square on a flat normal (looked tiled): now a shade per vertex from a position hash, terrain
  normals, and a ragged brown rim (outer squares next to unburnt cells partly left out).
- Particles: type 4 (leaves) is now matched exactly; types 5/6/7 have their own vertical motion in `Particles.update`.
- Store: "Canadair CL-415" €1 200 000 with a 3D preview; the Fly menu offers it; jetties count it as an amphibian. Sound: turboprop
  (prop buzz ~80 Hz + turbine whine).

### Earlier (4.43.0, 20 Nov) — the user's list for flying
- **Left stick** (`#plLStick`, replaces the throttle slider and the rudder buttons): up/down moves the throttle at 0.75/s and it stays
  (`Plane.lstick`, applied in `Plane.update`), sideways is the rudder (pedals on the helicopter, collective up/down). A bar beside it
  shows the throttle (`#plThrBar`). Brake button stays under the right stick.
- **Mission-complete card** (`MissionDone.show({title,sub,stars,rows,pay})`, air.js): pops in, stars for the touchdown (< 1.5 m/s
  three, < 3 two), lines one by one, money counting up, coins flying, a chime (`Sfx.chime`); Continue or 9 s. Used for cargo
  deliveries and rescue/supply missions.
- **Airfield at night**: runway lamp heads glow (material 4), light pools along both edges every 100 m, at the apron and the helipad
  (`Air.lights`, from `Life.lights`).
- **Lights button** (`#plLights`, `Plane.lights`; follows the dark, `R.A.night > 0.08`, until switched): red/green wingtip, white
  tail, flashing beacon (`Plane.drawNav`, `K.nav` points from the meshes: Staggerwing tips ±4.95, Beaver ±7.45), a landing-light pool
  ahead on the ground below 120 m (`Plane.lightPool`). The helicopter's position lights and beacons follow it too.
- **Pause button** (`#plPause` → `PlaneUI.pause`, card with Resume; the controller's Start uses the same).
- **Compass**: only the cargo's destination is marked (not the airstrip it came from); it is drawn last, larger, pulsing, "DEST" and
  a pointer, an arrow at the edge when off the tape.
- **Engine sounds** (`Sfx.plane`, `planeStop`): radial (saw + square at rpm/60 × 4.5 through a throttle low-pass, prop/wind noise
  rising with speed); helicopter (rotor thump: noise beaten at the blade-passing rate, turbine whine). Louder inside.
- **Cockpit view**: the eye was 3 cm under the cabin roof and the windscreen glass was half opaque at that angle. Eye now
  [0.8,0.7,-0.22]; from inside the windscreen is clear (`uOcc.y<-0.5`) and the roof and pillars round the head are cut away in the
  shader (`uOcc = (eye.y−0.02, −(10+eye.x+0.7))`: discard in a box above the panel), so the view is the panel and nose with open sky.
  Drag to look around (`Plane.look`; eases back when let go). Same for the Beaver.
- **Chase zoom**: two fingers (or the wheel) scale the chase distance 0.6–1.8 (`Plane.pinch`, `Plane.zoom`).
- **Front view** (`'nose'` in the camera list, label Front): ahead of the propeller (`K.nose`), nothing in the way; look around too.
- **FOV per view**: settings `fov_chase/cockpit/nose/wing/tower/orbit` (UI tab), and under the clock: a ⚙ opens sliders
  (`Sky.fovUI`), applied in `Cam.update` while flying.
- checks/fly-*.png.

### Earlier (4.42.0, 20 Nov) — trein-improve.md step 5: a cached shadow layer
- **Two shadow targets** (`R.shStTex/shStFb` beside `R.shTex/shFb`, same size). The static layer (terrain, wall, track, trees, Life's
  buildings, kit houses) is drawn into shStFb only when needed; every frame it is blitted (depth) into shFb and the moving things are
  drawn on top: `Life.draw(1)` with `R.shLayer='dyn'` (sails, mill caps, saw wheels, mine flywheel and carts, carried planks,
  balloons), the grain arm (kit), vehicles. With `R.shLayer==='static'` those are skipped (`mv` in Life.draw).
- **When it is redrawn**: the light matrix changed, or terrain (`R.terrVer`), track (`Net.ver`), trees (`R.vegVer`, new: bumped by
  uploadVeg and clearVegRect), the set of instance buffers, any recorded buffer (`R.shRec` collects them during the static draw;
  tree and kit buffers excepted, see below), the per-type count of kit houses, or the look key (season uniform at UBO 92–95 in 5 %
  steps, snow cover at 87, trees on, kit LOD, world).
  - `R.lightMatrix` holds still while it can: radius in steps of ×1.18 (≥ 1.15 × the old radius), centre snapped to a sixth of it,
    the sun held until it moves 0.3°.
  - `R.inst` no longer uploads (nor bumps `cver`) when the data is unchanged (≤ 4096 instances, compared against its own copy) or
    stays empty: many buffers were re-uploaded identical every frame.
  - Tree buffers change at the far edge of the view and swap near/far as the camera moves; kit houses swap LOD buckets and are
    sorted by distance: those are judged by `R.vegVer` and per-type kit totals instead.
- Measured: a still view redraws once; a pan at 15 m/s redraws 5 times in 60 frames (was every frame). Benchmark (software GPU,
  412×915, CMP on/off, same frames): overview 1762 → 1161 ms (−34 %), street 2667 → 1277 ms (−52 %), triangles −35 %; SSIM 0.993/
  0.996, the differences are specks in tree shadows (their wind sway is frozen in the cached layer until the next redraw).
  Not measured on a phone; the setting `optShadowCache` (Experimental, on) turns it off.
- tools/bench.js: its `town` view now looks into a cliff on today's terrain (the bench line is laid without regard to Mountain-island
  relief); use the overview and street views, or fix the bench line next time.

### Earlier (4.41.0, 20 Nov) — trein-improve.md step 2 (erosion) and a world-file fix
- **Erosion on land only** (`genErosion`, maps with a sea): droplets that start below sea level are skipped (the rain on land is the
  same), a droplet stops when it runs 6 m under the sea, and the rockfall passes skip the deep sea floor. 8 km Mountain islands:
  erosion 7.2 → 2.8 s, a whole new world 20.4 → 14.7 s (desktop CPU). Land and peaks look the same; the shallow shelf round the coasts is
  a little wider (the seabed by the shore is no longer worn down). checks/erosion-*-4.41.png (old/new, same seed and view).
- **Stored worlds no longer regenerate when a setting is added** (`WorldFile.sameWorld`): the world file's key is every world/water/
  veg/life setting, so each setting added since (wildlife 4.34, islandGen 4.35) made a stored world mismatch and the whole world was
  generated again (for a save, possibly with changed generation code under its track). Now a setting missing from the stored key is
  accepted when it holds its default or its `legacy` value (new PDEF field; islandGen legacy 1). Rule: give a new world setting a
  default (or `legacy`) that reproduces the old behaviour.
- Smoke test: the Staggerwing check now gives it a 15 s take-off run (> 90 km/h); the 6 s run was borderline.
- **4.41.1 villages faster**: clearing trees out of villages tested every tree against every clearing zone (1.2 s); the zones now sit in
  a 64 m grid (`ZG`). Villages 4.7 → 3.2 s; a new 8 km world about 12 s. Note: generation is not exactly repeatable run to run (the old
  code keeps 197,986 or 198,003 trees on the same seed), so tree counts are no test of identical output.
- Profile of a new world (CDP sampling, tools-style): erosion 2.3 s, terrain noise 1.4 s, water (priority flood) 1.3 s, road planning
  0.6 s, village steps 0.4 s — nothing else big. Moving generation to a worker (improvement 1) would make the loading screen smooth but
  would not make it much shorter.

### Earlier (4.40.0, 20 Nov) — trein-improve.md step 3: the house kit is built in a Web Worker
- `kitBuildAll(KIT,TYPES,pack)` (render.js) is the old build loop made self-contained; `R.buildKitMeshes` starts a Blob worker that sets
  `self.window=self` (kit.js writes `window.KIT`), `importScripts` the buildings/*.js (from the page's own script tags), and runs
  `kitBuildAll` with `R.packKit` (its source is passed in with `toString()`); the packed ArrayBuffer is transferred back and
  `R.kitDone` uploads it (`R.kitReady`). Until then kit houses are not drawn (every use was already guarded by `R.kitVao`).
  Falls back to the main thread on file://, without Blob workers, on a worker error, or with `?kitmain=1`.
- Continue on an 8 km world (page clock, served from localhost): playable at 3.4 s (was 5.6), houses in at 5.2 s. A first start is
  unchanged (generation dominates; the kit now builds alongside it). checks/continue-houses-4.40.png. Lint and smoke test pass.

### Earlier (4.39.0, 20 Nov) — trein-improve.md steps 17, 29, 31, 32 (the user said "Continue": the suggested order, quick wins first)
- **17 Phone layout**: below 520 px the bottom bar's buttons share the width (`flex:1 1 0`, ≤ 58 px), so all seven fit on 412 px (Save was
  cut off). The stats line is off by default (`showStats` def 0, and off once for saves from before 4.39) and never runs under the corner
  buttons. `frameWorld` starts at the biggest village; a save without a camera (`camLoaded=!!saved.camera`) is framed too (a new world
  used to open on empty sea).
- **29 Save everything**: `Rescue.serialize` keeps a mission in progress (its people and crate; whoever hangs on the line goes back to
  where they started, `ox/oz/oy`); `Rescue.revive()` brings it back once the airstrips are restored (from update and board).
  `Fish.serialize` keeps every boat's state, position, ground, nets and catch, and each ground's stock (`fleet.fish`); `Fish.apply` after
  `Fish.init`. Your boat goes home with its crew on save; its catch now stays in its hold when you leave it (was lost).
- **31 Smoke test** `tools/smoke.js` (`npm run smoke`): phone-sized headless run on a fresh 4 km world, 13 checks (bar fits, stats off,
  villages/harbours, airstrip, helicopter on pad and climbing, a mission, boat out and moving, AI boats out, Staggerwing takes off,
  mission and boats kept over save/load), fails on any page error; pictures in tools/out/ (ignored). Passes in ~150 s here.
- **32 Lint** `tools/lint.js` (`npm run lint`): joins the scripts in trein.html's order (one global scope), flags `window.X` of a
  top-level const/let/class, and runs eslint 8 `no-undef` (globals made with `window.X=` count; `module`, `RT_TUNE` allowed). Clean now;
  verified it catches a re-inserted `window.Plane`. `package.json` holds only the dev tools (eslint, playwright); Pages ignores it.
- **Rule from now on**: run `npm run lint` and `npm run smoke` before every push.
- **7 and 4 measured** (details in trein-improve.md): bundling dropped (−18 % gzip only). Continue on an 8 km world: 5.5 s vs 23.7 s first
  start; 2.8 s of it is building the house kit. Test world-file paths over http://localhost (Playwright `ctx.route` serving the repo):
  on file:// OPFS refuses to write. A background `python3 -m http.server` was refused by the sandbox; the route trick needs no server.

### Earlier (4.38.0, 20 Nov) — step 4 of 4: fishing (new js/fishing.js, after rescue.js; runs from Coast.update / Coast.draw)
- **Fishing grounds** (`Fish.G`): per harbour 2–3 spots 400–2000 m out, ≥ 6 m deep, 90 m clear water all round, reachable in a straight line
  from the harbour mouth (`h.gate`, 60 m out from the quay). Each has a fish (herring €18, mackerel €22, plaice €26, cod €30 per kg) and a
  stock 0–1 (recovers 0.0015/s, fished down by hauls). Five gulls circle over each ground (the visible sign).
- **AI boats** (each `Coast.H[i].boats[k]`: st moor → out → fish → haul → back → moor): wait 2–8 min moored, steam out via the gate,
  drift round the ground at 1.4 m/s with the nets out (a curve of orange floats astern, a flag buoy at the end; `b.net` 0–1), haul for
  30 s, come home. `Fish.steer` probes 12/25/45 m ahead and turns toward open water when the way is blocked. Foam at the stern under way.
  `Coast.draw` takes the pose from `Fish.pose` when a boat is away. Tested: 25 game minutes, every harbour's boats cycle.
- **Fishermen** on every quay (`h.men`, 2–3): oilskins, bent over a net pile with floats, arms pulling in a rhythm, now and then
  straightening; fish boxes beside some.
- **Your boat**: the ⚓ icon at each harbour (within 3.5 km, hidden while flying/driving/building) → panel (boats in/out, the grounds with
  their fish, price and stock) → "Take a boat out" (a moored one). `Cam.mode='boat'`, `#fbUI` like the bus: the stick's up/down is the
  throttle lever (it stays where you leave it; down = astern), sideways the helm; Camera (chase / bridge / orbit); Set nets (only below
  2.5 m/s) → they fill with `4 × stock` kg/s while on a ground, speed limited to 2.5 m/s → Haul (15 s) → the catch in the hold (600 kg);
  Sell catch (within 70 m of any harbour, stopped). Running aground stops the boat. Leaving hands it back to its crew (it sails home).
  Four gulls follow your boat. The compass shows ⚑ grounds and ⚓ harbours. Tested: set nets on a cod ground, 160 kg, sold €4.800.
- Not saved: boats' positions and the hold (they restart moored on load). No controller support for the boat yet.

### Earlier (4.37.0, 20 Nov) — step 3 of 4: store, helipads, winch, rescue and supply missions (new js/rescue.js, after heli.js)
- **Store**: "Rescue helicopter" €600.000 (`Fleet.unlocks.heli`, 3D preview). Fly menu offers it once bought (else a button to the
  store); `Plane.spawn(at,'heli')` refuses without it. Main menu "Fly (plane or helicopter)".
- **Helipads** (`Rescue.pad(s)`): beside every land airstrip at u −200, w −52 (graded apron side), 10 m radius, level and lifted by the
  runway's slope × radius (else half sank into the sloping ground), with a 2.6 m skirt, yellow circle, white H, 8 green lights. Drawn from
  `Air.draw` (`Rescue.drawPads`), count as ground (`Plane.groundAt` → `Rescue.padAt`). The helicopter now starts on the nearest pad.
- **Winch**: ▼/▲ Winch buttons (hold) and a Missions button on the flying screen (`#rsUI`), controller D-pad down/up. Pays out 3 m/s
  (the door opens first, `pl.winchOpen`), reels in 2 m/s, up to 60 m. The hook is a damped pendulum (10 ms steps) hung from the hoist
  (`RESCUE.hoist` in the body frame), resting on ground, floating on water. It catches a person or the crate within 1.8 m by itself.
- **Missions** (`Rescue.offer`, three at a time from the pad, one taken at a time; board `#rsBoard` from the airfield's panel button
  "Rescue missions at the helipad" or Missions when landed on a pad):
  - Injured hiker: lying on a slope of 32–120 % ≥ 60 m above the pad, 1.2–7 km away, a companion waving, a smoke column. Lift, reel in,
    land on a pad (an ambulance waits beside it while someone is aboard): paid €20.000 + €8/m.
  - Boat capsized: an upturned boat in open sea (180 m clear all round) and two people in life jackets bobbing in the swell; both.
    €30.000 + €10/m.
  - Medical supplies: a crate with a red cross on the pad, to a lighthouse or a village 1.5–12 km away; a ring (12 m, white/orange,
    lit) on flat dry ground; paid when set down inside. €12.000 + €6/m.
  - Cancel: costs a tenth of the pay (≥ €1.000) and a message of what became of the people (`Rescue.GRIEF`); the board counts lives
    saved and lost (saved in the save file, `fleet.rescue`). A mission in progress is not saved.
  - HUD: what to do next, distance, winch length; compass marks: H (pads) and SOS / 📦; a red label over the site with its distance.
  - Tested on a 4 km Mountain-islands world: all three types complete and pay, cancel charges €3.000 with the message. checks/rescue-*.png.
- Cargo flights (Air.update) are skipped while flying the helicopter.

### Earlier (4.36.0, 20 Nov) — step 2 of 4: the helicopter, closer to the photos, every moving part animated
- Parts (`HELI_PARTS`): body, glass, pilot, hub, blade (drawn 4×), swash, disc, fanB (drawn 10×), noseFork, noseWheel, mainWheel (2×), door,
  beacon, nav.
- **Rotor**: per blade `pl.mat(hub, Ry(−ψ)·Rz(β)·Rx(−θ))`. Feathering θ = 0.02 + 0.1 × collective (thrust / weight) ± 0.07 × cyclic
  (once per turn); flapping β = coning (+0.045 × collective at speed, −0.06 droop at rest) ± 0.045 × cyclic (the disc tilts with the stick).
  Each blade carries its sleeve, pitch horn and pitch link; the hub (Starflex star, white dome, plate) turns; the swashplate rises with the
  collective and tilts with the cyclic. `pl.an` = eased linkage values (coll, lon, lat, ped) from the controls plus what Assist adds.
- **Fenestron**: ten blades, each drawn feathered by the pedals (0.25 ± 0.35 rad).
- **Wheels**: roll with the ground speed; the nose fork and twin wheels castor toward the motion.
- **Right-hand sliding door** (its own skin-following panel with window, frame, handle and the insignia; the body and lining are cut open
  behind it): pops out, then slides back 1.28 m along two rails when standing on the ground with the collective down
  (`pl.winchOpen` will open it for the winch). A hoist operator sits by the door.
- **Lights**: red anti-collision beacons (fin top, belly) flash (material 4 with `uLamp`), steady green/red/white position lights.
- More detail from the photos: mast fairing, wipers, belly and boom antennas, door frame, footsteps, the national insignia (blue disc,
  white star, white bars with a red stripe) on both sides, bigger tailplane end plates, lettering moved back as in the photos.
  checks/heli2-*.png.

### Earlier (4.35.0, 20 Nov) — step 1 of the user's 4-step list: New game
The user's list (answers in brackets): (1) New game: only Mountain islands "for now", island size still capped, top buttons cut off;
(2) helicopter more like the photos, every part that moves animated (blade pitch etc.), more detail; (3) helipad at the airstrip, bought
in the store [the helicopter is the store item, the pad comes with it], a winch to lower and raise for rescue and supply missions
[missions accepted at the airfield, money on completion, cancelling costs a small fee and a guilty message ("the people died")];
(4) fishing boats spawnable and steerable at the docks [steer + set/haul nets at fishing grounds, sell the catch], AI boats going out
fishing, fishermen cleaning nets on the docks. Done in steps, push after each.
- **Mountain islands only**: the style row (`#mmStyle`) is hidden (`[hidden]` needs `display:none!important`, `.mm-row` is flex);
  `initNew` sets `mapStyle:'peaks'`. Presets: Mountain islands, Big islands (12 km, 0.85), Scattered isles, High peaks, Green isles.
  The other styles stay in the code.
- **Island size** (`peakIslands`, gen.js): the land share now sets the total land (6 % + 68 % × share) and the number of islands
  (`area/10 × (1.3 − share)`, at most `16 × (1.45 − share)`), each island's radius from those (0.75–1.25 × the mean, ≤ 0.45 W; tries
  shrink them if they do not fit). A big island's peak grows with it (≥ 0.42 R). 32 km at 97 %: 7 islands of 2.3–7.4 km radius
  (was ≤ 2.1 km). Old worlds keep the first layout: new hidden setting `islandGen` (def 2; `hide:true` keeps it out of the settings and
  the New game lists), set to 1 on loading any save without it. checks/newgame-*.png.
- **Top of the New game page cut off**: `#mainMenu` centred its card with `align-items:center` in an `overflow:auto` box, so a page taller
  than the screen overflowed upward where it cannot scroll. Now `flex-start` + `.mm-card{margin:auto}` (still centred when short).
- Main menu button: "Fly (plane or helicopter)".

### Earlier (4.34.0, 20 Nov) — helicopter and the user's seven-point list
- **Rescue helicopter** (new `js/heli.js`, loaded after beaver.js; `Plane.kind==='heli'`, `PLH`, `Heli.spawn/step/draw/spin/rpm`), from the
  user's five photos of orange coast-guard helicopters (Dolphin type): orange-red superelliptic body (d = metres from the nose, h = above
  the ground; origin 1.25 m up), black radome, wrap-round windscreen with black frames, cockpit door and sliding-door windows (glass 13,
  dark lining inside, panel, seats, two crew; the right-seat pilot is hidden in the cockpit view), white sill line and "U.S. COAST GUARD"
  lettering laid on the skin (canvas runs as in beaver.js), slanted white band with a thin blue stripe, black boom top behind the engines,
  engine fairing with round intakes and black exhausts, the hoist on the right (orange pod, black end, cable and hook), fenestron (white
  duct, 10-blade fan turning, stator vanes), swept fin with "6550", tailplane with end plates, little fin, beacons, sponsons, fixed gear
  (twin nose wheels, main legs), sensor ball, searchlight, probes, step rail; 4-blade rotor with white/black tips and a faint blur disc.
  - Starts only from an airstrip (the Fly menu now always opens; Helicopter needs no purchase); 8 m off the centreline, 60 m in.
  - Flying: the rotors spin up over 6 s. Thrust along the mast. Assist on: the slider's middle holds the height (dead band), up climbs and
    down sinks (to 9 m/s); the stick sets the tilt (24°/29° max); let go and it levels and brakes to a hover (below 22 m/s). Assist off:
    slider = thrust, stick = rates. Rudder = turn rate; forward flight turns coordinated and weathercocks. Ground effect and translational
    lift; with Assist the sink slows near the ground (≥ −(0.6 + 0.45·height) m/s) for a soft touchdown. Three wheel springs, castering
    nose wheel, brakes. Crashes: hard landing (> 4.2 m/s), rotor strike (touching down tilted
    > 26°), water on wheels, hitting the ground > 9 m/s. Gear and Flaps buttons are hidden; the slider says Collective; the HUD shows the
    rotor spin-up. Cameras: chase 17 m back (`K.chase`), cockpit, side ("wing", `K.wing`), tower, orbit.
  - The glass is its own part (`glass`), left out in the cockpit view with the right-seat pilot; the windscreen is glass right up the
    nose's centre (only the roof edge behind d 1.9 stays frame), else a level look from the seat left through the solid strip.
    Debug trick used: cast rays from the eye through the built mesh in Node (heliMeshes() runs without a browser apart from the lettering).
- **Plane looked patchy / blotchy (user's screenshot, Wing camera)**: while flying, the depth-of-field focus and the shadow map were still
  centred on the train (or the old camera target), so the plane right in front of the camera was blurred by the bokeh and sat at the edge
  of the shadow map. `R.frame` now centres them on the plane (cockpit: the look point), and on a bus/lorry in the road camera (`Cam.look`).
  The cockpit and Wing views also get the cab's reduced bokeh (× 0.25). Before/after on the user's save: checks/plane-focus-*.png.
- **Lighthouse light through hills**: `beams()` (shaders.js) marches 6 points from the lamp to the lit point against `terrainH` and skips
  the beam when the ground is in between (ground, sea, mist and clouds). The visible shafts and the light's reach stop where the beam meets
  the ground (`Coast.reach`, 48 steps). Houses and trees do not block it yet.
- **Exploration mode: planes did not clear the mist**: explore.js tested `window.Plane`, but Plane is a top-level const (not on window).
  The same mistake also broke: the main menu's Fly button (main.js), animals fleeing the plane (wild.js), airstrip decks as ground for
  planes (`Plane.groundAt`), the Beaver on the sea swell (beaver.js `window.Sea`). All now `typeof X!=='undefined'`. Rule: top-level
  `const` objects are never on `window`.
- **Wildlife**: new setting Life → "Wild animals" (0–4 ×, default 2 ×; groups capped at 90 per kind).
- **Fast forward while flying**: the plane is stepped in 20 ms pieces, and the chase camera now eases its offset from the plane instead of
  trailing its position (at 8 × it fell > 40 m behind every frame and snapped back: the shaking).
- **Island size**: "Land share" goes to 97 %.
- **Streams**: the stream ribbon now follows the ground the way it is drawn on 24/32 km maps (one quad per cell near the camera:
  `uFB = R.fineBase`) and adds the 8 m detail patch (`fineAt`); streams shorter than 40 m that join no other stream are left out.
  On the user's 12 km save the streams render cleanly here, also with `?lowp=1`; their phone picture's broken grey ribbons were not
  reproduced — ask where on the map if it persists.
- **Airstrip is grass/dirt**: mown stripes with a worn dirt middle, white edge markers every 50 m instead of painted lines, a gravel apron.

### Earlier (4.33.0, 20 Nov) — presets, varied land, airfield
- **World presets** (`MainMenu.PRESETS`, cards above the map style): Varied countryside, Gentle lowlands, Alpine valleys, Lake district,
  Island, Many islands, Mountain islands, Flat archipelago. A preset resets the land settings to their defaults, then applies its own
  (style, size 8 km, heights, relief mix, plains, lakes, shores, bays, big mountains); everything stays editable. The map style row wraps
  to 2 × 2 (on a phone "Many islands" had been squeezed). checks/world-presets.png, world-presets-phone.png.
- **Three kinds of country** (`reliefFn`): `plainsMix` (0.15, almost flat: 3 % of the height) from a second mask, `reliefMix` low hills,
  the mountains between; `reliefScale` (0.3 × world) sets the size of those regions.
- **Airfield** (air.js `mesh`, from the user's two pictures): asphalt runway (checker of two greys) with white edge lines, centre dashes,
  threshold bars and a white number; amber edge lights every 40 m; on the -w side a concrete apron (8 m slabs, joints, a plinth down 2.9 m
  to hide slopes) with a yellow taxi line and parking box; an arched green-grey hangar (12-segment corrugated roof, doors slid open, dark
  inside, rooster vane, a sign); a timber control tower (lit windows, glass cab, railed gallery, roof, antenna with a red light); a white
  fuel tank on cradles and a red pump; a lean-to with crates and a picnic table; a sign with a plane; a timber fence round the apron;
  the windsock. Houses are kept off the apron side (the check now reaches w = -W-56). checks/airfield-new-1.png, -2.png.
  - Known: a brook that crosses the runway is still drawn over the asphalt.

### Earlier (4.32.0, 20 Nov) — the user's second save (route over the island's summit at 94 %)
- **Route planner** (route.js): the cause was Maximum grade defaulting to 100 % and the last rung ("any grade") following the ground over
  the top. New ladder (`routeGrade` 4 %, `tunnelMax` 600 m in Settings › Track): 1) easy grade, soft penalty above it; 2) 2.25 × steeper,
  tunnels at 0.6 × cost; 3) tunnel mode, tunnels up to 3 × tunnelMax, grades ≤ 15 %; 4) a base tunnel up to 10 × tunnelMax, ≤ 12 %;
  5) the old rule capped at 30 % (with a message). Tunnels cost a little more past 200 m (capped) and never exceed the rung's limit
  (all modes now, not only Surface). Search budget grows with distance (≤ 160 k steps).
  - Tested (4 km hilly land, seed 4242, two villages 3.7 km apart, 133 m climb): Tunnels mode finds a 3.74 km line with eleven tunnels
    16-336 m (rung 2, 3 s). Scenic finds none for that pair (neither did 4.31). The user's 12 km island (a 1.7 km range in the way):
    nothing within railway grades in the search budget; it falls back to rung 5 (≤ 30 %) with the message to route in shorter legs.
  - Tried and reverted: 32 height bands in the search key (8 × more states: searches ran out of budget).
- **Route and track buttons explain themselves**: tapping Scenic / Direct / Tunnels / Surface / Start over / Follow ground / Even grade /
  Bridges / Tunnels / Bridge style shows a toast saying what it does (bench.js, `#buildBar` click listener).
- **Track building no longer rebuilds the world**: `App.trackChanged` compares the segments with the last time and rebuilds only the
  rectangle round the added or removed pieces (+110 m): heights restored from H0 there, `R.computeRenderHeightsRect`, and `R.updateTerrain(T,rc)`
  skips the stream rebuild and the road re-plan (`R._quickBounds`); roads are re-planned only when a road passes through that rectangle.
  Measured on the user's 12 km save (2048², 80 pieces, software GL): a piece 14.5 s + 5 s road re-plan → 2.0 s, no road re-plan. Still full:
  carve (0.26 s), normals (0.28), aux/normal/water textures (~1 s).
- **Running costs** (was "not in the game yet" in the statistics): € per km by vehicle (`Ledger.rate`: train 3 + 15 % per wagon, bus 1.2,
  double-decker 1.6, lorry 1.4, Staggerwing 6, Beaver 5) × `runCosts` (1, Settings › Trains); paid in € 50 steps, shown per year / last
  year / total with the profit. Tested: 10 km flight € 60.
- Other unfinished items noted in this file, still open: route planners for trains and planes; the grain arm swings across the track
  and the hopper doors do not open; station footprints inside villages are not reserved.

### Earlier (4.31.1, 20 Nov) — the user's save: "so many problems"
- Their save (12 km island, seed 20317) had Height map detail 256 (picked from the New game buttons): on 12 km that is 48 m cells: lakes as
  flat squares, streams drawn over grass, bridges over flat land, blocky shores (checks/user-save-48m-before.jpg).
- `gridN(p)` (gen.js): Height map detail is now metres per cell: Auto / 16 m / 8 m / 4 m. Old saves' grid sizes (256-2048) are read as
  before but never coarser than 16 m, at most 2048 cells, a multiple of 64. Their save now loads at 768² (16 m): rivers, lakes, coasts and
  villages as they should be (checks/user-save-16m-after.jpg). The land differs from what they had, so the few houses their villages grew
  and their one road land elsewhere.

### Earlier (4.31.0, 20 Nov) — flat lake shores
- `flattenShores(p,T)` (gen.js, called in App.generate after the water, before H0): lakes of 6 ha and more (not the sea) get a band of
  30 + 200 × shoreFlat m round them where the land is pulled toward the lake's level (never below it, + 0.4 m): h = lvl + (h - lvl) ×
  (d / band)^1.3; water cells untouched, so the lakes stay as they are. The setting is now "Flat shores (sea coasts and lakes)".
- Tested (4 km land, seed 4242, mountains 0.8, max height 600): rise over the first 100 m from the biggest lake: median 39 → 23 m, 80th
  percentile 69 → 38 m; villages by lakes 7-8 of 8 either way. checks/lake-shores-off-on.jpg.

### Earlier (4.30.0, 20 Nov) — relief variety, flat coasts, bays
- The "Trein" title is gone from the game screen (#hud keeps the clock, stats and money).
- **Low hills and mountains** (`reliefFn` in gen.js, applied after shapeHeight in genTerrain and the preview, before the big mountains):
  a large-scale mask (0.3 × world size) turns `reliefMix` (0.5) of the land into low rolling hills at `hillHeight` (0.15) of the height,
  with no rock there; the rest keeps its mountains. 0 = as before. Defaults on, so islands vary too.
- **Flat coastal land** (`shoreFlat`, 0.8, island maps): coastShape now works in three passes: the coast mask, a chamfer distance
  inland from the waterline, then the heights, the land rising over the first 40 + 380 × shoreFlat m (a coastal plain); rock fades there.
- **Bays** (`coastBays(p)`, `bays` 1): Mountain islands 1-3 per island, one island 2-5 round it: inlets reaching inland (1.2-1.8 ×
  their radius), narrowing toward their head, irregular edges. **Bay villages** (`bayVillages`, 1): sites by a bay's head score extra,
  and a bay with no village gets one on the best site round its head (up to a third of the villages). Tested (8 km Mountain islands,
  seed 4242): 14 bays, 5 of 16 villages at bays, all on the coast. checks/bay-village.jpg, relief-shores-bays-preview.png.
- These change the land: worlds made before keep theirs (the world file); new worlds get the new land.

### Earlier (4.29.0, 20 Nov) — breakdowns and fuel; New game choices
- **New game**: every dropdown in the folding groups is now a row of buttons (`.mm-chs`, `data-mc`, `MainMenu.chips()`), the chosen one in
  brass; sliders got a taller touch area. Tested on a 412 px phone: tapping sets the value.
- **Trains menu, off by default** (core.js, train.js `step`):
  - `breakdowns`, `breakdownRate` (per 100 km of running, 0.8), `repairTime` (the crew mends it themselves after 8 min): while running
    under power a random breakdown (a hot axle box, a broken spring, …) takes the pull away; the train rolls to a stop; toast.
  - `trainFuel`, `fuelRange` (km on a full tender at full power, 120): coal and water go down with distance × (0.35 + 0.65 × throttle);
    empty = no pull, toast.
  - Train list: "fuel n %" and the breakdown with minutes left; **Repair** (€ 1.500) and **Refuel** (€ 2.400 × the empty share) buttons
    until the stations exist (`Trains.repair/refuel`, costs in `repairCost/fuelCost`). Saved (`fuel`, `brk`, `bw`).
  - Tested: fuel falls while running, refuel and repair charge and restore. A breakdown during the short shunting test did not happen
    (rare by design); the code path is the same as the forced one shown in the picture.
- Picture: checks/newgame-chips-and-breakdowns.jpg.
- Next (the user's plan): repair and refuelling stations (water tower, coal stage, engine shed) that do this on the line.

### Earlier (4.28.2, 20 Nov) — glitch sweep (user: "look for glitches and fix them")
- Swept a land and a Mountain-islands world (4 km, seed 777): overview, village, street, station with a train, water low and high, night,
  mist, dusk, map view, store, New game, Saves, flying. No errors in the log on either.
- **Map view**: the "This year" list sat in the middle of a landscape screen and covered most of the map. It now folds to one line
  ("Show the list" / "Hide the list", `MapUI.fold`); on short landscape screens it starts folded and sits at the left under the HUD
  (`#mapList.side`). checks/map-list-fold.jpg (landscape folded/open, phone open/folded).
- Not glitches of the game (the test placed them by hand): a station put in the sea, the camera aimed inside an island.

### Earlier (4.28.1, 20 Nov) — water glitches ("a line or a square in the water")
Reproduced with low and grazing views on a lake (land map) and at the edge of a Mountain-islands map (checks/water-glitch-before.jpg):
- **Open-sea rings drew walls**: their vertices over the map read the water level of land cells (0) and stretched triangles from the sea
  down to the bottom. The rings now always sit at sea level (`l=uSwell.y` when `uLakeP.w>1.5`).
- **Squares between the rings**: the swell faded by ring spacing (a step at each ring boundary) and the FFT waves aliased on the coarse rings.
  Now the swell fades with distance from the camera (1.5-3 km) in the rings and in the map's own water alike, and the rings carry FFT
  displacement only within 0.5-1.1 km (their shading keeps the waves far out).
- **Gap at the map edge** (a white or sandy strip with a step): the map's water leaves its rim cells out and the rings stopped 3 m inside;
  the rings now cover the outer 2.5 cells. The rim cells count as sea in the water vertex shader (`wp`), and the board walls are not drawn
  round island maps with open sea.
- **Islands keep off the edge**: the coast mask fades out over 150-650 m from the map edge (all island styles; new worlds only).
- **Seam of the near 3D-wave patch** on lakes (a dashed line of slits): the patch's rim keeps its place (no sideways wave displacement there),
  the coarse water overlaps it by 3 m, and it has a 1.5 m skirt along its edge, drawn two-sided.
- Remaining: on the sea, at a very low camera close to the water, a faint dashed seam can still show near the camera. checks/water-glitch-after.jpg,
  water-lake-after.png.

### Earlier (4.28.0, 20 Nov) — 8 m detail, steps 2 and 3: drawn round the camera
- **Window** (`Tiles.update/loadWin`, called every frame from the main loop): 2 x 2 tiles (4 km, 512² cells) round the camera, chosen so the
  camera is at least 1 km from its edge; the four tiles are read from the device and put into an R32F texture (TU 22, `uFine`); missing
  tiles are zero. While it loads a pill "Loading the 8 m ground" shows (`#finePill`). Made or removed tiles reload it.
- **Patch** (`Tiles.patch`, `R.drawFine`, VS_FINE + the terrain fragment shader): a 1.5 km square of 8 m quads (192², setting `fineDetail`:
  off / 1.5 km / 2 km) centred a little ahead of the camera, snapped to 16 m, drawn when the camera is under 700 m above the ground. Its height
  is the coarse ground exactly as the coarse mesh draws it (`triH`: the same two triangles per cell) plus the detail (`fineAt` in GLSL_BASE:
  bilinear from the window, fading to 0 over the outer 15 % of the patch), so it meets the coarse ground at its edge. The coarse terrain
  leaves the square open (`uFineP.w` 1: discard inside half - 1.5 m).
  - **Shadows**: in the shadow pass the coarse ground sinks 8 m under the patch (fading in like the detail) and the patch is drawn into
    the shadow map (`VS_FINE_SH`); without it the coarse ground shadowed the fine ground wherever the detail cuts in (dark blobs).
- **Step 3**: trees and rocks (VS_OBJ, kinds ≤ 5) add `fineAt` at their foot (`uFineP.w` 3, set in R.drawVeg); `R.sampleHr` adds
  `Tiles.dAt` (the same detail as drawn, 0 outside the patch), so vehicles, people and the camera stand on the fine ground. Houses, roads,
  track and water are on protected ground (detail 0) and do not move.
- Tested (24 km, seed 4242, a quarter of tiles): no errors; the patch adds 74-148 k triangles; checks/detail-8m-*.png (off/on pairs,
  low morning sun). The relief is gentle (± a few metres, high-passed); stronger relief = raise `amp` in Tiles.refine.
- Not done: the water and roads do not use the patch (they need not: protected); the map view and far views show the 16 m ground only.

### Earlier (4.27.0, 17 Nov) — beams as light; 8 m detail tiles (step 1)
- **Lighthouse beams as light** (user: "make the lighthouse emit actual light … see it in the mist and clouds"): the four beams nearest the
  camera go into the frame uniforms (`uBeamP[4]`, `uBeamD[4]`, `uBeamC`; UBO 336-371, R.U is now 372 floats; `Coast.beamU`). `beams(W,N,surf)`
  in GLSL_BASE: a cone from the lamp (half spread + 0.006 rad), soft edge, falloff (1 - d/reach)/(1 + (d/0.3 reach)²). Used in `pools()`
  (every surface lit by lamps: ground, buildings, water), in the volumetric clouds (in-scatter ×2.2), the volumetric mist (accumulated along
  the ray), the billboard mist banks and the billboard clouds. The ribbons are brighter in mist (+1.5 × mist) and rain. Setting `lhLight`
  (Sea tab, 0-3). Tested at night in mist: strong warm shafts; a bank crossed by the beam takes its light.
- **Map edge**: the drawn rim cells now copy the cell two in (no shallow ridge, no beach line) and the sea floor past the edge starts at 40 m.
- **24/32 km**: the nearest terrain chunks get one quad per cell (`R.fineBase`), as near as 16 km looks. Tested 32 km: no errors, heap 1.2 GB.
- **8 m detail tiles, step 1** (user's choice: "true 8 m tiles in OPFS, in four batches or all at once"; new js/tiles.js, `Tiles`): for maps
  with cells over 8.5 m, each 2 x 2 km tile is refined to 8 m: bilinear 16 m heights + ridged relief in world coordinates (amplitude 0.6-6 m
  by slope and mountain mask) + the game's droplet erosion on the tile and a 16-cell margin (seed per tile, 0.6 × drops, ≤ 2 rockfall
  passes); the erosion change fades out over 12 cells at the tile edges; protected ground (village plots, roads, paths, track, water,
  shores below sea + 2 m, dilated one 16 m cell) is left exactly as it was, so nothing placed moves. Stored as Int16 cm differences in OPFS
  folder `detail-<world key hash>`, `t_x_z.bin`, 128 KB a tile. Saves page: "Make all of it" or one of four quarters, progress per tile
  in the loading card with the train; "Remove the detail".
  - The kept change is high-passed (minus its own 104 m running mean) so the refined ground does not sink or rise on average (the first
    try sank everything by metres); relief amplitude ×0.75, clamp ±5 m. Tested (24 km, seed 4242): a quarter of 36 tiles in 8.3 s; land
    tiles 5-44 % changed, gullies radiating down the mountains; checks/detail-tiles.png (grey 0, light raised, dark cut), detail-saves.png.
  - **Not drawn yet** (step 2: a fine terrain patch round the camera with the tiles streamed into a texture, normals from the detail, the
    coarse terrain cut out under it, a small loading pill), then step 3 (trees, rocks, vehicles and the CPU height sampling on the fine ground).

### Earlier (4.26.0, 17 Nov) — lighthouses, open sea, harbours, world file, New game settings, loading scene
User's answers this round: 32 km = "Generate full detail to OPFS, but load it into RAM/VRAM dynamically … a little loading bar when going far
away to load the next cell"; sea = "a realistic sea, use the current water model (a glass box is fine)"; size slider = fixed stops; world file =
everything generated.
- **New game** (main.js `MainMenu`): below the basics, every setting with apply world/water/veg/life in folding groups (`GROUPS`: Land shape,
  Big mountains, Erosion, Rivers and lakes, Coast and sea, Trees and rocks, Villages and countryside), built from PDEF (`buildMore`), value
  shown beside each slider, "Reset these to the defaults". World size is a slider with stops 1, 2, 4, 8, 12, 16, 24, 32 km (`SIZES`).
  - **24 and 32 km for now use the 2048² grid** (12 and 16 m cells, same memory as 16 km). Full 8 m detail streamed from the world file is
    the next step (task 77). Tested: see the 32 km line below.
- **Free flight from one airstrip**: the airstrip panel always offers "Fly from here (free flight, no cargo)" (`Air.freeFlight`).
- **Water on sea maps**: the FFT field stays tuned for the ocean, lakes and rivers (water not at sea level) get `lakeCalm` (0.3) of it, in the
  vertex displacement and the shading (`seaK()`; `uSwell.w`).
- **Open sea** (`P.openSea`, on): instead of the table, 8 nested rings of water round the camera (300 m to 38 km half-size, 64² quads each,
  snapped) drawn with the lake program; the height texture clamps at the rim, which is sea, so it is the same ocean with its swell (faded on
  the coarse rings). Past the edge the floor keeps dropping (`oDep`, 8-60 m). The map's rim vertices move only vertically and the rings
  overlap the rim by 3 m (no cracks); the rim cells (held at sea level in the data) are drawn 12 m below the sea (`computeRenderHeights`).
- **Coast** (new js/coast.js, after sea.js), on maps with a sea, from the seed after the villages:
  - **Lighthouses** (`lighthouseMesh`, from the user's four photos): granite slabs, a rough granite base (rows of stones), a whitewashed
    stone tower with rust streaks under the gallery, a doorway, narrow windows, the fog-signal bracket with a horn, cornice, black gallery
    with a 3-rail railing, octagonal lantern (lit glass at night, lens inside), black roof with a vent ball and rod. Placed on headlands
    (sea on 38-85 % of a 110 m ring, 2-48 m above the sea, 16 m back from the waterline, 300 m from villages): `round(sqrt(km²)/2 ×
    lighthouses)` per island over 1.2 km², 1-6.
  - **Beams** (`Coast.beams`, `R.drawBeams`, VS/FS_BEAM): at dusk and night, camera-facing ribbons along each beam (warm 1, .78, .42,
    soft across, fading with distance and spread) and a glare at the lamp that flares when the beam points at the camera; turning on real time.
    Settings (tab **Sea**): `lhSpeed` 1.2 turns/min, `lhBright`, `lhWidth` 2.6 m, `lhRange` 2600 m, `lhDiverge` 3.5°, `lhDouble`. The lamp
    also lights the tower (Life.lights).
  - **Fishing harbours** at villages with open sea within 420 m: a stone quay 40 m out (bollards, ladder, lamp, hut, nets, crates, pots)
    and 1-3 fishing boats moored alongside that ride the swell (`quayMesh`, boats in `Coast.build`).
  - **Seagulls**: flocks over each harbour and lighthouse and along the coasts, gliding with a few wing beats, banking; some sit on quays.
  - **Coastal villages**: village sites within 170 m of the sea score `coastVillages` × 1.3 extra (Life). Whales, dolphins and fish were
    already there (sea.js).
  - Tested (4 km Mountain island, seed 4242): 1 lighthouse, 6 harbours, 69 gulls; pictures by day, dusk and night.
- **Mountain islands**: island radius is now absolute (0.9-1.7 km × land share), so small maps get one proper island.
- **World file** (new js/worldfile.js, `WorldFile`, setting `worldFile` on): after the villages step, the land T and every field the villages
  step set on Life (found by comparing Life before and after) are written to the Origin Private File System as one gzip file: "TRW1", a JSON
  object graph with references (shared and circular objects come back as they were) and the typed arrays as one binary block. Keyed by every
  world/water/veg/life setting + format 1 (not the game version: a world stays as it was made). On start the file replaces generating: the
  save's track is carved in again (only when there is track), houses on track hidden, render heights rebuilt. `navigator.storage.persist()` is
  asked after writing. If it is missing, damaged or from other settings, the world is generated as before.
  - Tested (4 km): 27 MB packed in 50 ms, 9 MB on the device in 1.8 s; the reload read it in 0.2 s and built the world in 1.1 s instead of
    5.6 s, with the same villages, houses, trees and roads.
  - Saves page: **Back up the world file** (download .trw) and **Load a world file** (writes it to the device, takes its world settings,
    opens it; the track and trains of the current save stay). The compact save (localStorage, export/import) is the game itself, as before.
- **Loading scene** (`LoadScene`): in the loading card, a 50 × 50 m lawn with a ring of track (sleepers, rails), trees, a platform with a
  lamp, the black 01 with its tender running round, smoke puffs, the camera circling; drawn with the store's preview renderer between the
  generation steps (rAF). The bar moves as before.
- **32 km tested** (Mountain islands, seed 4242, 16 m grid): generated in 70 s on the test machine (villages 31 s), 51 villages, 16 lighthouses,
  44 harbours, 571 gulls, JS heap 1.36 GB (too much for a phone: the streamed full-detail version is next). The camera's far plane is now
  max(26 km, 2.2 × world size), or the map view of a 32 km world showed nothing. checks/world-32km-map.png.
- Pictures: checks/lighthouse-day.png, lighthouse-dusk.png, lighthouse-night.png, lighthouse-close.png, harbour.png, open-sea.png,
  open-sea-horizon.png, newgame-settings.png, loading-scene.png, loading-scene-phone.png, islands-preview.png.
- Limits: the beams are flat ribbons (seen end-on only the glare shows); they do not light the ground or the sea; boats do not sail; the
  world file of a 16 km world will be large (estimate 150-300 MB raw, less compressed) and is written in one piece.

### Earlier (4.25.0, 17 Nov) — mine complex, store page, DB 01 lock, airstrips ≤ 1 km, Mountain islands
- **Airstrips**: `AIR.maxDist` 1000 — the strip is placed within 1 km of the village that bought it (`bestSpot` radii 380–920). The map
  icon shows from the first strip (`icons()`: `list.length>=1`); with only one strip the mission panel says to build a second one elsewhere.
- **Store page** (js/fleet.js `Store`, css `#storePage`): a full-screen page (`body.storeOpen` hides the bars) with cards for the
  Beaver € 450.000, the DB 01 118 € 350.000 and the double-decker € 300.000. Each card has a live 3D preview (`Preview`: its own WebGL2
  canvas and shader, hemisphere + sun, specular by mat; drag to rotate, idle spin). Beaver: body + prop + people + surfaces + wheels;
  double-decker: `RVMesh.bus(2)`; 01: `loco01Mesh` + `tender01Mesh` coupled.
  - **DB 01 locked** until bought (`Fleet.unlocks.loco01`); the loco picker shows "🔒 01" and opens the store. Saves that already run an 01
    unlock it (`Trains.load`).
- **Mine** (from the user's reference picture; `mineMesh(kind)` in train.js, local +x toward the village, plot ±17 × ±13):
  - Rock face of weathered crags (jittered, stretched icospheres, grey-brown), a few strata columns, shoulders along both sides, loose rocks.
  - Main adit: masonry arch, timber frame, "SHAFT" sign, lantern; an old boarded adit beside it; dark tunnels behind.
  - Narrow-gauge track from the adit to an intake platform with a hopper; crusher house (stone base, dark timber upper floor, gable roof
    with dormer, lit windows, iron stacks) with a lean-to; chutes to feed bins; engine house with boiler, two tall stacks, engine bed and
    a turning **flywheel** (`mineFlyMesh`, kind 11); heaps of waste, coal and ore, barrels, crates, timber, lamps, gate sign.
  - **Working loop** (`Life.mineWork(m)`, 44 s, phase from m.x): 4 loaded carts (`mineCartMesh`, `mineLoadMesh(kind)`) are pushed out of the
    adit by a miner (0–12 s), two men shovel them empty into the intake one by one (12–26 s, ore particles), the empty train goes back
    (26–37 s) and in. Also an engine man and a miner at the portal. Smoke from four stacks.
  - **Ore station** (`oreYardMesh`, R.veh 31): a three-bin "ORE HOPPER" on trestles with X-bracing, iron bands, funnels and chutes every
    4 m down to the wagons, walkway with railing, stairs, lantern, sign, and a covered conveyor gallery up from the mine side. While the
    mine is owned and the bins are not full, ore lumps ride up the belt; the heaps in the three bins grow with the stock.
- **Mountain islands** (map style `peaks`, New game → Mountain islands): `peakIslands(p)` places 2–16 islands (7 on 8 km) from the seed,
  each an ellipse with a wobbly coast; `bigMountains` raises one peak per island (bigMtnHeight × 0.62–1.1, base ≤ 0.66 R) and
  `coastShape` cuts the coast round each island. Land share follows the Island size slider (≈ 20–35 %). **Sea only**: country roads are not
  planned between villages on different islands. Tested seed 4242 (8 km): 7 islands, 16 villages (4,3,2,1,4,2,0 per island), generation 40 s.
- **Large maps (advice only, nothing built)**: see the reply of 17 Nov — coarse 32 km plan + full detail in tiles near the camera.
- Pictures: checks/store-desk.png, store-phone.png, mine-carts-shovel.png, mine-flywheel.png, mine-wide.png, mine-m*.png, peaks-map.png, peaks-island*.png, peaks-preview.png.
- Limits: the mine carts run on a fixed timer, not tied to the ore stock; the crusher has no moving parts inside; Mountain-island villages
  are not guaranteed on every island (one island had none in the test).

### Earlier (4.24.0, 16 Nov) — DHC-2 Beaver amphibian, seaplane jetties, camera after driving
- **DHC-2 Beaver** (new file js/beaver.js, after plane.js): bought in the store for € 450.000 (`Fleet.unlocks.beaver`, saved).
  - Model `beaverMeshes()` from the user's four photos of N67684: chrome yellow; orange sweep on the cowling running back as a stripe along
    the lower fuselage with dark pinstripes; orange wingtip bands, lift struts, fin band and tailplane tips; "N67684" in orange with a
    dark outline (canvas letters as quads); 3-blade grey prop with white tips and a chrome spinner; 9-cylinder Wasp Jr behind the lip;
    windscreen, cockpit door, cabin windows with frames; interior, pilot and passenger.
  - Floats: aluminium V hulls with a step, white decks with dark walkways, bow bumpers, water rudders; N strut forward, ladder strut aft,
    spreader bars, wires.
  - Amphibious gear (from the Turbo Beaver photo): nose wheels swing up/forward into the float bows (+95°), mains up/back beside the floats
    (−100°), animated with `gearPos` (4 s). Parts in `BEAVER_PARTS`; `R.beaverMesh` is built on first draw.
  - Spec `PLB`: span 14.64, S 23.2, 2300 kg, 336 kW, cd0 0.034, a0 −0.07 (cambered wing), static thrust 6400 N, inertia [6500,11000,8200].
  - **Plane generalised**: `Plane.kind` ('stag'|'beaver') and `Plane.K` (PL or PLB) replace the old global `PL.` inside `Plane`;
    `Plane.choose()` asks which plane to fly once the Beaver is owned (Menu → Fly a plane, main menu Fly).
  - **Water** (`Beaver.contact`): 8 keel points per float. Each point gets buoyancy 7270·d, planing lift 38·d·v², vertical damping,
    drag along the float d·(6v² + 160·v·e^(−(v/11)²)) (planing about 6:1, plus a hump near 10 m/s), keel side force, and water rudders at
    the sterns at taxi speed. `Beaver.waterY` follows the sea swell (`Sea.height`). There is spray from the bows and steps.
    - Wheels down on water above 7 m/s noses over.
    - Floats on hard ground slide (crash above 3.5 m/s sink).
    - The 4 wheels work only on land, the nose wheels steered by the rudder pedals.
  - Tested (seed 4242):
    - at rest, a draft of 0.33 m at the step and 2.3° nose up;
    - water take-off in 21 s and 389 m, lift-off at 125 km/h (the draft falls from 0.33 to 0.03 m on the step);
    - a firm water landing (2.9 m/s sink) settles and stops;
    - wheels down on the water noses over;
    - a runway take-off with the wheels down in 14 s and 367 m;
    - right water rudder turns about 6°/s at taxi power.
- **Seaplane jetties**: village upgrade `jetty` (⚓, € 80.000, any level) when the Beaver is owned and `Air.jettySpot(v)` finds a shore
  within 750 m with 1.2 m of water 24 m out and a straight run of 600 m of open water.
  - Stored in `Air.list` with `water:true` (saved with `w,sx,sz`).
  - `Air.jettyMesh`: plank walkway on piles, a floating T-head 18 m across with tyre fenders, a shed and a number board.
  - `stripAt` finds a jetty when the Beaver is on the water within 32 m; crate jobs as for airstrips. Missions with a jetty fly the Beaver.
  - The Staggerwing never spawns at a jetty. Tested: 10 of 16 villages offered one; a crate load at the jetty works.
- **Statistics**: `Ledger.beaver` beside `Ledger.plane` (Planes tab lists both); income/crates/flights/km go to the plane being flown.
- **After driving** (`RoadVeh.stopDriving`): the free camera starts exactly where the driving camera was and glides out over 1.8 s to
  48 m and pitch 0.5 (`zoomOut`), then follows the vehicle. Tested: the eye moves 1.3 m at the switch, then dist 2.4 → 48 smoothly.
- Pictures: checks/beaver-front34.png, beaver-side.png, beaver-rear34.png, beaver-nose.png, beaver-wheels-down.png, beaver-cockpit.png,
  beaver-flying-orbit.png, beaver-runway.png, beaver-jetty.png, beaver-at-jetty.png.
- Limits: the floats have no wheel wells cut into them (the retracted wheels sit in the open, as on many amphibians); no wake trail, only
  spray; the cabin interior is simple.

### Earlier (4.23.0, 16 Nov) — fleet: place on a road, route planner, map tabs, statistics, store, solid houses
New file **js/fleet.js** (loaded after wild.js): `Ledger`, `Fleet`, `FleetUI`, `MapUI`, `StatsUI`, `Store`.
- **Adding a bus or lorry** (Build → Roads → Add bus / Add lorry; "Add double-decker" is gone from the menu): `Fleet.startPlace` sets
  `Roads.tool='spawn'`; the next tap within 30 m of a road (`Roads.tap` → `Fleet.placed`) opens the planner. Nothing is bought yet.
- **Planner** (`FleetUI`, #fleetPanel), List or Map (switchable, the selection is kept):
  - Destinations: known villages; lorries also owned sawmills and wood workshops (`Fleet.cands`). Places without a stop get one when
    bought (a village stop via `Explore.autoStop`, € 8.000; a loading bay with its access road at an industry slot, € 12.000).
  - Buses: the shortest round trip by road (all orders up to 8 stops, else nearest-neighbour + 2-opt), starting at the stop nearest the
    vehicle. Lorries: the order they were ticked in, ↑↓ to change, a "Shortest order" button; each stop shows what it makes (/min) and takes.
  - Each leg: road distance, driving time (`legT`: L/11 m/s × 1.15 + 9.2 s), stop time (8 s bus, 11 double-decker, 10 lorry, 36 at a bay).
  - Estimate (`Fleet.estimate`): one round followed three times. People pile up at each stop at the game's rate (0.05·people·(1+0.9·level)/s,
    capped 16+12·level) for the round's time, split between the vehicles serving that stop; it boards what fits; fares by `Money.fare`
    (distance, trip time). Lorries: `Goods.src` rates, the lorry's own loading rules, pay units × km × rate. Warnings: more waiting than
    fits (add a vehicle), shared stops, legs with no road.
  - Map: rings round every candidate (gold with its number when chosen), the route in white over the roads, the start as a square; tap
    toggles; eyes per other route. The camera frames the area.
  - Tested against the simulation (seed 4242, 5 stops, 17.5 km): estimate 32:00 min and € 25.4k per round; simulated rounds 30:41 min and
    € 28–30k (rounds 2–5). So time +4%, income about −12%.
- **Map** (#mapBar): tabs All · Buses · Lorries · Trains · Planes (`MapUI`), store icon, close. Per tab a list (#mapList): each route with
  its colour (golden-angle hues: buses blue–violet, lorries orange–red, lorries dotted), an eye (SVG `eye`/`eyeOff`, `o.mapHidden`) and a
  list button (statistics). "+ Add bus/lorry" from the list. All: this year's income per kind.
- **Statistics** (`Ledger`, `StatsUI`): per bus, lorry, train and the plane: income, passengers, goods (units), km, rounds, stops served
  (plane: crates, flights). Columns this game year, last game year, in all, plus income/km, income/round, passengers or goods/round. Levels:
  seats taken / load %, people or goods waiting along the route, time of a round (now and average). Running costs show "—" (not in the
  game yet). A sample every 60 s of play, at most 360 per vehicle (older pairs merged). Game year = 4 seasons × days per season, counted
  from the clock (`Ledger.days`). A tap on a number draws its graph at the top of the panel (running totals; levels as sampled), with a
  readout under the finger.
- **Store** (`Store`, map bar): the double-decker for € 300.000 unlocks buying double-deckers (bus/double-decker choice in the planner);
  existing buses stay. `Fleet.unlocks` is saved.
- **Saved**: `fleet:{unlocks,days,simT,plane,planeHid}`, and per bus/lorry/train `led` and `hid`.
- **Houses are solid** for a vehicle you drive (`RoadVeh.hitsHouse`: 7 points of its outline against each plot less 0.8 m): it stops
  against the wall, rocks back, clunks. Tested: a lorry driven at a house stops at the garden edge; 0 of 2142 points along all village
  streets are blocked. The "Into the water" toast is gone.
- Pictures: checks/fleet-planner-list.png, fleet-planner-map.png, fleet-lorry-planner.png, fleet-map-buses.png, fleet-stats-graph.png,
  fleet-store.png, fleet-map-phone.png.
- Not done / limits: running costs; the plane's route has no planner (one plane); trains have statistics but no route planner. Lorries
  carry at most 4 of each kind per stop when loading (the existing rule), so their warning about goods piling up shows often.

### Earlier (4.22.0, 15 Nov) — country roads planned in steps (the user: the tunnels and bridges "don't look good, make sure they really work")
The old planner chose the route, the bridges and tunnels and their heights in one A* search; later steps patched round its choices (portals
moved inward, profiles shared, clash re-plans) and tangles followed (one road threading four tunnels through one hill, a lorry stuck at a
junction). At the user's request it was rebuilt as separate steps in a new file, **js/roadplan.js** (`RoadPlan`, loaded after life.js;
`Life.roadPlan` just calls `RoadPlan.plan`). Each step has its own output and can be checked alone:
1. **route** (`RoadPlan.route`): grid A* (cell 6–18 m, 16 directions, turn cost for long legs). Cost per metre: 1 on easy ground, 110·(g−0.05)²
   to 10%, steeper +4+30·(g−0.1) (what a structure or deep earthworks would cost), water +9, roads already laid ×0.45. Houses blocked; round
   the tunnels already planned, cells at another level are blocked (portal areas). **Straight crossings**: where the next step is steep or
   wet, straight legs up to 400 m are offered, costed as step 3 would cost them; the route only promises the leg stays straight.
   `split`: where the route runs on the network nothing new is built; each new piece ends on the network at that road's height (a junction)
   or at a village street end.
2. **shape** (`shape`): the grid path simplified to straight legs (within 0.55 cell of the path, clear of houses), joined by circular
   curves (radius up to 90 m, down to hairpins); a straight crossing is never simplified or eaten by a curve. Sampled every 2 m; each
   sample knows its distance to the nearest curve (`SD`).
3. **profile** (`profile`): dynamic programme every 4 m over heights 0.4 m apart (±150 m round the ground smoothed over ±200 m), grade ≤ 10%.
   Per sample: open road costs 0.08·d² (fill) / 0.07·d² (cut); a bridge (d ≥ 6.5 m, or deep water) 6 + 0.04·d per m and 50 to start;
   a tunnel (d ≤ −11 m) 14 per m and 350 for its portals; no bridge straight into a tunnel. Bridges only where SD ≥ 3 m, tunnels only where
   SD ≥ apron + 8 m (straight approach). Where a structure is not allowed it stays open (embankment, ford over shallow water, causeway,
   deep cutting). Then: structures straight between their ends, open road smoothed (±14 m) and held to 10.5%.
4. **labels** (`cleanRuns`, `tunnelClash`): each 2 m sample is 0 open, 1 bridge, 2 tunnel. Tunnels under 40 m and dry bridges under 8 m
   become open. A tunnel whose portal area holds an open road at another level (its own further on, or any road laid) or a bridge end closer
   than the apron + 6 m is forbidden there and step 3 runs again (up to 6 times).
- Output per piece: `p` (polyline; a structure is one straight segment), `sf`/`sy` (as before), and **`prof` {X,Z,Y,K,C}**: the 2 m profile
  that everything downstream reads. `Life.buildRoadCarve` now only copies the profiles into `rc`, builds `Life.tunnels` from K = 2 runs
  (`RoadPlan.tunnelsOf`) and calls `carveRoads`. Roads with no plan (the castle lane) get `RoadPlan.groundProfile`.
- **Tunnel portal kit** (`roadPortalDims(cs)` in track.js, used by both `carveRoads` and `R.buildPortals`): a fixed footprint from the cell
  size. The cells round the mouth are left out of the drawn ground exactly (T.hole = 2, aux alpha 254, `texelFetch` discard in FS_TERRAIN);
  low in front of the face, at the block top behind it, so no drawn triangle leans into the opening. A headwall block (face with arch,
  voussoirs, pilasters, cornice; buried in an earth collar) covers them behind; a gravel apron with stepped side walls in front. On 8 m cells
  the face is 32 m wide, apron 17 m, block 18 m deep. Tube: 7 m wide (two lorries), pale tiled walls, lamps every 20 m.
- Fixes found by the pictures: the camera was lifted above the hill inside a tunnel (`Cam` ground now the tube floor there); the lorry's cab
  view sat inside the cargo box (now just ahead of the windscreen over the bonnet); bridges and tunnels counted as off the road for speed
  and the HUD; `RoadVeh.gy` uses a mouth cell's own height (the drawn mean there is under the apron).
- Tested (seeds 4242, 39536, 777, 1234; 4/8/16 km): every link routed (8 km: 15/15 and 22/22; 4 km 9/9; 16 km 33/33), no errors. Open road
  cut/fill within about ±15 m (was up to 68 m at the start of this rewrite). Seed 39536 (8 km, 3 big mountains, 10 villages): 99 bridges
  in all (8 planned, viaducts up to 314 m long and 165 m high), one 90 m tunnel; a lorry driven by the real driving code goes through it
  and out (407/410 path points, top 94 km/h, largest height change per 0.05 s step 0.5 m); 0 samples of ground inside the tube; one
  height step over 1 m on all country roads (2.75 m, a small stream bridge's hump). 16 km villages step 45 s (was 40 s).
- Honest limits: tunnels are rare (detours are usually cheaper with these costs: 0–1 per 8 km map). The tunnel inside reads brownish dark
  in the renderer's lighting. Ground still stands up to 1.1 m over the road edge beside some village plots (the road's retaining wall
  covers it). The castle lane is unplanned and steep at the summit (a 3.8 m step there).
- Pictures: checks/road-tunnel-portal.png, road-tunnel-portal-above.png, road-tunnel-cab.png, road-tunnel-chase.png, road-viaduct.png,
  road-viaduct-drive.png, road-plan-map.png (all roads coloured: white open, red bridge, blue tunnel), road-plan-gorge.png.

### Earlier (4.21.0, 15 Nov) — the user's phone log (16 km island, exploration): roads, airstrips, crash, sound
- Sound (js/audio.js):
  - The speaker cycles: sound and music → sound only → off. The choice is kept in localStorage `trein.sound`.
  - Build, Drive and the whistle call `Sfx.autoStart()`, which does nothing when the choice is off. Before, those buttons called `Sfx.start()` and so the music came back.
  - The music checks `Sfx.pref()!=='sfx'` too, so a save's `music:1` cannot override "sound only".
- WebGL crash (context lost right after a second 16 km world in one session):
  - Leaks fixed: `R.uploadVeh` meshes freed by `R.freeMesh` (the VAO does not own its buffers): crossings, docks, the table, airstrip meshes, the ghost and the crates.
  - `uploadWorld` deletes the old world's six big textures before making the new ones (about 130 MB on 16 km; both used to exist at once).
  - The existing recovery (save on loss, reload on restore) is unchanged.
- Village names: 64 names plus Groot-/Klein-/Oud-/Nieuw-/Hoog-/Laag- variants (`villageName(i)`). The 48 villages on 16 km used to repeat names, which broke exploration (known by name).
- Lorry: top speed 26 m/s × 0.75 (about 70 km/h) on the road, acceleration 3.0. The exploration intro now explains the lorry → find villages → earn loop, and the first discovery says to tap Back so the lorry earns.
- Country roads (js/life.js `roadPlan`, the link loop in genSteps):
  - Kruskal over all pairs within 6 km, shortest first. A failed route tries the next pair, so the network stays connected (the log line "country roads: … separate networks").
  - The planner is grid A* (cell 6–18 m, ≤ 95k cells, margin 300–900 m) with 16 move directions (knight moves let a road climb at a shallow angle, so switchbacks form). Grade is free to 5%, cost 110·(g−0.05)², hard limit 13%. Houses and water are blocked.
  - Where a step meets water, a house or a grade above 9%, straight jumps are tried in the 8 main directions:
    - bridge: ≤ 260 m, ≤ 70 m high, deck grade ≤ 7%, ground below all the way; cost 6/m + 50;
    - tunnel: ≥ 50 m, ≤ 400 m, cover > 10 m; cost 14/m + 300.
  - Road objects carry `sf` (per segment: 0 road, 1 bridge, 2 tunnel), `sy` (end heights), and `span`/`tun` flags.
  - `findBridges` makes planned bridges (`planned:true`, `via` = height) and `Life.tunnels`. Spans are not painted on the ground (coarse or fine field) and nothing is cleared over a tunnel.
  - Vehicles use `Life.tunY` in tunnels (`RoadVeh.gy`, bus drawing).
  - buildings/bridge.js: `via > 8` makes a viaduct (13 m spans springing high, piers 1.8–4.2 m).
  - `R.buildPortals`: a stone face, arch ring, dark tube, cornice and wing walls.
  - Tested: 8 km with big mountains, 16 villages on one network (15/15 links); 14 bridges up to 69 m; 3 tunnels (71/197/134 m).
- Roads on big maps: the coarse road field is 5.3 m/texel on 16 km, coarser than a road, so roads showed as dashes. `R.updateRoadFine` adds a fine field (2048² at 1.25 m, 2.56 km) round the camera: rebuilt when the view moves 600 m or roads change, TU 31, `uRoadFW`, blended in FS_TERRAIN.
- Airstrips (js/air.js):
  - The line stays straight (≤ 3%). Higher ground is cut; lower ground is filled up to `AIR.fill` (6 m); deeper, the runway stands on a concrete deck with a fascia and square piers every 15 m.
  - Refused only for cuttings over 60 m, piers over 45 m, lakes or the sea.
  - `Air.deckAt` is ground for the plane (`Plane.groundAt`).
  - `R.dryWater` pushes stored water surfaces under cut ground (water showed on a cut slope).
  - Tested: a spot with 56 m relief is accepted, 40% of the runway on piers up to 33 m, the plane on the deck.
- Wildlife (js/wild.js): deer (stags with antlers), wild boar, foxes, rabbits (field edges) and crow flocks (circle over woods, land on fields, lift off).
  - Graze, wander, and flee from buses, lorries, trains and a low plane. Simulated within 1.5 km, drawn within 900 m (rabbits 350 m) with the vehicle shader.
  - Counts scale with map area (4 km: 26 deer, 18 boar, 6 foxes, 20 rabbits, 4 flocks).
- Driving by hand into water (js/roadveh.js driveStep, gy): no longer stopped. The vehicle floats like an amphibian (`b.swim`): its body 0.9 m under the surface, at most 5.2 × 0.75 m/s, throwing spray particles. Tested: a lorry crossing a lake keeps y = water − 0.9 while the bed falls from 29 to 19 m.
- The user's 16 km island (seed 99719): 48 villages with 48 unique names. One road network of 55 links (55/55 routed), 71 bridges and 9 tunnels (61–364 m). The villages step takes 40 s (it was 42 s). Wildlife: 172 deer, 157 boar, 40 foxes, 112 rabbits, 20 flocks. Roads show solid with hairpin switchbacks up hillsides (checks/roads-16km.png).
- Pictures: checks/roads-viaduct-tunnel.png, checks/airstrip-concrete.png, checks/wildlife.png, checks/roads-16km.png, checks/drive-through-water.png.

### Earlier (4.20.0, 15 Nov) — exploration mode, UI layout, moon, God rays, classical music, controller
- Controller (js/plane.js PlanePad): left stick X = rudder (added to LB/RB), right stick X = roll, right Y = pitch, left Y = throttle. The other buttons are unchanged.
- Moon (js/render.js sunState/atmos, FS_SKY):
  - Lower arc: 6–30° at night.
  - Phase: an 8-day cycle, `R.moonPhase()` = (Weather.days + time/24)/8 + 0.36. A new game starts waxing gibbous.
  - Sky disc: a lit sphere (uMoonPh.x = phase angle; the light vector `l` points from the moon to the sun), noise seas, earthshine, and a halo scaled by the illuminated fraction.
  - Moonlight (the key light at night) is silvery, ×(0.25 + 0.75·illum). The water glitter and the shadows follow the moon.
- God rays (Settings → Look, `godRays` 0–1.5, default off). Post pass in R.post:
  - FS_RAYMASK at quarter size: sky pixels (depth = far) near the key light's screen spot, luminance above 0.7.
  - FS_RAYBLUR twice (48 steps, decay 0.97).
  - Added in FS_TONEMAP (uRays, TU 29, uRayC). Moon rays ×0.7.
- UI layout (js/uilayout.js, Settings → UI tab, loaded right after core.js):
  - 14 groups (UI_EL). Each has x, y and size for portrait and for landscape (`ui_<k>_<p|l><x|y|s>`), plus `uiText`. The headings come from a new `head` field in def().
  - Applied with the CSS `translate`/`scale` properties (they stack on the existing transforms), refreshed on resize and every 0.8 s for late-made panels.
  - Every font size in css/trein.css is `calc(Npx*var(--txt,1))`.
  - Edit layout: drag groups (capture-phase pointer handlers; clicks are swallowed), tap one and use the Size slider, Text slider, "Show all controls", reset, Done.
  - The three corner buttons now sit in #cornerBox.
- Exploration mode (js/explore.js; new game checkbox #mmExplore; P.exploreMode, P.exploreRadius 100–2000 m, default 500, Settings → Life):
  - Mask: Uint8 N² (16 m cells, 128–1024). Soft-edged discs are stamped every 0.25 s round buses, lorries, trains and the plane (radius × up to 2.5 with height).
  - Texture TU 30 (sub-rect uploads). FS_TONEMAP rebuilds world positions from depth (uInvVPt) and mixes in drifting mist (uNoise3) on unexplored pixels. So the 3D view and the map are both covered; the sky is not.
  - Start: village 0 is known and gets an automatic bus stop. The intro banner shows the loop.
  - "Add bus" with one stop makes an explorer bus (b.explorer) that waits.
  - Discovery: a village is discovered when its centre is uncovered. It is stamped clear, gets a bus stop (all-stops buses pick it up), a banner with "Show me", and a log line.
  - Hidden in the mist: village labels, industry markers, map symbols, upgrade notes. Building and bus stops are refused there.
  - Saved as `snapshot.explore = {N, rle, known}`, a few hundred bytes. Switching it on mid-game makes a fresh mask round village 0.
  - Also: New game now clears airstrips (it did not before).
- Classical music (js/classical.js, after music.js):
  - 13 public-domain pieces (PIECES: Beethoven ×2, Mozart ×2, Bach ×2, Pachelbel, Brahms, Grieg ×2, Satie, Strauss II, Dvořák). Written as melody tokens ("C#5:3") and chords ("F#m:2", lengths in beats) with an accompaniment style (waltz, alberti, elise, pulse, arp, arp3, pad, stacc, gymno). Built into timed events and played on the Music synth instruments.
  - `musicMix` (Settings → Sound): mix (100–180 s of generated music between pieces), classical only, generated only.
  - The generated music hands over at a phrase boundary (`Classical.want`).
  - Music manager (#musicMgr, from Settings → Sound and the sky sheet "♪ Music…"): now playing, Skip, the mix setting, and a switch and ▶ for each preset and piece. Blocks are kept in localStorage `trein.musicBlock`. ▶ on a preset pins it for 150 s (`Music.pin`).
  - The pieces are written from memory, so some inner bars and harmonies may differ from the scores.
- Tested headless:
  - The pad mapping.
  - Moon phases, God rays at day and night.
  - The UI editor: portrait drag/size/text, landscape unaffected, clicks blocked while editing.
  - Exploration: the intro, the explorer bus, driving to Bergen and discovering it (banner, stop, the bus got 2 stops), the map, save and load (identical mask and known villages).
  - Music: ▶, block, the mix hand-over, Skip, all presets blocked; offline renders of three pieces.
  - Not tested: a real phone, a real controller, the sound by ear.
- Pictures: checks/moon-phases.png, checks/godrays.png, checks/ui-layout.png, checks/explore.png, checks/music-manager.png. Samples: checks/music-*.mp3.

### Earlier (4.19.0, 14 Nov) — the user's 16 km island had no sea; route modes; hold to route; loading bar
- Island sea gone on big maps (js/gen.js genWater):
  - The terrain and the preview had the ocean (58% of a 16 km island), but genWater lost it.
  - Cause: the outlet gorge of a coastal lake whose level is below sea level walked across the flat filled sea and trenched through the board's rim (rim cells down to -136 m), so the ocean drained over the edge.
  - Fix: an outlet stops where it reaches the sea component, and the rim is reset to sea level after the gorges. Checked on the user's state (seed 60302, 16384 m): sea-level water went from 0% to 58%.
- Loading bar (js/life.js, js/main.js, css):
  - Life.generate is now a generator, `genSteps(T)`, with `yield [frac,label]` at each stage (per village, per country road, fields, windmills, farms, mines, clearing). `generate(T)` still runs it in one go for the other callers.
  - App.generate steps through it and updates the bar every 40 ms. The stage weights changed: villages take 62–96% of the bar (they are about a third of the time on 16 km).
  - The bar has a sweeping highlight. It is a compositor animation, so it keeps moving even while one step holds the page.
- Route planner (js/route.js), rebuilt for easy grades. The user asked for spiral climbs on big mountains and steep runs only as a last resort:
  - Grade cost: free up to GC; above it each step costs `STEP*GW*((grade-GC)/GC)^2` (GW 2.5 scenic/surface, 1.8 tunnel, 1.0 direct).
  - The heuristic is height-aware: `max(distance, |dy|/GC)`, weighted ×2 (greedy). A big climb therefore winds along the flank.
  - Each step may end following the ground, or at the easy grade (cutting/bank/tunnel/bridge). Tunnel mode also has an even grade toward the destination's height.
  - The key carries a 12 m height band (mod 4), so one spot can be crossed at two heights.
  - The end join needs the height to be reachable.
  - The profile follows the heights the search chose (`res.tgt` → `profileFollow(..., sm.tgt)`), not the bare ground. Tunnel mode smooths them over ±160 m. The smoothing window now shrinks at the ends; this removed a start spike of up to 87%.
  - Ladder (`planRoute` → `planRouteOnce`): GC 5% (budget 90k + 300 per m of climb, up to 200k), then 9% (70k), then any grade (the old rule, 90k). `res.steep` > 0 adds "No line at easy grades was found, so this one climbs more steeply" to the message.
  - Modes: Scenic, Direct, Tunnels (tunnels cheap; a tunnel mouth's cutting never costs more than the tunnel), Surface (earthworks dear; the A* state carries the tunnel/bridge run, at most 50 m of tunnel and 100 m of bridge). Tunnels and Surface are track only.
  - Measured on a 4 km world with a 900 m big mountain (`RT_TUNE={dbg:1}` makes the search store its best partial path in `RT_PATH`/`RT_DBG`):
    - Ridge, 900 m along the flank, level ends: the old planner peaked at 89% in every mode. Now every mode is at most 5.3%. Tunnels finds a 654 m tunnel.
    - Climb, 300 m up within 800 m: the old planner made 812–873 m at 77–81%. Now Scenic and Surface wind 2.9 km at mostly 9% (peak 17–18%), out and back round the mountain's shoulder rather than a tidy spiral. Tunnels and Direct fall back to the last rung.
    - Open: true spirals and loops (helix on viaducts) are not produced. The 5% rung rarely succeeds on climbs over about 150 m, because the search runs out of budget or climbs the wrong hill (the heuristic counts any height gained). A coarse pre-pass that finds the slope to climb could fix this.
    - A destination on a cliff-sided butte (140 m) finds no easy line and falls back: correct, as only a helix on viaducts would do.
  - Search speed: about 45 µs per step without rendering (10.5k steps in 0.48 s). The worst case is all three rungs failing (about 290k steps).
- Hold to route (Build.holdBegin/holdEnd/holdRoute, camera.js): in the Route tool, once a start is tapped, holding a spot for 0.55 s fills a ring (#holdRing, SVG stroke animation) and routes from the start to that spot. The start is kept, so you can try one destination after another. Moving more than 12 px, a second finger or an early release cancels it.
- Pictures: checks/route-grades.png (contour map, old vs new, coloured by grade), checks/hold-to-route-ring.png, checks/island16-sea.png.

### Earlier (4.18.0, 14 Nov) — ocean swell, sea life, airstrip missions, roll on the left stick
- Controller: roll moved to the left stick X (with throttle on left Y); the right stick is pitch only. Every other button is unchanged (`Plane` pad code in js/plane.js).
- Parking brake: ground spawns set `parkBrake`; it releases on its own when throttle goes above 8% (and clears a full brake left over from the button). Tested: 50% throttle → brake 0, plane moving.
- Airstrips (js/air.js):
  - Built from a level-2 village (town): the village panel's airstrip upgrade, or Build → Roads → 🛩️ Airstrip. If no town is eligible, a toast says why.
  - Placement ghost; tap to move, rotate, ✓ to build. The ground is graded under the strip (least-squares line, ≤3% slope, raised over streams); lakes and the sea are refused.
  - Strip length is now 600 m (`AIR.len`) so there is room to land.
  - With two or more strips, each strip gets a tappable ✈ icon (with its colour number). It opens a destination list (`#airMis`) with distance and pay; picking one spawns the plane on that strip with 8 crates for the destination. Pay only on landing and stopping at that strip; +25% for a touchdown below 1.5 m/s (+10% below 3 m/s).
- Ocean (js/sea.js, WAVE_GL in js/objshaders.js):
  - New setting `oceanSwell` (0–20 m, default 4). Five Gerstner waves on the sea cells only (lakes keep their own waves), faded in shallow water. Height scales with wind and storms (`Sea.amp()`). The same formula runs in JS (`Sea.height`), so the animals ride the waves.
  - Raised maximums: lake waves 7.5, chop 3, wave strength 4, foam 4.
  - Sea life: 6 whales (surface and spout, dive with flukes, sometimes breach), 4 dolphin pods (porpoising, follow the plane when it flies low over the sea), 8 fish schools under water with fish jumping.
- Tested headless on an island world (seed 777, 4096, swell 12 → 10.6 m): both airstrip sites accepted, icons shown, mission paid €308 for 1.2 km with the smooth bonus, pad mapping checked, shaders compile. Not tested: a real controller, a phone.
- Pictures: checks/ocean-swell-sealife.png, checks/airstrip-missions.png.

### Earlier (4.17.0, 14 Nov) — airstrips, cargo flights, compass; controller UI; bus routes fixed (user's save + log)
User's choices: airstrip at village level 2, placed by the player; pay by distance on landing, with visible unloading/loading of cargo.
- **Bus routes through lakes** (the user's save): three stops were 38-144 m from any road (their roads had gone, probably a station
  road), so `roadPath` found nothing and the fallback `Life.routePath(...,{bridge:true})` crossed water, and for long legs the grid
  (max 280 cells) ran out and the path ended in a straight line. Now: `Buses.fixStops()` (called when the road graph is built) moves a
  stop more than 25 m from the roads onto the nearest dry road node within 250 m (log + toast); `plan` follows the road network as far
  as it goes (nearest nodes within 900 m) with cross-country only to reach it; `Buses.cross` tries dry routes first (margins 140 and
  700 m, cell size growing with the distance) and bridges last; no way at all → the stop is skipped with a message (`b.skip`).
  `Life.routePath` marks house cells -2 (water -1) and `clearEnds` opens house cells near the start and end (a coarse grid walled
  village stops in). Tested on the save: all 12 legs found; Dalwijk's legs cross-country (its country roads failed at world gen).
- **Controller flying**: once a pad is used, body.padfly hides #plTop/#plLeft/#plRight; Start pauses and adds body.padmenu (shown).
- **Driving**: 🙈 Hide (body.rvmin) leaves the joystick and 👁 Show; off-road rolling resistance 0.35 m/s² (was 1.1: half stick did
  nothing), joystick gas x1.4.
- **js/air.js** (after roadveh.js; sw.js cache trein-v4):
  - `Life.UPG.air` (level 2, €60,000): buying starts `Air.startPlace(v)`: a ghost runway (420 x 26 m) from `bestSpot` (6 distances x 24
    directions x 12 headings, flattest valid), tap to move (camera.js tap hook), ⟲ ⟳ 15°, ✓ pays and builds. `check`: world edge,
    water, height range <= 14 m, slope <= 0.08, within 2.5 km of the village, no houses, no track, not near another strip.
  - Airstrips: `{x,z,h,v,n}`; unique colour per number (golden-angle hues, alternating lightness); saved as `airstrips` in the snapshot
    (+ `air` flag per village). Mesh in world coordinates (`Air.mesh`): mown stripes draped on the ground, threshold bars, the number in
    pixel runs at both ends, edge markers, windsock, hangar, number board; trees cleared once (`R.clearVegRect`).
  - Cargo: stopped on a strip (onG, < 1.2 m/s, throttle < 0.35): unload (5 s) if the cargo came from another strip → paid €200/km x
    crates/8 (`Money.earn`, toast, log), then load (5 s, 8 crates). Moving off cancels; a crash loses the cargo (`Air.lost`). Visible: HUD
    progress, floating ±📦 icons, a crate stack beside the plane. The plane spawns on the nearest airstrip (`Air.spawnSpot`).
  - `Plane.settle()` puts the plane exactly on its wheels (spawns used to drop it, which could count as a hard landing).
  - `Compass`: #compass canvas under the top buttons: ±60° tape, N/E/S/W, coloured numbered markers with distance (◀ ▶ at the edges;
    the cargo's origin outlined) while flying; the current stop while driving.
  - Tested (scratchpad air.js on save3.json): placement 2 strips, spawn+load on 1, unload on 2 paid €725 for 3.62 km, reload; pad hide
    and Start; half-stick off-road 14 km/h in 3 s; Hide button; airstrips in the save. Pictures checks/airstrip-compass.png.

### Earlier (4.16.1, 14 Nov) — the user's phone screenshot of the plane controls
- Plane and road-driving controls moved to the top left and made small (#plTop/#plHud, #rvTop/#rvHud in css/trein.css); while flying or
  driving the game's own #hud (title, clock, stats), #money and the station chips (.ldchip) are hidden (body.flying / body.roaddrive).
- Gear folds inward about the fore-aft axis (in line with the lower wing, toward the fuselage); the big outer fairing plate turns
  underneath and closes the bay. Gear 4 s, flaps 2 s (were 6 s and 3 s).
- Ailerons (upper wing) and flaps (lower wing) did move but were hard to see red on red: dark hinge seams on both faces, aileron travel
  0.4 rad.
- Money: flying under a bridge earns €1000 (`Plane.bridgeLines`: rail bridge spans sampled every <=6 m and road bridge deck polylines,
  cached by Net.ver and the road bridge count; `bridgeCheck` each update: the plane's step crossing a deck line in 2D, below the deck at
  the crossing, deck at least 3 m above the ground; 6 s / 40 m cool-down; a count per flight). A crash costs €1000.
- Tested (scratchpad plt.js): gear button toggles, bridge fly-under +€1000 (count 1), crash -€1000, pictures of deflected surfaces and
  of the gear half and fully folded.

### Earlier (4.16.0, 14 Nov) — Opel Blitz, double-decker, tap/follow/drive buses and lorries, suspension
User's choices: the double-decker is a second bus type (bought separately); lettering with names from the game world; manual driving
anywhere (roads faster, grass slower, water stops it); touch driving with one joystick.
- **New file js/roadveh.js** (loaded after plane.js; in sw.js, cache trein-v3):
  - `RVMesh`: vehicle-shader models built like the plane (smooth parametric surfaces). `blitz(red)`: chassis, leaf springs, tank; bonnet
    loft with 14 side louvres and chrome strips; tall shield grille with bars and the diagonal badge; sweeping black fenders down to the
    running boards; headlamps on brackets, orange indicators, bumper, the thin black marker rods; a rounded cab (superquadric) with
    two-pane windscreen, door windows and rear window cut out with glass, a dark inside, steering wheel, seat and driver; wooden drop-side
    bed with headboard, stakes and hinge straps; twin rear wheels. `bus(decks)`: 1 = the small cream-and-red bus, 2 = the 1930s green
    double-decker (yellow window band and side board, silver roof with overhang, conventional bonnet and radiator, passengers).
    `wheel(r,disc,side,dual)`: tyre torus with tread ribs, painted disc with holes, nuts, hub. Superquadric boxes use arc-length
    resampled parameters (`arc`, `sqU`, `sqV`), otherwise a strongly rounded box puts almost all rows on the edges of its faces.
  - `RV` per type: axles, tracks, wheel radius, length, capacity (20 / 30 / 60), price (30k / 35k / 55k). Everything is drawn at
    `RV_SCALE` 0.75 (the road scale; the old instanced buses used the same).
  - Lettering: `rvText` draws text on a canvas and turns each run of lit pixels into a thin quad on a side of the body. Per vehicle
    (`RoadVeh.text`, made when first seen within 350 m): lorry door = an owner name (initial + surname from the vehicle's hash) in
    script, VRACHTRIJDERIJ, TEL., the town of its first stop; double-decker = "<TOWN> COACH COMPANY" in gold and "<Town> Transit" on
    the yellow board; small bus = "<TOWN> AUTOBUSDIENST".
  - `RoadVeh.draw(p,pass)` (from R.drawVehicles next to Plane.draw, opaque and glass passes): per vehicle a chassis frame on the four
    wheel contacts (pitch and roll from the ground, decks of bridges included), the body on its springs, wheels spinning with the
    distance and front wheels steering (from the yaw rate, or the driver). Beyond 140 m one merged mesh (body + wheels), no
    suspension. The instanced 'buses'/'lorries' in Life.prepare are now drawn with count 0.
  - Suspension (`update`): within 160 m (or followed/driven), springs at ~1.4 Hz (slower for the double-decker), damping 0.3; pitch
    from acceleration, roll from speed x yaw rate, heave/pitch/roll from value-noise bumps along the distance driven (5x stronger off
    the road).
  - Tap a vehicle (camera.js tap, before trains): `RoadVeh.pick` → `select` shows #rvPanel: name, type, status, load or passengers,
    speed, earned (b.earned), stops served (b.trips), buttons Camera (Follow = free camera following it / Behind / Driver / Wheel),
    Change stops (opens the bus list editor on it), Drive it / Back to the route.
  - Driving (`startDriving`, `driveStep`): b.manual makes Buses.update skip it. Bicycle model: gas, brake then reverse, rolling
    resistance (road mask `Life.roadKill`: off-road more), slope, speed caps 17 m/s on roads and 7 off (x 0.75), steering eased and
    reduced with speed; water or the world's edge ahead stops it. Touch: #rvUI joystick (left/right steer, up gas, down brake/reverse),
    Camera, Horn, Back to the route. Controller: left stick steer, RT gas, LT brake/reverse, A horn, B camera, Y back to the route.
    Back to the route: manual off, path cleared, it plans from where it stands to its current stop (roads, else cross-country).
- **Buses (core.js)**: `type` ('bus', 'dd', 'blitz'), `earned`, `trips` on each vehicle, saved; `add(goods,type)` (Build → Roads: "Add
  double-decker"); capacity from RV; fares and lorry deliveries (`Goods.lastPay`) credited to the vehicle; the bus list shows type and
  earnings.
- Tests: scratchpad rvt.js (save2.json; fake gamepad): models, tap pick, panel, cameras, driving with RT/steer/LT, Y back to the
  route (passes; hold the button longer than a headless frame). Pictures: checks/roadveh-*.png.

### Earlier (4.15.0, 14 Nov) — the Staggerwing rebuilt from three photos, game controller
User's choices: controller throttle as a rate (stays where you leave it); right stick up = nose down; the proposed button map; a full rebuild.
- **Model** (`planeMeshes` in js/plane.js, the only copy):
  - Parametric and smooth: `surf(M,f,us,vs,paint)` builds a grid surface with normals from central differences and one colour/material per
    quad. Fuselage = one loft of superellipse sections (tables `yT`, `yB`, `hW`, `eX`, `cowlR`, interpolated by `mono`, a monotone cubic)
    from the cowling lip (x 3.02) to the rudder hinge (x -4.62). Proportions measured from photo 1 (depth ~1.5 m at the cabin, cowl 1.28 m).
  - Wings and tail are NACA 4-digit aerofoils (`lift`, `foilY`) on planforms with elliptic tips (`wingPF`); negative stagger (lower LE 1.55,
    upper LE 0.85); I-struts as flared aerofoils; doubled flying and landing wires; tailplane braced from below; rounded fin and rudder.
  - Paint: lightning bolt and cowl speed lines as decal ribbons (`ribbon`, side-view polylines mapped onto the loft, 6 mm proud; normals
    from the skin via `decalNormals`), a pinstripe on the upper wing, gold bars as registration on the rudder.
  - Cabin: the skin is left open where the windows and windscreen are (W1, W2, `inWS`), with glass (material 13: plane glass, more
    reflective, no lamplight) and red frame mouldings; a dark lining (open at the windows), floor, seats, panel with gauges, yoke; pilot and
    passenger are separate meshes (the passenger waves, like photo 2; the pilot is hidden in the cockpit view).
  - Engine: polished lip, nine finned cylinders with pushrods, crankcase, baffle; exhaust stubs; chrome bullet spinner and two twisted
    blades with yellow tips; a faint prop disc (material 12, transparent pass, strength from rpm via uOcc.x).
  - Gear: oleo leg with coil spring and chrome piston, fork, tyre (torus), red hub with chrome cap, drag brace and the big outer fairing plate;
    folds aft into the lower wing root (same 1.45 rad as before). Contact points moved with the new model: mains at x 1.15, y -1.81; tailwheel
    y -0.75 (about 11° nose-up on the ground). Eye for the cockpit view [0.52, 0.6, -0.27].
  - Moving parts on their own hinge lines: `PLANE_PARTS[name] = {i, o, ax}` (ailerons on the upper wing, flaps on the lower wing, elevators,
    rudder); `Plane.draw` uses them. `R.planeMesh = R.veh.slice(37)` (the plane's meshes are last). About 57k triangles in all.
  - New vehicle-shader materials: 10 chrome (mostly reflection), 11 glossy clear-coat paint, 12 prop disc, 13 plane glass.
  - Bugs found on the way: `revolve` and the fairing outline read outside their tables at the first finite difference, and the wing tip
    `sqrt(1-q²)` went NaN just past the tip: each crashed the boot (all vehicles are built at start). Check new mesh code in Node first:
    the builder is plain JS (`/tmp`-style harness: load js/plane.js up to "// ---- flight model" with stub `vmesh`, `clamp`, `COL`).
- **Controller** (`PlanePad` in js/plane.js, polled from `Plane.update`): Gamepad API, standard mapping (Xbox layout). Left stick Y: throttle
  rate (0.7/s); right stick: roll and pitch with a little expo (stick up = nose down, same sign as the touch stick); LB/RB rudder; LT brake
  (analog); A gear, B next camera, X flaps step, Y assists, D-pad down/up flaps out/in, D-pad left/right camera, RT held look back
  (`Plane.lookBack`), Start pause (`Plane.paused`), Back reset. The pad writes a control only while it is used and releases it once, so the
  touch controls still work. `PlaneUI` got `gear()`, `setFlaps(n)`, `nextCam(d)`, `easy()` shared by both.
- **Cockpit view**: eye [0.45, 0.75, -0.27], looking ~3° down; the windscreen runs down to the cowling (`wsX` = 1.72 - 0.32 cos²θ), a
  firewall at x 1.76 closes the fuselage ahead of the panel (the dark glare-shield area), the lining is open at the windows.
- **Camera fix (all flying)**: the near plane grows with height (12% of the height above ground, up to 12 m), so at altitude it cut
  into the plane the chase camera follows 12 m behind (wings vanished). `Cam.update` now caps it at (distance to the plane - 6) x 0.4.
- **Controller test** (scratchpad pad.js): a fake standard gamepad through `navigator.getGamepads`; every mapping passed (hold buttons
  longer than one headless frame, ~1 s, or they are missed).
- Renders for checking: a persistent-profile harness posed like the photos (scratchpad plv.js; views photo1/photo2/photo3/rear/gearup/
  front/top/below/cockpit). Pictures: checks/staggerwing-vs-photos.png (the user's photos left, the game right), staggerwing-views.png,
  staggerwing-cockpit.png.
- Remaining differences to the photos: the real cowling is a little larger relative to the fuselage, the gear legs are sturdier, the
  registration is real lettering (here gold bars).

### Earlier (4.14.0, 14 Nov) — smoothness, performance settings, follow camera, slot ghosts, file split
The user's M1 measurement: 599×338 render, 9.3 ms GPU in "Measure on this phone", but the game ran at 44 fps (22.5 ms). Causes found:
- **Every frame rebuilt the station picture and all building instances** (since 4.8.0): `Life.updateStations` ran every frame and called
  `applyTrackMask`, which set `uploaded=false`, so the whole instance set was rebuilt and uploaded each frame (the log was full of
  "N houses make way for the railway"). Now `Life.update` builds a signature (Net.ver, stations, village levels) and only rebuilds when it
  changes; otherwise `trainsAtStations()` does the cheap per-frame part. Also: a new house no longer throws away the leaf tree grid (it was
  rebuilt from ~170k trees each time; the grid now holds references and skips felled trees), growth runs for one village every 120 ms instead
  of all at once, and culverts are applied at most every 1.5 s (`culvertLater`/`culvertFlush`). CPU per frame on the user's save
  (headless): 4.26 → 1.77 ms at 1×, 29.36 → 3.38 ms at 8×.
- **Full-resolution tone/upscale pass**: with "Sharper upscaling" the last pass runs at the full canvas size (2880×1800 on a retina M1);
  the user's numbers showed +5 ms for it. New **Screen sharpness (pixel density limit)** `maxDpr` (1, 1.25, 1.5, 2, full) caps the canvas.
- **New Quality settings, all in the presets**: `maxDpr`, `labelRate` (labels move every frame / 2nd / 3rd), `ffDetail` (at 4× and 8×
  leaves, steamers, balloons and beach-goers update every 3rd frame with the summed time). Presets now also set shadows, building detail,
  plant budget, cloud/mist/reflection quality, glow, diorama blur and sharper upscaling. Low: 0.7 render scale, pixel density 1×, shadows off,
  no glow/blur, plain upscaling, labels every 2nd frame. Medium: 1.5×. High: 2×. Settings outside "quality" that are in a preset now count
  as device settings (`device()`), so a save from another device does not override them.
- **Measure on this phone**: also reports the real game loop (fps, worst frame, CPU, screen → canvas → render size), the quality settings and
  the browser, plus two new tests (no glow/blur, pixel density 1×). **Copy results** puts the text on the clipboard (with a fallback).
- **Follow camera**: it eased the target toward the train (k = 6·dt), so it lagged by speed/6 and jittered with uneven frames; at 8× the
  train sat 74 px off centre and jumped 2.3 px per frame (headless check). Now the target is fixed to the train and only the left-over offset
  (switching trains, panning) eases away; the ground-follow no longer pulls the follow target. Chase does the same in the train's frame.
  Result: 0 px offset, 0 px jumps at 1× and 8×.
- **Station chips** (name + waiting counts over stations): light background with black text (was gold on dark).
- **Industry station places**: green rectangles with a dark rim on stakes (were thin white rails). Tapping one shows the station ghost there
  (on the track if one passes within 9 m, else free with its own 70 m siding); ✓ builds it. Such a ghost skips the collision check
  (`G.slot`, the places were checked when generated); dragging it makes it a normal ghost again.
- **Bug found while testing**: loading a save charged the trains again (€100,000 for the user's train) because `Money.paidTr` was empty
  after a load. `Trains.load` now marks loaded trains as paid.
- **File split** (the user: GitHub Pages lifts the one-file limit): see "Files (4.14.0)".
- **The user's code review (mid-turn) and what was done**:
  - `updateStations` setting `kitDirty` and calling `applyTrackMask` every frame: fixed by the signature check above (it runs only on change).
  - `Clouds.update` ran its 96² simulation at 10 Hz with Cloud quality Off: now it stops, and the cloud map is cleared once (the ground's
    cloud shadows and the water's sky reflection read it, so leaving it would give shadows of invisible clouds).
  - `fxUpscale` on by default ran the tone pass (bicubic + sharpen) at full screen size whatever the render scale: now off by default and on
    Medium; only High has it. (The bloom and tilt-shift blurs already run at quarter size and are skipped at 0; the tone pass reads one
    bloom sample, now also skipped at 0.)
  - `FS_TERRAIN` had no cheap path: new **Ground detail** setting (`terrainQ`, Full/Simple; Simple on Low). `FS_TERRAIN_LO` is the same
    shader with `#define TLO`: one broad noise for the grass instead of three scales of tufts, no flowers, no rock speckle, plain sand roads
    (no ruts, pebbles, puddles), forest edge read once. Compiled the first time it's used. Picture: checks/ground-full-vs-simple.png.
    SwiftShader frame 5.2 → 1.6 ms in one view (CPU renderer, only indicative).

## Files (4.14.0)
`trein.html` holds the markup and the list of scripts; CSS is `css/trein.css`. The scripts are classic `<script src>` files in one shared
global scope, in this order (code that runs at load time may only use what earlier files define; functions can use anything):
- `js/core.js` — VERSION, log, the parameter registry (`def(...)`, every setting), PRESETS, panel UI, save/load, Money, Goods, UI chips
  (LoadUI, StationUI, VillageUI...).
- `js/gen.js` — terrain generation, erosion, water, the world cache. `js/gl.js` — WebGL setup. `js/shaders.js` — terrain/water/sky shaders.
- `buildings/kit.js` + the models (cottage, tavern, farmhouse, shop, church, bridge, station, sawmill, farm) — loaded directly now; edit them
  in place (there is no embed step any more; `tools/embed_buildings.py` is gone).
- `js/objshaders.js` — shaders for instanced objects and the kit. `js/meshes.js` — low-poly meshes (trees, people, vehicles, slot marks...).
- `js/track.js`, `js/route.js`, `js/network.js`, `js/build.js` (Build: track/road/station tools), `js/train.js` (Trains, Crane),
  `js/audio.js`, `js/drive.js`, `js/weather.js`, `js/life.js` (villages, people, farms, industries, growth), `js/music.js`,
  `js/render.js` (R: passes, post), `js/camera.js` (Cam), `js/plane.js` (Staggerwing), `js/main.js` (main menu, map view, App),
  `js/bench.js` (benchmark world, PhoneBench, the frame loop, boot).
- `sw.js` lists every file for offline play (cache `trein-v2`; bump it and update the list when files are added). It fetches with
  `cache:'no-cache'` so all files come from the same version.
- `?nostart` loads the code without booting (used by `tools/meshcheck.js`); `?nomenu` skips the main menu.
- Syntax check: `for f in js/*.js buildings/*.js; do node --check $f; done`.

### Earlier (4.13.0, 14 Nov) — main menu, map styles, 16 km, the Staggerwing
User's choices: 16 km with 8 m cells (2048²); stick + throttle on screen; realistic with assists; menu at start and from a button.
- **16 × 16 km**: World size option 16384 (auto map detail 2048, also selectable). Generated fine on the test machine (32 villages); about 4x
  the memory and first-start time of 8 km on the phone (not measured there); the world cache makes later starts fast.
- **Map styles** (World > Map style, `mapStyle`: land / island / islands, `landShare`): `coastShape()` (after `shapeHeight` and big mountains)
  lifts land onto a coastline mask and sinks the rest; the sea surface is `SEA_LEVEL` (40 m). The outermost cells are held at sea level, so
  `genWater` sees the ocean as one basin filled to that level; that basin is never breached (`d.sea`). `T.sea` is carried through erosion and the
  cache. The sea never freezes (water shader `uSeaL`, skating `iceOK`). Choosing an island style sets sea-like waves (lakeFetch 40,
  lakeWaves 1.7, lakeFoam 1.4, lakeChop 1.1); Land restores the defaults.
- **Main menu** (`MainMenu`, `#mainMenu`; Menu button 🏠 in the bar; shown at start unless `?nomenu` or a test browser): SVG logo; Continue /
  New game / Saves / Quality / Fly the Staggerwing / All settings. New game: style chips, size, seed + dice, mountain sliders, big mountains,
  island size, villages, and a live 2D preview (`previewLand` 160² + `drawPreview`: relief shading, sea, beaches, snow; no rivers/lakes).
  Start clears track, trains, roads, buses, money and growth, applies the land settings and generates. Saves: save now, load, export/import
  file, debug log. Quality: presets, building detail, render scale.
- **Staggerwing** (`Plane`, `PlaneUI`, `planeMeshes`, vehicle meshes 37-45; Settings > Trains > Fly the Staggerwing, or the menu): lofted fuselage
  with gold/maroon stripe, NACA cowling with polished lip, radial cylinders, chrome spinner, two-blade prop (turns), cabin glazing, crew,
  negative-stagger wings with rounded tips, I-struts and wires, fin, tailplane with struts; moving: propeller, elevator, rudder, ailerons,
  main gear (folds aft, 6 s) and tailwheel. Flight model: rigid body (quaternion), lift curve with stall (~16°, flaps move it), induced/parasite/
  gear/flap drag, thrust from 450 hp and speed, propwash on the controls, stability and damping moments, three wheel contacts (springs,
  brakes, steerable tailwheel), belly with the gear up, crash on hard impacts or water. Assists (on by default): coordinated rudder, bank and
  pitch limits, no stall, vertical-speed hold with the stick centred. Spawns on the flattest dry stretch near the camera (else 300 m up).
  Cameras: chase, cockpit (at the windscreen, rolls with the plane), wing, tower, orbit (free camera following). Controls: throttle slider,
  stick, rudder and brake buttons, gear, flaps, camera, assist, reset, exit. Tested by a scripted take-off: rolls, lifts off ~105 km/h,
  climbs, gear retracts. Not tested: phone touch handling, sound (none yet), landing by hand.

### Earlier (4.12.0, 14 Nov) — five requests with the user's save and log (8 km, Pixel 9a, ~50-60 fps)
- **Bus bug** (3 buses + a lorry stopped at the last stop): a vehicle leaving a stop waited for any lower-id vehicle that was driving slowly
  within 9.5 m, including one queued behind it, which itself waited for the first to leave: a deadlock at a shared stop. Now a dwelling
  vehicle ignores queued vehicles and ones behind it, and after 20 s of extra waiting it goes anyway. Could not reproduce the exact freeze in
  the test (the save stores no bus positions, so they restart at their first stop; a 2-hour simulated run cycled fine); fix is by reading.
- **Money**: on by default (old saves keep their setting). Borrow/Repay hidden until the money is tapped, hide again after 8 s.
- **Big mountains** (World tab): `bigMtns` 0-3, `bigMtnHeight` 200-3000 m, `bigMtnBase` 400-6000 m, `bigMtnLong` (round peak → ridge up
  to 4x longer than wide), and per mountain X/Z position (%) and ridge direction (0 = from the seed). `bigMountains(p)` adds them in metres
  after `shapeHeight` (concave cone along a segment, ridged-noise spurs, faded out within 9 % of the world edge), before erosion, so rivers
  carve them. The snow line follows the real top when the land rises far above "Mountain height" (`T.hTop`). Villages place as usual.
- **World cache** (IndexedDB `trein-cache`, one entry 'land'): the land after vegetation and before villages, stored with the key
  VERSION + every setting with apply world/water/veg. Functions are stripped (`WorldCache.plain`). On start (generate(0)) a matching entry
  replaces terrain/erosion/water/vegetation; villages are generated on top as before, then the compact save applies growth, track etc. Wrong key,
  incomplete or unreadable entries are ignored (and removed) and the land is generated. Test (4 km): 4.7 s of generation → 0.1 s, identical
  village/house/tree counts; a changed seed misses as it should. Setting: Experimental > "Keep the generated land in a cache".
  **Compact save** is now also written automatically every 3 minutes and when the page is hidden (`App.autosave`).
- **Map** (new Map button): camera straight down, clouds/mist/haze/blur off (R.skip + params restored on close), north up, pinch zoom out to
  2.4x the world; a 2D canvas `#mapOv` draws railways (red), bus routes (blue dashed) and lorry routes (orange) along the roads
  (`Buses.roadPath`, cached per leg), trains and buses as dots, and symbols with names (village size: 🏡 hamlet, 🏘️ village, 🏰 town; 🚉
  stations, 🌾 farm stations/farms, 🚏 bus stops, 🏯 castles, ⛏️ mines, 🪚 sawmills, 🪑 workshops, ⚓ docks); names that would overlap one
  already drawn are left out. Tap a symbol to leave the map there.
- Not tested on the phone. The map renders the whole world at once (the user's 8 km world: 1.1M triangles in the test at 15-20 fps on the
  software renderer).

### Earlier (4.11.0, 14 Nov) — user's phone screenshots of the farm + three general requests
**User's findings (phone):** tractor half in the ground, farm buildings "made lazily" (holes, clipping), the grain station partly a normal
station (platform), the look far from the reference; and: make "install app" work in Chrome; building detail slider down to 0.10x; details
should fade in instead of popping.
- **Installable app (PWA)**: `manifest.webmanifest`, `sw.js` (network first, cache fallback, so new versions show on the next start),
  `icons/` (192, 512, maskable 512, drawn by a Python script), `index.html` (redirects to trein.html). trein.html links the manifest and
  registers `sw.js` only on http(s). Checked with Chrome's own installability check (no errors, worker active). **Needs GitHub Pages**:
  repo Settings > Pages > Deploy from branch (the branch with these files, folder /), then open https://kaasgezicht.github.io/oefening/
  on the phone > menu > Install app. Opening the file from Files/Drive (content://) can never offer install.
- **Building detail**: slider `kitLod` min 0.1. **Fade**: instances within +-22 % (in size on screen) of a level switch are drawn by both
  levels (buckets `kit_<type>_<l>f`, program `R.pKitF` = FS_KIT(true)), each dithered by a screen-space noise: the finer level keeps the share
  u, the coarser the rest (instance float iB.w = +-(1+u)). Costs extra draws only for buildings near a switch.
- **Farm rebuilt** (buildings/farm.js): split into kit types `farmHouse`, `farmBarn`, `farmShed`, `farmYard` (each its own plot and level, so
  big pieces no longer drop to the coarse level early), plus `grainTower`, `grainArm`, `farmAll` (render only). Built in the reference's
  layout (seen from the track: shed front left, house behind it, barn at the back, tower on the right) by building mirrored in x (`mirror`),
  positions in `KIT.FARM` (farm frame). New helpers: `slab` (a roof plane laid with real slates), `hip` (pyramid/hip roof of slabs),
  `gable`, `fret` (white fretwork bargeboards and finial), `win2` (sash window with louvred shutters), `door2`, `picket`, `railFence`.
  House: two front gabled bays, quoins, three chimneys with pots, veranda with posts/brackets/balusters and a slate lean-to, roses.
  Tower: quoins, lamps, braced stage, gallery with balusters, board cabin, slate pyramid roof and cupola with real slates, weathervane,
  lean-to with its own slate roof, silo with seams, catwalk, machine house. Tractor wheels stay as discs at the far level (it looked sunken
  because the wheels vanished there).
- **Grain station is cargo only**: `isCargo` includes `st.farm`; no platform pieces, no passenger terrace (it painted the whole area as
  gravel and cleared houses). Instead the ground from the track to behind the tower is levelled to rail height without gravel, and the tower
  stands on its own cobbled loading apron (stone base reaching 3 m down) with a low brick wall, coping and iron posts 2.3 m from the track.
  Passenger trains don't stop there (destOf). Checked: no walkers within 30 m, no conductor, loading still works with the 01 and 4 hoppers.
- Farm positions moved with the layout: `fm.yard`, `fm.gate` (front field gate), `fm.park` (in the yard), `fm.unload`, farm folk.
- **Lesson**: the version bump broke the script once (an apostrophe in the VERSION string ended it): after every edit of trein.html run the
  syntax check (extract the biggest <script>, `node --check`), also after the bump. Kit memory now 156 MB, built in about 3 s on the test machine.
- Not tested: phone speed (the farm is ~130k triangles at full detail; four kit types more to build at start-up), old saves (farm layout is
  regenerated from the seed, so it just changes), night lights on the farm.

### Earlier (4.10.1, 14 Nov) — 01 118 reworked from the user's close-ups (cylinder, cab side, tender rear, front)
- Proportions: loco 15.2 m (front +7.6), tender 8.0 m (VEH.loco01 / tender01). Bogie axles 6.05/3.85, drivers 2.3/0/-2.3 (main crank on the middle one), trailing axle -6.2 under the cab (-5.2..-7.25); a long firebox (down to the running board) between the rear driver and the cab. G01 updated (L 3.6, link pivot 2.6/1.82, lever 4.08, valve spindle at 1.86).
- New helpers: `vhull` (prism over the convex hull of circles: the lagged cylinder + valve chest casing), `vbolts`, `vsign`; `vplate` also faces -x and its frame no longer covers the figures.
- Details from the photos: cylinder blocks under the running board with bolted covers, valve chest tail tube and the red Krupp plate; red rods (coupling, main, eccentric, return crank), steel crosshead/link/radius rod/lever; two slide bars; red main air reservoir between the rear driver and the trailing wheel; cab with a glazed front side window, an open driver's window, grab rail, gold "01 118" plate and small plates, red bottom band, steps; roof with the long overhang and the four-opening ventilator; washout covers and the tall box beside the firebox; deflectors with a rounded top corner standing on the running board; tender: full-width tank, narrower ribbed upper part, rear box with the number plate, three rear lamps, door panels, yellow warning plates, ladder, coil-sprung bogies.
- Triangles: loco ~24.7k, tender ~9.4k. Checked: renders matching each photo's view, valve gear at four quarter turns, cab view, save/load; ui_checks and step2_checks.

### Earlier (4.10.0, 14 Nov) — DB class 01 and the grain hopper (user's photos)
- **Loco choice**: `LOCOS` table (`std` = the green loco, `'01'`) with per-kind mesh, chimney/drain/whistle/eye/crew positions, driving wheel radius `R` (exhaust beats) and pull factor `te`; `locoSpec(tr)` reads `tr.veh[0].lt`. `Trains.locoPair(lt)`, `Trains.setLoco(t,lt)`, `consist(n,livery,lt)`; saves store `lt`. Train list: "🚂 Green / 🚂 01" buttons above the wagon editor; `Drive.locoKind` = the kind new locos get.
- **01 118** (`loco01Mesh`, mesh 34; `VEH.loco01` 14.6 m, 108 t): real size, 2'C1' wheels (bogie 1.0 m, drivers 2.0 m with counterweights, trailing 1.25 m), bar frames, Wagner smoke deflectors, smokebox door with handwheel and "01 118" plate (7-segment figures, `vplate`), chimney, three domes, safety valves, whistle, air and feed pumps, three headlamps, cab with glazed windows, backhead and firedoor glow. ~19k triangles.
- **Valve gear**: vertex anim types 4-10 in VS_VEH with uniforms uG1-uG3 from `G01` (crank -1.3/1.0, r 0.33, main rod 3.3, return crank 0.2 at -90°, link pivot 0.25/1.78, foot 0.42, die 0.26, lever 0.72..1.98): main rod, crosshead/piston rod/union link, eccentric rod, expansion link, radius rod, combination lever (shear) and valve spindle; the die flips with the running direction (`tr._gs`). Checked frame by frame at four quarter turns.
- **T32 tender** (`tender01Mesh`, mesh 35, 8.6 m, two bogies).
- **Hopper** (`hopperMesh` replaces wagonMesh(0), mesh 6): HEA-style open box on two chutes, weathered rust paint (FS material 9), oleo buffers, W-irons, leaf springs, round axlebox covers, ladder, brake lever, placards. **Grain**: `grainHeapMesh` (mesh 36, smooth normals, material 8 = kernels) drawn like the ore heaps, rising in the box with `v.n`, heaped above the rim when full.
- Tested: renders from all sides, valve gear in 4 positions, cab view, loco switch/save/load, a run forward and back, farm loading still fills all hoppers; ui_checks and step2_checks. Not tested: phone speed with several 01 trains, the green loco's look unchanged (same code path), night lamps.

### Earlier (4.9.0, 14 Nov) — farm from the user's picture, grain station, small fixes
- **4.8.1**: opening Build no longer drags the camera to a far track end (piece preview only moves the camera when the selected end is in view and near); opening Trains no longer switches to follow; the train list's destination menu only offers stations reachable from the train's track (`Net.reachSegs`).
- **buildings/farm.js** (loaded by trein.html): kit models `farmstead` (brick farmhouse with veranda, outbuilding, open tractor shed with a static red tractor, yard, fences; built mirrored in x, see `mirror()`), `grainTower`, `grainArm`, and `farmAll` (render only: `node tools/render_building.js farmAll out.jpg`). `KIT.GRAIN={pivot,reach,tipY,track,swing}`.
- **Game**: `v.farm` keeps its old spot; `fm.rot` is now the model's rotation (long side across the village-fields line when free), `fm.park` (tractor parking), `fm.gate` (tractors enter and leave by the front: `farmRoute` in updateFarm), `fm.unload`. Old barn/shed/silo meshes are no longer instanced. `Life.farmAt(x,z,m)` (plot test: houses and station ghosts keep out), `Life.farmFolk()` (four standing people by day).
- **Grain station**: farms are a fourth slot kind (`Life.slotInds()`, `sawSlots(fm)` gives 4 sides, `st.farm={mi:villageIndex,k}`, name "<village> Farm"). `Life.farmTower(fm)` puts the tower at the station (11.7 m from the track, facing it) or at the farm's front when there is none. The station is cargo (`si.cargo`), drawn as kit platform pieces. Grain now accrues only at farm stations (`Goods.src` no longer gives grain near farms).
- **Arm** (`Crane` kind 'farm', `runGrain`, `grainWork`): `Crane.stopAt` stops the train with the first two unfilled grain hoppers either side of the arm; the arm (`s.ax` = spout position along the track; `Life.armInst` writes its instance every frame: turn + stretch) fills the nearer, then the other; then sets `tr.grainMove` and the train draws up (train loop, "Drawing up at"), two wagons at a time; `tr.grainStuck` when the track ends.
- Tested (seed 4711, 4 km): all four sides stop/pour/draw up correctly (front side through all 5 hoppers); ui_checks and step2_checks. Not tested: phone, saved games with an old farm layout, tractors' new routes over a long time, lorry interplay.

### Earlier (4.8.0, 14 Nov) — plan step 6 (stations and villages never overlap)
- `Life.stReserve(x,z,m)`: a station's future grand footprint (building zone, second track side, forecourt). `fitsRect` (house placement) rejects plots touching it; market stalls (and their people) inside it are skipped.
- Existing overlaps: `applyTrackMask` (also called from `updateStations`) now also hides houses touching the station's real footprint ("N houses make way for a station"); reversible like track.
- Station ghost also turns red on the village square and green ("The village square is here" / "The village green is here").
- Tested in the 4711 world: grown village then station (allowed spots listed, forced station hides 1 house), station then growth (0 houses in the reserved area), twin track. ui_checks, step2_checks pass. No pictures, not tested on the phone.

### Earlier (4.7.1, 14 Nov) — station ghost collision checks
`Build.stCheck` now samples the real footprint (platform along its length plus the building zone, every 3 m) and turns the ghost red with a reason for: a house or its plot ("A house is in the way"), another station's footprint ("Another station is in the way", replaces the old 70 m rule), windmill, sawmill, workshop, mine, castle, farm yard, and other track beside the building. Tested: scan along a track (blocked beside the existing station and a farm, free elsewhere), a synthetic house on both sides, ui_checks and step2_checks pass. Not tested on the phone. Next: plan step 6.

### Earlier (4.7.0, 14 Nov) — plan step 5 (station ghost)
User asked (first message of the plan round): when a station is placed make it a green ghost that can be dragged over the ground; a checkmark places it for good. Answer 5a: away from a track it stands free with its own piece of track.
- **Station tool** (Build → Stations → station): tapping anywhere puts the ghost there (`Build.stgMove(h)`); tapping again moves it; dragging (start on the ghost: its ✥ handle or its outline) moves it freely. Within 16 m of a track (32 m once snapped: hysteresis) it snaps onto the track and follows it (`fitPlat` as before); farther it stands **free** (`stg.free`, x/z/h/y) and brings 70 m of its own track, laid with the station when ✓ is pressed (`makeSiding` + `placeStation`). Nothing in the world changes before ✓ (no levelling, no track, no money).
- **3D ghost**: `R.drawGhost` draws the real station model (`station` or `stationTown`, detail level 0.5) see-through green, red when it cannot stand, after the sky: depth-only pass first so only its nearest surface shows, then colour with blending via `uGhost` in FS_KIT. Placement and turn are exactly what the finished station gets (`rot = atan2(±dir)+π`, side flips the direction). Platform and building outlines (and the 70 m track strip for a free ghost) are drawn on the 2D overlay in green/red (`StationUI.drawGhost`, `bandFree`). A label shows the reason when red.
- **Buttons** (bottom bar while a ghost exists): Discard · ⟲ ⟳ (free ghost only, 15° steps) · ⇅ Other side · **✓ Place station** (disabled while red); `btnBuildOK` is hidden then.
- **Validity** (`Build.stCheck`, 5×4 footprint points): inside the world (30 m from the edge), no water, height difference ≤ 8 m, not within 14 m of a village square (`v.plaza`: "it will grow"), no other station within 70 m. Red also blocks ✓ (`confirm` re-checks and checks money).
- Tests (benchmark world, scratch `ghost5.js`): free ghost on clear ground ok; at the village square red with the reason; rotate + flip; ✓ gives station #3 and a new 70 m segment and removes the ghost; snapped ghost beside track ok. Check pictures: `check-station-ghost.png`.
- Not done (step 6): reserving the station's future footprint inside villages (houses and stalls are not checked yet, only the square), moving market stalls out of an existing station.

### Earlier (4.6.1, 14 Nov) — roof glitch fix from the user's screenshot
User screenshot (Pixel 9a): a cottage roof drawn nearly black with vertical streaks at one distance. Cause: my level 0.5 (4.5.0) removed the roof tiles but left the dark roof DECK (0.24/0.18/0.13, material 12) that normally lies under them. Fix: `K.shingles` at level 0.5 lays the finished roof (colour of the far levels, material 20) in a coarse grid over the same area (so porch, dormer and awning roofs in cottage/farmhouse/tavern are covered too, respecting `skip`), and `K.farRoof` darkens the plain roof colour (×0.84/0.89/0.93) because the tiled roof is darker than the plain one (measured on renders: tavern 1.00 of the tiled roof, cottage 1.09 after the fix; it was 1.14–1.27). Same darkening for level 1. Check picture: `check-roof-levels.png` (cottage and tavern at 0 / 0.5 / 1 with `tools/render_building.js <name> out.png '{"lod":0.5,"game":true}'`). Remaining known step: the tiled roof has moss and grey tiles the plain roof lacks (a gentle change at the switch, not a glitch).

### Earlier (4.6.0, 13 Nov) — plan step 4 (people LOD), kept small on purpose
Measured first (benchmark world, 4 places): people are 19k–59k of 0.9–1.1M triangles (≈190 figures, ~650 each; the full figure is 640–690 triangles, the far one 112) = 2–6 %; cow 176, sheep 116, horse 198, bus 528, lorry 396, tractor 1312, steamer 1578 are smaller still. A new middle mesh would save under 3 %, so it was not built.
- **Quality → People detail distance** (`P.peopleLod`, 0.3–2×, scales the old fixed 80 m to the simple far figure; `PD` in `Life.prepare`): Low 0.6, Medium 1, High 1.4 in the presets. Test: at the platform view 0.5× draws 21 full figures, 1× 44, 2× 59.
- Not done (plan 4.1 middle level, 4.3 far level without limb maths, 4.4 vehicle levels, 4.5 crowd budget): too little to gain per the numbers above; the water and the first-frame costs matter more.

### Earlier (4.5.0, 13 Nov) — plan step 3 (building LOD)
User sent the benchmark-world "Measure all places" table from the Pixel 9a (Mali-G715, 1079×2124, preset custom): grand station 29.1 ms (1.60M tris), platform 26.2 (1.47M), village street 29.6 (2.23M), village from above 33.6 (1.05M), second village 40.6 (2.42M), lake shore 18.6 (0.48M), **lake from above 41.6 (0.57M tris)**, **river 31.3 (0.34M tris)**, stream mouth 25.2 (0.45M), culvert 28.4 (1.90M), sawmill 23.3. Reading: about 7 ms per million triangles (shore vs culvert), AND water is the biggest outlier (+12 to +20 ms with almost no triangles) → plan steps 8–10 matter for speed as much as the buildings. They did not send the "Measure on this phone" table with the building test lines yet.
- **Audit** (triangles L0 / L0.5 / L1 / L2, before this step L0 was): cottage 100k / 61k / 13k / 2k, tavern 157k, church 132k, farmhouse 115k, station 177k, stationTown 331k, sawmill 74k, culvert 1.2k. Of a cottage's 100k, 42k are garden leaf blobs (material 1); of a tavern/station 75 % are slate tiles (material 18, boxes 0.12–0.2 m).
- **Thin roof tiles** (`tile()` in kit.js, used by `K.shingles`): each tile was a closed 12-triangle box 2.4 cm thick; now only its top and its lower edge (4 triangles). Picture compared old vs new at 4× zoom at 12–50 m in the benchmark world: same slate relief. L0 now: cottage 85k, tavern 108k, church 81k, farmhouse 82k, station 94k, stationTown 174k (−14 % to −48 %).
- **Middle level** (`K.lod` 0.5, 4 levels now: `[0,0.5,1,2]`, arrays `l<4`, shadow pass uses one level coarser): no single roof tiles, leaf blobs one subdivision coarser; everything else as level 0 (the earlier `K.lod?` truthiness checks were changed to `K.lod>=1?` so 0.5 keeps L0 roof grid). cottage 61k, tavern 72k, station 49k, stationTown 88k, sawmill 24k.
- **Switching by size on screen** (`LVL(t,d)` in `Life.kitInst`): radius in pixels k = r·PS/d·kitLod with PS = innerHeight/(2·tan(fov/2)) and r = the type's bound radius clamped to 8–16 m: ≥150 px level 0, ≥93 px level 0.5, ≥29 px level 1, else 2. A cottage (r 14) keeps its old 110 m / 350 m for level 1 / 2 and gets the new level 0.5 at 68–110 m; culverts switch at 63 m / 200 m (before 88 / 300 m); larger buildings are counted as 16 m (an uncapped radius made farmhouses/taverns/churches heavier than before: measured). Re-picked when the camera moved 4 m, the zoom changed 3 % or houses changed. **Quality → Building detail distance** (`kitLod`, 0.3–2×) scales it (2 = twice the pixels = twice the distance).
- Measure on this phone now lists buildings full / without roof tiles / far / farthest.
- Benchmark world: `Bench.startPaused=true` (before `enter`) freezes it at step 0 for exact picture comparisons. Test pitfalls found: the screenshot is contaminated by smoke particles and lake waves (set `Particles.n=0` and use `R.benchFrame`).
- Triangles in the test world (2 km, seed 39536), old → new: cottage view at 50 m 1.25M → 1.11M, station view at 35 m 1.02M → 0.96M; village views at 85–120 m about −9 %; bigger gains on the phone's own view are expected from the tile change (about −20 to −30 % where buildings dominate).
- Not done: 3.4's mid level for the grand station beyond the above, 3.5 (shader detail fade; the shader already fades bump detail between 60 and 140 m), garden leaf blobs of the cottage (42 % of its triangles) stay as they are at level 0.

### Earlier (4.4.0, 13 Nov) — the benchmark world (asked between plan steps 2 and 3)
User asked: a benchmark environment behind a button in the Experimental menu so tests are repeatable and EXACTLY the same every time, and the game must be playable in it so they can point out gameplay problems and I can find what they mean. Then continue the plan (step 3 needs their phone table from 4.3.0's "Measure on this phone").
- **Button**: Settings → Experimental → **Enter benchmark world** (confirm dialog). Their game is kept aside (`Bench.backup`, also `localStorage 'trein.bench.backup'`), saving/loading/reset are switched off inside, **Exit** brings the game back. After a graphics reset the recover file holds their real game, and a reload inside the bench world restores it at boot.
- **The world** (`BENCH`: seed 4711, 4096 m, fixed step 1/30 s): every non-device setting at its default (device = quality/exp/sound tabs, the presets' keys, renderScale, autoRes…), summer, 10.2 h, clear, time frozen, people 3; then the scenario (same as `tools/bench.js`): straight line through village 1, grand station with second track, two standing trains with 14 passengers, other villages grown; then 600 simulation steps to settle, camera at place 1. Quality settings of the phone are kept on purpose, so measurements reflect them.
- **Exactness** (proven with `tools/`-style scratch tests: 600 steps traced step by step over 3 builds, the first from a messed-up game, all identical; the signature after build is identical after enter → restart → exit → enter): world and scenario use a seeded `Math.random`; the simulation (`Bench.step1`) runs in fixed steps with its own random stream (rendering/UI use another one); `App.time` restarts at 0; the sky state the simulation reads is recomputed per step (`R.atmos()`); `Busy.run` runs at once (`Bench.sync`) instead of at the next frame; the game's state objects (Life, Weather, Crane, Goods, Particles, Buses, Net, Money, Trains) are put back to their pre-world state (`Bench.capture()` at boot, `clearState()`; fields created later by play are deleted). Found while doing this: growth timers (`Life.growT`, `building`, `nextTry`) and `App.time` leaked from earlier play and changed when houses grow. **The simulation looks at the camera** (people and smoke only near it, level of detail), so the same state needs the same camera path; the start state (signature in the corner `sig …`) is always the same. Measurement holds the simulation, so it is exact whatever the camera did before.
- **In the world** (chip "Bench" at the left edge, status text under it: step, signature, time, place): **Note a problem** (pauses the simulation; tap what is wrong or "Whole screen"; records tap, ground point, up to 4 nearest people/houses/trains/stations/animals/culverts/sawmills within 60 px with their state and distance, nearest numbered place, step, signature, camera, time/season/weather, fps, screen; text optional; red pin "N1" stays in the world), **Places** (12 fixed views, numbered, gold labels in the world, tap to go), pause/continue, labels on/off, **My notes** (list, Go there, Export notes → `trein-bench-notes-….json`, delete), **Measure all places** (3×4 frames between GPU fences per place, median, spread, triangles, draws, header with version/signature/GPU/preset; also shown under "Last measurement" and in the log and the export), **Restart this world** (same start again), **Exit**.
- Also fixed: after "Measure on this phone" the lake waves stayed frozen (`R.benchStill` was never reset); a queued road rebuild running after a world swap logged an error (`rebuildRoads` guard).
- How I use the notes: enter the same world (`Bench.enter`), `Bench.step1()` n times to reach the noted step (camera at place 1 like theirs only if they did not move it before the note — otherwise the note's `near` list and `ground` point say where to look), `Cam.setState(note.cam)`.
- Not covered: the person who plays changes the simulation by playing, so a note's moment is reproducible only with the same inputs; the notes therefore carry the position and entity names instead of relying on replay.

### Earlier (4.3.0, 13 Nov) — plan step 2 (buildings' cost)
Findings first: the building shader (FS_KIT) has **no** `discard` (the plan's 2.1 guess was wrong; the trains' shader had it). The building shader is heavy per pixel (procedural materials, 3 height lookups for bump, shadow, cloud shadow), and buildings are dense: a cottage is 100k triangles up to 110 m away, the grand station 331k. 40–87 % of every building's triangles belong to closed boxes.
- **2.2 Far sides of closed blocks skipped** (`optBackface`, on): `K.box` records the vertex range of every complete box in `K.CL`; `R.packKit` flags those vertices (normal's 4th byte = 127) and stores the face's plane constant n·p (1/256 m, int16 at byte 30, attribute 9 `aPd`); VS_KIT moves a flagged face out of view when the camera is more than 10 cm behind its plane. The test uses only per-face-constant inputs, so all corners agree (a first version tested per vertex and dragged single corners of edge-on faces away: thin dotted lines). Not for foliage material 1 (shrinks in winter) or faces > 120 m from the model origin. Not in the shadow pass.
- **2.1 Trains**: glass/solid selection moved to VS_VEH (triangles of the other kind leave the view), FS_VEH has no `discard` any more. Train close-ups day/night compared between builds: identical on the train (differences only in random clouds/birds/stars).
- **2.3 Order**: building instances sorted near to far in every buffer, near detail levels drawn first across types. `optPrepass` (off): buildings' depth first with a trivial fragment path (uPass 2, `invariant gl_Position`), then colour with LEQUAL.
- **Quality → Building detail distance** (`P.kitLod`, 0.3–2 ×, scales the 110/350 m switches; plan 3.2 done early because the benchmark needs it).
- **2.5 Measure on this phone**: lines for far sides skipped (= default), buildings depth-first, and three tests: plain building shader (`R.skip.kitFlat` → `uFlat`), building detail at 1/2 and 1/4 distance. These three tell step 3 whether the buildings' cost is pixel shading or triangle density.
- Object culling gate changed: buffers of ≥ 15 000 triangles are culled (was: meshes of ≥ 120 triangles, which left ~0.9 M off-screen far-tree triangles per frame).
- 2.4 (shadow casters) dropped: the shadow-box culling of 4.1.0 already does it.

### Earlier (4.2.0, 9 Nov) — plan step 1
User sent phone benchmark tables and screenshots (bands in a lake, stripy shore foam, a square in a lake in rain, streams ending square at a river, station through the market, odd footbridge) and asked for a numbered multi-step plan: `trein-plan.md`. Answers: 1a sharper upscaling on by default yes; 3a a slight visible LOD switch on Low is fine; 5a a station ghost away from track stands free with its own piece of track; 12a the checkerboard autumn ground should be organic. This version is step 1.
- **1.1 Phone-only water bug**: `compile()` now puts `precision highp sampler2D/3D/2DArray/2DShadow/Cube` after `#version` in every shader (`shaderHead`, `SAMP_HI`). WebGL2 gives sampler2D low precision by default; Mali honours that, so depth, terrain heights and water levels arrived rounded to ~3 digits.
- **1.2 Low-precision test mode**: open the file with `?lowp=1` (`LOWP_SIM`): every sampler2D read is rounded to a 16-bit float (wrappers `lpTex/lpFetch/lpLod` via #define). It reproduces the phone's lake bands and the screen-row stripes on the test machine; without it the picture is clean. Scratch launcher: env `Q='?lowp=1'`. Use it in every water test from now on.
- **1.3 Water debug views** (Experimental → Water debug view: Depth, Distance to shore, Foam, Flow; `uDbg` in FS_WATER; never restored from a save).
- **1.4 Defaults**: near things first and sharper upscaling on (also switched on for saves from before 4.2).
- **1.5 Measure on this phone**: median of 3 timings per line with ± spread, version in the header, readable part names, buildings split into near/mid/far (`R.skip.kit0/1/2`).
- Not yet confirmed on the phone: ask for screenshots of the same lake spots. The square in the lake in rain is the near wave mesh (plan 8.4), not this bug.

### Earlier (4.1.0, 9 Nov)
User asked: optimize without losing visual fidelity; when in doubt make it an experimental setting; fidelity improvements also as experimental settings; check with high-resolution screenshots compared by a script; maybe much is drawn that is not visible. Answers: identical-picture optimizations on by default, the rest under Experimental (off); slowest on the phone: big towns/stations and loading/building; plays on the Medium preset.
- **Tools** (all in `tools/`): `bench.js` (8 km world, Pixel 9a size 412×915 @2.625, Medium preset, grown town + grand station + two trains with passengers, then `App.hold` and fixed-time frames via `R.benchFrame`; views town/street/platform/overview/wide; frame time = K frames between two GPU fences (`R.benchThroughput`, async); `ABLATE=1` = cost of each category by leaving it out (`R.skip`); `CMP='{...}'` renders every view twice in one session (A with those settings, B with the current) for exact comparison; `DSF=1` for quicker timing runs). `imgdiff.py A B` (mean/max diff, % pixels >6/>24, block SSIM, red heatmap `diff_<view>.png`, warns on nearly one-colour images). `cpuprof.js` (DevTools profile of loading, of timed building actions, and of play; texture/buffer uploads counted by caller).
- **Measuring lessons**: `gl.finish` and 1-pixel `readPixels` do not wait for the GPU in Chrome; timer queries are unreliable on SwiftShader (work lands in the wrong query); use fences (`R.benchFence`). The FFT lake waves step once per frame, so they are frozen in benchmark frames (`R.benchStill`) or every lake shows as a difference. SwiftShader is fill-bound, so triangle savings show small there but should matter more on a phone GPU.
- **On by default (pixel-identical, checked)**: view culling of kit buildings and all object instances (bounding sphere per kit type `R.kitBound` and per object mesh `R.mesh[k].r`; `R.cullInst` with a cache per buffer and view); the same culling against the shadow map's box in the shadow pass (`R.shPl`): 50–72 % fewer triangles per frame in the town scenes. Birds (kind 12) are not culled. `optInvalidate`: the scene buffer's colour+depth are invalidated after the resolve copy (saves memory traffic on tile GPUs; no effect measurable here).
- **Hitches fixed (identical)**: the street-lamp glow map (1024² RGBA16F) was rebuilt and fully uploaded on every village update (float→half conversion: seconds per upload in the profile): now skipped when the lamp set is unchanged, otherwise only the rectangle around changed lamps. The road distance field (up to 3072² RG16F) uploads only the changed rectangle (the upload buffer `R.roadH16` is kept in step, also by `addRoadPieces`). The water texture (16 MB) on track/station edits uploads only the changed rectangle (`R.subRect`, previous data kept in `R._wLast`). Culvert ditches are only rebuilt when their signature (ditches, `R.terrVer`, quality) changes.
- **Settings → Experimental** (new tab): the switches above (on), `optOrder` near things before the ground (identical; no gain on SwiftShader, off), `optShadowHalf` shadows every other frame (reuses the last shadow map with its own light matrix; −26 % frame time where shadows dominate; moving shadows lag a frame; off), `fxUpscale` sharper upscaling (canvas at full screen resolution, 3D at the resolution scale, final pass bicubic with anti-ringing clamp + contrast-adaptive sharpening as AMD CAS/RCAS; visibly crisper, a little more stair-stepping without MSAA; off). **Measure on this phone** runs the current view with each switch and each part left out, timed with GPU fences, and prints a table (also in the log) — ask the user for a screenshot of it to decide defaults for the phone.
- Measured (software GPU, full phone resolution, town scene): frame −14 % town, −6 % street, −2 % platform (the grand station building's pixels dominate), −10 % overview and wide; triangles 3.2 M → 0.9 M. Cost shares (town): buildings 34 %, water 18 %, trains 16 %, shadows 8 %, trees 6 %.
- Not done / candidates: track edits still recompute the whole terrain (carve, render heights, normals, streams; ~1 s here, more on the phone) — a dirty-region version would need care; the water texture still converts on first upload; Mali-specific `mediump` for colour math was not attempted (8 km world coordinates need highp).

### Earlier (4.0.0, 8 Nov)
User asked (two rounds): upgrade-available notifications top right (tap flies to the village, short explanation of the upgrade and why); the sawmill redesigned from their photo as a water mill by a stream (move mills to streams, make a brook if none), turning wheel, people working, the wood-mill station exactly the same; test on hills/flat/rotations, nothing colliding/floating/sticking out. Then: culvert headwalls stuck out of the ground, the stream was cut off square and did not flow in, the back of a culvert showed — dig a ditch so the culvert is the lowest point (photos: a pipe in a stone headwall at the end of a ditch; a headwall flush with a gravel road); small streams may be just a pipe in a ditch; research real culvert placement and game river techniques; a river quality setting; a road menu that works exactly like track building.
- **Upgrade notifications** (`UpgNotes`, top right): one chip per village with an upgrade available; tap flies there and opens the village panel with a short why (`UPG_WHY`, `.vp-why`).
- **Sawmill** (`buildings/sawmill.js`, models `sawmillA`/`sawmillB` = brook on +z/−z of the flume): brick ground floor, board-and-batten upper floor, shingle roof, iron stack, lean-to log shed with a jack ladder, raised stone wheel pit and tailrace, flume on trestles from an intake/weir upstream; yard with logs, lumber stacks, sawhorses, cart. `KIT.sawWheel` turns (object kind 11), spray at the flume end and pit, steam from the stack. Workers: sawyer, cant-hook man, stacker, two plank carriers (`sawWork`). Placement (`placeSawmills`): stream candidates scored by slope/fit, a rill promoted to a brook, else `makeBrook`; a tailrace stream piece runs from the race end to the brook. Station slots unchanged. Tested seeds 39536/1234/4242/777, both mills, stations on all three sides.
- **Culverts in ditches** (`Life.applyCulverts`, `Life.trenchDepth`, `R.buildPatches`): each face is found exactly (bisection between the last open and first piped ribbon point; the water is cut there via the interpolated hide flag `0.5/t`). The ditch follows the stream away from the face: full depth at the face (headwall: coping just above ground; bare pipe: ~0.25 m cover), floor falling 1.2 % toward the pipe, meeting the natural bed (fades by 7×depth, 9–26 m), sides ~1:1.25, behind the face the ground comes back inside the headwall body (or as a bank over the bare pipe). Depth is measured from the lowest ground just behind the face. Terrain: every 8 m cell a ditch touches is cut out of the full-detail terrain (`uPatch` R8 mask, texture unit 28; FS_TERRAIN and the shadow FS discard there when `uChunk.w==0`) and redrawn from an n×n patch (6/10/16 by quality) with exactly the drawn heights at its edges (same corners and diagonal as `R.drawnH`) minus the ditch depth; patches draw only for LOD 0 chunks and in the shadow pass. The stream ribbon drops by the ditch depth per vertex (`aP.y`, uploaded in runs by `R.uploadStreamPts`). Lake water that the ground used to cover is discarded in patched cells. Trees/bushes/rocks in a ditch are removed (`R.sinkVeg`). Streams narrower than ~1 m (scale < 1.45) get `culvertPipe` (concrete pipe with a socket and a few stones), wider ones the stone headwall. Open gaps under 18 m between two pipes are piped through (two faces close together looked like a pit).
- **Texture unit note**: unit 22–24 are the lake FFT's working units; the patch mask first sat on 22 and was silently overwritten. Use 28+ for new fixed units.
- **Rivers quality** (`P.riverQ`, Quality tab, presets low 0/medium 1/high 2; apply 'streams' rebuilds the ribbons): ribbon point spacing 4.5/3/1.6 m, ditch patch detail 6/10/16, stream shader ripple layers 2/3/4 (`uFlood.z`).
- **Road building** (Build → Roads): the same Pieces / Draw / Route strip as track (`Build.target` 'road'|'track', each with its own `pc`/`rt` state). Pieces: curves 12 m (sharp) / 40 m (gentle), length ±, ⟲⟳, New road, Junction (tap any road: starts square to it), Demolish (removes the road ending at the start), Place; gold rings are the open ends of roads you built (`Roads.ends`); a piece ending near a ring joins it with an S-curve, near any other road it meets it. Draw: follow the finger (bends ≥ 12 m), ending on a road or ring joins it. Route: `Life.routePath` (scenic/direct). The plan shows as a road-wide band over the map (`Build.roadTick`, green/amber steep/red), info gives length, tightest bend, steepest, bridge length, cost (45/m). Too steep (>45 %) refuses. Undo restores the road list (`Roads.undoL`). Bus stop / Remove road or stop / buses unchanged in the row below.
- Research for culverts/rivers (sources given to the user): headwalls flush with the embankment face, invert at or just below the bed, stream bed the lowest point (Kings County culvert installation, Alberta CSP detail, FAA AC 150/5320-5C, pdhonline C619); game rivers: carve the bed into the heightfield along the spline, flow-mapped ribbon, density by distance (simonschreibt "River", Peytavie et al. 2019, engineered.at River 2k19).
- Not done / limits: ditches are drawn only for LOD 0 terrain (far away the culvert sits at its floor under the coarse ground, unseen); the ribbon drop is linear between ribbon points (a few cm off on the ditch ends at low quality).

### Earlier (3.9.0, 8 Nov)
User asked: LODs for stations; close the hollow platform back; stairs only at the grand (clock tower) station; the grand station with a platform on both sides of its track; second track only for the grand station (+ unlocks on the upgrade) with a banner explaining the upgrade; with two tracks a platform on both sides of every track (building+platform | rail | platform | rail | platform), people using the stairs; a sweeper at the grand station, in autumn leaves build up, swept into piles, bagged, carried inside. Answers: small station far-side people walk round (no foot crossing); second track 7.2 m out with a full 4.2 m island platform.
- **LODs**: every station piece already had 3 levels (110/350/2400 m); counts now: station 177k/26k/2.3k, stationTown 331k/48k/4.4k, fbT1 6k/3k/0.3k, fbT2 9k/5k/0.4k, shelter 0.6k/0.5k/0.2k, platform pieces ≤0.3k.
- **Hollow platform back (fixed)**: plain pieces (`plat0`, z to 6.5 so they tuck under the building) had their back wall dropped by the kit's plot clipping (plot z1 was 6; faces whose centre lies outside are skipped). Plot z1 is now 7 for all platform pieces (render check: `check-platform-back.png`).
- **Footbridge only at the grand station**: kit pieces `fbT1` (one track: stairs onto the building platform and the platform across) and `fbT2` (two tracks: stairs onto the building, island and outer platforms), `P.footbridgeN(xa,xb,zA,zB,yd,stairL,stairs[])`. The default station has none; far-side people walk round by the streets (`stFar` false for small stations).
- **Grand station layout**: a platform across the line (pieces on side −f, railing at its back, ramps, a shelter at model x fb0−17) → with a second track it becomes an island platform (`plat4`/`plat5`: coping and white line on both edges, no railing, lamp+bench every third; no shelter). Second track (`Build.addTwin`) only for the grand station, `KIT.TWIN_G`=7.2 m; its outer platform has the shelter. The + button shows only for grand stations without a second track; `addTwin` refuses otherwise with a toast.
- **Routes**: platform indices 0 building, 1 across/island, 2 outer (`Life.plat`, `platsOf`), `fbPathTo(psi,a,b)` over the footbridge between any two; `doorSide` opens coach doors toward either platform. At the grand station passengers get off on both sides (random), those on the far/island/outer side cross back over the footbridge; people boarding a train on the second track cross to the island or outer platform; far-side people come in up the farthest platform's end ramp (`farRamp`) and over the footbridge, far-side homes the reverse. `homeIn(v)` picks a standing house clear of the station for people going home (one walked into the building before). `stFoot` covers −6…6 (one track) / −13.2…6 (two tracks).
- **Upgrade banner** (`Banner.grand`, `#banner`): when a station's town reaches its full size (st.grand, saved; not shown for stations loaded that way): what was rebuilt and that the second track is now available, with Show me / OK, auto-hides after 16 s.
- **Porter and leaves** (`Life.updateStationCare`, `stClean` per grand station near the focus): in autumn drifts (`leafpatch`, 46 leaves, scale by amount) land on all platforms about once per 40 s × leaves setting × wind; the porter ('sweep' figure) comes out of the front door when they add up (>3.5) or once each morning out of autumn for a short brush; sweeps the nearest drift (current platform first, crossing the footbridge for the others) onto one of two piles per platform (`leafpile`), kneels to bag each pile (`leafbag`, ~1 per 1.6 of leaves), carries the sacks one by one in through the front door (sack drawn at the hand), then goes in. Stepped test: 26 drifts on 3 platforms → 6 piles → 6 sacks → all carried in → porter home. Piles are placed clear of columns, benches, carts, the shelter and the stairs.
- Tests: town scenario (banner, + refused before the upgrade, 7.2 m separation, kit pieces, alighting on all three platforms, footbridge used up to deck height, nobody visible inside the building), small station (no footbridge/shelter/island pieces, no +, + refused), porter stepped test with screenshots, regression suites all pass. tools/render_building.js knows shelter/fb pieces.
- Not done / limits: old saves with a second track from 3.8.0 at a small station keep their 4.5 m track, but its routes now assume the grand layout. Leaf drifts are not saved.

### Earlier (3.8.0, 8 Nov)
User asked: check stations in every situation and rotation, no mesh/texture glitches, sensible routes (people clipped through the building), a + button for an extra parallel track (player connects it), people using the footbridge, a driver and a conductor, short platforms that still work (answers: plain parallel track; driver in cab + conductor on the platform; only coaches at the platform open and the train pulls up for the rest, with a subtle progress bubble).
- **Level track** (`Net.levelStation(st)`, on build and when a platform grows): the platform stretch (centre ± half + 4 m) is set level at the centre height via segment `prof`s, ramps 12–160 m (2.5%) blend back, stops at junctions/line ends. Real stations stand on level track; before, the level building stood on sloping platforms.
- **Curve rule** (`Build.curveSide`): on curves tighter than R 450 m the building goes on the outside (inside, its straight front closed in on the track; canopy columns came within reach of trains); the ghost's ⇆ refuses with a toast.
- **Terrace ground** (carveTrack, passenger stations): a level rectangle in the building frame (x from the model span or the platform ±(len/2+5), z −11.5 … back +4.6; second platform: −6 … 7.5) at rail −0.18, with cutting/embankment slopes (cutSlope/embSlope) beyond, instead of the old soft blend. Scenario test (8 stations: 4 headings, R 300 both ways, R 900, a 4% slope): ground under the building was −3.5…+4 m off the floor, now −1.5…+0.5 (within the plinth); track 0 cm off level; columns ≥ 2.14 m from the track centre.
- **Pieces**: footbridge is its own kit piece (`fbG` far stairs to the ground, `fbP` onto a second platform; `KIT.FB` x ranges), platform end ramps `platEa/platEb`, plain platform pieces reach under the building front (z to 6.5) so curved platforms leave no gap, lamps moved off the stairs, rear doors with stone steps (default x 0, town x −6.8).
- **Routes** (Life): `stIn` forecourt → rear steps → booking hall (hidden 2–7 s) → front door → platform spot; `stOut` the reverse; people from the far side of the line come over the footbridge (`farIn`; with a second platform via its ramp end); leaving passengers whose home is on the far side go back over it. The station road starts behind the rear door; with no road (village street within 8 m) people use the village street graph to the forecourt. `stFoot` marks building + platforms (+ the tracks between two platforms): village street links passing within 1.8 m are cut (`vgraph`, key includes `stVer`), stroll targets and straight walks avoid it (`safeSpot`), and walks planned before a station appeared are re-planned. Test: 0 of ~2,600 visible walker samples inside the building (was 34–746 per run before the fixes).
- **Second track** (`Build.addTwin`, green + on the ground beside a station in the Stations tab): exact offset arcs (k/(1−k·o)) 4.5 m out on the side away from the building over the platform + 24 m each way, heights copied, two free ends (gold rings) to join up; refused over bridges/tunnels. A twin station (`twinOf`/`twinId`, same name, platform on the outer side) with a brick waiting shelter (`shelter`). Its passengers wait at the main platform and cross the footbridge to board; alighting passengers cross back (`fbPath`). Trains wait up to dwell+25 s for people still on their way. Arrival detection now requires the train to be on the station's own track.
- **Short platforms**: passengers ride in a coach (`p.ci`); `platCoaches` = coaches beside the platform; only those open (`stopPhase`); then `Drive` pulls the train up (`moveUpBy`, ≤ 2.2 m/s, not past a line end) and works the next coaches, until all are done. Bubble in the train card: "⚠ Platform 44 m · train 114 m", coach progress bar, "Pulling up for the next coaches…"; the station chip warns too; status line shows it. Also fixed: long trains (mid more than 28 m from the centre) were never recognised as standing at the station. Test: 6-coach (114 m) train at 44 m: 1 → 3 → 6 coaches, all 60 passengers off at their coaches.
- **Crew**: people kinds `drv` (blue drill, grease-top cap, red neckerchief) and `cond` (navy frock coat with brass buttons, gold-band peaked cap, green flag); pose 9 raises the flag. Driver and fireman stand in the cab (hidden in cab view). The conductor (`tr.cond`, `Life.updateCrew`) steps out of a coach at the platform at each stop/phase, and when the train is ready blows a pea whistle (`Sfx.guard`), raises the flag, gets in; the train leaves only then (the loco whistles). Before a pull-up the conductor gets in without the flag.
- tools/e2e.js screenshots get 180 s (the headless software GPU needs > 30 s per frame with two full-detail stations in view; the profile shows the CPU 99% idle).

### Earlier (3.7.0, 8 Nov)
- **Victorian stations** (`buildings/station.js`, from the user's two "Ravenbrook" reference images): `station` (default: two-storey red brick house with a big cross gable over the platform with paired arched windows, ornate cream bargeboards and finials, one-storey wing with its own small gable, stone quoins/bands/voussoirs, slate roofs with iron cresting, tall chimneys with pots; slate canopy on cast iron columns with spandrel brackets and a dagged valance, hanging clock, hanging lanterns and baskets, name boards (blue/gold, lettering is suggested by gold strokes, not real text), gas lamps, benches, planters, luggage cart with trunks, notice board, low wall with railings, green lattice footbridge with stairs over the line) and `stationTown` (shown when the nearest village is at the top level, `Life.LEVELS` last: long two-storey range with three cross gables, dormers with pinnacles, square clock tower with four clock faces, gablets, corner pinnacles and a slate spire with lucarnes, finial and cross). LOD0/1/2: 183k/29k/2.5k (town 342k/52k/4.8k) triangles. New kit material 24 = bricks (world-aligned stretcher bond on walls, pavers on flat faces, fades to an average colour at distance); added in kit.js MATS and the FS_KIT main mapping/cav list.
- Local frame: track along x through the origin (rail top y 0), platform z 1.5..5.7 (top 1.0), building behind (z >= 5.8) facing -z. Instance rot = heading + π (`Life.kitInst`, from `stInfo`; `si.dx/dz` are already flipped for the far side).
- **Platform pieces** `plat0..3` (4.1 m): brick body, brick paving, stone coping with a white edge; 1 lamp, 2 back railing, 3 railing + lamp + bench + planter. `stationPieces(st,town)` lays them every ~4 m over `st.len`, following the track; inside the model's stretch (`ST_SPAN`) plain, in the footbridge stair zone plain, beyond it railings with a lamp and bench every third. Passenger stations no longer draw the toy `R.stationMesh` (cargo stations unchanged); the town `stationhall` instances are retired.
- **Station side**: `st.side` (+1/-1, saved). New stations default to the village's side of the line (`Build.stSide`); `updateStations` applies it to `_f` for passenger stations. The walking road to the village now starts behind the building (15.5 m out). Station ground carve: along max(28, len/2+6), across 18 m.
- **Station ghost** (Build, stations tab, Station tool): tapping the track no longer builds at once; it shows a ghost (`Build.stg`) drawn every frame on `#ovl` by `StationUI.drawGhost`: platform strip and building footprint (pulsing gold, dashed), a ⇆ drag handle and a label. Drag the handle or the platform to slide it along the track (`Build.down/move/up` with `stDrag`; `fitPlat` keeps the platform on track at dead ends). Pending bar: Discard / ⇅ Other side / Build it. Build it runs `placeStation` inside `Busy.run` (the ground is levelled only then). Tapping off the track with no ghost still builds a siding station as before (sawmill slots and open ground stay immediate).
- **Platform arrows** (`StationUI.arrows`, `#stArrows`): in the stations tab every platform within view gets a round outward arrow (8 m longer at that end, 2000 if money is on) and a small inward one (8 m shorter) at each end; the centre moves by 4 m so the other end stays put; refuses past a dead end, 44–172 m. The old Longer/Shorter chip tools still work (16 m, both ends).
- Tested: ghost tap/drag/flip/build/extend scripted (`t/ghost.js`), in-game views of both stations by day, after `growNow` to town, an extended 60 m platform on the far side, and at night (`t/stgame2.js`); regression suites pass (e2e only when run alone: the headless renderer is too slow for its 30 s screenshot when other runs share the CPU).

### Earlier (3.6.1, 8 Nov)
- **Busy card** (`Busy.run(text,fn)`, `#busy`): a card with a CSS-animated spinner (compositor transform, keeps turning while the script is busy) is shown, the work runs two frames later. Used for the road/bridge rebuild after a village levels up (`Life.busyText` "X is growing: laying out new streets…"). Life.update guards with `roadsBusy`.
- **Track bed never buried** (user screenshot: sleepers half in a dirt cut). Cause: the ground is drawn from corner heights (mean of 4 cells, 8 m cells) and triangles; next to a cutting the corner means pull the drawn surface over the ballast although the bed cells are at formation level. Measured on 5 routed lines (2 km world): before, 97% of track points had ground >0.15 m over the ballast, 11% had sleepers buried. `R.clearTrackBed(T)` (end of `computeRenderHeights`) samples the drawn surface exactly as the GPU builds it (`R.drawnH`) on a 1 m x 0.4 m grid along open track (not on bridges/tunnels, not within 6 m of a tunnel span) and lowers triangle corners that stand above the allowed height (`R.trackBedAllowed(e)`: 0.2 m over formation up to 1.6 m out, then following the ballast shoulder), biggest contributor first, never below that height; the height comes off the corner's cells that stand highest above their own bed level (`T.bedY`, written by `carveTrack`), so bed cells on a steep grade are not taken. After: 0 of 4314 points (2 km) and 0 of 5833 (8 km) over the ballast; 30–50 ms per run. Render heights only (T.H unchanged).
- Ballast shoulders now run on to 3.8 m / 2.66 m below the rail (was 2.7 / 1.4) and their foot follows the drawn ground down where that is lower, so a dug cutting shows a gravel slope instead of a floating edge (at free track ends on high embankments this is a tall gravel face).
- Test scripts: scratchpad `t/sinkr2.js` + `t/sinkm.js` (routes + measurement), `NOBED=1` for the old behaviour.
- `TREIN` exports segPoint, segY, spanAt, segNearest, sampleH for tests.

### Earlier (3.6.0, 8 Nov)
- **User report (two phone logs, Mali-G715)**: lakes showed dark/sand stripes (a glitch seen earlier in development); one WebGL context loss after regenerating worlds three times (last an 8 km one); ~1 s stalls; grass blotchy/square; wants train load indicators and remaining passengers/cargo; straight gorges should meander.
- **Lake stripes** (not reproducible in headless SwiftShader, also not with the user's save): FS_WATER now decides where water is from the smooth terrain depth again (`depthT`); the depth-buffer depth only refines it within 150–400 m and only where both agree; the slope derivatives are taken before any discard. Needs a phone check.
- **Stalls**: the phone log showed `bridges: 93 in stone ... 1085 ms` on every road rebuild. Now `R.bridgeCache` keeps each bridge's packed geometry (key: place, size, deck), so rebuilds only build new bridges (7–34 ms after the first). Lanes added while playing no longer trigger a full road rebuild: `R.addRoadPieces` + bridges for that lane only. `R.buildRoads` reuses its arrays. `rebuildRoads` logs a timing breakdown (gather, distance field, find bridges, bridges, crossings) so the next phone log shows what is left. Tree clearing for a plot only scans its chunks. In headless the full distance-field upload can take ~2 s because SwiftShader's GPU queue is slow; on a phone it should be one frame.
- **Context loss**: not reproduced. Render targets are deleted correctly on resize; the loss came right after the third world regeneration (8 km, ~450k bridge triangles then); the bridge cache also lowers rebuild memory churn. Recovery path works (the log shows the restart).
- **Grass** (`FS_TERRAIN`): no per-triangle colour jitter on grass (made 8 m squares); the forest mask is read 4x around a noise-warped point (soft irregular edge instead of cell steps) and darkens less; noise octaves are rotated (`rn`) so nothing lines up with the grid; clumps softer; spring flowers are small dots up close instead of recoloured triangles.
- **Seats and load**: 24 seats per coach (`SEATS`); the rest keep waiting on the platform. `LoadUI`: a train standing at a station within 700 m shows a card with a passenger bar (aboard/seats, "+n boarding") and a bar per cargo kind in its wagons (20 per wagon), easing toward the real value; every station within 700 m shows a chip with people and goods still waiting. Checked: 40 waiting for one coach → 24 board, 16 stay; card and chips render.
- **Gorges**: the depression-breaching outlets (`genWater` step 1) used to be carved along the D8 steepest path on the filled surface (ruler-straight on flats). Now the path is traced, smoothed (9 cells), given a meander (amplitude up to 6 cells growing from the lake and easing out at the end, wavelength 26–44 cells, a second harmonic) and carved along the curve with the same falling floor and 48° walls. `T.gorges` keeps the curves (debugging). Checked on the user's seed: the three longest gorges now wind; lakes unchanged.

### Earlier (3.5.0, 7 Nov)
- **Buses and lorries** (`Buses`, `BusUI`):
  - Each vehicle has `b.stops` (stop ids, driving order) and `b.allStops` (new stops join it until it is edited); default order = nearest-neighbour tour; buses skip cargo bays. `Buses.cur(b)` replaces the old global `stops[leg % n]` (also in `Crane.lorry`).
  - Road graph `Buses.graph()` from `Life.roads` (not garden paths or squares): points every <= 8 m, shared points merged (1.5 m), loose road ends joined to the nearest other road within 7 m; rebuilt after `rebuildRoads`. `roadPath` = heap Dijkstra; fallback `Life.routePath` over the land (shown "off the roads").
  - Lane: road line rounded once, 0.9 m to the right; pulls in 1.15 m at the stop. Speed limited by braking for the stop, bends (heading change over the next 14 m) and the vehicle ahead in the lane (same direction, within 1.8 m sideways: stop at 9.5 m centre to centre, smooth braking before); ties at the same spot go to the lower id; a new vehicle starts 10 m behind those at its first stop; a dwelling bus waits if one is pulling out right in front.
  - Buses and lorries drawn at 0.75 scale (7.5 m village bus) so they fit village lanes.
  - Bus list: Build → Roads → "Bus list": every vehicle with status (at/to/waiting behind), passengers, Go to, Stops editor (order, road distance from the stop before, round length, ↑ ↓ ✕, add a stop, remove the vehicle).
  - Saved: `buses.list` (name, goods, stops, allStops); old saves (count only) still load as buses over all stops.
  - Checked (2 km world): 3 buses on one route for 10 simulated minutes: 100% of driving samples on roads, never closer than 9.5 m in the same lane, 42 legs, passengers carried; panel reorder/remove and the save round trip; a lorry loads wood at a sawmill bay and drives its legs; the four regression suites pass.
- **Next ideas**: shops/bank assignment for kit houses; benches (sitting pose exists); right-of-way at junctions (vehicles crossing at an angle do not wait for each other yet).

### Earlier (3.4.0, 7 Nov)
- **User (7 Nov, after 3.3.1)**: lakeside paths got chains of bridges; people lay in the lake; shore foam blocky; "pipes not implemented" (two brown boxes, water ran over the street); asked to test every feature properly; update the people as asked before. They asked whether to raise the effort setting: the real fix is scenario testing (each fix is now checked in-game in the situation the user showed, at 2 km and the default 8 km world).
- **Lakes**: `Life.lakeAt/nearLake/awayFromLake`: `routePath` output and `layWay` steps keep 3 m from drawn lake water; `findBridges` never bridges a wet run that is lake (river bridges near lake mouths stay). Beach visitors only where no water is drawn within 1 m (search up to 30 m inland). Checked at 8 km: 0 lake-edge bridges, 3 of 11769 road points within 2 m of lake water, 0 of 30 beach people in water.
- **Water depth** (`FS_WATER`): depth now from the depth copy (view-ray thickness x vertical), so shallows and foam follow the drawn ground, not the bilinear height (that made 8 m squares). Shore foam = distance to the waterline (depth / bottom slope from derivatives) under 1.6 m, broken by a moving lace, plus a faint line at the edge.
- **Culverts**: stream vertices carry a pipe flag (stride 32, attribute 2); FS_STREAM discards where the interpolated flag > 0.5, i.e. exactly half-way between an open and a piped point, where the headwall stands. The mouth is a kit model (`KIT.models.culvert` in buildings/bridge.js; KIT_TYPES 'culvert'; LOD 90/300 m): fieldstone headwall with a real round hole, dark pipe, dressed ring, coping, wing walls, apron. Only plots, garden paths and squares hide streams now; village streets crossing streams get stone bridges again. Checked: water runs into the pipe; a lane over a stream shows a stone bridge.
- **People**: `peopleMesh(kind)` for PEOPLE = man, woman, child (0.62 scale, bigger head), elder (grey hair, stick), post (blue coat, cap, satchel), gard (straw hat, hoe), gardw (watering can), sweep (broom); `peopleFarMesh` beyond 80 m. Object kind 22: material = palette + 10*part; VS_OBJ bends knees/hips/shoulders and leans by pose (iB.y*10: 0 walk/stand, 1 kneel, 2 hoe, 3 water, 4 sweep, 5 talk, 6 sit, 7 run/jump, 8 hammer; iB.w = gait speed); FS_OBJ palettes (tunic, trousers/skirt, skin, hair, hat/scarf, shoes, apron, leather). All people (walkers, beach, market, bus stops, builders, villagers) go through `put` in `Life.prepare`.
- **Daily life** (`Life.updateVillagers`, villages within 900 m of the focus): gardeners at `KIT_WORK` spots per house type for ~2.3 h a day (not in rain/winter), sweepers at the gate 7–9.5 h, chatting groups on the square/streets 8.5–19.5 h, children playing tag on the square (or the end of the green) 10–18.5 h, an evening crowd at the inn 18–23 h, and the postman's round 8–11.5 h (nearest gate first, along `vpath`, 2.5 s at each gate). Strollers and walkers going home follow `vpath` on the street graph (`vgraph`: lane points, junctions within 9 m, a foot node per garden path, gate nodes). Checked: 95% of walker samples on streets/paths/squares (rest: junction short cuts); the station tests still pass (board_check: 10 boarded).
- **Next (done in 3.5.0: buses)**: shops/bank assignment for kit houses; benches for sitting people (pose 6 exists but nothing uses it yet).

### Earlier (3.3.1, 7 Nov)
- **User (7 Nov, after 3.3.0)**: bridges had no detail; pipes worked badly; streams looked bad (should look like the lakes); tiled streets unrealistic, sand paths preferred.
- **Bridges** (`buildings/bridge.js`, render `docs/style/14-bridge.jpg`): `KIT.bridge(spec,lod)` builds a medieval stone bridge per crossing in local coordinates (road along x, y=0 at the bed): one round arch over a stream (span from the stream width), a row of arches with piers and cutwaters over a river; spandrel/parapet walls in material 23 (stone courses aligned in the world: FS_KIT maps 23 to 21 with q from world xz/y, so courses run on across strips), voussoir rings with keystones, arch barrels, coping stones following the hump, string course, end pillars with ball caps, sand deck. `R.buildBridges` builds LOD 0 and 2 for every bridge into one kit-format VBO (`R.packKit`, `R.kitVaoOf`, shared with the buildings) with one instance each; `R.drawKit` draws them (LOD0 under 170 m, frustum and 1.8 km culling, shadow pass LOD2). Stream bridges are now 7–12 m long with a 1 m hump; river bridges stand 2 m above the water (`findBridges`, which also records `lvl` and `sw`). The old box bridge mesh is gone.
- **Stream water** (`FS_STREAM`): pebbly bed seen through the water, tinted with the lakes' shallow/deep colours (deeper in the middle and in wide streams), ripple normals at three scales dragged downstream, Fresnel sky reflection, sun glints, caustic shimmer, foam only as small streaks on steep riffles and a faint lace at the banks, a damp pebbly bank strip beyond the water line (perennial streams), snow on the bank in winter.
- **Culverts**: a hidden point only collapses when both neighbours are hidden (`R.stCol`), so the water runs at full width up to the mouth; open stretches of 2 points (~6 m) or less between two pipes stay in the pipe; `culvertMesh` is smaller (pipe radius 0.42 scaled to the stream width, 0.6–2.4x), a sandstone ring, a dark tube and end inside the wall, low fieldstone headwall and wings.
- **Streets**: `FS_TERRAIN` draws kind-0 roads (village lanes, country/station roads, paths, squares) as packed sand: ragged grassy edge, worn ruts, grassy crown on wide roads, a few pebbles up close, puddles in the ruts when wet. The setts are gone (kind-1 gravel roads unchanged).

### Earlier (3.3.0, 7 Nov)
- **User's requests (7 Nov, second batch)**: culverts instead of keeping plots off streams; church from their reference photo in the kit style, fitting the village plan; all new buildings must work with seasons, snow and lit windows, stained glass in the church; village plans after real western European villages, wiggly and branching, also on hills; people and buses "if it fits in one go" (NOT done this run: next).
- **Church** (`buildings/church.js`, renders `docs/style/13-church*.jpg`): plastered nave on a sandstone plinth with quoins, round-arched stained-glass windows (`archWin`), half-timbered front gable, sandstone porch with round-arched double door, steps and lantern, side tower (plastered base, half-timbered belfry with louvres and two clocks, slate skirt, ribbed copper onion, lantern, small onion, cross), slate roof, churchyard (graves and crosses, box hedge, sandstone wall with pillars and an open iron gate, gravel paths, flower beds, lamp, bench, thujas, trees). Plot `K.plots.church` 25 x 27 m; ~135k triangles at LOD0. In the game `KIT_OF[3]='church'` (the old box church mesh is no longer drawn).
- **Kit seasons/night**: material 22 = stained glass (`stainedC` in `KIT.GLSL.MATS`; dim by day, lit at night by `uMisc.x`). `K.tree` canopies carry aux 0.9 and `flower()` aux 0.6: `VS_KIT` shrinks them away in winter (canopies) and late autumn/winter (flowers); `FS_KIT` turns canopies to autumn colours and yellows blades and flowers; snow on up-facing parts as before. Checked with forced `Weather.seasonW` / `snowCover` (headless time runs too slowly to wait for it).
- **Culverts**: streams are no longer avoided by plots. `Life.applyCulverts(bbox)` hides stream points under plots (plotOn), village lanes and garden paths (`r.way`/`r.h`) and squares (village level 1+) by collapsing their ribbon vertices (`R.setStreamHidden`, partial `bufferSubData`; `R.stC/stV/stHid/stGrid/stSS` kept by `R.buildStreams`), and puts a `culvertMesh` (fieldstone headwall, wing walls, round pipe with sandstone ring, capstone, rubble) at every hidden/visible change. Called after `buildStreams`, each new house/lane, level-up and save replay. Village lanes and garden paths no longer get stream bridges (`findBridges` skips `r.way||r.h`).
- **Village plans** (`v.plan`, chosen at generation): `hill` when the ground falls > 11 m within 45 m (main street along the contour, church and inn uphill/downhill of the square, plots may fall 6.5 m, streets up to 25% grade), else `cluster` 45% (irregular square, 3–4 bending arms), `anger` 27% (no square: two streets bow round a lens-shaped green `v.green`, the church stands in the green, the inn at one end) or `street` (one long street, a short side lane). Streets meander (`o.meander`), lanes fork at 35–70° mostly outward (`newLane`), at most `4 + houses/3` lanes. If the church finds no room on the square it takes the best plot nearby (`growHouse` with `o.vt`). Village sites may now fall up to 16 m (so hill villages exist). Every village gets at least a stub street (guards a crash in the country-road step).
- **Next steps, in order**: (1) people (routines + detailed toy people with LOD, walk on streets/paths), (2) buses (stop list with leg/round distances, bus list button, lane driving, queuing), (3) shops/bank assignment for kit houses (the r <= 6.5 rule excludes them).

### Earlier (3.2.0, 7 Nov)
- **User's answers (7 Nov)**: villages grow live, reacting to stations and roads (option B); people: all activities in one go, a little toy-like but with normal detailed clothing, with LOD; order villages, then people. Also asked: fix streams (done), fix buses (not yet), remodel the church in the kit style (not yet). Long start-up is fine.
- **Next steps, in order**: (1) church in the kit (render for approval first), (2) people (routines + detailed toy people with LOD, walk on streets/paths), (3) buses (stop list with leg/round distances, bus list button, lane driving, queuing).
- **Streams (3.2.0)**: `R.buildStreams` rounds the D8 path with two Chaikin passes, resamples every ~3 m and splits it into pieces of 48 points with a bounding box (`R.stPieces`; `R.drawStreams` culls by frustum and 3 km and merges neighbouring pieces into one draw). `VS_STREAM` puts every vertex on the terrain triangle that is drawn there: per-chunk LOD in `uCL[64]` (from `R.chunkLod`, shared with `R.drawTerrain`), same grid step and diagonal as `gridMesh`, `cornerH`; lift 5 cm + 0.5 mm/m. Plots, house circles and village squares keep off streams (`Life.sgrid`, `streamNear`, `streamHitsRect`; only perennial streams, not rain rills).
- **Villages (3.2.0)**, all in `Life`:
  - Generation: square, then `layWay` lays the main street (two arms) and a side street in 10 m steps toward the flattest way (stops at water, track, plots, other streets 20 m away, the square); church and inn on the square as before (`h.fixed`); then a hamlet of `n0` houses (3–5 × villageSize^1.2) by the same `growHouse` used while playing; `v.R0` = planned radius.
  - `growHouse`: candidates every 2.5 m on both sides of all streets and roads within `maxD = R0·(1.1+0.06·houses)+50` (village lanes, country/station/industry/player roads, so houses ribbon along roads). Score: nearness to the square, attractors (`attractors`: station 0.9, bus stops 0.5, country-road starts 0.3, exp(−d/70)), neighbours (infill), village lanes +0.25, jitter. Type by distance (`zoneType`: shops near the square, cottages, farms outside). Each plot is tried at 3 set-backs; `fitsRect` (method now) checks plots, terrain fall < 5 m, water, track, streets (1 m), squares, streams.
  - `newLane` when no plot fits: carry a street on or branch at right angles (not within 28 m of the square), toward the strongest attractor; at most 2 lanes in a row without a house (`v.idleLanes`), then wait 90 s.
  - While playing (`updateGrowth`, every 1.5 s): `wantHouses = n0 + gp/8` (cap n0 + 30·villageSize^1.3); up to `ceil(missing/4)` (1–4) sites at once; a site takes 55 s (farm 75 s) in three stages drawn with `siteMesh(0..2)` (foundation, planks, sand; timber frame, scaffold, ladder; rafters and topping-out bough) plus 2–3 builders in `sitePeople`. `houseOn` = `plotOn` and `prog>=1`; garden paths use `plotOn`.
  - Live edits are local: `flattenLive` → `R.patchTerrain` (heights, normals, chunk bounds for the patch only), `R.clearVegRect` (trees/rocks in the plot), `R.addRoadPieces` (garden path stamped into the kept road distance field `R.roadD/R.roadK`, patch upload). New lanes trigger a full `rebuildRoads` (bridges). About 10–45 ms per new house on the 8 km world.
  - Saving: each village keeps `v.log` (`['w',width,...pts]`, `['h',x,z,rot,type,hash]`), saved in the snapshot and replayed in order on load (`replayVillage`, skipping entries that no longer fit). Checked: 35 houses before and after a reload.
  - Village panel shows "(n being built)".
- **Known**: the bakery/restaurant/bank-house assignment only takes houses with r ≤ 6.5 m, so no detailed house can become one (as in 3.1.x; the bank upgrade can't appear). Fix with the people/shops work.

## Rolling stock and farm: reference (14 Nov 2026)
**Locomotive kinds.** `LOCOS` (next to `VEH`) maps a kind to its vehicles, meshes and the loco-frame points the game needs:
`std` = the green loco (meshes 0/1), `'01'` = DB 01 118 (meshes 34/35). Fields: `chim` (smoke), `drain` (cylinder cocks), `whistle`,
`eye` (cab camera), `crew` + `crewY` (driver and fireman figures), `R` (driving wheel radius: 4 exhaust beats per turn), `te` (pull factor).
`locoSpec(tr)` reads `tr.veh[0].lt` (undefined = std). `Trains.locoPair(lt)`, `Trains.setLoco(t,lt)` (refuses when the longer loco does
not fit behind), `consist(n,livery,lt)`, `goodsConsist(n,lt)`; saves store `lt`. UI: "🚂 Green / 🚂 01" buttons in the selected train's
row of the train list; `Drive.locoKind` is the kind a newly placed loco gets. Anything new that needs a loco position must go through
`locoSpec`, never fixed numbers.

**01 118 geometry** (loco frame: x forward, rail top y 0, front buffer +7.6): bogie axles 6.05 / 3.85 (wheels 1.0 m), drivers 2.3 / 0 / −2.3
(2.0 m, main crank on the middle one), trailing axle −6.2 (1.25 m), boiler axis 3.05, running board 2.25, cab −5.2…−7.25, cab floor 2.05,
smokebox 4.75…6.95, chimney 5.9, cylinders 4.32…5.62 at z ±1.13 (casing = `vhull` over the cylinder r 0.5 at y 1.02 and the valve chest
r 0.36 at y 1.86). Tender: ±4.0, bogies at ±2.45 (axles ±0.95 from them), tank 1.45…3.3, upper part to 4.3 (z ±1.15).

**Valve gear** (all in the vertex shader, VS_VEH; per-vertex `aAnim` = type, side 0/1, extra, driving wheel radius; uniforms uG1–uG3 from
`G01`, set in `R.drawVehicles`): 1 turns with its wheel (wheels, crank bosses, return crank); 2/3 coupling rods (crank circle, ±quarter
turn); 4 main rod (big end on the crank pin, small end on the crosshead line); 5 crosshead, piston rod, union link (slide by d1);
6 eccentric rod (return crank to link foot); 7 expansion link (rocks about the pivot by φ); 8 radius rod (slides with the die, d2);
9 combination lever (shear between d1 at the bottom and d2 at the top); 10 valve spindle (rigid, at the lever height `aAnim.z`).
Rest geometry is built with every crank pin at its axle centre; the shader places it. The die flips with the last direction the wheels
turned (`tr._gs`). Changing any position means changing `G01` and the mesh together.

**Hopper and grain.** `hopperMesh()` is mesh 6 (the grain wagon kind keeps its id, so old saves load). Weathered rust paint is FS_VEH
material 9 (noise patches by local position), grain is material 8 (kernel speckle). `grainHeapMesh()` (mesh 36) has smooth normals and
is drawn in `drawTrains` like the ore heaps: base height `1.55+1.95·f`, height scale `0.12+0.4·f`, f = load/20.

**Number plates**: `vplate(M,centre,face,'01 118',h,plate,figure)` draws seven-segment figures on a plate (faces 'x', '-x', 'z', '-z').
Other lettering is suggested with lines (`vsign`).

**Farm** (buildings/farm.js, 4.9.0): kit models `farmstead`, `grainTower`, `grainArm` (instanced per frame by `Life.armInst`: turned and
stretched to the spout position), `farmAll` (render only). A farm is a fourth station-slot kind (`Life.slotInds`, 4 sides in
`sawSlots(fm)`, `st.farm={mi,k}`); `Life.farmTower(fm)` stands the tower 11.7 m from that station's track. Loading: `Crane` kind 'farm'
(`runGrain`, `grainWork`), `Crane.stopAt` brings the first two empty hoppers to the arm, the arm fills one then swings to the other, then
`tr.grainMove` makes the train draw up two wagons; `tr.grainStuck` when the track ends. Grain now only comes from farm stations.

## Findings and open questions (14 Nov 2026)
- **Real proportions of the 01**: the first build (4.10.0) put the cab right behind the drivers; the user's station photo showed the cab
  ~4 m behind the rear driver with a long firebox in between. Measured from that photo with the 2.0 m drivers as the scale; total length
  kept at 23.9 m by making the tender 8.0 m. If the user sends a side drawing, recheck the bogie-to-driver gap (1.55 m now).
- **Colours from the photos**: rods red (not steel) on 01 118; valve gear parts bare steel; boiler satin black (material 1 gives the sky
  sheen); number plates gold on the cab and tender, white on the smokebox door.
- **Cost**: loco ≈24.7k triangles, tender ≈9.4k, hopper ≈5.1k, grain heap 0.9k (green loco 2.8k). No LOD for vehicles yet: if the phone
  slows with several 01 trains, add a far mesh (wheels as discs, no valve gear) chosen by distance in `drawTrains`.
- **Not tested on the phone yet**: everything since 4.7.1 (ghost checks, step 6, farm, 01, hopper). Ask the user for a phone check of
  frame rate near the farm and with an 01 train.
- **Not done / ideas**: the arm still swings across the track (the picture had it along the track); hopper bottom doors don't open
  (grain only leaves by Goods delivery); no lettering beyond plates; the 01's lamps follow the old lamp code (not checked at night);
  the green loco and the 01 share chuff sound timing via `R`.
- **Test camera trick**: `Cam.update` pulls the target height to the ground average; for close-up test shots override `Cam.ground`
  (see `tools/rolling_views.js`), otherwise the camera sinks to rail level.

### How the user works
- Ask clarifying questions before long code. Split big requests into steps; they test each step before the next.
- Keep replies short. Be honest about what was and wasn't tested.
- Add a setting whenever something is uncertain.
- They notice shortcuts: removing gardens for convenience was rejected ("I want gardens and fences, make it work").

### Art direction (approved 7 Nov)
- **Man-made things**: cel-shaded, detailed diorama style, rustic and weathered, like the user's 9-building reference sheet (forge, cozy cottage, merchant's shop, tavern, farmhouse, guardhouse, mill, warehouse, windmill).
- **Trees and landscape**: stay as they are (the user likes them).
- **Building technique**:
  - real geometry for shingles, tiles and stones, plus a procedural bump in the shader;
  - weathering: moss, lichen, dirt splash, algae, rain streaks, cracks, plaster fallen off to show brick, soot;
  - a two-band toon light;
  - ink lines (renders only so far);
  - bendy roofs (ridge sag, eave flare);
  - gardens with fences.
- **Renders**: `docs/style/8-cozy-cottage-v2*.jpg`, `9-tavern*`, `10-farmhouse*`, `11-shop*`, `12-in-game.jpg`.

### Building kit (the most recent work)
- **Source of truth**: `buildings/`. `kit.js` holds the builders, materials (`K.M`) and the standalone renderer; `cottage.js`, `tavern.js`, `farmhouse.js` and `shop.js` register `KIT.models[name]`.
- **Loading**: since 4.14.0 trein.html loads `buildings/*.js` directly (no embedding).
- **Preview**: `node tools/render_building.js <name> <out.jpg> ['{"game":true,"lod":1}']` (Playwright + SwiftShader, about 1 s per render).
- **In the game**:
  - Game mode: `K.plot` from `KIT.plots` keeps everything on the plot (gardens, fences, props) and drops the render surroundings (boxes over 20 m, anything centred off the plot, `K.grass` lawns).
  - LOD from the same model code:
    - 0: everything;
    - 1: no shingles or stones; roofs painted as rows (material 20), walls painted as courses (material 21); parts under 0.12 m dropped;
    - 2: only parts over about 0.9 m.
  - LOD distances: under 110 m, 350 m and 2400 m, picked in `Life.kitInst` whenever the camera moves 4 m. (A bug fixed today: it used to be picked only when the village data was rebuilt.) The shadow pass draws one level coarser.
  - Vertices are packed to 32 bytes (48 MB for 4 types x 3 LODs); built at start-up in about 1–3 s.
  - Shader `R.pKit` (VS_KIT/FS_KIT) reuses `KIT.GLSL.MATS` with the game's sun, ambient, shadows, cloud shadow, snow, fog and night windows (`uMisc.x`). `R.drawKit(pass)` runs after `Life.draw`.
  - Phone result: 65 fps at 2.19M triangles.
- **Villages**:
  - Variants map to types through `KIT_OF`: 0/5 cottage, 1 shop, 2 farmhouse, 4 tavern (on the square); 3, the church, keeps the old mesh.
  - Oriented plot rectangles (`rectOf`, `rectHit` SAT, `fitsRect`: other plots, streets within 2 m, the square, slope under 5 m, water, track). `flatRect` levels the whole plot.
  - The front path starts at the gate (`KIT_GATE`); chimney smoke comes from `KIT_CHIM`. Street slots are every 8–12 m.
  - Villages hold fewer, roomier houses than before.

### Still to do (older list from 7 Nov; the current order is trein-plan.md, steps 7–13)
1. **Ink lines in the game.** The approved look has them, but only the offline renderer draws them.
   - Plan: stencil-mark the kit pixels in the main pass, then a full-screen edge pass on depth, plus normals or a part id if a second target is cheap.
   - Keep trees and terrain without ink.
   - Check the phone's fps.
2. **Church in the kit**, so the last old box house goes.
3. **Remaining types from the sheet**: forge/blacksmith, guardhouse, mill (water wheel), warehouse, windmill. Same workflow: render, fix, user approval, embed, add to `KIT_TYPES`, `KIT_OF` and `KIT.plots`.
4. **Old run 2** (asked 5 Nov, not done):
   - buses: a per-bus ordered stop list showing the distance of each leg and of one round, a bus list button, lane driving on the roads, queuing instead of clipping (the bus code in `Buses` is crude);
   - more detailed people up close.
5. **Quality plan steps B–F** (see "Quality plan" below): the railway and roads in the new style, vehicles, terrain (rivers carve straight D8 canyons with 48° walls; they should meander), and polish (seasons and night for the new models, remaining mesh flicker).
6. **OpenTTD gap list**: given to the user, not started.

### Known caveats
- **Start-up**: the kit build adds about 1–3 s on desktop, more on the phone. It could be deferred or cached.
- **Old artwork**: the snow and autumn looks of the old box houses don't exist for the kit houses; only roof snow is handled.
- **Test speed**: headless tests are slower now (heavier scenes). `board_check` may run out of time before the 30 s stop ends; that's not a logic failure.

### Tests and tools (headless Chromium + SwiftShader; never reinstall Playwright)
- **Boot runner**: `node tools/boot.js trein.html <out> [script]`, with env `WS` (world size) and `MR` (map resolution).
- **Test scripts**:
  - `tools/e2e.js`, `crane_e2e.js` (WS=2048), `step1_checks.js` (2048), `step2_checks.js` (2048);
  - `signal_check.js`, `board_check.js` (2048), `ui_checks.js` (2048), `lake_check.js`.
- **Meshes**: `node tools/meshcheck.js trein.html <out> [regex]` checks the old meshes.
- **Rolling stock views**: `node tools/rolling_views.js <outdir> '[["front",7.2,0.35,0.08,14,2.5]]'` (01 + tender + 3 hoppers at 20/10/0 t;
  NOHOP=1 without hoppers, CAB=1 adds cab views; a view named "gear" is rendered at four quarter turns of the wheels).
- **Farm grain cycle**: `node tools/farm_grain_check.js <outdir> <side 0-3>` logs fill levels, arm phase and train status every 4 s.
- **Building renders**: `node tools/render_building.js farmAll out.jpg` (also farmHouse, farmBarn, farmShed, farmYard, grainTower, grainArm with '{"game":true,"lod":N}').
- **Syntax check**: `for f in js/*.js buildings/*.js; do node --check $f; done` (a `//` comment once swallowed code on a one-line edit; use `/* */` inside lines).
- **Pitfalls**:
  - headless frames are slow, so use `waitForTimeout` generously, set screenshot `timeout` to 180000, and use `deviceScaleFactor` 2 via a copy of boot.js for user-facing shots;
  - villages show houses only as they grow: use `Life.addGrowth(v,400)` and wait about 30 s.


## Ground rules
- Toy low-poly models, with photo-real light, water, clouds and mist.
- Three rounds; each one is tested on the Pixel 9a before the next.
- Keep each reply small: earlier long replies were cut off.
- Add a setting whenever something is uncertain.

## Done: building kit in the game (with gardens, fences and LODs)
- **Loading**: trein.html loads `buildings/kit.js` and the models directly (4.14.0; the embed step is gone).
- **Game mode**: `K.plot` (`KIT.plots[type]`, local rect, front -z) keeps everything on the plot (gardens, fences, beds, props, fence-line tufts). It drops the render surroundings: boxes over 20 m, anything centred outside the plot, and `K.grass` lawns.
- **LOD from the same model code** (`K.lod`):
  - 1: no shingles; roofs are painted rows (material 20); stone walls are painted courses (material 21); parts under 0.12 m dropped;
  - 2: only parts over about 0.9 m, a 4x2 roof grid.
  - Sizes: cottage 99.6k/12.9k/2.0k, shop 93.9k/9.1k/1.7k, farmhouse 114.8k/16.2k/4.1k, tavern 156.6k/15.3k/2.5k triangles.
  - Distances: under 110 m LOD0, under 350 m LOD1, under 2400 m LOD2, re-picked in `Life.kitInst` whenever the camera has moved 4 m or the houses changed. (It used to be picked only when the village data was rebuilt, so houses kept the level they had at load.) The shadow pass draws one level coarser.
  - On the user's phone: 65 fps at 2.19M triangles.
- **Memory and start-up**: vertices packed to 32 bytes (48 MB for all 12 meshes); built at start-up in ~1–3 s on desktop.
- **Renderer**: `R.pKit` (VS_KIT/FS_KIT) reuses `KIT.GLSL.MATS` (bump and weathering; weathering heights use local y). It has its own toon light from the game's sun, sky ambient, shadows and cloud shadow, plus snow, fog and windows that glow at night. `R.drawKit(pass)` runs after `Life.draw`.
- **Villages**: house variants 0 and 5 are cottages, 1 shops, 2 farmhouses, 4 the tavern on the square (3, the church, keeps the old mesh).
  - Placement uses oriented plot rectangles: SAT against other plots, street samples within 2 m, the square, slope under 5 m, water and track.
  - `flatRect` levels the whole plot; the house front path starts at the garden gate (`KIT_GATE`); chimney smoke uses `KIT_CHIM`.
  - Street slots are denser (8–12 m) because plots are wide.
- **Village view cost**: about 1.4–1.9M triangles, including the shadow pass. Check fps on the Pixel 9a. If it's too slow, pull the LOD distances in or make LOD1 cheaper.
- **Next**: ink lines in the game (stencil-mask the kit pixels, then a depth/normal edge pass); a church in the kit; the remaining sheet buildings (forge, guardhouse, mill, warehouse, windmill); then run 2 (buses, people).

## Building kit (detailed house types, Nov 2026)
The user approved the style: cel-shaded diorama, rustic and weathered. References are their 9-building sheet (forge, cozy cottage, merchant's shop, tavern, farmhouse, guardhouse, mill, warehouse, windmill).
- **Files**:
  - `buildings/kit.js`: the shared kit. Builders: box, beam, cyl, ico, quad, tri, stones, shingles/tiles, window, bendy gable roof, gable fan, chimney, tree, bush, barrel, crate, pot, ivy, grass, dirt. It also holds the materials and the renderer.
  - `buildings/cottage.js`, `buildings/tavern.js`, `buildings/farmhouse.js` and `buildings/shop.js`: one file per building type, registered in `KIT.models[name]`.
  - `K.patch` lays an irregular ground patch (earth, gravel); use it instead of rectangles.
  - Render one with `node tools/render_building.js <name> <out.jpg>`.
- **Geometry**: real overlapping shingles or clay tiles (lower edges lifted, staggered, a few missing or replaced) on a bent roof (ridge sag, eave flare, wobble), individually laid stones, timber framing, reveals and frames on the windows.
- **Vertex format**: 16 floats: pos, normal, colour, material, uv (-1..1 per face), face half-size in metres, seed, aux (soot amount).
- **Materials** (`K.M`): paint 0, leaf 1, glass 2, glow 3, shingle 4, plaster 5, wood 6, stone 8, grass 9, soil 10, metal 11, deck 12, grass blade 13, end grain 14, bark 15, barrel stave 16, lane 17, clay tile 18, cobble 19.
  - Every material has a procedural bump: bevels, grain, cracks, pillowed stones, voronoi cobbles, ruts.
  - Weathering: moss and lichen (orange on clay), dirt splash and algae at wall feet, rain streaks under the wall tops, plaster stains, hairline cracks and fallen patches showing brick, soot on chimney tops.
- **Render**: shadow map, two soft light bands, sky/ground ambient, SSAO, ink lines (depth, normal and part id; thinner between tiles and stones; none on plants or ground), haze, warm bloom, tilt-shift, grade.
- **Size** with surroundings: cottage ~122k triangles, tavern ~204k, farmhouse ~159k, shop ~132k. These are the close-up level of detail.
- **Next, not started**: get these into the game (step A). Port the material shader into `FS_OBJ`, add the ink and AO passes, add LOD levels (simplified, then far with the roof as a flat textured surface), and make village plots fit the building footprints.
- **Renders**: `docs/style/8-cozy-cottage-v2*.jpg`, `docs/style/9-tavern*.jpg`, `docs/style/10-farmhouse*.jpg`, `docs/style/11-shop*.jpg`.
- **Merchant's shop**: slate roof (the clay-tile material in grey-blue), a front dormer, a leaning stone chimney, an open shop front (the ground floor is split around the opening) with counter and shelves, a striped awning, crates of produce, sacks, barrels, a chalkboard, a sign with scales, and a picket-fenced herb garden.
- **Farmhouse**: half-timbered house on a stone base with a veranda, an attached plank barn (one door open on the hay, hayloft with pulley), a lean-to with firewood and a hand cart, a fenced vegetable garden with a scarecrow, and a farmyard with chickens, hay bales, a trough and a wheelbarrow.

## Quality plan (proposed 6 Nov 2026, waiting for the user's go)
The user wants man-made things cel-shaded but detailed, with a diorama vibe; trees and landscape stay as they are; LOD for speed.
- Style example: `docs/house-style-before-after.png`, rendered by `tools/proto/cel.js` + `cel_page.js` (standalone, uses the game's mesh helpers).
  - Lighting: two-tone toon light (warm lit, cool shadow, hard shadow edge).
  - Ink: screen-space lines from depth, normal and a part id; the line colour is a dark version of the local colour; nature gets no ink.
  - A light tilt-shift.
- Steps:
  - A: cel pipeline in the game, building LOD, new houses with gardens, village streets that grow with the village.
  - B: all other buildings in the style.
  - C: railway and roads (track, signals, crossings, bridges, tunnels, road hierarchy).
  - D: vehicles plus bus logic (former run 2) plus detailed people.
  - E: terrain (meandering rivers instead of straight D8 canyons, valleys with banks, faster generation).
  - F: polish (seasons and night for the new models, leftover mesh flicker, UI).

## Request of 5 Nov 2026 (two runs)
- **Run 1, done in 3.1.0**: signals, boarding and doors, 30 s stops, longer platforms, locomotive plus individual wagons (mixed allowed), fast forward, build UI tabs, hold-to-hide camera, trip card, village upgrade bar.
- **Run 2, next**:
  - buses: a per-bus ordered stop list showing the distance of each leg and of one round, a bus list button, driving in a lane on the roads, queuing instead of clipping;
  - more detailed people when the camera is close.
- **OpenTTD gap list**: given to the user, not started (see the end of this section).

## Done in 3.1.0 (run 1)
- **Signals are always obeyed**:
  - `Net.occAll` (block → set of trains) replaces the single-train `occ` check; the old check missed a second train in the same block.
  - An automatic train reserves the block beyond a green signal (`tr.resB`) once it is within normal braking distance plus 25 m, so two trains never claim one block.
  - `Net.sigAhead` serves every train, driven ones too: `tr.redAt` is the distance to a red signal.
  - In `Trains.step`, when stopping 3 m short of a red signal needs more than 0.9 m/s², the train brakes as hard as it takes (`tr.ebrake`, status 'Emergency stop: red signal').
  - The lamp shows what the approaching train sees (`Net.face`): green when it may go, red behind a train.
  - Test: `tools/signal_check.js` (sudden red at 40 m and 72 km/h, a normal red, the block clearing, a driven train, the lamp).
- **Boarding**:
  - Coaches are entered over their open end platforms through the end door.
  - `Life.doorPath(pose, si, end)` = platform edge beside the end platform → on the end platform (coach floor height) → through the door.
  - Walkers follow `w.bp` (points with an explicit height `w.y`), then go on as before.
  - Alighting walkers come out the same way, then cross the platform.
  - `doorOpenMesh` is now an open end door: a dark doorway and the leaf swung inside. It used to stand on the side walls, where the coach has no door, at the wrong height.
  - Boarders are paced (`w.spd`, 1.5–4.2 m/s) to be aboard before the stop ends; stragglers miss the train.
  - Test: `tools/board_check.js` (stop time, nobody inside a coach body, screenshots).
- **30 s stops**: `dwell` default 30 (10–90). The timetable is off by default (it held trains up to 30 game minutes). Saves before 3.1 move dwell to 30 and switch the timetable off.
- **Fast forward**: the corner button `#btnFF` cycles 1, 2, 4, 8 × (`App.ff`, not saved). Trains and cranes take substeps of ≤ 0.05 s (up to 16 a frame); life, weather, money, goods and the clock get dt × ff.
- **Longer platforms**:
  - Stations tab tools 'Longer platform' and 'Shorter platform' change it in 16 m steps (`st.len`, 44–172 m, €4000 a step when money is on).
  - Extra 4 m platform pieces (`platPieceMesh`, vehicle meshes 32/33, lamp and bench on every third) follow the track beyond the 44 m station.
  - Trains stop centred on the platform: `stopAt` base = min(len/2 − 3, train/2).
  - People wait and stand along the whole platform (`si.half`).
- **Trains wagon by wagon**:
  - One 'Add locomotive' button places a loco and tender. The trains list opens with the wagon picker: every kind (coach, timber, grain, produce, mail, gold/silver/diamond ore), any mix, added at the rear, '−' takes the last one off.
  - The picker shows the consist in order and its length.
  - Mixed trains board passengers at village stations and do goods at every station.
- **Build UI**:
  - Tabs with labels: Track (method row: Pieces, Draw, Route), Stations (signals, stations, platform length), Roads.
  - The profile, bridge and tunnel row (`#bTrackOpts`) and 'Remove track' show only on the Track tab.
  - New icons: `pieceKit`, `longer`, `shorter`.
- **Camera hold**: holding the drive bar's camera button for 500 ms hides the drive bar and keeps the camera. `#cine` shows a camera-mode button (cycles the modes) and an exit button that brings the controls back.
- **Trip card** (`TripFX`): when a train unloads at a village station, a card pops up over the station. The fare counts up, the village's growth bar toward the next size fills with this stop's points, sparks fly, and a level-up line appears when the village grows. Only within 420 m of the camera; gone after 6 s.
- **Village label**: a thin bar toward the next upgrade the village can buy (`VillageUI.nextUpg`: half growth toward the size it needs, half passengers carried). It turns gold once one can be bought.
- **Tests**: `tools/ui_checks.js` covers the tabs, a mixed train, a long platform, the trip card, the camera hold and the village bars.

## OpenTTD gap list (given to the user, not started)
See the reply of 5 Nov. In short:
- train orders (a stop list with full load / unload / non-stop);
- one-way and path signals with passing loops;
- a station catchment preview;
- station ratings;
- per-train profit and running costs;
- depots, breakdowns and servicing;
- industries that grow and close;
- subsidies;
- news;
- clone train;
- a minimap;
- terraforming;
- an era with new locomotives.

## Plan agreed with the user (3 steps, each tested on the phone before the next)
1. **Done in 2.8.0**: sawmill redesign (logs, no planks), wooden travelling gantry crane loading timber wagons in the yard, per-train wagon editor, sunbathers off the squares, squares only once a village has grown.
2. **Done in 2.9.0**: upgrades, all €1 for now but keeping their unlock requirements (size, transport), each with a badge like farming:
   - sawmill;
   - gold, silver or diamond mine (60% of villages get one random type);
   - bank (available at town size; mines deliver to it);
   - docks with the steamboat for lake villages (bought per village; the steamboat runs once a lake has two docks).
   - Castles become bus destinations: fares, and growth points for the village where the passengers boarded.
3. **Done in 3.0.0**: 8 × 8 km default world, a guaranteed big lake with two lake villages, two castles per map (Neuschwanstein, Hohenzollern), summer-only hot-air balloons, new default settings.

## Done in 3.0.0 (step 3)
- **Settings defaults**:
  - World size 8 × 8 km.
  - Map resolution 'Auto' (`mapRes` 0): 8 m cells, so 256 at 2 km, 512 at 4 km and 1024 at 8 km.
  - Automatic resolution targets 55 fps, and a 90 fps option was added.
  - MSAA off (the low and medium presets too; high keeps 4×).
  - Saves from before build 3 move autoRes 30 → 55 and MSAA 4 → 0 once, in `applySnapshot`.
- **8 km checks**:
  - The village count scales with area (`villages` is now "per 4 × 4 km"); more village names.
  - The road distance texture is 3072² above 4 km, and the old texture is now deleted on regenerate (it leaked).
  - Lakeside village streets are pulled back to dry land (they used to end in the lake, so country roads from those ends found no route; 4 failed at 8 km).
  - Generation takes about 28 s in headless desktop Chromium (erosion about 11 s); expect 1–2 minutes on the phone.
  - The 170k tree cap is reached (warning only).
- **Big lake**:
  - If the biggest lake is under min(40 ha, 2.5% of the map), `carveLakeBowl` digs a bowl in the lowest suitable basin and `genWater` runs again.
  - The biggest lake (>15 ha) gets at least two villages within 110–190 m of its shore. Shore candidates replace crowding villages, and villages are renamed afterwards.
- **Castles**:
  - `castleMesh()` is a new Neuschwanstein (~13k tris): plinth, gatehouse, Knights' House, Square Tower, Palas with dormers, Throne Hall apse, 60 m stair tower and the Bower.
  - `hohenzollernMesh()` (mesh key `castle2`, ~12k tris): bastion ring with bartizans, Eagle Gate, three Gothic blocks, chapel, four named towers.
  - Setting `castleCount` (2–4, default 2) replaced the castle chance setting. Kinds alternate neu, hoh.
  - Sites are on summits at least min(1500 m, 35% of W) apart, with a second, relaxed pass.
  - The gate faces the nearest village, with a road to it.
  - Mines keep 130 m away from castles; castle buses use `castleList()`.
- **Hot-air balloons**:
  - `balloonMesh(v)` in three liveries: a 16-gore envelope, rigging, a wicker basket and the burner.
  - `Life.updateBalloons` spawns them only in summer, 6:30–19:30, with no rain or snow and wind below 1.6.
  - They appear 0.5–1.4 km from the focus, at 120–340 m above the ground, drift with `windDir`, and bob slowly.
  - Setting `balloons` (0–3, default 1) sets the maximum number (2 × value).
  - They vanish when the conditions end or once they are 3.2 km from the focus.
- **Tools**: `tools/lake_check.js` (biggest lake, its villages, castles, steamers, docks, mines); `boot.js` takes `WS` (world size) and `MR` (map resolution) env vars.

## Done in 2.9.0 (step 2)
- **Village upgrades** (`Life.UPG`: farm, saw, mine, bank, docks):
  - Each has an owned flag on the village (`farmOwned`, `sawOwned`, `mineOwned`, `bankOwned`, `docksOwned`, all saved), an unlock level and a passenger count:

    | Upgrade | Unlocks at | Passengers |
    |---|---|---|
    | Farm | Village | 40 |
    | Sawmill | any size | 15 |
    | Mine | Village | 60 |
    | Bank | Town | — |
    | Docks | any size | 20 |

  - Each costs €1 and gives growth.
  - `upgHas`, `upgState` (none, locked, available, owned) and `buyUpg`; `farmState`/`buyFarm` remain as wrappers.
  - The label shows owned icons and a pulsing badge with the first available icon (plus a count).
  - The panel lists every upgrade the village can have: what it is, what it still needs, or a Buy button.
- **Sawmill upgrade**: a sawmill exists and works only once its village owns it (`Life.indOn`).
  - Gated on that: drawing, its lane, wood production, slot markers, label, station attachment and the crane.
  - Its clearing stays as an empty site until it is bought.
  - Saves whose sawmill stations predate this need the €1 upgrade before the crane works.
- **Mines**:
  - At generation, 60% of villages get a gold, silver or diamond mine (own random stream, so the rest of a seed's world is unchanged). It sits 160–540 m out, preferring higher ground, on a levelled 34 × 26 plot with a lane, and is stored as `Life.mines` and `v.mine`.
  - `mineMesh(kind)`: timber headframe with sheave wheels and cables to the winding drum; brick engine house with stack and boiler house; shaft house; sorting house on stilts with chutes; tub track with tubs and a miner; waste dump and ore pile with glints; assay office; powder magazine; water tank; lamps; fence; a gate sign with the mine's emblem.
  - Industry code is shared: `Life.inds()`, slots at back −38 and sides ±34, `nearSawSlot`, `indName` ("X Gold Mine"), the ⛏️ label and info.
  - No lorry bays at mines: ore goes by rail.
- **Ore goods** (`ORE`, `Goods.T`: gold 260, silver 180, diamond 420 per unit-km):
  - Produced only at stations attached to an owned mine (+0.16/s), and accepted only by villages with a bank.
  - The panel's "Accepts" line lists them.
- **Ore loading station** (`oreYardMesh`, vehicle mesh 31) for stations attached to a mine:
  - A timber ore bunker on trestle bents spanning the track, with a roof and nine pockets with spouts between the bents.
  - An inclined covered conveyor gallery from the ore yard, lamps and a weigh hut.
  - The yard stockpile (`oreHeapMesh`) grows with the stock.
  - `Crane.runOre`: the pocket over a wagon of the mine's ore opens, ore pours (`oreStreamMesh`, dust) until the hopper is full (20) or the bunker is empty, then it closes. The train waits ("loading ore").
  - Trains stop with the first ore hopper at the far end (`Crane.stopAt` by kind), and the station pad is 24 m wide.
- **Ore hopper wagon** (`oreWagonMesh`, mesh 21, `VEH.ore` length 11.4 on bogies), after the user's photo of the long-haul ore trains:
  - Body: a tall rust-red steel box with close U-stiffeners, corner posts, a heavy top chord and a belt rail; sloping discharge hoppers with doors underneath.
  - Couplers and fittings: centre couplers with knuckles and hoses, step plates, a handbrake wheel with column on the A end, end and side ladders, grab irons, an air reservoir.
  - Bogies: cast side frames, coil-spring nests, axleboxes, wheels on axles.
  - The heaped load (`oreLoadMesh` per kind) rises with the fill.
  - The wagon editor offers ore hoppers for the ore kinds that exist on the map.
- **Bank**: at generation, the fourth house nearest the square is the bank site (`h.bank`).
  - Until bought it is an ordinary house; once bought, `bankMesh` replaces it: a stone building on a plinth with a portico of four columns under a pediment, a gilded frieze and medallion, a panelled door with a fanlight, arched windows, a cornice with a balustrade, and a flag.
- **Docks and steamboat**: docks show (mesh, waiting people) only for villages that bought them.
  - A lake's steamboat appears and sails once two or more of its docks are owned (`st.off` otherwise); it starts moored at the first one.
- **Cargo-only stations** (attached to a sawmill, workshop or mine, `si.cargo`):
  - No walkers queue there, and no station road is built.
  - Passenger trains neither stop there nor rotate to them (`Net.destOf`/`arrived` skip them).
  - Bays have no waiting passengers, and passenger buses skip them.
- **Castle buses**: a stop within 450 m of a castle (`Life.castleList()`, ready for step 3's several castles) is a castle stop and is named "Castle gate".
  - 40% of passengers from village stops ride there; the fare is ×1.6.
  - Each visitor adds 0.8 growth and 1 passenger to the village they boarded in (`p.fv`); visitors trickle back from the castle.
- **Tests**: `WS=2048 node tools/boot.js trein.html out tools/step2_checks.js` (upgrade states; buying a mine for €1; a mine station filling ore hoppers; the bank switching on ore acceptance; docks and the steamboat; screenshots of the station, wagons, mine and panel).
  - A 15-minute castle bus simulation gave 32 visitors, +49 growth for the village and €47k in fares.
- **Not tested on the phone**: ore pour pacing (1.4 units/s × crane speed), mine placement on 8 km worlds, and how the panel reads with five upgrade rows.

## Done in 2.8.0
- **Sawmill** (`sawmillMesh`, plot 40 × 30, +x faces the village) shows the round-wood process. It ships logs, not planks.
  - Mill pond with floating logs and a jack ladder up to a roller conveyor.
  - Open timber saw shed with a steam-driven pendulum cross-cut saw (thin toothed blade, arm, belt), line shaft and pulleys.
  - Brick engine house with a slate roof, arched windows, flywheel and a long belt to the shed; a brick stack that smokes in the working day (`Crane.update`).
  - Water tank on a trestle; cold deck on skids; a horse skidding a log in, with a teamster (`oMerge` copies `horseMesh`/`personMesh` into a scene).
  - Cut-log stacks by the gate (`oLogStack`); office with porch, lit window and stovepipe; a gate sign with a saw-blade emblem and a fence.
  - Props: sawdust chute and heap, bark heap, grindstone, chopping block with axe, cant hooks, wheelbarrow.
  - New helpers: `oLog` (bark sides, pale end grain) and `oGable(...,roofMat,wallMat)`. Pass `0,0` for fixed colours; materials 5/4 take random house colours.
  - Sawmill and workshop now cast shadows (they were drawn after the shadow pass returned).
- **Loading sides moved to the plot edge**: `sawSlots` now sit at back −35, left +30 and right −30, because each station brings its own 14 m yard toward the mill.
- **Crane stations**: stations attached to a sawmill or workshop turn to face it (`st._f`, set in `updateStations`).
  - They draw `loadStageMesh` instead of the passenger station: stone footings, two runway rails, a timber loading platform with ramps, stack bearers, two lamp posts where the station lights are, and a tally hut.
  - No station hall stands beside a yard. The pad is levelled 21 m to each side instead of 17.
  - A train counts as arrived when any vehicle is within 22 m.
  - Placing or removing a signal or station now rebuilds the earthworks at once.
- **Wooden travelling gantry** (`gantryMesh`, `trolleyMesh`, `cableMesh`, `hookMesh`, rows `logRowMesh(k[,chains])`; vehicle meshes 10–20):
  - Two timber trestles on wheel trucks; a Howe-truss bridge with chords, posts, diagonals, ties, trolley rails, a walkway and handrail; a ladder; a steam winch house that smokes while working.
  - The trolley carries a winch drum. Ropes are stretched in the draw matrix; the hook block hangs a spreader beam with chain slings.
  - It runs in the station frame: x along the track, z across, yard on −z (`CRN` holds the dimensions).
- **Crane logic** (`Crane`):
  - One state machine per loading point. Phases: lift, travel to the stack, lower, hook, lift, travel to the wagon, lower, release, lift.
  - Rows of `CRN.unit` (20/3) units: a timber wagon holds 3 rows = 20.
  - The stacks show the station's wood stock, one row per unit.
  - Sawmill: it loads timber wagons standing within ±21 m of the yard centre, nearest first; wagons beyond the yard are not filled.
  - Workshop: it unloads onto its stacks, and `Goods.deliver` pays as each bundle is set down. The stacks are used up, one row per 45 s.
  - Lorry bays get the same gantry. It does one visual cycle per lorry visit, and lorries dwell 36 s there.
  - If the train leaves mid-cycle, the bundle goes back onto its stack.
  - Auto trains draw up with their first timber wagon at the far end of the yard (`Crane.stopAt`). They wait while the crane works or has work for them (`Crane.holds`, status "loading logs" or "unloading logs").
  - New setting **Timber crane speed** (`craneSpeed`, Trains tab, default 2.5×).
  - `Goods.trainStop` leaves wood to the crane at crane stations.
  - The old yellow derrick crane, jib, swung bundle and log pile meshes are removed.
- **Timber wagons** (`wagonMesh(3)`) are drawn empty. Their logs are drawn row by row from `v.n` in `drawTrains`.
- **Wagon editor**: the selected train's row in the train list shows its count and add buttons (timber, grain, produce, mail for goods trains; coach for passenger trains) plus "−" to take the last one off.
  - Uses `Trains.car`, `addCar` (which checks for room behind) and `removeCar`.
- **Saving goods trains**: they used to be saved as passenger trains, so they came back as coaches after a reload. `serialize` now writes `cons` (each wagon's kind, load and origin), and `load` rebuilds it.
- **Sunbathers on the square**: the beach ray started at the village centre, so a lake close to a village put the beach (towels, sunbathers, parasols) on the square. The shore point is now the last dry step, at least 14 m beyond the square.
- **Squares**: the square disc and its corner lamps are now level 1 (Village), so hamlets have only a crossroads.
- The HUD (money and its buttons) sits above the village labels.
- **Tests**: `WS=2048 node tools/boot.js trein.html out tools/crane_e2e.js` (sawmill siding, station, 3 timber wagons, full yard) and `tools/step1_checks.js` (workshop unloading pays, save round trip, wagon editor).
  - Headless runs at about 1–2 frames per second, and the game clamps a step to 0.1 s, so the tests set the crane speed to 60.
  - A 2 km boot screenshot timed out even with the old build until `--ignore-gpu-blocklist` was dropped from `boot.js`.
- **Not tested on the phone**: crane pacing (default 2.5×), how the loading stage sits on uneven ground (stone footings hide small steps), and existing saves whose sawmill stations were placed at the old slot positions (they still attach by index and turn toward the mill).

## Done in 2.7.0
**Tools** (in the repo under `tools/`; Playwright + the preinstalled Chromium):
- `node tools/meshcheck.js trein.html out [regex]` renders every mesh builder from 4 angles into `out/<name>.png` (flicker in magenta) and writes `out/report.json`. It flags:
  - z-fighting: each view is drawn twice with opposite per-triangle depth nudges; pixels that change are flicker;
  - floating parts: a connected part that does not touch the ground or the rest within 6 cm (sampled points against triangles, plus box containment);
  - degenerate and NaN triangles.
- `node tools/boot.js trein.html out [tools/e2e.js]` boots a 1 km world at 412×915 and prints page errors plus ERR/WRN log lines. `e2e.js` lays a line with 2 stations, a passenger and a goods train, and screenshots it by day and night.

**Mesh fixes** (all models now pass the checker; the remaining flicker is a few pixels):
- **Open tubes**: `oLimb` never capped its ends, so wheels, discs and logs were hollow and see-through: tractor, trailer, lorry, bus and wagon wheels, the head-saw blade, sign discs (bus stop H, bread, saw blade), station-hall clock faces, harrow discs, round bales, log ends, and the bus roof dome ends. It now caps limbs ≥ 10 cm (param `caps`; `false` keeps an open rim, as on the cart wheels).
- **Roofs hovering over walls**: the eaves now drop with the pitch, so roofs rest on the walls:
  - hip roof, 11 cm (inn); shop roofs, 27 cm (bakery, restaurant);
  - barn, 55 cm; castle Palas and bower, 70 cm (castle `roof()` now takes the wall size plus overhang, with gables on the end walls);
  - sawmill, 27 cm; sawmill office, 20 cm; workshop office, 27 cm (gables moved onto its walls);
  - station house, 33 cm (gables now reach the ridge, chimney clears it).
  - The shed's side walls stuck 0.6 m through its mono-pitch roof; they now follow the slope.
- **Missing or misplaced roofs and gables**:
  - The silo loading shed had no roof: `roofGable` had no centre, so the roof hung around the elevator. It now takes `cx, cz`.
  - The sawmill engine house and office were missing gable triangles.
- **Floating parts**:
  - Log rows: sawmill deck, side piles, `logPileMesh`, the timber wagon and the timber flat wagon now rest on each other. The deck has skids.
  - Lumber stacks: the stickers now fill the gaps and the bottom layer sits on bearers.
  - Workshop and furniture: the restaurant chairs have legs; the outfeed roller table has legs; workshop chairs turn their seat and back with their legs.
  - Lights and fittings: the bakery bread sign; the windmill gallery posts, which now also have a rail; the loco lamps, whistle and handrail stanchions (which now reach the boiler); the signal cap.
  - Animals and boats: the sheep head now sits on a neck past the grazing pivot; the sailboat jib now runs along a forestay; the steamer's upper bulwark.
  - Machines and frames: tractor axle housings and front bolster; the combine feeder house; the boom counterweight; axles on the loco, tender, wagons and coach bogies; tender and wagon springs; coach queen posts.
- **Coplanar faces**:
  - St Andrew's cross: rebuilt from flat boards, with the white faces 1 cm proud.
  - Castle: the gatehouse roof was flush with the wall top, and the square tower was flush with the terrace side.
  - Loco: the backhead now stands 2 cm in front of the boiler's end cap (it flickered in the cab view); the valances now sit below the footplate edge.
  - Houses: ground-floor windows under a door are skipped (`wins(..., door)`).
  - Other: the sail lattice, the mail-van yellow band and planks, the coach lining, the towel stripe, and the shed wall top.
- **Wrong placement or shape**:
  - Castle: the plinth is now an oblong that carries the whole terrace; arched window and gate tops are now flat arches (`oArch`), where they used to be vertical drums sticking out; the throne-hall bay now reaches the terrace; turret windows now stay on the turrets, which also get corbels; the square-tower pyramid is turned 45° to match the tower.
  - Windmill: the door and window now follow the tapered wall; they used to float 0.3–0.4 m off it.
  - Sawmill: the mill house has a real open infeed end with the head saw visible inside (a thin blade, a carriage and a log); the sawhorses and bow saw were inside the closed building and are now outside; the wall sign touches the wall.
  - Workshop: the doors were inside the office block; the shop now has a real north doorway with a lit bench inside. The sawtooth roof is now a proper north-light profile. The trade sign now hangs from a bracket, with the chair on top.
  - Station: the lamps now hang under the canopy; their posts used to run up through it.
  - Other: the bakery's lit window is now in front of its frame, which used to hide it; the loco spectacle plate no longer has open slots; the hopper wagon shows its grain inside an open rim.
- **Fewer triangles**: degenerate cap triangles in `vcyl` are gone (new `vt`), and the horizontal wheel spoke no longer has zero width. The loco went from 3332 to 2760 triangles despite its new axles.
- Bridges in all six styles were checked through `buildTrackMesh`: no flicker, no degenerate triangles.

**Pictogram buttons**:
- Main bar, sound, sky sheet (speed, season, weather, music), build modes and tools, roads, signals, route, profile, bridges and tunnels, drive controls, train list rows, and the settings close button now show 24-px line icons (`ICONS`, `svgIcon`).
- Mark a button with `data-ic="name"`. `iconize()` keeps the button's text as caption, tooltip and aria-label.
- Use `setCap(btn, label, value)` and `setIcon(btn, name)` to change an iconized button; never set its `textContent`, which would wipe the icon.
- Values stay visible under the icon (camera mode, autopilot speed). Place and Build it keep their caption (`.keepcap`). Add buttons get a "+" badge (`.add`), and Generate gets a red dot when settings changed.
- New setting **Words under the button icons** (`btnCaps`, File tab, default off).
- A long press on an icon button names it in a toast and does not trigger it (`IconHint`). The whistle is excluded.
- Hints that named buttons now describe the icons.

**Oversights fixed**:
- Bars, the sky sheet and panels are now layered above the village and industry labels. A label used to cover the sky sheet's Snow button and could take taps meant for the build bar.
- Reset everything now asks first, and also clears roads, bus stops, buses, village growth and money. Remove train now asks first.
- A removed or cleared train no longer keeps whistling.
- The sound button follows the real audio state (`Sfx.syncBtn`); it used to say "Sound on" even when audio had not started.
- Audio pauses while the tab is hidden. Held keys are released on window blur.
- The money log and the drive readout no longer rewrite the DOM every frame.
- Opening Trains with no train keeps the free camera; it used to fly to a meaningless follow view.
- The unused road-ribbon program (`VS_ROAD`/`FS_ROAD`/`drawRoads`) and the dead `sheepMeshOld`/`cowMesh` are removed, so one fewer shader compiles at boot.
- Names from save files are escaped before they go into HTML (`esc`).
- A closed village's panel hides when its village is regenerated away.
- The garbled "Out of money: repay nothing more can be borrowed" toast is fixed.
- The HUD stats line wraps instead of running under the corner buttons.

**Tested headless**: the boot has no errors; the e2e run has two trains running with no errors; the captions setting and long press work. **Not tested on the phone**: the icon legibility at Pixel 9a density, and the long-press timing (480 ms).

## Done in 1.1.0-a (step 1, fixes)
See handoff 2. In short:
- Water depth is now computed analytically; the water skirts are gone.
- The bank level is extended outward (`R.waterRender`).
- Depth buffer is DEPTH_COMPONENT32F.
- Smoothed normal map `uNorm` (unit 12) picks the terrain materials.
- Shadow bias is in metres.
- Tunnel cover: `T.tunMask`, a cut-and-cover mound, and `TUN_PORTAL`.
- Mist cards face the camera.

## Done in 1.1.0-b
- **Tunnels, tested headless:**
  - Cuttings no longer fill with phantom water. Dry cells now get level H−30; the bank extension is tagged a=0.25.
  - The water texture is re-uploaded in `R.updateTerrain`.
  - The portal face top now follows the hillside per column (`topAt`), sampled 2.5 m into the hill.
- **Contact-hardening shadows:**
  - `uShadowRaw` (unit 13) reads the same shadow texture through a sampler object with compare mode NONE (`R.bindSh`).
  - Blocker search (6 taps), then a penumbra from the blocker distance, then 8-tap PCF.
  - Shadows are sharp at trunks and soft further away or under overcast skies.
- **Lighting:**
  - `lightS(alb,N,W,ao,sh,rough)`: normalized Blinn-Phong sun specular, Fresnel sky reflection, and wetness lowers roughness.
  - `light()` uses rough .82; `lightD()` is diffuse-only (water, and the vehicles' own reflections).
- **Sky light and bounce:** sky light is brighter on the sun side. Ground bounce is green and scales with the sun (`gndA` in `R.atmos`).
- **Object AO:** objects darken near the ground, and tree canopies darken underneath.
- **Height haze:** aerial perspective in `fogc`; haze is thick in valleys and thin over peaks and in high views.
- **Auto exposure:** new setting `autoExpo` (Look tab), eye adaptation based on sun plus sky light.
- **GPU reset handling:**
  - No automatic reload any more. On reset it saves to `trein.recover` and shows a Restart button after 4 s; it reloads if the context comes back.
  - Boot retries WebGL2 up to 6 times on a fresh canvas, then explains that the tab must be closed.

## Village growth plan (agreed, 3 prompts)
1. **Done in 2.1.0** (this prompt): levels, labels, village panel with instant growth, tap-a-train.
2. **Done in 2.2.0**: agriculture becomes an upgrade (no spontaneous fields, pastures, herds, farmstead or tractors). Unlocked once a village has reached a size and done some transport; then a visual cue (badge on the label) shows it can be bought. Buying gives growth points.
3. **Done in 2.3.0**: level effects beyond houses: more people and passenger/bus/train demand; unlock buildings (church, inn, market, station hall), market stalls on the square, bakeries, restaurants.

## Done in 2.6.1 (touch camera, from the user's touch log)
- **What the log showed** (2.6.0, ~45 fps): 136 two-finger frames in mode "-" (no response until 14 px had built up), then a hard lock to either `twist` (872 frames: rotate + zoom) or `tilt` (117), never both. One-finger pan moved the target by a fixed scale (dist·0.0016 per px), so the ground slid under the finger.
- **One finger (free camera)**: `grabPan` keeps the ground point under the finger under the finger. It intersects rays with the horizontal plane through the target (`groundUnder`, no ray-march), caps a step at dist·0.25, and falls back to `camPan` near the horizon. It tracks a smoothed velocity (`Input.pv`); lifting within 90 ms of the last move hands it to `Input.vel`, and the momentum decays at exp(−3.5 t).
- **Two fingers**: no mode lock and a 4 px dead zone. Every frame applies all of:
  - rotation (da, gated above 0.25 px of arc);
  - zoom (ds, gated similarly), which also pulls the target toward the ground under the pinch centre so the point between the fingers stays put;
  - tilt from parallel vertical motion (both fingers moving the same way: sign × min |dy|) × 0.0065.
  - Build mode keeps the old pinch / rotate / pan.
- Logged as tilt / twist / tilt+twist (`Input.prev` holds per-finger positions; `Input.live` is the dead-zone flag).
- Tested headless with synthetic pointer events: the grab-pan ground error is 0.00 m and momentum is set on release; one twist-and-slide gesture changed yaw +0.36 and pitch +0.28 together.

## Done in 2.6.0
- **Industries are generic**: `Life.nearSawSlot` searches sawmills and workshops (returns kind, mi, k, slot, m); `Life.indName`. Attachments use `st[kind]` / `stop[kind]` = {mi, k} (`sawmill` or `workshop`); the save keeps both on bus stops.
- **Station tool** (Build → Signals → Station):
  - Free sides of sawmills and workshops show the post markers only while this tool (or Roads → Bus stop) is active.
  - A tap within 38 m of a free side snaps there: the station goes on track already along that side, or else on a new 70 m siding laid along the side (`Build.makeSiding`: two nodes, one straight segment, `App.trackChanged`, €7,700 when money is on).
  - A tap away from any track also lays a siding, parallel to the nearest track within 200 m, otherwise across the view, so stations can go anywhere; join its free ends to the line.
- **Wood workshops** (generate, before sledding): about one per 3 villages, the largest villages first, not near a sawmill, on open ground (lowest tree density) 50–220 m outside the village; levelled, with a gravel lane.
  - `workshopMesh` (joinery, cartwright and cooper): brick shop with a 4-tooth north-light sawtooth roof (glazed), chimney, open double doors on a lit workbench, long side window; half-timbered gable office with a lit window and a projecting trade sign topped by a big chair; open timber-drying lean-to with racked planks; sticker-stacked delivery stack; outside: chairs and a table, barrels, cart wheels against the wall, a finished hay cart, a sawhorse, a shavings heap.
- **Wood now goes only to workshops**: `Goods.woodSink(k, x, z)` is true for points attached to a workshop or within 250 m of one; villages no longer accept wood. Cranes stand at attached workshop sides too, and swing while a goods train or lorry is there (same animation).
- **Levelled plots** (`Life.levelPlot`): the average height over the oriented footprint goes into T.H and the flat mask, blended over a 9 m margin with smoothstep. Used for sawmills (20 × 15) and workshops (17 × 13). Instances use the levelled y.
- **Industry labels** (`IndUI`): round gold badges, 🪚 sawmill and 🪑 workshop, above each within 2.6 km (hidden in track-building modes other than Signals/Roads). A tap opens the shared `#vPanel` with what it does and its loading sides.
- **Sawmill extras**: 3 more log decks around the yard, 2 sawhorses with logs and a bow saw, a two-man crosscut saw resting on posts, a timber wagon loaded with logs, a big circular saw-blade sign with teeth on the mill gable.
- Tested headless: workshop and sawmill render with their badges. Snapping a station siding and the workshop cranes not checked by eye.

## Done in 2.5.0
- **Chimney smoke bug**: `Life.smoke` looped over all houses (only skipping `gone`), so hidden higher-level houses smoked. It now uses `houseOn(h)` and skips shops.
- **Sawmill redesign** (`sawmillMesh`, plot 40 × 30, +x faces the village):
  - Log deck on skids feeding an inclined jack ladder with a log on it into a long board-and-batten mill house (corrugated gable roof, windows, open infeed end showing the big circular head saw on its carriage, lumber outfeed rollers with boards).
  - Brick engine house with a tall brick stack and spark arrester.
  - Sawdust heap and slab pile; 4 sticker-stacked lumber drying piles on bearers; timber office with a porch and a lit window.
  - Generation: flat check radius 24, levelling r 26, clearing r 36.
- **Loading sides**: `Life.sawSlots(m)` = back (local −24, 0), left (0, +18), right (0, −18), each with an orientation and an inner pile point.
  - Rail: a station placed within 45 m of a slot attaches (`Life.attachSawmill` on creation: `st.sawmill` = {mi, k}, named "<village> Sawmill").
  - Lorry: the Bus stop tool tapped within 32 m of a free slot snaps a loading bay there (€12,000), building a 20 m gravel apron plus a gravel road to the nearest road if needed (`stop.sawmill`).
  - Attached points get +0.18 wood/s on top of the normal sawmill reach.
  - In build mode the free slots show white-and-orange post markers (`slotMarkMesh`).
- **Log cranes**: at each attached side, a yellow derrick crane (`craneBaseMesh`: lattice mast, winch house) with a swinging jib (`craneJibMesh`, instance yaw), and a log pile at the inner point (`logPileMesh`).
  - While a goods train (`atSt`, wagons) or a lorry (dwell at that stop) is loading, the jib cycles every 8 s: hook at the pile, swing with a log bundle (`logBundleMesh` at the tip), set down at the vehicle side, swing back. Otherwise it rests over the pile.
  - Computed in the dynamic part of `prepare`; `near` isn't defined in the static block.
- **Classic tractor** (`tractorMesh`): big rear tyres with 14 lugs and paint-coloured rims, narrow front axle with small wheels, transmission housing, long bonnet with a slatted grille, headlamps, fuel tank and radiator cap, upright exhaust with a rain cap, open platform with fenders and footboards, pan seat on a spring post, angled steering column and wheel, drawbar and 3-point links. Paint via mat 20.
- Tested headless: sawmill with a lorry bay on its left side, crane, pile and road; the tractor parked in a farm yard looks like a 1950s tractor.

## Done in 2.4.0 (goods)
- **Goods** (`Goods`), setting `goodsRate`:
  - Loading points are train stations (`'st:'+id`) and bus stops (`'bs:'+id`), each with stock {grain, produce, mail, wood}, capped at 60, produced every second.
  - Production within reach: farming villages' farmsteads within 650 m give grain 0.05/s and produce 0.035/s; villages within 500 m give mail 0.02·(level + 1)/s; sawmills within 650 m give wood 0.06/s.
  - Acceptance (`accepts`): grain and produce need village level ≥ 1 (bakery or market); mail and wood any village.
  - `deliver` pays units × Manhattan km × rate (grain 60, produce 80, mail 120, wood 50) × fareRate, adds 0.6 growth per unit to the receiving village, and shows a floating "−5 🌾 3 ✉️". `load` fills the hold (origin recorded per type) and shows "+…".
  - The village panel shows accepted goods and what's waiting at its stations and stops.
- **Goods trains**: "Add goods train" in the Trains bar (`Drive.goodsNext`) → `Trains.goodsConsist(n)` = loco, tender, then (n + 2, at least 4) two-axle wagons cycling grain hopper / covered van (produce) / mail van (PTT green, yellow band) / timber flat with logs. Meshes 6–9 (`wagonMesh(t)`), `VEH.wagon` len 9.4. Capacity 20 per wagon; cargo on the wagon objects (`ctype`, `n`, `fx`, `fz`, `from`).
  - At stations `Life.stop` hands goods trains to `Goods.trainStop` (no passenger boarding). Seated passengers aren't drawn in goods trains.
- **Lorries**: "Add lorry" in Build → Roads. They are `Buses` entries with `goods:true` (same routing and driving); at stops `Goods.lorryStop`: deliver, then load up to 16 units spread over the four types. `lorryMesh`: blue 1950s cab with rounded bonnet, flatbed with canvas tilt, headlights. Drawn as `lorries`, split from buses.
- **Sawmills** (generate, before sledding): about one per 3 villages, at the densest forest 120–380 m from a village (32 m tree grid), flat and clear of water, roads, track, houses and fields; levelled, cleared, with a gravel lane to the village. `sawmillMesh`: open saw shed with a circular saw, timber office, brick boiler chimney, log piles, plank stacks. `Life.sawmills`.
- Tested headless (money on): a lorry between Hoogveld (farm bought) and Dennenburg (town) earned €1,010 and gave Dennenburg 7.8 growth; 3 sawmills; screenshot of a sawmill. Goods trains and wagons not visually checked (no track in the test).

## Done in 2.3.0 (village growth part 3)
- **Demand by level** (lv 0/1/2):
  - Walkers heading to a station: spawn chance 0.18·(1 + 0.7·lv), queue cap 6 + 6·lv.
  - Bus stops: waiting rate 0.05·people·(1 + 0.9·lv), cap 16 + 12·lv.
  - Houses (and so strollers) grow with the level as before.
- **Shops**: at generation the 3 plain houses nearest the square (r ≤ 6.5) become shops: bakery (lvl 1), restaurant (lvl 2), second bakery/café (lvl 2). Flag `h.shop`; they're excluded from the house instances and drawn as `bakeryMesh` (brick, lit shop window, striped awning, hanging bread sign, crates of loaves, bench) or `restaurantMesh` (plastered, lit dining windows, green awning, terrace with 5 tables, chairs and parasols, menu board). The front is local −z, like houses.
- **Market** (static, rebuilt on level change): stalls on the square ring (plaza r − 3.2), skipping the street axes. Village: 4 stalls (one per quadrant); town: 16. `stallMesh`: posts, counter, produce crates, striped awning (mat 20 colours). Between 7 and 19 h vendors stand behind the stalls and some shoppers in front (`marketPeople`, via the people list).
- **Station hall**: stations whose village is a town get `stationHallMesh` (20 × 8 brick hall, tall lit arched windows, slate roof, central clock tower with 4 clock faces and a spire, platform canopy on columns), placed 9.6 m out on the platform side, rotation + π so the canopy faces the track. Recomputed each frame from `stInfo`.
- The village panel row lists what the level brings.
- Tested headless: a town square with a full ring of market stalls and vendors, the church, and the restaurant terrace. The station hall isn't visually checked (no station in the test).

## Done in 2.2.0
- **Transport grows villages**: every passenger boarding or alighting at a station (train `Life.stop`) or bus stop (`Buses.update`) belonging to a village adds 1 to `v.trans` and 0.5 growth points.
- **Farming upgrade**:
  - `Life.FARM` = {level 1 (Village), trans 40, cost 60000, growth 60}.
  - `Life.farmState(v)` returns none (no fields planned) / locked / available / owned; `Life.buyFarm(v)` (charges when money is on) sets `v.farmOwned`, re-uploads fields, reschedules farm work and adds 60 growth.
  - `Life.farmOn(f)` gates everything agricultural: `R.uploadFields` skips fields of non-farming villages (their land stays meadow, and field-work texels have no effect), herds and animals (update and draw), fences (now carry `f`), farmstead buildings (static upload), farm lane and yard (`vRoads.farmOf`), and tractors (want = 0 unless owned). Jobs on unowned fields are never taken.
  - Saved per village (`farm`, `trans`) and restored with `pendingV`.
- **Cues**:
  - The village label gets a pulsing gold 🌾 badge when the upgrade is available, and "· farming" once owned.
  - The panel shows the requirement with progress (size ✓ and passengers n/40), or a highlighted "Farming upgrade available — Buy €60.000", or the owned summary.
  - Test button "+20 passengers (test)" alongside the growth buttons.
- Tested headless: Hoogveld locked → (grow to village and 45 passengers) available → bought: owned, 1 tractor, 3 herds active, growth 100 → 160.

## Done in 2.1.0
- **Levels** (`Life.LEVELS`: Hamlet 0, Village 100, Town 300 growth points). `v.gp` and `v.level` are saved in the snapshot as `villages` and restored via `Life.pendingV` once villages exist. Every village starts as a hamlet.
- **What a level reveals**:
  - Houses get `h.lvl` at generation from their placement order (first 35% → 0, next 35% → 1, rest → 2; houses on side lanes are at least 1). The church and inn are lvl 1.
  - Streets: main and cross street lvl 0, side lanes lvl 1 (`vRoads` entries carry `vil` and `lvl`).
  - Lamps: lvl by street and position. `Life.houseOn(h)` = not gone and lvl ≤ village level; it is used for house instances, walker spawning and garden paths. Roads and lamps are filtered by level in `rebuildRoads` and the static upload.
  - `Life.addGrowth(v, pts)` recomputes the level, re-uploads, sets `roadsDirty` and toasts. `Life.growNow(v)` jumps to the next level.
- **Village labels** (`VillageUI`): DOM pills (name in gold serif, level below) projected above each village within 3.2 km, faded with distance, hidden while building. A tap flies the camera there; a 480 ms hold opens `#vPanel` (houses, growth points with progress bar, +10, +50, Grow to next level now, a note about future growth sources).
- **Tap a train**: `pickTrain(sx, sy)` finds the nearest projected vehicle centre (34–80 px). Outside build/drive a single tap selects it and opens the Trains controls; in drive mode it switches the selected train.
- Tested headless: labels over villages; Dalwijk grown hamlet → town; the panel shows 23 houses, 300 points, fully grown.

## Done in 2.0.0
- **Build → Roads** mode (`#mRoads`, `Roads` module): tools Road (follow land) / Straight / Bus stop / Remove, plus Start over and Add bus. Hooked via `Build.tap` (`mode==='roads'`), `Build.ui`, `Build.hint`.
  - Road: tap points in a chain. Each leg uses `Life.routePath` (5 m grid, prefers existing roads 0.6, bridges, maxG 0.32), or a straight line in Straight mode or when routing fails. Taps snap to roads within 6 m.
  - Roads are stored in `Roads.list` {p, w 1.4, kind 1, player} and join `Life.roads` in `rebuildRoads` (decal, bridges, level crossings) and are stamped into `roadKill` (`Life.stampRoad`) so routing prefers them. Saved in the snapshot as `roads`.
  - Cost €45/m (money mode).
- **Gravel look**: the road distance-field texture's G channel now carries the surface kind (0 cobbles, 1 gravel). `FS_TERRAIN` gravel: pebble noise, two darker wheel ruts (0.42 m in from each edge), a grass crown, darker when wet; only half the snow-clearing of cobbled streets.
- **Bus stops**: tap a road; the stop goes 1.6 m beside the road edge, named after the nearest village (within 500 m), €8,000. `busStopMesh`: yellow-green "H" sign on a pole, glazed shelter with bench. People wait (accumulating 0.06·people per second near a village, max 24); up to 6 are shown standing.
- **Buses** (`Buses`, Add bus €35,000; needs 2+ stops):
  - Each bus visits all stops in order, routing along roads (routePath road 0.12, cached per start/stop) and driving 0.75 m right of centre: up to 11 m/s, braking 1.2 m/s² into the stop, 8 s dwell.
  - At each stop passengers whose destination it is get off and pay a fare (same `Money.fare` as trains: distance × speed factor) with "−" icons; then up to 30 aboard, destinations random other stops, "+" icons.
  - `busMesh`: 1950s two-tone (red lower, cream rounded roof), window band with pillars, chrome strip, front grille, headlights (glow at night), destination board. Kind 16, pitched on slopes.
  - The bus count is saved; buses are re-created at load.
- Tested headless (money on): a gravel road leg built; 2 stops (Dalwijk, Meerhaven); a bus over 300 s simulated earned €9,874 (+€3,052, +€3,591, +€1,077 …); screenshot shows the bus at a stop with waiting people and the income log.

## Done in 1.9.4
- **Forest on 8 km worlds**: `genVegetation` has a 170k tree cap (maxT) and scanned the grid row by row, so on 8 km the cap was hit partway down and the rest stayed bare. For W > 4096 the grid is now visited in a scrambled deterministic order (idx = kk·1000003 mod total), so a cap thins the forest evenly everywhere. Worlds ≤ 4 km keep the old order (same trees as before). The cap itself is unchanged (performance; user to decide).
- **Castle** (setting `castle`, chance 0.6, apply life):
  - Site: 900 random samples, keeping summits above 35% of max height whose 24 m ring varies < 14 m, scored by height plus drop to the 70 m ring.
  - The site is levelled at the summit (r 32), trees cleared (r 48), and a winding road (routePath, maxG 0.32) runs from 30 m out of the gate to the nearest village street end if that village is within 1.8 km.
  - `castleMesh`: rock plinth and terrace; ochre-brick gatehouse with crenellations, 2 corner towers and an arched gate; courtyard walls; white Palas (26 × 13 × 26 m) with 5 storeys of arched windows (some glowing at night, mat 9) and a steep slate roof with white gables; 4 corner turrets; Throne Hall bay with balcony and conical roof; tall slender stair tower (~44 m + spire); square tower with pyramid roof; bower wing with 2 turrets; gilded finials. +x is the gate side.
  - Static instance `castle`, drawn with the barns (casts shadows). `Life.castle` = {x, z, y, rot}.
- Tested headless: the castle sits on a summit and reads clearly as Neuschwanstein-like (white palace, slate spires, red gatehouse).

## Done in 1.9.3
- **Rain**: drop count max 6000 → 3200, streak alpha 0.35 → 0.17.
- **World size**: option 8192 "8 × 8 km (experimental)" added. Nothing else changed (user asked to be consulted first on performance). With mapRes 512 the height map cell becomes 16 m (coarser terrain); vegetation, rocks, fields and villages scale with area (generation time and memory roughly 4× the 4 km world); the road distance field (2048²) gives 4 m/texel and the lamp map (1024²) 8 m/texel; the mist map (128²) 64 m cells. Proposed (not done): scale mapRes to 1024 for 8 km, cap vegetation counts, raise road/lamp map sizes.
- **Street lights**: lamps were part of the 24 nearest dynamic lights (sorted by distance to the focus), so far ones were dark. All lanterns are now rasterised into `R.lampTex` (1024² RGBA16F, unit 27 `uLampMap`, rebuilt with the static instances), and `pools()` samples it × uMisc.x (night window factor). The 24 slots stay for stations and train headlights.
- **Destination dropdown**: `Drive.tick` rebuilt the train list every 30 frames, closing the native picker. It now skips while a select inside `#trainList` is focused, and blurs after a change. Styled as `select.dsel` (dark green, gold border, rounded, custom arrow).
- **Farmsteads** (generate, after fields; fields now carry `f.v`):
  - Placement: one per village with arable fields, on the village edge toward its fields' centroid (40 tries; flat within 8 m; clear of water, roads, track, houses and fields).
  - Ground levelled within 20 m, trees cleared within 30 m, a cobbled yard disc and a lane to the nearest street.
  - `v.farm` = {barn, shed, silo, yard, unload, rot}.
  - Meshes: `barnMesh` (brick, steep tiled gable roof, green doors with white X-braces, windows, loft door, weathervane), `shedMesh` (open machine shed, mono-pitch roof), `siloMesh` (2 corrugated silos with cones, ladders, red bucket elevator with spouts, a loading shed).
- **Farm work** (`updateFarm` rewritten):
  - Tractors live at the farm yard. They only take jobs when home (preferring their own village's fields), hitch the matching implement (`TOOL`: harvest → combine, plough → plough, sow → seed drill, harrow → disc harrow), drive out along roads, and drive home after each job, where the implement is unhitched.
  - Spring is now harrow (ploughed → harrowed), then sow.
  - Harvest: a grain cart (tractor + red tipping trailer) escorts the combine 5.5 m to the side. When the field is done it drives to the silos' unload point, tips for 8 s (dust), then goes home.
  - Straw bales are scattered on the stubble after harvest; the plough removes those within 7 m as it passes.
  - New meshes: harrow, trailer, bale.
- Tested headless (2 km): 6 farmsteads; screenshots show the barn, silos, shed and yard with a tractor, and the combine with its grain cart in an autumn field.

## Done in 1.9.2
- **Exterior check**: rendered the new loco and coaches headless. Smokebox front, lamps, copper-capped chimney, brass dome, green boiler, red buffer beam, coach windows with passengers inside and clerestory roof all show.
  - Test-harness gotchas: `Build.pc.slope` must be one of auto/level/up/up2/down/down2 (unknown values fall through to steep down, so the track went 60 m underground); call `carveTrack(T); R.updateTerrain(T)` after building in tests.
- **Terminus**: reversing at the buffers keeps `lastStation` (only reset when there is a single station), so trains no longer stop twice at the end station.
- **Docks**: trees and rocks within 11 m of the dock hut and 6 m of the shore end are removed (`T.veg` arrays, scale 0) when docks are placed, after the main tree clearing.
- **Country roads**: third routing attempt (700 m margin, coarse grid, steeper allowed) for the long way round a lake, then a straight lane for pairs under 500 m with no lake on the line. The test world's Hoogveld–Dennenburg (238 m) and Meerhaven–Steenrijk (552 m) still fail; likely separated by water. Logged as WRN.

## Done in 1.9.1
- **Money end-to-end test (headless)**: a 9-piece line beside a village, 2 stations, an auto train, money on, timetable off, people 2×, 450 s simulated.
- **Root cause of zero income**: nobody ever boarded. `Life.stInfo` is rebuilt every frame (new station-info objects), but boarding and the station queue compared `w.st===si` by object identity, which never matched after the first frame. So trains ran empty and no fares were paid. Both checks now compare station ids (`w.st.st.id===si.st.id`).
- **After the fix**: 11 passengers boarded at Oost, rode to West and paid €272. Walkers then went home, and the next walkers queued up.
- **Fare tuning**: the expected trip time now allows for boarding and dwell (d/15 + 75 s instead of d/18 + 25 s). Short hops were paying the minimum 0.25 speed factor.
- **Note**: at a terminus the train stops at the last station, reverses at the buffer and stops there again (`lastStation` resets on reversal). Harmless but costs time.

## Done in 1.9.0
- **Loco** (`locoMesh`, same wheel and rod anim hooks and positions):
  - Footplate with red valances; splashers with brass beading over the drivers; cab steps.
  - Boiler with 4 brass bands and handrails on stanchions.
  - Smokebox with saddle, door (ring, dart handle, hinges) and brass number plate.
  - Flared chimney with copper cap; dome on a base; Ramsbottom-style safety valves and whistle.
  - Sandboxes; cylinders with covers and valve chests.
  - Cab: front plate with 2 glazed spectacle windows (brass rims), open side cut-outs, double roof, wooden floor (mat 7), backhead with a glowing firehole (mat 4) and gauges.
  - Buffer beam with sprung buffers and hook; 3 oil lamps.
- **Tender**: axleboxes and leaf springs, red valance, flared coal rails, heaped coal, gold lining panels, water filler, toolboxes, handrails, rear buffers and lamp.
- **Coach** (`coachMesh`, body ±6.75 with balconies to ±7.2):
  - Walls built around 8 real window openings per side: outer panels in livery c1/c2, inner wood panelling, gold lining.
  - Panelled end walls with a glazed door; end balconies with railings.
  - Arched roof plus clerestory (livery) with small windows and lamp pots; cream ceiling.
  - Interior: 8 bays × 2 sides of facing upholstered benches (back to back between bays), luggage racks, 4 ceiling lamps (mat 4).
- **Glass**:
  - `FS_VEH` `uGlass`: 2 = opaque train pass (panes discarded), 1 = glass-only blended pass (alpha 0.14 + 0.75·Fresnel, a bit more at night; premultiplied), 0 = everything else (stations and signals keep opaque glass).
  - Panes don't cast shadows.
  - The silhouette passengers on glass are disabled (uOcc 0).
- **mat 7 (interiors)**: lit with 1.5·ambient + 0.22·sun + warm lamplight at night, so cabins aren't black inside the roof's shadow.
- **Seated passengers** (`seatedMesh`, instances `seated`): up to 64 seats per coach within 260 m of the camera. A seat is occupied when a hash is below occupancy = 0.15 + pax/(coaches·16), capped at 0.9. Placed with the full pose basis (X, Y, Z), facing their bench.
- **Coach seat camera**: CAMS gets "Coach seat". The eye is at bay 3, aisle side, 2.4 m above the rail, in the first coach, looking out of the window by default. Drag to look around (`lookYaw`/`lookPitch`, like the cab); near plane 0.12; bokeh reduced.
- Tested headless: compiles; the coach view shows the wood interior, red benches and a seated passenger. The exterior shot was blocked by trees in my test spot, so the new loco and coach exteriors are not visually verified.

## Done in 1.8.5
- **Auto trains didn't stop at stations — three causes, all fixed** (verified headless with a built line, 2 stations and an auto train: it brakes from 5.9 m/s and stands "At Alpha"):
  1. The stop point is the marker + min(18, L/2), but the scan drops the station event once the head passes the marker, so the target vanished mid-braking. Now `tr.stopTgt` {id, o, rem} keeps counting down the remaining distance after the event is gone. It's cleared on departure or 20 m past.
  2. Throttle had a +0.12 bias, so near the braking curve it kept pulling. Now throttle is 0 whenever braking for something and |v| > vt − 0.4.
  3. Since the slip fix (1.7.4) brakes are adhesion-limited, so the planned 0.6 m/s² wasn't reachable. `autoDrive` sets `tr.vCap = vt` (when braking for something) and physics clamps nv to the cap, shedding at most 1.4 m/s² — physics uses its own captured `v`, so the clamp has to sit in physics, not in autoDrive.
- **Boarding**:
  - Doors at both coach ends on the platform side (`door()` uses `pose.X`·±6.75 + platform normal·1.75).
  - Open doors are drawn on every coach of a train standing at a station (`dooropen` mesh: dark doorway, door leaf slid along the side, step), oriented to the platform side.
  - Walkers inside the platform rectangle (|along| < 22.5, 1.2 < lateral < 5.9) stand at rail + 0.85, so they're no longer clipped into the platform.
  - Alighting walkers stay hidden until they step out of the door.
  - `Icons`: a floating green "+" with an SVG person when someone boards, and an orange "−" when someone gets off (DOM, `Cam.toScreen`, 2.2 s, max 40).
- **Next (requested, not started)**: redesign the steam loco and coaches with real detail; period interior; transparent windows; an in-coach/cab camera to look around and out of the windows.

## Done in 1.8.4
- **White spots (bug from 1.7.0)**: the patchy-snow threshold used centred noise `(n−.5)`, so flat cells with low noise got snow even at snowCover 0. It now uses `sw = cover·1.45 − slope·.95 − n2·.45 − n1·.3`, which is never positive without snow.
- **Draw mode looping**: the pure-pursuit look-ahead was Rmin·0.4 (8 m at the new 20 m radius), so the target fell behind and the fit circled. Now the look-ahead is clamp(Rmin·1.2, 18, 50), trail points behind the current heading are skipped, and fitting stops if the signed turn over the last 70 steps (280 m) exceeds 1.6π.
- **Tunnel mounds**: the cut-and-cover earth over portals ended in a cliff at d = 20 m and was all-or-nothing above a 16 m rise (spikes next to the portals). It now blends into the hillside with a smoothstep over 5–8.5 → 20 m and caps the rise at 14 m. Not visually verified (my headless tunnel test didn't frame the portal).
- **Station pads** (`carveTrack`): around every station not on a bridge or in a tunnel, the ground within 28 m along the track and 17 m from it is levelled to rail − 0.18 m, blending over the outer 5–6 m and marked in the track mask.
- **Sternwheeler** (replaces the side-wheel steamer):
  - About 32 m long: low hull with a pointed bow, main deck with windows and promenade posts, saloon deck, pilot house, tall twin stacks with crowns forward (connected by a brace), flagpole, wheel frame arms aft.
  - The wheel (`sternwheelMesh`: 12 red buckets, spokes, 2 rims, axle) is a separate instance 16.6 m behind the boat at axle height 2.45 m, turning with speed (kind 21; `iB.y` = −(angle mod 30°)/1.45).
  - Smoke now comes from the stack tops.
- **Not done this round**: the remaining plan items (phone test pass, further tuning).

## Done in 1.8.3
- **Docks** (in `spawnCritters`, per steamer lake): every village gets a dock if a ray from it hits that lake within 600 m and the pier can reach water with 8 m of open clearance within 46 m.
  - Docks are skipped within 25 m of the village's beach.
  - Dock data: shore point, direction to the water, length, head `px`/`pz`, berth `bx`/`bz` (6 m back from the head, 5.8 m to the side).
  - Mesh (`R.buildDocks`, built in `rebuildRoads`, drawn with the bridges): plank deck on a pile frame, edge beams, railings with a gap at the berth side, bollards, 2 lantern posts, ticket hut with a red roof, door and sign.
  - 2–4 people wait on each dock in daytime outside winter (added to the people list via `beachStand`).
- **Steamer behaviour** (`updateSteamers`):
  - With 2+ docks it cycles dock to dock. `setCourse` uses `waterPath`, a lake-grid A* with a shore-proximity penalty and 3× Chaikin, ending at an approach point 32 m out, then 12 m out, then the berth. It decelerates (a = 0.12 m/s²), moors bow-to-shore for 25–45 s with a little idle smoke, then leaves.
  - With 1 dock it cruises the loop in summer; with 0 docks, the loop as before.
  - In winter (season or ice > 0.3) it heads to the nearest dock and is laid up there. If ice > 0.5 catches it under way, it snaps to the target berth.
- Tested headless: 3 docks on one lake; the steamer cycled 1 → 2 → 0 → 1 (15 min simulated, routing 234 ms total) and was laid up at a dock in winter. Screenshot: moored beside the dock with people waiting.
- Note: the dock-site tree clearing in `spawnCritters` uses a local `clearZones` (spawnCritters runs after tree clearing), so a tree can still stand by a dock hut.

## Done in 1.8.2
- **Lakes as areas**: in generate, a flood fill over lake cells (water and shore ≥ 0.99) gives `Life.lakes` [{cells, area, cx, cz, lvl}] and `Life.lakeComp` (cell → lake id).
- **Lakeside villages**: candidates with a big lake (> 6 ha) within 110 or 190 m get +1.4 score (other terms total ~2.7), so villages tend to sit on big lakes.
- **Steamers** (setting `steamers`, chance per lake, default 0.7):
  - Lakes over 15 ha whose centroid has 18 m clearance get a paddle steamer: black hull, white strake, saloon with windows, wheelhouse, 2 funnels with red bands, paddle boxes, mast and flag.
  - Route: a closed loop of 32 rays from the centroid at 72% of the clear radius, smoothed.
  - Cruises at 4.2 m/s, stops when frozen, smoke from both funnels. Kind 14 (bobbing).
- **Beaches** (setting `beaches`, chance per village, default 0.7):
  - At generation each village rays outward for the nearest gentle lake shore within 450 m (`v.beach` {x, z, nx, nz toward the water, lvl}); trees are cleared around it.
  - On fine summer days (9–19 h, no rain, cover < 0.75) beaches within 1100 m of the focus fill with 16–28·people items: towels plus sunbathers (`lierMesh`), some with parasols (mat 18 colours); swimmers (head and shoulders, kind 14) paddling around inside the lake; people standing at the waterline (added to the people list via the sled-walker list, with their sled hidden at y −999).
- **Sledding slopes**: `findHills(gen=true, fieldId)` now runs during generate (before tree clearing), skipping fields. Trees are cleared within 8 m of every run (`sledKill`), so the open slopes exist from the start. Test world: 16 runs (was 2).
- Tested headless: 4 big lakes, 1 steamer (looks good), 5 beaches, 16 sled runs. The new village layout left 2 country-road pairs without a route (logged).

## Done in 1.8.1
- Pieces mode can now build junctions. Before, it only built from free ends, and junctions could only be made in Draw/Route mode by ending a line on existing track.
- New "Junction" button (`#pBranch`) → `Build.branchMode()`. The next tap on track → `Build.branchAt(h)`, which uses `Net.nearestOnTrack` (it lives on Net, not Build).
  - Mid-segment: `pc.cur` is a state at that point heading along the track, with `sj:{sid,t}`, and the first curve defaults to gentle left. The split happens only at commit (`commit`: `p.start.sj` → `Net.split` → start at the new node), so a cancelled junction leaves nothing behind. `plan_` now carries `sj` in `p.start`.
  - Within 5 m of a node: a node with 2 links is used directly; a free end just builds from it; a node with 3 links refuses.
  - Tapping the junction again (within 6 m) flips the branch to the other direction.
  - The new leg leaves tangentially, so `Net.junction` classifies it as a branch, and auto-routing (1.7.3) handles it.
- Tested in the page: laid 4 straight pieces, put a junction mid-way, placed a curve, and got one valid junction with 6 segments. Not tested by hand on the phone.

## Done in 1.8.0
- **Bridge styles**: bridge spans store their style as `sp[3]` (0 stone arch, 1 brick arch, 2 steel truss, 3 steel plate girder, 4 concrete beam, 5 timber trestle), taken from the setting `bridgeType` when the span is classified. `Net.split` keeps the style. Old saves (no `sp[3]`) are stone. The build bar has a style cycler button `#bBridgeType` next to Bridges.
- **Geometry** in `buildTrackMesh`:
  - Helpers: `prism` (capped), `box` (track-aligned), `bar` (member between two points), `along` (member following the track), and `pier` (battered, capped, with a plinth, skipped over track below).
  - Stone/brick: the arch walls as before, plus a voussoir ring band, parapet coping, string course, and capped piers. This fixes the open pier tops. Brick uses closer, near-semicircular arches.
  - Truss: Warren through truss, 5.4 m high, with verticals, top chords, portal and top lateral bracing, a steel floor, on capped stone piers with concrete caps. Spans 24–48 m.
  - Plate girder: two I-girders (web plus flanges, depth = span/12) with stiffeners both sides, cross-frames, walkways, handrails and posts, on stone piers.
  - Concrete: trapezoid box girder (depth = span/16), concrete parapets, single columns with hammerhead caps.
  - Trestle: bents every 4.5 m (4 battered posts, cap, girts every 5.5 m with X-bracing), stringers and guard timbers.
- **New FS_TRACK materials**: 6 brick, 7 painted steel (with rust streaks), 8 concrete (formwork bands, staining), 9 weathered timber.
- **Money** (`Money`, setting `money` default off, `fareRate`):
  - Start €200k; loan up to €500k in €50k steps (Borrow/Repay buttons in the HUD); 5% yearly interest charged per game day.
  - `check()` runs every second. New track costs €110/m plus a bridge style cost per metre (tunnel €1400/m); stations €25k; trains €40k + €15k per vehicle. Removed track refunds 50% of what was paid; split pieces carry their paid cost across. Costs that overrun cash borrow automatically.
  - `Build.commit` is refused when cash ≤ 0 and the loan is maxed.
  - Fares are paid at alighting: €350·fareRate per passenger-km (Manhattan distance between boarding and alighting stations), times a speed factor clamp(1.6 − 0.6·T/expected, 0.25, 1.3), where expected = d/18 m/s + 25 s.
  - Passengers record their origin and time at boarding (`pax.fx`, `fz`, `t0`).
  - Floating "+€" labels rise above stations (`Cam.toScreen`), with a HUD log of the last entries. Saved in the snapshot as `money`.
- Tested headless: all six styles rendered over a lake (screenshots looked right; brick colour toned down afterwards). Money unit-tested: building, station, refund, fare and HUD all correct. Not tested in real play (no track to drive on headless).

## Done in 1.7.4 (round 3d, part)
- **Audit**: scanned every line for code hidden behind a `//` comment. Found one from an earlier session in the train physics: `adh=...;// grip uses real gravity...tr.slip=...` had disabled wheel slip entirely. Fixed. No others found by the scan (pattern: `//` followed by `;`/`{` plus a statement on the same line).
- **Automatic resolution** (setting `autoRes`: Off / 25 / 30 / 45 / 55 fps, default 30):
  - `AutoRes.tick` runs from the main loop using the last 45 frame times.
  - Below 90% of the target it multiplies `AutoRes.dyn` by 0.88, at most every 3 s, down to an absolute scale of 0.4.
  - Above 130% of the target it raises dyn by 6% (slower), up to 1. It never goes above the chosen `renderScale`.
  - `resizeCanvas` multiplies by dyn. The first big drop shows a toast mentioning heat.
  - Not testable headless (no frames between evaluates).
- **Steep pieces**: Pieces mode already has Up/Down (buildGrade) and steep Up/Down (`up2`/`down2` = maxGrade, now up to 100% = 45°). Nothing to add.
- **Still open in 3d**: nicer railway bridges (waiting for feedback on what looks wrong), and testing on the phone.

## Done in 1.7.3 (junction routing)
- Junctions (3-way nodes with switches, `Net.junction`) already existed: they are built by ending a line on existing track and choosing "junction" after lifting the finger, and switches are flipped by tapping. Trains used to just follow the switch state.
- **Destinations**:
  - `Net.destOf(tr)` returns the programmed `tr.destId`, or else rotation: `tr.autoDest` starts at station (train index + 1) and moves to the next station in `Track.stations` order on arrival (`Net.arrived`, called when the train departs).
  - A programmed destination clears once it's reached, and rotation continues.
  - The UI train list has a destination select ("Next station in turn" or a station; shown when there are 2+ stations) and shows "→ Dest" in the row.
- **Routing**:
  - `Net.distMap(station)` runs a reverse Dijkstra over states (segment, direction). Successors: straight on, both branches when facing a junction from the trunk, trunk only when trailing, reverse at buffer stops for +30 m. Cached per station and cleared on `Net.changed()`.
  - `Net.autoRoute(tr)` (start of `autoDrive`) walks up to 300 m ahead along the current switch states. At each facing junction it throws the points toward the branch with the smaller distance, unless another train is within 14 m of the points. `scan` and `next` then simply follow the switches.
- New setting `stopAll` (default on): off means auto trains only stop at their destination.
- Unit-tested in the page with a synthetic Y layout: the points set to the right branch for each destination; distances correct, including reversal at buffers; rotation advances. Not tested with a running train or the UI select on the phone.

## Done in 1.7.2 (round 3c, part)
- **Falling leaves** (setting `leaves`, Life tab):
  - In autumn (`seasonW[2]` > 0.3), trees within ±80 m of the point between the camera and focus shed leaves at 60·leaves·autumn·(0.5 + wind·1.2) per second.
  - Trees are found through a 40 m grid hash of `T.veg.trees`, cached in `Life.treeGrid` and reset on generate.
  - Particle type 4: falls at 0.85 m/s with reduced wind drift, lifetime = drop height/0.8 so leaves expire as they land.
  - VS spins and flutters the quad (squashed by a sine) with a sideways sway; FS draws a pointed leaf with a midrib in orange, yellow, red or brown, opaque, without the smoke noise path.
- **Music ducking** (setting `musicDuck`): music drops to 50% while any train whistles, by up to 35% when a moving loco is within ~15–75 m of the camera, and to 85% at night.
- **Not done (needs phone feedback)**: look and weather tuning. Leaves were confirmed spawning in tree crowns headless, but not seen on screen (no frames run between evaluates).

## Done in 1.7.1 (round 3b)
- **Timetable** (settings `timetable` default on, `ttInterval` default 30 game minutes):
  - At each station stop the auto-driver picks the next departure slot on the game clock (`P.timeOfDay`), at or after now + dwell. Trains are staggered by list index·7 min.
  - It waits until that time, with a 240 s real-time cap in case the clock is paused.
  - Status reads "At X · departs HH:MM · boarding".
  - A train never leaves while walkers are still boarding it (25 s grace beyond dwell).
  - `tr.depT` resets on departure.
- **Passenger check fix**: a walker reaching the door after their train has left now goes back to waiting on the platform. Before, they were added to the departed train's `pax`.
- **Window passengers** (`FS_VEH`, `uOcc` = occupancy, seed): VS passes object-space `vL`. On coach glass (mat 2, outer faces) every window has two seats, each occupied when a hash of window/side/train/seat is below the occupancy. Silhouettes (head plus shoulders SDF) are drawn dark by day and cut out of the warm night glow. Occupancy = 0.12 + pax/(coaches·12), capped at 0.95. Locos and other meshes get 0.
- Tested headless: compiles, no errors. Not tested with a running train (the default world has no track): boards, departure times, silhouettes.

## Done in 1.7.0 (round 3a, winter)
- **Snow cover** (`Weather.snowCover`, setting `snowRate`):
  - Builds while it snows at dt/360·snow·rate (about 6 min of heavy snow to full).
  - Stays through winter, losing only dt/3000 (8× faster in rain).
  - Melts outside winter over roughly 90–210 s scaled by warmth. The old auto-fill to 0.75 in winter is gone.
- **Terrain coverage**: patchy build-up, threshold = cover·1.3 − slope − two noise octaves, so flats and noisy patches go white first.
- **Roads**: `Life.roadClear` (0–1) drops while it snows and rises while villagers shovel. The terrain shader clears road interiors (with a per-area noise threshold, so some streets are done before others) and piles banks along the road edges. `uRoadClear` is a per-program uniform set in `drawTerrain`.
- **Shovellers** (`Life.shovel`): about 3 per village near the camera while roads aren't clear (fewer at night). They walk the village streets at 0.45 m/s, offset ±1 m, throwing snow puffs to the side every 1.3 s. Mesh: person with shovel and beanie, kind 13.
- **Track**: 256² `R.tcTex` (R8, unit 26 `uTrackClear`). Every train vehicle stamps 1 (3×3 cells) and snowfall decays it. `FS_TRACK` hides the snow on sleepers and rails where it's cleared. Locos faster than 3 m/s on snowy track throw plough spray sideways from 6 m ahead (particle type 3).
- Tested headless: snowy village with the square and streets shovelled, banks at the edges. Plough spray and track clearing not seen with a running train.

## Done in 1.6.3 (round 2 loose ends)
- **Router options**: `maxG` (grade limit, default 0.3) and `road` (cost on road cells; off-road cells cost 1.8, and rivers under roads count as bridges).
- **Country roads**: a failed route is retried with a coarser, wider, steeper search (maxG 0.55), and any remaining failure is logged as WRN. Test world: 8 links built, 1 pair (467 m, likely across a lake) still fails. If that pair was an MST edge, the network is split there.
- **Tractors** route to their field with `routePath(...,{road:0.3})`, so they keep to the roads, and follow the waypoints (`t.path`, `t.pi`) at 7·speed m/s. On bridge decks they use `deckY`.
- **Level crossings** (`findCrossings`):
  - Every non-pending track segment is sampled every 2 m into a 16 m hash; each road segment is intersected with it.
  - Crossings are skipped where the track is more than 2.2 m above or below the ground (bridges, cuttings, tunnels), and merged within 10 m.
  - Each crossing gets a plank deck (`R.buildCrossings`, 8 alternating planks, top at track y + 0.1, drawn with the bridges in `drawVehicles`), two St Andrew's crosses (`xbuckMesh`) on opposite corners, and two red-white booms (`boomMesh`, kind 21: angle = `iB.y`·1.45 rad about the pivot).
  - Booms lower when any train's first or last vehicle is within 110 m (`updateCrossings`, 0.8 rad/s).
  - `R.rebuildTrackMesh` sets `Life.xingDirty`, which re-runs only the crossing search, not the road distance field.
- Tested headless with an injected test segment: the deck, crosses and raised booms render. Not tested with real built track or a passing train.

## Done in 1.6.2 (round 2c)
- **New settings**: `fieldSize` (scales field rectangles, apply life), `tractors` per village (0–3, default 1, live), `farmSpeed` (default 2×).
- **Field work**: field texel row 1 `.w` = base·1000 + result·100 + progress·99, where 0 = seasonal crop look (`cropCol`), 1 = ploughed furrows, 2 = straw stubble, 3 = harrowed. `GLSL_FIELDWORK.fieldCol` shows the result on the worked part: 4 m lanes driven boustrophedon along the field's local z, matching `Life.fieldPose`. `R.setFieldWork(k, f)` writes one texel.
- **Season jobs** (`farmSchedule`, triggered when `P.season` changes; on first load the progress is randomised):
  - Spring: ploughed → sow (shows the crop when done).
  - Summer: no overrides.
  - Autumn: grain/maize/flowers get harvest (stubble), which chains into plough; potatoes and tulips get plough only.
  - Winter: everything shows as ploughed.
  - Pastures are never worked.
- **Tractors** (`updateFarm`): per village they take the nearest open job, drive straight to the field (8·speed m/s), then work at 2.2–2.8·speed m/s (lane turns are included in the pace). The field texel updates every 0.25 s. Exhaust puffs come from the stack, and dust trails behind in dry weather (not when sowing).
- **Meshes** (kind 16, pitched on slopes; mat 20 = paint red/green/blue/orange): tractor (big rear wheels, cab, exhaust, headlight), combine (header, cab, unloading pipe), plough (4 bodies), seed drill (hopper, coulters). The combine replaces the tractor during harvest; the plough or drill trails 2.6 m behind.
- Tested headless (autumn): a tractor ploughing with the furrows appearing lane by lane behind it.
- Not tested: spring sowing and harvest views, or many tractors driving straight across villages and lakes on their way to fields (they don't follow roads yet).

## Done in 1.6.1 (round 2b)
- New settings: `pastures` (share of farm fields, 0.35), `fences` (check); `sheep` relabelled "Herd size". CROPS weight for crop 2 = pastures, the other crops are scaled.
- **Herds** (`spawnCritters`, `updateHerds`):
  - One herd per pasture: sheep 40%, cows 35%, horses 25%, sized by area. 35% of horses get a foal (scale 0.62) that follows its mother.
  - The herd centre drifts to a new random spot every 25–100 s.
  - States: graze (head down, nibbling forward), walk back within the herd radius (sheep 6, cows 11, horses 18 m), rest (cows, head up), trot (horses, 12% of moves, 3.2 m/s across the pasture).
  - Soft separation within a herd; targets clamped inside the field (`inFieldClamp`).
- **Shader**: kinds 17 cow, 18 horse, 19 sheep. Head and neck beyond a pivot rotate down by `iB.y` (graze 0–1, with a chewing bob); legs below the leg-top swing with `iB.w` (gait rate: walk 5–7, trot 11). mat 19 = horse coats (bay, dark, grey, cream).
- **New meshes**: horseMesh (mane, tail, ears, hooves), cowMesh2 (neck, head, horns, udder, tail, spots), sheepMesh rebuilt with a separate head.
- **Fences**: post-and-rail 3 m panels (`fenceMesh`, kind 16 pitched on slopes, scaled to fit each side) 1.5 m outside every pasture, with a gate gap on the side nearest the village. Built in `spawnCritters` (`Life.fences`) and uploaded with the static instances.
- Country links: candidate distance raised to 2600 m with a coarser grid for long roads, but the test world still routes only 5 links (not investigated).
- Tested headless: 10 herds, 64 animals, 620 fence panels; horses of different coats with a foal inside a fence.

## Done in 1.6.0 (round 2a)
- **Country roads**, setting `countryRoads` (None / Tree / Tree + scenic loops, default 2, apply life):
  - Kruskal MST over village pairs closer than 1900 m, plus up to 2 extra edges under 1100 m.
  - Each road joins the closest pair of street ends.
  - Routed with `Life.routePath`: binary-heap A* on a 7 m grid with up to 280² cells. Costs: slope (blocked above 0.3), a two-octave value-noise wander, lakes and houses blocked, river cells crossable at cost 14 when bridges are allowed. The result gets 3× Chaikin.
  - Stored in `vRoads` (link: true, half-width 1.55) and `Life.links`.
- **roadKill mask** (all village roads plus links): trees and rocks are cleared along roads, and fields keep off roads (`onRoad` in `fieldFree`).
- **Station roads** now use the same router (5 m grid, bridges allowed).
- **Bridges** (`Life.findBridges`, rebuilt in `rebuildRoads`):
  - Wet runs along any road (2–70 m) get a bridge with a hump that clears the water level by 0.9 m.
  - Road × mountain-stream crossings (segment intersection via a 16 m hash) get a short bridge (4.5–10 m, small hump).
  - Mesh (`R.buildBridges`, vmesh/vq, drawn in `drawVehicles` in both passes): cobble-coloured deck, underside, parapets 0.75 m high, and piers at the ends (plus mid-span for bridges longer than 14 m).
  - `Life.deckY` lifts walkers onto bridge decks.
- Tested headless (2 km): 5 links, 38 bridges, a winding road with trees cleared, and a humped stone bridge over a gorge river.
- Not checked: why only 5 of the expected 7+ links routed (likely >1900 m apart, or A* failing on the grid cap), bridges where roads meet tracks (no level-crossing visuals yet), and fps impact (minor).

## Done in 1.5.1
- **Churches**: in 1.5.0 the driveway code ended in a `//` comment that swallowed `if(vt===3)church=true;if(vt===4)inn=true;` on the same line, giving 12–17 churches per village. This is the third time this trap happened: never append a `//` comment to an inserted one-liner.
- **Village plan**:
  - Square (brink) of radius 10 + 5·√size at the centre (`v.plaza`, a disc in `vRoads`).
  - The church and inn are placed first on two opposite diagonal corners, facing the square, each with a path to it.
  - No houses within the square.
  - Zoned house types: townhouses near the square, cottages in the middle, farmhouses and tiny cottages at the edges.
  - 4 lamps at the square corners.
  - Street `stampLine` (sandy halo) removed.
- **Roads as a decal**: `R.buildRoads` now rasterises a 2048² RG16F signed distance-to-road-edge field (segments plus discs, min-union, water removed); uRoad is texture unit 25. `FS_TERRAIN` paints the setts (Voronoi with fuller jitter, mortar, kerb band, distance fade to an average colour, wet darkening) where the distance is below 0, with fwidth-antialiased edges. No more clipping, and joins merge cleanly. The ribbon mesh (`FS_ROAD` / `drawRoads`) is no longer drawn.
- **SSR banding** (visible on mirror ice from above): rays heading back toward the camera fade out (dot with view forward); thickness tightened to st·0.9 + 0.6.
- Tested headless: no errors; one church on the square with the inn opposite; roads lie flat in the ground.

## Done in 1.5.0
- **Defaults**: renderScale 0.54, vegBudget 40000 (the plant budget), villageSize 2.5, villages 8.
- **Smoke fix**: the noise used to be sampled at (centre + N·size)/size, so it swam through the puff as the puff moved and grew. It is now in puff-local coordinates (N·0.47 + seed) with a slow churn. Fade-in is over 18% of life and fade-out over the last 50%.
- **Objects**:
  - kind 15 = skaters: side-to-side roll with stride (`iB.w` = stride rate rad/s, `iB.y` = wobble amount) and a push-out of the outer foot.
  - kind 16 = sleds: pitch from `iB.y` (0.5 = level).
  - mat 18 = beanie/helmet colours.
  - New meshes: skater (beanie with pompom, boots, blades), hockeyP (helmet and stick), speedskater (crouched, arms on back, long blades), hgoal, puck, sled, sledder.
  - Cute lantern street light replaces the old lamp; its light sits at y + 3.3.
- **Skating** (`Life.sk`, `spawnGroup` / `nextSeg` / `updateSkaters`):
  - Group leaders follow chained cubic Béziers (`bzP` / `bzD`); each new segment is checked on ice via `iceOK` with a margin. Followers sample the leader's history (one point per 0.25 m).
  - Group types: loner, couple (side by side), family (adult(s) plus 1–2 wobbly kids at 0.62–0.72 scale), train (4–8 in a line), speed (3–6 Elfstedentocht-style pack, 7.5–10 m/s, long 60–150 m curves, at most 2 packs).
  - Target ~170·people·daylight skaters.
  - Hockey (`startHockey` / `updateHockey`): 34×17 m rink fully on ice, 2 teams of 5 (goalie plus 4); the nearest player chases the puck, others hold support spots, shots and passes, goals reset the puck. Two goals and a puck are drawn.
- **Sledding** (winter with snowCover > 0.25): `findHills` traces steepest descent from points 40–240 m around each village (≥ 30 m long, mean grade 12–75%, away from houses and water, open slopes only via a tree grid hash), up to 2 per village. Sledders ride down with gravity, friction and drag, wait at the bottom, walk back up 2.6 m to the side pulling the sled (walker plus `sleds` instance), wait at the top, then repeat.
- **Roads**:
  - Villages larger than R 60 get 2 extra side lanes.
  - `Life.vRoads` = streets (half-width 1.75 main/cross, 1.4 lanes) plus a garden path from every house front to its street (0.6).
  - Lamps every 18 m along streets.
  - `R.buildRoads` drapes ribbons on Hr +0.06 in 2 m steps and drops pieces over water. `FS_ROAD` = Voronoi setts (0.3 m) with mortar, kerb stones, fading to an average colour in the distance, darker when wet, partly snow-covered. Drawn opaque right after the terrain with polygon offset (−1, −3).
- **Station roads**: in `updateStations`, every station with a village gets `routeRoad` (A* on a 5 m grid, slope-weighted, max grade 0.4, around water and houses, 3× Chaikin) from 3 m outside the platform to the nearest street point. Cached per station position in `Life.stRoads`; removed stations drop their road. Lamps every 22 m. Walkers going to the station follow it (`w.wp`), and alighting passengers walk it to the village.
- `Life.roadsDirty` → `rebuildRoads()`, also set from `R.chunkBounds` (terrain edits, houses removed for track).
- Tested headless (2 km): no errors; 8 villages, 251 houses, 283 road pieces; hockey game plus groups on the ice; sledders on an open slope.
- Not tested: a station road being built live, skater groups at speed (the Bézier look), many churches per village at size 2.5 (existing house-variant logic), and phone fps with more villages and lamps.

## Done in 1.4.1
- **Track limits**: `maxGrade` up to 100% (= 45°), default 100. `buildGrade` up to 100%. `minRadius` min and default 20 m (code floors are already 20). `curveRadius` min 20.
- **Toy physics**: new `toyGrades` (default on) caps the grade force at ±5%, so trains climb any grade.
- **Smoke** (`FS_PART`, setting `smokeQuality`: Simple / Billowy):
  - Billowy puffs = sphere thickness eroded by the cloud noise volume (`uNoise3`), churning with age.
  - Lit using the noise gradient toward the sun plus self-shading; steam glows when backlit (HG); lightning flashes.
  - VS now passes the puff centre, size, seed and age.
- **Chase/cab smoke**: `uSmk.x` = `chaseSmoke` (default 0.2) when `Cam.mode` is not free or follow; near-lens fade starts at 6 m (2.5 m otherwise).
- **Ice**: cracks and snow patches removed. Light-blue body; 3-octave bump map rippling the reflections; Fresnel raised (0.25 base) so the ice reads as a mirror; sharp glint.
- **Ice skaters** (`Life.updateSkaters`): when `Weather.ice` > 0.5, up to 170·people·daylight skaters on up to 14 "rinks" (10–30 m circles fully on lake, within 800 m of the focus). They mostly circle anticlockwise, drift in and out, and wobble. They are drawn with the person mesh, appended to the `people` instance list. Rinks beyond 1300 m are dropped; the lake cell list is cached in `Life.lakeIdx`.
- Tested headless: no errors; skaters gather on mirror ice with the mountain reflected; billowy smoke column.
- Not tested: a train on a 45° grade (vehicle pitch, bridges/tunnels), chase-view smoke while driving, skater animation (they use the walk cycle).

## Done in 1.4.0 (lake water model from ocean-tank-5, reflections, ice, river foam fix)
- **`Waves` module** (GPU Tessendorf FFT, ported from the ocean tank): fetch-limited JONSWAP wind sea plus Hasselmann spreading.
  - U = 1 + 11·E.wind; fetch = `lakeFetch` km (default 15, so storms look sea-like).
  - Peak wavelength is capped at L0/2.
  - The spectrum is rebuilt when U changes by more than 3% or the settings change.
  - Cascades L = 96/24/6 m (64²) or 96/17/3 m (128²).
  - Passes per frame: time, then 2·log2N Stockham passes (MRT), then per-cascade assemble into RGBA16F 2D arrays with mips (disp: Dx, h, Dz, foam with persistence; deriv: hx, hz, Dxx, Dzz).
  - Texture units: uWDisp 19, uWDeriv 21, FFT temporaries 22–24 (20 is SCRATCH_TU). Uniform `uDepth` clashed with TU, hence `uWDep`.
- **Render copy A**: lakes = 1. `R.hasLake` is set in `waterRender`.
- **Coarse water VS**: lake vertices displaced by `waveD` low-passed to the mesh spacing (`uSpc`); river sine waves are switched off on lakes.
- **Near-camera lake patch** (`VS_LAKE` + same `FS_WATER`, `R.lakePatch`): Medium 140 m square, 112² grid; High 220 m, 192². It sits in front of the camera, snapped to 2× spacing, and only draws when the camera is less than 2.2·R above the focus. Its LOD blends to the coarse LOD over the outer 30% so the seam matches. FS discard via `uLakeP` (w = 1 for the patch pass): the patch draws only lake inside the square, the coarse mesh skips lake inside it.
- **`FS_WATER`**:
  - Lake slopes come from the FFT derivatives, sampled at the undisplaced position.
  - Whitecaps from Jacobian foam; light through wave crests.
  - Beckmann sun glint widened by the normal variation within each pixel; it applies to all water.
  - **SSR**: marches the reflected ray against the depth copy and takes colour from `R.sceneTex` (full-res copy blitted right after the depth copy). Steps 12/20/32 with growth 1.6/1.3/1.2.
- **Ice**: `iceF` = ice, but fast water stays partly open (look replaced in 1.4.1). Lake waves are zeroed under ice.
- **River foam fix**: the flow map now uses a per-cycle random offset, cycles staggered by low-frequency noise, sin² cross-fade, a slower ~5.9 s cycle, and contrast-preserving noise blending. Previously the same pattern restarted every 4 s.
- New settings (Water tab): `waterModel` (Simple / Low / Medium / High, default Medium), `reflQuality` (Sky only / Mirror low / medium / high, default medium), `lakeWaves`, `lakeFetch`, `lakeChop`, `lakeFoam`.
- Tested headless (2 km): no GL errors; wavy lake with mountain reflections; storm makes it rough and dark; winter gives frozen ice with snow patches.
- Not verified: the 3D waves on the near patch up close, the patch seam, phone fps (FFT plus SSR plus patch), and whether SSR is strong enough on calm days.
- Headless note: frames don't advance between `evaluate` calls; set `Cam.setMode('free')` and the weather state directly (`Weather.cur={...WX.storm}`, `Weather.ice`).

## Done in 1.3.1 (round 1 step 4b: streams + run-off)
- **Generation** (end of `genWater`): D8 paths for cells with catchment ≥ thr·0.035 that are not river or lake. Cells ≥ thr·0.14/`streams` are streams; the rest are run-off rills. `T.streams` = Float32Array per path of (x, z, area km²), with area > 0 for stream and < 0 for run-off. Paths end where they join water or another path. Capped at 60k points. 2 km test: 205 paths, about 4.3k points.
- **Mesh** `R.buildStreams` (called from `R.chunkBounds`, so it rebuilds on world upload and terrain edits): one Chaikin pass, ribbons draped on `Hr` +0.07 m and built 1.8× (stream) or 1.4× (run-off) wider so the shader can widen them. Vertex = pos3 + (u, s metres, half-width, kind + slope·0.99). Sources taper over 15 m.
- **`FS_STREAM`**: streams always flow; they widen 70% and turn brown with `Weather.flood`. Run-off shows only when wet (max(rain·1.2, flood)) × `runoff`. Flow streaks scroll faster on steep parts, with whitewater there; sky reflection, glint, ice in winter.
- Drawn right after water with polygon offset (−1, −4), no depth write.
- New settings (Water tab): `streams` (density, needs a water regen) and `runoff` (live).
- Tested headless (2 km): no errors; a thin blue stream winds through a village to the lake; with flood=1 it widens and browns, and extra rills appear.
- Watch: streams cross villages and roads (round 2 roads may need culverts or bridges); cost of about 50k indices; dry streams may look too faint from far away.

## Done in 1.3.0 (round 1 step 4a: waterfalls + swelling rivers)
- **Render-copy A channel re-encoded** in `R.waterRender`: dry 0 | bank 0.1+0.3·w | lake 1 | river 2 | fall 3. w = flood weight (rivers 1, lakes 0, banks inherit from neighbours). Lakes are told apart by `T.shore`≥0.99. Terrain shader still uses step(.5,a) and VS waves min(pr,1), so both still work.
- **Flood state** `Weather.flood` (`updateFlood`): target = rain·0.8·floodAmt; rises over ~2 min, falls over ~7 min.
- **VS_WATER**: surface rises by w·flood·`floodRise` (bank cells rise too, so rivers widen onto low banks); passes `vFall`.
- **FS_WATER**: faster flow and more rapids foam with flood; brown water (`rm` = river mask from flow slope); churned streaks; plunge-pool foam rings from the 8 nearest `T.emitters` (`uFallP[8]`, strength 0.6+str·1.2); white streaky curtain on fall cells (`vFall` × steepness).
- **Spray**: `Weather.updateSpray` spawns particle type 3 (soft white, rises slowly, alpha .32) at emitters within 700 m, more in flood, max 14 per frame.
- New settings (Water tab): `floodAmt` (Rain swells rivers), `floodRise` (0.9 m), `fallSpray`.
- Tested headless (2 km world): no errors; flood=1 makes the river wider, brown and churned; cascade shows white streaks.
- Notes: the 1 km default seed has only 2 emitters (both at the board edge), and gen's emitter strength is small (0.2–0.5), hence the 0.6 floor. Spray is barely visible headless; tune on the phone.

## Done in 1.2.2 (round 1 step 3, mist banks)
- **Mist map** (`Weather.initMistMap` / `updateMistMap`): 128² RGBA16F over the board, unit 17 (`uMistMap`).
  - R = bank density, G = floor (ground or water surface, 4× blurred), B = thickness.
  - The 90 mist spots splat drifting gaussian blobs into it every 0.2 s; bank strength = E.mist·1.5·(0.45..1).
  - `mm.lo`/`mm.hi` bound the march slab; `mm.on` is false when there is no mist.
- **`FS_VMIST`**: raymarch at 1/3 or 1/2 res into `R.mTex`.
  - Density = exp(−height above floor / thickness), capped at 3 thicknesses, eroded by `uNoise3` and drifting with `uWind`.
  - Rays that hit the ground march only from the local mist top down to the hit (keeps thin layers sharp from high views); other rays march uniformly, capped at 3 km.
  - Lit once per pixel at the density-weighted point: sun with HG phase, `shadowAt`, `cloudSh`, ambient, lamp `pools`, flash; distance haze.
- **`FS_MCOMP`**: depth-aware (bilateral) 4-tap upsample, so objects in front of mist get no halo.
- New setting `mistQuality` (Sky): Old cards / Low (1/3, 10 steps) / Medium (1/2, 16, default) / High (1/2, 24). Cards are only drawn on Old cards.
- `fogc` ground-mist layer from 1.2.1 is kept underneath.
- Tested headless at 1 km: no errors; banks over lakes and valley floors from above, soft wisps hugging slopes from low down.
- Not tested on the phone: cost, and whether mist climbs slopes too far at bank edges (could flatten the top toward an inversion level).

## Done in 1.2.1 (round 1 step 3, partly)
- `R.waterRender` now also stores a flow field (downhill slope of the water surface, m/m) in the G and B channels of the render copy only.
- `FS_WATER` rewritten:
  - Smooth analytic ripple normals (5 wave trains) instead of facets.
  - Flow-map advection along rivers (two cross-faded phases).
  - Rain speckle.
  - Beer-law depth colour.
  - Muddy run-off in rivers during rain.
  - Fresnel sky reflection that includes the cloud deck from the cloud map.
  - Sharp sun glint.
  - Foam at the shoreline and in rapids; rivers run faster and foam more in rain.
- Ground mist in `fogc`: an exponential layer below `mistTop`, integrated along the view ray and broken into drifting banks by noise. It works from any camera angle.
- Tested headless: rapids looked over-foamed, so foam was toned down afterwards (untested after the tweak).
- Mist banks: done in 1.2.2. Still to do: tuning on the phone.

## Done in 1.2.0
- **Defaults** taken from the user's state: seed 39536, world 4096, saturation 1, grade golden.
- **Viaduct piers:** `trackUnder()` skips a pier when another track (committed or preview) passes within reach of it and below its top. This is checked on every mesh rebuild, so it works whichever track was built first.
- **Volumetric clouds**
  - The low-poly clouds are no longer drawn (old code is still in Weather but unused).
  - `Clouds` module: a 96² cloud map over the board plus a 30% margin. It is advected by a wind field that slides around terrain above the cloud layer (`flow()`, obstacle deflection plus smoothing).
  - Clouds grow on windward slopes (`up` > 0) and dissolve in the lee. New weather blows in from the upwind edge, with a slow pull toward the coverage target.
  - Map channels: R = density, G = towering, B = terrain height. Clouds lift partly over high ground.
  - 64³ Perlin-Worley 3D noise (RG8, unit 15) in `Clouds.initGL`.
  - `FS_VCLOUD` raymarches at 1/3 or 1/2 resolution. It uses 14, 24 or 40 steps plus 3 light samples, two-lobe HG phase, scene-depth clipping (mountains cut through clouds), haze and lightning glow. `FS_CCOMP` composites the result.
  - Clouds cast shadows on the ground via `cloudSh()` in `lightS`.
  - UBO gained `uBolt`, `uCld`, `uCld2` (U length 336).
  - New settings `cloudQuality` (Off/Low/Medium/High) and `cloudSpeed`.
- **Lightning**
  - A fractal main channel (7 subdivisions) with 3–7 branches, starting at the cloud base.
  - 1–5 return strokes (`boltI`).
  - In-cloud sheet flashes (`sheet()`).
  - Drawn as camera-facing ribbons: a violet glow plus a white core, additive.
  - Clouds light up around the strike; thunder is delayed by distance.
- **Two-finger gestures**
  - Applied once per frame in `Input.tick` from both fingers' latest positions. Before, each finger's event was applied separately, which made the angle and centre zigzag.
  - The gesture locks to *tilt* (both fingers moving vertically) or *twist* (rotate plus pinch) after 14 px. Tilting no longer yaws.
  - In Build mode the two-finger pan is kept.
- **Touch log:** Settings > Export touch log. It records raw pointer events, per-frame G2 gesture deltas with the mode, and per-frame camera state while touching (`TouchLog`).

## Not verified
- The synthetic two-finger test in headless Chrome timed out (4 km generation in SwiftShader is slow), so the gesture fix is untested. Test it on the phone and send a touch log.
- The clouds render headless (screenshot OK) but their cost on the phone is unknown. If the frame rate drops, use Cloud quality Low.
- The bolt is not yet seen headless.

## Done in 1.1.0-c
- **4 km crash.** The 4096 m world has about 163k plants, all sent to the GPU in both the main pass and the shadow pass. This caused GPU resets on the Mali (log 1228: context lost 0.7 s after generating 4096 m, at 2.2M tris).
  - New setting `vegBudget` (Quality tab, default 70k).
  - Far-ring plants are thinned per chunk with distance (`fr`), and survivors are scaled up slightly to keep coverage.
  - One global factor `g` keeps the total inside the budget.
  - Plants are shuffled per chunk in `uploadVeg` so a thinned prefix is an even sample.
  - List buffers are reused (`R.vegScr`) to avoid GC hitches.
  - Headless 4 km overview: 0.8M tris, about 13k plants.
- **Sluggish camera.**
  - Ground-follow lag went from dt·2.5 to dt·14, using a wider 9-point average. The camera used to keep drifting for about 0.5 s after you let go.
  - The canvas backing store is now rendered at `renderScale` and the browser upscales it. Before, the final pass and compositing ran at the full 1079×1935, which queued more GPU work and added input lag.
- **Light finished.**
  - Sky shader: the horizon haze band equals the land haze, and the Mie sun glow fades under overcast.
  - New setting `nightBright` (Look tab) caps auto-exposure at night.
  - Shadow cascades were not built on purpose. The focus-centred map already gives 0.14 to 0.6 m texels where you look, and a second shadow pass would cost about 30% GPU on a phone that was already resetting. It can become an optional setting later.

## Log 20261030-1203 analysis
The boot failed after 35 ms: `getContext('webgl2')` returned null.
- Most likely cause: after a GPU reset, Chrome blocks WebGL for the page. The 1.1.0-a auto-reload after 1.8 s walked straight into that block.
- The trigger of the reset is unknown, because the log starts at the failed boot.
- Fixed in 1.1.0-b as described above.
- If it happens again, ask for the log from the session *before* the reset; `trein.recover` holds its last 60 lines and replays them on the next good boot.

## Watch for
- Headless only: one frame showed a dark box (possibly a NaN through bloom); not reproducible. If it shows on the phone, look for NaN in `lightS` / `shadowAt`.
- Performance of PCSS on the phone. It costs 6 taps on lit pixels and 14 in shadow (was 8).
- 32F depth with MSAA 4×: check whether it relates to the GPU resets.

## Still to do
**Round 1**
- Step 3 (water, clouds and mist):
  - Water: reflections, normal-mapped ripples, flow along rivers, refraction and foam.
  - Ground fog and mist banks: done (1.2.2). Soft smoke still to do.
- Step 4 (hydrology):
  - 4a waterfalls + swelling rivers: done (1.3.0).
  - 4b streams + run-off: done (1.3.1). Round 1 is complete apart from phone tuning.

**Round 2: land and life**
- Continuous village roads.
- No houses on main roads.
- Winding scenic roads between nearby villages: done (1.6.0).
- Pastures with cows and horses that walk and graze: done (1.6.1).
- Fields with tractors through the seasons: done (1.6.2).
- Spawn settings for fields and pastures.

**Round 3: winter and finishing**
- Snow that builds up slowly, trains that push it aside, and villagers who clear the roads.
- Open items from handoff 1:
  - schedules
  - auto resolution / heat check
  - falling leaves
  - people in coach windows
  - an end-to-end passenger check
  - steep pieces in Pieces mode
  - bridge visuals
  - music balance
  - look and weather tuning
- A full audit and a final quality pass.
