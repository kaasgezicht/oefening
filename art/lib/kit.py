"""art/lib/kit.py — helpers for Trein's Blender model scripts (Blender 5.2 as a Python module).

Style: cute and soft, never low poly — every part gets rounded bevels and smooth shading; colours come from a shared palette;
ambient occlusion is baked into the vertex colours (colour × AO), so a model is one mesh with one material in the game.
1 unit = 1 m, +Z up in Blender (the glTF exporter turns it into Godot's +Y up), the model's front faces -Y (Godot: +Z).
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

PAL = {
    'plaster': (0.97, 0.88, 0.70), 'plaster2': (0.99, 0.91, 0.74), 'timber': (0.40, 0.22, 0.12), 'timber2': (0.52, 0.30, 0.16),
    'stone': (0.70, 0.64, 0.56), 'stone2': (0.60, 0.56, 0.52), 'stone3': (0.80, 0.72, 0.60), 'stone4': (0.55, 0.50, 0.47),
    'mortar': (0.50, 0.47, 0.43), 'roof': (0.86, 0.36, 0.20), 'roof2': (0.76, 0.28, 0.17), 'roof3': (0.92, 0.46, 0.24),
    'tile': (0.88, 0.40, 0.22), 'tile2': (0.80, 0.33, 0.19), 'tile3': (0.93, 0.48, 0.26), 'tile4': (0.72, 0.30, 0.20),
    'shingle': (0.50, 0.33, 0.22), 'shingle2': (0.58, 0.38, 0.25), 'door': (0.22, 0.52, 0.46), 'frame': (0.96, 0.95, 0.90),
    'glass': (0.30, 0.42, 0.52), 'glow': (1.0, 0.82, 0.50), 'iron': (0.16, 0.16, 0.17), 'brick': (0.70, 0.32, 0.24),
    'leaf': (0.34, 0.66, 0.22), 'leaf2': (0.46, 0.76, 0.26), 'leaf3': (0.24, 0.52, 0.18), 'leaf4': (0.16, 0.40, 0.16), 'birch': (0.93, 0.91, 0.86), 'birchmark': (0.22, 0.20, 0.18), 'pinebark': (0.52, 0.36, 0.26),
    'rock': (0.62, 0.60, 0.57), 'rock2': (0.74, 0.71, 0.66), 'bark': (0.42, 0.29, 0.20),
    'flower_r': (0.92, 0.30, 0.34), 'flower_y': (0.98, 0.84, 0.30), 'flower_w': (0.98, 0.97, 0.94), 'flower_p': (0.78, 0.48, 0.86),
    'grass': (0.45, 0.68, 0.30), 'soil': (0.42, 0.31, 0.22), 'gravel': (0.70, 0.66, 0.58), 'white': (0.97, 0.97, 0.95),
    'curtain': (0.92, 0.78, 0.62), 'brass': (0.85, 0.66, 0.30), 'red': (0.80, 0.22, 0.20), 'blue': (0.25, 0.42, 0.72),
    'subyellow': (0.98, 0.76, 0.20), 'subcream': (0.96, 0.93, 0.82), 'subred': (0.84, 0.28, 0.20), 'glasspale': (0.50, 0.76, 0.82),
    'hullgrey': (0.27, 0.36, 0.41), 'hullred': (0.66, 0.31, 0.22), 'hullrust': (0.52, 0.29, 0.19),
}

def srgb(x):
    return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4

_mats = {}
def mat(name):
    """a material per palette colour (only used to carry the colour into the vertex colours)"""
    if name in _mats: return _mats[name]
    c = PAL[name] if isinstance(name, str) else name
    c = tuple(srgb(x) for x in c)   # the palette is written as on screen (sRGB); Blender, glTF and Godot work in linear colour
    m = bpy.data.materials.new(str(name)); m.diffuse_color = (*c, 1)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    if bsdf: bsdf.inputs['Base Color'].default_value = (*c, 1)
    _mats[name] = m
    return m

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()

def _obj(name, bm, color, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(mat(color))
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
    return o

def _bevel(o, width, segs=3, angle=40):
    if width <= 0: return o
    m = o.modifiers.new('bevel', 'BEVEL'); m.width = width; m.segments = segs; m.limit_method = 'ANGLE'
    m.angle_limit = math.radians(angle); m.harden_normals = False; m.profile = 0.5
    return o

def apply_mods(o):
    bpy.context.view_layer.objects.active = o
    for m in list(o.modifiers):
        with bpy.context.temp_override(object=o, active_object=o):
            bpy.ops.object.modifier_apply(modifier=m.name)
    return o

def place(o, loc=(0, 0, 0), rot=(0, 0, 0), scale=None):
    o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]
    if scale: o.scale = scale
    return o

def box(size, loc=(0, 0, 0), color='white', bevel=0.04, segs=None, rot=(0, 0, 0), name='box'):
    """a rounded box: size (x, y, z), centred at loc. segs (bevel steps) by size unless given: 1 below 1 m, 2 above; the game
    shader adds the surface detail, so more steps only cost triangles"""
    if segs is None: segs = 1 if max(size) < 1.0 else 2
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    o = _obj(name, bm, color); _bevel(o, min(bevel, min(size) * 0.45), segs)
    return place(o, loc, rot)

def cyl(r, h, loc=(0, 0, 0), color='white', verts=20, bevel=0.03, r2=None, rot=(0, 0, 0), name='cyl', segs=None):
    """a rounded cylinder along Z (r2: top radius, for cones), centred at loc. Thin ones (r < 0.08) get no rounded ends: at that
    size the rounding is below a pixel and only costs triangles."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
    o = _obj(name, bm, color)
    if bevel > 0 and r >= 0.08: _bevel(o, min(bevel, r * 0.4, h * 0.4), segs or (2 if r > 0.3 else 1), 50)
    return place(o, loc, rot)

