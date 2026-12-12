using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Trein;

// Trees, bushes and rocks, made per 256 m tile when the camera comes near (the web's vegetation rules, per tile instead of for the whole
// world at once, so a world of any size has the same density and no plant cap). A tile is a pure function of the world, the seed and the
// tile: each kind on its own jittered lattice anchored to the world, a random stream seeded by the tile. `Keep` (set by the game) drops
// what stands on the track, fields, plots, runways, burnt ground and the like, so a tile made again after it was dropped looks the
// same. Thread-safe: tiles are made on the job workers. The forest density map (shader, grass) comes from the same chance (Chance).
public sealed class Vegetation
{
	public const float TS = 256;
	public const int Spruce = 0, Broadleaf = 1, Bush = 2, Pine = 3, Birch = 4, Rock = 5;
	readonly Terrain T; readonly WorldParams p; readonly Noise nf, ns;
	public Func<float, float, int, bool> Keep = (x, z, k) => true;
	readonly ConcurrentDictionary<(int, int), Veg> cache = new();
	static readonly double[] HUE = { -0.25, 0, 0.1, -0.35, 0.35 };

	public Vegetation(Terrain t, WorldParams wp) { T = t; p = wp; nf = new Noise(wp.seed + 777); ns = new Noise(wp.seed + 919); }

	public double ForestMask(double x, double z) { double v = nf.Fbm(x / p.forestScale, z / p.forestScale, 4, 0.5, 2) * 0.5 + 0.5; return M.Smooth(1 - p.forestCover - 0.08, 1 - p.forestCover + 0.08, v); }
	/// the ground at a point: height, slope (degrees), wetness, sediment, shore, and whether it is under water (margin m)
	(float h, double slope, double wet, double sed, double shore, bool water) Ground(double x, double z, float margin)
	{
		var G = T.G; float fx = (float)x, fz = (float)z, e = G.cs, h = G.Sample(fx, fz);
		float gx = (G.Sample(fx + e, fz) - G.Sample(fx - e, fz)) / (2 * e), gz = (G.Sample(fx, fz + e) - G.Sample(fx, fz - e)) / (2 * e);
		double slope = Math.Atan(Math.Sqrt(gx * gx + gz * gz)) * 57.3;
		int k = (Math.Clamp((int)(z / T.cs), 0, T.N - 1) * T.N + Math.Clamp((int)(x / T.cs), 0, T.N - 1)) * 4; var d = T.Data;
		var wt = T.SampleWater(fx, fz); bool water = wt.presence > 0 && wt.surface > h - margin;
		return (h, slope, d[k] / 255.0, d[k + 1] / 255.0, d[k + 2] / 255.0, water);
	}
	/// the chance of a tree at a lattice point (also the forest density map)
	public double Chance(double x, double z, double alt, double slope, double wet, double shore)
	{
		double pr = ForestMask(x, z) * M.Smooth(p.treeLine, p.treeLine - 0.09, alt) * M.Smooth(p.treeMaxSlope, p.treeMaxSlope - 8, slope) * (1 - shore * 0.7);
		return Math.Max(pr, wet * 0.35 * M.Smooth(0.9, 0.3, shore) * M.Smooth(p.treeMaxSlope, p.treeMaxSlope - 8, slope) * M.Smooth(p.treeLine, p.treeLine - 0.09, alt));
	}

