// The cloud of ink a squid leaves (render/MonsterView.cs): soft dark puffs turned to the eye.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 inner = vec3(0.018, 0.013, 0.045); uniform vec3 outer = vec3(0.050, 0.036, 0.105); varying flat float k;
void vertex() { k = INSTANCE_CUSTOM.x; float s = length(MODEL_MATRIX[0].xyz); POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0) + vec4(VERTEX.xy * s, 0.0, 0.0)); VERTEX = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz; }
void fragment() { float r = length(UV * 2.0 - 1.0); ALBEDO = mix(outer, inner, smoothstep(0.7, 0.0, r)); ALPHA = pow(smoothstep(1.0, 0.0, r), 1.4) * k; }
