// Paints one map of a planet or moon, once, as a chart of its whole surface (longitude across, latitude down):
// PlanetMaps keeps the result as a texture and Planet.gdshader wraps it around the sphere. Slow on purpose: it runs
// for a single frame. PlanetMaps makes one shader of it for each KIND (PlanetKind) and LAYER (0 colour, alpha: open
// water; 1 the ground's direction, alpha: its own light; 2 clouds): all of them in one would take far too long to compile.
#include "SurfaceNoise.gdshaderinc"

uniform float seed = 0.0;
uniform float texel = 0.003; // the angle one texel spans, in radians
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 accent_color : source_color;
uniform float amount = 1.0; // how wild it is: a giant's storms, a volcanic world's lava

#if KIND == 0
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
#endif

#if LAYER == 2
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
	float wisps = 1.0 - abs(layers(q * 5.0 + bend * 1.2 + seed, 8, 0.6, 181u)) * 1.7;
	// More over the equator and the stormy middle latitudes, less over the deserts.
	float often = 0.10 * smoothstep(0.22, 0.0, latitude) - 0.20 * smoothstep(0.15, 0.32, latitude) * smoothstep(0.58, 0.42, latitude)
		+ 0.12 * smoothstep(0.55, 0.75, latitude);
	float cover = smoothstep(0.04, 0.66, sheets + often + 0.22 * wisps - 0.06);
	// Fields of small fair-weather clouds between the big systems.
	float puffs = smoothstep(0.25, 0.75, layers(p * 42.0 + bend * 3.0 + seed, 5, 0.6, 191u) + 0.5 * layers(p * 5.0 + seed, 4, 0.5, 201u));
	return clamp(cover * (0.72 + 0.4 * wisps) + 0.45 * puffs * (1.0 - cover), 0.0, 1.0);
}
#endif

#if KIND != 0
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
#endif

#if KIND == 1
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
#endif

#if KIND == 2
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
	return vec3(p.z, 0.0, -p.x) * jet * still + cross(p, slope) * rough * still * amount + spin;
}

vec4 gas_color(vec3 p) {
	// Follow the wind back to where this gas came from: that winds plain bands into filaments and curls.
	vec4 all[STORMS];
	for (int i = 0; i < STORMS; i++) all[i] = storm(i);
	vec3 q = p;
	for (int i = 0; i < 44; i++) q = normalize(q - wind(q, all) * 0.016);

	float y = q.y + 0.012 * noise1(q * 5.0 + seed, 441u);
	float tone = 0.5 + 1.15 * min(0.35 + 0.65 * amount, 1.0) * layers(vec3(seed, y * 7.5, seed * 2.0), 5, 0.62, 451u);
	float hue = layers(vec3(seed * 3.0, y * 5.0, 2.0), 4, 0.6, 461u);
	vec3 color = mix(low_color, high_color, smoothstep(0.22, 0.78, tone));
	color = mix(color, accent_color * 0.7, smoothstep(0.12, 0.55, hue) * smoothstep(0.75, 0.35, tone) * 0.85);
	color = mix(color, high_color * vec3(0.72, 0.82, 0.98), smoothstep(0.1, 0.5, -hue) * 0.45);
	color *= 1.0 + 0.22 * layers(q * vec3(5.0, 46.0, 5.0) + seed, 5, 0.65, 471u);
	// Dull and bluish towards the poles.
	color = mix(color, mix(low_color, high_color, 0.4) * vec3(0.62, 0.72, 0.85), smoothstep(0.62, 0.95, abs(p.y)) * 0.7);
	for (int i = 0; i < STORMS; i++) {
		vec4 s = all[i];
		float reach = storm_reach(q, s);
		if (reach > 2.0) continue;
		vec3 tint = i == 0 ? accent_color : high_color * 1.08;
		float ring = i == 0 ? smoothstep(0.75, 1.0, reach) * smoothstep(1.35, 1.05, reach) : 0.0;
		// The wind has wound this noise into a spiral.
		float curl = i == 0 ? 1.0 + 0.55 * layers(q * vec3(16.0, 26.0, 16.0) + seed, 5, 0.6, 481u) - 0.18 * smoothstep(0.5, 0.0, reach) : 1.0;
		color = mix(color, tint * curl, smoothstep(1.03, 0.84, reach) * 0.9);
		color = mix(color, high_color, ring * 0.7);
	}
	return vec4(color, 0.0);
}
#endif

