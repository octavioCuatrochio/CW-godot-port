// Unity built-in "Nature/Terrain/Diffuse" first pass (AssetRipper_Export/BuiltinShaders/FirstPass.shader), LIGHTMAP_ON:
//   c = (control.r*splat0 + control.g*splat1 + control.b*splat2 + control.a*splat3) * lm.rgb*lm.a * 8
// splat UV = terrain UV * _SplatN_ST (engine: size/tileSize, tileOffset/tileSize); control = alphamap 0 (raw ARGB32 rows,
// bottom-up like Unity, so it is sampled with Unity's V). LIGHTMAP_OFF uses the ambient like unity_legacy.gdshaderinc.
// Up to 4 splats (one control map) - the AddPass for 5..8 is not needed by the converted maps so far.
shader_type spatial;
render_mode unshaded, fog_disabled, cull_back;

// Unity sampling of the splat textures (masterTextureLimit + GL_LINEAR_MIPMAP_NEAREST), as in unity_deferred_common
global uniform int cw_tex_limit;
float cw_tex_lambda(vec2 tsz, vec2 uv) { vec2 dx = dFdx(uv) * tsz, dy = dFdy(uv) * tsz; return log2(max(length(dx), length(dy))); }
#define cw_tex2d(s, uv) textureLod(s, uv, max(floor(cw_tex_lambda(vec2(textureSize(s, 0)), uv) + 0.5), float(cw_tex_limit)))
uniform sampler2D control_tex : filter_linear, repeat_disable;
uniform sampler2D splat0 : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform sampler2D splat1 : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform sampler2D splat2 : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform sampler2D splat3 : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform vec4 splat0_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 splat1_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 splat2_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 splat3_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform bool use_lightmap = true;
uniform sampler2D lightmap : hint_default_black, filter_linear, repeat_disable;
uniform vec4 lightmap_st = vec4(1.0, 1.0, 0.0, 0.0);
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
	vec2 uv_unity = vec2(UV.x, 1.0 - UV.y);
	vec4 ctl = texture(control_tex, uv_unity);
	vec3 albedo = ctl.r * cw_tex2d(splat0, unity_st(UV, splat0_st)).rgb + ctl.g * cw_tex2d(splat1, unity_st(UV, splat1_st)).rgb
		+ ctl.b * cw_tex2d(splat2, unity_st(UV, splat2_st)).rgb + ctl.a * cw_tex2d(splat3, unity_st(UV, splat3_st)).rgb;
	vec3 light;
	if (use_lightmap) { vec4 lmt = texture(lightmap, unity_st(UV, lightmap_st)); light = lmt.rgb * lmt.a * 8.0; }
	else light = cw_ambient.rgb;
	vec3 c = albedo * light;
	float z = -VERTEX.z; float fm = cw_fog_params.x; float ff = 1.0;
	if (fm > 2.5) { float e = cw_fog_params.y * z; ff = exp(-e * e); }
	else if (fm > 1.5) ff = exp(-cw_fog_params.y * z);
	else if (fm > 0.5) ff = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0);
	c = mix(cw_fog_color.rgb, c, clamp(ff, 0.0, 1.0));
	ALBEDO = OUTPUT_IS_SRGB ? clamp(c, 0.0, 1.0) : to_linear(c);
}
