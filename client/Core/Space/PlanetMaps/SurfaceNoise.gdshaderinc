// Noise worked out per texel, for maps that are painted once: too slow for every frame, but it never repeats
// and stays smooth at any size.
uint hash3(ivec3 p, uint salt) {
	uint h = uint(p.x) * 73856093u ^ uint(p.y) * 19349663u ^ uint(p.z) * 83492791u ^ salt * 2654435761u;
	h = (h ^ (h >> 15u)) * 2246822519u;
	h = (h ^ (h >> 13u)) * 3266489917u;
	return h ^ (h >> 16u);
}

vec3 random3(ivec3 p, uint salt) {
	uint h = hash3(p, salt);
	return vec3(float(h & 1023u), float((h >> 10u) & 1023u), float((h >> 20u) & 1023u)) / 1023.0;
}

float corner(ivec3 cell, vec3 offset, uint salt) {
	return dot(random3(cell, salt) * 2.0 - 1.0, offset);
}

// Gradient noise, about -1 .. 1, with its slope in yzw.
vec4 slope_noise(vec3 p, uint salt) {
	ivec3 i = ivec3(floor(p));
	vec3 f = fract(p);
	vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	vec3 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
	vec3 ga = random3(i, salt) * 2.0 - 1.0;
	vec3 gb = random3(i + ivec3(1, 0, 0), salt) * 2.0 - 1.0;
	vec3 gc = random3(i + ivec3(0, 1, 0), salt) * 2.0 - 1.0;
	vec3 gd = random3(i + ivec3(1, 1, 0), salt) * 2.0 - 1.0;
	vec3 ge = random3(i + ivec3(0, 0, 1), salt) * 2.0 - 1.0;
	vec3 gf = random3(i + ivec3(1, 0, 1), salt) * 2.0 - 1.0;
	vec3 gg = random3(i + ivec3(0, 1, 1), salt) * 2.0 - 1.0;
	vec3 gh = random3(i + ivec3(1, 1, 1), salt) * 2.0 - 1.0;
	float va = dot(ga, f);
	float vb = dot(gb, f - vec3(1.0, 0.0, 0.0));
	float vc = dot(gc, f - vec3(0.0, 1.0, 0.0));
	float vd = dot(gd, f - vec3(1.0, 1.0, 0.0));
	float ve = dot(ge, f - vec3(0.0, 0.0, 1.0));
	float vf = dot(gf, f - vec3(1.0, 0.0, 1.0));
	float vg = dot(gg, f - vec3(0.0, 1.0, 1.0));
	float vh = dot(gh, f - vec3(1.0, 1.0, 1.0));
	float value = va + u.x * (vb - va) + u.y * (vc - va) + u.z * (ve - va) + u.x * u.y * (va - vb - vc + vd)
		+ u.y * u.z * (va - vc - ve + vg) + u.z * u.x * (va - vb - ve + vf) + (-va + vb + vc - vd + ve - vf - vg + vh) * u.x * u.y * u.z;
	vec3 slope = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.z * (ge - ga) + u.x * u.y * (ga - gb - gc + gd)
		+ u.y * u.z * (ga - gc - ge + gg) + u.z * u.x * (ga - gb - ge + gf) + (-ga + gb + gc - gd + ge - gf - gg + gh) * u.x * u.y * u.z
		+ du * (vec3(vb, vc, ve) - va + u.yzx * vec3(va - vb - vc + vd, va - vc - ve + vg, va - vb - ve + vf)
		+ u.zxy * vec3(va - vb - ve + vf, va - vb - vc + vd, va - vc - ve + vg) + u.yzx * u.zxy * (-va + vb + vc - vd + ve - vf - vg + vh));
	return vec4(value, slope);
}

float noise1(vec3 p, uint salt) {
	return slope_noise(p, salt).x;
}

// The nearest of scattered points: how far it is, how much farther the next one is (0 on the border between two cells),
// and a random number of its cell.
vec3 cells(vec3 p, uint salt, out vec3 to) {
	ivec3 cell = ivec3(floor(p));
	float near = 9.0;
	float next = 9.0;
	float id = 0.0;
	to = vec3(0.0);
	for (int z = -1; z <= 1; z++)
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		ivec3 at = cell + ivec3(x, y, z);
		vec3 there = p - vec3(at) - random3(at, salt);
		float far = length(there);
		if (far < near) {
			next = near;
			near = far;
			id = random3(at, salt + 9u).x;
			to = there;
		} else next = min(next, far);
	}
	return vec3(near, next - near, id);
}

const mat3 TURN = mat3(vec3(0.0, 0.8, 0.6), vec3(-0.8, 0.36, -0.48), vec3(-0.6, -0.48, 0.64));

float layers(vec3 p, int count, float keep, uint salt) {
	float sum = 0.0;
	float weight = 1.0;
	for (int i = 0; i < count; i++) {
		sum += weight * noise1(p, salt + uint(i));
		p = TURN * p * 2.03;
		weight *= keep;
	}
	return sum;
}

// Mountains as water leaves them: fine detail fades where the ground is already steep, so valleys stay smooth and
// ridges are sharp.
float eroded(vec3 p, int count, uint salt) {
	float sum = 0.0;
	float weight = 1.0;
	vec3 slope = vec3(0.0);
	mat3 back = mat3(1.0);
	for (int i = 0; i < count; i++) {
		vec4 n = slope_noise(p, salt + uint(i));
		slope += back * n.yzw * weight;
		sum += weight * (1.0 - abs(n.x) * 2.2) / (1.0 + dot(slope, slope) * 0.6);
		p = TURN * p * 2.03;
		back = back * transpose(TURN);
		weight *= 0.5;
	}
	return sum;
}
