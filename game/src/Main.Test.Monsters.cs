using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB5, who lives in the deep: the scenario --build=monster --kind=squid --view=swim|watch|hold|free|sonar [--t=seconds] [--yaw= --dist= --pitch= --nolamps] and the self-test "monsters".
public partial class Main
{
	async System.Threading.Tasks.Task MonsterScene()
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}="))?[(n.Length + 3)..]; string view = A("view") ?? "watch"; CloseBuild(); var S = World.Sub; var M = World.Monsters; var T = World.T; float sea = T.Sea.Value; World.Fires?.List.Clear(); ui.ShowHud(true); Clock.Speed = 1; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw";
		foreach (var id in new[] { "sub", "subhull2", "subhull3", "subhull4", "subshock" }) World.Store.Owned.Add(id); World.UnderView.AtOnce = true; var c = Cam.Target; ui.TakeSub(S.Near(c.X, c.Z)); await Frames(3); S.Dives = 5; M.Cool = 0;
		var q = M.All.OrderBy(m => m.Den.DistanceTo(new Vector3(c.X, 0, c.Z))).First(); (float x, float z) o = (q.Den.X, q.Den.Z); float best = -1; for (int k = 0; k < 24; k++) { float a = k * MathF.Tau / 24, x = q.Den.X + 60 * MathF.Cos(a), z = q.Den.Z + 60 * MathF.Sin(a), w = 1e9f; for (int j = 0; j < 12; j++) w = Math.Min(w, sea - T.SampleH(x + 30 * MathF.Cos(j * 0.524f), z + 30 * MathF.Sin(j * 0.524f))); if (w > best) { best = w; o = (x, z); } }
		float y = sea - Math.Max(M.LightY + 8, Math.Min(best - 14, float.Parse(A("depth") ?? "150"))); S.Put(o.x, o.z, y, 0.6f); S.Lights = !args.Contains("--nolamps"); S.SetOrder(1); ui.HoldHelm = true; Settings.D.SeaMonsters = 1;
		float fwd = MathF.Atan2(-MathF.Cos(S.Hd), -MathF.Sin(S.Hd)), t = float.Parse(A("t") ?? "3"); void Look(float dist, float yaw, float pitch) { ui.LookSub("free"); Cam.Dist = float.Parse(A("dist") ?? $"{dist}"); Cam.Yaw = fwd + float.Parse(A("yaw") ?? $"{yaw}"); Cam.Pitch = float.Parse(A("pitch") ?? $"{pitch}"); }
		await Frames(2); M.Step(0.01f); void Fast(float s) { for (float u = 0; u < s; u += 0.05f) { M.Loud = 0.9f; M.Step(0.05f); } }
		if (view == "swim") { Settings.D.SeaMonsters = 0; Look(30, 2.6f, 0.05f); }
		if (view is "watch" or "sonar") { M.Loud = 1; q.St = "watch"; q.T = 0; q.P = S.Pos + S.Frame * new Vector3(20, 2, 12); Fast(4); Look(20, 0.3f, 0.12f); if (view == "sonar") S.Ping(); }
		if (view is "hold" or "free") { q.St = "grab"; q.T = 0; q.P = S.Pos + S.Frame * new Vector3(14, 0, 0); q.Dir = -(S.Frame * Vector3.Right); Fast(3); for (int i = 0; i < 80 && !M.Holding; i++) Fast(0.1f); Fast(1.4f); Look(23, 2.3f, 0.16f); if (A("from") == "window") ui.LookSub("window"); if (view == "free") { if (!args.Any(a => a.StartsWith("--frames"))) await Frames(20); M.Shock(); } }
		if (A("from") == "eye") { Cam.Below = false; Cam.Follow = null; ui.Visible = false; ui.LookSub("free"); World.SubView.Window = false; } if (args.Any(a => a.StartsWith("--frames"))) { if (view == "watch") { q.T = 11; M.Loud = 1; S.SetOrder(3); } return; } ulong t0 = Time.GetTicksMsec(); float inS = q.T; await Frames(20); for (int i = 0; i < 400 && q.T - inS < t && q.St != "den"; i++) await Frames(1); Clock.Speed = 0; await Frames(6);
		Log.Info($"monster scene: {view}, squid {q.St} at {q.P.DistanceTo(S.Pos):0} m, {S.Depth:0} m deep, grip {M.Grip:0.0}, {World.MonsterView.Tris} triangles, shown {World.MonsterView.Shown}, drawn {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
	}

	async System.Threading.Tasks.Task TestMonsters(Action<bool, string> Check)
	{
		var S = World.Sub; var M = World.Monsters; var D = World.Dive; var T = World.T; var O = World.Store.Owned; if (S == null || World.Coast?.On != true) { Check(false, "monsters: no sea in the test world"); return; }
		bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); int sp0 = Clock.Speed; double cash0 = World.Money.Cash; string books = System.Text.Json.JsonSerializer.Serialize(World.Money.Save(), Saves.Opt), hints0 = Settings.D.HintsSeen; var own0 = O.ToList(); var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First(); int set0 = Settings.D.SeaMonsters, fr0 = Settings.D.Fright;
		win.Size = new Vector2I(1280, 800); Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Clock.Speed = 0; await Frames(3); const float dt = 0.05f; float sea = World.Coast.Level; Settings.D.SeaMonsters = new SettingsData().SeaMonsters; Settings.D.Fright = new SettingsData().Fright; Settings.D.HintsSeen = "sub,subdive,subping,sublamp,subclaw"; O.Clear(); O.Add("sub"); O.Add("subhull2");
		var all = M.All.ToList(); var said = new List<string>(); var say0 = M.Say; M.Say = t => said.Add(t);
		// their homes: in deep water, apart, away from the harbours, where they were the last time this world was loaded
		{
			bool deep = all.All(q => sea - T.SampleH(q.Den.X, q.Den.Z) >= (T.DeepSea ? 99 : 29)), apart = all.All(q => all.All(o => o == q || new Vector2(o.Den.X - q.Den.X, o.Den.Z - q.Den.Z).Length() > 370)), calm = World.Coast.H.All(h => all.All(q => new Vector2(h.X - q.Den.X, h.Z - q.Den.Z).Length() > 590)); var m2 = new Monsters { T = T, C = World.Coast, S = S, D = D, Seed = M.Seed }; m2.Init(); bool same = m2.All.Count == all.Count && m2.All.Zip(all).All(q => q.First.Den == q.Second.Den); S.Grip = 0;
			var mesh = MonsterView.Squid(out int tris); var rest = mesh.GetAabb(); float body = -rest.Position.X, arms = 15.5f; Check(deep && apart && calm && same && tris is > 4000 and <= 12000 && body + 10.5f is > 18 and < 26, $"monsters: {all.Count} giant squids, in deep water ({deep}), apart ({apart}), not at a harbour ({calm}), at home in the same places every time ({same}); {body + 10.5f:0} m long ({body + arms:0} with its long arms), {tris} triangles (at most 12 000)");
		}
		// a place for the pilots: one squid under open water, the submarine 60 m from its den
		float dp = M.LightY + 14; var sp = Vector2.Zero; float bestD = 0; for (float x = 200; x < T.W - 200; x += 40) for (float z = 200; z < T.W - 200; z += 40) { float w = Math.Min(sea - T.SampleH(x, z), 110); if (w > bestD) for (int k = 0; k < 16 && w > bestD; k++) w = Math.Min(w, sea - T.SampleH(x + (k % 2 == 0 ? 45 : 90) * MathF.Cos(k * 0.3927f), z + (k % 2 == 0 ? 45 : 90) * MathF.Sin(k * 0.3927f))); if (w > bestD) { bestD = w; sp = new Vector2(x, z); } }
		Log.Info($"monsters: the pilots dive at {sp}, {bestD:0} m of water"); M.All.Clear(); var one = M.Add(sp.X, sp.Y); var c0 = Cam.Target; ui.TakeSub(S.Near(c0.X, c0.Z)); await Frames(3); bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true });
		void Fresh(float depth = 0, int dives = 5) { if (depth == 0) depth = dp; M.Load(null); M.Cool = 0; one.Gave = false; D.Hold.Clear(); S.Load(null); S.On = true; S.Put(sp.X + 35, sp.Y, sea - depth, 0); S.Dives = dives; S.Hull = S.Batt = 1; S.Lights = false; S.SetOrder(0); S.InSteer = S.InRise = 0; said.Clear(); M.Step(0.01f); }
		float at = 0; float Run(float s, Func<bool> stop = null, Action each = null) { float t = 0; for (; t < s; t += dt) { each?.Invoke(); S.Step(dt); M.Step(dt); at += dt; if (stop?.Invoke() == true) break; } return t; }
		// (round in a circle over the deep place, at its depth, as fast as the engine goes: someone who has never heard of it)
		void Loudly() { S.Order = 3; S.InSteer = 0.9f; S.InRise = Math.Clamp((sea - dp - S.Y) * 0.4f, -1, 1); S.Lights = true; S.Batt = 1; }
		bool Caught() { Fresh(); S.SetOrder(3); Run(150, () => M.Holding, Loudly); S.InSteer = S.InRise = 0; return M.Holding; }
		{
			Fresh(); at = 0; float song = -1, shape = -1, hold = -1, d0 = 0; int kn0 = M.Knocks, mo0 = M.Moans; string line = null; Run(150, () => M.Holding, () => { Loudly(); if (song < 0 && M.Moans > mo0) song = at; if (shape < 0 && M.Watching) { shape = at; line = M.Line; } d0 = S.Hull; }); hold = at; bool how = said.Any(t => t.Contains("engine to slow")), help = said.Any(t => t.Contains("Full astern"));
			Check(M.Holding && song > 0 && shape > song && hold - shape >= 10 && M.Knocks - kn0 >= 2 && how && help && line != null && d0 == 1, $"monsters: at full speed over its den: a song after {song:0} s, a shape round you after {shape:0} s with {M.Knocks - kn0} knocks and what to do ({how}), held after {hold:0} s: {hold - shape:0} s of warning (at least 10), not a scratch before that ({d0 * 100:0} %), then how to get loose ({help})");
			// held: 2 % a second; full astern and the helm left and right
			float h0 = S.Hull; Run(10); float perS = (h0 - S.Hull) / 10; bool stuck = MathF.Abs(S.V) < 1; float only = M.Shake; Key1(Key.S); Key1(Key.S); Key1(Key.S); Key1(Key.S); Key1(Key.S); bool astern = S.Order < 0; float n = 0, took = Run(60, () => !M.Holding, () => { n += dt; S.InSteer = (int)(n / 1.5f) % 2 == 0 ? 1 : -1; }); bool ink = M.Inks > 0, prize = D.Hold.Any(q => q.F.Id == "sucker") && D.Worth == 14000, safe = S.Hull > 0.2f;
			Check(MathF.Abs(perS - 0.02f) < 0.001f && stuck && only == 0 && astern && took is > 17 and < 24 && safe && ink && prize && M.Cool > 170, $"monsters: held, the hull loses {perS * 100:0.0} % a second and there is hardly any way on ({stuck}); full astern and the helm to and fro: loose after {took:0} s with {S.Hull * 100:0} % left, ink ({ink}), its sucker in the rack ({prize}), {M.Cool:0} s of peace");
			// three minutes of peace, however loud
			D.Hold.Clear(); bool peace = true; Run(170, null, () => { Loudly(); peace &= !M.About; }); bool back = Run(120, () => M.About, Loudly) < 119; Check(peace && back, $"monsters: nothing for three minutes after it ({peace}), then they hear you again ({back})");
		}
		// the other ways out: the shock coil, by key, pad and button; up into the light
		{
			bool c1 = Caught(); ui.OnKey(new InputEventKey { Keycode = Key.Space, Pressed = true }); bool none = M.Holding && !M.CanShock && !M.Shock(); O.Add("subshock"); await Frames(3); var bt = ui.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith("Shock coil") && q.IsVisibleInTree()); float b0 = S.Batt; bt?.EmitSignal(BaseButton.SignalName.Pressed); bool btn = bt != null && !M.Holding && MathF.Abs(b0 - S.Batt - Monsters.ShockBatt) < 0.01f; bool c2 = Caught(); Key1(Key.Space); bool key = c2 && !M.Holding; bool c3 = Caught(); pd.Press(JoyButton.A); bool pad = c3 && !M.Holding; Pad.Active = false;
			bool c4 = Caught(); O.Remove("subshock"); float up = Run(60, () => !M.Holding, () => S.InRise = 1); bool light = S.Depth < M.LightY + 1 && S.Hull > 0.2f; bool c5 = Caught(); S.Blow = true; float bl = Run(60, () => !M.Holding); Check(c1 && c4 && c5 && none && btn && key && pad && light && bl < up, $"monsters: the shock coil makes it let go by button ({btn}), Space ({key}) and pad ({pad}), not without one ({none}); up into the light it lets go after {up:0} s ({light}), with the ballast blown after {bl:0} s");
		}
		// who is quiet is left alone: from the start, and when it already swims round you
		{
			Fresh(); int mo = M.Moans; bool about = false; Run(150, null, () => { S.Order = 1; S.InSteer = 0.9f; about |= M.About; }); bool silent = !about && M.Moans == mo; Fresh(); Run(150, () => M.Watching, Loudly); bool there = M.Watching; int g0 = M.Grabs; float gone = Run(60, () => !M.About, () => { S.Order = 0; S.InSteer = 0; S.Lights = false; }); bool left = there && !M.About && M.Grabs == g0 && S.Hull == 1;
			Check(silent && left, $"monsters: at slow with the lamps off nothing comes in two and a half minutes ({silent}); engine off when it circles: gone after {gone:0} s without touching you ({left})");
			// a ping, the lamps in the dark: each makes it louder down here
			float L(Action a) { Fresh(); a(); Run(6); return M.Loud; } float Once() { Fresh(); S.Pings++; M.Step(dt); return M.Loud; } float l0 = L(() => { }), l1 = L(() => S.Lights = true), l2 = Once(); Check(l0 == 0 && l1 > 0.05f && l1 < 0.33f && l2 > l0, $"monsters: how loud it is: {l0:0.00} at rest, lamps {l1:0.00} (alone never enough), a ping {l2:0.00}");
		}
		// fair: not in the first two dives, not in the shallows, and "only swim by" means that
		{
			bool Never(Action set, float depth = 0) { Fresh(depth); set(); bool b = false; Run(100, null, () => { Loudly(); if (depth > 0) S.InRise = Math.Clamp((sea - depth - S.Y) * 0.4f, -1, 1); b |= M.About; }); return !b; } bool first = Never(() => S.Dives = 2), shallow = Never(() => { }, 16); Settings.D.SeaMonsters = 0; bool off = Never(() => { }); Fresh(); var p0 = one.P; Run(20); bool swims = one.P.DistanceTo(p0) > 8; Settings.D.SeaMonsters = 1; bool third = !Never(() => S.Dives = 3);
			Check(first && shallow && off && swims && third, $"monsters: none in the first two dives ({first}), none at 16 m ({shallow}), none with \"only swim by\" ({off}) though it does swim ({swims}); from the third dive on they do ({third})");
			// the setting, on the page and clear before it matters; gentle: longer warning, half the harm
			ui.ShowSettings(null, "play"); await Frames(3); bool page = ui.SheetNode.FindChildren("*", "Label", true, false).OfType<Label>().Any(q => q.Text == "Sea monsters") && ui.SheetNode.FindChildren("*", "Label", true, false).OfType<Label>().Any(q => q.Text == "Fright"); ui.CloseSheet(); Settings.D.Fright = 0; bool c = Caught(); float h0 = S.Hull; Run(5); float soft = (h0 - S.Hull) / 5; Settings.D.Fright = 1; Check(page && c && MathF.Abs(soft - 0.01f) < 0.001f, $"monsters: both settings on the page ({page}); gentle: {soft * 100:0.0} % a second");
		}
		// the worst that can happen: nobody does anything. Up it floats, the haul lies marked on the ground
		{
			bool c = Caught(); D.Hold.Add(new Dive.Item { F = Find.Of("cat"), Pay = 6400, Key = -1 }); int s0 = D.Sites.Count; float took = Run(90, () => { D.Step(dt); return !M.Holding; }); bool broke = S.Hull <= 0; Run(150, () => !S.Under); bool afloat = !S.Under && S.On, lost = D.Hold.Count == 0 && D.Sites.Any(q => q.Name.Contains("lost haul") && q.Items.Any(i => i.F.Id == "cat")); Check(c && broke && afloat && lost, $"monsters: doing nothing for {took:0} s breaks the hull ({broke}); it floats up by itself ({afloat}), the haul lost and marked ({lost})"); foreach (var q in D.Sites.Where(q => q.Name.Contains("lost haul")).ToList()) D.Sites.Remove(q);
		}
		// seen and heard for real: the squid is drawn, the sonar names it, the strip says what happens; and it all goes into the save
		{
			bool c = Caught(); Clock.Speed = 1; Settings.D.Fright = 0; int so = World.MonsterView.Sounds; ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < 8000 && !(World.MonsterView.Shown && World.MonsterView.Sounds > so)) { S.Hull = 1; await Frames(1); } bool shown = World.MonsterView.Shown && World.MonsterView.Sounds > so, line = M.Line == "It holds you!"; Clock.Speed = 0; Settings.D.Fright = 1; bool echo = M.Echoes(S.X, S.Z, 200).Any(e => e.Name.Contains("big")) && S.Around(S.X, S.Z, 200).Any(e => e.Name.Contains("big"));
			O.Add("subshock"); M.Shock(); var sv = Saves.FromJson(Saves.ToJson(Capture())); bool kept = sv.Monsters?.Gave.SequenceEqual(new[] { 0 }) == true; M.Load(sv.Monsters); kept &= one.Gave && M.Cool > 100 && one.St == "den"; M.Load(null); kept &= !one.Gave && M.Save() == null; Check(c && shown && line && echo && kept, $"monsters: drawn and heard ({shown}), on the strip ({line}), on the sonar ({echo}); which of them gave its sucker is in the save, nothing in older ones ({kept})");
		}
		M.All.Clear(); M.All.AddRange(all); M.Load(null); M.Say = say0; D.Hold.Clear(); ui.LeaveSub(true); S.Load(null); S.H = null; D.Load(null); O.Clear(); foreach (var o in own0) O.Add(o); Settings.D.SeaMonsters = set0; Settings.D.Fright = fr0; Settings.D.HintsSeen = hints0; World.Money.Load(System.Text.Json.JsonSerializer.Deserialize<Money.Saved>(books, Saves.Opt)); World.Money.Cash = cash0;
		(Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; Cam.Follow = null; Cam.Cab = null; Cam.Below = false; Clock.Speed = sp0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
