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
	public bool VolClouds { get; set; } = true;   // raymarched clouds (else the simple puffs)
	public int TallGrass { get; set; } = 2;              // 0 off, 1 low, 2 medium, 3 high (radius and density)
	public float TextSize { get; set; } = 1f;
	public bool ShowPerf { get; set; } = false;          // the performance line under the top bar
	public bool Music { get; set; } = false;
	public float Volume { get; set; } = 0.8f;
	public bool MusicOn { get; set; } = true;          // Chopin (audio/music)
	public float MusicVolume { get; set; } = 0.55f;
	public float AmbVolume { get; set; } = 0.8f;       // the sound of the world (birds, wind, rain, water)
	public bool Tides { get; set; } = false;             // the sea rises and falls twice a day
	public float BoatSway { get; set; } = 0.6f;          // how much the bridge view leans with the boat (0: steady)
	public bool ShowFps { get; set; } = false;
	public bool SoundFx { get; set; } = true;            // train sounds
	public bool EvenTrack { get; set; } = false;         // drawn and routed track: one even grade (else along the ground)
	public bool Derail { get; set; } = false;            // too fast in a curve by hand: off the rails
	public bool GuideSeen { get; set; } = false;         // the first steps were done or put away: later new games start without them
	public string HintsSeen { get; set; } = "";          // boat, plane, heli: steered once, the hint was shown
	public float DerailAccel { get; set; } = 3;          // how much sideways m/s² the curves take (1..8)
	public bool TrackWear { get; set; } = false;         // trains wear the track (repair costs money)
	// town badges (render/VillageView.Badge)
	public bool TownNames { get; set; } = true;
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
		D.Quality = q; LightPreset(Math.Max(0, Array.IndexOf(Qualities, q)));
		switch (q)
		{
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
			if (!FileAccess.FileExists(Path)) return;
			using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
			D = JsonSerializer.Deserialize<SettingsData>(f.GetAsText()) ?? new SettingsData();
		}
		catch (Exception e) { Log.Error("settings: " + e.Message); D = new SettingsData(); }
	}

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
		Save(); OS.SetRestartOnExit(true, OS.GetCmdlineArgs()); tree.Quit();
	}

	/// puts the settings into effect (Main passes what it owns)
	/// how edges are smoothed and how many of the screen's pixels a coarser level may be off. FSR 2 smooths the edges itself, so no MSAA with it
	public static (Viewport.Msaa msaa, float off) Edges(bool fsr2, float scale) => fsr2 ? (Viewport.Msaa.Disabled, 1) : (Viewport.Msaa.Msaa2X, 1 / scale);
	public static void Apply(Viewport vp, Sky3D sky, Props props, Clouds clouds)
	{
		// FSR needs the Forward+ renderer; the Mobile renderer (phones) scales bilinearly
		bool fplus = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		// FSR 2 (temporal: it also smooths edges and the flicker of fine detail), else FSR 1 / bilinear; the screen-space parts only with Forward+
		vp.Scaling3DMode = fplus && D.Fsr2 ? Viewport.Scaling3DModeEnum.Fsr2 : fplus ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
		vp.UseDebanding = fplus && D.BestLight;
		bool ssr = fplus && D.Ssr;
		sky?.SetLighting(fplus, D); WaterView.Ssr = ssr; WaterView.Current?.UseSsr(ssr);
		vp.Scaling3DScale = Math.Clamp(D.RenderScale, 0.4f, 1f); bool fsr2 = vp.Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2;
		// coarser levels (Detail) may be off by one pixel as it is drawn, not by one of the screen. FSR 2 builds the screen's own pixels up from several pictures
		(vp.Msaa3D, vp.MeshLodThreshold) = Edges(fsr2, vp.Scaling3DScale);
		Detail.Fit(vp);
		if (sky?.Sun != null) { sky.Sun.ShadowEnabled = D.Shadows; sky.Sun.DirectionalShadowMaxDistance = Math.Clamp(D.ShadowDistance, 80, 1000); }
		if (props != null) { props.ViewDistance = Math.Clamp(D.TreeDistance, 600, 8000); props.DetailScale = Math.Clamp(D.Detail, 0.4f, 2f); }
		if (clouds != null) { clouds.Visible = D.Clouds; clouds.Volumetric = D.VolClouds; clouds.Steps = D.Quality switch { "low" => 12, "high" => 28, "ultra" => 40, _ => 18 }; }
	}
}
