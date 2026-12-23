using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Goals (plan step I5): three at a time from a ladder of 24 in four groups (railway, villages, sea, air). All measure what the game counts
// anyway (the ledger, the catch log, villages, stations), pay a little once, and name something you may not have tried. No deadline; one
// you don't like can be put away. New games have them once the first steps are over; an older save only when you switch them on in Company →
// Goals: what was reached before then counts as done, without pay. The interface: ui/Ui.Goals.cs.
public class Goals
{
	/// Name; How: what to do, with keys as {row of Keymap}; Go: the button that helps (build, trains, vehicles, map)
	public class Goal
	{
		public string Id, Group, Name, How, Go, Unit = ""; public double Pay; public Func<double> Need = () => 1, Now = () => 0; public Func<bool> Can = () => true;
		public double Share => Math.Clamp(Now() / Math.Max(1e-6, Need()), 0, 1); public bool Met => Now() >= Need() - 1e-6;
	}
	public static readonly (string id, string name)[] Groups = { ("rail", "Railway"), ("village", "Villages"), ("sea", "Sea"), ("air", "Air") };
	public const int Slots = 3; const float Between = 5;   // seconds between two rewards: each gets its own line on the screen

	public bool On { get; private set; } public readonly List<Goal> All = new(); public readonly List<string> Done = new(), Away = new(), Now = new();
	public event Action<Goal> Reached; readonly GameWorld W; float t, wait;
	public Goal Of(string id) => All.FirstOrDefault(g => g.Id == id);
	public IEnumerable<Goal> Active => Now.Select(Of).Where(g => g != null);

