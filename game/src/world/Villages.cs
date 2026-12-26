using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Villages: the web version's Life village half (js/life.js genSteps, layWay, addWay, newLane, growHouse, addHouse, fitsRect,
// updateGrowth, addGrowth). Sites are flat, low and apart (near water scores more); each village gets a plan after the old
// village forms (cluster: a square and three or four bending arms; street: one long street; green: two streets bowing round a
// long green with the church in it; hill: streets along the contours), church and inn on the square, then a hamlet's worth of
// houses chosen one by one by the same rules the village keeps growing by while you play. Houses are the web's kit buildings
// (cottage, shop, farmhouse, church, tavern) on oriented plots, front (-z) to the street, the ground levelled under them.
// Growth points come from the passengers trains carry to and from the village's stations; more points, more houses (each is a
// building site for about a minute first) and the levels hamlet → village → town.
public struct VRect
{
	public float X, Z, A, X0, X1, Z0, Z1;
	public static VRect Of(float x, float z, float a, HouseDef d) => new() { X = x, Z = z, A = a, X0 = d.X0, X1 = d.X1, Z0 = d.Z0, Z1 = d.Z1 };
	public Vector2 W(float u, float w) { float c = MathF.Cos(A), s = MathF.Sin(A); return new Vector2(X + c * u - s * w, Z + s * u + c * w); }
	public Vector2[] Corners() => new[] { W(X0, Z0), W(X1, Z0), W(X1, Z1), W(X0, Z1) };
	public bool In(float x, float z, float m)
	{
		float c = MathF.Cos(A), s = MathF.Sin(A), dx = x - X, dz = z - Z, u = c * dx + s * dz, w = -s * dx + c * dz;
		return u > X0 - m && u < X1 + m && w > Z0 - m && w < Z1 + m;
	}
	/// separating axes: do two oriented rectangles overlap
	public static bool Hit(VRect a, VRect b)
	{
		var ca = a.Corners(); var cb = b.Corners();
		foreach (var q in new[] { a, b })
		{
			float c = MathF.Cos(q.A), s = MathF.Sin(q.A);
			foreach (var ax in new[] { new Vector2(c, s), new Vector2(-s, c) })
			{
				float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
				foreach (var p in ca) { float d = p.Dot(ax); a0 = MathF.Min(a0, d); a1 = MathF.Max(a1, d); }
				foreach (var p in cb) { float d = p.Dot(ax); b0 = MathF.Min(b0, d); b1 = MathF.Max(b1, d); }
				if (a1 < b0 || b1 < a0) return false;
			}
		}
		return true;
	}
}

/// a house type: the kit model, its plot (local x0..x1, z0..z1; the front is -z), the gate on the front edge
public class HouseDef { public string Kit; public float X0, X1, Z0, Z1, Gx, R; public string Name; }

public class House
{
	public float X, Z, Y, Rot, R, Hash, Prog = 1; public int V; public bool Fixed, Gone; public VRect Rect; public Vector2 Front; public Village Vil;
	public bool Done => Prog >= 1;
	/// local plot coordinates (x along the front, z back from it) to the world, and the frame for the model
	public Transform3D Frame { get { float c = MathF.Cos(Rot), s = MathF.Sin(Rot); return new Transform3D(new Basis(new Vector3(c, 0, s), Vector3.Up, new Vector3(-s, 0, c)), new Vector3(X, Y, Z)); } }
}

public class Way { public List<Vector2> P = new(); public float W; }

public class Village
{
	public int Id; public float X, Z, Dir, R, R0; public string Name = "", Plan = "cluster";
	public Vector3? Plaza;     // x, z, radius of the square
	public float[] Green;      // x, z, dir, half length, half width of a village green
	public float? UpA;         // uphill direction on a slope
	public readonly List<Way> Ways = new(); public readonly List<House> Houses = new();
	public List<Vector4> Streets = new();   // every street segment x0, z0, x1, z1
	public float Gp; public int Level, N0, Trans, IdleLanes, GenHouses, GenWays; public double NextTry;
	public float ClearR;       // no trees within this of the middle (the square and the houses round it)
	public Vector2? From; public float X0 => From?.X ?? X; public float Z0 => From?.Y ?? Z;   // where the coarse map had it (choices that must come out the same every time go by that)
	public bool Sited;         // has its exact place on the real ground (big worlds made in regions: Settle.cs)
	public bool Ready;         // laid out (big worlds lay a village out when the camera comes near)
	public readonly List<float[]> Log = new();   // what grew after the village was laid out (ways and houses), replayed on load
}

public partial class Villages
{
	public static readonly string[] Names = { "Dalwijk", "Hoogveld", "Meerhaven", "Dennenburg", "Steenrijk", "Valkendal", "Wolkentop", "Rietmeer", "Molendorp", "Beekhuizen", "Lindeloo", "Zonnedal", "Eikenrode", "Klaverveen", "Hazelbroek", "Bergen", "Wilgendaal", "Heidegoor", "Ganzenmeer", "Rozendaal", "Mosveld", "Elzenhoek", "Kievitsdal", "Berkelhout", "Vossenberg", "Sterrenwoud", "Duivenrode", "Lisserbroek",
		"Akkerwoude", "Brakel", "Dorrewaard", "Eemhoven", "Haverkamp", "Holtrijk", "Iependal", "Kraaienhorst", "Leeuwenrade", "Moerkerke", "Nijenstede", "Olmenhof", "Paddeveld", "Reigersbos", "Schoonloo", "Tolhuizen", "Uilenburg", "Veenhuizen", "Wezelrade", "Zwanenwater", "Appelscha", "Bosdorp", "Distelrode", "Esdonk", "Hertenkamp", "Lariksveld", "Meidoorn", "Notendaal", "Ossenwaard", "Spechtenrade", "Vinkeveld" };
	public static readonly (string name, float need)[] Levels = { ("Hamlet", 0), ("Village", 100), ("Town", 300) };
	// the web's house types (R.houseDefs with KIT_OF, KIT.plots, KIT_GATE): 0 cottage, 1 shop, 2 farmhouse, 3 church, 4 tavern, 5 cottage
	public static readonly HouseDef[] Defs =
	{
		D("cottage", -7.75f, 7.75f, -9.45f, 7.8f, 0, "Cottage"), D("shop", -6.6f, 9.3f, -10.0f, 6.0f, -0.4f, "Shop"), D("farmhouse", -12.9f, 10.9f, -13.2f, 6.6f, 0.3f, "Farmhouse"),
		D("church", -12.6f, 12.6f, -14.5f, 12.6f, 0, "Church"), D("tavern", -8.9f, 8.8f, -13.1f, 6.2f, 0, "Inn"), D("cottage", -7.75f, 7.75f, -9.45f, 7.8f, 0, "Cottage"),
	};
	static HouseDef D(string k, float x0, float x1, float z0, float z1, float gx, string name) =>
		new() { Kit = k, X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Gx = gx, Name = name, R = new[] { (x0, z0), (x1, z0), (x1, z1), (x0, z1) }.Max(q => MathF.Sqrt(q.Item1 * q.Item1 + q.Item2 * q.Item2)) };
	static readonly (int v, float w)[] HouseW = { (0, 0.3f), (1, 0.22f), (2, 0.14f), (4, 0.08f), (5, 0.26f) };

