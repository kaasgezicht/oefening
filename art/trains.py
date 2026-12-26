"""The game's rolling stock: python3 art/trains.py [name ...] [--count] [--flicker] [--check]  → game/trains/<name>.wm and <name>@1..3.wm (levels of detail).
--check lays the side view over the dimensioned drawing. Sizes and sources: docs/trains.md. x forward from the middle driving axle while modelling, moved to the
vehicle's own middle at the end (rail/Trains.cs: Veh.Len). A second or two per model without shading, half a minute with."""
import os, sys
from math import pi, cos, sin, sqrt, hypot, atan2
H = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [H + '/lib', H + '/../tools']
import veh, valve_gear as G
from veh import V, Model
BK, DK, RD, RD2, ST, ST2, BR, GD = (.125, .13, .145), (.10, .10, .11), (.66, .10, .085), (.52, .08, .065), (.60, .61, .64), (.40, .41, .43), (.84, .66, .32), (.88, .72, .36)
IN, LIN, WD, CO, LAMP, GLASS, COPPER = (.36, .38, .33), (.62, .66, .56), (.42, .29, .18), (.05, .05, .055), (1, .92, .75), (.75, .84, .86), (.72, .42, .26)
# what each level leaves out: 1 what is smaller than 4 cm, 2 what is smaller than 15 cm, 3 all but the outline
S1 = ('rivets', 'gauges', 'figures', 'hoses', 'small', 'handrail')
S2 = S1 + ('coupling', 'pipes', 'axles', 'springs', 'hubs', 'bands', 'steps', 'valves', 'brakes', 'glassbars', 'inside')
S3 = S2 + ('spokes', 'foot', 'floor', 'cylinders', 'weights', 'gear', 'lamps', 'plates', 'rims', 'buffers', 'cyl', 'bogie', 'glass', 'pans')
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
        q = G.main(a); P = (G.R * cos(a), 1 + G.R * sin(a)); zr = s * 1.06
        M.cyl((q, 1, z), (4.5, 1, z), .045, ST, 1, 12, name='gear'); M.box((q - .02, 1.06, z), (.42, .30, .17), ST2, 1, .03, 'gear'); M.cyl((q, 1, s * .98), (q, 1, s * 1.20), .07, ST, 1, 14, name='gear'); M.box((3.72, 1.272, z), (1.62, .08, .126), ST, 1, .012, 'gear'); M.box((3.0, 1.5, s * 1.0), (.10, .62, .34), RD, 0, .02, 'gear')
        M.bar(P, (q, 1), zr, .125, .05, ST, 1, .012, 'gear'); M.bar((P[0] + .3, P[1] + (1 - P[1]) * .083), (q - .3, 1 + (P[1] - 1) * .083), zr + s * .028, .06, .012, ST2, 1, 0, 'small'); M.cyl((*P, zr - .055), (*P, zr + .055), .165, ST, 1, 20, name='gear'); M.cyl((q, 1, zr - .045), (q, 1, zr + .045), .11, ST, 1, 16, name='gear')
        e = a + pi / 2 + G.TILT; E = (G.E * cos(e), 1 + G.E * sin(e)); w = G.link(a); F = (G.LINK[0] + G.FOOT * sin(w), G.LINK[1] - G.FOOT * cos(w)); ze = s * 1.18
        M.bar(P, E, s * 1.135, .11, .05, ST, 1, .012, 'gear'); M.cyl((*E, s * 1.12), (*E, s * 1.22), .075, ST, 1, 14, name='gear'); M.bar(E, F, ze, .07, .035, ST, 1, .008, 'gear'); M.cyl((*F, ze - .03), (*F, ze + .03), .055, ST, 1, 12, name='gear')
        o = [(cos(w) * u - sin(w) * v, sin(w) * u + cos(w) * v) for u, v in ((0, -.47), (.04, -.3), (.085, -.24), (.05, 0), (.085, .24), (.03, .32), (-.06, .32), (-.035, .24), (-.07, 0), (-.035, -.24), (-.04, -.3))]; M.plate([(G.LINK[0] + x, G.LINK[1] + y) for x, y in o], s * 1.10, s * 1.15, ST, 1, 'gear')
        M.box((2.2, 1.95, s * 1.02), (.42, .5, .06), RD, 0, .015, 'gear'); M.cyl((2.2, 1.82, s * 1.0), (2.2, 1.82, s * 1.2), .05, ST2, 1, 12, name='small')
        D = (2.2 + G.DIE * sin(w), 1.82 - G.DIE * cos(w)); T = (D[0] + G.RADIUS, 1.70); u = (q - .02, .62); M.bar((D[0] - .3, D[1] + .04), T, s * 1.075, .055, .03, ST, 1, .008, 'gear'); M.bar((T[0] + .012, T[1] + .06), (q + .33, .66), s * 1.13, .06, .03, ST, 1, .008, 'gear'); M.bar((q + .33, .66), u, s * 1.165, .045, .025, ST, 1, .006, 'gear'); M.bar((u[0], .6), (u[0], 1.0), s * 1.165, .07, .03, ST, 1, .008, 'gear')
        M.cyl((T[0] - .05, 1.70, z), (3.95, 1.70, z), .03, ST, 1, 10, name='small'); M.bar((D[0] - .3, D[1] + .04), (D[0] - .32, 2.12), s * 1.05, .045, .025, ST, 1, .006, 'small')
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

def check(n, M):
    """the model's side view (red) over the drawing: <scratch or .>/check-<name>.png"""
    from PIL import Image, ImageDraw
    src, sx, sy, x0, y0 = {'loco01': ('br01-side.png', -1 / .01405, -1 / .01398, 708 - .80 / .01405, 408), 'tender01': ('br01-side.png', -1 / .0141, -1 / .01398, 1214 + 4.35 / .0141, 408)}[n]
    im = Image.open(H + '/../docs/ref/' + src).convert('RGB'); o = Image.new('L', im.size, 0); d = ImageDraw.Draw(o)
    for t in M.t: d.polygon([(x0 + M.p[q][0] * sx, y0 + M.p[q][1] * sy) for q in t], fill=255)
    red = Image.new('RGB', im.size, (255, 90, 70)); im = Image.composite(Image.blend(im, red, .45), im, o); f = os.path.join(os.environ.get('OUT', '.'), f'check-{n}.png'); im.save(f); lo, hi = M.bounds(); print(n, 'length', round(hi[0] - lo[0], 3), 'height', round(hi[1], 3), 'width', round(hi[2] - lo[2], 3), '→', f)

ALL = {'loco01': loco01, 'tender01': tender01}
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
            if l < 3: M.shade((40, 24, 16)[l])
            M.save(n if l == 0 else f'{n}@{l}')
