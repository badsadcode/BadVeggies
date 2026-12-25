// The long waves of the open sea: height, then its slope along x and z. Swell.cs works out the same, so boats ride what is drawn.
vec3 swell(vec2 p) {
	const vec4 waves[4] = { vec4(0.864, 0.503, 38.0, 0.26), vec4(0.419, 0.908, 23.0, 0.13), vec4(0.941, -0.339, 13.0, 0.065), vec4(0.704, 0.710, 7.5, 0.03) };
	vec3 sum = vec3(0.0);
	for (int i = 0; i < 4; i++) {
		float k = 6.2831853 / waves[i].z;
		float at = k * dot(waves[i].xy, p) - sqrt(9.81 * k) * wind_time;
		sum += waves[i].w * vec3(sin(at), k * cos(at) * waves[i].xy);
	}
	return sum;
}

// How much of it gets here: none over shallows, a little in the inlet.
float swell_share(float bed, vec2 p) {
	return smoothstep(1.5, 11.0, -bed) * mix(0.2, 1.0, smoothstep(2000.0, 3000.0, length(p)));
}
