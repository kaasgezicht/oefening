using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The big shapes of a world made in regions (plan BW2b), instead of round islands with one peak each: an island grows along a bending spine of circles of different width, so it has
// headlands, narrow necks and broad ends; a range of peaks follows the spine, with passes between them a railway can take, and lower side ranges; islets lie off the coasts.
// Coasts, plains and hills have sizes in metres here, not in parts of the world: more land in a bigger world, not bigger lumps
public static partial class WorldGen
{
	public static List<PeakIsland> Isles(WorldParams p)
	{
		double W = p.worldSize, ls = Clamp(p.landShare, 0.1, 0.9); var rng = new Rng((long)p.seed * 197 + 41); var L = new List<PeakIsland>(); double area = W / 1000 * (W / 1000);
		int want = (int)Clamp(Math.Round(area / 26 * (1.2 - ls * 0.7)), 2, 14); double Rm = W * Math.Sqrt((0.06 + ls * 0.68) / (2.9 * want)), rim = Math.Min(2500, W * 0.05);
		for (int tries = 0; tries < 1400 && L.Count < want; tries++)
		{
			// large ones first, then smaller; the longer it takes to find room, the smaller
			double big = Math.Max(0.5, 1.75 / Math.Pow(1 + L.Count, 0.36)), R = Math.Min(W * 0.3, Rm * big * (0.85 + rng.Next() * 0.3) * Math.Max(0.35, 1 - tries / 1500.0)); int n = 4 + (int)(rng.Next() * 4); double len = R * (1.7 + rng.Next() * 1.1), a = rng.Next() * 6.283, turn = (rng.Next() - 0.5) * 1.5;
			var X = new double[n]; var Z = new double[n]; var Q = new double[n]; double x = 0, z = 0;
			for (int i = 0; i < n; i++) { X[i] = x; Z[i] = z; double end = Math.Sin(Math.PI * (i + 0.7) / (n + 0.4)); Q[i] = R * (0.26 + 0.34 * end * (0.55 + rng.Next() * 0.9)); a += turn / n + (rng.Next() - 0.5) * 0.7; x += Math.Cos(a) * len / (n - 1); z += Math.Sin(a) * len / (n - 1); }
			double x0 = X.Zip(Q, (u, q) => u - q).Min(), x1 = X.Zip(Q, (u, q) => u + q).Max(), z0 = Z.Zip(Q, (u, q) => u - q).Min(), z1 = Z.Zip(Q, (u, q) => u + q).Max(); if (x1 - x0 > W - 2 * rim || z1 - z0 > W - 2 * rim) continue;
			double ox = rim - x0 + rng.Next() * (W - 2 * rim - x1 + x0), oz = rim - z0 + rng.Next() * (W - 2 * rim - z1 + z0), gap = Math.Min(3500, W * 0.03) * (0.5 + rng.Next()); for (int i = 0; i < n; i++) { X[i] += ox; Z[i] += oz; }
			var isl = new PeakIsland { R = R, sx = X, sz = Z, sr = Q, ex = 1, ez = 1, c = Math.Cos(a), s = Math.Sin(a) }; bool free = true; foreach (var o in L) for (int i = 0; i < n * 2 - 1 && free; i++) { var (u, v, r) = Along(isl, i / 2.0); free = Inland(o, u, v) < -r - gap; } if (!free) continue;
			int w = Array.IndexOf(Q, Q.Max()); isl.x = X[w]; isl.z = Z[w]; isl.px = isl.x; isl.pz = isl.z; isl.pd = Math.Atan2(Z[Math.Min(n - 1, w + 1)] - Z[Math.Max(0, w - 1)], X[Math.Min(n - 1, w + 1)] - X[Math.Max(0, w - 1)]); isl.H = p.bigMtnHeight * (0.7 + rng.Next() * 0.3); L.Add(isl);
		}
		// arms: a peninsula out from the side of an island, or a second end to it
		for (int k = L.Count - 1; k >= 0; k--)
		{
			var o = L[k]; int arms = (rng.Next() < 0.6 ? 1 : 0) + (rng.Next() < 0.3 ? 1 : 0); for (int t = 0; t < arms * 6 && arms > 0; t++)
			{
				double at = 0.4 + rng.Next() * (o.sx.Length - 1.8); var (u, v, r) = Along(o, at); var (u2, v2, _) = Along(o, at + 0.2); double a = Math.Atan2(v2 - v, u2 - u) + (rng.Next() < 0.5 ? -1 : 1) * (0.7 + rng.Next() * 0.9), l = r + o.R * (0.45 + rng.Next() * 0.7); int n = 4; var X = new double[n]; var Z = new double[n]; var Q = new double[n];
				for (int i = 0; i < n; i++) { X[i] = u; Z[i] = v; Q[i] = i == 0 ? r * 0.7 : o.R * (0.34 - 0.06 * i) * (0.6 + rng.Next() * 0.7); a += (rng.Next() - 0.5) * 0.8; u += Math.Cos(a) * l / (n - 1); v += Math.Sin(a) * l / (n - 1); }
				if (X.Zip(Q, (q, w) => Math.Min(q, W - q) - w).Min() < rim || Z.Zip(Q, (q, w) => Math.Min(q, W - q) - w).Min() < rim) continue; var arm = new PeakIsland { x = X[2], z = Z[2], R = o.R * 0.5, sx = X, sz = Z, sr = Q, ex = 1, ez = 1, c = 1, H = o.H * 0.75, arm = true };
				bool ok = true; for (int i = 2; i < n * 2 - 1 && ok; i++) { var (x, z, w) = Along(arm, i / 2.0); ok = !L.Any(q => q != o && Inland(q, x, z) > -w - 1500); } if (ok) { L.Add(arm); arms--; }
			}
		}
		// islets, a few off every larger coast
		int large = L.Count; for (int k = 0, t = 0; k < large * 2 && t < large * 40; t++)
		{
			var o = L[(int)(rng.Next() * large)]; double b = rng.Next() * 6.283, r = Math.Min(420 + rng.Next() * rng.Next() * 1500, o.R * 0.2); var (u, v, q) = Along(o, rng.Next() * (o.sx.Length - 1)); double d = q + r + 900 + rng.Next() * 2600, x = u + Math.Cos(b) * d, z = v + Math.Sin(b) * d;
			if (x < rim + r || z < rim + r || x > W - rim - r || z > W - rim - r || L.Any(i => Inland(i, x, z) > -r - 700)) continue;
			double a = rng.Next() * 6.283, l = r * rng.Next() * 1.6; L.Add(new PeakIsland { x = x, z = z, R = r, sx = new[] { x, x + Math.Cos(a) * l }, sz = new[] { z, z + Math.Sin(a) * l }, sr = new[] { r, r * 0.7 }, ex = 1, ez = 1, c = 1, px = x, pz = z, H = r * (0.05 + rng.Next() * 0.16), islet = true }); k++;
		}
		return L;
	}

