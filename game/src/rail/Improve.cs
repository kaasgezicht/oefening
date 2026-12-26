using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Improving a line that is there (plan step G4): where a train loses the most time on the way it goes round or slows for curves, and what another
// way between the same two points would win. A stretch lies between two junctions (or ends) and holds no station: only that can be replaced as it is.
public static class Improve
{
	/// a run of track without junctions: its pieces in order (Fwd: from A to B) and where each begins
	public class Run
	{
		public readonly List<(Seg s, bool fwd, float at)> L = new(); public float Len;
		public void Add(Seg s, bool fwd) { L.Add((s, fwd, Len)); Len += s.L; }
		public (Seg s, float t) At(float d) { for (int i = L.Count - 1; ; i--) if (i == 0 || L[i].at <= d) { var (s, f, a) = L[i]; float t = Math.Clamp(d - a, 0, s.L); return (s, f ? t : s.L - t); } }
		public float? Of(Seg s, float t) { foreach (var (q, f, a) in L) if (q == s) return a + (f ? t : s.L - t); return null; }
	}
	/// a stretch worth another line: from A to B along Run, the seconds a straight one would win at most
	public record Slow(Run Run, float A, float B, float Win, Vector3 Mid);

	public const float Step = 20, Longest = 1600, Least = 4; const float Pull = 0.25f, Dec = 0.5f;

	public static Run RunOf(TrackNet net, Seg s)
	{
		// back to where it begins, then forward
		Seg q = s; int from = s.A; for (int g = 0; g < 4000; g++) { if (Other(net, q, from) is not { } p || p == s) break; q = p; from = p.B == from ? p.A : p.B; }
		var r = new Run(); var first = q; int node = from; for (int g = 0; g < 4000; g++) { bool f = q.A == node; r.Add(q, f); node = f ? q.B : q.A; if (Other(net, q, node) is not { } n || n == first) break; q = n; } return r;
	}
	/// the one piece that goes on at this node; none at a junction or an end
	static Seg Other(TrackNet net, Seg s, int node) { Seg r = null; foreach (var q in net.Segs) if (q != s && (q.A == node || q.B == node)) { if (r != null) return null; r = q; } return r; }

	/// seconds over a line whose speed is held down by its curves: k per step of ds metres, coming in and going out at full speed v
	public static float Time(IReadOnlyList<float> k, float ds, float v)
	{
		int n = k.Count; var c = new float[n]; for (int i = 0; i < n; i++) c[i] = MathF.Min(v, Trains.CurveSpeed(k[i]));
		for (int i = 1; i < n; i++) c[i] = MathF.Min(c[i], MathF.Sqrt(c[i - 1] * c[i - 1] + 2 * Pull * ds)); for (int i = n - 2; i >= 0; i--) c[i] = MathF.Min(c[i], MathF.Sqrt(c[i + 1] * c[i + 1] + 2 * Dec * ds));
		float t = 0; foreach (float q in c) t += ds / MathF.Max(1, q); return t;
	}
	public static float Time(Run r, float a, float b, float v) { int n = Math.Max(1, (int)MathF.Ceiling((b - a) / 10)); float ds = (b - a) / n; var k = new float[n]; for (int i = 0; i < n; i++) k[i] = r.At(a + (i + 0.5f) * ds).s.K; return Time(k, ds, v); }
	public static float Time(List<Piece> l, float v) { var k = new List<float>(); float len = l.Sum(p => p.L); int n = Math.Max(1, (int)MathF.Ceiling(len / 10)); float ds = len / n, at = 0; int j = 0; for (int i = 0; i < n; i++) { float d = (i + 0.5f) * ds; while (j < l.Count - 1 && at + l[j].L < d) at += l[j++].L; k.Add(l[j].K); } return Time(k, ds, v); }

	/// the old way between two points of one run (null: they lie on different ones)
	public static (Run run, float a, float b)? Between(TrackNet net, Seg s1, float t1, Seg s2, float t2)
	{
		if (!net.Segs.Contains(s1) || !net.Segs.Contains(s2)) return null; var r = RunOf(net, s1); if (r.Of(s1, t1) is not { } a || r.Of(s2, t2) is not { } b || MathF.Abs(a - b) < 1) return null; return (r, MathF.Min(a, b), MathF.Max(a, b));
	}

