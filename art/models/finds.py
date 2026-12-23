"""what the submarine's claw brings up (plan step SUB3): crate, barrel, jar, anchor, chest, bell, gear, bottle, cat, plates.
Built by name: build('find_crate') (art/build.py). y up, the bottom at y = 0, about 1.2 m big so that they show from the submarine."""
import math
from models.station import B, rod, V, apply_loc
from lib.kit import join, lathe, ring, sphere, tube, cyl, box, place, sheet, PAL
PAL['suckpink'] = (0.90, 0.56, 0.52)

LODS = (0.35,)
BAKE_EDGE = 0.8
NAMES = ('crate', 'barrel', 'jar', 'anchor', 'chest', 'bell', 'gear', 'bottle', 'cat', 'plates', 'sucker')

def up(o, y=0.0, x=0.0, z=0.0, tilt=0):
    """a lathe or ring (about x) stood upright"""
    return place(o, V(x, y, z), (0, -90 + tilt, 0))

def crate():
    p = [B(0, 0.5, 0, 1.24, 0.84, 0.84, 'shingle2', 0.03)]
    for x in (-0.58, 0.58):
        for y in (0.09, 0.91): p.append(B(x, y, 0, 0.13, 0.13, 1.0, 'timber2', 0.02))
        for z in (-0.44, 0.44): p.append(B(x, 0.5, z, 0.13, 0.7, 0.13, 'timber2', 0.02))
    for y in (0.36, 0.64):
        for z in (-0.43, 0.43): p.append(B(0, y, z, 1.02, 0.2, 0.05, 'shingle', 0.01))
    p.append(B(0, 0.5, 0.5, 0.42, 0.42, 0.04, 'subcream', 0)); return p

def barrel():
    p = [up(lathe([(0, 0.40), (0.35, 0.50), (0.65, 0.53), (0.95, 0.50), (1.3, 0.40)], 'shingle2', 18, 3))]
    for y, r in ((0.16, 0.455), (0.45, 0.52), (0.85, 0.52), (1.14, 0.455)): p.append(up(ring(0, r, 0.035, 'iron', 18, 5), y))
    p.append(cyl(0.34, 0.05, V(0, 1.29, 0), 'timber2', 16, 0)); return p

def jar():
    p = [up(lathe([(0, 0.10), (0.12, 0.16), (0.55, 0.42), (0.85, 0.44), (1.1, 0.26), (1.22, 0.15), (1.42, 0.14), (1.48, 0.21), (1.52, 0.2)], 'tile3', 18, 3))]
    for s in (-1, 1): p.append(tube([V(s * 0.13, 1.4, 0), V(s * 0.38, 1.4, 0), V(s * 0.45, 1.2, 0), V(s * 0.38, 0.98, 0)], 0.05, 'tile2', 7))
    p.append(up(ring(0, 0.445, 0.03, 'timber', 18, 5), 0.72)); return p

def anchor():
    p = [rod((0, 0.25, 0), (0, 1.75, 0), 0.085, 'iron', verts=8), rod((-0.5, 1.5, 0), (0.5, 1.5, 0), 0.07, 'timber2', verts=8), place(ring(0, 0.17, 0.045, 'iron', 14, 6), V(0, 1.93, 0), (0, 0, 90))]
    p.append(tube([V(-0.78, 0.72, 0), V(-0.6, 0.38, 0), V(-0.3, 0.17, 0), V(0, 0.1, 0), V(0.3, 0.17, 0), V(0.6, 0.38, 0), V(0.78, 0.72, 0)], 0.1, 'iron', 8))
    for s in (-1, 1): q = box((0.34, 0.1, 0.34), V(s * 0.74, 0.7, 0), 'iron', 0.03); q.rotation_euler = (0, math.radians(45 + s * 18), 0); p.append(q)
    return p

def sucker():
    """a squid's sucker, on its side against a stone: a soft cup with a toothed ring"""
    p = [up(lathe([(0, 0.02), (0.02, 0.62), (0.16, 0.66), (0.24, 0.5)], 'stone', 18, 3)), up(lathe([(0.2, 0.3), (0.42, 0.24), (0.55, 0.44), (0.78, 0.66), (0.9, 0.66), (0.94, 0.58), (0.84, 0.5), (0.7, 0.3), (0.66, 0.02)], 'suckpink', 24, 3))]
    for k in range(16): a = math.tau * k / 16; p.append(sphere(0.07, V(math.cos(a) * 0.56, 0.93, math.sin(a) * 0.56), 'cream', 8, 6))
    return p

