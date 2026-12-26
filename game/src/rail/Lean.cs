using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// How far the track leans into a curve (docs/railway-style.md, B2): the outer rail lies higher, as it does on a real railway. It grows gradually over the 24 m round the place where a curve
// starts. In switches and beside platforms the track lies flat. Only for the eye: the line itself, its rules and the speeds know nothing of it
public partial class TrackNet
{
	public const float LeanMost = 0.09f, LeanOver = 24, RailHalf = 0.75f;   // radians, for curves of 150 m and tighter; metres; from the middle to a rail
	const float LeanStep = 2, FlatSwitch = 28, FlatEnd = 24;   // so far from a switch it is still flat (the long timbers), and over this length it gets its lean back
	Dictionary<int, float[]> leans; int leanVer = -1;
	static float LeanOf(float k) => Math.Clamp(k * RailSettings.NewRadius, -1, 1) * LeanMost;

	/// the lean of every piece, a value for each 2 m or so. Made anew when the track has changed, never changed after that (views read it on worker threads)
	public Dictionary<int, float[]> Leans { get { if (leanVer != ver || leans == null) { var d = new Dictionary<int, float[]>(); foreach (var s in Segs) if (!s.Pend && LeanLine(s) is { } a) d[s.Id] = a; leans = d; leanVer = ver; } return leans; } }

	/// the lean at t metres along a piece, seen along the piece: more than 0 = the right side lies lower
	public static float LeanAt(float[] a, float L, float t) { if (a == null) return 0; float u = Math.Clamp(t / L, 0, 1) * (a.Length - 1); int i = Math.Min((int)u, a.Length - 2); return a[i] + (a[i + 1] - a[i]) * (u - i); }
	public float LeanAt(Seg s, float t) => LeanAt(Leans.GetValueOrDefault(s.Id), s.L, t);
	/// how much higher a point of the track lies because of the lean (the inner rail stays where it is), la metres to the right of its middle
	public static float LeanUp(float lean, float la) => (MathF.Abs(lean) * RailHalf - la * lean);

	float[] LeanLine(Seg s)
	{
		const float far = LeanOver / 2 + FlatSwitch + FlatEnd; var runs = new List<(float a, float b, float v)> { (0, s.L, LeanOf(s.K)) }; var flat = new List<(float at, float r)>();
		void Platforms(Seg q, Func<float, float> d) { foreach (var x in DiamondsOn(q.Id)) flat.Add((d(x.T(q)), x.R)); foreach (var o in Stations) if (o.Seg == q.Id) flat.Add((d(o.T), PlatformHalf(o) + 4)); }
		Platforms(s, t => t);
		for (int e = 0; e < 2; e++)
		{
			float end = 0; int node = e == 0 ? s.A : s.B; var from = s; var seen = new HashSet<Seg> { s };
			while (true)
			{
				float D(float d) => e == 0 ? -d : s.L + d; var nx = LinkedAt(node, from); if (nx.Count > 1 || Junction(node) != null) { flat.Add((D(end), FlatSwitch)); runs.Add(e == 0 ? (-1e4f, D(end), 0) : (D(end), 1e4f, 0)); break; }
				if (nx.Count == 0) { var last = e == 0 ? runs.OrderBy(q => q.a).First() : runs.OrderBy(q => q.a).Last(); runs.Add(e == 0 ? (-1e4f, D(end), last.v) : (D(end), 1e4f, last.v)); break; }
				var n = nx[0]; if (!seen.Add(n)) break; bool fwd = n.A == node; float d0 = end; bool same = fwd == (e == 1);   // same: it runs the way s does
				runs.Add(e == 0 ? (D(d0 + n.L), D(d0), LeanOf(n.K) * (same ? 1 : -1)) : (D(d0), D(d0 + n.L), LeanOf(n.K) * (same ? 1 : -1))); Platforms(n, t => D(d0 + (fwd ? t : n.L - t)));
				end += n.L; node = fwd ? n.B : n.A; from = n; if (end > far) break;
			}
		}
		if (runs.All(r => r.v == 0)) return null;
		int m = Math.Max(1, (int)MathF.Ceiling(s.L / LeanStep)); var o = new float[m + 1]; bool any = false;
		for (int i = 0; i <= m; i++)
		{
			float t = s.L * i / m, a = t - LeanOver / 2, b = t + LeanOver / 2, sum = 0; foreach (var r in runs) sum += Math.Max(0, Math.Min(b, r.b) - Math.Max(a, r.a)) * r.v; sum /= LeanOver;
			foreach (var f in flat) { float u = Math.Clamp((MathF.Abs(t - f.at) - f.r) / FlatEnd, 0, 1); sum *= u * u * (3 - 2 * u); }
			o[i] = sum; any |= MathF.Abs(sum) > 1e-4f;
		}
		return any ? o : null;
	}
}
