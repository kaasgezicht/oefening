using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What a train can tell you about its way (the train card, ui/Ui.Trains.cs, and the lines on the track, render/WayView.cs): the track from
// its front to where it goes, over the points it would choose now; and when it waits: for whom, the stretch that is taken, why, and what
// you could build so it happens less.
public partial class Trains
{
	/// part of a piece of track, run through from A to B (B < A: against its direction)
	public readonly record struct Stretch(Seg S, float A, float B) { public float Len => MathF.Abs(B - A); public int Dir => B >= A ? 1 : -1; }

	/// the way ahead to where it is going now (it may turn back at the end of a line once or twice). A train driven by hand: as the points lie, a kilometre
	public List<Stretch> WayOf(Train tr, float max = 30000)
	{
		var r = new List<Stretch>(); if (tr.Pose.Length == 0 || tr.Derailed != 0) return r; var st = tr.Auto ? Dest(tr) : null; if (!tr.Auto) max = 1000; else if (st == null) return r;
		var p = Lead(tr); Walk(ref p, st, tr, r, max, true); return r;
	}

	/// from p to the platform (or, st null, as the points lie); now: over the tracks that are free at this moment. False: it doesn't get there
	bool Walk(ref TPos p, Station st, Train tr, List<Stretch> r, float max, bool now)
	{
		var D = st == null ? null : net.DistMap(st); var s = net.SegById(p.Sid); int dir = p.Dir, turns = 0; float t = p.T, d = 0;
		for (int g = 0; s != null && d < max && g < 600; g++)
		{
			if (st != null && s.Id == st.Seg && (st.T - t) * dir > -1) { float to = Math.Clamp(st.T + dir * MathF.Min(st.Len / 2 - 3, tr.Length / 2), 0, s.L); if ((to - t) * dir > 0) r.Add(new(s, t, to)); p = new TPos { Sid = s.Id, T = (to - t) * dir > 0 ? to : t, Dir = dir }; return true; }
			if (D != null && !D.ContainsKey(TrackNet.K(s, dir))) return false;
			float e = dir > 0 ? s.L : 0; r.Add(new(s, t, e)); d += MathF.Abs(e - t); int node = dir > 0 ? s.B : s.A; var J = net.Junction(node); Seg n = net.Next(s, node, false);
			if (D != null && J != null && s == J.Trunk && (now && d < 1500 ? Pick(tr, J, node, D).i : Shortest(J, node)) is >= 0 and int bi) n = J.Branches[bi];   // (further on the tracks taken now will be free again)
			if (n == null) { if (D == null || ++turns > 5) return false; dir = -dir; t = e; continue; }
			dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n;
		}
		return false;
		int Shortest(TrackNet.Junc J, int node) { int k = -1; float v = float.MaxValue; for (int i = 0; i < J.Branches.Length; i++) if (D.TryGetValue(TrackNet.K(J.Branches[i], J.Branches[i].A == node ? 1 : -1), out float q) && q < v) { v = q; k = i; } return k; }
	}

	/// Red: the taken track; Place, Build ("signal", "track" or null): what would help, and where
	public sealed record WaitNews(List<int> For, List<Stretch> Red, string Text, string Advice, Vector3? Place, string Build);
	const float AdviceAfter = 20;   // a short wait is nothing to build for

