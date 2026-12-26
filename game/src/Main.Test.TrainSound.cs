using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13E: the sounds of the trains (self-test "trainsound")
public partial class Main
{
	async System.Threading.Tasks.Task TestTrainSound(Action<bool, string> Check)
	{
		var V = World.TrainsView; var SN = V.Sound; var TR = World.Trains; var L = TR.List; Check(SN.Ready, "trainsound: the recordings are there"); if (!SN.Ready) return;
		// ---- the files: the blow of every beat stands at a tenth of a second, all are about as loud, and the loops close
		{
			float[] Pcm(AudioStreamWav w) { var d = w.Data; var o = new float[d.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = BitConverter.ToInt16(d, i * 2) / 32768f; return o; }
			float Loud(float[] x) { int n = 2205; double s = 0, m = 0; for (int i = 0; i < x.Length; i++) { s += x[i] * x[i]; if (i >= n) s -= x[i - n] * x[i - n]; m = Math.Max(m, s); } return 10 * (float)Math.Log10(m / n + 1e-12); }
			foreach (string kind in new[] { "bark", "puff" })
			{
				var at = new List<float>(); var db = new List<float>(); bool pcm = true, quiet = true; for (int i = 1; i <= 8; i++) { var w = GD.Load<AudioStreamWav>($"res://audio/train/{kind}_{i}.wav"); pcm &= w.Format == AudioStreamWav.FormatEnum.Format16Bits && w.MixRate == 44100 && !w.Stereo; var x = Pcm(w); float top = x.Max(MathF.Abs); at.Add(Array.FindIndex(x, q => MathF.Abs(q) > 0.2f * top) / 44.1f); db.Add(Loud(x)); quiet &= top < 0.98f && x.Take(3900).All(q => q == 0) && MathF.Abs(x[^1]) < 0.002f; }
				Check(pcm && quiet && at.All(t => t is > 95 and < 110) && db.Max() - db.Min() < 1.5f, $"trainsound: {kind}: eight beats, silence first, the blow at {at.Min():0}-{at.Max():0} ms, loudness {db.Min():0.0} to {db.Max():0.0} dB");
			}
			foreach (string n in new[] { "simmer", "hiss" }) { var w = GD.Load<AudioStreamWav>($"res://audio/train/{n}.wav"); var x = Pcm(w); float step = 0; for (int i = 1; i < x.Length; i++) step = MathF.Max(step, MathF.Abs(x[i] - x[i - 1])); Check(w.LoopMode == AudioStreamWav.LoopModeEnum.Forward && w.LoopEnd == x.Length && MathF.Abs(x[0] - x[^1]) < step, $"trainsound: {n} goes round without a click ({MathF.Abs(x[0] - x[^1]):0.000}, inside it up to {step:0.000}; {w.LoopEnd} of {x.Length} samples)"); }
		}
		var had = L.ToList(); int sp0 = Clock.Speed; bool fx0 = Settings.D.SoundFx; float vol0 = Settings.D.Volume; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var (follow0, goal0) = (Cam.Follow, Cam.Goal); Cam.Follow = null; Cam.Goal = null; L.Clear(); Clock.Speed = 0; await Frames(3);
		// ---- a real train starts hard, slips, runs, coasts, brakes and goes back; the picture comes at uneven moments: every beat is handed out once and lies within 20 ms of the wheel
		{
			var (_, road) = PassingLine(4000, new[] { (2900f, 3300f) }, new[] { 60f, 3900f }, false); float adh0 = Trains.Adhesion; Trains.Adhesion = 1; 
			foreach (int speed in new[] { 1, 4 })
			{
				var tr = road.Add(new Vector3(400, 0, 0), 1, false, null, "01"); if (tr == null) { Check(false, "trainsound: no room for the train"); continue; }
				tr.V = 0; tr.Auto = false; tr.Rev = 1; tr.SlipT = tr.GripT = tr.SlipV = 0; float M0 = tr.Veh[2].M; tr.Veh[2].M = 260000; var rnd = new Random(5); var bc = new BeatClock(); var said = new List<(long n, double at)>(); var was = new List<(long n, double at)>(); double one = 2 * Math.PI * LocoKind.Of(tr).R / 4, now = 0, acc = 0, prev = double.NaN, prevT = 0; bool slipped = false; float hard = 0, coast = 1, fast = 0; road.Step(GameClock.Step); float most = 0;
				while (now < 60.0 / speed)
				{
					double g = now * speed; tr.Throttle = g < 22 ? 1 : g < 30 ? 0 : g < 36 ? 0 : 0.6f; tr.Brake = g is > 30 and < 36 ? 0.5f : 0; if (g > 36 && MathF.Abs(tr.V) < 0.1f) tr.Rev = -1; double dt = 0.008 + rnd.NextDouble() * 0.035; now += dt; acc += dt * speed; while (acc >= GameClock.Step) { acc -= GameClock.Step; float v0 = tr.V; road.Step(GameClock.Step); most = MathF.Max(most, MathF.Abs(tr.V - v0)); } slipped |= tr.SlipV > 3;
					if (g is > 2 and < 6) hard = MathF.Max(hard, TrainSound.Bark(tr)); if (g is > 23 and < 29) coast = MathF.Min(coast, tr.Work == 0 ? 0 : 1); fast = MathF.Max(fast, MathF.Abs(tr.V));
					var (roll, u, end, then) = TrainSound.Wheel(tr, (float)(acc / GameClock.Step), speed); bc.Due(roll, u, one, dt, end, then, (n, t) => said.Add((n, now + t)));
					if (!double.IsNaN(prev)) { double lo = Math.Min(prev, roll) / one, hi = Math.Max(prev, roll) / one; for (long n = (long)Math.Ceiling(lo); n <= hi; n++) if (n != lo && (n % 2 == 0 || Math.Abs(u) / one <= BeatClock.Fastest)) was.Add((n, prevT + (now - prevT) * (n * one - prev) / (roll - prev))); } prev = roll; prevT = now;
				}
				tr.Veh[2].M = M0; double worst = 0; int missed = 0; var left = said.ToList(); foreach (var (n, at) in was) { int i = left.FindIndex(q => q.n == n && Math.Abs(q.at - at) < 0.3); if (i < 0) { missed++; continue; } worst = Math.Max(worst, Math.Abs(left[i].at - at)); left.RemoveAt(i); }
				Check(was.Count > 40 && missed <= 1 && left.Count <= 3 && worst < 0.020 && most < 1 && (speed > 1 || slipped), $"trainsound: at {speed}× {was.Count} beats up to {fast * 3.6f:0} km/h, start ({(slipped ? "slipping" : "no slip")}), coasting, brakes and back: at most {worst * 1000:0.0} ms off the wheel; {missed} missed, {left.Count} too many"); if (speed == 1) Check(hard > 0.6f && coast == 0, $"trainsound: a hard start barks ({hard:0.00}), with the regulator shut the engine is silent ({coast:0})");
				road.List.Remove(tr);
			}
			Trains.Adhesion = adh0;
			var fastest = new BeatClock(); int got = 0; double x1 = 0; for (int i = 0; i < 500; i++) { x1 += 60 * 0.016; fastest.Due(x1, 60, 1.5, 0.016, x1 + 1, 60, (_, _) => got++); } Check(got is > 155 and < 165, $"trainsound: 40 beats a second are too many to hear: {got / 8f:0} a second are played");
		}
		// ---- fifty trains: four voices, the nearest; none when far off, paused or switched off; and the cocks, the simmering, the silence
		{
			Clock.Speed = 1; Settings.D.SoundFx = true; var c = Cam.Target; Cam.Dist = 60; var all = Fleet(50, i => new Vector3(c.X + i % 5 * 40 - 80, 60, c.Z - 30 - i / 5 * 60)); foreach (var q in all) { q.Auto = false; } L.AddRange(all); await Frames(6);
			var eye = GetViewport().GetCamera3D().GlobalPosition + Origin.Shift; var near = all.OrderBy(q => q.Pose[0].Origin.DistanceTo(eye)).ToList(); var with = SN.All.Where(v => v.T != null).Select(v => v.T).ToList(); int players = SN.FindChildren("*", "AudioStreamPlayer3D", true, false).Count, most = 0;
			for (int i = 0; i < 20; i++) { await Frames(1); int n = SN.All.Sum(v => (v.Simmer.Playing ? 1 : 0) + (v.Hiss.Playing ? 1 : 0)); most = Math.Max(most, n); } Check(with.Count == 4 && with.All(t => near.IndexOf(t) < 8) && players == 28 && most <= 8, $"trainsound: 50 trains, {with.Count} voices, for numbers {string.Join(", ", with.Select(t => near.IndexOf(t) + 1).OrderBy(q => q))} by distance; {players} players, {TrainSound.Cap} sounds at most");
			Clock.Speed = 0; await Frames(3); bool hush = SN.All.All(v => v.T == null && !v.Simmer.Playing && !v.Hiss.Playing); Clock.Speed = 1; Settings.D.SoundFx = false; await Frames(3); hush &= SN.All.All(v => v.T == null); Settings.D.SoundFx = true; foreach (var q in all) q.Pose = q.Pose.Select(p => new Transform3D(p.Basis, p.Origin + new Vector3(3000, 0, 0))).ToArray(); L.Clear(); L.AddRange(all); foreach (var q in all) q.Prev = q.Pose; await Frames(3); bool far = SN.All.All(v => v.T == null) || L.Any(q => q.Pose[0].Origin.DistanceTo(eye) < TrainSound.Reach); Check(hush && far, $"trainsound: silence when paused or switched off ({hush}) and for trains far away ({far})"); L.Clear(); await Frames(2);
			Clock.Speed = 0; var one = Fleet(1, _ => new Vector3(c.X, 60, c.Z - 20))[0]; L.Add(one); float Lv(Func<TrainSound.Voice, float> f) { for (int i = 0; i < 60; i++) SN.Step(0.5f, 0.05f); return SN.Of(one) is { } v ? f(v) : -1; } Clock.Speed = 1; one.Auto = false;
			one.V = 1; one.Throttle = 0.6f; one.Work = 0.7f; float cocks = Lv(v => v.HissV), b1 = Lv(v => v.Bark); one.V = 14; one.Work = 0.15f; float later = Lv(v => v.HissV), b2 = Lv(v => v.Bark), p2 = Lv(v => v.Puff), s2 = Lv(v => v.SimmerV); one.Throttle = 0; one.Work = 0; float p3 = Lv(v => v.Puff); one.V = 0; float s3 = Lv(v => v.SimmerV);
			Check(cocks > 0.2f && later == 0 && b1 > 0.9f && b2 < 0.3f && p2 > 0.4f && p3 == 0 && s3 > 2 * s2, $"trainsound: cocks open at a start ({cocks:0.00}), shut at speed ({later:0}); pulling hard it barks {b1:0.00}, running light {b2:0.00} over a soft beat of {p2:0.00}, coasting {p3:0}; it simmers at a stand {s3:0.00}, on the road {s2:0.00}");
			int played = SN.All.Sum(v => v.Played); one.V = 5; one.Throttle = 1; one.Work = 0.8f; for (int i = 0; i < 40; i++) { one.PrevDist = one.Dist; one.Dist += 0.5f; one.Prev = one.Pose; await Frames(1); } played = SN.All.Sum(v => v.Played) - played; Check(played > 10, $"trainsound: {played} beats reached the sound card"); L.Clear();
		}
		// ---- the Volume slider holds for every effect, not only for music and birds; each engine has its own whistle
		{
			bool Into(StringName b) { for (int g = 0; g < 4 && b != Sfx.Bus; g++) { int i = AudioServer.GetBusIndex(b); if (i <= 0) return false; b = AudioServer.GetBusSend(i); } return b == Sfx.Bus; }   // (the motors have a bus of their own that ends in it)
			var astray = FindChildren("*", "AudioStreamPlayer", true, false).OfType<AudioStreamPlayer>().Where(p => !Into(p.Bus) && !Audio.IsAncestorOf(p)).Select(p => (string)p.GetPath()).Concat(FindChildren("*", "AudioStreamPlayer3D", true, false).OfType<AudioStreamPlayer3D>().Where(p => !Into(p.Bus)).Select(p => (string)p.GetPath())).ToList(); float Db() => AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(Sfx.Bus));
			Settings.D.Volume = 1; await Frames(2); float full = Db(); Settings.D.Volume = 0.25f; await Frames(2); float quarter = Db(); Settings.D.Volume = 0; await Frames(2); float off = Db(); Check(astray.Count == 0 && MathF.Abs(full) < 0.1f && MathF.Abs(quarter + 12) < 0.2f && off < -70, $"trainsound: Volume 100 / 25 / 0 % puts all effects at {full:0} / {quarter:0} / {off:0} dB; {astray.Count} players outside it {string.Join(" ", astray.Take(3))}");
			Check(TrainSound.Whistle01 != null && Trein.Audio.Whistle != null && TrainSound.Whistle01 != Trein.Audio.Whistle, "trainsound: the black engine and the green one each have a whistle of their own");
		}
		Settings.D.Volume = vol0; Settings.D.SoundFx = fx0; L.Clear(); L.AddRange(had); Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; (Cam.Follow, Cam.Goal) = (follow0, goal0); await Frames(3);
	}
}
