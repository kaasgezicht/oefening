"""A birch in the soft style: a slender white trunk with dark marks, slightly curved, and a tall oval crown of small puffs;
light, fresh yellow-green."""
import math, random
from mathutils import Vector
from lib.kit import tube, foliage, join, sphere

LODS = (0.15, 0.022, 0.004)

def build(seed=11):
    rnd = random.Random(seed); parts = []
    pts = [(0, 0, -0.2), (0.08, 0.0, 2.0), (0.0, 0.05, 4.0), (0.12, 0.08, 6.5)]
    parts.append(tube(pts, 0.2, 'birch', name='trunk', radii=[1.2, 0.95, 0.8, 0.5]))
    for k in range(16):   # the dark marks on the bark
        z = rnd.uniform(0.3, 5.5); a = rnd.uniform(0, math.tau); r = 0.2 * (1.1 - z / 8)
        x = 0.08 * min(1, z / 2) * (1 - max(0, z - 2) / 4)
        parts.append(sphere(1, (x + math.cos(a) * r, math.sin(a) * r * 0.9 + 0.02, z), 'birchmark', 10, 6, scale=(0.09, 0.09, 0.03 + rnd.uniform(0, 0.04))))
    sph = [((0.1, 0.06, 6.6), 1.5), ((0.05, 0.05, 5.3), 1.45), ((0.12, 0.08, 7.8), 1.05)]
    for k in range(18):
        a = rnd.uniform(0, math.tau); z = rnd.uniform(4.3, 8.3); r = 1.4 * math.sin(math.pi * (z - 3.8) / 5.0) + 0.2
        sph.append(((0.1 + math.cos(a) * r, 0.06 + math.sin(a) * r, z), rnd.uniform(0.45, 0.7)))
    parts.append(foliage(sph, (0.26, 0.46, 0.16), (0.42, 0.62, 0.24), (0.60, 0.74, 0.32), voxel=0.06, seed=seed))
    return join(parts, 'tree_birch')
