// Shared by the generated deferred shaders (_tools/arb2gd.py). Everything here reproduces what Unity 4.1.5 feeds its
// compiled programs in the Deferred Lighting path; values verified against an apitrace capture of the original client.
// Space: Godot world = S * Unity world (S = mirror x). Programs run in Unity space.

const mat4 CW_S = mat4(vec4(-1.0, 0.0, 0.0, 0.0), vec4(0.0, 1.0, 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));

global uniform vec4 cw_ambient;            // RenderSettings.ambientLight (gamma)  -> unity_SHA{r,g,b}.w (captured: no scaling)
global uniform vec4 cw_fog_color;
global uniform vec4 cw_fog_params;         // x = mode (0 off, 1 linear, 2 exp, 3 exp2), y = density, z = start, w = end
global uniform vec4 cw_proj_params;
global uniform vec4 cw_screen_params;   // Unity _ScreenParams = (width, height, 1+1/width, 1+1/height)        // Unity _ProjectionParams = (1, near, far, 1/far)
global uniform vec4 cw_lightmap_fade;      // Unity unity_LightmapFade (captured in Single mode: z = w = 0)
global uniform sampler2D cw_lights : filter_nearest, repeat_disable;   // LightBridge rows
global uniform int cw_light_count;
global uniform vec4 cw_light0_dir;         // brightest realtime directional (Godot world dir towards the light, w = on)
global uniform vec4 cw_light0_col;         // its color * intensity (Unity forward _LightColor0)
global uniform int cw_shader_debug;      // dev: 1 = decoded light buffer / 8, 2 = PrePassBase output, 3 = no specular, 4 = fog factor
global uniform sampler2D cw_atten : filter_linear, repeat_disable;     // Unity _LightTextureB0 (captured)
global uniform sampler2D cw_spot_cookie : filter_linear, repeat_disable; // Unity _LightTexture0 default spot cookie (captured)

uniform sampler2D u_lightmap : hint_default_black, filter_linear, repeat_disable;   // unity_Lightmap (= unity_LightmapInd in Single mode)
uniform vec4 u_lightmap_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform int u_layer = 0;                  // renderer's Unity layer (light culling masks)
uniform bool u_lightmapped = false;       // base pass stencil: Auto lights skip lightmapped surfaces
uniform bool u_lm_from_uv1 = false;       // mesh without UV2: Unity lightmaps it with UV1

vec4 row(mat4 m, int r) { return vec4(m[0][r], m[1][r], m[2][r], m[3][r]); }
vec4 cw_csel(int i, vec4 a, vec4 b, vec4 c, vec4 d) { return i <= 0 ? a : i == 1 ? b : i == 2 ? c : d; }

// Unity texture sampling as the original sets it up: GL_LINEAR_MIPMAP_NEAREST, anisotropy 1 (apitrace), and
// QualitySettings.masterTextureLimit = the top N mip levels are not uploaded, so the level used is max(lambda, N) on the
// full chain; MIPMAP_NEAREST picks level floor(lambda + 0.5) (GL spec 3.8.11). Bilinear within that level.
global uniform int cw_tex_limit;
float cw_tex_lambda(vec2 tsz, vec2 uv) {   // GL spec 3.8.11 reference rho
	vec2 dx = dFdx(uv) * tsz, dy = dFdy(uv) * tsz;
	return log2(max(length(dx), length(dy)));
}
// a macro, not a function: Godot rejects one sampler parameter fed with samplers of different filter/repeat hints
#define cw_tex2d(s, uv) textureLod(s, uv, max(floor(cw_tex_lambda(vec2(textureSize(s, 0)), uv) + 0.5), float(cw_tex_limit)))

// Unity UV (v up) -> Godot texture (PNG top-down); TEXTURE_WRAP clamp per texture
vec2 uuv(vec2 uv, bool clampuv) {
	if (clampuv) uv = clamp(uv, 0.0, 1.0);
	return vec2(uv.x, 1.0 - uv.y);
}

