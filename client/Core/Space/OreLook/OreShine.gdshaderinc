// What polished metal mirrors in empty space, where there is nothing to mirror: a made-up bright sky above and behind
// the camera with a darker band across it, so the metal has lights and darks that move as the rock turns.
float shine(vec3 normal, vec3 view) {
	vec3 mirrored = reflect(-view, normal);
	float sky = smoothstep(-0.5, 0.9, mirrored.y + mirrored.z * 0.35);
	float band = 0.5 + 0.5 * sin(mirrored.y * 7.0 + mirrored.x * 3.0);
	return 0.16 + 0.85 * sky * (0.55 + 0.45 * band);
}
