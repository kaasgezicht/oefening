using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// "What needs me" (plan step I3): a quiet watcher. It looks round once a second (each train's way one at a time, so 40 trains cost
// nothing) and keeps a list of what has gone wrong and why; what is solved leaves the list by itself. A case can be put away for good
// ("Not again"), which the saved game remembers. Shown by ui/Ui.Alerts.cs. Plain C#.
public class Alerts
{
	public class Item { public string Key, Kind, Text; public Train T; public Station St; public Seg S; public Vector2? At; }
	public const float StandMax = 180, FullMax = 600, WearMax = 0.75f; public const double OrderEnds = 4 / 24.0;

	public Trains Trains; public TrackNet Net; public Money Money; public Fishing Fishing; public Coast Coast;
	public Func<Station, bool> Village = _ => true;   // whether it serves a village (elsewhere hardly anybody waits)
	public readonly HashSet<string> Muted = new();
	public event Action<Item> New;                    // a case that wasn't there before
	readonly Dictionary<string, Item> all = new(); readonly Dictionary<int, float> stood = new(), full = new(); readonly Dictionary<int, float> from = new(); readonly Dictionary<int, string> lost = new(); float t = 1; int turn;   // (from: where it was when it began to stand)
	/// what needs the player now, the worst first
	public List<Item> List => all.Values.Where(i => !Muted.Contains(i.Key)).OrderBy(i => Array.IndexOf(Order, i.Kind)).ToList();
	public int Away => all.Keys.Count(Muted.Contains);
	static readonly string[] Order = { "money", "derailed", "noway", "stands", "worn", "crowded", "order", "hold" };
	public Item Of(Train tr) { foreach (var i in all.Values) if (i.T == tr) return i; return null; }

	/// green: it runs or stands at a platform; amber: it waits for something, or you drive it; red: it needs you
	public int State(Train tr) => Of(tr) != null || tr.Derailed != 0 ? 2 : !tr.Auto || !tr.Arrived && MathF.Abs(tr.V) < 0.1f || tr.WaitFor != null ? 1 : 0;

	/// dt simulated seconds went by (0: the game is paused, only look round)
	public void Step(float dt)
	{
		if (Trains == null) return; var L = Trains.List;
		if (L.Count > 0) Way(L[turn = (turn + 1) % L.Count]);
		if (dt > 0 && (t += dt) < 1) return; float gone = dt > 0 ? t : 0; t = 0; if (dt == 0) foreach (var q in L) Way(q);
		var now = new List<Item>();
		foreach (var tr in L)
		{
			if (tr.Derailed != 0) { stood.Remove(tr.Id); now.Add(new Item { Kind = "derailed", T = tr, Text = $"{tr.Name} lies beside the rails" }); continue; }
			// getting nowhere: a train behind another creeps on by a metre now and then
			if (!from.TryGetValue(tr.Id, out float d0) || MathF.Abs(tr.Dist - d0) > 40 || !tr.Auto || tr.Arrived) { from[tr.Id] = tr.Dist; stood.Remove(tr.Id); } else stood[tr.Id] = stood.GetValueOrDefault(tr.Id) + gone;
			bool still = stood.ContainsKey(tr.Id);
			if (lost.TryGetValue(tr.Id, out var why)) now.Add(new Item { Kind = "noway", T = tr, Text = why });
			else if (still && stood[tr.Id] > StandMax) now.Add(new Item { Kind = "stands", T = tr, Text = $"{tr.Name} has stood still for {stood[tr.Id] / 60:0} min: {Why(tr)}" });
		}
		foreach (var st in Net.Stations)
		{
			if (st.TwinOf != 0) continue; bool was = all.ContainsKey("crowded:" + st.Id); var (n, cap, _) = L.Count > 0 && Village(st) ? Trains.WaitingAt(st) : (0, 1, null);
			if (cap > 0 && n >= cap * (was ? 0.8f : 0.98f) - 0.5f && n > 1) full[st.Id] = full.GetValueOrDefault(st.Id) + gone; else full.Remove(st.Id);
			if (full.GetValueOrDefault(st.Id) > FullMax) now.Add(new Item { Kind = "crowded", St = st, Text = $"{st.Name} is full, new people stay away: " + (L.Any(q => Trains.CallsAt(q, st)) ? "more or longer trains would help" : "no train calls there") });
		}
		if (Trains.WearOn)
		{
			Seg worst = null; int k = 0; foreach (var s in Net.Segs) if (!s.Pend && s.Wear > WearMax) { k++; if (worst == null || s.Wear > worst.Wear) worst = s; }
			if (worst != null) now.Add(new Item { Kind = "worn", S = worst, Text = $"{k} {(k == 1 ? "piece" : "pieces")} of track {(k == 1 ? "is" : "are")} worn out: trains crawl there" });
		}
		if (Money != null && Money.Cash < 0 && !Money.Free) now.Add(new Item { Kind = "money", Text = $"The money is gone (€ {Money.F(Money.Cash)}) and the bank lends no more: earn some, or sell a train" });
		if (Fishing != null && Coast != null) foreach (var h in Coast.H) foreach (var b in h.Boats) if (Fishing.Of(b) is { Lots.Count: > 0 } s)
				{
					if (s.Kg >= Fishing.HoldKg * 0.97f) now.Add(new Item { Key = "hold", Kind = "hold", At = new Vector2(b.X, b.Z), Text = $"The hold of your fishing boat is full ({s.Kg:0} kg): sell it at a harbour" });
					foreach (var g in Coast.H) if (Fishing.MarketOf(g) is { O: { } o } m && o.Until - m.Day < OrderEnds && s.Lots.Find(q => q.Fish == o.Fish) is { } lot)
							now.Add(new Item { Key = $"order:{Coast.H.IndexOf(g)}", Kind = "order", At = new Vector2(g.X, g.Z), Text = $"The harbour of {g.V?.Name ?? "a village"} wants {o.Fish} for {Math.Max(1, (o.Until - m.Day) * 24):0} more hours, and you have {lot.Kg:0} kg" });
				}
		var had = all.Keys.ToHashSet(); all.Clear();
		foreach (var i in now) { i.Key ??= i.Kind + (i.T != null ? ":" + i.T.Id : i.St != null ? ":" + i.St.Id : ""); if (all.TryAdd(i.Key, i) && !had.Contains(i.Key) && !Muted.Contains(i.Key)) New?.Invoke(i); }
		foreach (var id in stood.Keys.Concat(lost.Keys).Where(id => !L.Any(q => q.Id == id)).ToList()) { stood.Remove(id); lost.Remove(id); from.Remove(id); }
	}

