using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13G: the motors of boats and aircraft (self-test "motors"; to hear: --build=motors --record=<wav>)
public partial class Main
{
	/// --build=motors --record=<wav>: the boat, the Beaver, the water bomber and the helicopter from start to stop, as the loudspeakers get it
	async System.Threading.Tasks.Task HearMotors(string file)
	{
		var PL = World.Plane; var F = World.Fishing; var M = World.Motors; bool m0 = Settings.D.MusicOn; Settings.D.MusicOn = false; Settings.D.SoundFx = true; Clock.Speed = 1; int bus = AudioServer.GetBusIndex("Master"); var rec = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits }; AudioServer.AddBusEffect(bus, rec); rec.SetRecordingActive(true); ulong t0 = Time.GetTicksMsec(); var at = Cam.GlobalPosition + new Vector3(8, -3, 4); var peak = new List<string>();
		async System.Threading.Tasks.Task Go(float secs, Action<float> each) { ulong s0 = Time.GetTicksMsec(); float p = -99, t; while ((t = (Time.GetTicksMsec() - s0) / 1000f) < secs) { each(t); p = MathF.Max(p, AudioServer.GetBusPeakVolumeLeftDb(bus, 0)); await Frames(1); } peak.Add($"{(Time.GetTicksMsec() - t0) / 1000f:0} s: {M.Mine.K?.Name} {M.Mine.Hz:0} Hz, peak {p:0} dB, {M.Mine.At.DistanceTo(Cam.GlobalPosition):0} m, dulled above {M.Cut:0} Hz, out {M.Mine.Out:0.00}, {string.Join("+", M.Mine.P.Where(q => q.Playing).Select(q => $"{q.VolumeDb:0}"))} dB"); }
		var b = new Coast.Boat { X = at.X, Y = at.Y, Z = at.Z }; F.S[b] = new Fishing.BoatState { St = "player" }; void Helm(float thr) { F.Drv = b; F.InThr = thr; b.X = at.X; b.Y = at.Y; b.Z = at.Z; ui.BoatCam("free"); Cam.Cab = null; Cam.Follow = null; Cam.Goal = null; Cam.Target = at; Cam.Dist = 22; }
		await Go(4, _ => Helm(0)); await Go(6, t => Helm(MathF.Min(1, t / 3))); await Go(4, _ => Helm(-1)); F.InThr = 0; F.Drv = null; F.S.Remove(b); await Go(3, _ => { });
		foreach (var k in new[] { Plane.Beaver, Plane.CL415, Plane.Heli })
		{
			void Fly(float thr, float v) { PL.K = k; PL.On = true; PL.Crashed = false; PL.P = at; PL.V = new Vector3(v, 0, 0); PL.OnG = v > 20 ? 0 : 3; PL.Thr = thr; PL.RotorUp = Math.Min(1, 0.2f + thr); }
			await Go(5, _ => Fly(0, 0)); await Go(7, t => Fly(MathF.Min(1, t / 2), t * 7)); await Go(4, _ => Fly(0.4f, 45)); PL.On = false; await Go(3, _ => { });
		}
		rec.SetRecordingActive(false); if (file != null && rec.GetRecording() is { } wav) wav.SaveToWav(file); GD.Print("motors: " + string.Join(" | ", peak)); AudioServer.RemoveBusEffect(bus, AudioServer.GetBusEffectCount(bus) - 1); Settings.D.MusicOn = m0;
	}
	/// what a motor sounds like while its revs go as told, mixed as the game does it; and its level every so many seconds
	static float[] MotorMix(MotorSound.Kind k, Func<float, float> hz, float secs, int rate = 22050)
	{
		var wav = k.Wav.Select(w => { var d = w.Data; var a = new float[d.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = BitConverter.ToInt16(d, i * 2) / 32768f; return a; }).ToArray(); var pos = wav.Select((_, i) => i * 0.37 * 44100).ToArray(); var o = new float[(int)(secs * rate)]; var g = new float[3];
		for (int n = 0; n < o.Length; n++)
		{
			float h = hz(n / (float)rate); if (n % 256 == 0) MotorSound.Blend(k, h, g); float loud = MotorSound.Loud(k, h, 0.3f), s = 0;
			for (int i = 0; i < wav.Length; i++) { var a = wav[i]; int p = (int)pos[i] % a.Length; s += a[p] * g[i]; pos[i] = (pos[i] + h / k.Loops[i].hz * 44100.0 / rate) % a.Length; }
			o[n] = s * loud;
		}
		return o;
	}
	static List<float> LevelsOf(float[] x, int n) { var l = new List<float>(); for (int i = 0; i + n <= x.Length; i += n) { double e = 0; for (int j = i; j < i + n; j++) e += x[j] * x[j]; l.Add(10 * MathF.Log10((float)(e / n) + 1e-9f)); } return l; }

	async System.Threading.Tasks.Task TestMotors(Action<bool, string> Check)
	{
		var M = World.Motors; Check(M.Ready && MotorSound.Kinds.All(k => k.Wav.All(w => w != null) && (k.Start == null || k.StartW != null) && (k.Stop == null || k.StopW != null)), "motors: all recordings are there"); if (!M.Ready) return;
		// ---- each loop turns at the rate it is said to: more of the sound lies on that beat and its multiples than just beside it
		foreach (var k in MotorSound.Kinds) for (int i = 0; i < k.Loops.Length; i++)
		{
			var d = k.Wav[i].Data; int N = Math.Min(d.Length / 2, 44100 * 5) / 4; double At(double f) { double re = 0, im = 0; for (int n = 0; n < N; n++) { double s = (BitConverter.ToInt16(d, n * 8) + BitConverter.ToInt16(d, n * 8 + 2) + BitConverter.ToInt16(d, n * 8 + 4) + BitConverter.ToInt16(d, n * 8 + 6)) / 4.0, w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * n / N), a = 2 * Math.PI * f * n / 11025; re += s * w * Math.Cos(a); im += s * w * Math.Sin(a); } return re * re + im * im; }
			double Band(double f, double r) => Enumerable.Range(-2, 5).Sum(q => At(f * r * (1 + q * 0.004))); float hz = k.Loops[i].hz; double on = 0, off = 0; for (int h = 1; h <= 4; h++) { double a = Band(hz * h, 1), b = (Band(hz * h, 0.96) + Band(hz * h, 1.04)) / 2; if (a / b > on / Math.Max(off, 1e-9)) (on, off) = (a, b); }
			double all = 0, hp = 0; var lp = new double[4]; for (int n = 0; n < d.Length / 2; n++) { double q = BitConverter.ToInt16(d, n * 2); all += q * q; for (int c = 0; c < 4; c++) { lp[c] += (q - lp[c]) * 0.0127; q -= lp[c]; } hp += q * q; } Check(hp > 0.25 * all, $"motors: {k.Loops[i].file} is heard on small loudspeakers too: {100 * hp / all:0} % of it is left without the bass");
			Check(on > 3 * off, $"motors: {k.Loops[i].file} fires {hz:0.0} times a second ({on / off:0} times as strong there as beside it)");
		}
		// ---- over the whole range and back: no jump in level or pitch, the right loop at each speed
		foreach (var k in MotorSound.Kinds)
		{
			float lo = k.Idle * 0.96f, hi = k.Full; float Hz(float t) => t < 10 ? lo * MathF.Pow(hi / lo, t / 10) : hi * MathF.Pow(lo / hi, (t - 10) / 10); var x = MotorMix(k, Hz, 20); var l = LevelsOf(x, 11025); float jump = 0; for (int i = 1; i < l.Count; i++) jump = MathF.Max(jump, MathF.Abs(l[i] - l[i - 1])); float rise = l.Skip(17).Take(5).Average() - l.Take(3).Average();
			var g = new float[3]; var was = new float[3]; float step = 0, least = 9, most = 0; bool right = true, even = true; MotorSound.Blend(k, lo, was);
			for (float h = lo; h <= hi; h *= 1.002f)
			{
				MotorSound.Blend(k, h, g); float e = 0; for (int i = 0; i < k.Loops.Length; i++) { e += g[i] * g[i]; step = MathF.Max(step, MathF.Abs(g[i] - was[i])); was[i] = g[i]; if (g[i] > 0.05f) { least = MathF.Min(least, h / k.Loops[i].hz); most = MathF.Max(most, h / k.Loops[i].hz); } } even &= MathF.Abs(e - 1) < 1e-3f;
				int best = Array.IndexOf(g, g.Max()), near = Enumerable.Range(0, k.Loops.Length).MinBy(i => MathF.Abs(MathF.Log(h / k.Loops[i].hz))); right &= best == near || MathF.Abs(g[best] - g[near]) < 0.05f;
			}
			Check(jump < 2.5f && rise is > 3 and < 10 && step < 0.03f && even && right && least > (k.Loops.Length > 1 ? 0.65f : 0.35f) && most < 1.6f, $"motors: {k.Name}: from idle to full {rise:0.0} dB louder, at most {jump:0.0} dB from one half second to the next; the loop nearest to the revs sounds ({right}), stretched {least:0.00}–{most:0.00} times");
		}
		// ---- in the game: starting, throttle, stopping; paused; inside; under water
		var PL = World.Plane; var F = World.Fishing; int sp0 = Clock.Speed; bool fx0 = Settings.D.SoundFx, on0 = PL.On; Settings.D.SoundFx = true; Clock.Speed = 1; var k0 = PL.K; var keep = (PL.P, PL.V, PL.Thr, PL.OnG, PL.Crashed, PL.RotorUp); var drv0 = F?.Drv; if (F != null) F.Drv = null; var cab0 = Cam.Cab; Cam.Cab = null; PL.On = false; M.SetProcess(false); var me = M.Mine; void Run(float s) { for (int i = 0; i < s * 20; i++) M.Step(0.05f); }
		Run(4); Check(me.Out == 0 && MotorSound.Playing(me) == 0 && M.Wind < 0.01f, "motors: nothing on: silence"); PL.P = Cam.GlobalPosition + new Vector3(5, 0, 5); PL.Crashed = false;
		foreach (var kind in new[] { Plane.Beaver, Plane.CL415, Plane.Heli })
		{
			PL.K = kind; PL.On = true; PL.V = Vector3.Zero; PL.OnG = 3; PL.Thr = 0; PL.RotorUp = kind == Plane.Heli ? 0.2f : 0; int st = me.Starts; Run(0.2f); bool quiet = me.Out == 0; Run(6); float idle = me.Hz, li = me.Out; PL.Thr = 1; PL.RotorUp = 1; float at = me.Hz, jump = 0; Run(0.1f); jump = me.Hz / at; Run(8); float full = me.Hz, lf = me.Out; PL.Thr = 0.3f; PL.RotorUp = 0.6f; Run(6); float back = me.Hz; PL.On = false; Run(0.3f); bool dies = me.Out > 0 && me.Out < lf; Run(3);
			Check(me.K == MotorSound.Of(PL) && me.Starts == st + 1 && quiet && li > 0 && full > 1.3f * idle && lf > 1.4f * li && jump < 1.15f && back < full && dies && me.Out == 0 && MotorSound.Playing(me) == 0, $"motors: {kind.Name}: starts, idles at {idle:0} Hz, full {full:0} Hz and {20 * MathF.Log10(lf / li):0} dB louder, throttled back {back:0} Hz, dies away when you leave ({dies})");
		}
		{
			PL.K = Plane.Beaver; PL.OnG = 0; PL.V = new Vector3(55, 0, 0); PL.Thr = 0.7f; PL.On = true; int st = me.Starts; Run(2); Check(me.Starts == st && me.Out > 0.2f && M.Wind > 0.4f, $"motors: begun in the air it already runs ({me.Out:0.00}), with wind ({M.Wind:0.00})"); Clock.Speed = 0; Run(0.1f); bool hush = MotorSound.Playing(me) == 0; Clock.Speed = 1; Run(0.1f); Check(hush && MotorSound.Playing(me) > 0, "motors: silent while the game is paused, and then on again"); PL.Crashed = true; Run(3); Check(me.Out == 0, "motors: a crash ends it"); PL.Crashed = false; PL.On = false; Run(3);
		}
		if (F != null)
		{
			var b = new Coast.Boat { X = Cam.GlobalPosition.X + 6, Z = Cam.GlobalPosition.Z, Y = Cam.GlobalPosition.Y - 3 }; F.Drv = b; F.InThr = 0; int st = me.Starts, sp = me.Stops; Run(4); float idle = me.Hz; F.InThr = 1; Run(6); float full = me.Hz; F.InThr = -1; Run(6); float astern = me.Hz; Cam.Cab = () => null; Run(1); float inside = M.Cut; Cam.Cab = null; Run(1); float outside = M.Cut; F.Drv = null; Run(3);
			Check(me.K == MotorSound.Boat && me.Starts == st + 1 && me.Stops == sp + 1 && idle is > 23 and < 27 && full > 60 && astern > idle * 1.5f && astern < full && me.Out == 0, $"motors: the boat idles at {idle:0} Hz, full ahead {full:0}, astern {astern:0}, stops when you leave it ({me.Out:0.00})"); Check(inside < 1600 && outside > 10000 && MotorSound.CutFor(true, me) < 500, $"motors: dull on the boat's bridge (above {inside:0} Hz), clear outside ({outside:0}), duller under water ({MotorSound.CutFor(true, me):0})");
			// a boat that sails by itself
			var s0 = F.S.ToList(); F.S.Clear(); F.S[b] = new Fishing.BoatState { V = 6 }; Run(3); float near = M.Other.Out; int pl = MotorSound.Playing(M.Other); F.S[b].V = 0; Run(3); bool still = M.Other.Out == 0; F.S[b].V = 6; b.X += 900; Run(2); Check(near > 0.2f && pl > 0 && still && M.Other.Out == 0, $"motors: a passing boat is heard ({near:0.00}), one that lies still or is far away is not"); F.S.Clear(); foreach (var (q, s) in s0) F.S[q] = s; Run(3); F.Drv = drv0; F.InThr = 0;
		}
		(PL.P, PL.V, PL.Thr, PL.OnG, PL.Crashed, PL.RotorUp) = keep; PL.K = k0; PL.On = on0; Settings.D.SoundFx = false; Run(0.1f); Check(MotorSound.Playing(me) + MotorSound.Playing(M.Other) == 0, "motors: with the sounds off nothing plays"); Settings.D.SoundFx = fx0; Clock.Speed = sp0; Cam.Cab = cab0; M.SetProcess(true); await Frames(1);
	}
}
