// The sea, and with FRESH defined the rivers and lakes.
#include "common.gdshaderinc"
#include "swell.gdshaderinc"
#include "surf.gdshaderinc"
#include "wake.gdshaderinc"
#include "splash.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D waves : filter_linear_mipmap_anisotropic, repeat_enable; // slope in rg
#ifdef FRESH
uniform vec3 absorption = vec3(0.55, 0.23, 0.28);
uniform vec3 scatter : source_color = vec3(0.045, 0.10, 0.075);
#else
uniform vec3 absorption = vec3(0.42, 0.11, 0.085);
uniform vec3 scatter : source_color = vec3(0.02, 0.09, 0.10);
#endif

uniform sampler2D height_map : filter_nearest, repeat_disable;
uniform float world_width = 8192.0;
uniform vec3 water_light; // colour of the deep, seen from below

uniform float surface = 0.0;  // height of the water at the viewer

varying vec3 world;
varying float share; // of the swell

#ifdef FRESH
varying vec2 current;  // metres a second
varying float lake;    // 1 in lakes
varying vec2 tilt;     // of the whole surface, where a stream runs downhill
varying vec3 little;   // where the bed is wider than the water: metres from its middle, from its spring, half its width
#include "river_rocks.gdshaderinc"

void vertex() {
	world = VERTEX;
	current = UV;
	lake = UV2.x;
	little = CUSTOM0.xyz;
	tilt = -NORMAL.xz / NORMAL.y;
}

// Something carried by the current. It cannot simply scroll: where the current turns or slows down that would tear it
// apart, so two copies slide a little way and take turns.
vec4 carried(vec2 p, vec2 way, float cycle) {
	float a = fract(wind_time / cycle), b = fract(a + 0.5);
	return mix(texture(waves, (p - way * (a - 0.5) * cycle)), texture(waves, (p - way * (b - 0.5) * cycle) + 0.37), abs(a * 2.0 - 1.0));
}
#else
void vertex() {
	float bed = land_height(height_map, world_width, VERTEX.xz), dist = distance(VERTEX, viewer), white;
	share = swell_share(bed, VERTEX.xz) * (1.0 - smoothstep(500.0, 1500.0, dist));
	vec2 foam;
	vec3 flat_water = VERTEX;
	VERTEX.y += swell(VERTEX.xz).x * share;
	// Far away the sheet is too coarse for surf. There only its light and foam are drawn.
	if (dist < 170.0) VERTEX.y += surf(VERTEX.xz, shore_at(VERTEX.xz), bed, foam) * (1.0 - smoothstep(90.0, 170.0, dist));
	if (dist < 170.0) for (int i = 0; i < 4; i++) VERTEX.y += bow_wave(i, in_ship(i, flat_water).xz, white);
	if (dist < 170.0) VERTEX.y += splash(flat_water.xz, white);
	world = VERTEX;
}

// Keeps the water out of the boats. Returns the foam they stir up, and tilts the water they push away.
float wash(float lap, float fine, inout vec2 slope) {
	float foam = 0.0;
	for (int i = 0; i < 4; i++) {
		vec4 way = ship_way[i], range = ship_range[i];
		if (way.x < 0.0) continue;
		vec3 s = in_ship(i, world);
		float speed = abs(way.y), pace = clamp(speed / 6.0, 0.0, 1.0);
		if (abs(s.x) > way.w * 2.0 + 50.0 || s.z > range.y + 3.0 || s.z < range.x - 90.0) continue;
		float room = hull_width(i, s.z, s.y);
		bool beside = s.z > range.x && s.z < range.y;
		if (beside && s.y < range.w && abs(s.x) < room) discard;
		// The pile at the bow and the arms it sends out.
		float white, other;
		float here = bow_wave(i, s.xz, white);
		vec2 tilt = (vec2(bow_wave(i, s.xz + vec2(0.12, 0.0), other), bow_wave(i, s.xz + vec2(0.0, 0.12), other)) - here) / 0.12;
		slope += tilt.x * ship_rows[i * 3].xz + tilt.y * ship_rows[i * 3 + 2].xz;
		foam = max(foam, smoothstep(0.0, 0.3, white) * smoothstep(0.0, 0.36, lap * 0.45 + fine * 0.55 - mix(0.60, 0.14, white)) * 0.9);
		if (beside) {
			// Along the hull.
			float off = abs(s.x) - room, aft = clamp((ship_line[i].x - s.z) / ship_line[i].y, 0.0, 1.0), broad = 0.12 + pace * (0.25 + 0.8 * aft);
			foam = max(foam, (1.0 - smoothstep(0.0, broad, off)) * (0.2 + pace * 0.7) * smoothstep(0.35, 0.6, fine * 0.6 + lap * 0.4 + 0.12 * pace) * smoothstep(0.0, 0.05, aft) * (1.0 - smoothstep(0.86, 1.0, aft)));
		}
		// Behind it a white trail that widens and fades.
		float behind = range.x + 2.2 - s.z;
		if (behind > 0.0 && speed > 0.3) {
			float x = abs(s.x - way.z * behind * behind * 0.5), wide = way.w * 0.7 + behind * 0.13;
			float fade = exp(-behind / (3.0 + speed * 5.0)) * pace;
			float trail = 1.0 - smoothstep(wide * 0.25, wide, x), arm = 1.0 - smoothstep(0.0, 0.35 + behind * 0.03, abs(x - wide));
			// Whole near the boat, then torn to patches.
			float torn = smoothstep(0.0, 0.34, lap * 0.6 + fine * 0.4 - mix(0.6, 0.3, fade));
			foam = max(foam, clamp(trail * 0.65 + arm * 0.5, 0.0, 1.0) * sqrt(fade) * torn * 0.7 * smoothstep(0.0, 2.5, behind));
		}
	}
	return min(foam, 1.0);
}

