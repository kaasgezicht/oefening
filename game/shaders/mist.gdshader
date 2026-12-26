// Mist low over the land and the water (render/MistView.cs, plan step 13L). A map says per place up to which height it lies and how thick it is; along the ray the part
// under that height is worked out exactly per stretch (straight lines between the points), so a thin layer needs few steps and shows no grain. Lamps glow in it: the light a lamp
// scatters into the ray has a closed form. Drawn once, and only while there is mist.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_front, fog_disabled, shadows_disabled;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform sampler2D mist_map : filter_linear, repeat_disable;   // r how thick (0..1), g up to which height above the sea
uniform sampler3D noise_tex : filter_linear, repeat_enable;
uniform vec4 map_at = vec4(0.0, 0.0, 1.0, 100.0);             // corner, size, the highest mist
uniform float sea_y = 0.0; uniform float amount = 0.0; uniform vec2 drift = vec2(0.0); uniform float evo = 0.0;
uniform vec3 near_at = vec3(0.0); uniform float near_r = 300.0;  // thinner round what the player looks at
uniform vec3 sun_dir = vec3(0.3, 0.8, 0.2); uniform vec3 sun_col = vec3(1.0); uniform vec3 air = vec3(0.8, 0.85, 0.9);
uniform float night = 0.0; uniform int lights = 0;
uniform vec4 lamp[24];   // place (as drawn), strength
global uniform vec3 world_origin;
const float SOFT = 7.0;
// how much lies under the surface, summed up from there down: less right under it
float F(float h) { return h <= 0.0 ? 0.0 : h < SOFT ? h * h / (2.0 * SOFT) : h - SOFT * 0.5; }
vec2 at(vec2 xz, out float patchy) {
	vec2 m = texture(mist_map, (xz - map_at.xy) / map_at.z).rg; float a = texture(noise_tex, vec3((xz - drift).x, evo, (xz - drift).y) / 900.0).r, b = texture(noise_tex, vec3((xz - drift * 1.7).x, evo * 2.0, (xz - drift * 1.7).y) / 260.0).r;
	patchy = smoothstep(0.12, 0.75, a * 0.7 + b * 0.3 + amount * 0.25); return vec2(m.r, m.g + (a - 0.5) * 12.0 + (b - 0.5) * 6.0);
}
void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD, rd = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - cam), wc = cam + world_origin;
	float zd = texture(depth_tex, SCREEN_UV).r; vec4 vp = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, zd, 1.0); float scene = zd > 0.0 && zd < 1.0 ? length(vp.xyz / vp.w) : 1e9;
	float t1 = min(scene, 7000.0), t0 = 0.0, top = sea_y + map_at.w + 12.0;
	if (wc.y > top) { if (rd.y >= -1e-4) discard; t0 = (top - wc.y) / rd.y; } else if (rd.y > 1e-4) t1 = min(t1, (top - wc.y) / rd.y);
	if (rd.y < -1e-5) t1 = min(t1, (sea_y - 0.3 - wc.y) / rd.y);   // the sea's surface: the depth picture has its bed
	if (t1 <= t0) discard;
	const int N = 16; float s0 = sqrt(t0), s1 = sqrt(t1), ta = t0, pa, tau = 0.0, T = 1.0, far = 0.0; vec3 p = wc + rd * t0; vec2 m = at(p.xz, pa); float ha = m.y + sea_y - p.y, ka = m.x * pa;
	vec3 sd = normalize(sun_dir); float mu = max(dot(rd, sd), 0.0); vec3 lit = air * (0.92 - night * 0.25) + sun_col * (0.10 + 0.55 * pow(mu, 6.0)) * (1.0 - night * 0.8), col = vec3(0.0);
	for (int i = 1; i <= N; i++) {
		float s = mix(s0, s1, float(i) / float(N)), tb = s * s, pb; p = wc + rd * tb; m = at(p.xz, pb); float hb = m.y + sea_y - p.y, kb = m.x * pb, dh = hb - ha;
		float full = abs(dh) < 0.05 ? clamp((ha + hb) * 0.5 / SOFT, 0.0, 1.0) : (F(hb) - F(ha)) / dh, tm = (ta + tb) * 0.5;
		float thin = mix(0.35, 1.0, smoothstep(0.5, 1.0, distance(wc + rd * tm, near_at) / near_r));
		float a = 1.0 - exp(-full * (ka + kb) * 0.5 * (tb - ta) * 0.017 * amount * thin); col += T * a * lit; T *= 1.0 - a; ta = tb; ha = hb; ka = kb;
	}
	// never a wall: a little of the world always shows
	float cover = (1.0 - T) * 0.93; col *= 0.93;
	for (int i = 0; i < lights; i++) {
		vec3 L = lamp[i].xyz - cam; float b = dot(L, rd), d = sqrt(max(dot(L, L) - b * b, 0.0) + 0.8), pq; vec3 lw = lamp[i].xyz + world_origin; vec2 q = at(lw.xz, pq); float k = q.x * mix(0.4, 1.0, pq) * clamp((q.y + sea_y - lw.y + 12.0) / 12.0, 0.0, 1.0);
		float g = (atan((min(scene, 7000.0) - b) / d) + atan(b / d)) / d; col += vec3(1.0, 0.74, 0.42) * lamp[i].w * night * k * min(amount, 1.0) * max(g - 0.03, 0.0) * 0.55 * exp(-length(L) * 0.0012);
	}
	if (cover < 0.003 && max(col.r, col.g) < 0.003) discard;
	ALBEDO = col; ALPHA = cover;
}
