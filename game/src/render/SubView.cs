using System.Linq;
using Godot;
using System;

namespace Trein;

// Draws the salvage submarine (world/Sub.cs; models art/models/submarine.py and subprop.py): under way, or moored at its harbour while nobody
// steers it. The lamps are the one spot of UnderView, moved to the boat's nose, and two cones of lit water.
public partial class SubView : Node3D
{
	Main main; Sub S; Model body, prop; Node3D boat; MeshInstance3D hull, screw; ShaderMaterial mat, coneMat; Node3D cones; float lit;
	public static readonly Vector3 Prop = new(-5.55f, 0, 0), LampL = new(3.62f, 1.62f, -1.35f), LampR = new(3.62f, 1.62f, 1.35f);
	public bool Window;   // the eye is behind the window: no cones across it
	public Vector3? Parked { get; private set; } public float ParkedHd { get; private set; }

	public void Init(Main m, Sub s) { main = m; S = s; }
	void Build()
	{
		body = Models.Get("submarine"); prop = Models.Get("subprop"); if (body == null || prop == null) return; boat = new Node3D(); AddChild(boat);
		mat = (ShaderMaterial)Models.Material.Duplicate(); mat.SetShaderParameter("snow_k", 0f);
		hull = new MeshInstance3D { Mesh = body.Lods[0], MaterialOverride = mat }; screw = new MeshInstance3D { Mesh = prop.Lods[0], MaterialOverride = mat, Position = Prop }; boat.AddChild(hull); boat.AddChild(screw);
		coneMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lamp_cone.gdshader") }; cones = new Node3D(); boat.AddChild(cones);
		foreach (var l in new[] { LampL, LampR }) cones.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 2.6f, BottomRadius = 0.2f, Height = 13, RadialSegments = 24, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = coneMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(new Basis(Vector3.Back, -MathF.PI / 2 - 0.06f), l + new Vector3(6.5f, -0.4f, 0)) });
	}
	bool bigCones; Transform3D[] cone0;   // the arc lamps from the workshop: a longer beam
	/// the lamps' light: from between the two, a little down
	public Transform3D Lamp() { var f = S.Frame; var x = (f * new Vector3(1, -0.09f, 0)).Normalized(); var z = x.Cross(f.Y).Normalized(); return new Transform3D(new Basis(z, z.Cross(x), -x), S.Pos + f * new Vector3(3.6f, 1.2f, 0) - Origin.Shift); }

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Sub"); if (S == null) return; bool own = S.Gear?.Has("sub") == true, on = S.On; Parked = null;
		if (!own || S.C?.On != true) { if (boat != null) boat.Visible = false; return; }
		var cam = GetViewport()?.GetCamera3D(); if (cam == null) return; var cp = cam.GlobalPosition + Origin.Shift; Vector3 p; Basis b;
		if (on) { p = S.Pos; b = S.Frame; }
		else
		{
			S.H ??= S.Near(cp.X, cp.Z); if (S.H == null || S.Berth(S.H) is not { } q) { if (boat != null) boat.Visible = false; return; }
			ParkedHd = S.H.Rot; p = new Vector3(q.X, S.C.Height(q.X, q.Y, Coast.ShaderTime) - Sub.Draft, q.Y); Parked = p; b = new Basis(Vector3.Up, -ParkedHd) * new Basis(Vector3.Right, 0.03f * MathF.Sin((float)Coast.ShaderTime * 0.9f));
		}
		float d = p.DistanceTo(cp); if (d > 1500) { if (boat != null) boat.Visible = false; return; }
		if (boat == null) { Build(); if (boat == null) { S = null; return; } }
		boat.Visible = true; boat.Transform = new Transform3D(b, p); int l = d < 45 ? 0 : d < 140 ? 1 : 2; if (hull.Mesh != body.Lods[l]) { hull.Mesh = body.Lods[l]; screw.Mesh = prop.Lods[l]; }
		screw.Transform = new Transform3D(new Basis(Vector3.Right, S.Spin), Prop);
		float dark = on && S.Under ? 1 - UnderView.Light(S.Depth) * main.Sky.DayF : 1 - main.Sky.DayF, want = on && S.Lights ? 1 : 0; lit += (want - lit) * Math.Min(1, (float)delta * 6);
		mat.SetShaderParameter("lit", lit * (0.35f + 1.2f * dark)); if (S.BigLamps != bigCones) { bigCones = S.BigLamps; cone0 ??= cones.GetChildren().Select(q => ((Node3D)q).Transform).ToArray(); for (int i = 0; i < 2; i++) { var a = i == 0 ? LampL : LampR; cones.GetChild<Node3D>(i).Transform = bigCones ? new Transform3D(Basis.Identity, a) * new Transform3D(Basis.FromScale(new Vector3(1.45f, 1.15f, 1.15f)), Vector3.Zero) * new Transform3D(Basis.Identity, -a) * cone0[i] : cone0[i]; } } cones.Visible = lit > 0.02f && S.Under && !Window; if (cones.Visible) coneMat.SetShaderParameter("strength", 0.16f * lit * dark);
	}
}
