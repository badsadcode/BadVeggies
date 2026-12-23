// One shader for every plant and level. Defines, set in PlantMaterials.cs:
//   CUTOUT        has a texture with holes
//   GROUND_COVER  small plants: take the meadow's tint and thin out with distance
//   BILLBOARD     the last level: no per-leaf data, so everything counts as leaf
#include "common.gdshaderinc"

#ifdef CUTOUT
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform float plant_height = 1.0;
uniform float shown_from = 0.0;     // metres for a plant at scale 1
uniform float shown_to = 1000.0;
uniform float vanish = 0.0;         // where the last level thins out; 0 = never
uniform float wind_strength = 1.0;
uniform float translucency = 0.6;

#ifdef BILLBOARD
const bool BARK = false;    // already in the picture
#else
const bool BARK = true;
#endif

varying vec3 world;
varying flat vec4 plant;    // xz, random, dither (-1..0 fading in, 0..1 fading out, 2 = solid)
varying float leaf;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	float scale = length(MODEL_MATRIX[1].xyz);
	float random = hash12(root.xz * 7.31);
	float dist = distance(root, viewer) / scale;
	// Whole cells are drawn at every level they might need; each plant then keeps only the level that is right for it.
	// Neighbouring levels overlap for a moment and swap pixel by pixel.
	float from = shown_from, to = shown_to;
	float dither = 2.0;
	bool gone = dist < from * 0.92 || dist > to;
	if (from > 0.0 && dist < from) dither = (dist - from) / (from * 0.08);
	if (dist > to * 0.92) dither = (to - dist) / (to * 0.08);
	float size = 1.0;
	if (vanish > 0.0) {
		float edge = vanish * mix(0.45, 1.0, random);
		size = 1.0 - smoothstep(edge * 0.8, edge, dist * scale);
		if (size <= 0.0) gone = true;
	}

	vec3 local = VERTEX - root;
#ifdef GROUND_COVER
	local *= size;
#endif
	// Wind: gusts roll over the land, stems bend from the root, leaves flutter.
	float bend = UV2.x, flutter = UV2.y;
#ifdef BILLBOARD
	bend = clamp(local.y / (plant_height * scale), 0.0, 1.0);
	bend *= bend;
	flutter = 0.0;
#endif
	float gust = textureLod(cloud_map, root.xz / 260.0 - wind_time * vec2(0.035, 0.02), 1.0).g;
	gust = smoothstep(0.25, 0.75, gust);
	float sway = sin(wind_time * 1.6 / sqrt(max(plant_height * scale, 0.5)) * 2.2 + random * 6.28) * 0.35 + 0.65;
	float push = bend * plant_height * scale * wind_strength * (0.012 + 0.055 * gust) * sway;
	local.xz += vec2(0.86, 0.5) * push;
	vec3 q = local * 5.0 + root;
	local += vec3(sin(wind_time * 5.1 + q.y + q.x), sin(wind_time * 4.3 + q.z), cos(wind_time * 4.7 + q.x)) * flutter * (0.2 + gust) * 0.035 * wind_strength * min(plant_height, 2.0);

	VERTEX = gone ? root : root + local;
	world = VERTEX;
	plant = vec4(root.xz, random, dither);
#ifdef BILLBOARD
	leaf = 0.75;
#else
	leaf = smoothstep(0.02, 0.15, UV2.y);
#endif
#ifdef GROUND_COVER
	leaf = 1.0;
	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.65));
#endif
}

void fragment() {
	if (plant.w < 1.0) {
		float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		// The incoming level fills exactly the pixels the outgoing one gives up.
		if (plant.w >= 0.0 ? noise > plant.w : noise < -plant.w) discard;
	}
	vec3 color = COLOR.rgb;
#ifdef CUTOUT
	vec4 texel = texture(albedo_texture, UV);
	color *= texel.rgb;
	// Mipmaps wash out alpha; without this, distant trees go bald.
	float mip = max(0.0, textureQueryLod(albedo_texture, UV).x);
	ALPHA = texel.a * (1.0 + mip * 0.25);
	ALPHA_SCISSOR_THRESHOLD = 0.5;
#endif
	// Bark: streaks along the stem, or the dark dashes of a birch.
	if (leaf < 0.99 && BARK) {
		float pale = smoothstep(0.35, 0.5, dot(color, vec3(0.333)));
		float around = world.x + world.z * 0.7;
		float streaks = texture(cloud_map, vec2(around * 0.21, world.y * 0.035) + plant.z).g;
		float dashes = texture(cloud_map, vec2(around * 0.05, world.y * 0.42) + plant.z).g;
		vec3 bark = mix(color * mix(0.35, 1.55, smoothstep(0.3, 0.7, streaks)), color * mix(0.12, 1.0, smoothstep(0.34, 0.42, dashes)), pale);
		color = mix(bark, color, leaf);
	}
	float variation = plant.z - 0.5;
#ifdef GROUND_COVER
	color *= mix(vec3(1.0), meadow_tint(plant.xy), GRASS_TINT);
	color *= 1.0 + variation * 0.25;
#else
	color *= mix(vec3(1.0), vec3(1.0 + variation * 0.45, 1.0 + variation * 0.22, 1.0 - variation * 0.1), leaf);
#endif
	ALBEDO = color;
	ROUGHNESS = mix(0.9, 0.62, leaf);
	// Needles and leaves hide each other from the sky, so at a flat angle they must not mirror it like a floor would.
	SPECULAR = mix(0.18, 0.05, leaf);
	SSS_STRENGTH = 0.0;
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	float facing = dot(NORMAL, LIGHT);
	// Leaves are thin: light wraps around them and glows through when the sun is behind.
	float wrap = mix(max(facing, 0.0), max((facing + 0.35) / 1.35, 0.0), leaf);
	float through = pow(max(dot(-LIGHT, VIEW), 0.0), 3.0) * 1.4 + max(-facing, 0.0) * 0.35;
	vec3 glow = vec3(1.15, 1.05, 0.45) * through * translucency * leaf;
	DIFFUSE_LIGHT += (vec3(wrap) + glow) * shade * LIGHT_COLOR / PI;
	// A flat card seen at a shallow angle would flash white; real needles scatter that and keep their colour.
	vec3 sheen = mix(vec3(1.0), min(ALBEDO * 2.5, vec3(1.0)) * clamp(facing, 0.0, 1.0), leaf);
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT * 0.6 * sheen;
}
