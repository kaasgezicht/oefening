# Trein: plan to a professional level (3 Dec 2026, after 4.64.0)

Pick items by number (for example "do P1 and P2.3", "skip G4"). Size: **S** = an hour or two, **M** = a session, **L** = several sessions.
The phases are ordered so each one makes the next safer: measure first, then make the code safe to change, then change it.

## Where the game stands today (honest summary)

- **Size**: about 2.3 MB of JavaScript in 64 files, written as dense one-line code, all in one global scope, no build step, no types.
  The biggest files are `life.js`, `render.js`, `core.js`, `train.js` and `objshaders.js`.
- **Features**: very broad. Trains, buses and lorries, a Unimog and a rail Unimog, planes, a helicopter, boats, colliers, mines with
  an underground drill, villages that grow, an economy, weather, seasons, water, wildlife and missions.
- **Tests**:
  - Lint and one smoke test (about 2 minutes) run before every push.
  - Each feature has its own throw-away headless checks.
  - All of these run on a *software* GPU (SwiftShader), so their timings say nothing about real hardware.
  - There is no CI. Pictures are compared by eye, plus `tools/imgdiff.py` when someone remembers to run it.
- **Performance data**:
  - One real-device measurement (Pixel 9a, 9 Nov 2026): 20–24 fps in a town view; buildings were half the frame.
  - Much has been optimised since, but nothing has been re-measured on real hardware.
  - The in-game "Measure on this phone" tool and `tools/bench.js` / `tools/cpuprof.js` exist, but nobody runs them regularly.
- **Loading**:
  - A new 8 km world takes about 25 s, mostly on the main thread (erosion, villages).
  - Continue takes about 3.4 s. The house models are already built in a worker.
- **Interface**:
  - About 250 settings, about 190 different toast messages, and a separate panel style per feature.
  - Emoji icons, which look different on every phone.
  - English only.
- **Known open issues**: the "Not done / to watch" lists at the end of each handoff entry (about 40 items since 4.40).

What "professional" means here:
- 60 fps on a mid-range phone at Medium, 30 fps on a low-end one, and steady frame times (no hitches).
- Under 10 s to a playable new world, under 2 s to Continue.
- No known crash or data-loss bugs, and saves that survive every update.
- Every change checked automatically before it ships.
- One consistent look and one consistent interface.

---

## Phase P: measure performance properly (do this first)

The goal is to know exactly where each millisecond and each megabyte goes, on real devices, so every later step can be judged by
numbers instead of guesses. Nothing is optimised in this phase.

