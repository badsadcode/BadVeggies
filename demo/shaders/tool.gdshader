shader_type spatial;
// A tool from BadProps in the hand. What its texture calls metal gets the colour of the metal it was forged from.

uniform sampler2D colour_map : source_color, filter_linear_mipmap;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap;
uniform sampler2D surface_map : filter_linear_mipmap;
uniform vec3 metal_colour : source_color;
uniform float metal_roughness;
uniform float edge = 100.0; // everything further along the tool than this is metal too

varying float along;

void vertex() { along = VERTEX.x; }

void fragment() {
	vec3 colour = texture(colour_map, UV).rgb;
	vec3 surface = texture(surface_map, UV).rgb;
	float shod = step(edge, along);
	float metal = max(smoothstep(0.3, 0.6, surface.b), shod);
	// Dents and scratches of the painted metal stay, its colour goes. The wood under a shoe has a grain that metal has not.
	float marks = mix(clamp(dot(colour, vec3(0.33)) / 0.08, 0.9, 1.4), 1.0, shod);
	ALBEDO = mix(colour, metal_colour * marks, metal) * mix(COLOR.rgb, vec3(1.0), metal * 0.7);
	METALLIC = metal * 0.35;
	ROUGHNESS = mix(surface.g, metal_roughness, metal);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	NORMAL_MAP_DEPTH = mix(1.0, 0.3, shod);
}
