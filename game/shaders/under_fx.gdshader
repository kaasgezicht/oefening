// Under water (render/UnderView.cs): twelve soft sun beams, or specks and bubbles, in a box that goes along with the eye; each stays at its own
// place in the world and comes in on the other side of the box when it leaves.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
global uniform vec3 world_origin;
uniform bool beams = false; uniform float strength = 1.0; uniform float level = 40.0; uniform float len = 42.0; uniform vec2 lean = vec2(0.0);
varying flat vec4 d; varying float fade;
void vertex() {
	d = INSTANCE_CUSTOM; vec3 cam = CAMERA_POSITION_WORLD + world_origin;
	if (beams) {
		const float BOX = 64.0; vec2 p = mod(d.xy * BOX - cam.xz, BOX) - BOX * 0.5; float r = length(p); fade = smoothstep(5.0, 14.0, r) * (1.0 - smoothstep(22.0, 31.0, r));
		float v = 0.5 - VERTEX.y; vec2 side = normalize(vec2(-p.y, p.x) + 1e-4);   // turned to the eye
		vec3 w = vec3(p.x, level - cam.y, p.y) + vec3(lean.x, -1.0, lean.y) * v * len; w.xz += side * VERTEX.x * (2.2 + 4.0 * d.z) * (0.7 + 0.9 * v);
		POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w + CAMERA_POSITION_WORLD, 1.0));
	} else {
		const vec3 BOX = vec3(26.0, 18.0, 26.0); float up = d.w > 0.5 ? 0.9 + d.x * 0.6 : -0.05; vec3 q = d.xyz * BOX; if (d.w > 0.5) q.xz = floor(d.xy * 3.0) * BOX.xz / 3.0 + (d.zy - 0.5) * 0.7;   // bubbles rise in a few strings
		q.y += TIME * up; q.xz += 0.25 * vec2(sin(TIME * 0.6 + d.y * 40.0), cos(TIME * 0.5 + d.x * 40.0)); vec3 p = mod(q - cam, BOX) - BOX * 0.5; vec3 f = abs(p) / (BOX * 0.5);
		fade = (1.0 - smoothstep(0.75, 1.0, max(f.x, max(f.y, f.z)))) * smoothstep(0.8, 2.2, length(p)) * step(p.y + cam.y, level - 0.4);
		float s = d.w > 0.5 ? 0.05 + 0.07 * d.z : 0.018 + 0.03 * d.z * d.z; POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(p + CAMERA_POSITION_WORLD, 1.0) + vec4(VERTEX.xy * s * 2.0, 0.0, 0.0));
	}
}
void fragment() {
	if (beams) {
		float u = 1.0 - pow(abs(UV.x * 2.0 - 1.0), 2.0), a = u * u * (1.0 - UV.y) * smoothstep(0.03, 0.3, UV.y);
		ALBEDO = vec3(0.32, 0.72, 0.70); ALPHA = a * fade * strength * 0.42 * (0.65 + 0.35 * sin(TIME * 0.35 + d.z * 40.0));
	} else {
		float r = length(UV * 2.0 - 1.0), a = d.w > 0.5 ? smoothstep(1.0, 0.86, r) * (0.18 + 0.7 * smoothstep(0.55, 0.9, r)) + 0.7 * (1.0 - smoothstep(0.1, 0.28, length(UV - vec2(0.36, 0.34)))) : 1.0 - smoothstep(0.1, 1.0, r);
		ALBEDO = vec3(0.62, 0.86, 0.90); ALPHA = a * fade * strength * (d.w > 0.5 ? 0.6 : 0.4);
	}
}
