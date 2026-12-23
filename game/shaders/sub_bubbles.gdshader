// The submarine's bubbles (render/SubFx.cs): round, turned to the eye, bright at the rim. INSTANCE_CUSTOM.x: how clear.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
varying float a;
void vertex() { a = INSTANCE_CUSTOM.x; float s = length(MODEL_MATRIX[0].xyz); POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0) + vec4(VERTEX.xy * s, 0.0, 0.0)); }
void fragment() { float r = length(UV * 2.0 - 1.0); ALBEDO = vec3(0.62, 0.86, 0.90); ALPHA = a * (smoothstep(1.0, 0.86, r) * (0.18 + 0.7 * smoothstep(0.55, 0.9, r)) + 0.7 * (1.0 - smoothstep(0.1, 0.28, length(UV - vec2(0.36, 0.34))))); }