	/// what was put away, for the saved game: trains by their place in the list (they get new numbers when a game is loaded)
	public List<string> Save()
	{
		var o = new List<string>();
		foreach (var k in Muted) { var q = k.Split(':'); if (q[0] is "derailed" or "noway" or "stands") { int i = Trains?.List.FindIndex(t => t.Id.ToString() == q[1]) ?? -1; if (i >= 0) o.Add($"{q[0]}:#{i}"); } else o.Add(k); }
		return o.Count > 0 ? o : null;
	}
	public void Load(List<string> d)
	{
		Muted.Clear(); all.Clear(); stood.Clear(); full.Clear(); lost.Clear(); from.Clear();
		foreach (var k in d ?? new()) { int h = k.IndexOf('#'); if (h < 0) Muted.Add(k); else if (int.TryParse(k[(h + 1)..], out int i) && i >= 0 && i < Trains?.List.Count) Muted.Add(k[..h] + Trains.List[i].Id); }
	}

	string Why(Train tr)
	{
		if (tr.WaitFor is { Count: > 0 } w) return "it waits for " + string.Join(" and ", w.Take(2).Select(id => Trains.List.Find(q => q.Id == id)?.Name ?? "another train"));
		if (tr.BumpBy != 0 && Trains.Now - tr.BumpAt < 60 && Trains.List.Find(q => q.Id == tr.BumpBy) is { } b) return $"{b.Name} is in the way. Signals before the points, or a second track, keep trains apart";
		return tr.Status is { Length: > 0 } s ? char.ToLower(s[0]) + s[1..] : "nobody knows why";
	}

	/// can it get where it has to go? With orders: over the points to each station (the maps the trains steer by); without: another station on the same track
	void Way(Train tr)
	{
		string bad = null;
		if (tr.Auto && tr.Derailed == 0 && Net.SegById(tr.Head.Sid) is { } seg)
		{
			if (tr.Orders.Count > 0)
			{
				int dir = tr.Rev >= 0 ? tr.Head.Dir : -tr.Head.Dir;
				foreach (int id in tr.Orders) if (Net.Stations.Find(s => s.Id == id) is { } st) { var D = Net.DistMap(st); if (!D.ContainsKey(TrackNet.K(seg, dir)) && !D.ContainsKey(TrackNet.K(seg, -dir))) { bad = $"{tr.Name} can't get to {st.Name}: no track leads there"; break; } }
			}
			else if (Net.Stations.Count > 0 && Near(seg) is var k && k < 2) bad = k == 0 ? $"{tr.Name} has no station on its track" : $"{tr.Name} has only one station on its track, so nobody can go anywhere";
		}
		if (bad != null) lost[tr.Id] = bad; else lost.Remove(tr.Id);
	}
	/// stations on the track this piece is part of (two is enough)
	int Near(Seg from)
	{
		var seen = new HashSet<int> { from.Id }; var todo = new Queue<Seg>(); todo.Enqueue(from); int n = 0;
		while (todo.Count > 0)
		{
			var s = todo.Dequeue(); foreach (var q in Net.Stations) if (q.Seg == s.Id && q.TwinOf == 0 && ++n > 1) return 2;
			foreach (int nd in new[] { s.A, s.B }) foreach (var q in Net.Linked(nd)) if (!q.Pend && seen.Add(q.Id)) todo.Enqueue(q);
		}
		return n;
	}
}
