shader_type spatial;
render_mode cull_disabled;   // the web draws everything double-sided (render.js: gl.disable(CULL_FACE)); its meshes have mixed winding
#include "res://shaders/web_veh.gdshaderinc"
