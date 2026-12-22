shader_type spatial;
// Nuggets of metal in an ore rock (OreLook).
#include "OreShine.gdshaderinc"

uniform vec3 metal : source_color = vec3(1.0, 0.75, 0.15);

void fragment() {
	ALBEDO = metal * shine(NORMAL, VIEW);
	METALLIC = 0.35;
	ROUGHNESS = 0.3;
	SPECULAR = 0.8;
	EMISSION = ALBEDO * 0.3;
}
