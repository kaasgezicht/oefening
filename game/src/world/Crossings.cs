using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// where a village street crosses track at about its own height: one or more tracks side by side between one pair of barriers.
/// Its frame: u along the street from (X, Z) in direction D, v across it along N
public class Crossing
{
	public record struct Rail(Seg S, float T, float U, float Y, float Du, float Dv, float Lo, float Hi);   // off the middle of this track at (u, v): Du·(u − U) + Dv·v; its planks lie from Lo to Hi of that
	public Village V; public Way Way; public float X, Z, Half; public Vector2 D, N; public List<Rail> R = new();
	public float E0, E1;          // where the barriers stand, along u
	public bool Shut, Under; public float Since, Down, Eta = 1e9f;   // lamps and bell on; a train on it; for how long; the booms (0 up … 1 down); seconds until the first train
	public const float Edge = 2.9f, Over = 0.3f, Ramp = 7f, Wait = 2.5f, Fall = 3f;
	public Vector2 At(float u, float v) => new(X + D.X * u + N.X * v, Z + D.Y * u + N.Y * v);
	public (float u, float v) In(float x, float z) { float dx = x - X, dz = z - Z; return (dx * D.X + dz * D.Y, dx * N.X + dz * N.Y); }
	/// u where the planks of this track end (c: metres off its middle, in the direction of the street)
	public static float Uat(Rail r, float c, float v) => r.U + (c - r.Dv * v) / r.Du;
	/// the height of the road here: planks level with the rails, a slope down (or up) to the ground at both ends
	public float Top(float u, float v, float ground)
	{
		float a = Uat(R[0], R[0].Lo, v), b = Uat(R[^1], R[^1].Hi, v); const float d = -0.03f; float G(float k) => ground + 0.06f * Math.Min(1, (1 - k) * 8);   // (a hand above the street, and down to it at the foot)
		if (u < a) { float k = (a - u) / Ramp; return k >= 1 ? ground : Math.Max(G(k), Mathf.Lerp(R[0].Y + d, G(k), k * k * (3 - 2 * k))); }
		if (u > b) { float k = (u - b) / Ramp; return k >= 1 ? ground : Math.Max(G(k), Mathf.Lerp(R[^1].Y + d, G(k), k * k * (3 - 2 * k))); }
		for (int i = 0; i < R.Count; i++)
		{
			if (u <= Uat(R[i], R[i].Hi, v)) return R[i].Y + d; if (i + 1 == R.Count) break;
			float p = Uat(R[i], R[i].Hi, v), q = Uat(R[i + 1], R[i + 1].Lo, v); if (u < q) return Mathf.Lerp(R[i].Y, R[i + 1].Y, (u - p) / Math.Max(0.01f, q - p)) + d;
		}
		return R[^1].Y + d;
	}
}

// Level crossings (plan, G7). They come by themselves where a street and open track meet at about one height, and go with either; nothing is
// saved. The barriers fall for a train that will be there in a dozen seconds: not for one that stops at a station or a red signal before it.
public class Crossings
{
	public readonly List<Crossing> List = new(); public event Action Changed;
	public Func<float, float, float> Natural = TrackGeo.Ground0;   // the land before anything was dug
	public const float MaxStep = 1.6f, MinSin = 0.42f, Street = 1.3f, Warn = 12.5f;   // rail over or under the street; how slanting; a way at least this wide (half) is a street
	readonly TrackNet net; readonly Villages vil; readonly Trains trains; readonly Func<float, float, float> drawn;
	readonly Dictionary<Seg, (float L, float x, float h, List<Hit> hits)> cache = new(); readonly Dictionary<(int, int), List<Crossing>> cells = new(); const float C = 64; double look;
	record struct Hit(Village V, Way W, float S, Vector2 P, Vector2 D, Seg Sg, float T, float Y, float H);

	public Crossings(TrackNet n, Villages v, Trains t, Func<float, float, float> ground) { net = n; vil = v; trains = t; drawn = ground; }

	void Meet(List<Hit> o, Village v, Seg sg, float L, Func<float, (float x, float z, float h)> pt, Func<float, float> y, Func<float, bool> open)
	{
		int n = Math.Max(1, (int)MathF.Ceiling(L / 8)); var P = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { var q = pt(L * i / n); P[i] = new(q.x, q.z); }
		foreach (var w in v.Ways)
		{
			if (w.W < Street) continue; float s = 0;
			for (int k = 0; k + 1 < w.P.Count; k++)
			{
				var a = w.P[k]; var d = w.P[k + 1] - a; float len = d.Length(); if (len < 0.01f) continue; d /= len; var nn = new Vector2(-d.Y, d.X);
				for (int i = 0; i < n; i++)
				{
					float c0 = (P[i] - a).Dot(nn), c1 = (P[i + 1] - a).Dot(nn); if (c0 > 0 == c1 > 0) continue;
					float lo = L * i / n, hi = L * (i + 1) / n, t = lo; for (int j = 0; j < 8; j++) { t = lo + (hi - lo) * c0 / (c0 - c1); var m = pt(t); float c = (new Vector2(m.x, m.z) - a).Dot(nn); if (MathF.Abs(c) < 0.005f) break; if (c > 0 == c0 > 0) { lo = t; c0 = c; } else { hi = t; c1 = c; } }
					var q = pt(t); var p = new Vector2(q.x, q.z); float at = (p - a).Dot(d); if (at < 0 || at >= len || !open(t)) continue;
					if (MathF.Abs(MathF.Sin(q.h - MathF.Atan2(d.Y, d.X))) < MinSin || MathF.Abs(Natural(q.x, q.z) - (y(t) - TrackGeo.FormationDrop)) > MaxStep) continue;
					o.Add(new(v, w, s + at, p, d, sg, t, y(t), q.h));
				}
				s += len;
			}
		}
	}
	IEnumerable<Village> Along(float L, Func<float, (float x, float z, float h)> pt)
	{
		var o = new HashSet<Village>(); for (float t = 0; ; t += 60) { var q = pt(Math.Min(t, L)); foreach (var v in vil.VillagesNear(q.x, q.z, 60)) o.Add(v); if (t >= L) return o; }
	}

