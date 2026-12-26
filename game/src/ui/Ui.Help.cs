using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Help (F1 or ?, the menus, Start on the Deck): a page per situation with every key, or every pad button while a controller is used,
// straight from Keymap. It opens on the page of what you are doing. And the first steps: a small card in a new game (never in a saved
// one from before it) that says what to do next, sees by itself what is done, and can be put away; one hint at the first boat and aircraft.
public partial class Ui
{
	string helpTab; Action helpBack; public string HelpTab => helpTab; public bool HelpOpen => helpTab != null && sheet != null; ScrollContainer sheetScroll;

	string HereNow() => OrdersOn ? "orders" : MapNow != null ? "chart" : main.World?.Plane?.On == true ? main.World.Plane.K == Plane.Heli ? "heli" : "plane" : TheSub?.On == true ? "sub" : main.World?.Fishing?.Drv != null ? "boat" : main.Builder?.Active == true ? "build" : main.Cam.Under ? "dive" : ordersTr != null ? "orders" : cardTrain != null ? "train" : "map";
	public void ToggleHelp()
	{
		if (HelpOpen) { sheetBack?.Invoke(); return; }
		if (!main.InGame && sheet == null) return;   // still loading
		ShowHelp(null, main.InGame ? null : ShowMainMenu);
	}
	public void ShowHelp(string tab = null, Action back = null)
	{
		helpBack = back; tab ??= HereNow(); bool pad = Pad.Active;
		var b = Sheet(pad ? "Help: buttons" : "Help: keys", onClose: () => { helpTab = null; back?.Invoke(); }, wide: 960, tabs: Keymap.Situations, tab: tab, go: t => ShowHelp(t, helpBack)); helpTab = tab; b.AddThemeConstantOverride("separation", (int)(3 * S));
		// two columns where they fit: first what belongs to this page, then what it shares, then the headings (each kept together)
		var rows = Keymap.All.Where(r => r.Sit.Contains(tab) && (pad ? r.Pads != "" : r.Keys != "" || r.Mouse != null)).OrderBy(r => r.Head != null ? 2 : r.Sit[0] == tab ? 0 : 1).ToList();
		bool two = GetViewport().GetVisibleRect().Size.X > 800 * S && rows.Count > 8; var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", (int)(18 * S)); b.AddChild(cols); VBoxContainer c = null; int left = 0;
		void Column(int n) { c = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; c.AddThemeConstantOverride("separation", (int)(4 * S)); cols.AddChild(c); left = n; }
		int size = rows.Count + rows.Select(r => r.Head).Where(h => h != null).Distinct().Count(); Column(two ? (size + 1) / 2 : 999); string head = null;
		foreach (var r in rows)
		{
			if (left <= 0 && (r.Head == null || r.Head != head)) Column(999);
			if (r.Head != head) { head = r.Head; c.AddChild(Text(head, 13, true)); left--; }
			var row = new HBoxContainer { Name = "Row" }; row.AddThemeConstantOverride("separation", (int)(8 * S)); c.AddChild(row); left--;
			var keys = new HFlowContainer { CustomMinimumSize = new Vector2(150 * S, 0), Alignment = FlowContainer.AlignmentMode.End }; keys.AddThemeConstantOverride("h_separation", (int)(3 * S)); keys.AddThemeConstantOverride("v_separation", (int)(3 * S)); row.AddChild(keys);
			foreach (var (t, key) in (pad ? r.PadParts : r.KeyParts).Select(q => (q, true)).Concat(pad || r.Mouse == null ? Array.Empty<(string, bool)>() : new[] { (r.Mouse, false) }))
			{
				var l = Text(t, 12, key); l.AutowrapMode = TextServer.AutowrapMode.Off; l.HorizontalAlignment = HorizontalAlignment.Center; if (key) l.CustomMinimumSize = new Vector2(24 * S, 0);
				l.AddThemeStyleboxOverride("normal", Box(key ? new Color(1f, 0.99f, 0.96f) : new Color(1, 1, 1, 0), 5, key ? 6 : 3, 1)); keys.AddChild(l);
			}
			var w = Text(pad && r.What.IndexOf(" (Shift") is > 0 and var cut ? r.What[..cut] : r.What, 13);   // Shift: keys only
			 w.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; w.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; row.AddChild(w);
		}
		if (tab is "build" or "train") b.AddChild(Text($"The {(pad ? "buttons" : "keys")} of the map work here too.", 12));
		if (main.InGame && tab == "map") b.AddChild(Btn(main.Guide ? "Put the first steps away" : "Show the first steps", () => { bool on = !main.Guide; CloseSheet(); helpTab = null; if (on) main.Guide = true; else GuideSkip(); }, small: true));
	}
	/// a controller was picked up or put down: what is on the screen shows its buttons, or the keys
	public void InputChanged()
	{
		if (main.Builder?.Active == true) ShowBuild(main.Builder);
		if (HelpOpen) ShowHelp(helpTab, helpBack);
		if (planeCard != null) ShowPlaneCard(); if (card != null && cardTrain != null) ShowCard(cardTrain); guideSig = null;
	}
	/// the right stick scrolls a sheet
	public void ScrollSheet(float px) { if (sheet != null && sheetScroll != null && IsInstanceValid(sheetScroll)) sheetScroll.ScrollVertical += (int)MathF.Round(px); }

