using Godot;
using System;
using System.Linq;

namespace TreinBench;

// The start screen over the 3D world: quick / full check, the lighting switch, copy results, update.
// Command line (after --): --selftest (everything very short, report to stdout, quit; used by the build), --shot=<place>,<file.png>[,godot]
public partial class Main : Control
{
	World world;
	Bench bench;
	Label status, title;
	RichTextLabel result;
	Control buttons;
	Button stopBtn, lookBtn;
	Updater updater;
	float S;

	public override async void _Ready()
	{
		S = Math.Max(1f, DisplayServer.ScreenGetScale());
		var args = OS.GetCmdlineUserArgs();
		BuildUi();
		status.Text = "Loading the benchmark world…";
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		world = new World(); GetParent().CallDeferred(Node.MethodName.AddChild, world);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		try { world.Load(); }
		catch (Exception e) { status.Text = "Could not load the world: " + e.Message; GD.PrintErr(e.ToString()); if (args.Contains("--selftest") || args.Any(a => a.StartsWith("--shot="))) GetTree().Quit(1); return; }
		world.ShowPlace(0);
		bench = new Bench { W = world, Say = (s, f) => status.Text = $"{s}  ({F0(f * 100)}%)" };
		AddChild(bench);
		status.Text = $"World loaded in {F0(world.LoadMs + world.BuildMs)} ms. {world.PlaceNames.Count} places.";
		var shot = args.FirstOrDefault(a => a.StartsWith("--shot="));
		if (shot != null) { await Shot(shot.Substring(7)); return; }
		if (args.Contains("--selftest")) { await SelfTest(); return; }
		updater.Check(quiet: true);
	}

	static string F0(double x) => x.ToString("0", System.Globalization.CultureInfo.InvariantCulture);

	void BuildUi()
	{
		var panel = new PanelContainer();
		panel.SetAnchorsPreset(LayoutPreset.TopWide);
		var sb = new StyleBoxFlat { BgColor = new Color(0.07f, 0.09f, 0.08f, 0.88f), ContentMarginLeft = 14 * S, ContentMarginRight = 14 * S, ContentMarginTop = 40 * S, ContentMarginBottom = 10 * S };
		panel.AddThemeStyleboxOverride("panel", sb);
		AddChild(panel);
		var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", (int)(8 * S)); panel.AddChild(box);
		title = Lbl($"Trein Bench · build {Build.Number}", 20); box.AddChild(title);
		status = Lbl("", 13); box.AddChild(status);
		var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", (int)(6 * S)); row.AddThemeConstantOverride("v_separation", (int)(6 * S)); buttons = row; box.AddChild(row);
		row.AddChild(Btn("Quick check (2–3 min)", () => Run(false), true));
		row.AddChild(Btn("Full check (6–8 min)", () => Run(true)));
		lookBtn = Btn("Look: web", () => { world.SetLook(!world.GodotLook); lookBtn.Text = world.GodotLook ? "Look: Godot lighting" : "Look: web"; });
		row.AddChild(lookBtn);
		row.AddChild(Btn("Next place", () => { world.ShowPlace((world.Place + 1) % world.PlaceNames.Count); status.Text = world.PlaceNames[world.Place]; }));
		row.AddChild(Btn("Copy results", () => { DisplayServer.ClipboardSet(bench?.Report ?? ""); status.Text = string.IsNullOrEmpty(bench?.Report) ? "Run a check first." : "Copied: paste it in the chat."; }));
		row.AddChild(Btn("Copy raw data", () => { DisplayServer.ClipboardSet(bench?.Json ?? ""); status.Text = "Raw data copied."; }));
		row.AddChild(Btn("Check for update", () => updater.Check()));
		stopBtn = Btn("Stop", () => { if (bench != null) bench.Stop = true; }); stopBtn.Visible = false; box.AddChild(stopBtn);
		result = new RichTextLabel { FitContent = false, ScrollActive = true, SelectionEnabled = true, CustomMinimumSize = new Vector2(0, 0) };
		result.AddThemeFontSizeOverride("normal_font_size", (int)(10 * S));
		result.Visible = false; box.AddChild(result);
		updater = new Updater(this, m => status.Text = m);
	}

	Label Lbl(string t, float size) { var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontSizeOverride("font_size", (int)(size * S)); return l; }
	Button Btn(string t, Action a, bool main = false)
	{
		var b = new Button { Text = t, CustomMinimumSize = new Vector2(0, 44 * S) }; b.AddThemeFontSizeOverride("font_size", (int)(14 * S));
		b.Pressed += a; return b;
	}

	async void Run(bool full)
	{
		if (bench == null) return;
		buttons.Visible = false; stopBtn.Visible = true; result.Visible = false;
		await bench.Run(full);
		buttons.Visible = true; stopBtn.Visible = false;
		result.Text = bench.Report; result.Visible = true; result.CustomMinimumSize = new Vector2(0, GetViewportRect().Size.Y * 0.6f);
		status.Text = "Done. Copy results and paste them in the chat.";
	}

	async System.Threading.Tasks.Task SelfTest()
	{
		bench.Short = true;
		try { await bench.Run(true); GD.Print(bench.Report); GD.Print("SELFTEST OK"); GetTree().Quit(0); }
		catch (Exception e) { GD.PrintErr("SELFTEST FAILED: " + e); GetTree().Quit(1); }
	}

	async System.Threading.Tasks.Task Shot(string spec)
	{
		var a = spec.Split(','); int p = int.Parse(a[0]);
		Visible = false; world.ShowPlace(p); if (a.Length > 2 && a[2] == "godot") world.SetLook(true);
		for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		GetViewport().GetTexture().GetImage().SavePng(a[1]); GD.Print("saved " + a[1]); GetTree().Quit(0);
	}
}
