shader_type canvas_item;
render_mode unshaded, blend_disabled;

// Paints one map of a planet or moon, once, as a chart of its whole surface (longitude across, latitude down):
// PlanetMaps keeps the result as a texture and Planet.gdshader wraps it around the sphere. Slow on purpose: it runs
// for a single frame.
#include "SurfaceNoise.gdshaderinc"

uniform int kind = 0; // PlanetKind
uniform int layer = 0; // 0 colour (alpha: open water), 1 the ground's direction (alpha: city lights), 2 clouds
uniform float seed = 0.0;
uniform float texel = 0.003; // the angle one texel spans, in radians
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;

// ---- An earthlike planet ----

float continents(vec3 p) {
	vec3 q = p * 1.25 + seed;
	q += 0.55 * vec3(layers(q * 1.3, 4, 0.5, 11u), layers(q * 1.3 + 7.0, 4, 0.5, 12u), layers(q * 1.3 + 13.0, 4, 0.5, 13u));
	return layers(q, 11, 0.53, 21u) - 0.07;
}

float mountains(vec3 p, float land) {
	vec3 q = p * 3.0 + seed * 1.3;
	// Ranges run along broad belts rather than everywhere.
	float belt = smoothstep(0.32, 0.02, abs(layers(p * 1.7 + seed * 2.1, 4, 0.5, 31u)));
	return belt * smoothstep(0.0, 0.16, land) * max(eroded(q * 2.2, 9, 41u) - 0.35, 0.0);
}

float earth_height(vec3 p) {
	float land = continents(p);
	return max(land, 0.0) * 0.5 + mountains(p, land) * 0.55 + smoothstep(0.0, 0.03, land) * 0.05 * layers(p * 24.0 + seed, 6, 0.55, 51u);
}

vec4 earth_color(vec3 p) {
	float land = continents(p);
	float peak = mountains(p, land);
	float height = max(land, 0.0) * 0.5 + peak * 0.55;
	float wobble = layers(p * 3.1 + seed, 6, 0.55, 61u);
	float latitude = abs(p.y);
	float lean = latitude + wobble * 0.07;
	// Wet at the equator, dry around 25 degrees, wet again at 50, cold beyond.
	float wet = 0.55 + 0.55 * smoothstep(0.26, 0.05, lean) - 0.75 * smoothstep(0.22, 0.36, lean) * smoothstep(0.66, 0.5, lean)
		+ 0.25 * smoothstep(0.55, 0.72, lean) + 0.75 * layers(p * 1.9 + seed * 3.0, 5, 0.55, 71u) + 0.25 * smoothstep(0.12, 0.0, land);
	float warm = 1.0 - smoothstep(0.45, 0.93, lean) - height * 0.55;
	float grain = layers(p * 46.0 + seed, 5, 0.6, 81u);

	vec3 sand = mix(vec3(0.42, 0.27, 0.14), vec3(0.62, 0.47, 0.29), 0.5 + 0.6 * layers(p * 9.0 + seed, 5, 0.6, 91u));
	vec3 steppe = vec3(0.21, 0.165, 0.08);
	vec3 grass = vec3(0.085, 0.10, 0.034);
	vec3 forest = vec3(0.026, 0.05, 0.017);
	vec3 taiga = vec3(0.035, 0.05, 0.03);
	vec3 ground = mix(sand, steppe, smoothstep(0.12, 0.34, wet));
	ground = mix(ground, grass, smoothstep(0.3, 0.55, wet));
	ground = mix(ground, mix(forest, taiga, smoothstep(0.55, 0.3, warm)), smoothstep(0.52, 0.8, wet));
	ground = mix(ground, vec3(0.13, 0.115, 0.085), smoothstep(0.32, 0.12, warm));
	ground = mix(ground, vec3(0.17, 0.135, 0.10), smoothstep(0.12, 0.5, peak) * 0.75);
	ground *= 1.0 + 0.35 * grain + 0.3 * wobble;
	float snow = smoothstep(0.10, -0.03, warm + 0.10 * grain * step(0.0, land));
	ground = mix(ground, vec3(0.80, 0.84, 0.88), snow);

	float depth = clamp(-land * 5.0, 0.0, 1.0);
	vec3 sea = mix(low_color * vec3(0.55, 1.1, 1.0), low_color * vec3(0.12, 0.22, 0.42), pow(depth, 0.45));
	sea = mix(sea, vec3(0.05, 0.25, 0.26), smoothstep(-0.035, 0.0, land) * smoothstep(0.75, 0.35, latitude) * 0.55);
	sea *= 1.0 + 0.12 * layers(p * 5.0 + seed, 5, 0.6, 101u);
	float pack = smoothstep(0.915, 0.94, latitude + 0.07 * wobble + 0.03 * grain);
	sea = mix(sea, vec3(0.70, 0.77, 0.83), pack);

	float shore = smoothstep(-0.002, 0.003, land);
	return vec4(mix(sea, ground, shore), (1.0 - shore) * (1.0 - pack));
}

