// Unity built-in "RenderFX/Skybox" (6-sided), from its compiled ARBfp1.0 (AssetRipper_Export/BuiltinShaders/Skybox.shader):
//   rgb = tex + _Tint - unity_ColorSpaceGrey      (gamma space: grey = 0.5)      alpha = tex.a * _Tint.a
// Faces as named in the shader: Front +Z, Back -Z, Left +X, Right -X, Up +Y, Down -Y; each face is the view from the
// centre towards that axis. Fog Off (Godot sky fog is disabled by the bridge too).
shader_type sky;

uniform sampler2D front_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D back_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D left_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D right_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D up_tex : filter_linear_mipmap, repeat_disable;
uniform sampler2D down_tex : filter_linear_mipmap, repeat_disable;
uniform vec4 tint = vec4(0.5, 0.5, 0.5, 0.5);
uniform bool output_is_srgb = false;   // Compatibility renderer writes COLOR unencoded (set by CameraBridge)

vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void sky() {
	vec3 d = vec3(-EYEDIR.x, EYEDIR.y, EYEDIR.z);   // bridge world (x mirrored) -> Unity world
	vec3 a = abs(d);
	vec2 uv; vec4 t;                                  // uv in Unity convention (v up)
	if (a.z >= a.x && a.z >= a.y) {
		if (d.z > 0.0) { uv = vec2(d.x, d.y) / a.z; t = vec4(0.0); }
		else           { uv = vec2(-d.x, d.y) / a.z; t = vec4(1.0); }
	} else if (a.x >= a.y) {
		if (d.x > 0.0) { uv = vec2(-d.z, d.y) / a.x; t = vec4(2.0); }
		else           { uv = vec2(d.z, d.y) / a.x; t = vec4(3.0); }
	} else {
		if (d.y > 0.0) { uv = vec2(d.x, -d.z) / a.y; t = vec4(4.0); }
		else           { uv = vec2(d.x, d.z) / a.y; t = vec4(5.0); }
	}
	uv = uv * 0.5 + 0.5;
	vec2 g = vec2(uv.x, 1.0 - uv.y);                  // PNGs are top-down
	vec4 c;
	if (t.x < 0.5) c = texture(front_tex, g);
	else if (t.x < 1.5) c = texture(back_tex, g);
	else if (t.x < 2.5) c = texture(left_tex, g);
	else if (t.x < 3.5) c = texture(right_tex, g);
	else if (t.x < 4.5) c = texture(up_tex, g);
	else c = texture(down_tex, g);
	vec3 g2 = clamp(c.rgb + tint.rgb - vec3(0.5), 0.0, 1.0);
	COLOR = output_is_srgb ? g2 : to_linear(g2);
}