def sphere(r, loc=(0, 0, 0), color='white', seg=24, ring=14, scale=(1, 1, 1), name='sphere', noise=0.0, seed=0):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=ring, radius=r)
    if noise:
        rnd = random.Random(seed)
        ph = [rnd.uniform(0, 6.28) for _ in range(6)]
        for v in bm.verts:
            d = v.co.normalized()
            n = 0.5 * math.sin(d.x * 3.1 + ph[0]) * math.sin(d.y * 2.7 + ph[1]) + 0.35 * math.sin(d.z * 4.3 + ph[2] + d.x * 2) + 0.25 * math.sin(d.y * 5.9 + ph[3])
            v.co = v.co * (1 + noise * n)
    o = _obj(name, bm, color)
    return place(o, loc, scale=scale)

def tube(points, r, color='white', verts=10, name='tube', radii=None, res=3):
    """a smooth tube through points (a curve with a round bevel, turned into a mesh); radii: a scale per point (tapering).
    verts: sides round the tube (4, 8, 12, 16); res: rings between two points"""
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = r; cu.bevel_resolution = max(0, verts // 4 - 1); cu.use_fill_caps = True
    cu.resolution_u = res
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(points) - 1)
    for i, (p, q) in enumerate(zip(sp.bezier_points, points)):
        p.co = q; p.handle_left_type = p.handle_right_type = 'AUTO'
        if radii: p.radius = radii[i]
    o = bpy.data.objects.new(name, cu); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(mat(color))
    bpy.context.view_layer.objects.active = o
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
        bpy.ops.object.convert(target='MESH')
    o = bpy.context.view_layer.objects.active
    for p in o.data.polygons: p.use_smooth = True
    return o

