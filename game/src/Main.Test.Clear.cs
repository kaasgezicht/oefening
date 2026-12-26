using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// self-test `clear` (plan, RW2b): a new line keeps clear of other track, of itself and of the water; a route joins the line it is aimed at; undo gives the money back
public partial class Main
{
	/// a place for a line of 2 × l m, and dry ground w m off on both sides (this far from other track)
	Vector2? CrossSpot(NetLab land, float l, float w, out float hd)
	{
		var T = land.T; hd = 0; bool Under(float x, float z) { var (ws, wp) = TrackGeo.Water0(x, z); return wp > 0 && ws > TrackGeo.Ground0(x, z) - 0.5f; } int far = 0;
		foreach (float tol in new[] { 28f, 45, 65, 90, 130 }) for (int i = 0; i < 4000; i++)   // (as level as this world has it)
		{
			var p = land.Land(null, 0, 0.2f); if (p == null) continue; float h = land.R.Next(12) * Mathf.Pi / 6; bool ok = true;
			for (float a = -l; a <= l && ok; a += 30) for (float c = -w; c <= w && ok; c += w / 6) { float x = p.Value.X + MathF.Cos(h) * a - MathF.Sin(h) * c, z = p.Value.Y + MathF.Sin(h) * a + MathF.Cos(h) * c; ok = x > 60 && z > 60 && x < T.W - 60 && z < T.W - 60 && !((MathF.Abs(c) < 30 || MathF.Abs(c) > w * 0.9f) && Under(x, z)) && MathF.Abs(TrackGeo.Ground0(x, z) - TrackGeo.Ground0(p.Value.X, p.Value.Y)) < tol && land.N.NearestOnTrack(x, z, 40) == null; }
			if (ok) { hd = h; return p; } far++;
		}
		Log.Info($"crossing: no place in {far} tries");
		return null;
	}
	/// --build=crossing [--view=top --style=0..5 --preset=green --size=4096]: a line, a route over it and one that joins it
	async System.Threading.Tasks.Task CrossingScene()
	{
		var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 160, 240, out float hd) is not { } o) return; Vector2 At(float a, float c) => new(o.X + MathF.Cos(hd) * a - MathF.Sin(hd) * c, o.Y + MathF.Sin(hd) * a + MathF.Cos(hd) * c);
		Route.End E(float a, float c) { var p = At(a, c); return new Route.End { X = p.X, Z = p.Y, Y = TrackGeo.Ground0(p.X, p.Y) + TrackGeo.FormationDrop }; } World.Money.Cash = 1e8; var s = E(-160, 0); if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--style=")) is { } sty) RailSettings.BridgeType = int.Parse(sty[8..]);
		net.BuildPlan(Planner.Draw(net, new BuildStart { X = s.X, Z = s.Z, Y = s.Y, H = hd }, new List<Vector2> { At(-160, 0), At(-100, 0), At(100, 0), At(160, 0) }, null, ProfileMode.Follow));
		void Way(Route.End a, Route.End e) { var res = Route.Plan(a, e, Route.Prefer.Scenic, () => false, net.NearFor(a, e)); if (res == null) { Log.Info("crossing: no route"); return; } var p = Planner.FromRoute(net, res, a, e, Route.Prefer.Scenic); Log.Info($"crossing: {p.Ok} {p.Msg}"); if (p.Ok) net.BuildPlan(p); }
		Way(E(-30, -235), E(40, 235)); var j = net.NearestOnTrack(At(120, 0).X, At(120, 0).Y, 20).Value; var q = TrackGeo.Point(j.seg, j.t); Way(E(-90, 230), new Route.End { JuncSeg = j.seg, JuncT = j.t, X = q.x, Z = q.z, Y = TrackGeo.Y(j.seg, j.t), H = q.h });
		Builder.Close(); ui.ShowBuild(null); await Frames(20); bool top = OS.GetCmdlineUserArgs().Contains("--view=top"); Cam.Goal = null; Cam.Target = new Vector3(o.X, TrackGeo.Ground0(o.X, o.Y) + 4, o.Y); Cam.Yaw = -hd + 0.7f; Cam.Pitch = top ? 0.9f : 0.22f; Cam.Dist = top ? 480 : 95; await Frames(20);
	}

	async System.Threading.Tasks.Task TestClear(Action<bool, string> Check)
	{
		var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; RailSettings.SetLimits(150, 0.04f); RailSettings.FollowProfile = true; Vector2 o = default; float hd = 0;
		static float G(float x, float z) => TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop; Vector2 At(float a, float c) => new(o.X + MathF.Cos(hd) * a - MathF.Sin(hd) * c, o.Y + MathF.Sin(hd) * a + MathF.Cos(hd) * c);
		BuildStart From(float a, float c, float h) { var p = At(a, c); return new BuildStart { X = p.X, Z = p.Y, Y = G(p.X, p.Y), H = h }; } Route.End E(float a, float c) { var p = At(a, c); return new Route.End { X = p.X, Z = p.Y, Y = G(p.X, p.Y) }; }
		var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704));
		// ---- every tool over a line, in the lake land: with room, or refused with the reason
		try
		{
			TrackGeo.T = W; var land = new NetLab(W, 11); var net = land.N; if (CrossSpot(land, 200, 300, out hd) is not { } p0) { Check(false, "clear: no place for the test in the lake land"); return; } o = p0;
			var one = Planner.Draw(net, From(-200, 0, hd), new List<Vector2> { At(-200, 0), At(-100, 0), At(100, 0), At(200, 0) }, null, ProfileMode.Follow); if (one.Ok) net.BuildPlan(one);
			float Room(List<Piece> ps) { float least = 1e9f; foreach (var p in ps) for (float t = 0; t <= p.L; t += 1) { var q = TrackGeo.Point(p, t); foreach (var s in net.Segs) { var (u, d) = TrackGeo.Nearest(s, q.x, q.z); if (d < 4 && u >= 0 && u <= s.L) least = Math.Min(least, MathF.Abs(TrackGeo.Y(s, u) - TrackGeo.Y(p, t))); } } return least; }
			float up = hd + Mathf.Pi / 2; var f0 = From(0, -60, up); { var on = net.NearestOnTrack(o.X, o.Y, 20).Value; f0.Y = TrackGeo.Y(on.seg, on.t) + 2.5f; } var flat = Planner.Make(f0, new List<Piece> { new() { X0 = f0.X, Z0 = f0.Z, H0 = up, L = 120 } }, null, ProfileMode.Fixed, 0, true, near: net.NearFor(f0));
			bool said = !flat.Ok && flat.Msg.Contains("Other track is in the way") && flat.Msg.Contains("Up pieces");
			var drawn = Planner.Draw(net, From(0, -290, up), new List<Vector2> { At(0, -290), At(0, 0), At(0, 290) }, null, ProfileMode.Follow); float rd = drawn.Ok ? Room(drawn.Pieces) : 0;
			Check(one.Ok && said && drawn.Ok && rd >= TrackNet.HeadRoom - 0.1f && rd < 20, $"clear: a flat piece 2.5 m above another line is refused ({flat.Msg}); a drawn one goes over or under it with {rd:0.0} m of room ({drawn.Msg})");
			string ways = ""; bool all = true; foreach (Route.Prefer pr in Enum.GetValues<Route.Prefer>()) { var ea = E(-30, -290); var eb = E(40, 290); var res = Route.Plan(ea, eb, pr, () => false, net.NearFor(ea, eb)); var p = res == null ? null : Planner.FromRoute(net, res, ea, eb, pr); float r = p?.Ok == true ? Room(p.Pieces) : 0; all &= r >= TrackNet.HeadRoom - 0.1f && r < 60; ways += $" {pr} {r:0.0} m{(r > 0 ? "" : " (" + (p?.Msg ?? "no way") + ")")}"; }
			Check(all, $"clear: a route over another line leaves room for a train:{ways}");
			// a line through itself, a line through water
			var loop = new List<Vector2>(); for (int i = 0; i <= 60; i++) { float a = i / 60f * Mathf.Tau * 1.3f; loop.Add(At(MathF.Sin(a) * 90, 200 - MathF.Cos(a) * 90)); } RailSettings.SetLimits(60, 0.01f); var self = Planner.Draw(net, From(0, 110, hd), loop, null, ProfileMode.Follow); RailSettings.SetLimits(150, 0.04f);
			Plan sea = null; for (int i = 0; i < 6000 && sea?.Ok != false; i++) { var p = land.Land(null, 0, 0.1f); if (p == null) continue; var st = land.Free(p.Value); float x = p.Value.X + MathF.Cos(st.H) * 90, z = p.Value.Y + MathF.Sin(st.H) * 90; var w = TrackGeo.Water0(x, z); if (w.presence <= 0 || w.surface < TrackGeo.Ground0(x, z) + 1 || w.surface < st.Y - 2.5f) continue; sea = Planner.Make(st, new List<Piece> { new() { X0 = st.X, Z0 = st.Z, H0 = st.H, L = 120 } }, null, ProfileMode.Fixed, -0.03f, true); }
			Check(!self.Ok && self.Msg.Contains("through itself") && sea?.Ok == false && sea.Msg.Contains("through the water"), $"clear: refused with the reason: a line through itself ({self.Msg}), one through the water ({sea?.Msg})");
			// a cutting on dry land with its bed below the sea would fill up: refused when it is dug by hand, lifted when the heights follow the ground
			{
				var lab = TrackGeo.T; TrackGeo.T = World.T; float lvl = World.T.Sea ?? 0; int tried = 0, dug = 0, lifted = 0, under = 0; string msg = ""; var W0 = World.T; for (float z0 = 100; z0 < W0.W - 100 && tried < 12; z0 += 24) for (float x0 = 100; x0 < W0.W - 100 && tried < 12; x0 += 24)
				{
					float g0 = TrackGeo.Ground0(x0, z0); if (g0 < lvl + 0.8f || g0 > lvl + 3) continue; var st = new BuildStart { X = x0, Z = z0, H = (x0 + z0) % 7 }; bool low = true; for (float a = 0; a <= 40 && low; a += 4) { float x = x0 + MathF.Cos(st.H) * a, z = z0 + MathF.Sin(st.H) * a, g = TrackGeo.Ground0(x, z); low = TrackGeo.Water0(x, z).presence <= 0 && g > lvl + 0.8f && g < lvl + 3; } if (!low) continue; tried++;
					st.Y = lvl - 1; List<Piece> One() => new() { new() { X0 = st.X, Z0 = st.Z, H0 = st.H, L = 40 } }; var pl = Planner.Make(st, One(), null, ProfileMode.Fixed, 0, true); if (pl.Ok) dug++; else msg = pl.Msg;
					st.Y = TrackGeo.Ground0(st.X, st.Z) + TrackGeo.FormationDrop; pl = Planner.Make(st, One(), null, ProfileMode.Follow, 0); if (pl.Ok) { lifted++; foreach (var q in pl.Pieces) for (float t = 0; t <= q.L; t += 2) if (TrackGeo.Y(q, t) < lvl + 0.5f) { under++; break; } }
				}
				TrackGeo.T = lab; Check(tried >= 5 && dug == 0 && msg.Contains("sea") && lifted > 0 && under == 0, $"clear: a cutting below the sea on dry land: {dug} of {tried} dug ({msg}); {lifted} that follow the ground lie above it, {under} not");
			}
		}
		finally { TrackGeo.T = T0; }
		// ---- the route tool, aimed at a line: it joins it, and one undo takes the route and the junction away and gives the whole price back
		{
			var net = World.Net; var M = World.Money; var b = Builder; var m0 = M.Save(); int segs0 = net.Segs.Count, u0 = net.UndoCount; var land = new NetLab(World.T, 11) { N = net };
			if (CrossSpot(land, 110, 150, out hd) is not { } p0) { Check(false, "clear: no place for the test"); return; } o = p0; RailSettings.SetLimits(40, 0.15f); M.Free = false;   // (steep land: a mountain line)
			 M.Cash = 1e8; M.Loan = 0; M.Check(net, World.Trains); double c0 = M.Cash;
			var one = Planner.Draw(net, From(-110, 0, hd), new List<Vector2> { At(-110, 0), At(0, 0), At(110, 0) }, null, ProfileMode.Follow); net.BuildPlan(one); M.Check(net, World.Trains); double price = c0 - M.Cash;
			OpenBuild(); b.SetTool(BuildTool.Mode.Route); b.RtA = E(-105, 140); var on = net.NearestOnTrack(At(80, 0).X, At(80, 0).Y, 30).Value; var jp = TrackGeo.Point(on.seg, on.t); b.RtB = new Route.End { JuncSeg = on.seg, JuncT = on.t, X = jp.x, Z = jp.z, Y = TrackGeo.Y(on.seg, on.t), H = jp.h };
			int nodes3 = net.Nodes.Count(n => net.Links(n.Id) == 3); b.RunRoute(); ulong tr = Time.GetTicksMsec(); while (b.Busy && Time.GetTicksMsec() - tr < 20000) await Frames(1); string info = b.Info; bool good = b.Plan?.Ok == true; double c1 = M.Cash; b.Confirm(); M.Check(net, World.Trains); double paid = c1 - M.Cash; bool joined = net.Nodes.Count(n => net.Links(n.Id) == 3) == nodes3 + 1; b.UndoLast(); M.Check(net, World.Trains); double left = c1 - M.Cash;
			Check(one.Ok && price > 1000 && good && joined && paid > 1000 && Math.Abs(left) < 1, $"clear: a route aimed at a line joins it with a junction {joined} ({info}); € {paid:0} paid, after undo € {left:0} short");
			// a click near a joint is a click on the line: the junction comes a few metres along
			{ var far = new Vector2(-9999, -9999); int all = 0, hit = 0; string off = ""; foreach (var s in net.Segs.Where(s => s.L > 20 && one.Pieces.Any(p => MathF.Abs(p.X0 - s.X0) + MathF.Abs(p.Z0 - s.Z0) < 0.1f))) foreach (float t in new[] { 0.3f, 2, 3.9f, s.L / 2, s.L - 2, s.L - 0.3f }) { var q = TrackGeo.Point(s, t); var e = b.EndAt(far, new Vector3(q.x, 0, q.z)); all++; if (e.JuncSeg != null && e.JuncT > 4 && e.JuncT < e.JuncSeg.L - 4 && new Vector2(e.X - q.x, e.Z - q.z).Length() < 4.5f) hit++; else off += $" {t:0.0}"; } b.RouteClear(false);
			Check(all >= 6 && hit == all, $"clear: a click on a line near a joint is on the line: {hit} of {all}{off}"); }
			// undo of taking up; the same with borrowed money, undone before the clock has counted
			double c2 = M.Cash; net.RemoveSeg(net.Segs.Last().Id); M.Check(net, World.Trains); double got = M.Cash - c2; net.Undo(); M.Check(net, World.Trains); double back = M.Cash - c2;
			M.Cash = 1000; M.Loan = 0; double w0 = M.Cash - M.Loan; var p3 = Planner.Draw(net, From(-110, 40, hd), new List<Vector2> { At(-110, 40), At(0, 40), At(110, 40) }, null, ProfileMode.Follow); net.BuildPlan(p3); net.Undo(); M.Check(net, World.Trains); double fast = M.Cash - M.Loan - w0;
			Check(p3.Ok && got > 0 && Math.Abs(back) < 1 && Math.Abs(fast) < 1, $"clear: taking up gives € {got:0}, undone € {back:0}; built with borrowed money and undone at once € {fast:0}");
			// a line laid under a bridge that is there already: its piers make way
			{
				while (net.UndoCount > u0) net.Undo(); int style = RailSettings.BridgeType; RailSettings.BridgeType = 0; var h0 = From(-50, 0, hd); h0.Y += 16; net.BuildPlan(Planner.Make(h0, new List<Piece> { new() { X0 = h0.X, Z0 = h0.Z, H0 = hd, L = 100 } }, null, ProfileMode.Fixed)); var br = net.Segs[^1]; var tv = World.Rails; async System.Threading.Tasks.Task Drawn(double want) { ulong t = Time.GetTicksMsec(); do await Frames(2); while (tv.ShownStructs(br.Id) != want && Time.GetTicksMsec() - t < 8000); }
				double full = TrackView.StructCorners(br, net); await Drawn(full); bool first = tv.ShownStructs(br.Id) == full; float at = TrackView.PiersOf(br, br.Spans[0]).OrderBy(t => MathF.Abs(t - 50)).First(), hx = hd + Mathf.Pi / 2; var pt = TrackGeo.Point(br, at); var lo = new BuildStart { X = pt.x - MathF.Cos(hx) * 40, Z = pt.z - MathF.Sin(hx) * 40, Y = TrackGeo.Y(br, at) - 9, H = hx };
				net.BuildPlan(Planner.Make(lo, new List<Piece> { new() { X0 = lo.X, Z0 = lo.Z, H0 = hx, L = 80 } }, null, ProfileMode.Fixed)); double moved = TrackView.StructCorners(br, net); await Drawn(moved); bool again = tv.ShownStructs(br.Id) == moved; float room = TrackView.PiersOf(br, br.Spans[0], net.Segs.ToArray()).Min(t => MathF.Abs(t - at)); net.Undo(); await Drawn(full); bool back2 = tv.ShownStructs(br.Id) == full; RailSettings.BridgeType = style;
				Check(first && moved != full && again && room > 4 && back2, $"clear: a line laid under a bridge, where a pier stood: the piers now stand {room:0.0} m from its middle or more, drawn anew {again}, and back as they were when it is taken away {back2}");
			}
			while (net.UndoCount > u0) net.Undo(); CloseBuild(); M.Load(m0); M.Baseline(net, World.Trains); if (net.Segs.Count != segs0) Check(false, "clear: the test left track behind");
		}
		RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow;
	}
}
