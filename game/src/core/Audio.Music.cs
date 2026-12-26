using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Trein;

// The music player (plan step 13H). By itself it plays what fits the moment (day, night, rain, sea, the deep), with a pause between two pieces; or, as you like, just your list, in order or shuffled.
// A song you tick off is never played. Your own music (mp3, ogg, wav) goes in user://music and shows up by itself; a file that can't be read is passed over with a word.
public partial class Audio
{
	public sealed class Song { public string Key, Path, Title, By, Group; public string[] Moods; public bool Own, Bad; public ulong When; public bool On => !Settings.D.MusicOff.Contains(Key); }
	public static string OwnDir = "user://music"; public static readonly string[] Groups = { "Fantasy", "Chopin", "Yours" };
	static readonly (string file, string title, string by, string moods)[] Known =
	{
		("fantasy_bards_tale", "The Bard's Tale", "RandomMind", "day"), ("fantasy_harvest_season", "Harvest Season", "RandomMind", "day"), ("fantasy_exploration", "Exploration", "RandomMind", "day sea"), ("fantasy_minstrel_dance", "Minstrel Dance", "RandomMind", "day"),
		("fantasy_market_day", "Market Day", "RandomMind", "day"), ("fantasy_homestead", "Homestead", "troubadour", "day"), ("fantasy_back_to_nature", "Back to Nature", "troubadour", "day sea"), ("fantasy_wandering_woodlands", "Wandering Woodlands", "troubadour", "day rain"),
		("fantasy_rising_moon", "Rising Moon", "RandomMind", "night sea"), ("fantasy_fairy_lights", "Fairy Lights", "troubadour", "night"), ("fantasy_old_tower_inn", "The Old Tower Inn", "RandomMind", "night rain"), ("fantasy_field_of_dreams", "The Field of Dreams", "pauliuw", "night sea"),
		("fantasy_bells_of_winter", "Bells of Winter", "troubadour", "rain night deep"), ("fantasy_grip_of_nature", "Grip of Nature", "Sindwiller", "deep"), ("fantasy_first_light", "First Light Particles", "Yoiyami", "deep sea"),
		("day_waltz_op64_1", "Waltz op. 64 no. 1 (Minute)", null, "day"), ("day_waltz_op64_3", "Waltz op. 64 no. 3", null, "day"), ("day_waltz_op69_1", "Waltz op. 69 no. 1 (Farewell)", null, "day sea"), ("day_waltz_op70_3", "Waltz op. 70 no. 3", null, "day"), ("day_waltz_op34_3", "Waltz op. 34 no. 3", null, "day"),
		("day_waltz_b21", "Waltz B. 21", null, "day"), ("day_grande_valse_op18", "Grande valse op. 18", null, "day"), ("day_mazurka_op50_1", "Mazurka op. 50 no. 1", null, "day"), ("day_mazurka_op24_2", "Mazurka op. 24 no. 2", null, "day"),
		("night_nocturne_op9_2", "Nocturne op. 9 no. 2", null, "night"), ("night_nocturne_op15_1", "Nocturne op. 15 no. 1", null, "night rain"), ("night_nocturne_op32_1", "Nocturne op. 32 no. 1", null, "night"), ("night_nocturne_op55_2", "Nocturne op. 55 no. 2", null, "night"),
		("night_prelude_op28_13", "Prelude op. 28 no. 13", null, "night deep"), ("night_prelude_op28_17", "Prelude op. 28 no. 17", null, "night rain"), ("rain_prelude_op28_15_raindrop", "Raindrop prelude", null, "rain"),
	};

	public readonly List<Song> Songs = new(); public Song Now { get; private set; } public bool Paused { get; private set; } public bool Loading => next != null; public string NowPlaying => Now?.Title ?? ""; public Action<string> Tell = _ => { };
	AudioStreamPlayer music; Song next; Task<AudioStream> own; double pauseT = 8, scanT; readonly List<Song> past = new(); readonly List<Song> recent = new(); readonly Dictionary<string, ulong> broken = new();
	public float At => music.Playing || Paused ? music.GetPlaybackPosition() : 0; public float Lasts => Now != null && music.Stream != null ? (float)music.Stream.GetLength() : 0; public bool Sounding => music.Playing && !music.StreamPaused; public string Mood { get; private set; } = "day";

