using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// The game's root. Starts on the main menu (over a small generated island, the camera slowly circling it); New game and Load
// replace the scene (Next says what to start), so nothing of the previous world stays behind.
// Command line (after --): --selftest (checks, report to stdout, quit; used by the build), --shot=<file.png>[,yaw,pitch,dist[,near]]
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
		Log.Start();
		Settings.Load();
		Jobs.Start();
		Log.Info($"Trein build {Build.Number}, {OS.GetName()} {OS.GetModelName()}, {System.Environment.ProcessorCount} cores, {Jobs.Workers} workers");
		Log.Info($"GPU {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}, {RenderingServer.GetVideoAdapterApiVersion()}), renderer {RenderingServer.GetCurrentRenderingMethod()}, " +
			$"screen {DisplayServer.ScreenGetSize()}, settings {Settings.Json()}");
		Sky = new Sky3D(); AddChild(Sky);
		Audio = new Audio(); AddChild(Audio); Audio.Init(this);   // music and the sound of the world (audio/)
		Cam = new CameraRig(); AddChild(Cam);
		Cam.Free = () => InGame && ui != null && !ui.SheetOpen && World?.Plane?.On != true && World?.Fishing?.Drv == null;
		Props = new Props(); AddChild(Props);
		Origin.Moved += OnOriginMoved;   // (static: removed again in _ExitTree, or a reloaded scene's old handler touches freed nodes)
		ui = new Ui(this); AddChild(ui);
		Builder = new BuildTool(this); AddChild(Builder);
		pad = new Pad(); AddChild(pad); pad.Init(this);   // gamepad play (Steam Deck)   // after the camera: it sees taps and strokes first
		Builder.Changed = () => ui.ShowBuild(Builder);
		if (DevTools.Enabled) { Dev = new DevTools(); AddChild(Dev); Dev.Init(this); }   // on the Mac: F1 bar, F2 mark a problem, F5/F9 quick save/load
		updater = new Updater(this, ui.Toast);
		ui.UpdateButton = () => updater.Check();
		var args = OS.GetCmdlineUserArgs();
		var qa = args.FirstOrDefault(a => a.StartsWith("--quality="));   // --quality=ultra: that preset for this run (not saved)
		if (qa != null) Settings.Preset(qa[10..]);
		ApplySettings();
		bool test = args.Contains("--selftest") || args.Any(a => a.StartsWith("--shot="));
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
			var sz = args.FirstOrDefault(a => a.StartsWith("--size=")); if (sz != null) p.worldSize = int.Parse(sz[7..]);   // --size=8192: a full-size world
			var sd = args.FirstOrDefault(a => a.StartsWith("--seed=")); if (sd != null) p.seed = int.Parse(sd[7..]);   // --seed=N: the same world every run (the preset picks a random one)
			await StartGame(p, WorldParams.Presets[0].name, null);
			Clock.Speed = 0;   // pictures and checks: the clock stands still
			var wa = args.FirstOrDefault(a => a.StartsWith("--weather="));   // --weather=rain|storm|snow|mist…: that weather at once
			if (wa != null && World.Weather != null) { World.Weather.Mode = wa[10..]; World.Weather.SetNow(wa[10..]); }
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
		else if (b?.P != null) { await StartGame(b.P, b.Preset, null); return; }
		MenuScene();
		updater.Check(quiet: true);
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

	async System.Threading.Tasks.Task StartGame(WorldParams p, string preset, SaveData save)
	{
		Origin.Move(Vector3.Zero);   // a new world starts unshifted
		InGame = true; Preset = preset ?? ""; ui.CloseSheet(); ui.ShowHud(false);
		World = new GameWorld(this); AddChild(World); World.Position = -Origin.Shift;
		var loaded = new System.Threading.Tasks.TaskCompletionSource();
		World.Loaded += () => loaded.TrySetResult();
		World.Generate(p, (f, l) => CallDeferred(nameof(Progress), f, l));
		await loaded.Task;
		ui.Loading(1, null);
		if (save != null) ApplySave(save); else { StartView(); Clock = new GameClock(); }
		World.Settle(Cam.Target);   // the villages and plants round where the game starts (big worlds)
		Clock.Tick += dt => { using (Prof.S("TrainsStep")) World.Trains?.Step(dt); };
		Clock.Tick += dt => { using (Prof.S("VillagesStep")) World.Villages?.Step(dt); };
		Clock.Tick += dt => { using (Prof.S("PeopleStep")) World.People?.Step((float)dt); };
		Clock.Tick += dt => { using (Prof.S("WeatherStep")) World.Weather?.Step((float)dt); };
		Clock.Tick += dt => { using (Prof.S("Ledger")) LedgerTick(dt); };
		Clock.Tick += dt => { using (Prof.S("FarmsStep")) World.Farms?.Step((float)dt); };
		Clock.Tick += dt => { using (Prof.S("WildStep")) World.Wild?.Step((float)dt, Cam.World); };
		Clock.Tick += _ => { if ((moneyT += 1) % 10 == 0) World.Money.Check(World.Net, World.Trains); };
		Clock.NewDay += () => World.Money.NewDay(4);
		World.Trains.MinuteOfDay = () => Clock.TimeOfDay * 60; World.Trains.TimeSpeed = () => Clock.TimeSpeed;
		if (save == null) World.Money.Baseline(World.Net, World.Trains);
		ApplySettings(); ui.ShowHud(true);
		Log.Info($"game shown: {p.worldSize / 1024} km, seed {p.seed}" + (save != null ? $", from save day {save.Day + 1}" : "")); Heartbeat();
	}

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

	public void ApplySettings() { Settings.Apply(GetViewport(), Sky, Props, World?.Clouds); Trains.WearOn = Settings.D.TrackWear; }

	// ---- saving

	public SaveData Capture()
	{
		var N = World.Net;
		return new SaveData
		{
			World = World.P, Preset = Preset, SimTime = Clock.SimTime, Day = Clock.Day, TimeOfDay = Clock.TimeOfDay, TimeSpeed = Clock.TimeSpeed,
			Season = Clock.Season, Speed = Clock.Speed, Camera = new[] { Cam.Target.X, Cam.Target.Y, Cam.Target.Z, Cam.Dist, Cam.Yaw, Cam.Pitch },
			Nodes = N.Nodes.ToList(), Segs = N.Segs.Where(s => !s.Pend).ToList(), Stations = N.Stations.ToList(), Signals = N.Signals.ToList(), NextId = N.NextId,
			Trains = World.Trains?.Save(), Stops = World.Trains?.SaveStops(), Money = World.Money.Save(), Villages = World.Villages?.Save(), Weather = World.Weather?.Save(), Airstrips = World.Air?.Save(), Ledger = World.Ledger.Save(), Farms = World.Farms?.Save(), Owned = World.Store.Owned.ToList(),
		};
	}

	void ApplySave(SaveData d)
	{
		Clock = new GameClock { SimTime = d.SimTime, Day = d.Day, TimeOfDay = d.TimeOfDay, TimeSpeed = d.TimeSpeed, Season = d.Season ?? "summer", Speed = Math.Clamp(d.Speed, 0, 8) };
		if (d.Camera?.Length >= 6) { Cam.Target = new Vector3(d.Camera[0], d.Camera[1], d.Camera[2]); Cam.Dist = d.Camera[3]; Cam.Yaw = d.Camera[4]; Cam.Pitch = d.Camera[5]; }
		else StartView();
		var N = World.Net; N.Nodes = d.Nodes ?? new(); N.Segs = d.Segs ?? new(); N.Stations = d.Stations ?? new(); N.Signals = d.Signals ?? new(); N.NextId = Math.Max(d.NextId, 1);
		if (N.Segs.Count > 0) N.RaiseChanged();
		World.Trains?.Load(d.Trains); World.Trains?.LoadStops(d.Stops); World.Money.Load(d.Money); World.Villages?.Load(d.Villages); World.Weather?.Load(d.Weather); World.Air?.Load(d.Airstrips); World.Ledger.Load(d.Ledger); World.Farms?.Load(d.Farms); World.Store.Load(d.Owned); World.Money.Baseline(N, World.Trains);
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
			lastAway = Time.GetTicksMsec(); Autosave(); Log.Running(false);
		}
		else if (what == NotificationApplicationResumed || what == NotificationApplicationFocusIn) { Log.Running(true); }
		else if (what == NotificationWMGoBackRequest) { if (ui == null || !ui.Back()) { Log.Info("back: leaving the game"); Autosave(); Quit(0); } }
		else if (what == NotificationOsMemoryWarning) Log.Warn("the system says memory is low: " + MemLine());
	}

	void OnOriginMoved()
	{
		if (!IsInstanceValid(this) || !IsInstanceValid(Props)) return;
		Props.Position = -Origin.Shift; if (World != null && IsInstanceValid(World)) World.Position = -Origin.Shift; if (Builder != null && IsInstanceValid(Builder)) Builder.Ghosts(-Origin.Shift);
		Log.Info($"origin moved to {Origin.Shift.X:0},{Origin.Shift.Z:0}");
	}
	public override void _ExitTree() { Origin.Moved -= OnOriginMoved; }

	void Quit(int code) { Log.Running(false); GetTree().Quit(code); }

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
		using (Prof.S("Air")) if (InGame && Clock.Speed > 0) { World?.Plane?.Update((float)Math.Min(delta, 0.05)); World?.Air?.Step(World.Plane, (float)Math.Min(delta, 0.05)); World?.Rescue?.Step((float)Math.Min(delta, 0.05)); World?.Fires?.Step((float)delta); }   // flying: real time, held while paused
		using (Prof.S("Sea")) if (InGame) { World?.Coast?.Step((float)Math.Min(delta, 0.1)); World?.Fishing?.Step((float)delta * Clock.Speed, Cam.World); }   // sea life in real time; the boats at game speed (held when paused)
		if (InGame && World?.T != null)
		{
			using (Prof.S("Clock")) Clock.Advance(delta);
			if ((autosaveT += delta) > 180) Autosave();
		}
		else if (World?.T != null && !InGame) Cam.Yaw += (float)delta * 0.025f;   // the menu: slowly round the island
		Sky.TimeOfDay = Clock.ShownTime; Sky.Days = Clock.Day;
		if (Clock.Season != lastSeason) { lastSeason = Clock.Season; Sky.Season = Clock.SeasonWeights(); }
		using (Prof.S("Props")) Props.Update(Cam.World, delta);
		Beat(delta);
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
		return $"{Engine.GetFramesPerSecond():0} fps · {avg:0.0} ms (worst {worst:0.0}) · {draws} draws · {prims / 1000:0}k tris + {shad / 1000:0}k in shadows · video {vmem >> 20} MB · " +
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

	/// the benchmark: real-time camera paths, frame times per phase (average fps, 1 % low, worst frame, frames over 20 and 33 ms)
	async System.Threading.Tasks.Task Bench(string csv)
	{
		System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; ui.Visible = false; Clock.Speed = 1;
		float W = World.T.W; var c0 = Cam.Target; Cam.Follow = null; await Frames(60);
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
		float G(float x, float z) => World.T.SampleH(Math.Clamp(x, 0, W), Math.Clamp(z, 0, W));
		await Run("zoom", 20, u => { float k = 0.5f - 0.5f * MathF.Cos(u * MathF.Tau * 2); Cam.Target = new Vector3(c0.X, G(c0.X, c0.Z), c0.Z); Cam.Dist = 15 * MathF.Pow(400, k); Cam.Pitch = 0.35f + 0.6f * k; Cam.Yaw = u * 3; });
		// moving at speeds the game has, the same on every world size (it was 80 % of the world in 20 s: 5 km/s at 128 km)
		Vector3 Along(float metres, float a) { float x = Math.Clamp(c0.X + MathF.Cos(a) * metres, 50, W - 50), z = Math.Clamp(c0.Z + MathF.Sin(a) * metres, 50, W - 50); return new Vector3(x, G(x, z), z); }
		await Run("train", 20, u => { Cam.Target = Along(40 * 20 * u, 0.3f); Cam.Dist = 40; Cam.Pitch = 0.25f; Cam.Yaw = -0.3f + MathF.PI / 2; });
		await Run("plane", 15, u => { Cam.Target = Along(80 * 15 * u, 2.2f); Cam.Dist = 300; Cam.Pitch = 0.35f; Cam.Yaw = -2.2f + MathF.PI / 2; });
		await Run("drag", 15, u => { Cam.Target = Along(300 * 15 * u, 4.0f); Cam.Dist = 250; Cam.Pitch = 0.5f; Cam.Yaw = 0.6f; });
		await Run("orbit", 10, u => { Cam.Target = new Vector3(c0.X, G(c0.X, c0.Z), c0.Z); Cam.Dist = 250; Cam.Pitch = 0.4f; Cam.Yaw = u * MathF.Tau; });
		await Run("high", 10, u => { Cam.Target = Along(300 * 10 * u, 5.2f); Cam.Dist = 3000; Cam.Pitch = 0.9f; Cam.Yaw = 0.5f; });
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

			// the clock: fixed steps, speed, pause, the day turning over
			var ck = new GameClock { Speed = 4, TimeOfDay = 23.99f }; int ticks = 0, days = 0; ck.Tick += _ => ticks++; ck.NewDay += () => days++;
			for (int i = 0; i < 10; i++) ck.Advance(0.1);
			Check(ticks == 40 && days == 1 && ck.Day == 1, $"clock: 1 s at 4× = {ticks} ticks, {days} new day (day {ck.Day + 1}, {ck.Text})");
			ck.Speed = 0; ticks = 0; ck.Advance(1); Check(ticks == 0, "clock: paused, no ticks");
			ck.Speed = 1; ticks = 0; ck.Advance(5); Check(ticks == 2 || ticks == 3, $"clock: a 5 s stall counts as at most 0.25 s ({ticks} ticks)");

			// saving: lay a line, save it, read it back, compare
			var c0 = Cam.Target; var isl = T.Islands?.OrderByDescending(q => q.H).FirstOrDefault();
			var top = isl != null ? new Vector2((float)isl.x, (float)isl.z) : new Vector2(T.W / 2, T.W / 2); var dd = (top - new Vector2(c0.X, c0.Z)).Normalized();
			bool laid = World.DemoLine(c0.X, c0.Z, c0.X - dd.Y * 700 + dd.X * 150, c0.Z + dd.X * 700 + dd.Y * 150);
			Check(laid && World.Net.Segs.Count > 0, $"track: demo line laid, {World.Net.Segs.Count} pieces, {World.Net.Length():0} m");
			Clock.Day = 3; Clock.TimeOfDay = 7.25f;
			Check(SaveGame("selftest"), "save: written");
			var back = Saves.Read("selftest");
			Check(back != null && back.World.seed == World.P.seed && back.Day == 3 && Math.Abs(back.TimeOfDay - 7.25f) < 1e-4f, $"save: read back (seed {back?.World.seed}, day {back?.Day + 1})");
			float lenA = World.Net.Segs.Sum(s => s.L), lenB = back?.Segs.Sum(s => s.L) ?? -1;
			int spA = World.Net.Segs.Sum(s => s.Spans?.Count ?? 0), spB = back?.Segs.Sum(s => s.Spans?.Count ?? 0) ?? -1;
			Check(back != null && back.Segs.Count == World.Net.Segs.Count && Math.Abs(lenA - lenB) < 0.01f && spA == spB && back.Nodes.Count == World.Net.Nodes.Count,
				$"save: track the same ({back?.Segs.Count} pieces, {lenB:0.0} m, {spB} bridges/tunnels)");
			var p0 = back?.Segs.FirstOrDefault(); var p1 = World.Net.Segs.FirstOrDefault();
			Check(p0 != null && p0.X0 == p1.X0 && p0.K == p1.K && (p0.Prof?.Length ?? 0) == (p1.Prof?.Length ?? 0) && (p0.Spans?.FirstOrDefault()?.Type ?? ' ') == (p1.Spans?.FirstOrDefault()?.Type ?? ' '), "save: a piece's geometry, profile and spans survive");
			Check(Saves.List().Any(x => x.slot == "selftest"), "save: listed");
			Saves.Delete("selftest"); Check(!Saves.List().Any(x => x.slot == "selftest"), "save: deleted");

			// trains: one on the demo line drives itself to a station, waits, leaves, turns back at the end; a red signal holds a second one
			{
				var net = World.Net; var TR = World.Trains; var s0 = net.Segs.OrderByDescending(q => q.L).First();
				int nSt = net.Stations.Count, nSig = net.Signals.Count;
				var sta = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f, Len = 88 });
				var q0 = TrackGeo.Point(net.Segs[0], 2); var tr = TR.Add(new Vector3(q0.x, 0, q0.z), 3);
				Check(tr != null && Math.Abs(tr.Length - (15.2f + 8 + 45 + 5 * Trains.Couple)) < 0.01f && tr.Pose.Length == 5, $"trains: added ({tr?.Veh.Count} vehicles, {tr?.Length:0.0} m)");
				int at = -1, left = -1, rev = -1; float vmax = 0; var x0 = tr?.Pose[0].Origin ?? Vector3.Zero;
				for (int i = 0; i < 12000 && tr != null; i++)
				{
					TR.Step(0.1); vmax = Math.Max(vmax, tr.Kmh);
					if (at < 0 && tr.Status.StartsWith("At ")) at = i;
					if (at >= 0 && left < 0 && tr.LastStation == sta.Id) left = i;
					if (rev < 0 && tr.Rev < 0) { rev = i; break; }
				}
				Check(at > 0 && left > at && rev > left && vmax > 30 && vmax < 48, $"trains: runs (top {vmax:0} km/h), stops at {sta.Name} after {at / 10} s, leaves after {(left - at) / 10} s, turns back at the end after {rev / 10} s");
				bool ok = true; foreach (var p in tr?.Pose ?? Array.Empty<Transform3D>()) { var nr = net.NearestOnTrack(p.Origin.X, p.Origin.Z, 3); ok &= nr != null && MathF.Abs(TrackGeo.Y(nr.Value.seg, nr.Value.t) - p.Origin.Y) < 0.6f; }
				Check(ok, "trains: every vehicle stands on the rails");
				// a terminus: a platform 25 m from the end of the line is under the train when it stops at the buffers; it still stops there
				var fe = net.FreeEnds().First(); var fs = net.Linked(fe.Id).First();
				var term = net.PlaceStation(new Station { Seg = fs.Id, T = fs.A == fe.Id ? Math.Min(25, fs.L / 2) : Math.Max(fs.L - 25, fs.L / 2), Len = 66 });
				int served = -1; for (int i = 0; i < 20000 && tr != null; i++) { TR.Step(0.1); if (tr.LastStation == term.Id) { served = i; break; } }
				Check(served > 0, $"trains: a terminus platform by the buffers is served ({(served > 0 ? served / 10 + " s" : "never")})");
				net.Stations.Remove(term);
				// a signal between two trains: the one behind waits at it
				TR.Remove(tr); net.Stations.Remove(sta); net.RaiseChanged();
				var front = TR.Add(new Vector3(TrackGeo.Point(s0, s0.L * 0.75f).x, 0, TrackGeo.Point(s0, s0.L * 0.75f).z), 1); if (front != null) front.Auto = false;
				var sig = net.AddSignal(s0, s0.L * 0.75f - 60);
				var behind = TR.Add(new Vector3(q0.x, 0, q0.z), 1);
				float sigD = 1e9f;
				for (int i = 0; i < 4000 && behind != null; i++) TR.Step(0.1);
				var bq = behind?.Pose[0].Origin ?? Vector3.Zero; var sp = TrackGeo.Point(s0, sig.T); sigD = new Vector2(bq.X - sp.x, bq.Z - sp.z).Length();
				Check(behind != null && front != null && behind.Status.Contains("red") && behind.Kmh < 0.5f && TR.SignalRed(sig) && sigD < 30, $"trains: the second train waits at the red signal ({behind?.Status}, {sigD:0} m from it)");
				TR.Remove(front); for (int i = 0; i < 30; i++) TR.Step(0.1);
				Check(behind != null && !TR.SignalRed(sig) && behind.Kmh > 1, $"trains: the block clears, the signal turns green and the train goes ({behind?.Kmh:0} km/h)");
				// saved and read behind with the game
				var sv = TR.Save(); TR.Load(sv);
				Check(TR.List.Count == 1 && TR.List[0].Veh.Count == 3 && TR.List[0].Pose[0].Origin.DistanceTo(bq) < 200, $"trains: saved and loaded ({TR.List.Count} train)");
				TR.List.Clear(); net.Signals.Remove(sig); net.RaiseChanged();
				Check(net.Stations.Count == nSt && net.Signals.Count == nSig, "trains: test track restored");
			}

			// passengers, goods, orders, consist changes, track wear, money, saving them, and the train card
			{
				var net = World.Net; var TR = World.Trains; var M = World.Money; var s0 = net.Segs.OrderByDescending(q => q.L).First(); int nSt = net.Stations.Count;
				var A = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.25f, Len = 44 }); var B = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.8f, Len = 44 });
				var q0 = TrackGeo.Point(net.Segs[0], 2); var start = new Vector3(q0.x, 0, q0.z);
				foreach (var st in new[] { A, B }) { TR.Waiting[st.Id] = 40; TR.Stock[st.Id] = new() { ["produce"] = 40, ["mail"] = 0 }; }
				double cash0 = M.Cash, inc0 = M.IncToday + M.IncYesterday;
				var tr = TR.Add(start, 0, true, new List<Veh> { Veh.Coach(0), Veh.Wagon("produce") }); tr.Orders = new() { A.Id, B.Id };
				int boarded = 0; float loaded = 0; int calls = 0, lastSeen = 0;
				for (int i = 0; i < 30000 && tr != null; i++)
				{
					TR.Step(0.1); boarded = Math.Max(boarded, tr.OnBoard); loaded = Math.Max(loaded, tr.Veh[3].Load);
					if (tr.LastStation != lastSeen && tr.LastStation != 0) { lastSeen = tr.LastStation; calls++; }
					if (calls >= 2 && tr.Earned > 0) break;
				}
				Check(tr != null && boarded > 0 && loaded > 0 && tr.Earned > 0, $"trains: passengers board ({boarded}) and pay at the next station, goods load ({loaded:0} t) and are paid: € {Money.F(tr?.Earned ?? 0)} earned in {calls} calls");
				Check(M.IncToday + M.IncYesterday >= inc0 + (tr?.Earned ?? 0) - 1, $"money: the fares reach the cash (€ {Money.F(M.Cash - cash0)} since the train was bought)");
				// orders: only the far station; the near one is passed
				TR.Remove(tr);
				Station Far(Station a, Station b) { var pa = TrackGeo.Point(s0, a.T); var pb = TrackGeo.Point(s0, b.T); return new Vector2(pa.x - q0.x, pa.z - q0.z).Length() > new Vector2(pb.x - q0.x, pb.z - q0.z).Length() ? a : b; }
				var far = Far(A, B); var near = far == A ? B : A;
				var t2 = TR.Add(start, 1); t2.Orders = new() { far.Id }; bool stoppedNear = false; int reached = -1;
				for (int i = 0; i < 20000; i++) { TR.Step(0.1); if (t2.Status == "At " + near.Name) stoppedNear = true; if (t2.Status.StartsWith("At " + far.Name)) { reached = i; break; } }
				Check(reached > 0 && !stoppedNear, $"trains: with orders it runs past {near.Name} to {far.Name} ({(reached > 0 ? reached / 10 + " s" : "never")}{(stoppedNear ? ", but stopped on the way" : "")})");
				// a timetable: leaves on the next whole quarter hour
				t2.Interval = 15; t2.Arrived = false; t2.LastStation = 0; for (int i = 0; i < 3; i++) TR.Step(0.1);
				Check(t2.DepAt >= 0 && t2.DepAt % 15 == 0 && t2.Status.Contains("departs"), $"trains: a timetable gives the departure ({t2.Status})");
				t2.Interval = 0;
				// vehicles: add a coach and take it off again (standing)
				double exp0 = M.ExpToday; int nv = t2.Veh.Count; var err = TR.AddCar(t2, Veh.Coach(0));
				Check(err == null && t2.Veh.Count == nv + 1 && M.ExpToday - exp0 >= Money.CarCost - 1, $"trains: a coach added ({err ?? "ok"}, € {Money.F(M.ExpToday - exp0)} spent)");
				err = TR.RemoveCar(t2); Check(err == null && t2.Veh.Count == nv, $"trains: the coach taken off again ({err ?? "ok"})");
				// money: borrowing, repaying, interest, a new train paid
				double l0 = M.Loan; M.Borrow(); bool bor = M.Loan == l0 + Money.Step; double c1 = M.Cash; M.NewDay(4); double interest = c1 - M.Cash; M.Repay();
				Check(bor && Math.Abs(interest - M.Loan * 0 - (l0 + Money.Step) * 0.05 / 4) < 1 && M.Loan == l0, $"money: borrowed, interest € {Money.F(interest)} a day, repaid (loan € {Money.F(M.Loan)})");
				M.Baseline(net, TR); exp0 = M.ExpToday; var t3 = TR.Add(new Vector3(TrackGeo.Point(s0, s0.L * 0.55f).x, 0, TrackGeo.Point(s0, s0.L * 0.55f).z), 0); M.Check(net, TR);
				Check(t3 != null && Math.Abs(M.ExpToday - exp0 - Money.TrainPrice(2)) < 1, $"money: a new train is paid (€ {Money.F(M.ExpToday - exp0)})");
				if (t3 != null) TR.Sell(t3);
				// track wear: running wears the track, worn track slows trains, repairs cost money
				Trains.WearOn = true; foreach (var q in net.Segs) q.Wear = 0; t2.LastStation = far.Id; t2.Orders.Clear();
				for (int i = 0; i < 600; i++) TR.Step(0.1);
				float worn = net.Segs.Max(q => q.Wear); foreach (var q in net.Segs) q.Wear = 0.9f; TR.Step(0.1);
				Check(worn > 0 && t2.WearCap != null && MathF.Abs(t2.WearCap.Value * 3.6f - 40) < 0.5f, $"wear: running wears the track ({worn * 100:0.000} %), worn track caps the speed at {t2.WearCap * 3.6f:0} km/h");
				exp0 = M.ExpToday; float wc = TR.WornCost(); int fixedN = TR.RepairAll();
				Check(fixedN == net.Segs.Count && net.Segs.All(q => q.Wear == 0) && M.ExpToday - exp0 >= wc - 1, $"wear: {fixedN} pieces repaired for € {Money.F(wc)}");
				Trains.WearOn = Settings.D.TrackWear;
				// saving: orders, vehicles, loads, passengers
				t2.Auto = false; t2.V = 0; t2.Orders = new() { A.Id }; t2.Interval = 30; var addErr = TR.AddCar(t2, Veh.Wagon("mail")); t2.Auto = true; t2.Veh[^1].Load = 12; t2.Pax.Add(new Pax { From = A.Id, Dest = B.Id, N = 7 });
				var sv = Saves.FromJson(Saves.ToJson(new SaveData { Trains = TR.Save(), Stops = TR.SaveStops() }));
				TR.Load(sv.Trains); TR.LoadStops(sv.Stops); var t4 = TR.List.FirstOrDefault();
				Check(t4 != null && t4.Orders.SequenceEqual(new[] { A.Id }) && t4.Interval == 30 && t4.Veh[^1].Cargo == "mail" && t4.Veh[^1].Load == 12 && t4.OnBoard == 7 && TR.Waiting.ContainsKey(A.Id),
					$"trains: saved and loaded with orders, wagons, loads and passengers ({t4?.Veh.Count} vehicles, {t4?.OnBoard} aboard{(addErr != null ? ", " + addErr : "")})");
				// the card: tapping the train selects it; the cab view rides along
				if (t4 != null)
				{
					Cam.Follow = null; Cam.Target = t4.Pose[0].Origin; Cam.Dist = 45; Cam.Pitch = 0.6f; await Frames(2);
					var spt = Cam.Unproject(t4.Pose[0].Origin + t4.Pose[0].Basis.Y * 2); var picked = ui.PickTrain(spt); ui.ShowCard(t4);
					Check(picked == t4 && ui.Selected == t4, $"trains: tapping the train picks it and shows its card ({picked?.Name})");
					ui.EnterCab(t4); await Frames(2); float cd = Cam.World.DistanceTo(t4.Pose[0].Origin);
					Check(ui.InCab && cd < 8, $"trains: the cab view sits on the loco ({cd:0.0} m from its middle)");
					ui.Back(); Check(!ui.InCab, "trains: back leaves the cab"); ui.Back(); Check(ui.Selected == null, "trains: back closes the card");
				}
				var sfx = World.TrainsView.Sfx; Check(sfx.Chuff?.Data.Length > 1000 && sfx.Whistle?.Data.Length > 1000 && sfx.Clack?.Data.Length > 100, "sound: chuff, whistle and rail joint made");
				TR.List.Clear(); net.Stations.Remove(A); net.Stations.Remove(B); TR.Waiting.Clear(); TR.Stock.Clear(); net.RaiseChanged();
				Check(net.Stations.Count == nSt, "trains: second test track restored");
			}

			// villages: laid out on the land, houses on level dry plots apart from each other, drawn; a village by the line gets passengers
			// to its station, grows when trains carry them (building sites, then houses, the next level), and its growth is saved
			{
				var VL = World.Villages; var net = World.Net; var TR = World.Trains;
				Check(VL.List.Count > 0 && VL.Houses.Count >= VL.List.Count * 4, $"villages: {VL.List.Count} laid out with {VL.Houses.Count} houses ({string.Join(", ", VL.List.Select(v => $"{v.Name} {v.Plan} {v.Houses.Count}"))})");
				float dev = 0, ins = MathF.Max(2, T.cs); bool apart = true, dry = true;
				foreach (var h in VL.Houses.Where(q => !q.Gone))
				{
					foreach (var c in new[] { h.Rect.W(h.Rect.X0 + ins, h.Rect.Z0 + ins), h.Rect.W(h.Rect.X1 - ins, h.Rect.Z0 + ins), h.Rect.W(h.Rect.X1 - ins, h.Rect.Z1 - ins), h.Rect.W(h.Rect.X0 + ins, h.Rect.Z1 - ins) }) dev = MathF.Max(dev, MathF.Abs(T.SampleH(c.X, c.Y) - h.Y));
					if (T.SampleWater(h.X, h.Z).presence > 0) dry = false;
					foreach (var o in VL.Houses) if (o != h && !o.Gone && MathF.Abs(o.X - h.X) < 45 && MathF.Abs(o.Z - h.Z) < 45 && VRect.Hit(h.Rect, o.Rect)) apart = false;
				}
				Check(dev < 0.3f && apart && dry, $"villages: plots level (worst point {ins:0} m inside a corner {dev * 100:0} cm), dry, none overlapping");
				Check(VL.List.Select(v => v.Name).Distinct().Count() == VL.List.Count, "villages: every name different");
				await Frames(2);
				Check(World.VillagesView.HouseCount == VL.Houses.Count(h => !h.Gone && h.Done), $"villages: {World.VillagesView.HouseCount} houses drawn as kit buildings");
				{
					var v0 = VL.List[0]; Cam.Follow = null; Cam.Target = new Vector3(v0.X, T.SampleH(v0.X, v0.Z), v0.Z); Cam.Dist = 200; Cam.Pitch = 0.6f; await Frames(2);
					var pv = ui.PickVillage(Cam.Unproject(new Vector3(v0.X, T.SampleH(v0.X, v0.Z) + 38, v0.Z))); if (pv != null) ui.ShowVillage(pv); bool open = ui.SheetOpen; ui.CloseSheet();
					Check(pv == v0 && open, $"villages: tapping {v0.Name}'s name shows the village");
				}
				// a village by the test line
				var s0 = net.Segs.OrderByDescending(q => q.L).First(); var mq = TrackGeo.Point(s0, s0.L * 0.5f); var side = new Vector2(-MathF.Sin(mq.h), MathF.Cos(mq.h));
				Village tv = null; string why = "";
				foreach (float off in new[] { 140f, -140f, 200f, -200f, 270f, -270f, 340f, -340f }) { var c = new Vector2(mq.x, mq.z) + side * off; if (T.SampleWater(c.X, c.Y).presence > 0) continue; tv = VL.Found(T, World.P, c.X, c.Y, 5); if (tv.Houses.Count >= 3) break; why += $" {off:0} m: {tv.Plan}, {tv.Ways.Count} ways, {tv.Houses.Count} houses;"; VL.Remove(tv); tv = null; }
				if (tv == null) Log.Warn("villages: no room by the line:" + why);
				var A = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f - 50, Len = 44 }); var B = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f + 50, Len = 44 });
				var pa = TrackGeo.Point(s0, A.T); var av = VL.Nearest(pa.x, pa.z);   // the village the station serves
				var sup = TR.Supply(A);
				Check(tv != null && tv.Houses.Count >= 3 && MathF.Abs(sup.rate - 0.05f * World.P.people) < 1e-4f && sup.cap == 16, $"villages: {tv?.Name} by the line ({tv?.Houses.Count} houses), its station gets {sup.rate * 60:0.0} passengers a minute, up to {sup.cap:0}");
				TR.Waiting[A.Id] = 40; TR.Waiting[B.Id] = 40; float gp0 = av?.Gp ?? 0; int tr0 = av?.Trans ?? 0;
				// village life: lamps along the streets, people on the street graph, a crowd on the platform that boards the train
				var PP = World.People; var night0 = PP.Night; PP.Night = () => 0; PP.List.Clear();
				await Frames(2);   // the view draws the new village's lamps
				{
					var lp = VL.List.SelectMany(v => VL.Lamps(v).Select(q => (v, q))).ToList();
					bool offPlots = lp.All(l => !l.v.Houses.Any(h => !h.Gone && h.Rect.In(l.q.X, l.q.Z, 1.0f)));
					Check(World.VillagesView.LampCount > 0 && World.VillagesView.LampCount == lp.Count && offPlots, $"people: {World.VillagesView.LampCount} street lamps, none on a plot");
					var hs = tv?.Houses.Where(h => !h.Gone && h.Done).ToList() ?? new();
					var path = hs.Count >= 2 ? PP.Path(tv, hs[0].Front, hs[^1].Front) : null;
					bool onStreet = path != null && path.Skip(1).SkipLast(1).All(p => tv.Ways.Any(W => W.P.Zip(W.P.Skip(1), (a, b) => DistSeg(p, new Vector4(a.X, a.Y, b.X, b.Y))).Min() < 1.5f) || tv.Houses.Any(h => h.Front.DistanceTo(p) < 0.5f) || (tv.Plaza is Vector3 pz && new Vector2(pz.X, pz.Y).DistanceTo(p) < 0.5f));
					Check(path != null && path.Count >= 3 && onStreet, $"people: a way along {tv?.Name}'s streets and paths from gate to gate ({path?.Count} points)");
					var ss = PP.Stations.Find(q => q.Id == A.Id);
					for (int i = 0; i < 1800; i++) PP.Step(0.1f);
					int strollers = PP.Count(WState.Stroll); bool inVil = PP.List.Where(w => w.S == WState.Stroll).All(w => new Vector2(w.X - w.V.X, w.Z - w.V.Z).Length() < w.V.R + 60);
					var waiting = PP.List.Where(w => w.St == A.Id && w.S == WState.Wait).ToList();
					bool onPlat = ss != null && waiting.All(w => { var l = ss.F.AffineInverse() * new Vector3(w.X, w.Y ?? -9, w.Z); return MathF.Abs(l.Y - TrackNet.PlatY) < 0.05f && l.Z > 1.9f && l.Z < 5.6f && MathF.Abs(l.X) <= ss.Half; });
					Check(strollers > 0 && inVil && waiting.Count >= 5 && onPlat && PP.AtStation(A.Id) <= People.CrowdMax,
						$"people: {strollers} strolling in their villages, {waiting.Count} waiting on {A.Name}'s platform ({PP.AtStation(A.Id)} with those on the way)");
				}
				var q0 = TrackGeo.Point(net.Segs[0], 2); var tr = TR.Add(new Vector3(q0.x, 0, q0.z), 2);
				for (int i = 0; i < 20000 && tr != null && (av?.Gp ?? 0) <= gp0 + 5; i++) { TR.Step(0.1); PP.Step(0.1f); }
				for (int i = 0; i < 300; i++) PP.Step(0.1f);
				Check(PP.NBoarded > 0 && PP.NAlighted > 0 && !PP.List.Any(w => w.S == WState.Board && w.Bp == null), $"people: {PP.NBoarded} stepped onto the train, {PP.NAlighted} got off and walk home");
				{ int day = PP.Count(WState.Stroll); PP.Night = () => 1; for (int i = 0; i < 1200; i++) PP.Step(0.1f); int nt = PP.Count(WState.Stroll); PP.Night = night0;
				  Check(nt < day * 0.5f, $"people: at night most go home ({day} → {nt} strolling)"); }
				Check(av != null && av.Gp > gp0 + 5 && av.Trans > tr0, $"villages: the trains carry {av?.Trans - tr0} people of {av?.Name}, growth {gp0:0} → {av?.Gp:0}");
				TR.List.Clear(); net.Stations.Remove(A); net.Stations.Remove(B); net.RaiseChanged();
				// growth: more points, building sites, houses, a level
				tv = VL.List.Where(v => v != tv).OrderByDescending(v => v.Houses.Count(h => !h.Gone)).First();   // the biggest village grows
				if (tv != null)
				{
					int n0 = tv.Houses.Count(h => !h.Gone); VL.AddGrowth(tv, 120); bool sawSite = false;
					for (int i = 0; i < 40000 && (tv.Houses.Count(h => !h.Gone) < n0 + 3 || VL.Building.Count > 0); i++) { VL.Step(0.1); if (VL.Building.Count > 0 && !sawSite) { await Frames(2); sawSite = World.VillagesView.SiteCount > 0; } }
					int n1 = tv.Houses.Count(h => !h.Gone);
					Check(n1 >= n0 + 3 && tv.Level == 1 && sawSite && VL.Building.Count == 0, $"villages: growth points build houses ({n0} → {n1}, a building site drawn first), {tv.Name} is a {Villages.Levels[tv.Level].name.ToLower()}");
					// saved: the growth replays on the laid-out village
					var sv = Saves.FromJson(Saves.ToJson(new SaveData { Villages = VL.Save() })).Villages;
					foreach (var h in tv.Houses.Skip(tv.GenHouses)) VL.Houses.Remove(h);
					tv.Houses.RemoveRange(tv.GenHouses, tv.Houses.Count - tv.GenHouses); tv.Ways.RemoveRange(tv.GenWays, tv.Ways.Count - tv.GenWays); tv.Log.Clear(); tv.Gp = 0;
					VL.Load(sv);
					Check(tv.Houses.Count(h => !h.Gone) == n1 && tv.Level == 1, $"villages: growth saved and replayed ({tv.Houses.Count(h => !h.Gone)} houses)");
				}
			}

			// building: pieces, joining, a junction, drawing, undo
			{
				var net = World.Net; int segs0 = net.Segs.Count, undo0 = net.UndoCount;
				var e0 = net.FreeEnds().Last(); var st = BuildStart.Of(e0);
				var pl = Planner.Pieces(net, st, 0, 30, ProfileMode.Follow, 0);
				Check(pl.Ok && pl.Pieces.Count == 1 && Math.Abs(pl.Length - 30) < 0.01f, $"build: a 30 m straight piece from the line's end ({pl.Msg})");
				var e1 = net.AddPieces(e0, pl.Pieces, pl.Snap);
				var pr = Planner.Pieces(net, BuildStart.Of(e1), 1, 30, ProfileMode.Fixed, 0.02f);
				Check(pr.Ok && pr.Pieces[0].K > 0 && Math.Abs(pr.Pieces[0].K * pr.Pieces[0].L - Planner.Turn) < 1e-3f && Math.Abs((pr.Pieces[0].Y1 - pr.Pieces[0].Y0) / pr.Length - 0.02f) < 0.002f,
					$"build: a gentle right curve turns 22.5° and climbs 2 % ({pr.Msg})");
				var e2 = net.AddPieces(e1, pr.Pieces, pr.Snap);
				// a second line off to the side, its free end facing back: draw an S-curve over to it, it must join up
				var outDir = new Vector2(MathF.Cos(e2.H), MathF.Sin(e2.H)); var side = new Vector2(-outDir.Y, outDir.X);
				var a0 = new Vector2(e2.X, e2.Z); var q0 = a0 + outDir * 380 + side * 110;
				var sb = new BuildStart { X = q0.X, Z = q0.Y, Y = TrackGeo.Ground0(q0.X, q0.Y) + TrackGeo.FormationDrop, H = e2.H };
				var lb = Planner.Pieces(net, sb, 0, 40, ProfileMode.Follow, 0); net.AddPieces(null, lb.Pieces);
				var other = net.Nodes.OrderBy(n => new Vector2(n.X, n.Z).DistanceTo(q0)).First();
				var trail = new List<Vector2>();
				for (int i = 0; i <= 60; i++) { float u = i / 60f; trail.Add((1 - u) * (1 - u) * (1 - u) * a0 + 3 * (1 - u) * (1 - u) * u * (a0 + outDir * 150) + 3 * (1 - u) * u * u * (q0 - outDir * 150) + u * u * u * q0); }
				var dp = Planner.Draw(net, BuildStart.Of(e2), trail, other, ProfileMode.Follow);
				Check(dp != null && dp.Pieces.Count >= 2 && dp.Length > 350, $"build: a drawn line follows the stroke ({dp?.Pieces.Count} pieces, {dp?.Length:0} m: {dp?.Msg})");
				Check(dp?.Snap == other && dp.Ok, $"build: the drawn line joins the other line's end ring ({(dp?.Snap != null ? "joined" : "not joined")}, ok {dp?.Ok})");
				if (dp != null && dp.Ok && dp.Snap != null) { net.AddPieces(e2, dp.Pieces, dp.Snap); Check(net.Links(other.Id) == 2, "build: the two lines are one now"); }
				// a junction: split a piece, branch off it
				var mid = net.Segs.OrderByDescending(q => q.L).First(); int nSeg = net.Segs.Count;
				var jn = net.Split(mid, mid.L / 2);
				Check(net.Segs.Count == nSeg + 1 && net.Links(jn.Id) == 2, $"build: a piece split for a junction ({mid.L:0} m into two)");
				var jp = Planner.Pieces(net, new BuildStart { Node = jn, X = jn.X, Z = jn.Z, Y = jn.Y, H = jn.H, G = jn.G }, 2, 20, ProfileMode.Follow, 0);
				net.AddPieces(jn, jp.Pieces, jp.Snap); Check(net.Links(jn.Id) == 3, $"build: the branch leaves the junction (3 pieces meet, {jp.Msg})");
				// points, signals, blocks and routing at that junction
				{
					var J = net.Junction(jn.Id);
					Check(J != null && J.Trunk != J.Branches[0] && J.Trunk != J.Branches[1] && J.Branches[0] != J.Branches[1], $"points: the junction has a trunk ({J?.Trunk.Id}) and two branches ({J?.Branches[0].Id}, {J?.Branches[1].Id})");
					jn.Sw = 0; var n0 = net.Next(J.Trunk, jn.Id, false); net.Flip(jn); var n1 = net.Next(J.Trunk, jn.Id, false);
					net.Next(J.Branches[0], jn.Id, true);
					Check(n0 == J.Branches[0] && n1 == J.Branches[1] && jn.Sw == 0 && net.Next(J.Branches[1], jn.Id, false) == J.Trunk, "points: from the trunk the train follows the points, flipping changes them, trailing through sets them back");
					int b0 = net.BlockCount(); var gs = J.Trunk; var g = net.AddSignal(gs, gs.L * 0.5f); int b1 = net.BlockCount();
					bool split = net.BlockAt(gs.Id, gs.L * 0.25f) != net.BlockAt(gs.Id, gs.L * 0.75f);
					await Frames(2);
					Check(b1 == b0 + 1 && split && World.SignalsView.Count == net.Signals.Count && World.SignalsView.Arrows == net.Junctions().Count(), $"signals: one signal splits a block ({b0} → {b1} blocks), {World.SignalsView.Count} drawn, {World.SignalsView.Arrows} points arrows");
					var tus = J.Branches.Select(x => TrackView.Turns(x, net).Find(u => u.End == (x.A == jn.Id ? 0 : 1))).ToList();
					Check(tus.All(u => u != null) && tus.Count(u => u.Div) == 1 && tus.All(u => u.Lz > 3) && World.SignalsView.Blades == 2 * net.Junctions().Count(),
						$"points: a turnout (one through and one diverging track, turns {string.Join(" ", tus.Select(u => u == null ? "-" : $"div {u.Div} inner {u.Inner} lz {u.Lz:0.0}"))}), {World.SignalsView.Blades} switch blades drawn");
					var sst = new Station { Id = 99999, Seg = gs.Id, T = gs.L * 0.5f }; var br = J.Branches[1]; int toJ = br.A == jn.Id ? -1 : 1;
					float? dj = net.DistTo(sst, br, br.L * 0.5f, toJ), dAway = net.DistTo(sst, br, br.L * 0.5f, -toJ);
					float expect = br.L * 0.5f + (gs.A == jn.Id ? gs.L * 0.5f : gs.L * 0.5f);
					Check(dj != null && MathF.Abs(dj.Value - expect) < 1 && dAway != null && dAway > dj, $"routing: from a branch to a station on the trunk {dj:0} m (expected {expect:0}), the other way round {dAway:0} m");
					// a train on the trunk heading for a station on the other branch sets the points for it
					{
						var TR = World.Trains; var tgtSt = new Station { Id = 99998, Seg = br.Id, T = br.L * 0.5f, Name = "Test" }; net.Stations.Add(tgtSt);
						var at = TrackGeo.Point(gs, gs.L * 0.5f); string said = null; Action<string> hear = m => said = m; TR.Say += hear; var rt = TR.Add(new Vector3(at.x, 0, at.z), 0); TR.Say -= hear; bool set = false;
						if (rt != null) { rt.Orders = new() { tgtSt.Id }; foreach (int rv in new[] { 1, -1 }) { jn.Sw = 0; rt.Rev = rv; TR.SetPointsAhead(rt); if (jn.Sw == 1) { set = true; break; } } }
						Check(set, $"routing: a train heading for a station beyond the points sets them ({(rt == null ? "no train: " + said : "points " + jn.Sw + $", trunk {gs.L:0} m")})");
						TR.List.Clear(); net.Stations.Remove(tgtSt); jn.Sw = 0;
					}
					net.Undo(); Check(net.Signals.Count == 0 && net.Links(jn.Id) == 3, "signals: undo takes the signal away again");
				}
				// the route planner: from the line's end to a spot ~1 km off on land, a real search
				{
					var ra = net.FreeEnds().First(); var dir = new Vector2(MathF.Cos(ra.H), MathF.Sin(ra.H));
					Vector2 tgt = new(ra.X, ra.Z); for (int i = 0; i < 40; i++) { var c2 = new Vector2(ra.X, ra.Z) + dir.Rotated(i * 0.4f) * 900; if (c2.X > 100 && c2.Y > 100 && c2.X < T.W - 100 && c2.Y < T.W - 100 && TrackGeo.Water0(c2.X, c2.Y).presence <= 0 && T.SampleH(c2.X, c2.Y) > (T.Sea ?? -1e9f) + 5) { tgt = c2; break; } }
					var tr0 = Time.GetTicksMsec();
					var res = Route.Plan(new Route.End { Node = ra, X = ra.X, Z = ra.Z, Y = ra.Y, H = ra.H }, new Route.End { X = tgt.X, Z = tgt.Y, Y = TrackGeo.Ground0(tgt.X, tgt.Y) + TrackGeo.FormationDrop }, Route.Prefer.Scenic, () => false);
					var rp = res == null ? null : Planner.Make(BuildStart.Of(ra), res.Pieces, null, ProfileMode.Follow, target: res.Target);
					float endGap = rp == null ? -1 : new Vector2(rp.End.X - tgt.X, rp.End.Z - tgt.Y).Length();
					Check(rp != null && rp.Ok && endGap < 2, $"route: found in {Time.GetTicksMsec() - tr0} ms ({res?.Steps} steps, rung {res?.Steep}), {rp?.Length:0} m for {new Vector2(ra.X - tgt.X, ra.Z - tgt.Y).Length():0} m, ends {endGap:0.0} m from the target: {rp?.Msg}");
				}
				// a station: on a straight line laid level-ish, the platform made level, kept through a split, and removed by undo
				{
					var se0 = net.FreeEnds().First(); var sst = BuildStart.Of(se0);
					var sp0 = Planner.Make(sst, new List<Piece> { Planner.PieceGeom(sst, 0, 160) }, null, ProfileMode.Follow);
					var se = net.AddPieces(se0, sp0.Pieces); var sseg = net.Segs.Last();
					var g = new Station { Seg = sseg.Id, T = sseg.L / 2, Side = 1, Len = 44 }; net.FitPlatform(g);
					var chk = net.CheckStation(g); int u0 = net.UndoCount;
					var sta = net.PlaceStation(g); var f0 = net.StationFrame(sta).Value.Origin; float hh = TrackNet.PlatformHalf(sta), dev = 0;
					foreach (float x in new[] { -hh, -hh / 2, 0, hh / 2, hh }) { var pf = net.PlatformFrame(sta, x); if (pf != null) dev = Math.Max(dev, MathF.Abs(pf.Value.Origin.Y - f0.Y)); }
					Check(net.Stations.Count == 1 && dev < 0.05f, $"station: built ({chk.msg}{(chk.ok ? "ok here" : "")}), platform level to {dev * 100:0.0} cm over {2 * hh:0} m, {World.StationsView.Count} drawn");
					net.Split(net.SegById(sta.Seg), sta.T - 10); var f1 = net.StationFrame(sta).Value.Origin;
					Check(f1.DistanceTo(f0) < 0.05f, $"station: still in place after its piece is split ({f1.DistanceTo(f0) * 100:0.0} cm)");
					var pfar = net.PlatformFrame(sta, hh); Check(pfar != null, "station: platform pieces follow the track over a joint");
					// the grand station's second track: parallel 7.2 m out, on the side away from the building, its platform opposite
					sta.Town = true; sta.Len = 60; net.FitPlatform(sta); var (stw, tmsg) = net.AddTwin(sta);
					if (stw != null)
					{
						var fm = net.StationFrame(sta).Value; var ft = net.StationFrame(stw).Value; var lt = fm.AffineInverse() * ft.Origin;
						Check(MathF.Abs(lt.Z + TrackNet.TwinGap) < 0.1f && MathF.Abs(lt.X) < 0.1f && ft.Basis.Z.Dot(fm.Basis.Z) < -0.99f,
							$"second track: its platform {lt.Z:0.00} m across, {lt.X:0.00} m along, facing out; {net.FreeEnds().Count()} free ends");
					}
					else Check(false, "second track: " + tmsg);
					while (net.UndoCount > u0) net.Undo();
					Check(net.Stations.Count == 0, "station: undo removes it");
					// on a hillside (more than the old 8 m limit across the footprint): accepted, the ground dug level, banks without cliffs
					{
						Station hill = null; float rise = 0;
						foreach (var hs in net.Segs.ToList()) for (float ht = 30; ht < hs.L - 30 && hill == null; ht += 15) foreach (int hsd in new[] { 1, -1 })
							{
								var hg = new Station { Seg = hs.Id, T = ht, Side = hsd, Len = 44 }; net.FitPlatform(hg); if (!net.CheckStation(hg).ok) continue;
								var hf = net.StationFrame(hg).Value; float hlo = 1e9f, hhi = -1e9f; float hl2 = TrackNet.PlatformHalf(hg);
								foreach (float a2 in new[] { -hl2, 0, hl2 }) foreach (float b2 in new[] { 0f, 8, 15 }) { var w2 = hf * new Vector3(a2, 0, b2); float gy = TrackGeo.Ground0(w2.X, w2.Z); hlo = Math.Min(hlo, gy); hhi = Math.Max(hhi, gy); }
								if (hhi - hlo > 8.5f) { hill = hg; rise = hhi - hlo; break; }
							}
						if (hill == null) Check(true, "station on a hillside: no steep enough place along this line (skipped)");
						else
						{
							int u1 = net.UndoCount; var hst = net.PlaceStation(hill); var hf = net.StationFrame(hst).Value; float yG = hf.Origin.Y - 0.25f, flat = 0, cliff = 0;
							for (float a2 = -15; a2 <= 15; a2 += 3) for (float b2 = 4; b2 <= 12; b2 += 2) { var w2 = hf * new Vector3(a2, 0, b2); flat = Math.Max(flat, MathF.Abs(T.SampleH(w2.X, w2.Z) - yG)); }
							for (float a2 = -15; a2 <= 15; a2 += 5) { float prev = float.NaN; for (float b2 = 16; b2 <= 70; b2 += 4) { var w2 = hf * new Vector3(a2, 0, b2); float h2 = T.SampleH(w2.X, w2.Z); if (!float.IsNaN(prev)) cliff = Math.Max(cliff, MathF.Abs(h2 - prev) / 4); prev = h2; } }
							Check(flat < 0.9f && cliff < 1.5f, $"station on a hillside ({rise:0} m across its footprint): built, the ground under it level to {flat:0.00} m, the steepest bank behind {cliff:0.00} m/m");
							while (net.UndoCount > u1) net.Undo();
						}
					}
				}
				// undo all of it
				while (net.UndoCount > undo0) net.Undo();
				Check(net.Segs.Count == segs0, $"build: undo takes it all back ({net.Segs.Count} pieces)");
			}

			{   // how fast the ground is read (pages made on first touch, then cached)
				var GG = World.T.G; var sw = System.Diagnostics.Stopwatch.StartNew(); int pg0 = GG.Count; float acc = 0; var rr = new Random(5);
				for (int q = 0; q < 200000; q++) acc += World.T.SampleH((float)rr.NextDouble() * World.T.W, (float)rr.NextDouble() * World.T.W);
				double t1 = sw.Elapsed.TotalMilliseconds; sw.Restart(); for (int q = 0; q < 200000; q++) acc += World.T.SampleH((float)rr.NextDouble() * World.T.W, (float)rr.NextDouble() * World.T.W);
				Log.Info($"ground read: 200k samples {t1:0} ms with {GG.Count - pg0} new pages, again {sw.Elapsed.TotalMilliseconds:0} ms ({GG.Count} pages, fine {GG.cs} m, coarse {World.T.cs} m) {acc:0}");
			}
			// the world cache: write, read back, the same world
			var tw = Time.GetTicksMsec(); WorldCache.Write(World.P, T, T.H); var wms = Time.GetTicksMsec() - tw;
			var cT = WorldCache.Read(World.P);
			bool same = cT != null && cT.N == T.N && cT.H.SequenceEqual(T.H) && cT.Water.SequenceEqual(T.Water) && cT.Data.SequenceEqual(T.Data) && cT.Mm.SequenceEqual(T.Mm)
				&& cT.Sea == T.Sea && cT.Islands?.Count == T.Islands?.Count && cT.Streams.Count == T.Streams.Count ;
			Check(same, $"world cache: written in {wms} ms, read back in {cT?.Stats.GetValueOrDefault("cache read ms"):0} ms, the same world (generating took {T.Stats.GetValueOrDefault("total ms"):0} ms)");
			WorldCache.Delete(World.P);

			// the new-game picture
			var pp = new WorldParams(); WorldParams.Presets[1].set(pp); pp.seed = 1234;
			var t0 = Time.GetTicksMsec(); var img = WorldGen.Preview(pp, 128); var pt = Time.GetTicksMsec() - t0;
			int seaPx = 0, landPx = 0; for (int j = 0; j < 128; j += 4) for (int i = 0; i < 128; i += 4) { var c = img.GetPixel(i, j); if (c.B > c.G && c.B > c.R) seaPx++; else landPx++; }
			Check(seaPx > 20 && landPx > 20, $"new-game picture: {landPx} land and {seaPx} sea samples, {pt} ms");

			// settings: every preset applies; sheets open and close
			foreach (var q in Settings.Qualities) { Settings.Preset(q); ApplySettings(); }
			Check(Math.Abs(GetViewport().Scaling3DScale - Settings.D.RenderScale) < 1e-3f && Sky.Sun.DirectionalShadowMaxDistance == Settings.D.ShadowDistance, $"settings: presets apply (now {Settings.D.Quality})");
			Check(Settings.D.Quality == "ultra" && Settings.D.BestLight && Sky.Ultra == Settings.ForwardPlus && Settings.NeedsRestart == !Settings.ForwardPlus,
				$"settings: ultra asks for best lighting; on only with Forward+ (renderer {RenderingServer.GetCurrentRenderingMethod()}, restart needed: {Settings.NeedsRestart})");
			Settings.Load(); ApplySettings();
			ui.ShowGameMenu(); await Frames(2); ui.ShowSettings(null); await Frames(2); ui.ShowLoad(null); await Frames(2); ui.ShowNewGame(); await Frames(2); ui.ShowMainMenu(); await Frames(2); ui.CloseSheet();
			Check(!ui.SheetOpen, "ui: menu, settings, load, new game and main menu sheets open and close");
			Check(PerfLine().Contains("fps"), "performance line: " + PerfLine());
			// Android's back gesture: closes the open sheet first; the interface scale never makes the short side narrower than 340 units
			{ ui.ShowGameMenu(); await Frames(1); bool wentBack = ui.Back(); await Frames(1); var vs = GetViewport().GetVisibleRect().Size;
			  Check(wentBack && !ui.SheetOpen && ui.S <= Math.Max(1f, Math.Min(vs.X, vs.Y) / 340f) + 1e-3f, $"ui: back closes the menu; scale {ui.S:0.00} fits a {vs.X:0}×{vs.Y:0} screen"); }
			// the web version's models (tools/export-models.js): a kit building at all four levels, a loco with glass on its own surface, a tree
			{
				var lv = Enumerable.Range(0, 4).Select(l => WebModels.Get("cottage@" + l)).ToArray(); var lo = WebModels.Get("loco01"); var tr = WebModels.Get("t0n");
				Check(lv.All(m => m != null) && lv[0].Tris > lv[1].Tris && lv[1].Tris >= lv[2].Tris && lv[2].Tris > lv[3].Tris && lo != null && lo.Mesh.GetSurfaceCount() >= 1 && tr != null,
					$"web models: cottage {string.Join("/", lv.Select(m => m?.Tris ?? 0))} triangles, loco01 {lo?.Tris} ({lo?.Mesh.GetSurfaceCount()} surfaces), tree {tr?.Tris}");
				// names that differ only in case get different files (macOS disks ignore case): the village farmhouse and the farm's house
				var fa = WebModels.Get("farmhouse@0"); var fb = WebModels.Get("farmHouse@0");
				Check(WebModels.FileOf("farmHouse@0") != WebModels.FileOf("farmhouse@0").ToLowerInvariant() && fa != null && fb != null && fa.Tris != fb.Tris,
					$"web models: case-safe files {WebModels.FileOf("farmHouse@0")}, farmhouse {fa?.Tris} vs farmHouse {fb?.Tris} triangles");
			}

			// the weather: blends into rain (it falls, the ground gets wet), a storm brings lightning and thunder, saved; the sounds load and follow it
			{
				var WX = World.Weather; var A = Audio; var saved = WX.Save();
				WX.Mode = "rain"; for (int i = 0; i < 1200; i++) WX.Step(0.1f); await Frames(3);
				Check(WX.Cur.Rain > 0.8f && World.WeatherView.RainShown > 0.5f && WX.Wet > 0.5f && Sky.Overcast > 0.8f, $"weather: rain {WX.Cur.Rain:0.00} falls ({World.WeatherView.RainShown:0.00}), ground wet {WX.Wet:0.00}, overcast {Sky.Overcast:0.00}");
				int strikes = 0; void S(bool b, float d) => strikes++; WX.Strike += S; WX.Mode = "storm"; for (int i = 0; i < 1200; i++) WX.Step(0.1f); WX.Strike -= S;
				Check(strikes >= 5 && WX.Cur.Storm > 0.9f, $"weather: a storm strikes lightning ({strikes} in 2 minutes)");
				var gw = World.WeatherView.WeatherSent;
				Check(gw.Z > 0.5f && gw.X > 0.5f, $"weather: the shaders see it (rain {gw.X:0.00}, wet ground {gw.Z:0.00})");
				{ int si = 3; for (int i = 0; i < 4; i++) WX.SeasonW[i] = i == si ? 1 : 0; WX.SnowCover = 0.9f; await Frames(2);
				  var gs = World.WeatherView.SeasonSent; var gw2 = World.WeatherView.WeatherSent;
				  Check(gs.W > 0.9f && gw2.W > 0.8f && Props.CountDeciduous() > 0, $"seasons: winter reaches the shaders (snow cover {gw2.W:0.00}), {Props.CountDeciduous()} broad-leaved trees and bushes lose their leaves"); }
				var sv = WX.Save(); var w2 = new Weather(); w2.Load(sv);
				Check(w2.Mode == "storm" && w2.Name == "storm" && MathF.Abs(w2.Wet - WX.Wet) < 1e-4f, "weather: saved and loaded");
				for (int i = 0; i < 90; i++) await Frames(1);   // the ambience fades in over a second or two
				Check(A.Level("rain") > 0.01f && A.Level("storm_wind") > 0.01f && ResourceLoader.Exists("res://audio/music/night_nocturne_op9_2.ogg") && Audio.Whistle != null,
					$"sound: rain {A.Level("rain"):0.000}, storm wind {A.Level("storm_wind"):0.000}, music and the whistle load");
				{ var keepSun = WX.SunY; WX.SunY = () => 0.3f; WX.Mode = "rain"; for (int i = 0; i < 600; i++) WX.Step(0.1f); WX.Mode = "clear"; for (int i = 0; i < 1500 && WX.Rainbow < 0.5f; i++) WX.Step(0.1f);
				  await Frames(2); Check(WX.Rainbow > 0.5f && Sky.Rainbow > 0.5f, $"weather: a rainbow after the shower with the sun low ({WX.Rainbow:0.00})"); WX.SunY = keepSun; }
				WX.Load(saved); WX.SetNow("fair"); WX.Mode = "auto";
			}
			// tall grass: none on water or the track, some in the meadows; the same tufts every time a tile is made
			{
				var GV = World.Grass; var Tt = World.T; float onWater = 0, onTrack = 0, any = 0, bx = 0, bz = 0; int nw = 0, ntr = 0; var rng = new Random(3);
				for (int i = 0; i < 6000; i++)
				{
					float x = (float)rng.NextDouble() * Tt.W, z = (float)rng.NextDouble() * Tt.W; int k = Math.Clamp((int)(z / Tt.cs), 0, Tt.N - 1) * Tt.N + Math.Clamp((int)(x / Tt.cs), 0, Tt.N - 1);
					float d = GV.Dens(x, z); if (d > any) { any = d; bx = x; bz = z; }
					if (Tt.Water[k * 4 + 3] > 0 && Tt.Water[k * 4] > Tt.H[k] + 0.2f) { onWater = Math.Max(onWater, d); nw++; }
					if (Tt.G.MaskAt(x, z) > 0) { onTrack = Math.Max(onTrack, d); ntr++; }
				}
				int ti = (int)(bx / 16), tj = (int)(bz / 16); int n1 = GV.TileCount(ti, tj); GV.Reset(); int n2 = GV.TileCount(ti, tj);
				Check(any > 0.8f && onWater == 0 && onTrack == 0 && n1 > 0 && n1 == n2, $"grass: meadows up to {any:0.00}, none on {nw} water and {ntr} track samples, a tile the same twice ({n1} tufts)");
			}
			// wildlife: placed in the woods (none in water), a deer runs from a train coming close and settles again later
			{
				var WL = World.Wild; bool dry = WL.L.All(q => { var w = World.T.SampleWater(q.X, q.Z); return !(w.presence > 0 && w.surface > World.T.SampleH(q.X, q.Z) - 0.3f); });
				var deer = WL.L.FirstOrDefault(q => q.K == "deer"); string st0 = deer?.St; var keepTh = WL.Threats;
				if (deer != null) { var dp = new Vector2(deer.X + 10, deer.Z); WL.Threats = () => new() { dp }; WL.Step(0.1f, new Vector3(deer.X, 0, deer.Z)); }
				bool fled = deer?.St == "flee"; WL.Threats = () => new();
				for (int i = 0; i < 300 && deer != null; i++) WL.Step(0.1f, new Vector3(deer.X, 0, deer.Z));
				WL.Threats = keepTh;
				Check(WL.L.Count > 20 && WL.Flocks.Count > 0 && dry && fled && deer.St != "flee", $"wildlife: {WL.L.Count} animals and {WL.Flocks.Count} crow flocks, none in water ({dry}); a deer ({st0}) flees from a train ({fled}) and settles ({deer?.St})");
			}
			// the coast: lighthouses and fishing harbours placed on this island map, boats floating on the swell, whales surfacing and diving
			if (World.Coast?.On == true)
			{
				var CO = World.Coast; CO.Step(0.1f); var b0 = CO.H.SelectMany(h => h.Boats).FirstOrDefault();
				for (int i = 0; i < 100 && b0 != null; i++) World.Fishing?.Step(0.05f, new Vector3(b0.X, 0, b0.Z));   // the boats settle on the swell
				double now = Coast.ShaderTime; bool afloat = CO.H.SelectMany(h => h.Boats).All(b => MathF.Abs(b.Y - CO.Height(b.X, b.Z, now)) < 0.8f) && b0 != null;
				var states = new HashSet<string>(); for (int i = 0; i < 6000; i++) { CO.Step(0.1f); foreach (var w in CO.Whales) states.Add(w.St); }
				Check(CO.L.Count + CO.H.Count > 0 && afloat && states.Contains("surface") && states.Contains("dive") && states.Contains("under") && CO.Gulls.Count > 0,
					$"coast: {CO.L.Count} lighthouses, {CO.H.Count} harbours with {CO.H.Sum(h => h.Boats.Count)} boats afloat, {CO.Gulls.Count} gulls; whales {string.Join("/", states)}");
			}
			// fishing: a boat goes out to a ground, fishes, hauls and comes home over the water only; your boat nets fish there and sells them
			if (World.Fishing != null && World.Coast?.H.Count > 0 && World.Fishing.G.Count > 0)
			{
				var FI = World.Fishing; var hb = World.Coast.H.First(h => FI.G.Any(g => g.H == h)); var bt = hb.Boats[0]; var st = FI.Of(bt); st.Wait = 0;
				var seen = new HashSet<string>(); bool dry = true; float sl = World.T.Sea.Value;
				for (int i = 0; i < 40000 && !(seen.Contains("haul") && st.St == "moor"); i++)
				{
					FI.Step(0.1f, new Vector3(bt.X, 0, bt.Z)); seen.Add(st.St);
					if (st.St != "moor" && World.T.SampleH(bt.X, bt.Z) > sl + 0.3f) dry = false;
				}
				Check(seen.Contains("out") && seen.Contains("fish") && seen.Contains("haul") && st.St == "moor" && dry, $"fishing: a boat of {hb.V?.Name} went {string.Join(" → ", seen)} and back over the water ({(dry ? "never on land" : "ran over land")})");
				var gr = FI.G.First(g => g.H == hb); st.Wait = 1e9f; FI.Take(hb); var me = FI.Drv; var ms = FI.Of(me);
				if (me != null)
				{
					me.X = gr.X; me.Z = gr.Z; ms.V = 0; FI.NetButton(); for (int i = 0; i < 1200; i++) FI.Step(0.1f, new Vector3(me.X, 0, me.Z)); FI.NetButton(); for (int i = 0; i < 300; i++) FI.Step(0.1f, new Vector3(me.X, 0, me.Z));
					float kg = ms.Kg; double cash0 = World.Money.Cash; me.X = hb.X + MathF.Cos(hb.Rot) * 20; me.Z = hb.Z + MathF.Sin(hb.Rot) * 20; ms.V = 0; FI.Sell();
					Check(kg > 50 && World.Money.Cash > cash0 && ms.Kg == 0, $"fishing: your boat netted {kg:0} kg of {ms.FishName} and sold it for € {Money.F(World.Money.Cash - cash0)}");
					FI.Leave();
				}
			}
			// the plane: from a field at full throttle it lifts off and climbs; started in the air with the assists it keeps flying
			if (World.Plane != null)
			{
				var PL = World.Plane; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Stag); bool onField = PL.OnG > 0 || PL.Speed < 1; float g0 = PL.P.Y;
				{   // face the longest gentle stretch of dry ground (rising ground ahead made the run a coin toss)
					float best = -1, ba = 0; for (int q = 0; q < 24; q++) { float an = q / 24f * MathF.Tau; int run = 0; for (float d = 10; d < 600; d += 10) { float px = PL.P.X + MathF.Cos(an) * d, pz = PL.P.Z + MathF.Sin(an) * d; if (MathF.Abs(PL.Ground(px, pz) - PL.Ground(PL.P.X, PL.P.Z)) > 2 + d * 0.01f || PL.WaterY(px, pz) != null) break; run++; } if (run > best) { best = run; ba = an; } }
					PL.Q = new Quaternion(Vector3.Up, -ba);
				}
				PL.Thr = 1; float maxAlt = 0, vr = 0; for (int i = 0; i < 6000 && !PL.Crashed; i++) { if (PL.Speed > 34) PL.Pitch = 0.35f; else PL.Pitch = 0; PL.Update(0.01f); float alt = PL.P.Y - PL.Ground(PL.P.X, PL.P.Z); maxAlt = Math.Max(maxAlt, alt); if (vr == 0 && PL.OnG == 0 && alt > 3) vr = PL.Speed * 3.6f; }
				Check(!PL.Crashed && maxAlt > 30, $"plane: {(onField ? "from a field" : "in the air")} at full throttle it lifted off at {vr:0} km/h and climbed to {maxAlt:0} m ({(PL.Crashed ? PL.Why : "no crash")})");
				PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Stag); PL.Q = new Quaternion(Vector3.Up, 0.3f); PL.P = new Vector3(PL.P.X, PL.Ground(PL.P.X, PL.P.Z) + 400, PL.P.Z); PL.V = PL.Q * new Vector3(60, 0, 0); PL.Gear = 0; PL.GearPos = 0; PL.Brake = 0; PL.ParkBrake = false;
				PL.Thr = 0.7f; PL.Pitch = 0; PL.Roll = 0; for (int i = 0; i < 6000 && !PL.Crashed; i++) PL.Update(0.01f);
				Check(!PL.Crashed && PL.P.Y - PL.Ground(PL.P.X, PL.P.Z) > 50 && PL.Speed > 30, $"plane: hands off with the assists it keeps flying ({PL.Speed * 3.6f:0} km/h, {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up after a minute)");
				// rudder: 1.5 s of full right rudder, then let go; the nose settles without swinging back and forth
				PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Stag); PL.Q = new Quaternion(Vector3.Up, 0.3f); PL.P = new Vector3(PL.P.X, PL.Ground(PL.P.X, PL.P.Z) + 400, PL.P.Z); PL.V = PL.Q * new Vector3(60, 0, 0); PL.Gear = 0; PL.GearPos = 0; PL.Brake = 0; PL.ParkBrake = false;
				PL.Thr = 0.7f; PL.Pitch = 0; PL.Roll = 0; PL.Yaw = 1; for (int i = 0; i < 150; i++) PL.Update(0.01f);
				float yr0 = PL.W.Y; PL.Yaw = 0; int flips = 0; float lastBig = 0, swing = 0;
				for (int i = 0; i < 800 && !PL.Crashed; i++) { PL.Update(0.01f); float w = PL.W.Y; if (MathF.Abs(w) > 0.02f) { if (lastBig != 0 && MathF.Sign(w) != MathF.Sign(lastBig)) { flips++; swing = Math.Max(swing, MathF.Abs(w)); } lastBig = w; } }
				Check(!PL.Crashed && yr0 < -0.05f && flips <= 1 && swing < 0.12f, $"plane: rudder turns it ({yr0:0.00} rad/s) and after letting go the nose settles ({flips} swings, largest back-swing {swing:0.00} rad/s)");
				PL.Yaw = 0; PL.On = false;
			}
			// the Beaver: floats at rest on open water, then takes off from it
			if (World.Plane != null && World.T.Sea != null)
			{
				var PL = World.Plane; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Beaver); bool onWater = PL.K == Plane.Beaver && PL.WaterY(PL.P.X, PL.P.Z) != null;
				{   // face the longest stretch of open water (a take-off run toward the hills was a coin toss)
					float best = -1, ba = 0; for (int q = 0; q < 24; q++) { float an = q / 24f * MathF.Tau; int run = 0; for (float d = 20; d < 2000; d += 20) { if (PL.WaterY(PL.P.X + MathF.Cos(an) * d, PL.P.Z + MathF.Sin(an) * d) == null) break; run++; } if (run > best) { best = run; ba = an; } }
					PL.Q = new Quaternion(Vector3.Up, -ba);
				}
				float y0 = PL.P.Y; for (int i = 0; i < 1000 && !PL.Crashed; i++) PL.Update(0.01f); bool floats = !PL.Crashed && PL.OnWater && MathF.Abs(PL.P.Y - y0) < 1.0f;
				PL.Thr = 1; float maxAlt = 0, vr = 0; for (int i = 0; i < 6000 && !PL.Crashed; i++) { PL.Pitch = PL.Speed > 30 ? 0.3f : 0.12f; PL.Update(0.01f); float alt = PL.P.Y - PL.Ground(PL.P.X, PL.P.Z); maxAlt = Math.Max(maxAlt, alt); if (vr == 0 && !PL.OnWater && alt > 5) vr = PL.Speed * 3.6f; }
				Check(onWater && floats && !PL.Crashed && maxAlt > 25, $"beaver: floats on the water ({(floats ? "steady" : "unsteady")}), took off at {vr:0} km/h and climbed to {maxAlt:0} m ({(PL.Crashed ? PL.Why : "no crash")})");
				PL.On = false; PL.K = Plane.Stag;
			}
			// the CL-415: scoops water skimming the sea; a forest fire grows when left alone and goes out under three full loads (paid)
			if (World.Plane != null && World.T.Sea != null)
			{
				var PL = World.Plane; var FI = World.Fires; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.CL415); bool water0 = PL.WaterY(PL.P.X, PL.P.Z) != null;
				PL.Thr = 1; float maxKg = 0; for (int i = 0; i < 4000 && !PL.Crashed && PL.WaterKg < 520; i++) { PL.Pitch = 0; PL.Update(0.01f); maxKg = Math.Max(maxKg, PL.WaterKg); }
				bool scooped = !PL.Crashed && PL.WaterKg > 500;
				var f = FI.Start(null); float h0 = f?.H ?? 0; int fc0 = f?.Cells.Count ?? 0; for (int i = 0; i < 60; i++) FI.Step(1); bool grew = f != null && f.H > h0 && f.Cells.Count > fc0;
				double fcash0 = World.Money.Cash; int drops = 0;
				if (f != null) for (int k = 0; k < 4 && !f.Done; k++)
					{
						var hot = f.Cells.Values.Where(c => c.St == "burn").OrderByDescending(c => c.Int).FirstOrDefault(); if (hot == null) break;
						float hx = (hot.I + 0.5f) * Fires.Cs, hz = (hot.J + 0.5f) * Fires.Cs, g = PL.Ground(hx, hz); PL.WaterKg = Plane.CL415.WaterCap; PL.OnG = 0;
						var vv = new Vector3(40, 0, 0); float tf = MathF.Sqrt(2 * 40 / 9.81f); PL.P = new Vector3(hx - vv.X * tf * 0.6f, g + 40, hz); PL.V = vv;
						FI.Splash(PL.P, PL.V, Plane.CL415.WaterCap, 1); drops++; FI.Step(0.1f);
					}
				Check(water0 && scooped && grew && f != null && f.Done && World.Money.Cash > fcash0, $"fires: the CL-415 scooped {maxKg:0} L skimming the sea; a fire above {f?.Place} grew ({h0:0.00} → strength, {fc0} → {f?.Cells.Count} cells) and went out after {drops} drops, paid € {Money.F(World.Money.Cash - fcash0)}");
				PL.On = false; PL.K = Plane.Stag; PL.WaterKg = 0;
			}
			// the helicopter: spins up and lifts off on the collective, holds its height at the middle, comes down gently
			if (World.Plane != null)
			{
				var PL = World.Plane; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Heli); float Alt() => PL.P.Y - Plane.HeliCg - PL.Ground(PL.P.X, PL.P.Z);
				PL.Thr = 0.8f; for (int i = 0; i < 1500 && !PL.Crashed; i++) PL.Update(0.01f); float up = Alt();
				PL.Thr = 0.5f; for (int i = 0; i < 400; i++) PL.Update(0.01f); float h0 = Alt(); for (int i = 0; i < 500 && !PL.Crashed; i++) PL.Update(0.01f); float drift = MathF.Abs(Alt() - h0);
				PL.Thr = 0.2f; for (int i = 0; i < 6000 && !PL.Crashed && PL.OnG == 0; i++) PL.Update(0.01f); for (int i = 0; i < 200; i++) PL.Update(0.01f);
				Check(up > 15 && drift < 1.5f && !PL.Crashed && PL.OnG > 0, $"helicopter: lifted to {up:0} m, held its height within {drift:0.0} m, landed gently ({(PL.Crashed ? PL.Why : $"touchdown {PL.TouchV:0.0} m/s")})");
				PL.On = false; PL.K = Plane.Stag;
			}
			// airstrips: two built near villages (ground graded level along the runway), the plane starts on one, cargo loaded there is paid at the other
			if (World.Air != null && World.Villages.List.Count >= 2)
			{
				var AI = World.Air; World.Money.Cash += 200000; var built = new List<string>();
				foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { if (AI.List.Count >= 2) break; var err = AI.Build(v); if (err == null) built.Add(v.Name); }
				if (AI.List.Count >= 2)
				{
					var s1 = AI.List[0]; var s2 = AI.List[1]; float dev = 0;
					for (float u = -280; u <= 280; u += 20) { float x = s1.X + MathF.Cos(s1.H) * u, z = s1.Z + MathF.Sin(s1.H) * u; dev = Math.Max(dev, MathF.Abs(World.T.SampleH(x, z) - (s1.C + s1.M * u))); }
					var PL = World.Plane; PL.Spawn(s1.X, s1.Z, 0); bool onStrip = AI.At(PL.P.X, PL.P.Z) == s1;
					PL.Thr = 0; for (int i = 0; i < 700; i++) { PL.Update(0.01f); AI.Step(PL, 0.01f); }
					bool loaded = AI.Cargo?.from == s1;
					PL.P = new Vector3(s2.X, 0, s2.Z); PL.Q = new Quaternion(Vector3.Up, -s2.H) * new Quaternion(Vector3.Back, 0.19f); PL.Settle(); double cash0 = World.Money.Cash;
					for (int i = 0; i < 700; i++) { PL.Update(0.01f); AI.Step(PL, 0.01f); }
					Check(dev < 0.6f && onStrip && loaded && World.Money.Cash > cash0, $"airstrips: built at {string.Join(", ", built)} (runway within {dev:0.00} m of its line), the plane starts on strip 1, cargo loaded there paid € {Money.F(World.Money.Cash - cash0)} at strip 2");
					// rescue: from the helipad, a supply mission: hook the crate with the winch, fly it to the ring, set it down there (paid)
					var RS = World.Rescue; PL.Spawn(s1.X, s1.Z, 0, Plane.Heli); var pd = PL.Pad(PL.P).Value; var pv = new Vector3(pd.x, World.T.SampleH(pd.x, pd.z), pd.z);
					var offers = RS.Offer(pv); int nOff = offers.Count; string kinds = string.Join(", ", offers.Select(m => m.Type)); var sup = offers.FirstOrDefault(m => m.Type == "supply"); bool hooked = false, paid = false; double rc0 = World.Money.Cash;
					if (sup != null)
					{
						RS.Accept(sup, pv, pd.h); var cr = sup.T.First(t => t.Crate); PL.RotorUp = 1; PL.Thr = 0.5f; PL.P = new Vector3(cr.X, PL.Ground(cr.X, cr.Z) + 12, cr.Z) - PL.Q * Rescue.Hoist + PL.Q * Rescue.Hoist * 0; PL.V = Vector3.Zero; PL.AnDoor = 1;
						RS.WinchDir = -1; for (int i = 0; i < 800 && RS.Load == null; i++) { PL.P = new Vector3(cr.X, PL.P.Y, cr.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.Update(0.01f); RS.Step(0.01f); }
						hooked = RS.Load == cr; RS.WinchDir = 1; for (int i = 0; i < 200; i++) { PL.Update(0.01f); RS.Step(0.01f); } RS.WinchDir = 0;
						PL.P = new Vector3(sup.X, PL.Ground(sup.X, sup.Z) + 14, sup.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.V = Vector3.Zero; RS.Hook = PL.P + PL.Q * Rescue.Hoist + Vector3.Down * (RS.WL + 0.45f); RS.HV = Vector3.Zero;
						RS.WinchDir = -1; for (int i = 0; i < 1500 && RS.M != null; i++) { PL.P = new Vector3(sup.X, PL.P.Y, sup.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.Update(0.01f); RS.Step(0.01f); } RS.WinchDir = 0;
						paid = RS.M == null && World.Money.Cash > rc0;
					}
					Check(nOff >= 2 && hooked && paid, $"rescue: {nOff} missions on offer ({kinds}); the crate hooked {hooked}, set down in the ring at {sup?.Place} and paid € {Money.F(World.Money.Cash - rc0)}");
					PL.On = false; PL.K = Plane.Stag;
					PL.On = false;
				}
				else Check(false, $"airstrips: room for only {AI.List.Count} on this world ({string.Join(", ", built)})");
			}
			// FFT wind waves: stepped on a worker into the water's texture arrays (the web's lake waves)
			{ int w0 = World.Water.WaveSteps; await Frames(20); Check(World.Water.WaveSteps > w0, $"water: FFT waves stepping ({World.Water.WaveSteps - w0} steps in 20 frames)"); }
			// the books and the store: trains' earnings booked, the company's flows and a sample a minute; buying; saved and loaded
			{
				var L = World.Ledger; var tb = L.Books.Values.FirstOrDefault(q => q.Kind == "train" && q.Tot.GetValueOrDefault("inc") > 0); var co = L.Books.GetValueOrDefault("company");
				int n0 = co?.Ser.Count ?? 0; L.Tick(61, Clock.Day + 0.1); bool sampled = co != null && co.Ser.Count == n0 + 1 && co.Ser[^1].ContainsKey("cash");
				var st = World.Store; st.Owned.Clear(); World.Money.Cash += 500000; bool bought = st.Buy("beaver") && !st.Buy("beaver") && st.Has("beaver");
				var d = Saves.FromJson(Saves.ToJson(Capture())); var L2 = new Ledger(); L2.Load(d.Ledger); var st2 = new Store(); st2.Load(d.Owned);
				Check(tb != null && co != null && co.Tot.GetValueOrDefault("inc") > 0 && co.Tot.GetValueOrDefault("exp") > 0 && sampled && bought && st2.Has("beaver") && L2.Books.Count == L.Books.Count,
					$"books: {tb?.Name} earned € {Money.F(tb?.Tot.GetValueOrDefault("inc") ?? 0)} carrying {tb?.Tot.GetValueOrDefault("pax"):0} passengers; company € {Money.F(co?.Tot.GetValueOrDefault("inc") ?? 0)} in, € {Money.F(co?.Tot.GetValueOrDefault("exp") ?? 0)} out; {L.Books.Count} books saved; the Beaver bought once");
			}
			// farmland: fields round the villages; a farm and a sawmill bought; what the stations beside them gather and take; saved and loaded
			{
				var FA = World.Farms; string e1 = "no village", e2 = e1; Village v = null;
				foreach (var q in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { q.Level = Math.Max(q.Level, 1); q.Trans = Math.Max(q.Trans, 100); e1 = FA.FarmOf(q) == null ? FA.Build(q, "farm") : null; if (e1 == null) { v = q; break; } }
				v ??= World.Villages.List[0]; e2 = FA.SawmillOf(v) == null ? FA.Build(v, "sawmill") : null; var fm = FA.FarmOf(v); var sm = FA.SawmillOf(v);
				var gs = fm != null ? FA.Supply(new Vector2(fm.X + 30, fm.Z)) : new(); var ws = sm != null ? FA.Supply(new Vector2(sm.X + 30, sm.Z)) : new();
				var d = Saves.FromJson(Saves.ToJson(Capture())); bool again = FA.Build(v, "farm") != null;
				Check(FA.Fields.Count > 0 && fm != null && sm != null && gs.GetValueOrDefault("grain") > 0 && ws.GetValueOrDefault("wood") > 0 && again && d.Farms?.Count == FA.Sites.Count && FA.Accepts(new Vector2(v.X, v.Z), "produce"),
					$"farms: {FA.Fields.Count} fields, {FA.Animals.Count} animals; farm for {v.Name} ({e1 ?? "built"}), sawmill ({e2 ?? "built"}); grain {gs.GetValueOrDefault("grain"):0.00}/s, timber {ws.GetValueOrDefault("wood"):0.00}/s at their stations; {d.Farms?.Count} sites saved");
			}
			// the gamepad (Steam Deck): Start opens the menu, B closes it, View opens the build tool and back, the left stick pans, a sheet's first control takes the focus
			{
				void PadB(JoyButton jb) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = true, Device = 0 }); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = false, Device = 0 }); }
				ui.CloseSheet(); if (Builder.Active) CloseBuild(); var sp0 = Clock.Speed; await Frames(2);
				PadB(JoyButton.Start); await Frames(3); bool menu = ui.SheetOpen; bool focus = GetViewport().GuiGetFocusOwner() != null;
				PadB(JoyButton.B); await Frames(3); bool closed = !ui.SheetOpen;
				PadB(JoyButton.Back); await Frames(3); bool build = Builder.Active; PadB(JoyButton.Back); await Frames(3); bool unbuilt = !Builder.Active;
				var t0p = Cam.Target; Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 1, Device = 0 }); await Frames(20);
				Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0, Device = 0 }); float moved = new Vector2(Cam.Target.X - t0p.X, Cam.Target.Z - t0p.Z).Length();
				Clock.Speed = sp0; Pad.Active = false;
				Check(menu && focus && closed && build && unbuilt && moved > 1, $"pad: Start opens the menu (focus {focus}), B closes it {closed}, View opens and closes building {build}/{unbuilt}, the left stick panned {moved:0} m");
			}
			// the developer tools (on the Mac): a problem marked in the middle of the screen makes a report with the game, the spot and a note
			if (Dev != null)
			{
				Cam.Target = new Vector3(World.T.W / 2, World.T.SampleH(World.T.W / 2, World.T.W / 2), World.T.W / 2); Cam.Dist = 120; Cam.Pitch = 0.6f; await Frames(3);
				var vs = GetViewport().GetVisibleRect().Size; string rd = Dev.ScriptedMark(vs / 2, "self-test mark");
				var mk = FileAccess.GetFileAsString(rd + "/mark.json"); bool ok = FileAccess.FileExists(rd + "/save.json") && FileAccess.FileExists(rd + "/note.md") && mk.Contains("self-test mark") && !mk.Contains("\"point\": null");
				Check(ok, $"dev tools: a marked problem makes a report ({rd.Split('/').Last()})");
				if (ok) { foreach (var f in DirAccess.GetFilesAt(rd)) DirAccess.RemoveAbsolute(rd + "/" + f); DirAccess.RemoveAbsolute(rd); }
			}
			await Frames(5);
			GD.Print(fails == 0 ? "SELFTEST OK" : $"SELFTEST FAILED: {fails} checks");
			Quit(fails == 0 ? 0 : 1);
		}
		catch (Exception e) { GD.PrintErr("SELFTEST FAILED: " + e); Quit(1); }
	}

	async System.Threading.Tasks.Task BuildScenario(string kind)
	{
		ui.Visible = true; ShowHudForShot(); await Frames(3);
		if (kind == "webmodels")
		{
			// the web version's models (tools/export-models.js) in two rows on the ground in front of the camera: buildings behind, vehicles in front
			var c = Cam.Target; var holder = new Node3D { Name = "WebModelsShow" }; World.AddChild(holder);
			Props.RemoveWhere(new Rect2(c.X - 110, c.Z - 50, 220, 80), _ => true);
			string[] bld = { "cottage", "shop", "farmhouse", "tavern", "church", "station" }, veh = { "loco01", "tender01", "coachRed", "coachGreen", "hopper", "plane_body", "heli_body" };
			int placed = 0, tris = 0;
			void Put(Node3D n, float x, float z) { if (n == null) return; float y = TrackGeo.Ground0(c.X + x, c.Z + z); n.Position = new Vector3(c.X + x, y, c.Z + z); holder.AddChild(n); placed++; }
			for (int i = 0; i < bld.Length; i++) { Put(WebModels.Building(bld[i], Transform3D.Identity, 0.3f + 0.1f * i), (i - 2.5f) * 26, -22); tris += WebModels.Get(bld[i] + "@0")?.Tris ?? 0; }
			float vx = -48;
			foreach (var v in veh) { var m = WebModels.Get(v); if (m == null) continue; float w = m.Box.Size.X; Put(WebModels.Place(v, Transform3D.Identity, new Color(0, 0.0f, 0.6f, 0)), vx + w / 2 - m.Box.GetCenter().X, 4); vx += w + 3; tris += m.Tris; }
			Log.Info($"web models: {placed} placed, {tris} triangles at full detail");
			await Frames(30); return;
		}
		if (kind == "water" || kind == "sea")
		{
			// water close up, like the web's reference pictures: low over the deepest lake water (or the sea), looking across it
			var T = World.T; Vector3 best = default; float bd = -1;
			for (int j = 8; j < T.N - 8; j += 4) for (int i = 8; i < T.N - 8; i += 4)
			{
				float x = (i + 0.5f) * T.cs, z = (j + 0.5f) * T.cs; var w = T.SampleWater(x, z); if (w.presence <= 0) continue;
				bool sea = T.Sea is float sl && MathF.Abs(w.surface - sl) < 0.5f; if (sea != (kind == "sea")) continue;
				float dep = w.surface - T.SampleH(x, z); if (dep > bd) { bd = dep; best = new Vector3(x, w.surface, z); }
			}
			if (bd < 0) { Log.Warn($"{kind} scenario: no such water"); return; }
			Cam.Follow = null; Cam.Target = best; Cam.Dist = 40; Cam.Pitch = 0.15f; Log.Info($"{kind} scenario: {bd:0.0} m deep at {best}");
			await Frames(30); return;
		}
		if (kind == "fire")
		{
			// a forest fire burning for a while, the CL-415 flying toward it, seen from beside it
			ui.Visible = true; ui.Fly(Plane.CL415); var PL = World.Plane; var f = World.Fires.Start(null); if (f == null) { Log.Warn("fire scenario: no wood"); return; }
			for (int i = 0; i < 120; i++) World.Fires.Step(1);
			var dir = new Vector3(1, 0, 0.3f).Normalized(); PL.P = new Vector3(f.X, PL.Ground(f.X, f.Z) + 70, f.Z) - dir * 300; PL.Q = new Quaternion(Vector3.Up, -MathF.Atan2(dir.Z, dir.X)); PL.V = dir * 55; PL.Gear = 0; PL.GearPos = 0; PL.Thr = 0.7f; PL.WaterKg = 6137;
			ui.PlaneCamera("free"); Clock.Speed = 1; for (int i = 0; i < 3; i++) await Frames(10); Cam.Dist = 90; Cam.Pitch = 0.2f; Cam.Yaw = MathF.Atan2(dir.X, dir.Z) + 2.4f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"fire scenario: fire above {f.Place}, {f.Cells.Count} cells, strength {f.H:0.00}"); return;
		}
		if (kind == "rescue")
		{
			// a hiker mission: the helicopter hovering over the slope with the hook down, the smoke over the site
			World.Money.Cash += 200000; foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) if (World.Air.Build(v) == null) break;
			ui.Visible = true; ui.Fly(Plane.Heli); var PL = World.Plane; var RS = World.Rescue; var pd = PL.Pad(PL.P); if (pd == null) { Log.Warn("rescue scenario: no helipad"); return; }
			var pv = new Vector3(pd.Value.x, World.T.SampleH(pd.Value.x, pd.Value.z), pd.Value.z); var hk = RS.Offer(pv).FirstOrDefault(m => m.Type == "hiker"); if (hk == null) { Log.Warn("rescue scenario: no hiker"); return; }
			RS.Accept(hk, pv, pd.Value.h); PL.RotorUp = 1; PL.Thr = 0.5f; PL.P = new Vector3(hk.X - 6, PL.Ground(hk.X, hk.Z) + 16, hk.Z); PL.V = Vector3.Zero; PL.AnDoor = 1; RS.WL = 10; RS.DoorLatched = true; Clock.Speed = 1;
			ui.PlaneCamera("free"); for (int i = 0; i < 4; i++) await Frames(10); Cam.Dist = 40; Cam.Pitch = 0.25f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"rescue scenario: {Rescue.Title(hk)}"); return;
		}
		if (kind == "heli")
		{
			// the rescue helicopter hovering 12 m up beside the chase camera
			ui.Visible = true; ui.Fly(Plane.Heli); var PL = World.Plane; PL.RotorUp = 1; PL.P += Vector3.Up * 12; PL.Thr = 0.5f; Clock.Speed = 1;
			for (int i = 0; i < 12; i++) await Frames(10);
			Log.Info($"heli scenario: {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up, crashed {PL.Crashed}"); return;
		}
		if (kind == "beaver")
		{
			// the Beaver on the water, taxiing, seen from the chase camera
			ui.Visible = true; ui.Fly(Plane.Beaver); var PL = World.Plane; PL.Thr = 0.3f; Clock.Speed = 1;
			for (int i = 0; i < 12; i++) await Frames(10);
			Log.Info($"beaver scenario: on the water {PL.OnWater}, {PL.Speed * 3.6f:0} km/h"); return;
		}
		if (kind == "airstrip")
		{
			// an airstrip built at a village, the Staggerwing on its runway, seen from the side
			World.Money.Cash += 200000; string err = "no village"; foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { err = World.Air.Build(v); if (err == null) break; }
			if (World.Air.List.Count == 0) { Log.Warn("airstrip scenario: " + err); return; }
			var s1 = World.Air.List[0]; ui.Visible = true; ui.Fly(); ui.PlaneCamera("free"); if (OS.GetCmdlineUserArgs().Contains("--top")) ui.Visible = false;
			Cam.Dist = 70; Cam.Pitch = 0.32f; Cam.Yaw = -s1.H + 2.2f; if (OS.GetCmdlineUserArgs().Contains("--top")) { Cam.Target = new Vector3(s1.X, s1.C, s1.Z); Cam.Dist = 700; Cam.Pitch = 1.3f; }
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"airstrip scenario: strip {s1.N} at {s1.V?.Name}; view nodes {World.AirView.GetChildCount()}; ground at centre {World.T.SampleH(s1.X, s1.Z):0.00} vs line {s1.C:0.00}; ends {World.T.SampleH(s1.X + MathF.Cos(s1.H) * 280, s1.Z + MathF.Sin(s1.H) * 280):0.00}/{s1.C + s1.M * 280:0.00}"); return;
		}
		if (kind == "plane")
		{
			// the Staggerwing in the air over the land, the chase camera behind it, gear up
			ui.Visible = true; ui.Fly(); var PL = World.Plane; if (PL.OnG > 0) { PL.P += Vector3.Up * 120; PL.V = PL.Q * new Vector3(55, 0, 0); }
			PL.Gear = 0; PL.Thr = 0.75f; Clock.Speed = 1; for (int i = 0; i < 10; i++) await Frames(10);
			Log.Info($"plane scenario: {PL.Speed * 3.6f:0} km/h, {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up, crashed {PL.Crashed}"); return;
		}
		if (kind == "boat")
		{
			// at the helm of a fishing boat 150 m off its harbour, under way, the chase camera behind it
			var FI = World.Fishing; var hb = World.Coast.H.FirstOrDefault(); if (hb == null || FI == null) { Log.Warn("boat scenario: no harbour"); return; }
			ui.Visible = true; ui.TakeBoat(hb); var bt = FI.Drv; if (bt == null) return;
			var gr = FI.G.OrderBy(g => new Vector2(g.X - hb.X, g.Z - hb.Z).Length()).FirstOrDefault(); if (gr != null) { bt.X = gr.X; bt.Z = gr.Z; } bt.Hd = 0.5f;   // out on the fishing ground (open water) FI.Of(bt).V = 6; FI.InThr = 0.7f; Clock.Speed = 1;
			for (int i = 0; i < 12; i++) await Frames(10);
			Log.Info($"boat scenario: {FI.Hud()}"); return;
		}
		if (kind == "harbour" || kind == "lighthouse" || kind == "whale")
		{
			// the coast: a fishing harbour with its boats and gulls / a lighthouse (at night with --time=21: its beam) / whales and dolphins at sea
			var CO = World.Coast; Vector3 at; float dist = 60, pitch = 0.28f;
			if (kind == "harbour" && CO.H.Count > 0) { var h = CO.H[0]; at = new Vector3(h.X + MathF.Cos(h.Rot) * 14, World.T.Sea.Value, h.Z + MathF.Sin(h.Rot) * 14); }
			else if (kind == "lighthouse" && CO.L.Count > 0) { var l = CO.L[0]; at = new Vector3(l.X, l.Y + 8, l.Z); dist = 140; pitch = 0.18f; Cam.Yaw = -l.Rot + 2.2f; }
			else if (CO.Whales.Count > 0) { var w = CO.Whales[0]; w.St = "surface"; w.T = 30; w.Y = -0.85f; at = new Vector3(w.X, World.T.Sea.Value, w.Z); dist = 45; pitch = 0.22f; if (CO.Pods.Count > 0) { CO.Pods[0].X = w.X + 25; CO.Pods[0].Z = w.Z + 10; } }
			else { Log.Warn($"{kind} scenario: nothing on this coast"); return; }
			Cam.Follow = null; Cam.Target = at; Cam.Dist = dist; Cam.Pitch = pitch;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"{kind} scenario: {CO.L.Count} lighthouses, {CO.H.Count} harbours ({CO.H.Sum(h => h.Boats.Count)} boats), {CO.Gulls.Count} gulls, {CO.Whales.Count} whales, {World.CoastView.Drawn} drawn"); return;
		}
		if (kind == "wild")
		{
			// a herd of deer at the edge of a wood (with a stag when there is one), seen from close by
			var WL = World.Wild; var a0 = WL.L.Where(q => q.K == "deer").OrderByDescending(q => q.Stag).FirstOrDefault() ?? WL.L.FirstOrDefault();
			if (a0 == null) { Log.Warn("wild scenario: no animals"); return; }
			Cam.Follow = null; Cam.Target = new Vector3(a0.Hx, World.T.SampleH(a0.Hx, a0.Hz) + 1, a0.Hz); Cam.Dist = 16; Cam.Pitch = 0.3f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"wild scenario: {WL.L.Count} animals, {WL.Flocks.Count} flocks, {World.WildView.Drawn} drawn"); return;
		}
		if (kind == "grass")
		{
			// low over the tall grass: the densest spot within 400 m of the biggest village, looking across it
			var v = World.Villages.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault(); var c = v != null ? new Vector2(v.X, v.Z) : new Vector2(World.T.W / 2, World.T.W / 2);
			Vector2 best = c; float bd = -1; var rng = new Random(5);
			for (int i = 0; i < 4000; i++) { var p = c + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 800; float d = World.Grass.Dens(p.X, p.Y); if (d > bd) { bd = d; best = p; } }
			Cam.Follow = null; Cam.Target = new Vector3(best.X, World.T.SampleH(best.X, best.Y) + 0.5f, best.Y); Cam.Dist = 9; Cam.Pitch = 0.16f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"grass scenario: density {bd:0.00} at {best}, {World.Grass.Shown} tufts within {World.Grass.Radius:0} m"); return;
		}
		if (kind == "people")
		{
			// the biggest village's square close up with its people out (strollers, a few minutes of game time) and its lamps;
			// with --time=20.6 at dusk: lamps and windows lit
			var VL = World.Villages; var v = VL.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault();
			if (v == null) { Log.Warn("people scenario: no villages"); return; }
			var c = v.Plaza is Vector3 pz ? new Vector2(pz.X, pz.Y) : new Vector2(v.X, v.Z);
			World.People.Night = () => 0; for (int i = 0; i < 1500; i++) World.People.Step(0.1f); World.People.Night = () => Sky.Night;
			Cam.Follow = null; Cam.Target = new Vector3(c.X, World.T.SampleH(c.X, c.Y), c.Y); Cam.Dist = 55; Cam.Pitch = 0.42f;
			Log.Info($"people scenario: {v.Name}, {World.People.Count(WState.Stroll)} strolling, {World.VillagesView.LampCount} lamps");
			Clock.Speed = 1; await Frames(40); Log.Info($"people scenario: {World.PeopleView.Drawn} figures drawn, {World.Grass?.Shown} grass tufts within {World.Grass?.Radius:0} m"); return;
		}
		if (kind == "farm")
		{
			// the farm (or with --site=sawmill the sawmill) bought for the biggest village, seen at an angle from above
			bool saw = OS.GetCmdlineUserArgs().Contains("--site=sawmill"); var FA = World.Farms; string err = "no village"; Farms.Site s1 = null;
			foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { v.Level = Math.Max(v.Level, 1); v.Trans = Math.Max(v.Trans, 100); err = FA.Build(v, saw ? "sawmill" : "farm"); if (err == null) { s1 = FA.Sites[^1]; break; } }
			if (s1 == null) { Log.Warn("farm scenario: " + err); return; }
			Cam.Follow = null; Cam.Target = new Vector3(s1.X, s1.Y, s1.Z); Cam.Dist = 75; Cam.Pitch = 0.5f; Cam.Yaw = s1.Rot + 0.8f; Clock.Speed = 0;
			for (int i = 0; i < 4; i++) await Frames(10);
			Log.Info($"farm scenario: {s1.Kind} for {s1.V.Name} at {s1.X:0},{s1.Z:0}; {FA.Fields.Count} fields, {FA.Animals.Count} animals"); return;
		}
		if (kind == "village")
		{
			// the biggest village from above at an angle, with houses going up (growth points given, a few minutes of game time)
			var VL = World.Villages; var v = VL.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault();
			if (v == null) { Log.Warn("village scenario: no villages"); return; }
			VL.AddGrowth(v, 140); for (int i = 0; i < 1200; i++) VL.Step(0.1);
			Cam.Follow = null; Cam.Target = new Vector3(v.X, World.T.SampleH(v.X, v.Z), v.Z); Cam.Dist = 150; Cam.Pitch = 0.55f;
			Log.Info($"village scenario: {v.Name} ({v.Plan}), {v.Houses.Count(h => !h.Gone)} houses, {VL.Building.Count} building sites, level {v.Level}");
			Clock.Speed = 0; await Frames(30); return;
		}
		OpenBuild(); var b = Builder; var mid = GetViewport().GetVisibleRect().Size / 2;
		b.ToggleNewLine(); b.Tap(mid);
		foreach (var d in new[] { 0, 1, 1, 0, -1, 0 }) { b.SetDir(d); b.Confirm(); }
		b.SetDir(-2);
		if (kind == "draw")
		{
			b.SetTool(BuildTool.Mode.Draw);
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last(); var pts = new List<Vector2>(); var p = new Vector2(e.X, e.Z); float h = e.H;
			for (int i = 0; i < 90; i++) { h += MathF.Sin(i * 0.07f) * 0.035f; p += new Vector2(MathF.Cos(h), MathF.Sin(h)) * 4; pts.Add(p); }
			b.TestStroke(pts, e);
		}
		else if (kind == "route")
		{
			b.SetTool(BuildTool.Mode.Route); await Frames(2);
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last();
			b.Tap(Cam.Unproject(new Vector3(e.X, e.Y, e.Z)));
			var dir = new Vector2(MathF.Cos(e.H), MathF.Sin(e.H)).Rotated(0.5f); var t = new Vector2(e.X, e.Z) + dir * 600;
			b.RtB = new Route.End { X = t.X, Z = t.Y, Y = TrackGeo.Ground0(t.X, t.Y) + TrackGeo.FormationDrop }; b.RunRoute();
			while (b.Busy) await Frames(5);
		}
		else if (kind == "station" || kind == "grand" || kind == "trains" || kind == "hillstation")
		{
			// flat land near the view (hillstation: a hillside, ~15 m across the footprint, to see the cutting and banks): a 140 m line there, a station on it
			var T = World.T; var c = Cam.Target; Vector2 best = default; float bh = 0, bs = 1e9f;
			bool hillK = kind == "hillstation";
			for (float r = 0; r < 2000 && bs > (hillK ? 1.5f : 2.5f); r += 40)
				for (int k = 0; k < Math.Max(1, (int)(r / 20)); k++)
				{
					float a = k * Mathf.Tau / Math.Max(1, (int)(r / 20)); var p = new Vector2(c.X, c.Z) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
					for (int hi = 0; hi < 4; hi++)
					{
						float h = hi * Mathf.Pi / 4; var f = new Vector2(MathF.Cos(h), MathF.Sin(h)); var sd = new Vector2(-f.Y, f.X); float lo = 1e9f, up = -1e9f; bool wet = false;
						for (float u = -70; u <= 70; u += 14) foreach (float v in new[] { -18f, 0, 18 })
							{
								var w = p + f * u + sd * v; if (w.X < 100 || w.Y < 100 || w.X > T.W - 100 || w.Y > T.W - 100) { wet = true; continue; }
								float g = TrackGeo.Ground0(w.X, w.Y); lo = Math.Min(lo, g); up = Math.Max(up, g); if (TrackGeo.Water0(w.X, w.Y).presence > 0 || g < (T.Sea ?? -1e9f) + 2) wet = true;
							}
						float sc = hillK ? MathF.Abs(up - lo - 15) : up - lo; if (!wet && sc < bs) { bs = sc; best = p; bh = h; }
					}
				}
			var d0 = new Vector2(MathF.Cos(bh), MathF.Sin(bh)); var a0 = best - d0 * 70;
			var st0 = new BuildStart { X = a0.X, Z = a0.Y, Y = TrackGeo.Ground0(a0.X, a0.Y) + TrackGeo.FormationDrop, H = bh };
			var pl = Planner.Make(st0, new List<Piece> { Planner.PieceGeom(st0, 0, 140) }, null, ProfileMode.Follow);
			World.Net.AddPieces(null, pl.Pieces); var sg = World.Net.Segs.Last();
			Log.Info($"station scenario: flat place {bs:0.0} m, line {pl.Msg}");
			Cam.Goal = null; Cam.Target = new Vector3(best.X, TrackGeo.Ground0(best.X, best.Y), best.Y); await Frames(5);
			b.SetTool(BuildTool.Mode.Station); await Frames(2);
			var q = TrackGeo.Point(sg, sg.L * 0.5f); b.Tap(Cam.Unproject(new Vector3(q.x, TrackGeo.Y(sg, sg.L * 0.5f), q.z)));
			if (kind == "grand") b.StationGrand();
			Log.Info($"station ghost: {b.Info}"); b.Confirm(); await Frames(10);
			if (kind == "grand" && World.Net.Stations.Count > 0) { b.StationTwin(); Log.Info($"second track: {b.Info}"); await Frames(10); }
			if (World.Net.Stations.Count > 0)
			{
				var f = World.Net.StationFrame(World.Net.Stations.First()).Value; Cam.Target = f * new Vector3(kind == "grand" ? 4 : -2, 3, kind == "grand" ? 0 : 6);
				// --at=x,y,z: look at that point of the station frame instead (e.g. the roof)
				var at = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--at="))?.Substring(5).Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
				if (at?.Length == 3) Cam.Target = f * new Vector3(at[0], at[1], at[2]);
				Cam.Yaw = MathF.Atan2(-f.Basis.Z.X, -f.Basis.Z.Z) + 0.6f;   // from the far side of the track, a little along it
				if (kind == "trains")
				{
					// a steam train arriving: put it on the line, let it run until it stands at the platform, look at the loco
					b.Close(); var s0 = World.Net.SegById(World.Net.Stations.First().Seg); var q0 = TrackGeo.Point(s0, 3);
					var tr = World.Trains.Add(new Vector3(q0.x, 0, q0.z), 3);
					for (int i = 0; i < 3000 && tr != null && !tr.Status.StartsWith("At "); i++) { World.Trains.Step(0.1); if (i % 100 == 0) Log.Info($"train scenario {i / 10} s: {tr.Status}, {tr.Kmh:0} km/h, rev {tr.Rev}, head {tr.Head.Sid}/{tr.Head.T:0}"); }
					for (int i = 0; i < 40 && tr != null; i++) World.Trains.Step(0.1);
					if (tr != null) { tr.Throttle = 0.6f; Cam.Target = tr.Pose[0].Origin + Vector3.Up * 2; Cam.Dist = 55; Cam.Pitch = 0.8f; Cam.Yaw = MathF.Atan2(-tr.Pose[0].Basis.Z.X, -tr.Pose[0].Basis.Z.Z) - 0.5f; Log.Info($"train scenario: {tr.Status}"); ui.ShowCard(tr); }
					Clock.Speed = 1; await Frames(60); Clock.Speed = 0;
				}
			}
			await Frames(30);
		}
		else if (kind == "bridges")
		{
			// six level lines side by side, 10 m above the highest ground along them, one in each bridge style
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last(); var f = new Vector2(MathF.Cos(e.H), MathF.Sin(e.H)); var side = new Vector2(-f.Y, f.X);
			var c0 = new Vector2(e.X, e.Z) + f * 60;
			for (int k = 0; k < 6; k++)
			{
				var c = c0 + side * (k - 2.5f) * 22; float y = 0; for (int i = 0; i <= 18; i++) { var w = c + f * i * 5; y = MathF.Max(y, TrackGeo.Ground0(w.X, w.Y) + 10); }
				var st = new BuildStart { X = c.X, Z = c.Y, Y = y, H = e.H };
				RailSettings.BridgeType = k;
				var pl = Planner.Make(st, new List<Piece> { Planner.PieceGeom(st, 0, 90) }, null, ProfileMode.Fixed, 0);
				World.Net.AddPieces(null, pl.Pieces); Log.Info($"bridge style {k}: {pl.Msg}");
			}
			RailSettings.BridgeType = 0; b.Discard(); await Frames(30);
			var cc = c0 + f * 45; Cam.Goal = null; Cam.Target = new Vector3(cc.X, TrackGeo.Ground0(cc.X, cc.Y) + 6, cc.Y);
		}
		else if (kind == "junction" || kind == "signals")
		{
			var s0 = World.Net.Segs[0]; var q = TrackGeo.Point(s0, s0.L * 0.6f); await Frames(2);
			b.ToggleBranch(); b.Tap(Cam.Unproject(new Vector3(q.x, TrackGeo.Y(s0, s0.L * 0.6f), q.z))); b.SetDir(-2);
			if (kind == "signals")
			{
				// build the branch, put a signal on each of the three tracks near the junction, throw the points to the branch
				b.Confirm(); await Frames(2);
				if (!World.Net.Junctions().Any())
				{   // the tapped branch was refused here: split the piece and branch off directly
					var net = World.Net; var jn0 = net.Split(s0, s0.L * 0.6f);
					var jp = Planner.Pieces(net, new BuildStart { Node = jn0, X = jn0.X, Z = jn0.Z, Y = jn0.Y, H = jn0.H, G = jn0.G }, 2, 30, ProfileMode.Follow, 0);
					net.AddPieces(jn0, jp.Pieces, jp.Snap);
				}
				b.SetTool(BuildTool.Mode.Signal);
				var jn = World.Net.Junctions().First(); var J = World.Net.Junction(jn.Id);
				Cam.Goal = null; Cam.Target = new Vector3(jn.X, jn.Y, jn.Z); Cam.Dist = 40; Cam.Pitch = 0.45f; await Frames(2);   // (the taps use this view; the picture is closer, below)
				foreach (var sg in new[] { J.Trunk, J.Branches[0], J.Branches[1] })
				{
					bool fromA = sg.A == jn.Id; var a = World.Net.Advance(sg, fromA ? 0 : sg.L, fromA ? 1 : -1, 22);
					var p = TrackGeo.Point(a.seg, a.t); b.SignalTap(new Vector3(p.x, TrackGeo.Y(a.seg, a.t), p.z));
				}
				if (World.Net.Junction(jn.Id).Branches[jn.Sw] == J.Branches[0]) b.SignalTap(new Vector3(jn.X, jn.Y, jn.Z));
				Log.Info($"signals scenario: {World.Net.Signals.Count} signals, {World.SignalsView.Count} drawn, points {jn.Sw}; {b.Info}");
				Cam.Yaw = MathF.Atan2(-MathF.Cos(J.Trunk.H0), -MathF.Sin(J.Trunk.H0)); Cam.Dist = 16; Cam.Pitch = 1.15f;
				{ var tb = J.Branches.OrderBy(x => TrackView.Turns(x, World.Net).Any(u => u.Div) ? 1 : 0).First(); int te = tb.A == jn.Id ? 0 : 1; var pc = TrackGeo.Point(tb, TrackView.AtD(tb, te, Math.Min(5, tb.L))); Cam.Target = new Vector3(pc.x, jn.Y, pc.z); }
			}
		}
		await Frames(20);
		Log.Info($"build scenario: {World.Net.Segs.Count} pieces ({string.Join(",", World.Net.Segs.Select(q => $"{q.Id}:{q.L:0}{(q.Spans != null ? "*" : "")}"))}), drawn {World.Rails.Shown} ({World.Rails.ShownIds}), jobs {Jobs.Pending}");
	}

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
		var sh = args.FirstOrDefault(x => x.StartsWith("--sheet="));   // a menu sheet in the picture
		if (sh != null) { ui.Visible = true; switch (sh[8..]) { case "menu": ui.ShowGameMenu(); break; case "settings": ui.ShowSettings(null); break; case "load": ui.ShowLoad(null); break; case "new": ui.ShowNewGame(); break; case "stats": ui.ShowStats(); break; case "store": ui.ShowStore(); break; case "messages": ui.ShowMessages(); break; case "main": ui.ShowMainMenu(); break; case "log": ui.ShowLog(null); break; case "crash": ui.ShowCrashNotice(() => { }); break; } }
		var pl = args.FirstOrDefault(x => x.StartsWith("--play="));   // --play=rail[,sheet.png]: a scripted play-through with checks (Main.Play.cs)
		if (pl != null) { var pq = pl[7..].Split(','); if (pq[0] == "rail") await PlayRail(pq.Length > 1 ? pq[1] : null); Quit(playFails == 0 ? 0 : 1); return; }
		var bn = args.FirstOrDefault(x => x == "--bench" || x.StartsWith("--bench="));   // --bench[=<csv>]: frame times while the camera zooms and flies (vsync off)
		if (bn != null) { await Bench(bn.Length > 8 ? bn[8..] : null); Quit(0); return; }
		var mkArg = args.FirstOrDefault(x => x.StartsWith("--mark="));   // --mark=<note>: a dev report of the screen's middle after the scenario
		if (mkArg != null && Dev != null) { ui.Visible = false; await Frames(30); GD.Print("report: " + Dev.ScriptedMark(GetViewport().GetVisibleRect().Size / 2, mkArg[7..])); Quit(0); return; }
		var frArg = args.FirstOrDefault(x => x.StartsWith("--frames="));   // --frames=<dir>,<n>,<every>: n frames, one every <every> frames, the clock running (to see things move)
		if (frArg != null)
		{
			var q = frArg[9..].Split(','); string dir = q[0]; int n = int.Parse(q[1]), ev = q.Length > 2 ? int.Parse(q[2]) : 2; DirAccess.MakeDirRecursiveAbsolute(dir); ui.Visible = false; Clock.Speed = 1;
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
