// The light of a lamp made visible in murky water (render/SubView.cs): a cone along +y from its glass, soft at the edges, gone at its end.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float strength = 0.0;
void fragment() { float e = abs(dot(normalize(NORMAL), normalize(VIEW))); ALBEDO = vec3(1.0, 0.86, 0.58); ALPHA = strength * pow(UV.y * 2.0 > 1.0 ? 1.0 : UV.y * 2.0, 1.6) * e * e; }
