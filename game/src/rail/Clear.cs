using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// Other track: a new line goes over it or under it with room for a train, or is refused with the reason (plan, RW2b). `Near` is a snapshot of where the track lies
// (for the planner and for the route search on its worker), without the stretch the new line starts from or runs into.
public partial class TrackNet
{
	public const float SideRoom = 4.2f, HeadRoom = 5.5f;   // middle to middle, rail to rail
	int nearVer = -1, ver; Near nearAll;

	public partial class Near
	{
		const float C = 12, B = 64; const int R = 4;   // R: this many cells of 64 m round a line the search may leave the ground to cross it
		readonly Dictionary<long, List<(float x, float z, float y, int seg, float t, float h, char c, bool mouth)>> cells = new(); HashSet<long> round = new(); Dictionary<int, List<(float a, float b)>> skip = new(); internal List<TNode> Ends = new(); internal List<TrackGeo.Part> Before, After;   // Ends: the gold rings; Before, After: the line it goes on from and into
		static long K(int i, int j) => ((long)i << 32) ^ (uint)j;
		public bool Empty => cells.Count == 0;
		internal Near() { }
		internal Near(IEnumerable<Seg> segs)
		{
			foreach (var s in segs)
			{
				if (s.Pend) continue; All.Add(s); int n = Math.Max(2, (int)MathF.Ceiling(s.L / 2.5f));
				for (int i = 0; i <= n; i++)
				{
					float t = s.L * i / n; var q = TrackGeo.Point(s, t); var sp = TrackGeo.SpanAt(s.Spans, t); long k = K((int)MathF.Floor(q.x / C), (int)MathF.Floor(q.z / C)); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new(); l.Add((q.x, q.z, TrackGeo.Y(s, t), s.Id, t, q.h, sp?.Type ?? 'o', sp?.Type == 't' && Math.Min(t - sp.T0, sp.T1 - t) < 2 * TrackGeo.T.G.cs));
					int bi = (int)MathF.Floor(q.x / B), bj = (int)MathF.Floor(q.z / B); if (i % 8 == 0 || i == n) for (int a = -R; a <= R; a++) for (int b = -R; b <= R; b++) round.Add(K(bi + a, bj + b));
				}
			}
		}
		/// lies here on a line that runs the same way
		public bool On(float x, float z, float y, float h)
		{
			for (int i = (int)MathF.Floor((x - 2) / C); i <= (int)MathF.Floor((x + 2) / C); i++) for (int j = (int)MathF.Floor((z - 2) / C); j <= (int)MathF.Floor((z + 2) / C); j++) if (cells.TryGetValue(K(i, j), out var l)) foreach (var q in l) if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < 5 && MathF.Abs(q.y - y) < 2.2f && MathF.Abs(MathF.Sin(q.h - h)) < 0.04f) return true;
			return false;
		}
		internal HashSet<int> Own = new();   // the pieces it goes on from and into
		/// what other track beside a line here, at about its height, lies in: 'o' open, 't' tunnel, 'b' bridge, or nothing there
		public char? Beside(float x, float z, float y)
		{
			const float r = 10; float bd = r * r; char? c = null; for (int i = (int)MathF.Floor((x - r) / C); i <= (int)MathF.Floor((x + r) / C); i++) for (int j = (int)MathF.Floor((z - r) / C); j <= (int)MathF.Floor((z + r) / C); j++) if (cells.TryGetValue(K(i, j), out var l)) foreach (var q in l) { float d = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z); if (d < bd && MathF.Abs(q.y - y) < 4 && !Own.Contains(q.seg)) { bd = d; c = q.c; } }
			return c;
		}
		/// a line dug in here at height y lays bare a tunnel beside it that lies as high or higher ('t'); or a tunnel here would be laid bare by the cutting of a line beside it, or by what is dug away under a low bridge ('o').
		/// The ground knows only one height per cell: over so short a way it cannot stand up between them
		public char? Dug(float x, float z, float h, float y)
		{
			float r = DigReach; for (int i = (int)MathF.Floor((x - r) / C); i <= (int)MathF.Floor((x + r) / C); i++) for (int j = (int)MathF.Floor((z - r) / C); j <= (int)MathF.Floor((z + r) / C); j++) if (cells.TryGetValue(K(i, j), out var l)) foreach (var q in l)
						{
							float dx = q.x - x, dz = q.z - z, d = MathF.Sqrt(dx * dx + dz * dz), up = q.y - y; if (d > (q.mouth || q.c != 't' ? r : r - 2.6f) || MathF.Abs(up) > 22 || Own.Contains(q.seg)) continue;
							if (MathF.Abs(dx * MathF.Cos(q.h) + dz * MathF.Sin(q.h)) > 2.6f) continue;   // (beside it, not in front of its mouth)
							float over = TrackGeo.Ground0(x, z) - y + TrackGeo.FormationDrop; if (d < 10 && MathF.Abs(up) < 4 && (q.c == 't' ? over > 3 || q.mouth : over < RailSettings.TunnelMin + 3)) continue;   // (side by side they are both a tunnel or both open: Beside)
							if (q.c == 't' && up > -5 && Bares(x, z, h, y, q.x, q.z, q.h, q.y, q.mouth)) return 't'; if (q.c != 't' && up < 9 && Bares(q.x, q.z, q.h, q.y, x, z, h, y, true)) return 'o';
						}
			return null;
		}
		/// does the bed of an open line at o take the cover from a tunnel at t? As the ground will be drawn: the cells within reach of the bed at its height, the others over the tube
		static bool Bares(float ox, float oz, float oh, float oy, float tx, float tz, float th, float ty, bool mouth)
		{
			var G = TrackGeo.T.G; float cs = G.cs, hw = FormationWidth / 2 + 1.05f * cs, bed = oy - TrackGeo.FormationDrop - 0.35f, nx = -MathF.Sin(oh), nz = MathF.Cos(oh), side = mouth ? Portal.Half : 2;
			float Cell(int i, int j) { float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs, g = G.H0(i, j); return MathF.Abs((x - ox) * nx + (z - oz) * nz) < hw && MathF.Abs((x - ox) * nz - (z - oz) * nx) < 1.5f * cs ? Math.Min(g, bed) : Math.Max(g, ty + Portal.Cap); }
			for (int k = -1; k <= 1; k++)
			{
				float x = (tx - MathF.Sin(th) * side * k) / cs - 0.5f, z = (tz + MathF.Cos(th) * side * k) / cs - 0.5f; int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z); float a = x - i, b = z - j;
				if ((Cell(i, j) * (1 - a) + Cell(i + 1, j) * a) * (1 - b) + (Cell(i, j + 1) * (1 - a) + Cell(i + 1, j + 1) * a) * b < ty + Portal.Crown + 0.1f) return true;
			}
			return false;
		}
		// (a mouth is wider than the tube)
		static float DigReach => 5.6f + 1.6f * TrackGeo.T.G.cs;
		/// the height of the track nearest to here, near the height y, or null
		public float? Level(float x, float z, float y, float r)
		{
			float bd = r * r; float? v = null; for (int i = (int)MathF.Floor((x - r) / C); i <= (int)MathF.Floor((x + r) / C); i++) for (int j = (int)MathF.Floor((z - r) / C); j <= (int)MathF.Floor((z + r) / C); j++) if (cells.TryGetValue(K(i, j), out var l)) foreach (var q in l) { float d = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z); if (d < bd && MathF.Abs(q.y - y) < 2) { bd = d; v = q.y; } }
			return v;
		}
		internal Near Without(Dictionary<int, List<(float a, float b)>> s) { var n = (Near)MemberwiseClone(); n.skip = s; return n; }
		public bool Round(float x, float z) => round.Contains(K((int)MathF.Floor(x / B), (int)MathF.Floor(z / B)));
		/// the height of the track a train here would touch (null: all clear)
		public float? Hit(float x, float z, float y, float side = SideRoom, float head = HeadRoom, bool all = false)
		{
			int i0 = (int)MathF.Floor((x - side) / C), i1 = (int)MathF.Floor((x + side) / C), j0 = (int)MathF.Floor((z - side) / C), j1 = (int)MathF.Floor((z + side) / C); float bd = side * side; float? hit = null;
			for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
				{
					if (!cells.TryGetValue(K(i, j), out var l)) continue;
					foreach (var q in l) { float d = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z); if (d > bd || MathF.Abs(q.y - y) >= head || open != null && Opened(q.x, q.z)) continue; if (!all && skip.TryGetValue(q.seg, out var r) && r.Any(v => q.t >= v.a && q.t <= v.b)) continue; bd = d; hit = q.y; }
				}
			return hit;
		}
	}

	/// how far from a junction two lines may still lie side by side: until the gentlest curve piece has left the room of the other
	static float Parting => 20 + MathF.Sqrt(2 * (SideRoom + 0.5f) * Math.Max(Math.Max(RailSettings.MinRadius, 20) * 2.3f, 160));

	Near All() { if (nearVer != ver || nearAll == null) { nearAll = new Near(Segs) { Ends = FreeEnds().ToList(), Stops = Stations.ToList() }; nearVer = ver; } return nearAll; }
	/// the track in the way of a line from a (to b), each a node or a point on a line, or nothing
	public Near NearFor(TNode an, Seg aseg, float at, TNode bn = null, Seg bseg = null, float bt = 0)
	{
		var nearAll = All(); var skip = new Dictionary<int, List<(float, float)>>(); float R = Parting;
		void Add(Seg s, float a, float b) { if (!skip.TryGetValue(s.Id, out var l)) skip[s.Id] = l = new(); l.Add((MathF.Min(a, b) - 0.01f, MathF.Max(a, b) + 0.01f)); }
		void From(int node, float left, Seg not, int deep) { if (left <= 0 || deep > 24) return; foreach (var s in Segs) { if (s == not || s.A != node && s.B != node) continue; bool a = s.A == node; float e = Math.Min(left, s.L); Add(s, a ? 0 : s.L, a ? e : s.L - e); From(a ? s.B : s.A, left - s.L, s, deep + 1); } }
		void At(TNode n, Seg s, float t) { if (n != null && n.Id > 0) From(n.Id, R, null, 0); else if (s != null) { Add(s, Math.Max(0, t - R), Math.Min(s.L, t + R)); From(s.A, R - t, s, 0); From(s.B, R - (s.L - t), s, 0); } }
		At(an, aseg, at); At(bn, bseg, bt); var r = nearAll.Without(skip); var used = new HashSet<Seg>(); r.Before = Turned(Onward(an, aseg, at, used)); r.After = Onward(bn, bseg, bt, used); r.Own = used.Select(q => q.Id).ToHashSet(); return r;
	}
	public Near NearFor(BuildStart st, TNode snap = null) => NearFor(st.Node, st.JuncSeg, st.JuncT, snap);
	public Near NearFor(Route.End a, Route.End b) => NearFor(a.Node, a.JuncSeg, a.JuncT, b?.Node, b?.JuncSeg, b?.JuncT ?? 0);

	/// a point on a line as the end of a new one: the node that will be made there, facing the way the new line comes in (arrive: its heading at the end)
	public static TNode JoinNode(Seg s, float t, float arrive)
	{
		var q = TrackGeo.Point(s, t); int way = MathF.Cos(arrive - q.h) >= 0 ? 1 : -1; return new TNode { Id = -9, X = q.x, Z = q.z, Y = TrackGeo.Y(s, t), H = way > 0 ? TrackGeo.WrapPi(q.h + Mathf.Pi) : q.h, G = -way * TrackGeo.Grade(s, t) };
	}

	/// where a click on a line may put a junction: a little away from the ends of its piece (a click near a joint slides along). Null on a piece too short for one
	public static float? JoinAt(Seg s, float t) => s.L < 9 ? null : Math.Clamp(t, 4.2f, s.L - 4.2f);

	/// builds a plan (BuildTool.Confirm): the junctions at its ends, then the pieces; one undo. Null when the line it starts on or joins is gone
	public TNode BuildPlan(Plan p)
	{
		var st = p.Start; if (st.JuncSeg != null && !Segs.Contains(st.JuncSeg) || p.SnapSeg != null && !Segs.Contains(p.SnapSeg)) return null;
		PushUndo(); var a = st.Node; var snap = p.Snap; if (st.JuncSeg != null) a = Split(st.JuncSeg, st.JuncT, false);
		if (p.SnapSeg != null) { var s = p.SnapSeg; float t = p.SnapT; if (!Segs.Contains(s)) { var q = Segs.Where(o => o.A == a.Id || o.B == a.Id).Select(o => (o, n: TrackGeo.Nearest(o, p.Snap.X, p.Snap.Z))).Where(v => v.n.t > -0.5f && v.n.t < v.o.L + 0.5f).OrderBy(v => v.n.d).First(); (s, t) = (q.o, q.n.t); } snap = Split(s, t, false); }
		if (p.Mends != null) foreach (var (o, c) in p.Mends) { int i = Segs.IndexOf(o); if (i >= 0) Segs[i] = c; }   // (one that is cut by a junction keeps what it has)
		return AddPieces(a, p.Pieces, snap, pushUndo: false);
	}
}

