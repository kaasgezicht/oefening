using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What the build tool shows over the world: the planned track as a see-through band at its own height (green: can be built, amber:
// deep cuttings or high banks, red: cannot be built; bridges lighter, tunnels darker), gold rings at the free track ends, the finger's
// trail while drawing, and a marker at the next piece's start. Drawn over everything so it shows through hills. A label at the
// plan's end says what it costs and what it is (length, tightest curve, steepest grade, bridges, tunnels) or why it cannot be built;
// the ring under the mouse is drawn white and a little bigger.
public partial class Ghost : Node3D
{
	ImmediateMesh band, trail, last, aimPiece; MeshInstance3D aim; MeshInstance3D bandNode, trailNode;
	MultiMeshInstance3D rings, ways; MeshInstance3D aimWay; MeshInstance3D marker; Label3D label;
	public TNode Hover;   // the ring under the mouse

	static StandardMaterial3D Mat(bool depth) => new()
	{
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		NoDepthTest = !depth, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 10,
	};

	public override void _Ready()
	{
		band = new ImmediateMesh(); bandNode = new MeshInstance3D { Mesh = band, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(bandNode);
		trail = new ImmediateMesh(); trailNode = new MeshInstance3D { Mesh = trail, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(trailNode);
		last = new ImmediateMesh(); AddChild(new MeshInstance3D { Mesh = last, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		aimPiece = new ImmediateMesh(); AddChild(new MeshInstance3D { Mesh = aimPiece, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		aim = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.86f, OuterRadius = 1f, Rings = 32, RingSegments = 6 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true, RenderPriority = 12 } }; AddChild(aim);
		var ringMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, NoDepthTest = true, RenderPriority = 11 };
		rings = new MultiMeshInstance3D
		{
			Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 1f, Rings = 24, RingSegments = 6 } },
			MaterialOverride = ringMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(rings);
		StandardMaterial3D W(bool own) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = !own, NoDepthTest = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, RenderPriority = own ? 12 : 9 };
		ways = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = SignalView.Arrow }, MaterialOverride = W(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(ways);
		aimWay = new MeshInstance3D { Mesh = SignalView.Arrow, MaterialOverride = W(true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(aimWay);
		marker = new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1.2f, RadialSegments = 12 },
			MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 1, 1, 0.9f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true, RenderPriority = 12 },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
		};
		AddChild(marker);
		label = new Label3D
		{
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0011f, FontSize = 30, OutlineSize = 10, NoDepthTest = true,
			RenderPriority = 13, OutlineRenderPriority = 12, OutlineModulate = new Color(0.1f, 0.08f, 0.06f, 0.85f), Width = 520,
			AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, Visible = false,
		};
		AddChild(label);
	}

	/// where the label is on the screen, as it would stand and as it stands now: it never runs off the sides, under the top row or behind the bar below
	public (Rect2 free, Rect2 now, bool ahead) LabelRect(Camera3D cam)
	{
		var v = cam.GetViewport().GetVisibleRect().Size; float k = label.PixelSize * v.Y / (2 * MathF.Tan(Mathf.DegToRad(cam.Fov) / 2)); if (labelFor != label.Text) { labelFor = label.Text; labelSize = (label.Font ?? ThemeDB.FallbackFont).GetMultilineStringSize(label.Text, HorizontalAlignment.Center, label.Width, label.FontSize); }
		var size = labelSize * k; var at = cam.UnprojectPosition(label.GlobalPosition); var free = new Rect2(at - new Vector2(size.X / 2, size.Y), size); return (free, new Rect2(free.Position + new Vector2(label.Offset.X, -label.Offset.Y) * k, size), !cam.IsPositionBehind(label.GlobalPosition));
	}
	string labelFor; Vector2 labelSize;
	public override void _Process(double delta)
	{
		if (label?.Visible != true || GetViewport().GetCamera3D() is not { } cam) return; var (r, _, ahead) = LabelRect(cam); var v = cam.GetViewport().GetVisibleRect().Size; var off = Vector2.Zero;
		// only while its place is in the picture: a plan that is out of sight keeps its label there
		if (ahead && new Rect2(Vector2.Zero, v).HasPoint(new Vector2(r.GetCenter().X, r.End.Y)))
		{
			float k = r.Size.Y / Math.Max(1, labelSize.Y), top = v.Y * 0.1f, low = v.Y * 0.8f; off.X = Math.Clamp(r.Position.X, 10, Math.Max(10, v.X - 10 - r.Size.X)) - r.Position.X; off.Y = r.Position.Y - Math.Clamp(r.Position.Y, top, Math.Max(top, low - r.Size.Y)); off /= k;
		}
		if (label.Offset.DistanceSquaredTo(off) > 0.05f) label.Offset = off;
	}

	/// the label over the plan's end (null or empty hides it)
	public void ShowLabel(string text, Plan p)
	{
		label.Visible = !string.IsNullOrEmpty(text) && p?.Pieces != null && p.Pieces.Count > 0;
		if (!label.Visible) return;
		label.Text = text;
		label.Modulate = !p.Ok ? new Color(1f, 0.55f, 0.5f) : p.Warn ? new Color(1f, 0.85f, 0.45f) : new Color(0.8f, 1f, 0.82f);
		label.Position = p.End + new Vector3(0, 3, 0);
	}
	/// the station tool: its label over the building and the siding it brings (plan, or null: it stands on a line)
	public void ShowStation(string text, Vector3 at, bool ok, Plan siding, float camDist)
	{
		ShowPlan(siding, camDist); label.Visible = !string.IsNullOrEmpty(text); if (!label.Visible) return;
		label.Text = text; label.Position = at; label.Modulate = ok ? new Color(0.8f, 1f, 0.82f) : new Color(1f, 0.55f, 0.5f);
	}
	public string LabelText => label.Visible ? label.Text : "";

	/// the plan as a band; null hides it
	public void ShowPlan(Plan p, float camDist)
	{
		band.ClearSurfaces();
		if (p?.Pieces == null || p.Pieces.Count == 0) return;
		var baseC = !p.Ok ? new Color(0.95f, 0.25f, 0.2f) : p.Warn ? new Color(1f, 0.7f, 0.2f) : new Color(0.3f, 0.9f, 0.4f);
		float hw = Math.Max(1.6f, camDist * 0.006f);   // stays visible when zoomed out
		band.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		foreach (var pc in p.Pieces)
		{
			int n = Math.Max(2, (int)MathF.Ceiling(pc.L / 2));
			Vector3 pl = default, pr = default; Color pcol = default;
			for (int i = 0; i <= n; i++)
			{
				float t = pc.L * i / n; var q = TrackGeo.Point(pc, t); float y = TrackGeo.Y(pc, t) + 0.3f;
				var side = new Vector3(-MathF.Sin(q.h), 0, MathF.Cos(q.h)) * hw;
				var c = new Vector3(q.x, y, q.z); var l = c - side; var r = c + side;
				var sp = TrackGeo.SpanAt(pc.Spans, t);
				var col = sp == null ? baseC : sp.Type == 'b' ? baseC.Lerp(new Color(0.6f, 0.85f, 1f), 0.5f) : baseC.Darkened(0.55f);
				col.A = 0.55f;
				if (i > 0)
				{
					band.SurfaceSetColor(pcol); band.SurfaceAddVertex(pl); band.SurfaceSetColor(pcol); band.SurfaceAddVertex(pr); band.SurfaceSetColor(col); band.SurfaceAddVertex(r);
					band.SurfaceSetColor(pcol); band.SurfaceAddVertex(pl); band.SurfaceSetColor(col); band.SurfaceAddVertex(r); band.SurfaceSetColor(col); band.SurfaceAddVertex(l);
				}
				pl = l; pr = r; pcol = col;
			}
		}
		band.SurfaceEnd();
	}

	readonly List<Label3D> slowSays = new(); ImmediateMesh slow; (int n, int s0, float d) slowKey; public int SlowShown => slowSays.Count(l => l.Visible);
	/// where trains lose time, in orange, with what can be won there (null: not shown)
	public void ShowSlow(List<Improve.Slow> l, float camDist)
	{
		int n = l?.Count ?? 0; var key = (n, n == 0 ? 0 : System.HashCode.Combine(l[0], l), MathF.Round(MathF.Log2(camDist) * 6)); if (key == slowKey && slow != null) return; slowKey = key;
		if (slow == null) { slow = new ImmediateMesh(); AddChild(new MeshInstance3D { Mesh = slow, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); } slow.ClearSurfaces();
		while (slowSays.Count < n) { var q = (Label3D)label.Duplicate(); AddChild(q); slowSays.Add(q); } for (int i = 0; i < slowSays.Count; i++) slowSays[i].Visible = i < n; if (n == 0) return; float hw = Math.Max(1.9f, camDist * 0.005f); var col = new Color(1f, 0.55f, 0.1f, 0.6f);
		for (int i = 0; i < n; i++)
		{
			var o = l[i]; slowSays[i].Text = $"{o.Win:0} s to win here"; slowSays[i].Position = o.Mid + new Vector3(0, 4, 0); slowSays[i].Modulate = new Color(1f, 0.85f, 0.55f); slow.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
			for (float d = o.A; ; d = Math.Min(d + 4, o.B)) { var (s, t) = o.Run.At(d); var q = TrackGeo.Point(s, t); bool f = o.Run.L.First(z => z.s == s).fwd; float h = q.h + (f ? 0 : Mathf.Pi); var c = new Vector3(q.x, TrackGeo.Y(s, t) + 0.33f, q.z); var side = new Vector3(-MathF.Sin(h), 0, MathF.Cos(h)) * hw; slow.SurfaceSetColor(col); slow.SurfaceAddVertex(c - side); slow.SurfaceSetColor(col); slow.SurfaceAddVertex(c + side); if (d >= o.B) break; }
			slow.SurfaceEnd();
		}
	}
	/// the piece that Backspace / B would take up, in red (null: none)
	public void ShowLast(Seg p, float camDist) => Red(last, p, camDist);
	static void Red(ImmediateMesh m, Seg p, float camDist)
	{
		m.ClearSurfaces(); if (p == null) return;
		float hw = Math.Max(1.9f, camDist * 0.005f); int n = Math.Max(2, (int)MathF.Ceiling(p.L / 3)); var col = new Color(1f, 0.22f, 0.12f, 0.6f);
		m.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
		for (int i = 0; i <= n; i++)
		{
			float t = p.L * i / n; var q = TrackGeo.Point(p, t); var c = new Vector3(q.x, TrackGeo.Y(p, t) + 0.35f, q.z); var side = new Vector3(-MathF.Sin(q.h), 0, MathF.Cos(q.h)) * hw;
			m.SurfaceSetColor(col); m.SurfaceAddVertex(c - side); m.SurfaceSetColor(col); m.SurfaceAddVertex(c + side);
		}
		m.SurfaceEnd();
	}

	/// what a click would take: a ring at the spot (white; red: it goes, or it cannot be used), or a whole piece in red
	public void ShowAim(Vector3? at, Seg piece, bool bad, float camDist)
	{
		Red(aimPiece, piece, camDist); aim.Visible = at != null; if (at == null) return;
		float s = Math.Clamp(camDist * 0.027f, 3f, 70f); aim.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), at.Value + new Vector3(0, 0.5f, 0));
		((StandardMaterial3D)aim.MaterialOverride).AlbedoColor = bad ? new Color(1f, 0.3f, 0.18f) : new Color(1f, 1f, 0.92f);
	}
	public bool AimShown => aim.Visible || aimPiece.GetSurfaceCount() > 0;

	/// the finger's trail (x, z on the ground)
	public void ShowTrail(List<Vector2> pts, Func<float, float, float> ground, float camDist)
	{
		trail.ClearSurfaces();
		if (pts == null || pts.Count < 2) return;
		float hw = Math.Max(0.5f, camDist * 0.0025f);
		trail.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		var col = new Color(1, 1, 1, 0.7f);
		for (int i = 1; i < pts.Count; i++)
		{
			var a = new Vector3(pts[i - 1].X, ground(pts[i - 1].X, pts[i - 1].Y) + 0.5f, pts[i - 1].Y); var b = new Vector3(pts[i].X, ground(pts[i].X, pts[i].Y) + 0.5f, pts[i].Y);
			var d = (b - a); d.Y = 0; if (d.LengthSquared() < 1e-4f) continue; var s = new Vector3(-d.Z, 0, d.X).Normalized() * hw;
			foreach (var v in new[] { a - s, a + s, b + s, a - s, b + s, b - s }) { trail.SurfaceSetColor(col); trail.SurfaceAddVertex(v); }
		}
		trail.SurfaceEnd();
	}

	/// gold rings at the free ends (and the start marker), sized to stay easy to see and tap
	public void ShowRings(IEnumerable<TNode> ends, float camDist, Vector3? start)
	{
		var list = new List<TNode>(ends); float s = Math.Clamp(camDist * 0.012f, 2.2f, 40f);
		var mm = rings.Multimesh; mm.InstanceCount = list.Count;
		for (int i = 0; i < list.Count; i++)
		{
			bool h = list[i] == Hover; float k = h ? s * 1.3f : s;
			mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(k, k, k)), new Vector3(list[i].X, list[i].Y + 0.4f, list[i].Z)));
			mm.SetInstanceColor(i, h ? new Color(1f, 1f, 0.92f) : new Color(1f, 0.8f, 0.2f));
		}
		marker.Visible = start != null;
		if (start != null) marker.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s * 0.9f), start.Value + new Vector3(0, s * 0.9f * 0.6f + 0.4f, 0));
	}

	/// the way a signal's trains go: a flat arrow on the track that runs up to it, as big on screen at any distance
	static Transform3D Way(Seg s, float t, int dir, float camDist, float off) { float k = Math.Clamp(camDist * 0.021f, 1.6f, 45f); var f = SignalView.At(s, t, dir < 0, 0, 0.7f); f.Origin -= f.Basis.X * (k * 1.3f + off); return f.ScaledLocal(new Vector3(k, 1, Math.Min(k, 3.6f))); }   // (never wider than its own track)
	/// an arrow for every signal, while the Signals tool is out (null: none); but: the one under the crosshair has its own
	public void ShowWays(TrackNet net, float camDist, int but)
	{
		var l = new List<(Transform3D f, Color c)>(); if (net != null) foreach (var g in net.Signals) if (g.Id != but && net.SegById(g.Seg) is { } s) foreach (int d in g.Dir == 0 ? new[] { 1, -1 } : new[] { g.Dir }) l.Add((Way(s, g.T, d, camDist, 0), new Color(0.45f, 0.85f, 1f, 0.95f)));
		var mm = ways.Multimesh; mm.InstanceCount = l.Count; for (int i = 0; i < l.Count; i++) { mm.SetInstanceTransform(i, l[i].f); mm.SetInstanceColor(i, l[i].c); }
	}
	/// the way the signal under the crosshair will look after the tap (red: it goes)
	public void ShowAimWay(Seg s, float t, int dir, bool bad, float camDist)
	{
		aimWay.Visible = s != null; if (s == null) return; aimWay.Transform = Way(s, t, dir, camDist, Math.Clamp(camDist * 0.027f, 3f, 70f)); ((StandardMaterial3D)aimWay.MaterialOverride).AlbedoColor = bad ? new Color(1f, 0.3f, 0.18f) : new Color(1f, 1f, 0.92f);
	}
	public int WaysShown => ways.Multimesh.InstanceCount; public bool AimWayShown => aimWay.Visible;

	public void Clear() { ShowSlow(null, 100); ways.Multimesh.InstanceCount = 0; aimWay.Visible = false; band.ClearSurfaces(); last.ClearSurfaces(); aimPiece.ClearSurfaces(); aim.Visible = false; trail.ClearSurfaces(); rings.Multimesh.InstanceCount = 0; marker.Visible = false; label.Visible = false; Hover = null; }
}
