using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A second track beside a stretch of line: the exact offset of every piece (same heading, curvature k/(1 − k·o)) at the height of the
// line beside it, as AddTwin does for a grand station, over any length; at either end it can run into the line through a crossover
// (an S-curve between two switches). It keeps clear of platforms, tunnels, bridges and other track, or says why it cannot.
public partial class TrackNet
{
	public const float ParGap = 4.5f, ParBridge = 6, ParTunnel = 8.5f;   // apart: in the open, on bridges (two decks), in tunnels (two bores)
	public class Parallel
	{
		public Plan Plan; public float Gap; public (Seg seg, float t) A, B; public bool JoinA, JoinB; public string Bad;
		public List<Way> Path;
	}
	public struct Way { public Seg Seg; public float T0, T1, D0; public int Dir; public float D1 => D0 + MathF.Abs(T1 - T0); }   // travelled from T0 to T1; D0: distance from the start

	/// along the line from one point to another, straight on over junctions; null: not the same line (or more than 6 km)
	List<Way> PathTo(Seg a, float ta, Seg b, float tb)
	{
		List<Way> best = null; float bl = 6000;
		foreach (int d0 in new[] { 1, -1 })
		{
			var r = new List<Way>(); var s = a; float t = ta, len = 0; int dir = d0; var seen = new HashSet<int>();
			while (len < bl)
			{
				if (s == b && (tb - t) * dir >= 0 && (r.Count > 0 || a == b)) { r.Add(new Way { Seg = s, T0 = t, T1 = tb, D0 = len, Dir = dir }); len += MathF.Abs(tb - t); if (len < bl) { bl = len; best = r; } break; }
				float e = dir > 0 ? s.L : 0; if (MathF.Abs(e - t) > 0.01f) r.Add(new Way { Seg = s, T0 = t, T1 = e, D0 = len, Dir = dir }); len += MathF.Abs(e - t); if (!seen.Add(s.Id)) break;
				int node = dir > 0 ? s.B : s.A; var n = NextAt(s, node); if (n == null) break; dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n;
			}
		}
		return best;
	}

	static (float x, float z, float h, float y, Way w, float t) OnWay(List<Way> p, float d)
	{
		var w = p[^1]; foreach (var q in p) if (d <= q.D1) { w = q; break; }
		float t = Math.Clamp(w.T0 + w.Dir * (d - w.D0), 0, w.Seg.L); var o = TrackGeo.Point(w.Seg, t); return (o.x, o.z, w.Dir > 0 ? o.h : TrackGeo.WrapPi(o.h + Mathf.Pi), TrackGeo.Y(w.Seg, t), w, t);
	}

	/// where a crossover may start: not within 8 m of a loose end; on a joint near by, the joint itself; not at another junction
	(float t, string bad) JoinSpot(Seg s, float t)
	{
		foreach (bool atB in new[] { false, true })
		{
			float d = atB ? s.L - t : t; if (d > 8) continue; int n = Links(atB ? s.B : s.A);
			if (n >= 3) return (t, "too close to another junction"); if (n == 2 && d < 6) return (atB ? s.L : 0, null);
			if (n == 1) return s.L < 20 ? (t, "too close to the end of the line") : (atB ? s.L - 8 : 8, null);
		}
		return (t, null);
	}

