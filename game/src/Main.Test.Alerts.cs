using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step I3, trains and "what needs me": the scenario --build=trains-list (--view=list|money|note|messages) and the self-test "alerts".
public partial class Main
{
	/// two stations by a village and forty trains of all kinds, some in trouble
	async System.Threading.Tasks.Task TrainsScene(Seg s1, Seg s2)
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "list"; var N = World.Net; var T = World.Trains; CloseBuild(); Settings.D.StationNames = true;
		var a = N.PlaceStation(new Station { Seg = s1.Id, T = s1.L / 2, Len = 44 }); var c = N.PlaceStation(new Station { Seg = s2.Id, T = s2.L / 2, Len = 44 }); await Frames(20); T.Rename(a, "Wolkentop Zuid");
		T.AddAt(a, 2, null, out _); for (int i = 0; i < 3000; i++) T.Step(0.1); var t0 = T.List[0]; t0.Pax = new() { new Pax { N = 61 } }; t0.Today = 1840;
		Crowd(new TPos { Sid = s2.Id, T = s2.L - 5, Dir = 1 }, 39); T.List[7].Head = new TPos { Sid = t0.Head.Sid, T = t0.Head.T, Dir = t0.Head.Dir }; foreach (var t in T.List) if (t.Pose.Length == 0) T.Place(t); T.List[4].Name = "De Vliegende Hollander";
		var bad = T.List[7]; bad.Derailed = 1; bad.DerailT = 1; bad.V = 0; T.Place(bad); var hold = T.List[11]; hold.WaitFor = new() { T.List[4].Id }; var slow = T.List.Where(t => !t.Arrived && t != hold && t != bad).ToList(); foreach (var t in slow) t.Arrived = true; hold.Arrived = false; hold.V = 0; for (int i = 0; i < 2600; i++) World.Alerts.Step(0.1f); foreach (var t in slow) t.Arrived = false;
		Cam.Goal = null; Clock.Speed = 0; ui.ShowHud(true); SelectAt(bad); await Frames(20);
		if (view == "list") ui.ShowTrains(); if (view == "money") { ui.ShowTrains(); await Frames(3); ui.PressSheet("Today's money"); }
		if (view == "note") ui.NeedNext(); if (view == "messages") ui.ShowMessages();
		await Frames(30); Log.Info($"trains scene: {T.List.Count} trains, needs {World.Alerts.List.Count}: {string.Join(" | ", World.Alerts.List.Select(i => i.Text))}");
	}
	void SelectAt(Train t) { var p = t.Pose[0].Origin; Cam.Follow = null; Cam.Target = p; Cam.Dist = 90; Cam.Pitch = 0.5f; }

	/// made-up trains along the line, stopped, with loads and earnings
	void Crowd(TPos at, int n)
	{
		var T = World.Trains; var rnd = new Random(4); string[] goods = { "mail", "grain", "wood", "produce" };
		for (int i = 0; i < n; i++)
		{
			var veh = new List<Veh> { Veh.Loco01(), Veh.Tender01() }; if (i % 3 != 1) for (int k = 0; k <= i % 4; k++) veh.Add(Veh.Coach(0)); if (i % 3 != 0) { var w = Veh.Wagon(goods[i % 4]); w.Load = rnd.Next(12); veh.Add(w); }
			var t = new Train { Id = T.NextId++, Name = $"Train {i + 2}", Head = new TPos { Sid = at.Sid, T = at.T, Dir = at.Dir }, Veh = veh, Today = i % 5 == 0 ? 0 : rnd.Next(40, 9000), Arrived = i % 4 != 2, Auto = i % 13 != 5 }; if (i % 4 != 2) t.Status = "Standing at the platform"; T.List.Add(t);
			if (t.Seats > 0) t.Pax = new() { new Pax { N = rnd.Next(t.Seats + 1) } };
		}
	}

	async System.Threading.Tasks.Task TestAlerts(Action<bool, string> Check)
	{
		float worn0 = 0; bool wear0 = Trains.WearOn, der0 = Trains.DerailOn; Trains.WearOn = false;
		// each case on a made-up line: how long until it is seen after it is due, and until it goes when solved
		(TrackNet n, Trains T, Alerts A, Money M) World1(bool loop = false) { var (n, T) = PassingLine(2000, new[] { (1000f, 1300f) }, new[] { 60f, 900f, 1940f }, loop); return (n, T, new Alerts { Trains = T, Net = n, Money = new Money { Cash = 5000 } }, null); }
		var bad = new List<string>(); int kinds = 0;
		void Case(string kind, float due, Alerts A, Trains T, Action make, Action solve, Func<string, bool> says)
		{
			kinds++; bool Has() => A.List.Any(i => i.Kind == kind); void Go(float s) { for (int i = 0; i < s * 10; i++) { T?.Step(0.1); A.Step(0.1f); } }
			Go(5); if (Has()) { bad.Add($"{kind}: there before it happened"); return; }
			int heard = 0; A.New += i => { if (i.Kind == kind) heard++; }; make(); if (due > 0) { Go(due - 15); if (Has()) bad.Add($"{kind}: too soon"); Go(15); } Go(10);
			if (!Has()) { bad.Add($"{kind}: not seen within 10 s"); return; } string text = A.List.First(i => i.Kind == kind).Text; if (!says(text)) bad.Add($"{kind}: says \"{text}\""); if (heard != 1) bad.Add($"{kind}: {heard} ticks");
			Go(20); if (heard != 1) bad.Add($"{kind}: ticks again"); A.Muted.Add(A.List.First(i => i.Kind == kind).Key); if (Has() || A.Away != 1) bad.Add($"{kind}: can't be put away"); A.Muted.Clear();
			solve(); Go(10); if (Has()) bad.Add($"{kind}: still there 10 s after it was solved: {A.List.First(i => i.Kind == kind).Text}");
		}
		{
			var (n, T, A, _) = World1(); var tr = T.Add(new Vector3(300, 0, 0), 2); Train p = null;
			Case("stands", Alerts.StandMax, A, T, () => { p = T.Add(new Vector3(1500, 0, 0), 1, false); p.Name = "Sleepyhead"; p.Auto = false; p.V = 0; p.Brake = 1; tr.Orders = new() { n.Stations[2].Id }; for (int i = 0; i < 6000 && !(MathF.Abs(tr.V) < 0.1f && !tr.Arrived && tr.Dwell <= 0); i++) T.Step(0.1); }, () => T.List.Remove(p), s => s.StartsWith(tr.Name + " has stood still for 3 min") && s.Contains("Sleepyhead"));
		}
		{
			var (n, T, A, _) = World1(); var tr = T.Add(new Vector3(300, 0, 0), 2); n.AddPieces(null, new List<Piece> { new() { X0 = 0, Z0 = 900, L = 400, Y0 = 300, Y1 = 300 } }, pushUndo: false); var far = new Station { Id = n.NextId++, Seg = n.Segs[^1].Id, T = 200, Len = 44, Name = "Elsewhere" }; n.Stations.Add(far); n.ClearRouting();
			Case("noway", 0, A, T, () => tr.Orders = new() { n.Stations[0].Id, far.Id }, () => tr.Orders = new() { n.Stations[0].Id, n.Stations[1].Id }, s => s.Contains("Elsewhere"));
			Case("derailed", 0, A, T, () => { tr.Derailed = 1; tr.DerailT = 1; tr.V = 0; }, () => T.Rerail(tr), s => s.Contains("beside the rails"));
			Case("crowded", Alerts.FullMax, A, null, () => { T.Supply = _ => (0, 20); T.Waiting[far.Id] = 20; }, () => T.Waiting[far.Id] = 2, s => s.StartsWith("Elsewhere is full") && s.Contains("no train calls there"));
			Trains.WearOn = true; Case("worn", 0, A, null, () => n.Segs[0].Wear = 0.9f, () => T.RepairAll(), s => s.Contains("1 piece of track is worn")); Trains.WearOn = wear0; worn0 = n.Segs[0].Wear;
			Case("money", 0, A, null, () => A.Money.Cash = -20, () => A.Money.Cash = 20, s => s.Contains("money"));
			// a train alone on a track with one station
			var (n2, T2, A2, _) = World1(); T2.Add(new Vector3(300, 0, 0), 2); Case("noway", 0, A2, null, () => { n2.Stations.RemoveRange(1, n2.Stations.Count - 1); n2.ClearRouting(); }, () => T2.List.Clear(), s => s.Contains("only one station")); kinds--;
		}
		if (World.Coast is { On: true } CO && World.Fishing is { } FI && CO.H.Count > 0 && CO.H[0].Boats.Count > 0)
		{
			var s = FI.Of(CO.H[0].Boats[0]); var lots = s.Lots.ToList(); s.Lots.Clear(); var A = new Alerts { Trains = new Trains(new TrackNet()), Net = new TrackNet(), Fishing = FI, Coast = CO }; var m = FI.MarketOf(CO.H[0]); var o0 = m.O; string fish = Fishing.Kinds[0].name; foreach (var h in CO.H) FI.MarketOf(h).O = null;
			Case("hold", 0, A, null, () => s.Lots.Add(new Fishing.Lot { Fish = fish, Kg = FI.HoldKg, Price = 1 }), () => s.Lots.Clear(), q => q.Contains("full"));
			Case("order", 0, A, null, () => { s.Lots.Add(new Fishing.Lot { Fish = fish, Kg = 80, Price = 1 }); m.O = new Fishing.Wish { Fish = fish, Kg = 100, Until = m.Day + 0.1 }; }, () => s.Lots.Clear(), q => q.Contains(fish) && q.Contains("80 kg"));
			s.Lots.AddRange(lots); m.O = o0;
		}
		else kinds += 2;
		Check(bad.Count == 0 && kinds == 8, $"alerts: {kinds} kinds of trouble: each seen within 10 s of being due, with the reason, one tick, can be put away, gone within 10 s of being solved{(bad.Count > 0 ? ": BAD " + string.Join("; ", bad) : "")}");

		// healthy worlds for a game day: nothing. Two trains that pass each other in a loop; the game's own line by a village with its real passengers
		{
			var (n, T, A, _) = World1(true); T.Add(new Vector3(300, 0, 0), 2); T.Add(new Vector3(1600, 0, 0), 2); var seen = new HashSet<string>(); A.New += i => seen.Add(i.Text); var far = new double[2]; for (int i = 0; i < 28800; i++) { T.Step(0.1); A.Step(0.1f); for (int k = 0; k < 2; k++) far[k] += MathF.Abs(T.List[k].V) * 0.1; }
			double trips = far.Min(); Check(seen.Count == 0 && trips > 5000 && A.List.Count == 0, $"alerts: two trains on a single line with a loop, a game day (each {trips / 1000:0.0} km or more): {(seen.Count == 0 ? "nothing to tell" : string.Join("; ", seen))}");
		}
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; int speed0 = Clock.Speed; string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); var TR = World.Trains; var N = World.Net; var AL = World.Alerts; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); double cash0 = World.Money.Cash;
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Clock.Speed = 0; Guide = false; Pad.Active = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild();
		var vil0 = World.Villages.List.Select(v => (v, v.Gp, v.Trans, v.Level, v.NextTry)).ToList(); foreach (var v in World.Villages.List) v.NextTry = 1e18;   // (a day of real passengers must not make the village grow: later checks look for places in this world)
		var had = TR.List.ToList(); var st0 = N.Stations.ToList(); var muted0 = AL.Muted.ToList(); TR.List.Clear(); N.Stations.Clear(); var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); float tA = line.L * 0.5f; var fw = N.Advance(line, tA, 1, 260); if (fw.blocked) fw = N.Advance(line, tA, 1, -260);
		var a = N.PlaceStation(new Station { Seg = line.Id, T = tA, Len = 44 }); var c = N.PlaceStation(new Station { Seg = fw.seg.Id, T = fw.t, Len = 44 }); World.Money.Cash = 50000; World.Money.Baseline(N, TR); AL.Load(null);
		{
			var tr = TR.AddAt(a, 2, null, out _); var seen = new HashSet<string>(); void Hear(Alerts.Item i) => seen.Add(i.Text); AL.New += Hear; for (int i = 0; i < 28800; i++) { TR.Step(0.1); AL.Step(0.1f); if (i % 4000 == 0) await Frames(1); } AL.New -= Hear; foreach (var q in vil0) (q.v.Gp, q.v.Trans, q.v.Level) = (q.Gp, q.Trans, q.Level);
			Check(seen.Count == 0 && tr.Today > 0, $"alerts: the game's own line, one train and real passengers, a game day (€ {Money.F(tr.Today)} earned): {(seen.Count == 0 ? "nothing to tell" : string.Join("; ", seen))}");
			// today's money: the day turns, a save keeps it, a save from before has none
			double td = tr.Today; var js = System.Text.Json.JsonSerializer.Serialize(TR.Save(), Saves.Opt); var L0 = TR.List.ToList(); TR.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js, Saves.Opt)); bool kept = TR.List[0].Today == td; TR.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js.Replace("\"Today\"", "\"Was\""), Saves.Opt)); bool old = TR.List[0].Today == 0 && TR.List[0].Earned > 0;
			TR.List.Clear(); TR.List.AddRange(L0); TR.NewDay(); Check(kept && old && tr.Today == 0 && tr.Earned >= td, $"alerts: a train's money of today: kept in a save {kept}, a save from before loads {old}, a new day starts at € {tr.Today:0}");
		}
		// a new player: nothing there, then a train falls: the pill, a click, the note, its button; the same with N and the D-pad; put away, saved, brought back
		{
			var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First(); var tr = TR.List[0]; ui.CloseSheet(); await Frames(3); Clock.Speed = 1; await Frames(40); bool quiet = !ui.AlertPill.Visible; Trains.DerailOn = false;
			void Fall() { tr.Derailed = 1; tr.DerailT = 1; tr.V = 0; TR.Place(tr); } int t0 = ui.AlertTicks; Fall(); ulong ms = Time.GetTicksMsec(); while (!ui.AlertPill.Visible && Time.GetTicksMsec() - ms < 10000) await Frames(1); float took = (Time.GetTicksMsec() - ms) / 1000f; bool shows = ui.AlertPill.Visible && ui.AlertPill.Text == "⚠ 1" && ui.AlertTicks == t0 + 1;
			var r = ui.AlertPill.GetGlobalRect(); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = r.GetCenter(), GlobalPosition = r.GetCenter() }); await Frames(3); }
			bool goes = ui.AlertNote != null && ui.CardNode != null && Cam.Follow != null && Cam.Dist <= 160; Button Bt(string s) => ui.AlertNote?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(s)); var nr = ui.AlertNote?.GetGlobalRect() ?? default; bool inside = nr.Size.X > 100 && nr.Position.X >= 0 && nr.End.X <= 1280 && nr.End.Y <= 800 && !nr.Intersects(ui.AlertPill.GetGlobalRect());
			Bt("Rerail")?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool solved = tr.Derailed == 0 && ui.AlertNote == null && !ui.AlertPill.Visible;
			Check(quiet && shows && goes && inside && solved, $"alerts: no pill when all is well {quiet}; the pill after {took:0.0} s with one tick {shows}; a click goes there with a note {goes}, in sight {inside}; its button solves it and both go {solved}");
			bool N1() => ui.OnKey(new InputEventKey { Keycode = Key.N, Pressed = true }); Fall(); World.Money.Cash = -5e6f; /* (so deep that no ticket sold meanwhile pays it off) */ ui.DismissCard(); N1(); string k1 = ui.AlertAt; N1(); string k2 = ui.AlertAt; N1(); string k3 = ui.AlertAt; pd.Press(JoyButton.DpadLeft); string k4 = ui.AlertAt; bool turns = k1 == "money" && k2 == "derailed:" + tr.Id && k3 == k1 && k4 == k2;
			Bt("Not again")?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); bool away = AL.List.Count == 1 && AL.Away == 1 && ui.AlertNote == null; var js = System.Text.Json.JsonSerializer.Serialize(Capture(), Saves.Opt); var d2 = System.Text.Json.JsonSerializer.Deserialize<SaveData>(js, Saves.Opt); int id0 = tr.Id; tr.Id = 777; AL.Load(d2.Muted); AL.Step(0); bool saved = AL.Muted.Contains("derailed:777") && AL.List.Count == 1; AL.Load(null); AL.Step(0); bool before = AL.List.Count == 2; tr.Id = id0; AL.Load(null); AL.Step(0); AL.Muted.Add("derailed:" + id0);
			ui.ShowMessages(); await Frames(4); bool listed = ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Count(q => q.Text == "Go there") == 1; ui.PressSheet("Show again"); await Frames(4); bool back = AL.Muted.Count == 0 && ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Count(q => q.Text == "Go there") == 2; ui.CloseSheet();
			World.Money.Cash = 50000; TR.Rerail(tr); bool says = pd.Press(JoyButton.DpadLeft) && ui.AlertNote == null && !ui.AlertPill.Visible;
			Check(turns && away && saved && before && listed && back && says, $"alerts: N and D-pad ◀ go round the cases {turns}; put away {away}, in the save by the train's place {saved}, a save without it shows all {before}; Company → Messages lists them {listed} and brings back {back}; with nothing wrong it says so {says}");
			Pad.Active = false; var tk = Sfx.Tick().Data; int peak = 0; for (int i = 0; i + 1 < tk.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(tk, i))); Check(peak is > 2000 and < 14000, $"alerts: the tick is soft ({peak / 327.68:0} % at -16 dB)");
		}
		// forty trains
		{
			Clock.Speed = 0; Crowd(TR.List[0].Head, 39); foreach (var t in TR.List) if (t.Pose.Length == 0) TR.Place(t); var bad1 = TR.List[33]; bad1.Derailed = 1; bad1.DerailT = 1; TR.List[20].Today = 99999; AL.Step(0);
			List<Button> Rows() => ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.HasMeta("trainrow")).ToList(); var seen = new HashSet<int>(); ui.ShowTrains(); await Frames(4); int pages = 0; bool first = (int)Rows()[0].GetMeta("trainrow") == bad1.Id; bool Order() => TR.List.Count(t => AL.State(t) == 2) is var k && ui.TrainOrder().Take(k).All(t => AL.State(t) == 2);
			first &= Order(); for (; pages < 9; pages++) { foreach (var b in Rows()) seen.Add((int)b.GetMeta("trainrow")); var nx = ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Next"); if (nx.Disabled) break; nx.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); }
			var names = ui.TrainOrder().Where(t => AL.State(t) != 2).Select(t => t.Name).ToList(); bool nm = names.IndexOf("Train 3") is >= 0 and var i3 && names.IndexOf("Train 12") > i3; ui.PressSheet("Today's money"); await Frames(3); bool rich = ui.TrainOrder().First(t => AL.State(t) != 2) == TR.List[20] && Order();
			var big = Rows().First(b => (int)b.GetMeta("trainrow") == TR.List[20].Id); big.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool card = !ui.SheetOpen && ui.CardNode != null && Cam.Follow != null; ui.ShowTrains(); ui.PressSheet("Name"); ui.CloseSheet(); ui.DismissCard();
			double msT = 0; for (int i = 0; i < 300; i++) { ulong u = Time.GetTicksUsec(); AL.Step(0.1f); msT += (Time.GetTicksUsec() - u) / 1000.0; } msT /= 300;
			Check(seen.Count == 40 && pages == 3 && first && nm && rich && card && msT < 1, $"alerts: the list holds {seen.Count} trains on {pages + 1} pages, problems first {first}, Train 3 before Train 12 {nm}, by money {rich}, a press opens the card {card}; looking round costs {msT:0.000} ms a step");
		}
		foreach (var q in vil0) (q.v.Gp, q.v.Trans, q.v.Level, q.v.NextTry) = (q.Gp, q.Trans, q.Level, q.NextTry);
		Trains.WearOn = wear0; Trains.DerailOn = der0; TR.List.Clear(); undoLine(); N.Stations.Clear(); N.Stations.AddRange(st0); N.ClearRouting(); TR.List.AddRange(had); AL.Load(null); foreach (var k in muted0) AL.Muted.Add(k); World.Money.Cash = cash0; World.Money.Baseline(N, TR);
		Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; Clock.Speed = speed0; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; Cam.Follow = null; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
