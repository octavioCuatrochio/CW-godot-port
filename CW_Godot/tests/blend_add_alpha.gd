extends SceneTree
# Does Godot's spatial blend_add weight the source by ALPHA (GL SRC_ALPHA, ONE) or not (ONE, ONE)? Unity "Blend One One" = no.
func _init():
	var vp := SubViewport.new(); vp.size = Vector2i(32, 32); vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	vp.transparent_bg = false
	root.add_child(vp)
	var cam := Camera3D.new(); cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = 1.0; cam.position = Vector3(0, 0, 5)
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.2, 0.2, 0.2); cam.environment = env
	vp.add_child(cam); cam.current = true
	var sh := Shader.new()
	sh.code = "shader_type spatial;\nrender_mode unshaded, blend_add, depth_draw_never;\nvoid fragment(){ ALBEDO = vec3(0.5, 0.0, 0.0); ALPHA = 0.0; }"
	var mat := ShaderMaterial.new(); mat.shader = sh
	var mi := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(2, 2); mi.mesh = q; mi.material_override = mat
	vp.add_child(mi)
	for f in 5: await process_frame
	print("[blendadd] pixel ", vp.get_texture().get_image().get_pixel(16, 16), " (bg 0.2 gray; ONE,ONE -> red 0.7; SRC_ALPHA,ONE -> 0.2)")
	quit()
