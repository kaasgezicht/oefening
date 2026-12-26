using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// World generation, ported from the web version (js/gen.js) step for step: terrain → big mountains → coast → erosion → lakes,
// rivers, waterfalls and streams → shores → data maps → trees, bushes, rocks. Pure functions of the settings (seeded); runs on a
// worker thread and reports progress through Progress(fraction, label).
public static partial class WorldGen
{
	public const float SeaLevel = 40;
	static double Smooth(double a, double b, double x) => M.Smooth(a, b, x);
	static double Clamp(double x, double a, double b) => M.Clamp(x, a, b);

	public static Terrain Generate(WorldParams p, Action<float, string> progress = null)
	{
		progress ??= (_, _) => { };
		var sw = System.Diagnostics.Stopwatch.StartNew();
		bool real = p.landGen >= 1 && p.worldSize / GridN(p) > 8.01f; var T = real ? CoarseLand(p) : GenTerrain(p, (f, l) => progress(f * 0.3f, l)); var raw = real ? (float[])T.H.Clone() : null;
		T.Stats["terrain ms"] = sw.ElapsedMilliseconds;
		if (p.erosionOn) GenErosion(p, T, (f, l) => progress(0.3f + f * 0.35f, l));
		T.Stats["erosion ms"] = sw.ElapsedMilliseconds;
		GenWater(p, T, (f, l) => progress(0.65f + f * 0.2f, l));
		FlattenShores(p, T);
		if (p.deepGen >= 1) { long t0 = sw.ElapsedMilliseconds; T.Stats["trenches"] = DeepSea(p, T); T.Stats["deep ms"] = sw.ElapsedMilliseconds - t0; }
		float[] before = null; if (real) { EvenInlets(T); T.Open = OpenSea(T); before = (float[])T.H.Clone(); Coastline(T, new LandFn(p), T.H, T.N, T.cs, T.cs / 2, T.cs / 2, true); }
		T.Stats["water ms"] = sw.ElapsedMilliseconds;
		if (real) T.Cover = new LandCover(T, p); GenMaps(T);
		GenVegetation(p, T, (f, l) => progress(0.85f + f * 0.15f, l));
		if (real) { var fin = T.H; T.H = before; T.Lift = LiftOf(T, raw); T.H = fin; T.Land = new RegionSet(p, T); }
		T.MakeGrid(p.seed);   // the fine ground over it: earthworks are cut in there, H stays as generated
		T.Stats["total ms"] = sw.ElapsedMilliseconds;
		progress(1, "Done");
		return T;
	}

