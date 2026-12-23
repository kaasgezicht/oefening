// What grows on the sea floor (render/UnderView.cs, SeaPlants): vertex colour as on the screen, alpha = how far it sways, UV.x = its own glow.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
uniform float dark = 0.0;   // 0 in the light .. 1 in the deep: the glow shows
varying flat float hs;
vec3 srgb(vec3 c) { return c * c * (c * 0.31 + 0.69); }
void vertex() {
	vec3 io = MODEL_MATRIX[3].xyz; hs = INSTANCE_CUSTOM.x; float far = distance(io, CAMERA_POSITION_WORLD);
	float len = length(MODEL_MATRIX[1].xyz), w = COLOR.a * COLOR.a * 0.55 + COLOR.a * 0.12, t = TIME * 0.7 + INSTANCE_CUSTOM.z * 6.3;
	VERTEX.xz += vec2(sin(t + VERTEX.y * 3.0) + 0.4 * sin(t * 1.9 + VERTEX.y * 7.0), cos(t * 0.8 + VERTEX.y * 2.4)) * w * sqrt(len) * 0.6 / max(length(MODEL_MATRIX[0].xyz), 0.2);
	VERTEX *= 1.0 - smoothstep(66.0, 79.0, far);   // grows in at the edge instead of popping up
}
void fragment() {
	vec3 c = srgb(COLOR.rgb) * (0.75 + 0.5 * hs); if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = c; BACKLIGHT = c * step(0.02, COLOR.a) * 0.4; ROUGHNESS = 1.0;
	EMISSION = c * UV.x * dark * (1.3 + 0.5 * sin(TIME * 0.9 + hs * 40.0));
}
