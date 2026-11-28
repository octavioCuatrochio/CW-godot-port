// GUI.DrawTextureWithTexCoords with texture coordinates outside 0..1: Unity samples them with the texture's wrap mode
// (Clamp: edge texels, Repeat: tiled). uv_rect = the texCoords rect in Unity UVs (origin bottom-left).
shader_type canvas_item;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform bool repeat_uv = false;
uniform sampler2D tex : filter_linear;
void fragment() {
	vec2 u = vec2(uv_rect.x + UV.x * uv_rect.z, uv_rect.y + (1.0 - UV.y) * uv_rect.w);   // Unity UV of this pixel
	u = repeat_uv ? fract(u) : clamp(u, 0.0, 1.0);
	COLOR = texture(tex, vec2(u.x, 1.0 - u.y)) * COLOR;
}
