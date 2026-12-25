using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The orbit camera around a point on the ground, like the web version: one finger turns, two fingers pan, pinch zooms and
// twist turns; mouse: left drag turns, right drag pans, wheel zooms, the mouse at the window's edge pans; macOS trackpad twist turns
// round the middle of the screen (MacGestures); keys (when Free): WASD/arrows pan, Q/E turn, R/F zoom. Ground(x, z) keeps the target on the land.
public partial class CameraRig : Camera3D
{
	public Vector3 Target = new(0, 0, 0);
	public float Dist = 30f, Yaw = 0.6f, Pitch = 0.45f;
	public float MinDist = 2f, MaxDist = 9000f;
	public Func<float, float, float> Ground, Waves;
	public Func<Vector3?> Follow;   // ride along with something (a train); panning lets go
	public bool Below; public float BelowK { get; private set; }   // follows something under water: it stays under the waves (0..1: how far it is by now)
	public bool CabTilt;            // the view leans with the cab (a boat's bridge)
	public Func<Transform3D?> Cab;  // ride in a cab: the eye's place and frame (x forward); drags look around
	public float LookYaw, LookPitch;
	public Vector3? Goal;   // glide the target there (the build tool following the track end)
	public Func<bool> Free;  // the map view is the player's (no sheet open, not flying or steering a boat): edge panning and keys work
	float edgeT, edgeV;
	bool mouseIn;   // set by real mouse motion over the window (not at start: the pointer may rest in a corner, or be headless)
	readonly Dictionary<int, Vector2> touches = new();
	Vector2 lastMid; float lastSpan, lastAngle;
	bool rmb, lmb;

	public override void _Ready() { Current = true; Near = 0.25f; Far = 20000f; MacGestures.Start(); }

	public override void _Notification(int what)
	{
		if (what == NotificationWMMouseExit || what == NotificationApplicationFocusOut) { mouseIn = false; edgeT = 0; edgeV = 0; }
		else if (what == NotificationWMMouseEnter && DisplayServer.GetName() != "headless") mouseIn = true;
	}

	/// the player's own steering each frame: the trackpad twist, the mouse at the window's edge, the keys
	void Steer(float dt)
	{
		float deg = MacGestures.Take();
		if (deg != 0 && Cab == null) { Goal = null; Yaw -= Mathf.DegToRad(deg); }   // AppKit: counter-clockwise positive; turns the world with the fingers
		if (Cab != null || Free?.Invoke() != true) { edgeT = 0; edgeV = 0; return; }
		var mv = Vector2.Zero;
		// the mouse resting at the edge of the window (a short wait first, so leaving the window past the edge does not pan)
		var vp = GetViewport(); var size = vp.GetVisibleRect().Size; var m = vp.GetMousePosition();
		float zone = 4 * Math.Max(1f, DisplayServer.ScreenGetScale());
		bool edgeOk = mouseIn && !lmb && !rmb && touches.Count == 0 && !DisplayServer.IsTouchscreenAvailable() && DisplayServer.WindowIsFocused()
			&& m.X >= -1 && m.Y >= -1 && m.X <= size.X + 1 && m.Y <= size.Y + 1;
		var e = Vector2.Zero;
		if (edgeOk) { if (m.X <= zone) e.X = -1; else if (m.X >= size.X - 1 - zone) e.X = 1; if (m.Y <= zone) e.Y = -1; else if (m.Y >= size.Y - 1 - zone) e.Y = 1; }
		if (e != Vector2.Zero) { edgeT += dt; if (edgeT > 0.12f) edgeV = Math.Min(1, edgeV + dt * 2.5f); } else { edgeT = 0; edgeV = Math.Max(0, edgeV - dt * 6); }
		if (e != Vector2.Zero) mv += e.Normalized() * edgeV;
		// keys (not while typing in a text field)
		var fo = vp.GuiGetFocusOwner(); bool typing = fo is LineEdit or TextEdit;
		if (!typing && !Input.IsKeyPressed(Key.Meta) && !Input.IsKeyPressed(Key.Ctrl))
		{
			var k = new Vector2(Keymap.Axis("cam.pan"), Keymap.Axis("cam.pan", 2));
			if (k != Vector2.Zero) mv += k.Normalized() * (Input.IsKeyPressed(Key.Shift) ? 2.2f : 1);
			float turn = Keymap.Axis("cam.turn");
			if (turn != 0) { Goal = null; Yaw -= turn * dt * 1.6f; }
			float zoom = Keymap.Axis("cam.zoom");
			if (zoom != 0) Dist *= MathF.Exp(zoom * dt * 1.8f);
		}
		// screen pixels a second (Pan scales them by the distance): the mouse pushes into the view (up the screen = forwards)
		if (mv != Vector2.Zero) Pan(new Vector2(-mv.X, -mv.Y) * dt * 650);
	}

