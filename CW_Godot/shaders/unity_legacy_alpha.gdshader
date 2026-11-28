// alpha-blended variant (Transparent/*: Blend SrcAlpha OneMinusSrcAlpha, ZWrite Off); see unity_legacy.gdshaderinc
shader_type spatial;
render_mode unshaded, fog_disabled, cull_back, blend_mix, depth_draw_never;
#define UNITY_ALPHA_BLEND
#include "res://shaders/unity_legacy.gdshaderinc"
