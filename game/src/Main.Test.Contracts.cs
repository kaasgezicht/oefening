using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB6, contracts: the scenario --build=contract --view=whale|cut|free|piers|look|wagon|air|crate|sheet|have|village|quay and the self-test "contracts".
public partial class Main
{
	/// a bridge of 200 m over deeper water near this harbour, for the inspector; gives back how to take it away
	Action SeaBridge(Coast.Harbour h)
	{
		var T = World.T; var C = World.Coast; var b = World.Sub.Berth(h).Value; (float x, float z, float a, float s)? best = null;
		for (int i = 0; i < 24; i++) for (float d = 350; d < 1300; d += 50) for (int k = 0; k < 6; k++)
				{
					float x = b.X + MathF.Cos(i * MathF.Tau / 24) * d, z = b.Y + MathF.Sin(i * MathF.Tau / 24) * d, a = k * MathF.PI / 6, sum = 0; bool ok = true; for (int u = -5; u <= 5 && ok; u++) { float px = x + MathF.Cos(a) * u * 20, pz = z + MathF.Sin(a) * u * 20; ok = px > 200 && pz > 200 && px < T.W - 200 && pz < T.W - 200; if (!ok) break; float dp = C.Level - T.SampleH(px, pz); ok = dp is > 12 and < 42; sum += dp; } for (int u = 1; u < 16 && ok; u++) ok = C.Level - T.SampleH(Mathf.Lerp(b.X, x, u / 16f), Mathf.Lerp(b.Y, z, u / 16f)) > 5; if (ok && World.Net.NearestOnTrack(x, z, 160) == null && (best == null || sum > best.Value.s)) best = (x, z, a, sum);
				}
		if (best is not { } o) return null; float cx = MathF.Cos(o.a), cz = MathF.Sin(o.a), y = C.Level + 9; var made = World.Net.AddPieces(null, new List<Piece> { new() { X0 = o.x - cx * 100, Z0 = o.z - cz * 100, H0 = o.a, L = 200, Y0 = y, Y1 = y, Spans = new() { new Span { T0 = 0, T1 = 200, Type = 'b', Style = 0 } } } }); World.Money.Baseline(World.Net, World.Trains); var mine = World.Net.Segs.Where(s => MathF.Abs(s.X0 - (o.x - cx * 100)) < 1 && MathF.Abs(s.Z0 - (o.z - cz * 100)) < 1).ToList(); return () => { foreach (var s in mine) if (World.Net.Segs.Contains(s)) World.Net.RemoveSeg(s.Id); World.Net.RaiseChanged(); World.Money.Baseline(World.Net, World.Trains); };
	}
	/// the next contract of a kind on offer here
	Contracts.Job JobOf(string kind, Coast.Harbour h) { var J = World.Contracts; for (int i = 0; i < 60; i++) { if (J.Offers(h).Find(m => m.Kind == kind) is { } m) return m; J.Round++; } return null; }

