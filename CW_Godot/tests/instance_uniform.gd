extends SceneTree
# REWRITE 1.4 check: instance uniforms (int, float, vec4) on two MeshInstance3Ds sharing one ShaderMaterial, opengl3.
func _init():
	var vp := SubViewport.new(); vp.size = Vector2i(64, 32); vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(vp)
	var cam := Camera3D.new(); cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = 1.0; cam.position = Vector3(0, 0, 5)
	vp.add_child(cam); cam.current = true
	var sh := Shader.new()
	sh.code = "shader_type spatial;\nrender_mode unshaded;\ninstance uniform vec4 u_st = vec4(0.0);\ninstance uniform int u_layer = 0;\ninstance uniform float u_radius = 0.0;\nvoid fragment(){ ALBEDO = vec3(u_st.x, float(u_layer) / 31.0, u_radius); }"
	var mat := ShaderMaterial.new(); mat.shader = sh
	var vals = [[Vector4(0.25, 0, 0, 0), 31, 0.5], [Vector4(1.0, 0, 0, 0), 0, 1.0]]
	for i in 2:
		var mi := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(1, 1); mi.mesh = q
		mi.material_override = mat; mi.position = Vector3(-0.5 + i, 0, 0)
		vp.add_child(mi)
		mi.set_instance_shader_parameter("u_st", vals[i][0]); mi.set_instance_shader_parameter("u_layer", vals[i][1]); mi.set_instance_shader_parameter("u_radius", vals[i][2])
	for f in 5: await process_frame
	var img := vp.get_texture().get_image()
	print("[iu] left ", img.get_pixel(16, 16), " right ", img.get_pixel(48, 16), " renderer ", RenderingServer.get_current_rendering_method())
	quit()
