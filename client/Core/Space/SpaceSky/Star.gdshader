shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// A system's star: a bright disc, the only thing in the sky bright enough to glow, in a wide soft corona.
#include "SkyDisc.gdshaderinc"

uniform vec3 light_color : source_color = vec3(1.0, 0.85, 0.55);

varying flat vec3 center_view;

const float MARGIN = 5.0;

void vertex() {
	center_view = place_disc(VERTEX, POSITION, MODEL_MATRIX, VIEW_MATRIX, PROJECTION_MATRIX, MARGIN);
}

void fragment() {
	vec3 ray = normalize(VERTEX);
	float off = length(ray * dot(ray, center_view) - center_view);
	float disc = 1.0 - smoothstep(0.93, 1.03, off);
	float rim = sqrt(max(1.0 - off * off, 0.0));
	float fade = 1.0 - smoothstep(1.0, MARGIN * 0.95, off);
	float corona = fade * fade * (0.30 / (0.35 + off * off));
	vec3 color = mix(light_color, vec3(1.0), 0.15 + 0.4 * rim) * disc * (0.95 + 0.35 * rim);
	ALBEDO = dithered(color + light_color * corona * (1.0 - disc), FRAGCOORD.xy);
}
