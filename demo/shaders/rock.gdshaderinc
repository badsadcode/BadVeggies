// The rocks of BadRocks. SKIN is the moss on them: a second surface with a cut-out edge.
#include "common.gdshaderinc"

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // nearly grey: the colour is in the corners
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D surface_texture : filter_linear_mipmap_anisotropic, repeat_enable; // g = roughness
uniform float rough = 1.0;
uniform float shown_from = 0.0; // metres for a rock at scale 1
uniform float shown_to = 1000.0;
uniform float vanish = 0.0;     // where the last level sinks into the ground; 0 = never

uniform vec4 whole = vec4(0.0);     // where the rock stood that this is a piece of, if w is 1: its shade depends on it

varying vec3 world;
varying flat float random;
varying flat float dither; // as in plant.gdshaderinc: -1..0 fading in, 0..1 fading out, 2 = solid

void vertex() {
	vec3 root = whole.w > 0.5 ? whole.xyz : MODEL_MATRIX[3].xyz;
	float scale = length(MODEL_MATRIX[1].xyz), away = distance(root, viewer), dist = away / scale;
	random = hash12(root.xz * 3.7);
	dither = 2.0;
	if (shown_from > 0.0 && dist < shown_from) dither = (dist - shown_from) / (shown_from * 0.08);
	if (dist > shown_to * 0.92) dither = (shown_to - dist) / (shown_to * 0.08);
	if (vanish > 0.0) {
		float edge = vanish * mix(0.5, 1.0, random);
		VERTEX = mix(VERTEX, root, smoothstep(edge * 0.85, edge, away));
	}
	if (dist < shown_from * 0.92 || dist > shown_to) VERTEX = root;
	world = VERTEX;
}

void fragment() {
	if (dither < 1.0) {
		float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		if (dither >= 0.0 ? noise > dither : noise < -dither) discard;
	}
	vec4 texel = texture(albedo_texture, UV);
#ifdef SKIN
	ALPHA = texel.a * COLOR.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
#endif
	ALBEDO = texel.rgb * COLOR.rgb * (0.88 + 0.24 * random);
	// No tangents in the models: see building.gdshaderinc.
	vec3 px = dFdx(VERTEX), py = dFdy(VERTEX);
	vec2 tx = dFdx(UV), ty = dFdy(UV);
	vec3 qx = cross(NORMAL, px), qy = cross(py, NORMAL);
	vec3 tangent = qy * tx.x + qx * ty.x, down = qy * tx.y + qx * ty.y;
	float size = max(dot(tangent, tangent), dot(down, down));
	if (size > 0.0) {
		vec2 bump = texture(normal_texture, UV).rg * 2.0 - 1.0;
		NORMAL = normalize((tangent * bump.x - down * bump.y) * sign(dot(cross(px, py), NORMAL)) / sqrt(size) + NORMAL * sqrt(max(1.0 - dot(bump, bump), 0.05)));
	}
	ROUGHNESS = texture(surface_texture, UV).g * rough;
	SPECULAR = 0.35;
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
