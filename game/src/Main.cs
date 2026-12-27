using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// The game's root. Starts on the main menu (over a small generated island, the camera slowly circling it); New game and Load
// replace the scene (Next says what to start), so nothing of the previous world stays behind.
// Command line (after --): --selftest[=section,…] (checks, report to stdout, quit; used by the build; Main.Test.cs), --shot=<file.png>[,yaw,pitch,dist[,near]]
// (one picture, quit; yaw/pitch in radians; near = rock or a Veg kind number 0..4: look at the nearest one of those; t<f> = the
// laid track at fraction f of its length), --time=<hours>, --track (lay a demo line), --menu (with --shot: picture the main menu),
// --save=<slot> (with --shot: keep the game), --load=<slot> (start a saved game; with --shot: picture it).
public partial class Main : Node3D
{
	public CameraRig Cam;
	public Props Props;
	public Sky3D Sky;
	public Audio Audio;
	public GameWorld World;
	public GameClock Clock = new(); long moneyT;
	public bool InGame;
	public DevTools Dev;   // the Mac's developer tools (null in the APK)
	public string Preset = "";
	Ui ui; public Ui UiNode => ui; Pad pad;
	Updater updater;
	public BuildTool Builder;
	public float UiScale => ui.S;
	public void Toast(string s) => ui.Toast(s);
	public bool SheetOpen => ui.SheetOpen;

	public void OpenBuild() { if (World?.Net == null) return; ui.CloseSheet(); Builder.Open(); ui.ShowBuild(Builder); }
	public void CloseBuild() { Builder.Close(); ui.ShowBuild(null); }
	double autosaveT, fpsWorst, fpsSum; int fpsN; string lastSeason;
	readonly Queue<double> frameMs = new();

	/// what the next scene starts with (set before the scene is replaced)
	public class Boot { public WorldParams P; public string Preset; public string Slot; }
	public static Boot Next;
	static bool crashShown;
	ulong lastAway;

