using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The goals in the interface (plan step I5; world/Goals.cs): under the money a small pill with the one you are nearest to; a click opens Company →
// Goals: the three of now with what to do, how far you are and the button that helps, what you reached, and the switch. One reached: a line
// at the top with the money, and the soft coin. Nothing opens by itself.
public partial class Ui
{
	Button goalPill; Goals goalsOf; double goalT; int goalGlow; AudioStreamWav goalCoin; public Button GoalPill => goalPill; public int GoalCoins;
	Goals Go => main.World?.Goals;
	public static string Fill(string how) => System.Text.RegularExpressions.Regex.Replace(how, @"\{([\w.]+)\}", m => Keymap.T(m.Groups[1].Value));
	static string Num(double v, string unit) => unit == "€" ? $"€ {Money.F(v)}" : unit == "km" && v < 100 ? $"{Math.Floor(v * 10) / 10:0.0}" : Money.F(Math.Floor(v + 1e-6));
	/// "34 of 100", "3,2 of 15 km"
	static string Far(Goals.Goal g) => $"{Num(Math.Min(g.Now(), g.Need()), g.Unit)} of {(g.Unit == "km" ? Money.F(g.Need()) : Num(g.Need(), g.Unit))}{(g.Unit is "" or "€" ? "" : " " + g.Unit)}";

	void MakeGoalPill(Container col)
	{
		var r = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; col.AddChild(r); goalPill = Btn("★", () => ShowCompany("goals"), small: true, wrap: false); goalPill.AddThemeStyleboxOverride("normal", Box(new Color(0.98f, 0.96f, 0.9f, 0.85f), 20, 12)); goalPill.CustomMinimumSize = new Vector2(48, 38) * S;
		goalPill.Visible = false; goalPill.TooltipText = "Your goals " + Keymap.Tag("map.company"); r.AddChild(goalPill); goalT = 0; goalGlow = 0;
	}
	bool GoalShown => Go?.On == true && Go.Now.Count > 0 && !main.Guide && main.InGame && !Steering && !InCab && main.Builder?.Active != true;

	void GoalsTick(double dt)
	{
		if (Go is not { } G || goalPill == null || !IsInstanceValid(goalPill)) return;
		if (!ReferenceEquals(goalsOf, G)) { goalsOf = G; G.Reached += GoalReached; }
		if ((goalT -= dt) > 0) return; goalT = 0.5; bool show = GoalShown; if (goalPill.Visible != show) goalPill.Visible = show; if (!show) return;
		var g = G.Active.OrderByDescending(q => q.Share).First(); string s = $"★ {g.Name} · {(int)(g.Share * 100)} %"; if (goalPill.Text != s) goalPill.Text = s;
		if (goalGlow > 0) goalPill.AddThemeStyleboxOverride("normal", Box(--goalGlow > 0 ? new Color(1f, 0.82f, 0.4f, 0.96f) : new Color(0.98f, 0.96f, 0.9f, 0.85f), 20, 12));
	}
	void GoalReached(Goals.Goal g)
	{
		if (!main.InGame) return; Toast($"★ Goal reached: {g.Name} · + € {Money.F(g.Pay)}"); toastT = 7; goalGlow = 12; goalT = 0;
		if (Settings.D.PayCoin) { GoalCoins++; main.World.TrainsView?.Sfx?.PlayUi(goalCoin ??= Sfx.Coin(), -9); }
	}

	void GoalsPage(VBoxContainer page)
	{
		var G = Go; var (a, b) = Cols(page, 1.7f); void Again() => ShowCompany("goals");
		if (!G.On) a.AddChild(Text("Three small goals at a time: for the railway, the villages, the sea and the air. Each pays a little once and shows you something you may not have tried. There is no hurry, and you can put any of them away.", 14));
		else if (G.Now.Count == 0) a.AddChild(Text(G.Away.Count > 0 ? "Nothing left but what you put away." : "You have reached them all. The world is yours!", 15, true));
		else foreach (var g in G.Active.ToList())
		{
			var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; card.AddThemeStyleboxOverride("panel", Box(new Color(1, 1, 1, 0.62f), 12, 10, 7)); a.AddChild(card); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(4 * S)); card.AddChild(v);
			var top = new HBoxContainer(); v.AddChild(top); var n = Text(g.Name, 15, true); n.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; top.AddChild(n); top.AddChild(Val($"€ {Money.F(g.Pay)}", 14)); v.AddChild(Text(Fill(g.How), 12));
			var row = new HBoxContainer(); v.AddChild(row); var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0, Value = g.Share, ShowPercentage = false, CustomMinimumSize = new Vector2(10, 12 * S), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; row.AddChild(bar);
			bar.AddThemeStyleboxOverride("background", Box(new Color(0.8f, 0.76f, 0.68f), 6, 0, 0)); bar.AddThemeStyleboxOverride("fill", Box(DotRun, 6, 0, 0)); var far = Val(Far(g), 12); row.AddChild(far); live.Add(() => { bar.Value = g.Share; far.Text = Far(g); });
			void B(string t, Action act, bool first) { var x = Btn(t, act, small: true, wrap: false); SlimButton(x, first, null); row.AddChild(x); }
			var (w, go) = g.Go switch { "build" => ("Build", (Action)main.OpenBuild), "vehicles" => ("Vehicles", () => ShowVehicles()), "map" => ("Map", () => ShowMap()), _ => ("Trains", ShowTrains) }; B(w, go, true); B("Not this one", () => { G.PutAway(g.Id); goalT = 0; Again(); }, false);
		}
		b.AddChild(Text(G.On || G.Done.Count > 0 ? $"Reached: {G.Done.Count} of {G.All.Count(g => g.Can() || G.Done.Contains(g.Id))}" : "Four groups", 15, true));
		foreach (var (id, name) in Goals.Groups) { var L = G.All.Where(g => g.Group == id && (g.Can() || G.Done.Contains(g.Id))).ToList(); if (L.Count > 0) b.AddChild(Text($"{name}: {string.Concat(L.Select(g => G.Done.Contains(g.Id) ? "★" : "☆"))}", 14)); }
		if (G.Done.Count > 0) b.AddChild(Text("Last: " + string.Join(", ", Enumerable.Reverse(G.Done).Take(3).Select(id => G.Of(id)?.Name)), 12));
		if (G.On && G.Away.Count > 0) { var x = Btn($"Bring back what I put away ({G.Away.Count})", () => { G.BringBack(); Again(); }, small: true); SlimButton(x, false, null); b.AddChild(x); }
		b.AddChild(Check("Goals", G.On, v => { G.Switch(v); goalT = 0; Again(); }));
	}
}
