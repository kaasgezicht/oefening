using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains among trains: which track a train takes where the line divides, when it may pass a signal, and what it does when trains
// stand in each other's way (the web version takes the shortest track always, and two trains that meet in a passing loop wait for
// each other for ever). The rules, for trains that drive themselves:
//  1. A track held by another train counts as longer; one held by a train that waits for us is no way at all.
//  2. A signal shows clear when the train can go on to a place where it fits without standing on points or in a block behind it,
//     and when the next loop ahead has a track free: who enters a single line must be able to leave it at the other end.
//  3. The last free track of a loop is not taken behind a train going the same way while another comes the other way: that one needs it.
//  4. With no track free a train waits before the points, not on them, and chooses again as soon as one is free.
//  6. First come, first served: every step the train that has waited longest at a red asks first (Trains.Step).
//  7. A signal shows its lamps one way, but it divides the track for both: a train that comes from behind it also waits until the track beyond is free.
//  8. A stretch with signals for one way only is a one-way track: trains follow each other over it signal by signal, and rules 2 and 3 (about who comes the other way) don't count.
//  5. Trains that wait for each other in a circle all the same (an old save, a loop without enough signals): one backs up. Where that has not helped
//     (every track of two termini full, each train on its way to the other one) one goes to the nearest free track, out of the way, and on from there.
public partial class Trains
{
	readonly Dictionary<int, (int first, int facing)> onward = new();   // per train, this step: the first junction on its way, and the first where it has a choice
	const float HeldExtra = 600, StuckExtra = 1e5f, LastExtra = 2e5f;

	List<int> Holders(string b, int id) => b != null && occ.TryGetValue(b, out var s) ? s.Where(q => q != id).ToList() : new();
	Train ById(int id) { foreach (var t in List) if (t.Id == id) return t; return null; }

	/// does train o wait at a red for this one, straight or through others?
	bool WaitsFor(int o, int id)
	{
		var seen = new HashSet<int>(); var q = new Queue<int>(); q.Enqueue(o);
		while (q.TryDequeue(out int k)) { if (!seen.Add(k) || ById(k)?.WaitFor is not { } w) continue; foreach (int j in w) { if (j == id) return true; q.Enqueue(j); } }
		return false;
	}

	/// the first junction a train comes to, and the first it meets from the undivided side (turning back at the end of the line)
	(int first, int facing) Onward(Train tr)
	{
		if (onward.TryGetValue(tr.Id, out var r)) return r; r = (0, 0);
		var p = Lead(tr); var s = net.SegById(p.Sid); int dir = p.Dir;
		for (int g = 0; s != null && g < 1000; g++)
		{
			int node = dir > 0 ? s.B : s.A; var J = net.Junction(node);
			if (J != null) { if (r.first == 0) r.first = node; if (s == J.Trunk) { r.facing = node; break; } }
			var n = net.Next(s, node, false); if (n == null) { dir = -dir; continue; }
			dir = n.A == node ? 1 : -1; s = n;
		}
		onward[tr.Id] = r; return r;
	}

	/// the trains that hold a track from the points at `node` until the lines meet again (null: it is free), and the junction there
	(List<int> by, int far) Held(Train tr, Seg s, int node, int depth = 0)
	{
		var b0 = net.BlockAt(s.Id, s.A == node ? 0 : s.L); int dir = s.A == node ? 1 : -1; var own = new List<string>(); float d = 0;
		List<int> By(string but = null) { List<int> r = null; foreach (var b in own) if (b != but) foreach (int q in Holders(b, tr.Id)) { r ??= new(); if (!r.Contains(q)) r.Add(q); } return r; }
		int with = 0, against = 0;   // signals on it for us, and for trains the other way
		for (int g = 0; g < 400 && d < 3000; g++)
		{
			foreach (var q in net.SignalsOn(s.Id, dir)) if (q.Dir == dir) with++; else against++;
			if (with > 1 && against == 0) { var b1 = own.Count > 0 ? own[0] : net.BlocksOn(s.Id).FirstOrDefault(b => b != b0); return (RedFor(b1, tr.Id) ? Holders(b1, tr.Id) : null, 0); }
			foreach (var b in net.BlocksOn(s.Id)) if (b != b0 && !own.Contains(b)) own.Add(b);
			d += s.L; int end = dir > 0 ? s.B : s.A; var J = net.Junction(end);
			if (J != null)
			{
				if (s != J.Trunk) return (By(own.Count > 1 ? net.BlockAt(s.Id, dir > 0 ? s.L : 0) : null), end);   // the block that begins at the far points is the line beyond, not this track
				var by = By();
				if (depth > 2) return (by, 0);
				var k = J.Branches.Select(q => Held(tr, q, end, depth + 1)).ToList(); if (by == null && k.All(q => q.by != null)) by = k.SelectMany(q => q.by).Distinct().ToList();   // a ladder: free while one of its tracks is
				return (by, k[0].far);
			}
			var n = net.Next(s, end, false); if (n == null) break; dir = n.A == end ? 1 : -1; s = n;
		}
		return (By(), 0);
	}

