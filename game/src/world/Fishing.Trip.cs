using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The fishing trip: choices, no reflex game. A shoal swims round its ground (gulls above it, dark water, the sonar) at a depth that
// belongs to the fish; the net is set shallow, in the middle or deep and towed through it at 2-4 knots. A full or fast net strains
// and tears; near a wreck a deep net snags (stop to free it), but the best fish are there. The catch loses its freshness, harbours
// pay by demand (it drops as you sell and recovers in days) and post orders. The log keeps records; all of it is in the save.
public partial class Fishing
{
	public class Lot { public string Fish; public float Kg, Price, Age; }
	public class Wish { public string Fish; public float Kg; public double Until; }
	public class Market { public Dictionary<string, float> Dem = new(); public Wish O; public double Day, Next; }
	public class FishRec { public double Kg, Best, Pay; }
	public class CatchLog { public int Hint, Trips, Orders, Torn; public double BestTrip; public Dictionary<string, FishRec> Fish = new(); }

	/// the fish: price a kg, how deep they swim (0 surface .. 1 bottom), and whether they rise at night
	public static readonly (string name, float price, float depth, bool rises)[] Kinds = { ("herring", 18, 0.2f, true), ("mackerel", 22, 0.4f, true), ("cod", 30, 0.66f, true), ("plaice", 26, 0.88f, false) };
	public static readonly float[] NetAt = { 0.2f, 0.5f, 0.85f }; public static readonly string[] NetName = { "Shallow", "Middle", "Deep" };
	public const float TowV = 1.8f, TowMax = 2.1f, ShoalR = 50, NetKg = 130;   // m/s, m/s, m, kg a basic net holds before it strains
	public double Clk; public CatchLog Log1 = new(); public readonly Dictionary<Coast.Harbour, Market> Markets = new(); readonly List<Coast.Gull> mine = new();
	public Func<double> Days = () => 0; public Func<float> Rough = () => 0;   // game days so far; the weather 0 calm .. 1 gale
	public float NetCap => NetKg * NetMul;

