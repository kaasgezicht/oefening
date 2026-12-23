"""The sea museum (plan step SUB4): a cream hall with a columned porch, two wings with arched windows and a small lighthouse lantern on its ridge;
in front a paved garden with 24 plinths on both sides of the path. The finds under their glass bells are put on them by the game (render/MuseumView.cs:
the numbers here and there must agree). Frame: x along the front, y up, z away from the visitor; y 0 the ground, the origin the middle of the plot."""
import math, random
import bmesh
from mathutils import Vector
from lib import kit
from lib.kit import join, sphere, tube, cyl, box, PAL
from models import station as st
from models.station import B, V, rod, beam, block, gable, roof, arch, door, lamp, bench, planter, apply_loc, Face

PAL.update({'copper': (0.36, 0.66, 0.56), 'copper2': (0.30, 0.58, 0.50), 'pave_warm': (0.86, 0.74, 0.55)})
LODS = (0.4, 0.12)
BAKE_EDGE = 2.0
PX, PZ, PH = (4.4, 8.2, 12.0), (-13.4, -9.4, -5.4, -1.4), 0.95   # the plinths: ±x, z, height of the top

def pale(parts, n0):
    """what the station's helpers made of brick is plaster here"""
    m = kit.mat('plaster')
    for o in parts[n0:]:
        for i, s in enumerate(o.data.materials):
            if s and s.name.startswith('sbrick'): o.data.materials[i] = m

def column(parts, x, z, y0, y1):
    parts.append(B(x, y0 + 0.12, z, 0.86, 0.24, 0.86, 'sstone', 0.04)); parts.append(rod((x, y0 + 0.24, z), (x, y0 + 0.4, z), 0.38, 'sstone2', r2=0.34, verts=20, bevel=0.03))
    parts.append(rod((x, y0 + 0.4, z), (x, y1 - 0.42, z), 0.31, 'cream', r2=0.26, verts=20, bevel=0))
    parts.append(rod((x, y1 - 0.42, z), (x, y1 - 0.2, z), 0.27, 'sstone2', r2=0.4, verts=20, bevel=0.03)); parts.append(B(x, y1 - 0.1, z, 0.88, 0.2, 0.88, 'sstone', 0.04))

def anchor(parts, x, y, z, k):
    """a brass anchor in the gable"""
    f = lambda a, b: V(x + a * k, y + b * k, z)
    parts.append(tube([f(0, -0.9), f(0, 0.72)], 0.075 * k, 'brass', 8, res=1)); parts.append(tube([f(-0.42, 0.42), f(0.42, 0.42)], 0.06 * k, 'brass', 8, res=1))
    parts.append(tube([f(math.sin(a) * 0.17, 0.88 - math.cos(a) * 0.17) for a in [math.tau * i / 12 for i in range(13)]], 0.045 * k, 'brass', 6, res=1))
    parts.append(tube([f(math.cos(a) * 0.78, -0.12 + math.sin(a) * 0.78) for a in [math.pi * (1.06 + 0.88 * i / 10) for i in range(11)]], 0.075 * k, 'brass', 8, res=1))
    for e in (-1, 1): parts.append(rod(tuple((x + e * 0.8 * k, y - 0.36 * k, z)), (x + e * 0.66 * k, y - 0.02 * k, z), 0.17 * k, 'brass', r2=0.02, verts=8))

