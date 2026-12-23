using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A tip while the world is made (the web's js/facts.js, what is true for this version): another one every ten seconds, never the same twice in a
// row of all of them, and only what fits: no boats for a world without sea, no "it takes a minute" for a small one. Keys as {row of Keymap}.
public class Facts
{
	/// Fits: the world that is being made, and the save it comes from (null: a new game)
	public record Fact(string Text, Func<WorldParams, SaveData, bool> Fits = null);
	static bool Sea(WorldParams p, SaveData s) => p.mapStyle != "land";
	static bool Big(WorldParams p, SaveData s) => p.worldSize >= 32768;
	static bool New(WorldParams p, SaveData s) => s == null;
	public static readonly Fact[] All =
	{
		new("Villages grow with every passenger you bring: a hamlet becomes a village, and a village a town."),
		new("A station works where the track passes close to a village. The nearer the houses, the better."),
		new("{map.speed} makes time go slower or faster, up to 8 times."),
		new("{map.map} opens the map. Click something to see what it is, and again to go there."),
		new("Click the clock ({map.clock}) for the time of day, the season and the weather."),
		new("{map.need} goes to what needs you: a train that is stuck, or a platform that is full."),
		new("Click a village: with enough passengers it can have a sawmill or a farm, and then there is wood or grain for your wagons."),
		new("Passengers pay by distance, and less when the trip was slow."),
		new("Goods pay by the ton and the kilometre: far away is where the money is."),
		new("The Route tool finds its own way between two points, with bridges and tunnels where it needs them."),
		new("A bridge or a tunnel costs much more than plain track. The way round is longer, but often cheaper."),
		new("Two trains on one line need a place to pass: the Parallel tool lays a second track beside the first."),
		new("Signals keep trains apart. A train waits at red until the track ahead of it is free."),
		new("A heavy train is slow on a steep line. A longer, flatter way can be the faster one."),
		new("Ride along in the cab: click a train, then Cab. With its driver off, you drive."),
		new("Short of money? A click on it opens the company, and the bank there lends up to € 500.000."),
		new("Only want to build? Company, Money has a switch that makes everything free."),
		new("The game keeps itself when you go back to the main menu. Your own saves stay beside it."),
		new("New track may climb 4 % and curve at 150 m. Settings, Playing has other limits for this game.", New),
		new("Three small goals at a time wait under the money, and none of them is in a hurry.", New),
		new("Goals can be switched on in this game too: Company, Goals.", (p, s) => s != null && s.Goals?.On != true),
		new("In winter the snow stays on the roofs and the lakes freeze over."),
		new("A steam engine puffs hardest when it works hardest: listen to it on a hill."),
		new("Deer live at the edge of the woods. They would rather not meet a train."),
		new("The biplane is yours from the first day: Vehicles ({map.vehicles}), and look at your railway from above."),
		new("Fly crates from one airstrip to another. A soft landing pays a quarter more."),
		new("The rescue helicopter has a winch: hover low and steady above who is waiting."),
		new("The Canadair fills its tanks in 12 seconds by skimming the water. Drop it from low down, or the wind takes half."),
		new("A fire spreads faster downwind, and only where trees stand."),
		new("The same seed always makes the same world. Is yours a nice one? Tell someone its number."),
		new("This land began as layers of noise. Then thousands of raindrops ran down it and carved the valleys."),
		new("Rivers run where the most rain gathers, and lakes fill the hollows on the way.", (p, s) => !Sea(p, s) || p.worldSize >= 8192),
		new("Fish gather where the gulls circle. Tow the net slowly through the dark water below them.", Sea),
		new("Fish is worth most while it is fresh: the nearest harbour is not a bad choice.", Sea),
		new("Some harbours want one kind of fish and pay extra for it.", Sea),
		new("When you leave a fishing boat, its crew sails it home by itself.", Sea),
		new("Old ships lie on the sea floor. What you sail over is on your map from then on.", Sea),
		new("Whales come up to breathe out there. Look for the plume.", Sea),
		new("At night the lighthouses sweep the sea. Nobody has ever met their keeper.", (p, s) => Sea(p, s) && p.lighthouses > 0),
		new("Settings, Playing has tides: twice a day the sea comes up the beach and goes back.", Sea),
		new("A world this large takes about a minute to make. The next time it comes from the disk, and much sooner.", (p, s) => Big(p, s) && s == null),
		new("There are far more villages out there than you can reach by train. Begin with two.", Big),
	};
	readonly List<Fact> order; int at;
	public Facts(WorldParams p, SaveData s, int seed) { var r = new Random(seed); order = All.Where(f => f.Fits?.Invoke(p, s) != false).OrderBy(_ => r.Next()).ToList(); }
	public int Count => order.Count;
	public Fact Next() => order[at++ % order.Count];
}