public static partial class Planner
{
	/// the plan of a found route: along the heights the search chose, joined to the line it ends on
	public static Plan FromRoute(TrackNet net, Route.Result res, Route.End a, Route.End b, Route.Prefer prefer) => FromRoute(net.NearFor(a, b), res, a, b, prefer);
	public static Plan FromRoute(TrackNet.Near near, Route.Result res, Route.End a, Route.End b, Route.Prefer prefer)
	{
		var st = a.Node != null ? BuildStart.Of(a.Node) : new BuildStart { X = a.X, Z = a.Z, Y = a.Y, H = res.H0 };
		if (a.JuncSeg != null) { st.JuncSeg = a.JuncSeg; st.JuncT = a.JuncT; st.G = TrackGeo.Grade(a.JuncSeg, a.JuncT) * (MathF.Cos(res.H0 - TrackGeo.Point(a.JuncSeg, a.JuncT).h) > 0 ? 1 : -1); }   // leaves the line along it
		var snap = b.Node; if (b.JuncSeg != null) { var l = res.Pieces[^1]; snap = TrackNet.JoinNode(b.JuncSeg, b.JuncT, TrackGeo.Point(l, l.L).h); } Plan p;
		if (RailSettings.FollowProfile) p = Make(st, res.Pieces, snap, ProfileMode.Follow, target: res.Target, smooth: prefer == Route.Prefer.Tunnel && res.Lie == null, near: near, lie: res.Lie, cut: Works.For(prefer).Cut);
		else { p = Make(st, res.Pieces, snap, ProfileMode.EvenToGround, near: near); }
		if (b.JuncSeg != null) { p.SnapSeg = b.JuncSeg; p.SnapT = b.JuncT; } return p;
	}

