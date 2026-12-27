using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The frame of the interface (plan step I1). Every main sheet fits the Deck's screen without scrolling: what belongs together sits in tabs
// (LB/RB or , . go through them), pages lie in two columns where there is room, long lists have pages. Here: the menus, the company
// (a click on the money: overview, money, statistics, catch log, messages) and the vehicles (yours first, then what you can buy).
public partial class Ui
{
	// ---- tabs

	(string id, string title)[] sheetTabs; string sheetTab, focusWant; Action<string> tabGo; Button tabButton;
	public string SheetTab => sheetTab; public IEnumerable<string> SheetTabs => sheetTabs?.Select(t => t.id) ?? Array.Empty<string>();
	bool Wide => GetViewport().GetVisibleRect().Size.X > 800 * S;

	void AddTabs(Container to)
	{
		Button before = null; tabButton = null;
		foreach (var (id, title) in sheetTabs)
		{
			var q = id; var go = tabGo; var x = Btn(title, () => go(q), small: true); x.Name = "Tab_" + id; SlimButton(x, false, null); x.CustomMinimumSize = new Vector2(x.CustomMinimumSize.X, 40 * S);
			x.ToggleMode = true; x.ButtonPressed = id == sheetTab; if (id == sheetTab) tabButton = x; to.AddChild(x);
			if (before != null) { x.FocusNeighborLeft = "../" + before.Name; before.FocusNeighborRight = "../" + x.Name; } before = x;   // (sliders under the row would otherwise win from the tab beside this one)
		}
	}
	/// LB, RB or , and . in a sheet with tabs: the one beside this one. False: it has none
	public bool SheetPage(int d)
	{
		if (sheet == null || sheetTabs == null) return false; int n = sheetTabs.Length, i = (Array.FindIndex(sheetTabs, q => q.id == sheetTab) + d + n) % n;
		focusWant = sheetTabs[i].title; tabGo(sheetTabs[i].id); return true;
	}

