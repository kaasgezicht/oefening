"""art/textures.py — the surface detail of the models as one tiling texture array (game/textures/surfaces.png, one 512² layer
per material, stacked downwards; layer = material number − 1, see kit.MATS and game/shaders/model.gdshader).
Each texel: R, G = the height's slope across and up (0.5 = flat, ±SLOPE at 0/1), B = brightness × 0.5 (1.0 → 0.5),
A = joint mask (mortar, gaps). Every pattern repeats exactly over its tile (TILE metres) so the texture wraps without seams.
Run: python3 art/textures.py (a second or two; numpy + PIL)."""
import os
import numpy as np
from PIL import Image

N = 512
SLOPE = 0.6
# tile size (m) per material 1..9: brick, slate, stone, wood, tile, paving, iron, glass, plaster (keep in step with the shader)
TILE = [2.4, 1.6, 1.44, 2.0, 1.0, 1.8, 1.0, 1.0, 2.0]
rng = np.random.default_rng(7)
u = (np.arange(N) + 0.5) / N
X, Y = np.meshgrid(u, u)            # X across, Y up the surface (row j = Y increasing), both 0..1 over the tile

def noise(P, x=X, y=Y, seed=0, Py=None):
    """periodic value noise with P cells across (Py up, default P) over the tile"""
    Q = Py or P; g = np.random.default_rng(seed).random((Q, P))
    fx, fy = x * P, y * Q; ix, iy = np.floor(fx).astype(int), np.floor(fy).astype(int); tx, ty = fx - ix, fy - iy
    tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
    a, b = g[iy % Q, ix % P], g[iy % Q, (ix + 1) % P]; c, d = g[(iy + 1) % Q, ix % P], g[(iy + 1) % Q, (ix + 1) % P]
    return (a + (b - a) * tx) * (1 - ty) + (c + (d - c) * tx) * ty

def fbm(P, seed=0):
    return (0.5 * noise(P, seed=seed) + 0.25 * noise(P * 2, seed=seed + 1) + 0.125 * noise(P * 4, seed=seed + 2)) / 0.875

def cells(nx, ny, offset=0.5, widths=None):
    """running-bond cells: nx per row, ny rows over the tile; returns (distance to the nearest joint in tile units along x and y,
    a random value per cell)"""
    r = np.floor(Y * ny); fy = Y * ny - r
    s = X * nx + r * offset; fs = s - np.floor(s)
    cid = (np.floor(s) % nx) + r * nx
    rv = np.random.default_rng(11).random(int(nx * ny) + nx)[cid.astype(int)]
    return np.minimum(fs, 1 - fs) / nx, np.minimum(fy, 1 - fy) / ny, rv

