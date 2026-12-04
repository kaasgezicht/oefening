using Godot;

namespace Trein;

// Sun, sky, ambient light, fog and the colour grading. TimeOfDay (hours) moves the sun; seasons and weather come later.
public partial class Sky3D : Node3D
{
	public DirectionalLight3D Sun;
	public WorldEnvironment Env;
	public ProceduralSkyMaterial SkyMat;
	public float TimeOfDay = 15.5f;
	public float Latitude = 52f;

	public override void _Ready()
	{
		Sun = new DirectionalLight3D
		{
			ShadowEnabled = true, LightEnergy = 1.35f, LightColor = new Color(1.0f, 0.95f, 0.86f),
			DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 260f,
			DirectionalShadowSplit1 = 0.22f, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 1.5f, LightAngularDistance = 1.2f,
		};
		AddChild(Sun);
		SkyMat = new ProceduralSkyMaterial
		{
			SkyTopColor = new Color(0.30f, 0.52f, 0.88f), SkyHorizonColor = new Color(0.70f, 0.82f, 0.95f), SkyCurve = 0.12f,
			GroundBottomColor = new Color(0.30f, 0.36f, 0.30f), GroundHorizonColor = new Color(0.70f, 0.82f, 0.95f),
			SunAngleMax = 20f, SunCurve = 0.1f,
		};
		var env = new Environment
		{
			BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = SkyMat, RadianceSize = Sky.RadianceSizeEnum.Size64 },
			AmbientLightSource = Environment.AmbientSource.Sky, AmbientLightEnergy = 0.9f, AmbientLightSkyContribution = 1f,
			ReflectedLightSource = Environment.ReflectionSource.Sky,
			TonemapMode = Environment.ToneMapper.Agx, TonemapExposure = 1.05f, TonemapWhite = 6f,
			FogEnabled = true, FogMode = Environment.FogModeEnum.Depth, FogLightColor = new Color(0.72f, 0.82f, 0.94f),
			FogDepthBegin = 600f, FogDepthEnd = 6000f, FogDepthCurve = 1.4f, FogDensity = 1f, FogSkyAffect = 0.0f,
			GlowEnabled = true, GlowIntensity = 0.25f, GlowBloom = 0.02f, GlowHdrThreshold = 1.2f,
			AdjustmentEnabled = true, AdjustmentSaturation = 1.12f, AdjustmentContrast = 1.04f,
		};
		Env = new WorldEnvironment { Environment = env };
		AddChild(Env);
		Apply();
	}

	public void Apply()
	{
		// a simple sun path: east at 6, highest at 13 (52° north in summer: about 58°), west at 20
		float h = (TimeOfDay - 13f) / 7f * Mathf.Pi * 0.5f;
		float elev = Mathf.Cos(h) * Mathf.DegToRad(58f), az = Mathf.Pi + h * 1.2f;
		var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(elev), Mathf.Sin(elev), Mathf.Cos(az) * Mathf.Cos(elev));
		Sun.LookAtFromPosition(Vector3.Zero, -dir, Mathf.Abs(dir.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
		float day = Mathf.Clamp(dir.Y * 4f + 0.2f, 0, 1);
		Sun.LightEnergy = 1.35f * day;
		Sun.LightColor = new Color(1f, 0.80f + 0.15f * day, 0.62f + 0.24f * day);
	}
}