	/// a tile's plants, kept ones only (cached; instances of 8 floats: x, y, z, size, rotation, tint, hash, hue/variant)
	public Veg Tile(int ti, int tj) => cache.TryGetValue((ti, tj), out var v) ? v : Make(ti, tj);
	public void Forget(int ti, int tj) => cache.TryRemove((ti, tj), out _);
	public void Clear() => cache.Clear();
	public void ForgetIn(Godot.Rect2 r) { for (int tj = (int)MathF.Floor(r.Position.Y / TS); tj <= (int)MathF.Floor(r.End.Y / TS); tj++) for (int ti = (int)MathF.Floor(r.Position.X / TS); ti <= (int)MathF.Floor(r.End.X / TS); ti++) Forget(ti, tj); }
	public Veg Make(int ti, int tj)
	{
		var V = new Veg(); float W = T.W, x0 = ti * TS, z0 = tj * TS;
		var rng = new Rng(((long)p.seed * 977 + 5) ^ ((long)ti * 73856093) ^ ((long)tj * 19349663));
		float hueEnc(int t, int v) => (float)(v + 0.5 + M.Clamp(HUE[t] + (rng.Next() - 0.5) * 0.9, -1, 1) * 0.38);
		// each kind on a lattice of spacing s anchored to the world: the tile takes the points whose cell starts inside it
		IEnumerable<(double x, double z)> Lattice(double s, double j0, double j1)
		{
			int a0 = (int)Math.Ceiling(x0 / s), a1 = (int)Math.Ceiling((x0 + TS) / s), b0 = (int)Math.Ceiling(z0 / s), b1 = (int)Math.Ceiling((z0 + TS) / s);
			for (int b = b0; b < b1; b++) for (int a = a0; a < a1; a++) { double x = (a + j0 + rng.Next() * (j1 - j0)) * s, z = (b + j0 + rng.Next() * (j1 - j0)) * s; if (x < 2 || z < 2 || x > W - 2 || z > W - 2) continue; yield return (x, z); }
		}
		// trees
		double sp = 5.6 / Math.Sqrt(p.treeDensity);
		foreach (var (x, z) in Lattice(sp, 0.15, 0.85))
		{
			double r0 = rng.Next(); var g = Ground(x, z, 1.2f); if (g.water) continue; double alt = g.h / p.maxHeight;
			if (r0 > Chance(x, z, alt, g.slope, g.wet, g.shore)) continue;
			double pc = M.Clamp(p.coniferShare + (alt - 0.3) * 0.9 - g.wet * 0.25, 0, 1), sp2 = ns.Fbm(x / 320, z / 320, 3, 0.5, 2), fm = ForestMask(x, z);
			int type = rng.Next() < pc ? (sp2 > 0.1 - g.wet * 0.5 ? Pine : Spruce) : ((sp2 < -0.12 || (fm > 0.15 && fm < 0.55 && rng.Next() < 0.45) || g.wet > 0.55 && rng.Next() < 0.5) ? Birch : Broadleaf);
			var (a, b) = type switch { Spruce => (16.0, 12.0), Broadleaf => (11.0, 8.0), Pine => (15.0, 10.0), _ => (11.0, 7.0) };
			double shrink = M.Lerp(1, 0.55, M.Smooth(p.treeLine - 0.12, p.treeLine, alt)), sc = p.treeSize * (a + rng.Next() * b) * shrink * (rng.Next() < 0.12 ? 0.55 : 1);
			float rot = (float)(rng.Next() * 6.2832), tint = (float)(0.75 + rng.Next() * 0.5), hs = rng.F(), hue = hueEnc(type, (int)(rng.Next() * 3));
			if (Keep((float)x, (float)z, type)) V.Trees[type].AddRange(new[] { (float)x, g.h - 0.25f, (float)z, (float)sc, rot, tint, hs, hue });
		}
		// bushes: forest edges, banks, moderately steep ground
		if (p.bushes > 0)
			foreach (var (x, z) in Lattice(9 / Math.Sqrt(p.bushes), 0, 1))
			{
				double r0 = rng.Next(); var g = Ground(x, z, 0.6f); if (g.water) continue;
				double fm = ForestMask(x, z), edge = M.Smooth(0.05, 0.4, fm) * M.Smooth(0.95, 0.55, fm), alt = g.h / p.maxHeight;
				double pr = (edge * 0.7 + g.wet * 0.4 + M.Smooth(15, 30, g.slope) * 0.25) * M.Smooth(p.treeLine + 0.08, p.treeLine - 0.02, alt) * M.Smooth(45, 35, g.slope);
				if (r0 > pr) continue;
				float sz = (float)((1.0 + rng.Next() * 1.9) * p.treeSize), rot = (float)(rng.Next() * 6.2832), tint = (float)(0.75 + rng.Next() * 0.5), hs = rng.F(), hue = hueEnc(Bush, (int)(rng.Next() * 3));
				if (Keep((float)x, (float)z, Bush)) V.Trees[Bush].AddRange(new[] { (float)x, g.h - 0.15f, (float)z, sz, rot, tint, hs, hue });
			}
		// rocks: boulders on steep ground and in stony beds; pebbles everywhere, more where wet
		if (p.rocks > 0)
		{
			foreach (var (x, z) in Lattice(11 / Math.Sqrt(p.rocks), 0, 1))
			{
				double r0 = rng.Next(); var g = Ground(x, z, -99);
				double pr = M.Smooth(22, 40, g.slope) * 0.6 + g.sed * 0.25 * M.Smooth(12, 25, g.slope) + g.shore * 0.12 + 0.015;
				if (r0 > pr) continue; double big = rng.Next();
				float sz = (float)((0.4 + big * big * big * 3.2) * (g.slope > 30 ? 1.4 : 1)), rot = (float)(rng.Next() * 6.2832), sq = (float)(0.85 + rng.Next() * 0.3), hs = rng.F(), vr = (int)(rng.Next() * 4);
				if (Keep((float)x, (float)z, Rock)) V.Rocks.AddRange(new[] { (float)x, g.h - 0.2f, (float)z, sz, rot, sq, hs, vr });
			}
			foreach (var (x, z) in Lattice(6 / Math.Sqrt(p.rocks), 0, 1))
			{
				double r0 = rng.Next(); var g = Ground(x, z, 0); if (g.water) continue; if (r0 > 0.08 + g.wet * 0.12) continue;
				float sz = (float)(0.14 + rng.Next() * 0.34), rot = (float)(rng.Next() * 6.2832), sq = (float)(0.5 + rng.Next() * 0.25), hs = rng.F(), vr = (int)(rng.Next() * 4);
				if (Keep((float)x, (float)z, Rock)) V.Rocks.AddRange(new[] { (float)x, g.h - 0.09f, (float)z, sz, rot, sq, hs, vr });
			}
		}
		if (cache.Count > 4000) cache.Clear();
		cache[(ti, tj)] = V; return V;
	}

	/// the trees (not bushes or rocks) standing in a rectangle, from the tiles over it
	public int TreesIn(float x0, float z0, float x1, float z1)
	{
		int n = 0;
		for (int tj = (int)MathF.Floor(z0 / TS); tj <= (int)MathF.Floor(z1 / TS); tj++) for (int ti = (int)MathF.Floor(x0 / TS); ti <= (int)MathF.Floor(x1 / TS); ti++)
			{
				var v = Tile(ti, tj);
				foreach (int k in new[] { Spruce, Broadleaf, Pine, Birch }) { var a = v.Trees[k]; for (int q = 0; q + 7 < a.Count; q += 8) if (a[q] >= x0 && a[q] < x1 && a[q + 2] >= z0 && a[q + 2] < z1) n++; }
			}
		return n;
	}
}
