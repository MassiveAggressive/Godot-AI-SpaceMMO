shader_type spatial;
// One mesh, one material: whole parts of a ship spin in the vertex shader, so the ship stays in the game's MultiMesh batch.
// UV2.x = spinning group (0 still, 1..3), UV2.y = glow (0 none, 0.5 lamp, 1 the sun core).
// Never use INSTANCE_ID here: the batch repacks its instances every frame, so a ship's number changes.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D orm_tex : hint_default_white, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 pivot[4];
uniform vec3 axis[4];
/** Turns per minute. Whole numbers only: Godot's TIME starts over every hour, and a whole number then shows no jump. */
uniform float rpm[4];
uniform vec3 lamp_color : source_color = vec3(1.0, 0.6, 0.25);
uniform float lamp_energy = 2.0;
uniform vec3 sun_color : source_color = vec3(1.0, 0.62, 0.16);
uniform float sun_energy = 1.7;
varying vec3 local_pos;
varying flat float glow;

float flow(vec3 p) { // cheap boiling pattern, -1..1
	p += 0.9 * sin(p.yzx * 1.7 + TIME * vec3(0.43, 0.31, 0.37));
	p += 0.6 * sin(p.zxy * 3.1 - TIME * vec3(0.53, 0.61, 0.47));
	return sin(p.x * 2.6) * sin(p.y * 2.9 + 1.3) * sin(p.z * 2.4 + 0.7);
}

void vertex() {
	int g = int(UV2.x + 0.5);
	glow = UV2.y;
	if (g > 0) {
		float a = fract(TIME / 60.0 * rpm[g]) * TAU;
		float c = cos(a), s = sin(a);
		vec3 k = axis[g];
		mat3 turn = mat3(
			vec3(c + k.x * k.x * (1.0 - c), k.y * k.x * (1.0 - c) + k.z * s, k.z * k.x * (1.0 - c) - k.y * s),
			vec3(k.x * k.y * (1.0 - c) - k.z * s, c + k.y * k.y * (1.0 - c), k.z * k.y * (1.0 - c) + k.x * s),
			vec3(k.x * k.z * (1.0 - c) + k.y * s, k.y * k.z * (1.0 - c) - k.x * s, c + k.z * k.z * (1.0 - c)));
		VERTEX = pivot[g] + turn * (VERTEX - pivot[g]);
		NORMAL = turn * NORMAL; // the light has to slide over the part as it turns
		TANGENT = turn * TANGENT;
		BINORMAL = turn * BINORMAL;
	}
	local_pos = VERTEX - pivot[1];
}

void fragment() {
	vec3 orm = texture(orm_tex, UV).rgb;
	ALBEDO = texture(albedo_tex, UV).rgb * COLOR.rgb;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	AO = orm.r;
	ROUGHNESS = orm.g;
	METALLIC = orm.b;
	if (glow > 0.75) {
		float f = 0.5 + 0.5 * flow(local_pos * 1.6);
		float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
		ALBEDO = vec3(0.0);
		EMISSION = mix(sun_color * vec3(1.0, 0.55, 0.35), sun_color + vec3(0.0, 0.26, 0.05), f * f) * sun_energy * (0.65 + 0.7 * f + 0.5 * rim);
	} else if (glow > 0.25) {
		ALBEDO = vec3(0.0);
		EMISSION = lamp_color * lamp_energy;
	}
}
