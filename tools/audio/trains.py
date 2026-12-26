"""tools/audio/trains.py: the sounds of the trains (game/audio/train) out of the recordings named in game/audio/SOURCES.md. Needs ffmpeg and numpy.
Exhaust beats are cut one by one: LEAD seconds of silence, then the blow at once, so that the game can start a beat to the millisecond (render/TrainSound.cs). Every sound is
levelled by its loudest 50 ms, so that no single one jumps out. Usage: python3 tools/audio/trains.py <dir with <number>.ogg from Freesound> <game/audio>"""
import os, subprocess, sys, numpy as np
sys.path.insert(0, os.path.dirname(__file__)); import process as P
SR, LEAD = P.SR, 0.1

def db(x): return 10 ** (x / 20)
def band(x, lo=0, hi=0, slope=2):
    """gentle filter: below lo and above hi falling off with 6*slope dB an octave"""
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR) + 1e-6; g = np.ones_like(f)
    if lo: g /= np.sqrt(1 + (lo / f) ** (2 * slope))
    if hi: g /= np.sqrt(1 + (f / hi) ** (2 * slope))
    return np.fft.irfft(F * g, len(x))
def loud(x, w=.05):
    n = int(w * SR); c = np.cumsum(np.r_[0, x * x]); return np.sqrt(max((c[n:] - c[:-n]).max(), 1e-12) / n)
def level(x, to): x = x * db(to) / loud(x); p = np.abs(x).max(); return x * min(1, .97 / p)
def wav(x, name):
    os.makedirs(os.path.dirname(os.path.join(P.OUT, name)), exist_ok=True)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-c:a', 'pcm_s16le', '-map_metadata', '-1', '-fflags', '+bitexact', os.path.join(P.OUT, name)], input=np.clip(x, -1, 1).astype(np.float32).tobytes(), check=True)
def take(f, a, b): return P.load(f + '.ogg', 1)[int(a * SR):int(b * SR), 0].astype(float)

def onset(x, at):
    """the moment the blow begins near sample `at`: where a 4 ms level first passes a fifth of the peak"""
    h = int(.004 * SR); a = at - int(.09 * SR); w = x[a:at + int(.12 * SR)]; e = np.sqrt(np.convolve(w * w, np.ones(h) / h, 'same')); return a + int(np.argmax(e > .2 * e.max()))
def beats():
    x = band(take('125211', 44, 62), 45); at = [46.53, 47.49, 48.32, 49.11, 49.84, 50.52, 51.13, 51.76]   # GWR Hall leaving: beats alone, far enough apart
    for i, t in enumerate(at):
        o = onset(x, int((t - 44) * SR)); pre = int(.004 * SR); L = int(.52 * SR); s = x[o - pre:o - pre + L].copy(); t1 = np.arange(L) / SR
        s[:pre] *= np.linspace(0, 1, pre); lead = np.zeros(int(LEAD * SR) - pre)
        hard = s * np.clip((.52 - t1) / .30, 0, 1) ** 1.5
        wav(np.r_[lead, level(hard, -13)], f'train/bark_{i + 1}.wav')
        soft = band(s, 60, 900, 1.5) * np.exp(-t1 / .075) * np.clip((.26 - t1) / .06, 0, 1); soft = soft[:int(.26 * SR)]   # short cut-off: the steam has little pressure left (a duller, shorter puff)
        wav(np.r_[lead, level(soft, -19)], f'train/puff_{i + 1}.wav')

def line():
    """on the line: a wheel over a joint, iron on iron, the coaches rolling, the same on a bridge, a wheel that squeals"""
    x = band(take('470646', 86, 96), 220, 0, 2)
    for i, t in enumerate([88.01, 88.71, 92.11, 94.41]):
        at = int((t - 86) * SR); w = np.abs(x[at - int(.03 * SR):at + int(.03 * SR)]); o = at - int(.03 * SR) + int(np.argmax(w > .4 * w.max())); pre = int(.003 * SR); L = int(.16 * SR); s = x[o - pre:o - pre + L].copy(); s[:pre] *= np.linspace(0, 1, pre); s *= np.exp(-np.arange(L) / SR / .045) * np.clip((L - np.arange(L)) / (.03 * SR), 0, 1)
        s += .5 * np.interp(np.arange(L) * .5, np.arange(L), s)   # (heard from far off the weight of the wheel is lost: the same knock an octave lower under it)
        wav(np.r_[np.zeros(int(LEAD * SR) - pre), level(s, -15)], f'train/joint_{i + 1}.wav')
    x = band(take('640448', 0, 12), 180, 0, 2)
    for i, t in enumerate([2.05, 9.38]):
        o = onset(x, int(t * SR)); L = int(1.1 * SR); s = x[o - 200:o - 200 + L].copy(); s[:200] *= np.linspace(0, 1, 200); s *= np.exp(-np.arange(L) / SR / .28) * np.clip((L - np.arange(L)) / (.3 * SR), 0, 1); wav(level(s, -15), f'train/clank_{i + 1}.wav')
    r = even(band(take('125211', 69.5, 82.5), 60, 1400, 1), .15); loop(r, 'train/roll.wav', 2, -22)
    loop(even(band(band(take('125211', 69.5, 82.5), 80, 260, 2), 0, 260, 2), .15), 'train/hollow.wav', 2, -20)
    loop(even(band(take('640448', 12.9, 15.5), 2300, 3300, 6), .08), 'train/squeal.wav', .8, -24)

