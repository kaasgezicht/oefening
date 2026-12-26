using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Changing the heights of track that is already there: a platform made level, with the line beside it kept within the grade limit.
public partial class TrackNet
{
	/// the line either side of a point: heights every 2 m by signed distance (+ toward the piece's end B), as far as `reach`, a junction,
	/// a track end or another platform. Fixed: the height at that end cannot change (a junction or a platform; a free end can)
	class Line
	{
		public const float D = 2;
		public List<(Seg seg, Func<float, float> d)> On = new();
		public float[][] Y = new float[2][]; public bool[] Fixed = new bool[2]; public string[] Stop = new string[2];   // [0] along +, [1] along −
		public float At(float[][] y, float d) { var a = y[d < 0 ? 1 : 0]; float k = Math.Min(MathF.Abs(d) / D, a.Length - 1); int i = Math.Min((int)k, a.Length - 2); return a.Length == 1 ? a[0] : a[i] + (a[i + 1] - a[i]) * (k - i); }
		public float End(int s) => (Y[s].Length - 1) * D;
	}

	Line LineAt(Seg s0, float t0, float reach, Station but = null)
	{
		var L = new Line(); L.On.Add((s0, t => t - t0));
		for (int s = 0; s < 2; s++)
		{
			int sg = s == 0 ? 1 : -1; var seg = s0; int node = sg > 0 ? s0.B : s0.A; float end = sg > 0 ? s0.L - t0 : t0; bool loop = false;
			var part = new List<(Seg seg, float from, bool fromA)> { (s0, -1, sg > 0) }; bool open = false;
			for (int g = 0; end < reach && g < 60; g++)
			{
				var nx = LinkedAt(node, seg); if (nx.Count != 1) { open = nx.Count == 0; break; }
				var n2 = nx[0]; if (L.On.Any(v => v.seg == n2)) { loop = true; break; }
				bool fromA = n2.A == node; float d0 = end; int sgn = sg; L.On.Add((n2, fromA ? t => sgn * (d0 + t) : t => sgn * (d0 + n2.L - t))); part.Add((n2, d0, fromA));
				end += n2.L; seg = n2; node = fromA ? n2.B : n2.A;
			}
			float stop = Math.Min(end, reach); L.Fixed[s] = !open || loop || end > reach; L.Stop[s] = FormattableString.Invariant($"the {(open ? "line ends" : "next junction is")} {stop:0} m on");
			foreach (var o in Stations)
			{
				if (o == but || but != null && (o.Id == but.Id || o.TwinOf == but.Id && but.Id != 0)) continue;
				foreach (var (q, d) in L.On) if (q.Id == o.Seg) { float od = d(o.T) * sg - PlatformHalf(o) - 4; if (d(o.T) * sg > 0 && od < stop) { stop = Math.Max(0, od); L.Fixed[s] = true; L.Stop[s] = FormattableString.Invariant($"{o.Name} is {stop:0} m on and its platform has to stay level"); } }
			}
			int n = Math.Max(1, (int)(stop / Line.D)); var y = new float[n + 1]; int pi = 0;
			for (int i = 0; i <= n; i++)
			{
				float d = i * Line.D; while (pi + 1 < part.Count && d > part[pi + 1].from) pi++;
				var (q, from, fA) = part[pi]; float t = pi == 0 ? t0 + sg * d : fA ? d - from : q.L - (d - from); y[i] = TrackGeo.Y(q, Math.Clamp(t, 0, q.L));
			}
			L.Y[s] = y;
		}
		return L;
	}

	static float Steepest(float[][] y) { float m = 0; foreach (var a in y) for (int i = 1; i < a.Length; i++) m = Math.Max(m, MathF.Abs(a[i] - a[i - 1]) / Line.D); return m; }

