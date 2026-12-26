"""The motors of boats and aircraft (plan step 13G): python3 tools/audio/motors.py <folder with the recordings as <freesound id>.ogg> game/audio
Loops at a known firing rate (printed), all equally loud: the game blends and stretches them by the revs (game/src/render/MotorSound.cs)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, process as P
from trains import SR, band, take, level, wav, fade, even, db

def rate(x, lo, hi):
    """the strongest line between lo and hi (Hz)"""
    n = 1 << 21; X = np.abs(np.fft.rfft(x * np.hanning(len(x)), n)); f = np.arange(len(X)) * SR / n; m = (f > lo) & (f < hi); return f[m][np.argmax(X[m])]

def ring(x, name, xf, to):
    """a loop whose end runs into its start beat on beat (a steady hum would cancel itself there otherwise); x: length + xf seconds and a little to spare"""
    X = int(xf * SR); a = x[:X]; best = max(range(len(x) - X - int(.09 * SR), len(x) - X, 3), key=lambda k: float(np.dot(a, x[k:k + X]) / np.sqrt(np.dot(x[k:k + X], x[k:k + X])))); c = float(np.dot(a, x[best:best + X]) / np.sqrt(np.dot(a, a) * np.dot(x[best:best + X], x[best:best + X])))
    b = x[:best].copy(); t = np.linspace(0, 1, X); n = np.sqrt(t * t + (1 - t) ** 2 + 2 * max(c, 0) * t * (1 - t)); b[:X] = (a * t + x[best:best + X] * (1 - t)) / n; wav(b * db(to) / np.sqrt(np.mean(b * b)), name)

# name: recording, from, to (s), low cut, high cut, where its firing rate lies, harmonic that is looked at, how even its level is made (s)
LOOPS = {
    'boat_low':   ('90338', 40, 46.2, 24, 5000, 27, 31, 1, .12),
    'boat_mid':   ('91533', .6, 6.8, 26, 5500, 72, 78, 2, .12),
    'boat_high':  ('91534', 1, 7.2, 30, 6000, 122, 128, 2, .12),
    'plane_low':  ('614743', 11, 16.2, 40, 7000, 69, 74, 1, .5),
    'plane_mid':  ('479526', 6.6, 12.2, 40, 8000, 106, 111, 1, .5),
    'plane_high': ('479512', 6, 13.2, 40, 9000, 148, 154, 1, .5),
    'four':       ('437863', 14.5, 27, 40, 7000, 100, 130, 1, .3),
    'heli':       ('438593', 14, 22.2, 35, 6000, 103, 108, 1, .6),
}
if __name__ == '__main__':
    P.RAW, P.OUT = sys.argv[1], sys.argv[2]; os.makedirs(os.path.join(P.OUT, 'motor'), exist_ok=True)
    for n, (f, a, b, lo, hi, r0, r1, h, w) in LOOPS.items():
        x = band(take(f, a, b), lo, hi, 2); print(f'{n}: {rate(x, r0, r1) / h:.1f} Hz')
        if n == 'boat_high':   # recorded close to the engine, all whine: the body of the middle one under it, at the same revs
            m = band(take('91533', .3, 11.2), 26, 700); r = 62.5 / 37.5; m = np.interp(np.arange(len(x)) * r, np.arange(len(m)), m); x = .45 * x / np.sqrt(np.mean(x * x)) + .9 * m / np.sqrt(np.mean(m * m))
        if n.startswith('boat') or n == 'plane_low':   # small loudspeakers play little under 150 Hz: less of the rumble, so that the knocking comes forward
            lowp = band(x, 0, 140, 2); up = band(x, 170, 0, 2); g = min(14, np.sqrt(np.mean(lowp ** 2) / np.mean(up ** 2))); x = (.25 if n == 'boat_mid' else .5) * lowp + g * .9 * up
        ring(even(x, w), f'motor/{n}.wav', 1.2, -20)
    wav(level(fade(band(take('398416', .12, 2.1), 35, 7000), .02, .9), -17), 'motor/boat_start.wav')
    wav(level(fade(band(take('398416', 10.5, 12.3), 35, 7000), .25, .3), -20), 'motor/boat_stop.wav')
    wav(level(fade(band(take('437835', 24.6, 28.6), 40, 8000), .15, 1.6), -18), 'motor/plane_start.wav')
