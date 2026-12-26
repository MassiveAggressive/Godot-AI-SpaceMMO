@tool
extends EditorScenePostImport
# Runs when Godot imports Girdap.glb: swaps the plain material for the one that spins the rotor, cage and turbine.
# Works from any folder, as long as Girdap.gdshader lies beside the .glb.

# Godot axes, metres from the ship's center (printed by 2_boya.py): still hull, rotor, cage, turbine
const PIVOT := [Vector3.ZERO, Vector3(0, 0.2041, 0.6136), Vector3(0, 0.2041, 0.6136), Vector3(0, 0.0141, 6.3136)]
const AXIS := [Vector3.UP, Vector3.UP, Vector3.UP, Vector3.BACK]
const RPM := [0.0, 9.0, -16.0, 40.0] # whole numbers, see the shader

func _post_import(scene: Node) -> Object:
	var shader: Shader = load(get_source_file().get_base_dir() + "/Girdap.gdshader")
	for node in scene.find_children("*", "MeshInstance3D", true, false):
		var mesh: Mesh = node.mesh
		for i in mesh.get_surface_count():
			var from := mesh.surface_get_material(i) as BaseMaterial3D
			if from == null: continue
			var to := ShaderMaterial.new()
			to.resource_name = "Girdap_Spin"
			to.shader = shader
			to.set_shader_parameter("albedo_tex", from.albedo_texture)
			to.set_shader_parameter("normal_tex", from.normal_texture)
			to.set_shader_parameter("orm_tex", from.roughness_texture)
			to.set_shader_parameter("pivot", PackedVector3Array(PIVOT))
			to.set_shader_parameter("axis", PackedVector3Array(AXIS))
			to.set_shader_parameter("rpm", PackedFloat32Array(RPM))
			mesh.surface_set_material(i, to)
	return scene
