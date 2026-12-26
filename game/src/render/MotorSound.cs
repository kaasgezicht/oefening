using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The motors of boats and aircraft (plan step 13G): recordings of real ones (game/audio/motor, made by tools/audio/motors.py). A motor is a few loops at a known firing rate; the two nearest to
// the revs sound together, stretched to exactly those revs, so that nothing jumps over the whole range. Revs come and go with some weight, load makes it louder, a cabin or the water makes it dull.
// Two voices: the one you are in, and the nearest boat that sails by itself.
public partial class MotorSound : Node3D
{
	public sealed class Kind
	{
		public string Name, Start, Stop; public (string file, float hz)[] Loops; public float Idle, Full, StartT, Db, Inertia = 1;   // Idle, Full: firing rate (Hz); StartT: seconds the starter works before it runs
		public AudioStreamWav[] Wav; public AudioStreamWav StartW, StopW;
	}
	public static readonly Kind Boat = new() { Name = "boat", Loops = new[] { ("boat_low", 29.2f), ("boat_mid", 37.5f), ("boat_high", 62.5f) }, Idle = 25, Full = 68, Start = "boat_start", Stop = "boat_stop", StartT = 0.75f, Db = -5 };
	public static readonly Kind Radial = new() { Name = "radial", Loops = new[] { ("plane_low", 73f), ("plane_mid", 108.5f), ("plane_high", 151.5f) }, Idle = 66, Full = 178, Start = "plane_start", StartT = 2.2f, Db = -8 };   // nine cylinders: revs a minute × 0.075
	public static readonly Kind Four = new() { Name = "water bomber", Loops = new[] { ("four", 127.1f) }, Idle = 78, Full = 146, Start = "plane_start", StartT = 2.2f, Db = -8, Inertia = 1.6f };
	public static readonly Kind Rotor = new() { Name = "helicopter", Loops = new[] { ("heli", 105.3f) }, Idle = 42, Full = 118, StartT = 0.3f, Db = -7, Inertia = 1.4f };
	public static readonly Kind[] Kinds = { Boat, Radial, Four, Rotor };

	/// how loud each loop is at these revs (equal power: the sum of the squares is 1)
	public static void Blend(Kind k, float hz, Span<float> g)
	{
		int n = k.Loops.Length; g[..n].Clear(); if (hz <= k.Loops[0].hz || n == 1) { g[0] = 1; return; } if (hz >= k.Loops[n - 1].hz) { g[n - 1] = 1; return; }
		int i = 0; while (hz > k.Loops[i + 1].hz) i++; float u = MathF.Log(hz / k.Loops[i].hz) / MathF.Log(k.Loops[i + 1].hz / k.Loops[i].hz); u = Math.Clamp((u - 0.2f) / 0.6f, 0, 1); (g[i + 1], g[i]) = MathF.SinCos(u * MathF.PI / 2);
	}
	/// of a motor at these revs under this load (0..1), as a factor
	public static float Loud(Kind k, float hz, float load) => Mathf.DbToLinear(-9 + 6 * Math.Clamp((hz - k.Idle) / (k.Full - k.Idle), 0, 1) + 3 * Math.Clamp(load, 0, 1)) * Math.Clamp((hz / k.Idle - 0.45f) / 0.5f, 0, 1);

	public sealed class Voice
	{
		public object Of; public Kind K; public bool On, Inside; public float Hz, Load, Level, StartT, Want; public Vector3 At; public readonly float[] G = new float[3]; public readonly AudioStreamPlayer3D[] P = new AudioStreamPlayer3D[3]; public AudioStreamPlayer3D One; public int Starts, Stops;
		public float Out => K == null ? 0 : Level * Loud(K, Hz, Load);
	}
	public readonly Voice Mine = new(), Other = new(); AudioStreamPlayer wind; public float Wind { get; private set; } public float Cut { get; private set; } = 16000; public bool Ready { get; private set; }
	Main main; AudioEffectLowPassFilter dull; static readonly StringName bus = "Motor";

