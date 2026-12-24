shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// The painted nebula, infinitely far: it follows the camera's place but not its tilt.
uniform sampler2D nebula : filter_linear, repeat_disable;
uniform float brightness = 0.12;

#include "SkyDisc.gdshaderinc"

void vertex() {
	VERTEX = mat3(VIEW_MATRIX) * (mat3(MODEL_MATRIX) * VERTEX);
	POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z = POSITION.w * 1e-7;
}

void fragment() {
	ALBEDO = dithered(texture(nebula, UV).rgb * brightness, FRAGCOORD.xy);
}
