"""The depot: a small engine shed beside the track. A brick workshop with big plank doors and a slate roof; from it a timber roof reaches over the rails,
open at both ends, so that an engine stands under it while its train sticks out. A smoke vent on the ridge, a water tank on a brick tower, a coal bunker,
a wheel set on trestles, barrels and lamps. Laid out in the station's frame (models/station.py): x along the track, y up from the rail top, z away from it.
The ground lies at y -0.25. Free for trains: |z| < 2.2 up to y 5.2 (an engine is 3.1 m wide and 4.55 m high)."""
import math, random
from lib.kit import box, cyl, sphere, PAL, join
from models import station as st
from models.station import B, V, rod, beam, block, gable, roof, arch, chimney, lamp, lantern, apply_loc

PAL.update({'coal': (0.05, 0.05, 0.06), 'plank': (0.36, 0.42, 0.34), 'tank': (0.30, 0.38, 0.36)})
BAKE_EDGE = 2.0
Y0 = -0.25                    # the ground
EAVE, OPEN = 4.7, 5.55        # eaves of the workshop, and of the roof over the track

def doors(parts, f, u, w, h):
    """a pair of big plank doors under a stone lintel, with strap hinges and small panes"""
    parts.append(f.box(u, Y0 + h / 2, -0.04, w, h, 0.1, 'plank', 0.02)); parts.append(f.box(u, Y0 + h / 2 - 0.02, 0.02, 0.07, h, 0.08, 'timber2', 0.01))
    for e in (-1, 1):
        for y in (0.6, h - 1.35): parts.append(f.box(u + e * w * 0.26, Y0 + y, 0.05, w * 0.4, 0.12, 0.05, 'siron', 0.01))
        parts.append(f.box(u + e * w * 0.25, Y0 + h - 0.62, 0.04, w * 0.34, 0.66, 0.05, 'glow', 0.01)); parts.append(f.box(u + e * w * 0.25, Y0 + h - 0.62, 0.07, 0.05, 0.66, 0.05, 'cream', 0.01))
        parts.append(f.box(u + e * (w / 2 + 0.13), Y0 + h / 2, 0, 0.26, h, 0.17, 'sstone', 0.03))
    parts.append(f.box(u, Y0 + h + 0.17, 0, w + 0.8, 0.34, 0.2, 'sstone', 0.03))

