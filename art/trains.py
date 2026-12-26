"""The game's rolling stock: python3 art/trains.py [name ...] [--count] [--flicker] [--check]  → game/trains/<name>.wm and <name>@1..3.wm (levels of detail).
--check lays the side view over the dimensioned drawing. Sizes and sources: docs/trains.md. x forward from the middle driving axle while modelling, moved to the
vehicle's own middle at the end (rail/Trains.cs: Veh.Len). A second or two per model without shading, half a minute with."""
import os, sys
from math import pi, cos, sin, sqrt, hypot, atan2
H = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [H + '/lib', H + '/../tools']
import numpy as np
import veh, valve_gear as G
from veh import V, Model
BK, DK, RD, RD2, ST, ST2, BR, GD = (.125, .13, .145), (.10, .10, .11), (.66, .10, .085), (.52, .08, .065), (.60, .61, .64), (.40, .41, .43), (.84, .66, .32), (.88, .72, .36)
IN, LIN, WD, CO, LAMP, GLASS, COPPER = (.36, .38, .33), (.62, .66, .56), (.42, .29, .18), (.05, .05, .055), (1, .92, .75), (.75, .84, .86), (.72, .42, .26)
# what each level leaves out: 1 what is smaller than 4 cm, 2 what is smaller than 15 cm, 3 all but the outline
S1 = ('rivets', 'gauges', 'figures', 'hoses', 'small', 'handrail')
S2 = S1 + ('rings', 'coupling', 'pipes', 'axles', 'springs', 'hubs', 'bands', 'steps', 'valves', 'brakes', 'glassbars', 'inside', 'lines', 'seats', 'panels')
S3 = S2 + ('spokes', 'rims2', 'foot', 'floor', 'cylinders', 'weights', 'gear', 'lamps', 'plates', 'rims', 'buffers', 'cyl', 'bogie', 'glass', 'pans', 'posts', 'clear', 'lights', 'seats', 'panels')
SKIP = ((), S1, S2, S3)

def lamp(M, x, y, z, e, r=.115):
    d = (e, 0, 0); M.lathe((x, y, z), d, [(0, 0), (0, r * .8), (.05, r * 1.05), (.17, r * 1.1), (.2, r * 1.2), (.215, r * 1.2), (.215, r)], BK, 11, 18, name='lamps'); M.lathe((x + e * .2, y, z), d, [(0, r), (.02, r * .7), (.03, 0)], LAMP, 4, 16, name='lamps')
    M.cyl((x + e * .1, y + r, z), (x + e * .1, y + r + .06, z), .035, BK, 11, 8, name='small'); M.box((x + e * .1, y - r - .03, z), (.1, .1, .07), DK, 3, .01, 'small')
def rail(M, pts, r=.016, n=0, off=None, col=ST):
    """a handrail; n knobs that hold it, reaching `off` back to the wall"""
    M.tube(pts, r, col, 1, 6, 'handrail'); a, b = V(*pts[0]), V(*pts[-1])
    for k in range(n): q = a + (b - a) * (k + .5) / n; M.cyl(q, q + V(*off), r * .9, col, 1, 5, bevel=0, name='handrail'); M.lathe(q - V(r * 2, 0, 0), (1, 0, 0), [(0, 0), (r * .6, r * 1.6), (r * 2, r * 2), (r * 3.4, r * 1.6), (r * 4, 0)], col, 1, 7, sharp=80, name='small')
def ladder(M, x, z, y0, y1, w=.34, n=4, sideways=True, col=DK):
    a, b = ((V(w / 2, 0, 0), V(0, 0, .02)) if sideways else (V(0, 0, w / 2), V(.02, 0, 0)))
    for s in (-1, 1): q = V(x, 0, z) + a * s; M.obox((q[0], (y0 + y1) / 2, q[2]), V(.02, 0, 0), V(0, (y1 - y0) / 2, 0), V(0, 0, .02), col, 3, .006, 'steps')
    for k in range(n): y = y0 + .03 + (y1 - y0 - .06) * k / max(1, n - 1); M.obox((x, y, z), a, V(0, .014, 0), b * 5 if n < 4 else b, col, 3, .006, 'steps')