def sheet(w, d, t, loc=(0, 0, 0), color='white', nx=8, ny=8, bend=None, bevel=0.03, rot=(0, 0, 0), name='sheet'):
    """a thick sheet w × d, thickness t, subdivided so it can be bent: bend(x, y) -> z offset (x, y in metres from the centre)"""
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=nx, y_segments=ny, size=0.5)
    for v in bm.verts:
        x, y = v.co.x * w, v.co.y * d
        v.co = Vector((x, y, bend(x, y) if bend else 0))
    o = _obj(name, bm, color)
    s = o.modifiers.new('solid', 'SOLIDIFY'); s.thickness = t; s.offset = -1
    _bevel(o, min(bevel, t * 0.45), 2, 30)
    return place(o, loc, rot)

def join(objs, name):
    objs = [o for o in objs if o is not None]
    for o in objs: apply_mods(o)
    with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
        bpy.ops.object.join()
    o = objs[0]; o.name = name
    with bpy.context.temp_override(object=o, active_object=o, selected_editable_objects=[o]):
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return o

def all_mesh_objects():
    return [o for o in bpy.context.scene.objects if o.type in ('MESH', 'CURVE')]

MATS = [('sbrick', 1), ('brick', 1), ('slate', 2), ('sstone', 3), ('stone', 3), ('wood', 4), ('timber', 4), ('sdoor', 4), ('frame', 4),
        ('door', 4), ('shingle', 4), ('tile', 5), ('pave', 6), ('siron', 7), ('iron', 7), ('glow', 8), ('glass', 8), ('plaster', 9), ('mortar', 9)]
def mat_id(name):
    """the game shader's material number for a palette colour name (0: plain colour)"""
    n = name.split('.')[0]
    for pre, k in MATS:
        if n.startswith(pre): return k
    return 0

def bake_colours(o, samples=48, ao_dist=1.2, ao_strength=0.85, max_edge=0.4):
    """vertex colours = material colour × baked ambient occlusion (Cycles, CPU)"""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = samples
    sc.world = sc.world or bpy.data.worlds.new('w'); sc.world.light_settings.distance = ao_dist
    me = o.data
    # big flat faces get extra vertices first, so the baked shading has somewhere to live (vertex AO on a 7 m wall with 4 corners smears grey)
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me)
    for _ in range(6):
        long = [e for e in bm.edges if e.calc_length() > max_edge]
        if not long: break
        bmesh.ops.subdivide_edges(bm, edges=long, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(me); bm.free()
    ao = me.color_attributes.new('AO', 'BYTE_COLOR', 'CORNER')
    me.color_attributes.active_color = ao
    for so in sc.objects: so.select_set(so == o)
    bpy.context.view_layer.objects.active = o
    sc.render.bake.target = 'VERTEX_COLORS'; sc.render.bake.use_selected_to_active = False
    bpy.ops.object.bake(type='AO')
    col = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    mats = [m.diffuse_color for m in me.materials]
    mids = [mat_id(m.name) for m in me.materials]
    base = me.attributes.get('base')   # a smooth colour per vertex (paint_smooth), used where its alpha is set
    for p in me.polygons:
        c = mats[p.material_index] if mats else (1, 1, 1, 1)
        for li in p.loop_indices:
            if base is not None:
                b = base.data[me.loops[li].vertex_index].color
                if b[3] > 0.5: c = b
            a = ao.data[li].color[0]
            a = 1 - ao_strength * (1 - a)
            k = mids[p.material_index] if mids else 0
            col.data[li].color = (c[0] * a, c[1] * a, c[2] * a, 1 if k == 0 else (k + 0.5) / 16)
            if base is not None: c = mats[p.material_index] if mats else (1, 1, 1, 1)
    me.color_attributes.remove(ao)
    if base is not None: me.attributes.remove(base)
    me.color_attributes.active_color = me.color_attributes['Col']
    me.color_attributes.render_color_index = me.color_attributes.active_color_index
    # one material that shows the vertex colours (the game replaces it with its own shader)
    vm = bpy.data.materials.new('vcol'); vm.use_nodes = True
    nt = vm.node_tree; bsdf = nt.nodes['Principled BSDF']; vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'
    nt.links.new(vc.outputs['Color'], bsdf.inputs['Base Color']); bsdf.inputs['Roughness'].default_value = 0.8
    me.materials.clear(); me.materials.append(vm)
    return o

def lod(o, ratio, name):
    """a lower detail copy (collapse decimation keeps the shape; colours follow)"""
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.scene.collection.objects.link(c)
    m = c.modifiers.new('dec', 'DECIMATE'); m.ratio = ratio; apply_mods(c)
    return c

def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)

