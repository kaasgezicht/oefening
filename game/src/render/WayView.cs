using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The way of the train whose card is open, drawn on the track: a pale blue band from its front to the platform it is going to, red where
// another train holds the track it waits for, and a ring where a signal or a second track would help. A setting (Screen); not in the cab.
public partial class WayView : Node3D
{
	static readonly Color Blue = new(0.42f, 0.8f, 1f, 0.55f), RedC = new(1f, 0.24f, 0.12f, 0.75f);
	Main main; ImmediateMesh band; MeshInstance3D ring; Label3D label; double t; (int id, int first, int last, int n, float w, int red) sig; float from;
	public List<Trains.Stretch> Way { get; private set; } public Trains.WaitNews Wait { get; private set; } public bool Shown => band.GetSurfaceCount() > 0; public string RingSays => ring.Visible ? label.Text : null; public Vector3 RingAt => ring.Position;

	public void Init(Main m)
	{
		main = m; band = new ImmediateMesh();
		StandardMaterial3D M(bool through) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = through, AlbedoColor = new Color(1, 1, 1, through ? 0.22f : 1), RenderPriority = through ? 4 : 5 };
		foreach (bool through in new[] { true, false }) AddChild(new MeshInstance3D { Mesh = band, MaterialOverride = M(through), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });   // (faint through hills, trees and tunnels)
		ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.82f, OuterRadius = 1f, Rings = 32, RingSegments = 6 }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.95f, 0.75f), NoDepthTest = true, RenderPriority = 8 } }; AddChild(ring);
		label = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0009f, FontSize = 32, OutlineSize = 12, NoDepthTest = true, RenderPriority = 9, OutlineRenderPriority = 8, OutlineModulate = new Color(0.1f, 0.08f, 0.06f, 0.85f), Visible = false, Offset = new Vector2(0, 46) }; AddChild(label);
	}

	public override void _Process(double delta)
	{
		var T = main.World?.Trains; var tr = main.UiNode?.Selected; if (T != null && main.UiNode?.OrdersOf is { } ot && T.List.Contains(ot)) { OrdersDraw(ot, delta); return; } if (stops.Count > 0 && stopsOn) StopsOff(); if (T == null || tr == null || !Settings.D.TrainWay || main.Cam.Cab != null || main.Builder?.Active == true || !T.List.Contains(tr)) { if (sig.id != 0) Off(); return; }
		if ((t -= delta) > 0 && sig.id == tr.Id) return; t = 0.25;
		Way = T.WayOf(tr); Wait = T.WaitOf(tr); float w = Math.Max(1.1f, main.Cam.Dist * 0.0035f); w = MathF.Pow(1.2f, MathF.Round(MathF.Log(w) / MathF.Log(1.2f)));   // (in steps, so zooming doesn't make it anew all the time)
		var now = (tr.Id, Way.Count > 0 ? Way[0].S.Id : 0, Way.Count > 0 ? Way[^1].S.Id : 0, Way.Count, w, Wait == null ? 0 : Wait.Red.Aggregate(17, (h, q) => HashCode.Combine(h, q.S.Id, q.A, q.B)));
		float a = Way.Count > 0 ? Way[0].A : 0; if (now != sig || MathF.Abs(a - from) > 1) { sig = now; from = a; Draw(w); }
		ring.Visible = label.Visible = Wait?.Place != null; if (Wait?.Place is { } p) { float s = Math.Clamp(main.Cam.Dist * 0.02f, 3f, 60f); ring.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), p + Vector3.Up * 0.5f); label.Position = p + Vector3.Up; label.Text = Wait.Build == "signal" ? "a signal here" : "a second track here"; }
	}
	// ---- the stops being chosen (ui/Ui.Orders.cs): the whole way in gold, a number and name at every station, a ring round the marked one
	readonly List<Label3D> stops = new(); bool stopsOn; string osig; public List<string> StopSays => stops.Where(l => l.Visible).Select(l => l.Text).ToList(); static readonly Color Gold = new(1f, 0.78f, 0.28f, 0.75f);
	void StopsOff() { foreach (var l in stops) l.Visible = false; stopsOn = false; osig = null; Off(); }
	void OrdersDraw(Train tr, double delta)
	{
		var U = main.UiNode; var N = main.World.Net; stopsOn = true; float s = Math.Clamp(main.Cam.Dist * 0.02f, 3f, 60f); var mk = U.Marked; ring.Visible = mk != null; label.Visible = false; if (mk != null && N.StationFrame(mk) is { } mf) ring.Transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), mf * new Vector3(0, 1, 2));
		float w = MathF.Pow(1.2f, MathF.Round(MathF.Log(Math.Max(1.1f, main.Cam.Dist * 0.0035f)) / MathF.Log(1.2f))); var (line, bad) = U.OrdersWay; string now = $"{tr.Id};{tr.Line?.No},{tr.Line?.Col};{string.Join(",", tr.Orders)};{string.Join(",", bad)};{line.Count};{(line.Count > 0 ? line[0].S.Id : 0)};{w};{N.Stations.Count};{Settings.D.StationNames}"; if (now == osig) return; osig = now;
		// every piece once, however often it runs over it
		Way = line.GroupBy(q => q.S).SelectMany(g => { var L = new List<Trains.Stretch>(); foreach (var (a, b) in g.Select(q => (MathF.Min(q.A, q.B), MathF.Max(q.A, q.B))).OrderBy(q => q.Item1)) if (L.Count > 0 && a <= L[^1].B + 0.5f) L[^1] = new(g.Key, L[^1].A, MathF.Max(L[^1].B, b)); else L.Add(new(g.Key, a, b)); return L; }).ToList(); Wait = null; Draw(w, tr.Line is { } ln ? new Color(ln.Color, 0.8f) : Gold); int n = 0;
		foreach (var st in N.Stations.Where(q => q.TwinOf == 0))
		{
			if (N.StationFrame(st) is not { } f) continue; if (n == stops.Count) { var l = (Label3D)label.Duplicate(); l.FontSize = 32; AddChild(l); stops.Add(l); } var lb = stops[n++]; var P = main.World.Trains.Platforms(st).Select(q => q.Id).ToHashSet(); var at = Enumerable.Range(0, tr.Orders.Count).Where(i => P.Contains(tr.Orders[i])).ToList();
			lb.Visible = true; lb.Text = (at.Count > 0 ? string.Join(" · ", at.Select(i => i + 1)) + (at.Any(i => i < bad.Length && bad[i] != null) ? " ⚠" : "") : "") + (Settings.D.StationNames == true ? "" : (at.Count > 0 ? "  " : "") + st.Name); lb.Modulate = at.Count == 0 ? new Color(1, 1, 1, 0.75f) : at.Any(i => i < bad.Length && bad[i] != null) ? new Color(1f, 0.5f, 0.4f) : new Color(1f, 0.86f, 0.45f); lb.Position = f * new Vector3(0, 12, 4);
		}
		for (; n < stops.Count; n++) stops[n].Visible = false;
	}
	void Off() { sig = default; band.ClearSurfaces(); ring.Visible = label.Visible = false; Way = null; Wait = null; }

	void Draw(float w, Color? all = null)
	{
		band.ClearSurfaces(); var red = Wait?.Red ?? new(); if (Way.Count == 0 && red.Count == 0) return; bool any = false;
		void Band(Trains.Stretch q, Color c, float hw, float up)
		{
			if (q.Len < 0.2f) return; if (!any) { band.SurfaceBegin(Mesh.PrimitiveType.Triangles); any = true; } int n = Math.Max(1, (int)MathF.Ceiling(q.Len / (q.S.K == 0 ? 25 : 6))); Vector3 a0 = default, b0 = default;
			for (int i = 0; i <= n; i++)
			{
				float s = Mathf.Lerp(q.A, q.B, i / (float)n); var e = TrackGeo.Point(q.S, s); var o = new Vector3(e.x, TrackGeo.Y(q.S, s) + up, e.z); var side = new Vector3(-MathF.Sin(e.h), 0, MathF.Cos(e.h)) * hw; Vector3 a = o - side, b = o + side;
				if (i > 0) foreach (var v in new[] { a0, b0, b, a0, b, a }) { band.SurfaceSetColor(c); band.SurfaceAddVertex(v); }
				(a0, b0) = (a, b);
			}
		}
		foreach (var q in Way) foreach (var f in Free(q, red)) Band(f, all ?? Blue, w * 0.55f, 0.3f); foreach (var q in red) Band(q, RedC, w, 0.34f);
		if (any) band.SurfaceEnd();
	}
	/// what is left of a stretch beside the red parts
	static IEnumerable<Trains.Stretch> Free(Trains.Stretch q, List<Trains.Stretch> red)
	{
		float lo = MathF.Min(q.A, q.B), hi = MathF.Max(q.A, q.B); foreach (var (a, b) in red.Where(r => r.S == q.S).Select(r => (MathF.Min(r.A, r.B), MathF.Max(r.A, r.B))).OrderBy(r => r.Item1)) { if (a > lo) yield return new(q.S, lo, MathF.Min(a, hi)); lo = MathF.Max(lo, b); if (lo >= hi) yield break; }
		if (hi > lo) yield return new(q.S, lo, hi);
	}
}