	public readonly List<Village> List = new();
	public readonly List<House> Houses = new();
	public readonly List<(float x, float z, float r)> Clear = new();   // no trees here (squares, around houses)
	public readonly List<House> Building = new();
	public float Size = 2.5f, People = 1;
	public event Action<Rect2I> Levelled;          // cells whose ground changed (redraw the terrain there)
	public event Action<House> HouseAdded;         // a new building site (trees go, the view adds it)
	public event Action<House> HouseDone;          // a site became a house
	public event Action<Village, int> LevelUp;     // a village reached a level
	public event Action<Village> Changed;          // streets or houses of this village (null: of all) changed: redraw
	public Func<float, float, bool> OnTrack = (x, z) => false;
	Terrain T; WorldParams P; double now, growT;

	// ---- where things are: villages by 512 m cells (over their reach), houses by 64 m cells; the world-wide scans (every house for
	// every plot, every village for every tree and tuft of grass) were far too slow for big worlds
	const float VC = 512, HC = 64;
	readonly Dictionary<(int, int), List<Village>> vcells = new(); readonly Dictionary<Village, (int, int, int, int)> vreg = new();
	readonly Dictionary<(int, int), List<House>> hcells = new();
	void Reg(Village v)
	{
		float r = v.R + 130; var b = ((int)MathF.Floor((v.X - r) / VC), (int)MathF.Floor((v.Z - r) / VC), (int)MathF.Floor((v.X + r) / VC), (int)MathF.Floor((v.Z + r) / VC));
		if (vreg.TryGetValue(v, out var o)) { if (o == b) return; Unreg(v); }
		vreg[v] = b; for (int j = b.Item2; j <= b.Item4; j++) for (int i = b.Item1; i <= b.Item3; i++) { if (!vcells.TryGetValue((i, j), out var l)) vcells[(i, j)] = l = new(); l.Add(v); }
	}
	internal void Put(Village v) { List.Add(v); Reg(v); }   // (tests)
	void Unreg(Village v) { if (!vreg.Remove(v, out var b)) return; for (int j = b.Item2; j <= b.Item4; j++) for (int i = b.Item1; i <= b.Item3; i++) if (vcells.TryGetValue((i, j), out var l)) l.Remove(v); }
	/// the villages whose reach (R + 130 m) may come within r of (x, z)
	public List<Village> VillagesNear(float x, float z, float r)
	{
		var o = new List<Village>();
		for (int j = (int)MathF.Floor((z - r) / VC); j <= (int)MathF.Floor((z + r) / VC); j++) for (int i = (int)MathF.Floor((x - r) / VC); i <= (int)MathF.Floor((x + r) / VC); i++)
				if (vcells.TryGetValue((i, j), out var l)) foreach (var v in l) if (!o.Contains(v)) o.Add(v);
		return o;
	}
	void AddH(House h) { var k = ((int)MathF.Floor(h.X / HC), (int)MathF.Floor(h.Z / HC)); if (!hcells.TryGetValue(k, out var l)) hcells[k] = l = new(); l.Add(h); }
	/// the houses standing within about r of (x, z) (by cells: callers test the exact distance)
	public IEnumerable<House> HousesNear(float x, float z, float r)
	{
		for (int j = (int)MathF.Floor((z - r) / HC); j <= (int)MathF.Floor((z + r) / HC); j++) for (int i = (int)MathF.Floor((x - r) / HC); i <= (int)MathF.Floor((x + r) / HC); i++)
				if (hcells.TryGetValue((i, j), out var l)) foreach (var h in l) yield return h;
	}
	int growI;

	// ---- the ground
	float H(float x, float z) => T.SampleH(x, z);
	bool Wet(float x, float z) { var w = T.SampleWater(x, z); return w.presence > 0 && w.surface > H(x, z) - 0.6f; }
	bool Track(float x, float z)
	{
		return T.G.MaskAt(x, z) > 0 || OnTrack(x, z);
	}

	static float SegDist(Vector4 sg, float x, float z, out float px, out float pz)
	{
		float ex = sg.Z - sg.X, ez = sg.W - sg.Y, ll = MathF.Max(ex * ex + ez * ez, 1e-6f), t = Math.Clamp(((x - sg.X) * ex + (z - sg.Y) * ez) / ll, 0, 1);
		px = sg.X + ex * t; pz = sg.Y + ez * t; return MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
	}
	static float SegDist(Vector4 sg, float x, float z) => SegDist(sg, x, z, out _, out _);

