using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// where a new stretch of track starts: an existing node (a free end), a point on a piece (a junction, split when it is built),
/// or a free point on the ground (a new line). H is the heading the new track leaves in, G its grade.
public class BuildStart
{
	public TNode Node; public Seg JuncSeg; public float JuncT;
	public float X, Z, Y, H, G;
	public static BuildStart Of(TNode n) => new() { Node = n, X = n.X, Z = n.Z, Y = n.Y, H = n.H, G = n.G };
	public bool Fixed => Node != null || JuncSeg != null;   // its height and heading are given by the track there
}

/// a planned stretch (shown as a ghost until it is built)
public class Plan
{
	public List<Piece> Pieces; public BuildStart Start; public TNode Snap; public Seg SnapSeg; public float SnapT;   // SnapSeg: it ends on a line, a junction is made there (Snap is then where, not yet a node)
	public bool Ok; public bool Warn; public string Msg = "";
	public float MinR = 1e9f, Steep, Bridge, Tunnel;   // the ghost label: tightest curve, steepest grade, structure metres
	public Vector3 End; public float EndH;
	public List<(Seg old, Seg neu)> Mends;   // track there already whose bridge or tunnel goes on in this one, or closes up with it
	public Vector2? FaultAt;   // where the rules refused it, when that is one place
	public Works.Best Lie;   // (a route: how its heights were worked out)
	public float Length => Pieces?.Sum(p => p.L) ?? 0;
}

/// how the heights of a plan are chosen: follow the ground (smoothed, within the grade limit), one even grade to the ground at the
/// end, or a fixed grade (pieces: level, up, down)
public enum ProfileMode { Follow, EvenToGround, Fixed }

// The web version's js/build.js planning, without the screen: pieces (a fixed set like model track), drawn lines fitted to a finger
// stroke, joining ends with an S-curve, and the heights, bridges and tunnels of a plan.
public static partial class Planner
{
	/// what stands where no track may go (null: nothing), set by the world
	public static System.Func<float, float, string> Blocked; public static System.Func<List<Piece>, int> Streets;   // and how many village streets a line crosses at their height
	public const float Turn = Mathf.Pi / 8;   // curve pieces turn 22.5°, so loops and parallel lines line up
	static float Rmin => Math.Max(RailSettings.MinRadius, 20);
	static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;

