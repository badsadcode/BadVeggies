// Shared by everything that stands in the sun.
global uniform vec3 viewer;         // camera position; also right in shadow passes, where the engine's is the light's
global uniform vec3 sun_direction;  // towards the sun
global uniform float wind_time;
global uniform vec2 cloud_offset;
global uniform float cloud_cover;
global uniform sampler2D cloud_map : repeat_enable, filter_linear_mipmap;

const float CLOUD_BASE = 1500.0;
const float CLOUD_TOP = 2500.0;
const float CLOUD_TILE = 14000.0;

float hash12(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

// How much cloud stands over a point, 0 to 1. The sky draws the same map, so shadows match the clouds.
float cloud_coverage(vec2 xz, float lod) {
	float shape = textureLod(cloud_map, (xz + cloud_offset) / CLOUD_TILE, lod).r;
	return smoothstep(1.0 - cloud_cover, 1.0 - cloud_cover + 0.32, shape);
}

// The way to the sun as seen from under water, where its light comes in steeper.
vec3 under_sun() {
	vec2 flat_part = sun_direction.xz / 1.33;
	return vec3(flat_part.x, sqrt(max(1.0 - dot(flat_part, flat_part), 0.05)), flat_part.y);
}

// The net of light that waves throw on whatever lies below them. 1 on average.
float caustics(vec3 world) {
	float down = -world.y;
	vec3 sun = under_sun();
	vec2 p = (world.xz + sun.xz / sun.y * down) * 1.5;
	p = mod(p, TAU) - 250.0;
	vec2 i = p;
	float c = 1.0, t = wind_time * 0.7;
	for (int n = 0; n < 4; n++) {
		float s = t * (1.0 - 3.5 / float(n + 1));
		i = p + vec2(cos(s - i.x) + sin(s + i.y), sin(s - i.y) + cos(s + i.x));
		c += 1.0 / length(vec2(p.x / (sin(i.x + s) / 0.005), p.y / (cos(i.y + s) / 0.005)));
	}
	c = pow(abs(1.17 - pow(c / 4.0, 1.4)), 8.0);
	// Sharp where it is shallow, washed out in the deep, and gone when the sun is.
	float shows = smoothstep(0.15, 0.9, down) * exp(-down * 0.03) * smoothstep(0.05, 0.3, sun_direction.y);
	return mix(1.0, 0.45 + 4.2 * min(c, 1.5), shows);
}

float cloud_shadow(vec3 world) {
	vec3 d = sun_direction / max(sun_direction.y, 0.08);
	float net = world.y < -0.15 && distance(world, viewer) < 90.0 ? mix(caustics(world), 1.0, smoothstep(45.0, 90.0, distance(world, viewer))) : 1.0;
	return net * (1.0 - 0.8 * cloud_coverage(world.xz + d.xz * (CLOUD_BASE + 250.0 - world.y), 1.0));
}

// Broad colour drift over the land. Ground and grass both use it, so they agree.
vec3 meadow_tint(vec2 xz) {
	float a = textureLod(cloud_map, xz / 700.0, 1.0).g;
	float b = textureLod(cloud_map, xz / 170.0 + 0.37, 0.0).g;
	float dry = clamp((a * 0.65 + b * 0.35 - 0.36) * 3.0, 0.0, 1.0);
	return mix(vec3(0.72, 0.98, 0.70), vec3(1.32, 1.12, 0.72), dry);
}

// What people did to the ground, see Earthworks.cs: x = how much higher it is, y = how bare. Squares of 16 m, a sample every half metre.
global uniform sampler2D dig_pages : filter_nearest, repeat_disable;       // number of the square plus one, 0 where nobody dug
global uniform sampler2DArray dig_tiles : filter_nearest, repeat_disable;

vec2 dug(vec2 xz) {
	vec2 t = (xz + 4096.0) / 16.0;
	if (any(lessThan(t, vec2(0.0))) || any(greaterThanEqual(t, vec2(512.0)))) return vec2(0.0);
	int layer = int(texelFetch(dig_pages, ivec2(t), 0).r + 0.5) - 1;
	if (layer < 0) return vec2(0.0);
	t = fract(t) * 32.0;
	ivec2 i = min(ivec2(t), ivec2(31));
	vec2 f = t - vec2(i);
	vec2 a = texelFetch(dig_tiles, ivec3(i, layer), 0).rg, b = texelFetch(dig_tiles, ivec3(i + ivec2(1, 0), layer), 0).rg;
	vec2 c = texelFetch(dig_tiles, ivec3(i + ivec2(0, 1), layer), 0).rg, d = texelFetch(dig_tiles, ivec3(i + ivec2(1, 1), layer), 0).rg;
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// Exactly the height the terrain mesh has up close.
float land_height(sampler2D map, float width, vec2 xz) {
	vec2 size = vec2(textureSize(map, 0));
	vec2 t = clamp((xz + width * 0.5) / width * size, vec2(0.0), size - 1.001);
	ivec2 i = ivec2(t);
	vec2 f = t - vec2(i);
	float a = texelFetch(map, i, 0).r, b = texelFetch(map, i + ivec2(1, 0), 0).r;
	float c = texelFetch(map, i + ivec2(0, 1), 0).r, d = texelFetch(map, i + ivec2(1, 1), 0).r;
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y) + dug(xz).x;
}

float ggx(vec3 n, vec3 v, vec3 l, float roughness) {
	vec3 h = normalize(v + l);
	float a = roughness * roughness, a2 = a * a;
	float nh = max(dot(n, h), 0.0), nl = max(dot(n, l), 0.0), nv = max(dot(n, v), 1e-4);
	float d = nh * nh * (a2 - 1.0) + 1.0;
	float g = 0.5 / mix(2.0 * nl * nv, nl + nv, a);
	float f = 0.04 + 0.96 * pow(1.0 - max(dot(l, h), 0.0), 5.0);
	return min(a2 / (PI * d * d) * g * f * nl, 8.0);
}