	/// the heights a line follows, but level with the track it leaves until the two have parted, and with the track it joins from where they come together
	static Func<float, float> SideBySide(BuildStart st, List<Piece> pieces, TNode snap, TrackNet.Near near, Func<float, float> target)
	{
		if (near == null || near.Empty) return target; float Lt = pieces.Sum(p => p.L); (float x, float z) At(float s) { foreach (var p in pieces) { if (s <= p.L || p == pieces[^1]) { var q = TrackGeo.Point(p, Math.Min(s, p.L)); return (q.x, q.z); } s -= p.L; } return default; }
		List<float> Walk(float y, bool back) { var l = new List<float>(); for (float s = 0; s < Math.Min(Lt, 170); s += 2) { var (x, z) = At(back ? Lt - s : s); if (near.Level(x, z, y, 6) is not { } v) break; l.Add(y = v); } if (l.Count >= 3) { float g = (l[^1] - l[^3]) / 2; for (int i = 0; i < 12; i++) l.Add(l[^1] + g); } return l; }   // (and 24 m on at that slope: the heights are smoothed over some 20 m after this)
		var a = st.Fixed ? Walk(st.Y, false) : new(); var b = snap != null ? Walk(snap.Y, true) : new(); if (a.Count < 3) a.Clear(); if (b.Count < 3) b.Clear(); if (a.Count + b.Count == 0) return target;
		return s => { int i = (int)(s / 2), j = (int)((Lt - s) / 2); if (i < a.Count) return a[i]; if (j < b.Count) return b[j]; if (target != null) return target(s); var (x, z) = At(s); return TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop; };
	}

