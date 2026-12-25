shader_type spatial;
render_mode world_vertex_coords, cull_disabled, depth_draw_always;
#include "common.gdshaderinc"
#include "swell.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D waves : filter_linear_mipmap_anisotropic, repeat_enable; // slope in rg
uniform vec3 absorption = vec3(0.42, 0.11, 0.085);
uniform vec3 scatter : source_color = vec3(0.02, 0.09, 0.10);

uniform sampler2D height_map : filter_nearest, repeat_disable;
uniform float world_width = 8192.0;
uniform vec3 water_light; // colour of the deep, seen from below

uniform float surface = 0.0;  // height of the water at the viewer

// The nearest boats: from the world into the boat (three rows each), what its inside covers (aft, fore, lowest, highest),
// and layer of ship_inside or -1, speed, bend of the wake, half the beam.
uniform vec4 ship_rows[12];
uniform vec4 ship_range[4];
uniform vec4 ship_way[4];
uniform sampler2DArray ship_inside : filter_linear, repeat_disable; // half the width by station and height

varying vec3 world;
varying float share; // of the swell

void vertex() {
	share = swell_share(land_height(height_map, world_width, VERTEX.xz), VERTEX.xz) * (1.0 - smoothstep(500.0, 1500.0, distance(VERTEX, viewer)));
	VERTEX.y += swell(VERTEX.xz).x * share;
	world = VERTEX;
}

// Keeps the water out of the boats. Returns the foam they stir up.
float wash(float lap, float fine) {
	float foam = 0.0;
	for (int i = 0; i < 4; i++) {
		vec4 way = ship_way[i], range = ship_range[i];
		if (way.x < 0.0) continue;
		vec3 s = vec3(dot(ship_rows[i * 3], vec4(world, 1.0)), dot(ship_rows[i * 3 + 1], vec4(world, 1.0)), dot(ship_rows[i * 3 + 2], vec4(world, 1.0)));
		float speed = abs(way.y), pace = clamp(speed / 6.0, 0.0, 1.0);
		if (abs(s.x) > way.w * 2.0 + 40.0 || s.z > range.y + 2.0 || s.z < range.x - 90.0) continue;
		vec2 at = vec2((s.z - range.x) / (range.y - range.x), (s.y - range.z) / (range.w - range.z));
		vec2 cells = vec2(textureSize(ship_inside, 0).xy);
		float room = textureLod(ship_inside, vec3((clamp(at, 0.0, 1.0) * (cells - 1.0) + 0.5) / cells, way.x), 0.0).r;
		if (at.x > 0.0 && at.x < 1.0 && at.y < 1.0 && abs(s.x) < room) discard;
		// Along the hull, most of it at the bow.
		if (at.x > 0.0 && at.x < 1.0) {
			float off = abs(s.x) - room, broad = 0.12 + pace * (0.25 + 1.1 * (1.0 - at.x));
			foam = max(foam, (1.0 - smoothstep(0.0, broad, off)) * (0.2 + pace * 0.8) * smoothstep(0.35, 0.6, fine * 0.6 + lap * 0.4 + 0.12 * pace) * smoothstep(0.0, 0.14, at.x));
		}
		// Behind it a trail that widens and fades, with two arms.
		float behind = range.x + 2.2 - s.z;
		if (behind > 0.0 && speed > 0.3) {
			float x = abs(s.x - way.z * behind * behind * 0.5), wide = way.w * 0.7 + behind * 0.13;
			float fade = exp(-behind / (3.0 + speed * 5.0)) * pace;
			float trail = 1.0 - smoothstep(wide * 0.25, wide, x), arm = 1.0 - smoothstep(0.0, 0.35 + behind * 0.03, abs(x - wide));
			// Whole near the boat, then torn to patches.
			float torn = smoothstep(0.0, 0.34, lap * 0.6 + fine * 0.4 - mix(0.6, 0.3, fade));
			foam = max(foam, clamp(trail * 0.6 + arm * 0.7, 0.0, 1.0) * sqrt(fade) * torn * 0.7 * smoothstep(0.0, 2.5, behind));
		}
	}
	return min(foam, 1.0);
}

vec2 wave_slope(vec2 p) {
	vec2 s = texture(waves, p / 9.0 + wind_time * vec2(0.030, 0.014)).rg - 0.5;
	s += texture(waves, p.yx / 23.0 - wind_time * vec2(0.013, 0.019)).rg - 0.5;
	s += (texture(waves, p / 97.0 + wind_time * vec2(0.006, -0.005)).rg - 0.5) * 1.2;
	return s;
}

vec3 view_position(vec2 uv, mat4 inverse_projection) {
	vec4 p = inverse_projection * vec4(uv * 2.0 - 1.0, textureLod(depth, uv, 0.0).r, 1.0);
	return p.xyz / p.w;
}