	// ---- the raw (un-normalised) height at world x, z
	sealed class TerrainFn
	{
		readonly WorldParams p; readonly Noise n1, n2, n3, n4, n5; readonly double tc, ts;
		public TerrainFn(WorldParams p)
		{
			this.p = p; int s = p.seed; n1 = new Noise(s); n2 = new Noise(s + 101); n3 = new Noise(s + 202); n4 = new Noise(s + 303); n5 = new Noise(s + 404);
			double ta = new Rng((long)s * 13 + 1).Next() * Math.PI * 2; tc = Math.Cos(ta); ts = Math.Sin(ta);
		}
		public double At(double x, double z, out double mmOut)
		{
			double W = p.worldSize, fs = p.featureScale, px = x / fs, pz = z / fs;
			if (p.warp > 0) { double wx = n2.Fbm(px * 0.6 + 5.2, pz * 0.6 + 1.3, 4, 0.5, 2), wz = n3.Fbm(px * 0.6 + 8.3, pz * 0.6 + 2.8, 4, 0.5, 2); px += p.warp * wx; pz += p.warp * wz; }
			return Body(x, z, px, pz, Smooth(0.30, 0.72, n4.Fbm(px * 0.42 + 11.1, pz * 0.42 + 7.7, 3, 0.5, 2) * 0.5 + 0.5 + (p.mountains - 0.5) * 0.9), out mmOut);
		}
		/// the part that changes slowly from place to place: how far the place is warped, and the mountain mask there
		public (double dx, double dz, double mm) Slow(double x, double z)
		{
			double fs = p.featureScale, px = x / fs, pz = z / fs, wx = 0, wz = 0; if (p.warp > 0) { wx = p.warp * n2.Fbm(px * 0.6 + 5.2, pz * 0.6 + 1.3, 4, 0.5, 2); wz = p.warp * n3.Fbm(px * 0.6 + 8.3, pz * 0.6 + 2.8, 4, 0.5, 2); } px += wx; pz += wz;
			return (wx, wz, n4.Fbm(px * 0.42 + 11.1, pz * 0.42 + 7.7, 3, 0.5, 2));
		}
		public double AtSlow(double x, double z, double dx, double dz, double mm, out double mmOut) => Body(x, z, x / p.featureScale + dx, z / p.featureScale + dz, Smooth(0.30, 0.72, mm * 0.5 + 0.5 + (p.mountains - 0.5) * 0.9), out mmOut);
		double Body(double x, double z, double px, double pz, double mm, out double mmOut)
		{
			double W = p.worldSize, bas = n1.Fbm(px, pz, p.octaves, p.roughness, p.lacunarity) * 0.5 + 0.5;
			double r = n5.Ridged(px * 1.05 + 3.3, pz * 1.05 + 9.1, p.octaves, p.roughness, p.lacunarity);
			double e = Math.Min(Math.Min(x, W - x), Math.Min(z, W - z)) / W;
			double gap = Smooth(0.25, 0.6, n3.At(x / W * 3.1 + 17.3, z / W * 3.1 + 4.1) * 0.5 + 0.5);
			double em = (e < 0 ? 1 : Smooth(0.2, 0.0, e)) * gap;
			mm = Math.Max(mm, em * p.edgeMountains);
			double h = bas * 0.42 + mm * Math.Pow(r, p.ridgeSharp) * 0.8 + mm * 0.1;
			h += p.edgeMountains * em * 0.25;
			h += p.tilt * 0.35 * ((x - W / 2) * tc + (z - W / 2) * ts) / W;
			mmOut = mm;
			return h;
		}
	}

	// ---- Mountain islands: where the islands are, how big, and the peak on each
	public static List<PeakIsland> PeakIslands(WorldParams p)
	{
		double W = p.worldSize; var L = new List<PeakIsland>();
		var rng = new Rng((long)p.seed * 131 + 17);
		Func<double> HF = () => p.mtnGen >= 2 ? 0.8 + rng.Next() * 0.2 : 0.62 + rng.Next() * 0.48;
		double ls = Clamp(p.landShare, 0.1, 0.97), area = (W / 1000) * (W / 1000);
		int want = (int)Clamp(Math.Round(area / 10 * (1.3 - ls * 1.0)), 1, Math.Round(16 * (1.45 - ls)));
		double frac = 0.06 + ls * 0.68, Rm = W * Math.Sqrt(frac / (2.32 * want));
		if (p.islandGen == 1) { ls = Clamp(p.landShare, 0.1, 0.9); want = (int)Clamp(Math.Round(area / 10 * (0.6 + ls * 0.8)), 2, 16); }
		for (int tries = 0; tries < (p.islandGen == 1 ? 600 : 900) && L.Count < want; tries++)
		{
			double R;
			if (p.islandGen == 1) R = Math.Min(W * 0.32, (900 + rng.Next() * 800) * (0.75 + ls * 0.5));
			else { double sh = Math.Max(0.45, 1 - tries / 500.0); R = Math.Min(W * 0.45, Rm * (0.75 + rng.Next() * 0.5) * sh); }
			double m = R * 0.9 + W * 0.03, x = m + rng.Next() * (W - 2 * m), z = m + rng.Next() * (W - 2 * m);
			if (L.Any(q => M.Hypot(q.x - x, q.z - z) < (q.R + R) * 0.9 + W * 0.02)) continue;
			double a = rng.Next() * Math.PI, el = 0.78 + rng.Next() * 0.4, pa = rng.Next() * 6.283, po = R * rng.Next() * 0.18;
			var isl = new PeakIsland { x = x, z = z, R = R, c = Math.Cos(a), s = Math.Sin(a), ex = el, ez = 1 / el, px = x + Math.Cos(pa) * po, pz = z + Math.Sin(pa) * po, pd = rng.Next() * Math.PI };
			isl.H = p.bigMtnHeight * HF(); isl.along = rng.Next() * 0.35;
			L.Add(isl);
		}
		return L;
	}

