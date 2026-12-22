using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains in the interface:
// - the trains sheet: a new train on the track nearest the middle of the view (coaches or goods wagons), and every train in a line
// - tapping a train in the world selects it: a card at the bottom with what it does, its speed, passengers and load, and Follow,
//   Cab (ride in the cab; drag to look around), Driver on/off (off: throttle, brake, forward/reverse and the whistle on the card),
//   Orders (the stations it calls at, and a timetable), Vehicles (add or take off coaches and wagons) and Sell
// - the money pill under the top bar: cash; tapping it shows the loan, today's and yesterday's sums and the latest payments
public partial class Ui
{
	int newCoaches = 3; string newKind = "coach";
	double trainsT;
	Train cardTrain; Control card; Label cardStatus, cardInfo; Button moneyPill;
	Vector2 tapAt; ulong tapMs; bool tapDown;

	public void ShowTrains()
	{
		var T = main.World?.Trains; if (T == null) return;
		var b = Sheet("Trains"); b.Name = "TrainsBody";
		var row = Flow(b);
		var cars = newKind == "coach" ? null : Enumerable.Range(0, newCoaches).Select(_ => Veh.Wagon(newKind)).ToList();
		row.AddChild(Btn($"+ New train here (€ {Money.F(Money.TrainPrice(newCoaches + 2))})", () =>
		{
			var tr = T.Add(main.Cam.Target, newCoaches, true, cars); if (tr == null) return;
			main.World.Money.Check(main.World.Net, T); CloseSheet(); main.Cam.Follow = () => Lead(tr); ShowCard(tr);
		}, primary: true, small: true));
		var g = Grp(row);
		g.AddChild(Btn("−", () => { newCoaches = Math.Max(0, newCoaches - 1); ShowTrains(); }, small: true));
		g.AddChild(Val($"{newCoaches} {(newKind == "coach" ? "coaches" : "wagons")}"));
		g.AddChild(Btn("+", () => { newCoaches = Math.Min(8, newCoaches + 1); ShowTrains(); }, small: true));
		var k = Grp(row);
		foreach (var (code, name) in new[] { ("coach", "Passengers"), ("produce", "Produce"), ("mail", "Mail") })
		{ var c = code; var bt = Btn(name, () => { newKind = c; ShowTrains(); }, small: true); bt.ToggleMode = true; bt.ButtonPressed = newKind == c; k.AddChild(bt); }
		if (T.List.Count == 0) { b.AddChild(Text("No trains yet. Look at a piece of track and tap \"New train here\": the steam train drives itself, calls at every station and turns back at the end of the line. Tap a train to see it, ride along or drive it yourself.", 14)); return; }
		foreach (var tr in T.List)
		{
			var t = tr;
			b.AddChild(new HSeparator());
			b.AddChild(Text($"{t.Name}: {Consist(t)}, {t.Length:0} m", 16, true));
			var st = Text("", 14); b.AddChild(st); st.SetMeta("train", t.Id);
			var r = Flow(b);
			if (t.Derailed != 0) r.AddChild(Btn("Rerail", () => { T.Rerail(t); ShowTrains(); }, primary: true, small: true));
			r.AddChild(Btn("Show", () => { CloseSheet(); main.Cam.Follow = () => Lead(t); if (main.Cam.Dist > 160) main.Cam.Dist = 70; ShowCard(t); }, small: true));
			var sg = Grp(r);
			sg.AddChild(Btn("−", () => { t.AutoKmh = Math.Max(15, t.AutoKmh - 5); ShowTrains(); }, small: true));
			sg.AddChild(Val($"{t.AutoKmh:0} km/h"));
			sg.AddChild(Btn("+", () => { t.AutoKmh = Math.Min(120, t.AutoKmh + 5); ShowTrains(); }, small: true));
		}
		var worn = T.WornCost();
		if (Trains.WearOn && worn > 0) { b.AddChild(new HSeparator()); b.AddChild(Btn($"Repair worn track (€ {Money.F(worn)})", () => { int n = T.RepairAll(); Toast($"{n} pieces of track repaired"); ShowTrains(); }, small: true)); }
		RefreshTrains(b);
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

	void RefreshTrains(Node b)
	{
		var T = main.World?.Trains; if (T == null || b == null) return;
		foreach (var n in b.GetChildren())
			if (n is Label l && l.HasMeta("train")) { int id = (int)l.GetMeta("train"); var t = T.List.FirstOrDefault(q => q.Id == id); if (t != null) l.Text = Line(t); }
	}

	/// called every frame: keeps the trains sheet, the card and the money pill current
	void TrainsTick(double delta)
	{
		if ((trainsT -= delta) > 0) return; trainsT = 0.5;
		if (sheet != null) { var body = sheet.FindChild("TrainsBody", true, false); if (body != null) RefreshTrains(body); }
		if (moneyPill != null && main.World?.Money != null) { var m = main.World.Money; moneyPill.Text = $"€ {Money.F(m.Cash)}" + (m.Loan > 0 ? $"  (loan {Money.F(m.Loan)})" : "") + (m.Free ? "  · free building" : ""); }
		if (card != null && cardTrain != null)
		{
			if (main.World?.Trains?.List.Contains(cardTrain) != true) { CloseCard(); return; }
			if (cardDerailed != (cardTrain.Derailed != 0)) { ShowCard(cardTrain); return; }
			cardStatus.Text = Line(cardTrain) + (main.World.Trains.CurveWarning(cardTrain) is { } cw ? $" · {(cardTrain.Kmh > cw ? "⚠ too fast for the curve" : "curve")}: at most {MathF.Floor(cw):0} km/h" : "");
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
		if (down != null) { tapAt = down.Value; tapMs = Time.GetTicksMsec(); tapDown = true; }
		if (up != null && tapDown)
		{
			tapDown = false;
			if (Time.GetTicksMsec() - tapMs < 350 && up.Value.DistanceTo(tapAt) < 14 * S && (main.Builder == null || !main.Builder.Active))
			{
				var tr = PickTrain(up.Value); if (tr != null) { SelectTrain(tr); GetViewport().SetInputAsHandled(); }
				else if (PickBoat(up.Value)) GetViewport().SetInputAsHandled();
				else { var v = PickVillage(up.Value); if (v != null) { ShowVillage(v); GetViewport().SetInputAsHandled(); } }
			}
		}
	}

	/// the train with a vehicle nearest the screen point (within a finger's width)
	public Train PickTrain(Vector2 at)
	{
		var T = main.World?.Trains; var cam = GetViewport().GetCamera3D(); if (T == null || cam == null) return null;
		Train best = null; float bd = 50 * S;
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

	/// a village: its level, houses, people carried by train and how far it is from the next level
	public void ShowVillage(Village v)
	{
		var VL = main.World.Villages; var b = Sheet(v.Name);
		int n = v.Houses.Count(h => !h.Gone && h.Done), sites = v.Houses.Count(h => !h.Gone && !h.Done);
		b.AddChild(Text($"{Villages.Levels[v.Level].name} · {n} houses" + (sites > 0 ? $", {sites} being built" : ""), 16, true));
		b.AddChild(Text($"{v.Trans} people carried by train", 14));
		if (v.Level + 1 < Villages.Levels.Length) { var nx = Villages.Levels[v.Level + 1]; b.AddChild(Text($"Growth {v.Gp:0} of {nx.need:0} for a {nx.name.ToLower()}", 14)); }
		else b.AddChild(Text($"Growth {v.Gp:0}: a town", 14));
		b.AddChild(Text($"It wants {Math.Max(0, VL.WantHouses(v) - v.Houses.Count(h => !h.Gone && !h.Fixed))} more houses now. Build a station near it and run trains: every passenger to or from it makes it grow.", 14));
		b.AddChild(Btn("Look at it", () => { CloseSheet(); main.Cam.Follow = null; main.Cam.Target = new Vector3(v.X, main.World.T.SampleH(v.X, v.Z), v.Z); main.Cam.Dist = 180; }, small: true));
		{ var FA = main.World.Farms;
		  if (FA != null) foreach (var (kind, label) in new[] { ("farm", "Farming: a farmstead and a grain tower"), ("sawmill", "A sawmill in the woods") })
			{ var why = FA.Offer(v, kind); if (why == null) b.AddChild(Text(kind == "farm" ? "It farms: produce at stations near the farm, grain at the station by its grain tower" : "Its sawmill sends timber from the station beside it", 13));
			  else if (why == "") b.AddChild(Btn($"{label} (€ 1)", () => { var err = FA.Build(v, kind); Toast(err ?? (kind == "farm" ? $"{v.Name} farms now: build a station by the grain tower" : $"{v.Name} has a sawmill: build a station beside it")); ShowVillage(v); }, small: true));
			  else b.AddChild(Text($"{label}: {why}", 13)); } }
		{ var AI = main.World.Air; var mine = AI?.List.Find(q => q.V == v);
		  if (mine != null) b.AddChild(Text($"Airstrip {mine.N}: fly cargo to the other strips (Menu → Fly)", 14));
		  else if (AI != null && v.Level >= 1) b.AddChild(Btn("Build an airstrip (€ 60.000)", () => { var err = AI.Build(v); Toast(err ?? $"Airstrip built at {v.Name}"); ShowVillage(v); }, small: true));
		  else if (AI != null) b.AddChild(Text("An airstrip can be built once it is a village", 13)); }
		if (HarbourOf(v) is Coast.Harbour hb) { var F = main.World.Fishing; int moored = hb.Boats.Count(q => F?.Of(q)?.St == "moor"); b.AddChild(Text($"Fishing harbour: {hb.Boats.Count} boats, {moored} in", 14)); if (Settings.D.Tides && main.World.Coast.On) b.AddChild(Text(Coast.TideText(main.Clock.TimeOfDay), 14)); if (F != null && WishText(F.MarketOf(hb)) is { } wt) b.AddChild(Text(wt, 13)); b.AddChild(Btn("Take a fishing boat out", () => TakeBoat(hb), small: true)); }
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
		cardInfo = Text("", 14); col.AddChild(cardInfo);
		var r = Flow(col);
		bool inCab = main.Cam.Cab != null;
		cardDerailed = tr.Derailed != 0; if (cardDerailed) r.AddChild(Btn("Rerail  " + Keymap.Tag("train.rerail"), () => RerailNow(), primary: true, small: true));
		r.AddChild(Btn("Follow", () => { LeaveCab(); main.Cam.Follow = () => Lead(tr); if (main.Cam.Dist > 160) main.Cam.Dist = 70; }, small: true));
		r.AddChild(Btn(inCab ? "Leave cab" : "Cab", () => { if (main.Cam.Cab != null) LeaveCab(); else EnterCab(tr); ShowCard(tr); }, small: true));
		r.AddChild(Btn(tr.Auto ? "Driver: on" : "Driver: off", () => { tr.Auto = !tr.Auto; if (!tr.Auto) { tr.Throttle = 0; tr.Brake = MathF.Abs(tr.V) < 0.5f ? 1 : 0; } ShowCard(tr); }, small: true));
		r.AddChild(Btn("Orders", () => ShowOrders(tr), small: true));
		r.AddChild(Btn("Vehicles", () => ShowVehicles(tr), small: true));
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
		var eye = x * new Vector3(-5.9f, 3.62f, 0.9f);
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
	public Train Selected => cardTrain; public Control CardNode => card;

	// ---- orders: which stations it calls at, and a timetable
	void ShowOrders(Train tr)
	{
		var net = main.World.Net;
		var b = Sheet($"{tr.Name}: orders", true, () => ShowCard(tr));
		b.AddChild(Text(tr.Orders.Count == 0 ? "No orders: it calls at every station in turn. Tick stations to call only there, in this order." : "It calls only at the ticked stations, in this order, and goes round again.", 14));
		if (net.Stations.Count == 0) b.AddChild(Text("There are no stations yet.", 14));
		foreach (var st in net.Stations)
		{
			var s = st; int i = tr.Orders.IndexOf(s.Id);
			var row = new HBoxContainer(); b.AddChild(row);
			var c = Check((i >= 0 ? $"{i + 1}. " : "") + s.Name, i >= 0, v => { if (v) tr.Orders.Add(s.Id); else tr.Orders.Remove(s.Id); tr.OrderIdx = 0; ShowOrders(tr); });
			c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(c);
			float w = main.World.Trains.Waiting.GetValueOrDefault(s.Id); row.AddChild(Val($"{w:0} waiting", 14));
		}
		b.AddChild(new HSeparator());
		b.AddChild(Slider("Timetable: leave stations", 0, 120, 15, tr.Interval, v => v == 0 ? "when loaded (after the stop)" : $"on the clock, every {v:0} minutes", v => tr.Interval = (int)v));
		b.AddChild(Slider("Line speed", 15, 120, 5, tr.AutoKmh, v => $"{v:0} km/h", v => tr.AutoKmh = v));
		b.AddChild(Btn("Clear orders", () => { tr.Orders.Clear(); ShowOrders(tr); }, small: true));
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
		for (int i = 0; i < Veh.Cargos.Length; i++) { var c = Veh.Cargos[i]; if (c == "wood" || c == "grain") continue; r.AddChild(Btn($"+ {Veh.CargoNames[i]} wagon", () => Add(Veh.Wagon(c)), small: true)); }
		r.AddChild(Btn("Take off the last", () => { var err = T.RemoveCar(tr); if (err != null) Toast(err); ShowVehicles(tr); }, small: true));
		foreach (var v in tr.Veh.Skip(2)) b.AddChild(Text(v.Kind == "coach" ? "Coach" : $"{Veh.CargoNames[Array.IndexOf(Veh.Cargos, v.Cargo)]} wagon: {(v.Load > 0 ? $"{v.Load:0} t" : "empty")}", 14));
		b.AddChild(new HSeparator());
		bool sure = false; Button sell = null;
		sell = Btn($"Sell {tr.Name} (€ {Money.F(Money.TrainPrice(tr.Veh.Count) * 0.5)})", () =>
		{
			if (!sure) { sure = true; sell.Text = "Tap again to sell"; return; }
			LeaveCab(); main.Cam.Follow = null; T.Sell(tr); CloseSheet(); CloseCard();
		}, small: true);
		b.AddChild(sell);
	}

	// ---- money
	public void ShowMoney()
	{
		var m = main.World?.Money; if (m == null) return;
		var b = Sheet("Money");
		b.AddChild(Text($"Cash € {Money.F(m.Cash)}", 18, true));
		b.AddChild(Text($"Loan € {Money.F(m.Loan)} of € {Money.F(Money.MaxLoan)} (5 % a year, paid daily)", 14));
		b.AddChild(Text($"Today: earned € {Money.F(m.IncToday)}, spent € {Money.F(m.ExpToday)}", 14));
		b.AddChild(Text($"Yesterday: earned € {Money.F(m.IncYesterday)}, spent € {Money.F(m.ExpYesterday)}", 14));
		var r = Flow(b);
		r.AddChild(Btn($"Borrow € {Money.F(Money.Step)}", () => { var e = m.Borrow(); if (e != null) Toast(e); ShowMoney(); }, small: true));
		r.AddChild(Btn($"Repay € {Money.F(Money.Step)}", () => { var e = m.Repay(); if (e != null) Toast(e); ShowMoney(); }, small: true));
		b.AddChild(Check("Free building: everything costs € 0 (track, stations, trains, the store)", m.Free, v => { m.Free = v; Toast(v ? "Everything is free now" : "Prices are back"); }));
		if (m.Recent.Count > 0) { b.AddChild(new HSeparator()); b.AddChild(Text("Latest", 15, true)); }
		for (int i = m.Recent.Count - 1; i >= 0; i--) { var (v, why) = m.Recent[i]; b.AddChild(Text(v == 0 ? why : $"{(v > 0 ? "+" : "−")} € {Money.F(Math.Abs(v))}  {why}", 14)); }
		b.AddChild(Text("Track costs € 110 a metre (bridges and tunnels more), a station € 25.000, a train € 40.000 and € 15.000 a vehicle. Passengers pay by distance, less when the trip was slow; goods by the ton and kilometre.", 13));
	}
}