### P1. Test devices and conditions (S, needs you)
- **Devices**:
  - your Pixel 9a (mid-range Android, Mali GPU);
  - your Steam Deck (AMD APU, Linux, Chrome/Firefox);
  - one low-end Android (about €150, Adreno or Mali; a borrowed or second-hand one is fine);
  - one desktop with a discrete GPU;
  - an iPhone if available (Safari's WebGL is a different engine and the most common source of "works everywhere but iOS" bugs).
- **Conditions**:
  - Phone at room temperature, charged above 50 %, not charging, screen brightness fixed, battery saver off.
  - Then the same runs again after 20 minutes of play ("warm"), because phones slow down when hot.

### P2. A fixed benchmark suite (M)
Extend `tools/bench.js` and the in-game "Measure on this phone" into one suite that runs the same scenes the same way everywhere.
- **Scenes**:
  1. Town street level (the existing benchmark world).
  2. Town from above.
  3. Countryside at 1 km height.
  4. Busy station with 4 trains.
  5. Coast with harbour, boats and sea.
  6. Flying the Staggerwing at 300 m over a big town.
  7. Helicopter hover near a cliff.
  8. Unimog driving off-road through tall grass.
  9. Night in a town (lamps, lights).
  10. Storm with rain.
  11. Underground mine from above, with a long tunnel network.
  12. The 2D map.
  13. A 32 km world, zoomed out.
- **For each scene and quality preset (Low / Medium / High)**:
  - 30 s of recorded frames, after 10 s of warm-up.
  - Frame-time percentiles: median, 95th, 99th, and the worst frame.
  - Hitch count: frames over 33 ms and over 50 ms.
  - CPU time per pass (from the existing `R.pm` markers).
  - GPU time per pass (timer queries, where the device supports them).
  - Draw calls, triangles and instances.
  - JS heap: used, its growth over the run, and garbage-collection pauses.
  - GPU memory estimate: textures and buffers counted when they are created.
- **Output**: a JSON file per run, plus a one-page HTML report comparing two runs side by side (before and after a change).
- **Phones**: a "Run benchmark" button under Settings → Experimental runs the whole suite and offers the file. You send me the file,
  and I compare it with the last one.

### P3. Find the bottleneck per scene (M)
For each slow scene, decide which of these four limits the frame, because each needs a different fix.
- **GPU fill-bound** (too many pixels, or pixels too expensive):
  - Test: render resolution ×0.5. If the frame time roughly halves, this is it.
  - Then GPU time per pass shows which pass costs the most.
- **GPU vertex-bound** (too many triangles):
  - Test: resolution has little effect, but the LOD distances ×0.5 do.
- **CPU JS-bound**:
  - Test: CPU time per frame is close to the whole frame, and the GPU timer shows idle time.
  - Then a CPU profile (`tools/cpuprof.js`, and Chrome DevTools on the phone through USB) gives the top functions.
- **Driver/API overhead** (too many WebGL calls):
  - Test: CPU time is high but spread thinly over many `gl.*` calls.
  - Count calls per frame with Spector.js. Over about 1 500 draw calls on a phone is a red flag.
- **Ablation runs** (already in `bench.js`, ABLATE=1): turn off one category at a time (shadows, buildings, trees, water, clouds,
  particles, labels, people, grass) to get its true cost.
- **Device-specific tools**:
  - Android GPU Inspector or Arm Performance Studio (Streamline) on the Pixel: per-draw GPU cost, shader cycles, bandwidth, and
    whether the Mali tiler or the fragment shaders are the limit.
  - Chrome tracing (`chrome://tracing`, Perfetto) for main-thread jank: GC, layout from the HTML labels, long tasks.

### P4. Loading, memory and stability profile (M)
- **Loading**: a timeline from page open to playable for:
  - new world at 4, 8, 16 and 32 km;
  - Continue;
  - loading a save;
  - entering a mine.

  Each stage gets a time, and the main-thread blocking time is recorded separately (what freezes the screen).
- **Memory**: peak memory per world size, and whether memory returns to its start level after leaving a mine, after a new world,
  and after 10 save/load cycles (leak check).
- **Soak**: 60 minutes at 8× fast-forward with a script doing random player actions. Record frame time, heap and GPU memory every
  10 s. A professional game is flat here; any upward line is a leak.
- **Thermal and battery**: 30 minutes on the Pixel at Medium. Log fps every minute and battery use per hour.

### P5. Performance budgets (S, after P2–P4)
From the measurements, write a budget per pass for a 16.6 ms frame on the Pixel at Medium, for example:

| Pass | Budget |
|---|---|
| Terrain | 3 ms |
| Buildings | 3 ms |
| Shadows | 2 ms |
| Trees and grass | 2 ms |
| Water | 1.5 ms |
| Everything else | 3 ms |
| JS, CPU side | 4 ms |

The automated benchmark (Q3) fails a change that breaks its budget by more than 10 %.

### P6. The porting question: browser or not (S to decide, after P3)
The decision depends on what P3 finds. The rule:

| What P3 finds | What that means | Port needed? |
|---|---|---|
| GPU fill or vertex bound | Shaders, LOD and resolution decide the speed. A native engine on the same phone GPU runs the same shaders at the same speed. | **No.** Fix the shading (G-phase and O-phase). |
| CPU bound in our JS (simulation, generation, mesh building) | JavaScript is roughly 1.5–3× slower than native code for this kind of number crunching. | **Partly.** Move hot code to Web Workers first (parallel, keeps the screen smooth), then to WebAssembly (Rust or C++) for the heaviest loops: erosion, surface nets in the mine, terrain mesh, pathfinding. |
| Driver/API overhead (WebGL calls) | WebGL adds checks on every call; ANGLE adds another layer on some systems. | **Probably not.** Fewer, bigger draws (instancing, merged static meshes) fix most of it. **WebGPU** (in Chrome on Android and desktop since 2023–24, Safari since 2025) cuts call overhead much further. |
| Browser itself (GC pauses, HTML label layout, compositor) | Fixable inside the browser: no garbage per frame, labels drawn in WebGL instead of HTML. | **No.** |

**Porting options, if a port is still wanted** (for example for a Steam release):
1. **Stay a web app, wrap it**:
   - Android: a Trusted Web Activity or Capacitor. It still runs Chrome inside, so it is the same speed, but it gets a Play Store
     listing and fullscreen.
   - Desktop: Electron or Tauri.

   Cheap (S–M), keeps one code base, adds no speed.
2. **WebGPU renderer** inside the same game (L). The biggest speed step that keeps the browser. Compute shaders could also run
   erosion, the water simulation and grass placement on the GPU.
3. **WebAssembly core** (L): world generation, the mine voxels and pathfinding in Rust compiled to Wasm, with the rendering and
   interface staying in JS.
4. **Full native port** (very large: months): Godot (free, good on Android, Steam Deck native) or Unity, or a custom Rust engine
   (wgpu, Bevy). Everything is rewritten: the generator, all models built in code, the shaders, the simulation and the interface.
   Only worth it if P3 shows the browser itself is the limit *after* options 1–3, or if a console or store release needs it.

**My expectation**:
- The earlier phone data pointed at GPU shading (buildings, shadows), and loading is single-threaded JS.
- So the likely answer is: no full port. Use workers and WebAssembly for loading, WebGPU later for the renderer, and Capacitor/Tauri
  only if store releases are wanted.
- P3 will confirm or overturn this.

---

## Phase Q: quality and testing (makes every later change safe)

### Q1. Continuous integration (S)
- GitHub Actions runs `npm run check` (lint and smoke) on every push and pull request.
- A red build blocks merging.
- Screenshots and logs are kept as build artifacts, so a failure can be looked at without re-running it.

### Q2. Automated visual regression (M)
A fixed set of about 60 camera shots: every building type, vehicle, water state, season, night, the mine and the map.
- Rendered with a fixed seed and time, and compared with stored reference images (`imgdiff.py`, structural similarity).
- Any change over the threshold shows a before/after/difference sheet.
- References are updated only on purpose.
- This catches mesh glitches, the sea seams and "floating cab" problems before you see them.

### Q3. Automated performance regression (M)
- The P2 suite runs headless on every push (software GPU: the frame time itself is meaningless, but draw calls, triangles, CPU
  time per pass and memory are stable and comparable).
- Before a release, the real-device suite runs on the Pixel.

### Q4. Gameplay test suites (M, then ongoing)
Turn the throw-away checks of the last 60 versions into committed, named tests.
- Signals, station stops, crane loading, the train "wait until full or dry" rule, harbour gantry and colliers, track wear and the
  rail Unimog, helicopter winch, fishing, missions, the mine (drill, carts, water, cave-ins), save and load of each.
- Each test sets up a tiny world in code, runs the logic fast (no rendering), and checks numbers.
- They run in seconds, not minutes.

### Q5. Save compatibility (S–M)
- Keep one save file from every released version in `tools/saves/`.
- Every build loads all of them and checks money, trains, stations, villages and mines come back.
- A version field and a migration step per save format change.

### Q6. Monkey and soak testing (M)
- A bot that taps, drags, builds, buys, drives and saves at random for an hour, at every quality setting, on small and big worlds.
- It fails on any exception, an error in the console, a NaN in a position, or memory growth.
- Professional games find most of their crash bugs this way.

### Q7. Error capture in the field (S)
- Uncaught errors, WebGL context loss and failed loads are written to a local log (already partly there) with the version and
  device.
- An "Report a problem" button bundles the log, the save and a screenshot into one file you can send me.
- Nothing leaves the device unless you send it.

### Q8. Bug tracker and triage (S)
- Every open item from the handoffs' "not done / to watch" lists goes into GitHub Issues with a label (bug, visual, performance,
  feature) and a severity.
