// Every animal. Its bones come from a texture that holds all of its movements, so thousands of them need no skeletons.
// CUSTOM0 has the four bones of a vertex and CUSTOM1 their weights. INSTANCE_CUSTOM is, in this order: how far through the
// movement it is (0..1), the same for the movement before, both movements as now + 16 * before, and a tint from 0 to 63
// plus how much of the new movement shows already. The third also has 256 * how dark it is there, 0 to 15.
//   FUR   tufts of hair, cut out of a texture
#include "common.gdshaderinc"

uniform sampler2D poses : filter_nearest, repeat_disable;   // a row per moment, three texels per bone
uniform vec2 clips[16];             // first row, number of rows
uniform float shown_from = 0.0;     // metres for an animal at scale 1
uniform float shown_to = 1000.0;
uniform float roughness = 0.8;
#ifdef FUR
uniform sampler2D fur : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#endif

varying vec3 world;
varying flat vec3 self;     // tint, dither (-1..0 fading in, 0..1 fading out, 2 = solid), share of daylight

mat4 row_of(int row, ivec4 bones, vec4 weights) {
	mat4 sum = mat4(vec4(0.0), vec4(0.0), vec4(0.0), vec4(0.0));
	for (int i = 0; i < 4; i++) {
		if (weights[i] == 0.0) continue;
		int x = bones[i] * 3;
		sum += weights[i] * mat4(texelFetch(poses, ivec2(x, row), 0), texelFetch(poses, ivec2(x + 1, row), 0), texelFetch(poses, ivec2(x + 2, row), 0), vec4(0.0));
	}
	return sum;
}

mat4 moment(float clip, float at, ivec4 bones, vec4 weights) {
	vec2 rows = clips[int(clip)];
	float t = clamp(at, 0.0, 1.0) * (rows.y - 1.0);
	int first = int(min(floor(t), rows.y - 2.0));
	float part = t - float(first);
	return row_of(int(rows.x) + first, bones, weights) * (1.0 - part) + row_of(int(rows.x) + first + 1, bones, weights) * part;
}

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	float scale = length(MODEL_MATRIX[1].xyz), dist = distance(root, viewer) / scale;
	float dither = 2.0;
	if (shown_from > 0.0 && dist < shown_from) dither = (dist - shown_from) / (shown_from * 0.08);
	if (dist > shown_to * 0.92) dither = (shown_to - dist) / (shown_to * 0.08);

	ivec4 bones = ivec4(CUSTOM0 * 255.0 + 0.5);
	vec4 weights = CUSTOM1 / max(dot(CUSTOM1, vec4(1.0)), 0.001);
	float now = mod(INSTANCE_CUSTOM.z, 16.0), before = mod(floor(INSTANCE_CUSTOM.z / 16.0), 16.0), shows = fract(INSTANCE_CUSTOM.w);
	mat4 pose = moment(now, INSTANCE_CUSTOM.x, bones, weights);
	if (shows < 0.99) pose = moment(before, INSTANCE_CUSTOM.y, bones, weights) * (1.0 - shows) + pose * shows;
	VERTEX = (vec4(VERTEX, 1.0) * pose).xyz;
	NORMAL = normalize((vec4(NORMAL, 0.0) * pose).xyz);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float lit = 1.0 - floor(INSTANCE_CUSTOM.z / 256.0) / 15.0;
	self = vec3(floor(INSTANCE_CUSTOM.w) / 63.0, dither, lit * lit);
}

void fragment() {
	if (self.y < 1.0) {
		float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		if (self.y >= 0.0 ? noise > self.y : noise < -self.y) discard;
	}
	vec3 color = COLOR.rgb;
#ifdef FUR
	vec4 texel = texture(fur, UV);
	color *= texel.rgb;
	ALPHA = texel.a * (1.0 + max(0.0, textureQueryLod(fur, UV).x) * 0.25);
	ALPHA_SCISSOR_THRESHOLD = 0.4;
#endif
	// No two coats are the same shade.
	ALBEDO = color * mix(vec3(0.86, 0.85, 0.84), vec3(1.12, 1.09, 1.04), self.x);
	AO = self.z;
	ROUGHNESS = roughness;
	SPECULAR = 0.25;
}

void light() {
	float shade = self.z * ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	float facing = dot(NORMAL, LIGHT);
	// Light creeps a little around a coat.
	float wrap = max((facing + 0.15) / 1.15, 0.0);
	DIFFUSE_LIGHT += wrap * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT * 0.5;
}
