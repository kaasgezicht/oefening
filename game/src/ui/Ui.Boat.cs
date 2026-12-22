using Godot;
using System;
using System.Linq;

namespace Trein;

// The fishing boat you take out (world/Fishing.cs). At the bottom: an engine telegraph with steps (astern, stop, slow, half, full: W/S,
// D-pad up/down, triggers or a click), the speed, the rudder (A/D, left stick; springs back), the hold and the net, and buttons for only
// what makes sense now (Space / A: set or haul the net, sell at a quay). From a harbour village's sheet: "Take a fishing boat out".
public partial class Ui
{
	PanelContainer boatCard; string boatCam = "chase"; Control sonarScr;

	public Coast.Harbour HarbourOf(Village v) => main.World?.Coast?.H.FirstOrDefault(h => h.V == v);

	public void TakeBoat(Coast.Harbour h, Coast.Boat pick = null)
	{
		var F = main.World?.Fishing; if (F == null || !F.Take(h, pick)) return;
		CloseSheet(); CloseCard(); LeaveCab(); boatCam = "chase"; ShowBoatCard();
	}

	public bool HoldHelm;   // scenarios: the helm stays where it was put
	public void BoatCam(string c) { boatCam = c; if (c != "bridge") main.Cam.Cab = null; if (c == "free") main.Cam.Dist = 40; }
	HFlowContainer boatBtns; BoatPanel boatDial; string boatSig; double leaveT = -9; float mouseHelm; bool mouseHelming, trigUp, trigDown;

