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
uniform float cell = 8.0;
uniform float swell = 0.0;
uniform bool is_sea = false;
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
varying vec3 sw;         // swell slope x, z and crest 0..1
varying float glintVar;  // normal variation inside the pixel (fragment → light)
varying vec3 flatN;      // straight up, in view space (the body is lit as a flat surface)

vec3 L(vec3 c) { return c * c * (c * 0.31 + 0.69); }   // colours written as on screen → linear (the web version's L())
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
// ripples: five wave trains around the wind (or flow) direction, slope only
// fp: the pixel's footprint on the water (m); waves shorter than about 11 pixels fade out instead of aliasing into moiré or shimmer
vec2 rip(vec2 p, float t, vec2 wd, float fp) {
	vec2 g = vec2(0.0);
	for (int i = 0; i < 5; i++) {
		float fi = float(i), an = atan(wd.y, wd.x) + (fi - 2.0) * 0.55 + sin(fi * 3.7) * 0.3, k = 0.55 * pow(1.62, fi), am = 0.11 / pow(1.75, fi);
		vec2 d = vec2(cos(an), sin(an));
		float aa = 1.0 - smoothstep(0.12, 0.55, k * fp);   // gone before a wave is ~11 pixels long (finer ones shimmer in the Fresnel reflection)
		g += d * k * am * aa * cos(dot(d, p) * k - t * sqrt(9.8 * k) * 0.6 + fi * 1.7);
	}
	return g;
}
// one swell wave: height and its slope (d/dx, d/dz)
vec3 wave(vec2 p, vec2 dir, float len, float amp, float t) {
	float k = 6.2831 / len, c = sqrt(9.8 / k), f = k * (dot(dir, p) - c * t);
	return vec3(amp * sin(f), amp * k * dir.x * cos(f), amp * k * dir.y * cos(f));
}
float groundH(vec2 xz) { return texture(height_tex, xz / world_size).r; }

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	surf = wpos.y;
	flowv = is_sea ? vec2(0.0) : (COLOR.rg * 2.0 - 1.0) / flow_scale;
	fallf = is_sea ? 0.0 : COLOR.b;
	sw = vec3(0.0);
	if (swell > 0.0) {
		float fade = 1.0 - smoothstep(2500.0, 9000.0, length(wpos.xz - CAMERA_POSITION_WORLD.xz));
		vec3 w = wave(wpos.xz, normalize(vec2(1.0, 0.35)), 90.0, swell * 0.9, TIME)
			+ wave(wpos.xz, normalize(vec2(0.6, -1.0)), 47.0, swell * 0.45, TIME * 1.1)
			+ wave(wpos.xz, normalize(vec2(-0.3, 1.0)), 23.0, swell * 0.2, TIME * 1.2);
		w *= fade;
		VERTEX.y += w.x; wpos.y += w.x;
		sw = vec3(w.y, w.z, clamp(w.x / (swell * 1.55) * 0.5 + 0.5, 0.0, 1.0));
	}
	flatN = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
}

