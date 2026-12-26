"""art/build.py — builds Trein's models in Blender (as a Python module: pip install bpy==5.2.5) and writes game/models/<name>.glb,
plus a preview picture per model in art/out/ (Cycles, CPU). Usage: python art/build.py [model ...] [--nopreview] [--samples N] [--count: triangles per colour only, no bake]"""
import sys, os, time, importlib, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
from lib import kit

MODELS = ['cottage', 'tree_oak', 'tree_spruce', 'tree_pine', 'tree_birch', 'bush', 'rock', 'cloud', 'station', 'plat0', 'plat1', 'plat2', 'plat3', 'platEa', 'platEb', 'stationT', 'depot', 'plat4', 'plat5', 'shelter', 'footbr', 'footbrB', 'signal', 'submarine', 'museum', 'subprop'] + ['find_' + n for n in ('crate', 'barrel', 'jar', 'anchor', 'chest', 'bell', 'gear', 'bottle', 'cat', 'plates', 'sucker')] + ['freighter', 'freighter_hatch', 'freighter_ferry']
OUT = os.path.join(HERE, '..', 'game', 'models'); PREV = os.path.join(HERE, 'out')

def preview(o, path, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = samples; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 900, 700; sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    w = sc.world or bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes['Background']; bg.inputs['Color'].default_value = (0.55, 0.72, 0.95, 1); bg.inputs['Strength'].default_value = 0.9
    sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 3.2; sun.angle = math.radians(8); sun.color = (1.0, 0.95, 0.86)
    so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(50), 0, math.radians(-35))
    # ground disc
    bpy.ops.mesh.primitive_circle_add(vertices=64, radius=14, fill_type='NGON', location=(0, 0, 0))
    g = bpy.context.active_object; gm = bpy.data.materials.new('g'); gm.use_nodes = True
    gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*(kit.srgb(x) for x in kit.PAL['grass']), 1); g.data.materials.append(gm)
    lo = Vector((min(v[0] for v in o.bound_box), min(v[1] for v in o.bound_box), min(v[2] for v in o.bound_box)))
    hi = Vector((max(v[0] for v in o.bound_box), max(v[1] for v in o.bound_box), max(v[2] for v in o.bound_box)))
    c = (lo + hi) / 2; r = (hi - lo).length
    cam = bpy.data.cameras.new('cam'); cam.lens = 40; co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
    co.location = c + Vector((r * 0.55, -r * 1.05, r * 0.5))
    co.rotation_euler = (c - co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)

def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    samples = int(sys.argv[sys.argv.index('--samples') + 1]) if '--samples' in sys.argv else 32
    if '--samples' in sys.argv: args = [a for a in args if a != str(samples)]
    os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
    for name in args or MODELS:
        t0 = time.time(); kit.reset()
        find = name.startswith(('find_', 'freighter')); mod = importlib.import_module(('models.finds' if name[:2] == 'fi' else 'models.freighter') if find else 'models.' + name)
        o = mod.build(name) if find else mod.build()
        if '--count' in sys.argv:   # quick budget check: triangles per palette colour, no bake, no export
            per = {}
            for f in o.data.polygons: k = o.data.materials[f.material_index].name if o.data.materials else '-'; per[k] = per.get(k, 0) + len(f.vertices) - 2
            print(f'{name}: {kit.tris(o)} tris before KEEP ({time.time() - t0:.1f} s): ' + ', '.join(f'{k} {v}' for k, v in sorted(per.items(), key=lambda kv: -kv[1])), flush=True)
            continue
        if '--zfight' in sys.argv:   # flicker check: overlapping faces of different pieces in the same plane, no bake
            from lib import zfight
            r = zfight.find(o)
            print(f'{name}: {sum(v[0] for _, v in r)} overlapping face pairs' + ''.join(f'\n  {a} / {b}: {v[0]} pairs, {v[1]:.2f} m², e.g. at {v[2]}' for (a, b), v in r[:25]), flush=True)
            continue
        if hasattr(mod, 'KEEP'): o = kit.lod(o, mod.KEEP, name); kit.reset_keep(o)
        kit.bake_colours(o, max_edge=getattr(mod, 'BAKE_EDGE', 1.5))
        lods = [o] + [kit.lod(o, r, f'{name}_lod{i + 1}') for i, r in enumerate(getattr(mod, 'LODS', (0.35, 0.1)))]
        kit.export(lods, os.path.join(OUT, name + '.glb'))
        print(f'{name}: ' + ' / '.join(f'{kit.tris(x)} tris' for x in lods) + f'  ({time.time() - t0:.1f} s)', flush=True)
        if '--nopreview' not in sys.argv:
            for x in lods[1:]: bpy.data.objects.remove(x, do_unlink=True)   # the export is written; only the full model is pictured
            preview(o, os.path.join(PREV, name + '.png'), samples)

if __name__ == '__main__':
    main()
