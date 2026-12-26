// Rock and floor of the caves from BadCaves. UV2.x says how much daylight gets there, worked out by Cavern.cs.
shader_type spatial;
render_mode world_vertex_coords;
#include "common.gdshaderinc"

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // nearly grey: the colour is in the corners
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float rough = 0.9;

varying vec3 world;
varying float daylight;

void vertex() {
	world = VERTEX;
	daylight = UV2.x;
}

void fragment() {
	ALBEDO = texture(albedo_texture, UV).rgb * COLOR.rgb;
	// No tangents: see building.gdshaderinc.
	vec3 px = dFdx(VERTEX), py = dFdy(VERTEX);
	vec2 tx = dFdx(UV), ty = dFdy(UV);
	vec3 qx = cross(NORMAL, px), qy = cross(py, NORMAL);
	vec3 tangent = qy * tx.x + qx * ty.x, down = qy * tx.y + qx * ty.y;
	float size = max(dot(tangent, tangent), dot(down, down));
	if (size > 0.0) {
		vec2 bump = texture(normal_texture, UV).rg * 2.0 - 1.0;
		NORMAL = normalize((tangent * bump.x - down * bump.y) * sign(dot(cross(px, py), NORMAL)) / sqrt(size) + NORMAL * sqrt(max(1.0 - dot(bump, bump), 0.05)));
	}
	ROUGHNESS = rough;
	SPECULAR = 0.3;
	AO = daylight;
	AO_LIGHT_AFFECT = 0.0;
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) * smoothstep(0.03, 0.3, daylight) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