	/// the spine at point t (0 … points − 1) and the width there
	static (double x, double z, double r) Along(PeakIsland q, double t) { int i = Math.Min((int)t, q.sx.Length - 2); t -= i; return (q.sx[i] + (q.sx[i + 1] - q.sx[i]) * t, q.sz[i] + (q.sz[i + 1] - q.sz[i]) * t, q.sr[i] + (q.sr[i + 1] - q.sr[i]) * t); }

	/// how far a place lies inside an island's bare outline in metres (negative: at sea)
	static double Inland(PeakIsland q, double x, double z)
	{
		double best = -1e9;
		for (int i = 0; i + 1 < q.sx.Length; i++) { double ex = q.sx[i + 1] - q.sx[i], ez = q.sz[i + 1] - q.sz[i], l2 = ex * ex + ez * ez, t = l2 < 1 ? 0 : Clamp(((x - q.sx[i]) * ex + (z - q.sz[i]) * ez) / l2, 0, 1), dx = x - q.sx[i] - ex * t, dz = z - q.sz[i] - ez * t; best = Math.Max(best, q.sr[i] + (q.sr[i + 1] - q.sr[i]) * t - Math.Sqrt(dx * dx + dz * dz)); }
		return best;
	}

	/// the coasts of these islands: 1 on land, 0 at sea. Large bays and headlands, then coves and points where the shore is rocky and long smooth beaches where it is not
	sealed class IsleCoast
	{
		readonly List<PeakIsland> L; readonly Noise a, b, c; readonly double bays, W; readonly (double x0, double z0, double x1, double z1)[] box;
		public IsleCoast(WorldParams p, List<PeakIsland> l)
		{
			L = l; W = p.worldSize; a = new Noise(p.seed + 881); b = new Noise(p.seed + 882); c = new Noise(p.seed + 883); bays = Clamp(p.bays, 0, 2); box = l.Select(q => { double m = q.sr.Max() + 3800 + q.R * 0.3; return (q.sx.Min() - m, q.sz.Min() - m, q.sx.Max() + m, q.sz.Max() + m); }).ToArray();
		}
		public double At(double x, double z)
		{
			double best = 0, n1 = 9, n2 = 0;
			for (int i = 0; i < box.Length; i++)
			{
				var o = box[i]; if (x < o.x0 || z < o.z0 || x > o.x1 || z > o.z1) continue; var q = L[i]; double d = Inland(q, x, z), wide = q.islet ? 0 : 0.36 * q.R * Math.Min(1, bays); if (d < -3800 - wide) continue; if (d > 4500 + wide) { best = 1; break; }
				if (wide > 0) { double l = Clamp(q.R * 0.8, 4000, 17000); d += wide * 1.3 * a.Fbm(x / l + 31.7, z / l - 12.9, 2, 0.5, 2.2); if (d > 4500) { best = 1; break; } }
				if (n1 == 9) { n1 = a.Fbm(x / 6400 + 2.3, z / 6400 - 1.1, 3, 0.5, 2.1); double rocky = Smooth(-0.25, 0.35, c.Fbm(x / 9000 - 7.1, z / 9000 + 3.3, 2, 0.5, 2)); n2 = b.Fbm(x / 1150 + 0.7, z / 1150 + 9.2, 3, 0.5, 2) * (0.15 + 0.85 * rocky); }
				double room = Math.Min(1, q.R / 9000); d += (n1 * 2500 * room * (q.islet ? 0.5 : 1) + n2 * 520 * Math.Min(1, q.R / 1500)) * bays; best = Math.Max(best, Smooth(-900, 420, d * (q.islet ? 1.6 : 1)));
			}
			return best * Smooth(150, 650, Math.Min(Math.Min(x, z), Math.Min(W - x, W - z)));
		}
	}

