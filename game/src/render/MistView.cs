using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Mist low over the land and the water (plan step 13L): at dawn in valleys and over lakes, fields and the sea, gone when the sun is up; after rain; a little at night; all day in misty
// weather. Its height follows the floor of the valleys (a map made on a worker), so a hilltop stands out above it. Settings → Picture: how much, and off.
public partial class MistView : Node3D
{
	public const int N = 256, Pad = 12, G = N + 2 * Pad; public const float Cell = 62.5f, Span = N * Cell;
	/// how much the player wants (0: none), how much there is now (0..1.3)
	public float Strength; public float Now { get; private set; } public float[] Map { get; private set; } public float X0 { get; private set; } public float Z0 { get; private set; } public float Top { get; private set; }
	public int Lights { get; private set; } public bool Shown => box.Visible;
	Main main; MeshInstance3D box; ShaderMaterial mat; ImageTexture tex; Vector2 from = new(1e9f, 0), drift; float evo; double lampT; bool busy; readonly List<Vector3> lamps = new(); readonly Dictionary<int, (int n, List<Vector3> at)> town = new();
	readonly Vector4[] sent = new Vector4[24];
	public void Init(Main m)
	{
		main = m; mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/mist.gdshader"), RenderPriority = 99 };   // after the water, before the clouds
		var n = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.05f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 3, Seed = 5 };
		mat.SetShaderParameter("noise_tex", new NoiseTexture3D { Width = 48, Height = 48, Depth = 48, Seamless = true, Noise = n });
		box = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * 200 }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(Vector3.One * -1e5f, Vector3.One * 2e5f), Visible = false }; AddChild(box);
	}
	static float Sm(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
	/// how much mist the hour and the weather bring, 0..1.3
	public static float Wanted(float hour, float mist, float rain, float wet, float wind, float low)
	{
		float dawn = Sm(3.5f, 5.5f, hour) * (1 - Sm(7.5f, 10, hour)), night = Math.Max(Sm(20, 23, hour), 1 - Sm(4, 5.5f, hour)) * 0.32f, damp = 0.7f + 0.3f * Math.Min(1, wet + low * 1.5f);
		return Math.Max(Math.Max(dawn * damp, night * damp), wet * 0.5f * (1 - Math.Min(1, rain * 1.5f))) * (1 - 0.6f * Math.Min(1, wind * 0.8f)) * (1 - 0.7f * Math.Min(1, rain)) + mist * 1.1f;
	}
	/// per place how thick (0..1) and up to which height above the sea; ground above the sea, water below 0
	public static float[] Make(float x0, float z0, Func<float, float, float> height, Func<float, float, float> woods, out float top)
	{
		var h = new float[G * G]; for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) h[j * G + i] = Math.Max(-1, height(x0 + (i - Pad + 0.5f) * Cell, z0 + (j - Pad + 0.5f) * Cell));
		var fl = Pass(Pass(h, 4, true), 4, false); var wide = Pass(Pass(h, 9, false), 9, false); var m = new float[N * N * 2]; top = 0;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
		{
			int k = (j + Pad) * G + i + Pad; float g = h[k], f = fl[k], hollow = Sm(3, 32, wide[k] - f), hill = Sm(3, 30, f - wide[k]), w = g < 0 ? 0.75f : 0.45f + 0.15f * woods(x0 + (i + 0.5f) * Cell, z0 + (j + 0.5f) * Cell);
			float a = Math.Min(1, w + 0.55f * hollow) * (1 - hill) * (1 - Sm(250, 600, f)), e = Math.Min(Math.Min(i, N - 1 - i), Math.Min(j, N - 1 - j)) / 16f, t = Math.Max(f, 0) + 9 + 17 * hollow; a *= Sm(0, 1, e);
			m[(j * N + i) * 2] = a; m[(j * N + i) * 2 + 1] = t; if (a > 0.02f) top = Math.Max(top, t);
		}
		return m;
	}
	static float[] Pass(float[] f, int r, bool least)
	{
		var a = new float[f.Length]; var b = new float[f.Length];
		void Line(float[] s, float[] d, int at, int step) { for (int i = 0; i < G; i++) { float v = least ? 1e9f : 0; for (int q = -r; q <= r; q++) { float x = s[at + Math.Clamp(i + q, 0, G - 1) * step]; v = least ? Math.Min(v, x) : v + x; } d[at + i * step] = least ? v : v / (2 * r + 1); } }
		for (int j = 0; j < G; j++) Line(f, a, j * G, 1); for (int i = 0; i < G; i++) Line(a, b, i, G); return b;
	}
	/// at once as much as the hour and the weather ask (pictures, tests)
	public void Settle() => Now = Target();
	float Target()
	{
		var w = main.World.Weather; if (Strength <= 0.01f || w == null) return 0; var e = w.Eff(); return Wanted(main.Clock.ShownTime, w.Cur.Mist, e.rain, w.Wet, e.wind, w.Cur.Low) * Strength;
	}
	public void Again() => from = new(1e9f, 0);
	public override void _Process(double delta)
	{
		float dt = (float)delta, want = Target(); Now += (want - Now) * (1 - MathF.Exp(-dt * 0.6f)); if (want == 0 && Now < 0.004f) Now = 0;
		var W = main.World; var cam = GetViewport().GetCamera3D(); bool on = Now > 0.004f && cam != null && !(W.UnderView?.On == true) && main.Builder?.Active != true; if (!on) { box.Visible = false; return; }
		var c = cam.GlobalPosition + Origin.Shift; Look(c); if (Map == null) return; box.Visible = true; box.GlobalPosition = cam.GlobalPosition;
		var wind = W.Clouds?.Wind ?? new Vector2(3, 0); float gone = main.Clock.Speed > 0 ? dt * Math.Min(4, (float)main.Clock.Speed) : 0; drift += wind * gone * 0.35f; evo += gone * 1.5f;
		mat.SetShaderParameter("amount", Now); mat.SetShaderParameter("drift", drift); mat.SetShaderParameter("evo", evo); mat.SetShaderParameter("near_at", main.Cam.Target); mat.SetShaderParameter("near_r", Math.Clamp(main.Cam.Dist * 1.3f, 60, 400));
		var sky = main.Sky; var (sun, _, _) = sky.SunState(); mat.SetShaderParameter("sun_dir", sun.Y > 0.02f ? sun : new Vector3(sun.X, 0.02f, sun.Z)); var sc = sky.Sun != null ? sky.Sun.LightColor * Math.Clamp(sky.Sun.LightEnergy, 0, 1.6f) : Colors.White;
		mat.SetShaderParameter("sun_col", new Vector3(sc.R, sc.G, sc.B)); var f = sky.FogColour.SrgbToLinear(); mat.SetShaderParameter("air", new Vector3(f.R, f.G, f.B)); mat.SetShaderParameter("night", sky.Night); Lamps(dt);
	}
	void Look(Vector3 c)
	{
		const float snap = 2000; float x0 = MathF.Round(c.X / snap) * snap - Span / 2, z0 = MathF.Round(c.Z / snap) * snap - Span / 2; if (busy || from == new Vector2(x0, z0)) return; busy = true; from = new Vector2(x0, z0);
		var T = main.World.T; float sea = T.Sea ?? 0, size = T.W; var data = T.Data; float H(float x, float z) => x < 0 || z < 0 || x > size || z > size ? -1 : T.SampleH(x, z) - sea;
		float Woods(float x, float z) { if (data == null) return 0; int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1), k = (j * T.N + i) * 4 + 3; return k < data.Length ? data[k] / 255f : 0; }
		Jobs.Run(() => { var m = Make(x0, z0, H, Woods, out float top); var by = new byte[m.Length * 4]; Buffer.BlockCopy(m, 0, by, 0, by.Length); return (m, top, by); }, q =>
		{
			busy = false; if (!IsInstanceValid(this)) return; var im = Image.CreateFromData(N, N, false, Image.Format.Rgf, q.by); im.Convert(Image.Format.Rgh); if (tex == null) { tex = ImageTexture.CreateFromImage(im); mat.SetShaderParameter("mist_map", tex); } else tex.Update(im);
			Map = q.m; X0 = x0; Z0 = z0; Top = q.top; mat.SetShaderParameter("map_at", new Vector4(x0, z0, Span, q.top)); mat.SetShaderParameter("sea_y", sea);
		});
	}
	// the lamps nearest to where the player looks: villages, stations (looked up twice a second), the lighthouses and the trains
	void Lamps(float dt)
	{
		var W = main.World; Lights = 0; if (main.Sky.Night < 0.05f) { mat.SetShaderParameter("lights", 0); return; } var to = main.Cam.Target;
		if ((lampT -= dt) <= 0)
		{
			lampT = 0.5; lamps.Clear(); var all = new List<Vector3>();
			foreach (var v in W.Villages.List) if (new Vector2(v.X - to.X, v.Z - to.Z).Length() < 1500) { if (!town.TryGetValue(v.Id, out var q) || q.n != v.Houses.Count) town[v.Id] = q = (v.Houses.Count, W.Villages.Lamps(v).Select(l => new Vector3(l.X, W.T.SampleH(l.X, l.Z) + 4, l.Z)).ToList()); all.AddRange(q.at); }
			foreach (var s in W.Net.Stations) if (W.Net.SegById(s.Seg) is { } g) { var p = TrackGeo.Point(g, s.T); all.Add(new Vector3(p.x, W.T.SampleH(p.x, p.z) + 5, p.z)); }
			lamps.AddRange(all.OrderBy(l => l.DistanceSquaredTo(to)).Take(14));
		}
		void Put(Vector3 p, float k) { if (Lights < sent.Length) { p -= Origin.Shift; sent[Lights++] = new Vector4(p.X, p.Y, p.Z, k); } }
		if (W.Coast is { } co) foreach (var l in co.L.OrderBy(l => new Vector2(l.X - to.X, l.Z - to.Z).LengthSquared()).Take(2)) Put(new Vector3(l.X, l.Y + CoastView.Lamp, l.Z), 5);
		foreach (var t in W.Trains.List.Where(t => t.Pose?.Length > 0).OrderBy(t => t.Pose[0].Origin.DistanceSquaredTo(to)).Take(6)) { var q = t.Pose[0]; float s = t.Rev < 0 ? -1 : 1; Put(q.Origin + Vector3.Up * 2.6f + q.Basis.Z.Normalized() * Front(t, q), 1.6f); }
		foreach (var l in lamps) Put(l, 0.8f); mat.SetShaderParameter("lamp", sent); mat.SetShaderParameter("lights", Lights);
	}
	static float Front(Train t, Transform3D q) => t.Pose.Length > 1 && (t.Pose[1].Origin - q.Origin).Dot(q.Basis.Z) > 0 ? -6 : 6;
}
