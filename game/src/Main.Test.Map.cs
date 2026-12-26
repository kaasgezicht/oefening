using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step I4, the map: the scenario --build=map (--view=world|near|village|info; --size=131072 for the biggest world) and the self-test "map".
public partial class Main
{
	/// lines between villages with stations and trains, for the map
	int MapLines(int want)
	{
		var W = World; var L = W.Villages.List; int made = 0; var pairs = L.SelectMany(a => L.Where(b => b.Id > a.Id).Select(b => (a, b, d: new Vector2(a.X - b.X, a.Z - b.Z).Length()))).Where(q => q.d is > 700 and < 5000).OrderBy(q => q.d).ToList(); var used = new HashSet<int>();
		foreach (var (a, b, d) in pairs)
		{
			if (made >= want) break; if (used.Contains(a.Id) && used.Contains(b.Id)) continue; int s0 = W.Net.Segs.Count; var side = new Vector2(b.Z - a.Z, a.X - b.X).Normalized() * 130; if (!W.DemoLine(a.X + side.X, a.Z + side.Y, b.X + side.X, b.Z + side.Y)) continue; made++; used.Add(a.Id); used.Add(b.Id);
			var sg = W.Net.Segs.Skip(s0).Where(q => q.L > 90).ToList(); if (sg.Count == 0) continue; foreach (var q in new[] { sg[0], sg[^1] }.Distinct()) W.Net.PlaceStation(new Station { Seg = q.Id, T = q == sg[^1] ? q.L - 45 : 45, Len = 44, Name = "" });
			var p = TrackGeo.Point(sg[0], 45); W.Trains.Add(new Vector3(p.x, 0, p.z), 2);
		}
		for (int i = 0; i < 900; i++) W.Trains.Step(0.1); return made;
	}

