using Godot;
using System;
using System.Threading.Tasks;

namespace Trein;

// The submarine's echo picture (Sub.Ping; plan step SUB2): one ping, and the sea floor lights up as points where the ring passes, further than you can
// see, then fades. Wrecks answer in gold, fish in orange. The heights are read on a worker thread once per ping. Beyond the haze the points are drawn
// nearer along the same line of sight, so that they stay inside the short view under water.
public partial class PingView : Node3D
{
	public const int N = 96; public const float St = 3.5f; Sub S; Main main; MeshInstance3D mi; ShaderMaterial under, above; ImageTexture tex; int seen, ready; Task<byte[]> job;
	public bool Shown => mi?.Visible == true;
	const string Code = @"shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled@MODE;
uniform sampler2D ground : filter_nearest; @DEPTH
uniform float t = 0.0; uniform float speed = 80.0; uniform float radius = 160.0; uniform float sees = 60.0;
varying flat vec3 col; varying float glow; varying float dist;
void vertex() {
	vec2 g = texture(ground, UV2).rg; float r = length(VERTEX.xz), age = t - r / speed;
	float ring = exp(-pow(age * 7.0, 2.0)); glow = (age < 0.0 ? ring : 0.55 * exp(-age / 3.2) + ring) * (1.0 - smoothstep(0.88, 1.0, r / radius)) * smoothstep(3.0, 9.0, r);
	bool hide = g.r < -900.0 || glow < 0.012;
	col = mix(vec3(0.10, 1.0, 0.50), vec3(0.36, 0.26, 1.0), clamp(0.5 - g.r / 50.0, 0.0, 1.0));
	if (g.g > 0.5) { col = g.g > 2.5 ? vec3(1.0, 0.45, 0.80) : g.g > 1.5 ? vec3(1.0, 0.42, 0.12) : vec3(1.0, 0.76, 0.22); glow *= 1.7; }
	vec4 vp = MODELVIEW_MATRIX * vec4(VERTEX.x, g.r + 0.25, VERTEX.z, 1.0); float d = length(vp.xyz); dist = d;
	vp.xy += UV * max(0.16, -vp.z * 0.0034) * (g.g > 0.5 ? 1.5 : 1.0);
	float to = min(d * 0.97 - 0.3, sees * (0.72 + 0.2 * min(d / (radius * 1.3), 1.0))); if (d > 1.0) { vp.xyz *= to / d; }
	VERTEX = hide ? vec3(0.0, 0.0, 10.0) : vp.xyz;
}
void fragment() {
	float r2 = dot(UV, UV); if (r2 > 1.0) { discard; } @HIDE
	ALBEDO = col * glow * smoothstep(1.0, 0.1, r2);
}";
	public void Init(Main m, Sub s) { main = m; S = s; }
	void Build()
	{
		var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var uv2 = new System.Collections.Generic.List<Vector2>(); var ix = new System.Collections.Generic.List<int>(); Vector2[] cn = { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) };
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				var c = At(i, j); if (c.Length() > Sub.PingR) continue; int b = v.Count; for (int k = 0; k < 4; k++) { v.Add(new Vector3(c.X, 0, c.Y)); uv.Add(cn[k]); uv2.Add(new Vector2((i + 0.5f) / N, (j + 0.5f) / N)); }
				ix.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
			}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); arr[(int)Mesh.ArrayType.Index] = ix.ToArray();
		var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); tex = ImageTexture.CreateFromImage(Image.CreateEmpty(N, N, false, Image.Format.Rgf));
		// from above the water is in front (it writes depth): test against the solid things only, as the boat's sonar does
		under = new ShaderMaterial { RenderPriority = 100, Shader = new Shader { Code = Code.Replace("@MODE", "").Replace("@DEPTH", "").Replace("@HIDE", "") } };
		above = new ShaderMaterial { RenderPriority = 100, Shader = new Shader { Code = Code.Replace("@MODE", ", depth_test_disabled").Replace("@DEPTH", "uniform sampler2D solid : hint_depth_texture, filter_nearest;").Replace("@HIDE", "float sd = texture(solid, SCREEN_UV).r; vec4 q = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, sd, 1.0); if (dist > length(q.xyz / q.w) + 1.2) { discard; }") } };
		foreach (var m in new[] { under, above }) { m.SetShaderParameter("ground", tex); m.SetShaderParameter("speed", Sub.PingV); m.SetShaderParameter("radius", Sub.PingR); }
		mi = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-400, -400, -400), new Vector3(800, 800, 800)), Visible = false }; AddChild(mi);
	}
	static Vector2 At(int i, int j) => new((i - N / 2 + 0.5f) * St, (j - N / 2 + 0.5f) * St);
	/// height of the ground against the ping, and what answers there (1 wreck, 2 fish)
	public static byte[] Read(Terrain T, Vector3 at, float level, Sub.Echo[] found)
	{
		var f = new float[N * N * 2]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				var p = At(i, j); float x = at.X + p.X, z = at.Z + p.Y; int q = (j * N + i) * 2; if (p.Length() > Sub.PingR || x < 2 || z < 2 || x > T.W - 2 || z > T.W - 2) { f[q] = -999; continue; }
				float h = T.SampleH(x, z); if (h > level - 0.4f) { f[q] = -999; continue; }
				foreach (var e in found) { float d = new Vector2(x - e.At.X, z - e.At.Z).Length() / e.R; if (d >= 1) continue; if (e.Kind == 2 && (i + j) % 2 != 0) continue; f[q + 1] = e.Kind; h = e.Kind == 3 ? h + 1.2f : e.Kind == 1 ? h + 5 * MathF.Sqrt(1 - d * d) : Math.Clamp(e.At.Y + 1.5f * MathF.Sin(x * 1.3f + z), h, level - 0.5f); break; }
				f[q] = h - at.Y;
			}
		var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); return b;
	}
	public override void _Process(double delta)
	{
		if (S == null) return; bool on = S.On && S.PingT < Sub.PingLast; if (!on) { if (mi != null) mi.Visible = false; return; } if (mi == null) Build();
		if (S.Pings != seen) { seen = S.Pings; var (T, at, lv, fo) = (S.T, S.PingAt, S.C.Level, S.Found.ToArray()); mi.Visible = false; job = Task.Run(() => Read(T, at, lv, fo)); ready = 0; }
		if (job?.IsCompleted == true) { if (job.IsCompletedSuccessfully) { tex.Update(Image.CreateFromData(N, N, false, Image.Format.Rgf, job.Result)); ready = seen; } job = null; }
		mi.Visible = ready == seen; if (!mi.Visible) return; bool below = main.World.UnderView?.On == true; var m = below ? under : above; mi.MaterialOverride = m; mi.Position = S.PingAt; m.SetShaderParameter("t", S.PingT); m.SetShaderParameter("sees", below ? main.World.UnderView.Sees : 1e5f);
	}
}
