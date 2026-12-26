// Stones that stand in a river: the water piles up in front of them, slides off to both sides and tumbles behind.
// Worked out for every pixel from where each stone really stands; on the water's own coarse mesh foam would come out in triangles.
uniform vec4 river_rocks[32];  // x, z, mean radius at the waterline, weight
uniform vec4 river_rims_a[32]; // the radius in eight directions, from +x towards +z
uniform vec4 river_rims_b[32];
uniform int river_rock_count = 0;

// ring: foam that hugs the stones. churn: broken foam behind them. slope: how the surface leans, along x and z.
void around_rocks(vec2 p, vec2 stream, float wobble, inout vec2 slope, out float ring, out float churn) {
	ring = 0.0;
	churn = 0.0;
	float speed = length(stream);
	vec2 way = speed > 0.02 ? stream / speed : vec2(1.0, 0.0), side = vec2(-way.y, way.x);
	float press = smoothstep(0.1, 1.6, speed);
	for (int i = 0; i < river_rock_count; i++) {
		vec2 to = p - river_rocks[i].xy;
		float r = river_rocks[i].z, far = r * 7.0 + 0.8;
		if (dot(to, to) > far * far) continue;
		float d = length(to), weight = river_rocks[i].w;
		// Where its rim is in this direction.
		float turn = fract(atan(to.y, to.x) / 6.2831853 + 1.0) * 8.0;
		int k = int(turn), next = (k + 1) % 8;
		float here = k < 4 ? river_rims_a[i][k] : river_rims_b[i][k - 4], then = next < 4 ? river_rims_a[i][next] : river_rims_b[i][next - 4];
		float gap = d - mix(here, then, smoothstep(0.0, 1.0, fract(turn)));
		float a = dot(to, way) / r, c = dot(to, side) / r; // downstream and across, in radii
		float front = clamp(-dot(to, way) / max(d, 0.01), 0.0, 1.0);
		float broad = (0.05 + 0.10 * press + 0.05 * min(r, 1.0)) * (1.0 + 1.3 * front * press) * (0.7 + 0.8 * wobble);
		ring = max(ring, (1.0 - smoothstep(broad * 0.25, broad, gap)) * weight * mix(0.55, 1.0, press));
		// Two arms that open downstream, and tumbling water between them.
		float after = max(a, 0.0), behind = smoothstep(-0.1, 0.7, a), narrow = mix(0.50, 0.24, press);
		float arm = exp(-pow((abs(c) - 0.95 - after * narrow) / (0.22 + after * 0.07), 2.0)) * smoothstep(-0.5, 0.3, a) * exp(-after * mix(0.7, 0.26, press));
		float core = exp(-c * c / (0.55 + after * 0.10)) * behind * exp(-after * mix(0.6, 0.24, press));
		float ends = 1.0 - smoothstep(4.5, 6.8, d / r);
		churn = max(churn, max(arm * 0.85, core * 0.9) * ends * smoothstep(0.06, 0.7, speed) * weight);
		// A cushion in front, a hollow behind, and waves that stand off the shoulders.
		float lift = min(r, 0.8) * press * weight * ends * 0.55;
		slope += way * lift * (front * exp(-max(gap, 0.0) / (r * 0.5)) - 0.7 * core * cos(after * 3.2));
		slope += side * sign(c) * lift * arm * 0.9;
	}
}