	public override async void _Ready()
	{
		System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;   // no full blocking collections while playing (a 1 GB heap paused ~1 s)
		// the texts are English: "11.3 %", also on a Dutch computer (money has its own format, Money.F); worker threads too
		System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
		Log.Start();
		Settings.Load();
		Jobs.Start();
		if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--pack-update=")) is { } pk) { var q = pk[14..].Split(','); var L = FilePack.Pack(q[0], q[1], q[2], int.Parse(q[3])); GD.Print($"packed {L.Files.Count} files, {L.Parts.Count} parts, {L.Parts.Sum(p => (long)p.N) / 1e6:0} MB in {L.Parts.Sum(p => (long)p.Z) / 1e6:0} MB"); SetProcess(false); SetPhysicsProcess(false); Quit(0); return; }   // (the build machine: <folder>,<to>,<name>,<build>)
		if (!InTest && Updater.Get(this).Begin()) { SetProcess(false); SetPhysicsProcess(false); Settings.Restart(GetTree()); return; }
		Log.Info($"Trein build {Build.Number}, {OS.GetName()} {OS.GetModelName()}, {System.Environment.ProcessorCount} cores, {Jobs.Workers} workers");
		Log.Info($"GPU {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}, {RenderingServer.GetVideoAdapterApiVersion()}), renderer {RenderingServer.GetCurrentRenderingMethod()}, " +
			$"screen {DisplayServer.ScreenGetSize()}, settings {Settings.Json()}");
		Sky = new Sky3D(); AddChild(Sky);
		Audio = new Audio(); AddChild(Audio); Audio.Init(this);   // music and the sound of the world (audio/)
		Cam = new CameraRig(); AddChild(Cam);
		Cam.Free = () => InGame && ui != null && !ui.SheetOpen && World?.AtHelm != true;
		Props = new Props(); AddChild(Props);
		Origin.Moved += OnOriginMoved;   // (static: removed again in _ExitTree, or a reloaded scene's old handler touches freed nodes)
		ui = new Ui(this); AddChild(ui); Audio.Tell = Toast;
		Builder = new BuildTool(this); AddChild(Builder);
		pad = new Pad(); AddChild(pad); pad.Init(this);   // gamepad play (Steam Deck)   // after the camera: it sees taps and strokes first
		Builder.Changed = () => ui.ShowBuild(Builder);
		if (DevTools.Enabled) { Dev = new DevTools(); AddChild(Dev); Dev.Init(this); }   // on the Mac: F1 bar, F2 mark a problem, F5/F9 quick save/load
		updater = Updater.Get(this); ui.Updates = updater; ui.UpdateRestart = () => { Autosave(); Log.Running(false); Settings.Restart(GetTree()); };
		var args = OS.GetCmdlineUserArgs();
		var qa = args.FirstOrDefault(a => a.StartsWith("--quality="));   // --quality=ultra: that preset for this run (not saved)
		if (qa != null) Settings.Preset(qa[10..]);
		foreach (var sa in args.Where(a => a.StartsWith("--set=")))   // --set=Name=value: one setting for this run (benchmarks of the lighting parts)
		{
			var kv = sa[6..].Split('=', 2); var pr = typeof(SettingsData).GetProperty(kv[0]); if (pr == null || kv.Length < 2) { Log.Warn("unknown setting " + sa); continue; }
			pr.SetValue(Settings.D, Convert.ChangeType(kv[1], pr.PropertyType, System.Globalization.CultureInfo.InvariantCulture)); Settings.SyncRenderer();
		}
		ApplySettings(); if (!InTest && Settings.D.FullScreen && !FullScreen) GetWindow().Mode = Window.ModeEnum.Fullscreen;
		bool test = args.Any(a => a == "--selftest" || a.StartsWith("--selftest=") || a.StartsWith("--shot="));
		var shot = args.FirstOrDefault(a => a.StartsWith("--shot="));
		if (test && args.Contains("--menu")) { MenuScene(); while (World.T == null) await Frames(1); await Frames(30); if (shot != null) await Shot(shot.Substring(7)); return; }
		var ld = args.FirstOrDefault(a => a.StartsWith("--load="));   // --load=<slot>: start that saved game (with --shot: picture it)
		var rp = args.FirstOrDefault(a => a.StartsWith("--report="));   // --report=reports/<folder>: reopen a dev report (its game, camera, a ring on the spot)
		if (rp != null)
		{
			string dir = rp[9..]; if (!dir.StartsWith("/")) dir = DevTools.RepoDir + "/" + dir;
			string js = FileAccess.GetFileAsString(dir + "/save.json"); var d = string.IsNullOrEmpty(js) ? null : Saves.FromJson(js);
			if (d == null) { GD.PrintErr("no save.json in " + dir); Quit(1); return; }
			await StartGame(d.World, d.Preset, d); Clock.Speed = 0;
			try
			{
				var m = System.Text.Json.JsonDocument.Parse(FileAccess.GetFileAsString(dir + "/mark.json")).RootElement;
				var c = m.GetProperty("camera").EnumerateArray().Select(e => e.GetSingle()).ToArray();
				Cam.Target = new Vector3(c[0], c[1], c[2]); Cam.Dist = c[3]; Cam.Yaw = c[4]; Cam.Pitch = c[5];
				if (m.GetProperty("point").ValueKind == System.Text.Json.JsonValueKind.Array) { var q = m.GetProperty("point").EnumerateArray().Select(e => e.GetSingle()).ToArray(); var mk = DevTools.Marker(new Vector3(q[0], q[1], q[2])); mk.Scale = Vector3.One * Math.Max(1, c[3] / 40); AddChild(mk); }   // big enough to see from the camera
				Log.Info("report reopened: " + m.GetProperty("note").GetString());
			}
			catch (Exception e) { Log.Warn("mark.json: " + e.Message); }
			if (shot != null) await Shot(shot.Substring(7));
			return;
		}
		if (ld != null && shot != null)
		{
			var d = Saves.Read(ld[7..]); if (d == null) { GD.PrintErr("no save " + ld[7..]); Quit(1); return; }
			await StartGame(d.World, d.Preset, d); Clock.Speed = 0; await Shot(shot.Substring(7)); return;
		}
		if (ld != null) Next = new Boot { Slot = ld[7..] };
		if (test)
		{
			var p = new WorldParams(); WorldParams.Presets[0].set(p); p.worldSize = 4096;   // smaller and quicker for the checks
			var pr = args.FirstOrDefault(a => a.StartsWith("--preset=")); if (pr != null) WorldParams.Presets.First(q => q.name.StartsWith(pr[9..], StringComparison.OrdinalIgnoreCase)).set(p);   // --preset=green: that kind of world, at its full size
			var sz = args.FirstOrDefault(a => a.StartsWith("--size=")); if (sz != null) p.worldSize = int.Parse(sz[7..]);   // --size=8192: a full-size world
			// the same world every run (the preset picks a random one, and some checks depend on the land): 39536 passes them all; --seed=N for another
			var sd = args.FirstOrDefault(a => a.StartsWith("--seed=")); p.seed = sd != null ? int.Parse(sd[7..]) : 39536;
			if (args.Contains("--land=shapes")) { LandShapes(p); Quit(0); return; }
			if (args.Contains("--land=regions")) { LandRegions(p); Quit(0); return; }
			if (args.Contains("--land=numbers")) { LandNumbers(p); Quit(0); return; }
			await StartGame(p, WorldParams.Presets[0].name, null);
			Clock.Speed = 0;   // pictures and checks: the clock stands still
			var wa = args.FirstOrDefault(a => a.StartsWith("--weather="));   // --weather=rain|storm|snow|mist…: that weather at once
			if (wa != null && World.Weather != null) { World.Weather.Mode = wa[10..]; World.Weather.SetNow(wa[10..]); }
			var ti = args.FirstOrDefault(a => a.StartsWith("--tide=")); if (ti != null) Coast.TideFixed = float.Parse(ti[7..], System.Globalization.CultureInfo.InvariantCulture); World.Coast?.SnapTide(); World.StepTide(0);   // --tide=-1|0|1: low, middle or high water
			var sa = args.FirstOrDefault(a => a.StartsWith("--season="));   // --season=autumn|winter…: that season at once (with snow lying in winter)
			if (sa != null && World.Weather != null) { Clock.Season = sa[9..]; int si = Array.IndexOf(GameClock.SeasonNames, Clock.Season); for (int i = 0; i < 4; i++) World.Weather.SeasonW[i] = i == si ? 1 : 0; if (Clock.Season == "winter") { World.Weather.SnowCover = 0.85f; World.Weather.Ice = 1; } }
			var tod = args.FirstOrDefault(a => a.StartsWith("--time="));
			Clock.TimeOfDay = tod != null ? float.Parse(tod.Substring(7), System.Globalization.CultureInfo.InvariantCulture) : 15.5f;
			if (shot != null) { await Shot(shot.Substring(7)); return; }
			await SelfTest(); return;
		}
		var b = Next; Next = null;
		// the last run stopped without closing: say so and offer its log before anything 3D is drawn
		if (b == null && Log.PreviousRunCrashed && !crashShown)
		{
			crashShown = true; Log.Warn("the previous run did not close normally");
			var go = new System.Threading.Tasks.TaskCompletionSource(); ui.ShowCrashNotice(() => go.TrySetResult()); await go.Task;
		}
		if (b?.Slot != null)
		{
			var d = Saves.Read(b.Slot);
			if (d != null) { await StartGame(d.World, d.Preset, d); return; }
			Log.Warn($"could not read save {b.Slot}");
		}
		else if (b?.P != null) { await StartGame(b.P, b.Preset, null); Guide = !Settings.D.GuideSeen; World.Goals.Switch(true); return; }
		MenuScene();
		if (!updateLooked) { updateLooked = true; updater.Check(quiet: true); if (OS.GetCmdlineUserArgs().Contains("--update-now")) UpdateNow(); }
		// --newgame[=<preset index>]: press New game as soon as the menu world is up (dev: the menu → game reload path, unattended)
		var ngArg = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--newgame"));
		if (ngArg != null && !newGameDone)
		{
			newGameDone = true; while (World?.T == null) await Frames(5); await Frames(30);
			int pi = ngArg.Contains('=') ? int.Parse(ngArg[(ngArg.IndexOf('=') + 1)..]) : 0; var np = new WorldParams(); WorldParams.Presets[pi].set(np);
			NewGame(np, WorldParams.Presets[pi].name);
		}
	}
	static bool newGameDone;

	// ---- scenes

