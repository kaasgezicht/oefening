using Godot;
using System;

namespace Trein;

// The build bar at the bottom of the screen while building track: what to do next (one line), the tools, and for Pieces the piece,
// slope and length choices with Place. Rebuilt only when its buttons change; the line of text follows every update.
public partial class Ui
{
	PanelContainer buildBar; Label buildInfo; string buildSig; bool buildFolded;
	public Button BuildButton;

	public void ShowBuild(BuildTool b)
	{
		if (BuildButton != null) BuildButton.Text = b != null && b.Active ? "Done" : "Build";
		if (b == null || !b.Active) { buildBar?.QueueFree(); buildBar = null; buildSig = null; return; }
		string sig = $"{b.Tool}{b.Remove}{b.Branch}{b.NewLine}{b.Dir}{b.Slope}{b.Len}{b.Cur != null}{b.Cur?.Fixed}{b.Plan != null}{b.Plan?.Ok}{b.Prefer}{b.Busy}{b.RtA != null}{RailSettings.BridgeType}{b.SG != null}{b.SGOk}{b.SG?.Len}{b.SG?.Town}{b.TwinCandidate() != null}{buildFolded}";
		if (buildBar != null && sig == buildSig) { buildInfo.Text = b.Info; return; }
		if (card != null) CloseCard();
		buildSig = sig; buildBar?.QueueFree();
		buildBar = new PanelContainer(); buildBar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
		buildBar.OffsetLeft = 8 * S; buildBar.OffsetRight = -8 * S; buildBar.OffsetBottom = -8 * S; buildBar.GrowVertical = Control.GrowDirection.Begin;
		buildBar.AddThemeStyleboxOverride("panel", Box(new Color(0.96f, 0.94f, 0.88f, 0.94f), 16, 10, 8));
		hud.AddChild(buildBar);
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(6 * S)); buildBar.AddChild(v);
		// the hint: a thin strip of at most two lines (folded: none)
		buildInfo = Text(b.Info, 14); buildInfo.MaxLinesVisible = 2; buildInfo.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; buildInfo.Visible = !buildFolded; v.AddChild(buildInfo);

		HFlowContainer Row() { var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(6 * S)); r.AddThemeConstantOverride("v_separation", (int)(6 * S)); v.AddChild(r); return r; }
		Button B(Container r, string t, Action a, bool on = false, bool primary = false, bool enabled = true)
		{
			var x = Btn(t, a, primary, small: true); x.ToggleMode = on; if (on) x.ButtonPressed = true; x.Disabled = !enabled; r.AddChild(x); return x;
		}

		HBoxContainer Group(Container r) { var g = new HBoxContainer(); g.AddThemeConstantOverride("separation", (int)(4 * S)); r.AddChild(g); return g; }
		var top = Row();
		// the fold handle: only the tools stay, the view is free
		B(top, buildFolded ? "▴" : "▾", () => { buildFolded = !buildFolded; ShowBuild(b); });
		B(top, "Pieces", () => b.SetTool(BuildTool.Mode.Pieces), on: b.Tool == BuildTool.Mode.Pieces && !b.Remove);
		B(top, "Draw", () => b.SetTool(BuildTool.Mode.Draw), on: b.Tool == BuildTool.Mode.Draw && !b.Remove);
		B(top, "Route", () => b.SetTool(BuildTool.Mode.Route), on: b.Tool == BuildTool.Mode.Route && !b.Remove);
		B(top, "Station", () => b.SetTool(BuildTool.Mode.Station), on: b.Tool == BuildTool.Mode.Station && !b.Remove);
		B(top, "Signals", () => b.SetTool(BuildTool.Mode.Signal), on: b.Tool == BuildTool.Mode.Signal && !b.Remove);
		B(top, "Junction", b.ToggleBranch, on: b.Branch);
		B(top, "Remove", b.ToggleRemove, on: b.Remove);
		B(top, "↶ Undo", b.UndoLast);

		if (b.Remove || b.Branch || buildFolded) return;
		string bridgeName = "Bridge: " + TrackView.BridgeNames[RailSettings.BridgeType];
		if (b.Tool == BuildTool.Mode.Pieces)
		{
			// one row of options for the tool (it wraps on a narrow screen)
			var r1 = Row(); var r2 = r1;
			if (b.Cur != null && !b.Cur.Fixed) B(r1, "⟲", () => b.RotStart(-1));
			B(r1, "◀◀", () => b.SetDir(-2), on: b.Dir == -2); B(r1, "◀", () => b.SetDir(-1), on: b.Dir == -1); B(r1, "▲", () => b.SetDir(0), on: b.Dir == 0);
			B(r1, "▶", () => b.SetDir(1), on: b.Dir == 1); B(r1, "▶▶", () => b.SetDir(2), on: b.Dir == 2);
			if (b.Cur != null && !b.Cur.Fixed) B(r1, "⟳", () => b.RotStart(1));
			// the slope: one button that steps through the choices
			string[] ks = { "auto", "level", "up", "down" }, names = { "Slope: follow", "Slope: level", "Slope: up", "Slope: down" };
			int si = Math.Max(0, Array.IndexOf(ks, b.Slope)); B(r2, names[si], () => b.SetSlope(ks[(si + 1) % ks.Length]));
			if (b.Dir == 0) { var g = Group(r2); B(g, "−", () => b.AddLen(-10)); g.AddChild(Val($"{b.Len:0} m")); B(g, "+", () => b.AddLen(10)); }
			B(r2, bridgeName, b.NextBridge);
			B(r2, "New line", b.ToggleNewLine, on: b.NewLine);
			B(r2, "Place", b.Confirm, primary: true, enabled: b.Plan != null && b.Plan.Ok);
		}
		else if (b.Tool == BuildTool.Mode.Route && b.Plan == null)
		{
			var r = Row();
			foreach (var (p, t) in new[] { (Route.Prefer.Scenic, "Scenic"), (Route.Prefer.Direct, "Direct"), (Route.Prefer.Tunnel, "Tunnels"), (Route.Prefer.Surface, "Surface") })
			{ var pp = p; B(r, t, () => b.SetPrefer(pp), on: b.Prefer == p); }
			if (b.RtA != null || b.Busy) B(r, b.Busy ? "Stop" : "Clear", () => b.RouteClear());
		}
		if (b.Tool == BuildTool.Mode.Station)
		{
			if (b.SG == null) { if (b.TwinCandidate() != null) B(Row(), "+ Second track", b.StationTwin); return; }
			var r = Row();
			B(r, "⇅ Other side", b.StationFlip);
			B(r, "Grand", b.StationGrand, on: b.SG.Town);
			{ var g = Group(r); B(g, "−", () => b.StationLen(-1), enabled: b.SG.Len > 44); g.AddChild(Val($"Platform {b.SG.Len:0} m")); B(g, "+", () => b.StationLen(1), enabled: b.SG.Len < 172); }
			B(r, "✓ Build", b.Confirm, primary: true, enabled: b.SGOk);
			B(r, "✕", b.Discard);
			return;
		}
		if (b.Tool == BuildTool.Mode.Signal) return;
		if (b.Tool != BuildTool.Mode.Pieces && b.Plan == null) B(Row(), bridgeName, b.NextBridge);
		if (b.Tool != BuildTool.Mode.Pieces && b.Plan != null)
		{
			var r = Row();
			B(r, bridgeName, b.NextBridge);
			B(r, "✓ Build", b.Confirm, primary: true, enabled: b.Plan.Ok);
			B(r, "✕", b.Discard);
		}
	}
}