	// ---- the first steps

	PanelContainer guideCard; string guideSig; double guideT; Label guideText; (Village a, Village b)? guidePair; double hintT = -1; string hintFor;
	public int GuideStep { get; private set; } = -1; public Control GuideCard => guideCard; public string GuideText => guideText != null && IsInstanceValid(guideText) ? guideText.Text : "";
	public (Village a, Village b)? GuideVillages => guidePair; public void GuideSoon() { guideT = 0; guideSig = null; } public void HintSoon() { hintT = Math.Min(hintT, 0.001); }   // self-test
	void GuideSkip() { main.Guide = false; Settings.D.GuideSeen = true; Settings.Save(); }

	/// 0: no line between two villages yet, 1: no two stations on it, 2: no train on it, 3: no passengers brought yet, 4: all done
	int GuideAt()
	{
		var W = main.World; var N = W.Net; var V = W.Villages; if (V == null || V.List.Count < 2) return -1;
		if (W.Trains.List.Any(t => t.Earned > 0 && t.Seats > 0)) return 4;
		// lines that hang together
		var root = new Dictionary<int, int>(); int F(int a) { while (root.TryGetValue(a, out var r) && r != a) a = r; return a; }
		foreach (var s in N.Segs) if (!s.Pend) { int a = F(s.A), b = F(s.B); root[a] = b; root[b] = b; }
		var at = new Dictionary<int, HashSet<Village>>(); var stops = new Dictionary<int, HashSet<Village>>(); int best = 0;
		foreach (var s in N.Segs)
		{
			if (s.Pend) continue; int c = F(s.A); if (!at.TryGetValue(c, out var q)) at[c] = q = new();
			for (float d = 0; ; d += 60) { var p = TrackGeo.Point(s, Math.Min(d, s.L)); if (V.Nearest(p.x, p.z) is { } v) q.Add(v); if (d >= s.L) break; }
		}
		foreach (var st in N.Stations) { var s = N.SegById(st.Seg); if (s == null || s.Pend) continue; var p = TrackGeo.Point(s, st.T); if (V.Nearest(p.x, p.z) is { } v) { int c = F(s.A); if (!stops.TryGetValue(c, out var q)) stops[c] = q = new(); q.Add(v); } }
		foreach (var (c, q) in at) if (q.Count >= 2) best = Math.Max(best, 1);
		foreach (var (c, q) in stops) if (q.Count >= 2) { best = Math.Max(best, 2); if (W.Trains.List.Any(t => t.Seats > 0 && N.SegById(t.Head.Sid) is { } s && F(s.A) == c)) best = 3; }
		return best;
	}
	/// about what a line straight from one village to another costs, within the grade limit: over the ground, on bridges, through hills
	static double LineGuess(Village a, Village b)
	{
		var p = new Vector2(a.X, a.Z); var q = new Vector2(b.X, b.Z); var d = (q - p).Normalized(); p += d * (a.R + 30); q -= d * (b.R + 30); float L = (q - p).Dot(d), up = Math.Max(0.02f, Math.Min(RailSettings.MaxGrade, 0.04f)) * 0.9f; if (L < 220) return 1e9 - L;   // (too short for two stations and a train that runs)
		int n = (int)(L / 25) + 1; var g = new float[n + 1]; var w = new bool[n + 1]; for (int i = 0; i <= n; i++) { var c = p.Lerp(q, i / (float)n); g[i] = TrackGeo.Ground0(c.X, c.Y); var (ws, wp) = TrackGeo.Water0(c.X, c.Y); w[i] = wp > 0 && ws > g[i] - 1; if (w[i]) g[i] = ws + 4; }
		float step = L / n; double sum = 0; for (int i = 0; i <= n; i++) { float hi = -1e9f, lo = 1e9f; for (int k = 0; k <= n; k++) { float e = MathF.Abs(k - i) * step * up; hi = Math.Max(hi, g[k] - e); lo = Math.Min(lo, g[k] + e); } float off = (hi + lo) / 2 - g[i]; sum += step * (w[i] || off > 7 ? 950 : off < -11 ? 1500 : 110 + MathF.Abs(off) * 12); }
		return sum;
	}
	/// two villages to begin with, near where you look: the likely pairs are tried with the real route search on a worker, until one costs little enough to have stations and a train as well
	public const double FirstLine = 100000; bool pairLooking;
	void FindPair()
	{
		if (pairLooking) return; var W = main.World; var c = main.Cam.Target; var L = W.Villages.List; var all = new List<(Village a, Village b, double s)>(); var from = L.OrderBy(v => new Vector2(v.X - c.X, v.Z - c.Z).Length()).Take(24).ToList();
		foreach (var a in from) foreach (var b in L) { if (a == b || all.Any(q => q.a == b && q.b == a)) continue; float d = new Vector2(a.X - b.X, a.Z - b.Z).Length(); if (d < 9000 && (d < 4000 || all.Count < 3)) all.Add((a, b, LineGuess(a, b) + new Vector2(a.X - c.X, a.Z - c.Z).Length() * 6)); }
		if (all.Count == 0) return; var likely = all.OrderBy(q => q.s).Take(20).ToList(); pairLooking = true;
		Route.End E(Village v, Village to) { var p = new Vector2(v.X, v.Z); p += (new Vector2(to.X, to.Z) - p).Normalized() * (v.R + 45); return new() { X = p.X, Z = p.Y, Y = TrackGeo.Ground0(p.X, p.Y) + TrackGeo.FormationDrop }; }
		var near = new TrackNet.Near(); Jobs.Run(() =>
		{
			(Village, Village) best = (likely[0].a, likely[0].b); double price = 1e18; ulong t0 = Time.GetTicksMsec();
			foreach (var (a, b, _) in likely)
			{
				if (W != main.World || Time.GetTicksMsec() - t0 > 12000 && price < 1e12) break; Route.End ea = E(a, b), eb = E(b, a); var res = Route.Plan(ea, eb, Route.Prefer.Scenic, () => W != main.World, near); if (res == null) continue;
				var p = Planner.FromRoute(near, res, ea, eb, Route.Prefer.Scenic); double m = !p.Ok || p.Length < 170 ? 1e12 : p.Length < 250 ? 400000 : Money.PlanCost(p);   // (a very short one only when the others are too dear)
				 if (m < price) { price = m; best = (a, b); } if (price < FirstLine) break;
			}
			return best;
		}, r => { pairLooking = false; if (W != main.World) return; guidePair = r; guideSig = null; guideT = 0; });
	}