	/// the main menu over a small island
	void MenuScene()
	{
		Log.Info("main menu: making the island"); InGame = false; ui.ShowHud(false); ui.ShowMainMenu();
		var p = new WorldParams(); WorldParams.Presets[4].set(p); p.worldSize = 2048; p.seed = 7; p.landShare = 0.45f;
		Clock.TimeOfDay = 16.5f; Clock.Speed = 0;
		World = new GameWorld(this) { UseCache = false, WithVillages = false }; AddChild(World); World.Position = -Origin.Shift;
		World.Loaded += () =>
		{
			// look at the biggest island from above its shore
			var T = World.T; var isl = T.Islands?.OrderByDescending(q => q.R).FirstOrDefault();
			float x = isl != null ? (float)isl.x : T.W / 2, z = isl != null ? (float)isl.z : T.W / 2;
			Cam.Target = new Vector3(x, Math.Max(T.Surface(x, z) * 0.5f, T.Sea ?? 0), z); Cam.Dist = T.W * 0.42f; Cam.Pitch = 0.5f; Cam.Yaw = 0.8f;
			ApplySettings(); Log.Info("menu world shown"); Heartbeat();
		};
		World.Generate(p, null);
	}

	public static bool NewLand => !OS.GetCmdlineUserArgs().Contains("--oldland");
	async System.Threading.Tasks.Task StartGame(WorldParams p, string preset, SaveData save)
	{
		Origin.Move(Vector3.Zero);   // a new world starts unshifted
		if (save == null) p.shoreGen = OS.GetCmdlineUserArgs().Contains("--oldshore") ? null : 1;   // a new game gets sloping beaches; a saved one keeps its land (--oldshore: as before, to compare)
		if (save == null) p.deepGen = OS.GetCmdlineUserArgs().Contains("--olddeep") ? null : 1;   // and a deep sea
		if (save == null) p.landGen = NewLand ? 1 : null;   // big worlds (cells over 8 m: 32 km and more) made in regions; a saved one keeps its land (--oldland: as before, to compare)
		InGame = true; Preset = preset ?? ""; TrackLimits(save); ui.CloseSheet(); ui.ShowHud(false);
		World = new GameWorld(this); AddChild(World); World.Position = -Origin.Shift;
		var loaded = new System.Threading.Tasks.TaskCompletionSource();
		World.Loaded += () => loaded.TrySetResult();
		ui.TipsFor(p, save); World.Generate(p, (f, l) => CallDeferred(nameof(Progress), f, l));
		await loaded.Task;
		ui.Loading(1, null);
		if (save != null) ApplySave(save); else { StartView(); Clock = new GameClock(); }
		World.Coast?.SnapTide(); World.StepTide(0);   // the tide of that hour
		World.Settle(Cam.Target);   // the villages and plants round where the game starts (big worlds)
		Clock.Tick += dt => { using (Prof.S("TrainsStep")) World.Trains?.Step(dt); };
		Clock.Tick += dt => { using (Prof.S("VillagesStep")) World.Villages?.Step(dt); };
		Clock.Tick += dt => { using (Prof.S("PeopleStep")) World.Crossings?.Step((float)dt); World.People?.Step((float)dt); };
		Clock.Tick += dt => { using (Prof.S("WeatherStep")) World.Weather?.Step((float)dt); World.Dive?.Tick((float)dt); };
		Clock.Tick += dt => { using (Prof.S("Ledger")) LedgerTick(dt); };
		Clock.Tick += dt => { using (Prof.S("Alerts")) World.Alerts.Step((float)dt); if (!Guide) World.Goals.Step((float)dt); };
		Clock.Tick += dt => { using (Prof.S("FarmsStep")) World.Farms?.Step((float)dt); World.Museum?.Step(dt, Clock.TimeSpeed); };
		Clock.Tick += dt => { using (Prof.S("WildStep")) World.Wild?.Step((float)dt, Cam.World); };
		Clock.Tick += _ => { if ((moneyT += 1) % 10 == 0) World.Money.Check(World.Net, World.Trains); };
		Clock.NewDay += () => { World.Money.NewDay(4); World.Trains.NewDay(); };
		World.Trains.MinuteOfDay = () => Clock.TimeOfDay * 60; World.Trains.TimeSpeed = () => Clock.TimeSpeed;
		if (save == null) World.Money.Baseline(World.Net, World.Trains); if (save == null && World.Weather is { } wx0) { wx0.Mode = "moving"; wx0.T = wx0.Map.Begin(Cam.Target.X, Cam.Target.Z, wx0.SeasonW); }   // (an older save keeps the weather it had)
		ApplySettings(); ui.ShowHud(true);
		Log.Info($"game shown: {p.worldSize / 1024} km, seed {p.seed}" + (save != null ? $", from save day {save.Day + 1}" : "")); Heartbeat();
	}

	/// the first steps card (Ui.Help.cs): on in a new game until done or put away
	public bool Guide;

	void Progress(float f, string label) => ui.Loading(f, label);

	/// replaces the scene: a new game, a saved game (slot) or the main menu (null)
	void Go(Boot b) { Jobs.Epoch++; Next = b; GetTree().ReloadCurrentScene(); }
	public void NewGame(WorldParams p, string preset) => Go(new Boot { P = p, Preset = preset });
	public void LoadGame(string slot) { if (InGame) Autosave(); Go(new Boot { Slot = slot }); }
	public void ToMenu() { Autosave(); Go(null); }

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

	public void ApplySettings() { Settings.Apply(GetViewport(), Sky, Props, World?.Clouds); Speed.Apply(GetTree()); if (!InTest) ApplyScreen(); Trains.WearOn = Settings.D.TrackWear; Trains.EngineWear = Settings.D.EngineWear; Plane.RoughOn = Trains.MistOn = Settings.D.RoughWeather; Trains.DepotAuto = Settings.D.DepotAuto; Trains.DerailOn = Settings.D.Derail; Trains.DerailAccel = Math.Clamp(Settings.D.DerailAccel, 1, 8); RailSettings.FollowProfile = !Settings.D.EvenTrack; }

	// ---- saving

	public SaveData Capture()
	{
		var N = World.Net;
		return new SaveData
		{
			World = World.P, Preset = Preset, SimTime = Clock.SimTime, Day = Clock.Day, TimeOfDay = Clock.TimeOfDay, TimeSpeed = Clock.TimeSpeed,
			Season = Clock.Season, Speed = Clock.Speed, Guide = Guide, Camera = new[] { Cam.Target.X, Cam.Target.Y, Cam.Target.Z, Cam.Dist, Cam.Yaw, Cam.Pitch },
			Nodes = N.Nodes.ToList(), Segs = N.Segs.Where(s => !s.Pend).ToList(), Stations = N.Stations.ToList(), Depots = N.Depots.ToList(), Signals = N.Signals.ToList(), NextId = N.NextId, MinRadius = RailSettings.MinRadius, MaxGrade = RailSettings.MaxGrade,
			Muted = World.Alerts.Save(), Goals = World.Goals.Save(), Trains = World.Trains?.Save(), Stops = World.Trains?.SaveStops(), Money = World.Money.Save(), Villages = World.Villages?.Save(), Weather = World.Weather?.Save(), Airstrips = World.Air?.Save(), Ledger = World.Ledger.Save(), Farms = World.Farms?.Save(), Owned = World.Store.Owned.ToList(), Fishing = World.Fishing?.Save(), Sub = World.Sub?.Save(), Dive = World.Dive?.Save(), Museum = World.Museum?.Save(), Monsters = World.Monsters?.Save(), Charts = World.Charts?.Save(), Contracts = World.Contracts?.Save(),
		};
	}

