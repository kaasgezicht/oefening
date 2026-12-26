using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Big worlds (plan "Big worlds that look real"): the land made for real, a region at a time, in cells of 8 m, with the generator's own formulas: relief, big mountains,
// crags, coast, then erosion. A region is a pure function of the settings and its place. It is made with a border round it, wide enough that what is left out beyond the border no longer
// matters inside: its neighbour then has the same ground at their common edge. The drops of rain belong to blocks of the world, not to the region, and fall in the same order in every region
public static partial class WorldGen
{
	/// the shaped land before water runs over it, at any point of the world (GenTerrain does the same for a whole grid)
	public sealed class LandFn
	{
		readonly WorldParams p; readonly TerrainFn fn; readonly Func<double, double, double> relief; readonly BigMtnFn big; readonly Noise crag, nI, nC; readonly IsleCoast coast; readonly bool PK, MG, sea; readonly double W, mn, mx, ls; readonly List<PeakIsland> IS; readonly List<Bay> BY;
		public List<PeakIsland> Islands => coast != null ? IS.Where(q => !q.islet && !q.arm).ToList() : IS; public List<BigMountain> Mountains => big?.L; public List<Bay> Bays => BY;
		public LandFn(WorldParams p)
		{
			this.p = p; W = p.worldSize; fn = new TerrainFn(p); relief = ReliefFn(p, 9000); PK = p.mapStyle == "peaks"; IS = PK ? Isles(p) : null; coast = PK ? new IsleCoast(p, IS) : null; big = PK || p.bigMtns > 0 ? new BigMtnFn(p, IS, coast) : null; MG = p.mtnGen >= 2; crag = new Noise(p.seed + 919);
			sea = p.mapStyle is "island" or "islands" or "peaks"; nI = new Noise(p.seed + 777); nC = new Noise(p.seed + 778); ls = Clamp(p.landShare, 0.1, 0.9); BY = PK ? new() : CoastBays(p, IS);
			// the lowest and highest of the raw formula, from the same number of points in a world of any size
			const int n = 512; var lo = new double[n]; var hi = new double[n]; Jobs.For(n, j => { lo[j] = 1e9; hi[j] = -1e9; for (int i = 0; i < n; i++) { double v = fn.At((i + 0.5) * W / n, (j + 0.5) * W / n, out _); lo[j] = Math.Min(lo[j], v); hi[j] = Math.Max(hi[j], v); } }); (mn, mx) = (lo.Min(), hi.Max());
		}
		// what changes slowly is worked out every 64 m, on points that belong to the world, and read in between smoothly
public const int Slow = 5; public const double Step = 64;   // warp x, z, mountain mask, relief, coast
		public void SlowAt(double x, double z, double[] o, int k) { double c = sea ? Coast(x, z) : 1; o[k + 4] = c; var q = fn.Slow(x, z); o[k] = q.dx; o[k + 1] = q.dz; o[k + 2] = q.mm; o[k + 3] = relief?.Invoke(x, z) ?? 1; }
		/// how high the cliff of a cape stands here (m)
		public double Cliff(double x, double z) => Clamp(15 + 22 * crag.Fbm(x / 520 + 11.3, z / 520 - 4.6, 3, 0.5, 2), 3, 34);
		/// height without the sea, how much of it is big mountain, mountain mask, and the coast mask (1 land, 0 sea)
		public (double h, double bm, double mm, double land) At(double x, double z) { var o = new double[Slow]; SlowAt(x, z, o, 0); return At(x, z, o); }
		public (double h, double bm, double mm, double land) At(double x, double z, ReadOnlySpan<double> slow)
		{
			double land = Clamp(slow[4], 0, 1); if (land <= 1e-6) return (0, 0, 0, 0);
			double h = ShapeHeight(fn.AtSlow(x, z, slow[0], slow[1], slow[2], out double mm), mn, mx, p, mm), bm = 0; if (relief != null) { double f = slow[3]; h *= f; mm *= Smooth(0.3, 0.9, f); }
			if (big != null) { var r = big.At(x, z); if (r.h > 0) { double b = r.h * Smooth(0, Math.Min(W * 0.09, 2500), Math.Min(Math.Min(x, z), Math.Min(W - x, W - z))); h += b; if (MG) bm = b; mm = Math.Max(mm, r.m); } }
			if (MG)
			{
				double hh = PK || p.mapStyle == "islands" ? (h - bm) * 0.6 + bm : h, a = Smooth(450, 2300, hh) * Math.Min(240, 0.075 * hh);
				if (a >= 0.5) { double add = a * ((crag.Ridged(x / 760 + 3.1, z / 760 - 1.7, 5, 0.52, 2.1) - 0.42) * 1.7 + crag.Fbm(x / 260 - 5.3, z / 260 + 2.2, 3, 0.5, 2) * 0.35); h += add; bm += add; mm = Math.Max(mm, Smooth(1100, 2000, hh)); }
			}
			return (h, bm, mm, land);
		}
		double Coast(double x, double z)
		{
			if (coast != null) return coast.At(x, z); double m, wob = nC.Fbm(x / (W * 0.18), z / (W * 0.18), 4, 0.5, 2), r = M.Hypot(x / W - 0.5, z / W - 0.5) * 2;
			if (p.mapStyle == "island") m = 1 - Smooth(0.35 + ls * 0.55, 0.55 + ls * 0.5, r + 0.28 * wob);
			else { double n0 = nI.Fbm(x / (W * 0.2) + 3.1, z / (W * 0.2) + 7.7, 3, 0.45, 2.1) * 0.5 + 0.5, thr = 0.53 - (ls - 0.5) * 0.3; m = Smooth(thr - 0.03, thr + 0.09, n0 + 0.05 * wob - 0.1 * Smooth(0.55, 0.95, r)); }
			foreach (var b in BY)
			{
				double ox = x - b.x, oz = z - b.z, al = ox * b.dx + oz * b.dz, ac = -ox * b.dz + oz * b.dx, d = M.Hypot(al < 0 ? al / b.st : al, ac * (1 + 0.35 * Math.Max(0, -al) / b.r)) / b.r;
				if (d < 1.3) m *= Smooth(0.45, 1.15, d + 0.35 * wob);
			}
			return m * Smooth(150, 650, Math.Min(Math.Min(x, z), Math.Min(W - x, W - z)));
		}
	}

