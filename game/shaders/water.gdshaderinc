// Lakes, rivers and the sea — the web version's water (js/objshaders.js FS_WATER) in Godot. Ripples are sums of travelling waves
// with analytic slopes (no texture tiling, no facets), dragged downstream along the river's flow in two cross-faded phases that
// restart from fresh offsets (the pattern never visibly loops). The water body goes from turquoise in the shallows to deep blue,
// lit by the sun (with shadows) and the sky; the sky gradient is reflected by Fresnel; the sun glint is a Beckmann lobe widened by
// the normal variation inside the pixel (no sparkle, no shimmer); foam laces the shore by distance to the waterline, rapids and
// falls; the surface is see-through where it is shallow. On the sea, rolling swell moves the surface itself.
render_mode blend_mix, cull_disabled, depth_draw_always, specular_disabled;

uniform sampler2D height_tex : filter_linear, repeat_disable;   // the ground height (m)
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform float world_size = 8192.0;
// FFT wind waves (render/Waves.cs, the web's Waves): 3 cascades; wave_L = their sizes (m) and N; wave_on 0/1
uniform sampler2DArray wave_disp : filter_linear_mipmap, repeat_enable;    // dx, h, dz, foam
uniform sampler2DArray wave_deriv : filter_linear_mipmap, repeat_enable;   // dh/dx, dh/dz, dDx/dx, dDz/dz
uniform vec4 wave_L = vec4(96.0, 24.0, 6.0, 64.0);
uniform int wave_n = 3;                // how many of the three are used (Settings → Speed, simple water: 2)
uniform float sea_quad = 1.25;         // the sea mesh's finest quads (m)
uniform float wave_on = 0.0;
global uniform vec4 weather2;   // ice, mist, lightning flash, rainbow (WeatherView)
global uniform vec3 world_origin;   // the floating origin: world = local + world_origin
uniform float cell = 8.0;
uniform float swell = 0.0;             // the ocean swell's height (m, crest to trough: Coast.Swell), 0 on lakes
uniform float swell_ph[5];             // each swell wave's phase now (Coast.Phases: the same clock as everything that floats)
uniform float wave_k = 1.0;            // the wind waves' size here: 1 on the sea, less on the lakes of a sea map (the web's lakeCalm)
uniform float foam_k = 1.8;            // whitecaps: 1 + 0.8 x the web's foam setting
uniform float gale = 0.0;               // 0 under 8 m/s of wind .. 1 from 16 m/s: foam blown into streaks
// the four nearest boats: where they float (y too), the way they point + speed, their starboard side: no water inside their hulls
uniform vec4 hull_p[4];                // x, y, z, 1 when there is a boat
uniform vec4 hull_f[4];
uniform vec4 hull_s[4];
uniform sampler2D wake_tex : filter_linear, repeat_enable, hint_default_black;   // foam behind boats (WakeMap: churned water, bow wave's arms)
uniform vec3 wake_c = vec3(0.0);       // its middle x, z and whether it is used
uniform vec4 shoal = vec4(0.0);          // the nearest shoal of fish: x, z, how dark, radius
uniform bool is_sea = false;
uniform float under = 0.0;               // the eye is under water (UnderView): the surface from below
uniform vec3 under_col : source_color = vec3(0.1, 0.4, 0.5);
uniform float tide = 0.0;                // the tide now (m): a river's last stretch goes up and down with the sea (COLOR.a: how much; the sea's own mesh is moved as a whole)
uniform float flow_scale = 6.0;
uniform vec3 sky_zenith : source_color = vec3(0.30, 0.52, 0.88);
uniform vec3 sky_horizon : source_color = vec3(0.70, 0.82, 0.95);
uniform vec3 fog_col : source_color = vec3(0.72, 0.82, 0.94);
uniform float day = 1.0;
uniform vec2 wind = vec2(0.8, 0.6);