// Unity _ZBufferParams for the depth texture of the camera drawing this pass, so the generated programs' decode
// (LinearEyeDepth = 1 / (z * d + w), Linear01Depth = 1 / (x * d + y)) gives the eye depth from Godot's depth texture.
// Compatibility (GL depth, 0 = near): Unity's GL definition (1 - f/n, f/n, x/f, y/f), near/far from the GL projection
// (m22 = -(f+n)/(f-n), m32 = -2fn/(f-n)).
// Forward+ / Mobile (Vulkan reverse Z, [0,1], 1 = near; m22 = n/(f-n), m32 = fn/(f-n)): Unity's own reversed-Z definition
// (f/n - 1, 1, x/f, 1/f). The GL formula on reverse-Z depth decoded every depth as <= 0, so every soft particle faded out
// (tests/depth_check.gd).
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
#define UNITY_ZBUFFER_PARAMS \
	float zb_n = PROJECTION_MATRIX[3][2] / (PROJECTION_MATRIX[2][2] - 1.0); \
	float zb_f = PROJECTION_MATRIX[3][2] / (PROJECTION_MATRIX[2][2] + 1.0); \
	vec4 U_ZBUF = vec4(1.0 - zb_f / zb_n, zb_f / zb_n, (1.0 - zb_f / zb_n) / zb_f, (zb_f / zb_n) / zb_f);
#else
#define UNITY_ZBUFFER_PARAMS \
	float zb_f = PROJECTION_MATRIX[3][2] / PROJECTION_MATRIX[2][2]; \
	float zb_n = PROJECTION_MATRIX[3][2] / (1.0 + PROJECTION_MATRIX[2][2]); \
	vec4 U_ZBUF = vec4(zb_f / zb_n - 1.0, 1.0, (zb_f / zb_n - 1.0) / zb_f, 1.0 / zb_f);
#endif

// Tangent input. Godot 4.2+ stores TANGENT octahedral-compressed (unit length); shaders whose programs read the raw
// tangent as data (Hidden/TerrainEngine/Details/BillboardWavingDoublePass: xy = billboard corner offsets) get it from
// CUSTOM0 instead (arb2gd.py emits CW_TANGENT_FROM_CUSTOM0). CUSTOM0 holds the tangent in the mesh's mirrored axes
// like TANGENT (x negated), so both paths un-mirror x the same way.
// CW_NO_TANGENT (arb2gd.py: the program never reads the tangent): TANGENT/BINORMAL untouched, so Godot does not
// require mesh tangents (perf: it warns on every draw of a tangent-less mesh)
#ifdef CW_NO_TANGENT
#define CW_TANGENT_INPUTS
#else
#define CW_TANGENT_INPUTS \
	float u_wg = dot(BINORMAL, cross(NORMAL, TANGENT)) < 0.0 ? -1.0 : 1.0; \
	vec4 u_vtangent = CW_VTANGENT;
#endif
#ifdef CW_TANGENT_FROM_CUSTOM0
#define CW_VTANGENT vec4(-CUSTOM0.x, CUSTOM0.y, CUSTOM0.z, CUSTOM0.w)
#else
#define CW_VTANGENT vec4(-TANGENT.x, TANGENT.y, TANGENT.z, -u_wg)
#endif

