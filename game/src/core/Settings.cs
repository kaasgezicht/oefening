using Godot;
using System;
using System.Text.Json;

namespace Trein;

// Player settings, kept in user://settings.json. Quality picks a preset for the drawing settings below it; changing one of
// those by hand makes it "custom".
public class SettingsData
{
	public string Quality { get; set; } = "medium";     // low, medium, high, custom
	public float RenderScale { get; set; } = 0.67f;      // of the screen (FSR on desktop, bilinear on the phone)
	public bool Shadows { get; set; } = true;
	public float ShadowDistance { get; set; } = 260f;
	public float TreeDistance { get; set; } = 3000f;     // trees and rocks drawn up to
	public float Detail { get; set; } = 1f;              // detailed models further away (×)
	public bool Clouds { get; set; } = true;
	public float Mist { get; set; } = 0;                 // mist low over land and water, 0..1.5 (a file from before 13L: none)
	public bool LowClouds { get; set; } = false;         // clouds round the peaks and in the valleys (with the realistic ones)
	public bool RealClouds { get; set; } = false;        // shapes from 3D noise (a file from before 13I: the clouds stay as they were)
	public bool VolClouds { get; set; } = true;   // raymarched clouds (else the simple puffs)
	// Settings → Speed (core/Speed.cs). Everything here is the full picture of before, so a settings file without them keeps what it had
	public int CloudSteps { get; set; } = 0;             // steps along each ray through the clouds (0: not chosen yet, follows the quality)
	public bool CloudHalf { get; set; } = false;         // the clouds drawn at half size and stretched
	public bool WaterSimple { get; set; } = false;       // one wave layer less, coarser, fewer steps a second, no foam that stays
	public int PlantShadows { get; set; } = 2;           // 0 none, 1 near, 2 all
	public float HouseDetail { get; set; } = 1f;         // detailed houses further away (×)
	public int Life { get; set; } = 2;                   // animals and people drawn: 0 few, 1 half, 2 all
	public bool FxHalf { get; set; } = false;            // half the smoke, spray and rain
	public int Msaa { get; set; } = 2;                   // 0, 2, 4 (not with FSR 2)
	public int FpsCap { get; set; } = 0;                 // pictures a second at most (0: no limit)
	public bool VSync { get; set; } = true;
	public bool FullScreen { get; set; } = false;
	public int AutoRes { get; set; } = 0;                // draws smaller to keep this many pictures a second (0: off)
	public int TallGrass { get; set; } = 2;              // 0 off, 1 low, 2 medium, 3 high (radius and density)
	public float TextSize { get; set; } = 1f;
	public bool ShowPerf { get; set; } = false;          // the performance line under the top bar
	public bool Music { get; set; } = false;
	public float Volume { get; set; } = 0.8f;
	public bool MusicOn { get; set; } = true;          // the music player (core/Audio.Music.cs)
	public bool MusicList { get; set; } = false;       // just the list, one after another (else what fits the moment, with pauses)
	public bool MusicShuffle { get; set; } = true; public System.Collections.Generic.List<string> MusicOff { get; set; } = new();   // the songs that are never played
	public float MusicVolume { get; set; } = 0.55f;
	public float AmbVolume { get; set; } = 0.8f;       // the sound of the world (birds, wind, rain, water)
	public bool Tides { get; set; } = false;             // the sea rises and falls twice a day
	public int SeaMonsters { get; set; } = 1;             // 0: they only swim by, 1: under water they hunt, 2: and while you fish
	public int Fright { get; set; } = 1;                  // 0: gentle (more warning, half the harm)
	public bool TrainWay { get; set; } = true;           // the way of the train whose card is open, drawn on the track
	public bool SonarWater { get; set; }                 // the sonar's points also in the water round the boat (user, 24 Dec: off for everyone; the sonar's own screen always has them)
	public float BoatSway { get; set; } = 0.6f;          // how much the bridge view leans with the boat (0: steady)
	public bool ShowFps { get; set; } = false;
	public bool PayFloat { get; set; } = true;           // what a train earns floats up from the station
	public bool PayCoin { get; set; } = true;            // … with a soft coin
	public bool SoundFx { get; set; } = true;            // train sounds
	public bool EvenTrack { get; set; } = false;         // drawn and routed track: one even grade (else along the ground)
	public bool Derail { get; set; } = false;            // too fast in a curve by hand: off the rails
	public bool GuideSeen { get; set; } = false;         // the first steps were done or put away: later new games start without them
	public string HintsSeen { get; set; } = "";          // boat, plane, heli: steered once, the hint was shown
	public float DerailAccel { get; set; } = 3;          // how much sideways m/s² the curves take (1..8)
	public int SkipBuild { get; set; }   // an update that did not get going: not offered by itself again
	public bool RoughWeather { get; set; } = false;      // storms shake aircraft, trains go slower in thick mist (step 13M)
	public bool EngineWear { get; set; } = false;        // engines wear and are serviced at a depot (rail/Service.cs)
	public bool DepotAuto { get; set; } = true;          // ... and go there by themselves when worn
	public bool TrackWear { get; set; } = false;         // trains wear the track (repair costs money)
	// town badges (render/VillageView.Badge)
	public bool TownNames { get; set; } = true;
	public bool? StationNames { get; set; }                // names over the stations (null: a file from before it: off, as it looked)
	public float TownLabelSize { get; set; } = 0.55f;     // × the old size (it was too big)
	public float TownLabelRange { get; set; } = 2500f;    // shown up to (m)
	public bool TownShowLevel { get; set; } = true;       // hamlet, village, town
	public bool TownShowHouses { get; set; } = false;
	public bool TownShowGrowth { get; set; } = false;     // growth points toward the next level
	public bool TownShowRiders { get; set; } = false;     // people carried by train
	// lighting (Settings.LightPreset: low, medium, high, ultra); each part can be changed by hand. The screen-space parts need the
	// Forward+ renderer (BestLight: chosen at start-up, so a restart)
	public int Lighting { get; set; } = 1;               // 0 low, 1 medium, 2 high, 3 ultra, -1 custom
	public int ShadowQuality { get; set; } = 1;          // 0 low (2 splits, 2048, hard-ish), 1 medium (4096), 2 high (4 splits, soft), 3 ultra (softer, 8192)
	public bool Ssao { get; set; } = false;              // ambient occlusion (contact shade in corners)
	public bool Ssil { get; set; } = false;              // bounced light from nearby surfaces (screen space)
	public bool Sdfgi { get; set; } = false;             // world-space bounced light (heavy; little gain over open land)
	public bool VolFog { get; set; } = false;            // sun rays in a light haze
	public bool Ssr { get; set; } = false;               // reflections on water and wet ground (screen space)
	public bool Fsr2 { get; set; } = false;              // temporal upscaling (smooth edges, no shimmer; a little blur)
	public bool BestLight { get; set; } = false;         // the Forward+ renderer is wanted (any of the parts above): written by SyncRenderer
}