	// ---- bays: round inlets cut into island coasts
	public static List<Bay> CoastBays(WorldParams p, List<PeakIsland> islands)
	{
		var L = new List<Bay>(); var rng = new Rng((long)p.seed * 577 + 3); double nb = p.bays;
		if (nb > 0)
		{
			if (p.mapStyle == "peaks")
				foreach (var q in islands)
				{
					int n = (int)Math.Round((1 + rng.Next() * 2) * nb);
					for (int i = 0; i < n; i++)
					{
						double a = rng.Next() * 6.283, rr = q.R * (0.9 + rng.Next() * 0.1), u = Math.Cos(a) * rr * q.ex, v = Math.Sin(a) * rr * q.ez;
						double X = u * q.c - v * q.s, Z = u * q.s + v * q.c, l = M.Hypot(X, Z); if (l == 0) l = 1;
						L.Add(new Bay { x = q.x + X * 0.92, z = q.z + Z * 0.92, r = q.R * (0.2 + rng.Next() * 0.12), dx = X / l, dz = Z / l, st = 1.2 + rng.Next() * 0.6 });
					}
				}
			else if (p.mapStyle == "island")
			{
				double W = p.worldSize, ls = Clamp(p.landShare, 0.1, 0.9), R0 = W * (0.45 + ls * 0.5) / 2 * 0.95; int n = (int)Math.Round((2 + rng.Next() * 3) * nb);
				for (int i = 0; i < n; i++) { double a = rng.Next() * 6.283; L.Add(new Bay { x = W / 2 + Math.Cos(a) * R0, z = W / 2 + Math.Sin(a) * R0, r = W * (0.035 + rng.Next() * 0.03), dx = Math.Cos(a), dz = Math.Sin(a), st = 1.2 + rng.Next() * 0.6 }); }
			}
		}
		foreach (var b in L) { b.hx = b.x - b.dx * b.r * b.st * 0.8; b.hz = b.z - b.dz * b.r * b.st * 0.8; }
		return L;
	}

