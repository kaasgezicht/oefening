using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains: the web version's js/train.js (Trains: advance, place, step) and the running half of js/network.js (occupancy, scan,
// sigAhead, autoDrive, autoRoute). A train is its head position on the track (piece, distance, direction) and its vehicles behind
// it; it runs on the game clock's 0.1 s ticks: pull and brakes against gravity on grades, rolling and curve resistance and air.
// The automatic driver keeps to the line speed, sets the points ahead toward where it is going (its orders, or every station in
// turn), stops at stations (dwell, or until the timetable's departure), waits at red signals, turns back at the buffers. Manual
// driving: throttle, brake and direction from the train card; a red signal is never passed either way.
// Passengers wait at every station (until villages come: a steady trickle) and ride to a station the train will call at; they pay
// by distance on arrival. Goods wagons (produce, mail) load at one station and are paid at another by the ton and kilometre.
// Track wear (setting, off by default as in the web version): every train wears the pieces it runs on; worn track slows trains
// until it is repaired.
public class TPos { public int Sid; public float T; public int Dir = 1; public TPos Copy() => new() { Sid = Sid, T = T, Dir = Dir }; }

public class Veh
{
	public string Kind, Model, Cargo; public float Len, Pf, Pr, M, Load, Nose; public bool Drive; public float Front => Nose > 0 ? Nose : Len / 2;   // (Front: from the front end back to the model's own middle)
	public int FromId; public float FromX, FromZ;
	public const int Seats = 48; public const float WagonCap = 20;
	public float Mass => M + Load * 1000;
	public string Id => Kind == "loco" && Model == LocoKind.Green.Model ? "green" : null;
	public static Veh Loco01() => new() { Kind = "loco", Model = "loco01", Len = 15.2f, Pf = 4.4f, Pr = -4.3f, M = 108000, Drive = true };
	public static Veh Tender01() => new() { Kind = "tender", Model = "tender01", Len = 8.0f, Pf = 2.23f, Pr = -1.57f, M = 70000 };
	/// restored from the last wreck (world/Dive.Ferry.cs): as long and as heavy as another coach, and a ticket in it brings 25 % more
	public static Veh RoyalCoach() { var v = Coach(0); v.Model = "coachRoyal"; return v; } public bool Royal => Model == "coachRoyal"; public const float RoyalFare = 0.25f;
	public static Veh Coach(int livery) => new() { Kind = "coach", Model = livery % 2 == 0 ? "coachRed" : "coachGreen", Len = 15, Pf = 4.9f, Pr = -4.9f, M = 27000 };
	// js/train.js wagonMesh(t): the goods wagons by what they carry (grain: the hopper)
	public static readonly string[] Cargos = { "produce", "mail", "grain", "wood" };
	public static readonly string[] CargoNames = { "Produce", "Mail", "Grain", "Timber" };
	public static Veh Wagon(string cargo) => new() { Kind = "wagon", Cargo = cargo, Model = cargo switch { "grain" => "hopper", "produce" => "wagon1", "mail" => "wagon2", _ => "wagon3" }, Len = 9.4f, Pf = cargo is "produce" or "mail" ? 2.25f : 2.8f, Pr = cargo is "produce" or "mail" ? -2.25f : -2.8f, M = 16000 };
	public static Veh Of(string code) => code switch
	{
		"coach0" => Coach(0), "coach1" => Coach(1), "coach2" => RoyalCoach(),
		_ when code.StartsWith("wagon:") => Wagon(code[6..]),
		_ => Coach(0),
	};
	public string Code => Kind == "coach" ? (Royal ? "coach2" : Model == "coachGreen" ? "coach1" : "coach0") : "wagon:" + Cargo;
}

/// The locomotives (js/train.js LOCOS): the black Pacific every train starts with, and the green engine that lies in the hold of the sunken freighter (or is bought).
/// Chim, Drain, WhistleAt, Eye: chimney, right drain cock, whistle and the driver's eyes in the locomotive's frame; Te: pull against the standard engine; R: driving wheels
public record LocoKind(string Id, string Name, string Text, string Model, string Tender, Vector3 Chim, Vector3 Drain, Vector3 WhistleAt, Vector3 Eye, float Te, float R, Func<Veh> Loco, Func<Veh> Tend)
{
	public static readonly LocoKind Black = new("01", "Black Pacific", "Big and strong: long trains, steep lines", "loco01", "tender01", new(4.3f, 4.55f, 0), new(4.8f, 0.45f, 1.25f), new(-5.4f, 4.46f, -0.35f), new(-6.42f, 3.34f, 1.24f), 1.35f, 1, Veh.Loco01, Veh.Tender01);
	// (both a little shorter than in the web version, where the tender rolled more than two metres behind the cab)
	public static readonly LocoKind Green = new("green", "Green engine", "Small, light and loved: tickets bring 10 % more", "loco", "tender", new(3.48f, 4.52f, 0), new(3.95f, 0.46f, 1.15f), new(-3.92f, 4.05f, 0.3f), new(-4.72f, 3.12f, 1.14f), 1, 0.925f,
		() => new Veh { Kind = "loco", Model = "loco", Len = 9.6f, Nose = 5.6f, Pf = 3.48f, Pr = -2.6f, M = 72000, Drive = true }, () => new Veh { Kind = "tender", Model = "tender", Len = 7.4f, Nose = 3.6f, Pf = 1.18f, Pr = -2.59f, M = 38000 });
	public static readonly LocoKind[] All = { Black, Green }; public const float Fare = 1.1f;
	public static LocoKind Of(string id) => id == "green" ? Green : Black; public static LocoKind Of(Train t) => t.Veh.Count > 0 && t.Veh[0].Id == "green" ? Green : Black;
	/// engine and tender
	public List<Veh> Pair() => new() { Loco(), Tend() };
}

/// a group of passengers on board: where they got on, when, where they go
public class Pax { public bool Visit { get; set; } public int From { get; set; } public int Dest { get; set; } public float X { get; set; } public float Z { get; set; } public double T0 { get; set; } public int N { get; set; } }

public partial class Train
{
	public int Id; public string Name = "";
	public TPos Head = new();
	public float V, Throttle, Brake, Dist; public int Rev = 1;
	public List<Veh> Veh = new();
	public bool Auto = true; public float AutoKmh = 45;
	public List<int> Orders = new(); public int OrderIdx, AutoDest; public Line Line; public int TurnK = -1; public double TurnAt, HoldSum; public float HoldT;   // its line (rail/Lines.cs), and the turn being measured
	public bool Back;   // Back: there and back over its orders (rail/Orders.cs)
	public int Interval;             // timetable: leave stations on the next whole multiple of this many minutes (0: after the dwell)
	public List<Pax> Pax = new();
	public double Earned, Today;     // € since it was bought, € today
	public string Status = "Standing", Wait = "";
	public int LastStation; public Station NextStation;
	public float Haze, HazeT; public bool Cracked;   // how thick the mist is round its head (looked up now and then), and whether the crackers for this red signal have gone off
	public float Dwell, Shake; public float? RedAt, VCap, StopRem, WearCap; public float DepAt = -1;
	public int StopId; public bool Arrived, Whistle;
	public List<string> Res; public int ResSig;      // the blocks it has claimed ahead, and the signal that guards them
	public int Bump, BumpBy; public double BumpAt = -999;   // the train it ran into last step (0: none); the last one it ran into, and when
	public Station Aside; public double AsideTill;   // out of the way of another: the free track it goes to first (Dispatch.cs), and until when
	public HashSet<string> Over; public List<string> OverRes;   // the crossings it claimed, and the track it needs to get clear of them
	public List<int> WaitFor; public float RedT; public double BackAt = -1e9;     // the trains it waits for at a red (null: none), and for how long
	public int Derailed; public float DerailT;   // off the rails: −1 / +1 the side it lies on (0: on them), and how far it has fallen (0..1)
	// placement: each vehicle's transform now and one tick ago (drawn in between), its grade and the curvature under it
	public Transform3D[] Pose = Array.Empty<Transform3D>(), Prev = Array.Empty<Transform3D>();
	public float[] Grade = Array.Empty<float>();
	public float K, PrevDist; public int Beat, Joint;
	/// the driving wheels turn on their own for a moment: how much farther than the train they went (m), how fast now, how long yet, and until it can happen again. To see and hear only
	public float Work, Held; public float Spin, PrevSpin, SlipV, SlipT, GripT;
	public float Length { get { float l = 0; foreach (var v in Veh) l += v.Len + Trains.Couple; return l; } }
	public float Kmh => MathF.Abs(V) * 3.6f;
	public int Seats => Veh.Count(v => v.Kind == "coach") * global::Trein.Veh.Seats;
	public int OnBoard => Pax.Sum(p => p.N);
	public bool Goods => Veh.Any(v => v.Kind == "wagon");
}