	/// null: it isn't waiting for another train
	public WaitNews WaitOf(Train tr)
	{
		if (tr.WaitFor is not { Count: > 0 } ids || tr.Derailed != 0) return null; var who = ids.Select(ById).Where(t => t != null).ToList(); if (who.Count == 0) return null;
		// the first taken track on its way, block by block, as one stretch
		var red = new List<Stretch>(); bool Taken(Seg s, float t) => net.BlockAt(s.Id, t) is { } b && occ.TryGetValue(b, out var h) && h.Any(ids.Contains); bool over = false;
		var way = WayOf(tr, 8000);
		foreach (var w in way)
		{
			float a = w.A; var cuts = net.SignalsOn(w.S.Id, w.Dir).Select(g => g.T).Where(t => (t - w.A) * w.Dir > 0.5f && (w.B - t) * w.Dir > 0.5f).Append(w.B);
			foreach (float c in cuts) { bool on = net.Signals.Count > 0 && Taken(w.S, (a + c) / 2); if (on) { if (!red.Any(q => q.S == w.S && q.Dir != w.Dir)) red.Add(new(w.S, a, c)); } else if (red.Count > 0) { over = true; break; } a = c; }
			if (over) break;
		}
		if (red.Count == 0) foreach (var o in who) { var h = o.Head; for (float d = 0; d < o.Length; ) { var s = net.SegById(h.Sid); if (s == null) break; float room = h.Dir > 0 ? h.T : s.L - h.T, k = MathF.Min(room, o.Length - d); if (k > 0.1f) red.Add(new(s, h.T, h.T - h.Dir * k)); d += k; if (d >= o.Length - 0.1f) break; var q = Advance(h, -(k + 0.2f)); if (q.blocked || q.pos.Sid == h.Sid) break; h = q.pos; d += 0.2f; } }
		var ot = who[0]; float len = red.Sum(q => q.Len); string names = string.Join(" and ", who.Take(2).Select(t => t.Name)) + (who.Count > 2 ? $" and {who.Count - 2} more" : "");
		var at = ot.Arrived ? ot.NextStation : null; bool circle = WaitsFor(ot.Id, tr.Id);
		string text = $"Waits for {names}" + (circle ? ", which waits for this train too: one of them will back up soon." : at != null ? $", which stands at {at.Name} on the track ahead." : ot.Derailed != 0 ? ", which lies beside the rails ahead." : ot.WaitFor != null ? $", which waits for {ById(ot.WaitFor[0])?.Name ?? "another train"} itself." : $": the next {MathF.Max(10, MathF.Round(len / 10) * 10):0} m of track are taken.");
		if (tr.RedT < AdviceAfter || ot.Derailed != 0) return new(ids, red, text, null, null, null);
		// what would help
		if (net.Signals.Count == 0) return new(ids, red, text, "Signals keep trains apart: one at the way out of both tracks, at both ends of a loop.", null, "signal");
		var lead = Lead(ot); var on1 = red.FirstOrDefault(q => q.S?.Id == lead.Sid); bool same = on1.S != null && on1.Dir == lead.Dir && !circle;
		if (at != null && red.Any(q => q.S.Id == at.Seg) && !Beside(at.Seg)) return new(ids, red, text, $"A second track at {at.Name} (Parallel) would let trains pass each other there.", Spot(net.SegById(at.Seg), at.T), "track");
		if (same && len > ot.Length + tr.Length + 160 && Along(red, len / 2) is { } m && ClearOfPoints(m.s, m.t)) return new(ids, red, text, "A signal halfway the red track, for trains going this way, would let it follow sooner.", Spot(m.s, m.t), "signal");
		// trains the other way: the longest stretch without a second track
		List<Stretch> best = null, cur = null; foreach (var q in red) { if (Beside(q.S.Id)) { cur = null; continue; } if (cur == null || net.Junction(q.Dir > 0 ? q.S.A : q.S.B) != null) cur = new(); cur.Add(q); if (best == null || cur.Sum(x => x.Len) > best.Sum(x => x.Len)) best = cur; }
		float bl = best?.Sum(q => q.Len) ?? 0;
		if (!same && bl > 2 * tr.Length + 260 && Along(best, bl / 2) is { } k2) return new(ids, red, text, "A second track halfway (Parallel) would let trains pass each other there.", Spot(k2.s, k2.t), "track");
		return new(ids, red, text, null, null, null);

		static Vector3 Spot(Seg s, float t) { var q = TrackGeo.Point(s, t); return new(q.x, TrackGeo.Y(s, t), q.z); }
		static (Seg s, float t)? Along(List<Stretch> l, float d) { foreach (var q in l) { if (d <= q.Len) return (q.S, q.A + q.Dir * d); d -= q.Len; } return null; }
		bool ClearOfPoints(Seg s, float t) => (net.Junction(s.A) == null || t > 40) && (net.Junction(s.B) == null || s.L - t > 40);
		bool Beside(int sid) { foreach (var n in net.Junctions()) { var J = net.Junction(n.Id); foreach (var b in J.Branches) if (b.Id == sid) return true; } return false; }   // one of two tracks behind points
	}
}
