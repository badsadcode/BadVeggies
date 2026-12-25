// What boats do to the water: it piles up at the bow, runs away to both sides as a V, and stays white behind them.
// The nearest boats: from the world into the boat (three rows each), what its inside covers (aft, fore, lowest, highest),
// layer of ship_inside or -1, speed, bend of the wake, half the beam; and where the stem meets the water and the length from there.
uniform vec4 ship_rows[12];
uniform vec4 ship_range[4];
uniform vec4 ship_way[4];
uniform vec2 ship_line[4];
uniform sampler2DArray ship_inside : filter_linear, repeat_disable; // half the width by station and height

vec3 in_ship(int i, vec3 p) {
	return vec3(dot(ship_rows[i * 3], vec4(p, 1.0)), dot(ship_rows[i * 3 + 1], vec4(p, 1.0)), dot(ship_rows[i * 3 + 2], vec4(p, 1.0)));
}

float hull_width(int i, float z, float y) {
	vec4 range = ship_range[i];
	vec2 at = vec2((z - range.x) / (range.y - range.x), (y - range.z) / (range.w - range.z));
	if (at.x <= 0.0 || at.x >= 1.0) return 0.0;
	vec2 cells = vec2(textureSize(ship_inside, 0).xy);
	return textureLod(ship_inside, vec3((clamp(at, 0.0, 1.0) * (cells - 1.0) + 0.5) / cells, ship_way[i].x), 0.0).r;
}

// Height of the water boat i pushes up at (across, along) in the boat. white: how much of it breaks.
float bow_wave(int i, vec2 s, out float white) {
	white = 0.0;
	float speed = ship_way[i].y, size = ship_line[i].y;
	float aft = ship_line[i].x - s.y; // metres behind the stem
	if (ship_way[i].x < 0.0 || speed < 0.6 || aft < -3.0 || aft > size * 4.0 + 20.0) return 0.0;
	float astern = max(aft - size, 0.0), back = max(aft, 0.0);
	float x = abs(s.x - ship_way[i].z * astern * astern * 0.5);
	float height = min(speed * speed * 0.05, 0.035 * size + 0.16);
	// The crest hugs the hull until the V, always equally wide, leaves it behind.
	float crest = max(hull_width(i, s.y, 0.0) + (0.12 + 0.02 * size) * smoothstep(0.0, 0.15 * size, back), back * 0.42);
	float wide = 0.22 + 0.028 * size + 0.05 * back, out_by = x - crest;
	out_by /= out_by > 0.0 ? wide : wide * 2.0;
	float shape = exp(-out_by * out_by);
	float along = aft < 0.0 ? exp(-aft * aft / pow(0.3 + 0.035 * size, 2.0)) : 0.75 * exp(-aft / (size * 0.4)) + 0.25 * exp(-aft / (size * 2.6));
	float y = height * along * shape;
	// Between the arms short waves follow the stern, further apart the faster it goes.
	y += height * 0.25 * cos(6.28318 * astern / (0.64 * speed * speed + 1.0)) * exp(-astern / size) * smoothstep(0.0, 3.0, astern) * (1.0 - smoothstep(0.6, 1.0, x / max(crest, 0.1)));
	white = smoothstep(0.25, 0.9, shape) * smoothstep(0.015, 0.5, along) * smoothstep(1.0, 4.5, speed);
	return y;
}
