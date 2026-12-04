// Models made in Blender (art/): colour × baked ambient occlusion live in the vertex colours (linear). Per instance
// (MultiMesh INSTANCE_CUSTOM): x = random 0..1, y = wind sway (trees), z = tint strength, w = unused.
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx;
uniform float rim = 0.18;
uniform vec3 tint = vec3(1.0);
varying float leafy;
varying float tintk;
void vertex() {
	vec4 ic = INSTANCE_CUSTOM;
	tintk = ic.z;
	leafy = step(COLOR.r * 1.25, COLOR.g) * step(COLOR.b * 1.4, COLOR.g);
	if (ic.y > 0.0) {
		float h = max(VERTEX.y - 1.2, 0.0);
		float t = TIME * 1.1 + ic.x * 40.0;
		float s = (sin(t) + 0.4 * sin(t * 2.3 + VERTEX.x)) * 0.025 * ic.y * h;
		VERTEX.x += s; VERTEX.z += 0.6 * s * cos(t * 0.7);
	}
}
void fragment() {
	vec3 c = COLOR.rgb * mix(vec3(1.0), tint, tintk);
	ALBEDO = c;
	ROUGHNESS = mix(0.78, 0.9, leafy);
	SPECULAR = 0.35;
	float r = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * r * rim;
	BACKLIGHT = vec3(0.35, 0.45, 0.2) * leafy;
}
