using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A busy game to measure in (--build=busy): 40 trains on 60 km of line, grown villages, all boats out, houses going up near by and far
// away. With --measure the time and the garbage of every system are printed for a few situations (tools/bench.sh --busy).
public partial class Main
{
	/// builds the busy world and looks at the biggest village: returns how many trains and how many km there are
	async System.Threading.Tasks.Task<(int trains, float km)> BusyWorld(int lines = 40)
	{
		var W = World; var T = W.T; var rnd = new Random(5); int made = 0;
		for (int k = 0; k < lines * 6 && made < lines; k++)
		{
			float x = 400 + (float)rnd.NextDouble() * (T.W - 800), z = 400 + (float)rnd.NextDouble() * (T.W - 800), a = (float)rnd.NextDouble() * MathF.Tau; if (TrackGeo.Water0(x, z).presence > 0 || TrackGeo.Ground0(x, z) < (T.Sea ?? -1e9f) + 3) continue;
			int s0 = W.Net.Segs.Count; if (!W.DemoLine(x, z, Math.Clamp(x + MathF.Cos(a) * 1500, 200, T.W - 200), Math.Clamp(z + MathF.Sin(a) * 1500, 200, T.W - 200))) continue;
			made++; var sg = W.Net.Segs.Skip(s0).ToList(); foreach (var q in sg.Where(q => q.L > 60)) W.Net.AddSignal(q, q.L / 2);
			foreach (var q in new[] { sg[0], sg[^1] }.Distinct().Where(q => q.L > 80)) W.Net.Stations.Add(new Station { Id = W.Net.NextId++, Seg = q.Id, T = q.L / 2, Len = 66, Name = $"S{W.Net.NextId}" });
			var p = TrackGeo.Point(sg[0], 3); W.Trains.Add(new Vector3(p.x, 0, p.z), 4);
			if (made % 10 == 0) await Frames(1);
		}
		W.Net.ClearRouting();
		// villages grown by some years, the building sites finished; then one new house near the camera's village and one in each of the others
		var V = W.Villages; var big = V.List.OrderByDescending(v => v.Houses.Count).First(); foreach (var v in V.List) V.AddGrowth(v, v == big ? 140 : 60);
		for (int i = 0; i < 2400; i++) { V.Step(0.1); if (i % 200 == 0) await Frames(1); }
		foreach (var b in W.Coast?.H.SelectMany(h => h.Boats) ?? Array.Empty<Coast.Boat>()) if (W.Fishing?.Of(b) is { } s) s.Wait = 0;   // the fishermen leave
		Clock.Speed = 1; await Frames(20);
		Cam.Follow = null; Cam.Target = new Vector3(big.X, T.SampleH(big.X, big.Z), big.Z); Cam.Dist = 250; Cam.Pitch = 0.5f; Clock.Speed = 0;
		for (int i = 0; i < 600 && (Props.Pending > 0 || Jobs.Pending > 1 || i < 20); i++) await Frames(1);
		return (W.Trains.List.Count, W.Net.Length() / 1000);
	}

