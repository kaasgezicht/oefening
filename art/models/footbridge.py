"""The grand station's footbridge, in the station frame (x along the track, z away from it; the building side is +z): an iron lattice
bridge at x 23.5…25.3 high over the line, with stairs rising along +x from x 16 to 23.5 on each platform it serves.
span(z0, z1, stairs): the deck from z0 to z1 and stairs centred on the given z. footbr: building platform (z 3.9) to the island (−3.6);
footbrB: on from the island to the second track's outer platform (−11.0)."""
import math
from models.station import B, rod, beam, apply_loc, PY
from lib.kit import join, box

DY = 5.25                    # walking level on the deck
XA, XB = 23.5, 25.3          # the deck's width along the track
SX0 = 16.0                   # the stairs' foot

def span(z0, z1, stairs, name):
    parts = [box((0.02, 0.02, 0.02), (0, 0, 0), 'sstone', bevel=0)]
    xc = (XA + XB) / 2; zc = (z0 + z1) / 2; Ln = abs(z1 - z0)
    parts.append(B(xc, DY - 0.06, zc, XB - XA, 0.12, Ln, 'timber', 0.02))
    for x in (XA - 0.05, XB + 0.05):   # lattice sides: chords, posts and diagonals
        for y in (DY - 0.2, DY + 1.15): parts.append(B(x, y, zc, 0.12, 0.16, Ln, 'siron', 0.02))
        n = max(2, round(Ln / 1.2))
        for k in range(n + 1):
            z = z0 + (z1 - z0) * k / n
            parts.append(B(x, DY + 0.47, z, 0.08, 1.2, 0.08, 'siron', 0.01))
            if k < n:
                za = z; zb = z0 + (z1 - z0) * (k + 1) / n
                parts.append(rod((x, DY - 0.12, za), (x, DY + 1.07, zb), 0.025, 'siron', verts=4))
                parts.append(rod((x, DY + 1.07, za), (x, DY - 0.12, zb), 0.025, 'siron', verts=4))
    for zs in stairs:
        # columns under the deck where it meets the stair, the stair's stringers, treads and handrails
        for x in (XA + 0.15, XB - 0.15):
            for e in (-0.8, 0.8): parts.append(rod((x, PY, zs + e), (x, DY - 0.2, zs + e), 0.09, 'siron', verts=8))
        n = 25; rise = (DY - PY) / n; run = (XA - SX0) / n
        for e in (-0.78, 0.78):
            parts.append(beam((SX0, PY, zs + e), (XA, DY - 0.1, zs + e), 0.08, 0.3, 'siron'))
            parts.append(beam((SX0, PY + 1.0, zs + e), (XA, DY + 1.0, zs + e), 0.05, 0.05, 'siron'))
            for k in range(0, n + 1, 3):
                x = SX0 + run * k; y = PY + rise * k
                parts.append(rod((x, y, zs + e), (x, y + 1.0, zs + e), 0.02, 'siron', verts=4))
        for k in range(n):
            parts.append(B(SX0 + run * (k + 0.5), PY + rise * (k + 1) - 0.03, zs, run + 0.04, 0.06, 1.5, 'timber', 0.01))
    return apply_loc(join(parts, name))
