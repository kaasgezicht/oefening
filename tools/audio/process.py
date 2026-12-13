"""tools/audio/process.py — turn the downloaded CC0 / public-domain recordings (see game/audio/SOURCES.md) into the game's sounds:
ambience loops (a stretch of the recording whose end is crossfaded into its start, so it loops without a seam, levelled to the
same loudness) and one-shots (cut, faded in/out, peak-levelled). Needs ffmpeg, oggenc (vorbis-tools) and numpy.
Usage: python tools/audio/process.py <raw dir> <game/audio>"""
import subprocess, sys, os, numpy as np
RAW, OUT = (sys.argv[1], sys.argv[2]) if __name__ == '__main__' else ('', '')   # (imported by candidates.py: it sets them)
SR = 44100

def load(f, ch):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(RAW, f), '-ac', str(ch), '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, ch).copy()

def save(a, name, q=3):
    os.makedirs(os.path.dirname(os.path.join(OUT, name)), exist_ok=True)
    wav = subprocess.run(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', str(a.shape[1]), '-i', '-', '-c:a', 'pcm_s16le', '-f', 'wav', '-'],
                         input=np.clip(a, -1, 1).astype(np.float32).tobytes(), capture_output=True, check=True).stdout
    subprocess.run(['oggenc', '-Q', '-q', str(q), '-o', os.path.join(OUT, name), '-'], input=wav, check=True)   # (Homebrew's ffmpeg has no Vorbis encoder)

def loop(f, name, start, length, xf=3.0, ch=2, rms_db=-24):
    a = load(f, ch); s, L, X = int(start * SR), int(length * SR), int(xf * SR)
    seg = a[s:s + L + X].copy(); body = seg[:L].copy(); tail = seg[L:L + X]
    t = np.linspace(0, 1, X)[:, None]; body[:X] = body[:X] * np.sqrt(t) + tail * np.sqrt(1 - t)   # equal-power crossfade: end → start
    body *= 10 ** (rms_db / 20) / (np.sqrt(np.mean(body ** 2)) + 1e-9)
    save(body, name)

def shot(f, name, start, end, fade_in=0.02, fade_out=0.6, ch=1, peak=0.9):
    a = load(f, ch)[int(start * SR):int(end * SR)].copy(); n = len(a)
    a[:int(fade_in * SR)] *= np.linspace(0, 1, int(fade_in * SR))[:, None]; fo = min(int(fade_out * SR), n // 2); a[n - fo:] *= np.linspace(1, 0, fo)[:, None]
    a *= peak / (np.abs(a).max() + 1e-9); save(a, name)

if __name__ == '__main__':
    # ambience loops (stereo)
    loop('park_ambience_birds.wav', 'amb/birds_day.ogg', 30, 60)
    loop('park_ambience_river.wav', 'amb/river.ogg', 30, 40)
    loop('park_ambience_wind.wav', 'amb/wind.ogg', 20, 45)
    loop('forest_evening.ogg', 'amb/forest_evening.ogg', 20, 60)
    loop('storm_wind.ogg', 'amb/storm_wind.ogg', 5, 50)
    loop('rain1.ogg', 'amb/rain.ogg', 1, 40, ch=1, rms_db=-22)
    loop('rain_thunder_light.wav', 'amb/rain_light.ogg', 5, 60, rms_db=-24)
    loop('pebble_beach.ogg', 'amb/sea_shore.ogg', 1, 36)
    loop('trickle.wav', 'amb/stream.ogg', 1, 28)
    # one-shots (mono, positioned in 3D)
    for i, (s, e) in enumerate([(4.8, 18), (34.3, 45), (52, 62), (66.5, 84), (87, 101)]): shot('thunderbolts.ogg', f'sfx/thunder_{i + 1}.ogg', s, e, fade_out=2.0)
    shot('steam_whistle.ogg', 'sfx/steam_whistle.ogg', 2.3, 14.2, fade_in=0.05, fade_out=0.8)
    shot('gull1.ogg', 'sfx/gull_1.ogg', 0, 3.4, fade_out=0.3); shot('gull1.ogg', 'sfx/gull_2.ogg', 6.4, 12, fade_out=0.3); shot('herring_gull.mp3', 'sfx/gull_3.ogg', 1, 10, fade_out=0.5)
    shot('garratt_start.ogg', 'sfx/steam_departure.ogg', 0, 30, fade_in=0.2, fade_out=3.0)
    print('done')
