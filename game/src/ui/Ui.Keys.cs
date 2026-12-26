using System.Linq;
using System.Collections.Generic;
using Godot;
using System;

namespace Trein;

// The keyboard (Mac, Deck with a keyboard): Esc goes back one step (cancels the ghost or route being made, then a remove/branch
// mode, then leaves building; closes sheets, the cab and the train card; else the menu). While building: 1–6 the tools, Enter
// builds, ⌘Z/Ctrl+Z or Backspace undoes, J junction, X remove, V bridge style; pieces: [ and ] curve left/right, G slope, K/L shorter/
// longer, N new line; outside building Enter puts a derailed train back; station: O other side, G grand, K/L platform (all shown in the build bar's buttons). Anywhere on the map: B build, T trains, V vehicles, C company, Tab the next train (followed), Space pause, , and . slower and
// faster. The camera's own keys (WASD/arrows, Q/E, R/F) are in CameraRig, the plane's in Ui.Plane.
public partial class Ui
{
	public override void _UnhandledKeyInput(InputEvent e)
	{
		if (e is InputEventKey k && k.Pressed && OnKey(k)) GetViewport()?.SetInputAsHandled();
	}

	/// a key (all of them are in Keymap; the self-test compares). False: it does nothing now
	public bool OnKey(InputEventKey k)
	{
		if (k.Echo && k.Keycode is not (Key.Pageup or Key.Pagedown)) return false;
		if (k.Keycode == Key.F1 || k.Unicode == '?') { ToggleHelp(); return true; }
		if (k.Keycode is Key.Mediaplay or Key.Mediastop or Key.Medianext or Key.Mediaprevious) { var A = main.Audio; if (k.Keycode == Key.Medianext) A.Next(); else if (k.Keycode == Key.Mediaprevious) A.Previous(); else A.Toggle(); Toast(MusicSays()); return true; }
		if (k.Keycode == Key.F11) { main.FullScreen = !main.FullScreen; return true; }
		if (sheet != null && k.Keycode is Key.Comma or Key.Period && GetViewport().GuiGetFocusOwner() is not LineEdit && SheetPage(k.Keycode == Key.Period ? 1 : -1)) return true;
		if (!main.InGame) return false; if (OrdersOn && !k.MetaPressed && !k.CtrlPressed && OrdersKey(k.Keycode)) return true; if (!k.MetaPressed && !k.CtrlPressed && MapKey(k.Keycode)) return true;
		var b = main.Builder; bool building = b != null && b.Active, flying = Steering;
		bool cmd = k.MetaPressed || k.CtrlPressed;
		if (sheet == null && ordersTr != null) return false;
		if (sheet == null && !cmd && (BoatKey(k.Keycode) || SubKey(k.Keycode))) return true;
		switch (k.Keycode)
		{
			case Key.Escape:
				if (sheet == null && CancelBuild()) break;
				Back(); break;
			case Key.Enter or Key.KpEnter when building && sheet == null: b.Confirm(); break;
			case Key.Enter or Key.KpEnter when !building && !flying && sheet == null: if (!RerailNow()) return false; break;
			case Key.Z when cmd && building && sheet == null: b.UndoLast(); break;
			case >= Key.Key1 and <= Key.Key6 when building && sheet == null && !cmd:
				b.SetTool((BuildTool.Mode)(int)(k.Keycode - Key.Key1)); ShowBuild(b); break;
			case Key.Backspace when building && sheet == null: if (!b.TakeLast()) b.UndoLast(); break;
			case Key.J or Key.X or Key.V or Key.G or Key.K or Key.L or Key.N or Key.O or Key.Bracketleft or Key.Bracketright when building && sheet == null && !cmd:
				if (!BuildKey(b, k.Keycode)) return false; break;
			case Key.Pageup or Key.Pagedown when building && sheet == null:
				if (!BuildLift(k.Keycode == Key.Pageup ? 1 : -1, k.ShiftPressed)) { if (k.Echo) return false; Toast("Point at a gold ring or a junction to raise or lower it"); } break;
			case Key.B when !flying && sheet == null && !cmd: if (building) main.CloseBuild(); else main.OpenBuild(); break;
			case Key.M when main.World?.Fishing?.Drv == null && sheet == null && !cmd: ShowMap(); break;
			case Key.Tab when main.World?.Fishing?.Drv != null && sheet == null && !cmd: ShowMap(); break;
			case Key.N when !building && !flying && sheet == null && !cmd: NeedNext(); break;
			case Key.N when flying && sheet == null && !cmd: NextGoal(k.ShiftPressed ? -1 : 1); break;
			case Key.Backspace when main.World?.Plane?.On == true && sheet == null: AskLeave(); break;
			case Key.H when building && b.Tool == BuildTool.Mode.Station && b.SG != null && !b.Remove && sheet == null && !cmd: b.StationDepot(); break;
			case Key.H when !flying && sheet == null && !cmd: if (!GuideShow()) return false; break;
			case Key.G when !building && !flying && sheet == null && !cmd: return OrdersNow();
			case Key.O when !building && !flying && sheet == null && !cmd: ShowClock(); break;
			case Key.U when !flying && sheet == null && !cmd: return ToggleUnder();
			case Key.T when !flying && sheet == null && !cmd: ShowTrains(); break;
			case Key.V when !building && !flying && sheet == null && !cmd: ShowVehicles(); break;
			case Key.C when !flying && sheet == null && !cmd: ShowCompany("overview"); break;
			case Key.Tab when !flying && sheet == null: NextTrain(k.ShiftPressed ? -1 : 1); break;
			case Key.Space or Key.P when !flying && sheet == null: main.Clock.Speed = main.Clock.Speed == 0 ? 1 : 0; RefreshSpeed(); break;
			case Key.Comma or Key.Period when !flying && sheet == null:
				{
					int i = Array.IndexOf(GameClock.Speeds, main.Clock.Speed), n = GameClock.Speeds.Length;
					i = Math.Clamp((i < 0 ? 1 : i) + (k.Keycode == Key.Period ? 1 : -1), 0, n - 1); main.Clock.Speed = GameClock.Speeds[i]; RefreshSpeed(); break;
				}
			default: return false;
		}
		return true;
	}

