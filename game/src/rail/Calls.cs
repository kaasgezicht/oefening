using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What a station knows about its trains and its money (the station sheet, ui/Ui.Station.cs): which trains call and in how many seconds
// each comes next (its way is walked through the network, over the points it would choose, stops and turning back included), what was
// earned here today and yesterday, a new train that starts at the platform, and own names. The two tracks of a grand station (Twin,
// TwinOf) count as one station here.
public partial class Trains
{
	/// earned per station: today, yesterday
	public readonly Dictionary<int, double[]> Takings = new();
	void Take(Station st, double v) { if (!Takings.TryGetValue(st.Id, out var t)) Takings[st.Id] = t = new double[2]; t[0] += v; }
	public void NewDay() { foreach (var t in Takings.Values) { t[1] = t[0]; t[0] = 0; } foreach (var t in List) t.Today = 0; }

	/// the station a platform belongs to (the second track of a grand station: the grand station)
	public Station Home(Station st) => st.TwinOf != 0 ? net.Stations.Find(s => s.Id == st.TwinOf) ?? st : st;
	/// all its platforms: itself and its second track
	public List<Station> Platforms(Station st) { var h = Home(st); return net.Stations.Where(s => s == h || s.TwinOf == h.Id).ToList(); }
	public (double today, double yesterday) Earned(Station st) { double a = 0, b = 0; foreach (var s in Platforms(st)) if (Takings.TryGetValue(s.Id, out var t)) { a += t[0]; b += t[1]; } return (a, b); }

	/// what waits here: people and how many fit, and tons per cargo (only what is made here or lies here)
	public (float people, float cap, List<(string cargo, float t)> goods) WaitingAt(Station st)
	{
		float n = 0, cap = 0; var g = new Dictionary<string, float>();
		foreach (var s in Platforms(st))
		{
			n += MathF.Floor(Waiting.GetValueOrDefault(s.Id)) + MathF.Floor(Visitors.GetValueOrDefault(s.Id)); cap += Supply(s).cap * (s.Town ? 2 : 1);
			var made = GoodsSupply(s); var have = Stock.GetValueOrDefault(s.Id);
			foreach (var c in Veh.Cargos) { float t = have?.GetValueOrDefault(c) ?? 0; if (t >= 1 || made != null && made.ContainsKey(c)) g[c] = g.GetValueOrDefault(c) + t; }
		}
		return (n, cap, Veh.Cargos.Where(g.ContainsKey).Select(c => (c, g[c])).ToList());
	}
	public List<string> Takes(Station st) => Veh.Cargos.Where(c => Platforms(st).Any(s => GoodsAccepts(s, c))).ToList();

	/// whether a train stops here at all: it is in its orders, or it has none and stops everywhere
	public bool CallsAt(Train tr, Station st) => tr.Orders.Count == 0 || Platforms(st).Any(s => tr.Orders.Contains(s.Id));

