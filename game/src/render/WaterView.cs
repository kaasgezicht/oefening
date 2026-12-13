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
	MeshInstance3D sea;
	public const float FlowScale = 6f;   // the flow is stored ×6 in the vertex colour (8 bits): the shader divides it back
	readonly List<MeshInstance3D> inland = new();

	public void Build(Terrain t, WorldParams p)
	{
		T = t;
		foreach (var m in inland) m.QueueFree(); inland.Clear(); sea?.QueueFree(); sea = null;
		Current = this; var shader = GD.Load<Shader>(Ssr ? "res://shaders/water_ssr.gdshader" : "res://shaders/water.gdshader");
		InlandMat = new ShaderMaterial { Shader = shader };
		InlandMat.SetShaderParameter("swell", 0f);
		// the ground height for the shader (half floats): how deep the water is at every pixel, and how steep the bottom (shore foam)
		int n = T.N; var hb = new byte[n * n * 2];
		for (int k = 0; k < n * n; k++) BitConverter.TryWriteBytes(new Span<byte>(hb, k * 2, 2), (Half)T.H[k]);
		InlandMat.SetShaderParameter("height_tex", ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rh, hb)));
		InlandMat.SetShaderParameter("world_size", T.W); InlandMat.SetShaderParameter("cell", T.cs); InlandMat.SetShaderParameter("fine_ground", T.cs > 8.01f ? 1f : 0f);
		if (T.Sea != null)
		{
			SeaMat = (ShaderMaterial)InlandMat.Duplicate();
			SeaMat.SetShaderParameter("swell", OS.GetCmdlineUserArgs().Contains("--waterdebug=noswell") ? 0f : p.oceanSwell * 0.25f); SeaMat.SetShaderParameter("is_sea", true);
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
			flow.Add(new Color(Math.Clamp(Wt[k + 1] * FlowScale, -1f, 1f) * 0.5f + 0.5f, Math.Clamp(Wt[k + 2] * FlowScale, -1f, 1f) * 0.5f + 0.5f, Wt[k + 3] >= 1.5f ? 1 : 0, Wt[k + 3] > 0 ? 1 : 0));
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
	readonly float[] dispBuf = new float[Waves.NC * Waves.N * Waves.N * 4], derivBuf = new float[Waves.NC * Waves.N * Waves.N * 4];
	public float WindSpeed = 6.5f, Fetch = 15000f, WindDir = 60f;   // the web's defaults: fair weather 1 + 11·0.55·(0.5 + 0.45) m/s, fetch 15 km, 60°
	public int WaveSteps { get; private set; }
	static Godot.Collections.Array<Image> Layers(float[] a)
	{
		int n = Waves.N; var o = new Godot.Collections.Array<Image>();
		for (int c = 0; c < Waves.NC; c++)
		{
			var b = new byte[n * n * 8];
			for (int i = 0; i < n * n * 4; i++) BitConverter.TryWriteBytes(new Span<byte>(b, i * 2, 2), (Half)a[c * n * n * 4 + i]);
			var im = Image.CreateFromData(n, n, false, Image.Format.Rgbah, b); im.GenerateMipmaps(); o.Add(im);
		}
		return o;
	}
	/// the wind (m/s, the weather's 1 + 11·wind): the wave spectrum is worked out again when it changed by more than 3 %
	public void SetWind(float u)
	{
		u = Math.Clamp(u, 1.5f, 20f); if (MathF.Abs(u - WindSpeed) <= 0.03f * WindSpeed + 0.05f) return;
		WindSpeed = u; waveInit = true;   // picked up before the next step (never while a step runs)
	}
	void InitWaves()
	{
		waves = new Waves(); waves.Init(WindSpeed, Fetch, WindDir * Mathf.Pi / 180);
		wDisp = new Texture2DArray(); wDisp.CreateFromImages(Layers(dispBuf)); wDeriv = new Texture2DArray(); wDeriv.CreateFromImages(Layers(derivBuf));
		foreach (var m in new[] { InlandMat, SeaMat })
		{
			if (m == null) continue;
			m.SetShaderParameter("wave_disp", wDisp); m.SetShaderParameter("wave_deriv", wDeriv);
			m.SetShaderParameter("wave_L", new Vector4(Waves.L[0], Waves.L[1], Waves.L[2], Waves.N)); m.SetShaderParameter("wave_on", OS.GetCmdlineUserArgs().Contains("--waterdebug=nofft") ? 0f : 1f);
		}
	}
	void StepWaves()
	{
		if (waves == null) InitWaves();
		double now = Time.GetTicksMsec() / 1000.0; if (waveBusy || now - waveLast < 1.0 / 30) return;
		if (waveInit) { waveInit = false; waves.Init(WindSpeed, Fetch, WindDir * Mathf.Pi / 180); }
		float dt = waveLast < 0 ? 0.033f : (float)Math.Min(now - waveLast, 0.2); waveLast = now; waveBusy = true;
		Jobs.Run(() => { waves.Step(now, dt, dispBuf, derivBuf); return (Layers(dispBuf), Layers(derivBuf)); }, r =>
		{
			waveBusy = false; if (wDisp == null) return;
			for (int c = 0; c < Waves.NC; c++) { RenderingServer.Texture2DUpdate(wDisp.GetRid(), r.Item1[c], c); RenderingServer.Texture2DUpdate(wDeriv.GetRid(), r.Item2[c], c); }
			WaveSteps++;
			if (WaveSteps == 5)
			{
				var st = new System.Text.StringBuilder("waves:");
				for (int c = 0; c < Waves.NC; c++) { float mh = 0, ms = 0, mf = 0; int o0 = c * Waves.N * Waves.N * 4; for (int i = 0; i < Waves.N * Waves.N; i++) { mh = MathF.Max(mh, MathF.Abs(dispBuf[o0 + i * 4 + 1])); ms = MathF.Max(ms, MathF.Abs(derivBuf[o0 + i * 4])); mf = MathF.Max(mf, dispBuf[o0 + i * 4 + 3]); } st.Append($" cascade {Waves.L[c]} m: height ±{mh:0.00} m, slope {ms:0.00}, foam {mf:0.00};"); }
				Log.Info(st.ToString());
			}
		});
	}

	public void Update(Vector3 cam)
	{
		if (InlandMat != null) StepWaves();
		if (sea == null) return;
		float g = 32f;   // snap so the wave grid does not swim
		sea.Position = new Vector3(Mathf.Round(cam.X / g) * g, T.Sea.Value, Mathf.Round(cam.Z / g) * g);
	}
}
