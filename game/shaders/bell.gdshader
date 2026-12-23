// The glass bells in the sea museum's garden (render/MuseumView.cs): nearly nothing where you look straight through, bright at the edge, one soft streak.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, specular_schlick_ggx, shadows_disabled;
void fragment() {
	float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.6), s = smoothstep(0.05, 0.0, abs(NORMAL.x + 0.45)) * smoothstep(0.12, 0.3, UV.y) * smoothstep(0.92, 0.7, UV.y), foot = smoothstep(0.05, 0.02, UV.y);
	ALBEDO = mix(vec3(0.80, 0.93, 0.96), vec3(0.72, 0.55, 0.26), foot); ROUGHNESS = 0.08; SPECULAR = 0.6; ALPHA = clamp(0.07 + 0.5 * f + 0.38 * s, 0.0, 0.75) * (1.0 - foot) + foot;
}
