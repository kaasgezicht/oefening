using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The other three (world/Monsters.Gentle.cs): the young squid (the same mesh, in a child's shape) with what it carries, the lantern fish with its light, and the old whale
// (16 m). Each is drawn only close to the eye.
public partial class MonsterView
{
	MeshInstance3D kid, fish, toy, halo; ShaderMaterial kidMat, fishMat, haloMat, toyMat; OmniLight3D lure; MeshInstance3D gran; ShaderMaterial granMat; MultiMeshInstance3D ring; Monsters.Squid ringOf; AudioStreamPlayer soft; AudioStreamWav chirp, old, growl, snap; int chirps, songs, growls, bites; float kidClock, fishClock, kidSwim, fishSwim, kidHug, granClock; string toyModel; public int FishTris, WhaleTris;
	public bool KidShown => kid?.Visible == true; public bool FishShown => fish?.Visible == true; public bool WhaleShown => gran?.Visible == true; public bool ToyShown => toy?.Visible == true;

	public static ArrayMesh Lanternfish(out int tris)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = 0, t = 0; void V(Vector3 p, Vector3 nn, int part, float u, float v) { st.SetNormal(nn.LengthSquared() > 1e-8f ? nn.Normalized() : Vector3.Up); st.SetUV(new Vector2(u, v)); st.SetUV2(new Vector2(part, 0)); st.AddVertex(p); n++; }
		void Grid(int A, int B, int s0) { for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(q); t += 2; } }
		// (radius along the body: a round front that narrows to the tail)
		static float Rad(float x) => x > 0 ? MathF.Sqrt(Math.Max(0, 1 - x * x / (1.75f * 1.75f))) : 0.16f + 0.84f * MathF.Pow(Math.Max(0, 1 + x / 3.0f), 1.25f) * (1 - 0.02f * x * x);
		int s0 = n; const int A0 = 26, B0 = 25; for (int i = 0; i < A0; i++) { float u = i / (A0 - 1f), x = u < 0.5f ? 1.75f * MathF.Cos(u * MathF.PI) : -(u - 0.5f) * 2 * 2.9f, r = Rad(x), dr = (Rad(x + 0.02f) - Rad(x - 0.02f)) / 0.04f; if (i == 0) { r = 0; dr = -9; } for (int j = 0; j < B0; j++) { float a = j * MathF.Tau / (B0 - 1), cy = MathF.Cos(a), cz = MathF.Sin(a); V(new Vector3(x, cy * r * 1.4f, -cz * r * 1.2f), new Vector3(-dr * 1.2f, cy, -cz * 1.15f), 0, u, a); } } Grid(A0, B0, s0);
		// the lower jaw, a bowl with an underbite, and its teeth
		s0 = n; const int A1 = 10, B1 = 25; Vector3 Jaw(float phi, float th) => new(-0.1f + 2.12f * MathF.Cos(phi) * MathF.Cos(th), -0.15f - 1.42f * MathF.Sin(phi), 1.36f * MathF.Cos(phi) * MathF.Sin(th)); for (int i = 0; i < A1; i++) for (int j = 0; j < B1; j++) { float ph = i / (A1 - 1f) * MathF.PI / 2, th = (j / (B1 - 1f) - 0.5f) * MathF.PI; var p = Jaw(ph, th); V(p, new Vector3((p.X + 0.1f) / 4.5f, (p.Y + 0.15f) / 2.0f, p.Z / 1.85f), 1, i / (A1 - 1f), 1 - i / (A1 - 1f)); } Grid(A1, B1, s0);
		void Tooth(Vector3 at, float h, float r, int part) { int c = n; for (int k = 0; k <= 6; k++) { float a = k * MathF.Tau / 6; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); V(at + o * r, o + Vector3.Up * 0.3f * MathF.Sign(h), part, 0, 0); V(at + o * r * 0.35f + Vector3.Up * h, o + Vector3.Up * MathF.Sign(h), part, 1, 0); } int tip = n; V(at + Vector3.Up * h * 1.12f, Vector3.Up * MathF.Sign(h), part, 1, 0); for (int k = 0; k < 6; k++) { int a = c + k * 2; foreach (int q in new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3, a + 1, tip, a + 3 }) st.AddIndex(q); t += 3; } }
		for (int k = 0; k < 9; k++) { float th = (k - 4) * 0.30f; Tooth(Jaw(0.02f, th) * new Vector3(0.97f, 1, 0.97f) + Vector3.Down * 0.04f, 0.30f + 0.12f * (k % 2), 0.085f, 2); } for (int k = 0; k < 6; k++) { float th = (k - 2.5f) * 0.30f; Tooth(new Vector3(1.66f * MathF.Cos(th), -0.12f, 1.12f * MathF.Sin(th)), -0.20f, 0.065f, 6); }
		// eyes
		foreach (int e in new[] { -1, 1 }) { s0 = n; const int A = 11, B = 17; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float a = i * MathF.PI / (A - 1), b = j * MathF.Tau / (B - 1); var d = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); V(new Vector3(0.85f, 0.62f, e * 0.78f) + d * 0.42f, d, 3, 0, 0); } Grid(A, B, s0); }
		// fins: tail, back, belly, and one at each side
		void Fin(Vector3 root, Vector3 along, Vector3 outw, float w0, float len, int part = 4) { int c = n; const int A = 7, B = 9; var nn = along.Cross(outw); for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float u = i / (A - 1f), v = j / (B - 1f) - 0.5f, r = len * (1 - 0.9f * v * v) * u; V(root + along * v * w0 * (1 + 0.9f * u) + outw * r, nn, part, u, v + 0.5f); } Grid(A, B, c); }
		Fin(new Vector3(-2.75f, 0, 0), Vector3.Up, Vector3.Left, 0.62f, 1.5f); Fin(new Vector3(-1.3f, 0.72f, 0), Vector3.Right, new Vector3(-0.45f, 1, 0).Normalized(), 1.3f, 0.9f); Fin(new Vector3(-1.5f, -0.62f, 0), Vector3.Right, new Vector3(-0.5f, -1, 0).Normalized(), 0.8f, 0.7f); foreach (int e in new[] { -1, 1 }) Fin(new Vector3(-0.55f, -0.35f, e * 0.98f), new Vector3(0.25f, 1, 0).Normalized(), new Vector3(-0.75f, -0.1f, e * 0.75f).Normalized(), 0.62f, 1.05f);
		// the stalk
		s0 = n; const int A2 = 14, B2 = 7; for (int i = 0; i < A2; i++) { float u = i / (A2 - 1f); var c = Stalk(u); var d = (Stalk(u + 0.02f) - Stalk(u - 0.02f)).Normalized(); var x = Vector3.Back; var y = d.Cross(x); for (int j = 0; j < B2; j++) { float a = j * MathF.Tau / (B2 - 1); var o = x * MathF.Cos(a) + y * MathF.Sin(a); V(c + o * (0.10f - 0.055f * u), o, 5, u, 0); } } Grid(A2, B2, s0);
		tris = t; return st.Commit();
	}
	/// 16 m, the nose at +x: one smooth body, long flippers, a small fin, the fluke (soft edges, both sides seen); the shader bends it
	public static ArrayMesh OldWhale(out int tris)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = 0, t = 0; void V(Vector3 p, Vector3 nn, int part, float u, float v) { st.SetNormal(nn.LengthSquared() > 1e-8f ? nn.Normalized() : Vector3.Up); st.SetUV(new Vector2(u, v)); st.SetUV2(new Vector2(part, 0)); st.AddVertex(p); n++; }
		void Grid(int A, int B, int s0) { for (int i = 0; i + 1 < A; i++) for (int j = 0; j + 1 < B; j++) { int a = s0 + i * B + j, b = a + B; foreach (int q in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(q); t += 2; } }
		// (along the body: half the width, height above and below the middle)
		float[] X = { 8.0f, 7.75f, 7.0f, 5.6f, 3.8f, 1.6f, -1.0f, -3.6f, -5.8f, -7.2f, -7.9f }, W = { 0, 0.62f, 1.12f, 1.60f, 1.98f, 2.06f, 1.72f, 1.05f, 0.50f, 0.24f, 0.10f }, U = { 0, 0.26f, 0.56f, 1.00f, 1.46f, 1.72f, 1.58f, 1.10f, 0.66f, 0.36f, 0.10f }, L = { 0, 0.50f, 1.00f, 1.55f, 1.90f, 1.95f, 1.55f, 0.95f, 0.52f, 0.28f, 0.10f };
		const int A0 = 45, B0 = 33; float C(float[] f, float s) { int i = Math.Clamp((int)s, 0, f.Length - 2); float u = s - i, a = f[Math.Max(0, i - 1)], b = f[i], c = f[i + 1], d = f[Math.Min(f.Length - 1, i + 2)]; return 0.5f * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u * u * u); }
		Vector3 P(float s, float a) { float cy = MathF.Cos(a), cz = MathF.Sin(a); return new Vector3(C(X, s), (cy > 0 ? Math.Max(0, C(U, s)) : Math.Max(0, C(L, s))) * cy, Math.Max(0, C(W, s)) * cz); }
		for (int i = 0; i < A0; i++) { float u = i / (A0 - 1f), s = MathF.Pow(u, 1.25f) * (X.Length - 1); for (int j = 0; j < B0; j++) { float a = j * MathF.Tau / (B0 - 1); var nn = i == 0 ? Vector3.Right : (P(s, a + 0.03f) - P(s, a - 0.03f)).Cross(P(Math.Min(s + 0.05f, X.Length - 1), a) - P(Math.Max(s - 0.05f, 0), a)); if (i > 0 && nn.Dot(new Vector3(0, MathF.Cos(a), MathF.Sin(a))) < 0) nn = -nn; V(P(s, a), nn, 0, u, a); } } Grid(A0, B0, 0);
		foreach (int e in new[] { -1, 1 }) { int s0 = n; for (int i = 0; i < 11; i++) for (int j = 0; j < 17; j++) { float a = i * MathF.PI / 10, b = j * MathF.Tau / 16; var d = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); V(new Vector3(4.75f, -0.22f, e * 1.66f) + d * 0.24f, d, 1, 0, 0); } Grid(11, 17, s0); }
		// a flat limb: from root along a bent line, wide in the middle, with a little thickness; w(u) half the width
		void Limb(Func<float, Vector3> line, Func<float, float> w, Vector3 wide, int part, float thick) { const int A = 15, B = 9; foreach (int side in new[] { 1, -1 }) { int s0 = n; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { float u = i / (A - 1f), v = j / (B - 1f) * 2 - 1; var o = line(Math.Min(1, u + 0.02f)) - line(Math.Max(0, u - 0.02f)); var nn = wide.Cross(o).Normalized(); if (nn.Y < 0) nn = -nn; if (MathF.Abs(nn.Y) < 0.1f && nn.Z < 0) nn = -nn; V(line(u) + wide * w(u) * v + nn * side * thick * (1 - v * v) * (1 - 0.7f * u), nn * side + wide * v * 0.6f, part, u, v); } Grid(A, B, s0); } }
		foreach (int e in new[] { -1, 1 })
		{
			Limb(u => new Vector3(3.5f - 1.9f * u * u - 0.4f * u, -0.95f - 1.0f * u, e * (1.65f + 3.6f * u)), u => 0.62f * MathF.Pow(Math.Max(0, 1 - u * u * u), 0.6f) * (0.75f + 0.45f * MathF.Sin(MathF.PI * u)) + 0.02f, Vector3.Right, 2, 0.16f);
			Limb(u => new Vector3(-7.55f - 1.15f * u * u, 0, e * 2.75f * u), u => 0.85f * MathF.Pow(Math.Max(0, 1 - u * u), 0.7f) * (1 - 0.15f * u) + 0.02f, Vector3.Right, 3, 0.13f);
		}
		Limb(u => new Vector3(-2.7f - 0.75f * u, 1.10f + 0.75f * u, 0), u => 0.75f * MathF.Pow(1 - u, 0.8f) + 0.03f, Vector3.Right, 3, 0.12f); tris = t; return st.Commit();
	}
	static Vector3 Stalk(float u) { var a = new Vector3(0.75f, 1.18f, 0); var b = new Vector3(1.0f, 3.0f, 0); var c = new Vector3(2.7f, 3.1f, 0); var d = new Vector3(2.95f, 1.95f, 0); float w = 1 - u; return a * w * w * w + b * 3 * w * w * u + c * 3 * w * u * u + d * u * u * u; }

	void BuildFriends()
	{
		MeshInstance3D Add(Mesh m, Material a, float box) { var q = new MeshInstance3D { Mesh = m, MaterialOverride = a, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * box, Vector3.One * box * 2), Visible = false }; AddChild(q); return q; }
		kidMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/squid.gdshader") }; kidMat.SetShaderParameter("young", 1f); kid = Add(SquidMesh, kidMat, 18); fishMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lanternfish.gdshader") }; fish = Add(Lanternfish(out FishTris), fishMat, 6);
		haloMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/warm_glow.gdshader") }; halo = Add(new QuadMesh { Size = new Vector2(2, 2) }, haloMat, 150); lure = new OmniLight3D { LightColor = new Color(1, 0.72f, 0.40f), LightEnergy = 3, OmniRange = 13, ShadowEnabled = false, Visible = false }; AddChild(lure);
		_ = Models.Get("submarine"); toyMat = (ShaderMaterial)Models.Material.Duplicate(); toyMat.SetShaderParameter("snow_k", 0f); toy = Add(null, toyMat, 3); granMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/whale.gdshader") }; gran = Add(OldWhale(out WhaleTris), granMat, 14);
		static float Sin(float f, float t) => MathF.Sin(2 * MathF.PI * f * t); soft = new AudioStreamPlayer { Bus = Sfx.Bus }; AddChild(soft); float ph = 0, p2 = 0;
		chirp = Sfx.Make(0.9f, (t, r) => { float C(float u, float f) => u is < 0 or > 0.22f ? 0 : MathF.Sin(MathF.PI * u / 0.22f) * Sin(f + 700 * u, u); return 0.32f * (C(t, 420) + C(t - 0.26f, 520) + C(t - 0.52f, 610)); }, 0.8f);
		old = Sfx.Make(5.5f, (t, r) => { float f = 92 + 60 * MathF.Pow(MathF.Sin(t * 0.62f), 2) + 16 * MathF.Sin(t * 2.1f); ph += f / 22050f; return 0.34f * MathF.Min(1, t * 0.9f) * MathF.Min(1, (5.5f - t) * 0.6f) * (Sin(ph, 1) + 0.35f * Sin(ph * 2, 1) + 0.10f * Sin(ph * 3, 1)); }, 0.8f);
		growl = Sfx.Make(2.4f, (t, r) => { float f = 58 + 8 * MathF.Sin(t * 2.3f); p2 += f / 22050f; return 0.4f * MathF.Min(1, t * 2) * MathF.Min(1, (2.4f - t) * 1.2f) * (Sin(p2, 1) + 0.6f * Sin(p2 * 2, 1) + 0.3f * Sin(p2 * 3, 1)) * (0.7f + 0.3f * Sin(9, t)); }, 0.5f);
		snap = Sfx.Make(0.7f, (t, r) => 0.5f * MathF.Min(1, t * 70) * MathF.Exp(-t * 8) * (Sin(130 - 60 * t, t) + 0.4f * Sin(260, t)), 0.6f);
	}

	static Basis Face(Vector3 x) { var z = x.Cross(Vector3.Up).Normalized(); if (z.LengthSquared() < 0.5f) z = Vector3.Back; return new Basis(x, z.Cross(x), z); }
	Monsters.Squid Closest(List<Monsters.Squid> l, Vector3 c, float r) { Monsters.Squid b = M.Friend != null && l.Contains(M.Friend) ? M.Friend : null; if (b != null) return b.P.DistanceTo(c) < r ? b : null; foreach (var q in l) { float d = q.P.DistanceTo(c); if (d < r) { r = d; b = q; } } return b; }
	void Friends(double delta)
	{
		var S = M.S; bool under = S?.On == true && main.World.UnderView?.On == true; if (!under) { if (kid != null) { kid.Visible = fish.Visible = halo.Visible = lure.Visible = toy.Visible = gran.Visible = false; if (ring != null) ring.Visible = false; } return; }
		var c = main.Cam.World; float dt = main.Clock.Speed > 0 && main.InGame ? (float)Math.Min(delta, 0.05) : 0; if (kid == null) BuildFriends(); bool quiet = Settings.D.Fright == 0;
		if (M.Chirps != chirps) { if (M.Chirps > chirps) Say(soft, chirp, -14, 0.95f + 0.1f * (M.Chirps % 2)); chirps = M.Chirps; } if (M.Songs != songs) { if (M.Songs > songs) Say(soft, old, -11); songs = M.Songs; } if (M.Growls != growls) { if (M.Growls > growls) Say(soft, growl, quiet ? -20 : -14); growls = M.Growls; } if (M.Bites != bites) { if (M.Bites > bites) Say(soft, snap, quiet ? -14 : -8); bites = M.Bites; }
		float dark = Math.Clamp(1.1f - UnderView.Light(S.Depth) * main.Sky.DayF * 1.3f, 0, 1); void Set(ShaderMaterial m, float clock, float swim) { m.SetShaderParameter("clock", clock); m.SetShaderParameter("swim", swim); }
		// the young squid
		var k = Closest(M.Kids, c, 80); kid.Visible = k != null; toy.Visible = false; if (k != null)
		{
			kidSwim += (Math.Clamp(k.V.Length() / 6, 0, 1) - kidSwim) * Math.Min(1, dt * 2); kidClock += dt * (1.6f + kidSwim * 1.6f); bool holds = M.Toy != null && k == M.Friend; kidHug += Math.Clamp((holds ? 1 : 0) - kidHug, -dt * 2, dt * 2); kid.Transform = new Transform3D(Face(k.Dir).Scaled(Vector3.One * k.Size), k.P); Set(kidMat, kidClock, kidSwim * 0.8f * (1 - kidHug)); kidMat.SetShaderParameter("dark", dark); kidMat.SetShaderParameter("grip", kidHug * 0.55f);
			if (holds) { string name = "find_" + M.Toy.F.Model; if (name != toyModel) { toyModel = name; toy.Mesh = Models.Get(name)?.Lods[0]; } toy.Visible = toy.Mesh != null; var up = new Basis(Vector3.Up, kidClock * 0.4f) * new Basis(Vector3.Back, 0.35f * MathF.Sin(kidClock)); toy.Transform = new Transform3D(up.Scaled(Vector3.One * 0.85f), k.P + k.Dir * 1.25f + Vector3.Down * 0.5f); }
		}
		// its garden: a ring of stones round what it keeps (in the ground it lies on)
		if (ring != null) ring.Visible = k != null; if (k != null && ringOf != k && Models.Get("rock") is { } rock)
		{
			ringOf = k; if (ring == null) { ring = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = rock.Lods[Math.Min(1, rock.Lods.Length - 1)], InstanceCount = 15 }, MaterialOverride = toyMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-12, -9, -12), new Vector3(24, 18, 24)) }; AddChild(ring); }
			var T = M.T; ring.Position = new Vector3(k.Den.X, T.SampleH(k.Den.X, k.Den.Z), k.Den.Z); for (int i = 0; i < 15; i++) { float a = i * MathF.Tau / 16 + 0.3f, h = MathF.Sin(i * 12.9f + k.Ph) * 0.5f + 0.5f, r = 7.2f + 0.5f * MathF.Sin(i * 7.1f), x = r * MathF.Cos(a), z = r * MathF.Sin(a); ring.Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, i * 2.3f).Scaled(new Vector3(1, 0.75f, 1) * (0.42f + 0.3f * h)), new Vector3(x, T.SampleH(k.Den.X + x, k.Den.Z + z) - ring.Position.Y - 0.08f, z))); }
		}
		// the lantern fish: its light shows first, the fish only close by
		var f = Closest(M.Lanterns, c, 120); fish.Visible = halo.Visible = lure.Visible = f != null; if (f != null)
		{
			fishSwim += (Math.Clamp(f.V.Length() / 6, 0, 1) - fishSwim) * Math.Min(1, dt * 2); fishClock += dt * (1 + fishSwim); var b = Face(f.Dir); float s = 1.15f; fish.Transform = new Transform3D(b.Scaled(Vector3.One * s), f.P); Set(fishMat, fishClock, fishSwim); fishMat.SetShaderParameter("open", f.Hug * (0.85f + 0.15f * MathF.Sin(fishClock * 5))); var sw = new Vector2(0.10f * MathF.Sin(fishClock * 1.1f), 0.24f * MathF.Sin(fishClock * 0.8f)); fishMat.SetShaderParameter("sway", sw);
			var lp = f.P + b * ((Stalk(1) + new Vector3(0, sw.X - 0.12f, sw.Y)) * s); float beat = 0.86f + 0.14f * MathF.Sin(fishClock * 1.7f) - (f.Hug > 0.05f && f.Hug < 0.95f ? 0.25f * MathF.Max(0, MathF.Sin(fishClock * 9)) : 0), pow = f.St == "dazed" ? 0.35f : 1; halo.Transform = new Transform3D(Basis.FromScale(Vector3.One * 2.6f), lp); haloMat.SetShaderParameter("power", beat * pow); lure.Position = lp; lure.LightEnergy = 3.2f * beat * pow; fish.Visible = f.P.DistanceTo(c) < 70;
		}
		// the old whale
		var g = M.Gran; gran.Visible = g != null && g.P.DistanceTo(c) < 90; if (gran.Visible) { granClock += dt * (0.7f + 0.12f * g.V.Length()); gran.Transform = new Transform3D(Face(g.Dir) * new Basis(Vector3.Right, 0.06f * MathF.Sin(granClock * 0.7f)), g.P); granMat.SetShaderParameter("clock", granClock); }
	}
}