	// ---- big mountains: massifs added in metres on top of the shaped land
	sealed class BigMtnFn
	{
		public readonly List<BigMountain> L = new(); readonly Noise nz;
		readonly bool range;   // ranges of many peaks: where two overlap the ground follows the higher one, not their sum
		public BigMtnFn(WorldParams p, List<PeakIsland> islands, IsleCoast coast)
		{
			if (range = coast != null) { nz = new Noise(p.seed + 515); L = Ranges(p, islands, coast); return; }
			bool PK = p.mapStyle == "peaks"; int n = PK ? 0 : Math.Min(3, p.bigMtns); double W = p.worldSize;
			var rng = new Rng((long)p.seed * 97 + 5); nz = new Noise(p.seed + 515);
			if (PK)
				foreach (var q in islands)
				{
					double R = Math.Min(q.R * 0.66, Math.Max(p.bigMtnBase / 2, p.islandGen == 1 ? 0 : q.R * 0.42)), Lr = R * q.along;
					L.Add(new BigMountain { x = q.px, z = q.pz, c = Math.Cos(q.pd), s = Math.Sin(q.pd), R = R, Lr = Lr, H = p.mtnGen >= 2 ? Math.Min(q.H, R * 1.6) : q.H });
				}
			for (int k = 1; k <= 3; k++)
			{
				double ax = 0.22 + rng.Next() * 0.56, az = 0.22 + rng.Next() * 0.56, ad = rng.Next() * Math.PI; if (k > n) continue;
				double fx = p.bigMtnX[k], fz = p.bigMtnZ[k], fd = p.bigMtnDir[k];
				double x = (fx > 0 ? fx / 100 : ax) * W, z = (fz > 0 ? fz / 100 : az) * W, d = fd > 0 ? fd * Math.PI / 180 : ad, R = p.bigMtnBase / 2, el = Clamp(p.bigMtnLong, 0, 1);
				L.Add(new BigMountain { x = x, z = z, c = Math.Cos(d), s = Math.Sin(d), R = R, Lr = R * 3 * el, H = p.bigMtnHeight * (1 - 0.14 * (k - 1)) });
			}
		}
		public (double h, double m) At(double x, double z)
		{
			double h = 0, m = 0, foot = 0;
			foreach (var q in L)
			{
				double dx = x - q.x, dz = z - q.z; if (range && Math.Max(Math.Abs(dx), Math.Abs(dz)) > q.Lr + 2.6 * q.R) continue; double u = dx * q.c + dz * q.s, v = -dx * q.s + dz * q.c, uu = Math.Max(0, Math.Abs(u) - q.Lr), r = M.Hypot(uu, v) / q.R;
				if (range && r < 2.6) { double w = 1 - r / 2.6; foot = Math.Max(foot, q.H * 0.17 * w * w * (3 - 2 * w)); }   // the hills at its foot
				if (r >= 1.25) continue;
				double along = q.Lr > 0 ? 1 - 0.25 * Math.Min(1, Math.Abs(u) / (q.Lr + q.R)) : 1, t = Clamp(1 - r, 0, 1);
				double prof = Math.Pow(t, range ? 1.5 : 1.7) * (1 - Math.Exp(-t * 6)) * along + (range ? 0 : Math.Max(0, 0.25 - Math.Abs(r - 1.05)) * 0.12);   // (the low ring round a lone peak would dam the valleys of a range)
				double sp = nz.Ridged(x / (q.R * 0.55), z / (q.R * 0.55), 5, 0.5, 2), gul = 0.72 + 0.38 * sp;
				double one = q.H * prof * gul; if (range) { one = Math.Max(one, 0); h += one * one * one; } else h += one; m = Math.Max(m, Clamp(t * 1.6, 0, 1));
			}
			if (!range) return (h, m); if (foot > 0) foot *= 0.35 + 0.9 * (nz.Fbm(x / 1900 + 5.5, z / 1900 - 8.1, 4, 0.5, 2) * 0.5 + 0.5); return (Math.Cbrt(h + foot * foot * foot), m);
		}
	}

	// ---- relief variety: plains, low hills and mountains in large regions
	static Func<double, double, double> ReliefFn(WorldParams p, double most = 1e9)   // (most: the largest size of a region, in metres)
	{
		double mix = Clamp(p.reliefMix, 0, 1), pm = Clamp(p.plainsMix, 0, 1); if (mix == 0 && pm == 0) return null;
		var nz = new Noise(p.seed + 4321); var n2 = new Noise(p.seed + 8765); double hh = Clamp(p.hillHeight, 0.05, 1), rs = Clamp(p.reliefScale, 0.1, 1), W = Math.Min(p.worldSize, most / rs);
		return (x, z) =>
		{
			double n = nz.Fbm(x / (W * rs) + 1.7, z / (W * rs) - 2.9, 3, 0.5, 2) * 0.5 + 0.5, low = mix > 0 ? Smooth(1 - mix - 0.08, 1 - mix + 0.08, 1 - n) : 0, f = 1 - low * (1 - hh);
			if (pm == 0) return f;
			double q = n2.Fbm(x / (W * rs * 0.8) + 5.1, z / (W * rs * 0.8) + 0.4, 3, 0.5, 2) * 0.5 + 0.5, pl = Smooth(1 - pm - 0.06, 1 - pm + 0.06, q);
			return f * (1 - pl * 0.95) + pl * 0.03;
		};
	}

