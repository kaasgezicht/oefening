// Volumetric clouds: a layer between base and top, raymarched per pixel from a box drawn round the camera (its inside faces, so it
// covers every direction from below, inside or above the layer). Shape: the weather map (2D noise, tiled, drifting with the wind)
// above the coverage threshold makes the cloud fields; a 3D noise erodes them into billows; each cloud is flat-bottomed and taller
// where the map is denser. Light: a few steps toward the sun for self-shadow (Beer–Lambert with a powder term), a forward-scattering
// glow round the sun, the sky's colours for the ambient. The scene's depth stops the ray (mountains in front of clouds). The same
// weather map gives the shadows on the ground (Clouds.cs), so they match what is seen.
uniform sampler2D weather_tex : filter_linear, repeat_enable;
uniform sampler3D detail_tex : filter_linear, repeat_enable;
#ifndef NO_SCENE
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
#endif
#ifdef HALF
uniform sampler2D half_tex : filter_linear, repeat_disable;   // the clouds drawn at half size (Clouds.HalfSize), colour times cover
#endif
uniform float base = 700.0;
uniform float thick = 900.0;
uniform float tile = 24000.0;           // metres per repeat of the weather map
uniform vec2 offs = vec2(0.0);          // the wind's drift (m)
uniform float coverage = 0.35;
uniform float density = 0.045;
uniform int steps = 20;
uniform vec3 sun_dir = vec3(0.3, 0.8, 0.2);
uniform vec3 sun_col = vec3(1.0, 0.96, 0.9);
uniform vec3 sky_top = vec3(0.45, 0.62, 0.9);
uniform vec3 sky_low = vec3(0.75, 0.82, 0.9);
uniform vec3 fog_col = vec3(0.8, 0.85, 0.9);
uniform float max_dist = 30000.0;
uniform float night = 0.0;
uniform float map_fade = 1.0;       // above the layer and not flying: thinner, so the map stays readable
global uniform vec3 world_origin;

#define MOST 128
#ifdef REAL
#undef MOST
#define MOST 160
#include "res://shaders/clouds_real.gdshaderinc"
#endif

float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }

// 0..1 how much cloud the weather map puts here (before the height profile)
float field(vec2 xz) {
	float w = texture(weather_tex, (xz + offs) / tile).r;
	return smoothstep(1.0 - coverage - 0.04, 1.0 - coverage + 0.22, w);
}
float dens(vec3 p, float f, bool fine) {
	float h = (p.y - base) / thick;
	// flat bottoms; denser fields reach higher, round tops
	float top = mix(0.25, 1.0, f);
	float prof = smoothstep(0.0, 0.06, h) * smoothstep(top, top * 0.55, h);
	float d = f * prof;
	if (d <= 0.0) return 0.0;
	float n = texture(detail_tex, p / 900.0 + vec3(offs.x, 0.0, offs.y) / 3000.0).r;
	if (fine) n = n * 0.75 + 0.25 * texture(detail_tex, p / 230.0).r;
	return max(d - (1.0 - n) * (0.55 - 0.3 * h), 0.0) * density;
}

void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD + world_origin;
	vec3 wp = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz + world_origin;
	vec3 rd = normalize(wp - cam);
	// how far the scene is along this ray (stops the clouds behind mountains)
#ifdef NO_SCENE
	float scene = 1e9;
#else
	float zd = texture(depth_tex, SCREEN_UV).r;
	vec4 vp = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, zd, 1.0); vp.xyz /= vp.w;
	float scene = zd > 0.0 && zd < 1.0 ? length(vp.xyz) : 1e9;
#endif
	// the ray's stretch inside the layer
	float t0, t1;
#ifdef REAL
	// the stretch under the clouds, where rain falls
	float r0 = 0.0, r1 = 0.0; if (falls > 0.0 && sky_at.z > 0.0) { if (abs(rd.y) < 1e-4) r1 = cam.y < base ? max_dist : 0.0; else { float a = -cam.y / rd.y, b = (base + 90.0 - cam.y) / rd.y; r0 = max(min(a, b), 0.0); r1 = min(max(a, b), max_dist); } }
	bool rainy = r1 > r0;
	if (abs(rd.y) < 1e-4) { t0 = 0.0; t1 = cam.y < base || cam.y > base + thick ? -1.0 : max_dist; }