	/// what a number of seconds costs per frame: ms and KB of garbage in all and per system, houses' villages made again, plant cells looked at, wave steps
	public class Cost { public int Frames, Rebuilds, Cells, Waves; public double Ms, Kb, AllKb; public readonly Dictionary<string, (double ms, double max, double kb)> Of = new(); }
	async System.Threading.Tasks.Task<Cost> Measure(float secs, Action<float> at = null)
	{
		var c = new Cost(); int r0 = World.VillagesView.Rebuilds, v0 = Props.Visited, w0 = World.Water.WaveSteps; Prof.Take(); long a0 = GC.GetTotalAllocatedBytes(), m0 = GC.GetAllocatedBytesForCurrentThread(); ulong t0 = Time.GetTicksUsec(); long own = 0;
		while (true)
		{
			float t = (Time.GetTicksUsec() - t0) / 1e6f; if (t > secs) break; at?.Invoke(t / secs); await Frames(1); c.Frames++;
			long o0 = GC.GetAllocatedBytesForCurrentThread(); c.Ms += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000;
			foreach (var (k, ms, kb) in Prof.TakeAll()) { var o = c.Of.GetValueOrDefault(k); c.Of[k] = (o.ms + ms, Math.Max(o.max, ms), o.kb + kb); }
			own += GC.GetAllocatedBytesForCurrentThread() - o0;   // what the measuring itself makes
		}
		int n = Math.Max(1, c.Frames); c.Ms /= n; c.Kb = (GC.GetAllocatedBytesForCurrentThread() - m0 - own) / 1024.0 / n; c.AllKb = (GC.GetTotalAllocatedBytes() - a0 - own) / 1024.0 / n;
		foreach (var k in c.Of.Keys.ToList()) { var o = c.Of[k]; c.Of[k] = (o.ms / n, o.max, o.kb / n); }
		c.Rebuilds = World.VillagesView.Rebuilds - r0; c.Cells = Props.Visited - v0; c.Waves = World.Water.WaveSteps - w0; return c;
	}
	static string CostLine(string name, Cost c) => $"measure {name}: {c.Frames} frames, {c.Ms:0.0} ms, garbage {c.Kb:0} KB + {c.AllKb - c.Kb:0} on workers, villages {c.Rebuilds}, plant cells {c.Cells}, waves {c.Waves} | " +
		string.Join(" ", c.Of.OrderByDescending(q => q.Value.ms).Take(12).Select(q => $"{q.Key} {q.Value.ms:0.00}/{q.Value.max:0.0}")) + " | KB " + string.Join(" ", c.Of.Where(q => q.Value.kb > 0.5).OrderByDescending(q => q.Value.kb).Take(14).Select(q => $"{q.Key} {q.Value.kb:0}"));

	/// the situations --measure prints
	async System.Threading.Tasks.Task MeasureAll()
	{
		ui.Visible = true; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 60; Cam.Follow = null; await Frames(60);
		async System.Threading.Tasks.Task R(string name, float secs, int speed, Action<float> at = null) { Clock.Speed = speed; await Frames(20); GD.Print(CostLine(name, await Measure(secs, at))); }
		await R("still, paused", 5, 0);
		// and somewhere inland, looking to where no water shows
		var (t0, y0, p0) = (Cam.Target, Cam.Yaw, Cam.Pitch); var rnd = new Random(2); var T = World.T; float ty = MathF.Tan(Mathf.DegToRad(Cam.Fov) / 2);
		for (int k = 0; k < 2000; k++)
		{
			float x = (float)rnd.NextDouble() * T.W, z = (float)rnd.NextDouble() * T.W, yaw = (float)rnd.NextDouble() * 6.28f, h = T.SampleH(x, z); if (TrackGeo.Water0(x, z).presence > 0 || h < (T.Sea ?? -1e9f) + 5) continue;
			var b = Basis.FromEuler(new Vector3(-0.8f, yaw, 0)); if (World.Water.WavesShow(new Vector3(x, h, z) + b.Z * 255, b, ty * 1.7f, ty, 400 / ty)) continue; Cam.Target = new Vector3(x, h, z); Cam.Pitch = 0.8f; Cam.Yaw = yaw; break;
		}
		await Frames(40);
		for (int i = 0; i < 300 && !Props.Resting; i++) await Frames(1); await R("still, paused, no water in view", 4, 0); Cam.Target = t0; Cam.Yaw = y0; Cam.Pitch = p0; for (int i = 0; i < 300 && !Props.Resting; i++) await Frames(1);
			await R("still, 1x", 5, 1); await R("still, 8x", 5, 8); var c0 = Cam.Target; float W = World.T.W;
		await R("flying 60 m/s", 7, 1, u => { float x = Math.Clamp(c0.X + 420 * u, 50, W - 50); Cam.Target = new Vector3(x, World.T.SampleH(x, c0.Z), c0.Z); Cam.Dist = 60; Cam.Pitch = 0.3f; });
		if (World.Trains.List.Count > 0) { var ft = World.Trains.List[0]; Cam.Follow = () => ft.Pose.Any() ? ft.Pose[0].Origin : null; await R("riding along", 5, 1); Cam.Follow = null; }
	}

