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
	ShaderMaterial haloRed, haloGreen;
	StandardMaterial3D redOn, redOff, greenOn, greenOff, arrowMat, bladeMat, leverBoxMat, leverMat;
	SphereMesh lens; ArrayMesh arrow; QuadMesh halo; BoxMesh leverBox, lever;
	readonly List<(Signal g, int dir, MeshInstance3D red, MeshInstance3D green, MeshInstance3D halo)> lamps = new();
	public int Blades { get; private set; }
	public int Count { get; private set; }
	public IEnumerable<(Signal g, int dir, bool red)> Lamps { get { foreach (var l in lamps) yield return (l.g, l.dir, l.red.MaterialOverride == redOn); } }   // what is drawn
	public int Arrows { get; private set; }
	public int Moved { get; private set; }   // posts on the other side of their track: a second track is in the way

	public void Init(TrackNet n)
	{
		net = n; built = new Node3D(); AddChild(built);
		StandardMaterial3D L(Color c, float e) => new() { AlbedoColor = c * 0.4f, EmissionEnabled = e > 0, Emission = c, EmissionEnergyMultiplier = e, Roughness = 0.2f };
		redOn = L(new Color(1f, 0.12f, 0.06f), 3.2f); redOff = L(new Color(0.25f, 0.05f, 0.04f), 0);
		greenOn = L(new Color(0.15f, 1f, 0.35f), 3.2f); greenOff = L(new Color(0.04f, 0.2f, 0.08f), 0);
		arrowMat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.82f, 0.18f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
		lens = new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 10, Rings = 5 };
		// the lit lamp's glow: the same size on screen at any distance, so red and green read from far away
		var glow = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
			Gradient = new Gradient { Offsets = new[] { 0f, 0.25f, 1f }, Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) } } };
		// seen from behind there is no glow, only the dark back of the post: a lamp you can see is one that looks your way
		var hs = new Shader { Code = """
			shader_type spatial; render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
			uniform vec4 col : source_color; uniform sampler2D glow : source_color, repeat_disable; varying float look;
			void vertex() {
				vec3 p = MODEL_MATRIX[3].xyz, to = CAMERA_POSITION_WORLD - p; look = smoothstep(-0.05, 0.25, dot(normalize(to.xz + vec2(1e-4)), -normalize(MODEL_MATRIX[0].xz)));
				vec4 c = VIEW_MATRIX * vec4(p, 1.0); float k = PROJECTION_MATRIX[3][3] != 0.0 ? 1.0 : -c.z; POSITION = PROJECTION_MATRIX * vec4(c.xyz + vec3(VERTEX.xy * k * step(0.001, look), 0.0), 1.0);
			}
			void fragment() { vec4 g = texture(glow, UV); ALBEDO = col.rgb; ALPHA = g.a * look; }
			""" };
		ShaderMaterial H(Color c) { var m = new ShaderMaterial { Shader = hs }; m.SetShaderParameter("col", c); m.SetShaderParameter("glow", glow); return m; }
		haloRed = H(new Color(1f, 0.25f, 0.15f)); haloGreen = H(new Color(0.3f, 1f, 0.45f));
		halo = new QuadMesh { Size = new Vector2(0.028f, 0.028f) };
		bladeMat = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.36f, 0.3f), Metallic = 0.4f, Roughness = 0.45f };
		leverBoxMat = new StandardMaterial3D { AlbedoColor = new Color(0.15f, 0.3f, 0.22f), Roughness = 0.7f };
		leverMat = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.2f, 0.16f), Roughness = 0.6f };
		leverBox = new BoxMesh { Size = new Vector3(0.7f, 0.32f, 0.42f) }; lever = new BoxMesh { Size = new Vector3(0.06f, 0.95f, 0.06f) };
		arrow = Arrow;
		net.Changed += Sync; Sync();
	}

	static ArrayMesh arrowMesh; public static ArrayMesh Arrow => arrowMesh ??= MakeArrow();   // along +x, 2.4 m long; the Signals tool shows with it which trains a signal is for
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

	public static Transform3D At(Seg s, float t, bool back, float lateral, float lift)
	{
		var q = TrackGeo.Point(s, t); float h = q.h + (back ? MathF.PI : 0);
		var X = new Vector3(MathF.Cos(h), 0, MathF.Sin(h)); var Z = new Vector3(-MathF.Sin(h), 0, MathF.Cos(h));
		return new Transform3D(new Basis(X, Vector3.Up, Z), new Vector3(q.x, TrackGeo.Y(s, t) + lift, q.z) + Z * lateral);
	}

	public void Sync()
	{
		foreach (var c in built.GetChildren()) c.QueueFree();
		lamps.Clear(); Arrows = 0; Moved = 0; Count = 0;
		var m = Models.Get("signal");
		foreach (var g in net.Signals)
		{
			var s = net.SegById(g.Seg); if (s == null) continue; Count++; var stood = new List<Vector3>();
			// one that looks both ways (old saves) is two posts back to back, each with lamps for its own trains
			foreach (int dir in g.Dir == 0 ? new[] { 1, -1 } : new[] { g.Dir }) {
			bool back = dir < 0; var fr = At(s, g.T, back, -Side, 0);
			// a second track on that side: the post goes to the other one
			bool Clear(Transform3D f) => net.NearestOnTrack(f.Origin.X, f.Origin.Z, 2.3f) == null; if (!Clear(fr)) { var f2 = At(s, g.T, back, Side, 0); if (Clear(f2)) { fr = f2; Moved++; } }
			foreach (var o in stood) if (o.DistanceTo(fr.Origin) < 1) fr.Origin += fr.Basis.X * 1.1f; stood.Add(fr.Origin);   // (both on the same side: one behind the other)
			if (m != null)
				for (int l = 0; l < m.Lods.Length; l++)
				{
					var mi = new MeshInstance3D { Mesh = m.Lods[l], Transform = fr, LodBias = 1e6f, VisibilityRangeBegin = l == 0 ? 0 : Ends[l - 1], VisibilityRangeEnd = Ends[Math.Min(l, Ends.Length - 1)] };
					if (l >= 2) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
					built.AddChild(mi);
				}
			MeshInstance3D Lens(float y) { var mi = new MeshInstance3D { Mesh = lens, Transform = fr * new Transform3D(Basis.Identity, new Vector3(LensX, y, 0)), VisibilityRangeEnd = Ends[1], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; built.AddChild(mi); return mi; }
			var hm = new MeshInstance3D { Mesh = halo, Transform = fr * new Transform3D(Basis.Identity, new Vector3(LensX - 0.2f, (RedY + GreenY) / 2, 0)), VisibilityRangeBegin = 35, VisibilityRangeEnd = 1600, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
			built.AddChild(hm);
			lamps.Add((g, dir, Lens(RedY), Lens(GreenY), hm)); }
		}
		SetAspects(null);
		Blades = 0;
		foreach (var n in net.Junctions())
		{
			var J = net.Junction(n.Id); if (J == null) continue;
			var b = J.Branches[Math.Clamp(n.Sw, 0, 1)];
			// the switch blades: the inner rail of each branch for its first BladeL metres; the one not set is pulled open
			foreach (var br in J.Branches)
			{
				int end = br.A == n.Id ? 0 : 1; var u = TrackView.Turns(br, net).Find(x => x.End == end); if (u == null) continue;
				var bm = Blade(br, end, u.Inner, br == b ? 0 : TrackView.BladeOpen); if (bm == null) continue;
				built.AddChild(new MeshInstance3D { Mesh = bm, MaterialOverride = bladeMat, VisibilityRangeEnd = 450, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); Blades++;
			}
			// the lever beside the trunk, thrown towards the branch the points are set to
			{
				int tend = J.Trunk.A == n.Id ? 0 : 1; float tt = TrackView.AtD(J.Trunk, tend, Math.Min(2.5f, J.Trunk.L * 0.5f));
				var fr = At(J.Trunk, tt, tend == 1, 2.4f, -0.3f);
				built.AddChild(new MeshInstance3D { Mesh = leverBox, MaterialOverride = leverBoxMat, Transform = fr * new Transform3D(Basis.Identity, new Vector3(0, 0.16f, 0)), VisibilityRangeEnd = 300 });
				var tilt = new Basis(Vector3.Back, n.Sw == 0 ? 0.5f : -0.5f);
				built.AddChild(new MeshInstance3D { Mesh = lever, MaterialOverride = leverMat, Transform = fr * new Transform3D(tilt, new Vector3(0, 0.3f, 0) + tilt * new Vector3(0, 0.45f, 0)), VisibilityRangeEnd = 300 });
			}
			float d = Math.Min(5.5f, b.L * 0.5f); bool fromA = b.A == n.Id;
			var mi = new MeshInstance3D { Mesh = arrow, MaterialOverride = arrowMat, Transform = At(b, fromA ? d : b.L - d, !fromA, 0, 0.62f).ScaledLocal(new Vector3(1.5f, 1, 1.5f)), VisibilityRangeEnd = 400, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
			built.AddChild(mi); Arrows++;
		}
	}

	/// a switch blade: a rail of tapering head from the tip at the node to its heel BladeL metres on, `open` metres off its stock rail at the tip
	static ArrayMesh Blade(Seg s, int end, int inner, float open)
	{
		const int n = 8; float c0 = inner * (TrackGeo.Gauge / 2 + 0.036f);
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
		Vector3 P(int i, float la, float dy)
		{
			float d = TrackView.BladeL * i / n, t = TrackView.AtD(s, end, Math.Min(d, s.L)); var q = TrackGeo.Point(s, t);
			float c = c0 - inner * open * (1 - (float)i / n);
			var lat = new Vector3(-MathF.Sin(q.h), 0, MathF.Cos(q.h));
			return new Vector3(q.x, TrackGeo.Y(s, t) + dy, q.z) + lat * (c + la);
		}
		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); st.AddVertex(a); st.AddVertex(c); st.AddVertex(d); }
		for (int i = 0; i < n; i++)
		{
			float w0 = 0.012f + 0.024f * i / n, w1 = 0.012f + 0.024f * (i + 1) / n;
			// top, both sides (both windings: the frame's handedness flips with the end)
			foreach (var (a, b, c, d) in new[] { (P(i, -w0, 0), P(i + 1, -w1, 0), P(i + 1, w1, 0), P(i, w0, 0)), (P(i, w0, 0), P(i + 1, w1, 0), P(i + 1, w1, -0.17f), P(i, w0, -0.17f)),
				(P(i, -w0, -0.17f), P(i + 1, -w1, -0.17f), P(i + 1, -w1, 0), P(i, -w0, 0)) })
			{ Quad(a, b, c, d); Quad(d, c, b, a); }
		}
		st.GenerateNormals(); return st.Commit();
	}

	/// red: whether a signal shows red (null: all green — no trains yet)
	public void SetAspects(Func<Signal, int, bool> red)
	{
		foreach (var (g, dir, r, gr, h) in lamps)
		{
			bool isRed = red != null && red(g, dir);
			r.MaterialOverride = isRed ? redOn : redOff; gr.MaterialOverride = isRed ? greenOff : greenOn; h.MaterialOverride = isRed ? haloRed : haloGreen;
		}
	}
}
