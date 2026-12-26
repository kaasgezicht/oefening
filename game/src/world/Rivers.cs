using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The fresh water of a world made in regions (plan BW3). The coarse map still says where rivers run and how much water they carry; here they become lines: every coarse river cell
// is a point, moved off its square so the line bends like a river, with a width and a water level that only goes down. Lakes are the coarse lakes with a smooth, slightly ragged outline.
// Everything asks here: the regions and the far view cut their beds and banks with it, SampleWater answers with it. A pure function of the place, so neighbouring regions agree
public sealed class Rivers
{
	/// a piece of river some 16 m long: from (X0, Z0) to (X1, Z1), water level S0 → S1, width W0 → W1
	public struct Seg { public float X0, Z0, X1, Z1, S0, S1, W0, W1; public byte Fall; public readonly bool Falls => (Fall & 1) != 0; public readonly bool Brook => (Fall & 2) != 0; }   // Fall: 1 a waterfall, 2 a brook
	public const float Reach = 170, Bucket = 256, Deep = 14;   // how far from the water a bank still follows it
	public Seg[] Segs; readonly int bn; int[] first, items; readonly Terrain T; readonly Noise nz; readonly float depthK; readonly float[] lake, level;   // lake: how much of a coarse cell is lake, smoothed; level: that of the nearest lake
	readonly float sea; readonly int N; readonly float cs;

