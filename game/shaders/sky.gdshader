// The sky — the web version's FS_SKY: a horizon → zenith gradient with haze near the horizon, the sun's glow and disc, the moon as
// a lit sphere with its phase, grey seas and a halo, twinkling stars at night. Colours come from Sky3D (time of day, weather).
shader_type sky;

uniform vec3 zenith : source_color = vec3(0.34, 0.58, 0.92);
uniform vec3 horizon : source_color = vec3(0.64, 0.80, 0.95);
uniform vec3 fog : source_color = vec3(0.72, 0.82, 0.94);
uniform vec3 glow : source_color = vec3(1.0, 0.9, 0.8);     // the sun's halo (warmer at dusk)
uniform vec3 sun_dir = vec3(0.0, 0.5, 0.8);                 // towards the true sun (also below the horizon)
uniform float sun_up = 1.0;                                 // the sun above the horizon 0..1
uniform vec3 moon_dir = vec3(0.0, 0.3, -0.9);
uniform float moon_w = 0.0;                                 // moon visible 0..1
uniform float moon_phase = 3.14159;                         // 0 new, pi full
uniform float moon_illum = 1.0;
uniform float stars = 0.0;
uniform float overcast = 0.0;
uniform float rainbow = 0.0;                                // after a shower with the sun low (Weather.Rainbow)
uniform float cirrus = 0.0;                                 // high thin cloud (only with the realistic clouds)
uniform vec2 cirrus_off = vec2(0.0);
uniform sampler2D cirrus_tex : filter_linear, repeat_enable;

vec3 L(vec3 c) { return c * c * (c * 0.31 + 0.69); }
float h12(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float vn(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h12(i), h12(i + vec2(1.0, 0.0)), f.x), mix(h12(i + vec2(0.0, 1.0)), h12(i + 1.0), f.x), f.y);
}

void sky() {
	vec3 d = EYEDIR; float h = d.y;
	float hz = max(h, 0.0);
	vec3 c = mix(horizon, zenith, pow(clamp(hz * 1.25, 0.0, 1.0), 0.5));
	float haze = exp(-hz * 9.0);
	c = mix(c, fog, haze * 0.6);
	c = mix(c, fog, smoothstep(0.02, -0.25, h));
	float sd = dot(d, normalize(sun_dir)), ms = max(sd, 0.0);
	c += glow * (pow(ms, 5.0) * 0.3 + pow(ms, 48.0) * 0.5) * sun_up * (0.5 + 0.5 * haze) * (1.0 - overcast * 0.6);
	if (!AT_CUBEMAP_PASS) {
		c += vec3(1.0, 0.92, 0.75) * smoothstep(0.99955, 0.9998, sd) * 14.0 * sun_up * (1.0 - overcast * 0.9);
		// the moon
		float md = dot(d, normalize(moon_dir)), mDisc = 0.0; vec3 mCol = vec3(0.0);
		if (moon_w > 0.0 && md > 0.998) {
			vec3 m = normalize(moon_dir), r = normalize(cross(m, vec3(0.0, 1.0, 0.0))), u = cross(r, m);
			vec2 q = vec2(dot(d, r), dot(d, u)) / 0.0195; float rr = dot(q, q);
			if (rr < 1.08) {
				float z = sqrt(max(1.0 - rr, 0.0));
				vec3 n = r * q.x + u * q.y - m * z, l = m * cos(moon_phase) + r * sin(moon_phase);
				float lit = smoothstep(-0.06, 0.14, dot(n, l));
				float sea = smoothstep(0.5, 0.72, vn(q * 2.3 + vec2(3.1, 1.7)) * 0.65 + vn(q * 5.1 + 7.0) * 0.35), cr = vn(q * 11.0) * 0.12;
				float alb = 0.95 - sea * 0.33 - cr;
				mDisc = smoothstep(1.06, 0.96, rr); mCol = vec3(1.0, 0.98, 0.92) * alb * (lit * 2.8 + 0.07) * (0.8 + 0.2 * z);
			}
		}
		c = mix(c, mCol * moon_w, mDisc * moon_w);
		c += vec3(0.3, 0.36, 0.52) * (pow(max(md, 0.0), 3000.0) * 0.5 + pow(max(md, 0.0), 120.0) * 0.14) * moon_w * (0.3 + 0.7 * moon_illum) * (1.0 - mDisc);
		// stars
		if (stars > 0.0 && h > 0.0) {
			vec3 q = floor(d * 260.0); float s = h12(q.xy * 0.71 + q.z * 3.17);
			float st = step(0.9972, s) * (0.6 + 0.4 * sin(TIME * 3.0 + s * 400.0));
			c += vec3(0.9, 0.92, 1.0) * st * stars * smoothstep(0.0, 0.15, h) * 1.5;
		}
	}
	// cirrus: combed along the wind, far above everything
	if (cirrus > 0.001 && h > 0.0) {
		vec2 q = d.xz / (h + 0.16) * 0.11 + cirrus_off; float bend = texture(cirrus_tex, q * 0.31).r - 0.5; q += vec2(bend * 0.10, bend * 0.05);
		float area = smoothstep(0.52, 0.95, texture(cirrus_tex, q * 0.42 + 0.37).r), hair = texture(cirrus_tex, vec2(q.x * 0.55 + q.y * 0.2, q.y * 3.1 - q.x * 1.1)).r * 0.6 + texture(cirrus_tex, vec2(q.x * 1.3, q.y * 7.0 - q.x * 2.4)).r * 0.4;
		float a = area * smoothstep(0.35, 0.95, hair) * cirrus * smoothstep(0.02, 0.22, h);
		c = mix(c, mix(horizon, vec3(1.0), 0.55 * sun_up) + glow * pow(ms, 6.0) * 0.35 * sun_up, a * 0.42);
	}
	// the rainbow: a band 40–42° round the point opposite the sun, red outside, violet inside, fading into the ground haze
	if (rainbow > 0.001) {
		float ang = degrees(acos(clamp(dot(d, -normalize(sun_dir)), -1.0, 1.0))), x = (ang - 40.3) / 2.4;
		if (abs(x) < 1.2) {
			vec3 bow = clamp(vec3(1.5 - abs(x - 0.7) * 3.0, 1.5 - abs(x) * 3.0, 1.5 - abs(x + 0.7) * 3.0), 0.0, 1.0);
			c += bow * rainbow * 0.22 * smoothstep(0.0, 0.08, h) * (1.0 - smoothstep(0.8, 1.2, abs(x)));
		}
	}
	COLOR = c;
}
