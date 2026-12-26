using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The look under water (plan step SUB1), for any camera that is below the waves. It draws less, not more: the view ends where the haze closes, so the
// far plane comes in to there and land, plants, villages, grass, clouds and sky are switched off. Added: colour and light by depth, the waves
// from below and the light patterns on the ground (one branch each in the water's and the ground's shader), sun beams, specks and bubbles, a lamp in
// the dark, and what grows on the sea floor within 80 m, scattered on a worker. Runs after everything else in a frame (ProcessPriority).
public partial class UnderView : Node3D
{
	Main main; GameWorld W; readonly List<(Node3D n, bool was)> hidden = new(); bool shadow0;
	public bool On { get; private set; }
	public float Depth { get; private set; }   // of the camera, m
	public float Sees { get; private set; }    // how far
	public float Lit;   // (how far you see where the water itself is lit: near the ferry with its lamps, render/DiveView.Ferry.cs)
	public float Far; public Color HazeColor;    // (Far: the eye reaches at least this far while something great is about, render/MonsterView.Big.cs)
	public int Plants { get; private set; }
	public bool AtOnce;   // no waiting for lamp and plants (pictures, tests)
	SpotLight3D lamp; OmniLight3D glow; MultiMeshInstance3D beams, motes; MeshInstance3D dome; ShaderMaterial domeMat, beamMat, moteMat, plantMat; AudioEffectLowPassFilter muffle; float lampK;

