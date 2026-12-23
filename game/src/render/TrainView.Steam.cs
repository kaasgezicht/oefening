using Godot;
using System;

namespace Trein;

// White steam (js/train.js Particles.drain / whistle): from the drain cocks under both cylinders while the engine starts (throttle
// open, under 4 m/s), blowing out sideways and rolling away over the ballast; and a jet above the boiler with every whistle.
public partial class TrainView
{
	static readonly Vector3 DrainAt = new(5.6f, 0.6f, 1.3f), WhistleAt = new(-2.0f, 4.58f, 0);   // LOCOS['01'].drain, .whistle
	public const float WhistleSteam = 1.3f;   // seconds
	ParticleProcessMaterial drainProc, whistleProc; QuadMesh steamQuad;

	static GradientTexture1D Fade(float a) => new() { Gradient = new Gradient { Offsets = new[] { 0f, 0.12f, 1f }, Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, a), new Color(0.97f, 0.98f, 1f, 0) } } };
	void SteamInit()
	{
		// from 0.3 to 1.8 m (web sizes), out at ~3 m/s, a little up
		drainProc = new ParticleProcessMaterial { Direction = new Vector3(0, 0.22f, 1), Spread = 20, InitialVelocityMin = 2.2f, InitialVelocityMax = 5f, Gravity = new Vector3(0, 0.6f, 0), DampingMin = 1.2f, DampingMax = 2f,
			ScaleMin = 0.7f, ScaleMax = 1.3f, ScaleCurve = new CurveTexture { Curve = Curve01(0.17f, 1.15f) }, ColorRamp = Fade(0.45f) };
		whistleProc = new ParticleProcessMaterial { Direction = Vector3.Up, Spread = 5, InitialVelocityMin = 4, InitialVelocityMax = 6, Gravity = new Vector3(0.3f, 0.6f, 0), DampingMin = 1.5f, DampingMax = 2.5f,
			ScaleMin = 0.6f, ScaleMax = 0.85f, ScaleCurve = new CurveTexture { Curve = Curve01(0.12f, 1f) }, ColorRamp = Fade(0.95f) };
		steamQuad = new QuadMesh { Size = new Vector2(1.8f, 1.8f), Material = smokeQuad.Material };
	}

	GpuParticles3D Jet(ParticleProcessMaterial m, int n, double life)
	{
		var p = new GpuParticles3D { Amount = n, Lifetime = life, Randomness = 0.4f, ProcessMaterial = m, DrawPass1 = steamQuad, LocalCoords = false, Emitting = false,
			VisibilityAabb = new Aabb(new Vector3(-12, -3, -12), new Vector3(24, 18, 24)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(Speed.Fx(p)); return p;
	}
	void SteamMake(Shown s) { s.DrainL = Jet(drainProc, 36, 1.4); s.DrainR = Jet(drainProc, 36, 1.4); s.Whistle = Jet(whistleProc, 40, 1.1); }

	void SteamStep(Shown s, Transform3D x, float dt)
	{
		var tr = s.T; bool run = main.Clock.Speed > 0; if (run) s.WhistleT -= dt;
		bool drain = run && Drains(tr), blow = run && s.WhistleT > 0;
		if (drain != s.Drain) { s.Drain = drain; s.DrainL.Emitting = s.DrainR.Emitting = drain; }
		if (blow != s.Blow) { s.Blow = blow; s.Whistle.Emitting = blow; }
		if (!drain && !blow) return;
		var o = Origin.Shift; var back = new Basis(-x.Basis.X, x.Basis.Y, -x.Basis.Z);   // the left jet: turned half round
		s.DrainR.GlobalTransform = new Transform3D(x.Basis, x * DrainAt - o); s.DrainL.GlobalTransform = new Transform3D(back, x * (DrainAt * new Vector3(1, 1, -1)) - o);
		s.Whistle.GlobalPosition = x * WhistleAt - o;
	}
	/// the drain cocks are open: starting off
	public static bool Drains(Train tr) => tr.Throttle > 0.15f && MathF.Abs(tr.V) < 4 && tr.Derailed == 0;
	public (bool drain, bool whistle) SteamOf(Train tr) => shown.TryGetValue(tr, out var s) ? (s.DrainL.Emitting && s.DrainR.Emitting, s.Whistle.Emitting) : default;
}
