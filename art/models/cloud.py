"""A cumulus cloud: round puffs heaped on a flatter base, fused into one soft surface; white on top, a cool grey underneath.
Built 10 m long (the game scales it up to 50-150 m and stretches it)."""
import math, random
from lib.kit import blob, crinkle, paint_smooth, mix, join, mat

LODS = (0.12, 0.03, 0.008)

def build(seed=3):
    rnd = random.Random(seed); sph = []
    for k in range(14):   # the base: flattened puffs over an ellipse 9 × 3.5 m
        a = rnd.uniform(0, math.tau); r = math.sqrt(rnd.uniform(0, 1))
        sph.append(((math.cos(a) * r * 4.2, math.sin(a) * r * 1.5, 0.9), rnd.uniform(0.8, 1.15)))
    for k in range(16):   # the heaped top: a dome of puffs, biggest and highest in the middle
        x = rnd.uniform(-3.2, 3.2); y = rnd.uniform(-1.1, 1.1); f = 1 - (x / 3.6) ** 2 - (y / 1.8) ** 2
        if f <= 0.05: continue
        r = 0.75 + 0.9 * f + rnd.uniform(-0.15, 0.15)
        sph.append(((x, y, 1.0 + 2.0 * f), r))
    o = blob(sph, 0.08, 'cloud', smooth=2)
    for v in o.data.vertices:   # a flat base, as real cumulus have
        if v.co.z < 0.55: v.co.z = 0.55 - (0.55 - v.co.z) * 0.25
    crinkle(o, 0.06, 2.6, seed)
    o.data.materials.append(mat('white'))
    paint_smooth(o, lambda c: mix((0.70, 0.75, 0.84), (1.0, 1.0, 1.0), min(1.0, max(0.0, (c.z - 0.2) / 2.2))))
    return join([o], 'cloud')
