using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The two great ones (world/Monsters.Big.cs) and the music box. The sea serpent is one straight mesh of 38 m that its shader lays along the way the head has swum; the Kraken is
// a brow with two eyes in the wall and ten arms (one mesh, drawn ten times) that rise from the sand and bend over to each other. Each is there only while it matters.
public partial class MonsterView
{
	MeshInstance3D snake, brow, boxGlow; MultiMeshInstance3D arms, notes, sand; ShaderMaterial snakeMat, browMat, armMat; Node3D box; Node3D key; OmniLight3D boxLight; AudioStreamPlayer tune; AudioStreamWav hum, melody; readonly List<Vector3> trail = new(); readonly Vector3[] path = new Vector3[Links];
	Monsters.Lair armsOf; int hums, slaps, rams, boxes; float snakeClock, armClock, boxClock; public int SnakeTris, KrakenTris; const int Links = 32, Arms = 10; const float Link = 1.25f;
	public bool SnakeShown => snake?.Visible == true; public bool ArmsShown => arms?.Visible == true; public bool EyesShown => brow?.Visible == true; public bool BoxShown => box?.Visible == true;

	class Skin
	{
		readonly SurfaceTool st = new(); int n; public int T; public Skin() => st.Begin(Mesh.PrimitiveType.Triangles);
		public void V(Vector3 p, Vector3 nn, int part, float u = 0, float v = 0) { st.SetNormal(nn.LengthSquared() > 1e-8f ? nn.Normalized() : Vector3.Up); st.SetUV(new Vector2(u, v)); st.SetUV2(new Vector2(part, 0)); st.AddVertex(p); n++; }
		public void Sheet(int A, int B, Func<float, float, Vector3> f, Func<float, float, Vector3> nn, int part) { int s0 = n; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float u = i / (A - 1f), v = j / (B - 1f); V(f(u, v), nn(u, v), part, u, v); } for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(q); T += 2; } }
		public void Ball(Vector3 c, Vector3 r, int A, int B, int part) { Vector3 D(float u, float v) { float a = u * MathF.PI, b = v * MathF.Tau; return new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); } Sheet(A, B, (u, v) => c + D(u, v) * r, (u, v) => D(u, v) / r, part); }
		public ArrayMesh Done() => st.Commit();
	}

	/// x: along the body, the snout at +3.4, the tail at -35; y up. Parts: 0 body, 1 eye, 2 crest and fins, 3 whisker
	public static ArrayMesh SeaSerpent(out int tris)
	{
		var k = new Skin(); float[] X = { 3.4f, 3.2f, 2.5f, 1.5f, 0.6f, -0.4f, -1.8f, -5, -10, -17, -24, -30, -34, -35 }, W = { 0, 0.55f, 0.86f, 1.02f, 1.10f, 0.92f, 0.76f, 0.90f, 1.12f, 1.05f, 0.74f, 0.42f, 0.17f, 0.05f }, H = { 0, 0.36f, 0.60f, 0.86f, 1.06f, 0.94f, 0.80f, 0.96f, 1.22f, 1.14f, 0.80f, 0.46f, 0.19f, 0.05f };
		float C(float[] f, float s) { int i = Math.Clamp((int)s, 0, f.Length - 2); float u = s - i, a = f[Math.Max(0, i - 1)], b = f[i], c = f[i + 1], d = f[Math.Min(f.Length - 1, i + 2)]; return 0.5f * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u * u * u); }
		float S(float u) => (u < 0.3f ? u / 0.3f * 6 : 6 + (u - 0.3f) / 0.7f * 7); Vector3 P(float u, float v) { float s = S(u), a = v * MathF.Tau; return new Vector3(C(X, s), Math.Max(0, C(H, s)) * MathF.Cos(a), Math.Max(0, C(W, s)) * MathF.Sin(a)); }
		k.Sheet(110, 19, P, (u, v) => { float e = 0.004f; var a = P(u, v + 0.01f) - P(u, v - 0.01f); var b = P(Math.Min(1, u + e), v) - P(Math.Max(0, u - e), v); var n = a.Cross(b); float w = v * MathF.Tau; if (n.LengthSquared() < 1e-10f) return u < 0.5f ? Vector3.Right : Vector3.Left; return n.Dot(new Vector3(0.001f, MathF.Cos(w), MathF.Sin(w))) < 0 ? -n : n; }, 0);
		foreach (int e in new[] { -1, 1 })
		{
			k.Ball(new Vector3(1.25f, 0.62f, e * 0.80f), new Vector3(0.50f, 0.52f, 0.40f), 13, 19, 1);
			// a soft fan behind each cheek, and a long whisker at the snout
			k.Sheet(9, 11, (u, v) => { float a = -0.75f + 1.75f * v, r = 0.75f + 1.75f * u * (0.86f + 0.14f * MathF.Cos(v * 25)); return new Vector3(-0.15f - 0.85f * u, MathF.Sin(a) * r, e * (0.35f + MathF.Cos(a) * r)); }, (u, v) => new Vector3(0.8f, 0.2f, e * 0.3f), 2);
			Vector3 Wh(float u) => new(3.0f - 2.6f * u * u + 0.6f * u, -0.12f - 0.7f * MathF.Sin(u * 2.4f), e * (0.46f + 1.5f * u)); k.Sheet(9, 5, (u, v) => { float a = v * MathF.Tau; return Wh(u) + new Vector3(0, MathF.Cos(a), MathF.Sin(a)) * 0.055f * (1 - 0.7f * u); }, (u, v) => new Vector3(0, MathF.Cos(v * MathF.Tau), MathF.Sin(v * MathF.Tau)), 3);
		}
		// the crest down its back in soft waves, and the tail fin
		k.Sheet(120, 5, (u, v) => { float x = 0.3f - 33.5f * u, s = 6, lo = 0; for (float q = 0; q <= 13; q += 0.1f) if (C(X, q) >= x) { s = q; lo = C(H, q); } float h = (0.55f + 0.95f * MathF.Sin(MathF.PI * Math.Clamp(u * 0.9f + 0.12f, 0, 1))) * (0.72f + 0.28f * MathF.Abs(MathF.Cos(u * 62))); return new Vector3(x - 0.55f * v * h, Math.Max(0, lo) * 0.93f + v * h, 0); }, (u, v) => new Vector3(0, 0.25f, 1), 2);
		foreach (int e in new[] { -1, 1 }) k.Sheet(9, 7, (u, v) => new Vector3(-33.6f - 3.4f * u + 1.1f * (v - 0.5f) * (1 - u * 0.4f), e * (0.05f + 1.9f * MathF.Pow(u, 1.3f)) + e * 0.35f * (0.5f - v), 0), (u, v) => new Vector3(0, 0.2f, 1), 2);
		tris = k.T; return k.Done();
	}
	/// one arm: a straight tube; UV.x along it, the shader bends it. Suckers are painted
	static ArrayMesh Arm(ref int tris) { var k = new Skin(); k.Sheet(44, 11, (u, v) => { float a = v * MathF.Tau, r = 1.35f * MathF.Pow(1 - u, 0.75f) + 0.10f; if (u > 0.995f) r = 0.02f; return new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r); }, (u, v) => new Vector3(MathF.Cos(v * MathF.Tau), 0, MathF.Sin(v * MathF.Tau)), 0); tris += k.T * Arms; return k.Done(); }
	/// the brow in the wall, looking along +x, with its two eyes
	static ArrayMesh Brow(ref int tris) { var k = new Skin(); k.Ball(new Vector3(-3.6f, 0, 0), new Vector3(5.6f, 6.4f, 8.2f), 25, 37, 0); foreach (int e in new[] { -1, 1 }) k.Ball(new Vector3(0.75f, 0.6f, e * 3.1f), new Vector3(1.75f, 1.9f, 1.85f), 17, 25, 1); tris += k.T; return k.Done(); }

	void BuildBig()
	{
		MeshInstance3D Add(Mesh m, Material a, float b) { var q = new MeshInstance3D { Mesh = m, MaterialOverride = a, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * b, Vector3.One * b * 2), Visible = false }; AddChild(q); return q; } MultiMeshInstance3D Many(Mesh m, Material a, int n, float b) { var q = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = m, InstanceCount = n }, MaterialOverride = a, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * b, Vector3.One * b * 2), Visible = false }; AddChild(q); return q; }
		ShaderMaterial Sh(string n) => new() { Shader = GD.Load<Shader>($"res://shaders/{n}.gdshader") }; snakeMat = Sh("serpent"); snake = Add(SeaSerpent(out SnakeTris), snakeMat, 45); armMat = Sh("kraken"); armMat.SetShaderParameter("arm", true); arms = Many(Arm(ref KrakenTris), armMat, Arms, 60); browMat = Sh("kraken"); browMat.SetShaderParameter("arm", false); brow = Add(Brow(ref KrakenTris), browMat, 12);
		var sm = Sh("ink"); sm.SetShaderParameter("inner", new Vector3(0.20f, 0.17f, 0.12f)); sm.SetShaderParameter("outer", new Vector3(0.10f, 0.10f, 0.09f)); sand = Many(new QuadMesh { Size = new Vector2(2, 2) }, sm, 14, 30);
		// the music box: a red foot, a brass drum, a key that turns; its light and its notes
		StandardMaterial3D M3(string c, float glow = 0) => new() { AlbedoColor = new Color(c), Roughness = 0.45f, EmissionEnabled = glow > 0, Emission = new Color(c), EmissionEnergyMultiplier = glow }; box = new Node3D { Visible = false }; AddChild(box); MeshInstance3D Part(Node3D to, Mesh m, Material a, Vector3 p, Vector3 rot = default) { var q = new MeshInstance3D { Mesh = m, MaterialOverride = a, Position = p, Rotation = rot, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; to.AddChild(q); return q; } var brass = M3("e8b64c", 0.35f); var red = M3("b9383a", 0.12f);
		Part(box, new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.72f, Height = 0.36f, RadialSegments = 24, Rings = 1 }, red, Vector3.Zero); Part(box, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.5f, RadialSegments = 24, Rings = 1 }, brass, Vector3.Up * 0.42f); Part(box, new SphereMesh { Radius = 0.5f, Height = 0.5f, RadialSegments = 24, Rings = 8 }, red, Vector3.Up * 0.66f); Part(box, new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 12, Rings = 6 }, brass, Vector3.Up * 0.98f);
		key = new Node3D { Position = new Vector3(0.52f, 0.42f, 0) }; box.AddChild(key); Part(key, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.4f, RadialSegments = 8, Rings = 1 }, brass, new Vector3(0.2f, 0, 0), new Vector3(0, 0, MathF.PI / 2)); foreach (int e in new[] { -1, 1 }) Part(key, new TorusMesh { InnerRadius = 0.09f, OuterRadius = 0.17f, Rings = 14, RingSegments = 8 }, brass, new Vector3(0.44f, 0, e * 0.15f), new Vector3(0, 0, 0)).RotationDegrees = new Vector3(0, 0, 0);
		var nk = new Skin(); nk.Ball(Vector3.Zero, new Vector3(0.17f, 0.12f, 0.10f), 7, 11, 0); nk.Sheet(2, 5, (u, v) => new Vector3(0.145f + 0.022f * MathF.Cos(v * MathF.Tau), 0.03f + 0.62f * u, 0.022f * MathF.Sin(v * MathF.Tau)), (u, v) => new Vector3(MathF.Cos(v * MathF.Tau), 0, MathF.Sin(v * MathF.Tau)), 0); nk.Sheet(6, 2, (u, v) => new Vector3(0.15f + 0.24f * MathF.Sin(u * 1.9f), 0.65f - 0.36f * u - 0.10f * v * (1 - u), 0), (u, v) => Vector3.Back, 0); notes = Many(nk.Done(), new StandardMaterial3D { AlbedoColor = new Color("ffd98a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true }, 7, 12);
		boxGlow = Add(new QuadMesh { Size = new Vector2(2, 2) }, haloMat.Duplicate() as Material, 60); boxLight = new OmniLight3D { LightColor = new Color(1, 0.75f, 0.42f), LightEnergy = 2.4f, OmniRange = 11, ShadowEnabled = false, Visible = false }; AddChild(boxLight); tune = new AudioStreamPlayer { Bus = Sfx.Bus }; AddChild(tune);
		static float Sin(float f, float t) => MathF.Sin(2 * MathF.PI * f * t); float ph = 0; hum = Sfx.Make(5.2f, (t, r) => { float f = 196 + 62 * MathF.Sin(t * 1.15f) * MathF.Min(1, t) + 4 * MathF.Sin(t * 31); ph += f / 22050f; return 0.26f * MathF.Min(1, t * 0.8f) * MathF.Min(1, (5.2f - t) * 0.6f) * (Sin(ph, 1) + 0.25f * Sin(ph * 2, 1) + 0.35f * Sin(ph * 1.5f, 1)); }, 0.8f);
		// (a little waltz of its own, on bells)
		int[] N = { 0, 4, 7, 12, 7, 4, 2, 5, 9, 14, 9, 5, 4, 7, 11, 16, 11, 7, 12, -99, 7, 0 }; const float B = 0.36f; melody = Sfx.Make(B * N.Length + 0.8f, (t, r) => { float a = 0; int j = (int)(t / B); for (int i = Math.Max(0, j - 3); i <= j && i < N.Length; i++) if (N[i] > -50) { float u = t - i * B, f = 587.3f * MathF.Pow(2, N[i] / 12f); a += MathF.Min(1, u * 300) * MathF.Exp(-u * 3.4f) * (Sin(f, u) + 0.22f * MathF.Exp(-u * 6) * Sin(f * 3.93f, u)); } return 0.20f * a; }, 0.8f);
	}

	static readonly Vector3 Off9 = Vector3.Down * 999;
	void Great(double delta)
	{
		var S = M.S; bool under = S?.On == true && main.World.UnderView?.On == true; Vector3 c = main.Cam.World; Monsters.Lair L = null; if (under) foreach (var l in M.Lairs) if (new Vector2(l.At.X - c.X, l.At.Z - c.Z).Length() < 95 && c.Y - l.At.Y < 90) L = l; bool snk = under && M.Serpent.St != "away", bx = under && M.Box > 0;
		if (!snk && L == null && !bx) { if (snake != null) { snake.Visible = arms.Visible = brow.Visible = box.Visible = notes.Visible = boxGlow.Visible = boxLight.Visible = sand.Visible = false; armsOf = null; if (tune.Playing) tune.Stop(); if (main.World.UnderView != null) main.World.UnderView.Far = 0; } hums = M.Hums; slaps = M.Slaps; rams = M.Rams; boxes = M.Boxes; return; }
		if (snake == null) BuildBig(); float dt = main.Clock.Speed > 0 && main.InGame ? (float)Math.Min(delta, 0.05) : 0; bool quiet = Settings.D.Fright == 0; float dark = Math.Clamp(1.1f - UnderView.Light(S.Depth) * main.Sky.DayF * 1.3f, 0, 1);
		if (M.Hums != hums) { if (M.Hums > hums) Say(soft, hum, quiet ? -19 : -13, 1 - 0.05f * (M.Hums % 3)); hums = M.Hums; } if (M.Slaps + M.Rams != slaps + rams) { if (M.Slaps + M.Rams > slaps + rams) Say(one, knock, quiet ? -13 : -7, 0.8f); slaps = M.Slaps; rams = M.Rams; }
		var UW = main.World.UnderView; UW.Far = snk || L != null && L.Awake > 0 ? 100 : 0; foreach (var m in new[] { snakeMat, armMat, browMat }) { m.SetShaderParameter("haze", new Vector3(UW.HazeColor.R, UW.HazeColor.G, UW.HazeColor.B)); m.SetShaderParameter("reach", Math.Clamp(UW.Sees * 2, 70, 100)); }
		// the serpent: the body lies along the way its head came
		snake.Visible = snk; if (snk)
		{
			var q = M.Serpent; if (M.Fresh1 || trail.Count == 0 || trail[0].DistanceTo(q.P) > 20) { M.Fresh1 = false; trail.Clear(); for (int i = 0; i < 90; i++) trail.Add(q.P - q.Dir * i * 0.5f); } if (trail[0].DistanceTo(q.P) > 0.5f) { trail.Insert(0, q.P); if (trail.Count > 110) trail.RemoveAt(trail.Count - 1); }
			float s = 0, want = Link; int n = 1; path[0] = Vector3.Zero; var a = q.P; foreach (var p in trail) { float d = a.DistanceTo(p); while (d > 1e-4f && s + d >= want && n < Links) { path[n++] = a.Lerp(p, (want - s) / d) - q.P; want += Link; } s += d; a = p; } for (; n < Links; n++) path[n] = path[n - 1] * 2 - path[Math.Max(0, n - 2)];
			snakeClock += dt * (0.7f + 0.09f * q.V.Length()); snake.Position = q.P; snakeMat.SetShaderParameter("path", path); snakeMat.SetShaderParameter("head", q.Dir); snakeMat.SetShaderParameter("clock", snakeClock); snakeMat.SetShaderParameter("dark", dark);
		}
		// the Kraken
		brow.Visible = L != null; arms.Visible = L != null && L.Rise > 0.01f; sand.Visible = L != null && L.Awake > 0.01f && L.Awake < 1 || arms.Visible && L.Rise < 1; if (L != null)
		{
			if (armsOf != L) { armsOf = L; arms.Position = L.At; brow.Transform = new Transform3D(Face(L.Look), L.Eyes); for (int i = 0; i < Arms; i++) { float a = (i + 0.5f) * MathF.Tau / Arms; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var p = L.At + o * Monsters.Ring; arms.Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(new Vector3(-o.Z, 0, o.X), Vector3.Up, -o), new Vector3(o.X * Monsters.Ring, M.T.SampleH(p.X, p.Z) - L.At.Y - 1, o.Z * Monsters.Ring))); arms.Multimesh.SetInstanceCustomData(i, new Color((i * 3 % Arms) / (float)Arms, i % 2, 0)); } }
			armClock += dt; foreach (var m in new[] { armMat, browMat }) { m.SetShaderParameter("clock", armClock); m.SetShaderParameter("awake", Mathf.SmoothStep(0, 1, Math.Clamp(L.Awake * 1.6f - 0.3f, 0, 1))); m.SetShaderParameter("rise", Mathf.SmoothStep(0, 1, L.Rise)); m.SetShaderParameter("shut", Mathf.SmoothStep(0, 1, L.Close)); m.SetShaderParameter("dance", M.BigState == "charmed" ? 1f : 0f); } var see = L.Eyes - S.Pos; browMat.SetShaderParameter("look", brow.Basis.Inverse() * (-see).Normalized());
			if (sand.Visible) { float k = L.Rise > 0.01f ? 1 - L.Rise : MathF.Sin(MathF.PI * L.Awake); for (int i = 0; i < 14; i++) { float t = (armClock * 0.22f + i * 0.381f) % 1, z = -7 + 14 * ((i * 0.618f) % 1); var at = brow.Position + brow.Basis * new Vector3(2.4f + 1.2f * t, 6.2f - 12 * t, z); if (L.Rise > 0.01f && i % 2 == 0) { float a = (i / 2 + 0.5f) * MathF.Tau / 7; at = L.At + new Vector3(MathF.Cos(a) * Monsters.Ring, 0.5f + 3 * t, MathF.Sin(a) * Monsters.Ring); } sand.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * (0.5f + 1.5f * t)), at)); sand.Multimesh.SetInstanceCustomData(i, new Color(0.8f * k * MathF.Sin(MathF.PI * t), 0, 0)); } }
			sand.CustomAabb = new Aabb(L.At - Vector3.One * 60, Vector3.One * 120);
		}
		else armsOf = null;
		// the music box
		box.Visible = notes.Visible = boxGlow.Visible = boxLight.Visible = bx; if (bx)
		{
			boxClock += dt; float fade = Math.Min(1, M.Box / 2); box.Position = M.BoxAt; box.Rotation = new Vector3(0.12f * MathF.Sin(boxClock), boxClock * 0.5f, 0.12f * MathF.Cos(boxClock * 0.8f)); key.Rotation = new Vector3(boxClock * 2.4f, 0, 0); boxGlow.Transform = new Transform3D(Basis.FromScale(Vector3.One * 1.7f), M.BoxAt + Vector3.Up * 0.4f); ((ShaderMaterial)boxGlow.MaterialOverride).SetShaderParameter("power", 0.42f * fade); boxLight.Position = M.BoxAt + Vector3.Up; boxLight.LightEnergy = 2.4f * fade;
			notes.Position = M.BoxAt; for (int i = 0; i < 7; i++) { float t = (boxClock * 0.2f + i / 7f) % 1, a = i * 2.4f + t * 2; float k = MathF.Sin(MathF.PI * t) * fade; var to = main.Cam.World - M.BoxAt; notes.Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, MathF.Atan2(to.X, to.Z)) * new Basis(Vector3.Back, 0.3f * MathF.Sin(boxClock * 2 + i)) * Basis.FromScale(Vector3.One * (0.05f + 1.3f * k)), new Vector3(MathF.Cos(a) * (0.5f + 1.5f * t), 0.9f + 4.2f * t, MathF.Sin(a) * (0.5f + 1.5f * t)))); }
			if (Settings.D.SoundFx && !tune.Playing && dt > 0 && M.Box > 3) { Sounds++; tune.Stream = melody; tune.VolumeDb = -15; tune.Play(); } else if (tune.Playing && (dt == 0 || !Settings.D.SoundFx)) tune.Stop();
		}
		else if (tune.Playing) tune.Stop(); boxes = M.Boxes;
	}
}
