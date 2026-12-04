"""A broad-leaved tree in the soft style: a curved tapering trunk with root flares, a few branches, and a cloudy canopy made of
round clusters fused into one smooth surface (lighter on top, darker underneath; the baked AO darkens the hollows between clusters)."""
import math, random
from mathutils import Vector
from lib.kit import tube, blob, join, crinkle, paint_smooth, mix, mat, PAL

LODS = (0.15, 0.022, 0.004)

def build(seed=3):
    rnd = random.Random(seed); parts = []
    top = Vector((0.25, 0.1, 3.0))
    parts.append(tube([(0, 0, -0.2), (0.05, 0.02, 1.2), (0.15, 0.06, 2.4), tuple(top)], 0.4, 'bark', name='trunk', radii=[1.25, 0.9, 0.72, 0.55]))
    for k in range(5):   # root flares
        a = k / 5 * math.tau + rnd.uniform(-0.3, 0.3); d = Vector((math.cos(a), math.sin(a), 0))
        parts.append(tube([tuple(d * 0.1 + Vector((0, 0, 0.5))), tuple(d * 0.45 + Vector((0, 0, 0.12))), tuple(d * 0.75 + Vector((0, 0, -0.08)))], 0.16, 'bark', name='root', radii=[1.0, 0.7, 0.35]))
    ends = []
    for k in range(5):   # branches up and out into the canopy
        a = k / 5 * math.tau + rnd.uniform(-0.4, 0.4); d = Vector((math.cos(a), math.sin(a), 0))
        start = Vector((0.1, 0.04, 2.2 + 0.25 * k)); end = start + d * rnd.uniform(1.3, 1.9) + Vector((0, 0, rnd.uniform(1.2, 1.9)))
        mid = (start + end) / 2 + Vector((0, 0, -0.25))
        parts.append(tube([tuple(start), tuple(mid), tuple(end)], 0.16, 'bark', name='branch', radii=[1.0, 0.7, 0.4])); ends.append(end)
    # canopy: a cluster at each branch end, a crown on top and filler clusters, all fused
    sph = [(tuple(e), rnd.uniform(1.15, 1.45)) for e in ends]
    sph.append(((0.2, 0.1, 5.6), 1.7)); sph.append(((0.1, 0.0, 4.6), 1.8))
    for k in range(9):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(1.3, 2.0); z = rnd.uniform(3.9, 5.9)
        sph.append(((math.cos(a) * r, math.sin(a) * r, z), rnd.uniform(0.75, 1.05)))
    for k in range(14):  # rounder puffs on the surface give the scalloped, cloud-like outline
        a = k / 14 * math.tau * 2.3 + rnd.uniform(-0.3, 0.3); el = -0.15 + (k % 4) * 0.38 + rnd.uniform(-0.1, 0.1)
        c = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el) * 0.85)) * 2.25 + Vector((0.1, 0.05, 4.8))
        sph.append((tuple(c), rnd.uniform(0.72, 0.92)))
    can = crinkle(blob(sph, 0.07, 'canopy', smooth=2), 0.025, 9.0, seed)
    ph = [rnd.uniform(0, 6) for _ in range(3)]
    z0 = min(v.co.z for v in can.data.vertices); z1 = max(v.co.z for v in can.data.vertices)
    def colour(c):   # dark and cool underneath, warm and light on top, with soft patches
        n = math.sin(c.x * 1.7 + ph[0]) * math.sin(c.y * 1.5 + ph[1]) + 0.6 * math.sin(c.z * 2.2 + ph[2])
        h = (c.z - z0) / (z1 - z0) + 0.08 * n
        lo, mid, hi = PAL['leaf4'], PAL['leaf'], PAL['leaf2']
        return mix(lo, mid, h / 0.55) if h < 0.55 else mix(mid, hi, (h - 0.55) / 0.4)
    can.data.materials.append(mat('leaf'))
    parts.append(paint_smooth(can, colour))
    return join(parts, 'tree_oak')
