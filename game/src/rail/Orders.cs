using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A train's orders: the stops in the order it calls at them (Train.Orders, platforms by id; the same one may come back later in the
// list), round and round, or there and back (Train.Back: A B C B A …). None: it calls everywhere. One: it calls there each time it comes by.
public partial class Trains
{
	/// how many stops one whole turn has, and which comes k-th
	public static int Turn(Train tr) => tr.Back && tr.Orders.Count > 2 ? tr.Orders.Count * 2 - 2 : tr.Orders.Count;
	public static int StopAt(Train tr, int k) { int n = Turn(tr); if (n == 0) return 0; k = ((k % n) + n) % n; return tr.Orders[k < tr.Orders.Count ? k : n - k]; }
	/// its place in the list for a place in the turn
	public static int Row(Train tr, int k) { int n = Turn(tr); if (n == 0) return -1; k = ((k % n) + n) % n; return k < tr.Orders.Count ? k : n - k; }
	/// only one place to go
	public static bool OneStop(Train tr) { for (int i = 1; i < tr.Orders.Count; i++) if (tr.Orders[i] != tr.Orders[0]) return false; return tr.Orders.Count > 0; }
	/// the place in the turn after k; a station it has just left is passed over (A B A: the last A and the first are one stop)
	static int After(Train tr, int k, int left) { int n = Turn(tr); k = (k + 1) % n; if (!OneStop(tr)) for (int g = 0; g < n && StopAt(tr, k) == left; g++) k = (k + 1) % n; return k; }

	void Keep(Train tr, int target) { int n = Turn(tr); tr.OrderIdx = n == 0 ? 0 : Math.Clamp(tr.OrderIdx, 0, n - 1); if (n > 0 && target != 0 && StopAt(tr, tr.OrderIdx) != target) for (int d = 1; d < n; d++) { if (StopAt(tr, tr.OrderIdx + d) == target) { tr.OrderIdx = (tr.OrderIdx + d) % n; break; } } tr.StopRem = tr.Arrived ? tr.StopRem : null; onward.Remove(tr.Id); }
	int Target(Train tr) => tr.Orders.Count > 0 ? StopAt(tr, tr.OrderIdx) : 0;

	/// Each gives null, or why it can't. The train goes on to where it was going, as long as that is still in the list
	public string AddStop(Train tr, Station st) { if (tr.Orders.Count > 0 && tr.Orders[^1] == st.Id) return $"{st.Name} is the last stop already"; if (tr.Orders.Count >= 30) return "Thirty stops is the most"; Edit(tr, () => tr.Orders.Add(st.Id)); return null; }
	public void DropStop(Train tr, int i) { if (i < 0 || i >= tr.Orders.Count) return; Edit(tr, () => { tr.Orders.RemoveAt(i); for (int k = tr.Orders.Count - 1; k > 0; k--) if (tr.Orders[k] == tr.Orders[k - 1]) tr.Orders.RemoveAt(k); }); }
	/// d: one place earlier (-1) or later (1). Where it is now
	public int MoveStop(Train tr, int i, int d) { int j = i + d; if (i < 0 || j < 0 || i >= tr.Orders.Count || j >= tr.Orders.Count) return i; Edit(tr, () => (tr.Orders[i], tr.Orders[j]) = (tr.Orders[j], tr.Orders[i])); return j; }
	public void GoNext(Train tr, int i) { if (i < 0 || i >= tr.Orders.Count) return; tr.OrderIdx = i; if (tr.LastStation == tr.Orders[i]) tr.LastStation = 0; tr.StopRem = tr.Arrived ? tr.StopRem : null; onward.Remove(tr.Id); if (tr.Arrived) { tr.Dwell = Math.Max(tr.Dwell, DwellTime); tr.CondT = tr.WaitMax; } }
	public void ThereAndBack(Train tr, bool on) => Edit(tr, () => tr.Back = on);
	/// the other track of a grand station
	public void NextPlatform(Train tr, int i) { if (net.Stations.Find(s => s.Id == tr.Orders[i]) is not { } st) return; var P = Platforms(st); if (P.Count < 2) return; int now = P[(P.IndexOf(st) + 1) % P.Count].Id; Edit(tr, () => tr.Orders[i] = now, st.Id, now); }
	/// the same stops for a train outside the line
	public void CopyStops(Train from, Train to) { LeaveLine(to); int t = Target(to); to.Orders = from.Orders.ToList(); to.Back = from.Back; to.Conds = new(from.Conds); to.WaitMax = from.WaitMax; Keep(to, t); }
	/// for this train alone: it leaves its line
	public void ClearStops(Train tr) { LeaveLine(tr); tr.Orders.Clear(); tr.Conds.Clear(); tr.OrderIdx = 0; tr.StopRem = tr.Arrived ? tr.StopRem : null; }

	/// the whole turn as a line over the track, from where the train is, and per row of the list what is wrong with it (null: it gets there). ring: without the way to the first stop
	public (List<Stretch> line, string[] bad) Round(Train tr, bool ring = false)
	{
		var line = new List<Stretch>(); var bad = new string[tr.Orders.Count]; int n = Turn(tr); if (n == 0 || tr.Pose.Length == 0) return (line, bad);
		var p = Lead(tr); int k = tr.OrderIdx, left = tr.LastStation; string from = "where it is now"; if (tr.Arrived && tr.NextStation != null && StopAt(tr, k) == tr.NextStation.Id) { left = tr.NextStation.Id; from = tr.NextStation.Name; if (OneStop(tr)) return (line, bad); k = After(tr, k, left); }
		int first = 0;
		for (int i = 0; i <= n; i++)
		{
			var st = net.Stations.Find(s => s.Id == StopAt(tr, k)); int row = Row(tr, k); if (st == null) { k = (k + 1) % n; continue; } if (i == 0) first = k; else if (i == n && k != first) break;
			var q = p; var leg = new List<Stretch>(); if (Walk(ref q, st, tr, leg, 60000, false)) { if (!ring || i > 0) line.AddRange(leg); p = q; from = st.Name; }
			else bad[row] ??= net.DistMap(st).ContainsKey(TrackNet.K(net.SegById(p.Sid), -p.Dir)) ? $"it must turn round first, coming from {from}" : $"no track leads there from {from}";
			left = st.Id; if (OneStop(tr)) break; k = After(tr, k, left);
		}
		return (line, bad);
	}
}
