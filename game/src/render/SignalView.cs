using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the signals (art/models/signal.py) 2.7 m beside the track with their lit lens (red above, green below), and at every
// junction a yellow arrow on the sleepers pointing into the track the points are set to. Rebuilt when the network changes;
// SetAspects relights the lenses (trains will call it as blocks fill and clear).
public partial class SignalView : Node3D
{
	TrackNet net;
	Node3D built;
	static readonly float[] Ends = { 70, 260, 900 };
	const float Side = 2.7f, LensX = -0.2f, RedY = 3.98f, GreenY = 3.52f;   // art/models/signal.py LENS
	StandardMaterial3D redOn, redOff, greenOn, greenOff, arrowMat;
	SphereMesh lens; ArrayMesh arrow;
	readonly List<(Signal g, MeshInstance3D red, MeshInstance3D green)> lamps = new();
	public int Count => lamps.Count;
	public int Arrows { get; private set; }

	public void Init(TrackNet n)
	{
		net = n; built = new Node3D(); AddChild(built);
		StandardMaterial3D L(Color c, float e) => new() { AlbedoColor = c * 0.4f, EmissionEnabled = e > 0, Emission = c, EmissionEnergyMultiplier = e, Roughness = 0.2f };
		redOn = L(new Color(1f, 0.12f, 0.06f), 3.2f); redOff = L(new Color(0.25f, 0.05f, 0.04f), 0);
		greenOn = L(new Color(0.15f, 1f, 0.35f), 3.2f); greenOff = L(new Color(0.04f, 0.2f, 0.08f), 0);
		arrowMat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.82f, 0.18f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
		lens = new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 10, Rings = 5 };
		arrow = MakeArrow();
		net.Changed += Sync; Sync();
	}

	static ArrayMesh MakeArrow()
	{
		// a flat arrow along +x, 2.4 m long: a bar and a head
		var v = new[] { new Vector3(-1.2f, 0, -0.18f), new Vector3(0.3f, 0, -0.18f), new Vector3(0.3f, 0, 0.18f), new Vector3(-1.2f, 0, 0.18f),
			new Vector3(0.3f, 0, -0.55f), new Vector3(1.2f, 0, 0), new Vector3(0.3f, 0, 0.55f) };
		var idx = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5 };
		var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
		a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = Array.ConvertAll(v, _ => Vector3.Up); a[(int)Mesh.ArrayType.Index] = idx;
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
	}

	static Transform3D At(Seg s, float t, bool back, float lateral, float lift)
	{
		var q = TrackGeo.Point(s, t); float h = q.h + (back ? MathF.PI : 0);
		var X = new Vector3(MathF.Cos(h), 0, MathF.Sin(h)); var Z = new Vector3(-MathF.Sin(h), 0, MathF.Cos(h));
		return new Transform3D(new Basis(X, Vector3.Up, Z), new Vector3(q.x, TrackGeo.Y(s, t) + lift, q.z) + Z * lateral);
	}

	public void Sync()
	{
		foreach (var c in built.GetChildren()) c.QueueFree();
		lamps.Clear(); Arrows = 0;
		var m = Models.Get("signal");
		foreach (var g in net.Signals)
		{
			var s = net.SegById(g.Seg); if (s == null) continue;
			var fr = At(s, g.T, false, -Side, 0);
			if (m != null)
				for (int l = 0; l < m.Lods.Length; l++)
				{
					var mi = new MeshInstance3D { Mesh = m.Lods[l], Transform = fr, VisibilityRangeBegin = l == 0 ? 0 : Ends[l - 1], VisibilityRangeEnd = Ends[Math.Min(l, Ends.Length - 1)] };
					if (l >= 2) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
					built.AddChild(mi);
				}
			MeshInstance3D Lens(float y) { var mi = new MeshInstance3D { Mesh = lens, Transform = fr * new Transform3D(Basis.Identity, new Vector3(LensX, y, 0)), VisibilityRangeEnd = Ends[1], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; built.AddChild(mi); return mi; }
			lamps.Add((g, Lens(RedY), Lens(GreenY)));
		}
		SetAspects(null);
		foreach (var n in net.Junctions())
		{
			var J = net.Junction(n.Id); if (J == null) continue;
			var b = J.Branches[Math.Clamp(n.Sw, 0, 1)];
			float d = Math.Min(5.5f, b.L * 0.5f); bool fromA = b.A == n.Id;
			var mi = new MeshInstance3D { Mesh = arrow, MaterialOverride = arrowMat, Transform = At(b, fromA ? d : b.L - d, !fromA, 0, 0.62f).ScaledLocal(new Vector3(1.5f, 1, 1.5f)), VisibilityRangeEnd = 400, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
			built.AddChild(mi); Arrows++;
		}
	}

	/// red: whether a signal shows red (null: all green — no trains yet)
	public void SetAspects(Func<Signal, bool> red)
	{
		foreach (var (g, r, gr) in lamps)
		{
			bool isRed = red != null && red(g);
			r.MaterialOverride = isRed ? redOn : redOff; gr.MaterialOverride = isRed ? greenOff : greenOn;
		}
	}
}
