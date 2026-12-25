shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// A planet or moon: a perfect sphere worked out per pixel (no mesh, so no edges), wrapped in its painted maps
// (PlanetMaps), with relief, sun glint, clouds and their shadows, city lights and the air around it. It lights itself
// from sun_direction, because the scene's sun stands behind the camera and would show every planet full.
#include "SkyDisc.gdshaderinc"

uniform sampler2D colors : filter_linear, repeat_enable; // square root of the colour; alpha: open water
uniform sampler2D relief : filter_linear, repeat_enable; // where the ground faces; alpha: its own light
uniform sampler2D clouds : filter_linear, repeat_enable, hint_default_black;
uniform int kind = 0; // PlanetKind
uniform float air = 1.0; // density of the atmosphere; 0 for a bare moon
uniform vec3 air_color : source_color = vec3(0.35, 0.6, 1.0);
uniform vec3 sun_direction = vec3(1.0, 0.0, 0.0); // from the planet to its star, world space
uniform vec3 sun_color : source_color = vec3(1.0);
uniform float brightness = 0.85;
uniform vec3 axis = vec3(-0.35, 0.9, 0.12);
uniform float turns_per_hour = 3.0; // whole numbers only: TIME starts over every hour

uniform vec3 light_color : source_color = vec3(1.0, 0.8, 0.55); // of cities and crystals
uniform float ring = 0.0; // the ring's density; 0 for none
uniform vec3 ring_color : source_color = vec3(0.9, 0.8, 0.6);
uniform float margin = 1.1; // how far the square reaches, in radii: room for the air or the ring

uniform float ring_in = 1.32; // its edges, in radii
uniform float ring_out = 2.25;
uniform float ring_seed = 0.0;

varying flat vec3 center_view;

void vertex() {
	center_view = place_disc(VERTEX, POSITION, MODEL_MATRIX, VIEW_MATRIX, PROJECTION_MATRIX, margin);
}

// From the world to the turning body, whose poles lie on y.
mat3 body(float turns) {
	float angle = TIME / 3600.0 * TAU * turns;
	vec3 y = normalize(axis);
	vec3 x0 = normalize(cross(y, vec3(0.0, 0.0, 1.0)));
	vec3 z0 = cross(x0, y);
	vec3 x = x0 * cos(angle) + z0 * sin(angle);
	vec3 z = cross(x, y);
	return transpose(mat3(x, y, z));
}

vec2 chart(vec3 p) {
	return vec2(atan(p.x, p.z) / TAU + 0.5, 0.5 - asin(clamp(p.y, -1.0, 1.0)) / PI);
}

float hash1(float x) {
	return fract(sin(x * 127.1) * 43758.5453);
}

float wave1(float x) {
	float f = fract(x);
	return mix(hash1(floor(x)), hash1(floor(x) + 1.0), f * f * (3.0 - 2.0 * f));
}

// How much of the light the ring stops at this distance from the planet's middle; blur is a pixel's width there.
float ring_at(float r, float blur) {
	float fine = 1.0 - smoothstep(0.004, 0.02, blur);
	float bands = 0.42 + 0.55 * wave1(r * 11.0 + ring_seed) + 0.35 * (wave1(r * 47.0 + ring_seed) - 0.5) + 0.35 * (wave1(r * 170.0 + ring_seed) - 0.5) * fine;
	bands *= smoothstep(ring_in, ring_in + 0.16, r) * 0.6 + 0.4;
	float gap = smoothstep(0.012, 0.03, abs(r - mix(ring_in, ring_out, 0.45 + 0.35 * hash1(ring_seed)))) * (1.0 - 0.7 * smoothstep(0.02, 0.0, abs(r - mix(ring_in, ring_out, 0.2 + 0.7 * hash1(ring_seed + 3.0)))));
	return clamp(bands, 0.04, 1.0) * gap * smoothstep(ring_in, ring_in + 0.02, r) * smoothstep(ring_out, ring_out - 0.02, r) * ring;
}

