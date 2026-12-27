shader_type spatial;
// Sawn wood without a texture: grain along X, worked out from where a point is in the piece. Every plank has its own, by where it lies.

uniform vec3 colour : source_color;
uniform vec3 grain : source_color;
uniform float wear = 0.0; // 0 fresh from the saw, 1 grey from years in the rain

varying vec3 at;
varying flat float seed;

void vertex() {
	at = VERTEX;
	vec3 o = MODEL_MATRIX[3].xyz;
	seed = fract(sin(dot(floor(o * 40.0 + 0.5), vec3(12.9898, 78.233, 37.719))) * 43758.5453) * 40.0;
}

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	// Year rings are cones around the heart of the tree, so on a board they are long, slowly wandering lines.
	float bend = noise(vec2(at.x * 0.9 + seed, at.z * 3.0 + seed)) * 1.6;
	float ring = (at.z + at.y * 0.7) * 34.0 + bend * 3.0 + seed;
	float away = fwidth(ring);
	float line = mix(smoothstep(0.35, 0.95, abs(fract(ring) * 2.0 - 1.0)), 0.35, smoothstep(0.3, 1.2, away));
	float fibre = noise(vec2(at.x * 6.0 + seed, (at.z + at.y) * 220.0));
	vec3 c = mix(colour, grain, line * 0.5 + (fibre - 0.5) * 0.22 * (1.0 - smoothstep(0.3, 1.2, fwidth(at.z * 220.0))));
	c *= 0.94 + 0.12 * fract(seed * 7.3);
	ALBEDO = mix(c, vec3(dot(c, vec3(0.33))) * vec3(0.78, 0.74, 0.68), wear);
	ROUGHNESS = 0.82;
	SPECULAR = 0.3;
}
