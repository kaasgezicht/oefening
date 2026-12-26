using Godot;
using System;
using System.Linq;

namespace Trein;

// The music player's sheet (plan step 13H): the songs in three groups (tabs), a tick for each, and beside them the player itself. Menu → Music, or Settings → Sound.
public partial class Ui
{
	string musicTab = "Fantasy";
	static string Clock2(float s) => $"{(int)s / 60}:{(int)s % 60:00}";
	string MusicSays() { var A = main.Audio; return !Settings.D.MusicOn ? "Music off" : A.Now != null ? (A.Paused ? $"Paused: {A.Now.Title}" : $"♪ {A.Now.Title}") : A.Loading ? "♪ …" : A.Choose(A.Mood) == null ? "Every song is ticked off" : "Quiet for a moment"; }

	public void ShowMusic(Action back, string tab = null)
	{
		if (Audio.Groups.Contains(tab)) musicTab = tab; var A = main.Audio; var D = Settings.D; A.LookForOwn(); void Again() => ShowMusic(back);
		var page = Sheet("Music", onClose: back, wide: 960, tabs: Audio.Groups.Select(g => (g, g == "Yours" ? "Your own" : g)).ToArray(), tab: musicTab, go: t => ShowMusic(back, t)); var (a, b) = Cols(page, 1.35f);
		var L = A.Songs.Where(s => s.Group == musicTab).ToList(); int count = L.Count;
		if (musicTab == "Yours")
		{
			if (L.Count == 0) a.AddChild(Text("Put your own music in the music folder: mp3, ogg or wav. It shows up here by itself.", 14));
			live.Add(() => { if (A.Songs.Count(s => s.Own) != count) Again(); });
		}
		Paged(a, "music" + musicTab, L, musicTab == "Yours" ? 6 : 8, s =>
		{
			var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", (int)(6 * S)); a.AddChild(r); var c = Check(s.Title, s.On, v => A.SetOn(s, v)); c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; r.AddChild(c); var p = Btn("Play", () => { A.Play(s); LiveTick(); }, small: true, wrap: false); r.AddChild(p);
			live.Add(() => { p.Text = s.Bad ? "Unreadable" : A.Now == s ? "♪" : "Play"; });
		}, Again);
		if (musicTab == "Yours")
		{
			a.AddChild(Btn("Open the music folder", () => { string f = ProjectSettings.GlobalizePath(Audio.OwnDir); if (OS.ShellOpen(f) != Error.Ok) Toast("The folder: " + f); }, small: true)); var w = Text(ProjectSettings.GlobalizePath(Audio.OwnDir), 11); w.AutowrapMode = TextServer.AutowrapMode.Arbitrary; a.AddChild(w);
		}
		// ---- the player
		var what = Text("", 16, true); b.AddChild(what); var by = Text("", 12); b.AddChild(by); var bar = new ProgressBar { ShowPercentage = false, MinValue = 0, MaxValue = 1, CustomMinimumSize = new Vector2(0, 8 * S) }; bar.AddThemeStyleboxOverride("background", Box(new Color(0.8f, 0.76f, 0.68f), 6, 0, 0)); bar.AddThemeStyleboxOverride("fill", Box(DotRun, 6, 0, 0)); b.AddChild(bar);
		var k = Flow(b); k.AddChild(Btn("Previous", () => { A.Previous(); LiveTick(); }, small: true, wrap: false)); var pp = Btn("Pause", () => { A.Toggle(); LiveTick(); }, primary: true, small: true, wrap: false); k.AddChild(pp); k.AddChild(Btn("Next", () => { A.Next(); LiveTick(); }, small: true, wrap: false));
		live.Add(() => { what.Text = MusicSays(); by.Text = A.Now == null ? " " : (A.Now.By == "" ? "Your own" : A.Now.By) + $" · {Clock2(A.At)} of {Clock2(A.Lasts)}"; bar.Value = A.Lasts > 0 ? A.At / A.Lasts : 0; pp.Text = D.MusicOn && A.Now != null && !A.Paused ? "Pause" : "Play"; });
		b.AddChild(Slider("Music volume", 0, 1, 0.01f, D.MusicVolume, v => $"{v * 100:0} %", v => { D.MusicVolume = v; Settings.Save(); }));
		b.AddChild(Choice("Play", new[] { "What fits the moment", "Just my list" }, D.MusicList ? 1 : 0, i => { D.MusicList = i == 1; Settings.Save(); Again(); }));
		if (D.MusicList) b.AddChild(Check("Shuffle", D.MusicShuffle, v => { D.MusicShuffle = v; Settings.Save(); }));
		else b.AddChild(Text("Day, night, rain, the sea and the deep each have their own songs, with a quiet moment in between.", 12));
		b.AddChild(Text("A song that is ticked off is never played.", 12)); b.AddChild(Btn("Bring back all songs", () => { A.AllBack(); Again(); }, small: true)); LiveTick();
	}
}
