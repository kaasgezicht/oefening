using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// self-test `joints` (plan, RW2c): bridges and tunnels run on over the joints of a line built piece by piece, and its slopes have no sharp crests or jumps. On ground shaped
// for the test, so that every case is there for certain
public partial class Main
{
	/// gives the land along a line its own shape: rise(u) metres over y at u metres along it, w metres to both sides, then slowly back to what it was
	static void Sculpt(Terrain T, Vector2 o, float hd, float u0, float u1, float w, float y, Func<float, float> rise, float soft = 1)
	{
		var G = T.G; float cs = G.cs, c = MathF.Cos(hd), s = MathF.Sin(hd), R = Math.Max(MathF.Abs(u0), MathF.Abs(u1)) + w + soft + cs; for (int j = G.Cell(o.Y - R); j <= G.Cell(o.Y + R); j++) for (int i = G.Cell(o.X - R); i <= G.Cell(o.X + R); i++)
			{
				float dx = (i + 0.5f) * cs - o.X, dz = (j + 0.5f) * cs - o.Y, u = dx * c + dz * s, v = -dx * s + dz * c, a = Math.Max(MathF.Abs(v) - w, Math.Max(u0 - u, u - u1)); if (a > soft) continue; float k = 1 - Math.Clamp(a / soft, 0, 1); k = k * k * (3 - 2 * k); float h = G.H0(i, j); G.SetH0(i, j, h + (y + rise(Math.Clamp(u, u0, u1)) - h) * k);
			}
	}
	/// a line of level pieces of these lengths from u = 0, built one by one as the Pieces tool does
	static List<Plan> LevelLine(TrackNet net, Vector2 o, float hd, float y, params float[] len)
	{
		var l = new List<Plan>(); var st = new BuildStart { X = o.X, Z = o.Y, Y = y, H = hd }; foreach (float L in len) { var p = Planner.Pieces(net, st, 0, L, ProfileMode.Fixed, 0); l.Add(p); if (!p.Ok) return l; st = BuildStart.Of(net.BuildPlan(p)); } return l;
	}
	/// --build=joints [--view=hill --style=0..5]: a line over a valley with a spur in it and through a hill, built in short pieces
	async System.Threading.Tasks.Task JointsScene()
	{
		var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 200, 120, out float hd) is not { } o) return; World.Money.Cash = 1e8; if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--style=")) is { } sty) RailSettings.BridgeType = int.Parse(sty[8..]);
		var a = new Vector2(o.X - MathF.Cos(hd) * 170, o.Y - MathF.Sin(hd) * 170); float y = TrackGeo.Ground0(o.X, o.Y) + 15; static float Bump(float u, float at, float w) { float k = Math.Clamp(1 - MathF.Abs(u - at) / w, 0, 1); return k * k * (3 - 2 * k); } bool hill = OS.GetCmdlineUserArgs().Contains("--view=hill");
		Sculpt(World.T, a, hd, -60, 340, 70, y, u => -13 * Bump(u, 55, 34) - 13 * Bump(u, 118, 34) + 26 * Bump(u, 240, 42), 60);
		var ps = LevelLine(net, a, hd, y + TrackGeo.FormationDrop, 30, 27, 30, 27, 30, 32, 30, 34, 30, 40, 30); Log.Info("joints: " + string.Join(" | ", ps.Select(p => p.Msg)));
		float at = hill ? 215 : 90; Builder.Close(); ui.ShowBuild(null); await Frames(20); Cam.Goal = null; Cam.Target = new Vector3(a.X + MathF.Cos(hd) * at, y + (hill ? 4 : -3), a.Y + MathF.Sin(hd) * at); Cam.Yaw = -hd + (hill ? 2.6f : -0.35f); Cam.Pitch = hill ? 0.3f : 0.36f; Cam.Dist = hill ? 110 : 74; await Frames(20);
	}

	async System.Threading.Tasks.Task TestJoints(Action<bool, string> Check)
	{
		var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; int style = RailSettings.BridgeType; var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704));
		try
		{
			TrackGeo.T = W; RailSettings.SetLimits(150, 0.04f); RailSettings.FollowProfile = true; RailSettings.BridgeType = 0; var L = new NetLab(W, 11); if (CrossSpot(L, 260, 150, out float hd) is not { } mid) { Check(false, "joints: no place for the test"); return; }
			var o = new Vector2(mid.X - MathF.Cos(hd) * 230, mid.Y - MathF.Sin(hd) * 230); float g = TrackGeo.Ground0(mid.X, mid.Y), y = g + TrackGeo.FormationDrop; static bool In(float u, float a, float b) => u > a && u < b; var net = L.N;
			// a valley of 90 m with a spur of 8 m in it (31 … 121), a hill of 30 m (200 … 230), a steep one of 18 m (291 … 309), a low one of 16 m (350 … 366)
			Sculpt(W, o, hd, -30, 460, 30, g, u => In(u, 70, 82) ? -1 : In(u, 31, 121) ? -9 : In(u, 200, 230) ? 14 : In(u, 291, 309) ? 14 : In(u, 350, 366) ? 9.4f : 0);
			string Line() { var c = L.Chains().Single(); if (TrackGeo.Point(c[0].s, c[0].t) is var q && new Vector2(q.x - o.X, q.z - o.Y).Length() > 100) c.Reverse(); return string.Join(" ", NetLab.Runs(c).Select(r => $"{r.C}{r.L:0}")); } int Many(char t) => NetLab.Runs(L.Chains().Single()).Count(r => r.C == t);
			double Value() => net.Segs.Sum(Money.SegCost);
			// ---- the bridge: the second piece starts on the spur, where the first one ended on the ground
			var a = LevelLine(net, o, hd, y, 77); var old = net.Segs[^1]; string one = Line(); double v0 = Value(); string was = L.Print(); var next = Planner.Pieces(net, BuildStart.Of(net.FreeEnds().OrderBy(n => new Vector2(n.X - o.X, n.Z - o.Y).Length()).Last()), 0, 59, ProfileMode.Fixed, 0); double price = Money.PlanCost(next); net.BuildPlan(next); double paid = Value() - v0; string two = Line(); var mended = net.SegById(old.Id); int brs = Many('b');
			bool drawn = TrackView.Hash(old) != TrackView.Hash(mended); net.Undo(); bool back = L.Print() == was; net.BuildPlan(next);
			Check(brs == 1 && !ReferenceEquals(old, mended) && drawn && back && Math.Abs(price - paid) < 1, $"joints: a bridge over a valley with a spur, in two pieces: {one} becomes {two}, one bridge; the price shown € {price:0}, paid € {paid:0}; the first piece is drawn anew {drawn}, and undone it is as it was {back}");
			// ---- tunnels: a joint in every hill
			bool all = true; foreach (float len in new[] { 79f, 85, 58, 40 }) { var p = Planner.Pieces(net, BuildStart.Of(net.FreeEnds().OrderBy(n => new Vector2(n.X - o.X, n.Z - o.Y).Length()).Last()), 0, len, ProfileMode.Fixed, 0); all &= p.Ok; net.BuildPlan(p); }
			var tun = NetLab.Runs(L.Chains().Single()).Where(r => r.C == 't').ToList(); L.Structures(); Check(all && tun.Count == 2 && tun.All(t => t.L >= TrackGeo.LeastTunnel - 1) && L.Faults.Count == 0, $"joints: three hills with a joint in each: {Line()}: two tunnels, none shorter than a coach, the low hill is dug through ({string.Join(", ", L.Faults.Keys)})");
			while (net.UndoCount > 0) net.Undo();
			// ---- slopes: up and down in short pieces, and on into the ground's own heights
			Sculpt(W, o, hd, -30, 460, 30, g, u => 5 * MathF.Sin(u / 14)); var st = new BuildStart { X = o.X, Z = o.Y, Y = y + 7, H = hd }; L.Faults.Clear(); float m = RailSettings.MaxGrade; TNode e = null; var ends = new List<string>();
			foreach (var (len, mode, gr) in new[] { (10f, ProfileMode.Fixed, m), (10, ProfileMode.Fixed, -m), (20, ProfileMode.Fixed, m), (40, ProfileMode.Fixed, -m), (30, ProfileMode.Fixed, m), (30, ProfileMode.Follow, 0), (12, ProfileMode.Follow, 0), (80, ProfileMode.Follow, 0), (40, ProfileMode.EvenToGround, 0), (30, ProfileMode.Fixed, 0f) }) { var p = Planner.Pieces(net, st, 0, len, mode, gr); if (!p.Ok) L.Fault("refused", p.Msg); e = net.BuildPlan(p); st = BuildStart.Of(e); if (mode == ProfileMode.Fixed && len >= 20) ends.Add($"{e.G * 100:0.0}"); if (len >= 40 && mode == ProfileMode.Fixed && MathF.Abs(e.G - gr) > 0.001f) L.Fault("the slope asked for is not reached", $"{e.G}"); }
			L.Joins(); L.Limits(); Check(L.Faults.Count == 0, $"joints: ten pieces up, down, along the ground, even: no sharp crest, no jump, nothing too steep; the slopes end at {string.Join(", ", ends)} % ({string.Join(", ", L.Faults.Select(q => q.Key + ": " + q.Value.ex))})");
			while (net.UndoCount > 0) net.Undo();
			// ---- a branch stays level with the line it leaves until the two have parted, though the ground beside it is high; and a line raised at its end keeps the limit
			Sculpt(W, o, hd, -30, 460, 30, g, _ => 0); LevelLine(net, o, hd, y + 5, 150); var main = net.Segs[^1]; var q0 = TrackGeo.Point(main, 20); var js = new BuildStart { JuncSeg = main, JuncT = 20, X = q0.x, Z = q0.z, Y = TrackGeo.Y(main, 20), H = q0.h }; var br = Planner.Pieces(net, js, 1, 40, ProfileMode.Follow, 0); float off = 0, down = 0;
			foreach (var p in br.Pieces) for (float t = 0; t <= p.L; t += 1) { var q = TrackGeo.Point(p, t); var (u, d) = TrackGeo.Nearest(main, q.x, q.z); float dy = MathF.Abs(TrackGeo.Y(p, t) - TrackGeo.Y(main, Math.Clamp(u, 0, main.L))); if (d < 4.2f) off = Math.Max(off, dy); down = Math.Max(down, dy); }
			while (net.UndoCount > 0) net.Undo(); L.Faults.Clear(); var up = new BuildStart { X = o.X, Z = o.Y, Y = y, H = hd }; foreach (float len in new[] { 90f, 37, 61, 90 }) up = BuildStart.Of(net.BuildPlan(Planner.Pieces(net, up, 0, len, ProfileMode.Fixed, m * 0.9f))); var lift = net.PlanLift(net.FreeEnds().Last(), 3); if (lift.Ok) net.ApplyLift(lift); L.Joins(); L.Limits();
			Check(br.Ok && off < 0.35f && down > 1 && lift.Ok && L.Faults.Count == 0, $"joints: a branch from a high line is at most {off:0.00} m off its height until the two have parted, then comes down ({down:0.0} m so far); a climbing line raised by 3 m keeps the limit ({lift.Msg}; {string.Join(", ", L.Faults.Select(q => q.Key + ": " + q.Value.ex))})");
			while (net.UndoCount > 0) net.Undo();
			// ---- a line that climbs round and over itself: its end cannot be lowered onto its own rails
			RailSettings.SetLimits(50, 0.04f); LevelLine(net, o, hd, y + 5, 90, 90); var e2 = BuildStart.Of(net.FreeEnds().Last()); var arc = new Piece { X0 = e2.X, Z0 = e2.Z, H0 = e2.H, K = 1 / 50f, L = 50 * Mathf.Pi * 1.5f }; var ae = TrackGeo.Point(arc, arc.L); var over = Planner.Make(e2, new() { arc, new() { X0 = ae.x, Z0 = ae.z, H0 = ae.h, L = 90 } }, null, ProfileMode.Fixed, 0.026f, true, near: net.NearFor(e2)); if (over.Ok) net.BuildPlan(over);
			float Self() { float r = 1e9f; var top = net.Segs[^1]; foreach (var s in net.Segs.Take(2)) for (float t = 0; t <= top.L; t += 1) { var q = TrackGeo.Point(top, t); var (u, d) = TrackGeo.Nearest(s, q.x, q.z); if (d < 2 && u >= 0 && u <= s.L) r = Math.Min(r, TrackGeo.Y(top, t) - TrackGeo.Y(s, u)); } return r; }
			float room = Self(); var le = net.FreeEnds().Last(); var sink = net.PlanLift(le, -4); var small = net.PlanLift(le, -0.5f); if (small.Ok) net.ApplyLift(small);
			Check(over.Ok && room is > 6 and < 9 && !sink.Ok && sink.Msg.Contains("of room") && small.Ok && Self() >= 5.5f, $"joints: a line that climbs round over itself with {room:0.0} m of room: its end 4 m lower is refused ({sink.Msg}), 0.5 m lower leaves {Self():0.0} m ({small.Msg}; {over.Msg})");
			while (net.UndoCount > 0) net.Undo(); RailSettings.SetLimits(150, 0.04f);
			// ---- a stretch of bridge of one or two metres (a joint just past its end) can be drawn, in every style
			double sum = 0; int made = 0; foreach (float len in new[] { 0.6f, 1.5f, 2.1f, 5 }) for (int k = 0; k < 6; k++) { var s = new Seg { Id = 900, A = -1, B = -2, X0 = o.X, Z0 = o.Y, H0 = hd, L = 40, Y0 = y + 9, Y1 = y + 9, Spans = new() { new Span { T0 = 0, T1 = len, Type = 'b', Style = k } } }; double c = TrackView.StructCorners(s, net); if (double.IsFinite(c) && c != 0) made++; sum += c; }
			Check(made == 24, $"joints: bridge ends of 0.6 to 5 m drawn in {made} of 24 cases");
		}
		finally { TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; RailSettings.BridgeType = style; }
	}
}
