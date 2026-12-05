"""The cozy cottage (the web game's approved design, Nov 2026) in the new soft style: fieldstone base with quoins, half-timbered plaster
walls, curved wood-shingle roof in overlapping courses, leaning stone chimney, porch with a little roof, windows with flower boxes."""
BAKE_EDGE = 1.5   # the game shader draws the surfaces
import math, random
from mathutils import Vector
import bmesh
from lib.kit import box, cyl, sphere, sheet, tube, join, tile_row, PAL, _obj, _bevel, place

W, D, H, SB, RISE, OV, GOV = 7.0, 5.6, 3.7, 1.0, 3.1, 0.5, 0.5

def gable(x, color):
    """the triangular gable wall at x (plaster), slightly inset"""
    bm = bmesh.new()
    pts = [(-D / 2, H), (D / 2, H), (0, H + RISE - 0.05)]
    vs = [bm.verts.new((x - 0.1, y, z)) for y, z in pts] + [bm.verts.new((x + 0.1, y, z)) for y, z in pts]
    bm.faces.new(vs[0:3][::-1]); bm.faces.new(vs[3:6])
    for i in range(3):
        j = (i + 1) % 3; bm.faces.new((vs[i], vs[j], vs[3 + j], vs[3 + i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = _obj('gable', bm, color); _bevel(o, 0.03, 2)
    return o

def beam(a, b, w, t, color='timber', name='beam'):
    """a rounded timber beam from point a to b (w wide, t deep), laid on a wall"""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    o = box((w, t, L), ((a + b) / 2), color, bevel=min(0.025, w * 0.3), segs=2, name=name)
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return o

def window(cx, cz, w, h, face, rnd, flowers=True):
    """a window on a wall face: face = (axis, sign, wall coordinate), cx along the wall, cz height of its centre"""
    ax, sg, wc = face
    parts = []
    def P(u, z, n=0.0):  # wall point: u along the wall, z height, n outwards
        return (u, sg * (wc + n), z) if ax == 'y' else (sg * (wc + n), u, z)
    def B(sz, u, z, n, color, bevel=0.02):
        s = (sz[0], sz[1], sz[2]) if ax == 'y' else (sz[1], sz[0], sz[2])
        return box(s, P(u, z, n), color, bevel=bevel)
    parts.append(B((w + 0.08, 0.06, h + 0.08), cx, cz, -0.01, 'glass', 0.02))               # glass
    parts.append(B((w - 0.1, 0.03, h - 0.1), cx, cz, 0.0, 'curtain', 0.01))                  # warm curtain glow behind
    for e in (-1, 1):
        parts.append(B((0.1, 0.12, h + 0.2), cx + e * (w / 2 + 0.03), cz, 0.03, 'frame', 0.03))
        parts.append(B((w + 0.26, 0.12, 0.1), cx, cz + e * (h / 2 + 0.03), 0.03, 'frame', 0.03))
    parts.append(B((0.06, 0.08, h), cx, cz, 0.02, 'frame', 0.02))                            # mullion and transom
    parts.append(B((w, 0.08, 0.06), cx, cz + h * 0.12, 0.02, 'frame', 0.02))
    parts.append(B((w + 0.4, 0.2, 0.08), cx, cz - h / 2 - 0.1, 0.08, 'stone3', 0.03))        # sill
    if flowers:
        parts.append(B((w + 0.2, 0.26, 0.22), cx, cz - h / 2 - 0.27, 0.16, 'timber2', 0.04))
        for k in range(9):
            u = cx + (k / 8 - 0.5) * (w + 0.05)
            col = rnd.choice(['flower_r', 'flower_y', 'flower_w', 'flower_p', 'flower_r'])
            parts.append(sphere(0.085 + rnd.random() * 0.04, P(u, cz - h / 2 - 0.12 + rnd.random() * 0.05, 0.2 + rnd.random() * 0.06), col, 10, 7))
            parts.append(sphere(0.1, P(u + 0.05, cz - h / 2 - 0.15, 0.13), rnd.choice(['leaf', 'leaf2']), 10, 7, scale=(1, 1, 0.8)))
    return parts

def build(rnd=None):
    rnd = rnd or random.Random(7)
    parts = []
    # ---- walls: plaster core, stone plinth of chunky rounded stones, mortar behind them
    parts.append(box((W, D, H - 0.05), (0, 0, H / 2), 'plaster', bevel=0.06))
    parts.append(box((W + 0.04, D + 0.04, SB), (0, 0, SB / 2), 'mortar', bevel=0.04))
    stones = ['stone', 'stone2', 'stone3', 'stone4']
    for ax, half_len, wc in (('y', W / 2, D / 2), ('x', D / 2, W / 2)):
        for sg in (-1, 1):
            z = 0.0; row = 0
            while z < SB - 0.1:
                hgt = 0.26 + rnd.random() * 0.1; u = -half_len + (0.2 if row % 2 else 0.0)
                while u < half_len - 0.1:
                    l = min(0.42 + rnd.random() * 0.4, half_len - u)
                    if not (ax == 'y' and sg < 0 and abs(u + l / 2) < 0.7 and z > 0.15):   # leave the door free
                        sz = (l - 0.04, 0.16, hgt - 0.035)
                        c = (u + l / 2, sg * (wc + 0.04), z + hgt / 2) if ax == 'y' else (sg * (wc + 0.04), u + l / 2, z + hgt / 2)
                        s = sz if ax == 'y' else (sz[1], sz[0], sz[2])
                        parts.append(box(s, c, rnd.choice(stones), bevel=0.06, segs=3))
                    u += l
                z += hgt; row += 1
    # quoins up the corners
    for sx in (-1, 1):
        for sy in (-1, 1):
            for k, z in enumerate([SB + 0.17 + i * 0.36 for i in range(5)]):
                l1, l2 = (0.55, 0.32) if k % 2 else (0.32, 0.55)
                parts.append(box((l1, 0.14, 0.3), (sx * (W / 2 - l1 / 2 + 0.06), sy * (D / 2 + 0.05), z), 'stone3', bevel=0.05))
                parts.append(box((0.14, l2, 0.3), (sx * (W / 2 + 0.05), sy * (D / 2 - l2 / 2 + 0.06), z), 'stone3', bevel=0.05))
    # ---- timber frame on the long walls: sill, top plate, posts, braces
    for sg in (-1, 1):
        y = sg * (D / 2 + 0.04)
        parts.append(box((W - 0.5, 0.12, 0.16), (0, y, SB + 0.08), 'timber', bevel=0.04))
        parts.append(box((W - 0.5, 0.12, 0.18), (0, y, H - 0.1), 'timber', bevel=0.04))
        for u in (-2.7, -1.5, -0.62, 0.62, 1.5, 2.7):
            parts.append(box((0.15, 0.1, H - SB - 0.2), (u, y, (SB + H) / 2), 'timber', bevel=0.035))
        for u0, u1 in ((-0.62, -1.5), (0.62, 1.5)):
            parts.append(beam((u0, y, SB + 0.2), (u1, y, H - 0.25), 0.13, 0.09))
    for sg in (-1, 1):
        x = sg * (W / 2 + 0.04)
        parts.append(box((0.12, D - 0.4, 0.18), (x, 0, H - 0.1), 'timber', bevel=0.04))
        for u in (-1.6, 1.6):
            parts.append(box((0.1, 0.15, H - SB - 0.2), (x, u, (SB + H) / 2), 'timber', bevel=0.035))
    # ---- windows (front, sides, back) and the door with its porch
    for u in (-2.1, 2.1):
        parts += window(u, 2.3, 1.0, 1.05, ('y', -1, D / 2 + 0.04), rnd)
    parts += window(0, 2.3, 0.95, 1.0, ('x', 1, W / 2 + 0.04), rnd)
    parts += window(-0.6, 2.3, 0.95, 1.0, ('x', -1, W / 2 + 0.04), rnd)
    for u in (-1.5, 1.5):
        parts += window(u, 2.3, 0.9, 1.0, ('y', 1, D / 2 + 0.04), rnd, flowers=False)
    yd = -(D / 2 + 0.05)
    parts.append(box((1.0, 0.1, 2.0), (0, yd - 0.02, 1.1), 'door', bevel=0.05))
    for k in range(4):
        parts.append(box((0.03, 0.04, 1.9), (-0.375 + k * 0.25, yd - 0.08, 1.1), 'timber', bevel=0.012))
    parts.append(sphere(0.05, (0.33, yd - 0.12, 1.05), 'brass', 10, 8))
    parts.append(box((1.3, 0.12, 0.14), (0, yd - 0.03, 2.16), 'timber', bevel=0.04))
    for i, (w, d) in enumerate(((1.6, 0.7), (1.3, 0.45))):
        parts.append(box((w, d, 0.16), (0, yd - d / 2 - 0.02, 0.08 + i * 0.16), 'stone3' if i else 'stone', bevel=0.05))
    # porch roof on two posts
    for e in (-1, 1):
        parts.append(cyl(0.08, 2.5, (e * 0.85, yd - 1.0, 1.25), 'timber2', 12, 0.03))
    parts.append(sheet(2.1, 1.3, 0.12, (0, yd - 0.6, 2.68), 'timber2', 6, 4, rot=(24, 0, 0)))
    for i in range(4):
        r = tile_row(2.2, 0.5, 0.05, 0.34, ['tile', 'tile2', 'tile3'], rnd)
        r.location = (0, yd - 0.12 - i * 0.3 * math.cos(math.radians(24)), 2.98 - i * 0.3 * math.sin(math.radians(24)) + 0.02 * (3 - i)); r.rotation_euler = (math.radians(24), 0, 0)
        parts.append(r)
    parts.append(sphere(0.09, (0.7, yd - 0.12, 2.0), 'glow', 12, 8))                           # lantern
    parts.append(box((0.16, 0.16, 0.06), (0.7, yd - 0.12, 2.12), 'iron', bevel=0.02))
    # ---- gables (plaster, timber king post and braces)
    for sg in (-1, 1):
        parts.append(gable(sg * (W / 2 - 0.08), 'plaster2'))
        x = sg * (W / 2 + 0.05)
        parts.append(box((0.1, 0.15, RISE - 0.5), (x, 0, H + (RISE - 0.5) / 2), 'timber', bevel=0.035))
        for e in (-1, 1):
            parts.append(beam((x, e * 0.1, H + 0.1), (x, e * (D / 2 - 0.4), H + 0.1), 0.15, 0.1))
            parts.append(beam((x, e * 0.15, H + RISE * 0.6), (x, e * (D / 2 - 0.6), H + 0.2), 0.12, 0.1))
    parts += window(0, H + 1.05, 0.6, 0.6, ('x', 1, W / 2 + 0.06), rnd, flowers=False)
    # ---- roof: a thick timber deck with rows of rounded clay tiles, softly sagging along the ridge with turned-up ends
    a = math.atan2(RISE, D / 2); L = (D / 2 + GOV) / math.cos(a); n = 13; step = L / n; Lx = W + 2 * OV
    ridge = Vector((0, 0, H + RISE + 0.3))
    bend = lambda x, y: -0.08 * (1 - (2 * x / Lx) ** 2) + 0.14 * (2 * x / Lx) ** 6
    u = Vector((0, -math.cos(a), -math.sin(a))); nrm = Vector((0, -math.sin(a), math.cos(a)))
    for side in (0, 1):
        sy = -1 if side else 1
        deck = sheet(Lx - 0.1, L + 0.05, 0.2, (0, 0, 0), 'timber2', 10, 4, bend=bend, bevel=0.06)
        p = ridge + u * (L / 2) - nrm * 0.24
        deck.location = (0, p.y * sy, p.z); deck.rotation_euler = (a, 0, math.pi if side else 0); parts.append(deck)
        for i in range(n):
            r = tile_row(Lx + 0.1, step * 1.55, 0.055, 0.36, ['tile', 'tile2', 'tile3', 'tile', 'tile4'], rnd, bend=bend)
            p = ridge + u * ((i + 0.6) * step) + nrm * (0.025 * (n - 1 - i) + 0.03)
            r.location = (0.09 * ((i % 2) - 0.5), p.y * sy, p.z); r.rotation_euler = (a, 0, math.pi if side else 0)
            parts.append(r)
    parts.append(cyl(0.2, Lx + 0.15, (0, 0, H + RISE + 0.64), 'tile4', 18, 0.06, rot=(0, 90, 0)))   # ridge tiles
    for k in range(12):
        parts.append(cyl(0.22, 0.08, ((k / 11 - 0.5) * (Lx - 0.2), 0, H + RISE + 0.64), 'tile2', 18, 0.03, rot=(0, 90, 0)))
    # ---- chimney: stacked rounded stones, leaning a little, with a cap and a pot
    cx0, cy0 = W / 2 - 1.3, 0.9
    for k in range(9):
        z = H + RISE * 0.45 + k * 0.32; lean = 0.006 * k * k
        parts.append(box((0.78 - 0.04 * (k % 2), 0.72, 0.3), (cx0 + lean, cy0, z), stones[k % 4], bevel=0.07))
    top = H + RISE * 0.45 + 9 * 0.32 - 0.12; lean = 0.006 * 64
    parts.append(box((0.98, 0.92, 0.14), (cx0 + lean, cy0, top), 'stone3', bevel=0.05))
    for e in (-0.16, 0.16):
        parts.append(cyl(0.12, 0.42, (cx0 + lean + e, cy0, top + 0.26), 'brick', 14, 0.03))
    return join(parts, 'cottage')
