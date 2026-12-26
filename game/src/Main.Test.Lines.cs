using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "lines" (plan step G1): stops shared by the trains of a line, trains kept apart, saved games, and the map with the lines on it.
public partial class Main
{
	/// a ring of track of about len metres with a one-way signal every 110 m and stations at these parts of it
	static (TrackNet n, Trains T) RingLine(float len, params float[] at)
	{
		const float y = 300; const int k = 16; var n = new TrackNet(); var T = new Trains(n); float R = len / MathF.Tau, px = 0, pz = 0, ph = 0; TNode node = null, first = null;
		for (int i = 0; i < k; i++) { var q = new Piece { X0 = px, Z0 = pz, H0 = ph, K = 1 / R, L = len / k, Y0 = y, Y1 = y }; node = i < k - 1 ? n.AddPieces(node, new List<Piece> { q }, pushUndo: false) : n.AddPieces(node, new List<Piece> { q }, first, pushUndo: false); if (i == 0) first = n.Nodes.OrderBy(o => o.X * o.X + o.Z * o.Z).First(); var e = TrackGeo.Point(q, q.L); (px, pz, ph) = (e.x, e.z, e.h); }
		foreach (var s in n.Segs.ToList()) n.Signals.Add(new Signal { Id = n.NextId++, Seg = s.Id, T = s.L * 0.9f, Dir = 1 });
		foreach (float f in at) { var s = n.Segs[(int)(f * k)]; n.Stations.Add(new Station { Id = n.NextId++, Seg = s.Id, T = s.L * 0.4f, Len = 60, Name = $"S{(int)(f * 100)}" }); } n.ClearRouting(); return (n, T);
	}