	static double ShapeHeight(double raw, double mn, double mx, WorldParams p, double mm)
	{
		double h01 = (raw - mn) / (mx - mn);
		h01 = Math.Pow(Math.Max(h01, 0), p.valleyFlat);
		double hm = h01 * p.maxHeight;
		if (p.strata > 0 && mm > 0.02)
		{
			double st = p.strataStep, t = hm / st, f = t - Math.Floor(t), g = Clamp((f - 0.62) / 0.38, 0, 1), ter = (Math.Floor(t) + g * g * (3 - 2 * g)) * st;
			hm = M.Lerp(hm, ter, p.strata * Smooth(0.05, 0.6, mm));
		}
		return hm;
	}

	/// cells across: never coarser than 16 m, at most 2048, a multiple of 64
	public static int GridN(WorldParams p)
	{
		double W = p.worldSize; int mr = (int)p.mapRes;
		double N = mr == 0 ? (W > 8192 ? 2048 : W > 4096 ? 1024 : W > 2048 ? 512 : 256) : mr < 64 ? W / mr : mr;
		N = Math.Max(N, W / 16); N = Math.Min(2048, Math.Max(128, Math.Round(N / 64) * 64));
		return (int)N;
	}

	/// a quick picture of the land for the new-game screen: the shaped heights and the coast (no erosion, no water), n × n,
	/// hill-shaded; sea blue by depth
	public static Godot.Image Preview(WorldParams p, int n)
	{
		var T = p.landGen >= 1 && p.worldSize / GridN(p) > 8.01f ? CoarseLand(p, n) : GenTerrain(p, (_, _) => { }, n); var H = T.H; float sea = T.Sea ?? -1e9f, top = Math.Max(1, H.Max());
		var img = Godot.Image.CreateEmpty(n, n, false, Godot.Image.Format.Rgb8);
		for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
			{
				float h = H[Math.Clamp(j, 3, n - 4) * n + Math.Clamp(i, 3, n - 4)];   // (the generator leaves odd cells along the edge)
				Godot.Color c;
				if (h < sea) { float d = Math.Clamp((sea - h) / 60f, 0, 1); c = new Godot.Color(0.45f, 0.75f, 0.85f).Lerp(new Godot.Color(0.12f, 0.33f, 0.55f), d); }
				else
				{
					float u = (h - Math.Max(sea, 0)) / top;
					c = u < 0.012f && T.Sea != null ? new Godot.Color(0.9f, 0.84f, 0.64f)
						: u < 0.35f ? new Godot.Color(0.45f, 0.66f, 0.3f).Lerp(new Godot.Color(0.36f, 0.52f, 0.25f), u / 0.35f)
						: u < 0.7f ? new Godot.Color(0.36f, 0.52f, 0.25f).Lerp(new Godot.Color(0.55f, 0.5f, 0.44f), (u - 0.35f) / 0.35f)
						: new Godot.Color(0.55f, 0.5f, 0.44f).Lerp(new Godot.Color(0.95f, 0.96f, 1f), Math.Clamp((u - 0.7f) / 0.2f, 0, 1));
					// light from the north-west
					float dx = H[j * n + Math.Min(n - 1, i + 1)] - H[j * n + Math.Max(0, i - 1)], dz = H[Math.Min(n - 1, j + 1) * n + i] - H[Math.Max(0, j - 1) * n + i];
					float sh = Math.Clamp(1f - (dx + dz) / (4f * T.cs) * 1.4f, 0.55f, 1.3f); c = new Godot.Color(c.R * sh, c.G * sh, c.B * sh);
				}
				img.SetPixel(i, j, c);
			}
		return img;
	}

