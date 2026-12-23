shader_type spatial;
render_mode world_vertex_coords;
#include "common.gdshaderinc"

uniform sampler2DArray layer_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray layer_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float vanish = 600.0;

varying vec3 world;
varying vec3 up;
varying flat float random;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	random = hash12(root.xz * 3.7);
	float edge = vanish * mix(0.5, 1.0, random);
	VERTEX = mix(VERTEX, root, smoothstep(edge * 0.9, edge, distance(root, viewer)));
	world = VERTEX;
	up = NORMAL;
}

void fragment() {
	vec3 n = normalize(up), w = pow(abs(n), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec3 p = world / 3.0 + random * 9.0;
	vec4 a = texture(layer_albedo, vec3(p.zy, 2.0)) * w.x + texture(layer_albedo, vec3(p.xz, 2.0)) * w.y + texture(layer_albedo, vec3(p.xy, 2.0)) * w.z;
	vec4 bx = texture(layer_normal, vec3(p.zy, 2.0)), by = texture(layer_normal, vec3(p.xz, 2.0)), bz = texture(layer_normal, vec3(p.xy, 2.0));
	vec3 bump = vec3(0.0, bx.y - 0.5, bx.x - 0.5) * w.x + vec3(by.x - 0.5, 0.0, by.y - 0.5) * w.y + vec3(bz.x - 0.5, bz.y - 0.5, 0.0) * w.z;
	n = normalize(n + bump * 1.6);
	float moss = smoothstep(0.55, 0.85, n.y + (a.a - 0.5) * 0.6 + random * 0.2 - 0.1) * smoothstep(620.0, 420.0, world.y) * smoothstep(2.0, 6.0, world.y);
	ALBEDO = mix(a.rgb * (0.8 + random * 0.4), vec3(0.075, 0.105, 0.03) * meadow_tint(world.xz), moss * 0.85);
	ROUGHNESS = mix(bx.z * w.x + by.z * w.y + bz.z * w.z, 0.95, moss);
	SPECULAR = 0.4;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