#define UNITY_VERTEX_INPUTS \
	UNITY_ZBUFFER_PARAMS \
	mat4 U_O2W = CW_S * MODEL_MATRIX * CW_S; \
	mat4 U_W2O = inverse(U_O2W); \
	mat4 U_MV = CW_S * VIEW_MATRIX * MODEL_MATRIX * CW_S; \
	mat4 U_P = PROJECTION_MATRIX; \
	mat4 U_MVP = U_P * U_MV; \
	vec4 u_vpos = vec4(-VERTEX.x, VERTEX.y, VERTEX.z, 1.0); \
	vec3 u_vnormal = vec3(-NORMAL.x, NORMAL.y, NORMAL.z); \
	CW_TANGENT_INPUTS \
	vec4 u_vtc0 = vec4(UV.x, 1.0 - UV.y, 0.0, 1.0); \
	vec4 u_vtc1 = u_lm_from_uv1 ? vec4(UV.x, 1.0 - UV.y, 0.0, 1.0) : vec4(UV2.x, 1.0 - UV2.y, 0.0, 1.0); \
	vec4 u_vcolor = COLOR; \
	vec4 U_CAMPOS = vec4(-CAMERA_POSITION_WORLD.x, CAMERA_POSITION_WORLD.y, CAMERA_POSITION_WORLD.z, 1.0); \
	vec4 U_SCALE = vec4(0.0, 0.0, 0.0, 1.0 / length(MODEL_MATRIX[0].xyz)); \
	vec4 U_SHAr = vec4(0.0, 0.0, 0.0, cw_ambient.r); \
	vec4 U_SHAg = vec4(0.0, 0.0, 0.0, cw_ambient.g); \
	vec4 U_SHAb = vec4(0.0, 0.0, 0.0, cw_ambient.b); \
	vec4 U_ZERO = vec4(0.0); \
	vec4 U_TIME = vec4(TIME / 20.0, TIME, TIME * 2.0, TIME * 3.0); \
	vec4 U_LIGHTPOS0 = vec4(-cw_light0_dir.x, cw_light0_dir.y, cw_light0_dir.z, 0.0); \
	vec4 U_LIGHTCOL0 = cw_light0_dir.w > 0.5 ? cw_light0_col : vec4(0.0); \
	u_wpos = (U_O2W * u_vpos).xyz;

#define UNITY_FRAGMENT_INPUTS \
	UNITY_ZBUFFER_PARAMS \
	vec4 u_fcolor = COLOR; \
	vec4 U_LIGHTPOS0 = vec4(-cw_light0_dir.x, cw_light0_dir.y, cw_light0_dir.z, 0.0); \
	vec4 U_LIGHTCOL0 = cw_light0_dir.w > 0.5 ? cw_light0_col : vec4(0.0); \
	vec4 U_ZERO = vec4(0.0); \
	vec4 U_CAMPOS = vec4(-CAMERA_POSITION_WORLD.x, CAMERA_POSITION_WORLD.y, CAMERA_POSITION_WORLD.z, 1.0); \
	bool cw_in_shadow = (CAMERA_VISIBLE_LAYERS & (983040u | 4096u | 8192u | 32768u)) != 0u; \
	CW_EARLY_SKIP

// perf: in the shadow-map cameras and the camera-depth cameras (bit 15 = RenderLayers.DepthQuadBit: only their depth is
// read, Unity builds the depth texture from ShadowCaster passes) a pass without a ShadowCaster (arb2gd.py: CW_HAS_SHADOW_SKIP) discards before running its
// program (its CW_SHADOW_SKIP at the end discarded anyway), and casters skip the light-buffer loop, whose result the
// ShadowCaster output (CW_SHADOW_CASTER) overwrites; the program's texture reads and alpha test still run.
#ifdef CW_HAS_SHADOW_SKIP
#define CW_EARLY_SKIP if (cw_in_shadow) { discard; }
#else
#define CW_EARLY_SKIP
#endif
#define cw_light_buffer(n, p, c) cw_light_buffer_impl(n, p, c, cw_in_shadow)