	/// a button or finger let go counts wherever it happens: a click that picked something is handled by the interface and never comes to _UnhandledInput (the view then kept turning with the mouse)
	public override void _Input(InputEvent e)
	{
		if (e is InputEventMouseButton { Pressed: false } b) { if (b.ButtonIndex == MouseButton.Left) lmb = false; if (b.ButtonIndex == MouseButton.Right) rmb = false; }
		else if (e is InputEventScreenTouch { Pressed: false } t && touches.Remove(t.Index)) ResetMulti();
	}

	public override void _UnhandledInput(InputEvent e)
	{
		float S = Math.Max(1f, DisplayServer.ScreenGetScale());
		switch (e)
		{
			case InputEventScreenTouch t:
				if (t.Pressed) touches[t.Index] = t.Position; else touches.Remove(t.Index);
				ResetMulti(); break;
			case InputEventScreenDrag d:
				if (!touches.ContainsKey(d.Index)) touches[d.Index] = d.Position;
				var prev = touches[d.Index]; touches[d.Index] = d.Position;
				if (touches.Count == 1) Turn((d.Position - prev) / S);
				else if (touches.Count >= 2) Multi();
				break;
			case InputEventMouseButton b:
				if (b.ButtonIndex == MouseButton.Left) lmb = b.Pressed;
				if (b.ButtonIndex == MouseButton.Right) rmb = b.Pressed;
				if (b.Pressed && b.ButtonIndex == MouseButton.WheelUp && !OverUi()) Dist *= 0.88f;
				if (b.Pressed && b.ButtonIndex == MouseButton.WheelDown && !OverUi()) Dist /= 0.88f;
				break;
			// trackpad (macOS sends gestures for it; a mouse wheel still comes as wheel steps):
			// two-finger scroll pans the map; with ⌥ it turns and tilts; with ⇧ it zooms; pinch zooms
			case InputEventPanGesture pg:
				if (OverUi()) break;   // scrolling a list (even past its end) never moves the map
				if (pg.AltPressed) Turn(pg.Delta * 9);
				else if (pg.ShiftPressed) Dist *= MathF.Exp(pg.Delta.Y * 0.04f);
				else Pan(-pg.Delta * 9);
				GetViewport().SetInputAsHandled(); break;
			case InputEventMagnifyGesture mg:
				if (OverUi()) break;
				if (mg.Factor > 0.01f) Dist /= mg.Factor; GetViewport().SetInputAsHandled(); break;
			case InputEventMouseMotion m when m.Device != -1 || !DisplayServer.IsTouchscreenAvailable():
				if (m.Relative != Vector2.Zero && DisplayServer.GetName() != "headless") mouseIn = true;
				if (lmb) Turn(m.Relative / S);
				else if (rmb) Pan(m.Relative / S);
				break;
		}
	}

	/// the pointer is over a sheet, card or button (the HUD's own containers let the mouse through, so this is real UI)
	bool OverUi() => GetViewport().GuiGetHoveredControl() != null;

	public void TurnBy(Vector2 d) => Turn(d);
	public void PanBy(Vector2 d) => Pan(d);
	void Turn(Vector2 d)
	{
		if (Under) { Look(d); return; }
		if (Cab != null) { LookYaw = Mathf.Clamp(LookYaw - d.X * 0.006f, -2.6f, 2.6f); LookPitch = Mathf.Clamp(LookPitch + d.Y * 0.005f, -0.8f, 0.6f); return; }
		Goal = null; Yaw -= d.X * 0.008f; Pitch += d.Y * 0.006f; }

