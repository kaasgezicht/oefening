// Models made in Blender (art/): colour × baked ambient occlusion live in the vertex colours (linear). The colour's alpha
// holds the surface material (art/lib/kit.py MATS: alpha (k + 0.5) / 16; 1 = plain colour): 1 brick, 2 slate, 3 dressed
// stone, 4 wood, 5 clay tile, 6 paving, 7 painted iron, 8 glass, 9 plaster. Their detail (courses, joints, grain) and its
// bumps are drawn here from the model-space position, after the web version's house-kit shaders, so the meshes stay light.
// Per instance (MultiMesh INSTANCE_CUSTOM): x = random 0..1, y = wind sway (trees),
// z = colour shift of the leaves (-0.3..0.3: bluer and darker … yellower and lighter), w = unused.
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx;
uniform float rim = 0.18;
varying float leafy;
varying float tintk;
varying float rnd;
varying vec3 op;              // model-space position and normal (the patterns stay on the model)
varying vec3 on;
varying flat int mid;

float h2(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h2(i), h2(i + vec2(1.0, 0.0)), f.x), mix(h2(i + vec2(0.0, 1.0)), h2(i + vec2(1.0, 1.0)), f.x), f.y); }
float fbm(vec2 p) { float s = 0.0, a = 0.5; for (int i = 0; i < 3; i++) { s += a * vn(p); p = p * 2.03 + vec2(1.7, 9.2); a *= 0.5; } return s / 0.875; }

// the pattern's surface coordinates (m): along the wall and up it; on roofs up the slope; on flat tops x/z
vec2 surf(int m, vec3 p, vec3 n) {
	vec2 t = normalize(vec2(-n.z, n.x) + vec2(1e-4, 0.0));
	float along = dot(p.xz, t);
	if ((m == 2 || m == 5) && abs(n.y) < 0.97) { vec3 up = normalize(vec3(0.0, 1.0, 0.0) - n * n.y); return vec2(along, dot(p, up)); }
	if (abs(n.y) > 0.7) return p.xz;
	return vec2(along, p.y);
}
// height (m, for the bump) and colour of each material at q; base colour c
float hgt(int m, vec2 q) {
	if (m == 1) { float r = floor(q.y / 0.10), f = fract(q.y / 0.10), s = fract(q.x / 0.30 + r * 0.5);
		float jw = min(min(f, 1.0 - f) * 0.10 - 0.0055, min(s, 1.0 - s) * 0.30 - 0.006); return smoothstep(0.0, 0.006, jw) * 0.005; }
	if (m == 2) { float r = q.y / 0.28, f = fract(r), s = fract(q.x / 0.4 + floor(r) * 0.5); return (1.0 - f) * 0.008 - (s < 0.04 ? 0.003 : 0.0); }
	if (m == 3) { float r = floor(q.y / 0.36), f = fract(q.y / 0.36), s = fract(q.x / (0.36 + 0.24 * h2(vec2(r, 3.0))) + h2(vec2(r, 1.0)));
		float e = min(min(f, 1.0 - f) * 0.36, min(s, 1.0 - s) * 0.3); return sqrt(clamp(e / 0.05, 0.0, 1.0)) * 0.012 + vn(q * 9.0) * 0.003; }
	if (m == 4) return (vn(vec2(q.x * 1.6, q.y * 40.0)) - 0.5) * 0.002;
	if (m == 5) return vn(q * 7.0) * 0.003;
	if (m == 6) { vec2 g = q / vec2(0.6, 0.45); g.x += floor(g.y) * 0.5; vec2 f = fract(g); float e = min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y) * 0.45);
		return smoothstep(0.0, 0.012, e) * 0.004 + vn(q * 6.0) * 0.002; }
	if (m == 9) return vn(q * 5.0) * 0.003;
	return 0.0;
}
vec3 albedo(int m, vec2 q, vec3 c, float far) {
	vec3 k = c;
	if (m == 1) { float r = floor(q.y / 0.10), f = fract(q.y / 0.10), s = q.x / 0.30 + r * 0.5, fs = fract(s), id = h2(vec2(r, floor(s)));
		float jw = min(min(f, 1.0 - f) * 0.10 - 0.0055, min(fs, 1.0 - fs) * 0.30 - 0.006);
		k = c * (0.8 + 0.42 * id); k = mix(k, k * vec3(0.78, 0.68, 0.76), step(0.88, id)); k *= 0.9 + 0.18 * vn(q * 5.0);
		k = mix(c * vec3(1.45, 1.55, 1.6), k, smoothstep(0.0, 0.004, jw)); return mix(k, c * 1.05, far); }
	if (m == 2) { float r = floor(q.y / 0.28), s = q.x / 0.4 + r * 0.5, id = h2(vec2(r, floor(s)));
		k = c * (0.82 + 0.34 * id); k *= fract(s) < 0.04 ? 0.55 : 1.0; k *= fract(q.y / 0.28) < 0.08 ? 0.7 : 1.0; return mix(k, c * 0.95, far); }
	if (m == 3) { float r = floor(q.y / 0.36), f = fract(q.y / 0.36), s = q.x / (0.36 + 0.24 * h2(vec2(r, 3.0))) + h2(vec2(r, 1.0)), id = h2(vec2(r, floor(s)));
		k = c * (0.86 + 0.24 * id) * (0.9 + 0.2 * fbm(q * 4.0)); k = (f < 0.05 || fract(s) < 0.03) ? c * 0.72 : k; return mix(k, c * 0.97, far); }
	if (m == 4) { float g = vn(vec2(q.x * 1.6, q.y * 40.0)), fi = vn(vec2(q.x * 6.0, q.y * 140.0)); return mix(c * (0.78 + 0.32 * g + 0.08 * fi), c, far); }
	if (m == 5) return c * (0.86 + 0.24 * fbm(q * 6.0));
	if (m == 6) { vec2 g = q / vec2(0.6, 0.45); g.x += floor(g.y) * 0.5; vec2 f = fract(g); float id = h2(floor(g));
		k = c * (0.84 + 0.28 * id) * (0.9 + 0.16 * vn(q * 8.0)); k = (f.x < 0.03 || f.y < 0.04) ? c * 0.62 : k; return mix(k, c * 0.95, far); }
	if (m == 7) return c * (0.92 + 0.12 * vn(q * 20.0));
	if (m == 9) return c * (0.9 + 0.16 * fbm(q * 3.0));
	return c;
}

