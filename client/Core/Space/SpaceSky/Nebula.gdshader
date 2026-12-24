shader_type canvas_item;
render_mode unshaded;

// Paints the far background once into a texture (SpaceSky draws that behind everything): the band of the galaxy with
// its dark dust lanes, tinted with the system's colours, and faint gas around it.
#include "../PlanetMaps/SurfaceNoise.gdshaderinc"

uniform vec3 color_a : source_color;
uniform vec3 color_b : source_color;
uniform float seed = 0.0;

void fragment() {
	vec2 at = (UV - 0.5) * vec2(3.2, 2.0);
	vec3 p = vec3(at, seed * 10.0);
	float tilt = 0.5 + seed;
	float across = dot(at - vec2(0.1, 0.15), vec2(sin(tilt), cos(tilt))) + 0.16 * layers(p * 1.3, 4, 0.5, 1u);
	float band = exp(-across * across * 5.5);
	float cloudy = 0.55 + 0.9 * layers(p * 2.2, 9, 0.6, 11u);
	float core = exp(-dot(at - vec2(0.5, 0.0), at - vec2(0.5, 0.0)) * 1.6);
	float lanes = smoothstep(0.05, 0.62, eroded(p * 1.6 + 3.0, 9, 21u) * 0.62 - 0.32 + 0.5 * layers(p * 1.1, 4, 0.5, 31u)) * exp(-across * across * 16.0);
	vec3 light = mix(color_a, color_b, smoothstep(-0.3, 0.5, layers(p * 0.9 + 5.0, 4, 0.5, 41u) + core * 0.4));
	vec3 color = light * max(cloudy, 0.0) * (band * (0.7 + 0.8 * core) + 0.10) * (1.0 - 0.88 * lanes);
	// Countless stars too faint to tell apart.
	float grain = pow(max(noise1(p * 260.0, 51u), 0.0), 3.0) * 2.5 * band;
	COLOR = vec4(color + vec3(0.8, 0.85, 1.0) * grain * 0.25 * (1.0 - lanes), 1.0);
}
