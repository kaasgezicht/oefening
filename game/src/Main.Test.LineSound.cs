using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13E2: the train on the line (self-test "linesound")
public partial class Main
{
	async System.Threading.Tasks.Task TestLineSound(Action<bool, string> Check)
	{
		var SN = World.TrainsView.Sound; var TR = World.Trains; var L = TR.List; if (!SN.Ready) { Check(false, "linesound: the recordings are missing"); return; }
		var had = L.ToList(); L.Clear(); int sp0 = Clock.Speed; Clock.Speed = 0; bool fx0 = Settings.D.SoundFx; Settings.D.SoundFx = true; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var (follow0, goal0) = (Cam.Follow, Cam.Goal); Cam.Follow = null; Cam.Goal = null; float adh0 = Trains.Adhesion; Trains.Adhesion = 1; await Frames(3);
		var undo = LineForTest(); var ln = World.Net.Segs.OrderByDescending(q => q.L).First(); var spans0 = ln.Spans; float k0 = ln.K; var m = TrackGeo.Point(ln, ln.L * 0.45f); var tr = TR.Add(new Vector3(m.x, 0, m.z), 3, false, null, "01"); Check(tr != null, "linesound: a train on the line");
		if (tr != null)
		{
			tr.Auto = false; Cam.Target = tr.Pose[2].Origin; Cam.Dist = 25; Cam.Pitch = 0.3f; await Frames(4); Clock.Speed = 1; ln.Spans = null; var eye = GetViewport().GetCamera3D().GlobalPosition + Origin.Shift;
			// the picture and the clock stand still in here: the test itself turns the time on
			TrainSound.Voice V(int n = 80) { for (int i = 0; i < n; i++) SN.Step(0.5f, 0.05f); return SN.Of(tr); }
			// ---- the wheels over the joints: each axle once at each joint, on time, in the rhythm of the bogies
			{
				var knocks = new List<(int car, int ax, long k, double at)>(); double now = 0; SN.Knock = (t, c, e, k, dt) => { if (t == tr) knocks.Add((c, e, k, now + dt)); }; tr.V = 14; tr.Throttle = 0; float d0 = tr.Dist; var want = new List<(int car, int ax, long k, double at)>(); var last = new Dictionary<(int, int), double>(); int near = -1; bool same = true;
				for (int i = 0; i < 45; i++)
				{
					tr.PrevDist = tr.Dist; tr.PrevSpin = tr.Spin; tr.Dist += 1.4f;   // (14 m/s, on the spot: the camera keeps the same coach nearest)
					for (int f = 0; f < 6; f++)
					{
						float a = f / 6f; double at = tr.PrevDist + 1.4 * a; now = i * 0.1 + a * 0.1; SN.Step(a, 1 / 60f); var v = SN.Of(tr); if (near < 0) near = v.Car; same &= v.Car == near;
					}
				}
				SN.Knock = null; float Off(int car, int ax) { float b = 0; for (int j = 0; j < car; j++) b += tr.Veh[j].Len + Trains.Couple; var w = tr.Veh[car]; return b + w.Front - ((ax < 2 ? w.Pf : w.Pr) + (ax % 2 == 0 ? 1.25f : -1.25f)); }
				double worst = 0; foreach (var q in knocks) worst = Math.Max(worst, Math.Abs(q.at - (q.k * 18.0 + Off(q.car, q.ax) - d0) / 14)); bool once = knocks.GroupBy(q => (q.car, q.ax, q.k)).All(g => g.Count() == 1); var mine = knocks.Where(q => q.car == near).OrderBy(q => q.at).ToList(); var full = mine.GroupBy(q => q.k).Where(g => g.Count() == 4).Select(g => g.Select(q => q.at).ToList()).ToList(); string beat = full.Count == 0 ? "none" : string.Join(" ", full[0].Skip(1).Select((t, i) => $"{(t - full[0][i]) * 1000:0}"));
				Check(same && once && worst < 0.02 && full.Count >= 2 && knocks.Select(q => q.car).Distinct().Count() == 2, $"linesound: at 50 km/h the wheels of vehicles {string.Join(" and ", knocks.Select(q => q.car).Distinct())} knock {knocks.Count} times, each axle once a joint, at most {worst * 1000:0.0} ms off; the four of one coach {beat} ms apart");
				knocks.Clear(); SN.Knock = (t, c, e, k, dt) => knocks.Add((c, e, k, 0)); tr.V = 0; tr.PrevDist = tr.Dist; V(20); Check(knocks.Count == 0, "linesound: a standing train knocks on nothing"); SN.Knock = null;
			}
			// ---- a voice that goes from one train to another, or to another vehicle, begins afresh: nothing of what the last one counted (it was silent for up to six joints)
			{
				int Heard(float from, Action before) { int n = 0; before(); tr.Dist = tr.PrevDist = from; tr.V = 14; SN.Knock = (t, c, e, k, dt) => n++; for (int i = 0; i < 26; i++) { tr.PrevDist = tr.Dist; tr.Dist += 1.4f; for (int f = 0; f < 6; f++) SN.Step(f / 6f, 1 / 60f); } SN.Knock = null; return n; }   // (36 m: two joints, eight axles)
				float d1 = tr.Dist; int first = Heard(1000, () => { }), next = Heard(1000 + 36.4f - 80, () => { L.Clear(); SN.Step(0.5f, 0.05f); L.Add(tr); });
				Check(first is >= 14 and <= 18 && next is >= 14 and <= 18, $"linesound: two joints are {first} knocks, and as many for the next train that gets the voice, though it has run less far ({next})"); tr.Dist = tr.PrevDist = d1; tr.V = 0; V(5);
			}
			// ---- open line, bridge, tunnel
			{
				tr.V = 14; tr.Brake = 0; ln.K = 0; var v = V(); (float roll, float hollow, float squeal, StringName bus, float db) S() => (v.RollV, v.HollowV, v.SquealV, v.Cars.Bus, v.Cars.VolumeDb); var open = S(); Span Sp(char t, int style) => new() { T0 = 0, T1 = ln.L, Type = t, Style = style };
				ln.Spans = new() { Sp('b', 2) }; v = V(); var steel = S(); ln.Spans = new() { Sp('b', 0) }; v = V(); var stone = S(); Check(open.hollow == 0 && steel.hollow > 0.5f && stone.hollow > 0.2f && steel.hollow > 1.5f * stone.hollow, $"linesound: hollow on a steel bridge ({steel.hollow:0.00}), less on stone ({stone.hollow:0.00}), not on the ground ({open.hollow:0})");
				ln.Spans = new() { Sp('t', 0) }; v = V(); var tun = S(); bool engine = v.Stack.Bus == TrainSound.Echo; int bus = AudioServer.GetBusIndex(TrainSound.Echo); ln.Spans = null; v = V(); var back = S(); Check(open.bus == Sfx.Bus && tun.bus == TrainSound.Echo && engine && tun.db < -11 && tun.roll < 0.4f * open.roll && back.bus == Sfx.Bus && back.db > -0.5f && AudioServer.GetBusSend(bus) == Sfx.Bus && AudioServer.GetBusEffect(bus, 0) is AudioEffectReverb, $"linesound: in a tunnel it rings, and from outside is faint ({tun.db:0} dB, rolling {open.roll:0.00} → {tun.roll:0.00}); out of it all is as before ({back.db:0} dB)");
				tr.V = 28; v = V(); float quick = v.RollV; tr.V = 4; v = V(); float slow = v.RollV; tr.V = 0; v = V(); Check(quick > 1.5f * slow && slow > 0.1f && v.RollV == 0 && !v.Roll.Playing, $"linesound: rolling at 100 km/h {quick:0.00}, at 14 {slow:0.00}, at a stand {v.RollV:0}");
			}
			// ---- squeal: a tight curve, not a wide one, not in the rain; the brakes just before the stop
			{
				float F(float r, float v) => TrainSound.Flange(1 / r, v); float dry = F(160, 14), wide = F(400, 14), creep = F(160, 2); Trains.Adhesion = 0.7f; float wet = F(160, 14); Trains.Adhesion = 1; Check(dry > 0.35f && wide == 0 && creep == 0 && wet < 0.4f * dry, $"linesound: wheels squeal in a curve of 160 m ({dry:0.00}), not in one of 400 m ({wide:0}) or at walking pace ({creep:0}), and little in the rain ({wet:0.00})");
				tr.V = 14; ln.K = 1 / 160f; float top = 0, low = 9; TrainSound.Voice v = V(); for (int i = 0; i < 400; i++) { SN.Step(0.5f, 0.05f); top = MathF.Max(top, v.SquealV); low = MathF.Min(low, v.SquealV); } ln.K = 0; v = V(); Check(top > 0.3f && low < 0.6f * top && v.SquealV == 0, $"linesound: it comes and goes in the curve ({low:0.00} to {top:0.00}) and is gone on the straight ({v.SquealV:0})");
				float B(float v, float brake) { tr.V = v; tr.Brake = brake; return TrainSound.Brakes(tr); } float at2 = B(2, 0.5f), at20 = B(20, 0.5f), free = B(2, 0), still = B(0, 1); tr.Brake = 0; Check(at2 > 0.5f && at20 == 0 && free == 0 && still == 0, $"linesound: the brakes squeal at walking pace ({at2:0.00}), not at speed ({at20:0}), not let go ({free:0}), not at a stand ({still:0})");
			}
			// ---- couplings: once at a start, one after another; softer at a stop
			{
				tr.V = 0; var v = V(); int c0 = v.Clanks; V(40); bool none = v.Clanks == c0; tr.V = 0.5f; SN.Step(0.5f, 0.05f); int c1 = v.Clanks; V(40); int start = v.Clanks - c0; tr.V = 14; V(40); bool once = v.Clanks - c0 == start; tr.V = 0; V(40); int stop = v.Clanks - c0 - start; Check(none && c1 == c0 && start == tr.Veh.Count - 1 && once && stop == 3, $"linesound: starting off, {start} couplings of {tr.Veh.Count} vehicles tighten one after another; {stop} buffers close at the stop; silence between ({none && once})");
			}
			// ---- passing by, riding along, far off
			{
				float near = TrainSound.Doppler(-30), away = TrainSound.Doppler(30); tr.V = 28; var ahead = tr.Pose[0].Basis.X; var v = V(); float to = v.Pitch; tr.V = -28; v = V(); float fro = v.Pitch; tr.V = 0; v = V(); Check(MathF.Abs(near - 343f / 313) < 1e-4f && MathF.Abs(away - 343f / 373) < 1e-4f && MathF.Abs(to - 1) > 0.003f && (to - 1) * (fro - 1) < 0 && MathF.Abs(v.Pitch - 1) < 1e-3f, $"linesound: passing at 108 km/h the pitch goes from {near:0.00} to {away:0.00}; here {to:0.000} one way, {fro:0.000} the other, standing {v.Pitch:0.000}");
				var f0 = Cam.Follow; float z = 0; Cam.Follow = () => tr.Pose[0].Origin + ahead * z; tr.V = 28; for (int i = 0; i < 200; i++) { z += 28 * 0.016f; SN.Step(0.5f, 0.016f); } float ride = SN.Of(tr).Pitch; Cam.Follow = f0; Check(MathF.Abs(ride - 1) < 0.004f, $"linesound: riding along nothing shifts ({ride:0.000})");
				Check(SN.Of(tr).Players.All(p => p.AttenuationFilterCutoffHz <= 4000 && p.AttenuationFilterDb <= -24 && p.MaxDb <= 0 && p.UnitSize < 30), "linesound: farther off only the low part is left, and close by nothing gets louder than it was recorded");
				tr.V = 14; tr.Derailed = 1; v = V(); Check(v.RollV == 0 && v.SquealV == 0, "linesound: a derailed train doesn't roll"); tr.Derailed = 0;
			}
			// ---- a real stop, driven by the machine: does it brake as the squeal expects?
			{
				tr.V = 12; float most = 0; for (int i = 0; i < 300 && tr.V > 0; i++) { tr.Throttle = 0; tr.Brake = 0.8f; TR.Step(0.1); most = MathF.Max(most, TrainSound.Brakes(tr)); } Check(most > 0.4f && tr.V <= 0.01f, $"linesound: braking to a stand it squeals up to {most:0.00}");
			}
			// ---- what it costs
			{
				tr.V = 14; V(5); var list = Fleet(50, i => new Vector3(eye.X + i % 5 * 40 - 80, eye.Y, eye.Z - 30 - i / 5 * 60)); foreach (var q in list) { q.V = 14; q.Auto = false; } L.AddRange(list); SN.Step(0.5f, 0.016f); double us = 1e9; for (int r = 0; r < 20; r++) { var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 10; i++) SN.Step(0.5f, 0.016f); us = Math.Min(us, sw.Elapsed.TotalMilliseconds * 100); } Check(us < 600, $"linesound: the sounds of 51 trains take {us:0} µs a frame here");
			}
		}
		ln.Spans = spans0; ln.K = k0; Clock.Speed = 0; L.Clear(); undo(); L.AddRange(had); Trains.Adhesion = adh0; Settings.D.SoundFx = fx0; Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; (Cam.Follow, Cam.Goal) = (follow0, goal0); await Frames(3);
	}
}
