using System;
using System.Collections.Generic;

namespace Trein;

// The generated world: a square height grid N×N over W metres (cells of cs metres; cell centres at (i+0.5)·cs) and its water.
public class Terrain
{
	public int N; public float W, cs;
	public float[] H;            // the coarse map's height, metres, as generated (the ground itself, with earthworks: G)
	public Grid G;               // the fine ground: generated height, earthworks, track masks, in pages made on demand (world/Grid.cs)
	public float[] Mm;           // mountain mask 0..1 (rock, crags)
	public float? Sea;           // sea level on island maps
	public float[] Water;        // per cell ×4: surface height, flow x, flow z, presence (0 none, 1 water, 2 waterfall)
	public float[] Shore;        // 0..1 sandy shore factor (1 = lake water)
	public float[] Acc;          // drainage area, cells
	public float[] Flow, Depo;   // erosion: water that ran through, sediment laid down
	public byte[] Nrm;           // per cell ×4: normal (x, y, z as 0..255), 255
	public byte[] Data;          // per cell ×4: wetness, sediment, shore, forest density
	public List<float[]> Streams = new();       // x, z, area (km², <0 = run-off) per point
	public List<float[]> Emitters = new();      // waterfalls: x, y, z, strength
	public List<List<(float x, float z)>> Gorges = new();
	public List<PeakIsland> Islands;
	public List<BigMountain> BigMtns;
	public List<Bay> Bays;
	public Veg Veg;
	public Dictionary<string, double> Stats = new();

	/// the fine grid over the coarse map: the same cells for now (each page a copy of its block of H)
	public void MakeGrid()
	{
		var h = H; int n = N;
		G = new Grid(N, cs, (pi, pj) =>
		{
			var a = new float[Grid.P * Grid.P];
			for (int j = 0; j < Grid.P; j++) { int gj = Math.Min(pj * Grid.P + j, n - 1); for (int i = 0; i < Grid.P; i++) a[j * Grid.P + i] = h[gj * n + Math.Min(pi * Grid.P + i, n - 1)]; }
			return a;
		});
	}

	/// the ground (with earthworks) at x, z; with `arr` the bilinear sample of a coarse array (the generator's)
	public float SampleH(float x, float z, float[] arr = null)
	{
		if (arr == null && G != null) return G.Sample(x, z);
		float fx = x / cs - 0.5f, fz = z / cs - 0.5f;
		fx = M.Clamp(fx, 0, N - 1.001f); fz = M.Clamp(fz, 0, N - 1.001f);
		int i = (int)fx, j = (int)fz; float u = fx - i, v = fz - j; var h = arr ?? H; int k = j * N + i;
		return h[k] * (1 - u) * (1 - v) + h[k + 1] * u * (1 - v) + h[k + N] * (1 - u) * v + h[k + N + 1] * u * v;
	}

	/// water surface and presence at the nearest cell
	public (float surface, float presence) SampleWater(float x, float z)
	{
		int i = M.Clamp((int)Math.Round(x / cs - 0.5f), 0, N - 1), j = M.Clamp((int)Math.Round(z / cs - 0.5f), 0, N - 1), k = (j * N + i) * 4;
		return Water != null ? (Water[k], Water[k + 3]) : (0, 0);
	}

	/// the visible ground or water surface (for the camera and anything that floats)
	public float Surface(float x, float z)
	{
		if (x < 0 || z < 0 || x > W || z > W) return Sea ?? 0;
		float h = SampleH(x, z); var w = SampleWater(x, z);
		return w.presence > 0 ? Math.Max(h, w.surface) : h;
	}
}

public class PeakIsland { public double x, z, R, c, s, ex, ez, px, pz, pd, H, along; }
public class BigMountain { public double x, z, c, s, R, Lr, H; }
public class Bay { public double x, z, r, dx, dz, st, hx, hz; }

// trees, bushes and rocks: per kind a list of instances, 8 floats each: x, y, z, scale, rotation, tint, hash, variant/hue
public class Veg
{
	public const int Spruce = 0, Broadleaf = 1, Bush = 2, Pine = 3, Birch = 4;
	public List<float>[] Trees = { new(), new(), new(), new(), new() };
	public List<float> Rocks = new();
}
