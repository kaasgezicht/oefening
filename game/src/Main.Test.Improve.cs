using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "improve" (plan step G4): where time is lost (rail/Improve.cs), the old track closing while trains run (rail/Closing.cs), and the whole thing played by mouse and pad.
public partial class Main
{
	/// a line eastwards with a hat in it: right, out, along, back and on, curves of radius R; its far end
	static TNode HatLine(TrackNet n, float x, float z, float y, float run, float R, float leg, float top, int side = 1)
	{
		var l = new List<Piece>(); float px = x, pz = z, ph = 0; void Go(float k, float len) { var q = new Piece { X0 = px, Z0 = pz, H0 = ph, K = k * side, L = len, Y0 = y, Y1 = y }; l.Add(q); var e = TrackGeo.Point(q, len); (px, pz, ph) = (e.x, e.z, e.h); } float q4 = R * Mathf.Pi / 2;
		Go(0, run); Go(1 / R, q4); Go(0, leg); Go(-1 / R, q4); Go(0, top); Go(-1 / R, q4); Go(0, leg); Go(1 / R, q4); Go(0, run); return n.AddPieces(null, l);
	}

	void TestImprove(Action<bool, string> Check)
	{
		{
			// what is found, and nothing on a good line or over a station
			var n = new TrackNet(); HatLine(n, 0, 0, 300, 400, 60, 120, 100); var f = Improve.Find(n, 60 / 3.6f); var s = new TrackNet(); s.AddPieces(null, new List<Piece> { new() { L = 1500, Y0 = 300, Y1 = 300 } }); var good = Improve.Find(s, 60 / 3.6f); float slow = f.Count > 0 ? f[0].Win : 0; var o = f.FirstOrDefault(); var (p, q) = o == null ? (default, default) : (TrackGeo.Point(o.Run.At(o.A).s, o.Run.At(o.A).t), TrackGeo.Point(o.Run.At(o.B).s, o.Run.At(o.B).t));
			var mid = n.Segs[4]; n.Stations.Add(new Station { Id = n.NextId++, Seg = mid.Id, T = mid.L / 2, Len = 60 }); var with = Improve.Find(n, 60 / 3.6f); bool over = with.Any(w => w.Run.Of(mid, mid.L / 2) is { } d && d > w.A && d < w.B);
			Check(f.Count >= 1 && slow is > 12 and < 40 && MathF.Abs(p.z) < 20 && MathF.Abs(q.z) < 20 && q.x - p.x > 250 && good.Count == 0 && !over, $"improve: a line with a hat in it: {f.Count} slow stretch, {slow:0} s to win between x {p.x:0} and {q.x:0}; on a straight line {good.Count}; none lies over a station {!over}");
			float t60 = Improve.Time(new List<Piece> { new() { L = 600 } }, 60 / 3.6f), tc = Improve.Time(new List<Piece> { new() { L = 250 }, new() { L = 100, K = 1 / 50f }, new() { L = 250 } }, 100 / 3.6f), t100 = Improve.Time(new List<Piece> { new() { L = 600 } }, 100 / 3.6f); Check(MathF.Abs(t60 - 36) < 0.5f && tc > t100 + 3, $"improve: 600 m at 60 km/h takes {t60:0.0} s; at 100 km/h {t100:0.0} s, with a tight curve in it {tc:0.0} s");
		}
		{
			// a junction made in the piece a train stands on, and undone: the train stays where it is
			var n = new TrackNet(); var T = new Trains(n); n.Changed += T.TrackChanged; n.AddPieces(null, new List<Piece> { new() { L = 400, Y0 = 300, Y1 = 300 } }); float worst = 0; int gone = 0; foreach (int rev in new[] { 1, -1 }) foreach (float at in new[] { 60f, 150f, 185f, 300f })
				{
					T.List.Clear(); var t = T.Add(new Vector3(200, 300, 0), 1); t.Rev = rev; t.Auto = false; T.Step(0.1); var p0 = t.Pose.Select(p => p.Origin).ToArray(); float Off() => T.List.Count == 0 ? 999 : t.Pose.Select((p, i) => p.Origin.DistanceTo(p0[i])).Max();
					n.Split(n.Segs[0], at); n.RaiseChanged(); T.Step(0.1); worst = MathF.Max(worst, Off()); n.Undo(); T.Step(0.1); worst = MathF.Max(worst, Off()); if (T.List.Count == 0) gone++;
				}
			Check(gone == 0 && worst < 0.1f, $"improve: a junction made under a train, and undone: {gone} of 8 trains lost, moved at most {worst:0.00} m");
		}
		foreach (bool on in new[] { false, true })
		{
			// a train goes to and fro; a straight line is laid beside the hat and the old track closed, with the train on it or not
			var n = new TrackNet(); var T = new Trains(n); n.Changed += T.TrackChanged; HatLine(n, 0, 0, 300, 400, 60, 120, 100); foreach (var (i, t) in new[] { (0, 100f), (8, 300f) }) n.Stations.Add(new Station { Id = n.NextId++, Seg = n.Segs[i].Id, T = t, Len = 60, Name = i == 0 ? "A" : "B" }); var top = n.Segs[4]; n.Signals.Add(new Signal { Id = n.NextId++, Seg = top.Id, T = 30, Dir = 1 }); n.ClearRouting();
			var tr = T.Add(new Vector3(150, 300, 0), 1); tr.AutoKmh = 60; foreach (var s in n.Stations) T.AddStop(tr, s); int calls = 0; bool was = tr.Arrived; double Lap() { double t0 = -1; int c0 = calls; for (int i = 0; i < 20000; i++) { T.Step(0.1); if (tr.Arrived && !was) { calls++; if (t0 < 0) t0 = T.Now; else if (calls - c0 == 3) { was = true; return T.Now - t0; } } was = tr.Arrived; } return 9999; }
			double before = Lap(); var hat = n.Segs.Skip(1).Take(7).Select(s => s.Id).ToHashSet(); for (int i = 0; i < 20000 && T.On(n.Segs[4].Id) != null != on; i++) T.Step(0.1); if (!on) for (int i = 0; i < 20000 && hat.Any(h => T.On(h) != null); i++) T.Step(0.1);
			int id0 = n.NextId; var (s0, s8) = (n.Segs[0], n.Segs[8]); n.PushUndo(); var na = n.Split(s0, 380, false); var nb = n.Split(s8, 20, false); n.AddPieces(na, new List<Piece> { new() { X0 = 380, L = nb.X - 380, Y0 = 300, Y1 = 300 } }, nb, pushUndo: false); var laid = new List<Seg> { n.Segs[^1] }; var old = n.OldWay(laid); int seen = Improve.Find(n, 60 / 3.6f).Count; int segs = n.Segs.Count, undo = n.UndoCount; if (old == null) { Check(false, "improve: no old way found"); continue; }
			n.Shut(old, laid); bool stands = n.Segs.Any(s => s.Shut), moved = n.Signals.Count(g => g.Seg == laid[0].Id) == 1; string js = System.Text.Json.JsonSerializer.Serialize(n.Segs, Saves.Opt); bool kept = System.Text.Json.JsonSerializer.Deserialize<List<Seg>>(js, Saves.Opt).Count(s => s.Shut) == old.Count; int went = 0; T.TakenUp += _ => went++; float gone = 0; bool rail = true; while (n.Closing && gone < 400) { rail &= !tr.Pose.Any(p => float.IsNaN(p.Origin.X)); T.Step(0.1); gone += 0.1f; }
			double after = Lap(); bool clean = n.Segs.Count == segs - old.Count && n.Junctions().Count() == 0 && n.Signals.Count == 1; n.Undo(); bool back = n.Segs.Count == segs && !n.Closing && n.UndoCount == undo; for (int i = 0; i < 100; i++) T.Step(0.1); back &= n.Segs.Count == segs;
			Check(seen == 0 && stands && moved && kept && went == 1 && gone < 200 && (on ? gone > 1 : gone < 1) && rail && clean && before - after > 20 && back, $"improve: the old track closed {(on ? "with the train on it" : "while it was empty")}: gone after {gone:0.0} s, saved {kept}, its signal on the new track {moved}, nothing left over {clean}, not orange any more with the new line beside it {seen == 0}; three calls took {before:0} s, now {after:0} s; undo brings it back open {back}");
		}
	}