def chest():
    p = [B(0, 0.34, 0, 1.3, 0.6, 0.84, 'timber2', 0.03)]
    lid = place(lathe([(-0.62, 0.42), (0.62, 0.42)], 'timber2', 20, 1), V(0, 0.68, -0.1), (22, 0, 0)); p.append(lid)
    for x in (-0.5, 0.5): p.append(place(ring(x, 0.42, 0.04, 'brass', 20, 4), V(0, 0.68, -0.1), (0, 0, 0))); p.append(B(x, 0.34, 0.41, 0.1, 0.6, 0.06, 'brass', 0))
    p.append(B(0, 0.52, 0.45, 0.2, 0.22, 0.07, 'brass', 0.02))
    for k in range(9): a = k * 2.4; p.append(sphere(0.07, V(0.12 + math.cos(a) * (0.16 + 0.035 * k), 0.04, 0.72 + math.sin(a) * 0.13), 'subyellow', 8, 5, (1, 1, 0.4)))
    return p

def bell():
    p = [up(lathe([(0.02, 0.58), (0.10, 0.55), (0.30, 0.42), (0.7, 0.33), (0.92, 0.26), (1.0, 0.1)], 'brass', 22, 4)), up(ring(0, 0.56, 0.05, 'brass', 22, 6), 0.06), up(ring(0, 0.36, 0.025, 'brass', 22, 5), 0.6)]
    p += [place(ring(0, 0.13, 0.045, 'brass', 12, 6), V(0, 1.12, 0), (0, 0, 90)), sphere(0.12, V(0.16, 0.08, 0.1), 'iron', 10, 6)]; return p

def gear():
    p = [up(ring(0, 0.5, 0.13, 'brass', 24, 8), 0.3), up(lathe([(0, 0.17), (0.42, 0.17)], 'brass', 14, 1), 0.09), rod((0, 0.05, 0), (0, 0.85, 0), 0.08, 'iron', verts=10)]
    for k in range(10): a = 2 * math.pi * k / 10; q = box((0.2, 0.17, 0.2), V(0.68 * math.cos(a), 0.3, 0.68 * math.sin(a)), 'brass', 0.03); q.rotation_euler = (0, 0, -a); p.append(q)
    for k in range(4): a = math.pi / 2 * k + 0.4; p.append(rod((0.12 * math.cos(a), 0.3, 0.12 * math.sin(a)), (0.46 * math.cos(a), 0.3, 0.46 * math.sin(a)), 0.065, 'brass', verts=6))
    return p

def bottle():
    b = lathe([(-0.62, 0.05), (-0.58, 0.24), (-0.45, 0.28), (0.15, 0.28), (0.36, 0.14), (0.48, 0.10), (0.68, 0.10)], 'glasspale', 16, 3); s = lathe([(-0.4, 0.13), (0.14, 0.13)], 'subcream', 12, 1); c = lathe([(0.66, 0.085), (0.84, 0.095)], 'timber2', 10, 1); r = ring(-0.12, 0.29, 0.03, 'subred', 16, 5)
    return [place(q, V(0, 0.31, 0), (0, -9, 0)) for q in (b, s, c, r)]

def cat():
    g = 'subyellow'; p = [cyl(0.42, 0.16, V(0, 0.08, 0), 'stone4', 18, 0.03), sphere(0.34, V(-0.03, 0.44, 0), g, 18, 12, (1, 0.86, 1.05)), sphere(0.24, V(0.07, 0.74, 0), g, 16, 10, (0.9, 0.85, 1.25)), sphere(0.235, V(0.13, 1.08, 0), g, 18, 12, (0.95, 1.06, 0.95))]
    for s in (-1, 1):
        p += [cyl(0.095, 0.22, V(0.1, 1.33, s * 0.14), g, 8, 0, r2=0.01), rod((0.2, 0.7, s * 0.12), (0.27, 0.18, s * 0.13), 0.07, g, verts=8), sphere(0.095, V(0.31, 0.2, s * 0.13), g, 10, 6, (1.25, 1, 0.75)), sphere(0.045, V(0.33, 1.12, s * 0.095), 'door', 8, 5, (0.5, 1, 1.1))]
    p += [sphere(0.03, V(0.365, 1.05, 0), 'subred', 6, 4), up(ring(0, 0.17, 0.035, 'subred', 14, 5), 0.88, 0.1), tube([V(-0.3, 0.24, 0.1), V(-0.46, 0.22, 0.24), V(-0.3, 0.21, 0.42), V(0.02, 0.22, 0.42)], 0.06, g, 7)]; return p

def plates():
    p = []
    for k, (a, c) in enumerate(((0, 'stone4'), (9, 'rock'), (-7, 'stone4'))):
        q = sheet(1.5, 1.0, 0.09, V(0, 0.09 + 0.15 * k, 0), c, 8, 2, bend=lambda x, y: 0.12 * (1 - (x / 0.75) ** 2), bevel=0.01, rot=(0, 0, a)); p.append(q)
        for x in (-0.6, 0.6):
            for z in (-0.38, 0.38): r = math.radians(a); p.append(sphere(0.055, V(x * math.cos(r) + z * math.sin(r), 0.18 + 0.15 * k, -(x * math.sin(r) - z * math.cos(r))), 'brass', 6, 4))
    return p

def build(name):
    return apply_loc(join(globals()[name.split('_')[1]](), name))