// Hidden/Internal-PrePassLighting, SHADOWS_OFF (AssetRipper_Export/BuiltinShaders/Internal-PrePassLighting.shader, opengl fp):
//   n = normalize(normals.rgb*2-1), specPow = normals.a*128, V = normalize(P - cam)
//   POINT: L = normalize(lightPos - P), H = normalize(-V + L), atten = B0(|P-lightPos|^2 * _LightPos.w).a
//   SPOT : same + cookie = _LightTexture0(proj).a * (light-space w < 0)
//   DIR  : L = -_LightDir, atten = 1
//   diff = max(dot(L,n),0)*atten*_LightColor.rgb ; spec = pow(max(dot(H,n),0), specPow) * saturate(atten) * dot(lum, _LightColor.rgb)
//   fade = 1 - saturate(mix(viewZ, |P - fadeCenter|, type) * unity_LightmapFade.z + unity_LightmapFade.w)
//   out = exp2(-(diff, spec) * fade), blended DstColor*Zero into an RGBA8 buffer cleared to 1.
// _LightColor = color * intensity * 2 (captured).
// ---- realtime directional shadows (ShadowBridge.cs; Unity 4's own setup, decompiled + traced) --------------------------
global uniform int cw_shadow_count;          // cascades (0 = off)
global uniform vec4 cw_shadow_data;          // Unity _LightShadowData
global uniform int cw_shadow_soft;            // QualitySettings.shadows == 2 (hard and soft): 5-tap PCF instead of 1 tap
global uniform float cw_shadow_texel;         // 1 / shadow map size (soft-shadow tap distance)
global uniform vec4 cw_shadow_fade;          // unity_ShadowFadeCenterAndType
global uniform vec4 cw_shadow_radius;        // cascade ortho half sizes
global uniform mat4 cw_shadow_v0; global uniform mat4 cw_shadow_v1; global uniform mat4 cw_shadow_v2; global uniform mat4 cw_shadow_v3;
global uniform vec4 cw_shadow_p0; global uniform vec4 cw_shadow_p1; global uniform vec4 cw_shadow_p2; global uniform vec4 cw_shadow_p3;   // near, far, Back, bias
global uniform vec4 cw_shadow_s0; global uniform vec4 cw_shadow_s1; global uniform vec4 cw_shadow_s2; global uniform vec4 cw_shadow_s3;   // split sphere, r^2
global uniform sampler2D cw_shadow_map0 : filter_nearest, repeat_disable; global uniform sampler2D cw_shadow_map1 : filter_nearest, repeat_disable;
global uniform sampler2D cw_shadow_map2 : filter_nearest, repeat_disable; global uniform sampler2D cw_shadow_map3 : filter_nearest, repeat_disable;
// realtime spot/point shadows (Internal-PrePassLighting SHADOWS_DEPTH / SHADOWS_CUBE): up to four shadow-casting spot
// lights share one 2x2 atlas of perspective maps (camera at the light, fov = spotAngle); the brightest shadow-casting point
// light gets six 90-degree face maps in a 3x2 atlas. Both atlases hold linear light-space depth / scale (24-bit packed), so
// one sampler each is enough. The caster writes them (RenderLayers.SpotCasterBit / PointCasterBit); the receiver projects
// the shaded point into the same light space (spot: the cookie projection; point: per-face world->clip matrices).
global uniform sampler2D cw_spotmap : filter_nearest, repeat_disable;
global uniform float cw_spot_scale;
global uniform float cw_spot_bias;
global uniform sampler2D cw_pointmap : filter_nearest, repeat_disable;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
global uniform sampler2D cw_spotmap0 : filter_nearest, repeat_disable; global uniform sampler2D cw_spotmap1 : filter_nearest, repeat_disable;
global uniform sampler2D cw_spotmap2 : filter_nearest, repeat_disable; global uniform sampler2D cw_spotmap3 : filter_nearest, repeat_disable;
global uniform sampler2D cw_pointmap0 : filter_nearest, repeat_disable; global uniform sampler2D cw_pointmap1 : filter_nearest, repeat_disable;
global uniform sampler2D cw_pointmap2 : filter_nearest, repeat_disable; global uniform sampler2D cw_pointmap3 : filter_nearest, repeat_disable;
global uniform sampler2D cw_pointmap4 : filter_nearest, repeat_disable; global uniform sampler2D cw_pointmap5 : filter_nearest, repeat_disable;
#endif
global uniform float cw_point_scale;
global uniform float cw_point_bias;
global uniform int cw_point_on;
global uniform vec3 cw_point_pos;
global uniform mat4 cw_point_m0; global uniform mat4 cw_point_m1; global uniform mat4 cw_point_m2;
global uniform mat4 cw_point_m3; global uniform mat4 cw_point_m4; global uniform mat4 cw_point_m5;

