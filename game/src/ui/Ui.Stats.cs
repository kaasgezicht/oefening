using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Statistics, the store and the messages (the web's StatsUI and Store in fleet.js). Statistics: the company (cash, loan, income and
// spending this game year, last year and in all, with a graph of the cash) and each train, aircraft and the fishing boat (its rows:
// income, passengers, goods, km, flights, missions…); every number opens its graph (running totals for flows, the samples for
// levels; touch the graph for the value at a point). The store: each item with a turning 3D preview, its specs and a buy button.
// Messages: what the game said lately (the toasts), with the time.
public partial class Ui
{
	public readonly List<(string when, string what)> Messages = new();

	static readonly Dictionary<string, (string k, string label, string unit)[]> Rows = new()
	{
		["company"] = new[] { ("inc", "Income", "€"), ("exp", "Spending", "€") },
		["train"] = new[] { ("inc", "Income", "€"), ("pax", "Passengers carried", ""), ("cargo", "Goods delivered", "t"), ("km", "Distance", "km") },
		["plane"] = new[] { ("inc", "Income", "€"), ("cargo", "Crates delivered", ""), ("flights", "Cargo flights", ""), ("missions", "Rescue missions", ""), ("lives", "Lives saved", ""), ("fires", "Fires put out", ""), ("km", "Distance flown", "km") },
		["boat"] = new[] { ("inc", "Income", "€"), ("fish", "Fish sold", "kg") },
	};
	static string Fmt(double v, string u) => u == "€" ? "€ " + Money.F(v) : u == "km" ? $"{v:0.0} km" : u == "" ? Money.F(v) : $"{Money.F(v)} {u}";

	public void ShowStats()
	{
		var W = main.World; var L = W.Ledger; var M = W.Money; var b = Sheet("Statistics");
		b.AddChild(Text($"Game year {L.Year + 1} · cash € {Money.F(M.Cash)} · loan € {Money.F(M.Loan)}", 15, true));
		b.AddChild(Text($"Today: earned € {Money.F(M.IncToday)}, spent € {Money.F(M.ExpToday)} · yesterday: € {Money.F(M.IncYesterday)} / € {Money.F(M.ExpYesterday)}", 13));
		var co = L.Of("company", "Company", "company"); BookTable(b, co);
		var chart = new LineChart(S) { CustomMinimumSize = new Vector2(0, 170 * S) }; b.AddChild(chart); chart.Set(co, "cash", "now", "Cash", "€");
		if (main.World.Coast?.On == true) b.AddChild(Btn("Catch log", ShowCatchLog, small: true));
		b.AddChild(Text("Trains, aircraft and boats", 15, true));
		var others = L.Books.Values.Where(q => q.Kind != "company").OrderBy(q => q.Kind).ThenBy(q => q.Name).ToList();
		if (others.Count == 0) b.AddChild(Text("Nothing has earned yet: run a train, fly cargo or take a mission.", 13));
		foreach (var bk in others) { var k = bk; b.AddChild(Btn($"{bk.Name} · € {Money.F(bk.Tot.GetValueOrDefault("inc"))} in all", () => ShowBook(k), small: true)); }
	}

	void ShowBook(Ledger.Book bk)
	{
		var b = Sheet(bk.Name, true, ShowStats); b.AddChild(Text($"{bk.Kind} · game year {main.World.Ledger.Year + 1}", 13));
		var chart = new LineChart(S) { CustomMinimumSize = new Vector2(0, 170 * S) };
		BookTable(b, bk, chart); b.AddChild(chart); chart.Set(bk, "inc", "tot", "Income · running total", "€");
		b.AddChild(Text("Tap a number for its graph. A sample is taken every minute of play.", 12));
	}

	void BookTable(VBoxContainer b, Ledger.Book bk, LineChart chart = null)
	{
		var g = new GridContainer { Columns = 4 }; g.AddThemeConstantOverride("h_separation", (int)(10 * S)); b.AddChild(g);
		foreach (var h in new[] { "", "This year", "Last year", "In all" }) g.AddChild(Val(h, 13));
		foreach (var (k, label, u) in Rows.GetValueOrDefault(bk.Kind, Rows["train"]))
		{
			if (bk.Kind == "plane" && !bk.Tot.ContainsKey(k) && k != "inc" && k != "km") continue;
			g.AddChild(Val(label, 13));
			foreach (var (scope, dict) in new[] { ("yr", bk.Yr), ("ly", bk.Ly), ("tot", bk.Tot) })
			{
				var bt = Btn(Fmt(dict.GetValueOrDefault(k), u), () => chart?.Set(bk, k, scope, label, u), small: true); g.AddChild(bt);
			}
		}
		if (bk.Kind == "company") { g.AddChild(Val("Profit", 13)); foreach (var d in new[] { bk.Yr, bk.Ly, bk.Tot }) g.AddChild(Val(Fmt(d.GetValueOrDefault("inc") - d.GetValueOrDefault("exp"), "€"), 13)); }
	}

	// ---- the store
	public void ShowStore()
	{
		var W = main.World; var st = W.Store; var b = Sheet("Store"); b.AddChild(Text($"Cash € {Money.F(W.Money.Cash)}", 14, true));
		foreach (var it in Store.Items)
		{
			var card = new VBoxContainer(); b.AddChild(card);
			card.AddChild(Text($"{it.Name} · {it.Sub}", 15, true));
			card.AddChild(Preview(it.Model));
			foreach (var sp in it.Specs) card.AddChild(Text("• " + sp, 13));
			card.AddChild(Text(it.Desc, 13));
			if (st.Has(it.Id)) card.AddChild(Text("Owned — in the menu", 13, true));
			else card.AddChild(Btn($"Buy for € {Money.F(it.Price)}", () => { if (st.Buy(it.Id)) ShowStore(); }, primary: true));
		}
	}

	/// a turning 3D preview of a model in its own little world
	Control Preview(string model)
	{
		var box = new SubViewportContainer { Stretch = true, CustomMinimumSize = new Vector2(320 * S, 180 * S) };
		var vp = new SubViewport { OwnWorld3D = true, TransparentBg = true, Size = new Vector2I((int)(320 * S), (int)(180 * S)), RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible }; box.AddChild(vp);
		var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.58f, 0.62f), AmbientLightEnergy = 1 };
		vp.AddChild(new WorldEnvironment { Environment = env });
		vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 35, 0), LightEnergy = 1.3f });
		var spin = new Spinner(); vp.AddChild(spin);
		var m = WebModels.Get(model); float r = 8;
		if (m != null) { var mi = WebModels.Place(model, Transform3D.Identity, new Color(0, 0, 0.6f, 0)); var c = m.Box.GetCenter(); mi.Position = -c; spin.AddChild(mi); r = m.Box.Size.Length() * 0.8f; }
		var cam = new Camera3D { Fov = 40, Transform = new Transform3D(Basis.Identity, new Vector3(0, r * 0.35f, r)).LookingAt(Vector3.Zero, Vector3.Up) }; vp.AddChild(cam);   // (LookAt needs the tree; the sheet is not in it yet)
		return box;
	}
	partial class Spinner : Node3D { public override void _Process(double d) => RotateY((float)d * 0.5f); }

	// ---- messages
	public void ShowMessages()
	{
		var b = Sheet("Messages"); if (Messages.Count == 0) b.AddChild(Text("Nothing yet.", 13));
		foreach (var (when, what) in Enumerable.Reverse(Messages)) b.AddChild(Text($"{when} · {what}", 13));
	}
}

