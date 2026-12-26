using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What the submarine dives for (plan step SUB3): things round the wrecks and loose ones between them, the claw, the rack of six places, selling at a
// quay. No dice for what matters: each zone has a shuffled deck of parts, treasure and chart pieces, and every wreck you open is dealt from it, so what
// you still lack lies in one of the next wrecks. What you take is yours once you are at the surface; with a broken hull it stays below, marked.
public partial class Dive
{
	public Terrain T; public Coast C; public Sub S; public Money Money; public Action<string> Say = _ => { }; public Action<Coast.Wreck> Seen; public int Seed;
	public int Rack => S.Rack; public const float Reach = 6.5f, ReachDown = 7.5f, ClawOut = 1.3f, ClawIn = 1.1f, Cell = 350;
	public class Item { public Find F; public float X, Y, Z, Rot; public double Pay; public bool Heard, Safe, In, Held; public int Key; public Site At; public Vector3 Pos => new(X, Y, Z); }
	public class Site { public float X, Y, Z; public Coast.Wreck W; public int Zone; public bool Open, Own, Found, Storm, Shut; public float Cut; public string Off; public bool HasLoco; public bool Ship => W?.Kind == "freighter"; public bool Ferry => W?.Kind == "ferry"; public int Raised; public bool Left => !Open || Items.Count > 0 || Ferry && Raised != 3; public string Den; public bool Bedded; public bool Lost => W == null && !Storm && Den == null; public List<Item> Items = new(); public string Name => W == null ? Den != null ? Den == "garden" ? "A little garden" : Den == "light" ? "Below the warm light" : Den == "kraken" ? "The Kraken's hoard" : Den == "chart" ? "The chest on the chart" : Den == "contract" ? "The lost cargo" : "The whale's place" : Storm ? "Uncovered by the storm" : "Your lost haul" : W.Kind switch { "freighter" => "Freighter", "ferry" => "The ferry with the royal train", "wreckSail" => "Sailing ship", "wreckSteam" => "Steamer", "wreckTrawl" => "Trawler", _ => "Wreck" }; }
	public readonly List<Site> Sites = new(); public readonly List<Item> Hold = new(), Near = new(); public readonly List<string> Stock = new(), Dealt = new(); readonly HashSet<int> taken = new(); readonly List<Item> loose = new(); readonly HashSet<string> seenKinds = new();
	public double Sold; public int Grabs, Unloads, Opened;   // counts, also for the sounds
	List<string>[] decks = { new(), new(), new(), new() }; readonly List<Site> solid = new(); double lookT; bool wasUnder; float fullT;

	public int Used => Hold.Sum(q => q.F.Size); public bool Room(Find f) => Used + f.Size <= Rack; public double Worth => Hold.Where(q => q.F.What == "goods").Sum(q => q.Pay);
	public Museum Museum;
	public bool Knows(string id) => seenKinds.Contains(id);
	public int Kinds(string what) => seenKinds.Count(q => Find.Of(q)?.What == what);

