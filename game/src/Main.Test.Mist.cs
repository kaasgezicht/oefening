using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13L: mist (self-test "mist"; pictures: --build=clouds --sky=<folder> --mist [--only=dawn,near,…] [--off])
public partial class Main
{
	async System.Threading.Tasks.Task MistPictures(string dir, Camera3D c0)
	{
		var args = OS.GetCmdlineUserArgs(); var only = args.FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); var W = World.Weather; var T = World.T; var M = World.Mist; float sea = T.Sea ?? 0; Settings.D.Msaa = 0; Settings.D.Mist = args.Contains("--off") ? 0 : 0.8f; ApplySettings();
		bool On(string n) => only == null || only.Contains(n); var v = World.Villages.List.OrderByDescending(q => q.Houses.Count).First(); var V = new Vector3(v.X, T.SampleH(v.X, v.Z), v.Z);
		// a line past the village with a train on it
		World.Money.Cash = 5e7; TNode e = null; (float x, float z, float h)? best = null; float bl = 1e9f;
		for (int k = 0; k < 24; k++) for (float r = 90; r < 330; r += 40) { float a = k * Mathf.Tau / 24, x = V.X + MathF.Cos(a) * r, z = V.Z + MathF.Sin(a) * r; for (int q = 0; q < 8; q++) { float h = q * Mathf.Tau / 8, lo = 1e9f, hi = -1e9f; for (float s = 0; s <= 400; s += 40) { float g = T.SampleH(x + MathF.Cos(h) * s, z + MathF.Sin(h) * s); lo = Math.Min(lo, g); hi = Math.Max(hi, g); } if (lo > sea + 2 && hi - lo < bl) { bl = hi - lo; best = (x, z, h); } } }
		Train tr = null; if (best is { } b0) { var bs = new BuildStart { X = b0.x, Z = b0.z, H = b0.h, Y = T.SampleH(b0.x, b0.z) + TrackGeo.FormationDrop }; for (int i = 0; i < 8; i++) { var pl = Planner.Pieces(World.Net, bs, 0, 50, ProfileMode.Follow, 0); if (pl is not { Ok: true }) break; e = World.Net.AddPieces(e, pl.Pieces); bs = BuildStart.Of(e); } await Frames(20); tr = World.Trains.Add(new Vector3(b0.x + MathF.Cos(b0.h) * 220, 0, b0.z + MathF.Sin(b0.h) * 220), 2); World.Trains.Step(0.1); }
		async System.Threading.Tasks.Task See(string name, Vector3 at, Vector3 to, float hour, string wx = "fair", bool run = false)
		{
			W.SetNow(wx); W.Mode = wx; Clock.TimeOfDay = hour; Clock.Speed = 0; Cam.Follow = null; Cam.Target = to; Cam.Dist = at.DistanceTo(to); at.Y = Math.Max(at.Y, T.Surface(at.X, at.Z) + 6); c0.Current = true;
			for (int i = 0; i < 3; i++) { c0.GlobalPosition = at - Origin.Shift; c0.LookAt(to - Origin.Shift, Vector3.Up); for (ulong t = Time.GetTicksMsec(); (i == 0 || M.Strength > 0 && M.Map == null) && Time.GetTicksMsec() - t < 15000;) { await Frames(1); if (M.Map != null || M.Strength <= 0) break; } M.Settle(); await Frames(i == 0 ? 12 : 3); }
			if (run) { Clock.Speed = 1; tr.Auto = false; for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 15000;) { tr.Throttle = 1; tr.Brake = 0; tr.V = 0; await Frames(1); } }
			GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); GD.Print($"mist: {name} {hour:0.0} h: now {M.Now:0.00}, top {M.Top:0}, lamps {M.Lights}, night {Sky.Night:0.00}");
		}
		var side = new Vector3(0.8f, 0, 0.6f);
		if (On("dawn")) await See("dawn", V + side * 900 + Vector3.Up * 160, V + Vector3.Up * 10, 6.3f);
		if (On("near")) await See("near", V + side * 170 + Vector3.Up * 14, V + Vector3.Up * 6, 6.6f);
		if (On("high")) await See("high", V + (new Vector3(T.W / 2, 0, T.W / 2) - V with { Y = 0 }).Normalized() * 1500 + Vector3.Up * 900, V, 6.6f);
		if (On("day")) await See("day", V + side * 900 + Vector3.Up * 160, V + Vector3.Up * 10, 13);
		if (On("misty")) await See("misty", V + side * 900 + Vector3.Up * 160, V + Vector3.Up * 10, 13, "mist");
		if (On("night")) await See("night", V + side * 220 + Vector3.Up * 40, V + Vector3.Up * 6, 0.5f, "mist");
		if (tr != null) { var q = tr.Pose[0].Origin; var f = tr.Pose[0].Basis.Z.Normalized(); var s = new Vector3(f.Z, 0, -f.X); if (On("train")) await See("train", q + s * 45 + f * 40 + Vector3.Up * 9, q + Vector3.Up * 2, 5.2f, "mist"); foreach (var wx in new[] { "storm", "clear" }) if (On("smoke" + wx)) { await See("smoke" + wx, q + s * 34 + Vector3.Up * 22, q + Vector3.Up * 8, 15f, wx, true); } if (On("dawntrain")) await See("dawntrain", q + s * 60 + f * 50 + Vector3.Up * 14, q + Vector3.Up * 2, 6.7f); }
		if (On("hours")) foreach (float h in new[] { 4.5f, 5.5f, 7f, 8f, 9f, 10f }) await See($"hour{h:00.0}", V + side * 900 + Vector3.Up * 160, V + Vector3.Up * 10, h);
	}

	async System.Threading.Tasks.Task TestMist(Action<bool, string> Check)
	{
		// ---- the map, on made land: a plain at 40 m with a valley down to 5 m, a hill of 120 m, the sea in the west
		float Land(float x, float z) => x < 3000 ? -20 : 40 - 35 * MathF.Exp(-MathF.Pow((x - 7000) / 350, 2)) + 80 * MathF.Exp(-(MathF.Pow((x - 11000) / 400, 2) + MathF.Pow((z - 8000) / 400, 2)));
		var tw = System.Diagnostics.Stopwatch.StartNew(); var m = MistView.Make(0, 0, Land, (x, z) => 0, out float top); double ms = tw.Elapsed.TotalMilliseconds; (float a, float up) At(float x) { int k = (MistView.N / 2 * MistView.N + (int)(x / MistView.Cell)) * 2; return (m[k], m[k + 1]); }
		var (va, vu) = At(7000); var (pa, pu) = At(5200); var (ha, hu) = At(11000); var (sa, su) = At(2000);
		Check(va > pa && va > 0.7f && vu < 40 && vu > 12 && pu < 60 && (hu < 100 || ha < 0.05f) && sa > 0.5f && su < 20, $"mist: thickest in the valley ({va:0.00}, up to {vu:0} m under a plain at 40 m), thin on the plain ({pa:0.00}), over the sea up to {su:0} m; the top of a hill of 120 m stands out ({hu:0} m, {ha:0.00}); {ms:0} ms on a worker");
		// ---- over a morning
		float W0(float h, float wet = 0, float wind = 0.3f) => MistView.Wanted(h, 0, 0, wet, wind, 0.08f); float jump = 0; for (float h = 0; h < 24; h += 1 / 60f) jump = Math.Max(jump, MathF.Abs(W0(h + 1 / 60f) - W0(h)));
		Check(W0(6.5f) > 0.4f && W0(12) < 0.01f && W0(1) > 0.1f && W0(1) < W0(6.5f) && jump < 0.02f && W0(6.5f, 0, 1.2f) < W0(6.5f) * 0.8f && W0(14, 1) > 0.2f && MistView.Wanted(13, 1, 0, 0, 0.1f, 0.5f) > 0.9f, $"mist: at dawn {W0(6.5f):0.00}, at noon {W0(12):0.00}, at night {W0(1):0.00}, after rain {W0(14, 1):0.00}, less in wind; at most {jump:0.000} more or less in a minute");
		// ---- in the game
		var W = World.Weather; var M = World.Mist; float s0 = M.Strength, h0 = Clock.TimeOfDay; string m0 = W.Mode, n0 = W.Name; int sp = Clock.Speed; float wet = W.Wet; W.Wet = 0; void Now(string wx, float h) { W.SetNow(wx); W.Mode = wx; Clock.TimeOfDay = h; } Clock.Speed = 0; bool act = Builder.Active; if (act) Builder.Close();
		async System.Threading.Tasks.Task<bool> Until(Func<bool> f) { for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 9000;) { if (f()) return true; await Frames(1); } return f(); }
		M.Strength = 0.8f; Now("fair", 6.5f); bool on = await Until(() => M.Shown && M.Now > 0.2f); float dawn = M.Now; Builder.Open(); await Frames(2); bool build = !M.Shown; Builder.Close(); await Frames(2); bool back = M.Shown; Now("fair", 13); await Frames(1); float first = M.Now; bool gone = await Until(() => !M.Shown);
		Now("mist", 1); bool night = await Until(() => M.Shown); await Frames(3); await Until(() => M.Lights > 0); int lamps = M.Lights; M.Strength = 0; bool off = await Until(() => !M.Shown); await Frames(3);
		Check(on && build && back && first > dawn * 0.5f && gone && off, $"mist: in the game at dawn {on} ({dawn:0.00}), not while building {build}, back after it {back}; at noon it goes little by little {gone} ({first:0.00} just after); none with the setting off {off}");
		Check(night && lamps > 0, $"mist: at night {lamps} lamps glow in it");
		M.Strength = 0.8f; W.Look(Cam.Target, 0); var env = Sky.Env.Environment; Now("mist", 13); await Frames(2); float with = env.FogDepthEnd; M.Strength = 0; await Frames(2); float without = env.FogDepthEnd; Check(with > without * 1.5f, $"mist: in misty weather it lies low, so the view closes in less ({with:0} m, without it {without:0} m as before)");
		M.Strength = s0; W.Mode = m0; W.SetNow(n0); W.Mode = m0; W.Wet = wet; Clock.TimeOfDay = h0; Clock.Speed = sp; if (act) Builder.Open(); await Frames(2);
	}
}
