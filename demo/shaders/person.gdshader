shader_type spatial;
// Skirts, hoods, sleeves and capes are open at the hem: everybody is drawn from both sides.
render_mode cull_disabled;
// People. Their bones come from a texture with all movements in it, like those of the animals, but everybody is a draw of
// their own, with their own paint. Skin, cloth, leather and hair each take the light in their own way.
#include "common.gdshaderinc"

uniform sampler2D poses : filter_nearest, repeat_disable;   // a row per moment, three texels per bone
uniform sampler2D paint : source_color, filter_linear_mipmap_anisotropic;   // colour
uniform sampler2D relief : filter_linear_mipmap_anisotropic;    // normal x y, roughness, how much is metal
uniform sampler2D kinds : filter_nearest;       // 1 skin, 2 cloth, 3 leather, 4 hair, 5 the rest, over 5
uniform float shown_from = 0.0;     // metres
uniform float shown_to = 1000.0;

instance uniform vec4 moment = vec4(0.0, 0.0, 1.0, 1.0);    // row now, row of the movement before, how much of the new one shows, share of daylight
instance uniform vec4 glow = vec4(0.0);                     // firelight: where it comes from, and how much

varying vec3 world;
varying flat float dither;  // -1..0 fading in, 0..1 fading out, 2 = solid
varying float kind;

mat4 row_of(int row, ivec4 bones, vec4 weights) {
	mat4 sum = mat4(vec4(0.0), vec4(0.0), vec4(0.0), vec4(0.0));
	for (int i = 0; i < 4; i++) {
		if (weights[i] == 0.0) continue;
		int x = bones[i] * 3;
		sum += weights[i] * mat4(texelFetch(poses, ivec2(x, row), 0), texelFetch(poses, ivec2(x + 1, row), 0), texelFetch(poses, ivec2(x + 2, row), 0), vec4(0.0));
	}
	return sum;
}

mat4 pose_at(float row, ivec4 bones, vec4 weights) {
	float part = fract(row);
	mat4 pose = row_of(int(row), bones, weights);
	return part < 0.001 ? pose : pose * (1.0 - part) + row_of(int(row) + 1, bones, weights) * part;
}

void vertex() {
	float dist = distance(MODEL_MATRIX[3].xyz, viewer);
	dither = 2.0;
	if (shown_from > 0.0 && dist < shown_from) dither = (dist - shown_from) / (shown_from * 0.08);
	if (dist > shown_to * 0.92) dither = (shown_to - dist) / (shown_to * 0.08);
	ivec4 bones = ivec4(CUSTOM0 * 255.0 + 0.5);
	vec4 weights = CUSTOM1 / max(dot(CUSTOM1, vec4(1.0)), 0.001);
	mat4 pose = pose_at(moment.x, bones, weights);
	if (moment.z < 0.99) pose = pose_at(moment.y, bones, weights) * (1.0 - moment.z) + pose * moment.z;
	VERTEX = (vec4(VERTEX, 1.0) * pose).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.0) * pose).xyz);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (dither < 1.0) {
		float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		if (dither >= 0.0 ? noise > dither : noise < -dither) discard;
	}
	kind = floor(texture(kinds, UV).r * 5.1 + 0.5);
	vec4 surface = texture(relief, UV);
	// Which way the picture runs, see building.gdshaderinc.
	vec3 smooth_normal = normalize(NORMAL);
	vec3 px = dFdx(VERTEX), py = dFdy(VERTEX);
	vec2 tx = dFdx(UV), ty = dFdy(UV);
	vec3 qx = cross(smooth_normal, px), qy = cross(py, smooth_normal);
	vec3 tangent = qy * tx.x + qx * ty.x, down = qy * tx.y + qx * ty.y;
	float size = max(dot(tangent, tangent), dot(down, down));
	if (size > 0.0) {
		vec2 bump = surface.rg * 2.0 - 1.0;
		NORMAL = normalize((tangent * bump.x - down * bump.y) * sign(dot(cross(px, py), smooth_normal)) / sqrt(size) + smooth_normal * sqrt(max(1.0 - dot(bump, bump), 0.05)));
	}
	vec3 color = texture(paint, UV).rgb * 0.85;
	float inside = 1.0 - moment.w;
	ALBEDO = color * mix(vec3(1.0), vec3(1.16, 1.0, 0.8), inside);
	ROUGHNESS = clamp(surface.b, 0.12, 1.0);
	METALLIC = surface.a;
	SPECULAR = kind == 1.0 ? 0.35 : kind == 2.0 ? 0.1 : 0.4;
	AO = moment.w;
	vec3 n = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	float flicker = 0.9 + 0.07 * sin(wind_time * 11.0 + world.x * 0.1) + 0.05 * sin(wind_time * 17.3) + 0.04 * sin(wind_time * 4.1);
	EMISSION = color * vec3(1.0, 0.58, 0.3) * max(glow.a + 1.4 * dot(glow.rgb, n), 0.6 * glow.a) * flicker;
}

void light() {
	float shade = moment.w * ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	float facing = dot(NORMAL, LIGHT), nv = max(dot(NORMAL, VIEW), 0.0);
	vec3 color = LIGHT_COLOR * shade, diffuse = vec3(max(facing, 0.0));
	vec3 shine = vec3(ggx(NORMAL, VIEW, LIGHT, ROUGHNESS)) * SPECULAR_AMOUNT;
	if (kind == 1.0) {
		// Light goes a little way through skin and comes out red: the edge of the shadow is soft and warm.
		vec3 around = vec3(0.42, 0.17, 0.1);
		diffuse = max((facing + around) / (1.0 + around), 0.0) / (1.0 + around * 0.5);
		// Against the sun ears and fingers glow.
		diffuse += vec3(0.32, 0.07, 0.03) * pow(max(dot(-LIGHT, VIEW), 0.0), 4.0) * (1.0 - nv);
		// A dull sheen, and a finer one from the oil on top.
		shine = vec3(ggx(NORMAL, VIEW, LIGHT, 0.62) * 0.7 + ggx(NORMAL, VIEW, LIGHT, 0.36) * 0.3) * SPECULAR_AMOUNT;
	} else if (kind == 2.0) {
		// Fluff stands out from cloth and catches light at the edges.
		diffuse = vec3(max(facing + 0.12, 0.0) / 1.12) + 0.35 * pow(1.0 - nv, 4.0) * max(facing + 0.3, 0.0);
	} else if (kind == 4.0) {
		// Hair hangs down and shines in a band across the strands.
		vec3 strand = normalize(VIEW_MATRIX[1].xyz - NORMAL * dot(VIEW_MATRIX[1].xyz, NORMAL) + NORMAL * 0.12 + 0.0001);
		float along = dot(strand, normalize(LIGHT + VIEW));
		diffuse = vec3(max(facing + 0.25, 0.0) / 1.25);
		shine = (0.25 + ALBEDO * 2.0) * pow(max(1.0 - along * along, 0.0), 30.0) * 0.12 * smoothstep(-0.1, 0.4, facing);
	}
	DIFFUSE_LIGHT += diffuse * color / PI;
	SPECULAR_LIGHT += shine * color * mix(vec3(1.0), ALBEDO * 8.0, METALLIC);
}
