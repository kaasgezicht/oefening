// The old net round a whale (render/DiveView.Contracts.cs): it bends with the body, as in whale.gdshader. COLOR: the rope's colour.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, shadows_disabled;
uniform float clock = 0.0;
void vertex() { float b = smoothstep(3.0, -8.5, VERTEX.x); VERTEX.y += sin(clock * 2.0 + VERTEX.x * 0.30) * (0.06 + 1.15 * b * b); }
void fragment() { if (!FRONT_FACING) NORMAL = -NORMAL; ALBEDO = COLOR.rgb; ROUGHNESS = 0.9; SPECULAR = 0.1; EMISSION = COLOR.rgb * 0.16; }
