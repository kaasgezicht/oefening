using Godot;
using System;

namespace Trein;

// Fair-weather cumulus: copies of the Blender cloud (art/models/cloud.py), stretched and turned at random, at cloud height over the
// whole map and a band around it, drifting with the wind and wrapping round. Two batches: the nearer clouds with more detail.
// Coverage (0..1) sets how many show (the weather drives it); the rest are hidden, so changing it is smooth and costs nothing.
public partial class Clouds : Node3D
{
	struct Cloud { public Vector3 P; public float Yaw, Len, Wide, Tall, Order; }
	Cloud[] clouds;
	MultiMeshInstance3D near, far;
	float W, margin = 4000f;
	public float Coverage = 0.35f;
	public Vector2 Wind = new(5.2f, 1.8f);   // m/s
	public float Base = 700f;
	public Func<Vector3> SunDir = () => new Vector3(0.4f, 0.8f, 0.3f);   // towards the sun (for the shadows)
	public float ShadowStrength = 0.32f;
	// ---- cloud shadows: twice a second the clouds are drawn as soft ellipses into a map of the world (512², shifted along the sun by
	// their height) that the ground, tree and building shaders darken by (globals cloud_shadow, cloud_map: x0, z0, size, strength)
	Image shImg; ImageTexture shTex; double shT; float[] shBuf;
	const int ShN = 512;
	void ShadowMap()
	{
		float span = W + 2 * margin, x0 = -margin, z0 = -margin, px = span / ShN; var sd = SunDir().Normalized();
		if (shImg == null) { shImg = Image.CreateEmpty(ShN, ShN, false, Image.Format.L8); shTex = ImageTexture.CreateFromImage(shImg); shBuf = new float[ShN * ShN]; }
		Array.Clear(shBuf);
		float up = Math.Max(sd.Y, 0.08f);
		foreach (var c in clouds)
		{
			if (c.Order > Coverage) continue;
			float g = Mathf.Clamp((Coverage - c.Order) * 12f, 0.05f, 1f), h = c.P.Y;   // ground is far below the clouds: height ≈ altitude
			float cx = c.P.X - sd.X / up * h, cz = c.P.Z - sd.Z / up * h, rx = c.Len * 0.5f * g, rz = c.Wide * 0.5f * g, ca = MathF.Cos(c.Yaw), sa = MathF.Sin(c.Yaw);
			float rr = Math.Max(rx, rz) * 1.2f; int i0 = (int)((cx - rr - x0) / px), i1 = (int)((cx + rr - x0) / px), j0 = (int)((cz - rr - z0) / px), j1 = (int)((cz + rr - z0) / px);
			for (int j = Math.Max(0, j0); j <= Math.Min(ShN - 1, j1); j++)
				for (int i = Math.Max(0, i0); i <= Math.Min(ShN - 1, i1); i++)
				{
					float dx = x0 + (i + 0.5f) * px - cx, dz = z0 + (j + 0.5f) * px - cz, u = (dx * ca - dz * sa) / rx, v = (dx * sa + dz * ca) / rz, r2 = u * u + v * v;
					if (r2 < 1.4f) { float a = Mathf.SmoothStep(1.4f, 0.5f, r2); int k = j * ShN + i; shBuf[k] = Math.Max(shBuf[k], a); }
				}
		}
		var bytes = new byte[ShN * ShN]; for (int k = 0; k < bytes.Length; k++) bytes[k] = (byte)(shBuf[k] * 255);
		shImg.SetData(ShN, ShN, false, Image.Format.L8, bytes); shTex.Update(shImg);
		RenderingServer.GlobalShaderParameterSet("cloud_shadow", shTex);
		RenderingServer.GlobalShaderParameterSet("cloud_map", new Vector4(x0, z0, span, ShadowStrength * Mathf.SmoothStep(0.02f, 0.25f, sd.Y)));
	}