	/// a line may cross another at its height (a diamond, rail/Diamond.cs): a level piece does so when that is near its own height; a line that follows the ground goes
	/// over or under, and across only where there is no room for that. What is in the way, or null
	static string KeepClear(BuildStart st, List<Piece> pieces, TNode snap, TrackNet.Near near, bool may, bool pieceMode, float gmax, float? gIn, float? gEnd, Func<float, float> target, int win, int its, ref int across)
	{
		if (near == null || near.Empty) return KeepOff(st, pieces, snap, near, may, pieceMode, gmax, gIn, gEnd, target, win, its);
		var had = pieces.Select(p => (p.Prof, p.Y0, p.Y1, p.G0, p.G1)).ToList(); float y0 = st.Y; void Back() { for (int i = 0; i < had.Count; i++) (pieces[i].Prof, pieces[i].Y0, pieces[i].Y1, pieces[i].G0, pieces[i].G1) = had[i]; st.Y = y0; }
		string bad = may ? KeepOff(st, pieces, snap, near, true, pieceMode, gmax, gIn, gEnd, target, win, its) : null; if (may && bad == null) return null; if (may) Back();
		var x = Across(st, pieces, snap, near, may ? 4 : 1.5f, gmax, out string why); if (x == null) { Back(); string off = bad ?? (pieceMode && why != null ? null : KeepOff(st, pieces, snap, near, may, pieceMode, gmax, gIn, gEnd, target, win, its)); if (bad == null && off == null) Back(); return pieceMode ? why ?? off : off ?? why; }   // (each tool its own advice)
		if (KeepOff(st, pieces, snap, x, false, pieceMode, gmax, gIn, gEnd, target, win, its) is { } no) { Back(); return bad ?? no; }
		across = x.Opens; return null;
	}

