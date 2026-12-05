"""The small Victorian railway station (the web game's approved "Ravenbrook" design, Nov 2026) in the soft style: a two-storey red
brick house with a big cross gable over the platform, a one-storey wing with its own small gable, cream stone quoins, bands and
arched window dressings, slate roofs with bargeboards and finials, tall chimneys; a slate canopy on cast iron columns with a
valance, a hanging clock, name boards, gas lamps, benches, planters and a low wall with railings.

Laid out in the game's station frame (written here as x along the track, y up, z away from the track, as in the web version):
the rail top is y 0, the platform top y 1.0 and its edge z 1.5; the building stands behind the platform (z ≥ 5.7). The platform
itself is made of separate 4.1 m pieces (models plat0…plat3, platEa/platEb) so it can follow a curve."""
import math, random
import bmesh
from mathutils import Vector
from lib import kit
from lib.kit import box, cyl, sphere, tube, join, tile_row, PAL, _obj, _bevel

PAL.update({'slate': (0.30, 0.32, 0.37), 'slate2': (0.27, 0.29, 0.34), 'slate3': (0.34, 0.36, 0.41), 'slate4': (0.25, 0.26, 0.30),
            'sbrick': (0.62, 0.29, 0.20), 'sbrick2': (0.52, 0.24, 0.17), 'sstone': (0.88, 0.81, 0.64), 'sstone2': (0.83, 0.75, 0.58),
            'cream': (0.92, 0.86, 0.68), 'siron': (0.15, 0.24, 0.20), 'pave': (0.60, 0.42, 0.32), 'sdoor': (0.38, 0.17, 0.12),
            'board': (0.12, 0.20, 0.45), 'gold': (0.88, 0.70, 0.28), 'clockface': (0.96, 0.93, 0.84), 'wood': (0.48, 0.32, 0.19),
            'edge': (0.96, 0.94, 0.88), 'pot': (0.68, 0.38, 0.24)})

BAKE_EDGE = 2.0               # the game shader draws brick and slate; baked shading every 2 m is enough
PY = 1.0                      # platform top
G1, G2 = PY + 3.9, PY + 7.4   # first floor, eaves of the main house
SLATES = ['slate', 'slate2', 'slate3', 'slate', 'slate4']

def apply_loc(o):
    """moves the object's origin to the world origin, keeping its geometry where it is"""
    import bpy
    with bpy.context.temp_override(object=o, active_object=o, selected_editable_objects=[o], selected_objects=[o]):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o

def V(x, y, z):
    """station frame (x along the track, y up, z away from the track) → Blender (z up; the glTF export turns it back)"""
    return Vector((x, -z, y))

def B(cx, cy, cz, sx, sy, sz, col, bevel=0.03, segs=1):
    if min(sx, sy, sz) < 0.15 or max(sx, sy, sz) < 0.3: bevel = 0   # thin or small dressings: the shader does the stone
    return box((sx, sz, sy), V(cx, cy, cz), col, bevel=bevel, segs=segs)

def rod(a, b, r, col, r2=None, verts=8, bevel=0.01):
    """a round bar from a to b (station frame points)"""
    a, b = V(*a), V(*b); d = b - a
    if r < 0.04: verts, bevel = min(verts, 6), 0
    o = cyl(r, d.length, (a + b) / 2, col, verts, bevel, r2=r2)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return o

def beam(a, b, w, t, col, bevel=0.015):
    """a square bar from a to b, w wide (sideways) and t tall"""
    a, b = V(*a), V(*b); d = b - a
    o = box((w, t, d.length), (a + b) / 2, col, bevel=min(bevel, w * 0.3, t * 0.3) if min(w, t) > 0.05 else 0, segs=1)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return o

class Face:
    """a wall face: centre (x, z) on the wall, outward normal n and the direction t along it (both in the x-z plane), half width"""
    def __init__(self, x, z, n, t, half): self.x, self.z, self.n, self.t, self.half = x, z, n, t, half
    def p(self, u, y, off=0.0):
        return (self.x + self.t[0] * u + self.n[0] * off, y, self.z + self.t[1] * u + self.n[1] * off)
    def box(self, u, y, off, w, h, d, col, bevel=0.02):
        """a block on the face: w along it, h tall, d deep (its back on the wall plane + off)"""
        c = self.p(u, y, off + d / 2)
        sx, sz = (w, d) if abs(self.t[0]) > 0.5 else (d, w)
        return B(c[0], c[1], c[2], sx, h, sz, col, bevel)

