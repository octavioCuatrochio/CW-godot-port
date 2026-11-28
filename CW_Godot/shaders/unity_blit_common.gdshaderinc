// Shared by the generated Graphics.Blit pass shaders (shaders/gen/blit, _tools/arb2gd.py gen_blit).
// Unity 4 Graphics.Blit: GL.LoadOrtho (ortho 0..1, near -1, far 100), one quad at z 0.1 with texcoord 0..1 on every
// texture unit, vertex color white. The quad here is a full-rect canvas item in the destination SubViewport; UV is
// Godot's (v down), Unity's texcoord is (UV.x, 1 - UV.y). Render textures are stored top row first (like the viewport
// textures), so sampling flips v back (uuv).
// Wrap: Unity RenderTextures are created GL_CLAMP_TO_EDGE + GL_LINEAR (apitrace of the original client, weapon viewer
// RT: calls 9424-9427); the samplers are repeat_disable and a Repeat texture wraps with fract().

global uniform vec4 cw_proj_params;
// Unity _CameraDepthTexture (raw GL window depth of the effect camera, Camera.depthTextureMode) rendered by DepthBridge,
// packed 24-bit in RGB, top row first like every viewport texture; _ZBufferParams of that camera (Unity 4 GL:
// x = 1 - far/near, y = far/near, z = x/far, w = y/far)
global uniform sampler2D cw_camera_depth : filter_nearest, repeat_disable;
global uniform vec4 cw_zbuffer_params;
#define U_ZBUF cw_zbuffer_params
vec4 cw_depth_fetch(vec2 uv) {
	vec3 c = round(texture(cw_camera_depth, vec2(uv.x, 1.0 - uv.y)).rgb * 255.0);
	return vec4((c.r * 65536.0 + c.g * 256.0 + c.b) / 16777215.0);
}
uniform sampler2D u_dst : filter_nearest, repeat_disable;   // destination's previous contents (fixed-function Blend)

// GL immediate mode (Misc.cs GL.Begin/End -> ImageEffects.GLDraw): the quad/primitive is drawn as a 2D mesh whose UV is
// the corner id, so the true Unity per-vertex position/texcoords/colour of that corner come from these uniforms. When
// cw_gl_quad is 0 (Graphics.Blit) the values are derived from the full-rect canvas UV exactly as before.
uniform int cw_gl_quad = 0;
uniform vec4 cw_gl_pos0 = vec4(0.0, 0.0, 0.1, 1.0); uniform vec4 cw_gl_pos1 = vec4(1.0, 0.0, 0.1, 1.0);
uniform vec4 cw_gl_pos2 = vec4(0.0, 1.0, 0.1, 1.0); uniform vec4 cw_gl_pos3 = vec4(1.0, 1.0, 0.1, 1.0);
uniform vec4 cw_gl_tc0a = vec4(0.0, 0.0, 0.0, 1.0); uniform vec4 cw_gl_tc0b = vec4(1.0, 0.0, 0.0, 1.0);
uniform vec4 cw_gl_tc0c = vec4(0.0, 1.0, 0.0, 1.0); uniform vec4 cw_gl_tc0d = vec4(1.0, 1.0, 0.0, 1.0);
uniform vec4 cw_gl_tc1a = vec4(0.0, 0.0, 0.0, 1.0); uniform vec4 cw_gl_tc1b = vec4(1.0, 0.0, 0.0, 1.0);
uniform vec4 cw_gl_tc1c = vec4(0.0, 1.0, 0.0, 1.0); uniform vec4 cw_gl_tc1d = vec4(1.0, 1.0, 0.0, 1.0);
uniform vec4 cw_gl_cola = vec4(1.0); uniform vec4 cw_gl_colb = vec4(1.0);
uniform vec4 cw_gl_colc = vec4(1.0); uniform vec4 cw_gl_cold = vec4(1.0);
vec4 cw_gl_sel(vec2 uv, vec4 a, vec4 b, vec4 c, vec4 d) {   // uv: canvas UV (UV is only defined inside fragment())
	int i = (uv.x > 0.5 ? 1 : 0) + (uv.y > 0.5 ? 2 : 0);
	return i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
}

vec4 row(mat4 m, int r) { return vec4(m[0][r], m[1][r], m[2][r], m[3][r]); }
vec4 cw_csel(int i, vec4 a, vec4 b, vec4 c, vec4 d) { return i <= 0 ? a : i == 1 ? b : i == 2 ? c : d; }
#define cw_tex2d(s, uv) texture(s, uv)   // render textures: no mipmaps

vec2 uuv(vec2 uv, bool clampuv) {
	uv = clampuv ? clamp(uv, 0.0, 1.0) : fract(uv);
	return vec2(uv.x, 1.0 - uv.y);
}

uniform vec4 cw_blit_campos = vec4(0.0, 0.0, 0.0, 1.0);   // ImageEffects.Draw: the OnRenderImage camera (Unity space)
// GL.LoadOrtho = glOrtho(0, 1, 0, 1, -1, 100)
#define UNITY_BLIT_VERTEX_INPUTS \
	mat4 U_MVP = mat4(vec4(2.0, 0.0, 0.0, 0.0), vec4(0.0, 2.0, 0.0, 0.0), vec4(0.0, 0.0, -2.0 / 101.0, 0.0), vec4(-1.0, -1.0, -99.0 / 101.0, 1.0)); \
	mat4 U_MV = mat4(1.0); \
	mat4 U_P = U_MVP; \
	vec4 u_vpos = cw_gl_quad == 1 ? cw_gl_sel(UV, cw_gl_pos0, cw_gl_pos1, cw_gl_pos2, cw_gl_pos3) : vec4(UV.x, 1.0 - UV.y, 0.1, 1.0); \
	vec3 u_vnormal = vec3(0.0); \
	vec4 u_vtangent = vec4(0.0); \
	vec4 u_vtc0 = cw_gl_quad == 1 ? cw_gl_sel(UV, cw_gl_tc0a, cw_gl_tc0b, cw_gl_tc0c, cw_gl_tc0d) : vec4(UV.x, 1.0 - UV.y, 0.0, 1.0); \
	vec4 u_vtc1 = cw_gl_quad == 1 ? cw_gl_sel(UV, cw_gl_tc1a, cw_gl_tc1b, cw_gl_tc1c, cw_gl_tc1d) : u_vtc0; \
	vec4 u_vcolor = cw_gl_quad == 1 ? cw_gl_sel(UV, cw_gl_cola, cw_gl_colb, cw_gl_colc, cw_gl_cold) : vec4(1.0); \
	vec4 U_ZERO = vec4(0.0); \
	vec4 U_TIME = vec4(TIME / 20.0, TIME, TIME * 2.0, TIME * 3.0); \
	vec4 U_CAMPOS = cw_blit_campos;

// Unity _Time and _WorldSpaceCameraPos are bound for fragment programs too (ScreenWater, CustomGlobalFog)
#define UNITY_BLIT_FRAGMENT_INPUTS \
	vec4 u_fcolor = vec4(1.0); \
	vec4 U_ZERO = vec4(0.0); \
	vec4 U_TIME = vec4(TIME / 20.0, TIME, TIME * 2.0, TIME * 3.0); \
	vec4 U_CAMPOS = cw_blit_campos;