vec3 cw_pack24(float v) {
	float e = floor(clamp(v, 0.0, 1.0) * 16777215.0 + 0.5);
	float r = floor(e / 65536.0); float g = floor((e - r * 65536.0) / 256.0);
	return vec3(r, g, e - r * 65536.0 - g * 256.0) / 255.0;
}
float cw_unpack24(vec3 c) { return dot(floor(c * 255.0 + 0.5), vec3(65536.0, 256.0, 1.0)) / 16777215.0; }

// uv is the spot's cookie uv (bottom-up); the atlas rows are stored top-down
float cw_spot_shadow(int slot, vec2 uv, float w, float bias, float strength) {
	if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return 1.0;
	vec2 suv = vec2(uv.x, 1.0 - uv.y);
	float zref = w / cw_spot_scale;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec2 auv = suv * 0.5 + vec2(float(slot - (slot / 2) * 2), float(slot / 2)) * 0.5;
	vec3 stored = texture(cw_spotmap, auv).rgb;
#else
	// REWRITE.md: the face maps themselves (ShadowBridge.DirectFaces), the texels the atlas held
	vec3 stored = slot == 0 ? textureLod(cw_spotmap0, suv, 0.0).rgb : slot == 1 ? textureLod(cw_spotmap1, suv, 0.0).rgb
		: slot == 2 ? textureLod(cw_spotmap2, suv, 0.0).rgb : textureLod(cw_spotmap3, suv, 0.0).rgb;
#endif
	float sh = (zref - bias / cw_spot_scale > cw_unpack24(stored)) ? 0.0 : 1.0;
	return mix(1.0, sh, strength);
}

float cw_point_shadow(vec3 P, float bias, float strength) {
	if (cw_point_on == 0) return 1.0;
	vec3 d = P - cw_point_pos;
	vec3 ad = abs(d);
	int f = (ad.x >= ad.y && ad.x >= ad.z) ? (d.x > 0.0 ? 0 : 1)
		: (ad.y >= ad.z ? (d.y > 0.0 ? 2 : 3) : (d.z > 0.0 ? 4 : 5));
	vec4 clip = f == 0 ? cw_point_m0 * vec4(P, 1.0) : f == 1 ? cw_point_m1 * vec4(P, 1.0)
		: f == 2 ? cw_point_m2 * vec4(P, 1.0) : f == 3 ? cw_point_m3 * vec4(P, 1.0)
		: f == 4 ? cw_point_m4 * vec4(P, 1.0) : cw_point_m5 * vec4(P, 1.0);
	vec2 uv = vec2(clip.x / clip.w * 0.5 + 0.5, 0.5 - clip.y / clip.w * 0.5);
	if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return 1.0;
	float zref = length(d) / cw_point_scale;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec2 auv = vec2((float(f - (f / 3) * 3) + uv.x) / 3.0, (float(f / 3) + uv.y) * 0.5);
	vec3 stored = texture(cw_pointmap, auv).rgb;
#else
	vec3 stored = f == 0 ? textureLod(cw_pointmap0, uv, 0.0).rgb : f == 1 ? textureLod(cw_pointmap1, uv, 0.0).rgb
		: f == 2 ? textureLod(cw_pointmap2, uv, 0.0).rgb : f == 3 ? textureLod(cw_pointmap3, uv, 0.0).rgb
		: f == 4 ? textureLod(cw_pointmap4, uv, 0.0).rgb : textureLod(cw_pointmap5, uv, 0.0).rgb;
#endif
	float sh = (zref - bias / cw_point_scale > cw_unpack24(stored)) ? 0.0 : 1.0;
	return mix(1.0, sh, strength);
}


