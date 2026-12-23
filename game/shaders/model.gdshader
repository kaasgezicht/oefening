// Models made in Blender (art/): colour × baked ambient occlusion live in the vertex colours (linear). The colour's alpha
// holds the surface material (art/lib/kit.py MATS: alpha (k + 0.5) / 16; 1 = plain colour): 1 brick, 2 shingles (slate palette), 3 dressed
// stone, 4 wood, 5 clay tile, 6 paving, 7 painted iron, 8 glass, 9 plaster. Their detail (courses, joints, grain) comes from one
// tiling texture array made by art/textures.py (layer k − 1: RG slope of the surface, B brightness × 0.5, A joint mask), laid on
// by the model-space position, so the meshes stay light and the GPU only does one lookup (mipmaps keep it calm far away).
// Per instance (MultiMesh INSTANCE_CUSTOM): x = random 0..1, y = wind sway (trees),
// z = colour shift of the leaves (-0.3..0.3: bluer and darker … yellower and lighter), w = 1 for broad-leaved trees and bushes
// (golden/red in autumn, bare in winter). Globals (project.godot): season = spring, summer, autumn, winter weights; weather = rain,
// snow, wet, snow cover (WeatherView sets them).
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx;
uniform float rim = 0.18;
uniform float snow_k = 1.0;   // 0: no snow on it (the submarine)
uniform float lit = 0.0;      // glass lit from inside (its lamps and windows)
global uniform vec4 season;
global uniform vec4 weather;
global uniform sampler2D cloud_shadow : filter_linear;
global uniform vec4 cloud_map;   // the clouds' shadow map: x0, z0, size, strength (Clouds.cs)
global uniform vec3 world_origin;   // the floating origin: world = local + world_origin
varying float decid;
uniform sampler2DArray surf : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
varying float leafy;
varying float tintk;
varying float rnd;
varying vec3 op;              // model-space position and normal (the patterns stay on the model)
varying vec3 on;
varying flat int mid;

const float SLOPE = 0.6;      // art/textures.py SLOPE
// tile size (m) per material 1..9, as in art/textures.py TILE
const float TILE[9] = float[](2.4, 1.6, 1.44, 2.0, 1.0, 1.8, 1.0, 1.0, 2.0);

// the pattern's surface coordinates (m): along the wall and up it; on roofs up the slope; on flat tops x/z
vec2 surfq(int m, vec3 p, vec3 n) {
	vec2 t = normalize(vec2(-n.z, n.x) + vec2(1e-4, 0.0));
	float along = dot(p.xz, t);
	if ((m == 2 || m == 5) && abs(n.y) < 0.97) { vec3 up = normalize(vec3(0.0, 1.0, 0.0) - n * n.y); return vec2(along, dot(p, up)); }
	if (abs(n.y) > 0.7) return p.xz;
	return vec2(along, p.y);
}

void vertex() {
	vec4 ic = INSTANCE_CUSTOM;
	tintk = ic.z; rnd = ic.x;
	mid = COLOR.a > 0.99 ? 0 : int(COLOR.a * 16.0);
	leafy = mid == 0 ? step(COLOR.r * 1.25, COLOR.g) * step(COLOR.b * 1.4, COLOR.g) : 0.0;
	decid = ic.w;
	// winter: the broad-leaved trees drop their leaves (the leaf vertices shrink into the crown's base, out of sight), each tree a little sooner or later
	if (leafy > 0.5 && ic.w > 0.5) { float bare = clamp(season.w * 1.3 - 0.15 + (ic.x - 0.5) * 0.2, 0.0, 1.0); VERTEX = mix(VERTEX, vec3(0.0, VERTEX.y * 0.35, 0.0), bare); VERTEX *= 1.0 - bare * 0.999; }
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
	// seasons on the leaves: fresh in spring, gold, orange and red in autumn (broad-leaved trees, each its own), dull in winter
	if (leafy > 0.5) {
		vec3 au = rnd < 0.33 ? vec3(0.95, 0.62, 0.16) : rnd < 0.66 ? vec3(0.88, 0.38, 0.12) : vec3(0.78, 0.22, 0.10);
		c = mix(c, c * vec3(1.08, 1.12, 0.92), season.x * 0.6);
		c = mix(c, au * dot(c, vec3(0.3, 0.6, 0.1)) * 2.2, season.z * decid * 0.85);
		c = mix(c, c * vec3(0.8, 0.85, 0.9), season.w * (1.0 - decid) * 0.5);
	}
	float rough = mix(0.78, 0.9, leafy), spec = 0.35;
	// snow settles on the tops (roofs, branches, platforms); rain makes everything a little darker and shinier
	vec3 wn = normalize((MODEL_MATRIX * vec4(on, 0.0)).xyz);
	float snowOn = smoothstep(0.45, 0.8, wn.y) * clamp(weather.w * 1.6 - 0.2, 0.0, 1.0) * snow_k;
	if (mid > 0) {
		int m = min(mid, 9);
		vec2 q = surfq(m, op, normalize(on));
		vec4 tx = texture(surf, vec3(q / TILE[m - 1], float(m - 1)));
		// colour: brightness from the texture, joints in a mortar colour (light for brick, darker gaps for the rest)
		vec3 base = COLOR.rgb * tx.b * 2.0;
		vec3 jc = m == 1 ? COLOR.rgb * vec3(1.45, 1.55, 1.6) : COLOR.rgb * 0.62;
		c = mix(base, jc, tx.a * (m == 2 ? 0.8 : 1.0));
		// bump: the texture's slopes along the tangents found from the screen-space change of the view position and of q
		vec3 dp1 = dFdx(VERTEX), dp2 = dFdy(VERTEX); vec2 du1 = dFdx(q), du2 = dFdy(q);
		vec3 N = normalize(NORMAL); vec3 p2 = cross(dp2, N), p1 = cross(N, dp1);
		vec3 T = p2 * du1.x + p1 * du2.x, B = p2 * du1.y + p1 * du2.y;
		float iv = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-12)); T *= iv; B *= iv;
		vec2 g = (tx.rg * 2.0 - 1.0) * SLOPE;
		NORMAL = normalize(N - (T * g.x + B * g.y) * 1.2);
		if (m == 7) { rough = 0.45; spec = 0.5; }
		else if (m == 8) { rough = 0.12; spec = 0.65; }
		else if (m == 2) { rough = 0.72; }   // shingles
	}
	c *= 1.0 - weather.z * 0.18 * (1.0 - snowOn); rough = mix(rough, rough * 0.6, weather.z * (1.0 - leafy));
	c = mix(c, vec3(0.93, 0.94, 0.96), snowOn); rough = mix(rough, 0.6, snowOn);
	{ vec3 wp = (MODEL_MATRIX * vec4(op, 1.0)).xyz + world_origin; c *= 1.0 - texture(cloud_shadow, (wp.xz - cloud_map.xy) / cloud_map.z).r * cloud_map.w; }
	ALBEDO = c;
	ROUGHNESS = rough;
	SPECULAR = spec;
	float r = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * r * rim + (mid == 8 ? vec3(0.62, 0.38, 0.15) * lit : vec3(0.0));
	BACKLIGHT = vec3(0.35, 0.45, 0.2) * leafy;
}
