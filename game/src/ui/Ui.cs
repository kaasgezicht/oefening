using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The screen layer. In the game: a top bar (menu, clock, speed, frames per second), the performance line (setting), toasts.
// Sheets (one at a time, over a dimmed screen): new game and load here, menus, company and vehicles in Ui.Frame, settings in Ui.Settings. Sizes follow the
// screen's density (S) and the text size setting.
public partial class Ui : CanvasLayer
{
	readonly Main main;
	Control root, hud, sheet;
	Label fps, clock, toast, perf, loading;
	readonly List<Button> speedBtns = new();
	Button speedOne; bool fitHooked; Action fitBar;
	double toastT, perfT;
	public Action UpdateButton;
	public float S;

	public Ui(Main m) { main = m; }

	public override void _Ready() => Rebuild();

	/// builds everything again (after the text size changed)
	public void Rebuild()
	{
		MapClosed(); root?.QueueFree(); sheet = null; sheetBack = null; sheetTabs = null; tabGo = null; tabButton = null; helpTab = null; guideHost = null; speedBtns.Clear(); loading = null; buildBar = null; buildSig = null;
		tape = null; sonarScr = null; boatCard = null; planeCard = null; guideCard = null; guideSig = null; hoverTip = null; sheetStation = null; live.Clear();   // (they went with it, and come back by themselves)
		float dens = OS.HasFeature("mobile") ? DisplayServer.ScreenGetDpi() / 160f : DisplayServer.ScreenGetScale();
		var forced = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--uiscale="));   // screenshots: a phone's density
		if (forced != null) dens = float.Parse(forced[10..], System.Globalization.CultureInfo.InvariantCulture);
		// Some phones report a dpi far from the truth, and a large text size made everything too big for a portrait screen (the bar ran
		// off the side, labels wrapped letter by letter). So the scale is checked against the screen itself: a phone is about 410 dp
		// across; whatever the dpi or text size, the short side of the screen stays at least 340 dp wide.
		var vsz = GetViewport().GetVisibleRect().Size; float shortSide = Math.Min(vsz.X, vsz.Y);
		if (forced == null && OS.HasFeature("mobile") && (dens > shortSide / 300f || dens < shortSide / 600f)) dens = shortSide / 410f;
		// the Steam Deck (7", 1280×800, ~216 ppi; SteamOS sets SteamDeck=1): a little larger than a desktop, for thumbs and the small screen
		if (forced == null && OS.GetName() == "Linux" && (OS.GetEnvironment("SteamDeck") == "1" || (shortSide <= 820 && Math.Max(vsz.X, vsz.Y) <= 1290))) dens = 1.25f;
		float want = Math.Max(1f, dens) * Math.Clamp(Settings.D.TextSize, 0.7f, 1.8f);
		S = Math.Max(1f, Math.Min(want, shortSide / 340f));
		Log.Info($"ui scale {S:0.00} (dpi {DisplayServer.ScreenGetDpi()}, density {dens:0.00}, text size {Settings.D.TextSize:0.00}, screen {vsz.X:0}×{vsz.Y:0})");
		root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MakeTheme() }; root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(root);

