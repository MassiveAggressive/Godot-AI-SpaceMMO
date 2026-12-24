shader_type spatial;
// Crystals growing out of an ore rock (OreLook): glassy, deep in colour at the root and bright at the tips and edges,
// with a lighter heart seen through the faces. COLOR.r is how far up the crystal the place is.
#include "OreShine.gdshaderinc"

uniform vec3 tint : source_color = vec3(0.75, 0.45, 1.0);

void fragment() {
	float up = COLOR.r;
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float rim = pow(1.0 - facing, 3.0);
	float mirror = shine(NORMAL, VIEW);
	vec3 deep = tint * tint * 0.35;
	ALBEDO = mix(deep, tint * 0.8, up * 0.8) * (0.45 + 0.6 * mirror);
	METALLIC = 0.0;
	ROUGHNESS = 0.1;
	SPECULAR = 0.9;
	EMISSION = tint * (0.06 + 0.22 * up * facing + 0.35 * rim) + vec3(0.12) * mirror * mirror;
}
