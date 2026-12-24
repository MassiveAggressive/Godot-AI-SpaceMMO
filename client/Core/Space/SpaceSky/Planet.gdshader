shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// A planet or moon: a perfect sphere worked out per pixel (no mesh, so no edges), with its surface, clouds, night side
// and atmosphere. The surface comes from the repeating noise volume read on the sphere itself. It lights itself from
// sun_direction, because the scene's sun stands behind the camera and would show every planet full.
#include "SkyDisc.gdshaderinc"

uniform sampler3D noise : filter_linear, repeat_enable;
uniform int kind = 0; // PlanetKind
uniform float seed = 0.0;
uniform vec3 low_color : source_color = vec3(0.1, 0.25, 0.45);
uniform vec3 high_color : source_color = vec3(0.4, 0.45, 0.3);
uniform vec4 air_color : source_color = vec4(0.35, 0.6, 1.0, 0.8);
uniform vec3 sun_direction = vec3(1.0, 0.0, 0.0); // from the planet to its star, world space
uniform vec3 sun_color : source_color = vec3(1.0);
uniform float brightness = 0.5; // kept low: ships and lasers must stand out in front of it
uniform vec3 axis = vec3(-0.45, 0.8, -0.4);
uniform float turns_per_hour = 3.0; // whole numbers only: TIME starts over every hour

varying flat vec3 center_view;

const float MARGIN = 1.12;

void vertex() {
	center_view = place_disc(VERTEX, POSITION, MODEL_MATRIX, VIEW_MATRIX, PROJECTION_MATRIX, MARGIN);
}

vec3 spun(vec3 p, float turns) {
	float angle = TIME / 3600.0 * TAU * turns;
	vec3 a = normalize(axis);
	return p * cos(angle) + cross(a, p) * sin(angle) + a * dot(a, p) * (1.0 - cos(angle));
}

float layered(vec3 p, int layers) {
	float sum = 0.0;
	float weight = 0.5;
	for (int i = 0; i < layers; i++) {
		sum += textureLod(noise, p, 0.0).r * weight;
		p = p.yzx * 2.03 + 0.37;
		weight *= 0.52;
	}
	return sum;
}

vec3 earthlike(vec3 p, vec3 n, float facing, vec3 to_eye, float lit, out float night_light) {
	vec3 q = p * 0.14 + seed;
	float height = layered(q, 6) + 0.12 * textureLod(noise, q * 0.6, 0.0).g;
	float land = smoothstep(0.03, 0.055, height);
	float latitude = abs(dot(p, normalize(axis)));
	float dry = smoothstep(-0.25, 0.3, textureLod(noise, q * 1.7 + 0.5, 0.0).g + 0.35 - latitude);
	vec3 ground = mix(high_color, vec3(0.42, 0.31, 0.17), dry * 0.75);
	ground = mix(ground, ground * 0.55, smoothstep(0.1, 0.35, height));
	vec3 sea = mix(low_color * 0.55, low_color * 1.5, smoothstep(-0.18, 0.04, height));
	vec3 color = mix(sea, ground, land);
	float ice = smoothstep(0.90, 0.94, latitude + height * 0.3);
	color = mix(color, vec3(0.75, 0.82, 0.9), ice);

	vec3 glint = normalize(sun_direction + to_eye);
	color += sun_color * pow(max(dot(n, glint), 0.0), 60.0) * 0.35 * (1.0 - land) * (1.0 - ice);

	vec3 c = spun(p, 1.0) * 0.2 + seed * 1.7;
	vec3 swirl = vec3(textureLod(noise, c * 0.9, 0.0).r, textureLod(noise, c * 0.9 + 0.3, 0.0).g, 0.0) * 0.07;
	float cloud = smoothstep(0.06, 0.38, layered(c * vec3(1.0, 1.7, 1.0) + swirl, 5));
	color = mix(color, vec3(0.72, 0.77, 0.85), cloud * 0.8);

	// Cities: specks on the low land of the night side.
	float towns = smoothstep(0.45, 0.1, textureLod(noise, q * 37.0, 0.0).b) * smoothstep(-0.05, 0.3, textureLod(noise, q * 7.3, 0.0).g);
	night_light = towns * land * (1.0 - ice) * (1.0 - cloud) * smoothstep(0.02, -0.12, lit);
	return color;
}

// How the ground rises in and around craters of one size: a bowl with a raised rim.
float craters(vec3 p) {
	float d = textureLod(noise, p, 0.0).b;
	return smoothstep(0.42, 0.30, d) * (smoothstep(0.0, 0.34, d) - 1.0) + 0.35 * smoothstep(0.09, 0.0, abs(d - 0.36));
}

float moon_height(vec3 q) {
	return craters(q) + 0.5 * craters(q * 2.3 + 0.2) + 0.25 * craters(q * 5.1 + 0.6);
}

vec3 cratered(vec3 p, inout float lit, vec3 sun) {
	vec3 q = p * 0.16 + seed;
	float height = moon_height(q);
	// Slopes that face the star are brighter: the height a small step towards it tells the slope.
	float slope = height - moon_height(q + sun * 0.006);
	lit += clamp(slope * 1.6, -0.35, 0.35) * smoothstep(-0.1, 0.15, lit);
	float plains = smoothstep(-0.12, 0.16, layered(q * 0.8 + 0.4, 4));
	return mix(low_color, high_color, plains) * (0.9 + 0.3 * layered(q * 6.0, 2));
}

void fragment() {
	vec3 ray = normalize(VERTEX);
	float along = dot(ray, center_view);
	vec3 nearest = ray * along - center_view;
	float off = length(nearest); // 0 in the middle of the disc, 1 on its edge
	float inside = 1.0 - smoothstep(1.0 - fwidth(off) * 1.5, 1.0, off);

	mat3 to_world = mat3(INV_VIEW_MATRIX);
	vec3 sun = normalize(sun_direction);
	vec3 to_eye = to_world * -ray;
	vec3 n = to_world * normalize(nearest - ray * sqrt(max(1.0 - off * off, 0.0)));
	float lit = dot(n, sun);
	float facing = max(dot(n, to_eye), 0.0);

	vec3 surface = vec3(0.0);
	if (inside > 0.0) {
		vec3 p = spun(n, turns_per_hour);
		float night_light = 0.0;
		if (kind == 0) surface = earthlike(p, n, facing, to_eye, lit, night_light);
		else surface = cratered(p, lit, spun(sun, turns_per_hour));
		float soft = air_color.a * 0.18; // air carries some light past the edge of the day
		float day = smoothstep(-soft, 1.0, lit) * 0.985 + 0.015;
		surface *= day * mix(vec3(1.0), sun_color, 0.5);
		surface += vec3(1.0, 0.68, 0.32) * night_light * 0.5;
		// Air seen edge-on.
		float haze = pow(1.0 - facing, 3.0) * air_color.a;
		surface = mix(surface, air_color.rgb, haze * 0.75 * smoothstep(-0.25, 0.5, lit));
	}
	// The thin glow of the air beyond the edge.
	float halo = air_color.a * smoothstep(MARGIN, 1.0, off) * smoothstep(MARGIN, 1.0, off) * 0.5 * smoothstep(-0.3, 0.6, lit);
	halo *= 1.0 - inside;
	ALPHA = inside + halo;
	ALBEDO = dithered((surface * inside + air_color.rgb * halo) / max(ALPHA, 0.001) * brightness, FRAGCOORD.xy);
}
