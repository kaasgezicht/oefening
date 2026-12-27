# Trein — developer reference (read the part you need; CLAUDE.md has the rules)

## Commands, Linux container (cloud sessions)
A new container sets itself up: the SessionStart hook (`.claude/settings.json`) runs `tools/cloud-setup.sh` in the background
(apt for pictures, .NET 9, Godot 4.7.2 .NET in `~/trein-tc`, the models from the `game-latest` release's `game-assets.tar.gz`, C# build,
import; 5–10 min). Wait for `~/trein-tc/READY` (`~/trein-tc/FAILED` + `setup.log` if not), then `. ~/trein-tc/env.sh` (sets `$G`).
The model pack is from the last CI run (`game/assets-commit.txt`): after changing `art/` or the web models, rebuild those models here.
No benchmarks in the cloud (software GPU): `tools/bench.sh` runs on the Mac.
```
. ~/trein-tc/env.sh
cd game && dotnet build Trein.csproj 2>&1 | grep -E " error |Build succeeded" | sort -u
timeout 300 $G --headless -- --selftest 2>&1 | grep -E "^FAIL|SELFTEST"          # all (2–3 min); must print SELFTEST OK (same world every run: seed 39536)
timeout 60 $G --headless -- --selftest=plane,building 2>&1 | grep -E "^FAIL|SELFTEST"  # only the sections you touched (~5 s each; names: Want() in Main.Test.cs)
tools/check.sh [plane,building] [--preset=green …]   # the same with the build: failures and verdict only, exit code
tools/shot.sh <scene> <out.png> [yaw,pitch,dist|keep…] [--ui …]   # Linux picture at 1280×800: deletes the old one first, stops when the scene throws
timeout -k 5 115 $G --headless -- --size=8192 --seed=7 --shot=/tmp/x.png,keep,keep,keep --stalls[=drag,zoom,…] | grep ^stalls   # slowest frame per system on the bench flights (processor time, so it also counts here)
# a big world in real use (one at a time: 128 km takes some 3 GB): every time the main thread waits for land to be made is named; then the game it saved, opened again (the two "land state" lines must be the same)
timeout -k 5 280 $G --headless -- --preset=Vast --size=131072 --seed=7 --shot=/tmp/x.png,keep,keep,keep --land=play | grep '^land'   # then the same with --load=bigplay --land=again
tools/look.sh <png> [x,y,r]                        # small copy, or an enlarged part, to look at
$G --headless --import                                                         # after new/changed .glb
VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json timeout 500 xvfb-run -a -s "-screen 0 1280x720x24" $G \
  --rendering-driver vulkan --rendering-method mobile --resolution 1100x700 -- --uiscale=1.3 --build=<kind> --shot=<png>,<yaw|keep>,<pitch>,<dist>
# ultra lighting: --rendering-method forward_plus ... -- --quality=ultra (slow on the software GPU: run it in the background)
python3 art/build.py <model ...> --samples 16      # from the repo root; build only the models you changed
python3 art/trains.py [loco01 ...] [--count|--flicker|--check]   # rolling stock → game/trains (committed; four levels; --check: over the drawing)
```