	// ---- laying out
	public void Generate(Terrain t, WorldParams p)
	{
		T = t; P = p; List.Clear(); Houses.Clear(); Clear.Clear(); Building.Clear(); vcells.Clear(); vreg.Clear(); hcells.Clear();
		var rng = new Random(p.seed * 31 + 77); float Rnd() => (float)rng.NextDouble();
		float W = T.W; int want = (int)MathF.Round(W <= 8192 ? p.villages * MathF.Max(1, W / 4096) : p.villages * 2 * (W / 8192) * (W / 8192)); Size = p.villageSize;   // over 8 km: as many per km² as an 8 km world
		if (want <= 0) return;
		// village sites: flat, low, dry, near water, apart
		var cand = new List<(float x, float z, float s)>();
		int tries = (int)MathF.Round(2600 * MathF.Max(1, W * W / (4096f * 4096f)));
		float top = p.maxHeight;
		float H(float x, float z) => T.SampleH(x, z, T.H);
		bool WetC(float x, float z) { var w = T.SampleWater(x, z, plan: true); return w.presence > 0 && w.surface > H(x, z) - 0.6f; }   // the coarse map: a site is chosen at its scale (the fine ground is made only where needed)
		void Look(Func<float> Rnd, List<(float x, float z, float s)> cand)
		{
			float x = 170 + Rnd() * (W - 340), z = 170 + Rnd() * (W - 340), h = H(x, z);
			if (h > top * 0.5f || WetC(x, z) || (T.Sea != null && h < T.Sea + 1.5f)) return;
			float mn = h, mx = h; bool ok = true;
			for (int a = 0; a < 8; a++) { float xx = x + MathF.Cos(a * 0.785f) * 48, zz = z + MathF.Sin(a * 0.785f) * 48, hh = H(xx, zz); mn = MathF.Min(mn, hh); mx = MathF.Max(mx, hh); if (WetC(xx, zz)) ok = false; }
			if (!ok || mx - mn > 16) return;
			int nearW = 0; for (int a = 0; a < 12; a++) if (WetC(x + MathF.Cos(a * 0.52f) * 120, z + MathF.Sin(a * 0.52f) * 120)) { nearW = 1; break; }
			cand.Add((x, z, (11 - (mx - mn)) / 11 + nearW * 0.7f + (1 - h / MathF.Max(top, 1)) * 0.6f + Rnd() * 0.7f));
		}
		if (T.Land == null) for (int k = 0; k < tries; k++) Look(Rnd, cand);
		else   // (a big new world: 2.6 million places looked at, on all workers, each part with its own dice)
		{
			const int Part = 8192; var part = new List<(float x, float z, float s)>[(tries + Part - 1) / Part]; Jobs.For(part.Length, q => { var o = part[q] = new(); var r = new Random(unchecked(p.seed * 31 + 77 + q * 104729)); float R1() => (float)r.NextDouble(); for (int k = 0; k < Part; k++) Look(R1, o); }); foreach (var o in part) cand.AddRange(o);
		}
		cand.Sort((a, b) => b.s.CompareTo(a.s)); float spacing = 320 * MathF.Sqrt(Size);
		var near = new Dictionary<(int, int), List<Village>>();   // the villages by spacing-sized cells (the test was every village against every site)
		foreach (var c in cand)
		{
			if (List.Count >= want) break;
			int ci = (int)(c.x / spacing), cj = (int)(c.z / spacing); bool close = false;
			for (int b = cj - 1; b <= cj + 1 && !close; b++) for (int a = ci - 1; a <= ci + 1 && !close; a++) if (near.TryGetValue((a, b), out var lv)) close = lv.Any(v => new Vector2(v.X - c.x, v.Z - c.z).Length() < spacing);
			if (close) continue;
			if (!near.TryGetValue((ci, cj), out var cell)) near[(ci, cj)] = cell = new();
			List.Add(new Village { Id = List.Count + 1, X = c.x, Z = c.z, Dir = Rnd() * MathF.PI, Name = NameOf(List.Count, p.seed), R = (42 + Rnd() * 30) * Size }); cell.Add(List[^1]); Reg(List[^1]);
		}
		Lazy = List.Count > 64;   // big worlds: villages are laid out when the camera comes near (Ensure)
		var swl = System.Diagnostics.Stopwatch.StartNew(); if (!Lazy) foreach (var v in List) LayOut(v, rng); Log.Info($"villages: {List.Count} sites from {cand.Count} candidates; layouts {swl.ElapsedMilliseconds} ms");
		Log.Info($"villages: {List.Count} laid out ({Houses.Count} houses: {string.Join(", ", List.Select(v => $"{v.Name} {v.Plan} {v.Houses.Count}"))})");
	}

	static string NameOf(int i, int seed)
	{
		int L = Names.Length; string b = Names[((i + seed) % L + L) % L]; int r = i / L;
		return r > 0 ? new[] { "Groot-", "Klein-", "Oud-", "Nieuw-", "Hoog-", "Laag-" }[(r - 1) % 6] + b : b;
	}

	/// takes a village off the map (checks)
	public void Remove(Village v) { foreach (var h in v.Houses) { Houses.Remove(h); foreach (var l in hcells.Values) l.Remove(h); } List.Remove(v); Unreg(v); Changed?.Invoke(v); }

	/// a site found by hand (checks): lays a village out there
	public Village Found(Terrain t, WorldParams p, float x, float z, int seed = 1)
	{
		T = t; P = p; Size = p.villageSize;
		var v = new Village { Id = List.Count + 1, X = x, Z = z, Dir = 0.4f, Name = NameOf(List.Count, p.seed), R = 55 * Size }; List.Add(v); Reg(v);
		LayOut(v, new Random(seed)); return v;
	}