	/// what the flights below measured: every system's slowest frame, the longest the garbage collector held the game and how much garbage was made (MB), the models that kept a frame waiting, how near the camera plants and houses were still missing (m)
	class StallReport { public readonly Dictionary<string, (double ms, double cpu, int over)> Worst = new(); public double Pause, Garbage; public int Frames; public float Plants = 1e9f, Houses = 1e9f; public readonly List<string> Late = new(); }
	/// the benchmark's flights at 60 pictures a second, the first second left out (--stalls[=<flight>,...]). Counted is the processor time of the main thread
	/// without the collector's pauses (they land on whoever is at work); in brackets the clock's time where that is much longer: other threads had the cores
	async System.Threading.Tasks.Task<StallReport> Stalls(string only = null, float limit = 8, float most = 60)
	{
		static string Models() { var t = string.Join(" ", WebModels.Late.Select(q => $"{q.name} {q.ms:0}")); WebModels.Late.Clear(); return t; }
		ui.Visible = false; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 60; Clock.Speed = 1; Cam.Follow = null; Prof.Fine = true;
		GD.Print($"stalls start: {WebModels.Coming} models still being read; behind the loading screen waited {WebModels.LateMs:0} ms for: {Models()}"); await Frames(60);
		var all = new StallReport(); var c0 = Cam.Target;
		foreach (var (name, secs0, at) in Flights(c0))
		{
			if (only != null && !only.Split(',').Contains(name)) continue;
			float secs = MathF.Min(secs0, most); at(0); ulong t0 = Time.GetTicksUsec(); var w = new Dictionary<string, (double ms, double cpu, int over)>(); int n = 0; bool warm = all.Frames > 0; double sum = 0, worst = 0, gp = GC.GetTotalPauseDuration().TotalMilliseconds; long m0 = GC.GetTotalAllocatedBytes(); Prof.TakeJobs(); Models(); var pl = new List<float>(); var ho = new List<float>();
			while (true)
			{
				float t = (Time.GetTicksUsec() - t0) / 1e6f; if (t > secs) break; at(t / secs0); await Frames(1);
				double g = GC.GetTotalPauseDuration().TotalMilliseconds; if (warm || t > 1) { Prof.Worst(w, limit); n++; sum += g - gp; worst = Math.Max(worst, g - gp); } else Prof.Take(); gp = g;
				if (t > 1) { var cp = Cam.GlobalPosition + Origin.Shift; pl.Add(Props.Missing(cp)); ho.Add(World.VillagesView.Missing(cp)); }
			}
			double mb = (GC.GetTotalAllocatedBytes() - m0) / 1048576.0; var late = Models(); if (late != "") all.Late.Add(late);
			foreach (var (k, q) in w) { var a = all.Worst.GetValueOrDefault(k); all.Worst[k] = (Math.Max(a.ms, q.ms), Math.Max(a.cpu, q.cpu), a.over + q.over); }
			all.Frames += n; all.Pause = Math.Max(all.Pause, worst); all.Garbage += mb;
			GD.Print($"stalls {name}: {n} frames; collector at most {worst:0.0} ms, {sum:0} in all, {mb:0} MB garbage{(late != "" ? "; waited for models: " + late : "")} | " + string.Join(" ", w.Where(q => q.Value.cpu > 1.5).OrderByDescending(q => q.Value.cpu).Take(16).Select(q => $"{q.Key} {q.Value.cpu:0.0}{(q.Value.ms > q.Value.cpu * 1.5 ? $"({q.Value.ms:0})" : "")}{(q.Value.over > 0 ? $"x{q.Value.over}" : "")}")));
			pl.Sort(); ho.Sort(); if (pl.Count > 0) { all.Plants = MathF.Min(all.Plants, pl[0]); all.Houses = MathF.Min(all.Houses, ho[0]); GD.Print($"stalls {name}: plants missing from {pl[0]:0} m (1 %: {pl[pl.Count / 100]:0}, half: {pl[pl.Count / 2]:0}), houses from {ho[0]:0} m (1 %: {ho[ho.Count / 100]:0})"); }
			GD.Print($"stalls {name}: workers " + string.Join(", ", Prof.TakeJobs().Select(q => $"{q.name} {q.n}x, at most {q.max:0.0} ms, {q.mb:0} MB")));
		}
		if (World.T.Land != null) GD.Print($"land: {World.T.Land.Made} regions made, {World.T.Land.Read} from disk\n{RegionSet.WaitText()}"); Prof.Fine = false; return all;
	}

}
