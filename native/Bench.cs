using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TreinBench;

// The same steps as the web version's "Would Godot help?" check (js/nativecheck.js), so the two reports can be compared line by line:
//   1. a camera flight through the benchmark places (camera turning round its target): frame times, CPU and GPU time per frame
//   2. views held still at 100/75/50 % render size: GPU time (Godot measures it per frame), CPU time to issue the frame, draws
//   3. the cost of a draw call; 4. raw GPU speed (arithmetic, blended fill rate)
//   5. the same views with Godot's lighting (bounce light, ambient occlusion, volumetric fog): what nicer lighting costs here
//   6. (full) 4 minutes of play: does the phone slow down when warm
public partial class Bench : Node
{
	public World W;
	public Action<string, float> Say = (s, f) => { };
	public bool Stop;
	public bool Short;   // self-test: everything very short
	public string Report = "", Json = "";
	Rid vp;
	record Frame(double dt, double gpu, double cpu, double proc);
	List<Frame> rec;
	float yawSpeed;
	float yaw;

	public override void _Process(double delta)
	{
		if (W == null || W.Place < 0) return;
		yaw += (float)delta * yawSpeed;
		if (yawSpeed != 0) W.SetCamera(W.Place, yaw);
		rec?.Add(new Frame(delta * 1000, RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp), RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp), Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000));
	}

	async Task Frames(int n) { for (int i = 0; i < n && !Stop; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
	async Task Wait(double sec) { var t = Time.GetTicksMsec(); while (!Stop && Time.GetTicksMsec() - t < sec * 1000) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
	static double Med(IEnumerable<double> a) { var s = a.OrderBy(x => x).ToArray(); return s.Length == 0 ? 0 : s[s.Length / 2]; }
	static double Pct(IEnumerable<double> a, double p) { var s = a.OrderBy(x => x).ToArray(); return s.Length == 0 ? 0 : s[Math.Min(s.Length - 1, (int)(s.Length * p))]; }
	static string F1(double x) => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
	static string F0(double x) => x.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
	static string Fps(double ms) { var v = 1000 / Math.Max(ms, 0.01); return v < 10 ? F1(v) : F0(v); }

	public async Task Run(bool full)
	{
		Stop = false; var t0 = Time.GetTicksMsec();
		vp = GetViewport().GetViewportRid();
		RenderingServer.ViewportSetMeasureRenderTime(vp, true);
		var L = new StringBuilder(); var J = new Dictionary<string, object>();
		var places = W.PlaceNames;
		string gpuName = RenderingServer.GetVideoAdapterName(), scr = $"{GetViewport().GetVisibleRect().Size.X}×{GetViewport().GetVisibleRect().Size.Y}";
		L.AppendLine($"Trein Bench ({(full ? "full" : "quick")}) · build {Build.Number} · Godot {Engine.GetVersionInfo()["string"]} · {gpuName} · {RenderingServer.GetVideoAdapterApiVersion()} · {OS.GetProcessorCount()} cores · {OS.GetModelName()} · screen {scr} · data from Trein {W.Meta.GetProperty("version").GetString()}");
		L.AppendLine($"loading the world: {F0(W.LoadMs)} ms to read and unpack, {F0(W.BuildMs)} ms to build the meshes");

		// ---- 1. flight
		var pick = Enumerable.Range(0, places.Count).Where(i => full || i % 2 == 0).Take(full ? 99 : 6).ToList();
		if (Short) pick = pick.Take(2).ToList();
		double sec = Short ? 1 : full ? 8 : 5;
		var flight = new List<(string, List<Frame>, int, int)>();
		for (int k = 0; k < pick.Count && !Stop; k++)
		{
			Say($"1/5 Flying through the world: {places[pick[k]]} ({k + 1}/{pick.Count})", 0.05f + 0.4f * k / pick.Count);
			var tl = Time.GetTicksUsec(); W.ShowPlace(pick[k]); var build = (Time.GetTicksUsec() - tl) / 1000.0;
			yaw = 0; yawSpeed = 0.22f; rec = new List<Frame>(); await Wait(sec); var fr = rec; rec = null; yawSpeed = 0;
			flight.Add((places[pick[k]], fr.Skip(1).ToList(), (int)build, W.Instances));
		}
		var all = flight.SelectMany(f => f.Item2).ToList();
		var dts = all.Select(f => f.dt).ToList();
		L.AppendLine(); L.AppendLine("THE GAME WORLD, FLYING THROUGH IT (live; GPU = the GPU's own time per frame)");
		L.AppendLine($"frames: median {F1(Med(dts))} ms ({Fps(Med(dts))} fps), 95% under {F1(Pct(dts, 0.95))} ms, worst {F0(dts.DefaultIfEmpty(0).Max())} ms · frames over 50 ms: {dts.Count(x => x > 50)} · GPU median {F1(Med(all.Select(f => f.gpu)))} ms · CPU (drawing) median {F1(Med(all.Select(f => f.cpu)))} ms · CPU (game code) median {F1(Med(all.Select(f => f.proc)))} ms");
		foreach (var (name, fr, build, inst) in flight)
			L.AppendLine($"  {name,-22} {Fps(Med(fr.Select(f => f.dt))),4} fps  worst {F0(fr.Select(f => f.dt).DefaultIfEmpty(0).Max()),4} ms  GPU {F1(Med(fr.Select(f => f.gpu)))} ms  CPU {F1(Med(fr.Select(f => f.cpu)))} ms  ({inst} instances, set up in {build} ms)");
		J["flight"] = flight.Select(f => new { place = f.Item1, frames = f.Item2.Select(x => new[] { Math.Round(x.dt, 2), Math.Round(x.gpu, 2), Math.Round(x.cpu, 2), Math.Round(x.proc, 2) }) }).ToList();
		if (Stop) { Finish(L, J, t0); return; }

		// ---- 2. views held still
		string[] viewNames = { "Grand station", "Village from above", "Landscape (wide)", "Platform with people", "Lake shore" };
		var views = viewNames.Select(n => places.IndexOf(n)).Where(i => i >= 0).Take(Short ? 1 : full ? 5 : 3).ToList();
		L.AppendLine(); L.AppendLine("VIEWS HELD STILL (GPU time per frame at 100 / 75 / 50 % render size; CPU = time to issue the frame; web version's draws and triangles for the same view)");
		var vj = new List<object>();
		for (int k = 0; k < views.Count && !Stop; k++)
		{
			int p = views[k]; W.ShowPlace(p); Say($"2/5 Measuring views: {places[p]}", 0.45f + 0.2f * k / views.Count);
			var res = new List<(float sc, double gpu, double cpu, long draws, long prims, Vector2I size)>();
			foreach (var sc in (k < 2 || full) ? new[] { 1f, 0.75f, 0.5f } : new[] { 1f })
				res.Add(await Hold(sc));
			var web = W.WebStats(p);
			L.AppendLine($"  {places[p],-20} {res[0].size.X}×{res[0].size.Y}  GPU {string.Join(" / ", res.Select(r => F1(r.gpu)))} ms  CPU {F1(res[0].cpu)} ms  {res[0].draws} draws {F1(res[0].prims / 1e6)}M tris  (web: {web.GetProperty("draws").GetInt32()} draws {F1(web.GetProperty("tris").GetDouble() / 1e6)}M tris at {web.GetProperty("w").GetInt32()}×{web.GetProperty("h").GetInt32()})");
			vj.Add(new { place = places[p], res = res.Select(r => new { r.sc, r.gpu, r.cpu, r.draws, r.prims, w = r.size.X, h = r.size.Y }) });
		}
		J["views"] = vj;
		if (Stop) { Finish(L, J, t0); return; }

		// ---- 3 + 4. draw calls and raw GPU speed
		Say("3/5 Draw calls and raw GPU speed", 0.66f);
		var micro = await Micro();
		L.AppendLine(); L.AppendLine("ENGINE AND GPU");
		L.AppendLine($"draw call: {F1(micro.drawUs)} µs each on the CPU (same mesh and material) · {F1(micro.drawSwapUs)} µs with mesh/material changes");
		L.AppendLine(double.IsNaN(micro.gflops) ? "GPU arithmetic and fill rate: not measured (no GPU timings on this device)" : $"GPU arithmetic: {F0(micro.gflops)} GFLOPS · fill rate with blending: {F1(micro.gpix)} Gpixels/s");
		J["micro"] = new { micro.drawUs, micro.drawSwapUs, micro.gflops, micro.gpix };
		if (Stop) { Finish(L, J, t0); return; }

		// ---- 5. Godot's lighting on the same views
		L.AppendLine(); L.AppendLine("WITH GODOT'S LIGHTING (bounce light SDFGI, ambient occlusion SSAO + SSIL, volumetric fog, 4 shadow splits) vs the web look, 100 % size");
		var lj = new List<object>();
		foreach (var p in views.Take(Short ? 1 : 2))
		{
			Say($"4/5 Godot lighting: {places[p]}", 0.75f);
			W.ShowPlace(p); W.SetLook(false); var a = await Hold(1); W.SetLook(true); await Frames(Short ? 5 : 90); var b = await Hold(1); W.SetLook(false);
			L.AppendLine($"  {places[p],-20} web look GPU {F1(a.gpu)} ms → Godot lighting GPU {F1(b.gpu)} ms {(a.gpu > 0.01 ? $"(+{F0(100 * (b.gpu / a.gpu - 1))}%)" : "")}");
			lj.Add(new { place = places[p], web = a.gpu, godot = b.gpu });
		}
		J["lighting"] = lj;

		// ---- 6. CPU tasks: the same code as js/cputasks.js in the web version (same checksums), timed here in C#
		if (!Stop)
		{
			Say("5/5 CPU tasks: terrain, routes, walkers (the screen stops for a few seconds)", 0.78f);
			await Frames(3);
			var ct = CpuTasks.Run(Short ? 1 : 3);
			L.AppendLine(); L.AppendLine("CPU TASKS (the same code as the web version's check, in C#; equal checksums = equal work)");
			foreach (var kv in ct) L.AppendLine($"  {kv.Key,-8} {F1(kv.Value.ms),7} ms   check {kv.Value.check}");
			J["cpu"] = ct.ToDictionary(kv => kv.Key, kv => (object)new { ms = kv.Value.ms, check = kv.Value.check });
		}

		// ---- 7. heat
		if (full && !Stop)
		{
			int p = Math.Max(0, places.IndexOf("Landscape (wide)")); W.ShowPlace(p); yaw = 0; yawSpeed = 0.05f;
			var fps = new List<double>(); int secs = Short ? 20 : 240;
			for (int s = 0; s < secs && !Stop; s += 10)
			{
				Say($"Heat test: playing for {secs / 60} minutes ({s / 10 + 1}/{secs / 10})", 0.8f + 0.2f * s / secs);
				rec = new List<Frame>(); var tt = Time.GetTicksMsec(); await Wait(10); fps.Add(rec.Count / ((Time.GetTicksMsec() - tt) / 1000.0)); rec = null;
			}
			yawSpeed = 0;
			if (fps.Count >= 2)
			{
				double a = fps.Take(3).Average(), b = fps.TakeLast(3).Average();
				L.AppendLine(); L.AppendLine("HEAT (fps per 10 s over the test)"); L.AppendLine(string.Join(" ", fps.Select(F0)));
				L.AppendLine($"first 30 s {F0(a)} fps → last 30 s {F0(b)} fps ({F0(100 * (b / a - 1))}%)");
			}
			J["heat"] = fps;
		}
		Finish(L, J, t0);
	}

	void Finish(StringBuilder L, Dictionary<string, object> J, ulong t0)
	{
		GetViewport().Scaling3DScale = 1;
		if (Stop) L.AppendLine("(stopped)");
		L.AppendLine($"run {F0((Time.GetTicksMsec() - t0) / 1000.0)} s · {OS.GetName()} {OS.GetVersion()} · renderer {ProjectSettings.GetSetting("rendering/renderer/rendering_method.mobile")}");
		Report = L.ToString();
		J["build"] = Build.Number; J["report"] = Report;
		Json = System.Text.Json.JsonSerializer.Serialize(J, new System.Text.Json.JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals });
	}

	async Task<(float sc, double gpu, double cpu, long draws, long prims, Vector2I size)> Hold(float sc)
	{
		GetViewport().Scaling3DScale = sc; await Frames(Short ? 3 : 12);
		var g = new List<double>(); var c = new List<double>();
		for (int i = 0; i < (Short ? 4 : 30) && !Stop; i++) { await Frames(1); g.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp)); c.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp)); }
		var size = (Vector2I)(GetViewport().GetVisibleRect().Size * sc);
		long draws = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), prims = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
		GetViewport().Scaling3DScale = 1;
		return (sc, Med(g), Med(c), draws, prims, size);
	}

	// small tests in their own viewports: the CPU cost of a draw call, GPU arithmetic and blended fill rate
	async Task<(double drawUs, double drawSwapUs, double gflops, double gpix)> Micro()
	{
		SubViewport Sub(int size, out Node3D root)
		{
			var sv = new SubViewport { Size = new Vector2I(size, size), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, OwnWorld3D = true, TransparentBg = false };
			AddChild(sv); root = new Node3D(); sv.AddChild(root);
			root.AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 2, Position = new Vector3(0, 0, 2), Current = true });
			RenderingServer.ViewportSetMeasureRenderTime(sv.GetViewportRid(), true);
			return sv;
		}
		async Task<(double gpu, double cpu)> Measure(SubViewport sv)
		{
			await Frames(Short ? 3 : 10); var g = new List<double>(); var c = new List<double>();
			for (int i = 0; i < (Short ? 4 : 20); i++) { await Frames(1); g.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(sv.GetViewportRid())); c.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(sv.GetViewportRid())); }
			return (Med(g), Med(c));
		}
		// draw calls: 2000 small quads, each its own draw
		var sv1 = Sub(256, out var r1);
		var m1 = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.5f, 0.2f) };
		var m2 = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.2f, 0.5f, 1) };
		var q1 = new QuadMesh { Size = new Vector2(0.02f, 0.02f) }; var q2 = new PlaneMesh { Size = new Vector2(0.02f, 0.02f), Orientation = PlaneMesh.OrientationEnum.Z };
		var empty = await Measure(sv1);
		var nodes = new List<MeshInstance3D>(); int N = 2000; var rng = new RandomNumberGenerator { Seed = 7 };
		for (int i = 0; i < N; i++) { var mi = new MeshInstance3D { Mesh = q1, MaterialOverride = m1, Position = new Vector3(rng.RandfRange(-0.95f, 0.95f), rng.RandfRange(-0.95f, 0.95f), 0) }; r1.AddChild(mi); nodes.Add(mi); }
		var same = await Measure(sv1);
		for (int i = 0; i < N; i++) if ((i & 1) == 1) { nodes[i].Mesh = (i & 2) == 0 ? q2 : q1; nodes[i].MaterialOverride = (i & 2) == 0 ? m2 : m1; }
		var swap = await Measure(sv1);
		sv1.QueueFree();
		// arithmetic: 6 full-size quads, each pixel 512 steps of a vec4 multiply-add (8 floating-point operations)
		var alu = new Shader { Code = "shader_type spatial; render_mode unshaded, depth_test_disabled, cull_disabled, shadows_disabled;\nuniform int n = 512; uniform vec4 k = vec4(0.999, 0.001, 0.5, 0.0);\nvoid fragment(){ vec4 a = vec4(FRAGCOORD.xy * 1e-3, k.z, 1.0); for (int i = 0; i < n; i++) { a = a * k.x + k.y; } ALBEDO = a.rgb; }" };
		var sv2 = Sub(512, out var r2); var e2 = await Measure(sv2);
		for (int i = 0; i < 6; i++) r2.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = new ShaderMaterial { Shader = alu } });
		var a2 = await Measure(sv2); sv2.QueueFree();
		// fill: 24 full-size blended quads in 1024²
		var fill = new Shader { Code = "shader_type spatial; render_mode unshaded, depth_test_disabled, cull_disabled, blend_mix, shadows_disabled;\nvoid fragment(){ ALBEDO = vec3(0.1, 0.2, 0.3); ALPHA = 0.1; }" };
		var sv3 = Sub(1024, out var r3); var e3 = await Measure(sv3);
		for (int i = 0; i < 24; i++) r3.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = new ShaderMaterial { Shader = fill } });
		var a3 = await Measure(sv3); sv3.QueueFree();
		double gpuA = a2.gpu - e2.gpu, gpuF = a3.gpu - e3.gpu;
		if (gpuA <= 0.001 || gpuF <= 0.001) { gpuA = double.NaN; gpuF = double.NaN; }
		return ((same.cpu - empty.cpu) * 1000 / N, (swap.cpu - empty.cpu) * 1000 / N, 512.0 * 512 * 512 * 8 * 6 / (gpuA / 1000) / 1e9, 1024.0 * 1024 * 24 / (gpuF / 1000) / 1e9);
	}
}
