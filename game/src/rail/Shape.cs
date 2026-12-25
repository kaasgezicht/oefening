using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The shape of a line over its joints (plan, RW2c): heights without sharp crests, dips or jumps in the grade, and bridges and tunnels chosen for the line as a whole
// (the new pieces with the track they go on from), not piece by piece.
public static partial class TrackGeo
{
	/// how much the grade may change per metre: 1.9 % in 4 m, more where the game allows steeper lines
	public static float Bend(float gmax) => Math.Max(0.0048f, gmax * 0.08f);

	/// makes heights (ds[i]: from sample i−1 to i) bend no faster than that and climb no steeper than gmax, as close to what they were as that allows. gIn, gEnd: the grade
	/// of the track at the start and the end; y1: the end must keep that height. False (heights as they were): there is no room for it
	public static bool Ease(float[] y, IList<float> ds, float? gIn, float? gEnd, float? y1, float gmax)
	{
		// softly where there is room for that: a grade that starts gently (docs/railway-style.md, B4), as long as the line stays about as close to the heights asked for
		var soft = (float[])y.Clone(); bool gentle = EaseBy(soft, ds, gIn, gEnd, y1, gmax, Bend(gmax) * SoftBend); var was = gentle ? (float[])y.Clone() : null; if (!EaseBy(y, ds, gIn, gEnd, y1, gmax, Bend(gmax))) return false;
		if (gentle) { float a = 0, b = 0; for (int i = 0; i < y.Length; i++) { a = Math.Max(a, MathF.Abs(soft[i] - was[i])); b = Math.Max(b, MathF.Abs(y[i] - was[i])); } if (a <= b + 0.6f) Array.Copy(soft, y, y.Length); }
		return true;
	}
	/// the part of the hardest bend that new lines keep to where they can: 1.25 % in 4 m
	public const float SoftBend = 0.62f;
	static bool EaseBy(float[] y, IList<float> ds, float? gIn, float? gEnd, float? y1, float gmax, float c)
	{
		int N = y.Length - 1; if (N < 1) return true; var m = new float[N]; var d = new float[N]; float acc = 0; for (int i = 0; i < N; i++) { d[i] = Math.Max(1e-4f, ds[i + 1]); m[i] = acc + d[i] / 2; acc += d[i]; }
		var lo = new float[N]; var hi = new float[N]; for (int i = 0; i < N; i++) { lo[i] = -gmax; hi[i] = gmax; }
		void Pin(float g, Func<int, float> far) { g = Clamp(g, -gmax, gmax); for (int i = 0; i < N; i++) { float r = c * Math.Max(0, far(i) - d[0] / 2); lo[i] = Math.Max(lo[i], g - r); hi[i] = Math.Min(hi[i], g + r); } }
		if (gIn is { } a) Pin(a, i => m[i]); if (gEnd is { } b) Pin(b, i => acc - m[i] + (d[0] - d[N - 1]) / 2); for (int i = 0; i < N; i++) if (lo[i] > hi[i] + 1e-5f) return false;
		var g = new float[N]; var lw = new float[N]; var up = new float[N]; var e = new float[N + 1]; var z = new float[N + 1]; for (int i = 0; i < N; i++) g[i] = (y[i + 1] - y[i]) / d[i];
		void Fit()   // the middle of the lowest line above and the highest line below that bend no faster than c does itself not either
		{
			for (int i = 0; i < N; i++) lw[i] = up[i] = Clamp(g[i], lo[i], hi[i]);
			for (int i = 1; i < N; i++) { float r = c * (m[i] - m[i - 1]); lw[i] = Math.Min(lw[i], lw[i - 1] + r); up[i] = Math.Max(up[i], up[i - 1] - r); }
			for (int i = N - 2; i >= 0; i--) { float r = c * (m[i + 1] - m[i]); lw[i] = Math.Min(lw[i], lw[i + 1] + r); up[i] = Math.Max(up[i], up[i + 1] - r); }
			for (int i = 0; i < N; i++) g[i] = Clamp((lw[i] + up[i]) / 2, lo[i], hi[i]);
		}
		for (int it = 0; it < 10; it++)
		{
			Fit(); float v = y[0], most = 0; for (int i = 0; i < N; i++) { v += g[i] * d[i]; e[i + 1] = y[i + 1] - v; most = Math.Max(most, MathF.Abs(e[i + 1])); }
			if (most < 0.02f) break; int R = Math.Max(1, 5 - it / 2);   // what is lost in height comes back, spread over some 20 m
			for (int i = 0; i <= N; i++) { float s = 0; for (int j = i - R; j <= i + R; j++) s += e[Math.Clamp(j, 0, N)]; z[i] = s / (2 * R + 1); } for (int i = 0; i < N; i++) g[i] += (z[i + 1] - z[i]) / d[i] * 0.8f;
		}
		Fit();
		if (y1 is { } end)
		{
			float off = end - y[0], room = 0; for (int i = 0; i < N; i++) off -= g[i] * d[i]; for (int i = 0; i < N; i++) room += (off > 0 ? hi[i] - g[i] : g[i] - lo[i]) * d[i];
			float k = MathF.Abs(off) < 1e-4f ? 0 : MathF.Abs(off) / Math.Max(room, 1e-6f); if (k > 1.0001f) return false; for (int i = 0; i < N; i++) g[i] += k * ((off > 0 ? hi[i] : lo[i]) - g[i]);
		}
		for (int i = 0; i < N; i++) y[i + 1] = y[i] + g[i] * d[i]; if (y1 != null) y[N] = y1.Value; return true;
	}