	/// the mountains of these islands: a range along the spine (peaks at different heights, passes between), and lower ranges off to the side; some islands only have hills
	static List<BigMountain> Ranges(WorldParams p, List<PeakIsland> isles, IsleCoast coast)
	{
		var L = new List<BigMountain>(); var rng = new Rng((long)p.seed * 97 + 77); double half = p.bigMtnBase / 2;
		// a peak near the sea is lower: its foot has no room
		double Room(double x, double z, double R) { double f = 0; for (int i = 0; i < 16; i++) { double w = i * Math.PI / 8, d = R * (i % 2 == 0 ? 0.95 : 0.55); f += coast.At(x + Math.Cos(w) * d, z + Math.Sin(w) * d) / 16; } return 0.25 + 0.75 * Smooth(0.45, 1, f); }
		foreach (var q in isles)
		{
			if (q.islet) { L.Add(new BigMountain { x = q.x, z = q.z, c = 1, R = q.R * 0.9, H = q.H }); continue; }
			int n = q.sx.Length; double len = 0; for (int i = 0; i + 1 < n; i++) len += M.Hypot(q.sx[i + 1] - q.sx[i], q.sz[i + 1] - q.sz[i]); double step = Math.Min(half * 1.5, len / 3), t = rng.Next() * 0.4, side = 0; BigMountain top = null;
			bool low = L.Count > 0 && rng.Next() < 0.22; double lean = (rng.Next() - 0.5) * 1.3, sway = rng.Next() * 6.283; if (q.arm) t = 0.8;   // (the range to one side of the island: steep coast there, a wide plain on the other)
			while (t < n - 1)
			{
				var (x, z, r) = Along(q, t); var (x2, z2, _) = Along(q, Math.Min(n - 1, t + 0.15)); var (x1, z1, _) = Along(q, Math.Max(0, t - 0.15)); double dir = Math.Atan2(z2 - z1, x2 - x1); side = side * 0.6 + (rng.Next() - 0.5) * 0.45; double o = (lean * Math.Sin(sway + t * 0.7) * 0.9 + side) * r; double mx = x, mz = z; x -= Math.Sin(dir) * o; z += Math.Cos(dir) * o;
				double R = Math.Min(half * (0.75 + rng.Next() * 0.7), r * 0.72), H = q.H * (0.42 + 0.58 * Math.Sqrt(rng.Next())) * (low ? 0.4 : 1), d = dir + (rng.Next() - 0.5) * 0.9; var m = new BigMountain { x = x, z = z, c = Math.Cos(d), s = Math.Sin(d), R = R, Lr = R * (0.25 + rng.Next() * 0.75), H = Math.Min(H, R * 0.36) * Room(x, z, R) }; L.Add(m); if (top == null || m.H > top.H) top = m;
				// on a broad island a second, lower range on the other side
				if (r > half * 3 && Math.Sin(sway * 3 + t * 1.3) > -0.2) { double o2 = o > 0 ? o - r * 0.75 : o + r * 0.75, R2 = R * (0.6 + rng.Next() * 0.4); L.Add(new BigMountain { x = mx - Math.Sin(dir) * o2, z = mz + Math.Cos(dir) * o2, c = Math.Cos(dir + 0.4), s = Math.Sin(dir + 0.4), R = R2, Lr = R2 * (0.4 + rng.Next() * 0.8), H = Math.Min(H * (0.3 + rng.Next() * 0.45), R2 * 0.36) }); }
				// a side range, away from the spine
				if (r > half * 2.2 && rng.Next() < 0.4) { double e = dir + (rng.Next() < 0.5 ? -1 : 1) * (0.9 + rng.Next() * 0.6), Rs = half * (0.5 + rng.Next() * 0.4), off = R * 0.9 + Rs * 0.7; L.Add(new BigMountain { x = x + Math.Cos(e) * off, z = z + Math.Sin(e) * off, c = Math.Cos(e), s = Math.Sin(e), R = Rs, Lr = Rs * (0.5 + rng.Next()), H = Math.Min(H * (0.3 + rng.Next() * 0.35), Rs * 0.36) }); }
				t += step * (0.75 + rng.Next() * 0.6) / (len / (n - 1));
			}
			foreach (var m in L) if (m.H > top.H && Inland(q, m.x, m.z) > 0) top = m; q.px = top.x; q.pz = top.z; q.H = top.H;
		}
		return L;
	}
}
