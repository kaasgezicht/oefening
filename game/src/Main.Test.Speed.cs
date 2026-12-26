using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Self-test "speed": the choices of Settings → Speed (plan step P4): an old settings file keeps its picture, every choice changes what it says, and all of them come back from the file.
public partial class Main
{
	async System.Threading.Tasks.Task TestSpeed(Action<bool, string> Check)
	{
		var W = World; string D0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); var (ct, cd, cp, cy) = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); int fps0 = Engine.MaxFps, sp0 = Clock.Speed; var vp = GetViewport(); Clock.Speed = 0;
		string Json(SettingsData d) => System.Text.Json.JsonSerializer.Serialize(d);
		// ---- a file from before these choices: everything as it was drawn then
		{
			string s = ""; bool ok = true;
			foreach (var (q, steps) in new[] { ("low", 12), ("medium", 18), ("high", 28), ("ultra", 40), ("custom", 18) })
			{
				var d = Settings.Parse("{\"Quality\":\"" + q + "\",\"RenderScale\":0.8,\"Fsr2\":" + (q == "ultra" ? "true" : "false") + "}"); s += $" {q} {d.CloudSteps}";
				ok &= d.CloudSteps == steps && d is { CloudHalf: false, WaterSimple: false, PlantShadows: 2, HouseDetail: 1, Life: 2, FxHalf: false, Msaa: 2, FpsCap: 0, VSync: true, FullScreen: false, AutoRes: 0 } && d.RenderScale == 0.8f && d.Fsr2 == (q == "ultra");
			}
			Check(ok, $"speed: an old settings file keeps its picture (steps through the clouds:{s})");
		}
		// ---- each choice, seen in the thing itself
		{
			var C = W.Clouds; var WV = W.Water; var v = FixedViews().First(q => q.name == "forest").at; Cam.Follow = null; Cam.Target = v; Cam.Dist = 60; Cam.Pitch = 0.4f; Cam.Yaw = 0.6f; Settings.Preset("medium"); ApplySettings(); await ViewAt(v, 60, 0.4f, 0.6f);   // (in the thickest wood)
			var people = GetTree().Root.FindChildren("*", "", true, false).OfType<PeopleView>().First(); var keepP = W.People.List.ToList(); var seen = new Dictionary<string, List<double>>();
			var rain = W.GetChildren().OfType<WeatherView>().First().GetChildren().OfType<GpuParticles3D>().First(); var home = (Node3D)GetTree().GetNodesInGroup("kit").First(n => ((string)n.Name).StartsWith("cottage") || n.GetChildCount() > 3); float End0() => home.GetChildren().OfType<MultiMeshInstance3D>().First(m => m.Name == "lod0").VisibilityRangeEnd;
			// a crowd round the camera
			for (int i = 0; i < 200; i++) W.People.List.Add(new Walker { X = v.X + i % 20, Z = v.Z + i / 20, Hash = (i + 0.5f) / 200, Sc = 1 });
			double Now(string id) => id switch
			{
				"cap" => Engine.MaxFps, "vsync" => Settings.D.VSync ? 1 : 0, "auto" => Settings.D.AutoRes, "clouds" => (C.Visible ? 1 : 0) + (C.Volumetric ? 2 : 0) + (C.Realistic ? 4 : 0), "lowclouds" => C.Low ? 1 : 0, "cloudsteps" => C.Steps, "cloudhalf" => C.SmallSize.X,
				"water" => WV.WaveLayers * 100 + 1 / WV.WavePace, "plantshadows" => Props.Shaded, "houses" => End0(), "life" => people.Drawn, "fx" => rain.Amount, "edges" => Settings.D.Fsr2 ? -1 : (int)vp.Msaa3D, _ => double.NaN,
			};
			var bad = new List<string>(); string line = "";
			foreach (var c in Speed.All)
			{
				var l = seen[c.Id] = new(); int was = c.Get(); for (int i = 0; i < c.Labels.Length; i++)
				{
					c.Set(i); if (c.Get() != i) bad.Add($"{c.Id} {i} reads {c.Get()}"); ApplySettings(); ApplyScreen(); await Frames(4); l.Add(Now(c.Id));
					// and from the file again
					Settings.D = Settings.Parse(Json(Settings.D)); if (c.Get() != i) bad.Add($"{c.Id} {i} is {c.Get()} after a restart");
				}
				c.Set(was); ApplySettings(); ApplyScreen(); await Frames(3); if (Now(c.Id) != l[was]) bad.Add($"{c.Id} does not go back ({Now(c.Id)}, was {l[was]})");
				if (l.Distinct().Count() != l.Count) bad.Add($"{c.Id} changes nothing somewhere"); if (c.Loses.Length < 10 || c.Loses.Length > 110) bad.Add($"{c.Id}: what you lose in one line"); line += $" {c.Id} {string.Join("/", l.Select(x => $"{x:0.#}"))}";
			}
			Check(bad.Count == 0, $"speed: every choice changes what it says, also after a restart:{line}{(bad.Count > 0 ? " BAD " + string.Join("; ", bad) : "")}");
			bool less = seen["cloudsteps"][3] < seen["cloudsteps"][0] && seen["plantshadows"][0] > seen["plantshadows"][1] && seen["plantshadows"][1] > 0 && seen["plantshadows"][2] == 0 && seen["houses"][3] < seen["houses"][0] * 0.45 && MathF.Abs((float)(seen["life"][1] / seen["life"][0]) - 0.5f) < 0.1f && seen["life"][2] < seen["life"][0] * 0.3 && seen["life"][2] > 0 && seen["fx"][1] * 2 == seen["fx"][0];
			Check(less, "speed: each step down is less to draw, and never nobody at all"); W.People.List.Clear(); W.People.List.AddRange(keepP);
			// half size: the same camera, half of what is drawn, and gone again when it is off
			Settings.D.CloudHalf = true; ApplySettings(); await Frames(3); var want = vp.GetVisibleRect().Size * vp.Scaling3DScale / 2; var got = C.SmallSize; Settings.D.CloudHalf = false; ApplySettings(); await Frames(2); Check(MathF.Abs(got.X - want.X) <= 16 && got.X > 0 && C.SmallSize == Vector2I.Zero, $"speed: clouds of half size are drawn at {got} for {want}, and not at all when off");
			// simple water at the wheel of a boat: the fine mesh and the full pace
			Settings.D.WaterSimple = true; ApplySettings(); var af = WV.Afloat; WV.Afloat = () => true; bool boat = !WV.Coarse && WV.WavePace < 0.04; WV.Afloat = () => false; bool shore = WV.Coarse && WV.WavePace > 0.06; WV.Afloat = af; Settings.D.WaterSimple = false; ApplySettings();
			Check(boat && shore, "speed: simple water keeps its shape at the wheel of a boat");
		}
		// ---- the Deck's choice, and away from it
		{
			Settings.D.FpsCap = 0; Settings.D.AutoRes = 0; Settings.Preset(Settings.Deck); var d = Settings.Parse(Json(Settings.D)); Settings.Preset("high"); var h = Settings.D;
			Check(d is { Quality: "deck", FpsCap: 40, AutoRes: 40, CloudHalf: true, HouseDetail: 0.8f, PlantShadows: 2 } && !d.BestLight && h is { FpsCap: 0, AutoRes: 0, CloudHalf: false, PlantShadows: 2, HouseDetail: 1, CloudSteps: 28 }, $"speed: Steam Deck: {d.FpsCap} fps, clouds {d.CloudSteps} steps at half size, house detail {d.HouseDetail * 100:0} %; High brings the full picture back");
		}
		// ---- behind another window the limit is the lower one, and the chosen one comes back
		{
			Settings.D.FpsCap = 40; ApplyScreen(); int a = Engine.MaxFps; Away(true, true); int b = Engine.MaxFps; Settings.D.FpsCap = 30; ApplyScreen(); int c = Engine.MaxFps; Away(false, true); int d = Engine.MaxFps; Check((a, b, c, d) == (40, AwayFps, AwayFps, 30), $"speed: frame limit {a}, in the background {b}, changed there {c}, in front again {d}");
		}
		// ---- the automatic resolution on made-up machines: ms = fixed + pixels × share
		{
			(float low, float end, int changes) Drive(float cpu, float gpu, float want, float cap, float secs, Func<float, float> load = null)
			{
				var A = new AutoRes(); float low = 1, t = 0; int n = 0; var rnd = new Random(3);
				while (t < secs) { float ms = MathF.Max(cpu, gpu * A.K * A.K * (load?.Invoke(t) ?? 1)); if (cap > 0) ms = MathF.Max(ms, 1000 / cap); if (rnd.Next(90) == 0) ms += 60; t += ms / 1000; if (A.Step(ms / 1000, want, cap)) { n++; if (A.K < 0.499f || A.K > 1) low = -9; } low = MathF.Min(low, A.K); } return (low, A.K, n);
			}
			var fine = Drive(8, 14, 55, 60, 60); var slow = Drive(8, 26, 55, 60, 120); var poor = Drive(8, 90, 40, 60, 60); var proc = Drive(40, 10, 40, 60, 50); var busy = Drive(8, 14, 55, 60, 240, t => t < 60 ? 1.8f : 1); var cap40 = Drive(8, 16, 40, 40, 60, t => t < 20 ? 2.2f : 1);
			Check(fine == (1, 1, 0), $"speed: automatic resolution leaves a fast machine alone, single slow pictures too {fine}");
			Check(slow.low > 0.7f && slow.low < 0.9f && slow.end < 0.95f && slow.changes < 30, $"speed: a slow one gets as small as needed, without going up and down all the time {slow}"); Check(poor.low == 0.5f, $"speed: never below half {poor}");
			Check(proc.end == 1, $"speed: when smaller doesn't help it goes back to sharp {proc}"); Check(busy.low < 0.85f && busy.end == 1 && cap40.low < 0.85f && cap40.end > cap40.low + 0.1f, $"speed: sharp again when it is quiet {busy}, also under a frame limit {cap40}");
			var off = new AutoRes(); for (int i = 0; i < 90; i++) off.Step(0.05f, 55); float k0 = off.K; bool ch = off.Step(0.05f, 0); Check(k0 < 1 && ch && off.K == 1, "speed: turned off, it is the chosen resolution again");
			float s0 = vp.Scaling3DScale, l0 = vp.MeshLodThreshold; Settings.D = Settings.Parse(D0); ApplySettings(); s0 = vp.Scaling3DScale; Settings.Auto.K = 0.8f; Settings.Resize(vp); float s1 = vp.Scaling3DScale; Settings.Auto.K = 1; Settings.Resize(vp); Check(MathF.Abs(s1 - s0 * 0.8f) < 1e-4f && vp.Scaling3DScale == s0, $"speed: the picture is drawn at {s1:0.00} instead of {s0:0.00}");
		}
		Settings.D = Settings.Parse(D0); ApplySettings(); Engine.MaxFps = fps0; Cam.Target = ct; Cam.Dist = cd; Cam.Pitch = cp; Cam.Yaw = cy; Clock.Speed = sp0; await Frames(5);
	}
}
