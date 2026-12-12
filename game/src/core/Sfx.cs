using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Sound effects made in code (no recordings yet): the steam chuff (a burst of filtered noise), the whistle (two detuned pipes
// with breath), the rail joint (two clicks, front and back bogie). Played at a place in the world from a small pool of 3D players;
// nothing plays when the setting is off or the place is far from the camera.
public partial class Sfx : Node3D
{
	public AudioStreamWav Chuff, Whistle, Clack;
	readonly List<AudioStreamPlayer3D> pool = new(); int next;
	const int Rate = 22050;

	public override void _Ready()
	{
		Chuff = Make(0.22f, (t, rnd) => { float e = MathF.Exp(-t * 22) * MathF.Min(1, t * 300); return (float)(rnd.NextDouble() * 2 - 1) * e; }, 0.18f);
		Whistle = Make(1.4f, (t, rnd) =>
		{
			float env = MathF.Min(1, t * 8) * MathF.Min(1, (1.4f - t) * 4), w = 2 * MathF.PI * t;
			return env * (0.45f * MathF.Sin(w * 620) + 0.3f * MathF.Sin(w * 745) + 0.12f * MathF.Sin(w * 1240) + 0.08f * (float)(rnd.NextDouble() * 2 - 1));
		}, 0.5f);
		Clack = Make(0.16f, (t, rnd) =>
		{
			float a = t < 0.03f ? MathF.Exp(-t * 180) : 0, b = t > 0.09f ? MathF.Exp(-(t - 0.09f) * 180) : 0;
			return (a + b * 0.8f) * (0.6f * MathF.Sin(2 * MathF.PI * 1900 * t) + 0.4f * (float)(rnd.NextDouble() * 2 - 1));
		}, 1f);
		for (int i = 0; i < 14; i++) { var p = new AudioStreamPlayer3D { UnitSize = 18, MaxDistance = 450, AttenuationFilterCutoffHz = 9000 }; AddChild(p); pool.Add(p); }
	}

	/// one-pole low-pass on noise (k: 0..1, lower = darker)
	static AudioStreamWav Make(float len, Func<float, Random, float> f, float k)
	{
		int n = (int)(len * Rate); var data = new byte[n * 2]; var rnd = new Random(7); float y = 0;
		for (int i = 0; i < n; i++)
		{
			float x = f(i / (float)Rate, rnd); y += (x - y) * k;
			short s = (short)Math.Clamp(y * 30000, -32767, 32767); data[i * 2] = (byte)(s & 0xff); data[i * 2 + 1] = (byte)((s >> 8) & 0xff);
		}
		return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = data };
	}

	public bool Play(AudioStream s, Vector3 at, float db = 0, float pitch = 1)
	{
		if (!Settings.D.SoundFx || s == null) return false;
		var cam = GetViewport()?.GetCamera3D(); if (cam != null && (cam.GlobalPosition + Origin.Shift).DistanceTo(at) > 450) return false;
		var p = pool[next]; next = (next + 1) % pool.Count;
		p.Stream = s; p.GlobalPosition = at - Origin.Shift; p.VolumeDb = db; p.PitchScale = pitch; p.Play(); return true;
	}
}