	public sealed class Region
	{
		public const float C = 8; public int I0, J0, N; public float[] H, Mm, Depo, Flow; public long MsShape, MsRain;   // (I0, J0: its first cell, border included, counted in cells of 8 m from the corner of the world)
		public float At(int i, int j) => H[(j - J0) * N + i - I0];
	}

	/// the shaped land (coast and all, no rain yet) on n × n cells of c metres, the first at cell (i0, j0) from the corner of the world
	static (float[] H, float[] Mm, bool dry) Shape(WorldParams p, LandFn fn, int i0, int j0, int n, double c, bool wide)
	{
		var H = new float[n * n]; var Mm = new float[n * n]; var bm = new float[n * n]; var land = new float[n * n]; var D = new float[n * n]; bool sea = p.mapStyle is "island" or "islands" or "peaks", down = p.mapStyle is "islands" or "peaks"; bool dry = false;
		void All(int m, Action<int> f) { if (wide) Jobs.For(m, f); else for (int q = 0; q < m; q++) f(q); }
		const int S = LandFn.Slow; double St = Math.Max(LandFn.Step, c); int li = (int)Math.Floor(i0 * c / St) - 1, lj = (int)Math.Floor(j0 * c / St) - 1, ln = (int)(n * c / St) + 5; var lat = new double[ln * ln * S]; All(ln, j => { for (int i = 0; i < ln; i++) fn.SlowAt((li + i) * St, (lj + j) * St, lat, (j * ln + i) * S); });
		static double Cu(double a, double b, double cc, double d, double t) => b + 0.5 * t * (cc - a + t * (2 * a - 5 * b + 4 * cc - d + t * (3 * (b - cc) + d - a)));
		All(n, j =>
		{
			var row = new double[ln * S]; Span<double> slow = stackalloc double[S]; bool any = false;
			{ double f = (j0 + j + 0.5) * c / St - lj; int b = (int)f; f -= b; for (int k = 0; k < row.Length; k++) row[k] = Cu(lat[(b - 1) * ln * S + k], lat[b * ln * S + k], lat[(b + 1) * ln * S + k], lat[(b + 2) * ln * S + k], f); }
			for (int i = 0; i < n; i++)
			{
				double f = (i0 + i + 0.5) * c / St - li; int b = (int)f; f -= b; for (int u = 0; u < S; u++) slow[u] = Cu(row[(b - 1) * S + u], row[b * S + u], row[(b + 1) * S + u], row[(b + 2) * S + u], f);
				int k = j * n + i; var q = fn.At((i0 + i + 0.5) * c, (j0 + j + 0.5) * c, slow); H[k] = (float)q.h; bm[k] = (float)q.bm; Mm[k] = (float)q.mm; land[k] = (float)q.land; D[k] = q.land > 0.5 ? 1e9f : 0; any |= q.land > 0.2;
			}
			if (any) System.Threading.Volatile.Write(ref dry, true);
		});
		if (sea)
		{
			Chamfer(D, n, (float)c, (float)c * 1.4142f); double sf = Clamp(p.shoreFlat, 0, 2), shoreW = 40 + 380 * sf;
			All(n, j =>
			{
				for (int k = j * n; k < j * n + n; k++)
				{
					double m = land[k], ramp = sf > 0 ? Math.Pow(Smooth(0, shoreW, D[k]), 1.2) : 1, hl = ((H[k] - bm[k]) * (down ? 0.6 : 1) + bm[k]) * Smooth(0.45, 1, m) * ramp;
					H[k] = (float)Math.Max(0.5, M.Lerp(SeaLevel - 30 - 20 * (1 - m), SeaLevel + 1.5 + hl, Smooth(0.2, 0.7, m))); Mm[k] *= (float)(Smooth(0.5, 1, m) * (0.3 + 0.7 * ramp));
				}
			});
		}
		return (H, Mm, dry);
	}

