using Godot;
using System;

namespace Trein;

// Sun, moon, sky, ambient light, fog and the colour grading — the web version's sunState() and R.atmos() (js/render.js): the sun
// rises and sets by the season, golden light near the horizon, a silvery moon by its phase at night (the one shadowed light is the
// sun by day and the moon by night), the sky gradient, haze and fog colours from the same table. Seasons/weather feed Season and
// Overcast/Storm (the weather system sets them).
public partial class Sky3D : Node3D
{
	float cirrus;
	/// high thin cloud, behind everything else (only with the realistic clouds)
	public void SetCirrus(Clouds c)
	{
		float was = cirrus; cirrus = c?.Cirrus ?? 0; if (cirrus <= 0 && was <= 0) return; SkyMat.SetShaderParameter("cirrus", cirrus); if (cirrus <= 0) return; SkyMat.SetShaderParameter("cirrus_tex", c.WeatherTex); SkyMat.SetShaderParameter("cirrus_off", c.Drift / 90000f);
	}
	public DirectionalLight3D Sun;
	public WorldEnvironment Env;
	public ShaderMaterial SkyMat;
	public float TimeOfDay = 15.5f;          // hours
	public float Days = 0;                   // whole days played (the moon's phase)
	public float[] Season = { 0, 1, 0, 0 };  // spring, summer, autumn, winter weights
	public float SunElevMax = 52f, SunRotate = 30f;
	public float Overcast = 0, Storm = 0, Rainbow = 0;
	public Color Zenith, Horizon, FogColour;   // as on screen (sRGB): the water reflects them
	public float DayF = 1, Night = 0;
	float lastKey = -1;

