using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The royal train on the sunken ferry (world/Dive.Ferry.cs): two coaches with their lamps still on, four air bags on each that swell while they are filled, and the coach on its way up.
public partial class DiveView
{
	class Car { public Node3D N; public readonly MeshInstance3D[] Bag = new MeshInstance3D[4], Rope = new MeshInstance3D[4]; }
	readonly Dictionary<(Dive.Site, int), Car> cars = new(); readonly Dictionary<Dive.Lift, (Node3D n, Car c)> rising = new(); readonly List<Dive.Lift> goneL = new(); StandardMaterial3D bagRed, bagYellow, rope; SphereMesh bagMesh; CylinderMesh ropeMesh;
	public int Rising => rising.Count; public float BagsOf(Dive.Site s, int k) => cars.TryGetValue((s, k), out var c) && IsInstanceValid(c.N) && c.Bag[0].Visible ? c.Bag[0].Scale.X : 0;
	static Basis Turn(Dive.Site s) { float r = s.W.Rot; return new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))); }

	void MakeBags()
	{
		StandardMaterial3D M(Color c) => new() { AlbedoColor = c, Roughness = 0.55f, RimEnabled = true, Rim = 0.35f }; bagRed = M(new Color("d8473a")); bagYellow = M(new Color("f6c23c")); rope = M(new Color("6b5236")); bagMesh = new SphereMesh { Radius = 1, Height = 2.25f, RadialSegments = 20, Rings = 12 }; ropeMesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 1, RadialSegments = 6, Rings = 1 };
	}
	Car MakeCar(Node3D root, string model = "coachRoyal")
	{
		if (bagMesh == null) MakeBags();
		var c = new Car { N = root }; if (WebModels.Get(model) != null) root.AddChild(WebModels.Place(model, Transform3D.Identity, new Color(0, 1, 0, 0)));
		for (int i = 0; i < 4; i++) { root.AddChild(c.Bag[i] = new MeshInstance3D { Mesh = bagMesh, MaterialOverride = i is 0 or 3 ? bagRed : bagYellow, Visible = false }); root.AddChild(c.Rope[i] = new MeshInstance3D { Mesh = ropeMesh, MaterialOverride = rope, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); }
		return c;
	}
	/// k: how full (above 1: they swell on the way up, where the water presses less)
	static void Swell(Car c, float k, float t, float hx = 5, float up = 0)
	{
		for (int i = 0; i < 4; i++)
		{
			bool on = k > 0.02f; c.Bag[i].Visible = c.Rope[i].Visible = on; if (!on) continue; float r = 1.45f * MathF.Pow(k, 0.45f), x = i < 2 ? -hx : hx, z = i % 2 == 0 ? -1.5f : 1.5f; var foot = new Vector3(x, 2.6f + up, z * 0.97f); var top = new Vector3(x + 0.15f * MathF.Sin(t * 1.1f + i), 3.9f + up + r * 1.1f + 0.5f * Math.Min(1, k), z * (1 + 0.18f * k) + 0.12f * MathF.Sin(t * 0.9f + i * 2));
			c.Bag[i].Transform = new Transform3D(Basis.FromScale(new Vector3(r, r * (1.02f + 0.03f * MathF.Sin(t * 2.3f + i)), r)), top); Span(c.Rope[i], foot, top + Vector3.Down * r * 0.9f);
		}
	}
	/// a warm light without shadows (few, and only while the wreck is drawn)
	static OmniLight3D Warm(Vector3 at, float range, float energy) => new() { Position = at, LightColor = new Color(1, 0.78f, 0.48f), OmniRange = range, LightEnergy = energy, OmniAttenuation = 1.1f, ShadowEnabled = false, DistanceFadeEnabled = true, DistanceFadeBegin = 130, DistanceFadeLength = 40 };
	void Ferry(Node3D root, Dive.Site s)
	{
		// the lamps of the party still burn (places: art/models/freighter.py, train_deck)
		var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.86f, 0.55f), DisableFog = true }; var ball = new SphereMesh { Radius = 0.34f, Height = 0.68f, RadialSegments = 14, Rings = 8 };
		for (int i = 0; i < 8; i++) if (i != 5) root.AddChild(new MeshInstance3D { Mesh = ball, MaterialOverride = glow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(-13.5f + i / 2 * 8, Dive.Deck + 4.85f, i % 2 == 0 ? -5.6f : 5.6f) });
		foreach (var (x, z) in new[] { (-9.5f, 4.6f), (6.5f, 4.6f), (-1.5f, -4.6f), (16f, 0f) }) root.AddChild(Warm(new Vector3(x, Dive.Deck + 5.6f, z), 24, 2.6f));
		Cars(root, s);
	}
	void Cars(Node3D root, Dive.Site s) { for (int k = 0; k < 2; k++) { var n = new Node3D { Name = "coach" + k, Position = new Vector3(Dive.CoachU[k], Dive.Deck + 0.33f, 0) }; root.AddChild(n); cars[(s, k)] = MakeCar(n); } }
	/// every frame: the bags while they are filled, and the coaches that rise
	void Bags(float dt)
	{
		// its lamps light the water: you see further the nearer you are
		if (main.World.UnderView is { } uw) { float near = 1e9f; foreach (var (s, _) in cars.Keys) near = Math.Min(near, new Vector2(s.X - D.S.X, s.Z - D.S.Z).Length() + MathF.Abs(D.S.Y - s.Y) * 0.8f); uw.Lit = D.S.On ? 88 * Mathf.SmoothStep(0, 1, Math.Clamp((135 - near) / 75, 0, 1)) : 0; }
		float t = (float)Coast.ShaderTime; foreach (var ((s, k), c) in cars) if (IsInstanceValid(c.N)) { bool there = (s.Raised >> k & 1) == 0; c.N.Visible = there; if (there) Swell(c, D.Fill[k], t); }
		foreach (var l in D.Lifts) if (!rising.ContainsKey(l)) { var n = new Node3D(); AddChild(n); n.AddChild(Warm(new Vector3(0, 7.5f, 3.5f), 16, 2f)); rising[l] = (n, MakeCar(n)); }
		goneL.Clear(); foreach (var (l, q) in rising) { if (!D.Lifts.Contains(l)) { goneL.Add(l); continue; } float up = Math.Min(l.Rise, D.C.Level - l.At.Y - Dive.Deck - 3), sway = l.Free ? Math.Min(1, l.Rise / 12) : 0; q.n.Transform = new Transform3D(Turn(l.At) * new Basis(Vector3.Right, 0.05f * sway * MathF.Sin(t * 0.8f)) * new Basis(Vector3.Back, 0.06f * sway * MathF.Sin(t * 0.55f + 1)), D.CoachAt(l.At, l.K) + Vector3.Up * (up + (l.Free ? 0 : 0.06f * MathF.Sin(t * 2)))); Swell(q.c, 1 + 0.9f * Math.Min(1, l.Rise / 160), t); }
		foreach (var l in goneL) { rising[l].n.QueueFree(); rising.Remove(l); }
	}
}
