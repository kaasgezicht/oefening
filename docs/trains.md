# Real engines behind ours (research for steps 13C–13F, 26 Dec 2026)
Sizes in mm unless said otherwise. *Assumed* = no source found, a usual value. [n] = source at the end.

## Which engine is which
| Ours | The real one | Why |
|---|---|---|
| Black Pacific | **German class 01**, number 01 118 (our web model's plate; a museum engine) | same wheels, rods and look |
| Green engine | **Dutch NS 3700 "Jumbo"**, 3737 in the Railway Museum in Utrecht | 4-6-0 like ours, 72 t like ours, and our villages have Dutch names |
| Covered wagon, mail van | German standard wagon **A2** (G 10) | two axles; over 120,000 built |
| Open and timber wagons | German standard wagons **A10** (Om 12), A5 with stakes | two axles, wooden sides 1,550 high |
| Coaches | none fits: ours is 15 m on bogies | details from real wooden coaches, length stays (platforms and saved trains hang on it) |

## Sizes
| | Class 01 [1][2] | Our 01 now | NS 3700 [3] | Our green now |
|---|---|---|---|---|
| Length over buffers, with tender | 23,750 (T 32 tender), 23,940 (T 34) | 23,200 | 18,480 | 17,000 |
| Height | 4,550 | 4,620 (chimney) | 4,520 | 3,950 |
| Driving wheels | 2,000 | 2,000 | 1,850 | 1,600 |
| Leading / trailing wheels | 1,000 (850 up to 01 101) / 1,250 | same | 915 / none | 900 |
| Cylinders: number, bore × stroke | 2, 600 × 660 | stroke 660 | 4, 400 × 660 | no rods drawn |
| Boiler pressure | 16 kg/cm² | | 12 kg/cm² | |
| Weight of the engine | 111.1 t | 108 t | 72 t | 72 t |
| Tender | four axles, 1,000 (*assumed*) | | 43 t, wheels 1,220, three or four axles | |
| Top speed | 120, later 130 km/h | | 110 km/h | |

**Class 01, axle by axle** (dimensioned drawing, public domain: `docs/ref/br01-side.png` [2]): buffer 650 · 1,000 to axle 1 · 2,200 · 1,800 · 2,300 · 2,300 · 3,800 · 900 to the frame's end · 150 gap · 1,170 to the tender's axle 1 · 1,900 · 1,900 · 1,900 · 1,130 · 650 buffer.
Measured in that drawing (± 30), x forward from the middle driving axle, height over the rail: chimney and cylinders x 5,100, chimney top 4,550 (ours stands 800 too far forward) · smokebox front 6,500 · boiler axis 3,100 high, radius 1,040 · feed dome x 1,970, sand 670, steam −730, tops 4,320 · running board 2,210 high · smoke deflectors x 3,600 to 7,400, 2,220 to 3,630 high · cab x −5,230 to −6,950, roof 4,250 · tender body 2,980 high, coal 3,930 · buffers 1,025 high.
**Wagons** [4]: A2 9,600 over buffers with brakeman's cabin, axles 4,500 apart, 15 t load (ours 10,100, the distance our couplings ask, and 4,500). Hopper and stake wagon keep 5,600. Hopper: no source, the shape of the web version. No open A10 yet: the game has no cargo for it.
**Coaches** (13C3): no single real one; 15 m is the game's own length. Usual sizes of wooden bogie coaches around 1910: body 2.84 m wide, wheels 1.0 m, bogies 2.1 m, buffers 1.05 m up and 1.75 m apart (as on both engines), clerestory roof, open balconies, truss rods. Class numbers: 2, and 1 for the royal ones.

**NS 3700, axle by axle** (13C2): no dimensioned drawing found. Worked out from a photo of 3737 seen from the side and behind [8]: where the eight wheels begin and end, with their known diameters, fixes the perspective; the fit is within 3 pixels (± 0.1 m): tender 1.9 · 1.9 · 2.85 to the last driving axle · 2.1 · 2.1 · 2.45 · 2.2. With 1.45 m in front and 1.56 m behind that makes the 18.48 m of [3]. Heights from a front photo [9]: boiler axis 2.88, radius 0.80 (*± 0.05*), running board 1.72, coal walls 3.3.
Colours in the museum: olive green, black smokebox with a bright door ring, copper chimney cap and pipes, brass dome, bands, lamps and splasher rims, red beam "No 3737". Ours is a little brighter. *Assumed*: all four cylinders drive the first axle, valve gear inside.

## The motion (class 01)
Two cylinders, cranks a quarter turn apart; Walschaerts (Heusinger) gear. `python3 tools/valve_gear.py` works out every joint and checks it.
| Part | Length | From |
|---|---|---|
| Crank | 330 | half the stroke [1] |
| Connecting rod | 3,600 | drawing |
| Expansion link: trunnion x 2,200, 1,820 high; foot 450 below | | drawing |
| Radius rod | 1,870 | drawing (link to combination lever) |
| Return crank's circle 200, eccentric rod 2,240 | | drawing; rod worked out so that the link stands upright at both dead centres |
| Combination lever 1 : 7.67 | | = half stroke : (lap + lead) [5] |
| Lap 38, lead 5; die block ± 200 | | *assumed* |

The eccentric rod slopes up 9.5°, so the return crank's pin stands 90° off **that slope**, not off the level (in the web version it is off the level: its link hangs crooked at the dead centres).
| Reverser | Steam during | Valve travel |
|---|---|---|
| full forward (start) | 83 % of the stroke | 202 |
| half | 58 % | 126 |
| quarter (at speed) | 30 % | 97 |
| middle | 6 % | 86 = 2 × (lap + lead) |
| full back | 84 % | 199 |

The table is the usual sum for a lever that hangs straight. With the levers as they really stand (`lever()`: radius rod, combination lever 1,160, union link 490) the valve travels 178 mm at full forward and the lead changes by 1.6 mm at most. The game draws that: `motion()` in `game/shaders/web_veh.gdshaderinc`, the same sums for the checks in `render/Motion.cs`.
The lead is the same in every position. Forward the die block sits below the trunnion, backward above it. In real use 75–80 % at a start, 20–40 % at speed [6].
NS 3700: four cylinders; inside and outside cranks opposite each other (*assumed*), so its beats fall together: also four a turn. Four small beats sound softer than two big ones.

## Steam: when from where
- **Chimney**: one puff at each end of each stroke, 4 a turn. Beats a second = 4 × speed ÷ wheel circumference: class 01 0.9 at 5 km/h, 8.8 at 50, 17.7 at 100; NS 3700 1.0, 9.6, 19.1. Above some 12 a second the ear hears a roar.
- **Cylinder cocks**: open at a start after standing (water in the cylinders), a jet at the side of the working end, closed after a few turns.
- **Safety valve**: standing or coasting with a big fire. **Drifting** (regulator shut): no puffs, a thin haze, rods clank.

## Sound
How it follows from the driving [6][7]: long cut-off = steam leaves with pressure = loud, sharp bark; short cut-off = soft and quick; regulator shut = silence but for rods and rails. Loudness follows pull, not speed. A bigger smokebox gives a lower note. Worn valves make beats uneven: a nice sign of a train that needs its depot (13F).

Recordings whose licence was read on their own page (Freesound number; CC0 = free, BY = free with the name):
| Number | What | By | Licence | Length |
|---|---|---|---|---|
| 125211 | GWR Hall 4-6-0 leaves Moor Street: whistle, steam, first beats, coaches | keithpeter | CC0 | 1:30 |
| 470646 | steam train passes, stereo | ralph.whitehead | CC0 | 1:48 |
| 575545 | steam train rolls by far off, wind in trees | Andy_Gardner | CC0 | 2:41 |
| 188240 | whistle | gadzooks | CC0 | 0:17 |
| 170465, 170464 | departure and whistle, Ghent | eliasheuninck | BY 4.0 | 1:30, 0:06 |
| 321180 | BR 4MT departs | lwalker101 | BY 4.0 | 1:31 |
| 726215 | City of Wells (three-cylinder Pacific) departs, Ramsbottom | see page | BY | 2:03 |
| 94216, 119125 | Ffestiniog: starts uphill, coasts to a stop; passes left to right | Benboncan | BY 4.0 | 2:12, 1:28 |
| 248098 | GWR 3205 | Keith Selmes | BY 4.0 | 0:34 |
| 855534 | riding in a steam train | kevp888 | BY | 17:55 |

| 640448 | Loud metal slamming (train) | KandiKlover | BY 4.0 | 0:30 |
| 41347 | Douro line, departure | amabok | BY 4.0 | 0:38 |
| 103011 | Aldershot station | Liam125 | CC0 | 10:17 |

**Not allowed** (NonCommercial): 274966, 332413, 326375, 273536, 240247, 273818, 265603, 237561, 274964. **Not found** (13E1 searched again): air pump, injector, wheel squeal, couplings, guard's whistle by themselves under a free licence.

**In the game** (13E1, `render/TrainSound.cs`): the four nearest trains within 900 m have a voice. Two sets of eight beats, bark (hard) and puff (light), mixed by `Train.Work` (pull as a share of the most it can). A frame comes too seldom to start a beat on time: `BeatClock` works out when the wheel gets there and cuts the silence before the beat to fit (self-test: 1–2 ms off on level track, under 10 on a short hilly line; only a dead stop at the end of the track can prove one beat wrong). Above 22 a second every second beat is left out.

On the line (13E2, `TrainSound.Line.cs`), all heard at the vehicle nearest the camera: joints every 18 m, each axle of the two nearest vehicles (a coach: da-dum, da-dum, 2.5 m and 7.3 m apart); rolling by speed; hollow on bridges, most on steel and timber; tunnels ring, and from outside are 12 dB fainter; flanges squeal below about 300 m radius from 15 km/h, a quarter of it in rain; brakes squeal below about 25 km/h; couplings tighten one by one at a start; the pitch shifts as a train passes, not when riding along.

At a stand (13E3, `TrainSound.Stand.cs`): doors 0.8-2.2 s after the stop and 4.4-2.7 s before leaving, the guard 2 s before (trains with coaches only); air pump from 2 to 13 s, injector at 15 s, safety valve from 20 to 28 s at one stop in three, all again after 90 s. A machine-driven train gives a short whistle about 7 s before a tunnel, a level crossing or a station, at most once in 15 s. To listen without playing: `--headless -- --shot=x --build=journey --record=<file.wav>` (2.5 min, real time; beside it a list of what sounded when).

## Sources
1. Wikipedia: [DR-Baureihe 01](https://de.wikipedia.org/wiki/DR-Baureihe_01), [DRG Class 01](https://en.wikipedia.org/wiki/DRG_Class_01)
2. Drawing of 01 005 with T 32 tender: Wikimedia Commons, [BR 01 005, Seitenansicht.png](https://commons.wikimedia.org/wiki/File:BR_01_005,_Seitenansicht.png), DEWAG, drawn by W. Dietmann, public domain
3. Wikipedia: [NS 3700](https://nl.wikipedia.org/wiki/NS_3700); [Spoorwegmuseum, NS 3737](https://www.spoorwegmuseum.nl/en/ontdek/de-collectie/our-trains/ns3737-de-jumbo/)
4. Wikipedia: [Verbandsbauart](https://de.wikipedia.org/wiki/Verbandsbauart)
5. Wikipedia: [Walschaerts valve gear](https://en.wikipedia.org/wiki/Walschaerts_valve_gear)
6. Wikipedia: [Cutoff](https://en.wikipedia.org/wiki/Cutoff_(steam_engine)); Trains Magazine: [What makes a steam locomotive chuff sound?](https://www.trains.com/?p=194527)
7. Trains Magazine: [Spacing of steam chuffs](https://trains.com/?p=39527)
8. Het Utrechts Archief 155457: 3737 behind diesel 2234, Wikimedia Commons, CC BY 4.0 (looked at, not copied)
9. Spoorwegmuseum Malieveld loc 3737.jpg, Wikimedia Commons, CC BY-SA 4.0 (looked at, not copied)