	public Goals(GameWorld w)
	{
		W = w; double Sum(string kind, string k) { double s = 0; foreach (var b in W.Ledger.Books.Values) if (b.Kind == kind) s += b.Tot.GetValueOrDefault(k); return s; }
		var V = W.Villages; int Vs() => V?.List.Count ?? 0; bool Sea() => W.Coast?.On == true && W.Fishing != null && W.Coast.H.Count > 0; bool Air() => W.Plane != null; bool Two() => Vs() >= 2;
		int Level(int l) { int n = 0; if (V != null) foreach (var v in V.List) if (v.Level >= l) n++; return n; }
		void G(string id, string name, string how, string go, double pay, double need, Func<double> now, Func<bool> can, string unit = "") { double q = need; All.Add(new Goal { Id = id, Group = id[..id.IndexOf('-')], Name = name, How = how, Go = go, Pay = pay, Need = () => q, Now = now, Can = can, Unit = unit }); }

		G("rail-first", "100 passengers", "Trains earn by themselves once two stations share a line. {map.speed} makes time go faster.", "trains", 10000, 100, () => Sum("train", "pax"), Two);
		G("rail-three", "Three trains", "Two trains on one line need a passing loop with signals: the Parallel tool lays the second track.", "trains", 15000, 3, () => W.Trains?.List.Count ?? 0, Two);
		G("rail-goods", "50 tons of goods", "Hang wagons behind a train, on its card or from the list ({map.trains}): mail, grain and wood wait at the stations.", "trains", 20000, 50, () => Sum("train", "cargo"), Two, "t");
		G("rail-long", "15 km of track", "Try the Route tool: two points, and it finds the way with its bridges and tunnels.", "build", 25000, 15, () => { float l = 0; if (W.Net != null) foreach (var s in W.Net.Segs) if (!s.Pend) l += s.L; return l / 1000; }, () => true, "km");
		G("rail-grand", "A grand station", "Grand in the Station tool: a clock tower, an island platform across the line and a footbridge.", "build", 25000, 1, () => W.Net?.Stations.Count(s => s.Town) ?? 0, () => true);
		G("rail-many", "5.000 passengers", "Longer trains, more stations, and a train where a platform is full.", "trains", 50000, 5000, () => Sum("train", "pax"), Two);

		G("village-three", "Stations in three villages", "A third village on the line brings passengers for the other two.", "map", 15000, 3, () => W.Net == null || V == null ? 0 : W.Net.Stations.Where(s => s.TwinOf == 0).Select(VillageOf).Where(v => v != null).Distinct().Count(), () => Vs() >= 3);
		G("village-saw", "A sawmill", "Click a village that trains have served well: it can have a sawmill, and then wood waits at its station.", "map", 10000, 1, () => W.Farms?.Sites.Count(s => s.Kind == "sawmill") ?? 0, Two);
		G("village-grow", "A hamlet becomes a village", "Every passenger you bring makes a place grow, house by house. Click it to see how far it is.", "map", 20000, 1, () => Level(1), Two);
		G("village-farm", "A farm", "A place that has become a village can have a farm: grain for your wagons. Click the village.", "map", 10000, 1, () => W.Farms?.Sites.Count(s => s.Kind == "farm") ?? 0, Two);
		G("village-town", "A town", "Keep the trains coming: a village with many passengers becomes a town.", "map", 40000, 1, () => Level(2), Two);
		G("village-isles", Isles > 1 ? "A town on every island" : "Three towns", Isles > 1 ? "The islands without a railway are waiting for their first line." : "The other villages would like to be a town too.", "map", 100000, 1, Towns, Two); All[^1].Need = () => Isles > 1 ? Isles : Math.Min(3, Math.Max(1, Vs()));

		G("sea-first", "Sell 200 kg of fish", "Take a boat from a harbour. The gulls circle over the shoals: tow the net slowly through the dark water.", "vehicles", 10000, 200, () => Sum("boat", "fish"), Sea, "kg");
		G("sea-kinds", "Three kinds of fish", "Every shoal has its own fish, and every harbour its own prices. The catch log is here in Company.", "vehicles", 15000, 3, () => W.Fishing.Log1.Fish.Values.Count(f => f.Kg > 0), Sea);
		G("sea-order", "Fill a harbour's order", "Some harbours ask for a kind of fish and pay more for it: {boat.market} at the wheel shows them all.", "vehicles", 20000, 1, () => W.Fishing.Log1.Orders, Sea);
		G("sea-wreck", "Find a wreck", "There are old ships on the sea floor. Fish hide round them, and a net gets stuck. What you find is on the map.", "vehicles", 20000, 1, () => W.Fishing.Known.Count, () => Sea() && W.Fishing.G.Any(W.Fishing.IsWreck));
		G("sea-trip", "A trip worth € 15.000", "Fill the hold with fish that a harbour wants, and be there while they are fresh.", "vehicles", 25000, 15000, () => W.Fishing.Log1.BestTrip, Sea, "€");
		G("sea-many", "10.000 kg of fish", "Better gear waits at the quay: nets that fill faster and hold more, a stronger engine.", "vehicles", 50000, 10000, () => Sum("boat", "fish"), Sea, "kg");

		G("air-look", "Fly 10 km", "The biplane is yours already: look at your railway from above.", "vehicles", 10000, 10, () => Sum("plane", "km"), Air, "km");
		G("air-strips", "Two airstrips", "Click a village and build an airstrip there, then one at another village.", "map", 25000, 2, () => W.Air?.List.Count ?? 0, () => Air() && Two());
		G("air-cargo", "Fly 24 crates", "Stand still at an airstrip and the crates come aboard. Land softly at another one: smooth pays more.", "vehicles", 25000, 24, () => Sum("plane", "cargo"), () => Air() && Two());
		G("air-life", "Save a life", "The rescue helicopter has a winch. Missions wait at its helipad: hikers on a slope, people in the water.", "vehicles", 40000, 1, () => Sum("plane", "lives"), Air);
		G("air-fire", "Put out a forest fire", "The Canadair skims the water to fill its tanks, and drops them on the flames.", "vehicles", 60000, 1, () => Sum("plane", "fires"), Air);
		G("air-lives", "Ten lives saved", "Boats that capsize have two people in the water: bring them both.", "vehicles", 80000, 10, () => Sum("plane", "lives"), Air);
	}

