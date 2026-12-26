using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13F1: the depot, placed, saved, clicked, and trains bought there (self-test "depot"; pictures: --build=depot)
public partial class Main
{
	async System.Threading.Tasks.Task TestDepot(Action<bool, string> Check)
	{
		var W = World; var N = W.Net; var T = W.Trains; var b = Builder; var M = W.Money; var had = T.List.ToList(); T.List.Clear(); int sp0 = Clock.Speed; Clock.Speed = 0; double cash = M.Cash; bool free = M.Free; M.Free = false; M.Cash = 400000; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); bool vis = ui.Visible; ui.Visible = true; ui.CloseSheet(); var win = GetWindow(); var size0 = win.Size; win.Size = new Vector2I(1280, 800); bool guide0 = Guide; Guide = false; await Frames(3);
		var (segs, nodes, stats, sigs, deps) = (N.Segs.ToList(), N.Nodes.ToList(), N.Stations.ToList(), N.Signals.ToList(), N.Depots.ToList()); void Clear() { N.Segs.Clear(); N.Nodes.Clear(); N.Stations.Clear(); N.Signals.Clear(); N.Depots.Clear(); } Clear(); N.RaiseChanged(); M.Baseline(N, T);
		bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); var vs = GetViewport().GetVisibleRect().Size;
		// ---- a new player, with the mouse and with the pad, only by what the hands can do: a depot, and a train from it
		foreach (bool pad in new[] { false, true })
		{
			bool pad0 = Pad.Active; Pad.Active = pad; ui.ShowHud(true); var P = new NewPlayer { M = this, Pad = pad }; var spot = OnGround(SidingSpots().flat); await P.Tool(BuildTool.Mode.Station, Key.Key4); await P.At(spot, 200); await P.Pick("Depot"); bool is1 = b.SG?.Depot == true; await P.Ok(); bool built = N.Depots.Count == 1; string info = b.Info; await P.Leave();
			int acts = P.Acts; if (built) { var h = N.StationFrame(N.Depots[0]).Value * new Vector3(0, 3, 5); await P.At(h, 120); } bool open = ui.SheetStation?.Depot == true; var bt = P.Find("+ New train here");
			if (pad) { for (int i = 0; i < 20 && bt != null && !bt.HasFocus(); i++) { foreach (bool d in new[] { true, false }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = d }); await Frames(2); } if (bt?.HasFocus() == true) await P.Btn(JoyButton.A); } else if (bt != null) await P.Click(bt.GetGlobalRect().GetCenter(), "New train here"); await Frames(3);
			Check(is1 && built && open && T.List.Count == 1 && P.Mute.Count == 0, $"depot: by {(pad ? "pad" : "mouse")}: chosen ({is1}), built ({built}: {info}), opened ({open}), {T.List.Count} train bought {P.Acts - acts} presses later; without a sign: {(P.Mute.Count == 0 ? "nothing" : string.Join(", ", P.Mute))}");
			// the same hands send it in for service (setting "Engines wear"): on the depot's sheet, or with the mouse on the train's card too
			if (T.List.Count == 1)
			{
				bool ew = Trains.EngineWear; Trains.EngineWear = Settings.D.EngineWear = true; var t1 = T.List[0]; t1.Wear = 0.5f; if (ui.SheetOpen) ui.CloseSheet(); ui.CloseCard(); int m0 = P.Mute.Count; var log0 = ui.Messages.ToList(); while (ui.Messages.Count < 200) ui.Messages.Add(("", "before")); ui.Toast("before"); var says0 = ui.Messages.LastOrDefault();   // (a full list, as after hours of play: it no longer grows)
			 ui.ShowDepot(N.Depots[0]); await Frames(4); var sv = P.Find("Service");
				if (pad) { for (int i = 0; i < 30 && sv != null && !sv.HasFocus(); i++) { var j = i < 1 ? JoyButton.DpadRight : JoyButton.DpadUp; foreach (bool d in new[] { true, false }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d }); await Frames(2); } if (sv?.HasFocus() == true) await P.Btn(JoyButton.A); } else if (sv != null) await P.Click(sv.GetGlobalRect().GetCenter(), "Service"); await Frames(3);
				bool sent = t1.Shop == N.Depots[0].Id, back = P.Find("Call back") != null; T.CallBack(t1); ui.CloseSheet(); ui.SelectTrain(t1); await Frames(3); var cs = P.Find("Service"); if (!pad && cs != null) { await P.Click(cs.GetGlobalRect().GetCenter(), "Service on the card"); sent &= t1.Shop != 0; }
				Check(sent && back && cs != null && P.Mute.Count == m0 && ui.Messages.LastOrDefault() is var said && said.Item2 != null && said.Item2.StartsWith($"{t1.Name} goes to") && !Equals(said, says0), $"depot: by {(pad ? "pad" : "mouse")}: sent in for service ({sent}), the button then calls it back ({back}), the train's card has it too ({cs != null}); it says \"{ui.Messages.LastOrDefault().Item2}\""); Trains.EngineWear = Settings.D.EngineWear = ew; T.CallBack(t1); ui.Messages.Clear(); ui.Messages.AddRange(log0);
			}
			if (ui.SheetOpen) ui.CloseSheet(); ui.CloseCard(); T.List.Clear(); b.Close(); Clear(); N.RaiseChanged(); M.Baseline(N, T); M.Cash = 400000; Pad.Active = pad0; await Frames(2);
		}
		// ---- placed with the Station tool, by key and by the bar's button; the price; undone and laid again
		var at = SidingSpots().flat; Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(at.X, W.T.SampleH(at.X, at.Y), at.Y); Cam.Dist = 170; Cam.Pitch = 0.9f; await Frames(3);
		OpenBuild(); b.SetTool(BuildTool.Mode.Station); await Frames(2); b.Tap(vs / 2); await Frames(2); bool ghost = b.SG != null && !b.SG.Depot; Key1(Key.H); bool on = b.SG?.Depot == true && b.StationLabel().Contains("Depot"); b.StationGrand(); bool grand = b.SG.Town && !b.SG.Depot; b.StationDepot(); on &= b.SG.Depot && !b.SG.Town;
		double c0 = M.Cash, want = Money.DepotCost + Money.PlanCost(b.SidePlan); bool ok = b.SGOk; string why = b.Info; b.Confirm(); await Frames(3); M.Check(N, T); double paid = c0 - M.Cash;
		Check(ghost && on && grand && ok && N.Depots.Count == 1 && N.Stations.Count == 0 && Math.Abs(paid - want) < 2, $"depot: the Station tool places it (key H: {on}, back to a grand station {grand}, {(ok ? "ok" : why)}); it costs € {Money.F(paid)} of € {Money.F(want)} with its track; it is no station ({N.Stations.Count})");
		if (N.Depots.Count == 1)
		{
			bool gone = N.Undo() && N.Depots.Count == 0 && N.Segs.Count == 0 && Math.Abs(M.Cash - c0) < 2; b.SetTool(BuildTool.Mode.Station); b.Tap(vs / 2); Key1(Key.H); b.Confirm(); await Frames(2); M.Check(N, T); b.Close(); await Frames(2); Check(gone && N.Depots.Count == 1, $"depot: Undo takes it away and gives the money back ({gone})");
			var dp = N.Depots[0]; var line = N.SegById(dp.Seg); var f = N.StationFrame(dp).Value;
			// a train under its roof is free of posts and walls: the model leaves |z| < 2.2 m open up to 5.2 m
			var m = Models.Get("depot"); int inWay = 0, tris = 0; if (m != null) { for (int i = 0; i < m.Lods[0].GetSurfaceCount(); i++) { var A = m.Lods[0].SurfaceGetArrays(i); var V = A[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var X = A[(int)Mesh.ArrayType.Index].AsInt32Array(); tris += X.Length / 3; foreach (var v in V) if (MathF.Abs(v.Z) < 2.2f && v.Y is > 0.1f and < 5.2f) inWay++; } }
			Check(m != null && inWay == 0 && tris is > 5000 and < 60000, $"depot: the model ({tris} triangles) leaves the track free ({inWay} points in the way of a train)");
			// ---- saved and loaded
			var d = System.Text.Json.JsonSerializer.Deserialize<SaveData>(System.Text.Json.JsonSerializer.Serialize(Capture(), Trein.Saves.Opt), Trein.Saves.Opt); var old = System.Text.Json.JsonSerializer.Deserialize<SaveData>("{}", Trein.Saves.Opt); Check(d.Depots.Count == 1 && d.Depots[0].Depot && d.Depots[0].Seg == dp.Seg && MathF.Abs(d.Depots[0].T - dp.T) < 0.01f && d.Stations.Count == 0 && old.Depots.Count == 0, "depot: in the save, and an old save has none");
			// ---- a new player: click the depot, click the button: a train
			Cam.Target = f.Origin + Vector3.Up * 2; Cam.Dist = 90; Cam.Pitch = 0.5f; await Frames(3); var cam = GetViewport().GetCamera3D(); Vector2 on2 = cam.UnprojectPosition(f * new Vector3(0, 4, 7) - Origin.Shift); bool hit = ui.PickStation(on2) == dp;
			ui.ShowStation(dp); await Frames(2); bool sheet = ui.SheetStation == dp; int clicks = 1; double c1 = M.Cash; bool bought = ui.PressSheet("+ New train here"); clicks++; await Frames(2); var tr = T.List.FirstOrDefault(); float near = tr == null ? 999 : (tr.Pose[0].Origin - f.Origin).Length();
			Check(hit && sheet && bought && tr != null && near < 60 && c1 - M.Cash > 1000 && clicks <= 3, $"depot: a click finds it ({hit}), its sheet opens ({sheet}), and after {clicks} clicks there is a train ({tr?.Name}), {near:0} m from the middle of the shed, for € {Money.F(c1 - M.Cash)}");
			// ---- length is no reason to refuse; a second train where one stands is
			T.List.Clear(); ui.CloseSheet(); var lng = T.AddAtDepot(dp, 6, null, out var w1, "01"); Check(lng != null, $"depot: an engine and six coaches ({lng?.Length:0} m) on {line.L:0} m of track: {(lng != null ? "bought" : w1)}"); var two = T.AddAtDepot(dp, 1, null, out var w2, "green"); Check(two == null && w2.StartsWith("Another train"), $"depot: not on top of another train ({w2})"); T.List.Clear();
			// ---- where trains are bought: at the depot once it stands, and as before without one
			var st = new Station { Id = N.NextId++, Seg = dp.Seg, T = 20, Name = "Halt" }; N.Stations.Add(st); bool Buys(string words) => ui.FindChildren("*", "Button", true, false).OfType<Button>().Any(q => q.IsVisibleInTree() && q.Text.StartsWith(words)); ui.ShowStation(st); await Frames(2); bool notHere = !Buys("+ New train here") && Buys("Depot"); ui.ShowTrains(); await Frames(2); notHere &= !Buys("+ New train here") && Buys("Buy a train at Depot");
			N.Depots.Clear(); ui.ShowStation(st); await Frames(2); bool here = Buys("+ New train here"); ui.ShowTrains(); await Frames(2); here &= Buys("+ New train here"); ui.CloseSheet(); N.Depots.Add(dp); N.Stations.Clear(); Check(notHere && here, $"depot: once it stands trains are bought there ({notHere}); without one at a station and on the line, as before ({here})");
			// ---- it isn't anyone's stop, and nothing is built through it
			var tr3 = T.AddAtDepot(dp, 1, null, out _, "green"); Check(tr3 != null && T.NextCall(tr3, dp) == null && !T.List.Any(q => T.CallsAt(q, dp) && N.Stations.Contains(dp)), "depot: no train calls there for passengers"); T.List.Clear();
			var other = new Station { Id = -1, Seg = dp.Seg, T = dp.T, Side = dp.Side, Len = 44 }; var (free2, msg) = N.CheckStation(other); Check(!free2 && msg.Contains("depot"), $"depot: no station on top of it ({msg})");
			int sid = dp.Seg; float t0 = dp.T; var before = N.StationFrame(dp).Value.Origin; N.Split(line, 12); Check((N.StationFrame(dp).Value.Origin - before).Length() < 0.05f && dp.Seg != sid | dp.T < t0 + 0.01f, "depot: a switch in its line leaves it where it stands"); N.RemoveStationNear(before.X, before.Z, 25); Check(N.Depots.Count == 0, "depot: Remove takes it away");
		}
		b.Close(); ui.CloseSheet(); T.List.Clear(); T.List.AddRange(had); Clear(); N.Segs.AddRange(segs); N.Nodes.AddRange(nodes); N.Stations.AddRange(stats); N.Signals.AddRange(sigs); N.Depots.AddRange(deps); N.RaiseChanged(); M.Cash = cash; M.Free = free; M.Baseline(N, T); Clock.Speed = sp0; ui.Visible = vis; win.Size = size0; Guide = guide0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; await Frames(3);
	}
}