#endif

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
#ifdef FRESH
	// Far away the ground is too coarse for a river, and terrain.gdshader paints it instead.
	if (lake < 0.5 && hash12(FRAGCOORD.xy) < smoothstep(380.0, 440.0, dist)) discard;
	// A trickle on a bed that is wider than itself. The edge wanders a little.
	float edge_noise = texture(waves, world.xz / 4.3).b - 0.5 + (texture(waves, world.zx / 1.3).b - 0.5) * 0.4;
	float room = little.z * (1.0 + edge_noise * 0.9) - length(vec2(min(little.y - 1.2, 0.0), little.x + edge_noise * 0.8 * smoothstep(0.0, 8.0, little.y)));
	if (room <= 0.0) discard;
	float speed = length(current), rapid = smoothstep(1.1, 2.6, speed), moving = smoothstep(0.05, 0.4, speed);
	vec4 small = carried(world.xz / 3.1, current / 3.1, 2.2), large = carried(world.zx / 9.0, current.yx / 9.0, 3.4);
	// Foam is drawn out along the current.
	vec2 along = current / max(speed, 0.3) * 0.55;
	vec4 lacy = (carried(world.zx / 1.9, current.yx / 1.9, 1.7) + carried((world.xz + along).yx / 1.9, current.yx / 1.9, 1.7) + carried((world.xz - along).yx / 1.9, current.yx / 1.9, 1.7)) / 3.0;
	vec2 slope = tilt + wave_slope(world.xz) * strength * mix(0.45, 0.15, moving);
	slope += ((small.rg - 0.5) * 0.30 + (large.gr - 0.5) * 0.35) * mix(0.0, 1.0, moving) * (0.35 + 0.9 * rapid) / (1.0 + dist / 150.0);
	// Over stones quick water stands in waves that stay where they are.
	slope += (texture(waves, world.xz / 5.5).rg - 0.5) * rapid * 0.8 / (1.0 + dist / 200.0);
	float ring = 0.0, churn = 0.0;
	if (dist < 130.0) around_rocks(world.xz, current, small.b, slope, ring, churn);
	float bed_here = land_height(height_map, world_width, world.xz);
	bed_here = max(bed_here, world.y - room * 0.35);
#else
	vec2 slope = wave_slope(world.xz) * strength + swell(world.xz).yz * share;
	float broad = texture(waves, world.xz / 5.3 + wind_time * 0.02).b, fine = texture(waves, world.zx / 1.4 - wind_time * 0.03).b;
	float stirred = wash(broad, fine, slope);
	if (splash_count > 0 && dist < 500.0) {
		float white, other, here = splash(world.xz, white);
		slope += (vec2(splash(world.xz + vec2(0.06, 0.0), other), splash(world.xz + vec2(0.0, 0.06), other)) - here) / 0.06;
		stirred = max(stirred, smoothstep(0.0, 0.25, white) * smoothstep(0.0, 0.34, broad * 0.35 + fine * 0.65 - mix(0.62, 0.12, white)) * 0.95);
	}
	vec4 shore = shore_at(world.xz);
	float bed_here = land_height(height_map, world_width, world.xz);
	vec2 breakers = vec2(0.0), unused;
	if (shore.w > 0.02 && shore.x < 130.0 && dist < 2500.0) {
		float rise = surf(world.xz + shore.yz * 0.4, shore + vec4(0.4, 0.0, 0.0, 0.0), bed_here, unused) - surf(world.xz - shore.yz * 0.4, shore - vec4(0.4, 0.0, 0.0, 0.0), bed_here, unused);
		slope += shore.yz * clamp(rise / 0.8, -1.0, 1.0) * (1.0 - smoothstep(250.0, 700.0, dist));
		surf(world.xz, shore, bed_here, breakers);
	}
