using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Named lines (plan step G1): trains that share their stops. A line has a number, a colour and a name; it is there as long as a train runs on
// it. Its trains hold one and the same list (Train.Orders), so a change counts for all of them. Evenly spread: a train that would leave a
// stop too close behind the one before it waits a little there. The map draws the lines beside each other, each in its colour.
public class Line
{
	public int No, Col; public string Name; public bool Spread = true;
	/// when a train last left each place of the turn, how long a whole turn takes without the waiting (0: not measured yet)
	public readonly Dictionary<int, (double at, int id)> Left = new(); public double Turn;
	public static readonly Color[] Colours = { new("e4572e"), new("2f7fd1"), new("3a9d5d"), new("8e5bbf"), new("e08bb0"), new("1ba6a6"), new("8a6a48"), new("4b5563") };
	public Color Color => Colours[((Col % Colours.Length) + Colours.Length) % Colours.Length]; public const int Max = 9;
	public void Forget() { Left.Clear(); Turn = 0; }
}

public partial class Trains
{
	public List<Line> Lines => List.Where(t => t.Line != null).Select(t => t.Line).Distinct().OrderBy(l => l.No).ToList();
	public List<Train> On(Line l) => List.Where(t => t.Line == l).ToList();
	/// a change to the stops, for every train of its line; each goes on to where it was going
	void Edit(Train tr, Action change, int was = 0, int now = 0)
	{
		var M = (tr.Line == null ? new List<Train>() : On(tr.Line)).Append(tr).Distinct().Select(t => (t, to: Target(t))).ToList(); change(); foreach (int k in tr.Conds.Keys.Where(k => !tr.Orders.Contains(k)).ToList()) { int c = tr.Conds[k]; tr.Conds.Remove(k); if (k == was) tr.Conds[now] = c; }
		foreach (var (t, to) in M) { t.Orders = tr.Orders; t.Back = tr.Back; t.Conds = tr.Conds; t.WaitMax = tr.WaitMax; Keep(t, was != 0 && to == was ? now : to); t.TurnK = -1; } tr.Line?.Forget();
	}
	/// a new line from this train's stops. Null: there are nine already
	public Line NewLine(Train tr)
	{
		var L = Lines; int no = Enumerable.Range(1, Line.Max).FirstOrDefault(i => L.All(l => l.No != i)); if (no == 0) return null; LeaveLine(tr);
		return tr.Line = new Line { No = no, Col = no - 1, Name = $"Line {no}" };
	}
	public void Join(Train tr, Line l) { if (tr.Line == l || On(l).FirstOrDefault() is not { } m) return; LeaveLine(tr); int to = Target(tr); tr.Orders = m.Orders; tr.Back = m.Back; tr.Conds = m.Conds; tr.WaitMax = m.WaitMax; tr.Line = l; tr.TurnK = -1; Keep(tr, to); }
	/// it keeps the stops, for itself
	public void LeaveLine(Train tr) { if (tr.Line == null) return; tr.Line = null; tr.Orders = tr.Orders.ToList(); tr.Conds = new(tr.Conds); }

	/// the train could leave this stop now: must it wait for the sake of its line?
	bool Spreads(Train tr, float dt)
	{
		var l = tr.Line; if (l is not { Spread: true } || l.Turn <= 0 || tr.Interval > 0 || tr.HoldT > MathF.Min(90, (float)l.Turn / 4)) return false; int n = List.Count(t => t.Line == l && t.Auto && t.Derailed == 0); if (n < 2) return false;
		if (!l.Left.TryGetValue(tr.OrderIdx, out var q) || q.id == tr.Id || Now - q.at > l.Turn / n * 0.95) return false;
		foreach (var t in List) if (t.WaitFor?.Contains(tr.Id) == true) return false;   // never in another train's way
		tr.HoldT += dt; tr.HoldSum += dt; return true;
	}
	/// it leaves the stop at place k of its turn
	void Leaves(Train tr, int k)
	{
		tr.HoldT = 0; if (tr.Line is not { } l) return; l.Left[k] = (Now, tr.Id);
		if (tr.TurnK == k) { double t = Now - tr.TurnAt - tr.HoldSum; l.Turn = l.Turn <= 0 ? t : l.Turn + (t - l.Turn) * 0.3; } if (tr.TurnK == k || tr.TurnK < 0) { tr.TurnK = k; tr.TurnAt = Now; tr.HoldSum = 0; }
	}

	string linesSig; List<(Line l, List<Stretch> way)> linesWay = new();
	/// every line's way over the track, from stop to stop; made anew when stops, lines or track change
	public List<(Line l, List<Stretch> way)> LineWays()
	{
		var L = Lines; string sig = $"{net.Version};{net.Stations.Count};" + string.Join("|", L.Select(l => { var t = On(l)[0]; return $"{l.No},{l.Col},{t.Id},{t.Back}:{string.Join(",", t.Orders)}"; })); if (sig == linesSig) return linesWay;
		linesSig = sig; linesWay = L.Select(l => (l, Round(On(l)[0], true).line)).ToList(); return linesWay;
	}
}
