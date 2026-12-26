using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Trein;

// Plan step RW8: a new player in a new world, by mouse and keys or by pad, only with what the hands can do (--play=new,mouse|pad[,sheet.png]; self-test "player"): the first line by the first steps, stations, a train, a branch to a third village,
// a passing loop, a tunnel, a bridge, three trains on one network. After each action it looks whether the game gave a sign; the money is what a new game gives.
public partial class Main
{
	class NewPlayer
	{
		public Main M; public bool Pad; public readonly List<string> Mute = new(), Told = new(); public int Acts; public bool Shots;
		BuildTool B => M.Builder; Ui U => M.ui; TrackNet N => M.World.Net;
		string Sign() => $"{M.Audio.Now?.Key}|{M.Audio.Paused}|{M.Audio.Loading}|{Settings.D.MusicOff.Count}|{B.Active}|{B.Tool}|{B.Branch}|{B.Remove}|{B.Busy}|{B.Info}|{B.Plan?.Msg}|{B.Plan?.Pieces?.Count}|{U.SheetTitle}|{U.Selected?.Id}|{U.Messages.Count}|{(U.Messages.Count > 0 ? U.Messages[^1].Item2 : "")}|{N.Segs.Count}|{N.Stations.Count}|{N.Signals.Count}|{M.World.Trains.List.Count}|{M.Clock.Speed}|{U.OrdersSay}|{U.InBar}|{U.BarNow?.Text}|{B.Prefer}|{B.ParSide}|{B.SG?.Seg}|{B.SG?.T:0}|{B.SG?.Side}|{B.ParA?.t}|{(M.Cam.Goal == null ? M.Cam.Target : Vector3.Up)}";
		async Task Do(string what, Func<Task> act) { Acts++; string was = Sign(); await act(); for (int i = 0; i < 40 && Sign() == was; i++) await M.Frames(1); if (Sign() == was) { Mute.Add(what); Log.Info($"player: MUTE {what}: {was}"); } }
		public Task Key(Key k) => Do($"key {k}", async () => { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); await M.Frames(2); } });
		public Task Btn(JoyButton j) => Do($"button {j}", async () => { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await M.Frames(d && DisplayServer.GetName() != "headless" ? 1 : 3); } });
		public Task Press(Key k, JoyButton j) => Pad ? Btn(j) : Key(k);
		public async Task Click(Vector2 p, string what = "click") => await Do(what, async () => { Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = new Vector2(9, 9) }); await M.Frames(2); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await M.Frames(2); } });
		/// goes there with the view, and takes what lies in the middle
		public async Task At(Vector3 w, float dist = 260)
		{
			var C = M.Cam; C.Follow = null; C.Goal = null; C.Target = w; C.Dist = dist; C.Pitch = 0.95f; await M.Frames(12); var p = C.Unproject(w); if (Pad) await Btn(JoyButton.A); else await Click(p, $"click with {B.Tool}");
		}
		public async Task Tool(BuildTool.Mode m, Key k) { if (!B.Active) await Press(Godot.Key.B, JoyButton.Back); if (!Pad) { if (B.Tool != m || B.Branch || B.Remove) await Key(k); return; } for (int i = 0; i < 9 && (B.Tool != m || B.Branch || B.Remove); i++) await Btn(JoyButton.RightStick); }
		public Task Ok() => Press(Godot.Key.Enter, JoyButton.X);
		public Task Leave() => B.Active ? Press(Godot.Key.B, JoyButton.Back) : Task.CompletedTask;
		public async Task Wait() { for (ulong t = Time.GetTicksMsec(); B.Busy && Time.GetTicksMsec() - t < 60000;) await M.Frames(3); await M.Frames(2); }
		public Button Find(string words) => M.GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.StartsWith(words));
		/// a choice in the bar: its button, or with the pad D-pad up, right until it is lit, A, B
		public async Task Pick(string words)
		{
			if (!Pad) { if (Find(words) is { } x) await Click(x.GetGlobalRect().GetCenter(), words); return; }
			if (!U.InBar) await Btn(JoyButton.DpadUp); for (int i = 0; i < 16 && U.BarNow?.Text.StartsWith(words) == false; i++) await Btn(JoyButton.DpadRight); if (U.BarNow?.Text.StartsWith(words) == true) await Btn(JoyButton.A); if (U.InBar) await Btn(JoyButton.B);
		}
		public void Say(string s) { Told.Add(s); Log.Info("player: " + s); }
	}

	static Vector2 By(Village v, Vector2 to, float off = 45) { var c = new Vector2(v.X, v.Z); return c + (to - c).Normalized() * (v.R + off); }

	async Task<(bool ok, NewPlayer p)> PlayNew(bool pad)
	{
		var W = World; var P = new NewPlayer { M = this, Pad = pad }; var net = W.Net; var T = W.Trains; bool ok = true; Pad.Active = pad; ui.Visible = true; ui.ShowHud(true); Guide = true; ui.GuideSoon(); await Frames(10); double cash0 = W.Money.Cash;
		bool Must(bool c, string what) { P.Say((c ? "ok   " : "FAIL ") + what); ok &= c; return c; } string Eur() => $"€ {Money.F(W.Money.Cash)}{(W.Money.Loan > 0 ? $" (loan {Money.F(W.Money.Loan)})" : "")}";
		ulong tw = Time.GetTicksMsec(); while (ui.GuideVillages == null && Time.GetTicksMsec() - tw < 60000) await Frames(3); await Frames(3); Log.Info($"player: pair after {(Time.GetTicksMsec() - tw) / 1000f:0.0} s"); await P.Press(Key.H, JoyButton.LeftStick); var (a, b) = ui.GuideVillages ?? default; if (!Must(a != null, $"the first steps: \"{ui.GuideText}\"")) return (false, P); var ca = new Vector2(a.X, a.Z); var cb = new Vector2(b.X, b.Z);

		// a picture of a step, when it is drawn
		bool drawn = DisplayServer.GetName() != "headless"; async Task Snap(string name, Vector3? at = null, float dist = 300) { if (!drawn) return; if (at != null) { Cam.Follow = null; Cam.Goal = null; Cam.Target = at.Value; Cam.Dist = dist; Cam.Pitch = 0.5f; await Frames(4); Props.Update(Cam.World, 1, true); await Frames(40); } playShots.Add((name, GetViewport().GetTexture().GetImage())); }
		// the clock runs: every collision counts
		int hit = 0, tick = 0; string crash = ""; var past = new Queue<string>();   // (the last two minutes before a first touch, for the log)
		void Go() { T.Step(0.1); if (hit == 0 && T.List.Count > 1 && tick++ % 30 == 0) { past.Enqueue(string.Join(" | ", T.List.Select(t => { var e = T.Advance(t.Head, -t.Length).pos; return $"{t.Name} {t.Head.Sid}@{t.Head.T:0}…{e.Sid}@{e.T:0} way {t.Head.Dir * t.Rev} v{t.V:0.0} {t.Status} red {t.RedAt:0} has {string.Join(",", t.Res ?? new())}"; }))); if (past.Count > 40) past.Dequeue(); }
			foreach (var t in T.List) if (t.Bump != 0 && t.BumpAt >= 0) { if (hit++ == 0) crash = string.Join(" | ", T.List.Where(q => q == t || q.Id == t.Bump).Select(q => $"{q.Name} {q.Status}, {q.Dist:0} m run, on piece {q.Head.Sid} at {q.Head.T:0}, dir {q.Head.Dir * q.Rev}, red at {q.RedAt:0}, blocks {string.Join(",", q.Res ?? new())}")); } }
		// not enough for this: the trains earn it (minutes waited)
		string Earn(double price) { float m = 0; for (; m < 5 * 3600 && W.Money.Short(price) != null; m += 0.1f) Go(); return m > 0 ? $" (after {m / 60:0} minutes of earning)" : ""; }
		async Task<bool> Line(string name, Vector3 p, Vector3 q, string way = null, bool maybe = false)
		{
			int n0 = net.Segs.Count; await P.Tool(BuildTool.Mode.Route, Key.Key3);
			await P.At(p); await P.At(q); await P.Wait(); if (!string.IsNullOrEmpty(way) && P.Find(way) != null) { await P.Pick(way); await P.Wait(); }
			if (way == null && Builder.Plan == null && Builder.Info.Contains("Tunnels")) { await P.Press(Key.Escape, JoyButton.B); await P.Pick("Tunnels"); await P.At(p); await P.At(q); await P.Wait(); name += " (Tunnels)"; await P.Pick("Scenic"); } string say = Builder.Info; bool found = Builder.Plan?.Ok == true; string msg = Builder.Plan?.Msg ?? say; float m = 0; double price = found ? Money.PlanCost(Builder.Plan) : 0; msg += $", € {Money.F(price)}";
			if (found && W.Money.Short(price) != null) { string lab = Builder.LabelFor(Builder.Plan).Split('\n')[0]; await P.Ok(); bool kept = Builder.Plan != null; string told = ui.Messages[^1].Item2; for (; m < 3 * 3600 && W.Money.Short(price) != null; m += 0.1f) Go(); if (W.Money.Short(price) != null) found = false; msg += $" ({lab}; \"{told}\"; {m / 60:0} minutes later there is {(found ? "enough" : "still not enough")})"; if (!kept) { found = false; msg += " but the plan was gone"; } }
			if (found && playShots.Count < 3) await Snap(name); if (found) { await P.Ok(); await Frames(5); W.Money.Check(net, T); }
			if (!found && maybe) { P.Say($"no   {name}: {msg}"); return false; } return Must(found && net.Segs.Count > n0, $"{name}: {msg ?? say}; {Eur()}");
		}
		async Task<Station> Stop(Village v, int from, bool maybe = false)
		{
			var c = new Vector2(v.X, v.Z); var spots = new List<(Seg s, float t, float d)>(); foreach (var s in net.Segs.Skip(from)) for (float t = 6; t < s.L - 2; t += 30) { var q = TrackGeo.Point(s, t); spots.Add((s, t, c.DistanceTo(new(q.x, q.z)))); }
			await P.Tool(BuildTool.Mode.Station, Key.Key4); int tries = 0, n0 = net.Stations.Count; string why = "";
			string late = Earn(Money.StationCost); foreach (var (s, t, d) in spots.OrderBy(q => q.d).Take(12)) { tries++; var q = TrackGeo.Point(s, t); await P.At(new(q.x, TrackGeo.Y(s, t), q.z), 200); why += (why == "" ? "" : " / ") + Builder.Info; await P.Ok(); if (net.Stations.Count > n0) { Must(true, $"station at {v.Name} after {tries} tries, {d:0} m from its middle{late}{(tries > 1 ? $" (it said: {why})" : "")}; {Eur()}"); return net.Stations[^1]; } }
			if (maybe) P.Say($"no   station at {v.Name}: {why}"); else Must(false, $"no station at {v.Name}: {why}"); return null;
		}
		async Task<Train> Buy(Station st, int again = 0)
		{
			await P.Leave(); string late = Earn(Money.TrainPrice(5)); var f = net.StationFrame(st).Value.Origin; Cam.Goal = null; Cam.Target = f; await Frames(6); int n0 = T.List.Count; await P.Press(Key.T, JoyButton.Y); await Frames(3); string sheet = ui.SheetTitle; var bt = P.Find("+ New train here"); if (pad) { for (int i = 0; i < 14 && bt != null && !bt.HasFocus(); i++) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = true }); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = false }); await Frames(2); } await P.Btn(JoyButton.A); } else if (bt != null) await P.Click(bt.GetGlobalRect().GetCenter(), "New train here");
			await Frames(3); if (ui.SheetOpen) await P.Press(Key.Escape, JoyButton.B); W.Money.Check(net, T); if (T.List.Count == n0 && ui.Messages.LastOrDefault().Item2 is { } no && (no.StartsWith("Another train stands") || no.Contains("on its way") || no.Contains("is using the track")) && again < 40) { for (int i = 0; i < 450; i++) Go(); return await Buy(st, again + 1); } Must(T.List.Count == n0 + 1, $"train {n0 + 1} at {st.Name} ({sheet}){late}{(T.List.Count > n0 ? "" : $": \"{ui.Messages.LastOrDefault().Item2}\"")}; {Eur()}"); return T.List.Count > n0 ? T.List[^1] : null;
		}
		Vector3 G(Vector2 p) => OnGround(p);

		// (first: only what the first line would cost)
		if (OS.GetCmdlineUserArgs().Any(q => q.StartsWith("--play=") && q.EndsWith(",first"))) { await P.Tool(BuildTool.Mode.Route, Key.Key3); if (pad) { await P.Btn(JoyButton.DpadUp); await P.Btn(JoyButton.DpadRight); await P.Btn(JoyButton.DpadRight); await Snap("the bar by pad"); await P.Btn(JoyButton.B); } await P.At(G(By(a, cb))); await P.At(G(By(b, ca))); await P.Wait(); W.Money.Cash = 5000; W.Money.Loan = Money.MaxLoan - 10000; Builder.Refresh(); await Frames(20); await Snap("too dear"); double c = Money.PlanCost(Builder.Plan); return (Must(Builder.Plan?.Ok == true && c < 130000, $"FIRST {a.Name}–{b.Name} {ca.DistanceTo(cb):0} m: {Builder.Plan?.Msg ?? Builder.Info}, € {Money.F(c)}"), P); }
		// ---- the first line, as the first steps say
		int s0 = net.Segs.Count; if (!await Line($"line {a.Name}–{b.Name}", G(By(a, cb)), G(By(b, ca)))) return (false, P); ui.GuideSoon(); await Frames(3); Must(ui.GuideStep == 1, $"next step: \"{ui.GuideText}\"");
		var A = await Stop(a, s0); var B = await Stop(b, s0); if (A == null || B == null) return (false, P); ui.GuideSoon(); await Frames(3); Must(ui.GuideStep == 2, $"next step: \"{ui.GuideText}\"");
		var t1 = await Buy(A); if (t1 == null) return (false, P); var calls = new Dictionary<int, HashSet<int>>(); T.Stopped += (t, st, off, on) => { if (!calls.TryGetValue(t.Id, out var h)) calls[t.Id] = h = new(); h.Add(st.Id); };
		float sim = 0; for (; sim < 1500 && !(t1.Earned > 0); sim += 0.1f) Go(); ui.GuideSoon(); await Frames(3); Must(t1.Earned > 0 && ui.GuideStep == 4, $"first passengers after {sim / 60:0.0} minutes, € {t1.Earned:0}; \"{ui.GuideText}\"");
		// ---- a third village, from the line itself: a junction
		var line = net.Segs.Skip(s0).ToList(); int j0 = net.Junctions().Count(); Station C = null; Vector2 fork = default; float Far(Village v) => line.Min(s => { var q = TrackGeo.Point(s, s.L / 2); float d = new Vector2(q.x - v.X, q.z - v.Z).Length(); for (int k = 1; k < 20; k++) if (TrackGeo.Water0(q.x + (v.X - q.x) * k / 20, q.z + (v.Z - q.z) * k / 20).presence > 0) d += 400; return d; });
		foreach (var c3 in W.Villages.List.Where(v => v != a && v != b && v.Ready).OrderBy(Far).Take(6))
		{
			var cc = new Vector2(c3.X, c3.Z); var spot = line.SelectMany(s => Enumerable.Range(1, 40).Select(i => (s, t: s.L * i / 41))).Where(q => net.Stations.All(z => { var f = net.StationFrame(z).Value.Origin; var w = TrackGeo.Point(q.s, q.t); return new Vector2(f.X - w.x, f.Z - w.z).Length() > 110; }) && TrackGeo.SpanAt(q.s.Spans, q.t) == null).OrderBy(q => { var w = TrackGeo.Point(q.s, q.t); return cc.DistanceTo(new(w.x, w.z)); }).ToList();
			if (!Must(spot.Count > 0, $"a free spot on the line for a junction to {c3.Name}")) return (false, P); var j = TrackGeo.Point(spot[0].s, spot[0].t); int s1 = net.Segs.Count;
			if (!await Line($"branch to {c3.Name}", new(j.x, TrackGeo.Y(spot[0].s, spot[0].t), j.z), G(By(c3, new(j.x, j.z))), maybe: true)) { P.Say("     (another village then)"); for (int i = 0; i < 3 && (Builder.Plan != null || Builder.RtA != null || Builder.Busy); i++) await P.Press(Key.Escape, JoyButton.B); continue; }
			Must(net.Junctions().Count() == j0 + 1, $"a junction there ({net.Junctions().Count()})"); fork = new(j.x, j.z); C = await Stop(c3, s1, true); if (C == null) { j0 = net.Junctions().Count(); continue; } break;
		}
		if (!Must(C != null, "a third village on the line")) return (false, P);
		// ---- a second track to pass
		int g0 = net.Signals.Count, tries2 = 0; string ps = ""; int passed = 0, jb = net.Junctions().Count(); await P.Tool(BuildTool.Mode.Parallel, Key.Key6);
		foreach (var (s, t, len) in new[] { 240f, 205f, 185f }.SelectMany(len => net.Segs.SelectMany(s => Enumerable.Range(0, (int)(s.L / 30) + 1).Select(i => (s, i * 30f + 5, len)))).ToList())
		{
			// (a stretch of 200 m a player would choose, or a shorter one that still takes a train: in the open, nothing beside it)
			if (t > s.L || tries2 >= 10 || net.SegById(s.Id) != s) continue; bool good = true; for (float d = 0; d <= len && good; d += 10) { var q = net.Advance(s, t, 1, d); good = !q.blocked && TrackGeo.SpanAt(q.seg.Spans, q.t) == null; var w = TrackGeo.Point(q.seg, q.t); good &= net.Stations.All(z => net.StationFrame(z).Value.Origin is var f && new Vector2(f.X - w.x, f.Z - w.z).Length() > 90) && net.Junctions().All(z => new Vector2(z.X - w.x, z.Z - w.z).Length() > 30) && net.Signals.All(z => TrackGeo.Point(net.SegById(z.Seg), z.T) is var o && new Vector2(o.x - w.x, o.z - w.z).Length() > 30); }
			if (!good) continue; tries2++; foreach (float d in new[] { 10f, len - 10 }) { var q = net.Advance(s, t, 1, d); var w = TrackGeo.Point(q.seg, q.t); await P.At(new(w.x, TrackGeo.Y(q.seg, q.t), w.z), 200); }
			ps += (ps == "" ? "" : " / ") + Builder.Info; if (Builder.Par?.Plan?.Ok != true && P.Find("⇅") != null) { await P.Pick("⇅"); ps += " → " + Builder.Info; } bool Short(out float more) { more = 0; if (Builder.Par?.Plan is not { Ok: true } sp || !sp.Msg.StartsWith("Too short for")) return false; more = float.Parse(sp.Msg.Split("make it ")[1].Split(' ')[0]); return true; }
			// (it says how much longer it must be: click that much further along)
			if (Short(out float more)) { var q = net.Advance(s, t, 1, len - 10 + more + 5); if (!q.blocked) { var w = TrackGeo.Point(q.seg, q.t); await P.At(new(w.x, TrackGeo.Y(q.seg, q.t), w.z), 200); ps += " → longer: " + Builder.Info; } }
			if (Short(out _)) { ps += " (another place then)"; await P.Press(Key.Escape, JoyButton.B); continue; } if (Builder.Par?.Plan is { Ok: true } pp) ps += Earn(Money.PlanCost(pp)); await P.Ok(); await Frames(3); if (net.Junctions().Count() >= jb + 2) { passed++; jb = net.Junctions().Count(); ps += " ✓"; if (passed == 2) break; continue; } await P.Press(Key.Escape, JoyButton.B); P.Say($"     after a refused loop: {Builder.Active} {Builder.Tool} {ui.SheetTitle} \"{Builder.Info}\"");
		}
		int want3 = passed + 1; Must(passed is 1 or 2, $"{passed} passing loops after {tries2} tries: {ps} → {Builder.Info}, {net.Signals.Count - g0} signals; {Eur()}");
		// what stands where, when it goes wrong
		void Dump(string why)
		{ if (hit > 0) foreach (var l in past) Log.Info("BEFORE " + l);
			string Pt(Seg g, float t) { var q = TrackGeo.Point(g, t); return $"{q.x:0},{q.z:0}"; }
			P.Say($"DUMP {why}"); foreach (var g in net.Segs) P.Say($"DUMP seg {g.Id} {g.A}>{g.B} {g.L:0} m: {Pt(g, 0)} to {Pt(g, g.L)}; stations {string.Join(" ", net.Stations.Where(z => z.Seg == g.Id).Select(z => $"{z.Name}@{z.T:0}"))}; signals {string.Join(" ", net.Signals.Where(z => z.Seg == g.Id).OrderBy(z => z.T).Select(z => $"{z.T:0}({z.Dir})"))}; blocks {string.Join(",", net.BlocksOn(g.Id))}");
			foreach (var j in net.Junctions()) P.Say($"DUMP points {j.Id}: trunk {net.Junction(j.Id).Trunk.Id}, branches {string.Join(",", net.Junction(j.Id).Branches.Select(q => q.Id))}");
			foreach (var t in T.List) P.Say($"DUMP {t.Name} {t.Status}: seg {t.Head.Sid} at {t.Head.T:0} dir {t.Head.Dir} rev {t.Rev} L {t.Length:0}, to {T.Dest(t)?.Name}, last {t.LastStation}, waits {(t.WaitFor == null ? "" : string.Join(",", t.WaitFor))} for {t.RedT:0} s");
		}
		// ---- signals before the junction to the third village, one on each side of it, for the trains that come to it
		var jn = net.Junctions().OrderBy(z => new Vector2(z.X - fork.X, z.Z - fork.Y).Length()).First(); int placed = 0, wrong = 0; await P.Tool(BuildTool.Mode.Signal, Key.Key5);
		foreach (var br in net.Junction(jn.Id).Branches.Append(net.Junction(jn.Id).Trunk).ToList())
		{
			// (a signal for trains that come to the points may be there already: from the loop beside it)
			bool atA = br.A == jn.Id; (Seg seg, float t, int dir, bool blocked) On(float d) => net.Advance(br, atA ? 0 : br.L, atA ? 1 : -1, d); bool there = false; float free = -1; int n0 = net.Signals.Count;
			for (float d = 12; d < 130; d += 3) { var o = On(d); if (o.blocked) break; var g = net.Signals.Where(g => g.Seg == o.seg.Id && MathF.Abs(g.T - o.t) < 2).ToList(); if (g.Any(x => x.Dir == 0 || x.Dir == -o.dir)) there = true; }
			if (there) continue; foreach (float d in new[] { 60f, 45, 80, 30, 100 }) { var o = On(d); var c = TrackGeo.Point(o.seg, o.t); if (!o.blocked && net.Signals.All(g => TrackGeo.Point(net.SegById(g.Seg), g.T) is var z && new Vector2(z.x - c.x, z.z - c.z).Length() > 14)) { free = d; break; } }
			if (free < 0) { wrong++; continue; } var q = On(free); int want = -q.dir; var w = TrackGeo.Point(q.seg, q.t); await P.At(new(w.x, TrackGeo.Y(q.seg, q.t), w.z), 160); if (net.Signals.Count == n0) { P.Say($"     no signal: {Builder.Tool} {Builder.Info}"); wrong++; continue; } placed++;
			if (net.Signals[^1].Dir != want) { await P.At(new(w.x, TrackGeo.Y(q.seg, q.t), w.z), 160); if (net.Signals[^1].Dir != want) wrong++; }
		}
		Must(wrong == 0 && placed > 0, $"{placed} signals before the junction, {wrong} not as wanted: {Builder.Info}");
		// ---- three trains, or two where the line has room for one passing loop only: with a third one there it is full, and they wait for each other
		var t2 = await Buy(B); var t3 = C != null && want3 == 3 ? await Buy(C) : null; calls.Clear(); var stand = new Dictionary<Train, float>(); float worst = 0; string who = "";
		long mem0 = (long)OS.GetStaticMemoryUsage(), rss0 = System.Environment.WorkingSet, peak = 0;
		for (int i = 0; i < 36000; i++) { if (i % 600 == 0) { await Frames(1); peak = Math.Max(peak, System.Environment.WorkingSet); } Go(); foreach (var t in T.List) { stand[t] = t.V == 0 && !t.Arrived ? stand.GetValueOrDefault(t) + 0.1f : 0; if (stand[t] > worst) { worst = stand[t]; who = $"{t.Name} at {i / 600f:0.0} min: {t.Status}"; } } }
		P.Say($"     memory in that hour: Godot {mem0 >> 20} → {(long)OS.GetStaticMemoryUsage() >> 20} MB, all {rss0 >> 20} → {System.Environment.WorkingSet >> 20} MB, at most {peak >> 20}");
		Must(T.List.Count == want3 && T.List.All(t => calls.TryGetValue(t.Id, out var h) && h.Count >= 2) && calls.Values.SelectMany(h => h).Distinct().Count() == net.Stations.Count && worst < 600 && hit == 0, $"an hour with {T.List.Count} trains: stations called at {string.Join(", ", T.List.Select(t => calls.TryGetValue(t.Id, out var h) ? h.Count : 0))} of {net.Stations.Count}, longest stand {worst:0} s ({who}), {hit} collisions{(hit > 0 ? $" ({crash})" : "")}; earned € {T.List.Sum(t => t.Earned):0}; {Eur()}");
		if (worst >= 600 || hit > 0 || T.List.Any(t => !calls.TryGetValue(t.Id, out var h) || h.Count < 2)) Dump($"{worst:0} s {who}");
		if (T.List.Count > 0) await Snap("trains", new Vector3(fork.X, TrackGeo.Ground0(fork.X, fork.Y), fork.Y), 420);
		// ---- a tunnel and a bridge, somewhere else, with the money of a rich company: the route styles in the bar
		W.Money.Cash = 2e7; W.Money.Loan = 0; float Gy(Vector2 p) => TrackGeo.Ground0(p.X, p.Y); bool Wet(Vector2 p) => TrackGeo.Water0(p.X, p.Y).presence > 0 || W.T.Sea is { } sea && Gy(p) < sea + 1; float wide = W.T.W - 1800;
		(Vector2 a, Vector2 b, int i)? Place(Func<Vector2, Vector2, bool> good, int from)
		{
			for (int i = from; i < 30000; i++) { var r = new Random(i); var p = new Vector2((float)r.NextDouble(), (float)r.NextDouble()) * wide + new Vector2(900, 900); float an = (float)r.NextDouble() * 6.28f; var q = p + new Vector2(MathF.Cos(an), MathF.Sin(an)) * 600; if (!Wet(p) && !Wet(q) && MathF.Abs(Gy(p) - Gy(q)) < 12 && net.NearestOnTrack((p.X + q.X) / 2, (p.Y + q.Y) / 2, 500) == null && W.Villages.List.All(v => new Vector2(v.X, v.Z).DistanceTo((p + q) / 2) > 350) && good(p, q)) return (p, q, i); }
			return null;
		}
		foreach (var (what, way, good) in new (string, string, Func<Vector2, Vector2, bool>)[] { ("tunnel", "Tunnels", (p, q) => { float top = -1e9f; for (int k = 1; k < 14; k++) { var c = p.Lerp(q, k / 14f); if (Wet(c)) return false; top = Math.Max(top, Gy(c)); } return top - Math.Max(Gy(p), Gy(q)) is > 35 and < 90; }), ("bridge", "Direct", (p, q) => { int wet = 0; var side = (q - p).Orthogonal().Normalized(); for (int k = 1; k < 28; k++) { var c = p.Lerp(q, k / 28f); if (!Wet(c)) continue; wet++; if (!Wet(c + side * 50) || !Wet(c - side * 50)) wet--; } return wet is > 1 and < 14; }) })
		{
			// (the way it finds may go round the hill or the water: then another place)
			char ty = what[0]; float got = 0; int from = 0; Vector3 mid = default; bool any = false;
			for (int go = 0; go < 4 && got <= 20; go++)
			{
				if (Place(good, from) is not { } at) break; any = true; from = at.i + 1; int n1 = net.Segs.Count; await P.Tool(BuildTool.Mode.Route, Key.Key3); await P.Pick(way); if (!await Line($"a route with a {what} ({way})", G(at.a), G(at.b), "")) break;
				got = net.Segs.Skip(n1).Sum(s => (s.Spans ?? new()).Where(x => x.Type == ty).Sum(x => x.T1 - x.T0)); mid = G((at.a + at.b) / 2); await P.Tool(BuildTool.Mode.Route, Key.Key3); await P.Pick("Scenic");
			}
			if (!any) { P.Say($"no   place for a {what} in this world"); continue; } Must(got > 20, $"{got:0} m of {what} in it"); await Snap(what, mid, 420);
		}
		Must(P.Mute.Count == 0, $"{P.Acts} actions, without a sign: {(P.Mute.Count == 0 ? "none" : string.Join(", ", P.Mute))}"); return (ok, P);
	}
}
