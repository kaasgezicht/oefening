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
		if (D?.S == null) return; if (!D.S.On) { if (shown.Count > 0) Clear(); if (claw != null) claw.Visible = false; return; }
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
		var it = D.Carry ?? D.Item0; bool on = D.Arm > 0.001f; claw.Visible = on; if (!on) { t = 0; return; } t += delta; var root = D.Root; float k = Mathf.SmoothStep(0, 1, D.Arm);
		var rest = root + D.S.Frame * new Vector3(0.7f, -0.35f, 0); var goal = it != null ? it.Pos + Vector3.Up * 1.15f : rest; var tip = rest.Lerp(goal, k); var mid = (root + tip) / 2 + D.S.Frame * new Vector3(0.5f, 0.9f, 0) * (1 - 0.6f * k); Span(upper, root, mid); Span(lower, mid, tip); wrist.Position = tip; float open = D.Carry != null ? 0.34f : 0.75f;
		for (int i = 0; i < 3; i++) { float a = i * MathF.Tau / 3 + 0.5f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); Span(fingers[i], tip, tip + o * open * 0.8f + Vector3.Down * 0.65f); }
		if (D.Carry != null && shown.TryGetValue(D.Carry, out var held)) held.m.Position = tip + Vector3.Down * 1.35f;
	}
	void Clear() { foreach (var q in shown.Values) { q.m.QueueFree(); q.g.QueueFree(); } shown.Clear(); }
}