	/// samples every so many metres or less, over all pieces; and back into them
	static (float[] y, List<float> ds) Sampled(List<Piece> pieces, float step, Func<float, float> at)
	{
		var y = new List<float>(); var ds = new List<float>(); float s = 0; foreach (var p in pieces) { p.N = Math.Max(2, (int)MathF.Ceiling(p.L / step)); for (int k = y.Count > 0 ? 1 : 0; k <= p.N; k++) { y.Add(at(s + p.L * k / p.N)); ds.Add(p.L / p.N); } s += p.L; }
		return (y.ToArray(), ds);
	}
	static void SetProf(List<Piece> pieces, float[] y) { int o = 0; foreach (var p in pieces) { p.Prof = new float[p.N + 1]; Array.Copy(y, o, p.Prof, 0, p.N + 1); o += p.N; p.Y0 = p.Prof[0]; p.Y1 = p.Prof[p.N]; p.G0 = p.G1 = 0; } }

	/// one even grade to a height, eased in and out of the track at both ends (fixed: the end must keep its height). False: no room for that
	public static bool ProfileEven(List<Piece> pieces, float y0, float y1, float? gIn, float? gEnd, float gmax, bool must)
	{
		float L = pieces.Sum(p => p.L); if (gIn == null && gEnd == null) { ProfileGrade(pieces, y0, y1, null, null); return true; }
		var (y, ds) = Sampled(pieces, 4, s => y0 + (y1 - y0) * s / L); if (!Ease(y, ds, gIn, gEnd, y1, gmax)) { if (must) return false; Ease(y, ds, gIn, gEnd, null, gmax); } SetProf(pieces, y); return true;
	}
	/// a fixed grade, eased into from the grade of the track before it
	public static void ProfileFixed(List<Piece> pieces, float y0, float grade, float? gIn, float gmax)
	{
		float L = pieces.Sum(p => p.L), g0 = Clamp(gIn ?? grade, -gmax, gmax); if (MathF.Abs(g0 - grade) < 1e-4f) { ProfileGrade(pieces, y0, y0 + grade * L, null, null); return; }
		float c = Bend(gmax) * SoftBend * MathF.Sign(grade - g0), r = (grade - g0) / c; if (r > L * 0.8f) { c = Bend(gmax) * 0.95f * MathF.Sign(grade - g0); r = (grade - g0) / c; } var (y, _) = Sampled(pieces, 2, s => { float a = Math.Min(s, r); return y0 + g0 * a + c * a * a / 2 + grade * (s - a); }); SetProf(pieces, y);
	}

	/// heights taken over from the track beside it are steeper on the inside of a curve, where the way is shorter: made to fit. False: that cannot be
	public static bool Gentle(List<Piece> pieces, bool fixedEnd, float gmax)
	{
		float steep = 0; foreach (var p in pieces) for (float t = 0; t <= p.L; t += 2) steep = Math.Max(steep, MathF.Abs(Grade(p, t))); if (steep <= gmax * 1.01f) return true;
		var y = new List<float> { Y(pieces[0], 0) }; var ds = new List<float> { 0 }; foreach (var p in pieces) { p.N = p.Prof.Length - 1; for (int k = 1; k <= p.N; k++) { y.Add(p.Prof[k]); ds.Add(p.L / p.N); } } var a = y.ToArray();
		if (!Ease(a, ds, Grade(pieces[0], 0), fixedEnd ? Grade(pieces[^1], pieces[^1].L) : null, fixedEnd ? a[^1] : null, gmax)) return false; SetProf(pieces, a); return true;
	}

