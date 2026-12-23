using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Trein;

// Plan step SUB6, the sea charts: the scenario --build=chart --view=page|map|small|chest and the self-tests "riddles" (thirty worlds) and "charts" (played).
public partial class Main
{
	async System.Threading.Tasks.Task ChartScene()
	{
		var args = OS.GetCmdlineUserArgs(); string view = args.FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "page"; CloseBuild(); var S = World.Sub; var D = World.Dive; var CH = World.Charts; World.Fires?.List.Clear(); ui.ShowHud(true); Clock.Speed = 1; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw"; Settings.D.SeaMonsters = 0;
		foreach (var id in new[] { "sub", "subhull2", "subhull3" }) World.Store.Owned.Add(id); World.UnderView.AtOnce = true; var c = Cam.Target; ui.TakeSub(S.Near(c.X, c.Z)); await Frames(3);
		foreach (int k in new[] { 1, 2, 3, 4, 6, 7, 8, 9 }) D.Stock.Add($"chart{k}"); if (view is "small" or "map") { D.Stock.Add("chart5"); for (int i = 0; i < 3; i++) CH.Time[i] = view == "map" ? 400 : 800; }
		if (view is "page") { ui.ShowRack("charts"); await Frames(20); return; } if (view is "map" or "small") { var q = CH.All[2]; ui.ShowRack("charts"); await Frames(4); ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Last(b => b.Text == "Show the circle").EmitSignal(BaseButton.SignalName.Pressed); await Frames(60); return; }
		{ var q = CH.All[0]; float z = World.T.SampleH(q.X - 13, q.Z); S.Put(q.X - 13, q.Z, z + 9, 0); S.Lights = true; await Frames(10); S.Ping(); ui.LookSub("free"); Cam.Dist = 19; Cam.Yaw = -MathF.PI / 2 + 0.5f; Cam.Pitch = 0.25f; ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < 3000) await Frames(1); Clock.Speed = 0; await Frames(6); }
	}

	/// a reader who has only the words and the map
	static Vector2? ReadChart(string words, Dictionary<string, Vector2> map, Terrain t, float sea)
	{
		Vector2 At(string n) => map[Regex.Replace(n, "^[Tt]he (?=lighthouse)", "")]; Match m; Vector2 Wind(string w) { var v = Vector2.Zero; if (w.Contains("north")) v.Y -= 1; if (w.Contains("south")) v.Y += 1; if (w.Contains("east")) v.X += 1; if (w.Contains("west")) v.X -= 1; return v.Normalized(); }
		if ((m = Regex.Match(words, "^Between (.+)\nand (.+), exactly half way,\n")).Success) return (At(m.Groups[1].Value) + At(m.Groups[2].Value)) / 2;
		if ((m = Regex.Match(words, "^(.+) lies due (north|south) of it,\n(.+) due (east|west),\n")).Success) { var a = At(m.Groups[1].Value); var b = At(m.Groups[3].Value); var p = new Vector2(a.X, b.Y); return (m.Groups[2].Value == "north") == (a.Y < p.Y) && (m.Groups[4].Value == "east") == (b.X > p.X) ? p : null; }
		if ((m = Regex.Match(words, "^Start from (.+)\\.\nGo (\\d+) m due (.+),\n")).Success) return At(m.Groups[1].Value) + Wind(m.Groups[3].Value) * int.Parse(m.Groups[2].Value);
		if ((m = Regex.Match(words, "^Keep (.+)\nright behind (.+) and go out to sea,\nuntil the water is first (\\d+) m deep\\.")).Success) { var a = At(m.Groups[1].Value); var b = At(m.Groups[2].Value); var d = (b - a).Normalized(); for (float s = 0; s < 4000; s += 5) { var p = b + d * s; if (sea - t.SampleH(p.X, p.Y) >= int.Parse(m.Groups[3].Value)) return p; } } return null;
	}

	async System.Threading.Tasks.Task TestRiddles(Action<bool, string> Check)
	{
		// thirty worlds: every riddle is solved from its words and the map alone, the place is in the water, at the depth it says and in reach of the hull of its time
		{
			int ferries = 0; float shallow = 999; int worlds = 0, n = 0, solved = 0, deep = 0, none = 0, lines = 0; float worst = 0; var kinds = new Dictionary<string, int>(); double ms = 0; var bad = new List<string>(); var jobs = new List<(string, WorldParams)>(); foreach (var (name, _, set) in WorldParams.Presets.Take(5)) for (int s = 0; s < 6; s++) { var p = new WorldParams(); set(p); p.seed = 100 + s * 37; p.mapRes = 16; p.shoreGen = 1; p.deepGen = s == 5 ? 0 : 1; jobs.Add((name, p)); }
			ulong tw = Time.GetTicksMsec(); var res = new (string name, WorldParams p, Terrain t, Coast c, Villages v, Charts ch, double ms)[jobs.Count]; await System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.For(0, jobs.Count, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, i => { var (name, p) = jobs[i]; var t = WorldGen.Generate(p.Clone()); var v = new Villages(); v.Generate(t, p); var c = new Coast(); c.Init(t, v, p, 1); if (!c.On || v.List.Count < 2) return; var d = new Dive { T = t, C = c, S = World.Sub, Seed = p.seed }; d.Init(); d.Keep = () => Array.Empty<Vector3>(); var ch = new Charts { T = t, C = c, S = World.Sub, D = d, Vil = v, Seed = p.seed }; ulong t0 = Time.GetTicksUsec(); _ = ch.All; d.PlaceFerry(); res[i] = (name, p, t, c, v, ch, (Time.GetTicksUsec() - t0) / 1000.0); })); Log.Info($"charts: worlds made in {Time.GetTicksMsec() - tw} ms");
			foreach (var (name, p, t, c, v, ch, took) in res)
			{
				if (ch == null) continue; worlds++; var all = ch.All; if (ch.D.Last is { } fy) { ferries++; float fd = c.Level - fy.Y; shallow = Math.Min(shallow, t.DeepSea ? fd : 999); } ms += took / res.Length; var map = v.List.GroupBy(q => q.Name).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => new Vector2(g.First().X, g.First().Z)); foreach (var g in c.L.GroupBy(l => Charts.LightName(v, l))) if (g.Count() == 1) map[g.Key] = new Vector2(g.First().X, g.First().Z);
				for (int i = 0; i < 3; i++)
				{
					if (all[i] is not { } q) { none++; bad.Add($"{name} {p.seed} {Charts.Names[i]}: none"); continue; } n++; kinds[q.Kind] = kinds.GetValueOrDefault(q.Kind) + 1; var at = ReadChart(string.Join("\n", q.Lines), map, t, c.Level); float off = at is { } a ? new Vector2(a.X - q.X, a.Y - q.Z).Length() : 1e9f; worst = Math.Max(worst, off); if (off < 40) solved++; else bad.Add($"{name} {p.seed}: {string.Join(" ", q.Lines)} ({off:0} m off)");
					float h = c.Level - t.SampleH(q.X, q.Z); if (MathF.Abs(h - q.Depth) <= 8 && h > 8 && h < (i == 0 ? 47 : i == 1 ? 93 : 163)) deep++; else bad.Add($"{name} {p.seed} {Charts.Names[i]}: {h:0} m, says {q.Depth}"); if (q.Lines.Length == 3 && q.Lines.All(w => w.Length is > 5 and < 80)) lines++;
				}
			}
			foreach (var x in bad.Take(6)) Log.Info($"charts: {x}"); Check(worlds >= 28 && none == 0 && n == worlds * 3 && solved == n && deep == n && lines == n && kinds.Count >= 3 && ferries == worlds && shallow > 120 && ms < 800, $"charts: {n} riddles in {worlds} worlds ({none} missing), {solved} solved from the words and the map alone, at most {worst:0} m off; {deep} at the depth they say and in reach; {string.Join(", ", kinds.Select(q => $"{q.Value} × {q.Key}"))}; looked for in {ms:0} ms on average, on a worker; the ferry has a place in {ferries} worlds, {shallow:0} m deep or more");
		}
	}

	async System.Threading.Tasks.Task TestCharts(Action<bool, string> Check)
	{
		var S = World.Sub; var D = World.Dive; var CH = World.Charts; var T = World.T; if (CH == null || World.Coast?.On != true) { Check(false, "charts: no sea in the test world"); return; }
		// played: pieces, page, help, ping, chest, money, save
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; double cash0 = World.Money.Cash; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt), hints0 = Settings.D.HintsSeen; var own0 = World.Store.Owned.ToList(); var O = World.Store.Owned; var said = new List<string>(); var say0 = CH.Say; var say1 = D.Say; CH.Say = D.Say = said.Add; var dive0 = D.Save(); var ch0 = CH.Save();
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw"; O.Clear(); O.Add("sub"); O.Add("subhull2"); D.Load(null); CH.Load(null); await Frames(3); const float dt = 0.1f; bool Said(string t) => said.Any(q => q.Contains(t));
		{
			var c = Cam.Target; ui.TakeSub(S.Near(c.X, c.Z)); await Frames(3); var q = CH.All[0]; void Piece(int k) => D.Hold.Add(new Dive.Item { F = Find.Of($"chart{k}"), Key = -1, Safe = true }); void Over(float off) { S.Put(q.X + off, q.Z, Math.Max(T.SampleH(q.X + off, q.Z) + 9, World.Coast.Level - 40), MathF.PI); S.Hull = S.Batt = 1; }
			Piece(1); D.Unload(); bool one = CH.Have(0) == 1 && !Said("is whole"); Over(5); CH.Step(dt); S.PingT = 99; S.Ping(); one &= !CH.Done[0]; S.Put(S.H?.X ?? c.X, S.H?.Z ?? c.Z, World.Coast.Level, 0); var home = World.Coast.H[0]; ui.LeaveSub(true); ui.TakeSub(home); await Frames(3); Piece(2); Piece(3); D.Unload(); bool whole = CH.Whole(0) && Said("chart A is whole") && CH.Open == 1;
			int over0 = ui.SheetOverflow; ui.ShowRack("charts"); await Frames(6); string Words() => string.Join("|", ui.SheetNode.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text)); Button Bt(string t) => ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(x => x.Text == t); var miss = new List<string>(); if (!q.Lines.All(l => Words().Contains(l))) miss.Add("the riddle"); if (!Words().Contains("0 of 3 pieces")) miss.Add("0 of 3 pieces"); if (Bt("Open the map") == null) miss.Add("map button"); if (Bt("Charts (1)") == null) miss.Add("tab"); if (ui.SheetOverflow != over0) miss.Add("wider than the screen"); if (ui.SheetBody is not ScrollContainer sc || sc.GetVScrollBar().MaxValue > sc.Size.Y + 1) miss.Add("it scrolls"); if (ui.SheetNode.FindChildren("*", "", true, false).OfType<ChartPaper>().Count() != 3) miss.Add("papers"); bool page = miss.Count == 0; bool no = CH.Circle(0).r == 0; Bt("Open the map")?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(4); if (ui.MapNow == null) { page = false; miss.Add("map"); } ui.CloseSheet(); await Frames(2);
			Check(one && whole && page && no, $"charts: with one piece nobody finds the place ({one}); three pieces ashore make a chart ({whole}), its words and papers on the page with a way to the map ({page}{(page ? "" : ": " + string.Join(", ", miss))})");
			for (float t = 0; t < 361; t += dt) CH.Step(dt); var (a1, r1) = CH.Circle(0); bool h1 = r1 == Charts.Wide && Said("a circle on the map") && a1.DistanceTo(new Vector2(q.X, q.Z)) < r1; bool mark = ui.CompassMarks().Any(m => m.Name.StartsWith("Chart A")); ui.ShowRack("charts"); await Frames(3); Bt("Show the circle")?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(4); bool drawn = ui.MapNow?.Gather().Any(i => i.Name.StartsWith("Chart A")) == true && ui.MapNow.Shown.Any(i => i.I.Name.StartsWith("Chart A")); ui.CloseSheet(); await Frames(2); for (float t = 0; t < 361; t += dt) CH.Step(dt); var (a2, r2) = CH.Circle(0); h1 &= r2 == Charts.Small && a2.DistanceTo(new Vector2(q.X, q.Z)) < r2 && Said("much smaller");
			var sv = Saves.FromJson(Saves.ToJson(Capture())); CH.Load(sv.Charts); bool kept = CH.Circle(0).r == Charts.Small && !CH.Done[0]; Check(h1 && mark && drawn && kept, $"charts: after 6 and 12 minutes on board a circle of {r1:0} and {r2:0} m with the place in it ({h1}), on the compass ({mark}) and the map ({drawn}); saved ({kept})");
			said.Clear(); Over(Charts.Hears + 30); S.PingT = 99; S.Ping(); bool far = !CH.Done[0]; Over(100); S.PingT = 99; S.Ping(); bool ping = CH.Done[0] && Said("An iron chest"); var st = D.Sites.Find(w => w.Den == "chart"); bool chest = st != null && st.Found && st.Items.Count == 3 && st.Items.Any(i => i.F.Id == "hoard1") && new Vector2(st.X - q.X, st.Z - q.Z).Length() < 26 && !D.Stock.Any(i => i is "chart1" or "chart2" or "chart3") && CH.Circle(0).r == 0;
			var it = st?.Items.Find(i => i.F.Id == "hoard1"); if (it != null) { S.Put(it.X - 2.6f, it.Z, it.Y + Sub.Keel + 2.5f, 0); D.Use = true; for (int i = 0; i < 300 && !D.Hold.Contains(it); i++) { S.Step(0.05f); D.Step(0.05f); } D.Use = false; } bool got = D.Hold.Any(i => i.F.Id == "hoard1"); sv = Saves.FromJson(Saves.ToJson(Capture())); D.Load(sv.Dive); CH.Load(sv.Charts); got &= CH.Done[0] && D.Sites.Count(w => w.Den == "chart") == 1; ui.LeaveSub(true); double m0 = World.Money.Cash; D.Unload(); double paid = World.Money.Cash - m0;
			ui.TakeSub(home); D.Stock.Add("chart4"); D.Stock.Add("chart5"); q = CH.All[1]; Over(20); CH.Step(dt); bool two = CH.Done[1]; CH.Load(null); bool old = !CH.Done.Any(d => d) && CH.Save() == null; Check(far && ping && chest && got && paid >= 16000 && two && old, $"charts: a ping within {Charts.Hears:0} m rings on the chest ({far}, {ping}); in it three things ({chest}), taken, saved and sold for € {paid:0} ({got}); two pieces are enough for who sees it ({two}); older saves start without ({old})");
		}
		ui.CloseSheet(); ui.LeaveSub(true); S.Load(null); S.H = null; D.Load(dive0); CH.Load(ch0); CH.Say = say0; D.Say = say1; O.Clear(); foreach (var o in own0) O.Add(o); Settings.D.HintsSeen = hints0; World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0;
		(Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