	/// heights, structures and a summary for a set of pieces
	public static Plan Make(BuildStart st, List<Piece> pieces, TNode snap, ProfileMode mode, float grade = 0, bool pieceMode = false, Func<float, float> target = null, bool smooth = false, TrackNet.Near near = null, Works.Best lie = null, float cut = 0)
	{
		int win = smooth ? 40 : lie != null ? 3 : 5, its = smooth ? 6 : lie != null ? 2 : 3;   // a routed line follows the heights the search chose (tunnel routes: smoothed hard)
		var T = TrackGeo.T; float gmax = RailSettings.MaxGrade, y0 = st.Y, Lt = pieces.Sum(p => p.L); float? gIn = st.Fixed ? st.G : null, gEnd = snap != null ? -snap.G : null;
		int across = 0; string bad = ""; if (mode == ProfileMode.Follow || snap != null && pieceMode) target = SideBySide(st, pieces, snap, near, target);
		foreach (var p in pieces)
		{
			for (float t = 0; t <= p.L; t += 4) { var q = TrackGeo.Point(p, t); if (q.x < 10 || q.z < 10 || q.x > T.W - 10 || q.z > T.W - 10) { bad = "That runs off the edge of the world"; break; } }
			if (bad != "") break;
		}
		string TooSteep() => Math.Abs(snap.Y - y0) <= gmax * Lt * 0.6f ? $"There is no room to bend from the grade at one end to the grade at the other over {Lt:0} m. " + (pieceMode ? "Make the ends more level, or join them with a longer piece." : "Start further away.") : $"The ends are {Math.Abs(snap.Y - y0):0.0} m apart in height, too steep to join over {Lt:0} m (at most {gmax * 100:0.#} %). " +
			(pieceMode ? "Use Up / Down pieces to bring them level first." : "Start further away so it can climb.");
		if (snap != null)
		{
			if (mode == ProfileMode.Follow) { if (!TrackGeo.ProfileFollow(pieces, y0, snap.Y, gmax, gIn, target, win, its, gEnd, lie != null)) bad = bad == "" ? TooSteep() : bad; }
			else
			{
				float avg = (snap.Y - y0) / Lt; if (Math.Abs(avg) > gmax * 1.001f && bad == "") bad = TooSteep();
				if (bad == "" && !TrackGeo.ProfileEven(pieces, y0, snap.Y, gIn, gEnd, gmax, true)) bad = TooSteep();
			}
		}
		else if (mode == ProfileMode.Follow) TrackGeo.ProfileFollow(pieces, y0, null, gmax, gIn, target, win, its, null, lie != null);
		else if (mode == ProfileMode.EvenToGround)
		{
			var lp = pieces[^1]; var e = TrackGeo.Point(lp, lp.L);
			float yT = Clamp(TrackGeo.Ground0(e.x, e.z) + TrackGeo.FormationDrop, y0 - gmax * Lt, y0 + gmax * Lt);
			TrackGeo.ProfileEven(pieces, y0, yT, gIn, null, gmax, false);
		}
		else { float gs = Clamp(grade, -gmax, gmax); TrackGeo.ProfileFixed(pieces, y0, gs, gIn, gmax); }
		if (bad != "") TrackGeo.ProfileGrade(pieces, y0, y0, null, null); else TrackGeo.LimitGrade(pieces, y0, snap?.Y, gmax);
		if (Blocked != null && bad == "") foreach (var p in pieces) for (float t = 0; t <= p.L && bad == ""; t += 4) { var q = TrackGeo.Point(p, t); if (Blocked(q.x, q.z) is { } why && Math.Abs(TrackGeo.Y(p, t) - TrackGeo.Ground0(q.x, q.z)) < 10) bad = why; }
		if (bad == "") bad = KeepClear(st, pieces, snap, near, mode == ProfileMode.Follow, pieceMode, gmax, gIn, gEnd, target, win, its, ref across) ?? "";
		if (bad == "") bad = InItself(pieces) ?? "";
		if (bad == "" && InWater(st, pieces) is { } wet) bad = wet + (mode == ProfileMode.Follow ? "" : pieceMode ? ": build it higher, with Up pieces" : ": let the heights follow the ground");
		var stt = TrackGeo.Classify(pieces, near?.Before, near?.After, near, lie, cut); Vector2? where = null; if (bad == "" && stt.Bares) { bad = TrackGeo.BaresMsg; where = stt.BaresAt; }
		if (bad == "" && across > 0) foreach (var p in pieces) foreach (var b in near.All) foreach (var (ta, tb, _) in TrackNet.Meets(new Seg { X0 = p.X0, Z0 = p.Z0, H0 = p.H0, K = p.K, L = p.L }, b)) if (MathF.Abs(TrackGeo.Y(p, ta) - TrackGeo.Y(b, tb)) < 1 && TrackGeo.SpanAt(p.Spans, ta) != null) bad = "Lines can't cross at one height on a bridge or in a tunnel";
		float steep = 0, minR = 1e9f;
		foreach (var p in pieces)
		{
			if (Math.Abs(p.K) > 1e-7f) minR = Math.Min(minR, 1 / Math.Abs(p.K));
			for (float t = 0; t <= p.L; t += 4) steep = Math.Max(steep, Math.Abs(TrackGeo.Grade(p, t)));
		}
		var last = pieces[^1]; var end = TrackGeo.Point(last, last.L);
		var parts = new List<string> { $"{Lt:0} m" };
		if (minR < 1e8f) parts.Add($"curves {minR:0} m radius");
		if (steep > 0.004f) parts.Add($"up to {steep * 100:0.#} %");
		if (stt.Bridge > 0) parts.Add($"bridge {stt.Bridge:0} m" + (stt.Deep > WorldGen.ShelfDeep + 5 ? $" on piers {stt.Deep:0} m under water" : ""));
		if (stt.Tunnel > 0) parts.Add($"tunnel {stt.Tunnel:0} m");
		if (stt.MaxCut > 7) parts.Add($"cutting {stt.MaxCut:0} m deep");
		if (stt.MaxFill > 7) parts.Add($"embankment {stt.MaxFill:0} m high");
		if (across > 0) parts.Add(across == 1 ? "crosses another line at its height" : $"crosses {across} other lines at their height");
		if (bad == "" && Streets?.Invoke(pieces) is > 0 and int lc) parts.Add(lc == 1 ? "1 level crossing" : $"{lc} level crossings");
		if (snap != null) parts.Add("joins up");
		return new Plan
		{
			Pieces = pieces, Start = st, Snap = snap, Ok = bad == "", Warn = stt.MaxCut > 7 || stt.MaxFill > 7, Msg = bad != "" ? bad : string.Join(", ", parts), MinR = minR, Steep = steep, Bridge = stt.Bridge, Tunnel = stt.Tunnel, Mends = stt.Mends, Lie = lie, FaultAt = where,
			End = new Vector3(end.x, TrackGeo.Y(last, last.L), end.z), EndH = end.h,
		};
	}