public static class Settings
{
	public static SettingsData D = new();
	const string Path = "user://settings.json";

	public static readonly string[] Qualities = { "low", "medium", "high", "ultra" };
	public const string Deck = "deck"; public static string NameOf(string q) => q == Deck ? "Steam Deck" : char.ToUpper(q[0]) + q[1..];
	static int StepsOf(string q) => q switch { "low" => 12, "high" => 28, "ultra" => 40, _ => 18 };
	public static readonly string[] LightNames = { "Low", "Medium", "High", "Ultra" };

	/// the lighting parts of a level (tuned with tools/bench.sh on the M1 and the Deck: see the plan's log of 19 Dec 2026)
	public static void LightPreset(int l)
	{
		D.Lighting = l; D.ShadowQuality = l;
		D.Ssao = l >= 2; D.Fsr2 = l >= 3; D.Ssil = l >= 3; D.VolFog = l >= 3; D.Ssr = l >= 3; D.Sdfgi = false;
		SyncRenderer();
	}
	/// BestLight follows the parts: any screen-space effect needs Forward+
	public static void SyncRenderer() => D.BestLight = D.Ssao || D.Ssil || D.Sdfgi || D.VolFog || D.Ssr || D.Fsr2;

	/// sets the drawing settings of a quality preset
	public static void Preset(string q)
	{
		bool deck = q == Deck; if (D.Quality == Deck && !deck) { if (D.FpsCap == 40) D.FpsCap = 0; if (D.AutoRes == 40) D.AutoRes = 0; }   // what the Deck's choice brought goes with it
		D.Quality = q; LightPreset(deck ? 1 : Math.Max(0, Array.IndexOf(Qualities, q)));
		// the full picture; the Deck: what hardly shows on 800 rows is left out (a guess until tools/bench-options.sh has run on one)
		D.CloudSteps = deck ? 12 : StepsOf(q); D.CloudHalf = deck; D.VolClouds = true; D.RealClouds = D.LowClouds = q is "high" or "ultra"; D.Mist = q == "low" ? 0 : 0.8f; D.WaterSimple = false; D.PlantShadows = 2; D.HouseDetail = deck ? 0.8f : 1; D.Life = 2; D.FxHalf = false; D.Msaa = 2;
		switch (q)
		{
			case Deck: D.FpsCap = 40; D.AutoRes = 40; D.RenderScale = 0.67f; D.Shadows = true; D.ShadowDistance = 260; D.TreeDistance = 3000; D.Detail = 1f; D.Clouds = true; break;
			case "low": D.RenderScale = 0.55f; D.Shadows = true; D.ShadowDistance = 160; D.TreeDistance = 1800; D.Detail = 0.7f; D.Clouds = true; break;
			case "medium": D.RenderScale = 0.67f; D.Shadows = true; D.ShadowDistance = 260; D.TreeDistance = 3000; D.Detail = 1f; D.Clouds = true; break;
			case "high": D.RenderScale = 0.85f; D.Shadows = true; D.ShadowDistance = 420; D.TreeDistance = 4500; D.Detail = 1.3f; D.Clouds = true; break;
			case "ultra": D.RenderScale = 0.8f; D.Shadows = true; D.ShadowDistance = 700; D.TreeDistance = 6000; D.Detail = 1.6f; D.Clouds = true; break;
		}
	}

