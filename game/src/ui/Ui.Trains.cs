using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains in the interface:
// - the trains sheet: a new train on the track nearest the middle of the view (coaches or goods wagons), and every train on one line, problems first (Ui.Alerts.cs)
// - tapping a train in the world selects it: a card at the bottom with what it does, its speed, passengers and load, and Follow,
//   Cab (ride in the cab; drag to look around), Driver on/off (off: throttle, brake, forward/reverse and the whistle on the card),
//   Orders (the stations it calls at, and a timetable), Vehicles (add or take off coaches and wagons) and Sell
// - the money pill under the top bar: cash; tapping it shows the loan, today's and yesterday's sums and the latest payments
public partial class Ui
{
	int newCoaches = 3; string newKind = "coach", newLoco;   // (newLoco: null the black one)
	double trainsT;
	Train cardTrain; Control card; Label cardStatus, cardInfo, cardWhy; Button moneyPill;
	Vector2 tapAt; ulong tapFrame; ulong tapMs; bool tapDown;

	public void ShowTrains()
	{
		var T = main.World?.Trains; if (T == null) return;
		bool slim = guideCard != null; var page = Sheet("Trains", wide: slim ? 560 : 980); var (b, right) = slim ? (page, page) : Cols(page, 1.9f);   // (beside the card with the first steps)
		if (T.List.Count > 0) right.AddChild(Text("A new train where you look", 15, true));
		NewTrain(right, ShowTrains, (n, cars) => T.Add(main.Cam.Target, n, true, cars, newLoco));
		if (T.List.Count == 0) { b.AddChild(Text("No trains yet. Look at a piece of track and tap \"New train here\": the steam train drives itself, calls at every station and turns back at the end of the line. Tap a train to see it, ride along or drive it yourself.", 14)); return; }
		Al.Step(0); var so = Flow(b); so.AddChild(Text($"{Many(T.List.Count, "train")}, in order of", 13)); so.GetChild<Label>(0).AutowrapMode = TextServer.AutowrapMode.Off; so.GetChild<Label>(0).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		foreach (bool m in new[] { false, true }) { bool mm = m; var o = Btn(m ? "Today's money" : "Name", () => { byMoney = mm; listAt["trains"] = 0; ShowTrains(); }, small: true, wrap: false); SlimButton(o, byMoney == m, null); so.AddChild(o); }
		Paged(b, "trains", TrainOrder(), 10, t => TrainRow(b, t), ShowTrains);
		var worn = T.WornCost();
		if (Trains.WearOn && worn > 0) { right.AddChild(new HSeparator()); right.AddChild(Btn($"Repair worn track (€ {Money.F(worn)})", () => { int n = T.RepairAll(); Toast($"{n} pieces of track repaired"); ShowTrains(); }, small: true)); }
		LiveTick();
	}

	/// the two locomotives side by side; the green one leads to how you get it as long as it is not yours
	void LocoChoice(Container to, string now, Action<string> set, Action back, Container row = null)
	{
		bool own = main.World.Store.Has(Store.Green.Id); if (!own && now == "green") newLoco = now = null; var f = row ?? Flow(to);
		foreach (var k in LocoKind.All) { var id = k == LocoKind.Green ? "green" : null; bool there = id == null || own; var b = Btn(there ? k.Name : k.Name + " …", () => { if (there) set(id); else ShowGreen(back); }, small: true, wrap: false); b.ToggleMode = true; b.ButtonPressed = there && now == id; f.AddChild(b); }
		if (own && row == null) to.AddChild(Text(LocoKind.Of(now).Text, 13));
	}
	/// the green engine: what it is and the two ways to get it
	public void ShowGreen(Action back)
	{
		var W = main.World; var it = Store.Green; var b = Sheet(it.Name, onClose: back); b.AddChild(Text(it.Sub, 14, true)); b.AddChild(Preview(it.Model, 320, 180)); foreach (var s in it.Specs) b.AddChild(Text("• " + s, 13)); b.AddChild(Text(it.Desc, 13));
		if (W.Shop?.There == true) b.AddChild(Text($"{W.Shop.Pieces} of 4 pieces are ashore.", 13, true)); bool can = W.Money.Has(it.Price); var x = Btn(can ? $"Buy for € {Money.F(it.Price)}" : $"€ {Money.F(it.Price - W.Money.Cash)} short", () => { if (W.Store.Buy(it.Id)) { newLoco = "green"; back(); } }, primary: can); if (!can) Off(x); b.AddChild(x);
	}

