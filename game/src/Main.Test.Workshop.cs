using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB4: the workshop (self-test "workshop"; pictures: --build=sub --view=shop|lamps|lamps2|searchlight). Every upgrade is measured where it works:
// a boat that dives, a train on a slope, a fishing boat at full speed, a plane that climbs; once without and once with it.
public partial class Main
{
	async System.Threading.Tasks.Task TestWorkshop(Action<bool, string> Check)
	{
		var S = World.Sub; var D = World.Dive; var WS = World.Shop; var T = World.T; if (S == null || World.Coast?.On != true) { Check(false, "workshop: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt), hints0 = Settings.D.HintsSeen; double cash0 = World.Money.Cash; var own0 = World.Store.Owned.ToList(); var known0 = World.Fishing.Known.ToList(); float tod0 = Clock.TimeOfDay; float sea = World.Coast.Level; const float dt = 0.05f;
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; await Frames(3); var said = new List<string>(); var say0 = (D.Say, WS.Say); D.Say = WS.Say = t => said.Add(t); D.Load(null); var O = World.Store.Owned; O.Clear();
		bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); Button Find1(string start) => ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(start) && !q.Disabled); bool Press(string start) { if (Find1(start) is not { } b) return false; b.EmitSignal(BaseButton.SignalName.Pressed); return true; }
		void Fitted(string id, bool on) { if (on) O.Add(id); else O.Remove(id); }

		// without a submarine: no workshop, not even with the parts
		{
			D.Stock.Add("hull2"); bool no = !WS.There && WS.Ready == 0 && !WS.Do("subhull2") && WS.Block(Workshop.All[0]) == "you have no submarine"; ui.ShowRack("shop"); await Frames(2); no &= ui.SheetNode == null; D.Stock.Clear(); Check(no && Workshop.All.All(f => Find.Of(f.Part)?.What == "part") && Workshop.All.Select(f => f.Part).Distinct().Count() == Workshop.All.Length, "workshop: only with a submarine; every upgrade has its own part");
		}
		// a new player comes home with a part: unloads with Space, reads that the workshop can fit it, opens it with G, presses the button, and dives deeper
		{
			O.Add("sub"); var c = Cam.Target; ui.TakeSub(S.Near(c.X, c.Z)); await Frames(3); World.Money.Cash = 20000; D.Hold.Add(new Dive.Item { F = Find.Of("hull2"), Key = -1 }); D.Hold.Add(new Dive.Item { F = Find.Of("rack2"), Key = -1 }); said.Clear(); Key1(Key.Space); bool told = said.Any(t => t.Contains("workshop can fit")); await Frames(3);
			var strip = ui.FindChildren("*", "Button", true, false).OfType<Button>().Any(q => q.Text.StartsWith("Workshop: 2 parts")); Key1(Key.G); await Frames(3); float d0 = S.MaxDepth; int r0 = D.Rack; bool page = Find1("Fit · € 15.000") != null; int j0 = WS.Jobs; bool did = Press("Fit · € 15.000"); await Frames(3); float d1 = S.MaxDepth;
			bool poor = Find1("Fit") == null && WS.Ready == 0; World.Money.Cash = 50000; ui.ShowRack("shop"); await Frames(3); bool did2 = Press("Fit · € 15.000"); await Frames(3); bool scroll = ui.SheetNode.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Any(q => q.GetVScrollBar() is { Visible: true } v && v.MaxValue > v.Page + 1);
			Check(told && strip && page && did && did2 && d0 == 45 && d1 == 95 && r0 == 6 && D.Rack == 8 && WS.Jobs == j0 + 2 && poor && World.Money.Cash == 35000 && D.Stock.Count == 0 && !scroll, $"workshop: a part brought home: told ({told}), a button on the strip ({strip}), fitted with two presses ({did}, {did2}): safe to {d0:0} → {d1:0} m, rack {r0} → {D.Rack}; not without the money ({poor}); the page needs no scrolling ({!scroll})");
			// order and place: hull 4 not before hull 3, not away from a quay; saved with the store
			D.Stock.AddRange(new[] { "hull4", "hull3" }); World.Money.Cash = 1e6; var h4 = Array.Find(Workshop.All, f => f.Id == "subhull4"); bool early = !WS.Do("subhull4") && WS.Block(h4).Contains("before"); var home = (S.X, S.Z); var sp = SeaSpot(30); S.Put(sp.X, sp.Y, sea, 0); bool away = !WS.Do("subhull3"); S.Put(home.X, home.Z, sea, 0); bool ok = WS.Do("subhull3") && WS.Do("subhull4") && S.MaxDepth == 245;
			var sv = Saves.FromJson(Saves.ToJson(Capture())); Check(early && away && ok && sv.Owned.Contains("subhull4") && sv.Owned.Contains("subrack2"), $"workshop: one after the other ({early}), only at a quay ({away}), three hulls: {S.MaxDepth:0} m; in the save");
			// what you never found can be ordered once enough wrecks are searched, dear; when its part turns up later the harbour buys it
			var ss = D.Sites.Where(s => s.W != null).ToList(); var f = Array.Find(Workshop.All, q => q.Id == "subbatt2"); bool wait = !WS.Orders && !WS.Do("subbatt2"); foreach (var s in ss.Take(6)) D.Open(s); World.Money.Cash = 1e6; bool got = WS.Orders && WS.Do("subbatt2") && World.Money.Cash == 1e6 - f.Price * 3 - 20000; D.Stock.Add("batt2"); double was = World.Money.Cash; D.Stock.Add("batt3"); bool spare = D.SellTreasure("batt2") && World.Money.Cash > was && !D.SellTreasure("batt3");
			Check(wait && got && spare, $"workshop: a part never found is ordered after {WS.Enough} wrecks ({wait}, {got}) for € {Trein.Money.F(WS.Dear(f))}; a spare one can be sold, one you still need not ({spare})");
			ui.CloseSheet(); ui.LeaveSub(true); await Frames(2); World.Money.Cash = 1e6; D.Stock.Clear(); D.Stock.Add("batt3"); ui.ShowVehicles("Salvage submarine"); await Frames(3); bool door = Press("Finds and workshop"); await Frames(3); bool fit = Press("Fit · € 30.000"); Check(door && fit && WS.Has("subbatt3"), $"workshop: also from Vehicles, with the boat at its quay ({door}, {fit})"); ui.CloseSheet();
		}
		// the submarine, measured: how long the battery lasts at half speed, how loud the screw is, how far the lamps show the ground
		{
			O.Clear(); O.Add("sub"); var sp = SeaSpot(38); (float batt, float noise, int seen) Go(params string[] ids)
			{
				foreach (var i in ids) O.Add(i); D.Load(null); S.On = true; S.Put(sp.X, sp.Y, sea - 12, 0); S.Batt = S.Hull = 1; S.Lights = true; S.SetOrder(2); float n = 0; float hd = 0; for (float t = 0; t < 30; t += dt) { S.InSteer = 0.6f; S.Step(dt); n = Math.Max(n, S.Noise); hd = S.Hd; } float b = 1 - S.Batt; D.Seen1.Clear(); S.Put(sp.X, sp.Y, sea - 12, 0); D.Look(); int c = D.Seen1.Count; foreach (var i in ids) O.Remove(i); return (b, n, c);
			}
			var a = Go(); var b2 = Go("subbatt2"); var b3 = Go("subbatt2", "subbatt3"); var q = Go("subquiet"); var l = Go("sublamps2"); S.Stop();
			Check(MathF.Abs(a.batt / b2.batt - 1.5f) < 0.03f && MathF.Abs(a.batt / b3.batt - 2.2f) < 0.05f && a.noise > 0.3f && q.noise == 0 && q.batt < a.batt * 0.9f && l.seen > a.seen && b2.noise == a.noise && l.batt == a.batt,
				$"workshop: 30 s at half speed takes {a.batt * 100:0.0} % of the battery, {b2.batt * 100:0.0} % and {b3.batt * 100:0.0} % with the bigger ones; the screw's noise {a.noise:0.00}, quiet screw {q.noise:0.00}; the lamps show {a.seen} squares of ground, arc lamps {l.seen}");
		}
		// trains: up a long slope at full power, and rolling out on the level; on a line of their own
		{
			const float y = 300; var net = new TrackNet(); var tr = new Trains(net) { Fitted = id => O.Contains(id) }; net.AddPieces(null, new List<Piece> { new() { L = 6000, Y0 = y, Y1 = y } }); net.AddPieces(null, new List<Piece> { new() { Z0 = 200, L = 9000, Y0 = y, Y1 = y + 135 } }); 
			float Climb() { var t = tr.Add(new Vector3(400, y, 200), 6, false); if (t.Head.Dir < 0) { tr.Remove(t); return -1; } t.Rev = 1; t.Throttle = 1; t.Brake = 0; for (int i = 0; i < 9000 && t.Dist < 7500; i++) tr.Step(0.1); float v = t.Kmh; tr.Remove(t); return v; } float Roll() { var t = tr.Add(new Vector3(400, y, 0), 6, false); t.Rev = 1; t.V = 8; t.Throttle = 0; t.Brake = 0; for (int i = 0; i < 12000 && t.V > 0.01f; i++) tr.Step(0.1); float d = t.Dist; tr.Remove(t); return d; }
			float c0 = Climb(), r0 = Roll(); Fitted("trainheat", true); float c1 = Climb(), r1 = Roll(); Fitted("trainheat", false); Fitted("trainroll", true); float r2 = Roll(); Fitted("trainroll", false); float c3 = Climb();
			Check(c0 > 20 && c1 > c0 * 1.03f && c1 < c0 * 1.12f && r1 == r0 && r2 > r0 * 1.15f && r2 < r0 * 1.3f && c3 == c0, $"workshop, trains: up 1.5 % with six coaches {c0:0.0} km/h, with the superheater {c1:0.0}; rolling out from 29 km/h {r0:0} m, with roller bearings {r2:0} m; taken out again as before ({c3 == c0})");
			var sf = World.TrainsView.Sfx; bool wired = World.Trains.PowerMul == 1; Fitted("trainheat", true); wired &= World.Trains.PowerMul == 1.1f; Fitted("trainheat", false); int Loud(AudioStreamWav w) { int m = 0; for (int i = 0; i + 1 < w.Data.Length; i += 2) m = Math.Max(m, Math.Abs((int)(short)(w.Data[i] | w.Data[i + 1] << 8))); return m; }
			Check(wired && sf.Whistle3.GetLength() > 1.9 && Loud(sf.Whistle3) is > 6000 and < 31000 && Loud(sf.Hammer) is > 6000 and < 31000 && World.Trains.Fitted("trainwhistle") == false, $"workshop: your own trains get it ({wired}); the brass whistle ({sf.Whistle3.GetLength():0.0} s, peak {Loud(sf.Whistle3)}) and the hammer ({Loud(sf.Hammer)}) are neither silent nor clipped");
		}
		var fleet = World.Coast.H.SelectMany(h => h.Boats).Select(b => (b, b.X, b.Y, b.Z, b.Hd, st: World.Fishing.Of(b))).Where(q => q.st != null).Select(q => (q.b, q.X, q.Y, q.Z, q.Hd, q.st, q.st.St, q.st.Wait, q.st.Lights)).ToList();
		// the fishing boat: its best speed; its searchlight burns only at night, with the lights on, and when it is fitted
		{
			var FI = World.Fishing; float v0 = FI.SpeedMax; Fitted("boatscrew", true); float v1 = FI.SpeedMax; Fitted("boatscrew", false); var h = World.Coast.H.First(q => q.Boats.Any(b => FI.Of(b)?.St == "moor")); var b0 = h.Boats.First(b => FI.Of(b)?.St == "moor"); var was = (b0.X, b0.Z, b0.Hd); FI.Take(h); var b1 = FI.Drv; var st = FI.Of(b1); bool lights0 = st.Lights; var at = (b1.X, b1.Z, b1.Hd);
			async System.Threading.Tasks.Task<float> Lit(bool own, bool on, float hour) { Fitted("boatlight", own); st.Lights = on; Clock.TimeOfDay = hour; await Frames(50); return World.CoastView.SearchOn; } float n1 = await Lit(true, true, 0.5f), n2 = await Lit(true, false, 0.5f), n3 = await Lit(false, true, 0.5f), n4 = await Lit(true, true, 13); Fitted("boatlight", false); st.Lights = lights0; FI.Leave(); Clock.TimeOfDay = tod0;
			Check(v1 == v0 + 1.5f && n1 > 0.9f && n2 < 0.05f && n3 < 0.05f && n4 < 0.05f, $"workshop, boat: {v0 * 1.944f:0.0} → {v1 * 1.944f:0.0} knots; the searchlight at night {n1:0.0}, lights off {n2:0.0}, not fitted {n3:0.0}, by day {n4:0.0}"); await Frames(2);
		}
		// your boat is there as far from home as the sea goes (it was gone 2.6 km from its harbour)
		{
			var FI = World.Fishing; var h = World.Coast.H.First(q => q.Boats.Any(b => FI.Of(b)?.St == "moor")); var at = Vector2.Zero; float far = 0; for (float z = 150; z < T.W - 150; z += 90) for (float x = 150; x < T.W - 150; x += 90) { float d = new Vector2(x - h.X, z - h.Z).Length(); if (d > far && T.SampleH(x, z) < sea - 6) { far = d; at = new Vector2(x, z); } }
			FI.Take(h); var b = FI.Drv; b.X = at.X; b.Z = at.Y; Cam.Target = new Vector3(at.X, sea, at.Y); Cam.Dist = 60; ulong t0 = Time.GetTicksMsec(); await Frames(5); while (!World.CoastView.Shown(b) && Time.GetTicksMsec() - t0 < 4000 || Time.GetTicksMsec() - t0 < 700) await Frames(1); bool there = World.CoastView.Shown(b); FI.Leave();
			Check(far > 2700 && there, $"boat: {far:0} m from its harbour you still see the boat you steer ({there})"); (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; await Frames(5);
		}
		// the Staggerwing climbs better, the Beaver doesn't
		{
			var PL = World.Plane; float Climb(Plane.Spec k) { PL.K = k; PL.P = new Vector3(T.W / 2, 900, T.W / 2); PL.Q = Quaternion.Identity; PL.V = new Vector3(55, 0, 0); PL.W = Vector3.Zero; PL.Gear = 0; PL.GearPos = 0; PL.Flaps = 0; PL.FlapPos = 0; PL.Crashed = false; PL.OnWater = false; PL.ParkBrake = false; PL.Brake = 0; PL.Roll = PL.Yaw = PL.Pitch = 0; PL.On = true; float y0 = PL.P.Y + 55 * 55 / 19.62f; for (int i = 0; i < 2000; i++) { PL.Thr = 1; PL.Update(0.01f); } float g = PL.P.Y - y0 + (PL.V.LengthSquared()) / 19.62f; PL.On = false; return g; } float a = Climb(Plane.Stag), b = Climb(Plane.Beaver); Fitted("stagengine", true); float a1 = Climb(Plane.Stag), b1 = Climb(Plane.Beaver); Fitted("stagengine", false);
			Check(a1 > a + 2 && MathF.Abs(b1 - b) < 0.5f, $"workshop, plane: in 20 s at full power the Staggerwing gains {a:0} m (height and speed together), with the engine from the wreck {a1:0} m; the Beaver {b:0} and {b1:0} m");
		}
		foreach (var q in fleet) { q.b.X = q.X; q.b.Y = q.Y; q.b.Z = q.Z; q.b.Hd = q.Hd; q.st.St = q.St; q.st.Wait = q.Wait; q.st.Lights = q.Lights; q.st.V = 0; q.st.Nav = null; }   // every boat back at its own mooring
		D.Say = say0.Item1; WS.Say = say0.Item2; ui.CloseSheet(); ui.LeaveSub(true); D.Load(null); S.Load(null); S.H = null; O.Clear(); foreach (var i in own0) O.Add(i); World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0; Settings.D.HintsSeen = hints0; World.Fishing.Known.Clear(); foreach (var k in known0) World.Fishing.Known.Add(k); Clock.TimeOfDay = tod0;
		win.Size = size0; Guide = guide0; Pad.Active = pad0; ui.Visible = vis0; ui.Rebuild(); (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Clock.Speed = sp0; await Frames(3);
	}
}
