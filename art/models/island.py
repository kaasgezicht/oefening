"""Island platform pieces and the waiting shelter for the grand station's second platform, made from the platform and station parts.
In the island's own frame: the track it is beside runs along x at z 0, the island reaches from z 1.62 to 5.58 (a second track 7.2 m
out), with a coping and white edge line on both sides. v 4 plain, 5 with a lamp and a bench."""
import random
from models.station import door, B, lamp, bench, planter, block, roof, gable, arch, apply_loc, PY
from models.platform import L
from lib.kit import join, box

Z0, Z1 = 1.62, 7.2 - 1.62
ZC = (Z0 + Z1) / 2

def piece(v):
    rnd = random.Random(7 + v)
    parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    parts.append(B(0, -0.1, ZC, L, 2.08, Z1 - Z0, 'sbrick', 0.04))
    parts.append(B(0, 0.965, ZC, L - 0.01, 0.07, Z1 - Z0 - 0.64, 'pave', 0.015))
    for z, e in ((Z0 + 0.12, Z0 - 0.06), (Z1 - 0.12, Z1 + 0.06)):
        parts.append(B(0, 0.95, z, L, 0.13, 0.5, 'sstone', 0.03))
        parts.append(B(0, 1.018, e, L, 0.01, 0.14, 'edge', 0.003))
    if v == 5:
        lamp(parts, 1.0, PY, ZC); bench(parts, -0.9, PY, ZC + 0.2, 1.7)
    return apply_loc(join(parts, 'plat%d' % v))

def shelter():
    """a small brick waiting room with a deep slate roof reaching out over both platform edges, benches each side"""
    rnd = random.Random(21)
    parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    EH = PY + 2.7
    hut = block(parts, rnd, -2.8, 2.8, ZC - 0.75, ZC + 0.75, PY - 0.02, EH)
    roof(parts, rnd, 0, ZC, True, 2.8, 0.75, EH, 0.8, ov=0.95, gov=0.35)
    for e in ('left', 'right'): gable(parts, hut[e], 0.75, EH, EH + 0.8)
    for f in ('front', 'back'):
        for u in (-1.6, 1.6): arch(parts, hut[f], u, PY + 0.9, 0.9, 1.4)
        door(parts, hut[f], 0, PY, 1.0, 2.2)
    for z in (ZC - 1.25, ZC + 1.25):
        for x in (-1.6, 1.6): bench(parts, x, PY, z, 1.3)
    planter(parts, rnd, 3.4, PY, ZC, 0.3); planter(parts, rnd, -3.4, PY, ZC, 0.3)
    return apply_loc(join(parts, 'shelter'))