	/// keeps a line out of the other track: where it would touch, its heights (Follow only) go over it, or under a line that is high enough. What is in the way when that cannot be, or null
	static string KeepOff(BuildStart st, List<Piece> pieces, TNode snap, TrackNet.Near near, bool may, bool pieceMode, float gmax, float? gIn, float? gEnd, Func<float, float> target, int win, int its)
	{
		near ??= new TrackNet.Near(); var hops = new List<(float s, float y, int way)>(); bool startUp = false; float Lt = pieces.Sum(p => p.L);
		float Ground(float s) { foreach (var p in pieces) { if (s <= p.L || p == pieces[^1]) { var q = TrackGeo.Point(p, Math.Min(s, p.L)); return TrackGeo.Ground0(q.x, q.z) + TrackGeo.FormationDrop; } s -= p.L; } return 0; }
		for (int round = 0; ; round++)
		{
			bool wet = false;
			// at a junction the lines lie side by side until they have parted (and before they join); once clear, a line stays clear, and it never crosses the line it leaves
			var hits = new List<(float s, float y, float mine)>(); var at = new List<(float s, float x, float z, float y, bool any)>(); float s0 = 0;
			foreach (var p in pieces) { int n = Math.Max(1, (int)MathF.Ceiling(p.L / 2)); for (int i = 0; i <= n; i++) { float t = p.L * i / n; var q = TrackGeo.Point(p, t); float y = TrackGeo.Y(p, t); at.Add((s0 + t, q.x, q.z, y, near.Hit(q.x, q.z, y, TrackNet.SideRoom + 0.5f, all: true) != null)); } s0 += p.L; }
			int i0 = 0, i1 = at.Count - 1; if (st.Fixed) while (i0 < at.Count && at[i0].any) i0++; if (snap != null) while (i1 >= 0 && at[i1].any) i1--; float open = st.JuncSeg != null ? 40 : 10;
			if (st.Fixed && snap != null && s0 > 30 && i0 >= at.Count) return "It lies on a line that is there already";
			for (int i = 0; i < at.Count; i++)
			{
				var q = at[i]; if (!q.any) continue; bool mid = i > i0 && i < i1, edge = snap == null && q.s > open || snap != null && q.s > open && q.s < s0 - 40;
				var h = near.Hit(q.x, q.z, q.y, all: mid) ?? (edge ? near.Hit(q.x, q.z, q.y, 1.5f, all: true) : null); if (h != null) hits.Add((q.s, h.Value, q.y));
			}
			if (hits.Count == 0)
			{
				var l = pieces[^1]; var e = TrackGeo.Point(l, l.L); if (st.Fixed && snap == null && l.L > 5 && near.On(e.x, e.z, TrackGeo.Y(l, l.L), e.h)) return "It lies on the line it branches from: choose a curve, or a longer piece";
				foreach (var n in near.Ends) if (n != st.Node && n != snap) foreach (var q in at) if (q.s > 3 && MathF.Abs(q.x - n.X) < 1.6f && MathF.Abs(q.z - n.Z) < 1.6f && MathF.Abs(q.y - n.Y) < 2.2f) foreach (var p in pieces) for (float t = 0; t <= p.L; t += 2) { var e2 = TrackGeo.Point(p, t); if (new Vector2(e2.x - n.X, e2.z - n.Z).Length() < 1.6f && MathF.Abs(MathF.Sin(e2.h - n.H)) < 0.04f) return "It runs over the end of a line that is there already: go on from its gold ring"; }
				if (!may) return null; foreach (var q in at) if (Wet(q.x, q.z, q.y) is { } ws && !(q.s < 4 && st.Fixed) && !(snap != null && q.s > s0 - 4)) hits.Add((q.s, ws, q.y)); if (hits.Count == 0) return null; wet = true;   // (over water: lifted out of it)
			}
			if (wet && round >= 7) return null;
			if (wet && round >= 3 && !st.Fixed && !startUp) { float up = hits.Max(h => h.y + 1.2f - h.mine); if (up <= 4) { st.Y += up; startUp = true; } }   // climbing as steeply as it may already: a new line may start on a low bank
			string bad = $"Other track is in the way, {hits[0].s:0} m along"; if (!may && !pieceMode) return $"An even line would run into other track, {hits[0].s:0} m along: let the heights follow the ground"; if (!may || round >= 7) return bad + (may ? ": start further away, so that the line can climb over it" : (pieceMode ? ": go over it with Up pieces, or round it" : ""));
			foreach (var (s, y, mine) in hits)
			{
				var had = hops.FindIndex(h => MathF.Abs(h.s - s) < 3); float g = Ground(s); int way = had >= 0 ? hops[had].way : wet || g > y - 5 ? 1 : -1; float want = wet ? y + 2.5f + 0.5f * round : y + way * (TrackNet.HeadRoom + 0.9f + 0.5f * round); if (had >= 0) hops[had] = (hops[had].s, way > 0 ? Math.Max(hops[had].y, want) : Math.Min(hops[had].y, want), way); else hops.Add((s, want, way));
			}
			float Tgt(float s) { float v = target != null ? target(s) : Ground(s); foreach (var h in hops) if (h.way > 0) v = Math.Max(v, h.y - gmax * 0.85f * Math.Max(0, MathF.Abs(s - h.s) - 8)); foreach (var h in hops) if (h.way < 0) v = Math.Min(v, h.y + gmax * 0.85f * Math.Max(0, MathF.Abs(s - h.s) - 8)); return v; }
			if (!TrackGeo.ProfileFollow(pieces, st.Y, snap?.Y, gmax, gIn, Tgt, round < 2 ? win : Math.Min(win, 5), round < 2 ? its : Math.Min(its, 3), gEnd)) return wet ? null : bad + ": there is no room to climb over it and come down again"; TrackGeo.LimitGrade(pieces, st.Y, snap?.Y, gmax);
		}
	}

