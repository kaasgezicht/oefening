"""the sunken freighter (plan step SUB3): 56 m, upright on the sea floor, two holds; the submarine goes down into them. The fore hold lies open,
the aft one is shut by a hatch (freighter_hatch) that the cutting torch opens. Frame: x forward, y up, z to the right, y = 0 the sea floor, the hull
goes on below it. freighter_ferry (SUB6): the train ferry, the same hull with a flat deck, two rails, a bridge over the track and party lights;
the royal coaches on it are put there by the game. The numbers of holds and decks are kept in step with world/Dive.cs (Ship)."""
import math, random
import bmesh
from models.station import B, rod, V, apply_loc
from lib import kit
from lib.kit import join, ring, sphere, tube, cyl, box, place

LODS = (0.4, 0.12)
BAKE_EDGE = 2.6
DECK, FLOOR, HZ = 6.4, 0.5, 5.0
HOLDS = ((-14.0, 2.0), (4.0, 20.0))
OUT = [(-28, 3.6), (-26.5, 5.2), (-23, 6.5), (-18, 7), (-14, 7), (-6, 7), (2, 7), (4, 7), (12, 7), (16, 6.7), (20, 5.9), (23.5, 4.2), (26, 2.3), (28, 0.35)]

def width(x):
    for (a, u), (b, v) in zip(OUT, OUT[1:]):
        if a <= x <= b: return u + (v - u) * (x - a) / (b - a)
    return 0

def skin(y0, y1, col, k0, k1, thick=0.16):
    """a band of the hull's plating between two heights; k: how wide at each"""
    bm = bmesh.new(); pts = [(x, w, 1) for x, w in OUT] + [(x, w, -1) for x, w in reversed(OUT)]; lo = [bm.verts.new(V(x, y0, s * w * k0)) for x, w, s in pts]; hi = [bm.verts.new(V(x + (0.02 * x if x > 20 else 0) * (k1 - k0) * 3, y1, s * w * k1)) for x, w, s in pts]
    n = len(pts)
    for i in range(n): j = (i + 1) % n; bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); o = kit._obj('skin', bm, col); m = o.modifiers.new('s', 'SOLIDIFY'); m.thickness = thick; m.offset = -1; return o

def deck(holds=HOLDS):
    """the deck between the holds and beside them, in strips from rail to rail"""
    bm = bmesh.new(); xs = sorted({x for x, _ in OUT} | {a for h in holds for a in h})
    for a, b in zip(xs, xs[1:]):
        wa, wb = width(a) * 1.0 - 0.1, width(b) * 1.0 - 0.1; hold = any(h[0] <= a and b <= h[1] for h in holds)
        for s in (-1, 1):
            i = HZ if hold else 0; v = [bm.verts.new(V(max(-27.75, x), DECK, s * z)) for x, z in ((a, i), (b, i), (b, max(i, wb)), (a, max(i, wa)))]; bm.faces.new(v)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.z < 0: f.normal_flip()
    o = kit._obj('deck', bm, 'timber2'); m = o.modifiers.new('s', 'SOLIDIFY'); m.thickness = 0.14; m.offset = -1; return o

def hatch():
    p = []
    for k in range(5): x = -12.4 + k * 3.2; p.append(B(x, DECK + 0.78, 0, 3.1, 0.2, 10.5, 'timber2', 0.04)); p.append(B(x, DECK + 0.95, 0, 0.3, 0.16, 10.7, 'iron', 0.02))
    for z in (-3, 3): p.append(B(-6, DECK + 1.07, z, 15.6, 0.1, 0.4, 'iron', 0.02))
    p.append(place(ring(0, 0.5, 0.1, 'brass', 18, 6), V(-6, DECK + 1.2, 0), (0, 90, 0))); p.append(B(-6, DECK + 1.1, 0, 1.5, 0.14, 1.5, 'subred', 0.04)); return apply_loc(join(p, 'freighter_hatch'))

