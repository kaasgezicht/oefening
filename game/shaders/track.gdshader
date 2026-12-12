// Track: ballast, sleepers, rails, masonry and tunnel lining in one material. Per vertex: COLOR.rgb base colour (as on screen),
// COLOR.a which material (0 ballast, .06 earth shoulder, .25 sleeper, .5 rail, .68 steel, .75 stone, .82 brick, .88 concrete,
// .94 timber, 1 tunnel lining); UV runs along the track (metres).
shader_type spatial;
global uniform vec3 world_origin;   // the floating origin: world = local + world_origin
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

varying vec3 wpos;
varying vec3 lpos;

vec3 L(vec3 c) { return c * c * (c * 0.31 + 0.69); }
float h21(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h21(i), h21(i + vec2(1, 0)), f.x), mix(h21(i + vec2(0, 1)), h21(i + vec2(1, 1)), f.x), f.y); }

void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz + world_origin; }

void fragment() {
	float m = COLOR.a; vec3 base = L(COLOR.rgb);
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	float dist = length(CAMERA_POSITION_WORLD + world_origin - wpos);
	float fade = 1.0 - smoothstep(30.0, 160.0, dist);   // fine detail fades with distance (no shimmer)
	vec3 c = vec3(0.5);
	float rough = 0.9;
	float spec = 0.3;
	if (m < 0.03) {   // ballast: stones of a few centimetres, lighter tops, darker gaps; a darker oil band down the middle
		vec2 p = wpos.xz * 14.0; vec2 cell = floor(p); vec2 f = fract(p) - 0.5;
		float r = h21(cell); float stone = smoothstep(0.5, 0.25, length(f + (vec2(h21(cell + 3.1), h21(cell + 7.7)) - 0.5) * 0.35));
		c = base * mix(1.0, (0.8 + 0.4 * r) * mix(0.78, 1.0, stone), fade);
		c *= 0.85 + 0.3 * vn(wpos.xz * 0.6);
		spec = 0.12;
	} else if (m < 0.12) {   // the earth shoulders: soil with a little grass toward the bottom (matches the terrain's fresh earth)
		float n = vn(wpos.xz * 1.3) * 0.6 + vn(wpos.xz * 5.0) * 0.4;
		c = mix(base * (0.85 + 0.3 * n), L(vec3(0.42, 0.55, 0.25)), smoothstep(0.5, 0.9, n) * 0.5);
		spec = 0.1; rough = 1.0;
	} else if (m < 0.37) {   // sleeper: creosoted timber with grain along its length
		float g = vn(vec2(UV.x * 40.0, wpos.y * 3.0 + h21(floor(wpos.xz)) * 9.0));
		c = base * (0.8 + 0.35 * g * fade) * (0.9 + 0.2 * h21(floor(wpos.xz * 1.6)));
		rough = 0.85;
	} else if (m < 0.62) {   // rail: polished running surface on top, rusty brown web and foot
		float top = smoothstep(0.92, 0.99, abs(wn.y));
		vec3 rust = base * (0.85 + 0.3 * vn(wpos.xz * 9.0));
		c = mix(rust, L(vec3(0.72, 0.72, 0.74)), top);
		rough = mix(0.75, 0.25, top); spec = mix(0.3, 0.9, top);
	} else if (m < 0.715) {   // painted steel: rivet rows along the edges, a little weathering streaking down
		float rv = step(0.8, fract(UV.x * 6.0)) * step(0.5, fract(wpos.y * 6.0 + 0.25));
		c = base * (0.9 + 0.15 * vn(wpos.xz * 2.0 + wpos.y) - 0.08 * rv * fade) * (0.92 + 0.12 * vn(vec2(wpos.x + wpos.z, wpos.y * 0.3) * 1.5));
		rough = 0.55; spec = 0.45;
	} else if (m < 0.785 || m > 0.97) {   // stone masonry / tunnel lining: coursed blocks with mortar joints and a tint per block
		vec2 q = vec2(UV.x * 1.6, (UV.y + wpos.y) * 2.6);
		float row = floor(q.y); q.x += h21(vec2(row, 1.0)) * 0.5 + mod(row, 2.0) * 0.5;
		vec2 b = floor(q), f = fract(q);
		float joint = smoothstep(0.0, 0.06, f.x) * smoothstep(1.0, 0.94, f.x) * smoothstep(0.0, 0.09, f.y) * smoothstep(1.0, 0.91, f.y);
		float tint = 0.82 + 0.3 * h21(b);
		c = base * mix(1.0, mix(0.55, tint, joint), fade) * (0.9 + 0.2 * vn(wpos.xz * 0.5 + wpos.y));
		if (m > 0.97) c *= 0.55;   // soot in the tunnel
	} else if (m < 0.85) {   // brick: small courses (75 mm), stretcher bond, light mortar
		vec2 q = vec2(UV.x * 4.4, (UV.y + wpos.y) * 13.0);
		float row = floor(q.y); q.x += mod(row, 2.0) * 0.5;
		vec2 b = floor(q), f = fract(q);
		float joint = smoothstep(0.0, 0.05, f.x) * smoothstep(1.0, 0.95, f.x) * smoothstep(0.0, 0.12, f.y) * smoothstep(1.0, 0.88, f.y);
		c = mix(L(vec3(0.78, 0.74, 0.66)), base * (0.8 + 0.35 * h21(b)), mix(1.0, joint, fade)) * (0.9 + 0.2 * vn(wpos.xz * 0.4 + wpos.y));
	} else if (m < 0.91) {   // concrete: shuttering board lines and soft stains
		float board = smoothstep(0.0, 0.04, fract(wpos.y * 3.3)) * 0.06;
		c = base * (0.88 + 0.16 * vn(wpos.xz * 0.8 + wpos.y * 0.7) + board * fade) * (0.95 + 0.1 * vn(vec2(wpos.x + wpos.z, wpos.y) * 4.0));
		rough = 0.95; spec = 0.2;
	} else {   // timber: grain along the member, a tint per piece
		float g = vn(vec2(UV.x * 30.0, (wpos.y + wpos.x + wpos.z) * 2.0));
		c = base * (0.78 + 0.35 * g * fade) * (0.85 + 0.3 * h21(floor(wpos.xz * 0.5 + wpos.y)));
		rough = 0.9;
	}
	ALBEDO = c; ROUGHNESS = rough; SPECULAR = spec;   // no METALLIC: written from a variable it turned everything sky-blue (software Vulkan)
	if (dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;   // thin double-sided parts: light the side that is seen
}
