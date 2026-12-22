# Trein in Godot — port plan (started 4 Dec 2026)

User, 4 Dec 2026: "Just port the entire game to Godot. Make sure it runs well, looks excellent, doesn't look so glitchy as it does now.
I want good looking models, the same quality of water. Rewrite stuff if it's necessary if it has a benefit. For now assume the
performance target of the Pixel 9a. The aesthetic can be cute and cartoonist but NOT low poly."
Answers: **everything at once** (port all features before the user tests); models **made in Blender from Python scripts**;
**C# + background threads**; **web version frozen** (bug fixes only), **new save format** (no import of web saves).

This file is the source of truth for the port. With every commit: update "Next up" and add one line to `trein-godot-log.md`. The web game (`trein.html`, `js/`,
`buildings/`) stays as it is; its code and `trein-handoff.md` are the reference for behaviour.


## Next up (in order; update with every commit, one line each)
Handover 22 Dec (after loop run 2):
- Done: loop run 2, 8 of 8 (0b below): dear routes, stations with a siding, raise/lower, parallel track, heights and aim, steam + derailment, help + first steps, tides.
- Open: nothing of both runs has been seen on a real GPU: measure and try the list in item 1. A lowered line leaves a village square's paving over it; some harbours are silted up (see S4).
- Next: item 1 (user, Mac + Deck).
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
1. **After the loop run, to measure and try** (`tools/bench.sh`; Mac and Deck): fps at sea (86k-triangle sea mesh, surf and foam, boat wake), a flat coast in a new
   full-size game; by hand: bridge-view sway, seaplane wake and spray (never seen in a picture), compass and D-pad, boat controls with the real pad and
   triggers, fishing pace (strain, prices), sonar sway and pulse speed, raising track with the D-pad (▲▼), the Parallel tool with the crosshair, steam at the cylinders and the whistle (look, fps with many trains), the crash sound, help and first steps on the Deck (readable? L3/R3 to change tools, View twice to leave an aircraft), derailing by hand (Settings > Trains; tolerance 3 m/s² right?), the highlight under the crosshair (size, calm enough? cost of a look in a big network), route preview speed in mountains (hold A on the Deck), Backspace / B on a gold ring.
   Tides (Settings > Tides): fps with them on against off, the look of wet sand, wrack line and quay weed, is ±0.6 m twice a day right, a boat trip at low water.
   **User checks on the Mac** (`tools/mac-play.sh`, F2 to mark): click a boat → helm; fishing round trip; upgrades sheet; sonar look
   (point size, colours, pulse speed). New (22 Dec): the build bar's size and keys (F3), 4 % / 150 m while playing (F2: too strict?
   6 % / 100 m is the milder choice), sounds and label (F1). Fix what is marked.
   Signals, tested 22 Dec (user asked "are they working?"): trains obey them, but ☐ a lamp stays green once a train has passed (`Trains.face` is never cleared; web network.js l.92 + 143: clear each step, else
   red when a block beside it is taken); ☐ two trains meeting at a passing loop both take the shortest track and wait nose to nose for ever (`AutoRoute` ignores what is taken; the web too).
2. **Track & trains polish** (user, 21 Dec: "make the track building and train part really good and polished"; all T, R and F
   items below go in, order free; one or two per session, each with a self-test check + `--build` scenario). T1, T2 done 22 Dec; T3–T6, R2, R5 are in loop run 2.
3. **Token-saving tools**: `tools/check.sh`, `tools/shot.sh`, `tools/look.sh` ✔ 22 Dec (docs/dev.md); left: `tools/index.sh` → `docs/index.txt` (file, class, method, line) to grep before reading.
4. **Lighting tuning**: measure each part with `bench.sh --opt`, then set `Settings.LightPreset` (High 26–34 fps, Ultra 15–18 on M1).
5. **Big worlds**: W2b prop hitches · W6 streamed water · W7 villages/fields/coast/wildlife per region · W8 128 km bench on Mac + Deck.
6. Then: Mines + coal/iron/steel goods (G) · shell (map, exploration mode, fleet) · CI screenshot sheet.

