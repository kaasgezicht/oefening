using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// self-test `drive` (plan, RW2f): a train there and back over every pair of pieces of `pairs`, and over a loop, a passing loop, a turning loop and a triangle, all built with the player's tools.
// It may stop only at a station and at the buffers, never leaves the rails, never jolts, and comes over every piece. --drive=a,b[,c] one row, --part=k/n a part of them, --all every example
public partial class Main
{
	/// what a run brought: how far, how fast, the pieces it came over, how often it turned round and which way its head faced
	sealed class Ride { public HashSet<int> Over = new(); public float Top, Slow = 99; public double Way, T; public int Turned, Calls; public bool Backwards; }

	/// one train from `at` until it has turned back `turns` times (or secs have passed): what goes wrong is a fault of L
	static Ride Drive(NetLab L, Vector2 at, int turns, float secs, int coaches = 2)
	{
		var N = L.N; var r = new Ride(); var TR = new Trains(N); var tr = TR.Add(new Vector3(at.X, 0, at.Y), coaches); if (tr == null) { L.Fault("no train can be put on the line", NetLab.At(at.X, at.Y)); return r; }
		float still = 0; int rev = tr.Rev; var last = new Vector3[tr.Pose.Length]; for (int i = 0; i < last.Length; i++) last[i] = tr.Pose[i].Basis.X; string wasAt = ""; bool rolled = false; var h0 = tr.Pose[0].Basis.X; const float dt = 0.1f;
		for (; r.T < secs && r.Turned < turns; r.T += dt)
		{
			TR.Step(dt); L.Driven += MathF.Abs(tr.V) * dt; var p0 = tr.Pose[0].Origin; string here = NetLab.At(p0.X, p0.Z); float v = MathF.Abs(tr.V); r.Way += v * dt; r.Top = Math.Max(r.Top, v); if (tr.Rev != rev) { rev = tr.Rev; r.Turned++; }
			if (tr.Pose[0].Basis.X.Dot(h0) < -0.9f) r.Backwards = true;
			if (tr.Derailed != 0) { L.Fault("a train leaves the rails", here); break; } if (tr.Bump != 0) { L.Fault("a train runs into itself", here); break; }
			bool may = tr.Status.StartsWith("At ") || tr.Status == "Reversing"; if (tr.Status.StartsWith("At ") && !wasAt.StartsWith("At ")) r.Calls++; wasAt = tr.Status;
			still = v < 0.05f && !may ? still + dt : 0; if (still > 6) { L.Fault("a train stands still where nothing is in its way", $"{tr.Status} at {here}"); break; } if (v > 5) rolled = true;
			r.Over.Add(tr.Head.Sid); var tail = TR.Advance(tr.Head, -tr.Length + Trains.Couple).pos; r.Over.Add(tail.Sid);
			// how much each vehicle turns in this step: more than the tightest curve asks at this speed, or the sharpest crest the rules allow (2.5 % in 4 m), is a kink. (A vehicle turns as its two pivots do, 9 m apart)
			for (int i = 0; i < last.Length; i++)
			{
				var x = tr.Pose[i].Basis.X; float yaw = MathF.Abs(Mathf.AngleDifference(MathF.Atan2(last[i].Z, last[i].X), MathF.Atan2(x.Z, x.X))), pitch = MathF.Abs(MathF.Asin(Math.Clamp(x.Y, -1, 1)) - MathF.Asin(Math.Clamp(last[i].Y, -1, 1))); last[i] = x; float ds = v * dt;
				if (yaw > ds / (RailSettings.MinRadius * 0.85f) + 0.004f) L.Fault("a jolt sideways", $"{yaw * 57.3f:0.0} degrees in {ds:0.0} m at {NetLab.At(tr.Pose[i].Origin.X, tr.Pose[i].Origin.Z)}"); if (pitch > ds * 0.025f / 4 + 0.003f) L.Fault("a jolt up or down", $"{pitch * 57.3f:0.00} degrees in {ds:0.0} m at {NetLab.At(tr.Pose[i].Origin.X, tr.Pose[i].Origin.Z)}");
				if (i > 0) { float gap = (tr.Pose[i - 1].Origin - tr.Pose[i].Origin).Length() - (tr.Veh[i - 1].Len + tr.Veh[i].Len) / 2 - Trains.Couple; if (MathF.Abs(gap - (tr.Veh[i - 1].Front - tr.Veh[i - 1].Len / 2) * -1 - (tr.Veh[i].Front - tr.Veh[i].Len / 2)) > 0.6f) L.Fault("a gap between two vehicles", $"{gap:0.0} m at {here}"); }
			}
		}
		if (r.Turned < turns && r.T >= secs) L.Fault("a train does not come back", $"after {secs:0} s, {tr.Status}, {tr.Kmh:0} km/h, {r.Way:0} m"); if (!rolled) L.Fault("a train never gets going", $"{tr.Kmh:0} km/h {tr.Status}"); return r;
	}
	/// there and back, once with every way the points can lie: together over every piece
	static void DriveAll(NetLab L, Vector2 at, bool stops, Vector2? also = null)
	{
		var js = L.N.Nodes.Where(n => L.N.Junction(n.Id) != null).ToList(); var over = new HashSet<int>(); for (int k = 0; k < 1 << js.Count; k++) { for (int i = 0; i < js.Count; i++) js[i].Sw = k >> i & 1; L.N.PointsMoved(); var r = Drive(L, at, 2, 400); over.UnionWith(r.Over); if (also is { } b) over.UnionWith(Drive(L, b, 2, 400).Over); if (stops && k == 0 && r.Calls < 2) L.Fault("a train passes the station", $"{r.Calls} stops there and back"); }
		if (stops) { var st = L.N.Stations; L.N.Stations = new(); DriveAll(L, at, false); L.N.Stations = st; return; }   // (with a station somewhere the points turn to it by themselves: over the other pieces without one)
		var left = L.N.Segs.Where(s => !over.Contains(s.Id) && !L.Crossing.Contains(s.Id)).ToList(); if (left.Count > 0) L.Fault("no train comes here", string.Join(", ", left.Select(s => { var q = TrackGeo.Point(s, s.L / 2); return NetLab.At(q.x, q.z); })));
	}