	/// heights for a level platform: first the short smooth ramps; where those would be steeper than the limit, the line is dug down or
	/// raised further along, at most at the limit's grade, until it meets its old height. why: there is no room for that
	(Line line, float[][] y, float dev, string why) LevelPlan(Station st)
	{
		var s0 = SegById(st.Seg); if (s0 == null) return (null, null, 0, "No track here");
		float yc = TrackGeo.Y(s0, st.T), H = PlatformHalf(st) + 4, gmax = RailSettings.MaxGrade; var L = LineAt(s0, st.T, H + 900, st);
		float dev = 0; foreach (var a in L.Y) for (int i = 0; i < a.Length && i * Line.D <= H; i++) dev = Math.Max(dev, MathF.Abs(a[i] - yc));
		if (dev < 0.03f) return (L, null, dev, null);
		float ramp = Math.Clamp(dev / 0.025f, 12, 160), was = Steepest(L.Y), lim = Math.Max(gmax, was) * 1.01f;
		var y = new float[2][];
		for (int s = 0; s < 2; s++)
		{
			var a = L.Y[s]; float R = Math.Max(0, Math.Min(ramp, L.End(s) - H)); y[s] = new float[a.Length];
			for (int i = 0; i < a.Length; i++) { float d = i * Line.D, k = d <= H ? 1 : R <= 0 || d >= H + R ? 0 : 1 - (d - H) / R; y[s][i] = a[i] + (yc - a[i]) * k * k * (3 - 2 * k); }
		}
		if (Steepest(y) <= lim) return (L, y, dev, null);
		const int W = 4;   // the grade changes over ±8 m
		for (int s = 0; s < 2; s++)
		{
			var a = L.Y[s]; int n = a.Length; var c = new float[n]; float g = gmax * 0.98f;
			for (int i = 0; i < n; i++) { float r = g * Math.Max(0, i * Line.D - H - W * Line.D); c[i] = Math.Clamp(a[i], yc - r, yc + r); }
			float off = MathF.Abs(c[n - 1] - a[n - 1]);
			if (off > (L.Fixed[s] ? 0.02f : 3)) return (L, null, dev, FormattableString.Invariant($"Too steep for a platform: the line climbs {was * 100:0.#} % and has no room to level out within {gmax * 100:0.#} %. Try a flatter stretch"));
			for (int i = 0; i < n; i++)
			{
				bool near = false; float sum = 0; for (int k = -W; k <= W; k++) { int j = Math.Clamp(Math.Abs(i + k), 0, n - 1); near |= MathF.Abs(c[j] - a[j]) > 0.001f; sum += c[j]; }
				y[s][i] = near && i <= n - 1 - W ? sum / (2 * W + 1) : c[i];
			}
		}
		return (L, y, dev, null);
	}

	/// why a platform cannot be made level here within the grade limit (null: it can)
	public string WhyNotLevel(Station st) => LevelChange(st).why;

