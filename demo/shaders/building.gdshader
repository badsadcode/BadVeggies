shader_type spatial;
// Fence pickets, porches, kegs and hulls have only one side in their models: they are drawn from both.
render_mode world_vertex_coords, cull_disabled;
#include "building.gdshaderinc"
