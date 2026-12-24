using Godot;
using System;
using System.Linq;

namespace Trein;

// The fishing boat you take out (world/Fishing.cs). At the bottom: an engine telegraph with steps (astern, stop, slow, half, full: W/S,
// D-pad up/down, triggers or a click), the speed, the rudder (A/D, left stick; springs back), the hold and the net, and buttons for only
// what makes sense now (Space / A: set or haul the net, sell at a quay). From a harbour village's sheet: "Take a fishing boat out".
public partial class Ui
{
	PanelContainer boatCard; string boatCam = "chase"; SonarScope sonarScr;

	public Coast.Harbour HarbourOf(Village v) => main.World?.Coast?.H.FirstOrDefault(h => h.V == v);

	public void TakeBoat(Coast.Harbour h, Coast.Boat pick = null)
	{
		var F = main.World?.Fishing; if (F == null || !F.Take(h, pick)) return; LeaveSub(true);
		CloseSheet(); CloseCard(); LeaveCab(); boatCam = "chase"; ShowBoatCard();
	}

	public bool HoldHelm;   // scenarios: the helm stays where it was put
	public void BoatCam(string c) { boatCam = c; if (c != "bridge") main.Cam.Cab = null; if (c == "free") main.Cam.Dist = 40; }
	HFlowContainer boatBtns; BoatPanel boatDial; string boatSig; double leaveT = -9; float mouseHelm; bool mouseHelming, trigUp, trigDown;

