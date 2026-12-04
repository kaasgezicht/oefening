"""A Scots pine in the soft style: a tall, slightly leaning orange-brown trunk with a few bare branch stubs, and a wide flat crown
of fused puffs on top; olive green."""
import math, random
from mathutils import Vector
from lib.kit import tube, foliage, join

LODS = (0.15, 0.022, 0.004)

def build(seed=8):
    rnd = random.Random(seed); parts = []
    top = Vector((0.5, 0.2, 7.4))
    parts.append(tube([(0, 0, -0.2), (0.1, 0.05, 2.5), (0.3, 0.1, 5.0), tuple(top)], 0.32, 'pinebark', name='trunk', radii=[1.2, 0.85, 0.7, 0.5]))
    sph = []; ends = []
    for k in range(4):
        a = k / 4 * math.tau + rnd.uniform(-0.4, 0.4); d = Vector((math.cos(a), math.sin(a), 0))
        s = Vector((0.35, 0.12, 6.2 + 0.3 * k)); e = s + d * rnd.uniform(1.3, 2.0) + Vector((0, 0, rnd.uniform(0.6, 1.1)))
        parts.append(tube([tuple(s), tuple((s + e) / 2 + Vector((0, 0, -0.15))), tuple(e)], 0.13, 'pinebark', name='branch', radii=[1, 0.7, 0.4])); ends.append(e)
    for e in ends: sph.append((tuple(e + Vector((0, 0, 0.25))), rnd.uniform(1.0, 1.25)))
    sph.append(((0.5, 0.2, 8.4), 1.35))
    for k in range(12):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(1.0, 2.3)
        sph.append(((0.5 + math.cos(a) * r, 0.2 + math.sin(a) * r, 8.0 + rnd.uniform(-0.3, 0.5)), rnd.uniform(0.55, 0.85)))
    parts.append(foliage(sph, (0.16, 0.30, 0.13), (0.30, 0.46, 0.20), (0.46, 0.60, 0.27), voxel=0.065, seed=seed, split=0.45))
    return join(parts, 'tree_pine')
