using System;
using System.Collections.Generic;
using Godot;

namespace Trein;

// What a click (A on the pad: at the crosshair) would take, lit up before you press, in every tool: a white ring on the spot of the
// line or the ground, the junction or the gold ring it would use, red on what it would take away or cannot use. It follows the
// same rules as Tap. And the heights of new track (Draw and Route): along the ground, or one even grade from end to end.
public partial class BuildTool
{
	public readonly record struct Aim(string Kind, Vector3 P, Seg Seg, bool Bad, int Way = 0, float T = 0, int Id = 0);   // Kind: ring, line, switch, signal, station, piece, ground; Way: the trains the signal is for after the tap, at T on Seg
	public Aim? AimNow { get; private set; }
	(Vector2, Vector3, Vector3, Mode, bool, bool, bool, object, object, int, int, int, int) aimKey;
	Vector3? turnedAt;   // (where it was tapped, when it moved on from there: a tap there still means this signal)
	int turnedId;   // the signal the last tap turned round: the next tap on it takes it away

	public bool AimLit => ghost.AimShown || AimNow?.Kind == "ring" && ghost.Hover != null || AimNow is { Kind: "piece" } p && p.Seg == LastSeg;

	void AimStep()
	{
		var sp = Pad.Active ? GetViewport().GetVisibleRect().Size / 2 : mouseAt;
		bool off = main.SheetOpen || Busy || stroke != null || Lift != null || !Pad.Active && (sp.X < 0 || downAt.Count > 0 || GetViewport().GuiGetHoveredControl() != null);
		if (off) { if (AimNow != null) { AimNow = null; ghost.ShowAim(null, null, false, 0); ghost.ShowAimWay(null, 0, 0, false, 0); } aimKey = default; return; }
		var key = (sp, Cam.GlobalPosition, Cam.GlobalBasis.Z, Tool, Remove, Branch, NewLine, (object)Plan, (object)RtA ?? Cur, Net.Segs.Count, Net.Signals.Count, Net.Stations.Count, Net.UndoCount);
		if (key == aimKey) return; aimKey = key;
		var a = AimAt(sp); AimNow = a; ghost.ShowAimWay(a?.Way is null or 0 ? null : a.Value.Seg, a?.T ?? 0, a?.Way ?? 0, a?.Bad == true, Cam.Dist); if (a == null) { ghost.ShowAim(null, null, false, 0); return; }
		var v = a.Value; bool lit = v.Kind == "ring" && ghost.Hover != null && new Vector3(ghost.Hover.X, ghost.Hover.Y, ghost.Hover.Z) == v.P;   // (it is lit already)
		ghost.ShowAim(lit || v.Kind == "piece" ? null : v.P, v.Kind == "piece" && v.Seg != LastSeg ? v.Seg : null, v.Bad, Cam.Dist);
	}

