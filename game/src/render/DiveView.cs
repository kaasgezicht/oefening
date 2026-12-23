using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws what lies on the sea floor near the submarine (world/Dive.cs; models art/models/finds.py), a twinkle over each, and the claw.
public partial class DiveView : Node3D
{
	Main main; Dive D; readonly Dictionary<Dive.Item, (MeshInstance3D m, MeshInstance3D g)> shown = new(); readonly List<Dive.Item> gone = new(); ShaderMaterial mat, glint; QuadMesh quad; Node3D claw; MeshInstance3D upper, lower, wrist; readonly MeshInstance3D[] fingers = new MeshInstance3D[3]; double t;
	public int Shown => shown.Count;
	public void Init(Main m, Dive d) { main = m; D = d; }
	void Build()
	{
		_ = Models.Get("submarine"); mat = (ShaderMaterial)Models.Material.Duplicate(); mat.SetShaderParameter("snow_k", 0f); glint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glint.gdshader") }; quad = new QuadMesh { Size = Vector2.One };
		var brass = new StandardMaterial3D { AlbedoColor = new Color(0.80f, 0.60f, 0.26f), Roughness = 0.55f, Metallic = 0.2f }; var dark = new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.20f, 0.22f), Roughness = 0.6f }; claw = new Node3D { Visible = false }; AddChild(claw);
		MeshInstance3D Part(Mesh m, Material a) { var q = new MeshInstance3D { Mesh = m, MaterialOverride = a, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; claw.AddChild(q); return q; }
		CylinderMesh Bar(float r, float r2) => new() { TopRadius = r2, BottomRadius = r, Height = 1, RadialSegments = 12, Rings = 1 }; upper = Part(Bar(0.15f, 0.13f), brass); lower = Part(Bar(0.11f, 0.09f), dark); wrist = Part(new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 14, Rings = 8 }, brass); for (int i = 0; i < 3; i++) fingers[i] = Part(Bar(0.07f, 0.03f), brass);
	}
	static void Span(MeshInstance3D m, Vector3 a, Vector3 b) { var y = b - a; float l = Math.Max(0.01f, y.Length()); y /= l; var x = (MathF.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(y).Normalized(); m.Transform = new Transform3D(new Basis(x, y * l, x.Cross(y)), (a + b) / 2); }

	public override void _Process(double delta)
	{
		if (D?.S == null) return; Wrecks(delta); Contract(main.Clock.Speed > 0 ? (float)Math.Min(delta, 0.05) : 0); if (cars.Count > 0 || rising.Count > 0 || D.Lifts.Count > 0) Bags((float)delta); else if (main.World.UnderView is { Lit: > 0 } uv) uv.Lit = 0; if (!D.S.On) { if (shown.Count > 0) Clear(); if (claw != null) claw.Visible = false; return; }
		using var __prof = Prof.S("Sub"); if (claw == null) Build(); var cam = GetViewport()?.GetCamera3D(); if (cam == null) return; var c = cam.GlobalPosition + Origin.Shift;
		// the finds near the eye
		foreach (var i in D.Near) if (!shown.ContainsKey(i) && i.Pos.DistanceSquaredTo(c) < 90 * 90)
			{
				var m = Models.Get("find_" + i.F.Model); if (m == null) continue; float s = i.F.Size > 1 ? 1.35f : 1; bool tilt = i.F.Model is "jar" or "barrel" or "anchor" or "bell"; var b = new Basis(Vector3.Up, i.Rot) * new Basis(Vector3.Back, tilt ? 0.35f + 0.5f * (i.Rot % 1) : 0.08f);
				var n = new MeshInstance3D { Mesh = m.Lods[0], MaterialOverride = mat, Transform = new Transform3D(b.Scaled(Vector3.One * s), i.Pos + Vector3.Down * 0.1f) }; AddChild(n); var g = new MeshInstance3D { Mesh = quad, MaterialOverride = glint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = i.Pos + Vector3.Up * 1.1f, CustomAabb = new Aabb(-Vector3.One, Vector3.One * 2) }; AddChild(g); shown[i] = (n, g);
			}
		bool below = main.World.UnderView?.On == true; gone.Clear(); foreach (var (i, q) in shown) { if (i == D.Carry) { q.g.Visible = false; continue; } float d = i.Pos.DistanceTo(c); if (d > 100 || !D.Near.Contains(i)) { gone.Add(i); continue; } var lods = Models.Get("find_" + i.F.Model).Lods; var w = lods[d < 22 ? 0 : Math.Min(1, lods.Length - 1)]; if (q.m.Mesh != w) q.m.Mesh = w; q.g.Visible = below; }
		foreach (var i in gone) { shown[i].m.QueueFree(); shown[i].g.QueueFree(); shown.Remove(i); }
		// the claw: from under the nose with an elbow to the thing, and back with it
		if (D.Cutting) { Cut(delta); return; } if (D.Filling && D.RoofAt != null) { Hose(delta); return; } if (D.Jobs?.Working == true) { JobArm(delta); return; } if (sparks != null) { sparks.Visible = false; torch.Visible = false; }
		var it = D.Carry ?? D.Item0; bool on = D.Arm > 0.001f; claw.Visible = on; if (!on) { t = 0; return; } t += delta; var root = D.Root; float k = Mathf.SmoothStep(0, 1, D.Arm);
		var rest = root + D.S.Frame * new Vector3(0.7f, -0.35f, 0); var goal = it != null ? it.Pos + Vector3.Up * 1.15f : rest; var tip = rest.Lerp(goal, k); var mid = (root + tip) / 2 + D.S.Frame * new Vector3(0.5f, 0.9f, 0) * (1 - 0.6f * k); Span(upper, root, mid); Span(lower, mid, tip); wrist.Position = tip; float open = D.Carry != null ? 0.34f : 0.75f;
		for (int i = 0; i < 3; i++) { float a = i * MathF.Tau / 3 + 0.5f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); Span(fingers[i], tip, tip + o * open * 0.8f + Vector3.Down * 0.65f); }
		if (D.Carry != null && shown.TryGetValue(D.Carry, out var held)) held.m.Position = tip + Vector3.Down * 1.35f;
	}
	// ---- the wrecks only the submarine finds (Dive.Sites with Own): drawn near the eye while it is close to the water
	readonly Dictionary<Dive.Site, Node3D> wrecks = new(); double wreckT; public int Wrecked => wrecks.Count;
	void Wrecks(double delta)
	{
				if ((wreckT -= delta) > 0) return; wreckT = 0.3; var cam = GetViewport()?.GetCamera3D(); if (cam == null) return; var c = cam.GlobalPosition + Origin.Shift; bool low = c.Y < D.C.Level + 60;
		foreach (var s in D.Sites)
		{
			if (!s.Own) continue; float d = new Vector2(s.X - c.X, s.Z - c.Z).Length(); bool has = wrecks.TryGetValue(s, out var n);
			if (has && (d > 340 || !low)) { n.QueueFree(); wrecks.Remove(s); cars.Remove((s, 0)); cars.Remove((s, 1)); continue; } if (!has && low && d < 300) { AddChild(n = Wreck(s)); wrecks[s] = n; has = true; }
			if (has && s.Ship) { if (n.GetNodeOrNull<Node3D>("hatch") is { } h) { bool open = !s.Shut; h.Transform = open ? h.Transform.InterpolateWith(Aside, 0.12f) : Transform3D.Identity; if (open) wreckT = Math.Min(wreckT, h.Transform.IsEqualApprox(Aside) ? 0.3 : 0.02); } if (n.GetNodeOrNull<Node3D>("loco") is { } l) l.Visible = !s.Open || s.HasLoco && s.Items.Exists(q => Array.IndexOf(Dive.Loco, q.F.Id) >= 0); }
		}
		if (wrecks.Count > 0) { goneW.Clear(); foreach (var s in wrecks.Keys) if (!D.Sites.Contains(s)) goneW.Add(s); foreach (var s in goneW) { wrecks[s].QueueFree(); wrecks.Remove(s); cars.Remove((s, 0)); cars.Remove((s, 1)); } }
	}
	readonly List<Dive.Site> goneW = new();
	// the opened hatch leans against the ship's side, on the sea floor
	static readonly Transform3D Aside = new(new Basis(Vector3.Right, 0.95f), new Vector3(0, -1.25f, 4.8f));
	Node3D Wreck(Dive.Site s)
	{
		var w = s.W; float r = w.Rot; var bas = new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))) * new Basis(Vector3.Back, w.Pitch) * new Basis(Vector3.Right, w.Roll); var at = new Transform3D(bas, new Vector3(w.X, w.Y, w.Z)); if (!s.Ship && !s.Ferry) return WebModels.Building(w.Kind, at, w.Hash);
		var root = new Node3D { Name = "freighter", Transform = at }; if (mat == null) { _ = Models.Get("submarine"); mat = (ShaderMaterial)Models.Material.Duplicate(); mat.SetShaderParameter("snow_k", 0f); }
		Node3D Part(string name, string id, params float[] till) { var h = new Node3D { Name = id }; root.AddChild(h); var m = Models.Get(name); if (m == null) return h; float from = 0; for (int l = 0; l < m.Lods.Length && l < till.Length; l++) { h.AddChild(new MeshInstance3D { Mesh = m.Lods[l], MaterialOverride = mat, VisibilityRangeBegin = from, VisibilityRangeEnd = till[l], CastShadow = l == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }); from = till[l]; } return h; }
		if (s.Ferry) { Part("freighter_ferry", "hull", 60, 120, 340); Ferry(root, s); return root; }
		Part("freighter", "hull", 60, 120, 340); Part("freighter_hatch", "hatch", 50, 110, 340); if (WebModels.Get("loco") is { } lm) { var l = WebModels.Place("loco", new Transform3D(new Basis(Vector3.Right, -0.06f), new Vector3(-6, Dive.HoldFloor - lm.Box.Position.Y - 0.1f, -3.1f))); l.Name = "loco"; root.AddChild(l); } return root;
	}
	/// the cutting torch: the arm reaches for the hatch's rim and goes along it, with a small light and sparks
	Node3D sparks; OmniLight3D torch; readonly MeshInstance3D[] bits = new MeshInstance3D[14];
	void Cut(double delta)
	{
		if (D.Hatch == null) return; if (sparks == null) { sparks = new Node3D(); AddChild(sparks); var m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.86f, 0.5f), EmissionEnabled = true, Emission = new Color(1, 0.7f, 0.3f) }; for (int i = 0; i < bits.Length; i++) { bits[i] = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 6, Rings = 3 }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; sparks.AddChild(bits[i]); } torch = new OmniLight3D { LightColor = new Color(1, 0.72f, 0.4f), OmniRange = 9, LightEnergy = 2 }; AddChild(torch); }
		t += delta; var root = D.Root; float a = D.Hatch.Cut * MathF.Tau; var tip = D.HatchAt + new Vector3(MathF.Cos(a) * 1.3f, 0.15f, MathF.Sin(a) * 1.3f); var mid = (root + tip) / 2 + D.S.Frame * new Vector3(0.6f, 0.7f, 0); claw.Visible = sparks.Visible = torch.Visible = true; Span(upper, root, mid); Span(lower, mid, tip); wrist.Position = tip + Vector3.Up * 0.2f; for (int i = 0; i < 3; i++) Span(fingers[i], tip + Vector3.Up * 0.2f, tip);
		torch.Position = tip + Vector3.Up * 0.5f; torch.LightEnergy = 1.7f + 0.5f * MathF.Sin((float)t * 23) * MathF.Sin((float)t * 7); for (int i = 0; i < bits.Length; i++) { float q = (float)(t * 1.3 + i * 0.37) % 1, b = i * 2.4f + (int)(t * 1.3 + i * 0.37) * 1.7f; bits[i].Position = tip + new Vector3(MathF.Cos(b) * q * 1.3f, 1.5f * q - 1.9f * q * q, MathF.Sin(b) * q * 1.3f); bits[i].Scale = Vector3.One * (1.2f - q); }
	}
	/// the arm with the air hose, from bag to bag
	void Hose(double delta)
	{
		t += delta; if (sparks != null) { sparks.Visible = false; torch.Visible = false; } var root = D.Root; var c = D.CoachAt(D.RoofAt, D.Roof); var b = Turn(D.RoofAt); int i = Math.Min(3, (int)(D.Fill[D.Roof] * 4)); var tip = c + b * new Vector3(i < 2 ? -3.4f : 3.4f, 4.3f, i % 2 == 0 ? -0.8f : 0.8f); Reach(delta, tip);
	}
	void Reach(double delta, Vector3 tip)
	{
		if (sparks != null) { sparks.Visible = false; torch.Visible = false; } var root = D.Root; if (tip.DistanceTo(root) > 7) tip = root + (tip - root).Normalized() * 7; if (hose == default) hose = root; hose = hose.Lerp(tip, 1 - MathF.Exp(-(float)delta * 5)); if (hose.DistanceTo(root) > 9) hose = root;
		var mid = (root + hose) / 2 + D.S.Frame * new Vector3(0.5f, 0.6f, 0); claw.Visible = true; Span(upper, root, mid); Span(lower, mid, hose); wrist.Position = hose; for (int k = 0; k < 3; k++) { float a = k * MathF.Tau / 3; Span(fingers[k], hose, hose + new Vector3(MathF.Cos(a) * 0.25f, -0.45f, MathF.Sin(a) * 0.25f)); }
	}
	Vector3 hose;
	void Clear() { foreach (var q in shown.Values) { q.m.QueueFree(); q.g.QueueFree(); } shown.Clear(); }
}
