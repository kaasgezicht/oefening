
uniform sampler2D map_tex : filter_linear, repeat_disable;     // wetness, sediment, shore, forest
uniform sampler2D water_tex : filter_linear, repeat_disable;   // water surface, presence
uniform sampler2D mtn_tex : filter_linear, repeat_disable;     // mountain mask
uniform sampler2D nrm_tex : filter_linear_mipmap, repeat_disable; // ground normal x, z
uniform sampler2DArray hts : filter_linear, repeat_disable;  // per terrain node: heights (35 × 35, a border of one all round)
uniform sampler2DArray msk : filter_linear, repeat_disable;  // per terrain node: track bed and its cut/fill slopes
uniform sampler2DArray cov : filter_linear, repeat_disable;  // per terrain node, big worlds made in regions: wetness and depth of the water, sediment, shore, forest (LandCover.Map)
uniform float coarse_cs = 8.0;
uniform float half_cell = 2.0;                                // node grids sit on the fine cells' centres (where the ground's values are)                                // the coarse map's cell (its normals are used where nodes are coarser)
instance uniform vec4 node;    // x0, z0, size, texture layer
#ifdef OPEN
// the tunnel mouths in this node: x, z, height of the roof, heading out of the tunnel; then how far left, right, out and in (TerrainView.Openings; the same rule as Portal.Open)
instance uniform vec4 pa0; instance uniform vec4 pa1; instance uniform vec4 pa2; instance uniform vec4 pa3; instance uniform vec4 pa4; instance uniform vec4 pa5;
instance uniform vec4 pb0; instance uniform vec4 pb1; instance uniform vec4 pb2; instance uniform vec4 pb3; instance uniform vec4 pb4; instance uniform vec4 pb5;
bool open_at(vec4 a, vec4 b, vec3 p) {
	if (b.w <= 0.0) return false;
	vec2 o = vec2(cos(a.w), sin(a.w)), d = p.xz - a.xy; float la = d.y * o.x - d.x * o.y, f = dot(d, o);
	return la > -b.x && la < b.y && f < b.z && f > -b.w && (f > 0.0 || p.y < a.z);
}
#endif
instance uniform vec2 morph;   // distance where the node starts and ends turning into its parent's grid
global uniform vec3 world_origin;
uniform sampler2D detail_tex : filter_linear_mipmap, repeat_enable;
uniform float world_size = 8192.0;
uniform float sea_level = -1000.0;
uniform float tide = 0.0;       // the sea now, above or below sea_level (Coast.Tide)
uniform float tide_amp = 0.0;   // high water above sea_level; 0 without tides
uniform float snow_height = 900.0;
uniform float tree_height = 400.0;   // where the woods end
uniform float fine_land = 0.0;   // 1: a big world made in regions (its map of shores is coarse: cliffs are not sand)
uniform float caustics = 0.0;   // light patterns on the sea floor; only while the eye is under water (UnderView)
global uniform vec4 season;    // spring, summer, autumn, winter weights (WeatherView)
global uniform vec4 weather;   // rain, snow, wet, snow cover
global uniform sampler2D cloud_shadow : filter_linear;
global uniform vec4 cloud_map;   // the clouds' shadow map: x0, z0, size, strength (Clouds.cs)

varying vec3 wpos;

// the node's height at grid point g (0..32; fractions read between texels)
float hgt(vec2 g) { return texture(hts, vec3((g + 1.5) / 35.0, node.w)).r; }

void vertex() {
	// the node's grid (x, z in 0..32; y = 1 on the skirts), turned into its parent's grid toward the end of its range (CDLOD morph)
	vec2 g = VERTEX.xz; float sp = node.z / 32.0;
	vec2 wp = node.xy + half_cell + g * sp; float h = hgt(g);
	// (the player's camera, in the shadow pass too: there CAMERA_POSITION_WORLD is the light, the ground turned into its coarser grid and threw shadows on itself)
	float d = distance(MAIN_CAM_INV_VIEW_MATRIX[3].xyz + world_origin, vec3(wp.x, h, wp.y));
	float m = clamp((d - morph.x) / max(morph.y - morph.x, 1.0), 0.0, 1.0);
	g -= fract(g * 0.5) * 2.0 * m;
	wp = node.xy + half_cell + g * sp; h = hgt(g) - VERTEX.y * sp * 2.0;
	wpos = vec3(wp.x, h, wp.y);
	VERTEX = wpos;   // the node sits under the shifted world node: its model space is world space
	// the real slope normal (the fragment's own is finer): the shadow's normal-offset bias pushes along it, so slopes
	// no longer shadow themselves in stripes (acne) when it pointed straight up
	NORMAL = normalize(vec3(hgt(g - vec2(1.0, 0.0)) - hgt(g + vec2(1.0, 0.0)), 2.0 * sp, hgt(g - vec2(0.0, 1.0)) - hgt(g + vec2(0.0, 1.0))));
}

