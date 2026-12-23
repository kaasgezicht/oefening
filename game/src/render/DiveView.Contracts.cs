using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// What a contract looks like down there (world/Contracts.cs): lamps at the piers to look at, a whale under a net with four ropes and red floats, a wagon with
// air bags. The crate is a find like any other. And what goes its own way afterwards.
public partial class DiveView
{
	Node3D jobN; Contracts.Job jobOf; Car jobCar; ShaderMaterial whaleMat, netMat; static ArrayMesh whaleMesh; readonly MeshInstance3D[] net = new MeshInstance3D[4]; readonly List<(MeshInstance3D ball, MeshInstance3D line, MeshInstance3D ring)> spots = new(); readonly Dictionary<Contracts.Freed, (Node3D n, Car c)> going = new(); readonly List<Contracts.Freed> goneF = new(); StandardMaterial3D red, amber, green; SphereMesh floatMesh; TorusMesh ringMesh; float whaleClock; OmniLight3D look;
	public bool JobDrawn => jobN != null; public int JobSpots => spots.Count; public int Freed => going.Count; public int NetParts { get { int n = 0; if (jobN != null && jobOf?.Kind == "whale") foreach (var q in net) if (q.Visible) n++; return n; } }
	static Basis Yaw(float r) => new(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r)));

	Node3D WhaleNode(bool netted)
	{
		whaleMesh ??= MonsterView.OldWhale(out _); if (whaleMat == null) { whaleMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/whale.gdshader") }; netMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/whalenet.gdshader") }; }
		var box = new Aabb(new Vector3(-10, -5, -7), new Vector3(20, 10, 14)); var n = new Node3D(); n.AddChild(new MeshInstance3D { Mesh = whaleMesh, MaterialOverride = whaleMat, CustomAabb = box, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); if (netted) for (int i = 0; i < 4; i++) n.AddChild(net[i] = new MeshInstance3D { Mesh = NetMesh(i), MaterialOverride = netMat, CustomAabb = box, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); return n;
	}
	// the whale's body, a little wider: half width, above and below its middle, along x (MonsterView.OldWhale)
	static readonly float[] BX = { 1.6f, -1.0f, -3.6f, -5.8f, -7.2f }, BW = { 2.06f, 1.72f, 1.05f, 0.50f, 0.24f }, BU = { 1.72f, 1.58f, 1.10f, 0.66f, 0.36f }, BL = { 1.95f, 1.55f, 0.95f, 0.52f, 0.28f };
	static Vector3 Hull(float x, float a, float off)
	{
		int i = 0; while (i < 3 && BX[i + 1] > x) i++; float k = Math.Clamp((x - BX[i]) / (BX[i + 1] - BX[i]), -0.4f, 1), c = MathF.Cos(a), s = MathF.Sin(a); float V(float[] f) => Mathf.Lerp(f[i], f[i + 1], k); return new Vector3(x, (c > 0 ? V(BU) : V(BL)) * c + c * off, V(BW) * s + s * off);
	}
	/// a quarter of the net: front or back half, left or right side; it goes with its rope
	static ArrayMesh NetMesh(int q)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); float x0 = q < 2 ? 1.9f : -2.7f, len = 4.6f, side = q % 2 == 0 ? -1 : 1; const int A = 7, B = 7; var green = new Color("3f9c86"); var pale = new Color("d9c48a");
		Vector3 P(float i, float j) => Hull(x0 - len * i / A, side * MathF.PI * j / B, 0.10f + 0.05f * MathF.Sin(i * 2.1f + j * 1.7f));
		void Rope(Vector3 a, Vector3 b, float r, Color c) { var d = (b - a).Normalized(); var u = (MathF.Abs(d.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(d).Normalized(); var v = d.Cross(u); for (int k = 0; k < 4; k++) { float f = k * MathF.PI / 2, g = f + MathF.PI / 2; var n0 = u * MathF.Cos(f) + v * MathF.Sin(f); var n1 = u * MathF.Cos(g) + v * MathF.Sin(g); foreach (var (p, n) in new[] { (a, n0), (b, n0), (b, n1), (a, n0), (b, n1), (a, n1) }) { st.SetColor(c); st.SetNormal(n); st.AddVertex(p + n * r); } } }
		for (int i = 0; i <= A; i++) for (int j = 0; j < B; j++) Rope(P(i, j), P(i, j + 1), i == 0 && q < 2 || i == A && q > 1 ? 0.07f : 0.035f, i == 0 && q < 2 || i == A && q > 1 ? pale : green); for (int j = 0; j <= B; j++) for (int i = 0; i < A; i++) Rope(P(i, j), P(i + 1, j), 0.035f, green); return st.Commit();
	}
	static readonly float[] KnotX = { 1.4f, 1.4f, -4.4f, -4.4f };
	void Contract(float dt)
	{
		var J = D.Jobs; if (J == null) return; var cam = GetViewport()?.GetCamera3D(); if (cam == null) return; var c = cam.GlobalPosition + Origin.Shift; bool low = c.Y < D.C.Level + 60; var m = J.M is { Kind: not "cargo" } q0 && low && Close(q0, c) ? J.M : null; float t = (float)Coast.ShaderTime;
		if (jobOf != m) { jobN?.QueueFree(); jobN = null; jobCar = null; spots.Clear(); look = null; jobOf = m; if (m != null) BuildJob(m); }
		if (m == null && J.Going.Count == 0 && going.Count == 0) return; whaleClock += dt * 0.55f; whaleMat?.SetShaderParameter("clock", whaleClock); netMat?.SetShaderParameter("clock", whaleClock);
		if (m != null)
		{
			if (jobCar != null) Swell(jobCar, m.P[0].K, t, 2.7f, WagonBags);
			for (int i = 0; i < spots.Count; i++)
			{
				var p = m.P[i]; var (ball, line, ring) = spots[i]; float bob = 0.12f * MathF.Sin(t * 1.5f + i * 2); bool whale = m.Kind == "whale";
				if (whale) { ball.Visible = line.Visible = net[i].Visible = !p.Done; var knot = new Vector3(m.X, m.Y, m.Z) + Yaw(m.Rot) * Hull(KnotX[i], (i % 2 == 0 ? -1 : 1) * 1.9f, 0.15f); Span(line, p.At + Vector3.Down * 1.2f, knot); ball.Position = p.At + Vector3.Up * (0.7f + bob); float near = J.Aim == p ? 1.25f : 1; ball.Scale = Vector3.One * near; }
				else { ball.MaterialOverride = ring.MaterialOverride = p.Done ? green : amber; float r = 1 + 0.06f * MathF.Sin(t * 2 + i) + (J.Aim == p ? 0.18f : 0); ring.Basis = (new Basis(Vector3.Up, t * 0.6f) * new Basis(Vector3.Right, MathF.PI / 2)).Scaled(Vector3.One * r); }
			}
			if (look != null) { look.Visible = J.Working && J.Aim != null; if (look.Visible) { var a = J.Aim; var on = M2(a); look.Position = on + new Vector3(3.2f * MathF.Cos(a.K * 9), 3.5f * MathF.Sin(a.K * 6.3f), 3.2f * MathF.Sin(a.K * 9)); } }
		}
		foreach (var g in J.Going) if (!going.ContainsKey(g)) { Car car = null; Node3D n; if (g.Kind == "whale") n = WhaleNode(false); else { n = new Node3D(); car = MakeCar(n, "oreWagon"); } AddChild(n); going[g] = (n, car); }
		goneF.Clear(); foreach (var (g, q) in going) { if (!J.Going.Contains(g)) { goneF.Add(g); continue; } bool w = g.Kind == "whale"; q.n.Transform = new Transform3D(Yaw(g.Rot) * new Basis(Vector3.Back, w ? 0.22f * Math.Min(1, g.T / 4) * (g.At.Y < D.C.Level - 6 ? 1 : 0.2f) : 0.05f * MathF.Sin(t * 0.7f)) * new Basis(Vector3.Right, 0.06f * MathF.Sin(t * 0.9f)), g.At); if (q.c != null) Swell(q.c, 1.3f, t, 2.7f, WagonBags); if (w) whaleClock += dt * 0.25f; }
		foreach (var g in goneF) { going[g].n.QueueFree(); going.Remove(g); }
	}
	/// the pier itself, from its marker
	Vector3 M2(Contracts.Point p) => D.Jobs.Net?.NearestOnTrack(p.X, p.Z, Contracts.Beside + 2) is { } q && TrackGeo.Point(q.seg, q.t) is var o ? new Vector3(Mathf.Lerp(p.X, o.x, 0.35f), p.Y, Mathf.Lerp(p.Z, o.z, 0.35f)) : p.At;
	const float WagonBags = -0.6f;
	static bool Close(Contracts.Job m, Vector3 c) { foreach (var p in m.P) if (new Vector2(p.X - c.X, p.Z - c.Z).LengthSquared() < 260 * 260) return true; return false; }
	void BuildJob(Contracts.Job m)
	{
		if (red == null) { StandardMaterial3D M(string c, float e) { var k = new Color(c); return new StandardMaterial3D { AlbedoColor = k, Roughness = 0.6f, EmissionEnabled = true, Emission = k, EmissionEnergyMultiplier = e, DisableFog = e > 0.5f }; } red = M("e0483a", 0.7f); amber = M("ffb648", 0.9f); green = M("7fe08a", 0.6f); floatMesh = new SphereMesh { Radius = 0.55f, Height = 1.1f, RadialSegments = 18, Rings = 10 }; ringMesh = new TorusMesh { InnerRadius = 1.25f, OuterRadius = 1.5f, Rings = 32, RingSegments = 8 }; }
		AddChild(jobN = new Node3D { Name = "contract" }); if (m.Kind == "wagon") { var n = new Node3D { Transform = new Transform3D(Yaw(m.Rot) * new Basis(Vector3.Right, 0.13f) * new Basis(Vector3.Back, 0.07f), new Vector3(m.X, m.Y - 0.25f, m.Z)) }; jobN.AddChild(n); jobCar = MakeCar(n, "oreWagon"); return; }
		if (m.Kind == "whale") { var w = WhaleNode(true); w.Transform = new Transform3D(Yaw(m.Rot), new Vector3(m.X, m.Y, m.Z)); jobN.AddChild(w); } MeshInstance3D Put(Mesh mesh, Material a) { var n = new MeshInstance3D { Mesh = mesh, MaterialOverride = a, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; jobN.AddChild(n); return n; } if (ropeMesh == null) MakeBags();
		foreach (var p in m.P) { bool whale = m.Kind == "whale"; var ball = Put(floatMesh, whale ? red : amber); var line = whale ? Put(ropeMesh, rope) : null; MeshInstance3D ring = null; ball.Position = p.At; if (!whale) { ring = Put(ringMesh, amber); ring.Transform = new Transform3D(new Basis(Vector3.Right, MathF.PI / 2), p.At); ball.Scale = Vector3.One * 0.6f; } spots.Add((ball, line, ring)); }
		if (m.Kind == "piers") jobN.AddChild(look = new OmniLight3D { LightColor = new Color(1, 0.9f, 0.7f), LightEnergy = 3, OmniRange = 9, ShadowEnabled = false, Visible = false });
	}
	/// the arm reaches for the rope, or brings the air hose to the wagon
	void JobArm(double delta) { var a = D.Jobs.Aim; if (a == null || D.Jobs.M.Kind == "piers") { claw.Visible = false; return; } t += delta; Reach(delta, a.At + (D.Jobs.M.Kind == "whale" ? Vector3.Up * 0.2f + new Vector3(0.12f * MathF.Sin((float)t * 9), 0, 0) : Vector3.Up * 0.5f)); }
}
