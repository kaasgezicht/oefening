using Godot;
using System;

namespace Trein;

// Sounds at a stand and at stations (plan step 13E3): doors, the guard's whistle, the air pump, the injector, now and then the safety valve; and a short whistle before a tunnel, a crossing or a station
public partial class TrainSound
{
	readonly AudioStream[] door = new AudioStream[2], hammer = new AudioStream[2]; AudioStream guard, pump, injector, toot, tootGreen;
	/// for the self-test: what was played last on which train
	public Action<Train, string> Said; public Action<Train> Tooted;
	/// seconds of standing at which the pump works, the injector is opened, the safety valve lifts and shuts
	public const float PumpFrom = 2, PumpTo = 13, Stroke = 0.78f, Feed = 15, ValveFrom = 20, ValveTo = 28, Again = 90;

	public static readonly float[] Strokes = { 0, 0.62f, 1.22f, 1.86f, 3.1f, 3.38f, 4.0f };   // seconds within a round of 6.5

	bool StandInit()
	{
		for (int i = 0; i < 2; i++) { door[i] = Wav($"door_{i + 1}"); hammer[i] = Wav($"hammer_{i + 1}"); } guard = Wav("guard"); pump = Wav("pump"); injector = Wav("injector"); toot = Wav("toot"); tootGreen = Wav("toot_green");
		return Array.TrueForAll(door, d => d != null) && Array.TrueForAll(hammer, d => d != null) && guard != null && pump != null && injector != null && toot != null && tootGreen != null;
	}
	/// seconds until the train may leave its station (a large number: it isn't standing at one)
	public float ToGo(Train tr)
	{
		if (!tr.Auto || !tr.Arrived) return 1e9f; float until = 0; if (tr.DepAt >= 0) { until = ((tr.DepAt - trains.MinuteOfDay()) % 1440 + 1440) % 1440; if (until > 720) until = 0; until = until * 60 / Math.Max(trains.TimeSpeed(), 0.01f); }
		return Math.Max(Trains.DwellTime - tr.Dwell, until);
	}
	/// not every stop is alike: at one in three the boiler has steam to spare
	static bool Spare(Train tr) => (tr.Id + tr.LastStation) % 3 == 0;

	void Stand(Voice v, float dt, int sp)
	{
		var tr = v.T; float step = dt * sp; if (tr.Derailed != 0) { v.Still = 0; v.Valve = 0; return; }
		void Say(AudioStreamPlayer3D p, AudioStream s, float db, float pitch, string what) { Shot(v, p, s, 0, db, pitch); Said?.Invoke(tr, what); }
		// ---- people: doors as it has stopped, doors before it goes, then the guard
		bool people = tr.Veh.Exists(q => q.Kind == "coach"); float in0 = v.InFor, go0 = v.GoIn; v.InFor = tr.Auto && tr.Arrived ? tr.Dwell : -1; v.GoIn = ToGo(tr);
		if (people && v.Known2 && v.InFor >= 0) for (int i = 0; i < 3; i++) if (in0 < 0.8f + i * 0.7f && v.InFor >= 0.8f + i * 0.7f) Say(v.Cars, door[i % 2], -5 - 2 * i, 1.12f - 0.05f * i, "door");
		if (people && v.Known2 && go0 < 1e8f && v.GoIn < 1e8f) { for (int i = 0; i < 4; i++) { float at = 4.4f - i * 0.55f; if (go0 > at && v.GoIn <= at) Say(v.Cars, door[(i + 1) % 2], -1.5f * i, 0.95f + 0.04f * i, "door"); } if (go0 > 2 && v.GoIn <= 2) Say(v.Cars, guard, 0, 1, "guard"); }
		v.Known2 = true;
		// ---- in the shed: the smith at work, a few strokes and a rest
		if (tr.ShopT < 0) v.Shed = -1; else { float h0 = v.Shed; v.Shed = tr.ShopT; if (h0 >= 0) for (int i = 0; i < Strokes.Length; i++) for (int k = 0; k < 6; k++) { float at = 4 + k * 6.5f + Strokes[i]; if (h0 < at && v.Shed >= at) Say(v.Cars, hammer[(i + k) % 2], -2 - i % 3, 0.94f + 0.03f * ((i * 2 + k) % 4), "hammer"); } }
		// ---- the engine
		if (MathF.Abs(tr.V) > 0.05f) { v.Still = 0; v.Valve = 0; return; }
		float s0 = v.Still; v.Still += step; float a = s0 % Again, b = a + v.Still - s0; bool At(float t) => a < t && b >= t; bool Spare1 = Spare(tr);
		if (b > PumpFrom && a < PumpTo && MathF.Floor((a - PumpFrom) / Stroke) != MathF.Floor((b - PumpFrom) / Stroke)) Say(v.Stack, pump, -3, 1, "pump");
		if (At(Feed)) Say(v.Stack, injector, -2, 1, "injector"); bool up = Spare1 && a > ValveFrom && a < ValveTo; if (up && v.Valve == 0) Said?.Invoke(tr, "valve"); v.Valve = up ? 1 : 0;
	}

	/// a machine-driven train whistles shortly before a tunnel, a level crossing and a station; not twice within 15 s
	void Warn(Voice v, float gone)
	{
		var tr = v.T; v.Quiet -= gone; float V = MathF.Abs(tr.V); string next = tr.Auto && V > 5 && tr.Derailed == 0 ? Ahead(tr, Math.Clamp(V * 7, 60, 200)) : null; if (next == v.Coming) return; v.Coming = next; if (next == null || v.Quiet > 0 || v.There.over == 't' && v.Front.over == 't') return;
		v.Quiet = 15; bool three = trains.Fitted("trainwhistle"), black = LocoKind.Of(tr) == LocoKind.Black; main.World.TrainsView.Sfx.Play(three ? main.World.TrainsView.Sfx.Whistle3 : black ? toot : tootGreen, tr.Pose[0] * LocoKind.Of(tr).Chim, -7); Tooted?.Invoke(tr); Said?.Invoke(tr, "whistle: " + next.Split(' ')[0]);
	}
	/// what lies so many metres before the train: "tunnel", "crossing …", "station …" or nothing
	public string Ahead(Train tr, float d)
	{
		if (trains.Before(tr, d) is not { } p) return null; if (p.tunnel) return "tunnel";
		foreach (var st in trains.StationsOn(p.seg)) if (MathF.Abs(st.T - p.t) < 15) return "station " + st.Id;
		if (main.World.Crossings is { } C) foreach (var c in C.Near(p.at.X, p.at.Z)) if (!c.Under && new Vector2(c.X - p.at.X, c.Z - p.at.Z).Length() < 14) return $"crossing {c.X:0} {c.Z:0}";
		return null;
	}
}
