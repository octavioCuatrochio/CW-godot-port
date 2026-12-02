extends SceneTree
# Checks that Unity's soft-particle depth decode (LinearEyeDepth via _ZBufferParams, as in the generated programs)
# gives the right eye-space distance with Godot's depth texture. Wall at z=-10 (eye depth 10), quad at eye depth 7.
# Expected output colour: r = sceneZ/20 = 0.5, g = (sceneZ - partZ)/10 = 0.3.
# Run on both renderers: Compatibility (xvfb-run ... --rendering-driver opengl3) and Forward+ (Vulkan; e.g. under cage):
# GL depth and Vulkan's reverse Z decode through different _ZBufferParams (unity_deferred_common.gdshaderinc).
func _init():
	var vp := SubViewport.new(); vp.size = Vector2i(64, 64); vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(vp)
	var cam := Camera3D.new(); cam.near = 0.03; cam.far = 1000.0; cam.fov = 60.0; vp.add_child(cam); cam.current = true
	var wall := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(100, 100); pm.orientation = PlaneMesh.FACE_Z
	wall.mesh = pm; wall.position = Vector3(0, 0, -10); wall.rotation_degrees = Vector3(40, 0, 0); var wm := StandardMaterial3D.new(); wm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; wall.material_override = wm; vp.add_child(wall)
	var q := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2(50, 50); q.mesh = qm; q.position = Vector3(0, 0, -7)
	var sh := Shader.new()
	sh.code = """shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled;
#include "res://shaders/unity_deferred_common.gdshaderinc"
uniform sampler2D dt : hint_depth_texture, filter_nearest, repeat_disable;
varying vec4 tc1;
void vertex() {
	mat4 MVP = PROJECTION_MATRIX * VIEW_MATRIX * MODEL_MATRIX;
	vec4 p = MVP * vec4(VERTEX, 1.0);
	vec4 r1 = vec4(p.x, p.y, p.w, p.w) * 0.5; r1.y *= 1.0;   // _ProjectionParams.x = 1
	tc1.xy = r1.xy + r1.z; tc1.w = p.w;
	tc1.z = -(VIEW_MATRIX * MODEL_MATRIX * vec4(VERTEX, 1.0)).z;
}
void fragment() {
	UNITY_ZBUFFER_PARAMS
	float d = texture(dt, tc1.xy / tc1.w).x;   // as generated for _CameraDepthTexture (no v flip)
	float sceneZ = 1.0 / (d * U_ZBUF.z + U_ZBUF.w);
	ALBEDO = vec3(sceneZ / 20.0, (sceneZ - tc1.z) / 10.0, 0.0); ALPHA = 1.0;
}
"""
	var mat := ShaderMaterial.new(); mat.shader = sh; mat.render_priority = 1
	q.material_override = mat; q.transparency = 0.001; vp.add_child(q)
	for i in 8: await process_frame
	await RenderingServer.frame_post_draw
	var img := vp.get_texture().get_image()
	# analytic eye depth of the tilted wall along each pixel's ray
	var n := wall.global_transform.basis.z.normalized(); var p0 := wall.global_position
	for y in [6, 20, 32, 44, 58]:
		var c := img.get_pixel(32, y)
		# Forward+/Mobile store the viewport sRGB-encoded (Compatibility: as written)
		if RenderingServer.get_current_rendering_method() != "gl_compatibility": c = c.srgb_to_linear()
		var dir := cam.project_ray_normal(Vector2(32.5, y + 0.5)); var t := (p0 - cam.global_position).dot(n) / dir.dot(n)
		var hit := cam.global_position + dir * t
		print("depth_check row ", y, " measured=", snapped(c.r * 20.0, 0.08), " expected=", snapped(-hit.z, 0.01))
	quit()
