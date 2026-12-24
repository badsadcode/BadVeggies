shader_type sky;
render_mode use_half_res_pass;
#include "common.gdshaderinc"

uniform sampler3D cloud_detail : repeat_enable, filter_linear;
uniform vec3 sun_color = vec3(1.0);    // colour and strength of the light reaching the clouds
uniform vec3 sky_light = vec3(0.3, 0.4, 0.6);
uniform float night = 0.0;
uniform vec3 water_light;                // open water, for the gap between sea bed and horizon when diving
uniform float haze = 1.0;

const float EARTH = 6360000.0;
const float AIR = 60000.0;
const vec3 RAYLEIGH = vec3(5.8e-6, 13.5e-6, 33.1e-6);
const vec3 OZONE = vec3(0.65e-6, 1.88e-6, 0.085e-6);
const float MIE = 6.0e-6;

float shell(vec3 p, vec3 d, float radius) {
	float b = dot(p, d), c = dot(p, p) - radius * radius, h = b * b - c;
	return h < 0.0 ? -1.0 : -b + sqrt(h);
}

vec3 optical_depth(vec3 p, vec3 d) {
	float step_length = shell(p, d, EARTH + AIR) / 5.0;
	vec3 sum = vec3(0.0);
	for (int i = 0; i < 5; i++) {
		float h = max(length(p + d * step_length * (float(i) + 0.5)) - EARTH, 0.0);
		sum += (RAYLEIGH * exp(-h / 8000.0) + OZONE * max(0.0, 1.0 - abs(h - 25000.0) / 15000.0) + MIE * haze * 1.1 * exp(-h / 1200.0)) * step_length;
	}
	return sum;
}

float phase_mie(float mu, float g) { return (1.0 - g * g) / (4.0 * PI * pow(1.0 + g * g - 2.0 * g * mu, 1.5)); }

vec3 atmosphere(vec3 dir, vec3 sun) {
	vec3 origin = vec3(0.0, EARTH + 300.0, 0.0);
	dir.y = max(dir.y, 0.003);
	dir = normalize(dir);
	float far = shell(origin, dir, EARTH + AIR), previous = 0.0;
	float mu = dot(dir, sun);
	float rayleigh_phase = 3.0 / (16.0 * PI) * (1.0 + mu * mu), mie_phase = phase_mie(mu, 0.78);
	vec3 depth = vec3(0.0), light = vec3(0.0);
	for (int i = 0; i < 14; i++) {
		// Shorter steps near the ground, where the air is.
		float t = far * pow((float(i) + 0.5) / 14.0, 2.0), next = far * pow((float(i) + 1.0) / 14.0, 2.0);
		float ds = next - previous;
		previous = next;
		vec3 p = origin + dir * t;
		float h = max(length(p) - EARTH, 0.0);
		float r = exp(-h / 8000.0) * ds, m = exp(-h / 1200.0) * ds * haze;
		vec3 here = RAYLEIGH * r + MIE * 1.1 * m + OZONE * max(0.0, 1.0 - abs(h - 25000.0) / 15000.0) * ds;
		float ground = smoothstep(-0.12, 0.02, dot(normalize(p), sun) + sqrt(2.0 * h / EARTH));
		vec3 through = exp(-(depth + here * 0.5) - optical_depth(p, normalize(sun + vec3(0.0, 0.0, 1e-4)))) * ground;
		// The second term stands in for light that bounced more than once.
		light += through * (RAYLEIGH * r * rayleigh_phase + MIE * m * mie_phase);
		light += exp(-depth) * ground * (RAYLEIGH * r + MIE * m) * 0.022 * clamp(sun.y * 3.0 + 0.35, 0.0, 1.0) * vec3(0.75, 0.9, 1.0);
		depth += here;
	}
	return light * 22.0;
}

float cloud_density(vec3 p, float lod) {
	float h = (p.y - CLOUD_BASE) / (CLOUD_TOP - CLOUD_BASE);
	if (h <= 0.0 || h >= 1.0) return 0.0;
	float cover = cloud_coverage(p.xz, lod);
	// Flat bottoms, and only the thick middle of a cloud towers up.
	float body = cover * smoothstep(0.0, 0.1, h) - h * h * 1.1;
	if (body <= 0.0) return 0.0;
	vec3 q = (p + vec3(cloud_offset.x, 0.0, cloud_offset.y)) / 1300.0;
	float detail = textureLod(cloud_detail, q, 0.0).r * 0.6 + textureLod(cloud_detail, q * 3.7 + 0.3, 0.0).r * 0.28 + textureLod(cloud_detail, q * 11.0, 0.0).r * 0.12;
	return clamp((body - (1.0 - detail) * mix(0.75, 0.45, h)) * 2.0, 0.0, 1.0);
}

