shader_type spatial;
// Gives a piece from BadProps that was exported with '--wood raw --shared' the colour of a real wood, after its godot/raw_wood.gdshader.
// Bare wood is the upper quarter of the shared texture (docs/prop-types.md of BadProps, "Woods"). Iron, cloth and dishes keep their colours.
#include "common.gdshaderinc"

uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D surface_map : filter_linear_mipmap_anisotropic;
uniform vec3 board : source_color;
uniform vec3 grain : source_color;

instance uniform float daylight = 1.0;  // the share that gets into the room; 2 in a picture, where there is no sky
instance uniform vec4 glow = vec4(0.0); // firelight: where it comes from, and how much

varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec3 colour = texture(colour_map, UV).rgb;
	vec3 surface = texture(surface_map, UV).rgb;
	if (UV.y < 0.25) {
		// How light the painted wood is here: 0 in the grain, 1 between it. What is darker still is a gap, a crack or a knot.
		float light = pow(colour.g, 1.0 / 2.2);
		colour = mix(grain, board, smoothstep(0.38, 0.60, light)) * min(1.0, pow(light / 0.42, 2.2));
		// Weathered wood turns silver whatever it was: darker on birch, lighter on oak. Red says where; it is 1 everywhere on pieces that are not rustic.
		float silver = mix(0.30, dot(board, vec3(0.2126, 0.7152, 0.0722)), 0.35) * min(1.3, pow(light / 0.58, 2.2));
		colour = mix(colour, silver * vec3(1.12, 1.0, 0.82), (1.0 - surface.r) * 0.35);
	}
	ALBEDO = colour * COLOR.rgb;
	ROUGHNESS = surface.g;
	METALLIC = surface.b;
	NORMAL_MAP = texture(normal_map, UV).rgb;
	// In rooms as in building.gdshaderinc.
	AO = min(daylight, 1.0);
	vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	float flicker = 0.9 + 0.07 * sin(wind_time * 11.0 + world.x * 0.1) + 0.05 * sin(wind_time * 17.3) + 0.04 * sin(wind_time * 4.1);
	EMISSION = ALBEDO * vec3(1.0, 0.58, 0.3) * max(glow.a + 1.4 * dot(glow.rgb, n), 0.6 * glow.a) * flicker;
	// Daylight has been all over the wood before it gets here.
	ALBEDO *= mix(vec3(1.0), vec3(1.16, 1.0, 0.8), 1.0 - AO);
}

void light() {
	float shade = min(daylight, 1.0) * ATTENUATION * (LIGHT_IS_DIRECTIONAL && daylight < 1.5 ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
