using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The weather (the web's weather.js): clear, fair, cloudy, overcast, mist, rain, thunderstorm, snow. In auto mode it wanders between
// them with the season (snow in winter, storms in summer, mist at dawn), every state's numbers blending over WeatherBlend seconds.
// Keeps the wet ground, the snow cover and lake ice, lightning (strikes and sheet lightning with their thunder) and the rainbow
// after a shower. Plain C# on the game step; WeatherView draws it, Audio plays it.
public class Weather
{
	public class State { public float Cover, Dark, Low, Mist, Rain, Snow, Wind, Overcast, Storm; public State Copy() => (State)MemberwiseClone(); }
	static State S(float cover, float dark, float low, float mist, float rain, float snow, float wind, float overcast, float storm) =>
		new() { Cover = cover, Dark = dark, Low = low, Mist = mist, Rain = rain, Snow = snow, Wind = wind, Overcast = overcast, Storm = storm };
	public static readonly Dictionary<string, State> WX = new()
	{
		["clear"] = S(.1f, 0, 0, 0, 0, 0, .3f, 0, 0), ["fair"] = S(.34f, .02f, .08f, 0, 0, 0, .45f, .05f, 0),
		["cloudy"] = S(.62f, .12f, .22f, .06f, 0, 0, .55f, .28f, 0), ["overcast"] = S(.92f, .3f, .42f, .18f, 0, 0, .6f, .72f, 0),
		["mist"] = S(.22f, .04f, .5f, 1, 0, 0, .12f, .3f, 0), ["rain"] = S(1, .52f, .55f, .28f, .85f, 0, .8f, .85f, 0),
		["storm"] = S(1, .78f, .7f, .2f, 1.3f, 0, 1.5f, .95f, 1), ["snow"] = S(.95f, .22f, .45f, .3f, 0, 1, .45f, .72f, 0),
	};
	static readonly Dictionary<string, string[]> Next = new()
	{
		["clear"] = new[] { "clear", "fair", "fair", "cloudy" }, ["fair"] = new[] { "clear", "fair", "cloudy", "cloudy", "mist" },
		["cloudy"] = new[] { "fair", "overcast", "cloudy", "rain" }, ["overcast"] = new[] { "cloudy", "rain", "rain", "storm", "mist", "snow" },
		["mist"] = new[] { "clear", "fair", "cloudy" }, ["rain"] = new[] { "overcast", "cloudy", "storm", "rain" }, ["storm"] = new[] { "rain", "overcast" },
		["snow"] = new[] { "overcast", "snow", "cloudy", "snow" },
	};
	public static readonly string[] Names = { "auto", "clear", "fair", "cloudy", "overcast", "mist", "rain", "storm", "snow" };

	public string Mode = "auto";                 // auto or a fixed state
	public string Name = "fair";
	public State Cur = WX["fair"].Copy();
	public float AutoT = 60, Pace = 420, Blend = 40;   // seconds a state lasts (about), seconds to blend into the next
	public float WindStrength = 0.55f, Precip = 1, MistAmt = 1, SnowRate = 1;
	public float Wet, SnowCover, Ice, Flash, Rainbow; float rainbowT, rainMemo, nextFlash = 5;
	public float[] SeasonW = { 0, 1, 0, 0 };
	public Func<string> Season = () => "summer";
	public Func<float> Hour = () => 12;
	public Func<float> SunY = () => 0.5f;
	public bool Lightning = true;
	/// a lightning strike (bolt: true) or sheet lightning, how far from the camera (metres) — WeatherView draws it, Audio thunders
	public event Action<bool, float> Strike;
	readonly Random rnd = new(11); float R() => (float)rnd.NextDouble();

	public string Label => Name switch { "mist" => "misty", "storm" => "thunderstorm", _ => Name };

	string PickNext()
	{
		string se = Season(); float h = Hour(); var opts = new List<string>(Next.GetValueOrDefault(Name, new[] { "fair" }));
		if (se == "summer") opts.AddRange(new[] { "clear", "fair" }); if (se == "autumn") opts.AddRange(new[] { "rain", "mist", "overcast" });
		if (se == "spring") opts.AddRange(new[] { "fair", "rain" }); if (se == "winter") opts.AddRange(new[] { "snow", "overcast" });
		var nx = opts[rnd.Next(opts.Count)];
		if (se == "winter" && (nx == "rain" || nx == "storm")) nx = R() < 0.75f ? "snow" : "overcast"; if (se != "winter" && nx == "snow") nx = se == "summer" ? "rain" : "overcast";
		if (h > 4 && h < 9 && (nx == "clear" || nx == "fair") && R() < 0.4f) nx = "mist";
		return nx;
	}

	/// one game step (seconds of game time)
	public void Step(float dt, float camDist = 600)
	{
		if (Mode == "auto") { AutoT -= dt; if (AutoT <= 0) { Name = PickNext(); AutoT = Pace * (0.6f + R() * 0.8f); Log.Info($"weather turning {Name}"); } }
		else Name = Mode;
		var tg = WX.GetValueOrDefault(Name, WX["fair"]); float k = Math.Min(1, dt / Math.Max(1, Blend)); var c = Cur;
		c.Cover += (tg.Cover - c.Cover) * k; c.Dark += (tg.Dark - c.Dark) * k; c.Low += (tg.Low - c.Low) * k; c.Mist += (tg.Mist - c.Mist) * k; c.Rain += (tg.Rain - c.Rain) * k;
		c.Snow += (tg.Snow - c.Snow) * k; c.Wind += (tg.Wind - c.Wind) * k; c.Overcast += (tg.Overcast - c.Overcast) * k; c.Storm += (tg.Storm - c.Storm) * k;
		int si = Array.IndexOf(new[] { "spring", "summer", "autumn", "winter" }, Season());
		for (int i = 0; i < 4; i++) SeasonW[i] += ((i == si ? 1 : 0) - SeasonW[i]) * Math.Min(1, dt / 10);
		float win = SeasonW[3], warm = SeasonW[1] + SeasonW[0] * 0.6f;
		Wet = Math.Clamp(Wet + (c.Rain > 0.1f ? dt / 40 * c.Rain : -dt / (200 + 300 * win)), 0, 1);
		float sc = SnowCover;
		if (c.Snow > 0.1f) sc += dt / 360 * c.Snow * SnowRate; else if (win > 0.6f) sc -= dt / 3000 * (c.Rain > 0.1f ? 8 : 1); else sc -= dt / (90 + 120 * (1 - warm)) * (1 - win * 0.8f);
		SnowCover = Math.Clamp(sc, 0, 1); Ice = Math.Clamp(Ice + (win > 0.6f ? dt / 40 : -dt / 25), 0, 1);
		// lightning: a strike (55 %) or sheet lightning every 2–10 s in a storm
		Flash = Math.Max(0, Flash - dt * 6);
		if (c.Storm > 0.5f && Lightning)
		{
			nextFlash -= dt;
			if (nextFlash <= 0) { bool bolt = R() < 0.55f; float d = bolt ? 150 + R() * 900 : 200 + R() * 1400; Flash = bolt ? 1 : 0.5f; Strike?.Invoke(bolt, d); nextFlash = 2 + R() * 8; }
		}
		// a rainbow after a shower when the sun comes out low
		if (c.Rain > 0.35f) rainMemo = 120; else rainMemo = Math.Max(0, rainMemo - dt);   // (40 s in the web: the rain took longer than that to blend away)
		float sy = SunY(); bool sunUp = sy > 0.05f && sy < 0.6f;
		if (rainMemo > 0 && c.Rain < 0.08f && sunUp && rainbowT <= 0 && c.Overcast < 0.75f) { rainbowT = 55; rainMemo = 0; Log.Info("rainbow"); }
		rainbowT -= dt; Rainbow += ((rainbowT > 0 && sunUp ? 0.85f : 0) - Rainbow) * Math.Min(1, dt / 4);
	}

	/// what the world sees (the web's eff()): mist grows at dawn, wind and precipitation by the settings
	public (float cover, float dark, float low, float mist, float rain, float snow, float wind, float overcast, float storm) Eff()
	{
		var c = Cur; float h = Hour();
		float dawn = Smooth(3.8f, 5.6f, h) * (1 - Smooth(8.2f, 10.2f, h)) * (1 - c.Rain) * (c.Cover < 0.8f ? 1 : 0.4f);
		float mist = Math.Clamp(c.Mist + dawn * 0.65f * (1 - SeasonW[1] * 0.3f), 0, 1.4f) * MistAmt;
		return (c.Cover, c.Dark, c.Low, mist, c.Rain * Precip, c.Snow * Precip, WindStrength * (0.5f + c.Wind), c.Overcast, c.Storm);
	}

	public void SetNow(string name) { Name = name; Cur = WX.GetValueOrDefault(name, WX["fair"]).Copy(); AutoT = Pace; }
	public class Saved { public string Mode { get; set; } public string Name { get; set; } public float Wet { get; set; } public float SnowCover { get; set; } public float Ice { get; set; } public float AutoT { get; set; } }
	public Saved Save() => new() { Mode = Mode, Name = Name, Wet = Wet, SnowCover = SnowCover, Ice = Ice, AutoT = AutoT };
	public void Load(Saved s) { if (s == null) return; Mode = s.Mode ?? "auto"; SetNow(s.Name ?? "fair"); Wet = s.Wet; SnowCover = s.SnowCover; Ice = s.Ice; AutoT = s.AutoT > 0 ? s.AutoT : Pace; }
	static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
}
