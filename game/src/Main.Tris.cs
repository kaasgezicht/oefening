using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The triangles a view asks for, counted from the scene itself (the renderer's own numbers do not exist without a screen), per kind of thing:
// what stands in the picture, and what casts a shadow within the shadow distance (each once; the renderer draws near things into more than one shadow map).
public partial class Main
{
	readonly Dictionary<Mesh, int> meshTris = new();
	int TrisOf(Mesh m)
	{
		if (m == null) return 0; if (meshTris.TryGetValue(m, out int n)) return n;
		if (m is ArrayMesh a) for (int s = 0; s < a.GetSurfaceCount(); s++) { int i = a.SurfaceGetArrayIndexLen(s); n += (i > 0 ? i : a.SurfaceGetArrayLen(s)) / 3; } else if (m is not ImmediateMesh) n = m.GetFaces().Length / 3;
		if (m is ArrayMesh && m.ResourceName != "changing") meshTris[m] = n; return n;
	}
	readonly Dictionary<Mesh, (int full, (float size, int tris)[] lods)[]> meshLevels = new();
	/// per surface: its triangles and those of its automatic levels, each with how far it is off (m)
	(int full, (float size, int tris)[] lods)[] LevelsOf(Mesh m)
	{
		if (meshLevels.TryGetValue(m, out var l)) return l; int S = m.GetSurfaceCount(); l = new (int, (float, int)[])[S];
		for (int s = 0; s < S; s++)
		{
			var d = RenderingServer.MeshGetSurface(m.GetRid(), s); int n = d.TryGetValue("index_count", out var ic) ? ic.AsInt32() : 0, vc = d["vertex_count"].AsInt32(), w = vc <= 65536 ? 2 : 4; var q = new List<(float, int)>();
			if (d.TryGetValue("lods", out var ls)) foreach (var x in ls.AsGodotArray<Godot.Collections.Dictionary>()) q.Add((x["edge_length"].AsSingle(), x["index_data"].AsByteArray().Length / w / 3));
			l[s] = ((n > 0 ? n : vc) / 3, q.ToArray());
		}
		if (m is ArrayMesh && m.ResourceName != "changing") meshLevels[m] = l; return l;
	}
	/// the triangles Godot draws of it when it is `dist` m away: px pixels to a metre at 1 m, off by at most `off` pixels
	int TrisAt(Mesh m, float scale, float dist, float px, float off)
	{
		if (m is not ArrayMesh || scale > 1e5f) return TrisOf(m); int n = 0;
		foreach (var (full, lods) in LevelsOf(m)) { int t = full; if (dist > 0) foreach (var (size, tris) in lods) { if (size * scale * px / dist > off) break; t = tris; } n += t; }
		return n;
	}
	public Dictionary<string, (long pic, long shadow)> CountTris()
	{
		var o = new Dictionary<string, (long pic, long shadow)>(); var cam = GetViewport().GetCamera3D(); var fr = cam.GetFrustum(); var look = -cam.GlobalBasis.Z; float px = GetViewport().GetVisibleRect().Size.X / 2 / WaterView.HalfView(cam).X, off = GetViewport().MeshLodThreshold; var cp = cam.GlobalPosition; float sd = Sky?.Sun is { ShadowEnabled: true } sun ? sun.DirectionalShadowMaxDistance : 0;
		void Walk(Node n, string kind)
		{
			if (n is Node3D { Visible: false }) return; if (n is Viewport && n != GetViewport()) return;
			if (n is GeometryInstance3D g)
			{
				var mm = (g as MultiMeshInstance3D)?.Multimesh; var mesh = mm?.Mesh ?? (g as MeshInstance3D)?.Mesh; long tris = TrisOf(mesh); int many = mm == null ? 1 : mm.VisibleInstanceCount < 0 ? mm.InstanceCount : mm.VisibleInstanceCount;
				if (tris > 0 && many > 0)
				{
					var box = g.GlobalTransform * (g.CustomAabb.Size != Vector3.Zero ? g.CustomAabb : g.GetAabb());   // (without a screen a MultiMesh does not know its own)
					 float d = (box.GetCenter() - cp).Length(); var sc = g.GlobalBasis.Scale; tris = many * (long)TrisAt(mesh, MathF.Max(sc.X, MathF.Max(sc.Y, sc.Z)) * g.LodBias, Detail.Reach(box, cp, look), px, off);
					bool range = (g.VisibilityRangeBegin <= 0 || d >= g.VisibilityRangeBegin) && (g.VisibilityRangeEnd <= 0 || d < g.VisibilityRangeEnd), inside = true;
					if (range) { foreach (var p in fr) if (p.DistanceTo(box.GetSupport(-p.Normal)) > 0) { inside = false; break; } }
					if (range)
					{
						var a = o.GetValueOrDefault(kind); if (inside && g.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly) a.pic += tris;
						if (g.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off && Near(box, cp) < sd) a.shadow += tris; o[kind] = a;
					}
				}
			}
			foreach (var c in n.GetChildren()) Walk(c, kind);
		}
		static float Near(Aabb b, Vector3 p) => (new Vector3(Math.Clamp(p.X, b.Position.X, b.End.X), Math.Clamp(p.Y, b.Position.Y, b.End.Y), Math.Clamp(p.Z, b.Position.Z, b.End.Z)) - p).Length();
		foreach (var c in GetChildren()) if (c == World) foreach (var w in c.GetChildren()) Walk(w, w.GetType().Name); else Walk(c, c.GetType().Name);
		return o;
	}
	string TrisLine() { var c = CountTris(); return $"picture {c.Values.Sum(q => q.pic) / 1000}k, shadows {c.Values.Sum(q => q.shadow) / 1000}k | " + string.Join(" ", c.OrderByDescending(q => q.Value.pic + q.Value.shadow).Where(q => q.Value.pic + q.Value.shadow > 5000).Select(q => $"{q.Key} {q.Value.pic / 1000}+{q.Value.shadow / 1000}")); }
}
