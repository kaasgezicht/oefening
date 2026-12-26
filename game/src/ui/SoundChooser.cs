using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Trein;

// The sound chooser (dev tools, F3): pick the ambience by ear, in the situation where it plays. For each loop (birds by day, the
// forest at dusk, wind, storm, rain, the sea shore, rivers, streams) it puts the game there: the time of day, the weather and a
// fitting spot (a meadow by a wood, deep forest, a beach, a river bank), then plays each candidate (game/audio/candidates/<loop>/,
// fetched by tools/audio/candidates.py) in place of the loop, inside the real mix. "Choose" copies it over game/audio/amb/<loop>.ogg
// and notes it in game/audio/choices.json (title, source, licence); the next build uses it.
public partial class SoundChooser : CanvasLayer
{
	Main main; PanelContainer panel; VBoxContainer list; Label head, levelL; string slot; string playing;
	static string Dir => DevTools.RepoDir + "/game/audio";
	record Cand(string file, string title, string page, string licence, int seconds);
	Dictionary<string, List<Cand>> index = new();
	static readonly (string loop, string what, float hour, string weather, string spot)[] Situations =
	{
		("birds_day", "Birds by day (a meadow by a wood, mid-morning)", 10f, "fair", "edge"),
		("forest_evening", "The forest at dusk", 20.6f, "clear", "forest"),
		("wind", "Wind (an open hill, cloudy)", 13f, "cloudy", "open"),
		("storm_wind", "Storm wind", 14f, "storm", "open"),
		("rain", "Rain", 12f, "rain", "edge"),
		("rain_light", "Light rain, far thunder", 12f, "overcast", "edge"),
		("sea_shore", "The sea shore (a beach)", 12f, "fair", "beach"),
		("river", "A river bank", 11f, "fair", "river"),
		("stream", "A stream in the hills", 11f, "fair", "stream"),
	};

	public void Init(Main m)
	{
		main = m; Layer = 121; Visible = false;
		panel = new PanelContainer { Position = new Vector2(16, 60), CustomMinimumSize = new Vector2(560, 0) };
		var v = new VBoxContainer(); panel.AddChild(v);
		head = new Label { Text = "Sound chooser — pick a situation" }; head.AddThemeFontSizeOverride("font_size", 18); v.AddChild(head);
		var row = new HFlowContainer(); v.AddChild(row);
		foreach (var s in Situations) { var b = new Button { Text = s.loop }; b.TooltipText = s.what; b.Pressed += () => Open(s.loop); row.AddChild(b); }
		levelL = new Label(); v.AddChild(levelL);
		list = new VBoxContainer(); v.AddChild(list);
		var close = new Button { Text = "Close (F3)" }; close.Pressed += Toggle; v.AddChild(close);
		AddChild(panel);
	}

	public void Toggle()
	{
		Visible = !Visible; if (!Visible && slot != null && playing != null) { main.Audio.Restore(slot); playing = null; }
		if (Visible) LoadIndex();
	}
	void LoadIndex()
	{
		try { index = JsonSerializer.Deserialize<Dictionary<string, List<Cand>>>(System.IO.File.ReadAllText(Dir + "/candidates/index.json")) ?? new(); }
		catch { index = new(); }
	}

	void Open(string loop)
	{
		if (slot != null && playing != null) main.Audio.Restore(slot); playing = null; slot = loop;
		var s = Situations.First(q => q.loop == loop); Place(s.hour, s.weather, s.spot);
		head.Text = s.what; foreach (var c in list.GetChildren()) c.QueueFree();
		var cur = new Button { Text = "▶ The current sound" }; cur.Pressed += () => { main.Audio.Restore(slot); playing = null; }; list.AddChild(cur);
		var cands = index.GetValueOrDefault(loop) ?? new();
		if (cands.Count == 0) list.AddChild(new Label { Text = "No candidates yet (tools/audio/candidates.py " + loop + ")" });
		foreach (var c in cands)
		{
			var r = new HBoxContainer(); list.AddChild(r);
			var play = new Button { Text = $"▶ {c.title.Replace("File:", "")}", CustomMinimumSize = new Vector2(360, 0), ClipText = true };
			play.Pressed += () => { main.Audio.Preview(slot, Dir + "/candidates/" + c.file); playing = c.file; }; r.AddChild(play);
			var pick = new Button { Text = "Choose" }; pick.Pressed += () => Choose(c); r.AddChild(pick);
			r.AddChild(new Label { Text = $"{c.licence}, {c.seconds} s loop" });
		}
	}