def export(objs, path):
    for so in bpy.context.scene.objects: so.select_set(so in objs)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_apply=True, export_vertex_color='ACTIVE',
                              export_all_vertex_colors=False, export_materials='EXPORT', export_yup=True, export_texcoords=False)

def tile_row(length, depth, t, tile_w, colors, rnd, bend=None, scallop=0.14, name='tiles'):
    """one course of roof tiles with rounded (scalloped) lower ends: a strip `length` long (x), `depth` deep (y, the lower edge at
    y = -depth/2), t thick; each tile gets a shade from `colors`. bend(x, y) -> z lifts/sags the course."""
    n = max(1, round(length / tile_w)); tw = length / n; sub = 3   # 3 strips per tile keep the round end; the shader does the clay
    bm = bmesh.new(); top, bot = [], []
    for i in range(n * sub + 1):
        x = -length / 2 + i * tw / sub; f = (i % sub) / sub
        prof = math.sqrt(max(0.0, 1 - (2 * f - 1) ** 2)) if 0 < f < 1 else 0.0
        yb = -depth / 2 - scallop * (prof - 1)            # the round end hangs lowest in the middle of a tile
        top.append(bm.verts.new((x, depth / 2, 0))); bot.append(bm.verts.new((x, yb, 0)))
    for i in range(n * sub):
        f = bm.faces.new((bot[i], bot[i + 1], top[i + 1], top[i])); f.material_index = (i // sub) % 997
    if bend:
        for v in bm.verts: v.co.z = bend(v.co.x, v.co.y)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    shades = [rnd.choice(colors) for _ in range(n)]
    for c in colors: o.data.materials.append(mat(c))
    for p in o.data.polygons:
        p.material_index = colors.index(shades[p.material_index % n]); p.use_smooth = True
    s = o.modifiers.new('solid', 'SOLIDIFY'); s.thickness = t; s.offset = -1
    _bevel(o, t * 0.4, 1, 30)
    return o

def blob(spheres, voxel, name='blob', smooth=6):
    """one soft closed surface around overlapping spheres [(centre, radius)], made by voxel remeshing their union (no hidden inside
    faces, no seams where they meet) and smoothing it; colours are given afterwards by the caller (per face)"""
    parts = [sphere(r, c, 'white', 20, 12) for c, r in spheres]
    o = join(parts, name)
    m = o.modifiers.new('rm', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.adaptivity = 0
    s = o.modifiers.new('sm', 'SMOOTH'); s.iterations = smooth; s.factor = 0.6
    apply_mods(o)
    for p in o.data.polygons: p.use_smooth = True
    return o

def paint_faces(o, pick):
    """colour each face of o by pick(face centre) -> palette name"""
    names = []
    for p in o.data.polygons:
        n = pick(p.center)
        if n not in names: names.append(n)
    o.data.materials.clear()
    for n in names: o.data.materials.append(mat(n))
    for p in o.data.polygons: p.material_index = names.index(pick(p.center))
    return o

def crinkle(o, amp, scale, seed=0):
    """push the surface in and out along its normals with a small bumpy noise: a leafy, hand-made look instead of a balloon"""
    rnd = random.Random(seed); ph = [rnd.uniform(0, 6.28) for _ in range(6)]
    me = o.data
    for v in me.vertices:
        p = v.co * scale
        n = (math.sin(p.x + ph[0] + math.sin(p.y * 1.3 + ph[1])) * math.sin(p.y + ph[2] + math.sin(p.z * 1.7 + ph[3]))
             * math.sin(p.z + ph[4] + math.sin(p.x * 1.1 + ph[5])))
        v.co = v.co + v.normal * (amp * n)
    return o

def paint_smooth(o, fn):
    """a smooth colour per vertex: fn(position) -> (r, g, b) as on screen (sRGB); joined with other parts, the rest keep their materials"""
    me = o.data; a = me.attributes.new('base', 'FLOAT_COLOR', 'POINT')
    for v in me.vertices:
        r, g, b = fn(v.co); a.data[v.index].color = (srgb(r), srgb(g), srgb(b), 1)
    return o

def mix(a, b, t):
    t = max(0.0, min(1.0, t)); return tuple(x + (y - x) * t for x, y in zip(a, b))

def foliage(spheres, lo, mid, hi, voxel=0.07, amp=0.025, freq=9.0, seed=0, smooth=2, split=0.55, name='foliage'):
    """a soft canopy: overlapping spheres fused into one surface, a fine crinkle, coloured from lo (bottom) through mid to hi (top)
    with soft patches; colours are written as on screen"""
    can = crinkle(blob(spheres, voxel, name, smooth=smooth), amp, freq, seed)
    rnd = random.Random(seed); ph = [rnd.uniform(0, 6) for _ in range(3)]
    z0 = min(v.co.z for v in can.data.vertices); z1 = max(v.co.z for v in can.data.vertices)
    def colour(c):
        n = math.sin(c.x * 1.7 + ph[0]) * math.sin(c.y * 1.5 + ph[1]) + 0.6 * math.sin(c.z * 2.2 + ph[2])
        h = (c.z - z0) / max(1e-6, z1 - z0) + 0.08 * n
        return mix(lo, mid, h / split) if h < split else mix(mid, hi, (h - split) / (1 - split))
    can.data.materials.append(mat('leaf'))
    return paint_smooth(can, colour)

def reset_keep(o):
    """after thinning the full model in place of the original: drop every other object so only this one is exported as level 0"""
    for so in list(bpy.context.scene.objects):
        if so is not o: bpy.data.objects.remove(so, do_unlink=True)
    o.name = o.name.split('.')[0]

def lathe(profile, color='white', sides=28, steps=4, name='lathe', close=(True, True)):
    """a body turned round the X axis: profile = [(x, r), ...] from the back to the front, rounded between the points (steps rings each)"""
    P = [profile[0]] + list(profile) + [profile[-1]]; pts = []
    for i in range(1, len(P) - 2):
        for s in range(steps):
            t = s / steps; a, b, c, d = P[i - 1], P[i], P[i + 1], P[i + 2]
            pts.append(tuple(0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t ** 3) for k in (0, 1)))
    pts.append(profile[-1]); bm = bmesh.new(); rings = []
    for x, r in pts: rings.append([bm.verts.new((x, max(r, 0.001) * math.cos(2 * math.pi * k / sides), max(r, 0.001) * math.sin(2 * math.pi * k / sides))) for k in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for k in range(sides): q = (k + 1) % sides; bm.faces.new((a[k], a[q], b[q], b[k]))
    if close[0]: bm.faces.new(list(reversed(rings[0])))
    if close[1]: bm.faces.new(rings[-1])
    bm.normal_update(); o = _obj(name, bm, color)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    return o

def ring(x, r, t, color='brass', sides=28, tsides=8, name='ring'):
    """a round band about the X axis: at x, r from it, t thick"""
    bm = bmesh.new(); R = [[bm.verts.new((x + t * math.sin(b), (r + t * math.cos(b)) * math.cos(a), (r + t * math.cos(b)) * math.sin(a))) for b in (2 * math.pi * j / tsides for j in range(tsides))] for a in (2 * math.pi * i / sides for i in range(sides))]
    for i in range(sides):
        a, b = R[i], R[(i + 1) % sides]
        for j in range(tsides): q = (j + 1) % tsides; bm.faces.new((a[j], b[j], b[q], a[q]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return _obj(name, bm, color)
