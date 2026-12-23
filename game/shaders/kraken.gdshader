// The Kraken (render/MonsterView.Big.cs): ten arms that stand in a ring and bend over to each other when they shut (arm = true, a MultiMesh; INSTANCE_CUSTOM.x: how high each bends), and the
// brow in the wall with its eyes (arm = false; UV2.x: 0 skin, 1 eye). The lights on the arms tell what they do: blue-green while the way is open, amber when they shut.
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, shadows_disabled;
uniform bool arm = true; uniform float clock = 0.0; uniform vec3 haze = vec3(0.0); uniform float reach = 90.0; uniform float awake = 0.0; uniform float rise = 0.0; uniform float shut = 0.0; uniform float dance = 0.0; uniform vec3 look = vec3(1.0, 0.0, 0.0);
varying vec3 p; varying vec3 n; varying flat float part; varying float along;
float h2(vec2 q) { q = fract(q * vec2(0.1031, 0.1030)); q += dot(q, q.yx + 33.33); return fract((q.x + q.y) * q.x); }
float noise(vec2 q) { vec2 i = floor(q), f = fract(q); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
const float LEN = 34.0;
vec3 dir(float t, vec4 k) { float b = shut * 1.62 * smoothstep(0.10 + 0.34 * k.x, 0.36 + 0.34 * k.x, t) + 0.10 * sin(clock * 1.1 - t * 5.0 + k.x * 40.0) * t * (1.0 + 4.0 * dance) + 0.9 * (1.0 - shut) * smoothstep(0.8, 1.0, t), o = -0.22 * (1.0 - shut) * smoothstep(0.0, 0.5, t) + 0.10 * (k.y - 0.5) * shut + 0.12 * cos(clock * 0.8 - t * 4.0 + k.x * 30.0) * t; return normalize(vec3(sin(b), cos(b), o)); }
void vertex() {
	p = VERTEX; n = NORMAL; part = UV2.x; along = UV.x;
	if (arm) {
		vec4 k = INSTANCE_CUSTOM; float s = UV.x * LEN - LEN * (1.0 - rise), t = max(s, 0.0) / LEN; vec3 q = vec3(0.0, min(s, 0.0), 0.0); for (int i = 0; i < 9; i++) q += dir(t * (float(i) + 0.5) / 9.0, k) * t * LEN / 9.0;
		vec3 T = s > 0.0 ? dir(t, k) : vec3(0.0, 1.0, 0.0), z = normalize(vec3(0.0, 0.0, 1.0) - T * T.z), x = cross(T, z); VERTEX = q + x * VERTEX.x + z * VERTEX.z; NORMAL = normalize(x * NORMAL.x + z * NORMAL.z);
	}
}
void fragment() {
	vec3 skin = vec3(0.250, 0.055, 0.095), pale = vec3(0.70, 0.36, 0.32), c; float glow = 0.0, rough = 0.6; vec3 gc = mix(vec3(0.12, 0.85, 0.75), vec3(1.0, 0.42, 0.08), smoothstep(0.1, 0.5, shut));
	if (arm) {
		float s = along * LEN, in1 = smoothstep(0.30, 0.62, n.z), m = noise(vec2(s * 0.9, atan(n.z, n.x) * 2.0)); c = mix(skin * (0.7 + 0.7 * m), pale * 0.8, in1); vec2 g = vec2((fract(s * 0.62) - 0.5) * 1.5, (abs(n.x) - 0.36) * 1.9); float cup = length(g); c = mix(c, vec3(0.90, 0.62, 0.52), smoothstep(0.42, 0.36, cup) * in1); c = mix(c, vec3(0.36, 0.10, 0.12), smoothstep(0.25, 0.19, cup) * in1);
		glow = smoothstep(0.16, 0.06, length(vec2((fract(s * 0.4) - 0.5) * 1.9, abs(n.x) - 0.92 + abs(n.z) * 0.2))) * (0.75 + 0.25 * sin(clock * 2.0 - s * 0.4)); glow = max(glow, 0.8 * smoothstep(0.95, 1.0, along)); float foot = smoothstep(0.03, 0.16, along); glow *= foot; c *= 0.25 + 0.75 * foot;
	} else if (part < 0.5) {
		float m = noise(p.zy * 0.8) * 0.6 + noise(p.zy * 2.3) * 0.4; c = mix(vec3(0.115, 0.105, 0.090), skin, 0.25 + 0.65 * awake) * (0.6 + 0.8 * m); c *= 1.0 - 0.35 * smoothstep(0.35, 0.0, abs(fract(p.y * 0.55 + 0.6 * noise(vec2(p.z * 0.4, 2.0))) - 0.5)) * smoothstep(1.5, 4.5, p.y);
		vec2 q = p.zy * 0.7, i = floor(q); glow = smoothstep(0.14, 0.04, length(fract(q) - 0.5)) * step(0.72, h2(i)) * awake * 0.7;
	} else {
		vec3 d = normalize(n), l = normalize(look + vec3(0.9, 0.0, 0.0)); float a = dot(d, l); vec3 v = d - l * a; float slit = length(vec2(v.y * 0.62, v.z * 1.25)); c = mix(vec3(0.55, 0.20, 0.05), vec3(1.0, 0.70, 0.18), smoothstep(0.80, 0.20, slit)); c = mix(c, vec3(0.015, 0.01, 0.02), smoothstep(0.27, 0.23, slit)); float hi = smoothstep(0.15, 0.10, length(v - vec3(0.0, 0.30, 0.22))); c = mix(c, vec3(1.0), hi);
		float open = mix(-0.02, 0.62, awake), up = smoothstep(open - 0.03, open + 0.03, d.y + 0.05 * sin(d.z * 3.0)), lo = smoothstep(mix(-0.02, -0.60, awake) + 0.03, mix(-0.02, -0.60, awake) - 0.03, d.y); float lid = max(up, lo); glow = 0.65 * (1.0 - lid) * awake; gc = c; c = mix(c, mix(vec3(0.115, 0.105, 0.090), skin, 0.25 + 0.65 * awake) * 1.15, lid); rough = mix(0.12, 0.6, lid);
	}
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0), k = arm ? 1.0 : 0.25 + 0.75 * awake; ALBEDO = c; ROUGHNESS = rough; SPECULAR = 0.3; EMISSION = gc * glow + (c * (arm ? 0.16 : 0.30) + vec3(0.075, 0.045, 0.085) * (arm ? 0.12 + rim : 0.22 + 0.5 * rim)) * k;
	FOG = vec4(haze, max(pow(clamp(length(VERTEX) / reach, 0.0, 1.0), 0.75), arm ? 1.0 - smoothstep(0.02, 0.17, along) : 0.0));   // (thinner than the haze of the water: something this big shows as a shape, its lights before the rest)
}