	/// seconds until the train stands at this station (0: now); null: it can't get there, or isn't running by itself. Red signals are not in it.
	public double? NextCall(Train tr, Station st)
	{
		if (!tr.Auto || tr.Derailed != 0 || !CallsAt(tr, st)) return null;
		var ids = Platforms(st).Select(s => s.Id).ToHashSet(); int last = tr.LastStation, oi = tr.OrderIdx, auto = Goal(tr)?.Id ?? 0; double sec = 0; float L = tr.Length, v = MathF.Max(3, tr.AutoKmh / 3.6f); var p = Lead(tr);
		void Next(int sid)
		{
			last = OneStop(tr) ? 0 : sid; if (tr.Orders.Count > 0) { if (StopAt(tr, oi) == sid) oi = After(tr, oi, sid); }
			else if (auto == sid) auto = net.Stations[(net.Stations.FindIndex(s => s.Id == sid) + 1) % net.Stations.Count].Id;
		}
		const double Slow = 14;   // what a stop costs in pulling away and braking
		double Leave(double at)   // when it leaves, from the moment it stopped (seconds from now)
		{
			double go = at + DwellTime; if (tr.Interval <= 0) return go;
			double perMin = 60 / Math.Max(1, TimeSpeed()), min = MinuteOfDay() + go / perMin; return go + (Math.Ceiling(min / tr.Interval) * tr.Interval - min) * perMin;
		}
		if (tr.Arrived && tr.NextStation != null)
		{
			if (ids.Contains(tr.NextStation.Id)) return 0;
			sec = tr.DepAt >= 0 ? (((tr.DepAt - MinuteOfDay()) % 1440 + 1440) % 1440) * 60 / Math.Max(1, TimeSpeed()) : Math.Max(0, DwellTime - tr.Dwell); Next(tr.NextStation.Id);
		}
		else if (tr.StopRem is { } rem && tr.LastStation != tr.StopId && net.Stations.Find(q => q.Id == tr.StopId) is { } stopping)   // braking for its stop: the engine may already be past the middle of the platform
		{
			double t = Math.Max(0, rem) / v + Math.Max(0, Math.Min(Slow / 2, rem / 4)); if (ids.Contains(stopping.Id)) return Math.Max(1, t); p = Advance(p, Math.Max(0, rem)).pos; Next(stopping.Id); sec = Leave(t);
		}
		if (MathF.Abs(tr.V) < v / 2) sec += Slow / 2;
		for (int stops = 0, ends = 0, g = 0; stops < 60 && g < 2000; g++)
		{
			var s = net.SegById(p.Sid); if (s == null) return null; int to = tr.Orders.Count > 0 ? StopAt(tr, oi) : auto;
			Station at = null; float ad = 1e9f;   // the first stop ahead on this piece
			foreach (var q in net.Stations) { if (q.Seg != s.Id || q.Id == last || tr.Orders.Count > 0 && q.Id != to) continue; float d = (q.T - p.T) * p.Dir; if (d > -1 && d < ad) { ad = d; at = q; } }
			if (at != null)
			{
				float over = MathF.Min(at.Len / 2 - 3, L / 2); sec += Math.Max(0, ad + over) / v + Slow / 2; if (ids.Contains(at.Id)) return sec;
				p = Advance(new TPos { Sid = s.Id, T = at.T, Dir = p.Dir }, over).pos; Next(at.Id); sec = Leave(sec) + Slow / 2; stops++; ends = 0; continue;
			}
			sec += (p.Dir > 0 ? s.L - p.T : p.T) / v;
			var ways = net.Succ(s, p.Dir); if (ways.Count == 0) return null;
			if (ways[0].s == s && ways[0].d == -p.Dir) { if (++ends > 3) return null; sec += 3 + Slow; p = Advance(new TPos { Sid = s.Id, T = p.Dir > 0 ? s.L : 0, Dir = -p.Dir }, L).pos; continue; }   // the end of the line: back the other way
			var D = net.SegById(net.Stations.Find(q => q.Id == to)?.Seg ?? 0) == null ? null : net.DistMap(net.Stations.Find(q => q.Id == to));
			var w = ways.OrderBy(q => D != null && D.TryGetValue(TrackNet.K(q.s, q.d), out float f) ? f : 1e9f).First(); p = new TPos { Sid = w.s.Id, T = w.d > 0 ? 0 : w.s.L, Dir = w.d };
		}
		return null;
	}

	/// the train that is past the last signal before this platform already, or has the way there set (null: none, or it is a stretch with more stations and never empty)
	Train Coming(Station st, Station platform)
	{
		if (net.Signals.Count == 0 || net.BlockAt(platform.Seg, platform.T) is not { } b || net.Stations.Any(o => o != st && o != platform && o.TwinOf != st.Id && net.BlockAt(o.Seg, o.T) == b)) return null;
		UpdateOcc(); return occ.TryGetValue(b, out var h) && h.Count > 0 ? ById(h.First()) : null;
	}

	/// the train that has one of the stretches between signals where a new train of this length would stand (null: none, or there are no signals there to keep trains apart)
	Train Holder(TPos head, float L)
	{
		if (net.Signals.Count == 0) return null; UpdateOcc();
		for (float d = 0; d <= L; d += 5)
		{
			var p = Advance(head, -d).pos; if (net.BlockAt(p.Sid, p.T) is not { } b || !occ.TryGetValue(b, out var h) || h.Count == 0) continue;
			if (net.Stations.Count(o => o.TwinOf == 0 && net.BlockAt(o.Seg, o.T) == b) < 2) return ById(h.First());
		}
		return null;
	}

