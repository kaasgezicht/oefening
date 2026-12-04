using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// The game's root. Command line (after --): --selftest (checks, report to stdout, quit; used by the build),
// --shot=<file.png>[,yaw,pitch,dist[,near]] (one picture, quit; yaw/pitch in radians; near = rock or a Veg kind number 0..4:
// look at the nearest one of those; t<f> = the laid track at fraction f of its length).
public partial class Main : Node3D
{
	public CameraRig Cam;
	public Props Props;
	public Sky3D Sky;
	public GameWorld World;
	Ui ui;
	Updater updater;

	public override async void _Ready()
	{
		Settings.Load();
		Settings.Apply(GetViewport());
		Jobs.Start();
		Log.Info($"Trein build {Build.Number}, {OS.GetName()} {OS.GetModelName()}, {System.Environment.ProcessorCount} cores, {Jobs.Workers} workers");
		Sky = new Sky3D(); AddChild(Sky);
		Cam = new CameraRig(); AddChild(Cam);
		Props = new Props(); AddChild(Props);
		ui = new Ui(this); AddChild(ui);
		updater = new Updater(this, ui.Toast);
		ui.UpdateButton = () => updater.Check();
		var args = OS.GetCmdlineUserArgs();
		var p = new WorldParams(); WorldParams.Presets[0].set(p);
		if (args.Contains("--selftest") || args.Any(a => a.StartsWith("--shot="))) p.worldSize = 4096;   // smaller and quicker for the checks
		World = new GameWorld(this); AddChild(World);
		var loaded = new System.Threading.Tasks.TaskCompletionSource();
		World.Loaded += () => loaded.TrySetResult();
		World.Generate(p, (f, l) => CallDeferred(nameof(Progress), f, l));
		await loaded.Task;
		StartView();
		var tod = args.FirstOrDefault(a => a.StartsWith("--time="));   // --time=<hours>: the clock for this run (checks)
		if (tod != null) Sky.TimeOfDay = float.Parse(tod.Substring(7), System.Globalization.CultureInfo.InvariantCulture);
		var shot = args.FirstOrDefault(a => a.StartsWith("--shot="));
		if (shot != null) { await Shot(shot.Substring(7)); return; }
		if (args.Contains("--selftest")) { await SelfTest(); return; }
		updater.Check(quiet: true);
	}

	void Progress(float f, string label) => ui.Loading(f, label);

	/// a first view: the highest island's flank, looking at its peak
	void StartView()
	{
		var T = World.T; ui.Loading(1, null);
		Vector3 best = new(T.W / 2, 0, T.W / 2); float bh = -1;
		if (T.BigMtns != null) foreach (var b in T.BigMtns) if (b.H > bh) { bh = (float)b.H; best = new Vector3((float)b.x, 0, (float)b.z); }
		// walk from the peak toward the island's coast and stop on gentle ground a bit above the sea
		Vector3 dir = new Vector3(1, 0, 0.4f).Normalized(), at = best;
		for (float d = 0; d < T.W / 2; d += 20) { var q = best + dir * d; float h = T.Surface(q.X, q.Z); if (h < (T.Sea ?? 0) + 25) break; at = q; }
		Cam.Target = new Vector3(at.X, T.Surface(at.X, at.Z), at.Z); Cam.Dist = 420; Cam.Pitch = 0.32f;
		var to = best - at; Cam.Yaw = Mathf.Atan2(-to.X, -to.Z);
	}

	public override void _Process(double delta)
	{
		Jobs.Pump();
		Props.Update(Cam.GlobalPosition, delta);
	}

	async System.Threading.Tasks.Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