public partial class Trains
{
	public const float Couple = 0.7f;
	// the web version's defaults (js/core.js: locoTE 180 kN, locoPower 1100 kW, adhesion 1, brakeStrength 1, rollingRes 0.002,
	// gravityScale 0.5, dwell 30 s); the 01 pulls 1.35× the standard loco
	public static float TE = 180, Power = 1100, Adhesion = 1, BrakeStrength = 1, RollingRes = 0.002f, Gravity = 0.5f, DwellTime = 30;
	public static bool WearOn = false;
	/// what the workshop fitted to all trains (world/Workshop.cs)
	public Func<string, bool> Fitted = _ => false; public float PowerMul => Fitted("trainheat") ? 1.1f : 1; public float RollMul => Fitted("trainroll") ? 0.8f : 1;
	public const float PaxRate = 0.12f, PaxMax = 150, GoodsRate = 0.025f, GoodsMax = 60;
	/// what gathers at a station (per second, by cargo) and whether it takes a cargo (null / unset: the old trickle of produce and mail, taken anywhere)
	public Func<Station, Dictionary<string, float>> GoodsSupply = _ => null;
	public Func<Station, string, bool> GoodsAccepts = (s, c) => true;
	public static readonly Dictionary<string, float> GoodsPay = new() { ["grain"] = 60, ["produce"] = 80, ["mail"] = 120, ["wood"] = 50 };   // € per ton and km (the web's Goods.T rates)
	/// passengers a station gets (a second) and how many wait at most: from the village it serves (the web: 0.05 × people × (1 + 0.9 level), up to 16 + 12 level; no village 0.01)
	public Func<Station, (float rate, float cap)> Supply = _ => (PaxRate, PaxMax);
	public event Action<Station, int> Moved;   // people got off and on at a station (the village grows)
	public event Action<Train, Station, int, int> Stopped;   // a train at a station: how many got off, how many on (people walk)
	public readonly List<Train> List = new();
	public int NextId = 1;
	public double Now;                          // seconds simulated (for fares)
	public Money Money;
	public Func<float> MinuteOfDay = () => 0, TimeSpeed = () => 30;  // the clock (timetables): minute of the day, game seconds per second
	public event Action<Train> Puff;            // an exhaust beat (4 per turn of the driving wheels): smoke and a chuff
	public event Action<Train> JointClick;      // a rail joint every 18 m
	public event Action<Train> Toot;            // the whistle (leaving a station)
	public event Action<string> Say;            // a message for the player
	public event Action<Train, double, Station> Paid;   // a train earned money at a station
	readonly TrackNet net;
	readonly Dictionary<string, HashSet<int>> occ = new();
	readonly Dictionary<(int id, int dir), bool> face = new();   // what each signal shows the train that comes up to it that way, this step: red?
	public readonly Dictionary<int, float> Waiting = new();             // passengers waiting per station
	public readonly Dictionary<int, Dictionary<string, float>> Stock = new();   // goods waiting per station

	public Trains(TrackNet n) { net = n; }

	// ---- moving along the track
	/// the position ds metres further on (negative: back); blocked at the end of the line
	public (TPos pos, bool blocked) Advance(TPos p, float ds, bool setSw = false)
	{
		var a = Go(p, ds, setSw); return a.s == null ? (p, true) : (new TPos { Sid = a.s.Id, T = a.t, Dir = a.dir }, a.blocked);
	}
	/// the same without making an object (s null: the position is not on the line)
	(Seg s, float t, int dir, bool blocked) Go(TPos p, float ds, bool setSw = false)
	{
		var s = net.SegById(p.Sid); if (s == null) return (null, 0, 1, true);
		float t = p.T + ds * p.Dir; int dir = p.Dir, sg = ds >= 0 ? 1 : -1, guard = 0;
		while ((t > s.L || t < 0) && guard++ < 200)
		{
			bool atB = t > s.L; float ex = atB ? t - s.L : -t; int node = atB ? s.B : s.A;
			var n = net.Next(s, node, setSw);
			if (n == null) return (s, atB ? s.L : 0, dir, true);
			if (n.A == node) { t = ex; dir = sg; } else { t = n.L - ex; dir = -sg; }
			s = n;
		}
		return (s, t, dir, false);
	}

	/// point, height and heading (the way the position faces) of a position
	public (Vector3 p, float h, float grade, float k, Seg s)? Info(TPos pos) => InfoAt(net.SegById(pos.Sid), pos.T, pos.Dir);
	static (Vector3 p, float h, float grade, float k, Seg s)? InfoAt(Seg s, float t, int dir)
	{
		if (s == null) return null; var q = TrackGeo.Point(s, t); float y = TrackGeo.Y(s, t);
		return (new Vector3(q.x, y, q.z), dir > 0 ? q.h : q.h + MathF.PI, TrackGeo.Grade(s, t) * dir, s.K, s);
	}

	/// the place so many metres before the train, in the direction it goes (null: the line ends before that)
	public (Seg seg, float t, Vector3 at, bool tunnel)? Before(Train tr, float d)
	{
		var g = Go(Lead(tr), d); if (g.s == null || g.blocked) return null; var p = TrackGeo.Point(g.s, g.t); return (g.s, g.t, new Vector3(p.x, TrackGeo.Y(g.s, g.t), p.z), g.s.Spans?.Exists(q => q.Type == 't' && g.t >= q.T0 && g.t <= q.T1) == true);
	}
	public IEnumerable<Station> StationsOn(Seg s) { foreach (var st in net.Stations) if (st.Seg == s.Id) yield return st; }
	/// what a vehicle of the train runs over ('b' a bridge, 't' a tunnel, else 0), the bridge's kind, and how sharp the curve is there
	public (char over, int style, float k) Under(Train tr, int car)
	{
		float c = 0; for (int i = 0; i < car; i++) c += tr.Veh[i].Len + Couple; var g = Go(tr.Head, -(c + tr.Veh[car].Front)); if (g.s == null) return default;
		if (g.s.Spans != null) foreach (var sp in g.s.Spans) if (g.t >= sp.T0 && g.t <= sp.T1) return (sp.Type, sp.Style, g.s.K); return ('\0', 0, g.s.K);
	}

	/// the leading end in the direction of travel, facing that way
	TPos Lead(Train tr) { if (tr.Rev >= 0) return tr.Head.Copy(); var p = Advance(tr.Head, -tr.Length + Couple).pos; p.Dir = -p.Dir; return p; }

	/// every vehicle's transform from two pivot points on the track (heading and pitch); x forward, y up, z to the side
	public void Place(Train tr)
	{
		int n = tr.Veh.Count; if (tr.Pose.Length != n) { tr.Pose = new Transform3D[n]; tr.Prev = new Transform3D[n]; tr.Grade = new float[n]; }
		if (net.SegById(tr.Head.Sid) is { } hs) { var hp = TrackGeo.Point(hs, tr.Head.T); tr.HeadAt = new Vector3(hp.x, TrackGeo.Y(hs, tr.Head.T), hp.z); tr.HeadH = hp.h + (tr.Head.Dir > 0 ? 0 : Mathf.Pi); }
		float off = 0;
		for (int i = 0; i < n; i++)
		{
			var v = tr.Veh[i]; float c = off + v.Front; off += v.Len + Couple;
			var pf = Go(tr.Head, -(c - v.Pf)); var pr = Go(tr.Head, -(c - v.Pr)); var f = InfoAt(pf.s, pf.t, pf.dir); var r = InfoAt(pr.s, pr.t, pr.dir);
			if (f == null || r == null) continue;
			var X = f.Value.p - r.Value.p; X = X.LengthSquared() < 1e-8f ? new Vector3(MathF.Cos(f.Value.h), 0, MathF.Sin(f.Value.h)) : X.Normalized();
			var Y = (Vector3.Up - X * X.Y).Normalized(); var Z = X.Cross(Y);
			float lean = (net.LeanAt(f.Value.s, pf.t) * pf.dir + net.LeanAt(r.Value.s, pr.t) * pr.dir) / 2, up = MathF.Abs(lean) * TrackNet.RailHalf; if (lean != 0) (Y, Z) = (Y * MathF.Cos(lean) + Z * MathF.Sin(lean), Z * MathF.Cos(lean) - Y * MathF.Sin(lean));   // (into the curve, with the track: Lean.cs)
			tr.Pose[i] = new Transform3D(new Basis(X, Y, Z), f.Value.p - X * v.Pf + new Vector3(0, up, 0)); if (tr.Derailed != 0) tr.Pose[i] = Fallen(tr.Pose[i], i, tr);
			tr.Grade[i] = (f.Value.grade + r.Value.grade) / 2;
			if (i == 0) tr.K = f.Value.k;
		}
	}