	/// the pieces a level platform changes, with their bridges and tunnels at the new heights where the old ones do not fit any more
	(List<(Seg old, Seg neu)> change, float dev, float steep, string why) LevelChange(Station st)
	{
		var (L, y, dev, why) = LevelPlan(st); if (y == null) return (null, dev, 0, why); var ch = NewHeights(L, y); float steep = Steepest(y); if (!ch.Exists(c => !Fits(c.old, c.neu))) return ch.Exists(c => Wets(c.old, c.neu)) ? (null, dev, steep, WetMsg) : (ch, dev, steep, null);
		var ps = ch.Select(c => new Piece { X0 = c.neu.X0, Z0 = c.neu.Z0, H0 = c.neu.H0, K = c.neu.K, L = c.neu.L, Prof = c.neu.Prof, Y0 = c.neu.Y0, Y1 = c.neu.Y1 }).ToList(); var round = All().Without(new()); round.Own = L.On.Select(q => q.Item1.Id).ToHashSet();
		var way = L.On.OrderBy(q => q.Item2(q.Item1.L / 2)).Select(q => { bool back = q.Item2(q.Item1.L) < q.Item2(0); int k = ch.FindIndex(c => c.old == q.Item1); return k >= 0 ? new TrackGeo.Part { P = ps[k], Back = back, Style = q.Item1.Spans?.Find(z => z.Type == 'b')?.Style ?? RailSettings.BridgeType } : new TrackGeo.Part { S = q.Item1, Back = back }; }).ToList();
		var stt = TrackGeo.ClassifyLine(way, round); for (int i = 0; i < ps.Count; i++) ch[i].neu.Spans = ps[i].Spans; ch.AddRange(stt.Mends); if (stt.Bares) return (null, dev, steep, TrackGeo.BaresMsg); if (ch.Exists(c => Wets(c.old, c.neu))) return (null, dev, steep, WetMsg);
		foreach (var (sg, d) in L.On) { var s = ch.Find(c => c.old == sg).neu ?? sg; for (float t = 0; t <= s.L; t += 2) if (MathF.Abs(d(t)) < PlatformHalf(st) && TrackGeo.SpanAt(s.Spans, t) != null) return (null, dev, steep, "The platform would stand on a bridge or in a tunnel"); }
		return (ch, dev, steep, null);
	}
	const string WetMsg = "Its level track would lie under the water beside it";
	/// does a piece go under water where it was above it (a low bridge counts, a tunnel doesn't)
	static bool Wets(Seg o, Seg s)
	{
		for (float t = 0; t <= s.L; t += 2)
		{
			float ya = TrackGeo.Y(o, t), yb = TrackGeo.Y(s, t); if (yb > ya - 0.01f || TrackGeo.SpanAt(s.Spans, t)?.Type == 't') continue; var q = TrackGeo.Point(s, t);
			var (ws, wp) = TrackGeo.Water0(q.x, q.z); if (wp > 0 && ws > TrackGeo.Ground0(q.x, q.z) && ws > yb - 0.55f && ws <= ya - 0.5f) return true;
		}
		return false;
	}
	/// do the bridges and tunnels of a piece still suit it at its new heights (where they did at the old ones)
	static bool Fits(Seg o, Seg s)
	{
		for (float t = 0; t <= s.L; t += 2)
		{
			float ya = TrackGeo.Y(o, t), yb = TrackGeo.Y(s, t); if (MathF.Abs(ya - yb) < 0.05f) continue; var q = TrackGeo.Point(s, t); float g = TrackGeo.Ground0(q.x, q.z) + TrackGeo.FormationDrop; var type = TrackGeo.SpanAt(s.Spans, t)?.Type;
			bool Suits(float v) => type == null ? (v >= -RailSettings.TunnelMin - 2 || !RailSettings.Tunnels) && (v <= RailSettings.BridgeMin + 2 || !RailSettings.Bridges) : type == 't' ? v <= -5.5f : v >= 0.5f || TrackGeo.Water0(q.x, q.z).presence > 0;
			if (!Suits(yb - g) && Suits(ya - g)) return false;
		}
		return true;
	}

	/// the pieces of the line that change with new heights, and their changed copies
	static List<(Seg old, Seg neu)> NewHeights(Line L, float[][] y)
	{
		var r = new List<(Seg, Seg)>();
		foreach (var (sg, d) in L.On)
		{
			int n = Math.Max(2, (int)MathF.Ceiling(sg.L / 2)); var prof = new float[n + 1]; bool any = false;
			for (int i = 0; i <= n; i++)
			{
				float t = sg.L * i / n, dd = d(t), y0 = TrackGeo.Y(sg, t); prof[i] = y0;
				if (MathF.Abs(dd) > L.End(dd < 0 ? 1 : 0) + (L.Fixed[dd < 0 ? 1 : 0] ? 0 : 2.1f)) continue;
				float dy = L.At(y, dd) - L.At(L.Y, dd); if (MathF.Abs(dy) > 0.0005f) { any = true; prof[i] += dy; }
			}
			if (!any) continue;
			var c = new Seg { Id = sg.Id, A = sg.A, B = sg.B, X0 = sg.X0, Z0 = sg.Z0, H0 = sg.H0, K = sg.K, L = sg.L, G0 = sg.G0, G1 = sg.G1, Spans = sg.Spans, Pend = sg.Pend, Wear = sg.Wear, Prof = prof, Y0 = prof[0], Y1 = prof[n] };
			r.Add((sg, c));
		}
		return r;
	}

	/// puts the changed copies in place (undo keeps the old pieces); the nodes follow
	void Swap(List<(Seg old, Seg neu)> ch)
	{
		var changed = new HashSet<int>(); foreach (var (o, c) in ch) { Segs[Segs.IndexOf(o)] = c; changed.Add(c.A); changed.Add(c.B); }
		foreach (var nd in Nodes)
		{
			if (!changed.Contains(nd.Id)) continue; var s1 = Segs.Find(q => !q.Pend && (q.A == nd.Id || q.B == nd.Id)); if (s1 == null) continue;
			bool atA = s1.A == nd.Id; nd.Y = TrackGeo.Y(s1, atA ? 0 : s1.L); nd.G = atA ? -TrackGeo.Grade(s1, 0) : TrackGeo.Grade(s1, s1.L);
		}
	}

