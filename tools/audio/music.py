"""The fantasy music (plan step 13H): python3 tools/audio/music.py <folder with the downloads> game/audio/music
Every piece as loud as the Chopin recordings (integrated loudness, EBU R128), Ogg Vorbis. Sources: game/audio/SOURCES.md."""
import sys, os, re, subprocess
from concurrent.futures import ThreadPoolExecutor
NAMES = 'bards_tale harvest_season exploration minstrel_dance market_day homestead back_to_nature wandering_woodlands rising_moon fairy_lights old_tower_inn field_of_dreams bells_of_winter grip_of_nature first_light'.split()

def loud(f):
    r = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-i', f, '-af', 'ebur128=peak=sample', '-f', 'null', '-'], capture_output=True, text=True).stderr.split('Summary:')[-1]
    return float(re.search(r'I:\s*(-?[\d.]+)', r)[1]), float(re.search(r'Peak:\s*(-?[\d.]+)', r)[1])

if __name__ == '__main__':
    raw, out = sys.argv[1:3]; ch = [os.path.join(out, f) for f in sorted(os.listdir(out)) if re.match(r'(day|night|rain)_.*\.ogg$', f)]
    with ThreadPoolExecutor(4) as e:
        L = list(e.map(loud, ch)); to = sorted(l for l, _ in L)[len(L) // 2]; print(f'the Chopin: {min(L)[0]:.0f} to {max(L)[0]:.0f}, middle {to:.1f} LUFS')
        def one(n):
            f = next(os.path.join(raw, q) for q in os.listdir(raw) if q.rsplit('.', 1)[0] == n); i, p = loud(f); g = min(to - i, -1 - p)
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', f, '-vn', '-map_metadata', '-1', '-af', f'volume={g:.2f}dB', '-ar', '44100', '-c:a', 'libvorbis', '-q:a', '3', os.path.join(out, f'fantasy_{n}.ogg')], check=True); return f'{n} {i:.0f} -> {i + g:.0f} LUFS'
        print(' | '.join(e.map(one, NAMES)))
