using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The store (the web's Store in fleet.js): what can be bought with the company's money and is then owned for this game (saved).
// The items that exist in the port so far: the DHC-2 Beaver, the rescue helicopter and the Canadair CL-415 (the Staggerwing comes
// with the game). Road vehicles, the express locomotive and the mining drill join the list when their systems are ported.
public class Store
{
	public record Item(string Id, string Name, string Sub, double Price, string[] Specs, string Desc, string Model);
	public static readonly Item[] Items =
	{
		new("beaver", "DHC-2 Beaver", "Amphibian bush plane", 450000, new[] { "Floats and retractable wheels", "Lakes, the sea and airstrips", "Cargo flights between airstrips" },
			"The de Havilland Canada bush plane on amphibious floats: it lands on water as well as on airstrips, with wheels that fold into the floats.", "beaver_body"),
		new("sub", "Salvage submarine", "For wrecks and what lies on the sea floor", 350000, new[] { "Dives to 45 m from a harbour", "Lamps, and a battery that fills at the surface", "Never sinks: it floats up by itself" },
			"A round little submarine of brass and yellow with one big window, for a crew of two. Sail out, dive, and look among the kelp and the wrecks. The battery lasts about eight minutes at half speed and fills by itself at the surface.", "art:submarine"),
		new("heli", "Rescue helicopter", "Twin-engine, with a rescue winch", 600000, new[] { "Hovers and lands on helipads", "A helipad at every airfield", "Rescue and supply missions" },
			"The orange rescue helicopter with a winch over its sliding door. Take missions at a helipad: injured hikers on mountain slopes, people in the water, supplies for lighthouses and villages. Paid when done.", "heli_body"),
		new("cl415", "Canadair CL-415", "Amphibious water bomber", 1200000, new[] { "Lands on water and runways", "Scoops 6 137 L in 12 s", "Forest-fire missions" },
			"The yellow Québec water bomber. Skim a lake or the sea at 100–180 km/h to fill the tanks and drop the water on the flames. Paid when the fire is out, more if less forest burned.", "cl415_body"),
	};
	/// the second locomotive: not among the vehicles you steer, but chosen for a train (Ui.Trains.cs); raised from the freighter and restored (Workshop), or bought
	public static readonly Item Green = new("locogreen", "Green engine", "A second locomotive for your trains", 180000, new[] { "Small and light: fits on shorter track", "A little slower uphill with a long train", "Everyone wants to ride behind it: tickets bring 10 % more" },
		"The green engine with its brass dome went down with a ship, long ago, in a hold that nobody has opened since. Find it with the submarine, bring it up in four pieces and have it restored, or let a workshop build a new one.", "loco");
	public readonly HashSet<string> Owned = new();
	public Money Money; public Action<string> Say = _ => { };
	public bool Has(string id) => Owned.Contains(id);
	public bool Buy(string id)
	{
		var it = id == Green.Id ? Green : Items.FirstOrDefault(q => q.Id == id); if (it == null || Owned.Contains(id)) return false;
		if (Money != null && !Money.Has(it.Price)) { Say($"Not enough money: {it.Name} costs € {Money.F(it.Price)}"); return false; }
		Money?.Spend(it.Price, it.Name); Owned.Add(id); Say($"Bought: {it.Name}. {(id == Green.Id ? "Choose it when you buy a train, or under Vehicles of a train you have" : "It is with your vehicles now")}"); return true;
	}
	public void Load(List<string> o) { Owned.Clear(); if (o != null) foreach (var s in o) Owned.Add(s); }
}