	void Choose(Cand c)
	{
		try
		{
			System.IO.File.Copy(Dir + "/candidates/" + c.file, Dir + $"/amb/{slot}.ogg", true);
			var f = Dir + "/choices.json"; var ch = System.IO.File.Exists(f) ? JsonSerializer.Deserialize<Dictionary<string, Cand>>(System.IO.File.ReadAllText(f)) ?? new() : new();
			ch[slot] = c; System.IO.File.WriteAllText(f, JsonSerializer.Serialize(ch, new JsonSerializerOptions { WriteIndented = true }));
			main.Audio.Preview(slot, Dir + "/candidates/" + c.file); playing = c.file;
			main.Toast($"{slot}: chosen ({c.title.Replace("File:", "")}) — in the game from the next build"); Log.Info($"sound chooser: {slot} = {c.file} ({c.page})");
		}
		catch (Exception e) { main.Toast("Could not save the choice: " + e.Message); }
	}

	/// the time, the weather and a spot that fit the sound; the camera low over it
	void Place(float hour, string weather, string spot)
	{
		var W = main.World; var T = W?.T; if (T == null) return;
		main.Clock.TimeOfDay = hour; W.Weather.Mode = weather; W.Weather.SetNow(weather);
		var c0 = main.Cam.Target; var rnd = new Random(); Vector2? best = null;
		float Forest(float x, float z) { int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1); return T.Data[(j * T.N + i) * 4 + 3] / 255f; }
		bool Wet(float x, float z) { var w = T.SampleWater(x, z); return w.presence > 0 && w.surface > T.SampleH(x, z) - 0.3f; }
		bool Sea(float x, float z) { var w = T.SampleWater(x, z); return T.Sea is float sl && w.presence > 0 && MathF.Abs(w.surface - sl) < 0.6f; }
		if (spot is "river" or "stream")
		{
			float bd = 1e18f;
			if (T.Rivers != null) foreach (var g in T.Rivers.Segs) { if (g.Brook != (spot == "stream") || g.S1 < (T.Sea ?? -1e9f) + 0.5f) continue; float d = new Vector2(g.X0 - c0.X, g.Z0 - c0.Z).LengthSquared(); if (d < bd) { bd = d; best = new Vector2(g.X0 + 15, g.Z0); } }
			else foreach (var p in T.Streams) { bool big = p[2] > 2; if ((spot == "river") != big) continue; float d = new Vector2(p[0] - c0.X, p[1] - c0.Z).LengthSquared(); if (d < bd) { bd = d; best = new Vector2(p[0] + 25, p[1]); } }
		}
		else
			for (int k = 0; k < 4000 && best == null; k++)
			{
				float r = 200 + k * 2.5f, a = (float)rnd.NextDouble() * MathF.Tau, x = Math.Clamp(c0.X + MathF.Cos(a) * r, 60, T.W - 60), z = Math.Clamp(c0.Z + MathF.Sin(a) * r, 60, T.W - 60);
				if (Wet(x, z) && spot != "beach") continue; float f = Forest(x, z);
				bool ok = spot switch
				{
					"edge" => f > 0.15f && f < 0.45f, "forest" => f > 0.75f, "open" => f < 0.05f && T.SampleH(x, z) > (T.Sea ?? 0) + 40,
					"beach" => !Wet(x, z) && Sea(x + 30, z) || !Wet(x, z) && Sea(x - 30, z) || !Wet(x, z) && Sea(x, z + 30) || !Wet(x, z) && Sea(x, z - 30), _ => true,
				};
				if (ok) best = new Vector2(x, z);
			}
		if (best is Vector2 b) { main.Cam.Follow = null; main.Cam.Target = new Vector3(b.X, T.SampleH(b.X, b.Y), b.Y); main.Cam.Dist = 35; main.Cam.Pitch = 0.22f; }
		else main.Toast("No fitting spot found near here: move the camera and try again");
	}

	public override void _Process(double delta)
	{
		if (!Visible || slot == null) return;
		levelL.Text = $"{slot} plays at {main.Audio.LevelOf(slot) * 100:0} % here" + (playing != null ? $" · candidate {playing}" : " · the current sound") + " · (volume follows the place, time and weather, as in the game)";
	}
}
