// Port of Unity 3.5 legacy forward-base fragment program, keywords LIGHTMAP_ON DIRLIGHTMAP_OFF
// (from the compiled ARBfp1.0 in Normal-Diffuse.asset):
//   R1 = tex(unity_Lightmap, uv1); R0 = tex(_MainTex, uv0) * _Color; R1.xyz *= R1.w; color = R0 * R1 * 8
// Unity rendered in gamma space, so the math is done on raw (non-sRGB-decoded) values and converted to linear
// at the end; Godot's linear tonemap + sRGB output then reproduces Unity's framebuffer value (LDR, clamped).
shader_type spatial;
render_mode unshaded, cull_back;

uniform sampler2D main_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 main_tex_st = vec4(1.0, 1.0, 0.0, 0.0);   // Unity _MainTex_ST (scale.xy, offset.zw), Unity UV space
uniform vec4 color = vec4(1.0);                         // Unity _Color, raw gamma value (no conversion)
uniform sampler2D lightmap : hint_default_black, filter_linear, repeat_disable;
uniform vec4 lightmap_st = vec4(1.0, 1.0, 0.0, 0.0);    // renderer m_LightmapTilingOffset, Unity UV space
uniform bool alpha_test = false;
uniform float cutoff = 0.5;

vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

// AssetRipper writes glTF UVs with V flipped (v_gltf = 1 - v_unity) and PNGs top-down,
// so Unity ST transforms are applied in Unity UV space and flipped back for sampling.
vec2 unity_st(vec2 uv_gltf, vec4 st) {
	vec2 u = vec2(uv_gltf.x, 1.0 - uv_gltf.y);
	u = u * st.xy + st.zw;
	return vec2(u.x, 1.0 - u.y);
}

void fragment() {
	vec4 albedo = texture(main_tex, unity_st(UV, main_tex_st));
	vec4 r0 = albedo * color;
	vec4 lm = texture(lightmap, unity_st(UV2, lightmap_st));
	vec3 c = r0.rgb * (lm.rgb * lm.a) * 8.0;
	if (alpha_test && r0.a < cutoff) discard;
	ALBEDO = to_linear(c);
}
