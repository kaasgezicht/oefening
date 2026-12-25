using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The route planner (the web version's js/route.js): tap a start and a destination, and an A* search over real track pieces
// (16 m straights and curves no tighter than the minimum radius) finds a line that hugs the terrain. Each step is priced by
// length, curvature, grade above an easy grade, and the cutting / embankment it needs; deep cuts are priced as tunnels, high fills
// and water as bridges. A ladder of tries: easy grades first (the line winds round a mountain to keep to them), then steeper, then
// tunnels, and only last a line that follows the ground steeply. Runs on a worker thread; Progress can be read meanwhile.
public static class Route
{
	public enum Prefer { Scenic, Direct, Tunnel, Surface }
	public static float RouteGrade = 0.04f, TunnelMax = 600;

	public class End { public TNode Node; public Seg JuncSeg; public float JuncT; public float X, Z, Y, H; }   // JuncSeg: a point on a line (a junction is made there)
	public class Result { public List<Piece> Pieces; public float H0; public Func<float, float> Target; public int Steep; public bool SteepWarn, Scrap; public int Steps; public float Used; public Works.Best Lie; }   // Scrap: it keeps a very short tunnel, there was no line without; Used: its steepest step; Lie: the heights worked out over the whole line

	public static volatile float Progress;

	public static Result Plan(End a, End b, Prefer prefer, Func<bool> cancelled, TrackNet.Near near = null)
	{
		if (near?.Empty == true) near = null; float gy = b.Node != null ? b.Node.Y : b.JuncSeg != null ? b.Y : TrackGeo.Ground0(b.X, b.Z) + TrackGeo.FormationDrop, dy = Math.Abs(gy - a.Y);
		float rg = Math.Clamp(RouteGrade, 0.01f, 0.1f);
		float dist = new Vector2(b.X - a.X, b.Z - a.Z).Length(); int L0 = (int)MathF.Round(Math.Min(160000, 60000 + dist * 25));
		bool strict = RailSettings.MaxGrade <= rg;
		var tries = new[]
		{
			// with care: the prices of Works, with a coarse map of the way (Compass.cs), so the line is the best one or close to it; the tries after it are quick and greedy
			new Opt { Gc = rg, GwF = 1, TunX = 5, Fine = true, Lim = strict && prefer != Prefer.Scenic ? L0 * 2 / 3 : L0 },
			new Opt { Gc = rg * 2.25f, GwF = 0.7f, TunF = 0.6f, Lim = L0 },
			strict ? new Opt { Gc = rg, GwF = 1, TunX = 10, Fine = true, Eager = 2, Mouth = 2, Lim = L0 } : new Opt { Gc = rg * 1.5f, Cap = 0.15f, GwF = 0.6f, Tun = true, TunX = 3, Lim = L0 },   // (at the limit: straight after the coarse map, which nearly always knows a way; the first try may drown in lines that cost the same. Else steps and tunnels cheaper: another way through)
			strict ? new Opt { Gc = rg, GwF = 1, TunX = 10, Fine = true, Eager = 4, Mouth = 3, Shift = 0.5f, Lim = L0 } : new Opt { Gc = rg * 1.5f, Cap = 0.12f, GwF = 0.6f, Tun = true, TunX = 10, TunF = 0.5f, Lim = L0 },
			// the last try: a line that follows the ground steeply; where the limits forbid that, cheap tunnels and a longer search (it finds
			// most of what the scenic tries miss: 10 → 23 of 24 random pairs at 4 % and 150 m on the default world)
			strict ? new Opt { Gc = rg, Tun = true, TunX = 10, As = prefer == Prefer.Surface ? Prefer.Scenic : Prefer.Tunnel, Lim = L0 * 4 } : new Opt { Gc = 1e9f, Cap = 0.3f, GwF = 0, Lim = 90000 },
			// each search keeps one line per 7 m cell, so a place that is only just reachable can be missed by the way the cells fall (a metre
			// further on it is found): once more with the cells and the headings shifted by half
			strict ? new Opt { Gc = rg, Tun = true, TunX = 10, As = Prefer.Tunnel, Lim = L0 * 3, Shift = 0.5f, Mouth = 0.4f } : null,
		};
		Result spare = null;   // a line whose heights break a rule somewhere (a scrap of tunnel, a cutting too deep): only when no other is found
		var shun = new List<Vector2>();   // places where the building rules refused a line: the next search goes round them
		bool avoid = false; Result Spare() { if (spare != null && spare.Lie == null && RailSettings.FollowProfile) spare.Scrap = ScrapAt(near, spare, a, b, prefer) != null; return spare; }
		for (int i = 0; i < tries.Length; i++)
		{
			if (tries[i] == null || strict && i == 1) continue;   // the limit is the easy grade already: this would search the same lines again
			int ii = i;
			var res = Once(a, b, tries[i].As ?? prefer, tries[i], f => Progress = (ii + f) / tries.Length, cancelled, near, shun);
			if (cancelled()) return null;
			if (res == null && avoid && Planner.FromRoute(near ?? new TrackNet.Near(), spare, a, b, prefer).Ok) return Spare();   // (no way round the place of that short tunnel: don't let the player wait for nothing)
			if (res == null) continue; var easy = res.Target; Lay(res, a, gy, tries[i], prefer, near, cancelled); res.Steep = strict && i <= 3 ? 0 : i; res.SteepWarn = i == 4 && !strict; if (res.Lie == null)
			{
				// no good heights for this line: when that leaves a scrap of tunnel, look for a line that keeps away from there
				spare ??= res; if (RailSettings.FollowProfile && shun.Count < 4 && ScrapAt(near, res, a, b, prefer) is { } at && at.DistanceTo(new(a.X, a.Z)) > 24 && at.DistanceTo(new(b.X, b.Z)) > 24 && !shun.Exists(q => q.DistanceTo(at) < 4)) { shun.Add(at); avoid = true; i--; } continue;
			}
			// near other track: what the rules for building would refuse is no way either, so look on
			var plan = near == null || !RailSettings.FollowProfile ? null : Planner.FromRoute(near, res, a, b, prefer); if (plan?.Ok != false) return Flowing(res, plan, a, b, gy, tries[i], prefer, near, cancelled);
			// the heights the search itself had: beside a junction or a tunnel mouth they may fit where the best ones don't
			var plain = new Result { Pieces = res.Pieces, H0 = res.H0, Target = easy, Steep = res.Steep, SteepWarn = res.SteepWarn, Steps = res.Steps, Used = res.Used }; if (Planner.FromRoute(near, plain, a, b, prefer).Ok) return plain; spare ??= res;
			if (plan.FaultAt is { } bad && shun.Count < 4 && bad.DistanceTo(new(a.X, a.Z)) > 24 && bad.DistanceTo(new(b.X, b.Z)) > 24) { shun.Add(bad); i--; }
		}
		return Spare();
	}

	/// how poorly the mouths of its tunnels lie, together (Works.MouthAt)
	static float Mouths(Result r)
	{
		(float x, float z, float h) At(float s) { foreach (var p in r.Pieces) { if (s <= p.L) return TrackGeo.Point(p, s); s -= p.L; } var l = r.Pieces[^1]; return TrackGeo.Point(l, l.L); }
		float sum = 0; foreach (var (a, b) in r.Lie.Tunnels) { var p = At(a); var q = At(b); sum += Works.MouthAt(p.x, p.z, p.h) + Works.MouthAt(q.x, q.z, q.h + Mathf.Pi); } return sum;
	}

	/// the found line in long straights and wide curves (Flow.cs), as far aside as costs hardly more to build; else as it was found
	static Result Flowing(Result res, Plan plan, End a, End b, float gy, Opt opt, Prefer prefer, TrackNet.Near near, Func<bool> cancelled)
	{
		if (!RailSettings.FollowProfile) return res; float bad = Mouths(res); foreach (var (tol, high) in new[] { (22f, 4f), (18, 2), (14, 1), (8, 0.5f), (5, 0.25f) })
		{
			var p = Flow.Draw(res.Pieces, a.Node != null || a.JuncSeg != null, b.Node != null || b.JuncSeg != null, tol, high, Math.Max(RailSettings.MinRadius, 20), res.Lie.Tunnels.Select(t => (t.a, t.b)), cancelled); if (cancelled()) return null; if (p == null) continue;
			var n = new Result { Pieces = p, H0 = p[0].H0, Steep = res.Steep, SteepWarn = res.SteepWarn, Steps = res.Steps, Used = res.Used }; Lay(n, a, gy, opt, prefer, near, cancelled); if (n.Lie == null || n.Lie.Cost > res.Lie.Cost * 1.04f + 15 || Mouths(n) > bad + 0.25f * Math.Max(1, res.Lie.Tunnels.Count)) continue;
			if (near != null && !Planner.FromRoute(near, n, a, b, prefer).Ok) continue; return n;
		}
		return res;
	}

	/// where a found line would get a tunnel shorter than any engineer would dig, or null
	static Vector2? ScrapAt(TrackNet.Near near, Result res, End a, End b, Prefer prefer)
	{
		float s0 = 0, from = -1, to = -1; foreach (var p in Planner.FromRoute(near ?? new TrackNet.Near(), res, a, b, prefer).Pieces)
		{
			foreach (var sp in p.Spans ?? new()) if (sp.Type == 't') { if (from >= 0 && s0 + sp.T0 - to > 1) { if (to - from < Works.LeastTunnel - 4) break; from = -1; } if (from < 0) from = s0 + sp.T0; to = s0 + sp.T1; }
			s0 += p.L;
		}
		if (from < 0 || to - from >= Works.LeastTunnel - 4) return null; float m = (from + to) / 2; foreach (var p in res.Pieces) { if (m <= p.L) { var q = TrackGeo.Point(p, m); return new(q.x, q.z); } m -= p.L; } return null;
	}

	/// the search looks a step ahead; now that the line on the map is known, the best heights over the whole of it
	static void Lay(Result res, End a, float gy, Opt opt, Prefer prefer, TrackNet.Near near, Func<bool> cancelled)
	{
		float most = Math.Min(RailSettings.MaxGrade, opt.Cap), easy = Math.Min(most, Math.Max(opt.Gc, 0.01f)); var w = Works.For(prefer);
		foreach (float g in new[] { easy, Math.Min(most, Math.Max(easy, res.Used)), most }.Distinct()) if (Works.Heights(res.Pieces, a.Y, gy, g, w, near, cancelled) is { } l) { res.Lie = l; res.Target = l.Target; return; }
	}

	class Opt { public float Gc, GwF = 1, TunF = 0, Cap = 1, TunX = 1, Mouth = 1, Eager = 1.1f; public bool Tun, Fine; public int Lim; public float Shift; public Prefer? As; }
	struct N { public float X, Z, H, Y, G, K, Tr, Br; public int P; public bool Closed; }

	static Result Once(End a, End b, Prefer prefer, Opt opt, Action<float> progress, Func<bool> cancelled, TrackNet.Near near, List<Vector2> shun)
	{
		var T = TrackGeo.T; float Rmin = Math.Max(RailSettings.MinRadius, 20), Rg = Math.Max(Rmin * 2.4f, 170); const float STEP = 16; float W = T.W; const float M = 14;
		float gmax = Math.Min(RailSettings.MaxGrade, opt.Cap);
		float[] KS = { 0, 1 / Rg, -1 / Rg, 1 / Rmin, -1 / Rmin };
		// four ways to weigh a line: scenic (winding round the hills), direct (short, earthworks cheap), tunnel (straight through on a smooth
		// grade), surface (hug the ground; tunnels only 10–50 m, bridges at most 100 m)
		(float earth, float tunnel, float bridge, float curve, float heur) w = prefer switch
		{
			Prefer.Direct => (0.18f, 2.2f, 1.8f, 0.12f, 1.6f),
			Prefer.Tunnel => (0.5f, 0.35f, 1.6f, 0.15f, 1.6f),
			Prefer.Surface => (1.1f, 2.5f, 2.5f, 0.25f, 1.3f),
			_ => (0.6f, 7f, 5f, 0.35f, 1.35f),
		};
		var mw = Works.For(prefer); bool fine = opt.Fine; float bore = opt.TunF > 0 ? opt.TunF : 1; float cutMax = fine ? mw.Cut : RailSettings.TunnelMin;  const float PM = 3.5f, MB = 1.5f, EM = 4;   // (more than their price in Works: here the line can still turn to a better place, afterwards it cannot)
		if (opt.TunF > 0) w.tunnel *= opt.TunF;
		if (!fine) w.heur *= 2;   // greedy: many lines cost nearly the same, and a plain A* would comb through all of them
		bool SURF = prefer == Prefer.Surface, TUN = prefer == Prefer.Tunnel || opt.Tun; float WIDE = Math.Min(10, opt.TunX), TMAX = SURF ? 80 * WIDE : Math.Max(50, TunnelMax * opt.TunX), BMAX = 100 * WIDE;   // (Surface: only when there is no way on the ground a longer bridge or tunnel)
		float GC = Math.Min(gmax, opt.Gc), HG = GC, GW = (prefer == Prefer.Direct ? 1.0f : prefer == Prefer.Tunnel ? 1.8f : 2.5f) * opt.GwF;
		float gx = b.X, gz = b.Z; float[] ghs = b.Node != null ? new[] { TrackGeo.WrapPi(b.Node.H + Mathf.Pi) } : b.JuncSeg != null ? new[] { b.H, TrackGeo.WrapPi(b.H + Mathf.Pi) } : null;   // the headings it may arrive in (on a line: either way along it)
		float gy = b.Node != null ? b.Node.Y : b.JuncSeg != null ? b.Y : TrackGeo.Ground0(b.X, b.Z) + TrackGeo.FormationDrop;
		const float CELL = 7; const int NH = 36;
		long Key(float x, float z, float h, int r, float y)
		{
			long ix = (long)MathF.Round(x / CELL + opt.Shift), iz = (long)MathF.Round(z / CELL + opt.Shift);
			long ih = ((long)MathF.Round(TrackGeo.WrapPi(h) / Mathf.Tau * NH + opt.Shift) + NH) % NH;
			return ((((ix * 4000 + iz) * NH + ih) * 16 + r) * 64) + (near?.Round(x, z) == true ? (long)MathF.Round(y / 1.6f) & 63 : opt.Fine ? (long)MathF.Round(y / 3) & 15 : (long)MathF.Round(y / 12) & 3);   // near other track the height counts: one line there may be climbing to cross it
		}
		var nodes = new List<N>(); var best = new Dictionary<long, float>(); var heap = new PriorityQueue<int, float>();
		float Hd(float x, float z) => MathF.Sqrt((gx - x) * (gx - x) + (gz - z) * (gz - z));
		float HY(float x, float z, float y) => Math.Max(Hd(x, z), Math.Abs(gy - y) / HG);
		var map = fine ? new Compass(a.X, a.Z, a.Y, gx, gz, gy, GC, gmax, mw, 1.4f, bore, Rmin, a.Node != null ? a.H : null, ghs, cancelled) : null; if (map?.Reached == false) return null;   // (no way there at this grade)
		void Push(N n) { nodes.Add(n); heap.Enqueue(nodes.Count - 1, n.G + (fine ? opt.Eager * map.Left(n.X, n.Z, n.Y, n.H) : w.heur * HY(n.X, n.Z, n.Y))); }
		float G0(float x, float z) => TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop;
		float GWt(float x, float z) { float g = G0(x, z); var wt = TrackGeo.Water0(x, z); return wt.presence > 0 ? Math.Max(g, wt.surface + 3) : g; }   // over water the line keeps above it
		if (a.Node != null) Push(new N { X = a.X, Z = a.Z, H = a.H, Y = a.Y, P = -1 });
		else if (a.JuncSeg != null) { Push(new N { X = a.X, Z = a.Z, H = a.H, Y = a.Y, P = -1 }); Push(new N { X = a.X, Z = a.Z, H = TrackGeo.WrapPi(a.H + Mathf.Pi), Y = a.Y, P = -1 }); }   // a branch leaves along the line, either way
		else for (int i = 0; i < 24; i++) Push(new N { X = a.X, Z = a.Z, H = i / 24f * Mathf.Tau, Y = a.Y, P = -1 });
		int found = -1, exp = 0; List<Piece> join = null;
		bool OkJoin(List<Piece> bb, float d)
		{
			if (bb == null || bb.Count == 0) return false; float s = 0;
			foreach (var q in bb) { if (Math.Abs(q.K) > 1 / Rmin * 1.02f || Math.Abs(q.K * q.L) >= 2.2f) return false; s += q.L; }
			return s < d * 1.6f + 20;
		}
		// how close the search must come before one last curve reaches the end: gentle curves need more room to line up
		float reach = Rmin * 0.6f, slack = gmax < 0.3f ? 1 : 6;
		var ys = new float[8];
		// on or through the very line it leaves or joins, 40 m or further from there (the search looks every 8 m; KeepClear refuses what still lies on it after 40)
		bool Bares(float x, float z, float h, float y) { float v = y - TrackGeo.FormationDrop - TrackGeo.Ground0(x, z); return v < 4 && v > -5.5f && near.Dug(x, z, h, y) == 't'; }   // (a cutting beside a tunnel: Clear.cs)
		bool Over(float x, float z, float y) => near != null && Hd(x, z) > 36 && (x - a.X) * (x - a.X) + (z - a.Z) * (z - a.Z) > 36 * 36 && (near.Hit(x, z, y, 1.6f, all: true) != null || near.Hit(x, z, y, 4.2f, 16, all: true) != null && near.Hit(x, z, y, 4.2f, 16) == null);   // (close to the junction not over or under that line either: it could not get level with it in time)
		// the last curve, at an even grade to the end: clear of other track too
		bool Free(List<Piece> bb, float y)
		{
			foreach (var no in shun) foreach (var q in bb) for (float t = 0; t <= q.L; t += 4) { var p = TrackGeo.Point(q, t); if ((p.x - no.X) * (p.x - no.X) + (p.z - no.Y) * (p.z - no.Y) < 15 * 15) return false; }
			if (near == null) return true; float Lt = bb.Sum(q => q.L), s = 0; foreach (var q in bb) { for (float t = 0; t <= q.L; t += 4) { var p = TrackGeo.Point(q, t); float yy = Mathf.Lerp(y, gy, (s + t) / Lt); if (near.Hit(p.x, p.z, yy) != null || Lt - s - t > 40 && Over(p.x, p.z, yy)) return false; } s += q.L; } return true;
		}
		while (heap.Count > 0 && exp < opt.Lim)
		{
			int id = heap.Dequeue(); var n = nodes[id]; if (n.Closed) continue; n.Closed = true; nodes[id] = n; exp++;
			if ((exp & 4095) == 0) { progress(exp / (float)opt.Lim); if (cancelled()) return null; }
			float d = Hd(n.X, n.Z);
			if (d < Math.Max(STEP * 2.2f, reach) && exp > 1 && Math.Abs(n.Y - gy) <= slack + gmax * d)   // close, and the height can still be met
			{
				if (ghs != null) { foreach (float gh in ghs) { var bb = TrackGeo.Biarc(n.X, n.Z, n.H, gx, gz, gh); if (OkJoin(bb, d) && Free(bb, n.Y) && (join == null || bb.Sum(q => q.L) < join.Sum(q => q.L))) { found = id; join = bb; } } if (found >= 0) break; }
				else if (d < Math.Max(STEP * 1.05f, reach)) { var ac = TrackGeo.ArcThrough(n.X, n.Z, n.H, gx, gz); if (ac != null && Math.Abs(ac.Value.k) <= 1 / Rmin) { found = id; join = new List<Piece> { new() { X0 = n.X, Z0 = n.Z, H0 = n.H, K = ac.Value.k, L = ac.Value.L } }; break; } }
			}
			foreach (var k in KS)
			{
				var e = TrackGeo.Point(n.X, n.Z, n.H, k, STEP);
				if (e.x < M || e.z < M || e.x > W - M || e.z > W - M) continue;
				if (shun.Count > 0) { bool no = false; foreach (var p in shun) if ((p.X - e.x) * (p.X - e.x) + (p.Y - e.z) * (p.Y - e.z) < 15 * 15) no = true; if (no) continue; }
				var m = TrackGeo.Point(n.X, n.Z, n.H, k, STEP / 2);
				float gm = G0(m.x, m.z), ge = G0(e.x, e.z), gwe = GWt(e.x, e.z);
				// the heights this step may end at: following the ground, and on steep ground also at an easy grade (cutting, tunnel, bank,
				// bridge); with cheap tunnels also an even grade toward the destination
				float yF = Math.Clamp(gwe, n.Y - gmax * STEP, n.Y + gmax * STEP), yC = Math.Clamp(gwe, n.Y - GC * STEP, n.Y + GC * STEP);
				int ny = 0; ys[ny++] = yF; if (Math.Abs(yF - yC) > 0.5f) ys[ny++] = yC;
				if (TUN) { float yG = n.Y + Math.Clamp((gy - n.Y) / Math.Max(d, STEP) * STEP, -GC * STEP, GC * STEP); bool far = true; for (int q = 0; q < ny; q++) if (Math.Abs(ys[q] - yG) <= 0.5f) far = false; if (far) ys[ny++] = yG; }
				// in a hill or over a valley it need not make for the ground: level, or the other way, too
				if (fine && Math.Abs(gwe - yC) > 1.5f) foreach (float g in new[] { 0, gwe > yC ? -GC : GC }) { float y2 = n.Y + g * STEP; bool far = true; for (int q = 0; q < ny; q++) if (Math.Abs(ys[q] - y2) <= 0.3f) far = false; if (far) ys[ny++] = y2; }
				if (near?.Round(e.x, e.z) == true) foreach (float g in new[] { GC, 0, -GC }) { float y2 = n.Y + g * STEP; if (y2 < gwe - 2) continue; bool far = true; for (int q = 0; q < ny; q++) if (Math.Abs(ys[q] - y2) <= 0.3f) far = false; if (far) ys[ny++] = y2; }   // up to a bridge over the other line, and down again
				float mouth = -1; float bas = STEP + w.curve * Math.Abs(k) * Rmin * STEP + (k != n.K ? 3 : 0) + (Math.Sign(k) * Math.Sign(n.K) < 0 ? 6 : 0);
				for (int yi = 0; yi < ny; yi++)
				{
					float y1 = ys[yi], ym = (n.Y + y1) / 2, gr = Math.Abs(y1 - n.Y) / STEP; float tr = n.Tr, br = n.Br;
					float cost = bas + (gr > GC ? STEP * GW * ((gr - GC) / GC) * ((gr - GC) / GC) : 0);
					for (int pass = 0; pass < 2 && !float.IsInfinity(cost); pass++)
					{
						float yy = pass == 0 ? ym : y1, gg = pass == 0 ? gm : ge; float qx = pass == 0 ? m.x : e.x, qz = pass == 0 ? m.z : e.z;
						float dd = yy - gg; var wt = TrackGeo.Water0(qx, qz); float c; int kind = 0;   // 1 bridge, 2 tunnel
						if (wt.presence > 0) { if (!RailSettings.Bridges) c = float.PositiveInfinity; else { c = (fine ? mw.Bridge : w.bridge) * STEP / 2; kind = 1; } }
						else if (dd > 0) { if (dd < RailSettings.BridgeMin || !RailSettings.Bridges) c = fine ? mw.Earth * Works.Dig(dd) * STEP / 2 : dd * dd * w.earth * STEP / 8; else { c = fine ? mw.Bridge * STEP / 2 + dd * 0.4f : w.bridge * STEP / 2 + dd * 0.3f; kind = 1; } }
						else
						{
							if (-dd < cutMax || !RailSettings.Tunnels) { c = fine ? mw.Earth * Works.Dig(dd) * STEP / 2 : dd * dd * w.earth * STEP / 8; if (TUN && !fine && RailSettings.Tunnels) c = Math.Min(c, w.tunnel * STEP / 2 + 2); }
							else { c = (fine ? mw.Tunnel * bore : w.tunnel) * STEP / 2; kind = 2; }
						}
						// a portal costs, a poorly placed one much more; an abutment costs too
						if (kind == 2 != tr > 0 && mw.Mouth > 0) { if (mouth < 0) mouth = Works.MouthAt(m.x, m.z, tr > 0 ? m.h + Mathf.Pi : m.h); c += mw.Mouth * opt.Mouth * (MB + PM * mouth) + Works.Beside(near, m.x, m.z, gm); } if (kind == 1 != br > 0) c += mw.End * EM * opt.Mouth;
						br = kind == 1 ? br + STEP / 2 : 0; tr = kind == 2 ? tr + STEP / 2 : 0;
						if ((SURF && br > BMAX) || tr > TMAX) c = float.PositiveInfinity;
						else if (!fine && kind == 2 && tr > 200 && !(opt.TunX >= 10)) c += Math.Min(24, (tr - 200) * 0.04f);   // long tunnels cost more and more
						cost += c;
					}
					if (float.IsInfinity(cost)) continue; if (near != null && (near.Hit(e.x, e.z, y1, 5, TrackNet.HeadRoom + 0.7f) != null || near.Hit(m.x, m.z, ym, 5, TrackNet.HeadRoom + 0.7f) != null || Over(e.x, e.z, y1) || Over(m.x, m.z, ym) || Bares(m.x, m.z, m.h, ym))) continue;
					float ng = n.G + cost;
					int r = SURF ? Math.Min(3, (int)MathF.Ceiling(tr / 16 / WIDE)) * 4 + Math.Min(3, (int)MathF.Ceiling(br / 34 / WIDE)) : Math.Min(3, (int)MathF.Ceiling(tr / Math.Max(64, TMAX / 3)));
					long kk = Key(e.x, e.z, e.h, r, y1);
					if (best.TryGetValue(kk, out var prev) && prev <= ng) continue;
					best[kk] = ng;
					Push(new N { X = e.x, Z = e.z, H = e.h, Y = y1, G = ng, K = k, P = id, Tr = tr, Br = br });
				}
			}
		}
		Log.Info($"route search{(fine ? " with care" : "")}: {exp} steps, {(found >= 0 ? "found" : "no route")} ({prefer}, grades {opt.Gc * 100:0.#} % easy, {gmax * 100:0.#} % at most)");
		if (found < 0) return null;
		var ks = new List<float>(); var yl = new List<float>();
		for (int i = found; nodes[i].P >= 0; i = nodes[i].P) { ks.Add(nodes[i].K); yl.Add(nodes[i].Y); }
		ks.Reverse(); yl.Reverse();
		var st = nodes[found]; while (st.P >= 0) st = nodes[st.P];
		// merge equal steps into longer pieces
		var pieces = new List<Piece>(); float x = st.X, z = st.Z, h = st.H;
		for (int i = 0; i < ks.Count;)
		{
			int j = i; while (j < ks.Count && ks[j] == ks[i]) j++;
			var p = new Piece { X0 = x, Z0 = z, H0 = h, K = ks[i], L = STEP * (j - i) }; pieces.Add(p);
			var e = TrackGeo.Point(p, p.L); x = e.x; z = e.z; h = e.h; i = j;
		}
		foreach (var q in join) if (q.L > 0.4f) pieces.Add(q);
		yl.Insert(0, st.Y); var yArr = yl.ToArray(); float used = 0; for (int i = 1; i < yArr.Length; i++) used = Math.Max(used, Math.Abs(yArr[i] - yArr[i - 1]) / STEP);
		// the heights the search chose, by distance along the line: the profile follows these, not the bare ground
		float Tgt(float s)
		{
			if (yArr.Length < 2) return yArr[0];
			float f = Math.Clamp(s / STEP, 0, yArr.Length - 1); int i = Math.Min(yArr.Length - 2, (int)f);
			return Mathf.Lerp(yArr[i], yArr[i + 1], f - i);
		}
		return new Result { Pieces = pieces, H0 = st.H, Target = Tgt, Steps = exp, Used = used };
	}
}
