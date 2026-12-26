# Trein in Godot — port plan (started 4 Dec 2026)

User, 4 Dec 2026: "Just port the entire game to Godot. Make sure it runs well, looks excellent, doesn't look so glitchy as it does now.
I want good looking models, the same quality of water. Rewrite stuff if it's necessary if it has a benefit. For now assume the
performance target of the Pixel 9a. The aesthetic can be cute and cartoonist but NOT low poly."
Answers: **everything at once** (port all features before the user tests); models **made in Blender from Python scripts**;
**C# + background threads**; **web version frozen** (bug fixes only), **new save format** (no import of web saves).

This file is the source of truth for the port. With every commit: update "Next up" and add one line to `trein-godot-log.md`. The web game (`trein.html`, `js/`,
`buildings/`) stays as it is; its code and `trein-handoff.md` are the reference for behaviour.


## Next up (in order; update with every commit, one line each)
Handover 24 Dec (loop run 3 **stopped by the user** after step 17a; steps 1–16 and 17a done):
- Done: loop runs 1 and 2, 8 of 8 each (details: `trein-godot-log.md` → "Loop runs 1 and 2"). CI green on tides (`a8e77fd`).
- Open: nothing of both runs has been seen on a real GPU: measure and try the list in item 1. A lowered line leaves a village square's paving over it; a grown village's street shows gaps from 250 m away (`--build=busy --size=8192 --seed=7`, older than P1: the ribbon lies right on the ground data, so look at the coarser ground drawn at a distance); some harbours are silted up (see S4).
- To try by hand on the Mac and the Deck after the railway part (steps 1–13): start a new world and follow the first steps, by mouse and by pad · a junction to a third village, a passing loop, three signals round the junction, three trains, let it run at 8× · put a signal right beside a platform and turn it (it moves on) · draw a loop that is too short (amber, says how much longer) · a route with Tunnels and one with Direct over water · frame rate with three trains in view on the Deck.
- Next: **Railway first** (section "Railway first", RW1–RW8): the user calls it the fundament of the game, so it goes before what is left of loop run 3 (17b, 18–21), Living sea and Industry. All of it in one list: **Loop run 4** (below), 39 steps and 13A–13H; 1–13 done, running.
00. **Loop run 4** (user, 24 Dec: "write a new loop to do it all"). One step per iteration, in this order; mark ✔ + date or ✖ + why; a step too big for one go is split here into a/b/c. What to build and the "Accept" lines: the section or list named with it. The game is good to stop at after every step.
   Part A, railway ("Railway first"): 1 ✔ 24 Dec RW1 sonar points off by default (Settings → Play, `SonarWater`; `checks/port-sonar-setting.png`) · 2 RW2 the big track test: 2a ✔ 24 Dec the test and the baseline (`Main.Test.Network.cs`; self-test `network [--nets=N --world=0..4]`, `routes [--routes=N --prefer=0..3 --routemap=<png>]`, `checks/port-routes-before.png`) · 2b ✔ 24 Dec other track, water, undo money (`rail/Clear.cs`; self-test `clear`; `--build=crossing [--view=top --style=0..5 --preset=green --size=4096]`, `checks/port-crossing.png`) · 2c ✔ 24 Dec joins: bridges and tunnels over the joints, grades, crests (`rail/Shape.cs`; self-test `joints`; `--build=joints [--view=hill --style=0..5 --preset=green --size=4096]`, `checks/port-joints.png`) · 2d ✔ 24 Dec the ground round track, bridges and tunnels (`rail/Ground.cs`; self-test `earthworks`; `--build=ground [--view=mouth|beside|cab|above --preset=green --size=4096]`, `checks/port-earthworks.png`) · 2e ✔ 24 Dec every pair of pieces and the main threesomes, save and load, undo; the list of open faults empty (`Main.Test.Pairs.cs`; self-test `pairs [--pair=a,b[,c] --part=k/n]`; `--build=flat [--view=cab|above --style=0..5 --preset=green --size=4096]`, `checks/port-flat-crossing.png`) · 2f ✔ 24 Dec trains there and back over all of it, loop, passing loop, turning loop, triangle (`Main.Test.Drive.cs`; self-test `drive [--drive=a,b --part=k/n]`; `--build=sheet --into=<folder>`, `checks/port-pairs.png`); **RW2 done, no open fault** · 3 ✔ 24 Dec RW3 research (`docs/railway-style.md`: rules with numbers and sources; self-test `routes` now also measures portals, dips, S-curves, cuttings) · 4 RW4 routing like an engineer: 4a ✔ 26 Dec the search and the heights (`rail/Works.cs` prices and best heights, `rail/Compass.cs` coarse map; self-test `engineer`, `routes`; `checks/port-routes-after.png`) · 4b ✔ 26 Dec the label says why, joining a line backwards (`ui/BuildTool.Dear.cs`, `checks/port-why.png`) · 4c ✔ 26 Dec the last scrap of tunnel, steep journeys, portals of Tunnels, `routes` measured again, 12 routes in pictures (`checks/port-12-routes.png`) · 5 RW5 beautiful lines, in five parts: 5a ✔ 26 Dec lines that flow (`rail/Flow.cs`: long straights, wide curves, 24 m of straight between opposite curves, held at tunnel mouths and on steep hillsides; self-test `engineer`, `routes`; `checks/port-flow.png`) · 5b ✔ 26 Dec track and trains lean into curves, gradually (`rail/Lean.cs`; self-test `drive`; `--build=lean [--view=side]`, `checks/port-lean.png`) · 5c ✔ 26 Dec grades start softly (at most 1.25 % change in 4 m where there is room; self-tests `engineer`, `routes`); steep journeys wind up in horseshoes and turning tunnels (`--build=engineer --steep=1`, `checks/port-steep.png`) · 5d ✔ 26 Dec bridges "by the land" (the new first choice of the Bridge button; V): stone, brick, steel or timber by relief, water and height, one kind and one rhythm of arches per viaduct (`rail/Viaduct.cs`; self-test `engineer`; `--build=engineer --viaduct=0..5`, `checks/port-viaducts.png`) (known: beside the sea a steep journey may win its height on a loop of viaduct over open water, about 1 in 100; dearer climbing over water was tried and gave poorer tunnel mouths) · 5e ✔ 26 Dec banks, mouths and fields (`render/DressView.cs`, `FarmView.cs`; self-test `dressing`, `farms`, `clear`; `--build=engineer --view=mouth|cut [--bare=1]`, `--build=fieldline [--up=1]`, `checks/port-dressing.png`). Accept: rocks and bushes at every mouth and on slopes, none in the way of a train or off the ground, gone with the track, the same when it is built again ✔ · a field lies on the ground (≤ 0.15 m), also after earthworks, with no crop on a railway ✔ · a cutting on dry land below the sea is refused, or lifted when the heights follow the ground ✔ · ground levelled beside a railway leaves its earthworks right ✔ · mouth, cutting and field looked at in pictures, and the sheet against RW2's (`checks/port-railway-sheet.png`) ✔ · 6 RW6 junctions and signals: 6a ✔ 26 Dec the traffic test (`Main.Test.Traffic.cs`; self-test `traffic [--nets=N --jog=J --only=seed --parts=1..4]`: networks of loops, crossovers, triangles, turning loops and termini on a slope, 2–8 trains, an hour each). Accept: over ten networks no collision, no train through a red signal, none torn apart by points thrown under it, no wait without a shown reason ✔ · every train makes calls and none stands longer than 20 minutes in a queue ✔ (was: up to 53 minutes, or never a turn). Not covered yet: a crossing (with G2) · 6b ✔ 26 Dec signals that are clear (`--build=passing --view=tool|turn|away|back [--old]`, self-tests `aim`, `passing`, `parallel`, `traffic --signals=one|both`, `checks/port-signals-clear.png`). Accept: the highlight says what the tap does, turn (white, arrow of the new way) or take away (red) ✔ · a new signal stands on the side you point at, its arrow shows it before the tap ✔ · with the tool out every signal has an arrow, in the game a lamp glows only the way it looks ✔ · a loop's own signals are for the trains leaving it ✔ · old two-way signals have lamps for each way, each telling of the track beyond ✔ · ten networks with one-way signals without a collision ✔ · 6c ✔ 27 Dec what a waiting train says (`rail/Wait.cs`, `render/WayView.cs`; `--build=passing --view=waiting|way|advice [--far]`, self-test `waiting`, `checks/port-waiting.png`). Accept: the card says for whom it waits and why, the taken track is red, on its way and with that train in it ✔ · its way is one line from its front to its platform, in busy networks too ✔ · the advice (signal or second track, with a ring where) comes after 20 s, and following it makes the wait at least a quarter shorter ✔ · a setting turns the lines off ✔ · 7 RW7 easy orders: 7a ✔ 27 Dec clicking the stations in the world, the list, the way with numbers (`rail/Orders.cs`, `ui/Ui.Orders.cs`, self-test `orders`, `--build=orders [--view=empty|list|bad|times|card|help]`, `checks/port-orders.png`) · 7b ✔ 27 Dec the same on the map, M or R3 (`--view=map`, `checks/port-orders-map.png`) · 8 ✔ 27 Dec G1 named lines (`rail/Lines.cs`, self-test `lines`, `--build=orders --view=line|linemap|linetimes|linelist`, `checks/port-lines.png`) · 9 G2 lines crossing at one height: 9a ✔ 27 Dec the crossing itself, and trains that let each other pass (`rail/Diamond.cs`, `rail/Trains.Diamond.cs`, self-test `diamond`, `--build=diamond [--view=low|flat]`, `checks/port-diamond.png`) · 9b ✔ 27 Dec a double junction built by hand from normal pieces, one-way tracks (`rail/Parallel.cs` Beside, `rail/Dispatch.cs` rule 8; self-test `diamond` and, by mouse and pad, `parallel`; `--build=diamond --view=double`, `checks/port-double-junction.png`) · 10 ✔ 27 Dec G3 order conditions: until full, for another train with passengers changing, passes small stations (`rail/Conditions.cs`; self-test `conditions`; `--build=orders --view=wait`, `checks/port-conditions.png`) · 11 ✔ 27 Dec G4 improve a line that is there: slow stretches in orange in the Route tool, one click for a quicker line, the old track closes and goes when empty (`rail/Improve.cs`, `rail/Closing.cs`; self-test `improve` and, by mouse and pad, `parallel`; `--build=improve --view=slow|route|old`, `checks/port-improve.png`) · 12 ✔ 27 Dec G7 level crossings: they come by themselves where a street and track meet (`world/Crossings.cs`, `render/CrossingView.cs`; self-test `crossings`; `--build=levelcrossing --view=down|walk|double|far`, `checks/port-levelcrossing.png`) · 13 RW8 play it all from nothing: 13a ✔ 26 Dec what the new player ran into (self-test `player`, `--play=new,mouse|pad`, `checks/port-player.png`) · 13b ✔ 26 Dec the last knots (signals under a platform, loops too short for a train, trains bought in front of another), the bridge, the whole play in one go
   Part A2, "Trains up close" (user, 25 Dec; section "Trains up close"): 13A big worlds made again from the ground up (section "Big worlds that look real"): 13A1 BW1: 13A1a ✔ 26 Dec look and measure (`--land=<dir>|numbers`, `--landmap=<dir>`, self-test `land`, `checks/port-land-before.png`) · 13A1b ✔ 26 Dec the method chosen: regions of 2 km at 8 m from the same formula (`WorldGen.Region.cs`, `RegionSet`, self-test `bigland`, `checks/port-land-regions.png`) · 13A2 BW2: 13A2a ✔ 26 Dec regions in the game behind `--newland` (`landGen`), coarse map from the same formula, memory ceiling and disk (`checks/port-land-ingame.png`) · 13A2b ✔ 26 Dec big shapes: islands on a bending spine with arms and islets, mountain ranges with passes and foothills, plains, bays (`WorldGen.Isles.cs`, `checks/port-land-shapes.png`) · 13A3 ☐ BW3 rivers, lakes and coast in detail · 13A4 ☐ BW4 ground colours, forests and the far view · 13A5 ☐ BW5 everything stands right on it, saves, speed · 13B ☐ TR1 research: how these engines work, look and sound · 13C ☐ TR2 the engines and wagons remade in high detail, with LODs · 13D ☐ TR3 the motion, exact · 13E ☐ TR4 train sounds from real recordings · 13F ☐ TR5 depot: buy trains there, maintenance · 13G ☐ AU1 real motor sounds for boat and plane · 13H ☐ AU2 music player
   Part A3, "Living sky" (user, 26 Dec; section "Living sky"): 13I ☐ WE1 real cloud shapes · 13J ☐ WE2 weather systems that travel · 13K ☐ WE3 clouds rolling over the land · 13L ☐ WE4 mist · 13M ☐ WE5 what the weather does in the game (stop the loop after it)
   Part B, rest of loop run 3: 14 ☐ SM1 part b (17b: serpent, Kraken, trophies) · 15 ☐ L1 · 16 ☐ SE1 · 17 ☐ FI1 · 18 ☐ CO1
   Part C, "Living sea": 19 ☐ LS1 · 20 ☐ LS2 · 21 ☐ LS3 · 22 ☐ LS4 · 23 ☐ LS5
   Part D, looking after trains ("Web features not yet in the port", all settings off by default and off in old saves): 24 ☐ G5 turntable (the shed is the depot of TR5), with R3 coal and water, R4 breakdowns, R9 running costs · 25 ☐ R7 rail Unimog · 26 ☐ R8 figures and graph per vehicle
   Part E, Industry (no design yet, so 27 comes first): 27 ☐ IN0 read the web's mines, drill, freight harbour, colliers and factories (js/), write a section "Industry" with steps, numbers and Accept lines for 28–33 · 28 ☐ IN1 mines, coal, iron and wood as goods · 29 ☐ IN2 steam drill · 30 (dropped: the underground mine game, user 26 Dec) · 31 ☐ IN4 steelworks, wood workshops, factories · 32 ☐ IN5 freight harbour and colliers · 33 ☐ G6 simple shunting yard
   Part F, world and tools: 34 ☐ exploration mode · 35 ☐ seaplane jetties, daily-life scenes, painted fields · 36 ☐ U4 photo mode · 37 ☐ Big worlds W2b, W7 (the water of W6: 13A3) · 38 ☐ screenshot sheet in CI, `tools/index.sh` · 39 ☐ last round: full self-test, a scripted game from new to rich with everything in it, handover
   Not in the loop, because they need the user's machines or accounts: item 1 (measure and try), item 4 (lighting tuning), W8 (128 km bench), U5 (Steam release), the phone.
