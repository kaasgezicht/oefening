using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The old track after a better one was laid beside it (plan step G4): closed first (Seg.Shut: no train is sent into it any more, one that is on it
// drives out), and taken up when it is empty. Its signals stand on the new track too, as far along.
public partial class TrackNet
{
	/// the track between the two junctions of a line just laid, the other way than over the new pieces: only when it is one run without junctions or stations
	public List<Seg> OldWay(List<Seg> laid)
	{
		if (laid.Count == 0 || !laid.All(Segs.Contains)) return null; int a = laid[0].A, b = laid[^1].B; if (a == b || Links(a) != 3 || Links(b) != 3) return null;
		foreach (var s0 in Segs.Where(s => (s.A == a || s.B == a) && s != laid[0]))
		{
			var l = new List<Seg>(); var s = s0; int n = a;
			for (int g = 0; g < 4000; g++) { l.Add(s); n = s.A == n ? s.B : s.A; if (n == b) return l.Any(q => laid.Contains(q) || Stations.Any(o => o.Seg == q.Id)) ? null : l; if (Links(n) != 2) break; s = Segs.First(q => q != s && (q.A == n || q.B == n)); }
		}
		return null;
	}
	public bool Closing => Segs.Any(s => s.Shut);
	/// closes the old way: the points lie for the new one, its signals are on the new one as well
	public void Shut(List<Seg> old, List<Seg> laid)
	{
		PushUndo(); int a = laid[0].A, b = laid[^1].B; float L0 = old.Sum(s => s.L), L1 = laid.Sum(s => s.L), at = 0; int node = a;
		if (!Signals.Any(g => laid.Any(s => s.Id == g.Seg))) foreach (var s in old)
			{
				bool f = s.A == node; foreach (var g in Signals.Where(g => g.Seg == s.Id).ToList())
				{
					float d = Math.Clamp((at + (f ? g.T : s.L - g.T)) / L0 * L1, 14, L1 - 14); int i = 0; while (i < laid.Count - 1 && d > laid[i].L) d -= laid[i++].L;
					Signals.Add(new Signal { Id = NextId++, Seg = laid[i].Id, T = Math.Clamp(d, 0.5f, laid[i].L - 0.5f), Dir = f ? g.Dir : -g.Dir });   // (new pieces run from A to B)
				}
				at += s.L; node = f ? s.B : s.A;
			}
		foreach (var s in old) { var c = s.Copy(); c.Shut = true; Segs[Segs.IndexOf(s)] = c; }
		ClearRouting(); foreach (int n in new[] { a, b }) if (Junction(n) is { } J && Array.FindIndex(J.Branches.ToArray(), q => !q.Shut) is >= 0 and var i && J.Branches[i] is { } br && laid.Any(q => q.Id == br.Id)) Node(n).Sw = i;
		RaiseChanged();
	}
	/// closed pieces go when they are empty. Part of the same undo step as the closing. How many metres went
	public float TakeUp(Func<Seg, bool> busy)
	{
		var l = Segs.Where(s => s.Shut).ToList(); if (l.Count == 0 || l.Any(busy)) return 0; var ids = l.Select(s => s.Id).ToHashSet(); Segs.RemoveAll(s => ids.Contains(s.Id)); Signals.RemoveAll(g => ids.Contains(g.Seg)); Nodes.RemoveAll(n => Links(n.Id) == 0); RaiseChanged(); return l.Sum(s => s.L);
	}
	/// closed after all not: open again
	void Reopen() { for (int i = 0; i < Segs.Count; i++) if (Segs[i].Shut) { Segs[i] = Segs[i].Copy(); Segs[i].Shut = false; } }
}

public partial class Trains
{
	/// closed track that is empty is taken up (looked at twice a second)
	public Action<float> TakenUp; double shutT;
	void ClosedTrack() { if (Now < shutT && Now > shutT - 1) return; shutT = Now + 0.5; if (!net.Closing) return; float m = net.TakeUp(s => On(s.Id) != null); if (m > 0) { Log.Info($"old track taken up, {m:0} m"); TakenUp?.Invoke(m); } }
	/// the first train still on closed track
	public Train LastOnClosed => net.Segs.Where(s => s.Shut).Select(s => On(s.Id)).FirstOrDefault(t => t != null);
}
