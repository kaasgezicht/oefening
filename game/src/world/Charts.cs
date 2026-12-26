using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// The three sea charts (plan step SUB6): each is torn in three. A piece gives a line of a riddle about this very world: villages and lighthouses you can find on the map, and how deep
/// the water is there. Three pieces make it whole, and at that place an iron chest waits. Nothing here is a guess: the place follows from the words alone (self-test "charts").
/// Whoever doesn't see it gets help from the crew: after six minutes on board a circle on the map, after twelve a small one.
public class Charts
{
	public Terrain T; public Coast C; public Sub S; public Dive D; public Villages Vil; public Action<string> Say = _ => { }; public int Seed;
	public record Mark(string Name, float X, float Z, bool Light) { public Village V; public Coast.Lighthouse L; }
	/// Kind: half (between A and B), cross (A due north or south, B due east or west), away (Far metres from A in one of eight directions), line (B before A, out to sea)
	public class Riddle { public int N; public string Kind; public Mark A, B; public int Dir; public float Far; public int Depth; public float X, Z; public string[] Lines; }
	public static readonly string[] Names = { "A", "B", "C" }, Winds = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
	public const float Help1 = 360, Help2 = 720, Wide = 420, Small = 180, Sees = 45, Hears = 140;
	public readonly bool[] Done = new bool[3]; public readonly float[] Time = new float[3]; Riddle[] all; System.Threading.Tasks.Task<Riddle[]> work; List<Vector2> wrecks; readonly bool[] told = new bool[3];
	/// looked for on a worker as soon as the world is there (hundreds of pairs of places); who asks earlier waits for it
	public Riddle[] All => all ??= (work ?? Start()).Result;
	public System.Threading.Tasks.Task<Riddle[]> Start() { wrecks = D.Sites.Where(s => s.W != null).Select(s => new Vector2(s.X, s.Z)).ToList(); return work = System.Threading.Tasks.Task.Run(Make); }
	/// north is up on the map: -z
	public static Vector2 Wind(int d) => new(MathF.Sin(d * MathF.PI / 4), -MathF.Cos(d * MathF.PI / 4));

	public bool Has(int i, int k) => Done[i] || D.Stock.Contains($"chart{i * 3 + k + 1}"); public int Have(int i) => (Has(i, 0) ? 1 : 0) + (Has(i, 1) ? 1 : 0) + (Has(i, 2) ? 1 : 0);
	public bool Whole(int i) => Have(i) == 3; public int Open => Enumerable.Range(0, 3).Count(i => Whole(i) && !Done[i] && All[i] != null);
	/// the crew's help: a circle with the place somewhere in it (0: none yet)
	public (Vector2 at, float r) Circle(int i)
	{
		if (Done[i] || !Whole(i) || All[i] is not { } q || Time[i] < Help1) return default; float r = Time[i] < Help2 ? Wide : Small; var rnd = new Random(Seed * 17 + i * 5 + (int)r); float a = (float)rnd.NextDouble() * MathF.Tau, o = r * 0.7f * MathF.Sqrt((float)rnd.NextDouble()); return (new Vector2(q.X + o * MathF.Cos(a), q.Z + o * MathF.Sin(a)), r);
	}

	/// what can be read off the map: a village whose name occurs once, a lighthouse that is the only one near its village
	public static List<Mark> Landmarks(Villages vil, Coast c)
	{
		var L = new List<Mark>(); if (vil == null) return L; foreach (var g in vil.List.Where(v => !string.IsNullOrEmpty(v.Name)).GroupBy(v => v.Name)) if (g.Count() == 1) L.Add(new Mark(g.Key, g.First().X0, g.First().Z0, false) { V = g.First() }); var one = L.ToList();
		if (c != null) foreach (var g in c.L.GroupBy(l => LightName(vil, l))) if (g.Count() == 1 && g.Key != null && one.Any(q => g.Key.EndsWith(q.Name))) L.Add(new Mark(g.Key, g.First().X0, g.First().Z0, true) { L = g.First() }); return L;
	}
	public static string LightName(Villages vil, Coast.Lighthouse l) => vil?.List.Count > 0 ? "lighthouse of " + vil.List.MinBy(v => new Vector2(v.X0 - l.X0, v.Z0 - l.Z0).LengthSquared()).Name : null;

