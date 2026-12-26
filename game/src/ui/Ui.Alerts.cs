using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// "What needs me" in the interface (plan step I3; world/Alerts.cs finds the cases): a small pill "⚠ 2" beside the money, only when there
// is something. A click on it, N or the pad's D-pad ◀ goes to the first case and says what is wrong, with the button that helps; again:
// the next one. "Not again" puts a case away for good; Company → Messages lists them all and brings back what was put away.
public partial class Ui
{
	public static readonly Color DotRun = new(0.27f, 0.66f, 0.3f), DotWait = new(0.95f, 0.62f, 0.12f), DotBad = new(0.84f, 0.22f, 0.16f);
	Button alertPill; Control alertNote; string alertKey; AudioStreamWav tick; public int AlertTicks; bool alertHooked;
	public Control AlertNote => alertNote != null && IsInstanceValid(alertNote) && !alertNote.IsQueuedForDeletion() ? alertNote : null;
	public Button AlertPill => alertPill; public string AlertAt => AlertNote != null ? alertKey : null;
	Alerts Al => main.World?.Alerts;

	void MakePill(Container row)
	{
		alertPill = Btn("⚠", () => NeedNext(), small: true, wrap: false); alertPill.AddThemeStyleboxOverride("normal", Box(new Color(1f, 0.85f, 0.5f, 0.92f), 20, 12)); alertPill.Visible = false; alertPill.TooltipText = "What needs you " + Keymap.Tag("map.need");
		row.AddChild(alertPill); alertNote = null; alertKey = null;
	}

	/// twice a second: the pill counts, the note goes when its case is solved
	void AlertsTick()
	{
		if (Al is not { } A || alertPill == null) return;
		if (!ReferenceEquals(alertsOf, A)) { alertsOf = A; A.New += _ => { AlertTicks++; if (main.InGame) main.World?.TrainsView?.Sfx?.PlayUi(tick ??= Sfx.Tick(), -16); }; }
		var L = A.List; alertPill.Visible = L.Count > 0; string s = $"⚠ {L.Count}"; if (alertPill.Text != s) alertPill.Text = s;
		if (AlertNote != null && !L.Any(i => i.Key == alertKey)) CloseNote();
	}
	Alerts alertsOf;

	/// goes to the first thing that needs you; pressed again: the next
	public bool NeedNext()
	{
		if (Al is not { } A) return false; A.Step(0); AlertsTick(); var L = A.List;
		if (L.Count == 0) { CloseNote(); Toast("Nothing needs you now"); return true; }
		int at = AlertNote != null ? L.FindIndex(i => i.Key == alertKey) : -1; GoTo(L[(at + 1) % L.Count]); return true;
	}

	bool Steering => main.World?.AtHelm == true;
	/// the camera goes there (not while you steer something), and a note says what is wrong
	public void GoTo(Alerts.Item i)
	{
		CloseSheet(); var W = main.World;
		if (!Steering)
		{
			if (i.T != null) SelectTrain(i.T);
			else if (i.St != null && W.Net.StationFrame(i.St) is { } f) LookAt(f.Origin.X, f.Origin.Z, 150);
			else if (i.S != null) { var p = TrackGeo.Point(i.S, i.S.L / 2); LookAt(p.x, p.z, 160); }
			else if (i.At is { } a) LookAt(a.X, a.Y, 180);
		}
		ShowNote(i);
	}

