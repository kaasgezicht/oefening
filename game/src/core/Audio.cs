using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Music and the sound of the world, from real recordings (game/audio, all CC0 / public domain: audio/SOURCES.md).
// Music: Chopin (Musopen) — waltzes and mazurkas by day, nocturnes and preludes at night, the "Raindrop" prelude in the rain; a
// quiet pause between pieces. Ambience: loops mixed by where the camera is and the weather — birds by day, the forest in the
// evening, wind (a storm's when it blows hard), rain, the sea shore, rivers and streams — all quieter as the camera rises.
// One-shots: thunder after lightning (late by the distance: 340 m/s), gulls over the sea; the steam whistle (Whistle).
public partial class Audio : Node
{
	Main main;
	AudioStreamPlayer music; string mood = "", next; double pauseT = 8; readonly List<string> recent = new();
	readonly Dictionary<string, AudioStreamPlayer> amb = new(); readonly Dictionary<string, float> level = new();
	AudioStream[] thunder, gulls; double gullT = 8; readonly List<(double t, float vol)> thunderQ = new();
	public static AudioStream Whistle;
	public string NowPlaying { get; private set; } = "";
	string[] pieces = Array.Empty<string>();
	public static readonly string[] Loops = { "birds_day", "forest_evening", "wind", "storm_wind", "rain", "rain_light", "sea_shore", "river", "stream" };

	static AudioStream Load(string path) => ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
	static string[] List(string dir)
	{
		try { return ResourceLoader.ListDirectory(dir).Where(f => f.EndsWith(".ogg")).Select(f => dir + "/" + f).ToArray(); }
		catch { return Array.Empty<string>(); }
	}

	public void Init(Main m)
	{
		main = m; pieces = List("res://audio/music");
		music = new AudioStreamPlayer { Bus = "Master" }; AddChild(music); music.Finished += () => { pauseT = 25 + Random.Shared.NextDouble() * 45; NowPlaying = ""; };
		foreach (var n in Loops)
		{
			if (Load($"res://audio/amb/{n}.ogg") is not AudioStreamOggVorbis s) continue;
			s.Loop = true; var p = new AudioStreamPlayer { Stream = s, VolumeDb = -80 }; AddChild(p); amb[n] = p; level[n] = 0;
		}
		thunder = Enumerable.Range(1, 5).Select(i => Load($"res://audio/sfx/thunder_{i}.ogg")).Where(s => s != null).ToArray();
		gulls = Enumerable.Range(1, 3).Select(i => Load($"res://audio/sfx/gull_{i}.ogg")).Where(s => s != null).ToArray();
		Whistle = Load("res://audio/sfx/steam_whistle.ogg");
	}

	/// the sound chooser (dev tools): play a candidate file in place of an ambience loop, in the real mix; Restore puts the loop back
	readonly Dictionary<string, AudioStream> original = new();
	public void Preview(string loop, string file)
	{
		if (!amb.TryGetValue(loop, out var p)) return; var st = AudioStreamOggVorbis.LoadFromFile(file); if (st == null) return; st.Loop = true;
		original.TryAdd(loop, p.Stream); float pos = p.GetPlaybackPosition(); p.Stream = st; p.Play(Math.Min(pos, (float)st.GetLength() - 1));
	}
	public void Restore(string loop) { if (amb.TryGetValue(loop, out var p) && original.Remove(loop, out var st)) { p.Stream = st; p.Play(); } }
	public float LevelOf(string loop) => level.GetValueOrDefault(loop);

	/// the weather's lightning: thunder after the light has travelled, as loud as near it was
	public void Lightning(bool bolt, float dist) => thunderQ.Add((Time.GetTicksMsec() / 1000.0 + Math.Min(7, dist / 340), bolt ? Math.Clamp(1.25f - dist / 2200, 0.35f, 1) : Math.Clamp(0.8f - dist / 3000, 0.2f, 0.6f)));

