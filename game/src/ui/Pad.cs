using Godot;
using System;
using System.Linq;

namespace Trein;

// Gamepad play (the Steam Deck's controls; any XInput pad). On the map: left stick pans, right stick turns and tilts, the triggers
// zoom (right in, left out), and A clicks at the crosshair in the middle of the screen — so building (taps, the route tool, stations),
// picking a train or a village all work as with a mouse. X places what the build tool shows (✓), Y undoes, B goes back (closes a
// sheet, leaves building, opens the menu), Start the game menu, View (Back) the build tool, LB/RB slower/faster, the D-pad: up the
// company, right the vehicles, down pause; Y the trains; while building the stick buttons (L3, R3) change the tool. In sheets the D-pad and left stick move between buttons and A presses (focus). Flying and the boat
// keep their own pad controls (Ui.Plane.cs, Ui.Boat.cs). The touchscreen and trackpads keep working; the crosshair shows while the pad
// is in use.
public partial class Pad : CanvasLayer
{
	Main main; Control cross; public static bool Active, Keys; const float Dead = 0.18f;
	bool aDown, shown;

	public void Init(Main m)
	{
		main = m; Layer = 90;
		// A presses the button that has the focus: Godot's own "ui_accept" knows only Enter and Space
		if (!InputMap.ActionGetEvents("ui_accept").Any(q => q is InputEventJoypadButton)) InputMap.ActionAddEvent("ui_accept", new InputEventJoypadButton { ButtonIndex = JoyButton.A, Device = -1 });
		cross = new Cross { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }; cross.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(cross);
	}
	partial class Cross : Control
	{
		public override void _Draw()
		{
			var c = Size / 2; var col = new Color(1, 1, 1, 0.85f); var sh = new Color(0, 0, 0, 0.5f);
			foreach (var (a, b) in new[] { (new Vector2(-14, 0), new Vector2(-5, 0)), (new Vector2(5, 0), new Vector2(14, 0)), (new Vector2(0, -14), new Vector2(0, -5)), (new Vector2(0, 5), new Vector2(0, 14)) })
			{ DrawLine(c + a + Vector2.One, c + b + Vector2.One, sh, 3); DrawLine(c + a, c + b, col, 2); }
			DrawCircle(c, 2, col);
		}
	}

	bool Flying => main.World?.AtHelm == true;
	bool Sheet => main.UiNode.SheetOpen;

	public override void _Input(InputEvent e)
	{
		if (e is InputEventJoypadButton || (e is InputEventJoypadMotion jm && MathF.Abs(jm.AxisValue) > 0.4f)) Active = true;
		else if (e is InputEventMouseMotion mm && mm.Relative.Length() > 2 || e is InputEventScreenTouch) Active = false;
		if (e is InputEventKey) Keys = true; else if (e is InputEventMouseButton or InputEventScreenTouch) Keys = false;   // (the last press was on the keyboard)
		// a mouse or touch press leaves no focus behind (Space or Enter would press that button again; Space drops water in the plane)
		if (!Active && (e is InputEventMouseButton { Pressed: false } || e is InputEventScreenTouch { Pressed: false })) Callable.From(() => { var vp = GetViewport(); if (vp != null && vp.GuiGetFocusOwner() is not (LineEdit or TextEdit)) vp.GuiReleaseFocus(); }).CallDeferred();   // text fields keep it: typing (the F2 report note)
		if (e is not InputEventJoypadButton b || !main.InGame && !Sheet) return;   // (the main menu is a sheet too)
		if (b.Pressed ? Press(b.ButtonIndex) : b.ButtonIndex == JoyButton.A && aDown) { if (!b.Pressed) { aDown = false; Click(false); } Handled(); }
	}

