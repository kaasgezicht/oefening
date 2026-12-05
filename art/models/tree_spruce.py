"""A spruce in the soft style: a short trunk under tiers of drooping, scalloped skirts (rings of round puffs fused together),
narrowing to a rounded tip; dark blue-green, lighter at the tips of the tiers."""
import math, random
from lib.kit import tube, foliage, join

LODS = (0.15, 0.022, 0.002)
KEEP = 0.4   # the full model is thinned to this share first: fused puffs carry many triangles that do not show

def build(seed=5):
    rnd = random.Random(seed); parts = []
    parts.append(tube([(0, 0, -0.2), (0, 0, 2.0), (0, 0, 6.0)], 0.3, 'bark', name='trunk', radii=[1.2, 0.9, 0.4]))
    sph = []
    tiers = 6
    for k in range(tiers):   # each tier a drooping skirt: an inner ring high up, an outer ring of bigger puffs lower down
        f = k / tiers; z = 1.7 + k * 1.3; R = 2.5 * (1 - f) + 0.4; r = 0.85 * (1 - f * 0.5)
        sph.append(((0, 0, z + 0.55), R * 0.62))
        for ring, rr, dz, rs in ((1.0, R, -0.2, r), (0.55, R * 0.55, 0.45, r * 0.9)):
            n = max(4, math.ceil(math.tau * rr / (rs * 1.25))); off = rnd.uniform(0, math.tau)
            for i in range(n):
                a = off + i / n * math.tau
                sph.append(((math.cos(a) * rr, math.sin(a) * rr, z + dz + rnd.uniform(-0.08, 0.08)), rs * rnd.uniform(0.92, 1.05)))
    sph.append(((0, 0, 1.7 + tiers * 1.3 + 0.2), 0.5))
    parts.append(foliage(sph, (0.07, 0.24, 0.17), (0.14, 0.38, 0.25), (0.30, 0.55, 0.33), voxel=0.075, seed=seed, split=0.5))
    return join(parts, 'tree_spruce')
