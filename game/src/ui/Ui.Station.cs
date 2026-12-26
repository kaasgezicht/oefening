using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Stations answer a click (plan step I2): what lies under the mouse or the pad's crosshair lights up with its name, a click opens the
// station's sheet: who and what waits, what it takes, the trains that call and when, what it earned, a new train at the platform, its name.
public partial class Ui
{
	// ---- what lies under a point of the screen
	Vector2 Px(Camera3D cam, Vector3 w) => cam.IsPositionBehind(w - Origin.Shift) ? new Vector2(1e9f, 1e9f) : cam.UnprojectPosition(w - Origin.Shift);

	/// the station under a screen point: its building, platforms or name board; near: also within a finger's width of them (far away they are only a few pixels)
	public Station PickStation(Vector2 at, bool near = true)
	{
		var N = main.World?.Net; var cam = GetViewport().GetCamera3D(); if (N == null || cam == null) return null;
		if (main.World.StationsView.NameAt(at, cam, S) is { } named && !(named.Depot && ordersTr != null)) return main.World.Trains.Home(named);
		var o = cam.ProjectRayOrigin(at) + Origin.Shift; var dir = cam.ProjectRayNormal(at); Station best = null; float bd = 1e9f;
		foreach (var st in ordersTr != null ? N.Stations : N.Stands)
		{
			if (N.StationFrame(st) is not { } fr) continue; var inv = fr.AffineInverse(); var lo = inv * o; var ld = inv.Basis * dir; float hl = TrackNet.PlatformHalf(st);
			void Box(Vector3 a, Vector3 b)   // where the ray through the pointer enters it
			{
				float t0 = 0, t1 = 6000; for (int i = 0; i < 3; i++) { if (MathF.Abs(ld[i]) < 1e-6f) { if (lo[i] < a[i] || lo[i] > b[i]) return; continue; } float p = (a[i] - lo[i]) / ld[i], q = (b[i] - lo[i]) / ld[i]; t0 = Math.Max(t0, Math.Min(p, q)); t1 = Math.Min(t1, Math.Max(p, q)); }
				if (t0 <= t1 && t0 < bd) { bd = t0; best = st; }
			}
			if (st.Depot) { Box(new Vector3(-8, 0, -2.6f), new Vector3(8, 8, 11)); Box(new Vector3(10, 0, 5), new Vector3(13.2f, 6, 8)); continue; } if (st.TwinOf == 0) Box(new Vector3(-16, 0, 4), new Vector3(st.Town ? 24 : 13, st.Town ? 13 : 9, 14)); Box(new Vector3(-hl, 0, 1.4f), new Vector3(hl, 1.6f, 6)); if (st.Town) Box(new Vector3(-hl, 0, -7), new Vector3(hl, 4, -1.4f));
		}
		if (best == null && near)
		{
			float r = 24 * S;
			foreach (var st in ordersTr != null ? N.Stations : N.Stands)
			{
				if (N.StationFrame(st) is not { } fr) continue; float hl = TrackNet.PlatformHalf(st); var a = Px(cam, fr * new Vector3(-hl, 1, 4)); var b = Px(cam, fr * new Vector3(hl, 1, 4)); if (a.X > 1e8f || b.X > 1e8f) continue;
				float d = Geometry2D.GetClosestPointToSegment(at, a, b).DistanceTo(at); if (st.TwinOf == 0) d = Math.Min(d, Px(cam, fr * new Vector3(0, 4, 9)).DistanceTo(at)); if (d < r) { r = d; best = st; }
			}
		}
		return best == null ? null : main.World.Trains.Home(best);
	}

	/// the train or station a click here would take. A train is easily hit from further off, but not when the pointer is on the station itself
	public object PickRail(Vector2 at) => PickTrain(at, 16) ?? (object)PickStation(at, false) ?? PickTrain(at) ?? null;

	// ---- the light under the pointer
	PanelContainer hoverTip; Label hoverText; object lit; double hoverT; Vector2 pointer = new(-1, -1); public object Lit => lit; public string LitText => hoverTip?.Visible == true ? hoverText.Text : null;
	public override void _Input(InputEvent e) { if (e is InputEventMouseMotion m) pointer = m.Position; else if (e is InputEventScreenTouch) pointer = new Vector2(-1, -1); }

