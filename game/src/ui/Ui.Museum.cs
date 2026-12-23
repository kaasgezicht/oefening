using Godot;
using System;
using System.Linq;

namespace Trein;

// The sea museum's sheet: 24 places, what stands there or where to look for it, what lies in your store and can go on show, and what the visitors do.
public partial class Ui
{
	Museum MU => main.World?.Museum;
	/// where an unknown treasure lies, in words
	static string WhereOf(Find f) => f.Zone switch { 0 => "in shallow water, down to 40 m", 1 => "on the shelf, 40 to 90 m deep", _ => "in the deep, below 90 m" };
	/// how the visitors do: they come only when a train joins the museum's village to another station
	public string VisitLine()
	{
		var T = main.World.Trains; var v = MU.Site.V; if (MU.Shown.Count == 0) return "Nothing on show yet: visitors come for what stands here."; if (!main.World.Net.Stations.Any(s => T.ForMuseum(s))) return $"Nobody can come: {v.Name} has no station yet.";
		int n = T.VisitFrom.Count; return n == 0 ? $"Nobody can come: let a train with coaches run between {v.Name} and another station." : $"They come by train from {Many(n, "station")}. {(MU.Inside > 0 ? $"{MU.Inside} inside now" : "Nobody inside now")}, {Money.F(MU.Visits)} so far.";
	}
	public bool PickMuseum(Vector2 at)
	{
		if (MU?.Site is not { } s || GetViewport().GetCamera3D() is not { } cam) return false; var o = new Vector3(s.X, s.Y + 3, s.Z) - Origin.Shift; if (cam.IsPositionBehind(o)) return false; float px = cam.UnprojectPosition(o).DistanceTo(at), size = cam.UnprojectPosition(o + cam.GlobalBasis.X * 13).DistanceTo(cam.UnprojectPosition(o));
		if (px > Math.Max(22 * S, size)) return false; ShowMuseum(); return true;
	}
	public void ShowMuseum(Action back = null)
	{
		if (MU == null || !MU.There) return; if (!MU.Open) { var h = MU.Offers.FirstOrDefault(); if (h != null) ShowVillage(h); return; }
		var M = MU; var D = main.World.Dive; void Again() => ShowMuseum(back); var b = Sheet($"Sea museum · {M.Site.V.Name}", wide: 1120, onClose: back); b.AddThemeConstantOverride("separation", (int)(6 * S)); var ready = M.Ready.ToList();
		var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", (int)(10 * S)); b.AddChild(top); var words = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; words.AddThemeConstantOverride("separation", 0); top.AddChild(words);
		words.AddChild(Text($"{M.Shown.Count} of {Museum.All.Length} on show · {M.PerDay:0.#} passengers a day{(M.Full ? ", doubled: the set is full" : "")}", 15, true)); var line = Text(VisitLine(), 13); words.AddChild(line); live.Add(() => line.Text = VisitLine());
		if (ready.Count > 0) { var all = Btn($"Put {(ready.Count == 1 ? "it" : $"all {ready.Count}")} on show", () => { foreach (var f in ready) M.Give(f.Id); Again(); }, primary: true, small: true, wrap: false); all.TooltipText = "What you give stays here for good"; top.AddChild(all); }
		top.AddChild(Btn("Look", () => { CloseSheet(); if (InCab) LeaveCab(); CloseCard(); var s = M.Site; main.Cam.Follow = null; main.Cam.Target = new Vector3(s.X, s.Y, s.Z); main.Cam.Dist = 60; main.Cam.Pitch = 0.6f; main.Cam.Yaw = -s.Rot + MathF.PI + 0.5f; }, small: true, wrap: false));
		var g = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; g.AddThemeConstantOverride("h_separation", (int)(18 * S)); g.AddThemeConstantOverride("v_separation", (int)(5 * S)); b.AddChild(g);
		// flat buttons: eight rows of them fit on the Deck's screen
		Button Slim(Button x) { SlimButton(x, false, null); x.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return x; }
		foreach (var f in Museum.All)
		{
			bool on = M.Shown.Contains(f.Id), have = ready.Contains(f), sold = !on && !have && M.Sold(f), known = on || have || sold || D.Knows(f.Id); var r = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; r.AddThemeConstantOverride("separation", (int)(6 * S)); g.AddChild(r);
			var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 }; v.AddThemeConstantOverride("separation", 0); r.AddChild(v); var name = Text(known ? f.Name : "Not found yet", 13, on || have); v.AddChild(name); v.AddChild(Text(on || have ? f.Text : sold ? "You sold it. A collector would part with it." : known ? "On board, or still down there" : "Look " + WhereOf(f), 12)); if (!on && !have) v.Modulate = new Color(1, 1, 1, 0.62f);
			if (have) r.AddChild(Slim(Btn("Show", () => { M.Give(f.Id); Again(); }, small: true, wrap: false))); else if (sold) { var x = Btn($"€ {Money.F(Museum.Back(f))}", () => { M.BuyBack(f.Id); Again(); }, small: true, wrap: false); x.TooltipText = "Buy it back and put it on show"; x.Disabled = !main.World.Money.Has(Museum.Back(f)); r.AddChild(Slim(x)); }
		}
	}
	/// the museum's line on a harbour village's sheet
	void MuseumRow(Village v, Func<string, string, HBoxContainer> row, Action again)
	{
		var M = MU; if (M == null || !M.There) return; if (M.Site?.V == v) { row("Sea museum", $"{M.Shown.Count} of {Museum.All.Length} on show, {M.PerDay:0.#} passengers a day").AddChild(Btn("Museum", () => ShowMuseum(again), small: true, wrap: false)); return; }
		if (M.Open || !M.Offers.Contains(v)) return; var x = Btn($"Build for € {Money.F(Museum.Price)}", () => { var err = M.Build(v); if (err != null) { Toast(err); again(); } else ShowMuseum(again); }, small: true, wrap: false); x.Disabled = !main.World.Money.Has(Museum.Price); row("Sea museum", "Shows your treasures from the sea. Visitors come for each of them, by train").AddChild(x);
	}
}
