// The sea serpent (render/MonsterView.Big.cs): the mesh is straight along x; here every ring of it goes to its place on the way the head has swum. UV2.x: 0 body, 1 eye, 2 crest and fins, 3 whisker.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, shadows_disabled;
uniform vec3 path[32]; uniform vec3 head = vec3(1.0, 0.0, 0.0); uniform float clock = 0.0; uniform vec3 haze = vec3(0.0); uniform float reach = 90.0; uniform float dark = 1.0;
varying vec3 p; varying vec3 n; varying flat float part; varying vec2 w;
float h2(vec2 q) { q = fract(q * vec2(0.1031, 0.1030)); q += dot(q, q.yx + 33.33); return fract((q.x + q.y) * q.x); }
vec3 at(float s) { float f = clamp(s / 1.25, 0.0, 30.999); int i = int(f); float u = f - float(i); vec3 a = path[max(i - 1, 0)], b = path[i], c = path[i + 1], d = path[min(i + 2, 31)]; if (i == 0) a = b * 2.0 - c; return 0.5 * (2.0 * b + (c - a) * u + (2.0 * a - 5.0 * b + 4.0 * c - d) * u * u + (3.0 * b - a - 3.0 * c + d) * u * u * u); }
void vertex() {
	p = VERTEX; n = NORMAL; part = UV2.x; w = UV; float s = max(-VERTEX.x, 0.0), k = smoothstep(1.0, 8.0, s); vec3 c = at(s), t = normalize(mix(head, at(max(s - 0.4, 0.0)) - at(s + 0.4), smoothstep(0.0, 2.5, s))); if (length(t) < 0.5) t = head;
	vec3 z = normalize(cross(t, vec3(0.0, 1.0, 0.0)) + vec3(1e-5)), y = cross(z, t); float wave = sin(clock * 2.6 - s * 0.42) * 0.75 * k, up = sin(clock * 1.7 - s * 0.30) * 0.5 * k; vec2 q = VERTEX.yz;
	if (part > 1.5 && part < 2.5 && VERTEX.x < 0.4) q.y += sin(clock * 4.0 - s * 1.1 + UV.y) * 0.16 * UV.y * step(0.5, abs(q.x)); if (part > 1.5 && part < 2.5 && s < 1.2 && abs(VERTEX.z) > 0.3) q *= 1.0 + 0.07 * sin(clock * 2.0);
	VERTEX = c + head * max(p.x, 0.0) + z * (q.y + wave) + y * (q.x + up); NORMAL = normalize(t * NORMAL.x + y * NORMAL.y + z * NORMAL.z);
}
void fragment() {
	if (!FRONT_FACING) NORMAL = -NORMAL; vec3 back = vec3(0.020, 0.150, 0.165), belly = vec3(0.62, 0.50, 0.26), c; float glow = 0.0, rough = 0.55; vec3 gc = vec3(0.25, 0.95, 0.85); float s = -p.x;
	if (part < 0.5) {
		float low = smoothstep(-0.25, -0.50, n.y); vec2 q = vec2(s * 1.5, atan(n.z, n.y) * 2.2), i = floor(q), f = fract(q) - 0.5; q.y += 0.5 * mod(i.x, 2.0); i = floor(q); f = fract(q) - 0.5; float sc = length(vec2(f.x + 0.25, f.y)); c = back * (0.72 + 0.55 * smoothstep(0.62, 0.30, sc)) * (0.85 + 0.3 * h2(i));
		c = mix(c, vec3(0.035, 0.235, 0.215), 0.7 * smoothstep(0.15, 0.6, sin(s * 0.9)) * step(1.0, s)); vec3 b = belly * (0.80 + 0.20 * smoothstep(0.05, 0.16, abs(fract(s * 1.4) - 0.5))); c = mix(c, b, low);
		float dot1 = length(vec2((fract(s * 0.55) - 0.5) * 1.8, (n.y - 0.05) * 1.1)); glow = smoothstep(0.17, 0.09, dot1) * step(1.5, s) * step(s, 31.0) * (0.65 + 0.35 * sin(clock * 1.8 - s * 0.5)) * mix(0.25, 1.0, dark); c = mix(c, vec3(0.5, 0.95, 0.85), glow * 0.7);
		float mouth = smoothstep(0.045, 0.02, abs(p.y + 0.13 + 0.10 * smoothstep(1.7, 0.7, p.x) * -1.0)) * step(0.75, p.x); c *= 1.0 - 0.75 * mouth; float no = smoothstep(0.09, 0.06, length(vec2(p.x - 2.95, abs(p.z) - 0.26))) * step(0.0, p.y); c *= 1.0 - 0.8 * no;
	} else if (part < 1.5) {
		vec3 d = normalize(n), look = normalize(vec3(0.62, 0.12, sign(p.z) * 0.78)); float a = dot(d, look); c = mix(vec3(0.95, 0.90, 0.72), vec3(0.95, 0.62, 0.10), smoothstep(0.55, 0.60, a)); c = mix(c, vec3(0.02), smoothstep(0.76, 0.80, a)); float hi = smoothstep(0.965, 0.98, dot(d, normalize(look + vec3(0.1, 0.36, 0.0)))); c = mix(c, vec3(1.0), hi);
		float lid = smoothstep(0.50, 0.56, d.y); c = mix(c, back * 1.3, lid); glow = (0.22 + hi * 0.4) * dark * (1.0 - lid); gc = c; rough = 0.15;
	} else if (part < 2.5) { float ray = 0.75 + 0.25 * smoothstep(0.1, 0.4, abs(fract(s < 1.2 && abs(p.z) > 0.3 ? w.y * 8.0 : s * 1.85) - 0.5)); c = mix(vec3(0.05, 0.22, 0.24), vec3(0.85, 0.30, 0.16), smoothstep(0.1, 0.9, s < 1.2 && abs(p.z) > 0.3 ? w.x : s > 33.5 ? w.x : w.y)) * ray; glow = 0.05 * dark; gc = c * 2.0; }
	else c = vec3(0.70, 0.42, 0.20);
	float rim = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.5); ALBEDO = c; ROUGHNESS = rough; SPECULAR = 0.3; EMISSION = gc * glow + (c * (0.10 + 0.4 * rim) + vec3(0.03, 0.07, 0.08) * (0.25 + 0.9 * rim) * dark) * mix(0.5, 1.0, dark);
	FOG = vec4(haze, pow(clamp(length(VERTEX) / reach, 0.0, 1.0), 0.75));   // (thinner than the haze of the water: something this big shows as a shape, its lights before the rest)
}
