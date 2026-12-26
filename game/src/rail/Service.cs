using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Looking after the engines (plan step 13F2, setting "Engines wear", off by default): an engine wears with the way it runs and the work it does; worn, it pulls and runs at most 15 % less, and never breaks down.
// A train sent to a depot (by hand, or by itself when it is well worn) finishes the stop it is making, drives there with the points and signals like to any station, stands with its engine under the roof for
// three quarters of a minute, pays, and goes on to the stop it was going to. One train at a time: the next one goes on with its orders until the shed is free.
public partial class Train
{
	public float Wear;                                            // of its engine, 0..1
	public int Shop; public double ShopAt; public float ShopT = -1; public float? ShopRem;   // the depot it is to go to (0: none), since when, how long it has stood there (-1: not yet), and how far it is to its place there
}
public partial class Trains
{
	public static bool EngineWear, DepotAuto = true;
	public const float WearWay = 60000, WearLoss = 0.15f, WearFrom = 0.25f, WornAt = 0.7f, ServiceTime = 45, ServiceGiveUp = 1500;   // metres for a light train from new to worn out; the most it loses; from when; when it goes by itself; seconds
	/// what is left of its pull and speed
	public static float Fit(Train tr) => !EngineWear ? 1 : 1 - WearLoss * Math.Clamp((tr.Wear - WearFrom) / (1 - WearFrom), 0, 1);
	public static double ServiceCost(Train tr) => Math.Round((500 + 4000 * tr.Wear) / 10) * 10;
	public static string WearWords(float w) => w < WearFrom ? "in good shape" : w < 0.5f ? "a little worn" : w < WornAt ? "worn" : "badly worn";
	static void WearEngine(Train tr, float ds) { if (EngineWear) tr.Wear = Math.Min(1, tr.Wear + MathF.Abs(ds) / WearWay * (0.6f + 1.6f * Math.Min(tr.Work, 1.2f))); }

	public Station Depot(int id) => net.Depots.Find(d => d.Id == id);
	/// the one whose turn it is at this depot
	Train ShopTurn(int depot) { Train best = null; foreach (var t in List) if (t.Shop == depot && t.Auto && t.Derailed == 0 && (best == null || t.ShopT >= 0 || best.ShopT < 0 && t.ShopAt < best.ShopAt)) best = t; return best; }
	/// the depot it is driving to now (null: it has none to go to, or another train is first)
	public Station ToShop(Train tr) { if (tr.Shop == 0) return null; if (Depot(tr.Shop) is not { } dp) { tr.Shop = 0; tr.ShopT = -1; tr.ShopRem = null; return null; } return ShopTurn(tr.Shop) == tr ? dp : null; }
	/// can it get there over the track there is (turning at the end of a line counts)
	public bool CanReach(Train tr, Station dp) { var p = Lead(tr); return net.SegById(p.Sid) is { } s && net.DistMap(dp).ContainsKey(TrackNet.K(s, p.Dir)); }
	/// the nearest depot it can get to
	public Station NearestDepot(Train tr) { var p = Lead(tr); if (net.SegById(p.Sid) is not { } s) return null; return net.Depots.Select(d => (d, x: net.DistTo(d, s, p.T, p.Dir))).Where(q => q.x != null).OrderBy(q => q.x < 0 ? 1e6f : q.x).Select(q => q.d).FirstOrDefault(); }

	/// sends it; null: it goes, else why not
	public string SendToDepot(Train tr, Station dp = null)
	{
		if (tr.Derailed != 0) return $"{tr.Name} is off the rails"; if (!tr.Auto) return $"You drive {tr.Name} yourself: switch its driver on first"; if (net.Depots.Count == 0) return "There is no depot yet: build one with Build, Station, Depot";
		dp = dp != null && CanReach(tr, dp) ? dp : dp == null ? NearestDepot(tr) : null; if (dp == null) return $"No track leads {tr.Name} to a depot from here";
		tr.Shop = dp.Id; tr.ShopAt = Now; tr.ShopT = -1; tr.ShopRem = null; Log.Info($"{tr.Name} is sent to {dp.Name}"); return null;
	}
	public void CallBack(Train tr) { tr.Shop = 0; tr.ShopT = -1; tr.ShopRem = null; }

	double wornLook;
	/// now and then: who is well worn goes by itself; who can't get there gives up and drives on
	void ServiceStep()
	{
		if (Now < wornLook) return; wornLook = Now + 3;
		foreach (var tr in List)
		{
			if (!EngineWear) { if (tr.Shop != 0) CallBack(tr); continue; }
			if (tr.Shop == 0) { if (DepotAuto && tr.Auto && tr.Wear > WornAt && tr.Derailed == 0 && Now > tr.ShopAt + 300 && NearestDepot(tr) is { } dp) { SendToDepot(tr, dp); Say?.Invoke($"{tr.Name} is worn and goes to {dp.Name}"); } continue; }
			if (!tr.Auto) { CallBack(tr); continue; }
			if (ToShop(tr) == null) { tr.ShopAt = Math.Max(tr.ShopAt, Now - ServiceGiveUp / 2); continue; }   // (waiting for its turn is not being lost)
			if (tr.ShopT < 0 && (Now > tr.ShopAt + ServiceGiveUp || !CanReach(tr, Depot(tr.Shop)))) { Say?.Invoke($"{tr.Name} can't get to {Depot(tr.Shop).Name} and drives on"); CallBack(tr); tr.ShopAt = Now; }
		}
	}

	/// how far its front has to run past the depot's middle to have the engine under the roof
	static float ShopPlace(Train tr) { float eng = tr.Veh[0].Len + (tr.Veh.Count > 1 ? tr.Veh[1].Len : 0) + Couple; return tr.Rev > 0 ? eng / 2 : tr.Length - Couple - eng / 2; }
	/// is the depot's middle beside this train
	public bool AtDepot(Train tr, Station dp) { for (float d = 0; d <= tr.Length; d += 2) { var p = Advance(tr.Head, -d).pos; if (p.Sid == dp.Seg && MathF.Abs(p.T - dp.T) < 1.1f) return true; } return false; }

	/// standing in the shed
	void InShop(Train tr, Station dp, float dt)
	{
		tr.Throttle = 0; tr.Brake = 1; tr.V = 0; tr.RedT = 0; if (tr.ShopT < 0) { tr.ShopT = 0; Log.Info($"{tr.Name} stands in {dp.Name}"); }
		tr.ShopT += dt; tr.Status = $"In the shed: {Math.Clamp(tr.ShopT / ServiceTime * 100, 0, 99):0} %"; if (tr.ShopT < ServiceTime) return;
		double c = ServiceCost(tr); Money?.Spend(c, $"{tr.Name} serviced"); tr.Wear = 0; CallBack(tr); tr.ShopAt = Now; tr.StopRem = null; tr.Dwell = 0; tr.Arrived = false; Toot?.Invoke(tr); Say?.Invoke($"{tr.Name} is as good as new (€ {Money.F(c)})");
	}
}