	/// the platform stretch (centre ± half + 4 m) is made level at the centre's height
	public bool LevelStation(Station st)
	{
		var (ch, dev, steep, why) = LevelChange(st); if (ch == null) { if (why != null) Log.Warn($"station {st.Name}: {why}"); return false; }
		Swap(ch); Log.Info($"station {st.Name}: track levelled over {2 * (PlatformHalf(st) + 4):0} m (it was {dev:0.00} m off level), steepest beside it {steep * 100:0.0} %");
		return true;
	}

	/// raising or lowering a track end or a junction (the web's Net.regrade), planned: the pieces that change, and how it looks
	public class LiftPlan
	{
		public TNode Node; public float Dy, Over, Steep, Ends;   // Ends: how far a free end further on moves along
		public bool Ok; public string Msg = ""; public double Cost;
		public List<(Seg old, Seg neu)> Change = new(); public Plan Shape;
	}

	/// every line from the node rises or falls with it and is back at its old height further on: a gentle S over the web's ramp length,
	/// longer where that would pass the grade limit, at last straight at the limit. Junctions further on and platforms keep their height
	public LiftPlan PlanLift(TNode n, float dy)
	{
		var P = new LiftPlan { Node = n, Dy = dy }; var legs = Segs.Where(q => !q.Pend && (q.A == n.Id || q.B == n.Id)).ToList(); if (legs.Count == 0) { P.Msg = "No track here"; return P; }
		if (dy == 0) { P.Ok = true; return P; }
		float gmax = RailSettings.MaxGrade, R0 = Math.Clamp(MathF.Abs(dy) / (gmax * 0.45f), 40, 900); const int W = 4;
		var lines = legs.Select(q => (L: LineAt(q, q.A == n.Id ? 0 : q.L, 1500), s: q.A == n.Id ? 0 : 1)).ToList();
		if (lines.SelectMany(l => l.L.On.Select(o => o.seg)).GroupBy(q => q).Any(g => g.Count() > 1)) { P.Msg = "The line comes straight back to this junction: no room to raise or lower it"; return P; }
		string why = null; var Y = new List<float[][]>(); static float Steep(Seg q) { float g = 0; for (float t = 0; t <= q.L; t += 1) g = Math.Max(g, MathF.Abs(TrackGeo.Grade(q, t))); return g; }
		foreach (float tight in new[] { 1, 0.96f, 0.92f, 0.85f }) foreach (int way in new[] { 0, 1, 2 })   // smooth; straight at the limit; smooth, and a free far end moves along. tight: the pieces themselves must keep the limit too
		{
			if (Y.Count == lines.Count && why == null) break; Y.Clear(); why = null;
			foreach (var (L, s) in lines)
			{
				var a = L.Y[s]; int m = a.Length; float end = L.End(s), was = Steepest(new[] { a }), lim = Math.Max(gmax, was) * 1.01f * tight; var y = new float[2][]; y[1 - s] = L.Y[1 - s].Select(v => v + dy).ToArray(); float[] ok = null;
				if (end < 2 * Line.D) { why = L.Stop[s]; break; }
				if (way != 1)
					for (float R = R0; ok == null; R *= 1.4f)
					{
						float r = L.Fixed[s] || way == 0 ? Math.Min(R, end) : R; var c = new float[m];
						for (int i = 0; i < m; i++) { float k = Math.Max(0, 1 - i * Line.D / r); c[i] = a[i] + dy * k * k * (3 - 2 * k); }
						if (Steepest(new[] { c }) <= lim) ok = c; else if (R > (way == 2 && !L.Fixed[s] ? end * 30 : end)) break;
					}
				else
				{
					var c = new float[m]; float g = gmax * 0.98f * tight; for (int i = 0; i < m; i++) { float r = g * Math.Max(0, (i - W) * Line.D); c[i] = Math.Clamp(a[i], a[0] + dy - r, a[0] + dy + r); }
					if (MathF.Abs(c[m - 1] - a[m - 1]) < 0.02f)
					{
						ok = new float[m]; for (int i = 0; i < m; i++) { float sum = 0; bool near = false; for (int k = -W; k <= W; k++) { int j = Math.Clamp(Math.Abs(i + k), 0, m - 1); sum += c[j]; near |= MathF.Abs(c[j] - a[j]) > 0.001f; } ok[i] = near && i <= m - 1 - W ? sum / (2 * W + 1) : c[i]; }
						if (Steepest(new[] { ok }) > lim) ok = null;
					}
				}
				if (ok == null) { why = L.Stop[s]; break; }
				y[s] = ok; Y.Add(y);
			}
			for (int i = 0; i < lines.Count && why == null; i++) foreach (var (o, c) in NewHeights(lines[i].L, Y[i])) if (Steep(c) > Math.Max(gmax, Steep(o)) * 1.02f) { why = lines[i].L.Stop[lines[i].s]; break; }
			if (why == null) break;
		}
		if (why != null) { P.Msg = FormattableString.Invariant($"Too steep within {gmax * 100:0.#} %: {why}"); return P; }
		for (int i = 0; i < lines.Count; i++)
		{
			var (L, s) = lines[i]; P.Change.AddRange(NewHeights(L, Y[i])); var a = L.Y[s]; var y = Y[i][s];
			for (int k = 0; k < a.Length; k++) if (MathF.Abs(y[k] - a[k]) > 0.01f) { P.Over = Math.Max(P.Over, k * Line.D); if (k > 0) P.Steep = Math.Max(P.Steep, MathF.Abs(y[k] - y[k - 1]) / Line.D); }
		}
		for (int i = 0; i < lines.Count; i++) { var (L, s) = lines[i]; if (!L.Fixed[s]) P.Ends = Math.Max(P.Ends, MathF.Abs(Y[i][s][^1] - L.Y[s][^1])); }
		// bridges and tunnels at the new heights (a bridge that stays one keeps its style)
		var ps = P.Change.Select(c => new Piece { X0 = c.neu.X0, Z0 = c.neu.Z0, H0 = c.neu.H0, K = c.neu.K, L = c.neu.L, Prof = c.neu.Prof, Y0 = c.neu.Y0, Y1 = c.neu.Y1 }).ToList(); var stt = new TrackGeo.Stats(); var round = All().Without(new()); round.Own = lines.SelectMany(l => l.L.On.Select(q => q.Item1.Id)).Concat(P.Change.Select(c => c.old.Id)).ToHashSet();
		for (int i = 0; i < lines.Count; i++)
		{
			var way = new List<TrackGeo.Part>(); int node = n.Id; foreach (var (sg, _) in lines[i].L.On) { bool fwd = sg.A == node; int k = P.Change.FindIndex(q => q.old == sg); way.Add(k >= 0 ? new() { P = ps[k], Back = !fwd, Style = sg.Spans?.Find(q => q.Type == 'b')?.Style ?? RailSettings.BridgeType } : new() { S = sg, Back = !fwd }); node = fwd ? sg.B : sg.A; }
			var one = TrackGeo.ClassifyLine(way, round); stt.Bares |= one.Bares; stt.Bridge += one.Bridge; stt.Tunnel += one.Tunnel; stt.Mends.AddRange(one.Mends);
		}
		for (int i = 0; i < ps.Count; i++)
		{
			var (o, c) = P.Change[i]; c.Spans = ps[i].Spans; P.Cost += Money.SegCost(c) - Money.SegCost(o);
		}
		foreach (var (o, c) in stt.Mends) { P.Change.Add((o, c)); P.Cost += Money.SegCost(c) - Money.SegCost(o); }
		P.Msg = FormattableString.Invariant($"{P.Over:0} m of line changes, up to {P.Steep * 100:0.#} %") + (stt.Bridge > 0 ? $", bridge {stt.Bridge:0} m" : "") + (stt.Tunnel > 0 ? $", tunnel {stt.Tunnel:0} m" : "") + (P.Ends > 0.1f ? FormattableString.Invariant($", its loose end moves {P.Ends:0.0} m along") : "");
		P.Shape = new Plan { Pieces = ps, Ok = true, Msg = P.Msg, Bridge = stt.Bridge, Tunnel = stt.Tunnel, Steep = P.Steep }; P.Ok = true;
		if ((Clash(P) ?? (stt.Bares ? TrackGeo.BaresMsg : null)) is { } bad) { P.Ok = P.Shape.Ok = false; P.Msg = bad; }
		return P;
	}

