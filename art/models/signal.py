"""a colour-light signal on a tall iron post (station frame: x along the track, y up, z away; origin at the foot of the post).
The lamps face −x (the oncoming train); the game puts the lit lenses on them (red above, green below)."""
from models.station import B, rod, apply_loc
from lib.kit import join

LODS = (0.4, 0.15)
BAKE_EDGE = 1.0
LENS = (-0.2, 3.98, 3.52)   # lens face x, red y, green y (kept in step with SignalView.cs)

def build():
    p = []
    p.append(B(0, 0.18, 0, 0.62, 0.36, 0.62, 'stone'))                       # concrete foot
    p.append(rod((0, 0.36, 0), (0, 0.6, 0), 0.14, 'siron', r2=0.1))          # flared base of the post
    p.append(rod((0, 0.6, 0), (0, 4.5, 0), 0.075, 'siron', r2=0.06))         # post
    p.append(B(0.02, 3.75, 0, 0.3, 0.95, 0.4, 'iron'))                       # lamp case
    p.append(B(-0.15, 3.75, 0, 0.05, 1.25, 0.72, 'iron'))                    # backboard behind the lenses
    p.append(B(-0.12, 3.75, 0, 0.03, 1.33, 0.8, 'white'))                    # its white border
    for y in LENS[1:]:
        p.append(rod((-0.17, y + 0.13, 0), (-0.38, y + 0.11, 0), 0.15, 'iron', verts=8))   # sun hood over each lens
    p.append(rod((0.02, 4.5, 0), (0.02, 4.62, 0), 0.2, 'iron', r2=0.05, verts=8))       # cap
    p.append(rod((0.02, 4.62, 0), (0.02, 4.74, 0), 0.05, 'gold', r2=0.01, verts=6))     # finial
    for z in (-0.16, 0.16):                                                  # ladder up the back
        p.append(rod((0.22, 0.4, z), (0.22, 3.3, z), 0.02, 'siron', verts=6))
    for k in range(7):
        y = 0.75 + k * 0.4
        p.append(B(0.22, y, 0, 0.03, 0.03, 0.34, 'siron'))
    p.append(B(0.32, 3.25, 0, 0.4, 0.05, 0.6, 'siron'))                      # little platform at the top of the ladder
    return apply_loc(join(p, 'signal'))