// ---- Bare worlds: desert, volcanoes, ice, one great city, and the moons that are more than craters ----

vec3 bend(vec3 p, float scale, uint salt) {
	vec3 q = p * scale + seed;
	return vec3(layers(q, 4, 0.55, salt), layers(q + 11.0, 4, 0.55, salt + 1u), layers(q + 23.0, 4, 0.55, salt + 2u));
}

// Long winding cracks: 1 in the middle of one, falling to 0 at about this width.
float rifts(vec3 p, float scale, float width, uint salt) {
	vec3 q = p + bend(p, 2.3, salt + 30u) * 0.13;
	float line = abs(layers(q * scale + seed * 1.7, 5, 0.42, salt));
	float some = smoothstep(-0.12, 0.2, layers(p * 1.6 + seed * 4.0, 3, 0.5, salt + 20u));
	return smoothstep(width, 0.0, line) * some;
}

#if KIND == 3
float desert_plain(vec3 p) {
	return layers(p * 1.35 + bend(p, 1.5, 501u) * 0.4 + seed, 9, 0.55, 511u);
}

float desert_height(vec3 p) {
	float fresh = 0.0;
	float plain = desert_plain(p);
	float height = plain * 0.10 + 0.05 * smoothstep(0.0, 0.05, plain) + 0.045 * max(eroded(p * 5.0 + seed, 9, 521u) - 0.4, 0.0) * smoothstep(-0.05, 0.3, plain);
	float gorge = rifts(p, 1.25, 0.075, 531u);
	height -= 0.09 * gorge * (0.75 + 0.25 * layers(p * 30.0, 4, 0.6, 541u));
	height += (crater_layer(p, 4.0, 0.25, 551u, fresh) + crater_layer(p, 10.0, 0.4, 561u, fresh) + crater_layer(p, 26.0, 0.45, 571u, fresh)
		+ crater_layer(p, 60.0, 0.4, 575u, fresh)) * 0.55 * smoothstep(0.35, -0.1, plain);
	return height;
}

vec4 desert_color(vec3 p) {
	float plain = desert_plain(p);
	float dust = layers(p * 2.4 + bend(p, 2.0, 581u) * 0.7 + seed * 2.0, 9, 0.6, 591u);
	vec3 color = mix(low_color, high_color, smoothstep(-0.4, 0.45, plain * 0.7 + dust * 0.8));
	// Dark sand where the wind has swept the bright dust away.
	color = mix(color, accent_color, smoothstep(0.08, 0.42, layers(p * 1.8 + bend(p, 3.0, 601u) * 0.5 + seed * 3.0, 9, 0.6, 611u) - plain * 0.3) * 0.85);
	float gorge = rifts(p, 1.25, 0.075, 531u);
	color *= 1.0 - 0.45 * gorge;
	color *= 1.0 + 0.22 * layers(p * vec3(26.0, 60.0, 26.0) + seed, 5, 0.6, 621u);
	float cap = smoothstep(0.955, 0.968, abs(p.y) + 0.05 * dust + 0.015 * layers(p * 20.0, 4, 0.6, 631u) - (p.y < 0.0 ? 0.02 : 0.0));
	return vec4(mix(color, vec3(0.80, 0.78, 0.76), cap), 0.0);
}
#endif

#if KIND == 4
// How deep a place lies in molten rock, below 0 on firm ground.
float molten(vec3 p) {
	return amount * 0.62 - 0.36 - layers(p * 1.7 + bend(p, 2.0, 641u) * 0.45 + seed, 10, 0.55, 651u);
}

