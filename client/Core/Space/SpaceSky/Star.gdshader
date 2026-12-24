shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// A system's star as a camera sees it: far too bright to show a surface, a white core that melts into its own glare,
// with a wide faint halo and thin streaks.
#include "SkyDisc.gdshaderinc"

uniform vec3 light_color : source_color = vec3(1.0, 0.85, 0.55);

const float MARGIN = 14.0;

varying flat vec3 center_view;

void vertex() {
	center_view = place_disc(VERTEX, POSITION, MODEL_MATRIX, VIEW_MATRIX, PROJECTION_MATRIX, MARGIN);
}

void fragment() {
	vec3 ray = normalize(VERTEX);
	vec3 nearest = ray * dot(ray, center_view) - center_view;
	float off = length(nearest);
	float core = exp(-pow(off / 1.05, 4.0));
	float glare = 0.55 / (1.0 + pow(off / 0.95, 2.6));
	float halo = 0.05 / (1.0 + off * off * 0.06);
	float angle = atan(nearest.y, nearest.x);
	float streaks = pow(abs(cos(angle * 3.0 + 0.4)), 90.0) * 0.16 + pow(abs(cos(angle * 7.0 + 1.3)), 40.0) * 0.035;
	streaks *= exp(-off * 0.36);
	float fade = 1.0 - smoothstep(MARGIN * 0.45, MARGIN * 0.97, off);
	vec3 warm = mix(light_color, vec3(1.0), 0.25);
	ALBEDO = dithered((mix(warm, vec3(1.0), 0.8) * core * 1.5 + warm * glare + light_color * (halo + streaks)) * fade, FRAGCOORD.xy);
}