	// ---- pieces

	/// dir: −2 sharp left, −1 gentle left, 0 straight, 1 gentle right, 2 sharp right (k > 0 turns right in Godot's x-z)
	public static Piece PieceGeom(BuildStart st, int dir, float len)
	{
		if (dir == 0) return new Piece { X0 = st.X, Z0 = st.Z, H0 = st.H, K = 0, L = len };
		float R = Math.Abs(dir) == 2 ? Rmin : Math.Max(Rmin * 2.3f, 160);
		return new Piece { X0 = st.X, Z0 = st.Z, H0 = st.H, K = Math.Sign(dir) / R, L = R * Turn };
	}

	/// the end of a piece close to a free end that faces back at it: join with an S-curve
	public static (List<Piece> pieces, TNode node)? JoinNear(TrackNet net, BuildStart st, float ex, float ez, float eh, float reach)
	{
		float kmax = 1 / Rmin * 1.02f;
		foreach (var n in net.FreeEnds())
		{
			if (st.Node != null && n.Id == st.Node.Id) continue;
			float d = MathF.Sqrt((n.X - ex) * (n.X - ex) + (n.Z - ez) * (n.Z - ez)); if (d > reach) continue;
			if (Math.Abs(TrackGeo.WrapPi(eh - (n.H + Mathf.Pi))) > 1.1f) continue;
			var b = TrackGeo.Biarc(st.X, st.Z, st.H, n.X, n.Z, n.H + Mathf.Pi);
			if (b != null && b.Count > 0 && b.All(q => Math.Abs(q.K) <= kmax && Math.Abs(q.K * q.L) < 2.2f)) return (b, n);
		}
		return null;
	}

	public static Plan Pieces(TrackNet net, BuildStart st, int dir, float len, ProfileMode mode, float grade)
	{
		var p = PieceGeom(st, dir, len); var pieces = new List<Piece> { p }; TNode snap = null;
		var e = TrackGeo.Point(p, p.L);
		var j = JoinNear(net, st, e.x, e.z, e.h, Math.Max(16, len * 0.45f));
		if (j != null) { pieces = j.Value.pieces; snap = j.Value.node; }
		return Make(st, pieces, snap, snap != null ? ProfileMode.Follow : mode, grade, true, near: net.NearFor(st, snap));
	}

	// ---- drawn lines: steer along the finger's trail, merge into a few constant-radius pieces, then join the end ring if any