	/// streets a planned line would cross at their height
	public int Count(List<Piece> l)
	{
		var o = new List<Hit>(); foreach (var p in l) foreach (var v in Along(p.L, t => TrackGeo.Point(p, t))) Meet(o, v, null, p.L, t => TrackGeo.Point(p, t), t => TrackGeo.Y(p, t), t => TrackGeo.SpanAt(p.Spans, t) == null); return o.Count;
	}

	/// a village got streets, or lost them
	public void Forget(Village v)
	{
		if (v == null) cache.Clear(); else foreach (var s in cache.Keys.ToList()) { var q = TrackGeo.Point(s, s.L / 2); if (new Vector2(q.x - v.X, q.z - v.Z).Length() < v.R + 200 + s.L / 2) cache.Remove(s); }
		Sync();
	}

	public void Sync()
	{
		var segs = net.Segs.Where(s => !s.Pend).ToHashSet(); foreach (var s in cache.Keys.Where(s => !segs.Contains(s)).ToList()) cache.Remove(s);
		var hits = new List<Hit>();
		foreach (var s in segs)
		{
			if (!cache.TryGetValue(s, out var c) || c.L != s.L || c.x != s.X0 || c.h != s.H0) { c = (s.L, s.X0, s.H0, new()); foreach (var v in Along(s.L, t => TrackGeo.Point(s, t))) Meet(c.hits, v, s, s.L, t => TrackGeo.Point(s, t), t => TrackGeo.Y(s, t), t => TrackGeo.SpanAt(s.Spans, t) == null); cache[s] = c; }
			hits.AddRange(c.hits);
		}
		var old = List.ToList(); List.Clear(); cells.Clear();
		foreach (var g in hits.GroupBy(h => h.W))
		{
			var l = g.OrderBy(h => h.S).ToList();
			for (int i = 0, j; i < l.Count; i = j) { j = i + 1; while (j < l.Count && l[j].P.DistanceTo(l[j - 1].P) < 14) j++; Make(l.GetRange(i, j - i)); }
		}
		// two streets that meet at the track: the wider one has the barriers
		foreach (var x in List.OrderByDescending(q => q.Half).ToList()) if (List.Contains(x)) List.RemoveAll(y => y != x && new Vector2(x.X - y.X, x.Z - y.Z).Length() < x.Half + y.Half + 2.5f);
		foreach (var x in List)
		{
			if (old.Find(o => o.Way == x.Way && new Vector2(x.X - o.X, x.Z - o.Z).Length() < 6) is { } was) (x.Shut, x.Since, x.Down, x.Under) = (was.Shut, was.Since, was.Down, was.Under);
			int R(float a) => (int)MathF.Floor(a / C); for (int a = R(x.X - 30); a <= R(x.X + 30); a++) for (int b = R(x.Z - 30); b <= R(x.Z + 30); b++) { if (!cells.TryGetValue((a, b), out var cl)) cells[(a, b)] = cl = new(); cl.Add(x); }
		}
		look = 0; Changed?.Invoke();
	}

	void Make(List<Hit> l)
	{
		var a = l[0]; var d = l.Count > 1 && l[^1].P.DistanceTo(a.P) > 2 ? (l[^1].P - a.P).Normalized() : a.D; var m = (a.P + l[^1].P) / 2; var x = new Crossing { V = a.V, Way = a.W, X = m.X, Z = m.Y, Half = a.W.W, D = d, N = new(-d.Y, d.X) };
		foreach (var h in l)
		{
			var side = new Vector2(-MathF.Sin(h.H), MathF.Cos(h.H)); if (side.Dot(d) < 0) side = -side; float du = side.Dot(d); if (du < MinSin * 0.8f) continue; float u = (h.P - m).Dot(d);
			if (x.R.Count > 0 && u - x.R[^1].U < 1) continue;   // (points in the road: one track there)
			x.R.Add(new(h.Sg, h.T, u, h.Y, du, side.Dot(x.N), -Crossing.Edge, Crossing.Edge));
		}
		if (x.R.Count == 0) return;
		for (int i = 0; i + 1 < x.R.Count; i++) { var (p, q) = (x.R[i], x.R[i + 1]); float gap = (q.U - p.U) * Math.Min(p.Du, q.Du) / 2; if (gap < Crossing.Edge) { x.R[i] = p with { Hi = gap }; x.R[i + 1] = q with { Lo = -gap }; } }
		float w = x.Half + 1; x.E0 = Math.Min(Crossing.Uat(x.R[0], -Crossing.Edge, w), Crossing.Uat(x.R[0], -Crossing.Edge, -w)) - 0.9f; x.E1 = Math.Max(Crossing.Uat(x.R[^1], Crossing.Edge, w), Crossing.Uat(x.R[^1], Crossing.Edge, -w)) + 0.9f; List.Add(x);
	}