	/// the wrecks of this world, each in its zone. A sea without deep water: the deepest places count as the deep ones, so nothing is out of reach
	public void Init()
	{
		using var ch = Terrain.Choose(); var deep = T?.Land != null ? Sites.Where(s => s.Own && s.W != null).ToList() : new();   // (a big world, opened again with a save: the deep wrecks lie where they were found to lie)
		Sites.Clear(); Hold.Clear(); Near.Clear(); Stock.Clear(); Dealt.Clear(); taken.Clear(); loose.Clear(); solid.Clear(); seenKinds.Clear(); Sold = 0; Storms = 0; stormT = 0; Seen1.Clear(); SeenRev.Clear(); Item0 = null; Hatch = null; Cutting = false; Arm = 0; Carry = null; Use = false; wasUnder = false; if (C?.On != true) return;
		foreach (var w in C.Wrecks) Sites.Add(new Site { X = w.X, Y = w.Y, Z = w.Z, W = w });
		if (T.DeepSea) foreach (var s in Sites) s.Zone = ZoneAt(s.X, s.Z);
		else { int n = Sites.Count, i = 0; foreach (var s in Sites.OrderBy(q => T.SampleH(q.X, q.Z)).ThenBy(q => q.X)) { float r = (i++ + 0.5f) / n; s.Zone = n < 8 ? 0 : r < 0.06f ? 3 : r < 0.22f ? 2 : r < 0.46f ? 1 : 0; } }
		if (deep.Count > 0) Sites.AddRange(deep.Select(q => new Site { X = q.X, Z = q.Z, Y = q.Y, Zone = q.Zone, Own = true, Shut = q.Ship, W = q.W, Bedded = q.Bedded })); else Deeper();
		var rnd = new Random(Seed * 31 + 7); for (int z = 0; z < 4; z++) { var d = Find.All.Where(f => f.Special && f.Zone == z && !Loco.Contains(f.Id)).Select(f => f.Id).ToList(); for (int i = d.Count - 1; i > 0; i--) { int k = rnd.Next(i + 1); (d[i], d[k]) = (d[k], d[i]); } string hull = "hull" + (z + 2); int at = d.IndexOf(hull); if (at > 2) { d.RemoveAt(at); d.Insert(rnd.Next(3), hull); } at = d.FindIndex(q => Find.Of(q).What == "treasure"); if (at > 0) { string first = d[at]; d.RemoveAt(at); d.Insert(0, first); } decks[z] = d; }
		Lifts.Clear(); Fill[0] = Fill[1] = 0; Roof = -1; RoofAt = null; Filling = false; PlaceFerry();
		if (!Sites.Any(q => q.Ship)) decks[0].AddRange(Loco);    // the next hull early: it opens the next zone; and the first wreck of a zone always has a treasure
	}
	/// the four big pieces of the green locomotive: in the freighter's shut hold (a sea without room for the freighter: in the wrecks)
	public static readonly string[] Loco = { "loco1", "loco2", "loco3", "loco4" };
	/// the wrecks only a submarine finds, in the deep zones; the first below the shelf is the freighter. They are kept here, not with the coast's
	/// wrecks: the fishing grounds stay as they were. A sea without deep water gets the freighter alone, where it is deep enough for its masts
	void Deeper()
	{
		var rnd = new Random(Seed * 53 + 19); float R() => (float)rnd.NextDouble(); float km = 0; for (int i = 0; i < 400; i++) if (T.SampleH(R() * T.W, R() * T.W) < C.Level - (T.DeepSea ? 45 : 20)) km++; km *= T.W * T.W / 4e8f;
		for (int z = 1; z < 4; z++)
		{
			int n = T.DeepSea ? Math.Clamp((int)(km / 5) + 3, 5 - z / 2, 40) : z == 1 ? 1 : 0;
			for (int i = 0; i < n; i++)
			{
				bool ship = z == 1 && i % 6 == 0; (float x, float z, float s, float rot)? best = null;
				for (int k = 0, good = 0; k < (ship ? 12000 : 3000) && good < (ship ? 80 : 14); k++)
				{
					float x = 150 + R() * (T.W - 300), y = 150 + R() * (T.W - 300), d = C.Level - T.SampleH(x, y); if (T.DeepSea ? ZoneAt(x, y) != z || ship && d > 82 : d < 21 || d > 44) continue; if (Sites.Any(q => MathF.Abs(q.X - x) < (z == 3 ? 250 : 400) && MathF.Abs(q.Z - y) < (z == 3 ? 250 : 400))) continue;
					// along the slope it lies most level: eight ways to turn it
					good++; for (int w = 0; w < 8; w++)
					{
						float rot = w * MathF.PI / 8, c = MathF.Cos(rot), q = MathF.Sin(rot), lo = 1e9f, hi = -1e9f, L = ship ? 25 : 11, B = ship ? 6 : 4; for (int u = -2; u <= 2; u++) for (int v = -1; v <= 1; v++) { float h = T.SampleH(x + c * u * L / 2 - q * v * B, y + q * u * L / 2 + c * v * B); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
						if (best == null || hi - lo < best.Value.s) best = (x, y, hi - lo, rot);
					}
				}
				if (best is not { } b || b.s > (ship || z == 3 ? 5 : 4)) { Log.Info($"dive: no place for a {(ship ? "freighter" : "wreck")} in zone {z} (best {best?.s ?? -1:0.0} m uneven)"); continue; } float g = T.SampleH(b.x, b.z); string kind = ship ? "freighter" : R() < 0.55f ? "wreckSail" : "wreckSteam"; if (ship) for (int a = 0; a < 8; a++) g = Math.Max(g, T.SampleH(b.x + MathF.Cos(a * 0.785f) * 9, b.z + MathF.Sin(a * 0.785f) * 9));
				Sites.Add(new Site { X = b.x, Z = b.z, Y = ship ? g : g + 2.6f, Zone = z, Own = true, Shut = ship, W = new Coast.Wreck { Set = true, X = b.x, Z = b.z, Y = ship ? g : g + 2.6f, Kind = kind, Rot = b.rot + (R() < 0.5f ? 0 : MathF.PI), Roll = ship ? 0 : (R() - 0.5f) * 0.5f, Pitch = ship ? 0 : (R() - 0.5f) * 0.1f, Hash = R() } });
			}
		}
	}
	int ZoneAt(float x, float z) { float d = C.Level - T.SampleH(x, z); return !T.DeepSea ? 0 : d < 45 ? 0 : d < 95 ? 1 : d < 165 ? 2 : 3; }
	static uint Mix(int a, int b, int c) { uint h = (uint)(a * 73856093 ^ b * 19349663 ^ c * 83492791); h ^= h >> 13; h *= 0x5bd1e995; return h ^ h >> 15; }
	public bool Lies(float x, float z, float deep = 3.7f) { if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) return false; float h = T.SampleH(x, z); if (h > C.Level - deep) return false; for (int k = 0; k < 4; k++) { float q = T.SampleH(x + (k == 0 ? 3 : k == 1 ? -3 : 0), z + (k == 2 ? 3 : k == 3 ? -3 : 0)); if (MathF.Abs(q - h) > 1.6f || q > C.Level - deep + 0.4f) return false; } return true; }

