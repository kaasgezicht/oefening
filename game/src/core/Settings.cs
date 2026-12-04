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
	public float TextSize { get; set; } = 1f;
	public bool ShowPerf { get; set; } = false;          // the performance line under the top bar
	public bool Music { get; set; } = false;
	public float Volume { get; set; } = 0.8f;
	public bool ShowFps { get; set; } = false;
}

public static class Settings
{
	public static SettingsData D = new();
	const string Path = "user://settings.json";

	public static readonly string[] Qualities = { "low", "medium", "high" };

	/// sets the drawing settings of a quality preset
	public static void Preset(string q)
	{
		D.Quality = q;
		switch (q)
		{
			case "low": D.RenderScale = 0.55f; D.Shadows = true; D.ShadowDistance = 160; D.TreeDistance = 1800; D.Detail = 0.7f; D.Clouds = true; break;
			case "medium": D.RenderScale = 0.67f; D.Shadows = true; D.ShadowDistance = 260; D.TreeDistance = 3000; D.Detail = 1f; D.Clouds = true; break;
			case "high": D.RenderScale = 0.85f; D.Shadows = true; D.ShadowDistance = 420; D.TreeDistance = 4500; D.Detail = 1.3f; D.Clouds = true; break;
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
	}

	public static string Json() => JsonSerializer.Serialize(D);

	/// puts the settings into effect (Main passes what it owns)
	public static void Apply(Viewport vp, Sky3D sky, Props props, Clouds clouds)
	{
		// FSR needs the Forward+ renderer; the Mobile renderer (phones) scales bilinearly
		bool fplus = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		vp.Scaling3DMode = fplus ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
		vp.Scaling3DScale = Math.Clamp(D.RenderScale, 0.4f, 1f);
		if (sky?.Sun != null) { sky.Sun.ShadowEnabled = D.Shadows; sky.Sun.DirectionalShadowMaxDistance = Math.Clamp(D.ShadowDistance, 80, 1000); }
		if (props != null) { props.ViewDistance = Math.Clamp(D.TreeDistance, 600, 8000); props.DetailScale = Math.Clamp(D.Detail, 0.4f, 2f); }
		if (clouds != null) clouds.Visible = D.Clouds;
	}
}