	/// the coarse map of a world made in regions: the same land, every cell the mean of four points in it
	public static Terrain CoarseLand(WorldParams p, int nOverride = 0)
	{
		int N = nOverride > 0 ? nOverride : GridN(p); float W = p.worldSize, cs = W / N; var fn = new LandFn(p); var f = Shape(p, fn, 0, 0, 2 * N, cs / 2.0, true); var T = new Terrain { N = N, W = W, cs = cs, H = new float[N * N], Mm = new float[N * N], Islands = fn.Islands, BigMtns = fn.Mountains, Bays = fn.Bays, Sea = p.mapStyle is "island" or "islands" or "peaks" ? SeaLevel : null };
		Jobs.For(N, j => { for (int i = 0; i < N; i++) { int a = 4 * j * N + 2 * i, k = j * N + i; T.H[k] = (f.H[a] + f.H[a + 1] + f.H[a + 2 * N] + f.H[a + 2 * N + 1]) / 4; T.Mm[k] = (f.Mm[a] + f.Mm[a + 1] + f.Mm[a + 2 * N] + f.Mm[a + 2 * N + 1]) / 4; } }); return T;
	}

	/// what the generator did to the coarse map after its first shape (long valleys, beds of lakes and rivers, beaches, the deep sea), smoothed a little: the regions get it too
	static float[] LiftOf(Terrain T, float[] raw)
	{
		int N = T.N; var d = new float[N * N]; for (int k = 0; k < d.Length; k++) d[k] = T.H[k] - raw[k]; var o = new float[N * N];
		Jobs.For(N, j => { int a = Math.Max(j - 1, 0) * N, b = j * N, c = Math.Min(j + 1, N - 1) * N; for (int i = 0; i < N; i++) { int l = Math.Max(i - 1, 0), r = Math.Min(i + 1, N - 1); o[b + i] = (d[a + l] + d[a + r] + d[c + l] + d[c + r] + 2 * (d[a + i] + d[c + i] + d[b + l] + d[b + r]) + 4 * d[b + i]) / 16; } }); return o;
	}