	/// a new player: Route, the orange stretch, Build, close the old track
	async System.Threading.Tasks.Task PlayImprove(Action<bool, string> Check, Vector3 o)
	{
		var b = Builder; var net = World.Net; int u0 = net.UndoCount; float yaw0 = Cam.Yaw; bool pad0 = Pad.Active, follow = RailSettings.FollowProfile; var tool0 = b.Tool; RailSettings.FollowProfile = true;
		void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true }); async System.Threading.Tasks.Task PadB(JoyButton j) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(2); } }
		foreach (bool pad in new[] { false, true })
		{
			while (net.UndoCount > u0) net.Undo(); Pad.Active = pad; b.SetTool(BuildTool.Mode.Pieces); float len0 = net.Segs.Sum(s => s.L); int j0 = net.Junctions().Count(); HatLine(net, o.X - 290, o.Z - 90, o.Y, 120, 60, 40, 100); int had = net.Segs.Count; Cam.Follow = null; Cam.Goal = null; Cam.Pitch = 1.1f; Cam.Dist = 520; Cam.Target = o; await Frames(30); int presses = 0;
			if (pad) { for (int i = 0; i < 9 && b.Tool != BuildTool.Mode.Route; i++) await PadB(JoyButton.RightStick); } else K(Key.Key3); await Frames(4); int shown = b.Ghost.SlowShown; string hint = b.Info; if (b.Slow.Count == 0) { Check(false, $"improve: by {(pad ? "pad" : "mouse")}: no slow stretch shown ({b.Tool})"); continue; }
			var at = b.Slow[0].Mid; if (pad) { Cam.Target = at; await Frames(25); presses++; await PadB(JoyButton.A); } else { presses++; var p = Cam.Unproject(at); b._UnhandledInput(new InputEventMouseMotion { Position = p }); foreach (bool d in new[] { true, false }) { b._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p }); await Frames(1); } }
			for (ulong t = Time.GetTicksMsec(); (b.Busy || b.Plan == null) && Time.GetTicksMsec() - t < 9000;) await Frames(3); bool found = b.Plan?.Ok == true; string gain = b.Gain, label = b.LabelFor(b.Plan); presses++; if (pad) await PadB(JoyButton.X); else K(Key.Enter); await Frames(3); bool offer = b.CanClose; string info = b.Info; presses++; if (pad) await PadB(JoyButton.X); else K(Key.Enter); await Frames(3); bool closed = net.Closing || !b.CanClose; for (int i = 0; i < 20; i++) World.Trains.Step(0.1); await Frames(3);
			bool gone = !net.Closing && net.Junctions().Count() == j0; float len = net.Segs.Sum(s => s.L) - len0; Check(shown >= 1 && hint.Contains("Orange") && found && gain.Contains("quicker") && label.Contains("quicker") && offer && info.Contains("old track") && closed && gone && len < 800, $"improve: by {(pad ? "pad" : "mouse")}: {shown} orange stretch, a route there {found} (\"{gain}\"), built, the old track closed and gone {gone} in {presses} presses; {len:0} m left");
		}
		// something in the way: it looks further out, and else says there is none; never a detour or one that can't be built
		var block = Planner.Blocked; while (net.UndoCount > u0) net.Undo(); Pad.Active = false; b.SetTool(BuildTool.Mode.Route); HatLine(net, o.X - 290, o.Z - 90, o.Y, 120, 60, 40, 100); await Frames(4); Planner.Blocked = (x, z) => MathF.Abs(x - o.X) < 40 && z < o.Z - 30 && z > o.Z - 900 ? "A wall" : block?.Invoke(x, z);
		if (b.Slow.Count > 0) { ui.Messages.Clear(); b.TakeSlow(b.Slow[0]); for (ulong t = Time.GetTicksMsec(); (b.Busy || b.Plan == null && b.RtA != null) && Time.GetTicksMsec() - t < 40000;) await Frames(3); bool none = b.Plan == null && b.RtA == null && ui.Messages.Any(q => q.Item2.StartsWith("No quicker")) && b.Info.StartsWith("No quicker"); Check(none || b.Wins(b.Plan), $"improve: with a wall across: {(none ? "it says there is no quicker line" : b.Plan?.Msg + ", " + b.Gain)}"); }
		else Check(false, "improve: no slow stretch"); Planner.Blocked = block; b.RouteClear();
		while (net.UndoCount > u0) net.Undo(); Pad.Active = pad0; Cam.Yaw = yaw0; RailSettings.FollowProfile = follow; b.SetTool(tool0);
	}

	/// --build=improve [--view=slow|route|old]: a line with a hat in it on the Route tool: where time is lost, the better line, and the old track that can go
	async System.Threading.Tasks.Task ImproveScene()
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "slow"; var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 160, 160, out float _) is not { } oo) return; var o = new Vector3(oo.X, 0, oo.Y); World.Money.Cash = 1e8; float y = World.T.SampleH(o.X, o.Z) + TrackGeo.FormationDrop; while (net.Segs.Count > 0) net.RemoveSeg(net.Segs[0].Id);
		var G = World.T.G; for (int j = (int)((o.Z - 150) / G.cs); j < (o.Z + 200) / G.cs; j++) for (int i = (int)((o.X - 330) / G.cs); i < (o.X + 330) / G.cs; i++) G.SetH0(i, j, y - TrackGeo.FormationDrop);
		HatLine(net, o.X - 290, o.Z + 140, y, 120, 60, 20, 100, -1); ui.CloseSheet(); ui.CloseCard(); ui.ShowHud(true); if (!Builder.Active) { Builder.Open(); ui.ShowBuild(Builder); } Builder.SetTool(BuildTool.Mode.Route); ui.ShowBuild(Builder); await Frames(60); Cam.Goal = null; Cam.Target = new Vector3(o.X, y, o.Z + 60); Cam.Yaw = 0; Cam.Pitch = 0.95f; Cam.Dist = 430; await Frames(30);
		if (view != "slow") { Builder.TakeSlow(Builder.Slow[0]); for (int i = 0; i < 600 && (Builder.Busy || Builder.Plan == null); i++) await Frames(1); if (view == "old") Builder.Confirm(); await Frames(20); } Log.Info($"improve: {Builder.Info} / {Builder.Gain}");
	}
}
