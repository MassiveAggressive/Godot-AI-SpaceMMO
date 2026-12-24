// Shared by everything far below the ships (planets, moons, the star): each is a square facing the camera, drawn at
// the far end of the depth range so that everything else covers it, whatever the camera's far distance.
uniform float radius = 1000.0; // metres

// Returns the body's centre from the camera, in radii.
vec3 place_disc(inout vec3 vertex, out vec4 position, mat4 model, mat4 view, mat4 projection, float margin) {
	vec3 center = (view * model[3]).xyz;
	float away = length(center);
	vec3 forward = center / away;
	vec3 right = normalize(cross(forward, vec3(0.0, 1.0, 0.0)));
	vec3 up = cross(right, forward);
	// The outline of a sphere is a little wider than its radius seen from its centre's distance.
	float reach = radius * away / sqrt(away * away - radius * radius) * margin;
	vertex = center + (right * vertex.x + up * vertex.y) * 2.0 * reach;
	position = projection * vec4(vertex, 1.0);
	position.z = position.w * 1e-7; // reversed depth: 0 is infinitely far
	return center / radius;
}

// Adds up to half a step of the screen's 8-bit colours, so that dark gradients do not show bands. The steps are finer
// in dark colours (the screen's are not linear).
vec3 dithered(vec3 color, vec2 pixel) {
	float grain = (fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715)))) - 0.5) / 255.0;
	return max(color + grain * 2.2 * pow(max(color, vec3(0.0)) + 0.0003, vec3(0.55)), 0.0);
}
