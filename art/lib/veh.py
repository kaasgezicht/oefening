"""Rolling stock for the game, written straight into its own model format (game/src/render/WebModels.cs, kind veh): position, normal, colour, material
and moving part per vertex. Plain Python: no bake; Blender (bpy) is only used for its ray casting, to darken corners (no bpy: no soft shadow, same shape).
x forward, y up, z sideways, metres, rail top at y = 0. Edges are rounded by a small chamfer whose normals run on from the faces beside it (44 triangles a box).
Materials: 0 matte paint, 1 metal, 2 glass, 3 dull, 4 lamp, 7 inside, 8 grain, 11 glossy paint.
Moving parts (M.move): 1 turns with a wheel (axle x, y, radius) · 2 / 3 coupling rods (crank radius, 0, wheel radius), left / right · 4 connecting rod · 5 crosshead,
piston rod, union link · 6 eccentric rod · 7 expansion link · 8 radius rod · 9 combination lever · 10 valve spindle (side 0 or 1, height, wheel radius)
12 loose cargo (floor under it, lowest level) · 13 a layer of cargo (from which load, where it hides)"""
import gzip, math, os, struct
import numpy as np
V = lambda *a: np.array(a, float)
def unit(a): a = np.asarray(a, float); return a / (np.linalg.norm(a) or 1)
def frame(d):
    d = unit(d); h = V(0, 1, 0) if abs(d[1]) < .9 else V(1, 0, 0); u = unit(np.cross(d, h)); return d, u, np.cross(d, u)