	/// the parallel track from A to B on one side (side +1: right of the way from A to B, −1: left), `gap` metres away or as far as what stands beside it needs
	public Parallel PlanParallel(Seg sa, float ta, Seg sb, float tb, int side, float gap, bool joinA, bool joinB)
	{
		var P = new Parallel { Gap = gap, JoinA = joinA, JoinB = joinB };
		if (joinA) { var (t, bad) = JoinSpot(sa, ta); ta = t; if (bad != null) P.Bad = "The join at the start is " + bad; } if (joinB) { var (t, bad) = JoinSpot(sb, tb); tb = t; if (bad != null) P.Bad = "The join at the end is " + bad; }
		P.A = (sa, ta); P.B = (sb, tb); var path = P.Path = PathTo(sa, ta, sb, tb); if (path == null || path.Count == 0) { P.Bad = "That is not on the same line: click further along the line you started on"; return P; }
		float len = path[^1].D1; if (len < 12) { P.Bad = "Go on along the line and click where the second track should end"; return P; }
		string why = "";
		void Need(float g, string w) { if (P.Gap < g) { P.Gap = g; why = w; } }
		// what stands along the line
		foreach (var w in path)
			foreach (var st in Stations)
			{
				if (st.Seg != w.Seg.Id) continue; float d = w.D0 + (st.T - w.T0) * w.Dir, h = PlatformHalf(st) + 4; if (d < -h || d > len + h) continue;
				if (st.Side * w.Dir == side) P.Bad ??= $"The building and platform of {st.Name} are on this side: ⇅ takes the other side";
				else { Need(TwinGap, $"beside {st.Name}"); if (st.Town && P.Gap > TwinGap + 0.4f) P.Bad ??= $"Beside the grand station {st.Name} the second track lies {TwinGap:0.0} m away (island platform and footbridge)"; }
			}
		foreach (var w in path) if (w.Seg.Spans != null) foreach (var sp in w.Seg.Spans) if (sp.T1 > Math.Min(w.T0, w.T1) && sp.T0 < Math.Max(w.T0, w.T1)) { if (sp.Type == 't') Need(ParTunnel, "beside the tunnel"); else Need(ParBridge, "beside the bridge"); }
		float Rmin = Math.Max(RailSettings.MinRadius, 20); var pieces = new List<Piece>(); float da = 0, db = 0;
		for (int round = 0; round < 3; round++)
		{
			pieces.Clear(); da = db = 0; float o = side * P.Gap; string bad = null;
			(float x, float z, float h) Off(float d) { var q = OnWay(path, d); return (q.x - MathF.Sin(q.h) * o, q.z + MathF.Cos(q.h) * o, q.h); }
			// a crossover: the shortest S-curve that keeps to the curve limit; its heights are those of the line beside it, so the rails meet
			(List<Piece> p, float d) Join(bool start)
			{
				for (float D = 25; D <= Math.Min(260, len - 5); D *= 1.06f)
				{
					float d0 = start ? 0 : len - D, d1 = d0 + D; var l0 = OnWay(path, d0); var l1 = OnWay(path, d1); var q0 = start ? (l0.x, l0.z, l0.h) : Off(d0); var q1 = start ? Off(d1) : (l1.x, l1.z, l1.h);
					var b = TrackGeo.Biarc(q0.Item1, q0.Item2, q0.Item3, q1.Item1, q1.Item2, q1.Item3); if (b == null || b.Count == 0 || b.Any(p => MathF.Abs(p.K) > 1.02f / Rmin)) continue;
					float tot = b.Sum(p => p.L), s = 0; foreach (var p in b) { int n = Math.Max(2, (int)MathF.Ceiling(p.L / 2)); p.Prof = new float[n + 1]; for (int i = 0; i <= n; i++) p.Prof[i] = OnWay(path, d0 + D * (s + p.L * i / n) / tot).y; p.Y0 = p.Prof[0]; p.Y1 = p.Prof[n]; s += p.L; }
					return (b, D);
				}
				return (null, 0);
			}
			var ja = joinA ? Join(true) : default; var jb = joinB ? Join(false) : default;
			if (joinA && ja.p == null || joinB && jb.p == null) bad = $"The curve is too tight for a crossover at the {(joinA && ja.p == null ? "start" : "end")}: start on straighter track, or leave that end loose";
			else if (ja.d + jb.d > len - 4) bad = $"Too short for the crossovers: at least {ja.d + jb.d + 5:0} m, or leave the ends loose";
			if (bad == null) { da = ja.d; db = jb.d; } if (joinA && bad == null) pieces.AddRange(ja.p);
			foreach (var w in path)
			{
				float d0 = Math.Max(w.D0, da), d1 = Math.Min(w.D1, len - db); if (d1 - d0 < 0.3f) continue; float k = w.Dir * w.Seg.K, fac = 1 - k * o; var q = Off(d0);
				if (fac < 0.3f || MathF.Abs(k / fac) > 1 / (Rmin * 0.9f) && MathF.Abs(k / fac) > MathF.Abs(k)) { bad ??= $"The curve is too tight on the inside at {P.Gap:0.0} m: ⇅ takes the other side"; fac = Math.Max(fac, 0.3f); }
				int n = Math.Max(2, (int)MathF.Ceiling((d1 - d0) / 2)); var prof = new float[n + 1]; for (int i = 0; i <= n; i++) prof[i] = TrackGeo.Y(w.Seg, w.T0 + w.Dir * (d0 + (d1 - d0) * i / n - w.D0));
				pieces.Add(new Piece { X0 = q.x, Z0 = q.z, H0 = q.h, K = k / fac, L = (d1 - d0) * fac, Prof = prof, Y0 = prof[0], Y1 = prof[n] });
			}
			if (bad == null && joinB) pieces.AddRange(jb.p);
			if (bad == null && !TrackGeo.Gentle(pieces, joinB, Math.Max(RailSettings.MaxGrade, path.Max(w => w.Seg.Prof == null ? 0 : Enumerable.Range(0, (int)(w.Seg.L / 2) + 1).Max(i => MathF.Abs(TrackGeo.Grade(w.Seg, i * 2f))))))) bad = "Too steep on the inside of the curve: ⇅ takes the other side";
			var stt = TrackGeo.Classify(pieces, null, null, All()); var end = TrackGeo.Point(pieces[^1], pieces[^1].L); float g0 = P.Gap;
			if (pieces.Any(p => p.Spans?.Any(q => q.Type == 't') == true)) Need(ParTunnel, "in the tunnel"); else if (stt.Bridge > 0) Need(ParBridge, "on the bridge");
			if (P.Gap > g0 && round < 2) continue;
			P.Bad ??= bad ?? Blocked(P, pieces, path, len, joinA ? ja.p.Count : 0, joinB ? jb.p.Count : 0); if (stt.Bares) P.Bad ??= TrackGeo.BaresMsg;
			float minR = pieces.Min(p => MathF.Abs(p.K) > 1e-7f ? 1 / MathF.Abs(p.K) : 1e9f), L = pieces.Sum(p => p.L);
			string s = FormattableString.Invariant($"{L:0} m, {P.Gap:0.0} m apart") + (why != "" ? $" ({why})" : "") + (joinA && joinB ? ", joined at both ends" : joinA ? ", joined at the start" : joinB ? ", joined at the end" : ", both ends loose");
			if (minR < 1e8f) s += $", curves {minR:0} m radius"; if (stt.Bridge > 0) s += $", bridge {stt.Bridge:0} m"; if (stt.Tunnel > 0) s += $", tunnel {stt.Tunnel:0} m";
			P.Plan = new Plan { Pieces = pieces, Ok = P.Bad == null, Msg = P.Bad ?? s, MinR = minR, Bridge = stt.Bridge, Tunnel = stt.Tunnel, End = new Vector3(end.x, TrackGeo.Y(pieces[^1], pieces[^1].L), end.z), EndH = end.h };
			break;
		}
		return P;
	}

