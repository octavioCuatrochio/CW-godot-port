// Unity built-in "Particles/VertexLit Blended" (AssetRipper_Export/BuiltinShaders/Particle VertexLit Blended.shader), fixed function:
//   Lighting On, Material { Emission [_EmisColor] }, ColorMaterial AmbientAndDiffuse (vertex color = ambient + diffuse material)
//   primary = clamp(_EmisColor + vcol * (lightModelAmbient + sum lights), 0, 1); primary.a = vcol.a
//   SetTexture [_MainTex] { combine primary * texture }  ; Blend SrcAlpha OneMinusSrcAlpha, ZWrite Off, Cull Off,
//   AlphaTest Greater 0.001, ColorMask RGB; fixed-function fog.
// Light sum: Unity's runtime-generated fixed-function program (not in any file) is not captured yet -> ambient only here.
// Exact whenever the emission saturates (bay7 distantfog: _EmisColor = (1,1,1)).
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, fog_disabled;

uniform sampler2D main_tex : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform vec4 main_tex_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 emis_color = vec4(0.2, 0.2, 0.2, 0.0);
global uniform vec4 cw_ambient;
global uniform vec4 cw_fog_color;
global uniform vec4 cw_fog_params;

vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
vec2 unity_st(vec2 uv_gltf, vec4 st) {
	vec2 u = vec2(uv_gltf.x, 1.0 - uv_gltf.y);
	u = u * st.xy + st.zw;
	return vec2(u.x, 1.0 - u.y);
}

void fragment() {
	vec4 primary = vec4(clamp(emis_color.rgb + COLOR.rgb * cw_ambient.rgb, 0.0, 1.0), COLOR.a);
	vec4 c = primary * texture(main_tex, unity_st(UV, main_tex_st));
	if (c.a <= 0.001) discard;
	float z = -VERTEX.z; float fm = cw_fog_params.x; float ff = 1.0;
	if (fm > 2.5) { float e = cw_fog_params.y * z; ff = exp(-e * e); }
	else if (fm > 1.5) ff = exp(-cw_fog_params.y * z);
	else if (fm > 0.5) ff = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0);
	vec3 rgb = mix(cw_fog_color.rgb, c.rgb, clamp(ff, 0.0, 1.0));
	ALBEDO = OUTPUT_IS_SRGB ? clamp(rgb, 0.0, 1.0) : to_linear(rgb);
	ALPHA = clamp(c.a, 0.0, 1.0);
}