float lava_light(vec3 p) {
	float deep = molten(p);
	float width = 0.018 + 0.03 * amount;
	float cracks = max(rifts(p, 2.6, width, 661u), 0.8 * rifts(p, 6.5, width * 1.5, 671u)) * smoothstep(-0.55, -0.02, deep);
	// The seas wear a dark crust, broken into plates with fire between them.
	vec3 to;
	vec3 q = p + bend(p, 6.0, 681u) * 0.05;
	float plates = smoothstep(0.17, 0.0, cells(q * 19.0 + seed, 691u, to).y);
	float small = smoothstep(0.16, 0.0, cells(q * 52.0 + seed, 701u, to).y);
	float heat = 0.5 + 0.9 * layers(p * 4.0 + seed * 2.0, 6, 0.6, 711u);
	float sea = smoothstep(0.0, 0.05, deep) * clamp(heat * 0.24 + plates * (0.35 + 0.45 * heat) + small * 0.35 * heat, 0.0, 1.0);
	float shore = smoothstep(0.045, 0.0, abs(deep - 0.01)) * 0.75;
	return clamp(max(max(cracks, sea), shore * smoothstep(0.3, 0.6, amount)), 0.0, 1.0);
}

float volcanic_height(vec3 p) {
	float fresh = 0.0;
	float deep = molten(p);
	float rock = 0.055 * max(eroded(p * 3.4 + seed, 10, 721u) - 0.3, 0.0) + 0.02 * layers(p * 18.0 + seed, 6, 0.6, 731u);
	// Volcanoes: wide cones with a crater on top.
	vec3 to;
	vec3 c = cells(p * 2.6 + seed, 741u, to);
	float cone = c.z > 0.45 ? smoothstep(0.42, 0.05, c.x) * 0.05 - smoothstep(0.07, 0.03, c.x) * 0.035 : 0.0;
	float height = rock + cone + crater_layer(p, 14.0, 0.3, 751u, fresh) * 0.5;
	return mix(height, 0.003 * layers(p * 40.0, 3, 0.6, 761u), smoothstep(-0.03, 0.03, deep)) - 0.012 * rifts(p, 2.6, 0.05, 661u);
}

vec4 volcanic_color(vec3 p) {
	float tone = layers(p * 3.0 + bend(p, 3.0, 771u) * 0.5 + seed, 9, 0.62, 781u);
	vec3 color = mix(low_color, high_color, smoothstep(-0.35, 0.5, tone));
	// Sulphur and rust around the vents.
	color = mix(color, accent_color, smoothstep(0.2, 0.6, layers(p * 4.4 + seed * 5.0, 7, 0.6, 791u)) * 0.5);
	return vec4(color * (1.0 + 0.3 * layers(p * 36.0, 4, 0.65, 801u)), 0.0);
}
#endif

#if KIND == 5
// Great arcs across the whole globe, each with a pale ridge along it.
vec2 ice_lines(vec3 p) {
	vec2 found = vec2(0.0);
	vec3 q = p + bend(p, 1.6, 811u) * 0.16 + bend(p, 9.0, 821u) * 0.012;
	for (int i = 0; i < 46; i++) {
		vec3 r = random3(ivec3(i, int(seed * 10.0), 3), 831u);
		vec3 around = normalize(random3(ivec3(i, int(seed * 10.0), 4), 832u) * 2.0 - 1.0);
		float width = 0.003 + 0.013 * r.x * r.x * r.x;
		float off = (dot(q, around) - (r.y - 0.5) * 1.3) / width;
		float fades = smoothstep(-0.12, 0.12, noise1(p * 1.9 + float(i) * 3.1, 841u) + 0.12);
		found.x = max(found.x, exp(-off * off) * fades * (0.45 + 0.55 * r.z));
		found.y = max(found.y, exp(-off * off * 9.0) * fades * step(0.007, width));
	}
	return found;
}

float ice_height(vec3 p) {
	float fresh = 0.0;
	vec2 lines = ice_lines(p);
	return 0.012 * layers(p * 5.0 + seed, 9, 0.6, 851u) + 0.004 * lines.x - 0.003 * lines.y
		+ (crater_layer(p, 7.0, 0.07, 861u, fresh) + crater_layer(p, 22.0, 0.10, 871u, fresh)) * 0.45;
}

vec4 ice_color(vec3 p) {
	float fresh = 0.0;
	crater_layer(p, 7.0, 0.07, 861u, fresh);
	vec2 lines = ice_lines(p);
	float mottled = layers(p * 2.6 + bend(p, 2.4, 881u) * 0.7 + seed, 10, 0.62, 891u);
	vec3 color = mix(high_color, low_color, smoothstep(0.05, 0.55, mottled) * 0.75);
	color *= 1.0 + 0.13 * layers(p * 14.0 + seed, 6, 0.65, 901u);
	color = mix(color, accent_color, lines.x * 0.78);
	color = mix(color, high_color, lines.y * 0.5 + clamp(fresh * 0.5, 0.0, 0.6));
	return vec4(color, 0.0);
}
#endif

