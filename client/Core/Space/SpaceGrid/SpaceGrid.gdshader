shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

uniform vec3 background_color : source_color = vec3(0.01, 0.015, 0.035);
uniform vec3 line_color : source_color = vec3(0.15, 0.3, 0.6);
uniform vec3 border_color : source_color = vec3(0.4, 0.7, 1.0);
uniform float cell_size = 50.0;
uniform float line_width = 0.6;
uniform vec2 map_size = vec2(2000.0, 1200.0);

varying vec2 world_xz;

void vertex() {
	world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// 1 on grid lines, 0 between them, anti-aliased by screen-space derivatives.
float grid_line(vec2 p, float spacing, float width) {
	vec2 d = abs(fract(p / spacing + 0.5) - 0.5) * spacing;
	vec2 aa = fwidth(p);
	vec2 l = 1.0 - smoothstep(vec2(width * 0.5), vec2(width * 0.5) + aa, d);
	return max(l.x, l.y);
}

void fragment() {
	float minor = grid_line(world_xz, cell_size, line_width) * 0.35;
	float major = grid_line(world_xz, cell_size * 5.0, line_width * 2.0) * 0.7;
	float edge = min(min(world_xz.x, world_xz.y), min(map_size.x - world_xz.x, map_size.y - world_xz.y));
	float border = 1.0 - smoothstep(2.0, 2.0 + fwidth(edge), edge);

	vec3 color = mix(background_color, line_color, max(minor, major));
	ALBEDO = mix(color, border_color, border);
}
