using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains at a crossing (rail/Diamond.cs): which one is on it or has it as its own.
public partial class Trains
{
	readonly HashSet<string> over = new();
	/// the crossings under the train and those it claimed that still lie ahead: taken. The rest of what it claimed is free again
	void OnDiamonds(Train tr)
	{
		over.Clear(); float L = tr.Length, most = net.Diamonds.Max(x => x.R); var h = tr.Pose.Length > 0 ? tr.Pose[0].Origin : Godot.Vector3.Zero; bool near = tr.Over != null || tr.Pose.Length == 0 || net.Diamonds.Any(x => (x.X - h.X) * (x.X - h.X) + (x.Z - h.Z) * (x.Z - h.Z) < (L + x.R + 20) * (L + x.R + 20)); if (!near) return;
		for (float d = -L - most; d <= most; d += 3) { var p = Go(tr.Head, d); if (p.s == null || p.blocked) continue; foreach (var x in net.DiamondsOn(p.s.Id)) if (MathF.Abs(x.T(p.s) - p.t) <= 1.6f && d <= x.R - 1 && d >= -L - x.R + 1) over.Add(x.Key); }
		if (tr.Over != null)
		{
			// it still comes that way: keep it
			var p = Lead(tr); var s = net.SegById(p.Sid); int dir = p.Dir; float t = p.T, far = 0; var ahead = new HashSet<string>(); for (int g = 0; s != null && far < 1500 && g < 1000; g++) { foreach (var x in net.DiamondsOn(s.Id)) if ((x.T(s) - t) * dir > -x.R) ahead.Add(x.Key); far += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A; var n = net.Next(s, node, false); if (n == null) break; dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n; }
			tr.Over.RemoveWhere(k => !ahead.Contains(k) && !over.Contains(k)); if (tr.Over.Count == 0) { tr.Over = null; tr.OverRes = null; } else foreach (var k in tr.Over) AddOcc(k, tr.Id); if (tr.OverRes != null) foreach (var b in tr.OverRes) AddOcc(b, tr.Id);
		}
		foreach (var k in over) AddOcc(k, tr.Id);
	}
	/// a train driven by hand: who is on a crossing between this signal and the next one
	List<int> Crosses(Train tr, Ev e)
	{
		if (net.Diamonds.Count == 0) return null; var s = net.SegById(e.Sid); float t = e.T, d = 0; int dir = e.Dir;
		for (int g = 0; s != null && g < 1000 && d < 5000; g++)
		{
			float end = net.SignalsOn(s.Id, dir).Select(q => (q.T - t) * dir).Where(a => a >= 0 && d + a > 0.5f).DefaultIfEmpty(1e9f).First(); foreach (var x in net.DiamondsOn(s.Id)) { float at = (x.T(s) - t) * dir; if (at > 0 && at < end && RedFor(x.Key, tr.Id)) return Holders(x.Key, tr.Id); }
			if (end < 1e8f) return null; d += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A; var n = net.Next(s, node, false); if (n == null) return null; dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n;
		}
		return null;
	}
}