- A bug found by you gets a test (Q4 or Q2) when it is fixed, so it cannot come back.

---

## Phase C: make the code safe to change

### C1. Readable formatting (S, one commit)
- Run Prettier once over all code. The dense one-line style becomes normal lines.
- It is one big diff with no behaviour change: the smoke and visual tests (Q1, Q2) prove that.
- After this, every future change and review is much easier to follow, for me and for anyone else.

### C2. Modules and a build step (M)
- Move from one global scope to ES modules (`import`/`export`), bundled with esbuild for release (about 100 ms build).
- This makes dependencies visible, removes the "two things named the same" class of bugs (like the FACTS clash in 4.57), and allows
  splitting big files.

### C3. Type checking (M, gradual)
- `// @ts-check` with JSDoc types, file by file, starting with the save format, Track, Trains and the Goods/Money code.
- Catches wrong field names and undefined values before they run.
- No rewrite to TypeScript is needed.

### C4. Split the largest files (M)
- `life.js` → villages, roads, people, industries, crossings.
- `render.js` → passes.
- `core.js` → settings, money, goods, buses, UI.

### C5. One update loop with fixed time steps (M)
- The simulation runs in fixed steps (for example 30 per second), decoupled from rendering, which interpolates between steps.
- Today several systems integrate with the frame time, which makes fast-forward and slow phones behave differently (trains,
  planes, carts, the mine).