	public void Build(float worldSize, float baseHeight, int seed)
	{
		W = worldSize; Base = baseHeight;
		var m = Models.Get("cloud"); if (m == null) return;
		var rng = new Rng(seed * 7L + 3);
		float span = W + 2 * margin;
		int n = Math.Clamp((int)(span * span / 0.3e6f), 60, 900);   // at full coverage about three per km²
		clouds = new Cloud[n];
		for (int i = 0; i < n; i++)
		{
			float len = 10f + (float)rng.Next() * (float)rng.Next() * 22f;   // 100–320 m long, most of them smaller
			clouds[i] = new Cloud
			{
				P = new Vector3(-margin + (float)rng.Next() * span, Base + (float)rng.Next() * 260f, -margin + (float)rng.Next() * span),
				Yaw = (float)rng.Next() * 6.283f, Len = len, Wide = len * (0.75f + (float)rng.Next() * 0.5f), Tall = len * (0.6f + (float)rng.Next() * 0.5f),
				Order = (float)rng.Next(),
			};
		}
		near?.QueueFree(); far?.QueueFree();
		near = Batch(m.Lods[Math.Min(1, m.Lods.Length - 1)], n); far = Batch(m.Lods[Math.Min(2, m.Lods.Length - 1)], n);
	}

	MultiMeshInstance3D Batch(Mesh mesh, int n)
	{
		var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = n, VisibleInstanceCount = 0 };
		var mi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		mi.CustomAabb = new Aabb(new Vector3(-1e5f, -1e4f, -1e5f), new Vector3(2e5f, 2e4f, 2e5f));
		AddChild(mi); return mi;
	}

	float[] bn = Array.Empty<float>(), bf = Array.Empty<float>();
	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Clouds");
		if (clouds == null) return;
		var cam = GetViewport().GetCamera3D(); if (cam == null) return;
		var cp = (cam.GlobalPosition + Origin.Shift); float dt = (float)delta, span = W + 2 * margin;
		int n = clouds.Length;
		if (bn.Length != n * 20) { bn = new float[n * 20]; bf = new float[n * 20]; }
		int kn = 0, kf = 0;
		for (int i = 0; i < n; i++)
		{
			ref var c = ref clouds[i];
			c.P.X += Wind.X * dt; c.P.Z += Wind.Y * dt;
			if (c.P.X > W + margin) c.P.X -= span; else if (c.P.X < -margin) c.P.X += span;
			if (c.P.Z > W + margin) c.P.Z -= span; else if (c.P.Z < -margin) c.P.Z += span;
			if (c.Order > Coverage) continue;
			float d = new Vector2(c.P.X - cp.X, c.P.Z - cp.Z).Length();
			var b = new Basis(Vector3.Up, c.Yaw).Scaled(new Vector3(c.Len, c.Tall, c.Wide));
			// grow in as the coverage passes this cloud (no popping when the weather changes)
			b = b.Scaled(Vector3.One * Mathf.Clamp((Coverage - c.Order) * 12f, 0.05f, 1f));
			var arr = d < 2500f ? bn : bf; int k = (d < 2500f ? kn++ : kf++) * 20;
			arr[k] = b.X.X; arr[k + 1] = b.Y.X; arr[k + 2] = b.Z.X; arr[k + 3] = c.P.X;
			arr[k + 4] = b.X.Y; arr[k + 5] = b.Y.Y; arr[k + 6] = b.Z.Y; arr[k + 7] = c.P.Y;
			arr[k + 8] = b.X.Z; arr[k + 9] = b.Y.Z; arr[k + 10] = b.Z.Z; arr[k + 11] = c.P.Z;
			arr[k + 12] = 1; arr[k + 13] = 1; arr[k + 14] = 1; arr[k + 15] = 1;
			arr[k + 16] = c.Order; arr[k + 17] = 0; arr[k + 18] = 0; arr[k + 19] = 0;
		}
		if ((shT -= delta) <= 0) { shT = 0.5; ShadowMap(); }
		near.Multimesh.Buffer = bn; near.Multimesh.VisibleInstanceCount = kn;
		far.Multimesh.Buffer = bf; far.Multimesh.VisibleInstanceCount = kf;
	}
}
