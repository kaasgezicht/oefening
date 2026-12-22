#!/usr/bin/env python3
"""tools/views.py <before dir> <after dir> [sheet.png]: compares the pictures of two --views runs (Main.Views.cs).
Per view: the mean difference (of 255), the worst 16 x 16 block and how many blocks differ visibly (mean over 6). The sheet: before, after, difference x8."""
import sys, os
import numpy as np
from PIL import Image
a, b = sys.argv[1:3]; rows = []; bad = 0
for n in sorted(f for f in os.listdir(a) if f.endswith('.png') and os.path.exists(os.path.join(b, f))):
    p, q = [np.asarray(Image.open(os.path.join(d, n)).convert('RGB'), float) for d in (a, b)]
    m = np.abs(p - q).mean(2); h, w = m.shape; bl = m[:h // 16 * 16, :w // 16 * 16].reshape(h // 16, 16, w // 16, 16).mean((1, 3)); over = int((bl > 6).sum()); bad += m.mean() > 1 or over > 0
    y, x = np.unravel_index(bl.argmax(), bl.shape)
    print(f'{n[:-4]:9} mean {m.mean():5.2f}, worst block {bl.max():5.1f} at {x * 16},{y * 16}, visibly different blocks {over} of {bl.size}')
    im = Image.new('RGB', (1440, 300))
    for i, r in enumerate((p, q, np.repeat(np.clip(m * 8, 0, 255)[:, :, None], 3, 2))): im.paste(Image.fromarray(r.astype('uint8')).resize((480, 300)), (480 * i, 0))
    rows.append(im)
if len(sys.argv) > 3 and rows:
    o = Image.new('RGB', (1440, 300 * len(rows)))
    for i, r in enumerate(rows): o.paste(r, (0, 300 * i))
    o.save(sys.argv[3])
sys.exit(1 if bad else 0)