	/// a key of the build bar (the letters in its buttons). False: it does nothing with this tool
	bool BuildKey(BuildTool b, Key k)
	{
		if (k == Key.J) { b.ToggleBranch(); return true; }
		if (k == Key.X) { b.ToggleRemove(); return true; }
		if (b.Remove || b.Branch) return false;
		bool pieces = b.Tool == BuildTool.Mode.Pieces, station = b.Tool == BuildTool.Mode.Station && b.SG != null;
		switch (k)
		{
			case Key.V when b.Tool is not (BuildTool.Mode.Station or BuildTool.Mode.Signal): b.NextBridge(); return true;
			case Key.O when b.Tool == BuildTool.Mode.Parallel: b.ParFlip(); return true;
			case Key.G when b.Tool == BuildTool.Mode.Parallel: b.ParJoin(); return true;
			case Key.Bracketleft or Key.Bracketright when b.Tool == BuildTool.Mode.Parallel: b.ParStep(k == Key.Bracketright ? 1 : -1); return true;
			case Key.Bracketleft when pieces: b.SetDir(Math.Max(-2, b.Dir - 1)); return true;
			case Key.Bracketright when pieces: b.SetDir(Math.Min(2, b.Dir + 1)); return true;
			case Key.G when pieces: { string[] ks = { "auto", "level", "up", "down" }; b.SetSlope(ks[(Math.Max(0, Array.IndexOf(ks, b.Slope)) + 1) % ks.Length]); return true; }
			case Key.K or Key.L when pieces && b.Dir == 0: b.AddLen(k == Key.L ? 10 : -10); return true;
			case Key.N when pieces: b.ToggleNewLine(); return true;
			case Key.Bracketleft or Key.Bracketright when station && b.SidingFree: b.StationTurn(k == Key.Bracketright ? 1 : -1); return true;
			case Key.O when station: b.StationFlip(); return true;
			case Key.G or Key.Bracketleft or Key.Bracketright when b.Tool is BuildTool.Mode.Draw or BuildTool.Mode.Route && !b.Busy: b.SetFollow(!RailSettings.FollowProfile); return true;
			case Key.G when station: b.StationGrand(); return true;
			case Key.K or Key.L when station: b.StationLen(k == Key.L ? 1 : -1); return true;
		}
		return false;
	}

