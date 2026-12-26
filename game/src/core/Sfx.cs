using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Sound effects made in code (no recordings yet): the steam chuff (a burst of filtered noise), the whistle (two detuned pipes
// with breath), the rail joint (two clicks, front and back bogie). Played at a place in the world from a small pool of 3D players;
// nothing plays when the setting is off or the place is far from the camera.
public partial class Sfx : Node3D
{
	public AudioStreamWav Chuff, Whistle, Whistle3, Hammer, Clack, Crash, Place, Reject, Undo;   // the last three: the build tool (not in the world)
	AudioStreamPlayer ui;
	readonly List<AudioStreamPlayer3D> pool = new(); int next;
	const int Rate = 22050;
	/// every effect plays on this bus: the Volume slider holds for all of them, and a limiter keeps many at once from shouting
	public static StringName Bus { get { if (AudioServer.GetBusIndex(bus) < 0) { int i = AudioServer.BusCount; AudioServer.AddBus(i); AudioServer.SetBusName(i, bus); AudioServer.SetBusSend(i, "Master"); AudioServer.AddBusEffect(i, new AudioEffectHardLimiter { CeilingDb = -2 }); } return bus; } }
	static readonly StringName bus = "Effects";
	public static void SetVolume(float v) { int i = AudioServer.GetBusIndex(Bus); float db = Mathf.LinearToDb(Math.Max(v, 1e-4f)); if (MathF.Abs(AudioServer.GetBusVolumeDb(i) - db) > 0.01f) AudioServer.SetBusVolumeDb(i, db); }

	public override void _Ready()
	{
		Chuff = Make(0.22f, (t, rnd) => { float e = MathF.Exp(-t * 22) * MathF.Min(1, t * 300); return (float)(rnd.NextDouble() * 2 - 1) * e; }, 0.18f);
		Whistle = Make(1.4f, (t, rnd) =>
		{
			float env = MathF.Min(1, t * 8) * MathF.Min(1, (1.4f - t) * 4), w = 2 * MathF.PI * t;
			return env * (0.45f * MathF.Sin(w * 620) + 0.3f * MathF.Sin(w * 745) + 0.12f * MathF.Sin(w * 1240) + 0.08f * (float)(rnd.NextDouble() * 2 - 1));
		}, 0.5f);
		// the brass whistle from the workshop: three tones that come in one after another; and the workshop itself: a ratchet and three taps
		Whistle3 = Make(2.0f, (t, rnd) =>
		{
			float o = 0; for (int i = 0; i < 3; i++) { float u = t - i * 0.09f, f = i == 0 ? 392 : i == 1 ? 494 : 587; if (u > 0) { float w = 2 * MathF.PI * u * f; o += MathF.Min(1, u * 9) * (0.26f * MathF.Sin(w + 0.35f * MathF.Sin(2 * MathF.PI * 5.5f * u)) + 0.07f * MathF.Sin(2 * w) + 0.03f * MathF.Sin(3 * w)); } }
			return MathF.Min(1, (2.0f - t) * 2.5f) * (o + 0.05f * (float)(rnd.NextDouble() * 2 - 1));
		}, 0.7f);
		Hammer = Make(1.3f, (t, rnd) =>
		{
			float o = 0; for (int i = 0; i < 6; i++) { float u = t - i * 0.06f; if (u > 0) o += 0.25f * MathF.Exp(-u * 160) * (float)(rnd.NextDouble() * 2 - 1); }
			for (int i = 0; i < 3; i++) { float u = t - 0.5f - i * 0.2f; if (u > 0) o += 0.4f * MathF.Exp(-u * 16) * MathF.Sin(2 * MathF.PI * 830 * u) + 0.25f * MathF.Exp(-u * 60) * MathF.Sin(2 * MathF.PI * 210 * u); } return o;
		}, 0.7f);
		Clack = Make(0.16f, (t, rnd) =>
		{
			float a = t < 0.03f ? MathF.Exp(-t * 180) : 0, b = t > 0.09f ? MathF.Exp(-(t - 0.09f) * 180) : 0;
			return (a + b * 0.8f) * (0.6f * MathF.Sin(2 * MathF.PI * 1900 * t) + 0.4f * (float)(rnd.NextDouble() * 2 - 1));
		}, 1f);
		Crash = Make(1.3f, (t, rnd) => ((float)(rnd.NextDouble() * 2 - 1) * MathF.Exp(-t * 4.5f) + 0.5f * MathF.Sin(2 * MathF.PI * 58 * t) * MathF.Exp(-t * 7) + (t > 0.18f ? 0.25f * MathF.Sin(2 * MathF.PI * 410 * t) * MathF.Exp(-(t - 0.18f) * 9) : 0)) * MathF.Min(1, t * 400), 0.35f);   // a dull bang with some iron in it
		// build tool: a soft wooden tock (placed), two low muffled buzzes (cannot), a falling blip (undo)
		Place = Make(0.2f, (t, rnd) => MathF.Exp(-t * 32) * (0.7f * MathF.Sin(2 * MathF.PI * 190 * t) + 0.3f * MathF.Sin(2 * MathF.PI * 520 * t)) + (t < 0.012f ? 0.5f * (float)(rnd.NextDouble() * 2 - 1) : 0), 0.6f);
		Reject = Make(0.3f, (t, rnd) =>
		{
			float u = t < 0.11f ? t : t > 0.16f && t < 0.27f ? t - 0.16f : -1; if (u < 0) return 0;
			return MathF.Min(1, u * 200) * MathF.Min(1, (0.11f - u) * 60) * 0.55f * MathF.Sign(MathF.Sin(2 * MathF.PI * 130 * t));
		}, 0.12f);
		Undo = Make(0.14f, (t, rnd) => { float f = 760 - 2200 * t; return MathF.Min(1, t * 400) * MathF.Exp(-t * 22) * 0.6f * MathF.Sin(2 * MathF.PI * f * t); }, 0.7f);
		ui = new AudioStreamPlayer { Bus = Bus, VolumeDb = -8 }; AddChild(ui);
		for (int i = 0; i < 14; i++) { var p = new AudioStreamPlayer3D { Bus = Bus, UnitSize = 18, MaxDistance = 450, AttenuationFilterCutoffHz = 9000 }; AddChild(p); pool.Add(p); }
	}

	/// a soft coin: two small bells, the second a fifth higher
	public static AudioStreamWav Coin() => Make(0.7f, (t, rnd) =>
	{
		float Bell(float u, float f) => u < 0 ? 0 : MathF.Min(1, u * 160) * MathF.Exp(-u * 9) * (0.75f * MathF.Sin(2 * MathF.PI * f * u) + 0.2f * MathF.Sin(2 * MathF.PI * f * 2.01f * u) * MathF.Exp(-u * 14));
		return 0.42f * (Bell(t, 988) + Bell(t - 0.075f, 1480)) * MathF.Min(1, (0.7f - t) * 12);
	}, 0.8f);

	/// crackers on the rail before a red signal in thick mist: three dry bangs
	public static AudioStreamWav Cracks { get; } = Make(1.1f, (t, rnd) => { float s = 0; foreach (float at in new[] { 0f, 0.21f, 0.43f }) if (t >= at) { float u = t - at; s += ((float)rnd.NextDouble() * 2 - 1) * (MathF.Exp(-u * 42) + 0.16f * MathF.Exp(-u * 7)); } return s * 0.85f; }, 0.55f);
	/// something needs you: one soft wooden tick
	public static AudioStreamWav Tick() => Make(0.12f, (t, rnd) => MathF.Min(1, t * 900) * MathF.Exp(-t * 55) * 0.32f * (MathF.Sin(2 * MathF.PI * 620 * t) + 0.35f * MathF.Sin(2 * MathF.PI * 1370 * t)), 0.8f);

	/// one-pole low-pass on noise (k: 0..1, lower = darker)
	public static AudioStreamWav Make(float len, Func<float, Random, float> f, float k)
	{
		int n = (int)(len * Rate); var data = new byte[n * 2]; var rnd = new Random(7); float y = 0;
		for (int i = 0; i < n; i++)
		{
			float x = f(i / (float)Rate, rnd); y += (x - y) * k;
			short s = (short)Math.Clamp(y * 30000, -32767, 32767); data[i * 2] = (byte)(s & 0xff); data[i * 2 + 1] = (byte)((s >> 8) & 0xff);
		}
		return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = data };
	}

	/// a sound that goes on: whole waves in `len` seconds, so that its end fits its start
	public static AudioStreamWav Loop(float len, Func<float, float> f) { var w = Make(len, (t, _) => f(t), 1); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = (int)(len * Rate); return w; }

	/// a sound of the interface, not placed in the world
	public void PlayUi(AudioStream s, float db = -8) { if (!Settings.D.SoundFx || s == null) return; ui.Stream = s; ui.VolumeDb = db; ui.Play(); }

	public bool Play(AudioStream s, Vector3 at, float db = 0, float pitch = 1)
	{
		if (!Settings.D.SoundFx || s == null) return false;
		var cam = GetViewport()?.GetCamera3D(); if (cam != null && (cam.GlobalPosition + Origin.Shift).DistanceTo(at) > 450) return false;
		var p = pool[next]; next = (next + 1) % pool.Count;
		p.Stream = s; p.GlobalPosition = at - Origin.Shift; p.VolumeDb = db; p.PitchScale = pitch; p.Play(); return true;
	}
}