	/// a button goes down (all of them are in Keymap; the self-test compares). False: it does nothing now
	public bool Press(JoyButton j)
	{
		var ui = main.UiNode; var B = main.Builder; bool right = j is JoyButton.RightShoulder or JoyButton.DpadRight or JoyButton.RightStick;
		if (j == JoyButton.Start) { if (!Sheet) ui.ShowGameMenu(); else ui.Back(); return true; }
		if (ui.OrdersPad(j) is { } did) return did;
		if (ui.MapPad(j)) return true;
		if (Sheet) { if (j == JoyButton.B) { ui.Back(); return true; } return j is JoyButton.LeftShoulder or JoyButton.RightShoulder && ui.SheetPage(right ? 1 : -1); }
		if (ui.BoatPad(j) || ui.SubPad(j)) return true;
		if (Flying) { if (j is JoyButton.DpadLeft or JoyButton.DpadRight) { ui.NextGoal(right ? 1 : -1); return true; } if (j == JoyButton.Back) { ui.AskLeave(); return true; } return j == JoyButton.LeftStick && ui.ShowMap(); }
		if (ui.BarPad(j)) return true;
		switch (j)
		{
			case JoyButton.A: aDown = true; Click(true); return true;
			case JoyButton.B: if (!ui.CancelBuild() && !(B.Active && B.TakeLast())) ui.Back(); return true;
			case JoyButton.Back: if (B.Active) main.CloseBuild(); else main.OpenBuild(); return true;
			case JoyButton.X: if (!B.Active) return main.Cam.Under ? ui.ToggleUnder() : ui.RerailNow() || ui.OrdersNow() || ui.ToggleUnder(); B.Confirm(); return true;
			case JoyButton.Y: if (B.Active) B.UndoLast(); else ui.ShowTrains(); return true;
			case JoyButton.LeftStick: case JoyButton.RightStick: return ui.BuildTurn(right ? 1 : -1) || (right ? ui.ShowMap() : ui.GuideShow() || ui.ShowClock());
			case JoyButton.LeftShoulder: case JoyButton.RightShoulder:
				{ int i = Array.IndexOf(GameClock.Speeds, main.Clock.Speed), n = GameClock.Speeds.Length; i = Math.Clamp(i + (right ? 1 : -1), 0, n - 1); main.Clock.Speed = GameClock.Speeds[i]; ui.RefreshSpeed(); return true; }
			case JoyButton.DpadLeft: case JoyButton.DpadRight: if (B.Active) return ui.BuildPad(right ? 1 : -1); if (!right) return ui.NeedNext(); ui.ShowVehicles(); return true;
			case JoyButton.DpadUp: if (B.Active) { if (!ui.BuildLift(1)) ui.BarIn(); } else ui.ShowCompany("overview"); return true;
			case JoyButton.DpadDown: if (!ui.BuildLift(-1)) { main.Clock.Speed = main.Clock.Speed == 0 ? 1 : 0; ui.RefreshSpeed(); } return true;
		}
		return false;
	}
	void Handled() => GetViewport().SetInputAsHandled();

	/// a mouse click at the crosshair (the middle of the screen), so everything that answers a click answers A
	void Click(bool down)
	{
		var c = GetViewport().GetVisibleRect().Size / 2;
		if (down) { Input.WarpMouse(c); Input.ParseInputEvent(new InputEventMouseMotion { Position = c, GlobalPosition = c }); }
		Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = c, GlobalPosition = c });
	}

	public override void _Process(double delta)
	{
		float dt = (float)Math.Min(delta, 0.05);
		if (shown != Active) { shown = Active; main.UiNode.InputChanged(); }   // keys or pad buttons in what is on the screen
		bool map = Active && main.InGame && !Sheet && !Flying; cross.Visible = map; if (map) cross.QueueRedraw();
		// sheets: the first control takes the focus, so the D-pad and A work at once
		if (Active && Sheet && GetViewport().GuiGetFocusOwner() == null) { FocusFirst(main.UiNode.SheetBody); if (GetViewport().GuiGetFocusOwner() == null) FocusFirst(main.UiNode.SheetNode); }   // (what it is about, before Close)
		main.UiNode.BarKeep();
		if (Active && Sheet) { float sy = Input.GetJoyAxis(0, JoyAxis.RightY); if (MathF.Abs(sy) > Dead) main.UiNode.ScrollSheet(sy * dt * 900); }
		bool sub = Active && main.InGame && !Sheet && main.World?.Sub?.On == true; if (!map && !sub) return;
		float S(JoyAxis a) { float v = Input.GetJoyAxis(0, a); return MathF.Abs(v) < Dead ? 0 : (v - MathF.Sign(v) * Dead) / (1 - Dead); }
		var cam = main.Cam; float lx = S(JoyAxis.LeftX), ly = S(JoyAxis.LeftY), rx = S(JoyAxis.RightX), ry = S(JoyAxis.RightY), lt = S(JoyAxis.TriggerLeft), rt = S(JoyAxis.TriggerRight);
		if (sub) { if (rx != 0 || ry != 0) cam.TurnBy(new Vector2(rx, -ry) * dt * 260); return; }   // (the submarine: only looking round; the rest is Ui.Sub)
		if (lx != 0 || ly != 0) cam.PanBy(new Vector2(lx, ly) * dt * 380);   // screen-pixel equivalents a second (scaled by the distance in PanBy)
		if (rx != 0 || ry != 0) cam.TurnBy(new Vector2(rx, -ry) * dt * 260);
		if (lt != 0 || rt != 0) cam.Dist *= MathF.Exp((lt - rt) * dt * 1.6f);
	}

	static void FocusFirst(Node n)
	{
		if (n == null) return;
		foreach (var c in n.FindChildren("*", "Control", true, false).OfType<Control>())
			if (c.FocusMode == Control.FocusModeEnum.All && c.IsVisibleInTree() && c is BaseButton or Godot.Range) { c.GrabFocus(); return; }
	}
}
