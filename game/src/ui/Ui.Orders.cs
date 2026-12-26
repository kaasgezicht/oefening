using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Orders (plan step RW7): the world stays in sight and a click on a station makes it the next stop. A small panel at the side holds the
// stops in order: earlier, later, take off, go there next, the other platform; there and back or round. The way over the track is drawn
// with the numbers (render/WayView.cs). What is seldom needed (timetable, speed, copying to another train) is one button further.
// The same with keys and pad (Keymap: "orders"), and on the map (M): the panel lies there too, and everything works the same.
public partial class Ui
{
	Train ordersTr; int oRow = -1; VBoxContainer oList; Label oHead; ScrollContainer oScroll; string oSig; double oT; Button oBack;
	public Train OrdersOf => ordersTr; public int OrdersRow => oRow; public Station Marked { get; private set; } public (List<Trains.Stretch> line, string[] bad) OrdersWay { get; private set; } = (new(), Array.Empty<string>());
	public string OrdersSay => ordersTr == null ? null : string.Join("|", card.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text).Concat(card.FindChildren("*", "Button", true, false).OfType<Button>().Select(b => b.Text)));
	public bool PressCard(string words) { var b = card?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(words) && !q.Disabled); b?.EmitSignal(BaseButton.SignalName.Pressed); return b != null; }

	Vector3 AtStop(Station s) => main.World.Net.StationFrame(s) is { } f ? f * new Vector3(0, 3, 4) : Vector3.Zero;
	List<Station> Homes => main.World.Net.Stations.Where(s => s.TwinOf == 0).ToList();

	/// the train's stops are chosen in the world. show: the camera takes in its stations (not after a look at another sheet)
	public void StartOrders(Train tr, bool show = true)
	{
		CloseSheet(); if (InCab) LeaveCab(); if (main.Cam.Under) main.Cam.ComeUp(); if (main.Builder?.Active == true) main.CloseBuild(); CloseCard(); ordersTr = tr; oRow = tr.Orders.Count - 1; oSig = null; Marked = null; MarkNear(tr.Orders.Count > 0 ? main.World.Net.Stations.Find(s => s.Id == tr.Orders[^1]) : null);
		if (show && tr.Pose.Length > 0)
		{
			// all its stations in the part of the screen that is free: left of the panel, under the buttons
			var C = main.Cam; C.Goal = null; C.Follow = null; C.Pitch = Math.Max(C.Pitch, 0.95f); var at = tr.Pose[0].Origin; var r = new Vector3(MathF.Cos(C.Yaw), 0, -MathF.Sin(C.Yaw)); var up = new Vector3(-MathF.Sin(C.Yaw), 0, -MathF.Cos(C.Yaw)); var pts = Homes.Where(s => tr.Orders.Contains(s.Id) || Reach(tr, s)).Select(AtStop).Where(p => p.DistanceTo(at) < 9000).OrderBy(p => p.DistanceTo(at)).Take(12).Append(at).Select(p => new Vector2(p.Dot(r), p.Dot(up))).ToList();
			float h = MathF.Tan(Mathf.DegToRad(C.Fov) / 2), sin = MathF.Sin(C.Pitch), cos = MathF.Cos(C.Pitch), D = 600; var vp = GetViewport().GetVisibleRect().Size; float asp = vp.X / vp.Y, fx0 = -0.86f, fx1 = 1 - 2 * 410 * S / vp.X, fy0 = -0.8f, fy1 = 1 - 2 * 180 * S / vp.Y; var c = new Vector2(pts.Average(p => p.X), pts.Average(p => p.Y));
			for (int i = 0; i < 30; i++)   // where they come on the screen (-1 to 1), then nearer or further and aside
			{
				var q = pts.Select(p => { var o = p - c; float dp = MathF.Max(D * 0.2f, D + o.Y * cos); return new Vector2(o.X / (dp * asp * h), o.Y * sin / (dp * h)); }).ToList(); float x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
				c += new Vector2(((x0 + x1) - (fx0 + fx1)) / 2 * D * asp * h, ((y0 + y1) - (fy0 + fy1)) / 2 * D * h / sin); D = Math.Clamp(D * Math.Clamp(Math.Max((x1 - x0) / (fx1 - fx0), (y1 - y0) / (fy1 - fy0)), 0.6f, 1.6f), 160, 9000);
			}
			C.Dist = D; var m = r * c.X + up * c.Y; C.Target = new Vector3(m.X, main.World.T.SampleH(m.X, m.Z), m.Z);
		}
		OrdersPanel();
	}
	bool Reach(Train tr, Station s) { var N = main.World.Net; if (N.SegById(tr.Head.Sid) is not { } g) return false; return main.World.Trains.Platforms(s).Any(p => { var D = N.DistMap(p); return D.ContainsKey(TrackNet.K(g, 1)) || D.ContainsKey(TrackNet.K(g, -1)); }); }
	/// done: back to the train's card
	void EndOrders() { var t = ordersTr; CloseCard(); if (t != null && main.World.Trains.List.Contains(t)) ShowCard(t); }

	/// the station that Enter or A adds: after one is added, the nearest that is not a stop yet
	void MarkNear(Station last)
	{
		var H = Homes; if (H.Count == 0 || ordersTr == null) { Marked = null; return; } var on = ordersTr.Orders; var from = last != null ? AtStop(last) : ordersTr.Pose.Length > 0 ? ordersTr.Pose[0].Origin : main.Cam.Target;
		bool In(Station s) => main.World.Trains.Platforms(s).Any(p => on.Contains(p.Id)); Marked = H.Where(s => last == null || s.Id != last.Id).OrderBy(s => In(s) ? 1 : 0).ThenBy(s => Reach(ordersTr, s) ? 0 : 1).ThenBy(s => AtStop(s).DistanceSquaredTo(from)).FirstOrDefault() ?? H[0];
	}
	/// the station to the left or right of it on the screen
	void StepMark(int d)
	{
		var r = MapNow != null ? Vector3.Right : new Vector3(MathF.Cos(main.Cam.Yaw), 0, -MathF.Sin(main.Cam.Yaw)); var H = Homes.OrderBy(s => AtStop(s).Dot(r)).ToList(); if (H.Count == 0) { Toast("There are no stations yet"); return; }
		int i = Marked == null ? 0 : H.IndexOf(Marked); Marked = H[(i + d + H.Count) % H.Count]; mapStill = MapNow != null ? map.C : default; ShowMark(); MapNow?.QueueRedraw();
	}
	void ShowMark()
	{
		if (Marked == null) return; var p = AtStop(Marked); var on = new Vector2(p.X, p.Z); var q = MapNow != null ? map.ToScreen(on) : Px(main.Cam, p); var vp = GetViewport().GetVisibleRect().Size; if ((!Pad.Active || MapNow != null) && q.X > 60 * S && q.X < vp.X - 380 * S && q.Y > 120 * S && q.Y < vp.Y - 60 * S) return;
		if (MapNow != null) { map.Show(on, map.K); mapStill = map.C; } else { main.Cam.Follow = null; main.Cam.Goal = p; }
	}

	public void AddOrder(Station st)
	{
		var T = main.World.Trains; var err = T.AddStop(ordersTr, st); if (err != null) { Toast(err); return; }
		oRow = ordersTr.Orders.Count - 1; MarkNear(st); mapStill = MapNow != null ? map.C : default; if (Pad.Active) ShowMark(); OrdersPanel(); if (OrdersWay.bad.Length > oRow && OrdersWay.bad[oRow] is { } bad) Toast($"{st.Name}: {bad}");
	}
	bool RowOk() { if (ordersTr.Orders.Count == 0) { Toast("There are no stops yet"); return false; } oRow = Math.Clamp(oRow, 0, ordersTr.Orders.Count - 1); return true; }
	void DropRow(int i) { var s = main.World.Net.Stations.Find(q => q.Id == ordersTr.Orders[i]); main.World.Trains.DropStop(ordersTr, i); oRow = Math.Min(i, ordersTr.Orders.Count - 1); Toast($"{s?.Name} is off the list"); OrdersPanel(); }
	void MoveRow(int i, int d) { int j = main.World.Trains.MoveStop(ordersTr, i, d); if (j == i) Toast(d < 0 ? "It is the first stop already" : "It is the last stop already"); oRow = j; OrdersPanel(); }
	void NextRow(int i) { main.World.Trains.GoNext(ordersTr, i); Toast($"{ordersTr.Name} goes to {main.World.Net.Stations.Find(q => q.Id == ordersTr.Orders[i])?.Name} next"); OrdersPanel(); }
	void SideRow(int i) { var P = SidesOf(i); if (P.Count < 2) { Toast("This station has one platform"); return; } main.World.Trains.NextPlatform(ordersTr, i); OrdersPanel(); }
	List<Station> SidesOf(int i) => main.World.Net.Stations.Find(q => q.Id == ordersTr.Orders[i]) is { } s ? main.World.Trains.Platforms(s) : new();
	void WaitRow(int i) { var T = main.World.Trains; int c = (Trains.Cond(ordersTr, ordersTr.Orders[i]) + 1) % Trains.CondSays.Length; T.SetCond(ordersTr, i, c); Toast(c switch { Trains.CondFull => $"It waits here until it is full, at most {WaitSays(ordersTr.WaitMax)}", Trains.CondTrain => $"It waits here for another train, at most {WaitSays(ordersTr.WaitMax)}: passengers change", _ => "It leaves when everybody is in" }); OrdersPanel(); }
	static string WaitSays(float s) => s % 60 == 0 ? Many((int)(s / 60), "minute") : $"{s / 60:0.0} minutes";
	Station N0(int id) => main.World.Net.Stations.Find(q => q.Id == id);
	void TurnOrders() { if (ordersTr.Orders.Count < 3) { Toast("With one or two stops that is the same"); return; } main.World.Trains.ThereAndBack(ordersTr, !ordersTr.Back); OrdersPanel(); }

	// ---- the train's line (rail/Lines.cs): a row of numbers in their colours; a click puts the train on it, again takes it off
	Button LineChip(Container to, Line l, bool on, Action a)
	{
		var x = Btn($"{l.No}", a, small: true, wrap: false); SlimButton(x, false, null); x.FocusMode = Control.FocusModeEnum.None; x.TooltipText = l.Name; foreach (var st in new[] { "normal", "hover", "pressed" }) { var bx = Box(on ? l.Color : l.Color.Lerp(Colors.White, st == "hover" ? 0.25f : 0.45f), 14, 10, 2); if (on) { bx.BorderColor = new Color(0.16f, 0.14f, 0.12f); bx.SetBorderWidthAll((int)MathF.Ceiling(2 * S)); } x.AddThemeStyleboxOverride(st, bx); }
		foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) x.AddThemeColorOverride(c, on ? Colors.White : new Color(0.16f, 0.14f, 0.12f)); to.AddChild(x); return x;
	}
	void LineRow(VBoxContainer col, Train tr)
	{
		var T = main.World.Trains; var L = T.Lines; if (L.Count == 0 && tr.Orders.Count < 2) return; var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(4 * S)); r.AddThemeConstantOverride("v_separation", (int)(4 * S)); col.AddChild(r);
		var t = Val(tr.Line is { } my ? $"{my.Name} · {Many(T.On(my).Count, "train")}" : "On a line?", 13); t.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; r.AddChild(t); foreach (var l in L) { var q = l; LineChip(r, q, tr.Line == q, () => PickLine(q.No)); }
		if (tr.Line == null && tr.Orders.Count > 1 && L.Count < Trein.Line.Max) { var b = Btn("New line", () => MakeLine(tr), small: true, wrap: false); SlimButton(b, false, Keymap.Tag("orders.newline")); b.FocusMode = Control.FocusModeEnum.None; r.AddChild(b); }
	}
	void MakeLine(Train tr) { if (tr.Line != null) { Toast($"{tr.Name} is on {tr.Line.Name} already"); return; } if (tr.Orders.Count < 2) { Toast("Choose at least two stops first"); return; } if (main.World.Trains.NewLine(tr) is { } l) { Toast($"{l.Name}: open another train's orders and choose {l.No}, then they share these stops"); OrdersPanel(); } else Toast("Nine lines is the most"); }
	void PickLine(int no)
	{
		var T = main.World.Trains; var tr = ordersTr; if (T.Lines.Find(q => q.No == no) is not { } l) { Toast(T.Lines.Count == 0 ? "There are no lines yet" : $"There is no line {no}"); return; }
		if (tr.Line == l) { T.LeaveLine(tr); Toast($"{tr.Name} is off {l.Name} and keeps its stops for itself"); } else { T.Join(tr, l); Toast($"{tr.Name} runs on {l.Name} now, with {Many(T.On(l).Count - 1, "other train")}"); } oRow = tr.Orders.Count - 1; OrdersPanel();
	}

	bool OrdersKey(Key k)
	{
		switch (k)
		{
			case Key.Enter: case Key.KpEnter: if (Marked == null) Toast("There are no stations yet"); else AddOrder(Marked); return true;
			case Key.Bracketleft: case Key.Bracketright: StepMark(k == Key.Bracketright ? 1 : -1); return true;
			case Key.Pageup: case Key.Pagedown: if (RowOk()) { int n = ordersTr.Orders.Count; oRow = (oRow + (k == Key.Pagedown ? 1 : n - 1)) % n; OrdersPanel(); } return true;
			case Key.K: case Key.L: if (RowOk()) MoveRow(oRow, k == Key.L ? 1 : -1); return true;
			case Key.Backspace: case Key.Delete: if (RowOk()) DropRow(oRow); return true;
			case Key.G: if (RowOk()) NextRow(oRow); return true;
			case Key.P: if (RowOk()) SideRow(oRow); return true;
			case Key.C: if (RowOk()) WaitRow(oRow); return true;
			case Key.T: TurnOrders(); return true;
			case Key.N: MakeLine(ordersTr); return true;
			case >= Key.Key1 and <= Key.Key9: PickLine((int)(k - Key.Key0)); return true;
			case Key.O: ShowTimes(ordersTr); return true;
			case Key.M: if (MapNow != null) CloseMap(); else ShowMap(); return true;
			case Key.Escape: if (MapNow != null) CloseMap(); else EndOrders(); return true;
		}
		return false;
	}
	/// the pad's buttons while the stops are chosen; null: not chosen now
	public bool? OrdersPad(JoyButton j) => !OrdersOn ? null : j switch
	{
		JoyButton.A => AddAtCross(), JoyButton.DpadLeft => OrdersKey(Key.Bracketleft), JoyButton.DpadRight => OrdersKey(Key.Bracketright), JoyButton.DpadUp => OrdersKey(Key.Pageup), JoyButton.DpadDown => OrdersKey(Key.Pagedown), JoyButton.LeftShoulder => OrdersKey(Key.K), JoyButton.RightShoulder => OrdersKey(Key.L),
		JoyButton.Y => OrdersKey(Key.Backspace), JoyButton.X => OrdersKey(Key.G), JoyButton.LeftStick => OrdersKey(Key.T), JoyButton.RightStick => OrdersKey(Key.M), JoyButton.Back => OrdersKey(Key.O), JoyButton.B => OrdersKey(Key.Escape), _ => false
	};
	/// they are being chosen now: in the world or on the map, with no other sheet over it
	bool OrdersOn => ordersTr != null && (sheet == null || MapNow != null);
	Vector2 mapStill;   // the map as it lay when a station was last marked: moved since, the cross chooses
	bool AddAtCross() { if (MapNow != null && map.C.DistanceTo(mapStill) * map.K < 4 * S) return OrdersKey(Key.Enter); if ((MapNow != null ? map.StopAt(map.Size / 2) : PickStation(GetViewport().GetVisibleRect().Size / 2)) is { } s) { AddOrder(s); return true; } return OrdersKey(Key.Enter); }
	/// the card's Orders by key or pad. False: no card, or it needs rerailing first
	public bool OrdersNow() { if (cardTrain == null || cardTrain.Derailed != 0) return false; StartOrders(cardTrain); return true; }

	void OrdersPanel()
	{
		var tr = ordersTr; if (tr == null) return; var N = main.World.Net; float keep = oScroll != null && IsInstanceValid(oScroll) ? oScroll.ScrollVertical : 0; OrdersWay = main.World.Trains.Round(tr); oSig = Sig(); MapNow?.QueueRedraw(); bool pad = Pad.Active;
		if (card != null && IsInstanceValid(card)) card.QueueFree(); var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets(); float w = 350 * S;
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(w, 0) }; card = panel; panel.SetAnchorsPreset(Control.LayoutPreset.BottomRight); panel.OffsetRight = -8 * S - safe.Size.X; panel.OffsetLeft = panel.OffsetRight - w; panel.OffsetBottom = -8 * S - safe.Size.Y; panel.OffsetTop = panel.OffsetBottom; panel.GrowVertical = Control.GrowDirection.Begin; (MapNow != null ? sheet : hud).AddChild(panel);
		var col = new VBoxContainer(); col.AddThemeConstantOverride("separation", (int)(4 * S)); panel.AddChild(col);
		Button B(Control to, string t, Action a, string key = null, bool first = false) { var x = Btn(t, a, small: true, wrap: false); SlimButton(x, first, key); x.FocusMode = Control.FocusModeEnum.None; to.AddChild(x); return x; }
		string K(string id) => Keymap.Tag(id);
		var name = Text($"{tr.Name}: where to?", 16, true); name.AutowrapMode = TextServer.AutowrapMode.Off; name.ClipText = true; col.AddChild(name);
		col.AddChild(Text(N.Stations.Count == 0 ? "There are no stations yet: build one first." : (tr.Orders.Count == 0 ? "Now it calls at every station. " : "") + (pad ? "Put the cross on a station and press A, in the order you want." : "Click the stations in the order you want."), 13));
		LineRow(col, tr);
		oScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; col.AddChild(oScroll); oList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; oList.AddThemeConstantOverride("separation", (int)(3 * S)); oScroll.AddChild(oList); Control seen = null;
		int next = Trains.Row(tr, tr.OrderIdx);
		for (int k = 0; k < tr.Orders.Count; k++)
		{
			int i = k; if (N.Stations.Find(q => q.Id == tr.Orders[i]) is not { } s) continue; var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", (int)(3 * S)); oList.AddChild(row); bool me = i == oRow; var sides = SidesOf(i);
			var b = B(row, $"{(i == next ? "▸ " : "")}{i + 1}. {main.World.Trains.Home(s).Name}{(sides.Count > 1 ? $" ({sides.IndexOf(s) + 1})" : "")}{(me ? "" : Trains.Cond(tr, s.Id) switch { Trains.CondFull => " · until full", Trains.CondTrain => " · for a train", _ => "" })}", () => { oRow = i; OrdersPanel(); }, null, me); b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; b.ClipText = true; b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new Vector2(60 * S, b.CustomMinimumSize.Y);
			B(row, "▲", () => MoveRow(i, -1)).Disabled = i == 0; B(row, "▼", () => MoveRow(i, 1)).Disabled = i == tr.Orders.Count - 1; B(row, "✕", () => DropRow(i));
			if (OrdersWay.bad[i] is { } bad) { var t = Text("⚠ " + bad, 12, true); t.AutowrapMode = TextServer.AutowrapMode.Off; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; t.TooltipText = bad; t.AddThemeColorOverride("font_color", new Color(0.72f, 0.16f, 0.08f)); oList.AddChild(t); }
			if (me) { HBoxContainer Under() { var u = new HBoxContainer(); u.AddThemeConstantOverride("separation", (int)(4 * S)); oList.AddChild(u); u.AddChild(new Control { CustomMinimumSize = new Vector2(12 * S, 0) }); return u; } var more = Under(); B(more, Trains.CondSays[Trains.Cond(tr, s.Id)], () => WaitRow(i), K("orders.wait")); if (i != next) B(more, "Go there next", () => NextRow(i), K("orders.go")); if (sides.Count > 1) B(i != next ? Under() : more, $"Platform {(sides.IndexOf(s) + 1) % sides.Count + 1}", () => SideRow(i), K("orders.side")); seen = row; }
		}
		var pass = main.World.Trains.Passes(tr, OrdersWay.line); if (pass.Count > 0) { var t = Text($"Passes {string.Join(", ", pass.Take(3).Select(q => q.Name))}{(pass.Count > 3 ? $" and {pass.Count - 3} more" : "")} without stopping", 12); col.AddChild(t); }
		float high = Math.Min(oList.GetCombinedMinimumSize().Y + 2, vp.Y - 330 * S); oScroll.CustomMinimumSize = new Vector2(0, Math.Max(0, high)); oScroll.Visible = tr.Orders.Count > 0;
		var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(5 * S)); r.AddThemeConstantOverride("v_separation", (int)(4 * S)); col.AddChild(r);
		if (tr.Orders.Count > 2) B(r, tr.Back ? "There and back" : "Round and round", TurnOrders, K("orders.turn"));
		B(r, "Times, speed, line", () => ShowTimes(tr), K("orders.more")); if (MapNow == null) B(r, "Map", () => ShowMap(), K("orders.map")); B(r, "Done", MapNow != null ? CloseMap : EndOrders, K("orders.done"), true);
		if (seen != null) { var sc = oScroll; Callable.From(() => { if (IsInstanceValid(sc) && IsInstanceValid(seen)) { sc.ScrollVertical = (int)keep; sc.EnsureControlVisible(seen); } }).CallDeferred(); }
	}
	string Sig() => $"{ordersTr.Line?.No},{ordersTr.Line?.Col},{ordersTr.Line?.Name},{main.World.Trains.Lines.Count},{(ordersTr.Line == null ? 0 : main.World.Trains.On(ordersTr.Line).Count)};{string.Join(",", ordersTr.Orders)};{string.Join(",", ordersTr.Conds)};{ordersTr.OrderIdx};{ordersTr.Back};{main.World.Net.Segs.Count};{main.World.Net.Stations.Count};{Pad.Active};{ordersTr.LastStation};{ordersTr.Arrived}";
	/// from TrainsTick: the train goes on while its stops are chosen
	void OrdersTick() { if (!OrdersOn) return; if (main.World?.Trains?.List.Contains(ordersTr) != true) { CloseCard(); return; } if (Marked != null && !main.World.Net.Stations.Contains(Marked)) MarkNear(null); if (Sig() != oSig || card == null || !IsInstanceValid(card) || card.IsQueuedForDeletion()) OrdersPanel(); }

	/// a name from where it runs
	string LineIdea(Train tr) { var A = tr.Orders.Select(i => main.World.Net.Stations.Find(q => q.Id == i)?.Name).Where(n => n != null).Distinct().ToList(); if (A.Count < 2) return tr.Line.Name; string s = $"{A[0]} - {A[(int)(GD.Randi() % (uint)(A.Count - 1)) + 1]}"; return s.Length > Trains.NameMax ? A[(int)(GD.Randi() % (uint)A.Count)] : s; }

	/// what is seldom needed: the timetable, the speed, the same stops for another train, none at all
	void ShowTimes(Train tr)
	{
		bool onMap = MapNow != null; int row = oRow; void Back() { StartOrders(tr, false); if (onMap) ShowMap(); } var b = Sheet($"{tr.Name}: times and speed", true, Back); var T = main.World.Trains;
		b.AddChild(Slider("Timetable: leave stations", 0, 120, 15, tr.Interval, v => v == 0 ? "when loaded (after the stop)" : $"on the clock, every {v:0} minutes", v => tr.Interval = (int)v));
		b.AddChild(Slider("Line speed", 15, 120, 5, tr.AutoKmh, v => $"{v:0} km/h", v => tr.AutoKmh = v)); b.AddChild(new HSeparator());
		if (row >= 0 && row < tr.Orders.Count && SidesOf(row) is { Count: > 1 } sides) b.AddChild(Choice($"Stop {row + 1}, {T.Home(sides[0]).Name}", sides.Select((_, i) => $"Platform {i + 1}").ToArray(), sides.FindIndex(q => q.Id == tr.Orders[row]), i => { while (tr.Orders[row] != sides[i].Id) T.NextPlatform(tr, row); }));
		if (row >= 0 && row < tr.Orders.Count && N0(tr.Orders[row]) is { } r0 && T.Home(r0) is { } rs)
		{
			b.AddChild(Choice($"At stop {row + 1}, {rs.Name}", Trains.CondSays, Trains.Cond(tr, tr.Orders[row]), i => T.SetCond(tr, row, i)));
			b.AddChild(Slider("Waits at most", Trains.WaitLeast, Trains.WaitMost, 30, tr.WaitMax, v => WaitSays(v), v => T.SetWait(tr, v)));
		}
		var L = T.List.Where(t => t != tr).ToList();
		if (L.Count > 0 && tr.Orders.Count > 0) { int to = 0; b.AddChild(Choice("The same stops for", L.Select(t => t.Name).ToArray(), 0, i => to = i)); b.AddChild(Btn("Copy the stops", () => { T.CopyStops(tr, L[to]); Toast($"{L[to].Name} now has the same {Many(tr.Orders.Count, "stop")}"); }, small: true)); }
		// its line: the same as the numbers in the panel (the pad comes here for it), and what is set once
		var Ls = T.Lines; void Again() { StartOrders(tr, false); oRow = row; ShowTimes(tr); }
		if (Ls.Count > 0 || tr.Orders.Count > 1)
		{
			b.AddChild(new HSeparator()); var names = new List<string> { "None" }; names.AddRange(Ls.Select(l => l.Name)); bool can = tr.Line == null && tr.Orders.Count > 1 && Ls.Count < Trein.Line.Max; if (can) names.Add("New line");
			b.AddChild(Choice("Line", names.ToArray(), tr.Line == null ? 0 : Ls.IndexOf(tr.Line) + 1, i => { if (i == 0) T.LeaveLine(tr); else if (i <= Ls.Count) T.Join(tr, Ls[i - 1]); else T.NewLine(tr); Again(); }));
			if (tr.Line is { } ln)
			{
				b.AddChild(Check("Spread its trains evenly", ln.Spread, v => ln.Spread = v)); var f = Flow(b); f.AddChild(Btn("Name", () => ShowName("Name of this line", ln.Name, s => { ln.Name = Trains.CleanName(s); return true; }, _ => LineIdea(tr), Again), small: true));
				var c = Btn("Colour", null, small: true); void Paint() { foreach (var st in new[] { "normal", "hover", "pressed" }) c.AddThemeStyleboxOverride(st, Box(ln.Color, 10)); foreach (var q in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) c.AddThemeColorOverride(q, Colors.White); } Paint(); c.Pressed += () => { ln.Col = (ln.Col + 1) % Trein.Line.Colours.Length; Paint(); }; f.AddChild(c);
			}
		}
		if (tr.Orders.Count > 0) b.AddChild(Btn("Take all stops off", () => { T.ClearStops(tr); oRow = -1; Toast($"{tr.Name} calls at every station again"); Back(); }, small: true));
	}
}