	/// the limits for new track: a new game gets the realistic ones, a save its own (older saves: the web game's)
	static void TrackLimits(SaveData d)
	{
		if (d == null) RailSettings.SetLimits(RailSettings.NewRadius, RailSettings.NewGrade);
		else RailSettings.SetLimits(d.MinRadius ?? RailSettings.OldRadius, d.MaxGrade ?? RailSettings.OldGrade);
	}

	void ApplySave(SaveData d)
	{
		Guide = d.Guide;
		Clock = new GameClock { SimTime = d.SimTime, Day = d.Day, TimeOfDay = d.TimeOfDay, TimeSpeed = d.TimeSpeed, Season = d.Season ?? "summer", Speed = Math.Clamp(d.Speed, 0, 8) };
		if (d.Camera?.Length >= 6) { Cam.Target = new Vector3(d.Camera[0], d.Camera[1], d.Camera[2]); Cam.Dist = d.Camera[3]; Cam.Yaw = d.Camera[4]; Cam.Pitch = d.Camera[5]; }
		else StartView();
		var N = World.Net; N.Nodes = d.Nodes ?? new(); N.Segs = d.Segs ?? new(); N.Stations = d.Stations ?? new(); N.Depots = d.Depots ?? new(); N.Signals = d.Signals ?? new(); N.NextId = Math.Max(d.NextId, 1);
		if (N.Segs.Count > 0) N.RaiseChanged();
		World.Trains?.Load(d.Trains); World.Trains?.LoadStops(d.Stops); World.Alerts.Load(d.Muted); World.Money.Load(d.Money); foreach (var q in (d.Fishing?.Holds ?? new()).Select(o => (o.X, o.Z)).Concat((d.Fishing?.Markets ?? new()).Select(o => (o.X, o.Z)))) World.Villages?.SiteNow(q.X, q.Z, 1100); World.Coast?.WrecksNow((d.Fishing?.Wrecks ?? new()).Where(o => o?.Length == 2).Select(o => (o[0], o[1])).Concat((d.Dive?.Sites ?? new()).Where(o => o != null).Select(o => (o.X, o.Z)))); World.Dive?.BedNow((d.Dive?.Sites ?? new()).Where(o => o != null).Select(o => (o.X, o.Z))); World.Villages?.Load(d.Villages); World.Weather?.Load(d.Weather); World.Air?.Load(d.Airstrips); World.Ledger.Load(d.Ledger); World.Farms?.Load(d.Farms); World.Store.Load(d.Owned); World.Sub?.Load(d.Sub); World.Dive?.Load(d.Dive); World.Museum?.Load(d.Museum); World.Monsters?.Load(d.Monsters); World.Charts?.Load(d.Charts); World.Contracts?.Load(d.Contracts); World.Fishing?.Load(d.Fishing); World.Goals.Load(d.Goals); World.Money.Baseline(N, World.Trains);
		Log.Info($"loaded: day {d.Day + 1}, {N.Segs.Count} track pieces");
	}

	/// saves to a slot (null: a new slot); returns false when it could not
	public bool SaveGame(string slot)
	{
		if (!InGame || World?.T == null) return false;
		var d = Capture(); slot ??= Saves.NewSlot();
		d.Name = slot == Saves.Auto ? "Autosave" : $"{(Preset == "" ? "Game" : Preset)}";
		bool ok = Saves.Write(slot, d);
		if (!ok) ui.Toast("Could not save the game: see the log (Report a problem)");
		return ok;
	}

	public void Autosave() { if (InGame && World?.T != null) SaveGame(Saves.Auto); autosaveT = 0; }

	public override void _Notification(int what)
	{
		// the app goes to the background or closes: keep the game
		if (what == NotificationApplicationPaused || what == NotificationWMCloseRequest || what == NotificationApplicationFocusOut)
		{
			// Android sends both "paused" and "focus out": note it once
			if (Time.GetTicksMsec() - lastAway > 1000) Log.Info(what == NotificationWMCloseRequest ? "closing" : "to the background");
			lastAway = Time.GetTicksMsec(); Autosave(); Log.Running(false); if (what == NotificationWMCloseRequest) { WebModels.Leave(); Jobs.Leave(); updater?.AtQuit(); } if (what == NotificationApplicationFocusOut) Away(true);
		}
		else if (what == NotificationApplicationResumed || what == NotificationApplicationFocusIn) { Log.Running(true); Away(false); }
		else if (what == NotificationWMGoBackRequest) { if (ui == null || !ui.Back()) { Log.Info("back: leaving the game"); Autosave(); Quit(0); } }
		else if (what == NotificationOsMemoryWarning) Log.Warn("the system says memory is low: " + MemLine());
	}

	static bool InTest => OS.GetCmdlineUserArgs().Any(q => q.StartsWith("--selftest") || q.StartsWith("--shot=") || q.StartsWith("--play="));
	/// the frame limit (also while the window is behind another), V-sync and the automatic resolution's start; the window's own shape is changed by FullScreen alone
	public void ApplyScreen()
	{
		int cap = Settings.D.FpsCap; if (fpsBefore >= 0) { fpsBefore = cap; Engine.MaxFps = cap > 0 ? Math.Min(cap, AwayFps) : AwayFps; } else Engine.MaxFps = cap;
		var v = Settings.D.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled; if (DisplayServer.WindowGetVsyncMode() != v) DisplayServer.WindowSetVsyncMode(v);
	}
	/// the whole screen or a window. Asked of the window itself: on the Mac its green button does the same
	public bool FullScreen { get => GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen; set { Settings.D.FullScreen = value; Settings.Save(); if (value != FullScreen) GetWindow().Mode = value ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed; } }
	/// the automatic resolution, once a picture (not in the background and not in tests)
	void StepAutoRes(double delta)
	{
		if (InTest || fpsBefore >= 0 || GetViewport().Disable3D || (Settings.D.AutoRes <= 0 && Settings.Auto.K == 1)) return; float hz = Settings.D.VSync ? DisplayServer.ScreenGetRefreshRate() : 0, cap = Settings.D.FpsCap; if (hz > 0) cap = cap > 0 ? Math.Min(cap, hz) : hz;
		if (Settings.Auto.Step((float)delta, Settings.D.AutoRes, cap)) { Settings.Resize(GetViewport()); Log.Info($"automatic resolution: × {Settings.Auto.K:0.00}"); }
	}