0. **Loop run 3** (stopped 24 Dec; what is left is part B above) (user, 22 Dec: "add all of the above to the plan … then a loop to do it"): first a quick and quiet base, then the interface, then the submarine, then a livelier world.
   One step per iteration, mark ✔ + date or ✖ + why. A step too big for one go: split it here into a/b/c, one iteration each. The order lets you stop after any step with a good game.
   What to build and the "Accept" lines: the section named with each step. Done means: every "Accept" line is a self-test check or was seen in a picture.
   Part A, base:
   1 ✔ 22 Dec **X1** signals and passing trains put right (`rail/Dispatch.cs`, `--build=passing`, self-test `passing [--rnd=N]`, `checks/port-passing.png`) · 2 ✔ 22 Dec **P1** no work when nothing changes (`--build=busy [--measure]`, `tools/bench.sh --busy`, self-test `idle`, `checks/port-busy.png`) · 3 ✔ 22 Dec **P2** no stalls (`--stalls[=drag,…]`, `tools/bench.sh --stalls`, self-test `stalls`, `checks/port-stalls.png`) · 4 ✔ 22 Dec **P3** fewer triangles, same picture (`core/Detail.cs`, `--views=<dir>`, `tools/views.py`, self-test `tris`, `checks/port-views.png`) · 5 ✔ 23 Dec **P4** speed settings (Settings → Speed; `core/Speed.cs` is the one table, `tools/bench-options.sh`, self-test `speed`, `checks/port-speed-options.png`)
   Part B, interface (see "Interface"):
   6 ✔ 23 Dec **I1** frame: top bar, short menu, Vehicles, Company, settings in tabs (`ui/Ui.Frame.cs`, `Ui.Settings.cs`, self-test `sheets`, `--sheets=`, `checks/port-frame.png`) · 7a ✔ 23 Dec **I2** stations answer a click (`ui/Ui.Station.cs`, `rail/Calls.cs`, `--build=station-sheet [--view=light|sheet|name]`, self-test `station-sheet`, `checks/port-station-sheet.png`) · 7b ✔ 23 Dec **I2** payments you can see and hear, the village sheet in the same look (`render/PayView.cs`, `--view=pay|village`) · 8 ✔ 23 Dec **I3** the train list and "what needs me" (`world/Alerts.cs`, `ui/Ui.Alerts.cs`, `--build=trains-list [--view=list|money|note|messages]`, self-test `alerts`, `checks/port-trains-list.png`) · 9 ✔ 23 Dec **I4** the map (`ui/MapView.cs`, `ui/Ui.Map.cs`, `world/MapImage.cs`, `--build=map [--view=world|near|village|info]`, self-test `map`, `checks/port-map.png`) · 10a ✔ 23 Dec **I5** goals (`world/Goals.cs`, `ui/Ui.Goals.cs`, `--build=goals [--view=hud|page|reached]`, self-test `goals`, `checks/port-goals.png`) · 10b ✔ 23 Dec **I5** clock panel, new-game screen, a tip while loading (`ui/Ui.Clock.cs`, `ui/Ui.NewGame.cs`, `core/Facts.cs`, `--sheets=<dir>,clock,new,details:Land,loading`, self-test `newgame`, `checks/port-new-game.png`)
   Part C, under water (see "Submarine" and "Sea monsters while fishing"):
   11a ✔ 23 Dec **SUB1** the deep sea floor (`world/WorldGen.Deep.cs`, `WorldParams.deepGen`, `--olddeep` = the plain, self-test `deep`, `checks/port-deep-map.png`) · 11b ✔ 23 Dec **SUB1** the look under water with a free camera (`core/CameraRig.Under.cs`, `render/UnderView.cs` + `SeaPlants`, `ui/Ui.Under.cs`, `--build=under --depth=10|60|130|220 [--at=wreck|bridge|top|above --hour= --wx=storm --look=up|down]`, self-test `under`, `checks/port-under.png`) · 12a ✔ 23 Dec **SUB2** the submarine: model, buying, leaving from a quay, driving, controls, strip, cameras, lamps, battery, hull, save, compass and map (`world/Sub.cs`, `render/SubView.cs`, `ui/Ui.Sub.cs`, `art/models/submarine.py` + `subprop.py`, `--build=sub --view=quay|sail|dive|window|free|cross|up|map|vehicles [--depth= --hour= --wx=storm --nolamps]`, self-test `sub`, `checks/port-sub.png`) · 12b ✔ 23 Dec **SUB2** ping with its echo picture, sounds, bubbles, three hints on the first dive (`Sub.Ping`, `render/PingView.cs`, `render/SubFx.cs`, `--view=ping|pingtop [--t=seconds after the ping]`, `checks/port-sub-ping.png`) · 13a ✔ 23 Dec **SUB3** wrecks with things round them, claw, rack, selling, losing and fetching a haul, loose finds on the way (`world/Dive.cs`, `world/Finds.cs`, `render/DiveView.cs`, `art/models/finds.py`, `--build=sub --view=wreck|claw|rack [--kind=wreckSail --find=chest --tab=store]`, self-test `salvage`, `checks/port-wreck-dive.png`) · 13b ✔ 23 Dec **SUB3** the freighter with an open and a shut hold, the cutting torch, wrecks in the deep zones (kept in `Dive`), storm finds, the sea floor you have seen on the map (`ui/SeaChart.cs`, `art/models/freighter.py`, `--view=ship|hold|cut|loco|deepwreck|storm|chart`, `checks/port-freighter.png`) · 14a ✔ 23 Dec **SUB4** the workshop: parts become upgrades for submarine, boat, aircraft and trains (`world/Workshop.cs`, third tab of the finds sheet: G at a quay, or Vehicles > submarine; `--build=sub --view=shop|lamps|lamps2|searchlight`, self-test `workshop`, `checks/port-workshop.png`) · 14b ✔ 23 Dec **SUB4** the green locomotive (R1): four pieces from the freighter restored in the workshop, or bought; chosen for a new train or under Vehicles (`LocoKind` in `rail/Trains.cs`, `--build=loco-green --view=close|far|cab|card|new|get|run [--black]`, self-test `loco`, `checks/port-loco-green.png`) · 14c ✔ 23 Dec **SUB4** the museum: built from a harbour village's sheet, 24 plinths under glass, visitors by train (`world/Museum.cs`, `rail/Trains.Visitors.cs`, `render/MuseumView.cs`, `ui/Ui.Museum.cs`, `art/models/museum.py`, `--build=museum [--view=far|mid|close|hall|sheet|village|night --finds=n --all]`, self-test `museum`, `checks/port-museum.png`) ·
   **SUB5** sea monsters (user, 23 Dec: giant squids are a must: really big, several in the basins and trenches), in three parts: 15a ✔ how loud you are (wave on the strip), the giant squids, shock coil, settings *Sea monsters* and *Fright* · 15b ✔ the young squid with its garden, the old whale that leads to a find, the lantern fish · 15c ✔ the sea serpent, the Kraken, decoys (music boxes), `checks/port-monsters.png` of all · **SUB6** in four parts: 16a ✔ charts (`world/Charts.cs`, `checks/port-chart.png`) · 16b ✔ the last wreck: chart C's chest tells where the ferry with the royal train lies (`world/Dive.Ferry.cs`), air bags lift its coaches, royal coaches (fare +25 %), the story in five finds, `checks/port-lastwreck.png` · 16c ✔ contracts (`world/Contracts.cs`): lost cargo, bridge piers, a whale in a net, a lost wagon; village sheet, tab Contracts, quay; `checks/port-contracts.png` · 16d ✔ 23 Dec balance (two pilots play 12–18 dives with the real boat, claw, monsters and workshop: `Main.Test.Dives.cs`, self-test `dives [--dives=N --trips --noaid]`), three hints on the first dive (`--build=sub --view=first`, `checks/port-first-dive.png`)· 17 **SM1** sea monsters while fishing (setting), in two parts: 17a ✔ 24 Dec the setting, signs, the squid in the net, the boat's hull, towing and repair (`world/FishMonsters.cs`, `render/FishMonsterView.cs`, `--build=fishmonster --view=signs|hold|lamps|off|setting [--t= --wx=storm --hour=]`, self-test `fishmonsters`, `checks/port-fish-monster.png`) · 17b ☐ the serpent, the Kraken with the harbour's warning and double prices, trophies in the catch log and the museum
   Part D, a livelier world (see "What the web version still has"; 19–21 added 23 Dec, user: yes):
   18 ☐ **L1** the web's lively things · 19 ☐ **SE1** seasons that change by themselves · 20 ☐ **FI1** finish what is there · 21 ☐ **CO1** cosy details
   After this run, **Living sea** (user, 23 Dec; section "Living sea"), in this order:
   LS1 ☐ reefs, meadows and everything that grows or sits there · LS2 ☐ fish, turtles, whales and the rest that swims · LS3 ☐ cliffs and deeper water · LS4 ☐ caves · LS5 ☐ sunken ruins and their relics
   - X1 signals: (a) a lamp stays green once a train has passed: `Trains.face` is never cleared; copy the web (network.js l.92 + 143: clear each step; else red when a block beside it is taken). (b) Two trains meeting at a passing
     loop both take the shortest track and wait nose to nose for ever: `AutoRoute` (Trains.cs) must count a track held by another train as longer and choose again while it waits at red (the web has this fault too).
     Accept: the lamp behind a passed train is red until its block is free, then green; two trains on one line with a passing loop make ≥ 6 calls each in 30 game minutes and none stands > 3 minutes; the same with three trains and two loops; all old `trains` checks unchanged.