#if KIND == 6
// One city around the whole world: districts of blocks of blocks.
vec4 city(vec3 p) {
	vec3 to;
	vec3 q = p + bend(p, 3.0, 911u) * 0.012;
	vec3 region = cells(q * 4.2 + seed, 921u, to);
	vec3 district = cells(q * 27.0 + seed, 931u, to);
	vec3 block = cells(q * 95.0 + seed, 941u, to);
	// Ring roads around the middle of each region, wider apart the farther out.
	float ringed = abs(fract(sqrt(region.x) * 9.0) - 0.5) * 2.0;
	float rings = smoothstep(0.86, 0.97, ringed) * smoothstep(0.62, 0.4, region.x) * step(0.35, region.z);
	float roads = max(max(rings, smoothstep(0.02, 0.0, region.y)), max(0.55 * smoothstep(0.06, 0.0, district.y), 0.3 * smoothstep(0.12, 0.0, block.y)));
	float green = smoothstep(0.20, 0.30, layers(p * 2.6 + bend(p, 2.0, 955u) * 0.4 + seed * 2.0, 10, 0.62, 951u)); // land left alone
	return vec4(0.2 + 0.25 * smoothstep(0.5, 0.0, region.x) + district.z * 0.25 + block.z * 0.35, roads, green, block.z);
}

vec4 city_color(vec3 p) {
	vec4 c = city(p);
	vec3 color = mix(low_color, high_color, smoothstep(0.2, 0.8, c.x)) * (1.0 - 0.6 * c.y);
	color = mix(color, accent_color * (1.0 + 0.6 * layers(p * 12.0, 6, 0.6, 961u)), c.z * 0.9);
	return vec4(mix(color, vec3(0.7, 0.75, 0.8), smoothstep(0.93, 0.95, abs(p.y) + 0.05 * layers(p * 4.0, 5, 0.6, 971u))), 0.0);
}

float city_glow(vec3 p) {
	vec4 c = city(p);
	float busy = smoothstep(-0.35, 0.3, layers(p * 3.0 + seed, 6, 0.6, 981u));
	float windows = pow(max(noise1(p * 210.0, 991u) + 0.25, 0.0), 2.0) * 1.3;
	return clamp((c.y * 0.75 + windows * (0.3 + 0.7 * c.w)) * busy * (1.0 - c.z), 0.0, 1.0);
}
#endif

#if KIND >= 7
float rifted_height(vec3 p) {
	float fresh = 0.0;
	return 0.05 * max(eroded(p * 2.4 + seed, 10, 1001u) - 0.3, 0.0)
		+ (crater_layer(p, 3.0, 0.3, 1011u, fresh) + crater_layer(p, 8.0, 0.45, 1021u, fresh) + crater_layer(p, 21.0, 0.5, 1031u, fresh)
		+ crater_layer(p, 55.0, 0.5, 1035u, fresh)) * 0.7
		- 0.05 * rifts(p, 1.7, 0.06, 1041u) - 0.022 * rifts(p, 4.6, 0.07, 1051u);
}

vec4 rifted_color(vec3 p) {
	float tone = layers(p * 2.6 + bend(p, 2.0, 1061u) * 0.6 + seed, 9, 0.6, 1071u);
	vec3 color = mix(low_color, high_color, smoothstep(-0.4, 0.45, tone)) * (1.0 + 0.2 * layers(p * 30.0, 5, 0.65, 1081u));
	return vec4(mix(color, accent_color, max(rifts(p, 1.7, 0.06, 1041u), 0.7 * rifts(p, 4.6, 0.07, 1051u)) * 0.75), 0.0);
}
#endif

#if KIND == 8
// Where crystals have grown through the rock, and each one's facet: its tilt in xyz, its shade in w.
float crystal_field(vec3 p) {
	return smoothstep(0.10, 0.24, layers(p * 2.1 + bend(p, 2.6, 1091u) * 0.5 + seed * 2.0, 8, 0.6, 1101u) + 0.35 * rifts(p, 2.0, 0.10, 1111u));
}