	async System.Threading.Tasks.Task TestDrive(Action<bool, string> Check)
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; int style = RailSettings.BridgeType; float dwell = Trains.DwellTime; ulong t0 = Time.GetTicksMsec();
		var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704)); var paint = new Paint(W);
		try
		{
			TrackGeo.T = W; RailSettings.SetLimits(100, 0.04f); RailSettings.FollowProfile = true; RailSettings.BridgeType = 0; Trains.DwellTime = 3; if (CrossSpot(new NetLab(W, 11), 300, 150, out float hd) is not { } mid) { Check(false, "drive: no place for the test"); return; }
			var o = new Vector2(mid.X - MathF.Cos(hd) * 230, mid.Y - MathF.Sin(hd) * 230); float y0 = TrackGeo.Ground0(mid.X, mid.Y) + 12; var run = new Bit("run", new[] { (0, 70f, 0f) }); var rows = new List<Bit[]>(); foreach (var a in Bits) foreach (var b in Bits) rows.Add(new[] { run, a, b, run }); int all0 = rows.Count;
			if (A("drive") is { } one) { var n = one.Split(','); rows = new() { new[] { run }.Concat(n.Select(q => Bits.First(b => b.Name == q))).Append(run).ToArray() }; } if (A("part") is { } part) { var n = part.Split('/').Select(int.Parse).ToArray(); rows = rows.Where((_, i) => i % n[1] == n[0]).ToList(); }
			var all = new SortedDictionary<string, List<string>>(); double km = 0; foreach (var b in rows) { var L = Row(W, o, hd, y0, b, paint, l => DriveAll(l, o, b.Any(q => q.Extra == "station"))); km += L.Driven; foreach (var (f, v) in L.Faults) { if (!all.TryGetValue(f, out var l)) all[f] = l = new(); l.Add(v.ex); } }
			foreach (var (f, l) in all) { Log.Info($"drive fault: {l.Count,4} × {f}"); foreach (var x in l.Take(A("all") != null ? 999 : 3)) Log.Info($"drive    {x}"); }
			Check(rows.Count > 0 && all.Count == 0, $"drive: a train there and back over {rows.Count} rows of pieces, {km / 1000:0} km: {all.Values.Sum(l => l.Count)} faults of {all.Count} kinds, {(Time.GetTicksMsec() - t0) / 1000.0:0} s");
			if (A("drive") != null || A("part") is { } pt && !pt.StartsWith("0/")) return;
			DriveShapes(Check, W, paint, mid, hd, y0);
		}
		finally { paint.Back(); TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; RailSettings.BridgeType = style; Trains.DwellTime = dwell; }
	}
	/// --build=sheet --into=<folder> [--part=k/n --preset=green --size=4096]: a picture of every kind of piece with another kind after it, a train on it (tools: put side by side for checks/port-pairs.png)
	async System.Threading.Tasks.Task SheetScene()
	{
		string A(string n) => OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 260, 150, out float hd) is not { } mid) return; World.Money.Cash = 1e9; Builder.Close(); ui.ShowBuild(null); ui.Visible = false; RailSettings.SetLimits(100, 0.04f);
		var paint = new Paint(World.T); var o = new Vector2(mid.X - MathF.Cos(hd) * 170, mid.Y - MathF.Sin(hd) * 170); float y0 = TrackGeo.Ground0(mid.X, mid.Y) + 12; var run = new Bit("run", new[] { (0, 70f, 0f) }); var part = (A("part") ?? "0/1").Split('/').Select(int.Parse).ToArray(); Props.RemoveWhere(new Rect2(mid.X - 420, mid.Y - 420, 840, 840), p => true);
		for (int k = 0; k < Bits.Length; k++)
		{
			if (k % part[1] != part[0]) continue; var a = Bits[k]; var b = Bits[(k + 7) % Bits.Length]; int had = net.UndoCount; var L = Row(World.T, o, hd, y0, new[] { run, a, b, run }, paint, _ => { }, net); World.Trains.List.Clear(); var tr = World.Trains.Add(new Vector3(o.X, 0, o.Y), 3);
			var js = new BuildStart { X = o.X, Z = o.Y, H = hd }; foreach (var (dir, len, _) in run.Parts.Concat(a.Parts)) { var p = Planner.PieceGeom(js, dir, len); var e = TrackGeo.Point(p, p.L); js = new BuildStart { X = e.x, Z = e.z, H = e.h }; }   // where the two kinds meet
			for (int i = 0; i < 4000 && tr != null && new Vector2(tr.Pose[1].Origin.X - js.X, tr.Pose[1].Origin.Z - js.Z).Length() > 4; i++) World.Trains.Step(0.1); World.Ground.Rebuild(new Rect2(mid.X - 420, mid.Y - 420, 840, 840)); var c = new Vector3(js.X, y0, js.Z); Cam.Goal = null; Cam.Target = new Vector3(c.X, y0 + 1, c.Z); Cam.Yaw = -js.H + 0.95f; Cam.Pitch = 0.5f; Cam.Dist = 125; await Frames(24);
			GetViewport().GetTexture().GetImage().SavePng($"{A("into")}/{k:00} {a.Name} + {b.Name}.png"); Log.Info($"sheet {k} {a.Name} + {b.Name} {string.Join(", ", L.Faults.Keys)}"); while (net.UndoCount > had) net.Undo();
		}
	}
	/// --build=lean [--view=side|cab|enter (the train comes into the curve: with --frames=) --preset=green --size=4096]: a train in a curve of 150 m, the track leans with it
	async System.Threading.Tasks.Task LeanScene()
	{
		string view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "front"; var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 260, 150, out float hd) is not { } mid) return; World.Money.Cash = 1e9; Builder.Close(); ui.ShowBuild(null); ui.Visible = false;
		var paint = new Paint(World.T); var o = new Vector2(mid.X - MathF.Cos(hd) * 150, mid.Y - MathF.Sin(hd) * 150); float y0 = TrackGeo.Ground0(mid.X, mid.Y) + 4; var st = new BuildStart { X = o.X, Z = o.Y, Y = y0 + TrackGeo.FormationDrop, H = hd }; var way = new List<Piece>(); var js = st;
		for (int i = 0; i < 6; i++) { var g = new Piece { X0 = js.X, Z0 = js.Z, H0 = js.H, K = i is 0 or 5 ? 0 : 1 / 150f, L = i is 0 or 5 ? 90 : 60 }; way.Add(g); var e = TrackGeo.Point(g, g.L); js = new BuildStart { X = e.x, Z = e.z, H = e.h }; }
		var l = new List<(float, float, float, float)>(); foreach (var g in way) for (float t = 0; t < g.L; t += 6) { var e = TrackGeo.Point(g, t); l.Add((e.x, e.z, y0, -1e9f)); } paint.Along(l); Props.RemoveWhere(new Rect2(mid.X - 420, mid.Y - 420, 840, 840), p => l.Any(q => (q.Item1 - p.X) * (q.Item1 - p.X) + (q.Item2 - p.Z) * (q.Item2 - p.Z) < 400));
		foreach (var g in way) { g.Y0 = g.Y1 = st.Y; } net.BuildPlan(new Plan { Pieces = way, Start = st, Ok = true }); World.Trains.List.Clear(); var tr = World.Trains.Add(new Vector3(o.X, 0, o.Y), 4); var m = view == "enter" ? TrackGeo.Point(way[1], 12) : TrackGeo.Point(way[2], 50); float ahead = view == "enter" ? 45 : 3;
		for (int i = 0; i < 4000 && tr != null && new Vector2(tr.Pose[0].Origin.X - m.x, tr.Pose[0].Origin.Z - m.z).Length() > ahead; i++) World.Trains.Step(0.1); World.Ground.Rebuild(new Rect2(mid.X - 420, mid.Y - 420, 840, 840)); Cam.Goal = null; Cam.Pitch = view == "side" ? 0.25f : 0.1f; Cam.Dist = view == "side" ? 45 : 24; Cam.Target = new Vector3(m.x, st.Y + 1.6f, m.z); Cam.Yaw = -m.h + (view == "side" ? Mathf.Pi * 1.5f + 0.5f : view == "cab" ? Mathf.Pi / 2 : -Mathf.Pi / 2 + Mathf.Pi);
		Log.Info($"lean: {net.LeanAt(net.Segs[2], 50) * 57.3f:0.0} degrees"); await Frames(60);
	}
	/// the shapes a railway is made of, on level ground
	void DriveShapes(Action<bool, string> Check, Terrain W, Paint paint, Vector2 mid, float hd, float y0)
	{
		RailSettings.SetLimits(60, 0.04f); float y = y0 + TrackGeo.FormationDrop; paint.Back(); Vector2 At(float a, float c) => new(mid.X + MathF.Cos(hd) * a - MathF.Sin(hd) * c, mid.Y + MathF.Sin(hd) * a + MathF.Cos(hd) * c); var flat = new List<(float, float, float, float)>(); for (float a = -300; a <= 300; a += 40) for (float c = -200; c <= 200; c += 40) { var q = At(a, c); flat.Add((q.X, q.Y, y0, -1e9f)); } paint.Along(flat);
		string Bad(NetLab L) => string.Join("", L.Faults.Select(f => $"; {f.Value.n} x {f.Key} ({f.Value.ex.Split('|')[0]})")); Route.End On(NetLab L, float a, float c) { var p = At(a, c); var q = L.N.NearestOnTrack(p.X, p.Y, 20).Value; q.t = TrackNet.JoinAt(q.seg, q.t) ?? q.t; var e = TrackGeo.Point(q.seg, q.t); return new Route.End { JuncSeg = q.seg, JuncT = q.t, X = e.x, Z = e.z, Y = TrackGeo.Y(q.seg, q.t), H = e.h }; }
		Route.End End(NetLab L, float a, float c) { var p = At(a, c); var n = L.N.FreeEnds().OrderBy(q => new Vector2(q.X - p.X, q.Z - p.Y).Length()).First(); return new Route.End { Node = n, X = n.X, Z = n.Z, Y = n.Y, H = n.H }; }
		bool Way(NetLab L, Route.End a, Route.End b) { var res = Route.Plan(a, b, Route.Prefer.Scenic, () => false, L.N.NearFor(a, b)); if (res == null) { L.Fault("no route", L.Where); return false; } var p = Planner.FromRoute(L.N, res, a, b, Route.Prefer.Scenic); if (!p.Ok) { L.Fault("refused: " + p.Msg, L.Where); return false; } L.N.BuildPlan(p); return true; }
		// track and trains lean into a curve, gradually, whichever way the pieces lie and the train runs; flat in switches and beside platforms
		{
			var L = new NetLab(W, 1) { Where = "leaning" }; var N = L.N; var st = new BuildStart { X = At(-230, 0).X, Z = At(-230, 0).Y, Y = y, H = hd }; foreach (var (dir, len) in new[] { (0, 90f), (1, 60f), (1, 60f), (0, 40f), (-1, 60f), (-1, 60f), (0, 60f) }) { var p = Planner.Pieces(N, st, dir, len, ProfileMode.Fixed, 0); if (!p.Ok) { L.Fault("refused: " + p.Msg, L.Where); break; } st = BuildStart.Of(N.BuildPlan(p)); }
			for (int i = 1; i < N.Segs.Count; i += 2) { var q = N.Segs[i]; var e = TrackGeo.Point(q, q.L); N.Segs[i] = new Seg { Id = q.Id, A = q.B, B = q.A, X0 = e.x, Z0 = e.z, H0 = TrackGeo.WrapPi(e.h + Mathf.Pi), K = -q.K, L = q.L, Y0 = q.Y1, Y1 = q.Y0, Spans = q.Spans }; } N.RaiseChanged();   // (every second piece laid the other way round)
			float most = 0, rate = 0, joint = 0, mid2 = 0; foreach (var s in N.Segs) { for (float t = 1; t <= s.L; t++) { float v = N.LeanAt(s, t); most = Math.Max(most, MathF.Abs(v)); rate = Math.Max(rate, MathF.Abs(v - N.LeanAt(s, t - 1))); } if (s.K != 0) mid2 = Math.Max(mid2, MathF.Abs(N.LeanAt(s, s.L / 2) - Math.Clamp(s.K * 150, -1, 1) * TrackNet.LeanMost)); foreach (var o in N.Segs) if (o != s) foreach (bool x in new[] { false, true }) foreach (bool z in new[] { false, true }) if ((x ? s.B : s.A) == (z ? o.B : o.A)) joint = Math.Max(joint, MathF.Abs(N.LeanAt(s, x ? s.L : 0) - N.LeanAt(o, z ? o.L : 0) * (x == z ? -1 : 1))); }
			var TR = new Trains(N); var tr = TR.Add(new Vector3(At(-200, 0).X, 0, At(-200, 0).Y), 3); float off = 0, tilt = 0; bool inward = true; int turned = 0, rev = tr?.Rev ?? 0; for (int i = 0; i < 4000 && turned < 2 && tr != null; i++)
			{
				TR.Step(0.1); if (tr.Rev != rev) { rev = tr.Rev; turned++; } foreach (var x in tr.Pose) foreach (float side in new[] { -TrackNet.RailHalf, TrackNet.RailHalf }) foreach (float along in new[] { 0f, tr.Veh[0].Pf })
						{
							var w = x * new Vector3(along, 0, side); if (N.NearestOnTrack(w.X, w.Z, 3) is not { } on) continue; var e = TrackGeo.Point(on.seg, on.t); float la = -(w.X - e.x) * MathF.Sin(e.h) + (w.Z - e.z) * MathF.Cos(e.h), v = N.LeanAt(on.seg, on.t); if (along == 0) { off = Math.Max(off, MathF.Abs(w.Y - TrackGeo.Y(on.seg, on.t) - TrackNet.LeanUp(v, MathF.Sign(la) * TrackNet.RailHalf))); tilt = Math.Max(tilt, MathF.Asin(MathF.Abs(x.Basis.Z.Y))); }
							if (MathF.Abs(on.seg.K) > 1e-4f && MathF.Abs(v) > 0.03f && (x.Basis.Y.X * -MathF.Sin(e.h) + x.Basis.Y.Z * MathF.Cos(e.h)) * on.seg.K <= 0) inward = false;
						}
			}
			// a switch in the curve, and a platform beside it
			var c1 = N.Segs[2]; var at = TrackGeo.Point(c1, c1.L / 2); int id = c1.Id; float was = MathF.Abs(N.LeanAt(c1, c1.L / 2)); var side2 = Planner.Pieces(N, new BuildStart { JuncSeg = c1, JuncT = c1.L / 2, X = at.x, Z = at.z, Y = y, H = at.h }, 0, 60, ProfileMode.Fixed, 0); if (side2.Ok) N.BuildPlan(side2); float sw = 0; foreach (var s in N.Segs) for (float t = 0; t <= s.L; t++) { var e = TrackGeo.Point(s, t); if (new Vector2(e.x - at.x, e.z - at.z).Length() < 27) sw = Math.Max(sw, MathF.Abs(N.LeanAt(s, t))); } if (side2.Ok) N.Undo();
			var g = new Station { Len = 44, Seg = N.Segs[4].Id, T = N.Segs[4].L - 2 }; N.Stations.Add(g); N.RaiseChanged(); float pl = 0; foreach (var s in N.Segs) for (float t = 0; t <= s.L; t++) { var e = TrackGeo.Point(s, t); var p = TrackGeo.Point(N.Segs[4], g.T); if (new Vector2(e.x - p.x, e.z - p.z).Length() < 22) pl = Math.Max(pl, MathF.Abs(N.LeanAt(s, t))); }
			Check(L.Faults.Count == 0 && N.Segs.Count == 7 && most > 0.05f && most <= TrackNet.LeanMost + 1e-4f && mid2 < 0.002f && rate < 1.05f * 2 * TrackNet.LeanMost / TrackNet.LeanOver && joint < 0.001f && turned == 2 && off < 0.03f && MathF.Abs(tilt - most) < 0.005f && inward && side2.Ok && was > 0.05f && sw < 0.002f && pl < 0.002f, $"drive: track and train lean into a curve, up to {most * 57.3f:0.0} degrees ({tilt * 57.3f:0.0} the train), {rate * 57.3f:0.00} a metre at most, {joint * 57.3f:0.000} at a joint; wheels at most {off * 100:0.0} cm off the rails; {sw * 57.3f:0.00} in a switch, {pl * 57.3f:0.00} at a platform{(inward ? "" : ", but outward somewhere")}{Bad(L)}");
		}
		// a loop of tight curves: the last piece joins the first by itself. Three times round without a stop
		{
			var L = new NetLab(W, 1) { Where = "loop" }; var c = At(0, -60); var st = new BuildStart { X = c.X, Z = c.Y, H = hd, Y = y }; int n = 0; bool shut = false; while (n < 24 && !shut) { var p = Planner.Pieces(L.N, st, n % 9 == 0 ? 0 : 2, 60, ProfileMode.Fixed, 0); if (!p.Ok) { L.Fault("refused: " + p.Msg, L.Where); break; } shut = p.Snap != null; st = BuildStart.Of(L.N.BuildPlan(p)); n++; }
			L.All(); var r = Drive(L, c, 1, 160); float len = L.N.Segs.Sum(s => s.L); L.Faults.Remove("a train does not come back"); Saved(L); Check(shut && !L.N.FreeEnds().Any() && L.Faults.Count == 0 && r.Turned == 0 && r.Way > 2.5 * len && r.Over.Count == L.N.Segs.Count, $"drive: a loop of {n} pieces closes by itself ({len:0} m), a train goes round {r.Way / len:0.0} times without a stop{Bad(L)}");
		}
		// a passing loop: a second track joined at both ends
		{
			var L = new NetLab(W, 1) { Where = "passing loop" }; LevelLine(L.N, At(-240, 0), hd, y, 160, 160, 160); var a = On(L, -120, 0); var b = On(L, 120, 0); var p = L.N.PlanParallel(a.JuncSeg, a.JuncT, b.JuncSeg, b.JuncT, 1, 4.5f, true, true); if (p.Bad != null) L.Fault("refused: " + p.Bad, L.Where); else L.N.BuildParallel(p); int j = L.N.Nodes.Count(q => L.N.Junction(q.Id) != null); L.All(); DriveAll(L, At(-240, 0), false); Saved(L);
			Check(j == 2 && L.Faults.Count == 0, $"drive: a passing loop ({j} junctions): a train comes there and back over both tracks{Bad(L)}");
		}
		// a route onto a line may join it either way round, and takes the shorter one: against a search that must arrive the one way, and one that must arrive the other
		{
			var L = new NetLab(W, 1); LevelLine(L.N, At(-280, 0), hd, y, 200, 160, 200); string text = "", wrong = ""; int back = 0, n = 0;
			foreach (float turn in new[] { 0f, 1.2f, 2.4f, 3.5f, 4.7f }) foreach (float along in new[] { -60f, 60 })
				{
					var p = At(along, 170); var a = new Route.End { Node = new TNode { Id = -7, X = p.X, Z = p.Y, Y = y, H = TrackGeo.WrapPi(hd + turn) }, X = p.X, Z = p.Y, Y = y, H = TrackGeo.WrapPi(hd + turn) }; var j = On(L, 0, 0);
					float Len(Route.End b) => Route.Plan(a, b, Route.Prefer.Scenic, () => false)?.Pieces.Sum(q => q.L) ?? 1e9f; Route.End Via(float h) => new() { Node = new TNode { Id = -8, X = j.X, Z = j.Z, Y = j.Y, H = h }, X = j.X, Z = j.Z, Y = j.Y, H = h };
					float free = Len(j), on = Len(Via(TrackGeo.WrapPi(j.H + Mathf.Pi))), against = Len(Via(j.H)), least = Math.Min(on, against); n++; if (against < on) back++; text += $" {free:0}/{least:0}"; if (free > least * 1.1f + 5) wrong += $" from {along:0} m turned {turn}: {free:0} m, not {least:0}";
				}
			Check(wrong == "" && back >= 3 && n - back >= 3, $"drive: joining a line, {n} ways, {back} of them shortest against its direction: found/least{text}{wrong}");
		}
		// a turning loop: the end of the line comes round to the line itself; the train comes back nose first
		{
			var L = new NetLab(W, 1) { Where = "turning loop" }; LevelLine(L.N, At(-280, 0), hd, y, 160, 160); bool built = Way(L, End(L, 40, 0), new Route.End { X = At(110, 110).X, Z = At(110, 110).Y, Y = y }) && Way(L, End(L, 110, 110), On(L, -120, 0)); L.All(); int j = L.N.Nodes.Count(q => L.N.Junction(q.Id) != null); var r = Drive(L, At(-280, 0), 1, 300); Saved(L);
			Check(built && j == 1 && !L.N.FreeEnds().Skip(1).Any() && L.Faults.Count == 0 && r.Backwards && r.Way > 500, $"drive: a turning loop ({j} junction): the train comes back nose first ({r.Backwards}) after {r.Way:0} m{Bad(L)}");
		}
		// a triangle: a line, and one that comes to it from aside with a curve to either side
		{
			var L = new NetLab(W, 1) { Where = "triangle" }; LevelLine(L.N, At(-280, -60), hd, y, 190, 190, 190); LevelLine(L.N, At(0, 190), hd - MathF.PI / 2, y, 100); bool one = Way(L, End(L, 0, 90), On(L, -140, -60)), two = one && Way(L, On(L, 0, 120), On(L, 140, -60)); L.All(); int j = L.N.Nodes.Count(q => L.N.Junction(q.Id) != null); DriveAll(L, At(0, 190), false, At(-280, -60)); Saved(L);
			Check(two && j == 3 && L.Faults.Count == 0, $"drive: a triangle ({j} junctions): trains come over all three sides{Bad(L)}");
		}
	}
}
