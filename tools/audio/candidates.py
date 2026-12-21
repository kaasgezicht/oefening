"""tools/audio/candidates.py — fetch candidate ambience recordings for the in-game sound chooser (F3 in the dev tools).
Per situation, it searches Wikimedia Commons, keeps CC0 / public-domain audio files of 40 s–15 min, downloads them, makes a
seamless loop of each (process.py's loop) into game/audio/candidates/<slot>/<n>.ogg, and writes game/audio/candidates/index.json
(file, title, source page, licence). Usage: python3 tools/audio/candidates.py [slot ...] [--per=5]"""
import json, os, subprocess, sys, time, urllib.parse, urllib.request
sys.path.insert(0, os.path.dirname(__file__))
ROOT = os.path.join(os.path.dirname(__file__), '..', '..')
OUT = os.path.join(ROOT, 'game', 'audio', 'candidates'); RAW = os.path.join('/tmp', 'trein-audio-raw')
UA = {'User-Agent': 'TreinGameAudioFetch/1.0 (game ambience; CC0 only)'}
SLOTS = {
    'birds_day': ['dawn chorus birds', 'birdsong meadow', 'songbirds forest', 'bird song garden summer', 'skylark song field'],
    'forest_evening': ['forest evening birds', 'blackbird evening song', 'dusk forest ambience'],
    'wind': ['wind in trees', 'wind grass field', 'wind ambience'],
    'rain': ['rain ambience', 'rain on leaves', 'heavy rain'],
    'sea_shore': ['waves on beach', 'sea waves shore', 'surf beach'],
    'river': ['river ambience', 'river water flowing'],
    'stream': ['brook stream babbling', 'creek water'],
}
PER = int(next((a.split('=')[1] for a in sys.argv if a.startswith('--per=')), 4))

REJECTED = {'File:20090610 0 ambience.ogg'}   # recordings the user turned down: never offered again


def api(params):
    url = 'https://commons.wikimedia.org/w/api.php?' + urllib.parse.urlencode({**params, 'format': 'json'})
    for attempt in range(5):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=30) as r: return json.load(r)
        except Exception as e:
            time.sleep(5 * (attempt + 1))
    return {}

def search(q):
    d = api({'action': 'query', 'generator': 'search', 'gsrsearch': f'{q} filetype:audio', 'gsrnamespace': 6, 'gsrlimit': 25,
             'prop': 'imageinfo', 'iiprop': 'url|mime|extmetadata|size'})
    out = []
    for p in (d.get('query', {}).get('pages', {}) or {}).values():
        ii = (p.get('imageinfo') or [{}])[0]; md = ii.get('extmetadata', {})
        lic = md.get('LicenseShortName', {}).get('value', '')
        if not any(k in lic.lower() for k in ('cc0', 'public domain', 'pd')): continue
        out.append({'title': p['title'], 'url': ii.get('url'), 'page': 'https://commons.wikimedia.org/wiki/' + urllib.parse.quote(p['title'].replace(' ', '_')), 'licence': lic})
    return out

def duration(f):
    r = subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f], capture_output=True, text=True)
    try: return float(r.stdout.strip())
    except ValueError: return 0

def main():
    import process   # loop(): seamless, levelled Ogg loops
    os.makedirs(RAW, exist_ok=True); os.makedirs(OUT, exist_ok=True)
    idx_f = os.path.join(OUT, 'index.json'); idx = json.load(open(idx_f)) if os.path.exists(idx_f) else {}
    slots = [a for a in sys.argv[1:] if not a.startswith('--')] or list(SLOTS)
    for slot in slots:
        got, seen = [], set()
        for q in SLOTS[slot]:
            for c in search(q):
                if len(got) >= PER: break
                if c['title'] in seen or c['title'] in REJECTED: continue
                seen.add(c['title']); ext = os.path.splitext(c['url'])[1]; raw = os.path.join(RAW, f'{slot}_{len(seen)}{ext}')
                try:
                    with urllib.request.urlopen(urllib.request.Request(c['url'], headers=UA), timeout=120) as r, open(raw, 'wb') as fo: fo.write(r.read())
                except Exception as e: print('  skip (download)', c['title'], e); continue
                dur = duration(raw)
                if dur < 40 or dur > 900: print(f'  skip ({dur:.0f} s)', c['title']); continue
                name = f'{slot}/{len(got) + 1}.ogg'; process.RAW = RAW; process.OUT = OUT
                length = min(75, dur - 12)
                try: process.loop(os.path.basename(raw), name, start=min(6, dur * 0.05), length=length)
                except Exception as e: print('  skip (process)', c['title'], e); continue
                got.append({'file': name, 'title': c['title'], 'page': c['page'], 'licence': c['licence'], 'seconds': round(length)})
                print(f'  {slot}: {c["title"]} ({c["licence"]}, {dur:.0f} s)'); time.sleep(1.5)
            time.sleep(1)
        idx[slot] = got; json.dump(idx, open(idx_f, 'w'), indent=1)
        print(f'{slot}: {len(got)} candidates')

if __name__ == '__main__': main()
