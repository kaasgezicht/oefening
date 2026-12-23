using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What the submarine dives for (plan step SUB3): things round the wrecks and loose ones between them, the claw, the rack of six places, selling at a
// quay. No dice for what matters: each zone has a shuffled deck of parts, treasure and chart pieces, and every wreck you open is dealt from it, so what
// you still lack lies in one of the next wrecks. What you take is yours once you are at the surface; with a broken hull it stays below, marked.
public class Dive
{
	public Terrain T; public Coast C; public Sub S; public Money Money; public Action<string> Say = _ => { }; public Action<Coast.Wreck> Seen; public int Seed;
	public const int Rack = 6; public const float Reach = 6.5f, ReachDown = 7.5f, ClawOut = 1.3f, ClawIn = 1.1f, Cell = 350;
	public class Item { public Find F; public float X, Y, Z, Rot; public double Pay; public bool Heard, Safe; public int Key; public Site At; public Vector3 Pos => new(X, Y, Z); }
	public class Site { public float X, Y, Z; public Coast.Wreck W; public int Zone; public bool Open; public List<Item> Items = new(); public string Name => W == null ? "Your lost haul" : W.Kind switch { "wreckSail" => "Sailing ship", "wreckSteam" => "Steamer", "wreckTrawl" => "Trawler", _ => "Wreck" }; }
	public readonly List<Site> Sites = new(); public readonly List<Item> Hold = new(), Near = new(); public readonly List<string> Stock = new(), Dealt = new(); readonly HashSet<int> taken = new(); readonly List<Item> loose = new(); readonly HashSet<string> seenKinds = new();
	public double Sold; public int Grabs, Unloads;   // counts, also for the sounds
	List<string>[] decks = { new(), new(), new(), new() }; readonly List<(Coast.Wreck w, float l, float b, float top)> solid = new(); double lookT; bool wasUnder; float fullT;

	public int Used => Hold.Sum(q => q.F.Size); public bool Room(Find f) => Used + f.Size <= Rack; public double Worth => Hold.Where(q => q.F.What == "goods").Sum(q => q.Pay);
	public int Kinds(string what) => seenKinds.Count(q => Find.Of(q)?.What == what);