#ifdef SSR
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap, repeat_disable;
// screen-space reflection (ultra): the reflected ray marched through the depth buffer in view space; where it hits something
// drawn (hills, houses, trains, trees), that colour replaces the sky in the reflection, fading out at the screen edges
vec4 ssr_trace(vec3 vp, vec3 rv, mat4 P, mat4 IP) {
	float stp = 0.6 + length(vp) * 0.012; vec3 p = vp;
	for (int i = 0; i < 40; i++) {
		p += rv * stp; stp *= 1.13;
		vec4 c = P * vec4(p, 1.0); if (c.w <= 0.0) break;
		vec2 uv = c.xy / c.w * 0.5 + 0.5; if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) break;
		float d = texture(depth_tex, uv).r; vec4 q = IP * vec4(uv * 2.0 - 1.0, d, 1.0); float sz = q.z / q.w;
		float th = 0.4 + stp * 1.5;
		if (sz > p.z && sz - p.z < th) {
			vec2 e = smoothstep(0.0, 0.12, uv) * smoothstep(1.0, 0.88, uv);
			return vec4(textureLod(screen_tex, uv, 0.0).rgb, e.x * e.y * (1.0 - float(i) / 40.0));
		}
	}
	return vec4(0.0);
}
#endif
varying vec3 wpos;
varying float surf;      // the water surface before the swell moved it
varying vec2 flowv;
varying float fallf;
varying float outf;      // how far outside a river or lake of a big world (m)
varying float brookf;   // a brook of a big world: shallow
varying vec3 sw;         // swell slope x, z and crest 0..1
varying float glintVar;  // normal variation inside the pixel (fragment → light)
varying vec3 flatN;      // straight up, in view space (the body is lit as a flat surface)
varying vec2 wp0;        // the undisplaced position (the FFT waves are sampled there: Lagrangian)
varying float wH;        // the FFT waves' height here (light through the crests)
varying float crestK;

vec3 L(vec3 c) { return c * c * (c * 0.31 + 0.69); }   // colours written as on screen → linear (the web version's L())
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
// ripples: five wave trains around the wind (or flow) direction, slope only
// fp: the pixel's footprint on the water (m); waves shorter than about 11 pixels fade out instead of aliasing into moiré or shimmer
// ripVar: slope variance of the wave trains faded out by the footprint (they still roughen the surface: Fresnel, glint)
vec2 rip(vec2 p, float t, vec2 wd, float fp, out float ripVar) {
	vec2 g = vec2(0.0); ripVar = 0.0;
	for (int i = 0; i < 5; i++) {
		float fi = float(i), an = atan(wd.y, wd.x) + (fi - 2.0) * 0.55 + sin(fi * 3.7) * 0.3, k = 0.55 * pow(1.62, fi), am = 0.11 / pow(1.75, fi);
		vec2 d = vec2(cos(an), sin(an));
		float aa = 1.0 - smoothstep(0.12, 0.55, k * fp);   // gone before a wave is ~11 pixels long (finer ones shimmer in the Fresnel reflection)
		g += d * k * am * aa * cos(dot(d, p) * k - t * sqrt(9.8 * k) * 0.6 + fi * 1.7);
		ripVar += 0.5 * (k * am) * (k * am) * (1.0 - aa * aa);
	}
	return g;
}
// the ocean swell (the web's swellD): five long Gerstner waves (330 to 94 m) round the wind's direction, moving the water sideways as
// well as up, fading where the sea is under 16 m deep. sg: slope x, z and -1 (trough) .. 1 (all crests meet). Coast.Swells is the same sum
const float SW_LEN[5] = { 330.0, 240.9, 175.86, 128.38, 93.71 };
const float SW_SH[5] = { 0.42, 0.27, 0.17, 0.09, 0.05 };
const float SW_DA[5] = { 0.0, 0.32, -0.41, 0.75, -0.9 };
vec3 swell_d(vec2 p, float dep, out vec3 sg) {
	vec3 d = vec3(0.0); sg = vec3(0.0); float fd = clamp((dep - 0.2) / 16.0, 0.0, 1.0), wa = atan(wind.y, wind.x);
	for (int i = 0; i < 5; i++) {
		float k = 6.2831853 / SW_LEN[i], A = swell * 0.625 * SW_SH[i] * fd, Q = min(0.16 / max(k * A, 1e-4), 1.0);
		vec2 dir = vec2(cos(wa + SW_DA[i]), sin(wa + SW_DA[i])); float ph = k * dot(dir, p) - swell_ph[i], c = cos(ph), s = sin(ph);
		d.xz -= Q * A * dir * s; d.y += A * c; sg.xy -= A * k * dir * s; sg.z += SW_SH[i] * c;
	}
	return d;
}
// how deep the sea is past the map's edge (the ground texture only clamps there)
float ocean_dep(vec2 p) { vec2 ob = max(max(-p, p - world_size), 0.0); float d = max(ob.x, ob.y); return d > 0.0 ? min(70.0, 40.0 + d * 0.03) : 0.0; }
// ice cracks: the edges of a jittered cell pattern (the web's crack())
float crack(vec2 p) { vec2 i = floor(p), f = fract(p); float d1 = 9.0, d2 = 9.0;
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 o = vec2(float(x), float(y)); vec2 h = fract(sin(vec2(dot(i + o, vec2(127.1, 311.7)), dot(i + o, vec2(269.5, 183.3)))) * 43758.5453);
		float d = length(o + h - f); if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d; }
	return 1.0 - smoothstep(0.0, 0.05, d2 - d1); }
