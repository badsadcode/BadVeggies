// Walls and props of the village. With INDOORS defined, the near model with rooms in it; with PROPS, pieces from BadProps.
#include "common.gdshaderinc"

uniform sampler2D atlas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D atlas_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#ifdef CLOTH
uniform vec4 dye = vec4(0.0); // whose sails they are, and how much of it shows
#endif
#ifdef PROPS
uniform sampler2D glow_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // embers and lamps
#endif
uniform float shown_from = 0.0;
uniform float shown_to = 1000.0;

#ifdef CAVE
instance uniform float daylight = 1.0; // how much of it gets to where this stands
#endif

#ifdef INDOORS
uniform vec3 light_corner;
uniform vec3 light_size;
// Light in the rooms, worked out by Interior.cs: rgb is where it comes from, a how much there is.
uniform sampler3D day_shut : filter_linear, repeat_disable, hint_default_black;
uniform sampler3D day_open : filter_linear, repeat_disable, hint_default_black;
uniform sampler3D fire : filter_linear, repeat_disable, hint_default_black;
uniform float fire_energy = 1.0;
instance uniform vec4 house;   // where it stands, and its turn around +Y
instance uniform float opened; // doors, 0 to 1
#ifdef PROPS
instance uniform float pressed; // metres that the handle of the bellows is down
#endif
varying vec3 room;             // in the house's own coordinates

// What a surface gets of the light around it. Never less than a part, as the other walls shine on it too.
float facing(vec4 light, vec3 n) {
	return max(light.a + 1.4 * dot(light.rgb, n), 0.6 * light.a);
}
#endif

varying vec3 world;
varying flat float dither;  // as in plant.gdshaderinc: -1..0 fading in, 0..1 fading out, 2 = solid

void vertex() {
#ifdef INDOORS
	vec3 middle = house.xyz;
	float s = sin(house.w), c = cos(house.w);
	mat3 back = mat3(vec3(c, 0.0, s), vec3(0.0, 1.0, 0.0), vec3(-s, 0.0, c));
	if (UV2.y > 0.0) {
		// Flames lick, each house in its own time.
		float t = wind_time * 9.0 + house.x * 7.0 + VERTEX.x * 9.0;
		VERTEX += vec3(sin(t), 0.0, cos(t * 0.83)) * UV2.y * 0.13;
		VERTEX.y += UV2.y * 0.22 * sin(t * 1.37 + VERTEX.z * 11.0);
	}
#ifdef PROPS
	if (UV2.y < 0.0) VERTEX.y += UV2.y * pressed;
#endif
	room = back * (VERTEX - middle);
#else
	vec3 middle = MODEL_MATRIX[3].xyz;
#endif
	float dist = distance(middle, viewer);
	dither = 2.0;
	if (shown_from > 0.0 && dist < shown_from) dither = (dist - shown_from) / (shown_from * 0.08);
	if (dist > shown_to * 0.92) dither = (shown_to - dist) / (shown_to * 0.08);
	if (dist < shown_from * 0.92 || dist > shown_to) VERTEX = middle;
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
#ifdef CLOTH
	ALBEDO = mix(ALBEDO, pow(dye.rgb, vec3(2.2)) * dot(ALBEDO, vec3(0.3, 0.6, 0.1)) * 1.9, dye.a);
#endif
#if defined(PROPS) && defined(INDOORS)
	ALBEDO *= 1.3; // BadProps uses darker colours than the houses
#endif
	// The models carry no tangents: the screen tells which way the picture runs over the surface.
	// Which way is down on the screen differs between graphics APIs, hence the sign.
	vec3 px = dFdx(VERTEX), py = dFdy(VERTEX);
	vec2 tx = dFdx(UV), ty = dFdy(UV);
	vec3 qx = cross(NORMAL, px), qy = cross(py, NORMAL);
	vec3 tangent = qy * tx.x + qx * ty.x, down = qy * tx.y + qx * ty.y;
	float size = max(dot(tangent, tangent), dot(down, down));
	if (size > 0.0) {
		vec2 bump = texture(atlas_normal, UV).rg * 2.0 - 1.0;
		NORMAL = normalize((tangent * bump.x - down * bump.y) * sign(dot(cross(px, py), NORMAL)) / sqrt(size) + NORMAL * sqrt(max(1.0 - dot(bump, bump), 0.05)));
	}
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
#ifdef CAVE
	AO = daylight;
	AO_LIGHT_AFFECT = 0.0;
	EMISSION = texture(glow_map, UV).rgb * 0.8;
#endif
#ifdef INDOORS
	float s = sin(house.w), c = cos(house.w);
	mat3 back = mat3(vec3(c, 0.0, s), vec3(0.0, 1.0, 0.0), vec3(-s, 0.0, c));
	vec3 n = back * (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	vec3 at = (room + n * 0.12 - light_corner) / light_size;
	vec4 day = mix(texture(day_shut, at), texture(day_open, at), opened);
	vec4 glow = texture(fire, at);
	float flicker = 0.9 + 0.07 * sin(wind_time * 11.0 + house.x) + 0.05 * sin(wind_time * 17.3 + house.z) + 0.04 * sin(wind_time * 4.1);
	float inside = UV2.x > 1.5 ? opened : UV2.x; // the front of a door is only in the room while it stands open
	// Real rooms with such small windows get a hundredth of the daylight. A game wants more.
	AO = mix(1.0, 1.0 - exp(-0.15 - 24.0 * facing(day, n)), inside);
	EMISSION = ALBEDO * vec3(1.0, 0.58, 0.3) * facing(glow, n) * inside * flicker * fire_energy;
	// Daylight has been all over the wood before it gets here.
	ALBEDO *= mix(vec3(1.0), vec3(1.16, 1.0, 0.8), inside);
#ifdef PROPS
	EMISSION += texture(glow_map, UV).rgb * flicker * fire_energy;
#else
	// The chapel's stained glass, the one picture of a window that is not a hole. By day it shines.
	vec2 glass = (UV * 1024.0 - vec2(320.0, 784.0)) / vec2(64.0, 128.0);
	if (inside > 0.5 && clamp(glass, 0.0, 1.0) == glass) EMISSION += color * color * 1.6 * smoothstep(-0.1, 0.35, sun_direction.y);
#endif
	if (UV2.y > 0.0) EMISSION = mix(vec3(1.0, 0.5, 0.12), vec3(1.0, 0.16, 0.02), smoothstep(0.0, 0.3, UV2.y)) * 1.5 * fire_energy;
#endif
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
#ifdef CAVE
	if (LIGHT_IS_DIRECTIONAL) shade *= smoothstep(0.03, 0.3, daylight);
#endif
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
#ifdef CLOTH
	// The sun shines through sails. They would lie in their own shadow there, so only the clouds count.
	if (LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += max(-dot(NORMAL, LIGHT), 0.0) * 0.45 * cloud_shadow(world) * LIGHT_COLOR / PI;
#endif
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
