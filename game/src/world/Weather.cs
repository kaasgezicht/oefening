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
	public class State { public float Cover, Dark, Low, Mist, Rain, Snow, Wind, Overcast, Storm; public State Copy() => (State)MemberwiseClone();
		public void Set(State a, State b, float m) { float M(float x, float y) => x + (y - x) * m; Cover = M(a.Cover, b.Cover); Dark = M(a.Dark, b.Dark); Low = M(a.Low, b.Low); Mist = M(a.Mist, b.Mist); Rain = M(a.Rain, b.Rain); Snow = M(a.Snow, b.Snow); Wind = M(a.Wind, b.Wind); Overcast = M(a.Overcast, b.Overcast); Storm = M(a.Storm, b.Storm); }
	}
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
	public static readonly string[] Names = { "moving", "auto", "clear", "fair", "cloudy", "overcast", "mist", "rain", "storm", "snow" };

	public string Mode = "auto";                 // moving (it travels over the world: WeatherMap), auto (the same everywhere, changing) or a fixed state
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

	// ---- weather that travels (plan step 13J): what falls depends on the place. Cur is then the weather where the player looks
	public WeatherMap Map; public double T; public Vector3 Here; float snowMean, snowT, farT = 3; bool fresh = true; public bool Moving => Mode == "moving" && Map != null;
	/// lightning in a storm elsewhere: where, and how far off
	public event Action<float, float, float> FarFlash;
	public float DayPart => DayAt(Hour()); static float DayAt(float h) { h = (h % 24 + 24) % 24; return Smooth(8.5f, 10.5f, h) * (1 - Smooth(19.5f, 21.5f, h)); }
	/// hours of the day per second of the weather (Clock.TimeSpeed)
	public Func<float> HourRate = () => 30 / 3600f;
	readonly State tmp = new();
	/// the weather at a place (the same everywhere unless it travels)
	public State At(float x, float z) { if (!Moving) return Cur; var s = new State(); Map.Get(x, z, T, SeasonW, DayPart, s); return s; }
	/// the weather at a place in so many seconds from now, and its name
	public (string name, State s) Ahead(float x, float z, float secs) { if (!Moving) return (Name, Cur); var s = new State(); return (Map.Get(x, z, T + secs, SeasonW, DayAt(Hour() + secs * HourRate()), s), s); }
	/// the forecast for a place: what it will be after so many hours of the clock (when the clock's days stand still: as if they went at their usual pace)
	public string Forecast(float x, float z, float hours) { float r = HourRate(); return Ahead(x, z, hours / (r > 0 ? r : 30 / 3600f)).name; }
	/// every picture: the player looks there now (also while the game is paused). It goes over to the weather there in a second or two
	public void Look(Vector3 at, float dt) { Here = at; if (Moving) Toward(1 - MathF.Exp(-dt * 1.6f)); }
	void Toward(float k)
	{
		var c = Cur; Name = Map.Get(Here.X, Here.Z, T, SeasonW, DayPart, tmp); if (fresh) { k = 1; fresh = false; } c.Set(c.Copy(), tmp, k);
		// how wet the ground is here: what has fallen in the last eight minutes, by the same sums as in Step
		float w = 0, win = SeasonW[3]; for (int i = 16; i >= 1; i--) { Map.Get(Here.X, Here.Z, T - i * 30, SeasonW, DayPart, tmp); w = Math.Clamp(w + (tmp.Rain > 0.1f ? 30f / 40 * tmp.Rain : -30f / (200 + 300 * win)), 0, 1); } Wet += (w - Wet) * k;
	}
	void MoveOn(float dt)
	{
		T += dt; Toward(Math.Min(1, dt / 2));
		// snow lies everywhere alike (one number for every shader): it follows what falls over the whole world
		if ((snowT -= dt) <= 0) { snowT = 5; float s = 0; float W = World; for (int j = 0; j < 5; j++) for (int i = 0; i < 5; i++) { Map.Get((i + 0.5f) * W / 5, (j + 0.5f) * W / 5, T, SeasonW, DayPart, tmp); s += tmp.Snow; } snowMean = s / 25; }
		if ((farT -= dt) <= 0) { farT = 1.2f + R() * 3.5f; if (Lightning) for (int i = 0; i < 14; i++) { float a = R() * MathF.Tau, d = 2000 + R() * 13000, x = Here.X + MathF.Cos(a) * d, z = Here.Z + MathF.Sin(a) * d; Map.Get(x, z, T, SeasonW, DayPart, tmp); if (tmp.Storm > 0.6f) { FarFlash?.Invoke(x, z, d); break; } } }
	}
	public float World = 8192;
	/// how much of a year each kind of weather takes in "Changing", per season (its own rules, drawn 6000 times)
	public static float[][] Shares(string[] names)
	{
		var all = new float[4][]; for (int s = 0; s < 4; s++) { string se = GameClock.SeasonNames[s]; float h = 0; var w = new Weather { Season = () => se, Hour = () => h }; var n = new float[names.Length]; for (int i = 0; i < 6000; i++) { h = w.R() * 24; w.Name = w.PickNext(); n[Array.IndexOf(names, w.Name)] += 1f / 6000; } all[s] = n; }
		return all;
	}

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
		if (Moving) MoveOn(dt); else if (Mode == "auto" || Mode == "moving") { AutoT -= dt; if (AutoT <= 0) { Name = PickNext(); AutoT = Pace * (0.6f + R() * 0.8f); Log.Info($"weather turning {Name}"); } }
		else Name = Mode;
		if (!Moving) fresh = false; var tg = Moving ? Cur : WX.GetValueOrDefault(Name, WX["fair"]); float k = Math.Min(1, dt / Math.Max(1, Blend)); var c = Cur;
		c.Cover += (tg.Cover - c.Cover) * k; c.Dark += (tg.Dark - c.Dark) * k; c.Low += (tg.Low - c.Low) * k; c.Mist += (tg.Mist - c.Mist) * k; c.Rain += (tg.Rain - c.Rain) * k;
		c.Snow += (tg.Snow - c.Snow) * k; c.Wind += (tg.Wind - c.Wind) * k; c.Overcast += (tg.Overcast - c.Overcast) * k; c.Storm += (tg.Storm - c.Storm) * k;
		int si = Array.IndexOf(new[] { "spring", "summer", "autumn", "winter" }, Season());
		for (int i = 0; i < 4; i++) SeasonW[i] += ((i == si ? 1 : 0) - SeasonW[i]) * Math.Min(1, dt / 10);
		float win = SeasonW[3], warm = SeasonW[1] + SeasonW[0] * 0.6f;
		if (!Moving) Wet = Math.Clamp(Wet + (c.Rain > 0.1f ? dt / 40 * c.Rain : -dt / (200 + 300 * win)), 0, 1);
		float sc = SnowCover, falls = Moving ? snowMean : c.Snow;
		if (falls > (Moving ? 0.02f : 0.1f)) sc += dt / 360 * falls * SnowRate; else if (win > 0.6f) sc -= dt / 3000 * (c.Rain > 0.1f ? 8 : 1); else sc -= dt / (90 + 120 * (1 - warm)) * (1 - win * 0.8f);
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
	public (float cover, float dark, float low, float mist, float rain, float snow, float wind, float overcast, float storm) Eff() => Eff(Cur);
	/// the same at a place
	public (float cover, float dark, float low, float mist, float rain, float snow, float wind, float overcast, float storm) Eff(float x, float z) => Eff(At(x, z));
	(float cover, float dark, float low, float mist, float rain, float snow, float wind, float overcast, float storm) Eff(State c)
	{
		float h = Hour();
		float dawn = Smooth(3.8f, 5.6f, h) * (1 - Smooth(8.2f, 10.2f, h)) * (1 - c.Rain) * (c.Cover < 0.8f ? 1 : 0.4f);
		float mist = Math.Clamp(c.Mist + dawn * 0.65f * (1 - SeasonW[1] * 0.3f), 0, 1.4f) * MistAmt;
		return (c.Cover, c.Dark, c.Low, mist, c.Rain * Precip, c.Snow * Precip, WindStrength * (0.5f + c.Wind), c.Overcast, c.Storm);
	}

	/// that weather at once, everywhere
	public void SetNow(string name) { if (Mode == "moving") Mode = "auto"; Name = name; Cur = WX.GetValueOrDefault(name, WX["fair"]).Copy(); AutoT = Pace; }
	public class Saved { public string Mode { get; set; } public string Name { get; set; } public float Wet { get; set; } public float SnowCover { get; set; } public float Ice { get; set; } public float AutoT { get; set; } public double T { get; set; } }
	public Saved Save() => new() { Mode = Mode, Name = Name, Wet = Wet, SnowCover = SnowCover, Ice = Ice, AutoT = AutoT, T = T };
	public void Load(Saved s) { if (s == null) return; SetNow(s.Name ?? "fair"); Mode = s.Mode ?? "auto"; if (s.T > 0) T = s.T; fresh = true; Wet = s.Wet; SnowCover = s.SnowCover; Ice = s.Ice; AutoT = s.AutoT > 0 ? s.AutoT : Pace; }
	static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
}
