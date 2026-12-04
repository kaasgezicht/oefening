using Godot;
using System;

namespace TreinBench;

// The start screen: build number, the benchmark buttons (next steps) and the update button.
public partial class Main : Control
{
	Label status;
	Updater updater;

	public override void _Ready()
	{
		var bg = new ColorRect { Color = new Color(0.07f, 0.09f, 0.08f) };
		bg.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(bg);
		var box = new VBoxContainer();
		box.SetAnchorsPreset(LayoutPreset.FullRect);
		box.OffsetLeft = 24; box.OffsetRight = -24; box.OffsetTop = 80; box.OffsetBottom = -24;
		box.AddThemeConstantOverride("separation", 16);
		AddChild(box);
		float s = Math.Max(1f, DisplayServer.ScreenGetScale());
		box.AddChild(MakeLabel("Trein Bench", 30 * s));
		box.AddChild(MakeLabel($"build {Build.Number} · Godot {Engine.GetVersionInfo()["string"]} · {OS.GetName()} · {RenderingServer.GetVideoAdapterName()}", 14 * s));
		status = MakeLabel("", 15 * s);
		status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		var upd = new Button { Text = "Check for update" };
		upd.AddThemeFontSizeOverride("font_size", (int)(20 * s));
		upd.CustomMinimumSize = new Vector2(0, 64 * s);
		box.AddChild(upd);
		box.AddChild(status);
		updater = new Updater(this, msg => status.Text = msg);
		upd.Pressed += () => updater.Check();
		updater.Check(quiet: true);
	}

	static Label MakeLabel(string text, float size)
	{
		var l = new Label { Text = text };
		l.AddThemeFontSizeOverride("font_size", (int)size);
		l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		return l;
	}
}