	static readonly List<Crossing> none = new();
	public List<Crossing> Near(float x, float z) => cells.Count > 0 && cells.TryGetValue(((int)MathF.Floor(x / C), (int)MathF.Floor(z / C)), out var l) ? l : none;
	/// the ground as people walk on it: over the planks
	public float Height(float x, float z)
	{
		float g = drawn(x, z); foreach (var c in Near(x, z)) { var (u, v) = c.In(x, z); if (MathF.Abs(v) < c.Half + Crossing.Over && u > c.E0 - 12 && u < c.E1 + 12) return c.Top(u, v, g); } return g;
	}
	/// does somebody going from here to there have to wait at a barrier? (h: 0..1, how far from it this one stands)
	public bool Stops(float x, float z, float tx, float tz, float h)
	{
		foreach (var c in Near(x, z))
		{
			if (!c.Shut && c.Down < 0.4f) continue; var (u, v) = c.In(x, z); var (a, b) = c.In(tx, tz); if (MathF.Abs(b) > c.Half + 2.5f && MathF.Abs(v) > c.Half + 2.5f) continue;
			foreach (float back in new[] { 0.6f, 0.6f + 1.8f * h }) if (u <= c.E0 - back && a > c.E0 - back || u >= c.E1 + back && a < c.E1 + back) return true;
		}
		return false;
	}
	/// between the barriers
	public static bool On(Crossing c, float x, float z) { var (u, v) = c.In(x, z); return MathF.Abs(v) < c.Half + 2.5f && u > c.E0 && u < c.E1; }

	public void Step(float dt)
	{
		if (List.Count == 0) return; look -= dt; if (look <= 0) { look = 0.5; Look(); }
		foreach (var c in List) { c.Since += dt; c.Down = Math.Clamp(c.Down + (c.Shut ? c.Since > Crossing.Wait || c.Under ? dt : 0 : -dt) / Crossing.Fall, 0, 1); }
	}

	void Look()
	{
		foreach (var c in List) { c.Eta = 1e9f; c.Under = false; }
		foreach (var tr in trains.List)
		{
			if (tr.Pose.Length == 0) continue; var h = tr.Pose[0].Origin; List<Trains.Stretch> way = null; float reach = 900 + tr.Length;
			foreach (var c in List)
			{
				if (MathF.Abs(c.X - h.X) > reach || MathF.Abs(c.Z - h.Z) > reach) continue;
				foreach (var r in c.R)
				{
					var p = c.At(r.U, 0); float skew = MathF.Abs(r.Dv / r.Du) * c.Half + c.Half + 1.5f; for (int i = 0; i < tr.Pose.Length; i++) { var o = tr.Pose[i].Origin; if (MathF.Abs(o.Y - r.Y) < 3 && new Vector2(o.X - p.X, o.Z - p.Y).Length() < (i < tr.Veh.Count ? tr.Veh[i].Len / 2 : 8) + skew) { c.Under = true; c.Eta = 0; } }
					if (c.Eta == 0) break; if (tr.Derailed != 0 || MathF.Abs(tr.V) < 0.1f && (tr.Arrived || tr.RedAt != null || !tr.Auto)) continue;
					way ??= trains.Ahead(tr, 900); float d = 0; foreach (var s in way) { if (s.S == r.S && (r.T - s.A) * s.Dir >= 0 && (s.B - r.T) * s.Dir >= 0) { d += MathF.Abs(r.T - s.A) - skew; if (tr.RedAt is { } red && d > red + 45) break; float v = MathF.Abs(tr.V); const float a = 0.45f; c.Eta = Math.Min(c.Eta, Math.Max(0, (-v + MathF.Sqrt(v * v + 2 * a * Math.Max(0, d))) / a)); break; } d += s.Len; }
				}
			}
		}
		foreach (var c in List) { bool on = c.Eta < (c.Shut ? Warn + 5 : Warn); if (on != c.Shut) { c.Shut = on; c.Since = 0; } }
	}
}

public partial class Trains
{
	/// its way for the next metres: to its stop, or as the points lie
	internal List<Stretch> Ahead(Train tr, float max)
	{
		var r = WayOf(tr, max); if (r.Count == 0 && MathF.Abs(tr.V) > 0.1f) { var p = Lead(tr); Walk(ref p, null, tr, r, max, true); } return r;
	}
}