## Sea, boat and fishing (user, 22 Dec 2026)
"Good polished fishing gameplay"; no water inside the boat; a good boat interface (the sliders don't make sense); a compass for boat and
aircraft; the ocean as nice as the web's, with real waves and foam, at little cost. Compared in the code on 22 Dec: the port already runs
the web's FFT waves (`render/Waves.cs`), but with the web's *lake* values and most of the swell taken out. The web's sea = js/objshaders.js
`swellD`, `waveD`, `FS_WATER`; js/sea.js `Sea.surf`; js/core.js:315 (sea values). Reference pictures: `checks/open-sea.png`,
`ocean-swell-sealife.png`, `fishing-player-chase.png`; ours: `--build=sea`, `--build=boat`.
- S1 Real waves ✔ 22 Dec (`checks/port-sea-waves.png`, before above, after below; boats, whales and rescue float on swell + FFT waves; the camera stays above the crests): the web's sea values on sea maps (wave size 1.7, fetch 40 km, chop 1.1, foam 1.4; ours 1 / 15 km / 0.9 / 1; lakes keep
  0.3 of it, `lakeCalm`); swell = the web's five Gerstner waves (90–330 m, moving sideways too, fading over water < 16 m deep and
  1.5–3 km away) instead of three sines at ¼ height; growing with wind and storm (`Sea.amp`). `Coast.Height` must stay the same sum (boats,
  whales, rescue float on it). The mesh near the camera fine enough to carry the 6–24 m waves (web: 1.25 m quads over ±70 m; our rings
  are 2.4 m at 20 m and coarser beyond). Careful: the swell's slopes in the sky reflection were the "sheen" the user disliked (13 Dec log): bring
  shading back from the wave shape, not as broad re-forming bands; compare a `--frames` series.
- S3 Flat shores ✔ 22 Dec (user: "the water looks glitchy at very flat areas, you see the polygons"; `checks/port-flat-shore.png`: before · old save now · new game · storm;
  `--build=flatshore --preset=green --size=4096`, `--oldshore` = the old land): new games get a beach profile at the sea (`WorldGen.Shore.cs`: ≥ 6 % slope through
  the waterline, smoothed coastline); all worlds: waves and foam end before the last 10 cm of water. Old saves keep their land (`WorldParams.shoreGen` null), so their coast can stay blocky.