	/// a sheet drawn again (a tab, a price, + and −) keeps the controller's or the keyboard's place: the control with the same words, else at the same spot
	static List<Control> Focusables(Node n) => n.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.FocusMode == Control.FocusModeEnum.All && c is BaseButton or Godot.Range or LineEdit && c.IsVisibleInTree()).ToList();
	static string Words(Control c) => c is Button b ? b.Text : "";
	void KeepFocus(string title)
	{
		var own = GetViewport().GuiGetFocusOwner(); string want = focusWant; focusWant = null; int at = -1;
		if (want == null && own != null && sheet != null && sheetTitle == title && sheet.IsAncestorOf(own)) { var L = Focusables(sheet); at = L.IndexOf(own); want = Words(own); }
		if (want == null || !(Pad.Active || Pad.Keys)) return;
		Callable.From(() =>
		{
			if (sheet == null || !IsInstanceValid(sheet) || GetViewport().GuiGetFocusOwner() != null) return; var L = Focusables(sheet); if (L.Count == 0) return;
			(L.Where(c => want != "" && Words(c) == want).OrderBy(c => Math.Abs(L.IndexOf(c) - at)).FirstOrDefault() ?? L[Math.Clamp(at, 0, L.Count - 1)]).GrabFocus();
		}).CallDeferred();
	}
	string sheetTitle; public string SheetTitle => sheet == null ? null : sheetTitle;

	/// two columns side by side where the screen is wide enough, else both are the page itself
	(VBoxContainer a, VBoxContainer b) Cols(VBoxContainer page, float first = 1)
	{
		if (!Wide) return (page, page);
		var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", (int)(20 * S)); page.AddChild(h);
		VBoxContainer C() { var c = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1, CustomMinimumSize = new Vector2(10, 0) }; h.AddChild(c); return c; }
		var l = C(); var q = C(); l.SizeFlagsStretchRatio = first; Wire(l, q); return (l, q);
	}
	/// the D-pad goes straight up and down within a column (Godot's own choice jumps to the other one), from the top to the tab, and sideways to what lies at the same height
	async void Wire(VBoxContainer l, VBoxContainer q)
	{
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!IsInstanceValid(l) || l.IsQueuedForDeletion() || !l.IsInsideTree() || sheet == null || !sheet.IsAncestorOf(l)) return;
		float Mid(Control c) => c.GetGlobalRect().GetCenter().X; float Row(Control c) => c.GetGlobalRect().GetCenter().Y; var tab = tabButton != null && IsInstanceValid(tabButton) ? tabButton : null;
		var cols = new[] { Focusables(l), Focusables(q) };
		foreach (var L in cols) foreach (var c in L)
			{
				var r = c.GetGlobalRect(); var up = L.Where(o => o.GetGlobalRect().End.Y <= r.Position.Y + 1).OrderByDescending(o => MathF.Round(Row(o))).ThenBy(o => Math.Abs(Mid(o) - Mid(c))).FirstOrDefault(); var down = L.Where(o => o.GetGlobalRect().Position.Y >= r.End.Y - 1).OrderBy(o => MathF.Round(Row(o))).ThenBy(o => Math.Abs(Mid(o) - Mid(c))).FirstOrDefault();
				if ((up ?? tab) is { } u) c.FocusNeighborTop = c.GetPathTo(u); c.FocusNeighborBottom = c.GetPathTo(down ?? (footButton != null && IsInstanceValid(footButton) ? footButton : c));
				var other = L == cols[0] ? cols[1] : cols[0]; bool edge = !L.Any(o => o != c && Math.Abs(Row(o) - Row(c)) < 8 && (L == cols[0] ? Mid(o) > Mid(c) : Mid(o) < Mid(c)));
				if (edge && l != q && other.OrderBy(o => Math.Abs(Row(o) - Row(c))).FirstOrDefault() is { } side) { if (L == cols[0]) c.FocusNeighborRight = c.GetPathTo(side); else c.FocusNeighborLeft = c.GetPathTo(side); }
			}
		var first = cols[0].Concat(cols[1]).FirstOrDefault(); if (tab != null && first != null) foreach (var t in tab.GetParent().GetChildren().OfType<Button>()) t.FocusNeighborBottom = t.GetPathTo((Mid(t) > q.GlobalPosition.X ? cols[1].FirstOrDefault() : null) ?? first);
	}

	readonly Dictionary<string, int> listAt = new();
	/// a long list a page at a time, with "Newer" and "Older" (or other words) under it; again draws the sheet once more
	void Paged<T>(VBoxContainer to, string key, IReadOnlyList<T> all, int per, Action<T> draw, Action again, string prev = "Previous", string next = "Next")
	{
		int pages = Math.Max(1, (all.Count + per - 1) / per), at = Math.Clamp(listAt.GetValueOrDefault(key), 0, pages - 1); listAt[key] = at;
		foreach (var x in all.Skip(at * per).Take(per)) draw(x);
		if (pages < 2) return;
		var r = new HBoxContainer(); to.AddChild(r);
		void B(string t, int d) { var b = Btn(t, () => { listAt[key] = at + d; again(); }, small: true, wrap: false); SlimButton(b, false, null); if (at + d < 0 || at + d >= pages) Off(b); r.AddChild(b); }
		B(prev, -1); r.AddChild(Val($"{at + 1} of {pages}", 12)); B(next, 1);
	}
	/// a button that can't be used now: grey, and the D-pad passes it by
	static void Off(Button b) { b.Disabled = true; b.FocusMode = Control.FocusModeEnum.None; }

	/// a menu sheet by name (screenshots, the self-test): "settings:speed", "company:stats"
	public void Open(string name)
	{
		var q = name.Split(':'); string tab = q.Length > 1 ? q[1] : null;
		switch (q[0])
		{
			case "menu": ShowGameMenu(); break; case "more": ShowMore(ShowGameMenu); break; case "update": ShowUpdate(); break; case "main": ShowMainMenu(); break; case "settings": ShowSettings(null, tab); break;
			case "company": ShowCompany(tab); break; case "music": ShowMusic(null, tab); break; case "money": ShowMoney(); break; case "loco": ShowGreen(ShowTrains); break; case "museum": ShowMuseum(); break; case "stats": ShowStats(); break; case "messages": ShowMessages(); break; case "catch": ShowCatchLog(); break;
			case "vehicles": case "store": ShowVehicles(tab); break; case "trains": ShowTrains(); break; case "clock": ShowClock(); break; case "loading": ShowHud(false); TipsFor(main.World.P, null); Loading(0.4f, "Growing the woods"); break; case "details": ShowNewGame(); ShowNewDetails(tab ?? "Land"); break; case "map": ShowMap(); break; case "village": if (main.World?.Villages.List.FirstOrDefault() is { } fv) ShowVillage(tab == "harbour" ? main.World.Coast?.H.FirstOrDefault()?.V ?? fv : fv); break; case "station": if (main.World?.Net.Stations.FirstOrDefault() is { } fs) ShowStation(fs); break; case "load": ShowLoad(null); break; case "new": ShowNewGame(); break;
			case "help": ShowHelp(tab); break; case "log": ShowLog(null); break; case "crash": ShowCrashNotice(() => { }); break;
		}
	}

	// ---- the menus

	public void ShowMainMenu()
	{
		var b = Sheet("Trein", closable: false);
		b.AddChild(Text("A toy train world. Build railways across mountain islands.", 14));
		var last = Saves.List().FirstOrDefault();
		if (last.d != null) b.AddChild(Btn($"Continue — {SaveLine(last.d)}", () => main.LoadGame(last.slot), primary: true));
		UpdateLine(b);
		b.AddChild(Btn("New game", ShowNewGame, primary: last.d == null));
		b.AddChild(Btn("Load game", () => ShowLoad(ShowMainMenu)));
		b.AddChild(Btn("Settings", () => ShowSettings(ShowMainMenu)));
		b.AddChild(Btn("Help: keys and buttons", () => ShowHelp("map", ShowMainMenu)));
		b.AddChild(Btn("More", () => ShowMore(ShowMainMenu)));
		b.AddChild(Text($"Build {Build.Number}", 11));
	}

	public void ShowGameMenu()
	{
		var b = Sheet("Menu", wide: 460);
		b.AddChild(Btn("Resume", CloseSheet, primary: true));
		b.AddChild(Btn("Save game", () => { if (main.SaveGame(null)) Toast("Game saved"); CloseSheet(); }));
		b.AddChild(Btn("Load game", () => ShowLoad(ShowGameMenu)));
		b.AddChild(Btn("Music", () => ShowMusic(ShowGameMenu)));
		b.AddChild(Btn("Settings", () => ShowSettings(ShowGameMenu)));
		b.AddChild(Btn("Help: keys and buttons", () => ShowHelp(null, ShowGameMenu)));
		b.AddChild(Btn("Map", () => ShowMap()));
		if (main.InGame && speedOne?.Visible == true) b.AddChild(Btn("Vehicles", () => ShowVehicles()));   // (a narrow screen's bar has no room for it)
		b.AddChild(Btn("More", () => ShowMore(ShowGameMenu)));
		b.AddChild(Btn("Main menu (saves first)", () => main.ToMenu()));
	}

	void ShowMore(Action back)
	{
		var b = Sheet("More", onClose: back, wide: 460);
		if (main.InGame) b.AddChild(Btn("Report a problem", () => { CloseSheet(); main.Report(); }));
		b.AddChild(Btn("Debug log", () => ShowLog(() => ShowMore(back))));
		b.AddChild(Btn("Check for update", () => ShowUpdate(() => ShowMore(back))));
		b.AddChild(Text($"Build {Build.Number}", 11));
	}

	// ---- the company

	string companyTab = "overview";
	/// the money pill, C or D-pad up: all about the company, a tab each
	public void ShowCompany(string tab = null)
	{
		var W = main.World; if (W?.Money == null) return; bool fish = W.Coast?.On == true && W.Fishing != null;
		var tabs = new List<(string, string)> { ("overview", "Overview"), ("goals", "Goals"), ("money", "Money"), ("stats", "Statistics") }; if (fish) tabs.Add(("catch", "Catch log")); tabs.Add(("messages", "Messages"));
		if (tab != null) companyTab = tab; if (!tabs.Any(t => t.Item1 == companyTab)) companyTab = "overview";
		var b = Sheet("Company", wide: 900, tabs: tabs.ToArray(), tab: companyTab, go: t => ShowCompany(t));
		switch (companyTab) { case "goals": GoalsPage(b); break; case "money": MoneyPage(b); break; case "stats": StatsPage(b); break; case "catch": CatchPage(b); break; case "messages": MessagesPage(b); break; default: OverviewPage(b); break; }
	}
	public void ShowMoney() => ShowCompany("money"); public void ShowStats() => ShowCompany("stats"); public void ShowMessages() => ShowCompany("messages"); public void ShowCatchLog() => ShowCompany("catch");

	void OverviewPage(VBoxContainer page)
	{
		var W = main.World; var M = W.Money; var L = W.Ledger; var (a, b) = Cols(page);
		a.AddChild(Text($"€ {Money.F(M.Cash)}", 24, true)); if (M.Loan > 0) a.AddChild(Text($"and a loan of € {Money.F(M.Loan)}", 13)); if (M.Free) a.AddChild(Text("Free building is on", 13));
		var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", (int)(18 * S)); a.AddChild(g);
		foreach (var h in new[] { "", "Earned", "Spent" }) g.AddChild(Val(h, 13));
		foreach (var (n, i, e) in new[] { ("Today", M.IncToday, M.ExpToday), ("Yesterday", M.IncYesterday, M.ExpYesterday) }) { g.AddChild(Val(n, 13)); g.AddChild(Val("€ " + Money.F(i), 13)); g.AddChild(Val("€ " + Money.F(e), 13)); }
		double Sum(string kind, string k) => L.Books.Values.Where(q => q.Kind == kind).Sum(q => q.Tot.GetValueOrDefault(k)); int n1 = W.Trains.List.Count, st = W.Net.Stations.Count; float km = W.Net.Segs.Where(s => !s.Pend).Sum(s => s.L) / 1000;
		a.AddChild(Text($"{Many(n1, "train")}, {Many(st, "station")}, {km:0.0} km of track", 14, true));
		a.AddChild(Text($"{Many((int)Sum("train", "pax"), "passenger")} and {Money.F(Sum("train", "cargo"))} t of goods brought so far", 13));
		if (Sum("boat", "fish") > 0) a.AddChild(Text($"{Money.F(Sum("boat", "fish"))} kg of fish sold", 13)); if (Sum("plane", "lives") > 0) a.AddChild(Text($"{Money.F(Sum("plane", "lives"))} lives saved from the air", 13));
		var r = Flow(a); r.AddChild(Btn("Trains", ShowTrains, small: true, wrap: false)); r.AddChild(Btn("Vehicles", () => ShowVehicles(), small: true, wrap: false));
		var chart = new LineChart(S) { CustomMinimumSize = new Vector2(0, 170 * S) }; b.AddChild(chart); chart.Set(L.Of("company", "Company", "company"), "cash", "now", "Cash", "€");
		b.AddChild(Text("Lately", 14, true)); if (Messages.Count == 0) b.AddChild(Text("Nothing yet.", 13));
		foreach (var (when, what) in Enumerable.Reverse(Messages).Take(5)) { var t = Text($"{when} · {what}", 12); t.MaxLinesVisible = 2; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; b.AddChild(t); }
	}
	public static string Many(int n, string one) => $"{Money.F(n)} {one}{(n == 1 ? "" : "s")}";

	void MoneyPage(VBoxContainer page)
	{
		var m = main.World.Money; var (a, b) = Cols(page);
		a.AddChild(Text($"Cash € {Money.F(m.Cash)}", 18, true));
		a.AddChild(Text($"Loan € {Money.F(m.Loan)} of € {Money.F(Money.MaxLoan)} (5 % a year, paid daily)", 14));
		a.AddChild(Text($"Today: earned € {Money.F(m.IncToday)}, spent € {Money.F(m.ExpToday)}", 14));
		a.AddChild(Text($"Yesterday: earned € {Money.F(m.IncYesterday)}, spent € {Money.F(m.ExpYesterday)}", 14));
		var r = Flow(a);
		r.AddChild(Btn($"Borrow € {Money.F(Money.Step)}", () => { var e = m.Borrow(); if (e != null) Toast(e); ShowMoney(); }, small: true, wrap: false));
		r.AddChild(Btn($"Repay € {Money.F(Money.Step)}", () => { var e = m.Repay(); if (e != null) Toast(e); ShowMoney(); }, small: true, wrap: false));
		a.AddChild(Check("Free building: everything costs € 0 (track, stations, trains, vehicles)", m.Free, v => { m.Free = v; Toast(v ? "Everything is free now" : "Prices are back"); }));
		a.AddChild(Text("Track costs €\u00a0110 a metre (bridges and tunnels more), a station €\u00a025.000, a train €\u00a040.000 and €\u00a015.000 a vehicle. Passengers pay by distance, less when the trip was slow; goods by the ton and kilometre.", 13));
		b.AddChild(Text("Latest", 15, true)); if (m.Recent.Count == 0) b.AddChild(Text("Nothing yet.", 13));
		for (int i = m.Recent.Count - 1; i >= 0; i--) { var (v, why) = m.Recent[i]; b.AddChild(Text(v == 0 ? why : $"{(v > 0 ? "+" : "−")} € {Money.F(Math.Abs(v))}  {why}", 13)); }
	}

	void StatsPage(VBoxContainer page)
	{
		var W = main.World; var L = W.Ledger; var (a, b) = Cols(page); a.AddChild(Text($"Game year {L.Year + 1}", 15, true));
		var co = L.Of("company", "Company", "company"); var chart = new LineChart(S) { CustomMinimumSize = new Vector2(0, 170 * S) }; BookTable(a, co, chart); a.AddChild(chart); chart.Set(co, "cash", "now", "Cash", "€");
		a.AddChild(Text("Press a number for its graph.", 12));
		b.AddChild(Text("Trains, aircraft and boats", 15, true));
		var others = L.Books.Values.Where(q => q.Kind != "company").OrderBy(q => q.Kind).ThenBy(q => q.Name).ToList();
		if (others.Count == 0) b.AddChild(Text("Nothing has earned yet: run a train, fly cargo or take a mission.", 13));
		Paged(b, "books", others, 7, bk => b.AddChild(Btn($"{bk.Name} · € {Money.F(bk.Tot.GetValueOrDefault("inc"))} in all", () => ShowBook(bk), small: true)), ShowStats);
	}

	void MessagesPage(VBoxContainer page)
	{
		Wire(page, page); int per0 = page.GetChildCount(); NeedsRows(page); if (Messages.Count == 0) page.AddChild(Text("Nothing yet.", 13));
		Paged(page, "messages", Enumerable.Reverse(Messages).ToList(), page.GetChildCount() > per0 ? 6 : 11, m => page.AddChild(Text($"{m.when} · {m.what}", 13)), ShowMessages, "Newer", "Older");
	}

	// ---- vehicles

	record Ride(string Name, string Sub, string Model, string[] Specs, string Desc, string Where, Action Take, Store.Item Buy);
	static string Km(float m) => m < 950 ? $"{MathF.Round(m / 10) * 10:0} m" : $"{m / 1000:0.0} km";

	/// what you can take out, what is yours first; then what the money can buy
	List<Ride> Rides()
	{
		var W = main.World; var F = W.Fishing; var c = main.Cam.Target; var at = new Vector2(c.X, c.Z); var L = new List<Ride>();
		void Free(Action a) { if (W.Plane?.On == true) LeavePlane(); if (F?.Drv != null) LeaveBoat(); LeaveSub(true); a(); }
		string Near(string none) => W.Air?.SpawnSpot(c) is { } q ? $"At the airstrip of {q.s.V?.Name ?? q.s.N.ToString()}, {Km(new Vector2(q.x - at.X, q.z - at.Y).Length())} away" : none;
		if (F != null && W.Coast?.On == true && W.Coast.H.Count > 0)
		{
			var all = W.Coast.H.OrderBy(h => (new Vector2(h.X, h.Z) - at).Length()).ToList(); var hb = all.FirstOrDefault(h => h.Boats.Any(q => F.Of(q)?.St == "moor"));
			L.Add(new("Fishing boat", "A crew, a net and a hold", "fishBoatA@0", new[] { "Follow the gulls to a shoal", "Sell your catch at any harbour", "Better gear at a quay" },
				"A boat from one of the fishing harbours. Set the net over a shoal, tow it slowly, haul it in before it tears, and sell the fish where they pay well. When you leave, the crew sails it home.",
				hb == null ? "All boats are out at sea: click one to take it over" : $"In the harbour of {hb.V?.Name ?? "the coast"}, {Km((new Vector2(hb.X, hb.Z) - at).Length())} away", hb == null ? null : () => Free(() => TakeBoat(hb)), null));
		}
		if (W.Plane == null) return L;
		L.Add(new("Staggerwing", "Biplane, comes with the game", "plane_body", new[] { "Airstrips and flat fields", "Cargo flights between airstrips", "Folding wheels" },
			"The company's own biplane. Build airstrips at villages and fly crates between them, or just look at your railway from above.", Near("On a flat field near here"), () => Free(() => Fly()), null));
		foreach (var it in Store.Items.OrderBy(i => W.Store.Has(i.Id) ? 0 : 1))
		{
			if (it.Id == "sub")
			{
				if (W.Coast?.On != true || W.Coast.H.Count == 0) continue; bool have = W.Store.Has("sub"); var hs = W.Sub?.Near(c.X, c.Z);
				L.Add(new(it.Name, it.Sub, it.Model, it.Specs, it.Desc, !have ? null : hs == null ? "No harbour here is deep enough" : $"In the harbour of {hs.V?.Name ?? "the coast"}, {Km((new Vector2(hs.X, hs.Z) - at).Length())} away", have && hs != null ? () => Free(() => TakeSub(hs)) : null, have ? null : it)); continue;
			}
			bool own = W.Store.Has(it.Id); var kind = it.Id switch { "beaver" => Plane.Beaver, "heli" => Plane.Heli, _ => Plane.CL415 };
			void Go() => Free(() => { Fly(kind); if (kind == Plane.CL415 && W.Fires.Nearest(W.Plane.P.X, W.Plane.P.Z) == null) W.Fires.Start(new Vector2(W.Plane.P.X, W.Plane.P.Z)); });
			L.Add(new(it.Name, it.Sub, it.Model, it.Specs, it.Desc, !own ? null : kind == Plane.Heli ? Near("On a field near here (an airstrip has a helipad)") : kind == Plane.CL415 ? "Near here; a forest fire is waiting" : "On the water or a field near here", own ? Go : null, own ? null : it));
		}
		return L;
	}

	/// V, or D-pad right: cards two abreast; one: only that vehicle, larger, with all there is to say
	public void ShowVehicles(string one = null)
	{
		var W = main.World; if (W?.Store == null) return; var all = Rides(); var ride = one == null ? null : all.FirstOrDefault(r => r.Name == one);
		void Act(Container to, Ride r, bool small)
		{
			double cash = W.Money.Cash, price = r.Buy?.Price ?? 0; bool can = r.Buy == null || W.Money.Has(price); Button b;
			if (r.Buy != null) b = Btn(can ? $"Buy for € {Money.F(price)}" : $"€ {Money.F(price - cash)} short", () => { if (W.Store.Buy(r.Buy.Id)) ShowVehicles(one); }, primary: can, small: small, wrap: !small);
			else b = Btn("Take it", () => r.Take(), primary: r.Take != null, small: small, wrap: !small);
			if (!can || r.Buy == null && r.Take == null) Off(b); b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; to.AddChild(b);
		}
		if (ride != null)
		{
			var d = Sheet(ride.Name, onClose: () => ShowVehicles()); d.AddChild(Text(ride.Sub, 14, true)); d.AddChild(Preview(ride.Model, 320, 180)); foreach (var sp in ride.Specs) d.AddChild(Text("• " + sp, 13));
			d.AddChild(Text(ride.Desc, 13)); if (ride.Where != null) d.AddChild(Text(ride.Where, 13)); if (ride.Buy != null) d.AddChild(Text($"€ {Money.F(ride.Buy.Price)} · you have € {Money.F(W.Money.Cash)}", 13, true)); Act(d, ride, false); if (ride.Buy == null && ride.Model == "art:submarine") d.AddChild(Btn(W.Shop?.Ready > 0 ? $"Finds and workshop ({W.Shop.Ready} to fit)" : "Finds and workshop", () => ShowRack(W.Shop.Ready > 0 ? "shop" : null), wrap: true)); return;
		}
		var page = Sheet("Vehicles", wide: 960); var g = new GridContainer { Columns = Wide ? 2 : 1 }; g.AddThemeConstantOverride("h_separation", (int)(10 * S)); g.AddThemeConstantOverride("v_separation", (int)(8 * S)); page.AddChild(g);
		foreach (var r in all)
		{
			var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(10, 0) }; card.AddThemeStyleboxOverride("panel", Box(r.Buy == null ? new Color(1, 1, 1, 0.62f) : new Color(0.9f, 0.87f, 0.79f, 0.75f), 12, 8, 6)); g.AddChild(card);
			var h = new HBoxContainer(); card.AddChild(h); var pic = Preview(r.Model, 128, 100); pic.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; h.AddChild(pic);
			var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", (int)(3 * S)); h.AddChild(v);
			v.AddChild(Text(r.Name, 15, true)); v.AddChild(Text(r.Sub, 12)); v.AddChild(Text(r.Where ?? $"€ {Money.F(r.Buy.Price)} · {r.Specs[0]}", 12)); v.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
			var row = new HBoxContainer(); v.AddChild(row); Act(row, r, true); var more = Btn("More", () => ShowVehicles(r.Name), small: true, wrap: false); row.AddChild(more);
		}
	}
}
