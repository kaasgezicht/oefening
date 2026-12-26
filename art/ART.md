# How Trein's models are made — and why (read before writing or changing a model)

## The rule: shape in the mesh, surface in the shader
Geometry is only for what changes the outline or catches the light as a form: roof shapes, chimneys, spires, columns, window
recesses, big soft (bevelled) edges, the canopy's zigzag valance. Everything that is surface — brick courses and mortar, slates,
stone joints, timber grain, flagstones, clay texture — is drawn by `game/shaders/model.gdshader` from the material number the
bake writes into the vertex colour's alpha (`kit.MATS`, palette name prefix → number; 1 brick, 2 slate, 3 stone, 4 wood, 5 tile,
6 paving, 7 iron, 8 glass, 9 plaster; 2 is drawn as black shingles). The patterns are **pre-computed textures**, not maths per pixel: `art/textures.py` makes
`game/textures/surfaces.png`, a texture array with one seamless 512² layer per material (RG surface slope, B brightness, A joint
mask; tile sizes in `TILE`, mirrored in the shader). The shader does one lookup. A new kind of surface = a new number in
`kit.MATS`, a new layer in `textures.py` (+ `TILE` in both files, `slices/vertical` in the `.import`), not more triangles.
After changing `textures.py`, run it and commit the PNG (CI does not run it).

Cheapest to most expensive for the phone: few triangles + textures (this) < few triangles + patterns computed per pixel (the
first try: several noise evaluations ×3 for the bump) < detail as triangles (the very first station).

## Why this is better than modelling the detail (5 Dec 2026: station 270k → 67k raw, 78k baked; grand 169k → 103k)
- **Triangles cost more than once.** Each is transformed for the picture and again for every shadow cascade (2 on the phone).
  Shader detail costs only for the pixels it covers, once.
- **Tiny triangles are wasted on the phone's GPU.** Mali shades pixels in 2×2 blocks per triangle; a brick or slate modelled as
  geometry is a few pixels big at game distances, so most of that work is thrown away, and it shimmers. The shader's patterns
  fade to their average colour where they would shimmer (`fwidth`), and the bumps fade out by 80 m.
- **Detail no longer depends on the mesh.** Joints are as sharp on a wall split every 2 m as on one split every 0.4 m, so the
  shading bake needs far fewer vertices (`BAKE_EDGE` 1.5–2 instead of 0.4, which had made a 600-triangle piece 4 000).
- **Faster work.** Big bakes 1–2.5 min instead of 6–13; smaller files and memory; one material for every model.
- **Proven look.** The patterns follow the web version's house-kit shaders, which the user approved.
The price: one texture lookup per pixel (about 12 MB of video memory, lossless; ASTC compression later if memory is tight), and
up close there is no real relief at silhouettes. Both are judged on the Pixel 9a with the performance line, not assumed.

## Budgets scale with size and with how often a model is drawn
A fixed triangle count per kind of model is meaningless: a 39 m² cottage and a 290 m² station are not comparable. Budget the
**density** of the nearest detail level, triangles per m² of footprint (the building and anything attached to it):
- one-off buildings (stations, factories, harbour works): ≤ 350 /m² — station 78k / 245 m² ≈ 320 ✔, grand 103k / 290 m² ≈ 355 ✔
- buildings drawn many times (village houses, farm sheds): ≤ 300 /m² — the cottage is 88k / 39 m² ≈ 2 250 ✘ (target ≈ 12k)
- pieces repeated along a line (platform pieces, fences): ≤ 200 /m² — platform piece 0.4–3k / 16 m² ✔
- trees, bushes, rocks: judged by count in view (thousands of copies); keep the nearest level as now and rely on detail levels.
Detail levels: about ⅓ and ⅒ of the nearest (`LODS`). These densities are a starting point; the hard limit is the plan's
**≤ 1.2 M triangles in view** on the phone, read from the performance line in a busy view (town + station + forest). If that is
exceeded, tighten the densities of whatever is drawn most often first.

## How to work on a model
1. Look for an existing helper or model to extend (`ART`-level helpers in `art/lib/kit.py`, building parts in
   `art/models/station.py`); variants are parameters, not copies.
2. `python3 art/build.py <model> --count` → triangles per colour, no bake. Compare with the density budget; if over, find the
   biggest colour and fix what makes it (usually a helper default: bevel steps, curve resolution, sides of rods).
3. Bake once (`python3 art/build.py <model> --samples 16`), look at the preview, import, one in-game screenshot.
4. To check what the shader receives, render the material numbers as false colours in one wide shot, then revert.
5. Flicker check: `python3 art/build.py <model> --zfight` lists faces of different pieces that lie in the same plane, face the
   same way and overlap (the GPU cannot tell which is in front, so they flicker). Fix every visible one: move one piece 1–2 cm
   or give it a different thickness. Pairs pressed against a wall or inside another block are never seen and can stay.

## Flicker: what causes it (6 Dec 2026, station)
- Same-plane overlaps: window glass box and its round head both 2 cm proud; crossing glazing bars equally deep; plinths and
  bands of two walls meeting at a corner; a clock dial flush with its stone; the two bargeboards at a gable apex.
- Detail smaller than a pixel: roofs made of slate courses 2 cm apart shimmered far away and fought the texture's rows. Roofs
  are now one smooth sheet per slope (a little sag and a bellcast kick at the eaves); the shader draws the shingles.

## Helper defaults (the hidden costs found so far)
`box`: bevel steps 1 below 1 m, 2 above (was 3 everywhere) · `B` (station): no bevel when the thinnest side is < 15 cm ·
`cyl`: no rounded ends below r 0.08 · `tube(verts, res)`: verts = sides, res = rings between points (it used to ignore verts:
16 sides × 12 rings) · `tile_row`: 3 strips per tile, 1 bevel step · station roofs: one sheet per slope, no courses ·
pattern sizes are chunky on purpose (bricks 30×10 cm, shingles 20–35 cm in 20 cm rows, stone courses 36 cm): real sizes vanish.

## Rolling stock (26 Dec 2026): `art/trains.py`, not Blender
Engines and wagons have moving parts and glass, which the vehicle format carries per vertex (`art/lib/veh.py`: shapes, wheels, buffers, soft shadow by ray casting).
One function per vehicle with a level 0–3: a part's **name** decides at which level it is left out (`S1`–`S3`), rounds get fewer sides by themselves.
`--count`, `--flicker` (same plane, other colour) and `--check` (outline over the drawing in `docs/ref`) before the real run. Budgets: plan, TR2.
