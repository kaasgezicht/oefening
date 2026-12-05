using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The grand station's second track (port of addTwin): a parallel track 7.2 m out on the side away from the building, over the
// platform plus 24 m each way, its ends left free for the player's switches; an island platform lies between the two tracks and
// the second track has its own platform on the outer side (a twin station without a building).
public partial class TrackNet
{
	public const float TwinGap = 7.2f, TwinRun = 24;

	/// a grand station's second track and its platform; null (and why) when it cannot be laid here
	public (Station twin, string msg) AddTwin(Station st)
	{
		if (!st.Town) return (null, "A second track comes with the grand station");
		if (st.Twin != 0 && Stations.Any(q => q.Id == st.Twin)) return (null, "This station already has a second track");
		var s0 = SegById(st.Seg); var fr = StationFrame(st); if (s0 == null || fr == null) return (null, "No track here");
		var away = -fr.Value.Basis.Z; float H = PlatformHalf(st) + TwinRun;
		// the stretch of line beside it, as (piece, ta, tb, d of t) with d the distance along the platform (+ ahead)
		var parts = new List<(Seg seg, float ta, float tb, Func<float, float> d)> { (s0, Math.Max(0, st.T - H), Math.Min(s0.L, st.T + H), t => t - st.T) };
		foreach (int sg in new[] { 1, -1 })
		{
			var seg = s0; int node = sg > 0 ? s0.B : s0.A; float dE = sg > 0 ? s0.L - st.T : st.T;
			for (int g = 0; dE < H && g < 40; g++)
			{
				var nx = LinkedAt(node, seg); if (nx.Count != 1) break; var n2 = nx[0]; if (parts.Any(p => p.seg == n2)) break;
				bool fromA = n2.A == node; float d0 = dE, len = Math.Min(n2.L, H - dE); int s1 = sg; var nn = n2;
				parts.Add(fromA ? (n2, 0, len, t => s1 * (d0 + t)) : (n2, n2.L - len, n2.L, t => s1 * (d0 + nn.L - t)));
				dE += n2.L; seg = n2; node = fromA ? n2.B : n2.A;
			}
		}
		foreach (var p in parts) if (p.seg.Spans != null && p.seg.Spans.Any(q => q.T1 > p.ta && q.T0 < p.tb)) return (null, "The second track cannot run over a bridge or through a tunnel here");
		// each part's exact offset, turned to run toward +d so they chain end to end
		var outp = new List<(Piece pc, float lo, Seg src, bool fwd, float ta, float tb, float fac)>();
		foreach (var p in parts)
		{
			if (p.tb - p.ta < 0.5f) continue; var s = p.seg; var qm = TrackGeo.Point(s, (p.ta + p.tb) / 2);
			float o = -MathF.Sin(qm.h) * away.X + MathF.Cos(qm.h) * away.Z < 0 ? -TwinGap : TwinGap;   // toward the side away from the building
			float fac = 1 - s.K * o; if (fac < 0.3f) return (null, "The curve is too tight for a second track here");
			int n = Math.Max(2, (int)MathF.Ceiling((p.tb - p.ta) / 2)); var prof = new float[n + 1];
			for (int i = 0; i <= n; i++) prof[i] = TrackGeo.Y(s, p.ta + (p.tb - p.ta) * i / n);
			bool fwd = p.d(p.tb) > p.d(p.ta); float t0 = fwd ? p.ta : p.tb; var q0 = TrackGeo.Point(s, t0);
			if (!fwd) Array.Reverse(prof);
			var pc = new Piece
			{
				X0 = q0.x - MathF.Sin(q0.h) * o, Z0 = q0.z + MathF.Cos(q0.h) * o, H0 = fwd ? q0.h : TrackGeo.WrapPi(q0.h + Mathf.Pi),
				K = (fwd ? 1 : -1) * s.K / fac, L = (p.tb - p.ta) * fac, Prof = prof, Y0 = prof[0], Y1 = prof[n]
			};
			outp.Add((pc, Math.Min(p.d(p.ta), p.d(p.tb)), s, fwd, p.ta, p.tb, fac));
		}
		outp.Sort((a, b) => a.lo.CompareTo(b.lo));
		// other track where the second track and its platform would go
		foreach (var e in outp)
			for (float t = 0; t <= e.pc.L; t += 3)
			{
				var q = TrackGeo.Point(e.pc, t);
				foreach (float off in new[] { 0f, 4 })
				{
					var w = new Vector3(q.x, 0, q.z) + away * off;
					var nt = NearestOnTrack(w.X, w.Z, 3.0f);
					if (nt != null && !parts.Any(pp => pp.seg.Id == nt.Value.seg.Id) && MathF.Abs(TrackGeo.Y(nt.Value.seg, nt.Value.t) - TrackGeo.Y(e.pc, t)) < 9) return (null, "Other track is in the way of the second track");
				}
			}
		int first = Segs.Count;
		AddPieces(null, outp.Select(e => e.pc).ToList());
		int ci = outp.FindIndex(e => e.src == s0); var ce = outp[ci]; var tseg = Segs[first + ci];
		float tC = (ce.fwd ? st.T - ce.ta : ce.tb - st.T) * ce.fac; var qc = TrackGeo.Point(tseg, tC);
		int side = MathF.Sign(-MathF.Sin(qc.h) * away.X + MathF.Cos(qc.h) * away.Z) >= 0 ? 1 : -1;
		var tw = new Station { Id = NextId++, Seg = tseg.Id, T = tC, Name = st.Name, Side = side, Len = st.Len, TwinOf = st.Id };
		Stations.Add(tw); st.Twin = tw.Id;
		Log.Info($"second track at {st.Name}: {outp.Count} pieces, {outp.Sum(e => e.pc.L):0} m, platform {tw.Len:0} m");
		RaiseChanged(); return (tw, "");
	}

	/// drops twin links to stations that are gone (and twins whose grand station is gone)
	void TidyTwins()
	{
		Stations.RemoveAll(q => q.TwinOf != 0 && !Stations.Any(m => m.Id == q.TwinOf));
		foreach (var q in Stations) if (q.Twin != 0 && !Stations.Any(m => m.Id == q.Twin)) q.Twin = 0;
	}
}