	async System.Threading.Tasks.Task ContractScene()
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}="))?[(n.Length + 3)..]; string view = A("view") ?? "whale"; float F(string n, float d) => A(n) is { } v ? float.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : d; CloseBuild(); var S = World.Sub; var D = World.Dive; var J = World.Contracts; World.Fires?.List.Clear(); ui.ShowHud(true); Clock.Speed = 1; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw"; Settings.D.SeaMonsters = 0;
		World.Store.Owned.Add("sub"); World.UnderView.AtOnce = true; var c = Cam.Target; var h = S.Near(c.X, c.Z); if (view is "piers" or "look" or "sheet") SeaBridge(h); await Frames(5);
		if (view == "village") { ui.ShowVillage(h.V); await Frames(20); return; } if (view == "sheet") { JobOf("piers", h); ui.ShowJobs(h); await Frames(20); return; }
		string kind = view switch { "piers" or "look" => "piers", "wagon" or "air" => "wagon", "crate" => "cargo", _ => "whale" }; if (view == "quay") { ui.TakeSub(h); await Frames(30); return; }
		var m = JobOf(kind, h); if (m == null) { Log.Info("contract: none of this kind"); return; } J.Accept(m); if (view == "have") { ui.ShowJobs(h); await Frames(20); return; } ui.TakeSub(h); await Frames(3); float cc = MathF.Cos(m.Rot), n = MathF.Sin(m.Rot); void PutAt(float u, float v, float up, float turn = 0) => S.Put(m.X + cc * u - n * v, m.Z + n * u + cc * v, m.Y + up, m.Rot + turn);
		if (kind == "piers") { var p = m.P[0]; var o = World.Net.Segs[^1]; float a = o.H0, sd = new Vector2(-MathF.Sin(a), MathF.Cos(a)).Dot(new Vector2(p.X - o.X0, p.Z - o.Z0)) > 0 ? 1 : -1; S.Put(p.X - MathF.Cos(a) * 9 - MathF.Sin(a) * sd * 4, p.Z - MathF.Sin(a) * 9 + MathF.Cos(a) * sd * 4, p.Y + 0.5f, a - 0.25f * sd); if (view == "look") m.P[^1].Done = true; } else if (kind == "whale") { if (view == "whale") PutAt(-3, 15, 3, -0.4f); else { var p = m.P[1]; S.Put(p.X - 2.6f * cc, p.Z - 2.6f * n, p.Y + Sub.Keel + 3.5f, m.Rot); } } else if (kind == "wagon") { if (view == "wagon") PutAt(-9, 6, 6, -0.3f); else PutAt(-2.6f, 0, Contracts.WagonTop + Sub.Keel + 2); } else { var g = J.Goal.Value; S.Put(g.X - 5, g.Z, g.Y + 7, 0); }
		S.Lights = true; await Frames(6); ui.LookSub("free"); Cam.Dist = F("dist", kind == "whale" ? 27 : 24); Cam.Yaw = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)) + F("yaw", kind == "whale" ? -0.5f : 1.2f); Cam.Pitch = F("pitch", 0.3f); await Frames(30); if (view is "whale" or "piers" or "wagon" or "crate") { Clock.Speed = 0; return; }
		ui.HoldClaw = true; ulong t0 = Time.GetTicksMsec(); async System.Threading.Tasks.Task Until(Func<bool> q) { while (!q() && Time.GetTicksMsec() - t0 < 40000) await Frames(1); }
		if (view == "free") { foreach (var p in m.P.Skip(2)) p.Done = true; m.P[0].Done = true; m.P[1].K = 0.9f; await Until(() => J.Going.Count > 0); ui.HoldClaw = false; if (args.Any(q => q.StartsWith("--frames"))) return; await Until(() => J.Going.Count > 0 && J.Going[0].T > F("t", 4)); Clock.Speed = 0; await Frames(4); return; }
		await Until(() => J.Aim?.K > 0.6f); Clock.Speed = 0; await Frames(6);
	}

	async System.Threading.Tasks.Task TestContracts(Action<bool, string> Check)
	{
		var S = World.Sub; var D = World.Dive; var J = World.Contracts; var C = World.Coast; var T = World.T; var M = World.Money; if (J == null || C?.On != true) { Check(false, "contracts: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; double cash0 = M.Cash; string books = System.Text.Json.JsonSerializer.Serialize(M.Save(), Saves.Opt), hints0 = Settings.D.HintsSeen; var O = World.Store.Owned; var own0 = O.ToList(); var said = new List<string>(); var says = (J.Say, D.Say, S.Say); J.Say = D.Say = S.Say = said.Add; var dive0 = D.Save(); var job0 = J.Save(); int mon0 = Settings.D.SeaMonsters;
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw"; Settings.D.SeaMonsters = 0; O.Clear(); O.Add("sub"); D.Load(null); J.Load(null); await Frames(3);
		Button Bt(string t) => ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(x => x.Text.Contains(t) && !x.Disabled); Button Strip(string t) => ui.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(x => x.Text.Contains(t) && x.IsVisibleInTree()); string Words() => ui.SheetNode == null ? "" : string.Join("|", ui.SheetNode.FindChildren("*", "", true, false).Select(c => c is Label l ? l.Text : c is Button b ? b.Text : "")); bool Fits() => ui.SheetBody is ScrollContainer sc && sc.GetVScrollBar().MaxValue <= sc.Size.Y + 1; bool Said(string t) => said.Any(q => q.Contains(t)); void Press(Button b) => b?.EmitSignal(BaseButton.SignalName.Pressed);
		void Run(float s, Func<bool> until = null) { for (float t = 0; t < s && until?.Invoke() != true; t += 0.05f) { S.Hull = S.Batt = 1; S.Step(0.05f); D.Step(0.05f); } } async System.Threading.Tasks.Task<bool> Seen(Func<bool> q) { ulong t = Time.GetTicksMsec(); while (!q() && Time.GetTicksMsec() - t < 6000) await Frames(1); return q(); }
		// what is on offer: at every harbour, on many days, with every hull
		{
			int asked = 0, few = 0, deep = 0, dry = 0, poor = 0; var kinds = new HashSet<string>(); var sets = new HashSet<string>(); double lo = 1e9, hi = 0; foreach (var hull in new[] { "", "subhull2", "subhull4" }) { if (hull != "") O.Add(hull); foreach (var h in C.H.Where(q => S.Berth(q) != null).Take(5)) for (int r = 0; r < 8; r++) { J.Round = r; var L = J.Offers(h); asked++; if (L.Count is < 2 or > 3) few++; sets.Add(string.Join(",", L.Select(m => $"{m.Kind}{m.X:0}"))); foreach (var m in L) { kinds.Add(m.Kind); if (m.Deep > S.MaxDepth - 4 || m.Deep < 5) deep++; if (C.Level - T.SampleH(m.X, m.Z) < 7) dry++; if (m.Pay < 5000 || m.Pay > 26000) poor++; lo = Math.Min(lo, m.Pay); hi = Math.Max(hi, m.Pay); } } }
			J.Round = 0; O.Remove("subhull2"); O.Remove("subhull4"); Check(asked >= 24 && few == 0 && deep == 0 && dry == 0 && poor == 0 && kinds.SetEquals(new[] { "cargo", "whale", "wagon" }) && sets.Count > asked / 2, $"contracts: {asked} times asked, {few} times fewer than two or more than three; {deep} too deep for the hull, {dry} not in deep water, {poor} with odd pay (€ {Money.F(lo)} to {Money.F(hi)}); {string.Join(", ", kinds)}; without a bridge no piers; {sets.Count} different sets");
		}
		var H = S.Near(Cam.Target.X, Cam.Target.Z);
		// the sheets: village, contracts, accept, map and compass
		{
			ui.ShowVillage(H.V); await Frames(4); bool row = Words().Contains("Contracts for your submarine") && Words().Contains("on offer here"), fits = Fits(); Press(Bt("Contracts")); await Frames(4); int n = ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Count(b => b.Text == "Accept"); fits &= Fits(); bool list = n is 2 or 3; var want = J.Offers(H)[0]; Press(Bt("Accept")); await Frames(3); bool have = J.M == want && Words().Contains("Cancel it") && Fits(); var m = J.M; ui.ShowMap(); await Frames(4); bool map = ui.MapNow?.Gather().Any(i => ReferenceEquals(i.Ref, m)) == true; ui.CloseSheet();
			ui.TakeSub(H); await Frames(3); var marks = ui.CompassMarks(); bool comp = marks.Count(k => k.Auto) == 1 && marks.Any(k => k.Auto && ReferenceEquals(k.Id, m)); double was = M.Cash; bool two = !J.Accept(J.Offers(H).LastOrDefault()); double fee = J.Fee; J.Cancel(); bool off = J.M == null && Math.Abs(was - M.Cash - fee) < 1 && fee >= 1000 && !D.Sites.Any(s => s.Den == "contract"); await Frames(2); var q = Strip("Contracts"); bool quay = q != null; Press(q); await Frames(3); quay &= Bt("Accept") != null; ui.CloseSheet();
			O.Remove("sub"); ui.LeaveSub(true); ui.ShowVillage(H.V); await Frames(3); bool none = !Words().Contains("Contracts for your submarine"); ui.CloseSheet(); O.Add("sub");
			Check(row && list && fits && have && map && comp && two && off && quay && none, $"contracts: the harbour village shows them ({row}), {n} to accept, nothing scrolls ({fits}); the one you take is in the sheet ({have}), on the map ({map}) and is the compass's objective ({comp}); one at a time ({two}); cancelling costs € {Money.F(fee)} and clears it away ({off}); also from the quay ({quay}); not without a submarine ({none})");
		}
		// each kind from start to finish
		async System.Threading.Tasks.Task<bool> Taken(Contracts.Job m) { said.Clear(); ui.LeaveSub(true); if (m == null || !J.Accept(m)) return false; ui.TakeSub(H); await Frames(2); return S.On; }
		{
			var m = JobOf("cargo", H); bool ok = await Taken(m); double was = M.Cash; if (ok) { var g = J.Goal.Value; S.Put(g.X - 3, g.Z, g.Y + 6, 0); D.Look(); Run(0.5f); bool crate = D.Item0?.F.Id == "cargo"; D.Use = true; Run(6, () => D.Hold.Count > 0); D.Use = false; bool aboard = J.Aboard && J.Goal == null && ui.CompassMarks().Any(k => k.Auto && k.Kind == "anchor");
				var sv = Saves.FromJson(Saves.ToJson(Capture())); D.Load(sv.Dive); J.Load(sv.Contracts); bool kept = J.M?.Kind == "cargo" && J.Aboard && !D.Sites.Any(s => s.Den == "contract"); var pt = S.Berth(H).Value; S.Put(pt.X, pt.Y, C.Level, 0); Run(0.5f); double sum = D.Unload(); bool paid = Math.Abs(M.Cash - was - m.Pay) < 1 && J.M == null && J.Done == 1 && sum == 0 && D.Hold.Count == 0 && !D.Stock.Contains("cargo") && Said("Contract done"); Check(crate && aboard && kept && paid, $"contracts: lost cargo: the claw takes it ({crate}), then the quay calls ({aboard}); saved with it on board ({kept}); unloading pays € {Money.F(m.Pay)} ({paid})"); } else Check(false, "contracts: no cargo contract");
		}
		{
			var m = JobOf("whale", H); bool ok = await Taken(m); double was = M.Cash; if (ok) { int songs = World.Monsters.Songs, cut = 0, nets = 0; bool told = false, steady = true; S.Put(m.X + 20, m.Z, m.Y + 4, 0); await Seen(() => World.DiveView.NetParts == 4); nets = World.DiveView.NetParts; float over = 0; S.Put(m.X, m.Z, m.Y + 12, m.Rot); S.InRise = -1; Run(12); S.InRise = 0; over = S.Y - Sub.Keel - m.Y;
				foreach (var p in m.P.ToList()) { S.Put(p.X - 2.6f, p.Z, p.Y + Sub.Keel + 3, 0); Run(0.2f); if (cut == 0) { await Frames(2); told = Strip("cut the rope") != null; } D.Use = true; Run(1); steady &= J.Working && !p.Done; D.Use = false; Run(0.3f); D.Use = true; Run(3, () => p.Done); D.Use = false; if (p.Done) cut++; if (cut == 1) nets += 10 * (await Seen(() => World.DiveView.NetParts == 3) ? 1 : 0); }
				bool paid = Math.Abs(M.Cash - was - m.Pay) < 1 && J.Whales == 1 && J.M == null && World.Monsters.Songs > songs && Said("Free!"); bool shows = !Said("where a wreck lies") || D.Sites.Any(s => s.Own && s.Found); bool swims = await Seen(() => World.DiveView.Freed == 1); var a0 = J.Going.Count > 0 ? J.Going[0].At : default; Run(10); swims &= J.Going.Count == 1 && J.Going[0].At.DistanceTo(a0) > 20; Run(32); swims &= J.Going.Count == 0;
				Check(told && steady && cut == 4 && nets == 14 && over > 1.5f && paid && shows && swims, $"contracts: the whale: told what to do ({told}), four ropes cut ({cut}, letting go halfway keeps what was cut {steady}), each takes its part of the net ({nets}); you glide over it, not through it ({over:0.0} m); paid and thanked ({paid}, {shows}); it swims off ({swims})"); } else Check(false, "contracts: no whale contract");
		}
		{
			var m = JobOf("wagon", H); bool ok = await Taken(m); double was = M.Cash; if (ok) { float cc = MathF.Cos(m.Rot), n = MathF.Sin(m.Rot); S.Put(m.X - cc * 2.6f, m.Z - n * 2.6f, m.Y + 12, m.Rot); S.InRise = -1; Run(14); S.InRise = 0; float rest = S.Y - Sub.Keel - m.Y - Contracts.WagonTop; bool near = J.Aim != null; D.Use = true; Run(3); bool half = !m.P[0].Done && m.P[0].K is > 0.4f and < 0.6f; Run(4, () => m.P[0].Done); D.Use = false; Run(3); bool waits = J.M == m && M.Cash == was && Said("Move away");
				var sv = Saves.FromJson(Saves.ToJson(Capture())); J.Load(sv.Contracts); waits &= J.M?.P[0].Done == true; S.Put(m.X - n * 14, m.Z + cc * 14, m.Y + 8, m.Rot); Run(0.3f); bool paid = J.M == null && Math.Abs(M.Cash - was - m.Pay) < 1 && J.Going.Count == 1; paid &= await Seen(() => World.DiveView.Freed == 1); Run(60, () => J.Going.Count == 0); paid &= J.Going.Count == 0 && await Seen(() => World.DiveView.Freed == 0); Check(near && half && rest > -0.6f && waits && paid, $"contracts: the wagon: you rest {rest:0.0} m above it ({near}), 6 s of air ({half}), it waits for you to move, also in a save ({waits}); then up it goes and is paid ({paid})"); } else Check(false, "contracts: no wagon contract");
		}
		{
			ui.LeaveSub(true); int segs = World.Net.Segs.Count; var undo = SeaBridge(H); var m = undo == null ? null : JobOf("piers", H); bool ok = await Taken(m); double was = M.Cash; if (ok)
			{
				var b = World.Net.Segs[^1]; var sp = b.Spans[0]; float off = m.P.Max(p => TrackView.PiersOf(b, sp).Min(t => { var q = TrackGeo.Point(b, t); return MathF.Abs(new Vector2(q.x - p.X, q.z - p.Z).Length() - Contracts.Beside); })); int seen = 0; bool drawn = false; foreach (var p in m.P.ToList()) { S.Put(p.X - 8, p.Z, p.Y, 0); Run(0.2f); if (seen == 0) drawn = await Seen(() => World.DiveView.JobSpots == m.P.Count); D.Use = true; Run(4, () => p.Done); D.Use = false; if (p.Done) seen++; } bool paid = J.M == null && Math.Abs(M.Cash - was - m.Pay) < 1 && Said("All is well");
				var m2 = JobOf("piers", H); J.Accept(m2); double c2 = M.Cash; undo(); Run(2.5f); bool gone = m2 != null && J.M == null && M.Cash == c2 && Said("costs you nothing"); Check(seen == m.P.Count && drawn && off < 0.1f && paid && gone && World.Net.Segs.Count == segs, $"contracts: the bridge: {seen} of {m.P.Count} piers looked at, marked ({drawn}), each {Contracts.Beside:0} m beside its pier (off by {off:0.00} m); paid ({paid}); when the bridge is taken away the contract ends free of charge ({gone})");
			}
			else { undo?.Invoke(); Check(false, $"contracts: no bridge contract (bridge {undo != null})"); }
		}
		// an older save has none, and a save with a contract whose crate got lost gets it back
		{
			ui.LeaveSub(true); J.Load(null); bool old = J.M == null && J.Save() == null; var m = JobOf("cargo", H); J.Accept(m); var s = J.Save(); var d = D.Save(); D.Load(null); J.Load(System.Text.Json.JsonSerializer.Deserialize<Contracts.Saved>(System.Text.Json.JsonSerializer.Serialize(s, Saves.Opt), Saves.Opt)); bool back = J.Goal is { } g && new Vector2(g.X - m.X, g.Z - m.Z).Length() < 1; J.Cancel(); Check(old && back && d != null, $"contracts: older saves have none ({old}); a lost crate is put back ({back})");
		}
		ui.CloseSheet(); ui.LeaveSub(true); S.Load(null); S.H = null; D.Load(dive0); J.Load(job0); (J.Say, D.Say, S.Say) = says; O.Clear(); foreach (var o in own0) O.Add(o); Settings.D.HintsSeen = hints0; Settings.D.SeaMonsters = mon0; M.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); M.Cash = cash0;
		(Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
