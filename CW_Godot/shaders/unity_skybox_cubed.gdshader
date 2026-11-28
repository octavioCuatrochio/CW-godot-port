// Unity built-in "RenderFX/Skybox Cubed" (AssetRipper_Export/BuiltinShaders/skybox cubed.shader):
//   rgb = texCUBE(_Tex, dir) + _Tint - unity_ColorSpaceGrey (0.5, gamma)      dir = Unity-world view direction
shader_type sky;
uniform samplerCube tex : filter_linear;
uniform vec4 tint = vec4(0.5, 0.5, 0.5, 0.5);
uniform bool output_is_srgb = false;   // see unity_skybox6.gdshader
vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
void sky() {
	vec3 d = vec3(-EYEDIR.x, EYEDIR.y, EYEDIR.z);
	vec3 g = clamp(texture(tex, d).rgb + tint.rgb - vec3(0.5), 0.0, 1.0);
	COLOR = output_is_srgb ? g : to_linear(g);
}