def loco01(level=0):
    """German class 01 as 01 118 (built 1934): a two-cylinder Pacific"""
    M = Model(level, SKIP[level]); Y, R, AX = 3.1, 1.04, (2.3, 0, -2.3); far = level == 3
    # ---- frame: two plates, stretchers, front beam; the slope down to it
    for s in (-1, 1):
        M.plate([(7.25, .80), (7.25, 1.28), (6.2, 1.62), (4.2, 1.62), (3.9, 1.45), (-3.6, 1.45), (-4.1, 1.30), (-7.0, 1.30), (-7.0, .86), (-3.7, .86), (-3.4, .72), (3.5, .72), (3.9, .98), (6.4, .98), (6.7, .80)][::-1], s * .50, s * .58, RD, 0, 'frame')
        for x in AX: M.box((x, 1.0, s * .60), (.42, .62, .05), RD2, 0, .015, 'small'); M.box((x, .68, s * .60), (.62, .1, .06), RD, 0, .015, 'small')
    for x in (3.4, 1.15, -1.15, -3.5): M.box((x, 1.12, 0), (.12, .52, 1.0), RD2, 0, .015, 'inside')
    M.box((-5.2, 1.1, 0), (3.4, .12, 1.0), RD2, 0, .015, 'frame'); M.box((7.25, 1.02, 0), (.09, .50, 2.86), RD, 0, .02, 'beam'); M.box((-6.96, 1.02, 0), (.09, .42, 2.5), RD, 0, .02, 'beam')
    for z in (-.875, .875): M.buffer(7.30, 1, z, L=.65)
    M.coupling(7.30, 1)
    for s in (-1, 1):   # rail guards, front steps, the beam's figures
        M.bar((6.98, .82), (6.86, .16), s * .76, .16, .035, RD, 0, name='bogie'); M.box((7.05, .52, s * 1.32), (.3, .035, .26), DK, 3, .01, 'steps'); M.box((6.92, .78, s * 1.32), (.03, .56, .26), RD, 0, .008, 'steps'); lamp(M, 7.06, 1.50, s * 1.02, 1, .135); M.box((7.1, 1.33, s * 1.02), (.2, .08, .16), DK, 3, .01, 'lamps')
    M.text('01 118', (7.297, 1.09, .40), (0, 0, -1), (0, 1, 0), .12, (.86, .84, .78), 0, .006) if level < 1 else None
    # ---- leading bogie, trailing truck
    for x, r, n in ((6.3, .5, 10), (4.1, .5, 10), (-6.1, .625, 12)):
        M.axle(x, r, DK)
        for z in (-.75, .75): M.wheel(x, r, z, RD, n)
    for s in (-1, 1):
        M.plate([(6.75, .62), (6.45, .78), (5.6, .66), (4.8, .66), (3.95, .78), (3.65, .62), (3.65, .42), (4.4, .40), (4.9, .34), (5.5, .34), (6.0, .40), (6.75, .42)][::-1], s * .60, s * .635, RD, 0, 'bogie')
        for x in (6.3, 4.1): M.box((x, .5, s * .88), (.28, .30, .14), RD2, 0, .03, 'bogie'); M.cyl((x, .5, s * .94), (x, .5, s * .985), .10, DK, 3, 14, name='small')
        M.bar((6.3, .5), (4.1, .5), s * .86, .07, .05, RD2, 0, name='bogie')
        for k in range(5): M.box((5.2, .30 + k * .028, s * .70), (1.1 - k * .18, .024, .09), DK, 3, .004, 'springs')
        M.plate([(-5.15, .72), (-5.3, .95), (-6.95, .95), (-6.95, .75), (-6.55, .62), (-5.65, .62)], s * .90, s * .95, RD, 0, 'bogie'); M.box((-6.1, .625, s * .96), (.30, .32, .12), RD2, 0, .03, 'bogie'); M.cyl((-6.1, .625, s * 1.02), (-6.1, .625, s * 1.06), .11, DK, 3, 14, name='small')
        for k in range(5): M.box((-6.1, .88 + k * .028, s * .99), (1.2 - k * .2, .024, .09), DK, 3, .004, 'springs')
    # ---- driving wheels, coupling rods, brakes, sand pipes. Right (+z): crank level; left: a quarter turn on
    for x in AX:
        M.axle(x, 1.0, DK, .1)
        for s, a in ((1, 0), (-1, pi / 2)): M.wheel(x, 1.0, s * .75, RD, 20, (G.R, a), 1.9 if x == 0 else 1.25); M.move(1, x, 1.0, 1.0); M.cyl((x + G.R * cos(a), 1 + G.R * sin(a), s * .80), (x + G.R * cos(a), 1 + G.R * sin(a), s * (1.10 if x == 0 else .985)), .06, ST, 1, 12, name='gear'); M.move()
    for s, t in ((1, 2), (-1, 3)):
        M.move(t, G.R, 0, 1.0)
        for a, b in ((2.3, 0), (0, -2.3)): M.bar((a - .1, 1), (b + .1, 1), s * .905, .115, .035, ST, 1, .008, 'gear'); M.bar((a - .22, 1), (b + .22, 1), s * .925, .055, .012, ST2, 1, 0, 'small')
        for x in AX: M.cyl((x, 1, s * .87), (x, 1, s * .955), .115, ST, 1, 18, name='gear'); M.box((x, 1.14, s * .91), (.09, .08, .06), ST, 1, .01, 'small')
        M.move()
        for x in AX: M.bar((x - .80, 1.36), (x - 1.045, .92), s * .75, .07, .04, DK, 3, name='brakes'); M.plate([(x - 1.0, 1.14), (x - 1.08, 1.14), (x - 1.16, .88), (x - 1.15, .62), (x - 1.05, .62), (x - 1.035, .9)], s * .69, s * .80, ST2, 1, 'brakes')
        for x in (2.3, 0, -2.3): M.tube([(x + .45, 2.18, s * .84), (x + .72, 1.8, s * .84), (x + 1.10, .62, s * .80), (x + 1.02, .12, s * .75)], .022, DK, 3, 6, 'pipes')
    # ---- cylinders with valve chests, the motion in the place it has when the train is new
    for s, a in ((1, 0), (-1, pi / 2)):
        z = s * 1.09; M.lathe((4.45, 1.0, z), (1, 0, 0), [(0, 0), (.0, .2), (.08, .24), (.08, .38), (.14, .41), (1.16, .41), (1.22, .38), (1.22, .30), (1.29, .24), (1.33, .1), (1.33, 0)], BK, 11, 28, name='cylinders')
        M.lathe((3.85, 1.70, z), (1, 0, 0), [(0, .05), (.0, .07), (.32, .09), (.38, .17), (.44, .2), (.72, .2), (.74, .24), (1.76, .24), (1.78, .2), (2.02, .17), (2.10, .09), (2.24, .07), (2.24, 0)], BK, 11, 22, name='cylinders')
        M.box((5.09, 1.34, s * 1.0), (.92, .60, .60), BK, 11, .06, 'cylinders'); M.box((5.09, 1.72, s * .74), (.9, .5, .4), BK, 11, .04, 'cylinders'); M.tube([(5.1, 1.85, s * 1.0), (5.1, 2.5, s * .92), (5.15, 2.95, s * .85)], .15, BK, 11, 14, 'cyl')
        for x in (4.62, 5.58): M.tube([(x, .62, z), (x, .44, z), (x + .2 * (1 if x > 5 else -1), .38, z + s * .12)], .022, COPPER, 1, 6, 'pipes')
        for k in range(12): g = 2 * pi * k / 12; M.lathe((5.67, 1 + .34 * cos(g), z + .34 * sin(g)), (1, 0, 0), [(0, .022), (.03, .02), (.03, 0)], ST2, 1, 6, name='rivets'); M.lathe((5.63, 1.70 + .205 * cos(g), z + .205 * sin(g)), (1, 0, 0), [(0, .014), (.022, .012), (.022, 0)], ST2, 1, 5, name='rivets')
        # the moving parts: each stands where it is with the crank at a and the reverser full forward; the shader carries it from there (kinds 4-11, 14)
        mv = lambda t: M.move(t, a, 0, 1.0); q = G.main(a); P = (G.R * cos(a), 1 + G.R * sin(a)); zr = s * 1.06; D, T, S, U, K, f = G.lever(a, G.DIE); w = G.link(a); zl = s * 1.19
        mv(5); M.cyl((q, 1, z), (q + 1.3, 1, z), .045, ST, 1, 12, name='gear'); M.box((q - .02, 1.06, z), (.42, .30, .17), ST2, 1, .03, 'gear'); M.cyl((q, 1, s * .98), (q, 1, s * 1.20), .07, ST, 1, 14, name='gear'); M.bar((K[0], K[1] - .03), (K[0], 1.0), zl, .07, .03, ST, 1, .008, 'gear')
        M.move(); M.box((3.72, 1.272, z), (1.62, .08, .126), ST, 1, .012, 'gear'); M.box((3.0, 1.5, s * 1.0), (.10, .62, .34), RD, 0, .02, 'gear')
        mv(4); M.bar(P, (q, 1), zr, .125, .05, ST, 1, .012, 'gear'); M.bar((P[0] + .3, P[1] + (1 - P[1]) * .083), (q - .3, 1 + (P[1] - 1) * .083), zr + s * .028, .06, .012, ST2, 1, 0, 'small'); M.cyl((*P, zr - .055), (*P, zr + .055), .165, ST, 1, 20, name='gear'); M.cyl((q, 1, zr - .045), (q, 1, zr + .045), .11, ST, 1, 16, name='gear')
        e = a + pi / 2 + G.TILT; E = (G.E * cos(e), 1 + G.E * sin(e)); F = (G.LINK[0] + G.FOOT * sin(w), G.LINK[1] - G.FOOT * cos(w)); ze = s * 1.18
        M.move(1, 0, 1.0, 1.0); M.bar(P, E, s * 1.135, .11, .05, ST, 1, .012, 'gear'); M.cyl((*E, s * 1.12), (*E, s * 1.22), .075, ST, 1, 14, name='gear')
        mv(6); M.bar(E, F, ze, .07, .035, ST, 1, .008, 'gear'); M.cyl((*F, ze - .03), (*F, ze + .03), .055, ST, 1, 12, name='gear')
        mv(7); o = [(cos(w) * u - sin(w) * v, sin(w) * u + cos(w) * v) for u, v in ((0, -.47), (.04, -.3), (.085, -.24), (.05, 0), (.085, .24), (.03, .32), (-.06, .32), (-.035, .24), (-.07, 0), (-.035, -.24), (-.04, -.3))]; M.plate([(G.LINK[0] + x, G.LINK[1] + y) for x, y in o], s * 1.10, s * 1.15, ST, 1, 'gear')
        M.move(); M.box((2.2, 1.95, s * 1.02), (.42, .5, .06), RD, 0, .015, 'gear'); M.cyl((2.2, 1.82, s * 1.0), (2.2, 1.82, s * 1.2), .05, ST2, 1, 12, name='small')
        u = V(T[0] - D[0], T[1] - D[1], 0) / G.RADIUS; tail = (D[0] - .3 * u[0], D[1] - .3 * u[1])
        mv(8); M.bar(tail, T, s * 1.075, .055, .03, ST, 1, .008, 'gear'); M.cyl((*T, s * 1.06), (*T, s * 1.215), .035, ST, 1, 10, name='small')
        mv(9); M.bar((T[0] + (T[0] - U[0]) * .04, T[1] + .05), (U[0] - (T[0] - U[0]) * .04, U[1] - .05), zl, .06, .03, ST, 1, .008, 'gear')
        mv(14); M.bar((K[0] - .04, K[1]), (U[0] + .04, U[1]), s * 1.222, .05, .025, ST, 1, .006, 'gear')
        mv(10); M.cyl((S[0] - .06, G.SY, z), (4.45, G.SY, z), .03, ST, 1, 10, name='small'); M.cyl((*S, z), (*S, s * 1.215), .03, ST, 1, 10, name='small')
        mv(11); M.bar(tail, (tail[0] - .02, 2.16), s * 1.05, .045, .025, ST, 1, .006, 'small'); M.move()
    # ---- boiler: smokebox, barrel, firebox; bands; the foot under it
    M.lathe((-5.2, Y, 0), (1, 0, 0), [(0, 0), (0, R), (9.05, R), (9.07, R - .015), (11.62, R - .015), (11.68, R - .05), (11.70, R - .12), (11.70, R - .20)], BK, 11, 56, name='boiler')
    M.lathe((6.50, Y, 0), (1, 0, 0), [(-.02, R - .14), (.03, R - .16), (.06, R - .20), (.12, .62), (.17, .30), (.185, 0)], BK, 11, 44, name='boiler')
    for x in (4.05, 2.66, 1.30, -.06, -1.40, -2.75, -4.57): M.lathe((x - .03, Y, 0), (1, 0, 0), [(0, R), (.004, R + .009), (.056, R + .009), (.06, R)], DK, 11, 56, name='bands')
    for k in range(10): g = 2 * pi * (k + .5) / 10; p = V(6.53, Y + (R - .13) * cos(g), (R - .13) * sin(g)); M.obox(p + V(.02, 0, 0), V(.022, 0, 0), V(0, cos(g), sin(g)) * .06, V(0, -sin(g), cos(g)) * .025, DK, 3, .006, 'small')
    M.lathe((6.66, Y, 0), (1, 0, 0), [(0, .07), (.05, .05), (.05, 0)], ST2, 1, 14, name='small'); M.bar((6.70, Y), (6.70, Y - .3), 0, .035, .03, ST, 1, .008, 'small')
    for y in (.34, -.34): M.obox((6.63, Y + y, -.38), V(.02, 0, 0), V(0, .035, 0), V(0, 0, .46), DK, 3, .01, 'small'); M.cyl((6.60, Y + y - .08, -.86), (6.60, Y + y + .08, -.86), .035, DK, 3, 10, name='small')
    M.box((6.68, Y - .42, 0), (.02, .22, .74), (.05, .05, .055), 11, .006, 'plates'); M.text('01 118', (6.69, Y - .42, 0), (0, 0, -1), (0, 1, 0), .15, GD, 1, .01) if level < 2 else None
    M.box((6.42, 4.07, 0), (.2, .10, .12), DK, 3, .01, 'lamps'); lamp(M, 6.42, 4.22, 0, 1, .12)
    M.box((5.1, 1.98, 0), (1.9, .60, 1.25), BK, 11, .05, 'foot'); M.box((-3.9, 2.0, 0), (2.7, 1.5, 1.5), DK, 3, .04, 'foot')
    M.plate([(-3.5, .26), (-5.0, .26), (-5.25, .9), (-5.25, 1.35), (-2.9, 1.35), (-3.1, .8)], -.70, .70, DK, 3, 'pans')
    for s in (-1, 1): M.box((-4.25, .55, s * .71), (.95, .32, .03), BK, 11, .01, 'small'); M.lathe((-5.2, 1.0, s * 1.05), (1, 0, 0), [(0, 0), (.03, .16), (.09, .24), (.14, .26), (1.86, .26), (1.91, .24), (1.97, .16), (2.0, 0)], RD, 0, 22, name='pans')
    # ---- on the boiler: chimney, feed dome, sand box, steam dome, bell, generator, safety valves, whistle
    M.lathe((5.1, Y, 0), (0, 1, 0), [(.98, .62), (1.02, .50), (1.07, .40), (1.13, .345), (1.22, .325), (1.36, .325), (1.385, .345), (1.43, .345), (1.45, .32), (1.45, .27), (1.0, .25)], BK, 11, 32, name='chimney'); M.lathe((5.1, 4.1, 0), (0, 1, 0), [(0, 0), (0, .26)], CO, 3, 20, name='inside')
    for x in (1.97, -.73): M.lathe((x, Y, 0), (0, 1, 0), [(.86, .60), (1.0, .56), (1.06, .52), (1.15, .50), (1.18, .48), (1.205, .42), (1.22, .30), (1.225, 0)], BK, 11, 30, name='domes')
    M.plate([(.36, 3.55), (.98, 3.55), (1.12, 4.24), (1.12, 4.32), (.22, 4.32), (.22, 4.24)], -.62, .62, BK, 11, 'domes'); M.box((.67, 4.335, 0), (.8, .03, 1.1), DK, 11, .008, 'small')
    for s in (-1, 1):
        for x0, x1, x2 in ((.60, .5, 2.95), (.67, .67, .72), (.74, .85, -1.5)): M.tube([(x0, 3.62, s * .86), (x1, 3.4, s * 1.04), ((x1 + x2) / 2, 2.9, s * 1.09), (x2, 2.25, s * 1.10)], .024, DK, 3, 6, 'pipes')
        M.box((.67, 3.68, s * .78), (.34, .2, .2), DK, 3, .03, 'valves')
    M.lathe((-3.05, 4.05, .16), (0, 1, 0), [(0, .09), (.12, .085), (.14, .06), (.24, .055), (.25, 0)], BR, 1, 14, name='valves'); M.lathe((-3.05, 4.05, -.16), (0, 1, 0), [(0, .09), (.12, .085), (.14, .06), (.24, .055), (.25, 0)], BR, 1, 14, name='valves')
    M.tube([(-4.6, 4.05, -.35), (-4.6, 4.24, -.35)], .03, DK, 3, 8, 'valves'); M.lathe((-4.6, 4.22, -.35), (0, 1, 0), [(0, 0), (0, .05), (.05, .055), (.055, .02), (.075, .02), (.08, .055), (.2, .05), (.23, 0)], BR, 1, 14, name='valves')
    M.lathe((3.95, 3.98, .52), (1, 0, 0), [(0, 0), (.02, .1), (.3, .11), (.32, .16), (.44, .16), (.46, .1), (.52, 0)], BK, 11, 16, name='valves'); M.tube([(4.4, 3.98, .52), (4.7, 4.1, .4), (5.0, 4.2, .3)], .03, DK, 3, 8, 'pipes')
    for s in (-1, 1):   # clack valve and its pipe, wash-out plugs, pump, handrail, covers
        M.box((1.97, 3.78, s * .84), (.18, .22, .16), DK, 3, .03, 'valves'); M.tube([(1.97, 3.72, s * .92), (1.85, 3.52, s * 1.03), (1.3, 3.50, s * 1.06), (-5.22, 3.50, s * 1.06)], .036, BK, 11, 9, 'pipes')
        for x in (-3.0, -3.55, -3.92, -4.32): g = .72; M.lathe((x, Y + (R - .01) * sin(g), s * (R - .01) * cos(g)), (0, sin(g), s * cos(g)), [(0, .1), (.02, .095), (.03, .05), (.05, .045), (.05, 0)], DK, 11, 14, name='small')
        rail(M, [(6.2, 3.42, s * 1.10), (-5.1, 3.42, s * 1.10)], .017, 9, (0, -.03, -s * .11)); M.tube([(3.4, 3.30, s * 1.075), (-5.1, 3.30, s * 1.075)], .012, DK, 3, 5, 'small')
    M.lathe((3.05, 2.33, 1.16), (0, 1, 0), [(0, 0), (0, .15), (.02, .17), (.36, .17), (.38, .1), (.46, .1), (.48, .15), (.8, .15), (.83, .1), (.86, 0)], BK, 11, 18, name='valves'); M.lathe((3.05, 2.33, -1.16), (0, 1, 0), [(0, 0), (0, .15), (.02, .17), (.30, .17), (.32, .08), (.5, .08), (.52, .16), (.86, .16), (.9, 0)], BK, 11, 18, name='valves')
    # ---- running boards with their edge and brackets; the front slope; smoke deflectors
    for s in (-1, 1):
        M.box((.28, 2.205, s * 1.23), (11.0, .035, .50), DK, 3, .006, 'boards'); M.box((.28, 2.165, s * 1.485), (11.0, .11, .03), RD, 0, .006, 'boards')
        M.bar((5.76, 2.20), (7.22, 1.30), s * 1.16, .035, .60, DK, 3, .006, 'boards'); M.box((6.95, 1.295, s * 1.12), (.56, .035, .62), DK, 3, .006, 'boards')
        for x in (1.15, -1.15, -3.6, 3.6): M.plate([(x - .02, 2.18), (x + .02, 2.18), (x + .02, 1.5), (x - .02, 1.5)], s * .58, s * 1.4, RD2, 0, 'brakes')
        k = 6 if level < 2 else 3; c = [(7.02 + .38 * cos(pi / 2 * i / k), 3.25 + .38 * sin(pi / 2 * i / k)) for i in range(k + 1)]
        M.plate([(3.6, 2.22), (6.15, 2.22), (7.40, 1.42), *c, (3.6, 3.63)], s * 1.43, s * 1.465, BK, 11, 'smoke'); rail(M, [(3.75, 3.68, s * 1.447), (7.0, 3.68, s * 1.447)], .016)
        for x in (3.9, 5.2, 6.4): M.cyl((x, 3.40, s * .96), (x, 3.40, s * 1.44), .018, DK, 3, 6, bevel=0, name='small'); M.box((x, 2.9, s * 1.425), (.05, 1.3, .02), DK, 3, .004, 'small')
        for y in (2.4, 3.5): M.rivets((3.7, y, s * 1.463), (7.1, y, s * 1.463), 22, (0, 0, s), BK, 11, .011)
        ladder(M, -4.95, s * 1.40, .78, 2.15, .36, 4); ladder(M, 6.55, s * 1.42, .62, 1.62, .34, 3) if level < 1 else None
    # ---- cab: walls round real windows, arched roof with ventilator, inside the backhead with fire, gauges and seats
    x0, x1, cz, y0, ey, top = -5.23, -6.95, 1.48, 1.62, 3.75, 4.27; roof = lambda z: top - (top - ey) * (abs(z) / 1.53) ** 2.2; n = 14 if level == 0 else 8 if level == 1 else 6
    for s in (-1, 1):
        if level > 1: M.box(((x0 + x1) / 2, (y0 + ey) / 2, s * cz), (x0 - x1, ey - y0, .04), BK, 11, 0, 'cab'); M.box(((x0 + x1) / 2, 3.18, s * (cz + .022)), (1.45, .68, .012), (.3, .36, .38), 11, 0, 'glass')
        else:
            for a, b, c, d in ((x0, x1, y0, 2.82), (x0, x1, 3.54, ey), (x0, -5.36, 2.82, 3.54), (-6.08, -6.16, 2.82, 3.54), (-6.86, x1, 2.82, 3.54)):
                M.plate([(b, c), (a, c), (a, d), (b, d)], s * cz, s * (cz + .02), BK, 11, 'cab'); M.plate([(b, c), (a, c), (a, d), (b, d)], s * (cz - .02), s * cz, LIN, 3, 'cab')
            for a, b in ((-5.36, -6.08), (-6.16, -6.86)):
                M.box(((a + b) / 2, 3.18, s * cz), (a - b, .72, .01), GLASS, 13, 0, 'glass')
                for x in (a - .012, b + .012): M.box((x, 3.18, s * (cz + .015)), (.036, .72, .05), WD, 0, .005, 'glassbars')
                for y in (2.832, 3.528): M.box(((a + b) / 2, y, s * (cz + .015)), (a - b - .06, .036, .05), WD, 0, .005, 'glassbars')
            M.box((-6.09, 2.78, s * (cz + .05)), (1.5, .05, .10), WD, 0, .015, 'small')
        M.box((-6.0, 2.36, s * (cz + .025)), (.66, .20, .012), (.05, .05, .055), 11, .003, 'plates'); M.text('01 118', (-6.0, 2.36, s * (cz + .031)), (s, 0, 0), (0, 1, 0), .13, GD, 1, .008) if level < 2 else None
        for y in (2.0, 3.66): M.rivets((x0 - .06, y, s * (cz + .02)), (x1 + .06, y, s * (cz + .02)), 16, (0, 0, s), BK, 11, .010)
        rail(M, [(x1 - .06, 1.75, s * (cz + .02)), (x1 - .06, 3.0, s * (cz + .02))], .017, 2, (.07, 0, 0)); ladder(M, -6.72, s * 1.38, .50, 1.60, .42, 4)
        if level < 2:   # the wall beside the boiler with its look-out window
            for a, b, c, d in ((.70, 1.46, y0, 2.98), (.60, 1.10, 2.98, 3.62), (1.41, 1.46, 2.98, 3.62)): M.box((x0 - .01, (c + d) / 2, s * (a + b) / 2), (.02, d - c, b - a), BK, 11, 0, 'cab'); M.box((x0 - .03, (c + d) / 2, s * (a + b) / 2), (.02, d - c, b - a), LIN, 3, 0, 'cab')
        M.box((-6.0, 2.62, s * 1.08), (.42, .08, .40), WD, 7, .02, 'inside'); M.box((-6.0, 2.3, s * 1.18), (.08, .6, .12), DK, 7, .01, 'inside')
    if level < 2:
        zz = [(-1.46 + 2.92 * i / n) for i in range(n + 1)]
        M.add([p for z in zz for p in (V(x0 - .0, 3.60, z), V(x0 - .0, roof(z), z))], [V(1, 0, 0)] * (2 * n + 2), [(2 * i, 2 * i + 1, 2 * i + 3) for i in range(n)] + [(2 * i, 2 * i + 3, 2 * i + 2) for i in range(n)], BK, 11, 'cab')
        M.add([p for z in zz for p in (V(x0 - .046, 3.60, z), V(x0 - .046, roof(z), z))], [V(-1, 0, 0)] * (2 * n + 2), [(2 * i, 2 * i + 1, 2 * i + 3) for i in range(n)] + [(2 * i, 2 * i + 3, 2 * i + 2) for i in range(n)], LIN, 3, 'cab')
    else: M.box((x0 - .02, 2.9, 0), (.04, 2.4, 2.9), BK, 11, 0, 'cab')
    r0, r1 = -5.10, -7.72; zs = [-1.55 + 3.1 * i / n for i in range(n + 1)]
    M.loft([[(x, roof(z) + .03, z) for z in zs] for x in (r0, r1)], DK, 3, 1, 'roof'); M.loft([[(x, roof(z) - .01, z) for z in zs] for x in (r0, r1)], LIN, 3, -1, 'roof')
    for x, e in ((r0, 1), (r1, -1)): M.add([V(x, roof(z) + d, z) for z in zs for d in (-.01, .03)], [V(e, 0, 0)] * (2 * n + 2), [(2 * i, 2 * i + 1, 2 * i + 3) for i in range(n)] + [(2 * i, 2 * i + 3, 2 * i + 2) for i in range(n)], DK, 3, 'roof')
    for s in (-1, 1): M.box(((r0 + r1) / 2, ey, s * 1.555), (r0 - r1, .05, .02), DK, 3, .004, 'roof'); M.box((-6.1, 4.27, s * .30), (1.7, .16, .03), BK, 11, .005, 'valves'); [M.box((-5.42 - k * .45, 4.28, s * .318), (.34, .07, .012), (.03, .03, .03), 3, 0, 'small') for k in range(4)]
    M.box((-6.1, 4.365, 0), (1.8, .03, .76), DK, 3, .008, 'valves')
    M.box((-6.1, 1.64, 0), (1.76, .06, 2.92), WD, 7, 0, 'floor')
    M.lathe((-5.30, Y - .1, 0), (-1, 0, 0), [(0, .98), (.10, .96), (.14, .9), (.15, 0)], DK, 7, 30, name='inside'); M.box((-5.46, 2.40, 0), (.05, .36, .48), (1, .45, .12), 4, .01, 'inside'); M.box((-5.49, 2.40, .0), (.04, .05, .5), DK, 7, .01, 'inside')
    for y, z in ((3.72, -.3), (3.72, 0), (3.72, .3), (3.45, .62), (3.45, -.62)): M.lathe((-5.44, y, z), (-1, 0, 0), [(0, .1), (.05, .1), (.055, .085)], BR, 1, 16, name='gauges'); M.lathe((-5.485, y, z), (-1, 0, 0), [(0, .085), (.004, 0)], (.92, .90, .82), 7, 16, name='gauges')
    for z in (-.34, .34): M.cyl((-5.52, 2.95, z), (-5.52, 3.32, z), .022, GLASS, 7, 8, name='gauges'); M.box((-5.5, 3.36, z), (.08, .06, .08), BR, 1, .01, 'gauges'); M.box((-5.5, 2.91, z), (.08, .06, .08), BR, 1, .01, 'gauges')
    M.tube([(-5.5, 3.5, -.1), (-5.62, 3.5, .1), (-5.62, 3.42, .42)], .02, RD, 7, 7, 'gauges'); M.lathe((-5.62, 2.72, .98), (-1, 0, 0), [(0, .17), (.03, .19), (.03, .15), (0, .15)], RD, 7, 18, name='gauges'); M.cyl((-5.45, 2.72, .98), (-5.66, 2.72, .98), .025, ST, 1, 8, name='gauges')
    # ---- from afar: plain discs' worth of wheels are left (tyres), a block between them
    if far: [M.box((5.09, 1.35, z), (1.4, 1.5, .8), BK, 11, 0, 'far') for z in (-1.05, 1.05)]; M.box((0, .95, 0), (6.6, .9, 1.3), RD, 0, 0, 'far'); M.box((-5.0, .8, 0), (3.2, .7, 1.5), RD2, 0, 0, 'far'); M.box((5.2, .6, 0), (3.0, .5, 1.3), RD, 0, 0, 'far')
    M.shift(-.80); return M   # (the buffers of engine, tender and coach touch, and the train is as long as it always was in the game)