	/// what a tap at this place of the screen would take
	public Aim? AimAt(Vector2 sp)
	{
		if (Pick(sp) is not { } h) return null; float d = Cam.Dist;
		Aim? Line((Seg seg, float t, float d)? q, bool ends = false) { if (q == null) return null; var (s, t, _) = q.Value; var p = TrackGeo.Point(s, t); return new Aim("line", new Vector3(p.x, TrackGeo.Y(s, t), p.z), s, ends && (t < 4 || t > s.L - 4)); }
		Aim Ground() => new("ground", new Vector3(h.X, main.World.T.Surface(h.X, h.Z), h.Z), null, false); static Aim Ring(TNode n) => new("ring", new Vector3(n.X, n.Y, n.Z), null, false); static Aim Switch(TNode n) => new("switch", new Vector3(n.X, n.Y, n.Z), null, false);
		if (Tool == Mode.Station)
		{
			if (Remove) return Net.StationNear(h.X, h.Z, Math.Max(25, d * 0.05f)) is { } st && Net.StationFrame(st) is { } f ? new Aim("station", f * new Vector3(0, 1, 6), null, true) : null;
			return Line(Net.NearestOnTrack(h.X, h.Z, Math.Max(12, d * 0.06f))) ?? Ground();
		}
		if (Tool == Mode.Parallel && !Remove && !Branch) return Line(LineNear(sp));
		float reach = Math.Max(8, d * 0.03f);
		if (Tool == Mode.Signal && !Remove)
		{
			if (Net.JunctionNear(h.X, h.Z, reach * 0.8f) is { } j) return Switch(j);
			if (SignalAt(h, reach) is { } g && Line((Net.SegById(g.Seg), g.T, 0)) is { } at) return at with { Kind = "signal", Bad = Goes(g), Way = Goes(g) ? g.Dir : NextWay(g), T = g.T, Id = g.Id };
			// (beside a platform the ring shows the place further on where it will stand)
			if (Net.NearestOnTrack(h.X, h.Z, reach) is not { } q) return null; var (ps, pt, pd) = Net.PastPlatform(q.seg, q.t, SideWay(q.seg, q.t, h)); return Line((ps, pt, 0)) is { } on ? on with { Way = pd, T = pt } : null;
		}
		if (Remove) return Line(Net.NearestOnTrack(h.X, h.Z, Math.Max(6, d * 0.03f))) is { } r ? r with { Kind = "piece", Bad = true } : null;
		if (Tool == Mode.Route)
		{
			if (Plan != null && !Peek) return null; if (SlowAt(sp) is { } sl) { var (ss, tt) = sl.Run.At((sl.A + sl.B) / 2); return Line((ss, tt, 0)); } var e = EndAt(sp, h); if (e.Node != null) return Ring(e.Node);
			return e.JuncSeg != null ? Line((e.JuncSeg, e.JuncT, 0)) : Ground();
		}
		if (Tool == Mode.Draw)
		{
			if (EndNear(sp) is { } n) return Ring(n); var q = Net.NearestOnTrack(h.X, h.Z, Math.Max(4, d * 0.012f));
			return q != null && q.Value.t > 4 && q.Value.t < q.Value.seg.L - 4 ? Line(q) : Ground();
		}
		if (Branch) return Line(Net.NearestOnTrack(h.X, h.Z, Math.Max(6, d * 0.03f)), true);
		if (EndNear(sp) is { } ring) return Ring(ring);
		if (!NewLine && Net.JunctionNear(h.X, h.Z, reach * 0.8f) is { } jn) return Switch(jn);
		return NewLine || Cur == null && Net.Segs.Count == 0 ? Ground() : null;
	}

	/// the signal you point at, also at the place it has just moved on from
	Signal SignalAt(Vector3 h, float reach) => Net.SignalNear(h.X, h.Z, reach) ?? (turnedId != 0 && turnedAt is { } old && new Vector2(old.X - h.X, old.Z - h.Z).Length() < reach ? Net.Signals.Find(x => x.Id == turnedId) : null);

	/// what a tap does to a signal: turn it round, or (just turned) take it away
	bool Goes(Signal g) => g.Dir != 0 && g.Id == turnedId; static int NextWay(Signal g) => g.Dir == 0 ? 1 : -g.Dir;
	/// a new signal stands on the side of the track you point at, and so is for the trains that have it on their left
	static int SideWay(Seg s, float t, Vector3 h) { var q = TrackGeo.Point(s, t); return (h.X - q.x) * -MathF.Sin(q.h) + (h.Z - q.z) * MathF.Cos(q.h) > 0.05f ? -1 : 1; }

	// ---- heights of new track

	List<Vector2> drawn; (Route.Result res, Route.End a, Route.End b, Route.Prefer prefer)? found;   // what the shown plan was made from: other heights need no new stroke or search

	public void SetFollow(bool follow)
	{
		if (follow == RailSettings.FollowProfile) return;
		RailSettings.FollowProfile = follow; Settings.D.EvenTrack = !follow; Settings.Save();
		if (Plan != null && Tool == Mode.Draw && drawn != null) { stroke = drawn; MakeStroke(); stroke = null; }
		else if (Plan != null && Tool == Mode.Route && found is { } f) { Plan = PlanOf(f.res, f.a, f.b, f.prefer); LookCheaper(f.a, f.b, f.prefer, Plan); Info = Peek ? PeekInfo() : KeptInfo(); Show(); }
		Changed?.Invoke();
	}
}
