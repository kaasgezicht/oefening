using System;
using System.Collections.Generic;
using Godot;

namespace Trein;

// The generated world: a square height grid N×N over W metres (cells of cs metres; cell centres at (i+0.5)·cs) and its water.
public partial class Terrain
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
	public Dictionary<string, double> Stats = new();
	public bool DeepSea => Stats.ContainsKey("trenches");   // its sea floor was shaped (WorldGen.Deep.cs); it is kept with the world on disk

	/// the ground (with earthworks) at x, z; with `arr` the bilinear sample of a coarse array (the generator's)
	public float SampleH(float x, float z, float[] arr = null)
	{
		if (arr == null && G != null) return Land != null && (Choosing || Planning && !G.HasAt(x, z)) ? Coarse(x, z) : G.Sample(x, z);
		float fx = x / cs - 0.5f, fz = z / cs - 0.5f;
		fx = M.Clamp(fx, 0, N - 1.001f); fz = M.Clamp(fz, 0, N - 1.001f);
		int i = (int)fx, j = (int)fz; float u = fx - i, v = fz - j; var h = arr ?? H; int k = j * N + i;
		return h[k] * (1 - u) * (1 - v) + h[k + 1] * u * (1 - v) + h[k + N] * (1 - u) * v + h[k + N + 1] * u * v;
	}

	/// water surface and presence at the nearest cell. plan: looking for places all over the world, so no ground may be made for it
	public (float surface, float presence) SampleWater(float x, float z, bool plan = false)
	{
		if (Rivers != null)
		{
			// a world made in regions: lakes and rivers as they are drawn, and the sea wherever the ground lies under it (only near its edge the fine ground has to be asked)
			var w = Rivers.At(x, z); if (w.presence > 0) return w; if (Sea is not float sl) return (0, 0); float h = Coarse(x, z); if (MathF.Abs(h - sl) < 14 && G != null && !Choosing && (!(plan || Planning) || Known(x, z))) h = (plan || Planning) && !G.HasAt(x, z) ? Land.Height(x, z) : G.Sample0(x, z); return h < sl ? (sl, 1) : (h - 3, 0);
		}
		int i = M.Clamp((int)Math.Round(x / cs - 0.5f), 0, N - 1), j = M.Clamp((int)Math.Round(z / cs - 0.5f), 0, N - 1), k = (j * N + i) * 4;
		return Water != null ? (Water[k], Water[k + 3]) : (0, 0);
	}

	// ---- the tide in river mouths: how much a cell's water follows the sea (1 at its level .. 0 from 2.5 m above it), for rivers that flow
	// into the sea and the banks beside them. Lakes stay
	public const float TideReach = 2.5f;
	System.Lazy<Dictionary<int, float>> mouths;
	Dictionary<int, float> Mouths()
	{
		var o = new Dictionary<int, float>(); if (Sea is not float sl || Water == null) return o; var q = new Queue<int>(); int n = N;
		bool IsSea(int k) => Water[k * 4 + 3] > 0 && MathF.Abs(Water[k * 4] - sl) < 0.6f;
		float Share(float y) { float t = Math.Clamp((y - sl) / TideReach, 0, 1); return 1 - t * t * (3 - 2 * t); }
		void Round(int k, bool fromSea)
		{
			int i = k % n, j = k / n;
			for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
				{
					int x = i + a, y = j + b; if (x < 0 || y < 0 || x >= n || y >= n) continue; int m = y * n + x; if (o.ContainsKey(m)) continue; float h = Water[m * 4], p = Water[m * 4 + 3];
					if (h > sl + TideReach || h < sl - 0.6f) continue;
					if (p > 0) { if (IsSea(m)) { if (!fromSea) o[m] = Share(h); continue; } o[m] = Share(h); q.Enqueue(m); }
					else if (!fromSea) o[m] = Share(h);   // the bank beside the river: its vertex goes along
				}
		}
		for (int k = 0; k < n * n; k++) if (IsSea(k)) { int i = k % n, j = k / n; if (i > 0 && j > 0 && i < n - 1 && j < n - 1 && !(IsSea(k - 1) && IsSea(k + 1) && IsSea(k - n) && IsSea(k + n))) Round(k, true); }
		while (q.TryDequeue(out int k)) Round(k, false);
		return o;
	}
	public float TideShare(int cell) => System.Threading.LazyInitializer.EnsureInitialized(ref mouths, () => new System.Lazy<Dictionary<int, float>>(Mouths)).Value.GetValueOrDefault(cell);
	/// at low water the rivers run on over the bare sand: cells with water there, and which way it flows. From every last river cell the way
	/// down the bed to where the sea stays (0.9 m under the mean level)
	public Dictionary<int, Vector2> TideStreams()
	{
		TideShare(0); var o = new Dictionary<int, Vector2>(); if (Sea is not float sl || Water == null || Rivers != null) return o; int n = N;   // (rivers of a big world have their own beds through the inlets)
		bool IsSea(int k) => Water[k * 4 + 3] > 0 && MathF.Abs(Water[k * 4] - sl) < 0.6f;
		foreach (int k0 in mouths.Value.Keys)
		{
			if (Water[k0 * 4 + 3] <= 0 || IsSea(k0) || Water[k0 * 4] > sl + 1.5f) continue; o.TryAdd(k0, new Vector2(Water[k0 * 4 + 1], Water[k0 * 4 + 2]));
			int i0 = k0 % n, j0 = k0 / n; bool last = false; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = i0 + a, y = j0 + b; if (x >= 0 && y >= 0 && x < n && y < n && IsSea(y * n + x)) last = true; }
			if (!last) continue; var path = new HashSet<int> { k0 }; int k = k0;
			for (int step = 0; step < 16 && H[k] > sl - 0.9f; step++)
			{
				int i = k % n, j = k / n, best = -1; float bh = 1e9f; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = i + a, y = j + b, m = y * n + x; if (x < 0 || y < 0 || x >= n || y >= n || path.Contains(m) || !IsSea(m)) continue; float h = H[m] + (a != 0 && b != 0 ? 0.02f : 0); if (h < bh) { bh = h; best = m; } }
				if (best < 0) break; var d = new Vector2(best % n - i, best / n - j).Normalized() * 0.5f; o[best] = o.TryGetValue(best, out var was) ? (was + d) / 2 : d; path.Add(best); k = best;
			}
		}
		return o;
	}
	/// the water at (x, z) with this much tide (m): the sea goes with it, a river's mouth partly, a lake not
	public (float surface, float presence) WaterNow(float x, float z, float tide)
	{
		var w = SampleWater(x, z); if (tide == 0 || w.presence <= 0 || Sea is not float sl) return w; if (MathF.Abs(w.surface - sl) < (Rivers != null ? 0.01f : 0.6f)) return (w.surface + tide, w.presence); if (Rivers != null) return (w.surface + tide * Rivers.Tide(x, z, w.surface), w.presence);
		return (w.surface + tide * TideShare(Math.Clamp((int)Math.Round(z / cs - 0.5f), 0, N - 1) * N + Math.Clamp((int)Math.Round(x / cs - 0.5f), 0, N - 1)), w.presence);
	}

	/// the visible ground or water surface (for the camera and anything that floats)
	public float Surface(float x, float z)
	{
		if (x < 0 || z < 0 || x > W || z > W) return Sea ?? 0;
		float h = SampleH(x, z); var w = SampleWater(x, z);
		return w.presence > 0 ? Math.Max(h, w.surface) : h;
	}
}

public class PeakIsland { public double[] sx, sz, sr; public bool islet, arm;   // (made in regions: the spine and its width, WorldGen.Isles)
	 public double x, z, R, c, s, ex, ez, px, pz, pd, H, along; }
public class BigMountain { public double x, z, c, s, R, Lr, H; }
public class Bay { public double x, z, r, dx, dz, st, hx, hz; }

// trees, bushes and rocks: per kind a list of instances, 8 floats each: x, y, z, scale, rotation, tint, hash, variant/hue
public class Veg
{
	public const int Spruce = 0, Broadleaf = 1, Bush = 2, Pine = 3, Birch = 4;
	public List<float>[] Trees = { new(), new(), new(), new(), new() };
	public List<float> Rocks = new();
	public void Clear() { foreach (var t in Trees) t.Clear(); Rocks.Clear(); }
	public static void Put(List<float> l, float x, float y, float z, float size, float rot, float tint, float hash, float hue) { l.Add(x); l.Add(y); l.Add(z); l.Add(size); l.Add(rot); l.Add(tint); l.Add(hash); l.Add(hue); }
}
