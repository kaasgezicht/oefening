using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// When the next exhaust beats fall, worked out ahead from the turn of the wheel: a frame comes only every 16 ms or more, and a beat that waits for one sounds lame.
/// Each beat is handed out once, a frame and a bit early (the shorter ahead, the less a slipping wheel can prove it wrong), with the time still to go (below 0: a frame came late)
public class BeatClock
{
	public const double Late = 0.06; public const int Fastest = 22;   // (more beats a second than this can't be told apart: every second or fourth one then)
	long last; int dir; public double Ahead { get; private set; } = 0.04;
	/// for another wheel: what this one counted says nothing about it
	public void Fresh() => dir = 0;
	/// x: how far the wheel has rolled (m), u: how fast now (m/s of real time, signed), one: metres between two beats, dt: how long the last frame took;
	/// end: where the wheel stands when the present tick is over (known already), and then: how fast it goes on from there
	public void Due(double x, double u, double one, double dt, double end, double then, Action<long, double> play)
	{
		Ahead = Math.Max(Math.Clamp(dt * 1.3, 0.022, 0.08), Ahead - dt * 0.1);   // (at once longer after a slow frame, slowly shorter)
		if (Math.Abs(u) < 0.02) return; int d = u > 0 ? 1 : -1; double k = x / one;
		if (d != dir || Math.Abs(k - last) > 6 + Math.Abs(u) / one * Ahead) { dir = d; last = (long)(d > 0 ? Math.Floor(k) : Math.Ceiling(k)); }
		int every = 1; while (Math.Abs(u) / one / every > Fastest) every *= 2;
		for (int i = 0; i < 64; i++) { long n = last + d; double at = n * one, t = (at - x) / u; if ((at - end) * d > 0) { if (then * d < 0.02) return; t = Math.Max(0, (end - x) / u) + (at - end) / then; } if (t >= Ahead) return; last = n; if (t > -Late && n % every == 0) play(n, t); }
	}
}

// The sounds of the trains, from recordings (tools/audio/trains.py, audio/SOURCES.md). The nearest four trains have a voice; each voice is one player at the chimney that
// plays the beats on top of each other, and a loop each for simmering and the cylinder cocks (on the line: TrainSound.Line.cs). Loudness follows the work the engine does, not its speed (docs/trains.md)
public partial class TrainSound : Node3D
{
	public const int Voices = 4, Many = 24; public const float Reach = 900; const float Lead = 0.1f;   // (Lead: silence at the start of each beat in the files)
	public sealed class Voice
	{
		public Train T; public AudioStreamPlayer3D Stack, Simmer, Hiss; public readonly BeatClock Beats = new(); public float SimmerV, HissV, Bark, Puff;
		public AudioStreamPlayer3D Cars, Roll, Hollow, Squeal; public readonly BeatClock[] Wheels = { new(), new(), new(), new(), new(), new(), new(), new() }; public readonly int[] On = { -1, -1 }; public readonly List<(float t, int which, float db)> Slack = new();
		public bool Blowing; public int Car, Clanks; public float RollV, HollowV, SquealV, HideE, HideC, Look, Sway, Pitch = 1; public bool Moving, Known, Known2, Inside; public float InFor = -1, GoIn = 1e9f, Still, Valve, Quiet; public float Shed = -1; public string Coming; public (char over, int style, float k) There, Front; public AudioStreamPlayer3D[] Players => new[] { Stack, Simmer, Hiss, Cars, Roll, Hollow, Squeal }; public int Played, Lost;
	}
	readonly List<Voice> voices = new(); readonly AudioStream[] bark = new AudioStream[8], puff = new AudioStream[8]; Main main; Trains trains; readonly List<(float d, Train t)> near = new();
	public IReadOnlyList<Voice> All => voices; public Voice Of(Train t) => voices.Find(v => v.T == t); public bool Ready { get; private set; }
	/// for the self-test: every beat as it is handed to the sound card (train, number of the beat, seconds to go)
	public Action<Train, long, double> Heard;
	public static AudioStream Whistle01;