	/// the camera to the two villages, or to the line's stations and trains
	public bool GuideShow()
	{
		if (!main.Guide || guideCard == null || main.World?.Villages == null) return false; CloseSheet(); var C = main.Cam; C.Follow = null; Vector2 m; float w = 300;
		if (GuideStep >= 2 && main.World.Trains.List.FirstOrDefault(t => t.Seats > 0 && t.Pose.Length > 0) is { } tr) { SelectTrain(tr); return true; }
		if (guidePair is not { } p) return false; m = new Vector2(p.a.X + p.b.X, p.a.Z + p.b.Z) / 2; w = new Vector2(p.a.X - p.b.X, p.a.Z - p.b.Z).Length();
		C.Goal = null; C.Target = new Vector3(m.X, main.World.T.Surface(m.X, m.Y), m.Y); C.Dist = Math.Clamp(w * 1.15f, 300, 9000); C.Pitch = 1.0f; C.Yaw = MathF.Atan2(p.b.Z - p.a.Z, p.b.X - p.a.X) * -1; return true;
	}

	void GuideTick(double delta)
	{
		HintTick(delta);
		bool show = main.Guide && main.InGame && main.World?.Villages != null && !main.World.AtHelm && !InCab;
		if (!show) { if (guideCard != null) { guideCard.QueueFree(); guideCard = null; guideSig = null; } return; }
		if ((guideT -= delta) > 0 && guideSig != null) return; guideT = 0.7;
		if (main.World.Villages.List.Count < 2) return;   // a world without villages has nothing to begin with
		GuideStep = GuideAt(); if (GuideStep <= 1 && (guidePair is not { } gp || !main.World.Villages.List.Contains(gp.a) || !main.World.Villages.List.Contains(gp.b))) { guidePair = null; FindPair(); }
		bool building = main.Builder.Active; string sig = $"{GuideStep}{Pad.Active}{building}{guidePair?.a.Name}{guidePair?.b.Name}{S}"; if (sig == guideSig && guideCard != null) return; guideSig = sig;
		string T(string id) => Keymap.T(id); string take = Pad.Active ? "press A" : "click"; string tools(string n, int i) => Pad.Active ? $"the {n} tool ({T("build.tool")})" : $"{n} ({i})";
		string pair = guidePair is { } q ? $"{q.a.Name} and {q.b.Name} ({new Vector2(q.a.X - q.b.X, q.a.Z - q.b.Z).Length() / 1000:0.0} km)" : null;
		string open = building ? "Choose" : $"Open building ({T("map.build")}) and choose";
		string text = GuideStep switch
		{
			0 when pair == null => "Looking for two villages that are easy to join…",
			0 => $"Join {pair} with a line. {open} {tools("Route", 3)}, {take} beside one village, then beside the other. {T("build.ok")} builds it.",
			1 => $"Give each village a station. {open} {tools("Station", 4)}, {take} on the line close to the houses. {T("build.ok")} builds it.",
			2 => $"Buy a train: look at your line and open the trains ({T("map.trains")}). The first button puts one there.",
			3 => $"The train calls at both stations by itself. Wait for the first passengers to arrive; {T("map.speed")} makes time go faster.",
			_ => $"Your first passengers have arrived. Next: more villages, a second train with signals, or a goal (★ under the money). {(Pad.Active ? "Start" : "F1")}: help.",
		};
		string title = GuideStep >= 4 ? "Well done!" : $"First steps · {GuideStep + 1} of 4";
		guideCard?.QueueFree(); float w = Math.Min(330 * S, GetViewport().GetVisibleRect().Size.X - 20 * S);
		guideCard = new PanelContainer { CustomMinimumSize = new Vector2(w, 0), OffsetLeft = 10 * S + SafeInsets().Position.X, OffsetTop = 114 * S + SafeInsets().Position.Y }; guideCard.AddThemeStyleboxOverride("panel", Box(new Color(0.96f, 0.94f, 0.88f, 0.94f), 12, 10, 8)); (guideHost ?? hud).AddChild(guideCard);
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(4 * S)); guideCard.AddChild(v); v.AddChild(Text(title, 14, true)); guideText = Text(text, 13); guideText.CustomMinimumSize = new Vector2(w - 20 * S, 0); v.AddChild(guideText);
		var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", (int)(4 * S)); v.AddChild(r);
		if (GuideStep < 4) { var a = Btn("Show me", () => GuideShow(), small: true); SlimButton(a, true, Keymap.Tag("map.guide")); r.AddChild(a); }
		var c = Btn(GuideStep >= 4 ? "Close" : "Skip", GuideSkip, small: true); SlimButton(c, GuideStep >= 4, null); r.AddChild(c);
		foreach (var x in r.GetChildren().OfType<Button>()) x.FocusMode = Control.FocusModeEnum.None;   // Space stays the pause key
	}

	/// the first boat and the first aircraft ever (kept in the settings): how to steer it, once
	void HintTick(double delta)
	{
		string now = HereNow(); if (now is not ("boat" or "plane" or "heli" or "sub")) { hintFor = null; return; }
		if (now != hintFor) { hintFor = now; hintT = now == "boat" ? 7 : now == "sub" ? 8 : 1.5; }   // the boat: after "1/3 · Follow the compass"
		if (hintT < 0 || (hintT -= delta) >= 0) return; string k = "," + Settings.D.HintsSeen + ","; if (k.Contains("," + now + ",")) return;
		Settings.D.HintsSeen = (Settings.D.HintsSeen + "," + now).Trim(','); Settings.Save();
		string T(string id) => Keymap.T(id); string help = Pad.Active ? "Start, Help: all buttons" : "F1: all keys";
		Toast(now switch
		{
			"boat" => $"Steer with {T("boat.helm")}; {T("boat.engine")} is the engine, a step at a time. {help}",
			"sub" => $"{T("sub.engine")} is the engine, {T("sub.helm")} the helm, {(Pad.Active ? "RT LT" : "Shift, Ctrl")} up and down. Watch the battery; hold B to come up at once. {help}",
			"plane" => $"{T("fly.power")}: full power, then pull the nose up gently ({T("fly.pitch")}) at about 120 km/h. {T("fly.bank")} banks. {help}",
			_ => $"{T("fly.power")}: lift, slowly up. {T("fly.pitch")} and {T("fly.bank")} tilt it to fly that way, {T("fly.rudder")} turns. {help}",
		}); toastT = 12;
	}
}
