shader_type spatial;
render_mode world_vertex_coords;
#include "common.gdshaderinc"

uniform sampler2D atlas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float shown_from = 0.0;
uniform float shown_to = 1000.0;

varying vec3 world;
varying flat float dither;  // as in plant.gdshaderinc: -1..0 fading in, 0..1 fading out, 2 = solid

void vertex() {
	float dist = distance(MODEL_MATRIX[3].xyz, viewer);
	dither = 2.0;
	if (shown_from > 0.0 && dist < shown_from) dither = (dist - shown_from) / (shown_from * 0.08);
	if (dist > shown_to * 0.92) dither = (shown_to - dist) / (shown_to * 0.08);
	if (dist < shown_from * 0.92 || dist > shown_to) VERTEX = MODEL_MATRIX[3].xyz;
	world = VERTEX;
}

void fragment() {
	if (dither < 1.0) {
		float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		if (dither >= 0.0 ? noise > dither : noise < -dither) discard;
	}
	// Painted for a bright toy world; the island is lit like a real one.
	vec3 color = texture(atlas, UV).rgb * COLOR.rgb;
	ALBEDO = mix(vec3(dot(color, vec3(0.3, 0.6, 0.1))), color, 0.85) * 0.72;
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
