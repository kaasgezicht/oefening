using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "player" (plan step RW8): what the scripted new player (Main.Play.New.cs) ran into, each with its own check, and the play itself by mouse and by pad.
public partial class Main
{
	async System.Threading.Tasks.Task TestPlayer(Action<bool, string> Check)
	{
		{
			// a station near a joint between two pieces of its own line; other track beside it is still in the way
			var T0 = TrackGeo.T; var land = new NetLab(World.T, 11); if (CrossSpot(land, 160, 160, out float hd) is { } o)
			{
				var n = land.N; float y = TrackGeo.Ground0(o.X, o.Y) + TrackGeo.FormationDrop; Piece P(float along, float side, float len) => new() { X0 = o.X + MathF.Cos(hd) * along - MathF.Sin(hd) * side, Z0 = o.Y + MathF.Sin(hd) * along + MathF.Cos(hd) * side, H0 = hd, L = len, Y0 = y, Y1 = y };
				n.AddPieces(null, new List<Piece> { P(-140, 0, 100), P(-40, 0, 30), P(-10, 0, 150) }); string said = ""; int ok = 0, all = 0; foreach (var s in n.Segs) foreach (int side in new[] { 1, -1 }) for (float t = 0; t <= s.L; t += 5) { float at = TrackGeo.Point(s, t) is var q ? (q.x - o.X) * MathF.Cos(hd) + (q.z - o.Y) * MathF.Sin(hd) : 0; if (MathF.Abs(at) > 60) continue; var r = n.CheckStation(new Station { Seg = s.Id, T = t, Side = side, Len = 44 }); all++; if (r.ok) ok++; else said = r.msg; }
				n.AddPieces(null, new List<Piece> { P(-140, 8, 260) }); var mid = n.Segs[1]; var beside = new[] { 1, -1 }.Select(q => n.CheckStation(new Station { Seg = mid.Id, T = 15, Side = q, Len = 44 })).ToList();
				Check(ok == all && all > 20 && beside.Count(q => !q.ok && q.msg.Contains("track")) == 1, $"player: a station anywhere on a flat line of three pieces: {ok} of {all} places are good{(said != "" ? $" (\"{said}\")" : "")}; with track 8 m beside it one side is refused {beside.Count(q => !q.ok)}");
			}
			else Check(false, "player: no place"); TrackGeo.T = T0;
		}
		{
			// more than you have and can borrow can't be built, and it says how much is short; a cheaper one can
			var M = World.Money; var net = World.Net; var b = Builder; var was = (M.Cash, M.Loan, M.Free); int n0 = net.Segs.Count, u0 = net.UndoCount; M.Free = false; var tool0 = b.Tool; if (!b.Active) b.Open(); b.SetTool(BuildTool.Mode.Route); await Frames(2);
			Plan Pl(float len) { var st = new BuildStart { X = 400, Z = 400, Y = TrackGeo.Ground0(400, 400) + 1, H = 0 }; return new Plan { Ok = true, Msg = "test", Start = st, End = new(400 + len, st.Y, 400), Pieces = new() { new Piece { X0 = 400, Z0 = 400, L = len, Y0 = st.Y, Y1 = st.Y } } }; }
			M.Cash = 5000; M.Loan = Money.MaxLoan - 10000; ui.Messages.Clear(); b.Plan = Pl(500); string label = b.LabelFor(b.Plan); b.Confirm(); await Frames(2); bool kept = net.Segs.Count == n0 && b.Plan != null; string msg = ui.Messages.LastOrDefault().Item2 ?? ""; b.Plan = Pl(100); b.Confirm(); bool cheap = net.Segs.Count > n0; while (net.UndoCount > u0) net.Undo(); b.RouteClear(); b.SetTool(tool0); CloseBuild(); (M.Cash, M.Loan, M.Free) = was;
			// the pad reaches every choice in the bar
			bool open0 = b.Active; if (!open0) b.Open(); b.Discard(); bool vis0 = ui.Visible, hud0 = ui.HudShown; ui.Visible = true; ui.ShowHud(true); bool pad0 = Pad.Active; Pad.Active = true; async System.Threading.Tasks.Task J(JoyButton j) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d }); await Frames(3); } }
			b.SetTool(BuildTool.Mode.Route); b.SetPrefer(Route.Prefer.Scenic); ui.ShowBuild(b); await Frames(3); await J(JoyButton.DpadUp); bool in0 = ui.InBar && ui.BarNow?.Text == "Scenic"; await J(JoyButton.DpadRight); await J(JoyButton.DpadRight); string on = ui.BarNow?.Text; bool lit = ui.BarNow?.HasFocus() == true; await J(JoyButton.A); bool tun = b.Prefer == Route.Prefer.Tunnel && ui.BarNow?.Text == "Tunnels"; await J(JoyButton.B); bool out0 = !ui.InBar && b.Active;
			b.SetTool(BuildTool.Mode.Parallel); ui.ShowBuild(b); await Frames(3); int side0 = b.ParSide; await J(JoyButton.DpadUp); await J(JoyButton.A); bool flip = b.ParSide == -side0; await J(JoyButton.DpadDown); bool out1 = !ui.InBar && b.Active; b.ParFlip(); b.SetPrefer(Route.Prefer.Scenic); Pad.Active = pad0; ui.Visible = vis0; ui.ShowHud(hud0); if (!open0) b.Close();
			Check(in0 && lit && tun && out0 && flip && out1, $"player: the pad in the choices of the bar: up goes in {in0}, right twice \"{on}\" lit {lit}, A takes it {tun}, B goes out {out0}; the other side of a second track {flip}, down goes out {out1}");
			Check(kept && msg.Contains("40.000 more than you have") && label.Contains("short") && cheap, $"player: a line of € 55.000 with € 15.000 to spend is refused {kept}: \"{msg}\", its label \"{label.Replace("\n", " · ")}\"; one of € 11.000 is built {cheap}");
		}
		{
			// no new train at a platform while another one is already past the last signal on its way there: they would stand nose to nose on a dead end
			var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 300f, 1700f }); T.Supply = _ => (0.01f, 50); var t1 = T.Add(new Vector3(1000, 0, 0), 2); var home = n.Stations[0]; string by = null; bool no = false, yes = false; float x = 0;
			for (int i = 0; i < 12000 && !no; i++) { T.Step(0.1); x = t1.Pose[0].Origin.X; if (x is < 700 and > 480 && t1.V * t1.Rev > 1 && T.Dest(t1) == home) { no = true; yes = T.AddAt(home, 1, null, out by) != null; } }
			bool later = false; for (int i = 0; i < 6000 && no && !yes && !later; i++) { T.Step(0.1); if (t1.Pose.All(p => p.Origin.X > 905)) later = T.AddAt(home, 1, null, out _) != null; } var hit = 0; for (int i = 0; i < 12000; i++) { T.Step(0.1); if (T.List.Any(t => t.Bump != 0)) hit++; }
			// a stretch with both stations in it and no signal between: the other train never leaves it, so there it is allowed
			var (n2, T2) = PassingLine(2000, Array.Empty<(float, float)>(), new[] { 300f, 1700f }); T2.Add(new Vector3(1700, 0, 0), 1); bool free = T2.AddAt(n2.Stations[0], 1, null, out string why2) != null;
			Check(no && !yes && by?.Contains("on its way") == true && later && hit == 0 && free, $"player: a new train at a dead end while another comes in ({x:0} m) is refused {!yes}: \"{by}\"; when that one has gone it can be bought {later}, {hit} collisions in 20 minutes; on a line without signals it still can {free} {why2}");
		}
	}
}
