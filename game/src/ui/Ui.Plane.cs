using Godot;
using System;

namespace Trein;

// Flying the plane (world/Plane.cs): a card with speed, height, climb, throttle, gear and flaps; buttons for the gear, flaps, camera
// (chase, cockpit, free), assists, reset and leaving. Controls: a gamepad (left stick: bank and pitch, pull back to climb; triggers:
// throttle down/up; bumpers: rudder; A gear, Y flaps, B brakes), the keyboard (W/S or ↑/↓ pitch, A/D or ←/→ bank, Q/E rudder,
// Shift/Ctrl throttle, G gear, F flaps, B brakes, C camera). Keys ease in and out (Ease); there are no sliders.
public partial class Ui
{
	PanelContainer planeCard; Label planeHud; float kRoll, kPitch, kYaw; string planeCam = "chase"; Vector3 chaseEye; bool chaseInit;
	bool padA, padY, padB, padX, keyG, keyF, winchKey;

	public void PlaneCamera(string c) { planeCam = c; chaseInit = false; }
	public void Fly() => Fly(Plane.Stag);
	public void Fly(Plane.Spec kind)
	{
		var W = main.World; if (W?.Plane == null) return; CloseSheet(); CloseCard(); LeaveCab();
		var c = main.Cam.Target; W.Plane.Spawn(c.X, c.Z, main.Cam.Yaw + MathF.PI, kind); planeCam = "chase"; chaseInit = false; ShowPlaneCard();
	}

