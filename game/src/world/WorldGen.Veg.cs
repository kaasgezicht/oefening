using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

public static partial class WorldGen
{
	// ---- normals and data maps (wetness, sediment, shore; forest density is filled by the vegetation)
	public static void ComputeNormals(Terrain T)
	{
		int N = T.N; float cs = T.cs; var H = T.H; T.Nrm ??= new byte[N * N * 4]; var nrm = T.Nrm;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				int n = j * N + i; float l = H[j * N + Math.Max(i - 1, 0)], r = H[j * N + Math.Min(i + 1, N - 1)], d = H[Math.Max(j - 1, 0) * N + i], u = H[Math.Min(j + 1, N - 1) * N + i];
				float nx = (l - r) / (2 * cs), nz = (d - u) / (2 * cs), ny = 1, L = MathF.Sqrt(nx * nx + ny * ny + nz * nz); nx /= L; ny /= L; nz /= L;
				nrm[n * 4] = (byte)Math.Round((nx * 0.5f + 0.5f) * 255); nrm[n * 4 + 1] = (byte)Math.Round((ny * 0.5f + 0.5f) * 255); nrm[n * 4 + 2] = (byte)Math.Round((nz * 0.5f + 0.5f) * 255); nrm[n * 4 + 3] = 255;
			}
	}

	static void GenMaps(Terrain T)
	{
		int N = T.N, NN = N * N; ComputeNormals(T); var data = new byte[NN * 4];
		var flow = T.Flow; var depo = T.Depo; var acc = T.Acc; double fmax = 1e-6, dmax = 1e-6;
		if (flow != null)
		{
			var tmp = flow.Where(v => v > 0).ToArray(); Array.Sort(tmp); fmax = tmp.Length > 0 ? tmp[(int)(tmp.Length * 0.985)] : 1;
			var t2 = depo.Where(v => v > 0).ToArray(); Array.Sort(t2); dmax = t2.Length > 0 ? t2[(int)(t2.Length * 0.98)] : 1;
		}
		double lf = Math.Log(1 + fmax);
		for (int n = 0; n < NN; n++)
		{
			double w = flow != null ? Math.Log(1 + flow[n]) / lf : 0;
			if (acc != null) w = Math.Max(w, Clamp(Math.Log(acc[n]) / Math.Log(4000) - 0.2, 0, 1) * 0.8);
			data[n * 4] = (byte)Math.Round(Clamp(w, 0, 1) * 255);
			data[n * 4 + 1] = (byte)Math.Round(Clamp(depo != null ? depo[n] / dmax : 0, 0, 1) * 255);
			data[n * 4 + 2] = (byte)Math.Round(Clamp(T.Shore != null ? T.Shore[n] : 0, 0, 1) * 255);
		}
		T.Data = data;
	}

	// ---- trees, bushes and rocks. Instances: x, y, z, scale (height in metres), rotation, tint, hash, hue
	static void GenVegetation(WorldParams p, Terrain T, Action<float, string> y)
	{
		int N = T.N; float cs = T.cs, W = T.W; var rng = new Rng((long)p.seed * 977 + 5); var nf = new Noise(p.seed + 777); var ns = new Noise(p.seed + 919);
		var V = new Veg();
		int pickType(double x, double z, double alt, double wet, double fm, double pc)
		{
			double sp2 = ns.Fbm(x / 320, z / 320, 3, 0.5, 2);
			if (rng.Next() < pc) return sp2 > 0.1 - wet * 0.5 ? 3 : 0;
			return (sp2 < -0.12 || (fm > 0.15 && fm < 0.55 && rng.Next() < 0.45) || wet > 0.55 && rng.Next() < 0.5) ? 4 : 1;
		}
		double[] HUE = { -0.25, 0, 0.1, -0.35, 0.35 };
		float hueEnc(int t, int v) => (float)(v + 0.5 + Clamp(HUE[t] + (rng.Next() - 0.5) * 0.9, -1, 1) * 0.38);
		var SZ = new Dictionary<int, (double a, double b)> { [0] = (16, 12), [1] = (11, 8), [3] = (15, 10), [4] = (11, 7) };
		var nrm = T.Nrm; var data = T.Data;
		int nAt(double x, double z) { int i = M.Clamp((int)(x / cs), 0, N - 1), j = M.Clamp((int)(z / cs), 0, N - 1); return (j * N + i) * 4; }
		double forestMask(double x, double z) { double v = nf.Fbm(x / p.forestScale, z / p.forestScale, 4, 0.5, 2) * 0.5 + 0.5; return Smooth(1 - p.forestCover - 0.08, 1 - p.forestCover + 0.08, v); }
		double sp = 5.6 / Math.Sqrt(p.treeDensity); int cnt = (int)Math.Floor(W / sp); int placed = 0; const int maxT = 170000;
		var fmap = new float[N * N]; long total = (long)cnt * cnt; bool scr = W > 4096;
		for (long kk = 0; kk < total; kk++)
		{
			long idx = scr ? (kk * 1000003) % total : kk; int gj = (int)(idx / cnt), gi = (int)(idx % cnt);
			if (kk % (cnt * 8) == 0) y(kk / (float)total * 0.8f, "Planting trees");
			double x = (gi + 0.15 + rng.Next() * 0.7) * sp, z = (gj + 0.15 + rng.Next() * 0.7) * sp, r0 = rng.Next();
			if (x < 2 || z < 2 || x > W - 2 || z > W - 2) continue;
			int k = nAt(x, z); double ny = nrm[k + 1] / 127.5 - 1, slope = Math.Acos(Clamp(ny, 0, 1)) * 57.3;
			float h = T.SampleH((float)x, (float)z); var wt = T.SampleWater((float)x, (float)z); if (wt.presence > 0 && wt.surface > h - 1.2f) continue;
			double shore = data[k + 2] / 255.0, wet = data[k] / 255.0, alt = h / p.maxHeight;
			double pr = forestMask(x, z) * Smooth(p.treeLine, p.treeLine - 0.09, alt) * Smooth(p.treeMaxSlope, p.treeMaxSlope - 8, slope) * (1 - shore * 0.7);
			pr = Math.Max(pr, wet * 0.35 * Smooth(0.9, 0.3, shore) * Smooth(p.treeMaxSlope, p.treeMaxSlope - 8, slope) * Smooth(p.treeLine, p.treeLine - 0.09, alt));
			if (r0 > pr) continue;
			if (placed >= maxT) continue;
			double pc = Clamp(p.coniferShare + (alt - 0.3) * 0.9 - wet * 0.25, 0, 1);
			int type = pickType(x, z, alt, wet, forestMask(x, z), pc);
			double shrink = M.Lerp(1, 0.55, Smooth(p.treeLine - 0.12, p.treeLine, alt));
			double sc = p.treeSize * (SZ[type].a + rng.Next() * SZ[type].b) * shrink * (rng.Next() < 0.12 ? 0.55 : 1);
			V.Trees[type].AddRange(new[] { (float)x, h - 0.25f, (float)z, (float)sc, (float)(rng.Next() * 6.2832), (float)(0.75 + rng.Next() * 0.5), rng.F(), hueEnc(type, (int)(rng.Next() * 3)) }); placed++;
			int ci = M.Clamp((int)(x / cs), 0, N - 1), cj = M.Clamp((int)(z / cs), 0, N - 1), rr = Math.Max(1, (int)Math.Round(sc * 0.25 / cs));
			for (int dy = -rr; dy <= rr; dy++) for (int dx = -rr; dx <= rr; dx++) { int a = ci + dx, b = cj + dy; if (a < 0 || b < 0 || a >= N || b >= N) continue; fmap[b * N + a] += (float)(0.5 * (1 - M.Hypot(dx, dy) / (rr + 1))); }
		}
		// bushes: forest edges, banks, moderately steep ground
		if (p.bushes > 0)
		{
			double bs = 9 / Math.Sqrt(p.bushes); int bc = (int)Math.Floor(W / bs);
			for (int gj = 0; gj < bc; gj++) for (int gi = 0; gi < bc; gi++)
				{
					double x = (gi + rng.Next()) * bs, z = (gj + rng.Next()) * bs, r0 = rng.Next(); if (x < 2 || z < 2 || x > W - 2 || z > W - 2) continue;
					int k = nAt(x, z); double ny = nrm[k + 1] / 127.5 - 1, slope = Math.Acos(Clamp(ny, 0, 1)) * 57.3; float h = T.SampleH((float)x, (float)z); var wt = T.SampleWater((float)x, (float)z);
					if (wt.presence > 0 && wt.surface > h - 0.6f) continue;
					double fm = forestMask(x, z), edge = Smooth(0.05, 0.4, fm) * Smooth(0.95, 0.55, fm), alt = h / p.maxHeight;
					double pr = (edge * 0.7 + data[k] / 255.0 * 0.4 + Smooth(15, 30, slope) * 0.25) * Smooth(p.treeLine + 0.08, p.treeLine - 0.02, alt) * Smooth(45, 35, slope);
					if (r0 > pr) continue;
					V.Trees[2].AddRange(new[] { (float)x, h - 0.15f, (float)z, (float)((1.0 + rng.Next() * 1.9) * p.treeSize), (float)(rng.Next() * 6.2832), (float)(0.75 + rng.Next() * 0.5), rng.F(), hueEnc(2, (int)(rng.Next() * 3)) });
				}
		}
		y(0.85f, "Placing rocks");
		if (p.rocks > 0)
		{
			double rs = 11 / Math.Sqrt(p.rocks); int rc = (int)Math.Floor(W / rs);
			for (int gj = 0; gj < rc; gj++) for (int gi = 0; gi < rc; gi++)
				{
					double x = (gi + rng.Next()) * rs, z = (gj + rng.Next()) * rs, r0 = rng.Next(); if (x < 2 || z < 2 || x > W - 2 || z > W - 2) continue;
					int k = nAt(x, z); double ny = nrm[k + 1] / 127.5 - 1, slope = Math.Acos(Clamp(ny, 0, 1)) * 57.3; float h = T.SampleH((float)x, (float)z);
					double sed = data[k + 1] / 255.0, shore = data[k + 2] / 255.0, pr = Smooth(22, 40, slope) * 0.6 + sed * 0.25 * Smooth(12, 25, slope) + shore * 0.12 + 0.015;
					if (r0 > pr) continue; double big = rng.Next();
					V.Rocks.AddRange(new[] { (float)x, h - 0.2f, (float)z, (float)((0.4 + big * big * big * 3.2) * (slope > 30 ? 1.4 : 1)), (float)(rng.Next() * 6.2832), (float)(0.85 + rng.Next() * 0.3), rng.F(), (float)(int)(rng.Next() * 4) });
				}
			double ps = 6 / Math.Sqrt(p.rocks); int pcn = (int)Math.Floor(W / ps);
			for (int gj = 0; gj < pcn; gj++) for (int gi = 0; gi < pcn; gi++)
				{
					double x = (gi + rng.Next()) * ps, z = (gj + rng.Next()) * ps, r0 = rng.Next(); if (x < 2 || z < 2 || x > W - 2 || z > W - 2) continue;
					int k = nAt(x, z); double wet = data[k] / 255.0; var wt = T.SampleWater((float)x, (float)z); if (wt.presence > 0) continue; if (r0 > 0.08 + wet * 0.12) continue;
					V.Rocks.AddRange(new[] { (float)x, T.SampleH((float)x, (float)z) - 0.09f, (float)z, (float)(0.14 + rng.Next() * 0.34), (float)(rng.Next() * 6.2832), (float)(0.5 + rng.Next() * 0.25), rng.F(), (float)(int)(rng.Next() * 4) });
				}
		}
		var fb = new float[N * N];
		for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++) { float s = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) s += fmap[(j + dy) * N + i + dx]; fb[j * N + i] = s / 9; }
		for (int n = 0; n < N * N; n++) data[n * 4 + 3] = (byte)Math.Round(Clamp(fb[n], 0, 1) * 255);
		T.Veg = V;
		T.Stats["trees"] = (V.Trees[0].Count + V.Trees[1].Count + V.Trees[3].Count + V.Trees[4].Count) / 8; T.Stats["bushes"] = V.Trees[2].Count / 8; T.Stats["rocks"] = V.Rocks.Count / 8;
	}
}
