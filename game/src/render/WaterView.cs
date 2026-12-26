using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// Draws the water. The sea (island maps) is one big wave surface that moves with the camera (dense near it, coarse far away,
// past the map's edge to the horizon). Lakes and rivers are meshes built from the generator's water cells, per chunk, each vertex
// at its cell's water surface and carrying the river's flow (for the moving ripples) and whether it falls (waterfalls).
public partial class WaterView : Node3D
{
	Terrain T;
	public ShaderMaterial SeaMat, InlandMat;
	public static bool Ssr;              // ultra: screen-space reflections (water_ssr.gdshader)
	public static WaterView Current;
	public void UseSsr(bool on)
	{
		var sh = GD.Load<Shader>(on ? "res://shaders/water_ssr.gdshader" : "res://shaders/water.gdshader");
		if (InlandMat != null) InlandMat.Shader = sh; if (SeaMat != null) SeaMat.Shader = sh;
	}
	Node3D sea, seaFine, seaHigh;   // the sea: fine near the camera; from high up a coarser one
	public const float FlowScale = 6f;   // the flow is stored ×6 in the vertex colour (8 bits): the shader divides it back
	readonly List<MeshInstance3D> inland = new();

	public void Build(Terrain t, WorldParams p)
	{
		T = t;
		foreach (var m in inland) m.QueueFree(); inland.Clear(); foreach (var m in brooks.Values) m.QueueFree(); brooks.Clear(); brookAsked.Clear(); brookAt = (-1, -1, false); sea?.QueueFree(); sea = null;
		Current = this; var shader = GD.Load<Shader>(Ssr ? "res://shaders/water_ssr.gdshader" : "res://shaders/water.gdshader");
		InlandMat = new ShaderMaterial { Shader = shader, RenderPriority = -1 };   // before everything else that is see-through: rain, steam, spray and names above the water were hidden by it
		InlandMat.SetShaderParameter("swell", 0f);
		// the ground height for the shader (half floats): how deep the water is at every pixel, and how steep the bottom (shore foam)
		int n = T.N; var hb = new byte[n * n * 2];
		for (int k = 0; k < n * n; k++) BitConverter.TryWriteBytes(new Span<byte>(hb, k * 2, 2), (Half)T.H[k]);
		InlandMat.SetShaderParameter("height_tex", ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rh, hb)));
		InlandMat.SetShaderParameter("world_size", T.W); InlandMat.SetShaderParameter("cell", T.cs); InlandMat.SetShaderParameter("fine_ground", T.cs > 8.01f ? 1f : 0f);
		if (T.Sea != null)
		{
			SeaMat = (ShaderMaterial)InlandMat.Duplicate();
			SeaMat.SetShaderParameter("is_sea", true);
			// an ocean: a long fetch, bigger and choppier waves, more whitecaps; its lakes keep 0.3 of them (the web: core.js mapStyle, lakeCalm)
			Fetch = 40000; WaveSize = 1.7f; Chop = 1.1f; Foam = 1.4f; InlandMat.SetShaderParameter("wave_k", 0.3f);
			sea = new Node3D(); sea.AddChild(seaFine = SeaParts(SeaQuad, SeaNear)); sea.AddChild(seaHigh = SeaParts(5, 160)); seaHigh.Visible = false; AddChild(sea);
			int bn = (int)MathF.Ceiling(T.W / Block); blocks = new byte[bn * bn]; blockN = bn;
		}
		else { Fetch = 15000; WaveSize = 1; Chop = 0.9f; Foam = 1; }
		foreach (var m in new[] { InlandMat, SeaMat }) if (m != null) { m.SetShaderParameter("foam_k", 1 + 0.8f * Foam); m.SetShaderParameter("wind", new Vector2(MathF.Cos(Mathf.DegToRad(WindDir)), MathF.Sin(Mathf.DegToRad(WindDir)))); }
		waves = null; waveInit = false; restCam = default; simple = Settings.D.WaterSimple; PutSimple();
		// inland water by chunks of 64 cells (on worker threads)
		int N = T.N, C = 64, nc = N / C;
		for (int cj = 0; cj < nc; cj++) for (int ci = 0; ci < nc; ci++)
			{
				int a = ci, b = cj;
				Jobs.Run(() => InlandArrays(a * C, b * C, C), arr =>
				{
					if (arr == null) return;
					var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
					var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = InlandMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
					AddChild(mi); inland.Add(mi);
				});
			}
	}

	/// the brooks of a big world: squares of 512 m round the camera, made when it comes near and dropped behind it (further off the ground is drawn too coarsely to have their beds)
	readonly Dictionary<(int, int), MeshInstance3D> brooks = new(); readonly HashSet<(int, int)> brookAsked = new(); (int, int, bool) brookAt = (-1, -1, false); public const float BrookTile = 512, BrookFar = 1100;
	public int BrookTiles => brooks.Count;
	void StepBrooks(Vector3 cam)
	{
		if (T?.Rivers == null) return; bool low = cam.Y - T.Coarse(cam.X, cam.Z) < BrookFar; var at = ((int)MathF.Floor(cam.X / BrookTile * 2), (int)MathF.Floor(cam.Z / BrookTile * 2), low); if (at == brookAt) return; brookAt = at; var L = T;
		float Off(int i, int j) => new Vector2((i + 0.5f) * BrookTile - cam.X, (j + 0.5f) * BrookTile - cam.Z).Length();
		foreach (var k in brooks.Keys.Where(k => !low || Off(k.Item1, k.Item2) > BrookFar + 500).ToList()) { brooks[k].QueueFree(); brooks.Remove(k); brookAsked.Remove(k); } if (!low) return;
		int ci = (int)MathF.Floor(cam.X / BrookTile), cj = (int)MathF.Floor(cam.Z / BrookTile), n = (int)(T.W / BrookTile), r = (int)(BrookFar / BrookTile) + 1;
		for (int j = Math.Max(0, cj - r); j <= Math.Min(n - 1, cj + r); j++) for (int i = Math.Max(0, ci - r); i <= Math.Min(n - 1, ci + r); i++)
			{
				var k = (i, j); if (Off(i, j) > BrookFar || !brookAsked.Add(k)) continue;
				Jobs.Run(() => RiverArrays(k.i * BrookTile, k.j * BrookTile, BrookTile, true), arr =>
				{
					if (arr == null || L != T || !brookAsked.Contains(k) || brooks.ContainsKey(k)) return; var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
					var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = InlandMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); brooks[k] = mi;
				});
			}
	}

	/// the sky colours the water reflects (called every frame; cheap)
	public void SetSky(Sky3D sky)
	{
		foreach (var m in new[] { InlandMat, SeaMat })
		{
			if (m == null) continue;
			m.SetShaderParameter("sky_zenith", sky.Zenith); m.SetShaderParameter("sky_horizon", sky.Horizon);
			m.SetShaderParameter("fog_col", sky.FogColour); m.SetShaderParameter("day", sky.DayF);
		}
	}

	bool under; public void SetUnder(bool on, Color c) { if (SeaMat == null) return; if (on) SeaMat.SetShaderParameter("under_col", c); if (on == under) return; under = on; SeaMat.SetShaderParameter("under", on ? 1f : 0f); }   // (UnderView)
	public Coast Coast;
	static readonly bool NoSwell = OS.GetCmdlineUserArgs().Contains("--waterdebug=noswell");

	/// nested squares of quads round the camera: 1.25 m quads to 80 m out (they carry the 6–24 m waves), then rings with twice the reach
	/// and quads of a 32nd of it, to 41 km. The outer vertices of each square stand on the next ring's vertices, so no slit can open
	public const float SeaQuad = 1.25f, SeaNear = 80;
	public static (Vector3[] v, int[] idx) SeaGrid(float quad = SeaQuad, float near = SeaNear)
	{
		var v = new List<Vector3>(); var idx = new List<int>(); var map = new Dictionary<(int, int), int>();
		int At(int x, int z) { if (map.TryGetValue((x, z), out int i)) return i; v.Add(new Vector3(x * quad, 0, z * quad)); return map[(x, z)] = v.Count - 1; }   // in units of a quad
		void Tri(int a, int b, int c) { if (a != b && b != c && a != c) { idx.Add(a); idx.Add(b); idx.Add(c); } }
		int half = (int)(near / quad), st = 1, hole = 0;
		while (half * quad < 42000)
		{
			int next = half * 2 / 32, H = half, Q = st;   // the next ring's quads
			int V(int x, int z)
			{
				if (Math.Abs(z) == H) x = (int)MathF.Round(x / (float)next) * next; else if (Math.Abs(x) == H) z = (int)MathF.Round(z / (float)next) * next;
				return At(x, z);
			}
			for (int z = -half; z < half; z += st) for (int x = -half; x < half; x += st)
				{
					if (x >= -hole && x < hole && z >= -hole && z < hole) continue;
					int a = V(x, z), b = V(x + Q, z), c = V(x, z + Q), d = V(x + Q, z + Q); Tri(a, b, d); Tri(a, d, c);
				}
			hole = half; half *= 2; st = next;
		}
		return (v.ToArray(), idx.ToArray());
	}
	/// the grid in eight parts, the near square and the rings by quarter, so what lies behind the camera is not drawn
	Node3D SeaParts(float quad, float near)
	{
		var (v, idx) = SeaGrid(quad, near); var o = new Node3D(); var part = new List<int>[8]; for (int i = 0; i < 8; i++) part[i] = new();
		for (int i = 0; i < idx.Length; i += 3)
		{
			var c = (v[idx[i]] + v[idx[i + 1]] + v[idx[i + 2]]) / 3; int k = (c.X > 0 ? 1 : 0) + (c.Z > 0 ? 2 : 0) + (MathF.Max(MathF.Abs(c.X), MathF.Abs(c.Z)) < near ? 0 : 4);
			part[k].Add(idx[i]); part[k].Add(idx[i + 1]); part[k].Add(idx[i + 2]);
		}
		foreach (var l in part)
		{
			var map = new Dictionary<int, int>(); var pv = new List<Vector3>(); var pi = new int[l.Count]; for (int i = 0; i < pi.Length; i++) { if (!map.TryGetValue(l[i], out int q)) { map[l[i]] = q = pv.Count; pv.Add(v[l[i]]); } pi[i] = q; }
			var nrm = new Vector3[pv.Count]; Array.Fill(nrm, Vector3.Up); var box = new Aabb(pv[0], Vector3.Zero); foreach (var q in pv) box = box.Expand(q);
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = pv.ToArray(); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Index] = pi;
			var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); m.CustomAabb = new Aabb(box.Position - new Vector3(20, 30, 20), box.Size + new Vector3(40, 60, 40));   // (the waves move the points)
			o.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = SeaMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		}
		return o;
	}

	// ---- is there any sea in view? Between hills the whole surface lay hidden under the ground, and was drawn all the same
	const float Block = 32, Above = 5, Below = 12;   // ground less than 5 m above the sea counts as sea (tide, waves on the shore); wave troughs and low water down to -12 m
	byte[] blocks; int blockN;   // per 32 m of ground: 0 not looked at, 1 sea, 2 dry
	/// the ground changed here: looked at again
	public void GroundMoved(Rect2 r)
	{
		if (blocks == null) return;
		for (int z = Math.Max(0, (int)(r.Position.Y / Block) - 1); z <= Math.Min(blockN - 1, (int)(r.End.Y / Block) + 1); z++) for (int x = Math.Max(0, (int)(r.Position.X / Block) - 1); x <= Math.Min(blockN - 1, (int)(r.End.X / Block) + 1); x++) blocks[z * blockN + x] = 0;
	}
	/// on the safe side: true when unsure. cam: where the camera is; b: how it looks; tan: half the view's width and height at 1 m
	public bool SeaInView(Vector3 cam, Basis b, Vector2 tan, int look = 40)
	{
		float level = T.Sea.Value; if (blocks == null || cam.Y < level + Above + 4) return true;
		float x0 = cam.X, x1 = cam.X, z0 = cam.Z, z1 = cam.Z;
		for (int k = 0; k < 4; k++)
		{
			var d = b * new Vector3((k & 1) == 0 ? -tan.X : tan.X, (k & 2) == 0 ? -tan.Y : tan.Y, -1); if (d.Y > -0.02f) return true;   // the horizon: always sea
			float t = (cam.Y - level + Below) / -d.Y, x = cam.X + d.X * t, z = cam.Z + d.Z * t; x0 = MathF.Min(x0, x); x1 = MathF.Max(x1, x); z0 = MathF.Min(z0, z); z1 = MathF.Max(z1, z);
		}
		if (x0 < 0 || z0 < 0 || x1 >= T.W || z1 >= T.W) return true;
		// a block of low ground counts when its box is in the picture
		var side = new[] { new Vector3(-1, 0, -tan.X), new Vector3(1, 0, -tan.X), new Vector3(0, -1, -tan.Y), new Vector3(0, 1, -tan.Y) }; for (int k = 0; k < 4; k++) side[k] = b * side[k];
		bool In(int x, int z)
		{
			foreach (var n in side) if (n.X * ((n.X > 0 ? x + 1 : x) * Block - cam.X) + n.Y * ((n.Y > 0 ? level + Above : level - Below) - cam.Y) + n.Z * ((n.Z > 0 ? z + 1 : z) * Block - cam.Z) < 0) return false;
			return true;
		}
		bool unsure = false;
		for (int z = (int)(z0 / Block); z <= Math.Min(blockN - 1, (int)(z1 / Block)); z++) for (int x = (int)(x0 / Block); x <= Math.Min(blockN - 1, (int)(x1 / Block)); x++)
			{
				ref byte q = ref blocks[z * blockN + x]; if (q == 2 || !In(x, z)) continue; if (q == 0) { if (look-- <= 0) { unsure = true; continue; } q = Dry(x, z) ? (byte)2 : (byte)1; }
				if (q == 1) return true;
			}
		return unsure;
	}
	bool Dry(int bx, int bz)
	{
		float lim = T.Sea.Value + Above;
		for (float z = 0; z <= Block; z += 8) for (float x = 0; x <= Block; x += 8) if (T.SampleH(MathF.Min(bx * Block + x, T.W - 1), MathF.Min(bz * Block + z, T.W - 1)) < lim) return false;
		return true;
	}
	/// half the width and height of what a camera sees at 1 m away
	public static Vector2 HalfView(Camera3D c) { var v = c.GetViewport().GetVisibleRect().Size; float t = MathF.Tan(Mathf.DegToRad(c.Fov / 2)), a = v.X / Math.Max(1, v.Y); return c.KeepAspect == Camera3D.KeepAspectEnum.Height ? new(t * a, t) : new(t, t / a); }
	public (bool shown, bool high) SeaState => (sea?.Visible == true, seaHigh?.Visible == true);

	// ---- the rivers' shallow streams over the bare sand at low water (Terrain.TideStreams): made the first time the tide goes out, hidden without tides
	MeshInstance3D streams; bool streamsAsked; public int StreamCells { get; private set; }
	public const float StreamDeep = 0.2f;
	public bool StreamsShown => streams?.Visible == true;
	void StepStreams()
	{
		float out_ = Math.Clamp((-Coast.Tide - 0.05f) / 0.2f, 0, 1); if (streams != null) { streams.Visible = out_ > 0; streams.Position = new Vector3(0, (out_ - 1) * 0.3f, 0); }   // it comes up out of the sand as the sea draws back
		if (out_ <= 0 || streamsAsked) return; streamsAsked = true;
		Jobs.Run(() => StreamArrays(T.TideStreams()), r =>
		{
			if (r.arr == null) return; StreamCells = r.n; var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, r.arr);
			streams = new MeshInstance3D { Name = "Streams", Mesh = mesh, MaterialOverride = InlandMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(streams);
		});
	}
	(Godot.Collections.Array arr, int n) StreamArrays(Dictionary<int, Vector2> S)
	{
		int N = T.N; float cs = T.cs; var pos = new List<Vector3>(); var flow = new List<Color>(); var idx = new List<int>(); var map = new Dictionary<int, int>();
		int V(int k)
		{
			if (map.TryGetValue(k, out int v)) return v; bool wet = S.TryGetValue(k, out var f);   // the banks' corners lie under the sand, so the edge follows the ground
			float y = wet ? T.H[k] + StreamDeep : T.H[k] - 0.35f; if (wet && T.Water[k * 4 + 3] > 0) y = MathF.Min(y, T.Water[k * 4] - 0.02f);
			pos.Add(new Vector3((k % N + 0.5f) * cs, y, (k / N + 0.5f) * cs)); flow.Add(new Color(Math.Clamp(f.X * FlowScale, -1f, 1f) * 0.5f + 0.5f, Math.Clamp(f.Y * FlowScale, -1f, 1f) * 0.5f + 0.5f, 0, 0)); return map[k] = pos.Count - 1;
		}
		var quads = new HashSet<int>(); foreach (int k in S.Keys) foreach (int q in new[] { k, k - 1, k - N, k - N - 1 }) if (q >= 0 && q % N < N - 1 && q / N < N - 1) quads.Add(q);
		foreach (int q in quads) { int a = V(q), b = V(q + 1), c = V(q + N), d = V(q + N + 1); idx.Add(a); idx.Add(b); idx.Add(d); idx.Add(a); idx.Add(d); idx.Add(c); }
		if (idx.Count == 0) return (null, 0); var nrm = new Vector3[pos.Count]; Array.Fill(nrm, Vector3.Up); var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Color] = flow.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray(); return (arr, S.Count);
	}

	/// the lakes and rivers of a world made in regions, a square of the world with quads of 16 m: every vertex at the water level of its place, a little on under the banks
	Godot.Collections.Array RiverArrays(float x0, float z0, float side, bool brooks = false)
	{
		var R = T.Rivers; float q = brooks ? 6.4f : 16, mg = brooks ? 4 : 13; int kind = brooks ? 2 : 1; int n = (int)(side / q) + 1; if (!R.Any(x0, z0, side)) return null; var at = new int[n * n]; Array.Fill(at, -1); var pos = new List<Vector3>(); var flow = new List<Color>(); var idx = new List<int>(); var near = new bool[n * n]; var uv = new List<Vector2>();
		for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) near[j * n + i] = (!brooks || R.InLake(x0 + i * q, z0 + j * q, out _) < -0.1f && !(R.Nearest(x0 + i * q, z0 + j * q, out float eb, out _, out _, out _, 1) && eb < 0)) && R.Level(x0 + i * q, z0 + j * q, mg, out float y, out _, out _, out _, kind) && !(T.Sea is float sl && y < sl + 0.03f);   // (at the level of the sea the sea itself is drawn)
		int V(int i, int j)
		{
			int k = j * n + i; if (at[k] >= 0) return at[k]; float x = x0 + i * q, z = z0 + j * q; R.Level(x, z, 40, out float y, out float fx, out float fz, out bool falls, kind); falls = R.FallNear(x, z, 20); uv.Add(new Vector2(brooks ? 1 : 0, Math.Clamp(R.Outside(x, z, kind), -99, 99)));
			pos.Add(new Vector3(x, y, z)); flow.Add(new Color(Math.Clamp(fx * FlowScale, -1f, 1f) * 0.5f + 0.5f, Math.Clamp(fz * FlowScale, -1f, 1f) * 0.5f + 0.5f, falls ? 1 : 0, R.Tide(x, z, y))); return at[k] = pos.Count - 1;
		}
		for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int k = j * n + i; if (!(near[k] || near[k + 1] || near[k + n] || near[k + n + 1])) continue; int a = V(i, j), b = V(i + 1, j), c = V(i, j + 1), d = V(i + 1, j + 1); idx.Add(a); idx.Add(b); idx.Add(d); idx.Add(a); idx.Add(d); idx.Add(c); }
		if (idx.Count == 0) return null; System.Threading.Interlocked.Add(ref InlandTris, idx.Count / 3); var nrm = new Vector3[pos.Count]; Array.Fill(nrm, Vector3.Up); var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Color] = flow.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); return arr;   // (UV: 1 for a brook, shallow whatever the coarse ground says; and how far outside the water)
	}
	public static int InlandTris;

	Godot.Collections.Array InlandArrays(int i0, int j0, int C)
	{
		if (T.Rivers != null) return RiverArrays(i0 * T.cs, j0 * T.cs, C * T.cs);
		int N = T.N; float cs = T.cs; var Wt = T.Water; float seaL = T.Sea ?? -1e9f;
		bool Wet(int i, int j)
		{
			if (i < 0 || j < 0 || i >= N || j >= N) return false; int k = (j * N + i) * 4;
			return Wt[k + 3] > 0 && !(T.Sea != null && Math.Abs(Wt[k] - seaL) < 0.6f);
		}
		// a quad for every cell that is water or touches water; vertices at cell centres
		var pos = new List<Vector3>(); var flow = new List<Color>(); var idx = new List<int>(); var map = new Dictionary<int, int>();
		int V(int i, int j)
		{
			i = Math.Clamp(i, 0, N - 1); j = Math.Clamp(j, 0, N - 1); int key = j * N + i;
			if (map.TryGetValue(key, out var v)) return v;
			int k = key * 4; float h = Wt[k];
			// a dry cell takes the neighbouring water's surface (the generator already did that); keep it just under the bank
			pos.Add(new Vector3((i + 0.5f) * cs, h, (j + 0.5f) * cs));
			flow.Add(new Color(Math.Clamp(Wt[k + 1] * FlowScale, -1f, 1f) * 0.5f + 0.5f, Math.Clamp(Wt[k + 2] * FlowScale, -1f, 1f) * 0.5f + 0.5f, Wt[k + 3] >= 1.5f ? 1 : 0, T.TideShare(key)));
			map[key] = pos.Count - 1; return pos.Count - 1;
		}
		for (int j = j0; j < j0 + C && j < N - 1; j++) for (int i = i0; i < i0 + C && i < N - 1; i++)
			{
				if (!(Wet(i, j) || Wet(i + 1, j) || Wet(i, j + 1) || Wet(i + 1, j + 1))) continue;
				int a = V(i, j), b = V(i + 1, j), c = V(i, j + 1), d = V(i + 1, j + 1);
				idx.Add(a); idx.Add(b); idx.Add(d); idx.Add(a); idx.Add(d); idx.Add(c);
			}
		if (idx.Count == 0) return null;
		var nrm = new Vector3[pos.Count]; Array.Fill(nrm, Vector3.Up);
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Color] = flow.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
		return arr;
	}

	// ---- FFT wind waves (Waves.cs): stepped on a worker up to 30 times a second, into two texture arrays both materials read
	Waves waves; Texture2DArray wDisp, wDeriv; bool waveBusy, waveInit; double waveLast = -1;
	float[] dispBuf = new float[Waves.NC * Waves.N * Waves.N * 4], derivBuf = new float[Waves.NC * Waves.N * Waves.N * 4];
	float[] dispNow;   // the step that is on screen (dispBuf belongs to the worker while a step runs)
	public float WindSpeed = 6.5f, Fetch = 15000f, WaveSize = 1, Chop = 0.9f, Foam = 1, WindDir = 60f;   // the web's defaults: fair weather 1 + 11·0.55·(0.5 + 0.45) m/s, fetch 15 km, 60°
	public int WaveSteps { get; private set; } public int WaveInitThread => waves?.InitThread ?? 0;
	readonly byte[] half = new byte[Waves.N * Waves.N * 8];   // used by one step at a time
	Godot.Collections.Array<Image> Layers(float[] a, int count = Waves.NC)
	{
		int n = Waves.N; var o = new Godot.Collections.Array<Image>(); var b = half;
		for (int c = 0; c < count; c++)
		{
			for (int i = 0; i < n * n * 4; i++) BitConverter.TryWriteBytes(new Span<byte>(b, i * 2, 2), (Half)a[c * n * n * 4 + i]);
			var im = Image.CreateFromData(n, n, false, Image.Format.Rgbah, b); im.GenerateMipmaps(); o.Add(im);
		}
		return o;
	}
	/// how far the drawn wind waves move the water at a rest point (m; the shader's wave_disp sum), read from the arrays on the CPU
	public Vector3 WaveAt(float x, float z)
	{
		if (dispNow == null) return Vector3.Zero; int n = Waves.N; var d = Vector3.Zero;
		for (int c = 0; c < Waves.NC; c++)
		{
			float u = x / Waves.L[c] * n - 0.5f, v = z / Waves.L[c] * n - 0.5f; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float fu = u - i, fv = v - j; int o0 = c * n * n;
			Vector3 S(int a, int b) { int o = (o0 + (b & (n - 1)) * n + (a & (n - 1))) * 4; return new Vector3(dispNow[o], dispNow[o + 1], dispNow[o + 2]); }
			d += S(i, j).Lerp(S(i + 1, j), fu).Lerp(S(i, j + 1).Lerp(S(i + 1, j + 1), fu), fv);
		}
		return d;
	}
	/// the wind (m/s, the weather's 1 + 11·wind): the wave spectrum is worked out again when it changed by more than 3 %
	public void SetWind(float u)
	{
		SeaMat?.SetShaderParameter("gale", Math.Clamp((u - 8) / 8, 0f, 1f));
		u = Math.Clamp(u, 1.5f, 20f); if (MathF.Abs(u - WindSpeed) <= 0.03f * WindSpeed + 0.05f) return;
		WindSpeed = u; waveInit = true;   // picked up before the next step (never while a step runs)
	}
	void InitWaves()
	{
		waves = new Waves { Chop = Chop, FoamTh = 0.2f + 0.3f * Foam, Layers = WaveLayers, Linger = !simple }; waves.Init(WindSpeed, Fetch, WindDir * Mathf.Pi / 180, WaveSize);
		wDisp = new Texture2DArray(); wDisp.CreateFromImages(Layers(dispBuf)); wDeriv = new Texture2DArray(); wDeriv.CreateFromImages(Layers(derivBuf));
		foreach (var m in new[] { InlandMat, SeaMat })
		{
			if (m == null) continue;
			m.SetShaderParameter("wave_disp", wDisp); m.SetShaderParameter("wave_deriv", wDeriv);
			m.SetShaderParameter("wave_L", new Vector4(Waves.L[0], Waves.L[1], Waves.L[2], Waves.N)); m.SetShaderParameter("wave_on", OS.GetCmdlineUserArgs().Contains("--waterdebug=nofft") ? 0f : 1f);
		}
	}
	bool frozen, stood;
	/// the wind waves stand still at a fixed moment, the same in every run (pictures to compare: Main.Views.cs)
	public bool Freeze()
	{
		frozen = true; if (stood || waves == null || wDisp == null) return true; if (waveBusy) return false; stood = true; waves = new Waves { Chop = Chop, FoamTh = 0.2f + 0.3f * Foam, Layers = WaveLayers, Linger = !simple }; waves.Init(WindSpeed, Fetch, WindDir * Mathf.Pi / 180, WaveSize);
		for (int i = 0; i < 60; i++) waves.Step(100 + i / 30.0, 1 / 30f, dispBuf, derivBuf); var (a, b) = (Layers(dispBuf), Layers(derivBuf));
		for (int c = 0; c < Waves.NC; c++) { RenderingServer.Texture2DUpdate(wDisp.GetRid(), a[c], c); RenderingServer.Texture2DUpdate(wDeriv.GetRid(), b[c], c); }
		return true;
	}
	// ---- simple water (Settings → Speed): without the smallest waves and lasting foam, half as many steps, a coarser mesh; the mesh and the pace stay
	// at the wheel of a boat (the sea is what it is about, and the hull lies in the finer waves)
	bool simple; public bool Simple { get => simple; set { if (simple == value) return; simple = value; PutSimple(); } }
	public bool Coarse => simple && !Afloat(); public double WavePace => Coarse ? 1.0 / 15 : 1.0 / 30;
	public int WaveLayers => simple ? 2 : Waves.NC;
	void PutSimple()
	{
		foreach (var m in new[] { InlandMat, SeaMat }) { m?.SetShaderParameter("wave_n", WaveLayers); m?.SetShaderParameter("sea_quad", Coarse ? 5f : SeaQuad); }
		wasCoarse = Coarse;
	}
	bool wasCoarse; int layersSent = Waves.NC;
	void StepWaves(Vector3 cam)
	{
		StepBrooks(cam);
		if (frozen) return;
		if (waves == null) InitWaves();
		double now = Time.GetTicksMsec() / 1000.0; if (waveBusy || now - waveLast < WavePace) return;
		waves.Layers = WaveLayers; waves.Linger = !simple; int send = layersSent != WaveLayers ? Waves.NC : WaveLayers; layersSent = WaveLayers;   // (a layer that goes is sent once more, empty)
		if (WavesResting = WaveSteps > 5 && !WavesNeeded(cam)) return;
		float dt = waveLast < 0 ? 0.033f : (float)Math.Min(now - waveLast, 0.2); waveLast = now; waveBusy = true;
		var buf = dispBuf; bool wind = waveInit; waveInit = false; var (ws, wf, wd, wz) = (WindSpeed, Fetch, WindDir * Mathf.Pi / 180, WaveSize);   // (new wind: the spectrum too on the worker, 12 ms)
		Jobs.Run(() => { if (wind) waves.Init(ws, wf, wd, wz); waves.Step(now, dt, buf, derivBuf); return (Layers(dispBuf, send), Layers(derivBuf, send)); }, r =>
		{
			waveBusy = false; if (wDisp == null) return;
			for (int c = 0; c < send; c++) { RenderingServer.Texture2DUpdate(wDisp.GetRid(), r.Item1[c], c); RenderingServer.Texture2DUpdate(wDeriv.GetRid(), r.Item2[c], c); }
			(dispBuf, dispNow) = (dispNow ?? new float[buf.Length], buf); WaveSteps++;
			if (WaveSteps == 5)
			{
				var st = new System.Text.StringBuilder("waves:");
				for (int c = 0; c < Waves.NC; c++) { float mh = 0, ms = 0, mf = 0; int o0 = c * Waves.N * Waves.N * 4; for (int i = 0; i < Waves.N * Waves.N; i++) { mh = MathF.Max(mh, MathF.Abs(dispNow[o0 + i * 4 + 1])); ms = MathF.Max(ms, MathF.Abs(derivBuf[o0 + i * 4])); mf = MathF.Max(mf, dispNow[o0 + i * 4 + 3]); } st.Append($" cascade {Waves.L[c]} m: height ±{mh:0.00} m, slope {ms:0.00}, foam {mf:0.00};"); }
				Log.Info(st.ToString());
			}
		});
	}

	// ---- boats in the water: the hulls cut out of it, their wakes
	public readonly WakeMap Wake = new(); readonly Vector4[] hp = new Vector4[4], hf = new Vector4[4], hs = new Vector4[4]; public int Hulls;
	public void SetShoal(Vector4 s) => SeaMat?.SetShaderParameter("shoal", s);
	/// the boats near the camera (world positions): the 4 nearest hulls into the shader, every moving one within reach into the wake map
	public void SetBoats(Vector3 cam, IEnumerable<(Coast.Boat b, float v)> boats, Coast.Boat drv, WakeMap.Mover? plane)
	{
		if (SeaMat == null) return; var L = boats.Select(q => (q.b, q.v, d: q.b == drv ? 0 : new Vector2(q.b.X - cam.X, q.b.Z - cam.Z).Length())).Where(q => q.d < 700).OrderBy(q => q.d).ToList(); Hulls = Math.Min(4, L.Count);
		for (int i = 0; i < 4; i++)
		{
			if (i >= Hulls) { hp[i] = Vector4.Zero; continue; }
			var b = L[i].b; var bas = CoastView.BoatBasis(b); hp[i] = new Vector4(b.X, b.Y, b.Z, 1); hf[i] = new Vector4(-bas.Z.X, -bas.Z.Y, -bas.Z.Z, MathF.Abs(L[i].v)); hs[i] = new Vector4(bas.X.X, bas.X.Y, bas.X.Z, 0);
		}
		SeaMat.SetShaderParameter("hull_p", hp); SeaMat.SetShaderParameter("hull_f", hf); SeaMat.SetShaderParameter("hull_s", hs);
		float cx = drv?.X ?? cam.X, cz = drv?.Z ?? cam.Z; var mv = new List<WakeMap.Mover>();
		foreach (var (b, v, _) in L) if (MathF.Abs(v) > 0.4f && MathF.Max(MathF.Abs(b.X - cx), MathF.Abs(b.Z - cz)) < 120) mv.Add(new WakeMap.Mover { Id = b, X = b.X, Z = b.Z, Hd = b.Hd, V = v, Bow = 5.2f, Stern = 6.3f, Beam = 3.6f });
		if (plane is { } p) mv.Add(p);
		Wake.Update(Coast.ShaderTime, cx, cz, mv);
		if (Wake.Changed) { Wake.Changed = false; SeaMat.SetShaderParameter("wake_tex", Wake.Tex); SeaMat.SetShaderParameter("wake_c", new Vector3(Wake.Centre.X, Wake.Centre.Y, Wake.Active ? 1 : 0)); }
	}

	public float SeaY => sea?.Position.Y ?? 0;   // where the sea's mesh lies
	public void Update(Vector3 cam)
	{
		if (InlandMat != null) StepWaves(cam);
		if (sea == null) return;
		// the swell as everything that floats knows it (Coast), so the water and the boats never drift apart
		if (Coast != null && !NoSwell) { SeaMat.SetShaderParameter("swell", Coast.Swell); SeaMat.SetShaderParameter("swell_ph", Coast.Phases(Coast.ShaderTime)); Coast.Cam = cam; }
		if (Coast != null) { InlandMat.SetShaderParameter("tide", Coast.Tide); StepStreams(); }   // the river mouths follow the sea (the vertices' share: Terrain.TideShare)
		// what is drawn of it: nothing when there is only land in view, a coarser one from high up (the rings have the same quads at that distance)
		if (GetViewport()?.GetCamera3D() is { } eye) { bool on = SeaInView(cam, eye.GlobalBasis, HalfView(eye) * 1.2f);   // (a bit wider: the camera may still turn this frame)
			 if (sea.Visible != on) sea.Visible = on; }
		float up = cam.Y - T.Sea.Value; bool hi = Coarse || up > (seaHigh.Visible ? 320 : 380); if (Coarse != wasCoarse) PutSimple(); if (hi != seaHigh.Visible) { seaHigh.Visible = hi; seaFine.Visible = !hi; }
		float g = hi ? 10f : 5f;   // snap so the wave grid does not swim: a whole number of quads near the camera
		sea.Position = new Vector3(Mathf.Round(cam.X / g) * g, Coast?.On == true ? Coast.Level : T.Sea.Value, Mathf.Round(cam.Z / g) * g);
	}
}
