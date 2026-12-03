# Trein: plan to make the game work really well (revised 3 Dec 2026, after 4.64.0)

**The goal** is a game that works really well on your own devices. It is not going to be released, so store, packaging and porting
for distribution are out.

**The most important part**: Claude must find bugs and problems itself, so you don't have to play-test and write down issues.
Phase A comes first and gets the most effort. Every later phase is checked by it.

Pick items by number (for example "do A1–A4", "skip G7"). Size: **S** = an hour or two, **M** = a session, **L** = several sessions.

---

## Why you had to do so much testing (what went wrong so far)

Looking back at the last 25 versions, the problems you reported fall into groups. None of them were caught by me, because my
testing could not see them:

| What you reported | Why I missed it | What would have caught it |
|---|---|---|
| Water seams, dashed lines, a yellow square, the sea horizon wall | I looked at a few screenshots by eye. The glitches only show at some camera heights and angles. | A1 automatic camera sweep and A4 image checks (thin bright lines, holes showing what's below) |
| Unimog camera jitter; sky and stars shaking while flying | A still screenshot cannot show jitter. | A4 jitter test (the same view rendered on consecutive frames, the shift measured) |
| Floating cab, Unimog front proportions | I judged my own model against a photo once, by eye. | A3 geometry checks (gaps between parts, parts above the ground with nothing under them) and A6 photo comparison as a fixed step |
| Mine button that would not go away; trains leaving half empty | I tested that the feature worked, not that it stopped at the right moment. | A2 scenario tests with expectations over time ("after tapping elsewhere the button is hidden"; "the train leaves full or when the stock is empty") |
| Helicopter winch not working with a controller; the A button not tapping at the cursor | I tested with direct function calls, not with a controller. | A2 tests driven through simulated touch, keyboard and controller input, like a player |
| No mines on 32 km worlds, freight harbours not offered, no wildlife | I tested on one small 4 km world with one seed. | A5 world matrix: every map size, several seeds, with counts that must make sense |
| A cluttered compass, water inside the boat, the mine cut-away showing nothing | I did not check what the player actually sees from the player's camera. | A1 player-camera tour of every mode and A7 UI checks |
| Slow phone, stutters | My test browser has no real graphics card. | A8 counting metrics that do not need a GPU, plus a one-tap phone benchmark |

And the reason testing was thin: my headless browser is very slow (about 1.5 s of game time per 40 s of real time, see 4.59), and
I can only look at a limited number of pictures per session. So testing has to be **fast** (no rendering when it is not needed),
**mostly numeric** (text results, not pictures), and **pictures only where something looks wrong**.

---

## Phase A: Claude tests the game itself (first, and the largest effort)

### A0. Fast test mode: the game without rendering (M)
- The game can run its simulation without drawing:
  - trains, buses, lorries, boats, planes, cranes, villages, money, missions, the mine;
  - a fixed step;
  - thousands of steps per second.
- Pictures are rendered only when a test asks for one.
- A test can then play an hour of game time in a minute.
- Needs the fixed-step loop (C5 below). Systems that integrate with the frame time today become step-based.

### A1. Automatic camera sweep and player-camera tour (M)
- **Sweep**: a script flies the camera over a set route for every scene type: sea, shore, rivers, lakes, towns, stations, bridges,
  tunnels, mountains, the mine, the map.
  - At several heights: 2 m, 10 m, 50 m, 300 m.
  - At several angles, at day, dusk and night.
- **Tour**: every player mode in turn, from its own camera.
  - Driving each vehicle in each of its camera modes.
  - Flying each aircraft in each of its views (cockpit, wing, nose, chase).
  - The boat at the helm.
  - The mine from above and from the cab.
- Each stop renders one frame, which goes to the checks in A4. Pictures are kept only when a check flags something.

### A2. Scenario tests: play like a player, with expectations (L, then ongoing)
Each feature gets a script that plays it the way you would, through the real input paths, and checks what should happen over time.
- **Input paths**: simulated taps at screen positions, drags, keyboard, and the virtual controller (`Pad.vp`).
- **Example expectations**:
  - "after tapping the mine, the Enter button shows; after tapping elsewhere it is hidden within one frame";
  - "a goods train at a mine leaves only when full or when the bunker has run dry once";
  - "the winch lowers when B is held on a controller";
  - "the Unimog reaches 60 km/h off-road";
  - "after save and load, all trains, money and mines are as before".
- **Coverage**: one scenario set per feature: trains and signals, stations, buses and lorries, cranes, harbour and colliers, track
  wear and the rail Unimog, every aircraft, the winch and missions, fishing, the mine (drill, rails, carts, water, cave-ins, finds),
  villages growing, the economy, seasons and weather.
- **Every new feature** gets its scenarios as part of building it. The feature is not "done" until they pass.
- The checks that until now I wrote once and threw away become these scenarios.

### A3. Game invariants: the game checks itself all the time (M)
A debug mode in which the game checks, every second, things that must always be true. A broken rule becomes a finding, with what,
where (position and camera) and when.
- **Movement**:
  - Nothing has a NaN or infinite position.
  - No vehicle is under the ground, inside a building, or floating more than 0.3 m above the ground or track.
  - No vehicle is stuck: it should be moving but has not moved for 2 game minutes.
- **Collisions**: no two trains overlap; no boat is on land.
- **Bookkeeping**: money only changes through recorded transactions; goods are never negative; stock caps are respected.
- **Interface**: no panel or button outside the screen or covering another; no button that is visible but does nothing; no message
  shown more than 3 times in a minute.
- **World**: buildings do not cut through track or roads; models have no parts hanging in the air (checked once per model when it is
  built); no gap between a vehicle's body and its chassis.
- **Logs**: no errors in the browser log; WebGL errors are counted.

A2 and A5 run with invariants on, so any scenario also catches everything else that goes wrong while it plays.

### A4. Picture checks that don't need me to look (M)
Automatic image analysis on every A1 and A2 picture, so I only open pictures that fail.
- **Holes**: the renderer can output which object made each pixel. A pixel showing sea floor where water should be, sky below the
  horizon, or the clear colour inside the world is a hole.
- **Seams and lines**: thin bright or dark lines across water and terrain that are not in the reference (edge filters along the
  pieces' borders).
- **Jitter and shimmer**: the same view rendered twice with the game advanced one tiny step (camera following its vehicle). Anything
  that moves on screen more than the vehicle itself is jitter.
  - This would have caught the Unimog camera and the shaking sky.
  - It is also done numerically: projected vertex positions in single vs double precision at the far corners of a 32 km world.
- **Z-fighting**: two surfaces flickering against each other, found by rendering twice with a tiny depth offset.
- **Regression**: SSIM against stored reference shots for about 60 fixed views. Only changes above a threshold are shown.
- **Pictures I do look at** are put on one contact sheet (before, after, difference, marked spot) at reduced size, so many issues fit
  in one picture.

### A5. World matrix (S–M)
- Generate every map style and size (4, 8, 16, 32 km) with 3 seeds each.
- Check counts that must make sense: villages, stations, mines per km², harbours offered, wildlife, whales, wrecks, roads connected,
  no village unreachable.
- This is the check that would have caught "no mines on 32 km" and "no freight harbours".

### A6. Model and photo check as a fixed step (S)
For every model built from your photos, these become fixed parts of making the model:
- renders from the photos' angles, side by side with the photos, at the same scale;
- a written list of differences I check off one by one;
- the geometry checks from A3 (gaps, floating parts, proportions: wheel size vs body height, cab height, bonnet length).

### A7. Interface checks (M)
- Every panel, menu and HUD opened at three screen sizes: your Pixel in portrait, the Pixel in landscape, and the Steam Deck.
- Checked from the page's layout data, not by eye:
  - overlap, cut-off text, buttons outside the screen, buttons too small for a finger (under 40 px);
  - text too small to read.
- Plus every message checked for spelling and that it is still true (it names things that exist).

### A8. Performance I can measure without a real graphics card (M)
- **Counted every run**, so a change that makes things heavier shows up at once:
  - triangles, draw calls and instances per frame;
  - texture memory;
  - JavaScript time per system;
  - garbage created per frame;
  - frames with a long JavaScript step (stutter);
  - load times.
- **On real hardware, without you writing anything down**: a "Run benchmark" button on the phone.
  - It runs the fixed benchmark scenes, saves one file, and you drop that file in the chat. No notes needed.
  - Once a week, or after a big change, is enough.

### A9. "Something's wrong" button: one tap for you, everything for me (S–M)
For when you do see something:
- A small button (or a long-press on the screen) saves a **bug snapshot**:
  - a screenshot;
  - the save file;
  - the exact camera and vehicle state;
  - the last 60 seconds of your inputs;
  - the browser log and invariant findings;
  - the settings, device and version.
- It goes into one file. You send the file, optionally with a few words or a circle drawn on the screenshot.
- I load the snapshot, reproduce the exact moment, write a test that fails on it, fix it, and the test stays.
- **"Last 30 seconds" mode**: the game always keeps a short ring of recent inputs and states, so even something that already
  happened can be captured after the fact.

### A10. My working routine (S, a rule, written into the handoff)
For every change from now on:
1. Write the expectations from your request as scenario tests first (A2).
2. Build.
3. Run, all in fast mode:
   - lint;
   - the affected scenarios;
   - invariants;
   - the camera sweep for the affected area;
   - picture checks;
   - the counted performance against the last run.
4. Look only at the contact sheet of flagged pictures.
5. Report to you in plain words what was tested, what was found, what was fixed, and what could not be tested without your device.

### A11. Test speed and continuous runs (S–M)
- **Everything before a push in 5–10 minutes**: the full A1–A8 run in fast mode.
- **Longer runs**: a 1-hour soak (the game playing itself at high speed with random player actions) when I'm working on bigger
  changes.
- **On GitHub**: the same suite runs on GitHub for every push, so nothing slips in between sessions.

---

## Phase P: measure where the time goes on your devices (after A8 exists)

1. **Devices** (S): your Pixel 9a and Steam Deck, warm and cold. A desktop if you have one.
2. **Benchmark suite** (M): 13 fixed scenes:
   - town street level, town from above, countryside, a busy station, the coast and harbour;
   - flying over a town, a helicopter hover, the Unimog in tall grass;
   - night, a storm, the mine from above, the map, a 32 km world.

   For each scene at Low, Medium and High it records frame-time percentiles, stutter count, CPU and GPU time per pass, draw calls
   and memory. The result is a file and a before/after report.
3. **Bottleneck per scene** (M): too many pixels, too many triangles, our own JavaScript, or too many calls to the graphics card.
   Each limit needs a different fix.
4. **Budgets** (S): a time budget per pass for 60 fps on the Pixel at Medium. A change that goes over it fails A8.
5. **Technology choice** (S, after 3): since there is no release, the only question is speed.
   - **Heavy JavaScript**: move it to Web Workers, then the hottest loops to WebAssembly.
   - **Graphics card limits**: shaders and level of detail.
   - **Too many graphics calls**: batching first, WebGPU later.

   A full native rewrite is not worth it unless the measurements show the browser itself is the limit.

## Phase C: make the code safe to change (supports A)

1. **Readable formatting** (S): one automatic reformat, no behaviour change, proven by the A-suite.
2. **Modules** (M): ES modules instead of one global scope; removes name clashes.
3. **Type checks** (M, gradual): JSDoc types on the save format and the core systems.
4. **Split the biggest files** (M): `life.js`, `render.js`, `core.js`.
5. **Fixed-step simulation** (M): the simulation is separate from drawing, so the same inputs give the same results on every device
   and at every speed. This makes A0, replays (A9) and exact tests possible.
6. **Save compatibility** (S–M): one save from every version kept; every build must load them all.

## Phase O: optimisation (driven by P's numbers)

1. World generation in workers, with a real progress bar (L).
2. No garbage per frame, so no stutter from garbage collection (M).
3. Labels drawn in WebGL instead of moving HTML elements (M).
4. Fewer draw calls (merged static meshes, instancing) (M).
5. Cheaper shaders on the Mali GPU (M).
6. Dynamic resolution by GPU time (S–M).
7. Streaming for 16/32 km worlds (L).
8. Mine meshing in a worker (S–M).
9. Continue under 2 s (M).

## Phase G: graphics

1. **Style guide** (S): one look for people, vehicles, buildings.
2. **Colour pipeline** (M): filmic tone mapping, adaptive exposure (day, night, the mine), a grade per time and weather.
3. **Anti-aliasing** (M): FXAA, and temporal anti-aliasing on High.
4. **Shadows** (M): cascaded shadows and ambient occlusion.
5. **Sky and distance haze** (M).
6. **People** (L): one jointed, animated person model everywhere.
7. **Trees and grass** (M): far-away tree images, wind on all plants.
8. **Water** (M): reflections, a wake behind every boat.
9. **Effects** (M): one particle system for steam, smoke, dust, sparks, spray, rain.
10. **Ground** (M): rock layers and scree, wet sand, worn paths.
11. **Mine** (M): wall textures, dust in the lamplight.

## Phase U: interface and quality of life

1. One panel style and an SVG icon set (M).
2. Settings: Quality presets plus a searchable Advanced drawer (M).
3. A message history and a task bar instead of fading toasts (M).
4. Undo for every build action; in-game confirmations (M).
5. Autosave and named save slots with thumbnails (S–M).
6. Camera bookmarks and a smooth follow camera (S–M).
7. One control layout for all vehicles; remapping (M).
8. Accessibility: colour-blind safe colours, larger touch targets (M).
9. A Dutch translation (M).
10. An optional performance overlay (S).

---

## Suggested order

1. **A0, A3, A9, A10 first**: fast mode, invariants, the bug-snapshot button, and the routine.

   From then on every change is checked automatically, and your reports cost one tap.
2. **A2 and A4 next**: scenarios for the existing features (most-used first: trains, stations, freight, the mine, vehicles) and the
   picture checks. C5 (fixed step) goes alongside A0, because they belong together.
3. **A1, A5, A6, A7, A8, A11**: the sweeps, world matrix, interface and performance counting, the GitHub run.
4. **Then P** (one benchmark file from your phone), **O** where the numbers point, **G** and **U** in the order you prefer.

Each step in A is checked by planting a bug I know about (for example the old Unimog camera, or the floating cab) and confirming
the new check catches it.