	Village VillageOf(Station st) { var s = W.Net.SegById(st.Seg); if (s == null || s.Pend) return null; var q = TrackGeo.Point(s, st.T); return W.Villages.Nearest(q.x, q.z); }

	// ---- islands: those with a village on them
	int isles = -1;
	int IsleOf(Village v)
	{
		var L = W.T?.Islands; if (L == null || L.Count == 0) return 0; int best = 0; double bd = 1e18; for (int i = 0; i < L.Count; i++) { double dx = L[i].x - v.X, dz = L[i].z - v.Z, d = Math.Sqrt(dx * dx + dz * dz) / Math.Max(1, L[i].R); if (d < bd) { bd = d; best = i; } } return best;
	}
	public int Isles => isles >= 0 ? isles : isles = W.Villages?.List.Select(IsleOf).Distinct().Count() ?? 0;
	double Towns() { var L = W.Villages?.List.Where(v => v.Level >= 2).ToList(); return L == null ? 0 : Isles > 1 ? L.Select(IsleOf).Distinct().Count() : L.Count; }

	/// on: what was reached before counts as done, and pays nothing
	public void Switch(bool on)
	{
		if (on == On) return; On = on; wait = 0; if (!on) return;
		foreach (var g in All) if (!Done.Contains(g.Id) && g.Can() && g.Met) Done.Add(g.Id); Fill();
	}
	/// three goals from as many groups as there are: first the group with none on the list, then the one you did least of
	public void Fill()
	{
		Now.RemoveAll(id => Done.Contains(id) || Away.Contains(id) || Of(id)?.Can() != true);
		while (Now.Count < Slots)
		{
			Goal best = null; (int, int, int) bk = default;
			for (int i = 0; i < Groups.Length; i++)
			{
				var g = All.FirstOrDefault(q => q.Group == Groups[i].id && !Now.Contains(q.Id) && !Done.Contains(q.Id) && !Away.Contains(q.Id) && q.Can()); if (g == null) continue;
				var k = (Active.Count(q => q.Group == g.Group), All.Count(q => q.Group == g.Group && (Done.Contains(q.Id) || Away.Contains(q.Id))), i); if (best == null || k.CompareTo(bk) < 0) { best = g; bk = k; }
			}
			if (best == null) return; Now.Add(best.Id);
		}
	}
	public void PutAway(string id) { if (Now.Remove(id) && !Away.Contains(id)) Away.Add(id); Fill(); }
	public void BringBack() { Away.Clear(); Fill(); }

	/// once a second of the game: is one of the three reached? One at a time, so that each gets its own moment
	public void Step(float dt)
	{
		if (!On) return; wait -= dt; if ((t += dt) < 1) return; t = 0; if (wait > 0) return; if (Now.Count < Slots) Fill();
		foreach (var g in Active) if (g.Met) { Done.Add(g.Id); Fill(); wait = Between; W.Money?.Earn(g.Pay, $"goal: {g.Name}"); Reached?.Invoke(g); return; }
	}

	public class Saved { public bool On { get; set; } public List<string> Done { get; set; } public List<string> Away { get; set; } public List<string> Now { get; set; } }
	/// null for a game that never had them
	public Saved Save() => !On && Done.Count == 0 && Away.Count == 0 ? null : new() { On = On, Done = Done.ToList(), Away = Away.ToList(), Now = Now.ToList() };
	public void Load(Saved s)
	{
		Done.Clear(); Away.Clear(); Now.Clear(); On = s?.On == true; t = wait = 0; if (s == null) return;
		void Put(List<string> to, List<string> from) { foreach (var id in from ?? new()) if (Of(id) != null && !to.Contains(id)) to.Add(id); } Put(Done, s.Done); Put(Away, s.Away); Put(Now, s.Now?.Take(Slots).ToList()); if (On) Fill();
	}
}
