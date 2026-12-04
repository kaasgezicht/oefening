// Lakes, rivers and the sea. Colour from depth (seen through the surface: what is under the water, tinted and darkened with
// depth), ripples from two scrolling normal maps (moving with the river's flow), the sky and the sun reflected (Fresnel), foam
// along shores and in waterfalls; on the sea, rolling swell moves the surface itself.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_always, diffuse_lambert, specular_schlick_ggx;

uniform sampler2D normal_a : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_b : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform float swell = 0.0;
uniform bool is_sea = false;
uniform vec3 shallow = vec3(0.10, 0.42, 0.42);
uniform vec3 deep = vec3(0.015, 0.09, 0.14);
uniform vec3 sky_col = vec3(0.45, 0.62, 0.86);

varying vec3 wpos;
varying vec2 flowv;
varying float fallf;

// one swell wave: height and its slope (d/dx, d/dz)
vec3 wave(vec2 p, vec2 dir, float len, float amp, float t) {
	float k = 6.2831 / len, c = sqrt(9.8 / k), f = k * (dot(dir, p) - c * t);
	return vec3(amp * sin(f), amp * k * dir.x * cos(f), amp * k * dir.y * cos(f));
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	flowv = is_sea ? vec2(0.0) : (COLOR.rg - 0.5) * 2.0;
	fallf = is_sea ? 0.0 : COLOR.b;
	if (swell > 0.0) {
		float fade = 1.0 - smoothstep(2500.0, 9000.0, length(wpos.xz - CAMERA_POSITION_WORLD.xz));
		vec3 w = wave(wpos.xz, normalize(vec2(1.0, 0.35)), 90.0, swell * 0.9, TIME)
			+ wave(wpos.xz, normalize(vec2(0.6, -1.0)), 47.0, swell * 0.45, TIME * 1.1)
			+ wave(wpos.xz, normalize(vec2(-0.3, 1.0)), 23.0, swell * 0.2, TIME * 1.2);
		w *= fade;
		VERTEX.y += w.x; wpos.y += w.x;
		NORMAL = normalize(vec3(-w.y, 1.0, -w.z));
	}
}

void fragment() {
	float t = TIME;
	float dist = length(CAMERA_POSITION_WORLD - wpos);
	// ripples: two normal maps, moving with the flow on rivers and with the wind elsewhere
	vec2 fl = flowv * 0.9;
	vec2 wind = vec2(0.02, 0.013);
	vec2 uv1 = wpos.xz / 14.0 + wind * t - fl * t * 0.12;
	vec2 uv2 = wpos.xz / 5.3 - wind.yx * t * 1.7 - fl * t * 0.3;
	vec3 n1 = texture(normal_a, uv1).rgb * 2.0 - 1.0, n2 = texture(normal_b, uv2).rgb * 2.0 - 1.0;
	float rough = mix(0.35, 0.8, smoothstep(0.0, 1.0, length(flowv))) + fallf;
	vec2 rip = (n1.xy + n2.xy) * rough * 0.25 * (1.0 - smoothstep(150.0, 900.0, dist) * 0.8);
	vec3 nw = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 n = normalize(nw + vec3(rip.x, 0.0, rip.y));
	// what is under the water: its depth below this surface
	vec2 off = n.xz * 0.025;
	float d0 = texture(depth_tex, SCREEN_UV).r;
	vec4 vp = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d0, 1.0); vp.xyz /= vp.w;
	float under = max(0.0, length(vp.xyz) - length(VERTEX));
	float depthRefr = under;
	vec2 ruv = SCREEN_UV + off * clamp(under / 3.0, 0.0, 1.0);
	float d1 = texture(depth_tex, ruv).r;
	vec4 vp2 = INV_PROJECTION_MATRIX * vec4(ruv * 2.0 - 1.0, d1, 1.0); vp2.xyz /= vp2.w;
	if (length(vp2.xyz) < length(VERTEX)) ruv = SCREEN_UV; else depthRefr = max(0.0, length(vp2.xyz) - length(VERTEX));
	vec3 below = texture(screen_tex, ruv).rgb;
	float vd = depthRefr * mix(0.35, 1.0, abs(dot(normalize(VIEW), vec3(0.0, 0.0, 1.0))));
	vec3 absorb = exp(-vd * vec3(0.45, 0.16, 0.12) * (is_sea ? 1.0 : 0.8));
	vec3 water = mix(deep, shallow, exp(-vd * 0.18));
	vec3 col = below * absorb + water * (1.0 - absorb);
	// foam: shore lines and waterfalls
	float foam = (1.0 - smoothstep(0.0, is_sea ? 1.6 : 0.6, under)) * (0.6 + 0.4 * n2.x);
	foam = max(foam, fallf * (0.6 + 0.4 * n1.y));
	foam *= 1.0 - smoothstep(200.0, 600.0, dist);
	// reflection of the sky (Fresnel)
	vec3 V = normalize(CAMERA_POSITION_WORLD - wpos);
	float fres = 0.02 + 0.98 * pow(1.0 - clamp(dot(V, n), 0.0, 1.0), 5.0);
	vec3 refl = sky_col * (0.9 + 0.2 * n.y);
	col = mix(col, refl, fres * 0.85);
	col = mix(col, vec3(0.95), clamp(foam, 0.0, 1.0) * 0.85);
	ALBEDO = vec3(0.0);
	EMISSION = col;
	ROUGHNESS = 0.06 + rough * 0.05;
	SPECULAR = 0.6;
	METALLIC = 0.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	ALPHA = 1.0;
}