uniform float fine_ground = 0.0;   // 1 where the coarse map's cells are bigger than the fine ground's (big worlds)
float groundH(vec2 xz) { return texture(height_tex, xz / world_size).r; }

// the fishing boat's lines (buildings/fishboat.js hb, sheer): u ahead of the middle, y over the resting waterline → half its width there
float hull_half(float u, float y) {
	float s = (6.5 - u) / 13.0; y = clamp(y, -1.3, 1.35 + 0.95 * pow(max(0.0, (0.4 - s) / 0.4), 1.6));
	if (u > 6.5 - (2.3 - y) * 0.32 || u < (y < -0.3 ? -6.5 + (-0.3 - y) * 1.6 : -6.5)) return -1.0;
	float f = 1.0;
	if (s < 0.42) { f = max(0.0, 1.0 - pow((0.42 - s) / 0.42, 1.9)); f = pow(f, 1.0 + max(0.0, 0.8 - y) * 0.9); }
	if (s > 0.8) f *= 1.0 - 0.12 * pow((s - 0.8) / 0.2, 2.0);
	if (s > 0.7 && y < 0.0) f *= 1.0 - pow((s - 0.7) / 0.3, 1.5) * min(1.0, -y / 1.2) * 0.85;
	float g = y < -0.3 ? 1.0 - pow((-0.3 - y) / 1.15, 2.0) * 0.75 : 1.0;
	return 2.2 * f * g * (1.0 + 0.12 * max(0.0, y) * max(0.0, 0.4 - s) / 0.4);
}

