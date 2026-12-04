using System;

namespace Trein;

// Game time. The simulation runs in fixed 0.1 s steps (Tick), Speed times as fast as real time (0 = paused, up to 8×); the clock
// of the day runs TimeSpeed times faster than the simulation (the web version's time speed, 30× by default: a day in 48 minutes).
public class GameClock
{
	public const double Step = 0.1;
	public static readonly int[] Speeds = { 0, 1, 2, 4, 8 };
	public int Speed = 1;
	public double SimTime;                 // seconds simulated
	public int Day;                        // whole days played
	public float TimeOfDay = 10.5f;        // hours
	public float TimeSpeed = 30f;
	public string Season = "summer";
	public int TicksLastFrame;
	double acc;
	public event Action<double> Tick;
	public event Action NewDay;

	/// how far between the last tick and the next (for drawing moving things smoothly)
	public float Alpha => (float)(acc / Step);

	public void Advance(double real)
	{
		TicksLastFrame = 0;
		if (Speed <= 0) return;
		acc += Math.Min(real, 0.25) * Speed;
		while (acc >= Step)
		{
			if (TicksLastFrame >= 48) { acc = 0; break; }   // a long stall: drop time rather than freeze catching up
			acc -= Step; SimTime += Step; TicksLastFrame++;
			TimeOfDay += (float)(Step * TimeSpeed / 3600);
			if (TimeOfDay >= 24) { TimeOfDay -= 24; Day++; NewDay?.Invoke(); }
			Tick?.Invoke(Step);
		}
	}

	/// the clock as drawn: between ticks too
	public float ShownTime => Speed > 0 ? (TimeOfDay + (float)(acc * TimeSpeed / 3600)) % 24 : TimeOfDay;

	public string Text => $"Day {Day + 1} · {(int)ShownTime:00}:{(int)(ShownTime % 1 * 60):00}";

	public static readonly string[] SeasonNames = { "spring", "summer", "autumn", "winter" };
	public float[] SeasonWeights() { var w = new float[4]; w[Math.Max(0, Array.IndexOf(SeasonNames, Season))] = 1; return w; }
}
