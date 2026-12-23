using Godot;
using System;
using System.Linq;

namespace Trein;

// At the wheel of the salvage submarine (world/Sub.cs; plan step SUB2). The boat's controls where they do the same: an engine telegraph, a helm, lamps,
// a view; new are up and down and coming up at once. The strip at the bottom: engine, speed, helm, how deep (against what the hull stands and the
// ground), battery, hull. From Vehicles, or a click on it in the harbour.
public partial class Ui
{
	PanelContainer subCard; SubPanel subDial; HFlowContainer subBtns; string subSig, subCam = "chase"; float subBlow, subYaw, subPitch, subLook; Sub TheSub => main.World?.Sub;
	public string SubCam => subCam; public float SubBlowHold => subBlow; public bool SubCardShown => subCard != null && IsInstanceValid(subCard);

	public void TakeSub(Coast.Harbour h = null)
	{
		var W = main.World; var s = W?.Sub; if (s == null || !W.Store.Has("sub")) return; var c = main.Cam.Target; h ??= s.Near(c.X, c.Z); if (s.On) return;
		if (W.Plane?.On == true) LeavePlane(); if (W.Fishing?.Drv != null) LeaveBoat(); if (!s.Take(h)) return;
		CloseSheet(); CloseCard(); LeaveCab(); main.Cam.ComeUp(); if (main.Builder?.Active == true) main.CloseBuild(); LookSub("chase"); main.Cam.Dist = 22; Toast($"The submarine at {h.V?.Name ?? "the harbour"}: sail out to deeper water, then dive with {(Pad.Active ? "LT" : "Ctrl")}");
	}
	/// off = at once, whatever it does (another vehicle was chosen)
	public bool LeaveSub(bool off = false)
	{
		var s = TheSub; if (s?.On != true) return false; if (off) s.Stop(); else { var h = s.Near(s.X, s.Z); if (!s.Leave()) return false; s.H = h ?? s.H; }
		CloseSubCard(); main.Cam.Cab = null; main.Cam.Follow = null; main.Cam.Below = false; main.World.SubView.Window = false; main.Cam.Dist = Math.Max(main.Cam.Dist, 60); main.Cam.Pitch = Math.Max(main.Cam.Pitch, 0.35f); return true;
	}
	public void LookSub(string v) { subCam = v; main.Cam.Cab = null; main.Cam.LookYaw = main.Cam.LookPitch = 0; if (v == "free") main.Cam.Dist = 30; subLook = 0; subYaw = main.Cam.Yaw; subPitch = main.Cam.Pitch; }
	void NextSubCam() => LookSub(subCam == "chase" ? "window" : subCam == "window" ? "free" : "chase");
	void SubLamps() { var s = TheSub; if (s.Batt <= 0 && s.Under) { Toast("The battery is empty"); return; } s.Lights = !s.Lights; }

	void SubPing() { var s = TheSub; if (s.Ping()) SubTold("subping"); }

