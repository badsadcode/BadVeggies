shader_type spatial;
// Metal between fire and anvil. It glows dark red, then orange, then nearly white, the thin ends cooler than the middle.

uniform vec3 metal_colour : source_color;
uniform float heat = 0.0;
uniform float half_length = 0.1;

varying float along;

void vertex() { along = abs(VERTEX.x) / half_length; }

void fragment() {
	float here = clamp(heat - 0.12 * along * along, 0.0, 1.0);
	// Scale forms on hot iron and is dark.
	ALBEDO = metal_colour * mix(0.75, 0.25, smoothstep(0.1, 0.5, heat));
	METALLIC = 0.3;
	ROUGHNESS = 0.6;
	vec3 glow = mix(vec3(0.45, 0.02, 0.0), vec3(1.0, 0.22, 0.02), smoothstep(0.3, 0.65, here));
	glow = mix(glow, vec3(1.0, 0.68, 0.28), smoothstep(0.65, 1.0, here));
	EMISSION = glow * smoothstep(0.15, 0.5, here) * (0.6 + 1.2 * here);
}
