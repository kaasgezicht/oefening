"""A boulder: a rounded, slightly flattened lump with soft facets; warm grey, lighter on top."""
import math, random
from lib.kit import apply_mods, blob, crinkle, paint_smooth, mix, join, mat

LODS = (0.2, 0.05, 0.012)

def build(seed=2):
    rnd = random.Random(seed)
    sph = [((0, 0, 0.2), 0.95), ((0.55, 0.15, 0.05), 0.7), ((-0.5, -0.2, 0.0), 0.75), ((0.1, 0.45, 0.25), 0.6)]
    sph += [((rnd.uniform(-0.7, 0.7), rnd.uniform(-0.5, 0.5), rnd.uniform(0.0, 0.5)), rnd.uniform(0.3, 0.5)) for _ in range(4)]
    o = blob(sph, 0.06, 'rock', smooth=12)
    for v in o.data.vertices: v.co.z = v.co.z * 0.8 - 0.1   # flatter, partly sunk in the ground
    o.data.materials.append(mat('rock'))
    crinkle(o, 0.08, 1.4, seed); crinkle(o, 0.025, 6.0, seed + 1)
    sm = o.modifiers.new('sm', 'SMOOTH'); sm.iterations = 2; sm.factor = 0.5; apply_mods(o)
    def colour(c):
        g = mix((0.46, 0.42, 0.37), (0.70, 0.65, 0.57), (c.z + 0.2) / 1.1)
        n = math.sin(c.x * 3.1 + 1.3) * math.sin(c.y * 2.7 + 0.4) + 0.5 * math.sin(c.z * 4.0 + c.x * 1.3)
        return mix(g, (0.52, 0.60, 0.34), max(0.0, min(1.0, (n - 0.55) * 2.5)) * max(0.0, c.z) * 0.9)   # mossy patches on top
    paint_smooth(o, colour)
    return join([o], 'rock')