// Unity's collector (Hidden/Internal-PrePassCollectShadows, SHADOWS_SPLIT_SPHERES + NONATIVE) and the light pass's fade:
// first split sphere containing P picks the cascade; shadowed when stored depth - receiver depth < 0 -> _LightShadowData.x;
// result = saturate(shadow + saturate(|P - fadeCentre| * z + w))
float cw_shadow_tap(int ci, vec2 uv, float zr) {
	vec3 c = ci == 0 ? texture(cw_shadow_map0, uv).rgb : ci == 1 ? texture(cw_shadow_map1, uv).rgb : ci == 2 ? texture(cw_shadow_map2, uv).rgb : texture(cw_shadow_map3, uv).rgb;
	return (cw_unpack24(c) - zr < 0.0) ? cw_shadow_data.x : 1.0;
}

float cw_dir_shadow(vec3 P) {
	if (cw_shadow_count == 0) return 1.0;
	float fade = clamp(length(P - cw_shadow_fade.xyz) * cw_shadow_data.z + cw_shadow_data.w, 0.0, 1.0);
	vec4 sph[4] = vec4[4](cw_shadow_s0, cw_shadow_s1, cw_shadow_s2, cw_shadow_s3);
	int ci = -1;
	for (int i = 0; i < 4; i++) { if (i >= cw_shadow_count) break; vec3 d = P - sph[i].xyz; if (dot(d, d) < sph[i].w) { ci = i; break; } }
	float sh = 1.0;
	if (ci >= 0) {
		mat4 v = ci == 0 ? cw_shadow_v0 : ci == 1 ? cw_shadow_v1 : ci == 2 ? cw_shadow_v2 : cw_shadow_v3;
		vec4 p = ci == 0 ? cw_shadow_p0 : ci == 1 ? cw_shadow_p1 : ci == 2 ? cw_shadow_p2 : cw_shadow_p3;
		float r = ci == 0 ? cw_shadow_radius.x : ci == 1 ? cw_shadow_radius.y : ci == 2 ? cw_shadow_radius.z : cw_shadow_radius.w;
		vec4 vs = v * vec4(P, 1.0);
		vec2 uv = vec2(vs.x / (2.0 * r) + 0.5, 0.5 - vs.y / (2.0 * r));
		float zr = (-vs.z - p.z - p.x) / (p.y - p.x);
		float sh0 = cw_shadow_tap(ci, uv, zr);
		if (cw_shadow_soft != 0) {
			// Unity 4 "hard and soft" directional shadows blur the shadow map (Hidden/Shadow-ScreenBlur, 4 neighbours) before
			// the light pass; a 5-tap PCF over the same neighbour offsets is the equivalent filter here.
			float t = cw_shadow_texel;
			sh0 = (sh0 + cw_shadow_tap(ci, uv + vec2(t, 0.0), zr) + cw_shadow_tap(ci, uv - vec2(t, 0.0), zr)
				+ cw_shadow_tap(ci, uv + vec2(0.0, t), zr) + cw_shadow_tap(ci, uv - vec2(0.0, t), zr)) * 0.2;
		}
		sh = sh0;
	}
	return clamp(sh + fade, 0.0, 1.0);
}

