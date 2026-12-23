// A find on the sea floor twinkles now and then (render/DiveView.cs): a small soft star turned to the eye.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
varying flat float ph; varying float a;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; ph = fract(o.x * 0.137 + o.z * 0.071); float d = -(VIEW_MATRIX * vec4(o, 1.0)).z, t = fract(TIME * 0.42 + ph);
	a = pow(max(sin(min(t * 2.2, 1.0) * PI), 0.0), 2.0) * (1.0 - smoothstep(34.0, 62.0, d)); float s = (0.6 + 0.022 * d) * (0.5 + 0.8 * a);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(o, 1.0) + vec4(VERTEX.xy * s * 2.0, 0.6, 0.0));
}
void fragment() { vec2 p = abs(UV * 2.0 - 1.0); float r = length(p), star = max(0.0, 1.0 - r) * (0.10 / (0.05 + p.x * p.y * 22.0)); ALBEDO = vec3(1.0, 0.93, 0.70); ALPHA = clamp(star, 0.0, 1.0) * a; }