		// the in-game bar
		hud = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = main.InGame }; hud.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(hud);
		var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; col.SetAnchorsPreset(Control.LayoutPreset.TopWide);
		var safe = SafeInsets();
		col.OffsetLeft = 10 * S + safe.Position.X; col.OffsetTop = 8 * S + safe.Position.Y; col.OffsetRight = -10 * S - safe.Size.X; hud.AddChild(col);
		var bar = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; bar.AddThemeConstantOverride("separation", (int)(6 * S)); col.AddChild(bar);
		bar.AddChild(Btn("Menu", () => ShowGameMenu(), wrap: false));
		BuildButton = Btn("Build", () => { if (main.Builder.Active) main.CloseBuild(); else main.OpenBuild(); }, wrap: false); bar.AddChild(BuildButton);
		bar.AddChild(Btn("Trains", ShowTrains, wrap: false)); var vehBtn = Btn("Vehicles", () => ShowVehicles(), wrap: false); bar.AddChild(vehBtn); var mapBtn = Btn("Map", () => ShowMap(), wrap: false); bar.AddChild(mapBtn); bar.AddChild(new Control { CustomMinimumSize = new Vector2(8 * S, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
		clock = Lbl("", 15); clock.AutowrapMode = TextServer.AutowrapMode.Off; clock.VerticalAlignment = VerticalAlignment.Center; clock.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		clock.AddThemeStyleboxOverride("normal", Box(new Color(0.08f, 0.1f, 0.09f, 0.5f), 14, 10, 6)); bar.AddChild(clock);   // a pill behind the clock: readable over sky and snow
		foreach (int sp in GameClock.Speeds)
		{
			int s = sp; var b = Btn(s == 0 ? "II" : s + "×", () => { main.Clock.Speed = s; RefreshSpeed(); }, small: true);
			b.ToggleMode = true; speedBtns.Add(b); bar.AddChild(b);
		}
		// narrow screens (portrait): one speed button instead of five; it steps through the speeds (pause → 1× → 2× → 4× → 8× → pause)
		speedOne = Btn("", () => { int i = Array.IndexOf(GameClock.Speeds, main.Clock.Speed); main.Clock.Speed = GameClock.Speeds[(i + 1) % GameClock.Speeds.Length]; RefreshSpeed(); }, small: true);
		speedOne.CustomMinimumSize = new Vector2(56 * S, speedOne.CustomMinimumSize.Y); bar.AddChild(speedOne);
		void Fit() { bool narrow = GetViewport().GetVisibleRect().Size.X / S < 640; foreach (var b in speedBtns) b.Visible = !narrow; speedOne.Visible = narrow; vehBtn.Visible = mapBtn.Visible = !narrow; }
		Fit(); fitBar = Fit; if (!fitHooked) { fitHooked = true; GetViewport().SizeChanged += () => { if (IsInstanceValid(speedOne)) fitBar(); }; }   // (the bar of now: Rebuild makes a new one)
		fps = Lbl("", 12); fps.AutowrapMode = TextServer.AutowrapMode.Off; fps.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; fps.HorizontalAlignment = HorizontalAlignment.Right; fps.ClipText = true; fps.CustomMinimumSize = new Vector2(1, 0); fps.VerticalAlignment = VerticalAlignment.Center; bar.AddChild(fps);
		var pr = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; col.AddChild(pr);
		perf = Lbl("", 11); perf.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; perf.AutowrapMode = TextServer.AutowrapMode.Off; perf.ClipText = true; perf.CustomMinimumSize = new Vector2(1, 0); pr.AddChild(perf);
		var copy = Btn("Copy", () => { DisplayServer.ClipboardSet(main.PerfReport()); Toast("Measurements copied"); }, small: true); pr.AddChild(copy);
		pr.Visible = Settings.D.ShowPerf; perf.SetMeta("row", pr);
		// the money pill: cash (and the loan); a click opens the company
		var mr = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; col.AddChild(mr);
		moneyPill = Btn("€", () => ShowCompany("overview"), small: true, wrap: false); moneyPill.AddThemeStyleboxOverride("normal", Box(new Color(0.98f, 0.96f, 0.9f, 0.85f), 20, 12)); mr.AddChild(moneyPill); MakePill(mr); MakeGoalPill(col);
		card = null; cardTrain = null;
		RefreshSpeed();

		toast = Lbl("", 14); toast.SetAnchorsPreset(Control.LayoutPreset.CenterTop); toast.HorizontalAlignment = HorizontalAlignment.Center;   // at the top: sheets and cards open from the bottom
		toast.OffsetTop = 74 * S; toast.OffsetBottom = 120 * S; toast.OffsetLeft = -Math.Min(280 * S, GetViewport().GetVisibleRect().Size.X / 2 - 150 * S); toast.OffsetRight = -toast.OffsetLeft; toast.Visible = false;   // clear of the money pill on the left
		toast.AddThemeStyleboxOverride("normal", Box(new Color(0.08f, 0.1f, 0.09f, 0.88f), 12));
		root.AddChild(toast);
	}

	/// the parts of the screen under the camera hole, rounded corners and gesture bar, in viewport units: Position = left/top, Size = right/bottom
	public Rect2 SafeInsets()
	{
		if (!OS.HasFeature("mobile")) return new Rect2();
		var scr = DisplayServer.WindowGetSize(); var safe = DisplayServer.GetDisplaySafeArea(); var vp = GetViewport().GetVisibleRect().Size;
		if (scr.X <= 0 || scr.Y <= 0 || safe.Size.X <= 0) return new Rect2();
		float kx = vp.X / scr.X, ky = vp.Y / scr.Y;
		return new Rect2(Math.Max(0, safe.Position.X) * kx, Math.Max(0, safe.Position.Y) * ky, Math.Max(0, scr.X - safe.End.X) * kx, Math.Max(0, scr.Y - safe.End.Y) * ky);
	}

	// ---- building blocks

	Theme MakeTheme()
	{
		var t = new Theme { DefaultFontSize = (int)(16 * S) };
		var normal = Box(new Color(0.98f, 0.96f, 0.9f, 0.96f), 10); var hover = Box(new Color(1f, 0.98f, 0.93f, 1f), 10);
		var pressed = Box(new Color(0.99f, 0.82f, 0.45f, 1f), 10);
		// what the D-pad or Tab stands on (a mouse click leaves no focus behind: Pad._Input)
		var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(0.72f, 0.33f, 0.05f), BorderWidthBottom = (int)(3 * S), BorderWidthTop = (int)(3 * S), BorderWidthLeft = (int)(3 * S), BorderWidthRight = (int)(3 * S), CornerRadiusBottomLeft = (int)(10 * S), CornerRadiusBottomRight = (int)(10 * S), CornerRadiusTopLeft = (int)(10 * S), CornerRadiusTopRight = (int)(10 * S) };
		t.SetStylebox("focus", "HSlider", ring); t.SetStylebox("focus", "LineEdit", ring);
		foreach (var type in new[] { "Button", "OptionButton", "CheckButton" })
		{
			t.SetStylebox("normal", type, normal); t.SetStylebox("hover", type, hover); t.SetStylebox("pressed", type, pressed);
			t.SetStylebox("hover_pressed", type, pressed); t.SetStylebox("focus", type, ring); t.SetStylebox("disabled", type, Box(new Color(0.8f, 0.8f, 0.78f, 0.8f), 10));
			foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" }) t.SetColor(c, type, new Color(0.16f, 0.14f, 0.12f));
			t.SetColor("font_disabled_color", type, new Color(0.38f, 0.36f, 0.33f));   // (still to be read: "€ 250.000 short")
		}
		t.SetStylebox("panel", "PanelContainer", Box(new Color(0.96f, 0.94f, 0.88f, 0.98f), 18, 18));
		t.SetColor("font_color", "Label", new Color(0.16f, 0.14f, 0.12f));
		t.SetStylebox("normal", "LineEdit", Box(new Color(1, 1, 1, 1), 8)); t.SetColor("font_color", "LineEdit", new Color(0.16f, 0.14f, 0.12f));
		t.SetConstant("separation", "VBoxContainer", (int)(8 * S)); t.SetConstant("separation", "HBoxContainer", (int)(8 * S));
		t.SetStylebox("slider", "HSlider", Box(new Color(0.8f, 0.76f, 0.68f), 4, 0, 4));
		t.SetStylebox("grabber_area", "HSlider", Box(new Color(0.95f, 0.66f, 0.25f), 4, 0, 4)); t.SetStylebox("grabber_area_highlight", "HSlider", Box(new Color(0.95f, 0.66f, 0.25f), 4, 0, 4));
		var g = Grabber(); t.SetIcon("grabber", "HSlider", g); t.SetIcon("grabber_highlight", "HSlider", g);
		return t;
	}

	ImageTexture Grabber()
	{
		int n = (int)(26 * S); var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
		for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
			{
				float d = new Vector2(i + 0.5f - n / 2f, j + 0.5f - n / 2f).Length() / (n / 2f);
				img.SetPixel(i, j, d < 0.78f ? new Color(1, 1, 1) : d < 0.98f ? new Color(0.85f, 0.5f, 0.15f) : new Color(0, 0, 0, 0));
			}
		return ImageTexture.CreateFromImage(img);
	}

	StyleBoxFlat Box(Color c, float r, float pad = 12, float padV = -1)
	{
		if (padV < 0) padV = pad * 0.6f;
		return new StyleBoxFlat { BgColor = c, CornerRadiusBottomLeft = (int)(r * S), CornerRadiusBottomRight = (int)(r * S), CornerRadiusTopLeft = (int)(r * S), CornerRadiusTopRight = (int)(r * S),
			ContentMarginLeft = pad * S, ContentMarginRight = pad * S, ContentMarginTop = padV * S, ContentMarginBottom = padV * S };
	}

	/// a label in white with an outline (over the 3D view); dark=true: plain dark text (in sheets)
	public Label Lbl(string t, float size, bool dark = false)
	{
		var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
		l.AddThemeFontSizeOverride("font_size", (int)(size * S));
		if (!dark)
		{
			l.AddThemeColorOverride("font_color", Colors.White); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.6f));
			l.AddThemeConstantOverride("outline_size", (int)(4 * S));
		}
		return l;
	}

	/// a short value next to buttons ("20 m"): never wraps
	Label Val(string t, float size = 13) { var l = Text(t, size); l.AutowrapMode = TextServer.AutowrapMode.Off; l.VerticalAlignment = VerticalAlignment.Center; return l; }

	Label Text(string t, float size = 14, bool bold = false)
	{
		var l = Lbl(t, size, true); if (bold) l.AddThemeColorOverride("font_color", new Color(0.05f, 0.05f, 0.04f));
		return l;
	}

	Button Btn(string t, Action a, bool primary = false, bool small = false, bool wrap = true)
	{
		var b = new Button { Text = t, CustomMinimumSize = new Vector2(small ? 48 * S : 0, 48 * S), FocusMode = Control.FocusModeEnum.All };
		if (primary) { var bx = Box(new Color(0.95f, 0.66f, 0.25f), 10); b.AddThemeStyleboxOverride("normal", bx); b.AddThemeStyleboxOverride("hover", bx); }
		if (small) b.AddThemeFontSizeOverride("font_size", (int)(14 * S));
		// long labels wrap: a button never asks for more width than the sheet has (an unwrapped label made the whole sheet wider than a portrait screen)
		else if (wrap) b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		b.Pressed += a; return b;
	}

	/// a slider with its name and value above it
	Control Slider(string name, float min, float max, float step, float value, Func<float, string> show, Action<float> set)
	{
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(2 * S));
		var l = Text($"{name}: {show(value)}", 13); v.AddChild(l);
		var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(0, 34 * S), FocusMode = Control.FocusModeEnum.All };
		s.ValueChanged += x => { l.Text = $"{name}: {show((float)x)}"; set((float)x); };
		v.AddChild(s); return v;
	}

	Control Check(string name, bool value, Action<bool> set)
	{
		var c = new CheckButton { Text = name, ButtonPressed = value, CustomMinimumSize = new Vector2(0, 44 * S), FocusMode = Control.FocusModeEnum.All, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		c.Toggled += x => set(x); return c;
	}

	Control Choice(string name, string[] labels, int index, Action<int> set, string about = null)
	{
		var h = new HBoxContainer(); var l = Text(name, 13); l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		if (about == null) h.AddChild(l); else { var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 0); h.AddChild(v); v.AddChild(l); v.AddChild(Text(about, 11)); }   // (what it costs, under the name)
		var o = new OptionButton { CustomMinimumSize = new Vector2(150 * S, 44 * S), FocusMode = Control.FocusModeEnum.All };
		foreach (var s in labels) o.AddItem(s);
		o.Selected = index; o.ItemSelected += i => set((int)i); h.AddChild(o); return h;
	}

	/// opens a sheet: a dimmed screen with a panel in the middle (scrolls when long); fill adds its content
	VBoxContainer Sheet(string title, bool closable = true, Action onClose = null, float wide = 560, (string id, string title)[] tabs = null, string tab = null, Action<string> go = null)
	{
		KeepFocus(title); CloseSheet(); sheetTitle = title; sheetTabs = tabs; sheetTab = tab; tabGo = go;
		sheet = new Control(); sheet.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(sheet);
		var dim = new ColorRect { Color = new Color(0, 0, 0, main.InGame ? 0.35f : 0.15f) }; dim.SetAnchorsPreset(Control.LayoutPreset.FullRect); sheet.AddChild(dim);
		var vp = GetViewport().GetVisibleRect().Size;
		float w = Math.Min(wide * S, vp.X - 24 * S), h = vp.Y - 40 * S;
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(w, 0) };
		panel.SetAnchorsPreset(tabs == null ? Control.LayoutPreset.Center : Control.LayoutPreset.CenterTop); panel.GrowHorizontal = Control.GrowDirection.Both; panel.GrowVertical = tabs == null ? Control.GrowDirection.Both : Control.GrowDirection.End;
		if (tabs != null) panel.OffsetTop = 20 * S;   // (with tabs the head stays where it is, however tall the page)
		// the first steps stay in sight: the sheet opens beside their card where both fit
		if (guideCard != null && wide * S <= vp.X - 362 * S) { panel.OffsetLeft = panel.OffsetRight = 175 * S; guideCard.Reparent(root, false); guideHost = root; }
		sheet.AddChild(panel);
		var outer = new VBoxContainer(); panel.AddChild(outer);
		var head = new HBoxContainer(); outer.AddChild(head);
		var t = Text(title, 22, true); t.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; t.AutowrapMode = TextServer.AutowrapMode.Off; head.AddChild(t); float chrome = 90 * S;
		if (tabs != null)
		{
			bool one = vp.X > 700 * S; Container row = one ? new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill } : new HFlowContainer(); foreach (var k in new[] { "separation", "h_separation", "v_separation" }) row.AddThemeConstantOverride(k, (int)(4 * S));
			if (one) { t.SizeFlagsHorizontal = Control.SizeFlags.Fill; row.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; head.AddThemeConstantOverride("separation", (int)(18 * S)); head.AddChild(row); } else { outer.AddChild(row); chrome += 92 * S; }
			AddTabs(row);
		}
		sheetBack = closable ? () => { CloseSheet(); onClose?.Invoke(); } : null;
		if (closable)
		{
			var x = Btn("Close", sheetBack, small: true); head.AddChild(x);
			if (tabs != null && tabButton?.GetParent()?.GetChildren().OfType<Button>().LastOrDefault() is { } lt) { lt.FocusNeighborRight = lt.GetPathTo(x); x.FocusNeighborLeft = x.GetPathTo(lt); }
		}
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, CustomMinimumSize = new Vector2(w - 36 * S, 0) };
		outer.AddChild(scroll); sheetScroll = scroll;
		var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; scroll.AddChild(body);
		// the scroll area is as tall as its content, up to the screen
		body.Resized += () => { scroll.CustomMinimumSize = new Vector2(scroll.CustomMinimumSize.X, Math.Min(body.Size.Y, h - chrome)); };
		// something in the sheet that cannot wrap makes it wider than the screen: say what, so screenshots and the log show it
		void Fit()
		{
			if (!IsInstanceValid(panel)) return; var v = GetViewport().GetVisibleRect().Size; float w2 = Math.Min(wide * S, v.X - 24 * S); h = v.Y - 40 * S;
			panel.CustomMinimumSize = new Vector2(w2, 0); panel.Size = new Vector2(w2, panel.Size.Y); scroll.CustomMinimumSize = new Vector2(w2 - 36 * S, Math.Min(body.Size.Y, h - chrome));
		}
		var vpn = GetViewport(); Action onSize = Fit; vpn.SizeChanged += onSize; panel.TreeExiting += () => vpn.SizeChanged -= onSize;
		panel.Resized += () => { float vx = GetViewport().GetVisibleRect().Size.X; if (panel.Size.X > vx + 1) { SheetOverflow++; Log.Warn($"sheet \"{title}\" is {panel.Size.X:0} px wide on a {vx:0} px screen"); } };
		return body;
	}

	public int SheetOverflow;   // sheets that came out wider than the screen (self-test, screenshots)
	public void CloseSheet() { MapClosed(); sheet?.QueueFree(); sheet = null; sheetStation = null; live.Clear(); sheetBack = null; helpTab = null; sheetTabs = null; sheetTab = null; tabGo = null; tabButton = null; if (guideCard != null && IsInstanceValid(guideCard) && guideHost != hud) { guideCard.Reparent(hud, false); } guideHost = hud; GetViewport()?.GuiReleaseFocus(); }
	Control guideHost;
	Action sheetBack;

	/// Android's back gesture: close the open sheet, else leave building, else open the game menu. False: nothing to go back from.
	public bool Back()
	{
		if (sheet != null) { if (sheetBack == null) return true; sheetBack(); return true; }
		if (InCab) { LeaveCab(); if (cardTrain != null) ShowCard(cardTrain); return true; }
		if (card != null) { DismissCard(); return true; }
		if (main.Builder != null && main.Builder.Active) { main.CloseBuild(); return true; }
		if (main.InGame) { ShowGameMenu(); return true; }
		return false;
	}
	public bool SheetOpen => sheet != null;
	public Control SheetNode => sheet; public Control SheetBody => sheet != null && IsInstanceValid(sheetScroll) ? sheetScroll : null;

	// ---- sheets

	/// the log of this run (newest at the bottom) with buttons to copy it, or the previous run's, or keep it in Downloads
	public void ShowLog(Action back)
	{
		var b = Sheet("Debug log", onClose: back);
		var row = new HFlowContainer(); b.AddChild(row);
		row.AddChild(Btn("Copy this run", () => { DisplayServer.ClipboardSet(Header() + Log.Text()); Toast("Log copied: paste it into the chat"); }, small: true));
		row.AddChild(Btn("Copy previous run", () => { DisplayServer.ClipboardSet(Log.Previous()); Toast("Previous run's log copied"); }, small: true));
		row.AddChild(Btn("Save to Downloads", () =>
		{
			var n = Log.ToDownloads($"trein-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt", Header() + Log.Text() + "\n\n--- previous run ---\n" + Log.Previous());
			Toast(n != null ? "Saved in Downloads as " + n : "Downloads was refused: use Copy instead");
		}, small: true));
		var t = Lbl(LastLines(Log.Text(), 120), 10, true); t.AutowrapMode = TextServer.AutowrapMode.Arbitrary; b.AddChild(t);
	}

	string Header() => main.PerfReport() + "\n\n";
	static string LastLines(string s, int n) { var l = s.Split('\n'); return string.Join("\n", l.Skip(Math.Max(0, l.Length - n))); }

	/// shown at start when the last run ended without closing (a crash): its log, and a way to carry on more gently
	public void ShowCrashNotice(Action go)
	{
		var b = Sheet("Trein stopped", closable: false);
		b.AddChild(Text("The game stopped unexpectedly last time. Its log tells what it was doing: copy it and paste it into the chat.", 14));
		b.AddChild(Btn("Copy that run's log", () => { DisplayServer.ClipboardSet(Log.Previous()); Toast("Log copied: paste it into the chat"); }, primary: true));
		b.AddChild(Btn("Save it to Downloads", () =>
		{
			var n = Log.ToDownloads($"trein-crash-{DateTime.Now:yyyyMMdd-HHmmss}.txt", Log.Previous());
			Toast(n != null ? "Saved in Downloads as " + n : "Downloads was refused: use Copy instead");
		}));
		b.AddChild(Btn("Continue with low quality", () => { Settings.Preset("low"); Settings.Save(); main.ApplySettings(); CloseSheet(); go(); }));
		b.AddChild(Btn("Continue", () => { CloseSheet(); go(); }));
		var t = Lbl(LastLines(Log.Previous(), 40), 10, true); t.AutowrapMode = TextServer.AutowrapMode.Arbitrary; b.AddChild(t);
	}

	static string SaveLine(SaveData d)
	{
		DateTime.TryParse(d.Saved, out var t);
		return $"{(string.IsNullOrEmpty(d.Name) ? "Game" : d.Name)}, day {d.Day + 1}, {t:d MMM HH:mm}";
	}

	public void ShowLoad(Action back)
	{
		var b = Sheet("Load game", onClose: back);
		var list = Saves.List();
		if (list.Count == 0) b.AddChild(Text("No saved games yet.", 14));
		Paged(b, "saves", list, 7, q =>
		{
			var (slot, d) = q; var row = new HBoxContainer(); b.AddChild(row);
			var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; row.AddChild(info);
			info.AddChild(Text(SaveLine(d), 14, true));
			info.AddChild(Text($"{d.World.worldSize / 1024:0} km world, seed {d.World.seed}, {d.Segs.Sum(s => s.L) / 1000:0.0} km of track", 12));
			row.AddChild(Btn("Load", () => main.LoadGame(slot), small: true));
			Button del = null; bool sure = false;
			del = Btn("Delete", () =>
			{
				if (!sure) { sure = true; del.Text = "Sure?"; return; }
				Saves.Delete(slot); ShowLoad(back);
			}, small: true);
			row.AddChild(del);
		}, () => ShowLoad(back), "Newer", "Older");
	}

	// the new-game screen: presets, seed, size, island size, a picture of the land, and every world setting in folding sections
	WorldParams np; string npPreset; TextureRect preview; Label previewNote; bool previewBusy, previewDirty; double previewWait = -1;

	public void ShowNewGame()
	{
		npPreset ??= WorldParams.Presets[0].name;
		if (np == null) { np = new WorldParams(); WorldParams.Presets[0].set(np); np.seed = (int)(GD.Randi() % 99999) + 1; }
		var b = Sheet("New game", onClose: ShowMainMenu);
		b.AddChild(Text("Kind of world", 15, true));
		var group = new ButtonGroup();
		foreach (var (name, about, set) in WorldParams.Presets)
		{
			var pb = new Button { Text = $"{name}\n{about}", ToggleMode = true, ButtonGroup = group, ButtonPressed = name == npPreset, Alignment = HorizontalAlignment.Left,
				AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, 56 * S), FocusMode = Control.FocusModeEnum.All };
			pb.AddThemeFontSizeOverride("font_size", (int)(13 * S));
			var n2 = name; var s2 = set;
			pb.Pressed += () => { int seed = np.seed; np = new WorldParams(); s2(np); np.seed = seed; npPreset = n2; ShowNewGame(); };
			b.AddChild(pb);
		}
		preview = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(0, Math.Min(300 * S, 520 * S)) };
		b.AddChild(preview); previewNote = Text("", 12); b.AddChild(previewNote);
		var seedRow = new HBoxContainer(); b.AddChild(seedRow);
		var sl0 = Text("Seed", 13); sl0.AutowrapMode = TextServer.AutowrapMode.Off; sl0.VerticalAlignment = VerticalAlignment.Center; seedRow.AddChild(sl0);
		var seed = new LineEdit { Text = np.seed.ToString(), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 44 * S), VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number };
		seed.TextChanged += t => { if (int.TryParse(t, out var v) && v > 0) { np.seed = v; AskPreview(); } };
		seedRow.AddChild(seed);
		seedRow.AddChild(Btn("Random", () => { np.seed = (int)(GD.Randi() % 99999) + 1; seed.Text = np.seed.ToString(); AskPreview(); }, small: true));
		int[] sizes = { 4096, 8192, 12288, 16384, 32768, 65536, 131072 }; string[] sl = { "4 × 4 km", "8 × 8 km", "12 × 12 km", "16 × 16 km", "32 × 32 km", "64 × 64 km", "128 × 128 km (about a minute to make)" };
		b.AddChild(Choice("World size", sl, Math.Max(0, Array.IndexOf(sizes, (int)np.worldSize)), i => { np.worldSize = sizes[i]; AskPreview(); }));
		b.AddChild(Slider("Island size (share of land)", 0.15f, 0.97f, 0.01f, np.landShare, v => $"{v * 100:0} %", v => { np.landShare = v; AskPreview(); }));
		foreach (var cat in WorldMeta.Cats)
		{
			var box = new VBoxContainer { Visible = false };
			var head = Btn($"More: {cat} ▾", () => { }, small: true); head.Pressed += () => box.Visible = !box.Visible;
			b.AddChild(head); b.AddChild(box);
			foreach (var m in WorldMeta.All.Where(m => m.cat == cat))
			{
				var f = typeof(WorldParams).GetField(m.field); if (f == null) continue;
				if (f.FieldType == typeof(bool)) box.AddChild(Check(m.label, (bool)f.GetValue(np), x => { f.SetValue(np, x); AskPreview(); }));
				else
				{
					float v = Convert.ToSingle(f.GetValue(np));
					box.AddChild(Slider(m.label, m.min, m.max, m.step, v, x => (m.step >= 1 ? $"{x:0}" : m.step >= 0.1f ? $"{x:0.0}" : m.step >= 0.01f ? $"{x:0.00}" : $"{x:0.000}") + m.unit,
						x => { f.SetValue(np, f.FieldType == typeof(int) ? (object)(int)MathF.Round(x) : x); AskPreview(); }));
				}
			}
		}
		b.AddChild(Btn("Start", () => main.NewGame(np.Clone(), npPreset), primary: true));
		AskPreview(0);
	}

	void AskPreview(double wait = 0.35) { previewWait = wait; }

	void MakePreview()
	{
		if (previewBusy) { previewDirty = true; return; }
		previewBusy = true; previewDirty = false; var p = np.Clone(); var t0 = Time.GetTicksMsec();
		if (previewNote != null) previewNote.Text = "Drawing the land…";
		Jobs.Run(() => WorldGen.Preview(p, 160), img =>
		{
			previewBusy = false;
			if (preview != null && IsInstanceValid(preview)) { preview.Texture = ImageTexture.CreateFromImage(img); previewNote.Text = $"Seed {p.seed}, {p.worldSize / 1024:0} km across (heights only: rivers and lakes come with the full world)"; }
			if (previewDirty) MakePreview();
		});
	}

	// ---- in-game bits

	public void ShowHud(bool on) { hud.Visible = on; if (guideCard != null && IsInstanceValid(guideCard)) guideCard.Visible = on; }

	public void RefreshSpeed()
	{
		for (int i = 0; i < speedBtns.Count; i++) speedBtns[i].SetPressedNoSignal(GameClock.Speeds[i] == main.Clock.Speed);
		if (speedOne != null) speedOne.Text = main.Clock.Speed == 0 ? "II" : main.Clock.Speed + "×";
	}

	public void Loading(float f, string label)
	{
		if (loading == null)
		{
			loading = Lbl("", 18); loading.SetAnchorsPreset(Control.LayoutPreset.Center); loading.HorizontalAlignment = HorizontalAlignment.Center;
			loading.OffsetLeft = -300 * S; loading.OffsetRight = 300 * S; root.AddChild(loading);
		}
		loading.Visible = label != null;
		if (label != null) loading.Text = $"{label}…  {f * 100:0}%";
	}

	public void Toast(string s) { toast.Text = s; toast.Visible = !string.IsNullOrWhiteSpace(s); toastT = 5; if (!string.IsNullOrWhiteSpace(s)) { Messages.Add((main.Clock?.Text ?? "", s)); if (Messages.Count > 80) Messages.RemoveAt(0); } }   // an empty text clears it

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Ui");
		if (toastT > 0 && (toastT -= delta) <= 0) toast.Visible = false;
		if (previewWait >= 0 && (previewWait -= delta) < 0) MakePreview();
		if (!hud.Visible) return;
		clock.Text = speedOne.Visible ? main.Clock.Text[(main.Clock.Text.IndexOf('·') + 2)..] : main.Clock.Text;   // narrow: the time only
		fps.Text = Settings.D.ShowFps ? $"{Engine.GetFramesPerSecond():0} fps" : "";
		TrainsTick(delta); HoverTick(delta);
		BoatTick(delta);
		PlaneTick(delta); GuideTick(delta); GoalsTick(delta); CompassTick(); ToastPlace();
		if (Settings.D.ShowPerf && (perfT -= delta) < 0) { perfT = 0.5; perf.Text = main.PerfLine(); }
		if (speedBtns.Count > 0 && speedBtns.FindIndex(x => x.ButtonPressed) != Array.IndexOf(GameClock.Speeds, main.Clock.Speed)) RefreshSpeed();
	}
}

