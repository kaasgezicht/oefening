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
		readonly WorldParams p; readonly TerrainFn fn; readonly Func<double, double, double> relief; readonly BigMtnFn big; readonly Noise crag, nI, nC; readonly bool PK, MG, sea; readonly double W, mn, mx, ls; readonly List<PeakIsland> IS; readonly List<Bay> BY;
		public LandFn(WorldParams p)
		{
			this.p = p; W = p.worldSize; fn = new TerrainFn(p); relief = ReliefFn(p); PK = p.mapStyle == "peaks"; IS = PK ? PeakIslands(p) : null; big = PK || p.bigMtns > 0 ? new BigMtnFn(p, IS) : null; MG = p.mtnGen >= 2; crag = new Noise(p.seed + 919);
			sea = p.mapStyle is "island" or "islands" or "peaks"; nI = new Noise(p.seed + 777); nC = new Noise(p.seed + 778); ls = Clamp(p.landShare, 0.1, 0.9); BY = CoastBays(p, IS);
			// the lowest and highest of the raw formula, from the same number of points in a world of any size
			const int n = 512; var lo = new double[n]; var hi = new double[n]; Jobs.For(n, j => { lo[j] = 1e9; hi[j] = -1e9; for (int i = 0; i < n; i++) { double v = fn.At((i + 0.5) * W / n, (j + 0.5) * W / n, out _); lo[j] = Math.Min(lo[j], v); hi[j] = Math.Max(hi[j], v); } }); (mn, mx) = (lo.Min(), hi.Max());
		}
		// what changes slowly is worked out every 64 m, on points that belong to the world, and read in between smoothly
		public const int Slow = 5, Step = 8;   // warp x, z, mountain mask, relief, coast
		public void SlowAt(double x, double z, double[] o, int k) { double c = sea ? Coast(x, z) : 1; o[k + 4] = c; var q = fn.Slow(x, z); o[k] = q.dx; o[k + 1] = q.dz; o[k + 2] = q.mm; o[k + 3] = relief?.Invoke(x, z) ?? 1; }
		/// height without the sea, how much of it is big mountain, mountain mask, and the coast mask (1 land, 0 sea)
		public (double h, double bm, double mm, double land) At(double x, double z) { var o = new double[Slow]; SlowAt(x, z, o, 0); return At(x, z, o); }
		public (double h, double bm, double mm, double land) At(double x, double z, ReadOnlySpan<double> slow)
		{
			double land = Clamp(slow[4], 0, 1); if (land <= 1e-6) return (0, 0, 0, 0);
			double h = ShapeHeight(fn.AtSlow(x, z, slow[0], slow[1], slow[2], out double mm), mn, mx, p, mm), bm = 0; if (relief != null) { double f = slow[3]; h *= f; mm *= Smooth(0.3, 0.9, f); }
			if (big != null) { var r = big.At(x, z); if (r.h > 0) { double b = r.h * Smooth(0, W * 0.09, Math.Min(Math.Min(x, z), Math.Min(W - x, W - z))); h += b; if (MG) bm = b; mm = Math.Max(mm, r.m); } }
			if (MG)
			{
				double hh = PK || p.mapStyle == "islands" ? (h - bm) * 0.6 + bm : h, a = Smooth(450, 2300, hh) * Math.Min(240, 0.075 * hh);
				if (a >= 0.5) { double add = a * ((crag.Ridged(x / 760 + 3.1, z / 760 - 1.7, 5, 0.52, 2.1) - 0.42) * 1.7 + crag.Fbm(x / 260 - 5.3, z / 260 + 2.2, 3, 0.5, 2) * 0.35); h += add; bm += add; mm = Math.Max(mm, Smooth(1100, 2000, hh)); }
			}
			return (h, bm, mm, land);
		}
		double Coast(double x, double z)
		{
			double m, wob = nC.Fbm(x / (W * 0.18), z / (W * 0.18), 4, 0.5, 2), r = M.Hypot(x / W - 0.5, z / W - 0.5) * 2;
			if (p.mapStyle == "island") m = 1 - Smooth(0.35 + ls * 0.55, 0.55 + ls * 0.5, r + 0.28 * wob);
			else if (PK)
			{
				m = 0;
				foreach (var q in IS)
				{
					double ddx = x - q.x, ddz = z - q.z; if (Math.Abs(ddx) > q.R * 1.6 || Math.Abs(ddz) > q.R * 1.6) continue;
					double u = (ddx * q.c + ddz * q.s) / q.ex, v = (-ddx * q.s + ddz * q.c) / q.ez; m = Math.Max(m, 1 - Smooth(0.72, 1.0, M.Hypot(u, v) / q.R + 0.3 * wob));
				}
			}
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

	/// the region of `cells` × `cells` from cell (i0, j0) on, with `border` cells more on every side
	public static Region MakeRegion(WorldParams p, LandFn fn, int i0, int j0, int cells, int border)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew(); int n = cells + 2 * border; const float c = Region.C; var R = new Region { I0 = i0 - border, J0 = j0 - border, N = n, H = new float[n * n], Mm = new float[n * n], Depo = new float[n * n], Flow = new float[n * n] };
		var bm = new float[n * n]; var land = new float[n * n]; var D = new float[n * n]; bool sea = p.mapStyle is "island" or "islands" or "peaks", down = p.mapStyle is "islands" or "peaks"; bool dry = false;
		const int S = LandFn.Slow, St = LandFn.Step; int li = (int)Math.Floor(R.I0 / (double)St) - 1, lj = (int)Math.Floor(R.J0 / (double)St) - 1, ln = n / St + 5; var lat = new double[ln * ln * S]; for (int j = 0; j < ln; j++) for (int i = 0; i < ln; i++) fn.SlowAt((li + i) * St * c, (lj + j) * St * c, lat, (j * ln + i) * S);
		static double Cu(double a, double b, double cc, double d, double t) => b + 0.5 * t * (cc - a + t * (2 * a - 5 * b + 4 * cc - d + t * (3 * (b - cc) + d - a)));
		var row = new double[ln * S]; Span<double> slow = stackalloc double[S];
		for (int j = 0; j < n; j++)
		{
			{ double f = (R.J0 + j + 0.5) / St - lj; int b = (int)f; f -= b; for (int k = 0; k < row.Length; k++) row[k] = Cu(lat[(b - 1) * ln * S + k], lat[b * ln * S + k], lat[(b + 1) * ln * S + k], lat[(b + 2) * ln * S + k], f); }
			for (int i = 0; i < n; i++)
			{
				double f = (R.I0 + i + 0.5) / St - li; int b = (int)f; f -= b; for (int u = 0; u < S; u++) slow[u] = Cu(row[(b - 1) * S + u], row[b * S + u], row[(b + 1) * S + u], row[(b + 2) * S + u], f);
				int k = j * n + i; var q = fn.At((R.I0 + i + 0.5) * c, (R.J0 + j + 0.5) * c, slow); R.H[k] = (float)q.h; bm[k] = (float)q.bm; R.Mm[k] = (float)q.mm; land[k] = (float)q.land; D[k] = q.land > 0.5 ? 1e9f : 0; dry |= q.land > 0.2;
			}
		}
		if (sea)
		{
			Chamfer(D, n, c, c * 1.4142f); double sf = Clamp(p.shoreFlat, 0, 2), shoreW = 40 + 380 * sf;
			for (int k = 0; k < n * n; k++)
			{
				double m = land[k], ramp = sf > 0 ? Math.Pow(Smooth(0, shoreW, D[k]), 1.2) : 1, hl = ((R.H[k] - bm[k]) * (down ? 0.6 : 1) + bm[k]) * Smooth(0.45, 1, m) * ramp;
				R.H[k] = (float)Math.Max(0.5, M.Lerp(SeaLevel - 30 - 20 * (1 - m), SeaLevel + 1.5 + hl, Smooth(0.2, 0.7, m))); R.Mm[k] *= (float)(Smooth(0.5, 1, m) * (0.3 + 0.7 * ramp));
			}
		}
		R.MsShape = sw.ElapsedMilliseconds; if (p.erosionOn && dry) Rain(p, R, sea ? SeaLevel : null); R.MsRain = sw.ElapsedMilliseconds - R.MsShape; return R;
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

/// the regions of a world, each made once, when it is asked for, by whoever asks first; read as one land. Near a common edge the two (or four) that meet there are melted
/// together over 256 m, so whatever small difference the rain left between them is nowhere a step
public sealed class RegionSet
{
	public const int Cells = 256, Border = 48, Melt = 16;   // 2 km, 384 m, 128 m to each side
	readonly WorldParams p; public readonly WorldGen.LandFn Fn; readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), Lazy<WorldGen.Region>> all = new(); public int Count => all.Count;
	public RegionSet(WorldParams p) { this.p = p; Fn = new WorldGen.LandFn(p); }
	public WorldGen.Region Get(int ri, int rj) => all.GetOrAdd((ri, rj), k => new Lazy<WorldGen.Region>(() => WorldGen.MakeRegion(p, Fn, k.Item1 * Cells, k.Item2 * Cells, Cells, Border))).Value;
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
	public float Height(float x, float z) { float fx = x / 8 - 0.5f, fz = z / 8 - 0.5f; int i = (int)MathF.Floor(fx), j = (int)MathF.Floor(fz); float u = fx - i, v = fz - j; return (Cell(i, j) * (1 - u) + Cell(i + 1, j) * u) * (1 - v) + (Cell(i, j + 1) * (1 - u) + Cell(i + 1, j + 1) * u) * v; }
}
