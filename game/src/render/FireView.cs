using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the forest fires (world/Fires.cs): flames on the burning cells (glowing billboards, as big as each cell burns), a tall smoke
// column over each fire and an orange glow at night, black ground where the forest burnt, and the CL-415's water: the white curtain
// when it drops and the plume while it scoops.
public partial class FireView : Node3D
{
	/// how hard and which way the wind pulls at the smoke
	public Func<Vector2> Wind;
	Fires F; Plane PL; Terrain T; MultiMesh flames, burnt; readonly List<(CpuParticles3D smoke, OmniLight3D glow)> cols = new(); CpuParticles3D curtain, plume;
	public void Init(Fires f, Plane pl, Terrain t)
	{
		F = f; PL = pl; T = t;
		// a soft flame: bright yellow at the root fading to orange and clear at the tip (a radial gradient stretched upward)
		var fg = new Gradient { Offsets = new float[] { 0, 0.35f, 0.75f, 1 }, Colors = new[] { new Color(1f, 0.92f, 0.5f, 1), new Color(1f, 0.6f, 0.15f, 0.85f), new Color(0.9f, 0.25f, 0.05f, 0.35f), new Color(0.6f, 0.1f, 0.02f, 0) } };
		var ftex = new GradientTexture2D { Gradient = fg, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.85f), FillTo = new Vector2(0.5f, 0.05f), Width = 64, Height = 128 };
		var fm = new StandardMaterial3D { AlbedoTexture = ftex, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 1f, 1f, 0.95f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY, BillboardKeepScale = true };
		flames = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = new Vector2(8, 10), CenterOffset = new Vector3(0, 5, 0), Material = fm } };
		AddChild(new MultiMeshInstance3D { Multimesh = flames, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		// burnt ground: soft-edged dark patches (a radial fade), a little larger than a cell so they run together
		var bg = new Gradient { Offsets = new float[] { 0, 0.6f, 1 }, Colors = new[] { new Color(0.07f, 0.06f, 0.05f, 0.95f), new Color(0.1f, 0.08f, 0.06f, 0.8f), new Color(0.12f, 0.1f, 0.08f, 0) } };
		var btex = new GradientTexture2D { Gradient = bg, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f), Width = 64, Height = 64 };
		burnt = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = new Vector2(Fires.Cs * 1.6f, Fires.Cs * 1.6f), Material = new StandardMaterial3D { AlbedoTexture = btex, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1 } } };
		AddChild(new MultiMeshInstance3D { Multimesh = burnt, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		CpuParticles3D P(Color c, float size, int n, float life, float up, bool emit = false) => new()
		{
			Amount = n, Lifetime = life, Direction = Vector3.Up, Spread = 15, InitialVelocityMin = up * 0.7f, InitialVelocityMax = up, Gravity = new Vector3(1.5f, 0.6f, 0.8f), ScaleAmountMin = size * 0.6f, ScaleAmountMax = size, Emitting = emit, LocalCoords = false,
			Mesh = new QuadMesh { Size = Vector2.One, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled } }
		};
		curtain = P(new Color(0.95f, 0.97f, 1f, 0.5f), 5, 300, 2.5f, 0); curtain.Direction = Vector3.Down; curtain.Gravity = new Vector3(0, -9.8f, 0); curtain.InitialVelocityMin = 2; curtain.InitialVelocityMax = 5; AddChild(curtain);
		plume = P(new Color(0.95f, 0.97f, 1f, 0.45f), 3, 120, 1.4f, 4); AddChild(plume); Speed.Fx(curtain); Speed.Fx(plume);
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Fire");
		if (F == null) return; var cam = GetViewport().GetCamera3D(); var cp = (cam?.GlobalPosition ?? Vector3.Zero) + Origin.Shift; float t = (float)Time.GetTicksMsec() / 1000f;
		var fl = new List<Transform3D>(); var bt = new List<Transform3D>();
		foreach (var f in F.List)
			foreach (var c in f.Cells.Values)
			{
				float x = (c.I + 0.5f) * Fires.Cs, z = (c.J + 0.5f) * Fires.Cs; if (new Vector2(x - cp.X, z - cp.Z).Length() > 2500) continue; float g = T.SampleH(x, z);
				if (c.St == "burn") for (int k = 0; k < 2; k++) { float s = Math.Max(0.3f, c.Int) * (0.8f + 0.3f * MathF.Sin(t * 7 + c.I * 3 + k * 2)); fl.Add(new Transform3D(Basis.FromScale(new Vector3(s, s * (1 + 0.2f * k), s)), new Vector3(x + (k - 0.5f) * 5, g, z + (k - 0.5f) * 4))); }
				else if (c.St == "burnt") bt.Add(OnSlope(x, z));
			}
		foreach (var k in F.Burnt) { float x = (k / 65536 + 0.5f) * Fires.Cs, z = (k % 65536 + 0.5f) * Fires.Cs; if (new Vector2(x - cp.X, z - cp.Z).Length() < 2500 && bt.Count < 4000) bt.Add(OnSlope(x, z)); }
		Fill(flames, fl); Fill(burnt, bt);
		// a smoke column and a glow per fire
		while (cols.Count < F.List.Count) { var s = new CpuParticles3D { Amount = 160, Lifetime = 14, Direction = Vector3.Up, Spread = 10, InitialVelocityMin = 6, InitialVelocityMax = 9, Gravity = new Vector3(2, 0.4f, 1), ScaleAmountMin = 12, ScaleAmountMax = 28, LocalCoords = false, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 25,
				Mesh = new QuadMesh { Size = Vector2.One, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.32f, 0.3f, 0.29f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled } } };
			s.Preprocess = 10; var gl = new OmniLight3D { LightColor = new Color(1f, 0.5f, 0.2f), OmniRange = 220, LightEnergy = 0 }; AddChild(Speed.Fx(s)); AddChild(gl); cols.Add((s, gl)); }
		for (int i = 0; i < cols.Count; i++)
		{
			bool on = i < F.List.Count && !F.List[i].Done; cols[i].smoke.Emitting = on; if (on && Wind != null) { var w = Wind(); cols[i].smoke.Gravity = new Vector3(w.X, 0.4f, w.Y); } cols[i].glow.LightEnergy = on ? 4 * F.List[i].H : 0;
			if (on) { var f = F.List[i]; float g = T.SampleH(f.X, f.Z); cols[i].smoke.Position = new Vector3(f.X, g + 10, f.Z); cols[i].glow.Position = new Vector3(f.X, g + 25, f.Z); }
		}
		// the water bomber's curtain and plume
		bool cl = PL != null && PL.On && PL.K == Plane.CL415;
		curtain.Emitting = cl && PL.DropT > 0; if (curtain.Emitting) { curtain.Position = PL.P + PL.Q * new Vector3(-1, -2.7f, 0); curtain.Gravity = new Vector3(PL.V.X * 0.4f, -9.8f, PL.V.Z * 0.4f); }
		plume.Emitting = cl && PL.ProbeOut > 0.5f && PL.OnWater; if (plume.Emitting) plume.Position = PL.P + PL.Q * (Plane.CL415.Probe + new Vector3(-1.5f, 0, 0));
	}
	/// a patch lying on the ground: tilted to the slope, a little above it
	Transform3D OnSlope(float x, float z)
	{
		float e = 6, hx = (T.SampleH(x + e, z) - T.SampleH(x - e, z)) / (2 * e), hz = (T.SampleH(x, z + e) - T.SampleH(x, z - e)) / (2 * e); var n = new Vector3(-hx, 1, -hz).Normalized();
		var X = new Vector3(1, hx, 0).Normalized(); var Z = X.Cross(n).Normalized(); X = n.Cross(Z);
		return new Transform3D(new Basis(X, n, -Z), new Vector3(x, T.SampleH(x, z) + 0.12f, z));
	}
	static void Fill(MultiMesh m, List<Transform3D> L) { if (m.InstanceCount < L.Count) m.InstanceCount = L.Count * 2 + 16; for (int i = 0; i < L.Count; i++) m.SetInstanceTransform(i, L[i]); m.VisibleInstanceCount = L.Count; }
}
