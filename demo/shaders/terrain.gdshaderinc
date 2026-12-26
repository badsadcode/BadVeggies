// The ground. With HOLE defined it leaves out the mouth of a cave.
#include "common.gdshaderinc"

uniform sampler2D height_map : filter_nearest, repeat_disable;
uniform sampler2D normal_map : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D control_map : filter_linear_mipmap_anisotropic, repeat_disable; // forest, flow, openness, climate
uniform sampler2DArray layer_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // a = height
uniform sampler2DArray layer_normal : filter_linear_mipmap_anisotropic, repeat_enable;              // xy, roughness, cavity
uniform sampler2D village_ground : source_color, filter_linear_mipmap_anisotropic, repeat_disable; // a = how much grass is gone
uniform sampler2D water_map : filter_linear_mipmap_anisotropic, repeat_disable; // 0.5 along the banks of rivers, 1 in them
uniform vec3 village_area; // middle x and z, size
uniform float world_width = 8192.0;
uniform float lod_reach = 4.0; // a patch is used up to this many times its own size

#ifdef HOLE
uniform vec2 hole[64];
uniform int hole_corners = 0;
bool in_hole(vec2 p) {
	bool inside = false;
	for (int i = 0, j = hole_corners - 1; i < hole_corners; j = i++) {
		vec2 a = hole[i], b = hole[j];
		if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
	}
	return inside;
}
#endif

varying vec3 world;

vec2 map_uv(vec2 xz) { return (xz + world_width * 0.5) / world_width + 0.5 / vec2(textureSize(height_map, 0)); }

void vertex() {
	// Patches of every size share one 32 x 32 grid. Near the end of its reach a patch folds onto the next coarser grid,
	// so neighbours of different sizes meet without cracks or pops.
	float size = length(MODEL_MATRIX[0].xyz), quad = size / 32.0;
	float reach = size * lod_reach;
	float fold = smoothstep(reach * 0.87, reach * 0.99, distance(VERTEX.xz, viewer.xz));
	vec2 odd = mod(round(UV * 32.0), 2.0);
	VERTEX.xz -= odd * quad * fold;
	VERTEX.y = land_height(height_map, world_width, VERTEX.xz);
	world = VERTEX;
	NORMAL = vec3(0.0, 1.0, 0.0);
}

struct Layer { vec3 albedo; float height; vec3 bump; float roughness; float cavity; };

Layer sample_layer(vec2 uv, float layer) {
	vec4 a = texture(layer_albedo, vec3(uv, layer)), n = texture(layer_normal, vec3(uv, layer));
	vec2 xy = n.xy * 2.0 - 1.0;
	return Layer(a.rgb, a.a, vec3(xy.x, sqrt(max(1.0 - dot(xy, xy), 0.05)), xy.y), n.z, n.w);
}

Layer blend(Layer a, Layer b, float t) {
	return Layer(mix(a.albedo, b.albedo, t), mix(a.height, b.height, t), mix(a.bump, b.bump, t), mix(a.roughness, b.roughness, t), mix(a.cavity, b.cavity, t));
}

// The same texture at two scales, swapped with distance: detail up close, no obvious tiling far away.
Layer ground(float layer, float far) {
	Layer near_layer = sample_layer(world.xz / 2.6, layer);
	Layer wide = sample_layer(mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * world.xz / 17.0, layer);
	return blend(near_layer, wide, 0.3 + 0.6 * far);
}

float over(float weight, float upper, float lower) { return clamp((weight * 1.5 - 0.25 + (upper - lower) * 0.7 - 0.1) * 2.2, 0.0, 1.0) * step(0.01, weight); }