	public static Plan Draw(TrackNet net, BuildStart st, List<Vector2> trail, TNode snap, ProfileMode mode)
	{
		var T = TrackGeo.T; float kmax = 1 / Rmin;
		float x = st.X, z = st.Z, h = st.H;
		if (!st.Fixed)
		{
			Vector2? far = null; foreach (var p in trail) if (new Vector2(p.X - st.X, p.Y - st.Z).Length() > 8) { far = p; break; }
			if (far == null) return null;
			h = MathF.Atan2(far.Value.Y - z, far.Value.X - x); st.H = h; st.Y = TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop;
		}
		float sx = x, sz = z, sh = h;
		const float step = 4; float Ld = Clamp(Rmin * 1.2f, 18, 50); int idx = 0; float len = 0;
		for (int i = 1; i < trail.Count; i++) len += trail[i].DistanceTo(trail[i - 1]);
		var raw = new List<float>(); var turnWin = new Queue<float>(); float turnSum = 0; int guard = (int)MathF.Ceiling(len / step) * 3 + 60;
		while (guard-- > 0)
		{
			while (idx < trail.Count - 1 && (new Vector2(trail[idx].X - x, trail[idx].Y - z).Length() < Ld || (trail[idx].X - x) * MathF.Cos(h) + (trail[idx].Y - z) * MathF.Sin(h) < 0)) idx++;
			var tg = trail[idx]; float dx = tg.X - x, dz = tg.Y - z, d = MathF.Sqrt(dx * dx + dz * dz);
			if (idx == trail.Count - 1 && (d < step || dx * MathF.Cos(h) + dz * MathF.Sin(h) < 0)) break;
			float a = TrackGeo.WrapPi(MathF.Atan2(dz, dx) - h), k = Clamp(2 * MathF.Sin(a) / Math.Max(d, 1), -kmax, kmax);
			var e = TrackGeo.Point(x, z, h, k, step); if (e.x < 12 || e.z < 12 || e.x > T.W - 12 || e.z > T.W - 12) break;
			raw.Add(k); x = e.x; z = e.z; h = e.h;
			turnWin.Enqueue(k * step); turnSum += k * step; if (turnWin.Count > 70) turnSum -= turnWin.Dequeue();
			if (Math.Abs(turnSum) > Mathf.Pi * 1.6f) break;   // no spirals
		}
		if (raw.Count < 2) return null;
		var ks = raw.Select((k, i) => (raw[Math.Max(0, i - 1)] + 2 * k + raw[Math.Min(raw.Count - 1, i + 1)]) / 4).ToList();
		var runs = new List<(float k, float L)>(); float tol = 0.22f * kmax;
		foreach (var k0 in ks)
		{
			float k = Math.Abs(k0) < 1f / 1600 ? 0 : k0;
			if (runs.Count > 0 && Math.Abs(k - runs[^1].k) < tol && runs[^1].L < 240) { var c = runs[^1]; runs[^1] = ((c.k * c.L + k * step) / (c.L + step), c.L + step); }
			else runs.Add((k, step));
		}
		var pieces = new List<Piece>(); { float px = sx, pz = sz, ph = sh;
			foreach (var r in runs)
			{
				float k = Math.Abs(r.k) < 1f / 1600 ? 0 : r.k; var p = new Piece { X0 = px, Z0 = pz, H0 = ph, K = k, L = r.L };
				// merging can drift the end a little: trim anything that leaves the world
				float L = p.L; for (float t = 2; t <= p.L; t += 2) { var q = TrackGeo.Point(p, t); if (q.x < 12 || q.z < 12 || q.x > T.W - 12 || q.z > T.W - 12) { L = t - 2; break; } }
				if (L > 0.5f) { p.L = L; pieces.Add(p); }
				if (L < r.L) break;
				var e = TrackGeo.Point(p, p.L); px = e.x; pz = e.z; ph = e.h;
			} }
		if (pieces.Count == 0) return null;
		// join an end ring: walk back along the line until an S-curve meets it at its heading
		if (snap != null)
		{
			bool Good(List<Piece> b, float ex, float ez)
			{
				if (b == null || b.Count == 0) return false;
				float d = MathF.Sqrt((snap.X - ex) * (snap.X - ex) + (snap.Z - ez) * (snap.Z - ez)), Lb = b.Sum(q => q.L);
				return b.All(q => Math.Abs(q.K) <= kmax * 1.02f && Math.Abs(q.K * q.L) < 2.4f) && Lb < d * 1.5f + 25;
			}
			List<Piece> ok = null; float total = pieces.Sum(p => p.L);
			for (float back = 0; back <= Math.Min(total - 4, 260) && ok == null; back += 4)
			{
				float rem = total - back; var cut = new List<Piece>();
				foreach (var p in pieces) { if (rem <= 0) break; float L = Math.Min(p.L, rem); cut.Add(new Piece { X0 = p.X0, Z0 = p.Z0, H0 = p.H0, K = p.K, L = L }); rem -= L; }
				var lp = cut[^1]; var e = TrackGeo.Point(lp, lp.L);
				var b = TrackGeo.Biarc(e.x, e.z, e.h, snap.X, snap.Z, snap.H + Mathf.Pi); if (Good(b, e.x, e.z)) ok = cut.Concat(b).ToList();
			}
			if (ok == null) { var b = TrackGeo.Biarc(sx, sz, sh, snap.X, snap.Z, snap.H + Mathf.Pi); if (Good(b, sx, sz)) ok = b; }
			if (ok != null) pieces = ok.Where(p => p.L > 0.4f).ToList(); else snap = null;
		}
		return Make(st, pieces, snap, mode, near: net.NearFor(st, snap));
	}
}