	public const string BaresMsg = "It would lay a tunnel beside it bare: keep further from it";
	public class Stats { public float Bridge, Tunnel, MaxCut, MaxFill, Deep; public bool Bares; public Vector2? BaresAt; public List<(Seg old, Seg neu)> Mends = new(); }   // Deep: the deepest water a bridge stands in; Bares: a cutting would lay a tunnel beside it bare; Mends: track there already whose bridge or tunnel now goes on

	/// a stretch of a line as Classify looks at it: a new piece (P), track that is there already (S), or only what lies at a junction (neither: At)
	public class Part { public Piece P; public Seg S; public bool Back; public char At = 'o'; public int Style; public float L => P?.L ?? S?.L ?? 0; public float T(float s) => Back ? L - s : s; public float Y(float s) => P != null ? TrackGeo.Y(P, T(s)) : TrackGeo.Y(S, T(s)); public (float x, float z, float h) Pt(float s) => P != null ? Point(P, T(s)) : Point(S, T(s)); }
	public const float LeastHole = 14, LeastTunnel = 24, LeastBridge = 6;   // two structures nearer than LeastHole are one; a hill shorter than LeastTunnel (a coach) is dug through

	/// decides which stretches become bridges (high over the ground, or over water) and tunnels (deep under it)
	public static Stats Classify(List<Piece> pieces, List<Part> before = null, List<Part> after = null, TrackNet.Near near = null, Works.Best lie = null, float cut = 0) => ClassifyLine((before ?? new()).Concat(pieces.Select(p => new Part { P = p, Style = RailSettings.BridgeType })).Concat(after ?? new()).ToList(), near, lie, cut);

