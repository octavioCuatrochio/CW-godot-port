// "Particles/AdditiveSimple" (Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets/Shader/Particle Simple Add.asset),
// the muzzle-flash sprite material (FlashManager, Graphics.DrawTexture in GUI space): ARBfp `color.primary * texture * 2`,
// Blend SrcAlpha One, AlphaTest Greater 0.01. The vertex colour is Graphics.DrawTexture's colour argument (0.5 = neutral).
shader_type canvas_item;
render_mode blend_add;
uniform vec4 vcolor = vec4(0.5);
uniform sampler2D tex : filter_linear;
void fragment() {
	vec4 c = vcolor * texture(tex, UV) * 2.0;
	if (c.a <= 0.01) discard;
	COLOR = c;
}