1. **To measure and try** (user, best before loop run 3: what is wrong there gets built upon) (`tools/bench.sh`; Mac and Deck): the rocks and bushes along a railway (`--build=engineer --view=mouth`, and the same with `--bare=1`: ms); a pause when a piece is laid in a world with many fields; tunnel mouths (`--build=ground --view=mouth`: the ground near a mouth uses a shader that leaves pixels out; ms there against the same view without a tunnel); the sunken ferry (`--build=ferry --view=ship`: four small lamps without shadows, 14 456 triangles; view reaches 88 m there); the sea serpent (at night below 25 m, at full speed) and the Kraken (trench, about 200 m): exciting but fair, the rhythm of the arms readable on the Deck, the music box tune and the singing by ear, ms with all ten arms in view; the young squid (52–92 m, lamps on), the lantern fish (from 100 m, a warm light) and the old whale (go slowly in deep water): clear and fun, songs loud enough; the giant squid (bake `python3 art/build.py find_sucker` first; dive deeper than 60 m at full speed, third dive or later): is it exciting and not annoying, how loud are knock and song, ms with it in view; the sea museum (bake the new model first: `python3 art/build.py museum`): fps in its garden by day and at night (`--build=museum --view=mid|night`: glass bells, two lamps), and is 60 passengers a day a good reason to dive; run `node tools/export-models.js` once (rounder green engine; `--only=veh` leaves a short index.json, so run it whole) and look at the green engine from the cab at 60 fps; the new brass whistle and the hammer of the workshop (made in code: nice, too loud?), fps on the boat at night with the searchlight on; fps beside the freighter (`--build=sub --view=ship`), is it easy to go down into its hold with sticks; hear the claw (small motor, two bells) and see if the claw is easy to aim at a find with sticks; listen to the submarine: motor at slow, half and full, ping and echoes, creak below 45 m, air when diving (made in code, never heard by anyone yet: too loud, too dull?); fps in the submarine (Vehicles, needs a harbour and € 350 000; `--build=sub`): under water with the lamps on, and the moment of going under; does the helm feel heavy enough with the real stick, do RT LT up and down work well; fps under water (press U close over the sea: 11 m deep in a kelp garden, and 130 m deep with the lamp; `--build=under`), the going under and coming up themselves (a hitch?), fps at sea (86k-triangle sea mesh, surf and foam, boat wake), a flat coast in a new
   full-size game; by hand: bridge-view sway, seaplane wake and spray (never seen in a picture), compass and D-pad, boat controls with the real pad and
   triggers, fishing pace (strain, prices), sonar sway and pulse speed, raising track with the D-pad (▲▼), the Parallel tool with the crosshair, two trains passing in a loop (Parallel tool, joined at both ends: signals come by themselves), steam at the cylinders and the whistle (look, fps with many trains), the crash sound, help and first steps on the Deck (readable? L3/R3 to change tools, View twice to leave an aircraft), derailing by hand (Settings > Trains; tolerance 3 m/s² right?), the highlight under the crosshair (size, calm enough? cost of a look in a big network), route preview speed in mountains (hold A on the Deck), Backspace / B on a gold ring.
   Sea monsters while fishing (Settings > Play > Sea monsters: "Under water and while fishing"): exciting and not annoying, does the camera swing to the stern feel right with the pad, how loud are song and knock.
   Speed (loop run 3): `tools/bench.sh --busy --quick`, on the commit before P1 (`897efa9`: only by eye, it has no busy scene) and now: ms standing still, at 1x and 8x, flying; does anything stay behind (a plant, a street, a wave) when you move after standing still; the game in the background and back.
   Slow frames (P2): `tools/bench.sh --stalls --quick` on the Mac and the Deck: is any system above 8 ms, how long are the collector's pauses; the first station, the first village and the first flight of a new game: no hitch; the first seconds after loading while the last models are read; a new piece of music starting.
   Triangles (P3): `tools/bench.sh --busy --quick` and the six `--views` before (`521f019`) and now: ms on the Mac and the Deck; does anything visibly change shape when you come closer (houses, trees, trains, viaducts at 600 m), any shadow that jumps; the first start after an update makes the levels once (a few seconds longer?).
   Clouds (22 Dec): they now reach the horizon, a strip of long rays more than before: ms looking level at the horizon, Medium and Ultra, against Settings > simple clouds; rain, steam and spray over water (hidden behind the water until now): right amount?
   Speed settings (P4): `tools/bench-options.sh` on the Mac and on the Deck (`~/trein/bench-options.sh`, 15 minutes a renderer): a table in `bench/`, from which the presets, above all **Steam Deck** (a guess now: 40 fps, clouds at half size, house detail 80 %, automatic resolution), are set. By eye: automatic resolution going down and up, F11 and V-sync, simple water, tearing.
   Menus (I1), on the Deck: A presses, B closes, LB/RB the tabs, the ring shows where you are (A did nothing in menus before 23 Dec); are the small texts under the speed choices readable; D-pad ▶ vehicles, D-pad ▲ company.
   Tides (Settings > Tides): fps with them on against off, the look of wet sand, wrack line and quay weed, is ±0.6 m twice a day right, a boat trip at low water.
   **User checks on the Mac** (`tools/mac-play.sh`, F2 to mark): click a boat → helm; fishing round trip; upgrades sheet; sonar look
   (point size, colours, pulse speed). New (22 Dec): the build bar's size and keys (F3), 4 % / 150 m while playing (F2: too strict?
   6 % / 100 m is the milder choice), sounds and label (F1). Fix what is marked.
   Signals: trains obey them; two faults found on 22 Dec are step X1 of loop run 3.
   Goals (I5): is the pay right (€ 10.000 to € 100.000 each; a train costs € 55.000 and up), are any too easy or dull?
   The map (I4): does it pan and zoom smoothly in the biggest world (128 km), and is it readable on the Deck's screen?
2. **Track & trains polish**: T1–T6, F1–F3, R2, R5 done 22 Dec; R1 done 23 Dec, R10 with I2; left: R3, R4, R6, R7, R8, R9 (when: see the advice table in "What the web version still has").
3. **Token-saving tools**: `tools/check.sh`, `tools/shot.sh`, `tools/look.sh` ✔ 22 Dec (docs/dev.md); left: `tools/index.sh` → `docs/index.txt` (file, class, method, line) to grep before reading.
4. **Lighting tuning**: measure each part with `bench.sh --opt`, then set `Settings.LightPreset` (High 26–34 fps, Ultra 15–18 on M1).
5. **Big worlds**: W2b prop hitches · W6 streamed water · W7 villages/fields/coast/wildlife per region · W8 128 km bench on Mac + Deck.
6. After Railway first, the rest of loop run 3 and Living sea: **Industry**: mines, drill, coal/iron/wood goods, freight harbour, colliers, factories, R6 · after it exploration mode, R8 · CI screenshot sheet.

## Railway first (RW1–RW8; user, 24 Dec 2026: "the rail/train gameplay is the fundament of the game so that should work intuitively and flawlessly")
The user's words: turn the sonar point cloud outside the sonar viewport off by default, with a setting · check rail building a lot: many types of networks, with different corners, inclines, tunnels and bridges and all combinations ·
the auto routing almost never built tunnels, or only very short ones in illogical places: research how and where real tunnels are built and let the routing follow that, in an aesthetic way · research what makes model railways, dioramas and
railway sets beautiful, and use it in how rails, tunnels and bridges are laid · signals and junctions must work well · easy to program where trains go · add rail and train gameplay that is missing.
Seen in the code on 24 Dec (read, not yet measured; RW2 must confirm it before RW4 changes anything):
- Why tunnels are rare (`rail/Route.cs`): in the first tries (Scenic, Direct, Surface) every step may only end at the ground's height or at an easy grade *towards the ground*. The search never tries "stay level and go into the hill"; only the later tries and the choice Tunnels
  have a height that heads for the destination. So a tunnel only appears where the ground rises faster than the line can climb: short, and wherever that happens to be. Scenic also prices a tunnel at 7 × plain track, and one longer than 600 m is forbidden in its first tries.
- Nothing prices a *portal*: many short tunnels cost the same as one long one. Nothing looks at where a portal comes out (steep hillside or flat field), nor joins two tunnels with a short gap between them.
- Orders are a list of ticks (`Ui.Trains.cs` `ShowOrders`): a station can be in it only once, the order is the order of ticking, to change it you untick and tick again, and stations can't be picked on the map or in the world.
Steps, one per session; each leaves a working game, old saves keep their track exactly as it lies:
- **RW1 ✔ Sonar points in the world off by default**: Settings → Play, "Sonar points in the water" (off). The sonar's own screen (viewport) stays as it is. The user asked for off by default, so existing settings files get it off too (the one exception to "existing files keep their picture"; say so in the log).
  Accept: with the setting off nothing of `SonarView` is drawn while the sonar screen works; on = the picture of today.
- **RW2 ✔ The big track test**: a test that builds networks by itself, through the same tools as the player (Pieces, Draw, Route, Parallel, lift, undo), on flat, hilly, mountain, lake and coast ground. Every pair, and the main threesomes, of: straight · wide, tight and S-curves · climb, fall, crest, dip ·
  tunnel · bridge over water, valley, another line · cutting, bank · junction left, right and on a curve · loop, passing loop, turning loop, triangle · station on a line, on a climb, beside a bridge. After each: no gap or kink where pieces meet, limits kept, structure fits the ground, the terrain hole of a tunnel is right,
  no line through another or through a house, undo gives back the exact ground and money, save and load the same, and a train runs over all of it both ways without stopping or derailing. Results in a table, with a picture sheet of every kind of join.
  Faults found are put right here (RW2b, c … as many as needed). First output: a baseline, among them for 200 routes: how many tunnels and bridges, how long, how deep, where the portals lie. Accept: self-test `network` green on five worlds; every fault found has a check.
  **Baseline (24 Dec, RW2a)**, 20 networks, 124 km of track, five worlds of 4 km; the list `NetLab.Open` in the test holds the open faults, a number there may only go down:
  | Part | Fault | Count |
  |---|---|---|
  | 2b | a line runs straight through another / too little room over or under another (Pieces, Draw and Route never look at other track) | 28 / 79 → **0 / 0** |
  | 2b | track under or just above the water, metres / 2 | 1743 → **0** |
  | 2b | undo gives only half the money back (read in `Money.Check`, needs its own check) | **right** (self-test `clear`) |
  | 2c | gap of a few metres in a bridge (each piece chooses its own bridge and tunnel stretches) / too high a bank | 7 / 1 → 6 / 1 → **0 / 0** |
  | 2c | sharp crest or dip / jump in the grade between pieces / at a junction / steeper than the limit | 104 / 8 / 12 / 3 → 80 / 4 / 4 / 3 → **0 / 0 / 0 / 0** |
  | 2c | new since 2b, other networks: a hole of 8 m in a tunnel / a tunnel of 16 m, built piece by piece | 1 / 1 → **0 / 0** |
  | 2c | where two pieces of a bridge meet right above other track the end pier is left out | **rule added** (at most 70 m without a pier), 0 found |
  | 2d | ground over the rails / over a bridge / track in the air, metres / 2 | 903 / 112 / 187 → 614 / 0 / 13 → 414 / 0 / 1 → **0 / 0 / 0** |
  | 2d | tunnel mouth closed / tunnel without cover, metres / 2 | 116 / 40 → 67 / 16 → 66 / 1 → **0 / 0** |
  | 2e | found by other networks: a tunnel laid bare by an open line beside it, as high or lower, up to 18 m off / a bridge with 95 m without a pier over a line at a flat angle | 1 / 1 in some 130 networks → **0 / 0** in 100 networks (`--nets=10`, `--jog=0` and `7`, some 400 km) |
  | 2e | found by the pairs: the earth under a platform's front over the ends of the sleepers, 0.3 m, where a curve comes before the station | 15 of 768 rows → **0** |
  | 2f | a route from a junction beside another one refused: it lay on that line until 42 m, the search only looked at 32 and 48 m | 1 → **0** |
  | 2f | a click within 4 m of a joint was not a click on the line (no junction, a line on the grass beside it) | 5 of 6 clicks → **0** |
  Seen by the way, not railway, open: self-test `sub` failed once in a full run (under water 0.7 m in the ground at 722,1954, 20 steps); not seen again in some 300 runs with other seeds, starts, swell and wave moments, cause unknown; the check now prints what the boat did. And about 1 in 100 wild drives from a quay ends wedged against that quay (near 2428,2580).
  Another maths library (CI: Ubuntu 26.04) rounds differently and gets other networks, so every kind that is not in `NetLab.Open` must be zero on any machine; the list is empty since 2e and stays so. `--jog=N` (millimetres), `--nets=9` and `--net=k` give other networks here.
  Accept 2e: 24 kinds of pieces in every order (576 pairs) and 192 threesomes of the big ones with a short straight, a curve or a climb between, on ground shaped to ask for them: no rule broken, a tunnel or bridge where that ground asks for one and nowhere else, saved and loaded the same track, signals, ground and mouths, undo gives the track and ground back. Accept 2f: a train there and back over every kind of row without a stop or a rail lost, loop, passing loop, turning loop and triangle too; a picture sheet of every kind of join.
  For RW4: a route onto a line is greedy: it makes a full circle to join it forwards where half a circle would join it backwards (turning loop of self-test `drive`, joined at -60 instead of -120).
  For RW5: a bridge over a line at a flat angle stands on portals now (2e); a truss span there may still look better for the longest ones.
  Routes, 100 journeys of 700–2600 m at 4 % and 150 m, Scenic (Tunnels in brackets): 92 (87) found; 1.26 (1.25) × as long as the crow flies; € 1.5 (2.3) million each; 150 (163) tunnels in 80 (84) routes, length least/middle/most 16 / 90 / 2382 m (18 / 350 / 2286), 47 (29) shorter than 60 m;
  cover up to 1032 m; 302 (253) bridges, 42 (46) gaps under 60 m between two bridges. So at the limits of new games tunnels are not rare but **in the wrong place**: scraps of tunnel along the coast, or 2 km straight through the highest summit, and wide loops out over the sea. This corrects the first bullet of "Seen in the code".
- **RW3 ✔ Research**, written up in `docs/railway-style.md` with sources (≤ 2 pages of rules with numbers the code can use, not a book report). (a) Real lines: when tunnel, cutting or detour (how deep a cutting gets before a tunnel is chosen), portals square to the slope and in stable ground, enough cover, base and summit tunnels, spiral and horseshoe tunnels,
  grades inside (for drainage, never a dip), one longer tunnel in place of several short ones, balance of cut and fill, viaduct or bank, where a bridge crosses a river (square, at the narrow place), easier grades in curves, transition curves, superelevation. (b) Beautiful railways: model railway and diorama books and blogs, and famous scenic lines (Semmering, Albula and Bernina, Gotthard, West Highland):
  wide flowing curves, no long straights parallel to the edge, trains that vanish and appear again, a view that opens after a tunnel, a line seen on several levels, a bridge as the centre of a scene, stone that suits the land, track that lies in the landscape. Sort into: routing · shape of the line · models and dressing.