	/// the wrecks of this world, each in its zone. A sea without deep water: the deepest places count as the deep ones, so nothing is out of reach
	public void Init()
	{
		Sites.Clear(); Hold.Clear(); Near.Clear(); Stock.Clear(); Dealt.Clear(); taken.Clear(); loose.Clear(); solid.Clear(); seenKinds.Clear(); Sold = 0; Item0 = null; Arm = 0; Carry = null; Use = false; wasUnder = false; if (C?.On != true) return;
		foreach (var w in C.Wrecks) Sites.Add(new Site { X = w.X, Y = w.Y, Z = w.Z, W = w });
		if (T.DeepSea) foreach (var s in Sites) s.Zone = ZoneAt(s.X, s.Z);
		else { int n = Sites.Count, i = 0; foreach (var s in Sites.OrderBy(q => T.SampleH(q.X, q.Z)).ThenBy(q => q.X)) { float r = (i++ + 0.5f) / n; s.Zone = n < 8 ? 0 : r < 0.06f ? 3 : r < 0.22f ? 2 : r < 0.46f ? 1 : 0; } }
		var rnd = new Random(Seed * 31 + 7); for (int z = 0; z < 4; z++) { var d = Find.All.Where(f => f.Special && f.Zone == z).Select(f => f.Id).ToList(); for (int i = d.Count - 1; i > 0; i--) { int k = rnd.Next(i + 1); (d[i], d[k]) = (d[k], d[i]); } string hull = "hull" + (z + 2); int at = d.IndexOf(hull); if (at > 2) { d.RemoveAt(at); d.Insert(rnd.Next(3), hull); } at = d.FindIndex(q => Find.Of(q).What == "treasure"); if (at > 0) { string first = d[at]; d.RemoveAt(at); d.Insert(0, first); } decks[z] = d; }   // the next hull early: it opens the next zone; and the first wreck of a zone always has a treasure
	}
	int ZoneAt(float x, float z) { float d = C.Level - T.SampleH(x, z); return !T.DeepSea ? 0 : d < 45 ? 0 : d < 95 ? 1 : d < 165 ? 2 : 3; }
	static uint Mix(int a, int b, int c) { uint h = (uint)(a * 73856093 ^ b * 19349663 ^ c * 83492791); h ^= h >> 13; h *= 0x5bd1e995; return h ^ h >> 15; }
	bool Lies(float x, float z, float deep = 3.7f) { if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) return false; float h = T.SampleH(x, z); if (h > C.Level - deep) return false; for (int k = 0; k < 4; k++) { float q = T.SampleH(x + (k == 0 ? 3 : k == 1 ? -3 : 0), z + (k == 2 ? 3 : k == 3 ? -3 : 0)); if (MathF.Abs(q - h) > 1.6f || q > C.Level - deep + 0.4f) return false; } return true; }

	/// deals a wreck its things: two or three from the deck of its zone (what is left of a shallower one counts too), the rest goods
	public void Open(Site s)
	{
		if (s.Open) return; s.Open = true; var rnd = new Random((int)(Mix(Seed, (int)s.X, (int)s.Z) & 0x7fffffff)); var ids = new List<string>(); int left = Math.Max(1, Sites.Count(q => !q.Open && q.W != null && q.Zone == s.Zone) + 1), deck = decks[s.Zone].Count(q => !Dealt.Contains(q));
		int want = Math.Clamp((int)MathF.Ceiling(deck / (float)left), 2, 4); for (int z = s.Zone; z >= 0 && ids.Count < want; z--) foreach (var id in decks[z]) { if (ids.Count >= want) break; if (!Dealt.Contains(id)) { Dealt.Add(id); ids.Add(id); } }
		if (!T.DeepSea) for (int z = s.Zone + 1; z < 4 && ids.Count < want; z++) foreach (var id in decks[z]) { if (ids.Count >= want) break; if (!Dealt.Contains(id)) { Dealt.Add(id); ids.Add(id); } }   // no deep places here: what belongs there comes last
		var goods = Find.All.Where(f => !f.Special && f.Zone == s.Zone && !Find.Loose.Contains(f)).ToList(); int n = Math.Max(4 + rnd.Next(2), ids.Count + 2); while (ids.Count < n) ids.Add(goods[rnd.Next(goods.Count)].Id);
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
	Item Put(Site s, Find f, float x, float z, Random rnd) { var i = new Item { F = f, X = x, Z = z, Y = T.SampleH(x, z), Rot = (float)rnd.NextDouble() * MathF.Tau, Pay = Math.Round(f.Pay * (0.85 + 0.3 * rnd.NextDouble()) / 50) * 50, At = s, Key = -1 }; s?.Items.Add(i); return i; }
	static (float l, float b, float top) Dims(Coast.Wreck w) { if (w == null || w.Kind == "test") return (0, 0, 0); var m = WebModels.Get(w.Kind + "@0"); return m == null ? (24, 7, 2) : (Math.Min(m.Box.Size.X, 40), Math.Min(m.Box.Size.Z, 9), w.Kind == "wreckTrawl" ? 3 : 2.2f); }
	static bool Inside(Coast.Wreck w, float l, float b, float x, float z) { if (w == null || l <= 0) return false; float dx = x - w.X, dz = z - w.Z, c = MathF.Cos(w.Rot), s = MathF.Sin(w.Rot), u = (dx * c + dz * s) / (l / 2), v = (-dx * s + dz * c) / (b / 2); return u * u + v * v < 1; }
	/// the top of a wreck there: the submarine goes over it, not through it
	public float Solid(float x, float z) { float m = -1e9f; foreach (var q in solid) if (Inside(q.w, q.l, q.b, x, z)) m = Math.Max(m, q.w.Y + q.top); return m; }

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
	public bool InReach(Item i) { var r = Root; float dy = S.Y - Sub.Keel - i.Y; return new Vector2(i.X - r.X, i.Z - r.Z).Length() < Reach && dy < ReachDown; }
	public bool Full => Item0 != null && !Room(Item0.F);

	public void Step(float dt)
	{
		if (!S.On || C?.On != true || dt <= 0) { if (!S.On) { Item0 = Carry = null; Arm = 0; Use = false; wasUnder = false; } return; } fullT -= dt;
		if ((lookT -= dt) <= 0) { lookT = 0.4; Look(); }
		if (Carry == null) { var r = Root; var b = Near.Where(InReach).OrderBy(i => new Vector2(i.X - r.X, i.Z - r.Z).LengthSquared()).FirstOrDefault(); if (Arm <= 0 || Item0 == null || !Near.Contains(Item0) || !InReach(Item0)) Item0 = b; }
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
		solid.Clear(); Near.Clear(); float x = S.X, z = S.Z; foreach (var s in Sites) { float d = MathF.Max(MathF.Abs(s.X - x), MathF.Abs(s.Z - z)); if (d > 260) continue; if (s.W != null) { if (!s.Open) Open(s); var (l, b, top) = Dims(s.W); solid.Add((s.W, l, b, top)); if (d < 120) Seen?.Invoke(s.W); } Near.AddRange(s.Items); }
		int cx = (int)(x / Cell), cz = (int)(z / Cell); loose.RemoveAll(i => MathF.Abs(i.X - x) > 420 || MathF.Abs(i.Z - z) > 420); for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) if (!loose.Any(i => i.Key == (cz + j) * 4096 + cx + k) && Loose(cx + k, cz + j) is { } n && MathF.Abs(n.X - x) < 400 && MathF.Abs(n.Z - z) < 400) loose.Add(n); Near.AddRange(loose);
		if (Carry != null) Near.Remove(Carry); foreach (var i in Near) if (!i.Heard && new Vector2(i.X - x, i.Z - z).Length() < 22 && S.Y - i.Y < 14) i.Heard = true;
	}
	void Lose()
	{
		var l = new Site { X = S.X, Z = S.Z, Y = T.SampleH(S.X, S.Z), Open = true, Zone = ZoneAt(S.X, S.Z) }; int k = 0; foreach (var q in Hold.Where(q => !q.Safe).ToList()) { Hold.Remove(q); float a = k * 2.4f, r = k == 0 ? 0 : 3; k++; q.X = S.X + MathF.Cos(a) * r; q.Z = S.Z + MathF.Sin(a) * r; q.Y = T.SampleH(q.X, q.Z); q.At = l; q.Heard = true; q.Key = -1; l.Items.Add(q); }
		Sites.Add(l); Near.AddRange(l.Items); Say("The hull is leaking: you float up safely. Your haul stays down here, marked on the compass and the map");
	}
	/// back on the ground, to make room
	public void PutBack(Item i)
	{
		if (!Hold.Remove(i)) return; float x = S.X, z = S.Z; i.X = x; i.Z = z; i.Y = T.SampleH(x, z); i.Heard = true; i.Safe = false; i.Key = -1; var s = Sites.FirstOrDefault(q => q.W == null && new Vector2(q.X - x, q.Z - z).Length() < 25); if (s == null) Sites.Add(s = new Site { X = x, Z = z, Y = i.Y, Open = true, Zone = ZoneAt(x, z) }); i.At = s; s.Items.Add(i); Near.Add(i);
	}

	// ---- the quay
	public bool CanUnload => S.AtQuay && Hold.Count > 0;
	/// goods are sold; treasure, parts and chart pieces go to your store: those you decide about yourself
	public double Unload()
	{
		if (!CanUnload) return 0; double c = Worth; int kept = 0; foreach (var q in Hold) if (q.F.Special) { Stock.Add(q.F.Id); kept++; } Hold.Clear(); if (c > 0) { Money?.Earn(c, "finds from the sea"); Sold += c; } Unloads++;
		Say($"{(c > 0 ? $"Sold for € {Money.F(c)}" : "Brought ashore")}{(kept > 0 ? $"; {(kept == 1 ? "1 special find" : $"{kept} special finds")} in your store (Rack)" : "")}"); return c;
	}
	public bool SellTreasure(string id) { var f = Find.Of(id); if (f?.What != "treasure" || !S.AtQuay || !Stock.Remove(id)) return false; Money?.Earn(f.Pay, f.Name.ToLowerInvariant()); Sold += f.Pay; Say($"{f.Name} sold for € {Money.F(f.Pay)}"); return true; }

	/// what a ping hears of it
	public IEnumerable<Sub.Echo> Echoes(float x, float z, float r) { Look(); foreach (var i in Near) { float d = new Vector2(i.X - x, i.Z - z).Length(); if (d > r) continue; i.Heard = true; yield return new Sub.Echo { At = new Vector3(i.X, i.Y + 0.6f, i.Z), R = 3.6f, Kind = 3, Name = "Find" }; } }

	public class SavedItem { public string Id; public float X, Z, Rot; public double Pay; public bool Safe, Heard; } public class SavedSite { public float X, Z; public bool Lost; public List<SavedItem> Items; }
	public class Saved { public List<SavedSite> Sites = new(); public List<SavedItem> Hold = new(); public List<string> Stock = new(), Dealt = new(), Seen = new(); public List<int> Taken = new(); public double Sold; }
	static SavedItem Pack(Item i) => new() { Id = i.F.Id, X = i.X, Z = i.Z, Rot = i.Rot, Pay = i.Pay, Safe = i.Safe, Heard = i.Heard };
	public Saved Save()
	{
		if (C?.On != true || Dealt.Count == 0 && taken.Count == 0 && Hold.Count == 0 && Stock.Count == 0) return null; var hold = Hold.Select(Pack).ToList(); if (Carry != null) { var c = Pack(Carry); c.Safe = false; hold.Add(c); }
		return new Saved { Sites = Sites.Where(s => s.Open).Select(s => new SavedSite { X = s.X, Z = s.Z, Lost = s.W == null, Items = s.Items.Select(Pack).ToList() }).ToList(), Hold = hold, Stock = Stock.ToList(), Dealt = Dealt.ToList(), Seen = seenKinds.ToList(), Taken = taken.ToList(), Sold = Sold };
	}
	public void Load(Saved o)
	{
		Init(); if (o == null || C?.On != true) return; Item Un(SavedItem s, Site at) => Find.Of(s?.Id) is { } f ? new Item { F = f, X = s.X, Z = s.Z, Y = T.SampleH(s.X, s.Z), Rot = s.Rot, Pay = s.Pay, Safe = s.Safe, Heard = s.Heard, At = at, Key = -1 } : null;
		foreach (var q in o.Sites ?? new()) { if (q == null) continue; var s = q.Lost ? null : Sites.Find(w => w.W != null && MathF.Abs(w.X - q.X) < 5 && MathF.Abs(w.Z - q.Z) < 5); if (s == null) Sites.Add(s = new Site { X = q.X, Z = q.Z, Y = T.SampleH(q.X, q.Z), Zone = ZoneAt(q.X, q.Z) }); s.Open = true; s.Items = (q.Items ?? new()).Select(i => Un(i, s)).Where(i => i != null).ToList(); if (s.W == null && s.Items.Count == 0) Sites.Remove(s); }
		Hold.AddRange((o.Hold ?? new()).Select(i => Un(i, null)).Where(i => i != null)); Stock.AddRange((o.Stock ?? new()).Where(i => Find.Of(i) != null)); Dealt.AddRange(o.Dealt ?? new()); foreach (var i in o.Seen ?? new()) seenKinds.Add(i); foreach (int i in o.Taken ?? new()) taken.Add(i); Sold = o.Sold; wasUnder = S.Under;
	}
}
