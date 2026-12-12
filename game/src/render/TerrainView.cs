using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the ground: the height grid cut into chunks of 64×64 cells, each with 4 detail levels (every 1, 2, 4, 8 cells) chosen by
// distance with a margin; skirts hang from each chunk's edges so neighbours at different levels never show a crack. The meshes are
// made on worker threads. The look (grass, rock, sand, snow, wet ground, forest floor) is painted per pixel in terrain.gdshader
// from the generator's maps, so it does not depend on the mesh detail.
public partial class TerrainView : Node3D
{
	public const int CH = 64;
	Terrain T;
	ShaderMaterial mat;
	class Chunk { public int ci, cj; public MeshInstance3D Node; public Mesh[] Lods = new Mesh[4]; public bool[] Pending = new bool[4]; public int Shown = -1; public int Ver; public Vector3 Centre; }
	readonly List<Chunk> chunks = new();
	public float DetailScale = 1f;
	public ImageTexture MapTex, WaterTex, MtnTex, NrmTex, TrackTex;
	byte[] nb; Image trackImg;

	public void Build(Terrain t, WorldParams p)
	{
		T = t;
		foreach (var c in chunks) c.Node.QueueFree();
		chunks.Clear();
		int N = T.N;
		// maps for the shader: wetness, sediment, shore, forest (RGBA8); water surface and presence (RG half float); mountain mask (R8)
		MapTex = ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.Rgba8, T.Data));
		var wb = new byte[N * N * 8];
		for (int k = 0; k < N * N; k++) { BitConverter.TryWriteBytes(new Span<byte>(wb, k * 8, 4), T.Water[k * 4]); BitConverter.TryWriteBytes(new Span<byte>(wb, k * 8 + 4, 4), T.Water[k * 4 + 3]); }
		// as half floats: phone GPUs (Mali) cannot filter 32-bit float textures, which can bring the whole app down
		var wimg = Image.CreateFromData(N, N, false, Image.Format.Rgf, wb); wimg.Convert(Image.Format.Rgh);
		WaterTex = ImageTexture.CreateFromImage(wimg);
		var mb = new byte[N * N]; for (int k = 0; k < N * N; k++) mb[k] = (byte)Math.Clamp(T.Mm[k] * 255, 0, 255);
		MtnTex = ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.R8, mb));
		// ground normals at the full grid resolution (x and z in RG, y rebuilt in the shader), with mipmaps: the shading is the same
		// at every detail level of the mesh, and far slopes are smoothed instead of shimmering
		nb = new byte[N * N * 2]; Normals(0, N - 1);
		var ni = Image.CreateFromData(N, N, false, Image.Format.Rg8, nb); ni.GenerateMipmaps(); NrmTex = ImageTexture.CreateFromImage(ni);
		trackImg = Image.CreateEmpty(N, N, false, Image.Format.R8); TrackTex = ImageTexture.CreateFromImage(trackImg);
		mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") };
		mat.SetShaderParameter("map_tex", MapTex); mat.SetShaderParameter("water_tex", WaterTex); mat.SetShaderParameter("mtn_tex", MtnTex); mat.SetShaderParameter("nrm_tex", NrmTex); mat.SetShaderParameter("track_tex", TrackTex);
		mat.SetShaderParameter("world_size", T.W); mat.SetShaderParameter("sea_level", T.Sea ?? -1000f);
		mat.SetShaderParameter("snow_height", p.snowLine * Math.Max(p.maxHeight, p.mapStyle == "peaks" ? p.bigMtnHeight * 0.8f : p.maxHeight));
		mat.SetShaderParameter("detail_tex", DetailNoise());
		int nc = N / CH;
		for (int cj = 0; cj < nc; cj++) for (int ci = 0; ci < nc; ci++)
			{
				var c = new Chunk { ci = ci, cj = cj, Node = new MeshInstance3D { MaterialOverride = mat } };
				float x0 = ci * CH * T.cs, z0 = cj * CH * T.cs, s = CH * T.cs;
				c.Centre = new Vector3(x0 + s / 2, T.SampleH(x0 + s / 2, z0 + s / 2), z0 + s / 2);
				AddChild(c.Node); chunks.Add(c);
			}
	}

	/// the track mask over the whole grid (the shader's gravel and bare earth), from the pages that have one
	byte[] maskBuf;
	byte[] MaskBytes()
	{
		int N = T.N; maskBuf ??= new byte[N * N]; Array.Clear(maskBuf);
		foreach (var p in T.G.Edited()) if (p.Mask != null)
				for (int j = 0; j < Grid.P; j++) { int gj = p.Pj * Grid.P + j; if (gj >= N) break; int n = Math.Min(Grid.P, N - p.Pi * Grid.P); Array.Copy(p.Mask, j * Grid.P, maskBuf, gj * N + p.Pi * Grid.P, n); }
		return maskBuf;
	}

	void Normals(int j0, int j1)
	{
		int N = T.N; var G = T.G;
		Jobs.For(j1 - j0 + 1, jj =>
		{
			int j = j0 + jj;
			for (int i = 0; i < N; i++)
			{
				float l = G.H(i - 1, j), r = G.H(i + 1, j), u = G.H(i, j - 1), d = G.H(i, j + 1);
				var nv = new Vector3((l - r) / (2 * T.cs), 1, (u - d) / (2 * T.cs)).Normalized();
				nb[(j * N + i) * 2] = (byte)Math.Clamp(nv.X * 127.5f + 127.5f, 0, 255); nb[(j * N + i) * 2 + 1] = (byte)Math.Clamp(nv.Z * 127.5f + 127.5f, 0, 255);
			}
		});
	}

	/// the ground changed in these cells (earthworks): new normals, the track mask, and the chunk meshes there are rebuilt
	public void Refresh(Rect2I cells)
	{
		if (cells.Size.X <= 0 && cells.Size.Y <= 0) return;
		int N = T.N, j0 = Math.Max(0, cells.Position.Y - 1), j1 = Math.Min(N - 1, cells.End.Y + 1);
		Normals(j0, j1);
		var ni = Image.CreateFromData(N, N, false, Image.Format.Rg8, nb); ni.GenerateMipmaps(); NrmTex.Update(ni);
		trackImg.SetData(N, N, false, Image.Format.R8, MaskBytes()); TrackTex.Update(trackImg);
		Rebuild(new Rect2((cells.Position.X - 2) * T.cs, (cells.Position.Y - 2) * T.cs, (cells.Size.X + 4) * T.cs, (cells.Size.Y + 4) * T.cs));
	}

	static NoiseTexture2D DetailNoise() => new NoiseTexture2D
	{
		Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
		Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.035f, FractalOctaves = 4, Seed = 7 },
	};

	/// the level for a chunk at distance d (metres)
	int Want(float d) => d < 700 * DetailScale ? 0 : d < 1500 * DetailScale ? 1 : d < 3200 * DetailScale ? 2 : 3;

	public void Update(Vector3 cam)
	{
		if (T == null) return;
		float half = CH * T.cs * 0.5f;
		foreach (var c in chunks)
		{
			float d = Mathf.Max(0, new Vector2(c.Centre.X - cam.X, c.Centre.Z - cam.Z).Length() - half * 1.2f);
			int w = Want(d);
			if (c.Shown >= 0 && w > c.Shown && Want(d * 0.9f) <= c.Shown) w = c.Shown;   // a margin before going coarser
			if (c.Lods[w] == null) { Request(c, w); if (c.Shown < 0) { for (int l = 3; l >= 0; l--) if (c.Lods[l] != null) { Show(c, l); break; } } continue; }
			if (w != c.Shown) Show(c, w);
		}
	}

	void Show(Chunk c, int l) { c.Node.Mesh = c.Lods[l]; c.Shown = l; }

	void Request(Chunk c, int l)
	{
		if (c.Pending[l]) return;
		c.Pending[l] = true; int ver = c.Ver;
		Jobs.Run(() => MakeArrays(c.ci, c.cj, 1 << l), arr =>
		{
			if (ver != c.Ver) return;   // (Rebuild already cleared the flag for the new round)
			c.Pending[l] = false;   // the ground changed again while this was made: Update asks for a new one
			var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
			c.Lods[l] = m;
		});
	}

	public void Rebuild(Rect2 area)
	{
		foreach (var c in chunks)
		{
			float s = CH * T.cs; var r = new Rect2(c.ci * s, c.cj * s, s, s);
			if (!r.Intersects(area)) continue;
			for (int l = 0; l < 4; l++) { c.Lods[l] = null; c.Pending[l] = false; }
			c.Ver++;
			int shown = c.Shown; c.Shown = -1; Request(c, Math.Max(0, shown));
		}
	}

	Godot.Collections.Array MakeArrays(int ci, int cj, int step)
	{
		int N = T.N, n = CH / step + 1; float cs = T.cs; var G = T.G;
		int verts = n * n + 4 * n, idx = 0;
		var pos = new Vector3[verts]; var nrm = new Vector3[verts];
		float Hat(int i, int j) => G.H(i, j);
		Vector3 Nat(int i, int j)
		{
			float l = Hat(i - step, j), r = Hat(i + step, j), d = Hat(i, j - step), u = Hat(i, j + step);
			return new Vector3((l - r) / (2 * cs * step), 1, (d - u) / (2 * cs * step)).Normalized();
		}
		for (int b = 0; b < n; b++) for (int a = 0; a < n; a++)
			{
				int i = ci * CH + a * step, j = cj * CH + b * step;
				pos[idx] = new Vector3((i + 0.5f) * cs, Hat(i, j), (j + 0.5f) * cs); nrm[idx] = Nat(i, j); idx++;
			}
		var tris = new List<int>(n * n * 6 + n * 24);
		for (int b = 0; b < n - 1; b++) for (int a = 0; a < n - 1; a++)
			{
				int v = b * n + a;
				// split each quad along the shorter diagonal for a smoother surface
				float d1 = Math.Abs(pos[v].Y - pos[v + n + 1].Y), d2 = Math.Abs(pos[v + 1].Y - pos[v + n].Y);
				if (d1 < d2) { tris.Add(v); tris.Add(v + 1); tris.Add(v + n + 1); tris.Add(v); tris.Add(v + n + 1); tris.Add(v + n); }
				else { tris.Add(v); tris.Add(v + 1); tris.Add(v + n); tris.Add(v + 1); tris.Add(v + n + 1); tris.Add(v + n); }
			}
		// skirts: each edge copied a little lower, joined to the edge
		float drop = cs * step * 1.5f + 2f;
		void Skirt(Func<int, int> edge, bool flip)
		{
			int s0 = idx;
			for (int q = 0; q < n; q++) { int v = edge(q); pos[idx] = pos[v] - new Vector3(0, drop, 0); nrm[idx] = nrm[v]; idx++; }
			for (int q = 0; q < n - 1; q++)
			{
				int a = edge(q), b = edge(q + 1), c = s0 + q, d = s0 + q + 1;
				if (!flip) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
				else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
			}
		}
		Skirt(q => q, false); Skirt(q => (n - 1) * n + q, true); Skirt(q => q * n, true); Skirt(q => q * n + n - 1, false);
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = pos; arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Index] = tris.ToArray();
		return arr;
	}
}
