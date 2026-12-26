// the clouds alone, for the picture of half size (Clouds.HalfSize): see clouds.gdshaderinc
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_front, fog_disabled, shadows_disabled;

#define NO_SCENE
#define REAL
#include "res://shaders/clouds.gdshaderinc"
