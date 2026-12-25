# Railway style: how lines are laid here (RW3, 24 Dec 2026)

Rules with numbers for the routing (RW4), the shape of the line (RW5) and the dressing. `[n]` = source below, read at the source unless it says otherwise;
**ours** = no source gave a number, or the game needs another one, with the reason. Lengths in metres, ground from the rails up.

## A. Routing (RW4)
| # | Rule | Number in the game | Where it comes from |
|---|---|---|---|
| A1 | Cutting first, tunnel when it gets too deep | cutting to **9.5** deep (at most 11), deeper = tunnel; Tunnels: 8 | The old engineers' rule is 60 ft, 18 m [1][2]; with modern prices 36–44 m in rock [3]. **Ours** is lower (12 at first, 9.5 after looking at routes in RW4): ground cells of 4–8 m make an 18 m cutting a scar some 60 m wide |
| A2 | A tunnel starts where the cutting reaches its depth, not at the foot of the hill | mouth where the ground is **8–12** above the rails | Same rule draws the ends of the tunnel [2]; cover over a portal ½–1 × the bore [4] (bore 6: 3–6 above the roof) |
| A3 | A low hump is cut through, not tunnelled | no tunnel where the ground stays under **12**, or shorter than **60** | "Should the ground rise only a few feet above the line, continue the open cut" [2]; a hill hardly higher than the train looks wrong in models too [10]. 60 m is **ours**: about one train |
| A4 | Portals square to the slope | aim **under 30°** from straight up the hill, never over **60°** | "As much as possible perpendicular to the natural slope", against lopsided pressure and slides [4]. The degrees are **ours** |
| A5 | Portals in a hillside that goes on rising | ground rises at least **1 in 4** over the first 24 m | The hill must climb on above the portal [10], and explain why the line goes in [11]. The number is **ours** |
| A6 | One long tunnel, not a string of short ones | under **60** of daylight between two tunnels: join them, or stay outside | **Ours**; a price per portal does it. Exception: cliffs and coast, one gap with a view is a treat (B6) |
| A7 | No dip inside, never quite level | one slope, or up to a top and down again; at least **0.2 %** | 0.25 % and no low points in cuttings and tunnels [5]; Simplon 1 in 500 "the minimum for efficient drainage" [2]; Gotthard climbs 6 ‰ to its top and falls 2 ‰ [6] |
| A8 | Long even grades, no saw teeth | same slope from bottom to top; each change of grade has a price | "Of the same slope from bottom to top … sawtooth profiles avoided … aesthetically unappealing" [5] |
| A9 | Easier grade in curves | limit less **0.4 %** at 150 m, 0.2 % at 300 m: 500 / (R − 30) ‰, above 300 m 650 / (R − 55) ‰ | Röckl's formula [7]; the article warns it is rough. A price, not a ban, so tight sites stay possible |
| A10 | Cut and fill in balance | what comes out of the cuttings goes into banks nearby; small price on the difference | [3][8] |
| A11 | Bank low, viaduct high | bank to **5** now, at most **9** | 9 m is the advice for banks in Vietnam's railway study [9]. **Ours** stays at 5 (`BridgeMin`): viaducts are the prettier choice and the ground cells are coarse |
| A12 | Bridge square over water, at a narrow place | aim under **20°** off square; price for each metre over water | Shortest bridge; the 20° only seen in a search summary, not at the source. So a guide, not a rule |
| A13 | Height is won by length, not by steepness | when straight on is too steep: along the valley side, a horseshoe, then a spiral (R at least the limit) | Albula: 417 m up in 6.5 km as the crow flies, made 12 km longer, five curved or spiral tunnels, four viaducts, never over 3.5 % [6]. Semmering: 60 % of it at 2–2.5 %, curves down to 190 m [6] |
| A14 | A long tunnel must earn its place | takes a tunnel over **600** only if it saves at least its own length, or height that must be climbed and lost again | Base tunnel against mountain line: Gotthard's old spirals against the new low route [6]. The number is **ours** |

The four choices: **Scenic** follows A13 before A14 (round the hill, viaducts, short sensible tunnels) · **Direct** the other way round · **Tunnels** cutting only to 8, tunnels half the price · **Surface** no tunnel unless there is no other way.