	async System.Threading.Tasks.Task SelfTest()
	{
		int fails = 0;
		void Check(bool ok, string what) { Log.Info((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }
		try
		{
			// worker threads hand results back to the main thread
			int got = 0; for (int i = 0; i < 20; i++) { int k = i; Jobs.Run(() => k * k, r => got += r); }
			for (int i = 0; i < 200 && got != 2470; i++) await Frames(1);
			Check(got == 2470, $"jobs: 20 results back on the main thread ({got})");
			foreach (var name in new[] { "cottage", "tree_oak", "tree_spruce", "tree_pine", "tree_birch", "bush", "rock", "cloud" })
			{
				var m = Models.Get(name);
				Check(m != null && m.Lods.Length >= 3, $"model {name}: {m?.Lods.Length} detail levels, radius {m?.Radius:0.0} m");
				for (int l = 0; m != null && l < m.Lods.Length; l++)
				{
					var arr = m.Lods[l].SurfaceGetArrays(0);
					var nr = arr[(int)Mesh.ArrayType.Normal].AsVector3Array(); var col = arr[(int)Mesh.ArrayType.Color].AsColorArray();
					int bad = 0; foreach (var v in nr) if (!v.IsFinite() || Mathf.Abs(v.Length() - 1) > 0.05f) bad++;
					var avg = new Color(0, 0, 0, 0); foreach (var c in col) avg += c; if (col.Length > 0) avg /= col.Length;
					Check(bad == 0 && col.Length == nr.Length, $"  level {l}: {m.Lods[l].GetSurfaceCount()} surfaces, {nr.Length} vertices, {bad} bad normals, {col.Length} colours, average {avg}");
				}
			}
			Check(Props.Count > 100, $"props placed: {Props.Count}");
			var T = World.T;
			Check(T.N == 512 && T.H.All(float.IsFinite), $"world {T.W} m, {T.N}² cells, heights finite");
			Check(T.Sea != null && T.H.Max() > T.Sea + 100, $"islands: sea at {T.Sea}, highest ground {T.H.Max():0} m, {T.Islands?.Count} islands");
			Check(T.Stats.GetValueOrDefault("lakes") + T.Stats.GetValueOrDefault("river cells") > 0, $"water: {T.Stats.GetValueOrDefault("lakes")} lakes, {T.Stats.GetValueOrDefault("river cells")} river cells, {T.Streams.Count} streams");
			Log.Info("generation times (ms, cumulative): " + string.Join(", ", T.Stats.Where(kv => kv.Key.EndsWith(" ms")).Select(kv => $"{kv.Key[..^3]} {kv.Value:0}")));
			await Frames(5);
			GD.Print(fails == 0 ? "SELFTEST OK" : $"SELFTEST FAILED: {fails} checks");
			GetTree().Quit(fails == 0 ? 0 : 1);
		}
		catch (Exception e) { GD.PrintErr("SELFTEST FAILED: " + e); GetTree().Quit(1); }
	}

	async System.Threading.Tasks.Task Shot(string spec)
	{
		var a = spec.Split(',');
		ui.Visible = false;
		if (a.Length >= 4) { Cam.Yaw = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); Cam.Pitch = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); Cam.Dist = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); }
		if (OS.GetCmdlineUserArgs().Contains("--track"))
		{
			// a demo line from the view's centre towards the mountain, then look at it from beside its middle
			var c = Cam.Target; var isl = World.T.Islands?.OrderByDescending(q => q.H).FirstOrDefault();
			var top = isl != null ? new Vector2((float)isl.x, (float)isl.z) : new Vector2(World.T.W / 2, World.T.W / 2);
			var d = (top - new Vector2(c.X, c.Z)).Normalized();
			World.DemoLine(c.X, c.Z, c.X - d.Y * 700 + d.X * 150, c.Z + d.X * 700 + d.Y * 150);   // along the hillside
		}
		if (a.Length >= 5 && a[4].StartsWith("t"))
		{
			// t<f>: look at the laid track, f = 0..1 along its length
			float f = float.Parse(a[4][1..], System.Globalization.CultureInfo.InvariantCulture), want = f * World.Net.Segs.Sum(q => q.L);
			foreach (var sg in World.Net.Segs)
			{
				if (want > sg.L) { want -= sg.L; continue; }
				var p = TrackGeo.Point(sg, want); Cam.Target = new Vector3(p.x, TrackGeo.Y(sg, want), p.z); break;
			}
		}
		else if (a.Length >= 5)
		{
			var list = a[4] == "rock" ? World.T.Veg.Rocks : World.T.Veg.Trees[int.Parse(a[4])];
			float best = float.MaxValue;
			for (int k = 0; k + 7 < list.Count; k += 8)
			{
				float d = new Vector2(list[k] - Cam.Target.X, list[k + 2] - Cam.Target.Z).LengthSquared();
				if (d < best) { best = d; Cam.Target = new Vector3(list[k], list[k + 1] + 1f, list[k + 2]); }
			}
		}
		await Frames(4); Props.Update(Cam.GlobalPosition, 1, true); await Frames(20);
		GetViewport().GetTexture().GetImage().SavePng(a[0]); GD.Print("saved " + a[0]); GetTree().Quit(0);
	}
}
