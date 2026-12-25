// The water a splash throws up. It leaves in tongues, some high and some low, each thick at its root and torn to drops at its tip.
shader_type particles;

uniform float size = 1.0;  // metres across
uniform float speed = 3.0; // of the highest tongue, metres a second
uniform vec3 ahead;        // carried along by whoever made it, metres a second

float hash(float n) { return fract(sin(n * 91.3458) * 47453.5453); }

void start() {
	float n = float(NUMBER) + float(RANDOM_SEED % 1000u) * 7.31, tongues = 11.0;
	float a = hash(n), b = hash(n + 0.37), c = hash(n + 0.71), d = hash(n + 0.93);
	float tongue = floor(a * tongues), seed = tongue + float(RANDOM_SEED % 977u);
	float turn = (tongue + 0.5 + (hash(seed) - 0.5) * 0.7 + (b - 0.5) * 0.9 * c) / tongues * TAU;
	vec3 out_by = vec3(cos(turn), 0.0, sin(turn));
	float tip = pow(d, 1.4), fast = speed * mix(0.45, 1.0, hash(seed + 5.0)) * mix(0.12, 1.0, tip);
	VELOCITY = (vec3(0.0, 1.0, 0.0) + out_by * mix(0.12, 0.65, hash(seed + 9.0))) * fast + (vec3(a * 97.0, b * 89.0, c * 83.0) - floor(vec3(a * 97.0, b * 89.0, c * 83.0)) - 0.5) * speed * 0.16 + ahead * mix(0.3, 1.0, b);
	CUSTOM = vec4(c * TAU, 0.0, 0.0, 0.0);
	float large = mix(1.15, 0.35, tip) * mix(0.6, 1.2, hash(n + 0.11));
	TRANSFORM = mat4(vec4(large, 0.0, 0.0, 0.0), vec4(0.0, large, 0.0, 0.0), vec4(0.0, 0.0, large, 0.0), EMISSION_TRANSFORM[3] + vec4(out_by * size * mix(0.1, 0.27, b), 0.0));
	// Thick water is white, thin water shows what is behind it.
	COLOR = vec4(mix(vec3(0.34, 0.45, 0.52), vec3(1.0), smoothstep(0.1, 0.8, hash(n + 0.53))), 1.0);
}

void process() {
	CUSTOM.y += DELTA / LIFETIME;
	VELOCITY.y -= 9.8 * DELTA;
	VELOCITY *= exp(-0.35 * DELTA);
	COLOR.a = 1.0 - smoothstep(0.35, 1.0, CUSTOM.y);
	if (VELOCITY.y < 0.0 && TRANSFORM[3].y < EMISSION_TRANSFORM[3].y - 0.15) ACTIVE = false;
}
