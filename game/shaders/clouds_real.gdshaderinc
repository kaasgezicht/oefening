// Realistic clouds (plan step 13I): the shape comes from 3D noise, the flat weather map only says how much cloud and of which kind. So the outline is another
// one at every height: a flat foot, billows that narrow upward, tops that lean with the wind, torn edges that come and go. The same sums in C#:
// render/CloudShape.cs (shadows on the ground, the self-test "clouds"). Kinds: small cumulus, towers, a thunderhead with an anvil (storm), a low grey deck (deck).
uniform sampler3D shape_tex : filter_linear, repeat_enable;   // r: big billows with holes, g: billows of three sizes
uniform sampler2D kind_tex : filter_linear, repeat_enable;
uniform float storm = 0.0;
uniform float deck = 0.0;
uniform vec2 lean = vec2(0.4, 0.1);     // how far the tops hang over (m per m)
uniform float evo = 0.0;                // the clouds boil: metres the noise has risen
uniform sampler2D sky_map : filter_linear, repeat_disable;   // weather that travels: cover, storm, rain, snow per place (Weather.Map), coarse
uniform vec3 sky_at = vec3(0.0);        // its corner and size (m); size 0: the same weather everywhere
uniform float falls = 0.0;              // rain or snow anywhere on it
uniform vec4 bolt = vec4(0.0);          // lightning inside: place and strength

// x: how deep inside a cloud's area (above 0), y: how tall it grows (m), z: anvil, w: deck
vec4 place(vec3 p) {
	vec2 q = p.xz - lean * (p.y - base) + offs;
	float w = texture(weather_tex, q / tile).r, k = texture(kind_tex, q / (tile * 1.7)).r;
	float cov = coverage, st = storm, dk = deck; if (sky_at.z > 0.0) { vec4 m = texture(sky_map, (p.xz - sky_at.xy) / sky_at.z); st = smoothstep(0.0, 1.0, m.g); dk = smoothstep(0.72, 0.95, m.r + (w - 0.5) * 0.3) * (1.0 - st); cov = m.r - 0.24 * st; }
	float tower = smoothstep(0.55, 0.95, k) * (1.0 - dk), an = st * mix(smoothstep(0.45, 0.75, k), 1.0, step(1.0, sky_at.z));
	return vec4((w - 1.0 + cov) / 0.55 + 0.72, mix(mix(mix(560.0, 1450.0, tower), 2450.0, an), 460.0, dk), an, dk);
}
// above 0: in the cloud; just below: close to it (the march then takes small steps)
float inside_by(vec3 p, vec4 c, float fine) {
	vec3 q = p + vec3(offs.x, -evo, offs.y); float n = -1.0, y = p.y - base;
	if (c.z > 0.02 && y > 150.0) { vec2 a = texture(shape_tex, q / vec3(3300.0, 2300.0, 3300.0)).rg; n = a.r * 0.42 + a.g * 0.30 + texture(shape_tex, q / vec3(1130.0, 870.0, 1130.0)).g * 0.28; y += (0.5 - n) * 1100.0 * c.z * smoothstep(150.0, 700.0, y); }   // a thunderhead boils: its whole shape is heaps
	float h = y / c.y; if (h <= 0.0 || h >= 1.0) return -1.0;
	float spread = c.z * smoothstep(0.66, 0.84, h), waist = c.z * 0.7 * smoothstep(0.1, 0.5, h) * smoothstep(0.80, 0.62, h);   // a thunderhead: narrow in the middle, smooth and wide on top
	float f = clamp(c.x - waist - (h * 0.45 + h * h * 0.5) * (1.0 - c.w) + spread * 1.9, 0.0, 1.0) * smoothstep(0.0, 70.0, y) * smoothstep(1.0, 0.82, h);
	if (f <= 0.02) return y < 90.0 || c.z > 0.3 && h > 0.5 ? -0.1 : -1.0;
	if (n < 0.0) { vec2 a = texture(shape_tex, q / vec3(3300.0, 2300.0, 3300.0)).rg; n = a.r * 0.42 + a.g * 0.30 + texture(shape_tex, q / vec3(1130.0, 870.0, 1130.0)).g * 0.28; }
	float s = f - (1.0 - n) * mix(1.3, 0.62, max(c.w, spread * 0.75)); if (s <= -0.02) return s - 0.1;
	if (fine > 0.01) { float e = texture(shape_tex, (q - vec3(0.0, evo, 0.0)) / vec3(310.0, 290.0, 310.0)).g; e = mix(e, 1.0 - e, clamp(h * 5.0, 0.0, 1.0)); s -= mix(0.5, e, fine) * 0.2 * (1.0 - s); }
	else s -= 0.1 * (1.0 - s);
	return s;
}
float thickness(float s) { s = clamp(s * 3.0, 0.0, 1.0); return s * s * (3.0 - 2.0 * s) * density; }   // (thin at the skin: soft edges)
float real_dens(vec3 p, vec4 c, float fine) { return thickness(inside_by(p, c, fine)); }
// curtains of rain and snow under the clouds, seen from afar: how much falls at a place (0..1.3)
float falling(vec2 xz) { vec2 m = texture(sky_map, (xz - sky_at.xy) / sky_at.z).ba; return (m.x * 1.3 + m.y * 0.9) * (0.55 + 0.9 * texture(weather_tex, (xz + offs) / 5200.0).r); }
