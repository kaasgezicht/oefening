using Godot;
using System;
using System.Linq;

namespace Trein;

// Gamepad play (the Steam Deck's controls; any XInput pad). On the map: left stick pans, right stick turns and tilts, the triggers
// zoom (right in, left out), and A clicks at the crosshair in the middle of the screen — so building (taps, the route tool, stations),
// picking a train or a village all work as with a mouse. X places what the build tool shows (✓), Y undoes, B goes back (closes a
// sheet, leaves building, opens the menu), Start the game menu, View (Back) the build tool, LB/RB slower/faster, the D-pad up/down
// opens the trains list / pauses. In sheets the D-pad and left stick move between buttons and A presses (focus). Flying and the boat
// keep their own pad controls (Ui.Plane.cs, Ui.Boat.cs). The touchscreen and trackpads keep working; the crosshair shows while the pad
// is in use.
public partial class Pad : CanvasLayer
{
	Main main; Control cross; public static bool Active; const float Dead = 0.18f;
	bool aDown, shown;

	public void Init(Main m)
	{
		main = m; Layer = 90;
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

	bool Flying => main.World?.Plane?.On == true || main.World?.Fishing?.Drv != null;
	bool Sheet => main.UiNode.SheetOpen;

	public override void _Input(InputEvent e)
	{
		if (e is InputEventJoypadButton || (e is InputEventJoypadMotion jm && MathF.Abs(jm.AxisValue) > 0.4f)) Active = true;
		else if (e is InputEventMouseMotion mm && mm.Relative.Length() > 2 || e is InputEventScreenTouch) Active = false;
		// a mouse or touch press leaves no focus behind (Space or Enter would press that button again; Space drops water in the plane)
		if (!Active && (e is InputEventMouseButton { Pressed: false } || e is InputEventScreenTouch { Pressed: false })) Callable.From(() => { var vp = GetViewport(); if (vp != null && vp.GuiGetFocusOwner() is not (LineEdit or TextEdit)) vp.GuiReleaseFocus(); }).CallDeferred();   // text fields keep it: typing (the F2 report note)
		if (e is not InputEventJoypadButton b || !main.InGame) return;
		var ui = main.UiNode;
		if (b.Pressed && !Sheet && ui.BoatPad(b.ButtonIndex)) { Handled(); return; }
		if (b.Pressed)
			switch (b.ButtonIndex)
			{
				case JoyButton.Start: if (!Sheet) ui.ShowGameMenu(); else ui.Back(); Handled(); break;
				case JoyButton.B: if (!Flying || Sheet) { if (Sheet || !ui.CancelBuild() && !(main.Builder.Active && main.Builder.TakeLast())) ui.Back(); Handled(); } break;
				case JoyButton.Back: if (!Sheet && !Flying) { if (main.Builder.Active) main.CloseBuild(); else main.OpenBuild(); Handled(); } break;
				case JoyButton.X: if (!Sheet && !Flying && main.Builder.Active) { main.Builder.Confirm(); Handled(); } else if (!Sheet && !Flying && ui.RerailNow()) Handled(); break;
				case JoyButton.Y: if (!Sheet && !Flying) { if (main.Builder.Active) main.Builder.UndoLast(); else ui.ShowTrains(); Handled(); } break;
				case JoyButton.LeftShoulder: case JoyButton.RightShoulder:
					if (!Sheet && !Flying) { int i = Array.IndexOf(GameClock.Speeds, main.Clock.Speed), n = GameClock.Speeds.Length; i = Math.Clamp(i + (b.ButtonIndex == JoyButton.RightShoulder ? 1 : -1), 0, n - 1); main.Clock.Speed = GameClock.Speeds[i]; ui.RefreshSpeed(); Handled(); }
					break;
				case JoyButton.DpadLeft: case JoyButton.DpadRight: if (!Sheet && Flying) { ui.NextGoal(b.ButtonIndex == JoyButton.DpadRight ? 1 : -1); Handled(); } else if (!Sheet && !Flying && ui.BuildPad(b.ButtonIndex == JoyButton.DpadRight ? 1 : -1)) Handled(); break;
				case JoyButton.DpadUp: if (!Sheet && !Flying) { if (!ui.BuildLift(1)) ui.ShowTrains(); Handled(); } break;
				case JoyButton.DpadDown: if (!Sheet && !Flying) { if (ui.BuildLift(-1)) { Handled(); break; } main.Clock.Speed = main.Clock.Speed == 0 ? 1 : 0; ui.RefreshSpeed(); Handled(); } break;
				case JoyButton.A: if (!Sheet && !Flying) { aDown = true; Click(true); Handled(); } break;
			}
		else if (b.ButtonIndex == JoyButton.A && aDown) { aDown = false; Click(false); Handled(); }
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
		if (shown != Active) { shown = Active; if (main.Builder?.Active == true) main.UiNode.ShowBuild(main.Builder); }   // the build bar shows keys or pad buttons
		bool map = Active && main.InGame && !Sheet && !Flying; cross.Visible = map; if (map) cross.QueueRedraw();
		// sheets: the first control takes the focus, so the D-pad and A work at once
		if (Active && Sheet && GetViewport().GuiGetFocusOwner() == null) FocusFirst(main.UiNode.SheetNode);
		if (!map) return;
		float S(JoyAxis a) { float v = Input.GetJoyAxis(0, a); return MathF.Abs(v) < Dead ? 0 : (v - MathF.Sign(v) * Dead) / (1 - Dead); }
		var cam = main.Cam; float lx = S(JoyAxis.LeftX), ly = S(JoyAxis.LeftY), rx = S(JoyAxis.RightX), ry = S(JoyAxis.RightY), lt = S(JoyAxis.TriggerLeft), rt = S(JoyAxis.TriggerRight);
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
