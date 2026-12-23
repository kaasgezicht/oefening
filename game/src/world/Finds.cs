using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// One kind of thing on the sea floor (plan step SUB3). What: goods (sold at once), treasure (sell it or keep it for a museum), part (for the workshop),
/// chart (a third of a riddle). Zone: 0 shelf, 1 slope, 2 basin, 3 trench. Size: places in the rack of six.
public record Find(string Id, string What, string Name, int Size, double Pay, string Model, int Zone, string Text)
{
	public bool Special => What is not ("goods" or "royal" or "contract");
	static Find G(string id, string name, int size, double pay, string model, int zone, string text) => new(id, "goods", name, size, pay, model, zone, text);
	static Find T(string id, string name, int size, double pay, string model, int zone, string text) => new(id, "treasure", name, size, pay, model, zone, text);
	static Find P(string id, string name, int size, string model, int zone, string text) => new(id, "part", name, size, 0, model, zone, text);
	static Find C(int n, int zone) => new($"chart{n}", "chart", $"Piece {(n - 1) % 3 + 1} of chart {(char)('A' + (n - 1) / 3)}", 1, 0, "bottle", zone, "A corner of a sea chart. Three pieces make one riddle.");
	public static readonly Find[] All =
	{
		G("tin", "Crate of tin", 1, 2600, "crate", 0, "Bars of tin, still in their straw."), G("wine", "Barrel of wine", 1, 2200, "barrel", 0, "Salty on the outside, excellent on the inside."), G("oil", "Jar of oil", 1, 2900, "jar", 0, "Two thousand years old and still sealed."),
		G("anchor", "Old anchor", 2, 4200, "anchor", 0, "Every harbour café wants one by the door."), G("tools", "Crate of tools", 1, 2300, "crate", 0, "A little rust, nothing a brush won't fix."),
		G("copper", "Crate of copper", 1, 4300, "crate", 1, "Green outside, red inside."), G("rum", "Barrel of rum", 1, 3900, "barrel", 1, "The sea has not made it any weaker."), G("vase", "Painted jar", 1, 4800, "jar", 1, "Dancing dolphins all the way round."),
		G("silver", "Crate of silver", 1, 6500, "crate", 2, "Black with age; it polishes up nicely."), G("port", "Barrel of port", 1, 5400, "barrel", 2, "Laid down to rest, a long time ago."),
		G("gold", "Crate of gold bars", 2, 12000, "crate", 3, "Heavier than it looks, and it looks heavy."), G("amber", "Jar of amber", 1, 8000, "jar", 3, "Warm light, even down here."),
		new("sucker", "goods", "Giant sucker", 1, 14000, "sucker", 9, "Off the arm of a giant squid. It will not let go of the wall."),   // (zone 9: lies nowhere; world/Monsters.cs)
		// in the iron chests of the three charts (zone 9: dealt nowhere; world/Charts.cs)
		new("hoard1", "goods", "Smuggler's savings", 2, 16000, "chest", 9, "All in small change. It took a long time to save."), new("hoard2", "goods", "Pilot's gold", 2, 28000, "chest", 9, "He drew three charts, so he would not forget. Then he forgot the charts."), new("hoard3", "goods", "The lost dowry", 2, 48000, "chest", 9, "The wedding went on without it, and was a very good one."),
		// on the way, between the wrecks
		G("lost", "Lost crate", 1, 1100, "crate", 0, "Fell off a deck in some storm."), G("keg", "Small barrel", 1, 1000, "barrel", 0, "Nobody remembers whose."), G("pot", "Clay jar", 1, 1300, "jar", 0, "Home of a very small octopus, until today."), G("hook", "Small anchor", 2, 1900, "anchor", 0, "Its boat sailed on without it."),
		T("bell", "Ship's bell", 1, 5200, "bell", 0, "It still rings, a little lower than it used to."), T("cat", "The captain's cat", 1, 6400, "cat", 0, "Gilded wood. It looks as if it knew all along."), T("purse", "Chest of coins", 2, 7800, "chest", 0, "Forty different kings, all looking to the left."), T("clock", "Clockwork", 1, 4600, "gear", 0, "Part of a clock that showed the tides."),
		T("letter", "Letter in a bottle", 1, 3800, "bottle", 0, "\"Dear Anna, the soup is getting worse.\""), T("amphora", "Amphora with a ship", 1, 5000, "jar", 0, "The painter had clearly never seen a ship."), T("bower", "Bower anchor", 2, 5600, "anchor", 0, "From the biggest ship that ever called here."), T("cask", "Admiral's cask", 1, 4400, "barrel", 0, "Empty. The admiral would like it known that it leaked."),
		T("watchbell", "Watch bell", 1, 7600, "bell", 1, "Eight strokes: supper."), T("lucky", "Lucky cat", 1, 8800, "cat", 1, "One of a pair. The other one was luckier."), T("dowry", "Dowry chest", 2, 10500, "chest", 1, "Linen, silver, and a list of who gave what."), T("astro", "Star wheel", 1, 8200, "gear", 1, "Turn it, and it shows tonight's sky."),
		T("recipe", "Recipe in a bottle", 1, 6000, "bottle", 1, "Fish soup for ninety. Possibly the one Anna was told about."), T("oracle", "Oracle's jar", 1, 7000, "jar", 1, "The answer inside is 'maybe'."),
		T("silverbell", "Silver bell", 1, 12500, "bell", 2, "Rings by itself when the weather turns."), T("temple", "Temple cat", 1, 15000, "cat", 2, "People once brought it fish. You may too."), T("galleon", "Galleon treasure", 2, 19000, "chest", 2, "Exactly what you hope to find in a galleon."), T("planets", "Planet machine", 1, 14000, "gear", 2, "Six planets, and a button nobody dares to press."),
		T("songs", "Songs in a bottle", 1, 10000, "bottle", 2, "Hold it to your ear."), T("king", "King's jar", 1, 12000, "jar", 2, "He kept his marbles in it."),
		T("crown", "Crown jewels", 2, 32000, "chest", 3, "They were wondering where these had gone."), T("deepbell", "Bell of the deep", 1, 22000, "bell", 3, "You hear it long after it has stopped."), T("sun", "Sun wheel", 1, 26000, "gear", 3, "It is warm. Nobody knows why."), T("seacat", "The sea cat", 1, 28000, "cat", 3, "It was not looking this way a moment ago."),
		P("hull2", "Steel ribs", 2, "plates", 0, "For the submarine: a hull for 95 m."), P("batt2", "Battery cells", 2, "crate", 0, "For the submarine: a bigger battery."), P("cutter", "Cutting torch", 1, "gear", 0, "For the submarine: opens hatches."), P("rack2", "Steel basket", 2, "plates", 0, "For the submarine: a bigger rack."), P("superheater", "Superheater", 2, "gear", 0, "For your steam locomotives: more power."), P("screw", "Bronze propeller", 2, "gear", 0, "For the fishing boat: faster."),
		P("hull3", "Pressure rings", 2, "plates", 1, "For the submarine: a hull for 165 m."), P("batt3", "Silver cells", 2, "crate", 1, "For the submarine: the biggest battery."), P("lamps2", "Arc lamps", 1, "bell", 1, "For the submarine: light in the deep."), P("bearings", "Roller bearings", 1, "gear", 1, "For your coaches and wagons: they roll easier."), P("searchlight", "Searchlight", 1, "bell", 1, "For the fishing boat."),
		P("hull4", "Titanium shell", 2, "plates", 2, "For the submarine: a hull for 245 m."), P("quiet", "Quiet screw", 2, "gear", 2, "For the submarine: nobody hears you."), P("decoy", "Music box", 1, "bell", 1, "For the submarine: the deep loves a tune."), P("shock", "Shock coil", 1, "gear", 2, "For the submarine: big arms let go."), P("engine", "Aircraft engine", 2, "crate", 2, "For the Staggerwing: more power."), P("whistle", "Three-tone whistle", 1, "bell", 2, "For your locomotives. You will want to hear it."),
		P("loco1", "Locomotive boiler", 2, "barrel", 1, "A piece of the green locomotive."), P("loco2", "Locomotive wheels", 2, "gear", 1, "A piece of the green locomotive."), P("loco3", "Locomotive cab", 2, "plates", 1, "A piece of the green locomotive."), P("loco4", "Locomotive tender", 2, "crate", 1, "A piece of the green locomotive."),
		new("royal1", "royal", "Royal saloon coach", 2, 0, "plates", 9, "Velvet chairs, all still in their places. For the workshop."), new("royal2", "royal", "Royal dining coach", 2, 0, "plates", 9, "Ninety plates, and not one of them broken. For the workshop."),   // (raised from the ferry; world/Dive.Ferry.cs)
		new("cargo", "contract", "Sealed crate", 2, 0, "crate", 9, "Somebody is waiting for this. For the contract."),   // (world/Contracts.cs)
		C(1, 0), C(2, 0), C(3, 0), C(4, 1), C(5, 1), C(6, 1), C(7, 2), C(8, 2), C(9, 2),
	};
	static readonly Dictionary<string, Find> byId = All.ToDictionary(q => q.Id); public static Find Of(string id) => id != null && byId.TryGetValue(id, out var f) ? f : null;
	/// what lies loose between the wrecks
	public static readonly Find[] Loose = { Of0("lost"), Of0("keg"), Of0("pot"), Of0("hook") }; static Find Of0(string id) => All.First(q => q.Id == id);
	public static readonly int Treasures = All.Count(q => q.What == "treasure");
}