def train_deck():
    """what the ferry has instead of holds and masts: the track, the bridge over it, lamps with a garland between them"""
    p = []
    for k in range(32): p.append(B(-15.2 + k * 1.25, DECK + 0.05, 0, 0.42, 0.1, 2.5, 'timber', 0.02))
    for s in (-1, 1): p.append(B(4.3, DECK + 0.17, s * 0.72, 39.6, 0.14, 0.1, 'iron', 0)); p.append(B(4.3, DECK + 0.28, s * 0.72, 39.6, 0.06, 0.16, 'iron', 0.015))
    # the end of the line: a buffer stop before the bow
    p.append(B(24.0, DECK + 1.15, 0, 0.35, 0.4, 2.6, 'subred', 0.05))
    for s in (-1, 1): p.append(B(24.05, DECK + 0.55, s * 0.72, 0.3, 1.0, 0.3, 'iron', 0.03)); p.append(rod((23.85, DECK + 1.15, s * 0.8), (23.45, DECK + 1.15, s * 0.8), 0.24, 'iron', verts=12))
    # the bridge over the track, on four legs, with a wheelhouse
    for x in (18.6, 21.4):
        for s in (-1, 1): p.append(B(x, DECK + 2.75, s * 4.2, 0.45, 5.4, 0.45, 'subcream', 0.05))
    p.append(B(20, DECK + 5.55, 0, 4.0, 0.3, 10.6, 'timber2', 0.05)); p.append(B(20, DECK + 6.75, 0, 2.7, 2.1, 5.0, 'subcream', 0.12)); p.append(B(20, DECK + 7.9, 0, 3.3, 0.2, 5.7, 'blue', 0.05))
    for k in range(4): p.append(B(21.36, DECK + 7.0, -1.8 + k * 1.2, 0.1, 0.9, 0.9, 'glass', 0.02))
    for s in (-1, 1): p.append(B(20, DECK + 7.0, s * 2.51, 1.5, 0.9, 0.1, 'glass', 0.02)); p.append(rod((18.2, DECK + 6.5, s * 5.2), (21.8, DECK + 6.5, s * 5.2), 0.05, 'brass', verts=6)); p.append(rod((18.2, DECK + 5.7, s * 5.2), (18.2, DECK + 6.5, s * 5.2), 0.05, 'brass', verts=6)); p.append(rod((21.8, DECK + 5.7, s * 5.2), (21.8, DECK + 6.5, s * 5.2), 0.05, 'brass', verts=6))
    # lamps along both sides, a sagging garland of flags from one to the next
    xs = [-13.5, -5.5, 2.5, 10.5]; flags = ('subred', 'subyellow', 'subcream', 'blue')
    for s in (-1, 1):
        for i, x in enumerate(xs):
            p.append(rod((x, DECK, s * 5.6), (x, DECK + 4.6, s * 5.6), 0.09, 'iron', r2=0.06, verts=8)); p.append(sphere(0.3, V(x, DECK + 4.85, s * 5.6), 'glass', 12, 8)); p.append(cyl(0.2, 0.12, V(x, DECK + 4.52, s * 5.6), 'brass', 12, 0.02))
            if i == 3 or (i == 1 and s > 0): continue      # (one garland has come down)
            q = [V(x + 8 * k / 8, DECK + 4.4 - 1.1 * (1 - (k / 4 - 1) ** 2), s * 5.6) for k in range(9)]; p.append(tube(q, 0.025, 'iron', 4))
            for k in range(1, 8): y = DECK + 4.4 - 1.1 * (1 - (k / 4 - 1) ** 2); p.append(B(x + k, y - 0.24, s * 5.6, 0.36, 0.42, 0.03, flags[k % 4], 0))
    for s in (-1, 1): p.append(place(ring(0, 0.42, 0.12, 'subred', 16, 6), V(-16.0, DECK + 1.5, s * 3.6), (0, 0, 0)))
    return p