- Same input, same result: tests become exact, and replays become possible.

---

## Phase O: optimisation (driven by Phase P's numbers; candidates, not promises)

1. **World generation in workers** (L): erosion, water, villages and trees off the main thread with a real progress bar. Several
   cores in parallel. Later WebAssembly for erosion. Target: new 8 km world under 10 s, and no frozen screen.
2. **Zero garbage per frame** (M): no new arrays and objects in the frame loop (vectors, matrices, instance lists reused).
   Removes the garbage-collection hitches that show as stutter.
3. **Labels in WebGL** (M): village, station, industry and money labels are HTML elements moved every frame today (layout cost on
   phones). Draw them as a text atlas in WebGL instead.
4. **Fewer draw calls** (M): merged static meshes per chunk (houses, fences, lamps), more instancing, and texture arrays instead of
   per-object state.
5. **GPU-driven culling** (L, WebGPU or transform feedback): frustum and distance culling of trees, grass and buildings on the GPU.
6. **Shader cost** (M): profile the heaviest shaders on the Mali GPU (Arm offline compiler gives cycle counts). Precompute what can be
   baked (noise into textures) and add shader LODs (far objects use cheaper shading).
7. **Resolution management** (S–M): dynamic resolution driven by GPU time (not fps), with sharpening (some exists), so the frame
   rate stays steady.
8. **Streaming for big worlds** (L): 16 and 32 km worlds load and draw chunks near the camera and unload far ones, so memory stays
   flat regardless of world size.
9. **Mine** (S–M): mesh only dirty chunks in a worker, shrink the 128×48×128 volume per chunk storage, cache the slice textures.
10. **Fast Continue** (M): keep the GPU-ready buffers in the world file, so Continue is a read plus an upload (target under 2 s).

---

## Phase G: graphics at a professional level

1. **One art direction** (S to decide, then guides all G work): write a one-page style guide (palette, level of detail, how people,
   vehicles and buildings relate) with reference pictures. Today a detailed brass drill and Unimog stand next to box people.
2. **Colour pipeline** (M): physically based lighting units, a filmic tone mapper (AgX or ACES), exposure that adapts slowly
   (bright day, dark mine, night), a colour grade per time of day and weather. This single step makes everything look "finished".
3. **Anti-aliasing** (M): MSAA is off by default on phones. Add FXAA (cheap) and, on High, temporal anti-aliasing, which also smooths
   shimmering grass, rails and fences.
4. **Shadows** (M): cascaded shadow maps (sharp near, cheap far) and soft edges. Contact shadows or ambient occlusion (SSAO or baked
   per building) so objects sit on the ground.
5. **Sky and atmosphere** (M): a physically based sky and aerial perspective (distant hills turn blue), consistent with fog and clouds.
6. **People and animation** (L): one jointed person model with walk, sit, work and wave, used everywhere (passengers, crew, workers,
   the drill driver, rescue victims).