	/// where a ground's shoal is now: x, z and (as Y) its depth, 0 at the surface to 1 at the bottom
	public Vector3 Shoal(Ground g)
	{
		float a = (float)(Clk * (Math.Tau / 420) % Math.Tau) + g.Ph, r = IsWreck(g) ? 42 : 38; var k = Kinds.First(q => q.name == g.Fish);
		return new Vector3(g.X + MathF.Cos(a) * r, Math.Clamp(k.depth + 0.07f * MathF.Sin((float)(Clk / 170 % Math.Tau) + g.Ph * 3) - (k.rises && Night() ? 0.15f : 0), 0.08f, 0.93f), g.Z + MathF.Sin(a) * r);
	}
	public (Ground g, float d, Vector3 at)? NearestShoal(float x, float z)
	{
		Ground b = null; float bd = 1e18f; Vector3 bp = default;
		foreach (var g in G) { if (MathF.Abs(g.X - x) - 60 > bd || MathF.Abs(g.Z - z) - 60 > bd) continue; var p = Shoal(g); float d = new Vector2(p.X - x, p.Z - z).Length(); if (d < bd) { bd = d; b = g; bp = p; } }
		return b == null ? null : (b, bd, bp);
	}
	public float SeaDepth(float x, float z) => Math.Max(1, C.Level - T.SampleH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W)));
	/// the depth is known: the sonar shows it, or the net is down among the fish
	public bool DepthKnown => Drv != null && NearestShoal(Drv.X, Drv.Z) is { } q && q.d < 144 && (SonarShown || Of(Drv).NetSt == "out" && Of(Drv).Near > 0.1f);
	static float Sm(float a, float b, float x) { float u = Math.Clamp((x - a) / (b - a), 0, 1); return u * u * (3 - 2 * u); }

	public void SetNetDepth(int d) { if (Drv != null) Of(Drv).NetD = Math.Clamp(d, 0, 2); }

	/// kg a second into a net: how near the shoal, the depth, the towing speed, the stock, the weather, the wreck
	public float Rate(Ground g, float near, float match, float v) =>
		2.6f * NetMul * g.Stock * near * match * (0.35f + 0.65f * Sm(0.3f, 1, v) - Math.Clamp((v - TowMax) * 0.4f, 0, 0.6f)) * (1 + 0.4f * Rough()) * (IsWreck(g) ? 1.4f : 1);

	void NetStep(Coast.Boat b, BoatState s, float dt)
	{
		if (s.Mend > 0 && (s.Mend -= dt) <= 0) { s.Mend = 0; Say("The net is mended"); }
		s.SnagT -= dt;
		if (s.NetSt == "out")
		{
			s.Net = Math.Min(1, s.Net + dt / 12); s.NetY += Math.Clamp(NetAt[s.NetD] - s.NetY, -dt * 0.07f, dt * 0.07f); float v = MathF.Abs(s.V);
			s.Near = s.Match = 0;
			if (NearestShoal(b.X, b.Z) is { } q)
			{
				s.Near = 1 - Sm(18, ShoalR, q.d); if (Beasts?.Scatter > 0) s.Near *= 1 - Beasts.Scatter; s.Match = Math.Clamp(1.2f - MathF.Abs(s.NetY - q.at.Y) / 0.3f, 0, 1); float k = Rate(q.g, s.Near, s.Match, v) * s.Net; if (k > 0) { s.Fill += dt * k; s.G = q.g; }
				if (IsWreck(q.g) && !s.Snag && s.SnagT <= 0 && s.NetY > 0.7f && s.Net > 0.5f && new Vector2(q.g.X - b.X, q.g.Z - b.Z).Length() < 24) { s.Snag = true; Say("The net is caught on the wreck! Stop the engine to free it"); }
			}
			if (s.Snag && Order <= 0 && v < 0.6f) { s.Snag = false; s.SnagT = 25; Say("The net is free: fish round the wreck, not over it"); }
			float want = 0.08f + 0.75f * s.Fill / NetCap + Math.Max(0, v - TowMax) * 0.35f + 0.12f * Rough() + (s.Snag ? 0.65f : 0); if (Beasts?.Pull > 0) want += Beasts.Pull; s.Strain += (want - s.Strain) * Math.Min(1, dt * 0.35f);
			if (s.Strain > 0.98f) { s.Fill *= 0.25f; s.Torn = true; s.Snag = false; s.NetSt = "haul"; Log1.Torn++; Say("The net tore: most of the fish are gone. Haul before the strain turns red, and tow slowly"); }
		}
		else if (s.NetSt == "haul")
		{
			s.Net = Math.Max(0, s.Net - dt / 15); s.Strain = Math.Max(0, s.Strain - dt / 12); s.NetY = Math.Max(0, s.NetY - dt * 0.07f);
			if (s.Net <= 0) Land(b, s);
		}
		else s.Near = s.Match = 0;
	}

	/// the net comes aboard: the catch by kind, a little of another fish among it
	void Land(Coast.Boat b, BoatState s)
	{
		s.NetSt = null; if (s.Torn) { s.Torn = false; s.Mend = 45; }
		int kg = (int)Math.Min(HoldKg - s.Kg, MathF.Round(s.Fill)); s.Fill = 0;
		if (kg <= 0 || s.G == null) { Say(s.Mend > 0 ? "An empty, torn net: the crew mends it (45 s)" : "The net came up empty: tow it through the dark water under the gulls, at the fish's depth"); return; }
		s.G.Stock = Math.Max(0, s.G.Stock - kg / 900f); var by = Kinds[rnd.Next(Kinds.Length)]; int k2 = by.name != s.G.Fish && kg >= 30 ? (int)(kg * (0.04f + R() * 0.1f)) : 0;
		s.FishName = s.G.Fish; s.Price = s.G.Price; Put(s, s.G.Fish, kg - k2, s.G.Price); if (k2 > 0) Put(s, by.name, k2, by.price);
		var rec = RecOf(s.G.Fish); bool best = kg - k2 > rec.Best && rec.Best > 0; rec.Best = Math.Max(rec.Best, kg - k2); s.DeckT = 0;
		BowSpray?.Invoke(b.X - MathF.Cos(b.Hd) * 6.5f, s.Py + 0.6f, b.Z - MathF.Sin(b.Hd) * 6.5f, 0.6f);
		Say($"{kg - k2} kg of {s.G.Fish}" + (k2 > 0 ? $" and {k2} kg of {by.name}" : "") + " on deck" + (best ? ": your best haul of it" : "") + (s.Mend > 0 ? ". The crew mends the net (45 s)" : s.Kg >= HoldKg - 1 ? ". The hold is full: sell it while it is fresh" : ""));
	}
	public void Put(BoatState s, string fish, float kg, float price)
	{
		if (kg <= 0) return; var l = s.Lots.FirstOrDefault(q => q.Fish == fish); if (l == null) { s.Lots.Add(new Lot { Fish = fish, Kg = kg, Price = price }); return; }
		float t = l.Kg + kg; l.Price = (l.Price * l.Kg + price * kg) / t; l.Age = l.Age * l.Kg / t; l.Kg = t;
	}
	FishRec RecOf(string f) { if (!Log1.Fish.TryGetValue(f, out var r)) Log1.Fish[f] = r = new FishRec(); return r; }

	// ---- freshness and what the harbours pay
	/// 1 for three minutes, then a percent less every 12 s, never under 0.4
	public static float Fresh(Lot l) => Math.Clamp(1 - (l.Age - 180) / 1200, 0.4f, 1);
	public static float Fresh(BoatState s) { float k = s.Kg; return k <= 0 ? 1 : s.Lots.Sum(l => Fresh(l) * l.Kg) / k; }
	static float Base(Coast.Harbour h, int f) { uint n = (uint)((int)h.X * 73856093 ^ (int)h.Z * 19349663 ^ (f + 1) * 83492791); n ^= n >> 13; n *= 1274126177; n ^= n >> 16; return 0.85f + n % 1000 / 1000f * 0.35f; }
	public Market MarketOf(Coast.Harbour h)
	{
		double now = Days();
		if (!Markets.TryGetValue(h, out var m)) { Markets[h] = m = new Market { Day = now, Next = now + (R() < 0.6f ? 0 : R() * 0.6) }; }
		float dd = (float)Math.Clamp(now - m.Day, 0, 100); m.Day = now;
		for (int f = 0; f < Kinds.Length; f++) { float b = Base(h, f), v = m.Dem.GetValueOrDefault(Kinds[f].name, b); m.Dem[Kinds[f].name] = v + Math.Clamp(b - v, -dd * 0.3f, dd * 0.3f); }
		if (m.O != null && now > m.O.Until) { m.O = null; m.Next = now + 0.3 + R() * 0.7; }
		if (m.O == null && now >= m.Next)
		{
			var near = G.Where(g => new Vector2(g.X - h.X, g.Z - h.Z).Length() < 4000).ToList(); string f = near.Count > 0 ? near[rnd.Next(near.Count)].Fish : Kinds[rnd.Next(Kinds.Length)].name;
			m.O = new Wish { Fish = f, Kg = 100 + 50 * rnd.Next(5), Until = now + 1 };
		}
		return m;
	}
	public const float OrderBonus = 0.4f;
	public double Quote(Coast.Harbour h, List<Lot> lots)
	{
		var m = MarketOf(h); double p = 0; foreach (var l in lots) p += l.Price * Fresh(l) * (l.Kg * m.Dem[l.Fish] + (m.O?.Fish == l.Fish ? OrderBonus * Math.Min(l.Kg, m.O.Kg) : 0)); return Math.Round(p / 10) * 10;
	}
	public void SellAt(Coast.Harbour h, BoatState s)
	{
		var m = MarketOf(h); double pay = Quote(h, s.Lots); float kg = s.Kg; string what = s.Lots.Count == 1 ? s.Lots[0].Fish : "fish", name = h.V?.Name ?? "the harbour", extra = "";
		Money?.Earn(pay, $"{kg:0} kg of {what}"); Ledger.Current?.Add("boat", "Fishing boat", "boat", "inc", pay); Ledger.Current?.Add("boat", "Fishing boat", "boat", "fish", kg);
		foreach (var l in s.Lots)
		{
			var r = RecOf(l.Fish); r.Kg += l.Kg; r.Pay = Math.Max(r.Pay, l.Price * Fresh(l) * m.Dem[l.Fish]); m.Dem[l.Fish] = Math.Max(0.35f, m.Dem[l.Fish] - l.Kg / 1000);
			if (m.O?.Fish == l.Fish) { m.O.Kg -= l.Kg; if (m.O.Kg <= 0.5f) { extra = $". The order for {l.Fish} is filled"; Log1.Orders++; m.O = null; m.Next = m.Day + 0.5 + R() * 0.7; } else extra = $". Still wanted: {m.O.Kg:0} kg of {l.Fish}"; }
		}
		Log1.Trips++; Beasts?.NewTrip(); bool best = pay > Log1.BestTrip && Log1.BestTrip > 0; Log1.BestTrip = Math.Max(Log1.BestTrip, pay); s.Lots.Clear();
		Say($"Sold {kg:0} kg of {what} at {name} for € {Trein.Money.F(pay)}{(best ? ", your best trip" : "")}{extra}");
	}

	// ---- the first trip: three short hints
	void Hints()
	{
		var s = Of(Drv); if (Log1.Hint == 1 && s.NetSt == null && NearestShoal(Drv.X, Drv.Z) is { } q && q.d < 110) { Log1.Hint = 2; Say("2/3 · Set the net here and tow it slowly (2 to 4 knots) through the dark water. The gauge shows if it hangs at the fish's depth"); }
		else if (Log1.Hint == 2 && s.NetSt == "out" && s.Fill > NetCap * 0.5f) { Log1.Hint = 3; Say("3/3 · Haul before the strain turns red. Then sell at a harbour while the fish are fresh"); }
	}

	public string NetText()
	{
		var s = Of(Drv); if (Beasts?.Line is { } bl) return bl; if (s.Snag) return "Net: caught, stop!"; if (s.Mend > 0) return $"Net: mending, {s.Mend:0} s"; if (s.NetSt == "haul") return $"Net: hauling, {(1 - s.Net) * 100:0} %"; if (s.NetWant) return "Net: ready, slowing down"; if (s.NetSt != "out") return "Net: on deck";
		if (s.Net < 1) return $"Net: going out, {s.Net * 100:0} %"; if (MathF.Abs(s.V) > TowMax + 0.2f) return "Net: too fast"; if (s.Near < 0.1f) return s.Fill >= 1 ? $"Net: {s.Fill:0} kg, no fish here" : "Net: no fish here";
		if (s.Match < 0.4f && NearestShoal(Drv.X, Drv.Z) is { } q) return q.at.Y > s.NetY ? "Net: the fish are deeper" : "Net: the fish are higher"; return $"Net: {s.G?.Fish}, about {s.Fill:0} kg";
	}

	// ---- the save: the log, markets that were visited, fish left in holds (null in older saves: a fresh start)
	public class SavedMarket { public float X, Z; public Market M; }
	public class SavedHold { public float X, Z; public int B; public List<Lot> Lots; }
	public class Saved { public CatchLog Log; public double Clk; public List<SavedMarket> Markets; public List<SavedHold> Holds; public List<float[]> Wrecks; public FishMonsters.Saved Beasts; }
	public Saved Save()
	{
		if (C?.On != true) return null; var o = new Saved { Log = Log1, Clk = Clk, Markets = Markets.Select(q => new SavedMarket { X = q.Key.X, Z = q.Key.Z, M = q.Value }).ToList(), Holds = new(), Wrecks = Known.Count > 0 ? Known.Select(g => new[] { g.X, g.Z }).ToList() : null, Beasts = Beasts?.Save() };
		foreach (var h in C.H) for (int i = 0; i < h.Boats.Count; i++) if (Of(h.Boats[i]) is { } s && s.Lots.Count > 0) o.Holds.Add(new SavedHold { X = h.X, Z = h.Z, B = i, Lots = s.Lots.ToList() });
		return o;
	}
	public void Load(Saved o)
	{
		Beasts?.Load(o?.Beasts); Known.Clear(); Markets.Clear(); Log1 = o?.Log ?? new(); Log1.Fish ??= new(); if (o == null || C?.On != true) return; Clk = o.Clk;
		Coast.Harbour At(float x, float z) => NearestH(x, z) is { } q && q.d < 60 ? q.h : null;
		foreach (var q in o.Wrecks ?? new()) if (q?.Length == 2 && G.Find(g => IsWreck(g) && MathF.Abs(g.X - q[0]) < 5 && MathF.Abs(g.Z - q[1]) < 5) is { } w) Known.Add(w);
		foreach (var m in o.Markets ?? new()) if (At(m.X, m.Z) is { } h && m.M != null) { m.M.Dem ??= new(); Markets[h] = m.M; }
		foreach (var q in o.Holds ?? new()) if (At(q.X, q.Z) is { } h && q.B < h.Boats.Count && q.Lots != null && Of(h.Boats[q.B]) is { } s) { s.Lots.Clear(); s.Lots.AddRange(q.Lots); }
	}
}
