using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Sounds on the line (plan step 13E2): the wheels of the two vehicles nearest the camera over the joints, axle by axle; the coaches rolling, hollow on a bridge; the ring of a tunnel; wheels that
// squeal in a tight curve or under the brake; couplings that take up the slack; higher coming, lower going. All of it at the vehicle nearest the camera, for that is what one hears
public partial class TrainSound
{
	public const float Joint = 18, Axle = 1.25f;   // metres between rail joints; half the wheelbase of a bogie
	readonly AudioStream[] joint = new AudioStream[4], clank = new AudioStream[2]; AudioStreamWav roll, hollow, squeal; Vector3? rode; Vector3 camV;
	/// for the self-test: every wheel over a joint (train, vehicle, axle 0..3, joint, seconds to go)
	public Action<Train, int, int, long, double> Knock;

	public bool Buried;   // (Main.Journey.cs: its tunnel is only there for the ear)
	bool LineInit()
	{
		for (int i = 0; i < 4; i++) joint[i] = Wav($"joint_{i + 1}"); for (int i = 0; i < 2; i++) clank[i] = Wav($"clank_{i + 1}"); roll = Wav("roll", true); hollow = Wav("hollow", true); squeal = Wav("squeal", true);
		return Array.TrueForAll(joint, j => j != null) && Array.TrueForAll(clank, j => j != null) && roll != null && hollow != null && squeal != null;
	}
	/// the ring of a tunnel: a bus of its own before the effects
	static readonly StringName echo = "Tunnel";
	public static StringName Echo { get { if (AudioServer.GetBusIndex(echo) < 0) { _ = Sfx.Bus; int i = AudioServer.BusCount; AudioServer.AddBus(i); AudioServer.SetBusName(i, echo); AudioServer.SetBusSend(i, Sfx.Bus); AudioServer.AddBusEffect(i, new AudioEffectReverb { RoomSize = 0.72f, Damping = 0.4f, Wet = 0.32f, Dry = 0.8f, PredelayMsec = 45, Hipass = 0.1f }); } return echo; } }

	/// a tight curve makes the flanges squeal (0..1); rain wets the rails and quiets them
	public static float Flange(float k, float v) => 0.5f * Mathf.SmoothStep(1 / 330f, 1 / 150f, MathF.Abs(k)) * Mathf.SmoothStep(4, 11, MathF.Abs(v)) * (Trains.Adhesion < 0.9f ? 0.25f : 1);
	/// the blocks squeal as the train comes to a stand
	public static float Brakes(Train tr) => tr.Derailed != 0 ? 0 : 0.8f * Mathf.SmoothStep(0.06f, 0.4f, MathF.Max(tr.Brake, tr.Held)) * (1 - Mathf.SmoothStep(3.5f, 8, MathF.Abs(tr.V))) * Mathf.SmoothStep(0.12f, 0.7f, MathF.Abs(tr.V));
	/// how much the pitch shifts for one who stands still, or rides along (v: metres a second away from the listener)
	public static float Doppler(float away) => 343 / (343 + Math.Clamp(away, -70, 70));

	/// how fast the camera travels when it rides along with something
	void Riding(float dt, int sp)
	{
		var at = main.Cam.Follow?.Invoke(); if (at is { } p && rode is { } q && dt > 0) { var v = (p - q) / dt / Math.Max(sp, 1); if (v.Length() < 90) camV += (v - camV) * Math.Min(1, dt * 6); } else camV = Vector3.Zero; rode = at;
	}

