#!/usr/bin/env python3
"""Reads a bench run (bench/runs/<dir>/bench-<size>.csv), prints avg fps, 1 % low, worst frame and the average cost per system for
each phase, and the change against bench/baseline.json; --set stores this run as the baseline and rewrites bench/BASELINE.md."""
import csv, json, os, sys, glob, datetime, platform

run = sys.argv[1]; set_ = '--set' in sys.argv; nobase = '--nobase' in sys.argv;   # --nobase: another renderer or settings, no comparison
rev = sys.argv[sys.argv.index('--rev') + 1] if '--rev' in sys.argv else '?'
root = os.path.join(os.path.dirname(__file__), '..', 'bench'); base_f = os.path.join(root, 'baseline.json')

def stats(path):
    ph = {}
    with open(path) as f:
        for r in csv.reader(f):
            if not r or r[0].startswith('#') or r[0] == 'phase': continue
            p = ph.setdefault(r[0], {'ms': [], 'sys': {}})
            p['ms'].append(float(r[2]))
            for kv in (r[8].split() if len(r) > 8 else []):
                k, _, v = kv.rpartition(':')
                if k and not k.startswith(('c:', 'job:')): p['sys'][k] = p['sys'].get(k, 0) + float(v)
    out = {}
    for k, p in ph.items():
        ms = sorted(p['ms'], reverse=True); n = len(ms); low = sum(ms[:max(1, n // 100)]) / max(1, n // 100)
        out[k] = {'fps': round(1000 / max(1e-3, sum(ms) / n), 1), 'low': round(1000 / max(1e-3, low), 1), 'worst': round(ms[0], 1), 'over33': sum(1 for m in ms if m > 33),
                  'frames': n, 'sys': {s: round(v / n, 2) for s, v in sorted(p['sys'].items(), key=lambda q: -q[1])[:6]}}
    return out

cur = {os.path.basename(f)[6:-4]: stats(f) for f in sorted(glob.glob(os.path.join(run, 'bench-*.csv')))}
base = json.load(open(base_f)) if os.path.exists(base_f) and not nobase else None
for size, phases in cur.items():
    print(f'\n{int(size) // 1024} km world')
    for ph, s in phases.items():
        line = f"  {ph:6} {s['fps']:6.1f} fps  1% {s['low']:5.1f}  worst {s['worst']:6.1f} ms  >33ms {s['over33']:3}"
        b = base and base['runs'].get(size, {}).get(ph)
        if b:
            d = (s['fps'] - b['fps']) / b['fps'] * 100; dl = (s['low'] - b['low']) / b['low'] * 100
            line += f"   vs base {d:+5.1f} % avg, {dl:+5.1f} % 1% low" + ('   <-- worse' if d < -10 or dl < -15 else '')
        print(line + '   ' + ', '.join(f'{k} {v}' for k, v in s['sys'].items()))
if set_:
    data = {'date': datetime.date.today().isoformat(), 'rev': rev, 'machine': platform.machine() + ' ' + platform.node(), 'runs': cur}
    os.makedirs(root, exist_ok=True); json.dump(data, open(base_f, 'w'), indent=1)
    with open(os.path.join(root, 'BASELINE.md'), 'w') as f:
        f.write(f"# Benchmark baseline\n\n{data['date']}, commit {rev}, {data['machine']}. `tools/bench.sh` compares against this; "
                "`tools/bench.sh --set` replaces it. Camera at game speeds (zoom 15 m–6 km, train 40 m/s, plane 80 m/s, map drag 300 m/s, "
                "orbit, high pass 300 m/s at 3 km), vsync off, 1280×800, mobile renderer. Compare runs of one session only (the M1 Air "
                "throttles: the same commit gave 150 and 75 fps on different runs).\n")
        for size, phases in cur.items():
            f.write(f"\n## {int(size) // 1024} km world\n\n| phase | avg fps | 1 % low | worst ms | frames > 33 ms | biggest costs (ms a frame) |\n|---|---|---|---|---|---|\n")
            for ph, s in phases.items():
                f.write(f"| {ph} | {s['fps']} | {s['low']} | {s['worst']} | {s['over33']} | {', '.join(f'{k} {v}' for k, v in s['sys'].items())} |\n")
        for size in cur:
            sm = os.path.join(run, f'summary-{size}.txt')
            if os.path.exists(sm):
                extra = [l.strip() for l in open(sm) if l.startswith(('triangles', 'nodes'))]
                if extra: f.write(f"\n{int(size) // 1024} km, end of run: " + '; '.join(extra) + '\n')
    print(f'\nbaseline set: {base_f}')