def walls(x0, x1, z0, z1):
    xm, zm = (x0 + x1) / 2, (z0 + z1) / 2
    return {'front': Face(xm, z0, (0, -1), (1, 0), (x1 - x0) / 2), 'back': Face(xm, z1, (0, 1), (-1, 0), (x1 - x0) / 2),
            'left': Face(x0, zm, (-1, 0), (0, -1), (z1 - z0) / 2), 'right': Face(x1, zm, (1, 0), (0, 1), (z1 - z0) / 2)}

def block(parts, rnd, x0, x1, z0, z1, y0, y1, bands=(), faces=('front', 'back', 'left', 'right')):
    """a brick block with a stone plinth, stone bands and quoins up the corners"""
    parts.append(B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, 'sbrick', 0.04))
    F = walls(x0, x1, z0, z1)
    for k in faces:
        f = F[k]
        parts.append(f.box(0, y0 + 0.25, 0, f.half * 2 + 0.12, 0.5, 0.1, 'sstone', 0.03))
        for yb in bands: parts.append(f.box(0, yb, 0, f.half * 2 + 0.1, 0.16, 0.1, 'sstone', 0.03))
        for e in (-1, 1):
            y, j = y0 + 0.5, 0
            while y < y1 - 0.12:
                l = 0.3 if j % 2 else 0.52; hh = min(0.34, y1 - y)
                parts.append(f.box(e * (f.half - l / 2 + 0.03), y + hh / 2, 0, l, hh - 0.03, 0.09, rnd.choice(['sstone', 'sstone2']), 0.025))
                y += 0.36; j += 1
    return F