	void LayOut(Village v, Random rng)
	{
		float Rnd() => (float)rng.NextDouble();
		v.R0 = v.R;
		float fall; { float mn = 1e9f, mx = -1e9f; for (int a = 0; a < 12; a++) foreach (float r in new[] { 20f, 45f }) { float h = H(v.X + MathF.Cos(a * 0.5236f) * r, v.Z + MathF.Sin(a * 0.5236f) * r); mn = MathF.Min(mn, h); mx = MathF.Max(mx, h); } fall = mx - mn; }
		float gx = H(v.X + 25, v.Z) - H(v.X - 25, v.Z), gz = H(v.X, v.Z + 25) - H(v.X, v.Z - 25);
		v.UpA = MathF.Sqrt(gx * gx + gz * gz) > 1.5f ? MathF.Atan2(gz, gx) : null;
		{ float r = Rnd(); v.Plan = fall > 11 && v.UpA != null ? "hill" : r < 0.45f ? "cluster" : r < 0.72f ? "green" : "street"; }
		if (v.Plan == "hill") v.Dir = v.UpA.Value + MathF.PI / 2;
		var d = new Vector2(MathF.Cos(v.Dir), MathF.Sin(v.Dir)); var nn = new Vector2(-d.Y, d.X);
		float plR = (10 + 5 * MathF.Sqrt(Size)) * (v.Plan == "cluster" ? 0.8f + Rnd() * 0.3f : v.Plan == "green" ? 1 : 0.75f);
		List<Vector2> Lay(Vector2 p0, float a, float len, float w, float maxG = 0, float meander = 0.12f)
		{
			var pts = LayWay(v, p0, a, len, rng, null, maxG, meander); if (pts != null) AddWay(v, pts, w, true); return pts;
		}
		var c0 = new Vector2(v.X, v.Z);
		if (v.Plan == "green")
		{
			float Lg = 26 + 8 * Size, Wg = 21; v.Green = new[] { v.X, v.Z, v.Dir, Lg, Wg };
			for (int e = -1; e <= 1; e += 2)
			{
				var pts = new List<Vector2>();
				for (int k = 0; k <= 8; k++) { float t = k / 8f, o = e * Wg * MathF.Sin(MathF.PI * t) + (Rnd() - 0.5f) * 1.2f, ax = -Lg + 2 * Lg * t; pts.Add(c0 + d * ax + nn * o); }
				if (pts.All(q => !Wet(q.X, q.Y))) AddWay(v, pts, 1.6f, true);
			}
			Lay(c0 - d * Lg, v.Dir + MathF.PI, v.R * 0.6f, 1.75f); Lay(c0 + d * Lg, v.Dir, v.R * 0.6f, 1.75f);
		}
		else
		{
			v.Plaza = new Vector3(v.X, v.Z, plR);
			if (v.Plan == "street") { Lay(c0, v.Dir, v.R * 1.15f, 1.75f); Lay(c0, v.Dir + MathF.PI, v.R * 1.15f, 1.75f); Lay(c0, v.Dir + (Rnd() < 0.5f ? 1 : -1) * (1.0f + Rnd() * 0.5f), v.R * 0.4f, 1.4f); }
			else if (v.Plan == "hill")
			{
				Lay(c0, v.Dir, v.R * 0.9f, 1.6f, 0.25f); Lay(c0, v.Dir + MathF.PI, v.R * 0.9f, 1.6f, 0.25f);
				Lay(c0, v.UpA.Value + (Rnd() < 0.5f ? 0.6f : -0.6f), v.R * 0.5f, 1.4f, 0.25f); Lay(c0, v.UpA.Value + MathF.PI + (Rnd() < 0.5f ? 0.5f : -0.5f), v.R * 0.4f, 1.4f, 0.25f);
			}
			else { int k = Rnd() < 0.5f ? 3 : 4; for (int i = 0; i < k; i++) Lay(c0, v.Dir + i * 6.2832f / k + (Rnd() - 0.5f) * 0.7f, v.R * (0.5f + Rnd() * 0.35f), i < 2 ? 1.75f : 1.5f, 0, 0.2f); }
		}
		if (v.Ways.Count == 0) AddWay(v, new List<Vector2> { c0, c0 + d * 20, c0 + d * 40 }, 1.6f, true);
		// on a green the church stands in the middle of it
		if (v.Green != null)
		{
			var def = Defs[3]; float a = MathF.Atan2(d.X, -d.Y); var Q = VRect.Of(v.X, v.Z, a, def); var b = FitsRect(Q, v.Streets, null);
			if (b != null) AddHouse(v, v.X, v.Z, a, 3, Rnd(), b.Value, gen: true, fix: true);
		}
		// church and inn on two corners of the square, facing it
		foreach (var (vt, qx, qy) in new[] { (3, -1, 1), (4, 1, -1) })
		{
			if (vt == 3 && v.Houses.Any(h => h.V == 3)) continue;
			var def = Defs[vt]; float cx = v.Green != null && vt == 4 ? v.X + d.X * (v.Green[3] + 4) : v.X, cz = v.Green != null && vt == 4 ? v.Z + d.Y * (v.Green[3] + 4) : v.Z;
			for (int tr = 0; tr < 14; tr++)
			{
				float rr = (v.Green != null ? 8 : plR) - def.Z0 + 2 + tr * 1.5f;
				float ang = (vt == 3 && v.Plan == "hill" ? v.UpA.Value - v.Dir : vt == 4 && v.Plan == "hill" ? v.UpA.Value - v.Dir + MathF.PI : MathF.Atan2(qy, qx)) + (tr % 2 == 1 ? 0.25f : -0.25f) * tr * 0.5f;
				float ux = MathF.Cos(ang), uz = MathF.Sin(ang), x = cx + (d.X * ux + nn.X * uz) * rr, z = cz + (d.Y * ux + nn.Y * uz) * rr, tx = cx - x, tz = cz - z, tl = MathF.Max(MathF.Sqrt(tx * tx + tz * tz), 1e-3f);
				float a = MathF.Atan2(tx / tl, -tz / tl); var Q = VRect.Of(x, z, a, def); var b = FitsRect(Q, v.Streets, null); if (b == null) continue;
				var h = AddHouse(v, x, z, a, vt, Rnd(), b.Value, gen: true, fix: true);
				v.Ways.Add(new Way { P = new() { h.Front, new Vector2(v.X + (x - v.X) * 0.55f, v.Z + (z - v.Z) * 0.55f) }, W = 1.2f });
				break;
			}
		}
		if (!v.Houses.Any(h => h.V == 3)) GrowHouse(v, rng, gen: true, vt: 3, fix: true);
		int n0 = (int)MathF.Round((3 + Rnd() * 2) * MathF.Pow(Size, 1.2f)), got = 0, lanes = 0;
		for (int k = 0; k < n0 * 2 && got < n0; k++) { if (GrowHouse(v, rng, gen: true) != null) got++; else if (lanes++ < 2) NewLane(v, rng, true); else break; }
		v.N0 = got;
		Clear.Add((v.X, v.Z, v.R * 0.55f)); v.ClearR = v.R * 0.55f;
		v.R = MathF.Max(v.R, v.Houses.Count == 0 ? 0 : v.Houses.Max(h => new Vector2(h.X - v.X, h.Z - v.Z).Length() + h.R));
		v.GenHouses = v.Houses.Count; v.GenWays = v.Ways.Count; v.Ready = true; Reg(v);
	}

	/// a street from p0 in steps of 10 m, turning a little toward the flattest way (and toward `toward`); stops at water, track,
	/// plots and other streets
	List<Vector2> LayWay(Village v, Vector2 p0, float h0, float len, Random rng, Vector2? toward = null, float maxG = 0, float mea = 0.12f)
	{
		float Rnd() => (float)rng.NextDouble();
		const float st = 10; var pts = new List<Vector2> { p0 }; if (maxG <= 0) maxG = v.Plan == "hill" ? 0.25f : 0.2f;
		float ph = Rnd() * 6.28f, h = h0, x = p0.X, z = p0.Y; var oth = NearSegs(x, z, len + 40);
		for (int k = 0; k < (int)MathF.Ceiling(len / st); k++)
		{
			(float x, float z, float a)? best = null; float bc = 1e9f;
			foreach (float dh in new[] { -0.3f, -0.15f, 0, 0.15f, 0.3f })
			{
				float a = h + dh + (Rnd() - 0.5f) * 0.08f, nx = x + MathF.Cos(a) * st, nz = z + MathF.Sin(a) * st;
				if (nx < 40 || nz < 40 || nx > T.W - 40 || nz > T.W - 40) continue;
				bool bad = false;
				for (int q = 1; q <= 4 && !bad; q++)
				{
					float qx = x + (nx - x) * q / 4, qz = z + (nz - z) * q / 4;
					if (Wet(qx, qz) || Track(qx, qz)) { bad = true; break; }
					foreach (var hh in HousesNear(qx, qz, 32)) if (!hh.Gone && MathF.Abs(hh.X - qx) < 32 && MathF.Abs(hh.Z - qz) < 32 && hh.Rect.In(qx, qz, 1.2f)) { bad = true; break; }
				}
				if (!bad && k >= 1) foreach (var sg in oth) if (SegDist(sg.s, nx, nz) < (k == 1 ? 8 : 20)) { bad = true; break; }
				if (!bad && v.Plaza != null && k >= 1 && new Vector2(nx - v.Plaza.Value.X, nz - v.Plaza.Value.Y).Length() < v.Plaza.Value.Z + 2) bad = true;
				if (bad) continue;
				float dy = MathF.Abs(H(nx, nz) - H(x, z)); if (dy / st > maxG) continue;
				float c = dy * 1.2f + MathF.Abs(dh - mea * MathF.Sin(k * 0.9f + ph)) * 2 + (toward != null ? -(MathF.Cos(a) * toward.Value.X + MathF.Sin(a) * toward.Value.Y) * 0.7f : 0) + Rnd() * 0.45f;
				if (c < bc) { bc = c; best = (nx, nz, a); }
			}
			if (best == null) break;
			x = best.Value.x; z = best.Value.z; h = best.Value.a; pts.Add(new Vector2(x, z));
		}
		return pts.Count >= 3 ? pts : null;
	}