## B. Shape of the line (RW5)
- B1 **Wide flowing curves instead of long straights**; they look more real and make the world look bigger [12]. Never a long straight along the coast or the foot of a hill: let it swing with the land [12][13].
- B2 **Easement at every curve**, drawn and driven: the curve tightens gradually and the lean grows along with it [7][12]. Length **ours**: 20 m at 150 m radius. **In the game** since RW5b as a lean only (`rail/Lean.cs`): up to 5° at 150 m, over 24 m, flat in switches and at platforms. The sideways shift of a real easement would be L² / 24 R = 0.11 m there: nobody sees that, so the line itself stays as it is.
- B3 **Opposite curves**: at least one long coach of straight between them [12] = **24 m**, or let the two easements touch [5]. **In the game** since RW5a (`rail/Flow.cs`): of 100 journeys, too close together in Scenic 13 → **3.7 %** (measured just before the last change: Direct 6.1 %, Surface 3.5 %) of the times one curve follows another; at most 5 % (Scenic) and 8 % is checked.
- B4 **Grades start and end softly** [12]; in the game at most 2.5 % change in 4 m (self-test `network`), and since RW5c 1.25 % wherever there is room (`SoftBend` in `rail/Shape.cs`; 100 Scenic journeys: never more).
- B5 **Viaducts**: even arches of **10–20 m** on slim piers: Ouse 9 m, Ribblehead 14, Glenfinnan 15, Landwasser 20 [6]. Piers taper: at Ribblehead 1.8 m at the top (a seventh of the span), 4 m at the foot, every sixth pier half as thick again [6]. Curved viaducts are the famous ones: Landwasser R 100, Glenfinnan R 241 [6].
- B6 **Now you see it, now you don't**: visible, hidden, visible again makes a line go somewhere [13]. A tunnel that opens on a bridge or a bay is the best moment there is (Landwasser runs straight from the viaduct into the cliff [6]). But keep it short: the engine should come out about when the last coach goes in [14]; so in Scenic most tunnels **60–300**.
- B7 **One place on several levels**: the church of Wassen is seen three times from the train, from below, level and above [6]. Reward a line that passes above or below itself at least 15 m apart.
- B8 **Two lines at different heights side by side**: far enough apart for a natural slope, no sheer wall between [12]: **1.5 ×** the difference in height.