def build():
    rnd = random.Random(5); parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    # ---- the workshop x -8..8, z 4.4..11
    H = block(parts, rnd, -8, 8, 4.4, 11, -1.0, EAVE)
    roof(parts, rnd, 0, 7.7, True, 8, 3.3, EAVE, 3.0, spike=0.9)
    for k in ('left', 'right'): gable(parts, H[k], 3.3, EAVE, EAVE + 3.0); arch(parts, H[k], 0, EAVE + 0.35, 1.0, 1.5, nv=7)
    for u in (-4.6, 4.6): doors(parts, H['front'], u, 3.0, 3.7)
    arch(parts, H['front'], 0, 1.0, 1.5, 2.5)
    for u in (-5.4, -1.8, 1.8, 5.4): arch(parts, H['back'], u, 1.0, 1.4, 2.6)
    for k in ('left', 'right'):
        for u in (-1.7, 1.7): arch(parts, H[k], u, 1.0, 1.2, 2.5)
    chimney(parts, 5.6, 9.6, EAVE, EAVE + 4.4, 0.9, 0.7, 2)
    # ---- the roof over the track: posts on the far side, brackets on the wall
    roof(parts, rnd, 0, 0.75, True, 7.6, 3.35, OPEN, 1.9, crest=False, spike=0.7)
    xs = [-7.2, -3.6, 0, 3.6, 7.2]
    for x in xs:
        parts.append(B(x, (Y0 + 0.2 + OPEN) / 2, -2.5, 0.24, OPEN - Y0 - 0.2, 0.24, 'timber', 0.03)); parts.append(B(x, Y0 + 0.12, -2.5, 0.46, 0.5, 0.46, 'sstone', 0.04))
        parts.append(B(x, (3.4 + OPEN) / 2, 4.2, 0.22, OPEN - 3.4, 0.26, 'timber', 0.03))
        parts.append(beam((x, OPEN - 0.02, -2.62), (x, OPEN - 0.02, 4.32), 0.2, 0.26, 'timber2'))          # tie beam
        parts.append(beam((x, OPEN, 0.75), (x, OPEN + 1.85, 0.75), 0.16, 0.16, 'timber2'))                 # king post
        for e in (-1, 1): parts.append(beam((x, OPEN + 0.1, 0.75 + e * 0.1), (x, OPEN + 1.02, 0.75 + e * 1.6), 0.13, 0.13, 'timber2'))
        parts.append(beam((x, OPEN - 1.0, 4.1), (x, OPEN - 0.1, 3.1), 0.14, 0.14, 'timber2'))
        for e in (-1, 1):
            if abs(x + e * 0.95) < 7.4: parts.append(beam((x + e * 0.05, OPEN - 1.05, -2.5), (x + e * 1.0, OPEN - 0.12, -2.5), 0.14, 0.14, 'timber2'))
    for z in (-2.5, 4.2): parts.append(beam((-7.75, OPEN + 0.12, z), (7.75, OPEN + 0.12, z), 0.22, 0.2, 'timber'))
    # the smoke vent on its ridge
    R = OPEN + 1.9
    for x0 in (-3.4, 3.4):
        parts.append(B(x0, R + 0.52, 0.75, 3.6, 0.75, 1.1, 'timber', 0.02))
        for e in (-1, 1):
            for k in range(3): parts.append(B(x0, R + 0.34 + k * 0.2, 0.75 + e * 0.57, 3.4, 0.07, 0.1, 'timber2', 0.01))
            o = B(x0, R + 1.03, 0.75 + e * 0.42, 4.0, 0.09, 1.0, 'slate2', 0.02); o.rotation_euler = (e * 0.42, 0, 0); parts.append(o)
        parts.append(rod((x0 - 2.04, R + 1.25, 0.75), (x0 + 2.04, R + 1.25, 0.75), 0.07, 'slate4', verts=8))
    for x in (-5.4, 0, 5.4): lantern(parts, x, 4.75, 2.75, OPEN - 0.1)
    # ---- the water tank on its tower, with the spout toward the track
    T = block(parts, rnd, 10.1, 13.1, 5.0, 8.0, -1.0, 3.6)
    arch(parts, T['front'], 0, 0.9, 0.9, 1.8, nv=7); parts.append(B(11.6, 3.7, 6.5, 3.4, 0.22, 3.4, 'sstone', 0.04))
    parts.append(B(11.6, 4.75, 6.5, 3.3, 1.9, 3.3, 'tank', 0.05))
    for y in (3.95, 4.72, 5.62): parts.append(B(11.6, y, 6.5, 3.44, 0.12, 3.44, 'siron', 0.02))
    for e in (-1, 1):
        for k in (-0.55, 0.55): parts.append(B(11.6 + k, 4.75, 6.5 + e * 1.67, 0.09, 1.8, 0.09, 'siron', 0)); parts.append(B(11.6 + e * 1.67, 4.75, 6.5 + k, 0.09, 1.8, 0.09, 'siron', 0))
    parts.append(rod((11.6, 4.1, 4.9), (11.6, 4.1, 2.9), 0.12, 'siron', verts=10)); parts.append(sphere(0.17, V(11.6, 4.1, 2.9), 'siron', 10, 8)); parts.append(rod((11.6, 4.1, 2.9), (11.6, 2.9, 2.75), 0.11, 'timber2', verts=10))
    # ---- the coal bunker
    for z in (4.3, 7.7): parts.append(B(-11.4, 0.45, z, 4.4, 1.5, 0.2, 'timber', 0.02))
    parts.append(B(-13.5, 0.45, 6.0, 0.2, 1.5, 3.2, 'timber', 0.02))
    for x in (-13.3, -11.4, -9.5):
        for z in (4.12, 7.88): parts.append(B(x, 0.55, z, 0.18, 1.8, 0.16, 'timber2', 0.02))
    for k in range(9): parts.append(sphere(0.75 + rnd.random() * 0.35, V(-12.6 + (k % 3) * 1.05 + rnd.random() * 0.2, 0.1 + 0.35 * (k % 3 != 2) + 0.2 * rnd.random(), 5.15 + (k // 3) * 0.85), 'coal', 12, 8, scale=(1, 1, 0.8), noise=0.14, seed=k))
    # ---- what lies about: a wheel set on trestles, barrels, sleepers, a lamp
    for x in (-10.4, -8.9): parts.append(B(x, Y0 + 0.3, 2.95, 0.16, 0.6, 0.7, 'timber2', 0.02))
    parts.append(rod((-10.7, 0.62, 2.95), (-8.6, 0.62, 2.95), 0.08, 'siron', verts=10))
    for x in (-10.05, -9.25): parts.append(rod((x - 0.06, 0.62, 2.95), (x + 0.06, 0.62, 2.95), 0.5, 'siron', verts=22)); parts.append(rod((x - 0.08, 0.62, 2.95), (x + 0.08, 0.62, 2.95), 0.36, 'sdoor', verts=22))
    for (x, z, c) in ((9.0, 4.2, 'sdoor'), (9.5, 4.75, 'tank'), (8.75, 5.0, 'sdoor')):
        parts.append(rod((x, Y0, z), (x, Y0 + 0.9, z), 0.29, c, verts=14))
        for y in (0.25, 0.65): parts.append(rod((x, Y0 + y - 0.03, z), (x, Y0 + y + 0.03, z), 0.31, 'siron', verts=14))
    for k in range(3):
        for j in range(4 - k): parts.append(B(0.2, Y0 + 0.1 + k * 0.17, 12.1 + j * 0.3 + k * 0.15, 2.5, 0.15, 0.25, rnd.choice(['timber', 'timber2']), 0.02))
    lamp(parts, -14.0, Y0, 3.0)
    return apply_loc(join(parts, 'depot'))
