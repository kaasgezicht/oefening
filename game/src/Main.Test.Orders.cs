using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "orders" (plan step RW7): the rules (rail/Orders.cs) on made-up lines, then a new player's run in the game (ui/Ui.Orders.cs) by mouse, keys and pad.
public partial class Main
{
	/// --build=orders [--view=empty|list|bad|times|help|card|map|line|linetimes|linemap|linelist]: a train, four stations, the stops being chosen
	async System.Threading.Tasks.Task OrdersScene(Seg s1, Seg s2)
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "list"; var n = World.Net; var T = World.Trains; CloseBuild(); var L = new List<Station>();
		foreach (var (g, t, len) in new[] { (s1, 0.3f, 0f), (s2, 0.6f, 0f) }) L.Add(n.PlaceStation(new Station { Seg = g.Id, T = g.L * t, Len = 44 }));
		foreach (float d in new[] { 420f, 800f }) { var a = n.Advance(s2, s2.L * 0.6f, 1, d); if (a.blocked) a = n.Advance(s2, s2.L * 0.6f, -1, d * 0.6f); if (!a.blocked) L.Add(n.PlaceStation(new Station { Seg = a.seg.Id, T = a.t, Len = 44 })); }
		T.AddAt(L[0], 2, null, out _); T.AddAt(L[1], 1, null, out _); for (int i = 0; i < 100; i++) T.Step(0.1); Clock.Speed = 0; ui.ShowHud(true); await Frames(20); var tr = T.List[0];
		if (view != "empty") foreach (int i in new[] { 0, 2, 1, 3, 1 }) if (i < L.Count) T.AddStop(tr, L[i]);
		if (view == "bad") { n.AddPieces(null, new List<Piece> { new() { X0 = Cam.Target.X + 150, Z0 = Cam.Target.Z + 250, L = 200, Y0 = World.T.SampleH(Cam.Target.X, Cam.Target.Z) + 4, Y1 = World.T.SampleH(Cam.Target.X, Cam.Target.Z) + 4 } }); var f = n.PlaceStation(new Station { Seg = n.Segs[^1].Id, T = 100, Len = 44 }); T.AddStop(tr, f); }
		if (view.StartsWith("line")) { T.NewLine(tr); if (T.List.Count > 1) { var t2 = T.List[1]; T.AddStop(t2, L[1]); T.AddStop(t2, L[0]); T.NewLine(t2); } if (view == "linemap") { ui.Toast(""); ui.ShowMap(); var mid = n.StationFrame(L[0]).Value.Origin.Lerp(n.StationFrame(L[1]).Value.Origin, 0.5f); ui.MapNow.Show(new Vector2(mid.X, mid.Z), 1.2f); await Frames(60); return; } if (view == "linelist") { ui.ShowTrains(); await Frames(20); return; } ui.StartOrders(tr); if (view == "linetimes") ui.PressCard("Times"); await Frames(40); return; }
		ui.StartOrders(tr); if (view is "wait" or "waitmap") { T.DropStop(tr, 4); T.DropStop(tr, 1); T.SetCond(tr, 0, 1); T.SetCond(tr, 1, 2); T.SetCond(tr, tr.Orders.Count - 1, 1); await Frames(20); ui.OnKey(new InputEventKey { Keycode = Key.Pageup, Pressed = true }); } if (view == "times") ui.PressCard("Times"); if (view == "map") { ui.ShowMap(); await Frames(60); } if (view == "help") ui.ShowHelp(); if (view == "card") ui.OnKey(new InputEventKey { Keycode = Key.Escape, Pressed = true }); await Frames(40); Log.Info($"orders scene: {ui.OrdersSay}; {string.Join(" / ", World.Ways.StopSays)}; way {ui.OrdersWay.line.Sum(q => q.Len):0} m");
	}

	async System.Threading.Tasks.Task TestOrders(Action<bool, string> Check)
	{
		await System.Threading.Tasks.Task.Yield(); float[] at = { 60, 700, 1300, 1940 };
		string Calls(TrackNet n, Trains T, Train t, float sec, Action<int> each = null) { string r = ""; bool was = t.Arrived; for (int i = 0; i < sec * 10; i++) { each?.Invoke(i); T.Step(0.1); if (t.Arrived && !was && t.NextStation != null) r += "ABCD"[n.Stations.FindIndex(s => s.Id == t.NextStation.Id)]; was = t.Arrived; } return r; }
		(TrackNet n, Trains T, Train t) Lab(string stops, bool back = false) { var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, at); var t = T.Add(new Vector3(300, 0, 0), 1); t.AutoKmh = 90; foreach (char c in stops) T.AddStop(t, n.Stations[c - 'A']); T.ThereAndBack(t, back); return (n, T, t); }
		foreach (var (stops, back, want) in new[] { ("AB", false, "ABABAB"), ("ABA", false, "ABABAB"), ("ABAC", false, "ABACAB"), ("ACBD", false, "ACBDACBD"), ("ABCD", false, "ABCDABCD"), ("ABCD", true, "ABCDCBABCD"), ("ADB", true, "ADBDADB") })
		{ var (n, T, t) = Lab(stops, back); string got = Calls(n, T, t, 1500); Check(got.Length >= 6 && got.StartsWith(want[..Math.Min(want.Length, got.Length)]), $"orders: {string.Join(" ", stops.ToCharArray())}{(back ? ", there and back" : "")}: it calls at {got}"); }
		{
			var (n, T, t) = Lab("C"); string got = Calls(n, T, t, 900); bool again = got.StartsWith("CC") && got.Trim('C') == ""; double? says = T.NextCall(t, n.Stations[2]); T.AddStop(t, n.Stations[0]); string on = Calls(n, T, t, 500); Check(again && says != null && on.TrimStart('C').StartsWith("AC"), $"orders: with one stop it comes back to it every time ({got}, the next in {says:0} s); with a second one it goes on ({on})");
		}
		{
			// changes on the way: the next stop stays the next, unless it is taken away; go there next; saved and loaded
			var (n, T, t) = Lab("ABCD"); t.LastStation = 0; Calls(n, T, t, 5, i => { }); int to0 = T.Dest(t).Id; T.AddStop(t, n.Stations[1]); T.MoveStop(t, 0, 1); bool same = T.Dest(t).Id == to0 && t.Orders.Select(o => "ABCD"[n.Stations.FindIndex(s => s.Id == o)]).SequenceEqual("BACDB"); T.GoNext(t, 3); string got = Calls(n, T, t, 900); bool next = got.StartsWith("DBA");
			T.DropStop(t, 4); T.DropStop(t, 0); bool drop = t.Orders.Count == 3; T.ThereAndBack(t, true); var json = Saves.ToJson(new SaveData { Trains = T.Save() }); var sv = Saves.FromJson(json).Trains; var old = Saves.FromJson(json.Replace(",\"Back\":true", "")).Trains; var T2 = new Trains(n); T2.Load(sv); var a = T2.List[0]; T2.Load(old); var b = T2.List[0];
			Check(same && next && drop && a.Back && a.Orders.SequenceEqual(t.Orders) && a.OrderIdx == t.OrderIdx && json.Contains(",\"Back\":true") && !b.Back && b.Orders.SequenceEqual(t.Orders), $"orders: a new stop and a swap leave the next stop alone {same}; \"go there next\" {got}; two taken off {drop}; saved {a.Back}, an older save goes round {!b.Back}");
			string twice = T.AddStop(t, n.Stations.Find(s => s.Id == t.Orders[^1])); T.ClearStops(t); Check(twice != null && t.Orders.Count == 0 && Calls(n, T, t, 700).Length >= 3, $"orders: the same stop twice in a row is refused (\"{twice}\"), none left: it calls everywhere");
		}
		{
			// what can't be reached says why; the drawn line passes every stop, without gaps
			var (n, T, t) = Lab("ACBD"); n.AddPieces(null, new List<Piece> { new() { X0 = 0, Z0 = 400, L = 300, Y0 = 300, Y1 = 300 } }, pushUndo: false); var far = new Station { Id = n.NextId++, Seg = n.Segs[^1].Id, T = 150, Len = 44, Name = "Elsewhere" }; n.Stations.Add(far); n.ClearRouting(); var (l0, b0) = T.Round(t); T.AddStop(t, far); var (l1, b1) = T.Round(t); int gaps = 0; for (int k = 1; k < l0.Count; k++) { var (e, s) = (TrackGeo.Point(l0[k - 1].S, l0[k - 1].B), TrackGeo.Point(l0[k].S, l0[k].A)); if (MathF.Abs(e.x - s.x) > 45) gaps++; }
			bool all = t.Orders.Take(4).All(o => { var s = n.Stations.Find(q => q.Id == o); return l0.Any(q => q.S.Id == s.Seg && (q.A - s.T) * (q.B - s.T) <= 0); });
			Check(b0.All(x => x == null) && all && gaps == 0 && b1[4]?.Contains("no track leads there") == true && b1.Take(4).All(x => x == null), $"orders: the line passes all stops {all}, {gaps} gaps, {l0.Sum(q => q.Len) / 1000:0.0} km; the one on other track: \"{b1[4]}\"");
		}

		// a new player in the game: a train, then three stations in an odd order, by mouse, keys and pad, in at most six presses
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); int speed0 = Clock.Speed; var N = World.Net; var TR = World.Trains; var M = World.Money; double cash0 = M.Cash, loan0 = M.Loan;
		var trains0 = TR.List.ToList(); TR.List.Clear(); var had = N.Stations.ToList(); N.Stations.Clear(); Clock.Speed = 0; Guide = false; Pad.Active = false; win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Settings.D.StationNames = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); ui.CloseCard();
		var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); var st = new List<Station>();
		foreach (float d in new[] { 0f, 170f, 340f, 520f }) { var a = N.Advance(line, line.L * 0.5f, 1, d); if (a.blocked) a = N.Advance(line, line.L * 0.5f, -1, d); st.Add(N.PlaceStation(new Station { Seg = a.seg.Id, T = a.t, Len = 44 })); }
		M.Baseline(N, TR); var tr = TR.AddAt(st[0], 1, null, out _); var t3 = TR.AddAt(st[3], 1, null, out _); await Frames(3); int presses = 0;
		async System.Threading.Tasks.Task Click(Vector2 p) { presses++; Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = new Vector2(9, 9) }); await Frames(2); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(2); } }
		async System.Threading.Tasks.Task Push(JoyButton j) { presses++; foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(3); } }
		async System.Threading.Tasks.Task Type(Key k) { presses++; foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); await Frames(2); } }
		Vector2 On(string words) => ui.CardNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith(words))?.GetGlobalRect().GetCenter() ?? new Vector2(-1, -1); Vector2 At(Station s) => Cam.Unproject(N.StationFrame(s).Value * new Vector3(0, 4, 8));
		void Near() { ui.CloseSheet(); ui.CloseCard(); TR.ClearStops(tr); Cam.Follow = null; Cam.Goal = null; Cam.Target = tr.Pose[0].Origin + Vector3.Up * 2; Cam.Dist = 160; Cam.Pitch = 0.8f; presses = 0; } string List() => string.Join(",", tr.Orders.Select(o => st.FindIndex(s => s.Id == o)));
		Near(); await Frames(6); await Click(Cam.Unproject(tr.Pose[0].Origin + Vector3.Up * 2)); bool card = ui.Selected == tr; float yaw0 = Cam.Yaw, pit0 = Cam.Pitch; Input.ParseInputEvent(new InputEventMouseMotion { Position = new Vector2(600, 300), GlobalPosition = new Vector2(600, 300), Relative = new Vector2(80, 40) }); await Frames(3);
		Check(Cam.Yaw == yaw0 && Cam.Pitch == pit0, $"orders: after a click on a train the mouse moves without turning the view ({Mathf.RadToDeg(MathF.Abs(Cam.Yaw - yaw0)):0} degrees)"); await Click(On("Orders")); await Frames(3); bool sight = st.All(s => { var q = At(s); return q.X > 40 && q.Y > 60 && q.X < 900 && q.Y < 760; });
		foreach (int i in new[] { 2, 0, 1 }) await Click(At(st[i])); await Frames(3); int pm = presses; string got1 = List(), said = ui.OrdersSay ?? "", tags = string.Join("/", World.Ways.StopSays); bool drawn = World.Ways.Shown && tags.Contains("1  " + st[2].Name) && tags.Contains("2  " + st[0].Name) && tags.Contains("3  " + st[1].Name) && tags.Split('/').Contains(st[3].Name);
		Check(card && sight && got1 == "2,0,1" && pm <= 6 && drawn && said.Contains("3. " + st[1].Name), $"orders: by mouse: train, Orders, three stations: {pm} clicks give {got1}; all stations in sight {sight}; numbers on the track {drawn} ({tags})");
		// the list with the mouse: the last one up, the first off, a miss says something
		await Click(On("3. ")); var ups = ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text == "▲").ToList(); await Click(ups[2].GetGlobalRect().GetCenter()); await Frames(2); string up1 = List(); var xs = ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text == "✕").ToList(); await Click(xs[0].GetGlobalRect().GetCenter()); await Frames(2); string off1 = List(); ui.Messages.Clear(); await Click(new Vector2(300, 740)); bool sign = ui.Messages.Any(q => q.Item2.StartsWith("Click a station")) && List() == off1; await Click(On("Done")); bool done = ui.OrdersOf == null && ui.Selected == tr;
		Check(up1 == "2,1,0" && off1 == "1,0" && sign && done, $"orders: in the list by mouse: up {up1}, off {off1}, a click beside a station says so {sign}, Done gives the train's card {done}");
		Near(); await Frames(3); await Type(Key.Tab); await Type(Key.G); foreach (int _ in new[] { 1, 2, 3 }) await Type(Key.Enter); int pk = presses; string got2 = List(); bool three = tr.Orders.Distinct().Count() == 3; await Type(Key.Bracketright); await Type(Key.Enter); bool four = tr.Orders.Count is 3 or 4; await Type(Key.Pageup); await Type(Key.K); await Type(Key.Backspace); await Type(Key.T); await Type(Key.Escape); bool kd = ui.OrdersOf == null && ui.Selected == tr && !ui.SheetOpen;
		Check(three && pk <= 6 && four && kd, $"orders: by keys: Tab, G, Enter three times: {pk} presses give {got2}; Esc is done {kd}");
		Near(); Pad.Active = true; await Frames(6);
		for (int i = 0; i < 8; i++) { var off = Cam.Unproject(tr.Pose[0].Origin + Vector3.Up * 2) - GetViewport().GetVisibleRect().Size / 2; float k = 2 * Cam.Dist * MathF.Tan(Mathf.DegToRad(Cam.Fov) / 2) / 800; Cam.Target += (new Vector3(MathF.Cos(Cam.Yaw), 0, -MathF.Sin(Cam.Yaw)) * off.X + new Vector3(MathF.Sin(Cam.Yaw), 0, MathF.Cos(Cam.Yaw)) * off.Y) * k; await Frames(2); }   // the stick: the cross on the engine
		await Push(JoyButton.A); await Push(JoyButton.X); await Frames(3); bool open = ui.OrdersOf == tr; foreach (int _ in new[] { 1, 2, 3 }) { await Push(JoyButton.A); await Frames(60); } int pp = presses; string got3 = List(); three = tr.Orders.Distinct().Count() == 3; await Push(JoyButton.Back); bool times = ui.SheetOpen; await Push(JoyButton.B); bool toList = ui.OrdersOf == tr && !ui.SheetOpen; await Push(JoyButton.B); toList &= ui.OrdersOf == null && ui.Selected == tr;
		Check(open && three && pp <= 6 && times && toList, $"orders: by pad: A, X, A three times: {pp} presses give {got3}; times and speed {times}, and back {toList}"); Pad.Active = false;
		// the same on the map: M or its button, three stations, and back to the list
		foreach (string by in new[] { "mouse", "keys", "pad" })
		{
			Near(); Pad.Active = by == "pad"; ui.StartOrders(tr); await Frames(4); presses = 0;
			if (by == "mouse") { await Click(On("Map")); for (int i = 0; i < 2000 && !MapView.Have(World.T); i++) await Frames(1); } else if (by == "keys") await Type(Key.M); else await Push(JoyButton.RightStick);
			await Frames(4); var mp = ui.MapNow; bool shown = mp != null && st.All(s => mp.Shown.Any(q => q.I.Ref == s)); Vector2 Sign(Station s) => mp.Shown.First(q => q.I.Ref == s).P;
			foreach (int i in new[] { 2, 0, 1 }) if (by == "mouse") await Click(Sign(st[i])); else if (by == "keys") await Type(Key.Enter); else await Push(JoyButton.A);
			await Frames(8); int pn = presses; string got4 = List(); bool num = mp != null && Enumerable.Range(0, 3).All(i => tr.Orders.Count == 3 && mp.Shown.Any(q => q.I.Ref is Station s && s.Id == tr.Orders[i] && q.I.Name == $"{i + 1}  {s.Name}")); string where = mp == null ? "" : string.Join(", ", st.Select(q => { var p0 = N.StationFrame(q).Value.Origin; var p = mp.ToScreen(new Vector2(p0.X, p0.Z)); return $"{mp.Gather().Find(i => i.Ref == q)?.Name} at {p.X:0},{p.Y:0}{(mp.Shown.Any(i => i.I.Ref == q) ? "" : " not drawn")}"; })); bool list4 = ui.OrdersSay?.Contains("3. ") == true, info = ui.MapInfo == null;
			if (by == "mouse") { ui.Messages.Clear(); await Click(new Vector2(120, 700)); list4 &= ui.Messages.Any(q => q.Item2.StartsWith("Click a station")) && ui.MapNow != null; await Click(On("Done")); } else if (by == "keys") await Type(Key.Escape); else await Push(JoyButton.B);
			await Frames(2); bool world = ui.MapNow == null && !ui.SheetOpen && ui.OrdersOf == tr && ui.OrdersSay?.Contains("3. ") == true && !GetViewport().Disable3D;
			Check(shown && tr.Orders.Distinct().Count() == 3 && (by != "mouse" || got4 == "2,0,1") && pn <= 6 && num && list4 && info && world, $"orders: on the map by {by}: {pn} presses from the list give {got4}; all stations on it {shown}, their numbers {num} ({where}), the list beside it {list4}, then back in the world {world}");
		}
		Near(); Pad.Active = true; ui.StartOrders(tr); await Push(JoyButton.RightStick); await Frames(4); var mv = ui.MapNow; var last = N.StationFrame(st[3]).Value.Origin; mv.Show(new Vector2(last.X, last.Z), mv.K); await Frames(4); await Push(JoyButton.A); string moved = List(); Check(moved == "3", $"orders: on the map by pad: the cross moved to another station, A takes that one ({moved})");
		Pad.Active = false; ui.CloseCard(); ui.ShowMap(); await Frames(4); var plain = ui.MapNow; bool asBefore = plain.Shown.All(q => q.I.Ref is not Station s || q.I.Name == s.Name); ui.CloseSheet(); Check(asBefore && ui.OrdersOf == null, $"orders: without choosing stops the map is as it was {asBefore}");
		TR.AddStop(tr, st[0]); TR.AddStop(tr, st[1]); TR.CopyStops(tr, t3); Check(t3.Orders.Count > 1 && t3.Orders.SequenceEqual(tr.Orders) && t3.Back == tr.Back, $"orders: the other train has the same stops ({t3.Orders.Count})"); ui.StartOrders(tr); await Frames(2); TR.List.Remove(tr); for (ulong t0 = Time.GetTicksMsec(); ui.OrdersOf != null && Time.GetTicksMsec() - t0 < 3000;) await Frames(5); Check(ui.OrdersOf == null, "orders: a train that is gone closes them");
		ui.CloseSheet(); ui.CloseCard(); TR.List.Clear(); N.Stations.Clear(); N.Stations.AddRange(had); TR.List.AddRange(trains0); N.RaiseChanged(); undoLine(); M.Cash = cash0; M.Loan = loan0; M.Baseline(N, TR); Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; ui.Visible = vis0; ui.Rebuild(); Clock.Speed = speed0; Cam.Follow = null; Cam.Goal = null; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; await Frames(2);
	}
}
