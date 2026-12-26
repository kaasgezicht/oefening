// puts the clouds of the half-size picture into the scene: see clouds.gdshaderinc
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_front, fog_disabled, shadows_disabled;

#define REAL
#define HALF
#include "res://shaders/clouds.gdshaderinc"
