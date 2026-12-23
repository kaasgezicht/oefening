// The warm light of the lantern fish (render/MonsterView.Friends.cs): a soft round glow turned to the eye that shows further than anything else down there.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float power = 1.0; varying float far;
void vertex() { vec4 c = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0); far = -c.z; float s = length(MODEL_MATRIX[0].xyz) * (1.0 + 0.012 * far), near = min(1.0, 38.0 / max(length(c.xyz), 1.0)); c.xyz *= near; s *= near;   // (drawn no further than the eye can see down there: it shines through the haze)
	POSITION = PROJECTION_MATRIX * (c + vec4(VERTEX.xy * s, 0.3, 0.0)); }
void fragment() { float r = length(UV * 2.0 - 1.0), h = pow(max(0.0, 1.0 - r), 2.6), k = smoothstep(0.13, 0.08, r); ALBEDO = mix(vec3(1.0, 0.58, 0.22), vec3(1.0, 0.93, 0.70), k); ALPHA = clamp(h * 0.55 + k, 0.0, 1.0) * power * exp(-far / 95.0); }
