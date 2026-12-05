using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// What the build tool shows over the world: the planned track as a see-through band at its own height (green: can be built, amber:
// deep cuttings or high banks, red: cannot be built; bridges lighter, tunnels darker), gold rings at the free track ends, the finger's
// trail while drawing, and a marker at the next piece's start. Drawn over everything so it shows through hills.
public partial class Ghost : Node3D
{
	ImmediateMesh band, trail; MeshInstance3D bandNode, trailNode;
	MultiMeshInstance3D rings; MeshInstance3D marker;

	static StandardMaterial3D Mat(bool depth) => new()
	{
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		NoDepthTest = !depth, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 10,
	};

	public override void _Ready()
	{
		band = new ImmediateMesh(); bandNode = new MeshInstance3D { Mesh = band, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(bandNode);
		trail = new ImmediateMesh(); trailNode = new MeshInstance3D { Mesh = trail, MaterialOverride = Mat(false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(trailNode);
		var ringMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.8f, 0.2f), NoDepthTest = true, RenderPriority = 11 };
		rings = new MultiMeshInstance3D
		{
			Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 1f, Rings = 24, RingSegments = 6 } },
			MaterialOverride = ringMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(rings);
		marker = new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1.2f, RadialSegments = 12 },
			MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 1, 1, 0.9f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true, RenderPriority = 12 },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
		};
		AddChild(marker);
	}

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
			mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), new Vector3(list[i].X, list[i].Y + 0.4f, list[i].Z)));
		marker.Visible = start != null;
		if (start != null) marker.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s * 0.9f), start.Value + new Vector3(0, s * 0.9f * 0.6f + 0.4f, 0));
	}

	public void Clear() { band.ClearSurfaces(); trail.ClearSurfaces(); rings.Multimesh.InstanceCount = 0; marker.Visible = false; }
}
