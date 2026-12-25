// A spider's thread: a ribbon that always shows its broad side. It is far thinner than a pixel, so it is drawn a pixel
// wide and as faint as it would be.
shader_type spatial;
render_mode cull_disabled, shadows_disabled, depth_draw_never, skip_vertex_transform;
#include "common.gdshaderinc"

const float THICK = 0.0004; // metres; silk is far finer, but catches the light

varying float cover;

void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(0.0, VERTEX.y, 0.0, 1.0)).xyz, along = normalize(MODEL_MATRIX[1].xyz);
	vec3 side = normalize(cross(along, viewer - at) + vec3(1e-5));
	float dist = distance(at, viewer), pixel = dist * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y), wide = max(THICK, pixel * 1.3);
	cover = THICK / wide * (1.0 - smoothstep(7.0, 12.0, dist));
	VERTEX = (VIEW_MATRIX * vec4(at + side * VERTEX.x * wide, 1.0)).xyz;
	NORMAL = normalize((VIEW_MATRIX * vec4(viewer - at, 0.0)).xyz);
}

void fragment() {
	ALBEDO = vec3(0.85);
	ROUGHNESS = 0.4;
	ALPHA = cover;
}
