using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// Draws the ground for a world of any size (CDLOD: chunked quadtree level of detail). The world is a quadtree of square nodes; every
// node is the same grid of 32 × 32 quads, so a node twice as big has cells twice as big. Each frame the nodes are chosen by distance:
// a node is split into its four children while the camera is within the children's range (and their heights are ready), so the cells
// near the camera are 4 m and they double with every range further out. Toward the end of its range a node's grid turns smoothly into
// its parent's (the vertex shader's morph), so there are no cracks and nothing pops; skirts hide any rest. Each node's heights (35 × 35
// with a border, so normals are right at its edges) and track mask are a layer of two texture arrays, made on the job workers: near
// nodes read the fine grid with its earthworks, far nodes the band-limited height function. The look is painted per pixel in
// terrain.gdshader from the coarse world maps, so it does not depend on the mesh. Main-thread work is bounded per frame.
public partial class TerrainView : Node3D
{
	public const int Q = 32, TN = Q + 3, Layers = 1024;
	public float TideSent { get; private set; }
	public void SetTide(float tide, float amp) { TideSent = tide; Set("tide", tide); Set("tide_amp", amp); }
	float caustics; public void SetUnder(float k) { if (MathF.Abs(k - caustics) < 0.004f && (k > 0) == (caustics > 0)) return; caustics = k; Set("caustics", k); }   // (UnderView)
	Terrain T; ShaderMaterial mat, matOpen; ArrayMesh grid; void Set(string k, Variant v) { mat.SetShaderParameter(k, v); matOpen.SetShaderParameter(k, v); }
	public float DetailScale = 1f;
	public ImageTexture MapTex, WaterTex, MtnTex, NrmTex;
	Texture2DArray hts, msk, cov; Rid htsRid, mskRid, covRid;
	float leaf; int levels; float[] range;
	class Node { public int L, X, Z, Layer = -1, Want; public bool Pending; public float Min, Max; public long Used, MadeF; public MeshInstance3D Mi; public List<Portal> Open; public int OpenVer = -1; }
	/// the tunnel mouths of the track now (after each Carve), at most MaxOpen in one node: a node that has some is drawn with the shader that leaves them out
	public const int MaxOpen = 6; List<Portal> portals = new(); int portalVer;
	static readonly StringName[] PA = Enumerable.Range(0, MaxOpen).Select(k => new StringName("pa" + k)).ToArray(), PB = Enumerable.Range(0, MaxOpen).Select(k => new StringName("pb" + k)).ToArray();
	public void Openings(List<Portal> p) { portals = p; portalVer++; }
	List<Portal> OpenIn(Node n)
	{
		if (n.OpenVer == portalVer) return n.Open; n.OpenVer = portalVer; n.Open = null; if (n.L > 2) return null; float s = Size(n.L), x = n.X * s, z = n.Z * s, m = 14;
		foreach (var p in portals) { float r = m + Math.Max(p.Front, p.Back); if (p.X > x - r && p.X < x + s + r && p.Z > z - r && p.Z < z + s + r) (n.Open ??= new()).Add(p); }
		if (n.Open?.Count > MaxOpen) n.Open = n.Open.Take(MaxOpen).ToList(); return n.Open;
	}
	readonly Dictionary<(int, int, int), Node> nodes = new();
	readonly Stack<int> freeLayers = new(); readonly List<MeshInstance3D> pool = new(); int poolUsed;
	long frame;
	public int Drawn { get; private set; }
	readonly List<(Node, int, float, float, float, List<Portal>)> shownKey = new();   // what each pooled MeshInstance shows
	public int Made { get; private set; }