	/// the window is not in front: 20 pictures a second are enough (the plane and the rescue take steps of at most 1/20 s, so the game keeps its pace); never in tests and measurements
	public const int AwayFps = 20; int fpsBefore = -1;
	public void Away(bool on, bool test = false)
	{
		if (!test && InTest) return;
		if (on && fpsBefore < 0) { fpsBefore = Engine.MaxFps; Engine.MaxFps = fpsBefore > 0 ? Math.Min(fpsBefore, AwayFps) : AwayFps; }
		else if (!on && fpsBefore >= 0) { Engine.MaxFps = fpsBefore; fpsBefore = -1; }
	}

	void OnOriginMoved()
	{
		if (!IsInstanceValid(this) || !IsInstanceValid(Props)) return;
		Props.Position = -Origin.Shift; if (World != null && IsInstanceValid(World)) World.Position = -Origin.Shift; if (Builder != null && IsInstanceValid(Builder)) Builder.Ghosts(-Origin.Shift);
		Log.Info($"origin moved to {Origin.Shift.X:0},{Origin.Shift.Z:0}");
	}
	public override void _ExitTree() { Origin.Moved -= OnOriginMoved; }

	void Quit(int code) { Log.Running(false); WebModels.Leave(); if (!Jobs.Leave()) Log.Info("a job was still busy when the game closed"); SeaChart.Forget(); updater?.AtQuit(); GetTree().Quit(code); }
	static bool updateLooked;
	/// --update-now: update and restart by itself (tools/update-test.sh)
	async void UpdateNow() { while (updater.State is Updater.At.Looking or Updater.At.Idle) await Frames(1); GD.Print($"update: {updater.Says}"); if (updater.State == Updater.At.Available) { updater.Load(); while (updater.State == Updater.At.Loading) await Frames(1); GD.Print($"update: {updater.Says}"); } if (updater.State == Updater.At.Ready) ui.UpdateRestart(); }

	string MemLine() => $"static {OS.GetStaticMemoryUsage() >> 20} MB, video {(long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) >> 20} MB, " +
		$"textures {(long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) >> 20} MB, buffers {(long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) >> 20} MB, C# {GC.GetTotalMemory(false) >> 20} MB";

	// after a world appears: every one of the first frames, then once a second for a while, so a crash leaves a trail
	int beatFrames = -1; double beatT, beatNext;
	public void Heartbeat() { beatFrames = 0; beatT = 0; beatNext = 0; }
	void Beat(double delta)
	{
		if (beatFrames < 0) return;
		beatFrames++; beatT += delta;
		if (beatFrames <= 6 || beatT >= beatNext)
		{
			if (beatFrames > 6) beatNext = beatT + 1;
			Log.Info($"frame {beatFrames} ({beatT:0.0} s): {delta * 1000:0} ms, {(long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws, " +
				$"{Tris()}, {MemLine()}, {Props.Count} props, {GetTree().GetNodeCount()} nodes");
		}
		if (beatFrames == 8) Log.Info("props drawn (triangles; F = far blocks): " + Props.Breakdown());
		if (beatT > 20) { beatFrames = -1; Log.Info("running steadily"); }
	}

	// ---- every frame

	static float DistSeg(Vector2 p, Vector4 s) { var a = new Vector2(s.X, s.Y); var ab = new Vector2(s.Z, s.W) - a; float L2 = ab.LengthSquared(); float u = L2 > 0 ? Math.Clamp((p - a).Dot(ab) / L2, 0, 1) : 0; return p.DistanceTo(a + ab * u); }

	// the books: a game step; the km the trains and the plane ran; levels (how full each train is) sampled with the rest
	readonly Dictionary<int, float> lastDist = new(); Vector3? lastPlane;
	void LedgerTick(double dt)
	{
		var W = World; if (W?.Ledger == null) return; var L = W.Ledger; L.DaysPerYear = 4;   // as Money.NewDay(4): a year of four days
		if (W.Trains != null) foreach (var tr in W.Trains.List) { float d = tr.Dist; if (lastDist.TryGetValue(tr.Id, out var d0)) L.Add("train:" + tr.Id, tr.Name, "train", "km", Math.Abs(d - d0) / 1000); lastDist[tr.Id] = d; }
		var pl = W.Plane; if (pl != null && pl.On) { if (lastPlane is Vector3 p0) L.Add("plane:" + pl.K.Kind, pl.K.Name, "plane", "km", p0.DistanceTo(pl.P) / 1000); lastPlane = pl.P; } else lastPlane = null;
		L.Tick(dt, Clock.Day + Clock.TimeOfDay / 24);
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Main");
		using (Prof.S("Jobs")) Jobs.Pump();
		using (Prof.S("Air")) if (InGame && Clock.Speed > 0) { World?.Sub?.Step((float)Math.Min(delta, 0.05)); World?.Dive?.Step((float)Math.Min(delta, 0.05)); World?.Monsters?.Step((float)Math.Min(delta, 0.05)); World?.Charts?.Step((float)Math.Min(delta, 0.05)); World?.Plane?.Update((float)Math.Min(delta, 0.05)); World?.Air?.Step(World.Plane, (float)Math.Min(delta, 0.05)); World?.Rescue?.Step((float)Math.Min(delta, 0.05)); World?.Fires?.Step((float)delta); }   // flying: real time, held while paused
		using (Prof.S("Sea")) if (InGame) { World?.StepTide(Clock.Speed > 0 ? (float)Math.Min(delta, 0.1) : 0); World?.Coast?.Step((float)Math.Min(delta, 0.1)); World?.Fishing?.Step((float)delta * Clock.Speed, Cam.World); }   // sea life in real time; the boats at game speed (held when paused)
		if (InGame && World?.T != null)
		{
			using (Prof.S("Clock")) Clock.Advance(delta);
			if ((autosaveT += delta) > 180) Autosave();
		}
		else if (World?.T != null && !InGame) Cam.Yaw += (float)delta * 0.025f;   // the menu: slowly round the island
		Sky.TimeOfDay = Clock.ShownTime; Sky.Days = Clock.Day;
		if (Clock.Season != lastSeason) { lastSeason = Clock.Season; Sky.Season = Clock.SeasonWeights(); }
		using (Prof.S("Props")) Props.Update(Cam.World, delta);
		Beat(delta); Tidy.Step(); StepAutoRes(delta);
		// frame times for the performance line
		double ms = delta * 1000; frameMs.Enqueue(ms); fpsSum += ms; if (frameMs.Count > 120) fpsSum -= frameMs.Dequeue();
	}

