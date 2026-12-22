// weed and wet stone on a quay's walls between low and high water (CoastView.QuayWeed)
shader_type spatial;
render_mode cull_disabled;
global uniform vec3 world_origin;
uniform float level = 0.0;   // the water now
uniform float mean = 0.0;    // the mean level
uniform float amp = 0.6;     // high water above the mean
uniform float mix_k = 1.0;
varying vec3 w;
float h21(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h21(i), h21(i + vec2(1.0, 0.0)), f.x), mix(h21(i + vec2(0.0, 1.0)), h21(i + vec2(1.0)), f.x), f.y); }
void vertex() { w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz + world_origin; }
void fragment() {
	vec2 u = vec2(w.x + w.z * 1.3, w.y); float n = vn(u * vec2(1.7, 0.6)) * 0.6 + vn(u * vec2(7.0, 1.6)) * 0.4;   // tufts hang down: long in y
	float top = mean + amp + 0.12;
	float weed = 1.0 - smoothstep(-0.12, 0.05, w.y - (top - 0.15 - 0.45 * amp / 0.6 * n));      // the weed's ragged upper edge
	float wet = (1.0 - smoothstep(-0.04, 0.1, w.y - top)) * mix(0.7, 0.35, clamp((w.y - level) / (2.0 * amp + 0.01), 0.0, 1.0));   // damp stone, darkest just over the water
	vec3 green = mix(vec3(0.045, 0.075, 0.018), vec3(0.13, 0.17, 0.04), vn(u * vec2(5.0, 2.2) + 7.0));
	ALBEDO = mix(vec3(0.05, 0.048, 0.042), green, weed);
	ALPHA = max(wet, weed * 0.93) * mix_k;
	ROUGHNESS = mix(0.45, 0.6, weed); SPECULAR = 0.4;
}
