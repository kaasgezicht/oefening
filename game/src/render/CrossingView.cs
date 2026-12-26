using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the level crossings (world/Crossings.cs): planks between the rails, the street sloping up to them, and at both sides a post with a
// red and white cross, two lamps that blink in turn, a bell and a barrier. The parts are few and made here from plain shapes.
public partial class CrossingView : Node3D
{
	class Side { public Node3D Boom; public MeshInstance3D A, B; }
	class Shown { public Crossing C; public Node3D Root; public Side[] S = new Side[2]; public float Down; public double Ring; }
	Main main; Crossings X; Func<float, float, float> drawn; readonly List<Shown> all = new();
	Mesh post, lamp; readonly Dictionary<int, Mesh> booms = new(); StandardMaterial3D on, off; ShaderMaterial paint; Material street; AudioStreamWav bell; double clock;
	public int Count => all.Count; public int Rings { get; private set; } public int PostTris { get; private set; }
	public const float BoomY = 1.05f, UpAngle = 1.4f, Far = 1400;

	public void Init(Main m, Crossings x, Func<float, float, float> ground, Material streetMat)
	{
		main = m; X = x; drawn = ground; street = streetMat;
		paint = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode cull_disabled; void fragment() { ALBEDO = pow(COLOR.rgb, vec3(2.2)); ROUGHNESS = 0.75; SPECULAR = 0.3; }" } };
		on = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.05f, 0.03f), EmissionEnabled = true, Emission = new Color(1, 0.12f, 0.06f), EmissionEnergyMultiplier = 4 }; off = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.05f, 0.04f), Roughness = 0.25f };
		lamp = new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 12, Rings = 6 }; post = Post(); bell = Bell();
		X.Changed += Sync; Sync();
	}

	/// one stroke on a small bell
	static AudioStreamWav Bell() => Sfx.Make(0.55f, (t, _) => MathF.Min(1, t * 500) * MathF.Exp(-t * 8) * MathF.Min(1, (0.55f - t) * 12) * 0.5f * (0.6f * MathF.Sin(2 * MathF.PI * 1180 * t) + 0.3f * MathF.Sin(2 * MathF.PI * 1180 * 2.4f * t) * MathF.Exp(-t * 9) + 0.2f * MathF.Sin(2 * MathF.PI * 590 * t)), 0.7f);

	/// shapes with a colour each, as one mesh
	class Kit
	{
		public readonly List<Vector3> V = new(), N = new(); public readonly List<Color> C = new(); public readonly List<int> I = new();
		public void Add(PrimitiveMesh m, Transform3D t, Color c)
		{
			var a = m.GetMeshArrays(); int b = V.Count; foreach (var p in (Vector3[])a[(int)Mesh.ArrayType.Vertex]) { V.Add(t * p); C.Add(c); } foreach (var n in (Vector3[])a[(int)Mesh.ArrayType.Normal]) N.Add((t.Basis * n).Normalized()); foreach (int i in (int[])a[(int)Mesh.ArrayType.Index]) I.Add(b + i);
		}
		public void Box(float x, float y, float z, float sx, float sy, float sz, Color c, float turnX = 0) => Add(new BoxMesh { Size = new(sx, sy, sz) }, new(new Basis(Vector3.Right, turnX), new(x, y, z)), c);
		public void Rod(Vector3 at, Vector3 axis, float r0, float r1, float len, Color c, int n = 10) { var b = Basis.Identity; if (MathF.Abs(axis.X) > 0.5f) b = new Basis(Vector3.Back, -MathF.PI / 2); else if (MathF.Abs(axis.Z) > 0.5f) b = new Basis(Vector3.Right, MathF.PI / 2); Add(new CylinderMesh { BottomRadius = r0, TopRadius = r1, Height = len, RadialSegments = n, Rings = 0 }, new(b, at), c); }
		public void Ball(Vector3 at, float r, Color c) => Add(new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 10, Rings = 5 }, new(Basis.Identity, at), c);
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color k, Vector3 face) { int i = V.Count; if ((d - a).Cross(b - a).Dot(face) < 0) (b, d) = (d, b); var n = (d - a).Cross(b - a).Normalized(); V.AddRange(new[] { a, b, c, d }); for (int j = 0; j < 4; j++) { N.Add(n); C.Add(k); } I.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
		public ArrayMesh Make()
		{
			var m = new ArrayMesh(); if (I.Count == 0) return m; var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
			a[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = C.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); return m;
		}
	}
	static readonly Color White = new(0.94f, 0.92f, 0.86f), Red = new(0.82f, 0.16f, 0.13f), Iron = new(0.17f, 0.18f, 0.2f), Grey = new(0.62f, 0.61f, 0.57f), Gold = new(0.86f, 0.63f, 0.2f);

	// (x: towards who comes along the street, y up, z: across the street, where the boom reaches)
	Mesh Post()
	{
		var k = new Kit(); k.Box(0, -0.45f, 0, 0.7f, 1.2f, 0.7f, Grey); k.Rod(new(0, 0.3f, 0), Vector3.Up, 0.17f, 0.12f, 0.35f, Iron); k.Rod(new(0, 1.65f, 0), Vector3.Up, 0.085f, 0.075f, 2.8f, White);
		k.Box(-0.28f, 0.72f, 0, 0.34f, 1.0f, 0.46f, Grey); k.Box(-0.28f, 1.25f, 0, 0.4f, 0.07f, 0.52f, Iron);   // the box with the motor
		for (int e = -1; e <= 1; e += 2)
		{
			var b = new Basis(Vector3.Right, e * 0.6f); k.Add(new BoxMesh { Size = new(0.05f, 0.2f, 1.45f) }, new(b, new(0.11f + e * 0.013f, 2.72f, 0)), White);
			for (int s = -1; s <= 1; s += 2) k.Add(new BoxMesh { Size = new(0.062f, 0.208f, 0.34f) }, new(b, new Vector3(0.11f + e * 0.013f, 2.72f, 0) + b * new Vector3(0, 0, s * 0.57f)), Red);
			k.Rod(new(0.13f, 2.0f, e * 0.27f), Vector3.Right, 0.21f, 0.21f, 0.06f, Iron, 14);
		}
		k.Box(0.08f, 2.0f, 0, 0.05f, 0.3f, 0.62f, Iron); k.Ball(new(0, 3.13f, 0), 0.17f, Gold); PostTris = k.I.Count / 3; return k.Make();
	}

	Mesh Boom(float len)
	{
		int n = Math.Max(3, (int)MathF.Round(len / 0.55f)) | 1; if (booms.TryGetValue(n, out var m)) return m; var k = new Kit(); float l = len / n;
		for (int i = 0; i < n; i++) k.Rod(new(0, 0, 0.25f + (i + 0.5f) * l), Vector3.Back, 0.075f - 0.03f * i / n, 0.075f - 0.03f * (i + 1) / n, l, i % 2 == 0 ? Red : White, 8);
		k.Ball(new(0, 0, 0.25f + len), 0.055f, Red); k.Box(0, 0, -0.1f, 0.12f, 0.16f, 0.75f, Iron); k.Box(0, -0.02f, -0.5f, 0.2f, 0.34f, 0.3f, Iron); return booms[n] = k.Make();
	}

	/// planks beside and between the rails of each track, and the street up to them
	void Road(Crossing c, out ArrayMesh wood, out ArrayMesh ramp)
	{
		var k = new Kit(); float w = c.Half + Crossing.Over; Color A = new(0.5f, 0.37f, 0.25f), B = new(0.43f, 0.31f, 0.21f), side = new(0.33f, 0.24f, 0.17f); float g = TrackGeo.Gauge / 2 + 0.036f;
		Vector3 P(float u, float v, float y) { var q = c.At(u, v); return new(q.X, y, q.Y); }
		Vector3 Out(float v) => new Vector3(c.N.X, 0, c.N.Y) * (v < 0 ? -1 : 1);
		for (int i = 0; i < c.R.Count; i++)
		{
			var r = c.R[i]; float y = r.Y - 0.03f; int n = 0;
			void Strip(float a, float b)
			{
				if (b - a < 0.08f) return; int m = Math.Max(1, (int)MathF.Round((b - a) / 0.42f)); float s = (b - a) / m;
				for (int j = 0; j < m; j++) { float p = a + j * s + 0.012f, q = a + (j + 1) * s - 0.012f; k.Quad(P(Crossing.Uat(r, p, -w), -w, y), P(Crossing.Uat(r, q, -w), -w, y), P(Crossing.Uat(r, q, w), w, y), P(Crossing.Uat(r, p, w), w, y), n++ % 2 == 0 ? A : B, Vector3.Up); }
				foreach (float v in new[] { -w, w }) k.Quad(P(Crossing.Uat(r, a, v), v, y - 0.5f), P(Crossing.Uat(r, b, v), v, y - 0.5f), P(Crossing.Uat(r, b, v), v, y), P(Crossing.Uat(r, a, v), v, y), side, Out(v));
			}
			Strip(r.Lo, -g - 0.09f); Strip(-g + 0.11f, g - 0.11f); Strip(g + 0.09f, r.Hi);
			if (i + 1 < c.R.Count && c.R[i + 1] is var o && Crossing.Uat(o, o.Lo, 0) - Crossing.Uat(r, r.Hi, 0) > 0.05f)
			{
				float yo = o.Y - 0.03f; k.Quad(P(Crossing.Uat(r, r.Hi, -w), -w, y), P(Crossing.Uat(o, o.Lo, -w), -w, yo), P(Crossing.Uat(o, o.Lo, w), w, yo), P(Crossing.Uat(r, r.Hi, w), w, y), A, Vector3.Up);
				foreach (float v in new[] { -w, w }) k.Quad(P(Crossing.Uat(r, r.Hi, v), v, y - 1.2f), P(Crossing.Uat(o, o.Lo, v), v, yo - 1.2f), P(Crossing.Uat(o, o.Lo, v), v, yo), P(Crossing.Uat(r, r.Hi, v), v, y), side, Out(v));
			}
		}
		wood = k.Make(); var t = new Kit(); const int N = 9, M = 5;
		for (int e = 0; e < 2; e++)
		{
			var pt = new Vector3[N + 1, M]; for (int i = 0; i <= N; i++) for (int j = 0; j < M; j++) { float v = -w + 2 * w * j / (M - 1), u0 = e == 0 ? Crossing.Uat(c.R[0], c.R[0].Lo, v) : Crossing.Uat(c.R[^1], c.R[^1].Hi, v), u = u0 + (e == 0 ? -1 : 1) * Crossing.Ramp * i / N * 0.999f; var q = c.At(u, v); pt[i, j] = new(q.X, i == 0 ? (e == 0 ? c.R[0].Y : c.R[^1].Y) - 0.03f : c.Top(u, v, drawn(q.X, q.Y)), q.Y); }
			for (int i = 0; i < N; i++)
			{
				for (int j = 0; j + 1 < M; j++) t.Quad(pt[i, j], pt[i + 1, j], pt[i + 1, j + 1], pt[i, j + 1], new Color(j is 0 or 3 ? 0.6f : 1, 0, 0), Vector3.Up);
				foreach (int j in new[] { 0, M - 1 }) t.Quad(pt[i, j] + Vector3.Down, pt[i + 1, j] + Vector3.Down, pt[i + 1, j], pt[i, j], new Color(0, 0, 0), Out(j - 1));
			}
		}
		ramp = t.Make();
	}

	public void Sync()
	{
		foreach (var s in all) s.Root.QueueFree(); all.Clear();
		foreach (var c in X.List)
		{
			var s = new Shown { C = c, Root = new Node3D(), Down = c.Down }; AddChild(s.Root); all.Add(s); Road(c, out var wood, out var ramp);
			s.Root.AddChild(new MeshInstance3D { Mesh = wood, MaterialOverride = paint, VisibilityRangeEnd = Far, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); s.Root.AddChild(new MeshInstance3D { Mesh = ramp, MaterialOverride = street, VisibilityRangeEnd = Far, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
			for (int e = 0; e < 2; e++)
			{
				var o = (e == 0 ? -1 : 1) * c.D; var z = new Vector2(-o.Y, o.X); float u = e == 0 ? c.E0 : c.E1; var q = c.At(u, 0) - z * (c.Half + 0.85f); var (pu, pv) = c.In(q.X, q.Y); float y = c.Top(u, 0, drawn(q.X, q.Y));
				var n = new Node3D { Transform = new(new Basis(new(o.X, 0, o.Y), Vector3.Up, new(z.X, 0, z.Y)), new(q.X, y, q.Y)) }; s.Root.AddChild(n); n.AddChild(new MeshInstance3D { Mesh = post, MaterialOverride = paint, VisibilityRangeEnd = Far });
				var b = new Node3D { Position = new(0.2f, BoomY, 0) }; n.AddChild(b); b.AddChild(new MeshInstance3D { Mesh = Boom(2 * c.Half + 0.9f), MaterialOverride = paint, VisibilityRangeEnd = Far });
				MeshInstance3D L(float lz) { var m = new MeshInstance3D { Mesh = lamp, MaterialOverride = off, Position = new(0.13f, 2.0f, lz), VisibilityRangeEnd = Far, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; n.AddChild(m); return m; }
				s.S[e] = new Side { Boom = b, A = L(-0.27f), B = L(0.27f) }; Pose(s);
			}
		}
	}

	static void Pose(Shown s) { float d = s.Down * s.Down * (3 - 2 * s.Down); foreach (var e in s.S) if (e != null) e.Boom.Rotation = new(-UpAngle * (1 - d), 0, 0); }

	public override void _Process(double delta)
	{
		if (X == null) return; clock += delta;
		foreach (var s in all)
		{
			var c = s.C; if (s.Down != c.Down) { s.Down = MathF.Abs(s.Down - c.Down) < 0.002f ? c.Down : Mathf.Lerp(s.Down, c.Down, 1 - MathF.Exp(-(float)delta * 9)); Pose(s); }
			bool lit = c.Shut || c.Down > 0.02f, a = clock % 1 < 0.5; foreach (var e in s.S) { e.A.MaterialOverride = lit && a ? on : off; e.B.MaterialOverride = lit && !a ? on : off; }
			if (!c.Shut) { s.Ring = 0; continue; }
			if (delta > 0 && clock >= s.Ring && main.Clock.Speed > 0) { s.Ring = clock + 0.55; if (main.World.TrainsView.Sfx.Play(bell, new(c.X, c.R[0].Y + 3, c.Z), c.Down < 1 ? -8 : -17)) Rings++; }   // (softer once they are down)
		}
	}
}
