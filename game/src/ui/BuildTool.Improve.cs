using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A better line for a stretch that is there (plan step G4), in the Route tool: before a start is chosen, the stretches where trains lose the most
// time are orange, with what could be won; one click looks for another line there. The label of a route between two points of one line says what
// it wins. Built, the bar offers to close the old track: it goes when it is empty (rail/Closing.cs).
public partial class BuildTool
{
	public List<Improve.Slow> Slow { get; private set; } = new(); int slowVer = -1; Plan gainFor; string gainText = "";
	public List<Seg> Old { get; private set; } List<Seg> newer; public bool CanClose => Old != null && Tool == Mode.Route && !Remove && Old.All(Net.Segs.Contains) && newer.All(Net.Segs.Contains);
	/// the speed the trains here run at (m/s): that of the fastest
	float LineSpeed => MathF.Max(60, main.World?.Trains?.List.Select(t => t.AutoKmh).DefaultIfEmpty(0).Max() ?? 0) / 3.6f;
	bool SlowOn => Active && Tool == Mode.Route && RtA == null && Plan == null && !Busy && !Remove && !Branch && !CanClose;
	void SlowStep()
	{
		if (!SlowOn) { ghost.ShowSlow(null, Cam.Dist); return; }
		if (slowVer != Net.Version) { slowVer = Net.Version; Slow = Improve.Find(Net, LineSpeed); } ghost.ShowSlow(Slow, Cam.Dist);
	}
	Improve.Slow SlowAt(Vector2 sp)
	{
		if (!SlowOn) return null; foreach (var q in Slow) foreach (float up in new[] { 0f, 4f }) { var p = q.Mid + new Vector3(0, up, 0); if (!Cam.Behind(p) && Cam.Unproject(p).DistanceTo(sp + new Vector2(0, up > 0 ? 20 * S : 0)) < (up > 0 ? 60 : 26) * S) return q; } return null;
	}
	/// both ends chosen at once, and the search
	public void TakeSlow(Improve.Slow q)
	{
		Route.End E(float d) { var (s, t0) = q.Run.At(d); float t = TrackNet.JoinAt(s, t0) ?? t0; var p = TrackGeo.Point(s, t); return new Route.End { JuncSeg = s, JuncT = t, X = p.x, Z = p.z, Y = TrackGeo.Y(s, t), H = p.h }; }
		if (!q.Run.L.All(o => Net.Segs.Contains(o.s))) { slowVer = -1; return; } RtA = E(q.A); RtB = E(q.B); wide = q; wider = 0; RunRoute();
	}
	Improve.Slow wide; int wider; public bool Wins(Plan p) => p?.Ok == true && GainSay(p).Contains("quicker") && !GainSay(p).StartsWith("No");
	/// the search for a better line is over and found none worth building: said, and all is as before
	void NoBetter() { wide = null; RouteClear(false); Info = "No quicker line was found there: something is in the way. Choose the two points yourself, or try Tunnels or Direct."; main.Toast("No quicker line was found there"); Show(); }
	/// no way between those two points: a little further out along the line there may be one. False: tried enough
	bool Wider(Route.End a, Route.End b)
	{
		if (wide == null || wider >= 4 || RtA != a || RtB != b) return false; wider++; float d = 60 * wider; var q = wide; bool Free(float from, float to) => !Net.Stations.Any(o => Net.SegById(o.Seg) is { } s && q.Run.Of(s, o.T) is { } at && at > from - o.Len / 2 - 15 && at < to + o.Len / 2 + 15);
		float A = MathF.Max(5, q.A - d), B = MathF.Min(q.Run.Len - 5, q.B + d); if (!Free(A, q.A)) A = q.A; if (!Free(q.B, B)) B = q.B; int w = wider; TakeSlow(new Improve.Slow(q.Run, A, B, q.Win, q.Mid)); wide = q; wider = w; return true;
	}
	/// what the route wins over the line that lies between the same two points; "" when none does
	string GainSay(Plan p)
	{
		if (p == null || p == gainFor) return gainText; gainFor = p; gainText = ""; if (!p.Ok || p.Start?.JuncSeg == null && p.Start?.Node == null || p.SnapSeg == null && p.Snap == null) return "";
		(Seg, float)? On(Seg s, float t, TNode n) => s != null ? (s, t) : n != null && Net.LastPiece(n) is { } l ? (l, l.A == n.Id ? 0 : l.L) : null;
		if (On(p.Start.JuncSeg, p.Start.JuncT, p.Start.Node) is not { } a || On(p.SnapSeg, p.SnapT, p.Snap) is not { } b || Improve.Between(Net, a.Item1, a.Item2, b.Item1, b.Item2) is not { } o) return "";
		float v = LineSpeed, was = Improve.Time(o.run, o.a, o.b, v), now = Improve.Time(p.Pieces, v); return gainText = $"{(was - now >= 1 ? $"{was - now:0} s quicker" : was - now > -1 ? "No quicker" : $"{now - was:0} s slower")} than the line there ({o.b - o.a:0} m)";
	}
	public string Gain => GainSay(Plan);
	void AfterRoute(int before) { newer = Net.Segs.Where(s => s.Id >= before).ToList(); newer = Chain(newer); Old = newer == null ? null : Net.OldWay(newer); if (Old != null) Info = $"Built and joined up. The old track ({Old.Sum(s => s.L):0} m) can go now: it closes, and is taken up when the last train has left it."; }
	/// the new pieces in order, without the halves of the line they join
	List<Seg> Chain(List<Seg> l) { var last = l.OrderBy(s => s.Id).ToList(); for (int i = 0; i < last.Count; i++) { var c = last.Skip(i).ToList(); bool ok = true; for (int k = 1; k < c.Count; k++) ok &= c[k].A == c[k - 1].B; if (ok && Net.Links(c[0].A) == 3 && Net.Links(c[^1].B) == 3) return c; } return null; }
	public void CloseOld()
	{
		if (!CanClose) { Old = null; return; } float m = Old.Sum(s => s.L); Net.Shut(Old, newer); Old = null; Fx(s => s.Undo); var t = main.World.Trains?.LastOnClosed; Info = t == null ? $"The old track is taken up, {m:0} m." : $"The old track is closed. It goes when {t.Name} has left it."; main.Toast(Info); Show();
	}
}
