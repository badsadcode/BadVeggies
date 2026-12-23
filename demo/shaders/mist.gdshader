shader_type fog;
// Mist that pools over water and valley floors, thickest in the cool of the morning.
global uniform sampler2D cloud_map : repeat_enable, filter_linear_mipmap;
global uniform float wind_time;
uniform float air_density = 0.0009;
uniform float mist_density = 0.02;
uniform float mist_top = 26.0;

void fog() {
	vec3 p = WORLD_POSITION;
	float drift = textureLod(cloud_map, p.xz / 420.0 + wind_time * vec2(0.0035, 0.002), 0.0).g;
	float wisps = textureLod(cloud_map, p.xz / 95.0 + p.y * 0.01 - wind_time * vec2(0.006, 0.004), 0.0).g;
	float patches = smoothstep(0.38, 0.72, drift * 0.7 + wisps * 0.3);
	float mist = exp(-max(p.y - 1.0, 0.0) / mist_top) * patches;
	DENSITY = air_density + mist_density * mist;
	ALBEDO = vec3(0.92, 0.95, 1.0);
}