def gable(parts, f, half, yb, ya, col='sbrick'):
    """the brick triangle over a wall face, from yb to the apex at ya, 0.3 m thick"""
    bm = bmesh.new()
    pts = [f.p(-half, yb), f.p(half, yb), f.p(0, ya)]
    back = [f.p(-half, yb, -0.3), f.p(half, yb, -0.3), f.p(0, ya, -0.3)]
    vs = [bm.verts.new(V(*q)) for q in pts] + [bm.verts.new(V(*q)) for q in back]
    bm.faces.new(vs[0:3]); bm.faces.new(vs[3:6][::-1])
    for i in range(3):
        j = (i + 1) % 3; bm.faces.new((vs[i], vs[3 + i], vs[3 + j], vs[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = _obj('gable', bm, col, smooth=False); _bevel(o, 0.02, 1)
    parts.append(o)

def roof(parts, rnd, xc, zc, along_x, half_len, half, eave, rise, ov=0.35, gov=0.3, ends=(-1, 1), barge=True, crest=True, spike=1.3):
    """a slate gable roof: a deck and courses of slates on both slopes, cream bargeboards with a finial at each gable end, iron
    cresting on the ridge. Ridge along x (along_x) or along z, centred on (xc, zc); the eaves at height eave, the ridge rise above."""
    a = math.atan2(rise, half); L = (half + gov) / math.cos(a); n = max(3, round(L / 0.45)); step = L / n   # deep courses: the shader draws the slates in them
    Lx = 2 * half_len + 2 * ov
    group = []
    ridge = Vector((0, 0, eave + rise + 0.16))
    u = Vector((0, -math.cos(a), -math.sin(a))); nrm = Vector((0, -math.sin(a), math.cos(a)))
    bend = lambda x, y: -0.04 * (1 - (2 * x / Lx) ** 2)
    for side in (0, 1):
        sy = -1 if side else 1
        deck = kit.sheet(Lx - 0.08, L + 0.05, 0.16, (0, 0, 0), 'wood', 10, 4, bend=bend, bevel=0.04)
        p = ridge + u * (L / 2) - nrm * 0.2
        deck.location = (0, p.y * sy, p.z); deck.rotation_euler = (a, 0, math.pi if side else 0); group.append(deck)
        for i in range(n):
            # a course of slates: a few long slabs of slightly different shades, each course lapping the one below
            p = ridge + u * ((i + 0.6) * step) + nrm * (0.02 * (n - 1 - i) + 0.02)
            m = max(1, round(Lx / 2.6)); w = Lx / m
            for j in range(m):
                c = Vector((-Lx / 2 + (j + 0.5) * w + 0.08 * ((i % 2) - 0.5), 0, 0))
                sl = box((w - 0.02, step * 1.5, 0.035), (0, 0, 0), rnd.choice(SLATES), bevel=0)
                rot = Vector((a, 0, math.pi if side else 0))
                from mathutils import Euler
                off = c.copy(); off.rotate(Euler(rot))
                sl.location = (off.x + 0, p.y * sy + off.y, p.z + off.z); sl.rotation_euler = rot; group.append(sl)
    group.append(cyl(0.11, Lx + 0.05, (0, 0, eave + rise + 0.3), 'slate4', 12, 0.03, rot=(0, 90, 0)))   # ridge roll
    if crest:
        group.append(box((Lx - 0.8, 0.05, 0.05), (0, 0, eave + rise + 0.46), 'siron', bevel=0.01))
        k = 0; x = -Lx / 2 + 0.4
        while x < Lx / 2 - 0.4:
            group.append(cyl(0.016, 0.34 if k % 2 else 0.22, (x, 0, eave + rise + 0.56 + (0.06 if k % 2 else 0)), 'siron', 6, 0.004))
            if k % 4 == 0: group.append(sphere(0.04, (x, 0, eave + rise + 0.76), 'siron', 8, 6))
            x += 0.3; k += 1
    if barge:
        for e in ends:
            xe = e * (half_len + ov - 0.02)
            for sg in (-1, 1):
                p0 = Vector((xe, 0, eave + rise + 0.05)); p1 = Vector((xe, sg * (half + gov), eave - gov * math.tan(a) + 0.05))
                d = p1 - p0; bo = box((0.06, 0.3, d.length), (p0 + p1) / 2 - Vector((0, 0, 0.12)), 'cream', bevel=0.02)
                bo.rotation_mode = 'QUATERNION'; bo.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized()); group.append(bo)
            group.append(cyl(0.07, 0.75, (xe, 0, eave + rise - 0.1), 'cream', 8, 0.02))                      # king post drop
            group.append(cyl(0.05, spike, (xe, 0, eave + rise + 0.3 + spike / 2), 'siron', 8, 0.01, r2=0.012))  # finial
            group.append(sphere(0.09, (xe, 0, eave + rise + 0.55), 'siron', 10, 8))
    o = join(group, 'roof'); apply_loc(o)
    o.location = V(xc, 0, zc); o.rotation_euler = (0, 0, 0 if along_x else math.pi / 2)
    parts.append(o)

def arch(parts, f, u, y0, w, h, nv=9, pair=False):
    """a round-arched window: warm glass, cream glazing bars, stone jambs, a ring of voussoirs with a keystone, a sill"""
    r = w / 2; ys = y0 + h - r
    parts.append(f.box(u, (y0 + ys) / 2, -0.06, w, ys - y0, 0.08, 'glow', 0.01))
    c = f.p(u, ys, -0.02); o = cyl(r, 0.08, V(*c), 'glow', 20, 0.005)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(V(f.n[0], 0, f.n[1])); parts.append(o)
    parts.append(f.box(u, (y0 + ys) / 2 + 0.05, 0, 0.05, ys - y0 + 0.1, 0.05, 'cream', 0.01))
    for yy in (y0 + (ys - y0) * 0.5, ys): parts.append(f.box(u, yy, 0, w, 0.05, 0.05, 'cream', 0.01))
    if pair: parts.append(f.box(u, (y0 + ys) / 2, 0, 0.16, ys - y0, 0.16, 'sstone', 0.02))
    for e in (-1, 1): parts.append(f.box(u + e * (r + 0.09), (y0 + ys) / 2, 0, 0.18, ys - y0, 0.16, 'sstone2' if e > 0 else 'sstone', 0.02))
    rv = r + 0.12
    for k in range(nv):
        an = math.pi * (k + 0.5) / nv; key = k == nv // 2
        p = f.p(u + math.cos(an) * rv, ys + math.sin(an) * rv, 0.05)
        col = 'sstone' if (key or k % 2 == 0) else 'sbrick2'
        bl = box((0.2 if key else 0.15, 0.12, 0.3 if key else 0.24), V(*p), col, bevel=0.025)
        tang = V(-math.sin(an) * f.t[0], math.cos(an), -math.sin(an) * f.t[1]).normalized(); rad = V(math.cos(an) * f.t[0], math.sin(an), math.cos(an) * f.t[1]).normalized()
        nn = V(f.n[0], 0, f.n[1]).normalized()
        from mathutils import Matrix
        m = Matrix((tang, nn, rad)).transposed(); bl.rotation_mode = 'QUATERNION'; bl.rotation_quaternion = m.to_quaternion(); parts.append(bl)
    parts.append(f.box(u, y0 - 0.07, 0, w + 0.42, 0.14, 0.24, 'sstone', 0.03))

def door(parts, f, u, y0, w, h):
    r = w / 2; ys = y0 + h - r
    parts.append(f.box(u, (y0 + ys) / 2, -0.05, w, ys - y0, 0.1, 'sdoor', 0.02))
    for e in (-1, 1):
        for k in range(2): parts.append(f.box(u + e * w * (0.16 + k * 0.17), (y0 + ys) / 2 - 0.1, 0.03, 0.04, ys - y0 - 0.6, 0.03, 'sbrick2', 0.01))
    c = f.p(u, ys, -0.02); o = cyl(r, 0.08, V(*c), 'glow', 20, 0.005)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(V(f.n[0], 0, f.n[1])); parts.append(o)
    parts.append(f.box(u, ys, 0, w, 0.07, 0.05, 'sstone', 0.01))
    for e in (-1, 1): parts.append(f.box(u + e * (r + 0.1), (y0 + ys) / 2, 0, 0.2, ys - y0, 0.2, 'sstone', 0.02))
    pts = [V(*f.p(u + math.cos(math.pi * k / 10) * (r + 0.13), ys + math.sin(math.pi * k / 10) * (r + 0.13), 0.08)) for k in range(11)]
    parts.append(tube(pts, 0.11, 'sstone', 8, res=1))
    parts.append(sphere(0.05, V(*f.p(u + 0.15, y0 + 1.1, 0.06)), 'brass', 8, 6))

def chimney(parts, x, z, y0, y1, w, d, pots=2):
    parts.append(B(x, (y0 + y1) / 2, z, w, y1 - y0, d, 'sbrick', 0.03))
    parts.append(B(x, y1 - 0.5, z, w + 0.12, 0.12, d + 0.12, 'sstone', 0.03))
    parts.append(B(x, y1 + 0.06, z, w + 0.22, 0.14, d + 0.22, 'sstone', 0.04))
    for k in range(pots):
        px = x + (k - (pots - 1) / 2) * w / pots
        parts.append(rod((px, y1 + 0.12, z), (px, y1 + 0.62, z), 0.12, 'pot', r2=0.1, verts=12))

def lamp(parts, x, y0, z, h=3.2):
    parts.append(rod((x, y0, z), (x, y0 + 0.45, z), 0.15, 'siron', r2=0.11))
    parts.append(rod((x, y0 + 0.45, z), (x, y0 + h, z), 0.06, 'siron', r2=0.045))
    parts.append(B(x, y0 + h - 0.55, z, 0.5, 0.04, 0.04, 'siron', 0.01))
    parts.append(B(x, y0 + h + 0.22, z, 0.28, 0.4, 0.28, 'glow', 0.02))
    for e in (-1, 1):
        for e2 in (-1, 1): parts.append(B(x + e * 0.14, y0 + h + 0.22, z + e2 * 0.14, 0.035, 0.44, 0.035, 'siron', 0.008))
    parts.append(rod((x, y0 + h + 0.42, z), (x, y0 + h + 0.64, z), 0.24, 'siron', r2=0.03, verts=8))

def lantern(parts, x, y, z, ytop):
    parts.append(rod((x, ytop, z), (x, y + 0.3, z), 0.015, 'siron', verts=6))
    parts.append(B(x, y, z, 0.26, 0.36, 0.26, 'glow', 0.02))
    parts.append(rod((x, y + 0.18, z), (x, y + 0.36, z), 0.2, 'siron', r2=0.03, verts=8))
    parts.append(B(x, y - 0.2, z, 0.12, 0.05, 0.12, 'siron', 0.01))

def bench(parts, x, y0, z, ln):
    for dz in (-0.13, 0, 0.13): parts.append(B(x, y0 + 0.45, z + dz, ln, 0.045, 0.11, 'wood', 0.015))
    for dy in (0.66, 0.8): parts.append(B(x, y0 + dy, z + 0.22, ln, 0.09, 0.04, 'wood', 0.015))
    for e in (-1, 1):
        ex = x + e * (ln / 2 - 0.12)
        parts.append(B(ex, y0 + 0.22, z, 0.06, 0.44, 0.42, 'siron', 0.015)); parts.append(B(ex, y0 + 0.6, z + 0.2, 0.06, 0.5, 0.06, 'siron', 0.015))

def planter(parts, rnd, x, y0, z, r=0.32):
    parts.append(rod((x, y0, z), (x, y0 + 0.42, z), r * 0.82, 'timber2', r2=r, verts=14, bevel=0.03))
    for k in range(6):
        a = k * 1.05; rr = r * 0.5 if k else 0
        parts.append(sphere(0.17, V(x + math.cos(a) * rr, y0 + 0.52, z + math.sin(a) * rr), rnd.choice(['leaf', 'leaf2', 'leaf3']), 12, 8, scale=(1, 1, 0.8)))
    for k in range(9):
        a = rnd.random() * 6.28; d = rnd.random() * r * 0.8
        parts.append(sphere(0.06, V(x + math.cos(a) * d, y0 + 0.66, z + math.sin(a) * d), rnd.choice(['flower_r', 'flower_y', 'flower_w', 'flower_p']), 8, 6))

def basket(parts, rnd, x, y, z):
    parts.append(rod((x, y + 0.55, z), (x, y, z), 0.01, 'siron', verts=5))
    parts.append(sphere(0.22, V(x, y - 0.12, z), 'leaf3', 14, 9, scale=(1, 1, 0.75)))
    for k in range(10):
        a = k * 0.63; parts.append(sphere(0.06, V(x + math.cos(a) * 0.19, y - 0.12, z + math.sin(a) * 0.19), rnd.choice(['flower_r', 'flower_p', 'flower_w']), 8, 6))

def board(parts, f, u, y, w, h, rnd):
    """the name board: blue with a gold border and gold letter strokes"""
    parts.append(f.box(u, y, 0.02, w, h, 0.06, 'board', 0.015))
    for e in (-1, 1):
        parts.append(f.box(u, y + e * (h / 2 - 0.03), 0.06, w, 0.05, 0.03, 'gold', 0.008))
        parts.append(f.box(u + e * (w / 2 - 0.03), y, 0.06, 0.05, h, 0.03, 'gold', 0.008))
    x = -w / 2 + 0.25; lh = h * 0.42; k = 0
    while x < w / 2 - 0.3:
        lw = 0.14 if k == 0 else 0.07 + rnd.random() * 0.05
        parts.append(f.box(u + x, y, 0.08, 0.03, lh * (1.15 if k == 0 else 1), 0.01, 'gold', 0.004))
        if rnd.random() < 0.7: parts.append(f.box(u + x + lw / 2, y + (lh / 2 if rnd.random() < 0.5 else -lh / 2 + 0.01), 0.08, lw, 0.03, 0.01, 'gold', 0.004))
        x += lw + 0.11; k += 1

def clock(parts, x, y, z, r):
    """a two-faced clock drum facing along the track"""
    parts.append(rod((x - 0.14, y, z), (x + 0.14, y, z), r + 0.06, 'siron', verts=24, bevel=0.03))
    for s in (-1, 1):
        parts.append(rod((x + s * 0.14, y, z), (x + s * 0.16, y, z), r, 'clockface', verts=24, bevel=0.005))
        for k in range(12):
            an = k / 12 * math.tau
            parts.append(B(x + s * 0.165, y + math.sin(an) * r * 0.82, z + math.cos(an) * r * 0.82, 0.01, 0.05 if k % 3 == 0 else 0.03, 0.02, 'iron', 0.002))
        parts.append(beam((x + s * 0.17, y, z), (x + s * 0.17, y + r * 0.5, z + r * 0.05), 0.035, 0.012, 'iron', 0.003))
        parts.append(beam((x + s * 0.17, y, z), (x + s * 0.17, y - r * 0.2, z + r * 0.62 * s), 0.025, 0.012, 'iron', 0.003))

def canopy(parts, rnd, x0, x1, zf, zb, H):
    """the platform canopy: slate roof, iron columns with capitals and brackets, beams back to the wall, a cream valance"""
    half = (zb - zf) / 2; zc = (zf + zb) / 2
    roof(parts, rnd, (x0 + x1) / 2, zc, True, (x1 - x0) / 2, half, H, 0.9, ov=0.25, gov=0.15, barge=False, crest=False)
    n = max(2, round((x1 - x0) / 4)); cz = zf + 0.35; cols = []
    for k in range(n + 1):
        x = x0 + 0.3 + (x1 - x0 - 0.6) * k / n; cols.append(x)
        parts.append(rod((x, PY, cz), (x, PY + 0.35, cz), 0.14, 'siron', r2=0.11))
        parts.append(rod((x, PY + 0.35, cz), (x, H - 0.25, cz), 0.075, 'siron', r2=0.065))
        parts.append(rod((x, H - 0.4, cz), (x, H - 0.18, cz), 0.08, 'siron', r2=0.16))
        parts.append(beam((x, H - 0.12, cz), (x, H - 0.12, zb + 0.02), 0.12, 0.1, 'siron'))
        for dx, dz in ((1, 0), (-1, 0), (0, 1)):
            R = 0.85; pts = [V(x + dx * (R - R * math.cos(a)), H - 0.15 - R + R * math.sin(a), cz + dz * (R - R * math.cos(a))) for a in [math.pi / 2 * j / 6 for j in range(7)]]
            parts.append(tube(pts, 0.035, 'siron', 6))
    parts.append(beam((x0, H - 0.12, cz), (x1, H - 0.12, cz), 0.16, 0.12, 'siron'))
    eY = H - 0.15 * math.tan(math.atan2(0.9, half)); zE = zf - 0.25
    def valance(a, b):
        """the cream valance: one plate with a pointed (zigzag) lower edge, a beam along its top"""
        ax_, az = a; bx, bz = b; L = math.hypot(bx - ax_, bz - az); d = ((bx - ax_) / L, (bz - az) / L)
        parts.append(beam((ax_, eY - 0.07, az), (bx, eY - 0.07, bz), 0.04, 0.16, 'cream'))
        m = max(1, int(L / 0.26)); yt, yb, yp = eY - 0.12, eY - 0.42, eY - 0.56
        pts = [(0, yt), (L, yt)] + [(L - (k + f) * L / m, yb if f == 0 else yp) for k in range(m) for f in (0, 0.5)] + [(0, yb)]
        bm = bmesh.new(); n = (-d[1], d[0])
        vs = [bm.verts.new(V(ax_ + d[0] * u + n[0] * o, y, az + d[1] * u + n[1] * o)) for o in (-0.015, 0.015) for u, y in pts]
        N = len(pts); bm.faces.new(vs[:N]); bm.faces.new(vs[N:][::-1])
        for i in range(N): j = (i + 1) % N; bm.faces.new((vs[i], vs[j], vs[N + j], vs[N + i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
        parts.append(_obj('valance', bm, 'cream', smooth=False))
    valance((x0 - 0.15, zE), (x1 + 0.15, zE))
    for xe in (x0 - 0.15, x1 + 0.15): valance((xe, zE), (xe, zb))
    return cols, cz

def build(rnd=None, grand=False):
    rnd = rnd or random.Random(11)
    parts = []
    # ground anchor at the origin (keeps the joined object's origin on the track centre at rail-top height)
    parts.append(box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0))
    # ---- the main house x -5.5..5.5, z 6..12.4 with a cross gable over the platform x -2.7..2.7 out to z 5.7
    main = block(parts, rnd, -5.5, 5.5, 6.0, 12.4, -1.0, G2, bands=(G1,))
    roof(parts, rnd, 0, 9.2, True, 5.5, 3.2, G2, 4.6)
    for e in (-1, 1): gable(parts, main['left' if e < 0 else 'right'], 3.2, G2, G2 + 4.6)
    cg = block(parts, rnd, -2.7, 2.7, 5.7, 9.4, -1.0, G2 + 0.4, bands=(G1,), faces=('front', 'left', 'right'))
    roof(parts, rnd, 0, 7.55, False, 1.85, 2.7, G2 + 0.4, 3.9, ends=(-1,), spike=1.6)
    gable(parts, cg['front'], 2.7, G2 + 0.4, G2 + 4.3)
    door(parts, cg['front'], 0, PY, 1.7, 3.0)
    for u in (-1.7, 1.7): arch(parts, cg['front'], u, PY + 0.8, 0.9, 2.3)
    for u in (-0.62, 0.62): arch(parts, cg['front'], u, G1 + 0.5, 1.0, 2.6)
    parts.append(cg['front'].box(0, G1 + 0.4, 0, 2.8, 0.16, 0.22, 'sstone'))
    arch(parts, cg['front'], 0, G2 + 1.0, 0.7, 1.3, nv=7)
    for u in (-4.3, 4.3): arch(parts, main['front'], u, PY + 0.8, 1.0, 2.3); arch(parts, main['front'], u, G1 + 0.6, 0.9, 2.1)
    for u in (-3.5, 3.5): arch(parts, main['back'], u, PY + 0.8, 1.0, 2.3)
    for u in (-3.5, 0, 3.5): arch(parts, main['back'], u, G1 + 0.6, 0.9, 2.1)
    door(parts, main['back'], 0, PY, 1.6, 2.9)
    for k in range(4):   # steps down from the back door to the ground
        hh = (PY + 0.2) / 4; d = (4 - k) * 0.32
        parts.append(B(0, -0.2 + hh * (k + 0.5), 12.4 + d / 2, 2.2 - k * 0.1, hh, d, rnd.choice(['sstone', 'sstone2']), 0.03))
    for u in (-1.6, 1.6): arch(parts, main['right'], u, PY + 0.8, 1.0, 2.3); arch(parts, main['right'], u, G1 + 0.6, 0.9, 2.1)
    arch(parts, main['right'], 0, G2 + 0.6, 0.8, 1.6, nv=7); arch(parts, main['left'], 0, G2 + 0.6, 0.8, 1.6, nv=7)
    chimney(parts, -3.6, 10.6, G2, G2 + 6.4, 0.9, 0.7, 3); chimney(parts, 3.8, 7.6, G2, G2 + 6.0, 0.9, 0.7, 2)
    # ---- the wing x -14..-5.5 (one storey) with its own small cross gable
    EW = PY + 4.4
    wing = block(parts, rnd, -14.0, -5.5, 6.4, 11.8, -1.0, EW, faces=('front', 'back', 'left'))
    roof(parts, rnd, -9.75, 9.1, True, 4.25, 2.7, EW, 3.2, ends=(-1,))
    gable(parts, wing['left'], 2.7, EW, EW + 3.2)
    wg = block(parts, rnd, -11.5, -8.5, 6.1, 8.8, -1.0, EW + 0.3, faces=('front', 'left', 'right'))
    roof(parts, rnd, -10.0, 7.45, False, 1.35, 1.5, EW + 0.3, 2.6, ends=(-1,), crest=False)
    gable(parts, wg['front'], 1.5, EW + 0.3, EW + 2.9)
    arch(parts, wg['front'], 0, EW + 0.45, 0.6, 1.15, nv=7); arch(parts, wg['front'], 0, PY + 0.8, 1.2, 2.4)
    for x in (-13.0, -7.0): arch(parts, wing['front'], x - (-9.75), PY + 0.8, 1.0, 2.3)
    arch(parts, wing['left'], 0.0, PY + 0.8, 1.0, 2.3)
    for u in (-2.5, 0.8, 3.2): arch(parts, wing['back'], u, PY + 0.8, 1.0, 2.3)
    chimney(parts, -12.6, 9.0, EW, EW + 4.2, 0.8, 0.6, 2)
    # ---- the canopy over the platform, its clock, baskets, lanterns
    cols, cz = canopy(parts, rnd, -14.6, 15.4 if grand else 11.5, 1.9, 6.0, PY + 3.75)
    for k in (1, 3, 5):
        if k < len(cols): basket(parts, rnd, cols[k], PY + 3.0, cz)
    clock(parts, 2.6, PY + 3.0, cz + 0.1, 0.42)
    parts.append(beam((2.6, PY + 3.5, cz + 0.1), (2.6, PY + 3.62, cz + 0.1), 0.06, 0.06, 'siron'))
    for x in (-9.0, 0.0, 6.0): lantern(parts, x, PY + 2.7, 3.9, PY + 3.6)
    # ---- platform furniture
    for x in (-7.6, 7.6, 9.0): bench(parts, x, PY, 5.2, 1.8)
    for x in (-4.5, 4.0, -12.6): planter(parts, rnd, x, PY, 5.25)
    lamp(parts, -18.2, PY, 4.6)
    if not grand: lamp(parts, 13.0, PY, 2.75)
    # the luggage cart with trunks
    parts.append(B(-1.0, PY + 0.55, 3.6, 1.9, 0.08, 0.9, 'wood', 0.02))
    for a, b in ((-0.7, -0.48), (0.7, -0.48), (-0.7, 0.48), (0.7, 0.48)):
        parts.append(rod((-1.0 + a, PY + 0.28, 3.6 + b - 0.03), (-1.0 + a, PY + 0.28, 3.6 + b + 0.03), 0.28, 'siron', verts=14, bevel=0.01))
    for (a, b, l, hh, w, col) in ((-0.45, -0.18, 0.8, 0.42, 0.5, 'timber2'), (0.42, -0.15, 0.7, 0.36, 0.48, 'timber'), (-0.1, 0.2, 0.9, 0.36, 0.4, 'shingle2')):
        parts.append(B(-1.0 + a, PY + 0.59 + hh / 2, 3.6 + b, l, hh, w, col, 0.04))
    # notice board, low wall with railings, name boards
    for e in (-0.55, 0.55): parts.append(B(-16.6 + e, PY + 0.9, 5.3, 0.08, 1.8, 0.08, 'wood', 0.015))
    parts.append(B(-16.6, PY + 1.25, 5.3, 1.2, 0.9, 0.08, 'timber', 0.02)); parts.append(B(-16.6, PY + 1.25, 5.25, 1.05, 0.75, 0.02, 'edge', 0.005))
    parts.append(B(-18.35, PY + 0.3, 5.55, 6.3, 0.6, 0.32, 'sbrick', 0.03)); parts.append(B(-18.35, PY + 0.64, 5.55, 6.34, 0.08, 0.4, 'sstone', 0.02))
    for x in [-21.4 + 0.3 * k for k in range(21)]: parts.append(rod((x, PY + 0.68, 5.55), (x, PY + 1.25, 5.55), 0.015, 'siron', verts=5))
    parts.append(B(-18.35, PY + 1.22, 5.55, 6.3, 0.04, 0.04, 'siron', 0.01))
    fb = Face(-12.4, 1.62, (0, -1), (1, 0), 1.3); board(parts, fb, 0, PY + 4.05, 2.6, 0.48, rnd)
    for e in (-1.2, 1.2): parts.append(B(-19.2 + e, PY + 1.1, 4.45, 0.09, 2.2, 0.09, 'siron', 0.01))
    fb2 = Face(-19.2, 4.4, (0, -1), (1, 0), 1.35); board(parts, fb2, 0, PY + 2.0, 2.7, 0.55, rnd)
    # shrubs behind the building
    for k in range(6):
        x = -12 + rnd.random() * 20; z = 12.4 + 0.6 + rnd.random()
        parts.append(sphere(0.4 + rnd.random() * 0.25, V(x, 0.1, z), rnd.choice(['leaf3', 'leaf4', 'leaf']), 14, 9, scale=(1, 1, 0.8), noise=0.08, seed=k))
    if grand: grand_parts(parts, rnd)
    return apply_loc(join(parts, 'stationT' if grand else 'station'))

def face_clock(parts, f, u, y, r):
    """a clock dial set in a wall face (the tower's)"""
    parts.append(f.box(u, y, 0.04, 2 * r + 0.3, 2 * r + 0.3, 0.12, 'sstone'))
    p = lambda du, dy, o: f.p(u + du, y + dy, o)
    parts.append(rod(p(0, 0, 0.08), p(0, 0, 0.16), r, 'clockface', verts=24, bevel=0.01))
    for k in range(12):
        an = k / 12 * math.tau; c = p(math.sin(an) * r * 0.8, math.cos(an) * r * 0.8, 0.17)
        parts.append(rod(c, p(math.sin(an) * r * 0.8, math.cos(an) * r * 0.8, 0.19), 0.05 if k % 3 == 0 else 0.03, 'iron', verts=6))
    parts.append(beam(p(0, 0, 0.2), p(0, r * 0.5, 0.2), 0.05, 0.02, 'iron', 0.004))
    parts.append(beam(p(0, 0, 0.21), p(r * 0.62, -r * 0.2, 0.21), 0.04, 0.02, 'iron', 0.004))

def grand_parts(parts, rnd):
    """the grand station's additions: a clock tower beside the main house and a hall beyond it (the canopy runs on over it)"""
    EH = PY + 5.2
    hall = block(parts, rnd, 9.3, 15.0, 6.4, 11.8, -1.0, EH, faces=('front', 'back', 'right'))
    roof(parts, rnd, 12.15, 9.1, True, 2.85, 2.7, EH, 3.2, ends=(1,))
    gable(parts, hall['right'], 2.7, EH, EH + 3.2)
    for u in (-1.4, 1.4): arch(parts, hall['front'], u, PY + 0.8, 1.1, 2.8); arch(parts, hall['back'], u, PY + 0.8, 1.1, 2.8)
    arch(parts, hall['right'], 0, PY + 0.8, 1.2, 2.8); arch(parts, hall['right'], 0, EH + 0.5, 0.7, 1.3, nv=7)
    chimney(parts, 13.6, 10.4, EH, EH + 4.0, 0.8, 0.6, 2)
    TY = G2 + 6.2
    tw = block(parts, rnd, 5.5, 9.3, 5.8, 9.6, -1.0, TY, bands=(G1, G2, G2 + 3.2))
    for fn in ('front', 'right', 'back'):
        arch(parts, tw[fn], 0, G1 + 0.6, 0.9, 2.2); face_clock(parts, tw[fn], 0, G2 + 1.6, 0.85)
        for u in (-0.7, 0.7): arch(parts, tw[fn], u, G2 + 3.6, 0.5, 1.7, nv=7)
    door(parts, tw['front'], 0, PY, 1.4, 2.8)
    parts.append(B(7.4, TY + 0.12, 7.7, 4.3, 0.24, 4.3, 'sstone', 0.04))
    o = rod((7.4, TY + 0.24, 7.7), (7.4, TY + 5.0, 7.7), 3.0, 'slate', r2=0.08, verts=4, bevel=0.02); o.rotation_mode = 'XYZ'; o.rotation_euler = (0, 0, math.pi / 4); parts.append(o)
    parts.append(rod((7.4, TY + 4.8, 7.7), (7.4, TY + 6.3, 7.7), 0.05, 'siron'))
    parts.append(rod((7.4, TY + 5.3, 7.7), (7.4, TY + 5.6, 7.7), 0.16, 'gold', verts=12))
