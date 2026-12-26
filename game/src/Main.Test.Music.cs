using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13H: the music player (self-test "music"; pictures: --sheets=<folder>,music:Fantasy,music:Yours)
public partial class Main
{
	async System.Threading.Tasks.Task TestMusic(Action<bool, string> Check)
	{
		var A = Audio; var D = Settings.D; var was = (D.MusicOn, D.MusicList, D.MusicShuffle, D.MusicVolume, D.Volume); var off0 = D.MusicOff.ToList(); string dir0 = Audio.OwnDir; int sp0 = Clock.Speed; Clock.Speed = 0; D.MusicOn = true; D.MusicList = false; D.MusicShuffle = true; D.MusicOff.Clear(); var log0 = ui.Messages.ToList();
		string dir = "user://music-test", real = ProjectSettings.GlobalizePath(dir); if (System.IO.Directory.Exists(real)) System.IO.Directory.Delete(real, true); Audio.OwnDir = dir; A.LookForOwn();
		async System.Threading.Tasks.Task<bool> Until(Func<bool> ok, float secs = 6) { for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < secs * 1000;) { if (ok()) return true; await Frames(1); } return ok(); }
		// ---- the songs there are, and which fits when
		int F = A.Songs.Count(s => s.Group == "Fantasy"), C = A.Songs.Count(s => s.Group == "Chopin"); var moods = new[] { "day", "night", "rain", "sea", "deep" }; Check(F is >= 10 and <= 15 && C == 16 && moods.All(m => A.Songs.Count(s => s.Moods.Contains(m)) >= 3 && A.Songs.Any(s => s.Group == "Fantasy" && s.Moods.Contains(m))), $"music: {F} new pieces and {C} of Chopin; for {string.Join(", ", moods.Select(m => $"{m} {A.Songs.Count(s => s.Moods.Contains(m))}"))}");
		long size = 0; foreach (var s in A.Songs.Where(s => s.Group == "Fantasy")) size += new System.IO.FileInfo(ProjectSettings.GlobalizePath(s.Path)).Length; Check(size > 1e6 && size < 60e6, $"music: the new pieces are {size / 1e6:0} MB together (at most 60)");
		var rnd = new Random(4); Check(moods.All(m => Enumerable.Range(0, 60).All(_ => A.Choose(m, rnd).Moods.Contains(m))), "music: by itself it chooses what fits the moment");
		// ---- ticked off: never played, also after a restart; bring back all
		var gone = A.Songs.Where((_, i) => i % 3 == 0).ToList(); foreach (var s in gone) A.SetOn(s, false); bool never = true; foreach (bool list in new[] { false, true }) foreach (bool sh in new[] { true, false }) { (D.MusicList, D.MusicShuffle) = (list, sh); foreach (var m in moods) for (int i = 0; i < 60; i++) never &= !gone.Contains(A.Choose(m, rnd)); }
		var again = Settings.Parse(Settings.Json()); Check(never && again.MusicOff.SequenceEqual(D.MusicOff) && again.MusicOff.Count == gone.Count && Settings.Parse("{}").MusicOff.Count == 0 && !Settings.Parse("{}").MusicList, $"music: {gone.Count} songs ticked off are never chosen ({never}), and still are after a restart; an older settings file has all of them on");
		foreach (var s in A.Songs) A.SetOn(s, false); Check(A.Choose("day") == null, "music: everything ticked off: silence"); A.AllBack(); Check(A.Songs.All(s => s.On) && Settings.Parse(Settings.Json()).MusicOff.Count == 0, "music: all brought back");
		// ---- playing: a song, pause, on, next, previous; the list in order
		(D.MusicList, D.MusicShuffle) = (true, false); var s0 = A.Songs[2]; A.Play(s0); bool plays = await Until(() => A.Now == s0 && A.Sounding && A.At > 0.05f); A.Toggle(); float at = A.At; await Frames(20); bool held = A.Paused && !A.Sounding && MathF.Abs(A.At - at) < 0.06f && A.Now == s0; A.Toggle(); bool on = await Until(() => A.Sounding && A.At > at + 0.05f); A.Next(); bool next = await Until(() => A.Now == A.Songs[3]); A.SetOn(A.Songs[4], false); A.Next(); bool over = await Until(() => A.Now == A.Songs[5]); A.SetOn(A.Songs[4], true); A.Previous(); bool prev = await Until(() => A.Now == A.Songs[3]); A.Previous(); prev &= await Until(() => A.Now == s0);
		Check(plays && held && on && next && over && prev, $"music: plays ({plays}), pauses and stays where it was ({held}), goes on ({on}), next ({next}) passes over what is ticked off ({over}), previous twice ({prev})");
		D.MusicOn = false; bool quiet = await Until(() => A.Now == null && !A.Sounding); D.MusicOn = true; Check(quiet, "music: switched off it stops");
		// ---- your own files: seen by themselves, each kind plays, a broken one is passed over with a word
		System.IO.Directory.CreateDirectory(real); var tone = Sfx.Make(1.2f, (t, _) => 0.2f * MathF.Sin(2 * MathF.PI * 440 * t), 1); tone.SaveToWav(real + "/a tone.wav"); string repo = ProjectSettings.GlobalizePath("res://"); System.IO.File.Copy(repo + "../checks/music-ode.mp3", real + "/b ode.MP3"); System.IO.File.Copy(repo + "audio/sfx/gull_1.ogg", real + "/c gull.ogg"); System.IO.File.WriteAllText(real + "/d junk.mp3", new string('x', 9000)); System.IO.File.WriteAllText(real + "/e junk.ogg", "OggS no music"); System.IO.File.WriteAllBytes(real + "/f empty.wav", Array.Empty<byte>()); System.IO.File.WriteAllText(real + "/notes.txt", "no music");
		bool seen = await Until(() => A.Songs.Count(s => s.Own) == 6, 9); var mine = A.Songs.Where(s => s.Own).ToList(); var played = new List<string>(); foreach (var s in mine.Take(3)) { A.Play(s); if (await Until(() => A.Now == s && A.Sounding && A.At > 0.02f)) played.Add(s.Title); }
		Check(seen && played.Count == 3, $"music: files put in the folder show up by themselves ({seen}), and play: {string.Join(", ", played)}");
		int said = 0; A.Tell = _ => said++; foreach (var s in mine.Skip(3)) { A.Play(s); await Until(() => s.Bad); } Check(mine.Skip(3).All(s => s.Bad) && said == 3 && Enumerable.Range(0, 200).All(_ => A.Choose("day") is { Bad: false }), $"music: a broken file is passed over ({mine.Count(s => s.Bad)} of 3), with a word each ({said})"); A.Tell = Toast; bool goes = await Until(() => A.Now is { Bad: false } && A.Sounding, 9); Check(goes, $"music: and the next one plays ({A.NowPlaying})");
		A.SetOn(mine[0], false); System.IO.File.Delete(real + "/b ode.MP3"); bool less = await Until(() => A.Songs.Count(s => s.Own) == 5, 9); Check(less && !A.Songs.First(s => s.Own).On, "music: a file taken away leaves the list, the others stay as they were"); D.MusicOff.Clear();
		// ---- the sheet, by mouse and by pad; the media keys
		bool vis = ui.Visible, guide0 = Guide, pad0 = Pad.Active; ui.Visible = true; Guide = false; var win = GetWindow(); var size0 = win.Size; win.Size = new Vector2I(1280, 800); await Frames(3);
		foreach (bool pad in new[] { false, true })
		{
			Pad.Active = pad; var P = new NewPlayer { M = this, Pad = pad }; ui.CloseSheet(); ui.ShowGameMenu(); await Frames(4);
			async System.Threading.Tasks.Task<bool> Use(Func<Button> which, string what)
			{
				var x = which(); if (x == null) return false; if (!pad) { await P.Click(x.GetGlobalRect().GetCenter(), what); await Frames(2); return true; }
				for (int i = 0; i < 40 && IsInstanceValid(x) && !x.HasFocus(); i++)   // (the D-pad, toward it)
				{
					var me = GetViewport().GuiGetFocusOwner(); var to = x.GetGlobalRect(); var fr = me?.GetGlobalRect() ?? default; var j = me == null || fr.End.Y <= to.Position.Y + 2 ? JoyButton.DpadDown : fr.Position.Y >= to.End.Y - 2 ? JoyButton.DpadUp : to.GetCenter().X > fr.GetCenter().X ? JoyButton.DpadRight : JoyButton.DpadLeft;
					if (i % 6 == 5) j = to.GetCenter().X > fr.GetCenter().X ? JoyButton.DpadRight : JoyButton.DpadLeft; foreach (bool d in new[] { true, false }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d }); await Frames(2);
				}
				if (!IsInstanceValid(x) || !x.HasFocus()) return false; await P.Btn(JoyButton.A); await Frames(2); return true;
			}
			bool open = await Use(() => P.Find("Music"), "Music") && ui.SheetTitle == "Music"; if (ui.SheetTab != "Fantasy") { ui.ShowMusic(null, "Fantasy"); await Frames(3); }
			var it = A.Songs[1]; bool play = await Use(() => ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text is "Play" or "♪" && b.IsVisibleInTree()).ElementAtOrDefault(1), "Play the second") && await Until(() => A.Now == it);
			await Until(() => P.Find("Pause") != null, 3); bool pause = await Use(() => P.Find("Pause"), "Pause") && A.Paused; bool tick = await Use(() => P.Find(it.Title), "tick off") && !it.On; bool all = await Use(() => P.Find("Bring back all"), "bring back") && it.On;
			Check(open && play && pause && tick && all && P.Mute.Count == 0, $"music: by {(pad ? "pad" : "mouse")}: Menu, Music ({open}), play the second song ({play}), pause ({pause}), tick it off ({tick}), bring all back ({all}); without a sign: {(P.Mute.Count == 0 ? "nothing" : string.Join(", ", P.Mute))}"); ui.CloseSheet();
		}
		bool Press(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); A.Pause(true); bool m1 = Press(Key.Mediaplay) && !A.Paused; var n0 = A.Now; bool m2 = Press(Key.Medianext) && await Until(() => A.Now != null && A.Now != n0); bool m3 = Press(Key.Mediaprevious) && await Until(() => A.Now == n0); Check(m1 && m2 && m3, $"music: the keyboard's play ({m1}), next ({m2}) and previous ({m3}) keys");
		win.Size = size0; ui.Visible = vis; Guide = guide0; Pad.Active = pad0; System.IO.Directory.Delete(real, true); Audio.OwnDir = dir0; A.LookForOwn(); (D.MusicOn, D.MusicList, D.MusicShuffle, D.MusicVolume, D.Volume) = was; D.MusicOff.Clear(); D.MusicOff.AddRange(off0); Settings.Save(); ui.Messages.Clear(); ui.Messages.AddRange(log0); Clock.Speed = sp0; await Frames(2);
	}
}
