using Godot;
using System;

namespace Trein;

// The screen layer: a slim top bar (build, frames per second, update) and toasts. The game's menus come later.
public partial class Ui : CanvasLayer
{
	readonly Main main;
	Label fps, toast;
	double toastT;
	public Action UpdateButton;
	public float S;

	public Ui(Main m) { main = m; }

	public override void _Ready()
	{
		S = Math.Max(1f, DisplayServer.ScreenGetScale()) * Settings.D.TextSize;
		var bar = new HBoxContainer(); bar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
		bar.OffsetLeft = 12 * S; bar.OffsetTop = 8 * S; bar.OffsetRight = -12 * S;
		bar.AddThemeConstantOverride("separation", (int)(10 * S));
		AddChild(bar);
		bar.AddChild(Lbl($"Trein · build {Build.Number}", 14));
		fps = Lbl("", 12); fps.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; bar.AddChild(fps);
		var up = new Button { Text = "Update", CustomMinimumSize = new Vector2(0, 40 * S) }; up.AddThemeFontSizeOverride("font_size", (int)(13 * S));
		up.Pressed += () => UpdateButton?.Invoke(); bar.AddChild(up);
		toast = Lbl("", 14); toast.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); toast.HorizontalAlignment = HorizontalAlignment.Center;
		toast.OffsetTop = -90 * S; toast.OffsetLeft = -300 * S; toast.OffsetRight = 300 * S; toast.Visible = false;
		var sb = new StyleBoxFlat { BgColor = new Color(0.08f, 0.1f, 0.09f, 0.85f), CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, ContentMarginLeft = 14 * S, ContentMarginRight = 14 * S, ContentMarginTop = 8 * S, ContentMarginBottom = 8 * S };
		toast.AddThemeStyleboxOverride("normal", sb);
		AddChild(toast);
	}

	public Label Lbl(string t, float size)
	{
		var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		l.AddThemeFontSizeOverride("font_size", (int)(size * S));
		l.AddThemeColorOverride("font_color", Colors.White); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.6f));
		l.AddThemeConstantOverride("outline_size", (int)(4 * S));
		return l;
	}

	Label loading;
	public void Loading(float f, string label)
	{
		if (loading == null)
		{
			loading = Lbl("", 18); loading.SetAnchorsPreset(Control.LayoutPreset.Center); loading.HorizontalAlignment = HorizontalAlignment.Center;
			loading.OffsetLeft = -300 * S; loading.OffsetRight = 300 * S; AddChild(loading);
		}
		loading.Visible = label != null;
		if (label != null) loading.Text = $"{label}…  {f * 100:0}%";
	}

	public void Toast(string s) { toast.Text = s; toast.Visible = true; toastT = 5; }

	public override void _Process(double delta)
	{
		if (toastT > 0 && (toastT -= delta) <= 0) toast.Visible = false;
		fps.Text = $"{Engine.GetFramesPerSecond():0} fps";
	}
}