	/// a changed line may not come too close over or under another one, nor sink into water
	string Clash(LiftPlan P)
	{
		var ids = P.Change.Select(c => c.old.Id).ToHashSet(); var others = Segs.Where(q => !ids.Contains(q.Id)).Concat(P.Change.Select(c => c.neu)).ToList();
		static float Along(Seg a, float ta, Seg b, float tb) { float d = 1e9f; foreach (var (n, x) in new[] { (a.A, ta), (a.B, a.L - ta) }) { if (b.A == n) d = Math.Min(d, x + tb); if (b.B == n) d = Math.Min(d, x + b.L - tb); } return d; }   // (where two pieces meet they lie side by side for a while)
		foreach (var (o, c) in P.Change)
			for (float t = 0; t <= c.L; t += 4)
			{
				float y0 = TrackGeo.Y(o, t), y1 = TrackGeo.Y(c, t); if (MathF.Abs(y1 - y0) < 0.05f) continue; var q = TrackGeo.Point(c, t);
				var (ws, wp) = TrackGeo.Water0(q.x, q.z); if (P.Dy < 0 && wp > 0 && ws > TrackGeo.Ground0(q.x, q.z) - 0.2f && y1 < ws + 2) return "The line would come too close to the water";
				foreach (var e in others)
				{
					if (e.Id == o.Id) continue; var (et, ed) = TrackGeo.Nearest(e, q.x, q.z); if (ed > 4 || et < 0 || et > e.L || Along(c, t, e, et) < 170) continue; float ye = TrackGeo.Y(e, et), a = y0 - ye, b = y1 - ye;
					if (a * b < 0 || MathF.Abs(b) < 5.5f && MathF.Abs(b) < MathF.Abs(a)) return $"The line {(a > 0 ? "underneath" : "above")} would have only {MathF.Abs(b):0.0} m of room";
				}
			}
		return null;
	}