	Way AddWay(Village v, List<Vector2> pts, float w, bool gen)
	{
		var way = new Way { P = pts, W = w }; v.Ways.Add(way);
		for (int i = 0; i + 1 < pts.Count; i++) v.Streets.Add(new Vector4(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y));
		if (!gen) { v.Log.Add(new[] { 0f, w }.Concat(pts.SelectMany(q => new[] { q.X, q.Y })).ToArray()); Changed?.Invoke(v); }
		return way;
	}

	/// street segments near a point (all villages), with their village
	List<(Vector4 s, Village v)> NearSegs(float x, float z, float r)
	{
		var o = new List<(Vector4, Village)>();
		foreach (var v in VillagesNear(x, z, r + 70)) { if (new Vector2(v.X - x, v.Z - z).Length() > v.R + r + 200) continue; foreach (var sg in v.Streets) if (SegDist(sg, x, z) <= r) o.Add((sg, v)); }
		return o;
	}

	/// what pulls a village: its stations
	public Func<Village, List<(float x, float z, float w)>> Attractors = _ => new();

	/// a new lane: carry a street on past its end, or fork off one, preferring ends that lead toward what pulls the village
	Way NewLane(Village v, Random rng, bool gen)
	{
		float Rnd() => (float)rng.NextDouble();
		var att = Attractors(v); float R0 = v.R0 > 0 ? v.R0 : v.R; (List<Vector2> pts, float sc)? best = null;
		for (int t = 0; t < 14; t++)
		{
			if (v.Ways.Count == 0) break; var W2 = v.Ways[(int)(Rnd() * v.Ways.Count) % v.Ways.Count]; int n = W2.P.Count; if (n < 2) continue; int i; float h0;
			if (Rnd() < 0.55f) { i = n - 1; var a = W2.P[n - 2]; var b = W2.P[n - 1]; h0 = MathF.Atan2(b.Y - a.Y, b.X - a.X); }
			else
			{
				i = 1 + (int)(Rnd() * (n - 1)); i = Math.Min(i, n - 1); var a = W2.P[i - 1]; var b = W2.P[i]; float hs = MathF.Atan2(b.Y - a.Y, b.X - a.X), th = 0.6f + Rnd() * 0.6f;
				float Out(float hh) => new Vector2(b.X + MathF.Cos(hh) * 30 - v.X, b.Y + MathF.Sin(hh) * 30 - v.Z).Length();
				h0 = (Out(hs + th) > Out(hs - th)) == (Rnd() < 0.8f) ? hs + th : hs - th;
			}
			var p0 = W2.P[i];
			if (v.Plaza != null && new Vector2(p0.X - v.Plaza.Value.X, p0.Y - v.Plaza.Value.Y).Length() < v.Plaza.Value.Z + (i == n - 1 ? 6 : 28)) continue;
			Vector2? toward = null; if (att.Count > 0) { var dv = new Vector2(att[0].x - p0.X, att[0].z - p0.Y); if (dv.Length() > 20) toward = dv.Normalized(); }
			var pts = LayWay(v, p0, h0, 40 + Rnd() * 30, rng, toward); if (pts == null) continue; var e = pts[^1];
			float sc = -new Vector2(e.X - v.X, e.Y - v.Z).Length() / R0 + Rnd() * 0.4f; foreach (var a2 in att) sc += a2.w * MathF.Exp(-new Vector2(a2.x - e.X, a2.z - e.Y).Length() / 90);
			if (best == null || sc > best.Value.sc) best = (pts, sc);
		}
		return best != null ? AddWay(v, best.Value.pts, 1.4f, gen) : null;
	}

	static int ZoneType(float c, float r) => c < 0.55f ? (r < 0.5f ? 1 : r < 0.85f ? 0 : 5) : c < 1.15f ? (r < 0.45f ? 0 : r < 0.62f ? 1 : 5) : (r < 0.45f ? 2 : r < 0.72f ? 0 : 5);
	/// street lamps (the web's addWay and the square): every 20 m along a way, side to side, w + 2.2 m from its middle, and four round
	/// the square; none in water, on the track or on a plot. Worked out again from the ways, so nothing to save.
	public List<Vector3> Lamps(Village v)
	{
		var o = new List<Vector3>(); var rng = new Random(v.Id * 7919 + 13);
		bool Free(float x, float z) => !Wet(x, z) && !Track(x, z) && !v.Houses.Any(h => !h.Gone && MathF.Abs(h.X - x) < 32 && MathF.Abs(h.Z - z) < 32 && h.Rect.In(x, z, 1.2f));
		if (v.Plaza is Vector3 pl)
			for (int k = 0; k < 4; k++) { float a = k * 1.5708f + 0.785f, x = pl.X + MathF.Cos(a) * (pl.Z + 1.2f), z = pl.Y + MathF.Sin(a) * (pl.Z + 1.2f); if (Free(x, z)) o.Add(new Vector3(x, (float)rng.NextDouble(), z)); }
		foreach (var W in v.Ways)
		{
			float acc = 8; int side = 1;
			for (int i = 1; i < W.P.Count; i++)
			{
				var d = W.P[i] - W.P[i - 1]; float L = Math.Max(d.Length(), 1e-3f); acc += L; if (acc < 20) continue; acc = 0;
				float x = W.P[i].X - d.Y / L * (W.W + 2.2f) * side, z = W.P[i].Y + d.X / L * (W.W + 2.2f) * side; side = -side;
				if (Free(x, z)) o.Add(new Vector3(x, (float)rng.NextDouble(), z));
			}
		}
		return o;
	}

	public int WantHouses(Village v) => Math.Min(v.N0 + (int)MathF.Round(30 * MathF.Pow(Size, 1.3f)), v.N0 + (int)(v.Gp / 8));