class Model:
    def __init__(M, level=0, skip=()):
        """level 0 (whole) to 3 (from afar): rounder or flatter, chamfers off from 2; skip: names of parts that level leaves out"""
        M.p, M.n, M.c, M.a, M.t, M.anim, M.parts, M.level, M.skip, M.piece, M.of = [], [], [], [], [], (0, 0, 0, 1), {}, level, set(skip), 0, []
    def sg(M, seg, least=5): return max(least, round(seg * (1, .6, .4, .3)[M.level]))
    def move(M, *anim): M.anim = tuple(anim) if anim else (0, 0, 0, 1)
    def add(M, pts, nrm, tri, col, mat, name='part'):
        """tri: corners turning counter-clockwise seen from outside; turned round here where the normals say otherwise"""
        if name in M.skip: return
        M.piece += 1; b = len(M.p); pts = np.asarray(pts, float); nrm = np.asarray(nrm, float)
        for p, n in zip(pts, nrm): M.p.append(p); M.n.append(unit(n)); M.c.append((*col, mat)); M.a.append(M.anim)
        k = 0
        for i, j, l in tri:
            f = np.cross(pts[j] - pts[i], pts[l] - pts[i])
            if np.dot(f, f) < 1e-16: continue
            if np.dot(f, nrm[i] + nrm[j] + nrm[l]) < 0: j, l = l, j
            M.t.append((b + i, b + j, b + l)); M.of.append((M.piece, name)); k += 1
        M.parts[name] = M.parts.get(name, 0) + k

    # ---- shapes
    def obox(M, c, X, Y, Z, col, mat=0, bevel=.015, name='box'):
        """a block from its middle and three half axes"""
        c = V(*c); ax = [np.asarray(q, float) for q in (X, Y, Z)]; ln = [np.linalg.norm(q) for q in ax]; un = [q / l for q, l in zip(ax, ln)]; b = min(bevel, min(ln) * .6) if M.level < 1 or (M.level < 2 and bevel >= .02) else 0; P, N, T, at = [], [], [], {}
        for f in range(3):
            for s in (-1, 1):
                for i in (-1, 1):
                    for j in (-1, 1):
                        sg = [0, 0, 0]; sg[f] = s; o = [q for q in range(3) if q != f]; sg[o[0]], sg[o[1]] = i, j; at[(f, *sg)] = len(P)
                        P.append(c + sum(un[q] * sg[q] * (ln[q] - (0 if q == f else b)) for q in range(3))); N.append(un[f] * s)
                q = len(P) - 4; T += [(q, q + 1, q + 3), (q, q + 3, q + 2)]
        if b > 1e-4:
            for e in range(3):
                f, g = [q for q in range(3) if q != e]
                for s in (-1, 1):
                    for t in (-1, 1):
                        k = []
                        for face in (f, g):
                            for w in (-1, 1): sg = [0, 0, 0]; sg[f], sg[g], sg[e] = s, t, w; k.append(at[(face, *sg)])
                        T += [(k[0], k[1], k[3]), (k[0], k[3], k[2])]
            for s in (-1, 1):
                for t in (-1, 1):
                    for w in (-1, 1): T.append(tuple(at[(f, s, t, w)] for f in range(3)))
        M.add(P, N, T, col, mat, name)
    def box(M, c, size, col, mat=0, bevel=.015, name='box'): M.obox(c, V(size[0] / 2, 0, 0), V(0, size[1] / 2, 0), V(0, 0, size[2] / 2), col, mat, bevel, name)
    def face(M, c, w, h, s, col, mat=0, name='box'):
        """only the outer side of a flat strip on a wall: middle, width, height, side (+1 / -1): two triangles"""
        c = V(*c); M.add([c + V(i * w / 2, j * h / 2, 0) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [V(0, 0, s)] * 4, [(0, 1, 2), (0, 2, 3)], col, mat, name)
    def bar(M, a, b, z, w, d, col, mat=0, bevel=.012, name='bar'):
        """a flat bar in the side view from a to b (x, y) at depth z: w high, d thick"""
        q = V(b[0] - a[0], b[1] - a[1], 0); l = np.linalg.norm(q); u = q / l; M.obox(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, z), u * l / 2, V(-u[1], u[0], 0) * w / 2, V(0, 0, d / 2), col, mat, bevel, name)
    def lathe(M, o, d, prof, col, mat=0, seg=24, a0=0, a1=2 * math.pi, sharp=35, name='lathe'):
        """a profile [(way along d, radius)] turned round the line from o along d; corners up to `sharp` degrees are smooth"""
        seg = M.sg(seg); d, u, w = frame(d); o = V(*o); pr = [np.asarray(q, float) for q in prof]; nr = []
        for a, b in zip(pr, pr[1:]): t = b - a; nr.append(unit(V(-t[1], t[0])) if np.linalg.norm(t) > 1e-9 else None)
        rows = []
        for i, q in enumerate(pr):
            l, r = nr[i - 1] if i else None, nr[i] if i < len(nr) else None
            if l is not None and r is not None and np.dot(l, r) > math.cos(math.radians(sharp)): rows.append((q, l + r, i, i))
            else:
                if l is not None: rows.append((q, l, i, 'end'))
                if r is not None: rows.append((q, r, i, 'start'))
        P, N, T = [], [], []; full = abs(a1 - a0 - 2 * math.pi) < 1e-6; an = [a0 + (a1 - a0) * k / seg for k in range(seg + 1)]
        for q, nn, _, _ in rows:
            for a in an: e = u * math.cos(a) + w * math.sin(a); P.append(o + d * q[0] + e * q[1]); N.append(d * nn[0] + e * nn[1])
        for r in range(len(rows) - 1):
            if rows[r][2] == rows[r + 1][2]: continue
            for k in range(seg): i = r * (seg + 1) + k; j = i + seg + 1; T += [(i, i + 1, j + 1), (i, j + 1, j)]
        M.add(P, N, T, col, mat, name)
    def cyl(M, a, b, r, col, mat=0, seg=16, r2=None, bevel=.012, name='cyl'):
        a, b = V(*a), V(*b); l = np.linalg.norm(b - a); r2 = r if r2 is None else r2; e = min(bevel, l * .3, r * .4, r2 * .4) if M.level < 1 else 0
        M.lathe(a, b - a, [(0, 0), (0, r - e), (e, r), (l - e, r2), (l, r2 - e), (l, 0)] if e > .003 else [(0, 0), (0, r), (l, r2), (l, 0)], col, mat, seg, sharp=50 if e > .003 else 35, name=name)
    def tube(M, pts, r, col, mat=0, seg=8, name='tube'):
        """a pipe through points; its bends are rounded by one point more on each side"""
        seg = M.sg(seg, 4 if M.level else 5); pts = [V(*q) for q in pts]; o = [pts[0]]
        for a, b, c in zip(pts, pts[1:], pts[2:]):
            if M.level: o.append(b); continue
            k = min(3 * r + .03, np.linalg.norm(a - b) * .4, np.linalg.norm(c - b) * .4); o += [b + unit(a - b) * k, b + (unit(a - b) + unit(c - b)) * k * .29, b + unit(c - b) * k]
        o.append(pts[-1]); P, N, T = [], [], []; _, u, w = frame(o[1] - o[0])
        for i, q in enumerate(o):
            d = unit(o[min(i + 1, len(o) - 1)] - o[max(i - 1, 0)]); u = unit(u - d * np.dot(u, d)); w = np.cross(d, u)
            for k in range(seg + 1): a = 2 * math.pi * k / seg; e = u * math.cos(a) + w * math.sin(a); P.append(q + e * r); N.append(e)
        for i in range(len(o) - 1):
            for k in range(seg): j = i * (seg + 1) + k; T += [(j, j + 1, j + seg + 2), (j, j + seg + 2, j + seg + 1)]
        M.add(P, N, T, col, mat, name)
    def plate(M, out, z0, z1, col, mat=0, name='plate'):
        """a sheet with the outline `out` [(x, y)] (convex, or seen whole from its first point), between z0 and z1"""
        out = [V(*q) for q in out]; n = len(out); P, N, T = [], [], []
        for z, s in ((max(z0, z1), 1), (min(z0, z1), -1)):
            b = len(P); P += [V(*q, z) for q in out]; N += [V(0, 0, s)] * n; T += [(b, b + i, b + i + 1) for i in range(1, n - 1)]
        mid = sum(out) / n
        for i in range(n):
            a, b = out[i], out[(i + 1) % n]; t = b - a; nn = unit(V(t[1], -t[0], 0)); ar = sum(out[k][0] * out[(k + 1) % n][1] - out[(k + 1) % n][0] * out[k][1] for k in range(n)); nn = nn if ar > 0 else -nn
            k = len(P); P += [V(*a, z0), V(*b, z0), V(*b, z1), V(*a, z1)]; N += [nn] * 4; T += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
        M.add(P, N, T, col, mat, name)
    def loft(M, rows, col, mat=0, flip=1, name='loft'):
        """a smooth sheet over a grid of points rows[i][j]; its normal is the cross product of the two directions (times flip)"""
        g = np.array(rows, float); du, dv = np.gradient(g, axis=0), np.gradient(g, axis=1); n = np.cross(du, dv) * flip; a, b = g.shape[:2]
        M.add(g.reshape(-1, 3), n.reshape(-1, 3), [t for i in range(a - 1) for j in range(b - 1) for t in ((i * b + j, i * b + j + 1, (i + 1) * b + j + 1), (i * b + j, (i + 1) * b + j + 1, (i + 1) * b + j))], col, mat, name)
    def rivets(M, a, b, n, nz, col, mat=0, r=.014):
        for k in range(n): q = V(*a) + (V(*b) - V(*a)) * (k + .5) / n; M.lathe(q, nz, [(0, r), (r * .6, r * .7), (r * .8, 0)], col, mat, 5, sharp=80, name='rivets')

    # ---- parts every vehicle has
    def wheel(M, x, r, z, col, spokes=0, crank=None, weight=0, tyre=(.52, .53, .55), seg=None, w=.13, lite=False):
        """a wheel with tyre and flange; spokes 0: a disc. crank (radius, angle): the boss of its pin; weight: how wide its counterweight is (rad)"""
        s = 1 if z > 0 else -1; y = r; M.move(1, x, y, r); seg = seg or (40 if r > .8 else 28); o = V(x, y, z); d = V(0, 0, s); h = w / 2
        if M.level == 3: M.lathe(o, d, [(-h, r * .8), (-h, r), (h, r), (h, r - .08)], tyre, 1, 40 if r > .8 else 30, name='tyres'); M.lathe(o, d, [(h * .8, r - .06), (h * .8, 0)], tuple(q * .7 for q in col), 0, 40 if r > .8 else 30, name='tyres'); M.move(); return
        if lite:   # (coaches and wagons: many, small and half hidden)
            seg = (22, 18, 14, 10)[M.level]; M.lathe(o, d, [(-h - .03, r - .08), (-h - .03, r + .026), (-h + .01, r + .02), (-h + .025, r), (h, r - .008), (h, r - .08)], tyre, 1, seg, name='tyres')
            M.lathe(o, d, [(h, r - .08), (h - .03, r - .09), (h - .055, .16 * r + .06), (h + .012, .14 * r + .05), (h + .012, 0)], col, 0, seg, name='tyres'); M.move(); return
        if M.level == 2: M.lathe(o, d, [(-h, r - .09), (-h, r), (h, r), (h, r - .09), (-h, r - .09)], tyre, 1, seg, name='tyres')
        else: M.lathe(o, d, [(-h - .03, r - .09), (-h - .03, r + .012), (-h - .012, r + .028), (-h + .012, r + .022), (-h + .03, r), (h - .008, r - .004), (h, r - .012), (h, r - .075), (-h - .03, r - .09)], tyre, 1, seg, sharp=50, name='tyres')
        M.lathe(o, d, [(-h, r - .15), (-h, r - .07), (h - .015, r - .07), (h - .015, r - .14), (h - .03, r - .15), (-h, r - .15)], col, 0, seg, name='rims'); hub = .13 * r + .06
        M.lathe(o, d, [(-h, 0), (-h, hub), (h - .01, hub), (h + .02, hub * .8), (h + .02, .06), (h + .03, .055), (h + .03, 0)], col, 0, 18, name='hubs')
        if not spokes: M.lathe(o, d, [(-.02, hub * .8), (-.035, (hub + r) / 2), (-.02, r - .13)], col, 0, seg, name='rims'); M.lathe(o, d, [(.03, r - .13), (.01, (hub + r) / 2), (.03, hub * .8)], col, 0, seg, name='rims')
        ns = (6, 4, 3, 3)[M.level]
        for k in range(spokes):
            a = 2 * math.pi * (k + .5) / spokes; e = V(math.cos(a), math.sin(a), 0); t = V(-e[1], e[0], 0); l0, l1 = hub * .85, r - .13; b0, b1 = .05 * r + .012, .032 * r + .01; P, N = [], []
            for l, b in ((l0, b0), (l1, b1)):
                for q in range(ns): g = 2 * math.pi * (q + .5) / ns; nn = t * math.cos(g) + V(0, 0, 1) * math.sin(g); P.append(o + e * l + t * math.cos(g) * b + V(0, 0, 1) * math.sin(g) * h * .55); N.append(nn)
            M.add(P, N, [q for i in range(ns) for q in ((i, (i + 1) % ns, ns + (i + 1) % ns), (i, ns + (i + 1) % ns, ns + i))], col, 0, 'spokes')
        if weight and crank:
            a = crank[1] + math.pi; k = 10; an = [a - weight / 2 + weight * i / k for i in range(k + 1)]; ch = (r - .13) * math.cos(weight / 2)
            M.plate([(x + math.cos(q) * (r - .13), y + math.sin(q) * (r - .13)) for q in an], z - s * h * .5, z + s * h * .75, col, 0, 'weights')
        if crank:
            c, a = crank; q = o + V(math.cos(a), math.sin(a), 0) * c; M.lathe(q, d, [(-h * .6, .15), (h, .15), (h + .02, .12), (h + .02, 0)], col, 0, 14, name='hubs'); M.obox(o + V(math.cos(a), math.sin(a), 0) * c * .55 + d * .01, V(math.cos(a), math.sin(a), 0) * c * .5, V(-math.sin(a), math.cos(a), 0) * .14, V(0, 0, h * .9), col, 0, .02, 'hubs')
        M.move()
    def axle(M, x, r, col, t=.075, z=.75): M.move(1, x, r, r); M.cyl((x, r, -z), (x, r, z), t, col, 3, 10, name='axles'); M.move()
    def buffer(M, x, e, z, y=1.025, L=.65, dark=(.1, .1, .11), steel=(.55, .56, .58), oval=False):
        """a buffer on a beam at x, its face L further out (e = +1 front, -1 rear)"""
        d = (e, 0, 0); M.box((x + e * .02, y, z), (.04, .36, .36), dark, 3, .01, 'buffers'); M.lathe((x + e * .04, y, z), d, [(0, .155), (.05, .15), (.07, .125), (L * .55, .115), (L * .55, 0)], dark, 3, 18, name='buffers')
        M.lathe((x, y, z), d, [(L * .5, .075), (L - .06, .075), (L - .05, .2), (L - .035, .225), (L - .012, .225), (L, .19), (L + .004, 0)], steel, 1, 22, name='buffers')
    def coupling(M, x, e, y=1.0, dark=(.1, .1, .11), red=(.55, .08, .06)):
        M.box((x + e * .1, y, 0), (.2, .13, .11), dark, 3, .02, 'coupling'); M.tube([(x + e * .16, y + .02, 0), (x + e * .36, y + .02, 0), (x + e * .42, y - .05, 0), (x + e * .34, y - .1, 0)], .035, dark, 3, 7, 'coupling')
        for z in (-.05, .05): M.tube([(x + e * .24, y, z), (x + e * .27, y - .22, z), (x + e * .22, y - .42, z)], .017, dark, 3, 6, 'coupling')
        M.cyl((x + e * .22, y - .26, -.08), (x + e * .22, y - .26, .08), .03, dark, 3, 8, name='coupling')
        for z in (-.36, .36): M.tube([(x, y - .02, z), (x + e * .14, y - .04, z), (x + e * .2, y - .3, z * 1.05), (x + e * .16, y - .46, z * 1.1)], .028, (.07, .07, .075), 3, 7, 'hoses'); M.cyl((x + e * .165, y - .44, z * 1.1), (x + e * .15, y - .52, z * 1.1), .042, red, 0, 8, name='hoses')
    def text(M, s, o, right, up, h, col, mat=1, d=.012, bevel=.004):
        """figures of flat strokes: o = middle, right and up = the way they read"""
        R, U = unit(right), unit(up); O = V(*o); nz = np.cross(R, U); w, t = h * .56, h * .15; seg = {'0': 'abcdef', '1': 'bc', '2': 'abged', '3': 'abgcd', '4': 'fgbc', '5': 'afgcd', '6': 'afgcde', '7': 'abc', '8': 'abcdefg', '9': 'abcdfg', 'A': 'abcefg', 'B': 'abcdefg', 'G': 'acdef', 'N': 'abcef', 'O': 'abcdef', 'P': 'abefg', 'R': 'abefgk', 'S': 'acdfg', 'T': 'amn'}
        P = {'a': (0, 1, 1, 0), 'd': (0, -1, 1, 0), 'g': (0, 0, 1, 0), 'b': (1, .5, 0, 1), 'c': (1, -.5, 0, 1), 'e': (-1, -.5, 0, 1), 'f': (-1, .5, 0, 1), 'm': (0, .5, 0, 1), 'n': (0, -.5, 0, 1)}; adv = [h * (.35 if q in ' 1' else .82) for q in s]; x = -sum(adv) / 2
        for q, a in zip(s, adv):
            for g in seg.get(q, ''):
                if g == 'k': d1 = R * (w - t) / 2 - U * (h - t) / 2; M.obox(O + R * (x + a / 2 + w * .12) - U * (h - t) * .25 + nz * d / 2, d1 * .5 * 1.1, unit(np.cross(nz, d1)) * t * .5, nz * d / 2, col, mat, bevel, 'figures'); continue
                i, j, hz, vt = P[g]; cx = x + a / 2 + (0 if q == '1' else i * (w - t) / 2); M.obox(O + R * cx + U * j * (h - t) / 2 + nz * d / 2, R * (w / 2 if hz else t / 2), U * (h / 4 + t / 4 if vt else t / 2), nz * d / 2, col, mat, bevel, 'figures')
            x += a

    # ---- the file
    def shade(M, rays=28, far=1.1, strength=.62, flat=()):
        """darkens what lies in a corner: the share of rays from each vertex that hit something within `far`; the names in `flat` are large
        boards with corners only where things meet: they are measured in their middle, or the whole wall goes dark"""
        try: import bpy; from mathutils.bvhtree import BVHTree; from mathutils import Vector
        except ImportError: print('no bpy: without soft shadow'); return
        tree = BVHTree.FromPolygons([tuple(q) for q in M.p], [t for t in M.t if M.a[t[0]][0] not in (12, 13)]); ga = math.pi * (3 - 5 ** .5); done = {}; mid = {}
        for i, t in enumerate(M.t):
            if M.of[i][1] in flat: [mid.setdefault(int(q), []).append(sum(M.p[k] for k in t) / 3) for q in t]
        dirs = [(math.sqrt((k + .5) / rays), k * ga, math.sqrt(1 - (k + .5) / rays)) for k in range(rays)]
        for i, (p, n) in enumerate(zip(M.p, M.n)):
            if M.c[i][3] in (2, 4): continue
            key = (*np.round(p, 3), *np.round(n, 2)); o = done.get(key)
            if i in mid: p = p * .35 + sum(mid[i]) / len(mid[i]) * .65; key = (*key, i); o = None
            if o is None:
                _, u, w = frame(n); o = 0; P = Vector(p + n * .012)
                for r, a, z in dirs:
                    h = tree.ray_cast(P, Vector(n * z + (u * math.cos(a) + w * math.sin(a)) * r), far)
                    if h[0] is not None: o += 1 - h[3] / far * .6
                o = done[key] = 1 - strength * min(1, o / rays * 1.25)
            c = M.c[i]; M.c[i] = (c[0] * o, c[1] * o, c[2] * o, c[3])
    def shift(M, dx):
        M.p = [q + V(dx, 0, 0) for q in M.p]; M.a = [(a[0], a[1] + dx, *a[2:]) if a[0] == 1 else a for a in M.a]
    def flicker(M, near=.003, least=.0004):
        """pieces that lie in one plane, face the same way and overlap: the screen cannot tell which is in front"""
        pl, bad = {}, {}
        for i, t in enumerate(M.t):
            if M.a[t[0]][0]: continue   # (what moves lies elsewhere the next moment)
            a, b, c = (M.p[q] for q in t); n = np.cross(b - a, c - a); ar = np.linalg.norm(n) / 2
            if ar < least: continue
            n = n / (2 * ar); d = float(np.dot(n, a)); k = tuple(np.round(n * 50).astype(int))
            for e in (0, 1): pl.setdefault((*k, math.floor(d / near / 2 + e / 2), e), []).append((i, n, d, a, b, c))
        def inside(q, a, b, c, n): return all(np.dot(np.cross(v - u, q - u), n) > 1e-7 for u, v in ((a, b), (b, c), (c, a)))
        for l in pl.values():
            for x, (i, n, d, *A) in enumerate(l):
                for j, m, g, *B in l[x + 1:]:
                    if M.of[i][0] == M.of[j][0] or abs(d - g) > near or M.c[M.t[i][0]] == M.c[M.t[j][0]]: continue   # (one colour: nothing to see)
                    qs = lambda T: [sum(T) / 3] + [T[k] * .8 + sum(T) / 15 for k in range(3)]
                    hit = next((q for q in qs(A) if inside(q, *B, n)), None); hit = hit if hit is not None else next((q for q in qs(B) if inside(q, *A, n)), None)
                    if hit is not None: bad.setdefault((M.of[i][1], M.of[j][1]), []).append((*np.round(hit, 2).tolist(), *np.round(n, 1).tolist()))
        for k, v in sorted(bad.items(), key=lambda q: -len(q[1])): print('  flicker', k, len(v), v[0], v[-1])
        return bad
    def bounds(M): a = np.array(M.p); return a.min(0), a.max(0)
    def save(M, name):
        out = os.path.join(os.path.dirname(__file__), '..', '..', 'game', 'trains'); os.makedirs(out, exist_ok=True); nv = len(M.p); b = bytearray(b'TRWM' + struct.pack('<BBHII', 1, 1, 36, nv, len(M.t) * 3))
        q = lambda v: max(-127, min(127, round(v * 127))); c8 = lambda v: max(0, min(255, round(v * 127.5)))
        for p, n, c, a in zip(M.p, M.n, M.c, M.a): b += struct.pack('<fffbbbBBBBBffff', *p, *(q(v) for v in n), int(c[3]), *(c8(v) for v in c[:3]), 0, *map(float, a))
        for t in M.t: b += struct.pack('<III', *t)
        f = os.path.join(out, ''.join('+' + ch.lower() if ch.isupper() else ch for ch in name) + '.wm'); open(f, 'wb').write(gzip.compress(bytes(b), 9, mtime=0)); lo, hi = M.bounds()
        print(f'{name}: {len(M.t)} triangles, {nv} points, {os.path.getsize(f) // 1024} kB, x {lo[0]:.2f} to {hi[0]:.2f}, y {lo[1]:.2f} to {hi[1]:.2f}, z {lo[2]:.2f} to {hi[2]:.2f}')
    def count(M): print(sum(M.parts.values()), dict(sorted(M.parts.items(), key=lambda q: -q[1])))