def build(name='freighter'):
    if name == 'freighter_hatch': return hatch()
    ferry = name == 'freighter_ferry'; holds = () if ferry else HOLDS; rnd = random.Random(8 if ferry else 5); p = [skin(-3, 2.6, 'hullred', 0.93, 0.98), skin(2.6, 3.0, 'subyellow' if ferry else 'subcream', 0.985, 0.99), skin(3.0, 7.3, 'subcream' if ferry else 'hullgrey', 0.99, 1.03), deck(holds)]
    # the rail's cap, broken in places
    for (a, u), (b, v) in zip(OUT, OUT[1:]):
        for s in (-1, 1):
            if (a, s) in ((4, 1), (-6, -1)): continue
            p.append(rod((a, 7.32, s * u * 1.03), (b, 7.32, s * v * 1.03), 0.11, 'timber', verts=6))
    # the holds: walls with ribs, a floor under sand, a raised edge
    for a, b in holds:
        for s in (-1, 1):
            p.append(B((a + b) / 2, (DECK + FLOOR) / 2 - 0.12, s * (HZ + 0.13), b - a + 0.4, DECK - FLOOR + 0.1, 0.2, 'hullrust', 0)); p.append(B((a + b) / 2, DECK + 0.32, s * (HZ + 0.12), b - a + 0.5, 0.7, 0.26, 'iron', 0.04))
            for k in range(6): p.append(B(a + 1.3 + k * (b - a - 2.6) / 5, (DECK + FLOOR) / 2 - 0.1, s * (HZ - 0.06), 0.22, DECK - FLOOR - 0.2, 0.2, 'iron', 0.02))
        for x in (a - 0.13, b + 0.13): p.append(B(x, (DECK + FLOOR) / 2 - 0.12, 0, 0.2, DECK - FLOOR + 0.1, HZ * 2 + 0.05, 'hullrust', 0)); p.append(B(x, DECK + 0.32, 0, 0.26, 0.68, HZ * 2 - 0.02, 'iron', 0.04))
        p.append(B((a + b) / 2, FLOOR - 0.15, 0, b - a + 0.1, 0.3, HZ * 2 + 0.1, 'shingle2', 0))
    # the house aft: two storeys, a bridge with windows, the funnel leaning a little, a lifeboat still in its cradle
    p.append(B(-20.7, DECK + 1.3, 0, 9.2, 2.6, 9.4, 'subcream', 0.12)); p.append(B(-19.6, DECK + 3.85, 0, 5.2, 2.5, 7.2, 'subcream', 0.12)); p.append(B(-20.7, DECK + 2.66, 0, 9.9, 0.16, 10.2, 'timber2', 0.04)); p.append(B(-19.6, DECK + 5.2, 0, 5.9, 0.2, 8.2, 'timber2', 0.05))
    for k in range(5): p.append(B(-16.98, DECK + 4.2, -2.6 + k * 1.3, 0.1, 0.95, 0.95, 'glass', 0.02))
    for s in (-1, 1):
        for k in range(3): p.append(B(-21.4 + k * 1.7, DECK + 4.2, s * 3.61, 0.9, 0.9, 0.1, 'glass', 0.02)); 
        for k in range(4): x = -24 + k * 2.2; p.append(rod((x, DECK + 1.5, s * 4.68), (x, DECK + 1.5, s * 4.8), 0.42, 'brass', verts=14, bevel=0.03)); p.append(rod((x, DECK + 1.5, s * 4.78), (x, DECK + 1.5, s * 4.84), 0.3, 'glass', verts=12, bevel=0.01))
    p.append(B(-16.05, DECK + 1.05, 2.4, 0.12, 2.0, 1.0, 'timber', 0.03))
    p.append(rod((-22.6, DECK + 2.7, 0), (-23.3, DECK + 8.2, 0.5), 1.15, 'blue' if ferry else 'hullred', verts=20, bevel=0.06)); p.append(rod((-23.02, DECK + 6.0, 0.3), (-23.18, DECK + 7.2, 0.41), 1.27, 'subcream', verts=20, bevel=0.04))
    for s in (-1, 1): p.append(tube([V(-24.2, DECK + 2.7, s * 2.4), V(-24.2, DECK + 4.0, s * 2.4), V(-23.7, DECK + 4.35, s * 2.4)], 0.3, 'iron', 10, radii=[0.3, 0.3, 0.55]))
    b = sphere(1, V(-22.2, DECK + 3.5, -4.3), 'subcream', 18, 10, (2.3, 0.75, 0.7)); p.append(b)
    if ferry: p += train_deck()
    # masts: one stands between the holds with its derricks, one lies over the side
    else:
        p.append(rod((3, DECK, 0), (3, DECK + 11, 0), 0.32, 'timber', r2=0.2, verts=10)); p.append(rod((3, DECK + 1.6, 0.2), (7.5, DECK + 8.6, 7.4), 0.16, 'timber', verts=8)); p.append(rod((3, DECK + 1.6, -0.2), (-1.5, DECK + 8.8, -7.4), 0.16, 'timber', verts=8)); p.append(rod((3, DECK + 9.8, 0), (7.5, DECK + 8.6, 7.4), 0.05, 'iron', verts=5)); p.append(rod((3, DECK + 9.8, 0), (-1.5, DECK + 8.8, -7.4), 0.05, 'iron', verts=5))
        p.append(cyl(0.8, 0.5, V(3, DECK + 7.6, 0), 'timber2', 14, 0.05)); p.append(rod((22.3, DECK + 0.4, 0.4), (17.5, 0.6, 11.5), 0.3, 'timber', r2=0.18, verts=10))
    # the bow: winch, two bollards, an anchor at the side
    if not ferry: p.append(place(ring(0, 0.55, 0.16, 'iron', 16, 6), V(22.6, DECK + 0.75, 0.9), (0, 0, 90))); p.append(rod((22.6, DECK + 0.75, -1.4), (22.6, DECK + 0.75, 1.4), 0.36, 'iron', verts=12))
    for s in (-1, 1):
        if not ferry: p.append(B(22.6, DECK + 0.35, s * 1.55, 0.9, 0.9, 0.25, 'iron', 0.04))
        p.append(rod((25.2 if ferry else 24.6, DECK, s * 0.9), (25.2 if ferry else 24.6, DECK + 0.75, s * 0.9), 0.2, 'iron', verts=10))
    for s in (-1, 1): p.append(rod((23.2, 4.9, s * 4.62), (23.6, 2.7, s * 4.55), 0.14, 'iron', verts=8)); p.append(tube([V(22.6, 3.4, s * 4.95), V(23.2, 2.6, s * 4.75), V(23.6, 2.5, s * 4.6), V(24.2, 2.7, s * 4.2), V(24.6, 3.5, s * 3.85)], 0.15, 'iron', 7))
    # growth: soft cushions of weed and sponge on deck, house and rail
    for k in range(26):
        a = rnd.random(); x = -27 + 52 * rnd.random(); s = rnd.choice((-1, 1)); z = s * width(x) * (1.0 if a < .55 else 0.86); y = 7.35 if a < .55 else DECK + 0.05
        if a >= .55 and (ferry and x > -16 or any(h[0] - 1 < x < h[1] + 1 for h in holds)): z = s * (min(6.1, width(x) * 0.9) if ferry else 6.1)
        r = 0.35 + 0.5 * rnd.random(); p.append(sphere(r, V(x, y, z), rnd.choice(('leaf3', 'leaf4', 'flower_p', 'flower_r', 'leaf4')), 10, 6, (1.3, 1, 0.55), noise=0.12, seed=k))
    return apply_loc(join(p, name))