void fragment() {
#ifdef HOLE
	if (in_hole(world.xz)) discard;
#endif
	float dist = distance(world, viewer);
	float far = smoothstep(15.0, 160.0, dist);
	vec2 uv = map_uv(world.xz);
	vec2 slope = texture(normal_map, uv).rg;
	vec3 up = normalize(vec3(-slope.x, 1.0, -slope.y));
	vec4 control = texture(control_map, uv);
	vec2 works = dist < 900.0 ? dug(world.xz) : vec2(0.0);
	float steep = length(slope);
	float patchy = texture(cloud_map, world.xz / 300.0).g - 0.45;
	float fine = texture(cloud_map, world.xz / 37.0).g - 0.45;

	Layer g = ground(0.0, far);
	float parched = smoothstep(0.6, 0.95, control.a + fine * 0.15), swamp = 1.0 - smoothstep(0.08, 0.3, control.a);
	g.albedo *= mix(meadow_tint(world.xz), vec3(2.5, 1.25, 0.95) * (1.0 + patchy * 0.7), parched);
	g.albedo *= mix(vec3(1.0), vec3(0.62, 0.6, 0.6), swamp);
	float forest = control.r;
	Layer litter = ground(1.0, far);
	g = blend(g, litter, over(smoothstep(0.35, 0.9, forest + fine * 0.8), litter.height, g.height));
	// Under a closed canopy less light arrives than the shadow map alone would say from afar.
	g.albedo *= mix(1.0, 0.6, forest * smoothstep(250.0, 900.0, dist));

	// Roads, yards and fields of the village: its colours on the grain of our gravel.
	vec2 there = (world.xz - village_area.xy) / village_area.z + 0.5;
	if (all(lessThan(abs(there - 0.5), vec2(0.499)))) {
		vec4 paint = texture(village_ground, there);
		Layer earth = ground(3.0, far);
		earth.albedo = paint.rgb * 0.55 * (0.7 + 0.6 * earth.height);
		earth.bump = mix(vec3(0.0, 1.0, 0.0), earth.bump, 0.5);
		g = blend(g, earth, smoothstep(0.04, 0.9, paint.a + (earth.height - g.height) * 0.25 * step(0.04, paint.a)));
	}

	float altitude = world.y + patchy * 120.0 + fine * 30.0;
	float alpine = smoothstep(330.0, 640.0, altitude);
	g.albedo = mix(g.albedo, g.albedo * vec3(1.05, 0.92, 0.80), alpine);

	float gravel_weight = max(smoothstep(0.62, 0.86, control.g + fine * 0.3) * (1.0 - forest * 0.6), 1.0 - smoothstep(1.4, 3.6, world.y + fine * 3.0 + patchy * 2.0));
	Layer gravel = ground(3.0, far);
	gravel_weight *= 1.0 - swamp * 0.9; // mud instead
	g = blend(g, gravel, over(gravel_weight, gravel.height, g.height));

	float rock_weight = smoothstep(0.62, 0.98, steep + fine * 0.45 + patchy * 0.3 + alpine * 0.25);
	if (rock_weight > 0.01) {
		vec3 w = pow(abs(up), vec3(4.0));
		w /= w.x + w.y + w.z;
		vec3 p = world / 7.5, q = world / 41.0;
		Layer rx = blend(sample_layer(p.zy, 2.0), sample_layer(q.zy, 2.0), 0.4 + 0.4 * far);
		Layer ry = blend(sample_layer(p.xz, 2.0), sample_layer(q.xz, 2.0), 0.4 + 0.4 * far);
		Layer rz = blend(sample_layer(p.xy, 2.0), sample_layer(q.xy, 2.0), 0.4 + 0.4 * far);
		Layer rock;
		rock.albedo = rx.albedo * w.x + ry.albedo * w.y + rz.albedo * w.z;
		rock.height = rx.height * w.x + ry.height * w.y + rz.height * w.z;
		rock.roughness = rx.roughness * w.x + ry.roughness * w.y + rz.roughness * w.z;
		rock.cavity = rx.cavity * w.x + ry.cavity * w.y + rz.cavity * w.z;
		// Bumps as offsets from each face's own normal, brought back around the ground's normal.
		vec3 b = vec3(0.0, rx.bump.z, rx.bump.x) * w.x + vec3(ry.bump.x, 0.0, ry.bump.z) * w.y + vec3(rz.bump.x, rz.bump.z, 0.0) * w.z;
		rock.bump = vec3(b.x, 1.0, b.z);
		rock.albedo *= 0.85 + patchy * 0.6;
		g = blend(g, rock, over(rock_weight, rock.height, g.height));
	}

	float snow = smoothstep(560.0, 650.0, altitude) * (1.0 - smoothstep(0.95, 1.35, steep + fine * 0.5));
	snow = clamp(snow * 1.6 - g.height * 0.5, 0.0, 1.0);
	g = blend(g, Layer(vec3(0.82, 0.86, 0.92), 1.0, vec3(fine * 0.15, 1.0, patchy * 0.15), 0.55, 1.0), snow);

	// Where somebody dug: brown earth, and stones further down.
	if (works.y > 0.01 || abs(works.x) > 0.01) {
		slope += vec2(dug(world.xz + vec2(0.5, 0.0)).x - dug(world.xz - vec2(0.5, 0.0)).x, dug(world.xz + vec2(0.0, 0.5)).x - dug(world.xz - vec2(0.0, 0.5)).x);
		up = normalize(vec3(-slope.x, 1.0, -slope.y));
		vec3 w = pow(abs(up), vec3(3.0));
		w /= w.x + w.y + w.z;
		Layer sx = sample_layer(world.zy / 2.1, 3.0), sy = sample_layer(world.xz / 2.1, 3.0), sz = sample_layer(world.xy / 2.1, 3.0);
		Layer soil = blend(blend(sy, sx, w.x / max(w.x + w.y, 0.001)), sz, w.z);
		soil.bump = mix(vec3(0.0, 1.0, 0.0), soil.bump, 0.8);
		float lumps = dot(soil.albedo, vec3(0.33)) * 3.2, deep = smoothstep(1.2, 3.6, -works.x + fine * 1.5 + (soil.height - 0.5) * 1.2);
		vec3 dirt = mix(vec3(0.105, 0.066, 0.038), vec3(0.17, 0.112, 0.066), clamp(soil.height * 0.8 + patchy, 0.0, 1.0));
		soil.albedo = mix(dirt * (0.55 + 0.6 * lumps), soil.albedo * vec3(0.62, 0.55, 0.47), deep);
		soil.cavity *= mix(1.0, 0.62, smoothstep(0.3, 4.0, -works.x)); // less sky down there
		g = blend(g, soil, smoothstep(0.12, 0.62, works.y + (soil.height - g.height) * 0.35 * step(0.02, works.y)));
	}

	// Waves keep the lowest strip wet: darker and shinier.
	float wet = 1.0 - smoothstep(0.35, 1.3, world.y + fine);
	wet = max(wet, smoothstep(0.86, 0.98, control.g + fine * 0.2) * (1.0 - rock_weight) * 0.8);
	ALBEDO = g.albedo * mix(1.0, 0.45, wet);
	ROUGHNESS = mix(g.roughness, 0.22, wet);
	SPECULAR = mix(0.35, 0.5, wet);
	AO = control.b * mix(1.0, g.cavity, 0.8);
	AO_LIGHT_AFFECT = 0.25;

	// From far off, where this ground is too coarse to have a river bed.
	float river = smoothstep(0.3, 0.6, texture(water_map, uv).r) * smoothstep(340.0, 420.0, dist);
	ALBEDO = mix(ALBEDO, vec3(0.012, 0.035, 0.035), river);
	ROUGHNESS = mix(ROUGHNESS, 0.12, river);
	SPECULAR = mix(SPECULAR, 0.5, river);
	up = mix(up, vec3(0.0, 1.0, 0.0), river);
	g.bump *= 1.0 - river;

	vec3 bump = vec3(g.bump.x, 0.0, g.bump.z) * mix(1.0, 0.7, far);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(up + bump), 0.0)).xyz);
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