	public static Terrain GenTerrain(WorldParams p, Action<float, string> y, int nOverride = 0)
	{
		int N = nOverride > 0 ? nOverride : GridN(p); float W = p.worldSize, cs = W / N; var fn = new TerrainFn(p);
		var raw = new float[N * N]; var mmA = new float[N * N];
		// rows in parallel (the noise is the costly part); min/max after
		Jobs.For(N, j => { for (int i = 0; i < N; i++) { raw[j * N + i] = (float)fn.At((i + 0.5) * cs, (j + 0.5) * cs, out var mm); mmA[j * N + i] = (float)mm; } });
		y(0.5f, "Shaping terrain");
		double mn = 1e9, mx = -1e9; foreach (var v in raw) { if (v < mn) mn = v; if (v > mx) mx = v; }
		var H = new float[N * N];
		for (int k = 0; k < N * N; k++) H[k] = (float)ShapeHeight(raw[k], mn, mx, p, mmA[k]);
		var RF = ReliefFn(p);
		if (RF != null) Jobs.For(N, j => { for (int i = 0; i < N; i++) { int k = j * N + i; double f = RF((i + 0.5) * cs, (j + 0.5) * cs); H[k] *= (float)f; mmA[k] *= (float)Smooth(0.3, 0.9, f); } });
		bool PK = p.mapStyle == "peaks";
		var islands = PK ? PeakIslands(p) : null;
		var BM = (PK || p.bigMtns > 0) ? new BigMtnFn(p, islands, null) : null;
		bool MG = p.mtnGen >= 2; var BMh = MG ? new float[N * N] : null;
		if (BM != null) Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				int k = j * N + i; double x = (i + 0.5) * cs, z = (j + 0.5) * cs; var r = BM.At(x, z);
				if (r.h > 0) { double h = r.h * Smooth(0, W * 0.09, Math.Min(Math.Min(x, z), Math.Min(W - x, W - z))); H[k] += (float)h; if (BMh != null) BMh[k] = (float)h; mmA[k] = (float)Math.Max(mmA[k], r.m); }
			}
		});
		y(0.75f, "Raising the big mountains");
		if (MG)
		{
			var nz = new Noise(p.seed + 919); bool isl = p.mapStyle == "islands" || PK;
			Jobs.For(N, j =>
			{
				for (int i = 0; i < N; i++)
				{
					int k = j * N + i; double b = BMh[k], h = isl ? (H[k] - b) * 0.6 + b : H[k], a = Smooth(450, 2300, h) * Math.Min(240, 0.075 * h);
					if (a < 0.5) continue; double x = (i + 0.5) * cs, z = (j + 0.5) * cs;
					double r = nz.Ridged(x / 760 + 3.1, z / 760 - 1.7, 5, 0.52, 2.1), g = nz.Fbm(x / 260 - 5.3, z / 260 + 2.2, 3, 0.5, 2), add = a * ((r - 0.42) * 1.7 + g * 0.35);
					H[k] += (float)add; BMh[k] += (float)add; mmA[k] = (float)Math.Max(mmA[k], Smooth(1100, 2000, h));
				}
			});
		}
		var T = new Terrain { N = N, W = W, cs = cs, H = H, Mm = mmA, Islands = islands, BigMtns = BM?.L };
		T.Bays = CoastBays(p, islands);
		T.Sea = CoastShape(p, T, BMh, f => y(0.85f + f * 0.15f, "Shaping the coast"));
		return T;
	}

	static float? CoastShape(WorldParams p, Terrain T, float[] BMh, Action<float> y)
	{
		bool PK = p.mapStyle == "peaks";
		if (!(p.mapStyle == "island" || p.mapStyle == "islands" || PK)) return null;
		int N = T.N; double cs = T.cs, W = T.W; var H = T.H; var mmA = T.Mm; var IS = T.Islands; var BY = T.Bays;
		double sea = SeaLevel; var nI = new Noise(p.seed + 777); var nC = new Noise(p.seed + 778); double ls = Clamp(p.landShare, 0.1, 0.9);
		// 1. the coast mask (1 land, 0 sea)
		var Mk = new float[N * N];
		Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				int k = j * N + i; double x = (i + 0.5) * cs, z = (j + 0.5) * cs, dx = x / W - 0.5, dz = z / W - 0.5, r = M.Hypot(dx, dz) * 2, wob = nC.Fbm(x / (W * 0.18), z / (W * 0.18), 4, 0.5, 2), m;
				if (p.mapStyle == "island") m = 1 - Smooth(0.35 + ls * 0.55, 0.55 + ls * 0.5, r + 0.28 * wob);
				else if (PK)
				{
					m = 0;
					foreach (var q in IS)
					{
						double ddx = x - q.x, ddz = z - q.z; if (Math.Abs(ddx) > q.R * 1.6 || Math.Abs(ddz) > q.R * 1.6) continue;
						double u = (ddx * q.c + ddz * q.s) / q.ex, v = (-ddx * q.s + ddz * q.c) / q.ez, d = M.Hypot(u, v) / q.R;
						m = Math.Max(m, 1 - Smooth(0.72, 1.0, d + 0.3 * wob));
					}
				}
				else { double n0 = nI.Fbm(x / (W * 0.2) + 3.1, z / (W * 0.2) + 7.7, 3, 0.45, 2.1) * 0.5 + 0.5, thr = 0.53 - (ls - 0.5) * 0.3; m = Smooth(thr - 0.03, thr + 0.09, n0 + 0.05 * wob - 0.1 * Smooth(0.55, 0.95, r)); }
				foreach (var b in BY)
				{
					double ox = x - b.x, oz = z - b.z, al = ox * b.dx + oz * b.dz, ac = -ox * b.dz + oz * b.dx;
					double d = M.Hypot(al < 0 ? al / b.st : al, ac * (1 + 0.35 * Math.Max(0, -al) / b.r)) / b.r;
					if (d < 1.3) m *= Smooth(0.45, 1.15, d + 0.35 * wob);
				}
				m *= Smooth(150, 650, Math.Min(Math.Min(x, z), Math.Min(W - x, W - z)));
				Mk[k] = (float)m;
			}
		});
		y(0.5f);
		// 2. distance inland from the waterline (two-pass chamfer, metres)
		var D = new float[N * N]; const float INF = 1e9f; float d1 = (float)cs, d2 = (float)(cs * 1.4142);
		for (int k = 0; k < N * N; k++) D[k] = Mk[k] > 0.5f ? INF : 0;
		Chamfer(D, N, d1, d2);
		double sf = Clamp(p.shoreFlat, 0, 2), shoreW = 40 + 380 * sf;
		// 3. heights: sea floor, the coastal plain rising inland, the land above it
		bool scaleDown = p.mapStyle == "islands" || PK;
		Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				int k = j * N + i; double m = Mk[k], ramp = sf > 0 ? Math.Pow(Smooth(0, shoreW, D[k]), 1.2) : 1, t = Smooth(0.2, 0.7, m), bm = BMh != null ? BMh[k] : 0;
				double hl = ((H[k] - bm) * (scaleDown ? 0.6 : 1) + bm) * Smooth(0.45, 1, m) * ramp;
				H[k] = (float)Math.Max(0.5, M.Lerp(sea - 30 - 20 * (1 - m), sea + 1.5 + hl, t)); mmA[k] *= (float)(Smooth(0.5, 1, m) * (0.3 + 0.7 * ramp));
			}
		});
		SetRim(H, N, (float)sea);
		y(1);
		return (float)sea;
	}

	static void SetRim(float[] H, int N, float v) { for (int i = 0; i < N; i++) { H[i] = v; H[(N - 1) * N + i] = v; H[i * N] = v; H[i * N + N - 1] = v; } }

	/// two-pass chamfer distance: cells with 0 are sources
	static void Chamfer(float[] D, int N, float d1, float d2)
	{
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				int k = j * N + i; if (D[k] == 0) continue; float v = D[k];
				if (i > 0) v = Math.Min(v, D[k - 1] + d1);
				if (j > 0) { v = Math.Min(v, D[k - N] + d1); if (i > 0) v = Math.Min(v, D[k - N - 1] + d2); if (i < N - 1) v = Math.Min(v, D[k - N + 1] + d2); }
				D[k] = v;
			}
		for (int j = N - 1; j >= 0; j--) for (int i = N - 1; i >= 0; i--)
			{
				int k = j * N + i; if (D[k] == 0) continue; float v = D[k];
				if (i < N - 1) v = Math.Min(v, D[k + 1] + d1);
				if (j < N - 1) { v = Math.Min(v, D[k + N] + d1); if (i < N - 1) v = Math.Min(v, D[k + N + 1] + d2); if (i > 0) v = Math.Min(v, D[k + N - 1] + d2); }
				D[k] = v;
			}
	}

	// ---- flat lake shores: land within shoreW of a big lake is pulled toward the lake's level
	static int FlattenShores(WorldParams p, Terrain T)
	{
		double sf = Clamp(p.shoreFlat, 0, 2); if (sf == 0 || T.Water == null) return 0;
		int N = T.N; float cs = T.cs; var H = T.H; var Wt = T.Water; var D = new float[N * N]; var Lv = new float[N * N]; const float INF = 1e9f; float d1 = cs, d2 = cs * 1.4142f; double shoreW = 30 + 200 * sf;
		bool isL(int k) => Wt[k * 4 + 3] > 0.75f && Wt[k * 4 + 3] < 1.5f && !(T.Sea != null && Math.Abs(Wt[k * 4] - T.Sea.Value) < 0.7f);
		var big = new byte[N * N]; var seen = new byte[N * N]; int minC = (int)Math.Ceiling(60000 / (cs * cs));
		var st = new Stack<int>(); var cells = new List<int>();
		for (int k0 = 0; k0 < N * N; k0++)
		{
			if (seen[k0] != 0 || !isL(k0)) continue;
			st.Push(k0); cells.Clear(); seen[k0] = 1;
			while (st.Count > 0)
			{
				int k = st.Pop(); cells.Add(k); int i = k % N, j = k / N;
				foreach (int q in new[] { i > 0 ? k - 1 : -1, i < N - 1 ? k + 1 : -1, j > 0 ? k - N : -1, j < N - 1 ? k + N : -1 })
					if (q >= 0 && seen[q] == 0 && isL(q)) { seen[q] = 1; st.Push(q); }
			}
			if (cells.Count >= minC) foreach (int k in cells) big[k] = 1;
		}
		for (int k = 0; k < N * N; k++) { D[k] = big[k] != 0 ? 0 : INF; Lv[k] = big[k] != 0 ? Wt[k * 4] : 0; }
		void relax(int k, int q, float d) { if (D[q] + d < D[k]) { D[k] = D[q] + d; Lv[k] = Lv[q]; } }
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int k = j * N + i; if (D[k] == 0) continue; if (i > 0) relax(k, k - 1, d1); if (j > 0) { relax(k, k - N, d1); if (i > 0) relax(k, k - N - 1, d2); if (i < N - 1) relax(k, k - N + 1, d2); } }
		for (int j = N - 1; j >= 0; j--) for (int i = N - 1; i >= 0; i--) { int k = j * N + i; if (D[k] == 0) continue; if (i < N - 1) relax(k, k + 1, d1); if (j < N - 1) { relax(k, k + N, d1); if (i < N - 1) relax(k, k + N + 1, d2); if (i > 0) relax(k, k + N - 1, d2); } }
		int n = 0;
		for (int k = 0; k < N * N; k++)
		{
			float d = D[k]; if (d <= 0 || d >= shoreW || Wt[k * 4 + 3] > 0) continue;
			float lv = Lv[k] + 0.4f, h = H[k]; if (h <= lv) continue;
			double r = Math.Pow(d / shoreW, 1.3); H[k] = (float)(lv + (h - lv) * r); n++;
		}
		return n;
	}
}
