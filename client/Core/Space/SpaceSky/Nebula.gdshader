shader_type canvas_item;

// Paints the nebula once into a texture (SpaceSky draws that far behind everything).
uniform sampler3D noise : filter_linear, repeat_enable;
uniform vec3 color_a : source_color;
uniform vec3 color_b : source_color;
uniform float seed = 0.0;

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

void fragment() {
	vec3 p = vec3((UV - 0.5) * vec2(3.2, 2.0) * 0.12, seed);
	vec3 bent = p + 0.12 * vec3(layered(p + 0.2, 4), layered(p + 0.7, 4), 0.0);
	float gas = smoothstep(-0.12, 0.5, layered(bent, 6));
	float dust = smoothstep(0.0, 0.35, layered(bent * 1.7 + 0.5, 6));
	float mixing = smoothstep(-0.2, 0.25, layered(p * 0.8 + 0.3, 3));
	COLOR = vec4(mix(color_a, color_b, mixing) * gas * (1.0 - 0.75 * dust), 1.0);
}
