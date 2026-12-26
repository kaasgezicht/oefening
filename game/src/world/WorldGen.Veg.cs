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
		if (T.Cover != null) Jobs.For(N, j => { for (int i = 0; i < N; i++) data[(j * N + i) * 4 + 2] = (byte)(T.Cover.Shore((i + 0.5f) * T.cs, (j + 0.5f) * T.cs, T.H[j * N + i], T.cs) * 255); });   // (the shores as the fine ground has them)
		T.Data = data;
	}

	// ---- the forest density map (data .a: the forest floor in the ground shader, tall grass at wood edges): the chance of a tree at
	// each coarse cell, the same rule the plants are made by (world/Vegetation.cs, per tile when the camera comes near)
	static void GenVegetation(WorldParams p, Terrain T, Action<float, string> y)
	{
		int N = T.N; float cs = T.cs; var data = T.Data; var nrm = T.Nrm; var veg = new Vegetation(T, p); var fm = new float[N * N];
		y(0.2f, "Woods");
		Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				int n = j * N + i; double x = (i + 0.5) * cs, z = (j + 0.5) * cs, ny = nrm[n * 4 + 1] / 127.5 - 1, slope = Math.Acos(Clamp(ny, 0, 1)) * 57.3;
				float h = T.H[n]; bool water = T.Water[n * 4 + 3] > 0 && T.Water[n * 4] > h - 1.2f; if (T.Cover != null) { var w = T.Rivers.At((float)x, (float)z); water = w.presence > 0 && w.surface > h || h < T.Sea + 1.2f; }
				fm[n] = water ? 0 : (float)veg.Chance(x, z, h / p.maxHeight, slope, data[n * 4] / 255.0, data[n * 4 + 2] / 255.0);
			}
		});
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				float s = 0; int c = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int a = i + dx, b = j + dy; if (a < 0 || b < 0 || a >= N || b >= N) continue; s += fm[b * N + a]; c++; }
				data[(j * N + i) * 4 + 3] = (byte)Math.Round(Clamp(s / c * 1.15, 0, 1) * 255);
			}
	}
}
