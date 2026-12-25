// What stays on the water where something has jumped out of it or fallen in: rings that run away, a mound that
// rises after the fall, and a patch of foam. Spray.cs says where.
uniform vec4 splashes[8]; // x, z, metres across, seconds ago
uniform int splash_count = 0;

// Height at p. white: how much foam lies there.
float splash(vec2 p, out float white) {
	white = 0.0;
	float y = 0.0;
	for (int i = 0; i < splash_count; i++) {
		float size = splashes[i].z, t = splashes[i].w;
		vec2 to = p - splashes[i].xy;
		if (dot(to, to) > 40.0 * 40.0) continue;
		// No splash is quite round.
		float turn = atan(to.y, to.x), odd = float(i) * 1.7 + splashes[i].x;
		float d = length(to) * (1.0 + 0.05 * sin(turn * 3.0 + odd) + 0.035 * sin(turn * 7.0 - odd * 2.0)), uneven = 0.65 + 0.35 * sin(turn * 5.0 + odd * 3.0);
		float front = size * 0.3 + t * (0.5 + 0.9 * sqrt(size)), wide = 0.30 * size + 0.12, behind = front - d;
		if (behind < -wide) continue;
		float calm = exp(-t / (0.8 + 0.3 * size));
		float train = smoothstep(-wide, 0.0, behind) * exp(-max(behind, 0.0) / (wide * 2.4));
		y += 0.017 * size * calm * uneven * train * cos(6.28318 * behind / wide);
		float beat = sqrt(size) * 0.42, late = (t - beat) / (beat * 0.45), near = d / (size * 0.22);
		y += 0.07 * size * exp(-late * late - near * near);
		float patch_size = size * (0.32 + 0.42 * (1.0 - exp(-t * 1.6)));
		float foam = (1.0 - smoothstep(patch_size * 0.45, patch_size, d)) * exp(-t / (1.6 + 0.55 * size)) * smoothstep(0.0, 0.1, t);
		white = max(white, max(foam, 0.6 * uneven * train * exp(-t * 2.0)));
	}
	return y;
}
