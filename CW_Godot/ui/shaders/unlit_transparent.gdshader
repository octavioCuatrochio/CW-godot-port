// "p0/Unlit/Transparent" (Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets/Shader/Console.shader), the
// console background material: fixed function `Color [_Color]`, `SetTexture [_MainTex] { combine primary, texture alpha
// * primary alpha }`, Blend SrcAlpha OneMinusSrcAlpha; _MainTex scale/offset applied to the texcoords.
shader_type canvas_item;
render_mode blend_mix;
uniform vec4 tint : source_color = vec4(1.0);
uniform vec2 uv_scale = vec2(1.0);
uniform vec2 uv_offset = vec2(0.0);
uniform sampler2D tex : repeat_enable, filter_linear;
void fragment() {
	// Unity texcoords: origin bottom-left
	vec2 uv = vec2(UV.x, 1.0 - UV.y) * uv_scale + uv_offset;
	float a = texture(tex, vec2(uv.x, 1.0 - uv.y)).a;
	COLOR = vec4(tint.rgb, a * tint.a);
}