	async System.Threading.Tasks.Task TestLines(Action<bool, string> Check)
	{
		{
			// three trains close together on a ring: on a line they come apart, without it they stay in a bunch
			(double worst, double gap, int calls, float hold, double turn) Run(bool line, bool spread)
			{
				var (n, T) = RingLine(8000, 0.05f, 0.35f, 0.7f); for (int i = 0; i < 3; i++) { var p = TrackGeo.Point(n.Segs[1 + i], 40); var t = T.Add(new Vector3(p.x, 300, p.z), 1); t.AutoKmh = 60; if (t.Head.Dir * t.Rev < 0) t.Rev = -t.Rev; }
				var A = T.List[0]; foreach (var s in n.Stations) T.AddStop(A, s); if (line) { var l = T.NewLine(A); l.Spread = spread; foreach (var t in T.List.Skip(1)) T.Join(t, l); } else foreach (var t in T.List.Skip(1)) T.CopyStops(A, t);
				var came = new List<double>(); int calls = 0; float hold = 0; var was = T.List.ToDictionary(t => t.Id, _ => true); for (int i = 0; i < 60000; i++) { T.Step(0.1); foreach (var t in T.List) { if (t.Arrived && !was[t.Id] && t.NextStation != null) { calls++; if (t.NextStation == n.Stations[0] && i > 30000) came.Add(i * 0.1); } was[t.Id] = t.Arrived; hold = MathF.Max(hold, t.HoldT); } }
				var g = came.Zip(came.Skip(1), (a, b) => b - a).ToList(); return (g.Count == 0 ? 0 : g.Max() / g.Average(), g.Count == 0 ? 0 : g.Average(), calls, hold, A.Line?.Turn ?? 0);
			}
			var on = Run(true, true); var off = Run(true, false); var none = Run(false, false);
			Check(on.worst < 1.35 && off.worst > 1.7 && none.worst > 1.7 && on.hold <= 91 && on.calls > off.calls * 0.8, $"lines: three trains on a ring: the longest gap is {on.worst:0.00} times the mean ({on.gap:0} s); not spread {off.worst:0.00}, without a line {none.worst:0.00}; waits at most {on.hold:0} s, {on.calls} calls against {off.calls}");
		}
		{
			// one change counts for all of them, each goes on to where it was going; off the line it keeps the stops; saved and loaded
			var (n, T) = PassingLine(2000, new[] { (500f, 800f), (1200f, 1500f) }, new[] { 60f, 650f, 1350f, 1940f }); var a = T.Add(new Vector3(300, 0, 0), 1); var b = T.Add(new Vector3(1000, 0, 0), 1); var c = T.Add(new Vector3(1700, 0, 0), 1); var S = n.Stations; string L(Train t) => string.Concat(t.Orders.Select(o => "ABCD"[S.FindIndex(s => s.Id == o)]));
			foreach (int i in new[] { 0, 2, 3 }) T.AddStop(a, S[i]); var l = T.NewLine(a); T.Join(b, l); T.GoNext(b, 2); int to = T.Dest(b).Id; T.AddStop(b, S[1]); T.MoveStop(a, 3, -1); T.ThereAndBack(b, true); bool both = L(a) == "ACBD" && L(b) == "ACBD" && a.Back && T.Dest(b).Id == to; T.DropStop(a, 0); both &= L(b) == "CBD" && T.Dest(b).Id == to && c.Orders.Count == 0;
			T.Join(c, l); l.Name = "Coast line"; l.Col = 4; l.Spread = false; string js = Saves.ToJson(new SaveData { Trains = T.Save() }); var T2 = new Trains(n); T2.Load(Saves.FromJson(js).Trains); var k = T2.Lines; bool saved = k.Count == 1 && k[0].Name == "Coast line" && k[0].Col == 4 && !k[0].Spread && T2.On(k[0]).Count == 3; T2.DropStop(T2.List[2], 0); saved &= T2.List[0].Orders.Count == 2;
			T.LeaveLine(b); T.DropStop(b, 0); bool alone = L(b) == "BD" && L(a) == "CBD" && b.Line == null; T.ClearStops(a); bool keep = L(c) == "CBD" && a.Orders.Count == 0 && T.Lines.Count == 1; T.LeaveLine(c); bool gone = T.Lines.Count == 0;
			T2.Load(System.Text.Json.JsonSerializer.Deserialize<SaveData>("{}").Trains ?? new()); Check(both && saved && alone && keep && gone, $"lines: a change on one train counts for all, and each goes on to its own next stop {both}; saved with name, colour and trains {saved}; off the line it has its own stops {alone}, no stops for one leaves the others theirs {keep}; without trains the line is gone {gone}");
		}
		{
			// a train never waits for its line while another waits for it
			var (n, T) = RingLine(1500, 0.05f, 0.5f); for (int i = 0; i < 5; i++) { var p = TrackGeo.Point(n.Segs[2 + i * 2], 30); var t = T.Add(new Vector3(p.x, 300, p.z), 0); if (t != null && t.Head.Dir * t.Rev < 0) t.Rev = -t.Rev; }
			var A = T.List[0]; foreach (var s in n.Stations) T.AddStop(A, s); var l = T.NewLine(A); foreach (var t in T.List.Skip(1)) T.Join(t, l); int bad = 0; float stand = 0; var st = T.List.ToDictionary(t => t.Id, _ => 0f); for (int i = 0; i < 30000; i++) { var h = T.List.ToDictionary(t => t.Id, t => t.HoldT); T.Step(0.1); foreach (var t in T.List) { if (t.HoldT > h[t.Id] + 0.05f && T.List.Any(o => o.Status.StartsWith("Waiting") && o.RedT > 5 && o.WaitFor?.Contains(t.Id) == true && o != t)) bad++; st[t.Id] = MathF.Abs(t.V) < 0.1f ? st[t.Id] + 0.1f : 0; stand = MathF.Max(stand, st[t.Id]); } }
			Check(bad <= 5 && stand < 240, $"lines: a full ring of {T.List.Count} trains keeps moving: {bad} steps waited in another's way, longest stand {stand:0} s");
		}
		// in the game: a new line with a press, the second train on it with a press; the map shows both lines side by side
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); int speed0 = Clock.Speed; var N = World.Net; var TR = World.Trains; var M = World.Money; double cash0 = M.Cash, loan0 = M.Loan;
		var trains0 = TR.List.ToList(); TR.List.Clear(); var had = N.Stations.ToList(); N.Stations.Clear(); Clock.Speed = 0; Guide = false; Pad.Active = false; win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); ui.CloseCard();
		var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); var ss = new List<Station>(); foreach (float d in new[] { 0f, 170f, 340f }) { var w = N.Advance(line, line.L * 0.5f, 1, d); if (w.blocked) w = N.Advance(line, line.L * 0.5f, -1, d); ss.Add(N.PlaceStation(new Station { Seg = w.seg.Id, T = w.t, Len = 44 })); }
		var t1 = TR.AddAt(ss[0], 1, null, out _); var t2 = TR.AddAt(ss[1], 1, null, out _); var t3 = TR.AddAt(ss[2], 1, null, out _); foreach (var s in ss) TR.AddStop(t1, s); await Frames(3);
		async System.Threading.Tasks.Task Click(string words) { var p = ui.CardNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == words)?.GetGlobalRect().GetCenter() ?? new Vector2(-1, -1); Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p }); await Frames(2); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(2); } }
		ui.StartOrders(t1); await Frames(3); await Click("New line"); bool made = t1.Line?.No == 1 && ui.OrdersSay.Contains("Line 1 · 1 train"); ui.StartOrders(t2); await Frames(3); await Click("1"); bool joined = t2.Line == t1.Line && t2.Orders.Count == 3 && ui.OrdersSay.Contains("Line 1 · 2 trains"); await Click("1"); joined &= t2.Line == null && t2.Orders.Count == 3; ui.OnKey(new InputEventKey { Keycode = Key.Key1, Pressed = true }); joined &= t2.Line == t1.Line;
		ui.StartOrders(t3); ui.OnKey(new InputEventKey { Keycode = Key.N, Pressed = true }); bool two = t3.Line == null; TR.AddStop(t3, ss[0]); TR.AddStop(t3, ss[1]); ui.OnKey(new InputEventKey { Keycode = Key.N, Pressed = true }); bool nine = t3.Line?.No == 2; ui.OnKey(new InputEventKey { Keycode = Key.Key7, Pressed = true }); nine &= t3.Line?.No == 2;
		Check(made && joined && two && nine, $"lines: \"New line\" makes one {made}; its number puts a train on it, again takes it off, and the key does the same {joined}; with too few stops it isn't made {two}; the second is line 2 {nine}");
		Pad.Active = true; ui.OrdersPad(JoyButton.Back); await Frames(2); var pick = ui.SheetNode?.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().FirstOrDefault(o => o.ItemCount > 2 && o.GetItemText(0) == "None"); bool pads = pick != null && pick.FocusMode == Control.FocusModeEnum.All; pick?.EmitSignal(OptionButton.SignalName.ItemSelected, 1); await Frames(2); pads &= t3.Line == t1.Line && ui.SheetOpen; TR.LeaveLine(t3); TR.ClearStops(t3); TR.AddStop(t3, ss[0]); TR.AddStop(t3, ss[1]); TR.NewLine(t3); Pad.Active = false;
		Check(pads, $"lines: with the pad the line is chosen under Times, speed, line {pads}");
		ui.CloseSheet(); ui.CloseCard(); ui.ShowMap(); for (ulong u = Time.GetTicksMsec(); ui.MapNow.LinesDrawn == 0 && Time.GetTicksMsec() - u < 3000;) await Frames(3); int drawn = ui.MapNow.LinesDrawn, beside = ui.MapNow.LinesBeside; TR.LeaveLine(t3); for (ulong u = Time.GetTicksMsec(); ui.MapNow.LinesDrawn != 1 && Time.GetTicksMsec() - u < 3000;) await Frames(3); int after = ui.MapNow.LinesDrawn;
		Check(drawn == 2 && beside > 0 && after == 1, $"lines: the map draws {drawn} lines, {beside} pieces of track with both side by side; one train off its line: {after}"); ui.CloseSheet();
		TR.List.Clear(); N.Stations.Clear(); N.Stations.AddRange(had); TR.List.AddRange(trains0); N.RaiseChanged(); undoLine(); M.Cash = cash0; M.Loan = loan0; M.Baseline(N, TR); Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; ui.Visible = vis0; ui.Rebuild(); Clock.Speed = speed0; Cam.Follow = null; Cam.Goal = null; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; await Frames(2);
	}
}