	public Rivers(Terrain t, Seg[] segs, WorldParams p)
	{
		T = t; Segs = segs; N = t.N; cs = t.cs; sea = t.Sea ?? -1e9f; nz = new Noise(p.seed + 2718); depthK = p.riverDepth; bn = (int)MathF.Ceiling(t.W / Bucket);
		var count = new int[bn * bn + 1]; void Each(int i, Action<int> f) { ref var s = ref segs[i]; float m = Reach + Math.Max(s.W0, s.W1) / 2; int a0 = B(Math.Min(s.X0, s.X1) - m), a1 = B(Math.Max(s.X0, s.X1) + m), b0 = B(Math.Min(s.Z0, s.Z1) - m), b1 = B(Math.Max(s.Z0, s.Z1) + m); for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) f(b * bn + a); }
		for (int i = 0; i < segs.Length; i++) Each(i, k => count[k + 1]++); for (int k = 0; k < bn * bn; k++) count[k + 1] += count[k]; first = count; items = new int[count[^1]]; var at = (int[])count.Clone(); for (int i = 0; i < segs.Length; i++) { int v = i; Each(i, k => items[at[k]++] = v); }
		// the lakes: the coarse mask smoothed twice, and the level of the nearest one carried out over three cells
		var m0 = new float[N * N]; level = new float[N * N]; Array.Fill(level, float.NaN); for (int k = 0; k < N * N; k++) if (T.Shore[k] == 1 && T.Water[k * 4 + 3] > 0 && MathF.Abs(T.Water[k * 4] - sea) > 0.6f) { m0[k] = 1; level[k] = T.Water[k * 4]; }
		bool Salt(int k) => T.Water[k * 4 + 3] > 0 && MathF.Abs(T.Water[k * 4] - sea) <= 0.6f; var bank = new List<int>(); for (int k = 0; k < N * N; k++) if (m0[k] == 1) { int i = k % N, j = k / N; bool by = false; for (int b = -2; b <= 2 && !by; b++) for (int a = -2; a <= 2; a++) if (i + a >= 0 && j + b >= 0 && i + a < N && j + b < N && Salt((j + b) * N + i + a)) { by = true; break; } if (by) bank.Add(k); }
		foreach (int k in bank) m0[k] = 0;   // (between a lake and the sea there is always land)
		var tmp = new float[N * N]; for (int r = 0; r < 2; r++) { Jobs.For(N, j => { for (int i = 0; i < N; i++) tmp[j * N + i] = (m0[j * N + Math.Max(i - 1, 0)] + 2 * m0[j * N + i] + m0[j * N + Math.Min(i + 1, N - 1)]) / 4; }); Jobs.For(N, j => { int u = Math.Max(j - 1, 0) * N, d = Math.Min(j + 1, N - 1) * N; for (int i = 0; i < N; i++) m0[j * N + i] = (tmp[u + i] + 2 * tmp[j * N + i] + tmp[d + i]) / 4; }); } lake = m0;
		for (int r = 0; r < 3; r++) { var from = (float[])level.Clone(); Jobs.For(N, j => { for (int i = 0; i < N; i++) { int k = j * N + i; if (!float.IsNaN(from[k])) continue; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = i + a, z = j + b; if (x < 0 || z < 0 || x >= N || z >= N) continue; float v = from[z * N + x]; if (!float.IsNaN(v) && !(level[k] >= v)) level[k] = v; } } }); }
	}
	int B(float x) => Math.Clamp((int)MathF.Floor(x / Bucket), 0, bn - 1);

	/// how far inside a lake a place is: 0 at the shore, about 0.5 in the middle of a large one, below 0 outside; −1: no lake near
	public float InLake(float x, float z, out float lev)
	{
		int k = Math.Clamp((int)(z / cs), 0, N - 1) * N + Math.Clamp((int)(x / cs), 0, N - 1); lev = level[k]; if (float.IsNaN(lev)) return -1;
		float m = T.Bicubic(lake, x, z); if (m <= 0.02f) return -1; return m - 0.42f + (float)(nz.At(x / 170, z / 170) * 0.09 + nz.At(x / 62 + 9, z / 62) * 0.035) * Math.Min(1, m * 5);
	}

	/// the nearest river to a place: the distance to its water's edge (negative: in the water), level, width and piece
	public bool Nearest(float x, float z, out float edge, out float s, out float w, out int seg, int kind = 0)   // kind: 0 all, 1 only rivers, 2 only brooks
	{
		edge = 1e9f; s = w = 0; seg = -1; int b = B(z) * bn + B(x);
		for (int q = first[b]; q < first[b + 1]; q++) { ref var g = ref Segs[items[q]]; if (kind != 0 && g.Brook != (kind == 2)) continue; float d = Dist(ref g, x, z, out float t), ww = g.W0 + (g.W1 - g.W0) * t; if (d - ww / 2 < edge) { edge = d - ww / 2; s = g.S0 + (g.S1 - g.S0) * t; w = ww; seg = items[q]; } }
		return seg >= 0;
	}
	static float Dist(ref Seg g, float x, float z, out float t) { float ex = g.X1 - g.X0, ez = g.Z1 - g.Z0, l = ex * ex + ez * ez; t = l < 1e-3f ? 0 : Math.Clamp(((x - g.X0) * ex + (z - g.Z0) * ez) / l, 0, 1); float dx = x - g.X0 - ex * t, dz = z - g.Z0 - ez * t; return MathF.Sqrt(dx * dx + dz * dz); }
	public float DepthOf(float w) => depthK * Math.Clamp(w / 8, 0.7f, 2.4f);

	/// fresh water at a place: its level and 1 (2: a waterfall), or 0
	public (float surface, float presence) At(float x, float z)
	{
		if (InLake(x, z, out float lev) > 0) return (lev, 1); return Nearest(x, z, out float e, out float s, out _, out int g) && e < 0 && s > sea - 0.5f ? (s, Segs[g].Falls ? 2 : 1) : (0, 0);
	}

	static float Sm(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
	/// the ground h of the land at (x, z) with the beds and banks of lakes and rivers in it. least: the narrowest a river is cut (a coarse view would lose it)
	public float Carve(float h, float x, float z, float least = 0)
	{
		float q = InLake(x, z, out float lev); bool salt = h < sea;
		if (q > -0.42f)   // (also where the land would lie under the sea: a lagoon has a bank)
		{
			float k = 1 - Sm((MathF.Abs(q) - 0.1f) / 0.25f), t = lev - q * (q > 0 ? 16 : 9); h += (t - h) * k;
			if (q > 0) h = Math.Min(h, lev - Math.Min(q, 0.35f) * 8 - 0.02f); else { float o = lev + Math.Min(-q, 0.3f) * 2.5f + 0.02f; if (h < o) h += (o - h) * (1 - Sm((-q - 0.25f) / 0.17f)); }
		}
		int b = B(z) * bn + B(x); if (first[b] == first[b + 1]) return h;
		float most = 0, sum = 0, all = 0, bed = 1e9f, dam = -1e9f;
		for (int i = first[b]; i < first[b + 1]; i++)
		{
			ref var g = ref Segs[items[i]]; float d = Dist(ref g, x, z, out float t), hw = Math.Max(g.W0 + (g.W1 - g.W0) * t, least) / 2, s = g.S0 + (g.S1 - g.S0) * t; if (d >= hw + Reach) continue;
			if (g.Brook)
			{
				if (least > 0) continue; float o2 = Math.Max(0, d - hw), wd = Math.Clamp(14 + 2.2f * MathF.Abs(h - s), 14, 80), v = 1 - Sm(o2 / wd); if (o2 < 34) dam = Math.Max(dam, s + 0.12f + o2 * 0.02f - 4 * Sm((o2 - 18) / 16)); if (v <= 0) continue;   // (its small bed is cut into the fine ground: Beds)
				float e2 = v * v; e2 *= e2; e2 *= e2; sum += e2 * (s + 0.2f + o2 * 0.06f); all += e2; most = Math.Max(most, v); continue;
			}
			if (d < hw) { float r = d / hw, y = s - DepthOf(hw * 2) * (1 - r * r * r * r) - 0.05f; bed = Math.Min(bed, y); continue; }
			float off = d - hw; if (off < 62) dam = Math.Max(dam, s + 0.12f + off * 0.02f - 4 * Sm((off - 40) / 22)); float wide = Math.Clamp(26 + 2.2f * MathF.Abs(h - s), 26, Reach), u = 1 - Sm(off / wide); if (u <= 0) continue;   // the bank: a low edge, then into the land; a deep valley gets wide sides
			float c = u * u; c *= c; c *= c; sum += c * (s + 0.25f + off * 0.05f); all += c; most = Math.Max(most, u);
		}
		if (bed < 1e8f) return salt || q > 0 ? Math.Min(h, bed) : bed; if (all <= 0 || q > 0) return h;
		float to = sum / all; return salt && to > h ? h : Math.Max(h + (to - h) * most, dam);   // (dam: no ground lower than the water right beside it)
	}

	/// the beds of brooks, too small for the cells of a region: cut into the fine ground (h: its height there)
	public float Beds(float h, float x, float z)
	{
		int b = B(z) * bn + B(x);
		for (int i = first[b]; i < first[b + 1]; i++) { ref var g = ref Segs[items[i]]; if (!g.Brook) continue; float d = Dist(ref g, x, z, out float t), hw = (g.W0 + (g.W1 - g.W0) * t) / 2; if (d >= hw) continue; float r = d / hw, s = g.S0 + (g.S1 - g.S0) * t; if (s > sea + 0.05f) h = Math.Min(h, Math.Max(s - 0.7f * (1 - r * r * r * r), sea + 0.03f)); }   // (not under the level of the sea, or that would stand in it)
		return h;
	}

	/// the river cells of the coarse map as lines. down: the cell each drains into; s: the water level there; wide: its width; end: the level of the lake or sea a river ends in
	public static Seg[] Trace(Terrain T, WorldParams p, byte[] river, int[] down, float[] acc, float[] s, Func<int, double> wide, byte[] fall, Func<int, float> end)
	{
		int N = T.N; float cs = T.cs; var up = new int[N * N]; Array.Fill(up, -1); var cells = new List<int>(); var isEnd = new HashSet<int>(); bool Still(int c) => c >= 0 && river[c] == 0 && T.Water[c * 4 + 3] > 0;
		for (int c = 0; c < N * N; c++) if (river[c] != 0 || Still(c) && down[c] >= 0 && river[down[c]] != 0) { if (river[c] != 0) cells.Add(c); int r = down[c]; if (r >= 0 && (up[r] < 0 || acc[c] > acc[up[r]])) up[r] = c; }
		bool Br(int c) => river[c] == 2; bool arms(int c) => river[c] == 0 && T.Sea is float se && MathF.Abs(level0(c) - se) < 0.05f; float level0(int c) => end(c); int Around(int c) { int x = c % N, z = c / N, n = 0; for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { int i = Math.Clamp(x + a, 0, N - 1), j = Math.Clamp(z + b, 0, N - 1); if (Still(j * N + i) && T.H[j * N + i] < end(j * N + i) - 1) n++; } return n; }
		// a river goes on into the lake or sea it ends in, and starts in the lake it comes from: two cells of still water at either end
		var level = new Dictionary<int, float>(); foreach (int c in cells)
		{
			int r = down[c]; if (r >= 0 && river[r] == 0) { isEnd.Add(r); level[r] = end(r); int q = down[r]; if (Still(r) && Still(q)) { isEnd.Add(q); level[q] = Math.Min(end(q), end(r)); if (up[q] < 0) up[q] = r;
				// a narrow inlet: on along the way the water takes, until there is sea all round
				for (int n = 0; T.Sea is float sl && MathF.Abs(end(q) - sl) < 0.05f && n < 60 && (Around(q) < 24 || n < 1); n++) { int nx = down[q]; if (!Still(nx) || isEnd.Contains(nx)) break; isEnd.Add(nx); level[nx] = Math.Min(end(nx), level[q]); if (up[nx] < 0) up[nx] = q; q = nx; } } }
			int l = up[c]; if (l >= 0 && river[l] == 0) { isEnd.Add(l); level[l] = end(l); }
		}
		// the water lies about a metre under the land beside it (less where it leaves a lake and just before it enters one), and nowhere runs up
		var y = new float[N * N]; var sunk = new float[N * N]; var order = cells.OrderBy(c => acc[c]).ToArray(); foreach (int c in order) { int a = up[c]; sunk[c] = a < 0 ? (Br(c) ? 0.3f : 1.1f) : river[a] == 0 ? 0.15f : Math.Min(Br(c) ? 0.6f : 1.1f, sunk[a] + 0.2f); y[c] = s[c] - sunk[c]; }
		foreach (int c in order) { int r = down[c]; if (r >= 0 && river[r] != 0) y[r] = Math.Min(y[r], y[c]); } for (int k = order.Length - 1; k >= 0; k--) { int c = order[k], r = down[c]; if (r >= 0) y[c] = Math.Max(y[c], river[r] != 0 ? y[r] : level[r]); } foreach (var (c, v) in level) y[c] = v; s = y;
		cells.AddRange(isEnd.Where(c => down[c] >= 0 && level.ContainsKey(c) && (river[down[c]] != 0 && up[down[c]] == c || river[down[c]] == 0 && isEnd.Contains(down[c]))));
		// the points: from the middle of the cells, smoothed along the stream (each with its largest feeder and where it drains to), then set to one side and the other on level ground
		var px = new float[N * N]; var pz = new float[N * N]; var ox = new float[N * N]; var oz = new float[N * N]; var pts = cells.Concat(isEnd).Distinct().ToArray(); foreach (int c in pts) { px[c] = (c % N + 0.5f) * cs; pz[c] = (c / N + 0.5f) * cs; }
		for (int k = 0; k < 5; k++) { foreach (int c in pts) { int a = up[c], b = river[c] != 0 || isEnd.Contains(down[c]) && level.ContainsKey(c) ? down[c] : -1; float x = 0, z = 0; int n = 0; if (a >= 0) { x += px[a]; z += pz[a]; n++; } if (b >= 0) { x += px[b]; z += pz[b]; n++; } ox[c] = n == 2 ? px[c] * 0.5f + x * 0.25f : px[c]; oz[c] = n == 2 ? pz[c] * 0.5f + z * 0.25f : pz[c]; } foreach (int c in pts) { px[c] = ox[c]; pz[c] = oz[c]; } }
		var nz = new Noise(p.seed + 3141); foreach (int c in cells) { int r = down[c]; if (r < 0 || river[c] == 0) continue; float level1 = Math.Clamp(1 - (s[c] - s[r]) / cs * 9, 0.1f, 1), k = 30 * level1, k2 = 95 * level1; double x = px[c] / 420, z = pz[c] / 420, u = px[c] / 1500, v = pz[c] / 1500; ox[c] = px[c] + (float)(nz.At(x, z) * k + nz.At(u + 7, v) * k2); oz[c] = pz[c] + (float)(nz.At(x + 40, z - 17) * k + nz.At(u, v + 31) * k2); } foreach (int c in cells) if (down[c] >= 0 && river[c] != 0) { px[c] = ox[c]; pz[c] = oz[c]; }
		float Wd(int c) => arms(c) && up[c] >= 0 && river[up[c]] != 0 ? Wd(up[c]) * 1.25f : Br(c) ? Math.Clamp(5 + (float)wide(c) * 0.5f, 5.5f, 8) : Math.Clamp((float)wide(c), arms(c) ? 46 : 13, 95); var o = new List<Seg>(cells.Count * 4);
		foreach (int c in cells)
		{
			int r = down[c]; if (r < 0) continue; bool on = river[r] != 0 || river[c] == 0; int a = up[c], e = on && (river[r] != 0 || isEnd.Contains(down[r])) ? down[r] : -1; float s0 = s[c], s1 = Math.Min(s0, s[r]), w0 = Wd(c), w1 = on ? Math.Max(w0, Wd(r)) : w0 * 1.25f; if (on && (up[r] != c || Br(c))) w1 = w0; bool leap = river[c] != 0 && fall[c] != 0 && s0 - s1 > 6; float jump = leap ? Math.Min(0.9f, 25 / (s0 - s1)) : 0, calm = (1 - jump) / 0.75f; float Lv(float t) => s0 + (s1 - s0) * (!leap ? t : t <= 0.5f ? t * calm : t >= 0.75f ? 1 - (1 - t) * calm : 0.5f * calm + (t - 0.5f) * 4 * jump);   // (one leap of at most 25 m, the rest is rapids)   // (a side stream keeps its own width into the river)
			if (e >= 0 && !(river[e] != 0 || isEnd.Contains(e))) e = -1; float ax = a >= 0 && (river[a] != 0 || isEnd.Contains(a)) ? px[a] : 2 * px[c] - px[r], az = a >= 0 && (river[a] != 0 || isEnd.Contains(a)) ? pz[a] : 2 * pz[c] - pz[r], ex = e >= 0 ? px[e] : 2 * px[r] - px[c], ez = e >= 0 ? pz[e] : 2 * pz[r] - pz[c]; const int M = 4; float lx = px[c], lz = pz[c];
			for (int k = 1; k <= M; k++)
			{
				float t = k / (float)M, u = (k - 1) / (float)M, x = Cub(ax, px[c], px[r], ex, t), z = Cub(az, pz[c], pz[r], ez, t); if (k == M) { x = px[r]; z = pz[r]; } o.Add(new Seg { X0 = lx, Z0 = lz, X1 = x, Z1 = z, S0 = Lv(u), S1 = Lv(t), W0 = w0 + (w1 - w0) * u, W1 = w0 + (w1 - w0) * t, Fall = (byte)((leap && k == 3 ? 1 : 0) | (Br(c) ? 2 : 0)) }); lx = x; lz = z;
			}
		}
		return o.ToArray();
	}
	static float Cub(float a, float b, float c, float d, float t) => b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));

	public static float[] Pack(Seg[] s) { var a = new float[s.Length * 9]; for (int i = 0; i < s.Length; i++) { ref var g = ref s[i]; int k = i * 9; a[k] = g.X0; a[k + 1] = g.Z0; a[k + 2] = g.X1; a[k + 3] = g.Z1; a[k + 4] = g.S0; a[k + 5] = g.S1; a[k + 6] = g.W0; a[k + 7] = g.W1; a[k + 8] = g.Fall; } return a; }
	public static Seg[] Unpack(float[] a) { var s = new Seg[a.Length / 9]; for (int i = 0; i < s.Length; i++) { int k = i * 9; s[i] = new Seg { X0 = a[k], Z0 = a[k + 1], X1 = a[k + 2], Z1 = a[k + 3], S0 = a[k + 4], S1 = a[k + 5], W0 = a[k + 6], W1 = a[k + 7], Fall = (byte)a[k + 8] }; } return s; }

	/// which way and how fast the water of a piece runs, for the ripples: slow on level ground, white where it is steep
	public (float x, float z) Flow(int seg) { ref var g = ref Segs[seg]; float dx = g.X1 - g.X0, dz = g.Z1 - g.Z0, l = Math.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)), v = g.Falls ? 2 : Math.Clamp(0.022f + (g.S0 - g.S1) / l * 1.2f, 0.022f, 0.16f); return (dx / l * v, dz / l * v); }
	/// any fresh water within a square of the world (corner and side)?
	public bool Any(float x0, float z0, float side) { for (int b = B(z0); b <= B(z0 + side - 1); b++) for (int a = B(x0); a <= B(x0 + side - 1); a++) if (first[b * bn + a + 1] > first[b * bn + a]) return true; int i0 = Math.Max(0, (int)(x0 / cs) - 1), j0 = Math.Max(0, (int)(z0 / cs) - 1), n = (int)(side / cs) + 2; for (int j = j0; j <= Math.Min(N - 1, j0 + n); j++) for (int i = i0; i <= Math.Min(N - 1, i0 + n); i++) if (lake[j * N + i] > 0.02f) return true; return false; }
	/// the water of a place whether it is above the ground there or not (what is drawn goes on a little under the banks): level, flow, falls; false: none within `margin` metres
	public bool Level(float x, float z, float margin, out float y, out float fx, out float fz, out bool falls, int kind = 1)
	{
		fx = fz = 0; falls = false; float q = InLake(x, z, out y); if (q > 0) return true; float lake1 = y; bool near = Nearest(x, z, out float e, out y, out _, out int g, kind); if (!(near && e < 0) && q > -0.12f && T.Coarse(x, z) > sea + 1) { y = lake1; return true; } if (!near || e > margin) return false; (fx, fz) = Flow(g); falls = Segs[g].Falls; return true;
	}
	/// what water there is at a place, for sounds and the like: 0 none, 1 still (a lake), 2 a river, 3 a brook
	public int Kind(float x, float z) => InLake(x, z, out _) > 0 ? 1 : Nearest(x, z, out float e, out float s, out _, out int g) && e < 2 && s > sea + 0.02f ? Segs[g].Brook ? 3 : 2 : 0;
	/// a brook that comes into the bed of a river or inlet far below it is on its level from there on (its bed is gone: it would hang in the air)
	public void Settle() => Jobs.For(Segs.Length, i => { ref var g = ref Segs[i]; if (g.Brook && Nearest((g.X0 + g.X1) / 2, (g.Z0 + g.Z1) / 2, out float e, out float s, out _, out _, 1) && e < 0 && s < g.S0 - 0.5f) { g.S0 = g.S1 = s; g.Fall = 2; } });
	/// how far outside the drawn water a place lies (m; below 0: in it)
	public float Outside(float x, float z, int kind) { float q = InLake(x, z, out _); if (q > -0.12f) return -q * 90; return Nearest(x, z, out float e, out _, out _, out _, kind) ? e : 99; }
	/// a waterfall within so many metres?
	public bool FallNear(float x, float z, float r) { int b = B(z) * bn + B(x); for (int i = first[b]; i < first[b + 1]; i++) { ref var g = ref Segs[items[i]]; if (g.Falls && Dist(ref g, x, z, out _) < r) return true; } return false; }
	/// how much a river's water follows the tide: 1 at the level of the sea, 0 from 2.5 m above it
	public float Tide(float x, float z, float y) { if (InLake(x, z, out _) > -0.12f) return 0; float t = Math.Clamp((y - sea) / Terrain.TideReach, 0, 1); return 1 - t * t * (3 - 2 * t); }
}
