using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Money: the web version's Money (js/core.js). €200 000 to start; the bank lends in steps of €50 000 up to €500 000 at 5 % a
// year (a year is four seasons of days). Building is paid as it happens: track by length (bridges and tunnels dearer), stations,
// trains; taking track away gives half back. Passengers pay by distance (€350 a km, less when the trip was slow), goods by the ton
// and km. When the cash runs out the bank lends by itself until the limit; past it nothing new can be built.
public class Money
{
	public double Cash = 200000, Loan;
	public const double MaxLoan = 500000, Step = 50000;
	public double IncToday, ExpToday, IncYesterday, ExpYesterday;
	public readonly List<(double v, string why)> Recent = new();
	public event Action<double, string> Changed;    // amount (+ earned, − spent), what for
	double trackValue = -1; readonly HashSet<int> paidSt = new(), paidTr = new();

	public bool Free;   // everything costs € 0 (a switch in the money sheet): nothing is paid, taking track up gives nothing back
	public bool CanBuild => Free || Cash > 0 || Loan < MaxLoan;
	/// what there is to spend: the cash and what the bank still lends
	public double Reach => Free ? double.MaxValue : Cash + Math.Max(0, MaxLoan - Loan);
	/// why something of this price can't be had now (null: it can)
	public string Short(double price) => Free || price < 1 ? null : !CanBuild ? "Out of money: the bank will not lend more. Trains earn it back" : price > Reach + 1 ? $"€ {F(price - Reach)} more than you have and can borrow" : null;
	/// a price as it stands on a label
	public string Tag(double price) => Free ? "Free" : "€ " + F(price) + (Has(price) ? "" : Short(price) != null ? $" (€ {F(price - Reach)} short)" : " (on loan)");
	/// enough cash for a price (always, while building is free)
	public bool Has(double price) => Free || Cash >= price;

	public void Spend(double c, string why)
	{
		if (c <= 0 || Free) return;
		Cash -= c; ExpToday += c;
		if (Cash < 0 && Loan < MaxLoan) { double b = Math.Min(MaxLoan - Loan, Math.Ceiling(-Cash / Step) * Step); Loan += b; Cash += b; Note(0, $"borrowed € {F(b)} to pay for {why}"); }
		Note(-c, why);
	}
	public void Earn(double c, string why) { if (c <= 0) return; Cash += c; IncToday += c; Note(c, why); }
	void Note(double v, string why) { Recent.Add((v, why)); if (Recent.Count > 12) Recent.RemoveAt(0); Changed?.Invoke(v, why); }

	public string Borrow() { if (Loan >= MaxLoan) return "The bank will not lend more"; double b = Math.Min(Step, MaxLoan - Loan); Loan += b; Cash += b; Note(0, $"borrowed € {F(b)}"); return null; }
	public string Repay() { double r = Math.Min(Step, Math.Min(Loan, Math.Max(0, Cash))); if (r <= 0) return Loan > 0 ? "Not enough cash to repay" : "No loan"; Loan -= r; Cash -= r; Note(0, $"repaid € {F(r)}"); return null; }

	/// a new day: interest on the loan (5 % a year; a year is 4 seasons × daysPerSeason days)
	public void NewDay(int daysPerYear)
	{
		IncYesterday = IncToday; ExpYesterday = ExpToday; IncToday = ExpToday = 0;
		if (Loan > 0) { double i = Loan * 0.05 / Math.Max(4, daysPerYear); Cash -= i; ExpToday += i; }
	}

	// ---- building costs (the web's segCost: €110 a metre, bridges by style, tunnels €1400 a metre)
	static readonly double[] BridgePerM = { 900, 850, 1150, 950, 1000, 520 };
	public static double SegCost(Seg q) => Cost(q.L, q.Spans);
	public static double Cost(float len, List<Span> spans)
	{
		double c = len * 110;
		if (spans != null) foreach (var sp in spans) { double L = sp.T1 - sp.T0; c += sp.Type == 't' ? L * 1400 : L * BridgePerM[Math.Clamp(sp.Style, 0, 5)]; }
		return c;
	}
	/// what building a plan costs (the ghost label)
	public static double PlanCost(Plan p) => p?.Pieces == null ? 0 : p.Pieces.Sum(q => Cost(q.L, q.Spans)) + (p.Mends?.Sum(m => SegCost(m.neu) - SegCost(m.old)) ?? 0);
	public const double StationCost = 25000, DepotCost = 20000, TrainCost = 40000, CarCost = 15000;
	public static double TrainPrice(int vehicles) => TrainCost + vehicles * CarCost;

	/// compares the network with what was paid for: more track is paid, less gives half back; new stations and trains are paid
	public static double Price(Station st) => st.Depot ? DepotCost : StationCost;
	public void Check(TrackNet net, Trains trains)
	{
		double v = net.Segs.Where(s => !s.Pend).Sum(SegCost);
		if (trackValue < 0) { Baseline(net, trains); return; }
		double had = Cash - Loan; if (v > trackValue + 1) Spend(Math.Round(v - trackValue), "track");
		else if (v < trackValue - 1 && !Free) Earn(Math.Round((trackValue - v) * 0.5), "track taken up (half back)");
		trackValue = v;
		foreach (var st in net.Stands) if (paidSt.Add(st.Id)) Spend(Price(st), st.Depot ? st.Name : $"station {st.Name}");
		net.Paid(had - (Cash - Loan));
		foreach (var t in trains.List) if (paidTr.Add(t.Id)) Spend(TrainPrice(t.Veh.Count), t.Name);
	}
	/// a change of the network undone: what it cost comes back whole (and what taking up track gave is paid back); stations it took away are to be paid again
	public void Undone(TrackNet net, double cost, List<Station> before)
	{
		if (trackValue < 0) return; trackValue = net.Segs.Where(s => !s.Pend).Sum(SegCost); foreach (var st in before) if (!net.Stands.Any(q => q.Id == st.Id)) paidSt.Remove(st.Id); foreach (var st in net.Stands) paidSt.Add(st.Id);
		if (cost > 0) { if (!Free) Earn(cost, "undone"); } else Spend(-cost, "undone");
	}
	/// what exists now counts as paid (a loaded game)
	public void Baseline(TrackNet net, Trains trains)
	{
		trackValue = net.Segs.Where(s => !s.Pend).Sum(SegCost);
		foreach (var st in net.Stands) paidSt.Add(st.Id);
		foreach (var t in trains.List) paidTr.Add(t.Id);
	}
	public void Sold(Train t) { paidTr.Remove(t.Id); Earn(Math.Round(TrainPrice(t.Veh.Count) * 0.5), $"{t.Name} sold"); }

	public static string F(double v) => Math.Round(v).ToString("#,0", System.Globalization.CultureInfo.GetCultureInfo("nl-NL"));

	public class Saved { public double Cash { get; set; } = 200000; public double Loan { get; set; } public bool Free { get; set; } }
	public Saved Save() => new() { Cash = Cash, Loan = Loan, Free = Free };
	public void Load(Saved s) { if (s == null) return; Cash = s.Cash; Loan = s.Loan; Free = s.Free; trackValue = -1; }
}