## C. Models and dressing (RW5)
- C1 Portal: plain, bold and heavy; "plainness combined with boldness" is the elegance of a tunnel mouth [2]. Wing walls in soft ground, only a stone face in rock [2]. Rock, bushes and grass up to the stone, nothing that floats [11]; the lining goes on inside, never a flat black hole [11]. In the game: `DressView` (22 places along the wing walls, 7 on top; what stands in a train's way or in water is left out).
- C2 Material belongs to the land: Brusio was built of local stone wherever that was possible [6]. Stone in rock and mountains, brick in lowland and villages, steel where the span over water passes 20 m, timber for low and cheap. **In the game** since RW5d (`rail/Viaduct.cs`): steel over more than 24 m of water that is a third of the bridge (or 60 m), a truss when low, girders when more than 9 m above it; timber up to 7.5 m high and 45 m long; else stone where the land within 260 m differs more than 100 m in height, and brick elsewhere.
- C3 Cutting and bank slopes: earth **1 in 1.5**, rock nearly upright [3]. High slopes get grass, bushes and here and there a rock.
- C4 The line and the land were one design at Semmering: contemporaries called it "landscape gardening" [6]. When in doubt, move the line, not the hill.

## Today against the rules (self-test `routes --routes=100`, 4 %, 150 m, before RW4)
| | Scenic | Direct | Tunnels | Surface |
|---|---|---|---|---|
| found, of 100 | 91 | 92 | 87 | **41** |
| tunnels, of which under 60 m | 145, 40 | 171, 48 | 157, 25 | 54, 37 |
| length least / middle / most, m | 24 / 92 / 2382 | 24 / 128 / 2936 | 22 / 384 / 2292 | 26 / 54 / 302 |
| portals more than 45° off square | 42 % | 55 % | 46 % | 31 % |
| hill behind the portal rises less than 1 in 4 | 45 % | 53 % | 43 % | 50 % |
| tunnels with a dip | 3 | 2 | 2 | 0 |
| opposite curves too close together | 217 of 1561 | 233 of 1049 | 134 of 776 | 189 of 1074 |
| gaps under 60 m between two bridges | 32 | 66 | 39 | 20 |

Scenic also has 51 of 145 tunnels that are under 60 m or never have 12 m of ground over the rails, and 24 % of its portals are more than 60° off square.

**Targets for RW4** (same 100 routes, Scenic): tunnels under 60 m or never 12 m deep: 51 → **0** · portals more than 60° off square: 24 % → **at most 5 %**, more than 45°: 42 % → **at most 15 %** · hill behind the portal under 1 in 4: 45 % → **at most 15 %** · dips and gaps under 60 m between tunnels: **0** · gaps between bridges: 32 → **at most 10** · found: at least 91, Surface clearly more than 41 or a clear word why not · search time at most 1.3 ×.

## After RW4 (measured 26 Dec; same 100 routes, 4 % and 150 m; between brackets: before RW4)
| | Scenic | Direct | Tunnels | Surface |
|---|---|---|---|---|
| found, of 100 | 97 (91) | 93 (92) | 92 (87) | 94 (41) |
| length against the crow's flight | 1.28 | 1.16 | 1.16 | 1.31 |
| tunnels, of which under 60 m | 97, 1 | 87, 1 | 92, 1 | 53, 1 |
| portals more than 45° / 60° off square | 14 % / 4 % | 14 % / 7 % | 14 % / 7 % | 14 % / 4 % |
| hill behind the portal rises less than 1 in 4 | 14 % | 17 % | 17 % | 20 % |
| tunnels with a dip; gaps under 60 m between tunnels | 0; 0 | 1; 0 | 0; 0 | 0; 0 |
| money each, million | 1.16 (1.55) | 1.93 | 2.20 | 1.20 |
| a search, ms (4 at once, cloud machine) | 1255 (970) | 1962 | 1818 | 1842 |

How: the prices of `Works.cs` in every choice; a coarse map of the cheapest way to the destination, with heights and headings (`Compass.cs`), that the search follows; in a hill or over a valley the line may also run level or go down; afterwards the best heights over the whole line (`Works.Heights`), with a least length for tunnels, daylight between them and no dips.
Direct is tuned on purpose for the shortest line, so it takes long tunnels; Scenic winds and is cheapest after Surface. The one short tunnel in each column is the same journey (Big islands 19), to a narrow spur where no line does without; the game says so.
Steep journeys (26 Dec): the careful search drowned in lines that cost the same, and an old greedy one then drew viaducts over dry hillside. Now a second and third try follow the coarse map more eagerly, and the map looks wider when the height asks for a longer line.

## Sources (read 24 Dec 2026)
1. H. J. Pragnell, *Early British Railway Tunnels*, thesis, University of York, 2016 (quotes F. Bond Head, 1849): https://etheses.whiterose.ac.uk/id/eprint/16826/
2. C. Prelini, *Tunneling: a practical treatise*, chapter 1 and "Entrances": https://archive.org/details/tunnelingpractic00prel
3. Hot Rails, *Earthworks*, 2014 (cost of cutting against tunnel, slopes, balance): https://hotrails.net/2014/09/earthworks/
4. California High-Speed Rail, TM 2.4.5 on tunnels (portals, cover): https://hsr.ca.gov/wp-content/uploads/docs/programs/eir_memos/Proj_Guidelines_TM2_4_5R00.pdf
5. California High-Speed Rail, TM 2.1.2 *Alignment design standards*: https://hsr.ca.gov/wp-content/uploads/docs/programs/eir_memos/Proj_Guidelines_TM2_1_2R00.pdf
6. Wikipedia: Albula Railway, Semmering railway, Gotthard railway, Brusio spiral viaduct; Landwasser, Glenfinnan, Ribblehead and Ouse Valley viaducts
7. Wikipedia: Curve resistance (railroad), Track transition curve
8. Wikipedia: Cut (earthworks)
9. JICA, railway study Vietnam, chapter 4: https://openjicareport.jica.go.jp/pdf/12345716_02.pdf
10. Model Railway Engineer, *Guide to making model scenery*: https://modelrailwayengineer.com/model-railway-scenery-cheap-how-to-rivers-hills-rock-faces-lakes-cuttings/
11. Trainaholics Anonymous, *Realistic mountain tunnels*: https://www.trainaholicsanonymous.com/blog/how-to-build-realistic-mountain-tunnels-on-a-model-railroad
12. NMRA, *Beginner's guide part 2, layout planning*: https://www.nmra.org/beginners-guide-part-2-layout-planning
13. Building Your Model Railroad, *Scenery* and *Tunnels*: https://www.building-your-model-railroad.com/model-railroad-tunnels.html
14. Gateway NMRA, *Designing model railroad operations*: https://www.gatewaynmra.org/1999/designing-model-railroad-operations/

Not readable from here, so not used: FHWA Road Tunnel Manual, F. Leonhardt's *Aesthetics of bridge design*, PWI *Rail alignments for new railways*, the UNESCO pages. The West Highland article has nothing on how the line was laid; only its viaduct is used.
