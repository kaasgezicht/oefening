using Godot;
using System;

namespace Trein;

// The build bar at the bottom of the screen while building track: what to do next (one line), the tools, and for Pieces the piece,
// slope and length choices with Place. On the Mac and the Deck it is slim: tools and options share a row (a second one when the window
// is narrow), each button shows its key (Ui.Keys.cs), or the pad's button while a controller is in use. Rebuilt only when its buttons change; the line of text follows every update.
public partial class Ui
{
	PanelContainer buildBar; Label buildInfo; string buildSig; bool buildFolded;
	public Button BuildButton;
	public Control BuildFlow;   // the slim bar's row (the self-test measures it)
	static bool Slim => !OS.HasFeature("mobile");

	public void ShowBuild(BuildTool b)
	{
		if (BuildButton != null) BuildButton.Text = b != null && b.Active ? "Done" : "Build";
		if (b == null || !b.Active) { buildBar?.QueueFree(); buildBar = null; buildSig = null; return; }
		string sig = $"{b.Tool}{b.Remove}{b.Branch}{b.NewLine}{b.Dir}{b.Slope}{b.Len}{b.Cur != null}{b.Cur?.Fixed}{b.Plan != null}{b.Plan?.Ok}{b.Prefer}{b.Busy}{b.RtA != null}{RailSettings.BridgeType}{RailSettings.FollowProfile}{b.ParA != null}{b.ParGapI}{b.ParJoins}{b.Lift?.Dy}{b.Lift?.Ok}{b.Cur?.Node?.Id}{b.SG != null}{b.SidingFree}{b.SGOk}{b.SG?.Len}{b.SG?.Town}{b.TwinCandidate() != null}{buildFolded}{Pad.Active}";
		if (buildBar != null && sig == buildSig) { buildInfo.Text = BuildText(b); return; }
		if (card != null) CloseCard();
		buildSig = sig; buildBar?.QueueFree();
		buildBar = new PanelContainer(); buildBar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
		buildBar.OffsetLeft = 8 * S; buildBar.OffsetRight = -8 * S; buildBar.OffsetBottom = -8 * S; buildBar.GrowVertical = Control.GrowDirection.Begin;
		buildBar.AddThemeStyleboxOverride("panel", Box(new Color(0.96f, 0.94f, 0.88f, 0.94f), Slim ? 12 : 16, Slim ? 8 : 10, Slim ? 6 : 8));
		hud.AddChild(buildBar);
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)((Slim ? 4 : 6) * S)); buildBar.AddChild(v);
		// the hint: a thin strip of at most two lines (folded: none)
		buildInfo = Text(BuildText(b), Slim ? 13 : 14); buildInfo.MaxLinesVisible = 2; buildInfo.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; buildInfo.Visible = !buildFolded; v.AddChild(buildInfo);

		HFlowContainer flow = null; float gap = Slim ? 4 : 6;
		HFlowContainer Row() { if (Slim && flow != null) return flow; var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(gap * S)); r.AddThemeConstantOverride("v_separation", (int)(gap * S)); v.AddChild(r); BuildFlow = flow = r; return r; }
		Button B(Container r, string t, Action a, bool on = false, bool primary = false, bool enabled = true, string id = null, int at = 0)
		{
			var x = Btn(t, a, primary, small: true); x.ToggleMode = on; if (on) x.ButtonPressed = true; x.Disabled = !enabled; if (Slim) SlimButton(x, primary, id == null ? null : id == "build.tool" && Pad.Active ? on ? "R3" : null : Keymap.Tag(id, at)); r.AddChild(x); return x;
		}

		HBoxContainer Group(Container r) { var g = new HBoxContainer(); g.AddThemeConstantOverride("separation", (int)(4 * S)); r.AddChild(g); return g; }
		var top = Row();
		// the fold handle: only the tools stay, the view is free
		B(top, buildFolded ? "▴" : "▾", () => { buildFolded = !buildFolded; ShowBuild(b); });
		B(top, "Pieces", () => b.SetTool(BuildTool.Mode.Pieces), on: b.Tool == BuildTool.Mode.Pieces && !b.Remove, id: "build.tool", at: 0);
		B(top, "Draw", () => b.SetTool(BuildTool.Mode.Draw), on: b.Tool == BuildTool.Mode.Draw && !b.Remove, id: "build.tool", at: 1);
		B(top, "Route", () => b.SetTool(BuildTool.Mode.Route), on: b.Tool == BuildTool.Mode.Route && !b.Remove, id: "build.tool", at: 2);
		B(top, "Station", () => b.SetTool(BuildTool.Mode.Station), on: b.Tool == BuildTool.Mode.Station && !b.Remove, id: "build.tool", at: 3);
		B(top, "Signals", () => b.SetTool(BuildTool.Mode.Signal), on: b.Tool == BuildTool.Mode.Signal && !b.Remove, id: "build.tool", at: 4);
		B(top, "Parallel", () => b.SetTool(BuildTool.Mode.Parallel), on: b.Tool == BuildTool.Mode.Parallel && !b.Remove, id: "build.tool", at: 5);
		B(top, "Junction", b.ToggleBranch, on: b.Branch, id: "build.junction");
		B(top, "Remove", b.ToggleRemove, on: b.Remove, id: "build.remove");
		B(top, "↶ Undo", b.UndoLast, id: "build.undo", at: 1);

		if (b.Remove || b.Branch || buildFolded) return;
		if (Slim)
		{
			// the tools | what the tool can do; the line only shows with something after it on the same row
			var sep = new VSeparator { CustomMinimumSize = new Vector2(8 * S, 0) }; top.AddChild(sep); if (Pad.Active) top.AddChild(Val(Keymap.Tag("build.bar")));
			void Tidy() { if (!IsInstanceValid(sep) || !sep.IsInsideTree()) return; int k = sep.GetIndex() + 1; sep.Modulate = new Color(1, 1, 1, k < top.GetChildCount() && top.GetChild<Control>(k).Position.Y == sep.Position.Y ? 1 : 0); }
			top.SortChildren += () => Callable.From(Tidy).CallDeferred();
		}
		if (b.Lift != null)
		{
			// the height of the chosen ring or junction
			var r = Row(); var n = b.Lift.Node; var g = Group(r); float dy = b.Lift.Dy;
			B(g, "▼", () => b.LiftBy(n, -BuildTool.LiftStep), id: "build.lift", at: 1); g.AddChild(Val($"Height {(dy > 0 ? "+" : dy < 0 ? "−" : "")}{MathF.Abs(dy):0.0} m")); B(g, "▲", () => b.LiftBy(n, BuildTool.LiftStep), id: "build.lift");
			B(r, "✓ Build", b.Confirm, primary: true, enabled: b.Lift.Ok && dy != 0, id: "build.ok"); B(r, "✕", () => b.LiftStop(), id: "build.cancel"); return;
		}
		string bridgeName = "Bridge: " + Viaduct.Name(RailSettings.BridgeType);
		if (b.Tool == BuildTool.Mode.Pieces)
		{
			// one row of options for the tool (it wraps on a narrow screen)
			var r1 = Row(); var r2 = r1;
			if (b.Cur != null && !b.Cur.Fixed) B(r1, "⟲", () => b.RotStart(-1));
			Container cv = Slim ? Group(r1) : r1;   // the curves stay together when the row wraps
			B(cv, "◀◀", () => b.SetDir(-2), on: b.Dir == -2, id: "pieces.curve"); B(cv, "◀", () => b.SetDir(-1), on: b.Dir == -1); B(cv, "▲", () => b.SetDir(0), on: b.Dir == 0);
			B(cv, "▶", () => b.SetDir(1), on: b.Dir == 1); B(cv, "▶▶", () => b.SetDir(2), on: b.Dir == 2, id: "pieces.curve", at: 1);
			if (b.Cur != null && !b.Cur.Fixed) B(r1, "⟳", () => b.RotStart(1));
			// the slope: one button that steps through the choices
			string[] ks = { "auto", "level", "up", "down" }, names = { "Slope: follow", "Slope: level", "Slope: up", "Slope: down" };
			int si = Math.Max(0, Array.IndexOf(ks, b.Slope)); B(r2, names[si], () => b.SetSlope(ks[(si + 1) % ks.Length]), id: "pieces.slope");
			if (b.Cur?.Node is { } hn) B(r2, "↕", () => b.LiftBy(hn, 0), id: "build.lift");   // the height of this end
			if (b.Dir == 0) { var g = Group(r2); B(g, "−", () => b.AddLen(-10), id: "pieces.len"); g.AddChild(Val($"{b.Len:0} m")); B(g, "+", () => b.AddLen(10), id: "pieces.len", at: 1); }
			B(r2, bridgeName, b.NextBridge, id: "build.bridge");
			B(r2, "New line", b.ToggleNewLine, on: b.NewLine, id: "pieces.new");
			B(r2, "Place", b.Confirm, primary: true, enabled: b.Plan != null && b.Plan.Ok, id: "build.ok");
		}
		else if (b.Tool == BuildTool.Mode.Route && (b.Plan == null || b.Peek))
		{
			var r = Row();
			foreach (var (p, t) in new[] { (Route.Prefer.Scenic, "Scenic"), (Route.Prefer.Direct, "Direct"), (Route.Prefer.Tunnel, "Tunnels"), (Route.Prefer.Surface, "Surface") })
			{ var pp = p; B(r, t, () => b.SetPrefer(pp), on: b.Prefer == p); }
			if (b.RtA != null || b.Busy) B(r, b.Busy ? "Stop" : "Clear", () => b.RouteClear(), id: "build.cancel");
		}
		if (b.Tool == BuildTool.Mode.Station)
		{
			if (b.SG == null) { if (b.TwinCandidate() != null) B(Row(), "+ Second track", b.StationTwin); return; }
			var r = Row();
			if (b.SidingFree) { var t = Group(r); B(t, "⟲", () => b.StationTurn(-1), id: "station.turn"); B(t, "⟳", () => b.StationTurn(1), id: "station.turn", at: 1); }
			B(r, "⇅ Other side", b.StationFlip, id: "station.side");
			B(r, "Grand", b.StationGrand, on: b.SG.Town, id: "station.grand"); B(r, "Depot", b.StationDepot, on: b.SG.Depot, id: "station.depot");
			if (!b.SG.Depot) { var g = Group(r); B(g, "−", () => b.StationLen(-1), enabled: b.SG.Len > 44, id: b.SidingFree && Pad.Active ? null : "station.len"); g.AddChild(Val($"Platform {b.SG.Len:0} m")); B(g, "+", () => b.StationLen(1), enabled: b.SG.Len < 172, id: b.SidingFree && Pad.Active ? null : "station.len", at: 1); }
			B(r, "✓ Build", b.Confirm, primary: true, enabled: b.SGOk, id: "build.ok");
			B(r, "✕", b.Discard, id: "build.cancel");
			return;
		}
		if (b.Tool == BuildTool.Mode.Signal) return;
		if (b.Tool == BuildTool.Mode.Parallel)
		{
			var r = Row(); B(r, "⇅ Other side", b.ParFlip, id: "par.side");
			var g = Group(r); B(g, "−", () => b.ParStep(-1), enabled: b.ParGapI > 0, id: "par.gap"); g.AddChild(Val($"{BuildTool.ParGaps[b.ParGapI]:0.0} m apart")); B(g, "+", () => b.ParStep(1), enabled: b.ParGapI < BuildTool.ParGaps.Length - 1, id: "par.gap", at: 1);
			B(r, b.ParJoinName, b.ParJoin, id: "par.join");
			if (b.Plan != null && b.Plan.Bridge > 0) B(r, bridgeName, () => { b.NextBridge(); b.ParFlip(); b.ParFlip(); }, id: "build.bridge");
			if (b.ParA != null) { B(r, "✓ Build", b.Confirm, primary: true, enabled: b.Plan?.Ok == true, id: "build.ok"); B(r, "✕", () => { b.Discard(); b.SetTool(b.Tool); }, id: "build.cancel"); }
			return;
		}
		// the heights of drawn and routed track (web: "New track height")
		if (b.Tool != BuildTool.Mode.Pieces) B(Row(), RailSettings.FollowProfile ? "Heights: ground" : "Heights: even", () => b.SetFollow(!RailSettings.FollowProfile), on: !RailSettings.FollowProfile, id: "draw.heights");
		if (b.Tool != BuildTool.Mode.Pieces && (b.Plan == null || b.Peek)) B(Row(), bridgeName, b.NextBridge, id: "build.bridge");
		if (b.Tool == BuildTool.Mode.Route && b.RtA != null && !b.Busy && (b.Plan == null || b.Peek)) B(Row(), "✓ Build", b.Confirm, primary: true, enabled: b.Plan?.Ok == true, id: "build.ok");
		if (b.CanClose && b.Plan == null) B(Row(), "✕ Close the old track", b.CloseOld, primary: true, id: "build.ok");
		if (b.Tool != BuildTool.Mode.Pieces && b.Plan != null && !b.Peek)
		{
			var r = Row();
			B(r, bridgeName, b.NextBridge, id: "build.bridge");
			B(r, "✓ Build", b.Confirm, primary: true, enabled: b.Plan.Ok, id: "build.ok");
			B(r, "✕", b.Discard, id: "build.cancel");
		}
	}

	public string BuildBarText => buildInfo != null && IsInstanceValid(buildInfo) ? buildInfo.Text : "";
	static string BuildText(BuildTool b) => b.LastSeg == null ? b.Info : b.LastHint + " " + b.Info;

	/// a low button with its key in small grey type after the text
	void SlimButton(Button x, bool primary, string key)
	{
		foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
			x.AddThemeStyleboxOverride(st, Box(st == "disabled" ? new Color(0.8f, 0.8f, 0.78f, 0.8f) : primary ? new Color(0.95f, 0.66f, 0.25f) : st.EndsWith("pressed") ? new Color(0.99f, 0.82f, 0.45f) : st == "hover" ? new Color(1f, 0.98f, 0.93f) : new Color(0.98f, 0.96f, 0.9f, 0.96f), 8, 8, 2));
		int fs = (int)(13 * S), ks = (int)(10 * S); x.AddThemeFontSizeOverride("font_size", fs);
		var font = x.GetThemeDefaultFont() ?? ThemeDB.FallbackFont; float W(string t, int s) => font.GetStringSize(t, HorizontalAlignment.Left, -1, s).X;
		float w = W(x.Text, fs) + 16 * S;
		if (key != null)
		{
			var l = new Label { Text = key, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Key" };
			l.AddThemeFontSizeOverride("font_size", ks); l.AddThemeColorOverride("font_color", new Color(0.16f, 0.14f, 0.12f, 0.55f));
			l.SetAnchorsPreset(Control.LayoutPreset.FullRect); l.OffsetRight = -7 * S; x.AddChild(l);
			x.Alignment = HorizontalAlignment.Left; w += W(key, ks) + 5 * S;
		}
		x.CustomMinimumSize = new Vector2(Math.Max(w, 32 * S), 32 * S);
	}
}
