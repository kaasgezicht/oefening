using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// self-test `earthworks`, --build=ground: the ground round the track (plan, RW2d): a tunnel's mouth is open, no line buries another one, and the banks between two lines fit both.
public partial class Main
{
	/// a hill with a tunnel and, built later, a line beside it that is 4 m higher. Views: mouth (default), beside, cab
	async System.Threading.Tasks.Task GroundScene()
	{
		var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 200, 120, out float hd) is not { } o) return; World.Money.Cash = 1e8;
		string view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "mouth"; var a = new Vector2(o.X - MathF.Cos(hd) * 170, o.Y - MathF.Sin(hd) * 170); float y = TrackGeo.Ground0(o.X, o.Y) + 6;
		static float Hill(float u) { float k = Math.Clamp((Math.Min(u - 150, 300 - u)) / 34, 0, 1); return 24 * k * k * (3 - 2 * k); }
		Sculpt(World.T, a, hd, -60, 340, 70, y, Hill, 60); Props.RemoveWhere(new Rect2(o.X - 230, o.Y - 230, 460, 460), p => new Vector2(p.X - o.X, p.Z - o.Y).Length() < 230); var ps = LevelLine(net, a, hd, y + TrackGeo.FormationDrop, 100, 230);
		// the later line: 9 m aside, 4 m higher, on its own bank
		var b = new Vector2(a.X - MathF.Sin(hd) * 9, a.Y + MathF.Cos(hd) * 9); var ps2 = LevelLine(net, b, hd, y + 4 + TrackGeo.FormationDrop, 60, 50); Log.Info("earthworks: " + string.Join(" | ", ps.Concat(ps2).Select(p => p.Msg)) + " spans " + string.Join(" ", net.Segs.SelectMany(s => s.Spans ?? new()).Select(z => $"{z.Type}{z.T0:0}-{z.T1:0}")));
		var tun = net.Segs.Last(s => s.Spans?.Any(z => z.Type == 't') == true); float tm = tun.Spans.First(z => z.Type == 't').T0; var m = TrackGeo.Point(tun, tm);
		Builder.Close(); ui.ShowBuild(null); await Frames(20); Cam.Goal = null;
		float back = view == "beside" ? -75 : 0; Cam.Target = new Vector3(m.x + MathF.Cos(hd) * back, y + (view == "beside" ? 1 : 3), m.z + MathF.Sin(hd) * back);
		float outw = MathF.Atan2(-MathF.Cos(hd), -MathF.Sin(hd)); Cam.Yaw = outw + (view == "beside" ? -1.2f : view == "cab" ? 0.05f : view == "above" ? 2.4f : 0.6f); Cam.Pitch = view == "beside" ? 0.35f : view == "cab" ? 0.04f : view == "above" ? 0.7f : 0.18f; Cam.Dist = view == "beside" ? 45 : view == "cab" ? 16 : 26; await Frames(20);
	}

	async System.Threading.Tasks.Task TestEarthworks(Action<bool, string> Check)
	{
		var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; int style = RailSettings.BridgeType; var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704));
		try
		{
			TrackGeo.T = W; RailSettings.SetLimits(150, 0.04f); RailSettings.FollowProfile = true; RailSettings.BridgeType = 0; var G = W.G; var L = new NetLab(W, 11); if (CrossSpot(L, 260, 150, out float hd) is not { } mid) { Check(false, "earthworks: no place for the test"); return; }
			var o = new Vector2(mid.X - MathF.Cos(hd) * 230, mid.Y - MathF.Sin(hd) * 230); float g = TrackGeo.Ground0(mid.X, mid.Y), y = g + TrackGeo.FormationDrop; Vector2 Aside(float d, float u = 0) => new(o.X + MathF.Cos(hd) * u - MathF.Sin(hd) * d, o.Y + MathF.Sin(hd) * u + MathF.Cos(hd) * d);
			// flat, a hill of 20 m (200 ... 300), a valley right behind it (310 ... 400)
			Sculpt(W, o, hd, -30, 460, 45, g, u => u > 200 && u < 300 ? 20 : u > 310 && u < 400 ? -12 : 0, 8);
			string Faults(TrackNet n) { var l = new NetLab(W, 0) { N = n, Where = "" }; l.Ground(); return string.Join(", ", l.Faults.Select(f => $"{f.Value.n} x {f.Key}")); }
			float[] All(TrackNet n) { n.Carve(W); var r = new List<float>(); for (float u = -20; u < 440; u += 4) for (float v = -40; v <= 40; v += 4) { var q = Aside(v, u); r.Add(G.Sample(q.X, q.Y)); } return r.ToArray(); }
			// ---- a tunnel: along its whole length and before both mouths nothing stands in the way of a train, and the hill lies closed over it
			var A = new TrackNet(); TrackGeo.T = W; LevelLine(A, o, hd, y, 100, 135, 135); string fa = Faults(A); int blocked = 0, over = 0; float roof = 1e9f; var tun = A.Portals.Select(p => new Vector2(p.X - o.X, p.Z - o.Y).Length()).OrderBy(u => u).ToArray();
			for (float u = tun[0] - 15; u < tun[^1] + 15; u += 0.5f) foreach (float v in new[] { -1.6f, 0, 1.6f }) { var q = Aside(v, u); float h = G.Sample(q.X, q.Y); if (h > y - 0.45f && h < y + Portal.Crown && !A.Portals.Any(p => p.Open(q.X, h, q.Y))) blocked++; if (u > tun[0] + 14 && u < tun[^1] - 14) { roof = Math.Min(roof, h - y); over++; } }
			Check(A.Portals.Count == 2 && blocked == 0 && over > 50 && roof > Portal.Crown && fa == "", $"earthworks: a tunnel from {tun[0]:0} to {tun[^1]:0} m is open from end to end ({blocked} places blocked), at least {roof - Portal.Crown:0.0} m of hill over it {fa}");
			var bridge = A.Portals.OrderBy(p => p.Front).First(); Check(bridge.Front < G.cs * 1.5f - 0.5f && A.Segs.Any(s => s.Spans?.Any(z => z.Type == 'b') == true), $"earthworks: before a bridge the mouth's floor stops where the bridge starts, after {bridge.Front:0.0} m of {G.cs * 1.5f:0.0}");
			// ---- the loose end of a tunnel deep in a hill has no mouth yet; built on, it gets one at the other side
			var B = new TrackNet(); var l1 = LevelLine(B, o, hd, y, 100, 135); B.Carve(W); int inside = B.Portals.Count; string fb = Faults(B); var on = Planner.Pieces(B, BuildStart.Of(B.FreeEnds().OrderBy(n => new Vector2(n.X - o.X, n.Z - o.Y).Length()).Last()), 0, 135, ProfileMode.Fixed, 0); B.BuildPlan(on); B.Carve(W); int through = B.Portals.Count; B.Undo(); B.Carve(W);
			Check(inside == 1 && through == 2 && B.Portals.Count == 1 && fb == "", $"earthworks: a tunnel that ends in the hill has {inside} mouth, dug through {through}, undone {B.Portals.Count} {fb}");
			// ---- another line crosses right behind the mouth of a tunnel that climbs inwards, with the least room there may be: the roof makes way, the tunnel stays open
			var X = new TrackNet(); var xs = new BuildStart { X = o.X, Z = o.Y, Y = y, H = hd }; X.BuildPlan(Planner.Pieces(X, xs, 0, 135, ProfileMode.Fixed, 0.04f)); X.BuildPlan(Planner.Pieces(X, BuildStart.Of(X.FreeEnds().OrderBy(n => new Vector2(n.X - o.X, n.Z - o.Y).Length()).Last()), 0, 135, ProfileMode.Fixed, 0.04f)); X.Carve(W);
			var xp = X.Portals.FirstOrDefault(p => p.Out < 0); float low = 0; string fx = "no mouth"; if (xp != null) { var c = new Vector2(xp.X + MathF.Cos(hd) * 7, xp.Z + MathF.Sin(hd) * 7); LevelLine(X, new(c.X + MathF.Sin(hd) * 40, c.Y - MathF.Cos(hd) * 40), hd + MathF.PI / 2, xp.Y + 0.28f + 5.75f, 80); fx = Faults(X); low = X.Portals.First(p => p.Out < 0 && MathF.Abs(p.X - xp.X) < 1).Roof; }
			Check(fx == "" && low > Portal.Crown && low < Portal.Cap - 0.5f, $"earthworks: a line 5.7 m over the mouth of a climbing tunnel: its roof lies {low:0.0} m over the rails instead of {Portal.Cap - 0.06f:0.0} {fx}");
			// ---- two lines beside each other, one 4 m higher: whichever comes first, the ground is the same, the low one lies free and a wall holds up the high one
			TrackNet Two(bool lowFirst) { var n = new TrackNet(); for (int k = 0; k < 2; k++) { bool low = k == 0 == lowFirst; LevelLine(n, low ? o : Aside(9, 30), hd, low ? y : y + 4, low ? new float[] { 100, 60 } : new float[] { 80 }); } return n; }
			var C = Two(true); var D = Two(false); var ca = All(C); var da = All(D); float most = ca.Zip(da, (a, b) => MathF.Abs(a - b)).Max(); string fc = Faults(C); var high = C.Segs.OrderBy(s => s.Y0).Last(); float held = C.Walls.TryGetValue(high.Id, out var ws) ? ws.Sum(w => w.t1 - w.t0) : 0; int one = TrackView.StructTris(high, C, false); C.Walls = new(); int none = TrackView.StructTris(high, C, false);
			Check(most < 0.01f && fc == "" && held > 60 && one > none, $"earthworks: a line 4 m higher 9 m beside another one: the ground is the same whichever came first ({most:0.00} m apart), {held:0} of {high.L:0} m stands on a wall ({one} triangles) {fc}");
			// ---- the drawing: a face with a changed bank beside it is drawn anew
			A.Carve(W); var ps = A.Segs.First(s => s.Id == A.Portals[0].Seg); int h0 = A.GroundHash(ps); A.Carve(W); int h1 = A.GroundHash(ps); { var m = A.Portals[0]; LevelLine(A, new(m.X + m.Dx * 5 - m.Dz * 11, m.Z + m.Dz * 5 + m.Dx * 11), MathF.Atan2(m.Dz, m.Dx), y, 60); } A.Carve(W); Check(h0 == h1 && A.GroundHash(ps) != h0, "earthworks: a mouth is drawn anew when the ground beside it changes, and only then");
			await Frames(1);
		}
		finally { TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; RailSettings.BridgeType = style; }
	}
}
