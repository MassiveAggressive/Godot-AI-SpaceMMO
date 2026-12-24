shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// Stars infinitely far away: an instance's place is its direction, its custom data the colour and the size.
void vertex() {
	vec3 direction = mat3(VIEW_MATRIX) * MODEL_MATRIX[3].xyz;
	vec4 at = PROJECTION_MATRIX * vec4(direction, 1.0);
	at.xy += VERTEX.xy * 2.0 * INSTANCE_CUSTOM.a / VIEWPORT_SIZE * (VIEWPORT_SIZE.y / 1080.0) * at.w;
	POSITION = vec4(at.xy, at.w * 1e-7, at.w);
	VERTEX = direction;
	COLOR.rgb = INSTANCE_CUSTOM.rgb;
}

void fragment() {
	float glow = max(1.0 - length(UV - 0.5) * 2.0, 0.0);
	ALBEDO = COLOR.rgb * glow * glow;
}
