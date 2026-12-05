"""Platform pieces for the stations (4.1 m long, centred on x; the station frame: x along the track, y up, z away from the track):
brick-faced body, paving, a stone coping with a white edge line. v 0 plain (it reaches under the building's front wall), 1 with a
lamp, 2 with a back railing, 3 railing + lamp + bench + planter; ramp(dir): the end ramp, paving sloping down to the ground
(dir +1 falls toward +x)."""
import random
from models.station import B, rod, V, lamp, bench, planter, apply_loc, PY
from lib.kit import join, box

L = 4.1

def piece(v, rnd=None):
    rnd = rnd or random.Random(3 + v)
    parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    zb = 6.5 if v == 0 else 5.7
    parts.append(B(0, -0.1, (1.62 + zb) / 2, L, 2.08, zb - 1.62, 'sbrick', 0.04))
    parts.append(B(0, 0.965, (1.94 + zb) / 2, L - 0.01, 0.07, zb - 1.94, 'pave', 0.015))
    parts.append(B(0, 0.95, 1.74, L, 0.13, 0.5, 'sstone', 0.03))
    parts.append(B(0, 1.018, 1.56, L, 0.01, 0.14, 'edge', 0.003))
    if v in (1, 3): lamp(parts, 0.2, PY, 5.15)
    if v >= 2:
        for x in (-L / 2 + 0.06, 0): parts.append(B(x, PY + 0.55, 5.6, 0.08, 1.1, 0.08, 'siron', 0.015))
        for yy in (0.5, 1.05): parts.append(B(0, PY + yy, 5.6, L, 0.04, 0.04, 'siron', 0.01))
        x = -L / 2 + 0.2
        while x < L / 2: parts.append(rod((x, PY + 0.06, 5.6), (x, PY + 1.04, 5.6), 0.012, 'siron', verts=4)); x += 0.2
    if v == 3: bench(parts, -1.0, PY, 5.05, 1.7); planter(parts, rnd, 1.2, PY, 5.15, 0.28)
    return apply_loc(join(parts, 'plat%d' % v))

def ramp(d):
    """paving falling from the platform top to the ground over 4.1 m (toward +x when d = 1), brick side walls, a handrail at the back"""
    import bmesh
    from lib.kit import _obj
    parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    y1, y0 = PY + 0.02, -0.16
    def top(u, z): return (u * d, y1 + (y0 - y1) * (u + L / 2) / L, z)
    def slab(z0, z1, t, col, lift=0.0):
        bm = bmesh.new()
        q = [top(-L / 2, z0), top(L / 2, z0), top(L / 2, z1), top(-L / 2, z1)]
        vs = [bm.verts.new(V(p[0], p[1] + lift, p[2])) for p in q] + [bm.verts.new(V(p[0], p[1] + lift - t, p[2])) for p in q]
        for f in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)): bm.faces.new([vs[i] for i in f])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return _obj('slab', bm, col, smooth=False)
    parts.append(slab(1.62, 5.7, 0.08, 'pave'))
    parts.append(slab(1.5, 1.62, 0.1, 'sstone', 0.01))
    # the body under the paving: brick, from the slope down to the ground below
    for z0, z1 in ((1.5, 5.7),):
        parts.append(slab(z0, z1, 1.3, 'sbrick', -0.08))
    for u in (-L / 2 + 0.1, 0, L / 2 - 0.1):
        p = top(u, 5.55); parts.append(B(p[0], p[1] + 0.5, p[2], 0.07, 1.0, 0.07, 'siron', 0.015))
    a = top(-L / 2, 5.55); b = top(L / 2, 5.55)
    from models.station import beam
    parts.append(beam((a[0], a[1] + 1.0, a[2]), (b[0], b[1] + 1.0, b[2]), 0.05, 0.05, 'siron'))
    return apply_loc(join(parts, 'platE' + ('a' if d > 0 else 'b')))
