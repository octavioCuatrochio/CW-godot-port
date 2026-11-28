@tool
extends EditorScenePostImport
## Applies Unity per-renderer data that glTF can't carry (written by _tools/build_level.py into
## res://levels/<level>/<level>_render.json): baked lightmaps (index + tiling/offset), material _Color and
## _MainTex tiling, renderer enabled flag. Renderers are addressed by child-index path from the glb root,
## which AssetRipper and Godot both keep in Unity's order (names are checked too).

const LM_SHADER := preload("res://shaders/unity_lightmapped.gdshader")


func _post_import(scene: Node) -> Object:
	var src := get_source_file().get_file().get_basename()       # buildplayer-bay7
	var level := src.trim_prefix("buildplayer-")
	var json_path := "res://levels/%s/%s_render.json" % [level, level]
	if not FileAccess.file_exists(json_path):
		push_warning("level_import: no %s" % json_path)
		return scene
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(json_path))
	var lightmaps := []
	for f in data["lightmaps"]:
		lightmaps.append(load("res://levels/%s/%s" % [level, f]))
	var glb_root := scene.get_child(0)
	var n_lm := 0
	var n_other := 0
	var problems := 0
	for r in data["renderers"]:
		var node: Node = glb_root
		for i in r["path"]:
			node = node.get_child(int(i))
		if String(node.name) != String(r["name"]).validate_node_name():
			push_error("level_import: path mismatch %s vs %s" % [node.name, r["name"]])
			problems += 1
			continue
		if not (node is MeshInstance3D):
			continue
		var mi := node as MeshInstance3D
		if not r["enabled"]:
			mi.visible = false
		var mats: Array = r["materials"]
		for s in mi.mesh.get_surface_count():
			var info = mats[s] if s < mats.size() else null
			var base := mi.mesh.surface_get_material(s)
			var albedo: Texture2D = base.albedo_texture if base is BaseMaterial3D else null
			var st := Vector4(1, 1, 0, 0)
			var col := Color(1, 1, 1, 1)
			if info != null:
				if info["tex"].has("_MainTex"):
					var a: Array = info["tex"]["_MainTex"]["st"]
					st = Vector4(a[0], a[1], a[2], a[3])
				if info["colors"].has("_Color"):
					var c: Array = info["colors"]["_Color"]
					col = Color(c[0], c[1], c[2], c[3])
			var lmi := int(r["lightmap"])
			if lmi != 255 and lmi < lightmaps.size():
				var m := ShaderMaterial.new()
				m.shader = LM_SHADER
				m.set_shader_parameter("main_tex", albedo)
				m.set_shader_parameter("main_tex_st", st)
				m.set_shader_parameter("color", Vector4(col.r, col.g, col.b, col.a))
				m.set_shader_parameter("lightmap", lightmaps[lmi])
				var l: Array = r["lightmap_st"]
				m.set_shader_parameter("lightmap_st", Vector4(l[0], l[1], l[2], l[3]))
				if info != null and (String(info["shader"]).contains("AlphaTest") or String(info["shader"]).contains("Cutout")):
					m.set_shader_parameter("alpha_test", true)
					m.set_shader_parameter("cutoff", info["floats"].get("_Cutoff", 0.5))
				mi.set_surface_override_material(s, m)
				n_lm += 1
			elif base is BaseMaterial3D:
				var m2 := (base as BaseMaterial3D).duplicate()
				# Unity _MainTex_ST in Unity UV space -> glTF (V-flipped) UV space
				m2.uv1_scale = Vector3(st.x, st.y, 1)
				m2.uv1_offset = Vector3(st.z, 1.0 - st.y - st.w, 0)
				m2.albedo_color = Color(col.r, col.g, col.b, col.a)  # NOTE: Unity ambient/SH scale for unlit-by-lightmap renderers unverified
				mi.set_surface_override_material(s, m2)
				n_other += 1
	print("level_import %s: %d lightmapped surfaces, %d other, %d problems" % [level, n_lm, n_other, problems])
	return scene