#endif
#ifdef FRESH
	vec2 ripple = slope - tilt;
	vec3 level = vec3(-tilt.x, 1.0, -tilt.y);
	// Where the ground comes through, nothing is left to mirror.
	float shown = smoothstep(0.0, 0.05, world.y - bed_here);
#else
	vec2 ripple = slope;
	vec3 level = vec3(0.0, 1.0, 0.0);
	float shown = 1.0;
#endif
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
	vec2 bent = SCREEN_UV + NORMAL.xy * 0.0 - ripple * vec2(1.0, -1.0) * 0.25 * clamp(straight, 0.0, 1.0) / max(1.0, dist * 0.08);
	vec3 bed = view_position(bent, INV_PROJECTION_MATRIX);
	if (bed.z > VERTEX.z) { bent = SCREEN_UV; bed = view_position(bent, INV_PROJECTION_MATRIX); }
	float path = distance(bed, VERTEX);
#ifdef FRESH
	path = path * smoothstep(0.0, 0.4, room) + 0.8 * smoothstep(0.0, 0.35, room) * (1.0 - smoothstep(1.5, 4.0, little.z));
#endif
	vec3 pass = exp(-absorption * path);
	vec3 below = textureLod(screen, bent, 0.0).rgb * pass;

	float fresnel = 0.02 + 0.98 * pow(1.0 - max(dot(NORMAL, VIEW), 0.0), 5.0);
	EMISSION = below * (1.0 - fresnel * shown);
	ALBEDO = scatter * (1.0 - pass);

#ifdef FRESH
	float film = world.y - bed_here;
	float threads = carried(world.zx / 0.83, current.yx / 0.83, 1.3).b;
	float lace = lacy.b * 0.40 + small.b * 0.25 + threads * 0.35, stones = texture(waves, world.xz / 6.5).b * 0.6 + texture(waves, world.zx / 17.0).b * 0.4;
	float white = rapid * (0.12 + 0.55 * smoothstep(0.40, 0.62, stones)) + smoothstep(2.4, 4.2, speed) * 0.28;
	white = max(white, (1.0 - smoothstep(0.02, 0.22, film)) * (0.12 * moving + 0.5 * rapid));
	// Behind stones the foam is torn to threads and drifts away; right at them it is dense.
	white = max(white, min(churn * 1.5, 0.95));
	float foam = smoothstep(0.0, 0.20, lace - mix(0.72, 0.33, clamp(white, 0.0, 1.0))) * smoothstep(0.0, 0.3, white);
	foam = max(foam, ring * smoothstep(0.22, 0.62, lace * 0.75 + ring * 0.42) * 0.95);
	float thin = smoothstep(0.0, 0.05, film);
	foam *= thin;
#else
	// Foam: what the surf leaves is torn to lace, and where water runs out over sand it has a bright, ragged edge.
	float film = world.y - bed_here;
	float lace = broad * 0.45 + fine * 0.55;
	// A crest does not break all along at once.
	float crest = floor(surf_phase(world.xz, shore.x) + 0.2);
	float stretch = texture(waves, world.xz / 71.0 + crest * vec2(0.37, 0.61)).b * 0.6 + texture(waves, world.zx / 23.0 + crest * vec2(0.71, 0.13)).b * 0.4;
	breakers *= mix(vec2(0.08, 0.4), vec2(1.0), smoothstep(0.40, 0.58, stretch));
	float foam = smoothstep(0.0, 0.25, lace - mix(0.80, 0.22, breakers.x)) * smoothstep(0.0, 0.2, breakers.x);
	foam = max(foam, 0.85 * smoothstep(0.0, 0.22, lace - mix(0.72, 0.30, breakers.y)) * smoothstep(0.0, 0.15, breakers.y));
	float edge = (1.0 - smoothstep(0.01, 0.07, film + (fine - 0.5) * 0.05)) * mix(0.10, 0.75, shore.w);
	foam = max(foam, edge * smoothstep(0.30, 0.55, lace + edge * 0.15));
	// It thins out to nothing instead of ending where the ground comes through.
	float thin = smoothstep(0.0, 0.02, film - fine * 0.012);
	foam = max(foam * thin, stirred);
#endif
	ALBEDO = mix(ALBEDO, vec3(0.75), foam);
	EMISSION *= 1.0 - foam;

	// Mountains and trees mirrored from the screen; the sky fills in where the ray leaves it.
	vec3 calm = normalize((VIEW_MATRIX * vec4(normalize(mix(level, n, 0.45)), 0.0)).xyz);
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
	RADIANCE = mirrored * thin;

	ROUGHNESS = mix(0.06 + 0.12 * smoothstep(100.0, 3000.0, dist), 0.8, foam);
	SPECULAR = 0.25 * thin;
	METALLIC = 0.0;
	}
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(vec3(world.x, max(world.y, 0.0), world.z)) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, max(ROUGHNESS, 0.12)) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
