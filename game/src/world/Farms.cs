using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Fields, farms and sawmills (the web's life.js fields, Life.UPG farm and saw, Goods.src): every village has fields round it from the
// start (wheat, ploughed land, pasture, tulips, maize, rapeseed: the web's six crops), pastures fenced with cows, sheep and horses.
// Two village upgrades: Farming (once a village, after 40 people carried: a farmstead and a grain tower on a levelled plot; produce
// gathers at stations within 650 m and grain at the station by the grain tower) and a Sawmill (after 15 carried: a water mill by a brook
// in the woods with log piles; timber at its station). Fields follow from the seed (not saved); the farms and sawmills are saved.
public class Farms
{
	public class Field { public float X, Z, HX, HZ, A, Seed; public int Crop; public Village V; }
	public class Animal { public string Kind; public float X, Z, H, T, Tx, Tz; public Field F; public bool Walk; }
	public class Site { public string Kind; public Village V; public float X, Z, Y, Rot; }   // farm or sawmill
	public readonly List<Field> Fields = new(); public readonly List<Animal> Animals = new(); public readonly List<Site> Sites = new();
	public Terrain T; public Villages Vil; public Money Money; public Action<string> Say = _ => { };
	public Func<float, float, bool> OnTrack = (x, z) => false; public Action<Rect2I> Levelled; public Action<Rect2> Cleared;
	public const int FarmTrans = 40, SawTrans = 15; public const double FarmCost = 1, SawCost = 1;   // the web's: €1 for now
	readonly Random rnd = new(41); float R() => (float)rnd.NextDouble();

	/// sand: shores and the sea coast (the terrain shader's rule), no place for a farmyard or a mill
	bool Sand(float x, float z) { int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1); return (T.Data != null && T.Data[(j * T.N + i) * 4 + 2] > 90) || (T.Sea is float sl && T.SampleH(x, z) < sl + 5); }
	public Func<float, float, float, int> TreesNear = (x, z, r) => 0;   // the trees standing (the game's props)
	bool Wet(float x, float z) { var w = T.SampleWater(x, z); return w.presence > 0.5f && w.surface > T.SampleH(x, z) + 0.3f; }   // water standing on the ground (not a film of run-off)
	// the fields by 256 m cells (FieldAt is asked for every plant and grass tuft; scanning every field of a big world was far too slow)
	const float FC = 256; readonly Dictionary<(int, int), List<Field>> fcells = new();
	void AddField(Field f)
	{
		Fields.Add(f); float r = f.HX + f.HZ;
		for (int j = (int)MathF.Floor((f.Z - r) / FC); j <= (int)MathF.Floor((f.Z + r) / FC); j++) for (int i = (int)MathF.Floor((f.X - r) / FC); i <= (int)MathF.Floor((f.X + r) / FC); i++)
			{ if (!fcells.TryGetValue((i, j), out var l)) fcells[(i, j)] = l = new(); l.Add(f); }
	}
	IEnumerable<Field> FieldsNear(float x, float z, float r)
	{
		var seen = new HashSet<Field>();
		for (int j = (int)MathF.Floor((z - r) / FC); j <= (int)MathF.Floor((z + r) / FC); j++) for (int i = (int)MathF.Floor((x - r) / FC); i <= (int)MathF.Floor((x + r) / FC); i++)
				if (fcells.TryGetValue((i, j), out var l)) foreach (var f in l) if (seen.Add(f)) yield return f;
	}
	public Field FieldAt(float x, float z)
	{
		if (!fcells.TryGetValue(((int)MathF.Floor(x / FC), (int)MathF.Floor(z / FC)), out var l)) return null;
		foreach (var f in l) { float dx = x - f.X, dz = z - f.Z; if (MathF.Abs(dx) > f.HX + f.HZ || MathF.Abs(dz) > f.HX + f.HZ) continue; float c = MathF.Cos(f.A), s = MathF.Sin(f.A), lx = c * dx + s * dz, lz = -s * dx + c * dz; if (MathF.Abs(lx) < f.HX && MathF.Abs(lz) < f.HZ) return f; }
		return null;
	}


	/// the fields round every village (the web's field placement; crops by its shares, a quarter pastures)
	public void Generate(int seed, float pastures = 0.25f, float fieldsK = 1, float sizeK = 1)
	{
		Fields.Clear(); fcells.Clear(); Animals.Clear(); var rng = new Random(seed * 577 + 3); float Rn() => (float)rng.NextDouble(); float W = T.W;
		var why = new Dictionary<string, int>(); void Why(string k) => why[k] = why.GetValueOrDefault(k) + 1;
		bool Free(Field f)
		{
			float c = MathF.Cos(f.A), s = MathF.Sin(f.A), mn = 1e9f, mx = -1e9f;
			for (float u = -1; u <= 1; u += 0.5f) for (float w = -1; w <= 1; w += 0.5f)
				{
					float lx = u * f.HX, lz = w * f.HZ, x = f.X + c * lx - s * lz, z = f.Z + s * lx + c * lz; if (x < 20 || z < 20 || x > W - 20 || z > W - 20) { Why("edge"); return false; }
					float h = T.SampleH(x, z); mn = Math.Min(mn, h); mx = Math.Max(mx, h); if (Wet(x, z)) { Why("wet"); return false; } if (OnTrack(x, z)) { Why("track"); return false; } if (T.Cover != null && T.Cover.Shore(x, z, h) > 0.4f) { Why("sand"); return false; }
				}
			if (mx - mn > 9) { Why("steep"); return false; } float rad = MathF.Sqrt(f.HX * f.HX + f.HZ * f.HZ);
			foreach (var o in FieldsNear(f.X, f.Z, rad + 80)) if (new Vector2(o.X - f.X, o.Z - f.Z).Length() < (rad + MathF.Sqrt(o.HX * o.HX + o.HZ * o.HZ)) * 0.72f) { Why("field"); return false; }
			foreach (var h in Vil.HousesNear(f.X, f.Z, rad + 40)) if (!h.Gone && new Vector2(h.X - f.X, h.Z - f.Z).Length() < rad + h.R + 3) { Why("house"); return false; }
			foreach (var v in Vil.VillagesNear(f.X, f.Z, rad)) if (new Vector2(v.X - f.X, v.Z - f.Z).Length() < v.R * 0.8f + rad * 0.6f) { Why("village"); return false; }
			return true;
		}
		float kp = (1 - pastures) / 0.8f; (int c, float w)[] CROPS = { (0, 0.25f * kp), (1, 0.14f * kp), (2, pastures), (3, 0.15f * kp), (4, 0.12f * kp), (5, 0.14f * kp) };
		Pastures = pastures; FieldsK = fieldsK; SizeK = sizeK; freeF = Free; seed0 = seed;
		foreach (var v in Vil.List)
		{
			if (!v.Ready) continue;   // big worlds: fields come with the village's layout (FieldsFor)
			int want = (int)MathF.Round((5 + Rn() * 8) * fieldsK), got = 0;
			for (int at = 0; at < 80 && got < want && Fields.Count < 254; at++)
			{
				float ang = Rn() * 6.283f, dist = v.R + 30 + Rn() * 230;
				var f = new Field { V = v, X = v.X + MathF.Cos(ang) * dist, Z = v.Z + MathF.Sin(ang) * dist, HX = (16 + Rn() * 26) * sizeK, HZ = (12 + Rn() * 18) * sizeK, A = v.Dir + (Rn() < 0.6f ? 0 : MathF.PI / 2) + (Rn() - 0.5f) * 0.3f, Seed = Rn() };
				if (!Free(f)) continue; float r = Rn(), acc = 0; f.Crop = 5; foreach (var (c, w) in CROPS) { acc += w; if (r < acc) { f.Crop = c; break; } }
				AddField(f); got++;
			}
		}
		// animals on the pastures: a herd of one kind each
		foreach (var f in Fields.Where(q => q.Crop == 2))
		{
			float r = Rn(); string kind = r < 0.4f ? "sheep" : r < 0.75f ? "cow" : "horse"; int n = (int)Math.Clamp(f.HX * f.HZ / (kind == "sheep" ? 70 : 140), 2, 14);
			for (int i = 0; i < n; i++) { var (x, z) = InField(f, Rn(), Rn()); Animals.Add(new Animal { Kind = kind, F = f, X = x, Z = z, H = Rn() * 6.28f, T = Rn() * 10, Tx = x, Tz = z }); }
		}
		Log.Info($"farms: {Vil.List.Count} villages, refused {string.Join(", ", why.Select(q => q.Key + " " + q.Value))}; {Fields.Count} fields ({Fields.Count(f => f.Crop == 2)} pastures), {Animals.Count} farm animals");
	}
	float Pastures = 0.25f, FieldsK = 1, SizeK = 1; Func<Field, bool> freeF; int seed0;
	/// a village laid out later (big worlds): its fields and herds, from its own random stream
	public int FieldsFor(Village v)
	{
		if (freeF == null) return 0; var rng = new Random(unchecked(seed0 * 577 + 3 + v.Id * 104729)); float Rn() => (float)rng.NextDouble();
		float kp = (1 - Pastures) / 0.8f; (int c, float w)[] CROPS = { (0, 0.25f * kp), (1, 0.14f * kp), (2, Pastures), (3, 0.15f * kp), (4, 0.12f * kp), (5, 0.14f * kp) };
		int want = (int)MathF.Round((5 + Rn() * 8) * FieldsK), got = 0;
		for (int at = 0; at < 80 && got < want; at++)
		{
			float ang = Rn() * 6.283f, dist = v.R + 30 + Rn() * 230;
			var f = new Field { V = v, X = v.X + MathF.Cos(ang) * dist, Z = v.Z + MathF.Sin(ang) * dist, HX = (16 + Rn() * 26) * SizeK, HZ = (12 + Rn() * 18) * SizeK, A = v.Dir + (Rn() < 0.6f ? 0 : MathF.PI / 2) + (Rn() - 0.5f) * 0.3f, Seed = Rn() };
			if (!freeF(f)) continue; float r = Rn(), acc = 0; f.Crop = 5; foreach (var (c, w) in CROPS) { acc += w; if (r < acc) { f.Crop = c; break; } }
			AddField(f); got++;
			if (f.Crop == 2)
			{
				float r2 = Rn(); string kind = r2 < 0.4f ? "sheep" : r2 < 0.75f ? "cow" : "horse"; int n = (int)Math.Clamp(f.HX * f.HZ / (kind == "sheep" ? 70 : 140), 2, 14);
				for (int i = 0; i < n; i++) { var (x, z) = InField(f, Rn(), Rn()); Animals.Add(new Animal { Kind = kind, F = f, X = x, Z = z, H = Rn() * 6.28f, T = Rn() * 10, Tx = x, Tz = z }); }
			}
		}
		return got;
	}
	static (float, float) InField(Field f, float u, float w) { float lx = (u * 2 - 1) * (f.HX - 3), lz = (w * 2 - 1) * (f.HZ - 3), c = MathF.Cos(f.A), s = MathF.Sin(f.A); return (f.X + c * lx - s * lz, f.Z + s * lx + c * lz); }

	public void Step(float dt)
	{
		foreach (var a in Animals)
		{
			a.T -= dt;
			if (!a.Walk) { if (a.T <= 0) { var (x, z) = InField(a.F, R(), R()); a.Tx = x; a.Tz = z; a.Walk = true; } continue; }
			float dx = a.Tx - a.X, dz = a.Tz - a.Z, d = MathF.Sqrt(dx * dx + dz * dz), sp = a.Kind == "horse" ? 1.2f : 0.6f;
			if (d < 0.5f) { a.Walk = false; a.T = 6 + R() * 20; continue; }
			a.H = MathF.Atan2(dz, dx); a.X += dx / d * Math.Min(d, sp * dt); a.Z += dz / d * Math.Min(d, sp * dt);
		}
	}

	// ---- the upgrades
	public Site FarmOf(Village v) => Sites.FirstOrDefault(s => s.Kind == "farm" && s.V == v);
	public Site SawmillOf(Village v) => Sites.FirstOrDefault(s => s.Kind == "sawmill" && s.V == v);
	public string Offer(Village v, string kind) => kind == "farm" ? (FarmOf(v) != null ? null : v.Level < 1 ? "once it is a village" : v.Trans < FarmTrans ? $"after {FarmTrans - v.Trans} more people carried" : "")
		: (SawmillOf(v) != null ? null : v.Trans < SawTrans ? $"after {SawTrans - v.Trans} more people carried" : "");

	/// a flat spot for a plot of half size r: near the village's fields (farm) or in the woods by a brook (sawmill)
	(float x, float z, float rot)? Spot(Village v, string kind, float r)
	{
		(float x, float z, float rot, float s)? best = null; int[] no = new int[8]; int ok = 0;
		for (int k = 0; k < 2000; k++)
		{
			float a = R() * 6.283f, d = kind == "farm" ? v.R + 60 + R() * 260 : 300 + R() * 900, x = v.X + MathF.Cos(a) * d, z = v.Z + MathF.Sin(a) * d;
			if (x < 80 || z < 80 || x > T.W - 80 || z > T.W - 80) continue;
			float mn = 1e9f, mx = -1e9f; bool bad = false;
			for (float u = -r; u <= r && !bad; u += r / 2) for (float w = -r; w <= r; w += r / 2) { float px = x + u, pz = z + w, h = T.SampleH(px, pz); mn = Math.Min(mn, h); mx = Math.Max(mx, h); int why = Wet(px, pz) ? 1 : Sand(px, pz) ? 2 : OnTrack(px, pz) ? 3 : FieldAt(px, pz) != null ? 4 : Vil.Blocks(px, pz) ? 5 : 0; if (why > 0) { no[why]++; bad = true; break; } }
			if (bad) continue; if (mx - mn > (kind == "farm" ? 10 : 9)) { no[6]++; continue; } ok++; if (Sites.Any(s => new Vector2(s.X - x, s.Z - z).Length() < 120)) continue;
			float score = mx - mn;
			if (kind == "farm") score += Fields.Where(f => f.V == v).Select(f => new Vector2(f.X - x, f.Z - z).Length()).DefaultIfEmpty(400).Min() * 0.02f;
			else
			{
				float forest = Math.Min(1, TreesNear(x, z, 70) / 40f);
				float brook = 999; if (T.Rivers != null) { if (T.Rivers.Nearest(x, z, out float e, out _, out _, out _)) brook = Math.Max(0, e); } else foreach (var st in T.Streams) { float dd = new Vector2(st[0] - x, st[1] - z).Length(); if (dd < brook) brook = dd; }
				score += (1 - forest) * 25 + Math.Max(0, brook - 60) * 0.008f;
			}
			if (best == null || score < best.Value.s) best = (x, z, R() * 6.283f, score);
		}
		Log.Info($"spot for {kind}: {ok} fit; refused wet {no[1]}, sand {no[2]}, track {no[3]}, field {no[4]}, village {no[5]}, steep {no[6]}");
		return best == null ? null : (best.Value.x, best.Value.z, best.Value.rot);
	}
	/// the sea museum (world/Museum.cs): a level place in or beside the village, its gate toward the square; not on the beach's lowest metres
	public string PlaceMuseum(Village v)
	{
		(float x, float z, float rot, float s)? best = null; var rn = new Random(v.Id * 7919 + 5); float sea = T.Sea ?? -999;
		for (int k = 0; k < 3000; k++)
		{
			float a = (float)rn.NextDouble() * 6.283f, d = 30 + (float)rn.NextDouble() * (v.R + 170), x = v.X + MathF.Cos(a) * d, z = v.Z + MathF.Sin(a) * d, rot = MathF.Atan2((v.X - x) / d, -(v.Z - z) / d), mn = 1e9f, mx = -1e9f; if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) continue; bool bad = false; float m = HalfOf("museum") + 4;
			for (int i = 0; i <= 12 && !bad; i++) for (int j = 0; j <= 12; j++) { float px = x - m + i * m / 6, pz = z - m + j * m / 6, h = T.SampleH(px, pz); mn = Math.Min(mn, h); mx = Math.Max(mx, h); if (h < sea + 2.2f || Wet(px, pz) || OnTrack(px, pz) || FieldAt(px, pz) != null || Vil.Blocks(px, pz)) { bad = true; break; } }
			if (bad || mx - mn > 9 || Sites.Any(q => new Vector2(q.X - x, q.Z - z).Length() < 60)) continue; float score = (mx - mn) * 6 + d * 0.25f; if (best == null || score < best.Value.s) best = (x, z, rot, score);
		}
		if (best is not { } b) return $"No level place for it in {v.Name}"; var t = new Site { Kind = "museum", V = v, X = b.x, Z = b.z, Rot = b.rot }; Level(b.x, b.z, HalfOf("museum")); t.Y = T.SampleH(b.x, b.z); Sites.Add(t); return null;
	}
	/// half the plot's side (the museum stands turned in its square)
	public static float HalfOf(string kind) => kind == "farm" ? 24 : kind == "museum" ? 23 : 18;
	void Level(float x, float z, float r)
	{
		int N = T.G.N; float cs = T.G.cs, y = T.SampleH(x, z), M = 12; int i0 = Math.Max(0, (int)((x - r - M) / cs)), i1 = Math.Min(N - 1, (int)((x + r + M) / cs)), j0 = Math.Max(0, (int)((z - r - M) / cs)), j1 = Math.Min(N - 1, (int)((z + r + M) / cs));
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				float px = (i + 0.5f) * cs, pz = (j + 0.5f) * cs, o = Math.Max(Math.Max(MathF.Abs(px - x) - r, MathF.Abs(pz - z) - r), 0), wt = o <= 0 ? 1 : Math.Max(0, 1 - o / M); if (wt <= 0) continue;
				T.G.Blend(i, j, y, wt);
			}
		Levelled?.Invoke(new Rect2I(i0, j0, i1 - i0 + 1, j1 - j0 + 1)); Cleared?.Invoke(new Rect2(x - r - 4, z - r - 4, 2 * r + 8, 2 * r + 8));
	}
	public string Build(Village v, string kind)
	{
		var why = Offer(v, kind); if (why == null) return kind == "farm" ? "It farms already" : "It has a sawmill already"; if (why != "") return $"Not yet: {why}";
		double cost = kind == "farm" ? FarmCost : SawCost; if (Money != null && !Money.Has(cost)) return "Not enough money";
		float r = kind == "farm" ? 24 : 18; var sp = Spot(v, kind, r); if (sp == null) return kind == "farm" ? "No flat plot near its fields" : "No flat spot in the woods by a brook";
		Money?.Spend(cost, kind == "farm" ? $"farming at {v.Name}" : $"a sawmill for {v.Name}");
		var s = new Site { Kind = kind, V = v, X = sp.Value.x, Z = sp.Value.z, Rot = sp.Value.rot }; Level(s.X, s.Z, r); s.Y = T.SampleH(s.X, s.Z); Sites.Add(s);
		Log.Info($"{kind} for {v.Name} at {s.X:0},{s.Z:0}, {TreesNear(s.X, s.Z, 70)} trees within 70 m"); return null;
	}

	// ---- goods: what gathers at a station (per second) and what it takes
	public Dictionary<string, float> Supply(Vector2 st)
	{
		var r = new Dictionary<string, float>();
		foreach (var v in Vil.VillagesNear(st.X, st.Y, 500)) if (new Vector2(v.X - st.X, v.Z - st.Y).Length() < 500) r["mail"] = r.GetValueOrDefault("mail") + 0.02f * (v.Level + 1);
		foreach (var s in Sites)
		{
			float d = new Vector2(s.X - st.X, s.Z - st.Y).Length();
			if (s.Kind == "farm") { if (d < 650) r["produce"] = r.GetValueOrDefault("produce") + 0.035f; if (d < 150) r["grain"] = r.GetValueOrDefault("grain") + 0.22f; }
			else if (s.Kind == "sawmill") { if (d < 150) r["wood"] = r.GetValueOrDefault("wood") + 0.18f; else if (d < 650) r["wood"] = r.GetValueOrDefault("wood") + 0.06f; }
		}
		return r;
	}
	public bool Accepts(Vector2 st, string cargo)
	{
		var v = Vil.Nearest(st.X, st.Y, 600); if (v == null) return false;
		if (cargo == "wood") return v.Level >= 1 && !Sites.Any(s => s.Kind == "sawmill" && new Vector2(s.X - st.X, s.Z - st.Y).Length() < 650);   // the builders' yards in a village
		return cargo == "mail" || ((cargo == "grain" || cargo == "produce") && v.Level >= 1);
	}

	public class Saved { public string Kind { get; set; } public int V { get; set; } public float X { get; set; } public float Z { get; set; } public float Rot { get; set; } }
	public List<Saved> Save() => Sites.Select(s => new Saved { Kind = s.Kind, V = Vil.List.IndexOf(s.V), X = s.X, Z = s.Z, Rot = s.Rot }).ToList();
	public void Load(List<Saved> d)
	{
		Sites.Clear(); if (d == null) return;
		foreach (var q in d) { var v = q.V >= 0 && q.V < Vil.List.Count ? Vil.List[q.V] : Vil.Nearest(q.X, q.Z, 5000); var s = new Site { Kind = q.Kind, V = v, X = q.X, Z = q.Z, Rot = q.Rot }; Level(s.X, s.Z, HalfOf(q.Kind)); s.Y = T.SampleH(s.X, s.Z); Sites.Add(s); }
	}
}