7. **Vegetation** (M): tree impostors far away (cheap and better looking than low-poly at distance), wind on all plants, grass that
   blends into the ground texture.
8. **Water** (M): finish the open items (shore seams, horizon), screen-space reflections near the camera, foam trails behind every boat.
9. **Effects** (M): one particle system with soft particles and lighting, used for steam, smoke, dust, sparks, spray and rain.
10. **Ground** (M): rock strata and scree on steep slopes, wet sand at the waterline, wheel tracks and paths worn by use.
11. **Mine** (M): proper wall textures (triplanar), dust in the air in the lamplight, the drill model polished to the picture.

---

## Phase U: interface and quality of life

1. **One design system** (M): every panel (stations, trains, store, village, mine, missions) uses the same component: header, close
   and back, tabs, the same buttons and spacing. One SVG icon set instead of emoji. A consistent type scale.
2. **Settings rework** (M): Quality (Low, Medium, High, Ultra, Auto from the benchmark), about 15 common options, and an Advanced
   drawer with a search box for the rest.
3. **Messages** (M): a notification centre with history; toasts only for short news; a goal or task bar for the current mission;
   tooltips on long-press.
4. **Onboarding** (M): a skippable first-time tutorial (lay track, station, train, grow a village, a mission), and short "how this
   works" cards the first time each feature is used (the track-health explanation is the model).
5. **Undo and confirmations** (M): undo for every build action (track has it; roads, stations and purchases do not); in-game
   confirmation dialogs instead of the 13 browser `confirm()` pop-ups.
6. **Saves** (S–M): autosave every few minutes plus on leaving, named save slots with a thumbnail and date, cloud-free export and import.
7. **Camera** (S–M): bookmarks, "follow" for any vehicle, a smooth train-follow camera (open item 48), double-tap to focus.
8. **Controls** (M): one shared control layout for every vehicle (open item 21); full controller and keyboard support everywhere,
   with a remapping screen; a list of shortcuts.
9. **Accessibility** (M): text size (exists), colour-blind safe colours for signals and ore, larger touch targets, reduce motion,
   subtitles for sounds that carry information.
10. **Languages** (M): all text moved into one table; a Dutch translation first, others later.
11. **Pause and time** (S): a clear pause, fast-forward that shows its speed, and a "what happened while away" summary.
12. **Performance HUD** (S): an optional overlay with fps, frame-time graph and the most expensive pass, for you and for bug reports.

---

## Phase R: release practice

1. **Versioned releases** (S): a release branch, a changelog written for players, release notes in the game ("What's new").
2. **Staging** (S): every build gets a preview link (GitHub Pages per branch) to try on the phone before it becomes the main version.
3. **Service worker updates** (S): the game tells you a new version is ready and updates on the next start, instead of silently
   mixing old and new files.
4. **Store packaging** (M, optional): Play Store through a Trusted Web Activity, Steam through Tauri or Electron, if you want them.

---

## Suggested order

1. **First four weeks: measure and secure.**
   - P1–P5 (the numbers).
   - Q1, Q5, Q7, Q8 (CI, save safety, error capture, tracker).
   - C1 (readable code).
   - P6: decide about porting with the numbers in hand.
2. **Then: make change safe.** Q2–Q4, Q6 and C2–C5.
3. **Then: speed** (the O-items P3 points at, in the order of measured gain): O1, O2, O3 and O10 are very likely, the rest as the
   numbers say.
4. **Then: look and feel.**
   - G1 and G2 first (biggest visible change for the effort), then G3, G4, G6 and G7.
   - U1–U5 alongside.
5. **Continuously**: every step ends with the benchmark compared with the last one, the visual and gameplay tests green, and the
   handoff updated.

## Questions before starting
1. Which devices can you test on (Pixel 9a and Steam Deck for sure; a low-end Android, an iPhone, a desktop GPU)?
2. Is a store release (Play Store, Steam) a goal, or is the browser the target? This decides how much of P6 and R4 matters.
3. Is a one-time reformat of all code (C1) fine with you? Every file changes once, but nothing changes in the game.
