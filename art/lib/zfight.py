"""Finds flicker (z-fighting) in a joined model: faces of different pieces (mesh islands) lying in the same plane, facing the same way
and overlapping. On screen the GPU cannot decide which is in front, so the two colours or patterns flicker as the camera moves.
Used by `python3 art/build.py <model> --zfight` (no bake). Report: pairs of palette colours, faces, overlapping area, an example spot."""
import bmesh
import numpy as np
from mathutils import Vector

def islands(bm):
    """island number per face (faces joined through shared edges)"""
    isl = [-1] * len(bm.faces); k = 0
    for f in bm.faces:
        if isl[f.index] >= 0: continue
        stack = [f]; isl[f.index] = k
        while stack:
            g = stack.pop()
            for e in g.edges:
                for h in e.link_faces:
                    if isl[h.index] < 0: isl[h.index] = k; stack.append(h)
        k += 1
    return isl

def inside(p, poly):
    """point p (2D) inside a convex-or-not polygon (2D list), even-odd rule"""
    c = False; n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1] + 1e-12) + a[0]: c = not c
    return c

def find(o, gap=0.004, min_area=0.0004):
    """pairs of overlapping same-plane faces from different islands, closer than `gap` metres"""
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bm.normal_update()
    isl = islands(bm)
    mats = [m.name for m in o.data.materials] if o.data.materials else ['-']
    F = [f for f in bm.faces if f.calc_area() > min_area and f.normal.z > -0.7]   # undersides are never seen
    N = np.array([tuple(f.normal) for f in F]); C = np.array([tuple(f.calc_center_median()) for f in F]); D = np.einsum('ij,ij->i', N, C)
    # bucket by rounded normal; compare only within a bucket
    key = {}
    for i, n in enumerate(N): key.setdefault(tuple(np.round(n * 20).astype(int)), []).append(i)
    out = {}
    for idx in key.values():
        if len(idx) < 2: continue
        idx = np.array(idx); order = idx[np.argsort(D[idx])]
        for a in range(len(order)):
            i = order[a]
            for b in range(a + 1, len(order)):
                j = order[b]
                if D[j] - D[i] > gap: break
                if isl[F[i].index] == isl[F[j].index] or N[i] @ N[j] < 0.998: continue
                # in-plane coordinates of face i; does j's centre (or i's) fall inside the other?
                n = Vector(N[i]); t = n.orthogonal().normalized(); s = n.cross(t)
                P = lambda v: (v.dot(t), v.dot(s))
                pi = [P(v.co) for v in F[i].verts]; pj = [P(v.co) for v in F[j].verts]
                if not (inside(P(Vector(C[j])), pi) or inside(P(Vector(C[i])), pj)): continue
                k = tuple(sorted((mats[F[i].material_index], mats[F[j].material_index])))
                e = out.setdefault(k, [0, 0.0, None]); e[0] += 1; e[1] += min(F[i].calc_area(), F[j].calc_area())
                if e[2] is None:
                    def bb(k):
                        vs = [v.co for f in bm.faces if isl[f.index] == k for v in f.verts]
                        return tuple(round(min(v[a] for v in vs), 2) for a in range(3)) + tuple(round(max(v[a] for v in vs), 2) for a in range(3))
                    e[2] = (tuple(round(float(x), 2) for x in C[i]), 'pieces', bb(isl[F[i].index]), bb(isl[F[j].index]))
    bm.free()
    return sorted(out.items(), key=lambda kv: -kv[1][1])