void vertex() {
	vec4 ic = INSTANCE_CUSTOM;
	tintk = ic.z; rnd = ic.x;
	mid = COLOR.a > 0.99 ? 0 : int(COLOR.a * 16.0);
	leafy = mid == 0 ? step(COLOR.r * 1.25, COLOR.g) * step(COLOR.b * 1.4, COLOR.g) : 0.0;
	op = VERTEX; on = NORMAL;
	if (ic.y > 0.0) {
		float h = max(VERTEX.y - 1.2, 0.0);
		float t = TIME * 1.1 + ic.x * 40.0;
		float s = (sin(t) + 0.4 * sin(t * 2.3 + VERTEX.x)) * 0.025 * ic.y * h;
		VERTEX.x += s; VERTEX.z += 0.6 * s * cos(t * 0.7);
	}
}
void fragment() {
	float k = tintk + (rnd - 0.5) * 0.2;
	vec3 c = COLOR.rgb * mix(vec3(1.0), vec3(1.0 + 0.45 * k, 1.0 + 0.2 * k, 1.0 - 0.4 * k), leafy) * (1.0 + (rnd - 0.5) * 0.16);
	float rough = mix(0.78, 0.9, leafy), spec = 0.35;
	if (mid > 0) {
		vec3 n = normalize(on); vec2 q = surf(mid, op, n);
		float dist = length(VERTEX);
		float far = clamp(length(fwidth(q)) * 7.0, 0.0, 1.0);            // the pattern melts into its average where it would shimmer
		c = albedo(mid, q, COLOR.rgb, far);
		float bump = smoothstep(80.0, 30.0, dist) * (1.0 - far);
		if (bump > 0.0 && mid != 7 && mid != 8) {
			// bump from the pattern's height: tangents from the screen-space change of the view position and of q
			vec3 dp1 = dFdx(VERTEX), dp2 = dFdy(VERTEX); vec2 du1 = dFdx(q), du2 = dFdy(q);
			vec3 N = normalize(NORMAL); vec3 p2 = cross(dp2, N), p1 = cross(N, dp1);
			vec3 T = p2 * du1.x + p1 * du2.x, B = p2 * du1.y + p1 * du2.y;
			float iv = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-12)); T *= iv; B *= iv;
			float e = 0.0025, h0 = hgt(mid, q);
			float hx = (hgt(mid, q + vec2(e, 0.0)) - h0) / e, hy = (hgt(mid, q + vec2(0.0, e)) - h0) / e;
			NORMAL = normalize(N - (T * hx + B * hy) * 1.2 * bump);
		}
		if (mid == 7) { rough = 0.45; spec = 0.5; }
		else if (mid == 8) { rough = 0.12; spec = 0.65; }
		else if (mid == 2) { rough = 0.6; }
	}
	ALBEDO = c;
	ROUGHNESS = rough;
	SPECULAR = spec;
	float r = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * r * rim;
	BACKLIGHT = vec3(0.35, 0.45, 0.2) * leafy;
}