## Mac (M1, the user's machine)
Installed: .NET 9 (`~/.dotnet`), Godot 4.7.2 .NET (`/Applications/Godot_mono.app`), export templates
(`~/Library/Application Support/Godot/export_templates/4.7.2.stable.mono`), JDK 17 (`brew openjdk@17`), Android SDK
(`/opt/homebrew/share/android-commandlinetools`: platform-tools, build-tools 35/36, android-35/36; set in the editor settings),
bpy 5.2.5 in `~/.local/trein-bpy` (Python 3.13), `gtimeout` (coreutils), node + playwright.
Models are not committed: bake `game/models` with `~/.local/trein-bpy/bin/python art/build.py --nopreview`; `game/webmodels`:
`node tools/export-models.js` (~1 min). macOS disks ignore case: web model files are case-safe (`farmHouse` → `farm+house.wm`, `WebModels.FileOf`).
```
G=/Applications/Godot_mono.app/Contents/MacOS/Godot; export DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH   # then the commands above, with gtimeout -k 5
tools/mac-play.sh [--report=reports/<dir>] [--load=<slot>]   # play with dev tools: F4 bar, F2 mark a problem → reports/<dir>, F3 sound chooser
                                                # (note.md, shot.png with a red ring, save.json, mark.json); --mark=<note> after --build makes one
curl -fsSL https://github.com/kaasgezicht/oefening/releases/download/game-latest/install.sh | bash   # Mac (~/Applications/Trein.app) and Deck (~/trein): the newest tested build, once; after that the
                                                # game updates itself (main menu, or Menu > More > Check for update): CI packs each build in parts (core/FilePack.cs), the game fetches what it has not got (core/Updater.cs)
tools/update-test.sh [<old> <new>]              # that button with two exported games and a server on this machine (Linux, export templates needed; with two folders 80 s, else 4 min); self-test `update`
tools/deck-build.sh [deck@<ip>]                 # Steam Deck build (game/build/linux, trein-deck.tar.gz); with an address: rsync + start
tools/bench.sh --busy --quick                   # first the busy game (--build=busy --measure: 40 trains, 60 km, grown villages): ms and garbage per system, standing still, 1x, 8x, flying, riding along
$G … -- --size=8192 --seed=7 --shot=/tmp/x.png,keep --views=<dir>[,village,harbour,station,forest,mountain,plane]   # six fixed views with waves and wind stopped, each with its triangles;
$G --headless … -- --preset=Vast --size=131072 --seed=7 --shot=/tmp/x.png,keep --land=numbers [--landmap=<dir>]   # only makes the land and measures it (steepness, hollows, streams, shores); shaded maps of the world and of 4 km round six places
$G --headless … (same) --land=regions --places=mountain:20640:88480,valley:12256:65696 [--landmap=<dir>]   # only the 2 km regions round those places: time, numbers, maps
$G --headless … (same) --land=shapes --landmap=<dir>   # the big shapes of six seeds, old and new: maps, islands, coasts, peaks, plains
# big worlds (32 km and more) are made in regions of 2 km; --oldland with any of these: the way before, to compare
# --covermap=<file>,x:z with --land=numbers: wetness, gravel, sand and forest round a place, side by side in grey
$G … -- --preset=Vast --size=8192 --seed=7 --shot=/tmp/x.png,keep --land=<dir>[,mountain|valley|plain|coast|river|lake,near|play|high]   # pictures of the same kinds of places in any world
                                                # python3 tools/views.py <before> <after> [sheet.png]: mean difference and 16 x 16 blocks that visibly differ (same names in the same order in both runs)
tools/bench.sh --stalls --quick                 # first the single slow frames on the bench flights: per system its slowest frame, the garbage collector's pauses, models waited for, how near plants and houses were missing
$G --headless -- --shot=x --build=journey --record=<file.wav>   # the train sounds of one journey as the game mixes them, with <file.wav>.txt: what sounded when
# menus: --shot=x.png,keep,keep,keep --sheets=<folder>,menu,vehicles,settings:speed,company:stats [--pad]   a picture of each in one run (names: Ui.Open; --pad: with the controller's ring); --sheet=<one name>
tools/bench-options.sh [secs]                   # what each choice of Settings > Speed saves (ms), both renderers, into bench/options-*.md; on the Deck ~/trein/bench-options.sh; ONLY=village,Shadows for a part
tools/bench.sh [--set] [--quick]                # benchmark at game speeds (8 + 128 km; --quick 8 km) vs bench/BASELINE.md; run after every feature
tools/bench.sh --quick --renderer=forward_plus --quality=ultra --opt=VolFog=false --name=nofog   # one lighting part; prints the lighting really used
tools/mac-run.sh [--selftest] [--no-install]    # C# build, import, (self-test), signed APK, install + start on the phone (on hold)
$G --rendering-method mobile --resolution 1100x700 -- --build=<kind> --shot=<png>,<yaw|keep>,<pitch>,<dist>  # real GPU: fast pictures
adb logcat -d 'godot:*' '*:S' | tail -40        # phone log (quote it in zsh)
~/.local/trein-bpy/bin/python tools/flicker.py <dir>   # after --build=<kind> --flicker=<dir> --shot=x.png: z-fight/speckle map per view
```
PIL: `~/.local/trein-bpy/bin/python -c "from PIL import Image ..."` (combined pictures). Mac log: `~/Library/Application Support/Godot/app_userdata/Trein/logs`;
Linux log: `~/.local/share/godot/app_userdata/Trein/logs/trein.log`.