	/// the best free plot: close to the square, near what pulls the village, next to neighbours, along streets
	House GrowHouse(Village v, Random rng, bool gen = false, int? vt = null, bool fix = false)
	{
		float Rnd() => (float)rng.NextDouble();
		float R0 = v.R0 > 0 ? v.R0 : v.R; int nH = v.Houses.Count(h => !h.Gone); float maxD = R0 * (1.1f + 0.06f * nH) + 50;
		var segs = NearSegs(v.X, v.Z, maxD + 60); var att = Attractors(v);
		var near = HousesNear(v.X, v.Z, maxD + 80).Where(h => !h.Gone && new Vector2(h.X - v.X, h.Z - v.Z).Length() < maxD + 80).ToList();
		var C = new List<(float x, float z, Vector2 sn, int side, float d, float sc)>();
		foreach (var (sg, sv) in segs)
		{
			float L = new Vector2(sg.Z - sg.X, sg.W - sg.Y).Length(); if (L < 4) continue;
			var sd = new Vector2((sg.Z - sg.X) / L, (sg.W - sg.Y) / L); var sn = new Vector2(-sd.Y, sd.X);
			for (float u = 2; u < L - 1.5f; u += 2.5f)
				foreach (int side in new[] { -1, 1 })
				{
					float x = sg.X + sd.X * u, z = sg.Y + sd.Y * u, d = new Vector2(x - v.X, z - v.Z).Length(); if (d > maxD) continue;
					float fx = x + sn.X * side * 5, fz = z + sn.Y * side * 5; bool taken = false;
					foreach (var h in near) if (MathF.Abs(h.X - fx) < 26 && MathF.Abs(h.Z - fz) < 26 && h.Rect.In(fx, fz, 1)) { taken = true; break; }
					if (taken) continue;
					float sc = -d / R0 * 1.1f + Rnd() * 0.5f + (sv == v ? 0.25f : 0); foreach (var a in att) sc += a.w * MathF.Exp(-new Vector2(a.x - x, a.z - z).Length() / 70);
					int nb = 0; foreach (var h in v.Houses) if (!h.Gone && MathF.Abs(h.X - x) < 32 && MathF.Abs(h.Z - z) < 32) nb++; sc += Math.Min(nb, 5) * 0.12f;
					C.Add((x, z, sn, side, d, sc));
				}
		}
		C.Sort((a, b) => b.sc.CompareTo(a.sc)); int tries = 0; var streets = segs.Select(q => q.s).ToList();
		foreach (var c in C)
		{
			if (tries++ > 420) break;
			int t = vt ?? ZoneType(c.d / R0, Rnd()); var def = Defs[t]; float a = MathF.Atan2(-c.side * c.sn.X, c.side * c.sn.Y);
			foreach (float dz in new[] { 0f, 1.5f, 3.2f })
			{
				float off = -def.Z0 + 2.4f + dz, x = c.x + c.sn.X * c.side * off, z = c.z + c.sn.Y * c.side * off;
				var b = FitsRect(VRect.Of(x, z, a, def), streets, v); if (b != null) return AddHouse(v, x, z, a, t, Rnd(), b.Value, gen, fix);
			}
		}
		return null;
	}

	/// can a plot go here: inside the map, not on other plots, water, track, streets or a square; not too steep. Its levelled height.
	float? FitsRect(VRect Q, List<Vector4> streets, Village v)
	{
		var cq = Q.Corners(); foreach (var p in cq) if (p.X < 25 || p.Y < 25 || p.X > T.W - 25 || p.Y > T.W - 25) return null;
		foreach (var h in HousesNear(Q.X, Q.Z, 45)) if (!h.Gone && MathF.Abs(h.X - Q.X) < 45 && MathF.Abs(h.Z - Q.Z) < 45 && VRect.Hit(Q, h.Rect)) return null;
		float mn = 1e9f, mx = -1e9f;
		for (int i = 0; i <= 5; i++) for (int j = 0; j <= 5; j++)
			{
				var p = Q.W(Q.X0 + (Q.X1 - Q.X0) * i / 5, Q.Z0 + (Q.Z1 - Q.Z0) * j / 5); float hh = H(p.X, p.Y); mn = MathF.Min(mn, hh); mx = MathF.Max(mx, hh);
				if (Wet(p.X, p.Y) || Track(p.X, p.Y) || (T.Sea != null && hh < T.Sea + 0.8f)) return null;
			}
		if (mx - mn > (v != null && v.Plan == "hill" ? 6.5f : 5)) return null;
		foreach (var st in streets)
		{
			if (SegDist(st, Q.X, Q.Z) > 40) continue; float L = new Vector2(st.Z - st.X, st.W - st.Y).Length(); int n = (int)MathF.Ceiling(L / 1.5f);
			for (int k = 0; k <= n; k++) if (Q.In(st.X + (st.Z - st.X) * k / n, st.Y + (st.W - st.Y) * k / n, 1.0f)) return null;
		}
		foreach (var u in List)
		{
			if (u.Plaza != null) { var pz = u.Plaza.Value; if (Q.In(pz.X, pz.Y, pz.Z) || cq.Any(p => new Vector2(p.X - pz.X, p.Y - pz.Y).Length() < pz.Z + 1)) return null; }
		}
		return (mn + mx) / 2;
	}

	House AddHouse(Village v, float x, float z, float a, int vt, float hash, float baseY, bool gen, bool fix = false, float prog = -1)
	{
		var def = Defs[vt]; var Q = VRect.Of(x, z, a, def);
		var h = new House { X = x, Z = z, Y = baseY, Rot = a, V = vt, R = def.R, Hash = hash, Vil = v, Rect = Q, Front = Q.W(def.Gx, def.Z0), Fixed = fix };
		if (!gen) h.Prog = prog >= 0 ? prog : 0;
		Houses.Add(h); AddH(h); v.Houses.Add(h); v.R = MathF.Max(v.R, new Vector2(h.X - v.X, h.Z - v.Z).Length() + def.R * 0.5f); Reg(v);
		// a path from the gate to the nearest street
		float bd = 1e9f; Vector2? to = null;
		foreach (var (sg, _) in NearSegs(h.Front.X, h.Front.Y, 60)) { float dd = SegDist(sg, h.Front.X, h.Front.Y, out float px, out float pz); if (dd < bd) { bd = dd; to = new Vector2(px, pz); } }
		if (to != null && bd > 0.5f) v.Ways.Add(new Way { P = new() { h.Front, to.Value }, W = 0.6f });
		Level(h, baseY);
		if (!gen)
		{
			if (prog < 0) v.Log.Add(new[] { 1f, x, z, a, vt, hash });
			if (h.Prog < 1) Building.Add(h);
			HouseAdded?.Invoke(h); Changed?.Invoke(v);
		}
		return h;
	}

