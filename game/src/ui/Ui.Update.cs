using Godot;
using System;

namespace Trein;

// The Update sheet: Menu → More → Update, and a button in the main menu when there is a newer build (core/Updater.cs)
public partial class Ui
{
	public Updater Updates; public Action UpdateRestart;
	public void ShowUpdate(Action back = null)
	{
		var u = Updates; var b = Sheet("Update", onClose: back, wide: 460); if (u == null) return; if (u.State is Updater.At.Idle or Updater.At.Failed or Updater.At.Newest) u.Check();
		var says = Text("", 14); b.AddChild(says); var bar = new ProgressBar { ShowPercentage = false, MinValue = 0, MaxValue = 1, Step = 0, CustomMinimumSize = new Vector2(0, 14 * S) }; bar.AddThemeStyleboxOverride("background", Box(new Color(0.8f, 0.76f, 0.68f), 6, 0, 0)); bar.AddThemeStyleboxOverride("fill", Box(DotRun, 6, 0, 0)); b.AddChild(bar);
		var go = Btn("Update", () => { u.Broke = null; u.Load(); }, primary: true); b.AddChild(go); var now = Btn("Restart now (saves first)", () => UpdateRestart?.Invoke(), primary: true); b.AddChild(now); var again = Btn("Look again", () => u.Check()); b.AddChild(again);
		b.AddChild(Text($"This is build {Build.Number}. Only what changed is fetched; your games and settings stay.", 12));
		void Now() { var s = u.State; says.Text = s == Updater.At.Available && u.Broke != null ? u.Broke : u.Says; bar.Visible = s == Updater.At.Loading; bar.Value = u.Size > 0 ? (double)u.Got / u.Size : 1; go.Visible = s == Updater.At.Available; now.Visible = s == Updater.At.Ready; again.Visible = s == Updater.At.Failed; }
		Now(); live.Add(Now);
	}
	/// in the main menu: only there when there is something to update
	void UpdateLine(Container b) { if (Updates == null) return; var x = Btn("", () => ShowUpdate(ShowMainMenu)); b.AddChild(x); void Now() { x.Visible = Updates.Waiting; var t = Updates.State == Updater.At.Ready ? "Update ready: restart" : Updates.Android ? "Update available" : $"Update available ({Updater.MB(Updates.Size)})"; if (x.Text != t) x.Text = t; } Now(); live.Add(Now); }
}
