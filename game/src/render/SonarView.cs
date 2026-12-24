using Godot;
using System;

namespace Trein;

// The fishing boat's sonar (world/Fishing.cs SonarDepth): the seabed round the boat as a glowing point cloud in the water, one
// point per 3 m grid cell out to 144 m, coloured by depth (shallow cyan → deep violet), with a bright ring pulsing outward from
// the boat. The points sit on the real seabed and are drawn after the water (which writes depth): each point tests itself
// against the depth of the opaque scene only, so land and the boat hide it but the water does not. One mesh built once; the
// depths come in as a 96² float texture refreshed 4× a second. The same texture feeds the little tilted screen
// (SonarScope.cs).
public partial class SonarView : Node3D
{
	Fishing F; MeshInstance3D mi; ShaderMaterial mat; ImageTexture tex; Image img; int ver = -1; float sea;
	readonly byte[] buf = new byte[Fishing.SonarN * Fishing.SonarN * 4];
	public Texture2D Depths => tex;

	const string Shader3D = @"shader_type spatial;
render_mode unshaded, blend_add, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
uniform sampler2D depth_map : filter_nearest;
uniform sampler2D scene_depth : hint_depth_texture, filter_nearest;
uniform float radius = 144.0;
uniform vec2 boat_off;
uniform vec4 shoal;   // x, z from the grid's middle, depth (m), radius
varying float vFish;
varying float vD; varying float vR; varying vec2 vC; varying float vHide;
void vertex() {
	float d = texture(depth_map, UV2).r;
	vFish = 0.0; if (shoal.w > 0.0 && d > 0.4 && mod(floor(UV2.x * 96.0) + floor(UV2.y * 96.0), 2.0) < 0.5) { float q = length(VERTEX.xz - shoal.xy) / shoal.w; if (q < 1.0) { vFish = 1.0; d = clamp(shoal.z + sin(VERTEX.x * 1.3 + TIME) * (1.0 - q) * 2.0, 0.5, d); } }
	vD = d; vR = length(VERTEX.xz - boat_off) / radius; vC = UV;
	vHide = (d < 0.4 || vR > 1.0) ? 1.0 : 0.0;
	vec3 c = vec3(VERTEX.x, -d + 0.3, VERTEX.z);
	vec4 vp = MODELVIEW_MATRIX * vec4(c, 1.0);
	float size = (1.0 + vFish * 0.5) * max(0.2, -vp.z * 0.0032) * (0.8 + 0.4 * (1.0 - clamp(vR, 0.0, 1.0)));
	vp.xy += UV * size;
	VERTEX = vp.xyz;
}
void fragment() {
	float r2 = dot(vC, vC); if (r2 > 1.0 || vHide > 0.5) discard;
	// hidden behind the opaque scene (land, the boat, the seabed in front); the water is not in this depth
	float sd = texture(scene_depth, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, sd, 1.0);
	if (-VERTEX.z > -v.z / v.w + 0.8) discard;
	float k = clamp(vD / 40.0, 0.0, 1.0);
	vec3 col = mix(vec3(0.15, 1.0, 0.85), vec3(0.45, 0.25, 1.0), k);
	col = mix(col, vec3(1.0, 0.45, 0.08) * 1.5, vFish);
	float ph = fract(TIME * 0.4);
	float ring = exp(-pow((vR - ph) * 11.0, 2.0)) * (1.0 - ph * 0.5);
	float trail = smoothstep(ph - 0.35, ph, vR) * step(vR, ph);
	col = mix(col, vec3(1.0, 0.95, 0.55), ring * 0.8) * (0.6 + 0.4 * trail + 1.8 * ring);
	float soft = smoothstep(1.0, 0.15, r2) * (1.0 - smoothstep(0.85, 1.0, vR));
	ALBEDO = col * soft;
}";

	public void Init(Fishing f, float seaLevel)
	{
		F = f; sea = seaLevel; int N = Fishing.SonarN; float st = Fishing.SonarStep;
		var v = new Vector3[N * N * 4]; var uv = new Vector2[v.Length]; var uv2 = new Vector2[v.Length]; var ix = new int[N * N * 6];
		Vector2[] cn = { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) };
		for (int j = 0, q = 0; j < N; j++) for (int i = 0; i < N; i++, q++)
			{
				var c = new Vector3((i - N / 2 + 0.5f) * st, 0, (j - N / 2 + 0.5f) * st); var t = new Vector2((i + 0.5f) / N, (j + 0.5f) / N);
				for (int k = 0; k < 4; k++) { v[q * 4 + k] = c; uv[q * 4 + k] = cn[k]; uv2[q * 4 + k] = t; }
				int b = q * 4; ix[q * 6] = b; ix[q * 6 + 1] = b + 1; ix[q * 6 + 2] = b + 2; ix[q * 6 + 3] = b; ix[q * 6 + 4] = b + 2; ix[q * 6 + 5] = b + 3;
			}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.TexUV] = uv; arr[(int)Mesh.ArrayType.TexUV2] = uv2; arr[(int)Mesh.ArrayType.Index] = ix;
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
		img = Image.CreateEmpty(N, N, false, Image.Format.Rf); tex = ImageTexture.CreateFromImage(img);
		mat = new ShaderMaterial { Shader = new Shader { Code = Shader3D }, RenderPriority = 100 };
		mat.SetShaderParameter("depth_map", tex); mat.SetShaderParameter("radius", Fishing.SonarR);
		float R = Fishing.SonarR;
		mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			CustomAabb = new Aabb(new Vector3(-R, -250, -R), new Vector3(2 * R, 260, 2 * R)), Visible = false };
		AddChild(mi);
	}

	public int Shown => ver;   // the depths the screen draws from
	public bool InWater => mi?.Visible == true;
	public Func<float> Level;   // the sea now (tides)
	public override void _Process(double delta)
	{
		if (F == null) return; bool on = F.SonarShown; mi.Visible = on && Settings.D.SonarWater; if (!on) return;   // (the depths are kept up either way: the little screen draws from them)
		if (F.SonarVer != ver)
		{
			ver = F.SonarVer; Buffer.BlockCopy(F.SonarDepth, 0, buf, 0, buf.Length);
			img.SetData(Fishing.SonarN, Fishing.SonarN, false, Image.Format.Rf, buf); tex.Update(img);
			mi.Position = new Vector3(F.SonarX, Level?.Invoke() ?? sea, F.SonarZ);
		}
		var b = F.Drv; { var q = F.NearestShoal(b.X, b.Z); mat.SetShaderParameter("shoal", q is { } s && s.d < 200 ? new Vector4(s.at.X - F.SonarX, s.at.Z - F.SonarZ, s.at.Y * F.SeaDepth(s.at.X, s.at.Z), 24) : Vector4.Zero); }
		mat.SetShaderParameter("boat_off", new Vector2(b.X - F.SonarX, b.Z - F.SonarZ));
	}

	/// the little tilted screen at the right edge (SonarScope.cs); the caller places it and calls Step
	public SonarScope Scope() => new(F, tex);
}