	string Tris() { var vp = GetViewport().GetViewportRid(); return $"{(long)RenderingServer.ViewportGetRenderInfo(vp, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1000}k tris + " +
		$"{(long)RenderingServer.ViewportGetRenderInfo(vp, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1000}k in shadows"; }

	public string PerfLine()
	{
		double avg = frameMs.Count > 0 ? fpsSum / frameMs.Count : 0, worst = frameMs.Count > 0 ? frameMs.Max() : 0;
		long draws = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
		// triangles drawn for the picture and for the shadow maps (the total counts every shadow cascade again)
		var vp = GetViewport().GetViewportRid();
		long prims = (long)RenderingServer.ViewportGetRenderInfo(vp, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
		long shad = (long)RenderingServer.ViewportGetRenderInfo(vp, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
		long vmem = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed);
		return $"{Engine.GetFramesPerSecond():0} fps{(Settings.Auto.K < 1 ? $" at {Settings.Auto.K * 100:0} % size" : "")} · {avg:0.0} ms (worst {worst:0.0}) · {draws} draws · {prims / 1000:0}k tris + {shad / 1000:0}k in shadows · video {vmem >> 20} MB · " +
			$"C# {GC.GetTotalMemory(false) >> 20} MB · {Props.Count} props · {Jobs.Pending} jobs · {Clock.TicksLastFrame} ticks";
	}

	/// the measurements as text to paste: device, settings, view and the numbers
	public string PerfReport()
	{
		var vp = GetViewport().GetVisibleRect().Size;
		return $"Trein build {Build.Number} on {OS.GetName()} {OS.GetModelName()} ({System.Environment.ProcessorCount} cores), screen {vp.X}×{vp.Y}, " +
			$"{RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetCurrentRenderingMethod()})\nSettings: {Settings.Json()}\n" +
			$"World: {World?.P?.worldSize / 1024:0} km, seed {World?.P?.seed}; camera at {Cam.Target.X:0}, {Cam.Target.Y:0}, {Cam.Target.Z:0}, distance {Cam.Dist:0} m\n{PerfLine()}";
	}

	/// the bug report: measurements, settings, the game (as a save) and the log, copied and kept as files with a screenshot
	public void Report()
	{
		string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss"), dir = "user://reports";
		DirAccess.MakeDirRecursiveAbsolute(dir);
		string save = InGame && World?.T != null ? Saves.ToJson(Capture()) : "(not in a game)";
		string text = $"{PerfReport()}\nClock: {Clock.Text}, speed {Clock.Speed}×\n\n--- log ---\n{Log.Text()}\n\n--- game ---\n{save}\n";
		using (var f = FileAccess.Open($"{dir}/report-{stamp}.txt", FileAccess.ModeFlags.Write)) f?.StoreString(text);
		GetViewport().GetTexture().GetImage().SavePng($"{dir}/report-{stamp}.png");
		DisplayServer.ClipboardSet(text);
		// on the phone, also into Downloads where it can be shared (may be refused by the system; then only the copy)
		string dl = OS.GetSystemDir(OS.SystemDir.Downloads); bool kept = false;
		if (!string.IsNullOrEmpty(dl)) try { using var f2 = FileAccess.Open($"{dl}/trein-report-{stamp}.txt", FileAccess.ModeFlags.Write); if (f2 != null) { f2.StoreString(text); kept = true; } } catch { }
		ui.Toast(kept ? $"Report copied, and saved in Downloads as trein-report-{stamp}.txt" : "Report copied: paste it into the chat");
		Log.Info($"report written: report-{stamp}");
	}

	// ---- checks

	/// the benchmark's camera paths: name, seconds, and where the camera is at 0..1 of it
	List<(string name, float secs, Action<float> at)> Flights(Vector3 c0)
	{
		var l = new List<(string, float, Action<float>)>(); float W = World.T.W;
		float G(float x, float z) => World.T.SampleH(Math.Clamp(x, 0, W), Math.Clamp(z, 0, W));
		l.Add(("zoom", 20, u => { float k = 0.5f - 0.5f * MathF.Cos(u * MathF.Tau * 2); Cam.Target = new Vector3(c0.X, G(c0.X, c0.Z), c0.Z); Cam.Dist = 15 * MathF.Pow(400, k); Cam.Pitch = 0.35f + 0.6f * k; Cam.Yaw = u * 3; }));
		// moving at speeds the game has, the same on every world size (it was 80 % of the world in 20 s: 5 km/s at 128 km)
		Vector3 Along(float metres, float a) { float x = Math.Clamp(c0.X + MathF.Cos(a) * metres, 50, W - 50), z = Math.Clamp(c0.Z + MathF.Sin(a) * metres, 50, W - 50); return new Vector3(x, G(x, z), z); }
		l.Add(("train", 20, u => { Cam.Target = Along(40 * 20 * u, 0.3f); Cam.Dist = 40; Cam.Pitch = 0.25f; Cam.Yaw = -0.3f + MathF.PI / 2; }));
		l.Add(("plane", 15, u => { Cam.Target = Along(80 * 15 * u, 2.2f); Cam.Dist = 300; Cam.Pitch = 0.35f; Cam.Yaw = -2.2f + MathF.PI / 2; }));
		l.Add(("drag", 15, u => { Cam.Target = Along(300 * 15 * u, 4.0f); Cam.Dist = 250; Cam.Pitch = 0.5f; Cam.Yaw = 0.6f; }));
		l.Add(("orbit", 10, u => { Cam.Target = new Vector3(c0.X, G(c0.X, c0.Z), c0.Z); Cam.Dist = 250; Cam.Pitch = 0.4f; Cam.Yaw = u * MathF.Tau; }));
		l.Add(("high", 10, u => { Cam.Target = Along(300 * 10 * u, 5.2f); Cam.Dist = 3000; Cam.Pitch = 0.9f; Cam.Yaw = 0.5f; }));
		return l;
	}

	/// the benchmark: real-time camera paths, frame times per phase (average fps, 1 % low, worst frame, frames over 20 and 33 ms)
	async System.Threading.Tasks.Task Bench(string csv)
	{
		System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; ui.Visible = false; Clock.Speed = 1;
		var c0 = Cam.Target; Cam.Follow = null; await Frames(60);
		var lines = new List<string> { "phase,t,ms,process_ms,pipelines,camx,camz,dist" }; var rep = new List<string>();
		async System.Threading.Tasks.Task Run(string name, float secs, Action<float> at)
		{
			var ms = new List<double>(); ulong t0 = Time.GetTicksUsec(), last = t0;
			while (true)
			{
				float t = (Time.GetTicksUsec() - t0) / 1e6f; if (t > secs) break; at(t / secs); await Frames(1);
				ulong now = Time.GetTicksUsec(); double d = (now - last) / 1000.0; last = now; ms.Add(d);
				var top = Prof.Take(); string tops = string.Join(" ", top.Take(3).Concat(top.Skip(3).Where(q => q.name.StartsWith("c:") || q.name.StartsWith("job:"))).Select(q => $"{q.name}:{q.ms:0.0}"));
				double pc = Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization);
				lines.Add($"{name},{t:0.000},{d:0.00},{Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0},{pc:0},{Cam.Target.X:0},{Cam.Target.Z:0},{Cam.Dist:0},{tops}");
			}
			var so = ms.OrderByDescending(q => q).ToList(); double avg = ms.Average(), p1 = so.Take(Math.Max(1, so.Count / 100)).Average();
			string r = $"bench {name}: {1000 / avg:0} fps avg, 1 % low {1000 / p1:0} fps, worst {so[0]:0.0} ms, >20 ms {ms.Count(q => q > 20)}, >33 ms {ms.Count(q => q > 33)} of {ms.Count} frames"; rep.Add(r); GD.Print(r);
		}
		foreach (var (name, secs, at) in Flights(c0)) await Run(name, secs, at);
		if (csv != null) System.IO.File.WriteAllLines(csv, lines.Concat(rep.Select(q => "# " + q)));
		Log.Info(string.Join(" | ", rep));
		int Cnt(Node n) { int c = 1; foreach (var ch in n.GetChildren()) c += Cnt(ch); return c; }
		{   // triangles per view: hide each in turn and see what the frame loses
			var parts = new List<string>(); double Tris() => Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
			await Frames(3); double all = Tris();
			foreach (var ch in World.GetChildren().OfType<Node3D>().Cast<Node3D>().Append(Props).Append(Sky))
			{
				bool v0 = ch.Visible; ch.Visible = false; await Frames(3); double t = Tris(); ch.Visible = v0; await Frames(1);
				if (all - t > 20000) parts.Add($"{ch.GetType().Name} {(all - t) / 1000:0}k");
			}
			Log.Info($"triangles {all / 1000:0}k: " + string.Join(", ", parts));
		}
		Log.Info("nodes by view: " + string.Join(", ", World.GetChildren().Select(ch => (ch.GetType().Name, Cnt(ch))).Where(q => q.Item2 > 50).OrderByDescending(q => q.Item2).Select(q => $"{q.Item1} {q.Item2}")) + $", props {Cnt(Props)}");
	}
	async System.Threading.Tasks.Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