def tender01(level=0):
    """tender 2'2' T 32: welded tank, the narrower coal space on top"""
    M = Model(level, SKIP[level]); X = lambda q: 4.35 - q   # q: how far behind the tender's front
    top, z0 = 2.97, 1.49
    M.box((X(4.2), (1.18 + top) / 2, 0), (7.4, top - 1.18, 2 * z0), BK, 11, .05, 'tank'); M.box((X(4.2), top + .012, 0), (7.46, .03, 3.02), DK, 11, .006, 'tank'); M.box((X(3.98), 1.02, 0), (7.6, .26, 2.3), RD, 0, .02, 'frame')
    for s in (-1, 1): M.box((X(3.98), 1.10, s * 1.30), (7.6, .16, .08), RD, 0, .01, 'frame')
    M.box((X(.10), 1.02, 0), (.10, .46, 2.6), RD, 0, .02, 'beam'); M.box((X(7.95), 1.02, 0), (.10, .46, 2.86), RD, 0, .02, 'beam')
    for z in (-.875, .875): M.buffer(X(8.0), -1, z, L=.65)
    M.coupling(X(7.99), -1); M.box((X(.0), .98, 0), (.3, .16, .26), DK, 3, .02, 'coupling')
    # coal space: upright below, leaning in above; open on top, coal in it
    a, b, uz, uy = X(.95), X(6.45), 1.18, 3.93
    for s in (-1, 1):
        M.plate([(b - .10, top), (a + .22, top), (a, uy), (b, uy)], s * (uz - .02), s * (uz + .02), BK, 11, 'coal'); M.box(((a + b) / 2, uy, s * uz), (a - b, .06, .07), DK, 11, .015, 'coal'); M.box(((a + b) / 2, 3.42, s * (uz + .035)), (a - b + .1, .05, .03), BK, 11, .008, 'bands')
        for k in range(7): M.box((b + .1 + (a - b - .2) * k / 6, 3.44, s * (uz + .035)), (.05, .92, .03), BK, 11, .008, 'bands')
    M.bar((a + .22, top), (a, uy), 0, .04, 2 * uz, BK, 11, .008, 'coal'); M.bar((b - .10, top), (b, uy), 0, .04, 2 * uz, BK, 11, .008, 'coal'); M.box(((a + b) / 2, top + .45, 0), (a - b, .06, 2 * uz - .06), CO, 3, 0, 'coal')
    n = (90, 40, 14, 0)[level]
    for k in range(n):
        u, v = (k * .6180339) % 1, (k * .3819 * 1.9 + .13) % 1; r = (.13 + .1 * ((k * .29) % 1)) * (1, 1.35, 2.1, 1)[level]; x = b + .3 + u * (a - b - .6); z = (v - .5) * 1.95; h = top + .50 + .38 * (1 - (abs(z) / 1.15) ** 2) * (.55 + .45 * sin(u * pi)); g = k * 1.7
        M.obox((x, h, z), V(cos(g), .3 * sin(g * 2), sin(g)) * r, V(-.3 * cos(g), 1, .2) * r * .7, V(-sin(g), .2, cos(g)) * r * .9, CO, 3, r * .35, 'lumps')
    if level > 1: M.box(((a + b) / 2, top + .60, 0), (a - b - .3, .3, 1.7), CO, 3, 0, 'heap')
    # front: shield, tool boxes, hand brake; rear: ladder, lamps, number, step, water lids
    M.box((X(.46), 2.2, 0), (.05, 1.4, 1.5), DK, 3, .01, 'inside'); M.box((X(.42), 2.0, 0), (.04, .6, .7), CO, 7, .01, 'inside')
    for s in (-1, 1):
        M.cyl((X(.30), 1.3, s * 1.2), (X(.30), 2.5, s * 1.2), .025, ST, 1, 8, name='small'); ladder(M, X(.27), s * 1.35, .55, 1.15, .40, 3); rail(M, [(X(.43), 1.5, s * (z0 + .03)), (X(.43), 2.9, s * (z0 + .03))], .016, 2, (-.08, 0, 0))
        M.box((X(.95), 1.45, s * (z0 + .006)), (.34, .44, .02), DK, 11, .006, 'small'); M.box((X(6.95), 3.12, s * .82), (.62, .24, .5), DK, 11, .03, 'valves')
        for x in (X(2.2), X(4.2), X(6.2)): M.box((x, 2.07, s * (z0 + .004)), (.05, 1.7, .012), BK, 11, .003, 'small')
        for y in (1.25, 2.90): M.rivets((X(.6), y, s * (z0)), (X(7.8), y, s * (z0)), 36, (0, 0, s), BK, 11, .010)
        lamp(M, X(7.93), 1.52, s * 1.02, -1, .125); rail(M, [(X(7.96), 1.5, s * 1.40), (X(7.96), 2.8, s * 1.40)], .016, 2, (.06, 0, 0)); M.box((X(8.10), .52, s * 1.30), (.26, .035, .26), DK, 3, .01, 'steps'); M.box((X(7.985), .775, s * 1.29), (.03, .54, .26), RD, 0, .008, 'steps')
    lamp(M, X(7.72), 3.12, 0, -1, .12); M.box((X(7.9), 1.35, 0), (.22, .3, 1.1), BK, 11, .03, 'valves'); ladder(M, X(7.97), -.62, 1.25, 3.05, .36, 7, sideways=False)
    M.box((X(7.905), 2.35, .35), (.012, .24, .74), (.05, .05, .055), 11, .003, 'plates'); M.text('01 118', (X(7.912), 2.35, .35), (0, 0, 1), (0, 1, 0), .15, GD, 1, .008) if level < 2 else None
    # bogies: plate frames with openings, boxes, coil springs, brake blocks; water scoop tank between
    ax = [X(1.17 + 1.9 * k) for k in range(4)]
    for x in ax:
        M.axle(x, .5, DK)
        for z in (-.75, .75): M.wheel(x, .5, z, RD, 0)
        for s in (-1, 1): M.box((x, .52, s * 1.0), (.30, .34, .16), RD2, 0, .03, 'bogie'); M.cyl((x, .52, s * 1.08), (x, .52, s * 1.12), .10, DK, 3, 14, name='small'); [M.lathe((x + e * .29, .44, s * .99), (0, 1, 0), [q for k in range(5) for q in ((k * .065, .07), (k * .065 + .03, .09))] + [(.33, .07)], DK, 3, 10, sharp=80, name='springs') for e in (-1, 1)]; [M.plate([(x + e * .53, .72), (x + e * .60, .72), (x + e * .62, .34), (x + e * .56, .34)], s * .70, s * .80, ST2, 1, 'brakes') for e in (-1, 1)]
    for c in ((ax[0] + ax[1]) / 2, (ax[2] + ax[3]) / 2):
        for s in (-1, 1):
            M.box((c, .82, s * .94), (2.76, .20, .045), RD, 0, .012, 'bogie'); M.bar((c - .80, .74), (c - .34, .36), s * .94, .14, .045, RD, 0, name='bogie'); M.bar((c + .80, .74), (c + .34, .36), s * .94, .14, .045, RD, 0, name='bogie'); M.box((c, .37, s * .94), (.86, .12, .045), RD, 0, .012, 'bogie'); M.box((c, .58, s * .95), (.40, .30, .08), RD2, 0, .02, 'bogie')
            for k in range(4): M.box((c, .48 + k * .055, s * 1.0), (.44, .035, .07), DK, 3, .006, 'springs')
        M.box((c, .80, 0), (.5, .22, 1.8), RD2, 0, .02, 'inside')
    M.lathe((X(3.60), .72, -.95), (0, 0, 1), [(0, 0), (.02, .14), (.06, .16), (1.84, .16), (1.88, .14), (1.9, 0)], DK, 3, 18, name='valves')
    if level == 3: M.box((X(4.0), .62, 0), (6.6, .6, 1.5), RD, 0, 0, 'far')
    return M

# ---- the green engine: Dutch NS 3700 "Jumbo", 3737 (1911). Axle distances worked out from a photo by perspective (docs/trains.md)
GR, GR2, GRD, YL, BRASS, CAP = (.27, .40, .17), (.22, .33, .14), (.17, .24, .12), (.86, .74, .34), (.86, .68, .30), (.80, .45, .28)
def lantern(M, x, y, z, e, r=.15):
    """a brass oil lamp with its little chimney and handle"""
    M.box((x, y - .01, z), (.20, 2.1 * r, 2.0 * r), BRASS, 1, .02, 'lamps'); M.lathe((x + e * .09, y, z), (e, 0, 0), [(0, r * 1.02), (.07, r * 1.08), (.09, r * 1.08), (.09, r * .92)], BRASS, 1, 20, name='lamps'); M.lathe((x + e * .175, y, z), (e, 0, 0), [(0, r * .92), (.015, r * .6), (.02, 0)], LAMP, 4, 18, name='lamps')
    M.lathe((x, y + r, z), (0, 1, 0), [(0, .07), (.05, .07), (.06, .045), (.13, .045), (.15, .06), (.17, 0)], BRASS, 1, 12, name='small'); M.tube([(x, y + r, z - .10), (x, y + r + .22, z - .09), (x, y + r + .22, z + .09), (x, y + r, z + .10)], .009, ST2, 1, 5, 'small'); M.box((x, y - r - .045, z), (.16, .06, .14), DK, 3, .01, 'small')

