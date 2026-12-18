using Godot;
using System;

namespace Trein;

// The keyboard (Mac, Deck with a keyboard): Esc goes back one step (cancels the ghost or route being made, then a remove/branch
// mode, then leaves building; closes sheets, the cab and the train card; else the menu). While building: 1–5 the tools, Enter
// builds, ⌘Z/Ctrl+Z undoes. Anywhere on the map: B build, T trains, Tab the next train (followed), Space pause, , and . slower and
// faster. The camera's own keys (WASD/arrows, Q/E, R/F) are in CameraRig, the plane's in Ui.Plane.
public partial class Ui
{
	public override void _UnhandledKeyInput(InputEvent e)
	{
		if (e is not InputEventKey k || !k.Pressed || k.Echo || !main.InGame) return;
		var b = main.Builder; bool building = b != null && b.Active, flying = main.World?.Plane?.On == true || main.World?.Fishing?.Drv != null;
		bool cmd = k.MetaPressed || k.CtrlPressed;
		switch (k.Keycode)
		{
			case Key.Escape:
				if (sheet == null && building && CancelBuildStep(b)) break;
				Back(); break;
			case Key.Enter or Key.KpEnter when building && sheet == null: b.Confirm(); break;
			case Key.Z when cmd && building && sheet == null: b.UndoLast(); break;
			case >= Key.Key1 and <= Key.Key5 when building && sheet == null && !cmd:
				b.SetTool((BuildTool.Mode)(int)(k.Keycode - Key.Key1)); ShowBuild(b); break;
			case Key.B when !flying && sheet == null && !cmd: if (building) main.CloseBuild(); else main.OpenBuild(); break;
			case Key.T when !flying && sheet == null && !cmd: ShowTrains(); break;
			case Key.Tab when !flying && sheet == null: NextTrain(k.ShiftPressed ? -1 : 1); break;
			case Key.Space or Key.P when !flying && sheet == null: main.Clock.Speed = main.Clock.Speed == 0 ? 1 : 0; RefreshSpeed(); break;
			case Key.Comma or Key.Period when !flying && sheet == null:
				{
					int i = Array.IndexOf(GameClock.Speeds, main.Clock.Speed), n = GameClock.Speeds.Length;
					i = Math.Clamp((i < 0 ? 1 : i) + (k.Keycode == Key.Period ? 1 : -1), 0, n - 1); main.Clock.Speed = GameClock.Speeds[i]; RefreshSpeed(); break;
				}
			default: return;
		}
		GetViewport().SetInputAsHandled();
	}

	/// Esc while building: undo the latest unfinished step (a ghost being placed, a route being chosen, a drawn line, a remove /
	/// branch / new-line mode). False: nothing was pending (Esc then leaves building).
	bool CancelBuildStep(BuildTool b)
	{
		if (b.Busy || b.RtA != null) { b.RouteClear(); Toast("Route cancelled"); return true; }
		if (b.SG != null) { b.Discard(); Toast("Station cancelled"); return true; }
		if (b.Plan != null && b.Tool != BuildTool.Mode.Pieces) { b.Discard(); Toast("Cancelled"); return true; }
		if (b.Remove || b.Branch || b.NewLine) { b.SetTool(b.Tool); ShowBuild(b); return true; }
		return false;
	}

	/// Tab: the next train in the list gets its card and the camera follows it
	void NextTrain(int dir)
	{
		var L = main.World?.Trains?.List; if (L == null || L.Count == 0) { Toast("No trains yet"); return; }
		int i = cardTrain == null ? (dir > 0 ? 0 : L.Count - 1) : (L.IndexOf(cardTrain) + dir + L.Count) % L.Count;
		SelectTrain(L[i]);
	}
}