	/// the stretches where a train at v m/s loses the most, best first, none over another
	public static List<Slow> Find(TrackNet net, float v, int most = 3)
	{
		var all = new List<Slow>(); var seen = new HashSet<Seg>(); var ways = new List<(Run r, int a, int b, float t)>();
		foreach (var s0 in net.Segs)
		{
			if (s0.Pend || seen.Contains(s0)) continue; var r = RunOf(net, s0); foreach (var q in r.L) seen.Add(q.s); { var (f, l) = (r.L[0], r.L[^1]); int a = f.fwd ? f.s.A : f.s.B, b = l.fwd ? l.s.B : l.s.A; ways.Add((r, Math.Min(a, b), Math.Max(a, b), Time(r, 0, r.Len, v))); } int n = (int)(r.Len / Step); if (n < 5) continue;
			var x = new float[n]; var z = new float[n]; var h = new float[n]; var y = new float[n]; var T = new float[n + 1]; var shut = new int[n + 1]; var k = new float[n];
			for (int i = 0; i < n; i++)
			{
				float d = (i + 0.5f) * Step; var (s, t) = r.At(d); var p = TrackGeo.Point(s, t); x[i] = p.x; z[i] = p.z; h[i] = p.h + (r.L.First(q => q.s == s).fwd ? 0 : Mathf.Pi); y[i] = TrackGeo.Y(s, t); k[i] = s.K;
				bool st = net.Stations.Any(o => o.Seg == s.Id && MathF.Abs(o.T - t) < o.Len / 2 + 15) || TrackNet.JoinAt(s, t) == null; shut[i + 1] = shut[i] + (net.Stations.Any(o => o.Seg == s.Id && MathF.Abs(o.T - t) < o.Len / 2 + 15) ? 1 : 0);
			}
			var c = new float[n]; for (int i = 0; i < n; i++) c[i] = MathF.Min(v, Trains.CurveSpeed(k[i])); for (int i = 1; i < n; i++) c[i] = MathF.Min(c[i], MathF.Sqrt(c[i - 1] * c[i - 1] + 2 * Pull * Step)); for (int i = n - 2; i >= 0; i--) c[i] = MathF.Min(c[i], MathF.Sqrt(c[i + 1] * c[i + 1] + 2 * Dec * Step)); for (int i = 0; i < n; i++) T[i + 1] = T[i] + Step / MathF.Max(1, c[i]);
			for (int i = 0; i < n; i++)
			{
				float best = 0; int bj = -1;
				for (int j = i + 4; j < n && (j - i) * Step <= Longest; j++)
				{
					if (shut[j + 1] != shut[i]) break; float dx = x[j] - x[i], dz = z[j] - z[i], d = MathF.Sqrt(dx * dx + dz * dz); if (d < 80) continue; float a = MathF.Atan2(dz, dx); if (MathF.Abs(TrackGeo.WrapPi(h[i] - a)) > 1.1f || MathF.Abs(TrackGeo.WrapPi(h[j] - a)) > 1.1f) continue;
					float win = (T[j] + T[j + 1] - T[i] - T[i + 1]) / 2 - (d * 1.03f) / v, w = win - d * 0.008f - (j - i) * Step * 0.004f; if (win >= Least && w > best) { best = w; bj = j; }
				}
				if (bj < 0) continue; float A = (i + 0.5f) * Step, B = (bj + 0.5f) * Step; int m = (i + bj) / 2; all.Add(new Slow(r, A, B, best + MathF.Sqrt((x[bj] - x[i]) * (x[bj] - x[i]) + (z[bj] - z[i]) * (z[bj] - z[i])) * 0.008f + (B - A) * 0.004f, new Vector3(x[m], y[m], z[m])));
			}
		}
		// a quicker one lies beside it already, between the same two junctions
		foreach (var w in ways) if (ways.Any(o => o.r != w.r && o.a == w.a && o.b == w.b && o.t < w.t - 3)) all.RemoveAll(q => q.Run == w.r);
		var r0 = new List<Slow>(); foreach (var q in all.OrderByDescending(q => q.Win - (q.B - q.A) * 0.006f)) { if (r0.Any(o => o.Run == q.Run && o.A < q.B && q.A < o.B)) continue; r0.Add(q); if (r0.Count == most) break; } return r0;
	}
}