// Dull red where lava cools, orange and then yellow where it is hottest.
vec3 molten(float heat) {
	return vec3(1.35, 0.62 * heat * heat + 0.03, 0.22 * heat * heat * heat) * pow(heat, 1.35);
}

void fragment() {
	vec3 ray = normalize(VERTEX);
	vec3 nearest = ray * dot(ray, center_view) - center_view;
	float off = length(nearest); // 0 in the middle of the disc, 1 on its edge
	float pixel = max(fwidth(off), 1e-5);
	float inside = 1.0 - smoothstep(1.0 - pixel * 1.5, 1.0, off);

	mat3 to_world = mat3(INV_VIEW_MATRIX);
	vec3 sun = normalize(sun_direction);
	vec3 to_eye = to_world * -ray;
	vec3 n = to_world * normalize(nearest - ray * sqrt(max(1.0 - off * off, 0.0)));
	float facing = max(dot(n, to_eye), 0.0);
	float height_of_sun = dot(n, sun);
	vec3 pole = normalize(axis);

	vec3 surface = vec3(0.0);
	if (inside > 0.0) {
		mat3 ground_turn = body(turns_per_hour);
		mat3 cloud_turn = body(turns_per_hour + 1.0);
		vec3 across = to_world * normalize(cross(ray, vec3(0.0, 1.0, 0.0)));
		vec3 upward = cross(to_eye, across);
		vec3 color = vec3(0.0);
		vec3 faces = vec3(0.0);
		float water = 0.0;
		float towns = 0.0;
		float cover = 0.0;
		// Four reads inside the pixel: the maps are finer than the screen and must not shimmer as they turn.
		for (int i = 0; i < 4; i++) {
			vec2 step_in = (vec2(float(i & 1), float(i >> 1)) - 0.5 + (i == 0 || i == 3 ? vec2(0.12, -0.12) : vec2(-0.12, -0.12))) * pixel;
			vec3 at = to_world * nearest + across * step_in.x + upward * step_in.y;
			at += to_eye * sqrt(max(1.0 - dot(at, at), 0.0));
			at = normalize(at);
			vec2 uv = chart(ground_turn * at);
			vec4 c = textureLod(colors, uv, 0.0);
			vec4 r = textureLod(relief, uv, 0.0);
			color += c.rgb * c.rgb;
			water += c.a;
			faces += r.rgb * 2.0 - 1.0;
			towns += r.a * r.a;
			cover += textureLod(clouds, chart(cloud_turn * at), 0.0).r;
		}
		color *= 0.25;
		water *= 0.25;
		towns *= 0.25;
		cover *= 0.25 * step(0.01, air);
		vec3 rough = normalize(faces * ground_turn); // back to the world
		float lit = max(dot(rough, sun), 0.0) * smoothstep(-0.06, 0.06, height_of_sun);

		if (ring > 0.0) {
			// The ring's shadow.
			float reach = -dot(n, pole) / dot(sun, pole);
			if (reach > 0.0) {
				float shadow = 1.0 - 0.8 * ring_at(length(n + sun * reach), 0.01);
				color *= shadow;
			}
		}
		if (kind == 2) {
			// Clouds all the way down: soft towards the night, darker and browner towards the edge.
			float day = smoothstep(-0.08, 1.0, height_of_sun) * 0.6 + 0.55 * max(height_of_sun, 0.0);
			surface = pow(color, vec3(1.0, 1.0, 1.0) + (color.r > color.b ? vec3(0.05, 0.16, 0.30) : vec3(0.30, 0.14, 0.05)) * pow(1.0 - facing, 2.0)) * mix(vec3(1.0), sun_color, 0.12)
				* day * pow(facing + 0.02, 0.28) * 1.12;
			surface += air_color * air * pow(1.0 - facing, 4.0) * max(height_of_sun, 0.0) * 0.25;
		} else if (air < 0.01) {
			// Bare dust sends light back almost evenly: the disc hardly darkens towards its edge, as on our own Moon.
			surface = color * mix(vec3(1.0), sun_color, 0.3) * (lit / (lit + facing + 0.12) * 0.55 + lit * 0.75);
			surface += kind == 4 ? molten(towns) : light_color * towns * 0.35;
		} else {
			// Low sun shines through more air and turns red.
			float path = 1.0 / (max(height_of_sun, 0.0) + 0.07);
			vec3 light = mix(vec3(1.0), sun_color, 0.15) * exp(-vec3(0.012, 0.028, 0.062) * path) * 1.2;
			float shade = textureLod(clouds, chart(cloud_turn * normalize(n + sun * 0.012)), 0.0).r;
			vec3 glint = normalize(sun + to_eye);
			float shine = pow(max(dot(n, glint), 0.0), 260.0) * 0.4 + pow(max(dot(n, glint), 0.0), 20.0) * 0.07;
			vec3 ground = (color * lit * 1.35 + water * shine * smoothstep(0.0, 0.2, height_of_sun)) * light * (1.0 - 0.6 * shade);
			// Thick cloud is bright on the side that looks at the sun.
			float thicker = textureLod(clouds, chart(cloud_turn * normalize(n + sun * 0.006)), 0.0).r;
			float puff = clamp(1.0 + (cover - thicker) * 1.1, 0.6, 1.3);
			vec3 cloud = vec3(0.80) * puff * light * smoothstep(-0.08, 0.95, height_of_sun);
			surface = mix(ground, cloud, cover * cover * (3.0 - 2.0 * cover) * 0.96);
			// Lava glows by day as well: dull red where it cools, yellow where it is hottest.
			surface += kind == 4 ? molten(towns)
				: light_color * towns * (1.0 - cover * 0.85) * max(smoothstep(0.02, -0.16, height_of_sun) * 1.1, kind == 6 ? smoothstep(0.7, 0.0, height_of_sun) * 0.7 : 0.0);
			// The air itself: a blue veil, thick towards the edge.
			vec3 through = exp(-(0.2 + air_color * 0.95) * 0.10 * air / (facing + 0.06));
			float day = smoothstep(-0.18, 0.55, height_of_sun);
			surface = surface * through + (1.0 - through) * mix(vec3(0.9, 0.45, 0.25), air_color, smoothstep(-0.12, 0.22, height_of_sun)) * day * 0.8;
		}
	}
	// The thin bright line of the air beyond the edge, fading with height.
	float height = max(off - 1.0, 0.0);
	float halo = air * (exp(-height / 0.011) * 0.75 + exp(-height / 0.03) * 0.16) * smoothstep(0.1, 0.03, height)
		* smoothstep(-0.22, 0.5, height_of_sun) * (1.0 - inside);
	vec3 glow = mix(vec3(0.95, 0.5, 0.3), air_color * 1.1, smoothstep(-0.15, 0.15, height_of_sun));
	vec4 shown = vec4(surface * inside + glow * halo, clamp(inside + halo, 0.0, 1.0)); // times its alpha
	if (ring > 0.0) {
		vec3 plane = transpose(to_world) * pole;
		float away = dot(center_view, plane) / dot(ray, plane);
		vec3 spot = to_world * (ray * away - center_view);
		float r = length(spot);
		float stops = ring_at(r, fwidth(r)) * step(0.0, away);
		// Dark where the planet stands between it and the star.
		float before = dot(spot, sun);
		float lit_ring = before > 0.0 ? 1.0 : smoothstep(0.985, 1.02, length(spot - sun * before));
		vec3 tone = ring_color * (0.72 + 0.4 * wave1(r * 23.0)) * (0.02 + 0.95 * lit_ring);
		float front = dot(ray, center_view) - sqrt(max(1.0 - off * off, 0.0));
		if (away < front || off > 1.0) shown = vec4(tone * stops, stops) + shown * (1.0 - stops);
		else shown += vec4(tone * stops, stops) * (1.0 - shown.a);
	}
	ALPHA = clamp(shown.a, 0.0, 1.0);
	ALBEDO = dithered(shown.rgb / max(ALPHA, 0.001) * brightness, FRAGCOORD.xy);
}