	/// what is in the way of the new track (null: nothing)
	string Blocked(Parallel P, List<Piece> pieces, List<Way> path, float len, int na, int nb)
	{
		var own = path.Select(w => w.Seg.Id).ToHashSet(); var T = TrackGeo.T; float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f; var pts = new List<(float x, float z, float y, float d)>(); float s = 0;
		foreach (var p in pieces) { for (float t = 0; t <= p.L; t += 3) { var q = TrackGeo.Point(p, t); pts.Add((q.x, q.z, TrackGeo.Y(p, t), s + t)); x0 = Math.Min(x0, q.x); x1 = Math.Max(x1, q.x); z0 = Math.Min(z0, q.z); z1 = Math.Max(z1, q.z); } s += p.L; }
		if (x0 < 12 || z0 < 12 || x1 > T.W - 12 || z1 > T.W - 12) return "That runs off the edge of the world";
		for (int i = 0; i < pieces.Count; i++) if (pieces[i].Spans != null && (i < na || i >= pieces.Count - nb)) return $"The crossover at the {(i < na ? "start" : "end")} would lie on a bridge or in a tunnel: move it, or leave that end loose";
		foreach (var e in Segs)
		{
			if (own.Contains(e.Id)) continue; var m = TrackGeo.Point(e, e.L / 2); float r = e.L / 2 + 6; if (m.x < x0 - r || m.x > x1 + r || m.z < z0 - r || m.z > z1 + r) continue;
			foreach (var p in pts) { if (MathF.Abs(p.x - m.x) > r || MathF.Abs(p.z - m.z) > r) continue; var (t, d) = TrackGeo.Nearest(e, p.x, p.z); if (d < 4.2f && t > -2 && t < e.L + 2 && MathF.Abs(TrackGeo.Y(e, Math.Clamp(t, 0, e.L)) - p.y) < 5.5f) return $"Other track is in the way, {p.d:0} m along"; }
		}
		foreach (var st in Stations)
		{
			var f = StationFrame(st); if (f == null) continue; var inv = f.Value.AffineInverse(); float h = PlatformHalf(st) + 2; bool mine = own.Contains(st.Seg); if (mine && pts.Count == 0) continue;
			foreach (var p in pts) { var l = inv * new Vector3(p.x, p.y, p.z); if (MathF.Abs(l.X) > h || MathF.Abs(l.Y) > 9) continue; if (l.Z > (mine ? 1 : -3) && l.Z < 15.5f) return $"{st.Name} is in the way"; if (mine && l.Z > -TwinGap + 0.2f && l.Z < 1) return $"The crossover would run beside the platform of {st.Name}: start further away from it"; }
		}
		return null;
	}

	/// lays it (one undo): the switches in the line, then the track between them
	public List<Seg> BuildParallel(Parallel p)
	{
		PushUndo(); var had = Segs.ToHashSet();
		TNode At(Seg s, float t) => t < 0.01f ? Node(s.A) : t > s.L - 0.01f ? Node(s.B) : Split(s, t, false);
		var pa = TrackGeo.Point(p.A.seg, p.A.t); TNode b = p.JoinB ? At(p.B.seg, p.B.t) : null, a = null;
		if (p.JoinA) { var sa = p.A.seg; float ta = p.A.t; if (!Segs.Contains(sa)) { var q = Segs.Where(s => !had.Contains(s)).Select(s => (s, n: TrackGeo.Nearest(s, pa.x, pa.z))).Where(v => v.n.t > -0.5f && v.n.t < v.s.L + 0.5f).OrderBy(v => v.n.d).First(); (sa, ta) = (q.s, q.n.t); } a = At(sa, ta); }
		var mark = Segs.ToHashSet(); AddPieces(a, p.Plan.Pieces, b, pushUndo: false); Log.Info($"parallel track: {p.Plan.Msg}"); return Segs.Where(s => !mark.Contains(s)).ToList();
	}
}