vec4 facet(vec3 p) {
	vec3 to;
	vec3 c = cells(p * 50.0 + seed, 1121u, to);
	vec3 lean = random3(ivec3(int(c.z * 1023.0), 5, 9), 1131u) * 2.0 - 1.0;
	return vec4(lean, c.z) * vec4(vec3(1.0), 1.0) + vec4(0.0, 0.0, 0.0, 1.0) * step(c.y, 0.05);
}

float crystal_height(vec3 p) {
	float fresh = 0.0;
	return rifted_height(p) * 0.8 + 0.012 * crystal_field(p);
}

float crystal_glow(vec3 p) {
	return crystal_field(p) * pow(fract(facet(p).w), 3.0);
}

vec4 crystal_color(vec3 p) {
	float tone = layers(p * 3.0 + seed, 8, 0.6, 1141u);
	vec3 rock = mix(low_color, high_color, smoothstep(-0.4, 0.45, tone)) * (1.0 + 0.2 * layers(p * 30.0, 5, 0.65, 1151u));
	float shade = fract(facet(p).w);
	return vec4(mix(rock, accent_color * (0.35 + 1.5 * shade * shade), crystal_field(p)), 0.0);
}
#endif

// ---- What each kind is made of ----

#if KIND == 0
#define COLOR_AT earth_color
#define HEIGHT_AT(p) (earth_height(p) * 0.022)
#define LIGHT_AT city_lights
#elif KIND == 1
#define COLOR_AT moon_color
float moon_relief(vec3 p) {
	float ignored;
	return moon_height(p, ignored) * 0.9;
}
#define HEIGHT_AT moon_relief
#elif KIND == 2
#define COLOR_AT gas_color
#elif KIND == 3
#define COLOR_AT desert_color
#define HEIGHT_AT(p) (desert_height(p) * 0.42)
#elif KIND == 4
#define COLOR_AT volcanic_color
#define HEIGHT_AT(p) (volcanic_height(p) * 0.6)
#define LIGHT_AT lava_light
#elif KIND == 5
#define COLOR_AT ice_color
#define HEIGHT_AT(p) (ice_height(p) * 0.65)
#elif KIND == 6
#define COLOR_AT city_color
float city_height(vec3 p) {
	vec4 c = city(p);
	return c.x * 0.0009 * (1.0 - c.z);
}
#define HEIGHT_AT city_height
#define LIGHT_AT city_glow
#elif KIND == 7
#define COLOR_AT rifted_color
#define HEIGHT_AT(p) (rifted_height(p) * 0.55)
#else
#define COLOR_AT crystal_color
#define HEIGHT_AT(p) (crystal_height(p) * 0.55)
#define LIGHT_AT crystal_glow
#endif

void fragment() {
	float longitude = (UV.x - 0.5) * TAU;
	float latitude = (0.5 - UV.y) * PI;
	vec3 p = vec3(cos(latitude) * sin(longitude), sin(latitude), cos(latitude) * cos(longitude));
#if LAYER == 0
	vec4 color = COLOR_AT(p);
	COLOR = vec4(sqrt(clamp(color.rgb, 0.0, 1.0)), color.a); // the square root spends the 8 bits where eyes see
#elif LAYER == 1
	vec3 faces = p;
#ifdef HEIGHT_AT
	vec3 east = normalize(vec3(p.z, 0.0, -p.x) + vec3(1e-6, 0.0, 0.0));
	vec3 north = cross(p, east);
	float heights[3];
	for (int i = 0; i < 3; i++) {
		vec3 beside = i == 0 ? p : normalize(p + (i == 1 ? east : north) * texel);
		heights[i] = HEIGHT_AT(beside);
	}
	faces = normalize(p - (east * (heights[1] - heights[0]) + north * (heights[2] - heights[0])) / texel);
#endif
#if KIND == 8
	faces = normalize(faces + facet(p).xyz * 0.75 * crystal_field(p));
#endif
	float light = 0.0;
#ifdef LIGHT_AT
	light = sqrt(LIGHT_AT(p));
#endif
	COLOR = vec4(faces * 0.5 + 0.5, light);
#else
#if KIND == 6
	COLOR = vec4(vec3(clouds(p) * 0.5), 1.0); // the city must show through
#else
	COLOR = vec4(vec3(clouds(p)), 1.0);
#endif
#endif
}