	/// the strip at the bottom: instruments (engine telegraph, speed, helm, hold and net) and under them what you can do now
	void ShowBoatCard()
	{
		CloseBoatCard(); var F = main.World.Fishing; if (F.Drv == null) return;
		var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets();
		var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass }; boatCard = panel; panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(640 * S, vp.X - 16 * S);
		panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -6 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin;
		hud.AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		boatDial = new BoatPanel { Ui = this, CustomMinimumSize = new Vector2(w, 58 * w / 640) }; col.AddChild(boatDial);
		boatBtns = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center }; boatBtns.AddThemeConstantOverride("h_separation", (int)(4 * S)); boatBtns.AddThemeConstantOverride("v_separation", (int)(4 * S)); col.AddChild(boatBtns); boatSig = null; BoatButtons();
	}

	/// the main thing to do now: sell at a quay with fish on board, else the net
	public (string text, bool on, Action act) BoatAction()
	{
		var F = main.World.Fishing; var s = F.Of(F.Drv);
		if (F.AtQuay && s.Kg >= 1) return ($"Sell {s.Kg:0} kg · € {Money.F(F.Worth())}", true, F.SellSoon);
		if (s.NetSt == "out") return ("Haul the net", true, F.NetButton);
		if (s.NetSt == "haul") return ("Hauling…", false, () => { });
		if (s.Kg >= F.HoldKg) return ("The hold is full", false, () => { });
		return (s.NetWant ? "Slowing down…" : "Set the net", !s.NetWant, F.NetButton);
	}
	void BoatButtons()
	{
		var F = main.World.Fishing; var s = F.Of(F.Drv); var act = BoatAction(); bool sonar = F.Owns("sonar"), quay = F.AtQuay;
		string sig = $"{act.text}|{act.on}|{s.Lights}|{quay}|{sonar}|{F.SonarOn}|{Pad.Active}|{boatCam}"; if (sig == boatSig) return; boatSig = sig;
		foreach (var c in boatBtns.GetChildren()) { boatBtns.RemoveChild(c); c.QueueFree(); }
		Button B(string t, Action a, string key, string pad, bool primary = false, bool on = false, bool enabled = true)
		{ var x = Btn(t, a, primary, small: true); x.ToggleMode = on; x.ButtonPressed = on; x.Disabled = !enabled; SlimButton(x, primary && enabled, Pad.Active ? pad : key); boatBtns.AddChild(x); return x; }
		B(act.text, () => BoatAction().act(), "Space", "A", primary: true, enabled: act.on);
		if (quay) B("Upgrades", ShowBoatUpgrades, "U", "RB");
		B("Lights", BoatLights, "L", "X", on: s.Lights);
		if (sonar) B("Sonar", () => F.SonarOn = !F.SonarOn, "R", "LB", on: F.SonarOn);
		B(boatCam == "chase" ? "View: behind" : boatCam == "bridge" ? "View: bridge" : "View: free", NextBoatCam, "C", "Y");
		B("Leave the boat", LeaveBoat, "⌫", "View");
	}
	void BoatLights() { var F = main.World.Fishing; var s = F.Of(F.Drv); s.Lights = !s.Lights; }
	void NextBoatCam() { BoatCam(boatCam == "chase" ? "bridge" : boatCam == "bridge" ? "free" : "chase"); if (boatCam == "free") main.Cam.Follow = null; }
	void LeaveBoat() { main.World.Fishing.Leave(); CloseBoatCard(); main.Cam.Cab = null; main.Cam.Follow = null; }
	void AskLeave() { double now = Time.GetTicksMsec() / 1000.0; if (now - leaveT < 3) LeaveBoat(); else { leaveT = now; Toast($"Press {(Pad.Active ? "View" : "Backspace")} again to leave the boat"); } }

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
			case Key.C: NextBoatCam(); return true;
			case Key.R when F.Owns("sonar"): F.SonarOn = !F.SonarOn; return true;
			case Key.U when F.AtQuay: ShowBoatUpgrades(); return true;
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
			case JoyButton.Y: return BoatKey(Key.C);
			case JoyButton.LeftShoulder: return BoatKey(Key.R);
			case JoyButton.RightShoulder: return BoatKey(Key.U);
			case JoyButton.Back: AskLeave(); return true;
		}
		return false;
	}

	/// the instruments, drawn: the telegraph (click a step), speed, the rudder (hold the mouse left or right of its middle), hold, net
	public partial class BoatPanel : Control
	{
		public Ui Ui; const float W = 640, X0 = 10, CW = 55; float K => Size.X / W;
		public BoatPanel() { MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.None; }
		public static int StepAt(float x) => x < X0 || x >= X0 + 5 * CW ? -9 : (int)((x - X0) / CW) - 1;
		public override void _GuiInput(InputEvent e)
		{
			var F = Ui.main.World?.Fishing; if (F?.Drv == null) return;
			if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
			{
				AcceptEvent(); if (!mb.Pressed) { Ui.mouseHelming = false; return; }
				float x = mb.Position.X / K; int st = StepAt(x); if (st > -9) F.SetOrder(st); else if (x > 352 && x < 446) { Ui.mouseHelming = true; Ui.mouseHelm = Math.Clamp((x - 399) / 36, -1, 1); }
			}
			else if (e is InputEventMouseMotion mm && Ui.mouseHelming) Ui.mouseHelm = Math.Clamp((mm.Position.X / K - 399) / 36, -1, 1);
		}
		public override void _Draw()
		{
			var F = Ui.main.World?.Fishing; if (F?.Drv == null) return; var s = F.Of(F.Drv); float k = K; var font = GetThemeDefaultFont(); var cream = new Color("efe8d6"); var amber = new Color("ffb84a"); var dim = new Color(cream, 0.65f);
			void At() => DrawSetTransform(Vector2.Zero, 0, new Vector2(k, k));
			void Tx(string t, float x, float y, float size, Color c, int al = 0) { DrawSetTransform(Vector2.Zero, 0, Vector2.One); int fs = (int)(size * k); float w = font.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X; DrawString(font, new Vector2(x * k - (al == 0 ? w / 2 : al > 0 ? w : 0), y * k), t, HorizontalAlignment.Left, -1, fs, c); At(); }
			void Rd(Rect2 r, Color c, int rad) => DrawStyleBox(new StyleBoxFlat { BgColor = c, CornerRadiusTopLeft = rad, CornerRadiusTopRight = rad, CornerRadiusBottomLeft = rad, CornerRadiusBottomRight = rad }, r);
			At(); Rd(new Rect2(0, 0, W, 58), new Color(0.08f, 0.1f, 0.09f, 0.72f), 12);
			// the engine telegraph: the order lit; the small mark under it is what the boat does by now
			string[] nm = { "Astern", "Stop", "Slow", "Half", "Full" }; int o = F.Order;
			for (int i = 0; i < 5; i++) { bool on = i - 1 == o; Rd(new Rect2(X0 + i * CW + 1.5f, 17, CW - 3, 25), on ? (i == 1 ? cream : amber) : new Color(1, 1, 1, 0.1f), 6); Tx(nm[i], X0 + (i + 0.5f) * CW, 34, 12, on ? new Color(0.12f, 0.1f, 0.08f) : cream); }
			Tx("Engine", X0 + 3, 12.5f, 10, dim, -1); Tx(Pad.Active ? "D-pad ▲▼" : "S ◂ ▸ W", X0 + 5 * CW - 3, 12.5f, 10, dim, 1);
			float v = s.V, px = X0 + CW * 1.5f; { float p = 1; float[] vs = { F.OrderV(-1), 0, F.OrderV(1), F.OrderV(2), F.OrderV(3) }; for (int i = 0; i < 4; i++) if (v >= vs[i] && v <= vs[i + 1] + 0.01f) { p = i + (v - vs[i]) / Math.Max(0.01f, vs[i + 1] - vs[i]); break; } if (v > vs[4]) p = 4; px = X0 + (Math.Clamp(p, 0, 4) + 0.5f) * CW; }
			DrawLine(new Vector2(X0 + CW / 2, 49), new Vector2(X0 + 4.5f * CW, 49), new Color(1, 1, 1, 0.25f), 2); DrawColoredPolygon(new[] { new Vector2(px - 5, 54), new Vector2(px + 5, 54), new Vector2(px, 45) }, cream);
			// speed
			Tx($"{MathF.Abs(v) * 1.944f:0.0}", 318, 36, 21, Colors.White); Tx("knots", 318, 50, 10, dim);
			// the rudder: a pointer on an arc, middle = straight on
			var c0 = new Vector2(399, 52); DrawArc(c0, 32, MathF.PI * 1.17f, MathF.PI * 1.83f, 24, new Color(1, 1, 1, 0.3f), 4); float an = -MathF.PI / 2 + F.InSteer * 1.0f;
			for (int i = -1; i <= 1; i++) { var d = Vector2.FromAngle(-MathF.PI / 2 + i); DrawLine(c0 + d * 28, c0 + d * 36, dim, 1.5f); }
			DrawLine(c0, c0 + Vector2.FromAngle(an) * 33, amber, 3); DrawCircle(c0, 4, amber); Tx(Pad.Active ? "Helm · stick" : "Helm · A D", 399, 12.5f, 10, dim);
			// the hold and the net
			float x1 = 458, wd = 172, fill = Math.Clamp(s.Kg / F.HoldKg, 0, 1); Tx("Hold", x1, 12.5f, 10, dim, -1); Tx($"{s.Kg:0} / {F.HoldKg:0} kg", x1 + wd, 12.5f, 10, cream, 1);
			Rd(new Rect2(x1, 17, wd, 11), new Color(1, 1, 1, 0.12f), 5); if (fill > 0.01f) Rd(new Rect2(x1, 17, Math.Max(10, wd * fill), 11), fill >= 0.999f ? new Color("ff8a5a") : new Color("5ad1ff"), 5);
			if (s.Fill > 0) { float f2 = Math.Clamp(s.Fill / F.HoldKg, 0, 1 - fill); Rd(new Rect2(x1 + wd * fill, 17, wd * f2, 11), new Color(0.35f, 0.82f, 1, 0.4f), 3); }
			Tx(F.NetText(), x1, 46, 12, cream, -1);
		}
	}

	/// a click on a fishing boat (moored or at sea), else on a harbour's quay: take that boat / one of that harbour's
	public bool PickBoat(Vector2 at)
	{
		var F = main.World?.Fishing; var C = main.World?.Coast; var cam = GetViewport().GetCamera3D(); if (F == null || C == null || cam == null || !C.On) return false;
		Coast.Boat best = null; Coast.Harbour bh = null, quay = null; float bd = 45 * S, qd = 45 * S; float sea = main.World.T.Sea ?? 0;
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
		if (best != null) { TakeBoat(bh, best); return true; }
		if (quay != null) { TakeBoat(quay); return true; }
		return false;
	}

	void CloseBoatCard() { if (boatCard != null && IsInstanceValid(boatCard)) boatCard.QueueFree(); boatCard = null; CloseSonar(); }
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
	}

	/// the sonar's round screen at the right edge while the sonar is on
	void SonarTick()
	{
		var F = main.World?.Fishing; var sv = main.World?.SonarView;
		if (F?.SonarShown != true || sv == null) { if (sonarScr != null) CloseSonar(); return; }
		if (sonarScr == null || !IsInstanceValid(sonarScr))
		{
			sonarScr = sv.SonarScreen(); sonarScr.SetAnchorsPreset(Control.LayoutPreset.TopRight); hud.AddChild(sonarScr);
		}
		// right edge, just above the boat card, up to 220 (scaled) across; smaller when the window is short
		var safe = SafeInsets(); float bottom = boatCard != null && IsInstanceValid(boatCard) ? boatCard.GetGlobalRect().Position.Y - 10 * S : GetViewport().GetVisibleRect().Size.Y - 10 * S;
		float sz = Math.Clamp(bottom - 10 * S - safe.Position.Y, 90 * S, 220 * S);
		sonarScr.OffsetRight = -12 * S - safe.Size.X; sonarScr.OffsetLeft = sonarScr.OffsetRight - sz; sonarScr.OffsetBottom = bottom; sonarScr.OffsetTop = bottom - sz;
		sv.UpdateScreen(sonarScr);
	}

	/// every frame while at the helm: keys and the stick, the card's text, the camera
	void BoatTick(double delta)
	{
		var F = main.World?.Fishing; var b = F?.Drv;
		if (b == null) { if (boatCard != null) CloseBoatCard(); return; }
		if (boatCard == null) ShowBoatCard();
		// the helm: A/D, arrows, the left stick or the mouse on the rudder; it comes back to the middle when let go. The engine keeps its order
		float dt = (float)delta, ax = Input.GetJoyAxis(0, JoyAxis.LeftX); bool typing = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;
		float steer = typing || sheet != null ? 0 : (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A) ? 1 : 0);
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
			main.Cam.Yaw = Mathf.LerpAngle(main.Cam.Yaw, behind, Math.Min(1, (float)delta * 2)); main.Cam.Pitch = Mathf.Lerp(main.Cam.Pitch, 0.3f, Math.Min(1, (float)delta * 2));
		}
		else main.Cam.Follow = () => new Vector3(b.X, y + 2, b.Z);
	}
}