	float Sea => T.Sea ?? 0;   // (without the tide: a place must not move with it)
	Riddle[] Make() { bool was = Terrain.Planning; Terrain.Planning = true; using var ch = Terrain.Choose(); try { return MakeAll(); } finally { Terrain.Planning = was; } }   // (looks all over the world: see Planning)
	Riddle[] MakeAll()
	{
		var o = new Riddle[3]; if (C?.On != true) return o; var M = Landmarks(Vil, C); var rnd = new Random(Seed * 91 + 13); (float a, float b)[] want = T.DeepSea ? new[] { (18f, 42f), (50f, 90f), (105f, 160f) } : new[] { (10f, 22f), (16f, 32f), (22f, 44f) }; string[] first = { "half", "cross", "line" };
		for (int i = 0; i < 3; i++)
		{
			// the way of telling that belongs to this chart; else any; else, in a sea without such a depth, whatever water there is
			for (int pass = 0; pass < 3 && o[i] == null; pass++)
			{
				var (lo, hi) = pass < 2 ? want[i] : (9f, want[i].b); var L = Tell(M, pass == 0 ? first[i] : null, lo, hi, rnd, o); o[i] = L.OrderBy(q => q.s).Select(q => q.q).FirstOrDefault(q => T.Land != null ? Real(q, lo, hi) : Spot(q.X, q.Z) != null);
			}
			if (o[i] is { } r) { r.N = i; r.Lines = Words(r); }
		}
		Log.Info($"charts: {string.Join("; ", o.Select((q, i) => q == null ? $"{Names[i]} none" : $"{Names[i]} {q.Kind} at {q.X:0},{q.Z:0}, {q.Depth} m"))}"); return o;
	}
	bool Good(float x, float z, float lo, float hi, Riddle[] had) { if (x < 250 || z < 250 || x > T.W - 250 || z > T.W - 250) return false; float d = Sea - T.SampleH(x, z); return d >= lo && d <= hi && !had.Any(q => q != null && new Vector2(q.X - x, q.Z - z).Length() < 500) && !wrecks.Any(s => MathF.Abs(s.X - x) < 90 && MathF.Abs(s.Y - z) < 90) ; }
	/// a big world: the riddle again with the real places of its villages and lighthouses, on the real sea floor (it was found on the coarse map). False: it doesn't hold there
	readonly Dictionary<Mark, Mark> real = new();
	Mark RealOf(Mark m) { if (m == null) return null; if (real.TryGetValue(m, out var o)) return o; var (x, z) = (m.X, m.Z); if (m.V != null && Villages.SiteOf(T, x, z, m.V.R) is { } p) (x, z) = (p.X, p.Y); else if (m.L != null && Coast.LightOf(T, x, z, m.L.Rot0) is { } l) (x, z) = (l.x, l.z); return real[m] = m with { X = x, Z = z }; }
	bool Real(Riddle q, float lo, float hi)
	{
		bool plan = Terrain.Planning; Terrain.Planning = false; using var ch = Terrain.Choose(false);
		try
		{
			var a = RealOf(q.A); var b = RealOf(q.B); lo *= 0.85f; hi *= 1.15f; float x, z;
			if (q.Kind == "half") (x, z) = ((a.X + b.X) / 2, (a.Z + b.Z) / 2); else if (q.Kind == "cross") { (x, z) = (a.X, b.Z); if (MathF.Abs(a.Z - b.Z) < 300 || MathF.Abs(a.X - b.X) < 300) return false; }
			else if (q.Kind == "away") { var w = Wind(q.Dir) * q.Far; (x, z) = (a.X + w.X, a.Z + w.Y); }
			else { var o = Out(T, Sea, a, b, q.Depth, q.Depth); if (o.Count == 0) return false; (x, z) = (o[0].at.X, o[0].at.Y); }
			if (x < 250 || z < 250 || x > T.W - 250 || z > T.W - 250) return false; float d = Sea - T.SampleH(x, z); if (d < lo || d > hi || Spot(x, z) == null) return false;
			q.A = a; q.B = b; q.X = x; q.Z = z; if (q.Kind != "line") q.Depth = (int)MathF.Round(d / 5) * 5; return true;
		}
		finally { Terrain.Planning = plan; }
	}
	/// level ground for the chest, at the place or a few steps from it
	Vector2? Spot(float x, float z) { for (int k = 0; k < 22; k++) { float a = k * 2.4f, r = k * 1.1f, u = x + r * MathF.Cos(a), v = z + r * MathF.Sin(a); if (D.Lies(u, v)) return new Vector2(u, v); } return null; }
	List<(float s, Riddle q)> Tell(List<Mark> M, string only, float lo, float hi, Random rnd, Riddle[] had)
	{
		var L = new List<(float, Riddle)>(); void Try(Riddle q, float dull) { if (q.Kind != "line") { q.Depth = (int)MathF.Round((Sea - T.SampleH(q.X, q.Z)) / 5) * 5; } if (Good(q.X, q.Z, lo, hi, had)) L.Add((dull + 1500 * (float)rnd.NextDouble(), q)); } float Far(Mark a, float x, float z) => new Vector2(a.X - x, a.Z - z).Length();
		foreach (var a in M)
		{
			if (only is null or "away") for (int d = 0; d < 8; d++) for (int f = 4; f <= 30; f += 2) { var w = Wind(d) * f * 100; Try(new Riddle { Kind = "away", A = a, Dir = d, Far = f * 100, X = a.X + w.X, Z = a.Z + w.Y }, 3000 + f * 50 - (a.Light ? 800 : 0)); }
			foreach (var b in M)
			{
				if (a == b || a.Light && a.Name.EndsWith(b.Name) || b.Light && b.Name.EndsWith(a.Name) || Far(a, b.X, b.Z) is not (> 700 and < 7000)) continue; float gap = Far(a, b.X, b.Z), like = a.Light || b.Light ? 0 : 900;
				if (only is null or "half" && string.CompareOrdinal(a.Name, b.Name) < 0) Try(new Riddle { Kind = "half", A = a, B = b, X = (a.X + b.X) / 2, Z = (a.Z + b.Z) / 2 }, like + gap * 0.4f);
				if (only is null or "cross" && MathF.Abs(a.Z - b.Z) > 500 && MathF.Abs(a.X - b.X) > 500) Try(new Riddle { Kind = "cross", A = a, B = b, Dir = (a.Z < b.Z ? 0 : 4) + (b.X > a.X ? 1 : 0), X = a.X, Z = b.Z }, like + gap * 0.4f);
				if (only is null or "line" && gap < 4000 && (only == null || a.Light || b.Light)) foreach (var (dp, p) in Out(T, Sea, a, b, (int)MathF.Ceiling(lo / 10) * 10, hi)) Try(new Riddle { Kind = "line", A = a, B = b, Depth = dp, X = p.X, Z = p.Y }, like + gap * 0.5f + Far(b, p.X, p.Y) * 0.5f);
			}
		}
		return L;
	}
	/// from B away from A until the water is first this deep; only where the ground goes down clearly there, so that it is one place and not a wide plain
	static List<(int deep, Vector2 at)> Out(Terrain t, float sea, Mark a, Mark b, int from, float to)
	{
		var d = new Vector2(b.X - a.X, b.Z - a.Z).Normalized(); var L = new List<(int, Vector2)>(); int deep = from; float s0 = -1; for (float s = 0, st = 8; s < 3500 && deep <= to; s += st) { float x = b.X + d.X * s, z = b.Z + d.Y * s; if (x < 250 || z < 250 || x > t.W - 250 || z > t.W - 250) break; float h = sea - t.SampleH(x, z); st = h < from * 0.5f ? 24 : 8; if (s0 < 0 && h >= deep * 0.85f) s0 = s; while (h >= deep && deep <= to) { if (s - s0 < 130) L.Add((deep, new Vector2(x, z))); deep += 10; s0 = h >= deep * 0.85f ? s : -1; } } return L;
	}
	static string The(Mark m) => m.Light ? "the " + m.Name : m.Name; static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
	static string[] Words(Riddle q) => q.Kind switch
	{
		"half" => new[] { $"Between {The(q.A)}", $"and {The(q.B)}, exactly half way,", $"the water is about {q.Depth} m deep." },
		"cross" => new[] { $"{Cap(The(q.A))} lies due {(q.Dir < 4 ? "north" : "south")} of it,", $"{The(q.B)} due {(q.Dir % 2 == 1 ? "east" : "west")},", $"in about {q.Depth} m of water." },
		"away" => new[] { $"Start from {The(q.A)}.", $"Go {q.Far:0} m due {Winds[q.Dir]},", $"in about {q.Depth} m of water." },
		_ => new[] { $"Keep {The(q.A)}", $"right behind {The(q.B)} and go out to sea,", $"until the water is first {q.Depth} m deep." }
	};