	/// raises or lowers the ring or junction pointed at (or chosen). False: there is none
	public bool BuildLift(int d, bool far = false) { var b = main.Builder; return b?.Active == true && b.LiftBy(b.LiftTarget(), d * BuildTool.LiftStep * (far ? 5 : 1)); }

	/// the pad's stick buttons while building: the tool before or after this one (junction and remove are the last two)
	public bool BuildTurn(int d)
	{
		var b = main.Builder; if (b?.Active != true) return false; int i = ((b.Remove ? 7 : b.Branch ? 6 : (int)b.Tool) + d + 8) % 8;
		if (i < 6) b.SetTool((BuildTool.Mode)i); else { b.SetTool(b.Tool); if (i == 6) b.ToggleBranch(); else b.ToggleRemove(); } ShowBuild(b); return true;
	}

	/// the pad in the bar's own choices (what stands after the tools): D-pad up goes in, left and right choose, A takes one, B or down goes out
	int barAt = -1; public bool InBar => barAt >= 0; public Button BarNow => barAt >= 0 ? BarChoices().ElementAtOrDefault(barAt) : null;
	List<Button> BarChoices() => BuildFlow == null || !IsInstanceValid(BuildFlow) || BuildFlow.IsQueuedForDeletion() || BuildFlow.GetChildren().OfType<VSeparator>().FirstOrDefault() is not { } sep ? new() :
		BuildFlow.GetChildren().Skip(sep.GetIndex() + 1).SelectMany(q => q is Button x ? new[] { x } : q.GetChildren().OfType<Button>()).Where(x => !x.Disabled && x.IsVisibleInTree()).ToList();
	public bool BarIn() { if (BarChoices().Count == 0) return false; barAt = 0; BarKeep(); return true; }
	public bool BarPad(JoyButton j)
	{
		if (barAt < 0) return false; var L = BarChoices(); if (main.Builder?.Active != true || L.Count == 0 || j is JoyButton.B or JoyButton.DpadDown) { BarOut(); return main.Builder?.Active == true && j is JoyButton.B or JoyButton.DpadDown; }
		if (j is JoyButton.DpadLeft or JoyButton.DpadRight) { barAt = (Math.Min(barAt, L.Count - 1) + (j == JoyButton.DpadRight ? 1 : L.Count - 1)) % L.Count; BarKeep(); return true; }
		if (j == JoyButton.A) { L[Math.Min(barAt, L.Count - 1)].EmitSignal(BaseButton.SignalName.Pressed); return true; }
		if (j == JoyButton.DpadUp) return true; BarOut(); return false;
	}
	void BarOut() { barAt = -1; if (GetViewport().GuiGetFocusOwner() is Button b && BuildFlow != null && IsInstanceValid(BuildFlow) && BuildFlow.IsAncestorOf(b)) b.ReleaseFocus(); }
	/// the chosen one keeps its light when the bar is made again; out of the bar when building stops or the mouse takes over
	public void BarKeep()
	{
		if (barAt < 0) return; var L = BarChoices(); if (!Pad.Active || main.Builder?.Active != true || sheet != null || L.Count == 0) { BarOut(); return; }
		var b = L[barAt = Math.Min(barAt, L.Count - 1)]; if (!b.HasFocus()) b.GrabFocus();
	}

	/// the pad's D-pad left/right while building: the curve of the next piece, turning a station's siding, or the platform's length
	public bool BuildPad(int d)
	{
		var b = main.Builder; if (b?.Active != true) return false;
		return b.Tool == BuildTool.Mode.Station && !b.SidingFree ? BuildKey(b, d > 0 ? Key.L : Key.K) : BuildKey(b, d > 0 ? Key.Bracketright : Key.Bracketleft);
	}

	/// Esc while building: undo the latest unfinished step (a ghost being placed, a route being chosen, a drawn line, a remove /
	/// branch / new-line mode). False: nothing was pending (Esc then leaves building).
	public bool CancelBuild() => main.Builder?.Active == true && CancelBuildStep(main.Builder);
	bool CancelBuildStep(BuildTool b)
	{
		if (b.LiftStop()) { Toast("Left as it was"); return true; }
		if (b.ParA != null) { b.SetTool(b.Tool); ShowBuild(b); Toast("Cancelled"); return true; }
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
