using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB2, the salvage submarine: the scenario --build=sub --view=quay|sail|dive|window|free|cross|up|map|vehicles [--depth=14 --hour= --wx=storm --nolamps] (--size=8192 --seed=7 for all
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
			Clock.Speed = 0; bool no = !ui.LeaveSub() && S.On && said.Any(t => t.StartsWith("Come up first")); float d0 = S.Depth; Run(8, () => S.InRise = -1); bool deeper = S.Depth > d0 + 2; S.InRise = 0; float d1 = S.Depth; Run(20); bool stays = MathF.Abs(S.Depth - d1) < 2.5f;
			Clock.Speed = 1; Hold1(Key.B, true); bool blow = await Until(() => S.Blow, 3); Hold1(Key.B, false); Clock.Speed = 0; Run(30); bool up = !S.Under; await Frames(2); Clock.Speed = 1; await Until(() => !World.UnderView.On, 4); Clock.Speed = 0; bool camA = Cam.World.Y > Cam.Sea(Cam.World.X, Cam.World.Z);
			Check(keys && outThere && down && under && camB && deeper && stays && blow && up && camA, $"sub: keys and pad ({keys}); from the quay to {sea - S.SeaBed:0} m of water in {far:0} m ({outThere}); Ctrl dives ({down}, {deeper}), it stays at its depth ({stays}), the view goes under ({under}, {camB}) and up again ({camA}); holding B surfaces ({blow}, {up})");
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
		// 500 seconds of wild driving from eight places, a quay and shallows among them: never in the ground, through a quay or out of the sea, and never stuck
		{
			var rnd = new Random(7); int inG = 0, dry = 0, stuck = 0; float km = 0, worst = 9; string where = ""; var starts = new List<(float x, float z, float y)>(); foreach (float d in new[] { 5f, 8f, 14f, 22f, 30f, 38f }) { var q = SeaSpot(d); starts.Add((q.X, q.Y, d > 7 ? T.SampleH(q.X, q.Y) + 4 : sea)); } foreach (var hb in World.Coast.H.Where(h => S.Berth(h) != null).Take(2)) { var b = S.Berth(hb).Value; starts.Add((b.X, b.Y, sea)); }
			foreach (var (x, z, y) in starts)
			{
				S.Put(x, z, y, (float)rnd.NextDouble() * 6); S.Batt = 1; S.Hull = 1; float px = S.X, pz = S.Z; int k = 0;
				Run(500, () => { if (k++ % 80 == 0) { S.SetOrder(rnd.Next(-1, 4)); S.InSteer = (float)rnd.NextDouble() * 2 - 1; S.InRise = rnd.Next(3) - 1; S.Hull = 1; S.Batt = Math.Max(S.Batt, 0.3f); } km += new Vector2(S.X - px, S.Z - pz).Length() / 1000; px = S.X; pz = S.Z; if (S.Under && S.Free < -0.35f) { inG++; if (S.Free < worst) where = $"{S.X:0},{S.Z:0}"; } worst = Math.Min(worst, S.Free); if (sea - S.SeaBed < 1.5f) dry++; });
				// now away from here: ahead or astern, with a rise
				float Gone(int o, float steer) { var a = S.Save(); S.SetOrder(o); S.InSteer = steer; S.InRise = 0.6f; var p = new Vector2(S.X, S.Z); Run(25); float g = p.DistanceTo(new Vector2(S.X, S.Z)); S.Load(a); return g; }
				if (Math.Max(Math.Max(Gone(3, 0), Gone(-1, 0)), Math.Max(Gone(3, 1), Gone(3, -1))) < 12) stuck++;
			}
			Check(inG == 0 && dry == 0 && stuck == 0 && km > 3, $"sub: {starts.Count} × 500 s of wild driving, {km:0.0} km: in the ground {inG} times (closest {worst:0.00} m {where}), aground {dry}, stuck {stuck}");
		}
		// saved below water and loaded: the same place, battery and hull, and you are at the wheel; other vehicles take over from it
		{
			Deep(14); S.Batt = 0.6f; S.Hull = 0.7f; S.Lights = true; var a = (S.X, S.Y, S.Z, S.Hd); string js = Saves.ToJson(Capture()); var d = Saves.FromJson(js); S.Stop(); S.Put(spot.X + 50, spot.Y, sea, 0); S.Load(d.Sub); bool same = S.On && S.Under && S.Lights && a == (S.X, S.Y, S.Z, S.Hd) && MathF.Abs(S.Batt - 0.6f) < 1e-4f && MathF.Abs(S.Hull - 0.7f) < 1e-4f; await Frames(3); same &= ui.SubCardShown;
			S.Load(null); bool old = !S.On && S.Hull == 1; Deep(); await Frames(3); var hb = World.Coast.H.FirstOrDefault(h => h.Boats.Any(q => World.Fishing.Of(q)?.St == "moor")); bool swap = true; if (hb != null) { ui.TakeBoat(hb); await Frames(3); swap = !S.On && World.Fishing.Drv != null && !ui.SubCardShown && !Cam.Below; ui.LeaveBoat(); }
			Check(same && old && swap, $"sub: saved 14 m deep and loaded, it is in the same place with the same battery and hull ({same}); a save without one loads ({old}); a boat taken out puts it away ({swap})");
		}
		int tris = 0; { var m = Models.Get("submarine"); for (int i = 0; i < m.Lods[0].GetSurfaceCount(); i++) tris += m.Lods[0].SurfaceGetArrays(i)[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3; } Check(tris is > 5000 and < 16000, $"sub: the model has {tris} triangles (at most 16 000)");
		ui.LeaveSub(true); S.Load(null); S.H = null; S.Say = say0; if (!had) World.Store.Owned.Remove("sub"); World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0; Settings.D.HintsSeen = hints0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; Clock.TimeOfDay = tod0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
