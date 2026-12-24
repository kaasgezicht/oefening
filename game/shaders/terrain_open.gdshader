// the ground of a node with a tunnel mouth in it: the same, with the openings left out. Apart, because a shader that can leave out pixels is slower for all of them
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx;
#define OPEN
#include "terrain.gdshaderinc"
