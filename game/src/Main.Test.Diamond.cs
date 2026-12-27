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

	/// two tracks to the west and east with a branch of two tracks to the south, each arm with a loop and a station at its end, right-hand running with signals, and so many pairs of trains
	static (TrackNet n, Trains T, string why) DoubleLines(int pairs)
	{
		const float g = 4.5f, y = 300, R = 160; string bad = null; var n = new TrackNet(); var T = new Trains(n); Piece P(float x, float z, float h, float k, float l) => new() { X0 = x, Z0 = z, H0 = h, K = k, L = l, Y0 = y, Y1 = y };
		TNode Lay(TNode a, TNode to, params Piece[] l) => n.AddPieces(a, l.ToList(), to, pushUndo: false);
		// the line: A (north, trains to the west) and B (south, trains to the east); the branch leaves both at x = 0 and turns to the right
		var a0 = Lay(null, null, P(-900, 0, 0, 0, 900)); var aW = n.Nodes[0]; var aE = Lay(a0, null, P(0, 0, 0, 0, 900)); int k = n.Nodes.Count; var b0 = Lay(null, null, P(-900, g, 0, 0, 900)); var bW = n.Nodes[k]; var bE = Lay(b0, null, P(0, g, 0, 0, 900));
		TNode Branch(TNode at, float r, float z) { var c = P(0, z, 0, 1 / r, r * Mathf.Pi / 2); var e = TrackGeo.Point(c, c.L); return Lay(at, null, c, P(e.x, e.z, e.h, 0, 700)); } var aS = Branch(a0, R + g, 0); var bS = Branch(b0, R, g);
		// the loops: out of the track that leads away, round, and into the other one
		void Loop(TNode from, TNode to)
		{
			float gap = new Vector2(from.X - to.X, from.Z - to.Z).Length(), th = MathF.Acos((1 + gap / 2 / R) / 2), h = from.H; int left = -1; float lat = -(to.X - from.X) * MathF.Sin(h) + (to.Z - from.Z) * MathF.Cos(h); left = lat > 0 ? -1 : 1;   // first away from the other track, then round towards it
			var p1 = P(from.X, from.Z, h, left / R, R * th); var e1 = TrackGeo.Point(p1, p1.L); var p2 = P(e1.x, e1.z, e1.h, -left / R, R * (Mathf.Pi + 2 * th)); var e2 = TrackGeo.Point(p2, p2.L); var p3 = P(e2.x, e2.z, e2.h, left / R, R * th); var e3 = TrackGeo.Point(p3, p3.L);
			if (new Vector2(e3.x - to.X, e3.z - to.Z).Length() > 0.5f) bad = $"loop open by {new Vector2(e3.x - to.X, e3.z - to.Z).Length():0.0} m"; int s0 = n.Segs.Count; Lay(from, to, p1, p2, p3); var mid = n.Segs[s0 + 1]; n.Stations.Add(new Station { Id = n.NextId++, Seg = mid.Id, T = mid.L / 2, Len = 60, Name = "WES"[n.Stations.Count].ToString() });
		}
		Loop(aW, bW); Loop(bE, aE); Loop(bS, aS); n.ClearRouting();
		// signals: on every piece, for the way its trains run
		foreach (var s in n.Segs.ToList()) { bool west = s.B == a0.Id || s.A == a0.Id; int dir = west ? -1 : 1; if (s.A == a0.Id && MathF.Abs(s.K) > 0) dir = -1; if (s.L < 200) continue; for (float t = 120; t < s.L - 60; t += 170) n.Signals.Add(new Signal { Id = n.NextId++, Seg = s.Id, T = t, Dir = IsBack(n, s, aS, a0) ? -1 : dir }); }
		foreach (var (sg, t, dir) in new[] { (n.Linked(a0.Id).First(s => s.A == a0.Id && s.K == 0), 60f, -1), (n.Linked(b0.Id).First(s => s.B == b0.Id), 840f, 1), (n.Linked(a0.Id).First(s => s.A == a0.Id && s.K != 0), 80f, -1) }) n.Signals.Add(new Signal { Id = n.NextId++, Seg = sg.Id, T = t, Dir = dir });
		n.ClearRouting(); if (bad != null) return (n, T, bad); var ways = new[] { (0, 1), (0, 2), (1, 2) }; int id = 0;
		foreach (var (u, v) in ways.Take(pairs)) for (int i = 0; i < 2; i++) { float x = -800 + 130 * id; bool a = id % 2 == 0; var t = T.Add(new Vector3(x, y, a ? 0 : g), 1); if (t == null) return (n, T, "no room"); int want = a ? -1 : 1; var s = n.SegById(t.Head.Sid); if (t.Head.Dir * t.Rev != want) t.Rev = -t.Rev; t.AutoKmh = 70; T.AddStop(t, n.Stations[i == 0 ? u : v]); T.AddStop(t, n.Stations[i == 0 ? v : u]); id++; }
		return (n, T, null);
	}
	static bool IsBack(TrackNet n, Seg s, TNode aS, TNode a0) => s.B == aS.Id && s.A != a0.Id;   // the branch's straight piece towards the crossing

	/// a double junction as a new player builds it, by mouse and by pad: a line, "Parallel" beside it, a junction whose branch crosses the second track, and "Parallel" along the branch
	async System.Threading.Tasks.Task PlayDouble(Action<bool, string> Check, Vector3 o)
	{
		var b = Builder; var net = World.Net; int n0 = net.Segs.Count, u0 = net.UndoCount; string said = ""; var ends = new List<string>(); float yaw0 = Cam.Yaw; bool follow = RailSettings.FollowProfile; string slope0 = b.Slope; var piece0 = (b.Len, b.Dir, b.ParSide, b.Tool); RailSettings.FollowProfile = true; b.SetSlope("follow");
		void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true });
		async System.Threading.Tasks.Task PadB(JoyButton j) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(2); } }
		foreach (bool pad in new[] { false, true })
		{
			while (net.UndoCount > u0) net.Undo(); Pad.Active = pad; net.AddPieces(null, new List<Piece> { new() { X0 = o.X - 300, Z0 = o.Z - 60, H0 = 0, L = 600, Y0 = o.Y, Y1 = o.Y } }); Cam.Follow = null; Cam.Goal = null; Cam.Yaw = 0; Cam.Pitch = 1.1f; Cam.Dist = pad ? 120 : 520; Cam.Target = o; await Frames(40); if ((-Cam.GlobalTransform.Basis.Z).X < 0.3f) { Cam.Yaw = -Mathf.Pi / 2; await Frames(20); if ((-Cam.GlobalTransform.Basis.Z).X < 0) Cam.Yaw = Mathf.Pi / 2; await Frames(20); }
			async System.Threading.Tasks.Task At(float x, float z)
			{
				var w = new Vector3(o.X + x, o.Y, o.Z + z); if (pad) { Cam.Goal = null; Cam.Target = w; await Frames(25); await PadB(JoyButton.A); return; }
				var p = Cam.Unproject(w); b._UnhandledInput(new InputEventMouseMotion { Position = p }); foreach (bool d in new[] { true, false }) { b._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p }); await Frames(1); }
			}
			async System.Threading.Tasks.Task Ok() { said += $" [{b.Plan?.Ok} {b.Plan?.Msg}{(b.Plan == null ? $"{b.Tool} {b.Branch} {b.Cur != null} {b.Info}" : "")}]"; if (pad) await PadB(JoyButton.X); else K(Key.Enter); await Frames(3); }
			async System.Threading.Tasks.Task ToolTo(BuildTool.Mode m, bool branch = false) { if (!pad) { K(branch ? Key.J : m == BuildTool.Mode.Parallel ? Key.Key6 : Key.Key1); return; } for (int i = 0; i < 9 && !(branch ? b.Branch : !b.Branch && !b.Remove && b.Tool == m); i++) await PadB(JoyButton.RightStick); }
			b.SetTool(BuildTool.Mode.Pieces); b.ParGapI = 0; b.ParSide = 1; b.ParJoins = 0;
			// a click while the game stutters: it stood still for 0.7 s between down and up, and the click got lost (found 27 Dec: this section failed at random on a busy machine)
			if (!pad) { await ToolTo(BuildTool.Mode.Parallel); var pc = Cam.Unproject(new Vector3(o.X - 280, o.Y, o.Z - 60)); foreach (bool d in new[] { true, false }) { b._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = pc }); if (d) System.Threading.Thread.Sleep(700); await Frames(2); } Check(b.ParA != null, $"diamond: a click counts also when the game stands still for a moment ({b.ParA != null})"); b.ParClear(); b.SetTool(BuildTool.Mode.Pieces); }
			await ToolTo(BuildTool.Mode.Parallel); await At(-280, -60); await At(280, -60); if (b.Par?.Plan?.Ok != true || TrackGeo.Point(b.Plan.Pieces[0], 0).z < o.Z - 60) b.ParFlip(); await Ok();
			await ToolTo(BuildTool.Mode.Pieces, true); await At(-150, -60); b.SetDir(1); await Ok(); b.SetDir(0); b.AddLen(200); await Ok(); int one = net.Diamonds.Count;
			// along the branch: its far end first, then the line it comes from
			var last = net.Segs[^1]; var e = TrackGeo.Point(last, last.L * 0.7f); await ToolTo(BuildTool.Mode.Parallel); await At(e.x - o.X, e.z - o.Z); await At(-200, -60); if (b.Par?.OnB == null) b.ParFlip(); await Ok();
			int js = net.Junctions().Count(); var lab = new NetLab(World.T, 1) { N = net }; lab.Joins(); lab.Crossings(); string res = $"{one} crossing, {js} junctions, {net.Diamonds.Count} crossings, faults: {string.Join(", ", lab.Faults.Select(f => f.Key + " " + f.Value.ex))}"; ends.Add(res); said += " " + res + ";"; bool good = one == 1 && js == 2 && net.Diamonds.Count == 1 && lab.Faults.Count == 0;
			Check(good, $"diamond: a double junction by {(pad ? "pad" : "mouse")} with the normal pieces:{said}"); said = "";
			// a line that crosses both, and a second track beside it: four more crossings
			if (!pad) { float dx = 170; var st = new BuildStart { X = o.X + dx, Z = o.Z - 110, H = Mathf.Pi / 2, Y = o.Y }; var p = Planner.Pieces(net, st, 0, 100, ProfileMode.Fixed, 0); if (p.Ok) net.BuildPlan(p); int two = net.Diamonds.Count; var x = net.Segs[^1]; var par = net.PlanParallel(x, 5, x, 95, 1, 4.5f, false, false); if (par.Plan?.Ok == true) net.BuildParallel(par); lab.Faults.Clear(); lab.Crossings(); Check(two == 3 && net.Diamonds.Count == 5 && lab.Faults.Count == 0, $"diamond: a line over both tracks {two - 1} crossings ({p.Msg}), a second track beside it {net.Diamonds.Count - two} more ({par.Plan?.Msg ?? par.Bad}) {string.Join(",", lab.Faults.Keys)}"); }
		}
		// laid and undone before it was drawn: nothing of it may stay in the world
		while (net.UndoCount > u0) net.Undo(); for (int i = 0; i < 80; i++) await Frames(1); int seen = World.Rails.Shown; net.AddPieces(null, new List<Piece> { new() { X0 = o.X - 300, Z0 = o.Z - 60, H0 = 0, L = 600, Y0 = o.Y, Y1 = o.Y } }); net.Undo(); for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 1500;) await Frames(2);
		Check(World.Rails.Shown == seen && seen == net.Segs.Count, $"diamond: a piece undone before it was drawn leaves nothing behind: {World.Rails.Shown} pieces drawn, {net.Segs.Count} there");
		while (net.UndoCount > u0) net.Undo(); Pad.Active = false; Cam.Yaw = yaw0; RailSettings.FollowProfile = follow; b.SetSlope(slope0); b.ParGapI = 0; b.ParJoins = 3; b.AddLen(piece0.Len - b.Len); b.SetDir(piece0.Dir); b.ParSide = piece0.ParSide; b.SetTool(piece0.Tool);
	}

	/// --build=diamond [--view=top|low|flat|double]: a line laid straight across another, a signal before it and a train on each
	async System.Threading.Tasks.Task DiamondScene()
	{
		var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 160, 160, out float hd) is not { } o) return; string v = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? ""; World.Money.Cash = 1e8;
		float y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop, turn = Mathf.DegToRad(v == "flat" ? 14 : 70); Plan p = null; BuildStart S(float h, float dy) => new() { X = o.X - MathF.Cos(h) * 140, Z = o.Y - MathF.Sin(h) * 140, H = h, Y = y + dy };
		float Lie(float h) { float w = 0; for (int a = -140; a <= 140; a += 10) w = MathF.Max(w, MathF.Abs(TrackGeo.Ground0(o.X + MathF.Cos(h) * a, o.Y + MathF.Sin(h) * a) + TrackGeo.FormationDrop - y)); return w; }
		for (int t = 0; t < 400; t++) { var q = land.Land(null, 0, 0.12f); if (q == null) continue; var was = (o, y); o = q.Value; y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop; float best = Enumerable.Range(0, 18).Select(k => k * 0.17f).MinBy(h => MathF.Max(Lie(h), Lie(h + turn))); if (MathF.Max(Lie(best), Lie(best + turn)) < 4) { hd = best; break; } (o, y) = was; }
		var s1 = S(hd, 0); net.BuildPlan(Planner.Make(s1, new List<Piece> { Planner.PieceGeom(s1, 0, 280) }, null, ProfileMode.Fixed, 0, true)); var s2 = S(hd + turn, 0.6f); p = Planner.Make(s2, new List<Piece> { Planner.PieceGeom(s2, 0, 280) }, null, ProfileMode.Fixed, 0, true, near: net.NearFor(s2)); Log.Info($"diamond: {p.Ok} {p.Msg}"); if (!p.Ok) return; net.BuildPlan(p);
		if (v == "double")
		{
			while (net.Segs.Count > 0) net.RemoveSeg(net.Segs[0].Id); var G = World.T.G; for (int j = (int)((o.Y - 170) / G.cs); j < (o.Y + 170) / G.cs; j++) for (int i = (int)((o.X - 210) / G.cs); i < (o.X + 210) / G.cs; i++) G.SetH0(i, j, y - TrackGeo.FormationDrop);
			Piece P0(float x, float z, float l) => new() { X0 = o.X + x, Z0 = o.Y + z, H0 = 0, L = l, Y0 = y, Y1 = y }; net.AddPieces(null, new List<Piece> { P0(-200, -30, 400) }); var l1 = net.Segs[^1]; net.BuildParallel(net.PlanParallel(l1, 2, l1, 398, 1, 4.5f, false, false)); var q0 = TrackGeo.Point(l1, 120); var js = new BuildStart { JuncSeg = l1, JuncT = 120, X = q0.x, Z = q0.z, Y = y, H = 0 };
			var c = Planner.Pieces(net, js, 1, 60, ProfileMode.Follow, 0); Log.Info($"double: {c.Ok} {c.Msg}"); var en = net.BuildPlan(c); var br = net.Segs[^1]; var par = net.PlanParallel(br, 100, br, 3, -1, 4.5f, false, false); if (par.OnB == null) par = net.PlanParallel(br, 100, br, 3, 1, 4.5f, false, false); Log.Info($"double: {par.Plan?.Msg}"); if (par.Plan?.Ok == true) net.BuildParallel(par);
			Builder.Close(); ui.CloseSheet(); ui.CloseCard(); await Frames(60); Cam.Goal = null; Cam.Target = new Vector3(o.X - 35, y, o.Y - 26); Cam.Yaw = -0.9f; Cam.Pitch = 0.6f; Cam.Dist = 55; await Frames(40); return;
		}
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
		{
			var (n, T, why) = DoubleLines(3); int hits = 0; T.Crash += _ => hits++; var calls = new Dictionary<int, int>(); var was = new Dictionary<int, bool>(); var stand = new Dictionary<int, float>(); float longest = 0; int both = 0, waits = 0; var X = n.Diamonds.FirstOrDefault();
			if (why == null) for (int i = 0; i < 36000; i++)
				{
					T.Step(0.1); int on = 0; foreach (var t in T.List) { if (t.Pose.Any(p => new Vector2(p.Origin.X - X.X, p.Origin.Z - X.Z).Length() < 12 && n.DiamondsOn(t.Head.Sid).Count >= 0)) on++; if (t.Arrived && !was.GetValueOrDefault(t.Id)) { calls[t.Id] = calls.GetValueOrDefault(t.Id) + 1; } was[t.Id] = t.Arrived; if (t.WaitFor != null && t.V == 0) waits++; stand[t.Id] = t.V == 0 && !t.Arrived ? stand.GetValueOrDefault(t.Id) + 0.1f : 0; longest = MathF.Max(longest, stand[t.Id]); }
				}
			Check(why == null && n.Diamonds.Count == 1 && n.Junctions().Count() == 2 && hits == 0 && calls.Count == 6 && calls.Values.Min() >= 6 && longest < 90, $"diamond: six trains over all ways of a double junction for an hour: {hits} collisions, calls {string.Join(" ", calls.Values)}, longest stand {longest:0} s, waited {waits / 10} s together {why}");
		}
		await System.Threading.Tasks.Task.CompletedTask;
	}
}
