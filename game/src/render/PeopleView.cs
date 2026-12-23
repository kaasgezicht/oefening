using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the people (world/People.cs) with the web's toy figures: pp_man/woman/elder/child near the camera (arms and legs swing in
// web_obj.gdshader, kind 22: INSTANCE_CUSTOM hash, pose/10, 22, stride speed), the simple pp_far figure beyond FarD, nothing
// beyond 900 m. One MultiMesh per figure, refilled every frame between the 10 Hz steps.
public partial class PeopleView : Node3D
{
	People P; Main main;
	static readonly string[] Vars = { "man", "woman", "elder", "child", "far" };
	readonly MultiMesh[] mm = new MultiMesh[Vars.Length];
	readonly List<(Transform3D t, Color c)>[] buf = new List<(Transform3D, Color)>[Vars.Length];
	public const float FarD = 80, MaxD = 900;
	public int Drawn { get; private set; }

	public void Init(Main m, People p)
	{
		main = m; P = p;
		for (int i = 0; i < Vars.Length; i++)
		{
			buf[i] = new();
			var model = WebModels.Get("pp_" + Vars[i]); if (model == null) continue;
			mm[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = model.Mesh };
			AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = mm[i], CastShadow = i == 4 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On }));
		}
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("People");
		if (P == null) return;
		float a = Math.Clamp(main.Clock.Alpha, 0, 1); var cam = (GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero) + Origin.Shift;
		foreach (var b in buf) b.Clear();
		foreach (var w in P.List)
		{
			if (w.Hidden || !Speed.Shown(w.Hash)) continue;
			float x = float.IsNaN(w.PX) ? w.X : Mathf.Lerp(w.PX, w.X, a), z = float.IsNaN(w.PX) ? w.Z : Mathf.Lerp(w.PZ, w.Z, a);
			float y1 = w.Y ?? P.Ground(w.X, w.Z) - 0.05f, y = float.IsNaN(w.PX) ? y1 : Mathf.Lerp(w.PY, y1, a);
			float d = cam.DistanceTo(new Vector3(x, y, z)); if (d > MaxD) continue;
			int k = d > FarD ? 4 : w.Var switch { "woman" => 1, "elder" => 2, "child" => 3, _ => 0 };
			float pose = 0, stride = w.Moving ? (w.S == WState.Board || w.S == WState.Leave ? 7.5f : 6.4f) : 0;
			var t = new Transform3D(new Basis(Vector3.Up, -w.Rot).Scaled(new Vector3(w.Sc, w.Sc, w.Sc)), new Vector3(x, y, z));
			buf[k].Add((t, new Color(w.Hash, pose / 10 + 0.02f, 22, stride)));
		}
		Drawn = 0;
		for (int i = 0; i < Vars.Length; i++)
		{
			var m = mm[i]; if (m == null) continue; var b = buf[i];
			if (m.InstanceCount < b.Count) m.InstanceCount = Math.Max(b.Count, m.InstanceCount * 2 + 16);
			for (int j = 0; j < b.Count; j++) { m.SetInstanceTransform(j, b[j].t); m.SetInstanceCustomData(j, b[j].c); }
			m.VisibleInstanceCount = b.Count; Drawn += b.Count;
		}
	}
}