	void CloseNote() { if (AlertNote != null) alertNote.QueueFree(); alertNote = null; alertKey = null; }
	void ShowNote(Alerts.Item i)
	{
		CloseNote(); var A = Al; var L = A.List; int at = L.FindIndex(q => q.Key == i.Key); alertKey = i.Key; float w = Math.Min(340 * S, GetViewport().GetVisibleRect().Size.X - 20 * S); var safe = SafeInsets();
		bool beside = guideCard != null && IsInstanceValid(guideCard) && guideCard.Visible;
		var p = new PanelContainer { CustomMinimumSize = new Vector2(w, 0), OffsetLeft = (beside ? 350 : 10) * S + safe.Position.X, OffsetTop = (beside ? 126 : goalPill?.Visible == true ? 160 : 114) * S + safe.Position.Y }; p.AddThemeStyleboxOverride("panel", Box(new Color(0.99f, 0.93f, 0.78f, 0.96f), 12, 12, 10)); alertNote = p; hud.AddChild(p);
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(6 * S)); p.AddChild(v);
		v.AddChild(Text(L.Count > 1 ? $"This needs you · {at + 1} of {L.Count}" : "This needs you", 14, true)); var t = Text(i.Text, 13); t.CustomMinimumSize = new Vector2(w - 26 * S, 0); v.AddChild(t);
		var r = Flow(v); void B(string s, Action a, bool first = false, string key = null) { var b = Btn(s, a, small: true, wrap: false); SlimButton(b, first, key); b.FocusMode = Control.FocusModeEnum.None; r.AddChild(b); }
		if (Help(i) is var (name, act)) B(name, () => { act(); A.Step(0); AlertsTick(); }, true);
		if (L.Count > 1) B("Next", () => NeedNext(), false, Keymap.Tag("map.need"));
		B("Not again", () => PutAway(i)); B("✕", CloseNote);
	}
	public void PutAway(Alerts.Item i) { Al.Muted.Add(i.Key); CloseNote(); AlertsTick(); Toast("Put away. Company, Messages brings it back"); }

	/// the button that helps with this case
	(string name, Action act)? Help(Alerts.Item i)
	{
		var T = main.World.Trains;
		switch (i.Kind)
		{
			case "derailed": return ("Rerail", () => { T.Rerail(i.T); if (cardTrain == i.T) ShowCard(i.T); });
			case "stands": case "noway": return ("Orders", () => StartOrders(i.T));
			case "crowded": return ("Station", () => ShowStation(i.St));
			case "worn": return ($"Repair (€ {Money.F(T.WornCost())})", () => { int n = T.RepairAll(); Toast($"{n} pieces of track repaired"); });
			case "money": return ("Money", ShowMoney);
			default: return null;
		}
	}

	/// the top of Company → Messages: everything that needs you, for mouse, keys and pad
	void NeedsRows(VBoxContainer page)
	{
		if (Al is not { } A) return; A.Step(0); var L = A.List; if (L.Count == 0 && A.Away == 0) return;
		page.AddChild(Text(L.Count > 0 ? "What needs you" : "Nothing needs you now", 15, true));
		Paged(page, "needs", L, 3, i =>
		{
			var r = new HBoxContainer(); page.AddChild(r); var t = Text(i.Text, 13); t.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; t.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; r.AddChild(t);
			void B(string s, Action a, bool first) { var b = Btn(s, a, small: true, wrap: false); SlimButton(b, first, null); r.AddChild(b); }
			B("Go there", () => GoTo(i), true); B("Not again", () => { PutAway(i); ShowMessages(); }, false);
		}, ShowMessages);
		if (A.Away > 0) { var r = Flow(page); var b = Btn($"Show again what I put away ({A.Away})", () => { A.Muted.Clear(); ShowMessages(); }, small: true, wrap: false); SlimButton(b, false, null); r.AddChild(b); }
		page.AddChild(new HSeparator());
	}

	// ---- the list of trains

	bool byMoney;
	static string Load(Train t)
	{
		var s = new List<string>(); if (t.Seats > 0) s.Add($"{t.OnBoard} of {t.Seats} seats"); if (t.Goods) s.Add($"{t.Veh.Where(v => v.Kind == "wagon").Sum(v => v.Load):0} t"); return s.Count == 0 ? "empty" : string.Join(", ", s);
	}
	/// problems first; then by name (numbers in order: Train 2 before Train 10) or by today's money
	public List<Train> TrainOrder()
	{
		static string Key(string n) => System.Text.RegularExpressions.Regex.Replace(n ?? "", @"\d+", m => m.Value.PadLeft(6, '0'));
		var q = main.World.Trains.List.OrderBy(t => Al.State(t) == 2 ? 0 : 1); return (byMoney ? q.ThenByDescending(t => t.Today) : q).ThenBy(t => Key(t.Name), StringComparer.OrdinalIgnoreCase).ToList();
	}
	/// one train, one line: how it goes, its name, what it carries and where to (or what is wrong), today's money. A press: its card
	void TrainRow(VBoxContainer to, Train t)
	{
		var T = main.World.Trains; var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", (int)(6 * S)); to.AddChild(line);
		var b = Btn("", () => { CloseSheet(); SelectTrain(t); }, small: true); b.CustomMinimumSize = new Vector2(0, 34 * S); b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; b.SetMeta("trainrow", t.Id); line.AddChild(b);
		var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; h.SetAnchorsPreset(Control.LayoutPreset.FullRect); h.OffsetLeft = 10 * S; h.OffsetRight = -10 * S; b.AddChild(h);
		var dot = new Panel { CustomMinimumSize = new Vector2(12, 12) * S, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; h.AddChild(dot);
		Label C(float share, bool right = false) { var l = Val("", 13); l.MouseFilter = Control.MouseFilterEnum.Ignore; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.CustomMinimumSize = new Vector2(10, 0); l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; l.SizeFlagsStretchRatio = share; if (right) l.HorizontalAlignment = HorizontalAlignment.Right; h.AddChild(l); return l; }
		if (t.Line is { } ln) { var tag = Val($"{ln.No}", 12); tag.MouseFilter = Control.MouseFilterEnum.Ignore; tag.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; tag.AddThemeStyleboxOverride("normal", Box(ln.Color, 8, 6, 0)); tag.AddThemeColorOverride("font_color", Colors.White); h.AddChild(tag); }
		var name = C(3); name.Text = t.Name; var load = C(2.4f); var dest = C(3.2f); var pay = C(1.7f, true); int was = -1;
		if (t.Derailed != 0) { var f = Btn("Rerail", () => { T.Rerail(t); Al.Step(0); ShowTrains(); }, small: true, wrap: false); SlimButton(f, true, null); line.AddChild(f); }
		live.Add(() =>
		{
			int st = Al.State(t); if (st != was) { was = st; dot.AddThemeStyleboxOverride("panel", Box(st == 0 ? DotRun : st == 1 ? DotWait : DotBad, 6, 0, 0)); }
			string bad = st == 2 ? Al.Of(t)?.Text ?? "Beside the rails" : null; if (bad != null && bad.StartsWith(t.Name + " ")) bad = bad[(t.Name.Length + 1)..].Replace("has stood still for", "stands");
			load.Text = bad ?? Load(t); load.SizeFlagsStretchRatio = bad != null ? 5.6f : 2.4f; dest.Visible = bad == null; b.TooltipText = bad ?? "";
			dest.Text = !t.Auto ? "you drive it" : t.WaitFor != null ? "waits for a free track" : T.Dest(t) is { } d ? "→ " + d.Name : "no station yet"; pay.Text = $"€ {Money.F(t.Today)}";
		});
	}
}
