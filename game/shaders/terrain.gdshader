// The ground. Everything is painted per pixel from the world maps (so the look does not change with the mesh's detail level):
// grass with soft colour patches, lusher where wet; forest floor under the woods; sand on shores and the coast; rock on steep
// slopes and in the mountains (layered, with crags); snow up high; mud and pebbles in river beds; tinted under water.
shader_type spatial;
render_mode cull_back, diffuse_lambert_wrap, specular_schlick_ggx;
#include "terrain.gdshaderinc"