def build():
    rnd = random.Random(5); parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    F0, E1, E2 = 0.6, 6.4, 5.0   # floor, eaves of the middle and of the wings
    # ---- the hall
    n0 = len(parts)
    for e in (-1, 1):
        w = block(parts, rnd, -13.2 if e < 0 else 5.0, -5.0 if e < 0 else 13.2, 8.0, 14.0, -0.6, E2, faces=('front', 'back', 'left' if e < 0 else 'right'))
        gable(parts, w['left' if e < 0 else 'right'], 3.0, E2, E2 + 2.5)
        for u in (-2.5, 0, 2.5): arch(parts, w['front'], u, F0 + 0.7, 1.25, 2.9); arch(parts, w['back'], u, F0 + 0.7, 1.25, 2.9)
        arch(parts, w['left' if e < 0 else 'right'], 0, F0 + 0.7, 1.25, 2.9)
    m = block(parts, rnd, -5.0, 5.0, 6.6, 14.6, -0.6, E1, faces=('front', 'back', 'left', 'right')); gable(parts, m['front'], 5.0, E1, E1 + 2.9); gable(parts, m['back'], 5.0, E1, E1 + 2.9)
    door(parts, m['front'], 0, F0, 2.2, 3.7)
    for u in (-3.3, 3.3): arch(parts, m['front'], u, F0 + 0.7, 1.2, 2.9); arch(parts, m['back'], u, F0 + 0.7, 1.2, 2.9)
    pale(parts, n0)
    for e in (-1, 1): roof(parts, rnd, e * 9.1, 11.0, True, 4.1, 3.0, E2, 2.5, ends=(e,), crest=False, spike=0.9)
    for e in (-1, 1): parts.append(B(e * 9.1, E2 + 2.6, 11.0, 8.6, 0.34, 0.14, 'slate', 0))   # under the ridge roll: the sheets sag a little and leave a gap there
    # ---- the porch: four columns under the middle's own gable, with the brass anchor
    for x in (-4.3, -1.75, 1.75, 4.3): column(parts, x, 3.6, F0, E1 - 0.62)
    parts.append(B(0, E1 - 0.32, 3.6, 9.9, 0.6, 0.9, 'sstone', 0.05)); parts.append(B(0, E1 - 0.05, 3.55, 10.2, 0.14, 1.12, 'sstone2', 0.03))
    for e in (-1, 1): parts.append(B(e * 4.5, E1 - 0.32, 5.35, 0.8, 0.56, 2.6, 'sstone', 0.04))
    pf = Face(0, 3.3, (0, -1), (1, 0), 5.0); gable(parts, pf, 4.9, E1 + 0.02, E1 + 2.85, 'plaster2'); parts.append(cyl(0.98, 0.1, V(0, E1 + 1.12, 3.28), 'blue', 32, 0.02, rot=(90, 0, 0))); anchor(parts, 0, E1 + 1.12, 3.17, 0.72)
    parts.append(tube([V(math.cos(a) * 1.0, E1 + 1.12 + math.sin(a) * 1.0, 3.22) for a in [math.tau * i / 28 for i in range(29)]], 0.07, 'sstone', 6, res=1))
    roof(parts, rnd, 0, 8.95, False, 5.65, 5.0, E1, 2.9, ov=0.3, crest=False, spike=0.9)
    parts.append(B(0, E1 + 3.0, 8.95, 0.14, 0.34, 11.4, 'slate', 0))
    parts.append(B(0, F0 / 2 - 0.3, 4.75, 10.4, F0 + 0.6, 3.7, 'sstone', 0.05))
    for k in range(4): h = F0 * (4 - k) / 5; parts.append(B(0, h / 2 - 0.2, 2.9 - 0.36 * (k + 0.5), 8.2, h + 0.4, 0.36 + 0.02, 'sstone2' if k % 2 else 'sstone', 0.03))
    # ---- the lantern on the ridge: a small lighthouse
    y = E1 + 2.9; parts.append(rod((0, y - 0.7, 10.6), (0, y + 0.75, 10.6), 1.05, 'plaster2', r2=0.95, verts=24, bevel=0.03)); parts.append(rod((0, y + 0.75, 10.6), (0, y + 0.92, 10.6), 1.22, 'sstone', verts=24, bevel=0.03))
    parts.append(rod((0, y + 0.92, 10.6), (0, y + 2.0, 10.6), 0.74, 'glow', verts=16, bevel=0))
    for k in range(8): a = k * math.pi / 4 + 0.2; parts.append(rod((math.cos(a) * 0.76, y + 0.92, 10.6 + math.sin(a) * 0.76), (math.cos(a) * 0.76, y + 2.0, 10.6 + math.sin(a) * 0.76), 0.045, 'cream', verts=6))
    parts.append(tube([V(math.cos(a) * 1.12, y + 1.4, 10.6 + math.sin(a) * 1.12) for a in [math.tau * i / 24 for i in range(25)]], 0.03, 'siron', 5, res=1))
    for k in range(12): a = k * math.pi / 6; parts.append(rod((math.cos(a) * 1.12, y + 0.9, 10.6 + math.sin(a) * 1.12), (math.cos(a) * 1.12, y + 1.4, 10.6 + math.sin(a) * 1.12), 0.022, 'siron', verts=5))
    parts.append(rod((0, y + 2.0, 10.6), (0, y + 2.14, 10.6), 0.98, 'copper2', verts=24, bevel=0.03)); parts.append(sphere(0.88, V(0, y + 2.12, 10.6), 'copper', 24, 14, scale=(1, 1, 0.82))); parts.append(rod((0, y + 2.75, 10.6), (0, y + 3.5, 10.6), 0.05, 'brass', r2=0.015)); parts.append(sphere(0.12, V(0, y + 2.98, 10.6), 'brass', 12, 8))
    # ---- the garden: a path, two paved beds with a plinth on every place, a low wall with a gate
    parts.append(B(0, -0.17, -7.2, 4.6, 0.5, 18.0, 'pave', 0.02))
    for e in (-1, 1):
        parts.append(B(e * 8.6, -0.2, -7.3, 11.6, 0.5, 16.4, 'pave_warm', 0.03))
        for x in PX:
            for z in PZ:
                parts.append(B(e * x, 0.12, z, 1.36, 0.28, 1.36, 'sstone2', 0.04)); parts.append(B(e * x, 0.52, z, 1.0, 0.62, 1.0, 'sstone', 0.04)); parts.append(B(e * x, PH - 0.08, z, 1.24, 0.16, 1.24, 'sstone2', 0.04))
                parts.append(B(e * x, 0.55, z - 0.515, 0.6, 0.26, 0.03, 'brass', 0))
        for a, b in (((2.9, -16.2), (15.0, -16.2)), ((15.0, -16.2), (15.0, 1.6))):
            L = math.hypot(b[0] - a[0], b[1] - a[1]); sx, sz = (L, 0.4) if a[1] == b[1] else (0.4, L - 0.42); cx, cz = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + (0 if a[1] == b[1] else 0.21)
            parts.append(B(e * cx, 0.12, cz, sx, 0.9, sz, 'plaster', 0.04)); parts.append(B(e * cx, 0.63, cz, sx + 0.12, 0.13, sz + 0.12 if a[1] == b[1] else sz - 0.02, 'sstone', 0.03))
        parts.append(B(e * 2.75, 0.75, -16.2, 0.8, 2.3, 0.8, 'plaster', 0.05)); parts.append(B(e * 2.75, 1.97, -16.2, 1.0, 0.18, 1.0, 'sstone', 0.04)); parts.append(sphere(0.36, V(e * 2.75, 2.35, -16.2), 'copper', 18, 12))
        for z in (-11.4, -3.4): lamp(parts, e * 2.75, 0.02, z, 2.9)
        planter(parts, rnd, e * 5.9, 0.02, 2.2, 0.5); planter(parts, rnd, e * 9.0, 0.02, 2.6, 0.5); bench(parts, e * 7.45, 0.02, 2.6, 1.7)
        for k in range(7): parts.append(sphere(0.55 + rnd.random() * 0.2, V(e * (6.2 + k * 1.15), 0.28, 7.15 - rnd.random() * 0.2), rnd.choice(['leaf3', 'leaf', 'leaf4']), 14, 9, scale=(1, 0.8, 0.85), noise=0.08, seed=k + (20 if e > 0 else 0)))
    return apply_loc(join(parts, 'museum'))
