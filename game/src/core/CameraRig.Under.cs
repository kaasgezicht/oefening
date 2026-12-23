using Godot;
using System;

namespace Trein;

// Swimming with the camera (plan step SUB1): under the sea the view is no longer an orbit round a point on the ground but an eye that goes where it
// looks. The same hands do it: what pans now swims, what turns now looks round, what zooms goes up and down. Dist and Pitch stay what they were, so
// coming up (or loading a game saved down there) shows the view from before. Whatever asks the view to go elsewhere (a train, the map) ends it.
public partial class CameraRig
{
	public bool Under { get; private set; }
	public Func<float, float, float> Bed;    // the sea floor, and
	public Func<float, float, float?> Sea;   // the sea's surface there now, waves too (null: no sea)
	public float EyePitch;                   // how it looks: up positive
	public const float SwimBed = 1.4f, SwimTop = 1.6f, SwimMin = 5;   // kept off the ground and the waves; no diving in less water
	Vector3 eye, swim, swam; float distAt; Vector3 lastTarget;
	public Vector3 Eye => eye;

	bool Room(float x, float z) => Sea?.Invoke(x, z) is float s && s - Bed(x, z) > SwimMin - 0.4f;
	/// goes under at the place looked at, or the nearest water deep enough within 200 m; deep: metres down (else a little under the waves). False: no sea there
	public bool Dive(float? deep = null)
	{
		if (Sea == null || Bed == null) return false; if (Under) return true; float x = Target.X, z = Target.Z; bool ok = false;
		for (int r = 0; r <= 200 && !ok; r += 20) for (int k = 0; k < (r == 0 ? 1 : 12); k++) { float a = k * Mathf.Tau / 12, px = Target.X + r * MathF.Cos(a), pz = Target.Z + r * MathF.Sin(a); if (Sea(px, pz) is float s0 && s0 - Bed(px, pz) > SwimMin) { x = px; z = pz; ok = true; break; } }
		if (!ok) return false; float s = Sea(x, z).Value; Follow = null; Goal = null; Under = true; EyePitch = -0.12f; swam = swim = Vector3.Zero; distAt = Dist;
		eye = new Vector3(x, 0, z); eye.Y = Mathf.Clamp(s - (deep ?? 6), Bed(x, z) + SwimBed + 0.6f, s - SwimTop); Target = lastTarget = eye; return true;
	}
	public void ComeUp()
	{
		if (!Under) return; Under = false; Dist = distAt; if (Target == lastTarget) { Target = new Vector3(eye.X, Sea?.Invoke(eye.X, eye.Z) ?? eye.Y, eye.Z); }
	}
	/// where the eye is and how it looks at once (pictures, tests)
	public void PutEye(Vector3 at, float yaw, float pitch) { eye = Target = lastTarget = at; Yaw = yaw; EyePitch = pitch; swam = swim = Vector3.Zero; }

	void Look(Vector2 d) { Yaw -= d.X * 0.006f; EyePitch = Mathf.Clamp(EyePitch - d.Y * 0.005f, -1.35f, 1.35f); }
	/// d: as Pan gets it, about 650 a second from the keys: 9 m/s
	void Swim(Vector2 d) => swim += (Side * -d.X + Ahead * d.Y) * 0.014f;
	Vector3 Ahead => new(-MathF.Sin(Yaw) * MathF.Cos(EyePitch), MathF.Sin(EyePitch), -MathF.Cos(Yaw) * MathF.Cos(EyePitch));
	Vector3 Side => new(MathF.Cos(Yaw), 0, -MathF.Sin(Yaw));

	/// false: the view is wanted elsewhere, the orbit takes over
	bool StepUnder(float dt)
	{
		if (Follow != null || Goal != null || Target != lastTarget || Cab?.Invoke() != null) { ComeUp(); return false; }
		if (Dist != distAt) { swim.Y += MathF.Log(distAt / MathF.Max(Dist, 0.01f)) * 5; Dist = distAt; }
		// soft: what was asked is swum over the next moments
		swam += swim; swim = Vector3.Zero; var step = swam * MathF.Min(1, dt * 7); swam -= step; float x = eye.X, z = eye.Z;
		if (Room(x + step.X, z + step.Z)) { x += step.X; z += step.Z; } else if (Room(x + step.X, z)) x += step.X; else if (Room(x, z + step.Z)) z += step.Z;   // (along the shore)
		float top = (Sea(x, z) ?? eye.Y + SwimTop) - SwimTop, bed = Bed(x, z); for (int k = 0; k < 6; k++) bed = MathF.Max(bed, Bed(x + 1.5f * MathF.Cos(k), z + 1.5f * MathF.Sin(k)));
		float low = Bed(x, z), y = MathF.Min(top, MathF.Max(bed + SwimBed, eye.Y + step.Y)); if (top < low + SwimBed) y = (top + SwimTop + low) / 2;   // (a wave trough over a shallow: halfway)
		eye = new Vector3(x, y, z); Target = lastTarget = eye;
		LookAtFromPosition(eye, eye + Ahead, Vector3.Up); Fov = 68; KeepAspect = KeepAspectEnum.Height; return true;
	}
}