void fragment() {
	float t = TIME;
	vec3 W = wpos;
	vec3 V = normalize(CAMERA_POSITION_WORLD - W);
	float dist = length(CAMERA_POSITION_WORLD - W);
	// depth: from the smooth ground height (decides where there is water); near the camera the depth buffer refines it where both agree
	float depthT = max(surf - groundH(W.xz), 0.0);
	vec2 ob = max(max(-W.xz, W.xz - world_size), 0.0); float od = max(ob.x, ob.y);
	if (od > 0.0) depthT = max(depthT, min(70.0, 40.0 + od * 0.03));                       // the open sea past the map's edge
	else if (is_sea && min(min(W.x, W.z), world_size - max(W.x, W.z)) < cell * 2.5) depthT = max(depthT, 30.0);
	float depth = depthT;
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
		float ag = 1.0 - smoothstep(1.0 + depthT * 0.6, 2.0 + depthT * 1.2, abs(db - depthT));
		depth = mix(depthT, db, nw * ag);
	}
	float dsl = length(vec2(dFdx(depthT), dFdy(depthT))) / max(length(vec2(length(dFdx(W.xz)), length(dFdy(W.xz)))), 1e-3);
	// flow: speed and direction; two phases of the ripple field dragged downstream, cross-faded
	float sp = length(flowv); vec2 fdir = sp > 1e-5 ? flowv / sp : vec2(0.0);
	float v = min(sp * 45.0, 3.0);
	vec2 wd = sp > 0.002 ? fdir : normalize(wind);
	float tp = t * 0.17 + vnoise(W.xz * 0.021) * 1.3, pa = fract(tp), pb = fract(tp + 0.5), w1 = sin(pa * 3.14159); w1 *= w1;
	float ca = floor(tp), cb = floor(tp + 0.5);
	vec2 oa = fract(sin(vec2(ca * 12.9898 + 1.3, ca * 78.233 + 4.1)) * 43758.5453) * vec2(97.0, 61.0);
	vec2 ob2 = fract(sin(vec2(cb * 39.346 + 2.7, cb * 11.135 + 8.3)) * 43758.5453) * vec2(83.0, 59.0);
	vec2 off = fdir * v * 5.9;
	vec2 fw2 = fwidth(W.xz); float fp = max(fw2.x, fw2.y);
	vec2 g = rip(W.xz - off * pa + oa, t, wd, fp) * w1 + rip(W.xz - off * pb + ob2, t, wd, fp) * (1.0 - w1);
	g += sw.xy;
	vec3 N = normalize(vec3(-g.x, 1.0, -g.y));
	float th = depth / max(V.y, 0.12);
	// the water body: turquoise shallows to deep blue
	vec3 shallow = L(vec3(0.30, 0.66, 0.66)), deep = L(vec3(0.04, 0.18, 0.30));
	vec3 body = mix(shallow, deep, 1.0 - exp(-depth * 0.28));
	// reflection: the sky gradient (horizon → zenith), by Fresnel
	vec3 R = reflect(-V, N); R.y = abs(R.y);
	float F = 0.02 + 0.98 * pow(1.0 - max(dot(N, V), 0.0), 5.0);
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
	float dsh = depth / max(dsl, 0.012);
	float fo = smoothstep(1.6, 0.3, dsh + (n1 - 0.5) * 0.8) * smoothstep(0.45, 0.7, lace) * 0.75 + smoothstep(0.35, 0.0, dsh) * 0.45;
	fo = max(fo, smoothstep(0.6, 0.95, n1 + v * 0.06 - 0.2) * smoothstep(1.2, 3.0, v) * 0.7);
	fo = max(fo, fallf * smoothstep(0.3, 0.7, n1) * 0.95);
	fo = max(fo, smoothstep(0.7, 0.95, sw.z) * clamp(swell / 8.0, 0.0, 0.6) * smoothstep(0.45, 0.75, vnoise(W.xz * 0.05 + t * 0.04)) * smoothstep(0.4, 0.75, lace));   // whitecaps
	fo *= 1.0 - smoothstep(250.0, 900.0, dist);
	fo = clamp(fo, 0.0, 1.0);
	vec3 foamc = L(vec3(0.94, 0.96, 0.97));
	// out: the body is lit by Godot (sun with shadows + sky ambient) as albedo; the reflection is emitted
	ALBEDO = mix(body * (1.0 - F), foamc, fo * 0.85);
	EMISSION = sky * F * (1.0 - fo * 0.85);
	ALPHA = max(a, fo * 0.9);
	ROUGHNESS = 1.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
	vec3 nx = dFdx(N), ny = dFdy(N);
	glintVar = 0.0015 + 0.5 * (dot(nx, nx) + dot(ny, ny));
}

void light() {
	// the body: lit as a flat surface (ripples don't shade the water's colour, only its reflections)
	DIFFUSE_LIGHT += max(dot(flatN, LIGHT), 0.0) * ATTENUATION * LIGHT_COLOR / PI * 0.55;
	// sun glint (Beckmann lobe)
	float m2 = 2.0 * min(glintVar, 0.3) + 0.0003;
	vec3 H = normalize(LIGHT + VIEW);
	float NdH = max(dot(NORMAL, H), 1e-3), c2 = NdH * NdH;
	float D = exp(-(1.0 - c2) / (c2 * m2)) / (3.14159 * m2 * c2 * c2);
	float Fh = 0.02 + 0.98 * pow(1.0 - max(dot(VIEW, H), 0.0), 5.0);
	SPECULAR_LIGHT += LIGHT_COLOR / PI * min(Fh * D / (4.0 * max(dot(NORMAL, VIEW), 0.05)), 60.0) * step(0.0, dot(NORMAL, LIGHT)) * ATTENUATION;
}