	/// a new train standing at the platform, doors open (either track of a grand station). Says why it can't
	public Train AddAt(Station st, int coaches, IList<Veh> cars, out string why, string loco = null)
	{
		why = null; if (Money?.Short(Money.TrainPrice((cars?.Count ?? coaches) + 2)) is { } dear) { why = dear; return null; }
		var veh = LocoKind.Of(loco).Pair(); if (cars != null) veh.AddRange(cars); else for (int i = 0; i < coaches; i++) veh.Add(Veh.Coach(List.Count));
		float L = veh.Sum(v => v.Len + Couple); why = $"The track at {st.Name} is too short: this train needs {L:0} m";
		foreach (var s in Platforms(st)) foreach (int dir in new[] { 1, -1 })
			{
				var a = Advance(new TPos { Sid = s.Seg, T = s.T, Dir = dir }, MathF.Min(s.Len / 2 - 3, L / 2)); var head = a.blocked ? Advance(a.pos, -6).pos : a.pos;
				if (Advance(head, -L).blocked) continue;
				if (Overlaps(head, L, null)) { why = $"Another train stands at {st.Name}"; continue; }
				if (Coming(st, s) is { } who) { why = $"{who.Name} is on its way to {st.Name}: wait until it has gone again"; continue; }
				why = null; var tr = Put(head, veh, true);
				tr.NextStation = s; tr.StopId = s.Id; tr.StopRem = 0; tr.AutoDest = s.Id; return tr;   // (it has just pulled up)
			}
		return null;
	}

	/// a train bought at a depot: its engine under the roof, the rest sticks out along the line (null: `why` it can't)
	public Train AddAtDepot(Station dp, int coaches, IList<Veh> cars, out string why, string loco = null)
	{
		why = null; if (Money?.Short(Money.TrainPrice((cars?.Count ?? coaches) + 2)) is { } dear) { why = dear; return null; }
		var veh = LocoKind.Of(loco).Pair(); if (cars != null) veh.AddRange(cars); else for (int i = 0; i < coaches; i++) veh.Add(Veh.Coach(List.Count));
		float L = veh.Sum(v => v.Len + Couple); why = $"The track at {dp.Name} is too short: this train needs {L:0} m";
		foreach (int dir in new[] { 1, -1 })
		{
			var a = Advance(new TPos { Sid = dp.Seg, T = dp.T, Dir = dir }, 9); var head = a.blocked ? Advance(a.pos, -6).pos : a.pos; if (Advance(head, -L) is { blocked: true } back) { var on = Advance(back.pos, L + 1); if (on.blocked || Advance(on.pos, -L).blocked) continue; head = on.pos; }   // (no room behind it: it sticks out at the front)
			if (Overlaps(head, L, null)) { why = $"Another train stands at {dp.Name}"; continue; }
			if (Holder(head, L) is { } who) { why = $"{who.Name} is using the track at {dp.Name}: wait until it has gone"; continue; }
			why = null; return Put(head, veh, true);
		}
		return null;
	}

	// ---- names
	public const int NameMax = 24;
	public static string CleanName(string s) { s = string.Join(" ", (s ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)); return s.Length > NameMax ? s[..NameMax].TrimEnd() : s; }
	public bool Rename(Train tr, string to)
	{
		to = CleanName(to); if (to == "" || to == tr.Name) return false; Log.Info($"{tr.Name} is now called {to}"); tr.Name = to;
		if (Ledger.Current?.Books.TryGetValue("train:" + tr.Id, out var b) == true) b.Name = to; return true;
	}
	public bool Rename(Station st, string to)
	{
		to = CleanName(to); if (to == "" || to == st.Name) return false; Log.Info($"station {st.Name} is now called {to}"); if (st.Depot) st.Name = to; foreach (var s in Platforms(st)) s.Name = to; return true;
	}
	static readonly string[] TrainNames = { "Zilvermeeuw", "Old Smoky", "De Snelle Slak", "Night Owl", "Pannenkoek", "Little Thunder", "Zeemeermin", "Foggy Morning", "Stoomwolkje", "Captain Kettle", "Dennenappel", "The Late One" };
	/// a name nobody has yet, the next one in a row of ideas
	public string Idea(Train tr, string now) => After(TrainNames, now, n => List.Any(t => t != tr && t.Name == n));
	/// station ideas come from the village it serves and the side of it on which it lies
	public string Idea(Station st, Village v, string now)
	{
		var home = Home(st); var L = new List<string>();
		if (v != null)
		{
			var w = Where(home); float dx = w.X - v.X, dz = w.Z - v.Z; string side = MathF.Abs(dx) > MathF.Abs(dz) ? dx > 0 ? "Oost" : "West" : dz > 0 ? "Zuid" : "Noord";
			L.AddRange(new[] { v.Name, $"{v.Name} {side}", $"{v.Name} Centraal", $"Halte {v.Name}" });
		}
		L.AddRange(TrackNet.HaltNames); L.Add("Spookbos"); L.Add("Uilenhoek"); return After(L, now, n => net.Stations.Any(s => s.Name == n && Home(s) != home));
	}
	static string After(IList<string> L, string now, Func<string, bool> taken)
	{
		int i = L.IndexOf(now); for (int k = 1; k <= L.Count; k++) { var n = L[(i + k + L.Count) % L.Count]; if (n != now && !taken(n)) return n; } return now;
	}
}