	void ShowPlaneCard()
	{
		ClosePlaneCard(); var PL = main.World.Plane; var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets();
		var panel = new PanelContainer(); planeCard = panel; panel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); float w = Math.Min(720 * S, vp.X - 20 * S);
		panel.CustomMinimumSize = new Vector2(w, 0); panel.OffsetLeft = -w / 2; panel.OffsetRight = w / 2; panel.OffsetBottom = -8 * S - safe.Size.Y; panel.GrowVertical = Control.GrowDirection.Begin;
		hud.AddChild(panel); var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		var head = new HBoxContainer(); col.AddChild(head); var name = Text(PL.K.Name, 16, true); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; head.AddChild(name);
		head.AddChild(Btn("Land / leave", () => { PL.On = false; ClosePlaneCard(); main.Cam.Cab = null; main.Cam.Target = PL.P; main.Cam.Dist = 60; }, small: true));
		planeHud = Text("", 14); col.AddChild(planeHud);
		col.AddChild(Text(PL.K == Plane.Heli ? "W/S nose · A/D tilt · Q/E turn · Shift/Ctrl collective · X/Z winch · C camera · N next objective" : "W/S pitch · A/D bank · Q/E rudder · Shift/Ctrl throttle · G gear · F flaps · B brakes · C camera · N next objective", 12));
		var r = Flow(col);
		if (PL.K != Plane.Heli) { r.AddChild(Btn("Gear", () => PL.Gear = 1 - PL.Gear, small: true)); r.AddChild(Btn("Flaps", () => PL.Flaps = (PL.Flaps + 1) % 3, small: true)); }
		r.AddChild(Btn("Brakes", () => PL.Brake = PL.Brake > 0.5f ? 0 : 1, small: true));
		if (PL.K == Plane.CL415) r.AddChild(Btn("Drop water", () => PL.Drop(), small: true));
		if (PL.K == Plane.Heli)
		{
			var RS = main.World.Rescue;
			Button Hold(string t, int d) { var bt = Btn(t, () => { }, small: true); bt.ButtonDown += () => RS.WinchDir = d; bt.ButtonUp += () => RS.WinchDir = 0; return bt; }
			r.AddChild(Hold("▼ Lower", -1)); r.AddChild(Hold("▲ Raise", 1)); r.AddChild(Btn("Missions", ShowMissions, small: true));
		}
		r.AddChild(Btn("Camera", CyclePlaneCam, small: true));
		r.AddChild(Btn(PL.Easy ? "Assists: on" : "Assists: off", () => { PL.Easy = !PL.Easy; ShowPlaneCard(); }, small: true));
		r.AddChild(Btn("Reset", () => { PL.Spawn(PL.P.X, PL.P.Z, 0, PL.K); chaseInit = false; ShowPlaneCard(); }, small: true));
	}
	/// the rescue missions on offer from the nearest helipad (or the current one, with cancel)
	void ShowMissions()
	{
		var W = main.World; var RS = W.Rescue; var b = Sheet("Rescue missions"); b.AddChild(Text($"{RS.Saved} lives saved, {RS.Lost} lost", 14));
		if (RS.M != null) { b.AddChild(Text(Rescue.Title(RS.M) + " — " + Rescue.What(RS.M), 14)); b.AddChild(Btn($"Cancel it (−€ {Money.F(Math.Max(1000, RS.M.Pay * 0.1f))})", () => { RS.Cancel(); CloseSheet(); })); return; }
		var pad = W.Plane.Pad(W.Plane.P); if (pad == null) { b.AddChild(Text("Missions are taken at a helipad: build an airstrip (a village sheet) and fly from it.", 14)); return; }
		var pv = new Vector3(pad.Value.x, W.T.SampleH(pad.Value.x, pad.Value.z), pad.Value.z);
		var offers = RS.Offers.Count > 0 ? RS.Offers : RS.Offer(pv); if (offers.Count == 0) b.AddChild(Text("No missions on offer just now.", 14));
		foreach (var m in offers) { var mm = m; b.AddChild(Text($"{Rescue.Title(m)} · {m.D / 1000:0.0} km · € {Money.F(m.Pay)}", 14, true)); b.AddChild(Text(Rescue.What(m), 13)); b.AddChild(Btn("Accept", () => { RS.Accept(mm, pv, pad.Value.h); CloseSheet(); }, small: true)); }
	}

	bool camKey;
	void CyclePlaneCam() { planeCam = planeCam == "chase" ? "cockpit" : planeCam == "cockpit" ? "free" : "chase"; chaseInit = false; if (planeCam == "free") { main.Cam.Cab = null; main.Cam.Dist = 30; } }

	void ClosePlaneCard() { if (planeCard != null && IsInstanceValid(planeCard)) planeCard.QueueFree(); planeCard = null; }

	void PlaneTick(double delta)
	{
		var PL = main.World?.Plane; if (PL == null || !PL.On) { if (planeCard != null) { ClosePlaneCard(); main.Cam.Cab = null; } return; }
		if (planeCard == null) ShowPlaneCard();
		float dt = (float)delta;
		// stick, triggers, bumpers, buttons (edges); then the keys; else the sliders
		float lx = Input.GetJoyAxis(0, JoyAxis.LeftX), ly = Input.GetJoyAxis(0, JoyAxis.LeftY), lt = Input.GetJoyAxis(0, JoyAxis.TriggerLeft), rt = Input.GetJoyAxis(0, JoyAxis.TriggerRight);
		bool K(Key a, Key b = Key.None) => Input.IsKeyPressed(a) || (b != Key.None && Input.IsKeyPressed(b));
		// keys are all-or-nothing: they ease in (about 0.4 s to full) and back to centre a little faster, like a stick on springs;
		// a held key keeps pushing, a released one lets go (nothing stays latched)
		static float Ease(float cur, float want, float dt) { float r = want == 0 || MathF.Sign(want) != MathF.Sign(cur) ? 5f : 2.6f; return cur + Math.Clamp(want - cur, -r * dt, r * dt); }
		bool typing = GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;
		float kr = typing ? 0 : (K(Key.D, Key.Right) ? 1 : 0) - (K(Key.A, Key.Left) ? 1 : 0), kp = typing ? 0 : (K(Key.S, Key.Down) ? 1 : 0) - (K(Key.W, Key.Up) ? 1 : 0);
		float ky = typing ? 0 : (K(Key.E) || Input.IsJoyButtonPressed(0, JoyButton.RightShoulder) ? 1 : 0) - (K(Key.Q) || Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder) ? 1 : 0);
		kRoll = Ease(kRoll, kr, dt); kPitch = Ease(kPitch, kp, dt); kYaw = Ease(kYaw, ky, dt);
		float roll = kRoll, pitch = kPitch;
		if (MathF.Abs(lx) > 0.12f) roll = lx; if (MathF.Abs(ly) > 0.12f) pitch = ly;   // pull back (stick down) to climb
		PL.Roll = roll; PL.Pitch = pitch; PL.Yaw = kYaw;
		float thr = (typing ? 0 : (K(Key.Shift) ? 1 : 0) - (K(Key.Ctrl) ? 1 : 0)) + rt - lt; if (MathF.Abs(thr) > 0.05f) PL.Thr = Math.Clamp(PL.Thr + thr * dt * 0.6f, 0, 1);
		bool cDown = !typing && K(Key.C); if (cDown && !camKey) CyclePlaneCam(); camKey = cDown;
		bool a = Input.IsJoyButtonPressed(0, JoyButton.A) || K(Key.G); if (a && !padA) PL.Gear = 1 - PL.Gear; padA = a;
		bool y = Input.IsJoyButtonPressed(0, JoyButton.Y) || K(Key.F); if (y && !padY) PL.Flaps = (PL.Flaps + 1) % 3; padY = y;
		if (PL.K == Plane.Heli) { var RS = main.World.Rescue; int wd = (K(Key.X) || Input.IsJoyButtonPressed(0, JoyButton.DpadUp) ? 1 : 0) - (K(Key.Z) || Input.IsJoyButtonPressed(0, JoyButton.DpadDown) ? 1 : 0); if (wd != 0 || winchKey) { RS.WinchDir = wd; winchKey = wd != 0; } }
		bool xd = Input.IsJoyButtonPressed(0, JoyButton.X) || K(Key.Space); if (xd && !padX) PL.Drop(); padX = xd;
		bool b = Input.IsJoyButtonPressed(0, JoyButton.B) || K(Key.B); if (b) PL.Brake = 1; else if (padB) PL.Brake = 0; padB = b;
		if (planeHud != null)
		{
			float alt = PL.P.Y - main.World.Plane.Ground(PL.P.X, PL.P.Z);
			planeHud.Text = $"{PL.Speed * 3.6f:0} km/h · {alt:0} m {(PL.OnWater ? "on the water" : "above the ground")} · climb {PL.V.Y:+0.0;-0.0} m/s · {(PL.K == Plane.Heli ? "collective" : "throttle")} {PL.Thr * 100:0} %" + (PL.K == Plane.Heli ? "" : $" · gear {(PL.Gear == 1 ? "down" : "up")} · flaps {PL.Flaps}") + (PL.Crashed ? $" · {PL.Why}" : "") + (PL.Bridges > 0 ? $" · {PL.Bridges} bridges" : "") + (PL.K == Plane.Heli ? main.World.Rescue.Hud() : "") + (PL.K == Plane.CL415 ? $" · water {PL.WaterKg:0} L" + main.World.Fires.Hud(PL.P) : "");
		}
		// the camera: behind and above, easing after the plane; in the cockpit; or free round it
		var fwd = PL.Q * Vector3.Right; var up = PL.Q * Vector3.Up;
		main.World.PlaneView.Cockpit = planeCam == "cockpit";
		if (planeCam == "cockpit") main.Cam.Cab = () => new Transform3D(new Basis(PL.Q), PL.P + PL.Q * PL.K.Eye);
		else if (planeCam == "chase")
		{
			var flat = new Vector3(fwd.X, 0, fwd.Z).Normalized(); var want = PL.P - flat * 16 + Vector3.Up * 4.5f;
			if (!chaseInit) { chaseEye = want; chaseInit = true; } chaseEye = chaseEye.Lerp(want, Math.Min(1, dt * 7));   // close behind even at 300 km/h
			var look = PL.P + fwd * 6; var X = (look - chaseEye).Normalized(); var Z = X.Cross(Vector3.Up).Normalized(); var Yv = Z.Cross(X);
			main.Cam.Cab = () => new Transform3D(new Basis(X, Yv, Z), chaseEye);
		}
		else { main.Cam.Cab = null; main.Cam.Follow = () => PL.P; }
	}
}
