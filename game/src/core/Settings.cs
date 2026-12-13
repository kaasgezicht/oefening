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
	public bool ShowFps { get; set; } = false;
	public bool SoundFx { get; set; } = true;            // train sounds
	public bool TrackWear { get; set; } = false;         // trains wear the track (repair costs money)
	public bool BestLight { get; set; } = false;         // ultra lighting: the Forward+ renderer (after a restart) with GI, AO, fog, reflections
}

public static class Settings
{
	public static SettingsData D = new();
	const string Path = "user://settings.json";

	public static readonly string[] Qualities = { "low", "medium", "high", "ultra" };

	/// sets the drawing settings of a quality preset
	public static void Preset(string q)
	{
		D.Quality = q; D.BestLight = q == "ultra";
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
	public static void Apply(Viewport vp, Sky3D sky, Props props, Clouds clouds)
	{
		// FSR needs the Forward+ renderer; the Mobile renderer (phones) scales bilinearly
		bool fplus = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		bool ultra = fplus && D.BestLight;
		// ultra: FSR 2 (temporal: it also smooths edges and the flicker of fine detail), else FSR 1 / bilinear
		vp.Scaling3DMode = ultra ? Viewport.Scaling3DModeEnum.Fsr2 : fplus ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
		vp.UseDebanding = ultra;
		sky?.SetUltra(ultra); WaterView.Ssr = ultra; WaterView.Current?.UseSsr(ultra);
		vp.Scaling3DScale = Math.Clamp(D.RenderScale, 0.4f, 1f);
		if (sky?.Sun != null) { sky.Sun.ShadowEnabled = D.Shadows; sky.Sun.DirectionalShadowMaxDistance = Math.Clamp(D.ShadowDistance, 80, 1000); }
		if (props != null) { props.ViewDistance = Math.Clamp(D.TreeDistance, 600, 8000); props.DetailScale = Math.Clamp(D.Detail, 0.4f, 2f); }
		if (clouds != null) { clouds.Visible = D.Clouds; clouds.Volumetric = D.VolClouds; clouds.Steps = D.Quality switch { "low" => 12, "high" => 28, "ultra" => 40, _ => 18 }; }
	}
}