def loco(level=0):
    """NS 3737: a four-cylinder 4-6-0, olive green, copper and brass"""
    M = Model(level, SKIP[level]); Y, R, W, AX = 2.88, .80, .925, (2.1, 0, -2.1); far = level == 3
    # frame, beam, platform before the smokebox
    for s in (-1, 1): M.plate([(7.45, .78), (7.45, 1.36), (5.0, 1.62), (-3.9, 1.62), (-3.9, .95), (-2.9, .80), (3.2, .80), (3.9, 1.0), (6.6, 1.0), (6.9, .78)][::-1], s * .50, s * .58, DK, 3, 'frame')
    for x in (3.2, 1.05, -1.05): M.box((x, 1.2, 0), (.12, .6, 1.0), DK, 3, .015, 'inside')
    M.box((7.50, 1.05, 0), (.10, .52, 2.96), RD, 0, .02, 'beam'); M.rivets((7.555, 1.27, -1.42), (7.555, 1.27, 1.42), 18, (1, 0, 0), RD, 0, .013); M.rivets((7.555, .83, -1.42), (7.555, .83, 1.42), 18, (1, 0, 0), RD, 0, .013)
    for z in (-.875, .875): M.buffer(7.55, 1, z, y=1.05)
    M.coupling(7.55, 1, 1.05)
    if level < 1: M.text('37', (7.553, 1.14, -.30), (0, 0, -1), (0, 1, 0), .15, (.92, .90, .82), 0, .006); M.text('37', (7.553, 1.14, .30), (0, 0, -1), (0, 1, 0), .15, (.92, .90, .82), 0, .006)
    M.box((7.0, 1.36, 0), (.96, .05, 2.96), GRD, 3, .008, 'boards'); M.box((6.50, 1.545, 0), (.05, .36, 2.0), GR2, 11, .01, 'boards')
    for s in (-1, 1):
        M.cyl((7.40, 1.36, s * 1.42), (7.40, 1.98, s * 1.42), .017, DK, 3, 6, bevel=0, name='small'); lantern(M, 7.28, 1.60, s * 1.02, 1); M.bar((7.25, .80), (7.15, .16), s * .76, .14, .035, DK, 3, name='bogie')
        M.box((7.28, .48, s * 1.36), (.28, .035, .26), DK, 3, .01, 'steps'); M.box((7.16, .72, s * 1.36), (.03, .52, .24), DK, 3, .008, 'steps')
    # wheels: bogie, drivers with their cranks, coupling and connecting rods (all four cylinders on the first driving axle; the valve gear is inside)
    for x in (6.75, 4.55):
        M.axle(x, .4575, DK)
        for z in (-.75, .75): M.wheel(x, .4575, z, GRD, 10)
    for s in (-1, 1):
        M.plate([(7.1, .60), (6.75, .74), (6.0, .66), (5.3, .66), (4.55, .74), (4.2, .60), (4.2, .40), (4.9, .36), (6.4, .36), (7.1, .40)][::-1], s * .60, s * .635, DK, 3, 'bogie')
        for x in (6.75, 4.55): M.box((x, .4575, s * .88), (.27, .28, .13), GRD, 3, .03, 'bogie')
        for k in range(5): M.box((5.65, .30 + k * .028, s * .70), (1.2 - k * .2, .024, .09), DK, 3, .004, 'springs')
    for x in AX:
        M.axle(x, W, DK, .1)
        for s, a in ((1, 0), (-1, pi / 2)): e = (cos(a), sin(a)); M.wheel(x, W, s * .75, GR2, 18, (.33, a), 1.7 if x == 2.1 else 1.1); M.move(1, x, W, W); M.cyl((x + .33 * e[0], W + .33 * e[1], s * .80), (x + .33 * e[0], W + .33 * e[1], s * (1.10 if x == 2.1 else .985)), .055, ST, 1, 12, name='gear'); M.move()
    for s, t, a in ((1, 2, 0), (-1, 3, pi / 2)):
        M.move(t, .33, 0, W)
        for p, q in ((2.1, 0), (0, -2.1)): M.bar((p - .1, W), (q + .1, W), s * .905, .10, .035, ST, 1, .008, 'gear')
        for x in AX: M.cyl((x, W, s * .87), (x, W, s * .955), .105, ST, 1, 18, name='gear'); M.box((x, W + .13, s * .91), (.08, .07, .055), BRASS, 1, .01, 'small')
        M.move(); z = s * 1.08; P = (2.1 + .33 * cos(a), W + .33 * sin(a)); q = 2.1 + .33 * cos(a) + sqrt(2.15 ** 2 - (.33 * sin(a)) ** 2)
        M.move(4, a, 1, W); M.bar(P, (q, W), s * 1.05, .115, .05, ST, 1, .012, 'gear'); M.cyl((*P, s * .995), (*P, s * 1.105), .15, ST, 1, 20, name='gear'); M.cyl((q, W, s * 1.0), (q, W, s * 1.0 + s * .1), .09, ST, 1, 16, name='gear')
        M.move(5, a, 1, W); M.cyl((q, W, z), (q + 1.3, W, z), .042, ST, 1, 12, name='gear'); M.box((q, W + .02, z), (.36, .26, .17), ST2, 1, .03, 'gear'); M.cyl((q, W, z), (q, W, s * 1.19), .06, ST, 1, 12, name='gear'); M.move()
        for y in (W + .19, W - .16): M.box((4.42, y, z), (1.40, .055, .11), ST, 1, .01, 'gear')
        M.box((3.72, 1.22, s * 1.0), (.09, .80, .34), DK, 3, .02, 'gear')
        # cylinder, its chest above it, cocks
        M.lathe((5.0, W + .03, z), (1, 0, 0), [(0, 0), (0, .18), (.07, .22), (.07, .32), (.12, .34), (1.10, .34), (1.15, .32), (1.15, .25), (1.21, .2), (1.24, .08), (1.24, 0)], GR, 11, 28, name='cylinders')
        for x in (5.14, 6.06): M.lathe((x - .02, W + .03, z), (1, 0, 0), [(0, .34), (.004, .347), (.036, .347), (.04, .34)], BRASS, 1, 28, name='bands')
        M.box((5.62, 1.42, s * .98), (.96, .46, .56), GR, 11, .06, 'cylinders'); M.lathe((4.95, 1.42, s * 1.06), (1, 0, 0), [(0, 0), (.02, .12), (.08, .15), (1.26, .15), (1.32, .12), (1.34, 0)], DK, 11, 18, name='cyl')
        for x in (5.1, 6.1): M.tube([(x, .66, z), (x, .48, z), (x + .18 * (1 if x > 5.5 else -1), .42, z + s * .1)], .02, CAP, 1, 6, 'pipes')
        for x in AX: M.plate([(x - .92, 1.08), (x - 1.0, 1.08), (x - 1.08, .84), (x - 1.07, .58), (x - .97, .58), (x - .955, .84)], s * .69, s * .80, DK, 3, 'brakes')
        M.tube([(2.75, 1.70, s * .80), (3.10, .9, s * .80), (3.16, .14, s * .75)], .022, DK, 3, 6, 'pipes')
    # running board, high over the wheels: they show above it behind green splashers with a brass rim
    for s in (-1, 1):
        M.box((1.30, 1.72, s * 1.15), (10.4, .045, .62), GRD, 3, .008, 'boards'); M.box((1.30, 1.645, s * 1.445), (10.4, .13, .03), GR2, 11, .008, 'boards'); M.box((1.30, 1.645, s * 1.462), (10.3, .02, .008), YL, 0, 0, 'lines')
        for x in (2.1, 0):
            k = (18, 10, 6, 5)[level]; g = [pi * i / k for i in range(k + 1)]; o = [(x + 1.02 * cos(q), 1.74 + .50 * sin(q)) for q in g]; M.plate(o, s * .60, s * 1.02, GR, 11, 'splashers')
            for i in range(k): M.bar(o[i], o[i + 1], s * 1.03, .055, .03, BRASS, 1, .006 if level < 1 else 0, 'rims')
            if level < 1: M.box((x, 1.90, s * 1.024), (.62, .13, .012), BRASS, 1, .004, 'plates')
        M.box((-1.2, 1.74, s * .9), (.5, .01, .1), GRD, 3, 0, 'small')
        for x in (3.6, 1.05, -1.05): M.plate([(x - .02, 1.70), (x + .02, 1.70), (x + .02, 1.3), (x - .02, 1.3)], s * .58, s * 1.4, DK, 3, 'brakes')
    # boiler with brass bands, smokebox with its winged foot, the big door with a bright rim, two hinges, bar and hand wheel
    M.lathe((-2.05, Y, 0), (1, 0, 0), [(0, 0), (0, R), (6.75, R)], GR, 11, 56, name='boiler'); M.lathe((4.65, Y, 0), (1, 0, 0), [(0, R), (.02, R + .055), (1.90, R + .055), (1.96, R + .03), (1.96, 0)], BK, 11, 56, name='boiler')
    for x in (4.60, 3.30, 1.95, .60, -.75, -2.0): M.lathe((x - .03, Y, 0), (1, 0, 0), [(0, R), (.004, R + .012), (.056, R + .012), (.06, R)], BRASS, 1, 56, name='bands')
    n = (12, 8, 5, 4)[level]; M.plate([(6.60, 1.62), (6.60, 2.4), (4.7, 2.4), (4.7, 1.62)], -.62, .62, BK, 11, 'foot')
    wing = [(Y + (R + .05) * sin(q), (R + .05) * cos(q)) for q in [-.25 - (.95 * i / n) for i in range(n + 1)]] + [(1.95, .62), (1.75, .74), (1.60, .80)]
    for s in (-1, 1): M.add([V(6.60, y, s * z) for y, z in wing] + [V(6.60, y, 0) for y, z in wing], [V(1, 0, 0)] * (2 * len(wing)), [t for i in range(len(wing) - 1) for t in ((i, i + 1, len(wing) + i + 1), (i, len(wing) + i + 1, len(wing) + i))], BK, 11, 'foot')
    M.lathe((6.605, Y, 0), (1, 0, 0), [(0, .74), (.02, .735), (.035, .72), (.035, .70)], ST, 1, 48, name='door'); M.lathe((6.605, Y, 0), (1, 0, 0), [(.0, .70), (.03, .69), (.075, .45), (.09, 0)], BK, 11, 44, name='boiler')
    M.rivets((6.60, 1.80, -.55), (6.60, 1.80, .55), 9, (1, 0, 0), BK, 11, .012); [M.lathe((6.605, Y + .80 * cos(q), .80 * sin(q)), (1, 0, 0), [(0, .014), (.010, .010), (.013, 0)], BK, 11, 5, sharp=80, name='rivets') for q in [2 * pi * k / 40 for k in range(40)]]
    for y in (.24, -.24): M.obox((6.70, Y + y, -.44), V(.014, 0, 0), V(0, .035, 0), V(0, 0, .28), ST, 1, .01, 'small'); M.cyl((6.66, Y + y - .07, -.76), (6.66, Y + y + .07, -.76), .03, ST, 1, 10, name='small')
    M.cyl((6.74, Y + .16, -.52), (6.74, Y + .16, .52), .016, ST, 1, 8, name='handrail'); M.lathe((6.70, Y, 0), (1, 0, 0), [(0, .045), (.08, .04), (.08, 0)], ST, 1, 12, name='small'); M.lathe((6.76, Y, 0), (1, 0, 0), [(0, .10), (.02, .12), (.03, .10), (.02, .085), (0, .10)], ST, 1, 20, name='small'); M.bar((6.80, Y), (6.80, Y - .27), 0, .03, .025, ST, 1, .006, 'small')
    for k in range(4): q = pi * k / 4; M.obox((6.775, Y, 0), V(.006, 0, 0), V(0, cos(q), sin(q)) * .10, V(0, -sin(q), cos(q)) * .01, ST, 1, 0, 'small')
    M.box((6.45, 3.74, 0), (.16, .10, .16), DK, 3, .01, 'small'); lantern(M, 6.50, 3.93, .0, 1)
    # chimney with its copper cap, brass dome, safety valves on the firebox, whistle
    M.lathe((5.65, Y, 0), (0, 1, 0), [(.80, .50), (.86, .38), (.93, .29), (1.02, .255), (1.40, .235), (1.41, .235)], BK, 11, 32, name='chimney'); M.lathe((5.65, Y, 0), (0, 1, 0), [(1.40, .24), (1.46, .245), (1.53, .28), (1.59, .345), (1.625, .36), (1.64, .345), (1.64, .23), (1.2, .21)], CAP, 1, 32, name='chimney'); M.lathe((5.65, 4.1, 0), (0, 1, 0), [(0, 0), (0, .22)], CO, 3, 16, name='inside')
    M.lathe((2.75, Y, 0), (0, 1, 0), [(.70, .52), (.80, .43), (.88, .385), (1.18, .375), (1.27, .35), (1.34, .28), (1.38, .17), (1.39, 0)], BRASS, 1, 32, name='domes')
    M.lathe((-.35, Y, 0), (0, 1, 0), [(.72, .34), (.82, .29), (.98, .28), (.99, .31), (1.02, .31), (1.03, .0)], GR, 11, 24, name='domes'); [M.lathe((-.35 + a, Y + 1.0, b), (0, 1, 0), [(0, .055), (.10, .055), (.12, .035), (.20, .035), (.21, 0)], BRASS, 1, 12, name='valves') for a, b in ((-.10, 0), (.10, 0))]
    M.tube([(-1.75, 3.62, .30), (-1.75, 3.86, .30)], .025, CAP, 1, 8, 'valves'); M.lathe((-1.75, 3.84, .30), (0, 1, 0), [(0, 0), (0, .045), (.04, .05), (.05, .02), (.07, .02), (.075, .05), (.19, .045), (.22, 0)], BRASS, 1, 14, name='valves')
    # copper pipes, handrails; left the feed heater, right the two air pumps
    for s in (-1, 1):
        rail(M, [(6.3, 3.28, s * .87), (-1.9, 3.28, s * .87)], .018, 9, (0, -.03, -s * .13), BRASS); M.box((1.75, 3.24, s * .76), (.16, .20, .14), CAP, 1, .03, 'valves')
        M.tube([(1.75, 3.24, s * .84), (1.75, 2.95, s * .98), (1.35, 2.72, s * .98), (1.35, 2.45, s * .94), (1.0, 2.35, s * .94), (-.95, 2.35, s * .94), (-.95, 1.76, s * .98)], .032, CAP, 1, 9, 'pipes')
        M.tube([(5.2, 3.18, s * .82), (3.4, 3.12, s * .86), (-1.95, 3.12, s * .86)], .02, CAP, 1, 7, 'pipes')
        for y in (2.38, 2.54, 2.70): M.lathe((-1.4, y, s * .78), (0, 0, s), [(0, .05), (.03, .05), (.035, .03), (.05, .028), (.05, 0)], BRASS, 1, 12, name='small')
    M.lathe((2.35, 2.36, -1.10), (1, 0, 0), [(0, 0), (.03, .10), (.06, .16), (.06, .19), (.10, .19), (.10, .17), (1.40, .17), (1.40, .19), (1.44, .19), (1.44, .16), (1.47, .10), (1.5, 0)], BK, 11, 24, name='pans'); M.box((3.0, 2.0, -1.08), (.9, .5, .10), DK, 3, .02, 'pans')
    M.tube([(2.32, 2.36, -1.10), (2.18, 2.40, -1.06), (2.18, 2.9, -.98), (2.6, 3.1, -.88)], .035, CAP, 1, 9, 'pipes'); M.tube([(3.88, 2.36, -1.10), (4.05, 2.3, -1.08), (4.05, 1.76, -1.0)], .035, CAP, 1, 9, 'pipes')
    for x, r in ((-1.45, .15), (-1.12, .12)):
        M.lathe((x, 1.76, 1.22), (0, 1, 0), [(0, 0), (0, r), (.02, r + .02), (.36, r + .02), (.38, r * .5), (.50, r * .5), (.52, r + .02), (.92, r + .02), (.95, r), (1.0, r * .5), (1.02, 0)], GR, 11, 18, name='pans'); [M.lathe((x, 1.76 + y, 1.22), (0, 1, 0), [(0, r + .02), (.004, r + .03), (.026, r + .03), (.03, r + .02)], BRASS, 1, 18, name='bands') for y in (.04, .30, .56, .86)]
    M.tube([(-1.45, 2.80, 1.22), (-1.45, 2.86, 1.12), (-1.45, 2.86, .78)], .03, CAP, 1, 8, 'pipes'); M.box((-1.3, 2.2, 1.02), (.6, .8, .08), DK, 3, .02, 'pans')
    # firebox between the wheels, ash pan
    M.box((-1.55, 1.85, 0), (2.9, 1.5, 1.14), GR2, 11, .05, 'foot'); M.box((-2.0, .85, 0), (1.5, .6, .96), DK, 3, .02, 'pans')
    # ---- cab: round-topped side windows, an arched roof that comes forward and far back over the tender
    x0, x1, cz, y0, ey, top = -2.10, -3.55, 1.42, 1.66, 3.46, 3.98; roof = lambda z: top - (top - ey) * (abs(z) / 1.46) ** 2; n = (14, 8, 6, 6)[level]
    for s in (-1, 1):
        if level > 1: M.box(((x0 + x1) / 2, (y0 + ey) / 2, s * cz), (x0 - x1, ey - y0, .04), GR, 11, 0, 'cab'); [M.box((x, 3.0, s * (cz + .022)), (.42, .66, .012), (.3, .36, .38), 11, 0, 'glass') for x in (-2.48, -3.08)]
        else:
            for a, b, c, d in ((x0, x1, y0, 2.66), (x0, -2.27, 2.66, 3.34), (-2.69, -2.87, 2.66, 3.34), (-3.29, x1, 2.66, 3.34), (x0, x1, 3.34, ey)):
                for z, w, m, name in ((cz, cz + .02, GR, 11), (cz - .02, cz, LIN, 3)): M.plate([(b, c), (a, c), (a, d), (b, d)], s * z, s * w, m, name, 'cab')
            for a, b in ((-2.27, -2.69), (-2.87, -3.29)):
                c, h = (a + b) / 2, (a - b) / 2; k = 8 if level < 1 else 4; arc = [(c + h * cos(pi * i / k), 3.13 + .21 * sin(pi * i / k)) for i in range(k + 1)]
                for e, f in ((a, 0), (b, 1)):   # the corners above the arch
                    half = arc[:k // 2 + 1] if not f else arc[k // 2:][::-1]
                    for i in range(len(half) - 1): [M.plate([half[i], half[i + 1], (half[i + 1][0], 3.34), (half[i][0], 3.34)], s * z, s * w, m, q, 'cab') for z, w, m, q in ((cz, cz + .02, GR, 11), (cz - .02, cz, LIN, 3))]
                M.box((c, 3.0, s * cz), (2 * h, .67, .01), GLASS, 13, 0, 'glass')
                if level < 1: rim = [(a, 2.67), (a, 3.13), *arc[1:-1], (b, 3.13), (b, 2.67)]; [M.bar(p, q, s * (cz + .025), .035, .014, BRASS, 1, .003, 'glassbars') for p, q in zip(rim, rim[1:] + rim[:1])]
        # yellow lining, number, handrail, steps
        for a, b, c, d in ((-2.2, -3.45, 1.80, 1.82), (-2.2, -3.45, 2.52, 2.54), (-2.2, -2.22, 1.80, 2.54), (-3.43, -3.45, 1.80, 2.54)): M.box(((a + b) / 2, (c + d) / 2, s * (cz + .0235)), (a - b, d - c, .007), YL, 0, 0, 'lines')
        M.lathe((-2.83, 2.17, s * (cz + .02)), (0, 0, s), [(0, .20), (.012, .19), (.014, 0)], BRASS, 1, 24, name='plates')
        if level < 1: M.text('3737', (-2.83, 2.17, s * (cz + .034)), (s, 0, 0), (0, 1, 0), .11, DK, 3, .006)
        rail(M, [(x1 - .05, 1.8, s * (cz + .02)), (x1 - .05, 2.9, s * (cz + .02))], .017, 2, (.07, 0, 0), BRASS); ladder(M, -3.32, s * 1.32, .46, 1.62, .42, 3)
        if level < 2:   # the wall beside the boiler with its look-out window (no glass: the driver sees better)
            for a, b, c, d in ((.50, 1.40, y0, 2.86), (.50, .96, 2.86, 3.38), (1.32, 1.40, 2.86, 3.38)): M.box((x0 - .01, (c + d) / 2, s * (a + b) / 2), (.02, d - c, b - a), GR, 11, 0, 'cab'); M.box((x0 - .03, (c + d) / 2, s * (a + b) / 2), (.02, d - c, b - a), LIN, 3, 0, 'cab')
        M.box((-2.9, 2.42, s * 1.05), (.40, .08, .38), WD, 7, .02, 'inside'); M.box((-2.9, 2.05, s * 1.12), (.08, .7, .10), DK, 7, .01, 'inside')
    if level < 2:
        zz = [-1.40 + 2.80 * i / n for i in range(n + 1)]
        for x, e, c, m in ((x0, 1, GR, 11), (x0 - .046, -1, LIN, 3)): M.add([p for z in zz for p in (V(x, 3.36, z), V(x, roof(z), z))], [V(e, 0, 0)] * (2 * n + 2), [t for i in range(n) for t in ((2 * i, 2 * i + 1, 2 * i + 3), (2 * i, 2 * i + 3, 2 * i + 2))], c, m, 'cab')
    else: M.box((x0 - .02, 2.7, 0), (.04, 2.0, 2.8), GR, 11, 0, 'cab')
    r0, r1 = -1.92, -4.35; zs = [-1.50 + 3.0 * i / n for i in range(n + 1)]; M.loft([[(x, roof(z) + .03, z) for z in zs] for x in (r0, r1)], (.20, .21, .20), 3, 1, 'roof'); M.loft([[(x, roof(z) - .01, z) for z in zs] for x in (r0, r1)], LIN, 3, -1, 'roof')
    for x, e in ((r0, 1), (r1, -1)): M.add([V(x, roof(z) + d, z) for z in zs for d in (-.01, .03)], [V(e, 0, 0)] * (2 * n + 2), [t for i in range(n) for t in ((2 * i, 2 * i + 1, 2 * i + 3), (2 * i, 2 * i + 3, 2 * i + 2))], DK, 3, 'roof')
    M.box((-2.85, 4.02, 0), (.8, .07, .6), (.20, .21, .20), 3, .02, 'valves'); M.box((-3.0, 1.68, 0), (1.9, .05, 2.76), WD, 7, 0, 'floor')
    M.lathe((-2.12, Y - .1, 0), (-1, 0, 0), [(0, .78), (.14, .76), (.18, .7), (.19, 0)], DK, 7, 30, name='inside'); M.box((-2.33, 2.30, 0), (.05, .32, .44), (1, .45, .12), 4, .01, 'inside')
    for y, z in ((3.50, -.24), (3.50, 0), (3.50, .24)): M.lathe((-2.17, y, z), (-1, 0, 0), [(0, .09), (.05, .09), (.055, .075)], BRASS, 1, 16, name='gauges'); M.lathe((-2.215, y, z), (-1, 0, 0), [(0, .075), (.004, 0)], (.92, .90, .82), 7, 16, name='gauges')
    for z in (-.28, .28): M.cyl((-2.38, 2.75, z), (-2.38, 3.08, z), .02, GLASS, 7, 8, name='gauges'); M.box((-2.36, 3.11, z), (.08, .06, .08), BRASS, 1, .01, 'gauges'); M.box((-2.36, 2.72, z), (.08, .06, .08), BRASS, 1, .01, 'gauges')
    M.tube([(-2.34, 3.22, -.1), (-2.46, 3.22, .1), (-2.46, 3.14, .40)], .02, RD, 7, 7, 'gauges')
    if far: [M.box((5.62, 1.1, z), (1.2, 1.1, .7), GR, 11, 0, 'far') for z in (-1.05, 1.05)]; M.box((1.2, 1.0, 0), (8.6, .9, 1.2), DK, 3, 0, 'far')
    M.shift(-2.17); return M

def tender(level=0):
    """its tender: three axles, a high tank, the coal walls sweeping down at both ends"""
    M = Model(level, SKIP[level]); D = 8.3 - 2.17; X = lambda q: q + D; z0, top = 1.42, 2.78; f, r = -4.05, -9.55   # (q: from the engine's middle driving axle, as in the photo)
    M.box((X((f + r) / 2), (1.32 + top) / 2, 0), (f - r - .1, top - 1.32, 2 * z0), GR, 11, .05, 'tank'); M.box((X((f + r) / 2), 1.24, 0), (f - r, .14, 2.9), GRD, 3, .015, 'boards'); M.box((X((f + r) / 2), top + .012, 0), (f - r - .06, .03, 2.9), GRD, 11, .006, 'tank')
    M.box((X(r - .02), 1.05, 0), (.10, .50, 2.86), RD, 0, .02, 'beam'); M.box((X(f + .02), 1.05, 0), (.10, .44, 2.5), DK, 3, .02, 'beam'); M.box((X(f + .15), 1.0, 0), (.4, .14, .22), DK, 3, .02, 'coupling')
    for z in (-.875, .875): M.buffer(X(r - .07), -1, z, y=1.05)
    M.coupling(X(r - .07), -1, 1.05)
    # coal walls, swept at both ends
    k = (6, 4, 2, 1)[level]; end = lambda x, e: [(x + e * .62 * (1 - i / k) , top + .52 * sin(pi / 2 * i / k)) for i in range(k + 1)]
    for s in (-1, 1): M.plate([(X(f - .10), top)] + end(X(f - .72), 1)[1:] + end(X(r + 1.35), -1)[::-1], s * (z0 - .05), s * (z0 - .01), GR, 11, 'coal'); M.box((X((f + r) / 2 + .32), top + .52, s * (z0 - .03)), (f - r - 2.07, .045, .07), BRASS, 1, .012, 'bands')
    a, b = X(f - .75), X(r + 1.4); M.box((b - .04, top + .26, 0), (.05, .52, 2 * z0 - .10), GR, 11, .01, 'coal'); M.box(((a + b) / 2, top + .10, 0), (a - b, .16, 2 * z0 - .12), CO, 3, 0, 'coal')
    n = (80, 36, 14, 0)[level]
    for i in range(n):
        u, v = (i * .6180339) % 1, (i * .3819 * 1.9 + .13) % 1; q = (.12 + .1 * ((i * .29) % 1)) * (1, 1.35, 2.1, 1)[level]; x = b + .25 + u * (a - b - .5); z = (v - .5) * 2.35; h = top + .18 + .42 * (1 - (abs(z) / 1.3) ** 2) * (.5 + .5 * sin(u * pi)); g = i * 1.7
        M.obox((x, h, z), V(cos(g), .3 * sin(g * 2), sin(g)) * q, V(-.3 * cos(g), 1, .2) * q * .7, V(-sin(g), .2, cos(g)) * q * .9, CO, 3, q * .35, 'lumps')
    if level > 1: M.box(((a + b) / 2, top + .28, 0), (a - b - .3, .3, 2.0), CO, 3, 0, 'heap')
    for s in (-1, 1):   # lining, plate, rivets, rails, steps, lamps
        w = s * (z0 + .0035)
        for p, q, c, d in ((-4.35, -9.25, 1.50, 1.52), (-4.35, -9.25, 2.60, 2.62), (-4.35, -4.37, 1.50, 2.62), (-9.23, -9.25, 1.50, 2.62)): M.box((X((p + q) / 2), (c + d) / 2, w), (p - q, d - c, .007), YL, 0, 0, 'lines')
        for y in (1.40, 2.71): M.rivets((X(-4.2), y, s * z0), (X(-9.4), y, s * z0), 34, (0, 0, s), GR, 11, .010)
        rail(M, [(X(f + .02), 1.45, s * 1.40), (X(f + .02), 2.7, s * 1.40)], .017, 2, (-.08, 0, 0), BRASS); rail(M, [(X(r - .02), 1.45, s * 1.34), (X(r - .02), 2.6, s * 1.34)], .017, 2, (.08, 0, 0), BRASS); ladder(M, X(f - .32), s * 1.36, .46, 1.18, .42, 2); ladder(M, X(r + .25), s * 1.36, .46, 1.18, .36, 2)
        lantern(M, X(r - .02), 1.52, s * 1.0, -1, .13); M.box((X(-6.8), .98, s * 1.16), (5.2, .40, .05), DK, 3, .01, 'frame'); M.box((X(r + .5), top + .11, s * .8), (.5, .2, .46), DK, 11, .03, 'valves')
    M.lathe((X(r + .75), top, 0), (0, 1, 0), [(0, .28), (.16, .28), (.18, .25), (.20, 0)], DK, 11, 22, name='valves'); M.cyl((X(f - .1), 1.35, 1.15), (X(f - .1), 2.45, 1.15), .025, ST, 1, 8, name='small'); M.box((X(f - .02), 2.05, 0), (.04, .7, .8), DK, 7, .01, 'inside')
    if level < 1: M.text('3737', (X(r + .045), 2.15, 0), (0, 0, 1), (0, 1, 0), .16, YL, 0, .008)
    for x in (X(-4.95), X(-6.85), X(-8.72)):
        M.axle(x, .61, DK, .08, 1.0)
        for z in (-.75, .75): M.wheel(x, .61, z, GR2, 12)
        for s in (-1, 1):
            M.box((x, .62, s * 1.20), (.32, .36, .16), GRD, 3, .03, 'bogie'); M.cyl((x, .62, s * 1.28), (x, .62, s * 1.31), .10, BRASS, 1, 14, name='small'); [M.plate([(x + e * .20, .80), (x + e * .42, .80), (x + e * .28, .34), (x + e * .20, .34)][::e], s * 1.14, s * 1.18, DK, 3, 'bogie') for e in (-1, 1)]
            for i in range(6): M.box((x, .84 + i * .028, s * 1.25), (1.15 - i * .16, .024, .09), DK, 3, .004, 'springs')
            M.plate([(x - .66, .84), (x - .74, .84), (x - .76, .46), (x - .68, .46)], s * .70, s * .80, DK, 3, 'brakes')
    if level == 3: M.box((X(-6.8), .75, 0), (5.2, .7, 1.4), DK, 3, 0, 'far')
    return M

# ---- wooden coaches on bogies, 15 m as our platforms ask: no real one is that long, so sizes per part are the usual ones (body 2.84 wide, wheels 1.0, roof 3.9)
SEAT, VELVET, BLIND = (.52, .16, .15), (.55, .10, .16), (.86, .80, .64)
def coach(c1, c2, no, royal=False):
    def make(level=0):
        """balconies at both ends, eight bays with two arched windows each (the people behind them: web_veh.gdshaderinc knows the bays), a clerestory roof"""
        M = Model(level, SKIP[level]); L, zo, zi, gold = 6.75, 1.42, 1.38, (.90, .72, .34); low = level > 1; dark = tuple(q * .78 for q in c1); roofc = (.38, .37, .36)
        bays = [-6.1 + 1.74 * w for w in range(8)]
        # underframe: solebars, headstocks, truss rods over queen posts with their turnbuckles, brake cylinder, battery boxes, gas holder
        for s in (-1, 1):
            M.box((0, 1.02, s * 1.22), (14.5, .24, .08), DK, 3, .012, 'frame')
            for a, b in (((-4.0, .92), (-1.7, .42)), ((-1.7, .42), (1.7, .42)), ((1.7, .42), (4.0, .92))): M.tube([(*a, s * .95), (*b, s * .95)], .022, DK, 3, 6, 'pipes')
            for x in (-1.7, 1.7): M.box((x, .68, s * .95), (.07, .52, .07), DK, 3, .01, 'brakes')
            M.cyl((-.12, .42, s * .95), (.12, .42, s * .95), .045, DK, 3, 8, name='small')
        M.box((0, 1.06, 0), (14.4, .14, .5), DK, 3, .01, 'frame'); M.box((1.0, .74, -.72), (1.2, .40, .42), DK, 3, .02, 'pans'); M.lathe((-2.0, .76, .70), (1, 0, 0), [(0, 0), (.03, .15), (.08, .19), (2.3, .19), (2.35, .15), (2.38, 0)], DK, 3, 16, name='pans'); M.lathe((2.2, .78, 0), (1, 0, 0), [(0, 0), (0, .16), (.42, .16), (.44, .05), (.8, .03), (.8, 0)], DK, 3, 12, name='valves')
        for e in (-1, 1):
            M.box((e * 7.24, 1.05, 0), (.10, .30, 2.6), DK, 3, .015, 'beam'); M.coupling(e * 7.28, e, 1.03)
            for z in (-.875, .875): M.buffer(e * 7.29, e, z, y=1.05, L=.56)
        # bogies: axles 2.1 apart, plate frames with leaf springs over the boxes, a bolster on coil springs, brake blocks
        for bx in (-4.9, 4.9):
            M.box((bx, .72, 0), (.44, .24, 1.9), DK, 3, .02, 'bogie')
            for s in (-1, 1):
                M.box((bx, .74, s * .96), (2.9, .15, .05), DK, 3, .01, 'bogie'); M.bar((bx - .60, .68), (bx - .28, .38), s * .96, .10, .05, DK, 3, name='brakes'); M.bar((bx + .60, .68), (bx + .28, .38), s * .96, .10, .05, DK, 3, name='brakes'); M.box((bx, .37, s * .96), (.62, .09, .05), DK, 3, .01, 'brakes')
                for d in (-.13, .13) if level < 1 else (): M.lathe((bx + d, .42, s * 1.02), (0, 1, 0), [q for k in range(4) for q in ((k * .06, .045), (k * .06 + .03, .062))], DK, 3, 8, sharp=80, name='springs')
            for d in (-1.05, 1.05):
                x = bx + d; M.axle(x, .5, DK, .07, .95)
                for z in (-.75, .75): M.wheel(x, .5, z, (.24, .20, .18), lite=True)
                for s in (-1, 1):
                    M.box((x, .52, s * .98), (.27, .30, .14), DK, 3, .02, 'bogie'); M.cyl((x, .52, s * 1.05), (x, .52, s * 1.08), .085, ST2, 1, 12, name='small')
                    for k in range(4) if level < 1 else (1,): M.box((x, .84 + k * .026, s * 1.0), (.84 - k * .17, .022, .08), DK, 3, 0, 'springs')
                    M.box((x + (.56 if d < 0 else -.56), .52, s * .75), (.07, .30, .12), DK, 3, .01, 'brakes')
        # ---- body: floor, sides of tongue-and-groove boards below the waist, a light window band with real openings, the board above
        M.box((0, 1.16, 0), (13.44, .06, 2.7), WD, 7, 0, 'floor')
        for s in (-1, 1):
            z = s * (zo + zi) / 2; t = zo - zi
            M.box((0, 1.655, z), (13.5, .93, t), c1, 11, 0, 'side'); M.box((0, 3.13, z), (13.5, .34, t), c1, 11, 0, 'side')
            if low: M.box((0, 2.54, z), (13.5, .84, t), c2, 11, 0, 'side'); [M.face((x + d, 2.54, s * (zo + .012)), .52 if level == 2 else 1.14, .72, s, GLASS, 2, 'windows') for x in bays for d in ((-.31, .31) if level == 2 else (0,))]   # glass, so they light up at night from afar as well
            else:
                edge = [-6.75] + [q for x in bays for q in (x - .57, x - .05, x + .05, x + .57)] + [6.75]; k = 4
                for a, b in zip(edge[::2], edge[1::2]): M.box(((a + b) / 2, 2.54, z), (b - a, .84, t), c2, 11, 0, 'side')
                for a, b in zip(edge[1::2], edge[2::2]):
                    c, h = (a + b) / 2, (b - a) / 2; M.box((c, 2.145, z), (2 * h, .05, t), c2, 11, 0, 'side'); arc = [(c - h * cos(pi * i / k), 2.76 + .16 * sin(pi * i / k)) for i in range(k + 1)]
                    for p, q in zip(arc, arc[1:]): M.plate([p, q, (q[0], 2.96), (p[0], 2.96)], s * zi, s * zo, c2, 11, 'side')
                    M.box((c, 2.545, s * 1.389), (2 * h, .75, .012), GLASS, 2, 0, 'glass')
                    if level < 1:
                        rim = [(a, 2.17), *arc, (b, 2.17)]; out = [(c + (x - c) * 1.075, 2.55 + (y - 2.55) * 1.09) for x, y in rim]; m = len(rim)   # a flat ribbon round the window
                        M.add([V(x, y, s * (zo + .005)) for x, y in rim + out], [V(0, 0, s)] * (2 * m), [q for i in range(m) for q in ((i, (i + 1) % m, m + (i + 1) % m), (i, m + (i + 1) % m, m + i))], gold if royal else WD, 1 if royal else 11, 'glassbars')
                        for g, o in ((a + .05, 1), (b - .05, -1)): M.box((g + o * .01, 2.55, s * 1.355), (.10, .72, .02), VELVET if royal else BLIND, 7, 0, 'inside')
            M.box((0, 1.60, s * (zi - .012)), (13.4, .92, .02), WD, 7, 0, 'panels'); M.box((0, 3.12, s * (zi - .012)), (13.4, .30, .02), (.88, .84, .74), 7, 0, 'panels')
            # waist rail, cornice, boards, gold lines, a panel to every bay, number and class
            M.box((0, 2.12, s * (zo + .014)), (13.52, .05, .028), dark, 11, .008, 'bands'); M.box((0, 2.975, s * (zo + .012)), (13.52, .035, .024), dark, 11, .006, 'bands'); M.box((0, 1.215, s * (zo + .010)), (13.52, .05, .02), dark, 11, .006, 'bands')
            for k in range(94): M.face((-6.70 + k * .1441, 1.64, s * (zo + .004)), .016, .78, s, dark, 11, 'lines')
            for y in (2.085, 1.255): M.face((0, y, s * (zo + .008)), 13.4, .014, s, gold, 1, 'lines')
            if royal: M.box((0, 3.04, s * (zo + .004)), (13.4, .02, .008), gold, 1, 0, 'lines'); M.box((0, 3.25, s * (zo + .004)), (13.4, .02, .008), gold, 1, 0, 'lines')
            for x in bays[:-1]: M.box((x + .87, 2.54, s * (zo + .008)), (.045, .80, .016), gold if royal else dark, 1 if royal else 11, 0, 'bands')
            if level < 1:
                for x, q in ((-4.36, no), (4.36, no), (0, '1' if royal else '2')): M.box((x, 1.70, s * (zo + .008)), (.62 if len(q) > 1 else .34, .30, .016), dark, 11, .004, 'plates'); M.text(q, (x, 1.70, s * (zo + .016)), (s, 0, 0), (0, 1, 0), .17, gold, 1, .006, 0)
            if royal:   # a crown between the middle bays
                for x in (-2.62, 2.62): M.lathe((x, 1.68, s * (zo + .002)), (0, 0, s), [(0, .27), (.012, .26), (.014, .235), (.008, .23), (.008, 0)], gold, 1, 26, name='plates'); M.box((x, 1.60, s * (zo + .02)), (.24, .05, .02), gold, 1, .006, 'small'); [M.obox((x + d, 1.69, s * (zo + .02)), V(.028, 0, 0) + V(0, d * .3, 0), V(-d * .25, .075, 0), V(0, 0, .008), gold, 1, .004, 'small') for d in (-.09, 0, .09)]; [M.lathe((x + d * 1.25, 1.785, s * (zo + .012)), (0, 0, s), [(0, .024), (.012, .018), (.018, 0)], gold, 1, 8, name='small') for d in (-.09, 0, .09)]
        # ends with a door, balconies with railings, steps, posts, brake wheel
        for e in (-1, 1):
            X = e * 6.77
            for a, b in ((-1.42, -.40), (.40, 1.42)): M.box((X, 2.24, (a + b) / 2), (.04, 2.12, b - a), c1, 11, 0, 'side'); M.box((e * 6.735, 2.24, (a + b) / 2), (.02, 2.12, b - a - .04), WD, 7, 0, 'panels')
            M.box((X, 3.2, 0), (.04, .2, .8), c1, 11, 0, 'side')
            if low: M.box((X, 2.15, 0), (.04, 1.95, .8), WD, 11, 0, 'side')
            else:
                for y, h in ((1.60, .84), (3.02, .16)): M.box((X - e * .008, y, 0), (.035, h, .76), WD, 11, .006, 'side')
                for z in (-.31, .31): M.box((X - e * .008, 2.48, z), (.035, .92, .14), WD, 11, .006, 'side')
                M.box((X, 2.48, 0), (.01, .92, .48), GLASS, 2, 0, 'glass'); M.lathe((X + e * .012, 2.02, .31), (e, 0, 0), [(0, .02), (.03, .02), (.035, .032), (.06, .032), (.065, 0)], BR, 1, 10, name='small'); M.box((X + e * .015, 1.60, 0), (.012, .56, .50), dark, 11, .005, 'plates')
                for z in (-.95, .95): M.box((X + e * .024, 2.54, z), (.008, .60, .56), dark, 11, 0, 'plates')
            M.box((e * 7.02, 1.16, 0), (.56, .06, 2.70), (.36, .28, .20), 3, .008, 'boards')
            for s in (-1, 1):
                M.tube([(e * 7.24, 1.18, s * 1.30), (e * 7.24, 3.28, s * 1.30)], .026, DK, 3, 7, 'posts'); M.tube([(e * 7.24, 1.98, s * 1.30), (e * 7.24, 2.04, s * 1.16), (e * 7.24, 2.04, s * .46), (e * 7.24, 1.98, s * .40), (e * 7.24, 1.18, s * .40)], .020, DK, 3, 6, 'posts')
                for k in range(6): M.tube([(e * 7.24, 1.19, s * (.54 + k * .13)), (e * 7.24, 2.03, s * (.54 + k * .13))], .009, gold if royal else DK, 1 if royal else 3, 4, 'handrail')
                for y, w, q in ((.84, 0, .30), (.48, .06, .30)): M.box((e * 7.02, y, s * (1.36 + w)), (.46, .035, q), (.36, .28, .20), 3, .008, 'boards')
                for d in (-.22, .22): M.box((e * 7.02 + d, .80, s * 1.30), (.03, .68, .04), DK, 3, 0, 'steps')
                rail(M, [(e * 6.82, 1.5, s * 1.46), (e * 6.82, 2.5, s * 1.46)], .014, 2, (0, 0, -s * .05), BR)
            M.tube([(e * 7.16, 1.18, -.80), (e * 7.16, 2.12, -.80)], .016, DK, 3, 6, 'small'); M.lathe((e * 7.16, 2.12, -.80), (0, 1, 0), [(0, .13), (.02, .15), (.03, .13), (.01, .12), (0, .13)], ST, 1, 16, name='small'); M.lathe((e * 6.80, 2.98, .62), (e, 0, 0), [(0, 0), (0, .05), (.06, .07), (.14, .06), (.15, 0)], LAMP, 4, 12, name='lamps')
        # ---- roof: a low curve to the clerestory with its small windows, the top bending down over the balconies
        n = (6, 4, 2, 1)[level]; end = 7.42; q = [i / n for i in range(n + 1)]
        for s in (-1, 1):
            arc = [(3.30 + .27 * sin(t * pi / 2), s * (1.50 - .86 * t)) for t in q]
            M.loft([[(x, y, z) for y, z in arc] for x in (-end, end)], roofc, 3, s, 'roof'); M.loft([[(x, y - .05, z) for y, z in arc] for x in (-end, end)], BLIND, 7, -s, 'roof'); M.box((0, 3.285, s * 1.49), (2 * end, .05, .03), dark, 11, .006, 'roof')
            for e in (-1, 1): M.add([V(e * end, y - d, z) for y, z in arc for d in (0, .05)], [V(e, 0, 0)] * (2 * n + 2), [t for i in range(n) for t in ((2 * i, 2 * i + 1, 2 * i + 3), (2 * i, 2 * i + 3, 2 * i + 2))], dark, 11, 'roof')
            M.box((0, 3.70, s * .64), (12.7, .24, .03), c1, 11, 0, 'clear')
            for x in [-5.67 + k * .81 for k in range(15)]:
                M.box((x, 3.71, s * .662), (.52, .13, .008), GLASS if level < 2 else (.26, .30, .32), 2 if level < 2 else 11, 0, 'glass')
                if level < 2: M.face((x, 3.71, s * .660), .58, .19, s, gold if royal else c2, 11, 'glassbars')
        def top(x, z): u = max(0, abs(x) - 6.1) / (end - 6.1); return 3.82 + .10 * (1 - (z / .78) ** 2) - (.40 * u ** 1.8 if u > 0 else 0) * (1 - .0 * abs(z))
        xs = [-end + (end - 6.1) * i / n for i in range(n + 1)]; xs = xs + [-x for x in xs[::-1]]; zs = [-.78 + 1.56 * i / (2 * n) for i in range(2 * n + 1)]
        M.loft([[(x, top(x, z), z) for z in zs] for x in xs], roofc, 3, 1, 'roof'); M.loft([[(x, top(x, z) - .04, z) for z in zs] for x in xs], BLIND, 7, -1, 'roof')
        for s in (-1, 1): M.loft([[(x, top(x, .78) - d, s * .78) for d in (0, .04)] for x in xs], dark, 11, s, 'roof')
        for e in (-1, 1): M.box((e * 6.36, 3.68, 0), (.03, .26, 1.26), c1, 11, 0, 'clear')
        for x in (-4.5, -1.5, 1.5, 4.5): M.lathe((x, 3.90, 0), (0, 1, 0), [(0, .07), (.07, .06), (.07, .14), (.10, .15), (.15, 0)], DK, 3, 10, name='valves')
        for x in [b + .87 for b in bays[:-1]]:
            for s in (-1, 1): M.lathe((x - .16, 3.52, s * 1.0), (1, 0, 0), [(0, 0), (0, .05), (.32, .05), (.32, 0)], roofc, 3, 6, name='small')
        # ---- inside: benches back to back, a walkway, racks, hanging lamps
        for x in bays:
            for s in (-1, 1):
                for f in (-1, 1):
                    M.box((x + f * .60, 1.60, s * .88), (.46, .12, .92), VELVET if royal else SEAT, 7, .02 if level < 1 else 0, 'seats'); M.box((x + f * .84, 2.0, s * .88), (.08, .86, .92), VELVET if royal else SEAT, 7, 0, 'seats'); M.box((x + f * .62, 1.36, s * .88), (.38, .36, .86), WD, 7, 0, 'panels')
        for s in (-1, 1): M.box((0, 2.98, s * 1.18), (13.0, .025, .30), (.72, .62, .38), 7, 0, 'panels')
        for x in (-5.2, -1.74, 1.74, 5.2): M.cyl((x, 3.36, 0), (x, 3.72, 0), .012, BR, 1, 5, bevel=0, name='small'); M.lathe((x, 3.16, 0), (0, 1, 0), [(0, 0), (.02, .09), (.10, .13), (.18, .09), (.20, 0)], LAMP, 4, 12, name='lights')
        return M
    return make


# ---- goods wagons on two axles: 10.1 m over buffers, as our couplings ask (the A2 had 9.6). What they carry is part of the model and follows how full they are (moves 12, 13)
BROWN, GREY = (.47, .22, .15), (.36, .37, .37)
def under(M, ax, frame=DK):
    """what all wagons stand on: solebars, headstocks, buffers, axles in W-irons under leaf springs, brake blocks and their rods"""
    for s in (-1, 1):
        M.box((0, 1.06, s * 1.02), (8.84, .24, .08), frame, 3, .012, 'frame'); M.box((0, .945, s * .99), (8.84, .02, .15), frame, 3, 0, 'bands')
        for x in (-ax, ax):
            for d in (-1, 1):
                M.bar((x + d * .52, .95), (x + d * .17, .34), s * 1.03, .09, .035, frame, 3, name='bogie'); M.tube([(x + d * .72, .93, s * 1.05), (x + d * .60, .80, s * 1.05)], .022, DK, 3, 5, 'small'); M.box((x + d * .575, .52, s * .75), (.07, .34, .12), DK, 3, .01, 'brakes')
            M.box((x, .34, s * 1.03), (.46, .05, .035), DK, 3, 0, 'brakes'); M.box((x, .52, s * 1.05), (.27, .30, .15), DK, 3, .02, 'bogie'); M.cyl((x, .52, s * 1.12), (x, .52, s * 1.15), .085, ST2, 1, 12, name='small')
            for k in range(5) if M.level < 1 else (2,): M.box((x, .705 + k * .028, s * 1.05), (1.24 - k * .21, .024, .09), DK, 3, 0, 'springs')
    for x in (-ax, ax):
        M.axle(x, .5, DK, .07, 1.0)
        for z in (-.75, .75): M.wheel(x, .5, z, (.16, .15, .15), lite=True)
    for x in (-ax * .5, ax * .5): M.box((x, 1.02, 0), (.12, .2, 2.0), DK, 3, 0, 'frame')
    M.tube([(-ax + .6, .55, .1), (ax - .6, .55, .1)], .025, DK, 3, 6, 'pipes'); M.lathe((.5, .74, -.35), (1, 0, 0), [(0, 0), (0, .15), (.40, .15), (.42, .05), (.7, .03), (.7, 0)], DK, 3, 12, name='valves')
    for s in (-1, 1): M.bar((-.9, .72), (1.5, .62), s * 1.12, .05, .025, DK, 3, 0, 'pipes')
    for e in (-1, 1):
        M.box((e * 4.46, 1.05, 0), (.10, .30, 2.56), frame, 3, .015, 'beam'); M.coupling(e * 4.50, e, 1.03)
        for z in (-.875, .875): M.buffer(e * 4.51, e, z, y=1.05, L=.54)
        M.tube([(e * 4.52, .92, 1.15), (e * 4.52, .52, 1.15), (e * 4.52, .52, .80)], .018, DK, 3, 6, 'steps')

def covered(col, no, mail=False):
    def make(level=0):
        """the German standard covered wagon A2 (docs/trains.md): upright boards behind a steel frame with diagonals, a sliding door, hatches, a round roof and a brakeman's cabin"""
        M = Model(level, SKIP[level]); under(M, 2.25); z, dk, roofc = 1.35, tuple(q * .72 for q in col), (.40, .39, .37); a, b = (-4.36, 3.55) if not mail else (-4.36, 4.36); m = (a + b) / 2; low = level > 1; white = (.88, .86, .78)
        M.box((0, 1.21, 0), (8.86, .07, 2.6), (.36, .28, .20), 3, .008, 'boards')
        posts = [a + .05, a + 1.35, a + 2.62, b - 2.62, b - 1.35, b - .05]; dl, dr = posts[2], posts[3]; [M.box(((p + q) / 2, 2.34, 0), (q - p, 2.2, 2 * z), col, 0, 0, 'side') for p, q in ((a, dl), (dl, dr), (dr, b))]   # (three: the shade behind the door stays there)
        win = (-2.3, 2.3) if mail else ()
        for s in (-1, 1):
            n = round((b - a) / .16)
            for k in range(1, n):
                x = a + (b - a) * k / n
                if not dl < x < dr and not any(abs(x - w) < .56 for w in win): M.face((x, 2.34, s * (z + .004)), .016, 2.18, s, dk, 0, 'lines')
            for x in posts: M.box((x, 2.34, s * (z + .025)), (.075, 2.2, .05), dk, 3, 0, 'bands')
            for y in (1.29, 3.42): M.box((m, y, s * (z + .025)), (b - a, .075, .05), dk, 3, 0, 'bands')
            if not mail:
                for p, q in ((posts[0], posts[1]), (posts[5], posts[4])): M.bar((p, 1.32), (q, 3.38), s * (z + .02), .06, .035, dk, 3, 0, 'bands')
                for x in ((posts[1] + dl) / 2, (dr + posts[4]) / 2):   # hatches with slats
                    M.box((x, 3.02, s * (z + .02)), (.86, .52, .04), dk, 3, .006, 'plates')
                    for k in range(4): M.obox((x, 2.84 + k * .12, s * (z + .045)), (.38, 0, 0), (0, .035, s * .022), (0, -.006, .006), col, 0, 0, 'small')
            # the door on its rail
            c, h = (dl + dr) / 2, (dr - dl) / 2 - .12
            M.box((c, 2.33, s * (z + .055)), (2 * h, 2.1, .05), col, 0, .008, 'plates')
            for k in range(1, 12): M.face((c - h + 2 * h * k / 12, 2.33, s * (z + .083)), .014, 2.02, s, dk, 0, 'lines')
            for x, y, w, q in ((c, 1.31, 2 * h, .07), (c, 3.35, 2 * h, .07), (c - h + .04, 2.33, .07, 2.1), (c + h - .04, 2.33, .07, 2.1), (c, 2.33, 2 * h, .07)): M.box((x, y, s * (z + .09)), (w, q, .03), dk, 3, 0, 'bands')
            M.box((c + h, 3.46, s * (z + .08)), (4 * h, .05, .04), DK, 3, 0, 'pipes'); M.tube([(c - h + .12, 1.9, s * (z + .10)), (c - h + .12, 1.95, s * (z + .16)), (c - h + .12, 2.25, s * (z + .16)), (c - h + .12, 2.3, s * (z + .10))], .015, ST2, 1, 6, 'handrail')
            for x in (c - h + .2, c + h - .2): M.cyl((x, 3.45, s * (z + .10)), (x, 3.45, s * (z + .13)), .07, DK, 3, 10, bevel=0, name='small')
            M.box((c, 1.13, s * (z + .02)), (2 * h, .04, .22), (.36, .28, .20), 3, .006, 'steps')
            if mail:
                M.face((m, 1.62, s * (z + .012)), b - a, .24, s, (.93, .72, .14), 0, 'windows'); M.face((c, 1.62, s * (z + .092)), 2 * h - .14, .24, s, (.93, .72, .14), 0, 'windows')
                for x in win:
                    M.face((x, 2.80, s * (z + .012)), .96, .52, s, GLASS, 2, 'windows')
                    for d in (-.5, 0, .5): M.box((x + d, 2.80, s * (z + .02)), (.05, .58, .03), dk, 11, 0, 'glassbars')
                    for d in (-.28, .28): M.box((x, 2.80 + d, s * (z + .02)), (1.04, .05, .03), dk, 11, 0, 'glassbars')
                    M.text('POST', (x, 2.18, s * (z + .008)), (s, 0, 0), (0, 1, 0), .26, (.93, .72, .14), 0, .008, 0)
            else: M.text(no, (posts[1] + .62, 1.98, s * (z + .008)), (s, 0, 0), (0, 1, 0), .17, white, 0, .008, 0); M.text('15 T', (posts[4] - .62, 1.98, s * (z + .008)), (s, 0, 0), (0, 1, 0), .13, white, 0, .008, 0)
        n = (7, 5, 3, 2)[level]; arc = [(3.44 + .34 * (1 - (2 * t - 1) ** 2), -1.44 + 2.88 * t) for t in [i / n for i in range(n + 1)]]; x0, x1 = a - .08, b + .08
        M.loft([[(x, y, q) for y, q in arc] for x in (x0, x1)], roofc, 3, -1, 'roof'); M.loft([[(x, y - .05, q) for y, q in arc] for x in (x0, x1)], roofc, 3, 1, 'roof')
        for e, x in ((-1, x0), (1, x1)): M.add([V(x, y, q) for y, q in arc] + [V(x, 3.38, 1.44), V(x, 3.38, -1.44)], [V(e, 0, 0)] * (n + 3), [(0, i, i + 1) for i in range(1, n + 2)], dk, 0, 'roof')
        for s in (-1, 1): M.box(((x0 + x1) / 2, 3.42, s * 1.44), (x1 - x0, .07, .03), dk, 3, 0, 'roof')
        for x in (m - 2, m + 2) if mail else (): M.lathe((x, 3.76, 0), (0, 1, 0), [(0, .08), (.08, .07), (.08, .15), (.12, .16), (.18, 0)], DK, 3, 12, name='valves')
        for e, x in ((-1, a), (1, b)):   # ends
            for q in (-.7, .7): M.box((x + e * .03, 2.36, q), (.06, 2.2, .08), dk, 3, 0, 'bands')
            for k in range(1, 16): M.obox((x + e * .004, 2.34, -z + 2 * z * k / 16), (0, 1.08, 0), (0, 0, .008), (e * .002, 0, 0), dk, 0, 0, 'lines')
            M.lathe((x + e * .02, 1.9, 1.18), (e, 0, 0), [(0, .03), (.06, .03), (.07, .07), (.20, .09), (.21, .06), (.15, 0)], (.55, .10, .08), 0, 10, name='small')
        if not mail:   # the brakeman sits high enough to look along the roofs
            x = 3.98; w = .40
            M.box((x, 2.95, 0), (2 * w, 1.70, 1.10), col, 0, 0, 'side')
            for q in (-.55, .55):
                for d in (-w + .02, w - .02): M.box((x + d, 2.95, q), (.06, 1.70, .05), dk, 3, 0, 'bands')
                M.face((x, 3.40, q + (.012 if q > 0 else -.012)), .46, .46, 1 if q > 0 else -1, GLASS, 2, 'windows'); s = 1 if q > 0 else -1
                M.tube([(x + .30, 1.25, s * .72), (x + .30, 2.75, s * .72), (x + .30, 2.85, s * .57)], .016, DK, 3, 6, 'small')
                for y in (1.55, 1.85): M.box((x, y, s * .78), (.46, .03, .26), (.36, .28, .20), 3, 0, 'steps')
            M.box((x + w + .006, 3.42, 0), (.012, .40, .60), GLASS, 2, 0, 'windows'); M.box((x, 2.06, 0), (.86, .08, 1.7), DK, 3, 0, 'boards')
            for d in (-.75, .75): M.box((x + .36, 1.64, d), (.05, .84, .05), DK, 3, 0, 'posts')
            q = [(3.80 + .16 * (1 - (2 * i / n - 1) ** 2), -.66 + 1.32 * i / n) for i in range(n + 1)]
            M.loft([[(u, y, v) for y, v in q] for u in (x - .5, x + .5)], roofc, 3, -1, 'roof'); M.loft([[(u, y - .04, v) for y, v in q] for u in (x - .5, x + .5)], roofc, 3, 1, 'roof')
        return M
    return make

GRAIN = (.86, .68, .36)
def hopper(level=0):
    """a self-emptying hopper: two chutes with doors between the wheels, open on top; the grain in it rises with the load"""
    M = Model(level, SKIP[level]); under(M, 2.8); C, C2, IC = (.44, .25, .18), (.33, .19, .14), (.30, .20, .15); yB, yT, zO, zI = 2.42, 3.62, 1.40, 1.18; n9 = 0
    prof = [(-4.22, yB), (-2.7, 1.35), (-.75, 1.35), (0, 2.1), (.75, 1.35), (2.7, 1.35), (4.22, yB)]
    for s in (-1, 1):
        M.plate([(-4.22, yB), (4.22, yB), (4.40, yT), (-4.40, yT)], s * (zO - .05), s * zO, C, n9, 'side')
        for p, q in zip(prof, prof[1:]): M.plate([p, q, (q[0], yB), (p[0], yB)] if p[1] < yB and q[1] < yB else [p, q, (q[0], yB)] if p[1] == yB else [p, q, (p[0], yB)], s * (zI - .04), s * zI, C, n9, 'side')
        M.box((0, yB, s * (zO + zI - .02) / 2), (8.44, .05, zO - zI + .06), C2, n9, 0, 'side'); M.box((0, yB + .03, s * (zO + .03)), (8.5, .09, .08), C2, n9, .01, 'bands'); M.box((0, yT - .02, s * (zO + .03)), (8.9, .09, .10), C2, n9, .012, 'rims2')
        for x in (-3.4, -2.04, -.68, .68, 2.04, 3.4): M.box((x, (yB + yT) / 2, s * (zO + .03)), (.09, yT - yB, .06), C2, n9, 0, 'bands')
        for x in (-2.7, -.75, .75, 2.7): M.box((x, (1.35 + yB) / 2, s * (zI + .03)), (.08, yB - 1.35, .06), C2, n9, 0, 'bands')
        for p, q in (((-4.1, 2.38), (-2.72, 1.42)), ((4.1, 2.38), (2.72, 1.42)), ((-.72, 1.40), (0, 2.08)), ((.72, 1.40), (0, 2.08))): M.bar(p, q, s * (zI + .03), .08, .05, C2, n9, 0, 'bands')
        for y in (yB + .10, yT - .10): M.rivets((-4.2, y, s * (zO + .004)), (4.2, y, s * (zO + .004)), 34, (0, 0, s), C2, n9, .014)
        M.text('GRAAN', (-1.36, 3.12, s * (zO + .008)), (s, 0, 0), (0, 1, 0), .26, (.90, .80, .52), 0, .008, 0); M.text('20 T', (1.36, 3.12, s * (zO + .008)), (s, 0, 0), (0, 1, 0), .18, (.90, .86, .76), 0, .008, 0)
        for x in (-1.72, 1.72):   # the doors and their gear
            M.obox((x, 1.24, s * .60), (.95, 0, 0), (0, .10, s * .22), (0, -.02, s * .01), C2, n9, .01, 'pans'); M.cyl((x - .8, 1.22, s * .86), (x + .8, 1.22, s * .86), .035, DK, 3, 8, name='pipes')
        for x in (3.62, 4.02): M.tube([(x, 1.2, s * (zO + .13)), (x, yT + .14, s * (zO + .13)), (x, yT + .14, s * (zO + .02))], .018, C2, n9, 6, 'small')
        for k in range(8): M.tube([(3.62, 1.35 + k * .30, s * (zO + .13)), (4.02, 1.35 + k * .30, s * (zO + .13))], .014, C2, n9, 5, 'small')
    for p, q in zip(prof, prof[1:]): M.bar(p, q, 0, .04, 2 * zI, IC, n9, 0, 'side')
    for e in (-1, 1):
        M.bar((e * 4.22, yB), (e * 4.40, yT), 0, .05, 2 * zO, C, n9, 0, 'side'); M.box((e * 4.40, yT - .02, 0), (.10, .09, 2 * zO + .16), C2, n9, .012, 'rims2'); M.box((e * 4.25, yB + .03, 0), (.10, .09, 2 * zO + .1), C2, n9, 0, 'bands')
        for z in (-.9, 0, .9): M.bar((e * 4.27, yB), (e * 4.44, yT), z, .05, .08, C2, n9, 0, 'bands'); M.bar((e * 4.1, 2.38), (e * 4.1, 1.18), z, .08, .08, C2, n9, 0, 'posts') if z else None
    M.box((0, 1.40, 0), (1.0, .46, 1.3), C2, n9, .02, 'pans'); M.lathe((-4.46, 2.0, -.72), (-1, 0, 0), [(0, .15), (.02, .17), (.04, .15), (.02, .13), (0, .15)], ST2, 1, 16, name='small')
    # grain: over each chute a heap; every point knows the floor below it
    nx, nz = ((40, 12), (24, 8), (12, 4), (8, 2))[level]; X, Z = 4.33, 1.345
    def floor(x, z):
        if abs(z) > zI - .04 or abs(x) >= 4.22: return yB + .025
        return next(p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0]) for p, q in zip(prof, prof[1:]) if x <= q[0])
    H = lambda x, z: 3.36 + .42 * max(0, *(1 - (abs(x - c) / 2.7) ** 1.6 - (abs(z) / 1.75) ** 2 * .8 for c in (-1.72, 1.72))) + .018 * sin(x * 3.1 + z * 5.7) * sin(x * 1.7 - z * 2.3)
    zs = sorted({-Z, Z, -zI + .03, zI - .03, *[(-1 + 2 * j / (nz - 2)) * (zI - .05) for j in range(nz - 1)]}) if nz > 2 else [-Z, -zI + .03, -zI + .05, 0, zI - .05, zI - .03, Z]   # (a line on either side of the ledge, and of every bend in the chutes)
    xs = sorted({round(q, 3) for q in [-X + 2 * X * i / nx for i in range(nx + 1)] + [p[0] for p in prof]})
    if level > 2: xs, zs = [-X, -2.7, -1.72, -.75, 0, .75, 1.72, 2.7, X], [-zI + .05, 0, zI - .05]
    nx, nz = len(xs) - 1, len(zs) - 1; P, N, T, A = [], [], [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            x, z = xs[i], zs[j]; h = .05; n = V((H(x - h, z) - H(x + h, z)) / (2 * h), 1, (H(x, z - h) - H(x, z + h)) / (2 * h)); P.append(V(x, H(x, z), z)); N.append(n / np.linalg.norm(n)); A.append(floor(x, z))
    for j in range(nz):
        for i in range(nx): k = j * (nx + 1) + i; T += [(k, k + nx + 1, k + nx + 2), (k, k + nx + 2, k + 1)]
    at = len(M.p); M.move(12, 0, 1.33, 1); M.add(P, N, T, GRAIN, 8, 'load'); M.move()
    for i, y in enumerate(A): M.a[at + i] = (12, y, 1.33, 1)
    return M

def stake(level=0):
    """a flat wagon with stakes; logs lie on it in three layers (5, 4, 3), as the sawmill's crane counts them"""
    M = Model(level, SKIP[level]); under(M, 2.8); W2 = (.45, .33, .23)
    M.box((0, 1.175, 0), (8.86, .05, 2.6), W2, 3, 0, 'deck')
    for k in range(1, 40): M.obox((-4.43 + k * .2215, 1.2025, 0), (.008, 0, 0), (0, .002, 0), (0, 0, 1.28), (.24, .17, .12), 3, 0, 'lines')
    for s in (-1, 1):
        M.box((0, 1.16, s * 1.315), (8.86, .13, .03), DK, 3, 0, 'bands')
        for x in (-3.9, -2.34, -.78, .78, 2.34, 3.9):
            M.box((x, 1.86, s * 1.27), (.09, 1.42, .08), DK, 3, .008 if level < 1 else 0, 'stakes'); M.box((x, 1.16, s * 1.35), (.20, .20, .08), DK, 3, 0, 'bands'); M.lathe((x, 2.57, s * 1.27), (0, 1, 0), [(0, .035), (.04, .035), (.05, .055), (.07, .055), (.08, 0)], RD, 0, 8, name='small')
        M.text('B 2042', (0, 1.06, s * 1.064), (s, 0, 0), (0, 1, 0), .13, (.88, .86, .78), 0, .006, 0)
    for e in (-1, 1): M.box((e * 4.40, 1.33, 0), (.05, .26, 2.5), W2, 3, .01, 'boards'); M.lathe((e * 4.44, 1.75, -.8), (e, 0, 0), [(0, .13), (.02, .15), (.03, .13), (.01, .12), (0, .13)], ST2, 1, 16, name='small'); M.tube([(e * 4.45, 1.1, -.8), (e * 4.45, 1.75, -.8)], .018, DK, 3, 6, 'small')
    for x in (-2.8, 0, 2.8): M.box((x, 1.225, 0), (.16, .06, 2.3), (.30, .22, .16), 3, 0, 'boards')
    bark, wood = (.43, .30, .20), (.84, .66, .43); r = .21
    for k in range(3):
        n = 5 - k; y = 1.255 + r + k * .364; M.move(13, (.02, .36, .69)[k], 1.18, 1)
        if level > 2: M.box((0, y, 0), (7.6, .38, n * .42 - .02), bark, 0, 0, 'load')
        else:
            for i in range(n):
                z = (i - (n - 1) / 2) * .422; q = (i * 7 + k * 5) % 4; x0, x1 = -3.8 + (i % 2) * .12, 3.8 - (i + k) % 3 * .11; rs = r * (1 - .02 * q); tint = tuple(c * (.88 + .08 * q) for c in bark)
                prof = [(0, rs), (x1 - x0, rs * .95)] if level else [(0, rs - .015), (.02, rs), ((x1 - x0) * .5, rs * .985), (x1 - x0 - .02, rs * .94), (x1 - x0, rs * .94 - .015)]
                M.lathe((x0, y, z), (1, 0, 0), prof, tint, 0, (12, 8, 6)[level], name='load')
                for e, x, R in ((-1, x0, prof[0][1]), (1, x1, prof[-1][1])):
                    M.lathe((x - e * .001, y, z), (e, 0, 0), [(0, R), (.0015, R * .97), (.002, 0)] if level else [(.001, R), (.002, 0)], wood, 0, (12, 8, 6)[level], name='load')
                    if level < 1: M.lathe((x, y, z), (e, 0, 0), [(.0025, R * .55), (.003, R * .47)], (.66, .47, .28), 0, 12, name='load')
        M.move()
    return M


def check(n, M):
    if n not in ('loco01', 'tender01'): return
    """the model's side view (red) over the drawing: <scratch or .>/check-<name>.png"""
    from PIL import Image, ImageDraw
    src, sx, sy, x0, y0 = {'loco01': ('br01-side.png', -1 / .01405, -1 / .01398, 708 - .80 / .01405, 408), 'tender01': ('br01-side.png', -1 / .0141, -1 / .01398, 1214 + 4.35 / .0141, 408)}[n]
    im = Image.open(H + '/../docs/ref/' + src).convert('RGB'); o = Image.new('L', im.size, 0); d = ImageDraw.Draw(o)
    for t in M.t: d.polygon([(x0 + M.p[q][0] * sx, y0 + M.p[q][1] * sy) for q in t], fill=255)
    red = Image.new('RGB', im.size, (255, 90, 70)); im = Image.composite(Image.blend(im, red, .45), im, o); f = os.path.join(os.environ.get('OUT', '.'), f'check-{n}.png'); im.save(f); lo, hi = M.bounds(); print(n, 'length', round(hi[0] - lo[0], 3), 'height', round(hi[1], 3), 'width', round(hi[2] - lo[2], 3), '→', f)

ALL = {'loco01': loco01, 'tender01': tender01, 'loco': loco, 'tender': tender,
       'coachRed': coach((.66, .17, .14), (.94, .87, .70), '101'), 'coachGreen': coach((.17, .40, .27), (.94, .88, .72), '102'), 'coachRoyal': coach((.12, .18, .44), (.95, .89, .74), '1', True),
       'wagon1': covered(BROWN, '40 217'), 'wagon2': covered((.20, .47, .31), '7', True), 'wagon3': stake, 'hopper': hopper}
if __name__ == '__main__':
    op = [a for a in sys.argv[1:] if a[:2] == '--']
    for n in [a for a in sys.argv[1:] if a[:2] != '--'] or ALL:
        for l in range(4):
            M = ALL[n](l)
            if '--count' in op: print(n, l, end=' '); M.count(); continue
            if '--check' in op:
                if l == 0: check(n, M)
                continue
            if '--flicker' in op:
                if l == 0: M.flicker()
                continue
            if l < 3: M.shade((40, 24, 16)[l], flat=('side', 'lines', 'roof', 'clear', 'glassbars', 'panels', 'bands', 'deck', *(('plates', 'windows') if n[0] != 'c' else ())) if n[:5] in ('coach', 'wagon', 'hoppe') else ())
            M.save(n if l == 0 else f'{n}@{l}')