	void MusicInit()
	{
		foreach (var (f, t, by, m) in Known) if (ResourceLoader.Exists($"res://audio/music/{f}.ogg")) Songs.Add(new Song { Key = f, Path = $"res://audio/music/{f}.ogg", Title = t, By = by ?? "Chopin", Group = by == null ? "Chopin" : "Fantasy", Moods = m.Split(' ') });
		music = new AudioStreamPlayer { Bus = "Master" }; AddChild(music); music.Finished += () => { pauseT = Settings.D.MusicList ? 1.5 : 25 + Random.Shared.NextDouble() * 45; if (Now != null) Remember(Now); Now = null; }; LookForOwn();
	}
	void Remember(Song s) { past.Add(s); if (past.Count > 50) past.RemoveAt(0); }

	/// your own files: new ones are added, gone ones leave the list. True: something changed
	public bool LookForOwn()
	{
		scanT = 5; string dir = ProjectSettings.GlobalizePath(OwnDir); var there = new List<(string f, ulong when)>();
		try { System.IO.Directory.CreateDirectory(dir); foreach (var f in System.IO.Directory.EnumerateFiles(dir).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) if (System.IO.Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".ogg" or ".wav" && !System.IO.Path.GetFileName(f).StartsWith('.')) { var i = new System.IO.FileInfo(f); there.Add((f, (ulong)i.LastWriteTimeUtc.Ticks ^ (ulong)i.Length)); } }
		catch (Exception e) { Log.Warn("music folder: " + e.Message); return false; }
		if (Songs.Where(s => s.Own).Select(s => (s.Path, s.When)).SequenceEqual(there)) return false;
		var had = Songs.Where(s => s.Own).ToDictionary(s => (s.Path, s.When)); Songs.RemoveAll(s => s.Own); foreach (var (f, w) in there) Songs.Add(had.TryGetValue((f, w), out var o) ? o : new Song { Key = "own/" + System.IO.Path.GetFileName(f), Path = f, Title = System.IO.Path.GetFileNameWithoutExtension(f), By = "", Group = "Yours", Moods = new[] { "day", "night", "rain", "sea", "deep" }, Own = true, When = w });
		return true;
	}
	/// reads one of your files; null: it can't be played
	static AudioStream ReadOwn(string f)
	{
		try
		{
			AudioStream s = System.IO.Path.GetExtension(f).ToLowerInvariant() switch { ".mp3" => Mp3(f) ? AudioStreamMP3.LoadFromFile(f) : null, ".ogg" => Starts(f, "OggS") ? AudioStreamOggVorbis.LoadFromFile(f) : null, ".wav" => Starts(f, "RIFF") ? AudioStreamWav.LoadFromFile(f) : null, _ => null };
			return s != null && s.GetLength() > 0.2 ? s : null;
		}
		catch (Exception e) { Log.Warn($"music: {f}: {e.Message}"); return null; }
	}
	static byte[] Head(string f, int n) { using var h = System.IO.File.OpenRead(f); var b = new byte[n]; int k = h.Read(b, 0, n); return b[..k]; }
	static bool Starts(string f, string with) => System.Text.Encoding.ASCII.GetString(Head(f, 4)) == with;
	static bool Mp3(string f) { var b = Head(f, 4096); if (b.Length > 3 && b[0] == 'I' && b[1] == 'D' && b[2] == '3') return true; for (int i = 0; i + 1 < b.Length; i++) if (b[i] == 0xFF && (b[i + 1] & 0xE0) == 0xE0 && (b[i + 1] & 0x06) != 0) return true; return false; }