	static AudioStreamWav Wav(string name, bool loop = false)
	{
		string p = $"res://audio/train/{name}.wav"; if (!ResourceLoader.Exists(p) || GD.Load<AudioStream>(p) is not AudioStreamWav w) return null;
		if (loop) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = (int)Math.Round(w.GetLength() * w.MixRate); } return w;
	}
	public void Init(Main m, Trains t)
	{
		main = m; trains = t; for (int i = 0; i < 8; i++) { bark[i] = Wav($"bark_{i + 1}"); puff[i] = Wav($"puff_{i + 1}"); }
		var simmer = Wav("simmer", true); var hiss = Wav("hiss", true); Whistle01 = Wav("whistle"); Ready = bark.All(b => b != null) && puff.All(b => b != null) && simmer != null && hiss != null && LineInit() && StandInit(); if (!Ready) return;
		for (int i = 0; i < Voices; i++)
		{
			AudioStreamPlayer3D P(AudioStream s, float size, float cut) { var p = new AudioStreamPlayer3D { Stream = s, UnitSize = size, MaxDistance = Reach, MaxDb = 0, Bus = Sfx.Bus, AttenuationFilterCutoffHz = cut, AttenuationFilterDb = -24 }; AddChild(p); return p; }
			voices.Add(new Voice { Stack = P(new AudioStreamPolyphonic { Polyphony = Many }, 26, 2600), Simmer = P(simmer, 9, 4000), Hiss = P(hiss, 14, 4000), Cars = P(new AudioStreamPolyphonic { Polyphony = Many }, 18, 3200), Roll = P(roll, 21, 3200), Hollow = P(hollow, 18, 3200), Squeal = P(squeal, 12, 3200) });
		}
	}
	/// how far the driving wheel has rolled as drawn now, and how fast in real time
	public static (double roll, double u, double end, double then) Wheel(Train tr, float a, int sp) { double p0 = (double)tr.PrevDist + tr.PrevSpin, p1 = (double)tr.Dist + tr.Spin; return (p0 + (p1 - p0) * a, (p1 - p0) / GameClock.Step * sp, p1, (tr.V + tr.Rev * Trains.SlipNext(tr, (float)GameClock.Step)) * sp); }
	/// how hard the steam is let go (0..1): what the engine pulls, of what it could
	public static float Bark(Train tr) => tr.Derailed != 0 ? 0 : Mathf.SmoothStep(0.05f, 0.6f, tr.Work);

	public void Step(float a, float dt)
	{
		if (!Ready) return; int sp = main.Clock.Speed; bool on = Settings.D.SoundFx && main.InGame && sp > 0; var cam = GetViewport()?.GetCamera3D(); var eye = cam == null ? Vector3.Zero : cam.GlobalPosition + Origin.Shift;
		// ---- who has a voice: the nearest; one that has it keeps it until another is a fifth nearer
		near.Clear(); if (on && cam != null) foreach (var t in trains.List) if (t.Pose.Length > 0) { float d = t.Pose[0].Origin.DistanceTo(eye); if (d < Reach) near.Add((Of(t) != null ? d * 0.8f : d, t)); }
		near.Sort((p, q) => p.d.CompareTo(q.d)); if (near.Count > Voices) near.RemoveRange(Voices, near.Count - Voices);
		foreach (var v in voices) if (v.T != null && !near.Exists(n => n.t == v.T)) Free(v);
		foreach (var (_, t) in near) if (Of(t) == null) voices.Find(v => v.T == null).T = t;
		if (on) Riding(dt, sp); foreach (var v in voices) if (v.T != null) { Run(v, a, dt, sp); Line(v, a, dt, sp, eye); Stand(v, dt, sp); }
	}
	void Free(Voice v) { v.T = null; v.SimmerV = v.HissV = v.RollV = v.HollowV = v.SquealV = v.HideE = v.HideC = v.Look = 0; v.Pitch = 1; v.Car = 0; v.Known = v.Known2 = false; v.InFor = -1; v.Shed = -1; v.GoIn = 1e9f; v.Still = v.Valve = v.Quiet = 0; v.Coming = null; v.Slack.Clear(); v.Beats.Fresh(); v.On[0] = v.On[1] = -1; foreach (var p in v.Players) p.Stop(); }

	void Run(Voice v, float a, float dt, int sp)
	{
		var tr = v.T; var k = LocoKind.Of(tr); var x = tr.Prev.Length == tr.Pose.Length ? tr.Prev[0].InterpolateWith(tr.Pose[0], a) : tr.Pose[0]; var o = Origin.Shift; v.Stack.GlobalPosition = x * k.Chim - o; v.Simmer.GlobalPosition = x * k.WhistleAt - o; v.Hiss.GlobalPosition = x * new Vector3(k.Drain.X, k.Drain.Y, 0) - o;
		if (!v.Stack.Playing) v.Stack.Play();
		// ---- the beats
		var (roll, u, end, then) = Wheel(tr, a, sp); float one = 2 * MathF.PI * k.R / 4, w = Bark(tr), pitch = k == LocoKind.Black ? 0.9f : 1.06f;   // (a bigger smokebox: a lower note)
		float rate = MathF.Abs((float)u) / one, less = rate > 8 ? -3 * MathF.Log2(Math.Min(rate, 22) / 8) : 0;   // (beats that run into each other add up)
		v.Bark = w; v.Puff = tr.Throttle < 0.03f || tr.Derailed != 0 ? 0 : 0.35f + 0.65f * Math.Min(1, tr.Work * 4);   // regulator shut: silence
		if (tr.Derailed == 0) v.Beats.Due(roll, u, one, dt, end, then, (n, t) =>
		{
			int i = (int)(((n % 8) + 8) % 8); if (v.Puff > 0) { Blow(v, v.Stack, puff[i], t, Mathf.LinearToDb(v.Puff) + less, pitch); if (w > 0.02f) Blow(v, v.Stack, bark[i], t, Mathf.LinearToDb(w) + less + (i % 4 == 0 ? 1 : 0), pitch); } Heard?.Invoke(tr, n, t);
		});
		// ---- the loops: steam round a standing engine, and the cocks open at a start, pulsing with the beat
		float still = 1 - Mathf.SmoothStep(0.5f, 6, MathF.Abs(tr.V)); Loop(v.Simmer, ref v.SimmerV, 0.25f + 0.75f * still, dt, 2);
		float at = (float)(Math.Abs(roll) / one % 1); v.Blowing = v.Valve > 0 && !TrainView.Drains(tr); Loop(v.Hiss, ref v.HissV, v.Blowing ? 1 : TrainView.Drains(tr) ? MathF.Abs(tr.V) < 0.05f ? 0.8f : 0.3f + 0.7f * MathF.Exp(-3 * at) : 0, dt, 12);
	}
	static void Loop(AudioStreamPlayer3D p, ref float now, float want, float dt, float quick)
	{
		now += (want - now) * Math.Min(1, dt * quick); if (now < 0.004f && want == 0) { now = 0; if (p.Playing) p.Stop(); return; }
		p.VolumeDb = Mathf.LinearToDb(now); if (!p.Playing) p.Play((float)(GD.Randf() * p.Stream.GetLength() * 0.9));
	}
	/// starts a beat so that its blow comes t seconds from now: the sound card takes new sounds only every few ms, so the silence before the blow is cut to fit
	void Blow(Voice v, AudioStreamPlayer3D p, AudioStream s, double t, float db, float pitch)
	{
		double wait = t - AudioServer.GetTimeToNextMix(); float from = (float)Math.Clamp(Lead - wait * pitch, 0, Lead + 0.06); Shot(v, p, s, from, db, pitch);
	}
	static void Shot(Voice v, AudioStreamPlayer3D p, AudioStream s, float from, float db, float pitch)
	{
		if (p.GetStreamPlayback() is AudioStreamPlaybackPolyphonic y && y.PlayStream(s, from, db, pitch) != AudioStreamPlaybackPolyphonic.InvalidId) v.Played++; else v.Lost++;
	}
	/// how many sounds play at once at most
	public static int Cap => Voices * (2 * Many + 5);
}