	/// the region of `cells` × `cells` from cell (i0, j0) on; made with `border` cells more on every side, of which `keep` stay. T: the world it is part of (null: the formula alone)
	public static Region MakeRegion(WorldParams p, LandFn fn, Terrain T, int i0, int j0, int cells, int border, int keep)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew(); int n = cells + 2 * border; const float c = Region.C; var s = Shape(p, fn, i0 - border, j0 - border, n, c, false); var R = new Region { I0 = i0 - border, J0 = j0 - border, N = n, H = s.H, Mm = s.Mm, Depo = new float[n * n], Flow = new float[n * n] };
		bool sea = p.mapStyle is "island" or "islands" or "peaks"; if (T?.Lift != null) for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) R.H[j * n + i] += T.Bicubic(T.Lift, (R.I0 + i + 0.5f) * c, (R.J0 + j + 0.5f) * c);
		R.MsShape = sw.ElapsedMilliseconds; if (p.erosionOn && s.dry) { var was = (float[])R.H.Clone(); Rain(p, R, sea ? SeaLevel : null); GiveBack(was, R.H, n); } R.MsRain = sw.ElapsedMilliseconds - R.MsShape;
		Coastline(T, fn, R.H, n, c, (R.I0 + 0.5f) * c, (R.J0 + 0.5f) * c, false);
		// kept: the heights of the region and a strip round it, in steps of 1/64 m (the same from disk as just made)
		int m = cells + 2 * keep, o = border - keep; var h = new float[m * m]; for (int j = 0; j < m; j++) for (int i = 0; i < m; i++) { float v = R.H[(j + o) * n + i + o]; if (T?.Rivers != null) v = T.Rivers.Carve(v, (R.I0 + o + i + 0.5f) * c, (R.J0 + o + j + 0.5f) * c); h[j * m + i] = MathF.Round(v * 64) / 64; }
		R.I0 += o; R.J0 += o; R.N = m; R.H = h; R.Mm = R.Depo = R.Flow = null; return R;
	}

	/// the rain carries ground away (10 m on average): what is lost over some hundreds of metres comes back, so a region stays at the height of the map it belongs to; its valleys and gullies stay
	static void GiveBack(float[] was, float[] h, int n)
	{
		const int r = 20; var d = new float[n * n]; for (int k = 0; k < d.Length; k++) d[k] = was[k] - h[k]; var o = new float[n * n];
		void Blur(float[] a, float[] b, int st, int nx) { for (int l = 0; l < n; l++) { int q = l * nx; double sum = 0; int c = 0; for (int i = 0; i < r; i++) { sum += a[q + i * st]; c++; } for (int i = 0; i < n; i++) { if (i + r < n) { sum += a[q + (i + r) * st]; c++; } if (i - r - 1 >= 0) { sum -= a[q + (i - r - 1) * st]; c--; } b[q + i * st] = (float)(sum / c); } } }
		for (int t = 0; t < 2; t++) { Blur(d, o, 1, n); Blur(o, d, n, 1); } for (int k = 0; k < d.Length; k++) h[k] += d[k];
	}

	/// a square of 2 km as it is seen from afar: 64 × 64 cells of 32 m and one more round it, without rain
	public static float[] MakeFar(WorldParams p, LandFn fn, Terrain T, int ri, int rj)
	{
		const int B = 15, n = 64 + 2 * B; var s = Shape(p, fn, ri * 64 - B, rj * 64 - B, n, 32, false).H; var o = new float[66 * 66];
		if (T != null) { for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) s[j * n + i] += T.Bicubic(T.Lift, (ri * 64 - B + i + 0.5f) * 32, (rj * 64 - B + j + 0.5f) * 32); Coastline(T, fn, s, n, 32, (ri * 64 - B + 0.5f) * 32, (rj * 64 - B + 0.5f) * 32, false); }
		for (int j = 0; j < 66; j++) for (int i = 0; i < 66; i++) { float x = (ri * 64 + i - 0.5f) * 32, z = (rj * 64 + j - 0.5f) * 32, v = s[(j + B - 1) * n + i + B - 1]; if (T != null) { if (T.Rivers != null) v = T.Rivers.Carve(v, x, z, 46); }; o[j * 66 + i] = v; } return o;
	}

	/// the rain of a region: the drops of every block of 32 × 32 cells of the world in turns, blocks beside each other never right after one another, so nothing travels far through the order
	static void Rain(WorldParams p, Region R, double? sea)
	{
		const int B = 32, Turns = 4; int N = R.N; float E = Region.C * 128; var H = R.H; for (int k = 0; k < H.Length; k++) H[k] /= E; var er = new Eroder(p, H, N, R.Flow, R.Depo, sea / E, sea != null ? (sea.Value - 6) / E : -1e9);
		int b0 = Math.DivRem(R.I0, B, out _) - 1, b1 = (R.I0 + N) / B + 1, d0 = R.J0 / B - 1, d1 = (R.J0 + N) / B + 1; int each = (int)Math.Round(p.dropletsPerCell * B * B / Turns);
		for (int turn = 0; turn < Turns; turn++) for (int col = 0; col < 4; col++) for (int bj = d0; bj <= d1; bj++) for (int bi = b0; bi <= b1; bi++)
			{
				if ((bi & 1) + 2 * (bj & 1) != col) continue; var rng = new Rng(unchecked((long)(p.seed * 31 + 7) ^ (bi * 73856093L) ^ (bj * 19349663L) ^ (turn * 83492791L)));
				for (int d = 0; d < each; d++) { double x = (bi + rng.Next()) * B - R.I0, y = (bj + rng.Next()) * B - R.J0; if (x >= 0.5 && y >= 0.5 && x < N - 1.5 && y < N - 1.5) er.Drop(x, y); }
			}
		er.Slide(p.thermalIter, E, sea ?? 0, null); for (int k = 0; k < H.Length; k++) { H[k] *= E; R.Depo[k] *= E; }
	}
}

