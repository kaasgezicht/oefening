using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Airstrips (the web's air.js): a village upgrade (€60,000) — a 600 × 28 m runway within a kilometre of the village, on the best
// spot found (bestSpot: little grading, no lake or sea in the way, clear of houses, the railway and other strips), the ground graded
// to a straight line (at most 3 %, cut away or filled up to 6 m, blended over 25 m). Each has a number and its own colour. Cargo
// flights: land and stop on a strip (throttle back): the crates you brought are unloaded and paid by the distance (€200 a km, a
// smooth touchdown +25 %), then a new load goes on board. The plane starts at the end of the nearest strip. Saved. Plain C#.
public class Air
{
	public const float Len = 600, Wd = 28, Price = 60000, Rate = 200, MaxDist = 1000, Fill = 12; public const int Crates = 8;   // fill up to 12 m (the web: 6 m, then a deck on piers)
	public class Strip { public float X, Z, H, M, C; public int N; public Village V; }
	public readonly List<Strip> List = new();
	public (Strip from, int n)? Cargo; public (string kind, Strip s, float t)? Job; public float TouchV;
	public Terrain T; public Villages Vil; public Func<float, float, bool> OnTrack = (x, z) => false; public Action<Rect2I> Levelled;
	public Money Money; public Action<string> Say = _ => { };

	public static Color Colour(int n) => Color.FromHsv(((n - 1) * 137.508f % 360) / 360f, 0.82f, n % 2 == 1 ? 0.75f : 0.85f);
	(float c, float s, float L, float W) Frame(float h) => (MathF.Cos(h), MathF.Sin(h), Len / 2, Wd / 2);
	Vector2 P(float x, float z, float h, float u, float w) { float c = MathF.Cos(h), s = MathF.Sin(h); return new(x + c * u - s * w, z + s * u + c * w); }

	/// the runway's grade line: a straight line fitted along the centre (slope ≤ 3 %), raised over streams; lake: a lake or the sea in the way
	(float m, float c, bool lake, float wet) Line(float x0, float z0, float h)
	{
		var U = new List<float>(); var Hs = new List<float>(); float wet = 0; bool lake = false;
		for (float u = -Len / 2 - 20; u <= Len / 2 + 20.1f; u += 10)
		{
			var p = P(x0, z0, h, u, 0); float g = T.SampleH(p.X, p.Y); var w = T.SampleWater(p.X, p.Y); U.Add(u); Hs.Add(g);
			if (w.presence > 0 && w.surface > g - 0.1f) { if (T.Sea is float sl && MathF.Abs(w.surface - sl) < 0.6f) lake = true; int i = Math.Clamp((int)(p.X / T.cs), 0, T.N - 1), j = Math.Clamp((int)(p.Y / T.cs), 0, T.N - 1); float kd = T.Water[(j * T.N + i) * 4 + 3]; if (T.Rivers != null ? T.Rivers.Kind(p.X, p.Y) == 1 : T.Shore != null && T.Shore[j * T.N + i] > 0.9f) lake = true; wet += 10; }
		}
		int n = U.Count; float mu = U.Average(), mh = Hs.Average(), sxy = 0, sxx = 0; for (int k = 0; k < n; k++) { sxy += (U[k] - mu) * (Hs[k] - mh); sxx += (U[k] - mu) * (U[k] - mu); }
		float m = Math.Clamp(sxx > 0 ? sxy / sxx : 0, -0.03f, 0.03f), c = mh - m * mu;
		for (int k = 0; k < n; k++) { var p = P(x0, z0, h, U[k], 0); var w = T.SampleWater(p.X, p.Y); if (w.presence > 0 && w.surface > Hs[k] - 0.1f) c = Math.Max(c, w.surface + 0.6f - m * U[k]); }
		return (m, c, lake, wet);
	}

	public (bool ok, string msg, float score) Check(Village v, float x, float z, float h)
	{
		float L = Len / 2, W = Wd / 2; string msg = ""; float dev = 0;
		for (float u = -L; u <= L + 0.1f && msg == ""; u += 25) foreach (float w in new[] { -W, 0, W }) { var p = P(x, z, h, u, w); if (p.X < 60 || p.Y < 60 || p.X > T.W - 60 || p.Y > T.W - 60) { msg = "Too close to the edge of the world"; break; } }
		var ln = msg == "" ? Line(x, z, h) : default;
		if (msg == "" && ln.lake) msg = "A lake or the sea is in the way";
		if (msg == "")
		{
			float cut = 0, pier = 0;
			for (float u = -L; u <= L + 0.1f; u += 20) foreach (float w in new[] { -W, 0, W }) { var p = P(x, z, h, u, w); float d = T.SampleH(p.X, p.Y) - (ln.c + ln.m * u); dev = Math.Max(dev, MathF.Abs(d)); cut = Math.Max(cut, d); pier = Math.Max(pier, -d - Fill); }
			if (cut > 60) msg = $"Too steep here: a {cut:0} m cutting into the hill"; else if (pier > 0.5f) msg = $"Too steep here: {pier:0} m to fill";
		}
		if (msg == "" && new Vector2(x - v.X, z - v.Z).Length() > MaxDist) msg = $"Too far from {v.Name} (at most {MaxDist / 1000:0} km)";
		if (msg == "" && Vil != null) foreach (var hs in Vil.Houses) { if (hs.Gone) continue; float dx = hs.X - x, dz = hs.Z - z, u = dx * MathF.Cos(h) + dz * MathF.Sin(h), w = -dx * MathF.Sin(h) + dz * MathF.Cos(h); if (MathF.Abs(u) < L + 15 && w < W + 18 && w > -W - 56) { msg = "Houses are in the way"; break; } }
		if (msg == "") for (float u = -L - 12; u <= L + 12 && msg == ""; u += 8) for (float w = -W - 6; w <= W + 6.1f; w += (Wd + 12) / 6) { var p = P(x, z, h, u, w); if (OnTrack(p.X, p.Y) || MathF.Abs(T.SampleH(p.X, p.Y) - T.G.Sample0(p.X, p.Y)) > 0.3f) { msg = "The railway is in the way"; break; } }   // (its whole width, and the banks and cuttings beside a line)
		if (msg == "") foreach (var o in List) if (new Vector2(o.X - x, o.Z - z).Length() < Len + 80) { msg = "Too close to airstrip " + o.N; break; }
		return (msg == "", msg, dev + (msg == "" ? MathF.Abs(ln.m) * 100 + ln.wet * 0.05f : 99));
	}

	/// the best place for a strip near a village: five distances, and where nothing fits there the ones in between, in smaller steps (beside a railway, say)
	public (float x, float z, float h)? BestSpot(Village v)
	{
		(float x, float z, float h, float s)? best = null;
		foreach (var (r, fine) in new[] { (380f, false), (520, false), (660, false), (800, false), (920, false), (340, true), (450, true), (590, true), (730, true), (860, true), (980, true) })
			for (int k = 0; k < (fine ? 48 : 24); k++)
			{
				if (best != null && (fine || best.Value.s < 4)) break; float a = k / (fine ? 48f : 24f) * MathF.Tau, x = v.X + MathF.Cos(a) * r, z = v.Z + MathF.Sin(a) * r;
				for (int j = 0; j < 12; j++) { float h = j / 12f * MathF.PI; var c = Check(v, x, z, h); if (c.ok && (best == null || c.score < best.Value.s)) best = (x, z, h, c.score); }
			}
		return best == null ? null : (best.Value.x, best.Value.z, best.Value.h);
	}

	/// grade the ground: the runway, its shoulders and the apron side follow the line, blended into the land over 25 m (H and H0)
	void Grade(Strip s)
	{
		var ln = Line(s.X, s.Z, s.H); s.M = ln.m; s.C = ln.c; var GG = T.G; int N = GG.N; float cs = GG.cs, c = MathF.Cos(s.H), sn = MathF.Sin(s.H), L = Len / 2, W = Wd / 2, Mb = 25, u0 = -L - 12, u1 = L + 12, w0 = -W - 55, w1 = W + 18, R2 = L + Mb + 60;
		int i0 = Math.Max(0, (int)((s.X - R2) / cs)), i1 = Math.Min(N - 1, (int)MathF.Ceiling((s.X + R2) / cs)), j0 = Math.Max(0, (int)((s.Z - R2) / cs)), j1 = Math.Min(N - 1, (int)MathF.Ceiling((s.Z + R2) / cs));
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs, dx = x - s.X, dz = z - s.Z, u = dx * c + dz * sn, w = -dx * sn + dz * c, ou = Math.Max(0, Math.Max(u0 - u, u - u1)), ow = Math.Max(0, Math.Max(w0 - w, w - w1)), o = MathF.Sqrt(ou * ou + ow * ow);
				if (o > Mb) continue; float wt = o <= 0 ? 1 : 1 - (o / Mb) * (o / Mb) * (3 - 2 * o / Mb); float g = ln.c + ln.m * Math.Clamp(u, -L, L); GG.Blend(i, j, hh => hh > g ? g : Math.Min(g, hh + Fill), wt);
			}
		Levelled?.Invoke(new Rect2I(i0, j0, i1 - i0 + 1, j1 - j0 + 1));
	}

	public string Build(Village v)
	{
		if (Money != null && !Money.Has(Price)) return "Not enough money (an airstrip costs € 60.000)";
		if (T.Land != null) Vil.SiteNow(new[] { v });   // (a big world: a village far off gets its exact place first)
		var sp = BestSpot(v); if (sp == null) return $"No room for a 600 m runway within a kilometre of {v.Name}";
		var s = new Strip { X = sp.Value.x, Z = sp.Value.z, H = sp.Value.h, V = v, N = List.Count == 0 ? 1 : List.Max(q => q.N) + 1 };
		Money?.Spend(Price, $"airstrip {s.N} at {v.Name}"); List.Add(s); Grade(s); Log.Info($"airstrip {s.N} at {v.Name}: {s.X:0},{s.Z:0} heading {s.H:0.00}");   // in the list first: the tree clearing looks it up
		return null;
	}

	/// the strip under (x, z), if any (on the runway itself)
	public Strip At(float x, float z)
	{
		foreach (var s in List) { float dx = x - s.X, dz = z - s.Z, u = dx * MathF.Cos(s.H) + dz * MathF.Sin(s.H), w = -dx * MathF.Sin(s.H) + dz * MathF.Cos(s.H); if (MathF.Abs(u) < Len / 2 + 5 && MathF.Abs(w) < Wd / 2 + 4) return s; }
		return null;
	}
	public float Pay(Strip a, Strip b) => MathF.Round(new Vector2(a.X - b.X, a.Z - b.Z).Length() / 1000 * Rate);
	/// where a plane starts: the near end of the nearest strip, facing along it
	public (float x, float z, float h, Strip s)? SpawnSpot(Vector3 c)
	{
		if (List.Count == 0) return null; var b = List.OrderBy(s => new Vector2(s.X - c.X, s.Z - c.Z).Length()).First(); float L = Len / 2 - 30;
		return (b.X - MathF.Cos(b.H) * L, b.Z - MathF.Sin(b.H) * L, b.H, b);
	}

	/// cargo: stopped on a strip with the throttle back → unload what came from elsewhere (paid), then load 8 crates (5 s each way)
	public void Step(Plane pl, float dt)
	{
		if (pl == null || !pl.On || pl.Crashed) { Job = null; return; }
		float v = new Vector2(pl.V.X, pl.V.Z).Length(); var here = pl.OnG > 0 ? At(pl.P.X, pl.P.Z) : null;
		if (pl.OnG > 0 && TouchV == 0) TouchV = pl.TouchV;
		if (Job is { } J)
		{
			if (v > 2.5f || here != J.s) { Say(J.kind == "unload" ? "Unloading stopped: the cargo stays on board" : "Loading stopped"); Job = null; return; }
			float t = J.t + dt; Job = (J.kind, J.s, t); if (t < 5) return;
			if (J.kind == "unload" && Cargo is { } cg)
			{
				float km = new Vector2(cg.from.X - J.s.X, cg.from.Z - J.s.Z).Length() / 1000, tv = pl.TouchV, bonus = tv < 1.5f ? 0.25f : tv < 3 ? 0.1f : 0;
				double pay = MathF.Round(km * Rate * cg.n / Crates * (1 + bonus)); Money?.Earn(pay, $"air cargo {cg.from.N} → {J.s.N}");
				Say($"Delivered {cg.n} crates from airstrip {cg.from.N}: {km:0.0} km, touchdown {tv:0.0} m/s ({(tv < 1.5f ? "smooth" : tv < 3 ? "firm" : "hard")}) — € {Money.F(pay)}");
				Ledger.Current?.Add("plane:" + pl.K.Kind, pl.K.Name, "plane", "inc", pay); Ledger.Current?.Add("plane:" + pl.K.Kind, pl.K.Name, "plane", "cargo", cg.n); Ledger.Current?.Add("plane:" + pl.K.Kind, pl.K.Name, "plane", "flights", 1);
				Cargo = null; Job = ("load", J.s, 0); return;
			}
			Cargo = (J.s, Crates); Job = null; Say($"{Crates} crates loaded at airstrip {J.s.N}: fly them to another airstrip"); return;
		}
		if (here != null && v < 1.2f && pl.Thr < 0.35f)
		{
			if (Cargo is { } c && c.from != here) Job = ("unload", here, 0);
			else if (Cargo == null && List.Count > 1) Job = ("load", here, 0);
		}
	}

	public class Saved { public float X { get; set; } public float Z { get; set; } public float H { get; set; } public int N { get; set; } public int V { get; set; } }
	public List<Saved> Save() => List.Select(s => new Saved { X = s.X, Z = s.Z, H = s.H, N = s.N, V = Vil?.List.IndexOf(s.V) ?? -1 }).ToList();
	public void Load(List<Saved> d)
	{
		List.Clear(); if (d == null) return;
		foreach (var q in d) { var s = new Strip { X = q.X, Z = q.Z, H = q.H, N = q.N, V = q.V >= 0 && Vil != null && q.V < Vil.List.Count ? Vil.List[q.V] : Vil?.Nearest(q.X, q.Z, 5000) }; List.Add(s); Grade(s); }
	}
}
