"""A round bush: a few puffs fused on the ground, mid green, darker underneath."""
import math, random
from lib.kit import foliage, join

LODS = (0.2, 0.04, 0.004)

def build(seed=4):
    rnd = random.Random(seed)
    sph = [((0, 0, 0.55), 0.8)]
    for k in range(6):
        a = k / 6 * math.tau + rnd.uniform(-0.3, 0.3); r = rnd.uniform(0.45, 0.7)
        sph.append(((math.cos(a) * r, math.sin(a) * r, rnd.uniform(0.35, 0.75)), rnd.uniform(0.42, 0.6)))
    f = foliage(sph, (0.12, 0.34, 0.14), (0.26, 0.52, 0.20), (0.44, 0.66, 0.26), voxel=0.04, amp=0.018, freq=14, seed=seed)
    return join([f], 'bush')
