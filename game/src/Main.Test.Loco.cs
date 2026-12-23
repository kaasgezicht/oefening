using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB4/R1: the green engine (self-test "loco"; pictures: --build=loco-green --view=close|far|cab|card|new|get|run): how it pulls, how long it is, what it
// earns, that it is saved; then as a player: seen in the trains sheet, brought home in pieces and restored (or bought), chosen for a new train and for an old one.
public partial class Main
{
	async System.Threading.Tasks.Task TestLoco(Action<bool, string> Check)
	{
		// on a line of its own: pull, length, swapping
		{
			const float y = 300; var net = new TrackNet(); var tr = new Trains(net); net.AddPieces(null, new List<Piece> { new() { L = 9000, Y0 = y, Y1 = y + 135 } });
			(float kmh, float len, float gap, float start) Climb(string id) { var t = tr.Add(new Vector3(400, y, 0), 6, false, null, id); t.Rev = t.Head.Dir; t.Throttle = 1; t.Brake = 0; float len = t.Length, gap = t.Pose[0].Origin.DistanceTo(t.Pose[1].Origin); if (t.Head.Dir < 0) { tr.Remove(t); return default; } float start = 0; for (int i = 0; i < 9000 && t.Dist < 7500; i++) { tr.Step(0.1); if (i == 300) start = t.Kmh; } float v = t.Kmh; tr.Remove(t); return (v, len, gap, start); }
			var b = Climb(null); var g = Climb("green"); Check(b.kmh > 20 && g.kmh > 15 && g.kmh < b.kmh * 0.97f && g.start > 3 && g.start < b.start && g.len < b.len - 5 && g.gap > 8 && g.gap < 8.6f, $"loco: up 1.5 % with six coaches the black one runs {b.kmh:0.0} km/h, the green one {g.kmh:0.0} (after half a minute {b.start:0.0} and {g.start:0.0}); {b.len:0.0} and {g.len:0.0} m long; the tender {g.gap:0.0} m behind the engine");
			// a track just long enough for the green one
			var n2 = new TrackNet(); var t2 = new Trains(n2); n2.AddPieces(null, new List<Piece> { new() { L = g.len - 15.7f * 4 + 3, Y0 = y, Y1 = y } }); string said = ""; t2.Say += s => said = s; bool no = t2.Add(new Vector3(5, y, 0), 2, false) == null && said.StartsWith("Not enough track"); var s1 = t2.Add(new Vector3(5, y, 0), 2, false, null, "green"); string why = s1 == null ? "" : t2.SetLoco(s1, null); bool kept = s1 != null && LocoKind.Of(s1) == LocoKind.Green && s1.Veh.Count == 4;
			Check(no && kept && why == $"No room for the longer locomotive behind {s1.Name}", $"loco: on {g.len - 15.7f * 4 + 3:0} m of track only the green one fits with two coaches ({no}, {kept}); \"{why}\"");
			var t3 = tr.Add(new Vector3(4000, y, 0), 3, false); t3.V = 5; bool moving = tr.SetLoco(t3, "green") == "Stop the train first"; t3.V = 0; t3.Veh[3].Load = 7; var last = t3.Veh[^1]; var head = t3.Pose[0].Origin; bool to = tr.SetLoco(t3, "green") == null && t3.Veh.Count == 5 && t3.Veh[^1] == last && t3.Veh[3].Load == 7 && t3.Pose.Length == 5 && t3.Veh[1].Model == "tender"; float moved = t3.Pose[0].Origin.DistanceTo(head); bool back = tr.SetLoco(t3, null) == null && t3.Veh[0].Model == "loco01" && t3.Pose[0].Origin.DistanceTo(head) < 0.01f;
			Check(moving && to && back && moved < 3, $"loco: changed in front of a standing train, not a moving one ({moving}); the coaches and what is in them stay ({to}), and back ({back})");
			// saved; a save without the field, and a save without the green one, are as they were
			tr.SetLoco(t3, "green"); var js = System.Text.Json.JsonSerializer.Serialize(tr.Save(), Saves.Opt); tr.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js, Saves.Opt)); bool saved = LocoKind.Of(tr.List[0]) == LocoKind.Green && tr.List[0].Veh.Count == 5; foreach (var q in new[] { ",\"Loco\":\"green\"", "\"Loco\":\"green\"," }) js = js.Replace(q, ""); bool gone = !js.Contains("Loco"); tr.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js, Saves.Opt)); bool old = LocoKind.Of(tr.List[0]) == LocoKind.Black && tr.List[0].Veh[1].Model == "tender01";
			Check(saved && gone && old && tr.Save()[0].Loco == null, $"loco: saved ({saved}); an older save gets the black one ({old})");
			// what the same passengers pay
			double Fare(string id) { var N = new TrackNet(); var R = new Trains(N) { Money = new Money() }; N.AddPieces(null, new List<Piece> { new() { L = 800, Y0 = y, Y1 = y } }); var st = N.PlaceStation(new Station { Seg = N.Segs[0].Id, T = 400, Len = 60, Name = "Proef" }); var t = R.AddAt(st, 2, null, out _, id); if (t == null) return 0; t.Pax.Clear(); t.StopId = 0; t.Pax.Add(new Pax { N = 40, Dest = st.Id, X = 400, Z = 3000, T0 = R.Now }); t.V = 0; for (int i = 0; i < 1200 && t.Earned == 0; i++) R.Step(0.1); return t.Earned; }
			double e0 = Fare(null), e1 = Fare("green"); Check(e0 > 1000 && Math.Abs(e1 / e0 - 1.1) < 0.02, $"loco: forty passengers pay € {Money.F(e0)} behind the black one and € {Money.F(e1)} behind the green one");
		}
		// as a player
		var D = World.Dive; var WS = World.Shop; var O = World.Store.Owned; var M = World.Money; var sub = World.Sub; if (sub == null || World.Coast?.On != true) { Check(false, "loco: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; string books = System.Text.Json.JsonSerializer.Serialize(M.Save(), Saves.Opt), hints0 = Settings.D.HintsSeen; var own0 = O.ToList(); var said1 = new List<string>(); var say0 = (D.Say, WS.Say); D.Say = WS.Say = t => said1.Add(t);
		var stock0 = D.Stock.ToList(); var undo = LineForTest(); var trains0 = World.Trains.List.ToList(); var ln = World.Net.Segs.OrderByDescending(q => q.L).First(); foreach (var t in trains0.Where(t => t.Head.Sid == ln.Id)) World.Trains.List.Remove(t); win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; O.Clear(); D.Stock.Clear(); await Frames(3);
		Button Find1(string start) => ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(start) && !q.Disabled); bool Press(string start) { if (Find1(start) is not { } b) return false; b.EmitSignal(BaseButton.SignalName.Pressed); return true; } bool Says(string t) => ui.SheetNode?.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains(t)) == true;
		bool Scrolls() => ui.SheetNode.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Any(q => q.GetVScrollBar() is { } v && v.MaxValue > v.Page + 1);
		{
			var mid = TrackGeo.Point(ln, ln.L / 2); M.Free = false; M.Loan = 0; M.Check(World.Net, World.Trains); M.Cash = 100000; Cam.Target = new Vector3(mid.x, 0, mid.z); await Frames(3);
			// not yours yet: the trains sheet shows it, says how to get it, and doesn't sell it on credit
			ui.ShowTrains(); await Frames(3); bool seen = Press("Green engine …"); await Frames(3); bool story = Says("four pieces") && Find1("Buy for") == null && ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Any(q => q.Text == "€ 80.000 short"); ui.CloseSheet();
			// bought: paid once, chosen for the new train
			M.Cash = 500000; ui.ShowTrains(); await Frames(3); Press("Green engine …"); await Frames(3); bool buy = Press("Buy for € 180.000"); await Frames(3); bool paid = M.Cash == 320000 && WS.Green; var before = World.Trains.List.ToList(); bool go = Press("+ New train here"); await Frames(4); var tr = World.Trains.List.Except(before).FirstOrDefault(); bool mine = tr != null && LocoKind.Of(tr) == LocoKind.Green && ui.Selected == tr;
			Check(seen && story && buy && paid && go && mine, $"loco: in the trains sheet before you have it ({seen}), with how to get it ({story}); bought for € 180.000 ({buy}, {paid}), the next train gets it ({go}, {mine})");
			if (tr != null)
			{
				// drawn as such: its own model, smoke from its own chimney, the driver's eyes in its own cab
				tr.Auto = false; tr.Throttle = 0; tr.Brake = 1; await Frames(4); var V = World.TrainsView; var o = tr.Pose[0]; bool model = V.ModelOf(tr) == "loco" && V.ChimneyAt(tr).DistanceTo(o * new Vector3(4.55f, 3.95f, 0)) < 0.05f; ui.EnterCab(tr); bool eye = Cam.Cab()?.Origin.DistanceTo(o * new Vector3(-1.5f, 3.35f, 0.95f)) < 0.05f; ui.LeaveCab();
				ui.ShowCard(tr); ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().First(q => q.Text == "Vehicles").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool swap = Press("Black Pacific"); await Frames(4); bool black = LocoKind.Of(tr) == LocoKind.Black && V.ModelOf(tr) == "loco01" && V.ChimneyAt(tr).DistanceTo(tr.Pose[0] * new Vector3(5.9f, 4.62f, 0)) < 0.05f; bool again = Press("Green engine"); await Frames(4); again &= LocoKind.Of(tr) == LocoKind.Green;
				while (tr.Veh.Count < 10) tr.Veh.Add(tr.Veh.Count % 2 == 0 ? Veh.Wagon("mail") : Veh.Wagon("produce")); World.Trains.Place(tr); ui.CloseSheet(); ui.ShowCard(tr); ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().First(q => q.Text == "Vehicles").EmitSignal(BaseButton.SignalName.Pressed); await Frames(5); bool fits = !Scrolls();
				Check(model && eye && swap && black && again && fits, $"loco: its own model and chimney ({model}) and cab ({eye}); changed under Vehicles and back ({swap}, {black}, {again}); the sheet of a train with eight wagons fits ({fits})"); ui.CloseSheet(); World.Trains.Remove(tr); ui.CloseCard();
			}
			// brought home in pieces: every piece says how many there are, the last that it is whole; restored in the workshop, once
			O.Clear(); O.Add("sub"); var c = Cam.Target; ui.TakeSub(sub.Near(c.X, c.Z)); await Frames(3); M.Cash = 15000; said1.Clear(); for (int i = 0; i < 4; i++) { D.Hold.Add(new Dive.Item { F = Find.Of(Dive.Loco[i]), Key = -1 }); D.Unload(); if (i == 1) { ui.ShowRack("shop"); await Frames(3); } } bool told = said1.Any(t => t.Contains("2 of 4 pieces")) && said1.Any(t => t.Contains("whole locomotive"));
			ui.ShowRack("shop"); await Frames(3); bool poor = Find1("Restore") == null && !WS.Restore() && !WS.Green; M.Cash = 30000; int ready = WS.Ready; ui.ShowRack("shop"); await Frames(4); bool fit2 = !Scrolls(), done = Press("Restore · € 20.000"); await Frames(3); bool own = WS.Green && WS.Pieces == 0 && M.Cash == 10000 && !WS.Restore() && WS.Ready == ready - 1; var sv = Saves.FromJson(Saves.ToJson(Capture())); own &= sv.Owned.Contains(Store.Green.Id);
			Check(told && poor && done && own && fit2, $"loco: each piece says how many there are ({told}); restored for € 20.000 in the workshop ({done}), not without the money ({poor}), and it is saved ({own}); the page fits ({fit2})"); ui.CloseSheet(); ui.LeaveSub(true); await Frames(2);
		}
		D.Say = say0.Item1; WS.Say = say0.Item2; World.Trains.List.Clear(); World.Trains.List.AddRange(trains0); undo(); D.Load(null); D.Stock.AddRange(stock0); sub.Load(null); sub.H = null; O.Clear(); foreach (var i in own0) O.Add(i); M.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); Settings.D.HintsSeen = hints0;
		win.Size = size0; Guide = guide0; Pad.Active = pad0; ui.Visible = vis0; ui.CloseCard(); ui.CloseSheet(); ui.Rebuild(); (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Clock.Speed = sp0; await Frames(3);
	}
}