	/// the strip at the bottom: instruments (engine telegraph, speed, helm, hold and net) and under them what you can do now
	public void ShowBoatCard()
	{
		CloseBoatCard(); var F = main.World.Fishing; if (F.Drv == null) return;
		var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets();
		var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass }; boatCard = panel; panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(BoatPanel.W * S, vp.X - 16 * S);
		panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -6 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin;
		hud.AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		boatDial = new BoatPanel { Ui = this, CustomMinimumSize = new Vector2(w, 58 * w / BoatPanel.W) }; col.AddChild(boatDial);
		boatBtns = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center }; boatBtns.AddThemeConstantOverride("h_separation", (int)(4 * S)); boatBtns.AddThemeConstantOverride("v_separation", (int)(4 * S)); col.AddChild(boatBtns); boatSig = null; BoatButtons();
	}

	/// the main thing to do now: sell at a quay with fish on board, else the net
	public (string text, bool on, Action act) BoatAction()
	{
		var F = main.World.Fishing; var s = F.Of(F.Drv);
		if (F.AtQuay && s.Kg >= 1) return ($"Sell {s.Kg:0} kg · € {Money.F(F.Worth())}", true, F.SellSoon);
		if (F.Beasts?.Holding == true) return ($"Cut the net · € {Money.F(FishMonsters.CutCost)}", true, F.NetButton);
		if (s.Snag) return ("Stop to free the net", F.Order > 0, () => F.SetOrder(0));
		if (s.NetSt == "out") return ("Haul the net", true, F.NetButton);
		if (s.NetSt == "haul") return ("Hauling…", false, () => { });
		if (s.Mend > 0) return ("Mending the net…", false, () => { });
		if (s.Kg >= F.HoldKg - 1) return ("The hold is full", false, () => { });
		return (s.NetWant ? "Slowing down…" : "Set the net", !s.NetWant, F.NetButton);
	}
	void BoatButtons()
	{
		var F = main.World.Fishing; var s = F.Of(F.Drv); var act = BoatAction(); bool sonar = F.Owns("sonar"), quay = F.AtQuay;
		bool held = F.Beasts?.Holding == true, hurt = F.Beasts?.Damaged == true; string sig = $"{held}|{hurt}|{act.text}|{act.on}|{s.Lights}|{quay}|{sonar}|{F.SonarOn}|{Pad.Active}|{boatCam}"; if (sig == boatSig) return; boatSig = sig;
		foreach (var c in boatBtns.GetChildren()) { boatBtns.RemoveChild(c); c.QueueFree(); }
		Button B(string t, Action a, string id, bool primary = false, bool on = false, bool enabled = true)
		{ var x = Btn(t, a, primary, small: true); x.ToggleMode = on; x.ButtonPressed = on; x.Disabled = !enabled; SlimButton(x, primary && enabled, Keymap.Tag(id)); boatBtns.AddChild(x); return x; }
		B(act.text, () => BoatAction().act(), "boat.act", primary: true, enabled: act.on);
		if (quay) B("Upgrades", ShowBoatUpgrades, "boat.up");
		if (quay && hurt) B($"Repair · € {Money.F(F.Beasts.RepairCost)}", () => F.Beasts.Repair(), "boat.up");
		B("Prices", ShowMarket, "boat.market");
		B(held && !s.Lights ? "Lamps on it!" : "Lights", BoatLights, "boat.lights", primary: held && !s.Lights, on: s.Lights);
		if (sonar) B("Sonar", () => F.SonarOn = !F.SonarOn, "boat.sonar", on: F.SonarOn);
		B(boatCam == "chase" ? "View: behind" : boatCam == "bridge" ? "View: bridge" : "View: free", NextBoatCam, "boat.cam");
		B("Leave the boat", LeaveBoat, "boat.leave");
	}
	/// what the harbours nearby pay today and ask for, and what is in the hold
	public void ShowMarket()
	{
		var F = main.World.Fishing; var d = F.Drv; if (d == null) return; var s = F.Of(d); var b = Sheet("Fish prices");
		b.AddChild(Text(s.Kg < 1 ? "The hold is empty. A harbour pays less for a kind of fish after you sell it there, and more again after some days." : "In the hold: " + string.Join(", ", s.Lots.Select(l => $"{l.Kg:0} kg of {l.Fish} ({Fishing.Fresh(l) * 100:0} % fresh)")), 14));
		foreach (var h in main.World.Coast.H.OrderBy(h => new Vector2(h.X - d.X, h.Z - d.Z).Length()).Take(4))
		{
			var m = F.MarketOf(h); float dist = new Vector2(h.X - d.X, h.Z - d.Z).Length(); string where = dist < 1000 ? $"{dist:0} m" : $"{dist / 1000:0.0} km";
			b.AddChild(Text($"{h.V?.Name ?? "Harbour"} · {where}" + (s.Kg >= 1 ? $" · your catch now: € {Money.F(F.Quote(h, s.Lots))}" : ""), 15, true));
			b.AddChild(Text(string.Join(" · ", Fishing.Kinds.Select(k => $"{k.name} € {k.price * m.Dem[k.name]:0}{(m.Dem[k.name] > 1.08f ? " ▲" : m.Dem[k.name] < 0.85f ? " ▼" : "")}")) + " a kg", 13));
			if (WishText(m) is { } w) b.AddChild(Text(w, 13));
		}
	}
	string WishText(Fishing.Market m) => m.O is { } o ? $"Order: {o.Kg:0} kg of {o.Fish} within {Math.Max(1, (o.Until - m.Day) * 24):0} hours, +{Fishing.OrderBonus * 100:0} %" : null;
	/// the catch log: records and totals (a tab of Company)
	void CatchPage(VBoxContainer b)
	{
		var L = main.World.Fishing.Log1;
		b.AddChild(Text($"{L.Trips} catches sold · best trip € {Money.F(L.BestTrip)} · orders filled {L.Orders} · nets torn {L.Torn}", 14, true));
		var g = new GridContainer { Columns = 4 }; g.AddThemeConstantOverride("h_separation", (int)(16 * S)); b.AddChild(g);
		foreach (var h in new[] { "", "Sold", "Best haul", "Best price" }) g.AddChild(Val(h, 13));
		foreach (var k in Fishing.Kinds) { L.Fish.TryGetValue(k.name, out var r); g.AddChild(Val(Cap(k.name), 13)); g.AddChild(Val(r == null ? "–" : $"{Money.F(r.Kg)} kg", 13)); g.AddChild(Val(r == null ? "–" : $"{r.Best:0} kg", 13)); g.AddChild(Val(r == null || r.Pay <= 0 ? "–" : $"€ {r.Pay:0} a kg", 13)); }
	}
	void BoatLights() { var F = main.World.Fishing; var s = F.Of(F.Drv); s.Lights = !s.Lights; }
	void NextBoatCam() { BoatCam(boatCam == "chase" ? "bridge" : boatCam == "bridge" ? "free" : "chase"); if (boatCam == "free") main.Cam.Follow = null; }
	public void LeaveBoat() { main.World.Fishing.Leave(); CloseBoatCard(); main.Cam.Cab = null; main.Cam.Follow = null; }
	/// the boat or the aircraft: asked twice
	public void AskLeave()
	{
		double now = Time.GetTicksMsec() / 1000.0; bool fly = main.World.Plane?.On == true, sub = TheSub?.On == true; if (sub && TheSub.Under) { TheSub.Leave(); return; }
		if (now - leaveT < 3) { leaveT = -9; if (fly) LeavePlane(); else if (sub) LeaveSub(); else LeaveBoat(); } else { leaveT = now; Toast($"Press {Keymap.Tag("boat.leave")} again to leave the {(fly ? "aircraft" : sub ? "submarine" : "boat")}"); }
	}

	/// the boat's keys; true when used
	bool BoatKey(Key k)
	{
		var F = main.World?.Fishing; if (F?.Drv == null || main.World.Plane?.On == true) return false;
		switch (k)
		{
			case Key.W or Key.Up: F.SetOrder(F.Order + 1); return true;
			case Key.S or Key.Down: F.SetOrder(F.Order - 1); return true;
			case Key.Space: { var a = BoatAction(); if (a.on) a.act(); return true; }
			case Key.L: BoatLights(); return true;
			case Key.F: F.SetNetDepth((F.Of(F.Drv).NetD + 1) % 3); return true;
			case Key.M: ShowMarket(); return true;
			case Key.C: NextBoatCam(); return true;
			case Key.R when F.Owns("sonar"): F.SonarOn = !F.SonarOn; return true;
			case Key.U when F.AtQuay: if (F.Beasts?.Damaged != true || !F.Beasts.Repair()) ShowBoatUpgrades(); return true;
			case Key.Backspace: AskLeave(); return true;
		}
		return false;
	}
	/// the boat's pad buttons (the left stick steers, the triggers and D-pad up/down work the engine)
	public bool BoatPad(JoyButton b)
	{
		var F = main.World?.Fishing; if (F?.Drv == null || main.World.Plane?.On == true) return false;
		switch (b)
		{
			case JoyButton.DpadUp: return BoatKey(Key.W);
			case JoyButton.DpadDown: return BoatKey(Key.S);
			case JoyButton.A: return BoatKey(Key.Space);
			case JoyButton.B: F.SetOrder(0); return true;
			case JoyButton.X: return BoatKey(Key.L);
			case JoyButton.LeftStick: return BoatKey(Key.M);
			case JoyButton.RightStick: return BoatKey(Key.F);
			case JoyButton.Y: return BoatKey(Key.C);
			case JoyButton.LeftShoulder: return BoatKey(Key.R);
			case JoyButton.RightShoulder: return BoatKey(Key.U);
			case JoyButton.Back: AskLeave(); return true;
		}
		return false;
	}

	/// what the strips at the bottom share: the telegraph (click a step), the speed, the helm (hold the mouse left or right of its middle)
	public abstract partial class StripPanel : Control
	{
		public Ui Ui; public const float W = 760; protected const float X0 = 10, CW = 55; protected float K => Size.X / W; Font font;
		protected static readonly Color Cream = new("efe8d6"), Amber = new("ffb84a"), Dim = new(0.937f, 0.910f, 0.839f, 0.65f), Bad = new("ff7a5a"), Good = new("7ccf6b"); static readonly string[] Steps = { "Astern", "Stop", "Slow", "Half", "Full" };
		protected StripPanel() { MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.None; }
		public static int StepAt(float x) => x < X0 || x >= X0 + 5 * CW ? -9 : (int)((x - X0) / CW) - 1;
		protected void At() => DrawSetTransform(Vector2.Zero, 0, new Vector2(K, K));
		protected void Tx(string t, float x, float y, float size, Color c, int al = 0) { DrawSetTransform(Vector2.Zero, 0, Vector2.One); float k = K; int fs = (int)(size * k); float w = font.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X; DrawString(font, new Vector2(x * k - (al == 0 ? w / 2 : al > 0 ? w : 0), y * k), t, HorizontalAlignment.Left, -1, fs, c); At(); }
		protected void Rd(Rect2 r, Color c, int rad) => DrawStyleBox(new StyleBoxFlat { BgColor = c, CornerRadiusTopLeft = rad, CornerRadiusTopRight = rad, CornerRadiusBottomLeft = rad, CornerRadiusBottomRight = rad }, r);
		protected void Begin() { font = GetThemeDefaultFont(); At(); Rd(new Rect2(0, 0, W, 58), new Color(0.08f, 0.1f, 0.09f, 0.72f), 12); }
		/// the engine telegraph: the order lit; the small mark under it is what the boat does by now
		protected void Engine(int o, float v, Func<int, float> speed)
		{
			for (int i = 0; i < 5; i++) { bool on = i - 1 == o; Rd(new Rect2(X0 + i * CW + 1.5f, 17, CW - 3, 25), on ? (i == 1 ? Cream : Amber) : new Color(1, 1, 1, 0.1f), 6); Tx(Steps[i], X0 + (i + 0.5f) * CW, 34, 12, on ? new Color(0.12f, 0.1f, 0.08f) : Cream); }
			Tx("Engine", X0 + 3, 12.5f, 10, Dim, -1); Tx(Pad.Active ? "D-pad ▲▼" : "S ◂ ▸ W", X0 + 5 * CW - 3, 12.5f, 10, Dim, 1);
			float px, p = 1; { float[] vs = { speed(-1), 0, speed(1), speed(2), speed(3) }; for (int i = 0; i < 4; i++) if (v >= vs[i] && v <= vs[i + 1] + 0.01f) { p = i + (v - vs[i]) / Math.Max(0.01f, vs[i + 1] - vs[i]); break; } if (v > vs[4]) p = 4; px = X0 + (Math.Clamp(p, 0, 4) + 0.5f) * CW; }
			DrawLine(new Vector2(X0 + CW / 2, 49), new Vector2(X0 + 4.5f * CW, 49), new Color(1, 1, 1, 0.25f), 2); DrawColoredPolygon(new[] { new Vector2(px - 5, 54), new Vector2(px + 5, 54), new Vector2(px, 45) }, Cream);
		}
		protected void Speed(float v) { Tx($"{MathF.Abs(v) * 1.944f:0.0}", 318, 36, 21, Colors.White); Tx("knots", 318, 50, 10, Dim); }
		/// a pointer on an arc, middle = straight on
		protected void Helm(float steer)
		{
			var c0 = new Vector2(399, 52); DrawArc(c0, 32, MathF.PI * 1.17f, MathF.PI * 1.83f, 24, new Color(1, 1, 1, 0.3f), 4); float an = -MathF.PI / 2 + steer * 1.0f;
			for (int i = -1; i <= 1; i++) { var d = Vector2.FromAngle(-MathF.PI / 2 + i); DrawLine(c0 + d * 28, c0 + d * 36, Dim, 1.5f); }
			DrawLine(c0, c0 + Vector2.FromAngle(an) * 33, Amber, 3); DrawCircle(c0, 4, Amber); Tx(Pad.Active ? "Helm · stick" : "Helm · A D", 399, 12.5f, 10, Dim);
		}
	}

	/// the instruments, drawn: the telegraph (click a step), speed, the rudder (hold the mouse left or right of its middle), hold, net
	public partial class BoatPanel : StripPanel
	{
		public static int LaneAt(float x, float y) => x < 624 || x > 728 || y < 15 || y > 54 ? -1 : Math.Clamp((int)((y - 16) / 12.5f), 0, 2);
		public static Color FishCol(string f) => f switch { "herring" => new Color("9fdcff"), "mackerel" => new Color("4fa3e0"), "cod" => new Color("e0b765"), _ => new Color("d08a68") };
		public override void _GuiInput(InputEvent e)
		{
			var F = Ui.main.World?.Fishing; if (F?.Drv == null) return;
			if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
			{
				AcceptEvent(); if (!mb.Pressed) { Ui.mouseHelming = false; return; }
				float x = mb.Position.X / K; int st = StepAt(x); if (st > -9) F.SetOrder(st); else if (LaneAt(x, mb.Position.Y / K) is >= 0 and var ln) F.SetNetDepth(ln); else if (x > 352 && x < 446) { Ui.mouseHelming = true; Ui.mouseHelm = Math.Clamp((x - 399) / 36, -1, 1); }
			}
			else if (e is InputEventMouseMotion mm && Ui.mouseHelming) Ui.mouseHelm = Math.Clamp((mm.Position.X / K - 399) / 36, -1, 1);
		}
		public override void _Draw()
		{
			var F = Ui.main.World?.Fishing; if (F?.Drv == null) return; var s = F.Of(F.Drv); Color cream = Cream, amber = Amber, dim = Dim; Begin(); Engine(F.Order, s.V, F.OrderV); Speed(s.V); Helm(F.InSteer);
			if (F.Beasts?.On == true) { float hu = F.Beasts.Hull; Tx($"Hull {hu * 100:0} %", 318, 12.5f, 10, hu > 0.7f ? Dim : hu > 0.4f ? Amber : Bad); }
			// the hold: a part for each kind of fish, what is in the net behind it (paler); how fresh it all is
			float x1 = 458, wd = 150, hx = x1, hold = F.HoldKg, kg = s.Kg, fr = Fishing.Fresh(s); Tx($"{kg:0} / {hold:0} kg", x1, 12.5f, 10, cream, -1); if (kg >= 1) Tx($"{fr * 100:0} % fresh", x1 + wd, 12.5f, 10, fr > 0.85f ? new Color("9be08a") : fr > 0.6f ? amber : new Color("ff8a5a"), 1);
			Rd(new Rect2(x1, 17, wd, 11), new Color(1, 1, 1, 0.12f), 5);
			foreach (var l in s.Lots) { float lw = wd * l.Kg / hold; if (lw > 0.5f) DrawRect(new Rect2(hx, 18, Math.Min(lw, x1 + wd - hx), 9), FishCol(l.Fish)); hx += lw; }
			if (s.Fill > 1) DrawRect(new Rect2(hx, 18, Math.Clamp(wd * s.Fill / hold, 0, x1 + wd - hx), 9), new Color(1, 1, 1, 0.35f));
			Tx(F.NetText(), x1, 46, 12, s.Snag || s.Strain > 0.8f || F.Beasts?.Holding == true ? new Color("ff9a7a") : cream, -1);
			// the net in the water: three depths to choose from, the fish's depth when the sonar or the net finds it, the strain beside it
			Tx("Net depth · " + Keymap.Tag("boat.depth"), 624, 12.5f, 10, dim, -1); Tx("Strain", 754, 12.5f, 10, dim, 1);
			for (int i = 0; i < 3; i++) { bool on = s.NetD == i; Rd(new Rect2(624, 16 + i * 12.5f, 104, 11.5f), on ? amber : new Color(0.35f, 0.65f, 0.85f, 0.32f - i * 0.08f), 3); Tx(Fishing.NetName[i], 629, 25 + i * 12.5f, 9, on ? new Color(0.12f, 0.1f, 0.08f) : cream, -1); }
			float Ry(float dep) => 17 + dep * 36;
			if (F.DepthKnown && F.NearestShoal(F.Drv.X, F.Drv.Z) is { } sh)
			{
				float y = Math.Clamp(Ry(sh.at.Y), 20, 50); var fc = FishCol(sh.g.Fish); var ol = new Color(0.05f, 0.12f, 0.18f);
				foreach (var (g, c) in new[] { (1.5f, ol), (0f, fc) }) for (int i = 0; i < 2; i++) { float fx = 684 + i * 16, fy = y + (i == 0 ? -1 : 2); DrawColoredPolygon(new[] { new Vector2(fx - 6 - g, fy), new Vector2(fx, fy - 3 - g), new Vector2(fx + 5 + g, fy), new Vector2(fx, fy + 3 + g) }, c); DrawColoredPolygon(new[] { new Vector2(fx + 3 - g, fy), new Vector2(fx + 8 + g, fy - 3 - g), new Vector2(fx + 8 + g, fy + 3 + g) }, c); }
			}
			if (s.NetSt != null) { float y = Ry(s.NetY); DrawColoredPolygon(new[] { new Vector2(727, y), new Vector2(735, y - 5), new Vector2(735, y + 5) }, Colors.White); DrawLine(new Vector2(624, y), new Vector2(727, y), new Color(1, 1, 1, 0.55f), 1); }
			float st = Math.Clamp(s.Strain, 0, 1); Rd(new Rect2(741, 16, 10, 37), new Color(1, 1, 1, 0.12f), 3); if (st > 0.03f) Rd(new Rect2(741, 53 - 37 * st, 10, 37 * st), st > 0.82f ? new Color("ff5a3c") : st > 0.62f ? amber : new Color("7ccf6b"), 3);
		}
	}

	/// a click on a fishing boat (moored or at sea), else on a harbour's quay: take that boat / one of that harbour's
	public bool PickBoat(Vector2 at)
	{
		var F = main.World?.Fishing; var C = main.World?.Coast; var cam = GetViewport().GetCamera3D(); if (F == null || C == null || cam == null || !C.On) return false;
		Coast.Boat best = null; Coast.Harbour bh = null, quay = null; float bd = 45 * S, qd = 45 * S; float sea = C.Level;
		float Px(Vector3 w) => cam.IsPositionBehind(w - Origin.Shift) ? 1e9f : cam.UnprojectPosition(w - Origin.Shift).DistanceTo(at);
		foreach (var h in C.H)
		{
			foreach (var b in h.Boats)
			{
				if (b == F.Drv) continue; var s = F.Of(b); float y = s != null && !float.IsNaN(s.Py) ? s.Py : b.Y;
				foreach (float o in new[] { -4f, 0f, 4f })
				{
					float d = Px(new Vector3(b.X + MathF.Cos(b.Hd) * o, y + 2, b.Z + MathF.Sin(b.Hd) * o)); if (d < bd) { bd = d; best = b; bh = h; }
				}
			}
			float dq = Px(new Vector3(h.X, sea + 1.5f, h.Z)); if (dq < qd) { qd = dq; quay = h; }
		}
		if (main.World.SubView?.Parked is { } sp && Px(sp + Vector3.Up * 2) < bd) { TakeSub(TheSub.H); return true; }
		if (best != null) { TakeBoat(bh, best); return true; }
		if (quay != null) { TakeBoat(quay); return true; }
		return false;
	}

	public void CloseBoatCard() { if (boatCard != null && IsInstanceValid(boatCard)) boatCard.QueueFree(); boatCard = null; CloseSonar(); }
	void CloseSonar() { if (sonarScr != null && IsInstanceValid(sonarScr)) sonarScr.QueueFree(); sonarScr = null; }

	/// nets, engine and sonar: fitted at a harbour quay, for every boat you take out (kept with the store, so saved)
	void ShowBoatUpgrades()
	{
		var F = main.World.Fishing; var b = Sheet("Boat upgrades");
		b.AddChild(Text($"Fitted at a harbour quay; every boat you take out gets them. Now: hold {F.HoldKg:0} kg, top speed {F.SpeedMax * 1.944f:0} kn.", 14));
		foreach (var u in Fishing.Upgrades)
		{
			var id = u.id; var why = F.UpgradeBlock(id);
			b.AddChild(Text($"{u.name} · € {Money.F(u.price)}", 14, true)); b.AddChild(Text(u.what, 13));
			var bt = Btn(why == "owned" ? "Fitted ✔" : why != null ? $"Buy ({why})" : "Buy", () => { if (F.BuyUpgrade(id)) { CloseBoatCard(); ShowBoatUpgrades(); } });
			bt.Disabled = why != null; b.AddChild(bt);
		}
		// what the submarine's finds bring for the boat
		if (main.World.Shop?.There == true) { foreach (var f in main.World.Shop.Rows().Where(f => f.Id.StartsWith("boat"))) b.AddChild(Text($"{f.Row}: {(F.Owns(f.Id) ? f.Does + " ✔" : $"{char.ToLowerInvariant(f.Does[0]) + f.Does[1..]}, with a part from a wreck")}", 13)); b.AddChild(Btn("Workshop", () => ShowRack("shop"))); }
	}

	/// the sonar's tilted little screen at the right edge while the sonar is on
	void SonarTick()
	{
		var F = main.World?.Fishing; var sv = main.World?.SonarView;
		if (F?.SonarShown != true || sv == null) { if (sonarScr != null) CloseSonar(); return; }
		if (sonarScr == null || !IsInstanceValid(sonarScr))
		{
			sonarScr = sv.Scope(); sonarScr.SetAnchorsPreset(Control.LayoutPreset.TopRight); hud.AddChild(sonarScr);
		}
		// right edge, just above the boat card, up to 290 (scaled) across; smaller when the window is short
		var safe = SafeInsets(); float bottom = boatCard != null && IsInstanceValid(boatCard) ? boatCard.GetGlobalRect().Position.Y - 10 * S : GetViewport().GetVisibleRect().Size.Y - 10 * S;
		float sh = Math.Clamp(bottom - 10 * S - safe.Position.Y, 90 * S, 290 * SonarScope.Aspect * S), sz = sh / SonarScope.Aspect;
		sonarScr.OffsetRight = -12 * S - safe.Size.X; sonarScr.OffsetLeft = sonarScr.OffsetRight - sz; sonarScr.OffsetBottom = bottom; sonarScr.OffsetTop = bottom - sh;
		sonarScr.Step(GetProcessDeltaTime());
	}

	/// every frame while at the helm: keys and the stick, the card's text, the camera
	bool heldDist;
	void BoatTick(double delta)
	{
		var F = main.World?.Fishing; var b = F?.Drv;
		if (b == null) { if (boatCard != null) CloseBoatCard(); return; }
		if (boatCard == null) ShowBoatCard();
		// the helm: A/D, arrows, the left stick or the mouse on the rudder; it comes back to the middle when let go. The engine keeps its order
		float dt = (float)delta, ax = Input.GetJoyAxis(0, JoyAxis.LeftX); bool typing = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;
		float steer = typing || sheet != null ? 0 : Keymap.Axis("boat.helm");
		if (mouseHelming) steer = mouseHelm; if (sheet == null && MathF.Abs(ax) > 0.15f) steer = ax;
		if (steer != 0 || !HoldHelm) F.InSteer += Math.Clamp(steer - F.InSteer, -3.5f * dt, 3.5f * dt);
		bool ru = Input.GetJoyAxis(0, JoyAxis.TriggerRight) > 0.5f, rd = Input.GetJoyAxis(0, JoyAxis.TriggerLeft) > 0.5f; if (sheet == null) { if (ru && !trigUp) F.SetOrder(F.Order + 1); if (rd && !trigDown) F.SetOrder(F.Order - 1); } trigUp = ru; trigDown = rd;
		BoatButtons(); boatDial.QueueRedraw();
		SonarTick();
		// the camera: behind the boat (eased), on the bridge, or free round it
		var s = F.Of(b); float y = float.IsNaN(s.Py) ? b.Y : s.Py;
		if (boatCam == "bridge")
		{
			main.Cam.Cab = () =>
			{
				// the eye rides with the hull (else the wheelhouse would move through it); the horizon leans only as far as the setting says
				var B = CoastView.BoatBasis(b); var eye = new Vector3(b.X, y, b.Z) - B.Z * 3.95f + B.Y * 2.35f; float k = Settings.D.BoatSway;
				var up = Vector3.Up.Lerp(B.Y, k).Normalized(); var fwd = new Vector3(MathF.Cos(b.Hd), 0, MathF.Sin(b.Hd)).Lerp(-B.Z, k).Normalized(); fwd = (fwd - up * fwd.Dot(up)).Normalized();
				main.Cam.CabTilt = true; return new Transform3D(new Basis(fwd, up, fwd.Cross(up)), eye);
			};
		}
		else if (boatCam == "chase")
		{
			main.Cam.Cab = null; var want = new Vector3(b.X, y + 2, b.Z);
			main.Cam.Follow = () => want; main.Cam.Dist = Math.Clamp(main.Cam.Dist, 18, 60);
			float behind = MathF.Atan2(-MathF.Cos(b.Hd), -MathF.Sin(b.Hd));   // CameraRig: the camera sits at (sin yaw, cos yaw) from the target
			bool held = F.Beasts?.Holding == true; if (held) { behind += 2.15f; main.Cam.Dist = Mathf.Lerp(main.Cam.Dist, 25, Math.Min(1, (float)delta * 1.2f)); heldDist = true; } else if (heldDist) { main.Cam.Dist = Mathf.MoveToward(main.Cam.Dist, 40, (float)delta * 8); if (main.Cam.Dist > 39.5f) heldDist = false; }   // (something holds the stern: round to where you look it in the eye)
			main.Cam.Yaw = Mathf.LerpAngle(main.Cam.Yaw, behind, Math.Min(1, (float)delta * (held ? 1.3f : 2))); main.Cam.Pitch = Mathf.Lerp(main.Cam.Pitch, held ? 0.24f : 0.3f, Math.Min(1, (float)delta * 2));
		}
		else main.Cam.Follow = () => new Vector3(b.X, y + 2, b.Z);
	}
}
