using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Draws the trains with the web version's models (loco01, tender01, coaches: WebModels), each vehicle drawn between its
// last two ticks so motion is smooth at any clock speed; the wheels and rods turn with the distance run (instance custom x),
// the lamps and lit windows come on at dusk (y), coaches show people at the windows (z). Steam: a particle plume from the
// chimney, thicker with the throttle. Relights the signals from the trains' view of the blocks twice a second.
public partial class TrainView : Node3D
{
	Trains trains; Main main; SignalView signals;
	/// what a train's nodes show now: asked or set only when it changes (every call into the engine costs, and most trains stand still or only roll)
	sealed class Shown { public List<MultiMesh> Mm = new(); public List<MultiMeshInstance3D> Dark = new(); public int[] Lv = Array.Empty<int>(); public Transform3D[] X = Array.Empty<Transform3D>(); public Color[] C = Array.Empty<Color>(); public float Ratio = -1, Run = -1, Gear = 9; public bool Spark, Drain, Blow; public Train T; public LocoKind Loco; public int Royal; public readonly List<string> Names = new(); public List<MultiMeshInstance3D> Cars = new(); public GpuParticles3D Smoke, Sparks, DrainL, DrainR, Whistle; public float WhistleT;
		public void Free() { foreach (var c in Cars.Concat(Dark)) c?.QueueFree(); foreach (var p in new[] { Smoke, Sparks, DrainL, DrainR, Whistle }) p?.QueueFree(); } }
	readonly Dictionary<Train, Shown> shown = new();
	double aspectT;
	float windWas = -1; public Vector3 SmokePull => smokeProc.Gravity; public static Vector3 SmokeDrift(Vector2 wind, float strength) { var d = wind.Normalized() * (0.1f + 2.8f * MathF.Pow(Math.Min(strength, 1.4f), 2)); return new Vector3(d.X, 0.7f, d.Y); }
	ParticleProcessMaterial smokeProc, sparkProc; QuadMesh smokeQuad, sparkQuad;
	public Sfx Sfx; public TrainSound Sound; const float CloudLow = 680;   // (Clouds.Base 700)
	public int SmokeOrder => smokeQuad.Material.RenderPriority;
	public int Vehicles { get; private set; }
	Train lit; Material litMat;
	/// the train under the pointer shines a little (null: none)
	public void Light(Train tr) { lit = tr; litMat ??= StationView.Shine(); foreach (var s in shown.Values) foreach (var c in s.Cars) if (c != null) c.MaterialOverlay = s.T == lit ? litMat : null; }
	public Vector3 ChimneyAt(Train tr) => shown.TryGetValue(tr, out var s) ? s.Smoke.Position : Vector3.Zero; public string ModelOf(Train tr) => shown.TryGetValue(tr, out var s) ? s.Loco.Model : null; public string ModelOf(Train tr, int car) => shown.TryGetValue(tr, out var s) && car < s.Names.Count ? s.Names[car] : null;
	public bool IsLit(Train tr) => shown.TryGetValue(tr, out var s) && s.Cars.Exists(c => c?.MaterialOverlay != null);
	public Vector3 CarAt(Train tr, int i) => shown.TryGetValue(tr, out var s) && s.Cars[i] is { } c ? c.Visible ? c.Position : s.X[i].Origin : new Vector3(1e6f, 0, 0);   // where its node stands

