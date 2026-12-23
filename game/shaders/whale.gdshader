// The old whale (render/MonsterView.Friends.cs): matt skin, a pale grooved belly, light spots and scars of a long life. The whole body bends as it swims.
// UV2.x: 0 body, 1 eye, 2 flipper, 3 fluke and fin; UV.x: out along a flipper or fluke.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, shadows_disabled;
uniform float clock = 0.0;
varying vec3 p; varying vec3 n; varying flat float part; varying float outw;
float h2(vec2 q) { q = fract(q * vec2(0.1031, 0.1030)); q += dot(q, q.yx + 33.33); return fract((q.x + q.y) * q.x); }
float noise(vec2 q) { vec2 i = floor(q), f = fract(q); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
void vertex() {
	p = VERTEX; n = NORMAL; part = UV2.x; outw = UV.x; float b = smoothstep(3.0, -8.5, p.x);
	if (part > 1.5 && part < 2.5) VERTEX.y += (sin(clock * 0.9 - UV.x * 1.2) * 0.75 - 0.35) * UV.x * UV.x;
	VERTEX.y += sin(clock * 2.0 + p.x * 0.30) * (0.06 + 1.15 * b * b) - (part > 2.5 ? cos(clock * 2.0 + p.x * 0.30) * 0.5 * outw * outw * step(p.x, -6.0) : 0.0);
}
void fragment() {
	if (!FRONT_FACING) NORMAL = -NORMAL; float mottle = noise(p.xz * 1.1 + p.y * 0.7) * 0.6 + noise(p.xy * 3.1) * 0.4, low = part < 0.5 ? smoothstep(-0.28, -0.58, n.y + 0.10 * (mottle - 0.5) + 0.03 * clamp(p.x - 2.0, 0.0, 5.0) * -1.0) : part > 1.5 && part < 2.5 ? smoothstep(0.2, 0.9, outw) * 0.7 : 0.0;
	vec3 back = vec3(0.075, 0.125, 0.190), belly = vec3(0.56, 0.60, 0.60), c = mix(back, belly, low); c *= 0.80 + 0.42 * mottle;
	if (part < 0.5) {
		c *= 1.0 - 0.42 * low * smoothstep(-0.5, 1.0, p.x) * smoothstep(0.32, 0.47, abs(fract(p.z * 2.3) - 0.5));
		float my = -0.32 - 0.05 * (8.0 - p.x) + 0.16 * smoothstep(5.2, 4.4, p.x), mouth = smoothstep(0.055, 0.025, abs(p.y - my)) * smoothstep(4.5, 4.8, p.x); c *= 1.0 - 0.65 * mouth;
		vec2 g = p.xz * vec2(0.9, 1.5), i = floor(g), o = vec2(h2(i), h2(i + 5.1)) * 0.6 + 0.2; c = mix(c, vec3(0.34, 0.41, 0.45), 0.7 * smoothstep(0.13, 0.06, length(fract(g) - o)) * step(0.6, h2(i + 2.7)) * (1.0 - low));
		float s1 = smoothstep(0.05, 0.02, abs(p.y - 0.75 + 0.35 * (p.x - 1.0) + 0.05 * sin(p.x * 5.0))) * step(0.1, p.x) * step(p.x, 2.0), s2 = smoothstep(0.045, 0.02, abs(p.y - 0.45 + 0.35 * (p.x - 1.0))) * step(0.3, p.x) * step(p.x, 1.7); c = mix(c, vec3(0.42, 0.48, 0.50), max(s1, s2) * 0.75 * step(0.0, p.z));
	} else if (part < 1.5) { vec3 d = normalize(n); c = vec3(0.02, 0.02, 0.03); c = mix(c, vec3(1.0), smoothstep(0.86, 0.90, dot(d, normalize(vec3(0.35, 0.55, sign(p.z)))))); c = mix(c, back * 1.1, step(0.62, d.y)); }
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0); ALBEDO = c; ROUGHNESS = 0.9; SPECULAR = 0.15; EMISSION = c * (0.07 + 0.25 * rim);
}