	void ShowSubCard()
	{
		CloseSubCard(); var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets(); var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass }; subCard = panel; panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(StripPanel.W * S, vp.X - 16 * S);
		panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -6 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin; hud.AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col); subDial = new SubPanel { Ui = this, CustomMinimumSize = new Vector2(w, 58 * w / StripPanel.W) }; col.AddChild(subDial);
		subBtns = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center }; subBtns.AddThemeConstantOverride("h_separation", (int)(4 * S)); subBtns.AddThemeConstantOverride("v_separation", (int)(4 * S)); col.AddChild(subBtns); subSig = null; SubButtons();
	}
	public void CloseSubCard() { if (subCard != null && IsInstanceValid(subCard)) subCard.QueueFree(); subCard = null; }
	void SubButtons()
	{
		var s = TheSub; bool quay = s.AtQuay, hurt = s.Hull < 0.995f; var D = main.World.Dive; bool load = D.CanUnload; string claw = main.World.Contracts?.Act is { } todo ? todo : D.Carry == null && D.Item0 is { } it0 ? D.Room(it0.F) ? it0.F.Name : "full" : D.Roof >= 0 ? "air" : D.Hatch != null ? D.Cutter ? "cut" : "shut" : ""; int fit = main.World.Shop.Ready; bool zap = main.World.Monsters.CanShock; var MO = main.World.Monsters; bool tune = MO.HasBoxes && s.Under; string sig = $"{(tune ? $"{MO.BoxesLeft}{MO.CanBox}{MO.Danger}" : "")}|{zap}|{fit}|{claw}|{load}|{main.World.Contracts?.M == null}|{D.Worth}|{quay}|{(quay ? s.RepairCost : 0)}|{hurt}|{s.Lights}|{s.Under}|{s.Blow}|{s.PingReady}|{Pad.Active}|{subCam}"; if (sig == subSig) return; subSig = sig;
		foreach (var c in subBtns.GetChildren()) { subBtns.RemoveChild(c); c.QueueFree(); }
		Button B(string t, Action a, string id, bool primary = false, bool on = false, string tag = null) { var x = Btn(t, a, primary, small: true); x.ToggleMode = on; x.ButtonPressed = on; SlimButton(x, primary, tag ?? Keymap.Tag(id)); subBtns.AddChild(x); return x; }
		if (zap) B("Shock coil!", () => main.World.Monsters.Shock(), "sub.act", primary: true);
		if (load) B(D.Worth > 0 ? $"Unload: sell for € {Money.F(D.Worth)}" : "Unload to your store", () => D.Unload(), "sub.act", primary: true);
		else if (quay && hurt) B($"Repair the hull · € {Money.F(s.RepairCost)}", () => s.Repair(), "sub.act", primary: true);
		if (fit > 0 && !load) B($"Workshop: {(fit == 1 ? "a part" : $"{fit} parts")} to fit", () => ShowRack("shop"), "sub.rack", primary: true);
		if (quay && !load && main.World.Contracts?.M == null) B("Contracts", () => ShowRack("jobs"), "sub.rack");
		// held: up and down with the mouse too
		Button Hold(string t, float d, string key) { var x = B(t, () => { }, "sub.rise", tag: key); x.ButtonDown += () => subMouse = d; x.ButtonUp += () => subMouse = 0; return x; }
		if (claw == "full") B("Rack full: make room", () => ShowRack(), "sub.rack", primary: true); else if (claw == "shut") B("Shut: needs a cutting torch", () => D.Say("A cutting torch lies in one of the wrecks in shallow water: bring it ashore and it is yours"), "sub.act"); else if (claw != "" && !load) { var x = B(claw.StartsWith("Hold") ? claw : claw == "air" ? "Hold: fill the air bags" : claw == "cut" ? "Hold: cut it open" : "Hold: take it", () => { }, "sub.act", primary: true); x.ButtonDown += () => subClaw = true; x.ButtonUp += () => subClaw = false; }
		Hold("Down", -1, Pad.Active ? "LT" : "Ctrl"); if (s.Under) { Hold("Up", 1, Pad.Active ? "RT" : "Shift"); B(s.Blow ? "Coming up…" : "Surface now", () => s.Blow = !s.Blow, "sub.blow", on: s.Blow, tag: Pad.Active ? "hold B" : "hold B"); }
		if (tune) B($"Music box ({MO.BoxesLeft})", () => MO.DropBox(), "sub.box", primary: MO.CanBox && MO.Danger).Disabled = !MO.CanBox;
		B("Ping", SubPing, "sub.ping").Disabled = !s.PingReady; B("Lamps", SubLamps, "sub.lights", on: s.Lights); B(subCam == "chase" ? "View: behind" : subCam == "window" ? "View: window" : "View: free", NextSubCam, "sub.cam"); if (!s.Under) B("Leave the submarine", () => LeaveSub(), "sub.leave");
	}
	float subMouse, subLow; bool subClaw; public bool HoldClaw;   // (HoldClaw: pictures and tests)
	/// what is on board and what lies in your store; the engine stops while you look
	public void ShowRack(string tab = null)
	{
		var s = TheSub; var D = main.World?.Dive; if (s == null || !main.World.Store.Has("sub")) return; if (s.On) s.SetOrder(0); bool quay = D.AtQuay; var WS = main.World.Shop; tab ??= WS.Ready > 0 && D.Hold.Count == 0 ? "shop" : D.Hold.Count == 0 && D.Stock.Count > 0 ? "store" : "rack";
		var b = Sheet("Finds", wide: tab is "shop" or "charts" ? 1000 : tab is "store" or "jobs" ? 900 : 780, tabs: new[] { ("rack", $"On board ({D.Used}/{D.Rack})"), ("store", $"Your store ({D.Stock.Count})"), ("shop", WS.Ready > 0 ? $"Workshop ({WS.Ready})" : "Workshop"), ("charts", main.World.Charts.Open is > 0 and var whole ? $"Charts ({whole})" : "Charts"), ("jobs", "Contracts") }, tab: tab, go: t => ShowRack(t)); b.AddThemeConstantOverride("separation", (int)(4 * S));
		Control Row(string name, string text, string val, string act, Action a, bool on = true) { var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; h.AddThemeConstantOverride("separation", (int)(8 * S)); var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 0); h.AddChild(v); v.AddChild(Text(name + val, 14, true)); v.AddChild(Text(text, 12)); if (act != null) { var x = Btn(act, () => { a(); ShowRack(tab); }, small: true); x.Disabled = !on; h.AddChild(x); } return h; }
		if (tab == "rack")
		{
			if (D.Hold.Count == 0) b.AddChild(Text("Nothing on board. Things to take twinkle on the sea floor: stop close above one and hold " + Keymap.Tag("sub.act") + ".", 13));
			foreach (var i in D.Hold.ToList()) b.AddChild(Row(i.F.Name, i.F.Text, (i.Pay > 0 ? $" · about € {Money.F(i.Pay)}" : i.F.What == "part" ? " · for the workshop" : "") + (i.F.Size > 1 ? $" · {i.F.Size} places" : ""), quay ? null : "Put back", () => D.PutBack(i)));
			if (D.CanUnload) b.AddChild(Btn(D.Worth > 0 ? $"Unload: sell the goods for € {Money.F(D.Worth)}, keep the rest" : "Unload to your store", () => { D.Unload(); ShowRack(); }, primary: true));
			else if (D.Hold.Count > 0) b.AddChild(Text("Goods are sold at any harbour quay. Treasure, parts and chart pieces go to your store.", 13)); return;
		}
		if (tab == "shop") { ShopPage(b); return; } if (tab == "charts") { ChartPage(b); return; } if (tab == "jobs") { JobPage(b); return; }
		{ var mus = main.World.Museum; var top = new HBoxContainer(); b.AddChild(top); var say = Text($"Treasures found: {D.Kinds("treasure")} of {Find.Treasures}. {(quay ? "Sell a treasure here, or keep it" : "Treasure can be sold at a harbour quay")}{(mus.Open ? ", or give it to the museum: visitors come for it." : ". A sea museum in a harbour village would show it, and visitors come for that.")}", 13); say.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; top.AddChild(say); top.AddChild(Btn(!mus.Open ? "About a museum" : mus.Ready.Count() is > 0 and var rn ? $"Museum: {rn} to show" : "Museum", () => ShowMuseum(() => ShowRack("store")), small: true, wrap: false)); }
		var g = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; g.AddThemeConstantOverride("h_separation", (int)(20 * S)); g.AddThemeConstantOverride("v_separation", (int)(6 * S)); b.AddChild(g);
		foreach (var f in D.Stock.Select(Find.Of).Where(f => f.What != "chart").OrderBy(f => f.What == "treasure" ? 0 : f.What == "part" ? 1 : 2).ThenBy(f => f.Name)) g.AddChild(Row(f.Name, f.Text, D.Value(f) > 0 ? $" · € {Money.F(D.Value(f))}" : "", D.Value(f) > 0 && quay ? "Sell" : null, () => D.SellTreasure(f.Id)));
	}
	/// the workshop: what each part does and what it costs to fit; a row shows the next step of its kind
	void ShopPage(VBoxContainer b)
	{
		var D = main.World.Dive; var WS = main.World.Shop; string lack = WS.Orders ? "A part you haven't found can be ordered now, at a price." : $"Or order them, once you have searched {WS.Enough} wrecks ({WS.Searched} so far).";
		b.AddChild(Text($"Parts from wrecks make your submarine, trains, boats and plane better. {lack}{(D.AtQuay ? "" : " Fitting is done at a harbour quay.")}", 13));
		var two = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; two.AddThemeConstantOverride("separation", (int)(22 * S)); b.AddChild(two); var cols = new[] { new VBoxContainer(), new VBoxContainer() }; foreach (var c in cols) { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; c.CustomMinimumSize = new Vector2(10, 0); c.AddThemeConstantOverride("separation", (int)(5 * S)); two.AddChild(c); }
		foreach (var g in WS.Rows().GroupBy(f => f.Group))
		{
			var col = cols[g.Key == "Submarine" ? 0 : 1]; col.AddChild(Text(g.Key, 15, true)); if (g.Key == "Submarine") Row(col, "Hatches", "Cutting torch: opens a shut hold", D.Cutter ? "Fitted ✔" : "Not found yet", null, false, D.Cutter ? null : "wreck, shallow water");
			foreach (var f in g)
			{
				string why = WS.Block(f), part = Find.Of(f.Part).Name; bool own = why == "fitted", have = WS.Part(f), cash = main.World.Money.Has(WS.Cost(f)); string id = f.Id;
				string act = own ? "Fitted ✔" : !have && !WS.Orders ? "Not found yet" : $"{(have ? "Fit" : "Order")} · € {Money.F(WS.Cost(f))}"; Row(col, f.Row, own || !have ? f.Does : $"{part}: {char.ToLowerInvariant(f.Does[0]) + f.Does[1..]}", act, why == null && cash ? () => { if (WS.Do(id)) { var X = main.World.TrainsView.Sfx; X.PlayUi(id == "trainwhistle" ? X.Whistle3 : X.Hammer, -9); ShowRack("shop"); } } : null, have, own ? null : have ? D.AtQuay && !cash ? "in your store; not enough money yet" : null : WS.Where(f));
			}
			if (g.Key == "Trains") Row(col, "Green engine", WS.Green ? "A second locomotive, to choose for a train" : $"In the hold of a lost ship: {WS.Pieces} of 4 pieces ashore", WS.Green ? "Restored ✔" : WS.Pieces < 4 ? $"{WS.Pieces} of 4" : $"Restore · € {Money.F(Workshop.Restoring)}", WS.GreenBlock == null && main.World.Money.Has(Workshop.Restoring) ? () => { if (WS.Restore()) { var X = main.World.TrainsView.Sfx; X.PlayUi(X.Hammer, -9); ShowRack("shop"); } } : null, true, null);
			if (g.Key == "Trains") Row(col, "Royal coaches", WS.Royal ? "Tickets in them bring 25 % more" : WS.Coaches > 0 ? $"{WS.Coaches} of 2 raised from the last wreck" : D.Last?.Found == true ? "On the sunken ferry: it is on your map" : "Lost with a ferry, long ago. Chart C knows more", WS.Royal ? "Restored ✔" : WS.Coaches < 2 ? $"{WS.Coaches} of 2" : $"Restore · € {Money.F(Workshop.RoyalPrice)}", WS.RoyalBlock == null && main.World.Money.Has(Workshop.RoyalPrice) ? () => { if (WS.RestoreRoyal()) { var X = main.World.TrainsView.Sfx; X.PlayUi(X.Hammer, -9); ShowRack("shop"); } } : null, true, null);
		}
		void Row(VBoxContainer col, string name, string text, string act, Action a, bool primary, string note)
		{
			var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; h.AddThemeConstantOverride("separation", (int)(8 * S)); var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 0); h.AddChild(v); v.AddChild(Text(name, 14, true)); v.AddChild(Text(text + (note != null ? $" ({note})" : ""), 12));
			var x = Btn(act, a ?? (() => { }), primary: primary && a != null, small: true); x.Disabled = a == null; x.CustomMinimumSize = new Vector2(120 * S, x.CustomMinimumSize.Y); x.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; h.AddChild(x); col.AddChild(h);
		}
	}

	bool SubKey(Key k)
	{
		var s = TheSub; if (s?.On != true) return false;
		switch (k)
		{
			case Key.W or Key.Up: s.SetOrder(s.Order + 1); return true;
			case Key.S or Key.Down: s.SetOrder(s.Order - 1); return true;
			case Key.Space: if (main.World.Monsters.CanShock) main.World.Monsters.Shock(); else if (main.World.Dive.CanUnload) main.World.Dive.Unload(); else if (main.World.Dive.Item0 == null && main.World.Dive.Hatch == null && s.AtQuay && s.Hull < 0.995f) s.Repair(); return true;   // (held: the claw, SubTick)
			case Key.G: ShowRack(); return true;
			case Key.F: main.World.Monsters.DropBox(); return true;
			case Key.L: SubLamps(); return true;
			case Key.R: SubPing(); return true;
			case Key.C: NextSubCam(); return true;
			case Key.Backspace: AskLeave(); return true;
		}
		return false;
	}
	public bool SubPad(JoyButton b) => TheSub?.On == true && b switch
	{
		JoyButton.DpadUp => SubKey(Key.W), JoyButton.DpadDown => SubKey(Key.S), JoyButton.A => SubKey(Key.Space), JoyButton.X => SubKey(Key.L), JoyButton.LeftShoulder => SubKey(Key.R), JoyButton.RightShoulder => SubKey(Key.G), JoyButton.Y => SubKey(Key.C), JoyButton.RightStick => SubKey(Key.F), _ => false
	};

	/// the strip: engine, speed, helm, depth, battery and hull
	public partial class SubPanel : StripPanel
	{
		public override void _GuiInput(InputEvent e)
		{
			var s = Ui.TheSub; if (s?.On != true) return;
			if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) { AcceptEvent(); if (!mb.Pressed) { Ui.mouseHelming = false; return; } float x = mb.Position.X / K; int st = StepAt(x); if (x > 620 && mb.Position.Y / K > 36) { Ui.ShowRack(); return; } if (st > -9) s.SetOrder(st); else if (x > 352 && x < 446) { Ui.mouseHelming = true; Ui.mouseHelm = Math.Clamp((x - 399) / 36, -1, 1); } }
			else if (e is InputEventMouseMotion mm && Ui.mouseHelming) Ui.mouseHelm = Math.Clamp((mm.Position.X / K - 399) / 36, -1, 1);
		}
		public override void _Draw()
		{
			var s = Ui.TheSub; if (s?.On != true) return; Begin(); Engine(s.Order, s.V, s.OrderV); Speed(s.V); Helm(s.InSteer);
			// how deep: the bar runs to the hull's limit and a bit; the ground under the skids is the brown end, the limit the red line
			float x = 458, w = 150, max = s.MaxDepth * 1.25f, d = s.Depth, g = Math.Max(0, s.C.Level - s.SeaBed - Sub.Keel); float Px(float v) => x + w * Math.Clamp(v / max, 0, 1); bool deep = d > s.MaxDepth;
			Tx(s.Under ? $"{d:0} m deep" : "At the surface", x, 12.5f, 10, deep ? Bad : Cream, -1); Tx($"hull {s.MaxDepth:0} m", x + w, 12.5f, 10, deep ? Bad : Dim, 1); Rd(new Rect2(x, 17, w, 13), new Color(0.35f, 0.65f, 0.85f, 0.25f), 5);
			if (g < max) Rd(new Rect2(Px(g), 17, x + w - Px(g), 13), new Color(0.62f, 0.48f, 0.3f, 0.75f), 3); if (d > 0.5f) Rd(new Rect2(x, 19, Math.Max(3, Px(d) - x), 9), deep ? Bad : new Color("5ad1ff"), 4); DrawLine(new Vector2(Px(s.MaxDepth), 15), new Vector2(Px(s.MaxDepth), 32), Bad, 2);
			var D = Ui.main.World.Dive; var th = D.Carry ?? D.Item0; var mo = Ui.main.World.Monsters; string echo = deep ? null : mo.Line is { } big ? big : s.Blow ? null : Ui.main.World.Contracts?.Line is { } job ? job : th != null ? D.Carry != null ? "Got it!" : D.Room(th.F) ? th.F.Name : "No room in the rack" : D.Roof >= 0 ? D.Filling ? "Air into the bags..." : "The roof of a royal coach" : D.Lifts.Exists(l => !l.Free) ? "Move away from above it" : D.Hatch != null ? D.Cutting ? "Cutting..." : "A shut hatch" : D.HoldBelow ? "Down into the hold" : s.Heard();
			// how loud it is down here: a small wave between the two numbers, still when nothing hears you
			if (s.Under) { var pts = new Vector2[17]; float t0 = (float)Coast.ShaderTime * 5; for (int i = 0; i < 17; i++) pts[i] = new Vector2(x + 64 + i * 1.6f, 8.5f + 5 * mo.Loud * MathF.Sin(i * 0.95f + t0) * MathF.Sin(MathF.PI * i / 16)); DrawPolyline(pts, mo.Loud > 0.6f ? Bad : mo.Loud > 0.33f ? Amber : Good, 1.6f, true); }
			if (mo.Shake > 0) Rd(new Rect2(x, 48, w * mo.Shake, 4), Amber, 2);
			if (Ui.main.World.Contracts?.Aim is { } aim) Rd(new Rect2(x, 48, w * aim.K, 4), Amber, 2); else if (D.Arm > 0 || D.Hatch?.Cut > 0 || D.Roof >= 0) Rd(new Rect2(x, 48, w * (D.Roof >= 0 ? D.Fill[D.Roof] : D.Hatch?.Cut ?? D.Arm), 4), Amber, 2);
			Tx(echo ?? (s.Blow ? "Coming up" : deep ? "Too deep: go up!" : s.Under && s.Below < 6 ? $"{Math.Max(0, s.Below):0} m above the ground" : $"{g + Sub.Keel:0} m of water here"), x, 45, 12, deep ? Bad : echo != null ? Amber : Cream, -1);
			void Bar(string n, string t, float v, float y, Color c) { Tx(n, 624, y + 9, 10, Dim, -1); Rd(new Rect2(668, y, 80, 11), new Color(1, 1, 1, 0.12f), 4); if (v > 0.02f) Rd(new Rect2(668, y, 80 * v, 11), c, 4); Tx(t, 708, y + 9, 9, v > 0.45f ? new Color(0.1f, 0.1f, 0.08f) : Cream); }
			Bar("Battery", !s.Under && s.Batt < 0.995f ? "filling" : s.Under ? $"{s.Batt * 100:0} % · {Math.Clamp(s.MinutesLeft, 0, 99):0} min" : $"{s.Batt * 100:0} %", s.Batt, 7, s.Batt < 0.25f ? Bad : s.Batt < 0.5f ? Amber : Good); Bar("Hull", $"{s.Hull * 100:0} %", s.Hull, 21, s.Hull < 0.3f ? Bad : s.Hull < 0.7f ? Amber : Good);
			// the rack: six places, a big thing over two of them; brighter once it is safe
			Tx("Rack", 624, 47.5f, 10, Dim, -1); int at = 0; float pw = 81.6f / D.Rack; for (int i = 0; i < D.Rack; i++) Rd(new Rect2(668 + i * pw, 37, pw - 1.6f, 13), new Color(1, 1, 1, 0.12f), 3);
			foreach (var q in D.Hold) { var c = q.F.What switch { "treasure" => Amber, "part" => new Color("8fc7ff"), "chart" => new Color("ff9ad0"), _ => new Color("d8c39a") }; if (!q.Safe) c.A = 0.72f; Rd(new Rect2(668 + at * pw, 37, q.F.Size * pw - 1.6f, 13), c, 3); at += q.F.Size; }
		}
	}

	// the first dives, one line each, once ever: where to go down, the ping, the claw, later the lamps. What you found by yourself is not told
	bool SubTold(string id) { string k = "," + Settings.D.HintsSeen + ","; if (k.Contains("," + id + ",")) return true; Settings.D.HintsSeen = (Settings.D.HintsSeen + "," + id).Trim(','); Settings.Save(); return false; }
	bool SubKnows(string id) => ("," + Settings.D.HintsSeen + ",").Contains("," + id + ","); double subHintT; public int SubHints;   // (SubHints: shown so far, for the self-test)
	void SubGuide(Sub s, double delta)
	{
		if (toastT > 0.5 || !SubKnows("sub")) { subHintT = 0; return; } if (s.Under) SubTold("subdive"); if (s.Under && s.Lights) SubTold("sublamp");
		// three on the first dive: down, look, take. Looking is the ping, or in the dark the lamps; the other of the two waits for the next dive
		bool dark = UnderView.Light(s.Depth) * main.Sky.DayF < 0.45f, looked = s.Dives <= 1 && SubKnows("sublook");
		string now = !s.Under ? s.C.Level - s.SeaBed > 12 && !SubKnows("subdive") ? "subdive" : null : main.World.Dive.Item0 != null && !SubKnows("subclaw") ? "subclaw" : looked || s.Depth <= 3 ? null : dark && !SubKnows("sublamp") ? "sublamp" : !SubKnows("subping") ? "subping" : null;
		if (now == null) { subHintT = 0; return; } if ((subHintT += delta) < 2) return; SubTold(now); subHintT = 0; SubHints++; if (now is "subping" or "sublamp") SubTold("sublook");
		Toast(now switch
		{
			"subdive" => $"Deep enough here: hold {(Pad.Active ? "LT" : "Ctrl")} to dive",
			"subclaw" => $"Something to take! Stop close above it and hold {Keymap.Tag("sub.act")}: the claw brings it in",
			"subping" => $"{Keymap.T("sub.ping")}: one ping lights up the sea floor around you. Gold is a wreck, pink a find, orange fish",
			_ => $"It gets dark down here: {Keymap.T("sub.lights")} switches the lamps on",
		}); toastT = 9;
	}

	void SubTick(double delta)
	{
		var s = TheSub; if (s?.On != true) { if (subCard != null) { CloseSubCard(); main.Cam.Below = false; if (main.World?.SubView is { } v0) v0.Window = false; } return; }
		if (!SubCardShown) ShowSubCard(); float dt = (float)Math.Min(delta, 0.1); bool off = sheet != null || GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit; float ax = Input.GetJoyAxis(0, JoyAxis.LeftX), lt = Input.GetJoyAxis(0, JoyAxis.TriggerLeft), rt = Input.GetJoyAxis(0, JoyAxis.TriggerRight);
		float steer = off ? 0 : Keymap.Axis("sub.helm"), rise = off ? 0 : Keymap.Axis("sub.rise"); if (mouseHelming) steer = mouseHelm; if (!off && MathF.Abs(ax) > 0.15f) steer = ax; if (!off && MathF.Abs(rt - lt) > 0.12f) rise = rt - lt; if (!off && subMouse != 0) rise = subMouse;
		if (steer != 0 || !HoldHelm) s.InSteer += Math.Clamp(steer - s.InSteer, -3.5f * dt, 3.5f * dt); if (rise != 0 || !HoldHelm) s.InRise = rise;
		bool b = !off && s.Under && Keymap.Held("sub.blow"); subBlow = b ? subBlow + dt : 0; if (b && subBlow >= 0.5f && !s.Blow) { s.Blow = true; Toast("Blowing the ballast: up we go"); }
		main.World.Dive.Use = !off && !main.World.Monsters.About && !main.World.Dive.CanUnload && (Keymap.Held("sub.act") || subClaw || HoldClaw);
		SubButtons(); subDial.QueueRedraw(); SubGuide(s, delta);
		// the camera: behind it, at the window (at the surface: from the tower), or free round it; under water it stays under the waves
		var C = main.Cam; C.Below = s.Under && s.Y < s.Sea - (C.Below ? 1.6f : 2.6f); main.World.SubView.Window = subCam == "window";
		if (subCam == "window") { C.Cab = () => { var f = s.Frame; float k = C.BelowK; return new Transform3D(new Basis(f.X, Vector3.Up, f.Z), s.Pos + f * new Vector3(3.5f, 0.35f, 0).Lerp(new Vector3(0.9f, 4.1f, 0), 1 - k)); }; return; }
		C.Cab = null; { var dv = main.World.Dive; subLow = Mathf.MoveToward(subLow, dv.Busy || (dv.Item0 != null || dv.Hatch != null || main.World.Contracts?.Aim != null) && s.V < 1 ? 1 : 0, dt * 0.7f); } C.Follow = () => s.Pos + Vector3.Up * (1.2f - 2.6f * Mathf.SmoothStep(0, 1, subLow));   // (a thing below: the view sinks a little, so the claw stays clear of the strip)
		 C.Dist = Math.Clamp(C.Dist, 13, 70); if (subCam == "free") return;
		if (MathF.Abs(C.Yaw - subYaw) > 1e-4f || MathF.Abs(C.Pitch - subPitch) > 1e-4f) subLook = 2.5f; else subLook -= dt;   // you look round: the view waits a moment before it goes back behind
		if (subLook <= 0) { float k = Math.Min(1, dt * 1.8f); C.Yaw = Mathf.LerpAngle(C.Yaw, MathF.Atan2(-MathF.Cos(s.Hd), -MathF.Sin(s.Hd)), k); C.Pitch = Mathf.Lerp(C.Pitch, C.Below ? 0.22f - s.Pitch * 0.6f : 0.3f, k); } subYaw = C.Yaw; subPitch = C.Pitch;
	}
}
