# Trein in Godot — log and history (moved out of trein-godot-plan.md on 19 Dec 2026)
Append one line per commit under Log. Grep for a topic; never read the whole file.

## Checklist detail (as of 19 Dec 2026; the short open list is in the plan)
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
- ✔ Settings: lighting Low–Ultra with its parts (shadow quality, AO, SSIL, SDFGI, sun rays, reflections, FSR 2), town badges (size, range, level/houses/growth/riders), free building (money sheet)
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


## Loop runs 1 and 2 (finished 22 Dec 2026; moved out of the plan, word for word)
0. **Loop run** (user, 22 Dec: 8 steps without input; one commit per step, details in the sections below; mark ✔ + date, or ✖ + why):
   1 ✔ 22 Dec S1 real waves · 2 ✔ 22 Dec S2 foam, surf and colour · 3 ✔ 22 Dec B1 the boat sits in the water · 4 ✔ 22 Dec B2 compass (boat + aircraft) ·
   5 ✔ 22 Dec B3 boat interface · 6 ✔ 22 Dec B4 fishing gameplay · 7 ✔ 22 Dec T1 route to the cursor · 8 ✔ 22 Dec T2 remove the last piece
0b. **Loop run 2** (user, 22 Dec: track and trains, then tides; one step per iteration, one commit or more per step; mark ✔ + date, or ✖ + why).
   Done means: every "Accept" line is a self-test check or was seen in a picture.
   1 ✔ 22 Dec Reliable base (`checks/port-dear-route.png`, `--build=dearroute`; `rail/Profile.cs`, `ui/BuildTool.Dear.cs`, `tools/check.sh|shot.sh|look.sh`). (a) The take-off self-test fails at random: `Plane.Spawn` picks its field with an unseeded `new Random()` (Plane.cs, two places);
     seed it from the world and place, and make sure the field found has room to lift off. (b) Item 3's `tools/check.sh`, `tools/look.sh` and a picture script
     that deletes the old file first and stops with the error when the scene throws (it now waits until the time limit). (c) F2 rest: tunnel warning, `FitPlatform`.
     Accept: 5 full self-tests in a row green; a route over € 1 M or with > 1 km of tunnel warns in amber and names what a cheaper choice costs.
   2 ✔ 22 Dec T3 siding (`ui/BuildTool.Siding.cs`, `Net.Siding`, `--build=siding [--built]`, self-test `siding`, `checks/port-siding.png`). Accept: placed on open ground it makes 70 m of level track with the station and two gold rings; turn it before building (keys, pad); too steep or
     wet says why; one Undo removes both; the price label shows both.
   3 ✔ 22 Dec T4 raise/lower (`ui/BuildTool.Lift.cs`, `Net.PlanLift`, `--build=lift [--lower] [--built]`, self-test `lift`, `checks/port-lift.png`; seen: a line lowered under a village square leaves the paving over it ☐). Accept: PgUp/PgDn (Shift: bigger steps), pad D-pad ▲▼ while a ring or junction is chosen; the ghost shows the new line and its grades first; within the
     game's grade limit; a station or train on the changed stretch is refused with the reason; one Undo.
   4 ✔ 22 Dec T5 parallel track (`rail/Parallel.cs`, `ui/BuildTool.Parallel.cs`, tool key 6, `--build=parallel [--built]`, self-test `parallel`, `checks/port-parallel.png`). Accept: click an existing line, choose side (O) and spacing (at least the twin's 7.2 m beside a platform, 4.5 m elsewhere), follow it to a second click; clears bridges,
     tunnels, stations and other track or says why; optional joins at both ends that respect the curve limit; trains and signals use it.
   5 ✔ 22 Dec (`ui/BuildTool.Aim.cs`, `Net.CheckEven`, `--build=aim [--tool=…] [--ground|--even]`, self-test `aim`, `checks/port-aim.png`) T6 + F1 rest: profile setting in the build bar, station ghost label, highlight under the Deck crosshair in every tool.
   6 ✔ 22 Dec (`render/TrainView.Steam.cs`, `rail/Derail.cs`, `--build=steam|derail`, self-tests `steam`, `derail`, `checks/port-steam.png`, `port-derail.png`) R5 + R2: drain-cock steam and whistle puff; then derailment (setting, off by default). Accept: off = trains run exactly as now; the autopilot never derails;
     a derailed train blocks its track, survives saving, and Rerail works by mouse, key and pad.
   7 ✔ U1 + U2: help screen and first-steps guide (see "Player help" below).
   8 ✔ 22 Dec S4 tides, as a setting, off by default (see S4; `Coast.Level`, `--build=tide --tide=-1|0|1 --view=harbour|beach|mouth`, self-test `tides`, `checks/port-tides.png`).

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
- 19 Dec 2026 (late, NOT COMMITTED — next session: finish, run `--selftest`, commit): (1) user's list: free building (money sheet, Money.Free, saved), town badges (size/range/level/houses/growth/riders settings, VillageView.Badge), F2 report typing (Pad released focus on mouse-up), menu scroll no longer pans (CameraRig.OverUi), the 20090610 ambience removed (candidates, choices.json; birds_day.ogg restored; REJECTED in candidates.py), buried track: coarse terrain nodes missed 5 m cuttings (TerrainView.BedLow), track cuts only one 4 m cell past the bed (Network.Carve, TrackCutSlope), shadow stripes: terrain vertex NORMAL was always up (terrain.gdshader), lighting Low–Ultra + parts (Settings.LightPreset, Sky3D.SetLighting). (2) tooling: Main.Test.cs / Main.Scenes.cs split, `--selftest=sections` with `needs`, fixed seed 39536, bench.sh harness, report shot ≤ 1280 px. OPEN: (a) self-test `cuttings` fails: ground cells > 11.5 m from any track are lowered up to 4.5 m in `--selftest=building` — find the source (log the worst cell: nearest track distance, H0, H, mask; suspects: another carve path, NearestOnTrack missing pieces); (b) `farms` alone fails (sawmill needs one of fire/heli/airstrip first: add to `needs` after finding which); (c) lighting tuning not done: old Ultra 3–5 fps, Forward+ base 85, new High (first guess) 26–34, new Ultra 15–18 on the 8 km world (M1) — measure each part with bench.sh --opt, then set LightPreset; remove the `lighting:` Log.Info in Sky3D.SetLighting if noisy; (d) Forward+ runs hang on exit (bench.sh works round it); (e) check the two reports (20261219-003926 stripes, 20261219-004148 buried track) with --report=… --shot.
- 19 Dec 2026 handover, FIRST ITEM next session (the user agreed; before the OPEN list above): structural token savings —
  (1) slim CLAUDE.md to rules + code map (~3 KB; it is sent with every message): Mac setup, full commands, scenario list, older lessons
  → `docs/dev.md`, read only when needed; (2) images: `--shot` default ~960 px wide; `tools/look.sh <png> [x,y,r]` crops round the
  report ring and shrinks (600 px); before/after as one side-by-side image; (4) `tools/check.sh <sections>`: build + `--selftest=…` +
  only FAIL/summary in one call; `tools/bench.sh --short` (8 km, ~60 s) for quick comparisons; (5) `tools/index.sh` → `docs/index.txt`
  (file, class, method, line, one-line comment) to grep before reading code, refreshed on commit. Later: (3) F2 reports record numbers
  for what is near the click (track vs ground height and the terrain level drawn there; shadow settings); pictures only to confirm a fix;
  (6) background helpers for noisy jobs (benchmark babysitting, finding test dependencies), summary only; (7) CI runs the full self-test,
  locally only the touched sections; (8) end each session with a 5-line handover (done / open / next), move old log entries to an archive.

- 19 Dec 2026: token savings (1): CLAUDE.md 12.7 → 5 KB (commands/setup/lessons → docs/dev.md); plan 67 → 13 KB with a "Next up" list (log, checklist detail, phone UI check, old port order → trein-godot-log.md); .DS_Store ignored. Game changes of 19 Dec still uncommitted (self-test cuttings fails).
- 19 Dec 2026: fishing boat upgrades at a harbour quay (Fishing.Upgrades: nets ×1.5/×2.2 + hold 900/1200 kg, engine 12/15 m/s, sonar; kept as Store ids, so saved) and the sonar (render/SonarView.cs: 96² grid at 3 m round the boat, point cloud on the seabed drawn after the water and tested against opaque depth, ring pulsing outward; round heading-up screen above the boat card). Self-test `fishing` 5/5; `--build=sonar`; checks/port-sonar.png. NOT committed (rides on the 19 Dec test split).
- 21 Dec 2026: click a fishing boat (moored, or at sea: taken over where it is; sent home when left) or a harbour quay to take the helm (Ui.PickBoat, Fishing.Take(h, boat)); before, only the village sheet's button did it. Self-test fishing 6/6. NOT committed (same reason as above).
- 21 Dec 2026: committed the 19–21 Dec work. `cuttings` was a test bug: the 4 km test world has 8 m cells and the check hard-coded 11.5 m (4 m cells); the limit now follows the cell size (bed + one cell: 19.7 m on 8 m), nothing beyond is lowered. `farms` needs `airstrip` (its plots are found on ground the airstrips levelled; the full run's order). Reports 20261219-003926 (stripes) and -004148 (buried track) re-shot: both fixed. Buses and lorries dropped from the plan (user). Full self-test OK.
- 21 Dec 2026: compared the web game with the port; the missing features (T1–T6 track building, R1–R8 trains, rest) are a new plan section; Next up item 2 = track & trains polish.
- 22 Dec 2026: the user wants every T/R item in the plan, made for Mac and Deck (keys, pad, hover, rumble; no phone long-press), plus a feel pass F1 (ghost label, warnings, sounds).
- 22 Dec 2026: F1 build feedback: a label over the ghost's end (price € from Money.PlanCost = what building costs, length, tightest curve, steepest grade, bridge/tunnel; red 'Cannot build' + why), UI sounds made in code (place tock, reject double buzz, undo blip; Sfx.PlayUi), Deck rumble on a refusal (BuildTool.Nope), the gold ring under the mouse white and bigger. Self-test building +4 checks; full run OK. Bench not run (its paths never open the build tool). Seen: web defaults allow 100 % grades / 20 m curves (F2), the build bar is phone-sized (F3).
- 22 Dec 2026: self-test building OK again; handover in Next up rewritten as done / open / next.
- 22 Dec 2026: cloud sessions set themselves up: tools/cloud-setup.sh (apt, .NET 9, Godot 4.7.2 .NET in ~/trein-tc, models from the game-latest release pack, C# build, import) started by a SessionStart hook in .claude/settings.json; CI now uploads game-assets.tar.gz (models + webmodels) with every build; first pack uploaded from the Mac. Not tested on Linux yet (no container here). F2 limits agreed (4 % / 150 m).
- 22 Dec 2026: F2 realistic limits: new games 4 % / 150 m, stored per game (old saves 100 % / 20 m), choices in Settings; TrackGeo.LimitGrade stops the overshoot when easing from down to up (was up to 1.5× the limit); the route search joins the target from further off (0.6 × radius) and has a last try with tunnel weights and a 4× longer search (24 random pairs on the 8 km default world: 10 → 23 found by Scenic, ~1.1 s each, none over 4.0 %; steep 4 km test world 15 of 24); a refusal says how much track the height needs; invariant number format. Self-test +9 checks, the test's second line and route target now within reach at 4 %. First cloud run of tools/cloud-setup.sh OK (1 min). Bench not run (no GPU in the cloud).
- 22 Dec 2026: F3 slim build bar (Ui.Build SlimButton, Ui.Keys BuildKey, Pad D-pad left/right): 32 px buttons with their key, at 1100×700 the Pieces bar 30 % → 19 % of the height, Route one row on 1280×800; bar rebuilt when the pad/keyboard changes; pad B now cancels the unfinished step before leaving building (as Esc). Self-test pad +5 checks, full run OK. Bench not run (UI only, cloud).
- 22 Dec 2026: plan updated: Mac checks for F1–F3, what F2 left open (platform levelling vs the grade limit, very expensive mountain routes), Backspace in T2; CI green for F2 and F3.
- 22 Dec 2026: plan: sea, boat and fishing (S1–S2, B1–B4) from a code comparison (port runs the web's FFT waves at lake values, swell at ¼ and 3 sines instead of 5 Gerstner waves, no hull cut-out, boats ignore the FFT waves); automatic country roads dropped with the reasons; loop run of 8 steps.
- 22 Dec 2026: S1 real waves: the web's sea values (size 1.7, fetch 40 km, chop 1.1, foam 1.4; lakes of a sea map 0.3), five Gerstner swells shared by shader and `Coast.Height` (phases sent from C#), 3.5 m in fair weather to 8 m in a storm at the default setting; `Height` also adds the FFT waves (read on the CPU), taken from B1 because boats sank into the bigger waves; sea mesh 1.25 m quads to 80 m, 86k triangles (was ~15k): measure on the Deck. `--frames` only starts together with `--shot=x`.
- 22 Dec 2026: fix after S1: aircraft crashed on the flat sea level when they sat in a wave trough; their floor is now the wave surface (S1 itself was pushed with that one check red).
- 22 Dec 2026: S2 foam, surf and colour: surf lines that roll in over the last 28 m (9 m apart, 7 s) and wash up the sand, foam where something stands in the water (depth buffer), wind streaks from 8 m/s (`gale`), light through the crests from the wind waves (whole swells turned cyan), darker slate deep water, the body lit a little by the waves' slopes. No extra passes; 4 more height lookups, only in water under 4.5 m.
- 22 Dec 2026: B1 the boat sits in the water: the 4 nearest hulls cut out of the sea by the model's own lines (fishboat.js `hb`) in the boat's tilted frame, wakes in a 192 m foam map (churned water on the real path + bow wave arms, one lookup), foam along the hull, spray when the bow digs in, bridge view leans with the boat (setting). Cloud lesson: `timeout xvfb-run godot` leaves Godot running after a timeout (it ignores TERM): use `xvfb-run timeout -k 5 <s> godot`.
- 22 Dec 2026: B2 compass: the web's tape for boat, planes and helicopter with drawn icons; one objective, larger and named under the tape with distance and turn (boat: nearest ground with fish, at 75 % full the nearest harbour; cargo: the nearest other strip; helicopter: the rescue, then the helipad; CL-415: the fire, with empty tanks the nearest water it can skim 600 m). Choice: airstrips show for every aircraft, also without cargo. Messages move below it.
- 22 Dec 2026: B3 boat interface: sliders and card gone; engine telegraph (astern/stop/slow/half/full), speed, rudder that springs back, hold bar, net state, and only the buttons that make sense (Space / A: set or haul the net, at a quay sell). Pad: stick steers, D-pad ▲▼ or triggers engine, B stop, X lights, Y view, LB sonar, RB upgrades, View twice leaves. Choices: setting the net or selling at speed slows the boat first instead of refusing; slow = the towing speed.
- 22 Dec 2026: S3 flat shores (user report, done before B4): ground within centimetres of the sea's level showed the land grid as the waterline, and a small wave wet or dried all of it, foam over the whole patch. New games: beaches with a slope through the waterline, shaped after the erosion and before the rivers; waves and shore foam die out in the last centimetres (all worlds). A ±0.6 m tide reaches over 26 m of a flat test plain instead of 400 m. Old saves keep their land. New flag --preset=<name>. The fishing check now takes a harbour with two boats, docked first.
- 22 Dec 2026: B4 fishing gameplay: shoals swim round their ground (gulls, dark water, leaping fish, orange on the sonar) at a depth by species, higher at night; net depth shallow/middle/deep (F, R3, click), tow at 2-4 knots; strain tears a full or fast net (45 s mending), a deep net snags on a wreck (stop to free it), where 40 % more fish are; floats astern, the catch on deck; freshness (3 minutes full, then 1 % per 12 s); demand per harbour, kind and day, orders +40 %; prices sheet (M, L3), catch log in Statistics, three first-trip hints; all saved, older saves start fresh. Choices: a basic net strains from ~100 kg; a torn net costs time, not money; without a sonar the gauge shows the fish only once the net is among them. A scripted first trip: 3 hauls, 320 kg, EUR 9k in 10 minutes. The boat's catch now sells for less than before per trip (it was up to EUR 18k a hold).
- 22 Dec 2026: T1 route to the cursor: after the start, the route follows the mouse once it rests 0.35 s (ordinary search on a worker, a newer place cancels the older); click keeps it, Enter builds it at once, X/✕ keeps the start for another try; pad: hold A 0.55 s (filling ring) and the route follows the crosshair until A is let go; touch: hold. The camera stays put for a preview. Choices: the last preview stays while the next is searched; over the build bar nothing new is searched; a place with no route says why in the bar, without buzz or toast. Seen once in four full runs: the plane check's take-off fails at random (before this step's section, not touched).
- 22 Dec 2026: B5 (user's request between T1 and T2) the little sonar screen: a tilted (33°) point cloud instead of the flat round map; height and colour show depth (green, cyan, blue, violet, pink; land sand), the scale follows the deepest water in reach; it slides with the boat, sways slowly, pulses outward; shoal as an orange swarm at its depth, the net and its cable, a plumb line with the depth below, N, a colour scale. One canvas mesh of 9.4k points in a vertex shader, no second viewport. The points in the sea itself are unchanged. `--frames` keeps the interface with `--ui`.
- 22 Dec 2026: T2 remove the last piece: pointing at a gold ring turns its last piece red and the bar says so; Backspace (pad: B with the crosshair on the ring) takes it up, again for the next one; elsewhere Backspace stays Undo and B back. A pending step is cancelled first; not while choosing a route's destination. Choices: a piece with a train on it is refused, a station on it goes along with a message (Undo brings it back); half the price back as with Remove. Fixed on the way: after taking up a piece at a line's start the new end looked into the track, so the next piece ran back over the line (Remove too). Finding the free ends no longer costs nodes x pieces each frame. Loop run finished: 8 of 8.
- 22 Dec 2026: plan: loop run 2 (reliable base, T3, T4, T5, T6 + F1 rest, R5 + R2, help + first steps, tides) with an Accept line per step; tides became a setting, off by default (user); added what was missing: help screen, first-steps guide, running costs, own names, goals and photo mode as ideas, Steam release.
- 22 Dec 2026: loop run 2, step 1 (reliable base): planes start on a field with room to climb out, the same one every time (the check now lays its own meadow: the test world has no field); a platform on a climb keeps the line beside it within the limit (was up to 7.7 % at 4 %), or says why not; routes over € 1 M or 1 km of tunnel warn in amber and name the cheaper way (Scenic/Direct/Tunnels/Surface tried on a worker); second random failure found: the route search missed about 1 in 100 marginal places by the way its cells fall → a last try with shifted cells. tools/check.sh, shot.sh, look.sh.
- 22 Dec 2026: loop run 2, step 2 (T3): a station on open ground brings its own level 70 m of track with two gold ends (longer for a longer platform). Choices: it lies along the nearest line within 250 m, else across the view; height halfway between the highest and lowest ground (the web: the ground at its centre), so as much dug as filled; turned in 7.5° steps ([ ], D-pad ◀▶); refused where the siding would need a bridge or tunnel, on water, over other track. The station ghost now has a price label, on a line too. tools/shot.sh: one picture at a time here (~70 s each).
- 22 Dec 2026: loop run 2, step 3 (T4): raise or lower a gold ring or a junction: PgUp/PgDn 0.5 m (Shift 2.5), D-pad ▲▼ on what is under the crosshair (else they keep opening the trains / pausing), ↕ in the bar, or click a junction in Pieces. All lines from the node follow: the web's ramp as a smooth S, else straight at the limit, else a loose far end moves along (said in the label). Refused: a platform or junction too close, a train on the stretch, < 5.5 m over or under another line, into water. Only extra bridge/tunnel costs money. The siding check depended on the camera's direction: now turned straight up the slope.
- 22 Dec 2026: loop run 2, step 4 (T5): the Parallel tool (key 6): click a line, the plan follows the mouse or crosshair along it, click the end; O other side, [ ] 4.5–15 m apart, G which ends join. Exact offset of every piece at the height of the line beside it; crossovers are the shortest S-curve within the curve limit. Chosen: at least 7.2 m beside a platform (as the twin), 6 m beside bridges (two decks), 8.5 m beside tunnels (two bores); no crossovers on bridges, in tunnels or beside platforms; refused on the building's side of a station. Not on a map: a line that branches is followed straight on. Houses in the new track's width go, as with all track. tools/shot.sh now builds first (it showed old code twice).
- 22 Dec 2026: loop run 2, step 5 (T6, F1): Draw and Route have "Heights: ground / even" (G, D-pad ◀▶; kept in the settings, off by default); as in the web game only for these two, Pieces keep their own slope button; a shown plan changes at once without a new search; an even line through other track or water is refused. In every tool what a click or A would take is lit, for the mouse too: white ring (line, junction, ground), red ring (signal, station that goes; too near an end), red piece (Remove). 0.08 ms a look in the small test network, only when the camera or mouse moves.
- 22 Dec 2026: loop run 2, step 6a (R5): steam from the drain cocks under both cylinders while starting (throttle open, under 4 m/s) and a jet with every whistle (1.3 s), places and sizes from the web's 01; three small particle emitters per train that only run then. The card's Whistle button now blows the same recorded whistle as a departure.
- 22 Dec 2026: loop run 2, step 6b (R2): derailment, off by default (Settings, Trains; tolerance 1-8 m/s2, 3 as in the web): driven by hand faster than sqrt(a R) the train falls to the outside of the curve, slides ~70 m (real gravity; the web's formula gave 150 m), lies in its block and in the save until Rerail (free, as in the web): card, train list, Enter, pad X. The driver slows to 88 % of the curve's limit in time, only with the setting on; off: the `trains` checks give the same numbers as before. The card warns of the curve ahead when driving. A bang also at the buffers and in a collision (web).
- 22 Dec 2026: loop run 2, step 7 (U1, U2): Help (F1, ?, both menus; Start on the Deck): a page per situation, keys or pad buttons, all from one table (`Keymap`) that the build bar, boat buttons, plane card and hints use too; the self-test presses 60 keys and 14 buttons in 6 situations and compares both ways. First steps: a card in a new game (join two named villages, stations, train, first passengers), sees by itself what is done, Show me (H, L3), Skip; off for good after that, back from the help's Map page. One hint at the first boat and aircraft. Chosen: L3/R3 change the build tool (a pad could not reach them), R3 the aircraft's view, View or Backspace twice leaves it; aircraft keys rest while a sheet is open; the developer bar moved from F1 to F4.
- 22 Dec 2026: loop run 2, step 8 (S4): tides, a setting that is off by default (Settings, "Tides"; off: every height as before). On: ±0.6 m, high water at 2:20 and 14:20 from the game clock, old saves without sloping beaches ±0.15 m; the sea glides to its new level in 5 s. One live level (`Coast.Level`) for the sea mesh, boats, whales, sonar, scooping, rescue, wet ground; world rules keep the fixed mean level. River mouths follow by `Terrain.TideShare`, at low water they run on over the bare sand in a shallow stream; lakes stay. No trees or bushes below high water. Wet sand, a line of wrack, weed on quay walls and rocks (`quay_weed.gdshader`); the harbour village's sheet tells the next high or low water. Low water: at the old berths the keel stood in the bottom, so with tides on boats lie further along the quay (a second one abreast) and only sail where 1.3 m of keel stays free at low water; chosen over dredging, which would change the ground of saves. Fixed 12 h period instead of the real 12.4 h: the same times every day are easier to learn. Self-test `tides`, `--build=tide --tide=-1|0|1 --view=harbour|beach|mouth`, `checks/port-tides.png`.
- 22 Dec 2026: plan only, no game code: loop run 3 (18 steps) from the user's questions. Web version compared again file by file (new in the list: windmills, castles, balloons, lake steamers, ducks and swans, boats on lakes, tractors, bank, clock panel, automatic resolution, tips). Measured with a temporary probe (removed): a house being built in a village too far away to be drawn makes every drawn village be rebuilt each frame (4.6 ms, 3 MB of garbage, paused too); plants use 1.8 ms a frame with a still camera; waves 5.4 ms on a worker 30×/s always; single frames of 22–54 ms in grass, weather, coast, plants, farms; a village view has 2.2 M triangles plus 2.1 M in the shadows at only ~300 draw calls; house levels are set for the web's phone and twice too fine on the Deck; the sea is 39.5 m deep and flat in 90 % of it. Interface reviewed in pictures (`checks/ui-before-run3.png`): stations do not answer a click, `Trains.Paid` is never shown, menu and settings scroll. Designs written: performance (lossless on, the rest as choices), interface, submarine, sea monsters while fishing (setting). Choices made for the user: goals (U3) go in, the green locomotive comes from a wreck or the shop, industry (mines, harbours, factories) is loop run 4. Finished text of loop runs 1 and 2 moved from the plan to this file.
- 22 Dec 2026: loop run 3, step 1 (X1): trains and signals. A lamp now tells the truth (what the coming train sees, else red when a train is in the track on either side). New `rail/Dispatch.cs` with five rules: a track held by another train counts as longer (600 m), one held by a train that waits for us is no way; a signal is clear only when the train can stand beyond it clear of points and signals; nobody enters a single line without a free track at its other end or with somebody coming; the last free track of a loop is left to the train from the other side; no track free = wait before the points. Trains that wait for each other in a circle all the same (old saves) sort it out: after 45 s one backs up, each in turn. Also fixed: trains on tracks 4.5 m apart "collided" and could not be placed side by side; two trains after a bump stood for ever; points were not set when the next station lay behind the train on the same piece (the web has the last three too). Chosen for the user: the Parallel tool puts four signals in a loop joined at both ends (same undo), posts stand on the outer side. Self-test `passing`: 4 fixed lines, 3 random ones, lamps, old tangle, bump, side by side; about 100 more random railways (`--rnd=1..7`) all keep running. `Linked()` and signals per piece come from a table now (part of P1).
- 22 Dec 2026: loop run 3, step 2 (P1): no work when nothing changes. New `--build=busy` (40 trains, 60 km, 16 grown villages, 28 boats out, 12 houses going up) with `--measure` (`Main.Busy.cs`; `tools/bench.sh --busy`): ms and garbage per system. Main thread in this container, before → after: paused 3513 → 21 KB of garbage a frame, villages made again 9 a frame → 0 (6.74 ms → 0), plant cells looked at ~1000 a frame → 0 (1.73 ms → 0), train models 1.62 → 0.2–0.4 ms; at 8× 4108 → 157 KB, clock 4.05 → 2.1 ms, train steps 3.16 → 1.1 ms; waves 0 steps in 4 s where no water shows. How: only drawn villages count as building sites and only the changed one is made again; plants rest until the camera has moved 2 m; pieces, nodes and neighbours in tables, signal maps on whole-number keys, lists reused; train nodes only set when they changed. Choices: window not in front = 20 pictures a second, not 15 (plane and rescue take steps of at most 1/20 s, so the game keeps its pace); waves rest by looking along rays over the ground (behind hills, too far away to see, rivers beyond 300 m), never with the player's boat, a seaplane on the water or a rescue; a village's streets now follow ground dug near it; grass is redone only round the change; what a station has waiting is looked up once a second. Found on the way: the wheel sparks flew at the world's corner, now under the engine. Self-test `idle` (10 checks: 160 random views against a brute-force look for water, still camera, dug ground, tables after 24 changes and undos, garbage < 60 KB). Same picture as before in `village`, `passing` and `busy` except moving water and leaves. `checks/port-busy.png`.
