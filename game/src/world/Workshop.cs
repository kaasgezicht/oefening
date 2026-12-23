using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// The workshop at the harbour quay (plan step SUB4): a part from a wreck and some money make an upgrade, for the submarine and for the rest of the company.
/// What is fitted is kept as an id in the Store, so it is saved with it; what it does is asked where it does it (Sub, Fishing, Plane, Trains). Without a submarine
/// there is no workshop and nothing changes.
public class Workshop
{
	/// Row: upgrades of the same row follow each other (the next one shows once this one is fitted)
	public record Fit(string Id, string Part, string Group, string Row, string Does, double Price);
	public static readonly Fit[] All =
	{
		new("subhull2", "hull2", "Submarine", "Hull", "A stronger hull: safe to 95 m", 15000), new("subhull3", "hull3", "Submarine", "Hull", "Safe to 165 m, where it is always night", 35000), new("subhull4", "hull4", "Submarine", "Hull", "Safe to 245 m, the deepest trench", 70000),
		new("subbatt2", "batt2", "Submarine", "Battery", "Half as long again under water", 12000), new("subbatt3", "batt3", "Submarine", "Battery", "More than twice as long as the first one", 30000),
		new("sublamps2", "lamps2", "Submarine", "Lamps", "Brighter lamps that reach half as far again", 18000), new("subrack2", "rack2", "Submarine", "Rack", "Eight places for finds in place of six", 15000),
		new("subquiet", "quiet", "Submarine", "Screw", "Silent at half speed, saves battery", 30000), new("subshock", "shock", "Submarine", "Shock coil", "Makes a giant squid let go at once", 25000),
		new("subdecoy", "decoy", "Submarine", "Music boxes", "Three to drop: what hunts you listens", 20000),
		new("boatscrew", "screw", "Boat and aeroplane", "Propeller", "The fishing boat is 3 knots faster", 15000), new("boatlight", "searchlight", "Boat and aeroplane", "Searchlight", "A long beam at night, with the lights on", 12000),
		new("trainheat", "superheater", "Trains", "Superheater", "10 % more power for all engines", 25000), new("trainroll", "bearings", "Trains", "Bearings", "All your trains roll 20 % lighter", 25000),
		new("trainwhistle", "whistle", "Trains", "Whistle", "Three brass tones for all your trains", 8000), new("stagengine", "engine", "Boat and aeroplane", "Aircraft engine", "8 % more power for the Staggerwing", 30000),
	};
	public Store Gear; public Dive D; public Money Money; public Action<string> Say = _ => { }; public int Jobs;   // (Jobs: how often something was fitted, for the sound)
	public bool There => Gear?.Has("sub") == true && D != null; public bool Has(string id) => Gear?.Has(id) == true;
	/// what each row offers now: the first of it that is not fitted, else its last
	public IEnumerable<Fit> Rows() => All.GroupBy(f => (f.Group, f.Row)).Select(g => g.FirstOrDefault(f => !Has(f.Id)) ?? g.Last());
	public bool Part(Fit f) => D.Stock.Contains(f.Part);
	/// the one before it in its row is fitted
	bool Turn(Fit f) => All.TakeWhile(q => q != f).All(q => q.Row != f.Row || q.Group != f.Group || Has(q.Id));
	/// a part that you haven't found can be ordered, at a price, once you have searched six wrecks (all of them, in a small sea)
	public double Dear(Fit f) => f.Price * 3 + 20000; public int Searched => D.Sites.Count(s => s.Open && s.W != null); public int Enough => Math.Min(6, D.Sites.Count(s => s.W != null)); public bool Orders => Searched >= Enough;
	public double Cost(Fit f) => Part(f) ? f.Price : Dear(f);
	public string Block(Fit f) => !There ? "you have no submarine" : Has(f.Id) ? "fitted" : !Turn(f) ? "the one before it comes first" : !D.AtQuay ? "at a harbour quay" : !Part(f) && !Orders ? "needs its part" : null;
	/// parts that can be fitted at once: here, and there is money for it
	public int Ready => There && D.AtQuay ? (GreenBlock == null && Money?.Has(Restoring) != false ? 1 : 0) + (RoyalBlock == null && Money?.Has(RoyalPrice) != false ? 1 : 0) + Rows().Count(f => Part(f) && Block(f) == null && Money?.Has(f.Price) != false) : 0;
	public bool Do(string id)
	{
		var f = Array.Find(All, q => q.Id == id); if (f == null) return false; var why = Block(f); if (why != null) { Say($"{f.Row}: {why}"); return false; }
		double c = Cost(f); if (Money != null && !Money.Has(c)) { Say($"Not enough money: this costs € {Trein.Money.F(c)}"); return false; }
		D.Stock.Remove(f.Part); Money?.Spend(c, $"workshop: {Find.Of(f.Part).Name.ToLowerInvariant()}"); Gear.Owned.Add(f.Id); Jobs++; Log.Info($"workshop: {f.Id} for {c:0}"); Say($"Fitted: {Find.Of(f.Part).Name}. {f.Does}"); return true;
	}
	// ---- the green engine: four pieces from the freighter and some money
	public const double Restoring = 20000; public int Pieces => Dive.Loco.Count(D.Stock.Contains); public bool Green => Has(Store.Green.Id);
	public string GreenBlock => !There ? "you have no submarine" : Green ? "restored" : Pieces < 4 ? "not all four pieces yet" : !D.AtQuay ? "at a harbour quay" : null;
	public bool Restore()
	{
		if (GreenBlock is { } why) { Say($"Green engine: {why}"); return false; } if (Money != null && !Money.Has(Restoring)) { Say($"Not enough money: this costs € {Trein.Money.F(Restoring)}"); return false; }
		foreach (var l in Dive.Loco) D.Stock.Remove(l); Money?.Spend(Restoring, "restoring the green engine"); Gear.Owned.Add(Store.Green.Id); Jobs++; Log.Info("workshop: the green engine"); Say("The green engine runs again! Choose it for a new train, or under Vehicles of a train you have"); return true;
	}
	// ---- the royal coaches: both raised from the ferry, and some money; from then on the works builds them for any train
	public const double RoyalPrice = 40000; public int Coaches => Dive.Royal.Count(D.Stock.Contains); public bool Royal => Has("royal");
	public string RoyalBlock => !There ? "you have no submarine" : Royal ? "restored" : Coaches < 2 ? "not both coaches yet" : !D.AtQuay ? "at a harbour quay" : null;
	public bool RestoreRoyal()
	{
		if (RoyalBlock is { } why) { Say($"Royal coaches: {why}"); return false; } if (Money != null && !Money.Has(RoyalPrice)) { Say($"Not enough money: this costs € {Trein.Money.F(RoyalPrice)}"); return false; }
		foreach (var l in Dive.Royal) D.Stock.Remove(l); Money?.Spend(RoyalPrice, "restoring the royal coaches"); Gear.Owned.Add("royal"); Jobs++; Log.Info("workshop: the royal coaches"); Say("The royal coaches shine again! Choose them for a new train, or under Vehicles of a train you have: tickets bring 25 % more"); return true;
	}
	/// what a harbour gives for a part you have no more use for: one that you had ordered before you found it (0: keep it)
	public double Spare(Find p) => p != null && Dive.Loco.Contains(p.Id) && Green ? 8000 : p?.What == "part" && Array.Find(All, f => f.Part == p.Id) is { } f && Has(f.Id) ? 4000 * p.Size : 0;
	/// where a part you still lack lies
	public string Where(Fit f)
	{
		int z = Math.Min(Find.Of(f.Part).Zone, D.Sites.Where(s => s.W != null).Select(s => s.Zone).DefaultIfEmpty(0).Max()); return z switch { 0 => "wreck, shallow water", 1 => "wreck, 40–90 m", 2 => "wreck, 90–160 m", _ => "in a wreck in a trench" };
	}
}
