using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SM1: sea monsters while fishing. Scenario --build=fishmonster --view=signs|hold|lamps|off|setting [--t=<s in it> --wx= --hour= --cam=…] and self-test "fishmonsters".
public partial class Main
{
	async System.Threading.Tasks.Task SetupFishMonster()
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}="))?[(n.Length + 3)..]; string view = A("view") ?? "hold"; float t = float.Parse(A("t") ?? (view == "signs" ? "18" : "6")); var F = World.Fishing; var B = F.Beasts; Settings.D.SeaMonsters = 2; Settings.D.Fright = 1; CloseBuild();
		if (view == "setting") { ui.ShowSettings(null, "play"); await Frames(10); return; }
		if (A("hour") is { } h) Clock.TimeOfDay = float.Parse(h); if (A("wx") is { } wx) { World.Weather.SetNow(wx); World.Weather.AutoT = 1e9f; } ui.Visible = true; World.Store.Owned.Add("sonar"); F.SonarOn = true; F.Log1.Trips = 5; F.Log1.Hint = 3;
		var hb = World.Coast.H.First(q => F.G.Any(g => g.H == q && F.SeaDepth(g.X, g.Z) > 20)); ui.TakeBoat(hb); var b = F.Drv; var s = F.Of(b); var g = F.G.First(q => q.H == hb && F.SeaDepth(q.X, q.Z) > 20); var sh = F.Shoal(g); b.X = sh.X; b.Z = sh.Z; b.Hd = 0.5f; F.SetOrder(1); s.V = 1.8f; F.NetButton(); s.Net = 1; s.Fill = 60; F.Put(s, "cod", 120, 30); await Frames(4);
		// (stepped here, not by frames: a picture takes no longer when drawing is slow)
		void Run(Func<bool> until) { for (int i = 0; i < 6000 && !until(); i++) F.Step(0.05f, Cam.World); } Clock.Speed = 0; B.Begin(); if (view != "signs") Run(() => B.St != "signs"); if (view == "lamps") s.Lights = true; if (view == "off") { B.Shine = 5.9f; s.Lights = true; B.Up = true; Run(() => B.St == "off"); }
		World.FishBeasts.AtOnce = true; if (args.Any(q => q.StartsWith("--frames"))) { World.FishBeasts.AtOnce = false; Clock.Speed = 1; return; } Run(() => B.T0 >= (view == "off" ? 1.5f : t)); await Frames(4); if (view == "hold" || view == "lamps") { Cam.Yaw = MathF.Atan2(-MathF.Cos(b.Hd), -MathF.Sin(b.Hd)) + 2.15f; Cam.Dist = 25; Cam.Pitch = 0.24f; } if (args.Contains("--near")) { F.SonarOn = false; ui.Visible = false; } await Frames(6); Log.Info($"fish monster scene: {view}, {B.St} {B.T0:0.0} s, at {B.P - new Vector3(b.X, World.Coast.Level, b.Z)}, hull {B.Hull:0.00}, {World.FishBeasts.Tris} triangles, {F.SeaDepth(b.X, b.Z):0} m");
	}

	/// one skipper on worker-free game steps: trips from the quay to a shoal in deep water, some hauls, home, sold. How it meets a squid: "stay" (the lamps), "pull", "cut", "flee", "sleep" (does nothing)
	class Skipper
	{
		readonly Fishing F; readonly Coast.Harbour H; readonly Coast.Boat B; readonly Fishing.Ground G; readonly FishMonsters M; public double Day; public string Way = "stay"; public readonly List<(double pay, bool met, string how, float hull)> Trips = new(); public readonly Money Cash = new(); public float LeastSigns = 1e9f, Sunk = 1; float signs;
		public Skipper(Terrain T, Coast C, Coast.Harbour h, bool with, Func<bool> on, int seed)
		{
			H = h; B = h.Boats[0]; F = new Fishing { Money = Cash, Gear = new Store(), Days = () => Day, Night = () => (int)Math.Floor(Day * 7) % 4 == 0, Rough = () => 0.1f }; if (with) F.Beasts = M = new FishMonsters(seed) { F = F, T = T, C = C, Days = () => Day, Setting = on, Gentle = () => false }; F.Init(C, T, 7); G = F.G.First(q => q.H == h && F.SeaDepth(q.X, q.Z) > 22); F.Take(h, B); F.Log1.Hint = 3;
		}
		public void Trip(double days = 0.4)
		{
			var s = F.Of(B); Day += days; double cash = Cash.Cash; G.Stock = 0.8f; int met0 = M?.Meetings ?? 0; M?.NewTrip(); if (M != null) M.Last = null; var mk = F.MarketOf(H); foreach (var k in Fishing.Kinds) mk.Dem[k.name] = 1; mk.O = null; mk.Next = 1e9; var p0 = F.Shoal(G); B.X = p0.X - 60; B.Z = p0.Z; B.Hd = 0; s.V = 5; s.Mend = 0; s.NetSt = null; int hauls = 0; string was = null; bool pressed = false;
			for (float t = 0; t < 1400 && hauls < 3; t += 0.1f)
			{
				if (was != null && s.NetSt == null) hauls++; was = s.NetSt; var q = F.Shoal(G); float d = new Vector2(q.X - B.X, q.Z - B.Z).Length(), da = Mathf.AngleDifference(B.Hd, MathF.Atan2(q.Z - B.Z, q.X - B.X)); F.InSteer = Math.Clamp(da * 2, -1, 1); s.NetD = q.Y < 0.35f ? 0 : q.Y < 0.68f ? 1 : 2;
				if (M?.St == "signs") { signs += 0.1f; pressed = false; if (Way == "flee" && M.T0 > 9 && s.NetSt == "out") F.NetButton(); if (Way != "flee" && s.NetSt == null && !s.NetWant) F.NetButton(); }
				else if (M?.Holding == true) { if (signs > 0) LeastSigns = Math.Min(LeastSigns, signs); signs = 0; if (Way == "stay" && !pressed && M.T0 > 1.5f) { s.Lights = pressed = true; } if (Way == "pull") F.SetOrder(3); if (Way == "cut" && M.T0 > 2) F.NetButton(); }
				else if (s.NetSt == null && !s.NetWant) { signs = 0; if (d < 45) F.NetButton(); else F.SetOrder(d < 110 ? 2 : 3); } else if (s.NetSt == "out" && s.Strain > 0.68f) F.NetButton(); else if (s.NetSt == "out") F.SetOrder(1);
				F.Step(0.1f, new Vector3(1e6f, 0, 1e6f)); if (M != null) Sunk = Math.Min(Sunk, M.Hull);
			}
			B.X = H.X + MathF.Cos(H.Rot) * 30; B.Z = H.Z + MathF.Sin(H.Rot) * 30; s.V = 0; float hull = M?.Hull ?? 1; if (M != null) M.St = ""; if (s.Kg > 0) { foreach (var l in s.Lots) l.Age = 100; F.Sell(); } else F.Log1.Trips++; if (M?.Damaged == true) M.Repair(); Trips.Add((Cash.Cash - cash, (M?.Meetings ?? 0) > met0, M?.Last, hull));
		}
		public string Books => string.Join(",", Trips.Select(t => t.pay.ToString("R"))) + "|" + B.X.ToString("R") + "|" + F.Log1.Trips + "|" + F.Log1.Torn; public void Off() { F.Leave(); }
	}

	async System.Threading.Tasks.Task TestFishMonsters(Action<bool, string> Check)
	{
		var C = World.Coast; var T = World.T; var F0 = World.Fishing; var h = C?.On == true ? C.H.FirstOrDefault(q => q.Boats.Count > 0 && F0.G.Any(g => g.H == q && F0.SeaDepth(g.X, g.Z) > 22)) : null; if (h == null) { Check(false, "fishmonsters: no harbour with fish in deep water"); return; }
		var gulls0 = C.Gulls.ToList(); var boats0 = C.H.SelectMany(q => q.Boats).Select(b => (b, b.X, b.Y, b.Z, b.Hd, b.Pitch, b.Roll)).ToList(); void Back() { C.Gulls.Clear(); C.Gulls.AddRange(gulls0); foreach (var (b, x, y, z, hd, p, r) in boats0) { b.X = x; b.Y = y; b.Z = z; b.Hd = hd; b.Pitch = p; b.Roll = r; } } ulong t0 = Time.GetTicksMsec();
		Skipper Sail(int n, string way, bool with = true, bool on = true, double days = 0.4, int seed = 1) { var k = new Skipper(T, C, h, with, () => on, seed) { Way = way }; for (int i = 0; i < n; i++) k.Trip(days); k.Off(); Back(); return k; }
		// without the setting: the same as without any of it, to the cent
		var none = Sail(200, "stay", false); await Frames(1); var off = Sail(200, "stay", true, false); await Frames(1); Check(none.Books == off.Books && none.Trips.Count == 200 && none.Trips.Average(t => t.pay) > 3000, $"fishmonsters: with the setting off 200 trips are the same, number for number ({none.Books == off.Books}; € {none.Trips.Average(t => t.pay):0} a trip)");
		// with it: about one rested trip in four, never in the first three, signs first, two days of rest
		var stay = Sail(200, "stay", days: 2.1); await Frames(1); int met = stay.Trips.Count(t => t.met), early = stay.Trips.Take(3).Count(t => t.met); double quiet = stay.Trips.Where(t => !t.met).Average(t => t.pay), brave = stay.Trips.Where(t => t.met).Average(t => t.pay); var busy = Sail(60, "stay", days: 0.4); int gap = 99; { int last = -99; for (int i = 0; i < busy.Trips.Count; i++) if (busy.Trips[i].met) { gap = Math.Min(gap, i - last); last = i; } }
		Check(met is >= 34 and <= 70 && early == 0 && gap >= 5 && stay.LeastSigns >= 20, $"fishmonsters: {met} of 200 rested trips have a meeting, {early} of the first three; at least {gap} trips of 0.4 days between two; the signs last {stay.LeastSigns:0} s or more"); await Frames(1);
		// what each way brings (only trips with a meeting are counted)
		(double pay, int n, float hull, string how) Way(string w) { var k = Sail(110, w, days: 2.1, seed: 3); var m = k.Trips.Where(t => t.met).ToList(); return (m.Count == 0 ? 0 : m.Average(t => t.pay), m.Count, k.Sunk, string.Join(" ", m.GroupBy(t => t.how).Select(g => $"{g.Key} {g.Count()}"))); }
		var flee = Way("flee"); await Frames(1); var pull = Way("pull"); await Frames(1); var cut = Way("cut"); await Frames(1); var sleep = Way("sleep"); await Frames(1);
		Check(brave >= 1.2 * quiet && flee.pay <= quiet * 1.02 && flee.pay > quiet * 0.6 && flee.how.StartsWith("fled") && flee.hull == 1 && pull.how.Contains("pulled") && cut.how.StartsWith("cut") && cut.pay < quiet && sleep.pay < quiet && sleep.hull > 0.5f, $"fishmonsters: a quiet trip € {quiet:0}; staying with the lamps € {brave:0} ({brave / quiet:0.00} ×), sailing on € {flee.pay:0} ({flee.how}), pulling € {pull.pay:0} ({pull.how}), cutting € {cut.pay:0} ({cut.how}), doing nothing € {sleep.pay:0} ({sleep.how}, hull {sleep.hull:0.00})");
		// at the helm of the real boat, by keys and pad; the view; the hull: half speed, towed home, repaired, saved
		{
			var F = World.Fishing; var B = F.Beasts; int set0 = Settings.D.SeaMonsters, fright0 = Settings.D.Fright, sp0 = Clock.Speed; var saved0 = F.Save(); double cash0 = World.Money.Cash; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt); bool vis0 = ui.Visible, pad0 = Pad.Active, guide0 = Guide; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var st0 = F.S.ToDictionary(q => q.Key, q => (q.Value.St, q.Value.Wait)); var stock0 = F.G.Select(g => g.Stock).ToList(); var says = new List<string>(); var say0 = F.Say; F.Say = t => { says.Add(t); say0(t); };
			Settings.D.SeaMonsters = 2; Settings.D.Fright = 1; ui.Visible = true; Pad.Active = false; Guide = false; World.Money.Cash = 50000; ui.TakeBoat(h, h.Boats[0]); var b = F.Drv; var s = F.Of(b); var g = F.G.First(q => q.H == h && F.SeaDepth(q.X, q.Z) > 22); Clock.Speed = 0; await Frames(3);
			void Step(float sec, Func<bool> stop = null) { for (float t = 0; t < sec && stop?.Invoke() != true; t += 0.05f) F.Step(0.05f, new Vector3(b.X, 0, b.Z)); } void Press(Key k) { foreach (bool d in new[] { true, false }) ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = d }); }
			void Held() { var p = F.Shoal(g); b.X = p.X; b.Z = p.Z; s.Mend = 0; s.NetSt = null; s.Snag = s.Torn = false; F.SetOrder(1); s.V = 1.8f; F.NetButton(); s.Net = 1; s.Fill = 50; s.Strain = 0.3f; B.Hull = 1; Clock.Speed = 8; B.Begin(); Step(B.Signs + 3, () => B.Holding); }
			Held(); bool slow = Clock.Speed == 1; Clock.Speed = 0; for (ulong w = Time.GetTicksMsec(); !World.FishBeasts.Shown && Time.GetTicksMsec() - w < 8000;) await Frames(1); bool seen = World.FishBeasts.Shown, dark = !s.Lights; string act = ui.BoatAction().text; bool told = says.Any(t => t.StartsWith("The gulls")) && says.Any(t => t.StartsWith("The shoal scatters")) && says.Any(t => t.StartsWith("A giant squid holds")); Press(Key.L); bool lit = s.Lights; float f0 = s.Fill; Step(20, () => !B.Holding); bool lamps = B.Last == "lamps" && s.Fill >= f0 * 2 && s.NetSt == "haul"; Step(20); lamps &= s.Kg >= 100;
			Held(); Clock.Speed = 0; await Frames(2); double c0 = World.Money.Cash; ui.BoatPad(JoyButton.A); bool snip = B.Last == "cut" && c0 - World.Money.Cash == FishMonsters.CutCost && s.NetSt == null && s.Mend > 0; Step(10);
			Held(); Clock.Speed = 0; Press(Key.W); Press(Key.W); Step(30, () => !B.Holding); bool tug = B.Last is "pulled" or "torn"; Held(); Clock.Speed = 0; ui.LeaveBoat(); bool left = B.St == "" && F.Drv == null; await Frames(2); bool gone = !World.FishBeasts.Shown; ui.TakeBoat(h, h.Boats[0]); s = F.Of(b); await Frames(2);
			Check(slow && seen && dark && told && act.StartsWith("Cut the net") && lit && lamps && snip && tug && left && gone, $"fishmonsters: at the helm: time back to 1× ({slow}), signs told ({told}), squid seen ({seen}), lamps out ({dark}); L lets it go with a double catch ({lit}, {lamps}); pad A cuts the net ({snip}); W pulls ({tug}); leaving ends it ({left}, {gone})");
			B.Hull = 0.35f; s.NetSt = null; s.Net = 0; s.Mend = 0; F.SetOrder(3); s.V = 0; Step(25); float half = s.V; B.Hull = 1; Step(20); float full = s.V; Settings.D.SeaMonsters = 1; B.Hull = 0.35f; Step(3); float unset = s.V; Settings.D.SeaMonsters = 2; F.Put(s, "cod", 90, 30); Held(); B.Hull = 0.002f; Step(4); bool towed = B.Tows > 0 && s.Kg == 0 && F.AtQuay && B.Hull > 0.05f && says.Any(t => t.StartsWith("Too much water"));
			var js = Saves.FromJson(Saves.ToJson(Capture())); float hs = B.Hull; double day = B.LastDay; F.Beasts.Load(null); bool fresh = B.Hull == 1 && B.LastDay < -90; F.Beasts.Load(js.Fishing.Beasts); bool saved = MathF.Abs(B.Hull - hs) < 0.001f && B.LastDay == day && fresh; await Frames(2); World.Money.Cash = 50000; double rc = B.RepairCost; ui.BoatPad(JoyButton.RightShoulder); bool fixedUp = B.Hull == 1 && Math.Abs(50000 - World.Money.Cash - rc) < 1 && rc <= FishMonsters.RepairFull; ui.CloseSheet();
			Check(half < full * 0.55f && half > 2 && unset > full * 0.95f && towed && saved && fixedUp, $"fishmonsters: hull at 35 % sails {half:0.0} of {full:0.0} m/s (without the setting {unset:0.0}); at 0 towed home without the catch ({towed}); saved, old saves whole ({saved}); repaired at the quay for € {rc:0} ({fixedUp})");
			ui.LeaveBoat(); F.Say = say0; F.Load(saved0); foreach (var (k, v) in st0) { var q = F.Of(k); q.St = v.St; q.Wait = v.Wait; q.V = 0; q.NetSt = null; q.Net = q.Fill = q.Strain = q.Mend = 0; q.Py = float.NaN; q.Hd0 = float.NaN; } for (int i = 0; i < stock0.Count; i++) F.G[i].Stock = stock0[i]; Back();
			Settings.D.SeaMonsters = set0; Settings.D.Fright = fright0; World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0; ui.Visible = vis0; Pad.Active = pad0; Guide = guide0; Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; ui.ClearToast(); await Frames(2);
		}
		Log.Info($"fishmonsters: {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s");
	}
}