	/// near a place where the plan crosses this piece at its height
	static bool Over(Piece p, Seg e, float t) { foreach (var (ta, tb, angle) in Meets(new Seg { X0 = p.X0, Z0 = p.Z0, H0 = p.H0, K = p.K, L = p.L }, e)) if (angle > DiamondAngle - 0.01f && MathF.Abs(TrackGeo.Y(p, ta) - TrackGeo.Y(e, tb)) <= DiamondStep && MathF.Abs(t - ta) < ReachOf(angle)) return true; return false; }

	/// a line with one even grade does not look at what it crosses: refused when it would run through other track or water
	public void CheckEven(Plan p, BuildStart st, TNode snap)
	{
		if (p?.Pieces == null || !p.Ok) return; string bad = null; float s = 0;
		foreach (var pc in p.Pieces)
		{
			var m = TrackGeo.Point(pc, pc.L / 2);
			var near = Segs.Where(e => e != st.JuncSeg && (st.Node == null || e.A != st.Node.Id && e.B != st.Node.Id) && (snap == null || e.A != snap.Id && e.B != snap.Id) && new Vector2(e.X0 - m.x, e.Z0 - m.z).Length() < e.L + pc.L / 2 + 5).ToList();
			for (float t = 0; t <= pc.L && bad == null; t += 4)
			{
				var q = TrackGeo.Point(pc, t); float y = TrackGeo.Y(pc, t); var (ws, wp) = TrackGeo.Water0(q.x, q.z);
				if (wp > 0 && ws > TrackGeo.Ground0(q.x, q.z) + 0.2f && y < ws + 1 && y > TrackGeo.Ground0(q.x, q.z) - 6) bad = $"An even line would run through the water, {s + t:0} m along";
				foreach (var e in near) { var (et, ed) = TrackGeo.Nearest(e, q.x, q.z); if (ed < 4 && et >= 0 && et <= e.L && MathF.Abs(TrackGeo.Y(e, et) - y) < 5.5f && !Over(pc, e, t)) { bad = $"An even line would run into other track, {s + t:0} m along"; break; } }
			}
			s += pc.L; if (bad != null) break;
		}
		if (bad != null) { p.Ok = false; p.Msg = bad + ": let the heights follow the ground"; }
	}

	public void ApplyLift(LiftPlan p) { PushUndo(); Swap(p.Change); Log.Info($"{(p.Dy > 0 ? "raised" : "lowered")} by {MathF.Abs(p.Dy):0.0} m: {p.Msg}"); RaiseChanged(); }
}