/// a line graph of one row of a book: running totals for flows (this year, last year or in all), the samples for levels; touch for a value
public partial class LineChart : Control
{
	readonly float S; List<(double x, double y)> pts = new(); string title = "", unit = ""; int hi = -1; bool byDay;
	public LineChart(float s) { S = s; MouseFilter = MouseFilterEnum.Stop; }
	public void Set(Ledger.Book bk, string k, string scope, string label, string u)
	{
		unit = u; bool lev = Ledger.Levels.Contains(k); var S0 = bk.Ser.AsEnumerable(); int dpy = Ledger.Current?.DaysPerYear ?? 4;
		if (scope == "yr") S0 = S0.Where(q => (int)Math.Floor(q["d"] / dpy) == bk.Yi); else if (scope == "ly") S0 = S0.Where(q => (int)Math.Floor(q["d"] / dpy) == bk.Yi - 1);
		var L = S0.ToList(); byDay = L.Count > 1 && L[^1]["d"] - L[0]["d"] > 0.02; pts.Clear(); double acc = 0;
		foreach (var q in L) { double x = byDay ? q["d"] : q["t"] / 60; if (lev) { if (q.TryGetValue(k, out var v)) pts.Add((x, v)); } else { acc += q.GetValueOrDefault(k); pts.Add((x, acc)); } }
		title = label + (lev ? "" : " · running total") + (scope == "yr" ? " · this year" : scope == "ly" ? " · last year" : scope == "tot" ? " · in all" : ""); hi = -1; QueueRedraw();
	}
	string F(double v) => unit == "€" ? "€ " + Money.F(v) : unit == "km" ? $"{v:0.0} km" : Money.F(v);
	public override void _GuiInput(InputEvent e)
	{
		if (pts.Count < 2 || !(e is InputEventMouseButton { Pressed: true } || e is InputEventMouseMotion || e is InputEventScreenTouch || e is InputEventScreenDrag)) return;
		float mx = e is InputEventMouse m ? m.Position.X : e is InputEventScreenTouch t ? t.Position.X : ((InputEventScreenDrag)e).Position.X;
		double x0 = pts[0].x, x1 = pts[^1].x; float l = 64 * S, r = 10 * S; int bi = 0; float bd = 1e9f;
		for (int i = 0; i < pts.Count; i++) { float px = l + (float)((pts[i].x - x0) / Math.Max(1e-9, x1 - x0)) * (Size.X - l - r), d = MathF.Abs(px - mx); if (d < bd) { bd = d; bi = i; } }
		hi = bi; QueueRedraw();
	}
	public override void _Draw()
	{
		var font = ThemeDB.FallbackFont; int fs = (int)(12 * S); float W = Size.X, H = Size.Y, l = 64 * S, r = 10 * S, t = 22 * S, b = 22 * S;
		DrawRect(new Rect2(0, 0, W, H), new Color(0, 0, 0, 0.06f));
		string head = hi >= 0 && hi < pts.Count ? $"{title}: {F(pts[hi].y)} · {(byDay ? $"day {pts[hi].x + 1:0.0}" : $"{pts[hi].x:0} min of play")}" : title;
		DrawString(font, new Vector2(8 * S, 16 * S), head, HorizontalAlignment.Left, -1, fs, new Color(0.25f, 0.22f, 0.18f));
		if (pts.Count < 2) { DrawString(font, new Vector2(8 * S, H / 2), pts.Count == 1 ? "One sample so far: the graph grows each minute of play." : "No data yet: a sample is taken every minute of play.", HorizontalAlignment.Left, -1, fs, new Color(0.45f, 0.4f, 0.32f)); return; }
		double x0 = pts[0].x, x1 = pts[^1].x, ymin = Math.Min(0, pts.Min(p => p.y)), ymax = Math.Max(1e-9, pts.Max(p => p.y)) * 1.08;
		Vector2 P((double x, double y) p) => new(l + (float)((p.x - x0) / Math.Max(1e-9, x1 - x0)) * (W - l - r), H - b - (float)((p.y - ymin) / (ymax - ymin)) * (H - t - b));
		for (int i = 0; i <= 3; i++) { double y = ymin + (ymax - ymin) * i / 3; float py = P((x0, y)).Y; DrawLine(new Vector2(l, py), new Vector2(W - r, py), new Color(0, 0, 0, 0.1f)); DrawString(font, new Vector2(4, py + 4), F(y), HorizontalAlignment.Left, l - 8, (int)(10 * S), new Color(0.4f, 0.36f, 0.3f)); }
		for (int i = 0; i <= 3; i++) { double x = x0 + (x1 - x0) * i / 3; DrawString(font, new Vector2(P((x, 0)).X - 20 * S, H - 6), byDay ? $"day {x + 1:0.0}" : $"{x:0} min", HorizontalAlignment.Left, -1, (int)(10 * S), new Color(0.4f, 0.36f, 0.3f)); }
		var line = pts.Select(P).ToArray(); DrawPolyline(line, new Color(0.85f, 0.62f, 0.15f), 2.5f * S, true);
		if (hi >= 0 && hi < line.Length) { DrawLine(new Vector2(line[hi].X, t), new Vector2(line[hi].X, H - b), new Color(0, 0, 0, 0.25f)); DrawCircle(line[hi], 5 * S, new Color(0.85f, 0.62f, 0.15f)); }
	}
}
