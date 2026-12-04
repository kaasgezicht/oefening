using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the water. The sea (island maps) is one big wave surface that moves with the camera (dense near it, coarse far away,
// past the map's edge to the horizon). Lakes and rivers are meshes built from the generator's water cells, per chunk, each vertex
// at its cell's water surface and carrying the river's flow (for the moving ripples) and whether it falls (waterfalls).
public partial class WaterView : Node3D
{
	Terrain T;
	public ShaderMaterial SeaMat, InlandMat;
	MeshInstance3D sea;
	readonly List<MeshInstance3D> inland = new();

	public void Build(Terrain t, WorldParams p)
	{
		T = t;
		foreach (var m in inland) m.QueueFree(); inland.Clear(); sea?.QueueFree(); sea = null;
		var shader = GD.Load<Shader>("res://shaders/water.gdshader");
		InlandMat = new ShaderMaterial { Shader = shader };
		InlandMat.SetShaderParameter("swell", 0f); InlandMat.SetShaderParameter("normal_a", Normals(3)); InlandMat.SetShaderParameter("normal_b", Normals(11));
		if (T.Sea != null)
		{
			SeaMat = (ShaderMaterial)InlandMat.Duplicate();
			SeaMat.SetShaderParameter("swell", p.oceanSwell * 0.25f); SeaMat.SetShaderParameter("is_sea", true);
			sea = new MeshInstance3D { Mesh = SeaMesh(), MaterialOverride = SeaMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
			sea.ExtraCullMargin = 50; AddChild(sea);
		}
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

	static NoiseTexture2D Normals(int seed) => new NoiseTexture2D
	{
		Width = 256, Height = 256, Seamless = true, AsNormalMap = true, BumpStrength = 6f, GenerateMipmaps = true,
		Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.03f, FractalOctaves = 3, Seed = seed },
	};

	/// rings of quads round the origin, finer near the middle (the shader moves it with the camera, snapped to the grid)
	Mesh SeaMesh()
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
		var rings = new List<float> { 0 };
		float r = 4; while (r < 30000) { rings.Add(r); r *= 1.12f; }
		int seg = 96;
		for (int k = 0; k < rings.Count - 1; k++)
			for (int s = 0; s < seg; s++)
			{
				float a0 = s * Mathf.Tau / seg, a1 = (s + 1) * Mathf.Tau / seg, r0 = rings[k], r1 = rings[k + 1];
				Vector3 P(float rr, float a) => new(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
				st.AddVertex(P(r0, a0)); st.AddVertex(P(r1, a1)); st.AddVertex(P(r1, a0));
				if (k > 0) { st.AddVertex(P(r0, a0)); st.AddVertex(P(r0, a1)); st.AddVertex(P(r1, a1)); }
			}
		var m = st.Commit();
		m.CustomAabb = new Aabb(new Vector3(-30000, -20, -30000), new Vector3(60000, 40, 60000));
		return m;
	}

	Godot.Collections.Array InlandArrays(int i0, int j0, int C)
	{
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
			flow.Add(new Color(Wt[k + 1] * 0.5f + 0.5f, Wt[k + 2] * 0.5f + 0.5f, Wt[k + 3] >= 1.5f ? 1 : 0, Wt[k + 3] > 0 ? 1 : 0));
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

	public void Update(Vector3 cam)
	{
		if (sea == null) return;
		float g = 32f;   // snap so the wave grid does not swim
		sea.Position = new Vector3(Mathf.Round(cam.X / g) * g, T.Sea.Value, Mathf.Round(cam.Z / g) * g);
	}
}
