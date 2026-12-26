using Godot;
using System;

namespace Trein;

// Fair-weather cumulus: copies of the Blender cloud (art/models/cloud.py), stretched and turned at random, at cloud height over the
// whole map and a band around it, drifting with the wind and wrapping round. Two batches: the nearer clouds with more detail.
// Coverage (0..1) sets how many show (the weather drives it); the rest are hidden, so changing it is smooth and costs nothing.
public partial class Clouds : Node3D
{
	struct Cloud { public Vector3 P; public float Yaw, Len, Wide, Tall, Order; }
	Cloud[] clouds;
	MultiMeshInstance3D near, far;
	float W, margin = 4000f;
	public float Coverage = 0.35f;
	public Vector2 Wind = new(5.2f, 1.8f);   // m/s
	public float Base = 700f;
	public Func<Vector3> SunDir = () => new Vector3(0.4f, 0.8f, 0.3f);   // towards the sun (for the shadows)
	public float ShadowStrength = 0.32f;
	// ---- cloud shadows: twice a second the clouds are drawn as soft ellipses into a map of the world (512², shifted along the sun by
	// their height) that the ground, tree and building shaders darken by (globals cloud_shadow, cloud_map: x0, z0, size, strength)
	Image shImg; ImageTexture shTex; double shT; float[] shBuf;
	const int ShN = 512;
	void ShadowMap()
	{
		float span = W + 2 * margin, x0 = -margin, z0 = -margin, px = span / ShN; var sd = SunDir().Normalized();
		if (shImg == null) { shImg = Image.CreateEmpty(ShN, ShN, false, Image.Format.L8); shTex = ImageTexture.CreateFromImage(shImg); }
		shBuf ??= new float[ShN * ShN];   // (the picture may be there from the full clouds)
		Array.Clear(shBuf);
		float up = Math.Max(sd.Y, 0.08f);
		foreach (var c in clouds)
		{
			if (c.Order > Coverage) continue;
			float g = Mathf.Clamp((Coverage - c.Order) * 12f, 0.05f, 1f), h = c.P.Y;   // ground is far below the clouds: height ≈ altitude
			float cx = c.P.X - sd.X / up * h, cz = c.P.Z - sd.Z / up * h, rx = c.Len * 0.5f * g, rz = c.Wide * 0.5f * g, ca = MathF.Cos(c.Yaw), sa = MathF.Sin(c.Yaw);
			float rr = Math.Max(rx, rz) * 1.2f; int i0 = (int)((cx - rr - x0) / px), i1 = (int)((cx + rr - x0) / px), j0 = (int)((cz - rr - z0) / px), j1 = (int)((cz + rr - z0) / px);
			for (int j = Math.Max(0, j0); j <= Math.Min(ShN - 1, j1); j++)
				for (int i = Math.Max(0, i0); i <= Math.Min(ShN - 1, i1); i++)
				{
					float dx = x0 + (i + 0.5f) * px - cx, dz = z0 + (j + 0.5f) * px - cz, u = (dx * ca - dz * sa) / rx, v = (dx * sa + dz * ca) / rz, r2 = u * u + v * v;
					if (r2 < 1.4f) { float a = Mathf.SmoothStep(1.4f, 0.5f, r2); int k = j * ShN + i; shBuf[k] = Math.Max(shBuf[k], a); }
				}
		}
		var bytes = new byte[ShN * ShN]; for (int k = 0; k < bytes.Length; k++) bytes[k] = (byte)(shBuf[k] * 255);
		shImg.SetData(ShN, ShN, false, Image.Format.L8, bytes); shTex.Update(shImg);
		RenderingServer.GlobalShaderParameterSet("cloud_shadow", shTex);
		RenderingServer.GlobalShaderParameterSet("cloud_map", new Vector4(x0, z0, span, ShadowStrength * Mathf.SmoothStep(0.02f, 0.25f, sd.Y)));
	}