void fragment() {
	float dist = distance(world, viewer);
	float gust = texture(cloud_map, world.xz / 900.0 - wind_time * 0.002).g;
	float strength = mix(0.10, 0.30, smoothstep(0.3, 0.65, gust)) / (1.0 + dist / 900.0);
	vec2 slope = wave_slope(world.xz) * strength + swell(world.xz).yz * share;
	float stirred = wash(texture(waves, world.xz / 5.3 + wind_time * 0.02).b, texture(waves, world.zx / 1.4 - wind_time * 0.03).b);
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	if (viewer.y < surface) {
		// Looking up from below: a round window onto the sky and shore, and around it the deep mirrored.
		vec3 up = normalize((VIEW_MATRIX * vec4(normalize(vec3(-slope.x * 1.6, 1.0, -slope.y * 1.6)), 0.0)).xyz);
		float steep = clamp(dot(-VIEW, up), 0.0, 1.0);
		float window = smoothstep(0.62, 0.74, steep); // light bends too far to get out at more than 49 degrees
		vec3 above = textureLod(screen, clamp(SCREEN_UV + slope * 0.35, vec2(0.002), vec2(0.998)), 0.0).rgb;
		EMISSION = mix(water_light * 0.8, above * vec3(0.55, 0.9, 0.9), window);
		ALBEDO = vec3(0.0);
		NORMAL = -NORMAL;
		ROUGHNESS = 1.0;
		SPECULAR = 0.0;
	} else {
	// What lies below, bent by the waves, swallowed by depth.
	float straight = -view_position(SCREEN_UV, INV_PROJECTION_MATRIX).z + VERTEX.z;
	vec2 bent = SCREEN_UV + NORMAL.xy * 0.0 - slope * vec2(1.0, -1.0) * 0.25 * clamp(straight, 0.0, 1.0) / max(1.0, dist * 0.08);
	vec3 bed = view_position(bent, INV_PROJECTION_MATRIX);
	if (bed.z > VERTEX.z) { bent = SCREEN_UV; bed = view_position(bent, INV_PROJECTION_MATRIX); }
	float path = distance(bed, VERTEX);
	vec3 pass = exp(-absorption * path);
	vec3 below = textureLod(screen, bent, 0.0).rgb * pass;

	float fresnel = 0.02 + 0.98 * pow(1.0 - max(dot(NORMAL, VIEW), 0.0), 5.0);
	EMISSION = below * (1.0 - fresnel);
	ALBEDO = scatter * (1.0 - pass);

	// Foam where it gets shallow.
	// Only the bed counts: a frog under the surface is no beach.
	vec3 ground = (INV_VIEW_MATRIX * vec4(bed, 1.0)).xyz;
	float level = min(ground.y, land_height(height_map, world_width, ground.xz));
	float shallow = 1.0 - smoothstep(0.0, 0.75, -level);
	float lap = texture(waves, world.xz / 5.0 + wind_time * 0.03).b + 0.35 * sin(level * 9.0 + wind_time * 1.1);
	float foam = shallow * smoothstep(0.52, 0.8, lap * (0.6 + shallow * 0.6));
	// No surf in the inlet or on the ponds of the swamp.
	foam *= mix(0.12, 1.0, smoothstep(2000.0, 2300.0, length(world.xz)) * smoothstep(220.0, 300.0, distance(world.xz, vec2(2970.0, -430.0))));
	foam = max(foam, stirred);
	ALBEDO = mix(ALBEDO, vec3(0.75), foam);
	EMISSION *= 1.0 - foam;

	// Mountains and trees mirrored from the screen; the sky fills in where the ray leaves it.
	vec3 calm = normalize((VIEW_MATRIX * vec4(normalize(mix(vec3(0.0, 1.0, 0.0), n, 0.45)), 0.0)).xyz);
	vec3 ray = reflect(-VIEW, calm);
	float stride = max(dist * 0.03, 0.4), t = stride * (0.4 + hash12(FRAGCOORD.xy + fract(TIME) * 61.0) * 0.8);
	vec4 mirrored = vec4(0.0);
	for (int i = 0; i < 28; i++) {
		vec3 p = VERTEX + ray * t;
		vec4 clip = PROJECTION_MATRIX * vec4(p, 1.0);
		vec2 uv = clip.xy / clip.w * 0.5 + 0.5;
		if (clip.w <= 0.0 || any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) break;
		float behind = view_position(uv, INV_PROJECTION_MATRIX).z - p.z;
		if (behind > 0.0 && behind < stride * 3.0 + t * 0.25) {
			vec2 edge = smoothstep(vec2(0.0), vec2(0.12), uv) * smoothstep(vec2(0.0), vec2(0.06), 1.0 - uv);
			mirrored = vec4(textureLod(screen, uv, 1.0).rgb, edge.x * edge.y);
			break;
		}
		t += stride;
		stride *= 1.17;
	}
	RADIANCE = mirrored;

	ROUGHNESS = mix(0.06 + 0.12 * smoothstep(100.0, 3000.0, dist), 0.8, foam);
	SPECULAR = 0.25;
	METALLIC = 0.0;
	}
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, max(ROUGHNESS, 0.12)) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