	public void Init(Main m, GameWorld w)
	{
		main = m; W = w; ProcessPriority = 100; Visible = false; var fx = GD.Load<Shader>("res://shaders/under_fx.gdshader");
		beamMat = new ShaderMaterial { Shader = fx }; beamMat.SetShaderParameter("beams", true); moteMat = new ShaderMaterial { Shader = fx }; plantMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/under.gdshader") };
		var rnd = new Random(5); float R() => (float)rnd.NextDouble();
		MultiMeshInstance3D Many(int n, Material mat, Func<int, Color> data)
		{
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = n };
			for (int i = 0; i < n; i++) { mm.SetInstanceTransform(i, Transform3D.Identity); mm.SetInstanceCustomData(i, data(i)); }
			var mi = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-1e6f, -1e4f, -1e6f), new Vector3(2e6f, 2e4f, 2e6f)) }; AddChild(mi); return mi;   // (placed by their shader)
		}
		beams = Many(12, beamMat, i => new Color((i % 4 + 0.2f + 0.6f * R()) / 4, (i / 4 + 0.2f + 0.6f * R()) / 3, R(), 0)); motes = Many(460, moteMat, i => new Color(R(), R(), R(), i < 60 ? 1 : 0));
		domeMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/under_dome.gdshader") }; dome = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 24, Rings = 12 }, MaterialOverride = domeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(dome);
		lamp = new SpotLight3D { SpotRange = 55, SpotAngle = 40, SpotAngleAttenuation = 0.7f, SpotAttenuation = 0.8f, LightColor = new Color(1f, 0.9f, 0.7f), LightSpecular = 0.2f, ShadowEnabled = false }; AddChild(lamp);
		glow = new OmniLight3D { OmniRange = 16, LightColor = new Color(0.75f, 0.9f, 1f), LightSpecular = 0, ShadowEnabled = false }; AddChild(glow);
		var meshes = SeaPlants.Make(); for (int k = 0; k < SeaPlants.Kinds; k++) { var mi = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = meshes[k] }, MaterialOverride = plantMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); grown.Add(mi); }
	}

	// ---- how it looks at a depth. Colours as on the screen
	/// the light that is left (1 at the surface)
	public static float Light(float d) => MathF.Exp(-Math.Max(0, d) / 36);
	public static float See(float d) => d < 40 ? 78 - d * 0.35f : d < 90 ? 64 - (d - 40) * 0.36f : Math.Max(40, 46 - (d - 90) * 0.06f);
	static Color Haze(float d, float day)
	{
		(float d, Color c)[] S = { (0, new(0.20f, 0.60f, 0.66f)), (15, new(0.11f, 0.47f, 0.58f)), (40, new(0.05f, 0.29f, 0.44f)), (75, new(0.03f, 0.16f, 0.29f)), (130, new(0.02f, 0.075f, 0.15f)), (220, new(0.012f, 0.03f, 0.065f)) };
		var c = S[^1].c; for (int i = 1; i < S.Length; i++) if (d < S[i].d) { c = S[i - 1].c.Lerp(S[i].c, Math.Max(0, d - S[i - 1].d) / (S[i].d - S[i - 1].d)); break; }
		var night = new Color(0.012f, 0.045f, 0.09f); return night.Lerp(c, 0.12f + 0.88f * day);
	}

	void Switch(bool on)
	{
		On = on; Visible = on; var sky = main.Sky; var env = sky.Env.Environment;
		if (on)
		{
			foreach (var n in new Node3D[] { main.Props, W.VillagesView, W.StationsView, W.SignalsView, W.CrossingsView, W.TrainsView, W.PeopleView, W.WeatherView, W.Grass, W.WildView, W.AirView, W.FarmView, W.FireView, W.Clouds, W.Pays }) if (n != null) { hidden.Add((n, n.Visible)); n.Visible = false; }
			shadow0 = sky.Sun.ShadowEnabled; sky.Sun.ShadowEnabled = false; env.BackgroundMode = Godot.Environment.BGMode.Color; env.AmbientLightSource = Godot.Environment.AmbientSource.Color; at = new(1e9f, 0, 0);
			muffle ??= new AudioEffectLowPassFilter { CutoffHz = 900, Resonance = 0.4f }; AudioServer.AddBusEffect(0, muffle);
		}
		else
		{
			foreach (var (n, was) in hidden) if (IsInstanceValid(n)) n.Visible = was; hidden.Clear();
			sky.Sun.ShadowEnabled = shadow0; env.BackgroundMode = Godot.Environment.BGMode.Sky; env.AmbientLightSource = Godot.Environment.AmbientSource.Sky; main.Cam.Far = 20000; sky.Apply();   // (the weather sets the haze every frame)
			Unmuffle(); W.Water.SetUnder(false, default); W.Ground.SetUnder(0);
		}
	}
	void Unmuffle() { for (int i = AudioServer.GetBusEffectCount(0) - 1; i >= 0; i--) if (AudioServer.GetBusEffect(0, i) == muffle) AudioServer.RemoveBusEffect(0, i); }
	public override void _ExitTree() { if (On) { Unmuffle(); if (IsInstanceValid(main?.Sky)) main.Sky.Sun.ShadowEnabled = shadow0; if (IsInstanceValid(main?.Cam)) main.Cam.Far = 20000; } }

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Under"); if (W?.T?.Sea == null || W.Coast?.On != true) return; var cam = GetViewport()?.GetCamera3D(); if (cam == null) return; var c = cam.GlobalPosition + Origin.Shift;
		float level = W.Coast.Level; float d = c.Y > level + 15 ? -1 : (main.Cam.Sea?.Invoke(c.X, c.Z) ?? -1e9f) - c.Y; Depth = d;
		bool on = d > (On ? 0 : 0.1f); if (on != On) Switch(on); if (!on) return;
		var sky = main.Sky; var env = sky.Env.Environment; float storm = Math.Clamp(sky.Overcast * 0.35f + sky.Storm * 0.5f, 0, 0.8f), day = sky.DayF * (1 - 0.5f * storm), l = Light(d); d = Math.Max(0, d);
		Sees = Math.Max(See(d) * (1 - 0.3f * storm), Lit); var haze = Haze(d, day); env.BackgroundColor = haze; env.FogLightColor = haze; env.FogDepthBegin = 0; env.FogDepthEnd = Sees; env.FogDepthCurve = 0.75f; cam.Far = Math.Max(Sees * 1.2f + 6, Far); HazeColor = haze.SrgbToLinear();
		env.AmbientLightColor = new Color(0.45f, 0.80f, 0.90f); env.AmbientLightEnergy = 0.10f + 0.85f * l * (0.08f + 0.92f * day); env.AdjustmentBrightness = 1;
		sky.Sun.LightEnergy = sky.KeyEnergy * l * 1.1f;
		dome.GlobalTransform = new Transform3D(Basis.FromScale(Vector3.One * Math.Max(Sees * 1.12f, Far * 0.96f)), cam.GlobalPosition); domeMat.SetShaderParameter("haze", haze);
		// the lamp comes on by itself where it gets dark
		bool boat = W.Sub?.On == true; float want = boat ? W.Sub.Lights ? 1 : 0 : Math.Clamp((0.42f - l * (0.1f + 0.9f * day)) / 0.25f, 0, 1); lampK += (want - lampK) * Math.Min(1, (float)delta * 2); if (AtOnce) lampK = want; var b = cam.GlobalBasis;
		lamp.Visible = glow.Visible = lampK > 0.01f; lamp.GlobalTransform = new Transform3D(b.Rotated(b.X.Normalized(), -0.06f), cam.GlobalPosition - b.Y * 0.8f); if (boat) lamp.GlobalTransform = W.SubView.Lamp(); { bool big = boat && W.Sub.BigLamps; lamp.LightEnergy = (big ? 9 : 5.5f) * lampK; lamp.SpotRange = big ? 82 : 55; lamp.SpotAngle = big ? 46 : 40; } glow.GlobalPosition = boat ? W.Sub.Pos + W.Sub.Frame * new Vector3(2, 3.5f, 0) - Origin.Shift : cam.GlobalPosition - b.Z * 3; glow.LightEnergy = 0.7f * lampK;
		W.Water.SetUnder(true, haze); W.Ground.SetUnder(0.01f + day * (1 - storm) * Math.Clamp(1.2f - d / 45, 0, 1));
		var (sun, _, _) = sky.SunState(); float bk = day * (1 - storm) * Math.Clamp(1 - (d - 4) / 40, 0, 1) * Math.Clamp(sun.Y * 4, 0, 1); beams.Visible = bk > 0.01f;
		beamMat.SetShaderParameter("strength", bk); beamMat.SetShaderParameter("level", level); beamMat.SetShaderParameter("len", Math.Clamp(level - main.Cam.Bed(c.X, c.Z), 5, 42)); beamMat.SetShaderParameter("lean", new Vector2(-sun.X, -sun.Z) * 0.55f); moteMat.SetShaderParameter("strength", 0.25f + 0.75f * Math.Max(l * day, lampK * 0.8f)); moteMat.SetShaderParameter("level", level); plantMat.SetShaderParameter("dark", 1 - l * (0.3f + 0.7f * day));
		Grow(c);
	}

	// ---- what grows and lies on the sea floor near the eye
	readonly List<MultiMeshInstance3D> grown = new(); Vector3 at; bool busy;
	public const float Reach = 80; const float Cell = 4;
	void Grow(Vector3 c)
	{
		if (busy || new Vector2(c.X - at.X, c.Z - at.Z).Length() < 8) return; busy = true; at = c; var T = W.T; int seed = W.P.seed;
		void Put(float[][] r) { busy = false; if (!IsInstanceValid(this)) return; Plants = 0; for (int k = 0; k < r.Length; k++) { var mm = grown[k].Multimesh; int n = r[k].Length / 16; Plants += n; if (mm.InstanceCount != n) mm.InstanceCount = n; if (n > 0) RenderingServer.MultimeshSetBuffer(mm.GetRid(), r[k]); grown[k].CustomAabb = new Aabb(new Vector3(c.X - 90, -400, c.Z - 90), new Vector3(180, 800, 180)); } }
		if (AtOnce) Put(Scatter(T, seed, c.X, c.Z)); else Jobs.Run(() => Scatter(T, seed, c.X, c.Z), Put);
	}
	static float Hash(int x, int z, int k) { uint h = (uint)(x * 374761393 + z * 668265263 + k * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / (float)0x1000000; }
	static float Patch(float x, float z) { float v = 0, a = 0.6f; for (int o = 0; o < 2; o++) { int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z); float u = x - i, w = z - j; u = u * u * (3 - 2 * u); w = w * w * (3 - 2 * w); v += a * Mathf.Lerp(Mathf.Lerp(Hash(i, j, 9), Hash(i + 1, j, 9), u), Mathf.Lerp(Hash(i, j + 1, 9), Hash(i + 1, j + 1, 9), u), w); x *= 2.3f; z *= 2.3f; a *= 0.66f; } return v; }
	/// the same place always grows the same things
	public static float[][] Scatter(Terrain T, int seed, float cx, float cz)
	{
		var o = new List<float>[SeaPlants.Kinds]; for (int k = 0; k < o.Length; k++) o[k] = new(); float sea = T.Sea.Value;
		for (int j = (int)((cz - Reach) / Cell); j <= (int)((cz + Reach) / Cell); j++) for (int i = (int)((cx - Reach) / Cell); i <= (int)((cx + Reach) / Cell); i++)
			{
				float x = (i + Hash(i, j, seed)) * Cell, z = (j + Hash(i, j, seed + 1)) * Cell; if (x < 4 || z < 4 || x > T.W - 4 || z > T.W - 4 || (x - cx) * (x - cx) + (z - cz) * (z - cz) > Reach * Reach) continue;
				float y = T.SampleH(x, z), d = sea - y; if (d < 2.5f) continue; float gx = (T.SampleH(x + 2, z) - T.SampleH(x - 2, z)) / 4, gz = (T.SampleH(x, z + 2) - T.SampleH(x, z - 2)) / 4, steep = MathF.Sqrt(gx * gx + gz * gz);
				float p = Hash(i, j, seed + 2), s = Hash(i, j, seed + 3), rot = Hash(i, j, seed + 4) * MathF.Tau, garden = Patch(x / 34 + seed % 97, z / 34), reef = Patch(x / 26 - 11, z / 26 + seed % 89); int kind = -1; float size = 1;
				void Pick(int k, float share, float lo, float hi) { if (kind >= 0) return; if (p < share) { kind = k; size = lo + (hi - lo) * s; } else p = (p - share) / (1 - share); }
				Pick(SeaPlants.Rock, 0.05f + Math.Clamp(steep - 0.35f, 0, 0.6f) * 0.35f + (reef > 0.62f ? 0.12f : 0), 0.35f, reef > 0.62f || steep > 0.5f ? 2.6f : 1.3f);
				if (d < 26 && garden > 0.56f && steep < 0.8f) Pick(SeaPlants.Kelp, 0.5f, Math.Min(3.5f, d * 0.5f), Math.Min(13, d - 1.8f));
				if (d < 45 && reef > 0.55f) { Pick(SeaPlants.Coral, 0.2f, 0.7f, 1.7f); Pick(SeaPlants.Fan, 0.16f, 0.7f, 1.8f); Pick(SeaPlants.Brain, 0.12f, 0.4f, 1.2f); }
				if (d < 18) Pick(SeaPlants.Grass, garden > 0.4f ? 0.45f : 0.12f, 0.6f, 1.4f); else if (d < 60) Pick(SeaPlants.Grass, 0.05f, 0.5f, 0.9f);
				if (d > 35) { Pick(SeaPlants.Tube, 0.05f + (reef > 0.6f ? 0.12f : 0), 0.6f, 1.7f); if (d < 120) Pick(SeaPlants.Fan, 0.03f, 0.8f, 2f); }
				if (d > 80) Pick(SeaPlants.Lantern, 0.05f + (garden > 0.58f ? 0.16f : 0), 0.7f, 1.7f);
				if (kind < 0) continue; float c = MathF.Cos(rot), n = MathF.Sin(rot), wide = kind == SeaPlants.Kelp ? 1.1f + 0.6f * p : size, sink = kind == SeaPlants.Rock ? 0.25f * size + steep * 0.4f : 0.06f + steep * 0.2f;
				o[kind].AddRange(new[] { c * wide, 0, n * wide, x, 0, size, 0, y - sink, -n * wide, 0, c * wide, z, s, p, Hash(i, j, seed + 5), 0 });
			}
		return o.Select(q => q.ToArray()).ToArray();
	}
	/// triangles of what grows here now
	public int PlantTris => grown.Sum(g => g.Multimesh.InstanceCount * SeaPlants.Tris[grown.IndexOf(g)]);
}

