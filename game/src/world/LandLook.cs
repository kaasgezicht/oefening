using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Does the land look real? Numbers of the ground as it is drawn (plan BW1), the same for a world of any size, so a big one can be laid beside a small one:
// how steep it is over 8, 32, 128 and 512 m, how much of it lies in hollows without a way out, how many stream beds there are, and how long the water's edge
// runs dead straight along the grid. And the places to look at: a mountain, a valley, a plain, a coast, a river and a lake
public static class LandLook
{
	/// the big shapes of a world: share of land, and of that land the parts that are plain, hills and mountains; the islands of over 1 % of the world: how long they are for their width,
	/// how much longer their coast is than that of a circle of the same area, how many separate peaks (150 m above the pass to a higher one) they carry
	public sealed class Big { public double Land, Plain, Hills, Mountains, Long, Coast, Peaks; public int Islands; public override string ToString() => $"land {Land:P0} (plain {Plain:P0}, hills {Hills:P0}, mountains {Mountains:P0}); {Islands} large islands, {Long:0.0} times as long as wide, coast {Coast:0.0} times a circle's, {Peaks:0.0} peaks each"; }
	public static Big Shapes(Terrain T)
	{
		int N = T.N; float sea = T.Sea ?? -1e9f, c = T.cs; var H = T.H; var B = new Big(); int land = 0, plain = 0, mount = 0;
		for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++) { int k = j * N + i; if (H[k] <= sea + 1) continue; land++; float mn = 1e9f, mx = -1e9f; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { float h = Math.Max(H[k + b * N + a], sea); mn = Math.Min(mn, h); mx = Math.Max(mx, h); } float g = (mx - mn) / (2.4f * c); if (g < 0.03f && H[k] < sea + 180) plain++; else if (g > 0.13f || H[k] > sea + 330) mount++; }
		B.Land = land / (double)(N * N); B.Plain = plain / (double)Math.Max(1, land); B.Mountains = mount / (double)Math.Max(1, land); B.Hills = 1 - B.Plain - B.Mountains;
		var id = new int[N * N]; var st = new Stack<int>(); int n = 0; var peaks = Tops(T, sea);
		for (int k0 = 0; k0 < N * N; k0++)
		{
			if (id[k0] != 0 || H[k0] <= sea + 1) continue; n++; st.Push(k0); id[k0] = n; double m = 0, sx = 0, sz = 0, xx = 0, zz = 0, xz = 0, edge = 0; int tops = 0;
			while (st.Count > 0)
			{
				int k = st.Pop(), i = k % N, j = k / N; m++; sx += i; sz += j; xx += (double)i * i; zz += (double)j * j; xz += (double)i * j; if (peaks.Contains(k)) tops++;
				foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int x = i + a, z = j + b; if (x < 0 || z < 0 || x >= N || z >= N) continue; int q = z * N + x; if (H[q] <= sea + 1) edge++; else if (id[q] == 0) { id[q] = n; st.Push(q); } }
			}
			if (m < N * N * 0.01) continue; B.Islands++; double cx = sx / m, cz = sz / m, vx = xx / m - cx * cx, vz = zz / m - cz * cz, vv = xz / m - cx * cz, d = Math.Sqrt((vx - vz) * (vx - vz) / 4 + vv * vv), mid = (vx + vz) / 2;
			B.Long += Math.Sqrt((mid + d) / Math.Max(1e-6, mid - d)); B.Coast += edge * Math.PI / 4 / (2 * Math.Sqrt(Math.PI * m)); B.Peaks += tops;
		}
		if (B.Islands > 0) { B.Long /= B.Islands; B.Coast /= B.Islands; B.Peaks /= B.Islands; } return B;
	}
	/// the cells that are peaks: land taken from high to low, two hills grow together at the pass between them; the lower one counts if it stands 150 m above it (and 250 m above the sea)
	static HashSet<int> Tops(Terrain T, float sea)
	{
		int N = T.N; var H = T.H; var up = new int[N * N]; Array.Fill(up, -1); var o = new HashSet<int>(); int Root(int k) { while (up[k] != k) k = up[k] = up[up[k]]; return k; }   // (the root of a hill is its top)
		foreach (int k in Enumerable.Range(0, N * N).Where(k => H[k] > sea + 1).OrderByDescending(k => H[k]))
		{
			up[k] = k; int i = k % N, j = k / N;
			for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = i + a, z = j + b; if (x < 0 || z < 0 || x >= N || z >= N || a == 0 && b == 0) continue; int q = z * N + x; if (up[q] < 0) continue; int r = Root(k), s = Root(q); if (r == s) continue; if (H[r] < H[s]) (r, s) = (s, r); if (H[s] - H[k] > 150 && H[s] > sea + 250) o.Add(s); up[s] = r; }
		}
		for (int k = 0; k < N * N; k++) if (up[k] == k && H[k] > sea + 250) o.Add(k); return o;
	}

	/// points on the shore of the sea with the share of sea within 450 m: over a half on a cape, under it in a bay
	public static List<(float x, float z, float open)> Shores(Terrain T, int every = 1)
	{
		int N = T.N, d = Math.Max(2, (int)(450 / T.cs)), n = 0; var o = new List<(float, float, float)>(); if (T.Sea is not float sea) return o; var H = T.H;
		for (int j = d; j < N - d; j++) for (int i = d; i < N - d; i++)
			{
				int k = j * N + i; if (H[k] < sea || !(H[k - 1] < sea || H[k + 1] < sea || H[k - N] < sea || H[k + N] < sea) || n++ % every != 0) continue; int w = 0, a = 0;
				for (int v = -d; v <= d; v++) for (int u = -d; u <= d; u++) if (u * u + v * v <= d * d) { a++; if (H[k + v * N + u] < sea) w++; } o.Add(((i + 0.5f) * T.cs, (j + 0.5f) * T.cs, w / (float)a));
			}
		return o;
	}
	/// how high the ground gets within 70 m of the water at such a point
	public static float Rise(Terrain T, float x, float z, Func<float, float, float> height)
	{
		float sea = T.Sea ?? 0, best = 1e9f, sx = x, sz = z; for (int b = -12; b <= 12; b++) for (int a = -12; a <= 12; a++) { float u = x + a * 8, v = z + b * 8, q = a * a + b * b; if (q < best && height(u, v) < sea) { best = q; sx = u; sz = v; } }
		float top = 0; for (int b = -8; b <= 8; b++) for (int a = -8; a <= 8; a++) if (a * a + b * b <= 72) top = Math.Max(top, height(sx + a * 8, sz + b * 8) - sea); return top;
	}

	public class Numbers
	{
		public int Windows; public double Km2, S8, S32, S128, S512, Pits, Sunk, Streams, Straight, Rough;
		public override string ToString() => FormattableString.Invariant($"steepness over 8 m {S8:0.000}, 32 m {S32:0.000}, 128 m {S128:0.000}, 512 m {S512:0.000}; hollows {Pits:0.0} per km², {Sunk * 100:0.0} % of the land in them; stream beds {Streams:0.00} km per km²; shore dead straight for {Straight:0} m; bends {Rough:0.0000} ({Km2:0} km² in {Windows} pieces)");
	}
	const int M = 256; const float C = 8;   // a piece: 2 × 2 km in cells of 8 m

	/// over `count` pieces with at least 70 % land, picked by the seed
	public static Numbers Measure(Terrain T, int seed, int count = 24, Func<float, float, float> height = null)
	{
		height ??= (x, z) => T.G.Sample0(x, z); var R = new Random(seed); var at = new List<(float x, float z)>(); float span = M * C, sea = T.Sea ?? -1e9f;
		for (int t = 0; t < 20000 && at.Count < count; t++)
		{
			float x = 600 + (float)R.NextDouble() * (T.W - span - 1200), z = 600 + (float)R.NextDouble() * (T.W - span - 1200); int land = 0; if (at.Any(o => MathF.Abs(o.x - x) < span * 0.7f && MathF.Abs(o.z - z) < span * 0.7f)) continue;
			for (int b = 0; b < 12; b++) for (int a = 0; a < 12; a++) if (T.Coarse(x + (a + 0.5f) * span / 12, z + (b + 0.5f) * span / 12) > sea + 2) land++;
			if (land >= 101) at.Add((x, z));
		}
		var all = new Numbers[at.Count]; Jobs.For(at.Count, i => all[i] = Piece(T, at[i].x, at[i].z, height)); var o = new Numbers { Windows = all.Length }; if (all.Length == 0) return o;
		double A(Func<Numbers, double> f) => all.Sum(q => f(q) * q.Km2) / all.Sum(q => q.Km2);
		o.Km2 = all.Sum(q => q.Km2); o.S8 = A(q => q.S8); o.S32 = A(q => q.S32); o.S128 = A(q => q.S128); o.S512 = A(q => q.S512); o.Pits = A(q => q.Pits); o.Sunk = A(q => q.Sunk); o.Streams = A(q => q.Streams); o.Rough = A(q => q.Rough);
		var sh = all.Where(q => q.Straight > 0).ToList(); o.Straight = sh.Count > 0 ? sh.Average(q => q.Straight) : 0; return o;
	}

	public static Numbers Piece(Terrain T, float x0, float z0, Func<float, float, float> height)
	{
		var h = new float[M * M]; var wet = new bool[M * M]; float sea = T.Sea ?? -1e9f; int land = 0;
		for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) { float x = x0 + (i + 0.5f) * C, z = z0 + (j + 0.5f) * C; int k = j * M + i; h[k] = height(x, z); var w = T.SampleWater(x, z); wet[k] = w.presence > 0 && w.surface > h[k] || h[k] < sea; if (!wet[k]) land++; }
		var o = new Numbers { Km2 = Math.Max(1, land) * C * C / 1e6 }; double Steep(int d) { double s = 0; int n = 0; for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) { int k = j * M + i; if (wet[k]) continue; if (i + d < M && !wet[k + d]) { s += Math.Abs(h[k + d] - h[k]); n++; } if (j + d < M && !wet[k + d * M]) { s += Math.Abs(h[k + d * M] - h[k]); n++; } } return n > 0 ? s / n / (d * C) : 0; }
		o.S8 = Steep(1); o.S32 = Steep(4); o.S128 = Steep(16); o.S512 = Steep(64);
		{ double s = 0; int n = 0; for (int j = 1; j < M - 1; j++) for (int i = 1; i < M - 1; i++) { int k = j * M + i; if (wet[k]) continue; s += Math.Abs(h[k - 1] + h[k + 1] + h[k - M] + h[k + M] - 4 * h[k]) / C; n++; } o.Rough = n > 0 ? s / n : 0; }
		// water runs down: fill the hollows from the edge and from open water; what had to be filled has no way out by itself
		var f = new float[M * M]; var done = new bool[M * M]; var from = new int[M * M]; var order = new List<int>(M * M); var q = new PriorityQueue<int, float>();
		for (int k = 0; k < M * M; k++) { from[k] = -1; int i = k % M, j = k / M; if (wet[k] || i == 0 || j == 0 || i == M - 1 || j == M - 1) { f[k] = h[k]; done[k] = true; q.Enqueue(k, h[k]); } }
		while (q.TryDequeue(out int k, out _))
		{
			order.Add(k); int i = k % M, j = k / M;
			for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int u = i + a, v = j + b; if (u < 0 || v < 0 || u >= M || v >= M) continue; int n = v * M + u; if (done[n]) continue; done[n] = true; from[n] = k; f[n] = Math.Max(h[n], f[k]); q.Enqueue(n, f[n]); }
		}
		int sunk = 0, pits = 0; for (int k = 0; k < M * M; k++) if (!wet[k] && f[k] - h[k] > 0.3f) { sunk++; int i = k % M, j = k / M; bool low = true; for (int b = -1; b <= 1 && low; b++) for (int a = -1; a <= 1; a++) { int u = i + a, v = j + b; if ((a != 0 || b != 0) && u >= 0 && v >= 0 && u < M && v < M && (h[v * M + u] < h[k] || h[v * M + u] == h[k] && v * M + u < k)) { low = false; break; } } if (low) pits++; }
		o.Sunk = sunk / (double)Math.Max(1, land); o.Pits = pits / o.Km2;
		// a stream bed: more than 4 ha of land drains through it and it is cut in, lower than the ground 16 m to both sides
		var acc = new float[M * M]; for (int t = order.Count - 1; t >= 0; t--) { int k = order[t]; acc[k] += 1; if (from[k] >= 0) acc[from[k]] += acc[k]; }
		int beds = 0; for (int j = 2; j < M - 2; j++) for (int i = 2; i < M - 2; i++) { int k = j * M + i; if (wet[k] || acc[k] < 40000 / (C * C) || f[k] - h[k] > 0.3f) continue; bool Cut(int d) => Math.Min(h[k - d], h[k + d]) - h[k] > 0.25f; if (Cut(2) || Cut(2 * M) || Cut(2 * M + 2) || Cut(2 * M - 2)) beds++; }
		o.Streams = beds * C / 1000 / o.Km2;
		// the water's edge: how long it goes on in one straight line along the grid, averaged over its length
		double len = 0, sum = 0; void Run(int n) { if (n == 0) return; len += n; sum += (double)n * n; }
		for (int j = 0; j < M - 1; j++) { int r = 0, c = 0; for (int i = 0; i < M; i++) { bool a = wet[j * M + i] != wet[(j + 1) * M + i]; if (a) r++; else { Run(r); r = 0; } bool b = wet[i * M + j] != wet[i * M + j + 1]; if (b) c++; else { Run(c); c = 0; } } Run(r); Run(c); }
		o.Straight = len > 40 ? sum / len * C : 0; return o;
	}

	/// places to look at, the same kind in every world: where to look and from which side the land rises
	public static List<(string name, float x, float z)> Places(Terrain T)
	{
		int N = T.N; float cs = T.cs, sea = T.Sea ?? 0; var H = T.H; var o = new List<(string, float, float)>(); float X(int k) => (k % N + 0.5f) * cs; float Z(int k) => (k / N + 0.5f) * cs; int e = Math.Max(4, (int)(900 / cs)), st = Math.Max(1, (int)(48 / cs));
		(int k, float v) Best(Func<int, float> f) { int bk = -1; float bv = -1e9f; for (int j = e; j < N - e; j += st) for (int i = e; i < N - e; i += st) { int k = j * N + i; float v = f(k); if (v > bv) { bv = v; bk = k; } } return (bk, bv); }
		// the ground round a cell: lowest, highest, share of water, within r metres
		(float lo, float hi, float wet) Round(int k, float r) { int d = Math.Max(1, (int)(r / cs)), s = Math.Max(1, d / 6), n = 0, w = 0; float lo = 1e9f, hi = -1e9f; for (int b = -d; b <= d; b += s) for (int a = -d; a <= d; a += s) { int q = k + b * N + a; if (q < 0 || q >= N * N) continue; n++; if (T.Water[q * 4 + 3] > 0) w++; lo = Math.Min(lo, H[q]); hi = Math.Max(hi, H[q]); } return (lo, hi, w / (float)n); }
		bool Land(int k) => T.Water[k * 4 + 3] <= 0 && H[k] > sea + 2; bool Fresh(int k) => T.Water[k * 4 + 3] > 0 && T.Water[k * 4] > sea + 1.5f; bool Runs(int k) => MathF.Abs(T.Water[k * 4 + 1]) + MathF.Abs(T.Water[k * 4 + 2]) > 0.05f;
		void Put(string n, (int k, float v) b) { if (b.k >= 0 && b.v > -1e8f) o.Add((n, X(b.k), Z(b.k))); }
		Put("mountain", Best(k => H[k] + 200 * T.Mm[k]));
		Put("valley", Best(k => { if (!Land(k) || H[k] < sea + 25) return -1e9f; var r = Round(k, 700); return r.hi - H[k] - 3 * (H[k] - r.lo) - 300 * r.wet; }));
		Put("plain", Best(k => { if (!Land(k)) return -1e9f; var r = Round(k, 800); return -(r.hi - r.lo) - 400 * r.wet - 0.2f * MathF.Abs(H[k] - sea - 25); }));
		Put("coast", Best(k => { if (!Land(k) || H[k] > sea + 12) return -1e9f; var r = Round(k, 800); return -400 * MathF.Abs(r.wet - 0.5f) + Math.Min(120, r.hi - sea); }));
		Put("river", Best(k => Fresh(k) && Runs(k) && T.Acc != null ? MathF.Log(1 + T.Acc[k] * cs * cs) * 20 - 200 * Round(k, 400).wet : -1e9f));
		Put("lake", Best(k => { if (!Fresh(k) || Runs(k)) return -1e9f; var r = Round(k, 500); return -300 * MathF.Abs(r.wet - 0.45f) + 0.1f * Math.Min(200, r.hi - r.lo); })); return o;
	}
}

