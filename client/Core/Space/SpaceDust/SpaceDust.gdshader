shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Every dust mote lives in a box that follows the camera: a mote that falls behind one side reappears on the
// other, so the field never ends. Motes are camera-facing soft dots; INSTANCE_CUSTOM holds
// (brightness, unused, size, twinkle seed).
uniform vec3 center;
uniform vec2 box_size = vec2(600.0, 600.0);
uniform float dot_size = 0.5;
uniform vec3 dust_color : source_color = vec3(0.75, 0.85, 1.0);

varying float brightness;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	vec2 rel = mod(origin.xz - center.xz + box_size * 0.5, box_size) - box_size * 0.5;
	vec3 world = vec3(center.x + rel.x, origin.y, center.z + rel.y);
	vec3 right = INV_VIEW_MATRIX[0].xyz;
	vec3 up = INV_VIEW_MATRIX[1].xyz;
	world += (right * VERTEX.x + up * VERTEX.y) * dot_size * INSTANCE_CUSTOM.z;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);

	float seed = INSTANCE_CUSTOM.w;
	float twinkle = 0.6 + 0.4 * sin(TIME * (0.8 + seed * 2.5) + seed * 40.0);
	vec2 edge = 1.0 - smoothstep(0.38, 0.5, abs(rel) / box_size); // fade out before wrapping around
	brightness = INSTANCE_CUSTOM.x * twinkle * edge.x * edge.y;
}

void fragment() {
	float d = length(UV - 0.5) * 2.0;
	float glow = 1.0 - smoothstep(0.0, 1.0, d);
	ALBEDO = dust_color * brightness * glow * glow * 1.8;
}