void vertex() {
	if (!is_sea) VERTEX.y += tide * COLOR.a;
	// far away the ground is drawn with fewer points and would cover narrow water: it comes up a little with the distance, and is cut off at its own edge (fragment)
	if (!is_sea && fine_ground > 0.5) VERTEX.y += clamp(distance((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, CAMERA_POSITION_WORLD) - 400.0, 0.0, 6000.0) * 0.004;
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz + world_origin;
	surf = wpos.y;
	flowv = is_sea ? vec2(0.0) : (COLOR.rg * 2.0 - 1.0) / flow_scale;
	fallf = is_sea ? 0.0 : COLOR.b; brookf = is_sea ? 0.0 : UV.x; outf = is_sea ? -9.0 : UV.y;
	sw = vec3(0.0);
	wp0 = wpos.xz; wH = 0.0;
	float dc = length(wp0 - (CAMERA_POSITION_WORLD + world_origin).xz), dep = surf - groundH(wp0);
	if (is_sea) dep = max(dep, ocean_dep(wp0));
	if (swell > 0.0 && dep > 0.0) {
		float fade = 1.0 - smoothstep(1500.0, 3000.0, dc);   // far out the mesh is too coarse for it
		vec3 sg, d = swell_d(wp0, dep, sg) * fade; VERTEX += d; wpos += d; sw = sg * fade; wH = d.y * 0.3;   // (wH lights the crests: mostly the wind waves, or whole swells turn cyan)
	}
	flatN = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	// FFT waves move the vertices: the sea's fine rings near the camera, low-passed to what the mesh spacing can carry (the web's waveD)
	if (wave_on > 0.5) {
		float spc = is_sea ? max(sea_quad, dc * 0.0625) : cell;   // the mesh's spacing here (WaterView.SeaMesh)
		float fd = smoothstep(0.1, 2.2, dep) * (1.0 - smoothstep(500.0, 1100.0, dc)) * (1.0 - fallf) * wave_k;
		vec3 d = vec3(0.0);
		for (int c = 0; c < wave_n; c++) { float lod = log2(max(spc * 2.0 / (wave_L[c] / wave_L.w), 1.0)); d += textureLod(wave_disp, vec3(wp0 / wave_L[c], float(c)), lod).xyz; }
		d *= fd; VERTEX += d; wpos += d; wH += d.y;
	}
}

void fragment() {
	float t = TIME;
	vec3 W = wpos;
	vec3 V = normalize((CAMERA_POSITION_WORLD + world_origin) - W);
	float dist = length((CAMERA_POSITION_WORLD + world_origin) - W);
	if (outf > 1.5 && dist > 500.0) discard;
	float hullF = 0.0;   // foam along the hulls under way
	if (is_sea && dist < 700.0) for (int i = 0; i < 4; i++) {
		if (hull_p[i].w < 0.5) continue; vec3 q = W - hull_p[i].xyz; if (dot(q.xz, q.xz) > 81.0) continue;
		float u = dot(q, hull_f[i].xyz), v2 = abs(dot(q, hull_s[i].xyz)), y = dot(q, cross(hull_s[i].xyz, hull_f[i].xyz)), hw = hull_half(u, y);
		if (v2 < hw - 0.03) discard;
		float off = hw > 0.0 ? v2 - hw : length(vec2(max(abs(u) - 6.2, 0.0), v2)), sp = clamp(hull_f[i].w / 8.0, 0.0, 1.0);
		hullF = max(hullF, (1.0 - smoothstep(0.1, 0.25 + 0.9 * sp * smoothstep(-6.0, 5.0, u), off)) * (0.35 + 0.65 * sp));
	}
	// depth: from the smooth ground height (decides where there is water); near the camera the depth buffer refines it where both agree
	float depthT = max(surf - groundH(W.xz), 0.0); if (brookf > 0.5) depthT = min(depthT, 0.7);
	vec2 ob = max(max(-W.xz, W.xz - world_size), 0.0); float od = max(ob.x, ob.y);
	if (od > 0.0) depthT = max(depthT, min(70.0, 40.0 + od * 0.03));                       // the open sea past the map's edge
	else if (is_sea && min(min(W.x, W.z), world_size - max(W.x, W.z)) < cell * 2.5) depthT = max(depthT, 30.0);
	float depth = depthT, touchF = 0.0;
	float zs = texture(depth_tex, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec3 ndc = vec3(SCREEN_UV, zs) * 2.0 - 1.0;
#else
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, zs);
#endif
	vec4 vp = INV_PROJECTION_MATRIX * vec4(ndc, 1.0); vp.xyz /= vp.w;
	if (zs > 0.0 && zs < 1.0) {
		vec3 Dr = -V;
		float db = max((length(vp.xyz) - length(VERTEX)) * max(-Dr.y, 0.02), 0.0);
		float nw = 1.0 - smoothstep(150.0, 400.0, dist);
		// something stands in the water right behind this spot (a quay, a hull, a rock): foam round it
		touchF = smoothstep(0.01, 0.05, db) * (1.0 - smoothstep(0.25, 0.95, db)) * smoothstep(0.5, 1.2, depthT) * nw * (is_sea ? 1.0 : 1.0 - fine_ground);   // (the coarse ground of a big world knows no river beds: every shallow would be white)
		float ag = 1.0 - smoothstep(1.0 + depthT * 0.6, 2.0 + depthT * 1.2, abs(db - depthT));
		ag = max(ag, fine_ground);   // big worlds: the coarse ground misses the fine detail, the depth buffer has the real ground
		depth = mix(depthT, db, max(nw * ag, fine_ground * (1.0 - smoothstep(1.0, 3.0, depthT))));   // (where the coarse ground knows of no bed, the real one at any distance)
	}
	else if (fine_ground > 0.5) depth = max(depth, brookf > 0.5 ? 0.9 : 1.5);   // no depth buffer (some renderers): the coarse ground takes a river bed for dry land, and all its water for a shoreline
	// the bottom's slope from the ground half a cell either way (screen derivatives of the bilinear height spiked at every texel
	// edge and drew a grid of dashed foam lines on deep water)
	float eh = cell * 0.5;
	float dsl = length(vec2(groundH(W.xz + vec2(eh, 0.0)) - groundH(W.xz - vec2(eh, 0.0)), groundH(W.xz + vec2(0.0, eh)) - groundH(W.xz - vec2(0.0, eh)))) / (2.0 * eh);
	if (fine_ground > 0.5) dsl = is_sea ? min(dsl, 0.3) : 0.3;   // (inlets, lakes and rivers of a big world have banks the coarse ground does not know; its steep cells made every shallow white)
	// flow: speed and direction; two phases of the ripple field dragged downstream, cross-faded
	float sp = length(flowv); vec2 fdir = sp > 1e-5 ? flowv / sp : vec2(0.0);
	float v = min(sp * 45.0, 3.0);
	float iceF = (is_sea ? 0.0 : weather2.x) * (1.0 - smoothstep(1.5, 3.0, v) * 0.8);   // winter: lakes freeze (fast water stays open)
	vec2 wd = sp > 0.002 ? fdir : normalize(wind);
	float tp = t * 0.17 + vnoise(W.xz * 0.021) * 1.3, pa = fract(tp), pb = fract(tp + 0.5), w1 = sin(pa * 3.14159); w1 *= w1;
	float ca = floor(tp), cb = floor(tp + 0.5);
	vec2 oa = fract(sin(vec2(ca * 12.9898 + 1.3, ca * 78.233 + 4.1)) * 43758.5453) * vec2(97.0, 61.0);
	vec2 ob2 = fract(sin(vec2(cb * 39.346 + 2.7, cb * 11.135 + 8.3)) * 43758.5453) * vec2(83.0, 59.0);
	vec2 off = fdir * v * 5.9;
	vec2 fw2 = fwidth(W.xz); float fp = max(fw2.x, fw2.y);
	float lostVar;
	vec2 g = rip(W.xz - off * pa + oa, t, wd, fp, lostVar) * w1 + rip(W.xz - off * pb + ob2, t, wd, fp, lostVar) * (1.0 - w1);
	// FFT waves (the web's lakes): slopes over the Jacobian at the undisplaced position; rivers keep their flowing ripples
	float lkw = wave_on > 0.5 ? (1.0 - smoothstep(0.002, 0.02, sp)) * (1.0 - fallf) * (1.0 - iceF) : 0.0, wf = 0.0;
	if (lkw > 0.0) {
		vec4 dv = vec4(0.0);
		for (int c = 0; c < wave_n; c++) { vec3 u = vec3(wp0 / wave_L[c], float(c)); dv += texture(wave_deriv, u); wf += texture(wave_disp, u).w * (c == 2 ? 0.5 : 1.0); }
		float sf = clamp(depth / 1.5, 0.0, 1.0) * wave_k;
		g = mix(g, vec2(dv.x / max(1.0 + dv.z * wave_k, 0.2), dv.y / max(1.0 + dv.w * wave_k, 0.2)) * sf + g * 0.25, lkw); wf *= sf;
	}
	// the swell's slope: its long waves are gentle (under 3 degrees), so they tilt the light over a whole hill of water. The three short,
	// steep sines before it drew broad bands in the sky's reflection that kept re-forming (the user's "sheen")
	g += sw.xy;
	g *= 1.0 - iceF * 0.97;
	vec3 N = normalize(vec3(-g.x, 1.0, -g.y));
	float th = depth / max(V.y, 0.12);
	// the water body: turquoise shallows to deep blue
	vec3 shallow = L(vec3(0.30, 0.66, 0.66)), deep = is_sea ? L(vec3(0.045, 0.155, 0.235)) : L(vec3(0.04, 0.18, 0.30));
	vec3 body = mix(shallow, deep, 1.0 - exp(-depth * 0.28));
	body = mix(body, mix(L(vec3(0.62, 0.82, 0.92)), L(vec3(0.32, 0.55, 0.70)), 1.0 - exp(-depth * 0.12)) * (1.0 - crack(W.xz * 0.35) * 0.3), iceF);
	vec2 wk = vec2(0.0); float shoalF = 0.0;   // (fish near the surface: dark water, less sky in it)
	if (is_sea && wake_c.z > 0.5) { vec2 wd2 = abs(W.xz - wake_c.xy); wk = texture(wake_tex, W.xz / 192.0).rg * (1.0 - smoothstep(84.0, 94.0, max(wd2.x, wd2.y))); body = mix(body, L(vec3(0.26, 0.58, 0.62)), wk.r * 0.45); }   // churned water is full of air
	if (is_sea && shoal.z > 0.01) {
		float sd = length(W.xz - shoal.xy);
		if (sd < shoal.w * 1.5) { sd += (vnoise(W.xz * 0.07 + t * 0.05) - 0.5) * shoal.w * 0.9; shoalF = shoal.z * (1.0 - smoothstep(shoal.w * 0.25, shoal.w * 0.95, sd)); body = mix(body, L(vec3(0.05, 0.17, 0.30)), shoalF); }
	}
	// reflection: the sky gradient (horizon → zenith), by Fresnel
	vec3 R = reflect(-V, N); R.y = abs(R.y);
	// Fresnel averaged over the slopes too fine to draw: some face the eye more, so distant water is no mirror
	float F = 0.02 + 0.98 * pow(1.0 - clamp(dot(N, V) + sqrt(lostVar) * 0.7, 0.0, 1.0), 5.0);
	F = mix(F, 0.25 + 0.75 * pow(1.0 - max(dot(N, V), 0.0), 4.0), iceF);   // ice reads as a mirror
	vec3 sky = mix(fog_col, mix(sky_horizon, sky_zenith, clamp(R.y * 1.6, 0.0, 1.0)), smoothstep(0.0, 0.25, R.y)) * (0.3 + 0.7 * day);
#ifdef SSR
	{
		vec3 nv = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz), rv = reflect(normalize(VERTEX), nv);
		if (rv.z < 0.0 && dist < 1500.0) { vec4 h = ssr_trace(VERTEX, rv, PROJECTION_MATRIX, INV_PROJECTION_MATRIX); sky = mix(sky, h.rgb, h.a * (1.0 - smoothstep(900.0, 1500.0, dist))); }
	}
#endif
	float a = clamp(mix(0.25, 1.0, 1.0 - exp(-th * 0.45)) + F * 0.6, 0.0, 1.0);
	// foam: shoreline lace (metres to the waterline), fast water and rapids, waterfalls, swell crests
	float n1 = vnoise((W.xz - off * pa + oa) * 0.8) * w1 + vnoise((W.xz - off * pb + ob2) * 0.8) * (1.0 - w1);
	n1 = 0.5 + (n1 - 0.5) / sqrt(w1 * w1 + (1.0 - w1) * (1.0 - w1));
	float lace = vnoise(W.xz * 1.9 + vec2(t * 0.23, -t * 0.17)) * 0.6 + vnoise(W.xz * 5.3 - vec2(t * 0.31, t * 0.2)) * 0.4;
	// metres to the waterline: the refined depth only right at the shore (its steps drew dashed foam lines out on deep water)
	float dsh = mix(depth, depthT, smoothstep(1.0, 3.0, depthT)) / max(dsl, 0.012);
	float fo = smoothstep(1.6, 0.3, dsh + (n1 - 0.5) * 0.8) * smoothstep(0.45, 0.7, lace) * 0.75 + smoothstep(0.35, 0.0, dsh) * 0.45;
	fo *= smoothstep(0.006, 0.03, dsl);   // on nearly level ground a film of water is no waterline: all of it turned white
	fo = max(fo, smoothstep(0.6, 0.95, n1 + v * 0.06 - 0.2) * smoothstep(1.2, 3.0, v) * 0.7);
	fo = max(fo, fallf * smoothstep(0.3, 0.7, n1) * 0.95);
	if (is_sea && depthT < 4.5 && dist < 900.0) {
		// (metres to the waterline from the ground averaged over two cells: the single cells' edges put corners in the lines)
		vec4 gh = vec4(groundH(W.xz + vec2(cell, 0.0)), groundH(W.xz - vec2(cell, 0.0)), groundH(W.xz + vec2(0.0, cell)), groundH(W.xz - vec2(0.0, cell)));
		float bsl = length(vec2(gh.x - gh.y, gh.z - gh.w)) / (2.0 * cell), dsh = max(surf - (dot(gh, vec4(0.125)) + (surf - depthT) * 0.5), 0.0) / max(bsl, 0.03); if (od > 0.0) dsh = 99.0;
		// surf: lines of foam roll in over the last 28 m (9 m apart, 7 s between two), each a white front with lace behind it and its own
		// strength along the beach; the last one runs up the sand and drains away
		float sk = clamp(0.35 + swell * 0.13, 0.0, 1.0), ph = dsh / 9.0 + t / 7.0 + vnoise(W.xz * 0.025) * 2.0, ln = floor(ph), f = ph - ln;
		float str = smoothstep(0.25, 0.6, vnoise(W.xz * 0.035 + ln * 7.3)), env = smoothstep(28.0, 7.0, dsh) * smoothstep(3.6, 1.6, depthT) * smoothstep(0.0, 1.5, dsh);
		float front = smoothstep(0.0, 0.05, f) * (1.0 - smoothstep(0.1, 0.26, f)), tail = (1.0 - f) * (1.0 - f) * smoothstep(0.5, 0.72, lace);
		fo = max(fo, (front * (0.55 + 0.45 * lace) + tail * 0.55) * str * env * sk * smoothstep(0.004, 0.02, bsl));
		float run = fract(t / 7.0 + vnoise(W.xz * 0.025) * 2.0), reach = 0.8 + 4.2 * sk * (1.0 - run) * (1.0 - run);
		fo = max(fo, smoothstep(reach, reach * 0.55, dsh + (n1 - 0.5) * 1.4) * smoothstep(0.35, 0.62, lace) * 0.8 * (1.0 - run * 0.6) * smoothstep(0.6, 0.3, depthT) * smoothstep(0.006, 0.03, bsl) * (fine_ground > 0.5 ? smoothstep(0.7, 0.3, depth) : 1.0));
	}
	if (is_sea && gale > 0.0) {
		// a gale blows the foam into long streaks down the wind
		vec2 wn = normalize(wind); vec2 sp2 = vec2(dot(wp0, wn), dot(wp0, vec2(-wn.y, wn.x)));
		fo = max(fo, gale * 0.5 * smoothstep(0.56, 0.8, vnoise(sp2 * vec2(0.035, 0.42) + 31.0) * 0.65 + vnoise(sp2 * vec2(0.16, 1.7)) * 0.35) * smoothstep(3.0, 9.0, depthT));
	}
	fo = max(fo, touchF * (0.45 + 0.55 * smoothstep(0.35, 0.6, lace)));
	fo = max(fo, hullF * (0.45 + 0.55 * smoothstep(0.35, 0.6, lace)));
	fo = max(fo, max(smoothstep(0.72 - wk.r * 0.62, 0.98 - wk.r * 0.62, lace) * smoothstep(0.02, 0.2, wk.r), smoothstep(0.7 - wk.g * 0.6, 0.9 - wk.g * 0.6, lace) * smoothstep(0.02, 0.15, wk.g)) * 0.95);
	fo *= 1.0 - smoothstep(250.0, 900.0, dist);
	wf += smoothstep(0.62, 0.92, sw.z) * clamp(swell / 8.0, 0.0, 0.75) * smoothstep(0.35, 0.75, vnoise(W.xz * 0.05 + t * 0.04));   // where the swell's crests meet
	if (lkw > 0.0) {   // whitecaps where the waves fold (the foam memory), broken up
		float pat = vnoise(wp0 * 0.9 + t * 0.05) * 0.6 + vnoise(wp0 * 2.7 - t * 0.07) * 0.4;
		fo = max(fo, smoothstep(0.0, 1.0, wf * foam_k - (1.0 - pat) * 0.7) * lkw);
	}
	fo = clamp(fo, 0.0, 1.0) * (1.0 - iceF);
	vec3 foamc = L(vec3(0.94, 0.96, 0.97));
	// out: the body is lit by Godot (sun with shadows + sky ambient) as albedo; the reflection is emitted
	ALBEDO = mix(body * (1.0 - F), foamc, fo * 0.85);
	EMISSION = sky * F * (1.0 - fo * 0.85) * (1.0 - shoalF * 0.3);
	crestK = clamp(wH * 0.7, 0.0, 1.0) * (1.0 - F) * 0.6 * lkw * (1.0 - fo);   // light through the crests (in light(): toward the sun)
	ALPHA = max(a, fo * 0.9);
	ROUGHNESS = 1.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
	vec3 nx = dFdx(N), ny = dFdy(N);
	glintVar = 0.0015 + 0.5 * (dot(nx, nx) + dot(ny, ny)) + lostVar;
	if (under > 0.5) {
		// from below: straight up a round window onto the sky (Snell), beyond it the surface mirrors the water; the waves break its edge up
		vec3 Nb = normalize(vec3(g.x * 0.8, -1.0, g.y * 0.8)); float c = max(dot(V, Nb), 0.0), sr = sqrt(1.0 - c * c) * 1.33, win = 1.0 - smoothstep(0.86, 1.04, sr);
		vec3 up = mix(sky_horizon, mix(sky_zenith, vec3(1.0), 0.25), smoothstep(0.55, 1.0, c)) * (0.12 + 0.88 * day) * vec3(0.62, 0.98, 1.0);
		float rim = smoothstep(0.75, 0.98, sr) * (1.0 - smoothstep(0.98, 1.12, sr));
		EMISSION = mix(under_col * (1.0 + 0.5 * clamp(g.x + g.y, -0.6, 0.6)), up * (0.85 + 0.6 * clamp(length(g), 0.0, 0.7)), win) + up * rim * 0.12 + foamc * (0.1 + 0.4 * day) * clamp(fo, 0.0, 1.0) * 0.3 * (0.3 + 0.7 * win);
		ALBEDO = vec3(0.0); ALPHA = 1.0; crestK = 0.0; NORMAL = -flatN;
	}
}

