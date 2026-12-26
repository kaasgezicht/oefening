using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws and sounds what lives in the deep (world/Monsters.cs): the giant squid near the submarine, about 22 m with its arms, made here as one mesh that its shader
// bends (shaders/squid.gdshader): no skeleton. Its ink, a knock on the hull, a low song far off, and a soft plop when it lets go. Nothing sudden, nothing loud.
public partial class MonsterView : Node3D
{
	Main main; Monsters M; MeshInstance3D body; ShaderMaterial mat; MultiMeshInstance3D ink; AudioStreamPlayer one, far; AudioStreamWav knock, song, plop, buzz; int knocks, moans, frees, zaps, inks; float clock, inkT = 99, swim; Vector3 inkAt; readonly List<(Vector3 d, float s)> puffs = new();
	public bool Shown => body?.Visible == true; public int Tris; public int Sounds; public bool Ink => ink?.Visible == true;
	public void Init(Main m, Monsters mo) { main = m; M = mo; }

	ArrayMesh squid; int squidTris;
	ArrayMesh SquidMesh => squid ??= Squid(out squidTris);
	public static ArrayMesh Squid(out int tris)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat); int n = 0, t = 0;
		void V(Vector3 p, Vector3 nn, Color cu, float k = 0) { st.SetNormal(nn.Normalized()); st.SetColor(new Color(k / 16, 0, 0)); st.SetCustom(0, cu); st.AddVertex(p); n++; }
		void Grid(int rows, int cols, int from) { for (int i = 0; i + 1 < rows; i++) for (int j = 0; j + 1 < cols; j++) { int a = from + i * cols + j, b = a + cols; foreach (int q in new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(q); t += 2; } }
		// mantle, neck and head: one skin, turned round x
		float[] X = { -10.2f, -10.05f, -9.6f, -8.8f, -7.6f, -6.2f, -4.8f, -3.5f, -2.5f, -1.8f, -1.45f, -1.38f, -1.3f, -0.9f, -0.35f, 0.2f, 0.65f, 0.95f, 1.1f }, Rr = { 0, 0.16f, 0.40f, 0.78f, 1.20f, 1.52f, 1.68f, 1.72f, 1.64f, 1.50f, 1.40f, 1.25f, 1.02f, 1.02f, 1.12f, 1.10f, 0.95f, 0.62f, 0 };
		var P = new List<Vector2>(); for (int i = 0; i + 1 < X.Length; i++) for (int k = 0; k < 2; k++) { float u = k / 2f; int a = Math.Max(0, i - 1), d = Math.Min(X.Length - 1, i + 2); float C(float[] f) => 0.5f * (2 * f[i] + (f[i + 1] - f[a]) * u + (2 * f[a] - 5 * f[i] + 4 * f[i + 1] - f[d]) * u * u + (3 * f[i] - f[a] - 3 * f[i + 1] + f[d]) * u * u * u); P.Add(new Vector2(C(X), Math.Max(0, C(Rr)))); } P.Add(new Vector2(X[^1], 0));
		const int N = 28; int s0 = n; for (int i = 0; i < P.Count; i++) { var d = P[Math.Min(P.Count - 1, i + 1)] - P[Math.Max(0, i - 1)]; for (int j = 0; j <= N; j++) { float a = j * MathF.Tau / N, y = MathF.Cos(a), z = MathF.Sin(a); V(new Vector3(P[i].X, y * P[i].Y, z * P[i].Y), new Vector3(-d.Y, y * d.X, z * d.X), new Color(0, 0, 0, 0)); } } Grid(P.Count, N + 1, s0);
		// two round fins at the back of the mantle, both sides of each
		foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { 1, -1 })
			{
				s0 = n; const int A = 15, B = 7; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float u = i / (A - 1f), w = j / (B - 1f), x = -10.0f + 5.6f * u, r0 = 0.75f * MathF.Sin(MathF.PI * Math.Min(u * 0.62f + 0.04f, 0.5f)) * 1.6f, o = 2.75f * MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(u * 0.94f + 0.03f, 0, 1)), 0.8f); float th = 0.10f * (1 - w * w); V(new Vector3(x - 0.5f * w * w, f * th, e * (r0 * 0.8f + o * w)), new Vector3(0, f, e * 0.25f * w), new Color(0, 0, 0, 4)); }
				for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in e * f > 0 ? new[] { a, a + 1, b, a + 1, b + 1, b } : new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(q); t += 2; }
			}
		// the eyes
		foreach (int e in new[] { -1, 1 }) { s0 = n; const int A = 13, B = 21; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float a = i * MathF.PI / (A - 1), b = j * MathF.Tau / (B - 1); var d = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); V(new Vector3(-0.15f, 0.30f, e * 0.92f) + d * new Vector3(0.80f, 0.80f, 0.66f), d, new Color(0, 0, 0, 3)); } for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(q); t += 2; } }
		// eight arms and the two long ones with their clubs
		for (int k = 0; k < 10; k++)
		{
			bool lng = k >= 8; float ang = lng ? (k == 8 ? 0.35f : MathF.PI - 0.35f) : (k + 0.5f) * MathF.Tau / 8, len = lng ? 15.5f : 10.5f + (k % 3) * 0.6f; int A = lng ? 44 : 34, B = 9; s0 = n;
			for (int i = 0; i < A; i++) { float u = i / (A - 1f), club = lng ? MathF.Exp(-MathF.Pow((u - 0.91f) / 0.06f, 2)) : 0, r = (lng ? 0.17f - 0.05f * u + 0.24f * club : 0.40f * MathF.Pow(1 - u, 0.8f) + 0.05f) * (i == A - 1 ? 0.05f : u > 0.97f ? 0.6f : 1); for (int j = 0; j < B; j++) { float a = j * MathF.Tau / (B - 1), cy = MathF.Cos(a), cz = MathF.Sin(a); V(new Vector3(0, cy * r, cz * r), new Vector3(0, cy, cz), new Color(u, ang, len, lng ? 2 : 1), k); } } 
			for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(q); t += 2; }
		}
		tris = t; return st.Commit();
	}

	void Build()
	{
		mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/squid.gdshader") }; body = new MeshInstance3D { Mesh = SquidMesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-13, -9, -9), new Vector3(32, 18, 18)) }; AddChild(body);
		Tris = squidTris; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2) }, InstanceCount = 16 }; ink = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ink.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-20, -20, -20), new Vector3(40, 40, 40)), Visible = false }; AddChild(ink);
		var rnd = new Random(3); float R() => (float)rnd.NextDouble() * 2 - 1; for (int i = 0; i < 16; i++) puffs.Add((new Vector3(R(), R() * 0.7f, R()), 0.7f + 0.3f * R()));
		static float Sin(float f, float t) => MathF.Sin(2 * MathF.PI * f * t); one = new AudioStreamPlayer { Bus = Sfx.Bus }; far = new AudioStreamPlayer { Bus = Sfx.Bus }; AddChild(one); AddChild(far);
		knock = Sfx.Make(1.3f, (t, r) => { float H(float u) => u < 0 ? 0 : MathF.Min(1, u * 90) * MathF.Exp(-u * 11) * (Sin(92 - 20 * Math.Min(u, 0.3f), u) + 0.35f * Sin(181, u)); return 0.5f * (H(t) + 0.8f * H(t - 0.34f) + (t > 0.9f ? 0 : 0)) * MathF.Min(1, (1.3f - t) * 5); }, 0.6f);
		song = Sfx.Make(4.2f, (t, r) => { float f = 118 + 34 * MathF.Sin(t * 1.3f) + 3 * MathF.Sin(t * 27); songPh += f / 22050f; return 0.30f * MathF.Min(1, t * 1.2f) * MathF.Min(1, (4.2f - t) * 0.8f) * (Sin(songPh, 1) + 0.3f * Sin(songPh * 2, 1) + 0.12f * Sin(songPh * 3, 1)); }, 0.7f);
		plop = Sfx.Make(0.6f, (t, r) => 0.5f * MathF.Min(1, t * 80) * MathF.Exp(-t * 9) * Sin(150 + 260 * t, t), 0.7f); buzz = Sfx.Make(0.8f, (t, r) => 0.30f * MathF.Min(1, t * 20) * MathF.Min(1, (0.8f - t) * 4) * (Sin(100, t) + 0.6f * Sin(200, t) + 0.4f * Sin(300, t)) * (0.6f + 0.4f * Sin(17, t)), 0.5f);
	}
	float songPh;
	void Say(AudioStreamPlayer p, AudioStream s, float db, float pitch = 1) { Sounds++; if (!Settings.D.SoundFx) return; p.Stream = s; p.VolumeDb = db; p.PitchScale = pitch; p.Play(); }

	public override void _Process(double delta)
	{
		if (M == null) return; Friends(delta); Great(delta); var m = M.Near; var S = M.S; bool on = S?.On == true && m != null; if (!on && inkT > 9) { if (body != null) body.Visible = ink.Visible = false; return; }
		using var __prof = Prof.S("Monsters"); if (body == null) Build(); float dt = main.Clock.Speed > 0 && main.InGame ? (float)Math.Min(delta, 0.05) : 0; bool under = main.World.UnderView?.On == true, soft = Settings.D.Fright == 0;
		if (M.Knocks != knocks) { if (M.Knocks > knocks) Say(one, knock, soft ? -17 : -11, 0.94f + 0.12f * (M.Knocks % 3) / 2); knocks = M.Knocks; } if (M.Moans != moans) { if (M.Moans > moans) Say(far, song, soft ? -20 : -14); moans = M.Moans; }
		if (M.Zaps != zaps) { if (M.Zaps > zaps) Say(one, buzz, -13); zaps = M.Zaps; } if (M.Frees != frees) { if (M.Frees > frees && M.Zaps == zaps) Say(far, plop, -9); frees = M.Frees; }
		if (M.Inks != inks) { if (M.Inks > inks) { inkT = 0; inkAt = M.InkAt; } inks = M.Inks; }
		body.Visible = on && under && m.P.DistanceTo(main.Cam.World) < 140;
		if (body.Visible)
		{
			// (a wave runs faster while it swims: the clock itself does, so nothing jumps)
			swim += (Math.Clamp(m.V.Length() / 7, 0, 1) - swim) * Math.Min(1, dt * 1.5f); clock += dt * (1 + swim * 1.2f + M.Mood * 0.5f); var x = m.Dir; var z = x.Cross(Vector3.Up).Normalized(); if (z.LengthSquared() < 0.5f) z = Vector3.Back; var b = new Basis(x, z.Cross(x), z); float k = Mathf.Lerp(m.Size, 1, M.Grip);
			body.Transform = new Transform3D(b.Scaled(Vector3.One * k), m.P); mat.SetShaderParameter("grip", M.Grip); mat.SetShaderParameter("mood", M.Mood); mat.SetShaderParameter("swim", swim * (1 - M.Grip)); mat.SetShaderParameter("clock", clock); mat.SetShaderParameter("dark", Math.Clamp(1.1f - UnderView.Light(S.Depth) * main.Sky.DayF * 1.3f, 0, 1));
		}
		inkT += dt; ink.Visible = under && inkT < 9; if (ink.Visible) { ink.Position = inkAt; float a = Math.Min(1, inkT * 3) * Math.Clamp((9 - inkT) / 5, 0, 1) * 0.85f, g = 1 - MathF.Exp(-inkT * 0.9f); for (int i = 0; i < 16; i++) { var (d, s) = puffs[i]; ink.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * s * (1.2f + 3.6f * g)), d * (0.8f + 5.5f * g))); ink.Multimesh.SetInstanceCustomData(i, new Color(a, 0, 0)); } }
	}
}