	/// the branch a train takes at a junction (-1: neither leads to where it is going), and the trains it has to wait for before it may (null: none)
	(int i, List<int> by) Pick(Train tr, TrackNet.Junc J, int node, Dictionary<int, float> D)
	{
		int bi = -1; float bv = float.MaxValue; List<int> bb = null; bool sig = net.Signals.Count > 0;
		var h = new (List<int> by, int far)[J.Branches.Length]; if (sig) for (int i = 0; i < h.Length; i++) h[i] = Held(tr, J.Branches[i], node);
		for (int i = 0; i < J.Branches.Length; i++)
		{
			var b = J.Branches[i]; if (!D.TryGetValue(TrackNet.K(b, b.A == node ? 1 : -1), out float v)) continue;
			var by = h[i].by;
			if (by != null) v += by.Any(q => WaitsFor(q, tr.Id)) ? StuckExtra : HeldExtra;
			else if (sig && h[i].far != 0)
			{
				// the last free track, behind trains that go our way, with one coming towards us: leave it to that one
				var o = h[1 - i]; int far = h[i].far;
				if (o.by != null && o.by.All(q => ById(q) is { } t && Onward(t).first == far) && List.Find(t => t != tr && !o.by.Contains(t.Id) && Onward(t).facing == far) is { } c) { v += LastExtra; by = o.by.Append(c.Id).ToList(); }
			}
			if (v < bv) { bv = v; bi = i; bb = by; }
		}
		return (bi, bb);
	}

	/// may this train pass the signal (rules 2 and 3): the blocks it needs beyond it, or the trains it waits for
	(List<string> need, List<int> by) Ask(Train tr, Ev e, Dictionary<int, float> D)
	{
		var s = net.SegById(e.Sid); float t = e.T, d = 0, L = tr.Length; int dir = e.Dir; string cur = net.BlockAt(e.Sid, e.T + e.Dir * 0.2f); var here = e.O as TrackNet.Diamond;   // (at a crossing: the block it is in already)
		var need = new List<string> { cur }; if (here == null && RedFor(cur, tr.Id)) return (need, Holders(cur, tr.Id));
		if (!tr.Auto) return (need, Crosses(tr, e));
		float clear = 0;   // the train's tail must come at least this far: past the signal and past the last points
		int with = 0, against = 0; bool fits = false; List<int> ahead = null;   // it has a place to stand; then only: who is on the line from there to the next choice
		// the crossings on this piece as far as `to`: one it has to pass before it can stand must be free, and its tail must get clear of it
		float seen = 0; bool own = here == null;   // own: still in the block this signal guards, where every crossing counts
		List<int> Cross(float to)
		{
			if (fits && !own) return null; foreach (var x in net.DiamondsOn(s.Id).OrderBy(x => x.T(s) * dir)) { float at = (x.T(s) - t) * dir; if (at + x.R < 0 || at > to || at <= seen) continue; seen = at; if (d + at - x.R - 4 - L >= clear && x != here && !own) { fits = true; return null; } if (RedFor(x.Key, tr.Id)) return Holders(x.Key, tr.Id); need.Add(x.Key); clear = MathF.Max(clear, d + at + x.R); } return null;
		}
		for (int g = 0; s != null && g < 300 && d < 20000; g++)
		{
			seen = -99; foreach (var q in net.SignalsOn(s.Id, dir))
			{
				float at = (q.T - t) * dir; if (at < 0 || d + at < 0.5f) continue; if (q.Dir == dir) with++; else against++; if (Cross(at) is { } taken) return (need, taken); own = false;
				if (d + at - 8 - L >= clear) fits = true;   // room to stand before the next signal
				var nb = net.BlockAt(s.Id, q.T + dir * 0.2f); if (nb == cur) continue;
				if (fits) { cur = nb; if (RedFor(nb, tr.Id)) foreach (int o in Holders(nb, tr.Id)) { ahead ??= new(); if (!ahead.Contains(o)) ahead.Add(o); } continue; }
				if (RedFor(nb, tr.Id)) return (need, Holders(nb, tr.Id));
				cur = nb; need.Add(nb);
			}
			if (Cross(1e9f) is { } held) return (need, held); d += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A; var J = net.Junction(node); Seg n; if (J != null) clear = d + 8;
			if (fits && J != null && s != J.Trunk) return (need, null);   // it stands on a track of its own, others can pass
			if (J != null && s == J.Trunk)
			{
				if (fits && with > 0 && against == 0 && (ahead == null || ahead.All(o => ById(o) is not { } t || Onward(t).first == node))) return (need, null);   // a one-way track: it can stand at the next signal
				var (i, by) = D == null ? (-1, null) : Pick(tr, J, node, D); if (by != null) return (need, by);
				if (fits)
				{
					// on a single line between here and the next points: nobody coming towards us, and a track left over for each of us
					if (ahead == null) return (need, null); var face = ahead.Where(o => ById(o) is { } t && Onward(t).first != node).ToList(); if (face.Count > 0) return (need, face);
					return (need, J.Branches.Count(b => Held(tr, b, node).by == null) > ahead.Count ? null : ahead);
				}
				n = i >= 0 ? J.Branches[i] : net.Next(s, node, false);
			}
			else n = net.Next(s, node, false);
			if (n == null) return (need, ahead);   // the end of the line: who is there comes back this way
			dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n;
		}
		return (need, null);
	}

