using Godot;
using System;
using System.Linq;

namespace Trein;

// The fishing boat you take out (world/Fishing.cs): a card at the bottom with the boat's state (speed, hold, nets, the nearest
// fishing ground and harbour), throttle and helm, the nets, selling, lights, the camera (chase, bridge, free) and leaving. Keyboard
// (arrows / WASD) and a gamepad's left stick steer too (the Steam Deck). From a harbour village's sheet: "Take a fishing boat out".
public partial class Ui
{
	PanelContainer boatCard; Label boatHud; HSlider thrS, helmS; string boatCam = "chase"; bool keySteer;

	public Coast.Harbour HarbourOf(Village v) => main.World?.Coast?.H.FirstOrDefault(h => h.V == v);

	public void TakeBoat(Coast.Harbour h)
	{
		var F = main.World?.Fishing; if (F == null || !F.Take(h)) return;
		CloseSheet(); CloseCard(); LeaveCab(); boatCam = "chase"; ShowBoatCard();
	}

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
		r.AddChild(Btn("Camera", () => { boatCam = boatCam == "chase" ? "bridge" : boatCam == "bridge" ? "free" : "chase"; if (boatCam != "bridge") main.Cam.Cab = null; if (boatCam == "free") { main.Cam.Follow = null; main.Cam.Dist = 40; } }, small: true));
	}
	void CloseBoatCard() { if (boatCard != null && IsInstanceValid(boatCard)) boatCard.QueueFree(); boatCard = null; }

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
		// the camera: behind the boat (eased), on the bridge, or free round it
		var s = F.Of(b); float y = float.IsNaN(s.Py) ? b.Y : s.Py;
		if (boatCam == "bridge")
		{
			main.Cam.Cab = () =>
			{
				float c = MathF.Cos(b.Hd), sn = MathF.Sin(b.Hd); var fwd = new Vector3(c, 0, sn); var eye = new Vector3(b.X, y, b.Z) + fwd * 3.95f + Vector3.Up * 2.35f;
				return new Transform3D(new Basis(fwd, Vector3.Up, fwd.Cross(Vector3.Up)), eye);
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
