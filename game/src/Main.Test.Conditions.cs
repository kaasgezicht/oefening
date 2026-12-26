using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "conditions" (plan step G3): what a train waits for at a stop (rail/Conditions.cs), changing trains, running past small stations, and the button for it by mouse, key and pad.
public partial class Main
{
	async System.Threading.Tasks.Task TestConditions(Action<bool, string> Check)
	{
		{
			// a coach fills in seven minutes here. The time at the first stop, and how many were in when it left
			(float t, int on, string say, float red) Stand(int cond, float max, float rate = Trains.PaxRate, bool other = false)
			{
				var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 300f, 1700f }); T.Supply = _ => (rate, 150); var t = T.Add(new Vector3(100, 0, 0), 1); T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[1]); T.SetCond(t, 0, cond); T.SetWait(t, max); foreach (var s in n.Stations) T.Waiting[s.Id] = 0;
				for (int i = 0; i < 4000 && !(t.Arrived && t.NextStation == n.Stations[0]); i++) T.Step(0.1); Train o = null; if (other) { o = T.Add(new Vector3(1000, 0, 0), 1); T.AddStop(o, n.Stations[0]); T.AddStop(o, n.Stations[1]); T.GoNext(o, 0); } float d = 0, red = 0; string say = ""; while (t.Arrived && d < 1000) { if (o != null) red = MathF.Max(red, o.RedT); T.Step(0.1); d += 0.1f; if (d is > 40 and < 40.15f) say = t.Status; } return (d, t.OnBoard, say, red);
			}
			var none = Stand(0, 180); var full = Stand(1, 600); var most = Stand(1, 120); var dead = Stand(1, 600, 0); var way = Stand(1, 600, Trains.PaxRate, true);
			Check(none.t < 32 && full.on == Veh.Seats && full.t is > 200 and < 600 && most.on < Veh.Seats && most.t is > 149 and < 152 && dead.t < 32 && way.t < full.t && way.red is > 25 and < 40 && full.say.Contains("waiting until full ("), $"conditions: until full: {full.t:0} s with {full.on} in (\"{full.say}\"), at most two minutes {most.t:0} s with {most.on}, without it {none.t:0} s, where nobody comes {dead.t:0} s, another train had to wait for it {way.red:0} s and then it left");
		}
		{
			// a goods wagon the same: until it is full, or nothing comes for it
			(float t, float load) Goods(float rate, int cond) { var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 300f, 1700f }); T.Supply = _ => (0, 0); T.GoodsSupply = _ => rate > 0 ? new() { ["grain"] = rate } : new(); var t = T.Add(new Vector3(100, 0, 0), 0); t.Veh.Add(Veh.Wagon("grain")); T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[1]); T.SetCond(t, 0, cond); T.SetWait(t, 600); for (int i = 0; i < 4000 && !t.Arrived; i++) T.Step(0.1); float d = 0; while (t.Arrived && d < 1000) { T.Step(0.1); d += 0.1f; } return (d, t.Veh[^1].Load); }
			var g = Goods(0.1f, 1); var no = Goods(0.1f, 0); var nil = Goods(0, 1); Check(g.load > Veh.WagonCap - 0.6f && g.t is > 60 and < 600 && no.load < 10 && no.t < 32 && nil.t < 32, $"conditions: a goods train leaves with {g.load:0.0} t after {g.t:0} s, without waiting {no.load:0.0} t after {no.t:0} s; where nothing comes for it {nil.t:0} s");
		}
		{
			// two trains meet at B: from A one gets to D by changing there
			(double far, int met, int calls, int off, float stand, int miss, double earned) Meet(int cond)
			{
				var (n, T) = PassingLine(2400, new[] { (900f, 1300f) }, new[] { 300f, 1100f, 2100f }, true, 6);
				var end = n.Nodes.OrderBy(q => -q.X).First(); var beg = n.Nodes.OrderBy(q => q.X).First(); Piece P(float x, float z, float h, float k, float l) => new() { X0 = x, Z0 = z, H0 = h, K = k, L = l, Y0 = 300, Y1 = 300 }; n.AddPieces(end, new List<Piece> { P(2400, 0, 0, -1 / 300f, Mathf.Pi * 300), P(2400, -600, -Mathf.Pi, 0, 2400), P(0, -600, -Mathf.Pi, -1 / 300f, Mathf.Pi * 300) }, beg, pushUndo: false);
				T.Supply = _ => (0.02f, 150); var (A, B, D) = (n.Stations[0], n.Stations[1], n.Stations[2]); var side = n.Segs.Where(s => s.K == 0 && s.L > 100 && TrackGeo.Point(s, s.L / 2) is var q && MathF.Abs(q.z) > 3).First(); var B2 = new Station { Id = n.NextId++, Seg = side.Id, T = side.L / 2, Len = B.Len, TwinOf = B.Id, Name = B.Name }; n.Stations.Add(B2); n.ClearRouting();
				var a = T.Add(new Vector3(500, 300, 0), 1); var d = T.Add(new Vector3(1800, 300, 0), 1); foreach (var t in new[] { a, d }) { if (t.Head.Dir * t.Rev < 0) t.Rev = -t.Rev; t.AutoKmh = 80; } foreach (var g in n.Segs.ToList()) if (g.L > 700) for (float x = 200; x < g.L - 100; x += 300) n.Signals.Add(new Signal { Id = n.NextId++, Seg = g.Id, T = x, Dir = 1 }); n.ClearRouting(); T.AddStop(a, A); T.AddStop(a, B); T.AddStop(d, D); T.AddStop(d, B2); T.SetCond(a, 1, cond); T.SetWait(a, 300); T.SetCond(d, 1, cond); T.SetWait(d, 300);  int met = 0, calls = 0, off = 0; T.Changed += (_, k) => off += k; double far = 0; int miss = 0; float stand = 0, now = 0; T.Stopped += (t, s, o, i) => { if (s == D) far += o; }; bool was = false, m = false;
				for (int i = 0; i < 24000; i++) { T.Step(0.1); if (a.Arrived && !was && a.NextStation == B) { calls++; m = false; } m |= a.Met; if (!a.Arrived && was && a.LastStation == B.Id) { if (m) met++; } was = a.Arrived; now = a.V == 0 && !a.Arrived ? now + 0.1f : 0; stand = MathF.Max(stand, now); } miss = T.Changing(B); return (far, met, calls, off, stand, miss, a.Earned + d.Earned);
			}
			var on = Meet(2); var none = Meet(0); Check(on.calls >= 4 && on.met >= on.calls - 2 && on.off > 20 && none.off == 0 && on.earned > none.earned * 1.02 && on.stand < 120, $"conditions: {on.met} of {on.calls} times it met the other train; {on.off} passengers changed ({on.miss} still wait there), together they earned {on.earned:0} against {none.earned:0}; without it {none.off} changed in {none.calls} calls; longest stand {on.stand:0} s, without {none.stand:0} s");
		}
		{
			// shared by a line, kept with the stop, saved; an older save has none; who can't get there any more gets off
			var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 60f, 700f, 1300f, 1940f }); var S = n.Stations; var a = T.Add(new Vector3(300, 0, 0), 1); var b = T.Add(new Vector3(1600, 0, 0), 1); foreach (var s in S) T.AddStop(a, s); var l = T.NewLine(a); T.Join(b, l); T.SetCond(b, 1, 1); T.SetCond(a, 2, 2); T.SetWait(a, 240); T.MoveStop(b, 1, -1);
			bool same = Trains.Cond(a, S[1].Id) == 1 && Trains.Cond(b, S[2].Id) == 2 && b.WaitMax == 240; string js = Saves.ToJson(new SaveData { Trains = T.Save() }); var T2 = new Trains(n); T2.Load(Saves.FromJson(js).Trains); T2.SetCond(T2.List[1], 3, 1); bool saved = Trains.Cond(T2.List[0], S[1].Id) == 1 && Trains.Cond(T2.List[0], S[3].Id) == 1 && T2.List[1].WaitMax == 240;
			var o = System.Text.Json.Nodes.JsonNode.Parse(js); foreach (var t in o["Trains"].AsArray()) { t.AsObject().Remove("Conds"); t.AsObject().Remove("WaitMax"); } T2.Load(Saves.FromJson(o.ToJsonString()).Trains); bool old = T2.List.All(t => t.Conds.Count == 0 && t.WaitMax == 180);
			T.LeaveLine(b); T.SetCond(b, 0, 0); bool own = Trains.Cond(a, S[1].Id) == 1 && Trains.Cond(b, S[1].Id) == 0; T.DropStop(a, a.Orders.IndexOf(S[1].Id)); T.AddStop(a, S[1]); own &= Trains.Cond(a, S[1].Id) == 0;
			Check(same && saved && old && own, $"conditions: the line's trains share them {same}, saved {saved}, an older save has none {old}; off the line it has its own, a stop taken off loses its {own}");
			var (n2, U) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 60f, 700f, 1300f, 1940f }); var c = U.Add(new Vector3(300, 0, 0), 1); U.AddStop(c, n2.Stations[0]); U.AddStop(c, n2.Stations[1]); c.Pax.Add(new Pax { From = n2.Stations[0].Id, Dest = n2.Stations[3].Id, N = 40, T0 = 0 }); for (int i = 0; i < 6000; i++) U.Step(0.1); Check(!c.Pax.Any(p => p.Dest == n2.Stations[3].Id), "conditions: passengers for a stop that is off the list get off instead of riding round for ever");
		}
		{
			// an express runs past the small stations at its full speed
			var (n, T) = PassingLine(3000, new[] { (1300f, 1700f) }, new[] { 60f, 700f, 1100f, 2940f }); var t = T.Add(new Vector3(300, 0, 0), 1); t.AutoKmh = 80; T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[3]); var pass = T.Passes(t, T.Round(t).line); float slow = 999; bool at = false; for (int i = 0; i < 8000; i++) { T.Step(0.1); float x = t.Pose[0].Origin.X; if (t.LastStation == n.Stations[0].Id && x is > 650 and < 1150) slow = MathF.Min(slow, MathF.Abs(t.V) * 3.6f); at |= t.Arrived && (t.NextStation == n.Stations[1] || t.NextStation == n.Stations[2]); }
			Check(pass.Count == 2 && pass.Contains(n.Stations[1]) && pass.Contains(n.Stations[2]) && !at && slow is > 70 and < 200, $"conditions: an express passes {pass.Count} small stations at {slow:0} km/h or more");
		}
		// in the game, by mouse, key and pad
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); int speed0 = Clock.Speed; var N = World.Net; var TR = World.Trains; var M = World.Money; double cash0 = M.Cash, loan0 = M.Loan;
		var trains0 = TR.List.ToList(); TR.List.Clear(); var had = N.Stations.ToList(); N.Stations.Clear(); Clock.Speed = 0; Guide = false; Pad.Active = false; win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); ui.CloseCard();
		var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); var ss = new List<Station>(); foreach (float d in new[] { 0f, 170f, 340f }) { var w = N.Advance(line, line.L * 0.5f, 1, d); if (w.blocked) w = N.Advance(line, line.L * 0.5f, -1, d); ss.Add(N.PlaceStation(new Station { Seg = w.seg.Id, T = w.t, Len = 44 })); }
		var t1 = TR.AddAt(ss[0], 1, null, out _); TR.AddStop(t1, ss[0]); TR.AddStop(t1, ss[2]); await Frames(3); int C(int i) => Trains.Cond(t1, t1.Orders[i]);
		async System.Threading.Tasks.Task Click(string words) { var p = ui.CardNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith(words))?.GetGlobalRect().GetCenter() ?? new Vector2(-1, -1); Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p }); await Frames(2); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(2); } }
		ui.StartOrders(t1); await Frames(4); bool says = ui.OrdersSay.Contains($"Passes {ss[1].Name} without stopping"); ui.Messages.Clear(); await Click("Leaves when loaded"); bool mouse = C(1) == 1 && C(0) == 0 && ui.OrdersSay.Contains("Waits until full") && ui.Messages.Any(q => q.Item2.StartsWith("It waits here until it is full")); await Click("Waits until full"); mouse &= C(1) == 2; await Click("Waits for a train"); mouse &= C(1) == 0;
		foreach (var k in new[] { Key.Pageup, Key.C }) ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); bool key = C(0) == 1 && C(1) == 0; foreach (var k in new[] { Key.Pagedown }) ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); key &= ui.OrdersSay.Contains($"1. {ss[0].Name} · until full");
		Pad.Active = true; ui.OrdersPad(JoyButton.Back); await Frames(2); var pick = ui.SheetNode?.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().FirstOrDefault(o => o.ItemCount == 3 && o.GetItemText(1) == Trains.CondSays[1]); bool pads = pick != null && pick.FocusMode == Control.FocusModeEnum.All; pick?.EmitSignal(OptionButton.SignalName.ItemSelected, 2); await Frames(2); pads &= C(1) == 2; Pad.Active = false;
		Check(says && mouse && key && pads, $"conditions: what it runs past is in the panel {says}; the button goes round the three, with a message, by mouse {mouse}, C does the same and the list shows it {key}; by pad under Times, speed, line {pads}");
		ui.CloseSheet(); ui.CloseCard(); TR.List.Clear(); N.Stations.Clear(); N.Stations.AddRange(had); TR.List.AddRange(trains0); N.RaiseChanged(); undoLine(); M.Cash = cash0; M.Loan = loan0; M.Baseline(N, TR); Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; ui.Visible = vis0; ui.Rebuild(); Clock.Speed = speed0; Cam.Follow = null; Cam.Goal = null; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; await Frames(2);
	}
}
