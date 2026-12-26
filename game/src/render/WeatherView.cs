using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the weather (world/Weather.cs): rain streaks and snowflakes falling in a box round the camera (GPU particles, slanted by the
// wind), mist and rain closing the fog in, the overcast sky and the cloud cover, the wind on the waves, lightning (a branching bolt
// for a strike, a flash in the sky for both). The web's R.drawPrecip, Weather.strike and the atmosphere's weather terms.
public partial class WeatherView : Node3D
{
	Weather W; Main main; GpuParticles3D rain, snow; MeshInstance3D bolt; StandardMaterial3D boltMat; float boltT;
	public float RainShown, SnowShown;   // the self-test reads what is falling
	public Vector4 SeasonSent, WeatherSent;   // what the shaders were last given (the headless renderer keeps no globals to read back)
	const int RainMax = 9000, SnowMax = 16000;

	public void Init(Main m, Weather w)
	{
		main = m; W = w;
		rain = Precip(RainMax, new QuadMesh { Size = new Vector2(0.025f, 0.75f) }, new Color(0.72f, 0.78f, 0.86f, 0.42f), 11f, 0.9f);
		snow = Precip(SnowMax, new QuadMesh { Size = new Vector2(0.12f, 0.12f) }, new Color(1, 1, 1, 0.9f), 1.1f, 6f);
		boltMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.92f, 0.94f, 1f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			EmissionEnabled = true, Emission = new Color(0.8f, 0.85f, 1f), EmissionEnergyMultiplier = 4f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
		bolt = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(bolt);
		W.Strike += (isBolt, d) => { if (main.World?.Clouds is { } cl && GetViewport()?.GetCamera3D() is { } cm) { var w = -cm.GlobalBasis.Z; float az = MathF.Atan2(w.Z, w.X) + ((float)Random.Shared.NextDouble() - 0.5f) * 1.4f, far = d + 1500; var at = cm.GlobalPosition + Origin.Shift; cl.Bolt = new Vector4(at.X + MathF.Cos(az) * far, cl.Base + 500, at.Z + MathF.Sin(az) * far, isBolt ? 1 : 0.8f); } if (isBolt) MakeBolt(d); };
	}

	GpuParticles3D Precip(int max, QuadMesh q, Color col, float fall, float life)
	{
		q.Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = col, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY, VertexColorUseAsAlbedo = false,
			DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = 0.6f, DistanceFadeMaxDistance = 5f };   // no fat streaks on the lens
		var pm = new ParticleProcessMaterial
		{
			EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(28, 14, 28), Direction = new Vector3(0, -1, 0), Spread = 3,
			InitialVelocityMin = fall * 0.9f, InitialVelocityMax = fall * 1.1f, Gravity = Vector3.Zero,
			TurbulenceEnabled = fall < 3, TurbulenceNoiseStrength = 0.6f, TurbulenceNoiseScale = 2.5f, TurbulenceInfluenceMin = 0.05f, TurbulenceInfluenceMax = 0.12f,
		};
		var p = new GpuParticles3D { Amount = max, Lifetime = life * 2.6f, ProcessMaterial = pm, DrawPass1 = q, Emitting = false, LocalCoords = false, FixedFps = 30,
			VisibilityAabb = new Aabb(new Vector3(-40, -40, -40), new Vector3(80, 80, 80)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, AmountRatio = 0 };
		p.Preprocess = p.Lifetime;   // already falling everywhere when it starts
		AddChild(Speed.Fx(p)); return p;
	}

	/// a branching bolt (the web's strike(): midpoint displacement, a few side branches) d metres from the camera, toward where it looks
	void MakeBolt(float d)
	{
		var cam = GetViewport()?.GetCamera3D(); if (cam == null || main.World?.T == null) return;
		var rnd = new Random(); float R() => (float)rnd.NextDouble();
		var fwd = -cam.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized(); float a = MathF.Atan2(fwd.Z, fwd.X) + (R() - 0.5f) * 1.6f;
		float gx = (cam.GlobalPosition + Origin.Shift).X + MathF.Cos(a) * d, gz = (cam.GlobalPosition + Origin.Shift).Z + MathF.Sin(a) * d, gy = main.World.T.LookH(Math.Clamp(gx, 0, main.World.T.W), Math.Clamp(gz, 0, main.World.T.W));
		float top = Math.Max(main.World.Clouds?.Base ?? 700, gy + 120);
		List<Vector3> Mk(Vector3 p, Vector3 q, int depth, float disp)
		{
			var Q = new List<Vector3> { p, q };
			for (int l = 0; l < depth; l++)
			{
				var n = new List<Vector3> { Q[0] };
				for (int i = 0; i + 1 < Q.Count; i++) { var u = Q[i]; var v = Q[i + 1]; float L = u.DistanceTo(v); n.Add((u + v) / 2 + new Vector3((R() - 0.5f) * L * disp, (R() - 0.5f) * L * disp * 0.35f, (R() - 0.5f) * L * disp)); n.Add(v); }
				Q = n;
			}
			return Q;
		}
		var main0 = Mk(new Vector3(gx + (R() - 0.5f) * 90, top, gz + (R() - 0.5f) * 90), new Vector3(gx, gy, gz), 7, 0.5f);
		var lines = new List<(List<Vector3> p, float w)> { (main0, 2.2f) };
		for (int k = 3 + rnd.Next(5); k > 0; k--)
		{
			var s0 = main0[(int)(main0.Count * (0.05f + R() * 0.6f))]; float h = s0.Y - gy, an = R() * 6.283f, len = h * (0.2f + R() * 0.35f);
			lines.Add((Mk(s0, s0 + new Vector3(MathF.Cos(an) * len * 0.7f, -len * (0.6f + R() * 0.4f), MathF.Sin(an) * len * 0.7f), 5, 0.6f), 1.1f));
		}
		// ribbons facing the camera
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
		foreach (var (p, w) in lines)
			for (int i = 0; i + 1 < p.Count; i++)
			{
				var u = p[i]; var v = p[i + 1]; var side = (v - u).Cross((cam.GlobalPosition + Origin.Shift) - u).Normalized() * w * Math.Max(1, d / 400);
				st.AddVertex(u - side); st.AddVertex(u + side); st.AddVertex(v + side); st.AddVertex(u - side); st.AddVertex(v + side); st.AddVertex(v - side);
			}
		var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, boltMat); bolt.Mesh = mesh; bolt.Visible = true; boltT = 0.45f;
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Weather");
		if (W == null || main.World?.T == null) return;
		var cam = GetViewport().GetCamera3D(); if (cam == null) return; { var eye = cam.GlobalPosition + Origin.Shift; var see = main.Cam.Target; W.Look(eye.DistanceTo(see) < 1500 ? see : eye, (float)delta); }
		var e = W.Eff();
		// precipitation: a box round the eye (ahead of it a little), as much as falls; none high above the clouds
		// the web's drawPrecip: the box between the eye and what it looks at, as big as the view, drops and flakes scaled with it
		var tgt = main.Cam.Target; float B = Math.Clamp((cam.GlobalPosition + Origin.Shift).DistanceTo(tgt) * 0.7f, 25f, 300f), sc = B / 28f;
		var cp = (cam.GlobalPosition + Origin.Shift).Lerp(tgt, 0.6f); float hAbove = (cam.GlobalPosition + Origin.Shift).Y - main.World.T.LookSurface((cam.GlobalPosition + Origin.Shift).X, (cam.GlobalPosition + Origin.Shift).Z);
		float near = 1 - Mathf.SmoothStep(120, 600, hAbove);
		RainShown = Math.Clamp(e.rain, 0, 1.3f) * near; SnowShown = Math.Clamp(e.snow, 0, 1) * near;
		foreach (var (p, amt) in new[] { (rain, RainShown / 1.3f), (snow, SnowShown) })
		{
			p.GlobalPosition = cp + new Vector3(0, B * 0.25f, 0) - Origin.Shift; ((ParticleProcessMaterial)p.ProcessMaterial).EmissionBoxExtents = new Vector3(B, B * 0.5f, B);
			var qm = (QuadMesh)p.DrawPass1; qm.Size = p == rain ? new Vector2(0.025f, 0.75f) * MathF.Sqrt(sc) : new Vector2(0.12f, 0.12f) * sc;
			p.SpeedScale = sc; p.AmountRatio = Math.Clamp(amt, 0, 1); p.Emitting = amt > 0.01f;
			var pm = (ParticleProcessMaterial)p.ProcessMaterial; var wv = main.World.Clouds?.Wind ?? Vector2.Zero;
			var dir = new Vector3(wv.X * e.wind * 0.12f, -1, wv.Y * e.wind * 0.12f).Normalized(); pm.Direction = dir;
		}
		// sky, clouds, fog: overcast and storm darken, mist and rain close the view in
		var sky = main.Sky; sky.Overcast = e.overcast; sky.Storm = e.storm; sky.Rainbow = W.Rainbow;
		if (main.World.Clouds is { } cl) { cl.Coverage = Math.Clamp(e.cover, 0.05f, 1f); cl.Storm = e.storm; cl.Sky = W.Moving ? W : null; }
		var env = sky.Env?.Environment;
		if (env != null)
		{
			float thick = Math.Clamp(Math.Max(e.mist * (1 - 0.5f * Math.Min(1, main.World.Mist?.Strength ?? 0)), e.rain * 0.55f + e.snow * 0.6f), 0, 1.4f);
			env.FogDepthBegin = Mathf.Lerp(600f, 8f, Math.Min(1, thick)); env.FogDepthEnd = Mathf.Lerp(6000f, 170f, Math.Min(1, thick * 0.9f)); env.FogDepthCurve = Mathf.Lerp(1.4f, 0.7f, Math.Min(1, thick));
			env.AdjustmentBrightness = 1f + W.Flash * 0.5f;
			env.AdjustmentEnabled = true;
		}
		// the seasons and the weather for every shader (project.godot shader_globals): ground, trees, buildings
		var sw = W.SeasonW; SeasonSent = new Vector4(sw[0], sw[1], sw[2], sw[3]); WeatherSent = new Vector4(e.rain, e.snow, W.Wet, W.SnowCover);
		RenderingServer.GlobalShaderParameterSet("season", SeasonSent); RenderingServer.GlobalShaderParameterSet("weather", WeatherSent); RenderingServer.GlobalShaderParameterSet("weather2", new Vector4(W.Ice, e.mist, W.Flash, W.Rainbow));
		// wind on the waves (the FFT spectrum follows within a few percent)
		main.World.Water?.SetWind(1 + 11 * e.wind);
		if (main.World.Coast is { On: true } co) co.Swell = Coast.Amp(main.World.P.oceanSwell, e.wind, e.storm);   // the swell grows with wind and storms
		// the bolt fades
		if (bolt.Visible) { boltT -= (float)delta; var c = boltMat.AlbedoColor; c.A = Math.Clamp(boltT / 0.25f, 0, 1) * (0.6f + 0.4f * MathF.Abs(MathF.Sin(boltT * 60))); boltMat.AlbedoColor = c; if (boltT <= 0) bolt.Visible = false; }
	}
}