	void Pan(Vector2 d)
	{
		if (Cab != null) return; if (Under) { Swim(d); return; }
		Goal = null; Follow = null; float k = Dist * 0.0026f;
		var right = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw)); var fwd = new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
		Target += (-right * d.X + fwd * d.Y) * k;
	}

	void ResetMulti()
	{
		if (touches.Count < 2) return;
		var e = touches.Values.GetEnumerator(); e.MoveNext(); var a = e.Current; e.MoveNext(); var b = e.Current;
		lastMid = (a + b) / 2; lastSpan = a.DistanceTo(b); lastAngle = (b - a).Angle();
	}

	void Multi()
	{
		float S = Math.Max(1f, DisplayServer.ScreenGetScale());
		var e = touches.Values.GetEnumerator(); e.MoveNext(); var a = e.Current; e.MoveNext(); var b = e.Current;
		var mid = (a + b) / 2; float span = a.DistanceTo(b), ang = (b - a).Angle();
		Pan((mid - lastMid) / S);
		if (lastSpan > 10 && span > 10) Dist *= lastSpan / span;
		float da = Mathf.Wrap(ang - lastAngle, -Mathf.Pi, Mathf.Pi); Yaw += da;
		lastMid = mid; lastSpan = span; lastAngle = ang;
	}

	/// the camera in world coordinates (its node sits at world − Origin.Shift, so it stays near 0 in big worlds)
	public Vector3 World => GlobalPosition + Origin.Shift;
	public Vector2 Unproject(Vector3 world) => UnprojectPosition(world - Origin.Shift);
	public bool Behind(Vector3 world) => IsPositionBehind(world - Origin.Shift);
	public Vector3 RayFrom(Vector2 sp) => ProjectRayOrigin(sp) + Origin.Shift;
	public override void _Process(double delta)
	{
		Steer((float)Math.Min(delta, 0.05)); Position += Origin.Shift; Step(delta);
		var w = Position; if (MathF.Abs(w.X - Origin.Shift.X) > Origin.Step || MathF.Abs(w.Z - Origin.Shift.Z) > Origin.Step) Origin.Move(new Vector3(MathF.Round(w.X / Origin.Step) * Origin.Step, 0, MathF.Round(w.Z / Origin.Step) * Origin.Step));
		Position -= Origin.Shift;
	}
	void Step(double delta)
	{
		using var __prof = Prof.S("Camera"); if (Under && StepUnder((float)Math.Min(delta, 0.1))) return;
		Pitch = Mathf.Clamp(Pitch, -0.1f, 1.5f); Dist = Mathf.Clamp(Dist, MinDist, MaxDist);
		if (Goal != null)
		{
			var g = Goal.Value; float k = Mathf.Min(1, (float)delta * 4);
			Target = new Vector3(Mathf.Lerp(Target.X, g.X, k), Target.Y, Mathf.Lerp(Target.Z, g.Z, k));
			if (new Vector2(Target.X - g.X, Target.Z - g.Z).Length() < 0.3f) Goal = null;
		}
		BelowK = Mathf.MoveToward(BelowK, Below && Sea != null ? 1 : 0, (float)delta * 2.5f); CabTilt = false; var cab = Cab?.Invoke();
		if (cab != null)
		{
			var c = cab.Value; var f = c.Basis.X.Normalized();
			var fwd = f.Rotated(Vector3.Up, LookYaw); var side = fwd.Cross(Vector3.Up).Normalized(); fwd = fwd.Rotated(side, -LookPitch);
			LookAtFromPosition(c.Origin, c.Origin + fwd, CabTilt ? c.Basis.Y : Vector3.Up); Fov = 72; KeepAspect = KeepAspectEnum.Height;
			Target = c.Origin; return;
		}
		var fp = Follow?.Invoke();
		if (fp != null) Target = Target.Lerp(fp.Value, Mathf.Min(1, (float)delta * 8));
		else if (Ground != null)
		{
			float r = Mathf.Clamp(Dist * 0.16f, 3, 200), g = Ground(Target.X, Target.Z) * 2;
			for (int k = 0; k < 8; k++) { float a = k * 0.785f; g += Ground(Target.X + Mathf.Cos(a) * r, Target.Z + Mathf.Sin(a) * r); }
			Target.Y += (g / 10 - Target.Y) * Mathf.Min(1, (float)delta * 12);
		}
		var dir = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
		var p = Target + dir * Dist;
		float y0 = p.Y; if (Ground != null) p.Y = Mathf.Max(p.Y, Ground(p.X, p.Z) + 1.2f);
		if (Waves != null) p.Y = Mathf.Max(p.Y, Waves(p.X, p.Z) + 1.2f);   // never under a wave crest
		if (BelowK > 0) { float bed = Bed(p.X, p.Z), top = Waves(p.X, p.Z), y = Mathf.Min(Mathf.Max(y0, bed + 1.2f), Mathf.Max(top - 1.4f, (top + bed) / 2)); p.Y = Mathf.Lerp(p.Y, y, Mathf.SmoothStep(0, 1, BelowK)); }
		LookAtFromPosition(p, Target, Vector3.Up);
		float aspect = GetViewport().GetVisibleRect().Size.Aspect();
		Fov = aspect < 1 ? 64 : 50;
		KeepAspect = aspect < 1 ? KeepAspectEnum.Width : KeepAspectEnum.Height;
	}
}