	public static Stats ClassifyLine(List<Part> line, TrackNet.Near near = null, Works.Best lie = null, float cut = 0)   // lie: heights worked out with the tunnels in them (a route): there and nowhere else, but in cuttings deeper than cut
	{
		var st = new Stats(); var c = new List<char>(); var f = new List<float>(); var wet = new List<bool>(); var part = new List<int>(); var at = new List<float>(); var len = new List<float>(); var sty = new List<int>(); var bare = new List<bool>(); var with = new List<bool>(); var dug = new List<char?>();   // bare, with: beside track that lies open, or in a tunnel
		float s0 = 0;
		for (int pi = 0; pi < line.Count; pi++)
		{
			var p = line[pi]; if (p.P == null && p.S == null) { c.Add(p.At); f.Add(0); wet.Add(false); part.Add(pi); at.Add(0); len.Add(s0); sty.Add(p.Style); bare.Add(false); with.Add(false); dug.Add(null); continue; }
			int n = Math.Max(2, (int)MathF.Ceiling(p.L / 2));
			for (int k = 0; k <= n; k++)
			{
				float s = k == n ? p.L : p.L * k / n; var q = p.Pt(s); float gg = Ground0(q.x, q.z), v = p.Y(s) - FormationDrop - gg; var w = Water0(q.x, q.z); bool wt = w.presence > 0 && w.surface > gg - 0.2f && (!RailSettings.Tunnels || v > -RailSettings.TunnelMin);   // (deep under a lake or the sea it is a tunnel, no bridge)
				var sp = p.S != null ? SpanAt(p.S.Spans, p.T(s)) : null; c.Add(sp?.Type ?? 'o'); sty.Add(sp?.Style ?? -1); f.Add(v); wet.Add(wt); char? by = v < -3 ? near?.Beside(q.x, q.z, p.Y(s)) : null; char? dg = near?.Dug(q.x, q.z, q.h, p.Y(s)); dug.Add(dg); bare.Add((by == 'o' || dg == 'o') && v > -RailSettings.TunnelMin - 3); with.Add(by == 't' || dg == 't' && v < -5.5f); part.Add(pi); at.Add(s); len.Add(s0 + s); if (p.P != null && wt) st.Deep = Math.Max(st.Deep, w.surface - gg);
			}
			s0 += p.L;
		}
		int M = c.Count; var was = c.ToArray(); bool New(int k) => line[part[k]].P != null; bool Fixed(int k) => line[part[k]].P == null && line[part[k]].S == null; float first = 0; for (int k = 0; k < M; k++) if (New(k)) { first = len[k]; break; } bool Bore(int k) => lie.Tunnels.Exists(t => len[k] - first > t.a - 1 && len[k] - first < t.b + 1); float tm = RailSettings.TunnelMin, most = cut > 0 ? Math.Max(tm, cut + 1) : tm, tx = Math.Min(6.5f, tm * 0.75f);
		void Grow(char type, Func<int, bool> want, Func<int, bool> ext)
		{
			for (int k = 0; k < M; k++) if (New(k) && c[k] == 'o' && want(k)) c[k] = type;
			bool May(int k) => c[k] == 'o' && !Fixed(k) && (New(k) ? ext(k) : type == 't' ? ext(k) : want(k));   // (a bank that is there already stays one)
			for (int k = 1; k < M; k++) if (c[k - 1] == type && May(k) && (New(k) || New(k - 1) || c[k - 1] != was[k - 1])) c[k] = type; for (int k = M - 2; k >= 0; k--) if (c[k + 1] == type && May(k) && (New(k) || New(k + 1) || c[k + 1] != was[k + 1])) c[k] = type;
		}
		if (RailSettings.Bridges) Grow('b', k => f[k] > RailSettings.BridgeMin || wet[k], k => f[k] > 2.2f || wet[k]); if (RailSettings.Tunnels) Grow('t', k => ((lie == null ? f[k] < -most : f[k] < -cut - 1 || f[k] < -tx && Bore(k)) || with[k]) && !bare[k], k => f[k] < (lie == null || Bore(k) ? -tx : -Math.Max(tm, cut)) && !bare[k]);   // (beside a track that lies open it cannot be a tunnel: its mouth comes where the two have parted)
		// only where the new track has a say: in it or next to it
		bool Ours(int a, int b) { for (int k = Math.Max(0, a - 1); k <= Math.Min(M - 1, b + 1); k++) if (New(k) || c[k] != was[k]) return true; return false; }
		IEnumerable<(int a, int b)> Runs() { for (int k = 0; k < M;) { int a = k; while (k < M && c[k] == c[a]) k++; yield return (a, k - 1); } }
		void Set(int a, int b, char v) { for (int k = a; k <= b; k++) if (!Fixed(k)) c[k] = v; }
		foreach (var (a, b) in Runs().ToList())
		{
			if (c[a] != 'o' || a == 0 || b == M - 1 || c[a - 1] != c[b + 1] || len[b + 1] - len[a - 1] >= LeastHole + 2) continue; char v = c[a - 1]; bool ok = Ours(a - 1, b + 1); for (int k = a; k <= b && ok; k++) ok = !Fixed(k) && (v == 'b' ? f[k] > -1.5f : f[k] < 2 && !wet[k] && !bare[k]); if (ok) Set(a, b, v);
		}
		foreach (var (a, b) in Runs().ToList())
		{
			char v = c[a]; if (v == 'o' || !Ours(a, b)) continue; float l = len[b] - len[a]; bool loose = a == 0 || b == M - 1;   // (the line may go on in it)
			if (v == 'b') { if (l < LeastBridge && !loose) Set(a, b, 'o'); else if (l < LeastBridge && !Fixed(a) && !Fixed(b)) Set(a, b, 'o'); continue; }
			if (l >= LeastTunnel || loose && (l >= 10 || Fixed(a) || Fixed(b))) continue; float deep = 0; for (int k = a; k <= b; k++) deep = Math.Max(deep, -f[k]);
			if (loose || l < 10 || deep < tm + 2.5f) { Set(a, b, 'o'); continue; }
			int i = a, j = b; while (len[j] - len[i] < LeastTunnel + 1) { bool g = false; if (i > 0 && c[i - 1] == 'o' && !Fixed(i - 1) && !bare[i - 1]) { i--; g = true; } if (j < M - 1 && c[j + 1] == 'o' && !Fixed(j + 1) && !bare[j + 1]) { j++; g = true; } if (!g) break; } Set(i, j, 't');   // a steep short hill: the mouths stand a little further out
		}
		// every viaduct as a whole: its kind (what was asked for; by the land: that of the bridge it goes on from, else what suits the place) and its height
		var kind = new int[M]; var high = new float[M]; var wide = new float[M]; foreach (var (a, b) in Runs())
		{
			if (c[a] != 'b') continue; var l = new List<Viaduct.At>(); int old = -1, ask = -1; float h0 = 0, w0 = 0; var lens = new Dictionary<int, (float a, float b)>(); for (int k = a; k <= b; k++) { var p = line[part[k]]; if (was[k] == 'b' && sty[k] >= 0 && old < 0) old = sty[k]; if (p.P == null && p.S == null) continue; var q = p.Pt(at[k]); lens[part[k]] = (lens.TryGetValue(part[k], out var e) ? e.a : at[k], at[k]); l.Add(new Viaduct.At { X = q.x, Z = q.z, Y = p.Y(at[k]), S = len[k] }); if (p.P != null && ask < 0) ask = p.Style; if (h0 == 0 && p.S != null) { var o = SpanAt(p.S.Spans, p.T(at[k])); if (o?.Type == 'b') (h0, w0) = (o.H, o.Style == old ? o.W : 0); } }
			if (l.Count == 0) continue; float h = Viaduct.High(l); if (h0 > 0) h = Clamp(h0, h * 0.7f, h * 1.4f); int w = ask >= 0 ? ask : old >= 0 ? old : Viaduct.Kind(l); float sw = w0 > 0 && w == old ? w0 : Viaduct.SpanOf(w, h, lens.Values.Select(q => q.b - q.a)); for (int k = a; k <= b; k++) { kind[k] = w; high[k] = h; wide[k] = sw; }
		}
		for (int k0 = 0; k0 < M;)
		{
			int k1 = k0; while (k1 < M && part[k1] == part[k0]) k1++; var p = line[part[k0]]; int a0 = k0; k0 = k1; if (p.P == null && p.S == null) continue; bool same = p.S != null; for (int k = a0; k < k1 && same; k++) same = c[k] == was[k]; if (same) continue;
			var spans = new List<Span>();
			for (int k = a0; k < k1;)
			{
				int a = k; while (k < k1 && c[k] == c[a]) k++; if (c[a] == 'o' || at[k - 1] - at[a] < 0.5f) continue; float t0 = p.T(at[a]), t1 = p.T(at[k - 1]); int style = 0; if (c[a] == 'b') { style = -1; for (int j = a; j < k && style < 0; j++) style = sty[j]; if (style < 0) style = p.S?.Spans?.Find(q => q.Type == 'b')?.Style ?? kind[a]; }
				spans.Add(new Span { T0 = Math.Min(t0, t1), T1 = Math.Max(t0, t1), Type = c[a], Style = style, H = c[a] == 'b' ? high[a] : 0, W = c[a] == 'b' && style == kind[a] ? wide[a] : 0 });
			}
			spans.Sort((a, b) => a.T0.CompareTo(b.T0)); var o = spans.Count > 0 ? spans : null; if (p.S != null) { for (int k = a0; k < k1; k++) if (dug[k] == 'o' && c[k] == 't' && was[k] != 't') { st.Bares = true; if (st.BaresAt == null) { var z = p.Pt(at[k]); st.BaresAt = new(z.x, z.z); } } var q = p.S.Copy(); q.Spans = o; st.Mends.Add((p.S, q)); continue; }
			p.P.Spans = o; for (int k = a0; k < k1; k++) if (dug[k] == 't' && c[k] != 't' || dug[k] == 'o' && c[k] == 't' || dug[k] == 'o' && c[k] == 'o' && RailSettings.Tunnels && f[k] < -RailSettings.TunnelMin - 2.5f) { st.Bares = true; if (st.BaresAt == null) { var q = p.P != null ? Point(p.P, at[k]) : default; st.BaresAt = new(q.x, q.z); } } for (int k = a0; k < k1; k++) if (c[k] == 'o') { st.MaxCut = Math.Max(st.MaxCut, -f[k]); st.MaxFill = Math.Max(st.MaxFill, f[k]); } foreach (var s in spans) if (s.Type == 'b') st.Bridge += s.T1 - s.T0; else st.Tunnel += s.T1 - s.T0;
		}
		return st;
	}
}

