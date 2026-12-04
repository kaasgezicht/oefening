using Godot;
using System;
using System.Text.Json;

namespace Trein;

// Player settings, kept in user://settings.json.
public class SettingsData
{
	public string Quality { get; set; } = "high";       // low, medium, high
	public float RenderScale { get; set; } = 0.67f;      // of the screen, upscaled with FSR
	public bool Shadows { get; set; } = true;
	public float TextSize { get; set; } = 1f;
	public bool Music { get; set; } = false;
	public float Volume { get; set; } = 0.8f;
	public bool ShowFps { get; set; } = false;
}

public static class Settings
{
	public static SettingsData D = new();
	const string Path = "user://settings.json";
	public static event Action Changed;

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

	public static void Apply(Viewport vp)
	{
		// FSR needs the Forward+ renderer; the Mobile renderer (phones) scales bilinearly
		bool fplus = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		vp.Scaling3DMode = fplus ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
		vp.Scaling3DScale = Math.Clamp(D.RenderScale, 0.4f, 1f);
		Changed?.Invoke();
	}
}
