#!/usr/bin/env python3
"""Walschaerts (Heusinger) valve gear of the class 01, worked out joint by joint (docs/trains.md; step TR3 builds on it).
Side view, metres: x forward, y up, driving axle at (0, 1.0). a = angle of the main crank pin; forward running turns it clockwise (a falls).
python3 tools/valve_gear.py            the numbers of the table in docs/trains.md, and the checks behind them"""
from math import *
R, ROD, AY = 0.33, 3.6, 1.0                     # crank (half the stroke of 660 mm), connecting rod, axle height
LINK, FOOT, DIE = (2.20, 1.82), 0.45, 0.20       # expansion link (measured in the drawing): trunnion, how far below it the eccentric rod takes hold, the die block's furthest place
LAP, LEAD = 0.038, 0.005                        # the valve covers its port by LAP in the middle; open by LEAD at each end of the stroke
RADIUS = 1.87                                   # radius rod = radius of the link's slot
E = 0.20                                        # eccentric circle (the pin of the return crank)
FX, FY = LINK[0], LINK[1] - FOOT                # foot of the link at rest
TILT = atan2(FY - AY, FX)                       # the eccentric rod slopes up: the pin is 90 degrees off that slope, not off the level
ECC = sqrt(hypot(FX, FY - AY) ** 2 + E * E)     # eccentric rod: the foot is at rest with the crank at either end
def main(a): return R * cos(a) + sqrt(ROD ** 2 - (R * sin(a)) ** 2)      # crosshead
def link(a, tilt=TILT):
    """swing of the link (rad, + = foot forward): where the eccentric rod's end meets the foot's circle"""
    px, py = E * cos(a + pi / 2 + tilt), AY + E * sin(a + pi / 2 + tilt); dx, dy = LINK[0] - px, LINK[1] - py; d = hypot(dx, dy)
    q = (d * d + ECC ** 2 - FOOT ** 2) / (2 * d); h = sqrt(ECC ** 2 - q * q); ux, uy = dx / d, dy / d; x, y = px + ux * q + uy * h, py + uy * q - ux * h
    return atan2(x - LINK[0], LINK[1] - y)
def valve(a, die, tilt=TILT):
    """how far the valve stands from its middle (+ forward). die: + = die block below the trunnion (forward gear)"""
    s = link(a, tilt); rx = die * sin(s) + (sqrt(RADIUS ** 2 - (die * (1 - cos(s))) ** 2) - RADIUS)     # radius rod: the top of the combination lever
    m = (LAP + LEAD) / R; return -(rx + m * (main(a) - ROD))                                      # inside admission: front port opens as the valve moves back
def cutoff(die, back=False):
    """share of the stroke with steam, front and rear side; and the lead at both ends"""
    out = []
    for a0, sg in ((0, 1), (pi, -1)):
        n = 3600; a = a0
        for k in range(1, n):
            a = a0 + (1 if back else -1) * k * pi / n
            if sg * -valve(a, die) - LAP < 0: break
        out.append(abs(main(a) - main(a0)) / (2 * R))
    return out, (-valve(0, die) - LAP, valve(pi, die) - LAP)
# The combination lever: its top hangs on the radius rod, its foot on the union link from the crosshead's arm, and it takes the valve spindle (height SY) along
# where the two motions meet. The shader (game/shaders/web_veh.gdshaderinc) works these out the same way; ENG = where the engines have their first axle there
SY, LEVER, UNION, ARM = 1.70, 1.16, 0.49, (-.02, .62); K = (LAP + LEAD) / (R + LAP + LEAD)
def lever(a, die):
    """die block D, top T, spindle S, foot U, the crosshead's arm A, tilt (rad, + = top forward)"""
    w = link(a); D = (LINK[0] + die * sin(w), LINK[1] - die * cos(w)); A = (main(a) + ARM[0], ARM[1]); f = 0
    for _ in range(4):
        T = SY + K * LEVER * cos(f); U = SY - (1 - K) * LEVER * cos(f); tx = D[0] + sqrt(RADIUS ** 2 - (D[1] - T) ** 2); ux = A[0] + sqrt(UNION ** 2 - (A[1] - U) ** 2); f = asin((tx - ux) / LEVER)
    return D, (tx, T), (tx - K * LEVER * sin(f), SY), (ux, U), A, f
if __name__ == '__main__':
    th = [k * tau / 720 for k in range(720)]; sw = [link(a) for a in th]
    print(f'eccentric rod {ECC:.3f} m, slope {degrees(TILT):.1f} deg, link swings {degrees(min(sw)):.1f} to {degrees(max(sw)):.1f} deg, at the ends of the stroke {degrees(link(0)):.2f} and {degrees(link(pi)):.2f}')
    print(f'combination lever 1 : {R / (LAP + LEAD):.2f}')
    for name, d in (('full forward', DIE), ('3/4', DIE * .75), ('half', DIE / 2), ('quarter', DIE / 4), ('middle', 0.0), ('half back', -DIE / 2), ('full back', -DIE)):
        c, l = cutoff(d, d < 0); v = [valve(a, d) for a in th]; print(f'{name:13s} die {d * 1000:4.0f} mm: valve travel {(max(v) - min(v)) * 1000:4.0f} mm, steam for {c[0] * 100:3.0f} / {c[1] * 100:3.0f} % of the stroke, lead {l[0] * 1000:.1f} / {l[1] * 1000:.1f} mm')
    # the checks: every rod keeps its length, the link stands upright at both ends of the stroke, the lead is the same in every gear, the middle gear travels twice lap + lead
    worst = max(abs(hypot(LINK[0] + FOOT * sin(link(a)) - E * cos(a + pi / 2 + TILT), LINK[1] - FOOT * cos(link(a)) - AY - E * sin(a + pi / 2 + TILT)) - ECC) for a in th); leads = [x for d in (DIE, DIE / 2, 0, -DIE) for x in cutoff(d, d < 0)[1]]; v = [valve(a, 0) for a in th]
    assert worst < 1e-6 and max(abs(link(0)), abs(link(pi))) < 1e-3 and max(leads) - min(leads) < 2e-4 and abs(max(v) - min(v) - 2 * (LAP + LEAD)) < 1e-4 and min(cutoff(DIE)[0]) > .75, 'the gear does not close'
    for d in (DIE, DIE / 2, 0, -DIE):
        for a in th:
            D, T, S, U, A, f = lever(a, d); assert abs(dist(D, T) - RADIUS) < 1e-4 and abs(dist(A, U) - UNION) < 1e-4 and abs(dist(T, U) - LEVER) < 1e-4 and abs(dist(T, S) - K * LEVER) < 1e-4, (d, a)
    x = [lever(a, DIE)[2][0] for a in th]; print(f'the valve as the lever really moves it: {(max(x) - min(x)) * 1000:.0f} mm at full forward')
    print('all joints close')
