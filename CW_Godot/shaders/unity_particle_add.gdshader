// Unity built-in "Particles/Additive" (AssetRipper_Export/BuiltinShaders/Particle Add.shader), SOFTPARTICLES_OFF:
//   color = 2 * vertexColor * _TintColor * tex       Blend SrcAlpha One, AlphaTest Greater 0.01, ZWrite Off, Cull Off,
//   ColorMask RGB, Fog { Color (0,0,0,0) } -> fog fades the additive contribution to black instead of to the fog colour.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, fog_disabled;

uniform sampler2D main_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 main_tex_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 tint_color = vec4(0.5);
global uniform vec4 cw_fog_params;     // see unity_legacy.gdshaderinc

// Unity's framebuffer value is the gamma-space result. Forward+/Mobile encode shader output to sRGB (-> convert to
// linear first); the Compatibility renderer writes it unencoded (OUTPUT_IS_SRGB) -> output the gamma value directly.
vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
vec3 unity_out(vec3 c, bool output_is_srgb) { return output_is_srgb ? clamp(c, 0.0, 1.0) : to_linear(c); }
vec2 unity_st(vec2 uv_gltf, vec4 st) {
	vec2 u = vec2(uv_gltf.x, 1.0 - uv_gltf.y);
	u = u * st.xy + st.zw;
	return vec2(u.x, 1.0 - u.y);
}

void fragment() {
	vec4 c = 2.0 * COLOR * tint_color * texture(main_tex, unity_st(UV, main_tex_st));
	if (c.a <= 0.01) discard;
	float z = -VERTEX.z; float fm = cw_fog_params.x; float fog = 1.0;
	if (fm > 2.5) { float e = cw_fog_params.y * z; fog = exp(-e * e); }
	else if (fm > 1.5) fog = exp(-cw_fog_params.y * z);
	else if (fm > 0.5) fog = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0);
	ALBEDO = unity_out(c.rgb * fog, OUTPUT_IS_SRGB);
	ALPHA = clamp(c.a, 0.0, 1.0);
}