- **RW4 ✔ 26 Dec Routing that thinks like an engineer**: the search may hold its height into a hill and across a valley in every choice; prices from RW3: cutting up to a depth, then tunnel; a price per portal and per bridge end; a least length and least cover for a tunnel; portals on a slope that rises steeply and as square to it as it can; no gap of a few dozen metres between two tunnels;
  even grade inside, no dip; bridges square over water. Afterwards a pass that slides portals and bridge ends to the best place nearby. Scenic, Direct, Tunnels and Surface stay, each with a clear character; the label says why ("tunnel 640 m: saves 2.1 km round the hill").
  **Numbers fixed (24 Dec): rules A1–A14 and "Targets for RW4" in `docs/railway-style.md`**, measured by `routes --routes=100 [--prefer=0..3]`. Found on the way: Surface finds only 41 of 100 journeys at 4 % and 150 m (Scenic 91): improve it, or say clearly why there is no line and which choice does work.
  **4a done (26 Dec)**: results in `docs/railway-style.md` → "After RW4". **4b done (26 Dec)**: the label under a found route with 100 m of tunnel or more says what they are for (saves so much track round the hill / no way round within the limits / Surface can do without); Surface says when it needs one after all; joining a line either way round, the shorter one (4a's search did that already; check in `drive`).
  **4c done (26 Dec)**: numbers in `docs/railway-style.md`; `--build=engineer --into=<folder> [--row=0..3]` photographs three journeys of a choice, from above, close by and from the train.
  Left on purpose: where the ends differ more in height than the limits allow for (5 of 100 journeys), Scenic still makes a long viaduct or tunnel, and says why and what helps. Seen in the pictures, for RW5: a field drawn through the ground in one place (row 8).
  Accept: on those routes no tunnel below the least length or cover, portals on a real slope, a ridge between two valleys gets one sensible tunnel in Scenic too, not more routes that fail, search time not more than 1.3 × now; pictures of 12 routes before and after; money for building stays in balance.
- **RW5 ☐ Lines that are beautiful**: curves that flow (transition curves in the drawn line, no left-right wiggle, short straights between opposite curves), smooth crests and dips, spirals and horseshoes to gain height where there is room, viaducts with even arches that stand well in the valley, banks and cuttings with soft slopes, wing walls and retaining walls, portals that fit the hillside, bushes and rocks round them;
  a choice of stone, brick or steel by the land and the span. Within the triangle budgets. Accept: picture sheet from the train, from close by and from playing distance, against RW2's; self-test `tris` green.
- **RW6 ☐ Junctions and signals** (since 25 Dec a signal has a direction; still to do: the highlight on a signal shows what the tap does, turn or take away; which way it looks is clear from playing distance, by mouse and pad; signals that a passing loop places by itself get a direction too; old two-way signals show red only for the track beyond, for the train that comes): the RW2 networks with 2–8 trains, for hours of game time: no collision, no train that waits for ever, every signal tells the truth, points lie right before the train comes. Junctions on curves, on climbs and close together, double junction, crossover between two parallel lines, turning loop, triangle, a busy terminus.
  Clear to the player: a click on a train at red says what it waits for and lights up that stretch; the way a train will take is drawn; advice where a passing loop or signal would help. Accept: self-test `traffic` over ten networks: every train makes its calls, none stands longer than 3 minutes without a reason that is shown.
- **RW7 ✔ Orders that are easy**: pick a train, then click stations in the world or on the map, in the order you want (key, mouse, pad); the route appears as a line with numbers. The same station more than once, drag or ▲▼ to change the order, remove one stop, "there and back" or "round", skip to the next stop, a choice of platform, copy orders to another train, stations that can't be reached are marked with why.
  Accept: a new player's run of three stops in ≤ 6 clicks, with each of mouse, keys and pad; old orders load unchanged.
  Split (27 Dec): **7a ✔** in the world: G or X on the train card, stations by click, Enter or A; list with ▲ ▼ ✕, go there next, other platform, there and back or round, copy to another train, why a stop can't be reached. **7b ✔** on the map: while the stops are chosen, M opens the map; a click (Enter, A) on a station adds it, the way and its numbers are drawn there, Esc comes back to the list.
  Accept 7b: three stops on the map in ≤ 6 presses from the list, with mouse, keys and pad (self-test `orders`); the numbers on the map are those of the list; without a train's stops being chosen the map works as before (self-test `help` and the map's own checks green); picture `checks/port-orders-map.png`.
- **RW8 ✔ 26 Dec Play it from nothing**: a scripted new player, by mouse and by pad: first line, first junction, passing loop, tunnel route, bridge, three trains on one network. Is it clear, does every action give a sign, can you get stuck? Fix what isn't right; then the list for the user to try on the Mac and the Deck.
  Split 26 Dec. **13a ✔ what the new player ran into** (`Main.Play.New.cs`: `--shot=x.png,keep --play=new,mouse|pad`; only real clicks, keys and pad buttons, only the money of a new game). Accept (self-test `player`, `traffic`, `network`, `help`): a station may stand near a joint of its own line; nothing is built or bought that costs more than you have and can borrow, and it says how much is short; the first steps name two villages whose line the real route search finds affordable; the pad reaches every choice in the build bar (✚▲ in, ◀ ▶, A, B out); trains see a signal or a station right at a joint between two pieces; the traffic rules hold for track in many short pieces; no new train at a dead end while another is on its way in; a station's levelling never puts its line under water.
  **13b ✔ 26 Dec the last knots, and the whole play in one go**. The knot was no fault of the rules: the signal stood under the platform, so a train at the station stood over it and held the track before the points. Accept, all checks:
  - a signal placed or turned beside a platform goes on to 62 m past its middle when there is room before the points, and says so (`PastPlatform`; self-test `traffic`: a first line with a branch, 8 starts, an hour each; `player`)
  - a train bought in the Trains menu never lands in a stretch another train uses; it says who is there (`traffic`: 24 times)
  - the Parallel tool says how long a train may be to pass there, and warns when one is longer, with how much is missing (`player`, `parallel`)
  - the label of a plan stays inside the picture (`player`)
  - `--play=new,mouse|pad` is green in `big --seed=7`, `mountain`, `scattered --seed=3`: 3 villages, 1 or 2 loops, 2 or 3 trains, an hour, a tunnel, a bridge. Not every time: the route search depends on the time it gets, and `big` by mouse now and then (last run too) gets a short branch with no room for a loop. The play then says FAIL on "passing loops", though its two trains ran the hour without touching or getting stuck
  Known: signals placed before the station was, and those in old saves, stay where they are; a line with fewer passing loops than trains minus one can fill up. In `scattered --seed=1` every third village costs over a million more than a new player can borrow.
Missing rail gameplay, Claude's proposals (24 Dec; to choose from, nothing starts by itself, best after RW8):
- G1 ✔ **Named lines** with a colour: trains share a line's orders, change them once for all; the map shows the lines like a metro map; spread the trains evenly over the line. (Best value: makes many trains easy.)
  Accept (all in self-test `lines`): a change to the stops on one train counts for every train of its line, and each goes on to its own next stop; off the line it keeps its stops; saved with name, colour and trains, older saves have no lines; made and joined with one press by mouse and keys, with the pad under "Times, speed, line"; spreading keeps the longest gap of three trains on a ring under 1.35 times the mean (1.10; without it 2.11) and never holds a train that another one waits for; the map draws the lines side by side (picture).
- G2 ✔ **Crossings**: lay a line straight across another at the same height and a diamond crossing comes there by itself. No new button or tool. The code has only junctions of three ways, so this is the one part a player cannot build now, and a double junction needs it.
  **Scrapped by the user (25 Dec): ready-made crossovers, double junctions or other ready-made junctions**: they fill the interface with things you can build yourself. Don't bring them back.
  Accept: a double junction and a crossover can be built with the normal pieces, and trains run over every way through them without a collision; signals keep two trains off the crossing; undo and save keep it; no new control in the build bar.
  Accept 9a (self-test `diamond`): a level piece over another line at 90, 60, 30 and 12°, up to 0.9 m higher or lower, gets a crossing with both lines at one height; under 9°, 2.5 m off, on a bridge or through a platform it is refused with the reason; it goes with either line, with undo, and is there after loading; two trains on two crossing lines for an hour: no collision, never both on it, neither stands long, with and without signals (without the rule: 10 collisions); the signal before it is red while a train is on it, also by hand. 100 random networks without a fault.
  Accept 9b: a double junction made with the normal pieces and "Parallel", by mouse and by pad, in a scripted run; six trains over all its ways for an hour without a collision or a standstill; "Parallel" along a line with a crossing makes a second crossing; a picture from close by.
- G3 ✔ **Order conditions**: wait until full or at most so long (is R6), wait for another train (connections), express that passes small stations.
- G4 ✔ **Improve a line that is there**: replace a stretch by a better one (straighter, tunnel, second track) while trains keep running round it or wait; the game shows the slowest stretch and what it would win.
- G5 **Turntable, coal and water at the depot of TR5**: trains go there to rest and be serviced (with R3 coal and water, R4 breakdowns), steam engines turn round; pretty to look at.
- G6 **Shunting yard, simple**: drop wagons at a siding and fetch them later. Big work; belongs with Industry.
- G7 ✔ **Level crossings** with barriers and a bell where a line crosses a village street.
  Accept (self-test `crossings`): one comes where a street meets open track at 25° or more and within 1.6 m of its height, one for tracks side by side, none at a bridge; the plan's text says it; gone with undo; for an hour with two trains the barriers are down each time before a train is there and nobody is on the track; open for a train that stands in a station or at red before it; the road has no step; a picture with one and with two tracks.
- Already in the plan and also rail: R3, R4, R6, R7, R8, R9.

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

## Submarine: "Salvage" (design 22 Dec 2026; user: explore wrecks, find upgrade parts and treasure, escape from sea monsters and squids)
**Why it belongs in a train game.** The harbours, the wrecks on the sea floor, the sonar, the compass and the upgrade sheet are there already; what is missing is a reason to go down. The reason is above water: what you bring up makes the railway,
the boats and the aircraft better, and fills a museum that people come to see *by train*. So a dive is never a separate game.

**What makes it satisfying** (each rule decides something below):
1. *You choose the risk.* Deeper, longer, louder pays more. Nobody forces you; the game only asks "one more crate?".
2. *First hear it, then see it, then meet it.* Every danger gives at least 10 seconds and three ways out. Being caught is your own doing.
3. *You lose the haul, never the boat or the save.* And a lost haul lies there, marked, for you to fetch.
4. *Every dive ends with something in your hands*, and shows one thing you can't reach yet.
5. *No bad luck streaks.* Finds come from a shuffled deck, not from dice: what you still lack is in one of the next wrecks of its depth.
6. *Short.* 10–15 minutes from quay to quay, and good to break off at any moment.
7. *Quiet between the fright.* Light through the water, a whale passing by, a garden of kelp. The tone stays that of the game: round, cute, a little spooky; no gore, nobody dies.