	/// the next cards of a zone's deck (then of the shallower ones) until there are `want`
	void Deal(List<string> ids, int zone, int want)
	{
		for (int z = zone; z >= 0 && ids.Count < want; z--) foreach (var id in decks[z]) { if (ids.Count >= want) break; if (!Dealt.Contains(id)) { Dealt.Add(id); ids.Add(id); } }
		for (int z = zone + 1; z < 4 && ids.Count < want; z++) if (!T.DeepSea || !Sites.Any(q => !q.Open && q.W != null && q.Zone == z)) foreach (var id in decks[z]) { if (ids.Count >= want) break; if (!Dealt.Contains(id)) { Dealt.Add(id); ids.Add(id); } }   // no deep places here, or no wreck left there: what belongs there comes last
	}
	static List<Find> Goods(int zone) => Find.All.Where(f => !f.Special && f.Zone == zone && !Find.Loose.Contains(f)).ToList();
	/// the freighter: goods and two or three special things in the open hold, the locomotive's pieces (the first freighter) in the shut one
	void OpenShip(Site s)
	{
		s.Open = true; var rnd = new Random((int)(Mix(Seed, (int)s.X, (int)s.Z) & 0x7fffffff)); var ids = new List<string>(); Deal(ids, s.Zone, 3); var g = Goods(s.Zone); while (ids.Count < 6) ids.Add(g[rnd.Next(g.Count)].Id);
		void Lay(string id, float u, float v) { var (x, z) = At(s.W, u, v); var i = Put(s, Find.Of(id), x, z, rnd); i.In = true; i.Y = s.Y + HoldFloor; }
		for (int i = 0; i < ids.Count; i++) Lay(ids[i], 6 + i % 3 * 5.5f + (float)rnd.NextDouble(), (i < 3 ? -1 : 1) * (2.2f + (float)rnd.NextDouble()));
		var aft = Loco.Where(q => !Dealt.Contains(q)).ToList(); s.HasLoco = aft.Count > 0; Dealt.AddRange(aft); while (aft.Count < 4) aft.Add(g[rnd.Next(g.Count)].Id); for (int i = 0; i < aft.Count; i++) Lay(aft[i], -12.2f + i * 4.1f, 2.4f + i % 2);
	}
	static (float x, float z) At(Coast.Wreck w, float u, float v) { float c = MathF.Cos(w.Rot), q = MathF.Sin(w.Rot); return (w.X + c * u - q * v, w.Z + q * u + c * v); }
	// the freighter's shape (kept in step with art/models/freighter.py): deck, floor of the holds, the two holds along it
	public const float Deck = 6.4f, HoldFloor = 0.5f, HoldHalf = 5; static readonly (float x, float w)[] Outline = { (-28, 3.6f), (-26.5f, 5.2f), (-23, 6.5f), (-18, 7), (12, 7), (16, 6.7f), (20, 5.9f), (23.5f, 4.2f), (26, 2.3f), (28, 0.35f) };
	/// the submarine is down in a hold
	public bool InHold() { foreach (var s in solid) if (s.Ship && S.Y - Sub.Keel < s.Y + Deck - 0.8f && ShipTop(s, S.X, S.Z) is var t && t > -1e8f && t < s.Y + 5) return true; return false; }
	float ShipTop(Site s, float x, float z)
	{
		float dx = x - s.X, dz = z - s.Z, c = MathF.Cos(s.W.Rot), q = MathF.Sin(s.W.Rot), u = dx * c + dz * q, v = MathF.Abs(-dx * q + dz * c), side = -dx * q + dz * c; if (MathF.Abs(u) >= 28) return -1e9f; int i = 0; while (i < Outline.Length - 2 && Outline[i + 1].x < u) i++; float w = Mathf.Lerp(Outline[i].w, Outline[i + 1].w, (u - Outline[i].x) / (Outline[i + 1].x - Outline[i].x)); if (v > w * 1.03f) return -1e9f; if (s.Ferry) return FerryTop(s, u, v, There(s, 0), There(s, 1));
		if (v < HoldHalf && u > 4 && u < 20) return s.Y + HoldFloor; if (v < HoldHalf && u > -14 && u < 2) return s.Shut ? s.Y + Deck + 1.1f : s.Y + (s.HasLoco && side < -1.5f && s.Items.Any(q => Loco.Contains(q.F.Id)) ? 4.6f : HoldFloor);
		return s.Y + (u < -16 && u > -26 && v < 5 ? Deck + 5.4f : v < 0.5f && MathF.Abs(u - 3) < 0.5f ? Deck + 11 : Deck + 0.9f);
	}
	/// deals a wreck its things: two or three from the deck of its zone (what is left of a shallower one counts too), the rest goods
	public void Open(Site s)
	{
		if (s.Open) return; if (s.Ship) { OpenShip(s); return; } if (s.Ferry) { OpenFerry(s); return; } s.Open = true; var rnd = new Random((int)(Mix(Seed, (int)s.X, (int)s.Z) & 0x7fffffff)); var ids = new List<string>(); int left = Math.Max(1, Sites.Count(q => !q.Open && q.W != null && !q.Ferry && q.Zone == s.Zone) + 1), deck = decks[s.Zone].Count(q => !Dealt.Contains(q));
		Deal(ids, s.Zone, Math.Clamp((int)MathF.Ceiling(deck / (float)left), 2, 4));
		var goods = Goods(s.Zone); int n = Math.Max(4 + rnd.Next(2), ids.Count + 2); while (ids.Count < n) ids.Add(goods[rnd.Next(goods.Count)].Id);
		var box = Dims(s.W); float a0 = (float)rnd.NextDouble() * MathF.Tau; int j = 0;
		foreach (var id in ids)
		{
			float bx = s.X, bz = s.Z; bool ok = false; for (int k = 0; k < 90 && !ok; k++)
			{
				float a = a0 + j * 2.4f + k * 0.7f, r = 4 + box.b / 2 + (k * 0.35f) + (float)rnd.NextDouble() * 5, x = s.X + MathF.Cos(a) * r, z = s.Z + MathF.Sin(a) * r;
				if (Inside(s.W, box.l + 5, box.b + 5, x, z) || !Lies(x, z) || s.Items.Any(q => new Vector2(q.X - x, q.Z - z).Length() < 4)) continue; ok = true; bx = x; bz = z;
			}
			j++; if (!ok) { bx += MathF.Cos(j * 2.4f) * (box.l / 2 + 4); bz += MathF.Sin(j * 2.4f) * (box.l / 2 + 4); } Put(s, Find.Of(id), bx, bz, rnd);
		}
	}
	Item Put(Site s, Find f, float x, float z, Random rnd) { var i = new Item { F = f, X = x, Z = z, Y = Bed(x, z), Rot = (float)rnd.NextDouble() * MathF.Tau, Pay = Math.Round(f.Pay * (0.85 + 0.3 * rnd.NextDouble()) / 50) * 50, At = s, Key = -1 }; s?.Items.Add(i); return i; }
	static (float l, float b, float top) Dims(Coast.Wreck w) { if (w == null || w.Kind == "test") return (0, 0, 0); var m = WebModels.Get(w.Kind + "@0"); return m == null ? (24, 7, 2) : (Math.Min(m.Box.Size.X, 40), Math.Min(m.Box.Size.Z, 9), w.Kind == "wreckTrawl" ? 3 : 2.2f); }
	static bool Inside(Coast.Wreck w, float l, float b, float x, float z) { if (w == null || l <= 0) return false; float dx = x - w.X, dz = z - w.Z, c = MathF.Cos(w.Rot), s = MathF.Sin(w.Rot), u = (dx * c + dz * s) / (l / 2), v = (-dx * s + dz * c) / (b / 2); return u * u + v * v < 1; }
	/// the top of a wreck there: the submarine goes over it, not through it
	public float Solid(float x, float z) { float m = -1e9f; foreach (var q in solid) { if (q.Ship || q.Ferry) { m = Math.Max(m, ShipTop(q, x, z)); continue; } var (l, b, top) = Dims(q.W); if (Inside(q.W, l, b, x, z)) m = Math.Max(m, q.W.Y + top); } return Jobs != null ? Math.Max(m, Jobs.Solid(x, z)) : m; }
	/// where a thing comes to rest there: on the ground, or on the freighter's deck or in its hold
	float Bed(float x, float z) { float h = T.SampleH(x, z); foreach (var q in Sites) if ((q.Ship || q.Ferry) && MathF.Abs(q.X - x) < 30 && MathF.Abs(q.Z - z) < 30) h = Math.Max(h, ShipTop(q, x, z)); return h; }