// The things of the sea floor as small meshes, 1 high (kelp and the others are stretched by their instance). Vertex colour = colour, its alpha = how
// far it sways; UV.x = how much it glows in the dark.
public static class SeaPlants
{
	public const int Kelp = 0, Grass = 1, Coral = 2, Fan = 3, Brain = 4, Rock = 5, Tube = 6, Lantern = 7, Kinds = 8;
	public static readonly int[] Tris = new int[Kinds]; static ArrayMesh[] made;
	sealed class B
	{
		public readonly List<Vector3> V = new(), N = new(); public readonly List<Color> C = new(); public readonly List<Vector2> U = new(); public readonly List<int> I = new();
		public int P(Vector3 v, Vector3 n, Color c, float sway = 0, float glow = 0) { V.Add(v); N.Add(n.LengthSquared() > 1e-9f ? n.Normalized() : Vector3.Up); C.Add(new Color(c.R, c.G, c.B, sway)); U.Add(new Vector2(glow, 0)); return V.Count - 1; }
		public void Q(int a, int b, int c, int d) => I.AddRange(new[] { a, b, c, a, c, d });
		/// a round stalk along points with a radius each, closed with a dome
		public void Stalk(Vector3[] p, float[] r, int sides, Func<float, Color> col, Func<float, float> sway, Func<float, float> glow = null, bool open = false)
		{
			int o = V.Count, n = p.Length; for (int i = 0; i < n; i++)
			{
				var t = (p[Math.Min(i + 1, n - 1)] - p[Math.Max(i - 1, 0)]).Normalized(); var a = t.Cross(MathF.Abs(t.X) > 0.8f ? Vector3.Back : Vector3.Right).Normalized(); var b = t.Cross(a); float f = i / (n - 1f), up = i == n - 1 && !open ? 0.8f : 0.1f;
				for (int k = 0; k < sides; k++) { float w = k * Mathf.Tau / sides; var e = a * MathF.Cos(w) + b * MathF.Sin(w); P(p[i] + e * r[i], e + t * up, col(f), sway(p[i].Y), glow?.Invoke(f) ?? 0); }
			}
			for (int i = 0; i < n - 1; i++) for (int k = 0; k < sides; k++) { int k1 = (k + 1) % sides; Q(o + i * sides + k, o + i * sides + k1, o + (i + 1) * sides + k1, o + (i + 1) * sides + k); }
			if (open) return; var d = (p[^1] - p[^2]).Normalized(); int top = P(p[^1] + d * r[^1] * 0.7f, d, col(1), sway(p[^1].Y), glow?.Invoke(1) ?? 0); for (int k = 0; k < sides; k++) I.AddRange(new[] { o + (n - 1) * sides + k, o + (n - 1) * sides + (k + 1) % sides, top });
		}
		/// a ball of rings, pushed about by `shape`
		public void Ball(Vector3 at, Vector3 r, int rings, int sides, Func<Vector3, float> shape, Func<Vector3, Color> col, float sway = 0, float glow = 0)
		{
			int o = V.Count; Vector3 S(float a, float b) { var q = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); return at + q * r * shape(q); }
			for (int i = 0; i <= rings; i++) for (int k = 0; k <= sides; k++)
				{ float a = i * MathF.PI / rings, b = (k % sides) * MathF.Tau / sides; var q = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); float a2 = Math.Clamp(a, 0.05f, MathF.PI - 0.05f); var n = (S(a2, b + 0.05f) - S(a2, b - 0.05f)).Cross(S(a2 + 0.05f, b) - S(a2 - 0.05f, b)); if (n.Dot(q) < 0) n = -n; P(S(a, b), n, col(q), sway, glow); }
			for (int i = 0; i < rings; i++) for (int k = 0; k < sides; k++) { int a = o + i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1; if (i > 0) I.AddRange(new[] { a, b, c }); if (i < rings - 1) I.AddRange(new[] { b, d, c }); }
		}
		public ArrayMesh Mesh() { var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = C.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV] = U.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray(); var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); return m; }
	}
	public static ArrayMesh[] Make()
	{
		if (made != null) return made; var L = new B[Kinds]; for (int i = 0; i < Kinds; i++) L[i] = new B(); var rnd = new Random(11); float R() => (float)rnd.NextDouble(); Color C(float r, float g, float b) => new(r, g, b);
		// kelp: a thin stem with long, wavy leaves, 1 high (stretched to 3–13 m)
		{
			var b = L[Kelp]; Color lo = C(0.24f, 0.36f, 0.12f), hi = C(0.56f, 0.64f, 0.20f); int n = 7; b.Stalk(Enumerable.Range(0, n).Select(i => new Vector3(0, i / (n - 1f), 0)).ToArray(), Enumerable.Range(0, n).Select(_ => 0.045f).ToArray(), 3, f => lo.Lerp(hi, f), y => y);
			for (int i = 0; i < 20; i++)
			{
				float y = 0.06f + i * 0.047f, a = i * 2.4f, len = 0.75f + 0.45f * R(), up = 0.075f; var e = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var s = new Vector3(-e.Z, 0, e.X); int o = b.V.Count; const int m = 5;
				for (int k = 0; k <= m; k++) { float f = k / (float)m, w = 0.19f * MathF.Sin(MathF.PI * Math.Clamp(f * 0.9f + 0.08f, 0, 1)); var p = e * len * f + Vector3.Up * (y + up * MathF.Sin(f * 2.4f)) + s * 0.07f * MathF.Sin(f * 7 + i); var col = lo.Lerp(hi, 0.25f + 0.5f * y + 0.35f * f); b.P(p - s * w, Vector3.Up * 0.8f - s * 0.5f, col, y + 0.12f * f); b.P(p + s * w, Vector3.Up * 0.8f + s * 0.5f, col, y + 0.12f * f); }
				for (int k = 0; k < m; k++) b.Q(o + k * 2, o + k * 2 + 1, o + k * 2 + 3, o + k * 2 + 2);
			}
		}
		// sea grass: a tuft of bent blades
		for (int i = 0; i < 11; i++)
		{
			var b = L[Grass]; float a = i * 2.4f, r = 0.06f + 0.3f * R(), h = 0.6f + 0.5f * R(), bend = 0.15f + 0.3f * R(); var e = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var s = new Vector3(-e.Z, 0, e.X); int o = b.V.Count;
			for (int k = 0; k <= 3; k++) { float f = k / 3f, w = 0.05f * (1 - f * 0.85f); var p = e * (r + bend * f * f) + Vector3.Up * h * f; var col = C(0.13f, 0.38f, 0.20f).Lerp(C(0.45f, 0.72f, 0.32f), f); b.P(p - s * w, Vector3.Up + e * 0.3f, col, f * 0.35f); b.P(p + s * w, Vector3.Up + e * 0.3f, col, f * 0.35f); }
			for (int k = 0; k < 3; k++) b.Q(o + k * 2, o + k * 2 + 1, o + k * 2 + 3, o + k * 2 + 2);
		}
		// branching coral: round fingers, pale at the tips
		for (int i = 0; i < 9; i++)
		{
			float a = i * 2.4f, t = i == 0 ? 0.05f : 0.35f + 0.35f * R(), h = 0.62f + 0.4f * R(); var e = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var p = Enumerable.Range(0, 4).Select(k => { float f = k / 3f; return e * (0.08f + t * f * (1.15f - 0.45f * f)) + Vector3.Up * h * f * (0.6f + 0.4f * f); }).ToArray();
			L[Coral].Stalk(p, new[] { 0.1f, 0.085f, 0.075f, 0.06f }, 6, f => C(0.90f, 0.36f, 0.34f).Lerp(C(1f, 0.80f, 0.68f), f * f), _ => 0);
		}
		// a sea fan: a flat, round net of ribs
		{
			var b = L[Fan]; int o = b.P(new Vector3(0, 0, 0), Vector3.Back, C(0.42f, 0.16f, 0.42f)); const int m = 14; for (int ring = 1; ring <= 3; ring++) for (int k = 0; k <= m; k++) { float a = Mathf.Lerp(-1.25f, 1.25f, k / (float)m), r = ring / 3f * (0.92f + 0.10f * MathF.Sin(k * 2.7f)); b.P(new Vector3(MathF.Sin(a) * r * 0.85f, MathF.Cos(a) * r * 0.8f + 0.2f * r, 0.12f * MathF.Sin(a * 3 + ring) * r), new Vector3(0.35f * (k % 2 * 2 - 1), 0.2f, 1), C(0.55f, 0.22f, 0.52f).Lerp(C(0.94f, 0.58f, 0.76f), ring / 3f * (k % 2 == 0 ? 1 : 0.6f)), r * 0.22f); }
			for (int k = 0; k < m; k++) b.I.AddRange(new[] { o, o + 1 + k, o + 2 + k }); for (int ring = 0; ring < 2; ring++) for (int k = 0; k < m; k++) { int q = o + 1 + ring * (m + 1) + k; b.Q(q, q + m + 1, q + m + 2, q + 1); }
		}
		L[Brain].Ball(new Vector3(0, 0.25f, 0), new Vector3(0.62f, 0.55f, 0.62f), 9, 16, q => 1 + 0.035f * MathF.Sin(q.X * 17 + 3 * MathF.Sin(q.Z * 9)), q => C(0.80f, 0.66f, 0.30f).Lerp(C(0.95f, 0.88f, 0.52f), 0.5f + 0.5f * MathF.Sin(q.X * 17 + 3 * MathF.Sin(q.Z * 9))));
		L[Rock].Ball(new Vector3(0, 0.3f, 0), new Vector3(0.85f, 0.62f, 0.7f), 9, 14, q => 1 + 0.16f * MathF.Sin(q.X * 3.1f + 1) * MathF.Sin(q.Z * 3.7f) + 0.1f * MathF.Sin(q.Y * 5 + q.X * 4) + 0.05f * MathF.Sin(q.Z * 9 + q.X * 7), q => C(0.52f, 0.52f, 0.54f).Lerp(q.Y > 0.35f ? C(0.56f, 0.64f, 0.46f) : C(0.66f, 0.62f, 0.57f), 0.5f + 0.5f * MathF.Sin(q.X * 6 + q.Z * 5)));
		// tube sponges of the slope
		for (int i = 0; i < 5; i++) { float a = i * 1.3f, h = 0.45f + 0.55f * R(); var e = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (i == 0 ? 0.02f : 0.24f); L[Tube].Stalk(new[] { e * 0.7f, e + Vector3.Up * h * 0.4f, e * 1.25f + Vector3.Up * h, e * 1.27f + Vector3.Up * (h + 0.02f), e * 1.2f + Vector3.Up * h * 0.6f }, new[] { 0.07f, 0.1f, 0.13f, 0.1f, 0.06f }, 8, f => f > 0.7f ? C(0.30f, 0.12f, 0.24f) : C(0.52f, 0.30f, 0.62f).Lerp(C(0.98f, 0.70f, 0.42f), f / 0.7f), _ => 0, null, true); }
		// lantern weed of the deep: thin stalks with a softly glowing bulb
		for (int i = 0; i < 5; i++)
		{
			float a = i * 1.9f, h = 0.5f + 0.5f * R(), t = 0.12f + 0.25f * R(); var e = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var top = e * t * 1.5f + Vector3.Up * h; L[Lantern].Stalk(new[] { e * 0.05f, e * t * 0.6f + Vector3.Up * h * 0.55f, top }, new[] { 0.03f, 0.022f, 0.018f }, 4, f => C(0.16f, 0.30f, 0.34f), y => y * 0.3f, f => f * 0.15f);
			var gc = i % 3 == 0 ? C(1f, 0.72f, 0.42f) : i % 3 == 1 ? C(0.42f, 0.95f, 0.85f) : C(0.62f, 0.72f, 1f); L[Lantern].Ball(top + Vector3.Up * 0.05f, Vector3.One * (0.055f + 0.03f * R()), 5, 8, _ => 1, _ => gc, h * 0.3f, 1);
		}
		for (int i = 0; i < Kinds; i++) Tris[i] = L[i].I.Count / 3; return made = L.Select(b => b.Mesh()).ToArray();
	}
}
