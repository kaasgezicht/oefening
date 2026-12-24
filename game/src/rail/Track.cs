using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The railway's track: the web version's js/track.js. Track is a graph of nodes (ends and joints: position, height, heading h
// in the x-z plane as cos h, sin h, grade g) and segments between them, each a circular arc or straight (start x0, z0, heading h0,
// curvature k, length L) with a vertical profile (Hermite y0/g0 → y1/g1, or sampled heights prof every few metres) and spans
// where it runs on a bridge or in a tunnel.
public class TNode { public int Id; public float X, Z, Y, H, G; public int Sw; }   // Sw: the branch a junction's points are set to (0, 1)

public class Signal { public int Id, Seg; public float T; public Signal Clone() => (Signal)MemberwiseClone(); }

public class Span { public float T0, T1; public char Type; public int Style; }   // 'b' bridge (Style: bridge type), 't' tunnel

public class Seg
{
	public int Id, A, B;
	public float X0, Z0, H0, K, L, Y0, Y1, G0, G1;
	public float[] Prof;          // heights along the piece (every ≤4 m), or null: the Hermite curve
	public List<Span> Spans;      // bridges and tunnels, by distance along the piece
	public bool Pend;             // planned, not yet confirmed
	public float Wear;            // track wear 0..1 (when wear is on)
	public int N;                 // (work: profile sample count)
}

/// a station: its centre on a piece of track (Seg, T), the building's side (+1: left of the piece's direction), platform length
/// a station; Town: the grand station (clock tower, island platform across the line, footbridge); Twin: its second track's platform
/// (a station without a building, TwinOf the grand one)
public class Station
{
	public int Id, Seg; public float T; public string Name = ""; public int Side = 1; public float Len = 44; public bool Town; public int Twin, TwinOf;
	public Station Clone() => (Station)MemberwiseClone();
}

/// a piece of a planned route before it becomes track
public class Piece { public float X0, Z0, H0, K, L, Y0, Y1, G0, G1; public float[] Prof; public List<Span> Spans; public int N; }

public static class RailSettings
{
	// the limits for new track, kept per game (SaveData). New games: like a real railway; games saved before the limits: as in the web game
	public const float NewRadius = 150, NewGrade = 0.04f, OldRadius = 20, OldGrade = 1f;
	public static float MinRadius = NewRadius, MaxGrade = NewGrade;
	public static void SetLimits(float radius, float grade) { MinRadius = Math.Clamp(radius, 20, 1000); MaxGrade = Math.Clamp(grade, 0.005f, 1); }
	public static string LimitText => FormattableString.Invariant($"{MaxGrade * 100:0.#} % and {MinRadius:0} m curves");
	public static float BuildGrade = 0.05f, CurveRadius = 160, BridgeMin = 5, TunnelMin = 8;
	public static bool Bridges = true, Tunnels = true;
	public static int BridgeType = 0;
	public static bool FollowProfile = true;
}

public static class TrackGeo
{
	public const float Gauge = 1.435f, FormationDrop = 0.72f, TunR = 3.3f, TunCy = 1.7f, TunPortal = TunCy + TunR + 3.5f;
	public static Terrain T;   // ground0/waterAt0 read the ground as generated (H0), before the earthworks

	public static float WrapPi(float a) { a = (a + Mathf.Pi) % Mathf.Tau; if (a < 0) a += Mathf.Tau; return a - Mathf.Pi; }
	static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
	static float Smooth(float a, float b, float x) { float t = Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

	public static float Ground0(float x, float z) => T.G.Sample0(x, z);
	public static (float surface, float presence) Water0(float x, float z) => T.SampleWater(x, z);

	/// position (x, z) and heading at distance t along a piece
	public static (float x, float z, float h) Point(float x0, float z0, float h0, float k, float t)
	{
		float th = h0 + k * t;
		if (MathF.Abs(k) < 1e-7f) return (x0 + MathF.Cos(h0) * t, z0 + MathF.Sin(h0) * t, th);
		return (x0 + (MathF.Sin(th) - MathF.Sin(h0)) / k, z0 - (MathF.Cos(th) - MathF.Cos(h0)) / k, th);
	}
	public static (float x, float z, float h) Point(Seg s, float t) => Point(s.X0, s.Z0, s.H0, s.K, t);
	public static (float x, float z, float h) Point(Piece s, float t) => Point(s.X0, s.Z0, s.H0, s.K, t);

	public static float Y(float[] prof, float y0, float y1, float g0, float g1, float L, float t)
	{
		t = Clamp(t, 0, L);
		if (prof != null) { int n = prof.Length - 1; float f = t / L * n; int i = Math.Min(n - 1, (int)f); float u = f - i; return prof[i] * (1 - u) + prof[i + 1] * u; }
		float uu = t / L, u2 = uu * uu, u3 = u2 * uu;
		return (2 * u3 - 3 * u2 + 1) * y0 + (u3 - 2 * u2 + uu) * L * g0 + (-2 * u3 + 3 * u2) * y1 + (u3 - u2) * L * g1;
	}
	public static float Y(Seg s, float t) => Y(s.Prof, s.Y0, s.Y1, s.G0, s.G1, s.L, t);
	public static float Y(Piece s, float t) => Y(s.Prof, s.Y0, s.Y1, s.G0, s.G1, s.L, t);
	public static float Grade(Seg s, float t) { float e = Math.Min(1, s.L * 0.25f), a = Math.Max(0, t - e), b = Math.Min(s.L, t + e); return (Y(s, b) - Y(s, a)) / (b - a); }
	public static float Grade(Piece s, float t) { float e = Math.Min(1, s.L * 0.25f), a = Math.Max(0, t - e), b = Math.Min(s.L, t + e); return (Y(s, b) - Y(s, a)) / (b - a); }

	public static Span SpanAt(List<Span> spans, float t) { if (spans == null) return null; foreach (var sp in spans) if (t >= sp.T0 && t <= sp.T1) return sp; return null; }

	/// distance along the piece of the point nearest (x, z), and how far (x, z) is from the line
	public static (float t, float d) Nearest(Seg s, float x, float z)
	{
		if (MathF.Abs(s.K) < 1e-7f) { float c = MathF.Cos(s.H0), sn = MathF.Sin(s.H0), dx = x - s.X0, dz = z - s.Z0; return (dx * c + dz * sn, MathF.Abs(-dx * sn + dz * c)); }
		float r = 1 / s.K, cx = s.X0 - MathF.Sin(s.H0) * r, cz = s.Z0 + MathF.Cos(s.H0) * r, b = MathF.Atan2(z - cz, x - cx);
		float th = b + (s.K > 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2), dth = WrapPi(th - s.H0);
		if (s.K > 0) { if (dth < -0.3f) dth += Mathf.Tau; } else { if (dth > 0.3f) dth -= Mathf.Tau; }
		return (dth / s.K, MathF.Abs(MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) - MathF.Abs(r)));
	}

	/// the arc leaving (x0, z0) at heading h0 that passes through (x1, z1)
	public static (float k, float L)? ArcThrough(float x0, float z0, float h0, float x1, float z1)
	{
		float dx = x1 - x0, dz = z1 - z0, c = MathF.Sqrt(dx * dx + dz * dz); if (c < 0.5f) return null;
		float phi = WrapPi(MathF.Atan2(dz, dx) - h0); if (MathF.Abs(phi) > 2.5f) return null; if (MathF.Abs(phi) < 1e-5f) return (0, c);
		return (2 * MathF.Sin(phi) / c, c * phi / MathF.Sin(phi));
	}

	/// two arcs joining (x1, z1, h1) to (x2, z2, h2) smoothly
	public static List<Piece> Biarc(float x1, float z1, float h1, float x2, float z2, float h2)
	{
		float t1x = MathF.Cos(h1), t1z = MathF.Sin(h1), t2x = MathF.Cos(h2), t2z = MathF.Sin(h2), vx = x2 - x1, vz = z2 - z1;
		float vt = vx * (t1x + t2x) + vz * (t1z + t2z), vv = vx * vx + vz * vz, den = 2 * (1 - (t1x * t2x + t1z * t2z)), d;
		if (den < 1e-6f) { float vt2 = vx * t2x + vz * t2z; if (MathF.Abs(vt2) < 1e-6f) return null; d = vv / (4 * vt2); }
		else d = (-vt + MathF.Sqrt(vt * vt + den * vv)) / den;
		if (!(d > 0)) return null;
		float pmx = (x1 + x2 + d * (t1x - t2x)) / 2, pmz = (z1 + z2 + d * (t1z - t2z)) / 2;
		var a1 = ArcThrough(x1, z1, h1, pmx, pmz); if (a1 == null) return null; float hm = h1 + a1.Value.k * a1.Value.L;
		var a2 = ArcThrough(pmx, pmz, hm, x2, z2); if (a2 == null) return null;
		if (MathF.Abs(WrapPi(hm + a2.Value.k * a2.Value.L - h2)) > 0.05f) return null;
		return new List<Piece> { new() { X0 = x1, Z0 = z1, H0 = h1, K = a1.Value.k, L = a1.Value.L }, new() { X0 = pmx, Z0 = pmz, H0 = hm, K = a2.Value.k, L = a2.Value.L } }.Where(p => p.L > 0.3f).ToList();
	}

	/// a curve of a fixed radius, then a straight to the target (like sectional model track)
	public static List<Piece> CurveStraight(float x0, float z0, float h0, float bx, float bz, float Rr)
	{
		float side = MathF.Sign(MathF.Cos(h0) * (bz - z0) - MathF.Sin(h0) * (bx - x0)); if (side == 0) side = 1;
		float cx = x0 - MathF.Sin(h0) * Rr * side, cz = z0 + MathF.Cos(h0) * Rr * side;
		float d = MathF.Sqrt((bx - cx) * (bx - cx) + (bz - cz) * (bz - cz)); if (d < Rr * 1.02f) return null;
		float beta = MathF.Atan2(bz - cz, bx - cx), al = MathF.Acos(Rr / d);
		float tht = side > 0 ? beta - al : beta + al, th0 = MathF.Atan2(z0 - cz, x0 - cx), sw = WrapPi(tht - th0);
		if (side > 0 && sw < -1e-4f) sw += Mathf.Tau; if (side < 0 && sw > 1e-4f) sw -= Mathf.Tau; if (MathF.Abs(sw) > 2.6f) return null;
		var arc = new Piece { X0 = x0, Z0 = z0, H0 = h0, K = side / Rr, L = MathF.Abs(sw) * Rr };
		var e = Point(arc, arc.L); float Ls = MathF.Sqrt((bx - e.x) * (bx - e.x) + (bz - e.z) * (bz - e.z));
		var o = new List<Piece>(); if (arc.L > 0.5f) o.Add(arc); if (Ls > 0.5f) o.Add(new Piece { X0 = e.x, Z0 = e.z, H0 = e.h, K = 0, L = Ls });
		return o.Count > 0 ? o : null;
	}

	/// heights that follow the ground, smoothed, within the grade limit gmax, from y0 to y1 (y1 null: free end); gIn eases the start
	/// into a given grade. Returns false when the ends cannot be joined within the limit.
	public static bool ProfileFollow(List<Piece> pieces, float y0, float? y1, float gmax, float? gIn, Func<float, float> target = null, int win = 5, int its = 3)
	{
		var g = new List<float>(); var ds = new List<float>(); float acc = 0;
		for (int pi = 0; pi < pieces.Count; pi++)
		{
			var p = pieces[pi]; int n = Math.Max(2, (int)MathF.Ceiling(p.L / 4)); p.N = n;
			for (int k = pi > 0 ? 1 : 0; k <= n; k++)
			{
				var q = Point(p, p.L * k / n);
				float gg = target != null ? target(acc + p.L * k / n) : Ground0(q.x, q.z) + FormationDrop;
				var w = Water0(q.x, q.z); if (w.presence > 0) gg = Math.Max(gg, w.surface + 3);
				g.Add(gg); ds.Add(p.L / n);
			}
			acc += p.L;
		}
		int N = g.Count; var y = g.ToArray();
		for (int it = 0; it < its; it++)
		{
			var z = (float[])y.Clone();
			for (int i = 0; i < N; i++) { int r = Math.Min(win, Math.Min(i, N - 1 - i)); float s = 0; int c = 0; for (int j = i - r; j <= i + r; j++) { s += z[j]; c++; } y[i] = s / c; }
		}
		void Fwd() { y[0] = y0; for (int i = 1; i < N; i++) { float m = gmax * ds[i]; y[i] = Clamp(y[i], y[i - 1] - m, y[i - 1] + m); } }
		void Bwd() { y[N - 1] = y1.Value; for (int i = N - 2; i >= 0; i--) { float m = gmax * ds[i + 1]; y[i] = Clamp(y[i], y[i + 1] - m, y[i + 1] + m); } }
		Fwd(); if (y1 != null) { Bwd(); Fwd(); if (MathF.Abs(y[N - 1] - y1.Value) > 0.05f) return false; }
		for (int it = 0; it < 4; it++) { var z = (float[])y.Clone(); for (int i = 1; i < N - 1; i++) y[i] = (z[i - 1] + 2 * z[i] + z[i + 1]) / 4; }
		if (gIn != null)
		{
			float a2 = 0;
			for (int i = 1; i < N; i++) { a2 += ds[i]; float w = Smooth(0, 24, a2); y[i] = Mathf.Lerp(y0 + Clamp(gIn.Value, -gmax, gmax) * a2, y[i], w); }
		}
		int o = 0;
		foreach (var p in pieces)
		{
			p.Prof = new float[p.N + 1]; for (int k = 0; k <= p.N; k++) p.Prof[k] = y[o + k];
			o += p.N; p.Y0 = p.Prof[0]; p.Y1 = p.Prof[p.N]; p.G0 = p.G1 = 0;
		}
		return true;
	}

	/// an even grade from y0 to y1 (gIn/gEnd: the grades at the ends, to join neighbouring track smoothly)
	public static void ProfileGrade(List<Piece> pieces, float y0, float y1, float? gIn, float? gEnd)
	{
		float Lt = pieces.Sum(p => p.L), avg = (y1 - y0) / Lt, acc = 0;
		for (int i = 0; i < pieces.Count; i++)
		{
			var p = pieces[i]; p.Y0 = y0 + avg * acc; acc += p.L; p.Y1 = y0 + avg * acc;
			p.G0 = i == 0 && gIn != null ? gIn.Value : avg; p.G1 = i == pieces.Count - 1 && gEnd != null ? gEnd.Value : avg; p.Prof = null;
		}
	}

	/// keeps a finished profile within the grade limit: easing into a grade (from down to up) can overshoot it. y1: the height the end must keep
	public static void LimitGrade(List<Piece> pieces, float y0, float? y1, float gmax)
	{
		float steep = 0; foreach (var p in pieces) for (float t = 0; t <= p.L; t += 2) steep = Math.Max(steep, Math.Abs(Grade(p, t)));
		if (steep <= gmax * 1.005f) return;
		var y = new List<float> { y0 }; var ds = new List<float> { 0 };
		foreach (var p in pieces)
		{
			p.N = p.Prof != null ? p.Prof.Length - 1 : Math.Max(2, (int)MathF.Ceiling(p.L / 4));
			for (int k = 1; k <= p.N; k++) { y.Add(Y(p, p.L * k / p.N)); ds.Add(p.L / p.N); }
		}
		int N = y.Count;
		for (int i = 1; i < N; i++) y[i] = Clamp(y[i], y[i - 1] - gmax * ds[i], y[i - 1] + gmax * ds[i]);
		if (y1 != null) { y[N - 1] = y1.Value; for (int i = N - 2; i > 0; i--) y[i] = Clamp(y[i], y[i + 1] - gmax * ds[i + 1], y[i + 1] + gmax * ds[i + 1]); }
		int o = 0;
		foreach (var p in pieces)
		{
			p.Prof = new float[p.N + 1]; for (int k = 0; k <= p.N; k++) p.Prof[k] = y[o + k];
			o += p.N; p.Y0 = p.Prof[0]; p.Y1 = p.Prof[p.N]; p.G0 = p.G1 = 0;
		}
	}

	public class Stats { public float Bridge, Tunnel, MaxCut, MaxFill, Deep; }   // Deep: the deepest water a bridge stands in

	/// decides which stretches become bridges (high over the ground, or over water) and tunnels (deep under it)
	public static Stats Classify(List<Piece> pieces)
	{
		var st = new Stats();
		// how long a tunnel is with what the pieces before and after it add (at the ends of the plan the line there may go on in it: long enough)
		float Whole(Piece p, float t0, float t1)
		{
			float L = t1 - t0, lim = -Math.Min(6.5f, RailSettings.TunnelMin * 0.75f); int at = pieces.IndexOf(p);
			foreach (int way in new[] { -1, 1 })
			{
				if (way < 0 ? t0 > 0.01f : t1 < p.L - 0.01f) continue; int i = at + way; bool go = true;
				for (; go && L < 40; i += way) { if (i < 0 || i >= pieces.Count) return 1e9f; var q = pieces[i]; for (float d = 1; d <= q.L; d += 2) { float t = way > 0 ? d : q.L - d; var w = Point(q, t); if (Y(q, t) - FormationDrop - Ground0(w.x, w.z) >= lim) { go = false; break; } L += 2; } }
			}
			return L;
		}
		foreach (var p in pieces)
		{
			int n = Math.Max(2, (int)MathF.Ceiling(p.L / 2)); var f = new float[n + 1]; var wet = new bool[n + 1];
			for (int k = 0; k <= n; k++)
			{
				float t = p.L * k / n; var q = Point(p, t); float gg = Ground0(q.x, q.z); var w = Water0(q.x, q.z);
				f[k] = Y(p, t) - FormationDrop - gg; wet[k] = w.presence > 0 && w.surface > gg - 0.2f && (!RailSettings.Tunnels || f[k] > -RailSettings.TunnelMin);   // (deep under a lake or the sea it is a tunnel, no bridge)
				if (wet[k]) st.Deep = Math.Max(st.Deep, w.surface - gg);
			}
			var spans = new List<Span>();
			void Run(Func<int, bool> want, Func<int, bool> ext, char type, float minL, float alone = 0)
			{
				int k = 0;
				while (k <= n)
				{
					if (!want(k)) { k++; continue; }
					int a = k, b = k; while (b < n && want(b + 1)) b++;
					while (a > 0 && ext(a - 1)) a--; while (b < n && ext(b + 1)) b++;
					float t0 = p.L * a / n, t1 = p.L * b / n;
					if (t1 - t0 >= minL && (alone <= 0 || Whole(p, t0, t1) >= alone)) spans.Add(new Span { T0 = t0, T1 = t1, Type = type, Style = type == 'b' ? RailSettings.BridgeType : 0 });
					k = b + 1;
				}
			}
			if (RailSettings.Bridges) Run(k => f[k] > RailSettings.BridgeMin || wet[k], k => f[k] > 2.2f || wet[k], 'b', 6);
			if (RailSettings.Tunnels) Run(k => f[k] < -RailSettings.TunnelMin, k => f[k] < -Math.Min(6.5f, RailSettings.TunnelMin * 0.75f), 't', 10, 18);   // (a hill of less than a coach is dug through; a stretch at the end of a piece may go on in the next)
			spans.Sort((a, b) => a.T0.CompareTo(b.T0)); p.Spans = spans.Count > 0 ? spans : null;
			for (int k = 0; k <= n; k++) { if (SpanAt(p.Spans, p.L * k / n) != null) continue; st.MaxCut = Math.Max(st.MaxCut, -f[k]); st.MaxFill = Math.Max(st.MaxFill, f[k]); }
			foreach (var s in spans) if (s.Type == 'b') st.Bridge += s.T1 - s.T0; else st.Tunnel += s.T1 - s.T0;
		}
		return st;
	}
}
