using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the rescue work (world/Rescue.cs): the hook on its cable from the hoist, the people to lift (the web's toy figures: lying on
// the slope, waving, swimming in the swell), the upturned boat, the supply crate with its red cross, the ring it must stand in, and a
// smoke column over the site.
public partial class RescueView : Node3D
{
	Rescue RS; MeshInstance3D hook, cable, crate, ring; Node3D boat; CpuParticles3D smoke; readonly List<MultiMeshInstance3D> people = new();
	public void Init(Rescue r)
	{
		RS = r; var white = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.9f, 0.88f) };
		hook = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f, Material = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.45f, 0.1f) } }, Visible = false }; AddChild(hook);
		cable = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 1, Material = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.1f, 0.1f) } }, Visible = false }; AddChild(cable);
		crate = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 1.6f, 1.6f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.9f, 0.84f) } }, Visible = false };
		crate.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.62f, 0.4f, 1.0f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.1f, 0.08f) } } });
		crate.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.62f, 1.0f, 0.4f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.1f, 0.08f) } } }); AddChild(crate);
		ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 11.4f, OuterRadius = 12.2f, Material = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.2f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } }, Visible = false }; AddChild(ring);
		boat = WebModels.Building("fishBoatB", Transform3D.Identity, 0.5f) ?? new Node3D(); boat.Visible = false; AddChild(boat);
		smoke = new CpuParticles3D { Amount = 80, Lifetime = 9, Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 2.5f, InitialVelocityMax = 3.5f, Gravity = new Vector3(0.4f, 0.2f, 0.2f),
			ScaleAmountMin = 3, ScaleAmountMax = 7, Emitting = false, Mesh = new QuadMesh { Size = new Vector2(1, 1), Material = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.36f, 0.12f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled } } };
		AddChild(Speed.Fx(smoke));
		for (int i = 0; i < 3; i++) { var p = WebModels.Place(i == 2 ? "pp_woman" : "pp_man", Transform3D.Identity, new Color(0.3f + i * 0.2f, 0.02f, 22, 0), moves: true); if (p == null) continue; p.Visible = false; AddChild(p); people.Add(p); }
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Rescue");
		if (RS == null) return; var PL = RS.PL; bool flying = PL != null && PL.On && PL.K == Plane.Heli;
		// the hook and its cable
		hook.Visible = cable.Visible = flying && RS.WL > 0.05f;
		if (hook.Visible) { var A = PL.P + PL.Q * Rescue.Hoist; hook.Position = RS.Hook; var d = RS.Hook - A; float L = d.Length(); cable.Position = (A + RS.Hook) / 2; cable.Basis = L > 0.01f ? new Basis(Quaternion.FromEuler(Vector3.Zero)).Scaled(Vector3.One) : Basis.Identity; cable.Transform = new Transform3D(BasisUp(d.Normalized()).Scaled(new Vector3(1, L, 1)), (A + RS.Hook) / 2); }
		var m = RS.M; foreach (var p in people) p.Visible = false; crate.Visible = ring.Visible = boat.Visible = false; smoke.Emitting = false; if (m == null) return;
		int k = 0;
		foreach (var t in m.T)
		{
			if (t.Kind == "boat") { boat.Visible = true; float y = RS.WaveY(t) + 0.6f; boat.Transform = new Transform3D(new Basis(Vector3.Up, -t.Rot) * new Basis(Vector3.Right, MathF.PI), new Vector3(t.X, y, t.Z)); continue; }
			if (t.Crate) { crate.Visible = !t.Inside; crate.Position = new Vector3(t.X, t.Y + 0.8f, t.Z); continue; }
			if (t.Aboard || k >= people.Count) continue; var pm = people[k++]; pm.Visible = true;
			float py = t.Swim && !t.Hooked ? RS.WaveY(t) - 1.1f : t.Y;
			var b = t.Kind == "lying" && !t.Hooked ? new Basis(Vector3.Back, MathF.PI / 2) : Basis.Identity;
			pm.Transform = new Transform3D(b, new Vector3(t.X, py + (t.Kind == "lying" && !t.Hooked ? 0.25f : 0), t.Z));
			pm.Multimesh.SetInstanceCustomData(0, new Color(0.3f + k * 0.2f, t.Wave ? 0.92f : 0.02f, 22, t.Swim ? 3 : 0));   // pose 9: flag up (waving); swimmers paddle
		}
		var site = m.T[0]; smoke.Emitting = !site.Dropped && m.Type != "supply"; smoke.Position = new Vector3(site.X + 2, (site.Swim || site.Kind == "boat" ? RS.WaveY(site) : site.Y) + 0.5f, site.Z + 2);
		if (m.Type == "supply") { ring.Visible = true; ring.Position = new Vector3(m.X, m.Y + 0.15f, m.Z); }
	}
	static Basis BasisUp(Vector3 dir) { var up = dir; var x = up.Cross(Vector3.Forward); if (x.LengthSquared() < 1e-4f) x = up.Cross(Vector3.Right); x = x.Normalized(); var z = x.Cross(up); return new Basis(x, up, z); }
}