	// ---- adding and removing
	public Train Add(Vector3 near, int coaches = 3, bool auto = true, IList<Veh> cars = null, string loco = null, bool careful = false)
	{
		// (careful: bought in the game, so not in a stretch between signals where another train drives or is on its way in)
		// the nearest point of track to `near`, then a way round that has room for the whole train behind the head
		(Seg s, float t, float d)? best = null;
		foreach (var s in net.Segs)
		{
			if (s.Pend) continue; var (t, _) = TrackGeo.Nearest(s, near.X, near.Z); t = Math.Clamp(t, 0, s.L);
			var q = TrackGeo.Point(s, t); float d = new Vector2(q.x - near.X, q.z - near.Z).Length();
			if (best == null || d < best.Value.d) best = (s, t, d);
		}
		if (best == null) { Say?.Invoke("Build some track first"); return null; }
		if (Money?.Short(Money.TrainPrice((cars?.Count ?? coaches) + 2)) is { } dear) { Say?.Invoke(dear); return null; }
		var veh = LocoKind.Of(loco).Pair();
		if (cars != null) veh.AddRange(cars); else for (int i = 0; i < coaches; i++) veh.Add(Veh.Coach(List.Count));
		float L = veh.Sum(v => v.Len + Couple); TPos head = null;
		foreach (int dir in new[] { 1, -1 })
		{
			var h = new TPos { Sid = best.Value.s.Id, T = best.Value.t, Dir = dir };
			var back = Advance(h, -L); if (!back.blocked) { head = h; break; }
			var fwd = Advance(back.pos, L + 1); if (!fwd.blocked && !Advance(fwd.pos, -L).blocked) { head = fwd.pos; break; }
		}
		if (head == null) { Say?.Invoke($"Not enough track here: this train needs {L:0} m"); return null; }
		if (Overlaps(head, L, null)) { Say?.Invoke("Another train stands there"); return null; }
		if (careful && Holder(head, L) is { } who) { Say?.Invoke($"{who.Name} is using the track here: look at another stretch, or wait until it has gone"); return null; }
		return Put(head, veh, auto);
	}
	/// a new train with its front there
	Train Put(TPos head, List<Veh> veh, bool auto)
	{
		float L = veh.Sum(v => v.Len + Couple); var tr = new Train { Id = NextId++, Head = head, Veh = veh, Auto = auto, Name = $"Train {List.Count + 1}" };
		while (List.Any(o => o.Name == tr.Name)) tr.Name = $"Train {tr.Id}";
		List.Add(tr); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length);
		Log.Info($"{tr.Name} added: {veh.Count} vehicles, {L:0} m"); Say?.Invoke($"{tr.Name} is on the line");
		return tr;
	}

	public void Blow(Train tr) => Toot?.Invoke(tr);   // the whistle, by hand

	bool Overlaps(TPos head, float L, Train skip)
	{
		var pts = new List<Transform3D>(); for (float d = 0; d <= L; d += 6) { var i = Info(Advance(head, -d).pos); if (i != null) pts.Add(new Transform3D(new Basis(Vector3.Up, -i.Value.h), i.Value.p)); }
		foreach (var o in List) { if (o == skip) continue; foreach (var p in o.Pose) foreach (var q in pts) if (Touch(p, q)) return true; }
		return false;
	}

	public void Remove(Train tr) { List.Remove(tr); Log.Info($"{tr.Name} removed"); }
	/// take a train off and sell it (half its price back)
	public void Sell(Train tr) { Remove(tr); Money?.Sold(tr); }

	/// a coach or wagon on the end, when there is room behind the train
	public string AddCar(Train tr, Veh v)
	{
		if (MathF.Abs(tr.V) > 0.3f) return "Stop the train first";
		if (Money?.Short(Money.CarCost) is { } dear) return dear;
		var all = tr.Veh.Append(v).ToList(); float L = all.Sum(q => q.Len + Couple);
		if (Advance(tr.Head, -L).blocked) return $"No room behind {tr.Name} for another {(v.Kind == "coach" ? "coach" : "wagon")}";
		tr.Veh.Add(v); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); Money?.Spend(Money.CarCost, $"a {(v.Kind == "coach" ? "coach" : "wagon")} for {tr.Name}");
		return null;
	}
	public string RemoveCar(Train tr)
	{
		if (MathF.Abs(tr.V) > 0.3f) return "Stop the train first";
		if (tr.Veh.Count <= 2) return $"{tr.Name} has no coaches or wagons left";
		var v = tr.Veh[^1]; tr.Veh.RemoveAt(tr.Veh.Count - 1);
		if (v.Kind == "coach") { int over = tr.OnBoard - tr.Seats; for (int i = tr.Pax.Count - 1; i >= 0 && over > 0; i--) { int k = Math.Min(over, tr.Pax[i].N); tr.Pax[i].N -= k; over -= k; } tr.Pax.RemoveAll(p => p.N <= 0); }
		Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); Money?.Earn(Money.CarCost * 0.5, $"a {(v.Kind == "coach" ? "coach" : "wagon")} sold"); return null;
	}

	/// the plain coaches of a train changed for royal ones, for half the price of a coach each; says why it can't
	public string MakeRoyal(Train tr)
	{
		var L = tr.Veh.Where(v => v.Kind == "coach" && !v.Royal).ToList(); if (L.Count == 0) return $"{tr.Name} has no plain coaches"; if (MathF.Abs(tr.V) > 0.3f) return "Stop the train first"; if (Money != null && !Money.Has(L.Count * Money.CarCost / 2)) return "Not enough money";
		foreach (var v in L) v.Model = "coachRoyal"; tr.Pose = Array.Empty<Transform3D>(); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); Money?.Spend(L.Count * Money.CarCost / 2, $"royal coaches for {tr.Name}"); return null;
	}
	/// another engine in front (js/train.js setLoco): the coaches stay; says why it can't
	public string SetLoco(Train tr, string id)
	{
		if (LocoKind.Of(tr) == LocoKind.Of(id)) return null; if (MathF.Abs(tr.V) > 0.3f) return "Stop the train first"; if (tr.Derailed != 0) return "Put it back on the rails first";
		var all = LocoKind.Of(id).Pair(); all.AddRange(tr.Veh.Skip(2)); if (Advance(tr.Head, -all.Sum(q => q.Len + Couple)).blocked) return $"No room for the longer locomotive behind {tr.Name}";
		tr.Veh.Clear(); tr.Veh.AddRange(all); tr.Pose = Array.Empty<Transform3D>(); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); return null;
	}

	/// the train that stands on a piece (any part of it), or null
	public Train On(int seg)
	{
		foreach (var tr in List)
		{
			if (tr.Head.Sid == seg) return tr; float off = 0;
			foreach (var v in tr.Veh) { foreach (var d in new[] { off, off + v.Len * 0.5f, off + v.Len }) if (Advance(tr.Head, -d).pos.Sid == seg) return tr; off += v.Len + Couple; }
		}
		return null;
	}

	/// the track changed: trains whose piece is gone leave the line
	/// its piece has another number (cut in two by a junction, or put back by Undo): the piece that lies where the engine stands now, the same way round
	void Refind(Train tr)
	{
		float best = 1; TPos to = null;
		foreach (var s in net.Segs)
		{
			var (t, d) = TrackGeo.Nearest(s, tr.HeadAt.X, tr.HeadAt.Z); if (d > 0.6f || t < -0.5f || t > s.L + 0.5f) continue; t = Math.Clamp(t, 0, s.L); float dy = MathF.Abs(TrackGeo.Y(s, t) - tr.HeadAt.Y); if (dy > 2) continue;
			float c = MathF.Cos(TrackGeo.Point(s, t).h - tr.HeadH), off = d + dy + (1 - MathF.Abs(c)) * 20; if (off < best) { best = off; to = new TPos { Sid = s.Id, T = t, Dir = c > 0 ? 1 : -1 }; }
		}
		if (to != null) tr.Head = to;
	}
	public void TrackChanged()
	{
		int before = List.Count; foreach (var t in List) if (net.SegById(t.Head.Sid) == null) Refind(t);
		List.RemoveAll(t => net.SegById(t.Head.Sid) == null);
		if (List.Count < before) Say?.Invoke("A train lost its track and was taken off");
		foreach (var t in List) Place(t);
		foreach (var k in Waiting.Keys.ToList()) if (!net.Stations.Any(s => s.Id == k)) Waiting.Remove(k);
		foreach (var k in Takings.Keys.ToList()) if (!net.Stations.Any(s => s.Id == k)) Takings.Remove(k);
	}

	// ---- blocks and signals
	void UpdateOcc()
	{
		foreach (var o in occ.Values) { o.Clear(); spare.Push(o); } occ.Clear(); face.Clear(); onward.Clear(); if (net.Signals.Count == 0 && net.Diamonds.Count == 0) return;
		foreach (var tr in List)
		{
			float off = 0;
			foreach (var v in tr.Veh) { for (int i = 0; i < 3; i++) { var p = Go(tr.Head, -(off + v.Len * 0.5f * i)); if (p.s != null) AddOcc(net.BlockAt(p.s.Id, p.t), tr.Id); } off += v.Len + Couple; }
		}
		if (net.Diamonds.Count > 0) foreach (var tr in List) OnDiamonds(tr);
		foreach (var tr in List) if (tr.Res != null) foreach (var b in tr.Res) AddOcc(b, tr.Id);
	}
	readonly Stack<HashSet<int>> spare = new();
	void AddOcc(string b, int id) { if (b == null) return; if (!occ.TryGetValue(b, out var s)) occ[b] = s = spare.Count > 0 ? spare.Pop() : new(); s.Add(id); }
	bool RedFor(string b, int id) { if (b != null && occ.TryGetValue(b, out var s)) foreach (int q in s) if (q != id) return true; return false; }

	/// is this signal showing red: what the train coming up to it sees, or with none coming: a train in the track beyond it
	/// (dir: for the trains that run this way; a signal that looks both ways has lamps for each)
	// ---- thick mist (Settings → Play, rough weather; step 13M): the driver goes slower, and before a red signal the crackers on the rail go off, as on real railways in fog
	public static bool MistOn; public const float MistSlow = 0.4f; public Func<float, float, float> MistAt; public event Action<Train> Crackers;
	void Mist(Train tr, float dt)
	{
		if (!MistOn || MistAt == null) { tr.Haze = 0; return; } if ((tr.HazeT -= dt) > 0 || tr.Pose.Length == 0) return; tr.HazeT = 1; var p = tr.Pose[0].Origin; float m = MistAt(p.X, p.Z), k = Math.Clamp((m - 0.35f) / 0.35f, 0, 1); tr.Haze += Math.Clamp(k - tr.Haze, -0.1f, 0.1f);
	}
	public bool SignalRed(Signal g, int dir) => face.TryGetValue((g.Id, dir), out var r) ? r : occ.ContainsKey(net.BlockAt(g.Seg, g.T + dir * 0.2f) ?? "");
	public bool SignalRed(Signal g) => SignalRed(g, g.Dir == 0 ? 1 : g.Dir);

	public record Ev(string Type, float D, object O, int Sid, float T, int Dir);

	/// what lies ahead of the train's leading end: signals, points to choose at, stations and the end of the line, nearest first
	public List<Ev> Scan(Train tr, float maxD) => ScanTo(tr, maxD, new());
	readonly List<Ev> evs = new();
	List<Ev> ScanTo(Train tr, float maxD, List<Ev> ev)
	{
		ev.Clear();
		var pos = Lead(tr);
		var s = net.SegById(pos.Sid); float t = pos.T, d = 0; int dir = pos.Dir, guard = 0;
		while (s != null && d < maxD && guard++ < 1000)
		{
			foreach (var g in net.SignalsOn(s.Id, dir)) { float dd = dir > 0 ? g.T - t : t - g.T; if (d + dd > 0.5f && dd >= 0) ev.Add(new("signal", d + dd, g, s.Id, g.T, dir)); }
			foreach (var x in net.DiamondsOn(s.Id)) { float dd = (x.T(s) - t) * dir - x.R; if (dd > -1) ev.Add(new("diamond", d + dd, x, s.Id, x.T(s) - x.R * dir, dir)); }
			foreach (var st in net.Stations) if (st.Seg == s.Id) { float dd = dir > 0 ? st.T - t : t - st.T; if (d + dd > 0.5f && dd >= 0) ev.Add(new("station", d + dd, st, s.Id, st.T, dir)); }
			if (tr.Shop != 0 && Depot(tr.Shop) is { } dp && dp.Seg == s.Id) { float dd = (dp.T - t) * dir; if (d + dd > 0.5f && dd >= 0) ev.Add(new("depot", d + dd, dp, s.Id, dp.T, dir)); }
			d += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A;
			var n = net.Next(s, node, false); if (n == null) { ev.Add(new("end", d, null, s.Id, 0, dir)); break; }
			if (net.Junction(node) is { } J && J.Trunk == s) ev.Add(new("points", d, net.Node(node), s.Id, 0, dir));
			if (n.A == node) { t = 0; dir = 1; } else { t = n.L; dir = -1; }
			s = n;
		}
		ev.Sort(static (a, b) => a.D.CompareTo(b.D)); return ev;
	}

	/// does this signal show its lamps to the train that comes to it (else it passes the back of the post)
	static bool Faces(Ev e) => e.O is Signal g && (g.Dir == 0 || g.Dir == e.Dir);

	/// the first signal ahead, for a train driven by hand: red when another train is in the block beyond it
	(Ev e, bool red)? SigAhead(Train tr, List<Ev> ev)
	{
		foreach (var e in ev)
		{
			if (e.Type == "end") break; if (e.Type != "signal" || !Faces(e)) continue;
			bool red = Ask(tr, e, null).by != null; face[(((Signal)e.O).Id, e.Dir)] = red; return (e, red);
		}
		return null;
	}

	// ---- where a train goes
	/// the station it is heading for: its next order, or (no orders) every station in turn
	public Station Dest(Train tr)
	{
		if (tr.Shop != 0 && tr.Aside == null && ToShop(tr) is { } shop && !(tr.StopRem != null && tr.LastStation != tr.StopId)) return shop;   // (the stop it is making comes first)
		return Goal(tr);
	}
	/// where its orders send it, whatever it does before
	public Station Goal(Train tr)
	{
		if (net.Stations.Count == 0) return null;
		if (tr.Aside != null) { if (Now > tr.AsideTill || net.SegById(tr.Aside.Seg) == null || Lead(tr).Sid == tr.Aside.Seg) tr.Aside = null; else return tr.Aside; }
		if (tr.Orders.Count > 0)
		{
			tr.Orders.RemoveAll(id => !net.Stations.Any(s => s.Id == id)); if (tr.Orders.Count == 0) return Goal(tr);
			int n = Turn(tr); tr.OrderIdx = ((tr.OrderIdx % n) + n) % n; if (!tr.Arrived && StopAt(tr, tr.OrderIdx) == tr.LastStation && !OneStop(tr)) tr.OrderIdx = After(tr, tr.OrderIdx, tr.LastStation);
			int to = StopAt(tr, tr.OrderIdx); return net.Stations.First(s => s.Id == to);
		}
		var st = net.Stations.FirstOrDefault(s => s.Id == tr.AutoDest);
		if (st == null) { st = net.Stations.FirstOrDefault(s => s.Id != tr.LastStation) ?? net.Stations[0]; tr.AutoDest = st.Id; }
		return st;
	}

	/// the stations this train calls at (for passengers' destinations)
	IEnumerable<Station> Calls(Train tr) => tr.Orders.Count > 0 ? net.Stations.Where(s => tr.Orders.Contains(s.Id)) : net.Stations;

	void Done(Train tr, int sid)
	{
		if (tr.Orders.Count > 0) { if (StopAt(tr, tr.OrderIdx) == sid) tr.OrderIdx = After(tr, tr.OrderIdx, sid); }
		else if (tr.AutoDest == sid && net.Stations.Count > 0) { int i = net.Stations.FindIndex(s => s.Id == sid); tr.AutoDest = net.Stations[(i + 1) % net.Stations.Count].Id; }
	}

	/// sets the points ahead (facing junctions within 300 m) toward the destination, unless a train stands on them
	public void SetPointsAhead(Train tr) => AutoRoute(tr);
	/// a train stands on these points (the engine that waits before them, d metres away, does not)
	bool OnPoints(TNode n, Train tr, float d)
	{
		foreach (var o in List) for (int i = 0; i < o.Pose.Length; i++)
			{
				if (o == tr && d > 1.5f && i == (tr.Rev >= 0 ? 0 : o.Pose.Length - 1)) continue;
				var p = o.Pose[i].Origin; if ((p.X - n.X) * (p.X - n.X) + (p.Z - n.Z) * (p.Z - n.Z) < 14 * 14) return true;
			}
		return false;
	}
	void AutoRoute(Train tr)
	{
		var st = Dest(tr); if (st == null) return;
		var D = net.DistMap(st); var pos = Lead(tr);
		var s = net.SegById(pos.Sid); int dir = pos.Dir, g = 0; float t = pos.T, d = 0;
		while (s != null && d < 300 && g++ < 40)
		{
			if (s.Id == st.Seg && (st.T - t) * dir > -1) break;   // it lies ahead on this piece (behind: the train has to come round)
			d += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A; var J = net.Junction(node); var n = net.Node(node);
			if (J != null && s == J.Trunk && n != null)
			{
				int bi = Pick(tr, J, node, D).i;
				if (bi >= 0 && n.Sw != bi && !OnPoints(n, tr, d)) { n.Sw = bi; net.PointsMoved(); }
			}
			var nx = net.Next(s, node, false); if (nx == null) break;
			dir = nx.A == node ? 1 : -1; t = dir > 0 ? 0 : nx.L; s = nx;
		}
	}

	Vector3 Where(Station st) { var s = net.SegById(st.Seg); if (s == null) return Vector3.Zero; var q = TrackGeo.Point(s, st.T); return new Vector3(q.x, 0, q.z); }

	/// pulled up at a station: passengers off (they pay), on; goods paid and loaded
	void Arrive(Train tr, Station st)
	{
		var here = Where(st); double pay = 0; int off = 0; bool green = LocoKind.Of(tr) == LocoKind.Green; int seats = tr.Veh.Count(v => v.Kind == "coach"); double royal = 1 + (seats > 0 ? Veh.RoyalFare * tr.Veh.Count(v => v.Royal) / (double)seats : 0);
		var lost = new List<Pax>(); ChangeOff(tr, st, lost);
		foreach (var p in tr.Pax)
		{
			bool there = SamePlace(p.Dest, st.Id); if (!there && !lost.Contains(p) && net.Stations.Any(s => s.Id == p.Dest)) continue;
			off += p.N; if (!there && !lost.Contains(p)) continue; if (p.Visit && there) AtMuseum?.Invoke(p.N, st.Id);
			// the web's fare: €350 a km (as the crow flies, in blocks), full pay up to an expected trip time, less when slow
			float d = MathF.Abs(here.X - p.X) + MathF.Abs(here.Z - p.Z); double T = Now - p.T0, exp = d / 15 + 75, f = Math.Clamp(1.6 - 0.6 * T / exp, 0.25, 1.3);
			pay += p.N * 350 * (d / 1000) * f * (green ? LocoKind.Fare : 1) * royal;
		}
		tr.Pax.RemoveAll(p => lost.Contains(p) || SamePlace(p.Dest, st.Id) || !net.Stations.Any(s => s.Id == p.Dest));
		int on = Board(tr, st); if (off + on > 0) Moved?.Invoke(st, off + on); Stopped?.Invoke(tr, st, off, on);
		// goods: wagons loaded elsewhere are paid and emptied, then empty wagons load what waits here
		double gpay = 0; float tons = 0;
		foreach (var v in tr.Veh.Where(v => v.Kind == "wagon"))
		{
			if (v.Load > 0 && v.FromId != st.Id && GoodsAccepts(st, v.Cargo)) { float d = MathF.Abs(here.X - v.FromX) + MathF.Abs(here.Z - v.FromZ); gpay += v.Load * GoodsPay.GetValueOrDefault(v.Cargo, 120) * (d / 1000); tons += v.Load; v.Load = 0; }
		}
		LoadGoods(tr, st);
		double total = Math.Round(pay + gpay);
		if (total > 0) { tr.Earned += total; tr.Today += total; Take(st, total); Money?.Earn(total, $"{tr.Name} at {st.Name}"); Paid?.Invoke(tr, total, st); }
		var lb = Ledger.Current; lb?.Add("train:" + tr.Id, tr.Name, "train", "inc", total); lb?.Add("train:" + tr.Id, tr.Name, "train", "pax", off); lb?.Add("train:" + tr.Id, tr.Name, "train", "cargo", tons);
		Log.Info($"{tr.Name} at {st.Name}: {off} off, {on} on" + (tons > 0 ? $", {tons:0} t of goods delivered" : "") + (total > 0 ? $", € {Money.F(total)}" : ""));
	}

	int Board(Train tr, Station st)
	{
		int ch = ChangeOn(tr, st), free = tr.Seats - tr.OnBoard; float w = Waiting.GetValueOrDefault(st.Id); if (free <= 0) return ch;
		var dests = Calls(tr).Where(s => s.Id != st.Id).ToList(); if (dests.Count == 0) return ch; int v = BoardVisitors(tr, st, dests); dests.AddRange(Beyond(tr, st)); int n = Math.Min(free - v, (int)w); if (n <= 0) return v + ch;
		var here = Where(st); int left = n;
		for (int i = 0; i < dests.Count && left > 0; i++)
		{
			int k = i == dests.Count - 1 ? left : Math.Max(1, n / dests.Count); k = Math.Min(k, left); left -= k;
			var g = tr.Pax.Find(p => !p.Visit && p.From == st.Id && p.Dest == dests[i].Id && Math.Abs(p.T0 - Now) < 120);
			if (g != null) g.N += k; else tr.Pax.Add(new Pax { From = st.Id, Dest = dests[i].Id, X = here.X, Z = here.Z, T0 = Now, N = k });
		}
		Waiting[st.Id] = w - n; return n + v + ch;
	}

	void LoadGoods(Train tr, Station st, bool more = false)
	{
		if (!Stock.TryGetValue(st.Id, out var stock)) return; var here = Where(st);
		foreach (var v in tr.Veh.Where(v => v.Kind == "wagon" && (more ? Room(v, st) : v.Load <= 0)))
		{
			float have = stock.GetValueOrDefault(v.Cargo); if (have < 1) continue;
			float k = MathF.Min(Veh.WagonCap - MathF.Max(0, v.Load), have); v.Load = MathF.Max(0, v.Load) + k; stock[v.Cargo] = have - k; v.FromId = st.Id; v.FromX = here.X; v.FromZ = here.Z;
		}
	}

	readonly Dictionary<int, (float rate, float cap, Dictionary<string, float> goods, double till)> gives = new();   // per station: what gathers there
	static readonly Dictionary<(string, string), string> said = new();
	/// a + b, made once (the status lines are set every step)
	static string Txt(string a, string b) { if (b == null) return a; if (said.TryGetValue((a, b), out var s)) return s; if (said.Count > 2000) said.Clear(); return said[(a, b)] = a + b; }
	// ---- the simulation
	readonly List<Train> turn = new();
	public void Step(double dtD)
	{
		float dt = (float)dtD; Now += dt;
		// passengers and goods gather at the stations (until villages come: a steady trickle; the grand station twice as much)
		foreach (var st in net.Stations)
		{
			float m = st.Town ? 2 : 1;
			if (!gives.TryGetValue(st.Id, out var gv) || Now >= gv.till || Now < gv.till - 1.01) { var q = Supply(st); gives[st.Id] = gv = (q.rate, q.cap, GoodsSupply(st), Now + 1); }   // looked up once a second: it hardly changes
			var (rate, cap) = (gv.rate, gv.cap); float w0 = Waiting.GetValueOrDefault(st.Id);
			Waiting[st.Id] = w0 >= cap * m ? w0 : MathF.Min(cap * m, w0 + rate * m * dt);
			if (!Stock.TryGetValue(st.Id, out var sk)) Stock[st.Id] = sk = new();
			var sup = gv.goods;
			if (sup == null) foreach (var c in new[] { "produce", "mail" }) sk[c] = MathF.Min(GoodsMax, sk.GetValueOrDefault(c) + GoodsRate * (c == "mail" ? 0.6f : 1) * m * dt);
			else foreach (var (c, r) in sup) sk[c] = MathF.Min(GoodsMax, sk.GetValueOrDefault(c) + r * dt);
		}
		ServiceStep(); ClosedTrack(); VisitorsStep(dt); UpdateOcc();
		turn.Clear(); turn.AddRange(List); for (int i = 1; i < turn.Count; i++) for (int j = i; j > 0 && turn[j].RedT > turn[j - 1].RedT; j--) (turn[j], turn[j - 1]) = (turn[j - 1], turn[j]);   // who waits longest at a red asks first (the others keep their order)
		foreach (var tr in turn) StepOne(tr, dt);
		Collisions(); Untangle();
	}

	void StepOne(Train tr, float dt)
	{
		Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); tr.PrevDist = tr.Dist; tr.PrevSpin = tr.Spin;
		float g = 9.81f * Gravity, M = tr.Veh.Sum(v => v.Mass), v = tr.V;
		WearCheck(tr);
		Mist(tr, dt); if (tr.Derailed != 0) { tr.Status = "Derailed"; tr.Res = null; tr.WaitFor = null; tr.RedAt = null; tr.VCap = null; tr.Throttle = 0; tr.DerailT = MathF.Min(1, tr.DerailT + dt * 1.4f); }
		else if (tr.Auto) AutoDrive(tr, dt);
		else
		{
			tr.Status = MathF.Abs(v) < 0.1f ? "Standing" : "Driven by you"; tr.Res = null; tr.WaitFor = null; tr.RedAt = null; tr.VCap = null;
			if (net.Signals.Count > 0) { var sa = SigAhead(tr, ScanTo(tr, v * v / 1.2f + 40, evs)); if (sa != null && sa.Value.red) tr.RedAt = sa.Value.e.D; }
		}
		float Fg = 0; for (int i = 0; i < tr.Veh.Count && i < tr.Grade.Length; i++) { float gr = tr.Grade[i]; Fg -= tr.Veh[i].Mass * g * gr / MathF.Sqrt(1 + gr * gr); }
		float vs = MathF.Max(MathF.Abs(v), 1.2f);
		float Ft = tr.Throttle * MathF.Min(TE * 1000, Power * PowerMul * 1000 / vs) * tr.Rev * LocoKind.Of(tr).Te * Fit(tr);
		float adh = 0.26f * (tr.Veh[0].M + 10000) * 9.81f * Adhesion, pull = MathF.Abs(Ft) / adh; if (MathF.Abs(Ft) > adh) Ft = MathF.Sign(Ft) * adh * 0.75f; tr.Work = MathF.Abs(Ft) / (TE * 1000);   // (Work: the share of its full pull; for the ear)
		float Rr = MathF.Abs(tr.K) > 1e-6f ? 1 / MathF.Abs(tr.K) : 1e9f;
		float resist = M * g * RollingRes * RollMul + M * g * MathF.Min(0.012f, 0.5f / MathF.Max(Rr, 60)) + tr.Brake * 0.14f * M * g * BrakeStrength + (tr.Derailed != 0 ? M * 9.81f * 0.55f : 0);
		float Fa = 0.5f * 1.2f * (9 + 2.5f * (tr.Veh.Count - 2)) * v * MathF.Abs(v), Fn = Ft + Fg - Fa;
		float nv;
		if (MathF.Abs(v) < 0.05f && MathF.Abs(Fn) <= resist) nv = 0;
		else
		{
			float dir = MathF.Abs(v) < 0.05f ? MathF.Sign(Fn) : MathF.Sign(v); nv = v + (Fn - dir * resist) / M * dt;
			if (MathF.Sign(nv) != MathF.Sign(v) && MathF.Abs(v) >= 0.05f && MathF.Abs(Fn) < resist) nv = 0;
		}
		float free = MathF.Abs(nv);
		if (tr.Auto && tr.VCap != null && MathF.Abs(nv) > tr.VCap + 0.05f) nv = MathF.Sign(nv) * MathF.Max(tr.VCap.Value, MathF.Abs(v) - 1.4f * dt);
		if (tr.WearCap != null && MathF.Abs(nv) > tr.WearCap + 0.05f) { nv = MathF.Sign(nv) * MathF.Max(tr.WearCap.Value, MathF.Abs(v) - 1.2f * dt); if (MathF.Abs(nv) >= tr.WearCap - 0.3f) tr.Status = "Slow: worn track"; }
		tr.Held = MathF.Max(0, free - MathF.Abs(nv)) / (dt * 0.14f * 9.81f);   // (how hard a train that drives itself is held back, as a share of the full brake: for the ear)
		// a red signal is never passed: when the brakes are not enough to stop 3 m before it, brake as hard as it takes
		if (tr.RedAt is { } red && tr.Haze > 0.5f && red < 90 && MathF.Abs(v) > 1.5f) { if (!tr.Cracked) { tr.Cracked = true; Crackers?.Invoke(tr); } } else if (tr.RedAt == null) tr.Cracked = false;
		if (tr.RedAt != null)
		{
			float s = tr.RedAt.Value - 3, av = MathF.Abs(v);
			if (s <= 0.3f) nv = 0;
			else { float need = av * av / (2 * s); if (need > 0.9f && MathF.Abs(nv) > 0) { nv = MathF.Sign(nv) * MathF.Max(0, av - need * 1.08f * dt); tr.Status = "Emergency stop: red signal"; tr.Throttle = 0; tr.Brake = 1; } }
		}
		DerailCheck(tr, nv);
		tr.V = nv; Slip(tr, pull, M, dt);
		float ds = tr.V * dt;
		if (MathF.Abs(ds) > 0)
		{
			var front = ds > 0 ? tr.Head : Advance(tr.Head, -tr.Length + Couple).pos;
			var a = Advance(front, ds, true);
			if (a.blocked) { if (MathF.Abs(tr.V) > 2.5f) { Say?.Invoke($"{tr.Name} hit the buffers at {MathF.Abs(tr.V) * 3.6f:0} km/h"); tr.Shake = 0.6f; Crash?.Invoke(tr); } tr.V = 0; }
			else
			{
				tr.Head = ds > 0 ? a.pos : Advance(a.pos, tr.Length - Couple).pos; tr.Dist += ds;
				WearEngine(tr, ds); if (WearOn) { var ls = net.SegById(Lead(tr).Sid); if (ls != null) ls.Wear = MathF.Min(1, ls.Wear + M / 1000 * MathF.Abs(ds) / (MathF.Max(ls.L, 1) * 300000)); }
			}
		}
		Place(tr); tr.Shake = MathF.Max(0, tr.Shake - dt);
		// exhaust beats: four per turn of the driving wheels (2 m, or 1.6 m); a rail joint every 18 m
		int b = (int)MathF.Floor(MathF.Abs(tr.Dist + tr.Spin) / (2 * MathF.PI * LocoKind.Of(tr).R / 4));
		if (b != tr.Beat) { tr.Beat = b; if (tr.Derailed == 0) Puff?.Invoke(tr); }
		int j = (int)MathF.Floor(tr.Dist / 18); if (j != tr.Joint) { tr.Joint = j; JointClick?.Invoke(tr); }
	}

	/// more pull than the rails hold (wet or icy: the pull itself was already less then), or a heavy train that starts with the regulator wide open: the wheels race for a second, then grip
	static void Slip(Train tr, float pull, float M, float dt)
	{
		float v = MathF.Abs(tr.V); tr.SlipT -= dt; tr.GripT -= dt;
		if (tr.SlipT <= 0 && tr.GripT <= 0 && tr.Derailed == 0 && tr.Throttle > 0.6f && (pull > 1 && v < 6 || pull > 0.7f && v < 1.5f && M > 250000)) { tr.SlipT = 0.9f; tr.GripT = 4; }
		if (tr.Throttle < 0.05f) tr.SlipT = 0; if (tr.SlipV == 0 && tr.SlipT <= 0) return;
		tr.SlipV = SlipTo(tr, tr.SlipT, dt); tr.Spin += tr.Rev * tr.SlipV * dt;
	}

	static float SlipTo(Train tr, float left, float dt) { float to = left > 0 ? 5 : 0; return tr.SlipV < to ? MathF.Min(to, tr.SlipV + 9 * dt) : MathF.Max(to, tr.SlipV - 14 * dt); }
	/// how fast the wheels will slip in the next step (the sound looks a little ahead)
	public static float SlipNext(Train tr, float dt) => SlipTo(tr, tr.SlipT - dt, dt);

	/// worn track under the train slows it: past 75 % to 40 km/h, past 95 % to 15 km/h
	void WearCheck(Train tr)
	{
		tr.WearCap = null; if (!WearOn) return;
		float w = 0; foreach (var p in new[] { tr.Head, Advance(tr.Head, -tr.Length + Couple).pos }) { var s = net.SegById(p.Sid); if (s != null) w = MathF.Max(w, s.Wear); }
		if (w > 0.95f) tr.WearCap = 15 / 3.6f; else if (w > 0.75f) tr.WearCap = 40 / 3.6f;
	}
	public static float RepairCost(Seg s) => MathF.Round(s.L * 40 * s.Wear / 10) * 10;
	public float WornCost() => net.Segs.Where(s => s.Wear > 0.05f).Sum(RepairCost);
	public int RepairAll() { int n = 0; float c = WornCost(); foreach (var s in net.Segs) if (s.Wear > 0.05f) { s.Wear = 0; n++; } if (c > 0) Money?.Spend(c, "track repairs"); return n; }

	void AutoDrive(Train tr, float dt)
	{
		AutoRoute(tr); int bump = tr.Bump; tr.Bump = 0;
		float v = MathF.Abs(tr.V), look = v * v / (2 * 0.55f) + 180; var ev = ScanTo(tr, look, evs); float stop = 1e9f; string why = ""; float L = tr.Length;
		var dest = Dest(tr); var D = dest == null ? null : net.DistMap(dest); int res = tr.Res != null ? tr.ResSig : 0; tr.Res = null; tr.RedAt = null; List<int> by = null;
		float pts = float.NaN; bool first = true, dark = false, cross = false;   // the last points before the next signal; the first signal has been looked at
		foreach (var e in ev)
		{
			if (e.Type == "end") { if (e.D - 6 < stop) { stop = e.D - 6; why = "end"; } break; }
			if (e.Type == "points")
			{
				pts = e.D; if (D == null || net.Signals.Count == 0) continue;
				by = Pick(tr, net.Junction(((TNode)e.O).Id), ((TNode)e.O).Id, D).by; if (by != null) { stop = e.D - 8; why = "signal"; break; }   // no track free: wait before the points
			}
			if (e.Type == "signal")
			{
				var g = (Signal)e.O; var (need, b) = Ask(tr, e, D); float from = e.D - pts < L + 8 ? pts : e.D; pts = float.NaN;
				bool lit = Faces(e); if (first && lit) face[(g.Id, e.Dir)] = b != null;   // (from behind there is no lamp, but the track beyond must be free all the same)
				if (b != null) { by = b; dark = !lit; if (first) tr.RedAt = e.D; stop = from - 8; why = "signal"; break; }
				if (first && (res == g.Id || from < v * v / 1.2f + 25)) { tr.Res = need; tr.ResSig = g.Id; foreach (var q in need) AddOcc(q, tr.Id); }   // its way from here is its own
				first = false;
			}
			if (e.Type == "diamond")
			{
				// claimed once and then kept: its brakes may no longer stop it before the crossing
				var x = (TrackNet.Diamond)e.O; bool mine = tr.Over?.Contains(x.Key) == true; if (!mine && e.D > v * v / 1.2f + 25 && !RedFor(x.Key, tr.Id)) continue; var (need, b) = mine ? (null, null) : Ask(tr, e, D);
				if (b != null) { by = b; float at = e.D - pts < L + 8 ? pts : e.D; stop = at - 4; why = "signal"; cross = true; break; }
				(tr.Over ??= new()).Add(x.Key); AddOcc(x.Key, tr.Id); if (need != null) { foreach (var q in need) AddOcc(q, tr.Id); (tr.OverRes ??= new()).AddRange(need); }
			}
			if (e.Type == "depot" && dest == e.O) { tr.ShopRem = e.D + ShopPlace(tr); continue; }
			if (e.Type == "station")
			{
				var st = (Station)e.O; if (tr.LastStation == st.Id) continue; if (dest?.Depot == true) continue;   // on its way to the depot: straight on
				if (tr.Orders.Count > 0 && dest != null && st.Id != dest.Id) continue;   // with orders: only the ordered stations
				if (tr.StopRem != null && tr.StopId != st.Id && tr.LastStation != tr.StopId && net.Stations.Find(q => q.Id == tr.StopId) is { } now && tr.StopRem < MathF.Min(now.Len / 2 - 3, L / 2) + 2) break;   // the head is past the marker of the platform it is stopping at: that stop first
				// the head stops a little short of the platform's far end (the train stands along it)
				float sd = e.D + MathF.Min(st.Len / 2 - 3, L / 2);
				if (sd < stop) { stop = sd; why = "station"; tr.NextStation = st; tr.StopId = st.Id; tr.StopRem = sd; }
				break;
			}
		}
		// the stop point lies beyond the station's marker: keep braking for it after the head has passed the marker
		if (why != "station" && tr.StopRem != null && tr.LastStation != tr.StopId)
		{
			tr.StopRem -= v * dt; if (tr.StopRem < stop) { stop = tr.StopRem.Value; why = "station"; tr.NextStation = net.Stations.Find(s => s.Id == tr.StopId); }
			if (tr.StopRem < -20 || tr.NextStation == null) { tr.StopRem = null; if (why == "station") { why = ""; stop = 1e9f; } }
		}
		if (tr.ShopRem is { } shopRem)   // its place in the shed: seen from afar, then counted down as the front has passed the middle
		{
			if (dest?.Depot != true || shopRem < -20) tr.ShopRem = null; else { if (!ev.Exists(q => q.Type == "depot")) tr.ShopRem = shopRem -= v * dt; if (shopRem < stop) { stop = shopRem; why = "depot"; } }
		}
		float vmax = tr.AutoKmh / 3.6f * Fit(tr) * (1 - MistSlow * tr.Haze), vt = MathF.Min(vmax, MathF.Sqrt(2 * 0.6f * MathF.Max(0, stop - 1.5f)));
		tr.Wait = why; tr.WaitFor = why == "signal" ? by : null; tr.VCap = why != "" ? vt : null;
		if (DerailOn) { float c = 0.88f * CurveCap(tr, v * v / (2 * 0.5f) + 60, 0.5f); if (c < vt) { vt = c; tr.VCap = c; } }   // slow for curves in time
		if (bump != 0 && why != "station" && Now > tr.BackAt + 20)   // nose to nose with another train: one of the two backs away
		{
			tr.WaitFor = new() { bump }; tr.Throttle = 0; tr.Status = $"Stopped by {ById(bump)?.Name}";
			tr.RedT += dt; return;
		}
		if (stop < 2.5f && v < 0.3f)
		{
			tr.Throttle = 0; tr.Brake = 1; tr.V = 0;
			if (dest?.Depot == true && why is "depot" or "end" && AtDepot(tr, dest)) { InShop(tr, dest, dt); return; }   // (at the end of its track too: a long train sticks out)
			if (why == "station") { AtStation(tr, tr.NextStation, dt); return; }
			if (why == "end")
			{
				// at the buffers alongside a platform (a terminus: the platform was already under the train when it stopped): a station stop first
				var under = StationUnder(tr);
				if (under != null && under.Id != tr.LastStation && (tr.Orders.Count == 0 || dest == null || dest.Id == under.Id)) { AtStation(tr, under, dt); return; }
				tr.Dwell += dt; tr.Status = "Reversing"; if (tr.Dwell > 3) { tr.Rev = -tr.Rev; tr.Dwell = 0; tr.Arrived = false; if (net.Stations.Count < 2) tr.LastStation = 0; }
				return;
			}
			tr.Status = why == "signal" ? cross ? "Waiting at a crossing" : dark ? "Waiting for a free track" : "Waiting at a red signal" : "Stopped";
			if (why == "signal") tr.RedT += dt;
			return;
		}
		if (tr.LastStation != 0 && OneStop(tr) && StationUnder(tr) == null) tr.LastStation = 0;   // clear of its only stop: the next time round it calls there again
		tr.Dwell = 0; tr.Arrived = false; if (v > 1 || why != "signal") tr.RedT = 0;
		tr.Status = why == "signal" ? cross ? "Slowing for a crossing" : dark ? "Slowing: the track ahead is taken" : "Slowing for a red signal" : why == "station" ? Txt("Arriving at ", tr.NextStation?.Name) : dest?.Depot == true ? Txt("Going to ", dest.Name) : dest != null ? Txt("Running to ", dest.Name) : "Running"; if (tr.Haze > 0.5f && why == "") tr.Status += ", slow in the mist";
		float vn = MathF.Abs(tr.V), err = vt - vn;
		tr.Throttle = why != "" && vn > vt - 0.4f ? 0 : Math.Clamp(err * 0.4f + 0.12f, 0, 1);
		tr.Brake = Math.Clamp(-err * 0.35f - 0.05f, 0, 1); if (tr.Brake > 0.02f) tr.Throttle = 0;
	}

	/// standing at a platform: passengers and goods on arrival, then the dwell (or the timetable), then the whistle and away
	void AtStation(Train tr, Station st, float dt)
	{
		if (st == null) return;
		tr.NextStation = st;
		if (!tr.Arrived)
		{
			tr.Arrived = true; tr.Dwell = 0; tr.CondT = 0; tr.Met = false; Arrive(tr, st);
			if (tr.Interval > 0) { float now = MinuteOfDay(), earliest = now + DwellTime * TimeSpeed() / 60; tr.DepAt = MathF.Ceiling(earliest / tr.Interval) * tr.Interval % 1440; } else tr.DepAt = -1;
		}
		tr.Dwell += dt;
		Meets(tr, st);
		// passengers who arrive while the train stands get on too
		if ((int)(tr.Dwell * 10) % 50 == 0) Board(tr, st);
		float until = tr.DepAt < 0 ? 0 : ((tr.DepAt - MinuteOfDay()) % 1440 + 1440) % 1440; if (until > 720) until -= 1440;
		tr.Status = tr.DepAt < 0 ? Txt("At ", st.Name) : $"At {st.Name} · departs {(int)(tr.DepAt / 60) % 24:00}:{(int)(tr.DepAt % 60):00}";
		if (tr.Dwell > DwellTime && (tr.DepAt < 0 || until <= 0 || tr.Dwell > 600))
		{
			if (Holds(tr, st, dt)) { tr.Status = HoldSays(tr, st); return; }
			if (Spreads(tr, dt)) { tr.Status = $"At {st.Name}, spreading {tr.Line.Name}"; return; } Leaves(tr, tr.OrderIdx);
			tr.LastStation = st.Id; tr.Dwell = 0; tr.StopRem = null; tr.DepAt = -1; Done(tr, st.Id);
			Toot?.Invoke(tr); Log.Info($"{tr.Name} leaves {st.Name}");
		}
	}

	/// a station whose marker lies under the train (between its two ends)
	public Station StationUnder(Train tr)
	{
		if (net.Stations.Count == 0) return null;
		float L = tr.Length; for (float d = 0; d <= L; d += 2)
		{
			var p = Go(tr.Head, -d); if (p.s == null) continue;
			foreach (var st in net.Stations) if (st.Seg == p.s.Id && MathF.Abs(st.T - p.t) < 1.1f) return st;
		}
		return null;
	}

	/// two vehicles in each other's way: close, and not side by side on two tracks
	static bool Touch(Transform3D a, Transform3D b) { var d = b.Origin - a.Origin; return d.LengthSquared() < 81 && (MathF.Abs(d.Dot(a.Basis.Z)) < 3 || MathF.Abs(d.Dot(b.Basis.Z)) < 3); }

	void Collisions()
	{
		for (int a = 0; a < List.Count; a++)
			for (int b = a + 1; b < List.Count; b++)
			{
				var A = List[a]; var B = List[b]; if (A.Pose.Length == 0 || B.Pose.Length == 0) continue; float reach = A.Length + B.Length + 10; if (A.Pose[0].Origin.DistanceSquaredTo(B.Pose[0].Origin) > reach * reach) continue;   // too far to touch
				foreach (var pa in A.Pose) foreach (var pb in B.Pose)
						if (Touch(pa, pb))
						{
							float closing = (pb.Basis.X * B.V - pa.Basis.X * A.V).Dot((pb.Origin - pa.Origin).Normalized());
							if (closing > 1e-4f) goto next;   // drawing apart again
							if (MathF.Abs(A.V) + MathF.Abs(B.V) > 1.5f) { Say?.Invoke($"{A.Name} and {B.Name} collided!"); A.Shake = B.Shake = 0.8f; Crash?.Invoke(A); }
							A.V = B.V = 0; A.Bump = A.BumpBy = B.Id; B.Bump = B.BumpBy = A.Id; A.BumpAt = B.BumpAt = Now; goto next;
						}
				next:;
			}
	}

	// ---- saving
	public class SavedLine { public int No { get; set; } public int Col { get; set; } public string Name { get; set; } public bool Spread { get; set; } = true; }
	public class Saved
	{
		public SavedLine Line { get; set; }   // (its trains each carry it; null: none, as in every older save)
		public float Wear { get; set; } public int Shop { get; set; }   // (13F2; 0 in every older save)
		public string Loco { get; set; }   // (null: the black one, as in every older save)
		public TPos Head { get; set; } public int Coaches { get; set; } public int Livery { get; set; } public List<string> Cars { get; set; } public List<float> Loads { get; set; }
		public bool Auto { get; set; } = true; public float AutoKmh { get; set; } = 45; public string Name { get; set; } public int Rev { get; set; } = 1; public int LastStation { get; set; }
		public List<int> Orders { get; set; } public int OrderIdx { get; set; } public bool Back { get; set; } public Dictionary<int, int> Conds { get; set; } public float WaitMax { get; set; } = 180; public int Interval { get; set; } public List<Pax> Pax { get; set; } public double Earned { get; set; } public double Today { get; set; } public int Derailed { get; set; }
	}
	public List<Saved> Save() => List.Select(t => new Saved
	{
		Loco = t.Veh[0].Id, Wear = t.Wear, Shop = t.Shop, Head = t.Head, Cars = t.Veh.Skip(2).Select(v => v.Code).ToList(), Loads = t.Veh.Skip(2).Select(v => v.Load).ToList(),
		Auto = t.Auto, AutoKmh = t.AutoKmh, Name = t.Name, Rev = t.Rev, LastStation = t.LastStation, Orders = t.Orders.ToList(), OrderIdx = t.OrderIdx, Back = t.Back, Conds = t.Conds.Count > 0 ? new(t.Conds) : null, WaitMax = t.WaitMax, Line = t.Line is { } l ? new SavedLine { No = l.No, Col = l.Col, Name = l.Name, Spread = l.Spread } : null, Interval = t.Interval, Pax = t.Pax.ToList(), Earned = t.Earned, Today = t.Today, Derailed = t.Derailed,
	}).ToList();
	public void Load(List<Saved> d)
	{
		List.Clear(); if (d == null) return;
		foreach (var o in d)
		{
			if (o.Head == null || net.SegById(o.Head.Sid) == null) continue;
			var veh = LocoKind.Of(o.Loco).Pair();
			if (o.Cars != null) for (int i = 0; i < o.Cars.Count; i++) { var v = Veh.Of(o.Cars[i]); if (o.Loads != null && i < o.Loads.Count) v.Load = o.Loads[i]; veh.Add(v); }
			else for (int i = 0; i < o.Coaches; i++) veh.Add(Veh.Coach(o.Livery));
			var tr = new Train { Id = NextId++, Head = o.Head, Veh = veh, Auto = o.Auto, AutoKmh = o.AutoKmh, Name = o.Name ?? $"Train {List.Count + 1}", Rev = o.Rev == 0 ? 1 : o.Rev, LastStation = o.LastStation,
				Wear = Math.Clamp(o.Wear, 0, 1), Shop = o.Shop, ShopAt = Now, Orders = o.Orders ?? new(), OrderIdx = o.OrderIdx, Back = o.Back, Conds = o.Conds ?? new(), WaitMax = Math.Clamp(o.WaitMax, WaitLeast, WaitMost), Interval = o.Interval, Pax = o.Pax ?? new(), Earned = o.Earned, Today = o.Today, Derailed = Math.Sign(o.Derailed), DerailT = o.Derailed != 0 ? 1 : 0 };
			if (o.Line is { } sl) { if (List.Find(t => t.Line?.No == sl.No) is { } mate) { tr.Line = mate.Line; tr.Orders = mate.Orders; tr.Back = mate.Back; tr.Conds = mate.Conds; tr.WaitMax = mate.WaitMax; } else tr.Line = new Line { No = sl.No, Col = sl.Col, Name = sl.Name ?? $"Line {sl.No}", Spread = sl.Spread }; }
			List.Add(tr); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length);
		}
	}
	public class SavedStop { public float Visitors { get; set; } public int Id { get; set; } public float Waiting { get; set; } public float Produce { get; set; } public float Mail { get; set; } public float Grain { get; set; } public float Wood { get; set; } public double Today { get; set; } public double Yesterday { get; set; } }
	public List<SavedStop> SaveStops() => net.Stations.Select(s => new SavedStop { Visitors = Visitors.GetValueOrDefault(s.Id), Id = s.Id, Waiting = Waiting.GetValueOrDefault(s.Id) + (s.TwinOf == 0 ? Changing(s) : 0), Produce = Stock.GetValueOrDefault(s.Id)?.GetValueOrDefault("produce") ?? 0, Mail = Stock.GetValueOrDefault(s.Id)?.GetValueOrDefault("mail") ?? 0,
		Grain = Stock.GetValueOrDefault(s.Id)?.GetValueOrDefault("grain") ?? 0, Wood = Stock.GetValueOrDefault(s.Id)?.GetValueOrDefault("wood") ?? 0, Today = Takings.GetValueOrDefault(s.Id)?[0] ?? 0, Yesterday = Takings.GetValueOrDefault(s.Id)?[1] ?? 0 }).ToList();
	public void LoadStops(List<SavedStop> d) { Visitors.Clear(); fromT = 0; Waiting.Clear(); changing.Clear(); Stock.Clear(); Takings.Clear(); if (d == null) return; foreach (var s in d) { Waiting[s.Id] = s.Waiting; if (s.Visitors > 0) Visitors[s.Id] = s.Visitors; Stock[s.Id] = new() { ["produce"] = s.Produce, ["mail"] = s.Mail, ["grain"] = s.Grain, ["wood"] = s.Wood }; if (s.Today + s.Yesterday > 0) Takings[s.Id] = new[] { s.Today, s.Yesterday }; } }
}