	void ShowHudForShot() => ui.ShowHud(true);

	async System.Threading.Tasks.Task Shot(string spec)
	{
		var a = spec.Split(',');
		var args = OS.GetCmdlineUserArgs();
		if (!args.Contains("--menu")) ui.Visible = args.Contains("--ui");
		if (a.Length >= 4)   // a value that is not a number (e.g. "keep") leaves that one as it is
		{
			static float? F(string v) => float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : null;
			Cam.Yaw = F(a[1]) ?? Cam.Yaw; Cam.Pitch = F(a[2]) ?? Cam.Pitch; Cam.Dist = F(a[3]) ?? Cam.Dist;
		}
		if (args.Contains("--track"))
		{
			// a demo line from the view's centre along the hillside
			var c = Cam.Target; var isl = World.T.Islands?.OrderByDescending(q => q.H).FirstOrDefault();
			var top = isl != null ? new Vector2((float)isl.x, (float)isl.z) : new Vector2(World.T.W / 2, World.T.W / 2);
			var d = (top - new Vector2(c.X, c.Z)).Normalized();
			World.DemoLine(c.X, c.Z, c.X - d.Y * 700 + d.X * 150, c.Z + d.X * 700 + d.Y * 150);
		}
		if (a.Length >= 5 && a[4].StartsWith("t"))
		{
			float f = float.Parse(a[4][1..], System.Globalization.CultureInfo.InvariantCulture), want = f * World.Net.Segs.Sum(q => q.L);
			foreach (var sg in World.Net.Segs)
			{
				if (want > sg.L) { want -= sg.L; continue; }
				var p = TrackGeo.Point(sg, want); Cam.Target = new Vector3(p.x, TrackGeo.Y(sg, want), p.z); break;
			}
		}
		else if (a.Length >= 5)
		{
			var vt = World.Veg.Tile((int)MathF.Floor(Cam.Target.X / Vegetation.TS), (int)MathF.Floor(Cam.Target.Z / Vegetation.TS));   // the nearest plant of that kind in the tile under the view
			var list = a[4] == "rock" ? vt.Rocks : vt.Trees[int.Parse(a[4])];
			float best = float.MaxValue;
			for (int k = 0; k + 7 < list.Count; k += 8)
			{
				float d = new Vector2(list[k] - Cam.Target.X, list[k + 2] - Cam.Target.Z).LengthSquared();
				if (d < best) { best = d; Cam.Target = new Vector3(list[k], list[k + 1] + 1f, list[k + 2]); }
			}
		}
		var bs = args.FirstOrDefault(x => x.StartsWith("--build="));   // --build=pieces|draw|junction: the build tool in the picture
		if (bs != null) await BuildScenario(bs[8..]);
		var camArg = args.FirstOrDefault(x => x.StartsWith("--cam="));   // --cam=yaw,pitch,dist[,house]: the camera after the scenario (house: at the nearest house)
		if (camArg != null)
		{
			var q = camArg[6..].Split(','); var inv = System.Globalization.CultureInfo.InvariantCulture;
			if (q.Length > 3 && q[3] == "house" && World?.Villages != null) { var h = World.Villages.HousesNear(Cam.Target.X, Cam.Target.Z, 300).Where(o => !o.Gone && o.Done).OrderBy(o => new Vector2(o.X - Cam.Target.X, o.Z - Cam.Target.Z).Length()).FirstOrDefault(); if (h != null) Cam.Target = new Vector3(h.X, h.Y + 4, h.Z); }
			if (q.Length > 3 && q[3] == "plane" && World?.Plane != null) Cam.Target = World.Plane.P;
			Cam.Follow = null; Cam.Yaw = float.Parse(q[0], inv); Cam.Pitch = float.Parse(q[1], inv); Cam.Dist = float.Parse(q[2], inv); await Frames(30);
		}
		var sv = args.FirstOrDefault(x => x.StartsWith("--save="));   // keep this game as a save (for --load checks)
		if (sv != null) SaveGame(sv[7..]);
		if (args.Contains("--update-look")) { var fu = new Updater(); AddChild(fu); fu.Pretend(412, 2_300_000, 900_000); ui.Updates = fu; }   // the update sheet as it is while it fetches
		var sh = args.FirstOrDefault(x => x.StartsWith("--sheet="));   // a menu sheet in the picture
		if (sh != null) { ui.Visible = true; ui.Open(sh[8..] == "help" && args.FirstOrDefault(x => x.StartsWith("--tab=")) is { } ht ? "help:" + ht[6..] : sh[8..]); await Frames(6); }
		if (args.FirstOrDefault(x => x.StartsWith("--sheets=")) is { } shs)   // --sheets=<folder>,menu,settings:speed,…: a picture of each (one run; --pad: as with a controller)
		{
			var sq = shs[9..].Split(','); ui.Visible = true; ui.ShowHud(true); foreach (var n in sq.Skip(1)) { Pad.Active = args.Contains("--pad"); ui.Open(n); await Frames(8); GetViewport().GetTexture().GetImage().SavePng($"{sq[0]}/{n.Replace(':', '-')}.png"); } Quit(0); return;
		}
		var pl = args.FirstOrDefault(x => x.StartsWith("--play="));   // --play=rail[,sheet.png]: a scripted play-through with checks (Main.Play.cs)
		if (pl != null) { var pq = pl[7..].Split(','); if (pq[0] == "rail") await PlayRail(pq.Length > 1 ? pq[1] : null); if (pq[0] == "new") { GetWindow().Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; await Frames(3); var (fine, _) = await PlayNew(pq.Length > 1 && pq[1] == "pad"); if (!fine) playFails++; SaveSheet(args.FirstOrDefault(x => x.StartsWith("--sheet="))?[8..]); GD.Print(fine ? "PLAY OK" : "PLAY FAILED"); } Quit(playFails == 0 ? 0 : 1); return; }
		var bn = args.FirstOrDefault(x => x == "--bench" || x.StartsWith("--bench="));   // --bench[=<csv>]: frame times while the camera zooms and flies (vsync off)
		if (args.FirstOrDefault(x => x == "--stalls" || x.StartsWith("--stalls=")) is { } st0) { await Stalls(st0.Length > 9 ? st0[9..] : null); Quit(0); return; }   // the slowest frame of each system on the benchmark's flights
		if (args.FirstOrDefault(x => x.StartsWith("--bench-options=")) is { } bo) { await BenchOptions(bo[16..]); Quit(0); return; }   // what each choice of Settings → Speed saves (Main.Options.cs)
		if (args.FirstOrDefault(x => x.StartsWith("--views=")) is { } vw) { await Views(vw[8..]); Quit(0); return; }   // six fixed views to compare (Main.Views.cs)
		if (args.FirstOrDefault(x => x.StartsWith("--land=")) is { } la) { if (la[7..] == "plants") { await Frames(200); PlantsInFields(new Vector2(Cam.Target.X, Cam.Target.Z)); } else if (la[7..] is "play" or "again") await LandPlay(la[7..] == "again"); else await LandPictures(la[7..]); Quit(0); return; }   // the land of any world, in pictures and numbers (Main.Land.cs)
		if (args.Contains("--measure")) { await MeasureAll(); Quit(0); return; }   // what each system costs here (Main.Busy.cs)
		if (bn != null) { await Bench(bn.Length > 8 ? bn[8..] : null); Quit(0); return; }
		var mkArg = args.FirstOrDefault(x => x.StartsWith("--mark="));   // --mark=<note>: a dev report of the screen's middle after the scenario
		if (mkArg != null && Dev != null) { ui.Visible = false; await Frames(30); GD.Print("report: " + Dev.ScriptedMark(GetViewport().GetVisibleRect().Size / 2, mkArg[7..])); Quit(0); return; }
		var frArg = args.FirstOrDefault(x => x.StartsWith("--frames="));   // --frames=<dir>,<n>,<every>: n frames, one every <every> frames, the clock running (to see things move)
		if (frArg != null)
		{
			var q = frArg[9..].Split(','); string dir = q[0]; int n = int.Parse(q[1]), ev = q.Length > 2 ? int.Parse(q[2]) : 2; DirAccess.MakeDirRecursiveAbsolute(dir); ui.Visible = args.Contains("--ui"); Clock.Speed = 1;
			for (int i = 0; i < n; i++) { await Frames(ev); GetViewport().GetTexture().GetImage().SavePng($"{dir}/f{i:00}.png"); }
			Quit(0); return;
		}
		var fl = args.FirstOrDefault(x => x.StartsWith("--flicker="));   // flicker check: views round the subject, 3 frames each (tools/flicker.py)
		if (fl != null)
		{
			ui.Visible = false; Clock.Speed = 0; await Frames(2);
			string dir = fl[10..]; DirAccess.MakeDirRecursiveAbsolute(dir); var t0 = Cam.Target; float y0 = Cam.Yaw; int i = 0;
			foreach (float dist in new[] { 9f, 22f, 55f, 140f })
				for (int k = 0; k < 4; k++, i++)
				{
					Cam.Target = t0; Cam.Dist = dist; Cam.Pitch = k % 2 == 0 ? 0.28f : 0.62f; Cam.Yaw = y0 + k * 1.5708f + dist * 0.01f;
					await Frames(3); Props.Update(Cam.World, 1, true); await Frames(40);   // the rig eases its height to the ground: let it settle
					GetViewport().GetTexture().GetImage().SavePng($"{dir}/v{i:00}_a.png"); await Frames(1);
					GetViewport().GetTexture().GetImage().SavePng($"{dir}/v{i:00}_a2.png");
					Cam.Yaw += 0.0006f; Cam.Pitch += 0.0004f; await Frames(2);
					GetViewport().GetTexture().GetImage().SavePng($"{dir}/v{i:00}_b.png");
				}
			GD.Print($"flicker views: {i}"); Quit(0); return;
		}
		await Frames(4); Props.Update(Cam.World, 1, true); await Frames(sh != null ? 60 : 20);
		GetViewport().GetTexture().GetImage().SavePng(a[0]); GD.Print("saved " + a[0]); Quit(0);
	}
}
