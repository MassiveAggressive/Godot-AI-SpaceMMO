shader_type spatial;
// The stone of an ore rock (OreLook): grained and chipped, with the metal it holds running through it in thin shiny
// veins and flecks. Everything comes from noise in the rock's own space, so it needs no textures; fine detail fades out
// where it would be smaller than a pixel. COLOR is how open the place is (dark between the stones) times the shade of
// the stone and of the instance.
#include "OreShine.gdshaderinc"

uniform vec3 stone_light : source_color = vec3(0.5, 0.47, 0.44);
uniform vec3 stone_dark : source_color = vec3(0.22, 0.2, 0.19);
uniform vec3 metal : source_color = vec3(1.0, 0.75, 0.15);
// How much of the stone the veins take (0 none).
uniform float veins : hint_range(0.0, 1.0) = 0.0;
// Weathering: rust, patina.
uniform vec3 stain : source_color = vec3(0.4, 0.2, 0.1);
uniform float stained : hint_range(0.0, 1.0) = 0.0;

varying vec3 place;

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.27, 0.43));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y),
		f.z);
}

// 1 along thin winding sheets through the rock, falling off to the sides.
float ridge(vec3 p) {
	return 1.0 - abs(noise(p) * 2.0 - 1.0);
}

void vertex() {
	place = VERTEX;
}

void fragment() {
	float pixel = length(fwidth(place));
	float fine = 1.0 - smoothstep(0.025, 0.09, pixel);
	float medium = 1.0 - smoothstep(0.07, 0.2, pixel);

	float broad = noise(place * 2.3 + 7.0);
	float grain = mix(0.5, noise(place * 8.0), medium);
	float speck = mix(0.5, noise(place * 21.0), fine);
	float dust = mix(0.5, noise(place * 47.0), fine);
	// Chips: layered broken edges, like split rock.
	float chips = mix(0.5, ridge(place * vec3(4.5, 7.5, 4.5) + broad * 1.5), medium);
	float tone = broad * 0.4 + grain * 0.3 + speck * 0.2 + dust * 0.1;
	vec3 stone = mix(stone_dark, stone_light, smoothstep(0.25, 0.75, tone));
	stone *= 0.72 + 0.4 * chips;
	stone = mix(stone, stain * (0.6 + 0.8 * speck), stained * smoothstep(0.5, 0.68, noise(place * 3.4 + 21.0) + (grain - 0.5) * 0.45 + (speck - 0.5) * 0.25));

	// Thin veins that wind and break up, and flecks of metal beside them, in some parts of the rock only.
	float ore = 0.0;
	if (veins > 0.0) {
		float rich = smoothstep(0.62 - veins * 0.35, 0.95 - veins * 0.35, noise(place * 1.6 + 13.0));
		vec3 warped = place + (vec3(broad, grain, speck) - 0.5) * vec3(0.5, 0.3, 0.14);
		float soft = 0.02 + pixel * 0.9;
		float wide = 0.9 - 0.13 * rich;
		float vein = smoothstep(wide - soft, wide + soft, ridge(warped * 2.7 + 31.0)) * smoothstep(0.02, 0.25, rich);
		float thin = smoothstep(0.93 - soft, 0.93 + soft, ridge(warped * 5.3 + 17.0)) * smoothstep(0.2, 0.6, rich) * medium;
		float flecks = smoothstep(0.7, 0.78, speck) * smoothstep(0.15, 0.6, rich) * fine;
		ore = clamp(max(vein, max(thin, flecks)) * (0.75 + 0.5 * speck), 0.0, 1.0);
	}

	// Bumps from the same noise; the metal stands out a little.
	float height = chips * 0.05 + grain * 0.05 + speck * 0.022 + dust * 0.006 + ore * 0.02;
	vec3 dx = dFdx(VERTEX);
	vec3 dy = dFdy(VERTEX);
	vec3 r1 = cross(dy, NORMAL);
	vec3 r2 = cross(NORMAL, dx);
	float det = dot(dx, r1);
	vec3 slope = sign(det) * (dFdx(height) * r1 + dFdy(height) * r2);
	NORMAL = normalize(abs(det) * NORMAL - slope * mix(3.2, 1.2, ore));

	vec3 bright = metal * shine(NORMAL, VIEW);
	ALBEDO = mix(stone, bright, ore) * COLOR.rgb;
	METALLIC = ore * 0.35;
	ROUGHNESS = mix(0.95, 0.3, ore);
	SPECULAR = mix(0.25, 0.8, ore);
	EMISSION = bright * ore * 0.3 * COLOR.r;
}