	/// the ground under a plot made level (generated and current heights, so the earthworks of track keep it)
	void Level(House hs, float y)
	{
		if (deferred != null) { deferred.Add((hs, y)); return; }   // a layout on a worker: done when it is committed
		var Q = hs.Rect; float inner = MathF.Max(1.5f, T.G.cs * 1.1f);
		int N = T.G.N; float cs = T.G.cs, x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
		foreach (var p in Q.Corners()) { x0 = MathF.Min(x0, p.X); x1 = MathF.Max(x1, p.X); z0 = MathF.Min(z0, p.Y); z1 = MathF.Max(z1, p.Y); }
		float rim = inner + 5; int i0 = Math.Max(0, (int)MathF.Floor((x0 - rim) / cs)), i1 = Math.Min(N - 1, (int)MathF.Ceiling((x1 + rim) / cs)), j0 = Math.Max(0, (int)MathF.Floor((z0 - rim) / cs)), j1 = Math.Min(N - 1, (int)MathF.Ceiling((z1 + rim) / cs));
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				float px = (i + 0.5f) * cs, pz = (j + 0.5f) * cs;
				// inside (with 1.5 m) level; a soft 4 m skirt round it eases into the land
				float m = Q.In(px, pz, inner) ? 1 : Q.In(px, pz, inner + 4) ? 0.5f : 0; if (m == 0) continue;
				// a neighbour's plot keeps its own level
				bool other = false; foreach (var o in HousesNear(px, pz, 30)) if (o != hs && !o.Gone && MathF.Abs(o.X - px) < 30 && MathF.Abs(o.Z - pz) < 30 && o.Rect.In(px, pz, m < 1 ? inner : 1)) { other = true; break; }
				if (other) continue;
				if (m < 1) { float e = inner; while (e < inner + 4 && !Q.In(px, pz, e)) e += 0.5f; m = 1 - (e - inner) / 4; m = Math.Clamp(m, 0, 1); m = m * m * (3 - 2 * m); }
				T.G.Blend(i, j, y, m);
			}
		Levelled?.Invoke(new Rect2I(i0, j0, i1 - i0, j1 - j0));
	}

	/// is a point on a plot, a square or a street (trees and rocks do not stand there)
	public bool Blocks(float x, float z)
	{
		if (!vcells.TryGetValue(((int)MathF.Floor(x / VC), (int)MathF.Floor(z / VC)), out var near)) return false;   // (no list of its own: asked for every plant and tuft)
		foreach (var v in near)
		{
			if (v.ClearR > 0 && MathF.Abs(v.X - x) < v.ClearR && MathF.Abs(v.Z - z) < v.ClearR && new Vector2(v.X - x, v.Z - z).Length() < v.ClearR) return true;
			if (MathF.Abs(v.X - x) > v.R + 120 || MathF.Abs(v.Z - z) > v.R + 120) continue;
			foreach (var h in v.Houses) if (!h.Gone && MathF.Abs(h.X - x) < 30 && MathF.Abs(h.Z - z) < 30 && h.Rect.In(x, z, 2)) return true;
			foreach (var w in v.Ways) for (int i = 0; i + 1 < w.P.Count; i++) if (SegDist(new Vector4(w.P[i].X, w.P[i].Y, w.P[i + 1].X, w.P[i + 1].Y), x, z) < w.W + 1.6f) return true;
		}
		return false;
	}

	// ---- growing while playing
	public void AddGrowth(Village v, float pts)
	{
		v.Gp += pts; int lv = 0; for (int k = 0; k < Levels.Length; k++) if (v.Gp >= Levels[k].need) lv = k;
		if (lv > v.Level) { v.Level = lv; LevelUp?.Invoke(v, lv); } else v.Level = lv;
	}

	public Village Nearest(float x, float z, float maxD = 420)
	{
		Village best = null; float bd = maxD;
		foreach (var v in maxD <= 4000 ? VillagesNear(x, z, maxD) : List) { float d = new Vector2(v.X - x, v.Z - z).Length(); if (d < bd) { bd = d; best = v; } }
		return best;
	}

	/// game time passes: building sites progress; now and then a village that has earned more houses starts one
	public void Step(double dt)
	{
		now += dt;
		for (int i = Building.Count - 1; i >= 0; i--)
		{
			var h = Building[i]; h.Prog = MathF.Min(1, h.Prog + (float)dt / (h.V == 2 ? 75 : 55)); if (h.Gone) h.Prog = 1;
			if (h.Prog >= 1) { Building.RemoveAt(i); if (!h.Gone) HouseDone?.Invoke(h); }
		}
		growT -= dt; if (growT > 0 || List.Count == 0) return;
		growI = (growI + 1) % List.Count; if (growI == 0) growT = 1.5;
		var v = List[growI]; if (!v.Ready || v.NextTry > now) return;
		int n = v.Houses.Count(h => !h.Gone && !h.Fixed), want = WantHouses(v), nb = Building.Count(h => h.Vil == v);
		if (n >= want || nb >= Math.Clamp((int)MathF.Ceiling((want - n) / 4f), 1, 4)) return;
		var rng = new Random(unchecked(v.Id * 7919 + (int)(now * 10)));
		var hs = GrowHouse(v, rng);
		if (hs == null && v.IdleLanes < 2 && v.Ways.Count < 4 + n / 3 && NewLane(v, rng, false) != null) { v.IdleLanes++; hs = GrowHouse(v, rng); }
		if (hs != null) v.IdleLanes = 0; else { v.NextTry = now + (v.IdleLanes >= 2 ? 90 : 25); if (v.IdleLanes >= 2) v.IdleLanes = 1; }
	}

	/// track built over houses: they are taken down
	public int TrackChanged(Rect2? area = null)
	{
		if (T?.G == null) return 0; int n = 0; var hit = new HashSet<Village>();
		var hs = area is Rect2 a ? HousesNear(a.Position.X + a.Size.X / 2, a.Position.Y + a.Size.Y / 2, Math.Max(a.Size.X, a.Size.Y) / 2 + 40).Distinct().ToList() : Houses;   // only where the ground changed
		foreach (var h in hs)
		{
			if (h.Gone) continue; bool dug = false;
			for (int i = 0; i <= 4 && !dug; i++) for (int j = 0; j <= 4 && !dug; j++)
				{
					var p = h.Rect.W(h.Rect.X0 + (h.Rect.X1 - h.Rect.X0) * i / 4, h.Rect.Z0 + (h.Rect.Z1 - h.Rect.Z0) * j / 4);
					if (T.G.MaskAt(p.X, p.Y) > 60 || MathF.Abs(T.SampleH(p.X, p.Y) - h.Y) > 1.2f) dug = true;   // on the track, or its cutting or embankment dug the plot
				}
			if (dug) { h.Gone = true; n++; hit.Add(h.Vil); }
		}
		if (n > 0) { Log.Info($"villages: {n} houses taken down for the track"); foreach (var v in hit) Changed?.Invoke(v); }
		return n;
	}

	// ---- big worlds: villages laid out when the camera comes near. On a worker, in a private instance holding a snapshot of the houses
	// round the site and keeping its ground edits back; then committed here (houses indexed, plots levelled, the views told)
	public bool Lazy; List<(House h, float y)> deferred; readonly HashSet<Village> laying = new();
	public event Action<Village> LaidOut;
	public int Laying => laying.Count;
	Random RngOf(Village v) => new(unchecked(P.seed * 31 + 77 + v.Id * 7919));
	/// lay out the villages within r of the camera now (while the world loads)
	public void EnsureNow(float x, float z, float r)
	{
		if (!Lazy) return; int n = 0; SiteNow(x, z, r + 600);
		foreach (var v in VillagesNear(x, z, r)) if (!v.Ready && new Vector2(v.X - x, v.Z - z).Length() < r) { LayOut(v, RngOf(v)); LaidOut?.Invoke(v); n++; }
		if (n > 0) { Log.Info($"villages: {n} laid out round the start"); Changed?.Invoke(null); }
	}
	public void Ensure(float x, float z, float r = 4000)
	{
		if (!Lazy) return; SiteStep(x, z); if (laying.Count >= 2) return;
		foreach (var v in VillagesNear(x, z, r))
		{
			if (v.Ready || T.Land != null && !v.Sited || laying.Contains(v) || new Vector2(v.X - x, v.Z - z).Length() > r) continue;
			laying.Add(v); var s = new Villages { OnTrack = OnTrack, Attractors = Attractors, Size = Size, T = T, P = P, deferred = new() };
			foreach (var h in HousesNear(v.X, v.Z, 900)) s.AddH(h);   // a snapshot: the neighbours' plots stay clear
			var nv = new Village { Id = v.Id, X = v.X, Z = v.Z, Dir = v.Dir, Name = v.Name, R = v.R }; var rng = RngOf(v);
			// (the job also makes the ground round the village: its fields are placed on it next, on the main thread)
			Jobs.Run(() => { try { s.List.Add(nv); s.Reg(nv); s.LayOut(nv, rng); var G = T.G; float rr = nv.R + 340; G.Pages(G.Cell(nv.X - rr), G.Cell(nv.Z - rr), G.Cell(nv.X + rr), G.Cell(nv.Z + rr)).Count(); return nv; } catch (Exception e) { Log.Warn($"village layout {v.Name}: {e.Message}"); return null; } },
				r2 => { laying.Remove(v); if (r2 != null && !v.Ready) Commit(v, r2, s.deferred); });
			if (laying.Count >= 2) break;
		}
	}
	void Commit(Village v, Village nv, List<(House h, float y)> lv)
	{
		v.R = nv.R; v.R0 = nv.R0; v.Plan = nv.Plan; v.Plaza = nv.Plaza; v.Green = nv.Green; v.UpA = nv.UpA; v.Dir = nv.Dir; v.Streets = nv.Streets;
		v.Ways.AddRange(nv.Ways); v.N0 = nv.N0; v.GenHouses = nv.GenHouses; v.GenWays = nv.GenWays; v.ClearR = nv.ClearR;
		foreach (var h in nv.Houses) { h.Vil = v; v.Houses.Add(h); Houses.Add(h); AddH(h); }
		Clear.Add((v.X, v.Z, v.ClearR)); using (Prof.S("c:level")) foreach (var (h, y) in lv) Level(h, y);
		v.Ready = true; Reg(v); using (Prof.S("c:growth")) AddGrowth(v, 0); using (Prof.S("c:laidout")) LaidOut?.Invoke(v);   // (no Changed: the view picks a new village up by itself, redrawing only it)
	}

	// ---- saving: the growth since the layout, replayed on the same generated villages
	public class Saved { public int Id { get; set; } public float Gp { get; set; } public int Trans { get; set; } public List<float[]> Log { get; set; } public List<float> Prog { get; set; } public List<int> Gone { get; set; } }
	public List<Saved> Save() => List.Select(v => new Saved
	{
		Id = v.Id, Gp = v.Gp, Trans = v.Trans, Log = v.Log.ToList(),
		Prog = v.Houses.Where(h => !h.Done).Select(h => (float)v.Houses.IndexOf(h)).SelectMany(i => new[] { i, v.Houses[(int)i].Prog }).ToList(),
		Gone = v.Houses.Where(h => h.Gone).Select(h => v.Houses.IndexOf(h)).ToList(),
	}).ToList();
	public void Load(List<Saved> d)
	{
		if (d == null) return;
		foreach (var s in d)
		{
			var v = List.Find(q => q.Id == s.Id); if (v == null) continue;
			if (!v.Ready) { if (s.Gp == 0 && s.Trans == 0 && (s.Log == null || s.Log.Count == 0)) continue; SiteNow(new[] { v }); LayOut(v, RngOf(v)); LaidOut?.Invoke(v); }   // a village with a history is laid out now
			v.Gp = s.Gp; v.Trans = s.Trans; AddGrowth(v, 0);
			foreach (var e in s.Log ?? new())
			{
				if (e.Length >= 6 && e[0] == 0) { var pts = new List<Vector2>(); for (int i = 2; i + 1 < e.Length; i += 2) pts.Add(new Vector2(e[i], e[i + 1])); AddWay(v, pts, e[1], true); v.Log.Add(e); }
				else if (e.Length >= 6 && e[0] == 1)
				{
					var def = Defs[(int)e[4]]; var Q = VRect.Of(e[1], e[2], e[3], def); float mn = 1e9f, mx = -1e9f;
					foreach (var p in Q.Corners()) { float hh = H(p.X, p.Y); mn = MathF.Min(mn, hh); mx = MathF.Max(mx, hh); }
					AddHouse(v, e[1], e[2], e[3], (int)e[4], e[5], (mn + mx) / 2, gen: false, prog: 1); v.Log.Add(e);
				}
			}
			if (s.Prog != null) for (int i = 0; i + 1 < s.Prog.Count; i += 2) { int k = (int)s.Prog[i]; if (k < v.Houses.Count) { v.Houses[k].Prog = s.Prog[i + 1]; if (!Building.Contains(v.Houses[k])) Building.Add(v.Houses[k]); } }
			if (s.Gone != null) foreach (int k in s.Gone) if (k < v.Houses.Count) v.Houses[k].Gone = true;
		}
		Changed?.Invoke(null);
	}
}
