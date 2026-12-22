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
		public float[][] Y = new float[2][]; public bool[] Fixed = new bool[2];   // [0] along +, [1] along −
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
			float stop = Math.Min(end, reach); L.Fixed[s] = !open || loop || end > reach;
			foreach (var o in Stations)
			{
				if (o == but || but != null && (o.Id == but.Id || o.TwinOf == but.Id && but.Id != 0)) continue;
				foreach (var (q, d) in L.On) if (q.Id == o.Seg) { float od = d(o.T) * sg - PlatformHalf(o) - 4; if (d(o.T) * sg > 0 && od < stop) { stop = Math.Max(0, od); L.Fixed[s] = true; } }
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
	public string WhyNotLevel(Station st) => LevelPlan(st).why;

	/// puts new heights on the line. Pieces are replaced by changed copies (undo keeps the old ones); nodes follow
	void SetHeights(Line L, float[][] y)
	{
		var changed = new HashSet<int>();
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
			Segs[Segs.IndexOf(sg)] = c; changed.Add(c.A); changed.Add(c.B);
		}
		foreach (var nd in Nodes)
		{
			if (!changed.Contains(nd.Id)) continue; var s1 = Segs.Find(q => !q.Pend && (q.A == nd.Id || q.B == nd.Id)); if (s1 == null) continue;
			bool atA = s1.A == nd.Id; nd.Y = TrackGeo.Y(s1, atA ? 0 : s1.L); nd.G = atA ? -TrackGeo.Grade(s1, 0) : TrackGeo.Grade(s1, s1.L);
		}
	}

	/// the platform stretch (centre ± half + 4 m) is made level at the centre's height
	public bool LevelStation(Station st)
	{
		var (L, y, dev, why) = LevelPlan(st); if (y == null) { if (why != null) Log.Warn($"station {st.Name}: {why}"); return false; }
		SetHeights(L, y); Log.Info($"station {st.Name}: track levelled over {2 * (PlatformHalf(st) + 4):0} m (it was {dev:0.00} m off level), steepest beside it {Steepest(y) * 100:0.0} %");
		return true;
	}
}