// Unity ShadowCaster pass in the cascade cameras (CAMERA_VISIBLE_LAYERS = bit 19 - cascade): depth = (dist + bias - near)
// / (far - near), clamped at 0 (pancaking), + glPolygonOffset(1,1) (slope + 1 unit of the 16-bit buffer), stored 16-bit.
#define CW_SHADOW_CASTER \
	{ if ((CAMERA_VISIBLE_LAYERS & 8192u) != 0u) { float cw_z = clamp((-VERTEX.z) / cw_point_scale, 0.0, 1.0); \
	ALBEDO = cw_pack24(round(cw_z * 65535.0) / 65535.0); } \
	else if ((CAMERA_VISIBLE_LAYERS & 4096u) != 0u) { float cw_z = clamp((-VERTEX.z) / cw_spot_scale, 0.0, 1.0); \
	ALBEDO = cw_pack24(round(cw_z * 65535.0) / 65535.0); } \
	else { uint cw_cl = CAMERA_VISIBLE_LAYERS & 983040u; if (cw_cl != 0u) { \
	vec4 cw_sp = (cw_cl & 524288u) != 0u ? cw_shadow_p0 : (cw_cl & 262144u) != 0u ? cw_shadow_p1 : (cw_cl & 131072u) != 0u ? cw_shadow_p2 : cw_shadow_p3; \
	float cw_z = max((-VERTEX.z - cw_sp.z + cw_sp.w - cw_sp.x) / (cw_sp.y - cw_sp.x), 0.0); \
	cw_z = clamp(cw_z + max(abs(dFdx(cw_z)), abs(dFdy(cw_z))) + 1.0 / 65536.0, 0.0, 1.0); \
	ALBEDO = cw_pack24(round(cw_z * 65535.0) / 65535.0); } } }
// shaders without a ShadowCaster pass (transparent queue) don't draw into the shadow maps
#define CW_SHADOW_SKIP if ((CAMERA_VISIBLE_LAYERS & (983040u | 4096u | 8192u)) != 0u) { discard; }

vec4 cw_light_buffer_impl(vec4 normals_out, vec3 P, vec3 cam, bool cw_skip) {
	if (cw_skip) return vec4(1.0);
	vec4 nb = round(clamp(normals_out, 0.0, 1.0) * 255.0) / 255.0;   // normals buffer is RGBA8
	vec3 n = normalize(nb.rgb * 2.0 - 1.0);
	float specPow = nb.a * 128.0;
	vec3 V = normalize(P - cam);
	vec4 buf = vec4(1.0);
	float fade = 1.0 - clamp(length(P - cam) * cw_lightmap_fade.z + cw_lightmap_fade.w, 0.0, 1.0);
	for (int i = 0; i < cw_light_count; i++) {
		vec4 t3 = texelFetch(cw_lights, ivec2(3, i), 0);
		int mask = floatBitsToInt(t3.x);
		if ((mask & (1 << u_layer)) == 0) continue;
		if (t3.y > 1.5) continue;                       // Baked: lightmap only, never a realtime contribution
		if (u_lightmapped && t3.y > 0.5) continue;      // Auto lights: stencil keeps them off lightmapped surfaces
		vec4 t0 = texelFetch(cw_lights, ivec2(0, i), 0);
		if (t0.w > 2.5) continue;                       // Area: Unity 4 area lights are baked-only (no realtime light)
		vec4 t1 = texelFetch(cw_lights, ivec2(1, i), 0);
		// point/spot: Unity draws the light only inside its range volume (perf: skip the rest of the loop outside it;
		// the attenuation texture's last texel is 7/65535, below one RGBA8 step of the light buffer)
		if ((t0.w < 0.5 || t0.w > 1.5) && dot(P - t0.xyz, P - t0.xyz) * t1.w >= 1.0) continue;
		vec4 t2 = texelFetch(cw_lights, ivec2(2, i), 0);
		vec3 col = t1.rgb * 2.0;
		float type = t0.w;
		vec3 L; float atten = 1.0;
		if (type > 0.5 && type < 1.5) {
			L = -normalize(t2.xyz);
		} else {
			vec3 d = P - t0.xyz;
			float d2 = dot(d, d);
			L = -d * inversesqrt(d2);
			atten = texture(cw_atten, vec2(d2 * t1.w, 0.5)).r;
			if (type < 0.5) {
				// spot: Unity light space (+z forward), perspective(spotAngle) -> [0,1] cookie coords
				vec3 fwd = normalize(t2.xyz);
				vec3 up = abs(fwd.y) < 0.999 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
				vec3 rt = normalize(cross(up, fwd)); vec3 up2 = cross(fwd, rt);
				vec3 ls = vec3(dot(d, rt), dot(d, up2), dot(d, fwd));
				float f = 1.0 / tan(radians(t2.w) * 0.5);
				float w = -ls.z;
				vec2 cuv = vec2(0.5 * f * ls.x / w + 0.5, 0.5 * f * ls.y / w + 0.5);
				vec4 ckrc = texelFetch(cw_lights, ivec2(4, i), 0);
				float ck = texture(cw_spot_cookie, mix(ckrc.xy, ckrc.zw, cuv)).r * (w < 0.0 ? 1.0 : 0.0);
				atten *= ck;
				vec4 t5 = texelFetch(cw_lights, ivec2(5, i), 0);
				if (t3.w > 0.5 && t3.w < 4.5) atten *= cw_spot_shadow(int(t3.w) - 1, cuv, -w, t5.x, t5.y);   // SHADOWS_DEPTH
			}
		}
		if (t3.z > 0.5) atten *= cw_dir_shadow(P);   // the shadow-casting directional light (SHADOWS_SCREEN)
		if (t3.w > 4.5) { vec4 t5p = texelFetch(cw_lights, ivec2(5, i), 0); atten *= cw_point_shadow(P, t5p.x, t5p.y); } // SHADOWS_CUBE
		vec3 H = normalize(-V + L);
		float diff = max(dot(L, n), 0.0) * atten;
		float spec = pow(max(dot(H, n), 0.0), specPow) * clamp(atten, 0.0, 1.0) * dot(vec3(0.2199707, 0.70703125, 0.070983887), col);
		vec4 o = vec4(diff * col, cw_shader_debug == 3 ? 0.0 : spec) * fade;
		buf = round(clamp(buf * exp2(-o), 0.0, 1.0) * 255.0) / 255.0;
	}
	return buf;
}

