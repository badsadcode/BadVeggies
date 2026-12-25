// Surf on open beaches. Waves slow down in the shallows, so they close up and swing round to face the beach. They grow,
// break where they get too tall for the depth, and what is left runs up the sand and slides back.
// Swell.cs works out the same height, so boats and swimmers ride what is drawn.
uniform sampler2D shore_map : filter_linear, repeat_disable; // Shore.cs: metres out to sea, the way out (x, z), openness

const float SURF_PERIOD = 7.0; // seconds between waves

vec4 shore_at(vec2 p) {
	return textureLod(shore_map, (p / 8192.0 + 0.5) + 0.5 / 1024.0, 0.0);
}

// Grows by one with every wave that passes.
float surf_phase(vec2 p, float off) {
	float wobble = 0.28 * sin(p.x / 41.0 + 1.3 * sin(p.y / 67.0)) + 0.22 * sin(p.y / 37.0 + 1.7 * sin(p.x / 53.0));
	return (wind_time + 3.89 * sqrt(max(off, 0.0) + 8.0)) / SURF_PERIOD + wobble;
}

// How tall wave n is before the bottom limits it. No two are the same, nor is one all along its crest.
float surf_size(vec2 p, float n, float open) {
	return 0.65 * open * (0.45 + 0.55 * fract(n * 0.618034)) * (0.75 + 0.25 * sin(p.x / 29.0 + p.y / 23.0 + n * 2.4));
}

// foam: x fresh and white, y the lace it leaves behind.
float surf(vec2 p, vec4 shore, float bed, out vec2 foam) {
	foam = vec2(0.0);
	float off = shore.x, open = shore.w;
	if (open < 0.02 || off > 130.0 || off < -45.0) return 0.0;
	float phase = surf_phase(p, off), n = floor(phase), since = phase - n; // 0 on the crest, growing behind it
	float limit = 0.6 * max(-bed, 0.0), far = 1.0 - smoothstep(70.0, 130.0, off);
	float here = surf_size(p, n, open) * far, next = surf_size(p, n + 1.0, open) * far;
	float steep = 1.0 - smoothstep(12.0, 60.0, off);
	float back = pow(max(1.0 - since / 0.85, 0.0), mix(1.3, 2.0, steep)), front = smoothstep(mix(0.45, 0.84, steep), 1.0, since);
	float tall = min(here, limit), coming = min(next, limit);
	float y = tall * back + coming * front - 0.22 * mix(tall, coming, since);
	float broke = smoothstep(0.7, 1.1, here / max(limit, 0.02)), breaks = smoothstep(0.7, 1.1, next / max(limit, 0.02));
	foam.x = max(broke * (1.0 - smoothstep(0.0, 0.10, since)), breaks * smoothstep(0.90, 0.98, since));
	foam.y = broke * exp(-since * 3.0);
	foam *= smoothstep(0.03, 0.12, max(tall, coming));
	// Up the sand quickly, back slowly.
	float last = surf_phase(p, 0.0), m = floor(last), q = last - m;
	float run = q < 0.3 ? sin(q / 0.3 * 1.5708) : 0.5 + 0.5 * cos((q - 0.3) / 0.7 * 3.14159);
	float ragged = 0.018 * open * (sin(p.x * 0.9 + m * 1.7) + sin(p.y * 1.1 - m * 2.3) + 0.5 * sin((p.x + p.y) * 2.3 + m));
	y += (0.3 * surf_size(p, m, open) + ragged) * run * exp(-max(off, 0.0) / 9.0) * (1.0 - smoothstep(25.0, 45.0, -off));
	foam.y = max(foam.y, (1.0 - smoothstep(2.0, 14.0, off)) * exp(-q * 2.4) * 0.7 * smoothstep(0.1, 0.5, open));
	return y;
}
