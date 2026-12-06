using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the trains with the web version's models (loco01, tender01, coaches: WebModels), each vehicle drawn between its
// last two ticks so motion is smooth at any clock speed; the wheels and rods turn with the distance run (instance custom x),
// the lamps and lit windows come on at dusk (y), coaches show people at the windows (z). Steam: a particle plume from the
// chimney, thicker with the throttle. Relights the signals from the trains' view of the blocks twice a second.
public partial class TrainView : Node3D
{
	Trains trains; Main main; SignalView signals;
	sealed class Shown { public Train T; public List<MultiMeshInstance3D> Cars = new(); public GpuParticles3D Smoke; }
	readonly Dictionary<Train, Shown> shown = new();
	static readonly Vector3 Chimney = new(5.9f, 4.62f, 0);   // js/train.js LOCOS['01'].chim, loco frame
	double aspectT;
	ParticleProcessMaterial smokeProc; QuadMesh smokeQuad;
	public int Vehicles { get; private set; }

	public void Init(Main m, Trains t, SignalView sv)
	{
		main = m; trains = t; signals = sv;
		smokeProc = new ParticleProcessMaterial
		{
			Direction = new Vector3(0, 1, 0), Spread = 12, InitialVelocityMin = 3.5f, InitialVelocityMax = 6f, Gravity = new Vector3(0.4f, 0.7f, 0),
			DampingMin = 1.6f, DampingMax = 2.4f, ScaleMin = 0.8f, ScaleMax = 1.3f,
			ScaleCurve = new CurveTexture { Curve = Curve01(0.35f, 1f) },
			ColorRamp = new GradientTexture1D { Gradient = new Gradient { Offsets = new[] { 0f, 0.15f, 1f }, Colors = new[] { new Color(0.95f, 0.95f, 0.95f, 0.0f), new Color(0.92f, 0.92f, 0.92f, 0.75f), new Color(0.85f, 0.86f, 0.88f, 0f) } } },
		};
		var puff = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
			Gradient = new Gradient { Offsets = new[] { 0f, 0.55f, 1f }, Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0) } } };
		smokeQuad = new QuadMesh
		{
			Size = new Vector2(2.4f, 2.4f),
			Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
				AlbedoTexture = puff, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
		};
	}

	static Curve Curve01(float a, float b) { var c = new Curve(); c.AddPoint(new Vector2(0, a)); c.AddPoint(new Vector2(1, b)); return c; }

	void Sync()
	{
		foreach (var tr in trains.List) if (!shown.ContainsKey(tr)) shown[tr] = Make(tr);
		var gone = new List<Train>(); foreach (var k in shown.Keys) if (!trains.List.Contains(k)) gone.Add(k);
		foreach (var k in gone) { foreach (var c in shown[k].Cars) c?.QueueFree(); shown[k].Smoke?.QueueFree(); shown.Remove(k); }
		// the consist changed (coaches added or taken off)
		foreach (var s in shown.Values) if (s.Cars.Count != s.T.Veh.Count) { foreach (var c in s.Cars) c?.QueueFree(); s.Smoke?.QueueFree(); var n = Make(s.T); s.Cars = n.Cars; s.Smoke = n.Smoke; }
	}

	Shown Make(Train tr)
	{
		var s = new Shown { T = tr };
		foreach (var v in tr.Veh) { var mi = WebModels.Place(v.Model, Transform3D.Identity, new Color(0, 0, 0.5f, 0)); if (mi != null) AddChild(mi); s.Cars.Add(mi); }
		s.Smoke = new GpuParticles3D { Amount = 90, Lifetime = 4.5, ProcessMaterial = smokeProc, DrawPass1 = smokeQuad, LocalCoords = false, Emitting = true,
			VisibilityAabb = new Aabb(new Vector3(-40, -10, -40), new Vector3(80, 60, 80)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(s.Smoke);
		return s;
	}

	public override void _Process(double delta)
	{
		if (trains == null) return;
		Sync();
		float a = Math.Clamp(main.Clock.Alpha, 0, 1), tod = main.Clock.ShownTime; float lamps = tod < 6.5f || tod > 19.5f ? 1 : tod < 7.5f ? 7.5f - tod : tod > 18.5f ? tod - 18.5f : 0;
		int nv = 0;
		foreach (var s in shown.Values)
		{
			var tr = s.T; float dist = Mathf.Lerp(tr.PrevDist, tr.Dist, a);
			for (int i = 0; i < s.Cars.Count && i < tr.Pose.Length; i++)
			{
				var mi = s.Cars[i]; if (mi == null) continue;
				var x = tr.Prev[i].Basis.X.LengthSquared() < 0.5f ? tr.Pose[i] : tr.Prev[i].InterpolateWith(tr.Pose[i], a);
				if (tr.Shake > 0) x.Origin += new Vector3(0, MathF.Sin((float)Time.GetTicksMsec() * 0.06f) * 0.05f * tr.Shake, 0);
				mi.Transform = x; mi.Multimesh.SetInstanceCustomData(0, new Color(dist, lamps, tr.Veh[i].Kind == "coach" ? 0.55f : 0, 0)); nv++;
				if (i == 0) s.Smoke.GlobalPosition = x * Chimney;
			}
			// steam: a wisp when standing, a plume when working hard
			s.Smoke.AmountRatio = Math.Clamp(0.12f + tr.Throttle * 0.88f * (1.2f - MathF.Min(MathF.Abs(tr.V) / 30f, 0.7f)), 0.05f, 1f);
			s.Smoke.SpeedScale = main.Clock.Speed == 0 ? 0 : 1;
		}
		Vehicles = nv;
		if ((aspectT -= delta) < 0) { aspectT = 0.5; if (main.World.Net.Signals.Count > 0) signals?.SetAspects(trains.SignalRed); }
	}
}