	public void Build(Terrain t, WorldParams p)
	{
		T = t; foreach (var c in GetChildren()) c.QueueFree(); nodes.Clear(); pool.Clear(); freeLayers.Clear();
		int N = T.N;
		// the coarse world maps for the shader: wetness, sediment, shore, forest (RGBA8); water surface and presence (RG half float);
		// mountain mask (R8); normals (RG8, with mipmaps, so far slopes are smooth instead of shimmering)
		MapTex = ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.Rgba8, T.Data));
		var wb = new byte[N * N * 8];
		for (int k = 0; k < N * N; k++) { BitConverter.TryWriteBytes(new Span<byte>(wb, k * 8, 4), T.Water[k * 4]); BitConverter.TryWriteBytes(new Span<byte>(wb, k * 8 + 4, 4), T.Water[k * 4 + 3]); }
		var wimg = Image.CreateFromData(N, N, false, Image.Format.Rgf, wb); wimg.Convert(Image.Format.Rgh); WaterTex = ImageTexture.CreateFromImage(wimg);
		var mb = new byte[N * N]; for (int k = 0; k < N * N; k++) mb[k] = (byte)Math.Clamp(T.Mm[k] * 255, 0, 255);
		MtnTex = ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.R8, mb));
		var nb = new byte[N * N * 2];
		Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				float l = T.H[j * N + Math.Max(i - 1, 0)], r = T.H[j * N + Math.Min(i + 1, N - 1)], u = T.H[Math.Max(j - 1, 0) * N + i], d = T.H[Math.Min(j + 1, N - 1) * N + i];
				var nv = new Vector3((l - r) / (2 * T.cs), 1, (u - d) / (2 * T.cs)).Normalized();
				nb[(j * N + i) * 2] = (byte)Math.Clamp(nv.X * 127.5f + 127.5f, 0, 255); nb[(j * N + i) * 2 + 1] = (byte)Math.Clamp(nv.Z * 127.5f + 127.5f, 0, 255);
			}
		});
		var ni = Image.CreateFromData(N, N, false, Image.Format.Rg8, nb); ni.GenerateMipmaps(); NrmTex = ImageTexture.CreateFromImage(ni);
		// the node textures: one layer per node with data
		var hl = new Godot.Collections.Array<Image>(); var ml = new Godot.Collections.Array<Image>();
		var h0 = Image.CreateEmpty(TN, TN, false, Image.Format.Rf); var m0 = Image.CreateEmpty(TN, TN, false, Image.Format.R8);
		for (int i = 0; i < Layers; i++) { hl.Add(h0); ml.Add(m0); }
		hts = new Texture2DArray(); hts.CreateFromImages(hl); msk = new Texture2DArray(); msk.CreateFromImages(ml); htsRid = hts.GetRid(); mskRid = msk.GetRid();
		{ var cl = new Godot.Collections.Array<Image>(); var c0 = Image.CreateEmpty(TN, TN, false, Image.Format.Rgba8); for (int i = 0; i < (T.Cover != null ? Layers : 1); i++) cl.Add(c0); cov = new Texture2DArray(); cov.CreateFromImages(cl); covRid = cov.GetRid(); }   // (what lies on the ground, per node: only in a big world made in regions)
		for (int i = Layers - 1; i >= 0; i--) freeLayers.Push(i);
		mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") }; matOpen = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain_open.gdshader") };
		Set("map_tex", MapTex); Set("water_tex", WaterTex); Set("mtn_tex", MtnTex); Set("nrm_tex", NrmTex);
		Set("hts", hts); Set("msk", msk); Set("cov", cov); Set("coarse_cs", T.cs); Set("half_cell", T.G.cs * 0.5f);
		Set("world_size", T.W); Set("sea_level", T.Sea ?? -1000f); Set("fine_land", T.Land != null ? 1f : 0f);
		Set("snow_height", p.snowLine * Math.Max(p.maxHeight, p.mapStyle == "peaks" ? p.bigMtnHeight * 0.8f : p.maxHeight));
		Set("tree_height", p.treeLine * p.maxHeight); Set("detail_tex", DetailNoise());
		grid = GridMesh();
		// the quadtree: leaves of 32 fine cells; levels until one node covers the world
		leaf = Q * T.G.cs; levels = 1; while (leaf * (1 << (levels - 1)) < T.W) levels++;
		range = new float[levels]; for (int l = 0; l < levels; l++) range[l] = 2.4f * leaf * (1 << l) * DetailScale;
		// the top levels at once (the whole world is drawn from the first frame), the rest come as the camera needs them
		int top = levels - 1, n = (int)MathF.Ceiling(T.W / (leaf * (1 << top)));
		for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { var nd = Get(top, x, z); Fill(nd, Make(nd.L, nd.X, nd.Z)); for (int c = 0; c < 4; c++) { var ch = Get(top - 1, x * 2 + (c & 1), z * 2 + (c >> 1)); if (Inside(ch)) Fill(ch, Make(ch.L, ch.X, ch.Z)); } }
		Log.Info($"ground: {levels} levels, leaves {leaf:0} m, ranges {range[0]:0}–{range[levels - 1]:0} m");
	}

	static NoiseTexture2D DetailNoise() => new NoiseTexture2D
	{
		Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
		Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.035f, FractalOctaves = 4, Seed = 7 },
	};

	/// the node grid: (Q + 1)² points at whole x, z; a skirt (y = 1) round the edge
	static ArrayMesh GridMesh()
	{
		int n = Q + 1; var pos = new List<Vector3>(); var idx = new List<int>();
		for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) pos.Add(new Vector3(a, 0, b));
		for (int b = 0; b < Q; b++) for (int a = 0; a < Q; a++)
			{
				int v = b * n + a; bool flip = ((a + b) & 1) == 0;   // alternate the diagonals (no bias in one direction)
				if (flip) { idx.Add(v); idx.Add(v + 1); idx.Add(v + n + 1); idx.Add(v); idx.Add(v + n + 1); idx.Add(v + n); }
				else { idx.Add(v); idx.Add(v + 1); idx.Add(v + n); idx.Add(v + 1); idx.Add(v + n + 1); idx.Add(v + n); }
			}
		void Skirt(Func<int, int> edge, bool flip)
		{
			int s0 = pos.Count; for (int q = 0; q < n; q++) { var p = pos[edge(q)]; pos.Add(new Vector3(p.X, 1, p.Z)); }
			for (int q = 0; q < n - 1; q++) { int a = edge(q), b = edge(q + 1), c = s0 + q, d = s0 + q + 1; if (!flip) { idx.Add(a); idx.Add(c); idx.Add(b); idx.Add(b); idx.Add(c); idx.Add(d); } else { idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c); } }
		}
		Skirt(q => q, false); Skirt(q => (n - 1) * n + q, true); Skirt(q => q * n, true); Skirt(q => q * n + n - 1, false);
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); return m;
	}

	float Size(int l) => leaf * (1 << l);
	bool Inside(Node n) { float s = Size(n.L); return n.X * s < T.W && n.Z * s < T.W; }
	Node Get(int l, int x, int z)
	{
		if (!nodes.TryGetValue((l, x, z), out var n))
		{
			n = new Node { L = l, X = x, Z = z }; float s = Size(l), mn = 1e9f, mx = -1e9f;
			for (int b = 0; b <= 4; b++) for (int a = 0; a <= 4; a++) { float h = T.Coarse(Math.Min((x + a / 4f) * s, T.W), Math.Min((z + b / 4f) * s, T.W)); mn = Math.Min(mn, h); mx = Math.Max(mx, h); }
			n.Min = mn - 30; n.Max = mx + 30; nodes[(l, x, z)] = n;   // a guess until its heights are made
		}
		n.Used = frame; return n;
	}

	public const float CovStep = 32;   // nodes with points this far apart or closer have their own map of the ground; further off the coarse map does
	static readonly System.Collections.Concurrent.ConcurrentBag<float[]> spare = new(); static readonly byte[] noMask = new byte[TN * TN];
	/// a node's heights and track mask (worker thread): near nodes from the fine grid (earthworks and all), far ones from the height function
	(float[] h, byte[] m, byte[] c, float mn, float mx) Make(int l, int x, int z)
	{
		float s = Size(l), sp = s / Q, x0 = x * s, z0 = z * s; if (!spare.TryTake(out var h)) h = new float[TN * TN]; byte[] m = null; float mn = 1e9f, mx = -1e9f;
		bool fine = sp <= 4 * T.G.cs + 0.01f; var G = T.G;
		for (int b = 0; b < TN; b++) for (int a = 0; a < TN; a++)
			{
				float hc = G.cs * 0.5f, px = Math.Clamp(x0 + hc + (a - 1) * sp, 0, T.W), pz = Math.Clamp(z0 + hc + (b - 1) * sp, 0, T.W);
				float v = fine ? G.Sample(px, pz) : T.Height(px, pz, 2 * sp);
				if (fine && sp > G.cs * 1.01f) v = Math.Min(v, BedLow(G, px, pz, sp));   // coarser near nodes: a 5 m cutting falls between 8–16 m samples
				h[b * TN + a] = v;
				if (a >= 1 && b >= 1 && a <= Q + 1 && b <= Q + 1) { mn = Math.Min(mn, v); mx = Math.Max(mx, v); }
				if (fine) { byte k = G.MaskAt(px, pz); if (k > 0) (m ??= new byte[TN * TN])[b * TN + a] = k; }
			}
		return (h, m, T.Cover != null && sp < CovStep * 1.5f ? T.Cover.Map(x0 + G.cs * 0.5f - sp, z0 + G.cs * 0.5f - sp, sp, TN, h) : null, mn, mx);
	}
	/// the lowest ground of the track bed (mask ≥ 128) within a coarse sample's cell, or +∞: points 8–16 m apart miss a cutting
	/// (the hill closed over the line in the distance and where the near ground morphs into its parent)
	static float BedLow(Grid G, float px, float pz, float sp)
	{
		float r = sp * 0.5f, low = float.PositiveInfinity;
		for (float dz = -r; dz <= r + 0.01f; dz += G.cs) for (float dx = -r; dx <= r + 0.01f; dx += G.cs)
			if (G.MaskAt(px + dx, pz + dz) >= 128) low = Math.Min(low, G.Sample(px + dx, pz + dz));
		return low;
	}
	void Fill(Node n, (float[] h, byte[] m, byte[] c, float mn, float mx) d)
	{
		if (n.Layer < 0) { if (freeLayers.Count == 0) Evict(); if (freeLayers.Count == 0) return; n.Layer = freeLayers.Pop(); }
		using (var im = Image.CreateFromData(TN, TN, false, Image.Format.Rf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(d.h.AsSpan()))) RenderingServer.Texture2DUpdate(htsRid, im, n.Layer);
		using (var im = Image.CreateFromData(TN, TN, false, Image.Format.R8, d.m ?? noMask)) RenderingServer.Texture2DUpdate(mskRid, im, n.Layer);
		if (d.c != null) using (var im = Image.CreateFromData(TN, TN, false, Image.Format.Rgba8, d.c)) RenderingServer.Texture2DUpdate(covRid, im, n.Layer);
		if (spare.Count < 64) spare.Add(d.h);
		n.Min = d.mn; n.Max = d.mx; Made++;
	}
	/// free the layers of nodes not used for a while (never the top two levels)
	void Evict()
	{
		using var __p = Prof.S("c:gevict");
		var old = new List<Node>(); foreach (var n in nodes.Values) if (n.Layer >= 0 && n.L < levels - 2 && frame - n.Used > 30) old.Add(n);
		old.Sort((a, b) => a.Used.CompareTo(b.Used));
		for (int i = 0; i < old.Count && i < 256; i++) { freeLayers.Push(old[i].Layer); old[i].Layer = -1; nodes.Remove((old[i].L, old[i].X, old[i].Z)); }
	}
	void Request(Node n)
	{
		if (n.Pending || (n.Layer >= 0 && n.Want == 0)) return;
		n.Pending = true; n.Want = 0; int l = n.L, x = n.X, z = n.Z;   // (an edit from here on asks for it again)
		Jobs.Run(() => Make(l, x, z), d => { n.Pending = false; if (!nodes.TryGetValue((l, x, z), out var q) || q != n) return; Fill(n, d); n.MadeF = frame; });
	}

	// ---- choosing the nodes (each frame)
	Vector3 cam; readonly List<Node> draw = new();
	bool Near(Node n, float r)
	{
		float s = Size(n.L), x0 = n.X * s, z0 = n.Z * s;
		float dx = Math.Max(0, Math.Max(x0 - cam.X, cam.X - (x0 + s))), dz = Math.Max(0, Math.Max(z0 - cam.Z, cam.Z - (z0 + s))), dy = Math.Max(0, Math.Max(n.Min - cam.Y, cam.Y - n.Max));
		return dx * dx + dy * dy + dz * dz < r * r;
	}
	void Select(Node n)
	{
		if (n.L > 0 && Near(n, range[n.L - 1]))
		{
			bool ready = true; var ch = new Node[4];
			for (int c = 0; c < 4; c++) { ch[c] = Get(n.L - 1, n.X * 2 + (c & 1), n.Z * 2 + (c >> 1)); if (Inside(ch[c]) && ch[c].Layer < 0) { ready = false; Request(ch[c]); } }
			if (ready) { foreach (var c in ch) if (Inside(c)) Select(c); return; }
		}
		if (n.Layer >= 0) { draw.Add(n); if (n.Want == 1 && n.L <= 3) Request(n); }
	}

	public void Update(Vector3 camPos)
	{
		if (T == null) return; frame++; T.G.Frame = frame; cam = camPos; draw.Clear();
		for (int l = 0; l < levels; l++) range[l] = 2.4f * leaf * (1 << l) * DetailScale;
		int top = levels - 1, n = (int)MathF.Ceiling(T.W / Size(top));
		using (Prof.S("c:gsel")) for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) Select(Get(top, x, z));
		// one MeshInstance per drawn node (pooled): where, which layer, where it morphs; bounds for culling
		while (pool.Count < draw.Count) { var mi = new MeshInstance3D { Mesh = grid, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.On }; AddChild(mi); pool.Add(mi); }
		for (int i = 0; i < pool.Count; i++)
		{
			var mi = pool[i]; if (i >= draw.Count) { if (mi.Visible) mi.Visible = false; continue; }
			var d = draw[i]; float s = Size(d.L), r = range[d.L];
			var op = OpenIn(d); var key = (d, d.Layer, d.Min, d.Max, r, op); if (shownKey.Count > i && shownKey[i].Equals(key)) { if (!mi.Visible) mi.Visible = true; continue; }   // unchanged: no calls into the renderer
			while (shownKey.Count <= i) shownKey.Add(default); shownKey[i] = key;
			mi.SetInstanceShaderParameter("node", new Vector4(d.X * s, d.Z * s, s, d.Layer));
			mi.MaterialOverride = op == null ? mat : matOpen;
			if (op != null) for (int k = 0; k < MaxOpen; k++)
				{
					var p = k < op.Count ? op[k] : null; mi.SetInstanceShaderParameter(PB[k], p == null ? Vector4.Zero : new Vector4(p.WL, p.WR, p.Front, p.Back)); if (p != null) mi.SetInstanceShaderParameter(PA[k], new Vector4(p.X, p.Z, p.Y + p.Roof - 0.05f, MathF.Atan2(p.Dz, p.Dx)));
				}
			mi.SetInstanceShaderParameter("morph", new Vector2(r * 0.72f, r * 0.94f));
			mi.CustomAabb = new Aabb(new Vector3(d.X * s, d.Min - 2 * s / Q, d.Z * s), new Vector3(s, d.Max - d.Min + 2 * s / Q + 1, s));
			if (!mi.Visible) mi.Visible = true;
		}
		Drawn = draw.Count;
		if (frame % 120 == 0) using (Prof.S("c:gtrim")) T.G.Trim(6000);
	}

	/// the finest node drawn over a point: in which frame it was made, and the frame now (self-test)
	public (long made, long now) MadeAt(float x, float z) { foreach (var n in draw) { float s = Size(n.L); if (x >= n.X * s && x < (n.X + 1) * s && z >= n.Z * s && z < (n.Z + 1) * s) return (n.MadeF, frame); } return (-1, frame); }
	/// the ground changed in these fine cells (earthworks): the near nodes over them are made again (the old ones show until then).
	/// Each node remembers it until it is made: a second edit elsewhere in the same frame used to wipe that out (streets that stopped halfway)
	public Action<Rect2> Changed;   // where (m)
	public void Refresh(Rect2I cells)
	{
		if (T == null || (cells.Size.X <= 0 && cells.Size.Y <= 0)) return;
		float cs = T.G.cs; var r = new Rect2((cells.Position.X - 2) * cs, (cells.Position.Y - 2) * cs, (cells.Size.X + 4) * cs, (cells.Size.Y + 4) * cs);
		foreach (var n in nodes.Values) { float s = Size(n.L); if ((n.Layer >= 0 || n.Pending) && new Rect2(n.X * s, n.Z * s, s, s).Intersects(r)) n.Want = 1; }
		Changed?.Invoke(r);
	}
	public void Rebuild(Rect2 area) => Refresh(new Rect2I((int)(area.Position.X / T.G.cs), (int)(area.Position.Y / T.G.cs), (int)(area.Size.X / T.G.cs) + 1, (int)(area.Size.Y / T.G.cs) + 1));
}

/// the floating origin: the world's nodes are shifted by −Shift so the camera stays near 0 and keeps full float precision in big
/// worlds (rebased in whole steps, so every shift is exact). Game logic stays in world coordinates; shaders get it as world_origin.
public static class Origin
{
	public const float Step = 1024; public static Vector3 Shift; public static event Action Moved;
	public static void Move(Vector3 s) { if (s == Shift) return; Shift = s; RenderingServer.GlobalShaderParameterSet("world_origin", s); Moved?.Invoke(); }
}