	public static void Load()
	{
		try
		{
			if (!FileAccess.FileExists(Path)) { D = Parse("{}"); return; }
			using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read); D = Parse(f.GetAsText());
		}
		catch (Exception e) { Log.Error("settings: " + e.Message); D = Parse("{}"); }
	}
	/// a settings file, also one from before Settings → Speed: the fineness of its clouds was a part of the quality
	public static SettingsData Parse(string json) { var d = JsonSerializer.Deserialize<SettingsData>(json) ?? new SettingsData(); if (d.CloudSteps <= 0) d.CloudSteps = StepsOf(d.Quality); d.StationNames ??= json == "{}"; return d; }

	public static void Save()
	{
		using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
		f?.StoreString(JsonSerializer.Serialize(D, new JsonSerializerOptions { WriteIndented = true }));
		WriteRenderer();
	}

	public static string Json() => JsonSerializer.Serialize(D);

	// ---- the renderer: Godot picks it at start-up, so ultra lighting writes user://override.cfg (project.godot points
	// application/config/project_settings_override at it) and takes effect after a restart
	const string Override = "user://override.cfg";
	public static bool ForwardPlus => RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
	/// whether the renderer the settings ask for differs from the running one (a restart is needed)
	public static bool NeedsRestart => D.BestLight != ForwardPlus;
	/// writes (or removes) the renderer override for the next start
	public static void WriteRenderer()
	{
		try
		{
			if (D.BestLight)
			{
				using var f = FileAccess.Open(Override, FileAccess.ModeFlags.Write);
				f?.StoreString("[rendering]\nrenderer/rendering_method=\"forward_plus\"\nrenderer/rendering_method.mobile=\"forward_plus\"\n");
			}
			else if (FileAccess.FileExists(Override)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Override));
		}
		catch (Exception e) { Log.Error("renderer override: " + e.Message); }
	}
	/// restarts the game (desktop: by itself; the phone may need the app opened again)
	public static void Restart(SceneTree tree)
	{
		Save(); var mine = OS.GetCmdlineUserArgs(); OS.SetRestartOnExit(true, mine.Length == 0 || System.Linq.Enumerable.Contains(OS.GetCmdlineArgs(), "--") ? OS.GetCmdlineArgs() : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(System.Linq.Enumerable.Append(OS.GetCmdlineArgs(), "--"), mine))); WebModels.Leave(); Jobs.Leave(); Updater.One?.AtQuit(); tree.Quit();
	}

	/// how edges are smoothed and how many of the screen's pixels a coarser level may be off. FSR 2 smooths the edges itself, so no MSAA with it
	public static (Viewport.Msaa msaa, float off) Edges(bool fsr2, float scale, int msaa = 2) => fsr2 ? (Viewport.Msaa.Disabled, 1) : (msaa >= 4 ? Viewport.Msaa.Msaa4X : msaa >= 2 ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled, 1 / scale);
	/// the automatic resolution's share of the chosen one (Main steps it every picture)
	public static readonly AutoRes Auto = new();
	/// the size the 3D picture is drawn at
	public static void Resize(Viewport vp)
	{
		vp.Scaling3DScale = Math.Clamp(Math.Clamp(D.RenderScale, 0.4f, 1f) * Auto.K, 0.25f, 1f); bool fsr2 = vp.Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2;
		// coarser levels (Detail) may be off by one pixel as it is drawn, not by one of the screen. FSR 2 builds the screen's own pixels up from several pictures
		(vp.Msaa3D, vp.MeshLodThreshold) = Edges(fsr2, vp.Scaling3DScale, D.Msaa);
		Detail.Fit(vp);
	}
	/// puts the settings into effect (Main passes what it owns)
	public static void Apply(Viewport vp, Sky3D sky, Props props, Clouds clouds)
	{
		// FSR needs the Forward+ renderer; the Mobile renderer (phones) scales bilinearly
		bool fplus = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		// FSR 2 (temporal: it also smooths edges and the flicker of fine detail), else FSR 1 / bilinear; the screen-space parts only with Forward+
		vp.Scaling3DMode = fplus && D.Fsr2 ? Viewport.Scaling3DModeEnum.Fsr2 : fplus ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
		vp.UseDebanding = fplus && D.BestLight;
		bool ssr = fplus && D.Ssr;
		sky?.SetLighting(fplus, D); WaterView.Ssr = ssr; WaterView.Current?.UseSsr(ssr);
		Resize(vp);
		if (sky?.Sun != null) { sky.Sun.ShadowEnabled = D.Shadows; sky.Sun.DirectionalShadowMaxDistance = Math.Clamp(D.ShadowDistance, 80, 1000); }
		if (props != null) { props.ViewDistance = Math.Clamp(D.TreeDistance, 600, 8000); props.DetailScale = Math.Clamp(D.Detail, 0.4f, 2f); props.Shadows = Math.Clamp(D.PlantShadows, 0, 2); }
		if (clouds != null) { clouds.Visible = D.Clouds; clouds.Volumetric = D.VolClouds; clouds.Realistic = D.RealClouds; clouds.Low = D.LowClouds; clouds.Steps = Math.Clamp(D.CloudSteps, 6, 60); clouds.Half = D.CloudHalf; }
		if (GameWorld.MistNow is { } mi) mi.Strength = Math.Clamp(D.Mist, 0, 1.5f);
		if (WaterView.Current is { } wv) wv.Simple = D.WaterSimple;
	}
}