	// ---- what the buttons do
	public void Play(Song s) { if (s == null) return; if (!Settings.D.MusicOn) { Settings.D.MusicOn = true; Settings.Save(); } if (Now != null && Now != s) Remember(Now); Stop(); Want(s); pauseT = 0; }
	public void Pause(bool on) { Paused = on; if (music != null) music.StreamPaused = on; }
	/// play or pause, as on any player: nothing on yet → the next one
	public void Toggle() { if (!Settings.D.MusicOn) { Settings.D.MusicOn = true; Settings.Save(); Pause(false); if (Now == null) Next(); } else if (Now != null) Pause(!Paused); else if (next == null) Next(); else pauseT = 0; }
	public void Next() => Play(Choose(Mood));
	public void Previous()
	{
		if (Now != null && At > 4 || past.Count == 0) { if (Now != null) { Pause(false); music.Play(); } return; }
		var s = past[^1]; past.RemoveAt(past.Count - 1); if (!Songs.Contains(s)) { Previous(); return; } Now = null; Play(s);
	}
	public void SetOn(Song s, bool on) { var off = Settings.D.MusicOff; if (on) off.Remove(s.Key); else if (!off.Contains(s.Key)) off.Add(s.Key); Settings.Save(); if (!on && next == s && own == null) next = null; }
	public void AllBack() { Settings.D.MusicOff.Clear(); Settings.Save(); }
	void Stop() { Paused = false; music.StreamPaused = false; music.Stop(); Now = null; next = null; own = null; }

	/// the next piece: of your list the one after this, or any (shuffled); else one that fits the moment. Not one of the last few when there is another. Null: everything is ticked off
	public Song Choose(string mood, Random rnd = null)
	{
		rnd ??= Random.Shared; var D = Settings.D; var on = Songs.Where(s => s.On && !s.Bad).ToList(); if (on.Count == 0) return null; var last = Now ?? past.LastOrDefault();
		if (D.MusicList && !D.MusicShuffle) { int at = last == null ? -1 : Songs.IndexOf(last); return Songs.Skip(at + 1).Concat(Songs.Take(at + 1)).First(s => s.On && !s.Bad); }
		var pool = D.MusicList ? on : on.Where(s => s.Moods.Contains(mood)).ToList(); if (pool.Count == 0) pool = on; var fresh = pool.Where(s => s != last && !recent.TakeLast(Math.Min(4, pool.Count - 1)).Contains(s)).ToList(); if (fresh.Count == 0) fresh = pool; return fresh[rnd.Next(fresh.Count)];
	}
	void Want(Song s) { next = s; own = null; if (s.Own) own = Task.Run(() => ReadOwn(s.Path)); else if (ResourceLoader.LoadThreadedRequest(s.Path) != Error.Ok) { next = null; pauseT = 30; } }

	void MusicStep(double delta, float master, string mood)
	{
		var D = Settings.D; Mood = mood; var W = main.World; if ((scanT -= delta) < 0) LookForOwn();
		music.VolumeDb = Mathf.LinearToDb(Math.Max(1e-4f, D.MusicOn ? D.MusicVolume * master * (1 - (main.InGame ? W?.Monsters?.Hush ?? 0 : 0)) : 0));
		if (!D.MusicOn) { if (Now != null || next != null) Stop(); return; } if (Paused) return;
		if (next == null) { if (!music.Playing && (pauseT -= delta) <= 3) { if (Choose(mood) is { } s) Want(s); else pauseT = 5; } return; }   // chosen and read from disk a little ahead, in the background (at once it held the picture for 20–35 ms)
		if (music.Playing || (pauseT -= delta) > 0) return; AudioStream st;
		if (own != null) { if (!own.IsCompleted) return; st = own.Result; } else { var got = ResourceLoader.LoadThreadedGetStatus(next.Path); if (got == ResourceLoader.ThreadLoadStatus.InProgress) return; st = got == ResourceLoader.ThreadLoadStatus.Loaded ? ResourceLoader.LoadThreadedGet(next.Path) as AudioStream : null; }
		var it = next; next = null; own = null; if (st == null) { it.Bad = true; pauseT = 1; Log.Warn($"music: {it.Path} can't be played"); Tell($"\"{it.Title}\" can't be played: skipped"); return; }
		Now = it; music.Stream = st; music.Play(); recent.Add(it); if (recent.Count > 4) recent.RemoveAt(0); Log.Info($"music: {it.Title}");
	}
}
