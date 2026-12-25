shader_type spatial;
// Kegs, bellows and shelves have only one side in their models: they are drawn from both.
render_mode world_vertex_coords, cull_disabled;
#define INDOORS
#include "building.gdshaderinc"