vec3 to_linear(vec3 c) {
	c = clamp(c, 0.0, 1.0);
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

#ifdef CW_DEFERRED
#define CW_DEBUG_OUT if (cw_shader_debug == 1) oc = clamp(-log2(cw_lightbuf.rgb) / 8.0, 0.0, 1.0); if (cw_shader_debug == 2) oc = b_out.rgb;
#else
#define CW_DEBUG_OUT
#endif
// fixed-function fog (Unity patches ARB programs with OPTION ARB_fog_*): mix in gamma on eye depth
#define UNITY_OUTPUT(c) \
	{ vec3 oc = clamp((c).rgb, 0.0, 1.0); \
	float z = -VERTEX.z; float fm = cw_fog_params.x; float ff = 1.0; \
	if (fm > 2.5) { float e = cw_fog_params.y * z; ff = exp(-e * e); } \
	else if (fm > 1.5) ff = exp(-cw_fog_params.y * z); \
	else if (fm > 0.5) ff = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0); \
	oc = mix(cw_fog_color.rgb, oc, clamp(ff, 0.0, 1.0)); \
	CW_DEBUG_OUT \
	if (cw_shader_debug == 4) oc = vec3(clamp(ff, 0.0, 1.0)); \
	ALBEDO = OUTPUT_IS_SRGB ? oc : to_linear(oc); }
// pass with Fog { Color (...) } (e.g. additive particles fog towards black)
#define UNITY_OUTPUT_PASSFOG(c, fogcol) \
	{ vec3 oc = clamp((c).rgb, 0.0, 1.0); \
	float z = -VERTEX.z; float fm = cw_fog_params.x; float ff = 1.0; \
	if (fm > 2.5) { float e = cw_fog_params.y * z; ff = exp(-e * e); } \
	else if (fm > 1.5) ff = exp(-cw_fog_params.y * z); \
	else if (fm > 0.5) ff = clamp((cw_fog_params.w - z) / max(cw_fog_params.w - cw_fog_params.z, 1e-4), 0.0, 1.0); \
	oc = mix((fogcol), oc, clamp(ff, 0.0, 1.0)); \
	CW_DEBUG_OUT \
	ALBEDO = OUTPUT_IS_SRGB ? oc : to_linear(oc); }