	void Line(Voice v, float a, float dt, int sp, Vector3 eye)
	{
		var tr = v.T; var o = Origin.Shift; Transform3D At(int i) => i < tr.Prev.Length ? tr.Prev[i].InterpolateWith(tr.Pose[i], a) : tr.Pose[i];
		// ---- which vehicle is nearest (it changes only for one clearly nearer)
		int n = Math.Min(tr.Pose.Length, tr.Veh.Count), c = Math.Min(v.Car, n - 1); float best = tr.Pose[c].Origin.DistanceTo(eye) - 3; for (int i = 0; i < n; i++) if (tr.Pose[i].Origin.DistanceTo(eye) is var d && d < best) { best = d; c = i; } v.Car = c;
		var x = At(c); var pos = x.Origin + x.Basis.Y; v.Cars.GlobalPosition = v.Roll.GlobalPosition = v.Hollow.GlobalPosition = v.Squeal.GlobalPosition = pos - o; if (!v.Cars.Playing) v.Cars.Play();
		// ---- where it runs, and where the engine does; from outside a train in a tunnel is dull and faint, from within it rings
		if ((v.Look -= dt) <= 0) { Warn(v, 0.1f); v.Look = 0.1f / Math.Max(1, sp); v.There = trains.Under(tr, c); v.Front = c == 0 ? v.There : trains.Under(tr, 0); v.Inside = v.There.over == 't' && best < 40 && main.World.T is { } T && T.LookSurface(eye.X, eye.Z) > eye.Y + 1 || Buried && v.There.over == 't' && best < 40; }
		float q = Math.Min(1, dt * 4); float Hide(char over) => over == 't' && !v.Inside ? -12 : 0; v.HideE += (Hide(v.Front.over) - v.HideE) * q; v.HideC += (Hide(v.There.over) - v.HideC) * q;
		void Put(AudioStreamPlayer3D p, char over, float cut, float hide) { var bus = over == 't' ? Echo : Sfx.Bus; if (p.Bus != bus) p.Bus = bus; p.AttenuationFilterCutoffHz = over == 't' && !v.Inside ? cut * 0.35f : cut; if (p == v.Stack || p == v.Cars) p.VolumeDb = hide; }
		Put(v.Stack, v.Front.over, 2600, v.HideE); Put(v.Simmer, v.Front.over, 4000, 0); Put(v.Hiss, v.Front.over, 4000, 0); foreach (var p in new[] { v.Cars, v.Roll, v.Hollow, v.Squeal }) Put(p, v.There.over, 3200, v.HideC);
		// ---- higher as it comes, lower as it goes
		var to = pos - eye; float f = to.Length() < 0.5f ? 1 : Doppler((x.Basis.X * tr.V - camV).Dot(to.Normalized())); v.Pitch += (f - v.Pitch) * Math.Min(1, dt * 12); v.Stack.PitchScale = v.Cars.PitchScale = v.Simmer.PitchScale = v.Pitch; v.Hiss.PitchScale = v.Pitch * (v.Blowing ? 0.78f : 1);
		// ---- rolling: louder and a little higher the faster; a bridge sounds along, one of steel or timber the most
		float V = MathF.Abs(tr.V), lie = MathF.Pow(10, v.HideC / 20), run = tr.Derailed != 0 ? 0 : MathF.Pow(Math.Min(1, V / 26), 0.8f), bridge = v.There.over == 'b' ? v.There.style is 2 or 3 or 5 ? 1 : 0.45f : 0;
		v.Roll.PitchScale = (0.72f + 0.45f * Math.Min(1.3f, V / 26)) * v.Pitch; v.Hollow.PitchScale = (0.8f + 0.3f * Math.Min(1.3f, V / 26)) * v.Pitch; Loop(v.Roll, ref v.RollV, V < 0.15f || tr.Derailed != 0 ? 0 : (0.12f + 0.88f * run) * lie, dt, 4); Loop(v.Hollow, ref v.HollowV, V < 0.15f || tr.Derailed != 0 ? 0 : bridge * (0.25f + 0.75f * run), dt, 6);
		// ---- squeal: in the curve it comes and goes, under the brake it lasts till the train stands
		v.Sway += dt * (0.7f + 0.5f * MathF.Sin(v.Sway * 0.37f)); float fl = Flange(v.There.k, tr.V) * (0.35f + 0.65f * MathF.Pow(MathF.Max(0, MathF.Sin(v.Sway)), 2)), br = Brakes(tr); v.Squeal.PitchScale = (br > fl ? 0.8f + 0.02f * V : 1.12f) * v.Pitch; Loop(v.Squeal, ref v.SquealV, tr.Derailed != 0 ? 0 : MathF.Max(fl, br) * lie, dt, 8);
		// ---- joints: every axle of this vehicle and the one beside it
		if (tr.Derailed == 0 && V > 0.4f && V * sp < 90)
		{
			int side = c + 1 < n && (c == 0 || tr.Pose[c + 1].Origin.DistanceTo(eye) < tr.Pose[c - 1].Origin.DistanceTo(eye)) ? c + 1 : c - 1; double p0 = tr.PrevDist, p1 = tr.Dist, at = p0 + (p1 - p0) * a, u = (p1 - p0) / GameClock.Step * sp;
			for (int m = 0; m < 2; m++)
			{
				int i = m == 0 ? c : side; if (i < 0 || i >= n) continue; if (v.On[m] != i) { v.On[m] = i; for (int e = 0; e < 4; e++) v.Wheels[m * 4 + e].Fresh(); } var w = tr.Veh[i]; float back = 0; for (int j = 0; j < i; j++) back += tr.Veh[j].Len + Trains.Couple; back += w.Front; bool two = w.Kind == "wagon";
				for (int e = 0; e < (two ? 2 : 4); e++)
				{
					double off = back - (two ? e == 0 ? w.Pf : w.Pr : (e < 2 ? w.Pf : w.Pr) + (e % 2 == 0 ? Axle : -Axle)); int ax = e, car = i;
					v.Wheels[m * 4 + e].Due(at - off, u, Joint, dt, p1 - off, tr.V * sp, (k, t) =>
					{
						Blow(v, v.Cars, joint[(int)(((k + ax) % 4 + 4) % 4)], t, Mathf.LinearToDb(0.25f + 0.75f * run) - (car == c ? 0 : 4) - (ax % 2 == 0 ? 0 : 1.5f), (w.Drive ? 0.85f : 0.95f) + 0.12f * run - (v.There.over == 'b' ? 0.08f : 0)); Knock?.Invoke(tr, car, ax, k, t);
					});
				}
			}
		}
		// ---- slack: starting off the couplings tighten one after another, at a stop the buffers close
		bool moving = V > 0.06f; if (moving != v.Moving) { v.Moving = moving; if (v.Known && tr.Derailed == 0) for (int i = 1; i < Math.Min(n, 9); i++) if (moving || i < 4) v.Slack.Add((i * (moving ? 0.16f : 0.11f), i % 2, moving ? -3 - i : -11 - 2 * i)); } v.Known = true;
		for (int i = v.Slack.Count - 1; i >= 0; i--) { var s = v.Slack[i]; s.t -= dt * sp; if (s.t > 0) { v.Slack[i] = s; continue; } v.Slack.RemoveAt(i); v.Clanks++; Shot(v, v.Cars, clank[s.which], 0, s.db, 1 + 0.06f * (i % 3)); }
	}
}
