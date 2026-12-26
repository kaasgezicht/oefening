using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Tall grass (the web's grass.js): tufts of bent blades 0.5–1.1 m tall round the camera only. The land is cut into 16 m tiles; each
// tile's tufts are made once from a hash of the tile, where the ground suits: verges along the track and the village plots, the edges
// of woods (thinner inside), meadows in patches; never on water, steep rock, the track or plots, and thinning toward the tree line.
// Near tiles get the full tuft (grassN: 12 blades with seed heads), the rest the light one (grassF). The web object shader (kind 23)
// sizes them by season and snow, fades them toward the edge and bends them in the wind. Pressing by vehicles comes with road vehicles.
public partial class GrassView : Node3D
{
	Main main; Terrain T; Villages V; WorldParams P;
	const float TS = 16f;
	readonly Dictionary<(int, int), float[]> tiles = new();   // per tuft: x, y, z, height, rot, tint, rank
	readonly HashSet<(int, int)> making = new(); int gen;     // tiles being made on the workers; Reset bumps gen so old results are dropped
	MultiMesh near, far; ShaderMaterial mat;
	string key = "";
	public Func<float, float, bool> Blocked = (x, z) => false;
	public int Level = 2;                                     // 0 off, 1 low, 2 medium, 3 high
	static readonly (float R, float d, float far)[] LV = { (0, 0, 0), (48, 0.4f, 0.25f), (80, 0.65f, 0.22f), (125, 1f, 0.2f) };
	public int Shown { get; private set; }
	public float Radius { get; private set; }

	public void Init(Main m, Terrain t, Villages v, WorldParams p)
	{
		main = m; T = t; V = v; P = p;
		mat = (ShaderMaterial)WebModels.ObjMat.Duplicate();
		MultiMesh Make(string model)
		{
			var mod = WebModels.Get(model); if (mod == null) return null;
			var mesh = (ArrayMesh)mod.Mesh.Duplicate(); for (int i = 0; i < mesh.GetSurfaceCount(); i++) mesh.SurfaceSetMaterial(i, mat);
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh };
			AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off })); return mm;
		}
		near = Make("grassN"); far = Make("grassF");
	}

	// ---- how much tall grass the ground at (x, z) carries, 0..1 (the web's dens)
	static float Nz(float a, float b, float s) { float v = MathF.Sin(a * 12.9898f + b * 78.233f + s) * 43758.5453f; return v - MathF.Floor(v); }
	static float Vn(float x, float z, float sc, float s)
	{
		float X = x / sc, Z = z / sc, x0 = MathF.Floor(X), z0 = MathF.Floor(Z), u = X - x0, v = Z - z0, su = u * u * (3 - 2 * u), sv = v * v * (3 - 2 * v);
		return (Nz(x0, z0, s) * (1 - su) + Nz(x0 + 1, z0, s) * su) * (1 - sv) + (Nz(x0, z0 + 1, s) * (1 - su) + Nz(x0 + 1, z0 + 1, s) * su) * sv;
	}
	/// how thick the grass stands at a place; rough: from the coarse map alone, without having the fine ground made there (in a big world)
	public float Dens(float x, float z, bool rough = false)
	{
		int N = T.N; int k = Math.Clamp((int)(z / T.cs), 0, N - 1) * N + Math.Clamp((int)(x / T.cs), 0, N - 1);   // the coarse maps
		var G = T.G; float cs = G.cs; int i = G.Cell(x), j = G.Cell(z); rough &= T.Land != null; bool made = !rough || G.Has(i >> Grid.Sh, j >> Grid.Sh); float h = rough ? T.Coarse(x, z) : G.H(i, j);   // the fine ground
		if (T.Sea is float sl && h < sl + 2.2f) return 0;   // beaches
		if (T.Cover != null ? T.Cover.Shore(x, z, h) > 0.43f : T.Data != null && T.Data[k * 4 + 2] > 110) return 0;   // sandy lake shores
		if (T.Rivers != null) { var w = T.Rivers.At(x, z); if (w.presence > 0 && w.surface > h - 0.4f) return 0; } else if (T.Water != null && T.Water[k * 4 + 3] > 0 && T.Water[k * 4] > h - 0.4f) return 0;
		bool Bad(int a, int b) => made && G.Mask(a, b) > 0;
		if (Bad(i, j) || (V != null && V.List.Count > 0 && V.Blocks(x, z))) return 0;
		if (Blocked(x, z)) return 0;   // runways and the like
		int i0 = Math.Max(0, i - 1), i1 = Math.Min(G.N - 1, i + 1), j0 = Math.Max(0, j - 1), j1 = Math.Min(G.N - 1, j + 1);
		float sl2 = rough ? 0 : (MathF.Abs(G.H(i1, j) - G.H(i0, j)) + MathF.Abs(G.H(i, j1) - G.H(i, j0))) / (2 * cs);
		if (rough) { float e = T.cs; sl2 = (MathF.Abs(T.Coarse(x + e, z) - T.Coarse(x - e, z)) + MathF.Abs(T.Coarse(x, z + e) - T.Coarse(x, z - e))) / (2 * e); }
		if (sl2 > 0.85f) return 0; float steep = 1 - Math.Clamp((sl2 - 0.45f) / 0.4f, 0, 1);
		float verge = 0; for (int b = j0; b <= j1 && verge == 0; b++) for (int a = i0; a <= i1; a++) if (Bad(a, b)) { verge = 0.95f; break; }
		if (verge == 0 && V != null && V.List.Count > 0 && (V.Blocks(x + 6, z) || V.Blocks(x - 6, z) || V.Blocks(x, z + 6) || V.Blocks(x, z - 6))) verge = 0.8f;   // along the plots
		float f = T.Data != null ? T.Data[k * 4 + 3] / 255f : 0, edge = f > 0.02f ? (f < 0.75f ? Math.Clamp(f * 3, 0, 1) : 0.25f) : 0;
		float meadow = f < 0.3f ? Math.Clamp((Vn(x, z, 55, 3.1f) * 0.7f + Vn(x, z, 17, 7.7f) * 0.3f - 0.42f) * 3.2f, 0, 1) * (1 - f * 2.5f) : 0;
		float tl = P.treeLine * P.maxHeight, alt = Math.Clamp((tl * 1.05f - h) / (tl * 0.2f), 0, 1);
		return Math.Max(Math.Max(verge, edge), meadow) * steep * alt;
	}

	/// one tile's tufts (the same every time: a hash of the tile and the seed), sorted by rank so a thinned tile is an even sample
	float[] Tile(int ti, int tj)
	{
		if (tiles.TryGetValue((ti, tj), out var t)) return t;
		t = MakeTile(ti, tj); tiles[(ti, tj)] = t; return t;
	}
	[ThreadStatic] static List<(float r, float x, float y, float z, float h, float rot, float tn)> tufts;   // each worker's own list
	/// a tile's tufts, worked out (thread-safe: reads the ground, the maps and the plots only)
	float[] MakeTile(int ti, int tj)
	{
		float[] t; uint s = (uint)(ti * 73856093 ^ tj * 19349663 ^ (P.seed * 83492791));
		float Rnd() { s = unchecked(s + 0x6D2B79F5); uint q = s; q = unchecked((q ^ (q >> 15)) * (1 | q)); q = unchecked(q + ((q ^ (q >> 7)) * (61 | q)) ^ q); return ((q ^ (q >> 14))) / 4294967296f; }
		var o = tufts ??= new(); o.Clear();
		int n = (int)MathF.Round(TS * TS * 1.8f);
		for (int k = 0; k < n; k++)
		{
			float x = ti * TS + Rnd() * TS, z = tj * TS + Rnd() * TS, u = Rnd(), r = Rnd(), rot = Rnd() * 6.2832f, tn = Rnd(), hh = Rnd();
			if (x < 1 || z < 1 || x > T.W - 1 || z > T.W - 1) continue;
			float d = Dens(x, z); if (u >= d) continue;
			o.Add((r, x, T.SampleH(x, z) - 0.05f, z, (0.5f + hh * 0.55f) * (0.75f + 0.25f * d), rot, tn));
		}
		o.Sort((a, b) => a.r.CompareTo(b.r));
		t = new float[o.Count * 7]; for (int i = 0; i < o.Count; i++) { var q = o[i]; t[i * 7] = q.x; t[i * 7 + 1] = q.y; t[i * 7 + 2] = q.z; t[i * 7 + 3] = q.h; t[i * 7 + 4] = q.rot; t[i * 7 + 5] = q.tn; t[i * 7 + 6] = q.r; }
		return t;
	}

	public int TileCount(int ti, int tj) => Tile(ti, tj).Length / 7;
	/// the track or the villages changed: tufts are worked out again
	public void Reset() { tiles.Clear(); making.Clear(); gen++; key = ""; }
	/// the same for one part of the world (a village that grew, new track): the grass elsewhere stays as it is
	public void Reset(Rect2? area)
	{
		if (area is not { } a) { Reset(); return; } a = a.Grow(12);
		bool In((int i, int j) k) => a.Intersects(new Rect2(k.i * TS, k.j * TS, TS, TS)); int n = 0;
		foreach (var k in tiles.Keys.Where(In).ToList()) { tiles.Remove(k); n++; }
		if (making.Any(In)) { making.Clear(); gen++; n++; } if (n > 0) key = "";
	}

	readonly List<(float[] t, int keep)>[] parts = { new(), new() }; readonly float[][] bufs = new float[2][];   // used again on every change (they were 2 MB each time the camera had moved 4 m)

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Grass");
		if (T == null || near == null || far == null) return;
		var cam = GetViewport().GetCamera3D(); if (cam == null) return;
		var w = main.World?.Weather?.Eff(); var cw = main.World?.Clouds?.Wind ?? new Vector2(0.8f, 0.6f);
		mat.SetShaderParameter("uWindV", new Vector4(cw.X, Math.Min(1.5f, w?.wind ?? 0.4f), cw.Y, 0));
		if (Level <= 0 || !main.InGame) { if (Shown > 0) { near.VisibleInstanceCount = 0; far.VisibleInstanceCount = 0; Shown = 0; } return; }
		var L = LV[Level]; float zf = Math.Clamp(MathF.Tan(25 * MathF.PI / 180) / MathF.Tan(Mathf.DegToRad(cam.Fov) / 2), 0.8f, 2.5f);
		float R = Math.Min(L.R * zf, 240); var cp = (cam.GlobalPosition + Origin.Shift); float gy = T.SampleH(Math.Clamp(cp.X, 0, T.W), Math.Clamp(cp.Z, 0, T.W)), hgt = Math.Max(0, cp.Y - gy); Radius = R;
		mat.SetShaderParameter("uGrass", new Vector4(0, R, L.far, 0));
		if (hgt > R) { if (Shown > 0) { near.VisibleInstanceCount = 0; far.VisibleInstanceCount = 0; Shown = 0; key = ""; } return; }
		float rh = MathF.Sqrt(R * R - hgt * hgt);
		string k = $"{Level}|{MathF.Round(cp.X / 4)},{MathF.Round(cp.Z / 4)}|{MathF.Round(rh / 4)}"; if (k == key) return; key = k;
		int i0 = (int)MathF.Floor((cp.X - rh) / TS), i1 = (int)MathF.Floor((cp.X + rh) / TS), j0 = (int)MathF.Floor((cp.Z - rh) / TS), j1 = (int)MathF.Floor((cp.Z + rh) / TS), made = 0;
		parts[0].Clear(); parts[1].Clear(); Span<int> tot = stackalloc int[2]; tot.Clear();
		for (int j = j0; j <= j1; j++)
			for (int i = i0; i <= i1; i++)
			{
				float cx = Math.Clamp(cp.X, i * TS, (i + 1) * TS), cz = Math.Clamp(cp.Z, j * TS, (j + 1) * TS), d = new Vector3(cx - cp.X, hgt, cz - cp.Z).Length(); if (d > R) continue;
				if (!tiles.TryGetValue((i, j), out var t))
				{
					// made on a worker; until then the tile has no grass (they come in at the faded rim first, nearest first)
					if (making.Count < 64 && making.Add((i, j))) { int ti = i, tj = j, g0 = gen; Jobs.Run(() => { try { return MakeTile(ti, tj); } catch (Exception) { return null; } }, r => { if (g0 != gen) return; making.Remove((ti, tj)); if (r != null) tiles[(ti, tj)] = r; key = ""; }); }   // (null: a plot list changed under it; tried again)
					made++; continue;
				}
				int n = t.Length / 7; if (n == 0) continue;
				int keep = (int)MathF.Ceiling(n * L.d * (1 - (1 - L.far) * MathF.Pow(Math.Clamp(d / R, 0, 1), 0.6f))); int f = d > R * 0.4f ? 1 : 0;
				parts[f].Add((t, keep)); tot[f] += keep;
			}
		if (made > 0) key = "";   // tiles still coming
		if (tiles.Count > 2600)   // forget the far ones
		{
			var far = new List<(int, int)>(); foreach (var q in tiles.Keys) if (MathF.Abs((q.Item1 + 0.5f) * TS - cp.X) > R * 2 + 64 || MathF.Abs((q.Item2 + 0.5f) * TS - cp.Z) > R * 2 + 64) far.Add(q);
			foreach (var q in far) tiles.Remove(q);
		}
		for (int f = 0; f < 2; f++)
		{
			var mm = f == 0 ? near : far; if (tot[f] == 0) { mm.VisibleInstanceCount = 0; continue; }   // (sending nothing to a buffer not made yet: an error every frame)
			if (mm.InstanceCount < tot[f]) mm.InstanceCount = (int)(tot[f] * 1.3f) + 64;
			int all = mm.InstanceCount * 16; if (bufs[f] == null || bufs[f].Length < all) bufs[f] = new float[all]; var buf = bufs[f]; int o = 0;
			foreach (var (t, keep) in parts[f])
				for (int q = 0; q < keep; q++)
				{
					int b = q * 7; float h = t[b + 3], c = MathF.Cos(t[b + 4]) * h, s = MathF.Sin(t[b + 4]) * h; int p = o * 16;
					// rows of the 3×4 transform: rotation about y, scaled by the tuft's height; custom: hash, tint, kind 23
					buf[p] = c; buf[p + 1] = 0; buf[p + 2] = s; buf[p + 3] = t[b];
					buf[p + 4] = 0; buf[p + 5] = h; buf[p + 6] = 0; buf[p + 7] = t[b + 1];
					buf[p + 8] = -s; buf[p + 9] = 0; buf[p + 10] = c; buf[p + 11] = t[b + 2];
					buf[p + 12] = t[b + 6]; buf[p + 13] = t[b + 5] - 0.5f; buf[p + 14] = 23; buf[p + 15] = 0; o++;
				}
			RenderingServer.MultimeshSetBuffer(mm.GetRid(), buf.AsSpan(0, all)); mm.VisibleInstanceCount = tot[f];
		}
		Shown = tot[0] + tot[1];
	}
}