vec3 srgb(vec3 c) { return c * c * (c * 0.31 + 0.69); }   // palette written as on screen → linear (as the web version's L())

float dn(vec2 p) { return texture(detail_tex, p).r; }
float hash12(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }

void fragment() {
#ifdef OPEN
	if (open_at(pa0, pb0, wpos) || open_at(pa1, pb1, wpos) || open_at(pa2, pb2, wpos) || open_at(pa3, pb3, wpos) || open_at(pa4, pb4, wpos) || open_at(pa5, pb5, wpos)) discard;
#endif
	vec2 uv = wpos.xz / world_size;
	vec4 m = texture(map_tex, uv);
	float mtn = texture(mtn_tex, uv).r;
	vec2 wt = texture(water_tex, uv).rg;
	wt.x += tide * step(-900.0, sea_level) * (1.0 - smoothstep(0.0, 2.5, wt.x - sea_level));   // the sea and the river mouths go up and down
	// the normal: from the node's own heights where they are finer than the coarse map, else from the coarse map's normals
	float sp = node.z / 32.0; vec2 gg = (wpos.xz - node.xy - half_cell) / sp;
	vec3 nn0 = normalize(vec3(hgt(gg - vec2(1.0, 0.0)) - hgt(gg + vec2(1.0, 0.0)), 2.0 * sp, hgt(gg - vec2(0.0, 1.0)) - hgt(gg + vec2(0.0, 1.0))));
	if (fine_land > 0.5) {
		// near: the node's own map; nodes with points 32 m apart turn into the coarse map as they turn into their parent
		float cd = distance(CAMERA_POSITION_WORLD + world_origin, wpos), far = sp > 48.0 ? 1.0 : sp > 24.0 ? clamp((cd - morph.x) / max(morph.y - morph.x, 1.0), 0.0, 1.0) : 0.0;
		vec4 f = texture(cov, vec3((gg + 1.5) / 35.0, node.w)); vec2 fw = vec2(wpos.y + max(f.r * 2.0 - 1.0, 0.0) * 12.0, step(0.502, f.r)); f.r = min(f.r * 2.0, 1.0);
		if (far < 1.0) { m = mix(f, m, far); wt = far > 0.5 ? wt : fw; }
	}
	float wet = m.r, sed = m.g, shore = m.b, forest = m.a;
	vec2 nxz = texture(nrm_tex, uv).rg * 2.0 - 1.0;
	vec3 nc = normalize(vec3(nxz.x, sqrt(max(1.0 - dot(nxz, nxz), 0.0)), nxz.y));
	vec3 n = normalize(mix(nn0, nc, smoothstep(coarse_cs, coarse_cs * 2.0, sp)));
	float slope = 1.0 - n.y;
	float dist = length(CAMERA_POSITION_WORLD + world_origin - wpos);
	// detail noise at three scales, faded with distance so far ground stays calm
	float fine0 = dn(wpos.xz / 9.0);
	float fine = mix(fine0, 0.5, smoothstep(60.0, 220.0, dist));
	float mid = dn(wpos.xz / 70.0);
	float big = dn(wpos.xz / 600.0);
	// grass: warm yellow-green to cool green in patches; wet = lusher, darker
	vec3 g1 = srgb(vec3(0.52, 0.70, 0.26)), g2 = srgb(vec3(0.36, 0.60, 0.22)), g3 = srgb(vec3(0.62, 0.70, 0.30));
	vec3 grass = mix(g1, g2, smoothstep(0.35, 0.7, big));
	grass = mix(grass, g3, smoothstep(0.55, 0.8, mid) * 0.5);
	grass = mix(grass, srgb(vec3(0.28, 0.50, 0.20)), wet * 0.45);
	grass *= 0.9 + 0.2 * fine;
	// the season (the web's g0: fresh in spring, golden in autumn, dull in winter), relative to the summer green
	vec3 S0 = vec3(0.56, 0.76, 0.34) * season.x + vec3(0.47, 0.68, 0.30) * season.y + vec3(0.68, 0.64, 0.32) * season.z + vec3(0.56, 0.55, 0.40) * season.w;
	grass *= srgb(S0) / srgb(vec3(0.47, 0.68, 0.30));
	// forest floor: darker, browner under the trees
	vec3 floorc = mix(srgb(vec3(0.30, 0.40, 0.17)), srgb(vec3(0.38, 0.34, 0.20)), mid);
	floorc = mix(floorc, srgb(vec3(0.50, 0.33, 0.16)) * (0.85 + 0.3 * fine), season.z * 0.55);   // autumn leaf litter
	vec3 c = mix(grass, floorc, smoothstep(0.15, 0.7, forest) * 0.8);
	// sediment: pale gravel where erosion laid it down
	c = mix(c, srgb(vec3(0.64, 0.60, 0.50)) * (0.85 + 0.3 * fine), smoothstep(0.35, 0.9, sed) * smoothstep(0.08, 0.25, slope) * 0.6);
	// rock: steep ground, and more of it in the mountains; layered bands and crags
	float rockAmt = smoothstep(0.30, 0.48, slope + mtn * 0.12 + (mid - 0.5) * 0.12);
	rockAmt = max(rockAmt, smoothstep(0.6, 0.95, mtn) * smoothstep(0.12, 0.3, slope));
	float ba = wpos.y * 0.9 + mid * 6.0;
	if (fine_land > 0.5) {
		// over the tree line of the high mountains of a big world: duller, thinner grass, then scree and bare rock below the snow, in patches and tongues
		float up = (wpos.y - tree_height) / max(snow_height - tree_height, 50.0), rag = (big - 0.5) * 0.7 + (mid - 0.5) * 0.35 + (fine - 0.5) * 0.2;
		c = mix(c, srgb(vec3(0.56, 0.57, 0.36)) * (0.88 + 0.24 * fine), smoothstep(0.0, 0.4, up + rag * 0.5) * 0.75);
		rockAmt = max(rockAmt, smoothstep(0.3, 0.75, up + rag * 0.8 + slope * 1.6 - 0.1) * 0.95);
	}
	float bands = mix(0.5 + 0.5 * sin(ba), 0.5, smoothstep(0.6, 2.0, fwidth(ba)));   // layers fade out where they would shimmer
	vec3 rock = mix(srgb(vec3(0.58, 0.54, 0.50)), srgb(vec3(0.72, 0.66, 0.58)), bands * 0.6 + fine * 0.4);
	rock = mix(rock, srgb(vec3(0.46, 0.44, 0.42)), smoothstep(0.6, 0.9, mtn) * 0.5);
	c = mix(c, rock, rockAmt);
	// the railway's earthworks: bare earth on fresh cuttings and embankments (grass creeps back at the edge)
	float tm = texture(msk, vec3((gg + 1.5) / 35.0, node.w)).r;
	vec3 earth = srgb(vec3(0.58, 0.47, 0.34)) * (0.85 + 0.3 * fine);
	c = mix(c, earth, smoothstep(0.05, 0.6, tm) * (1.0 - smoothstep(0.85, 1.0, tm)) * smoothstep(0.08, 0.3, slope) * 0.85);
	c = mix(c, earth, smoothstep(0.9, 1.0, tm) * 0.7);   // under the bed itself (only seen where the coarse ground peeps out)
	// sand: lake shores and the sea coast (a big world made in regions: above the water only where its map says so, LandCover.Shore)
	float sea = step(-900.0, sea_level);
	float beach = sea * (1.0 - fine_land * step(sea_level, wpos.y)) * (1.0 - smoothstep(sea_level + 1.2, sea_level + 3.5 + 1.5 * mid, wpos.y)) * (1.0 - smoothstep(0.25, 0.45, slope));
	float sand = max(smoothstep(0.25, 0.75, shore) * (1.0 - fine_land * smoothstep(0.22, 0.4, slope)), beach);
	c = mix(c, srgb(vec3(0.90, 0.82, 0.62)) * (0.92 + 0.16 * fine), sand);
	// tides: between low and high water the ground is wet (darkest at the water), rock grows weed, and high water leaves a line of wrack on the sand
	float tidal = 0.0;
	if (tide_amp > 0.01) {
		float y = wpos.y + (mid - 0.5) * 0.12 + (fine - 0.5) * 0.08, hi = sea_level + tide_amp, lv = sea_level + tide;
		tidal = (1.0 - smoothstep(hi - 0.02, hi + 0.14, y)) * mix(1.0, 0.5, clamp((y - lv) / (2.0 * tide_amp), 0.0, 1.0));
		c = mix(c, srgb(vec3(0.27, 0.30, 0.13)), rockAmt * tidal * 0.7);
		c *= mix(vec3(1.0), vec3(0.40, 0.37, 0.33), tidal * (1.0 - smoothstep(0.0, 0.5, lv - y)));
		float wr = 1.0 - smoothstep(0.03, 0.09, abs(y - hi - 0.1)); wr *= smoothstep(0.42, 0.6, dn(wpos.xz / 2.3)) * (1.0 - smoothstep(120.0, 300.0, dist));
		c = mix(c, srgb(vec3(0.30, 0.25, 0.14)), wr * beach * 0.6 * smoothstep(0.1, 0.5, tide_amp));
	}
	// snow: high up, on gentler slopes first, with a ragged line
	float snow = smoothstep(snow_height - 60.0, snow_height + 60.0, wpos.y + (mid - 0.5) * 140.0) * (1.0 - smoothstep(0.5, 0.75, slope));
	// spring flowers: small white and yellow dots in the grass up close
	{ vec2 fq = wpos.xz / 0.42, fc = floor(fq); float fl = hash12(fc), nearF = 1.0 - smoothstep(0.06, 0.18, length(fwidth(wpos.xz)));
	  if (season.x > 0.25 && fl < 0.06 * season.x * (1.0 - forest) * (1.0 - rockAmt) * (1.0 - sand) && slope < 0.2 && length(fract(fq) - 0.5 - (hash12(fc + 3.1) - 0.5) * 0.4) < 0.16)
		c = mix(c, srgb(fl < 0.025 ? vec3(0.98, 0.90, 0.40) : vec3(0.97, 0.97, 0.95)), nearF); }
	// rain: wet ground is darker (and shinier, below)
	c *= 1.0 - weather.z * 0.22;
	// snow cover (the weather's): patches on the flats first, steep ground last; plus the snow line up high
	float sw = weather.w * 1.45 - slope * 0.95 - mid * 0.45 - fine * 0.3;
	snow = max(snow, smoothstep(0.0, 0.22, sw));
	c = mix(c, vec3(0.93, 0.94, 0.96), snow);
	// under water: river and lake beds darken and tint toward the water
	float depth = (wt.y > 0.0) ? max(wt.x - wpos.y, 0.0) : 0.0;
	if (sea > 0.5 && wpos.y < sea_level + tide) depth = max(depth, sea_level + tide - wpos.y);
	vec3 bed = mix(c, srgb(vec3(0.55, 0.50, 0.38)), 0.5);
	c = mix(c, bed * vec3(0.55, 0.75, 0.78), smoothstep(0.0, 2.5, depth));
	c *= mix(1.0, 0.45, smoothstep(1.0, 12.0, depth));
	c *= 1.0 - texture(cloud_shadow, (wpos.xz - cloud_map.xy) / cloud_map.z).r * cloud_map.w;   // cloud shadows drifting over the land
	if (caustics > 0.0 && depth > 0.3) {
		// seen from down here: pale sand instead of the dim bottom seen through the surface
		c /= mix(1.0, 0.45, smoothstep(1.0, 12.0, depth)); c = mix(c, srgb(vec3(0.80, 0.73, 0.57)) * (0.75 + 0.5 * dn(wpos.xz * 0.045)), 0.6 * smoothstep(0.3, 3.0, depth) * (1.0 - smoothstep(0.12, 0.4, slope)));
		vec2 cq = wpos.xz / 17.0; float ca = dn(cq + vec2(TIME * 0.013, TIME * 0.008)), cb = dn(cq * 1.23 + vec2(0.37 - TIME * 0.011, 0.61 + TIME * 0.009));
		float web = 1.0 - smoothstep(0.0, 0.09, abs(ca - cb)); c *= 1.0 + caustics * (web * web * 1.7 - 0.15) * exp(-depth / 16.0) * (1.0 - smoothstep(25.0, 60.0, dist));
	}
	ALBEDO = c;
	ROUGHNESS = mix(mix(0.92, 0.5, max(weather.z, tidal) * (1.0 - snow)), 0.55, snow);
	SPECULAR = 0.25;
	// small-scale bumps from the detail noise (strongest on rock)
	vec3 bump = vec3(dn(wpos.xz / 9.0 + vec2(0.01, 0.0)) - fine0, 0.0, dn(wpos.xz / 9.0 + vec2(0.0, 0.01)) - fine0);
	vec3 nn = normalize(n - bump * mix(0.6, 2.2, rockAmt) * (1.0 - smoothstep(40.0, 160.0, dist)));
	NORMAL = normalize((VIEW_MATRIX * vec4(nn, 0.0)).xyz);
}