float city_lights(vec3 p) {
	float land = continents(p);
	float peopled = smoothstep(0.0, 0.01, land) * smoothstep(0.32, 0.02, land) * smoothstep(0.80, 0.6, abs(p.y))
		* smoothstep(-0.05, 0.45, layers(p * 3.3 + seed * 5.0, 5, 0.6, 111u));
	float towns = pow(max(layers(p * 75.0 + seed, 5, 0.8, 121u) - 0.12, 0.0) * 1.25, 3.0);
	float big = pow(max(noise1(p * 26.0 + seed, 131u), 0.0) * 1.6, 4.0);
	return clamp(peopled * (towns * 1.8 + big * 1.2 * smoothstep(0.0, 0.5, towns + 0.15)), 0.0, 1.0);
}

// Turns the point around storm centres, more the nearer it is, which winds the clouds into spirals.
vec3 storms(vec3 p) {
	for (int i = 0; i < 9; i++) {
		vec3 c = random3(ivec3(i, int(seed * 10.0), 5), 141u) * 2.0 - 1.0;
		c.y = (i % 2 == 0 ? 1.0 : -1.0) * (0.35 + 0.35 * abs(c.y));
		c = normalize(vec3(c.x, 0.0, c.z)) * sqrt(1.0 - c.y * c.y) + vec3(0.0, c.y, 0.0);
		float size = 0.13 + 0.15 * random3(ivec3(i, 3, 5), 151u).x;
		float near = length(p - c) / size;
		float angle = -sign(c.y) * (1.2 + 2.6 * random3(ivec3(i, 4, 5), 152u).x) * exp(-near * near * 1.4);
		p = p * cos(angle) + cross(c, p) * sin(angle) + c * dot(c, p) * (1.0 - cos(angle));
	}
	return p;
}

float clouds(vec3 p) {
	float latitude = abs(p.y);
	vec3 q = storms(p) * vec3(1.0, 1.5, 1.0);
	vec3 bend = vec3(layers(q * 1.8 + seed, 5, 0.55, 161u), layers(q * 1.8 + seed + 9.0, 5, 0.55, 162u), layers(q * 1.8 + seed + 17.0, 5, 0.55, 163u));
	float sheets = layers(q * 2.1 + bend * 0.9 + seed * 2.0, 10, 0.58, 171u);
	float wisps = 1.0 - abs(layers(q * 5.0 + bend * 2.2 + seed, 8, 0.6, 181u)) * 1.7;
	// More over the equator and the stormy middle latitudes, less over the deserts.
	float often = 0.10 * smoothstep(0.22, 0.0, latitude) - 0.20 * smoothstep(0.15, 0.32, latitude) * smoothstep(0.58, 0.42, latitude)
		+ 0.12 * smoothstep(0.55, 0.75, latitude);
	float cover = smoothstep(0.04, 0.66, sheets + often + 0.22 * wisps - 0.06);
	// Fields of small fair-weather clouds between the big systems.
	float puffs = smoothstep(0.25, 0.75, layers(p * 42.0 + bend * 3.0 + seed, 5, 0.6, 191u) + 0.5 * layers(p * 5.0 + seed, 4, 0.5, 201u));
	return clamp(cover * (0.72 + 0.4 * wisps) + 0.45 * puffs * (1.0 - cover), 0.0, 1.0);
}

// ---- A cratered moon ----