	double untangleAt; const float BackAfter = 45;
	/// trains that wait for each other in a circle, or behind one that does: one that can turns round and goes back, each in turn
	void Untangle()
	{
		if (Now < untangleAt) return; untangleAt = Now + 5; List<Train> stuck = null;
		foreach (var t in List) if (t.WaitFor != null && t.RedT > BackAfter && MathF.Abs(t.V) < 0.1f) (stuck ??= new()).Add(t);
		if (stuck == null) return;
		var circle = stuck.Where(t => WaitsFor(t.Id, t.Id)).ToList(); if (circle.Count == 0) return;
		foreach (var t in stuck.Where(t => circle.Contains(t) || circle.Any(c => WaitsFor(t.Id, c.Id))).OrderBy(t => t.BackAt).ThenBy(t => circle.Contains(t) ? 0 : 1))
			if (Now - t.BackAt < 400 && StepAside(t) || BackUp(t)) { t.BackAt = Now; untangleAt = Now + BackAfter; return; }
	}

	/// go to a free track further on first, when the way there is clear: whoever needs this one can come in
	bool StepAside(Train tr)
	{
		var p = Lead(tr); var s = net.SegById(p.Sid); if (s == null) return false; int other = tr.WaitFor[0]; var ways = new List<(float d, Station to)>();
		foreach (var n in net.Junctions()) foreach (var b in net.Junction(n.Id).Branches)
			{
				// the whole track from these points to the next (it may lie there in many short pieces): long enough, nobody on it, and not the one it stands on
				var run = new List<Seg>(); float L = 0; var q = b; int at = n.Id; while (q != null && run.Count < 400 && !run.Contains(q)) { run.Add(q); L += q.L; at = q.A == at ? q.B : q.A; if (net.Junction(at) != null) break; q = net.Next(q, at, false); }
				if (L <= tr.Length + 40 || run.Contains(s) || run.Any(z => net.BlocksOn(z.Id).Any(k => occ.ContainsKey(k ?? "")))) continue; float half = L / 2; int i = 0; while (i < run.Count - 1 && half > run[i].L) half -= run[i++].L; var m = run[i]; if (ways.Any(w => w.to.Seg == m.Id)) continue;
				bool fwd = i == 0 ? m.A == n.Id : m.A == run[i - 1].A || m.A == run[i - 1].B; var to = new Station { Id = -m.Id, Seg = m.Id, T = fwd ? half : m.L - half, Name = "a free track" }; if (net.DistTo(to, s, p.T, p.Dir) is { } d) ways.Add((d, to));
			}
		foreach (var (_, to) in ways.OrderBy(w => w.d).Take(8))
		{
			var e = Scan(tr, 400).Find(q => q.Type is "signal" or "points" or "end"); if (e == null || e.Type == "end") return false; var D = net.DistMap(to);
			if ((e.Type == "signal" ? Ask(tr, e, D).by : Pick(tr, net.Junction(((TNode)e.O).Id), ((TNode)e.O).Id, D).by) != null) continue;
			tr.Aside = to; tr.AsideTill = Now + 300; tr.WaitFor = null; tr.RedT = 0; Log.Info($"{tr.Name} makes room for {ById(other)?.Name}"); Say?.Invoke($"{tr.Name} makes room for {ById(other)?.Name}"); return true;
		}
		return false;
	}

	/// turn round and go back, when the way back is clear
	bool BackUp(Train tr)
	{
		int other = tr.WaitFor[0];
		tr.Rev = -tr.Rev; onward.Remove(tr.Id); var st = Dest(tr); var D = st == null ? null : net.DistMap(st); bool ok = true;
		foreach (var e in Scan(tr, 6000))
		{
			if (e.Type == "end") { ok = e.D > 40; break; }
			if (e.Type == "points" && D != null && Pick(tr, net.Junction(((TNode)e.O).Id), ((TNode)e.O).Id, D).by != null) { ok = false; break; }
			if (e.Type == "signal") { ok = Ask(tr, e, D).by == null; break; }
		}
		if (!ok) { tr.Rev = -tr.Rev; onward.Remove(tr.Id); return false; }
		tr.WaitFor = null; tr.RedT = 0; tr.StopRem = null; tr.Dwell = 0; tr.Arrived = false; tr.Status = $"Backing up for {ById(other)?.Name}";
		Log.Info($"{tr.Name} backs up for {ById(other)?.Name}"); Say?.Invoke($"{tr.Name} backs up to let {ById(other)?.Name} pass"); return true;
	}
}
