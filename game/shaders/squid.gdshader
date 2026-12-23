// A giant squid (render/MonsterView.cs). The arms are straight tubes in the mesh; here each follows its curve: trailing while it swims, wound round the
// submarine's hull while it holds it. CUSTOM0: along the arm 0..1, its angle round the head, its length, and the part (0 body, 1 arm, 2 long arm, 3 eye, 4 fin).
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx, shadows_disabled;
uniform float grip = 0.0;   // 0 free .. 1 round the hull
uniform float mood = 0.0;   // 0 pale .. 1 flushed red
uniform float swim = 0.0;   // how fast it goes: the arms close, the fins beat
uniform float clock = 0.0;
uniform float young = 0.0;  // a child: short body, short arms, eyes half as big again
uniform float dark = 1.0;   // its own small lights show in the dark
varying vec3 lp; varying vec4 cu; varying vec3 ln;
vec3 srgb(vec3 c) { return c * c * (c * 0.31 + 0.69); }
vec3 path(float s, float a, float len, float k, float kind) {
	float t = s / len, open = mix(0.34, 0.05, swim), r = 0.62 + s * open * (1.0 - 0.35 * t); vec2 ra = vec2(sin(a), cos(a));
	vec3 free = vec3(0.7 + s * (1.0 - open * 0.45), ra * r);
	float w = sin(clock * 1.5 - s * 0.5 + a * 1.0) * 0.055 * s, w2 = cos(clock * 1.15 - s * 0.42 + a * 1.6) * 0.045 * s; free.yz += vec2(w, w2) + vec2(ra.y, -ra.x) * w2 * 0.7;
	// round the hull: out from the head, then in a spiral over it; higher where the tower stands
	float e = kind > 1.5 ? 0.55 : 1.0, turn = a + (s * 0.24 * (mod(k, 2.0) * 2.0 - 1.0) + 0.10 * sin(clock * 0.9 + k)) * smoothstep(0.8, 4.0, s) * e, R = mix(0.7, 2.62 + 0.07 * sin(clock * 2.2 + k * 1.7), smoothstep(0.0, 3.1, s)), up = max(sin(turn), 0.0);
	R += up * up * 1.1 * smoothstep(4.0, 6.0, s) * (1.0 - smoothstep(9.5, 11.0, s)); R -= 0.55 * smoothstep(0.86, 1.0, t);
	vec3 held = vec3(0.55 + s * 0.80, sin(turn) * R, cos(turn) * R);
	return mix(free, held, smoothstep(0.05 * k, 0.05 * k + 0.45, grip));
}
void vertex() {
	cu = CUSTOM0; lp = VERTEX; ln = NORMAL; float L = cu.z * (1.0 - 0.30 * young);
	if (cu.w < 0.5 || cu.w > 3.5) VERTEX.x += min(VERTEX.x + 1.3, 0.0) * -0.45 * young; else if (cu.w > 2.5) { vec3 e = vec3(-0.15, 0.30, sign(VERTEX.z) * 0.92); VERTEX = e + (VERTEX - e) * (1.0 + 0.45 * young) + vec3(0.0, 0.0, 0.1 * sign(e.z) * young); }
	if (cu.w > 0.5 && cu.w < 2.5) {
		float s = cu.x * L, k = floor(COLOR.r * 16.0 + 0.5), h = 0.12; vec3 p = path(s, cu.y, L, k, cu.w), q = path(s + h, cu.y, L, k, cu.w), T = normalize(q - p), ra = vec3(0.0, sin(cu.y), cos(cu.y));
		vec3 c = vec3(p.x, 0.0, 0.0), rad = mix(ra, normalize(vec3(0.0, p.yz) + vec3(0.0, 1e-3, 0.0)), clamp(grip * 1.5, 0.0, 1.0)), n1 = normalize(rad - T * dot(rad, T)), n2 = cross(T, n1);
		VERTEX = p + n1 * lp.y + n2 * lp.z; NORMAL = normalize(n1 * ln.y + n2 * ln.z + T * ln.x);
	} else if (cu.w > 3.5) {
		float o = abs(VERTEX.z) - 1.0; VERTEX.y += sin(clock * (1.6 + swim * 3.0) + VERTEX.x * 0.8) * o * 0.24;
	} else if (cu.w < 0.5) {
		float b = 1.0 + 0.045 * sin(clock * (1.4 + 2.2 * swim)) * smoothstep(-1.0, -4.0, VERTEX.x); VERTEX.yz *= b;
	}
}
float h2(vec2 p) { p = fract(p * vec2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x); }
void fragment() {
	vec3 back = mix(mix(vec3(0.80, 0.42, 0.42), vec3(0.95, 0.56, 0.34), young), vec3(0.78, 0.17, 0.13), mood), belly = mix(vec3(0.97, 0.80, 0.74), vec3(0.96, 0.62, 0.50), mood), c; float glow = 0.0, rough = 0.42; vec3 gc = vec3(0.35, 0.9, 1.0);
	if (cu.w > 2.5 && cu.w < 3.5) {
		// the eye: big, round and a little surprised
		vec3 d = normalize(ln), look = normalize(vec3(0.42, 0.10, sign(lp.z) * 0.9)); float a = dot(d, look); c = mix(vec3(0.98, 0.93, 0.80), vec3(0.93, 0.68, 0.20), smoothstep(0.50, 0.54, a)); c = mix(c, vec3(0.03, 0.03, 0.05), smoothstep(0.70, 0.73, a));
		float hi = smoothstep(0.965, 0.98, dot(d, normalize(look + vec3(0.1, 0.36, 0.0)))); c = mix(c, vec3(1.0), hi); c = mix(c, back, smoothstep(0.24, 0.14, a)); rough = 0.12; glow = 0.16 * smoothstep(0.2, 0.4, a) * dark + hi * 0.5 * dark; gc = c;
	} else if (cu.w > 0.5 && cu.w < 2.5) {
		float inner = smoothstep(-0.15, -0.55, ln.y), s = cu.x * cu.z; c = mix(back, belly, inner);
		vec2 g = vec2(fract(s * 1.9) - 0.5, (abs(ln.z) - 0.38) * 2.6); float cup = length(g) * (cu.w > 1.5 && cu.x < 0.82 ? 9.0 : 1.0); c = mix(c, vec3(1.0, 0.90, 0.84), smoothstep(0.44, 0.38, cup) * inner); c = mix(c, vec3(0.72, 0.36, 0.34), smoothstep(0.24, 0.18, cup) * inner);
		c *= 0.92 + 0.08 * sin(s * 5.0); glow = 0.30 * dark * smoothstep(0.93, 1.0, cu.x);
	} else if (lp.x > 0.8) {
		c = mix(vec3(0.62, 0.24, 0.22), vec3(0.16, 0.10, 0.10), smoothstep(0.42, 0.34, length(lp.yz))); rough = 0.3;   // the beak
	} else {
		c = mix(belly, back, smoothstep(-0.55, 0.35, ln.y)); vec2 q = vec2(lp.x * 1.7, atan(lp.z, lp.y) * 3.4), i = floor(q); vec2 o = vec2(h2(i), h2(i + 7.7)) * 0.6 + 0.2; float r = length(fract(q) - o), k = h2(i + 3.1);
		c = mix(c, c * vec3(0.72, 0.55, 0.60), smoothstep(0.24, 0.16, r) * step(0.35, k)); glow = smoothstep(0.10, 0.03, r) * step(0.62, k) * (0.6 + 0.4 * sin(clock * 1.1 + k * 40.0)) * dark * 1.3;
	}
	float pale = (1.0 - mood) * (0.5 + 0.9 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.5));   // seen from afar as a pale shape
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5); vec3 l = srgb(c);
	ALBEDO = l; ROUGHNESS = rough; SPECULAR = 0.35; EMISSION = srgb(gc) * glow + (l * (0.05 + 0.25 * rim) + vec3(0.05, 0.075, 0.10) * pale * dark) * mix(0.55, 1.0, dark);
}