#else
	if (abs(rd.y) < 1e-4) { if (cam.y < base || cam.y > base + thick) discard; t0 = 0.0; t1 = max_dist; }
#endif
	else { float ta = (base - cam.y) / rd.y, tb = (base + thick - cam.y) / rd.y; t0 = max(min(ta, tb), 0.0); t1 = max(ta, tb); }
	t1 = min(t1, max_dist); bool whole = scene >= t1; t1 = min(t1, scene);
#ifdef REAL
	if (rainy) { whole = whole && scene >= r1; r1 = min(r1, scene); }
#ifdef NO_SCENE
	if (t1 <= t0 && r1 <= r0) discard;
#else
	if (t1 <= t0 && r1 <= r0 && low_at.z <= 0.0) discard;
#endif
#else
	if (t1 <= t0) discard;
#endif
	// the place where the cloud begins, for the depth test: what lies in front of that hides it, also on a card where the depth picture stays empty (seen
	// with MSAA on a software renderer: clouds in front of a mountain). Beyond the camera's far end: at the far end
	vec4 at = PROJECTION_MATRIX * vec4(normalize(VERTEX) * max(t0, 1.0), 1.0); DEPTH = clamp(at.z / at.w, 0.0, 1.0);
#ifdef HALF
	// nothing stands in this ray's way: the clouds of the small picture. Only where a mountain (or a plane) is in the layer it is worked out here
#ifdef REAL
	bool ready = whole; vec4 small = whole ? texture(half_tex, SCREEN_UV) : vec4(0.0);
