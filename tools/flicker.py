"""tools/flicker.py — find flicker (z-fighting, sub-pixel speckle) in the frames written by the game's --flicker=<dir> option.
Usage: ~/.local/trein-bpy/bin/python tools/flicker.py <dir> [<dir> ...]   (needs numpy + pillow)
Per view: a, a2 (next frame, same pose: what animates) and b (the camera turned ~0.5 px). A pixel is suspect when it changes
a lot between a and b although a is smooth around it (no edge that the tiny turn could explain) and it does not animate.
Writes <dir>/flicker_vNN.png (the view with suspects in red) for views with suspects and <dir>/flicker.png (all views) and
prints a score per view (suspect pixels per 10 000)."""
import sys, glob, os
import numpy as np
from PIL import Image

def load(p): return np.asarray(Image.open(p).convert('RGB')).astype(np.int16)

def grow(m, r):
    o = m.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            o |= np.roll(np.roll(m, dy, 0), dx, 1)
    return o

def grad(a):
    g = np.zeros(a.shape[:2], np.int16)
    for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1)):
        g = np.maximum(g, np.abs(a - np.roll(np.roll(a, dy, 0), dx, 1)).max(2))
    return g

def main():
    for d in sys.argv[1:]:
        tiles = []
        for pa in sorted(glob.glob(os.path.join(d, 'v*_a.png'))):
            v = os.path.basename(pa)[:3]
            a, a2, b = load(pa), load(pa.replace('_a.png', '_a2.png')), load(pa.replace('_a.png', '_b.png'))
            mv = np.abs(a - b).max(2); an = grow(np.abs(a - a2).max(2) > 8, 2)
            smooth = ~grow(grad(a) > 22, 2) & ~grow(grad(b) > 22, 2)
            sus = (mv > 35) & smooth & ~an
            sus[:90, :] = False   # the top bar (UI is off in shots, but keep the sky edge out)
            # lone pixels are noise; keep suspects with at least 2 suspect neighbours
            nb = sum(np.roll(np.roll(sus, dy, 0), dx, 1).astype(np.int8) for dy in (-1, 0, 1) for dx in (-1, 0, 1)) - sus
            sus &= nb >= 2
            score = sus.sum() * 10000 / sus.size
            img = a.astype(np.uint8).copy(); img[grow(sus, 1)] = (255, 0, 0)
            print(f'{d} {v}: {score:6.1f}  (animated {an.mean() * 100:4.1f} %)')
            t = Image.fromarray(img)
            if score > 0.5: t.save(os.path.join(d, f'flicker_{v}.png'))
            tiles.append(t.resize((t.width // 3, t.height // 3)))
        if tiles:
            w, h = tiles[0].size; cols = 4; rows = (len(tiles) + cols - 1) // cols
            sheet = Image.new('RGB', (w * cols, h * rows))
            for i, t in enumerate(tiles): sheet.paste(t, ((i % cols) * w, (i // cols) * h))
            sheet.save(os.path.join(d, 'flicker.png'))

main()