vec4 clouds(vec3 eye, vec3 dir, vec3 sun, vec3 behind, float jitter, int steps) {
	if (dir.y < 0.012 && eye.y < CLOUD_BASE) return vec4(0.0);
	float a = (CLOUD_BASE - eye.y) / dir.y, b = (CLOUD_TOP - eye.y) / dir.y;
	float near = max(min(a, b), 0.0), far = min(max(a, b), near + 9000.0);
	if (near > 60000.0 || far <= near) return vec4(0.0);
	float ds = (far - near) / float(steps);
	float mu = dot(dir, sun);
	float phase = mix(phase_mie(mu, 0.75), phase_mie(mu, -0.15), 0.55) * 4.0 + 0.16;
	float through = 1.0;
	vec3 light = vec3(0.0);
	for (int i = 0; i < steps; i++) {
		vec3 p = eye + dir * (near + ds * (float(i) + jitter));
		float d = cloud_density(p, 0.0);
		if (d <= 0.0) continue;
		float shade = 0.0, reach = 60.0;
		vec3 q = p;
		for (int k = 0; k < 5; k++) { q += sun * reach; shade += cloud_density(q, 1.0) * reach; reach *= 1.75; }
		shade *= 0.011;
		// Three octaves of ever softer light imitate scattering deep inside.
		float glow = exp(-shade) + 0.45 * exp(-shade * 0.3) + 0.22 * exp(-shade * 0.09);
		float h = (p.y - CLOUD_BASE) / (CLOUD_TOP - CLOUD_BASE);
		vec3 color = sun_color * glow * phase * (1.0 - 0.6 * exp(-d * 9.0)) + sky_light * (0.45 + 0.75 * h);
		float absorbed = 1.0 - exp(-d * ds * 0.016);
		light += through * absorbed * color;
		through *= 1.0 - absorbed;
		if (through < 0.01) break;
	}
	float alpha = 1.0 - through;
	// Far clouds sink into the air in front of them.
	float air = 1.0 - exp(-near / 21000.0);
	return vec4(mix(light, behind * alpha, air), alpha * (1.0 - smoothstep(30000.0, 60000.0, near)));
}

float stars(vec3 dir) {
	vec3 p = dir * 160.0, cell = floor(p);
	float h = fract(sin(dot(cell, vec3(12.99, 78.23, 37.72))) * 43758.5453);
	return h > 0.992 ? smoothstep(0.35, 0.0, distance(p, cell + 0.5)) * (h - 0.992) * 125.0 : 0.0;
}

void sky() {
	vec3 sun = LIGHT0_ENABLED && night < 0.5 ? LIGHT0_DIRECTION : normalize(vec3(sun_direction.x, -0.25, sun_direction.z));
	vec3 air = atmosphere(EYEDIR, sun) + vec3(0.0012, 0.0022, 0.0050) * night;
	if (AT_HALF_RES_PASS) {
		float noise = fract(52.9829189 * fract(dot(FRAGCOORD.xy + fract(TIME * 7.0) * 173.0, vec2(0.06711056, 0.00583715))));
		vec4 c = clouds(POSITION, EYEDIR, LIGHT0_DIRECTION, air, noise, 56);
		COLOR = c.rgb;
		ALPHA = c.a;
	} else {
		vec3 color = air;
		vec4 c;
		if (AT_CUBEMAP_PASS) c = clouds(vec3(0.0, 200.0, 0.0), EYEDIR, LIGHT0_DIRECTION, air, 0.5, 14);
		else {
			c = HALF_RES_COLOR;
			if (LIGHT0_ENABLED && EYEDIR.y > -0.01) {
				float mu = dot(EYEDIR, LIGHT0_DIRECTION);
				float disc = smoothstep(cos(0.0066), cos(0.0052), mu);
				color += sun_color * disc * mix(120.0, 8.0, night);
				color += sun_color * pow(max(mu, 0.0), 900.0) * 0.8 * (1.0 - night);
			}
			color += vec3(0.8, 0.9, 1.0) * stars(EYEDIR) * night * 0.35 * smoothstep(0.0, 0.2, EYEDIR.y);
		}
		COLOR = color * (1.0 - c.a) + c.rgb;
		if (viewer.y < 0.0) COLOR = mix(water_light, COLOR, smoothstep(0.0, 0.01, EYEDIR.y));
	}
}