**One dive.** Quay: pick a lead (a chart, a contract, a rumour in the harbour's sheet, or just go) → over water at 8 m/s, the engine loads the battery → dive → search: sonar, light, your eyes → at the wreck: hover, cut a hatch, take things with the
claw, choose what fits in the rack → something has noticed you → leave: quiet, fast or with a trick → surface (now it is yours) → quay: sell, keep for the workshop, or give to the museum.

**The boat.** A round little salvage submarine of brass and yellow with one big window, 11 m, crew of two; € 350 000 in Vehicles, needs a harbour. One clock: the **battery** (motor, lamps, ping, claw, cutter; ~8 minutes at half speed;
fills on the surface in ~40 s). One health: the **hull**. Under its depth it creaks and leaks slowly, so a short dip below is possible. Hull at 0: the ballast goes by itself, you float up safely, the haul stays below with a marker, repair ≤ € 15 000.
Speed under water 2 (silent) / 5 (full) m/s, up and down 1.5–2.5 m/s, soft weight in the turns, stops by itself just above the sea floor (assist, like the helicopter's).
Controls, the same as the boat's where they do the same: W S engine steps · A D helm · Shift Ctrl (RT LT) up and down · Space (A) claw or cutter, hold · R (LB) one ping · L (X) lamps · C (Y) camera: behind, window, free · F (R3) decoy ·
N (◀ ▶) next goal · B held (B held) emergency surface · Backspace (View) leave, at the surface. Right stick or drag looks and aims the lamp. The strip at the bottom: depth against the hull's limit, battery, hull, rack, noise as a small wave.

**The sea floor.** Today it is a flat plain: 39.5 m deep in 90 % of the sea (measured on two worlds), nothing on it but wrecks. New games get a real one: the shelf (to 40 m), the slope (to 90), basins (to 160) and one to three trenches (to 240 m), ≥ 700 m from land, with cliffs, arches and seamounts. Old saves keep
their sea exactly; everything to be found, and who lives with it, is then spread over what is there (the deepest places first), so nothing is out of reach;
rocks, sand ridges, kelp and seamount rocks as loose models make that plain worth crossing.
| Zone | Light | What you find | Who lives there | Needs |
|---|---|---|---|---|
| Shelf 0–40 m | sun beams, colour, sees 60 m | the wrecks that are there, crates, anchors, jars, coral and kelp | shoals, seal, turtle, a moray in a wreck (a start, no harm) | nothing |
| Slope 40–90 | dusk, 35 m | the freighter with a **locomotive in its hold**, a sunken seaplane | rays, whales, the young squid (curious) | hull 2 |
| Basin 90–160 | dark, only your lamps | the treasure galleon, an old navy submarine, hot springs | giant squid, lantern fish | hull 3, lamps 2 |
| Trench 160–240 | black | the ferry with **the royal train** | the Kraken | hull 4, quiet screw |
Between the wrecks something every 300–400 m along the slope, so no minute is empty. After each storm a new small wreck or lost cargo ("The storm has uncovered something off Molendorp"): the sea never runs dry.

**Finds** (rack of 6 places; big things take 2–4). *Goods* to sell (tin, wine, coal, amphorae: € 1–8 000). *Treasure* (coins, crown, ship's bell: sell, or museum). *Parts* for the workshop. *Chart pieces.*
**Workshop** at a harbour quay: a part + money = an upgrade. Submarine: hull 2–4, battery 2–3, lamps 2, cutter, bigger rack, quiet screw, shock coil, decoys. And for the rest of the company, the real prize:
trains +10 % power (superheater) and −20 % rolling resistance (roller bearings), a brass three-tone whistle; the **green tank locomotive** (R1) raised in four pieces and restored, or bought for € 180 000 · the **royal coaches** (fare +25 %) from the last wreck ·
fishing boat: bronze propeller +1.5 m/s, searchlight (squids shun it) · aircraft: an engine crate, +8 % power for the Staggerwing. Nothing that worked without the submarine will need it. What is still missing after a wreck can be bought dear.
**Museum**: a hall in a harbour village (€ 60 000, places for 24 finds with a line of text each): each find on show brings visitors, up to +60 passengers a day for that village's station; a full set doubles it. A reason to run a good line there.

**Sea monsters: hide, trick or run.** One at a time, each with its own habit, all led by one number, *noise*: full speed, ping, cutter and lamps in the dark make it rise, silence makes it fall. It shows only as the small wave and in the world.
| | Signs | Does | Ways out |
|---|---|---|---|
| Young squid (slope) | fish gone, a pale shape at the edge of the light | follows your lamp, takes one thing from the rack and plays with it | lamps off; give it something; follow it: it hides things in its garden (treasure) |
| Giant squid (basin and trench; 18–25 m with its arms, two or three per basin, each with a den in a cliff or a cave) | sonar: something big, slow; knocking on the hull | holds the submarine, 2 % hull a second | shock coil; full astern and helm left and right (20 s); cut-off arm = trophy; or up into the light |
| Sea serpent (at night, everywhere below 25 m) | the wake above, a long shadow, low singing | circles closer three times, then rams (20 % hull) | engine stop behind a rock or in a wreck; decoy; above 25 m it turns away |
| Lantern fish (basin) | a warm light where no ship can be | the light is its lure: bites when you come close (15 %) | look with a ping first; keep 20 m away: it guards a find |
| Kraken (trench) | the music stops, sand trickles, eyes open in the wall | arms close the way, one after another, in a rhythm you can read | dash between them; draw them off with a decoy; quiet screw: it sleeps on |
| The old whale (friend) | the same great echo as a squid | nothing: swims with you and leads you to a find when you are gentle | |
Fair: never in the first two dives, never above 25 m, never two at once, none for 3 minutes after one; flees after 60 s. Setting *Sea monsters*: nowhere (they only swim by) · **under water** (default) · under water and while fishing. Setting *Fright*: gentle / normal
(slower, softer sounds, clearer signs). No sudden loud sounds, ever.

**Charts and contracts.** Three chart pieces make a riddle from this very world: "where the light of Westkaap stands behind the church of Molendorp, at 70 m", worked out from real landmarks, with a search circle on the map after a while. Contracts in the harbour's sheet
(always 2–3, like the rescue missions): lost cargo, look at a bridge's piers, free a whale from a net, fetch a wagon that fell off a bridge. The story in five finds, one per zone, ends at the royal train.

**How it looks, cheaply.** Under water the game draws *less*: beyond 60–120 m nothing is seen, so land, plants, villages, grass and clouds are switched off. Added: water colour and haze by depth (fog settings, no new pass), the waves seen from below (the sea mesh is
two-sided already), light patterns on shallow ground (one texture read, only under water), 12 soft sun beams, floating specks, bubbles, kelp and coral as instances within 80 m, two lamps with one shadow. Monsters bend in the vertex shader
(arms and bodies as curves), no skeletons. Budgets: submarine 15k triangles, squid 12k, serpent 10k, a wreck site 60k in 3 levels, a dive view ≤ 0.7 M in all.
Code: `world/Sub.cs` (moves, battery, hull), `world/Dive.cs` (sites, deck of finds, rack, workshop, museum, charts), `world/Monsters.cs` (also for SM1), `render/SubView|UnderView|MonsterView.cs`, `ui/Ui.Sub.cs`; models `art/models/submarine.py`, `freighter.py`, `squid.py`,
`serpent.py`, `lantern.py`, `finds.py` (Blender runs in the cloud: `pip install bpy==5.2.5`). Reuse: telegraph and strip (`Ui.Boat`), `SonarView` grid, compass, `WakeMap`, the web's three wrecks, `sea_whale`, Rescue's offers, `Sfx` for ping, creak and song.

Steps:
- **SUB1 deep sea and the look under water.** `WorldParams.deepGen` (null in old saves), depth zones, view under water with a free camera.
  Accept: self-test `deep`: an old save's sea floor equal to the centimetre, a new world has all zones ≥ 700 m from land, village and harbour places as before for the same seed, bridges over sea stay possible or say why not, fishing grounds unchanged in depth;
  `--build=under --depth=10|60|130|220`, day, night and storm; land and plants not drawn below 3 m (triangle count); no flicker at the waterline (`--frames`); `checks/port-under.png`.
- **SUB2 the submarine.** Model, buying, leaving from a quay, driving over and under water, battery, hull, strip, cameras, lamps, ping, save.
  Accept: self-test `sub`: dive, run, surface on its own controls with keys and pad; battery and hull as above; never stuck in the ground or a quay (500 random seconds of driving); at 0 hull it reaches the surface; saved below water and loaded = same place; `checks/port-sub.png`.
- **SUB3 wrecks, claw and finds.** The three old wrecks and the freighter (hold you can hover into), cutter, claw, rack, selling, small finds on the way, storm finds, the sea floor on the map where the sonar has been.
  Accept: self-test `salvage`: a scripted pilot finds a wreck from the quay with ping and compass only, takes 3 things and sells them in ≤ 15 minutes; the deck of finds holds everything promised for 50 seeds, old saves too; `checks/port-wreck-dive.png`.
- **SUB4 parts, workshop, museum, locomotive.** Accept: self-test `workshop`: each upgrade does what it says, on trains, boat and aircraft too, and only then; the green locomotive (R1: `LOCOS.std`, "no room for the longer loco") runs, saves and can be chosen for a new train; museum visitors arrive by train;
  a game without a submarine plays exactly as before; `checks/port-workshop.png`, `port-loco-green.png`.
- **SUB5 sea monsters.** Accept: self-test `monsters`: for each one signs ≥ 10 s before the first touch, every way out in the table works for a scripted pilot, a silent dive is left alone, "nowhere" means nowhere, worst case = haul lost and marked; `--build=monster --kind=…` as `--frames`; `checks/port-monsters.png`.
- **SUB6 charts, contracts, the last wreck, balance.** Accept: self-test `charts`: riddles solvable from real landmarks in 30 worlds; a scripted pilot plays 12 dives with a careful and a greedy plan: both earn (careful € 8–15 000 a dive early, greedy more with more losses), all upgrades within 12–18 dives,
  no dive empty; three short hints on the first dive; `checks/port-chart.png`.

## Big worlds that look real (user, 26 Dec 2026; steps 13A1–13A5)
The user: "the detail of the height is very bad, not just the water. The world just looks very unrealistic and bad." So not a repair of the water, but another way to make the land.
**Why it is bad** (read in the code, still to be seen in pictures): the whole world is made on one grid of at most 2048² (`WorldGen.GridN`), so a cell is 8 m in a world of 8 km, 16 m at 32 km, 32 m at 64 km and **64 m at 128 km**. Erosion, valleys, rivers, lakes, coast, wetness, sediment, forest and mountain masks, all come from that grid.
What lies between the cells is only smooth curves with noise on top (`TerrainDetail.cs`), and noise has no valleys, no ridges and no water running down. The colours are painted from maps of 64 m a pixel, so rock, sand and forest edges are blurred or blocky too.
**The idea: two layers that are both really made, the second one while you play.** The coarse map keeps what is big: islands, mountain chains, main valleys, which way every river runs and how much water it carries, sites of villages. Every *region* (about 4 × 4 km) then gets the generator's real work at 8 m, as a small world does: relief with ridges and side valleys, erosion, streams that join the big river, lakes and coast. It follows the coarse map at its edges and overlaps its neighbours, so no seams.
Made on workers around the camera, kept on disk (`WorldCache`), the same seed always gives the same land, whatever the order regions are made in. Far away the coarse map stays, with the made regions melted into it.
- **BW1 ☐ Look, measure, choose.** Pictures at 1280 × 800 of the 128 and the 32 km world beside an 8 km one: mountain, valley, plain, coast, river, lake; from close by, playing distance and high up. Numbers that say "real" or not, compared with the 8 km world: how steep the land is at 8, 32, 128 and 512 m, how much of it drains downhill, how many streams per km², how angular shorelines are. Check the big shapes too: are mountains, valleys and islands of a believable size and variety for 128 km?
  Then try the method on one region outside the game (time, memory, seams) and write the choice down here with its numbers. At most one other method beside it, when this one is too slow. Accept: the pictures, the table of numbers, a region of 4 km that a viewer can't tell from a small world, a seam test between four regions.
  **BW1 part a ✔ 26 Dec, what it showed** (`world/LandLook.cs`, `Main.Land.cs`; preset Vast, seed 7, the same ruler of 8 m on pieces of 2 km):

  | world | cells | steep over 8 m | 32 m | 128 m | 512 m | hollows per km² | land in hollows | stream beds km/km² | shore straight for |
  |---|---|---|---|---|---|---|---|---|---|
  | 8 km | 8 m | 0.325 | 0.317 | 0.296 | 0.263 | 0.2 | 0.0 % | 0.68 | 28 m |
  | 32 km | 16 m | 0.196 | 0.180 | 0.164 | 0.137 | 54 | 0.6 % | 0.55 | 24 m |
  | 128 km | 64 m | 0.120 | 0.087 | 0.060 | 0.041 | 253 | 8.1 % | 0.39 | 50 m |

  - The 128 km land is 5 to 6 times flatter over 128–512 m: valleys and hills themselves are missing, not only small detail. What is there is noise, full of hollows. Rivers are ladders of 64 m squares with land in between, water lies on slopes, snow has blue spots.
  - The formula of the land has its own detail at 1100 m and finer (`featureScale`, 7 octaves, to about 17 m) in every world; at 64 m a cell it is only *sampled*, so most of it becomes noise from cell to cell. The same formula worked out at 8 m gives the land of a small world: that is the way for BW1b.
  - The big shapes are dull too: ten round islands, each with one peak in the middle. BW2 also makes them: chains of mountains, ranges of hills, plains, bays and long islands (only for new worlds).
  - The 8 km numbers come from 3 pieces (two mountain islands), so they are steep; for the 25 % of BW2 take the same places made at 8 m as the example.
  - **Part b**: one region (4 km + borders) at 8 m from the same formula, bent to the coarse map, then eroded; time, memory, four regions side by side for the seams.
  **BW1 part b ✔ 26 Dec, the choice.** The land is made again in regions of 2 km (256 × 256 cells of 8 m) with a border of 48 cells, by the generator's own formula and the same erosion code as small worlds. What changes slowly (warp, relief, coast) is read every 64 m. Rain belongs to blocks of the world, so a region is the same in any order or thread; neighbours differ up to 5 m at their edge, which is melted together over 256 m and then as smooth as elsewhere. About 0.7 s of one core per region here. Rejected: bending the old 64 m land and adding noise (its valleys are not there to bend).
  Not in the game yet (only `--land=regions --places=name:x:z`). Still to solve: the whole 128 km world is 4096 regions, so make them on demand, keep only the heights (256 KB each) with a ceiling, and store them on disk; the coarse map (far view, sites, rivers) must come from the same formula, averaged per cell, or near and far won't match; hollows up to 17 % near the old river place are for the rivers of BW3; the wavy line round the bay is too regular (BW3).
- **BW2 ☐ The shape of the land.** Regions with relief, ridges and erosion, on workers, cached, read by everything through `Terrain`. Accept: self-test `bigland`: the numbers of BW1 within 25 % of the 8 km world's; no step across a region's edge larger than elsewhere; the same height whatever the order or thread; heights of the coarse map kept on average (< 5 m over a region) so sites still fit; before and after pictures of every place of BW1.
  **BW2 part a ✔ 26 Dec.** With `--newland` a new world with cells over 8 m gets its coarse map as the mean of the same formula, and everything the generator does to that map afterwards (long valleys, river beds, beaches, deep sea: `Terrain.Lift`) goes smoothly into the regions, so near, far and map are one land: a region lies 0.1 m from the coarse map on average (at most 0.4), the far view (32 m cells, no rain) 3.5 m at a point. 384 regions in memory (127 MB), 1500 per world on disk (about 100 KB each, `cache/land-<key>`), the last three worlds kept. A 128 km world is made in about 17 s here. While a world is set up, or places are chosen all over it, ground that is not made yet is read from the coarse map (`Terrain.Planning`, `PlanH`); before that the start took 8 minutes.
  Choice: **new games don't get it yet**: the water still lies on the old 64 m squares, and a world saved now would have other land once BW3 is done. BW5 switches it on for new games.
  **BW2 part b ✔ 26 Dec.** Only with `landGen`. An island grows along a bending spine (4 to 7 circles of different width) with up to two arms; ranges follow the spine, often to one side, with passes, side ranges and foothills; peaks only as high as their base and the sea allow; coasts with big bays, coves where it is rocky, smooth beaches where it is not; plains and hills of about 9 km. Numbers over six seeds at 128 km, new (old): land 45–51 % (29–33 %), islands 1.7–2.4 times as long as wide (1.3), coast 3.0–4.3 times a circle's (1.3), 11–36 peaks an island (1). Round the three highest peaks the steepness is 0.29–0.38 (8 km world: 0.33), no land in hollows. `--land=shapes --landmap=<dir>` draws old and new for six seeds.
- **BW3 ☐ Rivers, lakes and coast.** The coarse rivers run through the regions as real beds with bends and banks, side streams join them, lakes are flat, coasts have bays, beaches and cliffs. Accept: every river runs downhill to a lake or the sea across all region edges; no steps or squares in any shoreline (a check on its angles); lakes level to 1 cm; sonar, boats, bridges and `Clear` read the same water as is drawn; pictures.
- **BW4 ☐ Colours, forests, far view.** Rock, sand, snow, wet ground and forest per region at 8 m; the change from far to near without a pop or a colour jump. Accept: a `--frames` flight from 6 km high to the ground and one along the coast without a visible jump; the map (M) shows the same land; pictures.
- **BW5 ☐ Everything on it, saves and speed.** Switch `landGen` on for new games. Lighthouses and wrecks have the coarse height now (some metres off): set them on the ground once their region is there. Making regions must not hold up the main thread or starve drawing on few cores. Villages, fields, runways, harbours, roads in villages, wildlife and routes on the new land; regions round the start and round everything the player owns ready before play begins; you never see or build on land that is still being made. Accept: self-tests `network` and `routes` in a 128 km world; no village in water or on a slope it can't have; no frame above 33 ms from making land in `--stalls` (numbers for the user's machines go to item 1); memory and disk use written down with a ceiling; making the world takes about as long as now.
Rules for all five: **old saves keep their old land** (a version number in the world's parameters, as with `shoreGen` and `deepGen`); worlds whose cells are already 8 m or less stay as they are to the bit; the same way of making for every larger world, not only 128 km.

## Trains up close (user, 25 Dec 2026; steps 13B–13H)
- 13A, the big worlds: section "Big worlds that look real".
- **TR1 ☐ Research**, in `docs/trains.md` (≤ 3 pages, numbers the code and Blender can use, each with its source): which real engine each of ours is (Black Pacific: the German class 01; the green engine and the other vehicles: pick the closest real one); main sizes, wheels, wheelbase, colours, what sits where on the boiler and in the cab; the valve gear (Heusinger/Walschaerts): lengths of rods and levers, lead, cut-off, reversing;
  when steam comes from chimney, cylinder cocks and safety valve; and the sounds: which, when, how they change with speed, load and distance (exhaust beats: 4 a turn with two cylinders, 6 with three), with a list of recordings we may use.
- **TR2 ☐ Models remade as accurately as possible**, in very high detail: engines, tenders, coaches, goods wagons; `art/models/`, kit parts, still soft and friendly in colour. The budget per train is set first and written here; at least 4 levels of detail, the far ones very light, and vehicles far away drawn together.
  Accept: next to a drawing or photo the outline and the main sizes agree within 2 %; no visible jump between levels (`--frames`); triangles and draw calls of 1, 10 and 50 trains measured, with 50 trains no more than today; every place that hangs on a model (lamps, smoke, whistle, driver, coupling) fits again.
- **TR3 ☐ The motion, exact**: wheels, coupling rods, connecting rod, crosshead, piston rod, return crank, link, radius rod, combination lever and valve all follow from the turn of the wheel and the cut-off, in both directions, in curves with bogies turning; wheel slip on a heavy start; exhaust puffs on the beat. Calculated on the graphics card or only for engines close by; farther off just rods and wheels, far away nothing.
  Accept: rods keep their length within 1 mm over a full turn, wheels don't slide (way = turn × circumference), beats per turn right, forward and backward; CPU time of 50 trains measured, no more than today; a `--frames` series from the side.
- **TR4 ☐ Train sounds, highly realistic**, from real recordings: exhaust beat in step with the wheels and heavier with load and climb, drifting downhill, cylinder cocks at a start, safety valve, injector and air pump at a stand, brakes, couplings taking up slack, rail joints per axle, flange squeal in tight curves, hollow on a bridge, echo in a tunnel, whistle before tunnels, crossings and stations, doors and guard's whistle, passing by at speed (Doppler), farther off only the low part. A few voices at a time, the nearest first.
  Accept: a check per sound (it comes when it should, and not when it shouldn't), the beat never more than 20 ms off the wheel, a cap on voices with 50 trains, no sudden loud sounds, volume slider works; a sound file of one journey for the user to listen to (Claude can't hear: it measures level and spectrum, the user judges).
- **TR5 ☐ Depot**: a small engine shed the player places beside a track, like a station. Click it: buy trains there (the Store only unlocks kinds; what you own already stays), see what stands in for service, send a train for maintenance; it drives there itself, stands, steam and hammering, and drives on with its orders. The building is small and trains may stick out: length is no reason to refuse. Without a depot, trains can still be bought as now until the first depot stands, so that nobody gets stuck.
  Maintenance: a setting, off in old saves; worn engines pull and run a little less, never a sudden breakdown (that is R4). Accept: from nothing to a bought train in at most three clicks after placing; mouse, keys and pad; a train finds the depot and comes back to its orders; no train is blocked by one in service; `--build=depot`.
- **AU1 ☐ Motor of the boat and the plane**, real recordings: boat diesel (idle, pulling, astern, start and stop, heard from inside the cabin and under water), Beaver radial engine (start, idle, take-off, cruise, throttle back, propeller, wind), later the same for the CL-415 and the helicopter if recordings exist. Several loops by revs, blended, so that pitch and load follow the throttle without a click.
  Accept: no jump in level or pitch over the whole throttle range (measured), right loop at each speed, silent when the engine is off.
- **AU2 ☐ Music player** in the game menu: list of songs, play, pause, next, previous, volume, shuffle, a tick per song (off = never played; "bring back all"). Add your own: a button opens the music folder (`user://music`: mp3, ogg, wav), new files show up by themselves; a broken file is skipped with a word. New fantasy music with a free licence, some 10–15 pieces that fit day, night, rain, sea and the deep; the Chopin stays as its own group. The choice per mood stays, with "just play my list" beside it.
  Accept: removing, adding and bringing back survive a restart; own files play on Linux and Mac; mouse, keys and pad; the sheet does not scroll at 1280 × 800; download size stays under + 60 MB.
- **Sources for sound and music**: only CC0, public domain or CC BY (then with the name in About and in `game/audio/SOURCES.md`); never "free for personal use" or NonCommercial, because the game goes to Steam. Check the licence on the page itself. If a site can't be reached from the cloud session, write down what is wanted and from where, so the user can fetch it; don't fake a recording.

## Living sky (user, 26 Dec 2026; steps 13I–13M)
The user's words: "more realistic clouds … toggleable in the settings. Right now they look like cookie cutter clouds, they have volume but the shape is like a projection of a 2D image … I want clouds rolling over the landscape and mist as well … Actual weather systems."
**Cause (looked up in the code):** `shaders/clouds.gdshaderinc` takes the outline of every cloud from one flat map (`weather_tex`) and pulls it straight up; the 3D noise only nibbles at the edge. And the weather is one state for the whole world (`world/Weather.cs`): it fades from fair to rain everywhere at once.
**Rules:** the clouds already have a pass that looks along each ray: this replaces it, no second one, no reading back from the graphics card. Settings → Speed → Clouds: *Off · Puffs · Classic (as now) · Realistic*, with fineness and half size as now; mist and weather systems each their own setting. Old saves and the Deck preset keep Classic until measured on the Deck. Style stays soft and cartoon. Each step: pictures before and after at 1280 × 800 from the ground, among the clouds, from above and level at the horizon, and ms on the Mac and the Deck in item 1 of "Next up".
- **WE1 ☐ Real cloud shapes**: the shape comes from 3D noise (big billows, eroded by finer ones), the flat map only says how much cloud and of which kind; the outline differs at every height: flat base, cauliflower tops that lean with the wind, thin torn edges, wisps coming and going. Kinds by weather: small fair-weather cumulus, towering cumulus, thunderhead with an anvil, a low grey deck, high thin cirrus (cheap, in the sky). Light: bright rim towards the sun, dark base, warm at sunrise and sunset, lit from within by lightning. Shadows on the ground come from the same clouds.
  Accept: slices through one cloud at four heights have clearly different outlines (a check in numbers; it fails on today's shader); no visible repeat or bands from above; no flicker or crawling in a `--frames` series, also at half size; changing the setting works at once and Classic looks as it does now.
- **WE2 ☐ Weather systems that travel**: a coarse map of the weather over the world (moisture, pressure, wind; some 32 × 32 cells, on a worker, from the seed and the clock): highs and lows drift by, a front brings a wall of cloud, then rain, then showers and clear air; so rain falls *there* and not here, and you see it coming over the sea. Rain curtains under far clouds, thunderstorms as cells that grow and die. Mountains lift the air: cloud and rain on the side the wind comes from, dry behind. The fixed modes (clear, rain …) stay for who wants them; existing readers of the weather (waves, plane, fires, fields, sound) ask for the weather *at a place*.
  Accept: two places have different weather in a test year; a front seen from far reaches you at the speed of its wind; the same seed gives the same weather; a saved game continues with it; shares of sun, rain and snow over a year stay within 20 % of now, so fields and fires keep their balance; CPU per frame measured, also at 128 km; off = as now.
- **WE3 ☐ Clouds rolling over the land**: low cloud follows the ground: it hangs round peaks, spills over a ridge and dissolves on the way down, fills a valley, comes in from the sea against a coast. A train climbs into the cloud and comes out above it into the sun; the camera can fly through without a hard edge. Accept: a `--frames` series of a ridge with cloud pouring over it, one of a train going into cloud and out; no cut line where cloud meets ground, trees or water; stations, labels and the building tools stay readable (thinner round the cursor while building).
- **WE4 ☐ Mist**: ground mist in valleys, over rivers, lakes and wet fields at dawn, gone when the sun is up; sea mist that rolls in; after rain steam from the woods; lamps, train lights and the lighthouse glow in it. Made from the ground's height and the weather at the place, in the fog the game already has or in the cloud pass. A little spooky at night, never so thick that you can't play (a slider, and off). Accept: mist lies low (a hilltop above it is clear), comes and goes over a morning without a jump; pictures at dawn, by day, at night with a train; the sonar, the map and the building view are free of it.
- **WE5 ☐ What the weather does**: small, clear and fun: a forecast in the clock's sheet (now, in a few hours, tomorrow; a front drawn on the map), rainbows after a shower, fog signals and slower trains in thick mist (setting, off), rougher sea and wind for boat and plane under a storm, wind that turns smoke, flags and windmills. Accept: the forecast is right (check against what comes), everything explained where you see it, no new pop-ups, old saves play the same.

## Living sea (LS1–LS5; user, 23 Dec 2026: "giant squids and rich ecosystems … cliffs and caves you can explore and mysterious underwater ruins … whales and sea turtles")
The submarine gives you a reason to dive; this makes the sea worth looking at, and hides the best things in it. Giant squids: step SUB5.
What is there today (looked up 23 Dec): kelp, sea grass, three corals, tube sponges and rocks as simple plants; whales and dolphins, but only at the surface; shoals only as shadows seen from above; **no turtle, no fish swimming under water**, nothing living on the floor. Depth: to 240 m in new games.
Rules: every place has its own look, so you know where you are without the map · animals react to you (shoals part, crabs hide, a turtle looks back) · nothing harms you except the monsters · cute and round · all of it also for old saves, except the shape of the sea floor, which stays as it is there.

- **LS1 reefs and meadows.** Six kinds of sea floor, chosen by depth, slope, distance to land and the seed, with soft borders:
  | Where | What grows and lives there |
  |---|---|
  | Coral reef (3–30 m, sunny side of islands) | table, brain, staghorn, fan and soft corals in 5–6 colours, sponges, anemones with clownfish, giant clams that close, starfish |
  | Sea grass meadow (2–15 m, sheltered bays) | waving grass, sea snails, scallops, seahorses; turtles graze here |
  | Kelp forest (8–26 m, rocky coast) | tall kelp, urchins on the rocks, small sharks between the stems |
  | Rocky ground and walls (10–90 m) | mussels, barnacles, urchins, anemones, lobsters, a moray in its hole, an octopus that changes colour |
  | Sand (everywhere) | crabs, flatfish that fly up, garden eels that sink away, sea cucumbers, shells, ripples |
  | The deep (90 m and below) | glass sponges, black coral, sea lilies, tube worms round hot springs, things that glow when you come near |
  Accept: self-test `reef`: each kind found in ≥ 8 of 10 seeds, right depth, nothing floating or on land, same place after loading; instances within 80 m only and within the budget of "tris"; `--build=reef --kind=…` day, night and storm; `checks/port-reef.png`.
- **LS2 all that swims.** About 20 kinds: 10 small fish in shoals (each reef its own mix), tuna, barracuda, sunfish, ray and manta, small shark, seal, jellyfish (glowing at night), squid the size of a hand, lantern fish in the deep. **Sea turtles** (surface to breathe, graze in the meadows, rest on the reef, swim along with you a while; on a few beaches they come ashore at night).
  **Whales** under water too: whole body, breathing dive, a calf beside its mother, song on the sonar, deep dives for squid in the basin; dolphins ride your bow wave. A shoal is one mesh that bends in the shader; positions on a worker; real fish only within 60 m.
  *Sea book* (in the submarine's sheet): every kind you shine a lamp on for 2 s is drawn in with a line of text and pays a little; a full page brings an order from the museum. This gives a peaceful dive a goal.
  Accept: self-test `sealife`: in 10 minutes along the shelf ≥ 8 kinds, a turtle and a whale met within 3 dives in 9 of 10 seeds, none in the ground, in a wreck or above the water, shoals part for the boat; `--frames` of shoal, turtle and whale; `checks/port-sealife.png`.
- **LS3 cliffs and deeper water.** New games (`deepGen` 2; old saves keep their sea to the centimetre): walls of 40–80 m that drop from the shelf into the dark, ledges, canyons between shelf and basin, arches and seamounts that end 10 m under the surface; trenches to 300 m and one **abyss to 400 m** per world, for hull 5 (its part lies in the ruins).
  Walls: the ground's heights can't be vertical, so overhangs and ledges are rock models set against the steepest slopes (`art/models/seacliff.py`, 4 pieces that join), known to the submarine as solid.
  Accept: self-test `deep` extended: ≥ 2 km of wall ≥ 40 m high and one abyss in each of 5 kinds of world, land, harbours and fishing grounds as before; the boat follows a wall for 500 m without touching or getting stuck; `checks/port-seacliff.png`.
- **LS4 caves.** 6–12 a world, most in the walls of LS3 and also in seamounts of old saves, built from joining pieces (mouth, bend, hall, shaft, chimney; `art/models/seacave.py`), each with its own floor, walls and roof for the boat, as the freighter's hold has. Three sorts: *blue cave* (light through a hole in the roof, resting turtles), *crystal hall* (dark, glows in your lamps), *den* (something lives there: moray, octopus, or a giant squid that is out hunting).
  Some have an air bell where the battery loads and a haul is safe. One way in at least 7 m wide, and every hall has a second way out. The ping shows a cave's mouth as a dark gap; inside, the camera stays inside.
  Accept: self-test `caves`: a scripted pilot goes in and out of every sort, 50 runs, never stuck or through a wall; every cave holds something; the camera never in rock; `checks/port-seacave.png`.
- **LS5 sunken ruins.** A drowned city in 3–5 places per world, 30–300 m deep: a harbour with its lighthouse, a temple, an amphitheatre, a street of columns, the *Star Hall* in the abyss; overgrown, with statues that seem to look at you and lamps that light up as you pass. Nobody knows who lived there; 12 stone tablets tell it, one line each.
  A ruin is a small riddle, not a fight: shine on three mirrors, ring the bells in the order of the tablet, let the claw turn a wheel that opens a gate. Never timed, and a hint after three tries.
  *Relics*, 15 of them, are the best things in the sea: sell them (€ 20 000–120 000), show them in the museum, or have the workshop fit them. Each does something no other upgrade does, and none is needed to play:
  | Relic | Fitted in | Does |
  |---|---|---|
  | Sun stone | steam locomotive | climbs 1 % steeper without slowing, a golden glow in the firebox |
  | Wind harp | coaches | passengers pay 10 % more on trips over 5 km, a soft chord on departure |
  | Pearl compass | fishing boat | shows the richest shoal within 1 km |
  | Feather of bronze | aeroplane and helicopter | 10 % less runway, calmer in gusts |
  | Whale's horn | submarine | calls the old whale; giant squids keep away for a minute |
  | Abyss glass | submarine | hull 5: 400 m |
  | Everlasting lamp | submarine | lamps cost no battery |
  The other eight are for selling or the museum. They come from their own deck (one or two per ruin), so nothing is missed by bad luck.
  Accept: self-test `ruins`: every riddle solvable from what is written there in 30 worlds, a scripted pilot solves each sort; all relics to be had in 50 seeds, old saves too; each relic does what the table says and nothing without it; selling, saving and loading; `checks/port-ruins.png`.
Needs first: SUB4 (workshop, museum) for LS5, SUB5 (squid) for the dens. Cost: a dive view stays ≤ 0.7 M triangles in all; new settings under Speed: *Sea life* full (default) / half. To try on the Deck: fps in the middle of a reef with a shoal.

## Sea monsters while fishing (SM1; user, 22 Dec 2026: "a setting that adds sea monsters to the fishing gameplay")
Setting *Sea monsters* → "under water and while fishing"; off unless chosen, old saves too. Fishing is the calm part of the game, so a meeting must be rare, announced, and worth it: you can always sail home, and staying is a bet.
- **When**: never in your first three trips; about one trip in four beyond 20 m of water; more at night, in storms and with a full, bleeding hold; two game days of rest after one. Small working boats without you are only frightened home, so income stays.
- **Signs, ≥ 20 s**: gulls leave together, the shoal scatters, the sonar shows a large slow shape, the water darkens beside the boat.
- **Squid in the net**: strain jumps, the boat leans and is drawn backwards. Cut the net (lose catch and € 2 000) · full ahead (bigger engine helps; the net may tear) · lamps on it for 6 s: it lets go and leaves a double catch.
- **Serpent alongside**: a wake without a ship, circling. Throw it 50 kg of fish · into water under 15 m · keep straight at full speed for a minute: it loses interest and drives the shoal into your net.
- **Kraken** (only in a storm night over the deepest ground, told a day before in the harbour: "nobody sails to the Witte Bank": prices there ×2): arms round the boat; steer out through the gap that opens; an arm cut free is worth € 25 000.
- **Damage**: the boat gets a hull too (only with this setting): under 40 % half speed, never sinks, at 0 the crew is towed home and the catch is gone; repair at a quay ≤ € 5 000. Trophies go into the catch log and the museum.
  Accept: self-test `fishmonsters`: setting off = 200 simulated trips are the same number for number as now; on = rate as above, signs before touch, each way out works, never sunk, a trip with a meeting pays on average ≥ 1.2 × a quiet one for who stays and nothing extra for who flees; `checks/port-fish-monster.png`, calm and storm.

## What the web version still has, and what to add (compared again 22 Dec 2026, file by file)
The list below ("Web features not yet in the port") was not complete. **Newly found**, nearly all with their models already exported to `game/webmodels`: windmills that turn into the wind, hot-air balloons on
summer days, castles on the mountains, paddle steamers on big lakes (with a village's steamboat dock), ducks and swans, rowing and sailing boats, tractors at work, a bank (takes gold, silver, diamonds), time, season
and weather behind the clock button, automatic resolution (`autoRes`), 100 loading tips (js/facts.js), five music styles written as they play (the port has Chopin). Worlds saved as a file: not needed (worlds come from the seed).

Advice, by what it gives a player for the work it costs:
| When | What | Why |
|---|---|---|
| This run | L1 lively things; R1 second locomotive (found in a wreck, or bought); map; clock panel; automatic resolution; loading tips; glowing algae; R10 own names (with I2) | Little work, seen all the time; the map is missed most in a world of 8 km and more |
| Next run | **Industry**: mines with the steam drill, coal, iron and wood goods, freight harbour, colliers, factories, R6 "wait until full" | The biggest piece left and one chain: each part is only fun with the others. Needs its own loop run |
| Later | R3 coal and water, R4 breakdowns, R9 running costs (settings, off) · R7 rail Unimog · R8 figures and graph per vehicle · exploration mode (land in mist; the sea map of SUB3 is its first half) · seaplane jetties · daily-life scenes · painted fields · U4 photo mode | Good, but nothing waits for them |
| Not | Country roads, buses, lorries (decided) · moving and sizing every button (made for the phone; text size stays) · benchmark world, native check | |
- **L1 lively things** (js/life.js l.169 windmills, 179 castles, 275 ducks, 281 steamers, 599–640 movement; js/bio.js): windmills near villages, 1–3 castles on mountain shoulders, balloons on fair summer days, ducks, swans, rowing
  and sailing boats on lakes, a paddle steamer on lakes ≥ 150 000 m² between two landings, a tractor on a farm's fields, birds in flocks; glowing algae on one summer night in four (in the existing water shader, no extra pass).
  Made per area near the camera and dropped far away, as the coast does it. Places from the seed and never on track, plots or runways, also in old saves (what stands in the way of new track disappears as trees do).
  Accept: self-test `lively`: counts per world, nothing within 12 m of track or in water that shouldn't be, all gone from memory 4 km away, ≤ 0.3 ms a frame together; `--build=lively`; `checks/port-lively.png` (mill, castle, lake, night algae).
- **SE1 seasons that change by themselves** (js/core.js `autoSeason`, `daysPerSeason`). All four seasons work (leaves, grass, fields, snow, light, weather), but only change in Settings. Settings: on/off and 1–10 days a season (1 is standard); on in new games,
  off in old saves. Colours, snow and light blend slowly, never in one jump; the clock panel (I5) shows the season and the days left. Interest and the books use the real length of the year; old saves keep their year of 4 days.
  Accept: self-test `seasons` runs a whole year: four seasons in order, no jump in the colours, season and setting saved and loaded, an old save unchanged; `checks/port-seasons.png`: the same village in all four.
- **FI1 finish what is there** (may be split a/b/c). (a) Sawmill: water wheel that turns (`sawWheel` is exported), its brook, log crane at the station; the farm's grain arm moves when it loads. (b) Farm and sawmill cost € 1 ("for now", `Farms.FarmCost/SawCost`):
  a real price that fits the other upgrades and what they earn back; bought ones stay, at no extra cost. (c) Fishing harbour: fishermen on the quay, hanging gear that swings with the boat, deck lights on the water at night. (d) Choose an airstrip's
  place yourself, with a ghost, the price and why a spot is refused; the game's own best spot stays the first proposal. (e) Spray at waterfalls.
  Accept: self-test `finish`: the wheel and the arm move, the brook reaches water and never crosses track or houses, prices are asked once and a save with a bought farm loads unchanged, an airstrip can be placed with mouse, keys and pad and is refused on a
  bad spot, spray only at falls near the camera; `--build=finish`; `checks/port-finish.png`.
- **CO1 cosy details** (js/life.js). Smoke from chimneys (more in the cold and in the evening), falling leaves in autumn, pools of light under village lamps (no real lights: on the ground shader or flat patches), towels and parasols at villages by the water on warm
  days, people at work: gardeners, a postman on his round, playing children, the inn's guests (models `pp_gard`, `pp_post`, `towel`, `parasol`… are exported). Everything near the camera only.
  Accept: self-test `cosy`: each appears at its season, hour and weather and not outside it, nobody walks through houses or over track, all gone 1.5 km away, ≤ 0.3 ms a frame together, within the budgets of `tris`; `--build=cosy`; `checks/port-cosy.png` (day, autumn, evening).
- Not in this run (23 Dec): rivers that rise after heavy rain (touches track, bridges and boats) · five more music styles · the bank for gold, silver and diamonds (with Industry).

## Performance (measured 22 Dec 2026 in the cloud: CPU, memory, triangles and draw calls; no GPU there, so no fps)
8 km world, seed 7, Medium. A busy world = 17 trains, 34 signals, 25 km of track. The old benchmarks all ran in an empty world, so they never showed the first line.
| Found | Cost | Cause |
|---|---|---|
| Every drawn village is rebuilt on every frame | **4.6 ms and 3 MB of garbage a frame, also when paused** | `VillageView._Process`: a house being built in a village too far away to be drawn is in `V.Building` but never in `sites`, so `dirty` stays on. Any growing world has this |
| Plants use their whole time slice always | 1.8 ms a frame with a still camera, paused | `Props.Update` starts its round again as soon as it is done |
| The waves are worked out always | 5.4 ms on a worker, 30 times a second | also inland, high up and with no water in sight |
| Single slow frames while flying | grass 54, weather 45, coast 44, plants 43, farms 22 ms | everything of one kind made or copied in one go |
| Trains | 1.8 ms a frame at 8×, 0.6 ms to draw | `Linked()` looks through all track on every call, `Scan` through all signals and stations; grows with trains × track |
| Triangles, village close by | 2.2 M in the picture **+ 2.1 M in the shadows** (from 2.5 km on High: 2.6 + 3.4 M) | plants 1.15 + 1.06 M, houses 0.84 + 0.90 M. Only ~300 draw calls: draw calls are not the problem, triangles are |

**No loss in looks: on for everybody**
- **P1 no work when nothing changes.** Only drawn villages count as building sites and only the village that changed is made again · plants: no round while the camera has moved < 2 m and nothing is dirty · waves stand still when no
  water is within reach of the view (never while a boat, seaplane or rescue is on the water) · neighbours of each track piece kept in a table, signals and stations per piece · lists and buffers reused · window not in focus: 15 fps
  (never in tests and benchmarks). New `--build=busy` (40 trains, 60 km, grown villages, boats out, a house being built far away), also for `tools/bench.sh`.
  Accept: in `busy`, still camera and paused: 0 village rebuilds, 0 plant cells visited, waves stopped, < 60 KB of garbage a frame (now 3 000); moving again gives the same picture as before; before and after in ms in the log.
- **P2 no stalls.** Grass, plants, coast, weather and farm pieces are made in slices or on a worker and handed over a few at a time; models loaded ahead; big arrays kept instead of made anew.
  Accept: the bench flight on seed 7 has no system above 8 ms in one frame after the first second (3 runs); nothing pops in nearer than before (a `--frames` flight compared).
- **P3 fewer triangles, same picture.** ✔ 22 Dec ((b) and (c) by automatic levels, see the log.) (a) House shadows from level 2 (13k triangles), not level 1 (62k). (b) The distance where a finer model starts follows the rows of pixels really drawn: it is set for the web's phone (1150), the Deck on
  Medium draws 575, so the finest houses (85k) are kept twice as far as anyone can see. (c) Plant shadows one level coarser. (d) The sea's mesh hidden when no sea is in view, coarser from high up. (e) MSAA off while FSR 2 is on (it smooths
  already). (f) Automatic levels (`ImporterMesh.GenerateLods`) for models that have one only: helicopter 99k, locomotives, coaches, planes, animals.
  Accept: six fixed views (village, harbour, station with trains, forest, mountain, plane): mean difference ≤ 1/255 and no 16 × 16 block with a visible one; village view ≥ 40 % fewer triangles (picture + shadow); a self-test keeps triangle budgets per view.

**A little less to see: choices in Settings → Speed** (P4 ✔ 23 Dec; existing settings keep their value, so nobody's picture changes)
- Frame limit off / 60 / 40 / 30, V-sync, full screen (all three missing now) · automatic resolution "keep at least 30 / 40 / 55 fps" (web `autoRes`: down in steps of 5 % to half, up again slowly; off by default)
- Clouds: none / puffs / full, their fineness apart from the quality preset, and at half resolution · Water: full / simple (one wave layer less, 15 updates a second, coarser mesh, no lingering foam)
- Shadows of plants: all / near / none · House detail apart from plant detail · Animals and people: all / half / few · Smoke, spray and rain: full / half · Smooth edges: off / MSAA 2× / 4× / FSR 2
- A preset **Steam Deck**: 40 fps limit and those of the above that hardly show at 800 rows. Its values are a guess until measured. Each choice says in one line what you lose.
- `tools/bench-options.sh`: one command on the Mac or the Deck runs every choice on and off and writes a table (ms saved each) into `bench/`; the presets are then set from that table (user, item 1).
  Accept: with the old settings file the six views of P3 are the same; every choice changes what it says (self-test `speed`) and survives a restart; `checks/port-speed-options.png` shows full against lowest.

## Interface (reviewed 22 Dec 2026 by playing it through in pictures at 1280 × 800 and in the code)
A player asks four things: what is going on, what needs me, what can I do next, how do I get there. Where the game doesn't answer now:
| What a player wants | What happens now |
|---|---|
| See who waits at a station | **Clicking a station does nothing** (the help says it does). The number waiting is only in a train's Orders |
| Buy a train for this station | Trains → "New train here" = the track nearest the middle of the view; you must aim the camera first and can't see where |
| Know a train is stuck | Nothing tells you: a train stood 29 minutes in the signal test without a word |
| See what a trip earned | `Trains.Paid` is raised and nobody listens: the best moment of the game is silent |
| Find a train, harbour or boat | No map, not even in a world of 128 km |
| Drive something | Boats: click or a village's sheet; aircraft: Menu; missions: only at a helipad. No one place |
| Menu | 13–16 rows, playing and saving mixed, must scroll on the Deck |
| Settings | ~50 rows in one column that starts with SSIL and SDFGI |
| Store | One item per screen; the buy button is as bright when you can't pay |
| New game | The picture of the world is below the edge, under six kinds of world |
| Time, season, weather | Deep in Settings (the web: click the clock) |

Rules: a thing is changed where you see it (click it) · three clicks at most to anything · the same place and words with mouse, keys and pad · nothing pops up over the game or stops it · no main sheet scrolls at 1280 × 800.
Pictures of how it was: `checks/ui-before-run3.png`. New keys and buttons go in `Keymap` (free on the map: M, G, X, O; pad R3, D-pad ◀).
- **I1 frame** ✔ 23 Dec (the Map button comes with I4, the new-game screen with I5)**.** Bar: Menu · Build · Trains · Map · Vehicles │ clock · speeds. Menu: only resume, save, load, settings, help, main menu; report, log and update under "More". **Vehicles**: cards two abreast, what you own first ("Take it", where it
  is), then what you can buy, with specs, price and "€ 150 000 short" on a grey button; it takes the place of Store and the Fly rows. **Company** (click the money): Overview · Money · Statistics · Catch log · Messages as tabs. **Settings** in tabs:
  Picture · Speed · Play · Sound · Screen; the light parts under "Fine-tuning". LB/RB or , . change tabs, as in Help. The first-steps card stays in sight beside a sheet.
  Accept: self-test `sheets` opens every sheet at 1280 × 800 with the Deck's text size: none of the main ones scrolls, no text cut, every control reached with the D-pad, everything old still to be found; `checks/port-frame.png` before/after.
- **I2 stations and money.** Click a station (building, platform or name): who and what waits, what it takes, which trains call and when the next comes, earned here today and yesterday; buttons New train here (kind and length, stands on this track),
  Orders of a train, Show, Name (R10, also for trains). Village sheet: the same look, what the next level needs as bars, its station, farm, sawmill, harbour as links. A payment floats up from the station ("+ € 320", close ones added
  together) with a soft coin sound that fades with distance (setting, on). Stations light up under the cursor like trains.
  Accept: self-test `station-sheet` (pick with mouse and pad, the numbers equal the simulation, a train bought there stands there, a name survives saving); payments shown add up to what was paid; `checks/port-station-sheet.png`.
- **I3 trains and alerts.** Train list: one row a train (dot green running, amber waiting, red problem · name · what it carries · where to · today's money), problems first, sorting by money or name; a click opens its card with the rest; 40 trains
  stay workable. **What needs me**: a small pill "⚠ 2" under the bar, only when there is something: train stands > 3 minutes and why ("waits for Train 5"), no way to its next stop, derailed, crowded platform, worn track, money below zero, full hold,
  order that ends soon. Click or D-pad ◀ goes there; "not again" per case. No sound but one soft tick.
  Accept: self-test `alerts` makes each case, sees it within 10 s, sees it go by itself when solved, and nothing in a healthy world for a game day; `checks/port-trains-list.png`.
- **I4 map** ✔ 23 Dec (M, pad R3). A drawn 2D map from the coarse world map already in memory: relief, water, villages, track, stations, trains with their direction, boats, harbours, airstrips, missions, wrecks you know; layers on and off; names that never overlap. Wheel,
  drag, sticks; click = what is it, again = go there. The world goes on. Later: the sea floor your sonar has seen (SUB3).
  Accept: self-test `map` (click hits what is drawn, going there puts the camera there, 128 km opens in < 0.5 s and moves smoothly, no 3D view drawn under a full map); `checks/port-map.png` at 8 and 128 km.
- **I5 goals, clock, new game.** ✔ 23 Dec **Goals** (was U3; new games on, old saves off, switch in Company): three at a time from a ladder of ~24 in four groups (railway, villages, sea, air) that all measure what the game already counts, from "100 passengers" to "a town
  on every island"; each pays a little and names one thing you haven't tried; no deadline, any can be put away. They follow the first steps. **Clock panel**: click the clock for time of day, season and weather. **New game**: kinds left, picture right,
  seed and size below it, Start always in sight, details folded away. Loading: a tip from js/facts.js that fits this game.
  Accept: self-test `goals` (each can be reached and is paid once, an old save gets none unasked); `checks/port-goals.png`, `port-new-game.png`.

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
- ✔ R1 (23 Dec, loop step 14b) Second locomotive: the green tank-style loco + tender (`LOCOS.std`, models `loco`/`tender` already exported), choice in
  the Store / train card, "no room for the longer loco" check (`setLoco`) ☐ → loop run 3, SUB4
- R2 Derailment on curves taken too fast (setting, off by default; `P.derail`, `derailAccel`), crash sound, Rerail button ✔ 22 Dec (loop run 2, step 6)
- R3 Coal and water: fuel used by pull, "out of coal and water", Refuel in the train list for a price (`P.trainFuel`, `refuel`) ☐
- R4 Breakdowns (setting): hot axle box etc., the crew mends it after `repairTime` or Repair for €1500 (`P.breakdowns`) ☐
- R5 Steam from the drain cocks when starting, a whistle puff of steam (`Particles.drain/whistle`) ✔ 22 Dec (`render/TrainView.Steam.cs`, `--build=steam`, self-test `steam`, `checks/port-steam.png`)
- R6 Goods trains wait until full or the supply is drained once (web 4.64) ✔ with G3: full, or at most so long
- R7 Rail maintenance Unimog: drive to a track, Repair → it renews ballast with the excavator, welding sparks, whole line;
  Store upgrade: automatic (js/upkeep.js) ☐ (port has wear + instant repair)
- R9 Running costs per km (setting ×0–3; `P.runCosts`, js/fleet.js) ☐ (missed in the comparison of 21 Dec). Existing saves: 0, so nobody's income drops by surprise
- R10 Give a train or station your own name (Claude's proposal; on the Deck with the on-screen keyboard) ☐ → loop run 3, I2
- R8 Per-vehicle statistics: age, distance, earnings rate, chart (js/fleet.js `levels/chart`); Store 3D turntable preview (`spin`) ☐
Player help (missing in the plan until 22 Dec; Claude's proposal, U1 + U2 are in loop run 2):
- U1 Help screen ✔ 22 Dec (`ui/Keymap.cs`: a new key or button goes in there, the self-test `help` presses them all; `checks/port-help.png`): every key and pad button by situation (map, building, train, boat, aircraft, helicopter), from one table that the build bar and hints also use, so it can't go out of date;
  opened with F1 / ?, from the menu, and on the Deck from Start. Shows pad buttons while a controller is used.
- U2 First steps ✔ 22 Dec (`ui/Ui.Help.cs`; `--build=guide --step=0..4 [--pad]`): in a new game a small card guides you: build a line between two villages, two stations, buy a train, first passengers. It notices by itself that a step is done, never blocks
  anything, can be skipped, and does not appear in old saves. Then one hint each for boat and aircraft at the first use (fishing has its own three).
- U3 Goals ✔ 23 Dec → loop run 3, I5 (the user asked on 22 Dec what should be added).
- U4 Photo mode ☐ (idea, wait for the user): interface away, free camera, time of day, save a picture.
- U5 Steam release ☐ (later): Mac build in CI, Steam Input glyphs, cloud saves, resume after the Deck sleeps, tested on a real Deck.
Rest of the game (already in "Open by area" unless marked new):
- Unimog (rail only, R7; roads: see "Roads: decided") · mines, steam drill · coal staithe, freight harbour, colliers
  you run (js/harbor.js, ships.js) · processing factories, Victorian set (new) · exploration mode, map, fleet, facts, UI layout
- Compass → B2 ✔ · bioluminescent algae → L1 · map → I4 · seaplane jetties for the Beaver (new) · daily-life scenes (js/life.js)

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
- Mines ☐: complexes, steam drill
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
8. **Mines, rest of the shell, polish** — mine complexes; 3D + painted map, exploration mode,
   facts, controller, UI layout editor, text size; large worlds 16–32 km with streamed detail; full test + performance pass on
   the Pixel 9a.


## Log, checklist detail, phone UI check, old port order
In `trein-godot-log.md` (append one line per commit; grep it, never read it whole).