public partial class TrackNet
{
	/// the track a new line goes on from at a node, from there outward, as far as its bridges and tunnels can matter: whole pieces up to the next junction
	List<TrackGeo.Part> Onward(TNode n, Seg on, float t, HashSet<Seg> used)
	{
		var r = new List<TrackGeo.Part>(); TrackGeo.Part Lies(Seg s, float u) { var sp = TrackGeo.SpanAt(s.Spans, u); return new() { At = sp?.Type ?? 'o', Style = sp?.Style ?? 0 }; } if (on != null) { r.Add(Lies(on, t)); return r; }
		if (n == null || n.Id <= 0) return r; int node = n.Id; Seg from = null; float d = 0;
		while (d < 80)
		{
			var nx = LinkedAt(node, from); if (nx.Count == 0) break; var s = nx[0]; bool fwd = s.A == node; if (nx.Count > 1) { if (from == null) r.Add(Lies(s, fwd ? 0 : s.L)); break; }
			if (!used.Add(s)) break; r.Add(new() { S = s, Back = !fwd }); d += s.L; from = s; node = fwd ? s.B : s.A;
		}
		return r;
	}
	static List<TrackGeo.Part> Turned(List<TrackGeo.Part> l) { l.Reverse(); foreach (var p in l) p.Back = !p.Back; return l; }
}
