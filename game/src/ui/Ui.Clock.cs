using Godot;
using System;
using System.Linq;

namespace Trein;

// The clock panel (plan step I5): a click on the clock, O, or L3: the time of day, how fast the days go, season and weather, at the right so that
// you see it change. Also the tip under the bar while a world is made (core/Facts.cs).
public partial class Ui
{
	Label tip; Facts facts; double tipT; public string TipText => tip != null && IsInstanceValid(tip) && tip.Visible ? tip.Text : null; public Button ClockButton => clock;
	/// the forecast in the panel: what it is called, how many hours of the clock from now
	public static readonly (string name, float h)[] ForecastHours = { ("In 3 hours:", 3), ("in 8:", 8), ("tomorrow:", 24) };
	static string Hour(float v) => $"{(int)v:00}:{(int)(v % 1 * 60):00}";

	public bool ShowClock()
	{
		if (!main.InGame || main.Clock == null) return false; var C = main.Clock; var WX = main.World?.Weather; var b = Sheet("Time and weather", wide: 440);
		if (sheet.GetChild(0) is ColorRect dim) dim.Color = new Color(0, 0, 0, 0);
		if (Wide && sheet.GetChild(1) is PanelContainer p) { p.SetAnchorsPreset(Control.LayoutPreset.TopRight); p.GrowHorizontal = Control.GrowDirection.Begin; p.GrowVertical = Control.GrowDirection.End; p.OffsetLeft = p.OffsetRight = -10 * S; p.OffsetTop = 76 * S; sheetFoot = 56 * S; }
		var now = Text("", 14, true); b.AddChild(now); void Says() { string w = WX == null ? "" : $", {WX.Name}{(WX.Mode is "auto" or "moving" ? (WX.Moving ? " here" : "") : " (it stays so)")}"; now.Text = $"{C.Text} · {C.Season}{w}"; Fore(); } Label fore = null; string foreOf = null;
		void Fore() { if (fore == null) return; string t = WX.Moving ? string.Join(" · ", ForecastHours.Select(q => $"{q.name} {WX.Forecast(WX.Here.X, WX.Here.Z, q.h)}")) : WX.Mode == "auto" ? "No forecast: it changes by itself" : "No change to come"; if (t != foreOf) fore.Text = foreOf = t; }
		if (WX != null) b.AddChild(fore = Text("", 13)); Says();
		GridContainer Grid(int n) { var g = new GridContainer { Columns = n }; g.AddThemeConstantOverride("h_separation", (int)(4 * S)); g.AddThemeConstantOverride("v_separation", (int)(4 * S)); b.AddChild(g); return g; }
		Button B(Container to, string t, Action a, bool on = false) { var x = Btn(t, a, small: true, wrap: false); SlimButton(x, false, null); x.ToggleMode = true; x.ButtonPressed = on; x.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; to.AddChild(x); return x; }
		void One(Container g, string t) { foreach (var x in g.GetChildren().OfType<Button>()) x.SetPressedNoSignal(x.Text == t); Says(); }

		// the slider goes along with the clock, and the clock with the slider
		var day = Slider("Time of day", 0, 23.9f, 0.1f, C.TimeOfDay, Hour, v => { C.TimeOfDay = v; Says(); }); b.AddChild(day); var sl = day.GetChildren().OfType<HSlider>().First(); var head = day.GetChildren().OfType<Label>().First(); bool held = false; sl.DragStarted += () => held = true; sl.DragEnded += _ => held = false;
		live.Add(() => { Says(); if (!held) { sl.SetValueNoSignal(C.TimeOfDay); head.Text = $"Time of day: {Hour(C.TimeOfDay)}"; } });
		var hours = Grid(4); foreach (var (t, h) in new[] { ("Morning", 8f), ("Noon", 12.5f), ("Evening", 19.5f), ("Night", 23f) }) { var x = B(hours, t, () => { C.TimeOfDay = h; sl.SetValueNoSignal(h); head.Text = $"Time of day: {Hour(h)}"; Says(); }); x.ToggleMode = false; }
		b.AddChild(Slider("Day clock speed", 0, 600, 1, C.TimeSpeed, v => v == 0 ? "stopped" : $"{v:0}× (a day in {24 * 60 / Math.Max(v, 1):0} min)", v => C.TimeSpeed = v));
		b.AddChild(Text("Season", 14, true)); var ses = Grid(4); foreach (var s in GameClock.SeasonNames) { var q = s; B(ses, Cap(s), () => { C.Season = q; One(ses, Cap(q)); }, C.Season == s); }
		if (WX != null)
		{
			b.AddChild(Text("Weather", 14, true)); var g0 = Grid(2); var g = Grid(4); string N(string n) => n == "auto" ? "Changing (auto)" : n == "moving" ? "Travelling" : Cap(n);
			foreach (var n in Weather.Names) { var q = n; B(n is "moving" or "auto" ? g0 : g, N(n), () => { WX.Mode = q; if (q is not ("auto" or "moving")) WX.Name = q; One(g0, N(q)); One(g, N(q)); }, WX.Mode == n); }
			b.AddChild(Text("Travelling: rain and storms move over the land (see the map).", 12));
		}
		return true;
	}

	// ---- while loading

	/// a world is being made: which tips fit it
	public void TipsFor(WorldParams p, SaveData s) { facts = new Facts(p, s, (int)(Time.GetTicksUsec() % 1000003)); tipT = 0; }
	void TipTick(double delta)
	{
		bool on = loading != null && IsInstanceValid(loading) && loading.Visible && facts != null; if (!on) { if (tip != null) { if (IsInstanceValid(tip)) tip.QueueFree(); tip = null; } return; }
		if (tip == null || !IsInstanceValid(tip)) { tip = Lbl("", 15); tip.SetAnchorsPreset(Control.LayoutPreset.Center); tip.HorizontalAlignment = HorizontalAlignment.Center; float w = Math.Min(300 * S, GetViewport().GetVisibleRect().Size.X / 2 - 12 * S); tip.OffsetLeft = -w; tip.OffsetRight = w; tip.OffsetTop = 44 * S; root.AddChild(tip); tipT = 0; }
		if ((tipT -= delta) <= 0) { tipT = 10; tip.Text = Fill(facts.Next().Text); tip.Modulate = new Color(1, 1, 1, 0); }
		float a = Math.Min(1, tip.Modulate.A + (float)delta * 2); if (tip.Modulate.A < 1) tip.Modulate = new Color(1, 1, 1, a);
	}
}
