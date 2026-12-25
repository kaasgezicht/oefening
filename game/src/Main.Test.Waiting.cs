using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "waiting": what a train says while it waits (rail/Wait.cs, render/WayView.cs). Is it true, and does the advice help when you follow it?
public partial class Main
{
	async System.Threading.Tasks.Task TestWaiting(Action<bool, string> Check)
	{
		float X(Trains.Stretch q, float t) => TrackGeo.Point(q.S, t).x;
		// a: two trains one after the other over a long line. b: one from each side
		(float stand, Trains.WaitNews w, float at, string bad) Run(bool meet, float half = 0, bool loop = false)
		{
			var loops = new List<(float, float)> { (300, 600), (3400, 3700) }; if (loop) loops.Insert(1, (half - 150, half + 150)); var (n, T) = PassingLine(4000, loops.ToArray(), new[] { 60f, 3940f });
			if (half > 0 && !loop) { var q = n.NearestOnTrack(half, 0, 2).Value; n.Signals.Add(new Signal { Id = n.NextId++, Seg = q.seg.Id, T = q.t, Dir = 1 }); n.ClearRouting(); }
			var a = T.Add(new Vector3(meet ? 3850 : 450, 0, 0), 2); var b = T.Add(new Vector3(meet ? 150 : 150, 0, 0), 2); a.Rev = (a.Head.Dir > 0) == !meet ? 1 : -1; b.Rev = b.Head.Dir > 0 ? 1 : -1; foreach (var t in T.List) { t.LastStation = t.Rev * t.Head.Dir > 0 ? n.Stations[0].Id : n.Stations[1].Id; t.AutoKmh = 60; }
			float still = 0, worst = 0, at = 0; Trains.WaitNews w = null; string bad = "";
			for (int i = 0; i < 6000; i++)
			{
				T.Step(0.1); foreach (var t in T.List) if ((t.WaitFor == null) != (T.WaitOf(t) == null)) bad += " says it waits when it doesn't, or the other way round;"; if (MathF.Abs(b.V) > 0.2f || b.Arrived) still = 0; else if ((still += 0.1f) > worst) { worst = still; if (T.WaitOf(b) is { } q) { if (q.Advice != null && b.RedT < 20) bad += " advice at once;"; if (w == null || w.Advice == null) { w = q; at = b.Pose[0].Origin.X; } } }
				if (T.List.Any(t => t.LastStation == n.Stations[t == b ? 1 : meet ? 0 : 1].Id && t == b)) break;
			}
			return (worst, w, at, bad);
		}
		foreach (bool meet in new[] { false, true })
		{
			var r = Run(meet); string what = meet ? "a train the other way" : "a train ahead"; var w = r.w; if (w == null) { Check(false, $"waiting: {what}: nobody waited"); continue; }
			float lo = w.Red.Min(q => MathF.Min(X(q, q.A), X(q, q.B))), hi = w.Red.Max(q => MathF.Max(X(q, q.A), X(q, q.B)));
			Check(r.bad == "" && w.Text.Contains("Train 1") && lo > r.at - 2 && lo < 660 && hi is > 3300 and < 3500, $"waiting: {what}: \"{w.Text}\" red from {lo:0} to {hi:0} m, the train at {r.at:0}{r.bad[..Math.Min(120, r.bad.Length)]}");
			var after = w.Place == null ? r : Run(meet, w.Place.Value.X, meet);
			Check(w.Build == (meet ? "track" : "signal") && w.Place is { } p && p.X is > 1700 and < 2300 && r.stand > 60 && after.stand < r.stand * 0.75f, $"waiting: {what}: \"{w.Advice}\" at {w.Place?.X:0} m; it waited {r.stand:0} s, with the advice followed {after.stand:0} s");
		}
		// busy networks: every train that waits says for whom and shows a stretch; every way is one line of track from the train to its platform
		{
			int waits = 0, ways = 0, ends = 0, advice = 0; var bad = new List<string>(); ulong us = 0;
			foreach (var (seed, parts) in new[] { (2004, 4), (9002, 2), (1, 4) })
			{
				var L = TrafficLab.Make(seed, parts); L.Fill(6); L.OneWay(); var T = L.T;
				for (int i = 0; i < 12000; i++)
				{
					T.Step(0.1); if (i % 100 != 0) continue;
					foreach (var t in T.List)
					{
						var t0 = Time.GetTicksUsec(); var way = T.WayOf(t); var w = T.WaitOf(t); us += Time.GetTicksUsec() - t0; ways++;
						for (int k = 1; k < way.Count; k++) { var (e, s) = (TrackGeo.Point(way[k - 1].S, way[k - 1].B), TrackGeo.Point(way[k].S, way[k].A)); if (MathF.Abs(e.x - s.x) + MathF.Abs(e.z - s.z) > 0.3f) { bad.Add($"{seed}: the way of {t.Name} has a gap"); break; } }
						if (way.Count > 0 && T.Dest(t) is { } d) { if (way[^1].S.Id == d.Seg) ends++; else bad.Add($"{seed}: the way of {t.Name} doesn't reach {d.Name} ({way.Count} pieces, {way.Sum(q => q.Len) / 1000:0.0} km, {way.Zip(way.Skip(1)).Count(q => q.First.S == q.Second.S)} turns)"); }
						if (t.WaitFor == null) continue; waits++; if (w?.Advice != null) advice++; if (w == null || w.Red.Count == 0 || w.Red.Sum(q => q.Len) < 5) bad.Add($"{seed}: {t.Name} waits and shows nothing");
					}
				}
			}
			Check(bad.Count == 0 && waits > 50, $"waiting: busy networks: {waits} times a waiting train said why ({advice} with advice), {ends} of {ways} ways end at a platform, {us / 1000f / ways:0.00} ms each{(bad.Count > 0 ? $"; {bad.Count} wrong: " + string.Join("; ", bad.Distinct().Take(4)) : "")}");
		}
		// in the game: the card tells it, the way lies on the track, the setting takes it off
		{
			var net = World.Net; var T = World.Trains; int u0 = net.UndoCount; double cash = World.Money.Cash; bool free = World.Money.Free, set = Settings.D.TrainWay; World.Money.Free = true; var were = T.List.ToList(); T.List.Clear(); var cam = (Cam.Target, Cam.Dist); if (Builder.Active) CloseBuild(); ui.CloseSheet();
			net.AddPieces(null, new List<Piece> { new() { X0 = 600, Z0 = 700, L = 900, Y0 = 600, Y1 = 600 } }); var s = net.Segs[^1]; var st = new Station { Id = net.NextId++, Seg = s.Id, T = 850, Len = 40, Name = "Far end" }; net.Stations.Add(st); net.AddSignal(s, 300);
			var a = T.Add(new Vector3(1100, 0, 700), 1); var b = T.Add(new Vector3(700, 0, 700), 1); a.Auto = false; b.Orders = new() { st.Id }; b.Rev = b.Head.Dir > 0 ? 1 : -1; for (int i = 0; i < 700; i++) T.Step(0.1);
			ui.SelectTrain(b); await Frames(4); var V = World.Ways; string says = ui.CardSays; bool on = V.Shown && V.Wait?.Red.Count > 0 && V.Way.Count > 0; Settings.D.TrainWay = false; V._Process(0.5); bool off = !V.Shown && V.RingSays == null; Settings.D.TrainWay = true; V._Process(0.5); bool again = V.Shown; T.List.Remove(a); a.Pose = Array.Empty<Transform3D>(); for (int i = 0; i < 20; i++) T.Step(0.1); ui.SelectTrain(b); await Frames(4); V._Process(0.5); bool gone = ui.CardSays == null && V.Shown && V.Wait == null; ui.DismissCard(); V._Process(0.5); bool none = !V.Shown;
			Check(says?.Contains(a.Name) == true && on && off && again && gone && none, $"waiting: the card says \"{says}\", way and red stretch on the track {on}, off with the setting {off}, no word when the line is free {gone}, nothing without the card {none}");
			T.List.Clear(); net.Stations.Remove(st); while (net.UndoCount > u0) net.Undo(); T.List.AddRange(were); World.Money.Cash = cash; World.Money.Free = free; Settings.D.TrainWay = set; (Cam.Target, Cam.Dist) = cam; await Frames(2);
		}
	}
}
