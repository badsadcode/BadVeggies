// Still pools in caves: clear at the rim, dark where they are deep. The sky does not get here, only lamps shine on it.
shader_type spatial;
render_mode cull_disabled;
#include "common.gdshaderinc"
uniform sampler2D depth_map : hint_depth_texture, filter_nearest;
varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_map, SCREEN_UV).r, 1.0);
	float path = max(length(behind.xyz / behind.w) - length(VERTEX), 0.0);
	ALBEDO = vec3(0.01, 0.045, 0.05);
	ALPHA = 1.0 - exp(-path * 1.5);
	vec2 ripple = vec2(sin(world.x * 2.1 + wind_time * 0.7), cos(world.z * 1.9 + wind_time * 0.6)) * 0.012;
	NORMAL = normalize((VIEW_MATRIX * vec4(ripple.x, 1.0, ripple.y, 0.0)).xyz);
	ROUGHNESS = 0.06;
	SPECULAR = 0.5;
	AO = 0.0;
}