/// a shaded map straight from the ground: colours by height, light from the north-west, water blue by depth. No game needed
public static class LandMap
{
	public static Godot.Image Draw(Terrain T, float x0, float z0, float span, int n, Func<float, float, float> height = null, Func<float, float, (float surface, float presence)> water = null)
	{
		height ??= (x, z) => T.G.Sample0(x, z); water ??= (x, z) => T.SampleWater(x, z); var img = Godot.Image.CreateEmpty(n, n, false, Godot.Image.Format.Rgb8); float c = span / n, sea = T.Sea ?? -1e9f; var h = new float[(n + 1) * (n + 1)]; var buf = new byte[n * n * 3];
		Jobs.For(n + 1, j => { for (int i = 0; i <= n; i++) h[j * (n + 1) + i] = height(x0 + (i + 0.5f) * c, z0 + (j + 0.5f) * c); });
		Jobs.For(n, j =>
		{
			for (int i = 0; i < n; i++)
			{
				int k = j * (n + 1) + i; float y = h[k], gx = (h[k + 1] - y) / c, gz = (h[k + n + 1] - y) / c, sh = Math.Clamp(0.85f - (gx + gz) * 0.75f, 0.35f, 1.35f), slope = MathF.Sqrt(gx * gx + gz * gz); var w = water(x0 + (i + 0.5f) * c, z0 + (j + 0.5f) * c); float s = w.presence > 0 ? w.surface : sea; Godot.Color q;
				if (y < s) q = new Godot.Color(0.45f, 0.75f, 0.9f).Lerp(new Godot.Color(0.1f, 0.3f, 0.55f), Math.Clamp((s - y) / 25, 0, 1));
				else { float u = y - Math.Max(0, sea); q = new Godot.Color(0.52f, 0.7f, 0.36f).Lerp(new Godot.Color(0.62f, 0.58f, 0.4f), Math.Clamp(u / 350, 0, 1)).Lerp(new Godot.Color(0.55f, 0.53f, 0.5f), Math.Clamp(slope * 1.4f - 0.5f, 0, 1)).Lerp(new Godot.Color(1, 1, 1), Math.Clamp((u - 750) / 200, 0, 1)); q = new Godot.Color(q.R * sh, q.G * sh, q.B * sh); }
				int o = (j * n + i) * 3; buf[o] = (byte)Math.Clamp(q.R * 255, 0, 255); buf[o + 1] = (byte)Math.Clamp(q.G * 255, 0, 255); buf[o + 2] = (byte)Math.Clamp(q.B * 255, 0, 255);
			}
		});
		img.SetData(n, n, false, Godot.Image.Format.Rgb8, buf); return img;
	}
}