	public void Init(Main m, Trains t, SignalView sv)
	{
		main = m; trains = t; signals = sv;
		Sfx = new Sfx(); AddChild(Sfx);
		// sounds: a chuff per exhaust beat (louder when working), the whistle leaving a station, rail joints near the camera
		Sound = new TrainSound(); AddChild(Sound); Sound.Init(m, t); Sound.Tooted = tr => { if (shown.TryGetValue(tr, out var s)) s.WhistleT = 0.9f; }; if (!Sound.Ready) trains.Puff += tr => { if (tr.Pose.Length > 0 && MathF.Abs(tr.V) < 25) Sfx.Play(Sfx.Chuff, tr.Pose[0] * LocoKind.Of(tr).Chim, -14 + 12 * tr.Throttle, 0.9f + (float)GD.RandRange(0, 0.15)); };   // (without the recordings: a chuff made in code)
		trains.Toot += tr => { if (tr.Pose.Length > 0) { bool three = trains.Fitted("trainwhistle"); Sfx.Play(three ? Sfx.Whistle3 : (LocoKind.Of(tr) == LocoKind.Black ? TrainSound.Whistle01 : null) ?? Audio.Whistle ?? (AudioStream)Sfx.Whistle, tr.Pose[0] * LocoKind.Of(tr).Chim, three || Audio.Whistle != null ? -6 : -2); } if (shown.TryGetValue(tr, out var s)) s.WhistleT = WhistleSteam; };
		trains.Crackers += tr => { if (tr.Pose.Length > 0) Sfx.Play(Sfx.Cracks, tr.Pose[0].Origin, 2); };
		trains.Crash += tr => { if (tr.Pose.Length > 0) Sfx.Play(Sfx.Crash, tr.Pose[0].Origin, 3); };
		if (!Sound.Ready) trains.JointClick += tr => { if (tr.Pose.Length > 1 && MathF.Abs(tr.V) > 2) Sfx.Play(Sfx.Clack, tr.Pose[1].Origin, -10, 0.8f + MathF.Min(MathF.Abs(tr.V) / 40, 0.5f)); };
		sparkProc = new ParticleProcessMaterial
		{
			Direction = new Vector3(0, 0.6f, 0), Spread = 70, InitialVelocityMin = 2, InitialVelocityMax = 5, Gravity = new Vector3(0, -9, 0), ScaleMin = 0.6f, ScaleMax = 1.2f,
			ColorRamp = new GradientTexture1D { Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { new Color(1, 0.9f, 0.5f, 1), new Color(1, 0.35f, 0.05f, 0) } } },
		};
		sparkQuad = new QuadMesh { Size = new Vector2(0.09f, 0.09f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true, EmissionEnabled = true, Emission = new Color(1, 0.6f, 0.2f) } };
		smokeProc = new ParticleProcessMaterial
		{
			Direction = new Vector3(0, 1, 0), Spread = 7, InitialVelocityMin = 6.5f, InitialVelocityMax = 9f, Gravity = new Vector3(0.4f, 0.7f, 0),   // (shot out by the exhaust; dense at once: it took 0.7 s to show, and was behind the engine by then)
			DampingMin = 3f, DampingMax = 4.5f, ScaleMin = 0.8f, ScaleMax = 1.3f,
			ScaleCurve = new CurveTexture { Curve = Curve01(0.24f, 1.25f) },
			ColorRamp = new GradientTexture1D { Gradient = new Gradient { Offsets = new[] { 0f, 0.02f, 0.3f, 1f }, Colors = new[] { new Color(0.95f, 0.95f, 0.95f, 0.0f), new Color(0.90f, 0.90f, 0.91f, 0.85f), new Color(0.90f, 0.90f, 0.91f, 0.42f), new Color(0.85f, 0.86f, 0.88f, 0f) } } },
		};
		var puff = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
			Gradient = new Gradient { Offsets = new[] { 0f, 0.55f, 1f }, Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0) } } };
		smokeQuad = new QuadMesh
		{
			Size = new Vector2(2.4f, 2.4f),
			Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
				AlbedoTexture = puff, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
		};
		SteamInit();
	}

	static Curve Curve01(float a, float b) { var c = new Curve(); c.AddPoint(new Vector2(0, a)); c.AddPoint(new Vector2(1, b)); return c; }

	void Sync()
	{
		foreach (var tr in trains.List) if (!shown.ContainsKey(tr)) shown[tr] = Make(tr);
		var gone = new List<Train>(); foreach (var k in shown.Keys) if (!trains.List.Contains(k)) gone.Add(k);
		foreach (var k in gone) { shown[k].Free(); shown.Remove(k); }
		// the consist changed (coaches added or taken off)
		foreach (var tr in trains.List) if (shown[tr].Cars.Count != tr.Veh.Count || shown[tr].Loco != LocoKind.Of(tr) || shown[tr].Royal != tr.Veh.Count(v => v.Royal)) { shown[tr].Free(); shown[tr] = Make(tr); }
	}

	Shown Make(Train tr)
	{
		var s = new Shown { T = tr, Loco = LocoKind.Of(tr), Royal = tr.Veh.Count(v => v.Royal) };
		foreach (var v in tr.Veh) { var mi = WebModels.Place(v.Model, Transform3D.Identity, new Color(0, 0, 0.5f, 0), moves: true); if (mi != null) AddChild(mi); s.Names.Add(v.Model); s.Dark.Add(DarkOf(v.Model, mi)); s.Cars.Add(mi); s.Mm.Add(mi?.Multimesh); }
		s.X = new Transform3D[s.Cars.Count]; s.C = new Color[s.Cars.Count]; s.Lv = new int[s.Cars.Count]; Array.Fill(s.C, new Color(-1, 0, 0, 0));
		s.Smoke = new GpuParticles3D { Amount = 90, Lifetime = 3.6, Randomness = 0, ProcessMaterial = smokeProc, DrawPass1 = smokeQuad, LocalCoords = false, Emitting = true,
			VisibilityAabb = new Aabb(new Vector3(-40, -10, -40), new Vector3(80, 60, 80)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(Speed.Fx(s.Smoke));
		s.Sparks = new GpuParticles3D { Amount = 40, Lifetime = 0.5, ProcessMaterial = sparkProc, DrawPass1 = sparkQuad, LocalCoords = false, Emitting = false,
			VisibilityAabb = new Aabb(new Vector3(-20, -5, -20), new Vector3(40, 20, 40)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(Speed.Fx(s.Sparks)); SteamMake(s);
		return s;
	}

	/// people at a coach's windows; how full a wagon is (its load is a part of the model: art/trains.py), in steps of 1 %
	public static float Fill(Veh v) => v.Kind == "coach" ? 0.55f : v.Kind == "wagon" && v.Cargo is "grain" or "wood" ? MathF.Round(Math.Clamp(v.Load / Veh.WagonCap, 0, 1) * 100) / 100 : 0;
	/// the place between two ticks: a tick turns a vehicle by a degree at most, so its axes are simply mixed (InterpolateWith works out whole rotations, which is far dearer)
	static Transform3D Between(in Transform3D p, in Transform3D q, float a)
	{
		if (p == q || p.Basis.X.LengthSquared() < 0.5f) return q; if (p.Basis.X.Dot(q.Basis.X) < 0.99f || p.Basis.Y.Dot(q.Basis.Y) < 0.99f) return p.InterpolateWith(q, a);
		return new Transform3D(new Basis(p.Basis.X.Lerp(q.Basis.X, a), p.Basis.Y.Lerp(q.Basis.Y, a), p.Basis.Z.Lerp(q.Basis.Z, a)), p.Origin.Lerp(q.Origin, a));
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Trains");
		if (trains == null) return;
		Sync();
		float a = Math.Clamp(main.Clock.Alpha, 0, 1), tod = main.Clock.ShownTime; float lamps = tod < 6.5f || tod > 19.5f ? 1 : tod < 7.5f ? 7.5f - tod : tod > 18.5f ? tod - 18.5f : 0;
		int nv = 0; FarStart(); Sound.Step(a, (float)delta);
		// smoke before the clouds behind it (they are drawn last and painted it out); from above or inside them, and under water, the other way round
		int first = eye.Y > 0 && eye.Y < CloudLow ? 101 : 0; if (smokeQuad.Material.RenderPriority != first) smokeQuad.Material.RenderPriority = sparkQuad.Material.RenderPriority = first;
		foreach (var s in shown.Values)
		{
			var tr = s.T; float dist = Mathf.Lerp(tr.PrevDist, tr.Dist, a), turned = dist + Mathf.Lerp(tr.PrevSpin, tr.Spin, a), want = Motion.Reverser(tr);
			s.Gear = s.Gear > 1 ? want : MathF.Abs(want - s.Gear) < 0.02f ? s.Gear : Mathf.MoveToward(s.Gear, want, (float)delta * Math.Min(main.Clock.Speed, 4)); float gear = MathF.Round(s.Gear * 100) / 100;
			for (int i = 0; i < s.Cars.Count && i < tr.Pose.Length; i++)
			{
				var mi = s.Cars[i]; if (mi == null) continue;
				var x = Between(tr.Prev[i], tr.Pose[i], a);
				if (tr.Shake > 0) x.Origin += new Vector3(0, MathF.Sin((float)Time.GetTicksMsec() * 0.06f) * 0.05f * tr.Shake, 0);
				var col = tr.Veh[i].Drive ? new Color(turned, lamps, 0, gear) : new Color(dist, lamps, Fill(tr.Veh[i]), 0); nv++;
				if (i == 0) SteamStep(s, x, (float)delta);
				if (Level(s, i, x, col)) { if (s.X[i] != x) { s.X[i] = x; if (i == 0) s.Smoke.Position = x * LocoKind.Of(tr).Chim; } continue; }
				if (s.X[i] != x) { s.X[i] = x; mi.Transform = x; if (s.Dark[i] != null) s.Dark[i].Transform = x; if (i == 0) s.Smoke.Position = x * LocoKind.Of(tr).Chim; }
				if (s.C[i] != col) { s.C[i] = col; s.Mm[i].SetInstanceCustomData(0, col); s.Dark[i]?.Multimesh.SetInstanceCustomData(0, col); }
			}
			// steam: a wisp when standing, a plume when working hard
			float ratio = Math.Clamp(0.12f + tr.Throttle * 0.88f * (1.2f - MathF.Min(MathF.Abs(tr.V) / 30f, 0.7f)), 0.05f, 1f), go = main.Clock.Speed == 0 ? 0 : 1;
			// slow and working: a puff at every beat of the exhaust, hardly anything between them
			var (at, ps) = Motion.Beat(tr, turned); if (tr.Throttle > 0.05f && ps is > 0.2f and < 6) ratio = at < 0.4f ? Math.Min(1, 0.35f + ratio * 1.3f) : 0.05f;
			if (ratio != s.Ratio) { s.Ratio = ratio; s.Smoke.AmountRatio = ratio; }
			if (go != s.Run) { s.Run = go; s.Smoke.SpeedScale = s.Sparks.SpeedScale = s.DrainL.SpeedScale = s.DrainR.SpeedScale = s.Whistle.SpeedScale = go; }
			// sparks from the wheels: braking hard at speed, or running on worn track
			bool sp = main.Clock.Speed > 0 && MathF.Abs(tr.V) > 3 && (tr.Brake > 0.6f || tr.WearCap != null); if (sp != s.Spark) { s.Spark = sp; s.Sparks.Emitting = sp; }
			if (sp && s.X.Length > 0) s.Sparks.Position = s.X[0] * new Vector3(1.2f, 0.15f, 0);   // under the driving wheels (they flew at the corner of the world)
		}
		Vehicles = nv; FarEnd();
		// the smoke goes with the wind
		var we = main.World.Weather; if (we != null) { float wi = we.Eff().wind; if (MathF.Abs(wi - windWas) > 0.03f) { windWas = wi; smokeProc.Gravity = SmokeDrift(main.World.Clouds?.Wind ?? Vector2.Right, wi); } }
		if ((aspectT -= delta) < 0) { aspectT = 0.5; if (main.World.Net.Signals.Count > 0) signals?.SetAspects(trains.SignalRed); }
	}
}
