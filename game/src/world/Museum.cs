using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// The sea museum (plan step SUB4): a hall with a garden in one of the harbour villages, a place for each of the 24 treasures of the sea. What you give stays there and is no
/// longer for sale; every find brings visitors, and they come by train (rail/Trains.Visitors.cs): two and a half passengers a day for the village's station, there
/// and back together, so 60 for all of them, and a full set counts double. The plot is one of the Farms' sites (levelled, cleared and saved with them).
public class Museum
{
	public const double Price = 60000; public const float R = 18, PerFind = 2.5f; public static readonly Find[] All = Find.All.Where(f => f.What == "treasure").OrderBy(f => f.Zone).ToArray();
	public Dive D; public Farms F; public Coast C; public Money Money; public Store Gear; public Trains Trains; public Action<string> Say = _ => { };
	/// where the plinths stand in the plot's frame (art/models/museum.py): x along the front, w away from the gate
	static readonly float[] px = { 4.4f, 8.2f, 12.0f }, pz = { -1.4f, -5.4f, -9.4f, -13.4f }; public const float Top = 0.95f;
	public static (float x, float z) Place(int i) => ((i % 2 == 0 ? -1 : 1) * px[i / 2 % 3], pz[i / 6]);

	public readonly List<string> Shown = new(); public int Visits;   // (Visits: people who came, since it opened)
	public class Group { public int N { get; set; } public int St { get; set; } public float Left { get; set; } } public readonly List<Group> In = new();   // who is inside, from which platform, and how many game minutes they stay
	Farms.Site site; public Farms.Site Site => site != null && F.Sites.Contains(site) ? site : site = F?.Sites.Find(s => s.Kind == "museum"); public bool Open => Site != null;
	public bool There => Gear?.Has("sub") == true && C?.On == true || Open; public bool Full => Shown.Count >= All.Length; public int Inside => In.Sum(g => g.N);
	/// passengers a day at the village's station, there and back
	public float PerDay => !Open ? 0 : Shown.Count * PerFind * (Full ? 2 : 1);
	public bool At(float x, float z, float m = 0) { var s = Site; if (s == null) return false; float r = R + m, dx = x - s.X, dz = z - s.Z; if (MathF.Abs(dx) > r * 1.42f || MathF.Abs(dz) > r * 1.42f) return false; float c = MathF.Cos(s.Rot), n = MathF.Sin(s.Rot); return MathF.Abs(c * dx + n * dz) < r && MathF.Abs(-n * dx + c * dz) < r; }

	/// the villages that can have it: those with a harbour
	public IEnumerable<Village> Offers => C?.On != true ? Array.Empty<Village>() : C.H.Select(h => h.V).Where(v => v != null).Distinct();
	public string Build(Village v)
	{
		if (Open) return $"The museum stands in {Site.V.Name}"; if (!There || !Offers.Contains(v)) return "It belongs in a harbour village"; if (Money != null && !Money.Has(Price)) return $"Not enough money: it costs € {Trein.Money.F(Price)}";
		var why = F.PlaceMuseum(v); if (why != null) return why; Money?.Spend(Price, $"the sea museum in {v.Name}"); Log.Info($"museum in {v.Name} at {Site.X:0},{Site.Z:0}"); return null;
	}
	public IEnumerable<Find> Ready => D == null || !Open ? Array.Empty<Find>() : All.Where(f => D.Stock.Contains(f.Id) && !Shown.Contains(f.Id));
	/// found, but sold: a collector has it now, and parts with it for half as much again
	public bool Sold(Find f) => D != null && D.Knows(f.Id) && !Shown.Contains(f.Id) && !D.Stock.Contains(f.Id) && !D.Hold.Any(i => i.F == f) && D.Carry?.F != f && !D.Sites.Any(s => s.Items.Any(i => i.F == f)); public static double Back(Find f) => Math.Round(f.Pay * 1.5 / 100) * 100;
	public bool Give(string id)
	{
		var f = Array.Find(All, q => q.Id == id); if (f == null || !Open || Shown.Contains(id) || !D.Stock.Remove(id)) return false; Shown.Add(id);
		Say(Full ? "All 24 are on show: the whole country wants to see it. Twice as many visitors!" : $"{f.Name} is on show: {PerDay:0.#} passengers a day come for the museum"); Log.Info($"museum: {id}, {Shown.Count} on show"); return true;
	}
	public bool BuyBack(string id) { var f = Array.Find(All, q => q.Id == id); if (f == null || !Open || !Sold(f)) return false; if (Money != null && !Money.Has(Back(f))) { Say($"Not enough money: the collector asks € {Trein.Money.F(Back(f))}"); return false; } Money?.Spend(Back(f), $"{f.Name.ToLowerInvariant()}, bought back"); D.Stock.Add(id); return Give(id); }

	/// people got off for the museum; after an hour or two they want to go home
	public void Came(int n, int station) { Visits += n; In.Add(new Group { N = n, St = station, Left = 60 + (Visits * 37 % 60) }); }
	public void Step(double dt, float timeSpeed) { for (int i = In.Count - 1; i >= 0; i--) if ((In[i].Left -= (float)dt * timeSpeed / 60) <= 0) { Trains?.GoHome(In[i].St, In[i].N); In.RemoveAt(i); } }

	public class Saved { public List<string> Shown { get; set; } public int Visits { get; set; } public List<Group> In { get; set; } }
	public Saved Save() => Shown.Count == 0 && Visits == 0 ? null : new() { Shown = Shown.ToList(), Visits = Visits, In = In.ToList() };
	public void Load(Saved o) { Shown.Clear(); In.Clear(); Visits = o?.Visits ?? 0; site = null; foreach (var i in o?.Shown ?? new()) if (All.Any(f => f.Id == i) && !Shown.Contains(i)) Shown.Add(i); In.AddRange(o?.In ?? new()); }
}