	/// every moment on board: the crew thinks along, and close by you find it (two of the three pieces are enough for who can read them)
	public void Step(float dt)
	{
		if (C?.On != true || !S.On || dt <= 0) return; for (int i = 0; i < 3; i++) if (!Done[i] && Have(i) >= 2 && All[i] is { } q)
			{
				if (S.Under && MathF.Abs(q.X - S.X) < Sees && MathF.Abs(q.Z - S.Z) < Sees && new Vector2(q.X - S.X, q.Z - S.Z).Length() < Sees && S.Y - T.SampleH(q.X, q.Z) < 45) { Found(i); continue; } if (!Whole(i)) continue; float t0 = Time[i]; Time[i] += dt;
				if (t0 < Help1 && Time[i] >= Help1) Say($"The crew has been at chart {Names[i]} with ruler and pencil: there is a circle on the map"); else if (t0 < Help2 && Time[i] >= Help2) Say($"Chart {Names[i]}: the circle on the map is much smaller now");
			}
	}
	/// a ping rings on the iron of the chest
	public void Heard(float x, float z, float r) { if (C?.On != true) return; for (int i = 0; i < 3; i++) if (!Done[i] && Have(i) >= 2 && All[i] is { } q && new Vector2(q.X - x, q.Z - z).Length() < Math.Min(r, Hears)) Found(i); }
	void Found(int i) { var q = All[i]; var p = Spot(q.X, q.Z) ?? new Vector2(q.X, q.Z); Done[i] = true; for (int k = 1; k <= 3; k++) D.Stock.Remove($"chart{i * 3 + k}"); D.Chest(p.X, p.Y, $"hoard{i + 1}"); if (i == 2 && D.Last is { } f) f.Found = true;
		Say($"The place on chart {Names[i]}! An iron chest stands here, just as it was drawn{(i == 2 && D.Last is { } l ? $". Inside its lid somebody wrote where the ferry with the royal train went down, {C.Level - l.Y:0} m deep: it is on your map now" : "")}"); }

	/// pieces came ashore: said once when a chart is whole
	public string News() { for (int i = 0; i < 3; i++) if (!told[i] && !Done[i] && Whole(i)) { told[i] = true; return $". Three pieces fit together: chart {Names[i]} is whole! Read it in the Rack, under Charts"; } return ""; }

	public class Saved { public List<bool> Done { get; set; } = new(); public List<float> Time { get; set; } = new(); }
	public Saved Save() => Done.Any(q => q) || Time.Any(q => q > 0) ? new() { Done = Done.ToList(), Time = Time.ToList() } : null;
	public void Load(Saved o) { for (int i = 0; i < 3; i++) { Done[i] = o?.Done?.ElementAtOrDefault(i) == true; Time[i] = o?.Time?.ElementAtOrDefault(i) ?? 0; told[i] = C?.On == true && Whole(i); } }
}