	/// a loose thing in this square of the sea, if there is one and it was not taken
	Item Loose(int cx, int cz)
	{
		int key = cz * 4096 + cx; if (cx < 0 || cz < 0 || taken.Contains(key)) return null; uint h = Mix(Seed + 11, cx, cz); if (h % 100 >= 80) return null; float x = (cx + 0.15f + 0.7f * (h >> 7 & 255) / 255f) * Cell, z = (cz + 0.15f + 0.7f * (h >> 15 & 255) / 255f) * Cell; if (!Lies(x, z, 8) || Sites.Any(s => MathF.Abs(s.X - x) < 60 && MathF.Abs(s.Z - z) < 60)) return null;
		var i = Put(null, Find.Loose[(h >> 23) % Find.Loose.Length], x, z, new Random((int)(h & 0x7fffffff))); i.Pay *= 1 + 0.6 * ZoneAt(x, z); i.Key = key; return i;
	}

	// ---- the claw: held out it goes to the thing, back with it by itself
	public bool Use; public Item Item0; public float Arm; public Item Carry; public bool Busy => Arm > 0 || Carry != null;
	/// under the nose, where the claw hangs
	public Vector3 Root => S.Pos + S.Frame * new Vector3(2.6f, -1.7f, 0);
	public bool InReach(Item i) { var r = Root; float dy = S.Y - Sub.Keel - i.Y; return new Vector2(i.X - r.X, i.Z - r.Z).Length() < Reach && dy < (i.In ? 4.4f : ReachDown); }
	/// a thing in the hold right below, too deep for the claw from here: go down into it
	public bool HoldBelow => Item0 == null && Near.Any(i => i.In && new Vector2(i.X - S.X, i.Z - S.Z).Length() < 7 && S.Y - Sub.Keel - i.Y is > 4 and < 14);
	/// the freighter's shut hatch under the claw, and the torch that opens it (once it is ashore it is on board on every dive)
	public Site Hatch; public bool Cutting; public bool Cutter => Stock.Contains("cutter") || S.Gear?.Has("subcutter") == true; public Vector3 HatchAt => new Vector3(At(Hatch.W, -6, 0).x, Hatch.Y + Deck + 1.2f, At(Hatch.W, -6, 0).z);
	bool OverHatch(Site s) { if (!s.Ship || !s.Shut) return false; var (x, z) = At(s.W, -6, 0); float dy = S.Y - Sub.Keel - s.Y - Deck; var r = Root; return new Vector2(x - r.X, z - r.Z).Length() < 7 && dy is > 0 and < 6; }
	public bool Full => Item0 != null && !Room(Item0.F);