// Craters of about one size, one in some of the cells: a bowl, a raised rim and a skirt of thrown-out rock. Returns
// the height; fresh tells how bright the young ones' surroundings are.
float crater_layer(vec3 p, float scale, float share, uint salt, inout float fresh) {
	vec3 q = p * scale + seed;
	ivec3 cell = ivec3(floor(q));
	float height = 0.0;
	for (int z = -1; z <= 1; z++)
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		ivec3 at = cell + ivec3(x, y, z);
		vec3 r = random3(at, salt + 1u);
		if (r.x > share) continue;
		vec3 to = q - (vec3(at) + random3(at, salt));
		float size = 0.13 + 0.36 * r.y * r.y;
		// Not quite round.
		float d = length(to) / size * (1.0 + 0.09 * noise1(normalize(to) * 2.0 + vec3(at), salt + 2u));
		if (d > 2.6) continue;
		float age = 0.35 + 0.65 * r.z;
		float bowl = min(d * d, 1.0) - 1.0;
		bowl = max(bowl, -0.72); // the large ones have flat floors
		float rim = exp(-pow((d - 1.0) / 0.16, 2.0)) * 0.34 + (d > 1.0 ? 0.26 * exp(-(d - 1.0) * 3.2) : 0.26);
		height += (bowl * step(d, 1.0) * 0.95 + rim) * size * age * smoothstep(2.6, 1.8, d);
		if (r.z > 0.86) {
			float angle = noise1(normalize(to) * 7.0 + vec3(at), salt + 3u);
			fresh += (r.z - 0.86) * 7.0 * exp(-d * 1.1) * (0.6 + 1.4 * max(angle, 0.0));
		}
	}
	return height / scale;
}

float maria(vec3 p) {
	vec3 q = p * 1.15 + seed * 1.9;
	q += 0.35 * vec3(noise1(q * 2.0, 211u), noise1(q * 2.0, 212u), noise1(q * 2.0, 213u));
	return smoothstep(0.02, 0.17, layers(q, 7, 0.5, 221u));
}

float moon_height(vec3 p, out float fresh) {
	fresh = 0.0;
	float plain = maria(p);
	float rough = 1.0 - 0.8 * plain;
	float height = crater_layer(p, 2.3, 0.35, 301u, fresh) * (1.0 - 0.75 * plain);
	height += crater_layer(p, 5.0, 0.5, 311u, fresh) * rough;
	height += crater_layer(p, 11.0, 0.6, 321u, fresh) * rough;
	height += crater_layer(p, 23.0, 0.6, 331u, fresh) * rough;
	height += crater_layer(p, 47.0, 0.65, 341u, fresh) * (1.0 - 0.5 * plain);
	height += crater_layer(p, 95.0, 0.6, 351u, fresh) * (1.0 - 0.4 * plain);
	height += 0.022 * rough * layers(p * 4.0 + seed, 9, 0.55, 361u) - 0.012 * plain;
	return height;
}

vec4 moon_color(vec3 p) {
	float fresh;
	float height = moon_height(p, fresh);
	float plain = maria(p);
	float tone = layers(p * 3.0 + seed, 8, 0.6, 371u);
	vec3 color = mix(high_color, low_color, plain * 0.9);
	color *= 1.0 + 0.16 * tone + 0.10 * layers(p * 40.0 + seed, 4, 0.7, 381u);
	color = mix(color, high_color * 1.35, clamp(fresh * 0.55, 0.0, 0.75));
	return vec4(color, 0.0);
}

// ---- A gas giant ----

const int STORMS = 14;

// The first storm is the great one, the rest small ovals strung along a few latitudes. Size in w.
vec4 storm(int i) {
	vec3 r = random3(ivec3(i, int(seed * 10.0), 7), 401u);
	float latitude = i == 0 ? -0.36 : (i % 3 == 0 ? 0.62 : i % 3 == 1 ? -0.58 : -0.80) + 0.05 * (r.y - 0.5);
	float longitude = i == 0 ? sin(seed * 7.0) * PI : r.x * TAU;
	return vec4(cos(latitude) * sin(longitude), sin(latitude), cos(latitude) * cos(longitude), i == 0 ? 0.17 : 0.03 + 0.035 * r.z * r.z);
}

// How far a point is from a storm's heart, 1 on its edge; storms are wider than they are tall.
float storm_reach(vec3 p, vec4 s) {
	vec3 to = p - s.xyz;
	to.y *= 1.55;
	return length(to) / s.w;
}

// The wind at a point: jets that blow east and west by turns, eddies between them, and the storms' own spin.
vec3 wind(vec3 p, vec4 storms_here[STORMS]) {
	float still = 1.0;
	vec3 spin = vec3(0.0);
	for (int i = 0; i < STORMS; i++) {
		vec4 s = storms_here[i];
		float reach = storm_reach(p, s);
		if (reach > 3.0) continue;
		still *= smoothstep(0.85, 1.4, reach);
		// Along the oval, so that a storm keeps its shape however long it turns.
		vec3 around = cross(s.xyz, p) * vec3(1.55, 1.0 / 1.55, 1.55);
		spin -= around * exp(-reach * reach * 0.8) * sign(s.y) * 0.13 / s.w;
	}
	float jet = sin(p.y * 21.0 + 0.9 * sin(p.y * 7.3 + seed) + 0.6 * sin(p.y * 12.1 + seed * 3.0)) * smoothstep(1.0, 0.7, abs(p.y));
	vec3 squeeze = vec3(1.0, 1.7, 1.0);
	vec3 slope = slope_noise(p * squeeze * 7.0 + seed, 421u).yzw * squeeze * 0.16
		+ slope_noise(p * squeeze * 16.0 + seed, 422u).yzw * squeeze * 0.17
		+ slope_noise(p * squeeze * 37.0 + seed, 423u).yzw * squeeze * 0.13;
	// Rougher in some belts than in others.
	float rough = 1.0 + 0.3 * sin(p.y * 9.0 + seed * 5.0) + 0.2 * sin(p.y * 23.0 + seed);
	return vec3(p.z, 0.0, -p.x) * jet * still + cross(p, slope) * rough * still + spin;
}

