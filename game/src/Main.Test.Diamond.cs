using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "diamond" (plan step G2): lines that cross at the same height, and trains that let each other pass there.
public partial class Main
{
	/// two lines of 2 × half metres that cross in the middle at this angle, at height 300, with a station at each end
	static (TrackNet n, Trains T, Seg a, Seg b) CrossLines(float half, float angle)
	{
		var n = new TrackNet(); foreach (float h in new[] { 0, angle }) n.AddPieces(null, new List<Piece> { new() { X0 = -half * MathF.Cos(h), Z0 = -half * MathF.Sin(h), H0 = h, L = 2 * half, Y0 = 300, Y1 = 300 } }, pushUndo: false);
		foreach (var s in n.Segs) foreach (float t in new[] { 60f, s.L - 60 }) n.Stations.Add(new Station { Id = n.NextId++, Seg = s.Id, T = t, Len = 60, Name = $"S{n.Stations.Count}" }); n.ClearRouting(); return (n, new Trains(n), n.Segs[0], n.Segs[1]);
	}

	/// --build=diamond [--view=top|low|flat|ghost]: a line laid straight across another, a signal before it and a train on each
	async System.Threading.Tasks.Task DiamondScene()
	{
		var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 160, 160, out float hd) is not { } o) return; string v = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? ""; World.Money.Cash = 1e8;
		float y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop, turn = Mathf.DegToRad(v == "flat" ? 14 : 70); Plan p = null; BuildStart S(float h, float dy) => new() { X = o.X - MathF.Cos(h) * 140, Z = o.Y - MathF.Sin(h) * 140, H = h, Y = y + dy };
		float Lie(float h) { float w = 0; for (int a = -140; a <= 140; a += 10) w = MathF.Max(w, MathF.Abs(TrackGeo.Ground0(o.X + MathF.Cos(h) * a, o.Y + MathF.Sin(h) * a) + TrackGeo.FormationDrop - y)); return w; }
		for (int t = 0; t < 400; t++) { var q = land.Land(null, 0, 0.12f); if (q == null) continue; var was = (o, y); o = q.Value; y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop; float best = Enumerable.Range(0, 18).Select(k => k * 0.17f).MinBy(h => MathF.Max(Lie(h), Lie(h + turn))); if (MathF.Max(Lie(best), Lie(best + turn)) < 4) { hd = best; break; } (o, y) = was; }
		var s1 = S(hd, 0); net.BuildPlan(Planner.Make(s1, new List<Piece> { Planner.PieceGeom(s1, 0, 280) }, null, ProfileMode.Fixed, 0, true)); var s2 = S(hd + turn, 0.6f); p = Planner.Make(s2, new List<Piece> { Planner.PieceGeom(s2, 0, 280) }, null, ProfileMode.Fixed, 0, true, near: net.NearFor(s2)); Log.Info($"diamond: {p.Ok} {p.Msg}"); if (!p.Ok) return; net.BuildPlan(p);
		var (a1, b1) = (net.Segs[^2], net.Segs[^1]); net.AddSignal(a1, 118, 1); net.AddSignal(b1, 118, 1); var q1 = TrackGeo.Point(a1, 60); var q2 = TrackGeo.Point(b1, v is "low" or "flat" ? 250 : 158); var t1 = World.Trains.Add(new Vector3(q1.x, y, q1.z), 1); var t2 = World.Trains.Add(new Vector3(q2.x, y, q2.z), 1); t2.Auto = false; t1.Rev = t1.Head.Dir; for (int i = 0; i < 400; i++) World.Trains.Step(0.1); Clock.Speed = 1; Log.Info($"diamond: {t1.Status} at {t1.Pose[0].Origin.DistanceTo(new Vector3(o.X, y, o.Y)):0} m; the other at {t2.Pose[0].Origin.DistanceTo(new Vector3(o.X, y, o.Y)):0} m");
		Builder.Close(); ui.CloseSheet(); ui.CloseCard(); await Frames(30); Cam.Goal = null; Cam.Target = new Vector3(o.X, y, o.Y); Cam.Yaw = -hd + 0.5f; Cam.Pitch = v == "top" ? 1.2f : v == "low" || v == "flat" ? 0.55f : 0.45f; Cam.Dist = v == "low" ? 11 : v == "flat" ? 24 : v == "top" ? 40 : 60; await Frames(40);
	}

	async System.Threading.Tasks.Task TestDiamond(Action<bool, string> Check)
	{
		var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; RailSettings.SetLimits(150, 0.04f); RailSettings.FollowProfile = true; var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704));
		try
		{
			TrackGeo.T = W; var land = new NetLab(W, 11); var net = land.N; if (CrossSpot(land, 200, 300, out float hd) is not { } o) { Check(false, "diamond: no place for the test"); return; }
			var p0 = new BuildStart { X = o.X - MathF.Cos(hd) * 150, Z = o.Y - MathF.Sin(hd) * 150, H = hd, Y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop + 1 }; net.BuildPlan(Planner.Make(p0, new List<Piece> { Planner.PieceGeom(p0, 0, 300) }, null, ProfileMode.Fixed, 0, true)); var main = net.Segs[0]; float y = p0.Y;
			Plan Over(float deg, float dy, float len = 90, ProfileMode mode = ProfileMode.Fixed, float at = 150) { float h = hd + Mathf.DegToRad(deg); var c = TrackGeo.Point(main, at); var st = new BuildStart { X = c.x - MathF.Cos(h) * len / 2, Z = c.z - MathF.Sin(h) * len / 2, H = h, Y = y + dy }; return Planner.Make(st, new List<Piece> { Planner.PieceGeom(st, 0, len) }, null, mode, 0, true, near: net.NearFor(st)); }
			string said = ""; bool all = true; int u0 = net.UndoCount;
			foreach (var (deg, dy) in new[] { (90f, 0f), (90, 0.9f), (-60, -0.9f), (30, 0.5f), (12, 0) })
			{
				var p = Over(deg, dy, deg == 12 ? 160 : 90); if (!p.Ok) { all = false; said += $" {deg}°: {p.Msg};"; continue; } net.BuildPlan(p); var x = net.Diamonds; land.Faults.Clear(); land.Crossings();
				bool ok = x.Count == 1 && MathF.Abs(x[0].Y - y) < 0.06f && MathF.Abs(TrackGeo.Y(net.Segs[1], x[0].Tb) - y) < 0.06f && p.Msg.Contains("crosses another line") && land.Faults.Count == 0; all &= ok; if (!ok) said += $" {deg}°: {x.Count} crossings, {p.Msg}, {string.Join(",", land.Faults.Keys)};"; net.Undo(); all &= net.Diamonds.Count == 0;
			}
			var flat = Over(6, 0, 200); var high = Over(90, 2.5f); net.Stations.Add(new Station { Id = 9999, Seg = main.Id, T = 150, Len = 60, Name = "S" }); net.RaiseChanged(); var plat = Over(90, 0); net.Stations.Clear(); net.RaiseChanged(); var small = Over(90, 0, 40, ProfileMode.Follow);
			Check(all && !flat.Ok && flat.Msg.Contains("flat an angle") && !high.Ok && !plat.Ok && plat.Msg.Contains("station") && small.Ok && small.Msg.Contains("crosses another line"), $"diamond: a level piece at 90, 60, 30 and 12° to another line, up to 0.9 m off, crosses it at its height {all}{said}; at 6° not ({flat.Msg}); 2.5 m higher not ({high.Msg}); not through a platform ({plat.Msg}); a short piece that follows the ground too ({small.Msg})");
			// removed, saved and loaded
			net.BuildPlan(Over(90, 0.5f)); int one = net.Diamonds.Count; var s = net.Segs[1]; net.Split(main, 100); net.RaiseChanged(); int split = net.Diamonds.Count; string js = Saves.ToJson(new SaveData { Nodes = net.Nodes, Segs = net.Segs }); var d2 = Saves.FromJson(js); var n2 = new TrackNet { Nodes = d2.Nodes, Segs = d2.Segs }; int saved = n2.Diamonds.Count; var stationOn = net.CheckStation(new Station { Id = -1, Seg = s.Id, T = 45, Len = 40 }); net.RemoveSeg(s.Id); int gone = net.Diamonds.Count;
			var g = net.Segs[0]; Check(one == 1 && split == 1 && saved == 1 && gone == 0 && !stationOn.ok && stationOn.msg.Contains("crosses"), $"diamond: still there when the line is cut elsewhere ({split}), saved and loaded ({saved}); gone with either line ({gone}); no platform over it ({stationOn.msg})");
		}
		finally { TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; }
		// ---- trains: two on each line, with and without signals, straight and at a flat angle
		string told = ""; bool good = true;
		foreach (var (deg, sigs) in new[] { (90f, false), (90f, true), (14f, false), (14f, true) })
		{
			var (n, T, a, b) = CrossLines(500, Mathf.DegToRad(deg)); if (sigs) foreach (var s in new[] { a, b }) foreach (float t in new[] { 380f, 620f }) n.AddSignal(s, t, 0); int hits = 0, both = 0; bool met = false; T.Crash += _ => hits++; var X = n.Diamonds[0]; float longest = 0; int calls = 0;
			var t1 = T.AddAt(n.Stations[0], 1, null, out _); var t2 = T.AddAt(n.Stations[2], 1, null, out _); (t1.AutoKmh, t2.AutoKmh) = (80, 62); T.AddStop(t1, n.Stations[0]); T.AddStop(t1, n.Stations[1]); T.AddStop(t2, n.Stations[2]); T.AddStop(t2, n.Stations[3]); var was = new Dictionary<int, bool>(); var stand = new Dictionary<int, float>();
			bool On(Train t) => t.Pose.Any(p => new Vector2(p.Origin.X, p.Origin.Z).Length() < X.R + 3);
			for (int i = 0; i < 36000; i++) { T.Step(0.1); if (On(t1) && On(t2)) both++; met |= On(t1) && t2.WaitFor != null || On(t2) && t1.WaitFor != null; foreach (var t in T.List) { if (t.Arrived && !was.GetValueOrDefault(t.Id)) calls++; was[t.Id] = t.Arrived; stand[t.Id] = MathF.Abs(t.V) < 0.1f && !t.Arrived ? stand.GetValueOrDefault(t.Id) + 0.1f : 0; longest = MathF.Max(longest, stand[t.Id]); } }
			good &= met && hits == 0 && both == 0 && calls > 50 && longest < 90; told += $" {deg}°{(sigs ? " with signals" : "")}: {calls} calls, {hits} collisions, {both} steps with both on it, waits at most {longest:0} s;";
		}
		Check(good, $"diamond: two trains on two lines that cross, an hour long:{told}");
		{
			// the signal before a crossing is red while a train is on it, for a train on its own and for one driven by hand; a train at rest there does not stop the other one for ever once it goes
			var (n, T, a, b) = CrossLines(400, Mathf.Pi / 2); var g = n.AddSignal(a, 300, 1); n.AddSignal(b, 30, 1); var t1 = T.AddAt(n.Stations[0], 1, null, out _); t1.Rev = t1.Head.Dir; T.AddStop(t1, n.Stations[1]); T.AddStop(t1, n.Stations[0]); var t2 = T.Add(new Vector3(0, 300, 10), 1); t2.Auto = false; for (int i = 0; i < 900; i++) T.Step(0.1); float d = MathF.Abs(t1.Pose[0].Origin.X); bool red = n.Signals.Count == 2 && T.SignalRed(g, 1), waits = t1.V == 0 && t1.WaitFor?.Contains(t2.Id) == true && t1.Pose[0].Origin.X < -100 && t1.Pose[0].Origin.X > -125; string why = $"{t1.Pose[0].Origin.X:0.0} m, {t1.V:0.00} m/s, {t1.Status}: " + T.WaitOf(t1)?.Text;
			t1.Auto = false; T.Step(0.1); bool hand = T.SignalRed(g, 1); t1.Auto = true; T.List.Remove(t2); for (int i = 0; i < 600; i++) T.Step(0.1); bool on = t1.Pose[0].Origin.X > 30; Check(red && waits && hand && on, $"diamond: the signal before it is red while a train stands on it {red}, the other waits there {waits} ({why}), by hand the same {hand}; then it goes on {on}");
			var near = n.AddSignal(a, 398, 1); Check(MathF.Abs(near.T - 400) > n.Diamonds[0].R, $"diamond: a signal put on the crossing itself comes to stand beside it, {MathF.Abs(near.T - 400):0.0} m away");
		}
		await System.Threading.Tasks.Task.CompletedTask;
	}
}
