using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step I2, stations: the scenario --build=station-sheet (--view=before|light|sheet|name) and the self-test "station-sheet".
public partial class Main
{
	/// two stations on a line, one by the village, and a train that has run a while. --view: light = the pointer on the station (default: its sheet)
	async System.Threading.Tasks.Task StationScene(Seg s1, Seg s2)
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "sheet"; var N = World.Net; var T = World.Trains; CloseBuild(); Settings.D.StationNames = true;
		var a = N.PlaceStation(new Station { Seg = s1.Id, T = s1.L / 2, Len = 44 }); var c = N.PlaceStation(new Station { Seg = s2.Id, T = s2.L / 2, Len = 44 }); await Frames(20);
		T.AddAt(a, 2, null, out _); T.Rename(a, "Wolkentop Zuid"); for (int i = 0; i < 9000; i++) { T.Step(0.1); if (i > 6000 && T.List[0].Status.StartsWith("Running")) break; } T.Waiting[a.Id] = 13; foreach (var s in T.Stock[a.Id].Keys.ToList()) T.Stock[a.Id][s] = 17;
		var f = N.StationFrame(a).Value; Cam.Goal = null; Cam.Follow = null; Cam.Target = f * new Vector3(0, 2, 5); Cam.Dist = 150; Cam.Pitch = 0.5f; Cam.Yaw = MathF.Atan2(-f.Basis.Z.X, -f.Basis.Z.Z) + 0.5f; Clock.Speed = 0; ui.ShowHud(true); await Frames(30);
		if (view == "light") { ui.PointAt(Cam.Unproject(f * new Vector3(-2, 5, 5))); await Frames(12); }
		if (view == "train") { SetProcess(true); ui.PointAt(Cam.Unproject(T.List[0].Pose[1].Origin + Vector3.Up * 2)); await Frames(12); }
		if (view == "sheet") ui.ShowStation(a); if (view == "name") { ui.ShowStation(a); await Frames(3); ui.PressSheet("Name"); }
		await Frames(30); Log.Info($"station scene: {a.Name}, {T.List[0].Name} {T.List[0].Status}, lit {ui.Lit}, tip {ui.LitText}, next {T.NextCall(T.List[0], a):0} s");
	}

	/// some track to test on when the world has none; gives back what takes it up again
	Action LineForTest()
	{
		var N = World.Net; if (N.Segs.Count > 0) return () => { }; var c = Cam.Target;
		for (int a = 0; a < 16 && N.Segs.Count == 0; a++) World.DemoLine(c.X, c.Z, Math.Clamp(c.X + MathF.Cos(a * 0.4f) * 900, 200, World.T.W - 200), Math.Clamp(c.Z + MathF.Sin(a * 0.4f) * 900, 200, World.T.W - 200));
		World.Money.Baseline(N, World.Trains); return () => { N.Stations.Clear(); N.Signals.Clear(); N.Segs.Clear(); N.Nodes.Clear(); N.RaiseChanged(); World.Money.Baseline(N, World.Trains); };
	}

	async System.Threading.Tasks.Task TestStations(Action<bool, string> Check)
	{
		// when the next train comes: what the sheet promises against what then happens, on made-up lines without other trains in the way
		foreach (var (what, xs, orders, every) in new (string, float[], int[], int)[] { ("calls everywhere", new[] { 60f, 900f, 1940f }, null, 0), ("with orders", new[] { 60f, 900f, 1940f }, new[] { 2, 0 }, 0), ("on a timetable", new[] { 60f, 900f, 1940f }, new[] { 0, 1, 2 }, 30), ("stations halfway", new[] { 500f, 1300f }, null, 0) })
		{
			var (n, T) = PassingLine(2000, new[] { (1000f, 1300f) }, xs, false); double now = 600; T.MinuteOfDay = () => (float)(now % 1440); T.TimeSpeed = () => 30; var tr = T.Add(new Vector3(300, 0, 0), 2); if (orders != null) tr.Orders = orders.Select(i => n.Stations[i].Id).ToList(); tr.Interval = every;
			var asked = new List<(int st, double at, double says)>(); double worst = 0; int heard = 0; string bad = ""; var inAt = new HashSet<int>();
			for (int i = 0; i < 24000; i++)
			{
				if (i % 700 == 350 && i < 16000) foreach (var st in n.Stations) { if (T.NextCall(tr, st) is { } q) { if (q > 0) asked.Add((st.Id, i * 0.1, q)); } else if (orders == null || orders.Contains(n.Stations.IndexOf(st))) bad += $" none for {st.Name} at {i / 10} s;"; }
				T.Step(0.1); now += 0.05;
				if (tr.Arrived && tr.NextStation != null) { foreach (var a in asked.Where(a => a.st == tr.NextStation.Id).ToList()) { double real = i * 0.1 - a.at, wrong = Math.Abs(real - a.says); heard++; worst = Math.Max(worst, wrong); if (wrong > 15 + real * 0.12) bad += $" {tr.NextStation.Name} said {a.says:0}, came after {real:0} s;"; asked.Remove(a); } }
			}
			bool never = orders == null || orders.Length == 3 || T.NextCall(tr, n.Stations[1]) == null; tr.Auto = false; never &= T.NextCall(tr, n.Stations[0]) == null;
			Check(bad == "" && heard > 20 && asked.Count == 0 && never, $"station-sheet: {what}: {heard} times asked when the train comes, at most {worst:0} s off{bad[..Math.Min(bad.Length, 300)]}; a train that doesn't call is not promised {never}");
		}

		// in the game, as a player: click the station, buy a train there, wait for its first money, give it a name
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); int speed0 = Clock.Speed;
		var N = World.Net; var TR = World.Trains; var M = World.Money; double cash0 = M.Cash, loan0 = M.Loan; var trains0 = TR.List.ToList(); TR.List.Clear(); var had = N.Stations.ToList(); N.Stations.Clear(); Settings.D.StationNames = true; Clock.Speed = 0; Guide = false; Pad.Active = false; M.Cash = 400000;
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); CloseSheets(); await Frames(3); void CloseSheets() { ui.CloseSheet(); ui.CloseCard(); }
		var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); float tA = line.L * 0.5f; var fw = N.Advance(line, tA, 1, 260); if (fw.blocked) fw = N.Advance(line, tA, 1, -260);
		var A = N.PlaceStation(new Station { Seg = line.Id, T = tA, Len = 44 }); var B = N.PlaceStation(new Station { Seg = fw.seg.Id, T = fw.t, Len = 44 }); M.Baseline(N, TR); await Frames(3);
		var f = N.StationFrame(A).Value; void Look(float dist) { Cam.Goal = null; Cam.Follow = null; Cam.Cab = null; Cam.Target = f * new Vector3(-2, 4, 9); Cam.Dist = dist; Cam.Pitch = 0.6f; Cam.Yaw = MathF.Atan2(-f.Basis.Z.X, -f.Basis.Z.Z) + 0.4f; }
		async System.Threading.Tasks.Task Click(Vector2 p) { Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = new Vector2(9, 9) }); await Frames(2); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(1); } await Frames(3); }
		async System.Threading.Tasks.Task Push(JoyButton j) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(3); } }
		string Page() => string.Join("|", ui.SheetNode?.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text) ?? Array.Empty<string>());

		string took = ""; foreach (var (what, at, dist) in new[] { ("building", new Vector3(-2, 4, 9), 120f), ("platform", new Vector3(17, 1, 4), 120f), ("name", World.StationsView.BoardAt(A) - f.Origin, 150f), ("far away", new Vector3(0, 1, 4), 900f) })
		{
			Look(dist); await Frames(4); await Click(Cam.Unproject(what == "name" ? World.StationsView.BoardAt(A) : f * at)); took += ui.SheetStation?.Id == A.Id ? "" : what + " "; CloseSheets(); await Frames(2);
		}
		Look(120); await Frames(4); await Click(Cam.Unproject(f * new Vector3(0, 0, 60))); bool ground = ui.SheetStation == null; CloseSheets();
		Check(took == "" && ground, $"station-sheet: a click on the building, a platform, the name, and from 900 m opens it{(took == "" ? "" : ": NOT " + took)}; beside it doesn't {ground}");
		ui.PointAt(Cam.Unproject(f * new Vector3(-2, 4, 9))); await Frames(14); bool shines = World.StationsView.IsLit(A) && !World.StationsView.IsLit(B) && ui.LitText?.StartsWith(A.Name) == true; ui.PointAt(new Vector2(640, 780)); await Frames(14); bool off = !World.StationsView.IsLit(A) && ui.LitText == null; ui.PointAt(new Vector2(-1, -1));

		// with the controller: the crosshair on it, A opens it, down to "New train here" and A: a train stands at the platform
		Look(120); Pad.Active = true; await Frames(14); shines &= World.StationsView.IsLit(A); await Push(JoyButton.A); await Frames(3); bool opened = ui.SheetStation?.Id == A.Id; int k = 0; for (; k < 14 && !(GetViewport().GuiGetFocusOwner() is Button { Text: var t1 } && t1.StartsWith("+ New train")); k++) await Push(k == 0 ? JoyButton.DpadRight : JoyButton.DpadDown);
		double c0 = M.Cash; await Push(JoyButton.A); await Frames(2); var tr1 = TR.List.FirstOrDefault(); bool bought = TR.List.Count == 1 && !ui.SheetOpen && ui.Selected == tr1 && Math.Abs(M.Cash - (c0 - Money.TrainPrice(tr1.Veh.Count))) < 1; if (tr1 != null) TR.Step(0.1); TR.Waiting[A.Id] = 0; bool stands = tr1?.Status.StartsWith("At " + A.Name) == true && TR.StationUnder(tr1) == A && TR.NextCall(tr1, A) == 0;
		Check(shines && off, $"station-sheet: it lights up with its name under the pointer and the crosshair {shines}, and goes out again {off}"); Pad.Active = false;
		Check(opened && bought && stands, $"station-sheet: with the controller: A opens it {opened}, {k} steps to \"New train here\", bought and paid {bought}, it stands at the platform ({tr1?.Status}) {stands}");
		string why = null; bool refused = TR.AddAt(A, 3, null, out why) == null && why.Contains("Another train");
		Check(refused, $"station-sheet: no second train on top of it: \"{why}\"");

		// the numbers on the sheet are the simulation's
		if (tr1 != null)
		{
			var got = new Dictionary<int, double>(); void Paid(Train t, double v, string at) { var s = N.Stations.First(q => q.Name == at); got[s.Id] = got.GetValueOrDefault(s.Id) + v; } TR.Paid += Paid; double inc0 = M.IncToday; TR.Waiting[A.Id] = 30; TR.Waiting[B.Id] = 25; for (int i = 0; i < 30000 && got.Count < 2; i++) TR.Step(0.1);
			ui.ShowStation(A); await Frames(2); string pg = Page(); var (n, cap, goods) = TR.WaitingAt(A); bool same = pg.Contains($"{n:0} passenger") && n == MathF.Floor(TR.Waiting[A.Id]) && goods.All(g => pg.Contains($"{g.t:0} t (room")) && pg.Contains($"Today € {Money.F(got.GetValueOrDefault(A.Id))} · yesterday € 0") && pg.Contains($"{tr1.Name}: ");
			TR.Waiting[A.Id] = 7.4f; ui.RefreshLive(); same &= Page().Contains("7 passengers"); bool sums = got.Count == 2 && Math.Abs(M.IncToday - inc0 - got.Values.Sum()) < 0.5 && got.All(g => TR.Earned(N.Stations.First(s => s.Id == g.Key)).today == g.Value);
			TR.NewDay(); ui.RefreshLive(); bool next = Page().Contains($"Today € 0 · yesterday € {Money.F(got.GetValueOrDefault(A.Id))}"); TR.Paid -= Paid;
			Check(same && sums && next, $"station-sheet: people, goods, money on the sheet as in the simulation {same}; per station it adds up to what came in ({string.Join(" + ", got.Values.Select(Money.F))}) {sums}; tomorrow it is yesterday's {next}");

			// a name: typed, made up, kept through undo and a saved game; the train too
			ui.PressSheet("Name"); await Frames(3); var ed = ui.SheetNode.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(); ed.Text = "  Uilen   hoek Noord  "; ed.EmitSignal(LineEdit.SignalName.TextSubmitted, ed.Text); await Frames(3); bool named = A.Name == "Uilen hoek Noord" && ui.SheetStation == A && ui.SheetTitle == A.Name;
			ui.PressSheet("Name"); await Frames(2); ui.PressSheet("Another idea"); ui.PressSheet("OK"); await Frames(2); bool idea = A.Name != "Uilen hoek Noord" && A.Name != B.Name && A.Name.Length > 2; TR.Rename(A, "Uilenhoek"); TR.Rename(tr1, "Night Owl"); World.StationsView.Names(); bool board = World.StationsView.BoardOf(A) == "Uilenhoek"; bool empty = !TR.Rename(A, "   ");
			N.PushUndo(); N.Undo(); A = N.Stations.First(s => s.Id == A.Id); bool undo = A.Name == "Uilenhoek"; var d = Saves.FromJson(Saves.ToJson(Capture())); bool kept = d.Stations.Any(s => s.Name == "Uilenhoek") && d.Trains.Any(t => t.Name == "Night Owl"); double y0 = TR.Earned(A).yesterday; TR.LoadStops(d.Stops); kept &= y0 > 0 && TR.Earned(A).yesterday == y0;
			TR.LoadStops(System.Text.Json.JsonSerializer.Deserialize<List<Trains.SavedStop>>($"[{{\"Id\":{A.Id},\"Waiting\":5,\"Produce\":3,\"Mail\":2}}]")); bool older = TR.Waiting[A.Id] == 5 && TR.Earned(A) == (0, 0) && TR.Stock[A.Id]["mail"] == 2;
			Check(named && idea && board && empty && undo && kept && older, $"station-sheet: a typed name {named}, a made-up one {idea}, on the board {board}, never empty {empty}, after undo {undo}, in a saved game with yesterday's money {kept}; a save from before it loads {older}");
		}
		CloseSheets(); N.Stations.Clear(); N.Stations.AddRange(had); TR.List.Clear(); undoLine(); TR.List.AddRange(trains0); M.Cash = cash0; M.Loan = loan0; N.RaiseChanged(); World.StationsView.Light(null);
		Settings.D = Settings.Parse(set0); (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; Clock.Speed = speed0; Guide = guide0; Pad.Active = pad0; win.Size = size0; await Frames(3); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