	async System.Threading.Tasks.Task MapScene()
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "world"; CloseBuild(); int n = MapLines(8); var FI = World.Fishing; if (FI != null) foreach (var g in FI.G.Where(FI.IsWreck).Take(3)) FI.Known.Add(g);
		World.Fires?.List.Clear(); ui.ShowHud(true); Clock.Speed = 1; await Frames(20); var v = World.Villages.List[0]; Cam.Target = new Vector3(v.X, World.T.SampleH(v.X, v.Z), v.Z); Cam.Dist = 400; ulong t0 = Time.GetTicksUsec(); ui.ShowMap(); double open = (Time.GetTicksUsec() - t0) / 1000.0; while (!MapView.Have(World.T)) await Frames(1); double land = (Time.GetTicksUsec() - t0) / 1000.0; await Frames(3);
		if (view == "weather") { var X = World.Weather; X.Mode = "moving"; for (double t = 3000; t < 900000; t += 500) { var (_, sp) = MapView.Falling(X.Map, t, X.SeasonW, 1, 0, World.T.W, 48); if (sp.Any(s => s.Name == "Storm" && s.Cells > 60 && s.At.Y > World.T.W * 0.3f && s.At.Y < World.T.W * 0.7f) && sp.Count > 1) { X.T = t; break; } } }
		var m = ui.MapNow; if (view is "world" or "weather") ui.MapKey(Key.H); if (view == "near") m.Show(new Vector2(v.X, v.Z), 0.16f); if (view == "village") m.Show(new Vector2(v.X, v.Z), 1f);
		if (view == "info") { m.Show(new Vector2(v.X, v.Z), 0.16f); await Frames(3); var q = m.Shown.FirstOrDefault(s => s.I.Kind == "station") ?? m.Shown[0]; m.Click(q.P); }
		await Frames(12); var ds = new List<double>(); for (int i = 0; i < 40; i++) { m.Pan(new Vector2(i < 20 ? 9 : -9, 0)); await Frames(1); ds.Add(m.DrawMs); } ds.Sort(); await Frames(6);
		Log.Info($"map scene: {World.T.W / 1000:0} km, {n} lines, open in {open:0.0} ms, the land after {land:0} ms, {m.Shown.Count} signs, {m.Shown.Count(q => q.Label != null)} names, drawing {ds[20]:0.00} ms, at most {ds[^1]:0.00} ({m.GatherMs:0.00} gathered, {m.LayMs:0.00} laid)");
	}

	async System.Threading.Tasks.Task TestMap(Action<bool, string> Check)
	{
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; int speed0 = Clock.Speed; string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); var TR = World.Trains; var N = World.Net; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); var FI = World.Fishing; var known0 = FI?.Known.ToList();
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Clock.Speed = 0; Guide = false; Pad.Active = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First();
		var had = TR.List.ToList(); var st0 = N.Stations.ToList(); double cash0 = World.Money.Cash; TR.List.Clear(); N.Stations.Clear(); var undoLine = LineForTest(); var line = N.Segs.OrderByDescending(q => q.L).First(); float tA = line.L * 0.5f; var fw = N.Advance(line, tA, 1, 260); if (fw.blocked) fw = N.Advance(line, tA, 1, -260);
		var a = N.PlaceStation(new Station { Seg = line.Id, T = tA, Len = 44 }); var c = N.PlaceStation(new Station { Seg = fw.seg.Id, T = fw.t, Len = 44 }); var tr = TR.AddAt(a, 2, null, out _); for (int i = 0; i < 6000 && MathF.Abs(tr.V) < 4; i++) TR.Step(0.1); World.Money.Baseline(N, TR);
		if (FI != null) foreach (var g in FI.G.Where(FI.IsWreck)) FI.Known.Add(g);
		bool KeyDown(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); async System.Threading.Tasks.Task Tap(Vector2 p) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(2); } }
		// it opens with M, R3, the bar's button; no 3D view under it; it closes with M, Esc, B, R3 and the view is back
		{
			var bad = new List<string>(); var vp = GetViewport(); bool Btn(string t, Node at) { var b = at.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text == t && q.IsVisibleInTree()); b?.EmitSignal(BaseButton.SignalName.Pressed); return b != null; }
			foreach (var (n, open, close) in new (string, Func<bool>, Func<bool>)[] { ("M/M", () => KeyDown(Key.M), () => KeyDown(Key.M)), ("R3/R3", () => pd.Press(JoyButton.RightStick), () => pd.Press(JoyButton.RightStick)), ("bar/Esc", () => Btn("Map", ui), () => KeyDown(Key.Escape)), ("M/B", () => KeyDown(Key.M), () => pd.Press(JoyButton.B)), ("menu/button", () => { ui.ShowGameMenu(); return Btn("Map", ui.SheetNode); }, () => Btn("Close", ui.SheetNode)) })
			{ if (!open() || ui.MapNow == null || !vp.Disable3D) bad.Add(n + " opens"); await Frames(3); if (!close() || ui.MapNow != null || ui.SheetOpen || vp.Disable3D) bad.Add(n + " closes"); await Frames(2); }
			ui.ShowMap(); ui.Rebuild(); if (vp.Disable3D || ui.MapNow != null) bad.Add("a new text size"); ui.ShowMap(); ui.ShowTrains(); if (vp.Disable3D) bad.Add("another sheet"); ui.CloseSheet(); Check(bad.Count == 0, $"map: opens and closes by keys, pad, bar and menu; the 3D view is off under it and always comes back{(bad.Count > 0 ? ": NOT " + string.Join(", ", bad) : "")}");
		}
		Clock.Speed = 1; ui.ShowMap(); double t0 = Clock.SimTime; await Frames(20); bool on = Clock.SimTime > t0; Clock.Speed = 0; var m = ui.MapNow; for (int i = 0; i < 2000 && !MapView.Have(World.T); i++) await Frames(1);
		// a click hits what is drawn: every sign at three zooms, and its name; the second click puts the camera there
		{
			var bad = new List<string>(); int hits = 0; var kinds = new HashSet<string>(); int over = 0; var f = N.StationFrame(a).Value.Origin;
			foreach (float k in new[] { 0f, 0.12f, 0.5f })
			{
				m.Show(k == 0 ? Vector2.One * World.T.W / 2 : new Vector2(f.X, f.Z), k); await Frames(3); var S0 = m.Shown.ToList();
				foreach (var q in S0) { hits++; kinds.Add(q.I.Kind); var h = m.Hit(q.P); if (h == null || h.Ref != q.I.Ref && m.ToScreen(h.At).DistanceTo(m.ToScreen(q.I.At)) > 0.5f) bad.Add($"{q.I.Name} at {k}"); if (m.ToScreen(m.ToWorld(q.P)).DistanceTo(q.P) > 0.1f || m.ToScreen(q.I.At).DistanceTo(q.P) > 0.6f) bad.Add(q.I.Name + " drawn elsewhere"); if (q.Label is { } r) { if (S0.Any(z => z != q && z.Label is { } r2 && r2.Intersects(r))) over++; if (m.Hit(r.GetCenter()) is not { } hl || hl.Ref != q.I.Ref && m.Shown.All(z => z.P.DistanceTo(r.GetCenter()) > 16 * m.S)) bad.Add($"the name {q.I.Name}"); } }
			}
			Check(bad.Count == 0 && over == 0 && hits > 10 && kinds.Contains("station") && kinds.Contains("village") && kinds.Contains("train"), $"map: {hits} signs ({string.Join(", ", kinds)}) are hit where they are drawn, by their names too; {over} names overlap{(bad.Count > 0 ? ": BAD " + string.Join("; ", bad.Take(6)) : "")}");
			// with the mouse: station, then again; bare ground; a train
			var went = new List<string>(); async System.Threading.Tasks.Task Visit(string what, Func<Vector2> p, Vector2 want, Func<bool> also)
			{ if (ui.MapNow == null) ui.ShowMap(); m = ui.MapNow; m.Show(want + new Vector2(300, 200), 0.3f); await Frames(3); await Tap(p()); bool says = ui.MapInfo != null && ui.MapNow != null; var card = ui.MapInfo?.GetGlobalRect() ?? default; says &= card.Size.X > 100 && card.End.Y <= 800 && card.Position.X >= 0; await Tap(p()); bool there = ui.MapNow == null && new Vector2(Cam.Target.X, Cam.Target.Z).DistanceTo(want) < 25 && also(); if (!says || !there) went.Add($"{what} (says {says}, there {there}, camera {new Vector2(Cam.Target.X, Cam.Target.Z).DistanceTo(want):0} m off)"); ui.CloseSheet(); ui.DismissCard(); await Frames(2); }
			await Visit("a station", () => m.ToScreen(new Vector2(f.X, f.Z)), new Vector2(f.X, f.Z), () => Cam.Dist < 200); string on0 = null; var bare = new Vector2(f.X, f.Z) + new Vector2(180, 240);
			ui.ShowMap(); m = ui.MapNow; for (int i = 0; i < 24; i++) { var q = new Vector2(f.X, f.Z) + Vector2.FromAngle(0.93f + i * 0.7f) * (300 + i * 40); m.Show(q + new Vector2(300, 200), 0.3f); await Frames(3); var h = m.Hit(m.ToScreen(q)); if (i == 0) on0 = h?.Name; if (h == null) { bare = q; break; } } ui.CloseSheet();   // a place with no sign and no name on it
			if (on0 != null) Log.Info($"map: the first place tried has {on0} on it");
 await Visit("bare ground", () => m.ToScreen(bare), bare, () => true);
			var tp = tr.Pose[0].Origin; ui.ShowMap(); m = ui.MapNow; m.Show(new Vector2(tp.X, tp.Z), 0.3f); await Frames(3); await Tap(m.ToScreen(new Vector2(tp.X, tp.Z))); await Tap(m.ToScreen(new Vector2(tp.X, tp.Z))); bool ride = ui.MapNow == null && Cam.Follow != null && ui.CardNode != null; ui.CloseSheet(); ui.DismissCard();
			// a train's arrow points where it goes
			ui.ShowMap(); m = ui.MapNow; tp = tr.Pose[0].Origin; var it = m.Gather().First(q => q.Ref == tr); for (int i = 0; i < 10; i++) TR.Step(0.1); var tq = tr.Pose[0].Origin - tp; bool points = new Vector2(tq.X, tq.Z).Length() > 1 && Vector2.FromAngle(it.Turn).Dot(new Vector2(tq.X, tq.Z).Normalized()) > 0.95f;
			Check(went.Count == 0 && ride && points && on, $"map: a click says what it is, a second one goes there{(went.Count > 0 ? ": NOT " + string.Join("; ", went) : "")}; a train gives its card and is followed {ride}; its arrow points ahead {points}; the world goes on {on}");
		}
		// drag, wheel at the pointer, held keys, layers; the controller from start to finish
		{
			if (ui.MapNow == null) ui.ShowMap(); m = ui.MapNow; m.Show(Vector2.One * World.T.W / 2, 0.2f); await Frames(2); var c0 = m.C; Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new(600, 400), GlobalPosition = new(600, 400) }); await Frames(1); for (int i = 1; i <= 5; i++) { var p = new Vector2(600 + i * 20, 400); Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = new(20, 0) }); await Frames(1); }
			Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = new(700, 400), GlobalPosition = new(700, 400) }); await Frames(2); bool drag = MathF.Abs((c0.X - m.C.X) * m.K - 100) < 25 && ui.MapInfo == null; var at = new Vector2(900, 300); var w0 = m.ToWorld(at); m.Zoom(1.6f, at); await Frames(60); bool wheel = m.K > 0.3f && m.ToWorld(at).DistanceTo(w0) * m.K < 1.5f;
			void Hold(Key k, bool d) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); var heldBad = new List<string>(); foreach (var (id, dir) in new[] { ("chart.pan", 0), ("chart.zoom", 1) }) { var r = Keymap.Of(id); foreach (var k in r.K.Concat(r.Alt)) { m.Show(Vector2.One * World.T.W / 2, 0.2f); await Frames(1); var b0 = (m.C, m.K); Hold(k, true); await Frames(4); Hold(k, false); await Frames(1); if (dir == 0 ? m.C.DistanceTo(b0.C) < 1 : MathF.Abs(m.K / b0.K - 1) < 0.001f) heldBad.Add(k.ToString()); } }
			int all = m.Gather().Count; KeyDown(Key.Key1); int less = m.Gather().Count(q => q.Kind == "village"); KeyDown(Key.Key1); bool layers = less == 0 && m.Gather().Count == all; for (int i = 0; i < 6; i++) KeyDown(Key.Key1 + i); bool none = m.Gather().Count == 0; for (int i = 0; i < 6; i++) KeyDown(Key.Key1 + i);
			ui.CloseSheet(); Pad.Active = true; var f = N.StationFrame(c).Value.Origin; Cam.Target = f; pd.Press(JoyButton.RightStick); m = ui.MapNow; m.Show(new Vector2(f.X, f.Z), 0.4f); await Frames(3); pd.Press(JoyButton.LeftShoulder); pd.Press(JoyButton.RightShoulder); pd.Press(JoyButton.RightShoulder); pd.Press(JoyButton.RightShoulder); pd.Press(JoyButton.Y); bool chip = m.Gather().All(q => q.Kind != "train"); pd.Press(JoyButton.Y); pd.Press(JoyButton.DpadUp); bool whole = m.K == m.KMin; pd.Press(JoyButton.DpadDown); await Frames(3); m.Show(new Vector2(f.X, f.Z), 0.4f); await Frames(3);
			pd.Press(JoyButton.A); await Frames(2); bool says = ui.MapInfo != null && m.HasSel; Cam.Target = f + new Vector3(900, 0, 0); pd.Press(JoyButton.X); await Frames(2); bool there = ui.MapNow == null && new Vector2(Cam.Target.X - f.X, Cam.Target.Z - f.Z).Length() < 60; Pad.Active = false;
			Check(drag && wheel && heldBad.Count == 0 && layers && none && chip && whole && says && there, $"map: dragging {drag}, zooming keeps the place under the pointer {wheel}, held keys {(heldBad.Count == 0 ? "move it" : "NOT " + string.Join(" ", heldBad))}, layers {layers}/{none}; the controller: layer {chip}, whole world {whole}, A says what {says}, X goes there {there}");
		}
		// at the wheel: the compass leads to the place; a wreck gets on the map when you come near, and stays in the save
		var hb = World.Coast?.H.FirstOrDefault(h => h.Boats.Any(b => FI.Of(b)?.St == "moor"));
		if (hb != null)
		{
			var bt = hb.Boats.First(b => FI.Of(b)?.St == "moor"); var pos = (bt.X, bt.Z, bt.Hd); ui.TakeBoat(hb, bt); await Frames(3); bool opens = KeyDown(Key.Tab) && ui.MapNow != null; m = ui.MapNow; await Frames(2); var want = new Vector2(bt.X + 700, bt.Z + 300).Clamp(Vector2.Zero, Vector2.One * World.T.W); ui.MapGo(null, want); await Frames(4); bool goal = !ui.SheetOpen && ui.Goal is { } gl && Equals(gl.Id, "map") && MathF.Abs(gl.X - want.X) < 1; ui.NextGoal(1); for (int i = 0; i < 30; i++) await Frames(1); bool other = ui.Goal == null || !Equals(ui.Goal.Id, "map");
			var wr = FI.G.FirstOrDefault(FI.IsWreck); bool near = wr == null, kept = near; if (wr != null) { FI.Known.Clear(); FI.Step(0.1f, Vector3.Zero); bool no = !FI.Known.Contains(wr); (bt.X, bt.Z) = (wr.X + 100, wr.Z); FI.Step(0.1f, Vector3.Zero); near = no && FI.Known.Contains(wr); var js = System.Text.Json.JsonSerializer.Serialize(FI.Save(), Saves.Opt); var lots = FI.Log1; var back = System.Text.Json.JsonSerializer.Deserialize<Fishing.Saved>(js, Saves.Opt); FI.Load(back); kept = FI.Known.Contains(wr); back.Wrecks = null; FI.Load(back); kept &= FI.Known.Count == 0; }
			(bt.X, bt.Z, bt.Hd) = pos; ui.LeaveBoat(); (bt.X, bt.Z, bt.Hd) = pos; var s = FI.Of(bt); s.St = "moor"; s.Wait = 1e4f; s.V = 0; s.Py = float.NaN; await Frames(2); Check(opens && goal && other && near && kept, $"map: from the boat {opens}, a place becomes the compass's objective {goal}, until you pick another {other}; a wreck you sail by is on the map {near} and in the save, an old save has none {kept}");
			ui.Fly(Plane.Stag); await Frames(2); Clock.Speed = 2; pd.Press(JoyButton.LeftStick); bool waits = ui.MapNow != null && Clock.Speed == 0; ui.CloseSheet(); waits &= Clock.Speed == 2; Clock.Speed = 0; ui.LeavePlane(); await Frames(2); Pad.Active = false; Check(waits, $"map: an aircraft waits in the air while you look, and flies on after {waits}");
		}
		// the biggest world: 2048 × 2048 cells of 64 m, two thousand things
		{
			int n = 2048; var T = new Terrain { N = n, W = 131072, cs = 64, Sea = 0, H = new float[n * n], Mm = new float[n * n], Water = new float[n * n * 4], Data = new byte[n * n * 4] }; Jobs.For(n, j => { for (int i = 0; i < n; i++) { float h = 300 * MathF.Sin(i * 0.02f) * MathF.Cos(j * 0.017f) - 60; T.H[j * n + i] = h; if (h < 0) T.Water[(j * n + i) * 4 + 3] = 1; } });
			ulong u = Time.GetTicksMsec(); var img = MapImage.Make(T); ulong ms = Time.GetTicksMsec() - u; bool relief = img.GetPixel(900, 500) != img.GetPixel(300, 1500) && img.GetWidth() == n; var rnd = new Random(3); var L = new List<MapView.Item>(); for (int i = 0; i < 2000; i++) L.Add(new() { Kind = i % 9 == 0 ? "train" : "village", Name = $"Oud-Zonnedal {i}", At = new((float)rnd.NextDouble() * T.W, (float)rnd.NextDouble() * T.W), Ref = i, Pri = i % 7, Say = true });
			float k0 = 800 / T.W; List<MapView.Placed> P = null; var tm = new List<double>(); for (int i = 0; i < 30; i++) { ulong v = Time.GetTicksUsec(); P = MapView.Lay(L, q => q * k0 + new Vector2(240 + i, 0), new(1280, 800), new(), q => new(q.Length * 8, 18), 1.25f, null, 26); tm.Add((Time.GetTicksUsec() - v) / 1000.0); } tm.Sort(); int cut = 0; for (int i = 0; i < P.Count; i++) for (int j = i + 1; j < P.Count; j++) if (P[i].Label is { } r && P[j].Label is { } r2 && r.Intersects(r2)) cut++;
			ui.ShowMap(); u = Time.GetTicksUsec(); ui.CloseSheet(); ui.ShowMap(); double open = (Time.GetTicksUsec() - u) / 1000.0; ui.CloseSheet(); Check(ms < 500 && open < 100 && relief && cut == 0 && P.Count(q => q.Label != null) > 20 && tm[15] < 6, $"map: 128 km: the land drawn in {ms} ms on a worker, the map opens in {open:0} ms; 2000 things: {P.Count} signs, {P.Count(q => q.Label != null)} names, {cut} overlap, laid out in {tm[15]:0.0} ms");
		}
		if (FI != null) { FI.Known.Clear(); foreach (var g in known0) FI.Known.Add(g); }
		TR.List.Clear(); undoLine(); N.Stations.Clear(); N.Stations.AddRange(st0); N.ClearRouting(); TR.List.AddRange(had); World.Money.Cash = cash0; World.Money.Baseline(N, TR);
		Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; Clock.Speed = speed0; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; Cam.Follow = null; Cam.Goal = null; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
