using Godot;
using System;
using System.Linq;

namespace Trein;

// The game's root. Command line (after --): --selftest (checks, report to stdout, quit; used by the build),
// --shot=<file.png>[,yaw,pitch,dist] (one picture, quit).
public partial class Main : Node3D
{
	public CameraRig Cam;
	public Props Props;
	public Sky3D Sky;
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
		TestScene.Build(this);
		var args = OS.GetCmdlineUserArgs();
		var shot = args.FirstOrDefault(a => a.StartsWith("--shot="));
		if (shot != null) { await Shot(shot.Substring(7)); return; }
		if (args.Contains("--selftest")) { await SelfTest(); return; }
		updater.Check(quiet: true);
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
			foreach (var name in new[] { "cottage", "tree_oak" })
			{
				var m = Models.Get(name);
				Check(m != null && m.Lods.Length == 3, $"model {name}: {m?.Lods.Length} detail levels, radius {m?.Radius:0.0} m");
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
		await Frames(4); Props.Update(Cam.GlobalPosition, 1, true); await Frames(20);
		GetViewport().GetTexture().GetImage().SavePng(a[0]); GD.Print("saved " + a[0]); GetTree().Quit(0);
	}
}
