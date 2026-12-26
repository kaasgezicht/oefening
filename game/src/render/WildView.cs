using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the wildlife (world/Wildlife.cs) with the web's own animal models (wild.js, exported as wild_*): one MultiMesh per kind,
// filled every frame. Animals bob as they walk (rabbits hop), lower their heads to graze, pitch as they flee; crows circle with
// flapping wings and hop about on the ground (the web's Wild.draw).
public partial class WildView : Node3D
{
	Wildlife W; Terrain T;
	static readonly string[] Kinds = { "deer", "stag", "boar", "fox", "rabbit", "crow", "wing" };
	readonly Dictionary<string, MultiMesh> mm = new();
	readonly Dictionary<string, List<Transform3D>> buf = new();
	public int Drawn { get; private set; }

	public void Init(Wildlife w, Terrain t)
	{
		W = w; T = t;
		foreach (var k in Kinds)
		{
			buf[k] = new(); var m = WebModels.Get("wild_" + k); if (m == null) continue;
			var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = m.Mesh };
			mm[k] = multi; AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = multi }));
		}
	}

	static Transform3D Mat(float x, float y, float z, float h, float pitch, float roll, float s) =>
		new(new Basis(Vector3.Up, -h) * new Basis(Vector3.Back, pitch) * new Basis(Vector3.Right, roll) * Basis.FromScale(new Vector3(s, s, s)), new Vector3(x, y, z));

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Wild");
		if (W == null) return; var cam = GetViewport().GetCamera3D(); if (cam == null) return; var cp = (cam.GlobalPosition + Origin.Shift); float t = (float)Time.GetTicksMsec() / 1000f;
		foreach (var b in buf.Values) b.Clear();
		bool Near(float x, float z, float r) => new Vector2(x - cp.X, z - cp.Z).Length() < r;
		int nr = 0;
		foreach (var a in W.L)
		{
			if (!Speed.Shown(nr++)) continue;
			if (!Near(a.X, a.Z, a.K == "rabbit" ? 350 : 900)) continue;
			float g = T.LookH(a.X, a.Z, true); bool mv = a.V > 0.1f;
			float bob = a.K == "rabbit" ? (mv ? MathF.Abs(MathF.Sin(a.Ph)) * 0.35f : 0) : (mv ? MathF.Abs(MathF.Sin(a.Ph)) * (a.St == "flee" ? 0.12f : 0.03f) : 0);
			float pitch = a.K == "rabbit" && mv ? MathF.Cos(a.Ph) * 0.3f : (a.St == "flee" ? MathF.Sin(a.Ph) * 0.08f : 0) + (a.St == "graze" && a.K != "rabbit" ? -0.06f : 0);
			buf[a.Stag ? "stag" : a.K].Add(Mat(a.X, g + bob, a.Z, a.H, pitch, 0, a.Sc));
		}
		foreach (var f in W.Flocks)
		{
			if (!Near(f.X, f.Z, 900)) continue; float g0 = T.LookH(f.X, f.Z, true);
			int nb = 0;
			foreach (var b in f.B)
			{
				if (!Speed.Shown(nb++)) continue;
				float x, y, z, h, flap;
				if (f.St == "ground") { x = f.X + b.Gx; z = f.Z + b.Gz; float hop = Math.Max(0, MathF.Sin(t * 3 + b.Ph)) * 0.12f * (b.Hop < 0 ? 1 : 0); y = T.LookH(x, z) + 0.12f + hop; h = b.Oa + MathF.Sin(t * 0.5f + b.Ph) * 0.6f; flap = 0.1f; }
				else { float an = f.A * (f.St == "circle" ? 1 : 0.3f) + b.Oa, r = (f.St == "circle" ? f.R : 6) + b.Or * 0.5f; x = f.X + MathF.Cos(an) * r; z = f.Z + MathF.Sin(an) * r; y = g0 + (f.St == "circle" ? f.Alt : 16) + b.Oy + MathF.Sin(t * 0.7f + b.Ph) * 2; h = an + MathF.PI / 2; flap = MathF.Sin(t * 9 + b.Ph) * 0.8f; }
				var F = Mat(x, y, z, h, 0, 0, 1.2f); buf["crow"].Add(F);
				foreach (int e in new[] { -1, 1 }) { var wq = F.Basis * new Basis(Vector3.Right, e * flap * (f.St == "ground" ? 0 : 1)); buf["wing"].Add(new Transform3D(wq * Basis.FromScale(new Vector3(1, 1, e)), F.Origin)); }
			}
		}
		Drawn = 0;
		foreach (var (k, multi) in mm)
		{
			var b = buf[k]; if (multi.InstanceCount < b.Count) multi.InstanceCount = b.Count * 2 + 8;
			for (int i = 0; i < b.Count; i++) { multi.SetInstanceTransform(i, b[i]); multi.SetInstanceCustomData(i, new Color(0, 0, 0.6f, 0)); }
			multi.VisibleInstanceCount = b.Count; Drawn += b.Count;
		}
	}
}