	HBoxContainer Grp(Container r) { var g = new HBoxContainer(); g.AddThemeConstantOverride("separation", (int)(4 * S)); r.AddChild(g); return g; }

	HFlowContainer Flow(Container parent)
	{
		var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(6 * S)); r.AddThemeConstantOverride("v_separation", (int)(6 * S)); parent.AddChild(r); return r;
	}

	static string Consist(Train t)
	{
		int c = t.Veh.Count(v => v.Kind == "coach"), w = t.Veh.Count(v => v.Kind == "wagon");
		return c > 0 && w > 0 ? $"{c} coaches, {w} wagons" : w > 0 ? $"{w} wagons" : $"{c} coaches";
	}

	/// the leading vehicle's position (for following)
	/// the front of the train, between its last two simulation steps (they are 0.1 s apart: without this a followed train judders)
	Vector3? Lead(Train t)
	{
		if (main.World?.Trains?.List.Contains(t) != true || t.Pose.Length == 0) return null;
		var p = t.Pose[0].Origin; if (t.Prev.Length > 0 && t.Prev[0].Basis.X.LengthSquared() > 0.5f) p = t.Prev[0].Origin.Lerp(p, Math.Clamp(main.Clock.Alpha, 0, 1));
		return p + Vector3.Up * 2;
	}
	/// a train picked (clicked, Tab, the list): its card, and the camera rides along until it is panned away or the card closed
	public void SelectTrain(Train tr) { if (InCab) LeaveCab(); ShowCard(tr); main.Cam.Follow = () => Lead(tr); if (main.Cam.Dist > 160) main.Cam.Dist = 70; }
	/// the card closed by the player: the camera stays where it is
	public void DismissCard() { if (cardTrain != null && !InCab) main.Cam.Follow = null; CloseCard(); }

	static string Line(Train t)
	{
		string s = $"{t.Status} · {t.Kmh:0} km/h";
		if (t.Seats > 0) s += $" · {t.OnBoard}/{t.Seats} aboard";
		if (t.Goods) s += $" · {t.Veh.Where(v => v.Kind == "wagon").Sum(v => v.Load):0} t";
		return s;
	}

	/// called every frame: keeps the trains sheet, the card and the money pill current
	void TrainsTick(double delta)
	{
		if ((trainsT -= delta) > 0) return; trainsT = 0.5;
		if (sheet != null) LiveTick(); AlertsTick(); MapTick(); if (main.InGame && (mapSoon += 0.5) > 6) MapView.Prepare(main.World?.T);   // (the map's land is ready before it is asked for)
		if (moneyPill != null && main.World?.Money != null) { var m = main.World.Money; moneyPill.Text = $"€ {Money.F(m.Cash)}" + (m.Loan > 0 ? $"  (loan {Money.F(m.Loan)})" : "") + (m.Free ? "  · free building" : ""); }
		if (card != null && cardTrain != null)
		{
			if (main.World?.Trains?.List.Contains(cardTrain) != true) { CloseCard(); return; }
			if (cardDerailed != (cardTrain.Derailed != 0)) { ShowCard(cardTrain); return; }
			cardStatus.Text = Line(cardTrain) + (main.World.Trains.CurveWarning(cardTrain) is { } cw ? $" · {(cardTrain.Kmh > cw ? "⚠ too fast for the curve" : "curve")}: at most {MathF.Floor(cw):0} km/h" : "");
			var wait = main.World.Trains.WaitOf(cardTrain); cardWhy.Visible = wait != null; if (wait != null) cardWhy.Text = wait.Text + (wait.Advice != null ? " " + wait.Advice : "");
			var d = main.World.Trains.Dest(cardTrain);
			cardInfo.Text = (d != null ? $"Next: {d.Name}" : "No stations yet") + (cardTrain.Orders.Count > 0 ? $" · {cardTrain.Orders.Count} stops in its orders" : " · calls everywhere")
				+ (cardTrain.Interval > 0 ? $" · leaves every {cardTrain.Interval} min" : "") + $" · earned € {Money.F(cardTrain.Earned)}";
		}
	}

	// ---- tapping a train
	public override void _UnhandledInput(InputEvent e)
	{
		if (!main.InGame || sheet != null) return;
		Vector2? down = null, up = null;
		if (e is InputEventScreenTouch t && t.Index == 0) { if (t.Pressed) down = t.Position; else up = t.Position; }
		else if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !DisplayServer.IsTouchscreenAvailable()) { if (mb.Pressed) down = mb.Position; else up = mb.Position; }
		if (down != null) { tapAt = down.Value; tapMs = Time.GetTicksMsec(); tapFrame = Engine.GetProcessFrames(); tapDown = true; }
		if (up != null && tapDown)
		{
			tapDown = false;
			if (!main.Cam.Under && (Time.GetTicksMsec() - tapMs < 350 || Engine.GetProcessFrames() - tapFrame <= 4) && up.Value.DistanceTo(tapAt) < 14 * S && (main.Builder == null || !main.Builder.Active))
			{
				var hit = PickRail(up.Value);
				if (hit is Train tr) { SelectTrain(tr); GetViewport().SetInputAsHandled(); }
				else if (hit is Station st) { ShowStation(st); GetViewport().SetInputAsHandled(); }
				else if (PickMuseum(up.Value)) GetViewport().SetInputAsHandled();
				else if (PickBoat(up.Value)) GetViewport().SetInputAsHandled();
				else if (PickStation(up.Value) is { } near) { ShowStation(near); GetViewport().SetInputAsHandled(); }
				else { var v = PickVillage(up.Value); if (v != null) { ShowVillage(v); GetViewport().SetInputAsHandled(); } }
			}
		}
	}

	/// the train with a vehicle nearest the screen point (within a finger's width)
	public Train PickTrain(Vector2 at, float reach = 50)
	{
		var T = main.World?.Trains; var cam = GetViewport().GetCamera3D(); if (T == null || cam == null) return null;
		Train best = null; float bd = reach * S;
		foreach (var tr in T.List)
			foreach (var p in tr.Pose)
				foreach (var o in new[] { p.Origin + p.Basis.Y * 2, p.Origin + p.Basis.Y * 2 + p.Basis.X * 4, p.Origin + p.Basis.Y * 2 - p.Basis.X * 4 })
				{
					if (cam.IsPositionBehind(o - Origin.Shift)) continue;
					float d = cam.UnprojectPosition(o - Origin.Shift).DistanceTo(at); if (d < bd) { bd = d; best = tr; }
				}
		return best;
	}

	/// the village whose name (over its square) is nearest the screen point
	public Village PickVillage(Vector2 at)
	{
		var VL = main.World?.Villages; var cam = GetViewport().GetCamera3D(); if (VL == null || cam == null) return null;
		Village best = null; float bd = 60 * S;
		foreach (var v in VL.List)
			foreach (var y in new[] { 0f, 38f })
			{
				var o = new Vector3(v.X, main.World.T.SampleH(v.X, v.Z) + y, v.Z); if (cam.IsPositionBehind(o - Origin.Shift)) continue;
				float d = cam.UnprojectPosition(o - Origin.Shift).DistanceTo(at); if (d < bd) { bd = d; best = v; }
			}
		return best;
	}

	// ---- the train card
	public void ShowCard(Train tr)
	{
		CloseCard(); cardTrain = tr;
		var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets();
		var panel = new PanelContainer(); card = panel;
		panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(620 * S, vp.X - 20 * S);
		panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -8 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin;
		hud.AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		var head = new HBoxContainer(); col.AddChild(head);
		var name = Text($"{tr.Name} · {Consist(tr)}", 16, true); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; name.AutowrapMode = TextServer.AutowrapMode.Off; name.ClipText = true; head.AddChild(name);
		head.AddChild(Btn("✕", DismissCard, small: true));
		cardStatus = Text(Line(tr), 14); col.AddChild(cardStatus);
		cardWhy = Text("", 14, true); cardWhy.Visible = false; col.AddChild(cardWhy); cardInfo = Text("", 14); col.AddChild(cardInfo);
		var r = Flow(col);
		bool inCab = main.Cam.Cab != null;
		cardDerailed = tr.Derailed != 0; if (cardDerailed) r.AddChild(Btn("Rerail  " + Keymap.Tag("train.rerail"), () => RerailNow(), primary: true, small: true));
		r.AddChild(Btn("Follow", () => { LeaveCab(); main.Cam.Follow = () => Lead(tr); if (main.Cam.Dist > 160) main.Cam.Dist = 70; }, small: true));
		r.AddChild(Btn(inCab ? "Leave cab" : "Cab", () => { if (main.Cam.Cab != null) LeaveCab(); else EnterCab(tr); ShowCard(tr); }, small: true));
		r.AddChild(Btn(tr.Auto ? "Driver: on" : "Driver: off", () => { tr.Auto = !tr.Auto; if (!tr.Auto) { tr.Throttle = 0; tr.Brake = MathF.Abs(tr.V) < 0.5f ? 1 : 0; } ShowCard(tr); }, small: true));
		r.AddChild(Btn("Orders", () => ShowOrders(tr), small: true));
		r.AddChild(Btn("Vehicles", () => ShowVehicles(tr), small: true));
		r.AddChild(Btn("Name", () => ShowName("Name of this train", tr.Name, s => main.World.Trains.Rename(tr, s), now => main.World.Trains.Idea(tr, now), () => ShowCard(tr)), small: true));
		if (!tr.Auto)
		{
			// driving: throttle and brake sliders, direction, whistle
			var d = Flow(col);
			d.AddChild(Mini("Throttle", tr.Throttle, v => { tr.Throttle = v; if (v > 0) tr.Brake = 0; }));
			d.AddChild(Mini("Brake", tr.Brake, v => { tr.Brake = v; if (v > 0) tr.Throttle = 0; }));
			d.AddChild(Btn(tr.Rev > 0 ? "Forward ▸" : "◂ Reverse", () =>
			{
				if (MathF.Abs(tr.V) > 0.3f) { Toast("Stop the train before changing direction"); return; }
				tr.Rev = -tr.Rev; ShowCard(tr);
			}, small: true));
			d.AddChild(Btn("Whistle", () => main.World.Trains.Blow(tr), small: true));
		}
		trainsT = 0; TrainsTick(0);
	}

	Control Mini(string name, float value, Action<float> set)
	{
		var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", (int)(6 * S));
		h.AddChild(Val(name, 14));
		var s = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, CustomMinimumSize = new Vector2(130 * S, 48 * S), FocusMode = Control.FocusModeEnum.None };
		s.ValueChanged += v => set((float)v); h.AddChild(s); return h;
	}

	public void CloseCard() { if (card != null && IsInstanceValid(card)) card.QueueFree(); card = null; cardTrain = null; }

	public void EnterCab(Train tr)
	{
		main.Cam.Follow = null; main.Cam.LookYaw = 0; main.Cam.LookPitch = 0.05f;
		main.Cam.Cab = () => main.World?.Trains?.List.Contains(tr) == true && tr.Pose.Length > 0 ? CabAt(tr) : null;
	}
	Transform3D CabAt(Train tr)
	{
		float a = Math.Clamp(main.Clock.Alpha, 0, 1);
		var x = tr.Prev.Length > 0 && tr.Prev[0].Basis.X.LengthSquared() > 0.5f ? tr.Prev[0].InterpolateWith(tr.Pose[0], a) : tr.Pose[0];
		// the driver's place: in the cab at the back of the loco, on the right, looking out past the boiler; backing up: looking back
		var eye = x * LocoKind.Of(tr).Eye;
		var b = tr.Rev < 0 ? new Basis(-x.Basis.X, x.Basis.Y, -x.Basis.Z) : x.Basis;
		return new Transform3D(b, eye);
	}
	public void LeaveCab()
	{
		if (main.Cam.Cab == null) return;
		var t = main.Cam.Target; main.Cam.Cab = null; main.Cam.Target = t; main.Cam.Dist = 40; main.Cam.Pitch = 0.5f;
		if (cardTrain != null) main.Cam.Follow = () => Lead(cardTrain);
	}
	public bool InCab => main.Cam.Cab != null;
	bool cardDerailed;
	/// puts the selected train back on the rails, or else the derailed one nearest the view (Enter, pad X). False: none lies beside them
	public bool RerailNow()
	{
		var T = main.World?.Trains; if (T == null) return false;
		var tr = cardTrain?.Derailed != 0 && cardTrain != null ? cardTrain : T.List.Where(q => q.Derailed != 0 && q.Pose.Length > 0).OrderBy(q => q.Pose[0].Origin.DistanceSquaredTo(main.Cam.Target)).FirstOrDefault();
		if (!T.Rerail(tr)) return false; if (cardTrain == tr) ShowCard(tr); return true;
	}
	public Train Selected => cardTrain; public Control CardNode => card; public string CardSays => card != null && cardWhy.Visible ? cardWhy.Text : null;

	// ---- orders: which stations it calls at, and a timetable
	void ShowOrders(Train tr, Action back = null)
	{
		var net = main.World.Net; void Again() => ShowOrders(tr, back);
		var b = Sheet($"{tr.Name}: orders", true, back ?? (() => ShowCard(tr)));
		b.AddChild(Text(tr.Orders.Count == 0 ? "No orders: it calls at every station in turn. Tick stations to call only there, in this order." : "It calls only at the ticked stations, in this order, and goes round again.", 14));
		if (net.Stations.Count == 0) b.AddChild(Text("There are no stations yet.", 14));
		foreach (var st in net.Stations)
		{
			var s = st; int i = tr.Orders.IndexOf(s.Id);
			var row = new HBoxContainer(); b.AddChild(row);
			var c = Check((i >= 0 ? $"{i + 1}. " : "") + s.Name, i >= 0, v => { if (v) tr.Orders.Add(s.Id); else tr.Orders.Remove(s.Id); tr.OrderIdx = 0; Again(); });
			c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(c);
			float w = main.World.Trains.Waiting.GetValueOrDefault(s.Id); row.AddChild(Val($"{w:0} waiting", 14));
		}
		b.AddChild(new HSeparator());
		b.AddChild(Slider("Timetable: leave stations", 0, 120, 15, tr.Interval, v => v == 0 ? "when loaded (after the stop)" : $"on the clock, every {v:0} minutes", v => tr.Interval = (int)v));
		b.AddChild(Slider("Line speed", 15, 120, 5, tr.AutoKmh, v => $"{v:0} km/h", v => tr.AutoKmh = v));
		b.AddChild(Btn("Clear orders", () => { tr.Orders.Clear(); Again(); }, small: true));
	}

	// ---- vehicles: add and take off coaches and wagons; sell the train
	void ShowVehicles(Train tr)
	{
		var T = main.World.Trains;
		var b = Sheet($"{tr.Name}: vehicles", true, () => ShowCard(tr));
		b.AddChild(Text($"{Consist(tr)}, {tr.Length:0} m. A coach seats {Veh.Seats}; a wagon carries {Veh.WagonCap:0} t. Each costs € {Money.F(Money.CarCost)}; taking one off gives half back. The train must stand still and have room behind it.", 14));
		var r = Flow(b);
		void Add(Veh v) { var err = T.AddCar(tr, v); if (err != null) Toast(err); ShowVehicles(tr); }
		r.AddChild(Btn("+ Coach", () => Add(Veh.Coach(tr.Id)), small: true));
		if (main.World.Shop?.Royal == true) { r.AddChild(Btn("+ Royal coach", () => Add(Veh.RoyalCoach()), small: true)); int plain = tr.Veh.Count(v => v.Kind == "coach" && !v.Royal); if (plain > 0) r.AddChild(Btn($"Make {(plain == 1 ? "its coach" : $"all {plain} coaches")} royal · € {Money.F(plain * Money.CarCost / 2)}", () => { var err = T.MakeRoyal(tr); if (err != null) Toast(err); ShowVehicles(tr); }, small: true)); }
		for (int i = 0; i < Veh.Cargos.Length; i++) { var c = Veh.Cargos[i]; if (c == "wood" || c == "grain") continue; r.AddChild(Btn($"+ {Veh.CargoNames[i]} wagon", () => Add(Veh.Wagon(c)), small: true)); }
		r.AddChild(Btn("Take off the last", () => { var err = T.RemoveCar(tr); if (err != null) Toast(err); ShowVehicles(tr); }, small: true));
		b.AddChild(Text("Locomotive", 15, true)); LocoChoice(b, LocoKind.Of(tr) == LocoKind.Green ? "green" : null, id => { var err = T.SetLoco(tr, id); if (err != null) Toast(err); else if (InCab) EnterCab(tr); ShowVehicles(tr); }, () => ShowVehicles(tr));
		// what is behind it, on one line: neighbours of a kind together (a long train made this sheet scroll)
		var cars = new List<(string t, int n)>(); foreach (var v in tr.Veh.Skip(2)) { var t = v.Kind == "coach" ? v.Royal ? "royal coach" : "coach" : $"{Veh.CargoNames[Array.IndexOf(Veh.Cargos, v.Cargo)].ToLowerInvariant()} wagon ({(v.Load > 0 ? $"{v.Load:0} t" : "empty")})"; if (cars.Count > 0 && cars[^1].t == t) cars[^1] = (t, cars[^1].n + 1); else cars.Add((t, 1)); }
		if (cars.Count > 0) b.AddChild(Text("Behind it: " + string.Join(", ", cars.Select(c => c.n == 1 ? c.t : c.t.EndsWith("coach") ? $"{c.n} {c.t}es" : $"{c.n} × {c.t}")), 14));
		b.AddChild(new HSeparator());
		bool sure = false; Button sell = null;
		sell = Btn($"Sell {tr.Name} (€ {Money.F(Money.TrainPrice(tr.Veh.Count) * 0.5)})", () =>
		{
			if (!sure) { sure = true; sell.Text = "Tap again to sell"; return; }
			LeaveCab(); main.Cam.Follow = null; T.Sell(tr); CloseSheet(); CloseCard();
		}, small: true);
		b.AddChild(sell);
	}
}