vec4 gas_color(vec3 p) {
	// Follow the wind back to where this gas came from: that winds plain bands into filaments and curls.
	vec4 all[STORMS];
	for (int i = 0; i < STORMS; i++) all[i] = storm(i);
	vec3 q = p;
	for (int i = 0; i < 44; i++) q = normalize(q - wind(q, all) * 0.016);

	float y = q.y + 0.012 * noise1(q * 5.0 + seed, 441u);
	float tone = 0.5 + 1.15 * layers(vec3(seed, y * 7.5, seed * 2.0), 5, 0.62, 451u);
	float hue = layers(vec3(seed * 3.0, y * 5.0, 2.0), 4, 0.6, 461u);
	vec3 color = mix(low_color, high_color, smoothstep(0.22, 0.78, tone));
	color = mix(color, low_color * vec3(0.62, 0.45, 0.36), smoothstep(0.12, 0.55, hue) * smoothstep(0.75, 0.35, tone) * 0.85);
	color = mix(color, high_color * vec3(0.72, 0.82, 0.98), smoothstep(0.1, 0.5, -hue) * 0.45);
	color *= 1.0 + 0.22 * layers(q * vec3(5.0, 46.0, 5.0) + seed, 5, 0.65, 471u);
	// Dull and bluish towards the poles.
	color = mix(color, mix(low_color, high_color, 0.4) * vec3(0.62, 0.72, 0.85), smoothstep(0.62, 0.95, abs(p.y)) * 0.7);
	for (int i = 0; i < STORMS; i++) {
		vec4 s = all[i];
		float reach = storm_reach(q, s);
		if (reach > 2.0) continue;
		vec3 tint = i == 0 ? low_color * vec3(1.0, 0.50, 0.34) : high_color * 1.08;
		float ring = i == 0 ? smoothstep(0.75, 1.0, reach) * smoothstep(1.35, 1.05, reach) : 0.0;
		// The wind has wound this noise into a spiral.
		float curl = i == 0 ? 1.0 + 0.55 * layers(q * vec3(16.0, 26.0, 16.0) + seed, 5, 0.6, 481u) - 0.18 * smoothstep(0.5, 0.0, reach) : 1.0;
		color = mix(color, tint * curl, smoothstep(1.03, 0.84, reach) * 0.9);
		color = mix(color, high_color, ring * 0.7);
	}
	return vec4(color, 0.0);
}

float height_at(vec3 p) {
	if (kind == 2) return 0.0;
	float ignored;
	return kind == 0 ? earth_height(p) * 0.022 : moon_height(p, ignored) * 0.9;
}

void fragment() {
	float longitude = (UV.x - 0.5) * TAU;
	float latitude = (0.5 - UV.y) * PI;
	vec3 p = vec3(cos(latitude) * sin(longitude), sin(latitude), cos(latitude) * cos(longitude));
	if (layer == 0) {
		vec4 color = kind == 0 ? earth_color(p) : kind == 1 ? moon_color(p) : gas_color(p);
		COLOR = vec4(sqrt(clamp(color.rgb, 0.0, 1.0)), color.a); // the square root spends the 8 bits where eyes see
	} else if (layer == 1) {
		vec3 east = normalize(vec3(p.z, 0.0, -p.x) + vec3(1e-6, 0.0, 0.0));
		vec3 north = cross(p, east);
		float reach = texel;
		float here = height_at(p);
		float dx = (height_at(normalize(p + east * reach)) - here) / reach;
		float dy = (height_at(normalize(p + north * reach)) - here) / reach;
		COLOR = vec4(normalize(p - east * dx - north * dy) * 0.5 + 0.5, kind == 0 ? sqrt(city_lights(p)) : 0.0);
	} else {
		COLOR = vec4(vec3(clouds(p)), 1.0);
	}
}
