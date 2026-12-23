"""the salvage submarine (plan step SUB2): a round little boat of yellow and brass with one big window, 11 m, crew of two.
Frame: x forward, y up, z to the right; origin on the hull's axis, the skids at y = −2.3 (kept in step with world/Sub.cs)."""
import math
from models.station import B, rod, V, apply_loc
from lib.kit import join, lathe, ring, sphere, tube, cyl, box, place

LODS = (0.4, 0.12)
BAKE_EDGE = 1.0
LAMPS = [(3.62, 1.62, -1.35), (3.62, 1.62, 1.35)]   # the glasses of the two lamps (SubView.cs)
PROP = (-5.55, 0, 0)

def build():
    p = []
    p.append(lathe([(-5.2, 0.24), (-4.7, 0.52), (-3.6, 1.02), (-2.2, 1.48), (-0.6, 1.76), (1.4, 1.8), (2.6, 1.7), (3.3, 1.52)], 'subyellow'))
    # the window: a glass bubble in a heavy brass ring with rivets
    p.append(sphere(1.44, V(3.2, 0, 0), 'glasspale', seg=28, ring=16, scale=(1.12, 1, 1)))
    p.append(ring(3.3, 1.5, 0.15, 'brass', 32, 8))
    for k in range(18):
        a = 2 * math.pi * k / 18; p.append(sphere(0.055, V(3.44, 1.54 * math.cos(a), 1.54 * math.sin(a)), 'brass', seg=6, ring=4))
    # brass bands round the hull
    for x, r in ((1.9, 1.785), (-1.1, 1.695), (-3.2, 1.17)): p.append(ring(x, r, 0.07, 'brass', 32, 6))
    # portholes, three a side
    for z in (-1, 1):
        for x, r in ((1.0, 1.8), (-0.15, 1.78), (-2.0, 1.53)):
            y = 0.5; w = math.sqrt(r * r - y * y); n = (0, y / r, z * w / r)
            c = (x, y, z * w)
            p.append(rod(c, (x, y + n[1] * 0.07, c[2] + n[2] * 0.07), 0.3, 'brass', verts=16, bevel=0.025))
            p.append(rod((x, y + n[1] * 0.05, c[2] + n[2] * 0.05), (x, y + n[1] * 0.1, c[2] + n[2] * 0.1), 0.21, 'glasspale', verts=14, bevel=0.02))
    # the tower with its hatch, a rail, the periscope, a lifebuoy on each side
    t = cyl(0.78, 1.5, V(-0.2, 2.2, 0), 'subyellow', 24, 0.12, r2=0.66, segs=2); t.scale = (1.45, 1, 1); p.append(t)
    t = cyl(0.74, 0.14, V(-0.2, 2.93, 0), 'brass', 24, 0.05, segs=2); t.scale = (1.42, 1, 1); p.append(t)
    p.append(sphere(0.46, V(-0.35, 2.97, 0), 'subcream', seg=18, ring=10, scale=(1, 1, 0.55)))
    p.append(rod((-0.35, 3.2, 0), (-0.35, 3.3, 0), 0.05, 'iron')); w = ring(0, 0.2, 0.03, 'iron', 14, 6); p.append(place(w, V(-0.35, 3.31, 0), (0, 90, 0)))
    p.append(tube([V(0.55, 2.8, 0), V(0.55, 3.7, 0), V(0.6, 4.1, 0), V(0.85, 4.15, 0)], 0.075, 'brass', verts=8)); p.append(rod((0.8, 4.15, 0), (0.95, 4.15, 0), 0.13, 'brass', verts=10))
    p.append(rod((-1.0, 2.85, 0.2), (-1.0, 3.9, 0.2), 0.045, 'subcream')); p.append(sphere(0.09, V(-1.0, 3.95, 0.2), 'subred', seg=10, ring=6))
    for z in (-1, 1):
        b = ring(0, 0.34, 0.1, 'subred', 20, 8); p.append(place(b, V(-0.2, 2.25, z * 0.8), (0, 0, 90)))
        for a in (45, 135, 225, 315):
            r = math.radians(a); q = box((0.17, 0.235, 0.235), V(-0.2 + 0.34 * math.cos(r), 2.25 + 0.34 * math.sin(r), z * 0.8), 'subcream', bevel=0.04, segs=1, rot=(0, -a, 0)); p.append(q)
    # a deck walk before and behind the tower
    p.append(B(-1.75, 1.66, 0, 1.1, 0.1, 0.8, 'timber2', bevel=0.03)); p.append(B(1.55, 1.87, 0, 1.2, 0.1, 0.8, 'timber2', bevel=0.03))
    # ballast tanks low at the sides
    for z in (-1, 1):
        c = lathe([(-2.7, 0.05), (-2.55, 0.34), (-2.1, 0.52), (-0.4, 0.56), (1.3, 0.52), (1.75, 0.34), (1.9, 0.05)], 'subcream', 18, 3); p.append(place(c, V(0, -1.05, z * 1.62)))
        for x in (-1.6, 0.8): q = ring(x, 0.55, 0.05, 'brass', 18, 6); p.append(place(q, V(0, -1.05, z * 1.62)))
        # skids
        p.append(tube([V(-3.0, -1.75, z * 1.15), V(-2.5, -2.2, z * 1.15), V(0, -2.22, z * 1.15), V(2.1, -2.2, z * 1.15), V(2.7, -1.75, z * 1.15)], 0.09, 'iron', verts=8))
        for x in (-1.9, 0, 1.6): p.append(rod((x, -2.2, z * 1.15), (x, -1.35, z * 0.95), 0.07, 'iron'))
        # lamps on arms beside the window
        l = LAMPS[0 if z < 0 else 1]
        p.append(tube([V(2.7, 1.25, z * 1.05), V(3.0, 1.62, z * 1.3), V(l[0] - 0.4, l[1], l[2])], 0.07, 'brass', verts=8))
        p.append(rod((l[0] - 0.5, l[1], l[2]), (l[0] - 0.04, l[1], l[2]), 0.17, 'brass', r2=0.27, verts=16, bevel=0.03)); p.append(rod((l[0] - 0.06, l[1], l[2]), (l[0], l[1], l[2]), 0.225, 'glow', verts=16, bevel=0.02))
    # the tail: four fins and the ring round the screw
    for a in range(4):
        r = math.radians(90 * a); f = box((1.25, 1.0, 0.14), (0, 0, 0), 'subred', bevel=0.05, segs=2)
        d = (math.cos(r), math.sin(r)); f.rotation_euler = (math.pi - r, 0, 0); f.location = V(-4.55, d[1] * 0.98, d[0] * 0.98); p.append(f)
    s = lathe([(-5.95, 0.92), (-5.6, 1.0), (-5.15, 0.96)], 'brass', 28, 3, close=(False, False)); m = s.modifiers.new('s', 'SOLIDIFY'); m.thickness = 0.09; p.append(s)
    return apply_loc(join(p, 'submarine'))