// the world settings offered in the new-game screen (the web version's tabs), by section
public static class WorldMeta
{
	public static readonly string[] Cats = { "Land", "Erosion", "Water", "Trees" };
	public static readonly (string field, string label, float min, float max, float step, string unit, string cat)[] All =
	{
		("maxHeight", "Mountain height", 80, 1200, 10, " m", "Land"),
		("bigMtnHeight", "Big mountain height", 200, 3000, 50, " m", "Land"),
		("bigMtnBase", "Big mountain base width", 400, 6000, 50, " m", "Land"),
		("bigMtnLong", "Big mountain shape (round peak → long ridge)", 0, 1, 0.01f, "", "Land"),
		("featureScale", "Feature size", 250, 3000, 10, " m", "Land"),
		("octaves", "Detail layers", 3, 9, 1, "", "Land"),
		("roughness", "Roughness", 0.3f, 0.65f, 0.01f, "", "Land"),
		("lacunarity", "Detail spacing", 1.7f, 2.4f, 0.01f, "", "Land"),
		("warp", "Domain warp", 0, 1.5f, 0.01f, "", "Land"),
		("reliefMix", "Low hills vs mountains", 0, 1, 0.01f, "", "Land"),
		("plainsMix", "Flat plains (share of the land)", 0, 0.8f, 0.01f, "", "Land"),
		("reliefScale", "Size of the regions", 0.1f, 1, 0.01f, "", "Land"),
		("hillHeight", "Low hills: height", 0.05f, 1, 0.01f, "", "Land"),
		("shoreFlat", "Flat shores", 0, 2, 0.05f, "", "Land"),
		("bays", "Bays", 0, 2, 0.1f, "", "Land"),
		("mountains", "Mountain amount", 0, 1, 0.01f, "", "Land"),
		("ridgeSharp", "Ridge sharpness", 0.6f, 3, 0.05f, "", "Land"),
		("valleyFlat", "Valley flatness", 1, 3, 0.05f, "", "Land"),
		("strata", "Rock ledges", 0, 1, 0.01f, "", "Land"),
		("strataStep", "Ledge height", 4, 60, 1, " m", "Land"),
		("edgeMountains", "Edge mountains", 0, 1, 0.01f, "", "Land"),
		("tilt", "Regional tilt", 0, 1.5f, 0.01f, "", "Land"),
		("erosionOn", "Erosion", 0, 1, 1, "", "Erosion"),
		("dropletsPerCell", "Raindrops per cell", 0, 3, 0.05f, "", "Erosion"),
		("erodeRate", "Erosion speed", 0, 1, 0.01f, "", "Erosion"),
		("depositRate", "Deposition speed", 0, 1, 0.01f, "", "Erosion"),
		("capacity", "Sediment capacity", 1, 12, 0.1f, "", "Erosion"),
		("evaporation", "Evaporation", 0.002f, 0.06f, 0.001f, "", "Erosion"),
		("inertia", "Droplet inertia", 0, 0.4f, 0.01f, "", "Erosion"),
		("gravity", "Gravity", 1, 12, 0.1f, "", "Erosion"),
		("erosionRadius", "Erosion brush", 1, 5, 1, " cells", "Erosion"),
		("maxLife", "Droplet lifetime", 10, 90, 1, " steps", "Erosion"),
		("thermalIter", "Rockfall passes", 0, 60, 1, "", "Erosion"),
		("talus", "Rockfall angle", 20, 55, 1, "°", "Erosion"),
		("lakeFill", "Lake fill", 0.1f, 1, 0.01f, "", "Water"),
		("maxLakeDepth", "Max lake depth", 2, 60, 1, " m", "Water"),
		("minLakeArea", "Min lake area", 200, 30000, 100, " m²", "Water"),
		("minLakeDepth", "Min lake depth", 0.2f, 6, 0.1f, " m", "Water"),
		("riverThreshold", "River catchment", 0.02f, 1.5f, 0.01f, " km²", "Water"),
		("riverWidth", "River width", 0.4f, 3, 0.05f, "×", "Water"),
		("riverDepth", "River depth", 0.3f, 4, 0.1f, " m", "Water"),
		("streams", "Mountain streams", 0, 3, 0.05f, "", "Water"),
		("fallSlope", "Waterfall steepness", 0.2f, 2, 0.05f, "", "Water"),
		("oceanSwell", "Ocean swell height", 0, 20, 0.5f, " m", "Water"),
		("forestCover", "Forest cover", 0, 1, 0.01f, "", "Trees"),
		("forestScale", "Forest patch size", 100, 1500, 10, " m", "Trees"),
		("treeDensity", "Tree density", 0.1f, 1.4f, 0.01f, "", "Trees"),
		("coniferShare", "Conifers vs broadleaf", 0, 1, 0.01f, "", "Trees"),
		("treeLine", "Tree line", 0.3f, 1.1f, 0.01f, "× height", "Trees"),
		("treeMaxSlope", "Max slope for trees", 15, 55, 1, "°", "Trees"),
		("treeSize", "Tree size", 0.4f, 2, 0.01f, "", "Trees"),
		("bushes", "Bushes", 0, 2, 0.05f, "", "Trees"),
		("rocks", "Boulders", 0, 2, 0.05f, "", "Trees"),
		("snowLine", "Snow line", 0.3f, 1.2f, 0.01f, "× height", "Trees"),
	};
}
