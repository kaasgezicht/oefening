// The end of the view under water (render/UnderView.cs): the haze colour all round, lighter overhead and darker below, so the open water has depth.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled, shadows_disabled;
uniform vec3 haze : source_color = vec3(0.1, 0.4, 0.5);
varying vec3 dir;
void vertex() { dir = VERTEX; }
void fragment() { float y = normalize(dir).y; ALBEDO = haze * (1.0 + 0.9 * smoothstep(0.12, 1.0, y) - 0.45 * smoothstep(-0.12, -1.0, y)); }