def fade(x, a, b): n = len(x); return x * np.clip(np.arange(n) / (a * SR), 0, 1) * np.clip((n - np.arange(n)) / (b * SR), 0, 1)
def stand():
    """at a stand: doors, the guard, a short whistle per engine; the air pump and the injector are put together from the other recordings (none of them alone was found free of rights)"""
    x = band(take('640448', 0, 12), 90, 1500, 1)
    for i, (t, p) in enumerate([(2.05, 1.5), (9.38, 1.3)]):   # a slam: the same iron, shorter, duller
        o = onset(x, int(t * SR)); n = int(.6 * SR); s = np.interp(np.arange(0, n - 1, p), np.arange(n), x[o - 100:o - 100 + n]); s = fade(s, .002, .1) * np.exp(-np.arange(len(s)) / SR / .07); wav(level(s, -17), f'train/door_{i + 1}.wav')
    wav(level(fade(band(take('41347', 1.12, 3.4), 2100, 6500, 6), .03, .25), -17), 'train/guard.wav')
    w = band(take('188240', .1, 1.35), 280, 0, 6); wav(level(fade(w, .03, .4), -15), 'train/toot.wav')
    g = P.load(os.path.join(os.path.abspath(P.OUT), 'sfx/steam_whistle.ogg'), 1)[int(.6 * SR):int(1.7 * SR), 0].astype(float); wav(level(fade(g, .03, .4), -15), 'train/toot_green.wav')
    hiss = band(take('470646', 70.2, 74.6), 500, 6000, 2); x = band(take('125211', 44, 62), 45); o = onset(x, int((49.84 - 44) * SR)); L = int(.78 * SR); t = np.arange(L) / SR   # one double stroke of the pump: thump, breath, thump, breath
    s = np.zeros(L)
    for at, g in ((0, 1), (.36, .8)): k = int(at * SR); q = L - k; s[k:] += g * (band(x[o - 50:o - 50 + q], 60, 420, 2) * np.exp(-t[:q] / .06) * 1.6 + .55 * hiss[k:k + q] / loud(hiss) * loud(x[o:o + L]) * np.clip((t[:q] - .05) / .04, 0, 1) * np.exp(-np.clip(t[:q] - .09, 0, 9) / .06))
    wav(level(fade(s, .003, .06), -19), 'train/pump.wav')
    n = int(4.2 * SR); h = hiss[:n]; t = np.arange(n) / SR   # injector: steam that drags the water along, singing
    s = band(h, 700, 2600, 1) + 5 * band(band(h, 1150, 1300, 8), 1150, 1300, 8) * (1 + .3 * np.sin(2 * np.pi * 5.3 * t)); wav(level(fade(s, .35, .5), -22), 'train/injector.wav')

def smith():
    """in the depot: two strokes of a hammer on iron, silence first"""
    for i, (a, b) in enumerate([(.2, 1.3), (2.53, 3.6)]):
        x = band(take('535513', a, b), 180, 0, 2); o = onset(x, int(.1 * SR)); s = fade(x[o - 90:], .002, .5); wav(level(s, -18), f'train/hammer_{i + 1}.wav')

def loop(x, name, xf, to):
    """x: length + xf seconds; its end runs into its start"""
    X = int(xf * SR); b = x[:-X].copy(); t = np.linspace(0, 1, X); b[:X] = b[:X] * np.sqrt(t) + x[-X:] * np.sqrt(1 - t); r = np.sqrt(np.mean(b * b)); b *= db(to) / r; wav(b, name); return b
def even(x, w=.25):
    """takes the swells and knocks out of a steady noise, so that its loop isn't heard as one"""
    n = int(w * SR); e = np.sqrt(np.convolve(x * x, np.ones(n) / n, 'same')) + 1e-6; return x * np.median(e) / np.maximum(e, np.median(e) * .5)

if __name__ == '__main__':
    P.RAW, P.OUT = sys.argv[1], sys.argv[2]; beats()
    loop(even(band(take('125211', 6.5, 13), 250, 5200, 1)), 'train/simmer.wav', 1.5, -26)          # the same engine at the platform: steam from every joint
    loop(even(band(take('470646', 70.2, 74.6), 700, 9000, 2), .12), 'train/hiss.wav', 1.2, -22)     # steam blowing off close by
    line(); stand(); smith()
    w = band(take('188240', .1, 4.9), 280, 0, 6); n = len(w); w *= np.clip(np.arange(n) / (.03 * SR), 0, 1); f = int(1.6 * SR); w[-f:] *= np.linspace(1, 0, f) ** 2; wav(level(w, -14), 'train/whistle.wav')