/// the regions of a world, each made when it is asked for, by whoever asks first; read as one land. Near a common edge the two (or four) that meet there are melted
/// together over 256 m, so whatever small difference the rain left between them is nowhere a step. The regions not used for longest are dropped again; with a folder
/// (`Dir`) they are kept on disk, so a place seen before is there at once
public sealed class RegionSet
{
	public const int Cells = 256, Border = 48, Melt = 16, Max = 384, MaxFiles = 1500;   // 2 km, 384 m, 128 m to each side; 384 regions are 127 MB, 1500 files about 150 MB
	sealed class Slot { public Lazy<WorldGen.Region> R; public long Used; }
	readonly WorldParams p; readonly Terrain T; public readonly WorldGen.LandFn Fn; readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), Slot> all = new(); readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), float[]> far = new(); long clock; int files = -1;
	public int Count => all.Count; public int Made, Read; public string Dir;
	public RegionSet(WorldParams p, Terrain T = null) { this.p = p; this.T = T; Fn = new WorldGen.LandFn(p); }
	public WorldGen.Region Get(int ri, int rj)
	{
		if (!all.TryGetValue((ri, rj), out var s)) { s = all.GetOrAdd((ri, rj), k => new Slot { R = new(() => Load(k.Item1, k.Item2)) }); if (all.Count > Max) Trim(); }
		s.Used = clock; if (MainId == System.Environment.CurrentManagedThreadId && !s.R.IsValueCreated) { var sw = System.Diagnostics.Stopwatch.StartNew(); var r = s.R.Value; Waited(sw.Elapsed.TotalMilliseconds); return r; } return s.R.Value;
	}
	/// the land at this place is made (with the neighbour that melts into it near an edge)
	public bool Has(float x, float z) { const float m = Melt * 8 + 264;   /* (a look at one point makes the page of 256 m round it) */ int a0 = (int)((x - m) / 2048), a1 = (int)((x + m) / 2048), b0 = (int)((z - m) / 2048), b1 = (int)((z + m) / 2048); for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) if (a >= 0 && b >= 0 && a * 2048 < p.worldSize && b * 2048 < p.worldSize && !(all.TryGetValue((a, b), out var s) && s.R.IsValueCreated)) return false; return true; }
	readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), bool> asked = new();
	/// make it on a worker, for whoever comes there soon
	public void Ask(float x, float z) => Ask(x, z, 0);
	public void Ask(float x, float z, float round)
	{
		var k = ((int)(x / 2048), (int)(z / 2048)); if (asked.Count > 3 && round == 0 || !asked.TryAdd(k, true)) return;
		Jobs.Run(() => { try { float m = Melt * 8 + 264 + round; for (int b = (int)((z - m) / 2048); b <= (int)((z + m) / 2048); b++) for (int a = (int)((x - m) / 2048); a <= (int)((x + m) / 2048); a++) if (a >= 0 && b >= 0 && a * 2048 < p.worldSize && b * 2048 < p.worldSize) Get(a, b); } finally { asked.TryRemove(k, out _); } return 0; });
	}
	/// the main thread once play has begun: land made while it waits is a hitch. Who asked for it, how often, and for how long (ms) in all (--stalls, self-test)
	public static int MainId; public static readonly Dictionary<string, (int n, double ms)> Waits = new();
	static void Waited(double ms)
	{
		string who = string.Join(" < ", new System.Diagnostics.StackTrace(2).GetFrames().Select(f => f.GetMethod()).Where(m => m?.DeclaringType != null).Select(m => $"{m.DeclaringType.Name}.{m.Name}").Where(q => !q.StartsWith("RegionSet") && !q.StartsWith("Terrain.") && !q.StartsWith("Grid") && !q.StartsWith("Lazy") && !q.StartsWith("Page")).Take(3));
		var o = Waits.GetValueOrDefault(who); Waits[who] = (o.n + 1, o.ms + ms);
	}
	public static string WaitText() => string.Join("\n", Waits.OrderByDescending(q => q.Value.ms).Select(q => $"land waited for: {q.Value.n}x {q.Value.ms:0} ms {q.Key}"));
	/// drops the regions that were not used for longest (someone reading one just now keeps it: it is only no longer remembered here)
	void Trim() { lock (all) { if (all.Count <= Max) return; clock++; foreach (var q in all.OrderBy(q => q.Value.Used).Take(Max / 8).ToList()) all.TryRemove(q.Key, out _); } }
	WorldGen.Region Load(int ri, int rj)
	{
		System.Threading.Interlocked.Increment(ref clock); var r = FromDisk(ri, rj); if (r != null) { System.Threading.Interlocked.Increment(ref Read); return r; }
		r = WorldGen.MakeRegion(p, Fn, T, ri * Cells, rj * Cells, Cells, Border, Melt); System.Threading.Interlocked.Increment(ref Made); ToDisk(ri, rj, r); return r;
	}
	string PathOf(int ri, int rj) => System.IO.Path.Combine(Dir, $"{ri}_{rj}.bin");
	WorldGen.Region FromDisk(int ri, int rj)
	{
		if (Dir == null) return null; var f = PathOf(ri, rj); if (!System.IO.File.Exists(f)) return null;
		try
		{
			using var z = new System.IO.BinaryReader(new System.IO.BufferedStream(new System.IO.Compression.GZipStream(System.IO.File.OpenRead(f), System.IO.Compression.CompressionMode.Decompress), 1 << 16)); const int m = Cells + 2 * Melt; var h = new float[m * m]; int v = 0;
			for (int k = 0; k < h.Length; k++) { if (k % m == 0) v = k == 0 ? 0 : (int)(h[k - m] * 64); v += z.Read7BitEncodedInt() is var u && (u & 1) != 0 ? -(u >> 1) : u >> 1; h[k] = v / 64f; }
			return new WorldGen.Region { I0 = ri * Cells - Melt, J0 = rj * Cells - Melt, N = m, H = h };
		}
		catch (Exception e) { Log.Warn("land region from disk: " + e.Message); return null; }   // (a broken file: made again)
	}
	void ToDisk(int ri, int rj, WorldGen.Region r)
	{
		if (Dir == null) return;
		try
		{
			if (files < 0) files = System.IO.Directory.CreateDirectory(Dir).GetFiles().Length; if (files >= MaxFiles) return; System.Threading.Interlocked.Increment(ref files); var f = PathOf(ri, rj); var tmp = f + "." + Environment.CurrentManagedThreadId; int m = r.N;
			using (var z = new System.IO.BinaryWriter(new System.IO.BufferedStream(new System.IO.Compression.GZipStream(System.IO.File.Create(tmp), System.IO.Compression.CompressionLevel.Fastest), 1 << 16))) for (int k = 0, v = 0; k < r.H.Length; k++) { if (k % m == 0) v = k == 0 ? 0 : (int)(r.H[k - m] * 64); int q = (int)(r.H[k] * 64), d = q - v; z.Write7BitEncodedInt(d < 0 ? (-d << 1) | 1 : d << 1); v = q; }
			System.IO.File.Move(tmp, f, true);
		}
		catch (Exception e) { Log.Warn("land region to disk: " + e.Message); }
	}
	/// how much the neighbour over the nearest edge counts at a cell, and on which side it lies
	static (int side, float w) Near(int c)
	{
		int q = c & (Cells - 1); float d = q < Cells / 2 ? q + 0.5f : Cells - q - 0.5f; if (d >= Melt) return (0, 0); float t = 0.5f - d / (2 * Melt); return (q < Cells / 2 ? -1 : 1, t * t * (3 - 2 * t));
	}
	/// the height of cell (i, j) of 8 m
	public float Cell(int i, int j)
	{
		int ri = i >> 8, rj = j >> 8; var (sx, wx) = Near(i); var (sz, wz) = Near(j); float h = Get(ri, rj).At(i, j); if (sx == 0 && sz == 0) return h;
		if (sx != 0) h += (Get(ri + sx, rj).At(i, j) - h) * wx; if (sz == 0) return h; float o = Get(ri, rj + sz).At(i, j); if (sx != 0) o += (Get(ri + sx, rj + sz).At(i, j) - o) * wx; return h + (o - h) * wz;
	}
	static float Cub(float a, float b, float c, float d, float t) => b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
	/// the ground at any point, smooth between the cells
	public float Height(float x, float z)
	{
		float fx = x / 8 - 0.5f, fz = z / 8 - 0.5f; int i = (int)MathF.Floor(fx), j = (int)MathF.Floor(fz); float u = fx - i, v = fz - j;
		float R(int b) => Cub(Cell(i - 1, b), Cell(i, b), Cell(i + 1, b), Cell(i + 2, b), u); float h = Cub(R(j - 1), R(j), R(j + 1), R(j + 2), v); return T?.Rivers != null ? T.Rivers.Beds(h, x, z) : h;
	}
	/// a page of the fine ground: n × n cells of cs metres from (x0, z0) on (as Height, every cell of the land read once)
	public float[] Page(float x0, float z0, int n, float cs)
	{
		int i0 = (int)MathF.Floor((x0 + 0.5f * cs) / 8 - 0.5f) - 1, j0 = (int)MathF.Floor((z0 + 0.5f * cs) / 8 - 0.5f) - 1, m = (int)(n * cs / 8) + 5; var a = new float[m * m]; for (int j = 0; j < m; j++) for (int i = 0; i < m; i++) a[j * m + i] = Cell(i0 + i, j0 + j);
		var row = new float[m]; var o = new float[n * n];
		for (int j = 0; j < n; j++)
		{
			float f = (z0 + (j + 0.5f) * cs) / 8 - 0.5f - j0; int b = (int)f; f -= b; for (int i = 0; i < m; i++) row[i] = Cub(a[(b - 1) * m + i], a[b * m + i], a[(b + 1) * m + i], a[(b + 2) * m + i], f);
			for (int i = 0; i < n; i++) { float g = (x0 + (i + 0.5f) * cs) / 8 - 0.5f - i0; int c = (int)g; g -= c; o[j * n + i] = Cub(row[c - 1], row[c], row[c + 1], row[c + 2], g); if (T?.Rivers != null) o[j * n + i] = T.Rivers.Beds(o[j * n + i], x0 + (i + 0.5f) * cs, z0 + (j + 0.5f) * cs); }
		}
		return o;
	}
	/// the ground seen from afar: the same land in cells of 32 m, before the rain (cheap: no region is made for it)
	public float Far(float x, float z)
	{
		float fx = x / 32 - 0.5f, fz = z / 32 - 0.5f; int i = (int)MathF.Floor(fx), j = (int)MathF.Floor(fz), ri = i >> 6, rj = j >> 6; float u = fx - i, v = fz - j; if (!far.TryGetValue((ri, rj), out var a)) far[(ri, rj)] = a = WorldGen.MakeFar(p, Fn, T, ri, rj);
		int k = ((j & 63) + 1) * 66 + (i & 63) + 1; return (a[k] * (1 - u) + a[k + 1] * u) * (1 - v) + (a[k + 66] * (1 - u) + a[k + 67] * u) * v;
	}
}