- S4 Tides ✔ 22 Dec (user, 22 Dec: "cool to add later"; "the tides should be an optional setting"): Settings → "Tides", **off by default**, switched on or off while playing (the level
  glides to its new place in some seconds). On: ±0.6 m, twice a game day, from the game clock (so a save has the right level); old saves without the beach profile ±0.15 m.
  - Keep `Terrain.Sea` and the water grid as the fixed mean level: world generation, the cache, village and farm rules and every "is this the sea" test (|surface − Sea| < 0.6) use it.
    Add one live level (`Coast.Level` = Sea + tide) and use it only for what moves: sea mesh (`WaterView`), `Coast.Height`, terrain shader (wet sand, depth), sonar, boats, rescue, scooping.
  - River mouths: blend the last stretch of the river to the live level (no step in the water). Lakes stay. Quays: boats ride up and down beside them, steps/piles long enough, no boat through the deck.
  - Low water: boats at sea and the player's boat never sit on the bottom at a harbour (check the depth at −0.6 m; dredge or keep the quay's end deep enough). High water: no field, track or house gets wet.
  - Show it: tide arrow and "high water 14:20" in the harbour's sheet; wet sand and weed on quay walls between low and high water.
  - As built: high water at 2:20 and 14:20 every day. Boats keep to depths with their keel (1.3 m) free at low water; with tides on they lie further along the quay, two on one side abreast.
    River cells joined to the sea follow it by `Terrain.TideShare` (1 at the sea's level .. 0 from 2.5 m above). At low water a shallow stream (`Terrain.TideStreams`) carries each river over the bare sand. No trees or bushes below high water while tides are on (they come back as the tiles load again after switching off). ☐ Seen on seed 1234 (4 km): a harbour behind a bar too shallow for its own boats, with or without tides.
  - Accept: off = every height the same as before (self-test compares); on = level and boats agree at high and low water, in calm weather and storm; `--build=tide --tide=-1|0|1` pictures of a beach, a harbour, a river mouth.
- S2 Foam, surf and colour ✔ 22 Dec (`checks/port-sea-foam.png`: harbour before / after, sea, storm): whitecaps on breaking crests that linger and stretch with the wind, more in a storm; surf at beaches
  (lines of foam that roll in and wash back, `sw` in FS_WATER), foam round rocks, quays and piers; light through the crests; the web's
  darker slate-blue deep water with turquoise shallows. Same number of texture lookups, or nearly (cost checked on the Mac/Deck later).
- B1 The boat sits in the water ✔ 22 Dec (`checks/port-boat-water.png`; `render/WakeMap.cs`; `--build=boat --boatfree|--boatbridge`; Settings: "Boat's bridge sways with the waves" 60 %): no water inside the hull (web 4.58 `uHole`: the waterline outline of the 4 nearest boats is cut out of
  the water, square stern and rounded bow); the hull points ride the FFT waves as well as the swell (we have the waves on the CPU: read
  `dispBuf`, no GPU readback); bow wave, stern wake and foam trail by speed; spray over the bow in a head sea; the bridge camera pitches
  and rolls (gently, setting to steady it). Check: no water pixel inside the hull outline in a storm.
- B2 Compass ✔ 22 Dec (`ui/Ui.Compass.cs`, `checks/port-compass.png`; another objective: click a marker, N, D-pad ◀▶) (web js/air.js `Compass`, `Fish.marks`): one tape at the top of the screen for boat, planes and helicopter: heading,
  N/E/S/W, coloured markers with distance; nearest first, never overlapping, off-screen ones at the edge with an arrow; the current
  objective larger. Boat: 4 nearest grounds, 3 harbours, 2 wrecks. Aircraft: airstrips, the rescue site or helipad, fires, water to scoop.
- B3 Boat interface ✔ 22 Dec (`checks/port-boat-controls.png`, before on top; `--build=boat --boatnet|--boatquay`): the card with two sliders goes. Low strip at the bottom: engine telegraph with steps (astern · stop · slow · half · full;
  W/S or D-pad ▲▼ one step a press), a wheel/rudder pointer that shows the helm (A/D, stick; springs back), speed in knots, hold as a
  filling bar, net state; only the actions that make sense now, with their key or pad button (Nets, Haul, Sell, Lights, Sonar, Camera,
  Leave), like the build bar (`SlimButton`). Readable at 1280×800; the sea stays in view; mouse can click the telegraph.
- B5 Little sonar screen as a tilted 3D point cloud, coloured by depth (user, 22 Dec) ✔ 22 Dec (`render/SonarScope.cs`, `checks/port-sonar-screen.png`)
- B4 Fishing gameplay ✔ 22 Dec (`world/Fishing.Trip.cs`, `checks/port-fishing.png`; `--build=boat --boatnet|--boatcatch|--boatquay --boatprices`, self-test `fishtrip`): a trip with choices, no reflex mini-game. Shoals drift round their ground, visible as gulls, dark water and on the sonar
  with their depth; set the net at a depth (shallow / middle / deep) and trawl through the shoal at 2–4 kn: a net gauge shows depth
  match, fill and strain (too fast or too full tears it, wrecks snag it but hold the best fish); haul, and the catch lands on deck by
  species. Freshness falls with time, so distance matters; harbours pay by demand (prices drop as you sell, recover in days) and post orders
  ("200 kg of cod by tomorrow: +40 %"). Worse weather: more fish, rougher sea. Catch log with records in Statistics. First trip: three
  short hints. Balance: a good first trip of ~10 minutes earns about € 5–10k with the basic boat (600 kg hold).

## Roads: decided 22 Dec 2026 (the user left it to Claude): no automatic country roads
Why: the web version needed three planners and still gave zig-zags that no engineer would build (`checks/roads-16km.png`), over-tall viaducts
(`road-viaduct.png`) and odd tunnel mouths; planning took ~40 s on 16 km. Believable mountain roads need hairpins with their own flat turning
platforms, retaining walls and the ground reshaped round them: weeks of work with a real chance of the same result, and since buses and lorries
are out (21 Dec) hardly anything would drive on them. So:
- Kept: village streets (they look right: short, flat, inside the village).
- Yes, small, later: D1 a lane from a village to its own station, farm or harbour, only where it stays under 8 % with curves ≥ 25 m and no
  bridge or tunnel; otherwise no lane, just a footpath ☐
- Unimog: rail-only, for track maintenance (R7); it needs no roads.
- Only if the user asks: roads the player draws with the track tool's planner (radius 25 m, 8 %, refuses what does not fit). No hairpins, ever automatic.

## Web features not yet in the port (compared 21 Dec 2026; web function in brackets, grep it)
Made for Mac (mouse, trackpad, keyboard) and the Steam Deck (pad, 1280×800), not the phone the web version was made for
(user, 22 Dec): no long-press as the main way, keys + pad buttons for every action, hover feedback with the mouse, rumble on the Deck.
Feel pass (user: yes, 22 Dec):
- F1 Label next to the ghost (price, gradient %, tightest radius, length; bridge/tunnel metres), clear warning text in red/amber,
  sounds for place / reject / undo, Deck rumble on a reject; hover highlight of the ring under the mouse ✔ (22 Dec,
  `checks/port-build-label.png`; BuildTool.LabelFor, Sfx.PlayUi). The station ghost's label ✔ 22 Dec (with T3). Hover with the Deck cursor ✔ 22 Dec (step 5: every tool)
- F2 Realistic limits ✔ (22 Dec, `checks/port-limits.png`): new games 4 % / 150 m, kept per game (`RailSettings.SetLimits`,
  `SaveData.MinRadius/MaxGrade`; older saves stay at 100 % / 20 m), Settings → New track (this game); every planner keeps to them
  (`TrackGeo.LimitGrade`), Route has a last try with cheap tunnels, a refusal says why (`BuildTool.NoRoute`); numbers "11.3 %".
  Left: check that levelling a platform (`FitPlatform`) keeps the track beside it within the grade ✔ 22 Dec (`Net.WhyNotLevel`, `LevelPlan`); a mountain route can be a spiral
  tunnel of millions of euros: warn clearly and name a cheaper choice, building stays possible ✔ 22 Dec
- F3 Slim build bar for Mac/Deck ✔ (22 Dec, `checks/port-build-bar.png`; phone layout kept): tools and options share a row (two
  for Pieces), the key in each button, pad buttons while a controller is used. Keys: 1–5 tools, J junction, X remove, ⌫ undo,
  [ ] curve, G slope/grand, K/L shorter/longer, N new line, V bridge, O other side; D-pad ◀▶ curve, pad B cancels a step first
Track building (js/build.js, js/network.js):
- T1 Route to the cursor: in Route mode the planned route follows the mouse after a short pause (Deck: hold A), click to keep
  (web: press-and-hold ring, `holdBegin/holdRoute`) ✔ 22 Dec (`ui/BuildTool.Peek.cs`, `--build=routepeek`, self-test `routepeek`, `checks/port-route-preview.png`)
- T2 Remove the last piece at a gold ring (Backspace / Deck B on a ring) (`demolish`) ✔ 22 Dec (`ui/BuildTool.Last.cs`, `--build=lastpiece [--taken]`, self-test `lastpiece`, `checks/port-last-piece.png`) (was: Remove deletes whole
  pieces only; Backspace is Undo since F3: remove only with the mouse on a ring, else undo)
- T3 A station placed away from the track gets a straight 70 m siding with two free ends (`makeSiding`) ✔ 22 Dec (loop run 2, step 2)
- T4 Raise/lower a junction or end node, the pieces regraded (PgUp/PgDn, Deck D-pad) (`Net.regrade`) ✔ 22 Dec (loop run 2, step 3)
- T5 Parallel track along an existing line, chosen side and spacing, joins at crossovers (web: only the grand station's twin,
  `addTwin` ✔ in the port) ✔ 22 Dec (loop run 2, step 4)
- T6 Track profile setting (follow ground ↔ smooth) in the build bar (`setProfile`, P.trackProfile) ✔ 22 Dec (loop run 2, step 5)
Trains (js/train.js, js/upkeep.js, js/fleet.js):
- R1 Second locomotive: the green tank-style loco + tender (`LOCOS.std`, models `loco`/`tender` already exported), choice in
  the Store / train card, "no room for the longer loco" check (`setLoco`) ☐
- R2 Derailment on curves taken too fast (setting, off by default; `P.derail`, `derailAccel`), crash sound, Rerail button ✔ 22 Dec (loop run 2, step 6)
- R3 Coal and water: fuel used by pull, "out of coal and water", Refuel in the train list for a price (`P.trainFuel`, `refuel`) ☐
- R4 Breakdowns (setting): hot axle box etc., the crew mends it after `repairTime` or Repair for €1500 (`P.breakdowns`) ☐
- R5 Steam from the drain cocks when starting, a whistle puff of steam (`Particles.drain/whistle`) ✔ 22 Dec (`render/TrainView.Steam.cs`, `--build=steam`, self-test `steam`, `checks/port-steam.png`)
- R6 Goods trains wait until full or the supply is drained once (web 4.64) ☐
- R7 Rail maintenance Unimog: drive to a track, Repair → it renews ballast with the excavator, welding sparks, whole line;
  Store upgrade: automatic (js/upkeep.js) ☐ (port has wear + instant repair)
- R9 Running costs per km (setting ×0–3; `P.runCosts`, js/fleet.js) ☐ (missed in the comparison of 21 Dec). Existing saves: 0, so nobody's income drops by surprise
- R10 Give a train or station your own name (Claude's proposal; on the Deck with the on-screen keyboard) ☐
- R8 Per-vehicle statistics: age, distance, earnings rate, chart (js/fleet.js `levels/chart`); Store 3D turntable preview (`spin`) ☐
Player help (missing in the plan until 22 Dec; Claude's proposal, U1 + U2 are in loop run 2):
- U1 Help screen ✔ 22 Dec (`ui/Keymap.cs`: a new key or button goes in there, the self-test `help` presses them all; `checks/port-help.png`): every key and pad button by situation (map, building, train, boat, aircraft, helicopter), from one table that the build bar and hints also use, so it can't go out of date;
  opened with F1 / ?, from the menu, and on the Deck from Start. Shows pad buttons while a controller is used.
- U2 First steps ✔ 22 Dec (`ui/Ui.Help.cs`; `--build=guide --step=0..4 [--pad]`): in a new game a small card guides you: build a line between two villages, two stations, buy a train, first passengers. It notices by itself that a step is done, never blocks
  anything, can be skipped, and does not appear in old saves. Then one hint each for boat and aircraft at the first use (fishing has its own three).
- U3 Goals ☐ (idea, wait for the user): gentle milestones with a reward (first town served, 1000 passengers, a full fleet of boats).
- U4 Photo mode ☐ (idea, wait for the user): interface away, free camera, time of day, save a picture.
- U5 Steam release ☐ (later): Mac build in CI, Steam Input glyphs, cloud saves, resume after the Deck sleeps, tested on a real Deck.
Rest of the game (already in "Open by area" unless marked new):
- Unimog (rail only, R7; roads: see "Roads: decided") · mines, steam drill, underground mine game · coal staithe, freight harbour, colliers
  you run (js/harbor.js, ships.js) · processing factories, Victorian set (new) · exploration mode, map, fleet, facts, UI layout
- Compass → B2 · seaplane jetties for the Beaver (new) · bioluminescent algae · daily-life scenes (js/life.js)

## Open by area (☐ not started, ◐ partly; full history of each area: `trein-godot-log.md` → Checklist detail)
Done areas (✔/◐, see the detail): foundations, jobs/clock, world gen, sky + weather, water, trains, stations, villages, store/stats,
goods (farms, sawmill), air, coast, fishing (click a boat, upgrades, sonar), rescue, fires, settings, Mac controls, Deck pad controls, music + ambience.
- Pipeline: preview sheet in CI ☐; Blender train models ☐ (later); exporter: road vehicles, harbour cranes, mine props, valve gear ☐
- Camera: cameras for vehicles other than trains ☐
- World: streamed 8 m detail beyond the 2048 grid → big-world steps W6–W8 below ◐
- Terrain: fields painted ☐, crag shapes ☐, fine patches (track, culverts) ☐
- Vegetation: grass pressed by vehicles ☐
- Track: parallel track ☐; retaining walls at station banks ☐
- Villages: lamp light pools on the ground (LampMap) ☐, daily-life scenes (gardeners, postman, children, inn crowd) ☐
- Roads: no automatic country roads (see "Roads: decided"); D1 lane to the station ☐. No buses or lorries (user, 21 Dec 2026)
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
- `game/` — the Godot 4.7.2 .NET project (C#, net9.0). Steam Deck (Linux) first, developed on the Mac; Android on hold.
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
- **Threads**: world generation, terrain chunk meshes, tree/vegetation placement, route finding (trains, road planner),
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
models (steam locos + coaches, DB01, Unimog, Staggerwing, DHC-2 Beaver, coast-guard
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
5. **Road vehicles** — dropped with the country roads (22 Dec 2026), except the rail Unimog (R7).
6. **Living world** — weather (rain/snow/fog/storm), cloud shadows, overcast deck, seasons on land and trees, more species,
   tall grass and flowers, wildlife and sea life, lake ice, algae, god rays, sounds and music.
7. **Sea and air** — harbours, fishing boats + AI, shipping/colliers, wrecks, lighthouses, coastal villages; airstrips and
   airport, Staggerwing, Beaver + jetties, helicopter + missions, CL-415 + fires.
8. **Mines, rest of the shell, polish** — mine complexes and the underground mine game; 3D + painted map, exploration mode,
   facts, controller, UI layout editor, text size; large worlds 16–32 km with streamed detail; full test + performance pass on
   the Pixel 9a.


## Log, checklist detail, phone UI check, old port order
In `trein-godot-log.md` (append one line per commit; grep it, never read it whole).
