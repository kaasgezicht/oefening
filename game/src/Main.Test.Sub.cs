using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB2, the salvage submarine: the scenario --build=sub --view=quay|sail|dive|window|free|cross|up|ping|pingtop|wreck|claw|rack|ship|hold|cut|loco|deepwreck|storm|chart|shop|lamps|lamps2|searchlight|map|vehicles [--t=seconds after the ping] [--depth=14 --hour= --wx=storm --nolamps] (--size=8192 --seed=7 for all
// depths) and the self-test "sub".
public partial class Main
{
	async System.Threading.Tasks.Task SubScene()
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}="))?[(n.Length + 3)..]; string view = A("view") ?? "dive"; float depth = float.Parse(A("depth") ?? "14"); CloseBuild(); var S = World.Sub; var T = World.T; float sea = T.Sea.Value; World.Fires?.List.Clear();
		if (A("hour") is { } h) Clock.TimeOfDay = float.Parse(h); if (A("wx") is { } wx) { World.Weather.SetNow(wx); World.Weather.AutoT = 1e9f; }
		ui.ShowHud(true); Clock.Speed = 1; if (view == "vehicles") { ui.ShowVehicles(); await Frames(10); return; }
		World.Store.Owned.Add("sub"); World.UnderView.AtOnce = true; var c = Cam.Target; var hb = S.Near(c.X, c.Z); Log.Info($"sub scene: harbour {hb?.V?.Name}, berth {S.Berth(hb)} for the quay at {hb.X:0}, {hb.Z:0}"); ui.TakeSub(hb); await Frames(3);
		if (view != "quay") { var sp = SeaSpot(depth, depth < 45); float bed = T.SampleH(sp.X, sp.Y); if (view == "sail") S.Put(sp.X, sp.Y, sea, 0.6f); else S.Put(sp.X, sp.Y, bed + Sub.Keel + 2.2f, 0.6f); S.Lights = !args.Contains("--nolamps") && view != "sail"; S.SetOrder(view == "sail" ? 3 : 1); ui.HoldHelm = true; }
		if (view is "cross" or "up") { S.Put(S.X, S.Z, view == "cross" ? sea : sea - 5, 0.6f); S.SetOrder(2); if (view == "cross") S.InRise = -1; else S.Blow = true; await Frames(2); return; }
		if (view is "ping" or "pingtop")
		{
			// near a wreck, off to one side of it
			var w = World.Coast.Wrecks.Where(q => World.Coast.Level - q.Y > 9).OrderBy(q => new Vector2(q.X - S.X, q.Z - S.Z).Length()).First(); float hd = 0; for (int k = 0; k < 16; k++) { hd = k * MathF.Tau / 16; float wx1 = w.X - MathF.Cos(hd) * 75, wz1 = w.Z - MathF.Sin(hd) * 75; if (wx1 > 100 && wz1 > 100 && wx1 < T.W - 100 && wz1 < T.W - 100 && T.SampleH(wx1, wz1) < sea - 9) break; }
			float px = w.X - MathF.Cos(hd) * 75, pz = w.Z - MathF.Sin(hd) * 75; S.Put(px, pz, view == "ping" ? T.SampleH(px, pz) + 5 : sea, hd + 0.25f); S.Lights = view == "ping"; S.SetOrder(1); Cam.Dist = 17; Cam.Yaw = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)); if (view == "pingtop") { Cam.Dist = 45; ui.LookSub("free"); Cam.Dist = 45; Cam.Pitch = 0.5f; } await Frames(30); S.Ping(); await Frames(8); while (S.PingT < float.Parse(A("t") ?? "1.7")) await Frames(1); if (!args.Any(q => q.StartsWith("--frames"))) Clock.Speed = 0; return;
		}
		if (view is "wreck" or "claw" or "rack" or "first")
		{
			// close above a find beside the nearest wreck that is deep enough to look at
			var D = World.Dive; var ds = D.Sites.Where(q => q.W != null && World.Coast.Level - q.Y > (view == "first" ? 14 : 7) && (view != "first" || World.Coast.Level - q.Y < 40)).OrderBy(q => new Vector2(q.X - S.X, q.Z - S.Z).Length()).ToList(); var st = A("kind") is { } kd ? ds.First(q => q.W.Kind == kd) : ds[0]; D.Open(st); var it = st.Items.OrderBy(i => A("find") is { } fm ? i.F.Model == fm ? 0 : 1 : i.F.Model == "chest" ? 0 : 1).First();
			float hd = MathF.Atan2(st.Z - it.Z, st.X - it.X) + 0.9f; S.Put(it.X - MathF.Cos(hd) * 4.5f, it.Z - MathF.Sin(hd) * 4.5f, it.Y + Sub.Keel + 1.6f, hd); S.Lights = true; D.Look(); await Frames(3); ui.LookSub("free"); Cam.Dist = view == "wreck" ? 24 : 15; Cam.Yaw = MathF.Atan2(-MathF.Cos(hd), -MathF.Sin(hd)) + 1.9f; Cam.Pitch = 0.25f; await Frames(30); S.Ping();
			if (view == "first") { Settings.D.HintsSeen = "sub,subdive,subping,sublook"; S.Dives = 1; S.SetOrder(0); for (int i = 0; i < 300 && !(ui.ToastText ?? "").Contains("claw"); i++) { ui.ClearToast(); for (int k = 0; k < 40 && !(ui.ToastText ?? "").Contains("claw"); k++) await Frames(1); } Clock.Speed = 0; return; }
			if (view == "claw") { ui.HoldClaw = true; if (args.Any(q => q.StartsWith("--frames"))) return; while (D.Carry == null && D.Item0 != null) await Frames(1); while (D.Carry != null && D.Arm > float.Parse(A("t") ?? "0.75")) await Frames(1); if (!args.Any(q => q.StartsWith("--frames"))) Clock.Speed = 0; }
			if (view == "rack") { foreach (var i in st.Items.Take(4).ToList()) { if (!D.Room(i.F)) continue; st.Items.Remove(i); D.Hold.Add(i); } D.Stock.AddRange(new[] { "cat", "letter", "hull2", "purse", "clock", "amphora", "bower", "cask", "superheater", "chart1", "chart2", "lucky", "dowry", "batt2" }); await Frames(3); ui.ShowRack(A("tab")); } await Frames(8); Log.Info($"salvage scene: {st.Name} {World.Coast.Level - st.Y:0} m deep, {it.F.Name}, {string.Join(", ", st.Items.Select(i => i.F.Name))}"); return;
		}
		if (view is "ship" or "hold" or "cut" or "loco" or "deepwreck" or "storm" or "chart")
		{
			// the freighter: whole, down in its open hold, cutting the hatch, the locomotive; another deep wreck; what a storm uncovered; the chart of a long trip
			var D = World.Dive; float seaL = World.Coast.Level; if (view == "chart") { var h0 = World.Coast.H.OrderBy(h => new Vector2(h.X - S.X, h.Z - S.Z).Length()).First(); float ax = h0.X, az = h0.Z; foreach (var q in D.Sites.OrderBy(q => new Vector2(q.X - h0.X, q.Z - h0.Z).Length()).Take(9).ToList()) { for (float k = 0; k <= 1; k += 0.02f) { float px = ax + (q.X - ax) * k, pz = az + (q.Z - az) * k; if (World.T.SampleH(px, pz) < seaL - 5) D.Chart(px, pz, (int)(k * 50) % 6 == 0 ? 160 : 45); } ax = q.X; az = q.Z; q.Found = true; } S.Put(ax, az, seaL - 5, 0); D.Uncover(); await Frames(5); ui.ShowMap(); await Frames(4); ui.MapNow.Show(new Vector2(ax + h0.X, az + h0.Z) / 2, float.Parse(A("zoom") ?? "0.12")); await Frames(40); Log.Info($"chart: {D.Seen1.Count} squares, {SeaChart.Made} blocks made"); return; }
			var st = view == "storm" ? D.Uncover() : D.Sites.Where(q => q.Own && q.Ship == (view != "deepwreck")).OrderBy(q => new Vector2(q.X - S.X, q.Z - S.Z).Length()).First(); World.Store.Owned.Add("subhull2"); World.Store.Owned.Add("subhull3"); D.Open(st); float hd = st.W?.Rot ?? 0, cc = MathF.Cos(hd), n = MathF.Sin(hd); void PutAt(float u, float v, float up) => S.Put(st.X + cc * u - n * v, st.Z + n * u + cc * v, st.Y + up, hd); S.Lights = true; D.Stock.Add("cutter");
			if (view == "loco") { st.Shut = false; } PutAt(view switch { "hold" => 10.5f, "cut" => -9, "loco" => -8, "ship" => 6, _ => -9 }, view switch { "loco" => 1.6f, "ship" => 13, _ => 0 }, view switch { "hold" or "loco" => Dive.HoldFloor + Sub.Keel + 0.7f, "cut" => Dive.Deck + Sub.Keel + 2.6f, "ship" => 9, _ => 8 }); D.Look(); await Frames(3); ui.LookSub("free"); Cam.Dist = float.Parse(A("dist") ?? (view is "ship" ? "38" : view is "hold" or "loco" ? "17" : "18")); Cam.Yaw = MathF.Atan2(-cc, -n) + float.Parse(A("yaw") ?? (view == "ship" ? "2.1" : "1.9")); Cam.Pitch = float.Parse(A("pitch") ?? (view is "hold" or "loco" ? "0.85" : "0.35")); await Frames(30); if (view == "cut") { ui.HoldClaw = true; if (!args.Any(q => q.StartsWith("--frames"))) { while (D.Hatch != null && D.Hatch.Cut < 0.35f) await Frames(1); Clock.Speed = 0; } } await Frames(12);
			Log.Info($"{view}: {st.Name} {seaL - st.Y:0} m deep, sub {S.Depth:0} m, {D.Sites.Count(q => q.Own)} deep wrecks ({string.Join(",", D.Sites.Where(q => q.Own).GroupBy(q => q.Zone).Select(g => $"{g.Key}:{g.Count()}"))}), shelf {D.Sites.Count(q => !q.Own && q.Zone == 0)}; {string.Join(", ", st.Items.Select(i => i.F.Name))}"); return;
		}
		if (view == "shop")
		{
			// tied up at the quay with some parts in store, a few fitted already
			var D = World.Dive; S.Put(S.Berth(hb).Value.X, S.Berth(hb).Value.Y, sea, 0.6f); S.SetOrder(0); World.Money.Cash = 60000; if (A("n") != "0") D.Stock.AddRange(new[] { "hull3", "batt2", "screw", "whistle", "superheater", "cat", "cutter" }); foreach (var id in new[] { "subhull2", "trainroll" }) World.Store.Owned.Add(id);
			foreach (var q in D.Sites.Where(q => q.W != null).Take(int.Parse(A("n") ?? "4")).ToList()) D.Open(q); await Frames(3); ui.ShowRack("shop"); await Frames(20); return;
		}
		if (view is "lamps" or "lamps2")
		{
			// the arc lamps next to the first ones: the same place at night
			if (view == "lamps2") World.Store.Owned.Add("sublamps2"); ui.LookSub("free"); S.SetOrder(0); await Frames(3); Cam.Dist = 24; Cam.Pitch = 0.16f; Cam.Yaw = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)) + 0.5f; await Frames(45); return;
		}
		if (view == "searchlight")
		{
			// a fishing boat at sea in the dark, with its lights on
			ui.LeaveSub(true); var FI = World.Fishing; if (!args.Contains("--nolamps")) World.Store.Owned.Add("boatlight"); ui.TakeBoat(hb); await Frames(3); var b = FI.Drv; var sp = SeaSpot(14); b.X = sp.X; b.Z = sp.Y; b.Hd = 0.6f; FI.Of(b).Lights = true; FI.SetOrder(2); await Frames(5); Cam.Dist = 38; Cam.Pitch = 0.25f; Cam.Yaw = MathF.Atan2(-MathF.Cos(b.Hd), -MathF.Sin(b.Hd)) + 0.75f; await Frames(60); Log.Info($"searchlight {World.CoastView.SearchOn:0.00}, day {Sky.DayF:0.00}, own {FI.Owns("boatlight")}, driving {FI.Drv != null}"); return;
		}
		if (view == "map") { ui.ShowMap(); await Frames(30); return; }
		if (view is "window" or "free") ui.LookSub(view); if (view == "free") { Cam.Dist = 19; Cam.Pitch = 0.12f; } if (view != "free") { Cam.Dist = 17; Cam.Yaw = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)) + (view == "quay" ? 1.0f : 0.5f); }
		if (view == "free") Cam.Yaw = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)) + 2.4f; await Frames(view == "sail" ? 90 : 45); Log.Info($"sub scene: {view}, {S.Depth:0.0} m deep, {S.V:0.0} m/s, drawn {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} triangles");
	}

	async System.Threading.Tasks.Task TestSub(Action<bool, string> Check)
	{
		var S = World.Sub; var T = World.T; if (S == null || World.Coast?.On != true) { Check(false, "sub: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; float tod0 = Clock.TimeOfDay; double cash0 = World.Money.Cash; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt); bool had = World.Store.Owned.Contains("sub"); string hints0 = Settings.D.HintsSeen; var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First();
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; await Frames(3); World.Store.Owned.Remove("sub"); const float dt = 0.05f; float sea = World.Coast.Level; var said = new List<string>(); var say0 = S.Say; S.Say = t => said.Add(t);
		bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); void Hold1(Key k, bool d) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); async System.Threading.Tasks.Task<bool> Until(Func<bool> f, double s = 5) { ulong t = Time.GetTicksMsec(); while (!f() && Time.GetTicksMsec() - t < s * 1000) await Frames(1); return f(); }
		bool Press(string start) { var b = ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().Where(q => q.Text.StartsWith(start) && !q.Disabled).ToList(); if (b == null || b.Count == 0) return false; b[0].EmitSignal(BaseButton.SignalName.Pressed); return true; }
		void Run(float s, Action each = null) { for (float t = 0; t < s; t += dt) { each?.Invoke(); S.Step(dt); } }
		// a new player: buys it in Vehicles, takes it, sails to deeper water by the compass' harbour behind them, dives, comes up, sails home, leaves: only with its own controls
		{
			bool none = S.Save() == null; World.Money.Cash = 400000; ui.ShowVehicles("Salvage submarine"); await Frames(2); bool buy = Press("Buy for") && World.Store.Has("sub") && World.Money.Cash == 50000; await Frames(2); bool take = Press("Take it") && S.On; await Frames(3); bool strip = ui.SubCardShown && ui.Marks.Count > 0; var home = new Vector2(S.X, S.Z); bool quay = S.AtQuay;
			Check(none && buy && take && strip && quay, $"sub: bought for € 350 000 in Vehicles ({buy}), taken ({take}) from a quay ({quay}), with strip and compass ({strip}); nothing in the save before ({none})");
			int o = S.Order; Key1(Key.W); Key1(Key.W); bool keys = S.Order == o + 2; Key1(Key.S); keys &= S.Order == o + 1; pd.Press(JoyButton.DpadUp); keys &= S.Order == o + 2; Key1(Key.L); keys &= S.Lights; pd.Press(JoyButton.X); keys &= !S.Lights; string v0 = ui.SubCam; Key1(Key.C); keys &= ui.SubCam != v0; Key1(Key.C); Key1(Key.C); keys &= ui.SubCam == v0;
			// steering home and out: towards the deepest of 16 directions
			float Best() { float b = -1, a0 = S.Hd; for (int k = 0; k < 24; k++) { float a = k * MathF.Tau / 24, w = 0; for (int r = 15; r <= 240; r += 15) { float d = sea - T.SampleH(Math.Clamp(S.X + MathF.Cos(a) * r, 0, T.W), Math.Clamp(S.Z + MathF.Sin(a) * r, 0, T.W)); if (d < 3.5f) break; w += Math.Min(d, 50); } w -= MathF.Abs(Mathf.AngleDifference(S.Hd, a)) * 20; if (w > b) { b = w; a0 = a; } } return a0; }
			S.SetOrder(2); float aim = Best(); int n = 0; Run(600, () => { if (sea - S.SeaBed > 20) { S.SetOrder(0); return; } if (n++ % 60 == 0) aim = Best(); S.InSteer = Math.Clamp(Mathf.AngleDifference(S.Hd, aim) * 2, -1, 1); }); S.InSteer = 0; float far = new Vector2(S.X, S.Z).DistanceTo(home); bool outThere = sea - S.SeaBed > 18; var q0 = (S.X, S.Z);
			Clock.Speed = 1; Hold1(Key.Ctrl, true); bool down = await Until(() => S.Under && S.Depth > 4, 12); Hold1(Key.Ctrl, false); await Frames(2); bool under = down && await Until(() => World.UnderView.On, 4); float yCam = Cam.World.Y - Cam.Sea(Cam.World.X, Cam.World.Z) ?? 9; bool camB = await Until(() => Cam.World.Y < Cam.Sea(Cam.World.X, Cam.World.Z) - 0.8f && Cam.World.Y > T.SampleH(Cam.World.X, Cam.World.Z) + 1, 4);
			{ var Mi = World.Mist; var We = World.Weather; float s0 = Mi.Strength; string wm = We.Mode, wn = We.Name; Mi.Strength = 0.8f; We.SetNow("mist"); We.Mode = "mist"; Mi.Settle(); await Frames(2); Check(World.UnderView.On && Mi.Now > 0.3f && !Mi.Shown, $"sub: no mist under water ({Mi.Now:0.00} above it)"); Mi.Strength = s0; We.Mode = wm; We.SetNow(wn); We.Mode = wm; }
			Clock.Speed = 0; bool no = !ui.LeaveSub() && S.On && said.Any(t => t.StartsWith("Come up first")); float d0 = S.Depth; Run(8, () => S.InRise = -1); bool deeper = S.Depth > d0 + 2; S.InRise = 0; float d1 = S.Depth; Run(20); bool stays = MathF.Abs(S.Depth - d1) < 2.5f;
			Clock.Speed = 1; Hold1(Key.B, true); bool blow = await Until(() => S.Blow, 3); Hold1(Key.B, false); Clock.Speed = 0; Run(30); bool up = !S.Under; await Frames(2); Clock.Speed = 1; await Until(() => !World.UnderView.On && Cam.BelowK == 0, 6); await Frames(1); Clock.Speed = 0; float clear = Cam.World.Y - Cam.Sea(Cam.World.X, Cam.World.Z) ?? 0; bool camA = clear > 0.8f && !World.UnderView.On;   // (once it has come up, not as it breaks the surface: a wave could still go over it then)
			Check(keys && outThere && down && under && camB && deeper && stays && blow && up && camA, $"sub: keys and pad ({keys}); from the quay to {sea - S.SeaBed:0} m of water in {far:0} m ({outThere}); Ctrl dives ({down}, {deeper}), it stays at its depth ({stays}), the view goes under ({under}, {camB}) and up again ({camA}, {clear:0.0} m above the waves); holding B surfaces ({blow}, {up})");
			ui.LeaveSub(); await Frames(3); bool left = !S.On && !ui.SubCardShown && World.SubView.Parked != null; Check(no && left, $"sub: under water it can't be left ({no}); at the surface it can, and it lies in a harbour then ({left})");
		}
		var spot = SeaSpot(30); void Deep(float dep = 12) { S.Put(spot.X, spot.Y, sea - dep, 1); S.Batt = 1; S.Hull = 1; S.Lights = false; }
		// battery: half speed about 8 minutes, twice as long when slow; the surface fills it in ~40 s; empty: it floats up, and may dive again after
		{
			float Lasts(int o) { S.Batt = 1; float v = S.Order = o; float t = 0; Deep(); while (t < 3000) { S.V = o == 1 ? 2 : o == 2 ? 3.5f : 5; S.Batt -= S.Drain(S.V, true) * 1; t++; if (S.Batt <= 0) break; } return t / 60; }
			float half = Lasts(2), slow = Lasts(1), full = Lasts(3); Deep(); S.Batt = 0.01f; S.SetOrder(0); Run(60); bool rose = !S.Under && said.Any(t => t.StartsWith("The battery is empty")); S.Put(spot.X, spot.Y, sea, 1); S.Batt = 0; float fill = 0; while (S.Batt < 1 && fill < 200) { S.Step(dt); fill += dt; } Run(6, () => S.InRise = -1); bool again = S.Under; S.InRise = 0;
			Check(half is > 6.5f and < 9 && slow > half * 1.6f && full < half && rose && fill is > 35 and < 45 && again, $"sub: with lamps the battery lasts {half:0.0} min at half speed, {slow:0.0} slow, {full:0.0} full; empty it floats up ({rose}); {fill:0} s at the surface fill it; then it dives again ({again})");
		}
		// hull: a short dip below its depth costs little; at 0 it floats up by itself; it won't dive until repaired; the repair ≤ € 15 000 and works with less money too
		{
			var deep = SeaSpot(38); S.Put(deep.X, deep.Y, sea - 30, 1); S.Batt = 1; S.Hull = 1; float lim = S.MaxDepth; float below = 0; { float y = S.Y; float h0 = S.Hull; Sub.HullDepth[0] = 20; Run(10); below = h0 - S.Hull; bool warned = said.Any(t => t.StartsWith("The hull creaks")); S.Hull = 0.01f; Run(60); bool rose = !S.Under && S.Hull <= 0.011f; int said0 = said.Count; Run(5, () => S.InRise = -1); bool won = !S.Under; S.InRise = 0; Sub.HullDepth[0] = lim;
				S.On = false; var hb = S.Near(spot.X, spot.Y); S.Take(hb); bool patched = MathF.Abs(S.Hull - 0.5f) < 0.01f; S.Hull = 0; double cost = S.RepairCost; World.Money.Cash = 5000; S.Repair(); bool part = S.Hull is > 0.3f and < 0.4f && World.Money.Cash < 1; World.Money.Cash = 50000; Run(1); S.Repair(); bool whole = S.Hull > 0.99f && World.Money.Cash is > 39000 and < 41000;
				Check(below is > 0.01f and < 0.25f && warned && rose && won && patched && cost == 15000 && part && whole, $"sub: ten seconds 10 m too deep cost {below * 100:0} % hull, with a warning ({warned}); at 0 it floats up ({rose}) and stays up ({won}); the crew patches it ({patched}); a repair costs at most € {cost:0} ({part}, {whole})"); }
		}
		// a storm, over a bank just deep enough to dive: in a deep trough, with down held, it once was pressed into the ground (1 run in 20 of the wild driving below, by the weather)
		{
			var Co = World.Coast; float swell = Co.Swell; double? still = Coast.Still; var (wd, wf) = (Co.WindDir, Co.Wind); Co.Swell = 7; Co.WindDir = 60; Co.Wind = null; (float x, float z, float up, float low, double t) at = (0, 0, 0, 9, 0); int banks = 0;
			for (float z = 40; z < T.W - 40; z += 12) for (float x = 40; x < T.W - 40; x += 12)
				{
					float bed = sea - T.SampleH(x, z); if (bed is < 2.5f or > 14) continue; S.Put(x, z, sea - 0.9f, 0.8f); float up = sea - (S.Y - S.Free); if (!S.Under || up is < 1.65f or > 4) continue; banks++;
					for (int k = 0; k < 40; k++) { float low = Co.Height(x, z, 100 + k * 1.7) - sea; if (up + low < at.up + at.low) at = (x, z, up, low, 100 + k * 1.7); }
				}
			Coast.Still = at.t; S.Put(at.x, at.z, sea - 0.9f, 0.8f); S.Batt = S.Hull = 1; float free = 9; int dives = S.Dives; Run(20, () => { S.InRise = -1; if (S.Under) free = Math.Min(free, S.Free); }); dives = S.Dives - dives; S.InRise = 0; Coast.Still = still; Co.Swell = swell; (Co.WindDir, Co.Wind) = (wd, wf);
			Check(banks > 0 && at.up + at.low < 0.35f && dives <= 5 && free is > -0.05f and < 9, $"sub: in a storm over a bank {at.up:0.0} m under the sea, in a trough of {at.low:0.0} m ({banks} banks), down held for 20 s: {free:0.00} m of room at least, {dives} dives");
		}
		// 500 seconds of wild driving from eight places, a quay and shallows among them: never in the ground, through a quay or out of the sea, and never stuck
		{
			// a real pocket between sandbanks (found by this test once in ten runs): whatever you do with the engine on, it comes out
			int outs = 0; foreach (var (o, st) in new[] { (3, 0f), (-1, 0f), (3, 1f), (3, -1f) }) { S.Put(2485.8f, 2587.9f, sea, -0.23f); S.Batt = S.Hull = 1; S.SetOrder(o); S.InSteer = st; S.InRise = 0.6f; float far = 0; Run(45, () => { far = Math.Max(far, new Vector2(S.X - 2485.8f, S.Z - 2587.9f).Length()); }); if (far > 15) outs++; } Check(outs == 4, $"sub: out of a pocket between sandbanks in {outs} of 4 ways of steering");
			var rnd = new Random(7); int inG = 0, dry = 0, stuck = 0; float km = 0, worst = 9; string where = "", trace = ""; var starts = new List<(float x, float z, float y)>(); foreach (float d in new[] { 5f, 8f, 14f, 22f, 30f, 38f }) { var q = SeaSpot(d); starts.Add((q.X, q.Y, d > 7 ? T.SampleH(q.X, q.Y) + 4 : sea)); } foreach (var hb in World.Coast.H.Where(h => S.Berth(h) != null).Take(2)) { var b = S.Berth(hb).Value; starts.Add((b.X, b.Y, sea)); }
			foreach (var (x, z, y) in starts)
			{
				S.Put(x, z, y, (float)rnd.NextDouble() * 6); S.Batt = 1; S.Hull = 1; float px = S.X, pz = S.Z; int k = 0, w = starts.IndexOf((x, z, y));
				Run(500, () => { if (k++ % 80 == 0) { S.SetOrder(rnd.Next(-1, 4)); S.InSteer = (float)rnd.NextDouble() * 2 - 1; S.InRise = rnd.Next(3) - 1; S.Hull = 1; S.Batt = Math.Max(S.Batt, 0.3f); } km += new Vector2(S.X - px, S.Z - pz).Length() / 1000; px = S.X; pz = S.Z; if (S.Under && S.Free < -0.35f) { inG++; if (inG == 1) trace = $"; first: start {w}, step {k}, free {S.Free:0.00}, y {S.Y:0.00}, surface {S.Sea:0.00}, level {sea:0.00}, speed {S.V:0.0}, order {S.Order}, rise {S.InRise}, steer {S.InSteer:0.0}, heading {S.Hd:0.00}, bed {S.SeaBed:0.00}, swell {World.Coast.Swell:0.00}"; if (S.Free < worst) where = $"{S.X:0},{S.Z:0}"; } worst = Math.Min(worst, S.Free); if (sea - S.SeaBed < 1.5f) dry++; });
				// now away from here: ahead or astern, with a rise
				float Gone(int o, float steer) { var a = S.Save(); S.SetOrder(o); S.InSteer = steer; S.InRise = 0.6f; var p = new Vector2(S.X, S.Z); Run(25); float g = p.DistanceTo(new Vector2(S.X, S.Z)); S.Load(a); return g; }
				var (sx, sy, sz, sh, su) = (S.X, S.Y, S.Z, S.Hd, S.Under); float g1 = Gone(3, 0), g2 = Gone(-1, 0), g3 = Gone(3, 1), g4 = Gone(3, -1); if (Math.Max(Math.Max(g1, g2), Math.Max(g3, g4)) < 12) { stuck++; where += $" stuck: start {w}, at {sx:0.0}, {sz:0.0}, {sy - sea:0.0} m, heading {sh:0.00}, under {su}, bed {T.SampleH(sx, sz) - sea:0.0} m, free {S.Free:0.00}; gone {g1:0} {g2:0} {g3:0} {g4:0}"; }
			}
			Check(inG == 0 && dry == 0 && stuck == 0 && km > 3, $"sub: {starts.Count} × 500 s of wild driving, {km:0.0} km: in the ground {inG} times (closest {worst:0.00} m {where}), aground {dry}, stuck {stuck}{trace}");
		}
		// wedged in water just deep enough, from many sides: with the engine on it always gets away
		{
			int tried = 0, held = 0; string at = ""; var rn = new Random(3); for (int k = 0; k < 40000 && tried < 40; k++)
			{
				float x = 100 + (float)rn.NextDouble() * (T.W - 200), z = 100 + (float)rn.NextDouble() * (T.W - 200), d = sea - T.SampleH(x, z); if (d is < 2.7f or > 3.1f || !T.SampleWater(x, z).presence.Equals(1f) && T.SampleWater(x, z).presence <= 0) continue; S.Put(x, z, sea, (float)rn.NextDouble() * 6.28f); if (S.Free is < -0.02f or > 0.15f) continue; tried++; S.Batt = S.Hull = 1;
				float far = 0; foreach (int o in new[] { 3, -1 }) { S.Put(x, z, sea, S.Hd); S.SetOrder(o); Run(40); far = Math.Max(far, new Vector2(S.X - x, S.Z - z).Length()); } if (far < 6) { held++; at += $" {x:0},{z:0}: {far:0.0} m"; }
			}
			Check(tried >= 20 && held == 0, $"sub: wedged in {tried} shallow places, it stayed in {held}{at}");
		}
		// saved below water and loaded: the same place, battery and hull, and you are at the wheel; other vehicles take over from it
		{
			Deep(14); S.Batt = 0.6f; S.Hull = 0.7f; S.Lights = true; var a = (S.X, S.Y, S.Z, S.Hd); string js = Saves.ToJson(Capture()); var d = Saves.FromJson(js); S.Stop(); S.Put(spot.X + 50, spot.Y, sea, 0); S.Load(d.Sub); bool same = S.On && S.Under && S.Lights && a == (S.X, S.Y, S.Z, S.Hd) && MathF.Abs(S.Batt - 0.6f) < 1e-4f && MathF.Abs(S.Hull - 0.7f) < 1e-4f; await Frames(3); same &= ui.SubCardShown;
			S.Load(null); bool old = !S.On && S.Hull == 1; Deep(); await Frames(3); var hb = World.Coast.H.FirstOrDefault(h => h.Boats.Any(q => World.Fishing.Of(q)?.St == "moor")); bool swap = true; if (hb != null) { ui.TakeBoat(hb); await Frames(3); swap = !S.On && World.Fishing.Drv != null && !ui.SubCardShown && !Cam.Below; ui.LeaveBoat(); }
			Check(same && old && swap, $"sub: saved 14 m deep and loaded, it is in the same place with the same battery and hull ({same}); a save without one loads ({old}); a boat taken out puts it away ({swap})");
		}
		// the ping: with key, pad and button; what lies within 160 m answers when its echo is back, with the right distance and side; not further; the picture has the real ground
		{
			ui.LeaveSub(true); var wr = new Coast.Wreck { X = spot.X, Z = spot.Y, Y = T.SampleH(spot.X, spot.Y), Kind = "test" }; World.Coast.Wrecks.Add(wr); float hd = 0, px = 0, pz = 0; bool spotOk = false; for (int k = 0; k < 32 && !spotOk; k++) { hd = k * MathF.Tau / 16; float r = k < 16 ? 100 : 70; px = wr.X - MathF.Cos(hd) * r; pz = wr.Z - MathF.Sin(hd) * r; spotOk = px > 200 && pz > 200 && px < T.W - 200 && pz < T.W - 200 && T.SampleH(px, pz) < sea - 7; }
			void At(float turn) { S.Put(px, pz, sea - 4, hd + turn); S.Batt = 1; } At(0.9f); await Frames(3); float b0 = S.Batt; int n0 = S.Pings; Key1(Key.R); bool key = S.Pings == n0 + 1 && S.Batt < b0; Key1(Key.R); key &= S.Pings == n0 + 1; float dist = new Vector2(wr.X - S.X, wr.Z - S.Z).Length();
			var own = S.Found.FirstOrDefault(e => e.Kind == 1 && MathF.Abs(e.At.X - wr.X) < 1); bool found = own != null && MathF.Abs(own.D - dist) < 1; S.Found.RemoveAll(e => e != own); Run(dist * 2 / Sub.PingV - 0.3f); bool early = S.Heard() == "Listening…"; Run(0.6f); string said1 = S.Heard() ?? ""; bool told = said1.StartsWith("Wreck") && said1.EndsWith("left"); Run(12); bool over = S.Heard() == null;
			At(-0.9f); pd.Press(JoyButton.LeftShoulder); key &= S.Pings == n0 + 2; S.Found.RemoveAll(e => e.Kind != 1); Run(4.5f); told &= S.Heard()?.EndsWith("right") == true; S.Put(px + MathF.Cos(hd) * -(175 - dist), pz + MathF.Sin(hd) * -(175 - dist), sea, hd); S.Ping(); bool farNo = !S.Found.Any(e => MathF.Abs(e.At.X - wr.X) < 1);
			At(0); S.Ping(); ulong t0 = Time.GetTicksUsec(); var raw = PingView.Read(T, S.PingAt, sea, S.Found.Where(e => e.Kind == 1).ToArray()); double ms = (Time.GetTicksUsec() - t0) / 1000.0; var fl = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, fl, 0, raw.Length); int same = 0, bad = 0, gold = 0; for (int j = 0; j < PingView.N; j++) for (int i = 0; i < PingView.N; i++) { int q = (j * PingView.N + i) * 2; if (fl[q] < -900) continue; if (fl[q + 1] == 1) { gold++; continue; } float h = T.SampleH(S.PingAt.X + (i - PingView.N / 2 + 0.5f) * PingView.St, S.PingAt.Z + (j - PingView.N / 2 + 0.5f) * PingView.St) - S.PingAt.Y; if (MathF.Abs(h - fl[q]) < 0.01f) same++; else bad++; }
			Clock.Speed = 1; await Until(() => World.PingView.Shown, 3); bool shown = World.PingView.Shown; Clock.Speed = 0; Run(Sub.PingLast + 1); await Frames(2); bool gone = !World.PingView.Shown; World.Coast.Wrecks.Remove(wr);
			Check(spotOk && key && found && early && told && over && farNo && same > 500 && bad == 0 && gold > 5 && shown && gone, $"sub: R and LB ping once, with a pause ({key}); a wreck {dist:0} m off answers ({found}), not before its echo is back ({early}): \"{said1}\" ({told}), then silence ({over}); one beyond 160 m does not ({farNo}); the picture: {same} points on the real ground, {bad} off, {gold} gold, read in {ms:0.0} ms on a worker; shown {shown}, gone {gone}");
		}
		// what you hear and see of it: silent when slow, a hum at full; creaks only near what the hull stands; air when it dives; all still when paused or left
		{
			var fx = World.SubFx; bool snd0 = Settings.D.SoundFx; Settings.D.SoundFx = true; Deep(); Clock.Speed = 1; async System.Threading.Tasks.Task<float> Hum(int o) { Deep(); S.SetOrder(o); S.V = S.OrderV(o); for (int i = 0; i < 90; i++) { S.V = S.OrderV(o); await Frames(1); } ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < 1800) { S.V = S.OrderV(o); S.X = spot.X; S.Z = spot.Y; await Frames(1); } return fx.Hum; }
			float slow = await Hum(1), full = await Hum(3); int cr0 = fx.Creaks; float lim = Sub.HullDepth[0]; bool quietDeep = fx.Creaks == cr0; Deep(); Sub.HullDepth[0] = 8; bool creaks = await Until(() => fx.Creaks > cr0, 12); Sub.HullDepth[0] = lim; S.Hull = 1;
			S.Put(spot.X, spot.Y, sea, 1); await Until(() => fx.Alive == 0, 10); int a0 = fx.Alive; Hold1(Key.Ctrl, true); bool air = await Until(() => S.Under && fx.Alive > 15, 10); Hold1(Key.Ctrl, false); ui.LeaveSub(true); bool still = await Until(() => fx.Alive == 0 && fx.Hum == 0, 12); Clock.Speed = 0; Settings.D.SoundFx = snd0;
			Check(slow < 0.12f && full > 0.6f && quietDeep && creaks && a0 == 0 && air && still, $"sub: the motor is all but silent at slow ({slow:0.00}) and hums at full ({full:0.00}); the hull creaks when too deep ({creaks}), not before ({quietDeep}); air from the tanks when it dives ({air}); nothing left after leaving it ({still})");
		}
		// a first dive: three lines, one at a time, each once ever; never again on the second
		{
			Settings.D.HintsSeen = "sub"; Clock.Speed = 0; Clock.TimeOfDay = 13; var seenAt = new List<string>(); string Hint() => ui.ToastText ?? ""; async System.Threading.Tasks.Task<bool> Told(string part) { ui.ClearToast(); return await Until(() => Hint().Contains(part), 8); }
			S.Put(spot.X, spot.Y, sea, 1); await Frames(2); bool one = await Told("to dive"); if (!one) Log.Info($"sub guide: toast '{ui.ToastText}', seen {Settings.D.HintsSeen}, on {S.On}, under {S.Under}, bed {sea - S.SeaBed:0.0}, y {S.Y - sea:0.0}"); Deep(6); bool two = await Told("ping"); S.Lights = false; Clock.TimeOfDay = 1; S.Dives = 2; bool three = await Told("lamps"); string all = Settings.D.HintsSeen; Clock.TimeOfDay = 13; bool again = false; S.Put(spot.X, spot.Y, sea, 1); again |= await Told("to dive"); Deep(6); 
			Check(one && two && three && !again && all.Contains("subdive") && all.Contains("subping") && all.Contains("sublamp"), $"sub: a first dive says where to go down ({one}), what the ping does ({two}) and where the lamps are ({three}), and never again (again {again})");
			// the very first dive: exactly three, down, look, take; in the dark the lamps come in the place of the ping, and the fourth waits for the second dive
			async System.Threading.Tasks.Task<(int n, bool look, bool take, bool other)> First(float hour, string look, string wait)
			{
				Settings.D.HintsSeen = "sub"; S.Dives = 0; S.Lights = false; Clock.TimeOfDay = hour; S.Put(spot.X, spot.Y, sea, 1); int h0 = ui.SubHints; await Told("to dive"); S.InRise = -1; for (int i = 0; i < 400 && S.Depth < 8; i++) { S.InRise = -1; S.Step(0.05f); } S.InRise = 0; bool a = S.Dives == 1 && await Told(look), b = false; Hold1(Key.Ctrl, false);
				var D = World.Dive; var at = D.Root; float y = World.T.SampleH(at.X, at.Z); S.Put(spot.X, spot.Y, y + Sub.Keel + 3, 1); at = D.Root; ui.ClearToast(); await Until(() => Hint().Contains(wait), 4); var it = new Dive.Item { F = Find.Of("tin"), X = at.X, Z = at.Z, Y = S.Y - Sub.Keel - 2, Pay = 2000, Key = -1 }; var st = new Dive.Site { X = at.X, Z = at.Z, Y = it.Y, Open = true, Found = true }; it.At = st; st.Items.Add(it); D.Sites.Add(st); D.Look(); D.Step(0.05f);
				bool near = D.Near.Contains(it), item = D.Item0 == it; b = await Told("claw"); if (!b) Log.Info($"sub claw hint: near {near}, item {item}, now {D.Item0?.F.Id}, depth {S.Depth:0.0}, free {S.Free:0.0}, under {S.Under}, toast '{Hint()}', seen {Settings.D.HintsSeen}"); D.Sites.Remove(st); D.Look(); D.Item0 = null; ui.ClearToast(); await Until(() => Hint().Contains(wait), 4); int n = ui.SubHints - h0; S.Dives = 2; Deep(6); return (n, a, b, await Told(wait));
			}
			int dives0 = S.Dives; var day = await First(13, "ping", "lamps"); var night = await First(1, "lamps", "ping"); S.Dives = dives0; Clock.TimeOfDay = 13;
			Check(day is (3, true, true, false) && night is (3, true, true, true), $"sub: the first dive has three hints, by day (count, ping, claw, lamps on the next one by day) {day} and at night (count, lamps, claw, ping on the next one) {night}");
			ui.ClearToast(); ui.LeaveSub(true);
		}
		int tris = 0; { var m = Models.Get("submarine"); for (int i = 0; i < m.Lods[0].GetSurfaceCount(); i++) tris += m.Lods[0].SurfaceGetArrays(i)[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3; } Check(tris is > 5000 and < 16000, $"sub: the model has {tris} triangles (at most 16 000)");
		ui.LeaveSub(true); S.Load(null); S.H = null; S.Say = say0; if (!had) World.Store.Owned.Remove("sub"); World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0; Settings.D.HintsSeen = hints0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; Clock.TimeOfDay = tod0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