	// ---- volumetric clouds (shaders/clouds.gdshader): a raymarched layer; the weather map (2D noise, tiled over Tile metres, drifting
	// with the wind) decides where; the old puffs stay as the simple choice. Shadows come from the same map, round the camera.
	/// the box the clouds are drawn on. Only its directions count, but all of it must lie before the camera's far end (20 km): with 64 km its sides
	/// were cut off and the clouds stopped in a straight line 5° above the horizon
	public const float Wide = 20000; public MeshInstance3D CloudBox => vol;
	/// Settings → Speed → Clouds → Realistic: shapes from 3D noise (clouds_real.gdshaderinc), up to 2.5 km tall
	public bool Realistic; bool realNow; double evo;   // (200,100 m: where all three layers of the noise begin again)
	 public float Storm; public CloudShape Shape { get; private set; } public bool RealNow => realNow; public Vector4 Bolt;
	static string Sh(string part, bool real) => $"res://shaders/clouds{(real ? "_real" : "")}{part}.gdshader";
	void SetKind(bool real)
	{
		if (real == realNow) return; if (real && !CloudShape.Ready) return;   // (its noise is made on a worker, a moment after the start)
		if (real && Shape == null) { Shape = new CloudShape(wmap, WN, seed0) { Base = Base, Tile = Tile }; Set("shape_tex", CloudShape.Texture()); Set("kind_tex", Shape.KindTexture()); }
		realNow = real; vmat.Shader = GD.Load<Shader>(Sh(half ? "_put" : "", real)); hmat.Shader = GD.Load<Shader>(Sh("_half", real)); if (half && small != null) vmat.SetShaderParameter("half_tex", small.GetTexture()); if (!real) Set("thick", Thick); shT = 0;
	}
	void StepReal(float dt)
	{
		evo = (evo + dt * 1.6) % 200100; var S = Shape; S.Off = -drift;   // (the noise is read at place + offs: this way it goes along with the wind, as rain and smoke do)
		SkyStep(dt); LowStep(dt); S.Storm = Mathf.SmoothStep(0, 1, Storm); S.Coverage = Coverage - 0.24f * S.Storm; S.Deck = Mathf.SmoothStep(0.72f, 0.95f, Coverage) * (1 - S.Storm); S.Evo = (float)evo; S.Lean = Wind.Normalized() * 0.42f;
		Set("storm", S.Storm); Set("deck", S.Deck); Set("lean", S.Lean); Set("evo", (float)evo); Set("bolt", Bolt); Set("thick", S.Tallest); Bolt.W = Math.Max(0, Bolt.W - dt * 5);
	}
	// ---- weather that travels: a coarse map of it round the camera, made on a worker once a second, and what falls under the clouds is seen from afar
	public Weather Sky; const float SkySpan = 64000; double skyT, lastT = -1; bool skyBusy; ImageTexture skyTex; public float Falls { get; private set; } public double MapAt { get; private set; } public void MapNow() => skyT = 0;
	void SkyStep(float dt)
	{
		if (Sky == null) { if (Shape.Sky != null) { Shape.Sky = null; Set("sky_at", Vector3.Zero); Falls = 0; Set("falls", 0f); skyT = 0; } return; }
		if ((skyT -= dt) > 0 || skyBusy) return; skyT = 1; skyBusy = true; var W = Sky; var M = W.Map; double t = W.T; var se = (float[])W.SeasonW.Clone(); var cam = GetViewport().GetCamera3D().GlobalPosition + Origin.Shift; const int n = CloudShape.SN; const float px = SkySpan / n; float x0 = MathF.Floor(cam.X / px) * px - SkySpan / 2, z0 = MathF.Floor(cam.Z / px) * px - SkySpan / 2;
		Jobs.Run(() =>
		{
			var f = new float[n * n * 4]; var s = new Weather.State(); float falls = 0, storm = 0; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { M.Get(x0 + (i + 0.5f) * px, z0 + (j + 0.5f) * px, t, se, 1, s); int q = (j * n + i) * 4; f[q] = Math.Clamp(s.Cover, 0.05f, 1); f[q + 1] = s.Storm; f[q + 2] = s.Rain / 1.3f; f[q + 3] = s.Snow; falls = Math.Max(falls, Math.Max(s.Rain, s.Snow)); storm = Math.Max(storm, s.Storm); }
			var by = new byte[f.Length]; for (int i = 0; i < f.Length; i++) by[i] = (byte)MathF.Round(Math.Clamp(f[i], 0, 1) * 255); return (f, by, falls, storm);
		}, r =>
		{
			skyBusy = false; if (Sky == null || Shape == null || !IsInstanceValid(this)) return; var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, r.by); if (skyTex == null) { skyTex = ImageTexture.CreateFromImage(im); Set("sky_map", skyTex); } else skyTex.Update(im);
			Shape.Sky = r.f; Shape.SkyAt = new Vector3(x0, z0, SkySpan); Shape.SkyStorm = r.storm; Falls = r.falls; MapAt = t; Set("sky_at", Shape.SkyAt); Set("falls", r.falls);
		});
	}
	// ---- clouds over the land (LowCloud.cs, plan step 13K): only with the realistic ones
	public bool Low; public Func<float, float, float> Land; public float SeaY; public Func<(float low, float damp)> Air = () => (0, 0); public Func<(Vector3 at, float r, float thin)> Clear = () => (default, 1, 1);
	double lowT; bool lowBusy; ImageTexture lowTex; float[] lowLand; Vector2 lowFrom = new(1e9f, 0); float peak = -1; public (float[] map, float x0, float z0, float top, float most) LowNow { get; private set; }
	void LowStep(float dt)
	{
		if (!Low || !realNow || Land == null) { if (LowNow.map != null) { LowNow = default; Set("low_at", Vector4.Zero); lowT = 0; } return; }
		if (LowNow.map != null) { var (at, r, thin) = Clear(); Set("low_clear", new Vector4(at.X, at.Y, at.Z, r)); Set("low_thin", thin); }
		if ((lowT -= dt) > 0 || lowBusy) return; lowT = 1; lowBusy = true; var cam = GetViewport().GetCamera3D().GlobalPosition + Origin.Shift; const float snap = 1000; float x0 = MathF.Round(cam.X / snap) * snap - LowCloud.Span / 2, z0 = MathF.Round(cam.Z / snap) * snap - LowCloud.Span / 2;
		var land = Land; float sea = SeaY, size = W, pk = peak; float H(float x, float z) => x < 0 || z < 0 || x > size || z > size ? 0 : land(x, z) - sea; var had = lowFrom == new Vector2(x0, z0) ? lowLand : null; var (low, damp) = Air(); var S = Sky; double t = S?.T ?? 0; var M = S?.Map; var se = S == null ? null : (float[])S.SeasonW.Clone(); var wind = Wind;
		Jobs.Run(() =>
		{
			if (pk < 0) for (int j = 0; j < 160; j++) for (int i = 0; i < 160; i++) pk = Math.Max(pk, H((i + 0.5f) * size / 160, (j + 0.5f) * size / 160));
			var g = had ?? LowCloud.Ground(x0, z0, H); var st = new Weather.State(); float[] lows = null; const int C = 8, K = LowCloud.N / C + 1; if (M != null) { lows = new float[K * K]; for (int j = 0; j < K; j++) for (int i = 0; i < K; i++) { M.Get(x0 + i * C * LowCloud.Cell, z0 + j * C * LowCloud.Cell, t, se, 1, st); lows[j * K + i] = st.Low * (1 - 0.8f * Math.Min(1, st.Mist)); } }
			float LowAt(int i, int j) { if (lows == null) return low; int a = i / C, b = j / C; float f = i % C / (float)C, v = j % C / (float)C; return (lows[b * K + a] * (1 - f) + lows[b * K + a + 1] * f) * (1 - v) + (lows[(b + 1) * K + a] * (1 - f) + lows[(b + 1) * K + a + 1] * f) * v; }
			var r = LowCloud.Make(g, wind, pk, LowAt, damp); var by = new byte[r.map.Length * 4]; Buffer.BlockCopy(r.map, 0, by, 0, by.Length); return (g, r, by, pk);
		}, q =>
		{
			lowBusy = false; if (!IsInstanceValid(this)) return; peak = q.pk; lowLand = q.g; lowFrom = new Vector2(x0, z0); if (!Low || !realNow) return;
			var im = Image.CreateFromData(LowCloud.N, LowCloud.N, false, Image.Format.Rgbaf, q.by); im.Convert(Image.Format.Rgbah); if (lowTex == null) { lowTex = ImageTexture.CreateFromImage(im); Set("low_map", lowTex); } else lowTex.Update(im);
			LowNow = (q.r.map, x0, z0, q.r.top, q.r.most); Set("sea_y", sea); Set("low_at", new Vector4(x0, z0, q.r.most > 0.02f ? LowCloud.Span : 0, q.r.top + 5));
		});
	}
	/// so many seconds further (pictures)
	public void Push(float s) { drift += Wind * s; evo += s * 1.6; }
	/// the ground has changed (earthworks): look again
	public void LandAgain() { lowFrom = new(1e9f, 0); lowT = 0; }
	/// how much high thin cloud the sky shows: most in fair weather and before rain, none under a closed deck
	public float Cirrus => !realNow || !Visible || !Volumetric ? 0 : Math.Clamp(1.1f - Shape.Deck - Shape.Storm - MathF.Abs(Coverage - 0.45f) * 1.2f, 0, 1); public Vector2 Drift => -drift; public Texture2D WeatherTex { get; private set; }
	int seed0;
	public bool Volumetric = true; public int Steps = 20; public Func<bool> Flying = () => false; public float Thick = 900, Tile = 24000;
	byte[] shBytes;
	MeshInstance3D vol; ShaderMaterial vmat; float[] wmap; const int WN = 512; Vector2 drift; bool shBusy;
	float Field(float x, float z)
	{
		float u = ((x + drift.X) / Tile % 1 + 1) % 1 * WN, v = ((z + drift.Y) / Tile % 1 + 1) % 1 * WN; int i = (int)u, j = (int)v; float fu = u - i, fv = v - j;
		float a = wmap[(j % WN) * WN + i % WN], b = wmap[(j % WN) * WN + (i + 1) % WN], c = wmap[((j + 1) % WN) * WN + i % WN], d = wmap[((j + 1) % WN) * WN + (i + 1) % WN];
		float w = (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv;
		return Mathf.SmoothStep(1 - Coverage - 0.04f, 1 - Coverage + 0.22f, w);
	}
	/// the classic cloud's outline at a place, for a given cover (self-test)
	public float Classic(float x, float z, float cover) { float c = Coverage; Coverage = cover; float f = Field(x, z); Coverage = c; return f; }
	void BuildVolumetric(int seed)
	{
		seed0 = seed; CloudShape.Make();
		var wn = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.028f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 5, Seed = seed };
		var img = wn.GetSeamlessImage(WN, WN); img.Convert(Image.Format.L8); var data = img.GetData(); wmap = new float[WN * WN];
		// as ranks (each value its share of the map below it): a coverage of 0.35 then covers 35 % of the sky
		var order = new int[data.Length]; for (int k = 0; k < order.Length; k++) order[k] = k; Array.Sort(order, (a, b) => data[a].CompareTo(data[b]));
		var rb = new byte[data.Length]; for (int r = 0; r < order.Length; r++) { float q = r / (float)(order.Length - 1); wmap[order[r]] = q; rb[order[r]] = (byte)(q * 255); }
		img = Image.CreateFromData(WN, WN, false, Image.Format.L8, rb);
		var det = new NoiseTexture3D { Width = 64, Height = 64, Depth = 64, Seamless = true, Invert = true,
			Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, Frequency = 0.06f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 3, Seed = seed + 9 } };
		vmat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clouds.gdshader"), RenderPriority = 100 };   // after the water (it is transparent too)
		hmat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clouds_half.gdshader") };
		Set("weather_tex", WeatherTex = ImageTexture.CreateFromImage(img)); Set("detail_tex", det); Set("base", Base); Set("thick", Thick); Set("tile", Tile);
		vol = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = vmat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16000 };
		vol.CustomAabb = new Aabb(new Vector3(-1e5f, -1e4f, -1e5f), new Vector3(2e5f, 3e4f, 2e5f)); AddChild(vol); if (half) HalfSize();
	}
	ShaderMaterial hmat; void Set(string name, Variant v) { vmat.SetShaderParameter(name, v); hmat.SetShaderParameter(name, v); }   // (the same clouds in both sizes)
	// ---- half size (Settings → Speed): the clouds in a small picture of their own, with the game's camera, put into the scene by the same box. That costs a
	// quarter of the rays; only where something stands inside the layer the ray is still worked out at full size
	SubViewport small; Camera3D smallCam; MeshInstance3D smallVol; Follower follow; bool half;
	public bool Half { get => half; set { if (half == value) return; half = value; if (vmat != null) HalfSize(); } }
	public Vector2I SmallSize => small?.Size ?? Vector2I.Zero;
	void HalfSize()
	{
		vmat.Shader = GD.Load<Shader>(Sh(half ? "_put" : "", realNow));
		if (!half) { small?.QueueFree(); follow?.QueueFree(); small = null; follow = null; return; }
		small = new SubViewport { OwnWorld3D = true, World3D = new World3D(), TransparentBg = true, UseHdr2D = true, Size = new Vector2I(64, 64), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, PositionalShadowAtlasSize = 0 };
		smallCam = new Camera3D { Current = true }; smallVol = new MeshInstance3D { Mesh = vol.Mesh, MaterialOverride = hmat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = vol.CustomAabb, ExtraCullMargin = 16000 };
		small.AddChild(smallCam); small.AddChild(smallVol); AddChild(small); vmat.SetShaderParameter("half_tex", small.GetTexture());
		follow = new Follower { Do = Follow, ProcessPriority = 1000 }; AddChild(follow);   // after everything that moves the camera, or the clouds trail behind the picture
	}
	void Follow()
	{
		if (small == null) return; bool on = IsVisibleInTree() && Volumetric && vol != null; small.RenderTargetUpdateMode = on ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled; if (!on) return;
		var vp = GetViewport(); var cam = vp?.GetCamera3D(); if (cam == null) return; var s = vp.GetVisibleRect().Size * vp.Scaling3DScale / 2; var q = new Vector2I(Math.Max(16, (int)MathF.Ceiling(s.X)), Math.Max(16, (int)MathF.Ceiling(s.Y))); if (small.Size != q) small.Size = q;
		smallCam.GlobalTransform = cam.GlobalTransform; smallCam.Fov = cam.Fov; smallCam.Near = cam.Near; smallCam.Far = cam.Far; smallCam.KeepAspect = cam.KeepAspect; smallVol.GlobalTransform = vol.GlobalTransform;
	}
	sealed partial class Follower : Node { public Action Do; public override void _Process(double delta) => Do(); }
	/// the sky's colours and the sun for the volumetric clouds (called every frame)
	public void SetSky(Sky3D sky)
	{
		if (vmat == null || !Volumetric) return; var (sun, _, _) = sky.SunState();
		Set("sun_dir", sun.Y > -0.05f ? sun : new Vector3(sun.X, 0.05f, sun.Z));
		var sc = sky.Sun != null ? sky.Sun.LightColor * Math.Clamp(sky.Sun.LightEnergy, 0, 1.6f) : new Color(1, 1, 1);
		Set("sun_col", new Vector3(sc.R, sc.G, sc.B));
		var z = sky.Zenith.SrgbToLinear(); var h = sky.Horizon.SrgbToLinear(); var f = sky.FogColour.SrgbToLinear();
		Set("sky_top", new Vector3(z.R, z.G, z.B)); Set("sky_low", new Vector3(h.R, h.G, h.B)); Set("fog_col", new Vector3(f.R, f.G, f.B));
		Set("night", sky.Night);
	}
	/// shadows from the weather map: 16 km round the camera, worked out on a worker twice a second
	void VolShadows(Vector3 cp)
	{
		if (shBusy) return; shBusy = true; const int N = 512; float span = 16000, x0 = cp.X - span / 2, z0 = cp.Z - span / 2, px = span / N;
		var sd = SunDir().Normalized(); float up = Math.Max(sd.Y, 0.12f), lift = Base + Thick * 0.3f - cp.Y + Math.Min(cp.Y, 400); float ox = sd.X / up * lift, oz = sd.Z / up * lift;
		float strength = ShadowStrength * 1.3f * Mathf.SmoothStep(0.02f, 0.25f, sd.Y);
		var S = realNow ? Shape.Now() : null; if (S != null) { lift = Base + 300 - cp.Y + Math.Min(cp.Y, 400); ox = sd.X / up * lift; oz = sd.Z / up * lift; }
		Jobs.Run(() =>
		{
			var bytes = shBytes ??= new byte[N * N];   // (one job at a time)
			if (S != null) { for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) bytes[j * N + i] = (byte)(S.Shade(x0 + (i + 0.5f) * px + ox, z0 + (j + 0.5f) * px + oz) * 255); return bytes; }
			for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float f = Field(x0 + (i + 0.5f) * px + ox, z0 + (j + 0.5f) * px + oz); bytes[j * N + i] = (byte)(Math.Min(1, f * 1.6f) * 255); }
			return bytes;
		}, bytes =>
		{
			shBusy = false;
			if (shImg == null || shImg.GetWidth() != N) { shImg = Image.CreateFromData(N, N, false, Image.Format.L8, bytes); shTex = ImageTexture.CreateFromImage(shImg); }
			else { shImg.SetData(N, N, false, Image.Format.L8, bytes); shTex.Update(shImg); }
			RenderingServer.GlobalShaderParameterSet("cloud_shadow", shTex);
			RenderingServer.GlobalShaderParameterSet("cloud_map", new Vector4(x0, z0, span, strength));
		});
	}

	public void Build(float worldSize, float baseHeight, int seed)
	{
		W = worldSize; Base = baseHeight; BuildVolumetric(seed);
		var m = Models.Get("cloud"); if (m == null) return;
		var rng = new Rng(seed * 7L + 3);
		float span = W + 2 * margin;
		int n = Math.Clamp((int)(span * span / 0.3e6f), 60, 900);   // at full coverage about three per km²
		clouds = new Cloud[n];
		for (int i = 0; i < n; i++)
		{
			float len = 10f + (float)rng.Next() * (float)rng.Next() * 22f;   // 100–320 m long, most of them smaller
			clouds[i] = new Cloud
			{
				P = new Vector3(-margin + (float)rng.Next() * span, Base + (float)rng.Next() * 260f, -margin + (float)rng.Next() * span),
				Yaw = (float)rng.Next() * 6.283f, Len = len, Wide = len * (0.75f + (float)rng.Next() * 0.5f), Tall = len * (0.6f + (float)rng.Next() * 0.5f),
				Order = (float)rng.Next(),
			};
		}
		near?.QueueFree(); far?.QueueFree();
		near = Batch(m.Lods[Math.Min(1, m.Lods.Length - 1)], n); far = Batch(m.Lods[Math.Min(2, m.Lods.Length - 1)], n);
	}

	MultiMeshInstance3D Batch(Mesh mesh, int n)
	{
		var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = n, VisibleInstanceCount = 0 };
		var mi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		mi.CustomAabb = new Aabb(new Vector3(-1e5f, -1e4f, -1e5f), new Vector3(2e5f, 2e4f, 2e5f));
		AddChild(Detail.Whole(mi)); return mi;   // (puffs all over the sky)
	}

	float[] bn = Array.Empty<float>(), bf = Array.Empty<float>();
	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Clouds");
		if (clouds == null) return;
		var cam = GetViewport().GetCamera3D(); if (cam == null) return;
		var cp = (cam.GlobalPosition + Origin.Shift); float dt = (float)delta, span = W + 2 * margin;
		if (Sky is { } tw) { if (lastT >= 0 && Math.Abs(tw.T - lastT) < 60) drift += Wind * (float)(tw.T - lastT); lastT = tw.T; } else { drift += Wind * dt; lastT = -1; }   // (weather that travels and its clouds go together, at the game's speed)
		if (vol != null) vol.Visible = Volumetric;
		if (Volumetric && vol != null)
		{
			near.Visible = false; far.Visible = false;
			float y0 = Math.Min(cp.Y, Base) - 60, y1 = Math.Max(cp.Y, Base + (realNow ? CloudShape.Most : Thick)) + 60; if (realNow && Low) y0 = Math.Min(y0, SeaY - 60); SetKind(Realistic); if (realNow) StepReal(dt);
			vol.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(Wide, y1 - y0, Wide)), new Vector3(cp.X, (y0 + y1) / 2, cp.Z));
			Set("offs", realNow ? -drift : drift); Set("coverage", realNow ? Shape.Coverage : Coverage); Set("steps", Steps);
			Set("map_fade", Flying() ? 1f : 0.45f);
			if ((shT -= delta) <= 0) { shT = 0.5; VolShadows(cp); }
			return;
		}
		near.Visible = true; far.Visible = true;
		int n = clouds.Length;
		if (bn.Length != n * 20) { bn = new float[n * 20]; bf = new float[n * 20]; }
		int kn = 0, kf = 0;
		for (int i = 0; i < n; i++)
		{
			ref var c = ref clouds[i];
			c.P.X += Wind.X * dt; c.P.Z += Wind.Y * dt;
			if (c.P.X > W + margin) c.P.X -= span; else if (c.P.X < -margin) c.P.X += span;
			if (c.P.Z > W + margin) c.P.Z -= span; else if (c.P.Z < -margin) c.P.Z += span;
			if (c.Order > Coverage) continue;
			float d = new Vector2(c.P.X - cp.X, c.P.Z - cp.Z).Length();
			var b = new Basis(Vector3.Up, c.Yaw).Scaled(new Vector3(c.Len, c.Tall, c.Wide));
			// grow in as the coverage passes this cloud (no popping when the weather changes)
			b = b.Scaled(Vector3.One * Mathf.Clamp((Coverage - c.Order) * 12f, 0.05f, 1f));
			var arr = d < 2500f ? bn : bf; int k = (d < 2500f ? kn++ : kf++) * 20;
			arr[k] = b.X.X; arr[k + 1] = b.Y.X; arr[k + 2] = b.Z.X; arr[k + 3] = c.P.X;
			arr[k + 4] = b.X.Y; arr[k + 5] = b.Y.Y; arr[k + 6] = b.Z.Y; arr[k + 7] = c.P.Y;
			arr[k + 8] = b.X.Z; arr[k + 9] = b.Y.Z; arr[k + 10] = b.Z.Z; arr[k + 11] = c.P.Z;
			arr[k + 12] = 1; arr[k + 13] = 1; arr[k + 14] = 1; arr[k + 15] = 1;
			arr[k + 16] = c.Order; arr[k + 17] = 0; arr[k + 18] = 0; arr[k + 19] = 0;
		}
		if ((shT -= delta) <= 0) { shT = 0.5; ShadowMap(); }
		near.Multimesh.Buffer = bn; near.Multimesh.VisibleInstanceCount = kn;
		far.Multimesh.Buffer = bf; far.Multimesh.VisibleInstanceCount = kf;
	}
}
