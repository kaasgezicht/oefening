using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13I: the realistic clouds. Scenario --build=clouds --sky=<folder> [--only=ground,above,…] [--kind=classic] [--half]: pictures of the sky from the ground, among the clouds,
// from above and level, in several weathers. Self-test "clouds".
public partial class Main
{
	async System.Threading.Tasks.Task TestClouds(Action<bool, string> Check)
	{
		var C = World.Clouds; var D = Settings.D; var was = Settings.Json(); var W = World.Weather; var cur = W.Cur.Copy(); string mode = W.Mode; int sp = Clock.Speed; Clock.Speed = 0; bool v0 = C.Visible;
		async System.Threading.Tasks.Task Choose(int i) { Speed.All.First(c => c.Id == "clouds").Set(i); ApplySettings(); await Frames(3); }
		// ---- the setting: Classic is what it was, Realistic comes at once and goes at once, in full and in half size; an older settings file keeps Classic, so does the Deck
		for (ulong t = Time.GetTicksMsec(); !CloudShape.Ready && Time.GetTicksMsec() - t < 20000;) await Frames(2);
		await Choose(1); D.CloudHalf = false; ApplySettings(); await Frames(2); string Now() => ((ShaderMaterial)C.CloudBox.MaterialOverride).Shader.ResourcePath.GetFile(); float Thick() => (float)((ShaderMaterial)C.CloudBox.MaterialOverride).GetShaderParameter("thick");
		string a = Now(); float ta = Thick(); await Choose(0); string b = Now(); float tb = Thick(); D.CloudHalf = true; ApplySettings(); await Frames(2); string c = Now(); await Choose(1); string d = Now(); D.CloudHalf = false; ApplySettings(); await Frames(2); string e = Now(); float te = Thick(); await Choose(0);
		Check(a == "clouds.gdshader" && ta == 900 && b == "clouds_real.gdshader" && tb > 1000 && c == "clouds_real_put.gdshader" && d == "clouds_put.gdshader" && e == a && te == ta, $"clouds: classic ({a}, {ta} m), realistic ({b}, {tb:0} m), at half size ({c}), and back ({d}, {e})");
		string q0 = D.Quality; Settings.Preset(Settings.Deck); bool deck = D.RealClouds; Settings.Preset("high"); bool high = D.RealClouds; Check(!Settings.Parse("{\"Quality\":\"high\"}").RealClouds && !deck && high, "clouds: an older settings file and the Deck keep Classic; High and Ultra, chosen anew, bring Realistic"); D.RealClouds = true;
		// ---- the shape: slices through the same clouds at four heights have other outlines (today's: the same outline, only smaller), and there is about as much cloud as asked for
		var S = C.Shape.Now(); S.Sky = null; S.Storm = 0; S.Deck = 0; S.Coverage = 0.45f; const int N = 90; const float px = 60; float[] hs = { 90, 230, 370, 510 };
		bool[] Slice(Func<Vector3, float> at, float y) { var r = new bool[N * N]; System.Threading.Tasks.Parallel.For(0, N, j => { for (int i = 0; i < N; i++) r[j * N + i] = at(new Vector3(5000 + i * px, S.Base + y, 7000 + j * px)) > 0.05f; }); return r; }
		// how much of the smaller slice sticks out of the larger one: pulled straight up from one map this is nothing
		float Out(bool[] p, bool[] q) { int n = p.Count(x => x), m = q.Count(x => x); if (n > m) (p, q, n) = (q, p, m); int o = 0; for (int i = 0; i < p.Length; i++) if (p[i] && !q[i]) o++; return o / (float)Math.Max(1, n); }
		float Old(Vector3 p) { float f = C.Classic(p.X, p.Z, 0.45f), h = (p.Y - S.Base) / 900, top = Mathf.Lerp(0.25f, 1, f); return f * Mathf.SmoothStep(0, 0.06f, h) * Mathf.SmoothStep(top, top * 0.55f, h); }
		var outs = new List<float>(); var olds = new List<float>(); for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) { outs.Add(Out(Slice(p => S.Dens(p), hs[i]), Slice(p => S.Dens(p), hs[j]))); olds.Add(Out(Slice(Old, hs[i]), Slice(Old, hs[j]))); }
		Check(outs.Min() > 0.08f && olds.Max() < 0.02f, $"clouds: slices at {string.Join(", ", hs)} m stick out of each other by {outs.Min() * 100:0}–{outs.Max() * 100:0} % (the classic ones by {olds.Max() * 100:0} %)");
		float Cover(float cov, float deckness) { S.Coverage = cov; S.Deck = deckness; int n = 0; System.Threading.Tasks.Parallel.For(0, 4000, i => { float x = i % 80 * 610, z = i / 80 * 910, t = 0; for (float y = 40; y < 1500; y += 60) t += S.Dens(new Vector3(x, S.Base + y, z)); if (t > 0.6f) System.Threading.Interlocked.Increment(ref n); }); return n / 4000f; }
		float c1 = Cover(0.1f, 0), c3 = Cover(0.34f, 0), c6 = Cover(0.62f, 0), c9 = Cover(0.92f, 1); Check(c1 < 0.16f && MathF.Abs(c3 - 0.34f) < 0.13f && MathF.Abs(c6 - 0.62f) < 0.15f && c9 > 0.85f, $"clouds: clear, fair, cloudy and overcast cover {c1 * 100:0}, {c3 * 100:0}, {c6 * 100:0} and {c9 * 100:0} % of the sky (asked 10, 34, 62, 92)");
		// ---- the kinds: small and towering cumulus, a low deck, a thunderhead that is wider at the top than in its middle
		float Top(Func<bool> set) { set(); float best = 0; object l = new(); System.Threading.Tasks.Parallel.For(0, 2500, i => { for (float y = 2500; y > 60; y -= 60) if (S.Dens(new Vector3(i % 50 * 900, S.Base + y, i / 50 * 900)) > 0.05f) { lock (l) best = MathF.Max(best, y); break; } }); return best; }
		float fair = Top(() => { S.Storm = 0; S.Deck = 0; S.Coverage = 0.34f; return true; }), low = Top(() => { S.Deck = 1; S.Coverage = 0.92f; return true; }), head = Top(() => { S.Deck = 0; S.Storm = 1; S.Coverage = 0.76f; return true; }); int mid = 0, anvil = 0; for (int i = 0; i < 6400; i++) { var p = new Vector3(i % 80 * 500, S.Base, i / 80 * 500); if (S.Place(p).anvil < 0.9f) continue; if (S.Dens(p + new Vector3(0, 1500, 0)) > 0.05f) mid++; if (S.Dens(p + new Vector3(0, 2150, 0)) > 0.05f) anvil++; }
		Check(low < 480 && fair > 800 && head > 2100 && anvil > mid * 1.15f, $"clouds: tops at {low:0} m (deck), {fair:0} m (cumulus), {head:0} m (thunderhead); its anvil {anvil} against {mid} at 1500 m");
		// ---- they boil, without a jump where the noise begins again; the shader has the same numbers as these sums
		S.Storm = 0; S.Coverage = 0.45f; bool[] At(float evo) { S.Evo = evo; return Slice(p => S.Dens(p), 300); } var z0 = At(0); int Dif(bool[] q) => z0.Zip(q).Count(x => x.First != x.Second); int later = Dif(At(300)), wrap = Dif(At(200100)); Check(later > 60 && wrap < 25, $"clouds: after three minutes {later} of {N * N} places are others, where the noise begins again {wrap}");
		string gl = FileAccess.GetFileAsString("res://shaders/clouds_real.gdshaderinc"), cs = OS.HasFeature("editor") ? FileAccess.GetFileAsString("res://src/render/CloudShape.cs") : null; string[] same = { "0.55", "0.72", "1.9", "560", "1450", "2450", "460", "3300", "2300", "1130", "870", "310", "290", "0.42", "0.30", "0.28", "1.3", "0.62", "0.66", "0.84", "0.82" }; Check(cs == null || same.All(n => gl.Contains(n) && cs.Contains(n)), "clouds: the shader and the sums for the shadows use the same numbers");
		// ---- shadows on the ground from the same clouds; cirrus in fair weather only, none with the classic clouds; lightning inside
		S = C.Shape.Now(); S.Sky = null; S.Coverage = 0.5f; S.Storm = S.Deck = 0; S.Evo = 0; int agree = 0; for (int i = 0; i < 900; i++) { float x = i % 30 * 700, z = i / 30 * 700; float t = 0; for (float y = 60; y < 600; y += 60) t += S.Dens(new Vector3(x, S.Base + y, z), false); if (S.Shade(x, z) > 0.3f == t > 0.6f) agree++; } Check(agree > 780, $"clouds: shadow where there is cloud above: {agree} of 900 places");
		async System.Threading.Tasks.Task<float> Cir(string wx) { W.Mode = wx; W.SetNow(wx); await Frames(4); return C.Cirrus; } float cf = await Cir("fair"), cr = await Cir("rain"), ct = await Cir("storm"); await Choose(1); float cc = await Cir("fair"); await Choose(0); C.Bolt = new Vector4(1, 2, 3, 1); await Frames(2); float w1 = C.Bolt.W; await Frames(60); Check(cf > 0.5f && cr == 0 && ct == 0 && cc == 0 && w1 > 0 && C.Bolt.W == 0, $"clouds: cirrus {cf:0.0} in fair weather, {cr:0.0} in rain, {ct:0.0} in a storm, {cc:0.0} with the classic clouds; lightning inside goes out again");
		Settings.D = Settings.Parse(was); W.Mode = mode; W.Cur = cur; ApplySettings(); Clock.Speed = sp; await Frames(3);
	}

	async System.Threading.Tasks.Task CloudPictures(string dir)
	{
		var args = OS.GetCmdlineUserArgs(); var only = args.FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); DirAccess.MakeDirRecursiveAbsolute(dir); ui.Visible = false; Settings.Preset("high"); Settings.D.RenderScale = 0.67f; Settings.D.RealClouds = !args.Contains("--kind=classic"); Settings.D.CloudHalf = args.Contains("--half"); ApplySettings();
		var C = World.Clouds; var W = World.Weather; float b = C.Base; var c0 = new Camera3D { Far = Cam.Far, Near = 0.5f, Fov = 60 }; AddChild(c0); c0.Current = true; Clock.Speed = 0; var t = Cam.Target; float gy = World.T.Surface(t.X, t.Z);
		var views = new (string name, string wx, float hour, Vector3 at, float yaw, float pitch)[]
		{
			("ground", "fair", 11, new(t.X, gy + 40, t.Z), 0.6f, 0.35f), ("cloudy", "cloudy", 14, new(t.X, gy + 40, t.Z), 2.2f, 0.3f), ("above", "cloudy", 11, new(t.X, b + 2600, t.Z), 0.6f, -0.5f), ("among", "cloudy", 16, new(t.X, b + 500, t.Z), 0.6f, 0.05f),
			("level", "fair", 9, new(t.X, b - 250, t.Z), 1.2f, 0.06f), ("dusk", "cloudy", 20.2f, new(t.X, gy + 40, t.Z), -1.2f, 0.2f), ("storm", "storm", 15, new(t.X, b + 1500, t.Z), -1.3f, -0.02f), ("deck", "overcast", 12, new(t.X, b + 1200, t.Z), 0.9f, -0.25f), ("under", "overcast", 12, new(t.X, gy + 60, t.Z), 0.9f, 0.25f), ("stormlow", "storm", 15, new(t.X, gy + 40, t.Z), 2.2f, 0.25f), ("high", "fair", 13, new(t.X, 9000, t.Z), 0.6f, -1.1f),
		};
		if (args.Contains("--mist")) { await MistPictures(dir, c0); Quit(0); return; }
		if (args.Contains("--low")) { await LowPictures(dir, c0); Quit(0); return; }
		if (args.Contains("--travel")) { await TravelPictures(dir, c0); Quit(0); return; }
		if (args.Contains("--move"))   // a slow flight through the sky, 24 pictures: does anything flicker, crawl or jump
		{
			W.Mode = "cloudy"; W.SetNow("cloudy"); Clock.TimeOfDay = 11; float vy = args.Contains("--ground") ? gy + 40 : b + 500; for (int i = 0; i < 24; i++) { c0.GlobalPosition = new Vector3(t.X - (vy > b ? i * 14 : 0), vy, t.Z - (vy > b ? i * 20 : 0)) - Origin.Shift; c0.GlobalBasis = Basis.FromEuler(new Vector3(vy > b ? 0.05f : 0.5f, 2.2f + (vy > b ? -1.6f : i * 0.002f), 0)); await Frames(i == 0 ? 6 : 1); GetViewport().GetTexture().GetImage().SavePng($"{dir}/f{i:00}.png"); }
			Quit(0); return;
		}
		foreach (var v in views)
		{
			if (only != null && !only.Contains(v.name)) continue; W.Mode = v.wx; W.SetNow(v.wx); Clock.TimeOfDay = v.hour; c0.GlobalPosition = v.at - Origin.Shift; c0.GlobalBasis = Basis.FromEuler(new Vector3(v.pitch, v.yaw, 0)); World.StepTide(0); ulong ms = Time.GetTicksMsec();
			await Frames(3); if (v.name == "storm") C.Bolt = new Vector4(v.at.X - MathF.Sin(v.yaw) * 5000, b + 700, v.at.Z - MathF.Cos(v.yaw) * 5000, 1.4f); await Frames(1); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{v.name}.png"); GD.Print($"sky: {v.name} {Time.GetTicksMsec() - ms} ms");
		}
		Quit(0);
	}
}