def layer(k):
    T = TILE[k - 1]; h = np.zeros((N, N)); lum = np.ones((N, N)); joint = np.zeros((N, N))
    if k == 1:   # brick 30 x 10 cm, joints 1.2 cm
        dx, dy, rv = cells(8, 24)
        e = np.minimum(dx * T - 0.006, dy * T - 0.0055)
        joint = 1 - np.clip(e / 0.004, 0, 1); h = (1 - joint) * 0.005
        lum = (0.8 + 0.42 * rv) * (0.9 + 0.18 * fbm(6, 1))
    elif k == 2:   # shingles: 8 rows of 20 cm, 5–7 shingles of random width per row, each thicker at its butt (lower edge), the butts a
        # little ragged, grit in the surface; worn shades per shingle (the roof colour is near black: brightness carries the pattern)
        rows = 8; r = np.floor(Y * rows).astype(int); fy = Y * rows - r
        g = np.random.default_rng(21); cuts = []
        for _ in range(rows):   # widths 0.7–1.3 × the mean, so no slivers; each row shifted at random
            w = g.uniform(0.7, 1.3, int(g.integers(5, 8))); cuts.append(np.sort((np.cumsum(w / w.sum()) + g.random()) % 1))
        dmin = np.ones((N, N)); rv = np.zeros((N, N)); drop = np.zeros((N, N))
        for row in range(rows):
            m = r == row; xs = X[m]; cr = cuts[row]
            d = np.min(np.abs(((xs[:, None] - cr[None, :]) + 0.5) % 1 - 0.5), axis=1)
            idx = np.searchsorted(cr, xs) % len(cr)
            vals = np.random.default_rng(40 + row).random((3, len(cr)))
            dmin[m] = d * T; rv[m] = vals[0][idx]; drop[m] = vals[1][idx] * 0.12
        fyb = (fy - drop) % 1                                   # ragged butts: each shingle hangs a little lower or higher
        h = (1 - fyb) * 0.008 + noise(90, seed=23) * 0.0008     # thick at the butt, thin under the row above; grit
        gap = dmin < 0.006
        h = h - gap * 0.004
        joint = np.maximum(gap * 1.0, np.clip(1 - fyb / 0.07, 0, 1) * 0.85)   # the gaps, and the shadow under each butt
        lum = (0.72 + 0.5 * rv) * (0.9 + 0.2 * fbm(12, 22)) + 0.1 * (noise(128, seed=24) - 0.5)
    elif k == 3:   # ashlar: 4 courses of 36 cm, stones of random length
        r = np.floor(Y * 4); fy = Y * 4 - r
        cut = np.random.default_rng(5).random((4, 6)); cut = np.sort(cut, axis=1)   # 6 joints per course, periodic in x
        lum = np.ones((N, N)); dmin = np.full((N, N), 1.0); rv = np.zeros((N, N))
        for row in range(4):
            m = r == row; xs = X[m]
            d = np.min(np.abs(((xs[:, None] - cut[row][None, :]) + 0.5) % 1 - 0.5), axis=1)
            idx = np.searchsorted(cut[row], xs) % 6
            dmin[m] = d * T; rv[m] = np.random.default_rng(row + 20).random(6)[idx]
        e = np.minimum(dmin, np.minimum(fy, 1 - fy) / 4 * T)
        joint = 1 - np.clip(e / 0.012, 0, 1); h = np.sqrt(np.clip(e / 0.05, 0, 1)) * 0.012 + fbm(8, 3) * 0.003
        lum = (0.86 + 0.24 * rv) * (0.9 + 0.2 * fbm(5, 4))
    elif k == 4:   # wood grain along x
        g = noise(3, seed=6, Py=56); fi = noise(8, seed=7, Py=160)
        lum = 0.78 + 0.32 * g + 0.08 * fi; h = (g - 0.5) * 0.002
    elif k == 5:   # clay
        lum = 0.86 + 0.24 * fbm(6, 8); h = noise(7, seed=9) * 0.003
    elif k == 6:   # flagstones 60 x 45 cm
        dx, dy, rv = cells(3, 4)
        e = np.minimum(dx * T, dy * T); joint = 1 - np.clip(e / 0.012, 0, 1)
        h = np.clip(e / 0.012, 0, 1) * 0.004 + noise(10, seed=10) * 0.002
        lum = (0.84 + 0.28 * rv) * (0.9 + 0.16 * noise(14, seed=11))
    elif k == 7:   # painted iron: a fine orange peel
        lum = 0.92 + 0.12 * noise(20, seed=12); h = noise(32, seed=13) * 0.0006
    elif k == 9:   # plaster
        lum = 0.9 + 0.16 * fbm(6, 14); h = noise(10, seed=15) * 0.003
    # slopes of the height (m per m), wrapping at the edges
    px = T / N
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * px)
    img = np.stack([0.5 + 0.5 * np.clip(gx / SLOPE, -1, 1), 0.5 + 0.5 * np.clip(gy / SLOPE, -1, 1),
                    np.clip(lum * 0.5, 0, 1), np.clip(joint, 0, 1)], -1)
    return (img * 255 + 0.5).astype(np.uint8)

if __name__ == '__main__':
    out = os.path.join(os.path.dirname(__file__), '..', 'game', 'textures'); os.makedirs(out, exist_ok=True)
    Image.fromarray(np.concatenate([layer(k) for k in range(1, 10)], 0), 'RGBA').save(os.path.join(out, 'surfaces.png'), optimize=True)
    print('surfaces.png:', N, 'x', N * 9)
