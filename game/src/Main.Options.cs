using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// --bench-options=<file.md>[,secs[,place[,text]]]: what each choice of Settings → Speed saves on this machine (tools/bench-options.sh). In the busy game, at four places
// (or one, and only the choices with that text in them),
// the picture is measured with the choice off, on, off, on: the middle picture time of each, so a machine that grows warm doesn't count. No limit, no V-sync.
public partial class Main
{
	async System.Threading.Tasks.Task BenchOptions(string arg)
	{
		var q = arg.Split(','); string file = q[0]; float secs = q.Length > 1 ? float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) : 1.5f; var D0 = System.Text.Json.JsonSerializer.Serialize(Settings.D);
		ui.Visible = false; GetViewport().Disable3D = true; await BusyWorld(); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; Clock.Speed = 1; bool fplus = Settings.ForwardPlus; var rid = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(rid, true);
		var tests = new List<(string name, Action on)>();
		foreach (var c in Speed.All.Where(c => !c.Play)) for (int i = 1; i < c.Labels.Length; i++) { int k = i; if (c.Id == "edges" && k == 3 && !fplus) continue; tests.Add(($"{c.Name}: {c.Labels[k]}", () => c.Set(k))); }
		tests.Add(("Shadows: off", () => Settings.D.Shadows = false)); tests.Add(("Shadow distance: half", () => Settings.D.ShadowDistance /= 2)); tests.Add(("Plants up to: half as far", () => Settings.D.TreeDistance /= 2));
		tests.Add(("Tall grass: off", () => Settings.D.TallGrass = 0)); tests.Add(("Resolution: 80 % of now", () => Settings.D.RenderScale *= 0.8f));
		if (fplus) { tests.Add(("Ambient occlusion: on", () => Settings.D.Ssao = true)); tests.Add(("Bounced light: on", () => Settings.D.Ssil = true)); tests.Add(("Sun rays: on", () => Settings.D.VolFog = true)); tests.Add(("Reflections: on", () => Settings.D.Ssr = true)); }
		if (q.Length > 3) tests.RemoveAll(t => !t.name.Contains(q[3], StringComparison.OrdinalIgnoreCase));
		void Full() { Settings.D = Settings.Parse(D0); foreach (var c in Speed.All) if (!c.Play && c.Id is not "edges" and not "cloudsteps") c.Set(0); }
		void Use() { ApplySettings(); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; if (World.Grass != null && World.Grass.Level != Settings.D.TallGrass) { World.Grass.Level = Settings.D.TallGrass; World.Grass.Reset(); } }
		async System.Threading.Tasks.Task<(double ms, double gpu)> One()
		{
			Use(); await Frames(8); ulong s0 = Time.GetTicksUsec(); while (Props.Pending > 0 && Time.GetTicksUsec() - s0 < 2e6) await Frames(1); await Frames(4);
			var ms = new List<double>(); var gpu = new List<double>(); ulong t0 = Time.GetTicksUsec(), last = t0; while (ms.Count < 5 || Time.GetTicksUsec() - t0 < secs * 1e6) { await Frames(1); ulong n = Time.GetTicksUsec(); ms.Add((n - last) / 1000.0); last = n; gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid)); }
			ms.Sort(); gpu.Sort(); return (ms[ms.Count / 2], gpu[gpu.Count / 2]);
		}
		var views = FixedViews().Where(v => q.Length > 2 ? v.name == q[2] : v.name is "village" or "harbour" or "forest" or "plane").ToList(); var cell = new Dictionary<(int, string), double>(); var all = new Dictionary<string, (double ms, double gpu)>();
		foreach (var v in views)
		{
			GetViewport().Disable3D = true; Full(); Use(); await ViewAt(v.at, v.dist, v.pitch, v.yaw); GetViewport().Disable3D = false; var a0 = await One(); all[v.name] = a0; GD.Print($"options {v.name}: {a0.ms:0.0} ms, graphics {a0.gpu:0.0} ms");
			for (int i = 0; i < tests.Count; i++)
			{
				var off = new double[2]; var on = new double[2]; for (int r = 0; r < 2; r++) { Full(); off[r] = (await One()).ms; tests[i].on(); on[r] = (await One()).ms; }
				cell[(i, v.name)] = (off[0] - on[0] + off[1] - on[1]) / 2; GD.Print($"options {v.name} {tests[i].name}: {cell[(i, v.name)]:0.00} ms");
			}
		}
		Settings.D = Settings.Parse(D0); Use();
		var o = new System.Text.StringBuilder(); o.AppendLine($"# What each choice saves (ms a picture; more is better, below 0: it costs)\n\n{RenderingServer.GetVideoAdapterName()}, {RenderingServer.GetCurrentRenderingMethod()}, {GetWindow().Size.X} × {GetWindow().Size.Y}, resolution {Settings.D.RenderScale * 100:0} %, version {Build.Number}, {DateTime.Now:yyyy-MM-dd HH:mm}\n");
		o.AppendLine("| Choice | " + string.Join(" | ", views.Select(v => v.name)) + " |\n|---|" + string.Concat(views.Select(_ => "---:|"))); o.AppendLine("| **everything full (whole picture)** | " + string.Join(" | ", views.Select(v => $"**{all[v.name].ms:0.0}** (graphics {all[v.name].gpu:0.0})")) + " |");
		for (int i = 0; i < tests.Count; i++) o.AppendLine($"| {tests[i].name} | " + string.Join(" | ", views.Select(v => $"{cell[(i, v.name)]:0.0}")) + " |");
		System.IO.File.WriteAllText(file, o.ToString()); GD.Print("options written: " + file);
	}
}
