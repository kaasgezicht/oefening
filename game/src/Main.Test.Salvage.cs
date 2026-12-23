using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB3, first half: wrecks, claw, rack and selling (self-test "salvage"; pictures: --build=sub --view=wreck|claw|rack [--kind=wreckSail --find=chest]).
public partial class Main
{
	async System.Threading.Tasks.Task TestSalvage(Action<bool, string> Check)
	{
		var S = World.Sub; var D = World.Dive; var T = World.T; if (S == null || World.Coast?.On != true) { Check(false, "salvage: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt); double cash0 = World.Money.Cash; bool had = World.Store.Owned.Contains("sub"); string hints0 = Settings.D.HintsSeen; var known0 = World.Fishing.Known.ToList(); var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First();
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; await Frames(3); World.Store.Owned.Add("sub"); float sea = World.Coast.Level; const float dt = 0.05f; var said = new List<string>(); var say0 = D.Say; D.Say = t => said.Add(t); double time = 0;
		void Run(float s, Func<bool> stop = null) { for (float t = 0; t < s && stop?.Invoke() != true; t += dt) { S.Step(dt); D.Step(dt); time += dt; } }
		bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); async System.Threading.Tasks.Task<bool> Until(Func<bool> f, double s = 5) { ulong t = Time.GetTicksMsec(); while (!f() && Time.GetTicksMsec() - t < s * 1000) await Frames(1); return f(); }
		var home = Cam.Target; D.Load(null);
		// the deck, 50 seeds: with enough wrecks everything special is dealt, once, and the next hull is in one of the first two wrecks of its zone; all of it lies on open sea floor
		{
			int all = Find.All.Count(f => f.Special), missing = 0, twice = 0, late = 0, bad = 0, empty = 0, items = 0, plain = 0; double haul = 0, least = 1e9; int hauls = 0; var rnd = new Random(5); var spots = new List<Vector2>(); for (int k = 0; k < 200000 && spots.Count < 24; k++) { var p = new Vector2(300 + (float)rnd.NextDouble() * (T.W - 600), 300 + (float)rnd.NextDouble() * (T.W - 600)); if (T.SampleH(p.X, p.Y) < sea - 9 && !spots.Any(q => q.DistanceTo(p) < 90)) spots.Add(p); }
			for (int seed = 1; seed <= 50; seed++)
			{
				var d = new Dive { T = T, C = World.Coast, S = S, Seed = seed }; d.Init(); d.Sites.Clear(); for (int i = 0; i < spots.Count; i++) d.Sites.Add(new Dive.Site { X = spots[i].X, Z = spots[i].Y, Y = T.SampleH(spots[i].X, spots[i].Y), W = new Coast.Wreck { X = spots[i].X, Z = spots[i].Y, Kind = "test" }, Zone = i < 10 ? 0 : i < 16 ? 1 : i < 21 ? 2 : 3 });
				var got = new List<string>(); var opened = new int[4]; foreach (var s in d.Sites.OrderBy(_ => rnd.Next()).ToList()) { d.Open(s); opened[s.Zone]++; if (opened[s.Zone] == 1 && !s.Items.Any(i => i.F.What == "treasure")) plain++; if (s.Zone == 0) { int room = 6; double sum = 0; foreach (var i in s.Items.OrderByDescending(i => i.F.Pay / i.F.Size)) if (i.F.Size <= room) { room -= i.F.Size; sum += i.F.What == "goods" ? i.Pay : i.F.Pay; } haul += sum; hauls++; least = Math.Min(least, sum); } items += s.Items.Count; if (s.Items.Count < 4) empty++; got.AddRange(s.Items.Where(i => i.F.Special).Select(i => i.F.Id)); foreach (var i in s.Items) if (T.SampleH(i.X, i.Z) > sea - 3 || MathF.Abs(T.SampleH(i.X, i.Z) - i.Y) > 0.05f) bad++; if (opened[s.Zone] == 2 && s.Zone < 3 && !d.Dealt.Contains("hull" + (s.Zone + 2))) late++; }
				missing += all - got.Distinct().Count(); twice += got.Count - got.Distinct().Count();
			}
			Check(spots.Count == 24 && missing == 0 && twice == 0 && late == 0 && bad == 0 && empty == 0 && plain == 0 && haul / hauls is > 7000 and < 16000 && least > 2000, $"salvage: 50 seeds, 24 wrecks each: of {all} special finds {missing} missing, {twice} twice; the next hull later than the second wreck {late} times; {items / 50} things a world, {bad} in a bad place, {empty} wrecks with fewer than 4, {plain} first wrecks without a treasure; one full rack from the shelf € {haul / hauls:0} (least {least:0})");
		}
		// a scripted player: from the quay to a wreck by the compass, one ping, three things with the claw, home, sold; at most 15 minutes
		{
			const float G = 25; int n = (int)(T.W / G); bool Wet(int i, int j) => i > 1 && j > 1 && i < n - 1 && j < n - 1 && T.SampleH((i + 0.5f) * G, (j + 0.5f) * G) < sea - 4.2f && !World.Coast.H.Any(h => new Vector2(h.X - (i + 0.5f) * G, h.Z - (j + 0.5f) * G).Length() < 45);
			// the way over the map: distances from the goal through water
			int[] Field(float x, float z) { var f = new int[n * n]; Array.Fill(f, int.MaxValue); var q = new Queue<int>(); int gi = (int)(x / G), gj = (int)(z / G); for (int r = 0; r < 12 && q.Count == 0; r++) for (int b = -r; b <= r; b++) for (int a = -r; a <= r; a++) if (Math.Max(Math.Abs(a), Math.Abs(b)) == r && Wet(gi + a, gj + b)) { int c = (gj + b) * n + gi + a; f[c] = 0; q.Enqueue(c); } while (q.Count > 0) { int c = q.Dequeue(), i = c % n, j = c / n; foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (Wet(i + a, j + b) && f[c + a + b * n] == int.MaxValue) { f[c + a + b * n] = f[c] + 1; q.Enqueue(c + a + b * n); } } return f; }
			bool Sail(float x, float z, float near, double most, bool slow = false)
			{
				var f = Field(x, z); double t0 = time; while (time - t0 < most) { float d = new Vector2(x - S.X, z - S.Z).Length(); if (d < near) return true; float tx = x, tz = z; int i = (int)(S.X / G), j = (int)(S.Z / G); if (d > 45) { int best = int.MaxValue; for (int b = -3; b <= 3; b++) for (int a = -3; a <= 3; a++) { int u = i + a, v = j + b; if (u < 0 || v < 0 || u >= n || v >= n || f[v * n + u] == int.MaxValue) continue; bool clear = true; for (int k = 1; k < 6; k++) if (T.SampleH(S.X + ((u + 0.5f) * G - S.X) * k / 6, S.Z + ((v + 0.5f) * G - S.Z) * k / 6) > sea - 3.4f) clear = false; if (clear && f[v * n + u] < best) { best = f[v * n + u]; tx = (u + 0.5f) * G; tz = (v + 0.5f) * G; } } }
					float da = Mathf.AngleDifference(S.Hd, MathF.Atan2(tz - S.Z, tx - S.X)); S.InSteer = Math.Clamp(da * 2.5f, -1, 1); S.SetOrder(slow || d < 45 ? 1 : MathF.Abs(da) > 0.9f ? 1 : 3); Run(0.25f); } return false;
			}
			World.Money.Cash = 1000; ui.TakeSub(S.Near(home.X, home.Z)); await Frames(3); time = 0; var from = new Vector2(S.X, S.Z); var goal = ui.CompassMarks().FirstOrDefault(m => m.Auto); bool lead = goal?.Kind == "wreck"; float way = lead ? from.DistanceTo(new Vector2(goal.X, goal.Z)) : 0; bool there = lead && Sail(goal.X, goal.Z, 45, 600); double tThere = time; S.SetOrder(0); Run(3); S.Ping(); Run(2.2f); string heard = S.Heard() ?? ""; bool echo = heard.StartsWith("Wreck") || heard.StartsWith("Find");
			int took = 0; var tried = new HashSet<object>(); while (took < 3 && time < 840)
			{
				var m = ui.CompassMarks().Where(q => q.Kind == "crate" && !tried.Contains(q.Id)).OrderBy(q => new Vector2(q.X - S.X, q.Z - S.Z).Length()).FirstOrDefault(); if (m == null) break; tried.Add(m.Id); if (!Sail(m.X, m.Z, 7, 60, true)) continue; S.SetOrder(0); S.InSteer = 0; S.InRise = -1; int h0 = D.Hold.Count; Run(20, () => D.Item0 != null && D.InReach(D.Item0)); S.InRise = 0; D.Use = true; Run(6, () => D.Hold.Count > h0); D.Use = false; if (D.Hold.Count > h0) took++; }
			double tTook = time; bool unsafe0 = S.Under && D.Hold.Any(q => !q.Safe); if (S.Under) { S.Blow = true; Run(40, () => !S.Under); } bool safe = D.Hold.All(q => q.Safe) && took > 0; string cargo = string.Join(", ", D.Hold.Select(q => q.F.Name)); var q0 = S.Berth(S.Near(S.X, S.Z)).Value; bool back = Sail(q0.X, q0.Y, 40, 600); S.SetOrder(0); Run(4); double worth = D.Worth, cash = World.Money.Cash; await Frames(2); bool sold = D.CanUnload && Key1(Key.Space) && D.Hold.Count == 0 && Math.Abs(World.Money.Cash - cash - worth) < 1;
			bool onMap = World.Fishing.Known.Any(g => lead && MathF.Abs(g.X - goal.X) < 5); double extra = 0; foreach (var id in D.Stock.ToList()) if (Find.Of(id).What == "treasure") { extra += Find.Of(id).Pay; D.SellTreasure(id); }
			Check(lead && there && echo && took == 3 && safe && back && sold && time < 900 && onMap && worth + extra > 0, $"salvage: a new player follows the compass to a wreck {way:0} m off ({lead}, {there}, {tThere:0} s), pings (\"{heard}\"), takes {took} of 3 in {tTook - tThere:0} s ({cargo}; safe at the surface {safe}), is back ({back}) and sells for € {worth:0} + € {extra:0} treasure ({sold}) after {time / 60:0.0} minutes; the wreck is on the map ({onMap})");
			ui.LeaveSub(true); await Frames(2);
		}
		// the claw by its keys, a full rack, putting back
		{
			D.Load(null); var sp = SeaSpot(20); S.Put(sp.X, sp.Y, T.SampleH(sp.X, sp.Y) + 4, 1); S.Batt = S.Hull = 1; var st = new Dive.Site { X = sp.X, Z = sp.Y, Y = T.SampleH(sp.X, sp.Y), Open = true, Zone = 0, W = new Coast.Wreck { X = sp.X, Z = sp.Y, Kind = "test" } }; float y0 = S.Y; D.Sites.Add(st); Dive.Item Lay(string id, float r) { var i = new Dive.Item { F = Find.Of(id), X = D.Root.X + r, Z = D.Root.Z, Y = T.SampleH(D.Root.X + r, D.Root.Z), Pay = 2000, At = st, Key = -1 }; st.Items.Add(i); return i; }
			ui.LookSub("free"); var a = Lay("tin", 2); Clock.Speed = 1; await Frames(4); await Until(() => ui.SubCardShown && D.Item0 == a, 4); bool shows = await Until(() => World.DiveView.Shown > 0, 6); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = true }); bool key = await Until(() => D.Hold.Contains(a), 8); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = false }); await Frames(3);
			var b = Lay("cat", 1.5f); D.Look(); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true }); bool pad = await Until(() => D.Hold.Contains(b), 8); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = false }); Pad.Active = false; await Frames(3); Clock.Speed = 0;
			foreach (var id in new[] { "purse", "bower" }) { var i = Lay(id, 1); D.Look(); D.Use = true; Run(6, () => D.Hold.Contains(i)); D.Use = false; Run(1); } bool six = D.Used == 6; var ov = Lay("wine", 1); D.Look(); D.Use = true; Run(6); D.Use = false; bool full = !D.Hold.Contains(ov) && said.Any(t => t.StartsWith("The rack is full")); var dropped = D.Hold[0]; Key1(Key.G); await Frames(2); bool sheet = ui.SheetNode != null; ui.CloseSheet(); D.PutBack(dropped); D.Use = true; Run(1.6f); bool brief = D.Arm > 0 || D.Carry != null; D.Use = false; Run(3); bool room = D.Used <= 6 && D.Hold.Count >= 3 && D.Near.Contains(dropped) | D.Hold.Contains(dropped);
			// let go halfway: nothing is taken
			foreach (var i in D.Hold.ToList()) D.PutBack(i); D.Use = true; Run(0.6f); D.Use = false; Run(3); bool half = D.Hold.Count == 0 && D.Arm == 0;
			Check(shows && key && pad && six && full && sheet && brief && room && half, $"salvage: hold Space ({key}) or A ({pad}): the claw takes it; two big things and two small fill the rack ({six}), then it says so ({full}); put back makes room ({brief}, {room}), G shows the rack ({sheet}); let go halfway takes nothing ({half}); the things are drawn ({shows})");
		}
		// hull at 0 with a haul on board: it stays below, marked, and can be fetched; safe things stay; saved and loaded it is all the same
		{
			D.Load(null); var sp = SeaSpot(24); S.Put(sp.X, sp.Y, T.SampleH(sp.X, sp.Y) + 5, 1); S.Batt = S.Hull = 1; D.Hold.Add(new Dive.Item { F = Find.Of("tin"), Pay = 2000, Safe = true, Key = -1 }); D.Hold.Add(new Dive.Item { F = Find.Of("bell"), Pay = 5000, Key = -1 }); D.Hold.Add(new Dive.Item { F = Find.Of("hull2"), Key = -1 }); Run(1); S.Hurt(1, null); Run(60); bool lost = D.Hold.Count == 1 && D.Hold[0].F.Id == "tin" && !S.Under; var l = D.Sites.FirstOrDefault(q => q.W == null); bool homeFirst = ui.CompassMarks().Any(m => m.Auto && m.Kind == "anchor"); S.Hull = 1; bool marked = homeFirst && l?.Items.Count == 2 && ui.CompassMarks().Any(m => m.Auto && m.Name.StartsWith("Your lost haul"));
			ui.ShowMap(); await Frames(3); bool map = ui.MapNow.Gather().Any(i => i.Name == "Your lost haul"); ui.CloseSheet(); await Frames(2); S.Hull = 1; D.Stock.Add("cat"); foreach (var s in D.Sites.Where(q => q.W != null).Take(2)) D.Open(s); string Sum(Dive.Saved q) => System.Text.Json.JsonSerializer.Serialize(q, Saves.Opt); string js = Saves.ToJson(Capture()), was = Sum(D.Save()); D.Load(null); bool wiped = D.Hold.Count == 0 && D.Save() == null; D.Load(Saves.FromJson(js).Dive); string now = Sum(D.Save()); bool same = was == now && D.Sites.Count(q => q.W == null) == 1;
			S.Put(l.X - 3, l.Z, l.Y + 5, 0); S.Batt = S.Hull = 1; D.Look(); foreach (int _ in new[] { 1, 2 }) { int h0 = D.Hold.Count; D.Use = true; Run(8, () => D.Hold.Count > h0); D.Use = false; } bool fetched = D.Hold.Count == 3 && !D.Sites.Any(q => q.W == null);
			Check(lost && marked && map && wiped && same && fetched, $"salvage: hull 0 with a haul: what was not safe stays below ({lost}), marked on the compass ({marked}) and the map ({map}); saved and loaded the same ({same}, empty without a save {wiped}); fetched again ({fetched})");
		}
		// between the wrecks: something every few hundred metres, always the same place, gone once taken
		{
			D.Load(null); int cells = 0, with = 0; double pay = 0; var seen = new HashSet<int>(); for (float z = 400; z < T.W - 400; z += 350) for (float x = 400; x < T.W - 400; x += 350) { if (T.SampleH(x, z) > sea - 14) continue; cells++; S.Put(x, z, sea - 5, 0); D.Look(); foreach (var i in D.Near) if (i.Key >= 0 && seen.Add(i.Key)) { with++; pay += i.Pay; } }
			S.Put(400, 400, sea - 5, 0); int k0 = -1; foreach (float x in new[] { 0 }) { var sp = SeaSpot(20); S.Put(sp.X, sp.Y, sea - 8, 0); D.Look(); } var one = D.Near.FirstOrDefault(i => i.Key >= 0); bool again = one != null; if (one != null) { k0 = one.Key; S.Put(one.X - 3, one.Z, one.Y + 5, 0); S.Batt = S.Hull = 1; D.Look(); D.Use = true; Run(8, () => D.Hold.Count > 0); D.Use = false; D.Look(); again = D.Hold.Count == 1 && !D.Near.Any(i => i.Key == k0); }
			Check(cells > 5 && with > cells * 0.45f && again, $"salvage: {with} loose things over {cells} squares of 350 m of open sea, € {pay / Math.Max(1, with):0} each; taken once, gone for good ({again})");
		}
		// over a wreck, not through it
		{
			D.Load(null); var s = D.Sites.OrderBy(q => T.SampleH(q.X, q.Z)).First(); float top = s.Y + 2, hd = s.W.Rot + 1.57f; S.Put(s.X - MathF.Cos(hd) * 30, s.Z - MathF.Sin(hd) * 30, s.Y + 3, hd); S.Batt = S.Hull = 1; D.Look(); S.SetOrder(1); float least = 9; Run(35, () => { if (new Vector2(S.X - s.X, S.Z - s.Z).Length() < 2) least = Math.Min(least, S.Y - Sub.Keel - s.Y); return false; });
			// and let down on top of it, it rests on the wreck, not in it
			float ground = -1e9f; S.Put(s.X, s.Z, s.Y + 9, s.W.Rot); D.Look(); for (int i = -4; i <= 4; i++) for (int k = -2; k <= 2; k++) ground = Math.Max(ground, T.SampleH(s.X + MathF.Cos(S.Hd) * i - MathF.Sin(S.Hd) * k, s.Z + MathF.Sin(S.Hd) * i + MathF.Cos(S.Hd) * k)); float solid = D.Solid(s.X, s.Z); S.InRise = -1; Run(20); S.InRise = 0; float rest = S.Y - Sub.Keel;
			Check(least > 1.2f && solid > ground + 0.5f && rest > solid - 0.2f && rest < solid + 1.5f, $"salvage: it goes over a wreck, not through it (skids {least:0.0} m above its middle; 9 = it never got there); let down it rests {rest - solid:0.0} m above the deck, which is {solid - ground:0.0} m above the ground");
		}
		D.Say = say0; ui.LeaveSub(true); D.Load(null); S.Load(null); S.H = null; if (!had) World.Store.Owned.Remove("sub"); World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0; Settings.D.HintsSeen = hints0; World.Fishing.Known.Clear(); foreach (var g in known0) World.Fishing.Known.Add(g);
		(Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
