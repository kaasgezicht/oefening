// The lantern fish (render/MonsterView.Friends.cs): a round body with a big lower jaw that opens as it wakes. UV2.x: 0 skin, 1 jaw, 2 teeth on the jaw, 3 eye, 4 fin,
// 5 stalk, 6 teeth above; UV: along and round the part.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx, shadows_disabled;
uniform float open = 0.0; uniform float clock = 0.0; uniform float swim = 0.0; uniform vec2 sway = vec2(0.0);
varying vec3 lp; varying vec3 ln; varying flat float part;
vec3 srgb(vec3 c) { return c * c * (c * 0.31 + 0.69); }
void vertex() {
	lp = VERTEX; ln = NORMAL; part = UV2.x;
	if (part > 0.5 && part < 2.5) { vec2 h = vec2(-0.1, -0.15), p = VERTEX.xy - h; float a = -0.10 - 0.62 * open, c = cos(a), s = sin(a); VERTEX.xy = h + vec2(p.x * c - p.y * s, p.x * s + p.y * c); NORMAL.xy = vec2(NORMAL.x * c - NORMAL.y * s, NORMAL.x * s + NORMAL.y * c); }
	if (part > 3.5 && part < 4.5) VERTEX.z += sin(clock * (2.0 + swim * 4.0) + VERTEX.x * 1.2) * UV.x * UV.x * 0.22;
	if (part > 4.5 && part < 5.5) VERTEX.yz += sway * UV.x * UV.x;
	VERTEX.z += sin(clock * (1.5 + swim * 4.0) + VERTEX.x) * 0.16 * smoothstep(-0.6, -2.8, VERTEX.x);
}
void fragment() {
	vec3 back = vec3(0.36, 0.20, 0.30), belly = vec3(0.72, 0.42, 0.40), c; float rough = 0.5, glow = 0.0; if (!FRONT_FACING) NORMAL = -NORMAL;
	if (part < 0.5) {
		c = mix(belly, back, smoothstep(-0.7, 0.3, ln.y)); float m = smoothstep(0.02, 0.10, lp.x - 0.35 - lp.y * 0.3) * smoothstep(-0.06, -0.14, lp.y); c = mix(c, vec3(0.13, 0.05, 0.08), m);
		float dots = smoothstep(0.32, 0.22, length(fract(lp.xy * vec2(1.6, 1.8)) - 0.5)) * step(lp.x, 0.4); c = mix(c, c * 0.78, dots); glow = 0.35 * dots * smoothstep(0.1, 0.0, abs(lp.y + 0.28)) * smoothstep(0.4, 0.0, lp.x);
	} else if (part < 1.5) c = mix(FRONT_FACING ? belly : vec3(0.42, 0.14, 0.18), back, 0.35 * smoothstep(0.7, 1.0, UV.y) );
	else if (part < 2.5 || part > 5.5) { c = vec3(1.0, 0.96, 0.84); rough = 0.25; }
	else if (part < 3.5) { vec3 d = normalize(ln), look = normalize(vec3(0.75, 0.05, sign(lp.z) * 0.75)); float a = dot(d, look), half_shut = mix(0.05, 0.75, open); c = mix(vec3(0.99, 0.95, 0.80), vec3(0.05, 0.05, 0.07), smoothstep(0.78, 0.81, a)); c = mix(c, vec3(1.0), smoothstep(0.955, 0.97, dot(d, normalize(look + vec3(0.0, 0.36, 0.1))))); if (d.y > half_shut) c = back * 1.15; rough = 0.15; glow = 0.12; }
	else if (part < 4.5) { c = mix(back * 1.15, vec3(0.86, 0.50, 0.42), UV.x); c *= 0.86 + 0.14 * sin(UV.y * 40.0); BACKLIGHT = srgb(c) * 0.4; }
	else c = mix(back, vec3(0.80, 0.55, 0.38), UV.x);
	vec3 l = srgb(c); float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5); ALBEDO = l; ROUGHNESS = rough; SPECULAR = 0.35; EMISSION = l * (0.05 + 0.25 * rim + glow);
}
