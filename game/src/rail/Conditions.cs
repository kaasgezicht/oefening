using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What a train waits for at a stop (plan step G3, with the web's "trains load until full"): nothing, until it is full, or for another train.
// Kept per station of the train's list (Train.Conds, shared by the trains of a line). It never waits longer than Train.WaitMax, and never long
// in another train's way. Where one train waits for another, passengers change: they buy a ticket to where the other one goes and get on it there.
public partial class Train { public Dictionary<int, int> Conds = new(); public float WaitMax = 180, CondT; public bool Met; }
/// where its front is and which way it looks: to find its track again (Trains.Refind)
public partial class Train { public Vector3 HeadAt; public float HeadH; }

public partial class Trains
{
	public const int CondNone = 0, CondFull = 1, CondTrain = 2; public static readonly string[] CondSays = { "Leaves when loaded", "Waits until full", "Waits for a train" };
	public const float WaitLeast = 60, WaitMost = 600, InTheWay = 30; const float ChangeTime = 8;
	public static int Cond(Train tr, int station) => tr.Conds.GetValueOrDefault(station);
	public void SetCond(Train tr, int i, int c) { if (i < 0 || i >= tr.Orders.Count) return; Edit(tr, () => { if (c == CondNone) tr.Conds.Remove(tr.Orders[i]); else tr.Conds[tr.Orders[i]] = c; }); }
	public void SetWait(Train tr, float s) { foreach (var t in tr.Line == null ? new List<Train> { tr } : On(tr.Line)) t.WaitMax = Math.Clamp(s, WaitLeast, WaitMost); }

	bool SamePlace(int a, int b) { if (a == b) return true; var p = net.Stations.Find(s => s.Id == a); var q = net.Stations.Find(s => s.Id == b); return p != null && q != null && Home(p) == Home(q); }
	/// it holds all it can, or nothing more can come: no seats, no one here for its other stops, no goods for its wagons
	public bool Full(Train tr, Station st)
	{
		if (tr.OnBoard < tr.Seats && Calls(tr).Any(s => s.Id != st.Id) && Supply(st).rate > 0) return false;
		var sup = GoodsSupply(st); return !tr.Veh.Any(v => v.Kind == "wagon" && Room(v, st) && (sup == null ? v.Cargo is "produce" or "mail" : sup.GetValueOrDefault(v.Cargo) > 0));
	}
	static bool Room(Veh v, Station st) => v.Load <= 0 || v.FromId == st.Id && v.Load < Veh.WagonCap - 0.5f;

	/// every step it stands there: the other train is in, they change now (also while this one is still loading: the other may leave first)
	void Meets(Train tr, Station st)
	{
		if (tr.Met || Cond(tr, st.Id) != CondTrain) return; foreach (var o in List) if (o != tr && o.Arrived && o.NextStation != null && SamePlace(o.NextStation.Id, st.Id)) { tr.Met = true; tr.CondT = MathF.Max(0, tr.WaitMax - ChangeTime); Board(tr, st); return; }
	}
	/// ready to go: must it wait for what its stop asks?
	bool Holds(Train tr, Station st, float dt)
	{
		int c = Cond(tr, st.Id); if (c == CondNone || tr.CondT >= tr.WaitMax) return false; float way = c == CondFull ? InTheWay : 5;
		foreach (var t in List) if (t != tr && t.RedT > way && t.WaitFor?.Contains(tr.Id) == true) return false;
		if (c == CondFull) { if (Full(tr, st)) return false; if ((int)((tr.CondT + dt) / 5) != (int)(tr.CondT / 5)) LoadGoods(tr, st, true); }
		if (c == CondTrain) foreach (var p in tr.Pax) p.T0 += dt;   // they know of the connection: this wait doesn't make their fare lower
		tr.CondT += dt; tr.HoldSum += dt; return true;
	}
	string HoldSays(Train tr, Station st) => tr.Met ? $"At {st.Name}, passengers change" : Cond(tr, st.Id) == CondTrain ? $"At {st.Name}, waiting for another train" : tr.Seats > 0 ? $"At {st.Name}, waiting until full ({tr.OnBoard} of {tr.Seats})" : $"At {st.Name}, waiting until full ({tr.Veh.Where(v => v.Kind == "wagon").Sum(v => v.Load):0} of {tr.Veh.Count(v => v.Kind == "wagon") * Veh.WagonCap:0} t)";

	// ---- changing trains
	/// those who wait at a station for the train that goes on to theirs (by the station's home)
	readonly Dictionary<int, List<(Pax p, double at)>> changing = new(); const double ChangePatience = 1200;
	public int Changing(Station st) => changing.GetValueOrDefault(Home(st).Id)?.Sum(q => q.p.N) ?? 0; public Action<Station, int> Changed;
	/// a stop where this train and that one meet: one of them waits there for the other
	bool Connects(Train a, Train b, int at) => a.Orders.Count > 0 && b.Orders.Count > 0 && a.Orders.Any(i => SamePlace(i, at) && (Cond(a, i) == CondTrain || b.Orders.Any(j => SamePlace(i, j) && Cond(b, j) == CondTrain)));
	bool Goes(Train tr, int station) => Calls(tr).Any(s => SamePlace(s.Id, station));
	/// the stations one gets to by changing once, from here with this train
	List<Station> Beyond(Train tr, Station st)
	{
		var r = new List<Station>(); if (tr.Orders.Count == 0) return r;
		foreach (var o in List) if (o != tr && o.Auto && o.Derailed == 0 && o.Seats > 0 && tr.Orders.Any(i => !SamePlace(i, st.Id) && Connects(tr, o, i) && o.Orders.Any(j => SamePlace(i, j))))
				foreach (var s in Calls(o)) if (!SamePlace(s.Id, st.Id) && !Goes(tr, s.Id) && !r.Any(q => SamePlace(q.Id, s.Id))) r.Add(s);
		return r;
	}
	/// at a stop: who has to change here waits for the other train; who can get nowhere any more (the stops were changed) gets off and pays up to here. How many got off to change
	int ChangeOff(Train tr, Station st, List<Pax> lost)
	{
		int n = 0; for (int i = tr.Pax.Count - 1; i >= 0; i--)
		{
			var p = tr.Pax[i]; if (Goes(tr, p.Dest) || net.Stations.All(s => s.Id != p.Dest)) continue;
			if (List.Any(o => o != tr && Goes(o, p.Dest) && Connects(tr, o, st.Id))) { int h = Home(st).Id; if (!changing.TryGetValue(h, out var q)) changing[h] = q = new(); q.Add((p, Now)); tr.Pax.RemoveAt(i); n += p.N; }
			else if (!Beyond(tr, st).Any(s => SamePlace(s.Id, p.Dest))) lost.Add(p);
		}
		return n;
	}
	/// and on again, before the others
	int ChangeOn(Train tr, Station st)
	{
		if (!changing.TryGetValue(Home(st).Id, out var q)) return 0; int n = 0; q.RemoveAll(o => Now - o.at > ChangePatience || Now < o.at);
		foreach (var (p, at) in q) { int k = Math.Min(tr.Seats - tr.OnBoard, p.N); if (k <= 0 || !Goes(tr, p.Dest)) continue; tr.Pax.Add(new Pax { From = p.From, Dest = p.Dest, X = p.X, Z = p.Z, T0 = p.T0 + Now - at, N = k, Visit = p.Visit }); p.N -= k; n += k; }
		q.RemoveAll(o => o.p.N <= 0); if (q.Count == 0) changing.Remove(Home(st).Id); if (n > 0) Changed?.Invoke(st, n); return n;
	}

	/// the stations the train runs past on its way round, in its own order
	public List<Station> Passes(Train tr, List<Stretch> way)
	{
		var r = new List<Station>(); if (tr.Orders.Count < 2) return r;
		foreach (var q in way) foreach (var s in net.Stations.Where(s => s.Seg == q.S.Id && (q.A - s.T) * (q.B - s.T) <= 0).OrderBy(s => MathF.Abs(s.T - q.A))) if (!r.Contains(Home(s)) && !tr.Orders.Any(i => SamePlace(i, s.Id))) r.Add(Home(s));
		return r;
	}
}
