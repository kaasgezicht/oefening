using Godot;
using System;

namespace Trein;

// A small look test until the world generator is ported: a meadow with the cottage and a wood of trees.
public static class TestScene
{
	public static void Build(Main m)
	{
		var ground = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(4000, 4000), SubdivideWidth = 8, SubdivideDepth = 8 } };
		ground.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.62f, 0.22f), Roughness = 0.95f };
		m.AddChild(ground);
		m.Props.Add("cottage", Transform3D.Identity);
		var rnd = new Random(5);
		for (int i = 0; i < 1500; i++)
		{
			float a = (float)(rnd.NextDouble() * Math.Tau), r = 14f + (float)Math.Pow(rnd.NextDouble(), 0.7) * 900f;
			var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
			float s = 0.75f + (float)rnd.NextDouble() * 0.5f;
			var t = new Transform3D(new Basis(Vector3.Up, (float)(rnd.NextDouble() * Math.Tau)).Scaled(new Vector3(s, s, s)), p);
			m.Props.Add("tree_oak", t, (float)rnd.NextDouble(), 1f);
		}
		m.Cam.Target = new Vector3(0, 2, 0); m.Cam.Dist = 26; m.Cam.Yaw = 0.5f; m.Cam.Pitch = 0.32f;
		m.Cam.Ground = (x, z) => 0f;
	}
}