	public override void _Ready()
	{
		Sun = new DirectionalLight3D
		{
			ShadowEnabled = true, LightEnergy = 1.35f, LightColor = new Color(1.0f, 0.95f, 0.86f),
			DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 260f,
			DirectionalShadowSplit1 = 0.22f, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 1.5f, LightAngularDistance = 1.2f,
		};
		AddChild(Sun);
		SkyMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
		var env = new Godot.Environment
		{
			// the sky is only re-rendered (and its light re-gathered) when Apply() changes it: about once a game minute
			BackgroundMode = Godot.Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = SkyMat, RadianceSize = Sky.RadianceSizeEnum.Size64, ProcessMode = Sky.ProcessModeEnum.Incremental },
			AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 1.0f, AmbientLightSkyContribution = 1f,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
			TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.05f, TonemapWhite = 6f,
			FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth,
			FogDepthBegin = 600f, FogDepthEnd = 6000f, FogDepthCurve = 1.4f, FogDensity = 1f, FogSkyAffect = 0.0f,
			GlowEnabled = true, GlowIntensity = 0.25f, GlowBloom = 0.02f, GlowHdrThreshold = 1.2f,
			AdjustmentEnabled = true, AdjustmentSaturation = 1.12f, AdjustmentContrast = 1.04f,
		};
		Env = new WorldEnvironment { Environment = env };
		AddChild(Env);
		Apply();
	}

	public float KeyEnergy;   // the sun's or moon's light above water (UnderView dims it)
	public bool Ultra { get; private set; }
	/// ultra lighting (Forward+ only): light bouncing off the ground and walls (SDFGI + screen-space indirect light), shadows in
	/// corners and under eaves (SSAO), sun shafts and mist (volumetric fog lit by the sun with forward scattering), reflections
	/// (SSR on glossy surfaces; the water has its own), soft shadows whose edges widen with distance (PCSS), four shadow cascades,
	/// a sharper sky light, a richer glow. Everything is switched back off for the other qualities.
	/// the lighting parts (SettingsData: Lighting and below); the screen-space ones only with Forward+ (fplus). The old "best
	/// lighting" switched everything on at once, with SDFGI at 0.4 m cells in 6 cascades, SSIL, an 8192 shadow atlas and the
	/// SoftUltra filter: very heavy for little gain over an open landscape seen from above (19 Dec 2026, the user's report)
	public void SetLighting(bool fplus, SettingsData D)
	{
		var e = Env.Environment; bool rich = fplus && D.BestLight; Ultra = fplus && D.Lighting >= 3;
		e.SsaoEnabled = fplus && D.Ssao; e.SsaoRadius = 1.4f; e.SsaoIntensity = 2.2f; e.SsaoPower = 1.6f; e.SsaoDetail = 0.5f; e.SsaoHorizon = 0.06f; e.SsaoLightAffect = 0.12f;
		e.SsilEnabled = fplus && D.Ssil; e.SsilRadius = 5f; e.SsilIntensity = 1.2f; e.SsilSharpness = 0.98f;
		// SDFGI sized for a landscape: coarse cells, few cascades (the old 0.4 m × 6 cost the most and added little)
		e.SdfgiEnabled = fplus && D.Sdfgi; e.SdfgiCascades = 4; e.SdfgiMinCellSize = 1.6f; e.SdfgiUseOcclusion = false; e.SdfgiBounceFeedback = 0.4f; e.SdfgiEnergy = 1.0f;
		e.SdfgiReadSkyLight = true;
		e.VolumetricFogEnabled = fplus && D.VolFog; e.VolumetricFogDensity = 0.0007f; e.VolumetricFogAlbedo = new Color(1f, 0.97f, 0.9f); e.VolumetricFogAnisotropy = 0.7f;
		e.VolumetricFogLength = 320f; e.VolumetricFogDetailSpread = 2.2f; e.VolumetricFogGIInject = 0.3f; e.VolumetricFogSkyAffect = 0.05f; e.VolumetricFogAmbientInject = 0.08f;
		e.SsrEnabled = fplus && D.Ssr; e.SsrMaxSteps = 40; e.SsrFadeIn = 0.15f; e.SsrFadeOut = 2f; e.SsrDepthTolerance = 0.3f;
		e.GlowIntensity = rich ? 0.38f : 0.25f; e.GlowBloom = rich ? 0.05f : 0.02f; e.GlowHdrThreshold = rich ? 1.0f : 1.2f;
		e.Sky.RadianceSize = rich ? Sky.RadianceSizeEnum.Size256 : Sky.RadianceSizeEnum.Size64;
		// shadows: splits (sharp near the camera), atlas size and the soft filter by level
		int q = Math.Clamp(D.ShadowQuality, 0, 3);
		Sun.DirectionalShadowMode = q >= 2 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
		Sun.DirectionalShadowSplit1 = q >= 2 ? 0.07f : 0.22f; Sun.DirectionalShadowSplit2 = 0.2f; Sun.DirectionalShadowSplit3 = 0.48f;
		Sun.LightAngularDistance = q >= 2 ? 0.9f : 1.2f; Sun.ShadowBlur = q >= 2 ? 1.0f : 1.5f; Sun.LightVolumetricFogEnergy = 1.4f;
		RenderingServer.DirectionalSoftShadowFilterSetQuality(q switch { 0 => RenderingServer.ShadowQuality.SoftVeryLow, 1 => RenderingServer.ShadowQuality.SoftLow, 2 => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh });
		RenderingServer.DirectionalShadowAtlasSetSize(q switch { 0 => 2048, 1 or 2 => 4096, _ => 8192 }, true);
		Log.Info($"lighting: F+ {fplus}, level {D.Lighting}, shadows {q}, AO {e.SsaoEnabled}, SSIL {e.SsilEnabled}, SDFGI {e.SdfgiEnabled}, fog {e.VolumetricFogEnabled}, SSR {e.SsrEnabled}, FSR2 {D.Fsr2}");
	}

	static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }
	static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
	static Color C(Vector3 v) => new(v.X, v.Y, v.Z);

	/// directions towards the sun and the moon (world space: y up), and u (0..1 day, 1..2 night)
	public (Vector3 sun, Vector3 moon, float u) SunState()
	{
		var S = Season; float t = TimeOfDay;
		float rise = 6.4f * S[0] + 5.2f * S[1] + 6.8f * S[2] + 8.0f * S[3], set = 19.6f * S[0] + 21.4f * S[1] + 18.4f * S[2] + 16.4f * S[3];
		float elMax = SunElevMax * (0.85f * S[0] + 1.08f * S[1] + 0.78f * S[2] + 0.55f * S[3]) * Mathf.Pi / 180f;
		float u;
		if (t >= rise && t <= set) u = (t - rise) / (set - rise);
		else { float nl = 24 - (set - rise), k = t > set ? t - set : t + 24 - set; u = 1 + k / nl; }
		float el = u <= 1 ? elMax * Mathf.Sin(Mathf.Pi * u) : -0.45f * Mathf.Sin(Mathf.Pi * (u - 1));
		float az = (u <= 1 ? u : u - 1) * Mathf.Pi + SunRotate * Mathf.Pi / 180f + (u > 1 ? Mathf.Pi : 0);
		var sun = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
		float mel = u > 1 ? 0.1f + 0.42f * Mathf.Sin(Mathf.Pi * (u - 1)) : -0.3f, maz = az + Mathf.Pi * (u > 1 ? 0 : 1) + 0.6f;
		var moon = new Vector3(Mathf.Cos(maz) * Mathf.Cos(mel), Mathf.Sin(mel), Mathf.Sin(maz) * Mathf.Cos(mel));
		return (sun, moon, u);
	}

	public float MoonPhase => ((Days + TimeOfDay / 24f) / 8f + 0.36f) % 1f;

	/// recomputes everything from the time, season and weather; cheap, but the sky's light is re-gathered when it changes, so
	/// call it when the time has moved on (Update does that about once per game minute)
	public void Apply()
	{
		var (sunD, moonD, _) = SunState();
		float sy = sunD.Y, oc = Math.Clamp(Overcast, 0, 1);
		float day = Smooth(-0.06f, 0.22f, sy), gold = Smooth(-0.08f, 0.04f, sy) * (1 - Smooth(0.08f, 0.4f, sy)), night = 1 - Smooth(-0.14f, 0.02f, sy);
		DayF = day; Night = night;
		WebModels.Sync(sy > -0.05f ? sunD : moonD, Season, night);   // the web shaders: light direction, season, night lights
		float dim = 1 - oc * 0.62f - Storm * 0.15f;
		var sunC = Mix(new Vector3(1.0f, 0.95f, 0.86f), new Vector3(1.0f, 0.62f, 0.36f), gold) * Smooth(-0.04f, 0.1f, sy) * dim;
		float moonUp = Smooth(-0.05f, 0.15f, moonD.Y) * night, ph = MoonPhase, illum = (1 - Mathf.Cos(ph * Mathf.Tau)) / 2;
		var moonC = new Vector3(0.52f, 0.62f, 0.95f) * 0.62f * (0.25f + 0.75f * illum) * moonUp * (1 - oc * 0.7f);
		bool useMoon = sy < 0.02f; var key = useMoon ? moonD : sunD; var keyC = useMoon ? moonC : sunC;
		var zen = Mix(new Vector3(0.34f, 0.58f, 0.92f), new Vector3(0.34f, 0.42f, 0.76f), gold);
		var hor = Mix(new Vector3(0.64f, 0.80f, 0.95f), new Vector3(0.99f, 0.70f, 0.50f), gold);
		zen = Mix(zen, new Vector3(0.60f, 0.64f, 0.70f) * (0.4f + 0.6f * day), oc * 0.9f); hor = Mix(hor, new Vector3(0.76f, 0.79f, 0.82f) * (0.4f + 0.6f * day), oc * 0.85f);
		zen = Mix(zen, new Vector3(0.03f, 0.05f, 0.13f), night); hor = Mix(hor, new Vector3(0.10f, 0.14f, 0.27f), night);
		if (Storm > 0.01f) { zen = Mix(zen, new Vector3(0.25f, 0.27f, 0.32f), Storm * 0.7f); hor = Mix(hor, new Vector3(0.40f, 0.42f, 0.46f), Storm * 0.6f); }
		var fog = Mix(hor, new Vector3(0.80f, 0.86f, 0.92f), 0.35f * (1 - night)) * 0.985f;
		var glow = Mix(hor, new Vector3(1.0f, 0.82f, 0.62f), 0.5f * (gold + 0.25f * day));
		Zenith = C(zen); Horizon = C(hor); FogColour = C(fog);
		// the key light: the sun, or the moon at night
		float e = keyC.Length();
		Sun.LightColor = e > 1e-4f ? C(keyC / Math.Max(keyC.X, Math.Max(keyC.Y, keyC.Z))) : Colors.White;
		Sun.LightEnergy = 1.45f * Math.Max(keyC.X, Math.Max(keyC.Y, keyC.Z));
		KeyEnergy = Sun.LightEnergy; Sun.Visible = Sun.LightEnergy > 0.003f;
		if (key.Y > -0.99f) Sun.LookAtFromPosition(Vector3.Zero, -key, Mathf.Abs(key.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
		// sky
		SkyMat.SetShaderParameter("rainbow", Rainbow); SkyMat.SetShaderParameter("cirrus", cirrus);
		SkyMat.SetShaderParameter("zenith", Zenith); SkyMat.SetShaderParameter("horizon", Horizon); SkyMat.SetShaderParameter("fog", FogColour);
		SkyMat.SetShaderParameter("glow", C(glow)); SkyMat.SetShaderParameter("sun_dir", sunD); SkyMat.SetShaderParameter("sun_up", Smooth(-0.02f, 0.03f, sy));
		SkyMat.SetShaderParameter("moon_dir", moonD); SkyMat.SetShaderParameter("moon_w", moonUp); SkyMat.SetShaderParameter("moon_phase", ph * Mathf.Tau);
		SkyMat.SetShaderParameter("moon_illum", illum); SkyMat.SetShaderParameter("stars", Math.Clamp(night * 1.3f - 0.2f, 0, 1) * (1 - oc));
		SkyMat.SetShaderParameter("overcast", oc);
		var env = Env.Environment;
		env.FogLightColor = FogColour;
		env.AmbientLightEnergy = 0.9f + 0.35f * night;   // night: lift the dark sky's light a little so the land still reads
	}

	/// call every frame: re-applies when the clock moved on by a game minute (or the weather changed)
	public void Update()
	{
		float key = MathF.Round(TimeOfDay * 60f) + Overcast * 1000f + Storm * 7000f + MathF.Round(Rainbow * 20f) * 13f;
		if (key != lastKey) { lastKey = key; Apply(); }
	}
}