## Scenarios (`--build=<kind>`)
pieces, draw, junction, signals, route, bridges, station, hillstation, grand, station-sheet (--view=light|train|sheet|name|pay|village; pay with --strip=<dir>: four pictures of it rising), trains-list (--view=list|money|note|messages), goals (--view=hud|page|reached), sub (--view=quay|sail|dive|window|free|cross|up|ping|pingtop|wreck|claw|rack|ship|hold|cut|loco|deepwreck|storm|chart|shop|lamps|lamps2|searchlight|map|vehicles --kind=wreckSail --find=chest --tab=store --t=1.3 --depth= --hour= --wx=storm --nolamps; with --size=8192 --seed=7; `cross` and `up` for --frames), map (--view=world|near|village|info; --size=131072 for the biggest world), under (--depth=10|60|130|220 --at=wreck|bridge|top|above --look=up|down --hour= --wx=storm; with --size=8192 --seed=7), webmodels, trains, village, people, water, sea, grass, wild,
harbour, lighthouse, whale, boat, plane, airstrip, beaver, heli, rescue, fire, farm (`--site=sawmill`).
Options: `--time=20.6` dusk, `--season=autumn|winter`, `--weather=rain|snow|storm|mist`.
CI (`.github/workflows/game.yml`): models → C# → APK → self-test → release `game-latest` on every push.

## Lessons in full (the one-line versions are in CLAUDE.md)
- The first station was 1.35 M triangles, then 270k raw: all the detail was geometry. The causes were in shared helpers, not the
  model: `box` beveled every edge in 3 steps (now 1 below 1 m, 2 above); `cyl` put rounded ends on 2 cm rods (none below
  r 0.08 now); `tube` ignored `verts` and made 16 sides × 12 rings per point (now `verts` sides, `res` rings); `tile_row` used 6
  strips per tile with 2-step bevels; the valance was hundreds of separate pieces (now one zigzag plate). Same model after: 67k.
- 22 Dec 2026, slow frames (P2): they showed up in a different system every run, because the garbage collector stops whoever is at work. Measure
  the garbage first (`--stalls`). Most of it came from one line: a lambda inside `Grid.Get` that captures its arguments makes an object on *every*
  call, also when the lambda is never used; keep such lambdas in a function of their own on hot paths. Models: throwing away the last standard
  material makes the renderer build its shader again for the next file (0.4 s each). And a check can pass for the wrong reason: take the fix out once and see it fail.
- 22 Dec 2026, fewer triangles (P3). Godot picks an automatic level by the distance to the FAR corner of a thing's box: beside a long or grouped thing it is too
  coarse; `core/Detail.cs` corrects that with `LodBias` (`Detail.Follow`; a crowd over the whole map: `Detail.Whole`). The renderer's own triangle count
  leaves out how many there are of a group with levels: compare only "counted" with "counted" (`CountTris`), never with the renderer's number. Never read a
  mesh back on a worker (it waits for the main thread, which may be waiting for the worker). Without a screen (self-test, CI) the window is 64 × 64, so what
  depends on pixels needs `win.Size` first; and the stand-in renderer breaks when two threads make a mesh at once (a model stays empty, once in twenty runs):
  work that makes meshes gets `Jobs.Run(…, meshes: true)`.
- 19 Dec 2026 session: a 9-item request (every read paid again on each step); full self-test on a random world as the only check
  (4 runs + a git-stash baseline to tell a bug from the world; now fixed seed + `--selftest=<sections>` with `needs`); benchmarks
  without a harness (stray headless game ignoring TERM, hangs on exit, zsh passing two options as one → half of ~10 runs of 5–15 min
  invalid; now bench.sh); a check written before understanding the 4 m ground cells (bilinear blending reaches ~1.5 cells) needed
  4 rewrites; full-size 2880×1800 screenshots and 200–400-char lines read whole.
- The self-test runs without a screen and does not compile shaders for drawing: after every shader change take a picture and grep its log for `SHADER ERROR` (a `return` in `light()` is refused, and the whole sea turned white).