	void PlayOnce(AudioStream s, float vol)
	{
		if (s == null) return; var p = new AudioStreamPlayer { Stream = s, VolumeDb = Mathf.LinearToDb(Math.Max(vol, 1e-4f)) }; AddChild(p); p.Finished += p.QueueFree; p.Play();
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Audio");
		var D = Settings.D; float master = D.Volume; Sfx.SetVolume(master); double now = Time.GetTicksMsec() / 1000.0;
		var W = main.World; var T = W?.T; var we = W?.Weather; bool inGame = main.InGame && T != null;
		float hour = main.Clock.ShownTime, night = main.Sky.Night, day = main.Sky.DayF;
		var e = we?.Eff() ?? (0f, 0f, 0f, 0f, 0f, 0f, 0.3f, 0f, 0f);
		// ---- music: a piece for the mood, a pause, the next (not one of the last four)
		string want = e.rain > 0.4f && pieces.Any(f => f.Contains("/rain_")) && Random.Shared.NextDouble() < 0.5 ? "rain" : night > 0.5f || hour < 6.5f || hour > 20.5f ? "night" : "day";
		music.VolumeDb = Mathf.LinearToDb(Math.Max(1e-4f, D.MusicOn ? D.MusicVolume * master * (1 - (inGame ? W.Monsters?.Hush ?? 0 : 0)) : 0));
		if (!D.MusicOn) { if (music.Playing) music.Stop(); }
		else if (!music.Playing && (pauseT -= delta) <= 3 && next == null)   // chosen and read from disk a little ahead, in the background (at once it held the picture for 20–35 ms)
		{
			var pool = pieces.Where(f => f.Contains("/" + want + "_")).ToList();
			if (want == "rain") pool.AddRange(pieces.Where(f => f.Contains("/night_")));
			var pick = pool.Where(f => !recent.Contains(f)).DefaultIfEmpty(pool.FirstOrDefault()).OrderBy(_ => Random.Shared.Next()).FirstOrDefault();
			if (pick != null && ResourceLoader.LoadThreadedRequest(pick) == Error.Ok) { next = pick; mood = want; } else pauseT = 30;
		}
		else if (next != null && !music.Playing && pauseT <= 0 && ResourceLoader.LoadThreadedGetStatus(next) is var got && got != ResourceLoader.ThreadLoadStatus.InProgress)
		{
			if (got == ResourceLoader.ThreadLoadStatus.Loaded && ResourceLoader.LoadThreadedGet(next) is AudioStream st)
			{
				music.Stream = st; music.Play(); recent.Add(next); if (recent.Count > 4) recent.RemoveAt(0);
				NowPlaying = System.IO.Path.GetFileNameWithoutExtension(next); Log.Info($"music: {NowPlaying}");
			}
			next = null; pauseT = 30;
		}
		// ---- ambience: what is near the camera's target, the time and the weather; quieter higher up
		var target = main.Cam.Target; var camP = main.Cam.World;
		float above = inGame ? camP.Y - T.LookSurface(camP.X, camP.Z) : 200, nearG = 1 - Mathf.SmoothStep(60, 700, above);
		float sea = 0, river = 0, stream = 0;
		if (inGame)
		{
			int nSea = 0, nRiv = 0, nStr = 0, n = 0;
			for (int k = 0; k < 24; k++)
			{
				float a = k * 0.2618f, r = k % 2 == 0 ? 40 : 120, x = target.X + MathF.Cos(a) * r, z = target.Z + MathF.Sin(a) * r; n++;
				if (x < 0 || z < 0 || x > T.W || z > T.W) { if (T.Sea != null) nSea++; continue; }
				var w = T.SampleWater(x, z, plan: true); if (w.presence <= 0) continue;
				if (T.Sea is float sl && MathF.Abs(w.surface - sl) < 0.6f) nSea++;
				else if (T.Rivers != null) { int kind = T.Rivers.Kind(x, z); if (kind == 2) nRiv++; else if (kind == 3) nStr++; }
				else { int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1), q = (j * T.N + i) * 4; float fl = MathF.Sqrt(T.Water[q + 1] * T.Water[q + 1] + T.Water[q + 2] * T.Water[q + 2]); if (fl > 0.02f) nRiv++; else if (fl > 0.002f) nStr++; }
			}
			sea = Math.Min(1, nSea / (float)n * 2.2f); river = Math.Min(1, nRiv / (float)n * 3); stream = Math.Min(1, nStr / (float)n * 3);
		}
		float land = 1 - sea, dry = 1 - Math.Clamp(e.rain * 1.4f, 0, 1), winter = we?.SeasonW[3] ?? 0;
		float dusk = Mathf.SmoothStep(17.5f, 19.5f, hour) * (1 - Mathf.SmoothStep(22.5f, 23.9f, hour)) + Mathf.SmoothStep(3.5f, 5f, hour) * (1 - Mathf.SmoothStep(6f, 7.5f, hour));
		float wind = e.wind;
		var want2 = new Dictionary<string, float>
		{
			["birds_day"] = inGame ? day * (1 - dusk * 0.6f) * dry * land * nearG * (1 - winter * 0.7f) * (1 - e.snow * 0.6f) * 0.9f : 0,
			["forest_evening"] = inGame ? Math.Max(dusk, night * 0.5f) * dry * land * nearG * (1 - winter * 0.8f) * 0.8f : 0,
			["wind"] = inGame ? Math.Clamp(0.12f + wind * 0.45f + (1 - nearG) * 0.35f, 0, 0.9f) : 0,
			["storm_wind"] = inGame ? Mathf.SmoothStep(0.85f, 1.4f, wind) * 0.9f : 0,
			["rain"] = inGame ? Mathf.SmoothStep(0.35f, 0.9f, e.rain) * (0.5f + 0.5f * nearG) : 0,
			["rain_light"] = inGame ? Mathf.SmoothStep(0.03f, 0.25f, e.rain) * (1 - Mathf.SmoothStep(0.5f, 0.95f, e.rain)) * (0.5f + 0.5f * nearG) : 0,
			["sea_shore"] = inGame ? sea * nearG * (0.7f + 0.3f * Math.Min(1, wind)) : 0,
			["river"] = inGame ? river * nearG : 0,
			["stream"] = inGame ? stream * nearG * 0.8f : 0,
		};
		foreach (var (n, p) in amb)
		{
			float tg = want2.GetValueOrDefault(n) * D.AmbVolume * master, cur = level[n];
			cur += (tg - cur) * Math.Min(1, (float)delta * 0.8f); level[n] = cur;   // a second or two to fade
			p.VolumeDb = Mathf.LinearToDb(Math.Max(cur, 1e-4f));
			if (cur > 0.002f && !p.Playing) p.Play((float)(Random.Shared.NextDouble() * ((AudioStreamOggVorbis)p.Stream).GetLength() * 0.9)); else if (cur <= 0.001f && p.Playing) p.Stop();
		}
		// ---- thunder (queued by the lightning) and gulls over the sea by day
		for (int i = thunderQ.Count - 1; i >= 0; i--) if (now >= thunderQ[i].t) { if (thunder.Length > 0) PlayOnce(thunder[Random.Shared.Next(thunder.Length)], thunderQ[i].vol * D.AmbVolume * master); thunderQ.RemoveAt(i); }
		if (inGame && gulls.Length > 0 && sea > 0.25f && day > 0.5f && (gullT -= delta) <= 0)
		{
			PlayOnce(gulls[Random.Shared.Next(gulls.Length)], 0.5f * sea * nearG * D.AmbVolume * master); gullT = 6 + Random.Shared.NextDouble() * 16;
		}
	}

	public float Level(string loop) => level.GetValueOrDefault(loop);
}