#else
	if (whole) { vec4 c = texture(half_tex, SCREEN_UV); if (c.a < 0.004) discard; ALBEDO = c.rgb / c.a; ALPHA = c.a; }
	else {
#endif
#elif defined(REAL)
	const bool ready = false; const vec4 small = vec4(0.0);
#endif
	// steps grow with the distance: fine near the camera, coarse far off (fixed steps along grazing rays drew pillars and streaks)
	float L = t1 - t0, s0 = clamp(L / float(steps), 18.0, 110.0), t = t0 + s0 * ign(FRAGCOORD.xy), dt = s0;
	float fadeHigh = mix(1.0, map_fade, smoothstep(base, base + thick, cam.y));
	vec3 sd = normalize(sun_dir); float mu = dot(rd, sd);
	float phase = mix(0.09, 1.0, pow(max(mu, 0.0), 8.0)) * 1.4 + 0.35;   // forward scattering: bright edges toward the sun
	vec3 col = vec3(0.0); float T = 1.0;
#ifdef REAL
	bool inside = false; col = small.rgb; T = 1.0 - small.a;
#endif
	for (int i = 0; i < 160; i++) {
		if (i >= min(steps * 4, MOST) || T < 0.03 || t > t1) break;
#ifdef REAL
		if (ready) break;
		dt = clamp(s0 * 0.8 + t * 0.6 / float(steps), s0 * 0.8, 450.0);
#else
		dt = clamp(s0 + (t - t0) * 0.035, s0, 450.0);
#endif
		vec3 p = cam + rd * t;
#ifdef REAL
		vec4 c = place(p); bool now = false; dt *= c.x > 0.0 || c.z > 0.0 ? 0.6 : 1.5;   // (quick through clear air, careful where cloud can be)
		if (c.x > 0.0 || c.z > 0.0) {
			float fine = 1.0 - smoothstep(3500.0, 8000.0, t), by = inside_by(p, c, fine), d = thickness(by); if (by <= 0.0 && by > -0.3) dt *= 0.45;
			// just gone in: back to where the cloud begins, or its skin shows the steps as grain and rings
			if (d > 0.0 && !inside) { float lo = max(t - dt, t0), hi = t; for (int k = 0; k < 4; k++) { float m = (lo + hi) * 0.5; vec3 q = cam + rd * m; if (real_dens(q, place(q), fine) > 0.0) hi = m; else lo = m; } t = hi; dt *= 0.35; p = cam + rd * (t + dt * 0.5); c = place(p); d = max(real_dens(p, c, fine), d * 0.15); }
			now = d > 0.0; d *= smoothstep(30.0, 350.0, t) * fadeHigh;
			if (d > 0.0) {
				float ds = 0.0; for (int k = 1; k <= 3; k++) { vec3 q = p + sd * float(k * k) * 55.0; ds += real_dens(q, place(q), 0.0) * float(2 * k - 1) * 55.0; }
				float h = clamp((p.y - base) / c.y, 0.0, 1.0), up = smoothstep(0.0, 0.7, h);
				float ls = (exp(-ds * 0.30) * 0.8 + exp(-ds * 0.06) * 0.2) * (0.55 + 0.45 * (1.0 - exp(-d * 90.0)));   // (light that has bounced about inside reaches deeper)
				vec3 amb = mix(sky_low, sky_top, 0.35 + 0.4 * h) * (0.55 + 0.45 * up) * (1.0 - 0.35 * max(c.w, c.z) * (1.0 - up));
				vec3 lit = sun_col * ls * phase * 1.35 * (1.0 - night * 0.85) + amb * (0.75 - night * 0.55);
				if (bolt.w > 0.0) { vec3 b = (p - bolt.xyz) / 700.0; lit += vec3(0.75, 0.82, 1.0) * bolt.w * 1.3 * exp(-dot(b, b)); }
				float a = 1.0 - exp(-d * dt);
				lit = mix(lit, fog_col, smoothstep(6000.0, max_dist, t));
				col += T * a * lit; T *= 1.0 - a;
			}
		}
		inside = now;
#else
		float f = field(p.xz);
		if (f > 0.001) {
			float d = dens(p, f, t < 6000.0) * smoothstep(60.0, 450.0, t) * fadeHigh;   // nothing right at the camera
			if (d > 0.0) {
				// toward the sun: three steps through the layer
				// toward the sun: three steps (45, 180, 405 m), the optical depth by their lengths; a third of it (light inside a cloud scatters many times)
				float ds = 0.0; for (int k = 1; k <= 3; k++) { vec3 q = p + sd * float(k * k) * 45.0; ds += dens(q, field(q.xz), false) * float(2 * k - 1) * 45.0; }
				float ls = exp(-ds * 0.33) * (1.0 - exp(-d * 90.0)) * 1.15 + 0.08;   // Beer + powder (darker cores, bright rims)
				float h = clamp((p.y - base) / thick, 0.0, 1.0);
				vec3 amb = mix(sky_low, sky_top, h) * (0.55 + 0.45 * h);
				vec3 lit = sun_col * ls * phase * (1.0 - night * 0.85) + amb * (0.6 - night * 0.45);
				float a = 1.0 - exp(-d * dt);
				// far clouds fade into the haze
				lit = mix(lit, fog_col, smoothstep(6000.0, max_dist, t));
				col += T * a * lit; T *= 1.0 - a;
			}
		}
#endif
		t += dt;
	}
#ifdef REAL
	if (!ready) { float gone = smoothstep(max_dist * 0.8, max_dist, t0); T = mix(T, 1.0, gone); col *= 1.0 - gone; }
	if (rainy && !ready && r1 > r0) {
		// ten steps, wider ones further off; near the player the rain is drops and fog (WeatherView)
		float Tr = 1.0, u0 = sqrt(r0), u1 = sqrt(r1), jit = 0.3 + 0.4 * ign(FRAGCOORD.xy); vec3 rc = vec3(0.0); float mean = 0.0;
		for (int i = 0; i < 10; i++) {
			float ua = mix(u0, u1, float(i) / 10.0), ub = mix(u0, u1, float(i + 1) / 10.0), u = mix(ua, ub, jit), s = u * u, len = ub * ub - ua * ua; vec3 p = cam + rd * s;
			float f = falling(p.xz) * smoothstep(500.0, 2200.0, s); if (f <= 0.0) continue;
			float a = 1.0 - exp(-f * len / 3000.0); vec3 rl = mix(mix(sky_low, fog_col, 0.5) * 0.55, fog_col, smoothstep(5000.0, max_dist, s)); rc += Tr * a * rl; mean += Tr * a * s; Tr *= 1.0 - a;
		}
		// for the depth test: where the rain is on average (or where the clouds begin), so that a mountain before it hides it
		if (Tr < 0.999) { float m = mean / (1.0 - Tr); if (T < 0.99) m = min(m, t0); vec4 q = PROJECTION_MATRIX * vec4(normalize(VERTEX) * max(m, 1.0), 1.0); DEPTH = clamp(q.z / q.w, 0.0, 1.0); }
		if (cam.y < base) { col = rc + Tr * col; } else col += T * rc; T *= Tr;
	}
#ifndef NO_SCENE
	if (low_at.z > 0.0) {
		// a second, short march near the ground; the scene's depth ends it, so it lies softly against land, trees and water
		float a = (sea_y - cam.y) / (abs(rd.y) < 1e-4 ? 1e-4 : rd.y), b = (sea_y + low_at.w - cam.y) / (abs(rd.y) < 1e-4 ? 1e-4 : rd.y), l0 = max(min(a, b), 0.0), l1 = min(min(max(a, b), 13000.0), scene);
		float grow = 0.5 / float(steps), lt = l0 + (14.0 + l0 * grow) * ign(FRAGCOORD.xy), Tl = 1.0, mean = 0.0, last = l0; bool in_low = false; vec3 lc = vec3(0.0);
		for (int i = 0; i < 130; i++) {
			if (lt > l1 || Tl < 0.03) break; float dl = 14.0 + lt * grow, under, over; vec3 p = cam + rd * lt; float d = low_dens(p, under, over) * smoothstep(4.0, 70.0, lt); dl = over > 0.0 ? max(dl, over * 0.8) : dl * 0.6;
			// just gone in: back to its skin (as with the clouds above)
			if (d > 0.0 && !in_low) { float lo = last, hi = lt; for (int k = 0; k < 4; k++) { float m = (lo + hi) * 0.5, u, o; if (low_dens(cam + rd * m, u, o) > 0.0) hi = m; else lo = m; } lt = hi; dl *= 0.4; d = max(low_dens(cam + rd * (lt + dl * 0.5), under, over), d * 0.2) * smoothstep(4.0, 70.0, lt); }
			in_low = d > 0.0; last = lt;
			if (d > 0.0) {
				float tau = under * 0.011 / max(sd.y, 0.25), ls = exp(-tau * 0.8) * 0.75 + exp(-tau * 0.15) * 0.25; vec3 lit = sun_col * ls * phase * 1.25 * (1.0 - night * 0.85) + mix(sky_low, sky_top, 0.45) * (0.78 - night * 0.55);
				lit = mix(lit, fog_col, smoothstep(3000.0, 15000.0, lt) * 0.8); float al = 1.0 - exp(-d * min(dl, l1 - lt + 1.0)); lc += Tl * al * lit; mean += Tl * al * lt; Tl *= 1.0 - al;
			}
			lt += dl;
		}
		if (Tl < 0.999) { float m = mean / (1.0 - Tl); if (T < 0.99) m = min(m, max(t0, 1.0)); vec4 q = PROJECTION_MATRIX * vec4(normalize(VERTEX) * max(m, 1.0), 1.0); DEPTH = clamp(q.z / q.w, 0.0, 1.0); }
		if (cam.y < base) col = lc + Tl * col; else col += T * lc; T *= Tl;
	}
#endif
#endif
	float alpha = 1.0 - T;
	if (alpha < 0.004) discard;
	ALBEDO = col / max(alpha, 1e-3);
#ifdef REAL
	ALPHA = alpha;
#else
	ALPHA = alpha * (1.0 - smoothstep(max_dist * 0.8, max_dist, t0));
#endif
#if defined(HALF) && !defined(REAL)
	}
#endif
}