	public void Init(Main m)
	{
		main = m; Ready = true; foreach (var k in Kinds) { k.Wav = Array.ConvertAll(k.Loops, l => Wav(l.file, true)); k.StartW = Wav(k.Start); k.StopW = Wav(k.Stop); Ready &= Array.TrueForAll(k.Wav, w => w != null); }
		int b = AudioServer.GetBusIndex(bus); if (b < 0) { var to = Sfx.Bus; b = AudioServer.BusCount; AudioServer.AddBus(b); AudioServer.SetBusName(b, bus); AudioServer.SetBusSend(b, to); AudioServer.AddBusEffect(b, new AudioEffectLowPassFilter { CutoffHz = 16000, Resonance = 0.4f }); }
		dull = AudioServer.GetBusEffect(b, 0) as AudioEffectLowPassFilter;
		foreach (var v in new[] { Mine, Other }) { AudioStreamPlayer3D New() { var p = new AudioStreamPlayer3D { Bus = bus, UnitSize = 16, MaxDistance = 500, AttenuationFilterCutoffHz = 6000, PanningStrength = v == Mine ? 0.3f : 1 }; AddChild(p); return p; } for (int i = 0; i < 3; i++) v.P[i] = New(); v.One = New(); }
		wind = new AudioStreamPlayer { Bus = Sfx.Bus, VolumeDb = -80 }; if (GD.Load<AudioStream>("res://audio/amb/storm_wind.ogg") is AudioStreamOggVorbis w) { w.Loop = true; wind.Stream = w; } AddChild(wind);
	}
	static AudioStreamWav Wav(string name, bool loop = false)
	{
		string p = $"res://audio/motor/{name}.wav"; if (name == null || !ResourceLoader.Exists(p) || GD.Load<AudioStream>(p) is not AudioStreamWav w) return null;
		if (loop) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = (int)Math.Round(w.GetLength() * w.MixRate); } return w;
	}

	public static Kind Of(Plane p) => p.K == Plane.Heli ? Rotor : p.K == Plane.CL415 ? Four : Radial;
	/// firing rate asked of the aircraft's engine
	public static float HzOf(Plane p) => p.K == Plane.Heli ? Math.Clamp(p.Rpm / 1520 * 105.3f, 30, 122) : p.K == Plane.CL415 ? 78 + 60 * p.Thr + Math.Min(8, p.V.Length() * 0.08f) : p.Rpm * 0.075f;
	/// and of the boat's: by the throttle for the one you steer, by its speed for the others. Astern it turns at more than half
	public static float HzOf(Fishing f, Coast.Boat b) => b == f.Drv ? Boat.Idle + (Boat.Full - Boat.Idle) * MathF.Min(1, MathF.Abs(f.InThr) * (f.InThr < 0 ? 0.6f : 1)) : Boat.Idle + (Boat.Full - Boat.Idle) * 0.8f * Math.Clamp(MathF.Abs(f.Of(b).V) / Fishing.Speed, 0, 1);

	/// one step of a voice; the revs rise and fall with some weight, starting takes its time and stopping is not at once
	public static void Turn(Voice v, bool on, float want, float dt)
	{
		var k = v.K; v.Want = want; v.On = on; if (k == null) return;
		if (on && v.StartT > 0) { v.StartT -= dt; v.Hz = k.Idle * 0.6f; v.Level = 0; return; }
		float to = on ? want : k.Idle * 0.4f, up = to > v.Hz ? 0.9f : 1.1f; v.Hz *= MathF.Exp(Math.Clamp(MathF.Log(to / Math.Max(v.Hz, 1)) * 3, -up, up) * dt / k.Inertia);
		v.Load += (Math.Clamp(on ? 0.35f * (want - k.Idle) / (k.Full - k.Idle) + 2.5f * MathF.Max(0, want / v.Hz - 1) : 0, 0, 1) - v.Load) * Math.Min(1, dt * 3);
		v.Level = on ? Math.Min(1, v.Level + dt * 1.5f) : Math.Max(0, v.Level - dt * 0.8f);
	}

	void Set(Voice v, object of, Kind k, bool on, bool starts)
	{
		if (of == v.Of && on == v.On) return;
		if (on && of != v.Of) { v.On = true; v.Of = of; v.K = k; v.Level = 0; v.Load = 0; v.Hz = k.Idle; v.StartT = starts ? k.StartT : 0; if (starts) { v.Starts++; Shot(v, k.StartW, k.Db); } }
		else if (!on && v.On) { if (v == Mine && v.StartT <= 0 && v.K.StopW != null) { v.Stops++; Shot(v, v.K.StopW, v.K.Db - 2); } v.StartT = 0; v.Of = null; v.On = false; }
	}
	void Shot(Voice v, AudioStream s, float db) { if (s == null || !Settings.D.SoundFx) return; v.One.Stream = s; v.One.VolumeDb = db; v.One.Position = v.At; v.One.Play(); }

	public override void _Process(double delta) { using var __prof = Prof.S("Motor"); Step((float)Math.Min(delta, 0.1)); }
	public void Step(float dt)
	{
		if (!Ready || main.World is not { } W) return; bool run = main.InGame && main.Clock.Speed > 0; var F = W.Fishing; var PL = W.Plane; var ear = main.Cam.GlobalPosition;
		// ---- the one you are in
		if (PL?.On == true && !PL.Crashed) { Mine.At = PL.P; bool air = PL.OnG == 0 && PL.V.Length() > 15; Set(Mine, PL.K, Of(PL), true, !air); Mine.Inside = main.UiNode?.PlaneCam == "cockpit"; if (run) Turn(Mine, true, HzOf(PL), dt); }
		else if (F?.Drv is { } b) { Mine.At = new Vector3(b.X, b.Y + 1, b.Z); Set(Mine, b, Boat, true, true); Mine.Inside = main.Cam.Cab != null; if (run) Turn(Mine, true, HzOf(F, b), dt); }
		else { Set(Mine, null, null, false, false); Mine.Inside = false; if (run && Mine.K != null) Turn(Mine, false, 0, dt); }
		// ---- the nearest boat that sails by itself
		if (F != null)
		{
			Coast.Boat best = null; float bd = 320; foreach (var (q, s) in F.S) if (q != F.Drv && MathF.Abs(s.V) > 0.3f) { float d = new Vector3(q.X, q.Y, q.Z).DistanceTo(ear) - (q == Other.Of ? 25 : 0); if (d < bd) { bd = d; best = q; } }
			if (best != null && (Other.Of == best || Other.Level <= 0)) { Other.At = new Vector3(best.X, best.Y + 1, best.Z); Set(Other, best, Boat, true, false); if (run) Turn(Other, true, HzOf(F, best), dt); }
			else { Set(Other, null, null, false, false); if (run && Other.K != null) Turn(Other, false, 0, dt); }
		}
		// ---- to the loudspeakers
		bool under = W.UnderView?.On == true; float cut = CutFor(under, Mine); Cut = MathF.Exp(Mathf.Lerp(MathF.Log(Cut), MathF.Log(cut), Math.Min(1, dt * 6))); if (dull != null && MathF.Abs(dull.CutoffHz - Cut) > Cut * 0.01f) dull.CutoffHz = Cut;
		Play(Mine, run); Play(Other, run);
		float want = run && PL?.On == true ? Math.Clamp((PL.V.Length() - 12) / 60, 0, 1) : 0; Wind += (want - Wind) * Math.Min(1, dt * 2); bool blow = Wind > 0.01f && Settings.D.SoundFx && wind.Stream != null; if (blow != wind.Playing) { if (blow) wind.Play(); else wind.Stop(); } if (blow) { wind.VolumeDb = Mathf.LinearToDb(Wind) - (Mine.Inside ? 16 : 10); wind.PitchScale = 0.9f + 0.5f * Wind; }
	}
	void Play(Voice v, bool run)
	{
		float o = run && Settings.D.SoundFx ? v.Out : 0; if (o > 0) Blend(v.K, v.Hz, v.G); v.One.StreamPaused = !run;
		for (int i = 0; i < 3; i++)
		{
			var p = v.P[i]; float g = o > 0 && i < v.K.Loops.Length ? o * v.G[i] : 0; if (g < 0.002f) { if (p.Playing) p.Stop(); continue; }
			if (p.Stream != v.K.Wav[i]) { p.Stop(); p.Stream = v.K.Wav[i]; } p.Position = v.At; p.PitchScale = v.Hz / v.K.Loops[i].hz; p.VolumeDb = Mathf.LinearToDb(g) + v.K.Db + 6; if (!p.Playing) p.Play(i * 0.37f);
		}
	}
	/// above what pitch (Hz) it is dulled: by the water, by the cabin you are in, or not at all
	public static float CutFor(bool under, Voice v) => under ? 420 : v.Of != null && v.Inside ? v.K == Boat ? 1500 : 2600 : 16000;
	/// is it to be heard at all (for the self-test)
	public static int Playing(Voice v) { int n = 0; foreach (var p in v.P) if (p.Playing) n++; return n; }
}