void light() {
	// the body: lit mostly as a flat surface, a little by the waves' own slopes so that they have a light and a dark side
	DIFFUSE_LIGHT += max(dot(normalize(mix(flatN, NORMAL, 0.4)), LIGHT), 0.0) * ATTENUATION * LIGHT_COLOR / PI * 0.55;
	float gl = under > 0.5 && !LIGHT_IS_DIRECTIONAL ? 0.0 : 1.0;   // seen from below: no glint of the submarine's own lights
	// sun glint (Beckmann lobe)
	float m2 = 2.0 * min(glintVar, 0.3) + 0.0003;
	vec3 H = normalize(LIGHT + VIEW);
	float NdH = max(dot(NORMAL, H), 1e-3), c2 = NdH * NdH;
	float D = exp(-(1.0 - c2) / (c2 * m2)) / (3.14159 * m2 * c2 * c2);
	float Fh = 0.02 + 0.98 * pow(1.0 - max(dot(VIEW, H), 0.0), 5.0);
	// light through the wave crests when looking toward the sun (the web's lakes)
	SPECULAR_LIGHT += vec3(0.0036, 0.11, 0.08) * LIGHT_COLOR * crestK * pow(clamp(dot(-VIEW, LIGHT), 0.0, 1.0), 3.0) * ATTENUATION * gl;
	SPECULAR_LIGHT += LIGHT_COLOR / PI * min(Fh * D / (4.0 * max(dot(NORMAL, VIEW), 0.05)), 60.0) * step(0.0, dot(NORMAL, LIGHT)) * ATTENUATION * gl;
}