	/// a line that comes back through itself (not over or under it): how far along, or null
	static string InItself(List<Piece> pieces)
	{
		var pt = new List<(float x, float z, float y)>(); const float st = 4; foreach (var p in pieces) for (float t = 0; t < p.L; t += st) { var q = TrackGeo.Point(p, t); pt.Add((q.x, q.z, TrackGeo.Y(p, t))); }
		for (int i = 0; i < pt.Count; i++) for (int j = i + 15; j < pt.Count;) { float dx = pt[i].x - pt[j].x, dz = pt[i].z - pt[j].z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < TrackNet.SideRoom + 0.5f && MathF.Abs(pt[i].y - pt[j].y) < TrackNet.HeadRoom) return "The line would run through itself"; j += Math.Max(1, (int)((d - TrackNet.SideRoom - 0.5f) / st)); }
		return null;
	}

	/// the water level where a line runs through water (not over it, nor deep under it), or lies in the open below the sea on dry land: the sea would fill its cutting
	static float? Wet(float x, float z, float y)
	{
		var (ws, wp) = TrackGeo.Water0(x, z); float g = TrackGeo.Ground0(x, z); if (y - TrackGeo.FormationDrop <= g - RailSettings.TunnelMin) return null;
		return wp > 0 && ws > g - 0.2f && y < ws + 0.6f ? ws : TrackGeo.T.Sea is { } sea && y < sea + 0.6f ? sea : null;
	}
	/// a line through water (not over it, nor deep under it): how far along, or null
	static string InWater(BuildStart st, List<Piece> pieces)
	{
		float s0 = 0; bool on = st.Fixed, low = st.Fixed;   // still in the water, or below the sea, that the track it starts from lies in (from a low bank into the water is not going on)
		foreach (var p in pieces)
		{
			for (float t = 0; t <= p.L; t += 2)
			{
				var q = TrackGeo.Point(p, t); bool wet = Wet(q.x, q.z, TrackGeo.Y(p, t)) != null; var (ws, wp) = TrackGeo.Water0(q.x, q.z); bool water = wet && wp > 0 && ws > TrackGeo.Ground0(q.x, q.z) - 0.2f;
				if (water && !on) return $"The line would run through the water, {s0 + t:0} m along"; if (wet && !low) return $"The cutting would lie below the sea and fill up, {s0 + t:0} m along"; on &= water; low &= wet;
			}
			s0 += p.L;
		}
		return null;
	}
}
