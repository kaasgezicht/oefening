using Godot;
using System;
using System.Linq;

namespace Trein;

// The fishing boat you take out (world/Fishing.cs): a card at the bottom with the boat's state (speed, hold, nets, the nearest
// fishing ground and harbour), throttle and helm, the nets, selling, lights, the camera (chase, bridge, free) and leaving. Keyboard
// (arrows / WASD) and a gamepad's left stick steer too (the Steam Deck). From a harbour village's sheet: "Take a fishing boat out".
public partial class Ui
{
	PanelContainer boatCard; Label boatHud; HSlider thrS, helmS; string boatCam = "chase"; bool keySteer; Control sonarScr;

	public Coast.Harbour HarbourOf(Village v) => main.World?.Coast?.H.FirstOrDefault(h => h.V == v);

	public void TakeBoat(Coast.Harbour h, Coast.Boat pick = null)
	{
		var F = main.World?.Fishing; if (F == null || !F.Take(h, pick)) return;
		CloseSheet(); CloseCard(); LeaveCab(); boatCam = "chase"; ShowBoatCard();
	}

	public void BoatCam(string c) { boatCam = c; if (c != "bridge") main.Cam.Cab = null; if (c == "free") main.Cam.Dist = 40; }
	void ShowBoatCard()
	{
		CloseBoatCard(); var F = main.World.Fishing; if (F.Drv == null) return;
		var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets();
		var panel = new PanelContainer(); boatCard = panel; panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(680 * S, vp.X - 20 * S);
		panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -8 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin;
		hud.AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		var head = new HBoxContainer(); col.AddChild(head);
		var name = Text($"Fishing boat · {F.DrvH?.V?.Name ?? "harbour"}", 16, true); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; head.AddChild(name);
		head.AddChild(Btn("Leave", () => { F.Leave(); CloseBoatCard(); main.Cam.Cab = null; main.Cam.Follow = null; }, small: true));
		boatHud = Text(F.Hud(), 14); col.AddChild(boatHud);
		var d = Flow(col);
		HSlider Sl(string label, Action<float> set)
		{
			var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", (int)(6 * S)); h.AddChild(Val(label, 14));
			var s = new HSlider { MinValue = -1, MaxValue = 1, Step = 0.05, Value = 0, CustomMinimumSize = new Vector2(150 * S, 48 * S), FocusMode = Control.FocusModeEnum.None };
			s.ValueChanged += v => set((float)v); h.AddChild(s); d.AddChild(h); return s;
		}
		thrS = Sl("Throttle", v => F.InThr = v); helmS = Sl("Helm", v => F.InSteer = v);
		var r = Flow(col);
		r.AddChild(Btn("Nets", () => F.NetButton(), small: true));
		r.AddChild(Btn("Sell catch", () => F.Sell(), small: true));
		r.AddChild(Btn("Lights", () => { var s = F.Of(F.Drv); s.Lights = !s.Lights; }, small: true));
		r.AddChild(Btn("Upgrades", ShowBoatUpgrades, small: true));
		if (F.Owns("sonar")) r.AddChild(Btn("Sonar", () => F.SonarOn = !F.SonarOn, small: true));
		r.AddChild(Btn("Camera", () => { boatCam = boatCam == "chase" ? "bridge" : boatCam == "bridge" ? "free" : "chase"; if (boatCam != "bridge") main.Cam.Cab = null; if (boatCam == "free") { main.Cam.Follow = null; main.Cam.Dist = 40; } }, small: true));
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
		// keys and the stick (the sliders follow them; the throttle stays where it was left, like a boat's lever)
		float ax = Input.GetJoyAxis(0, JoyAxis.LeftX), ay = Input.GetJoyAxis(0, JoyAxis.LeftY);
		float steer = (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A) ? 1 : 0);
		if (MathF.Abs(ax) > 0.15f) steer = ax;
		float thr = (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S) ? 1 : 0);
		if (MathF.Abs(ay) > 0.2f) thr = -ay;
		if (steer != 0) { F.InSteer = steer; helmS?.SetValueNoSignal(steer); keySteer = true; }
		else if (keySteer) { keySteer = false; F.InSteer = 0; helmS?.SetValueNoSignal(0); }   // the helm comes back to the middle when let go
		if (thr != 0) { F.InThr = Math.Clamp(F.InThr + thr * (float)delta * 0.8f, -1, 1); thrS?.SetValueNoSignal(F.InThr); }
		if (boatHud != null) boatHud.Text = F.Hud();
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
