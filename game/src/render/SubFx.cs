using Godot;
using System;

namespace Trein;

// What you hear and what bubbles round the submarine: a soft hum that rises with the engine (nearly nothing at slow: that is the silent speed), a creak
// near and below what the hull stands, a ping with its echoes, and air from the tanks when it dives, comes up or blows its ballast.
public partial class SubFx : Node3D
{
	const int Max = 140; Sub S; Main main; AudioStreamPlayer motor, one, air; AudioStreamWav ping, echo, creak, hiss, grab, whirr, coin; AudioStreamPlayer arm; int grabs, sales, opened; bool armOn; MultiMesh mm; MultiMeshInstance3D mi; readonly Random rnd = new(5); float R() => (float)rnd.NextDouble();
	struct B { public Vector3 P; public float S, V, Life, Ph; } readonly B[] b = new B[Max]; int next, alive, pings; float acc, creakT = 3, hum; bool under; float puff;
	public float Hum => hum; public int Alive => alive; public int Echoes, Creaks;   // for the self-test
	public void Init(Main m, Sub s) { main = m; S = s; }
	void Build()
	{
		// (under water all sound is dulled above 900 Hz: these lie below it)
		motor = new AudioStreamPlayer { Bus = Sfx.Bus, Stream = Sfx.Loop(1, t => 0.30f * Sin(55, t) + 0.20f * Sin(110, t) * (0.8f + 0.2f * Sin(6, t)) + 0.08f * Sin(165, t) + 0.05f * Sin(331, t) * (0.6f + 0.4f * Sin(11, t))), VolumeDb = -80 }; AddChild(motor);
		ping = Sfx.Make(1.8f, (t, r) => MathF.Min(1, t * 60) * MathF.Exp(-t * 3.0f) * MathF.Min(1, (1.8f - t) * 6) * 0.5f * (Sin(740, t) + 0.25f * Sin(743, t)), 0.9f);
		echo = Sfx.Make(1.4f, (t, r) => MathF.Min(1, t * 14) * MathF.Exp(-t * 3.6f) * MathF.Min(1, (1.4f - t) * 6) * 0.45f * (Sin(587, t) + 0.3f * Sin(590, t)), 0.8f);
		creak = Sfx.Make(1.1f, (t, r) => { float e = MathF.Min(1, t * 9) * MathF.Min(1, (1.1f - t) * 3), f = 95 + 38 * MathF.Sin(t * 3.1f) + 14 * MathF.Sin(t * 17); float ph = f * t % 1; return e * 0.5f * (MathF.Exp(-ph * 7) - 0.14f) * (0.75f + 0.25f * Sin(9, t)); }, 0.22f);
		hiss = Sfx.Make(2.2f, (t, r) => MathF.Min(1, t * 5) * MathF.Min(1, (2.2f - t) * 0.9f) * (0.5f + 0.5f * MathF.Pow(MathF.Abs(MathF.Sin(t * 21 + 3 * MathF.Sin(t * 8))), 3)) * (float)(r.NextDouble() * 2 - 1), 0.10f);
		// the claw: a small motor, and two soft bells when it has something
		whirr = Sfx.Loop(0.5f, t => 0.16f * Sin(180, t) + 0.10f * Sin(362, t) * (0.7f + 0.3f * Sin(14, t)) + 0.05f * Sin(540, t)); arm = new AudioStreamPlayer { Bus = Sfx.Bus, Stream = whirr, VolumeDb = -14 }; AddChild(arm); coin = Sfx.Coin();
		grab = Sfx.Make(0.9f, (t, r) => 0.5f * MathF.Exp(-t * 40) * Sin(120, t) + 0.3f * Bell(t - 0.10f, 523) + 0.3f * Bell(t - 0.22f, 784), 0.8f); static float Bell(float u, float f) => u < 0 ? 0 : MathF.Min(1, u * 120) * MathF.Exp(-u * 7) * Sin(f, u) * MathF.Min(1, Math.Max(0, 0.68f - u) * 10);
		one = new AudioStreamPlayer { Bus = Sfx.Bus }; air = new AudioStreamPlayer { Bus = Sfx.Bus }; AddChild(one); AddChild(air);
		mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = Max, VisibleInstanceCount = 0 };
		mi = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sub_bubbles.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-60, -60, -60), new Vector3(120, 120, 120)) }; AddChild(mi);
		static float Sin(float f, float t) => MathF.Sin(2 * MathF.PI * f * t);
	}
	void Say(AudioStreamPlayer p, AudioStream s, float db, float pitch = 1) { if (!Settings.D.SoundFx) return; p.Stream = s; p.VolumeDb = db; p.PitchScale = pitch; p.Play(); }
	void Blow(Vector3 at, float size, float spread) { var p = S.Pos + S.Frame * at + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * spread; b[next] = new B { P = p, S = size * (0.5f + R()), V = 1.2f + R() * 1.1f, Life = 4.5f + R() * 3, Ph = R() * 6 }; next = (next + 1) % Max; }

	public override void _Process(double delta)
	{
		if (S == null || !S.On && alive == 0) { if (motor?.Playing == true) motor.Stop(); if (arm?.Playing == true) arm.Stop(); if (mi != null) mi.Visible = false; hum = 0; return; }
		using var __prof = Prof.S("Sub"); if (mm == null) Build(); bool run = main.Clock.Speed > 0 && main.InGame && S.On; float dt = main.Clock.Speed > 0 ? (float)Math.Min(delta, 0.05) : 0;
		// the motor: loud with the speed asked for; silent when slow under water
		float v = MathF.Abs(S.V), want = !run ? 0 : S.Under ? S.Noise * 0.9f + (S.Order != 0 ? 0.06f : 0) : Math.Clamp(v / 8, 0, 1) * 0.6f + (S.Batt < 1 ? 0.12f : 0); hum += (want - hum) * Math.Min(1, (float)delta * 2.5f);
		bool play = hum > 0.02f && Settings.D.SoundFx; if (play != motor.Playing) { if (play) motor.Play(); else motor.Stop(); } if (play) { motor.VolumeDb = Mathf.LinearToDb(hum) - 13; motor.PitchScale = 0.75f + 0.55f * Math.Clamp(v / 5, 0, 1.2f); }
		var D = main.World.Dive; bool ar = run && (D.Arm > 0 || D.Cutting || D.Filling || D.Jobs?.Working == true) && Settings.D.SoundFx; if (ar != arm.Playing) { if (ar) arm.Play(); else arm.Stop(); } if (D.Grabs != grabs) { if (D.Grabs > grabs) Say(one, grab, -8); grabs = D.Grabs; } if (D.Opened + D.Lifted != opened) { if (D.Opened + D.Lifted > opened) Say(one, creak, -10); opened = D.Opened + D.Lifted; } int sold = D.Unloads + (D.Jobs?.Finished ?? 0); if (sold != sales) { if (sold > sales) Say(one, coin, -8); sales = sold; }
		if (S.Pings != pings) { if (S.PingT < 1) { Say(one, ping, -9); Echoes = 0; } pings = S.Pings; }
		// the echoes come back one by one, nearest first, softer from further away
		if (Echoes < S.Found.Count && S.PingT < Sub.PingLast && S.PingT > S.Found[Echoes].D * 2 / Sub.PingV) { var e = S.Found[Echoes++]; if (Echoes <= 3) Say(one, echo, -13 - e.D / 20, e.Kind == 1 ? 1 : 1.3f); }
		if (run && S.Under && S.Depth > S.MaxDepth * 0.9f && (creakT -= dt) <= 0) { creakT = S.Depth > S.MaxDepth ? 2.2f + R() * 2 : 5 + R() * 5; Say(air, creak, S.Depth > S.MaxDepth ? -9 : -16, 0.8f + R() * 0.4f); Creaks++; }
		// air from the tanks
		if (S.Under != under) { under = S.Under; if (run) { puff = under ? 1.6f : 0; if (under) Say(air, hiss, -12); } } if (S.Blow && under) { if (puff <= 0 && run) Say(air, hiss, -8, 0.85f); puff = 0.8f; }
		if (under && S.W < -0.4f && S.Depth < 6) puff = Math.Max(puff, 0.4f);   // the tanks fill until it is well under
		puff = Math.Max(0, puff - dt); acc += dt * (S.Under ? puff > 0 ? 38 : v > 2.4f ? (v - 2) * 3 : 0.7f : 0); if (!S.On) acc = 0;
		while (acc >= 1) { acc--; if (puff > 0) Blow(new Vector3(R() * 5 - 2.8f, -0.5f, rnd.Next(2) == 0 ? -1.7f : 1.7f), 0.21f, 0.7f); else if (v > 2.4f) Blow(SubView.Prop, 0.12f, 0.9f); else Blow(new Vector3(0.6f, 3, 0), 0.10f, 0.4f); }
		alive = 0; float top = S.Sea - 0.15f; mi.Position = S.Pos; mi.Visible = main.World.UnderView?.On == true;
		for (int i = 0; i < Max; i++)
		{
			ref var q = ref b[i]; if (q.Life <= 0) continue; q.Life -= dt; q.P.Y += q.V * dt; q.S += q.S * 0.05f * dt; if (q.P.Y > top || q.P.DistanceSquaredTo(S.Pos) > 2500) { q.Life = 0; continue; }
			float w = 0.12f * MathF.Sin(q.Life * 4 + q.Ph); mm.SetInstanceTransform(alive, new Transform3D(Basis.FromScale(Vector3.One * q.S), q.P - S.Pos + new Vector3(w, 0, -w))); mm.SetInstanceCustomData(alive++, new Color(Math.Min(1, q.Life) * 0.7f, 0, 0));
		}
		mm.VisibleInstanceCount = alive;
	}
}
