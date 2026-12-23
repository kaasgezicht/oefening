"""the submarine's screw: four round blades on a hub, turning about x (at submarine.PROP)"""
import math
from mathutils import Quaternion
from models.station import V, apply_loc
from lib.kit import join, lathe, sphere

LODS = (0.5, 0.25)
BAKE_EDGE = 1.0

def build():
    p = [lathe([(-0.3, 0.03), (-0.2, 0.12), (0.1, 0.17), (0.35, 0.16)], 'brass', 12, 2)]
    for k in range(4):
        a = math.radians(90 * k); b = sphere(0.36, V(0, 0.46 * math.cos(a), 0.46 * math.sin(a)), 'brass', seg=12, ring=8, scale=(0.13, 0.72, 1))
        b.rotation_mode = 'QUATERNION'; b.rotation_quaternion = Quaternion((1, 0, 0), a) @ Quaternion((0, 0, 1), math.radians(32)); p.append(b)
    return apply_loc(join(p, 'subprop'))