	public void Step(float dt)
	{
		if (!S.On || C?.On != true || dt <= 0) { if (!S.On) { Lifts.Clear(); Roof = -1; Filling = false; Item0 = Carry = null; Hatch = null; Cutting = false; Arm = 0; Use = false; wasUnder = false; } return; } fullT -= dt;
		if ((lookT -= dt) <= 0) { lookT = 0.4; Look(); }
		Lifting(dt); if (Filling || Jobs?.Step(dt) == true) { Hatch = null; Cutting = false; return; }
		if (Carry == null) { var r = Root; var b = Near.Where(InReach).OrderBy(i => new Vector2(i.X - r.X, i.Z - r.Z).LengthSquared()).FirstOrDefault(); if (Arm <= 0 || Item0 == null || !Near.Contains(Item0) || !InReach(Item0)) Item0 = b; }
		Hatch = Carry == null && Arm <= 0 && S.Under ? solid.FirstOrDefault(OverHatch) : null; Cutting = false;
		if (Hatch != null && Use)
		{
			if (S.Order != 0) S.SetOrder(0); S.Steady(dt);
			if (!Cutter) { if (fullT <= 0) { fullT = 6; Say("Shut tight. A cutting torch lies in one of the wrecks in shallow water: bring it ashore and it is yours"); } }
			else { Cutting = true; S.Batt = Math.Max(0, S.Batt - 0.002f * dt); if ((Hatch.Cut += dt / 6) >= 1) { Hatch.Shut = false; Hatch.Cut = 1; Opened++; Cutting = false; Say(Hatch.HasLoco ? "The hatch slides aside... there is a locomotive in this hold!" : "The hatch slides aside"); Hatch = null; Look(); } }
			return;
		}
		if (Carry != null) { if ((Arm -= dt / ClawIn) <= 0) { Arm = 0; Hold.Add(Carry); Carry.Safe = !S.Under; Carry.At = null; seenKinds.Add(Carry.F.Id); Say($"{Carry.F.Name}{(Carry.Pay > 0 ? $", worth about € {Money.F(Carry.Pay)}" : "")}. {Carry.F.Text} Rack {Used} of {Rack}"); Carry = null; } }
		else if (Use && Item0 != null && Room(Item0.F))
		{
			if (S.Order != 0) S.SetOrder(0); S.Steady(dt); Arm += dt / ClawOut; S.Batt = Math.Max(0, S.Batt - 0.0008f * dt);
			if (Arm >= 1) { Arm = 1; Carry = Item0; Item0 = null; Near.Remove(Carry); if (Carry.Key >= 0) { taken.Add(Carry.Key); loose.Remove(Carry); } Carry.At?.Items.Remove(Carry); if (Carry.At is { W: null, Items.Count: 0 } l) Sites.Remove(l); Grabs++; }
		}
		else { Arm = Math.Max(0, Arm - dt / ClawIn); if (Use && Full && fullT <= 0) { fullT = 6; Say("The rack is full: sell at a quay, or put something back (Rack)"); } }
		// at the surface it is yours; with a broken hull it stays below
		if (S.Under && S.Hull <= 0 && Hold.Any(q => !q.Safe)) Lose();
		if (wasUnder && !S.Under) { int n = Hold.Count(q => !q.Safe); foreach (var q in Hold) q.Safe = true; if (n > 0) Say($"Safe at the surface with {(n == 1 ? "1 find" : $"{n} finds")}. Sell {(n == 1 ? "it" : "them")} at any harbour quay"); } wasUnder = S.Under;
	}
	/// what is near: wrecks are dealt their things, loose ones come and go
	public void Look()
	{
		solid.Clear(); Near.Clear(); float x = S.X, z = S.Z; foreach (var s in Sites) { float d = MathF.Max(MathF.Abs(s.X - x), MathF.Abs(s.Z - z)); if (d > 260) continue; if (s.W != null) { if (!s.Open) Open(s); solid.Add(s); if (d < 120) { s.Found = true; if (!s.Own) Seen?.Invoke(s.W); } } if (s.Ship && s.Shut) Near.AddRange(s.Items.Where(i => !Aft(s, i))); else Near.AddRange(s.Items); }
		if (S.On && S.Under) Chart(x, z, S.LampR);
		int cx = (int)(x / Cell), cz = (int)(z / Cell); loose.RemoveAll(i => MathF.Abs(i.X - x) > 420 || MathF.Abs(i.Z - z) > 420); for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) if (!loose.Any(i => i.Key == (cz + j) * 4096 + cx + k) && Loose(cx + k, cz + j) is { } n && MathF.Abs(n.X - x) < 400 && MathF.Abs(n.Z - z) < 400) loose.Add(n); Near.AddRange(loose); Near.RemoveAll(i => i.Held);
		if (Carry != null) Near.Remove(Carry); foreach (var i in Near) if (!i.Heard && new Vector2(i.X - x, i.Z - z).Length() < 22 && S.Y - i.Y < 14) i.Heard = true;
	}
	static bool Aft(Site s, Item i) { float u = (i.X - s.X) * MathF.Cos(s.W.Rot) + (i.Z - s.Z) * MathF.Sin(s.W.Rot); return i.In && u < 2; }
	void Lose()
	{
		var l = new Site { X = S.X, Z = S.Z, Y = T.SampleH(S.X, S.Z), Open = true, Zone = ZoneAt(S.X, S.Z) }; int k = 0; foreach (var q in Hold.Where(q => !q.Safe).ToList()) { Hold.Remove(q); float a = k * 2.4f, r = k == 0 ? 0 : 3; k++; q.X = S.X + MathF.Cos(a) * r; q.Z = S.Z + MathF.Sin(a) * r; q.Y = Bed(q.X, q.Z); q.In = false; q.At = l; q.Heard = true; q.Key = -1; l.Items.Add(q); }
		Sites.Add(l); Near.AddRange(l.Items); Say("The hull is leaking: you float up safely. Your haul stays down here, marked on the compass and the map");
	}
	/// something you get outside the claw: into the rack, or on the ground below when it is full
	public bool Give(string id) { var i = new Item { F = Find.Of(id), Pay = Find.Of(id).Pay, Key = -1, Heard = true }; bool room = Room(i.F); Hold.Add(i); seenKinds.Add(id); if (!room) PutBack(i); return room; }
	/// back on the ground, to make room
	public void PutBack(Item i)
	{
		if (!Hold.Remove(i)) return; float x = S.X, z = S.Z; i.X = x; i.Z = z; i.Y = Bed(x, z); i.In = false; i.Heard = true; i.Safe = false; i.Key = -1; var s = Sites.FirstOrDefault(q => q.Lost && new Vector2(q.X - x, q.Z - z).Length() < 25); if (s == null) Sites.Add(s = new Site { X = x, Z = z, Y = i.Y, Open = true, Zone = ZoneAt(x, z) }); i.At = s; s.Items.Add(i); Near.Add(i); Dropped?.Invoke(i);
	}
	/// something you put out: a young squid may want it (world/Monsters.Gentle.cs)
	public Action<Item> Dropped;
	/// a thing let go somewhere: it lies on the ground there, marked
	public void Lay(Item i, float x, float z) { i.X = x; i.Z = z; i.Y = Bed(x, z); i.In = i.Safe = false; i.Heard = true; i.Key = -1; var s = new Site { X = x, Z = z, Y = i.Y, Open = true, Found = true, Zone = ZoneAt(x, z) }; i.At = s; s.Items.Add(i); Sites.Add(s); Near.Add(i); }
	/// a place that is on no map: a garden, what lies below a warm light, what the whale knows. A few things from the deck of its zone, the rest goods
	public Site Nest(string den, float x, float z, int special, int goods)
	{
		var s = new Site { X = x, Z = z, Y = T.SampleH(x, z), Open = true, Den = den, Zone = ZoneAt(x, z) }; Sites.Add(s); var rnd = new Random((int)(Mix(Seed + 5, (int)x, (int)z) & 0x7fffffff)); var ids = new List<string>(); if (special > 0) Deal(ids, s.Zone, special); var g = Goods(s.Zone); while (ids.Count < special + goods) ids.Add(g[rnd.Next(g.Count)].Id);
		for (int i = 0; i < ids.Count; i++) { float px = x, pz = z; for (int q = 0; q < 12 && i > 0; q++) { float b = i * 2.1f + q, e = 3.4f + 2 * (float)rnd.NextDouble(); px = x + MathF.Cos(b) * e; pz = z + MathF.Sin(b) * e; if (Lies(px, pz)) break; } Put(s, Find.Of(ids[i]), px, pz, rnd); } return s;
	}

	/// the iron chest of a chart, with one more find and something to sell beside it
	public Charts Charts; public Site Chest(float x, float z, string id) { var s = Nest("chart", x, z, 1, 1); s.Found = true; foreach (var i in s.Items) { float a = s.Items.IndexOf(i) * 2.6f + 1; i.X = x + 4.2f * MathF.Cos(a); i.Z = z + 4.2f * MathF.Sin(a); i.Y = Bed(i.X, i.Z); } var c = Put(s, Find.Of(id), x, z, new Random(Seed)); c.Pay = c.F.Pay; c.Heard = true; Near.AddRange(s.Items.Except(Near)); return s; }

	// ---- after a storm: something uncovered in shallow water, near a harbour. It also brings what a small sea has no wrecks for
	public int Storms; float stormT; public Func<float> StormNow; public const int StormMax = 3;
	/// every moment of the game, also when nobody is diving
	public void Tick(float dt) { if (C?.On != true || S.Gear?.Has("sub") != true || StormNow == null) return; float w = StormNow(); if (w > 0.6f) stormT += dt; else if (w < 0.25f) { if (stormT > 15) Uncover(); stormT = 0; } }
	public Site Uncover()
	{
		if (Sites.Count(q => q.Storm) >= StormMax || C.H.Count == 0) return null; Storms++; var rnd = new Random(Seed * 97 + Storms * 13); float R() => (float)rnd.NextDouble(); var at = S.On || S.X != 0 ? new Vector2(S.X, S.Z) : new Vector2(T.W / 2, T.W / 2); var hs = C.H.OrderBy(q => new Vector2(q.X - at.X, q.Z - at.Y).LengthSquared()).Take(3).ToList();
		for (int k = 0; k < 900; k++)
		{
			var h = hs[rnd.Next(hs.Count)]; float a = R() * MathF.Tau, d = 220 + R() * (500 + k), x = h.X + MathF.Cos(a) * d, z = h.Z + MathF.Sin(a) * d; if (!Lies(x, z, k < 600 ? 9 : 5) || C.Level - T.SampleH(x, z) > 41 || Sites.Any(q => MathF.Abs(q.X - x) < 90 && MathF.Abs(q.Z - z) < 90)) continue;
			var s = new Site { X = x, Z = z, Y = T.SampleH(x, z), Storm = true, Open = true, Zone = 0, Off = h.V?.Name }; var ids = new List<string>(); Deal(ids, 0, 2); var g = Goods(0); while (ids.Count < 4) ids.Add(g[rnd.Next(g.Count)].Id);
			for (int i = 0; i < ids.Count; i++) { float px = x, pz = z; for (int q = 0; q < 12; q++) { float b = i * 1.7f + q, e = i == 0 ? 0 : 3.5f + R() * 3; px = x + MathF.Cos(b) * e; pz = z + MathF.Sin(b) * e; if (Lies(px, pz)) break; } Put(s, Find.Of(ids[i]), px, pz, rnd); }
			Sites.Add(s); Say($"The storm has uncovered something{(s.Off != null ? $" off {s.Off}" : "")}: it is on the map"); return s;
		}
		return null;
	}

	// ---- the sea floor you have seen: squares of 64 m, by ping and by light. The map draws them (ui/SeaChart.cs)
	public const float Sq = 64; public readonly HashSet<int> Seen1 = new(); public readonly Dictionary<int, int> SeenRev = new();   // (SeenRev: how often a block of 16 × 16 squares changed)
	public void Chart(float x, float z, float r) { int n = (int)(T.W / Sq); for (int j = Math.Max(0, (int)((z - r) / Sq)); j <= Math.Min(n - 1, (int)((z + r) / Sq)); j++) for (int i = Math.Max(0, (int)((x - r) / Sq)); i <= Math.Min(n - 1, (int)((x + r) / Sq)); i++) { float dx = Math.Max(0, MathF.Abs((i + 0.5f) * Sq - x) - Sq / 2), dz = Math.Max(0, MathF.Abs((j + 0.5f) * Sq - z) - Sq / 2); if (dx * dx + dz * dz > r * r || !Seen1.Add(j * 4096 + i)) continue; int b = (j >> 4) * 4096 + (i >> 4); SeenRev[b] = SeenRev.GetValueOrDefault(b) + 1; } }
	static List<int> Runs(IEnumerable<int> a) { var o = new List<int>(); foreach (int i in a.OrderBy(q => q)) if (o.Count > 0 && o[^2] + o[^1] == i) o[^1]++; else { o.Add(i); o.Add(1); } return o; }

	// ---- the quay
	/// at a quay: with the boat there, or with the boat tied up
	public bool AtQuay => !S.On || S.AtQuay; public bool CanUnload => AtQuay && Hold.Count > 0; public Workshop Shop; public Contracts Jobs;
	/// goods are sold; treasure, parts and chart pieces go to your store: those you decide about yourself
	public double Unload()
	{
		if (!CanUnload) return 0; double c = Worth, job = Jobs?.Deliver() ?? 0; int kept = 0; Find part = null; bool piece = Hold.Any(q => Loco.Contains(q.F.Id)); foreach (var q in Hold) if (q.F.Special) { Stock.Add(q.F.Id); kept++; if (Shop != null && Workshop.All.Any(w => w.Part == q.F.Id && !Shop.Has(w.Id))) part = q.F; } Hold.Clear(); if (c > 0) { Money?.Earn(c, "finds from the sea"); Sold += c; } Unloads++;
		Say($"{(c > 0 ? $"Sold for € {Money.F(c)}" : "Brought ashore")}{(job > 0 ? $". Contract done: € {Money.F(job)}" : "")}{(kept > 0 ? $"; {(kept == 1 ? "1 special find" : $"{kept} special finds")} in your store (Rack)" : "")}{Charts?.News()}{(Museum?.Ready.Any() == true ? ". The museum has a place for what you found" : "")}{(part != null ? $". The workshop can fit the {part.Name.ToLowerInvariant()}" : "")}{(piece && Shop?.Green != true ? Shop?.Pieces == 4 ? ". That is the whole locomotive: the workshop can restore it!" : $". {Shop?.Pieces} of 4 pieces of the locomotive" : "")}"); return c;
	}
	/// what a quay pays for something in your store (0: not for sale)
	public double Value(Find f) => f?.What == "treasure" ? f.Pay : Shop?.Spare(f) ?? 0;
	public bool SellTreasure(string id) { var f = Find.Of(id); double c = Value(f); if (c <= 0 || !AtQuay || !Stock.Remove(id)) return false; Money?.Earn(c, f.Name.ToLowerInvariant()); Sold += c; Say($"{f.Name} sold for € {Money.F(c)}"); return true; }

	/// what a ping hears of it
	public IEnumerable<Sub.Echo> Echoes(float x, float z, float r) { Charts?.Heard(x, z, r); Look(); Chart(x, z, r); foreach (var s in Sites) if (s.Own && MathF.Abs(s.X - x) < r && MathF.Abs(s.Z - z) < r) { s.Found = true; yield return new Sub.Echo { At = new Vector3(s.X, s.Y, s.Z), R = s.Ship ? 24 : 13, Kind = 1, Name = "Wreck" }; } if (Jobs != null) foreach (var e in Jobs.Echoes(x, z, r)) yield return e; foreach (var i in Near) { float d = new Vector2(i.X - x, i.Z - z).Length(); if (d > r) continue; i.Heard = true; yield return new Sub.Echo { At = new Vector3(i.X, i.Y + 0.6f, i.Z), R = 3.6f, Kind = 3, Name = "Find" }; } }

	public class SavedItem { public string Id; public float X, Z, Rot; public bool In; public double Pay; public bool Safe, Heard; } public class SavedSite { public float X, Z, Cut; public int Raised; public bool Lost, Storm, Shut, HasLoco, Known; public string Off, Den; public List<SavedItem> Items; }
	public class Saved { public List<SavedSite> Sites = new(); public List<SavedItem> Hold = new(); public List<string> Stock = new(), Dealt = new(), Seen = new(); public List<int> Taken = new(), Chart = new(); public double Sold; public int Storms; }
	static SavedItem Pack(Item i) => new() { Id = i.F.Id, X = i.X, Z = i.Z, Rot = i.Rot, Pay = i.Pay, Safe = i.Safe, Heard = i.Heard, In = i.In };
	public Saved Save()
	{
		if (C?.On != true || Dealt.Count == 0 && taken.Count == 0 && Hold.Count == 0 && Stock.Count == 0 && Seen1.Count == 0 && Storms == 0) return null; var hold = Hold.Select(Pack).ToList(); if (Carry != null) { var c = Pack(Carry); c.Safe = false; hold.Add(c); }
		return new Saved { Sites = Sites.Where(s => s.Open || s.Own && s.Found).Select(s => new SavedSite { X = s.X, Z = s.Z, Lost = s.Lost, Storm = s.Storm, Shut = s.Shut, HasLoco = s.HasLoco, Cut = s.Cut, Raised = s.Raised, Known = !s.Open, Off = s.Off, Den = s.Den, Items = s.Items.Select(Pack).ToList() }).ToList(), Hold = hold, Stock = Stock.ToList(), Dealt = Dealt.ToList(), Seen = seenKinds.ToList(), Taken = taken.ToList(), Sold = Sold, Storms = Storms, Chart = Runs(Seen1) };
	}
	public void Load(Saved o)
	{
		Init(); if (o == null || C?.On != true) return; Item Un(SavedItem s, Site at) => Find.Of(s?.Id) is { } f ? new Item { F = f, X = s.X, Z = s.Z, Y = s.In && at?.Ship == true ? at.Y + HoldFloor : Bed(s.X, s.Z), Rot = s.Rot, In = s.In, Pay = s.Pay, Safe = s.Safe, Heard = s.Heard, At = at, Key = -1 } : null;
		foreach (var q in o.Sites ?? new()) { if (q == null) continue; var s = q.Lost || q.Storm || q.Den != null ? null : Sites.Find(w => w.W != null && MathF.Abs(w.X - q.X) < 5 && MathF.Abs(w.Z - q.Z) < 5); if (s == null) Sites.Add(s = new Site { X = q.X, Z = q.Z, Y = T.SampleH(q.X, q.Z), Zone = ZoneAt(q.X, q.Z), Storm = q.Storm, Off = q.Off, Den = q.Den }); s.Found = true; if (q.Known) continue; s.Open = true; s.HasLoco = q.HasLoco; s.Shut = s.Ship && q.Shut; s.Cut = q.Cut; s.Raised = q.Raised; s.Items = (q.Items ?? new()).Select(i => Un(i, s)).Where(i => i != null).ToList(); if (s.W == null && s.Items.Count == 0) Sites.Remove(s); }
		Hold.AddRange((o.Hold ?? new()).Select(i => Un(i, null)).Where(i => i != null)); Stock.AddRange((o.Stock ?? new()).Where(i => Find.Of(i) != null)); Dealt.AddRange(o.Dealt ?? new()); foreach (var i in o.Seen ?? new()) seenKinds.Add(i); foreach (int i in o.Taken ?? new()) taken.Add(i); Sold = o.Sold; Storms = o.Storms; for (int i = 0; i + 1 < (o.Chart?.Count ?? 0); i += 2) for (int k = 0; k < Math.Min(o.Chart[i + 1], 4096); k++) { int c = o.Chart[i] + k; Seen1.Add(c); SeenRev[(c / 4096 >> 4) * 4096 + (c % 4096 >> 4)] = 1; } wasUnder = S.Under;
	}
}
