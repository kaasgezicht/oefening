using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Self-test "sheets" (plan step I1): every main sheet and tab at 1280 × 800 with the Deck's text size: none scrolls, no text is cut, the
// D-pad reaches every control, and everything the old menus had is still there. The new-game screen follows in step I5.
public partial class Main
{
	async System.Threading.Tasks.Task TestSheets(Action<bool, string> Check)
	{
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D);
		var M = World.Money; double cash = M.Cash; var own0 = World.Store.Owned.ToList(); var msg0 = ui.Messages.ToList(); var books0 = World.Ledger.Books.ToDictionary(q => q.Key, q => q.Value); var recent0 = M.Recent.ToList(); int speed0 = Clock.Speed;
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Clock.Speed = 0; Guide = false; Pad.Active = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); await Frames(3);
		// a game that has been played: messages, payments, thirty books
		for (int i = 0; i < 40; i++) ui.Messages.Add(($"Day {i / 4 + 1} · 1{i % 10}:20", i % 3 == 0 ? $"Train {i}: 64 passengers brought to Station Zonnedal aan Zee, a trip of 4,2 km" : "Game saved"));
		for (int i = 0; i < 30; i++) World.Ledger.Of("test" + i, $"Train {i + 100}", "train").Tot["inc"] = 1000 * i;
		M.Recent.Clear(); for (int i = 0; i < 12; i++) M.Recent.Add((i % 2 == 0 ? 1234 * i : -5000 * i, "Passengers, Station Zonnedal"));
		M.Cash = 500000; World.Store.Owned.Clear(); World.Store.Owned.Add("heli");

		// a station with forty trains, all goods and a long name; the first of the list
		var undoLine = LineForTest(); var trains0 = World.Trains.List.ToList(); var st0 = World.Net.Stations.ToList(); var ln = World.Net.Segs.OrderByDescending(q => q.L).First(); World.Net.Stations.Clear(); var busy = World.Net.PlaceStation(new Station { Seg = ln.Id, T = ln.L / 2, Len = 44, Name = "" }); World.Trains.Rename(busy, "Zonnedal aan Zee Centraal");
		for (int i = 0; i < 40; i++) World.Trains.List.Add(new Train { Id = 9000 + i, Name = $"De Vliegende Hollander {i}", Head = new TPos { Sid = ln.Id, T = 30 }, Veh = new() { Veh.Loco01(), Veh.Tender01(), Veh.Coach(0), Veh.Wagon("mail") } }); World.Trains.Stock[busy.Id] = new() { ["produce"] = 20, ["mail"] = 30, ["grain"] = 60, ["wood"] = 9 };
		IEnumerable<Control> In<T>() => ui.SheetNode.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c is T && c.IsVisibleInTree());
		string Said(Control c) => c switch { Button b => b.Text, Label l => l.Text, _ => "" };
		List<Control> Stops() => In<Control>().Where(c => c.FocusMode == Control.FocusModeEnum.All && c is BaseButton or Godot.Range or LineEdit).ToList();
		// from the control that gets the focus first, only by D-pad steps (left and right on a slider move the slider)
		int Unreached(out string which)
		{
			var L = Stops(); which = ""; if (L.Count == 0) return 0; var seen = new HashSet<Control> { L[0] }; var todo = new Queue<Control>(seen);
			while (todo.Count > 0) { var c = todo.Dequeue(); foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom }) { if (c is Godot.Range && (side is Side.Left or Side.Right)) continue; if (c.FindValidFocusNeighbor(side) is { } n && ui.SheetNode.IsAncestorOf(n) && seen.Add(n)) todo.Enqueue(n); } }
			var miss = L.Where(c => !seen.Contains(c)).ToList(); which = string.Join(", ", miss.Take(4).Select(c => c.GetType().Name + " " + Said(c))); return miss.Count;
		}
		var sheets = new[] { "menu", "more", "update", "main", "load", "trains", "loco", "clock", "new", "details:Land", "details:Erosion", "details:Water", "details:Trees", "station", "village", "village:harbour", "vehicles", "vehicles:Staggerwing", "vehicles:DHC-2 Beaver", "settings:picture", "settings:light", "settings:speed", "settings:play", "settings:sound", "settings:screen", "music:Fantasy", "music:Chopin", "music:Yours", "company:overview", "company:goals", "company:money", "company:stats", "company:messages" }
			.Concat(World.Coast?.On == true ? new[] { "company:catch", "museum" } : Array.Empty<string>()).Concat(Keymap.Situations.Select(q => "help:" + q.id)).ToArray();
		// a museum with a button in every place, in the harbour village whose sheet is opened too
		var stock0 = World.Dive?.Stock.ToList(); Farms.Site mu = null; if (World.Coast?.On == true && World.Coast.H.FirstOrDefault(h => h.V != null)?.V is { } mv) { World.Farms.Sites.Add(mu = new Farms.Site { Kind = "museum", V = mv, X = mv.X, Z = mv.Z, Y = World.T.SampleH(mv.X, mv.Z) }); World.Dive.Stock.AddRange(Museum.All.Select(f => f.Id)); }
		var bad = new List<string>(); var words = new HashSet<string>(); float full = 0; string fullest = ""; int stops = 0, over0 = ui.SheetOverflow;
		foreach (var name in sheets)
		{
			ui.CloseSheet(); ui.Open(name); await Frames(5); if (!ui.SheetOpen) { bad.Add(name + " does not open"); continue; }
			foreach (var c in In<Control>()) if (Said(c) != "") words.Add(Said(c)); foreach (var o in In<OptionButton>().Cast<OptionButton>()) for (int i = 0; i < o.ItemCount; i++) words.Add(o.GetItemText(i));
			var sc = (ScrollContainer)In<ScrollContainer>().First(); var bar = sc.GetVScrollBar(); var panel = ui.SheetNode.GetChildren().OfType<PanelContainer>().First(); var pr = panel.GetGlobalRect();
			if (bar.MaxValue > bar.Page + 1) bad.Add($"{name} scrolls ({bar.MaxValue:0} in {bar.Page:0})");
			if (pr.Position.X < 0 || pr.Position.Y < 0 || pr.End.X > 1281 || pr.End.Y > 801) bad.Add($"{name} leaves the screen ({pr})"); if (pr.Size.Y > full) { full = pr.Size.Y; fullest = name; }
			foreach (var c in In<Control>().Where(c => c is Label or Button))
			{
				var r = c.GetGlobalRect(); if (r.End.X > pr.End.X + 1 || r.Position.X < pr.Position.X - 1) bad.Add($"{name}: \"{Said(c)}\" sticks out");
				if (c is Label l && l.Text != "" && (l.GetVisibleLineCount() < l.GetLineCount() && l.MaxLinesVisible < 0 || l.AutowrapMode == TextServer.AutowrapMode.Off && l.GetMinimumSize().X > l.Size.X + 1)) bad.Add($"{name}: \"{l.Text}\" is cut");
				if (c is Label lw && lw.Text.Length > 6 && lw.AutowrapMode != TextServer.AutowrapMode.Off && lw.Size.X < 60) bad.Add($"{name}: \"{lw.Text}\" is squeezed to {lw.Size.X:0} px");
			}
			stops += Stops().Count; int n = Unreached(out var which); if (n > 0) bad.Add($"{name}: the D-pad misses {n} ({which})");
		}
		if (mu != null) { ui.CloseSheet(); World.Farms.Sites.Remove(mu); World.Dive.Stock.Clear(); World.Dive.Stock.AddRange(stock0); }
		Check(bad.Count == 0 && ui.SheetOverflow == over0, $"sheets: {sheets.Length} sheets and tabs at 1280 × 800 (text × {ui.S:0.00}) fit without scrolling, the tallest {full:0} px ({fullest}); no text cut; the D-pad reaches all {stops} controls{(bad.Count > 0 ? ": BAD " + string.Join("; ", bad.Take(12)) : "")}");

		// what the old menus had (22 Dec 2026), word for word
		var old = ("Resume|Help: keys and buttons|Save game|Load game|Settings|Report a problem|Debug log|Check for update|Main menu (saves first)|New game|Low|Medium|High|Ultra|Steam Deck|Shadow quality|Ambient occlusion (shade in corners and under things)|Bounced light, screen space (SSIL)|" +
			"Bounced light, whole world (SDFGI: heavy)|Sun rays in the haze (volumetric fog)|Reflections (water, wet ground)|Rendering resolution|Shadows|Shadow distance|Trees and rocks drawn up to|Model detail|Tall grass|Tides (the sea rises and falls twice a day)|Boat's bridge sways with the waves|Full screen (F11)|" +
			"Town names|Badge size|Badges shown up to|Size (hamlet, village, town)|Number of houses|Growth points (toward the next size)|People carried by train|Volume|Music|Chopin|Music volume|Sounds of the world (birds, wind, rain, water)|Text size|Apply text size|Frames per second in the bar|" +
			"Performance measurements (with a copy button)|Train sounds|Track wear|Derail when|Curve speed tolerance|Steepest grade|Tightest curve|Day clock speed|Time of day|Season|Weather|Winter|Changing (auto)|Borrow|Repay|Free building|Track costs|Income|Spending|Profit|This year|In all|" +
			"Fishing boat|Staggerwing|DHC-2 Beaver|Rescue helicopter|Canadair CL-415|Lakes, the sea and airstrips|Buy for").Split('|').Concat(Speed.All.Select(c => c.Name)).Concat(Speed.All.Select(c => c.Loses));
		if (World.Coast?.On == true) old = old.Append("catches sold"); else old = old.Where(w => w != "Fishing boat");
		var lost = old.Where(o => !words.Any(w => w.Contains(o))).ToList(); Check(lost.Count == 0, $"sheets: all {old.Count()} things of the old menus are still there{(lost.Count > 0 ? ": LOST " + string.Join(", ", lost) : "")}");

		// tabs with LB/RB and , . all the way round; the controller's place is kept and can be seen
		{
			Pad.Active = true; var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First(); string seen = ""; ui.Open("settings:picture"); await Frames(3); int n = ui.SheetTabs.Count();
			for (int i = 0; i < n; i++) { pd.Press(JoyButton.RightShoulder); await Frames(3); seen += ui.SheetTab + (GetViewport().GuiGetFocusOwner() is Button { ButtonPressed: true } ? " " : "! "); }
			bool round = seen == "speed play sound screen picture "; pd.Press(JoyButton.LeftShoulder); round &= ui.SheetTab == "screen"; ui.OnKey(new InputEventKey { Keycode = Key.Period, Pressed = true }); round &= ui.SheetTab == "picture"; await Frames(3);
			// pressing a button that draws the sheet again
			ui.Open("company:money"); await Frames(3); M.Loan = 0; var bo = (Button)In<Button>().First(q => Said(q).StartsWith("Borrow")); bo.GrabFocus(); bo.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool kept = GetViewport().GuiGetFocusOwner() is Button { Text: var bt } && bt.StartsWith("Borrow") && M.Loan > 0; M.Repay();
			bool ring = ui.SheetNode.GetThemeStylebox("focus", "Button") is StyleBoxFlat { BorderWidthTop: > 1 } && ui.SheetNode.GetThemeStylebox("focus", "HSlider") is StyleBoxFlat;
			Check(round && kept && ring, $"sheets: RB goes round the tabs ({seen.Trim()}), LB and . too {round}; the place is kept when a sheet is drawn again {kept}, and it has a ring {ring}");
			Pad.Active = false; await Frames(2);
		}
		// buying: too dear is grey and says how much is missing; what is bought moves up and can be taken; long lists have pages
		{
			M.Free = false; M.Cash = 500000; ui.Open("vehicles"); await Frames(2); var bs = In<Button>().Cast<Button>().ToList(); bool dear = bs.Any(q => q.Disabled && q.Text == $"€ {Money.F(700000)} short"), can = bs.Any(q => !q.Disabled && q.Text.StartsWith("Buy for")); int takes = bs.Count(q => q.Text == "Take it");
			bs.First(q => !q.Disabled && q.Text.StartsWith("Buy for")).EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); bs = In<Button>().Cast<Button>().ToList(); bool got = World.Store.Has("beaver") && M.Cash == 50000 && bs.Count(q => q.Text == "Take it") == takes + 1;
			ui.Open("vehicles"); await Frames(1); var all = In<Label>().Select(Said).ToList(); int iB = all.IndexOf("DHC-2 Beaver"), iC = all.IndexOf("Canadair CL-415"); got &= iB < iC;
			var take = In<Button>().Cast<Button>().Where(q => q.Text == "Take it").ToList(); take[World.Coast?.On == true && World.Coast.H.Count > 0 ? 1 : 0].EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool flies = World.Plane.On && World.Plane.K == Plane.Stag && !ui.SheetOpen; ui.LeavePlane(); await Frames(2);
			ui.Open("company:messages"); await Frames(2); string first = Said(In<Label>().First(q => Said(q).Contains(" · "))); ((Button)In<Button>().First(q => Said(q) == "Older")).EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); bool older = !In<Label>().Any(q => Said(q) == first) && In<Label>().Any(q => Said(q) == "2 of 4" || Said(q).StartsWith("2 of"));
			Check(dear && can && got && flies && older, $"sheets: too dear is grey with what is missing {dear}, the rest can be bought {can}; bought is yours and moves up {got}; \"Take it\" flies {flies}; older messages on the next page {older}");
		}
		// as a player with a controller does it, with real button events: ✚▶, down to a vehicle, A: it flies; ✚▲ the company, B closes it
		{
			ui.CloseSheet(); await Frames(2); async System.Threading.Tasks.Task Push(JoyButton j) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = true, Device = 0 }); await Frames(3); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = false, Device = 0 }); await Frames(3); }
			await Push(JoyButton.DpadRight); bool open = ui.SheetTitle == "Vehicles"; string way = ""; int k = 0; for (; k < 8 && !(GetViewport().GuiGetFocusOwner() is Button { Text: "Take it" }); k++) { await Push(JoyButton.DpadDown); way += Said(GetViewport().GuiGetFocusOwner()) + ", "; }
			await Push(JoyButton.A); await Frames(3); bool off = !ui.SheetOpen && (World.Plane.On || World.Fishing.Drv != null); if (World.Plane.On) ui.LeavePlane(); if (World.Fishing.Drv != null) ui.LeaveBoat(); await Frames(2);
			await Push(JoyButton.DpadUp); bool comp = ui.SheetTitle == "Company" && ui.SheetTab == "overview"; await Push(JoyButton.RightShoulder); comp &= ui.SheetTab == "goals"; await Push(JoyButton.RightShoulder); comp &= ui.SheetTab == "money"; await Push(JoyButton.B); bool shut = !ui.SheetOpen; InGame = false; ui.ShowMainMenu(); ui.ShowSettings(ui.ShowMainMenu, "picture"); await Frames(2); await Push(JoyButton.RightShoulder); bool front = ui.SheetTab == "speed"; await Push(JoyButton.B); front &= ui.SheetTitle == "Trein"; InGame = true; ui.CloseSheet(); Pad.Active = false; await Frames(2);
			Check(open && k < 3 && off && comp && shut && front, $"sheets: with the controller: the vehicles open {open}, {k} steps to \"Take it\" ({way.TrimEnd(' ', ',')}), away {off}; the company {comp}, B closes {shut}; the same before a game {front}");
		}
		// another text size and another window while flying: the bar, the compass and the aircraft's card are made again
		{
			ui.Fly(Plane.Stag); await Frames(3); Settings.D.TextSize = 1.2f; ui.Rebuild(); win.Size = new Vector2I(1000, 700); await Frames(4); win.Size = new Vector2I(1280, 800); await Frames(4); var cs = GetTree().Root.FindChildren("*", "", true, false).OfType<Ui.CompassTape>().Where(t => t.IsVisibleInTree()).ToList(); bool land = ui.GetChild(ui.GetChildCount() - 1).FindChildren("*", "Button", true, false).OfType<Button>().Any(q => q.Text == "Land / leave");
			ui.LeavePlane(); Settings.D.TextSize = 1; ui.Rebuild(); await Frames(3); Check(cs.Count == 1 && land, $"sheets: after another text size in flight the compass ({cs.Count}) and the aircraft's card ({land}) are there again");
		}
		// the first steps stay in sight beside a sheet and can still be pressed
		{
			ui.CloseSheet(); Guide = true; ui.GuideSoon(); await Frames(4); var card = ui.GuideCard; bool there = card != null; ui.Open("trains"); await Frames(4); card = ui.GuideCard; var pn = ui.SheetNode.GetChildren().OfType<PanelContainer>().First().GetGlobalRect();
			bool beside = there && card != null && !card.GetGlobalRect().Intersects(pn) && pn.End.X <= 1280 && card.GetParent() == ui.SheetNode.GetParent() && card.GetIndex() > ui.SheetNode.GetIndex(); ui.CloseSheet(); await Frames(2); bool home = ui.GuideCard != null && ui.GuideCard.GetParent() != ui.GetChild(0); Guide = false; await Frames(3);
			Check(beside && home, $"sheets: the first steps beside the open sheet {beside}, and back in their place {home}");
		}
		World.Trains.List.Clear(); World.Trains.List.AddRange(trains0); World.Net.Stations.Clear(); World.Net.Stations.AddRange(st0); undoLine(); World.Net.RaiseChanged();
		ui.CloseSheet(); foreach (var k in World.Ledger.Books.Keys.Where(k => !books0.ContainsKey(k)).ToList()) World.Ledger.Books.Remove(k);
		M.Cash = cash; M.Recent.Clear(); M.Recent.AddRange(recent0); World.Store.Owned.Clear(); foreach (var o in own0) World.Store.Owned.Add(o); ui.Messages.Clear(); ui.Messages.AddRange(msg0); Settings.D = Settings.Parse(set0); Clock.Speed = speed0; Guide = guide0; Pad.Active = pad0;
		win.Size = size0; await Frames(3); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