	/// the self-test and pictures: the pointer lies there; a button of the open sheet pressed by its words
	public void PointAt(Vector2 at) { held = at.X < 0 ? null : at; }
	Vector2? held;
	public bool PressSheet(string words) { var b = sheet?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(words) && !q.Disabled); b?.EmitSignal(BaseButton.SignalName.Pressed); return b != null; }

	void HoverTick(double delta)
	{
		var W = main.World; if (W?.Net == null || W.StationsView == null) return; var vp = GetViewport(); bool pad = Pad.Active; var at = pad ? vp.GetVisibleRect().Size / 2 : held ?? pointer;
		bool on = main.InGame && sheet == null && main.Builder?.Active != true && !InCab && !W.AtHelm && (pad || at.X >= 0 && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right) && (held != null || vp.GuiGetHoveredControl() == null));
		if (on && (hoverT -= delta) > 0) { TipPlace(at, pad); return; } hoverT = 0.08;
		var now = !on ? null : ordersTr != null ? PickStation(at) : PickRail(at) ?? PickStation(at); if (now is Train q && q == cardTrain) now = null;
		if (now != lit) { W.StationsView.Light(now as Station); W.TrainsView.Light(now as Train); lit = now; if (!pad) Input.SetDefaultCursorShape(now != null ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow); }
		if (hoverTip == null)
		{
			if (now == null) return; hoverTip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; hoverText = Val("", 14); hoverText.MouseFilter = Control.MouseFilterEnum.Ignore; hoverTip.AddChild(hoverText); hud.AddChild(hoverTip);
		}
		hoverTip.Visible = now != null; if (now == null) return;
		hoverText.Text = now is Station so && ordersTr != null ? $"{so.Name}\n{(pad ? "A" : "Click")}: stop {ordersTr.Orders.Count + 1}" : now is Station { Depot: true } dp ? $"{dp.Name}\nTrains are bought here" : now is Station st ? $"{st.Name}\n{WaitLine(st)}" : now is Train tr ? $"{tr.Name}\n{tr.Status}" : ""; hoverTip.ResetSize(); TipPlace(at, pad);
	}
	void TipPlace(Vector2 at, bool pad)
	{
		if (hoverTip?.Visible != true) return; var vp = GetViewport().GetVisibleRect().Size; var z = hoverTip.Size; var p = pad ? at + new Vector2(-z.X / 2, 26 * S) : at + new Vector2(18, 20) * S;
		if (p.X + z.X > vp.X - 6) p.X = at.X - z.X - 10 * S; if (p.Y + z.Y > vp.Y - 6) p.Y = at.Y - z.Y - 10 * S; hoverTip.Position = p.Round();
	}

	static string CargoName(string c) => Veh.CargoNames[Array.IndexOf(Veh.Cargos, c)];
	string WaitLine(Station st)
	{
		var (n, _, g) = main.World.Trains.WaitingAt(st); var L = new List<string>(); if (n >= 1) L.Add(Many((int)n, "passenger")); foreach (var (c, t) in g) if (t >= 1) L.Add($"{t:0} t of {CargoName(c).ToLower()}");
		return L.Count == 0 ? "Nobody waits here" : string.Join(", ", L) + (L.Count == 1 && n == 1 ? " waits" : " wait");
	}

	// ---- the station's sheet
	readonly List<Action> live = new();   // what keeps the open station sheet up to date
	Station sheetStation; public Station SheetStation => sheet != null ? sheetStation : null;

	/// a bar with words on it: how much of how much
	(Control c, Action<float, float, string> set) Bar(Color col)
	{
		var b = new ProgressBar { MinValue = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 24 * S), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
		b.AddThemeStyleboxOverride("background", Box(new Color(0, 0, 0, 0.10f), 8)); b.AddThemeStyleboxOverride("fill", Box(col, 8));
		var t = Val("", 13); t.SetAnchorsPreset(Control.LayoutPreset.FullRect); t.OffsetLeft = 9 * S; b.AddChild(t);
		return (b, (v, max, words) => { b.MaxValue = Math.Max(1, max); b.Value = v; t.Text = words; });
	}
	static readonly Color BarPeople = new(0.98f, 0.76f, 0.42f), BarGoods = new(0.70f, 0.83f, 0.55f);

	/// "14:35 (2 min)": the clock's time, and real minutes at normal speed
	string When(double sec)
	{
		if (sec <= 0) return "stands here now"; double m = (main.Clock.TimeOfDay * 60 + sec * main.Clock.TimeSpeed / 60) % 1440;
		return $"about {(int)(m / 60):00}:{(int)(m % 60):00}, {(sec < 45 ? "within a minute" : $"{Math.Round(sec / 60):0} min")}".Replace(", 0 min", ", 1 min");
	}
	string Comes(Train tr, Station st) => tr.Derailed != 0 ? "derailed" : !tr.Auto ? "you drive it yourself" : main.World.Trains.NextCall(tr, st) is { } s ? When(s) : "can't get here over this track";

	public void ShowStation(Station st)
	{
		if (st.Depot) { ShowDepot(st); return; }
		var W = main.World; var T = W.Trains; st = T.Home(st); void Again() => ShowStation(st); var pt = W.Net.StationFrame(st) is { } fr ? fr * new Vector3(0, 3, 5) : Vector3.Zero;
		var v = W.Villages?.Nearest(pt.X, pt.Z); var page = Sheet(st.Name, wide: 900); sheetStation = st; live.Clear(); var (a, b) = Cols(page);

		// left: what waits, what it takes, what it earned
		a.AddChild(Text("Waiting here", 15, true)); var (pc, pset) = Bar(BarPeople); a.AddChild(pc);
		live.Add(() => { var (n, cap, _) = T.WaitingAt(st); pset(n, cap, $"{Many((int)n, "passenger")} (room for {cap:0})"); });
		foreach (var (c, _) in T.WaitingAt(st).goods) { var cg = c; var (gc, gset) = Bar(BarGoods); a.AddChild(gc); float room = Trains.GoodsMax * T.Platforms(st).Count; live.Add(() => { float t = T.WaitingAt(st).goods.Find(q => q.cargo == cg).t; gset(t, room, $"{CargoName(cg)}: {t:0} t (room for {room:0})"); }); }
		var takes = T.Takes(st); a.AddChild(Text("Trains can bring " + string.Join(", ", new[] { "passengers" }.Concat(takes.Select(c => CargoName(c).ToLower()))), 13));
		if (v != null) { var r = Flow(a); r.AddChild(Val($"It serves the {Villages.Levels[v.Level].name.ToLower()}", 13)); r.AddChild(Btn(v.Name, () => ShowVillage(v), small: true, wrap: false)); }
		else a.AddChild(Text("No village within 420 m: hardly anyone comes here. A station near houses fills up five times as fast.", 13));
		a.AddChild(Text("Earned here", 15, true)); var e = Text("", 14); a.AddChild(e); live.Add(() => { var (x, y) = T.Earned(st); e.Text = $"Today € {Money.F(x)} · yesterday € {Money.F(y)}"; });
		{
			var r = Flow(a);
			r.AddChild(Btn("Show", () => { CloseSheet(); if (InCab) LeaveCab(); CloseCard(); main.Cam.Follow = null; main.Cam.Target = pt; main.Cam.Dist = 110; }, small: true, wrap: false));
			r.AddChild(Btn("Name", () => ShowName("Name of this station", st.Name, s => T.Rename(st, s), now => T.Idea(st, v, now), Again), small: true, wrap: false));
		}

		// right: the trains that call, a new one
		b.AddChild(Text("Trains that call here", 15, true)); var calls = T.List.Where(t => T.CallsAt(t, st)).OrderBy(t => T.NextCall(t, st) ?? 1e9).ToList();
		if (calls.Count == 0) b.AddChild(Text(T.List.Count == 0 ? "None yet: buy one below." : "None: every train has other stations in its orders.", 13));
		Paged(b, "calls", calls, 3, t =>
		{
			var r = new HBoxContainer(); b.AddChild(r); var c = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; c.AddThemeConstantOverride("separation", 0); r.AddChild(c);
			c.AddChild(Text($"{t.Name}: {Consist(t)}", 14)); var w = Text("", 13); c.AddChild(w); live.Add(() => w.Text = Comes(t, st));
			r.AddChild(Btn("Show", () => { CloseSheet(); SelectTrain(t); }, small: true, wrap: false)); r.AddChild(Btn("Orders", () => StartOrders(t), small: true, wrap: false));
		}, Again);
		if (DepotFor(pt) is { } depot) { b.AddChild(Text("A new train", 15, true)); b.AddChild(Text("Trains are bought at the depot now.", 13)); Flow(b).AddChild(Btn(depot.Name, () => ShowDepot(depot), small: true, wrap: false)); }
		else { b.AddChild(Text("A new train at this platform", 15, true)); NewTrain(b, Again, (n, cars) => { var tr = T.AddAt(st, n, cars, out var why, newLoco); if (tr == null) Toast(why); return tr; }, tight: true); }
		LiveTick();
	}
	public void RefreshLive() => LiveTick();
	void LiveTick() { if (sheet == null || !IsInstanceValid(sheet)) return; if (SheetStation is { } st && !main.World.Net.Stands.Contains(st)) { CloseSheet(); return; } foreach (var a in live) a(); }

	/// (tight: length and locomotive on one row, the station sheet is full) kind, length and the button to buy a train; add puts it on the line (null: it said why not)
	void NewTrain(VBoxContainer to, Action again, Func<int, IList<Veh>, Train> add, bool tight = false)
	{
		var k = Flow(to); if (newKind == "royal" && main.World.Shop?.Royal != true) newKind = "coach"; foreach (var (code, name) in new[] { ("coach", "Passengers"), ("royal", "Royal"), ("produce", "Produce"), ("mail", "Mail") }.Where(q => q.Item1 != "royal" || main.World.Shop?.Royal == true))
		{ var c = code; var bt = Btn(name, () => { newKind = c; again(); }, small: true, wrap: false); bt.ToggleMode = true; bt.ButtonPressed = newKind == c; k.AddChild(bt); }
		void Loco(Container row) => LocoChoice(to, newLoco, id => { newLoco = id; again(); }, again, row); if (!tight) Loco(null); var line = Flow(to); var g = Grp(line); g.AddChild(Btn("−", () => { newCoaches = Math.Max(0, newCoaches - 1); again(); }, small: true)); g.AddChild(Val(Many(newCoaches, newKind is "coach" or "royal" ? "coach" : "wagon").Replace("coachs", "coaches"))); g.AddChild(Btn("+", () => { newCoaches = Math.Min(8, newCoaches + 1); again(); }, small: true)); if (tight) Loco(line);
		to.AddChild(Btn($"+ New train here (€ {Money.F(Money.TrainPrice(newCoaches + 2))})", () =>
		{
			var tr = add(newCoaches, newKind == "coach" ? null : Enumerable.Range(0, newCoaches).Select(_ => newKind == "royal" ? Veh.RoyalCoach() : Veh.Wagon(newKind)).ToList()); if (tr == null) return;
			main.World.Money.Check(main.World.Net, main.World.Trains); CloseSheet(); SelectTrain(tr);
		}, primary: true, small: true));
	}

	// ---- a village's sheet
	static readonly Color BarGrow = new(0.98f, 0.70f, 0.55f);
	/// what it is, what it needs for the next size (bars), and what belongs to it: stations, farm, sawmill, harbour, airstrip, each a button away
	public void ShowVillage(Village v)
	{
		var W = main.World; var VL = W.Villages; var T = W.Trains; W.T.Land?.Ask(v.X, v.Z, 1400); void Again() => ShowVillage(v); var (a, b) = Cols(Sheet(v.Name, wide: 900));
		void Look(float x, float z, float dist) { CloseSheet(); if (InCab) LeaveCab(); CloseCard(); main.Cam.Follow = null; main.Cam.Target = new Vector3(x, W.T.LookH(x, z, true), z); main.Cam.Dist = dist; }
		HBoxContainer Row(string t, string under = null)
		{
			var r = new HBoxContainer(); b.AddChild(r); var c = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; c.AddThemeConstantOverride("separation", 0); r.AddChild(c); c.AddChild(Text(t, 14)); if (under != null) c.AddChild(Text(under, 13)); return r;
		}
		void B(HBoxContainer r, string t, Action go) => r.AddChild(Btn(t, go, small: true, wrap: false));

		var level = Text("", 16, true); a.AddChild(level); var (gc, gset) = Bar(BarGrow); a.AddChild(gc); var (hc, hset) = Bar(BarGoods); a.AddChild(hc); var carried = Text("", 14); a.AddChild(carried);
		live.Add(() =>
		{
			int n = v.Houses.Count(h => !h.Gone && h.Done), sites = v.Houses.Count(h => !h.Gone && !h.Done), more = Math.Max(0, VL.WantHouses(v) - v.Houses.Count(h => !h.Gone && !h.Fixed)); level.Text = Villages.Levels[v.Level].name;
			if (v.Level + 1 < Villages.Levels.Length) { var nx = Villages.Levels[v.Level + 1]; gset(v.Gp - Villages.Levels[v.Level].need, nx.need - Villages.Levels[v.Level].need, $"Growth {v.Gp:0} of {nx.need:0} for a {nx.name.ToLower()}"); } else gset(1, 1, $"Growth {v.Gp:0}: as big as it gets");
			hset(n, n + sites + more, $"{Many(n, "house")}" + (sites > 0 ? $", {sites} being built" : "") + (more > 0 ? $", room for {more} more" : "")); carried.Text = $"{Many(v.Trans, "passenger").Replace("passenger", "person").Replace("persons", "people")} carried by train";
		});
		a.AddChild(Text("Every passenger who gets on or off here makes it grow by half a point.", 13));
		Flow(a).AddChild(Btn("Show", () => Look(v.X, v.Z, 180), small: true, wrap: false));

		// what belongs to it
		b.AddChild(Text("Here", 15, true)); var sts = W.Net.Stations.Where(s => s.TwinOf == 0 && W.Net.StationFrame(s) is { } f && VL.Nearest(f.Origin.X, f.Origin.Z) == v).ToList();
		if (sts.Count == 0) b.AddChild(Text("No station yet: build one within 420 m, and people come to the trains.", 14));
		Paged(b, "vstations", sts, 2, s => { var r = Row(s.Name, WaitLine(s)); var w = (Label)r.GetChild(0).GetChild(1); live.Add(() => w.Text = WaitLine(s)); B(r, "Station", () => ShowStation(s)); }, Again);
		if (W.Farms is { } FA) foreach (var (kind, name, has, need) in new[] { ("farm", "Farm", "Produce at stations near it, grain at the one by its tower", Farms.FarmTrans), ("sawmill", "Sawmill", "Timber for the station beside it", Farms.SawTrans) })
			{
				var why = FA.Offer(v, kind); var site = kind == "farm" ? FA.FarmOf(v) : FA.SawmillOf(v);
				if (why == null) B(Row(name, has), "Show", () => Look(site.X, site.Z, 140));
				else if (why == "") B(Row(name, has), "Build for € 1", () => { var err = FA.Build(v, kind); Toast(err ?? (kind == "farm" ? $"{v.Name} farms now: build a station by the grain tower" : $"{v.Name} has a sawmill: build a station beside it")); Again(); });
				else if (v.Trans < need && !(kind == "farm" && v.Level < 1)) { var (c, set) = Bar(BarPeople); b.AddChild(c); live.Add(() => set(v.Trans, need, $"{name}: {v.Trans} of {need} people carried")); }
				else b.AddChild(Text($"{name}: {why}", 13));
			}
		MuseumRow(v, Row, Again);
		if (HarbourOf(v) is Coast.Harbour hb)
		{
			var F = W.Fishing; var r = Row($"Fishing harbour: {Many(hb.Boats.Count, "boat")}, {hb.Boats.Count(q => F?.Of(q)?.St == "moor")} in"); B(r, "Show", () => Look(hb.X, hb.Z, 160)); B(r, "Take a boat out", () => TakeBoat(hb));
			if (W.Store.Has("sub")) { var J = W.Contracts; B(Row("Contracts for your submarine", J.M != null ? $"You have one: {Contracts.Title(J.M)}" : $"{J.Offers(hb).Count} on offer here"), "Contracts", () => ShowJobs(hb)); }
			if (Settings.D.Tides && W.Coast.On) b.AddChild(Text(Coast.TideText(main.Clock.TimeOfDay), 14)); if (F != null && WishText(F.MarketOf(hb)) is { } wt) b.AddChild(Text(wt, 13));
		}
		if (W.Air is { } AI)
		{
			if (AI.List.Find(q => q.V == v) is { } mine) B(Row($"Airstrip {mine.N}", "Fly cargo to the other strips"), "Vehicles", () => ShowVehicles());
			else if (v.Level >= 1) B(Row("Airstrip", "For cargo flights to other villages"), "Build for € 60.000", () => { var err = AI.Build(v); Toast(err ?? $"Airstrip built at {v.Name}"); Again(); });
			else b.AddChild(Text("Airstrip: once it is a village", 13));
		}
		LiveTick();
	}

	// ---- names (stations, trains)
	/// a small sheet with a name to type; "Another idea" makes one up (no keyboard needed)
	void ShowName(string title, string now, Func<string, bool> set, Func<string, string> idea, Action back)
	{
		var b = Sheet(title, true, back, wide: 440); void Done(string s) { if (Trains.CleanName(s) == "") { Toast("A name needs at least one letter"); return; } set(s); back(); }
		var ed = new LineEdit { Text = now, MaxLength = Trains.NameMax, CustomMinimumSize = new Vector2(0, 46 * S), SelectAllOnFocus = true }; b.AddChild(ed); ed.TextSubmitted += Done;
		var r = Flow(b); r.AddChild(Btn("OK", () => Done(ed.Text), primary: true, small: true, wrap: false)); if (idea != null) r.AddChild(Btn("Another idea", () => ed.Text = idea(ed.Text), small: true, wrap: false));
		if (!Pad.Active) ed.CallDeferred(Control.MethodName.GrabFocus);
	}
}
